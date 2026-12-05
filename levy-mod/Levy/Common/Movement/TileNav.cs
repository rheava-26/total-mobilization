using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Levy.Common.Movement
{
	/// <summary>
	/// Tile queries shared by the movement reflexes, the pathfinder and the travel helpers. A body is 20×42 px, so it
	/// needs three clear tile rows above its floor. Platforms are floors but never walls; closed doors are passable
	/// (the body opens them on the way). OWNED BY THE MOVEMENT AGENT.
	/// </summary>
	public static class TileNav
	{
		public static bool InBounds(int x, int y) => x >= 5 && y >= 5 && x < Main.maxTilesX - 5 && y < Main.maxTilesY - 5;

		public static bool IsClosedDoor(Tile t) => t.HasUnactuatedTile && (TileLoader.IsClosedDoor(t) || t.TileType == TileID.TallGateClosed);

		/// <summary>A wall: a tile the body cannot pass through. Platforms and closed doors are not solid here.</summary>
		public static bool IsSolid(int x, int y)
		{
			if (!InBounds(x, y)) return true;
			Tile t = Main.tile[x, y];
			if (!t.HasUnactuatedTile) return false;
			ushort type = t.TileType;
			if (!Main.tileSolid[type] || Main.tileSolidTop[type]) return false;
			return !IsClosedDoor(t);
		}

		/// <summary>Solid ground or a platform: something feet can rest on.</summary>
		public static bool IsFloor(int x, int y)
		{
			if (!InBounds(x, y)) return false;
			Tile t = Main.tile[x, y];
			if (VFloorN != 0 && IsBoxFloor(x, y)) return true;
			if (!t.HasUnactuatedTile || IsClosedDoor(t)) return false;
			ushort type = t.TileType;
			return Main.tileSolid[type] || Main.tileSolidTop[type];
		}

		/// <summary>
		/// The bottom walls of the Calamity arena boxes that are up, as floor rows: a body rests on a wall (Common/Compat/Calamity/ArenaBoxSystem.cs) where the tiles under it may be empty air, so a planner that read tiles alone saw a cliff
		/// and froze on it. Refreshed once a tick by ArenaBoxSystem; empty (one int compare per query) with no box up.
		/// </summary>
		internal static int VFloorN; private static readonly int[] VFloorRow = new int[4], VFloorX0 = new int[4], VFloorX1 = new int[4];
		internal static void SetBoxFloors(int n) { VFloorN = n; }
		internal static void SetBoxFloor(int i, int row, int x0, int x1) { VFloorRow[i] = row; VFloorX0[i] = x0; VFloorX1[i] = x1; }
		private static bool IsBoxFloor(int x, int y) { for (int i = 0; i < VFloorN; i++) if (y == VFloorRow[i] && x >= VFloorX0[i] && x <= VFloorX1[i]) return true; return false; }

		/// <summary>A platform-like tile (solid top only): the body can drop through it.</summary>
		public static bool IsPlatform(int x, int y)
		{
			if (!InBounds(x, y)) return false;
			Tile t = Main.tile[x, y];
			return t.HasUnactuatedTile && Main.tileSolidTop[t.TileType];
		}

		/// <summary>PARITY (agent body, lava-immune): while a lava-proof body is being planned or walked, lava is not a wall. 0 = lava blocks (every normal levy, always); int.MaxValue = Obsidian Skin / Lava Waders (any lava); a smaller
		/// number = a Lava Charm (lava only where it is at most that many tiles across in its row, a ford the charm's time covers). Set by RoutePlanner / Pathfinder from MovementAbilities.LavaAllow and by SoldierNPC.AI for that body; always restored.</summary>
		public static int LavaAllow;

		public static bool HasLava(int x, int y)
		{
			if (!InBounds(x, y)) return false;
			Tile t = Main.tile[x, y];
			if (!(t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava)) return false;
			return LavaAllow == 0 || (LavaAllow != int.MaxValue && LavaRun(x, y) > LavaAllow);
		}

		/// <summary>Tiles of lava in row y through x (both ways, capped), for the Lava Charm's ford rule.</summary>
		private static int LavaRun(int x, int y)
		{
			int n = 1;
			for (int d = 1; d <= 40 && InBounds(x - d, y); d++) { Tile t = Main.tile[x - d, y]; if (t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava) n++; else break; }
			for (int d = 1; d <= 40 && InBounds(x + d, y); d++) { Tile t = Main.tile[x + d, y]; if (t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava) n++; else break; }
			return n;
		}

		public static bool HasLiquid(int x, int y)
		{
			if (!InBounds(x, y)) return false;
			return Main.tile[x, y].LiquidAmount > 0;
		}

		/// <summary>Water, honey or shimmer deep enough to swim in.</summary>
		public static bool IsDeepWater(int x, int y)
		{
			if (!InBounds(x, y)) return false;
			Tile t = Main.tile[x, y];
			return t.LiquidAmount > LevyConstants.Movement.DeepWaterLiquid && t.LiquidType != LiquidID.Lava;
		}

		/// <summary>The first row in [r0, r1] of column x that holds a floor (a solid tile or a platform, not a closed door) or lava, one tile read per row; int.MaxValue when none. <paramref name="lava"/> says it was lava.</summary>
		public static int FirstFloorOrLava(int x, int r0, int r1, out bool lava)
		{
			lava = false;
			for (int r = r0; r <= r1; r++)
			{
				if (!InBounds(x, r)) return r;
				Tile t = Main.tile[x, r];
				if (t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava && (LavaAllow == 0 || HasLava(x, r))) { lava = true; return r; }
				if (t.HasUnactuatedTile)
				{
					ushort type = t.TileType;
					if ((Main.tileSolid[type] || Main.tileSolidTop[type]) && !IsClosedDoor(t)) return r;
				}
			}
			return int.MaxValue;
		}

		/// <summary>The three body cells with their feet in tile (x, y) hold no wall and no lava.</summary>
		public static bool IsBodyClear(int x, int y)
			=> !IsSolid(x, y) && !IsSolid(x, y - 1) && !IsSolid(x, y - 2) && !HasLava(x, y) && !HasLava(x, y - 1) && !HasLava(x, y - 2);

		/// <summary>The body can stand with its feet in tile (x, y): clear body cells over a floor that is not lava.</summary>
		public static bool IsStandable(int x, int y) => IsBodyClear(x, y) && IsFloor(x, y + 1) && !HasLava(x, y + 1);

		/// <summary>World position of the bottom-centre of a body standing with its feet in tile (x, y).</summary>
		public static Vector2 BottomCentre(int x, int y) => new Vector2(x * 16 + 8, (y + 1) * 16);

		/// <summary>The tile that holds the feet of a body whose bottom edge is at <paramref name="bottom"/>.</summary>
		public static Point FeetTile(Vector2 bottom) => new Point((int)(bottom.X / 16f), (int)((bottom.Y - 1f) / 16f));

		/// <summary>Nearest standable tile within <paramref name="radius"/> tiles of (cx, cy), searched ring by ring. False if none.</summary>
		public static bool NearestStandable(int cx, int cy, int radius, out Point found)
		{
			for (int r = 0; r <= radius; r++)
			{
				for (int dy = -r; dy <= r; dy++)
				{
					for (int dx = -r; dx <= r; dx++)
					{
						if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != r) continue;
						int x = cx + dx, y = cy + dy;
						if (!InBounds(x, y) || !IsStandable(x, y)) continue;
						found = new Point(x, y);
						return true;
					}
				}
			}
			found = new Point(cx, cy);
			return false;
		}

		/// <summary>
		/// How far a body whose feet are in row <paramref name="feetY"/> would fall in column <paramref name="x"/>, in tiles.
		/// Returns -1 when no floor lies within <see cref="LevyConstants.Movement.FallScanTiles"/>, -2 when lava is in the way.
		/// </summary>
		public static int DropDepth(int x, int feetY)
		{
			for (int ty = feetY + 1; ty <= feetY + LevyConstants.Movement.FallScanTiles; ty++)
			{
				if (HasLava(x, ty)) return -2;
				if (IsFloor(x, ty)) return ty - (feetY + 1);
			}
			return -1;
		}
	}
}
