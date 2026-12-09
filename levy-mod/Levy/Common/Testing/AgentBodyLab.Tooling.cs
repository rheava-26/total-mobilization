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
	/// <summary>[AgentBody] tooling checks: the recipe book (menu, groups, stations in reach, craft by name), a dig that leaves furniture standing, and a climb out of a pit by building. Each reads the real outcome in the world or the bag.</summary>
	public partial class AgentBodyLab
	{
		private static void Tooling(IAgentBody a, SoldierRecord recA, Item[] bag)
		{
			var ab = (AgentBody)a;
			// ---- recipes: the crafting menu, a group, stations in reach, craft by name ----
			{
				var near = Wait(a, a.GoNear(new Point(X0 + 80, Y0 - 1), 2), 60 * 30);
				string menu = RecipeBook.Query(ab, "craftable", null, "Wood Wall", 10);
				Note("recipes near the bench: " + menu.Replace("\n", " || "));
				Check("the crafting menu lists Wood Wall with its stack, the Work Bench in reach and have/need counts", menu.Contains("Wood Wall x4") && menu.Contains("Work Bench (in reach)") && menu.Contains("(have "));
				int w0 = CountType(bag, ItemID.WoodWall), wood0 = CountType(bag, ItemID.Wood);
				var cr = RecipeBook.CraftItem(ab, "Wood Wall", 1);
				Note($"craft by name: {R(cr)} | Wood Wall {w0} -> {CountType(bag, ItemID.WoodWall)}, Wood {wood0} -> {CountType(bag, ItemID.Wood)}");
				Check("body_craft by the item name 'Wood Wall' crafts it (4 walls from wood, in the bag)", cr.Ok && CountType(bag, ItemID.WoodWall) == w0 + 4 && CountType(bag, ItemID.Wood) < wood0);
				bag[25] = Make(ItemID.IronBar, 3); bag[26] = Make(ItemID.LeadBar, 2);
				int gi = -1; for (int i = 0; i < Recipe.numRecipes && gi < 0; i++) if (Main.recipe[i].acceptedGroups.Contains(RecipeGroupID.IronBar) && !Main.recipe[i].createItem.IsAir) gi = i;
				var wb = gi >= 0 ? RecipeBook.Evaluate(ab, new[] { gi }, out _) : null;
				var ing = wb?.FirstOrDefault()?.Ingredients.FirstOrDefault(x => x.Group);
				Note($"recipe #{gi} {wb?.FirstOrDefault()?.Result}: group ingredient {ing?.Need} {ing?.Name} (have {ing?.Have}, bag: 3 iron + 2 lead bars)");
				Check("a recipe group shows as 'Any Iron Bar' and counts iron and lead bars together (5)", ing != null && ing.Name == "Any Iron Bar" && ing.Have == 5);
				bag[25] = new Item(); bag[26] = new Item();
				var amb = RecipeBook.CraftItem(ab, "Wall", 1); var unk = RecipeBook.CraftItem(ab, "Zzzqq Thing", 1);
				Check("an ambiguous item name is refused with the matches listed; an unknown one says so (" + amb.Reason.Substring(0, Math.Min(60, amb.Reason.Length)) + ")", !amb.Ok && amb.Reason.Contains("fits") && !unk.Ok && unk.Reason.Contains("no item named"));
				var away = Wait(a, a.GoTo(new Point(X0 + 102, Y0 - 1), true), 60 * 30);
				string far = RecipeBook.Query(ab, "makes", "Wood Wall", null, 5);
				var cf = RecipeBook.CraftItem(ab, "Wood Wall", 1);
				Note($"away from the bench: {far.Replace("\n", " || ")} | craft {R(cf)}");
				Check("away from the bench the recipe shows the station NOT in reach and the craft walks to the placed bench (or is refused naming the Work Bench)", far.Contains("Work Bench (NOT in reach)") && ((cf.Ok && cf.Reason.Contains("walking to the Work Bench")) || (!cf.Ok && cf.Reason.Contains("Work Bench"))));
				if (cf.Ok) { var fin = Wait(a, cf, 60 * 30); Note("the walk to the bench and the craft ended: " + R(fin)); }
			}

			// ---- a dig leaves furniture standing ----
			{
				int fx = X0 + 150;
				for (int x = fx; x <= fx + 12; x++) for (int y = Y0 - 6; y < Y0; y++) SetTile(x, y, TileID.Stone);
				for (int x = fx + 4; x <= fx + 9; x++) for (int y = Y0 - 3; y < Y0; y++) Main.tile[x, y].ClearEverything();
				WorldGen.PlaceTile(fx + 5, Y0 - 1, TileID.Anvils, true, true); WorldGen.PlaceTile(fx + 8, Y0 - 1, TileID.Furnaces, true, true);
				for (int x = fx - 1; x <= fx + 13; x++) for (int y = Y0 - 7; y <= Y0; y++) WorldGen.SquareTileFrame(x, y, true);
				bool placed = Main.tile[fx + 5, Y0 - 1].HasTile && Main.tile[fx + 8, Y0 - 1].HasTile;
				int tA = Main.tile[fx + 5, Y0 - 1].TileType, tF = Main.tile[fx + 8, Y0 - 1].TileType;
				var g = Wait(a, a.GoTo(new Point(fx - 3, Y0 - 1), true), 60 * 60);
				var r = Wait(a, ab.DigTo(new Point(fx + 15, Y0 - 1)), 60 * 120);
				bool dug = !Main.tile[fx + 1, Y0 - 1].HasTile;
				bool intact = Main.tile[fx + 5, Y0 - 1].HasTile && Main.tile[fx + 5, Y0 - 1].TileType == tA && Main.tile[fx + 8, Y0 - 1].HasTile && Main.tile[fx + 8, Y0 - 1].TileType == tF;
				Note($"dig past furniture: {R(r)} | scene placed={placed} (anvil {tA}, furnace {tF}) first stone dug={dug} furniture intact={intact}");
				Check("dig_to digs the stone in front of it but leaves the Iron Anvil and the Furnace standing (" + r.Reason + ")", placed && dug && intact);
				// straight down under the furnace: the floor it stands on is not dug out from under it
				var gf2 = Wait(a, a.GoTo(new Point(fx + 8, Y0 - 1), true), 60 * 30);
				bool floor0 = Main.tile[fx + 8, Y0].HasTile;
				var down = Wait(a, ab.DigTo(new Point(fx + 8, Y0 + 5)), 60 * 60);
				bool floor1 = Main.tile[fx + 8, Y0].HasTile && Main.tile[fx + 8, Y0].TileType == TileID.GrayBrick;
				Note($"dig down under furniture: {R(gf2)} | {R(down)} | floor kept={floor1}, furnace kept={Main.tile[fx + 8, Y0 - 1].HasTile}");
				Check("dig_to straight down refuses to dig out the floor under furniture, naming it (" + down.Reason + ")", floor0 && floor1 && !down.Ok && (down.Reason.Contains("Anvil") || down.Reason.Contains("Furnace")) && Main.tile[fx + 8, Y0 - 1].HasTile);
			}

			// ---- climbing out of a pit by building ----
			{
				int PX = X0 + 164;
				for (int x = PX; x <= PX + 9; x++) for (int y = Y0; y <= Y0 + 12; y++) SetTile(x, y, TileID.Stone);
				for (int x = PX + 4; x <= PX + 5; x++) for (int y = Y0; y <= Y0 + 8; y++) Main.tile[x, y].ClearEverything();
				for (int x = PX - 1; x <= PX + 10; x++) for (int y = Y0 - 1; y <= Y0 + 13; y++) WorldGen.SquareTileFrame(x, y, true);
				var pre = Wait(a, a.GoTo(new Point(PX - 3, Y0 - 1), true), 60 * 60);
				var gd = Wait(a, a.GoTo(new Point(PX + 4, Y0 + 8), true), 60 * 60);
				int depthY = a.FeetTile.Y;
				var up = Wait(a, a.GoTo(new Point(PX + 1, Y0 - 1), true), 60 * 40);
				Note($"into the pit: pre {R(pre)} | {R(gd)} feet y {depthY} | go_to out: {R(up)}");
				Check("go_to out of a pit nine tiles deep is refused with body_build_up named (" + up.Reason + ")", depthY >= Y0 + 6 && !up.Ok && up.Reason.Contains("body_build_up"));
				int plat0 = CountType(bag, ItemID.WoodPlatform);
				var bu = Wait(a, ab.BuildUp(depthY - (Y0 - 1)), 60 * 90);
				Note($"build_up: {R(bu)} feet y {depthY} -> {a.FeetTile.Y}, platforms {plat0} -> {CountType(bag, ItemID.WoodPlatform)}");
				var out1 = Wait(a, a.GoTo(new Point(PX + 1, Y0 - 1), true), 60 * 30);
				Note("walk out after the climb: " + R(out1) + " body at " + a.FeetTile);
				Check("build_up climbs out of the pit with platforms from the bag, and the body then walks out (feet y " + depthY + " -> " + a.FeetTile.Y + ")", bu.Ok && CountType(bag, ItemID.WoodPlatform) < plat0 && out1.Ok && Math.Abs(a.FeetTile.X - (PX + 1)) <= 1);
				// open air: a platform has nothing beside it, and the refusal says so
				var gf = Wait(a, a.GoTo(new Point(X0 + 140, Y0 - 1), true), 60 * 60);
				var air = Wait(a, ab.BuildUp(4), 60 * 30);
				Note($"open air: {R(air)}");
				Check("in open air build_up stacks a platform column to attach to (climbs) or says what a player would still need", air.Ok || air.Reason.Contains("body_place"));
				// the lab's stand-in cleanup: the platform column the climb left in the arena comes down and the body goes back to the ground for the scenes after this one
				for (int cxx = X0 + 134; cxx <= X0 + 146; cxx++) for (int cyy = Y0 - 20; cyy < Y0; cyy++) if (Main.tile[cxx, cyy].HasTile && TileID.Sets.Platforms[Main.tile[cxx, cyy].TileType]) WorldGen.KillTile(cxx, cyy, false, false, true);
				Put(recA, (X0 + 140) * 16, Y0 - 1); Step(10);
				var none = Wait(a, ab.BuildUp(3, "Torch"), 10);
				Check("build_up refuses an item that is neither a platform nor a solid block (" + none.Reason + ")", !none.Ok);
			}
		}
	}
}
