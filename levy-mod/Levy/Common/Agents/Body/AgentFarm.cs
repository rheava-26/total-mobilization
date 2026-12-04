using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Levy.Common.Agents.Body
{
	/// <summary>Trees and plants: shake a tree (vanilla's WorldGen.ShakeTree on the trunk, the body at its foot), cut grass and herbs with a held weapon or tool so they drop their seeds, plant a seed, harvest a bloomed herb.</summary>
	internal static class AgentFarm
	{
		public static long Shakes, Cuts, Harvests;
		public static bool IsHerb(int type) => type == TileID.ImmatureHerbs || type == TileID.MatureHerbs || type == TileID.BloomingHerbs;
		public static string Stage(int type) => type == TileID.ImmatureHerbs ? "immature (still growing)" : type == TileID.MatureHerbs ? "grown but not blooming (it blooms at its own hour: Daybloom by day, Moonglow at night, Blinkroot in the dark, Deathweed in blood or corruption...)" : "in bloom";
		/// <summary>A held tool to cut with: a sword or any melee swing, else a pickaxe or axe.</summary>
		public static int CutTool(Item[] bag)
		{
			for (int i = 0; i < AgentInventory.CursorSlot; i++) { var it = bag[i]; if (!it.IsAir && it.pick > 0) return i; } // a pickaxe reaches a full tool range
			for (int i = 0; i < AgentInventory.CursorSlot; i++) { var it = bag[i]; if (!it.IsAir && it.damage > 0 && it.useStyle == ItemUseStyleID.Swing && it.axe == 0) return i; } // else a sword at arm's length
			return -1;
		}
		public static int SeedSlot(Item[] bag, int want)
		{
			for (int i = 0; i < AgentInventory.CursorSlot; i++)
			{
				var it = bag[i]; if (it.IsAir) continue;
				if (want > 0 ? it.type == want : (it.createTile == TileID.ImmatureHerbs || it.createTile == TileID.Saplings || it.type == ItemID.Acorn)) return i;
			}
			return -1;
		}
	}

	internal sealed class ShakeAction : AgentAction
	{
		private readonly Point _t; private int _before;
		public ShakeAction(Point t) { _t = t; }
		public override string Name => "shake_tree";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			if (!WorldGen.InWorld(_t.X, _t.Y, 10)) return Fail("the tile is outside the world");
			var t = Main.tile[_t.X, _t.Y];
			if (!t.HasTile || t.TileType != TileID.Trees) return Fail($"({_t.X},{_t.Y}) is not a tree trunk" + (t.HasTile ? $" (it is {AgentWorld.TileName(t.TileType)})" : " (it is empty)"));
			if (!AgentWorld.InReach(b.Npc.NPC.position, _t.X, _t.Y, 0)) return Fail("out of reach of the trunk; walk to the tree first");
			var fld = typeof(WorldGen).GetField("numTreeShakes", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
			int shakes0 = fld?.GetValue(null) is int v0 ? v0 : -1; int items0 = Count();
			var m = typeof(WorldGen).GetMethod("ShakeTree", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
			if (m == null) return Fail("this game version has no tree shaking");
			m.Invoke(null, new object[] { _t.X, _t.Y });
			AgentFarm.Shakes++;
			int gained = Count() - items0;
			int shakes1 = fld?.GetValue(null) is int v1 ? v1 : -1;
			if (shakes0 >= 0 && shakes1 == shakes0 && gained <= 0) return Ok("nothing happened: vanilla lets each tree be shaken once a day, and this one has been (try another tree after the next dawn)");
			return Ok(gained > 0 ? $"shook the tree: {gained} thing(s) fell (the bag picks them up)" : "shook the tree: nothing fell (a shake drops something only by chance; each tree can be shaken once a day)");
		}
		private static int Count() { int c = 0; for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active) c++; return c; }
	}
}
