using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Perception;
using Levy.Common.Testing;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab scene for the [AgentLink] check (tools/agents/agentlink_lab.sh). Only with LEVY_AGENTMODE=1 and LEVY_AGENTLINK_LAB=1. The Python test client
	/// (tools/agents/agentlink_test.py) drives it over the real HTTP link; these admin commands build the scene and poke it:
	///   lab_setup  a sealed cavern room deep underground: a lit copper vein beside a torch, a wooden chest with loot, a silver ore pocket sealed in stone
	///              (on screen but dark), and N agent levies with stub bodies (the real bodies are the agentbody builder's);
	///   lab_hurt   takes HP off an agent's levy (a hit);
	///   lab_perf   times world ticks with the agents' upkeep and without.
	/// The stub body moves in straight lines and mines in 10 ticks: enough to drive scripts, not a body.
	/// </summary>
	public sealed class AgentLinkLab : ModSystem
	{
		private static readonly bool LabEnv = Environment.GetEnvironmentVariable("LEVY_AGENTLINK_LAB") == "1";
		public static bool On => LabEnv && AgentMode.On;
		private static readonly Dictionary<int, StubBody> Stubs = new();
		private static readonly Dictionary<string, int> Unlinked = new();
		public static int Cx, FloorY; public static Point Copper, ChestAt, Silver; public static int ChestIndex = -1;
		private static Func<int, IAgentBody> _prev;
		// the real-body arena (lab_real_setup): the end-to-end check through the HTTP link
		public const int ArenaX0 = 2200, ArenaY0 = 330; public static bool ArenaOn;

		public override void OnWorldLoad()
		{
			if (!On || !Main.dedServ) return;
			Stubs.Clear();
			_prev = AgentBodies.Resolver;
			AgentBodies.Resolver = id => Stubs.TryGetValue(id, out var s) ? s : _prev?.Invoke(id);
			AgentAdmin.Extra["lab_setup"] = Setup;
			AgentAdmin.Extra["lab_hurt"] = j => { var a = AgentRegistry.ById((string)j["agent"]); var n = a?.Npc ?? throw new ArgumentException("no body npc"); int d = (int?)j["damage"] ?? 30; n.life = Math.Max(1, n.life - d); return new JObject { ["life"] = n.life, ["max"] = n.lifeMax }; };
			AgentAdmin.Extra["lab_heal"] = j => { foreach (var a in AgentRegistry.Snapshot()) { var n = a.Npc; if (n != null) n.life = n.lifeMax; } return true; };
			AgentAdmin.Extra["lab_perf"] = Perf;
			AgentSpLab.Register(); AgentPlayerLab.Register(); AgentSmallLab.Register(); AgentRespawnLab.Register(); AgentEventsLab.Register(); AgentMoveLab.Register(); AgentRealMoveLab.Register(); AgentClimbLab.Register(); AgentPlaceLab.Register(); AgentOverlapLab.Register(); AgentParity2Lab.Register(); AgentParity3Lab.Register();
			AgentAdmin.Extra["lab_real_setup"] = RealSetup;
			AgentAdmin.Extra["lab_kill"] = j => { var a = AgentRegistry.ById((string)j["agent"]); var n = a?.Npc ?? throw new ArgumentException("no body npc"); n.StrikeInstantKill(); return true; };
			AgentAdmin.Extra["lab_fast_respawn"] = j => { var a = AgentRegistry.ById((string)j["agent"]); var rec = a?.Record ?? throw new ArgumentException("no record"); if (rec.Dead) rec.RespawnTimer = Math.Min(rec.RespawnTimer, (int?)j["ticks"] ?? 120); return new JObject { ["dead"] = rec.Dead, ["timer"] = rec.RespawnTimer }; };
			AgentAdmin.Extra["lab_tooling_scene"] = ToolingScene;
			// the lab's stand-ins for what happens to a built house in a real run: a part is gone, a town NPC stands in a tile, the agent stops calling
			AgentAdmin.Extra["lab_break"] = j =>
			{
				int n = 0;
				foreach (var p in (JArray)j["tiles"])
				{
					int x = (int)p[0], y = (int)p[1]; bool wall = (string)p[2] == "w";
					if (wall) { if (Main.tile[x, y].WallType > 0) { WorldGen.KillWall(x, y); n++; } }
					else if (Main.tile[x, y].HasTile) { WorldGen.KillTile(x, y, false, false, true); n++; }
					NetMessage.SendTileSquare(-1, x, y, 3);
				}
				return n;
			};
			AgentAdmin.Extra["lab_hold_npc"] = j =>
			{
				int type = (int?)j["type"] ?? NPCID.Guide; int x = (int)j["x"], y = (int)j["y"];
				int i = NPC.NewNPC(new EntitySource_WorldEvent(), x * 16 + 8, y * 16 + 8, type);
				var m = Main.npc[i]; m.homeless = false; m.aiStyle = -1; m.velocity = Vector2.Zero; m.noGravity = true; m.noTileCollide = true; m.knockBackResist = 0f; m.Center = new Vector2(x * 16 + 8, y * 16 + 8); m.SpawnedFromStatue = true; m.timeLeft = 100000000; m.netUpdate = true; // a held NPC does not despawn
				return new JObject { ["who"] = i, ["name"] = m.GivenOrTypeName, ["hitbox"] = $"{m.Hitbox.X / 16}..{(m.Hitbox.Right - 1) / 16} x {m.Hitbox.Y / 16}..{(m.Hitbox.Bottom - 1) / 16}" };
			};
			AgentAdmin.Extra["lab_set_item"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var ab = a?.Body as Body.AgentBody ?? throw new ArgumentException("no real body");
				int item = (int)j["item"], count = (int)j["count"];
				for (int i = 0; i < ab.Bag.Length; i++) if (!ab.Bag[i].IsAir && ab.Bag[i].type == item) ab.Bag[i].TurnToAir();
				if (count > 0) { var it = new Item(); it.SetDefaults(item); it.stack = count; ab.Inv.AddToBag(it); }
				return count;
			};
			AgentAdmin.Extra["lab_sky_island"] = j =>
			{
				int X0 = ArenaX0, Y0 = ArenaY0, cx = X0 + 94;
				for (int x = cx - 6; x <= cx + 6; x++) for (int y = Y0 - 48; y <= Y0 - 44; y++) Solid(x, y, TileID.Stone);
				for (int x = X0 + 60; x <= X0 + 140; x++) for (int y = Y0 + 4; y < Y0 + 70; y++) Solid(x, y, TileID.Stone); // the ground goes on deep under the strip, as ground does
				return new JObject { ["x"] = cx, ["island_y"] = Y0 - 48, ["ground_y"] = Y0 - 1, ["surface"] = Scripts.BodyScript.SurfaceAt(cx), ["surface_clear_column"] = Scripts.BodyScript.SurfaceAt(X0 + 125) };
			};
			AgentAdmin.Extra["lab_set_tiles"] = j =>
			{
				int n = 0;
				foreach (var p in (JArray)j["tiles"]) { int x = (int)p[0], y = (int)p[1], t = (int)p[2]; if (t < 0) Air(x, y); else Solid(x, y, (ushort)t); n++; }
				foreach (var p in (JArray)j["tiles"]) for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) WorldGen.SquareTileFrame((int)p[0] + dx, (int)p[1] + dy, false);
				return n;
			};
			AgentAdmin.Extra["lab_teleport"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body npc");
				AgentPlayerLab.Quiet(); s.AgentTeleport(new Vector2((int)j["x"] * 16 + 8, (int)j["y"] * 16 + 16)); return true;
			};
			AgentAdmin.Extra["lab_npc"] = j =>
			{
				var m = Main.npc[(int)j["who"]];
				if (j["life"] != null) { m.lifeMax = m.life = (int)j["life"]; }
				return new JObject { ["active"] = m.active, ["life"] = m.life, ["life_max"] = m.lifeMax, ["x"] = (int)(m.Center.X / 16f), ["y"] = (int)(m.Center.Y / 16f) };
			};
			AgentAdmin.Extra["lab_release_npc"] = j => { var m = Main.npc[(int)j["who"]]; m.active = false; m.netUpdate = true; return true; };
			AgentAdmin.Extra["lab_unattended"] = j => { AgentMode.PauseUnattended = (bool?)j["on"] ?? true; AgentMode.UnattendedSec = (int?)j["sec"] ?? 20; AgentWorldDriver.LabAge((int?)j["age_ms"] ?? 0); return new JObject { ["on"] = AgentMode.PauseUnattended, ["sec"] = AgentMode.UnattendedSec }; };
			// ---- the agentinput scenes (dig hold, held jump, drop and give)
			AgentAdmin.Extra["lab_liquid"] = j =>
			{
				int n = 0; string kind = ((string)j["kind"] ?? "lava").ToLowerInvariant();
				foreach (var p in (JArray)j["tiles"]) { int x = (int)p[0], y = (int)p[1]; Tile t = Main.tile[x, y]; t.LiquidType = kind == "water" ? LiquidID.Water : kind == "honey" ? LiquidID.Honey : LiquidID.Lava; t.LiquidAmount = 255; n++; }
				return n;
			};
			AgentAdmin.Extra["lab_place"] = j =>
			{
				var o = new JArray();
				foreach (var p in (JArray)j["tiles"]) { int x = (int)p[0], y = (int)p[1], t = (int)p[2]; bool ok = WorldGen.PlaceTile(x, y, t, true, true); o.Add(ok && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == t); }
				return o;
			};
			AgentAdmin.Extra["lab_second_agent"] = j =>
			{
				string id = (string)j["id"] ?? "r2"; int x = (int)j["x"], y = (int)j["y"];
				var rec = AgentAdmin.NewLevy((string)j["name"] ?? "Pvt. Friend", new Vector2(x * 16 + 8, y * 16 + 16), ItemID.CopperShortsword);
				if (rec == null) throw new InvalidOperationException("levy did not spawn");
				var a = AgentRegistry.Add(id, rec.Name, rec.Id, null);
				AgentRunRecorder.WriteTokens();
				return new JObject { ["token"] = a.Token, ["id"] = a.Id, ["levy_id"] = rec.Id, ["name"] = rec.Name };
			};
			AgentAdmin.Extra["lab_items_near"] = j =>
			{
				float cx = (float)j["x"] * 16f, cy = (float)j["y"] * 16f, r = (float)((double?)j["r"] ?? 12) * 16f; int type = (int?)j["type"] ?? 0; var o = new JArray();
				for (int i = 0; i < Main.maxItems; i++) { var it = Main.item[i]; if (!it.active || it.IsAir || (type != 0 && it.type != type) || Vector2.Distance(it.Center, new Vector2(cx, cy)) > r) continue; o.Add(new JObject { ["slot"] = i, ["type"] = it.type, ["name"] = it.Name, ["stack"] = it.stack, ["grab_delay"] = it.noGrabDelay, ["x"] = Math.Round(it.Center.X / 16f, 1), ["y"] = Math.Round(it.Center.Y / 16f, 1), ["vx"] = Math.Round(it.velocity.X, 2) }); }
				return o;
			};
			AgentAdmin.Extra["lab_smart_probe"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var ab = a?.Body as global::Levy.Common.Agents.Body.AgentBody ?? throw new ArgumentException("no real body");
				int slot = Body.AgentWorld.BestTool(ab.Bag, Body.AgentWorld.ToolKind.Pick); int tx = (int)j["x"], ty = (int)j["y"]; string res = "";
				var o = Body.AgentFrame.Run(ab, new Vector2(tx * 16 + 8, ty * 16 + 8), new Point(tx, ty), slot, d => { res = global::Levy.Common.Agents.Body.DigHoldAction.Probe(d); });
				return new JObject { ["ok"] = o.Ok, ["probe"] = res };
			};
			AgentAdmin.Extra["lab_input_stats"] = j => new JObject { ["smart_picks"] = global::Levy.Common.Agents.Body.DigHoldAction.SmartPicks, ["path_picks"] = global::Levy.Common.Agents.Body.DigHoldAction.PathPicks, ["swings"] = global::Levy.Common.Agents.Body.DigHoldAction.Swings, ["mined"] = global::Levy.Common.Agents.Body.DigHoldAction.Mined, ["thrown"] = global::Levy.Common.Agents.Body.Throwing.Thrown };
			AgentAdmin.Extra["lab_tiles"] = j => new JArray(((JArray)j["at"]).Select(p => { var t = Main.tile[(int)p[0], (int)p[1]]; return (JToken)(t.HasTile ? (int)t.TileType : -1); }));
			// the liquid in a box (lab checks note it beside a dig: water that flowed onto a scene changes what a dig may do)
			AgentAdmin.Extra["lab_liquid_box"] = j =>
			{
				var o = new JArray(); for (int x = (int)j["x0"]; x <= (int)j["x1"]; x++) for (int y = (int)j["y0"]; y <= (int)j["y1"]; y++) { if (!WorldGen.InWorld(x, y)) continue; Tile t = Main.tile[x, y]; if (t.LiquidAmount > 0) o.Add(new JArray(x, y, (int)t.LiquidAmount, (int)t.LiquidType, t.HasTile && Main.tileSolid[t.TileType] ? 1 : 0)); }
				return o;
			};
			AgentAdmin.Extra["lab_give"] = j => { var a = AgentRegistry.ById((string)j["agent"]); if (a == null || !Stubs.TryGetValue(a.LevyId, out var st)) throw new ArgumentException("no stub"); st.AddToBag((int)j["item"], (int?)j["count"] ?? 1); return true; };
			// ---- the agentfix scenes (climb out of a shaft, travel past a slime, craft at a bench, hostile biomes, night, decor under a dig)
			AgentAdmin.Extra["lab_set_spawn"] = j => { Main.spawnTileX = (int)j["x"]; Main.spawnTileY = (int)j["y"]; return new JObject { ["x"] = Main.spawnTileX, ["y"] = Main.spawnTileY }; };
			// every hostile that is not a held lab NPC (aiStyle -1) is removed: the night's zombies and demon eyes, the road's slimes
			AgentAdmin.Extra["lab_clear_hostiles"] = j =>
			{
				int n = 0;
				for (int i = 0; i < Main.maxNPCs; i++) { var m = Main.npc[i]; if (m.active && !m.friendly && !m.townNPC && m.damage > 0 && m.aiStyle != -1) { m.active = false; m.netUpdate = true; n++; } }
				return n;
			};
			AgentAdmin.Extra["lab_set_pause_on"] = j => { var was = AgentMode.PauseOn; AgentMode.PauseOn = AgentMode.ParsePauseOn((string)j["setting"]); return new JArray(was); }; // the lab's freeze-frame list, replaced for one check (returns the old one)
			AgentAdmin.Extra["lab_layer"] = j => { var a = AgentRegistry.ById((string)j["agent"]); var b = a?.Body; return new JObject { ["feet_y"] = b?.FeetTile.Y, ["surface"] = (int)Main.worldSurface, ["on_surface"] = b != null && b.FeetTile.Y < Main.worldSurface }; };
			AgentAdmin.Extra["lab_set_time"] = j => { if (j["day"] != null) { bool day = (bool)j["day"]; Main.dayTime = day; Main.time = j["time"] != null ? (double)j["time"] : day ? 8000 : 4000; } return new JObject { ["day"] = Main.dayTime, ["time"] = Main.time }; }; // no arguments: just reports the clock
			AgentAdmin.Extra["lab_spawn_enemy"] = j =>
			{
				int x = (int)j["x"], y = (int)j["y"]; int type = NPCID.GreenSlime;
				if (j["type"] != null && j["type"].Type == JTokenType.String)
				{
					// a name: "Mod/NpcName" for a mod's NPC (the run's own mod list loaded), else a vanilla internal name ("BlueSlime")
					string nm = (string)j["type"];
					if (nm.Contains('/') && ModContent.TryFind<ModNPC>(nm, out var mn)) type = mn.Type;
					else if (NPCID.Search.TryGetId(nm, out int vid)) type = vid;
					else throw new ArgumentException("no NPC named " + nm + " (is its mod loaded?)");
				}
				else if (j["type"] != null) type = (int)j["type"];
				int i = NPC.NewNPC(new EntitySource_WorldEvent(), x * 16 + 8, y * 16, type);
				if (i < 0 || i >= Main.maxNPCs) throw new InvalidOperationException("no free NPC slot");
				var m = Main.npc[i]; m.SpawnedFromStatue = true; m.timeLeft = 100000000; m.netUpdate = true;
				return new JObject { ["who"] = i, ["name"] = m.TypeName, ["life"] = m.life };
			};
			AgentAdmin.Extra["lab_enemy_pos"] = j => { var m = Main.npc[(int)j["who"]]; return new JObject { ["active"] = m.active, ["x"] = (int)(m.Center.X / 16f), ["y"] = (int)(m.Center.Y / 16f), ["life"] = m.life }; };
			AgentAdmin.Extra["lab_find_tile"] = j =>
			{
				int type = (int)j["type"]; var hits = new JArray();
				for (int x = (int)j["x0"]; x <= (int)j["x1"]; x++) for (int y = (int)j["y0"]; y <= (int)j["y1"]; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type) hits.Add(new JArray(x, y));
				return hits;
			};
			AgentAdmin.Extra["lab_raw_tiles"] = j =>
			{
				int n = 0;
				foreach (var p in (JArray)j["tiles"]) { int x = (int)p[0], y = (int)p[1], t = (int)p[2]; Tile tl = Main.tile[x, y]; tl.ClearEverything(); tl.HasTile = true; tl.TileType = (ushort)t; n++; }
				return n;
			};
			AgentAdmin.Extra["lab_pause_defaults"] = j => new JObject { ["default"] = AgentMode.DefaultPauseOn, ["unset"] = new JArray(AgentMode.ParsePauseOn(null)), ["none"] = new JArray(AgentMode.ParsePauseOn("none")), ["star"] = new JArray(AgentMode.ParsePauseOn("*")), ["custom"] = new JArray(AgentMode.ParsePauseOn("hp_low, death")) };
			AgentAdmin.Extra["lab_fix_scene"] = FixScene;
			AgentAdmin.Extra["lab_holdfire"] = j => { var a = AgentRegistry.ById((string)j["agent"]); var rec = a?.Record ?? throw new ArgumentException("no record"); return new JObject { ["hold_fire"] = rec.HoldFire }; };
			// the body's movement state: why it stands still (the brain branch, the movement branch, why a step was refused), its speed, and where it stands (lab checks read it)
			AgentAdmin.Extra["lab_body_debug"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body npc"); var n = s.NPC;
				return new JObject { ["px"] = Math.Round(n.Bottom.X, 1), ["py"] = Math.Round(n.Bottom.Y, 1), ["vx"] = Math.Round(n.velocity.X, 2), ["vy"] = Math.Round(n.velocity.Y, 2), ["whyB"] = (int)s.WhyB, ["whyM"] = (int)s.WhyM, ["blockWhy"] = (int)s.BlockWhy, ["blocked"] = s.MoveBlocked, ["wet"] = n.wet, ["route"] = s.DebugRoute(), ["state"] = s.State.ToString() };
			};
			// the agentfix2 scenes: a saved agent levy with no body (a server restarted under a run), chests to loot or leave, background walls for a room
			AgentAdmin.Extra["lab_orphan_levy"] = j =>
			{
				var rec = new global::Levy.Common.Soldiers.SoldierRecord { Id = global::Levy.Common.Systems.RosterSystem.Instance.NextId++, Kind = global::Levy.Common.SoldierKind.Regular, Grade = global::Levy.Common.Grade.Levy, Temperament = global::Levy.Common.Temperament.Sellsword, Male = true, Name = (string)j["name"] ?? "Pvt. Orphan", CommanderName = AgentWorldDriver.CommanderName, CommanderIndex = 0, HomeBarracksId = -1 };
				rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana;
				global::Levy.Common.Systems.RosterSystem.Instance.Regulars.Add(rec);
				AgentAdmin.MakeAgentBody(rec, false);
				return new JObject { ["levy_id"] = rec.Id, ["has_body"] = rec.HasBody };
			};
			AgentAdmin.Extra["lab_chest_make"] = j =>
			{
				int x = (int)j["x"], y = (int)j["y"];
				for (int dx = 0; dx < 2; dx++) { for (int dy = -1; dy <= 0; dy++) { Tile a = Main.tile[x + dx, y + dy]; a.ClearTile(); } Tile f = Main.tile[x + dx, y + 1]; f.HasTile = true; f.TileType = TileID.Dirt; f.IsHalfBlock = false; f.Slope = 0; } // a clear 2x2 on flat solid ground
				int ci = WorldGen.PlaceChest(x, y, TileID.Containers, false, 0);
				if (ci < 0) throw new InvalidOperationException("the chest could not be placed");
				var c = Main.chest[ci]; c.item[0].SetDefaults((int?)j["item"] ?? ItemID.GoldCoin); c.item[0].stack = (int?)j["count"] ?? 5;
				return new JObject { ["chest"] = ci, ["x"] = c.x, ["y"] = c.y };
			};
			AgentAdmin.Extra["lab_chest_count"] = j => { var c = Main.chest[(int)j["chest"]]; int n = 0; foreach (var it in c.item) if (it != null && !it.IsAir) n += it.stack; return n; };
			AgentAdmin.Extra["lab_chest_at"] = j =>
			{
				for (int x = (int)j["x0"]; x <= (int)j["x1"]; x++) for (int y = (int)j["y0"]; y <= (int)j["y1"]; y++)
				{ int ci = Chest.FindChest(x, y); if (ci >= 0) return new JObject { ["chest"] = ci, ["x"] = Main.chest[ci].x, ["y"] = Main.chest[ci].y }; }
				return new JObject { ["chest"] = -1 };
			};
			AgentAdmin.Extra["lab_chest_put"] = j =>
			{
				var c = Main.chest[(int)j["chest"]]; c.item[1].SetDefaults((int?)j["item"] ?? ItemID.GoldCoin); c.item[1].stack = (int?)j["count"] ?? 5;
				return 1;
			};
			AgentAdmin.Extra["lab_set_walls"] = j =>
			{
				int n = 0; ushort w = (ushort)((int?)j["wall"] ?? WallID.Wood);
				for (int x = (int)j["x0"]; x <= (int)j["x1"]; x++) for (int y = (int)j["y0"]; y <= (int)j["y1"]; y++) { Tile t = Main.tile[x, y]; t.WallType = w; n++; }
				return n;
			};
			// vanilla's own answer to "is this herb in bloom now": IsHarvestableHerbWithSeed(type, style) for each herb style at the current time of day (reflection: the name is the game's)
			AgentAdmin.Extra["lab_herb_rule"] = j =>
			{
				var m = typeof(WorldGen).GetMethod("IsHarvestableHerbWithSeed", new[] { typeof(int), typeof(int) });
				var o = new JObject { ["day"] = Main.dayTime, ["raining"] = Main.raining, ["found"] = m != null };
				if (m != null) for (int st = 0; st < 7; st++) o["mature_" + st] = (bool)m.Invoke(null, new object[] { (int)TileID.MatureHerbs, st }) ? 1 : 0;
				if (m != null) for (int st = 0; st < 7; st++) o["bloom_" + st] = (bool)m.Invoke(null, new object[] { (int)TileID.BloomingHerbs, st }) ? 1 : 0;
				return o;
			};
			AgentAdmin.Extra["lab_scan_now"] = j => { long t0 = Stopwatch.GetTimestamp(); WorldScan.Pass(AgentRegistry.Snapshot()); foreach (var a in AgentRegistry.Snapshot()) AgentWatch.AfterScan(a); return (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; };
			// ---- the co-op scene (agentlink_test.py coop): a client socket connected to the tML port, then levies spawned and rejoined while it stays connected
			AgentAdmin.Extra["lab_world_hold"] = j => { WorldStep.Holding = (bool?)j["on"] ?? true; return WorldStep.Holding; }; // false = the state of a server that never self-stepped (Host & Play: the host's client is in before the first tick)
			AgentAdmin.Extra["lab_coop_state"] = j =>
			{
				int sockets = 0, active = 0;
				for (int i = 0; i < 255 && i < Netplay.Clients.Length; i++) { var c = Netplay.Clients[i]; if (c == null) continue; if (c.IsConnected()) sockets++; if (c.IsActive) active++; }
				Player p0 = Main.player[0]; int bodies = 0, agentBodies = 0, lentActive = 0;
				for (int i = 0; i < Main.maxNPCs; i++) { var n = Main.npc[i]; if (n.active && n.ModNPC is global::Levy.Content.NPCs.SoldierNPC s) { bodies++; if (Parity.AgentParity.IsAgent(s)) agentBodies++; } }
				for (int i = 200; i < 255; i++) if (Main.player[i] != null && Main.player[i].active) lentActive++;
				return new JObject { ["client_sockets"] = sockets, ["client_active"] = active, ["slot0_name"] = p0?.name ?? "", ["slot0_active"] = p0 != null && p0.active, ["standin"] = p0 != null && p0.name == AgentWorldDriver.CommanderName && p0.active,
					["holding"] = WorldStep.Holding, ["bodies"] = bodies, ["agent_bodies"] = agentBodies, ["high_slots_active"] = lentActive, ["lends"] = Parity.ParityLend.SpawnLends + Parity.ParityLend.ActiveLends + Parity.ParityLend.TimeLends + Parity.ParityLend.OtherLends };
			};
			// a levy record (ordinary, or an agent's: the agent flag comes with add_agent) with or without a body; body=false is a saved levy whose body is not in the world
			// the lend bridge held open for ms milliseconds on the game thread (what one Main.UpdateTime lend is, stretched so the network thread's pass certainly lands inside it): how many lent dummies are still active at the end
			AgentAdmin.Extra["lab_lend_hold"] = j =>
			{
				int ms = (int?)j["ms"] ?? 300;
				Parity.AgentParity.Invalidate();
				int n = Parity.ParityLend.Begin(false, false); int still = 0;
				try { System.Threading.Thread.Sleep(ms); for (int i = 200; i < 255; i++) if (Parity.ParityLend.IsLentSlot(i) && Main.player[i].active) still++; }
				finally { Parity.ParityLend.End(); }
				return new JObject { ["lent"] = n, ["still_active"] = still };
			};
			AgentAdmin.Extra["lab_coop_levy"] = AgentAdmin.LabCoopLevy;
			// coopbugs: the network pass's contained faults, and how many ModPlayer instances each player slot holds (a slot built before the mods loaded holds fewer: the hook list then indexes past the end)
			AgentAdmin.Extra["lab_net_faults"] = j => new JObject { ["contained"] = global::Levy.Common.Owner.NetThreadGuard.ContainedFaults, ["skipped"] = global::Levy.Common.Owner.NetThreadGuard.SkippedPasses, ["refused"] = global::Levy.Common.Owner.NetThreadGuard.RefusedFrames, ["clobbered"] = Parity.ParityLend.Clobbered };
			// coopbugs: a death with a known killer (npc type + name, damage over time with a debuff, a fall of N tiles), and a body that leaves the world without dying
			AgentAdmin.Extra["lab_kill_as"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body npc");
				s.LastAttackerIndex = -1; s.LastAttackerType = (int?)j["type"] ?? -1; s.LastAttackerName = (string)j["name"] ?? ""; s.DiedOfDot = (bool?)j["dot"] ?? false;
				if (j["fall"] != null) { s.LastFallTiles = (int)j["fall"]; s.LastAttackerName = global::Levy.Common.Util.LevyUtil.T("Damage.KillerFall"); }
				if (j["buff"] != null) s.NPC.AddBuff((int)j["buff"], 600);
				s.NPC.StrikeInstantKill(); return true;
			};
			// the record forgets its body (BodyIndex -1) while the body NPC stays in the world, and remembers it again: what the agent sees when a body is gone without a death. Nothing in the world changes.
			AgentAdmin.Extra["lab_vanish"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var rec = a?.Record; var n = a?.Npc ?? throw new ArgumentException("no body npc");
				Unlinked[a.Id] = rec.BodyIndex; rec.BodyIndex = -1; return new JObject { ["slot"] = n.whoAmI };
			};
			AgentAdmin.Extra["lab_relink"] = j => { var a = AgentRegistry.ById((string)j["agent"]); var rec = a?.Record ?? throw new ArgumentException("no record"); if (Unlinked.TryGetValue(a.Id, out int idx)) { rec.BodyIndex = idx; Unlinked.Remove(a.Id); } return rec.BodyIndex; };
			AgentAdmin.Extra["lab_why_gone"] = j => AgentDeaths.WhyBodyGone(AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent"), (int)j["who"], -1);
			AgentAdmin.Extra["lab_respawn_body"] = j => { var a = AgentRegistry.ById((string)j["agent"]); var rec = a?.Record ?? throw new ArgumentException("no record"); if (rec.HasBody) return -2; rec.Dead = false; rec.CurrentHp = rec.MaxHp; return Systems.RosterSystem.Instance.SpawnBody(rec, new Vector2(Main.spawnTileX * 16f + 8f, Main.spawnTileY * 16f)); };
			// coopbugs: world items as a human leaves them (no thrower lock, a chosen grab delay), where they are, and what the body's pickup did
			AgentAdmin.Extra["lab_body_px"] = j => { var s = AgentRegistry.ById((string)j["agent"])?.Npc ?? throw new ArgumentException("no body npc"); return new JObject { ["x"] = s.Center.X, ["y"] = s.Center.Y, ["left"] = s.Hitbox.Left, ["right"] = s.Hitbox.Right, ["top"] = s.Hitbox.Top, ["bottom"] = s.Hitbox.Bottom }; };
			AgentAdmin.Extra["lab_item_at"] = j =>
			{
				var pos = new Vector2((float)j["px"], (float)j["py"]); var it = new Item(); it.SetDefaults(j["item"].Type == JTokenType.String ? ItemID.Search.GetId((string)j["item"]) : (int)j["item"]); it.stack = (int?)j["count"] ?? 1;
				int k = Item.NewItem(new EntitySource_WorldEvent(), pos, Vector2.Zero, it, noBroadcast: true); var m = Main.item[k];
				m.position = pos - new Vector2(m.width / 2f, m.height / 2f); m.velocity = Vector2.Zero; m.noGrabDelay = (int?)j["delay"] ?? 0;
				if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, k);
				return k;
			};
			AgentAdmin.Extra["lab_item_probe"] = j => { var m = Main.item[(int)j["item"]]; return new JObject { ["active"] = m.active && !m.IsAir, ["x"] = m.Center.X, ["y"] = m.Center.Y, ["vx"] = m.velocity.X, ["vy"] = m.velocity.Y, ["grabbed"] = m.beingGrabbed, ["delay"] = m.noGrabDelay, ["stack"] = m.stack }; };
			AgentAdmin.Extra["lab_pickup_stats"] = j => new JObject { ["pulled"] = Body.AgentBodySystem.Pulled, ["popups"] = Body.AgentBodySystem.PopupsSent, ["last_popup"] = Body.AgentBodySystem.LastPopup, ["server_rare0_rgb"] = new JArray((int)Terraria.GameContent.UI.ItemRarity.GetColor(0).R, (int)Terraria.GameContent.UI.ItemRarity.GetColor(0).G, (int)Terraria.GameContent.UI.ItemRarity.GetColor(0).B), ["server_rare1_rgb"] = new JArray((int)Terraria.GameContent.UI.ItemRarity.GetColor(1).R, (int)Terraria.GameContent.UI.ItemRarity.GetColor(1).G, (int)Terraria.GameContent.UI.ItemRarity.GetColor(1).B), ["last_popup_rgb"] = new JArray((int)Body.AgentBodySystem.LastPopupColor.R, (int)Body.AgentBodySystem.LastPopupColor.G, (int)Body.AgentBodySystem.LastPopupColor.B) };
			AgentAdmin.Extra["lab_fx_stats"] = j => new JObject { ["sounds"] = Body.AgentSoundRelay.SoundsRelayed, ["dust"] = Body.AgentSoundRelay.DustRelayed, ["packets"] = Body.AgentSoundRelay.PacketsSent, ["last_sound"] = Body.AgentSoundRelay.LastSound };
			AgentAdmin.Extra["lab_stale_thrown"] = j =>
			{
				// an item the body threw is gone, and its slot index is still on the thrown list; the next item to land in that slot is a human's
				var one = new Item(); one.SetDefaults(ItemID.Wood); int k = Item.NewItem(new EntitySource_WorldEvent(), new Vector2((float)j["px"], (float)j["py"]), Vector2.Zero, one, noBroadcast: true);
				Body.AgentBodySystem.AgentThrown.Add(k); Main.item[k].TurnToAir(); Main.item[k].active = false;
				return new JObject { ["stale"] = k };
			};
			AgentAdmin.Extra["lab_pickup_why"] = j => { var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent"); var s = a.Soldier ?? throw new ArgumentException("no body npc"); return Body.AgentBodySystem.WhyNot((Body.AgentBody)a.Body, s, (int)j["item"]); };
			AgentAdmin.Extra["lab_grab_range"] = j => { var s = AgentRegistry.ById((string)j["agent"])?.Soldier ?? throw new ArgumentException("no body npc"); var it = new Item(); it.SetDefaults((int?)j["item"] ?? ItemID.Wood); return new JObject { ["range"] = Body.AgentBodySystem.GrabRangeOf(s, it), ["treasure_magnet"] = s.Dummy.treasureMagnet }; };
			AgentAdmin.Extra["lab_army_cap"] = j => { global::Levy.Common.Systems.RosterSystem.Instance.SetArmyCap((string)j["name"], (int)j["cap"]); return global::Levy.Common.Systems.RosterSystem.ArmyCapOf((string)j["name"]); };
			AgentAdmin.Extra["lab_recipe_fallback"] = j => { Body.RecipeBook.ForceFallback = (bool?)j["on"] ?? true; return new JObject { ["on"] = Body.RecipeBook.ForceFallback, ["fallbacks"] = Body.RecipeBook.Fallbacks }; };
			AgentAdmin.Extra["lab_plain_fault"] = j => { try { object o = null; return o.ToString(); } catch (Exception e) { return AgentHttpServer.Plain(e); } };
			// an active, client-less Player left in an unused slot for ms milliseconds on the game thread, no gate held (what any unguarded lend does): the network pass clears it and runs the PlayerDisconnect hooks on the slot
			AgentAdmin.Extra["lab_orphan_slot"] = j =>
			{
				int slot = (int)j["slot"], ms = (int?)j["ms"] ?? 500; var p = Main.player[slot]; bool was = p.active;
				long f0 = global::Levy.Common.Owner.NetThreadGuard.ContainedFaults, c0 = LabDisconnectProbe.Calls;
				p.active = true; System.Threading.Thread.Sleep(ms); bool cleared = !Main.player[slot].active; Main.player[slot].active = was;
				return new JObject { ["faults"] = global::Levy.Common.Owner.NetThreadGuard.ContainedFaults - f0, ["hook_calls"] = LabDisconnectProbe.Calls - c0, ["cleared_by_net_pass"] = cleared, ["slot_instances"] = Main.player[slot].ModPlayers.Length };
			};
			// an enemy's AI call swaps a levy's dummy into the flyer slot (254) over and over for ms milliseconds; no other gate is held
			AgentAdmin.Extra["lab_swap_stress"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body npc"); int ms = (int?)j["ms"] ?? 1500;
				long f0 = global::Levy.Common.Owner.NetThreadGuard.ContainedFaults, c0 = global::Levy.Common.Targeting.EnemyTargeting.SwapClobbered, h0 = LabDisconnectProbe.Calls; long n = 0;
				var sw = Stopwatch.StartNew();
				while (sw.ElapsedMilliseconds < ms)
				{
					global::Levy.Common.Targeting.EnemyTargeting.Swap(s, global::Levy.Common.Targeting.EnemyTargeting.FlyerSlot);
					System.Threading.Thread.SpinWait(4000);
					global::Levy.Common.Targeting.EnemyTargeting.Unswap(); n++;
					System.Threading.Thread.Sleep(0);
				}
				global::Levy.Common.Targeting.EnemyTargeting.EnsureSlotRestored();
				return new JObject { ["swaps"] = n, ["faults"] = global::Levy.Common.Owner.NetThreadGuard.ContainedFaults - f0, ["clobbered"] = global::Levy.Common.Targeting.EnemyTargeting.SwapClobbered - c0, ["hook_calls"] = LabDisconnectProbe.Calls - h0, ["skipped_passes"] = global::Levy.Common.Owner.NetThreadGuard.SkippedPasses };
			};
			// the voice on the record: saved and loaded through the record's own TagCompound (a world save and a restart), and an ordinary record saves with no voice key; "unbind" drops the agent from the registry so add_agent can bind its levy again
			AgentAdmin.Extra["lab_voice_roundtrip"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent"); var rec = a.Record ?? throw new ArgumentException("no record");
				var tag = rec.Save(); var back = global::Levy.Common.Soldiers.SoldierRecord.Load(tag);
				var plain = new global::Levy.Common.Soldiers.SoldierRecord().Save();
				if ((bool?)j["unbind"] == true) lock (AgentRegistry.Agents) AgentRegistry.Agents.Remove(a);
				return new JObject { ["saved"] = tag.ContainsKey("voice") ? tag.GetString("voice") : null, ["loaded"] = back.Voice, ["plain_has_key"] = plain.ContainsKey("voice"), ["levy_id"] = rec.Id };
			};
			AgentAdmin.Extra["lab_player_instances"] = j =>
			{
				int want = ModLoader.Mods.Sum(m => m.GetContent<ModPlayer>().Count()); var short_ = new JArray(); var lens = new Dictionary<int, int>();
				for (int i = 0; i < Main.player.Length; i++) { int n; try { n = Main.player[i]?.ModPlayers.Length ?? -1; } catch (Exception) { n = -2; } lens[n] = lens.TryGetValue(n, out int c) ? c + 1 : 1; if (n != want && n >= 0 && short_.Count < 20) short_.Add(i); }
				return new JObject { ["expected"] = want, ["by_length"] = new JObject(lens.Select(kv => new JProperty(kv.Key.ToString(), kv.Value))), ["short_slots"] = short_ };
			};
			// ---- the co-op chat and commander scene (agentlink_test.py coop). Self-contained: it compiles against a build without the chat/commander features (they are reached by reflection), so the old behaviour can be measured.
			if (!_rawHooked) { _rawHooked = true; Terraria.Chat.On_ChatHelper.BroadcastChatMessage += RawSpy; Terraria.Chat.On_ChatHelper.BroadcastChatMessageAs += RawSpyAs; }
			AgentAdmin.Extra["lab_fake_human"] = j =>
			{
				int slot = (int)j["slot"]; bool on = (bool?)j["on"] ?? true; var p = Main.player[slot];
				var set = typeof(AgentWorldDriver).GetField("FakeHumanSlots")?.GetValue(null) as HashSet<int>;
				if (on) { Fakes[slot] = (string)j["name"] ?? "Eve"; p.name = Fakes[slot]; p.active = true; p.dead = false; p.statLife = p.statLifeMax = 100; p.position = new Vector2(Main.spawnTileX * 16f, Main.spawnTileY * 16f - 64f); set?.Add(slot); }
				else { Fakes.Remove(slot); p.active = false; p.name = ""; set?.Remove(slot); }
				return new JObject { ["slot"] = slot, ["on"] = on, ["tracked"] = set != null };
			};
			AgentAdmin.Extra["lab_chat_raw"] = j => { lock (Raw) { int n = (int?)j["last"] ?? 5; return new JArray(Raw.Skip(Math.Max(0, Raw.Count - n)).Select(r => new JObject { ["text"] = r.Text, ["r"] = r.R, ["g"] = r.G, ["b"] = r.B, ["author"] = r.Author })); } };
			AgentAdmin.Extra["lab_human_say"] = j => { Terraria.Chat.ChatHelper.BroadcastChatMessageAs((byte)(int)j["slot"], Terraria.Localization.NetworkText.FromLiteral((string)j["text"]), Color.White); return true; };
			AgentAdmin.Extra["lab_agent_info"] = j =>
			{
				var rec = j["agent"] != null ? AgentRegistry.ById((string)j["agent"])?.Record : global::Levy.Common.Systems.RosterSystem.Instance.Regulars.FirstOrDefault(r => r.Id == (int)j["levy_id"]);
				if (rec == null) throw new ArgumentException("no record");
				return new JObject { ["name"] = rec.Name, ["levy_id"] = rec.Id, ["commander"] = rec.CommanderName, ["commander_index"] = rec.CommanderIndex, ["agent"] = rec.AgentMode, ["dead"] = rec.Dead, ["has_body"] = rec.HasBody, ["order"] = rec.Order.ToString() };
			};
			AgentAdmin.Extra["lab_floating"] = j => global::Levy.Common.Dialogue.DialogueSystem.FloatingDelivered;
			// one generic bark through the public dialogue path (a big-moment trigger: floating text, one per squad per interval): how many floating lines went out, and the chatter count
			AgentAdmin.Extra["lab_bark"] = j =>
			{
				var rec = global::Levy.Common.Systems.RosterSystem.Instance.Regulars.FirstOrDefault(r => r.Id == (int)j["levy_id"]) ?? throw new ArgumentException("no record");
				var s = rec.HasBody ? Main.npc[rec.BodyIndex].ModNPC as global::Levy.Content.NPCs.SoldierNPC : null; if (s == null) throw new ArgumentException("no body");
				int f0 = global::Levy.Common.Dialogue.DialogueSystem.FloatingDelivered;
				global::Levy.Common.Dialogue.DialogueSystem.Bark(s, global::Levy.Common.DialogueTrigger.BOSS_SIGHTED);
				global::Levy.Common.Dialogue.DialogueSystem.FloatingText(s, "lab line");
				return new JObject { ["floating"] = global::Levy.Common.Dialogue.DialogueSystem.FloatingDelivered - f0 };
			};
			AgentAdmin.Extra["lab_bubble"] = j =>
			{
				var m = Type.GetType("Levy.Common.Agents.Link.AgentChat")?.GetMethod("BubbleText");
				return m == null ? JValue.CreateNull() : (string)m.Invoke(null, new object[] { (string)j["text"] });
			};
			AgentCompanionLab.Register();
			Mod.Logger.Info("[AgentLink] lab ready");
		}

		public override void OnWorldUnload() { if (On) AgentBodies.Resolver = _prev; }

		// the co-op scene's raw chat capture and its stand-in human players (an active Player in a free slot with a name, no client behind it)
		private static bool _rawHooked; private static readonly Dictionary<int, string> Fakes = new();
		private static readonly List<(string Text, int R, int G, int B, int Author)> Raw = new();
		private static void RawAdd(Terraria.Localization.NetworkText t, Color c, int author) { lock (Raw) { Raw.Add((t?.ToString() ?? "", c.R, c.G, c.B, author)); if (Raw.Count > 400) Raw.RemoveRange(0, 100); } }
		private static void RawSpy(Terraria.Chat.On_ChatHelper.orig_BroadcastChatMessage orig, Terraria.Localization.NetworkText text, Color color, int excluded) { orig(text, color, excluded); RawAdd(text, color, -1); }
		private static void RawSpyAs(Terraria.Chat.On_ChatHelper.orig_BroadcastChatMessageAs orig, byte author, Terraria.Localization.NetworkText text, Color color, int excluded) { orig(author, text, color, excluded); RawAdd(text, color, author); }

		public override void PostUpdateEverything()
		{
			if (!On) return;
			foreach (var kv in Fakes) { var fp = Main.player[kv.Key]; fp.active = true; fp.name = kv.Value; }
			foreach (var s in Stubs.Values) s.Tick();
			// a quiet scene: the world's own spawns near the lab room are removed (the check's hits are its own)
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (WorldStep.IsNaturalHostile(n) && !n.SpawnedFromStatue && (Math.Abs(n.Center.X / 16 - Cx) < 160 && Math.Abs(n.Center.Y / 16 - FloorY) < 100 || ArenaOn && Math.Abs(n.Center.X / 16 - (ArenaX0 + 70)) < 120 && Math.Abs(n.Center.Y / 16 - ArenaY0) < 80)) n.active = false;
			}
		}

		private static void Solid(int x, int y, ushort type = TileID.Stone) { Tile t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = type; t.BlockType = BlockType.Solid; }
		private static void Air(int x, int y) { Tile t = Main.tile[x, y]; t.ClearEverything(); }

		private static object Setup(JObject j)
		{
			int n = (int?)j["agents"] ?? 10;
			Cx = Main.maxTilesX / 2 + 300; FloorY = (int)Main.rockLayer + 120;
			// solid stone block 200 x 90, then a room 70 x 14 carved into it
			for (int x = Cx - 100; x <= Cx + 100; x++) for (int y = FloorY - 60; y <= FloorY + 30; y++) Solid(x, y);
			for (int x = Cx - 35; x <= Cx + 35; x++) for (int y = FloorY - 14; y < FloorY; y++) Air(x, y);
			// a lit copper vein at the room's east side, 14 tiles from the middle, under a torch
			Copper = new Point(Cx + 14, FloorY - 1);
			for (int k = 0; k < 6; k++) { Solid(Cx + 12 + k, FloorY, TileID.Copper); Solid(Cx + 12 + k, FloorY + 1, TileID.Copper); }
			{ Tile w = Main.tile[Cx + 15, FloorY - 6]; w.WallType = WallID.Stone; } // a torch needs a wall behind it, or it drops
			WorldGen.PlaceTile(Cx + 15, FloorY - 6, TileID.Torches, true, true);
			if (!Main.tile[Cx + 15, FloorY - 6].HasTile) { Tile t = Main.tile[Cx + 15, FloorY - 6]; t.HasTile = true; t.TileType = TileID.Torches; }
			// a chest 8 tiles west with loot
			ChestAt = new Point(Cx - 8, FloorY - 1);
			ChestIndex = WorldGen.PlaceChest(ChestAt.X, ChestAt.Y, TileID.Containers, false, 0);
			if (ChestIndex >= 0)
			{
				var c = Main.chest[ChestIndex];
				c.item[0].SetDefaults(ItemID.LesserHealingPotion); c.item[0].stack = 3;
				c.item[1].SetDefaults(ItemID.Torch); c.item[1].stack = 20;
				c.item[2].SetDefaults(ItemID.SilverCoin); c.item[2].stack = 12;
			}
			// a sealed pocket 45 tiles east (on screen), 3x3 air with silver ore inside, behind 10+ tiles of stone
			Silver = new Point(Cx + 46, FloorY - 6);
			for (int x = Cx + 45; x <= Cx + 47; x++) for (int y = FloorY - 7; y <= FloorY - 5; y++) Air(x, y);
			Solid(Silver.X, Silver.Y, TileID.Silver);
			for (int x = Cx - 100; x <= Cx + 100; x++) for (int y = FloorY - 60; y <= FloorY + 30; y++) WorldGen.SquareTileFrame(x, y, false);
			// the agents: a1 in the middle of the room, a2..a5 beside it, the rest far apart (separate screens)
			var tokens = new JArray();
			for (int k = 0; k < n; k++)
			{
				string id = "a" + (k + 1);
				if (AgentRegistry.ById(id) != null) continue;
				Vector2 at = k == 0 ? new Vector2(Cx * 16 + 8, FloorY * 16) : k < 5 ? new Vector2((Cx - 30 + k * 6) * 16 + 8, FloorY * 16) : new Vector2((600 + (k - 5) * 700) * 16 + 8, (FloorY - 100 + (k - 5) * 25) * 16);
				if (k >= 5)
				{
					int fx = (int)(at.X / 16), fy = (int)(at.Y / 16); for (int x = fx - 3; x <= fx + 3; x++) { for (int y = fy - 4; y < fy; y++) Air(x, y); Solid(x, fy); }
					// sealed (stone walls and roof): the world's cave water and sand stay out. An agent body drowns and suffocates as a player does (parity2), and a stub parked an hour in a flooded pocket drowned
					// again and again, its hp_low freezing the lab's world for a minute each time.
					for (int y = fy - 5; y <= fy; y++) { Solid(fx - 4, y); Solid(fx + 4, y); }
					for (int x = fx - 4; x <= fx + 4; x++) Solid(x, fy - 5);
				}
				var rec = AgentAdmin.NewLevy("Pvt. Agent" + (k + 1), at, ItemID.CopperShortsword);
				if (rec == null) throw new InvalidOperationException("levy did not spawn for " + id);
				if (k == n - 1 && (bool?)j["real_last"] == true && AgentBodies.Get(rec.Id) != null)
				{
					// the last agent keeps the real body (when this build has one): the link against the body builder's actions
					var ra = AgentRegistry.Add(id, rec.Name, rec.Id, null);
					tokens.Add(new JObject { ["id"] = id, ["token"] = ra.Token, ["levy_id"] = rec.Id, ["real_body"] = true });
					continue;
				}
				var stub = new StubBody(rec.Id, at);
				stub.BagItems[0].SetDefaults(ItemID.Torch); stub.BagItems[0].stack = 30;
				stub.BagItems[1].SetDefaults(ItemID.CopperPickaxe);
				Stubs[rec.Id] = stub;
				var a = AgentRegistry.Add(id, rec.Name, rec.Id, id == "a1" ? (string)j["token_a1"] : null);
				tokens.Add(new JObject { ["id"] = id, ["token"] = a.Token, ["levy_id"] = rec.Id });
			}
			AgentRunRecorder.WriteTokens();
			WorldScan.Pass(AgentRegistry.Snapshot());
			foreach (var a in AgentRegistry.Snapshot()) AgentWatch.AfterScan(a);
			return new JObject { ["agents"] = tokens, ["cx"] = Cx, ["floor_y"] = FloorY, ["copper"] = new JArray(Copper.X, Copper.Y), ["chest"] = new JArray(ChestAt.X, ChestAt.Y, ChestIndex), ["silver"] = new JArray(Silver.X, Silver.Y) };
		}

		/// <summary>
		/// The end-to-end scene on the REAL body (what an agent through the HTTP link plays on): a lit flat strip with a rock face (a copper vein on its east edge) west of the agent, a chest with loot east of it, an open lot to build on beyond,
		/// and one agent ("r1") whose body is the agentbody builder's (no stub) with a fresh player's pick and axe plus the wood, walls, door, chair, bench and torch a room needs.
		/// </summary>
		private static object RealSetup(JObject j)
		{
			int X0 = ArenaX0, Y0 = ArenaY0; ArenaOn = true;
			for (int x = X0 - 30; x <= X0 + 150; x++)
			{
				for (int y = Y0 - 60; y < Y0; y++) { Air(x, y); Tile w = Main.tile[x, y]; w.WallType = 0; }
				for (int y = Y0; y < Y0 + 4; y++) Solid(x, y, TileID.GrayBrick);
			}
			// a rock face x0+6..x0+20, rows y0-7..y0-1, WEST of everything else: a copper vein on its east edge (an agent sees it from outside), more ore inside
			for (int x = X0 + 6; x <= X0 + 20; x++) for (int y = Y0 - 7; y < Y0; y++) Solid(x, y, TileID.Stone);
			foreach (var p in new[] { new Point(X0 + 20, Y0 - 1), new Point(X0 + 20, Y0 - 2), new Point(X0 + 20, Y0 - 3), new Point(X0 + 19, Y0 - 2), new Point(X0 + 16, Y0 - 2) }) Solid(p.X, p.Y, TileID.Copper);
			// torches along the floor so the strip is lit at any hour
			for (int x = X0 - 20; x <= X0 + 140; x += 6) { if (x >= X0 + 58 && x <= X0 + 80) continue; /* the building lot stays clear */ WorldGen.PlaceTile(x, Y0 - 1, TileID.Torches, true, true); if (!Main.tile[x, Y0 - 1].HasTile) { Tile t = Main.tile[x, Y0 - 1]; t.HasTile = true; t.TileType = TileID.Torches; } }
			// a chest 19 tiles east of the agent with loot
			var chestAt = new Point(X0 + 43, Y0 - 1); // torches stand every 6 tiles from x0-20: x0+43 and +44 are free
			int ci = WorldGen.PlaceChest(chestAt.X, chestAt.Y, TileID.Containers, false, 0);
			if (ci < 0) throw new InvalidOperationException("the lab chest could not be placed");
			{
				var c = Main.chest[ci];
				c.item[0].SetDefaults(ItemID.LesserHealingPotion); c.item[0].stack = 3;
				c.item[1].SetDefaults(ItemID.Rope); c.item[1].stack = 40;
				c.item[2].SetDefaults(ItemID.SilverCoin); c.item[2].stack = 12;
			}
			for (int x = X0 - 30; x <= X0 + 150; x++) for (int y = Y0 - 62; y < Y0 + 6; y++) WorldGen.SquareTileFrame(x, y, false);
			// the agent, standing west of the face
			Vector2 at = new Vector2((X0 + 26) * 16 + 8, Y0 * 16);
			var rec = AgentAdmin.NewLevy("Pvt. Real", at, ItemID.CopperShortsword);
			if (rec == null) throw new InvalidOperationException("levy did not spawn");
			var a = AgentRegistry.Add("r1", rec.Name, rec.Id, null);
			AgentRunRecorder.WriteTokens();
			if (a.Body == null) throw new InvalidOperationException("no real body for the new agent (the agent body switch is off?)");
			foreach (var (item, n) in new[] { (ItemID.Wood, 200), (ItemID.WoodWall, 100), (ItemID.WoodenDoor, 1), (ItemID.WoodenChair, 1), (ItemID.WorkBench, 1), (ItemID.Torch, 20) })
			{ var it = new Item(); it.SetDefaults(item); it.stack = n; ((Body.AgentBody)a.Body).Inv.AddToBag(it); }
			WorldScan.Pass(AgentRegistry.Snapshot());
			foreach (var ag in AgentRegistry.Snapshot()) AgentWatch.AfterScan(ag);
			return new JObject { ["token"] = a.Token, ["id"] = a.Id, ["levy_id"] = rec.Id, ["x0"] = X0, ["y0"] = Y0, ["ore"] = new JArray(X0 + 20, Y0 - 2), ["spawn"] = new JArray(Main.spawnTileX, Main.spawnTileY), ["chest"] = new JArray(chestAt.X, chestAt.Y, ci), ["chest_at"] = ci >= 0 && Main.chest[ci] != null ? new JArray(Main.chest[ci].x, Main.chest[ci].y) : null, ["build"] = new JArray(X0 + 60, Y0 - 1) };
		}

		/// <summary>The tooling checks' scene beside the real-body strip: a stone mass with an Iron Anvil and a Furnace set into it (a dig must not break them), and a 2-wide pit nine deep with a floor (a climb needs building).</summary>
		private static object ToolingScene(JObject j)
		{
			int X0 = ArenaX0, Y0 = ArenaY0, FX = X0 + 100;
			for (int x = FX + 4; x <= FX + 16; x++) for (int y = Y0 - 6; y < Y0; y++) Solid(x, y, TileID.Stone);
			for (int x = FX + 7; x <= FX + 13; x++) for (int y = Y0 - 3; y < Y0; y++) Air(x, y);
			WorldGen.PlaceTile(FX + 8, Y0 - 1, TileID.Anvils, true, true);
			WorldGen.PlaceTile(FX + 11, Y0 - 1, TileID.Furnaces, true, true);
			for (int x = FX + 3; x <= FX + 17; x++) for (int y = Y0 - 7; y < Y0 + 1; y++) WorldGen.SquareTileFrame(x, y, false);
			int PX = X0 + 124;
			for (int x = PX; x <= PX + 9; x++) for (int y = Y0; y <= Y0 + 12; y++) Solid(x, y, TileID.Stone);
			for (int x = PX + 4; x <= PX + 5; x++) for (int y = Y0; y <= Y0 + 8; y++) Air(x, y);
			for (int x = PX - 1; x <= PX + 10; x++) for (int y = Y0 - 1; y <= Y0 + 13; y++) WorldGen.SquareTileFrame(x, y, false);
			var anvil = Main.tile[FX + 8, Y0 - 1]; var furn = Main.tile[FX + 11, Y0 - 1];
			return new JObject { ["fx"] = FX, ["anvil"] = new JArray(FX + 8, Y0 - 1), ["furnace"] = new JArray(FX + 11, Y0 - 1), ["anvil_type"] = anvil.HasTile ? (int)anvil.TileType : -1, ["furnace_type"] = furn.HasTile ? (int)furn.TileType : -1, ["pit_x"] = new JArray(PX + 4, PX + 5), ["pit_floor_feet_y"] = Y0 + 8, ["top_x"] = PX + 1 };
		}

		/// <summary>kind "fill_shaft": the shaft is filled again; kind "shaft": a stone block with a brick surface far east (x0+340..x0+425, 41 deep) with a 2-wide shaft 30 deep at x0+363..364 (the body climbs out of it), dammed on both sides against the world's water; kind "strip": the strip carried 180 tiles further east (a long flat road).</summary>
		private static object FixScene(JObject j)
		{
			int X0 = ArenaX0, Y0 = ArenaY0; string kind = (string)j["kind"];
			// the shaft block stands far east of everything else the lab uses (x0+340..x0+425): open sky over a brick surface, stone under it, a 2-wide shaft 30 deep at x0+363..364
			const int SB0 = 340, SB1 = 425, SX = 363;
			if (kind == "shaft")
			{
				for (int x = X0 + SB0; x <= X0 + SB1; x++)
				{
					for (int y = Y0 - 60; y < Y0; y++) { Air(x, y); Tile w = Main.tile[x, y]; w.WallType = 0; }
					for (int y = Y0; y < Y0 + 4; y++) Solid(x, y, TileID.GrayBrick);
					for (int y = Y0 + 4; y <= Y0 + 44; y++) Solid(x, y, TileID.Stone);
				}
				for (int x = X0 + SX; x <= X0 + SX + 1; x++) for (int y = Y0; y <= Y0 + 29; y++) Air(x, y);
				// a brick wall the full height of the cleared sky on both sides: ShipWorld has a pocket of water in the hill just east of the block (x0+426..x0+440, from about y0-34 down). Clearing the sky
				// opened it, the water ran onto the brick surface as a pond two tiles deep and filled every hole a check dug, and whether a dig from the surface met the water rule (dig_to stops at water
				// ahead) hung on how far the pond had drained that tick
				for (int y = Y0 - 62; y < Y0 + 4; y++) { Solid(X0 + SB0 - 1, y, TileID.GrayBrick); Solid(X0 + SB1 + 1, y, TileID.GrayBrick); }
				for (int x = X0 + SB0 - 2; x <= X0 + SB1 + 2; x++) for (int y = Y0 - 62; y <= Y0 + 46; y++) WorldGen.SquareTileFrame(x, y, false);
				return new JObject { ["world_surface"] = (int)Main.worldSurface, ["shaft_x"] = new JArray(X0 + SX, X0 + SX + 1), ["top_feet_y"] = Y0 - 1, ["floor_feet_y"] = Y0 + 29, ["depth"] = 30, ["home_x"] = X0 + 380, ["dig_x"] = X0 + 395 };
			}
			if (kind == "fill_shaft")
			{
				for (int x = X0 + SX; x <= X0 + SX + 1; x++) for (int y = Y0; y <= Y0 + 29; y++) Solid(x, y, y < Y0 + 4 ? TileID.GrayBrick : TileID.Stone);
				for (int x = X0 + SX - 3; x <= X0 + SX + 4; x++) for (int y = Y0 - 2; y <= Y0 + 31; y++) WorldGen.SquareTileFrame(x, y, false);
				return new JObject { ["filled"] = true };
			}
			if (kind == "strip")
			{
				for (int x = X0 + 151; x <= X0 + 330; x++)
				{
					for (int y = Y0 - 60; y < Y0; y++) { Air(x, y); Tile w = Main.tile[x, y]; w.WallType = 0; }
					for (int y = Y0; y < Y0 + 4; y++) Solid(x, y, TileID.GrayBrick);
				}
				for (int x = X0 + 150; x <= X0 + 331; x++) for (int y = Y0 - 62; y < Y0 + 6; y++) WorldGen.SquareTileFrame(x, y, false);
				return new JObject { ["east_end_x"] = X0 + 330 };
			}
			throw new ArgumentException("lab_fix_scene: kind is shaft or strip");
		}

		/// <summary>World ticks timed with the agents' upkeep (real) against the same ticks with the agents detached; the upkeep share is also read directly.</summary>
		private static object Perf(JObject j)
		{
			int ticks = (int?)j["ticks"] ?? 300;
			var saved = AgentRegistry.Snapshot();
			double Run()
			{
				var l = new List<double>();
				for (int i = 0; i < ticks; i++) { long t0 = Stopwatch.GetTimestamp(); AgentWorldDriver.LabStep(); l.Add((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency); }
				l.Sort(); return l.Average();
			}
			double on = Run();
			var upk = AgentWorldDriver.UpkeepMsMean;
			lock (AgentRegistry.Agents) { AgentRegistry.Agents.Clear(); }
			double off = Run();
			lock (AgentRegistry.Agents) { AgentRegistry.Agents.AddRange(saved); }
			double on2 = Run();
			return new JObject { ["ticks"] = ticks, ["agents"] = saved.Count, ["tick_ms_with_agents"] = Math.Round((on + on2) / 2, 3), ["tick_ms_without"] = Math.Round(off, 3), ["upkeep_ms_mean"] = Math.Round(upk, 3), ["scan_ms_per_scanning_tick"] = Math.Round(AgentWorldDriver.ScanMsMean, 3), ["scan_ms_per_tick"] = Math.Round(AgentWorldDriver.ScanMsPerTick, 4), ["scan_ms_max_tick"] = Math.Round(AgentWorldDriver.ScanMsMax, 3), ["scan_ms_p99_tick"] = Math.Round(AgentWorldDriver.ScanPercentile(0.99), 3), ["scan_ms_p50_tick"] = Math.Round(AgentWorldDriver.ScanPercentile(0.5), 3), ["scan_ticks_sampled"] = AgentWorldDriver.ScanSamples.Count, ["scan_max_tick_what"] = AgentWorldDriver.ScanMaxWhat, ["scan_ms_max_tick_with_gc"] = Math.Round(AgentWorldDriver.ScanMsMaxGc, 3), ["full_pass_ms"] = Math.Round(FullPassMs(), 3), ["clusters"] = WorldScan.LastClusters, ["scan_every"] = AgentMode.ScanEvery };
		}

		private static double FullPassMs()
		{
			var l = new List<double>();
			for (int i = 0; i < 10; i++) { long t0 = Stopwatch.GetTimestamp(); WorldScan.Pass(AgentRegistry.Snapshot()); l.Add((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency); }
			l.Sort(); return l[l.Count / 2];
		}

		/// <summary>A stand-in body for the lab: straight-line moves at 5 px/tick, mining in 10 ticks (the tile goes, its ore item lands in the bag), chests within 6 tiles.</summary>
		public sealed class StubBody : IAgentBody
		{
			public StubBody(int levyId, Vector2 at) { LevyId = levyId; _pos = at - new Vector2(0, 21); for (int i = 0; i < BagItems.Length; i++) BagItems[i] = new Item(); for (int i = 0; i < ArmorItems.Length; i++) ArmorItems[i] = new Item(); }
			public int LevyId { get; }
			private Vector2 _pos; private Vector2? _goal; private float _reach; private int _timer; private Action _onDone; private string _action;
			public readonly Item[] BagItems = new Item[50]; public readonly Item[] ArmorItems = new Item[20];
			public Vector2 Position => _pos;
			public Item[] Bag => BagItems; public Item[] Armor => ArmorItems;
			public bool IsBusy => _action != null;
			public string CurrentAction => _action;
			public AgentActionResult LastResult { get; private set; }
			public Point FeetTile => new Point((int)(_pos.X / 16), (int)((_pos.Y + 21) / 16));
			public long Coins { get { long c = 0; foreach (var i in BagItems) if (!i.IsAir && i.IsACoin) c += (long)i.stack * (i.type == ItemID.CopperCoin ? 1 : i.type == ItemID.SilverCoin ? 100 : i.type == ItemID.GoldCoin ? 10000 : 1000000); return c; } }
			public int OpenChestIndex { get; private set; } = -1;
			public int MinedTiles;

			private AgentActionResult Start(string what, int ticks, Action done) { if (IsBusy) return AgentActionResult.Fail("busy: " + _action); _action = what; _timer = ticks; _onDone = done; LastResult = null; return AgentActionResult.Success("started " + what); }
			public void Tick()
			{
				var rec = global::Levy.Common.Systems.RosterSystem.Instance.Regulars.FirstOrDefault(r => r.Id == LevyId);
				if (_goal.HasValue)
				{
					Vector2 d = _goal.Value - _pos;
					if (d.Length() <= Math.Max(5f, _reach)) { _goal = null; Finish(AgentActionResult.Success("arrived")); }
					else
					{
						_pos += Vector2.Normalize(d) * 5f;
						if (_dig) { int tx = (int)(_pos.X / 16), ty = (int)(_pos.Y / 16); for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { Tile t = Main.tile[tx + dx, ty + dy]; if (t.HasTile) { WorldGen.KillTile(tx + dx, ty + dy, false, false, true); if (Main.tile[tx + dx, ty + dy].HasTile) { Tile tt = Main.tile[tx + dx, ty + dy]; tt.HasTile = false; } MinedTiles++; } } }
					}
				}
				else if (_action != null && --_timer <= 0) { var a = _onDone; _onDone = null; a?.Invoke(); if (_action != null) Finish(AgentActionResult.Success(_action + " done")); }
				if (rec != null && rec.HasBody) { var n = Main.npc[rec.BodyIndex]; n.Center = _pos; n.velocity = Vector2.Zero; rec.HoldPos = n.Bottom; }
			}
			private void Finish(AgentActionResult r) { LastResult = r; _action = null; _dig = false; }
			private bool Near(Point t, float tiles) => Vector2.Distance(_pos / 16f, t.ToVector2() + new Vector2(0.5f)) <= tiles;

			public AgentActionResult GoTo(Point tile, bool walkOnly = false) { if (IsBusy) return AgentActionResult.Fail("busy"); _action = "goto"; _reach = 4; _goal = tile.ToVector2() * 16f + new Vector2(8, -13); LastResult = null; return AgentActionResult.Success("walking"); }
			public AgentActionResult GoNear(Point tile, int reachTiles = 4, bool walkOnly = false) { if (Near(tile, reachTiles)) { LastResult = AgentActionResult.Success("already in reach"); return LastResult; } if (IsBusy) return AgentActionResult.Fail("busy"); _action = "gonear"; _reach = (reachTiles - 0.5f) * 16f; _goal = tile.ToVector2() * 16f + new Vector2(8, 8); LastResult = null; return AgentActionResult.Success("walking"); }
			public AgentActionResult Mine(Point tile, bool wall = false)
			{
				if (!Near(tile, 7)) return AgentActionResult.Fail("out of reach");
				Tile t = Main.tile[tile.X, tile.Y]; if (!t.HasTile) return AgentActionResult.Fail("nothing there");
				int type = t.TileType;
				return Start("mine", 10, () =>
				{
					int item = 0; foreach (var kv in ContentSamples.ItemsByType) if (kv.Value.createTile == type && kv.Value.placeStyle == 0) { item = kv.Key; break; }
					WorldGen.KillTile(tile.X, tile.Y, false, false, true);
					if (Main.tile[tile.X, tile.Y].HasTile) { Tile tt = Main.tile[tile.X, tile.Y]; tt.HasTile = false; }
					MinedTiles++;
					if (item > 0) AddToBag(item, 1);
				});
			}
			public void AddToBag(int type, int n)
			{
				foreach (var i in BagItems) if (!i.IsAir && i.type == type && i.stack < i.maxStack) { i.stack += n; return; }
				foreach (var i in BagItems) if (i.IsAir) { i.SetDefaults(type); i.stack = n; return; }
			}
			public AgentActionResult Place(Point tile, int itemType) => AgentActionResult.Fail("stub body: no placing");
			public AgentActionResult OpenChest(int chestIndex)
			{
				if (chestIndex < 0 || chestIndex >= Main.maxChests || Main.chest[chestIndex] == null) return AgentActionResult.Fail("no such chest");
				var c = Main.chest[chestIndex]; if (!Near(new Point(c.x, c.y), 6)) return AgentActionResult.Fail("chest out of reach");
				OpenChestIndex = chestIndex; LastResult = AgentActionResult.Success("opened"); return LastResult;
			}
			public AgentActionResult CloseChest() { OpenChestIndex = -1; LastResult = AgentActionResult.Success("closed"); return LastResult; }
			public AgentActionResult TakeFromChest(int chestIndex, int slot, int count)
			{
				if (chestIndex != OpenChestIndex) return AgentActionResult.Fail("chest not open");
				var it = Main.chest[chestIndex].item[slot]; if (it == null || it.IsAir) return AgentActionResult.Fail("empty slot");
				int n = Math.Min(count, it.stack); AddToBag(it.type, n); it.stack -= n; if (it.stack <= 0) it.TurnToAir();
				LastResult = AgentActionResult.Success($"took {n}"); return LastResult;
			}
			public AgentActionResult PutInChest(int chestIndex, int bagSlot) => AgentActionResult.Fail("stub body");
			public AgentActionResult UseItem(int bagSlot, Vector2? target = null, int? targetAgentLevyId = null)
			{
				var it = bagSlot >= 0 && bagSlot < BagItems.Length ? BagItems[bagSlot] : null;
				if (it == null || it.IsAir || it.healLife <= 0) return AgentActionResult.Fail("stub body: only healing potions");
				var rec = global::Levy.Common.Systems.RosterSystem.Instance.Regulars.FirstOrDefault(r => r.Id == LevyId);
				if (rec == null || !rec.HasBody) return AgentActionResult.Fail("no body");
				var n = Main.npc[rec.BodyIndex]; n.life = Math.Min(n.lifeMax, n.life + it.healLife); n.AddBuff(BuffID.PotionSickness, 60 * 60);
				if (--it.stack <= 0) it.TurnToAir();
				LastResult = AgentActionResult.Success("drank"); return LastResult;
			}
			public AgentActionResult Craft(int recipeIndex, int times) => AgentActionResult.Fail("stub body");
			public AgentActionResult Buy(int npcIndex, int shopSlot, int count) => AgentActionResult.Fail("stub body");
			public AgentActionResult Sell(int npcIndex, int bagSlot) => AgentActionResult.Fail("stub body");
			public AgentActionResult Equip(int bagSlot, int equipSlot) => AgentActionResult.Fail("stub body");
			private bool _dig;
			public AgentActionResult DigTo(Point tile) { if (IsBusy) return AgentActionResult.Fail("busy"); _action = "dig_to"; _reach = 8; _dig = true; _goal = tile.ToVector2() * 16f + new Vector2(8, -13); LastResult = null; return AgentActionResult.Success("digging"); }
			public AgentActionResult BridgeTo(Point tile, int itemType = 0) => AgentActionResult.Fail("stub body: no bridging");
			public AgentActionResult ClimbRope(int tiles) => AgentActionResult.Fail("stub body: no climbing");
			public AgentActionResult Inventory(string op, int bagSlot = -1) => AgentActionResult.Fail("stub body");
			public AgentActionResult MoveSlot(int fromSlot, int toSlot) => AgentActionResult.Fail("stub body");
			public AgentActionResult SetSpawn(Point bedTile) => AgentActionResult.Fail("stub body");
			public AgentActionResult Service(int npcIndex, string service, int bagSlot = -1) => AgentActionResult.Fail("stub body");
			public AgentActionResult Interact(Point tile) => AgentActionResult.Fail("stub body");
			public AgentActionResult HousingQuery(Point tile) => AgentActionResult.Fail("stub body");
			public void Cancel() { _goal = null; _onDone = null; if (_action != null) Finish(AgentActionResult.Fail("cancelled")); }
		}
	}
}
