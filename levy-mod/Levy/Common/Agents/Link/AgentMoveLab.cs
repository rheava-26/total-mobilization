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
	/// The movement pass lab (agentlink_test.py --only-move): an obstacle course of one short station per terrain feature, a per-trial tracker (time, distance walked, falls, deaths, stuck spells, liquids),
	/// random start / goal pairs on the ShipWorld's own terrain, and an oracle that says whether a player with the body's jump could walk, jump, fall, swim or climb a rope from one tile to another
	/// (written apart from the route planner, so a refusal can be judged). Lab only: inert without LEVY_AGENTLINK_LAB=1.
	/// </summary>
	public sealed class AgentMoveLab : ModSystem
	{
		// ---------------------------------------------------------------- tracker
		private sealed class Track
		{
			public string Agent; public bool On; public int Ticks, AirTicks, WetTicks, LavaTicks, HoneyTicks, StuckTicks, StuckSpells, StuckMax, CurStuck, MinLife = int.MaxValue, Deaths, Fall0, FallDmg0, Jumps; public double Path; public Vector2 Prev, Anchor; public int AnchorTick; public bool WasDead;
			public readonly Dictionary<string, int> StuckWhy = new(); public readonly List<int[]> Samples = new(); public int MaxDepth = int.MinValue;
			public readonly List<(int T, string P)> Prog = new(); public string LastProg;   // the running action's progress words whenever they change (sampled every 15 ticks)
			public readonly List<string> Fine = new();   // LEVY_MOVETRACE=N: the body's exact state every N ticks (the last 150)
			public readonly List<string> Fight = new(); public string LastFight;   // the combat AI's state whenever it changes (sampled every 30 ticks, the last 60)
			public long Leash0, Ignored0;
			// breath: the lowest meter, ticks with the head under water (Collision.DrownCollision), the longest such stretch, the drowning losses, and deaths that came while drowning
			public int MinBreath = int.MaxValue, HeadTicks, CurDive, MaxDive, Drown0, DrownDmg0, DrownDeaths, LastDrownTick = -1000, LastDrownHits; public long SurfaceN0;
		}
		private static readonly Dictionary<string, Track> _tr = new();
		private static readonly List<(int X, int Y0, int Y1)> _falls = new(); // maintained waterfalls: the column is held full of water, the corridor floor kept dry
		private static readonly List<(int X0, int X1, int Y)> _drains = new();

		public static void Register()
		{
			AgentAdmin.Extra["lab_move_setup"] = Setup;
			AgentAdmin.Extra["lab_move_course"] = Course;
			AgentAdmin.Extra["lab_move_kit"] = Kit;
			AgentAdmin.Extra["lab_breath"] = j =>
			{
				// (breath) the breath switches at run time (LEVY_BREATH, LEVY_BREATHPLAN, LEVY_BREATHLOW) and what the guard did
				if (j["on"] != null) Body.BreathGuard.On = (bool)j["on"]; if (j["plan"] != null) Body.BreathGuard.PlanOn = (bool)j["plan"]; if (j["event"] != null) Body.BreathGuard.EventOn = (bool)j["event"];
				if ((bool?)j["clear"] == true) Body.BreathGuard.Log.Clear();
				return new JObject { ["on"] = Body.BreathGuard.On, ["plan"] = Body.BreathGuard.PlanOn, ["event"] = Body.BreathGuard.EventOn, ["surfacings"] = Body.BreathGuard.Surfacings, ["futile"] = Body.BreathGuard.Futile, ["events"] = Body.BreathGuard.Events,
					["dive_cuts_route"] = PathSearch.StatDiveCuts, ["dive_cuts_trip"] = Body.Wayfinder.DiveCuts, ["log"] = new JArray(Body.BreathGuard.Log) };
			};
			AgentAdmin.Extra["lab_move_track"] = TrackCmd;
			AgentAdmin.Extra["lab_move_pairs"] = Pairs;
			AgentAdmin.Extra["lab_move_oracle"] = j => Oracle((int)j["x0"], (int)j["y0"], (int)j["x1"], (int)j["y1"], (int?)j["jump"] ?? 5, (int?)j["safe_fall"] ?? 25);
			AgentAdmin.Extra["lab_move_info"] = j => new JObject { ["max_x"] = Main.maxTilesX, ["max_y"] = Main.maxTilesY, ["surface"] = (int)Main.worldSurface, ["rock"] = (int)Main.rockLayer, ["spawn"] = new JArray(Main.spawnTileX, Main.spawnTileY), ["underworld"] = Main.UnderworldLayer };
			// the route search run at once for the agent's own abilities, from one tile to another: status, nodes and the waypoints with their kinds
			AgentAdmin.Extra["lab_move_route"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body");
				var ps = new PathSearch(700, 500);
				bool began = ps.Begin(TileNav.BottomCentre((int)j["x0"], (int)j["y0"]), TileNav.BottomCentre((int)j["x1"], (int)j["y1"]), s.AgentAbilities, false, 1.2f);
				if (began) ps.Step((int?)j["nodes"] ?? 200000);
				var pts = new List<Vector2>(); var kinds = new List<byte>(); bool built = began && ps.BuildPath(pts, kinds);
				return new JObject { ["began"] = began, ["status"] = ps.Status.ToString(), ["expanded"] = ps.Expanded, ["agent_nav"] = s.AgentAbilities?.AgentNav ?? false, ["pts"] = new JArray(pts.Select((p, i) => new JArray((int)(p.X / 16f), (int)((p.Y - 1f) / 16f), i < kinds.Count ? kinds[i] : -1))) };
			};
			// Ada's freezes (movepass2): put the body in one of the candidate states on a flat floor (x, floor row f) and report where it is; the client then tries hold, jump and go_to
			//  wedge_head: a stone block in the body's top row; wedge_feet: a block in its feet row (a block inside the box, as falling sand or a placed block leaves it); sand: three sand blocks dropped on its head;
			//  edge: the body put over a 2-wide hole three deep, its box resting by 3 px on the floor's edge; slope: the floor under the body sloped
			AgentAdmin.Extra["lab_move_freeze"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body"); var n = s.NPC;
				string mode = (string)j["mode"]; int x = (int)j["x"], f = (int)j["f"]; RoutePlanner.Edits++;
				void Frame(int x0, int x1, int y0, int y1) { for (int xx = x0; xx <= x1; xx++) for (int yy = y0; yy <= y1; yy++) WorldGen.SquareTileFrame(xx, yy, true); }
				s.AgentTeleport(TileNav.BottomCentre(x, f - 1));
				switch (mode)
				{
					case "wedge_head": Stone(x, f - 3); Main.tile[x, f - 3].WallType = 0; Frame(x - 1, x + 1, f - 4, f - 2); break;
					case "wedge_feet": Stone(x, f - 1); Frame(x - 1, x + 1, f - 2, f); break;
					case "sand": for (int k = 0; k < 3; k++) { Set(x, f - 6 - k, TileID.Sand); } Frame(x - 1, x + 1, f - 9, f - 5); for (int k = 0; k < 3; k++) WorldGen.SquareTileFrame(x, f - 6 - k, true); break;
					case "edge": Box(x, x + 1, f, f + 2, Open); Frame(x - 1, x + 2, f - 1, f + 3); n.position.X = x * 16 - 3f; n.position.Y = f * 16 - n.height; n.velocity = Vector2.Zero; break;
					case "slope": { Tile t = Main.tile[x, f]; t.Slope = Terraria.ID.SlopeType.SlopeDownRight; Tile t2 = Main.tile[x + 1, f]; t2.Slope = Terraria.ID.SlopeType.SlopeDownRight; Frame(x - 1, x + 2, f - 1, f + 1); break; }
					default: throw new ArgumentException("mode: wedge_head | wedge_feet | sand | edge | slope");
				}
				if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, x - 2, f - 10, 6, 14);
				return new JObject { ["x"] = n.Center.X / 16f, ["feet_y"] = (n.Bottom.Y - 1f) / 16f, ["vy"] = n.velocity.Y, ["solid_in_box"] = Collision.SolidCollision(n.position, n.width, n.height) };
			};
			// what could hurt a body on a trip (movepass2: walk02's unexplained deaths): hostiles, traps, spikes, boulders, explosives and lava in the box of start and goal (plus a margin)
			AgentAdmin.Extra["lab_move_hazards"] = j =>
			{
				int x0 = Math.Min((int)j["x0"], (int)j["x1"]) - 12, x1 = Math.Max((int)j["x0"], (int)j["x1"]) + 12, y0 = Math.Min((int)j["y0"], (int)j["y1"]) - 12, y1 = Math.Max((int)j["y0"], (int)j["y1"]) + 12;
				var tiles = new Dictionary<string, int>(); var first = new Dictionary<string, string>();
				for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
				{
					if (!TileNav.InBounds(x, y)) continue; Tile t = Main.tile[x, y]; string k = null;
					if (t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava) k = "lava";
					else if (t.HasTile) switch (t.TileType) { case TileID.Spikes: case TileID.WoodenSpikes: k = "spikes"; break; case TileID.Traps: k = "trap"; break; case TileID.PressurePlates: k = "pressure_plate"; break; case TileID.Boulder: k = "boulder"; break; case TileID.Explosives: k = "explosives"; break; case TileID.LandMine: k = "land_mine"; break; case TileID.GeyserTrap: k = "geyser"; break; } if (k == null && t.HasTile && PathSearch.Spike(x, y)) k = "touch_damage:" + t.TileType;
					if (k == null) continue; tiles[k] = (tiles.TryGetValue(k, out int c) ? c : 0) + 1; if (!first.ContainsKey(k)) first[k] = $"({x},{y})";
				}
				var mobs = new JArray();
				for (int i = 0; i < Main.maxNPCs; i++) { var n = Main.npc[i]; if (!n.active || n.friendly || n.townNPC || n.damage <= 0) continue; int tx = (int)(n.Center.X / 16f), ty = (int)(n.Center.Y / 16f); if (tx >= x0 - 30 && tx <= x1 + 30 && ty >= y0 - 30 && ty <= y1 + 30) mobs.Add($"{n.TypeName} ({tx},{ty}) dmg {n.damage}"); }
				return new JObject { ["tiles"] = new JObject(tiles.Select(kv => new JProperty(kv.Key, kv.Value + " first " + first[kv.Key]))), ["hostiles"] = mobs };
			};
			// a hostile that comes on screen the moment the body is in the air over a drop (solo c3's fall: a Giant Worm came on screen at the top of explore's jump): armed here, fired by PostUpdateEverything once
			AgentAdmin.Extra["lab_spawn_when_airborne"] = j =>
			{
				if ((bool?)j["status"] == true) return _air == null ? null : new JObject { ["armed"] = !_air.Fired, ["fired_tick"] = _air.FiredTick, ["at"] = _air.At, ["drop"] = _air.Drop, ["who"] = _air.Who };
				if ((bool?)j["off"] == true) { _air = null; return true; }
				_air = new AirSpawn { Agent = (string)j["agent"], Type = (int)j["type"], Dx = (int?)j["dx"] ?? 6, Dy = (int?)j["dy"] ?? -2, MinDrop = (int?)j["min_drop"] ?? 10, Delay = (int?)j["delay"] ?? 0, AnyCol = (bool?)j["any_col"] ?? false };
				return true;
			};
			AgentAdmin.Extra["lab_move_debug"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body");
				return new JObject { ["route"] = s.DebugRoute(), ["still"] = s.StillReason(), ["planner"] = RoutePlanner.StatSummary(), ["log"] = new JArray(RoutePlanner.Log.Skip(Math.Max(0, RoutePlanner.Log.Count - 4))) };
			};
		}

		private sealed class AirSpawn { public string Agent, At; public int Type, Dx, Dy, MinDrop, Delay, Drop, Who = -1, Ticks; public bool Fired, AnyCol; public uint FiredTick; }
		private static AirSpawn _air;
		private static void AirSpawnTick()
		{
			var w = _air; if (w == null || w.Fired) return;
			var a = AgentRegistry.ById(w.Agent); var n = a?.Npc; if (n == null) return;
			if (++w.Ticks < w.Delay || n.velocity.Y == 0f || n.wet) return;
			int x = (int)(n.Center.X / 16f), y = (int)(n.Bottom.Y / 16f), d = 0;
			while (d < 120 && TileNav.InBounds(x, y + d) && !TileNav.IsFloor(x, y + d)) d++;
			if (w.AnyCol)   // (the deepest drop under any column the body's box covers: a body digging down beside a hole is over it by a few px; realgoto x3 cases)
				for (int cx = (int)(n.position.X / 16f); cx <= (int)((n.position.X + n.width - 1f) / 16f); cx++) { int dd = 0; while (dd < 120 && TileNav.InBounds(cx, y + dd) && !TileNav.IsFloor(cx, y + dd)) dd++; if (dd > d) d = dd; }
			if (d < w.MinDrop) return;
			int i = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (x + w.Dx) * 16 + 8, (y + w.Dy) * 16, w.Type);
			w.Fired = true; w.FiredTick = Main.GameUpdateCount; w.Drop = d; w.At = $"({x},{y})"; w.Who = i;
			if (i >= 0 && i < Main.maxNPCs) { Main.npc[i].SpawnedFromStatue = true; Main.npc[i].timeLeft = 100000000; Main.npc[i].netUpdate = true; }
		}

		public override void PostUpdateEverything()
		{
			if (!AgentLinkLab.On || Main.netMode == NetmodeID.MultiplayerClient) return;
			AirSpawnTick();
			foreach (var (x, y0, y1) in _falls)
				for (int y = y0; y <= y1; y++) { Tile t = Main.tile[x, y]; if (!t.HasTile) { t.LiquidType = LiquidID.Water; t.LiquidAmount = 255; } }
			foreach (var (x0, x1, y) in _drains)
				for (int x = x0; x <= x1; x++) for (int yy = y - 2; yy <= y; yy++) { bool col = _falls.Any(f => f.X == x && yy >= f.Y0 && yy <= f.Y1); if (!col) { Tile t = Main.tile[x, yy]; if (t.LiquidAmount > 0) t.LiquidAmount = 0; } }
			foreach (var t in _tr.Values)
			{
				if (!t.On) continue;
				var a = AgentRegistry.ById(t.Agent); var rec = a?.Record; var n = a?.Npc;
				t.Ticks++;
				bool dead = rec == null || rec.Dead || n == null;
				if (dead) { if (!t.WasDead) { t.Deaths++; if (t.Ticks - t.LastDrownTick <= 60) t.DrownDeaths++; } t.WasDead = true; continue; }
				t.WasDead = false;
				var s = a.Soldier;
				float d = Vector2.Distance(t.Prev, n.Center); if (t.Prev != Vector2.Zero && d < 96f) t.Path += d; t.Prev = n.Center;
				if (n.velocity.Y != 0f) t.AirTicks++;
				if (n.wet && !n.lavaWet && !n.honeyWet) t.WetTicks++; if (n.lavaWet) t.LavaTicks++; if (n.honeyWet) t.HoneyTicks++;
				t.MinLife = Math.Min(t.MinLife, n.life);
				if (s?.Dummy != null)
				{
					t.MinBreath = Math.Min(t.MinBreath, s.Dummy.breath);
					if (Collision.DrownCollision(n.position, n.width, n.height, 1f)) { t.HeadTicks++; if (++t.CurDive > t.MaxDive) t.MaxDive = t.CurDive; } else t.CurDive = 0;
					if (s.DrownHits != t.LastDrownHits) { t.LastDrownHits = s.DrownHits; t.LastDrownTick = t.Ticks; }
				}
				int fy = (int)(n.Bottom.Y / 16f); if (fy > t.MaxDepth) t.MaxDepth = fy;
				if (t.Ticks % 30 == 0 && s != null)
				{
					string ft = s.LeashTrace((int)Main.GameUpdateCount); string key = System.Text.RegularExpressions.Regex.Replace(ft, @"\d+s|\d+t", "");
					if (key != t.LastFight || t.Ticks % 300 == 0) { t.LastFight = key; t.Fight.Add($"t{t.Ticks} {ft}"); if (t.Fight.Count > 60) t.Fight.RemoveAt(0); }
				}
				if (t.Ticks % 30 == 0) t.Samples.Add(new[] { t.Ticks, (int)(n.Center.X / 16f), (int)((n.Bottom.Y - 1f) / 16f) });
				if (MoveTraceEvery > 0 && t.Ticks % MoveTraceEvery == 0 && s != null) { t.Fine.Add(FineLine(t.Ticks, a, s, n)); if (t.Fine.Count > 300) t.Fine.RemoveAt(150); }
				if (t.Ticks % 15 == 0 && a.Body is Body.AgentBody ab0)
				{
					string pg = (ab0.CurrentAction ?? "-") + ": " + (ab0.CurrentProgress ?? "") + (a.Script != null ? " [script]" : "");
					if (pg != t.LastProg) { t.LastProg = pg; if (t.Prog.Count < 80) t.Prog.Add((t.Ticks, pg.Length > 200 ? pg.Substring(0, 200) : pg)); }
				}
				// a stuck spell: the body (or its script) wants to move and has stayed within a tile for two seconds or more
				bool busy = (a.Body?.IsBusy ?? false) || a.Script != null;
				if (Vector2.Distance(n.Center, t.Anchor) > 16f || !busy) { if (t.CurStuck >= 120) { t.StuckSpells++; } t.CurStuck = 0; t.Anchor = n.Center; t.AnchorTick = t.Ticks; }
				else
				{
					t.CurStuck++;
					if (t.CurStuck >= 120) { t.StuckTicks++; if (t.CurStuck > t.StuckMax) t.StuckMax = t.CurStuck; if (t.CurStuck % 30 == 0 && s != null) { string w = s.StillReason() + " act=" + (a.Body?.CurrentAction ?? "-"); t.StuckWhy[w] = (t.StuckWhy.TryGetValue(w, out int c) ? c : 0) + 1; } }
				}
			}
		}

		private static readonly int MoveTraceEvery = int.TryParse(Environment.GetEnvironmentVariable("LEVY_MOVETRACE"), out int mte) ? mte : 0;
		/// <summary>One line of the fine trace: the box, speed, ground, still reason, goal, the executor's next waypoint and the tiles under and beside the body.</summary>
		private static string FineLine(int tick, Agent a, Content.NPCs.SoldierNPC s, NPC n)
		{
			int x0 = (int)(n.position.X / 16f) - 1, x1 = (int)((n.position.X + n.width) / 16f) + 1, yb = (int)((n.Bottom.Y + 1f) / 16f), yt = (int)(n.position.Y / 16f);
			string rows = "";
			for (int y = yt; y <= yb; y++) { rows += y + ":"; for (int x = x0; x <= x1; x++) { var tt = Main.tile[x, y]; rows += !tt.HasTile ? (tt.LiquidAmount > 0 ? "~" : ".") : TileNav.IsPlatform(x, y) ? "=" : Main.tileSolid[tt.TileType] ? (tt.IsHalfBlock ? "h" : (int)tt.Slope != 0 ? "/" : "#") : "f"; } rows += " "; }
			var b = a.Body as Body.AgentBody; var wp = s.AgentNextWaypoint;
			return $"t{tick} px {n.position.X:0.0},{n.position.Y:0.0} v {n.velocity.X:0.00},{n.velocity.Y:0.00} gr {(s.AgentGrounded ? 1 : 0)} wet {(n.wet ? 1 : 0)} {s.StillReason()} [{s.DbgStage} j{s.DbgJump} bw{s.BlockWhy}] goal {(b?.Goal is Vector2 g ? $"{g.X:0},{g.Y:0}" : "-")} wp {(wp is Vector2 w ? $"{w.X:0},{w.Y:0}" : "-")} act {b?.CurrentAction ?? "-"} x{x0} {rows}";
		}
		private static readonly Dictionary<string, long> _hits0 = new();
		private static object TrackCmd(JObject j)
		{
			string id = (string)j["agent"]; var a = AgentRegistry.ById(id) ?? throw new ArgumentException("no agent");
			if ((bool?)j["start"] == true)
			{
				var s = a.Soldier; var n = a.Npc;
				_tr[id] = new Track { Agent = id, On = true, Fall0 = s?.FallHits ?? 0, FallDmg0 = s?.FallDamageTotal ?? 0, Prev = n?.Center ?? Vector2.Zero, Anchor = n?.Center ?? Vector2.Zero, Leash0 = Content.NPCs.SoldierNPC.LeashWriteOffs, Ignored0 = Scripts.ScriptRun.FightsIgnored, Drown0 = s?.DrownHits ?? 0, DrownDmg0 = s?.DrownDamageTotal ?? 0, LastDrownHits = s?.DrownHits ?? 0, SurfaceN0 = Body.BreathGuard.Surfacings };
				Body.BuildUpAction.LastTrace.Clear(); Body.DigToAction.LastTrace.Clear();
				_hits0.Clear(); foreach (var kv in SwitchHits.Counts) _hits0[kv.Key] = kv.Value;
				return true;
			}
			if (!_tr.TryGetValue(id, out var t)) return null;
			if ((bool?)j["stop"] == true) { t.On = false; if (t.CurStuck >= 120) t.StuckSpells++; t.CurStuck = 0; }
			var sol = a.Soldier;
			var o = new JObject
			{
				["ticks"] = t.Ticks, ["path_tiles"] = Math.Round(t.Path / 16.0, 1), ["air_ticks"] = t.AirTicks, ["wet_ticks"] = t.WetTicks, ["lava_ticks"] = t.LavaTicks, ["honey_ticks"] = t.HoneyTicks,
				["falls"] = (sol?.FallHits ?? t.Fall0) - t.Fall0, ["fall_damage"] = (sol?.FallDamageTotal ?? t.FallDmg0) - t.FallDmg0, ["min_life"] = t.MinLife == int.MaxValue ? -1 : t.MinLife, ["deaths"] = t.Deaths,
				["min_breath"] = t.MinBreath == int.MaxValue ? -1 : t.MinBreath, ["head_wet_ticks"] = t.HeadTicks, ["max_dive_ticks"] = t.MaxDive, ["drown_hits"] = (sol?.DrownHits ?? t.Drown0) - t.Drown0, ["drown_damage"] = (sol?.DrownDamageTotal ?? t.DrownDmg0) - t.DrownDmg0, ["drown_deaths"] = t.DrownDeaths,
				["surfacings"] = Body.BreathGuard.Surfacings - t.SurfaceN0, ["breath_log"] = new JArray(Body.BreathGuard.Log.Skip(Math.Max(0, Body.BreathGuard.Log.Count - 12))),
				["stuck_ticks"] = t.StuckTicks, ["stuck_spells"] = t.StuckSpells, ["stuck_max_ticks"] = t.StuckMax, ["max_feet_y"] = t.MaxDepth,
				["stuck_why"] = new JObject(t.StuckWhy.OrderByDescending(kv => kv.Value).Take(4).Select(kv => new JProperty(kv.Key.Length > 160 ? kv.Key.Substring(0, 160) : kv.Key, kv.Value))),
				["samples"] = new JArray(t.Samples.Select(p => new JArray(p[0], p[1], p[2]))),
				["progress"] = new JArray(t.Prog.Select(p => new JArray(p.T, p.P))),
				["climb_trace"] = new JArray(Body.BuildUpAction.LastTrace.Skip(Math.Max(0, Body.BuildUpAction.LastTrace.Count - 16))),
				["dig_trace"] = new JArray(Body.DigToAction.LastTrace.Skip(Math.Max(0, Body.DigToAction.LastTrace.Count - 24))),
				["move_trace"] = new JArray(t.Fine),
				["fight_trace"] = new JArray(t.Fight),
				["fight"] = new JObject { ["write_offs"] = Content.NPCs.SoldierNPC.LeashWriteOffs - t.Leash0, ["ignored"] = Scripts.ScriptRun.FightsIgnored - t.Ignored0, ["last"] = sol?.LeashLast ?? "", ["would"] = Content.NPCs.SoldierNPC.LeashWouldWriteOff, ["max_productive_stall_s"] = Content.NPCs.SoldierNPC.LeashMaxProductiveStall / 60.0, ["stall_ends"] = new JObject(Content.NPCs.SoldierNPC.LeashStallEnds.OrderBy(kv => kv.Key).Select(kv => new JProperty(kv.Key.ToString(), kv.Value))) },
				["switch_hits"] = new JObject(SwitchHits.Counts.Where(kv => kv.Value != (_hits0.TryGetValue(kv.Key, out long h0) ? h0 : 0)).OrderBy(kv => kv.Key).Select(kv => new JProperty(kv.Key, kv.Value - (_hits0.TryGetValue(kv.Key, out long h1) ? h1 : 0)))),
			};
			o["travel"] = $"trips={Body.TravelAction.Trips} work={Body.TravelAction.WorkTrips} walked={Body.TravelAction.Walked} legs={Body.TravelAction.LegsRun} legFails={Body.TravelAction.LegFails} idleAborts={Body.TravelAction.IdleAborts} hops={Body.TravelAction.Hops} planMs={Body.TravelAction.PlanMs:0} plans={Body.Wayfinder.Plans} nodes={Body.Wayfinder.NodesTotal} last: {Body.TravelAction.LastPlan}";
			o["plans"] = new JArray(Body.TravelAction.PlanLog.Skip(Math.Max(0, Body.TravelAction.PlanLog.Count - 24))); Body.TravelAction.PlanLog.Clear();
			if (sol != null) { o["route_dbg"] = sol.DebugRoute(); o["life"] = sol.NPC.life; o["life_max"] = sol.NPC.lifeMax; o["jump_tiles"] = sol.AgentAbilities?.JumpTiles ?? -1; o["gap_tiles"] = sol.AgentAbilities?.GapTiles ?? -1; o["run"] = sol.AgentAbilities?.MaxRunSpeed ?? -1f; }
			return o;
		}

		// ---------------------------------------------------------------- the course's agent and its bag
		private static object Setup(JObject j)
		{
			string id = (string)j["id"] ?? "m1"; int x = (int)j["x"], y = (int)j["y"];
			var have = AgentRegistry.ById(id);
			if (have != null) return new JObject { ["token"] = have.Token, ["id"] = id, ["levy_id"] = have.LevyId };
			var rec = AgentAdmin.NewLevy((string)j["name"] ?? "Pvt. Mover", new Vector2(x * 16 + 8, y * 16 + 16), ItemID.CopperShortsword, false);
			if (rec == null) throw new InvalidOperationException("levy did not spawn");
			var a = AgentRegistry.Add(id, rec.Name, rec.Id, null);
			AgentRunRecorder.WriteTokens();
			if (a.Body == null) throw new InvalidOperationException("no real body for the new agent");
			return new JObject { ["token"] = a.Token, ["id"] = a.Id, ["levy_id"] = rec.Id };
		}

		/// <summary>Empties the bag (the held weapon stays) and gives the listed items: [[item, count], ...].</summary>
		private static object Kit(JObject j)
		{
			var a = AgentRegistry.ById((string)j["agent"]); var ab = a?.Body as Body.AgentBody ?? throw new ArgumentException("no real body");
			for (int i = 0; i < ab.Bag.Length; i++) if (!ab.Bag[i].IsAir && ab.Bag[i].type != ItemID.CopperShortsword) ab.Bag[i].TurnToAir();
			var o = new JArray();
			if (j["items"] is JArray items)
				foreach (var it in items) { var item = new Item(); item.SetDefaults((int)it[0]); item.stack = (int)it[1]; ab.Inv.AddToBag(item); o.Add(item.Name + " x" + item.stack); }
			return o;
		}

		// ---------------------------------------------------------------- course
		private static void Stone(int x, int y) { Tile t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = TileID.Stone; t.WallType = WallID.Stone; }
		private static void Set(int x, int y, ushort type) { Tile t = Main.tile[x, y]; ushort w = t.WallType; t.ClearEverything(); t.HasTile = true; t.TileType = type; t.WallType = w; }
		private static void Open(int x, int y) { Tile t = Main.tile[x, y]; t.ClearEverything(); t.WallType = WallID.Stone; }
		private static void Liquid(int x, int y, int kind, int amount = 255) { Tile t = Main.tile[x, y]; t.LiquidType = kind; t.LiquidAmount = (byte)amount; }
		private static void Box(int x0, int x1, int y0, int y1, Action<int, int> f) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) f(x, y); }

		private sealed class St { public string Id; public int X0, W, F; public Point Start, Goal; public JObject Extra = new(); }

		private static object Course(JObject j)
		{
			_falls.Clear(); _drains.Clear(); RoutePlanner.Edits++;
			int X = (int?)j["x"] ?? 3000, Xmax = (int?)j["x_max"] ?? 3940;
			// set "mp4r2": the movepass4r-2 stations only, on a row of their own (the default course and the real-terrain pairs around it stay as they were)
			bool set2 = (string)j["set"] == "mp4r2", setAir = (string)j["set"] == "air", setBreath = (string)j["set"] == "breath";
			int[] rowF = set2 || setAir || setBreath ? new[] { (int?)j["f1"] ?? 730 } : new[] { (int?)j["f1"] ?? 470, (int?)j["f2"] ?? 600 }; const int Up = 26, Down = 48;
			var list = new List<St>(); int row = 0, cx = X;
			// the rows: solid stone first, then each station is carved into its own cell
			foreach (int f in rowF) Box(X - 3, Xmax + 3, f - Up - 3, f + Down + 3, Stone);
			St Cell(string id, int w)
			{
				if (cx + w + 2 > Xmax) { row++; cx = X; if (row >= rowF.Length) throw new InvalidOperationException("the course does not fit: widen x_max"); }
				var s = new St { Id = id, X0 = cx, W = w, F = rowF[row] };
				Box(cx, cx + w - 1, s.F - Up, s.F - 1, Open);
				cx += w + 3; list.Add(s); return s;
			}
			Point P(int x, int y) => new Point(x, y);

			if (setBreath)
			{
				// (breath) water a player swims on one breath or does not: a flooded tunnel 150 long sealed by rock, with a dry chamber at each end (the only way: the dry way over it is filled in, and the trials carry no pickaxe)
				void Tunnel(St s, int len, int pocketAt)
				{
					int x0 = s.X0, f = s.F, a = x0 + 9, b = a + len;
					Box(x0 + 12, x0 + s.W - 13, f - Up, f - 1, Stone);                       // the dry way over the top, filled in
					Box(a, b, f + 1, f + 6, Open); Box(a, b, f + 1, f + 6, (x, y) => Liquid(x, y, LiquidID.Water));   // the tunnel, 6 tall, full (4 tall, the body walked its floor and stuck: the swim is what is measured)
					Box(a, a + 2, f, f, Open); Box(a, a + 2, f, f, (x, y) => Liquid(x, y, LiquidID.Water));        // the way down into it from the start chamber
					Box(b - 2, b, f, f, Open); Box(b - 2, b, f, f, (x, y) => Liquid(x, y, LiquidID.Water));        // and up out of it into the goal chamber
					if (pocketAt > 0) Box(a + pocketAt, a + pocketAt + 4, f - 3, f, Open);                                    // an air bell over the tunnel
					s.Start = P(x0 + 4, f - 1); s.Goal = P(s.X0 + s.W - 5, f - 1); s.Extra["tunnel"] = new JArray(a, b, f + 1, f + 6);
				}
				Tunnel(Cell("dive_sealed", 168), 150, 0);
				Tunnel(Cell("dive_pocket", 110), 92, 44);
				{ // a pool 8 wide and 30 deep: an idle body set down at its bottom
					var s = Cell("pool_idle", 22); int x0 = s.X0, f = s.F;
					Box(x0 + 6, x0 + 13, f, f + 29, Open); Box(x0 + 6, x0 + 13, f, f + 29, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 9, f + 29); s.Goal = P(x0 + 3, f - 1);
				}
				{ // the same pool: a dig_to its floor's far corner (the goal is under water: the body goes down, works, and comes up for air)
					var s = Cell("pool_dig", 22); int x0 = s.X0, f = s.F;
					Box(x0 + 6, x0 + 13, f, f + 29, Open); Box(x0 + 6, x0 + 13, f, f + 29, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 13, f + 33);
				}
			}
			else if (setAir)
			{
				{ // (combatleash) a jump across a gap 5 wide and 44 deep: a fall into it kills; a hostile comes close while the body is over it (lab_spawn_when_airborne)
					var s = Cell("gap_deep", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 16, x0 + 20, f, f + 44, Open);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 32, f - 1); s.Extra["bottom"] = new JArray(x0 + 18, f + 44);
				}
				{ // an idle body with a slime across a shaft 3 wide and 44 deep (a fall that kills): Levy's own chase must stop at the edge (rc328 respawn section)
					var s = Cell("idle_shaft", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 12, x0 + 14, f, f + 44, Open);
					s.Start = P(x0 + 26, f - 1); s.Goal = P(x0 + 4, f - 1); s.Extra["bottom"] = new JArray(x0 + 13, f + 44);
				}
				{ // the same gap with its far side three rows higher: the jump lands only while the body keeps going
					var s = Cell("gap_deep_up", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 16, x0 + 20, f, f + 44, Open); Box(x0 + 21, x0 + 39, f - 3, f - 1, Stone);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 32, f - 4); s.Extra["bottom"] = new JArray(x0 + 18, f + 44);
				}
			}
			else if (!set2)
			{
				{ // a pit covered by a row of wood platforms (walk across; drop through on purpose)
					var s = Cell("plat_pit", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 12, x0 + 23, f, f + 11, Open); Box(x0 + 12, x0 + 23, f, f, (x, y) => Set(x, y, TileID.Platforms));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 34, f - 1); s.Extra["bottom"] = new JArray(x0 + 17, f + 11);
				}
				{ // a platform ladder up a shaft: a platform every four rows, a ledge at the top
					var s = Cell("plat_ladder", 26); int x0 = s.X0, f = s.F;
					Box(x0 + 14, x0 + 25, f - 20, f - 1, Stone);
					for (int y = f - 4; y >= f - 20; y -= 4) Box(x0 + 10, x0 + 13, y, y, (x, yy) => Set(x, yy, TileID.Platforms));
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 20, f - 21);
				}
				{ // platforms laid as a diagonal staircase (one up, one over), sloped as a player's platform stairs are
					var s = Cell("plat_stairs", 32); int x0 = s.X0, f = s.F;
					Box(x0 + 20, x0 + 31, f - 12, f - 1, Stone);
					for (int k = 0; k < 12; k++) { Set(x0 + 8 + k, f - 1 - k, TileID.Platforms); Tile t = Main.tile[x0 + 8 + k, f - 1 - k]; t.Slope = Terraria.ID.SlopeType.SlopeDownLeft; }
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 25, f - 13);
				}
				{ // a rope down a 3-wide shaft 30 deep (a fall that hurts), hanging from the cell's roof
					var s = Cell("rope_shaft", 24); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 12, f, f + 29, Open);
					Box(x0 + 11, x0 + 11, f - Up, f + 29, (x, y) => Set(x, y, TileID.Rope));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 11, f + 29); s.Extra["top"] = new JArray(x0 + 4, f - 1); s.Extra["rope_x"] = x0 + 11;
				}
				{ // a vine rope (natural-looking climbable) up out of a 2-wide shaft 14 deep
					var s = Cell("vinerope_shaft", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 9, x0 + 10, f, f + 13, Open);
					Box(x0 + 9, x0 + 9, f - 2, f + 13, (x, y) => Set(x, y, 353));
					Box(x0 + 9, x0 + 9, f - 3, f - 3, Stone);
					s.Start = P(x0 + 9, f + 13); s.Goal = P(x0 + 4, f - 1);
				}
				{ // a 2-wide hellevator, dry, 45 deep: a fall that kills
					var s = Cell("hell2_dry", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 9, x0 + 10, f, f + 44, Open);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 9, f + 44);
				}
				{ // the same with six rows of water at the bottom: the water breaks the fall
					var s = Cell("hell2_water", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 9, x0 + 10, f, f + 44, Open); Box(x0 + 9, x0 + 10, f + 39, f + 44, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 9, f + 44);
				}
				{ // a 1-wide shaft 20 deep: the body (20 px) does not fit
					var s = Cell("hell1", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 9, x0 + 9, f, f + 19, Open);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 9, f + 19);
				}
				{ // solid stairs up 10 rows, each step's top sloped
					var s = Cell("stairs", 32); int x0 = s.X0, f = s.F;
					for (int k = 0; k < 10; k++) { Box(x0 + 8 + k, x0 + 8 + k, f - 1 - k, f - 1, Stone); Tile t = Main.tile[x0 + 8 + k, f - 1 - k]; t.Slope = Terraria.ID.SlopeType.SlopeDownLeft; }
					Box(x0 + 18, x0 + 31, f - 10, f - 1, Stone);
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 25, f - 11);
				}
				{ // half-block steps (half a tile at a time)
					var s = Cell("half_blocks", 28); int x0 = s.X0, f = s.F;
					for (int k = 0; k < 8; k++) { int top = f - 1 - k / 2; Box(x0 + 8 + k, x0 + 8 + k, top, f - 1, Stone); if (k % 2 == 1) { Tile t = Main.tile[x0 + 8 + k, top]; t.IsHalfBlock = true; } }
					Box(x0 + 16, x0 + 27, f - 4, f - 1, Stone);
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 22, f - 5);
				}
				{ // a 3-tall tunnel 24 long through rock
					var s = Cell("tunnel3", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 8, x0 + 31, f - Up, f - 1, Stone); Box(x0 + 8, x0 + 31, f - 3, f - 1, Open);
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 36, f - 1);
				}
				{ // a 2-tall tunnel: the body (3 tiles tall) does not fit
					var s = Cell("tunnel2", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 8, x0 + 31, f - Up, f - 1, Stone); Box(x0 + 8, x0 + 31, f - 2, f - 1, Open);
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 36, f - 1);
				}
				{ // a 2-high step under a low ceiling (5 rows over the low floor)
					var s = Cell("low_ceiling", 30); int x0 = s.X0, f = s.F;
					Box(x0 + 5, x0 + 29, f - Up, f - 6, Stone); Box(x0 + 15, x0 + 29, f - 2, f - 1, Stone);
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 24, f - 3);
				}
				{ // a 5-wide gap over a 20-deep pit: a running jump
					var s = Cell("gap_runup", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 16, x0 + 20, f, f + 19, Open);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 32, f - 1);
				}
				{ // a ledge 8 high: too high to jump; blocks, platforms or rope
					var s = Cell("ledge_high", 30); int x0 = s.X0, f = s.F;
					Box(x0 + 15, x0 + 29, f - 8, f - 1, Stone);
					s.Start = P(x0 + 5, f - 1); s.Goal = P(x0 + 22, f - 9);
				}
				{ // shallow water: a one-row trench full of water across the way
					var s = Cell("water_shallow", 30); int x0 = s.X0, f = s.F;
					Box(x0 + 8, x0 + 21, f, f, Open); Box(x0 + 8, x0 + 21, f, f, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 26, f - 1);
				}
				{ // deep water: a pool 16 wide and 8 deep to swim across
					var s = Cell("water_deep", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 25, f, f + 7, Open); Box(x0 + 10, x0 + 25, f, f + 7, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 33, f - 1);
				}
				{ // a 3-wide shaft 16 deep full of water: swim up and out
					var s = Cell("water_shaft", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 8, x0 + 10, f, f + 15, Open); Box(x0 + 8, x0 + 10, f, f + 15, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 9, f + 15); s.Goal = P(x0 + 3, f - 1);
				}
				{ // a waterfall across a 6-tall corridor (the lab holds the column full and the floor dry)
					var s = Cell("waterfall", 30); int x0 = s.X0, f = s.F;
					Box(x0, x0 + 29, f - Up, f - 7, Stone);
					_falls.Add((x0 + 15, f - 6, f - 1)); _falls.Add((x0 + 16, f - 6, f - 1)); _drains.Add((x0, x0 + 29, f - 1));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 26, f - 1);
				}
				{ // lava: a 3-wide lava pool in the floor on the way
					var s = Cell("lava_gap", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 18, x0 + 20, f, f + 2, Open); Box(x0 + 18, x0 + 20, f, f + 2, (x, y) => Liquid(x, y, LiquidID.Lava));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 34, f - 1);
				}
				{ // lava next to the way: a lava pit below a ledge beside the walk (the walk itself is dry)
					var s = Cell("lava_beside", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 26, x0 + 34, f, f + 3, Open); Box(x0 + 26, x0 + 34, f + 2, f + 3, (x, y) => Liquid(x, y, LiquidID.Lava));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 22, f - 1);
				}
				{ // honey: a pool 8 wide and 3 deep
					var s = Cell("honey", 30); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 17, f, f + 2, Open); Box(x0 + 10, x0 + 17, f, f + 2, (x, y) => Liquid(x, y, LiquidID.Honey));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 25, f - 1);
				}
				{ // a house with closed doors: out of it, and into it
					var s = Cell("doors", 44); int x0 = s.X0, f = s.F;
					Box(x0 + 14, x0 + 14, f - 9, f - 1, Stone); Box(x0 + 30, x0 + 30, f - 9, f - 1, Stone); Box(x0 + 14, x0 + 30, f - 9, f - 9, Stone);
					Box(x0 + 14, x0 + 14, f - 3, f - 1, Open); Box(x0 + 30, x0 + 30, f - 3, f - 1, Open);
					bool d1 = WorldGen.PlaceTile(x0 + 14, f - 2, TileID.ClosedDoor, true, true); bool d2 = WorldGen.PlaceTile(x0 + 30, f - 2, TileID.ClosedDoor, true, true);
					s.Extra["doors_placed"] = new JArray(d1 && Main.tile[x0 + 14, f - 2].TileType == TileID.ClosedDoor, d2 && Main.tile[x0 + 30, f - 2].TileType == TileID.ClosedDoor);
					s.Start = P(x0 + 22, f - 1); s.Goal = P(x0 + 39, f - 1); s.Extra["outside_w"] = new JArray(x0 + 4, f - 1);
				}
				{ // a tree on grass in the way
					var s = Cell("tree", 30); int x0 = s.X0, f = s.F;
					Box(x0, x0 + 29, f, f, (x, y) => Set(x, y, TileID.Grass)); Box(x0, x0 + 29, f + 1, f + 2, (x, y) => Set(x, y, TileID.Dirt));
					bool tr = WorldGen.GrowTree(x0 + 15, f); s.Extra["tree"] = tr && Main.tile[x0 + 15, f - 1].TileType == TileID.Trees;
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 26, f - 1);
				}
				{ // vines hanging into a 6-tall corridor from a grass roof
					var s = Cell("vines", 30); int x0 = s.X0, f = s.F;
					Box(x0, x0 + 29, f - Up, f - 7, Stone); Box(x0, x0 + 29, f - 7, f - 7, (x, y) => Set(x, y, TileID.Grass));
					Box(x0 + 10, x0 + 20, f - 6, f - 3, (x, y) => Set(x, y, TileID.Vines));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 26, f - 1);
				}
				{ // sand over a tunnel: a sand plug in a 3-tall tunnel with a sand column above it
					var s = Cell("sand_tunnel", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 30, f - Up, f - 1, Stone); Box(x0 + 10, x0 + 30, f - 3, f - 1, Open);
					Box(x0 + 17, x0 + 21, f - 12, f - 1, (x, y) => Set(x, y, TileID.Sand));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 35, f - 1);
				}
				{ // a minecart track to cross
					var s = Cell("minecart", 30); int x0 = s.X0, f = s.F;
					var ok = new JArray(); for (int x = x0 + 10; x <= x0 + 20; x++) ok.Add(WorldGen.PlaceTile(x, f - 1, TileID.MinecartTrack, true, true));
					s.Extra["track"] = Main.tile[x0 + 15, f - 1].TileType == TileID.MinecartTrack;
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 26, f - 1);
				}
				{ // thin ice over a 15-deep pit; a ledge six up to drop from onto it
					var s = Cell("thin_ice", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 12, x0 + 27, f, f + 14, Open); Box(x0 + 12, x0 + 27, f, f, (x, y) => Set(x, y, (ushort)162));
					Box(x0, x0 + 8, f - 6, f - 1, Stone);
					s.Start = P(x0 + 4, f - 7); s.Goal = P(x0 + 34, f - 1); s.Extra["on_ice"] = new JArray(x0 + 20, f - 1);
				}
				{ // a cobweb patch across the way
					var s = Cell("cobweb", 30); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 19, f - 4, f - 1, (x, y) => Set(x, y, TileID.Cobweb));
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 26, f - 1);
				}
				{ // a deep fall made safe: a platform every eight rows down a 4-wide shaft 45 deep
					var s = Cell("fall_safe", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 8, x0 + 11, f, f + 44, Open);
					for (int y = f + 7; y < f + 44; y += 8) Box(x0 + 8, x0 + 11, y, y, (x, yy) => Set(x, yy, TileID.Platforms));
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 9, f + 44);
				}
				{ // the same fall with nothing to break it: lethal
					var s = Cell("fall_lethal", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 8, x0 + 11, f, f + 44, Open);
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 9, f + 44);
				}
				{ // trapped at the bottom of a 3-wide pit 8 deep
					var s = Cell("pit_trapped", 24); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 12, f, f + 7, Open);
					s.Start = P(x0 + 11, f + 7); s.Goal = P(x0 + 19, f - 1);
				}
				{ // standing in shallow water, digging straight down
					var s = Cell("dig_wet", 30); int x0 = s.X0, f = s.F;
					Box(x0 + 8, x0 + 21, f, f, Open); Box(x0 + 8, x0 + 21, f, f, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 14, f); s.Goal = P(x0 + 14, f + 12);
				}
				{ // a shaft 20 deep to climb out of
					var s = Cell("shaft20", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 9, x0 + 10, f, f + 19, Open);
					s.Start = P(x0 + 9, f + 19); s.Goal = P(x0 + 4, f - 1);
				}
				{ // a pit covered by platforms where the far floor is three rows lower: the goal is below the platforms, the way is across them and down the step
					var s = Cell("plat_pit_low", 42); int x0 = s.X0, f = s.F;
					Box(x0 + 12, x0 + 23, f, f + 11, Open); Box(x0 + 12, x0 + 23, f, f, (x, y) => Set(x, y, TileID.Platforms)); Box(x0 + 26, x0 + 41, f, f + 2, Open);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 35, f + 2);
				}
				{ // a floor with 1-wide holes six deep every four tiles (a cave floor's cracks): the body is wider than a hole
					var s = Cell("floor_cracks", 40); int x0 = s.X0, f = s.F;
					for (int x = x0 + 8; x <= x0 + 32; x += 4) Box(x, x, f, f + 5, Open);
					s.Start = P(x0 + 3, f - 1); s.Goal = P(x0 + 37, f - 1);
				}
				{ // standing over a 1-wide hole ten deep (the body rests on both edges)
					var s = Cell("perch", 34); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 10, f, f + 9, Open);
					s.Start = P(x0 + 10, f - 1); s.Goal = P(x0 + 28, f - 1);
				}
				{ // a 2-wide notch two deep in the floor; the body is put down over its near column, held up by the edge of the floor beside it (Ada's 'drop of 2 tiles below but the body never falls')
					var s = Cell("notch", 34); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 11, f, f + 1, Open);
					s.Start = P(x0 + 10, f - 1); s.Goal = P(x0 + 26, f - 1); s.Extra["notch_x"] = new JArray(x0 + 10, x0 + 11);
				}
				{ // a 3-deep pocket whose floor is sloped (world gen slopes cave floors): the body rests on a slope, off the tile grid, and must jump out
					var s = Cell("slope_pit", 30); int x0 = s.X0, f = s.F;
					Box(x0 + 10, x0 + 13, f, f + 2, Open);
					{ Tile t = Main.tile[x0 + 10, f + 3]; t.Slope = Terraria.ID.SlopeType.SlopeDownRight; } { Tile t = Main.tile[x0 + 11, f + 3]; t.Slope = Terraria.ID.SlopeType.SlopeDownRight; }
					{ Tile t = Main.tile[x0 + 12, f + 3]; t.Slope = Terraria.ID.SlopeType.SlopeDownLeft; } { Tile t = Main.tile[x0 + 13, f + 3]; t.Slope = Terraria.ID.SlopeType.SlopeDownLeft; }
					s.Start = P(x0 + 11, f + 2); s.Goal = P(x0 + 24, f - 1);
				}
				{ // a flat walk (the control)
					var s = Cell("flat", 30);
					s.Start = P(s.X0 + 3, s.F - 1); s.Goal = P(s.X0 + 26, s.F - 1);
				}
				// ---- travel that needs work (movepass2): a player digs, builds up or bridges with what the bag holds
				{ // a stone wall four thick from floor to ceiling across the corridor: no way round
					var s = Cell("wall_thick", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 16, x0 + 19, f - Up, f - 1, Stone);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 34, f - 1);
				}
				{ // the goal in a sealed pocket ten rows under the floor, off to the side: lower, and only reached by digging
					var s = Cell("pocket_low", 34); int x0 = s.X0, f = s.F;
					Box(x0 + 20, x0 + 24, f + 8, f + 10, Open);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 22, f + 10);
				}
				{ // a sheer cliff 12 high with the goal on top and no way up: build up (rope, platforms, blocks) or dig stairs into it
					var s = Cell("cliff_up", 34); int x0 = s.X0, f = s.F;
					Box(x0 + 14, x0 + 33, f - 12, f - 1, Stone);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 26, f - 13);
				}
				{ // a 14-wide gap over a 34-deep pit (a fall that hurts, and no way out of the bottom): bridge it
					var s = Cell("bridge_gap", 44); int x0 = s.X0, f = s.F;
					Box(x0 + 14, x0 + 27, f, f + 33, Open);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 38, f - 1);
				}
				{ // a two-thick wall with a walk round under it (down a step-pit and up stairs): the walk is about as quick, so the body walks
					var s = Cell("walk_round", 44); int x0 = s.X0, f = s.F;
					Box(x0 + 20, x0 + 21, f - Up, f - 1, Stone);
					Box(x0 + 12, x0 + 29, f, f + 3, Open);
					for (int k = 0; k < 3; k++) Box(x0 + 26 + k, x0 + 26 + k, f + 3 - k, f + 3, Stone);
					for (int k = 0; k < 3; k++) Box(x0 + 13 - k + 2, x0 + 13 - k + 2, f + 3 - k, f + 3, Stone);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 38, f - 1);
				}
				// ---- the movepass4 findings (movepass4r): one station each
				{ // a 3-tall tunnel with a 2-wide hole 10 deep across its floor: dig_to the far end (the steps over the hole have no floor; a player lays a block there)
					var s = Cell("dig_gap", 40); int x0 = s.X0, f = s.F;
					Box(x0 + 6, x0 + 33, f - Up, f - 1, Stone); Box(x0 + 6, x0 + 33, f - 3, f - 1, Open);
					Box(x0 + 18, x0 + 19, f, f + 9, Open);
					s.Start = P(x0 + 10, f - 1); s.Goal = P(x0 + 30, f - 1);
				}
				{ // a ledge one row higher across a 2-wide pit 12 deep: a hop over the gap onto it
					var s = Cell("hop_one", 34); int x0 = s.X0, f = s.F;
					Box(x0 + 12, x0 + 13, f, f + 11, Open); Box(x0 + 14, x0 + 33, f - 1, f - 1, Stone);
					s.Start = P(x0 + 4, f - 1); s.Goal = P(x0 + 26, f - 2);
				}
				{ // a mound five high whose top block overhangs a 2-wide notch: the jump from the notch onto the mound has that block over one edge of the body (the notch at (3225,406))
					var s = Cell("notch_lean", 30); int x0 = s.X0, f = s.F;
					Box(x0 + 4, x0 + 15, f - 5, f - 1, Stone); Box(x0 + 15, x0 + 15, f - 4, f - 1, Open); Box(x0 + 18, x0 + 29, f - 3, f - 1, Stone);
					s.Start = P(x0 + 16, f - 1); s.Goal = P(x0 + 9, f - 6);
				}
				{ // a stone slab six rows over the floor with a Work Bench standing on it: building up under it with blocks (the pillar mines what is overhead)
					var s = Cell("pillar_furniture", 26); int x0 = s.X0, f = s.F;
					Box(x0 + 4, x0 + 20, f - 7, f - 7, Stone);
					bool wb = WorldGen.PlaceTile(x0 + 10, f - 8, TileID.WorkBenches, true, true); s.Extra["bench"] = wb && Main.tile[x0 + 10, f - 8].TileType == TileID.WorkBenches;
					s.Start = P(x0 + 10, f - 1); s.Goal = P(x0 + 10, f - 11);
				}
			}
			else
			{
				// ---- the movepass4r-2 findings: one station each
				{ // a pool six deep whose banks rise two rows over the water: swim up and jump out onto the far bank (seg3-041's lake, the squad's water pockets)
					var s = Cell("lake_ledge", 36); int x0 = s.X0, f = s.F;
					Box(x0, x0 + 3, f - 2, f - 1, Stone); Box(x0 + 21, x0 + 35, f - 2, f - 1, Stone);
					Box(x0 + 4, x0 + 20, f, f + 5, Open); Box(x0 + 4, x0 + 20, f, f + 5, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 12, f + 5); s.Goal = P(x0 + 28, f - 3);
				}
				{ // the same pool roofed over on the water but for a 1-wide gap near the start and a 2-wide one at the far end: the 20 px body rises only through the wide one (seg3-041's route went up a 1-wide gap)
					var s = Cell("lake_gap", 36); int x0 = s.X0, f = s.F;
					Box(x0, x0 + 3, f - 2, f - 1, Stone); Box(x0 + 21, x0 + 35, f - 2, f - 1, Stone); Box(x0 + 4, x0 + 20, f - 2, f - 1, Stone);
					Box(x0 + 8, x0 + 8, f - 2, f - 1, Open); Box(x0 + 17, x0 + 18, f - 2, f - 1, Open);
					Box(x0 + 4, x0 + 20, f, f + 5, Open); Box(x0 + 4, x0 + 20, f, f + 5, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 7, f + 5); s.Goal = P(x0 + 28, f - 3);
				}
				{ // a pool whose far bank juts out over the water two rows high: from under the lip the body swims out to open water, rises and jumps up onto the bank (seg3-041's lake)
					var s = Cell("lake_lip", 36); int x0 = s.X0, f = s.F;
					Box(x0, x0 + 3, f - 3, f - 1, Stone); Box(x0 + 4, x0 + 24, f, f + 5, Open); Box(x0 + 4, x0 + 24, f, f + 5, (x, y) => Liquid(x, y, LiquidID.Water));
					Box(x0 + 19, x0 + 35, f - 2, f - 1, Stone);
					s.Start = P(x0 + 22, f + 5); s.Goal = P(x0 + 28, f - 3);
				}
				{ // a water pocket three deep and six wide, the body at its bottom: a block placed in the tile beside its head, which the 20 px body overlaps by 2 px (Montiago's place in a water pocket walked a tile, the route failed and the place with it)
					var s = Cell("place_pocket", 20); int x0 = s.X0, f = s.F;
					Box(x0, x0 + 19, f - Up, f - 1, Stone); Box(x0 + 7, x0 + 12, f - 3, f - 1, Open); Box(x0 + 7, x0 + 12, f - 3, f - 1, (x, y) => Liquid(x, y, LiquidID.Water));
					s.Start = P(x0 + 10, f - 1); s.Goal = P(x0 + 10, f - 1); s.Extra["place"] = new JArray(x0 + 9, f - 2);
				}
				{ // a 2-wide shaft fourteen deep with a torch every four rows in one column, the lowest where the body stands (a dig's torches): pillar out with blocks (Belle's pillar out of Ada's spawn shaft)
					var s = Cell("pillar_torch", 20); int x0 = s.X0, f = s.F;
					Box(x0 + 9, x0 + 10, f, f + 13, Open);
					int torches = 0; for (int y = f + 13; y >= f + 1; y -= 4) if (WorldGen.PlaceTile(x0 + 10, y, TileID.Torches, true, true) && Main.tile[x0 + 10, y].TileType == TileID.Torches) torches++;
					s.Extra["torches"] = torches;
					s.Start = P(x0 + 10, f + 13); s.Goal = P(x0 + 10, f - 1);
				}
				{ // grass with a tree on it, the body beside the trunk: dig_to a tile down and to the right, under the tree (five surface digs stopped on "something rests on it")
					var s = Cell("dig_tree", 30); int x0 = s.X0, f = s.F;
					Box(x0, x0 + 29, f, f, (x, y) => Set(x, y, TileID.Grass)); Box(x0, x0 + 29, f + 1, f + 14, (x, y) => Set(x, y, TileID.Dirt));
					Box(x0, x0 + 29, f - Up, f - 1, (x, y) => { Tile t = Main.tile[x, y]; t.WallType = 0; });   // (a tree does not grow in front of a wall)
					bool Tree() => Main.tile[x0 + 12, f - 1].HasTile && Main.tile[x0 + 12, f - 1].TileType == TileID.Trees;
					for (int k = 0; k < 8 && !Tree(); k++) { WorldGen.GrowTree(x0 + 12, f - 1); if (!Tree()) WorldGen.GrowTree(x0 + 12, f); }
					s.Extra["tree"] = Tree();
					s.Start = P(x0 + 11, f - 1); s.Goal = P(x0 + 18, f + 10);
				}
				{ // a pit twenty wide with a stone pillar standing two rows over the floor in its middle: bridge_to across (the bridge mines the pillar's top; seg1-077)
					var s = Cell("bridge_bump", 36); int x0 = s.X0, f = s.F;
					Box(x0 + 8, x0 + 27, f, f + 8, Open); Box(x0 + 17, x0 + 18, f - 2, f + 8, Stone);
					s.Start = P(x0 + 6, f - 1); s.Goal = P(x0 + 30, f - 1);
				}
			}
			foreach (var s in list) Box(s.X0 - 2, s.X0 + s.W + 1, s.F - Up - 2, s.F + Down + 2, (x, y) => WorldGen.SquareTileFrame(x, y, false));
			// framing can turn lab tiles (a platform beside air) into something else: the doors and track are checked after framing
			return new JObject
			{
				["stations"] = new JArray(list.Select(s => new JObject { ["id"] = s.Id, ["x0"] = s.X0, ["w"] = s.W, ["f"] = s.F, ["start"] = new JArray(s.Start.X, s.Start.Y), ["goal"] = new JArray(s.Goal.X, s.Goal.Y), ["extra"] = s.Extra, ["start_standable"] = TileNav.IsStandable(s.Start.X, s.Start.Y), ["goal_standable"] = TileNav.IsStandable(s.Goal.X, s.Goal.Y) })),
				["box"] = new JArray(X - 3, Xmax + 3, rowF[0] - Up - 3, rowF[row] + Down + 3),
			};
		}

		// ---------------------------------------------------------------- real terrain: random start / goal pairs
		private static bool Dry(int x, int y) => TileNav.IsStandable(x, y) && !Body.AgentWorld.Wet(x, y);
		private static bool PickIn(Random r, int x0, int x1, int y0, int y1, Func<int, int, bool> ok, out Point p, int tries = 400)
		{
			for (int k = 0; k < tries; k++)
			{
				int x = r.Next(x0, x1), y = r.Next(y0, y1);
				for (int dy = 0; dy < 30; dy++) if (TileNav.InBounds(x, y + dy) && ok(x, y + dy)) { p = new Point(x, y + dy); return true; }
			}
			p = default; return false;
		}

		/// <summary>Pairs on the world's own ground, outside the lab boxes: kind "surface", "underground" (dirt layer), "cavern" (rock layer), "chasm" (a start with a drop of 12+ rows within 6 tiles), each with a goal 20-90 tiles away on standable ground.</summary>
		private static object Pairs(JObject j)
		{
			int n = (int?)j["n"] ?? 20, seed = (int?)j["seed"] ?? 1; var r = new Random(seed);
			var avoid = new List<Rectangle>(); if (j["avoid"] is JArray av) foreach (var b in av) avoid.Add(new Rectangle((int)b[0], (int)b[2], (int)b[1] - (int)b[0], (int)b[3] - (int)b[2]));
			bool Clear(int x, int y) { foreach (var a in avoid) if (a.Contains(x, y) || Math.Abs(x - a.Center.X) < a.Width / 2 + 25 && y > a.Top - 25 && y < a.Bottom + 25) return false; return true; }
			int surf = (int)Main.worldSurface, rock = (int)Main.rockLayer, hell = Main.UnderworldLayer;
			string[] kinds = j["kinds"] is JArray ks ? ks.Select(k => (string)k).ToArray() : new[] { "surface", "underground", "cavern", "chasm" };
			var o = new JArray();
			for (int i = 0; i < n * 6 && o.Count < n; i++)
			{
				string kind = kinds[o.Count % kinds.Length]; Point s;
				bool ok = kind switch
				{
					"surface" => PickSurface(r, out s),
					"underground" => PickIn(r, 300, Main.maxTilesX - 300, surf + 5, rock, Dry, out s),
					"cavern" => PickIn(r, 300, Main.maxTilesX - 300, rock, hell - 60, Dry, out s),
					_ => PickIn(r, 300, Main.maxTilesX - 300, surf - 60, hell - 80, (x, y) => Dry(x, y) && Drop(x, y) >= 12, out s),
				};
				if (!ok || !Clear(s.X, s.Y)) continue;
				// the goal: standable, dry, 20-90 tiles off, found by a ring search at a random bearing (walkable: a cell the oracle reaches from the start on foot)
				Point g = default; bool gok = false;
				if ((bool?)j["walkable"] == true)
				{
					var cells = new List<Point>(); Oracle(s.X, s.Y, s.X, s.Y, (int?)j["jump"] ?? 6, (int?)j["safe_fall"] ?? 24, cells);
					var far = cells.Where(c => { double dd = Math.Sqrt((c.X - s.X) * (c.X - s.X) + (c.Y - s.Y) * (c.Y - s.Y)); return dd >= 20 && dd <= 90 && Clear(c.X, c.Y); }).ToList();
					if (far.Count == 0) continue;
					g = far[r.Next(far.Count)];
					o.Add(new JObject { ["kind"] = kind, ["start"] = new JArray(s.X, s.Y), ["goal"] = new JArray(g.X, g.Y), ["walkable"] = true });
					continue;
				}
				for (int t = 0; t < 200 && !gok; t++)
				{
					double ang = r.NextDouble() * Math.PI * 2, dist = 20 + r.NextDouble() * 70; if (kind == "surface") ang = r.Next(2) == 0 ? -0.15 + r.NextDouble() * 0.3 : Math.PI - 0.15 + r.NextDouble() * 0.3;
					int gx = s.X + (int)(Math.Cos(ang) * dist), gy = s.Y + (int)(Math.Sin(ang) * dist * (kind == "surface" ? 1 : 0.6));
					if (kind == "surface") { if (!PickSurfaceAt(gx, out g)) continue; gok = Clear(g.X, g.Y); continue; }
					for (int dy = -8; dy <= 8 && !gok; dy++) if (TileNav.InBounds(gx, gy + dy) && Dry(gx, gy + dy) && Clear(gx, gy + dy)) { g = new Point(gx, gy + dy); gok = true; }
				}
				if (!gok) continue;
				o.Add(new JObject { ["kind"] = kind, ["start"] = new JArray(s.X, s.Y), ["goal"] = new JArray(g.X, g.Y) });
			}
			return o;
		}
		private static int Drop(int x, int y)
		{
			int best = 0;
			for (int dx = -6; dx <= 6; dx++) { int c = x + dx, d = 0; if (!TileNav.InBounds(c, y)) continue; if (TileNav.IsFloor(c, y + 1)) continue; while (d < 60 && TileNav.InBounds(c, y + 1 + d) && !TileNav.IsFloor(c, y + 1 + d)) d++; best = Math.Max(best, d); }
			return best;
		}
		private static bool PickSurface(Random r, out Point p) { for (int k = 0; k < 200; k++) if (PickSurfaceAt(r.Next(320, Main.maxTilesX - 320), out p)) return true; p = default; return false; }
		private static bool PickSurfaceAt(int x, out Point p)
		{
			p = default; if (x < 50 || x > Main.maxTilesX - 50) return false;
			int y = Scripts.BodyScript.SurfaceAt(x);
			for (int dy = -3; dy <= 6; dy++) if (TileNav.InBounds(x, y + dy) && Dry(x, y + dy)) { p = new Point(x, y + dy); return true; }
			return false;
		}

		// ---------------------------------------------------------------- the oracle: what a player with this jump could do (walk, step, jump, gap jump, fall, swim, climb a rope)
		private static bool Clear3(int x, int y) => TileNav.IsBodyClear(x, y) && (TileNav.IsBodyClear(x - 1, y) || TileNav.IsBodyClear(x + 1, y));   // a player is 20 px wide: a 1-wide gap is closed to it
		private static bool Water(int x, int y) { for (int k = 0; k < 3; k++) { if (!TileNav.InBounds(x, y - k)) continue; Tile t = Main.tile[x, y - k]; if (t.LiquidAmount >= 100 && t.LiquidType != LiquidID.Lava) return true; } return false; }
		private static bool RopeAt(int x, int y) { for (int k = 0; k < 3; k++) if (Body.Ropes.IsRope(x, y - k)) return true; return false; }

		/// <summary>Breadth-first over feet cells within 160 tiles of the two ends. A node is a cell where the body fits (three clear rows, no lava) and that is standable, in water, or on a rope.</summary>
		public static JObject Oracle(int sx, int sy, int gx, int gy, int jump, int safeFall, List<Point> collect = null)
		{
			int ox = Math.Min(sx, gx) - 160, oy = Math.Min(sy, gy) - 120, w = Math.Abs(sx - gx) + 321, h = Math.Abs(sy - gy) + 241;
			var seen = new Dictionary<long, int>(); var q = new Queue<(int X, int Y, int D)>();
			long K(int x, int y) => ((long)x << 32) | (uint)y;
			bool InW(int x, int y) => x >= ox && y >= oy && x < ox + w && y < oy + h && TileNav.InBounds(x, y);
			bool Node(int x, int y) => InW(x, y) && Clear3(x, y) && (TileNav.IsStandable(x, y) || Water(x, y) || RopeAt(x, y));
			void Add(int x, int y, int d) { if (!Node(x, y)) return; long k = K(x, y); if (seen.ContainsKey(k)) return; seen[k] = d; q.Enqueue((x, y, d)); }
			Point snap(int x, int y) { if (Node(x, y)) return new Point(x, y); for (int k = 1; k <= 3; k++) if (Node(x, y + k)) return new Point(x, y + k); return new Point(x, y); }
			var s = snap(sx, sy); var g = snap(gx, gy);
			Add(s.X, s.Y, 0); int exp = 0;
			while (q.Count > 0 && exp < 400000)
			{
				var (x, y, d) = q.Dequeue(); exp++;
				if (collect == null && Math.Abs(x - g.X) <= 1 && Math.Abs(y - g.Y) <= 1) return new JObject { ["reachable"] = true, ["steps"] = d, ["expanded"] = exp };
				if (collect != null && TileNav.IsStandable(x, y) && !Water(x, y)) collect.Add(new Point(x, y));
				bool stand = TileNav.IsStandable(x, y), wet = Water(x, y), rope = RopeAt(x, y);
				if (stand)
				{
					foreach (int sd in new[] { -1, 1 })
					{
						Add(x + sd, y, d + 1);
						if (!TileNav.IsSolid(x, y - 3)) Add(x + sd, y - 1, d + 1);
						// walk off the edge: fall in the next column to the first floor or water
						if (Clear3(x + sd, y) && !TileNav.IsFloor(x + sd, y + 1)) FallTo(x + sd, y, d + 1);
						// gap jump: up to 4 columns, landing level or one up / down, four clear rows over the span
						for (int k = 2; k <= 5; k++) { int cx = x + sd * k; bool clr = true; for (int m = 1; m <= k && clr; m++) for (int r2 = 0; r2 <= 3 && clr; r2++) if (TileNav.IsSolid(x + sd * m, y - r2)) clr = false; if (!clr) break; for (int dy = -1; dy <= 1; dy++) if (TileNav.IsStandable(cx, y + dy)) Add(cx, y + dy, d + k + 1); }
					}
					if (TileNav.IsPlatform(x, y + 1)) FallTo(x, y + 1, d + 1);
					// jump: straight up through clear rows, then over up to three columns
					int clear = 0; for (int k = 1; k <= jump; k++) { if (TileNav.IsSolid(x, y - 2 - k)) break; clear = k; }
					for (int k = 1; k <= clear; k++) for (int dx = -3; dx <= 3; dx++) { int tx = x + dx, ty = y - k; bool ok = true; for (int m = 1; m <= Math.Abs(dx) && ok; m++) if (!Clear3(x + Math.Sign(dx) * m, ty)) ok = false; if (ok && (TileNav.IsStandable(tx, ty) || RopeAt(tx, ty))) Add(tx, ty, d + k + Math.Abs(dx)); }
				}
				if (wet)
				{
					for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (dx != 0 || dy != 0) Add(x + dx, y + dy, d + 2);
					// out of the water's top: a jump from the surface
					if (!Water(x, y - 1)) for (int k = 1; k <= jump; k++) for (int dx = -3; dx <= 3; dx++) if (TileNav.IsStandable(x + dx, y - k)) Add(x + dx, y - k, d + k + 2);
					if (!stand && !TileNav.IsFloor(x, y + 1)) Add(x, y + 1, d + 1);
				}
				if (rope)
				{
					Add(x, y - 1, d + 1); Add(x, y + 1, d + 1);
					foreach (int sd in new[] { -1, 1 }) for (int dy = -1; dy <= 2; dy++) { if (TileNav.IsStandable(x + sd, y + dy)) Add(x + sd, y + dy, d + 1); if (Clear3(x + sd, y) && !TileNav.IsFloor(x + sd, y + 1)) FallTo(x + sd, y, d + 1); }
				}
				if (!stand && !wet && !rope) FallTo(x, y, d);
			}
			return new JObject { ["reachable"] = false, ["expanded"] = exp, ["start_node"] = Node(s.X, s.Y), ["goal_node"] = Node(g.X, g.Y) };

			void FallTo(int x, int y, int d)
			{
				// down the column until a floor, water or a rope; a dry landing deeper than the safe fall is not taken
				for (int k = 0; k < 400; k++)
				{
					int yy = y + k; if (!InW(x, yy) || !Clear3(x, yy)) return;
					if (Water(x, yy) || RopeAt(x, yy)) { Add(x, yy, d + 1 + k / 4); return; }
					if (TileNav.IsFloor(x, yy + 1)) { if (k <= safeFall) Add(x, yy, d + 1 + k / 4); return; }
				}
			}
		}
	}
}
