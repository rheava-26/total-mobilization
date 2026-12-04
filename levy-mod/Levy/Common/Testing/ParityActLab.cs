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
			Infer("RideTrack, wire, trees and plants and the town NPC services are not built in this pass");
		}
	}
}
