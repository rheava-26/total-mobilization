using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Weapons;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	/// <summary>
	/// LAB [AgentBody]: agent bodies doing a player's jobs in a cleared strip of the ShipWorld, driven tick by tick on a dedicated server. Runs only with LEVY_AGENTBODY_LAB=1 and LEVY_AGENTMODE=1 (the master switch).
	/// An agent levy with a copper pickaxe digs a 10-tile tunnel and picks up the ore; lays platforms across a 6-tile gap; builds a room (blocks, walls, door, torch, table, chair, bed) that vanilla's housing
	/// check accepts and sets its spawn; loots a chest; places a work bench and crafts a Wooden Sword, places a Heavy Work Bench and crafts and places a Boulder; buys a Minishark from an Arms Dealer with its
	/// own coins; drinks an Ironskin Potion; drinks a Wormhole Potion to a second agent levy; throws Dynamite at a Target Dummy; fails on Hellstone with a copper pickaxe naming the pick power; and a normal levy
	/// still refuses a pickaxe. Each result line is the action's own Reason (what an agent reads).
	/// </summary>
	public partial class AgentBodyLab : ModSystem
	{
		private static bool _armed, _done; private static int _calls, _pass, _fail; private static Mod _mod;
		private const int X0 = 2200, Y0 = 330;
		private static NPC _keeper, _dummy; private static Vector2 _keeperAt, _dummyAt;
		public static int DummyHits; public static long DummyDamage; public static bool Watch;

		public override void OnWorldLoad()
		{
			if (!Main.dedServ || Environment.GetEnvironmentVariable("LEVY_AGENTBODY_LAB") != "1") return;
			_mod = Mod; _armed = true; _done = false; _calls = 0; _pass = _fail = 0;
			Main.OnTickForThirdPartySoftwareOnly += Drive;
		}
		public override void OnWorldUnload() { try { Main.OnTickForThirdPartySoftwareOnly -= Drive; } catch { } _armed = false; }

		private static void Drive()
		{
			if (!_armed || _done || ++_calls < 8) return;
			_done = true;
			try { Run(); }
			catch (Exception e) { Check("driver threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim(), false); }
			_mod.Logger.Info($"[AgentBody] self-check pass={_pass} fail={_fail}");
		}

		private static void Check(string name, bool ok) { if (ok) _pass++; else _fail++; _mod.Logger.Info($"[AgentBody] {(ok ? "PASS" : "FAIL")} {name}"); }
		private static void Note(string s) => _mod.Logger.Info("[AgentBody] OBSERVED " + s);

		public override void PostUpdatePlayers() { if (_running && Main.player[0] != null) Main.player[0].active = true; }
		public override void PreUpdateNPCs() { if (!_running) return; Pin(); }
		private static bool _running;
		private static Vector2 _cmdAt = new Vector2((X0 - 20) * 16, (Y0 - 3) * 16);

		private static void KeepCommander()
		{
			Player p = Main.player[0];
			// the agent link's self-stepper (agent mode on) parks a Spectator stand-in in slot 0 while the world idles; this lab's commander is a plain player
			{ int sb = ModContent.BuffType<global::Levy.Content.Buffs.SpectatorBuff>(); if (p.HasBuff(sb)) p.ClearBuff(sb); }
			p.active = true; p.dead = false; p.name = "AgentLabCmd"; p.difficulty = PlayerDifficultyID.SoftCore;
			p.statLifeMax = p.statLifeMax2 = 500; p.statLife = 500;
			p.position = _cmdAt; p.velocity = Vector2.Zero;
		}

		private static void Pin()
		{
			if (_keeper != null && _keeper.active) { _keeper.position = _keeperAt; _keeper.velocity = Vector2.Zero; }
			if (_dummy != null && _dummy.active) { _dummy.position = _dummyAt; _dummy.velocity = Vector2.Zero; }
		}

		private static void Step(int n)
		{
			for (int i = 0; i < n; i++)
			{
				KeepCommander(); WorldStep.Update();
				for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (m.active && m != _dummy && m != _keeper && m.type != NPCID.TargetDummy && WorldStep.IsNaturalHostile(m)) m.active = false; }
			}
		}

		private static AgentActionResult Wait(IAgentBody b, AgentActionResult started, int max)
		{
			if (started == null) return AgentActionResult.Fail("null start");
			if (!started.Ok) return started;
			int t = 0;
			while (b.IsBusy && t < max) { Step(1); t++; }
			if (b.IsBusy) { string a = b.CurrentAction; b.Cancel(); return AgentActionResult.Fail("lab wait ran out after " + t + " ticks in " + a); }
			return b.LastResult ?? AgentActionResult.Fail("no result");
		}

		private static void SetTile(int x, int y, int type) { var t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = (ushort)type; t.BlockType = BlockType.Solid; WorldGen.SquareTileFrame(x, y, true); }

		private static void Arena()
		{
			for (int x = X0 - 30; x <= X0 + 170; x++)
			{
				for (int y = Y0 - 60; y < Y0; y++) Main.tile[x, y].ClearEverything();
				for (int y = Y0; y < Y0 + 4; y++) SetTile(x, y, TileID.GrayBrick);
			}
			// 1. a rock face with ore to tunnel through: x0+6..x0+20, rows y0-7..y0-1
			for (int x = X0 + 6; x <= X0 + 20; x++) for (int y = Y0 - 7; y < Y0; y++) SetTile(x, y, TileID.Stone);
			foreach (var p in new[] { new Point(X0 + 8, Y0 - 2), new Point(X0 + 11, Y0 - 1), new Point(X0 + 14, Y0 - 3), new Point(X0 + 15, Y0 - 2) }) SetTile(p.X, p.Y, TileID.Copper);
			// 2. a pit six tiles wide: x0+30..x0+35, twenty deep
			for (int x = X0 + 30; x <= X0 + 35; x++) for (int y = Y0; y < Y0 + 24; y++) Main.tile[x, y].ClearEverything();
			for (int x = X0 + 29; x <= X0 + 36; x++) SetTile(x, Y0 + 24, TileID.GrayBrick);
			// 9. hellstone on the floor
			SetTile(X0 + 110, Y0 - 1, TileID.Hellstone);
			for (int x = X0 - 30; x <= X0 + 170; x++) for (int y = Y0 - 62; y < Y0 + 26; y++) WorldGen.SquareTileFrame(x, y, true);
		}

		private static bool Spec0() => global::Levy.Common.Potions.SpectatorPlayer.IsSpectator(Main.player[0]);
		private static Item Make(int type, int stack = 1) { var it = new Item(); it.SetDefaults(type); it.stack = Math.Min(stack, it.maxStack); return it; }

		private static SoldierRecord MakeAgent(string name, Vector2 at)
		{
			var rec = new SoldierRecord
			{
				Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = true, Name = name,
				CommanderName = "AgentLabCmd", CommanderIndex = 0, LifeCrystals = LevyConstants.MaxLifeCrystals, HomeBarracksId = -1, StoodDown = false,
			};
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana;
			rec.Order = SoldierOrder.Hold; rec.HoldPos = at;
			AgentBodySystem.MakeAgent(rec);
			RosterSystem.Instance.Regulars.Add(rec);
			int b = RosterSystem.Instance.SpawnBody(rec, at);
			if (b >= 0 && rec.HasBody) Main.npc[b].Bottom = at;
			return rec;
		}

		private static Vector2 Feet(int x) => new Vector2(x * 16 + 8, Y0 * 16);
		private static string R(AgentActionResult r) => r == null ? "null" : r.ToString();

		private static void Run()
		{
			_running = true;
			try { RunInner(); }
			finally { _running = false; }
		}

		private static void RunInner()
		{
			Main.player[0] = Main.player[0] ?? new Player();
			KeepCommander();
			Check("the master switch is on (LEVY_AGENTMODE=1)", AgentSwitch.Master);
			Arena();
			Step(5);
			var recA = MakeAgent("Pvt. Agent A", Feet(X0 + 2));
			Step(10);
			IAgentBody a = AgentBodies.Get(recA.Id);
			Check("an agent levy has a body through AgentBodies.Get", a != null && recA.HasBody);
			if (a == null || !recA.HasBody) return;
			var bag = a.Bag;
			bag[0] = Make(ItemID.CopperPickaxe);
			bag[1] = Make(ItemID.WoodPlatform, 50);
			bag[2] = Make(ItemID.Wood, 200);
			bag[3] = Make(ItemID.WoodWall, 99);
			bag[4] = Make(ItemID.WoodenDoor, 2);
			bag[5] = Make(ItemID.Torch, 10);
			bag[6] = Make(ItemID.WoodenTable);
			bag[7] = Make(ItemID.WoodenChair);
			bag[8] = Make(ItemID.Bed);
			bag[9] = Make(ItemID.IronskinPotion, 2);
			bag[10] = Make(ItemID.WormholePotion, 2);
			bag[11] = Make(ItemID.Dynamite, 3);
			bag[12] = Make(ItemID.StoneBlock, 30);
			bag[13] = Make(ItemID.HeavyWorkBench);
			bag[50] = Make(ItemID.GoldCoin, 40);

			// ---- 0. save and load keep the bag ----
			{
				var tag = recA.Save(); var back = SoldierRecord.Load(tag);
				Check("the agent's bag, flag and coins survive Save/Load", back.AgentMode && back.Agent != null && back.Agent.Inventory[0].type == ItemID.CopperPickaxe && back.Agent.Inventory[11].stack == 3 && back.Agent.CoinValue() == 400000);
				var plain = new SoldierRecord { Id = 999, Name = "Pvt. Plain" };
				var pt = plain.Save();
				Check("an ordinary levy's record saves no agent keys", !pt.ContainsKey("agentMode") && !pt.ContainsKey("agent"));
			}

			// ---- 1. a 10-tile tunnel with ore ----
			{
				int ore0 = CountType(bag, ItemID.CopperOre), stone0 = CountType(bag, ItemID.StoneBlock);
				var r = Wait(a, ((AgentBody)a).DigTo(new Point(X0 + 22, Y0 - 1)), 60 * 240);
				int cleared = 0; for (int x = X0 + 6; x <= X0 + 20; x++) if (!Main.tile[x, Y0 - 1].HasTile && !Main.tile[x, Y0 - 2].HasTile) cleared++;
				int ore = CountType(bag, ItemID.CopperOre) - ore0, stone = CountType(bag, ItemID.StoneBlock) - stone0;
				Note($"tunnel: {R(r)} | columns cleared {cleared}, ore picked up {ore}, stone picked up {stone}, ItemCheck swings {MineAction.ItemCheckSwings}, fallback swings {MineAction.FallbackSwings}, body at {a.FeetTile}; notes: {string.Join("; ", MineAction.Notes)}");
				Check($"the agent digs a 10-tile tunnel through stone with a copper pickaxe ({cleared} columns open)", r.Ok && cleared >= 10);
				Check($"it picks up the copper ore it mined ({ore} ore, {stone} stone)", ore >= 3 && stone > 0);
				Check("its swings went through vanilla's own item use (Player.ItemCheck), not the fallback", MineAction.ItemCheckSwings > 0 && MineAction.FallbackSwings == 0);
			}

			// ---- 2. bridge a 6-tile gap ----
			{
				var g = Wait(a, a.GoTo(new Point(X0 + 28, Y0 - 1), true), 60 * 60);
				Note("walk to the gap: " + R(g));
				var r = Wait(a, ((AgentBody)a).BridgeTo(new Point(X0 + 38, Y0 - 1)), 60 * 120);
				int plats = 0; for (int x = X0 + 30; x <= X0 + 35; x++) if (Main.tile[x, Y0].HasTile && TileID.Sets.Platforms[Main.tile[x, Y0].TileType]) plats++;
				Note($"bridge: {R(r)} | platforms in the gap {plats}/6, body at {a.FeetTile}");
				Check($"it lays platforms across a 6-tile gap and crosses ({plats} platforms, body at x={a.FeetTile.X})", r.Ok && plats == 6 && a.FeetTile.X >= X0 + 37);
			}

			// ---- 3. a room vanilla's housing check accepts ----
			{
				int L = X0 + 50, Rr = X0 + 63, top = Y0 - 5;
				var g = Wait(a, a.GoTo(new Point(X0 + 56, Y0 - 1), true), 60 * 60);
				Note("walk to the plot: " + R(g));
				var fails = new List<string>(); int placed = 0;
				void P(int x, int y, int type) { var r = Wait(a, a.Place(new Point(x, y), type), 60 * 30); if (r.Ok) placed++; else if (fails.Count < 8) fails.Add($"({x},{y}) {Lang.GetItemNameValue(type)}: {r.Reason}"); }
				for (int y = Y0 - 1; y > top; y--) for (int x = L + 1; x < Rr; x++) P(x, y, ItemID.WoodWall);
				for (int y = Y0 - 4; y >= top; y--) P(Rr, y, ItemID.Wood);
				for (int y = Y0 - 4; y >= top; y--) P(L, y, ItemID.Wood);
				for (int x = L + 1; x < Rr; x++) P(x, top, ItemID.Wood);
				P(L, Y0 - 2, ItemID.WoodenDoor);
				P(Rr, Y0 - 2, ItemID.WoodenDoor); // a door each side: the strip goes on east of the house
				P(X0 + 53, Y0 - 1, ItemID.WoodenTable);
				P(X0 + 55, Y0 - 1, ItemID.WoodenChair);
				P(X0 + 56, Y0 - 3, ItemID.Torch);
				bool room = WorldGen.StartRoomCheck(X0 + 57, Y0 - 2);
				bool needs = room && WorldGen.RoomNeeds(NPCID.Guide);
				string flags = string.Join(" ", new[] { "roomChair", "roomTable", "roomTorch", "roomDoor" }.Select(f => f + "=" + typeof(WorldGen).GetField(f, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null)));
				string row(int y) { var sb = new System.Text.StringBuilder(); for (int x = L; x <= Rr; x++) { var t = Main.tile[x, y]; sb.Append(t.HasTile ? t.TileType.ToString() : ".").Append(t.WallType > 0 ? "w" : "").Append(' '); } return sb.ToString(); }
				Note($"room rows: y-1: {row(Y0 - 1)} | y-2: {row(Y0 - 2)} | y-3: {row(Y0 - 3)}");
				Note("room flags: " + flags + " failure=" + WorldGen.roomCheckFailureReason);
				Note($"room: {placed} placements, failures: {(fails.Count == 0 ? "none" : string.Join(" | ", fails))}; StartRoomCheck={room} RoomNeeds(Guide)={needs} canSpawn={WorldGen.canSpawn}");
				Check($"it builds a 14x6 room (blocks, walls, door, table, chair, torch) that vanilla's housing check accepts ({placed} placements)", room && needs);
				var bedR = Wait(a, a.Place(new Point(X0 + 59, Y0 - 1), ItemID.Bed), 60 * 30);
				Note("bed: " + R(bedR));
				var inv = recA.Agent;
				Check($"placing a bed in the house sets the agent's spawn point ({inv.SpawnX},{inv.SpawnY})", bedR.Ok && inv.SpawnX >= 0 && Player.CheckSpawn(inv.SpawnX, inv.SpawnY));
			}

			// ---- 4. a chest ----
			{
				int cx = X0 + 72;
				int ci = WorldGen.PlaceChest(cx, Y0 - 1, TileID.Containers, false, 0);
				if (ci < 0) ci = Chest.FindChest(cx, Y0 - 2);
				Check("the lab placed a chest", ci >= 0);
				if (ci >= 0)
				{
					Main.chest[ci].item[0] = Make(ItemID.IronBar, 25);
					Main.chest[ci].item[1] = Make(ItemID.BandofRegeneration);
					var r1 = Wait(a, a.TakeFromChest(ci, 0, 25), 60 * 60);
					var r2 = Wait(a, a.TakeFromChest(ci, 1, 1), 60 * 10);
					int put = Array.FindIndex(bag, it => it.type == ItemID.IronBar);
					var r3 = put >= 0 ? Wait(a, a.PutInChest(ci, put), 60 * 10) : AgentActionResult.Fail("no bars to put");
					Note($"chest {ci}: take bars: {R(r1)} | take band: {R(r2)} | put bars back: {R(r3)}");
					bool inChest = Main.chest[ci].item.Any(it => it != null && it.type == ItemID.IronBar);
					Check("it walks to a chest, opens it and takes the loot into its bag", r1.Ok && r2.Ok && CountType(bag, ItemID.BandofRegeneration) == 1);
					Check("it puts a bag stack into the chest", r3.Ok && inChest);
					// a chest another agent holds is waited for (a short queue), then opened; held too long it ends in a failure that names the holder
					a.CloseChest(); AgentBodySystem.ChestLocks[ci] = 424242;
					var st4 = a.OpenChest(ci);
					for (int i = 0; i < 60; i++) Step(1);
					bool stillWaiting = a.IsBusy && st4.Ok;
					AgentBodySystem.ChestLocks.Remove(ci);
					var r4 = Wait(a, st4, 60 * 5);
					Check("a chest in use by another agent is waited for, not refused (" + r4.Reason + ")", stillWaiting && r4.Ok && r4.Reason.Contains("waited"));
					a.CloseChest(); AgentBodySystem.ChestLocks[ci] = 424242;
					var r5 = Wait(a, a.OpenChest(ci), 60 * 30);
					AgentBodySystem.ChestLocks.Remove(ci);
					Check("a chest that stays in use ends the open with a reason after the wait (" + r5.Reason + ")", !r5.Ok && r5.Reason.Contains("stayed in use"));
				}
			}

			// ---- 5. craft a Wooden Sword at a work bench it placed; a Boulder at a Heavy Work Bench ----
			{
				bag[14] = Make(ItemID.WorkBench);
				var pb = Wait(a, a.Place(new Point(X0 + 80, Y0 - 1), ItemID.WorkBench), 60 * 30);
				int ws = RecipeFor(ItemID.WoodenSword);
				var g = Wait(a, a.GoNear(new Point(X0 + 80, Y0 - 1), 2), 60 * 30);
				var r = ws >= 0 ? Wait(a, a.Craft(ws, 1), 60) : AgentActionResult.Fail("no Wooden Sword recipe");
				Note($"work bench: {R(pb)} | near: {R(g)} | craft: {R(r)}");
				Check("it places a work bench and crafts a Wooden Sword there from its own wood", r.Ok && CountType(bag, ItemID.WoodenSword) == 1);
				// away from the bench: refused with the station named
				var away = Wait(a, a.GoTo(new Point(X0 + 92, Y0 - 1), true), 60 * 30);
				var r2 = ws >= 0 ? Wait(a, a.Craft(ws, 1), 60) : AgentActionResult.Fail("-");
				Check("away from a work bench the craft is refused naming the station (" + r2.Reason + ")", !r2.Ok && r2.Reason.Contains("Work Bench"));
				var ph = Wait(a, a.Place(new Point(X0 + 86, Y0 - 1), ItemID.HeavyWorkBench), 60 * 30);
				int bo = RecipeFor(ItemID.Boulder);
				var gn = Wait(a, a.GoNear(new Point(X0 + 86, Y0 - 1), 2), 60 * 30);
				var rb = bo >= 0 ? Wait(a, a.Craft(bo, 1), 60) : AgentActionResult.Fail("no Boulder recipe");
				Note($"heavy work bench: {R(ph)} | craft boulder: {R(rb)}");
				Check("it places a Heavy Work Bench and crafts a Boulder from stone", rb.Ok && CountType(bag, ItemID.Boulder) >= 1);
				var pbo = Wait(a, a.Place(new Point(X0 + 96, Y0 - 1), ItemID.Boulder), 60 * 30);
				bool boulder = false; for (int x = X0 + 94; x <= X0 + 98; x++) for (int y = Y0 - 3; y < Y0; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Boulder) boulder = true;
				Note("boulder placed: " + R(pbo) + " tile present=" + boulder);
				Check("it places the Boulder", pbo.Ok && boulder);
			}

			// ---- 6. buy a Minishark from an Arms Dealer ----
			{
				_keeperAt = new Vector2((X0 + 104) * 16, (Y0 - 3) * 16);
				int ki = NPC.NewNPC(NPC.GetSource_None(), (int)_keeperAt.X, (int)_keeperAt.Y + 40, NPCID.ArmsDealer);
				_keeper = ki >= 0 && ki < Main.maxNPCs ? Main.npc[ki] : null;
				Step(5);
				int slot = -1;
				if (_keeper != null) { var shop = ShopAction.ShopOf((AgentBody)a, _keeper); slot = shop.FindIndex(s => s.item.type == ItemID.Minishark); Note("Arms Dealer shop: " + string.Join(", ", shop.Where(s => !s.item.IsAir).Select(s => s.item.Name + "=" + s.price))); }
				long coins0 = a.Coins;
				var r = slot >= 0 ? Wait(a, a.Buy(_keeper.whoAmI, slot, 1), 60 * 60) : AgentActionResult.Fail("no Minishark in the shop");
				Note($"buy: {R(r)} coins {coins0} -> {a.Coins}");
				Check("it walks to an Arms Dealer and buys a Minishark with its own coins", r.Ok && CountType(bag, ItemID.Minishark) == 1 && a.Coins < coins0);
				int sb = Array.FindIndex(bag, it => it.type == ItemID.WoodenSword);
				long c1 = a.Coins;
				var rs = sb >= 0 ? Wait(a, a.Sell(_keeper.whoAmI, sb), 60 * 10) : AgentActionResult.Fail("no sword");
				Note("sell: " + R(rs));
				Check("it sells the Wooden Sword for coins", rs.Ok && a.Coins > c1);
				var eq = Wait(a, a.Equip(Array.FindIndex(bag, it => it.type == ItemID.Minishark), -1), 10);
				Note("equip: " + R(eq));
				Check("it equips the Minishark as its weapon (the combat AI's gun)", eq.Ok && recA.Gear.Weapon.type == ItemID.Minishark);
			}

			// ---- 7. Ironskin ----
			{
				var r = Wait(a, a.UseItem(9), 30);
				var n = (SoldierNPC)Main.npc[recA.BodyIndex].ModNPC;
				Step(70);
				Note($"ironskin: {R(r)} buff={n.NPC.HasBuff(BuffID.Ironskin)} defense={n.Defense}");
				Check("it drinks an Ironskin Potion from its bag and the buff is on the body", r.Ok && n.NPC.HasBuff(BuffID.Ironskin) && CountType(bag, ItemID.IronskinPotion) == 1);
			}

			// ---- 8. Wormhole to a second agent ----
			var recB = MakeAgent("Pvt. Agent B", Feet(X0 + 125));
			Step(10);
			{
				var b2 = AgentBodies.Get(recB.Id);
				var r = Wait(a, a.UseItem(10, null, recB.Id), 30);
				float d = Vector2.Distance(a.Position, b2.Position) / 16f;
				Note($"wormhole: {R(r)} distance to B {d:0.0} tiles");
				Check("a Wormhole Potion takes it to the second agent levy", r.Ok && d < 4f);
			}

			// ---- 8b. a boss bag for each agent body that fought, and opening it ----
			{
				int mode = Main.GameMode; Main.GameMode = GameModeID.Expert;
				try
				{
					int given0 = AgentBossBags.Given;
					int ks = NPC.NewNPC(NPC.GetSource_None(), (int)a.Position.X + 200, (int)a.Position.Y, NPCID.KingSlime);
					bool ksLive = ks >= 0 && ks < Main.maxNPCs && Main.npc[ks].active;
					if (ksLive) Main.npc[ks].StrikeInstantKill();
					Note($"king slime spawned={ksLive} after the kill active={(ks >= 0 && ks < Main.maxNPCs && Main.npc[ks].active)} life={(ks >= 0 && ks < Main.maxNPCs ? Main.npc[ks].life : -1)} agents A={recA.HasBody} B={recB.HasBody}");
					Step(5);
					for (int k = 0; k < Main.maxNPCs; k++) if (Main.npc[k].active && (Main.npc[k].type == NPCID.BlueSlime || Main.npc[k].type == NPCID.KingSlime)) Main.npc[k].active = false;
					int bagA = Array.FindIndex(bag, it => it.type == ItemID.KingSlimeBossBag);
					int bagB = Array.FindIndex(recB.Agent.Inventory, it => it.type == ItemID.KingSlimeBossBag);
					Note($"bags in A {CountType(bag, ItemID.KingSlimeBossBag)}, in B {CountType(recB.Agent.Inventory, ItemID.KingSlimeBossBag)}; agent records {RosterSystem.Instance.Regulars.Count(q => q.AgentMode)}");
					Note($"boss bags: expert={Main.expertMode} bagFor(KS)={AgentBossBags.BagFor(NPCID.KingSlime)} ks={ks} given {AgentBossBags.Given - given0} (A slot {bagA}, B slot {bagB})");
					Check("each agent body that fought a boss gets its own treasure bag (Expert)", bagA >= 0 && bagB >= 0 && CountType(bag, ItemID.KingSlimeBossBag) == 1 && CountType(recB.Agent.Inventory, ItemID.KingSlimeBossBag) == 1);
					int gel0 = CountType(bag, ItemID.RoyalGel);
					var r = bagA >= 0 ? Wait(a, a.UseItem(bagA), 30) : AgentActionResult.Fail("no bag");
					Step(30);
					var near = Main.item.Where(q => q.active && Vector2.Distance(q.Center, a.Position) < 30 * 16).Select(q => $"{q.Name}x{q.stack}@{(int)(Vector2.Distance(q.Center, a.Position) / 16)}t grab={q.noGrabDelay}");
					Note($"items near after opening: {string.Join(", ", near)} | bag: {string.Join(", ", bag.Where(q => !q.IsAir).Select(q => q.Name + "x" + q.stack))}");
					Note($"open bag: {R(r)} | Royal Gel {gel0} -> {CountType(bag, ItemID.RoyalGel)}, bag left {CountType(bag, ItemID.KingSlimeBossBag)}");
					Check("it opens the bag and picks up what it held (Royal Gel)", r.Ok && CountType(bag, ItemID.RoyalGel) > gel0 && CountType(bag, ItemID.KingSlimeBossBag) == 0);
				}
				finally { Main.GameMode = mode; }
			}

			// ---- 9. Hellstone with a copper pickaxe ----
			{
				var r = Wait(a, a.Mine(new Point(X0 + 110, Y0 - 1)), 60);
				Note("hellstone: " + R(r));
				Check("mining Hellstone with a copper pickaxe fails naming the pick power needed (" + r.Reason + ")", !r.Ok && r.Reason.Contains("65") && Main.tile[X0 + 110, Y0 - 1].HasTile);
			}

			Tooling(a, recA, bag);

			// ---- 10. Dynamite at a Target Dummy ----
			{
				// the agent places a Target Dummy itself; its tile entity makes the dummy NPC once a PLAYER is within 100 tiles (a vanilla rule that reads players only), so the stand-in commander comes along
				_cmdAt = new Vector2((X0 + 110) * 16, (Y0 - 3) * 16);
				bag[15] = Make(ItemID.TargetDummy);
				var pd = Wait(a, a.Place(new Point(X0 + 140, Y0 - 1), ItemID.TargetDummy), 60 * 40);
				Step(30);
				_dummy = Main.npc.FirstOrDefault(m => m.active && m.type == NPCID.TargetDummy);
				if (_dummy != null) _dummyAt = _dummy.position;
				var tes = TileEntity.ByID.Values.OfType<Terraria.GameContent.Tile_Entities.TETrainingDummy>().ToList();
				Note("target dummy placed: " + R(pd) + " npc=" + (_dummy != null) + " TEs=" + string.Join(",", tes.Select(te => $"({te.Position.X},{te.Position.Y}) npc={te.npc}")) + $" tile={Main.tile[X0 + 140, Y0 - 1].TileType} cmd={Main.player[0].active}@{Main.player[0].Center / 16}");
				var g = Wait(a, a.GoTo(new Point(X0 + 128, Y0 - 1), true), 60 * 30);
				int bricks0 = Bricks(X0 + 132, X0 + 148);
				int life0 = Main.npc[recA.BodyIndex].life; long self0 = AgentShotTag.SelfHits;
				DummyHits = 0; DummyDamage = 0; Watch = true;
				var r = Wait(a, a.UseItem(11, new Vector2((X0 + 137) * 16, (Y0 - 1) * 16)), 60); // a short lob: dynamite rolls on after it lands
				var dyn = Main.projectile.Where(q => q.active && q.type == ProjectileID.Dynamite).ToList();
				var tr = new List<string>();
				for (int k = 0; k < 330; k++) { Step(1); if (k % 30 == 0) tr.Add(string.Join(",", dyn.Select(q => $"{(q.active ? "on" : "off")}@({q.Center.X / 16:0},{q.Center.Y / 16:0}) tl={q.timeLeft}"))); }
				Note("dynamite flight: " + string.Join(" | ", tr) + " kills: " + string.Join(" | ", AgentShotTag.KillTrace));
				Watch = false;
				int bricks1 = Bricks(X0 + 132, X0 + 148);
				int life1 = recA.HasBody ? Main.npc[recA.BodyIndex].life : 0;
				Note($"dynamite: walk {R(g)} | throw {R(r)} | dummy hits {DummyHits} damage {DummyDamage} | floor bricks near the dummy {bricks0} -> {bricks1} | commander spectator={Spec0()} | damage passes {AgentBodySystem.AgentDamagePasses} with dummies {AgentBodySystem.AgentDummyPasses} dummy friendly={_dummy?.friendly} dontTakeDamage={_dummy?.dontTakeDamage} immortal={_dummy?.immortal} at ({_dummy?.Center.X / 16:0},{_dummy?.Center.Y / 16:0}) | self-hits {AgentShotTag.SelfHits - self0} (body life {life0} -> {life1}, dead={recA.Dead})");
				// a stick dropped at its own feet: the thrower is in the blast (a player's rule)
				for (int y = Y0 - 4; y < Y0; y++) SetTile(X0 + 123, y, TileID.Stone); // a rock face one step ahead: the stick bounces back to its feet
				var g2 = Wait(a, a.GoTo(new Point(X0 + 120, Y0 - 1), true), 60 * 30);
				int lifeA = Main.npc[recA.BodyIndex].life; long selfB = AgentShotTag.SelfHits;
				var r2 = Wait(a, a.UseItem(11, new Vector2((X0 + 125) * 16, (Y0 - 2) * 16)), 60);
				Step(330);
				int lifeA2 = recA.HasBody ? Main.npc[recA.BodyIndex].life : 0;
				Note($"dynamite at its own feet: {R(r2)} | kills {string.Join(" | ", AgentShotTag.KillTrace)} | body at {a.FeetTile} | self-hits {AgentShotTag.SelfHits - selfB}, life {lifeA} -> {lifeA2} dead={recA.Dead}");
				Check("its own blast hurts the thrower standing in it (a player's rule)", AgentShotTag.SelfHits > selfB && (lifeA2 < lifeA || recA.Dead));
				Check("it throws Dynamite at a Target Dummy and the blast hits it", r.Ok && DummyHits > 0);
				Check("its own Dynamite breaks blocks as a player's does", bricks1 < bricks0);
			}

			// ---- 10b. more of a player's kit: Recall to the bed, rope and climbing it, crystals, armor, the Nurse, bag housekeeping, a hammer on a wall ----
			{
				var ab = (AgentBody)a;
				bag[16] = Make(ItemID.RecallPotion); bag[17] = Make(ItemID.Rope, 30); bag[18] = Make(ItemID.ManaCrystal); bag[19] = Make(ItemID.LifeCrystal);
				bag[20] = Make(ItemID.CopperHelmet); bag[21] = Make(ItemID.WoodenHammer);
				var rr = Wait(a, a.UseItem(16), 30);
				Note($"recall: {R(rr)} body at {a.FeetTile} (bed spawn {recA.Agent.SpawnX},{recA.Agent.SpawnY})");
				Check("a Recall Potion takes it to its bed", rr.Ok && Math.Abs(a.FeetTile.X - recA.Agent.SpawnX) <= 2);
				// a rope from a beam, placed down to the floor, then climbed
				int rx = X0 + 44;
				SetTile(rx, Y0 - 12, TileID.Stone);
				var gw = Wait(a, a.GoTo(new Point(rx - 2, Y0 - 1), true), 60 * 30);
				int ropes = 0; string ropeWhy = "";
				for (int k = 0; k < 14 && !(Main.tile[rx, Y0 - 1].HasTile && Main.tileRope[Main.tile[rx, Y0 - 1].TileType]); k++)
				{
					int ty = Y0 - 11; while (ty < Y0 - 1 && Main.tile[rx, ty].HasTile && Main.tileRope[Main.tile[rx, ty].TileType]) ty++;
					var rp = Wait(a, a.Place(new Point(rx, ty), ItemID.Rope), 60 * 20);
					if (rp.Ok) ropes++; else { ropeWhy = rp.Reason; break; }
				}
				Note($"rope: walk {R(gw)}, {ropes} placed {ropeWhy}");
				var gr = Wait(a, a.GoTo(new Point(rx, Y0 - 1), true), 60 * 30);
				int y0 = a.FeetTile.Y;
				var cl = Wait(a, ab.ClimbRope(-7), 60 * 20);
				int y1 = a.FeetTile.Y;
				Note($"climb: at rope {R(gr)} | {R(cl)} feet y {y0} -> {y1}");
				Check($"it hangs a rope and climbs it ({y0 - y1} tiles up)", ropes >= 8 && cl.Ok && y0 - y1 >= 5);
				Step(90); // down again (lets go: falls to the floor)
				int mana0 = recA.MaxMana;
				var mc = Wait(a, a.UseItem(18), 30);
				var lc = Wait(a, a.UseItem(19), 30);
				Note($"crystals: mana {R(mc)} ({mana0} -> {recA.MaxMana}) | life {R(lc)}");
				Check("a Mana Crystal raises its mana; a Life Crystal past the maximum is refused with the reason", mc.Ok && recA.MaxMana > mana0 && !lc.Ok && lc.Reason.Contains("maximum"));
				var n = (SoldierNPC)Main.npc[recA.BodyIndex].ModNPC;
				Step(70); int def0 = n.Defense;
				var eq = Wait(a, a.Equip(20, -9), 10);
				Step(70);
				Note($"armor: {R(eq)} defense {def0} -> {n.Defense}");
				Check("it puts on a Copper Helmet from its bag (the body's defense rises)", eq.Ok && recA.Gear.Head.type == ItemID.CopperHelmet && n.Defense > def0);
				// loadouts: loadout 1 starts empty, so switching takes the helmet off; switching back puts it on
				var lo1 = Wait(a, ab.Inventory("loadout", 1), 5); bool off = recA.Gear.Head.IsAir;
				var lo0 = Wait(a, ab.Inventory("loadout", 0), 5); bool on = recA.Gear.Head.type == ItemID.CopperHelmet;
				Note($"loadouts: {R(lo1)} helmet off={off} | {R(lo0)} helmet back={on}");
				Check("the three equipment loadouts swap its armor", lo1.Ok && lo0.Ok && off && on);
				// the Nurse
				int nu = NPC.NewNPC(NPC.GetSource_None(), (int)a.Position.X + 64, (int)a.Position.Y + 20, NPCID.Nurse);
				Step(2);
				n.NPC.life = Math.Max(1, n.NPC.lifeMax / 2); long c0 = a.Coins; int l0 = n.NPC.life;
				var heal = nu >= 0 && nu < Main.maxNPCs ? Wait(a, ab.Service(nu, "heal"), 60 * 20) : AgentActionResult.Fail("no nurse");
				Note($"nurse: {R(heal)} life {l0} -> {n.NPC.life}, coins {c0} -> {a.Coins}");
				Check("the Nurse heals it for its own coins", heal.Ok && n.NPC.life == n.NPC.lifeMax && a.Coins < c0);
				if (nu >= 0 && nu < Main.maxNPCs) Main.npc[nu].active = false;
				// bag housekeeping
				var fav = Wait(a, ab.Inventory("favorite", 0), 5);
				var tr = Wait(a, ab.Inventory("trash", 0), 5);
				int st = Array.FindIndex(bag, it => it.type == ItemID.StoneBlock);
				var tr2 = st >= 0 ? Wait(a, ab.Inventory("trash", st), 5) : AgentActionResult.Fail("no stone");
				var so = Wait(a, ab.Inventory("sort"), 5);
				Note($"bag ops: favourite {R(fav)} | trash favourite {R(tr)} | trash stone {R(tr2)} | sort {R(so)}");
				Check("bag housekeeping: a favourite is kept from the trash, other stacks can be trashed, the bag sorts", fav.Ok && !tr.Ok && tr2.Ok && so.Ok && CountType(bag, ItemID.CopperPickaxe) == 1 && CountType(bag, ItemID.StoneBlock) == 0);
				// its own Piggy Bank: a bank of its own, kept with its record
				bag[23] = Make(ItemID.PiggyBank);
				var pf = Wait(a, a.Place(new Point(X0 + 40, Y0 - 1), ItemID.PiggyBank), 60 * 20); // on the floor: vanilla wants it on a table
				Note("piggy bank on the floor: " + R(pf));
				Check("a Piggy Bank on bare floor is refused, naming the table it needs (" + pf.Reason + ")", !pf.Ok && pf.Reason.Contains("table"));
				var pp = Wait(a, a.Place(new Point(X0 + 80, Y0 - 2), ItemID.PiggyBank), 60 * 40); // on the work bench it placed earlier
				int gs = Array.FindIndex(bag, it => it.type == ItemID.Wood);
				var pb2 = gs >= 0 ? Wait(a, a.PutInChest(-2, gs), 60 * 20) : AgentActionResult.Fail("no wood");
				var tb = Wait(a, a.TakeFromChest(-2, 0, 10), 60 * 20);
				Note($"piggy bank: place {R(pp)} | put {R(pb2)} | take 10 back {R(tb)} | in the bank {recA.Agent.Bank[0].Name}x{recA.Agent.Bank[0].stack}");
				Check("it keeps items in its own Piggy Bank and takes them back", pb2.Ok && tb.Ok && recA.Agent.Bank[0].type == ItemID.Wood && CountType(bag, ItemID.Wood) == 10);
				// the housing query, and a buff station used by a right-click
				var hq = Wait(a, ab.HousingQuery(new Point(X0 + 57, Y0 - 2)), 5);
				Note("housing query: " + R(hq));
				Check("the housing query says the house is valid", hq.Ok);
				bag[22] = Make(ItemID.CrystalBall);
				var pc = Wait(a, a.Place(new Point(X0 + 46, Y0 - 1), ItemID.CrystalBall), 60 * 20);
				var ic = Wait(a, ab.Interact(new Point(X0 + 46, Y0 - 1)), 60 * 20);
				Step(70);
				Note($"crystal ball: place {R(pc)} | use {R(ic)} | buff on body={n.NPC.HasBuff(BuffID.Clairvoyance)}");
				Check("it right-clicks a Crystal Ball and the buff lands on the body", ic.Ok && n.NPC.HasBuff(BuffID.Clairvoyance));
				// a hammer takes down a background wall of the house
				var gh = Wait(a, a.GoTo(new Point(X0 + 57, Y0 - 1), true), 60 * 30);
				var mw = Wait(a, a.Mine(new Point(X0 + 57, Y0 - 3), true), 60 * 30);
				int wallItems = CountType(bag, ItemID.WoodWall);
				Note($"wall: walk {R(gh)} | {R(mw)} wall left={Main.tile[X0 + 57, Y0 - 3].WallType} wood walls in bag {wallItems}");
				Check("a hammer takes down a background wall", mw.Ok && Main.tile[X0 + 57, Y0 - 3].WallType == 0);
				var mc2 = Wait(a, a.Mine(new Point(X0 + 55, Y0 - 1)), 60 * 30);
				var mb2 = Wait(a, a.Mine(new Point(X0 + 59, Y0 - 1)), 60 * 30); // a bed counts as a chair in 1.4
				Note("bed mined: " + R(mb2));
				var hq2 = Wait(a, ab.HousingQuery(new Point(X0 + 57, Y0 - 2)), 5);
				Note("chair mined: " + R(mc2) + " | housing query after: " + R(hq2));
				Check("with the chair mined the housing query names what is missing (" + hq2.Reason + ")", mc2.Ok && !hq2.Ok && hq2.Reason.Contains("chair"));
			}

			// ---- 11. a normal levy is unchanged ----
			{
				var plain = new SoldierRecord { Id = RosterSystem.Instance.NextId++, Name = "Pvt. Plain", CommanderName = "AgentLabCmd" };
				RosterSystem.Instance.Regulars.Add(plain);
				Check("a normal levy has no agent body (AgentBodies.Get is null)", AgentBodies.Get(plain.Id) == null);
				Check("a normal levy still refuses a pickaxe as a weapon", !plain.Gear.CanHold(SoldierGear.SlotWeapon, Make(ItemID.CopperPickaxe)) && !WeaponClassifier.IsIssuableWeapon(Make(ItemID.CopperPickaxe)));
				Check("WorldAlter refuses tools to a normal levy", !WorldAlter.AgentMayUse(plain, Make(ItemID.CopperPickaxe)) && WorldAlter.AgentMayUse(recA, Make(ItemID.CopperPickaxe)));
				RosterSystem.Instance.Regulars.Remove(plain);
			}

			// ---- 12. death drops half its coins (softcore) ----
			{
				var b2 = AgentBodies.Get(recB.Id);
				recB.Agent.Inventory[50] = Make(ItemID.GoldCoin, 4);
				long before = recB.Agent.CoinValue(); long drops0 = AgentBodySystem.DeathDrops;
				var nb = Main.npc[recB.BodyIndex];
				nb.StrikeInstantKill();
				Step(2);
				Note($"death: coins {before} -> {recB.Agent.CoinValue()}, dropped {AgentBodySystem.DeathDrops - drops0}");
				Check("a softcore agent death drops half its coins where it fell", recB.Agent.CoinValue() == before / 2 && AgentBodySystem.DeathDrops - drops0 == before / 2);
			}
			Tooling2(a, recA, bag); // last: its scenes rebuild the ground east of the arena
			Note("use trace: " + string.Join(" | ", UseItemAction.Trace));
			Note("history A: " + string.Join(" || ", ((AgentBody)a).History));
		}

		private static int Bricks(int x0, int x1) { int n = 0; for (int x = x0; x <= x1; x++) for (int y = Y0 - 3; y < Y0 + 3; y++) if (Main.tile[x, y].HasTile) n++; return n; }
		private static int CountType(Item[] bag, int type) { int n = 0; foreach (var it in bag) if (it != null && !it.IsAir && it.type == type) n += it.stack; return n; }
		private static int RecipeFor(int type) { for (int i = 0; i < Recipe.numRecipes; i++) if (Main.recipe[i].createItem.type == type) return i; return -1; }
		private static IEnumerable<string> MineActionNotes() => typeof(MineAction).GetField("Notes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) is List<string> l ? l : Enumerable.Empty<string>();
	}

	/// <summary>Lab: counts the hits on the [AgentBody] lab's Target Dummy.</summary>
	public class AgentBodyLabHits : GlobalNPC
	{
		public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
		{
			if (!AgentBodyLab.Watch || npc.type != NPCID.TargetDummy) return;
			AgentBodyLab.DummyHits++; AgentBodyLab.DummyDamage += damageDone;
		}
	}
}
