using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Work
{
	/// <summary>
	/// What the workers of one claim have SEEN, shared between them: one bit per tile of the claim (a 300 x 200 claim is 7.5 KB), the set of wanted tiles among the seen ones, and a coarse
	/// "stood here" grid for exploring. A tile is seen when it is lit (the same light model the agent perception uses, <see cref="LightModel"/>) and a straight line from the worker's eye reaches it
	/// without crossing a solid block; a Spelunker buff also shows ore, and a Night Owl buff lets a worker see in the dark up to 18 tiles. Nothing outside what was seen is ever a target.
	/// </summary>
	internal sealed class ClaimSight
	{
		public const int Block = 8;
		private readonly Claim _c;
		private readonly ulong[] _bits;
		private readonly byte[] _visited;
		private readonly int _bw, _bh;
		/// <summary>Claim-local indexes (y * W + x) of seen tiles that were wanted when they were seen; re-checked against the world on use.</summary>
		public readonly HashSet<int> Targets = new();
		/// <summary>Tiles a worker could not reach or mine (or that were unsafe): skipped until the stamp passes.</summary>
		public readonly Dictionary<int, uint> Banned = new();
		public int SeenCount;
		/// <summary>Bumped every time something new is seen; a worker that found "nothing to do" looks again when it moves.</summary>
		public int Revision;

		public ClaimSight(Claim c)
		{
			_c = c; _bits = new ulong[(c.W * c.H + 63) / 64];
			_bw = (c.W + Block - 1) / Block; _bh = (c.H + Block - 1) / Block; _visited = new byte[_bw * _bh];
		}

		public int Index(int x, int y) => (y - _c.Y0) * _c.W + (x - _c.X0);
		public Point FromIndex(int i) => new Point(_c.X0 + i % _c.W, _c.Y0 + i / _c.W);
		public bool Seen(int x, int y) { if (!_c.Contains(x, y)) return false; int i = Index(x, y); return (_bits[i >> 6] & (1UL << (i & 63))) != 0; }
		private bool Mark(int i) { ulong m = 1UL << (i & 63); if ((_bits[i >> 6] & m) != 0) return false; _bits[i >> 6] |= m; SeenCount++; return true; }

		public bool Visited(int x, int y) { int bx = (x - _c.X0) / Block, by = (y - _c.Y0) / Block; return bx >= 0 && by >= 0 && bx < _bw && by < _bh && _visited[by * _bw + bx] != 0; }
		public void Visit(int x, int y) { int bx = (x - _c.X0) / Block, by = (y - _c.Y0) / Block; if (bx >= 0 && by >= 0 && bx < _bw && by < _bh) _visited[by * _bw + bx] = 1; }
		public void ForgetVisits() { Array.Clear(_visited, 0, _visited.Length); }

		public bool IsBanned(int x, int y) => Banned.TryGetValue(Index(x, y), out uint until) && Main.GameUpdateCount < until;
		public void Ban(int x, int y, int ticks) { Banned[Index(x, y)] = Main.GameUpdateCount + (uint)ticks; }

		// ------------------------------------------------------------------ what is wanted
		public static bool IsGem(int type) => (type >= TileID.Amethyst && type <= TileID.Diamond) || type == TileID.ExposedGems;

		public static bool Wanted(Claim c, int x, int y)
		{
			Tile t = Main.tile[x, y];
			if (!t.HasTile || t.IsActuated) return false;
			int type = t.TileType;
			if (TileID.Sets.Ore[type]) return true;
			if (c.Take >= ClaimTake.OresGems && IsGem(type)) return true;
			if (c.Take == ClaimTake.Everything) return Main.tileSolid[type] && !Main.tileSolidTop[type] && !Main.tileContainer[type] && !Main.tileFrameImportant[type];
			return false;
		}

		/// <summary>The claim's rules changed: everything already seen is looked at again for what is wanted now, and the bans are lifted.</summary>
		public void Rescan()
		{
			Targets.Clear(); Banned.Clear();
			for (int i = 0; i < _c.W * _c.H; i++)
			{
				if ((_bits[i >> 6] & (1UL << (i & 63))) == 0) continue;
				Point p = FromIndex(i);
				if (Wanted(_c, p.X, p.Y)) Targets.Add(i);
			}
			Revision++;
		}

		// ------------------------------------------------------------------ looking
		private static readonly List<Vector2> _lights = new();

		/// <summary>One worker looks around. <paramref name="eye"/> is the worker's head in world pixels; <paramref name="carriesLight"/> is a torch, glowstick, mining helmet or the Shine buff.</summary>
		public int Look(Vector2 eye, bool carriesLight, bool spelunker, bool nightOwl)
		{
			int ex = (int)(eye.X / 16f), ey = (int)(eye.Y / 16f);
			const int RX = 34, RY = 22;
			int bx0 = Math.Max(_c.X0, ex - RX), bx1 = Math.Min(_c.X1, ex + RX), by0 = Math.Max(_c.Y0, ey - RY), by1 = Math.Min(_c.Y1, ey + RY);
			if (bx0 > bx1 || by0 > by1) return 0;
			// spread everything the worker could see in a light field (a torch it carries lights its own surroundings)
			_lights.Clear(); if (carriesLight) _lights.Add(eye);
			int pad = LightModel.Seen > 0 ? 24 : 24;
			var field = LightModel.Compute(bx0 - pad, by0 - pad, bx1 - bx0 + 1 + 2 * pad, by1 - by0 + 1 + 2 * pad, _lights);
			int found = 0;
			for (int y = by0; y <= by1; y++)
				for (int x = bx0; x <= bx1; x++)
				{
					int i = Index(x, y);
					if ((_bits[i >> 6] & (1UL << (i & 63))) != 0) continue;
					Tile t = Main.tile[x, y];
					int dx = Math.Abs(x - ex), dy = Math.Abs(y - ey);
					bool spel = spelunker && t.HasTile && dx <= 40 && dy <= 40 && (TileID.Sets.Ore[t.TileType] || (_c.Take >= ClaimTake.OresGems && IsGem(t.TileType)));
					bool lit = field.Lit(x, y) || (nightOwl && dx <= 18 && dy <= 18);
					if (!lit && !spel) continue;
					if (!spel && !Visible(ex, ey, x, y)) continue;
					if (Mark(i)) { found++; if (Wanted(_c, x, y)) Targets.Add(i); }
				}
			if (found > 0) Revision++;
			return found;
		}

		/// <summary>A tile is seen when a straight line reaches it, or reaches an open tile beside it (the face of a wall is seen along its length, as a player sees it).</summary>
		private static bool Visible(int ex, int ey, int x, int y)
		{
			if (Clear(ex, ey, x, y)) return true;
			if (!SolidBlock(x, y)) return false;
			return (!SolidBlock(x - 1, y) && Clear(ex, ey, x - 1, y)) || (!SolidBlock(x + 1, y) && Clear(ex, ey, x + 1, y)) || (!SolidBlock(x, y - 1) && Clear(ex, ey, x, y - 1)) || (!SolidBlock(x, y + 1) && Clear(ex, ey, x, y + 1));
		}

		/// <summary>True when the line from tile (x0,y0) to (x1,y1) crosses no solid block before the last tile.</summary>
		public static bool Clear(int x0, int y0, int x1, int y1)
		{
			int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx - dy;
			int x = x0, y = y0;
			while (x != x1 || y != y1)
			{
				int e2 = 2 * err;
				if (e2 > -dy) { err -= dy; x += sx; }
				if (e2 < dx) { err += dx; y += sy; }
				if (x == x1 && y == y1) return true;
				if (SolidBlock(x, y)) return false;
			}
			return true;
		}

		private static bool SolidBlock(int x, int y)
		{
			Tile t = Main.tile[x, y];
			return t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
		}
	}
}
