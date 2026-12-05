using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Body;
using Levy.Common.Movement;

namespace Levy.Common.Work
{
	/// <summary>One step of a tunnel plan: the feet cell the body ends up in, and the solid blocks that must go first.</summary>
	internal sealed class TunnelStep
	{
		public Point Cell;
		public readonly List<Point> Clear = new();
		public bool Fall;
	}

	internal sealed class TunnelPlan
	{
		public Point Start;
		public readonly List<TunnelStep> Steps = new();
		public Point Target;      // the ore tile (ToOre) or the cell of the open area to join
		public bool ToOre;
		public int Cost, DigTiles, WalkTiles;
	}

	/// <summary>
	/// The planning grid of one worker over its claim (plus a margin): what it can walk to (a directed search over standing cells: walk, step up to 3 tiles, drop up to 18 tiles) and, when nothing
	/// reachable is left to do, the cheapest TUNNEL out of that reachable set to a vein it has seen or to an open area it has seen but cannot reach. Walking costs 1 a tile and digging costs 8
	/// (4 in soft ground), so a long walk through a cave always beats a short dig through rock, and a tunnel only runs where no open way exists. Tiles the workers have not seen are planned as rock.
	/// </summary>
	internal sealed class WorkMap
	{
		public const int Margin = 12, DigCost = 8, SoftCost = 4, MaxFall = 18, MaxCost = 900;
		public readonly Claim C;
		public readonly int X0, Y0, W, H;
		public Point Origin; public uint Stamp; public int TerrainStamp;
		public readonly byte[] Reach;   // 1 = a standing cell the worker can walk to
		public int ReachCount;
		public int Boost;       // the pick's tile-range bonus (negative for the short copper pick): the same reach the body's Mine action checks

		public WorkMap(Claim c)
		{
			C = c;
			X0 = Math.Max(10, c.X0 - Margin); Y0 = Math.Max(10, c.Y0 - Margin);
			W = Math.Min(Main.maxTilesX - 10, c.X1 + Margin) - X0 + 1; H = Math.Min(Main.maxTilesY - 10, c.Y1 + Margin) - Y0 + 1;
			Reach = new byte[W * H];
		}

		public bool In(int x, int y) => x >= X0 && y >= Y0 && x < X0 + W && y < Y0 + H;
		public int Ix(int x, int y) => (y - Y0) * W + (x - X0);
		public bool Reachable(int x, int y) => In(x, y) && Reach[Ix(x, y)] != 0;

		// ------------------------------------------------------------------ walking
		private static readonly Point[] _mv = new Point[8];
		private static int _nmv;

		/// <summary>The cells a body standing at (x,y) can walk to in one move.</summary>
		private static void Moves(int x, int y)
		{
			_nmv = 0;
			for (int dx = -1; dx <= 1; dx += 2)
			{
				int nx = x + dx;
				if (TileNav.IsStandable(nx, y)) { _mv[_nmv++] = new Point(nx, y); continue; }
				bool up = false;
				for (int k = 1; k <= 3 && !up; k++)
					if (TileNav.IsStandable(nx, y - k) && TileNav.IsBodyClear(x, y - k)) { _mv[_nmv++] = new Point(nx, y - k); up = true; }
				if (up || !TileNav.IsBodyClear(nx, y)) continue;
				for (int yy = y + 1; yy <= y + MaxFall; yy++)
				{
					if (!TileNav.IsBodyClear(nx, yy) || TileNav.HasLava(nx, yy)) break;
					if (TileNav.IsFloor(nx, yy + 1)) { if (!TileNav.HasLava(nx, yy + 1) && TileNav.IsStandable(nx, yy)) _mv[_nmv++] = new Point(nx, yy); break; }
				}
			}
		}

		private readonly Queue<int> _q = new();

		/// <summary>Floods the standing cells reachable on foot from <paramref name="start"/> (the worker's feet tile). False when the start is not a place to stand.</summary>
		public bool Flood(Point start)
		{
			Array.Clear(Reach, 0, Reach.Length); ReachCount = 0; Origin = start; Stamp = Main.GameUpdateCount;
			if (!In(start.X, start.Y)) return false;
			if (!TileNav.IsStandable(start.X, start.Y))
			{
				if (!TileNav.NearestStandable(start.X, start.Y, 3, out start) || !In(start.X, start.Y)) return false;
			}
			_q.Clear(); Reach[Ix(start.X, start.Y)] = 1; _q.Enqueue(Ix(start.X, start.Y)); ReachCount = 1;
			while (_q.Count > 0)
			{
				int i = _q.Dequeue(); int x = X0 + i % W, y = Y0 + i / W;
				Moves(x, y);
				for (int m = 0; m < _nmv; m++)
				{
					Point p = _mv[m];
					if (!In(p.X, p.Y)) continue;
					int j = Ix(p.X, p.Y);
					if (Reach[j] != 0) continue;
					Reach[j] = 1; ReachCount++; _q.Enqueue(j);
				}
			}
			return true;
		}

		// ------------------------------------------------------------------ digging
		/// <summary>The planner's view of one tile: 0 open (seen open), int.MaxValue not diggable, else the cost of removing it.</summary>
		public int Dig(int x, int y, ClaimSight s, int pick, Player dummy)
		{
			if (!C.Contains(x, y))
			{
				// outside the claim only open ground may be crossed; nothing there is ever dug
				return TileNav.IsSolid(x, y) ? int.MaxValue : 0;
			}
			bool seen = s.Seen(x, y);
			Tile t = Main.tile[x, y];
			if (seen && !(t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])) return 0; // seen open (or a platform, a torch, a door)
			if (!seen)
			{
				// unknown: planned as rock; the real tile is only learnt by going there
				return DigCost;
			}
			return Cost(x, y, pick, dummy);
		}

		public static int Cost(int x, int y, int pick, Player dummy)
		{
			Tile t = Main.tile[x, y];
			if (!t.HasTile) return 0;
			int type = t.TileType;
			if (Main.tileContainer[type] || !Main.tileSolid[type] && !Main.tileFrameImportant[type] && !t.HasTile) return int.MaxValue;
			if (!CanBreak(x, y, pick, dummy)) return int.MaxValue;
			// never open a wall onto a liquid: it floods the tunnel (lava also burns the worker)
			for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (WorldGen.InWorld(x + dx, y + dy, 2) && Main.tile[x + dx, y + dy].LiquidAmount > 8) return int.MaxValue;
			return type == TileID.Dirt || type == TileID.Sand || type == TileID.Mud || type == TileID.ClayBlock || type == TileID.Slush || type == TileID.SnowBlock || type == TileID.Silt || type == TileID.Ash || type == TileID.Grass ? SoftCost : DigCost;
		}

		private static readonly Dictionary<int, int> _need = new();
		private static uint _needStamp;

		/// <summary>True when a pickaxe of this power takes this tile (vanilla's own damage rule, so Demonite, Hellstone, the Dungeon before Skeletron and the Temple before Golem refuse a weak pick).</summary>
		public static bool CanBreak(int x, int y, int pick, Player dummy)
		{
			Tile t = Main.tile[x, y];
			if (!t.HasTile) return true;
			if (pick <= 0 || dummy == null) return false;
			if (Main.GameUpdateCount - _needStamp > 1800 || Main.GameUpdateCount < _needStamp) { _need.Clear(); _needStamp = Main.GameUpdateCount; }
			int type = t.TileType, need;
			if (!_need.TryGetValue(type, out need)) { try { need = AgentWorld.RequiredPickPower(dummy, x, y); } catch (Exception) { need = -1; } _need[type] = need; }
			if (need < 0 || pick < need) return false;
			return WorldGen.CanKillTile(x, y);
		}

		/// <summary>The solid blocks that must go for a body to stand in cell (nx,ny) after standing in (x,y), top first. Null when one cannot be broken.</summary>
		private bool Needed(int x, int y, int nx, int ny, bool downShaft, ClaimSight s, int pick, Player dummy, List<Point> into, out int cost)
		{
			cost = 0;
			void Add(int tx, int ty, ref int c, List<Point> l, ref bool ok)
			{
				int d = Dig(tx, ty, s, pick, dummy);
				if (d == int.MaxValue) { ok = false; return; }
				if (d > 0) { c += d; l?.Add(new Point(tx, ty)); }
			}
			bool good = true;
			if (nx != x && ny < y) Add(x, y - 3, ref cost, into, ref good);       // head room for the hop up
			Add(nx, ny - 2, ref cost, into, ref good); Add(nx, ny - 1, ref cost, into, ref good); Add(nx, ny, ref cost, into, ref good);
			// the body is 20 px wide: a passage is two columns (the step's own and the one beyond it in the direction of travel), as wide as the body, or it cannot walk in
			int ex = nx != x ? nx + (nx - x) : nx + 1;
			Add(ex, ny - 2, ref cost, into, ref good); Add(ex, ny - 1, ref cost, into, ref good); Add(ex, ny, ref cost, into, ref good);
			if (downShaft) Add(x, y + 1, ref cost, into, ref good);
			if (!good) return false;
			if (TileNav.HasLava(nx, ny) || TileNav.HasLava(nx, ny - 1) || TileNav.HasLava(nx, ny + 1)) return false;
			return true;
		}

		private int[] _dist, _prev; private readonly PriorityQueue<int, int> _pq = new();

		/// <summary>
		/// The cheapest tunnel from the reachable set to a seen vein (<paramref name="ores"/>, local claim indexes) or to a seen open area the worker cannot walk to (<paramref name="areaCells"/>, cell indexes in this grid).
		/// Null when there is none within <see cref="MaxCost"/>.
		/// </summary>
		public TunnelPlan Tunnel(ClaimSight s, int pick, Player dummy, List<int> ores, HashSet<int> areaCells, Vector2 from, bool allowDig)
		{
			int n = W * H;
			if (_dist == null) { _dist = new int[n]; _prev = new int[n]; }
			Array.Fill(_dist, int.MaxValue); Array.Fill(_prev, -1); _pq.Clear();
			for (int i = 0; i < n; i++) if (Reach[i] != 0) { _dist[i] = 0; _pq.Enqueue(i, 0); }
			var tmp = new List<Point>(4);
			while (_pq.TryDequeue(out int i, out int d))
			{
				if (d > _dist[i]) continue;
				int x = X0 + i % W, y = Y0 + i / W;
				bool floor = TileNav.IsFloor(x, y + 1) || Reach[i] != 0;
				if (!floor)
				{
					// in the air: it only falls
					int ny = y + 1; if (!In(x, ny) || TileNav.IsSolid(x, ny) || TileNav.HasLava(x, ny)) continue;
					Relax(i, x, ny, d + 1);
					continue;
				}
				for (int dx = -1; dx <= 1; dx += 2)
				{
					int nx = x + dx;
					for (int dy = -1; dy <= 1; dy++)
					{
						int ny = y + dy;
						if (!In(nx, ny) || !C.Contains(nx, ny) && !Reachable(nx, ny)) continue;
						tmp.Clear();
						if (!Needed(x, y, nx, ny, false, s, pick, dummy, tmp, out int dig)) continue;
						if (dig > 0 && !allowDig) continue;
						Relax(i, nx, ny, d + 1 + dig);
					}
				}
				if (allowDig && C.Contains(x, y + 1))
				{
					tmp.Clear();
					if (Needed(x, y, x, y + 1, true, s, pick, dummy, tmp, out int dig) && In(x, y + 1)) Relax(i, x, y + 1, d + 1 + dig);
				}
			}
			// pick the best end
			int best = int.MaxValue, bestCell = -1, bestTarget = -1; bool toOre = false;
			if (ores != null)
				foreach (int oi in ores)
				{
					Point t = s.FromIndex(oi);
					for (int cx = t.X - 7 - Math.Max(0, Boost); cx <= t.X + 7 + Math.Max(0, Boost); cx++)
						for (int cy = t.Y - 7 - Math.Max(0, Boost); cy <= t.Y + 7 + Math.Max(0, Boost); cy++)
						{
							if (!In(cx, cy)) continue;
							int ci = Ix(cx, cy); int dd = _dist[ci];
							if (dd == int.MaxValue || dd >= best) continue;
							if (!AgentWorld.InReach(AgentWorld.TopLeftFromBottom(TileNav.BottomCentre(cx, cy)), t.X, t.Y, Boost)) continue;
							if (Reach[ci] == 0 && !TileNav.IsFloor(cx, cy + 1)) continue;   // a place to stand, never a cell in mid-air
							if (!TileNav.IsBodyClear(cx, cy) && Dig(cx, cy, s, pick, dummy) == 0) continue;
							best = dd; bestCell = ci; bestTarget = oi; toOre = true;
						}
				}
			if (areaCells != null)
				foreach (int ci in areaCells)
				{
					int dd = _dist[ci]; if (dd == int.MaxValue || dd == 0) continue;
					int score = dd + 25;
					if (score >= best) continue;
					best = score; bestCell = ci; bestTarget = ci; toOre = false;
				}
			if (bestCell < 0 || best > MaxCost) return null;
			var plan = new TunnelPlan { ToOre = toOre, Cost = best };
			plan.Target = toOre ? s.FromIndex(bestTarget) : new Point(X0 + bestTarget % W, Y0 + bestTarget / W);
			var chain = new List<int>();
			for (int c = bestCell; c >= 0; c = _prev[c]) chain.Add(c);
			chain.Reverse();
			plan.Start = new Point(X0 + chain[0] % W, Y0 + chain[0] / W);
			for (int k = 1; k < chain.Count; k++)
			{
				int pi = chain[k - 1], ci = chain[k];
				int px = X0 + pi % W, py = Y0 + pi / W, cx = X0 + ci % W, cy = Y0 + ci / W;
				var st = new TunnelStep { Cell = new Point(cx, cy), Fall = cx == px && cy == py + 1 && Reach[pi] == 0 };
				bool shaft = cx == px && cy == py + 1;
				Needed(px, py, cx, cy, shaft && TileNav.IsSolid(px, py + 1), s, pick, dummy, st.Clear, out int dig);
				plan.DigTiles += st.Clear.Count; plan.WalkTiles += st.Clear.Count == 0 ? 1 : 0;
				plan.Steps.Add(st);
			}
			return plan;
		}

		private void Relax(int from, int nx, int ny, int cost)
		{
			if (!In(nx, ny) || cost > MaxCost) return;
			int j = Ix(nx, ny);
			if (cost >= _dist[j]) return;
			_dist[j] = cost; _prev[j] = from; _pq.Enqueue(j, cost);
		}
	}
}
