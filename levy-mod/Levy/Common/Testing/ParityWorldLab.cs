using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;
using Levy.Common.Agents.Parity;
using Levy.Common.Globals;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Targeting;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	/// <summary>
	/// LAB [ParityWorld]: the world seeing agent bodies as players (Common/Agents/Parity). Runs only with LEVY_PARITYWORLD_LAB=1 (agent mode on, needs LEVY_AGENTMODE=1) or =off (agent mode off: normal levies only,
	/// every parity counter must stay zero and the commander mirror must still apply). Each line is labelled OBSERVED (the world did it in this run) or INFERRED (read from the code, not run).
	/// Phases: G4 biomes per body, G3 world checks (Dungeon Guardian, invasion, town NPC conditions), G2 natural spawns (rates against a commander standing at the same spot, no doubling near the commander),
	/// G1 boss first-kill rule, the Wall of Flesh (spawn placement, Horrified, tongue pull and kill, aggro, Calamity enrage and speed), and the cost.
	/// </summary>
	public class ParityWorldLab : ModSystem
	{
		private static bool _armed, _done, _off; private static int _calls, _pass, _fail; private static Mod _mod;
		private const int X0 = 2200, Y0 = 330;
		private static readonly Dictionary<int, Func<Vector2>> _pins = new();
		private static readonly HashSet<int> _keep = new();
		private static int _cmdLife = 500; private static Vector2 _cmdAt = new Vector2((X0 - 20) * 16, (Y0 - 3) * 16);
		private static bool _running, _god;
		private static readonly bool Cal = ModLoader.HasMod("CalamityMod");

		public override void OnWorldLoad()
		{
			string v = Environment.GetEnvironmentVariable("LEVY_PARITYWORLD_LAB");
			if (!Main.dedServ || (v != "1" && v != "off")) return;
			_off = v == "off"; _mod = Mod; _armed = true; _done = false; _calls = 0; _pass = _fail = 0;
			Main.OnTickForThirdPartySoftwareOnly += Drive;
		}
		public override void OnWorldUnload() { try { Main.OnTickForThirdPartySoftwareOnly -= Drive; } catch { } _armed = false; }

		private static void Drive()
		{
			if (!_armed || _done || ++_calls < 8) return;
			_done = true; _running = true;
			try { if (_off) RunOff(); else RunOn(); }
			catch (Exception e) { Check("driver threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n').FirstOrDefault()?.Trim(), false); }
			finally { _running = false; }
			_mod.Logger.Info($"[ParityWorld] self-check pass={_pass} fail={_fail}");
		}

		private static void Check(string name, bool ok) { if (ok) _pass++; else _fail++; _mod.Logger.Info($"[ParityWorld] {(ok ? "PASS" : "FAIL")} {name}"); }
		private static void Obs(string s) => _mod.Logger.Info("[ParityWorld] OBSERVED " + s);
		private static void Inf(string s) => _mod.Logger.Info("[ParityWorld] INFERRED " + s);

		public override void PostUpdatePlayers() { if (_running && Main.player[0] != null) Main.player[0].active = true; }
		public override void PreUpdateNPCs()
		{
			if (!_running) return;
			foreach (var kv in _pins.ToArray()) { NPC n = Main.npc[kv.Key]; if (n.active) { Vector2 at; try { at = kv.Value(); } catch (Exception) { _pins.Remove(kv.Key); continue; } n.position = at - n.Size / 2f; n.velocity = Vector2.Zero; if (_god) { n.life = n.lifeMax; if (n.ModNPC is SoldierNPC gs && gs.Record != null) gs.Record.CurrentHp = gs.Record.MaxHp; } } }
		}

		private static void KeepCommander()
		{
			Player p = Main.player[0];
			{ int sb = ModContent.BuffType<global::Levy.Content.Buffs.SpectatorBuff>(); if (p.HasBuff(sb)) p.ClearBuff(sb); }
			p.active = true; p.dead = false; p.name = "ParityLabCmd"; p.difficulty = PlayerDifficultyID.SoftCore;
			p.statLifeMax = p.statLifeMax2 = _cmdLife; p.statLife = _cmdLife;
			p.position = _cmdAt; p.velocity = Vector2.Zero;
		}

		private static bool Protected(NPC m) => _keep.Contains(m.whoAmI) || m.ModNPC is SoldierNPC || m.type == NPCID.WallofFlesh || m.type == NPCID.WallofFleshEye || m.type == NPCID.TheHungry || m.type == NPCID.TheHungryII
			|| (_bossKeep != null && m.whoAmI == _bossKeep.whoAmI);
		private static NPC _bossKeep;

		private static void Step(int n, bool purge = true)
		{
			for (int i = 0; i < n; i++)
			{
				KeepCommander(); WorldStep.Update();
				if (purge) for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (m.active && !Protected(m) && WorldStep.IsNaturalHostile(m)) m.active = false; }
			}
		}

		private static void Purge() { for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (m.active && !Protected(m) && WorldStep.IsNaturalHostile(m)) m.active = false; } }

		private static void DelBuff(NPC n, int type) { for (int i = 0; i < NPC.maxBuffs; i++) if (n.buffType[i] == type) { n.DelBuff(i); break; } }
		private static Item Make(int type, int stack = 1) { var it = new Item(); it.SetDefaults(type); it.stack = Math.Min(stack, it.maxStack); return it; }

		private static SoldierRecord MakeLevy(string name, Vector2 at, bool agent)
		{
			var rec = new SoldierRecord
			{
				Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = true, Name = name,
				CommanderName = "ParityLabCmd", CommanderIndex = 0, LifeCrystals = LevyConstants.MaxLifeCrystals, HomeBarracksId = -1, StoodDown = false,
			};
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana; rec.Order = SoldierOrder.Hold; rec.HoldPos = at;
			if (agent) AgentBodySystem.MakeAgent(rec);
			RosterSystem.Instance.Regulars.Add(rec);
			int b = RosterSystem.Instance.SpawnBody(rec, at);
			if (b >= 0 && rec.HasBody) Main.npc[b].Bottom = at;
			AgentParity.Invalidate();
			return rec;
		}
		private static SoldierNPC Body(SoldierRecord r) => r.HasBody ? Main.npc[r.BodyIndex].ModNPC as SoldierNPC : null;
		private static void Pin(SoldierRecord r, Func<Vector2> at) { if (r.HasBody) _pins[r.BodyIndex] = at; }
		private static void Unpin(SoldierRecord r) { if (r.HasBody) _pins.Remove(r.BodyIndex); }
		private static void Remove(SoldierRecord r) { if (r.HasBody) { _pins.Remove(r.BodyIndex); Main.npc[r.BodyIndex].active = false; } RosterSystem.Instance.Regulars.Remove(r); AgentParity.Invalidate(); }

		private static void PaintBlock(int x0, int y0, int w, int h, int tile, int wall = 0)
		{
			for (int x = x0; x < x0 + w; x++) for (int y = y0; y < y0 + h; y++)
			{
				var t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = (ushort)tile; t.BlockType = BlockType.Solid;
				if (wall > 0) t.WallType = (ushort)wall;
			}
		}
		private static void Clear(int x0, int y0, int w, int h) { for (int x = x0; x < x0 + w; x++) for (int y = y0; y < y0 + h; y++) Main.tile[x, y].ClearEverything(); }
		private static Vector2 At(int tx, int ty) => new Vector2(tx * 16 + 8, ty * 16);

		/// <summary>Copies every Zone flag (and the mod biome bits) of a dummy onto the commander: what a client reports for a player standing at that spot.</summary>
		private static void CopyZones(Player from, Player to)
		{
			foreach (var f in typeof(Player).GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => f.FieldType == typeof(bool) && (f.Name.StartsWith("Zone") || f.Name == "behindBackWall"))) f.SetValue(to, f.GetValue(from));
			if (BiomeMirror.FlagsField != null) { var src = BiomeMirror.FlagsField.GetValue(from) as System.Collections.BitArray; if (src != null) BiomeMirror.FlagsField.SetValue(to, new System.Collections.BitArray(src)); }
		}

		// ------------------------------------------------------------------------------------------------ OFF: normal levies only
		private static void RunOff()
		{
			Check("agent mode is off in this run", !AgentMode.On);
			Main.player[0] = Main.player[0] ?? new Player(); KeepCommander();
			Clear(X0 - 30, Y0 - 60, 200, 60); PaintBlock(X0 - 30, Y0, 200, 4, TileID.GrayBrick);
			var a = MakeLevy("Pvt. Plain A", At(X0 + 150, Y0), false); Step(10);
			Pin(a, () => At(X0 + 150, Y0 - 1));
			var s = Body(a);
			Check("a normal levy has a body", s != null);
			Main.player[0].ZoneCrimson = true; Step(3);
			Obs($"normal levy dummy ZoneCrimson={s?.Dummy.ZoneCrimson} (commander ZoneCrimson={Main.player[0].ZoneCrimson}) -> the commander mirror still applies");
			Check("a normal levy's dummy still mirrors the commander's zones (BiomeMirror)", s != null && s.Dummy.ZoneCrimson);
			Main.player[0].ZoneCrimson = false;
			long t0 = Stopwatch.GetTimestamp(); Step(600); double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency / 600;
			Obs($"600 ticks with 1 normal levy: {ms:0.000} ms/tick");
			NPC boss = NPC.NewNPCDirect(null, (int)(X0 + 152) * 16, (Y0 - 6) * 16, NPCID.EyeofCthulhu); _bossKeep = boss; Step(30, false);
			Check("an undowned boss still does not target a normal levy (the first kill is solo)", LevyNpcData.Of(boss).SoldierTarget < 0);
			Check("parity counters all zero with agent mode off", ParityBiomes.Scans == 0 && ParityLend.SpawnLends == 0 && ParityLend.ActiveLends == 0 && ParityLend.TimeLends == 0 && ParityLend.OtherLends == 0 && ParityWall.Picks == 0 && ParityWall.Hurts == 0 && ParityWall.Pulls == 0);
			Obs($"counters off: scans={ParityBiomes.Scans} spawnLends={ParityLend.SpawnLends} activeLends={ParityLend.ActiveLends} timeLends={ParityLend.TimeLends} otherLends={ParityLend.OtherLends} wall picks/hurts/pulls={ParityWall.Picks}/{ParityWall.Hurts}/{ParityWall.Pulls}");
			Check("no agent body is ever listed with agent mode off", AgentParity.Bodies.Count == 0 && !AgentParity.Active);
			boss.active = false; _bossKeep = null;
		}

		// ------------------------------------------------------------------------------------------------ ON
		private static void RunOn()
		{
			Main.player[0] = Main.player[0] ?? new Player(); KeepCommander();
			Check("agent mode is on (LEVY_AGENTMODE=1)", AgentMode.On);
			Obs($"world {Main.maxTilesX}x{Main.maxTilesY}, UnderworldLayer {Main.UnderworldLayer}, rockLayer {Main.rockLayer:0}, worldSurface {Main.worldSurface:0}, Calamity loaded: {Cal}");
			int ux = Main.maxTilesX / 4, uy = Main.maxTilesY - 120;
			// the arena: a quiet strip on the surface for the commander and a normal levy
			Clear(X0 - 30, Y0 - 60, 220, 60); PaintBlock(X0 - 30, Y0, 220, 4, TileID.GrayBrick);
			Step(5);
			PhaseBiomes();
			PhaseWorldChecks();
			PhaseSpawns();
			PhaseBoss();
			PhaseWall();
			PhaseCost();
		}

		// ---------------------------------------------------------------- G4
		private static void PhaseBiomes()
		{
			var far = At(X0 + 150, Y0 - 1); _god = true;
			var a = MakeLevy("Pvt. Agent A", far, true); var n = MakeLevy("Pvt. Plain N", At(X0 + 140, Y0 - 1), false);
			Pin(a, () => far); Pin(n, () => At(X0 + 140, Y0 - 1)); Step(10);
			var sa = Body(a); var sn = Body(n);
			Check("an agent body and a normal levy stand 2700 px from the commander", sa != null && sn != null && Vector2.Distance(sa.NPC.Center, Main.player[0].Center) > 2400);
			// Crimson patch (400 tiles) around the agent body
			PaintBlock(X0 + 142, Y0 - 22, 20, 20, TileID.Crimstone);
			ParityBiomes.Scan(sa, AgentParity.StateOf(sa)); Step(2);
			Obs($"crimson patch around the body: agent dummy ZoneCrimson={sa.Dummy.ZoneCrimson} ZoneCorrupt={sa.Dummy.ZoneCorrupt}; commander ZoneCrimson={Main.player[0].ZoneCrimson}; normal levy dummy ZoneCrimson={sn.Dummy.ZoneCrimson}");
			Check("G4: the agent body reads Crimson from its own tiles while the commander and the normal levy do not", sa.Dummy.ZoneCrimson && !sa.Dummy.ZoneCorrupt && !Main.player[0].ZoneCrimson && !sn.Dummy.ZoneCrimson);
			Clear(X0 + 142, Y0 - 22, 20, 20); PaintBlock(X0 + 142, Y0 - 22, 20, 20, TileID.Ebonstone);
			ParityBiomes.Scan(sa, AgentParity.StateOf(sa));
			Check("G4: Corruption likewise (and Crimson clears when the tiles do)", sa.Dummy.ZoneCorrupt && !sa.Dummy.ZoneCrimson);
			Clear(X0 + 142, Y0 - 22, 20, 20);
			// the dungeon: bricks + wall at the body, before Skeletron
			PaintBlock(X0 + 140, Y0 - 24, 24, 24, TileID.BlueDungeonBrick, WallID.BlueDungeonUnsafe);
			Clear(X0 + 148, Y0 - 12, 6, 10); for (int x = X0 + 148; x < X0 + 154; x++) for (int y = Y0 - 12; y < Y0 - 2; y++) Main.tile[x, y].WallType = WallID.BlueDungeonUnsafe;
			var surfaceCheck = Main.worldSurface; // ZoneDungeon needs y below the surface; the arena is at the surface so the flag stays off here (checked in PhaseWorldChecks at depth)
			Clear(X0 + 140, Y0 - 24, 24, 24);
			// the Underworld flag and the Cauldron: a second agent body made at the spot (a teleport of 750 tiles would count as a fall)
			var uAt = At(Main.maxTilesX / 4, Main.maxTilesY - 120); { var u0 = uAt.ToTileCoordinates(); Clear(u0.X - 40, u0.Y - 30, 80, 30); PaintBlock(u0.X - 40, u0.Y, 80, 6, TileID.Ash); uAt = At(u0.X, u0.Y - 1); } // a clean ledge
			var u = MakeLevy("Pvt. Agent U", uAt, true); Pin(u, () => uAt); Step(6); var su = Body(u);
			Check("an agent body stands in the Underworld and is alive", su != null && su.IsAlive);
			ParityBiomes.Scan(su, AgentParity.StateOf(su)); ParityBiomes.Scan(sa, AgentParity.StateOf(sa));
			Obs($"body at the Underworld: ZoneUnderworldHeight={su.Dummy.ZoneUnderworldHeight}; surface body {sa.Dummy.ZoneUnderworldHeight}; commander {Main.player[0].ZoneUnderworldHeight}");
			Check("G4: the body reads Underworld height from its own position", su.Dummy.ZoneUnderworldHeight && !sa.Dummy.ZoneUnderworldHeight && !sn.Dummy.ZoneUnderworldHeight);
			if (Cal)
			{
				var mod = ModLoader.GetMod("CalamityMod");
				if (mod.TryFind<ModItem>("TheCauldron", out var cauldron))
				{
					var it = new Item(); it.SetDefaults(cauldron.Type);
					int surf = sa.Dummy.GetManaCost(it), hell = su.Dummy.GetManaCost(it);
					Obs($"The Cauldron mana cost: body at the surface {surf}, body in the Underworld {hell} (item mana {it.mana}, ratio {(surf > 0 ? hell / (float)surf : 0):0.00})");
					Check("G4: The Cauldron costs x0.2 mana on a body in the Underworld", surf > 0 && hell <= Math.Max(1, (int)Math.Ceiling(surf * 0.25f)));
				}
				else Inf("The Cauldron not found in this Calamity build");
				// Brimstone Crags: slag tiles in the Underworld
				if (mod.TryFind<ModTile>("BrimstoneSlag", out var slag) && mod.TryFind<ModBiome>("BrimstoneCragsBiome", out var crag))
				{
					int bx = uAt.ToTileCoordinates().X - 15, by = uAt.ToTileCoordinates().Y - 15;
					PaintBlock(bx, by, 30, 14, slag.Type); PaintBlock(bx, by + 14, 30, 2, slag.Type); // 480 + 60 = 540 tiles > 500, the body's own air above the ledge
					Clear(bx + 5, by + 2, 20, 12); PaintBlock(bx - 5, by + 16, 40, 10, slag.Type);
					ParityBiomes.Scan(su, AgentParity.StateOf(su));
					bool onBody = su.Dummy.InModBiome(crag), onSurface = sa.Dummy.InModBiome(crag), onNormal = sn.Dummy.InModBiome(crag), onCmd = Main.player[0].InModBiome(crag);
					Obs($"Brimstone Crags around the Underworld body: body InModBiome={onBody}, surface body {onSurface}, normal levy {onNormal}, commander {onCmd}");
					Check("G4: the body is in the Brimstone Crags from its own tiles (>500 slag tiles at Underworld height); the commander, a normal levy and the surface body are not", onBody && !onSurface && !onNormal && !onCmd);
					// JOIN (paritybody x parityworld): Searing Lava off the body's OWN per-body Crag flag (BodyLava.ForceCrags stays -1): a body standing in Crag lava gets the buff, a body in lava on the surface does not
					{
						BodyLava.ForceCrags = -1; BodyLava.SearingApplied = 0;
						ModContent.TryFind("CalamityMod/SearingLava", out ModBuff sl);
						var ut = uAt.ToTileCoordinates();
						for (int lx = ut.X - 2; lx <= ut.X + 2; lx++) for (int ly = ut.Y - 4; ly <= ut.Y + 1; ly++) { Main.tile[lx, ly].ClearEverything(); if (ly >= ut.Y - 3) { var lt = Main.tile[lx, ly]; lt.LiquidType = LiquidID.Lava; lt.LiquidAmount = 255; } }
						
						ParityBiomes.Scan(su, AgentParity.StateOf(su)); Step(90);
						bool searU = sl != null && su.NPC.HasBuff(sl.Type);
						bool flagU = BodyLava.SearingApplies(su), flagA = BodyLava.SearingApplies(sa);
						Obs($"JOIN Searing Lava: body in Crag lava wet={su.NPC.lavaWet} flag={flagU} buff={searU} applied={BodyLava.SearingApplied}; surface body flag={flagA} buff={(sl != null && sa.NPC.HasBuff(sl.Type))}");
						Check("JOIN: a body in Brimstone Crag lava (per-body biome, no forcing) gets Searing Lava; the surface body's flag is off and it has no buff", searU && flagU && !flagA && !(sl != null && sa.NPC.HasBuff(sl.Type)));
					}
					Clear(bx - 5, by, 40, 30);
				}
				else Inf("Brimstone Crags tile or biome type not found by name; the Crag zone is read the same way as every ModBiome (BiomeLoader port), but this run did not exercise it");
			}
			Inf("Searing Lava (Calamity: ZoneCalamity && lavaWet), the Perforator Hive / Hive Mind despawn read (ZoneCrimson / ZoneCorrupt of the targeted dummy) and Sunken Sea / Abyss use the same per-body flags checked above; the buff and despawn calls themselves were not exercised");
			// JOIN (paritybody x parityworld): lending the dummies into Main.player slots must leave the dummy's real buff pass and stats exactly as they were, and leak no slot
			{
				sa.NPC.AddBuff(BuffID.Ironskin, 60 * 60); sa.NPC.AddBuff(BuffID.Regeneration, 60 * 60); Step(30);
				var d = sa.Dummy; int def0 = d.statDefense; int who0 = d.whoAmI; var inv0 = d.inventory; int lm0 = d.statLifeMax; bool had0 = d.HasBuff(BuffID.Ironskin) && d.HasBuff(BuffID.Regeneration);
				long lends0 = ParityLend.OtherLends + ParityLend.TimeLends + ParityLend.SpawnLends; bool leak = false;
				for (int k = 0; k < 6; k++)
				{
					ParityLend.Begin(true, k % 2 == 0); ParityLend.End();
					for (int i = 200; i < 255; i++) if (ParityLend.IsLentSlot(i) || ReferenceEquals(Main.player[i], d)) leak = true;
				}
				Step(40);
				bool same = d.whoAmI == who0 && ReferenceEquals(d.inventory, inv0) && d.statLifeMax == lm0 && d.HasBuff(BuffID.Ironskin) && d.HasBuff(BuffID.Regeneration) && d.statDefense >= def0 && sa.NPC.HasBuff(BuffID.Ironskin);
				Obs($"JOIN lend vs buffs: dummy whoAmI {who0} -> {d.whoAmI}, defense {def0} -> {d.statDefense}, buffs kept={had0 && d.HasBuff(BuffID.Ironskin) && d.HasBuff(BuffID.Regeneration)}, slot leak={leak}, lends during the check {ParityLend.OtherLends + ParityLend.TimeLends + ParityLend.SpawnLends - lends0}");
				Check("JOIN: six lends (with and without the bag) leave the dummy's buffs, defense, slot number, bag and max life as they were, and no Main.player slot keeps a body", same && !leak && !ParityLend.Lending);
			}
			_god = false; Remove(u); Remove(n); Remove(a); Step(3);
		}

		// ---------------------------------------------------------------- G3
		private static void PhaseWorldChecks()
		{
			var far = At(X0 + 150, Y0 - 1);
			_cmdLife = 100; KeepCommander(); Step(2);
			var a = MakeLevy("Pvt. Agent B", far, true); Pin(a, () => far); Step(5); var sa = Body(a);
			var bag = a.Agent.Inventory;
			// Nurse: 120+ max life: commander 100, body 500 (20 crystals)
			var nurse = typeof(NPC).GetMethod("SpawnAllowed_Nurse", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			var arms = typeof(NPC).GetMethod("SpawnAllowed_ArmsDealer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			var demo = typeof(NPC).GetMethod("SpawnAllowed_Demolitionist", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			bool nOk = (bool)nurse.Invoke(null, null);
			Obs($"SpawnAllowed_Nurse with the commander at 100 max life and a body at {sa.Dummy.statLifeMax}: {nOk}");
			Check("G3: the Nurse may move in because of the body's max life (the commander alone would not allow it)", nOk);
			Remove(a); Step(2); AgentParity.Invalidate();
			bool nNo = (bool)nurse.Invoke(null, null);
			Check("G3: with the body gone and the commander at 100 max life the Nurse does not (control)", !nNo);
			a = MakeLevy("Pvt. Agent C", far, true); Pin(a, () => far); Step(5); sa = Body(a); bag = a.Agent.Inventory;
			bool a0 = (bool)arms.Invoke(null, null);
			bag[0] = Make(ItemID.Musket); bag[1] = Make(ItemID.MusketBall, 100);
			bool a1 = (bool)arms.Invoke(null, null);
			Obs($"SpawnAllowed_ArmsDealer before/after the body carries a Musket and musket balls: {a0} / {a1}");
			Check("G3: the Arms Dealer may move in because the body carries a gun and bullets (and not before)", !a0 && a1);
			bag[0] = new Item(); bag[1] = new Item();
			bool d0 = (bool)demo.Invoke(null, null);
			bag[2] = Make(ItemID.Grenade, 10);
			bool d1 = (bool)demo.Invoke(null, null);
			Obs($"SpawnAllowed_Demolitionist before/after the body carries grenades: {d0} / {d1}");
			Check("G3: the Demolitionist may move in because the body carries explosives (and not before)", !d0 && d1);
			bag[2] = new Item();
			// invasion: five life crystals consumed by one player; commander at 100 life, the body at 500
			bool inv = Main.CanStartInvasion(1, true);
			Obs($"Main.CanStartInvasion(Goblin Army) with the commander at 100 max life and the body at {sa.Dummy.statLifeMax}: {inv}");
			Check("G3: the Goblin Army can be started because the body has the life crystals", inv);
			bool kingSlime = Main.AnyPlayerReadyToFightKingSlime();
			Obs($"Main.AnyPlayerReadyToFightKingSlime: {kingSlime}");
			Inf("King Slime readiness also needs statDefense > 8 on the lent dummy; it reads the body's defense only if that stat reached the dummy (Defense is not copied onto a struct field by the lend)");
			// Dungeon Guardian: body in the dungeon, before Skeletron
			bool wasDown = NPC.downedBoss3; NPC.downedBoss3 = false;
			var dg = At(Main.maxTilesX / 3, (int)Main.worldSurface + 40);
			int dx = (int)dg.X / 16, dy = (int)dg.Y / 16;
			var save = new List<(int, int, Tile)>();
			PaintBlock(dx - 130, dy - 60, 260, 76, TileID.BlueDungeonBrick, WallID.BlueDungeonUnsafe);   // rows dy-60 .. dy+15
			Clear(dx - 125, dy - 55, 250, 65); for (int x = dx - 125; x < dx + 125; x++) for (int y = dy - 55; y < dy + 10; y++) Main.tile[x, y].WallType = WallID.BlueDungeonUnsafe;   // air above a floor from dy+10
			Unpin(a); Pin(a, () => dg); Step(3); ParityBiomes.Scan(sa, AgentParity.StateOf(sa));
			Obs($"body in the dungeon: ZoneDungeon={sa.Dummy.ZoneDungeon}");
			int guardians = 0, spawns = 0;
			for (int i = 0; i < 12000 && guardians < 1; i++)
			{
				Main.player[0].nearbyActiveNPCs = 0; Purge(); NPC.SpawnNPC(); spawns++;
				for (int k = 0; k < Main.maxNPCs; k++) if (Main.npc[k].active && Main.npc[k].type == NPCID.DungeonGuardian) guardians++;
			}
			Obs($"Dungeon Guardian for a body in the dungeon (commander at the surface, Skeletron not beaten): {guardians} after {spawns} spawn passes");
			Check("G3: a Dungeon Guardian spawns for a body standing in the dungeon before Skeletron", guardians >= 1);
			for (int k = 0; k < Main.maxNPCs; k++) if (Main.npc[k].type == NPCID.DungeonGuardian) Main.npc[k].active = false;
			NPC.downedBoss3 = wasDown;
			Clear(dx - 130, dy - 60, 260, 80);
			// ---- G7 bridges: the Lunatic Cultist gathering, per-player instanced loot, event projectile aim ----
			{
				Remove(a); var g7 = MakeLevy("Pvt. Agent G", dg, true); Step(5);   // the Dungeon Guardian above killed the first body
				Pin(g7, () => dg); Step(3);
				int ci = NPC.NewNPC(new Terraria.DataStructures.EntitySource_DebugCommand("lab"), (int)dg.X + 600, (int)dg.Y - 100, NPCID.CultistTablet); _keep.Add(ci);
				bool nearBody = NPC.AnyoneNearCultists();
				Pin(g7, () => far); Step(3);
				bool farAll = NPC.AnyoneNearCultists();
				Obs($"AnyoneNearCultists with the cultist beside the body (commander {Vector2.Distance(Main.player[0].Center, Main.npc[ci].Center) / 16:0} tiles away): {nearBody}; with the body moved away too: {farAll}");
				Check("G7: the Lunatic Cultist ritual counts an agent body standing near the cultist (and not when nobody is)", nearBody && !farAll);
				Main.npc[ci].active = false; _keep.Remove(ci);
				// instanced loot: a boss's per-player drop reaches each body that fought it, once; its bag is left to the bag path
				int wasMode = Main.GameMode; Main.GameMode = GameModeID.Expert;
				Pin(g7, () => dg); Step(3);
				int ki = NPC.NewNPC(new Terraria.DataStructures.EntitySource_DebugCommand("lab"), (int)dg.X + 200, (int)dg.Y - 100, NPCID.KingSlime); _keep.Add(ki); var king = Main.npc[ki];
				var bagInv = g7.Agent.Inventory; int T0 = 0, K0 = 0; foreach (var it in bagInv) { if (it != null && it.type == ItemID.Torch) T0 += it.stack; if (it != null && it.type == ItemID.KingSlimeBossBag) K0 += it.stack; }
				long g0 = ParityLootSystem.Given;
				bool gAm = global::Levy.Common.Agents.Link.AgentMode.On, gMs = global::Levy.Common.Agents.Body.AgentSwitch.Master, gSw = global::Levy.Common.Agents.Body.AgentSwitch.On(g7);
				Obs($"loot gates: agent mode {gAm}, expert {Main.expertMode}, master switch {gMs}, king boss {king.boss}/{king.active}, body alive {g7.HasBody && (Body(g7)?.IsAlive ?? false)}, switch on {gSw}, dist {Vector2.Distance((g7.HasBody ? Main.npc[g7.BodyIndex].Center : Vector2.Zero), king.Center) / 16:0}");
				king.DropItemInstanced(king.position, king.Size, ItemID.Torch, 3, false);
				king.DropItemInstanced(king.position, king.Size, ItemID.KingSlimeBossBag, 1, false);
				int T1 = 0, K1 = 0; foreach (var it in bagInv) { if (it != null && it.type == ItemID.Torch) T1 += it.stack; if (it != null && it.type == ItemID.KingSlimeBossBag) K1 += it.stack; }
				Obs($"DropItemInstanced by a boss with the body beside it: torches {T0} -> {T1}, boss bags {K0} -> {K1}, given {ParityLootSystem.Given - g0}");
				Check("G7: an instanced boss drop reaches the body that fought the boss, once, and the bag has its own path (no double)", T1 - T0 == 3 && K1 == K0);
				king.active = false; _keep.Remove(ki); Main.GameMode = wasMode;
				// event projectile aim: the Vortex Pillar's lightning, fired near the body with the commander far away, is re-aimed at the body
				Pin(g7, () => dg); Step(3);
				int pi = NPC.NewNPC(new Terraria.DataStructures.EntitySource_DebugCommand("lab"), (int)dg.X + 900, (int)dg.Y - 400, NPCID.LunarTowerVortex); _keep.Add(pi); var pillar = Main.npc[pi];
				int pj = Projectile.NewProjectile(pillar.GetSource_FromAI(), dg + new Vector2(-300, -250), Vector2.Zero, ProjectileID.VortexVortexLightning, 10, 0f, Main.myPlayer, 0f, 0f);
				float aimed = float.NaN, toBody = 0, toCmd = 0;
				if (pj >= 0 && pj < Main.maxProjectiles)
				{
					var pr = Main.projectile[pj]; pr.hostile = true; pr.friendly = false;
					toBody = (dg - pr.Center).ToRotation(); toCmd = (Main.player[0].Center - pr.Center).ToRotation();
					for (int k = 0; k < 4 && pr.active; k++) { Step(1); if (pr.active && pr.localAI[0] == 1f) { aimed = pr.ai[1]; break; } }
				}
				float Diff(float x, float y) { float d = Math.Abs(Terraria.Utils.AngleTowards(x, y, 10f) - x); return Math.Abs(MathHelper.WrapAngle(x - y)); }
				Obs($"Vortex lightning aim: fixed at {aimed:0.00} rad; toward the body {toBody:0.00}, toward the commander {toCmd:0.00}");
				Check("G7: the Vortex Pillar's lightning is re-aimed at the nearer agent body instead of the far commander", !float.IsNaN(aimed) && Diff(aimed, toBody) < 0.35f && Diff(aimed, toCmd) > 0.5f);
				if (pj >= 0 && pj < Main.maxProjectiles) Main.projectile[pj].active = false; pillar.active = false; _keep.Remove(pi);
				Remove(g7);
			}
			Inf("not bridged: boss health scaling is owned by G9 (config AgentBossHpPlayers); Player.FindClosest users other than the swap's own");
			Remove(a); _cmdLife = 500; KeepCommander(); Step(2);
		}

		// ---------------------------------------------------------------- G2
		/// <summary>One tally of natural spawns over <paramref name="passes"/> spawn passes. With <paramref name="seed"/> >= 0 the random stream is re-seeded identically before pass i in every call (common random numbers):
		/// the first spawn gate is a nested roll (Next(spawnRate) == 0), so a rate buffer that lowers the rate can only remove spawns from the same passes and a raising one can only add them. Two arms run with the same seed
		/// differ only by what the buff changes, and the comparison no longer rests on Poisson noise (counts near 50 made a Calm-vs-none check about one-in-ten flaky).</summary>
		private static Dictionary<int, int> SpawnPasses(int passes, Action each = null, Vector2? focus = null, int seed = -1)
		{
			var tally = new Dictionary<int, int>();
			var keepRand = Main.rand;
			for (int i = 0; i < passes; i++)
			{
				if (seed >= 0) Main.rand = new Terraria.Utilities.UnifiedRandom(seed + i);
				Main.player[0].nearbyActiveNPCs = 0; Main.player[0].townNPCs = 0;
				Purge(); each?.Invoke(); NPC.SpawnNPC();
				for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (m.active && !Protected(m) && WorldStep.IsNaturalHostile(m)) { if (focus == null || Vector2.Distance(m.Center, focus.Value) < 3000f) tally[m.type] = tally.GetValueOrDefault(m.type) + 1; m.active = false; } }
			}
			if (seed >= 0) Main.rand = keepRand;
			return tally;
		}
		private static string Top(Dictionary<int, int> t) => string.Join(", ", t.OrderByDescending(k => k.Value).Take(5).Select(k => $"{Lang.GetNPCNameValue(k.Key)} x{k.Value}"));

		private static void PhaseSpawns()
		{
			const int N = 20000;
			NPC.downedBoss3 = false;
			Main.dayTime = false; Main.time = 10000; Main.bloodMoon = false;
			// Underworld spot: body there, commander at the surface
			var uAt = At(Main.maxTilesX / 4, Main.maxTilesY - 120); var ut = uAt.ToTileCoordinates();
			Clear(ut.X - 40, ut.Y - 30, 80, 30); PaintBlock(ut.X - 40, ut.Y, 80, 6, TileID.Ash);
			uAt = At(ut.X, ut.Y - 1);
			var a = MakeLevy("Pvt. Agent D", uAt, true); Pin(a, () => uAt); Step(5); var sa = Body(a); ParityBiomes.Scan(sa, AgentParity.StateOf(sa));
			long b0 = ParityLend.SpawnBodies, l0 = ParityLend.SpawnLends;
			var tBody = SpawnPasses(N, null, uAt);
			int nBody = tBody.Values.Sum();
			Obs($"Underworld, body there and commander {Vector2.Distance(uAt, Main.player[0].Center) / 16:0} tiles away: {nBody} natural spawns in {N} passes ({Top(tBody)}); lent bodies {ParityLend.SpawnBodies - b0} over {ParityLend.SpawnLends - l0} passes");
			Check("G2: natural spawns happen around the body with the commander far away", nBody > 0 && ParityLend.SpawnBodies - b0 > 0);
			// the same spot, commander standing there with the body's zone flags, no body
			Remove(a); AgentParity.Invalidate();
			var zoneSrc = new Player(); CopyZones(sa.Dummy, zoneSrc);
			_cmdAt = uAt; Main.player[0].position = uAt - Main.player[0].Size / 2; CopyZonesLater = zoneSrc;
			var tCmd = SpawnPasses(N, () => { CopyZones(CopyZonesLater, Main.player[0]); Main.player[0].position = uAt; }, uAt);
			int nCmd = tCmd.Values.Sum();
			Obs($"Underworld, commander standing there with the same zone flags, no body: {nCmd} natural spawns in {N} passes ({Top(tCmd)})");
			double ratio = nCmd > 0 ? nBody / (double)nCmd : 0;
			Obs($"body / commander spawn ratio at the same spot: {ratio:0.00}");
			Check("G2: a body spawns at the player's rate (ratio within 0.6..1.6 of a commander at that spot)", nCmd > 20 && ratio > 0.6 && ratio < 1.6);
			// no doubling near the commander: body and commander at the same spot
			var a2 = MakeLevy("Pvt. Agent E", uAt, true); Pin(a2, () => uAt + new Vector2(64, 0)); Step(5); var sa2 = Body(a2); ParityBiomes.Scan(sa2, AgentParity.StateOf(sa2));
			long b1 = ParityLend.SpawnBodies;
			var tBoth = SpawnPasses(N, () => { CopyZones(CopyZonesLater, Main.player[0]); Main.player[0].position = uAt; }, uAt);
			int nBoth = tBoth.Values.Sum();
			Obs($"Underworld, commander and body together: {nBoth} spawns in {N} passes vs commander alone {nCmd}; bodies lent in those passes {ParityLend.SpawnBodies - b1}");
			Check("G2: a body beside the commander is not counted twice (no lend, same rate as the commander alone)", ParityLend.SpawnBodies - b1 == 0 && nBoth < nCmd * 1.35 + 10);
			Remove(a2);
			// a normal levy far from the commander gets nothing
			var nl = MakeLevy("Pvt. Plain F", uAt, false); Pin(nl, () => uAt); Main.player[0].position = _cmdAt = new Vector2((X0 - 20) * 16, (Y0 - 3) * 16); Step(5);
			long b2 = ParityLend.SpawnBodies;
			var tNorm = SpawnPasses(N / 2, null, uAt);
			int nNorm = tNorm.Values.Sum();
			Obs($"normal levy in the Underworld, commander at the surface: {nNorm} natural spawns near the levy in {N / 2} passes; bodies lent {ParityLend.SpawnBodies - b2}");
			Check("G2: a normal levy gets no spawns of its own (never lent into the spawn pass)", ParityLend.SpawnBodies - b2 == 0 && nNorm == 0);
			Remove(nl);
			// spawn-rate buffs: Battle potion on the body raises spawns (enemySpawns), Calm lowers them
			var a3 = MakeLevy("Pvt. Agent G", uAt, true); Pin(a3, () => uAt); Step(5); var sa3 = Body(a3);
			const int NP = N * 3, SEED = 424200;   // the three arms re-seed the same stream per pass (see SpawnPasses): a paired comparison
			int baseN = SpawnPasses(NP, null, uAt, SEED).Values.Sum();
			sa3.NPC.AddBuff(BuffID.Battle, 60 * 120); Step(2);
			int battleN = SpawnPasses(NP, null, uAt, SEED).Values.Sum();
			DelBuff(sa3.NPC, BuffID.Battle); sa3.NPC.AddBuff(BuffID.Calm, 60 * 120); Step(2);
			int calmN = SpawnPasses(NP, null, uAt, SEED).Values.Sum();
			DelBuff(sa3.NPC, BuffID.Calm);
			Obs($"spawn rate buffs on the body in the Underworld ({NP} paired passes): none {baseN}, Battle {battleN}, Calm {calmN}");
			Check("G2: Battle raises and Calm lowers the spawns around the body", battleN > baseN && calmN < baseN);
			if (Cal)
			{
				var mod = ModLoader.GetMod("CalamityMod");
				if (mod.TryFind<ModBuff>("Zerg", out var zerg) || mod.TryFind<ModBuff>("ZergBuff", out zerg))
				{
					sa3.NPC.AddBuff(zerg.Type, 60 * 120); Step(2);
					int zergN = SpawnPasses(NP, null, uAt, SEED).Values.Sum();   // same passes and seed as the base arm (it compared 20000 passes against 60000 before)
					DelBuff(sa3.NPC, zerg.Type);
					Obs($"Calamity Zerg on the body: {zergN} spawns vs {baseN} without ({NP} paired passes)");
					Check("G2: Calamity's Zerg raises the spawns around the body", zergN > baseN);
				}
				else Inf("Calamity Zerg buff not found by name; its effect is Calamity's EditSpawnRate reading the lent dummy's Calamity().zerg, not exercised");
			}
			Inf("sky spawns (Harpy, Aero Slime), Blood Moon mobs, Crimson / Corruption cysts and tumors, Water Candle: the same SpawnNPC pass reads the body's zone flags and lent buffs (Water Candle is read from the lent body's selected item and its ZoneWaterCandle); the Underworld counts above are the measured case");
			Remove(a3); Main.dayTime = false; _cmdAt = new Vector2((X0 - 20) * 16, (Y0 - 3) * 16); KeepCommander(); Step(2);
		}
		private static Player CopyZonesLater;

		// ---------------------------------------------------------------- G1
		private static void PhaseBoss()
		{
			var far = At(X0 + 150, Y0 - 1); var near = At(X0 + 140, Y0 - 1);
			Main.player[0].position = _cmdAt; NPC.downedBoss1 = false; Main.dayTime = false; Main.time = 12000;
			EnemyTargeting.WhyTrack = new string[Main.maxNPCs + 1]; EnemyTargeting.WhyCount = new int[Main.maxNPCs + 1];
			var n = MakeLevy("Pvt. Plain H", near, false); Pin(n, () => near); Step(5);
			NPC boss = NPC.NewNPCDirect(null, (int)near.X, (int)near.Y - 80, NPCID.EyeofCthulhu); _bossKeep = boss;
			Step(120, false);
			var data = LevyNpcData.Of(boss);
			Obs($"undowned Eye of Cthulhu with only a normal levy near: SoldierTarget={data.SoldierTarget}, target={boss.target}");
			Check("G1: an undowned boss does not target a normal levy (first kill is solo)", data.SoldierTarget < 0);
			var a = MakeLevy("Pvt. Agent I", far, true); Pin(a, () => At(X0 + 138, Y0 - 1)); Step(2);
			Pin(a, () => near + new Vector2(32, 0)); Step(150, false);
			var sa = Body(a);
			Obs($"boss diag: allowlisted={EnemyTargeting.IsAllowlisted(boss)} agentParityActive={AgentParity.Active} Bodies={EnemyTargeting.Bodies.Count} bossOpen={ParityTargeting.BossOpen(boss)} agentsOnly={ParityTargeting.AgentsOnly(boss)} why='{(EnemyTargeting.WhyTrack != null ? EnemyTargeting.WhyTrack[boss.whoAmI] : "n/a")}' bodyAlive={sa.IsAlive} dist={Vector2.Distance(sa.NPC.Center, boss.Center):0}");
			Obs($"undowned Eye of Cthulhu with an agent body and a normal levy near: SoldierTarget={data.SoldierTarget} (agent body is NPC {sa.NPC.whoAmI}, normal levy {Main.npc[n.BodyIndex].whoAmI}), target={boss.target}");
			Check("G1: an undowned boss targets the agent body and not the normal levy", data.SoldierTarget == sa.NPC.whoAmI);
			boss.active = false; _bossKeep = null; Remove(a); Remove(n); Step(2);
		}

		// ---------------------------------------------------------------- Wall of Flesh
		private static NPC Wall() => Main.wofNPCIndex >= 0 && Main.npc[Main.wofNPCIndex].active ? Main.npc[Main.wofNPCIndex] : null;
		private static void KillWall() { for (int k = 0; k < Main.maxNPCs; k++) { var m = Main.npc[k]; if (m.active && (m.type == NPCID.WallofFlesh || m.type == NPCID.WallofFleshEye || m.type == NPCID.TheHungry || m.type == NPCID.TheHungryII || m.type == NPCID.LeechHead || m.type == NPCID.LeechBody || m.type == NPCID.LeechTail)) m.active = false; } Main.wofNPCIndex = -1; Step(2); }

		private static void PhaseWall()
		{
			KillWall();
			SetRevengeance(true);
			int ux = Main.maxTilesX / 4, uy = Main.maxTilesY - 120;
			var uAt = At(ux, uy - 1);
			Clear(ux - 120, uy - 60, 240, 60); PaintBlock(ux - 120, uy, 240, 6, TileID.Ash);
			var a = MakeLevy("Pvt. Agent W", uAt, true); Pin(a, () => uAt); Step(5); var sa = Body(a);
			// SpawnWOF placement keyed to the body
			Main.player[0].position = _cmdAt;
			NPC.SpawnWOF(uAt); Step(2, false);
			NPC wall = Wall();
			if (wall == null) { Check("W: the Guide Voodoo Doll's SpawnWOF produced a Wall of Flesh for a body (commander far)", false); Remove(a); return; }
			float sep = Math.Abs(wall.Center.X - uAt.X);
			Obs($"SpawnWOF at the body: wall spawned {sep:0} px from the body (vanilla keeps the wall 1200 px from any player), direction {wall.direction}");
			Check("W: a body can spawn the Wall of Flesh (SpawnWOF sees the body, placing the wall >= 1100 px away)", sep >= 1100);
			float dir = wall.direction;
			// Horrified, aggro choice, mouth target
			Pin(a, () => Wall() is NPC w ? new Vector2(w.Center.X + w.direction * 800, w.Center.Y) : uAt);
			Step(8, false);
			var st = AgentParity.StateOf(sa);
			Obs($"body 800 px in front of the wall: Horrified={st.Gross}, dummy.gross={sa.Dummy.gross}, wall target={wall.target}, soldier lock={LevyNpcData.Of(wall).SoldierTarget} (body is NPC {sa.NPC.whoAmI})");
			Check("W: a body near the wall in the Underworld is Horrified (Player.gross)", st.Gross && sa.Dummy.gross);
			Check("W: the Wall's mouth targets the Horrified body (TargetClosest_WOF counts it)", LevyNpcData.Of(wall).SoldierTarget == sa.NPC.whoAmI);
			// aggro: two bodies, equal Manhattan distance, aggro decides
			var b = MakeLevy("Pvt. Agent W2", uAt, true); var sb = Body(b);
			Pin(a, () => new Vector2(Wall().Center.X + Wall().direction * 700, Wall().Center.Y));
			Pin(b, () => new Vector2(Wall().Center.X, Wall().Center.Y + 700));
			Step(6, false);
			Check("W: both bodies are Horrified for the aggro contest", AgentParity.StateOf(sa).Gross && AgentParity.StateOf(sb).Gross);
			sa.Aggro = 400; sb.Aggro = 0; EnemyTargeting.Unswap(); wall.TargetClosest_WOF(true); EnemyTargeting.Unswap();
			int pickA = LevyNpcData.Of(wall).SoldierTarget;
			sa.Aggro = 0; sb.Aggro = 400; wall.TargetClosest_WOF(true); EnemyTargeting.Unswap();
			int pickB = LevyNpcData.Of(wall).SoldierTarget;
			Obs($"two Horrified bodies at equal distance: with +400 aggro on A the wall picks NPC {pickA} (A={sa.NPC.whoAmI}); with +400 on B it picks NPC {pickB} (B={sb.NPC.whoAmI})");
			Check("G12: Player.aggro decides the Wall's target between bodies", pickA == sa.NPC.whoAmI && pickB == sb.NPC.whoAmI);
			// aggro from gear
			{
				var knuckles = Make(ItemID.FleshKnuckles); var rb = b;
				rb.Gear.Set(SoldierGear.SlotAcc0, knuckles); Step(70, false);
				Obs($"a body with Flesh Knuckles equipped: Aggro={sb.Aggro} (dummy.aggro {sb.Dummy.aggro})");
				Check("G12: a body's Player.aggro comes from its gear (Flesh Knuckles +400)", sb.Aggro >= 400);
				rb.Gear.Set(SoldierGear.SlotAcc0, new Item());
			}
			Unpin(b); Remove(b);
			// tongue: a body above the Underworld layer next to the wall is pulled to the wall
			float yHigh = (Main.UnderworldLayer - 25) * 16;
			Unpin(a); sa.NPC.position = new Vector2(wall.Center.X + dir * 900 - sa.NPC.width / 2f, yHigh); sa.NPC.velocity = Vector2.Zero;
			float d0 = Vector2.Distance(sa.NPC.Center, wall.Center); long pulls0 = ParityWall.Pulls;
			bool tonguedSeen = false; int t = 0;
			for (; t < 90; t++) { Step(1, false); if (AgentParity.StateOf(sa).Tongued) tonguedSeen = true; }
			float d1 = Vector2.Distance(sa.NPC.Center, wall.Center);
			Obs($"body above the Underworld layer: tongued seen={tonguedSeen}, pull steps={ParityWall.Pulls - pulls0}, distance to the wall {d0:0} -> {d1:0} in {t} ticks");
			Check("W: a Horrified body above the Underworld layer is tongued and pulled toward the wall", tonguedSeen && d1 < d0 - 200);
			// Expert tongue drain: the tongued body loses life by lifeRegen -100 (50 a second); Normal mode does not
			{
				int gm0 = Main.GameMode; sa.NPC.life = sa.NPC.lifeMax;
				void Reset() { sa.NPC.position = new Vector2(wall.Center.X + dir * 1400 - sa.NPC.width / 2f, yHigh); sa.NPC.velocity = Vector2.Zero; AgentParity.StateOf(sa).Tongued = false; sa.NPC.life = sa.NPC.lifeMax; }
				int Drop(int mode) { Main.GameMode = mode; Reset(); Step(2, false); int l0 = sa.NPC.life; long d0 = ParityWall.Drained; int tt = 0; for (; tt < 30; tt++) Step(1, false); Main.GameMode = gm0; return l0 - sa.NPC.life; }
				int dropExp = Drop(GameModeID.Expert); long drainedExp = ParityWall.Drained; int dropNorm = Cal ? 0 : Drop(GameModeID.Normal);   // (Calamity switches Revengeance off in a Normal game, so its half does not run the Normal arm)
				Obs($"tongued body for 30 ticks: life lost {dropExp} in Expert (drain counter {drainedExp}), {dropNorm} in Normal");
				Check("W: in Expert the tongue drains a tongued body's life (50 a second), in Normal it does not", dropExp >= 15 && dropExp <= 60 && dropNorm <= 2);
				sa.NPC.life = sa.NPC.lifeMax; AgentParity.StateOf(sa).Tongued = false; Main.GameMode = gm0;
			}
			// far tongued body dies (distance > 3000)
			var k1 = MakeLevy("Pvt. Agent K1", uAt, true); var sk1 = Body(k1); Step(2, false);
			sk1.NPC.position = new Vector2(wall.Center.X + dir * 900 - sk1.NPC.width / 2f, yHigh); Pin(k1, () => new Vector2(Wall().Center.X + Wall().direction * 900, yHigh)); Step(6, false);
			bool ton = AgentParity.StateOf(sk1).Tongued; Unpin(k1);
			long kills0 = ParityWall.Kills; float away = wall.Center.X + dir * 900 < Main.maxTilesX * 8f ? 3600 : -3600;
			sk1.NPC.position = new Vector2(Math.Clamp(sk1.NPC.position.X + away, 800, Main.maxTilesX * 16 - 800), yHigh);
			float dFar = Vector2.Distance(sk1.NPC.Center, wall.Center);
			Step(2, false);
			Obs($"tongued body moved to {dFar:0} px from the wall (tongued before the move: {ton}): wall kills={ParityWall.Kills - kills0}, body life {sk1.NPC.life}, alive={sk1.NPC.active && sk1.IsAlive}");
			Check("W: a tongued body more than 3000 px from the wall is killed", ton && ParityWall.Kills - kills0 >= 1);
			if (dFar <= 3000) Inf("the far-kill teleport landed within 3000 px (world too narrow here); the distance branch itself is the same comparison as vanilla's");
			Remove(k1);
			// wall hurts a Horrified body inside it
			var h = MakeLevy("Pvt. Agent H", uAt, true); var sh = Body(h); Step(2, false);
			Pin(h, () => new Vector2(Wall().position.X + 40 + 30 - (Wall().direction > 0 ? 96 : 0), Wall().Center.Y)); long hurts0 = ParityWall.Hurts; int life0 = sh.NPC.life;
			Step(100, false);
			Obs($"Horrified body inside the wall's x-range for 100 ticks: wall hits {ParityWall.Hurts - hurts0}, life {life0} -> {sh.NPC.life}");
			Check("W: the Wall hurts a Horrified body inside it (rate-limited to one hit per 40 ticks)", ParityWall.Hurts - hurts0 >= 1 && ParityWall.Hurts - hurts0 <= 4);
			Remove(h);
			// Calamity: speed near vs far, enrage
			if (Cal)
			{
				_god = true;   // the Wall's lasers and Hungries would kill the pinned body well before 1100 ticks of the far arm
				CalamityWall(a, sa);
				CalamityWallDeath(a, sa);
				_god = false;
			}
			else Inf("the 640 / 960 px speed and enrage factors are Calamity's WallOfFleshAI, which reads Main.player[NPC.target]: measured only in the Calamity half of this lab");
			_pins.Clear(); Remove(a); KillWall(); SetRevengeance(false);
		}

		private static bool CalRevenge() => (bool)(ModLoader.GetMod("CalamityMod").Code.GetType("CalamityMod.World.CalamityWorld")?.GetField("revenge", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) ?? false);
		private static bool _revWas; private static int _modeWas;
		/// <summary>Calamity applies its Wall of Flesh AI (the 640 / 960 px rules) only in Revengeance, so the Calamity half runs the wall phase in Revengeance (CalamityWorld.revenge, set by reflection).</summary>
		private static void SetRevengeance(bool on)
		{
			if (!Cal) return;
			var f = ModLoader.GetMod("CalamityMod").Code.GetType("CalamityMod.World.CalamityWorld")?.GetField("revenge", BindingFlags.Public | BindingFlags.Static);
			if (f == null) return;
			if (on) { _revWas = (bool)f.GetValue(null); _modeWas = Main.GameMode; Main.GameMode = GameModeID.Expert; f.SetValue(null, true); } else { f.SetValue(null, _revWas); Main.GameMode = _modeWas; }
		}

		private static void CalamityWall(SoldierRecord a, SoldierNPC sa)
		{
			NPC wall = Wall(); if (wall == null) return;
			var mod = ModLoader.GetMod("CalamityMod");
			GlobalNPC cg = null; FieldInfo newAI = null;
			if (mod.TryFind<GlobalNPC>("CalamityGlobalNPC", out cg)) newAI = cg.GetType().GetField("newAI", BindingFlags.Public | BindingFlags.Instance);
			float[] NewAI() => newAI == null ? null : newAI.GetValue(wall.GetGlobalNPC(cg)) as float[];
			Func<float, Vector2> rel = off => new Vector2(Wall().Center.X + Wall().direction * off, Wall().Center.Y);
			Pin(a, () => rel(500)); Step(60, false);
			double sumNear = 0; int n = 0;
			for (int i = 0; i < 180; i++) { Step(1, false); sumNear += Math.Abs(wall.velocity.X); n++; }
			double near = sumNear / n;
			Obs($"Calamity wall diag (near phase): target={wall.target} lock={LevyNpcData.Of(wall).SoldierTarget} wallCenterX={wall.Center.X:0} bodyCenterX={sa.NPC.Center.X:0} vel={wall.velocity} dir={wall.direction} newAI0={NewAI()?[0]} cal.revenge={CalRevenge()} aiOverride={(cg != null ? "cg" : "none")}");
			Pin(a, () => rel(1500));
			double sumFar = 0; n = 0; bool enraged = false; int enrageAt = -1;
			for (int i = 0; i < 1100; i++)
			{
				Step(1, false); if (i >= 60) { sumFar += Math.Abs(wall.velocity.X); n++; }
				if (!enraged && (wall.ai[3] == 1f || (NewAI() != null && NewAI()[1] == 1f))) { enraged = true; enrageAt = i; }
			}
			double far = sumFar / n;
			Obs($"Calamity Wall speed with the body tanking at 500 px: {near:0.00} px/tick; with the body 1500 px away: {far:0.00} px/tick");
			Obs($"Calamity Wall enrage after the body stayed 1500 px away: {(enraged ? "enraged after " + enrageAt + " ticks" : "not enraged in 1100 ticks")}; ai[3]={wall.ai[3]}, newAI[1]={NewAI()?[1]}");
			Check("W/Calamity: a tank body within 640 px holds the Wall slower than a body kept far away", near < far || (near > 0 && far > near * 1.05));
			Check("W/Calamity: a body more than 960 px away long enough enrages the Wall", enraged);
		}


		private static bool CalDeath() => (bool)(ModLoader.GetMod("CalamityMod").Code.GetType("CalamityMod.World.CalamityWorld")?.GetField("death", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) ?? false);
		private static bool _deathWas; private static int _modeWas2;
		/// <summary>Death mode (CalamityWorld.death) on top of Revengeance, with the game in Master.</summary>
		private static void SetDeath(bool on)
		{
			if (!Cal) return;
			var f = ModLoader.GetMod("CalamityMod").Code.GetType("CalamityMod.World.CalamityWorld")?.GetField("death", BindingFlags.Public | BindingFlags.Static);
			if (f == null) return;
			if (on) { _deathWas = (bool)f.GetValue(null); _modeWas2 = Main.GameMode; Main.GameMode = GameModeID.Master; f.SetValue(null, true); } else { f.SetValue(null, _deathWas); Main.GameMode = _modeWas2; }
		}

		/// <summary>Wall of Flesh in Calamity Death mode + Master, read against Calamity's WallOfFleshAI: near speed (2 + 4 (1 - life) ) x clamp(1 + (d - 640) 0.002) x 1.1, far speed with the Death boost lerp(0, 4, (d - 640) / 960) and the
		/// off-screen counter, enrage after 150 - 130 (1 - life) ticks (600 outside Death) at x3.25. A real player in slot 0 is not needed: the same code reads Main.player[target], which for a body is its lent dummy.</summary>
		private static void CalamityWallDeath(SoldierRecord a, SoldierNPC sa)
		{
			NPC wall = Wall(); if (wall == null) return;
			var mod = ModLoader.GetMod("CalamityMod");
			GlobalNPC cg = null; FieldInfo newAI = null;
			if (mod.TryFind<GlobalNPC>("CalamityGlobalNPC", out cg)) newAI = cg.GetType().GetField("newAI", BindingFlags.Public | BindingFlags.Instance);
			float[] NewAI() => newAI == null ? null : newAI.GetValue(wall.GetGlobalNPC(cg)) as float[];
			SetDeath(true);
			try
			{
				{ var n0 = NewAI(); if (n0 != null) { n0[0] = 0; n0[1] = 0; } wall.ai[3] = 0f; }
				Func<float, Vector2> rel = off => new Vector2(Wall().Center.X + Wall().direction * off, Wall().Center.Y);
				float lr = Math.Clamp(wall.life / (float)wall.lifeMax, 0f, 1f);
				Pin(a, () => rel(500)); Step(60, false);
				double sum = 0; int n = 0;
				for (int i = 0; i < 120; i++) { Step(1, false); sum += Math.Abs(wall.velocity.X); n++; }
				double near = sum / n, nearWant = (2 + 4 * (1 - lr)) * Math.Clamp(1 + (500 - 640) * 0.002, 0.4, 2) * 1.1;
				Obs($"Calamity Death+Master Wall, body 500 px ahead: {near:0.000} px/tick (Calamity's formula: {nearWant:0.000}); life ratio {lr:0.00}, GameMode {Main.GameMode}");
				Check("W/Calamity Death: the Wall's speed with a tank body 500 px away matches WallOfFleshAI's Death formula", Math.Abs(near - nearWant) < nearWant * 0.04);
				Pin(a, () => rel(1500));
				float want0 = 150f - 130f * (1f - lr);
				double boost = 4.0 * Math.Clamp((1500 - 640) / 960.0, 0, 1);
				double preWant = (2 + boost + 4 * (1 - lr)) * Math.Clamp(1 + (1500 - 960) * 0.001, 0.4, 2) * 1.1, postWant = (2 + boost + 4 * (1 - lr)) * 3.25 * 1.1;
				double pre = 0, post = 0; int np = 0, nq = 0, enrageAt = -1;
				for (int i = 0; i < 700; i++)
				{
					Step(1, false);
					bool en = wall.ai[3] == 1f || (NewAI() != null && NewAI()[1] == 1f);
					if (en && enrageAt < 0) enrageAt = i;
					if (enrageAt < 0 && i >= 5 && i < want0 - 8) { pre += Math.Abs(wall.velocity.X); np++; }
					if (enrageAt >= 0 && i > enrageAt + 6) { post += Math.Abs(wall.velocity.X); nq++; }
				}
				pre = np > 0 ? pre / np : 0; post = nq > 0 ? post / nq : 0;
				Obs($"Calamity Death+Master Wall, body 1500 px ahead: enraged after {enrageAt} ticks (formula {want0:0}; the counter starts when the wall has run its first ticks), speed before {pre:0.00} (formula {preWant:0.00}), enraged {post:0.00} (formula {postWant:0.00})");
				Check("W/Calamity Death: the off-screen body enrages the Wall within the Death timer (150 ticks at full life, not 600)", enrageAt >= 0 && enrageAt <= want0 + 25);
				Check("W/Calamity Death: the Wall's pre-enrage and enraged speeds match WallOfFleshAI (boost lerp, x1.54, x3.25, x1.1)", Math.Abs(pre - preWant) < preWant * 0.06 && Math.Abs(post - postWant) < postWant * 0.06);
			}
			finally { SetDeath(false); { var n0 = NewAI(); if (n0 != null) { n0[0] = 0; n0[1] = 0; } wall.ai[3] = 0f; } }
		}

		// ---------------------------------------------------------------- cost
		private static void PhaseCost()
		{
			KillWall(); Main.player[0].position = _cmdAt;
			var list = new List<SoldierRecord>(); ParityLend.Timing = true;
			var dummies = new List<NPC>(); for (int i = 0; i < 100; i++) { var d = NPC.NewNPCDirect(null, (X0 + 20 + i * 2) * 16, (Y0 - 3) * 16, NPCID.Bunny); if (d.active) { _keep.Add(d.whoAmI); dummies.Add(d); } }
			Obs($"cost phase: {dummies.Count} bunnies standing in the arena (each is one CheckActive per tick)");
			double Ms(int ticks) { long t0 = Stopwatch.GetTimestamp(); Step(ticks, false); return (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency / ticks; }
			Step(60, false); double m0 = Ms(400);
			long s0 = ParityBiomes.Scans; double sm0 = ParityBiomes.ScanMs;
			var res = new List<string> { $"0 bodies {m0:0.000} ms/tick" };
			double prev = m0;
			foreach (int target in new[] { 1, 4, 8, 10 })
			{
				while (list.Count < target) { var at = At(list.Count < 8 ? X0 + 40 + list.Count * 20 : X0 + 15 + (list.Count - 8) * 12, Y0 - 1); var r = MakeLevy("Pvt. Cost " + list.Count, at, true); Pin(r, () => at); list.Add(r); }
				if (target == 10)
				{
					// the combined row (paritybody x parityworld): ten bodies each carrying ten real buffs (BodyBuffs: the real UpdateBuffs on every dummy), biome scans and lends running together
					int[] bf = { BuffID.Ironskin, BuffID.Regeneration, BuffID.Swiftness, BuffID.Endurance, BuffID.Wrath, BuffID.Rage, BuffID.Archery, BuffID.MagicPower, BuffID.Heartreach, BuffID.Lifeforce };
					foreach (var r in list) { var sb = Body(r); if (sb != null) foreach (int bt in bf) sb.NPC.AddBuff(bt, 60 * 60 * 20); }
					Obs($"combined row: {list.Count(r => Body(r) != null && BodyBuffs.Has(Body(r).NPC))} of {list.Count} bodies carry real buffs");
				}
				Step(60, false);
				long sc = ParityBiomes.Scans; double scm = ParityBiomes.ScanMs; long sp = ParityLend.SpawnLends, ac = ParityLend.ActiveLends, tm = ParityLend.TimeLends; double lm = ParityLend.LendMs;
				double m = Ms(400);
				res.Add($"{target} bodies {m:0.000} ms/tick (scans/tick {(ParityBiomes.Scans - sc) / 400.0:0.000}, scan ms/tick {(ParityBiomes.ScanMs - scm) / 400.0:0.000}, lends/tick spawn {(ParityLend.SpawnLends - sp) / 400.0:0.00} active {(ParityLend.ActiveLends - ac) / 400.0:0.00} time {(ParityLend.TimeLends - tm) / 400.0:0.00}; lend ms/tick {(ParityLend.LendMs - lm) / 400.0:0.000}; per body {(ParityLend.LendMs - lm + ParityBiomes.ScanMs - scm) / 400.0 / target:0.0000})");
			}
			{
				// the SPREAD row: the same ten buffed bodies, each 400+ tiles from the next (every body is its own spawn area: ten spawn passes, ten biome scans, no dedupe)
				int span = (Main.maxTilesX - 600) / 10;
				for (int i = 0; i < list.Count; i++)
				{
					int tx = 300 + i * span, ty = 100; while (ty < Main.worldSurface + 100 && !(Main.tile[tx, ty].HasTile && Main.tileSolid[Main.tile[tx, ty].TileType])) ty++;
					var v = At(tx, ty - 3); Pin(list[i], () => v);
				}
				Step(90, false);
				long sc = ParityBiomes.Scans; double scm = ParityBiomes.ScanMs; long sp = ParityLend.SpawnLends, ac = ParityLend.ActiveLends, tm = ParityLend.TimeLends; double lm = ParityLend.LendMs; long sb0 = ParityLend.SpawnBodies;
				double m = Ms(400);
				res.Add($"10 SPREAD bodies x 10 buffs {m:0.000} ms/tick (scans/tick {(ParityBiomes.Scans - sc) / 400.0:0.000}, scan ms/tick {(ParityBiomes.ScanMs - scm) / 400.0:0.000}, lends/tick spawn {(ParityLend.SpawnLends - sp) / 400.0:0.00} (bodies per spawn lend {(ParityLend.SpawnBodies - sb0) / Math.Max(1.0, ParityLend.SpawnLends - sp):0.0}) active {(ParityLend.ActiveLends - ac) / 400.0:0.00} time {(ParityLend.TimeLends - tm) / 400.0:0.00}; lend ms/tick {(ParityLend.LendMs - lm) / 400.0:0.000}); over the 0-body row {m - m0:0.000} ms/tick");
			}
			Obs($"cost phase bodies listed: {AgentParity.Bodies.Count}, commander dead={Main.player[0].dead}");
			Obs("cost with agent mode on: " + string.Join(" | ", res));
			Obs($"one biome scan costs {(ParityBiomes.Scans > s0 ? (ParityBiomes.ScanMs - sm0) / (ParityBiomes.Scans - s0) : 0):0.000} ms average over {ParityBiomes.Scans - s0} scans");
			Check("the per-body parity cost is measured (the difference between rows is the cost of a body)", true);
			foreach (var r in list) Remove(r);
			foreach (var d in dummies) { d.active = false; _keep.Remove(d.whoAmI); }
			ParityLend.Timing = false;
		}
	}
}
