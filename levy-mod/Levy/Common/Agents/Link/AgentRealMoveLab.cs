using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The real-move benchmark lab (agentlink_test.py --only-realmove, cases from tools/agents/realmoves_extract.py): replays movement calls agents made in real runs
	/// on a copy of that run's world. Per case: a snapshot of the tiles around start and goal (restored after the trial), the terrain put back as the run's view
	/// record knew it at the moment of the call, the agent's bag and worn gear of that moment, and a player oracle label (on foot, with building, by digging, or not).
	/// The trial itself runs through the movement lab's tracker (AgentMoveLab, lab_move_track). Lab only: inert without LEVY_AGENTLINK_LAB=1.
	/// </summary>
	public static class AgentRealMoveLab
	{
		private struct Saved { public TileTypeData T; public WallTypeData W; public LiquidData L; public TileWallWireStateData S; }
		private static Saved[] _snap; private static Rectangle _snapBox; private static readonly HashSet<int> _itemsAtSnap = new();
		private static Dictionary<string, int> _itemByName;

		public static void Register()
		{
			AgentAdmin.Extra["lab_rm_kit"] = Kit;
			AgentAdmin.Extra["lab_rm_snap"] = Snap;
			AgentAdmin.Extra["lab_rm_restore"] = j => Restore();
			AgentAdmin.Extra["lab_rm_clear_drops"] = j => new JObject { ["drops"] = ClearNewDrops() };
			AgentAdmin.Extra["lab_rm_classes"] = Classes;
			AgentAdmin.Extra["lab_rm_rewind"] = Rewind;
			AgentAdmin.Extra["lab_rm_probe"] = Probe;
			AgentAdmin.Extra["lab_rm_label"] = Label;
			AgentAdmin.Extra["lab_rm_world"] = j => new JObject { ["name"] = Main.worldName, ["max_x"] = Main.maxTilesX, ["max_y"] = Main.maxTilesY, ["spawn"] = new JArray(Main.spawnTileX, Main.spawnTileY), ["rock"] = (int)Main.rockLayer };
		}

		// ---------------------------------------------------------------- items by name (the run's item names; modded ones absent here fall back to a vanilla item of the same use)
		private static int ItemByName(string name)
		{
			if (_itemByName == null)
			{
				_itemByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
				for (int i = 1; i < ItemLoader.ItemCount; i++) { string s; try { s = Lang.GetItemNameValue(i); } catch (Exception) { continue; } if (!string.IsNullOrWhiteSpace(s) && !_itemByName.ContainsKey(s)) _itemByName[s] = i; }
			}
			return name != null && _itemByName.TryGetValue(name, out int t) ? t : 0;
		}

		private static int Fallback(string cls) => cls switch { "pickaxe" => ItemID.CopperPickaxe, "rope" => ItemID.Rope, "platform" => ItemID.WoodPlatform, "block" => ItemID.DirtBlock, "torch" => ItemID.Torch, "hook" => ItemID.GrapplingHook, _ => 0 };

		/// <summary>Empties the bag (the held weapon stays) and the worn accessories, wings, boots and hook; gives [[name, count, type, class], ...] and wears the named gear.</summary>
		private static object Kit(JObject j)
		{
			var a = AgentRegistry.ById((string)j["agent"]); var ab = a?.Body as Body.AgentBody ?? throw new ArgumentException("no real body");
			var rec = ab.Rec ?? throw new ArgumentException("no record");
			ab.Inv.ClearPlaced();   // each replayed trial starts without the memory of what the earlier ones placed
			for (int i = 0; i < ab.Bag.Length; i++) if (!ab.Bag[i].IsAir && ab.Bag[i].type != ItemID.CopperShortsword) ab.Bag[i].TurnToAir();
			var g = rec.Gear;
			for (int i = 0; i < g.Accessories.Length; i++) g.Accessories[i] = new Item();
			g.Wings = new Item(); g.Boots = new Item(); g.Hook = new Item();
			var given = new JArray(); var subst = new JArray();
			if (j["items"] is JArray items)
				foreach (var it in items)
				{
					string name = (string)it[0]; int n = (int)it[1]; string cls = it.Count() > 3 ? (string)it[3] : null;
					int type = ItemByName(name); if (type <= 0) { type = Fallback(cls); if (type > 0) subst.Add(name + " -> " + Lang.GetItemNameValue(type)); }
					if (type <= 0) continue;
					var item = new Item(); item.SetDefaults(type); item.stack = Math.Min(n, Math.Max(1, item.maxStack)); ab.Inv.AddToBag(item); given.Add(item.Name + " x" + item.stack);
				}
			var worn = new JArray();
			if (j["wear"] is JArray wear)
				foreach (var w in wear)
				{
					int type = ItemByName((string)w); if (type <= 0) { subst.Add((string)w + " -> (not worn: not in this build)"); continue; }
					var item = new Item(); item.SetDefaults(type); ab.Inv.AddToBag(item);
					int slot = Array.FindIndex(ab.Bag, b => !b.IsAir && b.type == type);
					if (slot < 0) continue;
					var r = ab.Equip(slot, -9); worn.Add(item.Name + (r.Ok ? "" : " (" + r.Reason + ")"));
				}
			var npc = ab.Npc; if (npc != null) npc.StatsDirty = true;
			return new JObject { ["given"] = given, ["worn"] = worn, ["substituted"] = subst };
		}

		// ---------------------------------------------------------------- the tiles around a trial: snapshot and restore
		private static Rectangle BoxOf(JToken b)
		{
			int x0 = Math.Max(2, (int)b[0]), x1 = Math.Min(Main.maxTilesX - 3, (int)b[1]), y0 = Math.Max(2, (int)b[2]), y1 = Math.Min(Main.maxTilesY - 3, (int)b[3]);
			return new Rectangle(x0, y0, Math.Max(1, x1 - x0 + 1), Math.Max(1, y1 - y0 + 1));
		}

		private static object Snap(JObject j)
		{
			var r = BoxOf(j["box"]); _snapBox = r; _snap = new Saved[r.Width * r.Height];
			_itemsAtSnap.Clear(); for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active) _itemsAtSnap.Add(i);
			RoutePlanner.Edits++;
			for (int y = 0; y < r.Height; y++) for (int x = 0; x < r.Width; x++)
				{
					Tile t = Main.tile[r.X + x, r.Y + y];
					_snap[y * r.Width + x] = new Saved { T = t.Get<TileTypeData>(), W = t.Get<WallTypeData>(), L = t.Get<LiquidData>(), S = t.Get<TileWallWireStateData>() };
				}
			return new JObject { ["box"] = new JArray(r.X, r.Right - 1, r.Y, r.Bottom - 1), ["tiles"] = _snap.Length };
		}

		private static object Restore()
		{
			if (_snap == null) return 0;
			var r = _snapBox; int changed = 0;
			for (int y = 0; y < r.Height; y++) for (int x = 0; x < r.Width; x++)
				{
					Tile t = Main.tile[r.X + x, r.Y + y]; var s = _snap[y * r.Width + x];
					if (t.HasTile != s.S.HasTile || t.TileType != s.T.Type || t.LiquidAmount != s.L.Amount) changed++;
					t.Get<TileTypeData>() = s.T; t.Get<WallTypeData>() = s.W; t.Get<LiquidData>() = s.L; t.Get<TileWallWireStateData>() = s.S;
				}
			// drops the trial left in the box (mined blocks) go, so a later case's body does not walk to them
			var px = new Rectangle(r.X * 16, r.Y * 16, r.Width * 16, r.Height * 16); int items = 0;
			for (int i = 0; i < Main.maxItems; i++) { var it = Main.item[i]; if (it.active && px.Contains(it.Center.ToPoint())) { it.active = false; items++; } }
			_snap = null; RoutePlanner.Edits++;
			return new JObject { ["changed"] = changed, ["items_cleared"] = items };
		}

		/// <summary>Item drops in the snapshot box that were not there when it was taken (the rewind broke them loose: a Work Bench whose floor was put back as it was at the call, before the trial began), cleared so the body does not pick them up; their names for the trial record.</summary>
		private static JArray ClearNewDrops()
		{
			var o = new JArray(); if (_snap == null) return o;
			var r = _snapBox; var px = new Rectangle((r.X - 4) * 16, (r.Y - 4) * 16, (r.Width + 8) * 16, (r.Height + 8) * 16);
			for (int i = 0; i < Main.maxItems; i++)
			{
				var it = Main.item[i]; if (!it.active || it.IsAir || _itemsAtSnap.Contains(i) || !px.Contains(it.Center.ToPoint())) continue;
				o.Add($"{it.Name} x{it.stack} at ({(int)(it.Center.X / 16f)},{(int)(it.Center.Y / 16f)})"); it.active = false;
				if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, i);
			}
			return o;
		}

		// ---------------------------------------------------------------- tile classes (as the run's view record writes them) and putting the terrain back
		/// <summary>0 open air, 1 wall (open), 2 liquid, 3 solid, 4 non-solid tile, 5 solid top (platform, table), 6 rope.</summary>
		private static int ClassAt(int x, int y)
		{
			Tile t = Main.tile[x, y];
			if (t.HasTile && !t.IsActuated)
			{
				if (Main.tileRope[t.TileType] && t.TileType != TileID.MinecartTrack) return 6;
				return Main.tileSolidTop[t.TileType] ? 5 : Main.tileSolid[t.TileType] ? 3 : 4;
			}
			if (t.LiquidAmount > 32) return 2;
			return t.WallType > 0 ? 1 : 0;
		}

		private static object Classes(JObject j)
		{
			var r = BoxOf(j["box"]); var rows = new JArray();
			var sb = new System.Text.StringBuilder();
			for (int y = r.Y; y < r.Bottom; y++) { sb.Clear(); for (int x = r.X; x < r.Right; x++) sb.Append((char)('0' + ClassAt(x, y))); rows.Add(sb.ToString()); }
			return new JObject { ["box"] = new JArray(r.X, r.Right - 1, r.Y, r.Bottom - 1), ["rows"] = rows };
		}

		private static int SolidFor(string name, int y)
		{
			int it = ItemByName(name);
			if (it > 0) { var s = ContentSamples.ItemsByType[it]; int ct = s.createTile; if (ct >= 0 && Main.tileSolid[ct] && !Main.tileSolidTop[ct] && !Main.tileFrameImportant[ct]) return ct; }
			return y < Main.rockLayer ? TileID.Dirt : TileID.Stone;
		}

		private static bool FurnitureName(string name)
		{
			int it = ItemByName(name); if (it <= 0) return false;
			int ct = ContentSamples.ItemsByType[it].createTile; return ct >= 0 && Main.tileFrameImportant[ct] && ct != TileID.Platforms;
		}

		private static void Kill(int x, int y)
		{
			Tile t = Main.tile[x, y]; if (!t.HasTile) return;
			if (Main.tileFrameImportant[t.TileType] && !Main.tileRope[t.TileType]) WorldGen.KillTile(x, y, false, false, true);
			else t.ClearTile();
		}

		/// <summary>edits: [[x, y, class, name], ...] with the class the view record saw there (0/1 open, 2 liquid, 3 solid, 4 non-solid tile, 5 platform, 6 rope).</summary>
		private static object Rewind(JObject j)
		{
			int n = 0; var done = new List<Point>(); bool plats = j["platforms"] != null && (bool)j["platforms"];   // (dighold) a case may ask for platforms the run placed later to go too (the view record knows them by class)
			foreach (var e in (JArray)j["edits"])
			{
				int x = (int)e[0], y = (int)e[1], c = (int)e[2]; string name = e.Count() > 3 ? (string)e[3] : null;
				if (!TileNav.InBounds(x, y)) continue;
				Tile t = Main.tile[x, y]; int w = ClassAt(x, y);
				// furniture, doors and chests stay as the world has them (the view record only knows them by their map name)
				if (t.HasTile && Main.tileFrameImportant[t.TileType] && !Main.tileRope[t.TileType] && !(plats && TileID.Sets.Platforms[t.TileType])) continue;
				if ((c == 3 || c == 5) && FurnitureName(name)) continue;
				switch (c)
				{
					case 0: case 1: case 4:
						if (w == 3 || w == 5 || w == 6) Kill(x, y);
						if (c != 4 && t.LiquidAmount > 0) t.LiquidAmount = 0;
						break;
					case 2:
						if (w == 3 || w == 5 || w == 6) Kill(x, y);
						t.LiquidType = name == "Lava" ? LiquidID.Lava : name == "Honey" ? LiquidID.Honey : name == "Shimmer" ? LiquidID.Shimmer : LiquidID.Water; t.LiquidAmount = 255;
						break;
					case 3:
						Kill(x, y); t = Main.tile[x, y]; t.HasTile = true; t.TileType = (ushort)SolidFor(name, y); t.Slope = SlopeType.Solid; t.IsHalfBlock = false; t.LiquidAmount = 0;
						break;
					case 5:
						Kill(x, y); t = Main.tile[x, y]; t.HasTile = true; t.TileType = TileID.Platforms; t.TileFrameY = 0; t.Slope = SlopeType.Solid; t.IsHalfBlock = false;
						break;
					case 6:
						Kill(x, y); t = Main.tile[x, y]; t.HasTile = true; t.TileType = TileID.Rope; t.Slope = SlopeType.Solid; t.IsHalfBlock = false;
						break;
					default: continue;
				}
				n++; done.Add(new Point(x, y));
			}
			foreach (var p in done) for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (TileNav.InBounds(p.X + dx, p.Y + dy)) WorldGen.SquareTileFrame(p.X + dx, p.Y + dy, false);
			RoutePlanner.Edits++;
			return new JObject { ["applied"] = n, ["drops"] = ClearNewDrops() };   // (furniture whose floor the rewind took away breaks loose as items: the body picked up a Work Bench at (3209,405) that way)
		}

		// ---------------------------------------------------------------- where a body can stand
		private static bool Fits(int x, int y) => TileNav.InBounds(x, y) && TileNav.IsBodyClear(x, y) && (TileNav.IsBodyClear(x - 1, y) || TileNav.IsBodyClear(x + 1, y));
		private static bool Wet(int x, int y) { for (int k = 0; k < 3; k++) { if (!TileNav.InBounds(x, y - k)) continue; Tile t = Main.tile[x, y - k]; if (t.LiquidAmount >= 100) return true; } return false; }
		private static bool Lava(int x, int y) { for (int k = 0; k < 3; k++) { if (!TileNav.InBounds(x, y - k)) continue; Tile t = Main.tile[x, y - k]; if (t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava) return true; } return false; }

		private static object Probe(JObject j)
		{
			int x = (int)j["x"], y = (int)j["y"], r = (int?)j["r"] ?? 4;
			var o = new JObject { ["fits"] = Fits(x, y), ["standable"] = TileNav.IsStandable(x, y), ["wet"] = Wet(x, y), ["lava"] = Lava(x, y), ["rope"] = Body.Ropes.IsRope(x, y) || Body.Ropes.IsRope(x, y - 1), ["class_feet"] = ClassAt(x, y), ["class_head"] = ClassAt(x, Math.Max(0, y - 2)) };
			Point? best = null; int bd = int.MaxValue;
			for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++)
				{
					int xx = x + dx, yy = y + dy; if (!Fits(xx, yy) || !(TileNav.IsStandable(xx, yy) || Wet(xx, yy) || Body.Ropes.IsRope(xx, yy)) || Lava(xx, yy)) continue;
					int d = dx * dx + dy * dy * 2; if (d < bd) { bd = d; best = new Point(xx, yy); }
				}
			if (best.HasValue) o["nearest"] = new JArray(best.Value.X, best.Value.Y);
			return o;
		}

		// ---------------------------------------------------------------- the oracle: could a player with this kit get there?
		/// <summary>Breadth-first over feet cells (the movement lab's oracle, with the body two columns wide), parametrised by how high the body gets up (jump, or a pillar / rope / platform ladder),
		/// how far it may drop dry (the safe fall, or any depth on a rope), and how wide a gap it crosses (a jump, or a bridge).</summary>
		public static bool Reach(int sx, int sy, int gx, int gy, int jump, int safeFall, int gapMax, out int expanded)
		{
			int ox = Math.Min(sx, gx) - 160, oy = Math.Min(sy, gy) - 120, w = Math.Abs(sx - gx) + 321, h = Math.Abs(sy - gy) + 241;
			var seen = new HashSet<long>(); var q = new Queue<(int X, int Y)>();
			long K(int x, int y) => ((long)x << 32) | (uint)y;
			bool InW(int x, int y) => x >= ox && y >= oy && x < ox + w && y < oy + h && TileNav.InBounds(x, y);
			bool Water(int x, int y) { for (int k = 0; k < 3; k++) { if (!TileNav.InBounds(x, y - k)) continue; Tile t = Main.tile[x, y - k]; if (t.LiquidAmount >= 100 && t.LiquidType != LiquidID.Lava) return true; } return false; }
			bool RopeAt(int x, int y) { for (int k = 0; k < 3; k++) if (Body.Ropes.IsRope(x, y - k)) return true; return false; }
			bool Node(int x, int y) => InW(x, y) && Fits(x, y) && !Lava(x, y) && (TileNav.IsStandable(x, y) || Water(x, y) || RopeAt(x, y));
			void Add(int x, int y) { if (!Node(x, y)) return; if (seen.Add(K(x, y))) q.Enqueue((x, y)); }
			Point Snap(int x, int y) { if (Node(x, y)) return new Point(x, y); for (int k = 1; k <= 3; k++) if (Node(x, y + k)) return new Point(x, y + k); return new Point(x, y); }
			void FallTo(int x, int y)
			{
				for (int k = 0; k < 400; k++)
				{
					int yy = y + k; if (!InW(x, yy) || !Fits(x, yy)) return;
					if (Water(x, yy) || RopeAt(x, yy)) { Add(x, yy); return; }
					if (TileNav.IsFloor(x, yy + 1)) { if (k <= safeFall) Add(x, yy); return; }
				}
			}
			var s = Snap(sx, sy); var g = Snap(gx, gy); expanded = 0;
			Add(s.X, s.Y);
			while (q.Count > 0 && expanded < 400000)
			{
				var (x, y) = q.Dequeue(); expanded++;
				if (Math.Abs(x - g.X) <= 1 && Math.Abs(y - g.Y) <= 1) return true;
				bool stand = TileNav.IsStandable(x, y), wet = Water(x, y), rope = RopeAt(x, y);
				if (stand)
				{
					foreach (int sd in new[] { -1, 1 })
					{
						Add(x + sd, y);
						if (!TileNav.IsSolid(x, y - 3)) Add(x + sd, y - 1);
						if (Fits(x + sd, y) && !TileNav.IsFloor(x + sd, y + 1)) FallTo(x + sd, y);
						for (int k = 2; k <= gapMax + 1; k++)
						{
							int cx = x + sd * k; bool clr = true;
							for (int m = 1; m <= k && clr; m++) for (int r2 = 0; r2 <= 3 && clr; r2++) if (TileNav.IsSolid(x + sd * m, y - r2)) clr = false;
							if (!clr) break;
							for (int dy = -1; dy <= 1; dy++) if (TileNav.IsStandable(cx, y + dy)) Add(cx, y + dy);
						}
					}
					if (TileNav.IsPlatform(x, y + 1)) FallTo(x, y + 1);
					int clear = 0; for (int k = 1; k <= jump; k++) { if (TileNav.IsSolid(x, y - 2 - k)) break; clear = k; }
					for (int k = 1; k <= clear; k++) for (int dx = -3; dx <= 3; dx++)
						{
							int tx = x + dx, ty = y - k; bool ok = true;
							for (int m = 1; m <= Math.Abs(dx) && ok; m++) if (!Fits(x + Math.Sign(dx) * m, ty)) ok = false;
							if (ok && (TileNav.IsStandable(tx, ty) || RopeAt(tx, ty))) Add(tx, ty);
						}
				}
				if (wet)
				{
					for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (dx != 0 || dy != 0) Add(x + dx, y + dy);
					if (!Water(x, y - 1)) for (int k = 1; k <= Math.Max(jump, 5); k++) for (int dx = -3; dx <= 3; dx++) if (TileNav.IsStandable(x + dx, y - k)) Add(x + dx, y - k);
					if (!stand && !TileNav.IsFloor(x, y + 1)) Add(x, y + 1);
				}
				if (rope)
				{
					Add(x, y - 1); Add(x, y + 1);
					foreach (int sd in new[] { -1, 1 }) for (int dy = -1; dy <= 2; dy++) { if (TileNav.IsStandable(x + sd, y + dy)) Add(x + sd, y + dy); if (Fits(x + sd, y) && !TileNav.IsFloor(x + sd, y + 1)) FallTo(x + sd, y); }
				}
				if (!stand && !wet && !rope) FallTo(x, y);
			}
			return false;
		}

		/// <summary>The pick power a tile asks for (the vanilla rules that matter before hardmode), and whether a straight two-wide tunnel from start to goal is all open or minable with this power.</summary>
		private static int PickNeed(ushort type) => type switch
		{
			TileID.Ebonstone or TileID.Crimstone or TileID.Pearlstone or TileID.Hellstone or TileID.BlueDungeonBrick or TileID.GreenDungeonBrick or TileID.PinkDungeonBrick => 65,
			TileID.Demonite or TileID.Crimtane or TileID.Obsidian => 55,
			TileID.Meteorite => 50,
			TileID.Cobalt or TileID.Palladium => 100, TileID.Mythril or TileID.Orichalcum => 110, TileID.Adamantite or TileID.Titanium => 150, TileID.Chlorophyte => 200, TileID.LihzahrdBrick => 210,
			_ => 0,
		};

		private static bool Tunnel(int sx, int sy, int gx, int gy, int power, out string why)
		{
			why = null; int n = Math.Max(Math.Abs(gx - sx), Math.Abs(gy - sy)); if (n == 0) return true;
			for (int i = 0; i <= n; i++)
			{
				int x = sx + (int)Math.Round((gx - sx) * (double)i / n), y = sy + (int)Math.Round((gy - sy) * (double)i / n);
				for (int dx = 0; dx <= 1; dx++) for (int dy = 0; dy <= 2; dy++)
					{
						int xx = x + dx, yy = y - dy; if (!TileNav.InBounds(xx, yy)) { why = "out of the world"; return false; }
						Tile t = Main.tile[xx, yy];
						if (t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava) { why = $"lava at ({xx},{yy})"; return false; }
						if (t.HasTile && Main.tileSolid[t.TileType] && PickNeed(t.TileType) > power) { why = $"{TileID.Search.GetName(t.TileType)} at ({xx},{yy}) needs pick power {PickNeed(t.TileType)}"; return false; }
					}
			}
			return true;
		}

		/// <summary>foot: a player walks, jumps, falls (24 rows), swims or climbs a hanging rope there. build: it gets there with the kit's blocks, platforms or rope (pillar or ladder up to 30 rows, any drop on a rope, a bridge of 12).
		/// dig: a straight two-wide tunnel with the kit's pickaxe gets there. none: none of these with this kit.</summary>
		private static object Label(JObject j)
		{
			int sx = (int)j["x0"], sy = (int)j["y0"], gx = (int)j["x1"], gy = (int)j["y1"], jump = (int?)j["jump"] ?? 6;
			var kit = j["kit"] as JObject ?? new JObject();
			int blocks = (int?)kit["block"] ?? 0, plats = (int?)kit["platform"] ?? 0, rope = (int?)kit["rope"] ?? 0, power = 0;
			if (kit["pickaxe"] != null) { int pt = ItemByName((string)kit["pickaxe"]); power = pt > 0 ? Math.Max(1, ContentSamples.ItemsByType[pt].pick) : 35; }
			var o = new JObject { ["pick_power"] = power };
			bool foot = Reach(sx, sy, gx, gy, jump, 24, 5, out int e1); o["foot"] = foot; o["expanded"] = e1;
			bool build = false;
			if (!foot && blocks + plats + rope >= 6)
			{
				int up = Math.Min(30, Math.Max(jump, Math.Max(blocks + plats, rope))), fall = rope >= 10 ? 400 : 24, gap = Math.Min(12, Math.Max(5, blocks + plats));
				build = Reach(sx, sy, gx, gy, up, fall, gap, out int e2); o["build_expanded"] = e2;
			}
			o["build"] = build;
			bool dig = false; string why = null;
			if (!foot && !build && power > 0) dig = Tunnel(sx, sy, gx, gy, power, out why);
			o["dig"] = dig; if (why != null) o["dig_blocked"] = why;
			o["label"] = foot ? "foot" : build ? "build" : dig ? "dig" : "none";
			return o;
		}
	}
}
