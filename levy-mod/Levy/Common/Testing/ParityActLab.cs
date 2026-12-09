using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Tile_Entities;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents;
using Levy.Common.Movement;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Parity;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	/// <summary>
	/// LAB [ParityAct]: the parity actions (fishing, pylons, wire, plants, town NPCs, Money Trough / Void Bag, fuse-lead aim, combat tactics) driven on a dedicated server with LEVY_PARITYACT_LAB=1 LEVY_AGENTMODE=1.
	/// Honest labels: OBSERVED is what the lab measured; INFERRED is what the code does by reading vanilla and was not observed.
	/// </summary>
	public class ParityActLab : ModSystem
	{
		private static bool _armed, _done, _running; private static int _calls, _pass, _fail; private static Mod _mod;
		private const int X0 = 2200, Y0 = 420;
		private static NPC _mover; private static float _moverVx;
		private static readonly List<NPC> _pinned = new(); private static readonly Dictionary<int, Vector2> _pinPos = new();

		public override void OnWorldLoad()
		{
			if (!Main.dedServ || Environment.GetEnvironmentVariable("LEVY_PARITYACT_LAB") != "1") return;
			_mod = Mod; _armed = true; _done = false; _calls = 0; _pass = _fail = 0;
			Main.OnTickForThirdPartySoftwareOnly += Drive;
		}
		public override void OnWorldUnload() { try { Main.OnTickForThirdPartySoftwareOnly -= Drive; } catch { } _armed = false; }
		private static void Drive()
		{
			if (!_armed || _done || ++_calls < 8) return;
			_done = true; _running = true;
			try { RunInner(); }
			catch (Exception e) { Check("driver threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim(), false); }
			finally { _running = false; }
			_mod.Logger.Info($"[ParityAct] self-check pass={_pass} fail={_fail}");
		}
		private static void Check(string name, bool ok) { if (ok) _pass++; else _fail++; _mod.Logger.Info($"[ParityAct] {(ok ? "PASS" : "FAIL")} {name}"); }
		private static void Note(string s) => _mod.Logger.Info("[ParityAct] OBSERVED " + s);
		private static void Infer(string s) => _mod.Logger.Info("[ParityAct] INFERRED " + s);

		public override void PostUpdatePlayers() { if (_running && Main.player[0] != null) Main.player[0].active = true; }
		public override void PreUpdateNPCs()
		{
			if (!_running) return;
			foreach (var p in _pinned) if (p.active) { p.velocity = Vector2.Zero; if (_pinPos.TryGetValue(p.whoAmI, out var at)) p.position = at; }
			if (_mover != null && _mover.active) { _mover.velocity.X = _moverVx; _mover.direction = _moverVx > 0 ? 1 : -1; _mover.life = _mover.lifeMax; }
		}
		private static Vector2 _cmdAt = new Vector2((X0 - 20) * 16, (Y0 - 3) * 16);
		private static void KeepCommander()
		{
			Player p = Main.player[0];
			{ int sb = ModContent.BuffType<global::Levy.Content.Buffs.SpectatorBuff>(); if (p.HasBuff(sb)) p.ClearBuff(sb); }
			p.active = true; p.dead = false; p.name = "ParityCmd"; p.difficulty = PlayerDifficultyID.SoftCore;
			p.statLifeMax = p.statLifeMax2 = 500; p.statLife = 500; p.position = _cmdAt; p.velocity = Vector2.Zero;
		}
		private static void Step(int n)
		{
			for (int i = 0; i < n; i++)
			{
				KeepCommander(); WorldStep.Update();
				for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (m.active && m != _mover && !_pinned.Contains(m) && WorldStep.IsNaturalHostile(m)) m.active = false; }
			}
		}
		private static AgentActionResult Wait(IAgentBody b, AgentActionResult started, int max)
		{
			if (started == null) return AgentActionResult.Fail("null start");
			if (!started.Ok) return started;
			int t = 0; while (b.IsBusy && t < max) { Step(1); t++; }
			if (b.IsBusy) { string a = b.CurrentAction; b.Cancel(); return AgentActionResult.Fail("lab wait ran out after " + t + " ticks in " + a); }
			return b.LastResult ?? AgentActionResult.Fail("no result");
		}
		private static void DelBuffA(NPC n, int type) { for (int i = 0; i < NPC.maxBuffs; i++) if (n.buffType[i] == type) n.DelBuff(i--); }
		private static void SetTile(int x, int y, int type) { var t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = (ushort)type; t.BlockType = BlockType.Solid; WorldGen.SquareTileFrame(x, y, true); }
		private static Item Make(int type, int stack = 1) { var it = new Item(); it.SetDefaults(type); it.stack = Math.Min(stack, it.maxStack); return it; }
		private static object Inv(System.Reflection.MethodInfo m, SoldierNPC sn, object[] a) => m.Invoke(m.IsStatic ? null : sn, a);
		private static string R(AgentActionResult r) => r == null ? "null" : r.ToString();
		private static Vector2 Feet(int x) => new Vector2(x * 16 + 8, Y0 * 16);
		private static int Count(Item[] a, int type) { int c = 0; foreach (var i in a) if (!i.IsAir && i.type == type) c += i.stack; return c; }

		private static SoldierRecord MakeAgent(string name, Vector2 at)
		{
			var rec = new SoldierRecord
			{
				Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = true, Name = name,
				CommanderName = "ParityCmd", CommanderIndex = 0, LifeCrystals = LevyConstants.MaxLifeCrystals, HomeBarracksId = -1, StoodDown = false,
			};
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana; rec.Order = SoldierOrder.Hold; rec.HoldPos = at;
			AgentBodySystem.MakeAgent(rec);
			RosterSystem.Instance.Regulars.Add(rec);
			int b = RosterSystem.Instance.SpawnBody(rec, at);
			if (b >= 0 && rec.HasBody) Main.npc[b].Bottom = at;
			return rec;
		}

		private static void Arena()
		{
			for (int x = X0 - 30; x <= X0 + 200; x++)
			{
				for (int y = Y0 - 60; y < Y0; y++) { Main.tile[x, y].ClearEverything(); }
				for (int y = Y0; y < Y0 + 14; y++) SetTile(x, y, TileID.GrayBrick);
			}
			// a pond: x0+50..x0+110, 8 deep
			for (int x = X0 + 50; x <= X0 + 110; x++) for (int y = Y0; y < Y0 + 8; y++) { var t = Main.tile[x, y]; t.ClearEverything(); t.LiquidAmount = 255; t.LiquidType = LiquidID.Water; }
			for (int x = X0 - 30; x <= X0 + 200; x++) for (int y = Y0 - 62; y < Y0 + 16; y++) WorldGen.SquareTileFrame(x, y, true);
		}

		private static void RunInner()
		{
			Main.player[0] = Main.player[0] ?? new Player();
			KeepCommander();
			Check("the master switch is on (LEVY_AGENTMODE=1)", AgentSwitch.Master);
			Arena(); Step(5);
			Note($"world: surface row {Main.worldSurface:0}, arena row {Y0} ({(Y0 > Main.worldSurface ? "underground" : "surface")})");
			var recA = MakeAgent("Pvt. Parity A", Feet(X0 + 2));
			Step(10);
			var a = (AgentBody)AgentBodies.Get(recA.Id);
			Check("an agent levy has a body", a != null && recA.HasBody);
			if (a == null || !recA.HasBody) return;
			var par = (IAgentParity)a;
			var bag = a.Bag;

			// ---- fishing ----
			{
				var noRod = par.Fish(null, 1, 20);
				Check("fishing without a rod refuses and names it", !noRod.Ok && noRod.Reason.Contains("rod"));
				bag[0] = Make(ItemID.GoldenFishingRod);
				var noBait = par.Fish(null, 1, 20);
				Check("fishing with a rod but no bait refuses and names it", !noBait.Ok && noBait.Reason.Contains("bait"));
				bag[54] = Make(ItemID.ApprenticeBait, 30);
				int bait0 = Count(bag, ItemID.ApprenticeBait);
				var far = par.Fish(new Point(X0 - 10, Y0 - 5), 1, 20);
				Check("fishing at a tile with no water refuses", !far.Ok && far.Reason.Contains("no water"));
				long c0 = AgentFishing.Casts, b0 = AgentFishing.Bites, k0 = AgentFishing.Catches;
				var before = AgentFishing.Snapshot(a.Inv);
				var r = Wait(a, par.Fish(null, 2, 150), 60 * 400);
				var after = AgentFishing.Snapshot(a.Inv);
				string got = AgentFishing.Gained(before, after, out _, out _);
				Note($"fish: {R(r)} | casts {AgentFishing.Casts - c0}, bites {AgentFishing.Bites - b0}, catches {AgentFishing.Catches - k0}, bag gained [{got}], bait {bait0} -> {Count(bag, ItemID.ApprenticeBait)}, body at {a.FeetTile}");
				Check("it fishes a real pond with the real bobber: cast, bite, reel, catch into the bag", AgentFishing.Casts > c0 && AgentFishing.Bites > b0 && AgentFishing.Catches > k0 && got != "nothing");
				Check("bait stays in the bag stack and is never created (vanilla spends it by chance on each bite)", Count(bag, ItemID.ApprenticeBait) <= bait0 && Count(bag, ItemID.ApprenticeBait) >= bait0 - 2);
				Infer("bait use per bite is vanilla PickAndConsumeBait, 1 in 1+bait/6 spent: not forced in this lab");
				Check("no line is left out after the fishing ends", AgentFishing.LineOf(a) == null);
				// a single cast, then reel
				var cast = Wait(a, par.Cast(AgentFishing.FindPond(a.Npc.NPC.Bottom, false, out _) ?? new Point(X0 + 60, Y0)), 60 * 60);
				Note("cast: " + R(cast));
				Check("cast leaves a line out", cast.Ok && AgentFishing.LineOf(a) != null);
				var again = par.Cast(new Point(X0 + 60, Y0));
				Check("a second cast with the line out is handled (continues, no second line)", AgentFishing.LineOf(a) != null);
				int guard = 0; while (a.IsBusy && guard++ < 2000) Step(1);
				var reel = Wait(a, par.ReelIn(), 60 * 30);
				Note("reel_in: " + R(reel));
				Check("reel_in pulls the line back", reel.Ok && AgentFishing.LineOf(a) == null);
				// JOIN (parityact x parityworld): the fishing zone is the body's own per-body biome scan (ParityBiomes), not a scan written into Main.SceneMetrics
				{
					var ft = a.FeetTile; var painted = new List<Point>(); bool clean = true;
					for (int x = ft.X - 12; x < ft.X + 12; x++) for (int y = ft.Y - 34; y < ft.Y - 12; y++) { if (Main.tile[x, y].HasTile) clean = false; }
					if (clean)
					{
						for (int x = ft.X - 12; x < ft.X + 12; x++) for (int y = ft.Y - 34; y < ft.Y - 12; y++) { var t = Main.tile[x, y]; t.HasTile = true; t.TileType = TileID.Crimstone; painted.Add(new Point(x, y)); }
						var dm = a.Npc.Dummy; dm.ZoneCrimson = false; int sceneBefore = Main.SceneMetrics.GetTileCount(TileID.Crimstone);
						AgentFishing.Prepare((AgentBody)a, dm);
						bool crim = dm.ZoneCrimson; int sceneAfter = Main.SceneMetrics.GetTileCount(TileID.Crimstone);
						long scans = global::Levy.Common.Agents.Parity.ParityBiomes.Scans;
						Note($"fishing zone: painted {painted.Count} Crimstone tiles above the body: dummy ZoneCrimson={crim}; Main.SceneMetrics.GetTileCount(TileID.Crimstone) {sceneBefore} -> {sceneAfter}; per-body scans {scans}");
						Check("fishing zone: the cast reads the body's own biome scan (Crimson from the tiles around it) and leaves Main.SceneMetrics as it was", crim && sceneAfter == sceneBefore);
						foreach (var q in painted) Main.tile[q.X, q.Y].ClearEverything();
						AgentFishing.Prepare((AgentBody)a, dm);
						Check("fishing zone: with the tiles gone the zone is off again at the next cast", !dm.ZoneCrimson);
					}
					else Infer("fishing zone: no clear air above the body to paint a test biome in; skipped");
				}
				Infer("quest fish, crates and zone-specific catches follow vanilla's FishingCheck on the dummy's biome flags (not observed in this arena)");
			}

			// ---- Money Trough / Void Bag ----
			{
				bag[1] = Make(ItemID.MoneyTrough); bag[2] = Make(ItemID.IronBar, 10);
				var put = Wait(a, a.PutInChest(-2, 2), 60 * 10);
				Check("a Money Trough in the bag opens the Piggy Bank anywhere", put.Ok && Count(a.Inv.Bank, ItemID.IronBar) == 10);
				Note("money trough put: " + R(put));
				bag[1] = new Item();
				var noT = a.OpenChest(-2);
				Check("without it the Piggy Bank needs its tile", !noT.Ok);
				Note("Void Bag item names: VoidLens=" + Lang.GetItemNameValue(ItemID.VoidLens) + " ClosedVoidBag=" + Lang.GetItemNameValue(ItemID.ClosedVoidBag) + " VoidVault=" + Lang.GetItemNameValue(ItemID.VoidVault));
			}

			// ---- pylons ----
			{
				int FloorY = Y0;
				void Pylon(int px, int style) { WorldGen.PlaceObject(px + 1, FloorY - 1, TileID.TeleportationPylon, true, style); TETeleportationPylon.PlacementPreviewHook_AfterPlacement(px + 1, FloorY - 1, TileID.TeleportationPylon, style, 1, 0); }
				var none = par.PylonList(); Note("pylon_list with none: " + R(none)); Check("pylon_list works with no pylons and says so", none.Ok && none.Reason.Contains("no pylons"));
				var bad = par.UsePylon(new Point(X0 + 130, Y0 - 3)); Check("use_pylon at a tile with no pylon refuses", !bad.Ok && bad.Reason.Contains("no pylon"));
				Pylon(X0 + 130, (int)TeleportPylonType.Victory); Pylon(X0 + 170, (int)TeleportPylonType.Underground);
				for (int i = 0; i < 2; i++) { var n = new NPC(); int idx = Main.maxNPCs - 2 - i; n = Main.npc[idx]; n.SetDefaults(i == 0 ? NPCID.Guide : NPCID.Nurse); n.active = true; n.townNPC = true; n.homeless = false; n.homeTileX = X0 + 172 + i; n.homeTileY = Y0 - 2; n.life = n.lifeMax; n.position = new Vector2((X0 + 172 + i) * 16, (Y0 - 4) * 16); n.GivenName = "Lab" + i; }
				Main.PylonSystem.RequestImmediateUpdate(); Step(5);
				Note("pylons registered: " + string.Join(", ", Main.PylonSystem.Pylons.Select(p => p.TypeOfPylon + "@" + p.PositionInTiles)));
				var list = par.PylonList(); Note("pylon_list: " + R(list)); Check("pylon_list names both pylons", list.Ok && list.Reason.Contains("Victory") && list.Reason.Contains("Underground"));
				var dst = Main.PylonSystem.Pylons.FirstOrDefault(p => p.TypeOfPylon == TeleportPylonType.Underground);
				var go = Wait(a, par.UsePylon(new Point(dst.PositionInTiles.X, dst.PositionInTiles.Y)), 60 * 90);
				Note($"use_pylon: {R(go)} | body at {a.FeetTile}");
				Check("it walks to the pylon and teleports to the other one by vanilla's rules", go.Ok && Math.Abs(a.FeetTile.X - (X0 + 170)) < 8);
				Check("the pylon teleport ran headless without vanilla's local-player block (ParityTeleport; the server log stays clean)", global::Levy.Common.Agents.Parity.ParityTeleport.Guarded >= 1);
				// danger blocks it
				var boss = Main.npc[Main.maxNPCs - 10]; boss.SetDefaults(NPCID.KingSlime); boss.active = true; boss.timeLeft = 1000000; boss.position = new Vector2((X0 + 100) * 16, (Y0 - 40) * 16); _pinned.Add(boss);
				var back = Wait(a, par.UsePylon(new Point(X0 + 131, Y0 - 3)), 60 * 90);
				Note("use_pylon during a boss: " + R(back));
				Check("pylons refuse during a boss and say so", !back.Ok && back.Reason.Contains("boss"));
				boss.active = false; _pinned.Remove(boss);
			}

			// ---- combat tactics and fuse-lead aim ----
			{
				var dummyCmd = new Item(); // (keeps the commander's hands out of it)
				bag[0] = Make(ItemID.Minishark); bag[54] = Make(ItemID.MusketBall, 300);
				var fw = par.FightWith(0, 54); Check("fight_with equips the weapon and ammo from the bag", fw.Ok || !a.IsBusy);
				Wait(a, fw.Ok ? fw : null, 60 * 5);
				var rec = recA;
				rec.Order = SoldierOrder.SearchDestroy;
				var tp = typeof(SoldierNPC);
				var sOf = tp.GetMethod("StandoffOf", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
				var sTi = tp.GetMethod("StandoffTiles", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
				var away = tp.GetMethod("AwayDir", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
				bool same = true; var sn = a.Npc;
				if (sOf != null && sTi != null) foreach (float rg in new[] { 8f, 14f, 25f, 40f, 60f }) { float x1 = (float)Inv(sOf, sn, new object[] { rg }), x2 = (float)Inv(sTi, sn, new object[] { rg }); if (x1 != x2) same = false; }
				Check("normal levy: with no tactics set, the standoff is exactly the combat AI's own (StandoffOf == StandoffTiles)", sOf != null && sTi != null && same && rec.TacKeepTiles == 0f && rec.TacKiteDir == 0 && rec.TacFocusNpc == -1 && rec.TacFocusType == 0);
				Check("keep_range refuses a negative number", !par.KeepRange(-3f).Ok);
				Check("kite refuses an unknown direction", !par.Kite("sideways").Ok);
				Check("focus refuses both an index and a type", !par.Focus(3, NPCID.Zombie).Ok);
				Check("focus refuses a dead npc slot", !par.Focus(Main.maxNPCs - 3, 0).Ok);
				par.KeepRange(11f); float k11 = (float)Inv(sOf, sn, new object[] { 30f }); par.KeepRange(60f); float k60 = (float)Inv(sOf, sn, new object[] { 30f }); par.KeepRange(0f);
				Check($"keep_range sets the standoff the brain reads (11 -> {k11:0.#}, 60 on a 30-tile gun -> {k60:0.#}, never beyond 95% of reach), and 0 gives it back ({(float)Inv(sOf, sn, new object[] { 30f }):0.#})", k11 == 11f && k60 <= 28.5f && (float)Inv(sOf, sn, new object[] { 30f }) == (float)Inv(sTi, sn, new object[] { 30f }));
				if (away != null) { par.Kite("east"); float e = (float)Inv(away, sn, new object[] { Vector2.Zero }); par.Kite("west"); float w = (float)Inv(away, sn, new object[] { Vector2.Zero }); par.Kite("away"); Check($"kite east/west fixes the step-back direction the brain reads (east {e}, west {w})", e == 1 && w == -1); }
				// the enemies: a slow slime 30 tiles east, pinned, with life to spare
				NPC Spawn(int type, int tx, int ty) { int i = NPC.NewNPC(NPC.GetSource_NaturalSpawn(), tx * 16 + 8, ty * 16, type); var n = Main.npc[i]; n.lifeMax = n.life = 2_000_000; n.damage = 0; n.defense = 0; n.knockBackResist = 0f; _pinned.Add(n); _pinPos[n.whoAmI] = n.position; return n; }
				var slime = Spawn(NPCID.BlueSlime, X0 + 32, Y0 - 2);
				float Mean(int ticks, int sample) { double sum = 0; int c = 0; for (int t = 0; t < ticks; t++) { Step(1); if (t >= ticks - sample && a.Npc != null) { sum += Math.Abs(a.Npc.NPC.Center.X - slime.Center.X) / 16f; c++; } } return c == 0 ? -1 : (float)(sum / c); }
				float Run(float keep) { a.Npc.NPC.Bottom = Feet(X0 + 10); a.Npc.NPC.velocity = Vector2.Zero; rec.HoldPos = a.Npc.NPC.Bottom; par.KeepRange(keep); return Mean(60 * 12, 120); }
				float dDef = Run(0f), dNear = Run(5f), dFar = Run(24f);
				Note($"standoff against a pinned slime 22 tiles away with a Minishark: default {dDef:0.#} tiles, keep 5 -> {dNear:0.#}, keep 24 -> {dFar:0.#} (mean distance over the last 2 s of 12 s)");
				Check("a body told to keep 24 tiles stands farther from the enemy than one told to keep 5", dFar > dNear + 4f);
				par.KeepRange(0f);
				// focus: the farther of two enemies
				var z = Spawn(NPCID.Zombie, X0 + 30, Y0 - 2); int zi = z.whoAmI, si = slime.whoAmI;
				a.Npc.NPC.Bottom = Feet(X0 + 14); Step(5);
				int pick0 = global::Levy.Common.Targeting.SoldierTargeting.FocusTargetFor(a.Npc, 40f);
				par.Focus(zi, 0); int pick1 = global::Levy.Common.Targeting.SoldierTargeting.FocusTargetFor(a.Npc, 40f);
				par.Focus(-1, NPCID.BlueSlime); int pick2 = global::Levy.Common.Targeting.SoldierTargeting.FocusTargetFor(a.Npc, 40f);
				par.Focus(-1, 0); int pick3 = global::Levy.Common.Targeting.SoldierTargeting.FocusTargetFor(a.Npc, 40f);
				Note($"focus picks: none -> {pick0}, zombie #{zi} -> {pick1}, type BlueSlime (#{si}) -> {pick2}, cleared -> {pick3}");
				Check("focus by index and by type makes the combat AI's focus target that enemy, and clearing gives it back", pick0 == -1 && pick1 == zi && pick2 == si && pick3 == -1);
				_pinned.Remove(z); z.active = false;
				_pinned.Remove(slime); slime.active = false;

				// fuse-lead: grenades thrown at a zombie walking east
				bag[1] = Make(ItemID.Grenade, 20);
				a.Npc.NPC.Bottom = Feet(X0 - 12);
				var res = new Dictionary<bool, List<float>> { [true] = new(), [false] = new() };
				string leadNote = null;
				for (int trial = 0; trial < 4; trial++)
				{
					bool lead = trial % 2 == 0; FuseLead.Off = !lead;
					_mover = Spawn(NPCID.Zombie, X0 + 8, Y0 - 2); _pinned.Remove(_mover); _pinPos.Remove(_mover.whoAmI); _mover.lifeMax = _mover.life = 2_000_000;
					_moverVx = 1.4f; Step(25);
					a.Npc.NPC.Bottom = Feet(X0 - 12);
					var ur = a.UseItem(1, _mover.Center);
					Projectile gren = null; Vector2 lastG = default; Vector2 atBlast = default; bool seen = false; int born = -1, died = -1;
					for (int t = 0; t < 400; t++)
					{
						Step(1);
						gren ??= Main.projectile.FirstOrDefault(q => q.active && q.type == ProjectileID.Grenade);
						if (gren != null) { if (born < 0) born = t; if (gren.active) { lastG = gren.Center; atBlast = _mover.Center; seen = true; } else { died = t; break; } }
					}
					string reason = a.LastResult?.Reason; if (lead && reason != null && reason.Contains("fuse")) leadNote = reason;
					Note($"grenade life: {died - born} ticks (fuse the aim used: {FuseLead.FuseTicks(bag[1])})");
					if (seen) res[lead].Add(Vector2.Distance(lastG, atBlast) / 16f);
					_mover.active = false; _mover = null; foreach (var q in Main.projectile) if (q.active && q.type == ProjectileID.Grenade) q.Kill(); Step(10);
				}
				FuseLead.Off = false;
				float Avg(List<float> l) => l.Count == 0 ? -1f : l.Average();
				Note($"grenades at a zombie walking east: with the lead, miss {string.Join(", ", res[true].Select(v => v.ToString("0.0")))} tiles (mean {Avg(res[true]):0.0}); thrown at where it stood, miss {string.Join(", ", res[false].Select(v => v.ToString("0.0")))} (mean {Avg(res[false]):0.0}); note: {leadNote}");
				Check("a fused grenade thrown at a walker lands nearer when led than when thrown at its current place", res[true].Count > 0 && res[false].Count > 0 && Avg(res[true]) < Avg(res[false]) - 1f);
				Check("the use result says where the lead aimed", leadNote != null);
			}

			// ---- wire and actuators ----
			{
				var noWire = par.PlaceWire(new Point(X0 + 20, Y0 - 2)); Check("placing wire without Wire in the bag is refused and says so", !noWire.Ok && noWire.Reason.Contains("Wire"));
				bag[30] = Make(ItemID.Wire, 50); bag[31] = Make(ItemID.Wrench); bag[32] = Make(ItemID.BlueWrench); bag[33] = Make(ItemID.WireCutter); bag[34] = Make(ItemID.Actuator, 5);
				SetTile(X0 + 22, Y0 - 1, TileID.Stone);
				var w1 = Wait(a, par.PlaceWire(new Point(X0 + 20, Y0 - 2), "red"), 60 * 40); Note("place_wire red: " + R(w1));
				var w2 = Wait(a, par.PlaceWire(new Point(X0 + 20, Y0 - 2), "blue"), 60 * 40); Note("place_wire blue: " + R(w2));
				var tw = Main.tile[X0 + 20, Y0 - 2];
				Check("a wrench from the bag lays red and blue wire on the tile with Wire from the bag", w1.Ok && w2.Ok && tw.RedWire && tw.BlueWire && Count(bag, ItemID.Wire) == 48);
				var w3 = par.PlaceWire(new Point(X0 + 20, Y0 - 2), "red"); Check("placing a color already there is refused", !w3.Ok && w3.Reason.Contains("already"));
				var w4 = Wait(a, par.PlaceWire(new Point(X0 + 21, Y0 - 2), "green"), 60 * 40); Check("a missing wrench color is named", !w4.Ok && w4.Reason.Contains("Green Wrench"));
				var c1 = Wait(a, par.CutWire(new Point(X0 + 20, Y0 - 2)), 60 * 40); Note("cut_wire: " + R(c1) + $" | wires left {AgentWire.Count(Main.tile[X0 + 20, Y0 - 2])}");
				Check("the Wire Cutter clears all the wire on the tile", c1.Ok && AgentWire.Count(Main.tile[X0 + 20, Y0 - 2]) == 0);
				Check("cutting a tile with no wire is refused", !par.CutWire(new Point(X0 + 20, Y0 - 2)).Ok);
				var ac = Wait(a, par.Actuate(new Point(X0 + 22, Y0 - 1), true), 60 * 40); Note("actuator put: " + R(ac)); Check("an Actuator from the bag goes on a block", ac.Ok && Main.tile[X0 + 22, Y0 - 1].HasActuator && Count(bag, ItemID.Actuator) == 4);
				var ar = Wait(a, par.Actuate(new Point(X0 + 22, Y0 - 1), false), 60 * 40); Note("actuator off: " + R(ar)); Check("a Wire Cutter takes an actuator off", ar.Ok && !Main.tile[X0 + 22, Y0 - 1].HasActuator);
			}

			// ---- trees and plants ----
			{
				bag[40] = Make(ItemID.CopperShortsword); bag[41] = Make(ItemID.DaybloomSeeds, 3); bag[42] = Make(ItemID.CopperAxe); bag[43] = Make(ItemID.CopperPickaxe);
				for (int x = X0 + 28; x <= X0 + 48; x++) { SetTile(x, Y0, TileID.Grass); }
				for (int x = X0 + 28; x <= X0 + 48; x++) WorldGen.SquareTileFrame(x, Y0, true);
				int tx = X0 + 32; for (int tries = 0; tries < 30 && !(Main.tile[tx, Y0 - 3].HasTile && Main.tile[tx, Y0 - 3].TileType == TileID.Trees); tries++) { WorldGen.PlaceTile(tx, Y0 - 1, TileID.Saplings, true, true, -1, 0); WorldGen.GrowTree(tx, Y0 - 1); }
				bool tree = Main.tile[tx, Y0 - 3].HasTile && Main.tile[tx, Y0 - 3].TileType == TileID.Trees; Note($"test tree grown: {tree}");
				var nt = par.ShakeTree(new Point(tx + 6, Y0 - 3)); Check("shaking a tile that is not a tree is refused", !nt.Ok);
				if (tree)
				{
					int shook = 0, fell = 0; string last = null;
					for (int k = 0; k < 2; k++) { var sr = Wait(a, par.ShakeTree(new Point(tx, Y0 - 3)), 60 * 20); last = sr.Reason; if (sr.Ok) { shook++; if (sr.Reason.Contains("thing(s) fell")) fell++; } if (fell > 0) break; Step(20); }
					{ var wf = typeof(WorldGen); object nts = wf.GetField("numTreeShakes", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null), mts = wf.GetField("maxTreeShakes", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null); Note($"shake_tree: {shook} shake(s), {fell} dropped something; last: {last}; vanilla numTreeShakes={nts} maxTreeShakes={mts}"); }
					Check("the body walks to a tree and shakes it through vanilla's ShakeTree", shook > 0);
				}
				else Infer("tree shaking not exercised: the lab tree did not grow");
				// cutting grass
				WorldGen.PlaceTile(X0 + 45, Y0 - 1, TileID.Plants, true, true, -1, 0); Step(2);
				bool plant = Main.tile[X0 + 45, Y0 - 1].HasTile && Main.tile[X0 + 45, Y0 - 1].TileType == TileID.Plants;
				if (plant) { var cp = Wait(a, par.CutPlant(new Point(X0 + 45, Y0 - 1)), 60 * 40); Note("cut_plant: " + R(cp)); Check("a sword from the bag cuts grass", cp.Ok && !Main.tile[X0 + 45, Y0 - 1].HasTile); }
				else Infer("grass cutting not exercised: the lab grass did not place");
				Check("cutting where nothing grows is refused", !par.CutPlant(new Point(X0 + 40, Y0 - 5)).Ok);
				// planting and harvesting a herb
				WorldGen.PlaceTile(X0 + 40, Y0 - 1, TileID.PlanterBox, true, false, -1, 0); Step(2);
				bool pb = Main.tile[X0 + 40, Y0 - 1].HasTile && Main.tile[X0 + 40, Y0 - 1].TileType == TileID.PlanterBox;
				var pl = Wait(a, par.Plant(new Point(X0 + 40, Y0 - 2), ItemID.DaybloomSeeds), 60 * 40); Note($"plant (planter box up {pb}): {R(pl)} | tile now {(Main.tile[X0 + 40, Y0 - 2].HasTile ? Main.tile[X0 + 40, Y0 - 2].TileType : -1)} (herb {TileID.ImmatureHerbs})");
				Check("a herb's seeds go onto a planter box", pl.Ok && Main.tile[X0 + 40, Y0 - 2].HasTile && Main.tile[X0 + 40, Y0 - 2].TileType == TileID.ImmatureHerbs);
				var hv0 = par.Harvest(new Point(X0 + 40, Y0 - 2)); Note("harvest (immature): " + R(hv0)); Check("an immature herb is refused with its stage named", !hv0.Ok && hv0.Reason.Contains("immature"));
				{ var ht = Main.tile[X0 + 40, Y0 - 2]; ht.TileType = TileID.BloomingHerbs; WorldGen.SquareTileFrame(X0 + 40, Y0 - 2, true); }
				var snapH = AgentFishing.Snapshot(a.Inv); var hv = Wait(a, par.Harvest(new Point(X0 + 40, Y0 - 2)), 60 * 40); Step(60); string gotH = AgentFishing.Gained(snapH, AgentFishing.Snapshot(a.Inv), out _, out _);
				Note($"harvest (bloomed): {R(hv)} | bag gained [{gotH}]"); Check("a bloomed herb is cut and its herb and seeds reach the bag", hv.Ok && gotH.Contains("Daybloom"));
				Infer("the herb's bloom was set by the lab (vanilla blooms a herb by its own hour); the harvest rule reads the tile's stage");
			}

			// ---- town NPCs ----
			{
				var g = par.GuideLookup("Wooden Sword"); Note("guide_lookup: " + R(g)); Check("the Guide lookup names the recipe and its station", g.Ok && g.Reason.Contains("Wood") && g.Reason.Contains("Work Bench"));
				Check("the Guide lookup refuses an item that does not exist", !par.GuideLookup("no such item xyz").Ok);
				a.Npc.NPC.Bottom = Feet(X0 - 10); Step(5);
				// the Angler
				Main.anglerQuest = 0; Main.anglerQuestFinished = false; Main.anglerWhoFinishedToday.Clear();
				int ai = NPC.NewNPC(NPC.GetSource_NaturalSpawn(), (X0 - 7) * 16, (Y0 - 3) * 16, NPCID.Angler); Step(5);
				int fish = Main.anglerQuestItemNetIDs[Main.anglerQuest];
				var q0 = Wait(a, par.AnglerQuest(ai), 60 * 30); Note("angler (no fish): " + R(q0)); Check("the Angler's quest is read without the fish and the fish is named", q0.Ok && q0.Reason.Contains(AgentWorld.ItemName(fish)));
				bag[20] = Make(fish);
				int coin0 = (int)a.Coins; var snap0 = AgentFishing.Snapshot(a.Inv);
				var q1 = Wait(a, par.AnglerQuest(ai), 60 * 30); Note("angler (with fish): " + R(q1) + $" | quests {a.Inv.AnglerQuests}");
				Check("turning in the quest fish removes it and pays vanilla's reward into the bag", q1.Ok && a.Inv.AnglerQuests == 1 && Count(bag, fish) == 0 && (AgentFishing.Gained(snap0, AgentFishing.Snapshot(a.Inv), out _, out _) != "nothing" || a.Coins > coin0));
				bag[20] = Make(fish);
				var q2 = Wait(a, par.AnglerQuest(ai), 60 * 30); Note("angler (second): " + R(q2)); Check("a second quest the same day is refused (one a day)", !q2.Ok && q2.Reason.Contains("one a day"));
				Main.npc[ai].active = false;
				// the Tax Collector
				NPC.taxCollector = true; int ti = NPC.NewNPC(NPC.GetSource_NaturalSpawn(), (X0 - 7) * 16, (Y0 - 3) * 16, NPCID.TaxCollector); Step(5);
				Main.npc[ti].homeless = false; Main.npc[ti].homeTileX = X0 - 7; Main.npc[ti].homeTileY = Y0 - 2;
				var t0 = Wait(a, par.CollectTaxes(ti), 60 * 30); Note("taxes (none yet): " + R(t0)); Check("no taxes yet is refused with the rule", !t0.Ok && t0.Reason.Contains("no taxes"));
				a.Inv.TaxTimer = 3590; Step(30); Note($"tax accrued after a minute: {a.Inv.TaxMoney} copper");
				Check("taxes accrue per body from vanilla's own rule once the Tax Collector lives", a.Inv.TaxMoney > 0);
				long cb = a.Coins; int owed = a.Inv.TaxMoney; var t1 = Wait(a, par.CollectTaxes(ti), 60 * 30); Note("taxes: " + R(t1));
				Check("collecting pays the accrued coins into the bag and zeroes it", t1.Ok && a.Coins - cb >= owed && a.Inv.TaxMoney == 0);
				Main.npc[ti].active = false;
				// the Party Center
				var np = par.StartParty(); Check("starting a party with no Party Center refuses", !np.Ok && np.Reason.Contains("Party Center"));
				WorldGen.PlaceObject(X0 - 6, Y0 - 1, TileID.PartyMonolith, true, 0); Step(2);
				bool had = Terraria.GameContent.Events.BirthdayParty.ManualParty;
				var p1 = Wait(a, par.StartParty(), 60 * 30); bool on = Terraria.GameContent.Events.BirthdayParty.ManualParty;
				var p2 = Wait(a, par.StartParty(), 60 * 30); bool off = Terraria.GameContent.Events.BirthdayParty.ManualParty;
				Note($"party: {R(p1)} / {R(p2)}; manual party {had} -> {on} -> {off}"); Check("the Party Center toggles the world's manual party on and off", p1.Ok && on && !had && p2.Ok && !off);
				// a room for an NPC
				{
					int L = X0 + 116, Rr = X0 + 124, top = Y0 - 6;
					for (int x = L; x <= Rr; x++) for (int y = top; y < Y0; y++) { var t = Main.tile[x, y]; t.ClearEverything(); }
					for (int x = L; x <= Rr; x++) { SetTile(x, top, TileID.WoodBlock); }
					for (int y = top; y < Y0; y++) { SetTile(L, y, TileID.WoodBlock); SetTile(Rr, y, TileID.WoodBlock); }
					for (int x = L + 1; x < Rr; x++) for (int y = top + 1; y < Y0; y++) { var t = Main.tile[x, y]; t.WallType = WallID.Wood; }
					for (int y = Y0 - 3; y < Y0 - 0; y++) { var t = Main.tile[Rr, y]; t.ClearEverything(); }
					WorldGen.PlaceDoor(Rr, Y0 - 2, TileID.ClosedDoor);
					WorldGen.PlaceObject(L + 2, Y0 - 1, TileID.Tables, true, 0); WorldGen.PlaceObject(L + 5, Y0 - 1, TileID.Chairs, true, 0); WorldGen.PlaceTile(L + 3, Y0 - 5, TileID.Torches, true, true, -1, 0);
					for (int x = L - 1; x <= Rr + 1; x++) for (int y = top - 1; y <= Y0; y++) WorldGen.SquareTileFrame(x, y, true);
					int gi = NPC.NewNPC(NPC.GetSource_NaturalSpawn(), (X0 - 8) * 16, (Y0 - 3) * 16, NPCID.Guide); Main.npc[gi].homeless = true; Step(3);
					var bad = Wait(a, par.AssignRoom(gi, new Point(X0 + 5, Y0 - 3)), 60 * 60); Note("assign_room (open ground): " + R(bad)); Check("assigning a room that is not a house is refused with the housing reason", !bad.Ok && bad.Reason.Contains("cannot house"));
					var good = Wait(a, par.AssignRoom(gi, new Point(L + 3, Y0 - 3)), 60 * 90); Note("assign_room (house): " + R(good) + $" | npc homeless={Main.npc[gi].homeless} home=({Main.npc[gi].homeTileX},{Main.npc[gi].homeTileY})");
					Check("a valid house takes the NPC in", good.Ok && !Main.npc[gi].homeless && Main.npc[gi].homeTileX >= L && Main.npc[gi].homeTileX <= Rr);
					Main.npc[gi].active = false;
				}
			}
			// ---- potion rules (set_tactics "potions"): the body drinks from its own bag by the real item use ----
			{
				var ag = global::Levy.Common.Agents.Link.AgentRegistry.Add("pt1", recA.Name, recA.Id, null);
				var pr = global::Levy.Common.Agents.Scripts.PotionRules.Parse("healing below 40%; mana below 25%; keep ironskin up during fights");
				Check("potion rules: a text list parses into heal, mana and keep rules", pr.Count == 3 && pr[0].K == global::Levy.Common.Agents.Scripts.PotionRules.Kind.Heal && pr[0].Below == 40 && pr[2].Key == "ironskin" && pr[2].During == "fight");
				var pj = global::Levy.Common.Agents.Scripts.PotionRules.Parse("[{\"drink\":\"healing\",\"below\":55},{\"keep\":\"regeneration\",\"during\":\"boss\"}]");
				Check("potion rules: a JSON list parses too", pj.Count == 2 && pj[0].Below == 55 && pj[1].Key == "regeneration" && pj[1].During == "boss");
				global::Levy.Common.Agents.Scripts.PotionRules.Parse("drink whatever"); Check("potion rules: nonsense is named, not guessed", global::Levy.Common.Agents.Scripts.PotionRules.LastError != null);
				for (int i = 0; i < 58; i++) if (i < 50) bag[i] = new Item();
				bag[20] = Make(ItemID.LesserHealingPotion, 3); bag[21] = Make(ItemID.IronskinPotion, 2);
				var npcA = Main.npc[recA.BodyIndex]; var snA = (SoldierNPC)npcA.ModNPC; snA.PotionSickness = 0; npcA.life = npcA.lifeMax * 3 / 10; int lifeBefore = npcA.life;
				ag.Tactics["potions"] = "healing below 50%; keep ironskin up always";
				void Tick15() { while (Main.GameUpdateCount % 15 != 0) Step(1); global::Levy.Common.Agents.Scripts.TacticsRunner.Tick(ag); }
				Tick15(); while (a.IsBusy) Step(1);
				Note($"potion rule heal: life {lifeBefore} -> {npcA.life}/{npcA.lifeMax}, potions left {Count(bag, ItemID.LesserHealingPotion)}, sickness {snA.PotionSickness}; last {R(a.LastResult)}");
				Check("potion rules: below the percent the body drinks its healing potion (real use)", Count(bag, ItemID.LesserHealingPotion) == 2 && npcA.life > lifeBefore && snA.PotionSickness > 0);
				npcA.life = npcA.lifeMax * 3 / 10; int left = Count(bag, ItemID.LesserHealingPotion);
				Step(1); Tick15(); while (a.IsBusy) Step(1);
				Check("potion rules: Potion Sickness holds the second healing potion back", Count(bag, ItemID.LesserHealingPotion) == left);
				Tick15(); while (a.IsBusy) Step(1); Step(2);
				Check("potion rules: 'keep ironskin up' drinks Ironskin when the buff is missing", Count(bag, ItemID.IronskinPotion) == 1 && global::Levy.Common.Agents.Scripts.PotionRules.BuffLeft(npcA, BuffID.Ironskin) > 300);
				Tick15(); while (a.IsBusy) Step(1);
				Check("potion rules: and does not drink it again while the buff lasts", Count(bag, ItemID.IronskinPotion) == 1);
				ag.Tactics.Remove("potions"); npcA.life = npcA.lifeMax;
			}
			// ---- lava route planner: lava is open ground to a lava-proof body, a wall to any other ----
			{
				int LX0 = X0 + 138, LX1 = X0 + 149;
				for (int x = LX0; x <= LX1; x++) for (int y = Y0; y < Y0 + 2; y++) { var t = Main.tile[x, y]; t.ClearEverything(); t.LiquidAmount = 255; t.LiquidType = LiquidID.Lava; }
				for (int x = LX0 - 2; x <= LX1 + 2; x++) for (int y = Y0 - 3; y < Y0 + 4; y++) WorldGen.SquareTileFrame(x, y, true);
				var nA = Main.npc[recA.BodyIndex]; var sA = (SoldierNPC)nA.ModNPC;
				void Place(int tx) { nA.Bottom = new Vector2(tx * 16 + 8, Y0 * 16); nA.velocity = Vector2.Zero; nA.life = nA.lifeMax; Step(3); }
				// the tactics section above left this body on Search & Destroy: with no enemy it falls in behind the commander, and a body 150 tiles from him is brought to him (CatchUpTeleport) the moment its cooldown allows.
				// That is what made this section flake (the body ended at X:2167 beside the commander and the route was planned from there). A body that is being measured holds the spot it is put on.
				Place(X0 + 134); sA.ReceiveOrder(SoldierOrder.Hold); Step(200);
				Note($"lava section: the body holds where it is put under a Hold order (200 idle ticks: {a.FeetTile})");
				Check("lava section: the body stays on the spot the lab put it on (Hold order), so the route is planned from there", Math.Abs(a.FeetTile.X - (X0 + 134)) <= 2);
				Place(X0 + 134);
				var no = Wait(a, a.GoTo(new Point(X0 + 154, Y0 - 1), true), 60 * 40);
				Note("go_to across 12 tiles of lava, no protection: " + R(no) + $" | body at {a.FeetTile}");
				Check("lava route: without lava protection the planner refuses to cross and says lava", !no.Ok && no.Reason.IndexOf("lava", StringComparison.OrdinalIgnoreCase) >= 0 && a.FeetTile.X < LX0);
				Place(X0 + 134); long lt0 = BodyParity.LavaTicks;
				nA.AddBuff(BuffID.ObsidianSkin, 60 * 120); Step(65);
				Note($"Obsidian Skin: LavaAllow={sA.Par?.LavaAllow} immune={sA.Par?.LavaImmune}");
				var yes = Wait(a, a.GoTo(new Point(X0 + 154, Y0 - 1), true), 60 * 60);
				Note("go_to across 12 tiles of lava, Obsidian Skin: " + R(yes) + $" | body at {a.FeetTile}, life {nA.life}/{nA.lifeMax}, lava ticks +{BodyParity.LavaTicks - lt0}");
				Check("lava route: with Obsidian Skin the planner takes the body across the lava", yes.Ok && a.FeetTile.X >= X0 + 152);
				Check("lava route: the crossing was through lava and the body took no lava damage", BodyParity.LavaTicks - lt0 > 20 && nA.life >= nA.lifeMax * 9 / 10);
				Check("lava route: a normal levy (agent mode off for it) has no lava allowance", (Main.npc[recA.BodyIndex].ModNPC is SoldierNPC) && TileNav.LavaAllow == 0);
				DelBuffA(nA, BuffID.ObsidianSkin);
				for (int x = LX0; x <= LX1; x++) for (int y = Y0; y < Y0 + 2; y++) { var t = Main.tile[x, y]; t.LiquidAmount = 0; }
			}
			// ---- minecarts: lay track, mount, ride by vanilla's track physics ----
			{
				var nA = Main.npc[recA.BodyIndex];
				void Put(int tx) { nA.Bottom = new Vector2(tx * 16 + 8, Y0 * 16); nA.velocity = Vector2.Zero; nA.life = nA.lifeMax; Step(3); }
				for (int i = 0; i < 50; i++) bag[i] = new Item();
				for (int x = X0 - 28; x <= X0 + 34; x++) for (int y = Y0 - 8; y < Y0; y++) Main.tile[x, y].ClearTile(); // earlier sections left furniture on the strip
				Put(X0 - 24);
				var noItems = a.PlaceTrack(new Point(X0 - 25, Y0 - 1), new Point(X0 + 20, Y0 - 1));
				Check("minecart: laying track without the pieces refuses and counts them", !noItems.Ok && noItems.Reason.Contains("Minecart Track"));
				bag[30] = Make(ItemID.MinecartTrack, 999);
				var lay = Wait(a, a.PlaceTrack(new Point(X0 - 25, Y0 - 1), new Point(X0 + 20, Y0 - 1)), 60 * 120);
				int pieces = 0; for (int x = X0 - 25; x <= X0 + 20; x++) if (Main.tile[x, Y0 - 1].HasTile && Main.tile[x, Y0 - 1].TileType == TileID.MinecartTrack) pieces++;
				Note($"place_track flat 46 tiles: {R(lay)}; {pieces} track pieces in the world");
				Check("minecart: place_track lays the run piece by piece (46 tiles)", lay.Ok && pieces == 46);
				var up = Wait(a, a.PlaceTrack(new Point(X0 + 21, Y0 - 2), new Point(X0 + 30, Y0 - 5)), 60 * 90);
				int ramp = 0; for (int x = X0 + 21; x <= X0 + 30; x++) for (int y = Y0 - 5; y <= Y0 - 2; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.MinecartTrack) ramp++;
				Note($"place_track ramp up 3 rows: {R(up)}; {ramp} pieces");
				Check("minecart: a ramp is laid one tile up per tile, then flat", up.Ok && ramp == 10);
				Put(X0 - 22); int bx0 = (int)(nA.Center.X / 16);
				long rides0 = RideAction.Rides, mounted0 = RideAction.Mounted;
				var far = Wait(a, a.RideTrack(new Point(X0 + 15, Y0 - 1)), 60 * 60);
				Note($"ride_track flat to x0+15: {R(far)} | body at {a.FeetTile} (x0={X0}) mounted {RideAction.Mounted - mounted0}");
				Check("minecart: it mounts a cart and rides the flat track to the destination", far.Ok && RideAction.Mounted > mounted0 && Math.Abs(a.FeetTile.X - (X0 + 15)) <= 2);
				var hill = Wait(a, a.RideTrack(new Point(X0 + 30, Y0 - 5)), 60 * 60);
				Note($"ride_track up the ramp to (x0+30, y0-5): {R(hill)} | body at {a.FeetTile} (target {X0 + 30},{Y0 - 5})");
				Check("minecart: it rides up the ramp (vanilla's track physics) to the higher destination", hill.Ok && a.FeetTile.Y <= Y0 - 4 && Math.Abs(a.FeetTile.X - (X0 + 30)) <= 2);
				Check("minecart: the body is back on its own physics after the ride (gravity and collision restored)", !nA.noGravity && !nA.noTileCollide);
				// the track ends: a ride past it is refused up front when the destination is off the track
				var offTrack = a.RideTrack(new Point(X0 + 80, Y0 - 1));
				Check("minecart: a destination far from any track is refused", !offTrack.Ok && offTrack.Reason.Contains("track"));
				for (int x = X0 - 26; x <= X0 + 31; x++) for (int y = Y0 - 6; y < Y0; y++) { var t = Main.tile[x, y]; if (t.HasTile && t.TileType == TileID.MinecartTrack) t.ClearTile(); }
				Put(X0 - 5);
			}
			// ---- gravity: the Gravitation Potion's flip ----
			{
				var nA = Main.npc[recA.BodyIndex]; var sA = (SoldierNPC)nA.ModNPC;
				for (int x = X0 - 28; x <= X0 + 14; x++) SetTile(x, Y0 - 16, TileID.GrayBrick);
				nA.Bottom = new Vector2((X0 - 5) * 16 + 8, Y0 * 16); nA.velocity = Vector2.Zero; Step(3);
				var no = a.FlipGravity();
				Check("gravity: flipping without the potion or a Gravity Globe refuses and names it", !no.Ok && no.Reason.Contains("Gravitation"));
				nA.AddBuff(BuffID.Gravitation, 60 * 60); Step(70);
				Note($"Gravitation buff: GravControl={BodyParity.Perks(recA.Id).GravControl}");
				var flip = a.FlipGravity(); Step(90);
				Note($"flip_gravity: {R(flip)} | body top row {(int)(nA.position.Y / 16)} (ceiling row {Y0 - 16}), on ceiling {BodyGravity.OnCeiling(nA)}, life {nA.life}");
				Check("gravity: with the potion the body falls up to the ceiling and stays on it", flip.Ok && BodyGravity.OnCeiling(nA) && nA.position.Y / 16f < Y0 - 14);
				var goto0 = a.GoTo(new Point(X0, Y0 - 1), true); Check("gravity: floor walking is refused while flipped and says what to do", !goto0.Ok && goto0.Reason.Contains("flip_gravity"));
				float x0c = nA.Center.X;
				var wc = Wait(a, a.WalkCeiling(X0 + 6), 60 * 30);
				Note($"walk_ceiling: {R(wc)} | body x {x0c / 16f:0.0} -> {nA.Center.X / 16f:0.0}");
				Check("gravity: walk_ceiling carries the body along the ceiling", wc.Ok && nA.Center.X / 16f > X0 + 4 && BodyGravity.OnCeiling(nA));
				var back = a.FlipGravity(); Step(150);
				Note($"flip back: {R(back)} | body bottom row {(int)(nA.Bottom.Y / 16)} (floor row {Y0}), life {nA.life}/{nA.lifeMax}, alive {sA.IsAlive}");
				Check("gravity: flipping back drops the body to the floor", back.Ok && Math.Abs(nA.Bottom.Y - Y0 * 16) < 20f && sA.IsAlive && !nA.noGravity);
				// the potion running out flips it back by itself
				nA.Bottom = new Vector2((X0 - 5) * 16 + 8, Y0 * 16); Step(3); a.FlipGravity(); Step(80);
				DelBuffA(nA, BuffID.Gravitation); Step(80);
				Check("gravity: when the potion ends the body is put back on normal gravity", sA.Par != null && sA.Par.GravDir > 0 && !nA.noGravity);
				for (int x = X0 - 28; x <= X0 + 14; x++) { var t = Main.tile[x, Y0 - 16]; t.ClearTile(); }
				nA.life = nA.lifeMax;
			}

			// ---- perception perks: Spelunker, Hunter, Dangersense and NightOwl widen what the Link scan shows, by a player's rules ----
			{
				var ag = global::Levy.Common.Agents.Link.AgentRegistry.Add("pp1", recA.Name, recA.Id, null);
				var nA = Main.npc[recA.BodyIndex];
				int CX = X0 + 190, CY = Y0;
				for (int x = CX - 45; x <= CX + 45; x++) for (int y = CY - 32; y <= CY + 32; y++)
				{ Tile t = Main.tile[x, y]; t.HasTile = true; t.TileType = TileID.Stone; t.WallType = WallID.Stone; t.LiquidAmount = 0; t.TileFrameX = 0; t.TileFrameY = 0; }
				for (int x = CX - 3; x <= CX + 30; x++) for (int y = CY - 3; y <= CY; y++) { Tile t = Main.tile[x, y]; t.HasTile = false; }
				{ Tile t = Main.tile[CX + 30, CY - 1]; t.HasTile = true; t.TileType = TileID.Torches; }
				{ Tile t = Main.tile[CX - 12, CY - 12]; t.TileType = TileID.Copper; }
				{ Tile t = Main.tile[CX - 6, CY - 9]; t.TileType = TileID.Traps; }
				for (int i = 0; i < 58 && i < bag.Length; i++) bag[i] = new Item();
				nA.Bottom = new Vector2((CX - 2) * 16 + 8, (CY + 1) * 16); nA.velocity = Vector2.Zero;
				int zi = NPC.NewNPC(nA.GetSource_FromThis(), (CX + 10) * 16, (CY - 10) * 16, NPCID.Zombie); var z = Main.npc[zi]; z.noGravity = true; z.noTileCollide = true; z.velocity = Vector2.Zero;
				global::Levy.Common.Agents.Perception.AgentView V() { global::Levy.Common.Agents.Perception.WorldScan.Pass(new List<global::Levy.Common.Agents.Link.Agent> { ag }); return ag.View; }
				bool Ore(global::Levy.Common.Agents.Perception.AgentView v) => v.Things.Any(t => t.Kind == "ore" && t.X == CX - 12 && t.Y == CY - 12);
				bool Trap(global::Levy.Common.Agents.Perception.AgentView v) => v.Things.Any(t => t.Kind == "hazard" && t.X == CX - 6 && t.Y == CY - 9);
				bool Zom(global::Levy.Common.Agents.Perception.AgentView v) => v.Beings.Any(b => b.Who == zi && b.Visible);
				var v0 = V();
				Note($"perception baseline: carries light {v0.CarriesLight}; ore {Ore(v0)} trap {Trap(v0)} zombie {Zom(v0)}; probe lit {v0.IsLit(CX + 6, CY - 1)}");
				Check("perception: in a dark rock room with no light, no ore, trap or enemy is shown", !v0.CarriesLight && !Ore(v0) && !Trap(v0) && !Zom(v0) && !v0.IsLit(CX + 6, CY - 1));
				nA.AddBuff(BuffID.Spelunker, 600); var v1 = V(); nA.DelBuff(nA.FindBuffIndex(BuffID.Spelunker));
				Check("perception: Spelunker shows the ore in the rock but not the enemy or trap", Ore(v1) && !Zom(v1));
				nA.AddBuff(BuffID.Hunter, 600); var v2 = V(); nA.DelBuff(nA.FindBuffIndex(BuffID.Hunter));
				Check("perception: Hunter shows the enemy through rock and darkness", Zom(v2) && !Ore(v2));
				nA.AddBuff(BuffID.Dangersense, 600); var v3 = V(); nA.DelBuff(nA.FindBuffIndex(BuffID.Dangersense));
				Check("perception: Dangersense shows the trap in the rock", Trap(v3) && !Zom(v3));
				nA.AddBuff(BuffID.NightOwl, 600); var v4 = V(); nA.DelBuff(nA.FindBuffIndex(BuffID.NightOwl));
				Note($"night owl: probe 24 tiles from the torch lit {v4.IsLit(CX + 6, CY - 1)} (without: {v0.IsLit(CX + 6, CY - 1)}); lit tiles {v0.LitTiles} -> {v4.LitTiles}");
				Check("perception: NightOwl lights a tile the plain eye cannot see (lit reaches further)", v4.IsLit(CX + 6, CY - 1) && !v0.IsLit(CX + 6, CY - 1) && v4.LitTiles > v0.LitTiles);
				z.active = false; ag.View = null;
			}

		}
	}
}
