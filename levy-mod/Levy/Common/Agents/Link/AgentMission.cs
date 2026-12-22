using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Mission control: a page the operator opens in a browser on the hosting PC to watch every agent at once (GET /mission?token=ADMIN), and the read-only data it polls.
	///   GET /mission?token=T                         the page (Mission.html in the mod; LEVY_MISSION_HTML=path serves a file instead, for development)
	///   POST /admin/mission_state {chat_since}        the world, every agent (position, HP, action, script and progress, last call, last say, notable events), human players, the chat feed after line chat_since
	///   GET  /admin/mission_map?scale=N&amp;explored=1   the world map PNG (no agent marks: the page draws them), cached for <see cref="MapCacheSec"/> s
	///   GET  /admin/mission_map?x=&amp;y=&amp;w=&amp;h=        a crop at one tile per pixel (the follow view)
	///   POST /admin/mission_act {op, ...}             experiment mode only (<see cref="AgentMode.Experiment"/>): tiles, clear, spawn, say, pause, resume. Each is a "t":"op" line in run.jsonl.
	/// Everything needs the admin token. Nothing here runs per tick: the read-outs are written where they happen (an event, a tool call, a say line) and the map is drawn only when the page asks.
	/// </summary>
	public static class AgentMission
	{
		/// <summary>Event kinds left out of an agent's notable list (frequent, or shown elsewhere: chat is the feed, action_done is the action line).</summary>
		private static readonly HashSet<string> Quiet = new() { "hit", "enemy_seen", "script_progress", "report", "paused", "resumed", "world_paused", "action_done", "chat", "timer", "test", "test_private", "test_quiet" };
		public const int RecentMax = 16;
		public const double MapCacheSec = 12;

		/// <summary>Any thread: an event an agent got; the notable ones are kept for the page.</summary>
		public static void NoteEvent(Agent a, AgentEvent e)
		{
			if (e == null || Quiet.Contains(e.Kind)) return;
			lock (a.Recent) { a.Recent.Add(e); if (a.Recent.Count > RecentMax) a.Recent.RemoveAt(0); }
		}

		/// <summary>An acting tool call (status, look, read_chat and waits are left out, as in the run record).</summary>
		public static void NoteCall(Agent a, string tool, JObject args)
		{
			string s = args == null || !args.HasValues ? "" : args.ToString(Formatting.None);
			if (s.Length > 140) s = s.Substring(0, 140) + "...";
			a.LastToolArgs = s; a.LastTool = tool; a.LastToolTick = Main.GameUpdateCount;
		}

		// ------------------------------------------------------------------------------------------------ the page
		private static byte[] _page;
		public static byte[] Page()
		{
			string dev = Environment.GetEnvironmentVariable("LEVY_MISSION_HTML");
			if (!string.IsNullOrEmpty(dev) && System.IO.File.Exists(dev)) return System.IO.File.ReadAllBytes(dev);
			return _page ??= ModContent.GetInstance<global::Levy.Levy>().GetFileBytes("Common/Agents/Link/Mission.html");
		}

		/// <summary>The address the operator opens (written into tokens.json and the server log).</summary>
		public static string Url() => $"http://127.0.0.1:{AgentMode.Port}/mission?token={AgentMode.AdminToken}";

		// ------------------------------------------------------------------------------------------------ state
		private static double Secs(uint ticks) => Math.Round((Main.GameUpdateCount - ticks) / 60.0, 1);

		public static string Clock()
		{
			double t = Main.time + (Main.dayTime ? 0 : 54000.0);
			double h = (4.5 + t / 3600.0) % 24.0;
			int hh = (int)h, mm = (int)((h - hh) * 60);
			return $"{hh:D2}:{mm:D2}";
		}

		private static string Layer(float tileY)
		{
			if (tileY < Main.worldSurface * 0.35) return "space";
			if (tileY < Main.worldSurface) return "surface";
			if (tileY < Main.rockLayer) return "underground";
			if (tileY < Main.maxTilesY - 200) return "caverns";
			return "underworld";
		}

		/// <summary>Main thread: everything the page shows, in one answer.</summary>
		public static JObject State(JObject j)
		{
			var agents = new JArray();
			foreach (var a in AgentRegistry.Snapshot())
			{
				var p = a.Position; var n = a.Npc; var rec = a.Record; var b = a.Body;
				bool dead = rec != null && rec.Dead;
				var o = new JObject
				{
					["id"] = a.Id, ["name"] = a.Name, ["color"] = "#" + AgentChat.Hex(a.LevyId),
					["x"] = p.HasValue ? Math.Round(p.Value.X / 16, 1) : null, ["y"] = p.HasValue ? Math.Round(p.Value.Y / 16, 1) : null,
					["layer"] = p.HasValue ? Layer(p.Value.Y / 16) : null,
					["hp"] = dead ? 0 : n?.life ?? rec?.CurrentHp ?? 0, ["hp_max"] = n?.lifeMax ?? rec?.MaxHp ?? 0, ["dead"] = dead, ["respawn_s"] = dead ? (int)Math.Ceiling(rec.RespawnTimer / 60.0) : 0,
					["action"] = b?.IsBusy == true ? b.CurrentAction : null,
					["script"] = a.Script != null && !a.Script.Finished ? a.Script.Name : null, ["progress"] = AgentRunRecorder.ScriptProgress(a),
					["last_script"] = (a.Script == null || a.Script.Finished) && a.LastScript != null ? $"{a.LastScript["name"]} {a.LastScript["status"]}: {a.LastScript["reason"]}" : null,
					["holding"] = Held(a),
					["last_tool"] = a.LastTool, ["last_tool_args"] = a.LastToolArgs, ["last_tool_s"] = a.LastTool != null ? Secs(a.LastToolTick) : null,
					["last_call_s"] = a.LastCallUtc == default ? null : Math.Round((DateTime.UtcNow - a.LastCallUtc).TotalSeconds, 1),
					["say"] = a.LastSay, ["say_s"] = a.LastSay != null ? Secs(a.LastSayTick) : null,
					["stopped"] = a.Stopped, ["holding_world"] = a.HoldingWorld,
				};
				var ev = new JArray();
				lock (a.Recent) for (int i = a.Recent.Count - 1; i >= 0; i--) { var e = a.Recent[i]; ev.Add(new JObject { ["kind"] = e.Kind, ["text"] = e.Text, ["s"] = Secs(e.Tick) }); }
				o["events"] = ev;
				agents.Add(o);
			}
			var humans = new JArray();
			foreach (var (slot, name) in AgentWorldDriver.HumanSlots())
			{
				var pl = slot >= 0 && slot < Main.maxPlayers ? Main.player[slot] : null; if (pl == null || !pl.active) continue;
				humans.Add(new JObject { ["name"] = name, ["x"] = Math.Round(pl.Center.X / 16, 1), ["y"] = Math.Round(pl.Center.Y / 16, 1), ["hp"] = pl.statLife, ["hp_max"] = pl.statLifeMax2, ["dead"] = pl.dead });
			}
			// NPCs: every boss, and the rest inside the box the page is looking at (view: [x0, y0, x1, y1] in tiles, at most 400 x 300), levies left out (agents are drawn above)
			var npcs = new JArray(); var vb = j?["view"] as JArray; int vx0 = 0, vy0 = 0, vx1 = -1, vy1 = -1;
			if (vb != null && vb.Count == 4) { vx0 = (int)vb[0]; vy0 = (int)vb[1]; vx1 = Math.Min((int)vb[2], vx0 + 400); vy1 = Math.Min((int)vb[3], vy0 + 300); }
			for (int i = 0; i < Main.maxNPCs && npcs.Count < 120; i++)
			{
				var np = Main.npc[i]; if (!np.active || np.ModNPC is Content.NPCs.SoldierNPC) continue;
				float tx = np.Center.X / 16, ty = np.Center.Y / 16;
				bool boss = np.boss || NPCID.Sets.ShouldBeCountedAsBoss[np.type];
				if (!boss && !(tx >= vx0 && tx <= vx1 && ty >= vy0 && ty <= vy1)) continue;
				npcs.Add(new JObject { ["x"] = Math.Round(tx, 1), ["y"] = Math.Round(ty, 1), ["name"] = np.GivenOrTypeName, ["boss"] = boss, ["friendly"] = np.friendly || np.townNPC || NPCID.Sets.CountsAsCritter[np.type], ["hp"] = np.life, ["hp_max"] = np.lifeMax });
			}
			long since = (long?)j?["chat_since"] ?? -1; var chat = new JArray(); long next;
			lock (AgentWorldDriver.Chat)
			{
				var c = AgentWorldDriver.Chat; long first = AgentWorldDriver.ChatTotal - c.Count; next = AgentWorldDriver.ChatTotal;
				long from = since < 0 ? Math.Max(first, next - 60) : Math.Max(first, since);
				for (long k = from; k < next; k++) { var l = c[(int)(k - first)]; chat.Add(new JObject { ["n"] = k, ["from"] = l.From, ["text"] = l.Text, ["s"] = Secs(l.Tick) }); }
			}
			return new JObject
			{
				["world"] = new JObject { ["name"] = Main.worldName, ["w"] = Main.maxTilesX, ["h"] = Main.maxTilesY, ["surface"] = (int)Main.worldSurface, ["rock"] = (int)Main.rockLayer, ["spawn"] = new JArray(Main.spawnTileX, Main.spawnTileY) },
				["tick"] = Main.GameUpdateCount, ["clock"] = Clock(), ["day"] = Main.dayTime,
				["paused"] = AgentWorldDriver.WorldHeld, ["pause_reason"] = AgentWorldDriver.Paused ? AgentWorldDriver.PauseReason : AgentSp.PlayerPaused ? "the player paused the game" : null,
				["experiment"] = AgentMode.Experiment, ["run_dir"] = AgentRunRecorder.RunDir, ["map_ms"] = Math.Round(LastMapMs, 1),
				["agents"] = agents, ["humans"] = humans, ["npcs"] = npcs, ["chat"] = chat, ["chat_next"] = next,
			};
		}

		private static string Held(Agent a)
		{
			try
			{
				if (a.Body is Body.AgentBody ab && ab.SelectedSlot >= 0 && ab.SelectedSlot < ab.Bag.Length && !ab.Bag[ab.SelectedSlot].IsAir) return ab.Bag[ab.SelectedSlot].Name;
				var w = a.Record?.Gear?.Get(Soldiers.SoldierGear.SlotWeapon); return w != null && !w.IsAir ? w.Name : null;
			}
			catch (Exception) { return null; }
		}

		// ------------------------------------------------------------------------------------------------ map
		private static byte[] _map; private static string _mapKey; private static DateTime _mapAt; public static double LastMapMs;

		/// <summary>Tiles per pixel that keeps the whole-world map about 1400 pixels wide.</summary>
		public static int AutoScale() => Math.Clamp((int)Math.Ceiling(Main.maxTilesX / 1400.0), 1, 16);

		/// <summary>Main thread: the world map PNG, cached for <see cref="MapCacheSec"/> s (so several open pages, or a fast refresh, draw it once).</summary>
		public static byte[] WorldMap(int scale, bool explored)
		{
			if (scale <= 0) scale = AutoScale();
			string key = scale + "/" + explored;
			if (_map != null && key == _mapKey && (DateTime.UtcNow - _mapAt).TotalSeconds < MapCacheSec) return _map;
			long t0 = Stopwatch.GetTimestamp();
			_map = MapRender.WorldMap(new List<Agent>(), Math.Clamp(scale, 1, 16), explored); _mapKey = key; _mapAt = DateTime.UtcNow;
			LastMapMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
			return _map;
		}

		/// <summary>Main thread: a crop of the world at one tile per pixel (at most 400 x 300 tiles), for the follow view.</summary>
		public static byte[] Crop(int x0, int y0, int w, int h, bool explored)
		{
			w = Math.Clamp(w, 8, 400); h = Math.Clamp(h, 8, 300);
			var img = new byte[w * h * 3];
			for (int py = 0; py < h; py++)
				for (int px = 0; px < w; px++)
				{
					int x = x0 + px, y = y0 + py;
					Color c = x < 1 || y < 1 || x >= Main.maxTilesX - 1 || y >= Main.maxTilesY - 1 ? Color.Black : explored && !ExploredMap.Team.Seen(x, y) ? Color.Black : MapRender.TileColor(x, y);
					int i = (py * w + px) * 3; img[i] = c.R; img[i + 1] = c.G; img[i + 2] = c.B;
				}
			return MapRender.Png(w, h, img);
		}

		// ------------------------------------------------------------------------------------------------ experiment mode (operator interventions)
		public const int BoxMax = 120;
		public const string ExperimentOff = "experiment mode is off: start the server with LEVY_AGENT_EXPERIMENT=1 or \"experiment\": true in AgentMode.json";

		/// <summary>Main thread: one operator intervention. Refused unless experiment mode is on. Every one (and every refusal) is logged to the run record and the server log.</summary>
		public static object Act(JObject j)
		{
			string op = ((string)j["op"] ?? "").Trim().ToLowerInvariant();
			if (!AgentMode.Experiment) throw new InvalidOperationException(ExperimentOff);
			JObject res;
			try
			{
				res = op switch
				{
					"tiles" => PlaceBox(j),
					"clear" => ClearBox(j),
					"spawn" => Spawn(j),
					"say" => AgentAdmin.HighCommandSay(j) as JObject,
					"pause" => Do(() => AgentWorldDriver.Pause("mission control")),
					"resume" => Do(() => AgentWorldDriver.Resume("mission control")),
					_ => throw new ArgumentException("unknown op '" + op + "': tiles, clear, spawn, say, pause or resume"),
				};
			}
			catch (Exception e) { AgentRunRecorder.Operator(op, j, new JObject { ["error"] = e.Message }); throw; }
			AgentRunRecorder.Operator(op, j, res);
			return res;
		}

		private static JObject Do(Action f) { f(); return new JObject { ["paused"] = AgentWorldDriver.Paused }; }

		private static (int x0, int y0, int x1, int y1) Box(JObject j)
		{
			int x0 = (int?)j["x0"] ?? throw new ArgumentException("x0"), y0 = (int?)j["y0"] ?? throw new ArgumentException("y0");
			int x1 = (int?)j["x1"] ?? x0, y1 = (int?)j["y1"] ?? y0;
			if (x1 < x0) (x0, x1) = (x1, x0); if (y1 < y0) (y0, y1) = (y1, y0);
			x0 = Math.Max(x0, 10); y0 = Math.Max(y0, 10); x1 = Math.Min(x1, Main.maxTilesX - 11); y1 = Math.Min(y1, Main.maxTilesY - 11);
			if (x1 < x0 || y1 < y0) throw new ArgumentException("the box is outside the world");
			if (x1 - x0 + 1 > BoxMax || y1 - y0 + 1 > BoxMax) throw new ArgumentException($"the box is larger than {BoxMax} x {BoxMax} tiles");
			return (x0, y0, x1, y1);
		}

		private static void Sync(int x0, int y0, int x1, int y1)
		{
			WorldGen.RangeFrame(x0 - 1, y0 - 1, x1 + 1, y1 + 1);
			if (Main.netMode != NetmodeID.Server) return;
			for (int y = y0 - 1; y <= y1 + 1; y += 20) for (int x = x0 - 1; x <= x1 + 1; x += 20)
					NetMessage.SendTileSquare(-1, x, y, Math.Min(20, x1 + 2 - x), Math.Min(20, y1 + 2 - y));
		}

		/// <summary>{x0,y0,x1,y1, item: a block item's name or id (its tile is placed), wall: a wall item (optional)}: fills the box; tiles already there stay.</summary>
		private static JObject PlaceBox(JObject j)
		{
			var (x0, y0, x1, y1) = Box(j);
			int tile = -1, style = 0, wall = -1; string tname = null, wname = null;
			if (j["item"] != null && (string)j["item"] != "")
			{
				var it = new Item(); it.SetDefaults(Scripts.BuildScript.ItemOf(j["item"]));
				if (it.createTile < 0) throw new ArgumentException(it.Name + " does not place a tile");
				tile = it.createTile; style = it.placeStyle; tname = it.Name;
			}
			if (j["wall"] != null && (string)j["wall"] != "")
			{
				var it = new Item(); it.SetDefaults(Scripts.BuildScript.ItemOf(j["wall"]));
				if (it.createWall <= 0) throw new ArgumentException(it.Name + " does not place a wall");
				wall = it.createWall; wname = it.Name;
			}
			if (tile < 0 && wall < 0) throw new ArgumentException("tiles: give item (a block) and/or wall");
			int placed = 0, walls = 0;
			for (int y = y0; y <= y1; y++)
				for (int x = x0; x <= x1; x++)
				{
					if (wall > 0 && Main.tile[x, y].WallType == 0) { WorldGen.PlaceWall(x, y, wall, true); if (Main.tile[x, y].WallType == wall) walls++; }
					if (tile >= 0 && !Main.tile[x, y].HasTile) { WorldGen.PlaceTile(x, y, tile, true, true, -1, style); if (Main.tile[x, y].HasTile) placed++; }
				}
			Sync(x0, y0, x1, y1);
			return new JObject { ["box"] = new JArray(x0, y0, x1, y1), ["tile"] = tname, ["wall"] = wname, ["placed"] = placed, ["walls"] = walls };
		}

		/// <summary>{x0,y0,x1,y1, walls: true, liquid: true}: removes every tile in the box (no drops), and the walls and liquid when asked.</summary>
		private static JObject ClearBox(JObject j)
		{
			var (x0, y0, x1, y1) = Box(j);
			bool walls = (bool?)j["walls"] ?? false, liquid = (bool?)j["liquid"] ?? false;
			int cleared = 0;
			for (int y = y0; y <= y1; y++)
				for (int x = x0; x <= x1; x++)
				{
					var t = Main.tile[x, y];
					if (t.HasTile)
					{
						WorldGen.KillTile(x, y, false, false, true);
						t = Main.tile[x, y]; if (t.HasTile) t.ClearTile();
						cleared++;
					}
					if (walls && t.WallType > 0) { t.WallType = 0; }
					if (liquid && t.LiquidAmount > 0) { t.LiquidAmount = 0; }
				}
			Sync(x0, y0, x1, y1);
			return new JObject { ["box"] = new JArray(x0, y0, x1, y1), ["cleared"] = cleared, ["walls"] = walls, ["liquid"] = liquid };
		}

		/// <summary>An NPC type by id, internal name (EyeofCthulhu, CalamityMod/DesertScourgeHead) or the name the game shows (any case).</summary>
		public static int NpcOf(JToken t)
		{
			if (t == null) throw new ArgumentException("npc: a name or an id");
			if (t.Type == JTokenType.Integer) return (int)t;
			string s = ((string)t ?? "").Trim();
			if (int.TryParse(s, out int id)) return id;
			if (NPCID.Search.TryGetId(s, out id)) return id;
			if (s.Contains('/') && ModContent.TryFind<ModNPC>(s, out var mn)) return mn.Type;
			foreach (var kv in ContentSamples.NpcsByNetId) if (kv.Key > 0 && string.Equals(Lang.GetNPCNameValue(kv.Key), s, StringComparison.OrdinalIgnoreCase)) return kv.Key;
			foreach (var kv in ContentSamples.NpcsByNetId) if (kv.Key > 0 && string.Equals(kv.Value.ModNPC?.Name ?? "", s, StringComparison.OrdinalIgnoreCase)) return kv.Key;
			throw new ArgumentException("no NPC named '" + s + "'");
		}

		/// <summary>{x, y (tiles), npc: name or id, count (1-20)}: spawns NPCs standing at the point.</summary>
		private static JObject Spawn(JObject j)
		{
			int x = (int?)j["x"] ?? throw new ArgumentException("x"), y = (int?)j["y"] ?? throw new ArgumentException("y");
			if (!WorldGen.InWorld(x, y, 10)) throw new ArgumentException("the point is outside the world");
			int type = NpcOf(j["npc"]); if (type <= 0 || type >= NPCLoader.NPCCount) throw new ArgumentException("no NPC with id " + type);
			int count = Math.Clamp((int?)j["count"] ?? 1, 1, 20);
			var made = new JArray();
			for (int k = 0; k < count; k++)
			{
				int i = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), x * 16 + 8 + (k - count / 2) * 24, y * 16, type);
				if (i < 0 || i >= Main.maxNPCs) continue;
				Main.npc[i].netUpdate = true;
				if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
				made.Add(i);
			}
			return new JObject { ["npc"] = Lang.GetNPCNameValue(type), ["type"] = type, ["at"] = new JArray(x, y), ["spawned"] = made.Count, ["indices"] = made };
		}
	}
}
