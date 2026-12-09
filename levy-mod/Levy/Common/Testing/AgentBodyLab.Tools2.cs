using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Soldiers;

namespace Levy.Common.Testing
{
	/// <summary>[AgentBody] tooling checks, second pass: body_build_up in a 1- and 2-wide shaft under rock, a stalactite cave and open air; dig_to through ambient breakables (stalactites, pots, rubble, cobwebs) but not furniture.</summary>
	public partial class AgentBodyLab
	{
		private const int SX = X0 + 180;

		private static void Put(SoldierRecord rec, int centerPx, int feetTileY)
		{
			var n = Main.npc[rec.BodyIndex];
			n.Bottom = new Vector2(centerPx, (feetTileY + 1) * 16); n.velocity = Vector2.Zero;
		}
		private static void ClearBox(int x0, int x1, int y0, int y1) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { var t = Main.tile[x, y]; t.ClearEverything(); } }
		private static void Wall(int x0, int x1, int y0, int y1, ushort wall) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) Main.tile[x, y].WallType = wall; }
		private static void Frame(int x0, int x1, int y0, int y1) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) WorldGen.SquareTileFrame(x, y, true); }
		private static void Fill(int x0, int x1, int y0, int y1, int type) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) SetTile(x, y, type); }

		private static void Tooling2(IAgentBody a, SoldierRecord recA, Item[] bag)
		{
			var ab = (AgentBody)a;
			bag[0] = Make(ItemID.CopperPickaxe);
			bag[1] = Make(ItemID.WoodPlatform, 99);
			ClearBox(SX - 2, SX + 140, Y0 - 62, Y0 + 52);

			// ---- build_up: a 2-wide shaft thirty tiles deep under a low rock ceiling (the shaft was sealed, as the agent did with dirt) ----
			{
				Fill(SX, SX + 19, Y0 - 8, Y0 + 31, TileID.Stone);
				ClearBox(SX + 9, SX + 10, Y0, Y0 + 30);
				Frame(SX - 1, SX + 20, Y0 - 9, Y0 + 32);
				Put(recA, (SX + 10) * 16, Y0 + 30); Step(5);
				int y0 = a.FeetTile.Y; int p0 = CountType(bag, ItemID.WoodPlatform);
				var r = Wait(a, ab.BuildUp(y0 - (Y0 - 9)), 60 * 400);
				int yEnd = a.FeetTile.Y;
				Note($"build_up 2-wide shaft: {R(r)} | feet y {y0} -> {yEnd} (top of the rock is row {Y0 - 8}), platforms {p0} -> {CountType(bag, ItemID.WoodPlatform)}, stone in the bag {CountType(bag, ItemID.StoneBlock)}");
				{ var nn = Main.npc[recA.BodyIndex]; int py = a.FeetTile.Y - 3; Note($"diag 2-wide: body at {a.FeetTile} px ({nn.position.X:0.0},{nn.position.Y:0.0}) plat row {py}: tiles " + string.Join(",", Enumerable.Range(SX + 8, 4).Select(x => x + ":" + (Main.tile[x, py].HasTile ? Main.tile[x, py].TileType.ToString() : "-")))); var g1 = Wait(a, a.GoTo(new Point(a.FeetTile.X, py - 1), true), 60 * 20); Note("diag goto above platform: " + R(g1) + " at " + a.FeetTile + " | history " + string.Join(" || ", ab.History.TakeLast(4))); }
				var o = Wait(a, a.GoTo(new Point(SX + 4, Y0 - 9), true), 60 * 40);
				Note("walk off the top: " + R(o) + " at " + a.FeetTile);
				Check($"build_up climbs a 2-wide shaft thirty tiles deep and mines through the rock ceiling to the top (feet y {y0} -> {yEnd}, top {Y0 - 9})", r.Ok && yEnd <= Y0 - 8 && o.Ok);
			}

			// ---- a 3-wide shaft (what dig_to makes straight down from a body on a tile's centre: the columns its hitbox touches) ----
			{
				int cx = SX + 30;
				Fill(cx - 5, cx + 7, Y0 - 8, Y0 + 31, TileID.Stone);
				ClearBox(cx, cx + 2, Y0, Y0 + 30);
				Frame(cx - 6, cx + 8, Y0 - 9, Y0 + 32);
				Put(recA, cx * 16 + 24, Y0 + 30); Step(20);
				int y0 = a.FeetTile.Y;
				var r = Wait(a, ab.BuildUp(y0 - (Y0 - 9)), 60 * 500);
				int yEnd = a.FeetTile.Y;
				Note($"build_up 3-wide shaft: {R(r)} | feet y {y0} -> {yEnd}");
				Check($"build_up climbs a 3-wide shaft thirty tiles deep under rock (feet y {y0} -> {yEnd}, top {Y0 - 9})", r.Ok && yEnd <= Y0 - 8);
			}

			// ---- a cave with stalactites, ledges and natural walls ----
			{
				int cx = SX + 50;
				Fill(cx, cx + 13, Y0 - 8, Y0 + 40, TileID.Stone);
				ClearBox(cx + 2, cx + 11, Y0 + 1, Y0 + 38);
				Wall(cx, cx + 13, Y0 - 8, Y0 + 40, WallID.Stone);
				// ledges
				Fill(cx + 2, cx + 4, Y0 + 28, Y0 + 28, TileID.Stone); Fill(cx + 9, cx + 11, Y0 + 14, Y0 + 14, TileID.Stone);
				Frame(cx - 1, cx + 14, Y0 - 9, Y0 + 41);
				// stalactites under the ceiling (above the climb), stalagmites on the floor
				foreach (int sxx in new[] { cx + 3, cx + 6, cx + 7, cx + 9 }) { var t = Main.tile[sxx, Y0 + 1]; t.HasTile = true; t.TileType = TileID.Stalactite; t.TileFrameX = 0; t.TileFrameY = 0; }
				foreach (int sxx in new[] { cx + 5, cx + 8 }) { var t = Main.tile[sxx, Y0 + 38]; t.HasTile = true; t.TileType = TileID.Stalactite; t.TileFrameX = 0; t.TileFrameY = 54; }
				Put(recA, (cx + 7) * 16, Y0 + 38); Step(5);
				int y0 = a.FeetTile.Y;
				var r = Wait(a, ab.BuildUp(y0 - (Y0 - 9)), 60 * 500);
				int yEnd = a.FeetTile.Y;
				Note($"build_up stalactite cave: {R(r)} | feet y {y0} -> {yEnd}, stalactites left under the ceiling {new[] { cx + 3, cx + 6, cx + 7, cx + 9 }.Count(x => Main.tile[x, Y0 + 1].HasTile && Main.tile[x, Y0 + 1].TileType == TileID.Stalactite)}");
				Check($"build_up climbs a stalactite cave to the top, mining the roof (feet y {y0} -> {yEnd}, top {Y0 - 9})", r.Ok && yEnd <= Y0 - 8);
			}

			// ---- open air: no wall, no block beside the body ----
			{
				int cx = SX + 80;
				Fill(cx - 10, cx + 10, Y0 + 10, Y0 + 12, TileID.Stone);
				Frame(cx - 11, cx + 11, Y0 + 9, Y0 + 13);
				Put(recA, cx * 16, Y0 + 9); Step(5);
				int y0 = a.FeetTile.Y; int p0 = CountType(bag, ItemID.WoodPlatform);
				var r = Wait(a, ab.BuildUp(12), 60 * 300);
				int yEnd = a.FeetTile.Y;
				if (!r.Ok) Note("diag trace: " + string.Join(" || ", BuildUpAction.LastTrace.TakeLast(14)));
				Note("diag npcs near: " + string.Join(" ; ", Enumerable.Range(0, Main.maxNPCs).Where(i => Main.npc[i].active && Math.Abs(Main.npc[i].Center.X - cx * 16) < 200 && Math.Abs(Main.npc[i].Center.Y - Y0 * 16) < 400).Select(i => $"{i}:{Main.npc[i].FullName} body={(i == recA.BodyIndex)} hb=({Main.npc[i].Hitbox.X / 16f:0.00},{Main.npc[i].Hitbox.Y / 16f:0.00},{Main.npc[i].Hitbox.Right / 16f:0.00},{Main.npc[i].Hitbox.Bottom / 16f:0.00})")));
				Note($"build_up open air: {R(r)} | feet y {y0} -> {yEnd}, platforms {p0} -> {CountType(bag, ItemID.WoodPlatform)}");
				Check($"build_up in open air with nothing to attach to stacks platforms beside the body and climbs (feet y {y0} -> {yEnd})", r.Ok && y0 - yEnd >= 11);
				for (int cxx = cx - 6; cxx <= cx + 6; cxx++) for (int cyy = Y0 - 20; cyy < Y0 + 10; cyy++) if (Main.tile[cxx, cyy].HasTile && TileID.Sets.Platforms[Main.tile[cxx, cyy].TileType]) WorldGen.KillTile(cxx, cyy, false, false, true);
			}

			// ---- a platform already in the way is a step, not an error ----
			{
				int cx = SX + 100;
				Fill(cx - 4, cx + 5, Y0 + 10, Y0 + 30, TileID.Stone); ClearBox(cx, cx + 1, Y0 + 12, Y0 + 29); Frame(cx - 5, cx + 6, Y0 + 9, Y0 + 31);
				for (int k = 0; k < 4; k++) { SetTile(cx, Y0 + 26 - 4 * k, TileID.Platforms); var pt = Main.tile[cx, Y0 + 26 - 4 * k]; pt.TileFrameX = 0; }
				Put(recA, (cx + 1) * 16, Y0 + 29); Step(5);
				int y0 = a.FeetTile.Y; int p0 = CountType(bag, ItemID.WoodPlatform);
				var r = Wait(a, ab.BuildUp(14), 60 * 200);
				Note($"build_up over platforms already in the shaft: {R(r)} | feet y {y0} -> {a.FeetTile.Y}, platforms placed {p0 - CountType(bag, ItemID.WoodPlatform)}");
				Check("build_up uses a platform already in the shaft as a step (no 'occupied' refusal)", r.Ok && y0 - a.FeetTile.Y >= 13);
			}


			// ---- the static classification of what a dig may break ----
			{
				var ambient = new[] { TileID.Stalactite, TileID.Pots, TileID.SmallPiles, TileID.LargePiles, TileID.LargePiles2, TileID.Cobweb, TileID.Boulder, TileID.Plants, TileID.Vines, TileID.JungleVines, TileID.ExposedGems };
				var protectedT = new[] { TileID.Anvils, TileID.Furnaces, TileID.WorkBenches, TileID.Containers, TileID.ClosedDoor, TileID.Beds, TileID.Tables, TileID.Chairs, TileID.Signs, TileID.Bookcases, TileID.Pianos, TileID.Statues, TileID.Tombstones, TileID.Lamps, TileID.Chandeliers, TileID.Dressers, TileID.Loom, TileID.CookingPots, TileID.Sawmill, TileID.TinkerersWorkbench };
				var wrongA = new List<string>(); var wrongP = new List<string>();
				int tx = SX + 120, ty = Y0 + 20;
				foreach (int t in ambient) { var tl = Main.tile[tx, ty]; tl.ClearEverything(); tl.HasTile = true; tl.TileType = (ushort)t; if (DigToAction.IsFurniture(tx, ty)) wrongA.Add("tile " + t); }
				foreach (int t in protectedT) { var tl = Main.tile[tx, ty]; tl.ClearEverything(); tl.HasTile = true; tl.TileType = (ushort)t; if (!DigToAction.IsFurniture(tx, ty)) wrongP.Add("tile " + t); }
				Main.tile[tx, ty].ClearEverything();
				Note($"dig guard classification: ambient wrongly protected [{string.Join(", ", wrongA)}]; furniture wrongly dug [{string.Join(", ", wrongP)}]");
				Check("the dig guard treats stalactites, pots, rubble, cobwebs, plants and vines as diggable", wrongA.Count == 0);
				Check("the dig guard still protects stations, chests, doors, beds, tables, chairs, signs, lamps and the like", wrongP.Count == 0);
			}

			// ---- dig_to straight down through the floor under an ambient object ----
			{
				string[] names = { "Stalactite", "Pot", "Rubble pile", "Cobweb" }; int[] types = { TileID.Stalactite, TileID.Pots, TileID.SmallPiles, TileID.Cobweb };
				for (int i = 0; i < names.Length; i++)
				{
					int bx = SX + 110 + i * 8;
					Fill(bx - 3, bx + 4, Y0 + 5, Y0 + 20, TileID.Stone); Frame(bx - 4, bx + 5, Y0 + 4, Y0 + 21);
					var tl = Main.tile[bx, Y0 + 4]; tl.HasTile = true; tl.TileType = (ushort)types[i];
					var tl2 = Main.tile[bx + 1, Y0 + 5]; tl2.HasTile = true; tl2.TileType = (ushort)types[i]; // one in the dig's own column too (the floor tile under the body's feet)
					Put(recA, (bx + 1) * 16, Y0 + 4); Step(5);
					var r = Wait(a, ab.DigTo(new Point(bx + 1, Y0 + 10)), 60 * 160);
					Note($"dig down through a floor with a {names[i]} on it: {R(r)} | feet y {a.FeetTile.Y}");
					Check($"dig_to digs down through the floor under a {names[i]} (feet y {a.FeetTile.Y})", r.Ok && a.FeetTile.Y >= Y0 + 8);
				}
			}

			// ---- contact damage against the agent body vs the vanilla player formula for the same defense ----
			{
				int cx = SX + 155;
				ClearBox(cx - 6, cx + 6, Y0 - 12, Y0 + 3); Fill(cx - 6, cx + 6, Y0, Y0 + 3, TileID.Stone); Frame(cx - 7, cx + 7, Y0 - 13, Y0 + 4);
				Put(recA, cx * 16, Y0 - 1); Step(20);
				var rs = ContactDamageProbe.Run(Step, recA.BodyIndex, new int[] { NPCID.BlueSlime, NPCID.GreenSlime, NPCID.YellowSlime, NPCID.RedSlime, NPCID.Zombie, NPCID.DemonEye }, global::Levy.Common.Util.LevyUtil.ModeDefenseEffectiveness());
				Note("contact damage, Classic: " + ContactDamageProbe.Describe(rs));
				Check($"the agent body takes what a vanilla player with the same defense takes from slimes, zombies and demon eyes ({rs.Count(r => r.Within)} of {rs.Count} types in range)", rs.Count >= 5 && rs.All(r => r.Within));
			}

			// ---- the map snapshot's colour lookup: a tile type the game's tables do not cover must not switch the real palette off for the rest ----
			{
				int total = Terraria.ModLoader.TileLoader.TileCount, bad = 0; var badNames = new List<string>(); int x = SX + 140, y = Y0 + 2;
				int errs0 = global::Levy.Common.Agents.Perception.MapRender.LookupErrors, thrown = 0;
				for (int ty = 0; ty < total; ty++)
				{
					Main.tile[x, y].ClearEverything(); var tt = Main.tile[x, y]; tt.HasTile = true; tt.TileType = (ushort)ty;
					try { global::Levy.Common.Agents.Perception.MapRender.TileColor(x, y); } catch (Exception) { thrown++; }
					if (!global::Levy.Common.Agents.Perception.MapRender.LookupCovers(ty)) { bad++; if (badNames.Count < 6) badNames.Add(ty + ":" + (ty < TileID.Count ? "vanilla" : "modded")); }
				}
				Main.tile[x, y].ClearEverything();
				Note("diag MapHelper arrays: " + string.Join(", ", typeof(Terraria.Map.MapHelper).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Where(f => f.FieldType.IsArray).Select(f => f.Name + "[" + ((Array)f.GetValue(null))?.Length + "]")));
				bool stoneReal = global::Levy.Common.Agents.Perception.MapRender.LookupCovers(TileID.Stone);
				Note($"map lookup over {total} tile types: {bad} not covered by the game's tables [{string.Join(", ", badNames)}], {(global::Levy.Common.Agents.Perception.MapRender.LookupErrors - errs0)} lookups threw ({(global::Levy.Common.Agents.Perception.MapRender.LastLookupError)}), TileColor threw {thrown}x, real palette still on after them: {stoneReal}");
				Check("the map colour lookup keeps the real palette after tile types it cannot colour, and never throws out of TileColor", thrown == 0 && stoneReal && (global::Levy.Common.Agents.Perception.MapRender.LookupErrors - errs0) == 0);
			}
		}

	}
}
