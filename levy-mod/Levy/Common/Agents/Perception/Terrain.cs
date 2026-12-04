using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Levy.Common.Agents.Perception
{
	/// <summary>
	/// Terrain hints from the lit part of the screen, in the words a player would use: what is to the W and E at body height (open, a wall of what, darkness),
	/// what is underfoot (ground, a drop, a shaft), shafts and chasms going down nearby, and which side has open cave.
	/// </summary>
	public static class Terrain
	{
		public static List<string> Hints(AgentView v, Vector2 body)
		{
			var h = new List<string>();
			var f = v.Light;
			int bx = (int)(body.X / 16f), by = (int)(body.Y / 16f);
			foreach (int dir in new[] { -1, 1 })
			{
				string side = dir < 0 ? "W" : "E";
				int x = bx, steps = 0; string what = null;
				for (steps = 1; steps <= 58; steps++)
				{
					x = bx + dir * steps;
					if (!InWorld(x, by)) { what = "the world's edge"; break; }
					bool anyLit = f.Lit(x, by) || f.Lit(x, by - 1) || f.Lit(x, by + 1);
					if (!anyLit) { what = "darkness"; break; }
					Tile a = Main.tile[x, by], b = Main.tile[x, by - 1];
					if (Solid(a) && Solid(b)) { what = WorldScan.TileName(a.TileType) + " wall"; break; }
					if (a.LiquidAmount > 128 && a.LiquidType == LiquidID.Lava) { what = "lava"; break; }
				}
				if (what == null) h.Add($"open {side} 58+ tiles");
				else if (what == "darkness") h.Add(steps <= 2 ? $"dark {side}" : $"open {side} {steps} tiles, then darkness");
				else h.Add($"{what} {side} at {steps} tiles");
			}
			// underfoot
			int feet = by + 2, drop = 0;
			for (drop = 0; drop < 60; drop++)
			{
				int y = feet + drop; if (!InWorld(bx, y)) break;
				Tile t = Main.tile[bx, y];
				if (Solid(t) || (t.HasTile && Main.tileSolidTop[t.TileType])) break;
				if (!f.Lit(bx, y)) { drop = -drop - 1; break; }
			}
			if (drop == 0) h.Add("standing on " + WorldScan.TileName(Main.tile[bx, Math.Min(Main.maxTilesY - 1, feet)].TileType));
			else if (drop < 0) h.Add($"drop below, {-drop - 1}+ tiles into darkness");
			else if (drop >= 60) h.Add("long fall below, 60+ tiles");
			else h.Add($"drop of {drop} tiles below");
			// shafts and chasms within the screen: vertical runs of lit open tiles, 14+ deep, starting no higher than the body
			int bestX = int.MinValue, bestDepth = 0, bestW = 0;
			for (int x = v.Rect.Left; x < v.Rect.Right; x++)
			{
				if (!InWorld(x, by)) continue;
				int run = 0;
				for (int y = Math.Max(v.Rect.Top, by - 4); y < v.Rect.Bottom; y++)
				{
					if (!InWorld(x, y)) break;
					Tile t = Main.tile[x, y];
					if (!Solid(t) && f.Lit(x, y)) { run++; if (run >= 14 && (bestX == int.MinValue || Math.Abs(x - bx) < Math.Abs(bestX - bx) && run >= bestDepth / 2)) { if (run > bestDepth || Math.Abs(x - bx) < Math.Abs(bestX - bx)) { bestX = x; bestDepth = run; } } }
					else if (run > 0 && Solid(t)) break;
				}
			}
			if (bestX != int.MinValue)
			{
				int w = 0; for (int x = bestX; x < bestX + 30 && InWorld(x, by + 6) && !Solid(Main.tile[x, by + 6]); x++) w++;
				bestW = w;
				h.Add($"{(bestW > 8 ? "chasm" : "shaft")} down at x={bestX} ({bestDepth}+ tiles deep, {SideOf(bestX - bx)})");
			}
			// open cave
			int airW = v.Counts.TryGetValue("air_w", out int aw) ? aw : 0, airE = v.Counts.TryGetValue("air_e", out int ae) ? ae : 0;
			if (by > Main.worldSurface)
			{
				if (airW > 250) h.Add($"open cave W (~{airW} open tiles lit)");
				if (airE > 250) h.Add($"open cave E (~{airE} open tiles lit)");
			}
			else
			{
				int gw = Ground(bx - 30), ge = Ground(bx + 30), g0 = Ground(bx);
				if (g0 > 0 && gw > 0 && f.Lit(bx - 30, gw - 1)) h.Add(gw < g0 - 6 ? "ground rises W" : gw > g0 + 6 ? "ground falls away W" : "ground level W");
				if (g0 > 0 && ge > 0 && f.Lit(bx + 30, ge - 1)) h.Add(ge < g0 - 6 ? "ground rises E" : ge > g0 + 6 ? "ground falls away E" : "ground level E");
			}
			return h;
		}

		private static string SideOf(int dx) => dx == 0 ? "right here" : $"{Math.Abs(dx)} tiles {(dx < 0 ? "W" : "E")}";
		private static int Ground(int x)
		{
			if (x < 1 || x >= Main.maxTilesX - 1) return -1;
			for (int y = 40; y < Main.worldSurface + 50 && y < Main.maxTilesY - 1; y++) if (Solid(Main.tile[x, y])) return y;
			return -1;
		}
		public static bool InWorld(int x, int y) => x > 1 && y > 1 && x < Main.maxTilesX - 2 && y < Main.maxTilesY - 2;
		public static bool Solid(Tile t) => t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType] && !t.IsActuated;
	}
}
