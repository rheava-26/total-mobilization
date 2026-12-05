using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The close-up record of an agent run (agent mode with record on only; ordinary levies and normal play never reach it): <c>view.jsonl</c> beside run.jsonl.
	/// What the replay viewer needs to draw Ada at tile scale, in a form that stays small:
	///   vh   header (chunk size, crop, cadence, light levels, cell kinds)
	///   pal  a colour of the palette: index, rrggbb, the game's map name ("Dirt"); the colours are MapRender's (the game's own map colours)
	///   v    one record per agent per <see cref="Every"/> ticks: the crop (chunk range around the body) and what changed in it since the last record
	///          k  chunks seen for the first time or changed a lot: [cx, cy, [value, run, value, run ...]] (16 x 16 cells, row by row, run-length coded)
	///          d  chunks that changed in a few cells: [cx, cy, [cell, value, ...]] (cell = row * 16 + column)
	///          l / ld  the same for the light of this agent's view (0..15; 0 is dark, 1 or more is lit enough to be seen)
	///          sn  4 x 4 tile cells this agent has seen since the last record, as [cellX, cellY, ...] (the explored map: the viewer's fog)
	///        A cell value is palette * 8 + kind (0 open air or background, 1 wall, 2 liquid, 3 solid block, 4 non-solid tile (plants, torches, furniture), 5 platform).
	///   en   entities near the body every <see cref="AgentMode.RecordEvery"/> ticks: [kind, type, x, y, w, h, hp, hpmax] (x, y the centre in tenths of a tile, w, h in pixels;
	///        kind 0 enemy, 1 boss, 2 town NPC, 3 other levy, 4 critter, 5 hostile projectile, 6 friendly projectile, 7 dropped item (hp = stack))
	///   inv  the body's items: only the slots that changed since the last snapshot (set / clr), the worn gear, coins, buffs, a full snapshot every 5 minutes
	///   nm   names of item, npc, projectile, buff types and tile colours, once per type, so a replay never needs the game to read them
	/// </summary>
	public static class AgentViewRecorder
	{
		public const int Chunk = 16, CellSize = 4;
		/// <summary>Ticks between tile and light records (LEVY_AGENT_VIEW_EVERY; 0 turns the view record off), and the crop around the body in tiles each way (LEVY_AGENT_VIEW_RADIUS = "48x28").</summary>
		public static int Every = 60, RadX = 48, RadY = 28;
		public static bool On => _w != null;
		public static long Bytes, Lines;
		private static StreamWriter _w; private static readonly object Lock = new();
		private static DateTime _lastFlush;

		private static readonly Dictionary<long, ushort[]> _tiles = new();
		private static readonly Dictionary<(string, long), byte[]> _light = new();
		private static readonly Dictionary<string, HashSet<int>> _cellsDone = new();
		private static readonly Dictionary<string, int> _cellsCount = new();
		private static readonly Dictionary<int, int> _palByRgb = new();
		private static readonly Dictionary<int, int> _palTile = new(), _palWall = new(), _palLiquid = new();
		private static readonly int[] _palBand = { -1, -1, -1, -1 };
		private static readonly Dictionary<string, Dictionary<int, string>> _pendingNames = new() { ["item"] = new(), ["npc"] = new(), ["proj"] = new(), ["buff"] = new() };
		private static readonly HashSet<int> _namedItem = new(), _namedNpc = new(), _namedProj = new(), _namedBuff = new();
		private static readonly Dictionary<string, InvState> _inv = new();
		private static readonly ushort[] CellBuf = new ushort[Chunk * Chunk];
		private static readonly byte[] LightBuf = new byte[Chunk * Chunk];
		private static readonly string[] PendingPal = new string[0];
		private static readonly List<string> _palLines = new();

		private sealed class InvState { public long[] Bag = new long[60]; public string Gear = ""; public long Coins = -1; public string Buffs = ""; public uint LastCheck, LastFull; }

		public static void Begin(string runDir)
		{
			try
			{
				string e = Environment.GetEnvironmentVariable("LEVY_AGENT_VIEW_EVERY");
				if (int.TryParse(e, out int ev)) Every = Math.Clamp(ev, 0, 3600);
				string r = Environment.GetEnvironmentVariable("LEVY_AGENT_VIEW_RADIUS");
				if (!string.IsNullOrEmpty(r)) { var p = r.Split('x', 'X'); if (p.Length == 2 && int.TryParse(p[0], out int rx) && int.TryParse(p[1], out int ry)) { RadX = Math.Clamp(rx, 8, 80); RadY = Math.Clamp(ry, 6, 50); } }
				if (Every <= 0) return;
				_w = new StreamWriter(Path.Combine(runDir, "view.jsonl"), false, new UTF8Encoding(false)) { AutoFlush = false };
				Write("{\"t\":\"vh\",\"format\":1,\"chunk\":" + Chunk + ",\"cell\":" + CellSize + ",\"every\":" + Every + ",\"rx\":" + RadX + ",\"ry\":" + RadY + ",\"entity_every\":" + AgentMode.RecordEvery
					+ ",\"kinds\":[\"air\",\"wall\",\"liquid\",\"solid\",\"tile\",\"platform\"],\"light_levels\":16,\"w\":" + Main.maxTilesX + ",\"h\":" + Main.maxTilesY + "}");
			}
			catch (Exception ex) { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] view recorder did not start: " + ex.Message); _w = null; }
		}

		public static void End() { lock (Lock) { try { _w?.Flush(); _w?.Dispose(); } catch (Exception) { } _w = null; } }

		private static void Write(string line)
		{
			lock (Lock)
			{
				if (_w == null) return;
				_w.WriteLine(line); Lines++; Bytes += line.Length + 1;
				if ((DateTime.UtcNow - _lastFlush).TotalSeconds > 1) { _w.Flush(); _lastFlush = DateTime.UtcNow; }
			}
		}

		private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);
		private static string S(string s) => Newtonsoft.Json.JsonConvert.ToString(s ?? "");

		/// <summary>Called once per world tick by the run recorder (record on).</summary>
		public static void Tick(List<Agent> agents, uint now)
		{
			if (_w == null) return;
			while (_noted.TryDequeue(out int nt)) { if (nt < ItemLoader.ItemCount) Name(_namedItem, "item", nt, () => Lang.GetItemNameValue(nt)); }
			bool tileTick = now % (uint)Every == 0, entTick = now % (uint)Math.Max(1, AgentMode.RecordEvery) == 0, invTick = now % 90 == 0;
			if (!tileTick && !entTick && !invTick) return;
			foreach (var a in agents)
			{
				try
				{
					var p = a.Position; if (!p.HasValue) continue;
					if (tileTick) TileRecord(a, p.Value, now);
					if (entTick) EntityRecord(a, p.Value, now);
					if (invTick) InventoryRecord(a, now);
				}
				catch (Exception e) { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] view recorder " + a.Id + ": " + e.GetType().Name + " " + e.Message); }
			}
			FlushPal(); FlushNames();
		}

		// ------------------------------------------------------------------------------------------------ tiles, light, seen cells
		private static long Key(int cx, int cy) => ((long)cy << 32) | (uint)cx;

		private static void TileRecord(Agent a, Vector2 pos, uint now)
		{
			int bx = (int)(pos.X / 16f), by = (int)(pos.Y / 16f);
			int maxCx = (Main.maxTilesX - 1) / Chunk, maxCy = (Main.maxTilesY - 1) / Chunk;
			int cx0 = Math.Clamp((bx - RadX) / Chunk, 0, maxCx), cx1 = Math.Clamp((bx + RadX) / Chunk, 0, maxCx);
			int cy0 = Math.Clamp((by - RadY) / Chunk, 0, maxCy), cy1 = Math.Clamp((by + RadY) / Chunk, 0, maxCy);
			var K = new StringBuilder(); var D = new StringBuilder(); var L = new StringBuilder(); var LD = new StringBuilder(); var SN = new StringBuilder();
			var lf = a.View?.Light;
			for (int cy = cy0; cy <= cy1; cy++)
				for (int cx = cx0; cx <= cx1; cx++)
				{
					TileChunk(cx, cy, K, D);
					if (lf != null) LightChunk(a.Id, cx, cy, lf, L, LD);
				}
			// the explored map: 4 x 4 tile cells this agent has seen, within the crop
			int seenCount = a.Explored.CellsSeen;
			if (!_cellsCount.TryGetValue(a.Id, out int lastCount) || lastCount != seenCount)
			{
				_cellsCount[a.Id] = seenCount;
				if (!_cellsDone.TryGetValue(a.Id, out var done)) _cellsDone[a.Id] = done = new HashSet<int>();
				int per = Chunk / CellSize;
				for (int cy = cy0 * per; cy < (cy1 + 1) * per; cy++)
					for (int cx = cx0 * per; cx < (cx1 + 1) * per; cx++)
					{
						if (!a.Explored.Seen(cx * CellSize, cy * CellSize)) continue;
						if (!done.Add(cy * 4096 + cx)) continue;
						if (SN.Length > 0) SN.Append(','); SN.Append(cx).Append(',').Append(cy);
					}
			}
			var sb = new StringBuilder(256 + K.Length + D.Length + L.Length + LD.Length + SN.Length);
			sb.Append("{\"t\":\"v\",\"tick\":").Append(now).Append(",\"a\":").Append(S(a.Id)).Append(",\"c\":[").Append(cx0).Append(',').Append(cy0).Append(',').Append(cx1).Append(',').Append(cy1).Append(']');
			if (K.Length > 0) sb.Append(",\"k\":[").Append(K).Append(']');
			if (D.Length > 0) sb.Append(",\"d\":[").Append(D).Append(']');
			if (L.Length > 0) sb.Append(",\"l\":[").Append(L).Append(']');
			if (LD.Length > 0) sb.Append(",\"ld\":[").Append(LD).Append(']');
			if (SN.Length > 0) sb.Append(",\"sn\":[").Append(SN).Append(']');
			sb.Append('}');
			FlushPal();
			Write(sb.ToString());
		}

		private static void Rle<T>(StringBuilder sb, T[] cells) where T : IEquatable<T>
		{
			sb.Append('[');
			int run = 1; T cur = cells[0];
			for (int i = 1; i <= cells.Length; i++)
			{
				if (i < cells.Length && cells[i].Equals(cur)) { run++; continue; }
				if (sb[sb.Length - 1] != '[') sb.Append(',');
				sb.Append(Convert.ToInt32(cur)).Append(',').Append(run);
				if (i < cells.Length) { cur = cells[i]; run = 1; }
			}
			sb.Append(']');
		}

		private static void TileChunk(int cx, int cy, StringBuilder K, StringBuilder D)
		{
			int x0 = cx * Chunk, y0 = cy * Chunk; var cur = CellBuf;
			for (int ly = 0; ly < Chunk; ly++)
				for (int lx = 0; lx < Chunk; lx++)
				{
					int x = x0 + lx, y = y0 + ly;
					cur[ly * Chunk + lx] = x < 1 || y < 1 || x >= Main.maxTilesX - 1 || y >= Main.maxTilesY - 1 ? (ushort)0 : Cell(x, y);
				}
			long key = Key(cx, cy);
			if (!_tiles.TryGetValue(key, out var old))
			{
				_tiles[key] = (ushort[])cur.Clone();
				if (K.Length > 0) K.Append(','); K.Append('[').Append(cx).Append(',').Append(cy).Append(','); Rle(K, cur); K.Append(']');
				return;
			}
			int diff = 0; for (int i = 0; i < cur.Length; i++) if (cur[i] != old[i]) diff++;
			if (diff == 0) return;
			if (diff <= 12)
			{
				if (D.Length > 0) D.Append(','); D.Append('[').Append(cx).Append(',').Append(cy).Append(",[");
				bool first = true;
				for (int i = 0; i < cur.Length; i++) if (cur[i] != old[i]) { if (!first) D.Append(','); first = false; D.Append(i).Append(',').Append(cur[i]); }
				D.Append("]]");
			}
			else { if (K.Length > 0) K.Append(','); K.Append('[').Append(cx).Append(',').Append(cy).Append(','); Rle(K, cur); K.Append(']'); }
			Array.Copy(cur, old, cur.Length);
		}

		private static void LightChunk(string agent, int cx, int cy, LightField f, StringBuilder L, StringBuilder LD)
		{
			int x0 = cx * Chunk, y0 = cy * Chunk; var cur = LightBuf;
			for (int ly = 0; ly < Chunk; ly++)
				for (int lx = 0; lx < Chunk; lx++)
				{
					int i = f.Index(x0 + lx, y0 + ly);
					cur[ly * Chunk + lx] = i < 0 ? (byte)0 : (byte)(f.L[i] >> 4);
				}
			var key = (agent, Key(cx, cy));
			if (!_light.TryGetValue(key, out var old))
			{
				_light[key] = (byte[])cur.Clone();
				if (L.Length > 0) L.Append(','); L.Append('[').Append(cx).Append(',').Append(cy).Append(','); Rle(L, cur); L.Append(']');
				return;
			}
			int diff = 0; for (int i = 0; i < cur.Length; i++) if (cur[i] != old[i]) diff++;
			if (diff == 0) return;
			if (diff <= 12)
			{
				if (LD.Length > 0) LD.Append(','); LD.Append('[').Append(cx).Append(',').Append(cy).Append(",[");
				bool first = true;
				for (int i = 0; i < cur.Length; i++) if (cur[i] != old[i]) { if (!first) LD.Append(','); first = false; LD.Append(i).Append(',').Append(cur[i]); }
				LD.Append("]]");
			}
			else { if (L.Length > 0) L.Append(','); L.Append('[').Append(cx).Append(',').Append(cy).Append(','); Rle(L, cur); L.Append(']'); }
			Array.Copy(cur, old, cur.Length);
		}

		// ------------------------------------------------------------------------------------------------ one cell: palette * 8 + kind
		private static ushort Cell(int x, int y)
		{
			Tile t = Main.tile[x, y];
			if (t.HasTile && !t.IsActuated)
			{
				int ty = t.TileType;
				int kind = Main.tileSolidTop[ty] ? 5 : Main.tileSolid[ty] ? 3 : 4;
				if (!_palTile.TryGetValue(ty, out int pal)) { pal = Pal(MapRender.TileColor(x, y), MapRender.MapName(ty) ?? WorldScan.TileName(ty)); _palTile[ty] = pal; }
				return (ushort)(pal * 8 + kind);
			}
			if (t.LiquidAmount > 32)
			{
				int lt = t.LiquidType;
				if (!_palLiquid.TryGetValue(lt, out int pal)) { pal = Pal(MapRender.TileColor(x, y), lt == LiquidID.Lava ? "Lava" : lt == LiquidID.Honey ? "Honey" : lt == LiquidID.Shimmer ? "Shimmer" : "Water"); _palLiquid[lt] = pal; }
				return (ushort)(pal * 8 + 2);
			}
			if (t.WallType > 0)
			{
				int w = t.WallType;
				if (!_palWall.TryGetValue(w, out int pal)) { pal = Pal(MapRender.TileColor(x, y), "wall"); _palWall[w] = pal; }
				return (ushort)(pal * 8 + 1);
			}
			int band = y < Main.worldSurface ? 0 : y < Main.rockLayer ? 1 : y < Main.maxTilesY - 200 ? 2 : 3;
			if (_palBand[band] < 0) _palBand[band] = Pal(MapRender.TileColor(x, y), band == 0 ? "sky" : band == 1 ? "underground" : band == 2 ? "cavern" : "underworld");
			return (ushort)(_palBand[band] * 8);
		}

		private static int Pal(Color c, string name)
		{
			int rgb = (c.R << 16) | (c.G << 8) | c.B;
			if (_palByRgb.TryGetValue(rgb, out int idx)) return idx;
			idx = _palByRgb.Count; _palByRgb[rgb] = idx;
			_palLines.Add("{\"t\":\"pal\",\"i\":" + idx + ",\"c\":\"" + rgb.ToString("x6") + "\",\"n\":" + S(name) + "}");
			return idx;
		}
		private static void FlushPal() { if (_palLines.Count == 0) return; foreach (var l in _palLines) Write(l); _palLines.Clear(); }

		// ------------------------------------------------------------------------------------------------ nearby entities
		private static void EntityRecord(Agent a, Vector2 pos, uint now)
		{
			float rx = (RadX + 8) * 16f, ry = (RadY + 8) * 16f;
			var rect = new Rectangle((int)(pos.X - rx), (int)(pos.Y - ry), (int)(rx * 2), (int)(ry * 2));
			var sb = new StringBuilder(); int n = 0; var own = a.Npc;
			void Row(int kind, int type, Vector2 c, int w, int h, int hp, int hpmax)
			{
				if (n++ > 0) sb.Append(',');
				sb.Append('[').Append(kind).Append(',').Append(type).Append(',').Append((int)(c.X / 1.6f)).Append(',').Append((int)(c.Y / 1.6f)).Append(',').Append(w).Append(',').Append(h).Append(',').Append(hp).Append(',').Append(hpmax).Append(']');
			}
			int npcs = 0;
			for (int i = 0; i < Main.maxNPCs && npcs < 28; i++)
			{
				NPC nn = Main.npc[i]; if (!nn.active || nn == own || nn.type == 0 || !rect.Contains((int)nn.Center.X, (int)nn.Center.Y)) continue;
				int kind = nn.boss ? 1 : nn.ModNPC is global::Levy.Content.NPCs.SoldierNPC ? 3 : nn.townNPC ? 2 : nn.friendly || nn.CountsAsACritter || nn.lifeMax <= 5 ? 4 : 0;
				Name(_namedNpc, "npc", nn.type, () => nn.TypeName);
				Row(kind, nn.type, nn.Center, nn.width, nn.height, nn.life, nn.lifeMax); npcs++;
			}
			int pr = 0;
			for (int i = 0; i < Main.maxProjectiles && pr < 24; i++)
			{
				Projectile p = Main.projectile[i]; if (!p.active || (!p.hostile && !p.friendly) || p.minion || !rect.Contains((int)p.Center.X, (int)p.Center.Y)) continue;
				int pt = p.type; Name(_namedProj, "proj", pt, () => Lang.GetProjectileName(pt).Value);
				Row(p.hostile ? 5 : 6, p.type, p.Center, p.width, p.height, 0, 0); pr++;
			}
			int it = 0;
			for (int i = 0; i < Main.maxItems && it < 14; i++)
			{
				Item m = Main.item[i]; if (!m.active || m.stack <= 0 || !rect.Contains((int)m.Center.X, (int)m.Center.Y)) continue;
				int mt = m.type; Name(_namedItem, "item", mt, () => Lang.GetItemNameValue(mt));
				Row(7, m.type, m.Center, m.width, m.height, m.stack, 0); it++;
			}
			string sig = sb.ToString();
			if (_lastEntities.TryGetValue(a.Id, out string was) ? was == sig : sig.Length == 0) return; // nothing moved since the last record (or nothing was near): the viewer keeps the last one
			_lastEntities[a.Id] = sig;
			Write("{\"t\":\"en\",\"tick\":" + now + ",\"a\":" + S(a.Id) + (n > 0 ? ",\"e\":[" + sb + "]" : "") + "}");
		}
		private static readonly Dictionary<string, string> _lastEntities = new();

		private static void Name(HashSet<int> done, string kind, int type, Func<string> get)
		{
			if (!done.Add(type)) return;
			string s = null; try { s = get(); } catch (Exception) { }
			_pendingNames[kind][type] = string.IsNullOrWhiteSpace(s) ? kind + " " + type : s;
		}

		private static void FlushNames()
		{
			var sb = new StringBuilder();
			foreach (var kv in _pendingNames)
			{
				if (kv.Value.Count == 0) continue;
				if (sb.Length > 0) sb.Append(','); sb.Append(S(kv.Key)).Append(":{");
				sb.Append(string.Join(",", kv.Value.Select(e => "\"" + e.Key + "\":" + S(e.Value)))); sb.Append('}');
				kv.Value.Clear();
			}
			if (sb.Length > 0) Write("{\"t\":\"nm\"," + sb + "}");
		}

		/// <summary>Registers item types named elsewhere in the run (decisions: item_type), so the viewer can show a name for them.</summary>
		public static void NoteItem(int type)
		{
			if (_w == null || type <= 0) return;
			_noted.Enqueue(type);
		}
		private static readonly System.Collections.Concurrent.ConcurrentQueue<int> _noted = new();

		// ------------------------------------------------------------------------------------------------ inventory
		private static void InventoryRecord(Agent a, uint now)
		{
			var b = a.Body; var rec = a.Record; if (b?.Bag == null) return;
			if (!_inv.TryGetValue(a.Id, out var st)) _inv[a.Id] = st = new InvState();
			bool full = st.LastFull == 0 || now - st.LastFull >= 18000;
			var bag = b.Bag; var set = new StringBuilder(); var clr = new StringBuilder(); int ns = 0, nc = 0;
			for (int i = 0; i < bag.Length && i < 60; i++)
			{
				Item it = bag[i]; bool empty = StatusBuilder.Empty(it);
				long sig = empty ? 0 : ((long)it.type << 24) | ((long)Math.Min(it.stack, 0xFFFF) << 8) | (uint)(it.prefix & 0xFF);
				if (!full && sig == st.Bag[i]) continue;
				st.Bag[i] = sig;
				if (empty) { if (!full) { if (nc++ > 0) clr.Append(','); clr.Append(i); } continue; }
				int ty = it.type; Name(_namedItem, "item", ty, () => it.Name);
				if (ns++ > 0) set.Append(','); set.Append('[').Append(i).Append(',').Append(ty).Append(',').Append(it.stack).Append(',').Append(it.prefix).Append(']');
			}
			string gear = ""; var g = rec?.Gear;
			if (g != null)
			{
				var items = new List<Item> { g.Weapon, g.Sidearm, g.Head, g.Body, g.Legs };
				items.AddRange(g.Accessories); items.Add(g.Wings); items.Add(g.Boots); items.Add(g.Hook); items.Add(g.Ammo);
				var gs = new StringBuilder("[");
				for (int i = 0; i < items.Count; i++)
				{
					Item it = items[i]; int ty = StatusBuilder.Empty(it) ? 0 : it.type;
					if (ty > 0) { Name(_namedItem, "item", ty, () => it.Name); }
					if (i > 0) gs.Append(','); gs.Append(ty);
				}
				gear = gs.Append(']').ToString();
			}
			long coins = b.Coins;
			var bf = new StringBuilder(); var seen = new HashSet<int>();
			void AddBuff(int id, int time) { if (id <= 0 || time <= 0 || !seen.Add(id)) return; Name(_namedBuff, "buff", id, () => Lang.GetBuffName(id)); if (bf.Length > 0) bf.Append(','); bf.Append('[').Append(id).Append(',').Append(time < 36000 ? time / 60 : -1).Append(']'); }
			var n = a.Npc; if (n != null) for (int i = 0; i < NPC.maxBuffs; i++) AddBuff(n.buffType[i], n.buffTime[i]);
			var d = a.Soldier?.Dummy; if (d != null) for (int i = 0; i < d.buffType.Length; i++) AddBuff(d.buffType[i], d.buffTime[i]);
			string buffs = bf.ToString();
			// buff seconds tick down every record: a changed set of buffs counts, a changed countdown alone does not
			string buffIds = string.Join(",", seen.OrderBy(x => x));
			bool gearChanged = gear != st.Gear, coinChanged = coins != st.Coins, buffChanged = buffIds != st.Buffs;
			if (!full && ns == 0 && nc == 0 && !gearChanged && !coinChanged && !buffChanged) return;
			st.Gear = gear; st.Coins = coins; st.Buffs = buffIds; st.LastCheck = now; if (full) st.LastFull = now;
			var sb = new StringBuilder("{\"t\":\"inv\",\"tick\":").Append(now).Append(",\"a\":").Append(S(a.Id));
			if (full) sb.Append(",\"full\":1");
			if (ns > 0 || full) sb.Append(",\"set\":[").Append(set).Append(']');
			if (nc > 0) sb.Append(",\"clr\":[").Append(clr).Append(']');
			if (gearChanged || full) sb.Append(",\"g\":").Append(gear.Length > 0 ? gear : "[]");
			if (coinChanged || full) sb.Append(",\"co\":").Append(coins);
			if (buffChanged || full) sb.Append(",\"bf\":[").Append(buffs).Append(']');
			sb.Append('}');
			FlushNames();
			Write(sb.ToString());
		}

		// ------------------------------------------------------------------------------------------------ the full name tables (the viewer for older runs; /admin/names)
		public static JObject AllNames(bool vanillaOnly)
		{
			var items = new JObject(); var npcs = new JObject(); var projs = new JObject(); var buffs = new JObject();
			int ic = vanillaOnly ? ItemID.Count : ItemLoader.ItemCount, nc = vanillaOnly ? NPCID.Count : NPCLoader.NPCCount, pc = vanillaOnly ? ProjectileID.Count : ProjectileLoader.ProjectileCount, bc = vanillaOnly ? BuffID.Count : BuffLoader.BuffCount;
			for (int i = 1; i < ic; i++) { try { string s = Lang.GetItemNameValue(i); if (!string.IsNullOrWhiteSpace(s)) items[I(i)] = s; } catch (Exception) { } }
			for (int i = 0; i < nc; i++) { try { if (ContentSamples.NpcsByNetId.TryGetValue(i, out var n)) { string s = n.TypeName; if (!string.IsNullOrWhiteSpace(s)) npcs[I(i)] = s; } } catch (Exception) { } }
			for (int i = 1; i < pc; i++) { try { string s = Lang.GetProjectileName(i).Value; if (!string.IsNullOrWhiteSpace(s)) projs[I(i)] = s; } catch (Exception) { } }
			for (int i = 1; i < bc; i++) { try { string s = Lang.GetBuffName(i); if (!string.IsNullOrWhiteSpace(s)) buffs[I(i)] = s; } catch (Exception) { } }
			return new JObject { ["item"] = items, ["npc"] = npcs, ["proj"] = projs, ["buff"] = buffs, ["vanilla_only"] = vanillaOnly };
		}
	}
}
