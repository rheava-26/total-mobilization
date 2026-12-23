using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Map;
using Terraria.ModLoader;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>World questions the body actions ask: reach (vanilla's own range rule), where to stand to reach a tile, tile names, the best tool in the bag, the pick power a tile needs.</summary>
	public static class AgentWorld
	{
		public const int W = SoldierNPC.BodyWidth, H = SoldierNPC.BodyHeight;

		/// <summary>Vanilla's reach rule (Player.IsTargetTileInItemRange) for a body whose top-left is <paramref name="pos"/>.</summary>
		public static bool InReach(Vector2 pos, int tx, int ty, int tileBoost = 0, int blockRange = 0)
		{
			int rx = Player.tileRangeX + tileBoost + blockRange, ry = Player.tileRangeY + tileBoost + blockRange;
			return pos.X / 16f - rx <= tx && (pos.X + W) / 16f + rx - 1f >= tx && pos.Y / 16f - ry <= ty && (pos.Y + H) / 16f + ry - 2f >= ty;
		}

		public static Vector2 TopLeftFromBottom(Vector2 bottom) => new Vector2(bottom.X - W / 2f, bottom.Y - H);

		/// <summary>
		/// A standable spot from which the tile is in reach, nearest to the body first; false when none is within 8 tiles. <paramref name="notOn"/>: the stand must not cover the target itself (placing a block
		/// over the body's own space is refused by vanilla).
		/// </summary>
		public static bool StandFor(Vector2 bodyBottom, int tx, int ty, int tileBoost, bool notOn, out Point stand)
		{
			// a stand comfortably inside reach first (the body stops within a few pixels of it), then one at the edge
			return StandFor(bodyBottom, tx, ty, tileBoost - 1, notOn, out stand, true) || StandFor(bodyBottom, tx, ty, tileBoost, notOn, out stand, true);
		}

		private static bool StandFor(Vector2 bodyBottom, int tx, int ty, int tileBoost, bool notOn, out Point stand, bool _)
		{
			stand = default;
			float best = float.MaxValue; bool found = false;
			for (int dx = -8; dx <= 8; dx++)
				for (int dy = -8; dy <= 8; dy++)
				{
					int x = tx + dx, y = ty + dy;
					if (!TileNav.InBounds(x, y) || !TileNav.IsStandable(x, y)) continue;
					Vector2 b = TileNav.BottomCentre(x, y);
					if (!InReach(TopLeftFromBottom(b), tx, ty, tileBoost)) continue;
					if (notOn && CoversTile(TopLeftFromBottom(b), tx, ty)) continue;
					float d = Vector2.DistanceSquared(b, bodyBottom);
					if (d < best) { best = d; stand = new Point(x, y); found = true; }
				}
			return found;
		}

		public static bool CoversTile(Vector2 topLeft, int tx, int ty)
		{
			var r = new Rectangle((int)topLeft.X, (int)topLeft.Y, W, H);
			return r.Intersects(new Rectangle(tx * 16, ty * 16, 16, 16));
		}

		public static string TileName(int x, int y)
		{
			if (!WorldGen.InWorld(x, y)) return "outside the world";
			Tile t = Main.tile[x, y];
			if (!t.HasTile) return t.WallType > 0 ? WallName(t.WallType) + " wall (no block)" : "air";
			return TileName(t.TileType, x, y);
		}

		public static string TileName(int type, int x = -1, int y = -1)
		{
			// the map's names need the map data, which a dedicated server never loads: the name of the item that places the tile instead (Work Bench, Hellstone); a few tiles have none
			if (_tileItemName == null)
			{
				var d = new Dictionary<int, string>();
				for (int i = 1; i < ItemLoader.ItemCount; i++) if (ContentSamples.ItemsByType.TryGetValue(i, out Item smp) && smp != null && smp.createTile >= 0 && !d.ContainsKey(smp.createTile)) d[smp.createTile] = smp.Name;
				_tileItemName = d;
			}
			// grass and cactus are placed by seeds and odd items ("Jungle Grass Seeds", "Rolling Cactus"): the tile's own name reads right
			if (type >= 0 && type < TileID.Count && (TileID.Sets.Grass[type] || type == TileID.Cactus) && TileID.Search.TryGetName(type, out string gname)) return System.Text.RegularExpressions.Regex.Replace(gname, "(?<=[a-z])(?=[A-Z])", " ");
			if (_tileItemName.TryGetValue(type, out string byItem) && (byItem.EndsWith(" Wand") || byItem.EndsWith(" Seeds")) && type < TileID.Count && TileID.Search.TryGetName(type, out string wname)) return System.Text.RegularExpressions.Regex.Replace(wname, "(?<=[a-z])(?=[A-Z])", " "); // a tile placed by a wand or seeds (Living Wood, Leaf Block, grass): its own name
			if (byItem != null) return byItem; // the item that places it: "Work Bench", "Hellstone" (a dedicated server has no map names)
			var mt = TileLoader.GetTile(type);
			if (mt != null) return mt.Name;
			return TileID.Search.TryGetName(type, out string s) ? s : "tile " + type;
		}

		private static Dictionary<int, string> _tileItemName;

		public static string WallName(int type)
		{
			var mw = WallLoader.GetWall(type);
			if (mw != null) return mw.Name;
			return WallID.Search.TryGetName(type, out string s) ? s : "wall " + type;
		}

		public static string ItemName(int type) => type > 0 && type < ItemLoader.ItemCount ? Lang.GetItemNameValue(type) : "item " + type;

		public enum ToolKind { Pick, Axe, Hammer }

		/// <summary>The best tool of a kind in the bag (highest power; the faster one on a tie). -1 when none.</summary>
		public static int BestTool(Item[] bag, ToolKind k)
		{
			int best = -1, bestPow = 0, bestTime = int.MaxValue;
			if (bag == null) return best;
			for (int i = 0; i < AgentInventory.CursorSlot && i < bag.Length; i++) // a stub body's bag can be shorter than a player's (Climber.Kit asks it for every go_to's progress)
			{
				Item it = bag[i]; if (it == null || it.IsAir) continue;
				int pow = k == ToolKind.Pick ? it.pick : k == ToolKind.Axe ? it.axe : it.hammer;
				if (pow <= 0) continue;
				if (pow > bestPow || (pow == bestPow && it.useTime < bestTime)) { best = i; bestPow = pow; bestTime = it.useTime; }
			}
			return best;
		}

		public static int Power(Item it, ToolKind k) => k == ToolKind.Pick ? it.pick : k == ToolKind.Axe ? it.axe * 5 : it.hammer;

		private static MethodInfo _pickDamage;

		/// <summary>
		/// The lowest pick power (in steps of 5, up to 250) at which vanilla's own GetPickaxeDamage (modded tiles' MinPick and PickPowerCheck included) does any damage to the tile, or -1 when no pickaxe can.
		/// Asked of the body's dummy, read-only (the hit buffer entry it touches is the one the swing would use).
		/// </summary>
		public static int RequiredPickPower(Player d, int x, int y)
		{
			_pickDamage ??= typeof(Player).GetMethod("GetPickaxeDamage", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			if (_pickDamage == null) return 0;
			Tile t = Main.tile[x, y];
			int buf = d.hitTile.HitObject(x, y, 1);
			for (int p = 5; p <= 250; p += 5)
			{
				int dmg = (int)_pickDamage.Invoke(d, new object[] { x, y, p, buf, t });
				if (dmg > 0) return p;
			}
			return -1;
		}

		/// <summary>Traps and explosives within r tiles of a tile, named with their tiles ("Explosives at (x,y)"), or null. A body does not walk onto them and a dig does not break them; naming them says what is in the way.</summary>
		public static string Hazards(int cx, int cy, int r)
		{
			var l = new List<string>();
			for (int x = cx - r; x <= cx + r && l.Count < 4; x++)
				for (int y = cy - r; y <= cy + r && l.Count < 4; y++)
				{
					if (!TileNav.InBounds(x, y)) continue; Tile t = Main.tile[x, y]; if (!t.HasTile) continue;
					ushort ty = t.TileType;
					if (ty == TileID.Explosives) l.Add($"Explosives at ({x},{y})");
					else if (ty == TileID.LandMine) l.Add($"a Land Mine at ({x},{y})");
					else if (ty == TileID.PressurePlates) l.Add($"a pressure plate at ({x},{y})");
					else if (ty == TileID.Traps) l.Add($"a trap at ({x},{y})");
				}
			return l.Count == 0 ? null : string.Join(", ", l);
		}

		/// <summary>A standing tile whose body column (feet and the two tiles above) is mostly under water.</summary>
		public static bool Wet(int x, int y)
		{
			int w = 0;
			for (int k = 0; k < 3; k++) { if (!TileNav.InBounds(x, y - k)) continue; Tile t = Main.tile[x, y - k]; if (t.LiquidAmount >= 60 && t.LiquidType == LiquidID.Water) w++; }
			return w >= 2;
		}

		/// <summary>The nearest standable tile within r tiles of (cx,cy) that is not under water (a water column traps a body); falls back to the nearest wet one (wet = true).</summary>
		public static bool NearestDry(int cx, int cy, int r, out Point found, out bool wet)
		{
			found = default; wet = false; float best = float.MaxValue; bool any = false; float bestWet = float.MaxValue; Point pw = default; bool anyWet = false;
			for (int dx = -r; dx <= r; dx++) for (int dy = -r; dy <= r; dy++)
			{
				int x = cx + dx, y = cy + dy; if (!TileNav.InBounds(x, y) || !TileNav.IsStandable(x, y)) continue;
				float d = dx * dx + dy * dy;
				if (Wet(x, y)) { if (d < bestWet) { bestWet = d; pw = new Point(x, y); anyWet = true; } }
				else if (d < best) { best = d; found = new Point(x, y); any = true; }
			}
			if (any) return true;
			if (anyWet) { found = pw; wet = true; return true; }
			return false;
		}

		/// <summary>Why a body cannot walk to <paramref name="goal"/> (a standing tile), from what the ground looks like; used when the route planner and the march gave up. Always names a way out.</summary>
		public static string WhyNoPath(Vector2 bodyBottom, Point goal, int jumpTiles, bool wings)
		{
			Point me = TileNav.FeetTile(bodyBottom);
			if (!TileNav.InBounds(goal.X, goal.Y)) return "the goal is outside the world";
			Tile gt = Main.tile[goal.X, goal.Y];
			if (TileNav.IsSolid(goal.X, goal.Y)) return $"the goal tile ({goal.X},{goal.Y}) is inside {TileName(goal.X, goal.Y)}; mine it (Mine) or pick the open tile above it";
			if (TileNav.HasLava(goal.X, goal.Y) || TileNav.HasLava(goal.X, goal.Y + 1)) return $"blocked by lava at the goal ({goal.X},{goal.Y}); fill it, bridge it with platforms, or drink an Obsidian Skin potion";
			// lava on the way (straight line, feet height)
			int sx = Math.Sign(goal.X - me.X);
			for (int x = me.X; sx != 0 && x != goal.X; x += sx)
				for (int y = Math.Min(me.Y, goal.Y) - 1; y <= Math.Max(me.Y, goal.Y) + 2; y++)
					if (TileNav.InBounds(x, y) && Main.tile[x, y].LiquidAmount > 0 && Main.tile[x, y].LiquidType == LiquidID.Lava) return $"blocked by lava at ({x},{y}) on the way; bridge it with platforms (Place) or go around";
			// a floor under the goal?
			int below = 0; while (below < 40 && TileNav.InBounds(goal.X, goal.Y + 1 + below) && !TileNav.IsFloor(goal.X, goal.Y + 1 + below)) below++;
			if (below > 0) return $"no floor under the goal: the first ground is {below} tiles below ({goal.X},{goal.Y}); place a platform at ({goal.X},{goal.Y + 1}) or choose a tile on the ground";
			int rise = me.Y - goal.Y;
			if (rise > jumpTiles && !wings) return $"no path: the goal is {rise} tiles up and the body jumps {jumpTiles}; climb with body_build_up (platforms from the bag, {rise} tiles, against a wall), body_dig_to (a staircase through the ground), a rope (body_climb_rope) or a hook";
			// a solid wall on the straight line at body height
			for (int x = me.X + sx; sx != 0 && x != goal.X; x += sx)
			{
				int y = me.Y + (int)Math.Round((goal.Y - me.Y) * (double)(x - me.X) / (goal.X - me.X));
				int solid = 0; for (int yy = y - 2; yy <= y; yy++) if (TileNav.InBounds(x, yy) && TileNav.IsSolid(x, yy)) solid++;
				if (solid >= 2)
				{
					int h = 0; for (int yy = y; yy > y - 60 && TileNav.InBounds(x, yy) && TileNav.IsSolid(x, yy); yy--) h++;
					if (h > jumpTiles || h >= 60) return $"no path: a wall of {TileName(x, y - 1)} at ({x},{y - 1}) is {h} tiles high and the body jumps {jumpTiles}; mine through it (body_mine, body_dig_to), or climb it with body_build_up";   // (a wall the body jumps is not the reason)
				}
				// a gap with no floor for 3+ tiles on the way
				int gapStart = x, gap = 0;
				while (gap < 60 && TileNav.InBounds(gapStart + gap * sx, y + 1) && !TileNav.IsFloor(gapStart + gap * sx, y + 1) && !TileNav.IsFloor(gapStart + gap * sx, y + 2) && !TileNav.IsFloor(gapStart + gap * sx, y + 3)) gap++;
				if (gap >= 6) return $"no path: a gap {gap} tiles wide starts at ({gapStart},{y + 1}); place platforms across it (BridgeTo) or go around";
			}
			int drop = goal.Y - me.Y;
			if (drop > 25) return $"the goal is {drop} tiles down; a fall that far hurts: dig down in steps, hang a rope, or place platforms";
			string hz = Hazards(goal.X, goal.Y, 6) ?? Hazards(me.X, me.Y, 6);
			if (hz != null) return $"the route planner found no way from ({me.X},{me.Y}) to ({goal.X},{goal.Y}); {hz} is near and the body does not walk onto traps (dig around it, or break it from range)";
			return $"the route planner found no way from ({me.X},{me.Y}) to ({goal.X},{goal.Y}) with this body's jump ({jumpTiles} tiles){(wings ? " and wings" : "")}; try a nearer goal, dig (DigTo), or bridge (BridgeTo)";
		}
	}
}
