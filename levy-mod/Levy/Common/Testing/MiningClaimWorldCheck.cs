using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Levy.Common.Agents.Body;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Work;
using Levy.Content.NPCs;
using Levy.Content.Tiles;
using Levy.Content.TileEntities;

namespace Levy.Common.Testing
{
	/// <summary>
	/// WORLD check "[MiningClaim]" (LEVY_SELFCHECK_WORLD=1 in the ship chain; LEVY_MININGCLAIM_LAB=1 runs it alone). Real worker levies on a Work order (agent mode OFF) in rock slabs built in the ShipWorld:
	/// recipe and saved rules; a long lit cave with ore across it (dug vs walked); unseen ore in the dark (not targeted until a Spelunker buff); real drops, pick power and the Take rule; hauling to a chest
	/// (conservation); nothing outside the claim touched; recall and back to work; the carry question in chat; no per-tick work without claims; a gap crossed only when building is allowed.
	/// Everything it places is removed again; nothing is saved.
	/// </summary>
	public class MiningClaimWorldCheck : ModSystem
	{
		private static bool _armed, _done, _running; private static int _calls, _pass, _fail;
		private static Mod _mod; private static int _savedMy;
		private const string Commander = "MiningCmd";
		private static int Y0 => Math.Min(520, Main.maxTilesY - 260);
		private static readonly List<(int x0, int y0, int x1, int y1)> Touched = new();
		private static readonly List<SoldierRecord> Recs = new();

		public override void OnWorldLoad()
		{
			if (!Main.dedServ) return;
			bool lab = Environment.GetEnvironmentVariable("LEVY_MININGCLAIM_LAB") == "1";
			bool ship = Environment.GetEnvironmentVariable("LEVY_SELFCHECK_WORLD") == "1" && Environment.GetEnvironmentVariable("LEVY_MININGCLAIM") != "0";
			if (!lab && !ship) return;
			_mod = Mod; _armed = true; _done = false; _calls = 0; _pass = _fail = 0;
			if (lab) { Main.OnTickForThirdPartySoftwareOnly += Drive; Mod.Logger.Info("[MiningClaim] lab armed"); }
		}
		public override void OnWorldUnload() { try { Main.OnTickForThirdPartySoftwareOnly -= Drive; } catch { } _armed = false; }
		public override void PostUpdatePlayers() { if (_running && Main.player[0] != null) Main.player[0].active = true; }
		public override void PreUpdateNPCs() { if (!_running) return; Main.player[0].active = true; _savedMy = Main.myPlayer; Main.myPlayer = 0; }
		public override void PostUpdateNPCs() { if (_running) Main.myPlayer = _savedMy; }

		private static void Drive()
		{
			if (!_armed || _done || !Main.dedServ) return;
			if (++_calls == 1) _mod.Logger.Info("[MiningClaim] lab ticking");
			if (_calls < 6) return;
			RunIfArmed();
			if (_done && Environment.GetEnvironmentVariable("LEVY_MECHWORLD_EXIT") == "1") Environment.Exit(0);
		}

		public static void RunIfArmed()
		{
			if (!_armed || _done || !Main.dedServ) return;
			_done = true; _running = true;
			bool sp = global::Levy.Common.Util.LevyUtil.SpEmulation; int my0 = Main.myPlayer;
			try { global::Levy.Common.Util.LevyUtil.SpEmulation = true; Run(); }
			catch (Exception e) { Check("driver threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim(), false); }
			finally
			{
				_running = false; global::Levy.Common.Util.LevyUtil.SpEmulation = sp; Main.netMode = NetmodeID.Server; Main.myPlayer = my0; WorkChat.Spy = null;
				try { Cleanup(); } catch (Exception e) { _mod.Logger.Info("[MiningClaim] cleanup threw " + e.Message); }
			}
			_mod.Logger.Info($"[MiningClaim] self-check pass={_pass} fail={_fail}");
		}

		private static void Check(string name, bool ok) { if (ok) _pass++; else _fail++; _mod.Logger.Info($"[MiningClaim] {(ok ? "PASS" : "FAIL")} {name}"); }
		private static void Note(string s) => _mod.Logger.Info("[MiningClaim] OBSERVED " + s);

		// ------------------------------------------------------------------ world building
		private static void Step(int n)
		{
			for (int i = 0; i < n; i++)
			{
				var p = Main.player[0]; p.active = true; p.dead = false; p.name = Commander; p.statLifeMax = p.statLifeMax2 = 500; p.statLife = 500; p.velocity = Vector2.Zero;
				if (_cmdAt != Vector2.Zero) p.position = _cmdAt;
				WorldStep.Update();
				for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (m.active && WorldStep.IsNaturalHostile(m)) m.active = false; }
			}
		}
		private static Vector2 _cmdAt;

		private static void Set(int x, int y, int type)
		{
			var t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = (ushort)type; t.BlockType = BlockType.Solid;
		}
		private static void Fill(int x0, int y0, int x1, int y1, int type) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) Set(x, y, type); }
		private static void Carve(int x0, int y0, int x1, int y1) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) Main.tile[x, y].ClearEverything(); }
		private static void Torch(int x, int y) { var t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = TileID.Torches; t.TileFrameX = 0; t.TileFrameY = 0; }
		private static void Finish(int x0, int y0, int x1, int y1) { for (int x = x0 - 1; x <= x1 + 1; x++) for (int y = y0 - 1; y <= y1 + 1; y++) WorldGen.SquareTileFrame(x, y, true); Touched.Add((x0, y0, x1, y1)); }
		private static Item Make(int type, int stack = 1) { var it = new Item(); it.SetDefaults(type); it.stack = stack; return it; }

		private sealed class Scene { public BarracksTE Barracks; public ArmoryTE Armory; public int Ax; public SoldierRecord Rec; public Claim Claim; }

		/// <summary>A barracks and armory standing on the floor row y0 at ax+3 and ax+7 (the chamber above them must be open).</summary>
		private static Scene Station(int ax)
		{
			var s = new Scene { Ax = ax }; int y0 = Y0;
			int barType = ModContent.TileType<BarracksTile>(), armType = ModContent.TileType<ArmoryTile>();
			WorldGen.PlaceObject(ax + 4, y0 - 1, barType, true);
			ModContent.GetInstance<BarracksTE>().Hook_AfterPlacement(ax + 3, y0 - 3, barType, 0, 1, 0);
			if (TileEntity.ByPosition.TryGetValue(new Point16(ax + 3, y0 - 3), out var e) && e is BarracksTE b) { b.TownName = "MineTown"; b.Treasury = 1_000_000; s.Barracks = b; }
			WorldGen.PlaceObject(ax + 8, y0 - 1, armType, true);
			ModContent.GetInstance<ArmoryTE>().Hook_AfterPlacement(ax + 7, y0 - 3, armType, 0, 1, 0);
			if (TileEntity.ByPosition.TryGetValue(new Point16(ax + 7, y0 - 3), out var e2) && e2 is ArmoryTE a) s.Armory = a;
			if (s.Armory != null) { for (int i = 0; i < s.Armory.Storage.Length; i++) s.Armory.Storage[i] = new Item(); s.Armory.Deposit(Make(ItemID.CopperPickaxe)); }
			return s;
		}

		private static SoldierRecord MakeWorker(Scene s, string name, int claimId = -1)
		{
			var rec = new SoldierRecord
			{
				Id = RosterSystem.Instance.NextId++, Kind = SoldierKind.Regular, Grade = Grade.Levy, Temperament = Temperament.Sellsword, Male = false, Name = name,
				CommanderName = Commander, CommanderIndex = 0, LifeCrystals = LevyConstants.MaxLifeCrystals, HomeBarracksId = s.Barracks?.ID ?? -1, StoodDown = false,
			};
			rec.CurrentHp = rec.MaxHp; rec.Mana = rec.MaxMana; rec.Order = SoldierOrder.Follow;
			RosterSystem.Instance.Regulars.Add(rec); Recs.Add(rec);
			var at = new Vector2((s.Ax + 12) * 16 + 8, Y0 * 16);
			int b = RosterSystem.Instance.SpawnBody(rec, at);
			if (b >= 0 && rec.HasBody) { Main.npc[b].Bottom = at; Main.npc[b].velocity = Vector2.Zero; }
			s.Rec = rec; return rec;
		}

		private static SoldierNPC Body(SoldierRecord r) => r.HasBody ? Main.npc[r.BodyIndex].ModNPC as SoldierNPC : null;
		private static int CountTiles(int x0, int y0, int x1, int y1, Func<Tile, bool> f) { int n = 0; for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) if (f(Main.tile[x, y])) n++; return n; }
		private static int CountType(int x0, int y0, int x1, int y1, int type) => CountTiles(x0, y0, x1, y1, t => t.HasTile && t.TileType == type);
		private static long Hash(int x0, int y0, int x1, int y1, Func<int, int, bool> skip)
		{
			long h = 17; for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { if (skip(x, y)) continue; var t = Main.tile[x, y]; h = h * 31 + (t.HasTile ? t.TileType + 1 : 0); }
			return h;
		}
		private static Claim NewClaim(int x0, int y0, int x1, int y1)
		{
			var p = Main.player[0]; p.name = Commander;
			return ClaimSystem.Create(p, x0, y0, x1, y1);
		}

		private static void Dump(string tag, SoldierRecord rec, Claim c)
		{
			try
			{
				var n = Body(rec); var w = WorkSystem.Workers.GetValueOrDefault(rec.Id); var ctl = AgentBodySystem.Controller(rec.Id);
				var items = new List<string>(); for (int i = 0; i < Main.maxItems; i++) { var it = Main.item[i]; if (it.active && !it.IsAir) { int tx = (int)(it.Center.X / 16), ty = (int)(it.Center.Y / 16); if (tx >= c.X0 - 8 && tx <= c.X1 + 8 && ty >= c.Y0 - 8 && ty <= c.Y1 + 8) items.Add(it.Name + "@" + (tx - c.X0) + "," + (ty - c.Y0)); } }
				if (w != null) { var sb = new System.Text.StringBuilder(); for (int yy = w.Target.Y - 4; yy <= w.Target.Y + 7; yy++) { for (int xx = w.Target.X - 12; xx <= w.Target.X + 3; xx++) { var tt = Main.tile[xx, yy]; sb.Append(!tt.HasTile ? '.' : TileID.Sets.Ore[tt.TileType] ? 'o' : Main.tileSolid[tt.TileType] ? '#' : 't'); } sb.Append('/'); } Note($"MAP {tag} x{w.Target.X - 12}..{w.Target.X + 3} y{w.Target.Y - 4}..: {sb}"); }
				Note($"DUMP {tag}: pos=({(n != null ? (int)(n.NPC.Bottom.X / 16) - c.X0 : -1)},{(n != null ? (int)(n.NPC.Bottom.Y / 16) - c.Y0 : -1)}) hp={rec.CurrentHp}/{rec.MaxHp} doing={w?.Doing} target=({(w != null ? w.Target.X - c.X0 : 0)},{(w != null ? w.Target.Y - c.Y0 : 0)}) fails={w?.Fails} haulFails={w?.HaulFails} done={w?.Done} full={w?.Full} retreat={w?.Retreating} seen={c.Sight?.SeenCount} targets={c.Sight?.Targets.Count} banned={c.Sight?.Banned.Count} last='{ctl?.LastResult}' busy={ctl?.IsBusy} why='{w?.Why}' lastFail='{w?.LastFail}' status='{WorkSystem.StatusOf(rec)}' items=[{string.Join(" ", items.Take(12))}] decisions={WorkSystem.Decisions} floods={WorkSystem.Floods}");
			}
			catch (Exception e) { Note("DUMP failed " + e.Message); }
		}
		private static string FirstDiff(int x0, int y0, int x1, int y1, Func<int, int, bool> skip, Dictionary<long, int> before)
		{
			for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { if (skip(x, y)) continue; var t = Main.tile[x, y]; int v = t.HasTile ? t.TileType + 1 : 0; if (before.TryGetValue(((long)x << 32) | (uint)y, out int b) && b != v) return $"({x - x0},{y - y0}) {b - 1}->{v - 1}"; }
			return "none";
		}
		private static Dictionary<long, int> Snap(int x0, int y0, int x1, int y1, Func<int, int, bool> skip)
		{
			var d = new Dictionary<long, int>(); for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { if (skip(x, y)) continue; var t = Main.tile[x, y]; d[((long)x << 32) | (uint)y] = t.HasTile ? t.TileType + 1 : 0; }
			return d;
		}

		private static bool Until(Func<bool> cond, int max, out int ticks)
		{
			ticks = 0; while (ticks < max && !cond()) { Step(10); ticks += 10; }
			return cond();
		}

		private static void Cleanup()
		{
			foreach (var c in ClaimSystem.All.ToList()) ClaimSystem.Delete(c.Id);
			foreach (var r in Recs) { try { if (r.HasBody) Main.npc[r.BodyIndex].active = false; RosterSystem.Instance.Regulars.Remove(r); WorkSystem.Workers.Remove(r.Id); } catch { } }
			Recs.Clear();
			foreach (var (x0, y0, x1, y1) in Touched) for (int x = x0 - 1; x <= x1 + 1; x++) for (int y = y0 - 1; y <= y1 + 1; y++) if (WorldGen.InWorld(x, y)) Main.tile[x, y].ClearEverything();
			foreach (var id in new List<int>(TileEntity.ByID.Keys)) { var te = TileEntity.ByID[id]; if (te is BarracksTE || te is ArmoryTE) { TileEntity.ByID.Remove(id); TileEntity.ByPosition.Remove(te.Position); } }
			for (int i = 0; i < Main.maxChests; i++) if (Main.chest[i] != null && Main.chest[i].y >= Y0 - 20 && Main.chest[i].y <= Y0 + 5 && Main.chest[i].x >= 1300) Main.chest[i] = null;
			for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active) { int tx = (int)(Main.item[i].Center.X / 16), ty = (int)(Main.item[i].Center.Y / 16); if (tx >= 1290 && tx < 2000 && ty > Y0 - 40 && ty < Y0 + 40) Main.item[i].active = false; }
			_cmdAt = Vector2.Zero;
		}

		// ------------------------------------------------------------------ the check
		private static void Run()
		{
			int y0 = Y0;
			Main.player[0] = Main.player[0] ?? new Player(); Main.player[0].active = true; Main.player[0].name = Commander;
			foreach (var c in ClaimSystem.All.ToList()) ClaimSystem.Delete(c.Id);

			// ---- 1. recipe, saving
			{
				int item = ModContent.ItemType<global::Levy.Content.Items.MiningClaimItem>();
				var rec = Main.recipe.Take(Recipe.numRecipes).FirstOrDefault(r => r.createItem.type == item);
				bool bench = rec != null && rec.requiredTile.Contains(TileID.WorkBenches);
				bool wood = rec != null && rec.acceptedGroups.Contains(RecipeGroupID.Wood);
				bool bar = rec != null && rec.acceptedGroups.Any(g => RecipeGroup.recipeGroups.TryGetValue(g, out var rg) && rg.ContainsItem(ItemID.CopperBar) && rg.ContainsItem(ItemID.TinBar));
				Check("recipe: Wood and a copper or tin bar at a Work Bench", rec != null && bench && wood && bar);
				var c = new Claim { Id = 7, X0 = 100, Y0 = 200, X1 = 150, Y1 = 230, Take = ClaimTake.Everything, Building = true, Haul = ClaimHaul.Chest, ChestX = 120, ChestY = 210, Workers = 5, Owner = "Zed" };
				var back = Claim.Load(c.Save());
				Check("claim rules round trip through the world save", back.Id == 7 && back.X0 == 100 && back.Y1 == 230 && back.Take == ClaimTake.Everything && back.Building && back.Haul == ClaimHaul.Chest && back.ChestX == 120 && back.ChestY == 210 && back.Workers == 5 && back.Owner == "Zed");
				var ms = new System.IO.MemoryStream(); var w = new System.IO.BinaryWriter(ms); c.Write(w); w.Flush(); ms.Position = 0;
				var net = Claim.Read(new System.IO.BinaryReader(ms));
				Check("claim rules round trip through the network packet", net.Take == c.Take && net.Building && net.Haul == c.Haul && net.Workers == 5 && net.X1 == 150);
				var rcd = new SoldierRecord { Id = 99001, Name = "Saver", Kind = SoldierKind.Regular, Grade = Grade.Levy, WorkClaim = 7, Order = SoldierOrder.Work };
				var rl = SoldierRecord.Load(rcd.Save());
				Check("a worker's claim number is saved with the levy", rl.WorkClaim == 7 && rl.Order == SoldierOrder.Work);
			}

			// ---- 2. a long lit cave, ore across it: explore first
			{
				int ax = 1300; Fill(ax, y0 - 16, ax + 112, y0 + 6, TileID.Stone); Carve(ax + 2, y0 - 13, ax + 95, y0 - 1);
				for (int x = ax + 14; x <= ax + 94; x += 10) Torch(x, y0 - 1);
				for (int y = y0 - 7; y <= y0 - 3; y++) { Set(ax + 96, y, TileID.Copper); Set(ax + 97, y, TileID.Copper); }
				Finish(ax, y0 - 16, ax + 112, y0 + 6);
				var s = Station(ax); var rec = MakeWorker(s, "Monica");
				_cmdAt = new Vector2((ax + 4) * 16, (y0 - 3) * 16);
				Step(10);
				var c = NewClaim(ax + 1, y0 - 14, ax + 110, y0 + 5);
				bool ok = c != null && s.Armory != null && s.Barracks != null;
				Check("cave scene built: claim, barracks, armory, a levy", ok);
				if (!ok) return;
				int ore0 = CountType(ax, y0 - 16, ax + 112, y0 + 6, TileID.Copper);
				int solid0 = CountTiles(ax + 1, y0 - 14, ax + 110, y0 + 5, t => t.HasTile && t.TileType == TileID.Stone);
				Check("the pickaxe is in the Armory, not the levy, before work", s.Armory.Storage.Any(i => i != null && i.type == ItemID.CopperPickaxe) && (rec.Agent == null || rec.Agent.Count(ItemID.CopperPickaxe) == 0));
				c.Workers = 1; WorkSystem.Assign(rec, c, Main.player[0]);
				Check("a Work order sets the levy's claim and order", rec.Order == SoldierOrder.Work && rec.WorkClaim == c.Id && WorkSystem.IsWorker(rec));
				var n = Body(rec); float walked = 0, lastX = n.NPC.Bottom.X; int ticks = 0; bool tookPick = false;
				while (ticks < 7200)
				{
					Step(5); ticks += 5; n = Body(rec); if (n == null) break;
					float x = n.NPC.Bottom.X; if (n.NPC.velocity.Y == 0) walked += Math.Abs(x - lastX) / 16f; lastX = x;
					if (!tookPick && rec.Agent != null && rec.Agent.Count(ItemID.CopperPickaxe) > 0) tookPick = true;
					if (CountType(ax, y0 - 16, ax + 112, y0 + 6, TileID.Copper) == 0) break;
				}
				int ore1 = CountType(ax, y0 - 16, ax + 112, y0 + 6, TileID.Copper);
				int solid1 = CountTiles(ax + 1, y0 - 14, ax + 110, y0 + 5, t => t.HasTile && t.TileType == TileID.Stone);
				int dug = solid0 - solid1;
				int straight = 96 - 12;
				Note($"cave: ticks={ticks} oreTilesMined={ore0 - ore1}/{ore0} stoneDug={dug} walkedTiles={walked:0} straightLineDigWouldBe={straight} workerMined={WorkSystem.Workers.GetValueOrDefault(rec.Id)?.Mined} planDug={WorkSystem.Workers.GetValueOrDefault(rec.Id)?.DugTiles} planWalk={WorkSystem.Workers.GetValueOrDefault(rec.Id)?.WalkedTiles}");
				Check("the worker took the pickaxe from the Armory", tookPick);
				Check("the worker mined the ore across the cave", ore0 - ore1 >= ore0 - 2 && ore0 - ore1 > 0);
				Check("it explored by walking: walked far more than it dug", walked >= 60 && dug <= 14 && dug * 4 < straight);
				if (ore1 > 0)
				{
					Dump("cave", rec, c);
					var left = new List<string>(); for (int x = ax; x <= ax + 112; x++) for (int y = y0 - 16; y <= y0 + 6; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Copper) left.Add($"({x - c.X0},{y - c.Y0}){(c.Sight != null && c.Sight.Seen(x, y) ? "S" : "u")}{(c.Sight != null && c.Sight.IsBanned(x, y) ? "B" : "")}");
					Note("cave ore left: " + string.Join(" ", left));
				}
				int copper = rec.Agent?.Count(ItemID.CopperOre) ?? 0; int onGround = 0;
				for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active && Main.item[i].type == ItemID.CopperOre) onGround += Main.item[i].stack;
				Note($"cave drops: copper ore in the worker's bag={copper} lying about={onGround} tiles mined={ore0 - ore1}");
				Check("real drops are in the worker's own inventory, one ore per tile", copper + onGround == ore0 - ore1 && copper >= ore0 - ore1 - 1);
				// chat: the worker answers the carry question
				var lines = new List<string>(); WorkChat.Spy = l => lines.Add(l);
				int have = rec.Agent.Count(ItemID.CopperOre);
				WorkChat.Ask("Monica [i:" + ItemID.CopperOre + "]?", 0);
				WorkChat.Ask("Monica what do you have", 0);
				WorkChat.Spy = null;
				string want = ": " + have + " [i/s" + have + ":" + ItemID.CopperOre + "]";
				Note("chat replies: " + string.Join(" || ", lines));
				Check("chat: 'Name [i:id]?' replies 'Name: N [i/sN:id]'", lines.Count >= 1 && lines[0].Contains(want) && lines[0].Contains("Monica"));
				Check("chat: 'what do you have' lists the stacks", lines.Count >= 2 && lines[1].Contains("[i/s") && lines[1].Contains(":" + ItemID.CopperOre + "]"));
				Check("chat: the levy name is coloured by a stable colour", lines.Count >= 1 && lines[0].Contains("[c/") && WorkChat.Tag(rec) == WorkChat.Tag(rec) && WorkChat.NameColor(rec.Id) == WorkChat.NameColor(rec.Id));
				// recall to the army and back to work
				WorkSystem.ReleaseToArmy(rec, SoldierOrder.Follow);
				Step(30);
				Check("recall: any other order takes the worker back to the army", rec.Order == SoldierOrder.Follow && rec.WorkClaim < 0 && !WorkSystem.Workers.ContainsKey(rec.Id));
				bool pickBack = s.Armory.Storage.Any(i => i != null && i.type == ItemID.CopperPickaxe);
				int armOre = s.Armory.Storage.Where(i => i != null && i.type == ItemID.CopperOre).Sum(i => i.stack);
				int ground2 = 0; for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active && Main.item[i].type == ItemID.CopperOre) ground2 += Main.item[i].stack;
				Check("recall: the pickaxe goes back and the carried ore is not lost", pickBack && armOre + ground2 >= copper);
				bool again = WorkSystem.Assign(rec, c, Main.player[0]); Step(30);
				Check("the levy can be sent back to work", again && rec.Order == SoldierOrder.Work && WorkSystem.Workers.ContainsKey(rec.Id));
				WorkSystem.ReleaseToArmy(rec, SoldierOrder.Follow);
			}
			Cleanup();

			// ---- 3. unseen ore in the dark
			{
				int ax = 1440; Fill(ax, y0 - 12, ax + 60, y0 + 6, TileID.Stone); Carve(ax + 2, y0 - 6, ax + 16, y0 - 1); Torch(ax + 14, y0 - 1);
				for (int x = ax + 30; x <= ax + 32; x++) for (int y = y0 - 3; y <= y0 - 2; y++) Set(x, y, TileID.Copper);
				Finish(ax, y0 - 12, ax + 60, y0 + 6);
				var s = Station(ax); var rec = MakeWorker(s, "Dara"); _cmdAt = new Vector2((ax + 4) * 16, (y0 - 3) * 16); Step(10);
				var c = NewClaim(ax + 1, y0 - 10, ax + 45, y0 + 4); if (c == null || s.Armory == null) { Check("dark scene built", false); return; }
				c.Workers = 1; WorkSystem.Assign(rec, c, Main.player[0]);
				int ore0 = CountType(ax, y0 - 12, ax + 60, y0 + 6, TileID.Copper), rock0 = CountTiles(ax + 1, y0 - 10, ax + 45, y0 + 4, t => t.HasTile);
				Step(1500);
				int ore1 = CountType(ax, y0 - 12, ax + 60, y0 + 6, TileID.Copper), rock1 = CountTiles(ax + 1, y0 - 10, ax + 45, y0 + 4, t => t.HasTile);
				bool seen = false; var sight = c.Sight; if (sight != null) for (int x = ax + 30; x <= ax + 32; x++) for (int y = y0 - 3; y <= y0 - 2; y++) seen |= sight.Seen(x, y);
				Note($"dark: ore tiles {ore0}->{ore1} solid tiles in claim {rock0}->{rock1} oreSeen={seen} status='{WorkSystem.StatusOf(rec)}'");
				Check("unseen ore in unlit rock is not targeted or dug", ore1 == ore0 && !seen && rock0 - rock1 <= 1);
				var n = Body(rec); int bi = 0; if (n != null) { n.NPC.buffType[bi] = BuffID.Spelunker; n.NPC.buffTime[bi] = 60 * 600; }
				bool got = Until(() => CountType(ax, y0 - 12, ax + 60, y0 + 6, TileID.Copper) <= ore0 - 3, 6000, out int tk);
				int ore2 = CountType(ax, y0 - 12, ax + 60, y0 + 6, TileID.Copper);
				Note($"spelunker: ore {ore1}->{ore2} after {tk} ticks, dug={rock1 - CountTiles(ax + 1, y0 - 10, ax + 45, y0 + 4, t => t.HasTile)} tunnelPlanDug={WorkSystem.Workers.GetValueOrDefault(rec.Id)?.DugTiles}");
				if (ore2 >= ore1) Dump("spelunker", rec, c);
				Check("a Spelunker buff reveals the vein and the worker tunnels to it", ore2 < ore1 && (rec.Agent?.Count(ItemID.CopperOre) ?? 0) + CountGround(ItemID.CopperOre) >= ore1 - ore2 - 1);
				WorkSystem.ReleaseToArmy(rec, SoldierOrder.Follow);
			}
			Cleanup();

			// ---- 4. real drops, pick power, the Take rule
			{
				int ax = 1580; Fill(ax, y0 - 12, ax + 50, y0 + 6, TileID.Stone); Carve(ax + 2, y0 - 6, ax + 34, y0 - 1);
				foreach (int x in new[] { ax + 11, ax + 23, ax + 31 }) Torch(x, y0 - 1);
				for (int y = y0 - 6; y <= y0 - 1; y++) Set(ax + 35, y, TileID.Copper);
				Set(ax + 20, y0, TileID.Hellstone); Set(ax + 21, y0, TileID.Hellstone); Set(ax + 15, y0, TileID.Amethyst); Set(ax + 16, y0, TileID.Amethyst);
				Finish(ax, y0 - 12, ax + 50, y0 + 6);
				var s = Station(ax); var rec = MakeWorker(s, "Pell"); _cmdAt = new Vector2((ax + 4) * 16, (y0 - 3) * 16); Step(10);
				var c = NewClaim(ax + 1, y0 - 8, ax + 45, y0 + 4); if (c == null || s.Armory == null) { Check("drops scene built", false); return; }
				c.Workers = 1; c.Haul = ClaimHaul.Keep; WorkSystem.Assign(rec, c, Main.player[0]);
				Until(() => CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Copper) == 0, 5400, out int tk);
				Step(300);
				int cu = rec.Agent?.Count(ItemID.CopperOre) ?? 0, gr = CountGround(ItemID.CopperOre);
				Note($"drops: copper tiles mined {6 - CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Copper)}/6, bag copper ore={cu}, on ground={gr}, ticks={tk}");
				if (cu + gr < 6) Dump("dropsearly", rec, c);
				Check("drop count matches the tiles' real drops (6 copper ore)", cu + gr == 6 && cu >= 5);
				Check("pick power: a copper pickaxe leaves the hellstone alone", CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Hellstone) == 2);
				Check("Take = Ores leaves gems alone", CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Amethyst) == 2);
				c.Take = ClaimTake.OresGems; WorkSystem.ClaimChanged(c);
				Until(() => CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Amethyst) == 0, 3600, out tk);
				Step(300);
				int am = rec.Agent?.Count(ItemID.Amethyst) ?? 0;
				Note($"gems: amethyst tiles left={CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Amethyst)} bag amethyst={am} hellstone left={CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Hellstone)}");
				Check("Take = Ores and gems mines the gems and gets the gems", am + CountGround(ItemID.Amethyst) == 2 && am >= 1);
				Check("still no hellstone with a copper pickaxe", CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Hellstone) == 2);
				Dump("drops", rec, c);
				string st = WorkSystem.StatusOf(rec); Note("status in the levy panel: " + st);
				Check("the order shows a status for the levy panel", !string.IsNullOrEmpty(st));
				WorkSystem.ReleaseToArmy(rec, SoldierOrder.Follow);
			}
			Cleanup();

			// ---- 5. haul to a chest, and nothing outside the claim is broken
			{
				int ax = 1720; Fill(ax, y0 - 12, ax + 70, y0 + 6, TileID.Stone); Carve(ax + 2, y0 - 6, ax + 55, y0 - 1);
				foreach (int x in new[] { ax + 12, ax + 24, ax + 36, ax + 48 }) Torch(x, y0 - 1);
				// an ore wall across the cave inside the claim: the worker mines through it and hauls what it gets
				for (int y = y0 - 6; y <= y0 - 1; y++) Set(ax + 28, y, TileID.Copper);
				// outside the claim: ore on the floor and player-placed blocks next to the claim's edge
				Set(ax + 41, y0, TileID.Copper); Set(ax + 42, y0, TileID.Copper); Set(ax + 40, y0 - 1, TileID.WoodBlock); Set(ax + 40, y0 - 2, TileID.WoodBlock); Set(ax + 44, y0 - 1, TileID.Platforms);
				Finish(ax, y0 - 12, ax + 70, y0 + 6);
				// a chest in the chamber floor
				int ci = WorldGen.PlaceChest(ax + 16, y0 - 1, TileID.Containers, false, 0);
				var s = Station(ax); var rec = MakeWorker(s, "Hale"); _cmdAt = new Vector2((ax + 4) * 16, (y0 - 3) * 16); Step(10);
				var c = NewClaim(ax + 1, y0 - 8, ax + 36, y0 + 4); if (c == null || s.Armory == null || ci < 0) { Check("haul scene built (claim, armory, chest)", false); return; }
				c.Workers = 1; c.Haul = ClaimHaul.Chest; c.ChestX = Main.chest[ci].x; c.ChestY = Main.chest[ci].y; WorkSystem.Assign(rec, c, Main.player[0]);
				Check("the chest link is valid", ClaimSystem.ValidChest(c));
				long outside0 = Hash(ax - 3, y0 - 14, ax + 73, y0 + 8, (x, y) => c.Contains(x, y)); var snap0 = Snap(ax - 3, y0 - 14, ax + 73, y0 + 8, (x, y) => c.Contains(x, y));
				int ore0 = CountType(ax + 2, y0 - 8, ax + 36, y0 + 4, TileID.Copper);
				Check("the wood and platform blocks beside the claim exist", CountType(ax, y0 - 12, ax + 70, y0 + 6, TileID.WoodBlock) == 2);
				var lines = new List<string>(); WorkChat.Spy = l => lines.Add(l);
				Until(() => CountType(ax + 2, y0 - 8, ax + 36, y0 + 4, TileID.Copper) == 0 && Main.chest[ci].item.Any(i => i != null && i.type == ItemID.CopperOre && i.stack > 0), 9000, out int tk);
				Step(600);
				WorkChat.Spy = null;
				int inChest = Main.chest[ci].item.Where(i => i != null && i.type == ItemID.CopperOre).Sum(i => i.stack), inBag = rec.Agent?.Count(ItemID.CopperOre) ?? 0, grd = CountGround(ItemID.CopperOre);
				int mined = ore0 - CountType(ax + 2, y0 - 8, ax + 36, y0 + 4, TileID.Copper);
				Note($"haul: tiles mined={mined} chest={inChest} bag={inBag} ground={grd} ticks={tk} reports=[{string.Join(" || ", lines)}]");
				Check("hauling to the linked chest delivers the ore", inChest > 0);
				Check("no duplication or loss: chest + bag + ground equals the tiles mined", inChest + inBag + grd == mined && mined > 0);
				Check("a haul report line was said", lines.Any(l => l.Contains("hauled") || l.Contains("Hale")));
				long outside1 = Hash(ax - 3, y0 - 14, ax + 73, y0 + 8, (x, y) => c.Contains(x, y));
				if (outside0 != outside1) Note("outside-claim first change: " + FirstDiff(ax - 3, y0 - 14, ax + 73, y0 + 8, (x, y) => c.Contains(x, y), snap0));
				Dump("haul", rec, c);
				// "broken": a tile that stood before is gone or became another. A cobweb or a vine the world itself grows into open air in the minutes the ship chain takes is not the worker's doing
				int broken = 0; foreach (var kv in snap0) if (kv.Value != 0) { int bx = (int)(kv.Key >> 32), by = (int)(kv.Key & 0xffffffff); var bt = Main.tile[bx, by]; int now = bt.HasTile ? bt.TileType + 1 : 0; if (now != kv.Value) broken++; }
				Check("nothing outside the claim was broken (every tile that stood outside it still stands)", broken == 0);
				Check("the ore and blocks just outside the claim are still there", CountType(ax, y0 - 12, ax + 70, y0 + 6, TileID.WoodBlock) == 2 && Main.tile[ax + 41, y0].HasTile && Main.tile[ax + 42, y0].HasTile);
				WorkSystem.ReleaseToArmy(rec, SoldierOrder.Follow);
			}
			Cleanup();

			// ---- 6. building allowed: cross a gap
			{
				int ax = 1860; Fill(ax, y0 - 12, ax + 70, y0 + 32, TileID.Stone); Carve(ax + 2, y0 - 8, ax + 56, y0 - 1); Carve(ax + 26, y0, ax + 31, y0 + 30);
				foreach (int x in new[] { ax + 12, ax + 22, ax + 36, ax + 48 }) Torch(x, y0 - 1);
				for (int y = y0 - 5; y <= y0 - 1; y++) Set(ax + 57, y, TileID.Copper);
				Finish(ax, y0 - 12, ax + 70, y0 + 32);
				var s = Station(ax); var rec = MakeWorker(s, "Quill"); _cmdAt = new Vector2((ax + 4) * 16, (y0 - 3) * 16); Step(10);
				if (s.Armory == null) { Check("gap scene built", false); return; }
				for (int i = 0; i < 4; i++) s.Armory.Deposit(Make(ItemID.WoodPlatform, 99));
				var c = NewClaim(ax + 1, y0 - 10, ax + 62, y0 + 6); if (c == null) { Check("gap claim made", false); return; }
				c.Workers = 1; c.Haul = ClaimHaul.Keep; c.Building = false; WorkSystem.Assign(rec, c, Main.player[0]);
				int plat0 = CountType(ax, y0 - 12, ax + 70, y0 + 32, TileID.Platforms), ore0 = CountType(ax, y0 - 12, ax + 70, y0 + 32, TileID.Copper);
				Step(2400);
				int plat1 = CountType(ax, y0 - 12, ax + 70, y0 + 32, TileID.Platforms), ore1 = CountType(ax, y0 - 12, ax + 70, y0 + 32, TileID.Copper);
				var n = Body(rec); float wx = n != null ? n.NPC.Bottom.X / 16f - ax : -1;
				Note($"gap, building off: platforms {plat0}->{plat1} ore {ore0}->{ore1} workerX={wx:0} alive={n != null && n.IsAlive} status='{WorkSystem.StatusOf(rec)}'");
				Check("building off: the worker does not lay a bridge or cross the gap", plat1 == plat0 && ore1 == ore0 && wx < 27);
				c.Building = true; WorkSystem.ClaimChanged(c);
				Until(() => CountType(ax, y0 - 12, ax + 70, y0 + 32, TileID.Copper) < ore0, 7200, out int tk);
				int plat2 = CountType(ax, y0 - 12, ax + 70, y0 + 32, TileID.Platforms), ore2 = CountType(ax, y0 - 12, ax + 70, y0 + 32, TileID.Copper);
				Note($"gap, building on: platforms {plat1}->{plat2} ore {ore1}->{ore2} ticks={tk} status='{WorkSystem.StatusOf(rec)}'");
				Check("building on: the worker lays platforms across the gap and reaches the ore", plat2 > plat1 && ore2 < ore1);
				WorkSystem.ReleaseToArmy(rec, SoldierOrder.Follow);
			}
			Cleanup();

			// ---- 6b. lighting reveals ore: a dark cave far from any light, then a torch
			{
				int ax = 1440; Fill(ax, y0 - 12, ax + 70, y0 + 6, TileID.Stone); Carve(ax + 2, y0 - 6, ax + 16, y0 - 1); Torch(ax + 14, y0 - 1);
				Carve(ax + 17, y0 - 4, ax + 46, y0 - 1); Carve(ax + 47, y0 - 6, ax + 62, y0 - 1);
				for (int y = y0 - 5; y <= y0 - 2; y++) Set(ax + 63, y, TileID.Copper);
				Finish(ax, y0 - 12, ax + 70, y0 + 6);
				var s = Station(ax); var rec = MakeWorker(s, "Isla"); _cmdAt = new Vector2((ax + 4) * 16, (y0 - 3) * 16); Step(10);
				var c = NewClaim(ax + 1, y0 - 10, ax + 66, y0 + 4); if (c == null || s.Armory == null) { Check("lighting scene built", false); return; }
				c.Workers = 1; c.Haul = ClaimHaul.Keep; WorkSystem.Assign(rec, c, Main.player[0]);
				Step(2400);
				int ore0 = CountType(ax, y0 - 12, ax + 70, y0 + 6, TileID.Copper); var n = Body(rec);
				bool seen = false; for (int y = y0 - 5; y <= y0 - 2; y++) seen |= c.Sight != null && c.Sight.Seen(ax + 63, y);
				float wx = n != null ? n.NPC.Bottom.X / 16f - ax : -1;
				Note($"dark cave, no light: ore {ore0}/4 left, oreSeen={seen}, workerX={wx:0} (cave starts at 47)");
				Check("ore in an open but dark cave is not seen and not mined", ore0 == 4 && !seen);
				Torch(ax + 56, y0 - 1); WorldGen.SquareTileFrame(ax + 56, y0 - 1, true);
				bool got = Until(() => CountType(ax, y0 - 12, ax + 70, y0 + 6, TileID.Copper) == 0, 7200, out int tk);
				Note($"torch placed in the cave: ore left={CountType(ax, y0 - 12, ax + 70, y0 + 6, TileID.Copper)} after {tk} ticks, bag copper ore={(rec.Agent?.Count(ItemID.CopperOre) ?? 0)}");
				Check("a torch lights the ore, the worker sees it and mines it", got && (rec.Agent?.Count(ItemID.CopperOre) ?? 0) + CountGround(ItemID.CopperOre) >= 3);
				WorkSystem.ReleaseToArmy(rec, SoldierOrder.Follow);
			}
			Cleanup();

			// ---- 6c. haul to the commander
			{
				int ax = 1580; Fill(ax, y0 - 12, ax + 50, y0 + 6, TileID.Stone); Carve(ax + 2, y0 - 6, ax + 34, y0 - 1);
				foreach (int x in new[] { ax + 11, ax + 23, ax + 31 }) Torch(x, y0 - 1);
				for (int y = y0 - 6; y <= y0 - 1; y++) Set(ax + 35, y, TileID.Copper);
				Finish(ax, y0 - 12, ax + 50, y0 + 6);
				var s = Station(ax); var rec = MakeWorker(s, "Rue"); _cmdAt = new Vector2((ax + 4) * 16, (y0 - 3) * 16); Step(10);
				var c = NewClaim(ax + 1, y0 - 8, ax + 45, y0 + 4); if (c == null || s.Armory == null) { Check("commander haul scene built", false); return; }
				c.Workers = 1; c.Haul = ClaimHaul.Commander; WorkSystem.Assign(rec, c, Main.player[0]);
				var p0 = Main.player[0]; int pl0 = 0; foreach (var it in p0.inventory) if (it != null && it.type == ItemID.CopperOre) pl0 += it.stack;
				Until(() => CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Copper) == 0 && (rec.Agent?.Count(ItemID.CopperOre) ?? 0) == 0, 9000, out int tk);
				Step(300);
				int pl1 = 0; foreach (var it in p0.inventory) if (it != null && it.type == ItemID.CopperOre) pl1 += it.stack;
				int bag = rec.Agent?.Count(ItemID.CopperOre) ?? 0, grd = CountGround(ItemID.CopperOre);
				float dist = 0; for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active && Main.item[i].type == ItemID.CopperOre) dist = Math.Max(dist, Vector2.Distance(Main.item[i].Center, p0.Center) / 16f);
				Note($"haul to commander: tiles mined={6 - CountType(ax, y0 - 12, ax + 50, y0 + 6, TileID.Copper)} commander picked up={pl1 - pl0} on ground={grd} (farthest {dist:0} tiles from the commander) worker bag={bag} ticks={tk}");
				if (bag > 0) Dump("cmdhaul", rec, c);
				Check("haul to the commander: the ore reaches the commander and nothing is duplicated or lost", (pl1 - pl0) + grd + bag == 6 && bag == 0 && (pl1 - pl0) + grd == 6 && dist <= 6);
				WorkSystem.ReleaseToArmy(rec, SoldierOrder.Follow);
			}
			Cleanup();

			// ---- 7. no claims, no per-tick work
			{
				foreach (var c in ClaimSystem.All.ToList()) ClaimSystem.Delete(c.Id);
				Step(5);
				long t0 = WorkSystem.Ticks, d0 = WorkSystem.Decisions, f0 = WorkSystem.Floods, s0 = WorkSystem.Scans;
				Step(180);
				Check("with no claims the work system does no per-tick work", WorkSystem.Ticks == t0 && WorkSystem.Decisions == d0 && WorkSystem.Floods == f0 && WorkSystem.Scans == s0 && WorkSystem.Workers.Count == 0);
			}
		}

		private static int CountGround(int type) { int n = 0; for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active && Main.item[i].type == type) n += Main.item[i].stack; return n; }
	}
}
