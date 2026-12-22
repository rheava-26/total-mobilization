using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The climb lab (agentlink_test.py --only-move --move-part climb): tall stations carved into one stone mass, to measure how fast an agent body climbs out of a shaft or a cave with what its bag holds.
	/// Shafts 60, 120 and 200 rows deep, two tiles wide (the body fits) and one tile wide (the body has to widen it), each opening into a room at the top; two winding caves (every step a jump, or some steps higher
	/// than a jump). Lab only: inert without LEVY_AGENTLINK_LAB=1 (AgentLinkLab registers it).
	/// </summary>
	public static class AgentClimbLab
	{
		public static void Register() { AgentAdmin.Extra["lab_climb_course"] = Course; }

		private static void Stone(int x, int y) { Tile t = Main.tile[x, y]; t.ClearEverything(); t.HasTile = true; t.TileType = TileID.Stone; t.WallType = WallID.Stone; }
		private static void Open(int x, int y) { Tile t = Main.tile[x, y]; t.ClearEverything(); t.WallType = WallID.Stone; }
		private static void Box(int x0, int x1, int y0, int y1, Action<int, int> f) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) f(x, y); }

		private sealed class St { public string Id; public int X0, W, Depth; public Point Start, Goal; public JObject Extra = new(); }

		/// <summary>
		/// Builds the stations (every call builds them afresh, so what a trial dug, hung or placed is gone). Args: x (left edge, default 600), top (the row of the top rooms' floor, default 360),
		/// only (station ids to build; default all). Returns each station's start (the feet tile at the bottom), goal (the feet tile on the top room's floor), depth and the climb's column.
		/// </summary>
		private static object Course(JObject j)
		{
			int X = (int?)j["x"] ?? 600, T = (int?)j["top"] ?? 360;
			var only = j["only"] is JArray oa ? new HashSet<string>(oa.Select(o => (string)o)) : null;
			RoutePlanner.Edits++;
			var list = new List<St>(); int cx = X;
			const int RoomUp = 8, Below = 6, MaxDepth = 200;
			int yTop = T - RoomUp - 4, yBot = T + MaxDepth + Below;
			bool Want(string id) => only == null || only.Contains(id);
			St Cell(string id, int w)
			{
				var s = new St { Id = id, X0 = cx, W = w };
				cx += w + 2; return s;
			}
			// the whole mass is stone (with a stone wall behind every tile), the stations are carved out of it
			int xMax = X + 6 * 26 + 2 * 42 + 42 + 132 + 10;
			Box(X - 3, xMax + 3, yTop, yBot, Stone);

			foreach (int depth in new[] { 60, 120, 200 })
				foreach (int w in new[] { 2, 1 })
				{
					var s = Cell($"sh{depth}_w{w}", 24); s.Depth = depth;
					if (!Want(s.Id)) continue;
					int x0 = s.X0, sx = x0 + 11, bot = T + depth;
					// the room at the top: 8 rows of air over a stone floor at row T, the shaft's mouth in that floor
					Box(x0 + 1, x0 + 22, T - RoomUp, T - 1, Open);
					// the shaft: w columns from the floor's row down to the bottom row (the body stands on row bot + 1)
					Box(sx, sx + w - 1, T, bot, Open);
					// a 1-wide shaft has a pocket at its bottom the body fits in (two wide, three tall)
					if (w == 1) Box(sx - 1, sx, bot - 2, bot, Open);
					s.Start = new Point(sx, bot); s.Goal = new Point(x0 + 4, T - 1);
					s.Extra["shaft_x"] = sx; s.Extra["shaft_w"] = w; s.Extra["top_feet_row"] = T - 1; s.Extra["mouth"] = new JArray(sx, T);
					list.Add(s);
				}
			// two winding caves: ledges one row thick, alternately open at the right and the left end, the steps between them a jump (cave_zig: every step 5 rows)
			// or, every third step, 8 rows (cave_steep: higher than the body jumps, so a build, a dig or rope is needed there)
			foreach (bool steep in new[] { false, true })
			{
				var s = Cell(steep ? "cave_steep" : "cave_zig", 40);
				if (!Want(s.Id)) continue;
				int x0 = s.X0, x1 = x0 + 37, floorRow = T + 70;   // the bottom floor's solid row
				int[] gaps = Enumerable.Range(0, 13).Select(k => steep && k % 3 == 2 ? 8 : 5).ToArray();
				int rise = gaps.Sum(); int topRow = floorRow - rise;   // the top ledge's solid row
				Box(x0 + 1, x1, topRow - RoomUp, floorRow - 1, Open);
				int row = floorRow; int k2 = 0;
				foreach (int g in gaps)
				{
					row -= g; k2++;
					bool gapRight = k2 % 2 == 1;   // the first ledge is open at its right end: the body walks right along the floor and jumps up there
					if (gapRight) Box(x0 + 1, x1 - 7, row, row, Stone);
					else Box(x0 + 8, x1, row, row, Stone);
				}
				s.Depth = floorRow - 1 - (topRow - 1);
				s.Start = new Point(x0 + 4, floorRow - 1); s.Goal = new Point(x0 + 18, topRow - 1);
				s.Extra["rise"] = rise; s.Extra["steps"] = new JArray(gaps); s.Extra["top_feet_row"] = topRow - 1;
				list.Add(s);
			}
			{
				// an open cavern with no walls behind and nothing beside the climb: a platform or block holds only on the one under it (a pillar), 55 rows up from the floor
				var s = Cell("open60", 40); s.Depth = 55;
				if (Want(s.Id))
				{
					int x0 = s.X0;
					Box(x0 + 1, x0 + 38, T - 8, T + 60, (x, y) => { Tile t = Main.tile[x, y]; t.ClearEverything(); });
					s.Start = new Point(x0 + 19, T + 60); s.Goal = new Point(x0 + 19, T + 5);
					s.Extra["top_feet_row"] = T + 5; s.Extra["shaft_x"] = x0 + 19;
					list.Add(s);
				}
			}
			{
				// the long way down: from the room at the top (home) a corridor runs 95 tiles east, a winding drop of 5-row ledges goes 90 rows down, and a corridor runs back west under home: the body ends
				// right under home with 90 rows of rock between, and the way it came is all walking and jumps (a player's way back up)
				var s = Cell("detour", 130); s.Depth = 90;
				if (Want(s.Id))
				{
					int x0 = s.X0, zx0 = x0 + 100, zx1 = x0 + 125;
					Box(x0 + 1, zx0 - 1, T - 5, T - 1, Open);                 // the top room and the corridor east (floor row T)
					Box(zx0, zx1, T - 5, T + 89, Open);                        // the drop's shaft, 26 wide
					for (int k = 1; k <= 17; k++)
					{
						int row = T + 5 * k;
						if (k % 2 == 1) Box(zx0, zx1 - 7, row, row, Stone); else Box(zx0 + 7, zx1, row, row, Stone);
					}
					Box(x0 + 1, zx0 - 1, T + 86, T + 89, Open);               // the corridor back west at the bottom (floor row T + 90)
					s.Start = new Point(x0 + 5, T + 89); s.Goal = new Point(x0 + 5, T - 1);
					s.Extra["home"] = new JArray(x0 + 5, T - 1); s.Extra["top_feet_row"] = T - 1;
					var wd = new JArray { new JArray(zx0 - 2, T - 1) };   // the walk down: the corridor's end, each ledge's far end (the gap is past it), the floor at the bottom, home's column
					for (int k = 1; k <= 17; k++) wd.Add(new JArray(k % 2 == 1 ? zx1 - 8 : zx0 + 8, T + 5 * k - 1));
					wd.Add(new JArray(zx0 + 9, T + 89)); wd.Add(new JArray(x0 + 5, T + 89));
					s.Extra["way_down"] = wd;
					list.Add(s);
				}
			}
			Box(X - 3, xMax + 3, yTop, yBot, (x, y) => WorldGen.SquareTileFrame(x, y, false));
			return new JObject
			{
				["stations"] = new JArray(list.Select(s => new JObject { ["id"] = s.Id, ["x0"] = s.X0, ["w"] = s.W, ["depth"] = s.Depth, ["start"] = new JArray(s.Start.X, s.Start.Y), ["goal"] = new JArray(s.Goal.X, s.Goal.Y), ["extra"] = s.Extra, ["start_standable"] = TileNav.IsStandable(s.Start.X, s.Start.Y), ["goal_standable"] = TileNav.IsStandable(s.Goal.X, s.Goal.Y) })),
				["box"] = new JArray(X - 3, xMax + 3, yTop, yBot),
			};
		}
	}
}
