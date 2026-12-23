using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Common.Agents.Link;
using Levy.Common.Weapons;
using static Levy.Common.LevyConstants.Movement;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// AGENT BODIES ONLY. The way a player gets somewhere with what the bag holds: walking, jumping, falling, swimming and ropes as the agent route search plans them, plus the work a player does when walking is not
	/// enough or is a long way round: mining through ground in the way (a tunnel, stairs up or down, a shaft), pillaring or building up (rope, platforms or blocks), and bridging a gap (platforms or blocks).
	/// One A* over tiles with costs in "tiles of walking": a mined block costs the time the bag's best pickaxe takes on it (its pick power against the tile, its use time) against the body's run speed, a placed piece the time
	/// a placement takes. So a short dig beats a long walk round, and a walk wins wherever it is about as quick. Never mined: furniture and what it stands on or hangs from, chests, doors, traps, tiles of a housed NPC's room,
	/// blocks beside lava, blocks the pickaxe cannot break. The plan is cut into legs (walk, dig, climb, bridge) that the existing actions carry out (the route planner's walk, <see cref="DigToAction"/>, build_up, <see cref="BridgeAction"/>).
	/// Ordinary levies never reach this code.
	/// </summary>
	internal sealed class Wayfinder
	{
		public const byte EWalk = 0, EDig = 1, EClimb = 2, EBridge = 3;
		public enum St { Running, Found, Partial, Failed }

		/// <summary>One leg of a plan: walk to a tile, dig to it, climb this many rows, or bridge to it.</summary>
		public struct Leg { public byte Kind; public Point From, To; public int Rows; public int Blocks; public int Dx, Dy; }

		// the body and its bag, read at Begin
		/// <summary>Lab switch: LEVY_CLIMBHEAD=0 plans a platform climb under a block build_up will not mine (A/B).</summary>
		public static readonly bool ClimbHeadRoomOn = Environment.GetEnvironmentVariable("LEVY_CLIMBHEAD") != "0";
		/// <summary>Lab switch: LEVY_WAYCANKILL=0 plans digs and climbs through blocks vanilla will not break (a block a tree stands on) (A/B).</summary>
		public static readonly bool CanKillOn = Environment.GetEnvironmentVariable("LEVY_WAYCANKILL") != "0";
		/// <summary>Lab switch: LEVY_STARTEDGE=0 starts the plan in the body's centre column even when the body rests on the block beside it (A/B).</summary>
		public static readonly bool StartEdgeOn = Environment.GetEnvironmentVariable("LEVY_STARTEDGE") != "0";
		private bool _climbPlat;
		private int _jump, _gap, _safe; private bool _dig, _wings, _slide; private float _tpt; private int _pick, _climbCap, _bridgeCap; private bool _ropeOnly; private float _hitTicks;
		private Player _d; private AgentInventory _inv; private Agent _agent; private Bounds _bnd;
		private readonly Dictionary<int, float> _typeCost = new();
		private readonly HashSet<long> _ban, _banAll; private readonly List<(int x0, int x1, int y0, int y1)> _houses = new();

		private int _ox, _oy, _w, _h; private Point _s, _t;
		/// <summary>The search's buffers, pooled: a trip plans over several ticks while another body (or explore's reach check) plans in between, so each search holds its own set until it ends.</summary>
		private sealed class Buf
		{
			public ushort[] Dive = new ushort[1];
			public float[] G = new float[1]; public int[] From = new int[1], Stamp = new int[1]; public bool[] Closed = new bool[1]; public byte[] Kind = new byte[1]; public short[] Used = new short[1];
			public sbyte[] CellCost = new sbyte[1]; public float[] CellVal = new float[1]; public sbyte[] BndOk = new sbyte[1]; public int Gen = 1; public float[] Hf = new float[1024]; public int[] Hi = new int[1024];
		}
		private static readonly Stack<Buf> _pool = new();
		private Buf _buf;
		private float[] _g; private int[] _from, _stamp; private bool[] _closed; private byte[] _kind; private short[] _used;
		private sbyte[] _cellCost; private float[] _cellVal; private sbyte[] _bndOk;
		// (BREATH) ticks under water since the last breath on the best way to each cell, and the body's dive limit (0 = none); a step past it is not planned
		private ushort[] _dive; private int _diveMax; public static long DiveCuts;
		private int _gen = 1; private float[] _hf; private int[] _hi; private int _hn;
		private void Release() { if (_buf == null) return; _buf.Gen = _gen; _buf.Hf = _hf; _buf.Hi = _hi; if (_pool.Count < 4) _pool.Push(_buf); _buf = null; }
		private int _best; private float _bestH; private int _startIdx = -1;
		public St Status { get; private set; } = St.Failed;
		public int Expanded { get; private set; }
		public const int MaxNodes = 90000;
		/// <summary>The cost of the found plan (tiles of walking) and how much of it is work.</summary>
		public float Cost, WorkCost; public int MineBlocks, ClimbRows, BridgePieces; public double PathTiles;
		public static long Plans, PlansFound, PlansWork, NodesTotal;

		/// <summary>The trip found building up (or bridging) does not work here: plan without it.</summary>
		public bool NoClimb, NoBridge;
		public Wayfinder(HashSet<long> banWalk, HashSet<long> banAll) { _ban = banWalk ?? new HashSet<long>(); _banAll = banAll ?? new HashSet<long>(); }

		/// <summary>Lab switch: LEVY_WOODCRAFT=0 leaves Wood in the bag out of the climb plan (A/B).</summary>
		public static readonly bool WoodCraftOn = Environment.GetEnvironmentVariable("LEVY_WOODCRAFT") != "0";
		/// <summary>False when Wood in the bag may not be counted as platforms for this plan.</summary>
		public bool WoodOk = true;
		private static bool SpikesIn(int x0, int x1, int y0, int y1)
		{
			for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) if (PathSearch.Spike(x, y)) return true;
			return false;
		}
		public enum ClimbMethod { None, Platform, Block, Rope }
		/// <summary>How a climb leg is done with this bag, and how many rows it can climb: platforms (those in the bag, about 3 rows a platform, and those Wood in the bag makes by hand, a row a platform), else blocks (a row a block), else rope (a row a piece). The first of those that reaches 8 rows is used, else the one that reaches furthest. The plan and the leg that carries it out both use this, so the plan never counts on a method the leg will not use.</summary>
		public static int ClimbPlan(AgentBody b, out ClimbMethod method, bool useWood = true)
		{
			int rope = Ropes.Count(b), plat = 0, blocks = 0;
			for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length; i++)
			{
				var it = b.Bag[i]; if (it == null || it.IsAir) continue;
				if (it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]) plat += it.stack;
				else if (PillarUpAction.IsBlockItem(it)) blocks += it.stack;
			}
			int wood = 0; if (WoodCraftOn && useWood) try { wood = global::Levy.Common.Agents.Scripts.Climber.WoodCount(b); } catch (Exception) { }
			int pc = plat * 3 + wood * 2, bc = blocks, rc = rope;
			method = ClimbMethod.None; int cap = 0;
			if (pc >= 8) { method = ClimbMethod.Platform; cap = pc; }
			else if (bc >= 8) { method = ClimbMethod.Block; cap = bc; }
			else if (rc >= 8) { method = ClimbMethod.Rope; cap = rc; }
			else if (pc > 0 || bc > 0 || rc > 0) { if (pc >= bc && pc >= rc) { method = ClimbMethod.Platform; cap = pc; } else if (bc >= rc) { method = ClimbMethod.Block; cap = bc; } else { method = ClimbMethod.Rope; cap = rc; } }
			return cap;
		}

		/// <summary>What the last Begin read about the body, its bag and the start (lab log).</summary>
		public string Debug() => $"dig {_dig} pick {_pick} climbCap {_climbCap} bridgeCap {_bridgeCap} ropeOnly {_ropeOnly} noClimb {NoClimb} noBridge {NoBridge} window ({_ox},{_oy}) {_w}x{_h} start {_s.X},{_s.Y} fit {AFit(_s.X, _s.Y)} stand {AStand(_s.X, _s.Y)} floorUnder {FloorUnder(_s.X, _s.Y)} nodes {Expanded} cells {Cells()}";
		private string Cells()
		{
			var sb = new System.Text.StringBuilder();
			for (int dy = -3; dy <= 1; dy++) { sb.Append('|'); for (int dx = -2; dx <= 2; dx++) { int x = _s.X + dx, y = _s.Y + dy; var t = Main.tile[x, y]; sb.Append(!t.HasTile ? '.' : TileNav.IsSolid(x, y) ? '#' : TileID.Sets.Platforms[t.TileType] ? 'p' : Main.tileRope[t.TileType] ? 'r' : 'o'); } }
			return sb.ToString();
		}

		public static long Key(int x, int y) => ((long)x << 24) | (uint)y;

		/// <summary>What the body can do this plan: dig (a pickaxe in the bag), climb (rope, platforms, blocks), bridge (platforms, blocks). <paramref name="work"/> false plans walking only.</summary>
		public bool Begin(AgentBody b, Point from, Point to, bool work) => Begin(b, from, to, work, null);

		/// <summary>
		/// (agent) A walk-only flood from <paramref name="from"/> over <paramref name="area"/>: every cell the body walks to (jumps, falls, swims, ropes) and its cost in tiles of walking, with no goal. Read the costs with
		/// <see cref="ReachCost"/>, then call <see cref="EndReach"/>. Explore picks its targets from it (LEVY_EXPLOREPLAN).
		/// </summary>
		public bool BeginReach(AgentBody b, Point from, Rectangle area)
		{
			_flood = true;
			if (!Begin(b, from, from, false, area)) { _flood = false; return false; }
			return true;
		}
		/// <summary>The flood's cost to stand at (x, y), +inf when it did not get there.</summary>
		public float ReachCost(int x, int y) { if (!_flood || _g == null || !In(x, y)) return float.PositiveInfinity; int i = Idx(x, y); return _stamp[i] == _gen && _closed[i] ? _g[i] : float.PositiveInfinity; }
		public void EndReach() { _flood = false; Release(); }

		private bool _flood;

		private bool Begin(AgentBody b, Point from, Point to, bool work, Rectangle? area)
		{
			Status = St.Failed; Expanded = 0; Cost = WorkCost = 0; MineBlocks = ClimbRows = BridgePieces = 0; PathTiles = 0;
			var s = b.Npc; if (s == null) return false;
			var ab = s.AgentAbilities ?? new MovementAbilities();
			_jump = Math.Max(1, ab.JumpTiles); _gap = ab.AgentGapTiles > 0 ? ab.AgentGapTiles : ab.GapTiles; _wings = ab.HasWings;
			_safe = ab.NoFallDamage || ab.HasWings || !Content.NPCs.SoldierNPC.AgentFallDamageEnabled ? 400 : (ab.AgentSafeFall > 0 ? ab.AgentSafeFall : 24);
			_tpt = 16f / Math.Max(2f, ab.MaxRunSpeed);
			BreathGuard.Budget(s, out _diveMax, out int diveSpent); if (_wings) _diveMax = 0;
			_d = s.Dummy; _inv = b.Inv; _agent = AgentRegistry.ByLevy(b.LevyId); _bnd = Bounds.For(b); if (_bnd != null && _bnd.Empty) _bnd = null; if (_bnd?.MaxDrop != null) _safe = Math.Min(_safe, Math.Max(1, _bnd.MaxDrop.Value));
			_slide = PathSearch.SlidePlanned && ab.CanWallClimb && !ab.HasWings && _safe < 400 && _bnd?.MaxDrop == null;   // (a slide down a wall with spikes: PathSearch.SlideSafe; not past the agent's own max_drop)
			int ps = AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick);
			_dig = work && ps >= 0 && _d != null && WorldAlter.AgentMayUse(b.Rec, b.Bag[ps]);
			_pick = ps >= 0 ? b.Bag[ps].pick : 0;
			_hitTicks = ps >= 0 ? Math.Max(4f, b.Bag[ps].useTime * (_d?.pickSpeed ?? 1f)) : 20f;
			var cm = ClimbMethod.None; int capc = 0;   // (set below, once the window is known)
			int platN = 0, blockN = 0;
			for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length; i++)
			{
				var it = b.Bag[i]; if (it == null || it.IsAir) continue;
				if (it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]) platN += it.stack;
				else if (PillarUpAction.IsBlockItem(it)) blockN += it.stack;
			}
			_bridgeCap = work && !NoBridge ? Math.Min(400, platN + blockN) : 0;
			_typeCost.Clear();
			_houses.Clear(); if (work) ReadHouses(from, to);
			if (StartEdgeOn && !AStand(from.X, from.Y) && !ASwim(from.X, from.Y) && !ARope(from.X, from.Y) && s.AgentGrounded)
			{
				// (agent) the body rests on the edge of the block beside its centre column (its 20 px box reaches 2 px over it): the plan starts on that block's column, where the body stands; the centre column has no
				// floor and the plan failed at its first node (sq2-055: "start 3167,438 ... stand False floorUnder False nodes 1"; LEVY_STARTEDGE)
				var np = s.NPC; int bx0 = (int)(np.position.X / 16f), bx1 = (int)((np.position.X + np.width - 1f) / 16f), bestX = int.MinValue;
				for (int cx = bx0; cx <= bx1; cx++) if (cx != from.X && AStand(cx, from.Y) && (bestX == int.MinValue || Math.Abs(cx - from.X) < Math.Abs(bestX - from.X))) bestX = cx;
				if (bestX != int.MinValue) { SwitchHits.Hit("STARTEDGE"); from = new Point(bestX, from.Y); }
			}
			_s = from; _t = to;
			// the window: the box of start and goal with room round it
			int padX = 30 + Math.Abs(from.X - to.X) / 4, padUp = 24 + Math.Abs(from.Y - to.Y) / 4, padDn = 30 + Math.Abs(from.Y - to.Y) / 4;
			int x0 = Math.Max(6, Math.Min(from.X, to.X) - padX), x1 = Math.Min(Main.maxTilesX - 7, Math.Max(from.X, to.X) + padX);
			int y0 = Math.Max(6, Math.Min(from.Y, to.Y) - padUp), y1 = Math.Min(Main.maxTilesY - 7, Math.Max(from.Y, to.Y) + padDn);
			if (area.HasValue) { var a = area.Value; x0 = Math.Max(6, a.Left); x1 = Math.Min(Main.maxTilesX - 7, a.Right - 1); y0 = Math.Max(6, a.Top); y1 = Math.Min(Main.maxTilesY - 7, a.Bottom - 1); }
			_ox = x0; _oy = y0; _w = x1 - x0 + 1; _h = y1 - y0 + 1;
			WoodOk = global::Levy.Common.Agents.Scripts.Climber.WoodCount(b) == 0 || !SpikesIn(x0, x1, y0, y1);   // Wood made into platforms for a climb or a bridge near spikes put bodies on them: with spikes in the window Wood is not counted
			capc = ClimbPlan(b, out cm, WoodOk);
			_climbCap = work ? Math.Min(400, capc) : 0;
			_ropeOnly = cm == ClimbMethod.Rope; _climbPlat = cm == ClimbMethod.Platform;
			if (NoClimb) _climbCap = 0;
			if (_w <= 2 || _h <= 2 || (long)_w * _h > 400000) return false;
			int cells = _w * _h;
			Release();
			_buf = _pool.Count > 0 ? _pool.Pop() : new Buf();
			var bf = _buf;
			if (bf.G.Length < cells) { bf.G = new float[cells]; bf.From = new int[cells]; bf.Stamp = new int[cells]; bf.Closed = new bool[cells]; bf.Kind = new byte[cells]; bf.Used = new short[cells]; bf.CellCost = new sbyte[cells]; bf.CellVal = new float[cells]; bf.BndOk = new sbyte[cells]; bf.Gen = 1; }
			if (bf.Dive.Length < cells) bf.Dive = new ushort[cells];
			_g = bf.G; _from = bf.From; _stamp = bf.Stamp; _closed = bf.Closed; _kind = bf.Kind; _used = bf.Used; _cellCost = bf.CellCost; _cellVal = bf.CellVal; _bndOk = bf.BndOk; _dive = bf.Dive; _gen = bf.Gen; _hf = bf.Hf; _hi = bf.Hi;
			if (++_gen >= int.MaxValue - 2) { Array.Clear(_stamp, 0, _stamp.Length); _gen = 1; }
			Array.Clear(_cellCost, 0, cells); Array.Clear(_bndOk, 0, cells);
			if (!In(from.X, from.Y) || !In(to.X, to.Y)) { Release(); return false; }
			_hn = 0;
			int si = Idx(from.X, from.Y); _startIdx = si;
			_stamp[si] = _gen; _closed[si] = false; _g[si] = 0; _from[si] = -1; _kind[si] = EWalk; _used[si] = 0; Push(H(from.X, from.Y), si);
			_dive[si] = (ushort)(_diveMax > 0 && BreathGuard.HeadWetAt(from.X, from.Y) ? Math.Min(_diveMax, diveSpent) : 0);
			_best = si; _bestH = H(from.X, from.Y);
			Status = St.Running; Plans++;
			return true;
		}

		/// <summary>Housed town NPCs' rooms near the trip (vanilla's own room check from each home): their walls, floors and ceilings are never mined.</summary>
		private void ReadHouses(Point a, Point c)
		{
			int x0 = Math.Min(a.X, c.X) - 80, x1 = Math.Max(a.X, c.X) + 80, y0 = Math.Min(a.Y, c.Y) - 80, y1 = Math.Max(a.Y, c.Y) + 80;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var n = Main.npc[i]; if (!n.active || !n.townNPC || n.homeless || n.homeTileX <= 0) continue;
				if (n.homeTileX < x0 || n.homeTileX > x1 || n.homeTileY < y0 || n.homeTileY > y1) continue;
				try
				{
					if (WorldGen.StartRoomCheck(n.homeTileX, n.homeTileY - 1)) _houses.Add((WorldGen.roomX1 - 1, WorldGen.roomX2 + 1, WorldGen.roomY1 - 1, WorldGen.roomY2 + 1));
					else _houses.Add((n.homeTileX - 6, n.homeTileX + 6, n.homeTileY - 8, n.homeTileY + 1));
				}
				catch (Exception) { _houses.Add((n.homeTileX - 6, n.homeTileX + 6, n.homeTileY - 8, n.homeTileY + 1)); }
			}
		}

		private bool InHouse(int x, int y) { foreach (var h in _houses) if (x >= h.x0 && x <= h.x1 && y >= h.y0 && y <= h.y1) return true; return false; }

		private bool In(int x, int y) => x >= _ox && y >= _oy && x < _ox + _w && y < _oy + _h;
		private int Idx(int x, int y) => (x - _ox) + (y - _oy) * _w;
		private float H(int x, int y) { if (_flood) return 0f; float dx = x - _t.X, dy = y - _t.Y; return (float)Math.Sqrt(dx * dx + dy * dy); }

		// ---- body model (the agent route search's: a body two columns wide that stands over a 1-wide crack, swims, hangs on ropes)
		private static bool RopeTile(int x, int y) { if (!TileNav.InBounds(x, y)) return false; Tile t = Main.tile[x, y]; return t.HasTile && Main.tileRope[t.TileType] && t.TileType != TileID.MinecartTrack; }
		private static bool AFit(int x, int y) => TileNav.IsBodyClear(x, y) && (TileNav.IsBodyClear(x - 1, y) || TileNav.IsBodyClear(x + 1, y));
		private static bool FloorUnder(int x, int y) => !TileNav.HasLava(x, y + 1) && (TileNav.IsFloor(x, y + 1) || (TileNav.IsFloor(x - 1, y + 1) && TileNav.IsFloor(x + 1, y + 1)));
		private static bool AStand(int x, int y) => AFit(x, y) && FloorUnder(x, y) && !(PathSearch.AgentHazardOn && PathSearch.AHazard(x, y));
		private static bool ASwim(int x, int y) => AFit(x, y) && (TileNav.IsDeepWater(x, y) || TileNav.IsDeepWater(x, y - 1));
		private static bool ARope(int x, int y) => AFit(x, y) && (RopeTile(x, y - 1) || RopeTile(x, y - 2));

		/// <summary>Cost (tiles of walking) of mining the block at (x, y) on the way, 0 when nothing is there to mine, +inf when it must not or cannot be mined.</summary>
		private float Block(int x, int y)
		{
			if (!In(x, y)) return float.PositiveInfinity;
			int i = Idx(x, y);
			if (_cellCost[i] != 0) return _cellCost[i] < 0 ? float.PositiveInfinity : _cellVal[i];
			float v = BlockRaw(x, y);
			_cellCost[i] = (sbyte)(float.IsPositiveInfinity(v) ? -1 : 1); _cellVal[i] = v;
			return v;
		}

		private float BlockRaw(int x, int y)
		{
			if (!TileNav.InBounds(x, y)) return float.PositiveInfinity;
			if (TileNav.HasLava(x, y)) return float.PositiveInfinity;
			if (!TileNav.IsSolid(x, y)) return 0f;
			if (!_dig) return float.PositiveInfinity;
			Tile t = Main.tile[x, y]; ushort ty = t.TileType;
			if (ty == TileID.Traps || ty == TileID.Explosives || ty == TileID.LandMine || ty == TileID.PressurePlates || ty == TileID.Containers || ty == TileID.Containers2) return float.PositiveInfinity;
			if (DigToAction.Protects(x, y, out _, out _, null) || (_inv != null && (_inv.IsOwnPlaced(x, y) || _inv.IsOwnPlaced(x, y - 1)))) return float.PositiveInfinity;   // a trip never breaks furniture, not even its own, nor what holds it
			if (CanKillOn && !WorldGen.CanKillTile(x, y)) { SwitchHits.Hit("WAYCANKILL"); return float.PositiveInfinity; }   // (agent) a block vanilla will not break (grass under a tree, an altar): a climb or dig through it stops at it (sq1-087: two pillar climbs planned under trees; LEVY_WAYCANKILL)
			for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (PathSearch.Spike(x + dx, y + dy)) return float.PositiveInfinity;   // a dig beside spikes brushes them
			if (_houses.Count > 0 && InHouse(x, y)) return float.PositiveInfinity;
			for (int dx = -2; dx <= 2; dx++) for (int dy = -3; dy <= 2; dy++) if (TileNav.HasLava(x + dx, y + dy)) return float.PositiveInfinity;   // a block near lava stays: lava flows into a hole opened beside it or under it (lava_gap: a dig under the pool filled with lava)
			if (!_typeCost.TryGetValue(ty, out float c))
			{
				c = float.PositiveInfinity;
				try
				{
					int need = AgentWorld.RequiredPickPower(_d, x, y);
					if (need >= 0 && need <= _pick)
					{
						int dmg = PickDamage(x, y);
						int hits = dmg > 0 ? (int)Math.Ceiling(100.0 / dmg) : 6;
						c = (hits * _hitTicks + 8f) / _tpt;
					}
				}
				catch (Exception) { c = float.PositiveInfinity; }
				_typeCost[ty] = c;
			}
			if (float.IsPositiveInfinity(c)) return c;
			// sand, silt or slush overhead falls into the hole as it opens: the dig has to clear it again
			for (int k = 1; k <= 30 && TileNav.InBounds(x, y - k); k++) { Tile up = Main.tile[x, y - k]; if (!up.HasTile || !TileID.Sets.Falling[up.TileType]) break; c += hitsOf(up.TileType) + 1f; }   // the whole column of it comes down
			return c;
		}
		private float hitsOf(ushort ty) => _typeCost.TryGetValue(ty, out float c) && !float.IsPositiveInfinity(c) ? c : 6f;

		private static System.Reflection.MethodInfo _pd;
		private int PickDamage(int x, int y)
		{
			_pd ??= typeof(Player).GetMethod("GetPickaxeDamage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
			if (_pd == null) return 34;
			int buf = _d.hitTile.HitObject(x, y, 1);
			return (int)_pd.Invoke(_d, new object[] { x, y, _pick, buf, Main.tile[x, y] });
		}

		/// <summary>The cost of mining the cells (x, y0..y1), +inf when one cannot be mined.</summary>
		private float Col(int x, int y0, int y1) { float c = 0f; for (int y = y0; y <= y1; y++) { float v = Block(x, y); if (float.IsPositiveInfinity(v)) return v; c += v; } return c; }

		private bool BndOk(int x, int y)
		{
			if (_bnd == null || _agent == null) return true;
			int i = Idx(x, y);
			if (_bndOk[i] == 0) _bndOk[i] = (sbyte)(_bnd.Violation(_agent, x, y) == null ? 1 : -1);
			return _bndOk[i] > 0;
		}

		public St Step(int budget)
		{
			if (Status != St.Running) return Status;
			int n = 0;
			int gi = Idx(_t.X, _t.Y);
			while (_hn > 0)
			{
				int cur = Pop();
				if (_closed[cur]) continue;
				_closed[cur] = true;
				int x = _ox + cur % _w, y = _oy + cur / _w;
				if (cur == gi && !_flood) { Status = St.Found; PlansFound++; Finish(cur); Release(); return Status; }
				float hc = H(x, y);
				if (hc < _bestH) { _bestH = hc; _best = cur; }
				Expand(x, y, cur);
				Expanded++; NodesTotal++;
				if (Expanded >= MaxNodes) break;
				if (++n >= budget) return Status;
			}
			if (_flood) { Status = St.Partial; return Status; }   // (a flood keeps its costs until EndReach)
			if (_best >= 0 && _best != Idx(_s.X, _s.Y)) { Status = St.Partial; Finish(_best); }
			else Status = St.Failed;
			Release();
			return Status;
		}

		private const float DigStep = 1.5f, ClimbTile = 3.5f, BridgeTile = 3.5f;
		/// <summary>How much a tile of work costs against a tile of walking (1.2: a walk wins where it is about as quick). A plan whose route is longer than the path cap allows is made again with work cheap (TravelAction, LEVY_CAPREPLAN).</summary>
		public float WorkAversion = 1.2f;

		private void Expand(int x, int y, int cur)
		{
			float g = _g[cur]; int used = _used[cur]; byte k = _kind[cur];
			bool own = !TileNav.IsBodyClear(x, y);                       // its cells were mined on the way here (or the start is wedged in a block)
			bool placedFloor = (k == EClimb && !_ropeOnly) || k == EBridge;   // the piece the body stands on was placed on the way here
			if (k == EClimb && _ropeOnly)
			{
				// hanging on rope it hung: on up, or off sideways onto ground beside it (as the rope climb steps off)
				if (used < _climbCap) { float hr = ClimbHead(x, y); if (!float.IsPositiveInfinity(hr)) Relax(x, y - 1, cur, g + (ClimbTile + hr) * WorkAversion, EClimb, used + 1); }
				for (int side = -1; side <= 1; side += 2)
					for (int kk = 1; kk <= 2; kk++)
						for (int dy = -1; dy <= 1; dy++)
						{
							int row = Math.Min(y, y + dy); bool clr = true;
							for (int m = 1; m <= kk && clr; m++) if (!TileNav.IsBodyClear(x + side * m, row)) clr = false;
							if (dy < 0 && TileNav.IsSolid(x, y + dy - 2)) clr = false;   // (a step a row up rises in the rope's own column first: a block over the head there closes it, as a cap over a vine does)
							if (clr && AStand(x + side * kk, y + dy)) Relax(x + side * kk, y + dy, cur, g + 1f + kk, EWalk, used);
						}
				return;
			}
			bool wedged = !own && cur == _startIdx && !AStand(x, y) && FloorUnder(x, y) && TileNav.IsBodyClear(x, y);   // the body is standing here though a 20 px body does not fit (a gap one tile wide after a trip placed a block beside it): a player mines the block, so the start counts as a stand
			bool stand = placedFloor || (own ? FloorUnder(x, y) : (AStand(x, y) || wedged));
			bool swim = !own && ASwim(x, y), rope = !own && ARope(x, y);
			if (stand)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					int nx = x + side;
					bool nStand = AStand(nx, y);
					if (nStand) Relax(nx, y, cur, g + 1f, EWalk, used);
					if (!TileNav.IsSolid(x, y - 3) && AStand(nx, y - 1)) Relax(nx, y - 1, cur, g + 1.2f, EWalk, used);
					if (!nStand && ASwim(nx, y)) Relax(nx, y, cur, g + 2f, EWalk, used);
					if (!nStand && ARope(nx, y)) Relax(nx, y, cur, g + 1.5f, EWalk, used);
					if (!nStand && AFit(nx, y) && !TileNav.HasLava(nx, y) && !TileNav.IsFloor(nx, y + 1) && !ASwim(nx, y) && PathSearch.ALedgeFit(x, nx, y)) Fall(nx, y, cur, g + 1f, EWalk, used);   // (LEVY_LEDGEFIT)
					if (!TileNav.IsFloor(nx, y + 1) && _gap >= 2) Gap(x, y, side, cur, g, used);
					if (_dig)
					{
						// a tunnel: the next column's three body cells mined
						if (!nStand && FloorUnder(nx, y) && !TileNav.HasLava(nx, y + 1))
						{
							float c = Col(nx, y - 2, y);
							if (c > 0f && !float.IsPositiveInfinity(c)) Relax(nx, y, cur, g + 1f + (DigStep + c) * WorkAversion, EDig, used);
						}
						// stairs up: head room over the body, the next column's cells a row up; the step's own block is its floor
						if (TileNav.IsFloor(nx, y) && !TileNav.IsPlatform(nx, y) && !AStand(nx, y - 1))
						{
							float c = Col(nx, y - 3, y - 1), hr = Block(x, y - 3);
							if (!float.IsPositiveInfinity(c) && !float.IsPositiveInfinity(hr) && c + hr > 0f) Relax(nx, y - 1, cur, g + 1.4f + (DigStep + c + hr) * WorkAversion, EDig, used);
						}
						// stairs down: the next column's cells a row down
						if (FloorUnder(nx, y + 1) && !AStand(nx, y + 1))
						{
							float c = Col(nx, y - 2, y + 1);   // (the dig's step down clears the column from a row over the head to the new feet)
							if (c > 0f && !float.IsPositiveInfinity(c)) Relax(nx, y + 1, cur, g + 1.4f + (DigStep + c) * WorkAversion, EDig, used);
						}
					}
					// a bridge piece: a platform or block under the next column, where the body walks on air
					if (used < _bridgeCap && !TileNav.IsFloor(nx, y + 1) && TileNav.IsBodyClear(nx, y) && !TileNav.HasLava(nx, y + 1) && !TileNav.HasLava(nx, y + 2) && !TileNav.IsDeepWater(nx, y + 1))
						Relax(nx, y, cur, g + 1f + BridgeTile * WorkAversion, EBridge, used + 1);
				}
				if (TileNav.IsPlatform(x, y + 1) && !TileNav.IsSolid(x, y + 1) && !placedFloor) Fall(x, y, cur, g, EWalk, used);
				if (!own && ARope(x, y - 1)) Relax(x, y - 1, cur, g + 1.5f, EWalk, used);
				int clear = 0;
				int jmax = _jump - (PathSearch.AgentHalfJumpOn && PathSearch.LowFloor(x, y + 1) ? 1 : 0);   // (from a half block; LEVY_HALFJUMP)
				for (int hh = 1; hh <= jmax; hh++) { if (TileNav.IsSolid(x, y - 2 - hh)) break; if (PathSearch.AgentJumpFitOn && !AFit(x, y - hh)) { SwitchHits.Hit("JUMPFIT"); break; } clear = hh; }   // (the 20 px body rises through two columns; LEVY_JUMPFIT)
				for (int hh = 2; hh <= clear; hh++)
				{
					int ty = y - hh;
					for (int dx = 0; dx <= PathJumpReachX; dx++)
						for (int side = -1; side <= 1; side += 2)
						{
							int tx = x + dx * side; bool ok = true;
							for (int i = 1; i < dx && ok; i++) if (!TileNav.IsBodyClear(x + i * side, ty)) ok = false;
							if (ok && AStand(tx, ty)) Relax(tx, ty, cur, g + hh + dx + JumpEdgeCost, EWalk, used);
							if (dx == 0) break;
						}
				}
				// a hop one row up onto a ledge two or three columns off, over a gap (the route search's own edge, LEVY_HOPONE)
				if (PathSearch.AgentHopOneOn && clear >= 1)
					for (int side = -1; side <= 1; side += 2)
					{
						bool gap = false;
						for (int dx = 1; dx <= PathJumpReachX; dx++)
						{
							int cx = x + side * dx;
							if (dx >= 2 && gap && AStand(cx, y - 1)) { SwitchHits.Hit("HOPONE"); Relax(cx, y - 1, cur, g + 1 + dx + JumpEdgeCost, EWalk, used); break; }
							if (!TileNav.IsBodyClear(cx, y) || !TileNav.IsBodyClear(cx, y - 1) || TileNav.HasLava(cx, y + 1)) break;
							if (!TileNav.IsFloor(cx, y + 1)) gap = true;
						}
					}
				if (_dig && !placedFloor)
				{
					// a shaft: the floor under the body (both of its columns) mined, then down to the next floor
					float c0 = Block(x, y + 1);
					if (c0 > 0f && !float.IsPositiveInfinity(c0))
					{
						float cl = Block(x - 1, y + 1), cr = Block(x + 1, y + 1), cs = Math.Min(cl, cr);
						// (agent) a shaft step with an open drop that kills right beside the body (no wall between: the body stands half over it, or the next column is the hole) is priced up, so the dig keeps a column of
						// rock between itself and the hole, as a careful player digs down beside a shaft: d3 1:32:10, a dig beside Ada's old 56-row shaft, two Zombie knock-backs, a 47-tile fall (LEVY_DIGDROPWALL)
						float wall = 0f;
						if (DigDropWallOn && !float.IsPositiveInfinity(cs))
						{
							int a = cr <= cl ? x : x - 1, bb = a + 1;
							if (DropBeside(a, y + 1) || DropBeside(bb, y + 1) || DropBeside(a - 1, y + 1) || DropBeside(bb + 1, y + 1)) { wall = DigDropWallCost; SwitchHits.Hit("DIGDROPWALL"); }
						}
						if (!float.IsPositiveInfinity(cs)) DigDown(x, y + 1, cur, g + (DigStep + c0 + cs + wall) * WorkAversion, used);
					}
				}
				// climbing: a piece (rope, platform, block) per row, the block over the head mined
				if (used < _climbCap)
				{
					float hr = ClimbHead(x, y);
					if (!float.IsPositiveInfinity(hr) && !AStand(x, y - 1)) Relax(x, y - 1, cur, g + (ClimbTile + hr) * WorkAversion, EClimb, used + 1);
				}
			}
			if (swim)
			{
				for (int dy = -1; dy <= 1; dy++)
					for (int dx = -1; dx <= 1; dx++)
					{
						if (dx == 0 && dy == 0) continue;
						int nx = x + dx, ny = y + dy;
						if (ASwim(nx, ny) || (AStand(nx, ny) && (dy >= 0 || TileNav.IsDeepWater(x, y - 1)))) Relax(nx, ny, cur, g + ((dx != 0 && dy != 0) ? 2.8f : 2f), EWalk, used);
					}
				if (!TileNav.IsDeepWater(x, y - 2))
					for (int hh = 1; hh <= _jump; hh++)
					{
						if (!TileNav.IsBodyClear(x, y - hh)) break;
						if (PathSearch.AgentJumpFitOn && !AFit(x, y - hh)) { SwitchHits.Hit("JUMPFIT"); break; }   // (out through a 1-wide gap over the water: the body does not fit; seg3-041)
						for (int dx = -PathJumpReachX; dx <= PathJumpReachX; dx++)
						{
							if (dx == 0 || !AStand(x + dx, y - hh)) continue;
							bool over = true; int sd = Math.Sign(dx);
							if (PathSearch.AgentJumpFitOn) for (int i = 1; i < Math.Abs(dx) && over; i++) if (!TileNav.IsBodyClear(x + i * sd, y - hh)) over = false;
							if (over) Relax(x + dx, y - hh, cur, g + hh + Math.Abs(dx) + 2f, EWalk, used);
						}
					}
			}
			if (rope)
			{
				if (ARope(x, y - 1)) Relax(x, y - 1, cur, g + 1.2f, EWalk, used);
				if (ARope(x, y + 1)) Relax(x, y + 1, cur, g + 1f, EWalk, used);
				else if (AStand(x, y + 1)) Relax(x, y + 1, cur, g + 1f, EWalk, used);
				for (int side = -1; side <= 1; side += 2)
					for (int kk = 1; kk <= 2; kk++)
					{
						bool found = false;
						for (int dy = -1; dy <= 2 && !found; dy++)
						{
							int row = Math.Min(y, y + dy); bool clr = true;
							for (int m = 1; m <= kk && clr; m++) if (!TileNav.IsBodyClear(x + side * m, row)) clr = false;
							if (dy < 0 && TileNav.IsSolid(x, y + dy - 2)) clr = false;   // (a step a row up rises in the rope's own column first: a block over the head there closes it, as a cap over a vine does)
							if (clr && AStand(x + side * kk, y + dy)) { Relax(x + side * kk, y + dy, cur, g + 1f + kk + (dy < 0 ? 1f : 0f), EWalk, used); found = true; }
						}
						if (found) break;
					}
			}
			if (!stand && !swim && !rope && !own) Fall(x, y, cur, g, EWalk, used);
		}

		/// <summary>The cost of the row a climb from (x, y) moves the head into: the block over the head and the cheaper side column (the body is two columns wide). Rope alone needs something to hang from: a block or rope within five rows over the head.</summary>
		private float ClimbHead(int x, int y)
		{
			float c = Block(x, y - 3); if (float.IsPositiveInfinity(c)) return c;
			float side = Math.Min(Block(x - 1, y - 3) + (TileNav.IsBodyClear(x - 1, y - 1) ? 0f : 50f), Block(x + 1, y - 3) + (TileNav.IsBodyClear(x + 1, y - 1) ? 0f : 50f));
			if (float.IsPositiveInfinity(side)) return side;
			if (_climbPlat && ClimbHeadRoomOn)
			{
				// (agent) build_up makes room for the next platform and the body on it, rows 3 to 6 over the feet: a block there that may not or cannot be mined (furniture stands on or hangs from it, no pickaxe) stops
				// the climb before it rises; the plan climbed under a Magic Water Dropper twice and gave up climbing for the rest of the trip (x4-up48; LEVY_CLIMBHEAD)
				for (int k = 4; k <= 6; k++) { int ry = y - k; if (In(x, ry) && TileNav.IsSolid(x, ry) && float.IsPositiveInfinity(Block(x, ry))) { SwitchHits.Hit("CLIMBHEAD"); return float.PositiveInfinity; } }
			}
			if (_ropeOnly)
			{
				bool hang = false;
				for (int k = 1; k <= 5 && !hang; k++) if (TileNav.IsSolid(x, y - 3 - k) || RopeTile(x, y - 3 - k)) hang = true;
				if (!hang) return float.PositiveInfinity;
			}
			return c + side;
		}

		/// <summary>Down the column from (x, y) to where the body lands: water, a rope, or a floor within the safe fall.</summary>
		private void Fall(int x, int y, int cur, float g, byte kind, int used)
		{
			int lean = PathSearch.ALean(x, y);
			for (int d = 1; d <= 400; d++)
			{
				int fy = y + d;
				if (!In(x, fy) || TileNav.IsSolid(x, fy) || TileNav.HasLava(x, fy) || !AFit(x, fy)) return;
				if (PathSearch.AgentFallFitOn && (lean = PathSearch.ALeanOn(x, fy, lean)) == 0) { SwitchHits.Hit("FALLFIT"); return; }   // (LEVY_FALLFIT)
				float c = g + (d <= FallScanTiles ? d * FallEdgeCost : FallScanTiles * FallEdgeCost + (d - FallScanTiles) * LongFallEdgeCost);
				if (ASwim(x, fy)) { if (d <= _safe || PathSearch.APool(x, fy)) Relax(x, fy, cur, c, kind, used); return; }
				if (ARope(x, fy)) Relax(x, fy, cur, c + 1f, kind, used);
				if (TileNav.IsFloor(x, fy + 1) || AStand(x, fy))
				{
					if (AStand(x, fy) && (d <= _safe || (_slide && PathSearch.SlideSafe(x, y, fy, _safe)))) { if (d > _safe) SwitchHits.Hit("SPIKESLIDE"); Relax(x, fy, cur, c, kind, used); }
					return;
				}
			}
		}

		/// <summary>The shaft step: the body's cells at row <paramref name="y"/> are mined; it stands there on the floor below, or falls on to the next floor (within the safe fall).</summary>
		private void DigDown(int x, int y, int cur, float g, int used)
		{
			if (FloorUnder(x, y)) { Relax(x, y, cur, g + 1f, EDig, used); return; }
			for (int d = 1; d <= 400; d++)
			{
				int fy = y + d;
				if (!In(x, fy) || TileNav.IsSolid(x, fy) || TileNav.HasLava(x, fy)) return;
				if (TileNav.IsDeepWater(x, fy)) { if (d <= _safe || PathSearch.APool(x, fy)) Relax(x, fy, cur, g + 1f + d * FallEdgeCost, EDig, used); return; }
				if (FloorUnder(x, fy)) { if (d <= _safe) Relax(x, fy, cur, g + 1f + d * FallEdgeCost, EDig, used); return; }
			}
		}

		private void Gap(int x, int y, int side, int cur, float g, int used)
		{
			for (int w = 1; w <= _gap + 1; w++)
			{
				int cx = x + side * w, rows = w <= 3 ? 3 : w <= 5 ? 4 : 5;
				for (int r = 0; r <= rows; r++) if (TileNav.IsSolid(cx, y - r)) return;
				if (TileNav.HasLava(cx, y) || TileNav.HasLava(cx, y + 1)) return;
				if (w < 2 || !TileNav.IsFloor(cx, y + 1)) continue;
				if (AStand(cx, y)) Relax(cx, y, cur, g + w + JumpEdgeCost + (_bridgeCap > 0 && GapDeadly(x + side, y) ? (w - 1 >= 4 ? 60f : 8f) : 0f), EWalk, used);   // a jump over a drop that kills is worth a bridge when the bag has one
				return;
			}
		}

		/// <summary>Lab switch, OFF by default: LEVY_DIGDROPWALL=1 prices a shaft step beside an open drop that kills higher. On the d3 shaft cases it sent the trip 120 tiles past the goal
		/// to a climb that stuck (x3-shaft, x3-knock-far, deterministic), and it did not stop the knock-back deaths, which came at the shaft's lip (realgoto, MOVEMENT_AUDIT.md).</summary>
		public static readonly bool DigDropWallOn = Environment.GetEnvironmentVariable("LEVY_DIGDROPWALL") == "1";
		/// <summary>The extra cost (tiles of walking) of one shaft step with such a drop beside it.</summary>
		public const float DigDropWallCost = 8f;
		/// <summary>Column c is open at row r (no block to mine there) and the drop under it is one the body would not survive (a slide down its wall with spikes counts as survivable).</summary>
		private bool DropBeside(int c, int r)
		{
			if (TileNav.IsSolid(c, r) || TileNav.IsDeepWater(c, r)) return false;
			if (!GapDeadly(c, r)) return false;
			if (_slide) { int fy = r; while (fy < r + 400 && In(c, fy + 1) && !TileNav.IsFloor(c, fy + 1) && !TileNav.IsDeepWater(c, fy + 1) && !TileNav.HasLava(c, fy + 1)) fy++; if (TileNav.IsFloor(c, fy + 1) && PathSearch.SlideSafe(c, r, fy, _safe)) return false; }
			return true;
		}

		/// <summary>The drop in column x under row y is deeper than the safe fall (or has no floor, or lava).</summary>
		private bool GapDeadly(int x, int y)
		{
			for (int d = 1; d <= _safe + 1; d++) { if (TileNav.HasLava(x, y + d)) return true; if (TileNav.IsFloor(x, y + d) || TileNav.IsDeepWater(x, y + d)) return false; }
			return true;
		}

		private void Relax(int x, int y, int from, float g, byte kind, int used)
		{
			if (!In(x, y)) return;
			if (!_wings && LavaNear(x, y)) return;                                   // (no stand beside lava, as the route search plans)
			if (PathSearch.AgentHazardOn && PathSearch.AHazard(x, y) && kind != EBridge && kind != EClimb) return;   // (nor beside spikes, thorns or a pressure plate)
			if ((kind == EBridge || kind == EClimb) && PathSearch.AgentHazardOn && HazardBeside(x, y)) return;
			if (kind == EWalk ? _ban.Contains(Key(x, y)) : _banAll.Contains(Key(x, y))) return;
			if (!BndOk(x, y)) return;
			int i = Idx(x, y);
			int dv = 0;
			if (_diveMax > 0 && from >= 0)
			{
				// (BREATH) a step with the head under water (or a dig into ground that water will flood) adds its time to the dive: the walk's time slowed by the water, or the mining time; a step in air gives the breath back
				float et = Math.Max(1f, (g - _g[from]) * _tpt * (kind == EDig ? 1f : 1.5f));
				if (BreathGuard.HeadWetAt(x, y) || (kind == EDig && FloodRisk(x, y))) { dv = _dive[from] + (int)et; if (dv > _diveMax) { DiveCuts++; return; } }
				else dv = Math.Max(0, _dive[from] - (int)(et * 21f));
			}
			if (_stamp[i] == _gen && (_closed[i] || g >= _g[i])) return;
			_stamp[i] = _gen; _closed[i] = false; _g[i] = g; _from[i] = from; _kind[i] = kind; _used[i] = (short)Math.Min(short.MaxValue, used); _dive[i] = (ushort)Math.Min(ushort.MaxValue, dv);
			Push(g + 1.15f * H(x, y), i);
		}

		/// <summary>(BREATH) Water beside or over the head of a body dug in at (x, y): the hole fills as it is dug, so the dig there is done under water.</summary>
		private static bool FloodRisk(int x, int y)
		{
			for (int dx = -1; dx <= 1; dx++) for (int r = y - 3; r <= y - 1; r++) { if (!TileNav.InBounds(x + dx, r)) continue; var t = Main.tile[x + dx, r]; if (t.LiquidAmount > 0 && t.LiquidType != LiquidID.Lava && t.LiquidType != LiquidID.Shimmer) return true; }
			return false;
		}
		/// <summary>A tile that hurts on touch beside or over a body at (x, y) (its own floor is a placed piece).</summary>
		private static bool HazardBeside(int x, int y) { for (int r = y - 3; r <= y; r++) for (int dx = -1; dx <= 1; dx++) if (PathSearch.Spike(x + dx, r)) return true; return PathSearch.Spike(x - 1, y + 1) || PathSearch.Spike(x + 1, y + 1); }
		private static bool LavaNear(int x, int y) => TileNav.HasLava(x - 1, y) || TileNav.HasLava(x + 1, y) || TileNav.HasLava(x - 1, y + 1) || TileNav.HasLava(x + 1, y + 1) || TileNav.HasLava(x, y + 1);

		// ---- the result
		private readonly List<(Point P, byte K)> _path = new();
		/// <summary>The plan's tiles in order (the start left out) and how each was reached.</summary>
		public List<(Point P, byte K)> Path => _path;
		public readonly List<Leg> Legs = new();
		public Point End;

		private void Finish(int end)
		{
			_path.Clear(); Legs.Clear();
			int si = Idx(_s.X, _s.Y);
			for (int n = end; n >= 0 && n != si && _path.Count < 4000; n = _from[n]) _path.Add((new Point(_ox + n % _w, _oy + n / _w), _kind[n]));
			_path.Reverse();
			Cost = _g[end]; End = new Point(_ox + end % _w, _oy + end / _w);
			Point prev = _s; WorkCost = 0f;
			foreach (var (p, kd) in _path)
			{
				PathTiles += Math.Sqrt((p.X - prev.X) * (p.X - prev.X) + (p.Y - prev.Y) * (p.Y - prev.Y));
				int dx = Math.Sign(p.X - prev.X), dy = Math.Sign(p.Y - prev.Y);
				int blocks = 0;
				if (kd == EDig) { blocks = DigBlocks(prev, p); MineBlocks += blocks; }
				if (kd == EClimb) ClimbRows++;
				if (kd == EBridge) BridgePieces++;
				var last = Legs.Count > 0 ? Legs[^1] : default;
				bool merge = Legs.Count > 0 && last.Kind == kd && (kd != EDig || (last.Dx == dx && last.Dy == dy));
				if (merge) { last.To = p; last.Rows++; last.Blocks += blocks; Legs[^1] = last; }
				else Legs.Add(new Leg { Kind = kd, From = prev, To = p, Rows = 1, Blocks = blocks, Dx = dx, Dy = dy });
				prev = p;
			}
			foreach (var l in Legs) if (l.Kind != EWalk) WorkCost += 1;
			if (Legs.Count > 0) PlansWork += Legs.Any(l => l.Kind != EWalk) ? 1 : 0;
		}
		private static int DigBlocks(Point a, Point b)
		{
			int n = 0;
			if (a.X == b.X) { for (int x = b.X - 1; x <= b.X; x++) if (TileNav.IsSolid(x, b.Y)) n++; return Math.Max(1, n); }
			for (int y = Math.Min(a.Y, b.Y) - 3; y <= Math.Max(a.Y, b.Y); y++) if (TileNav.IsSolid(b.X, y)) n++;
			return Math.Max(1, n);
		}

		/// <summary>The tiles of the plan, for a lab: "walk>(x,y) dig>(x,y)x3".</summary>
		public string Describe() => string.Join(" ", Legs.Select(l => (l.Kind == EWalk ? "walk" : l.Kind == EDig ? "dig" : l.Kind == EClimb ? "climb" : "bridge") + $">({l.To.X},{l.To.Y})" + (l.Kind != EWalk ? "x" + l.Rows : "")));

		// ---- heap
		private void Push(float f, int idx)
		{
			if (_hn >= _hf.Length) { Array.Resize(ref _hf, _hf.Length * 2); Array.Resize(ref _hi, _hi.Length * 2); }
			int i = _hn++; _hf[i] = f; _hi[i] = idx;
			while (i > 0) { int p = (i - 1) >> 1; if (_hf[p] <= _hf[i]) break; (_hf[p], _hf[i]) = (_hf[i], _hf[p]); (_hi[p], _hi[i]) = (_hi[i], _hi[p]); i = p; }
		}
		private int Pop()
		{
			int top = _hi[0]; _hn--;
			if (_hn > 0)
			{
				_hf[0] = _hf[_hn]; _hi[0] = _hi[_hn]; int i = 0;
				while (true) { int l = 2 * i + 1, r = l + 1, m = i; if (l < _hn && _hf[l] < _hf[m]) m = l; if (r < _hn && _hf[r] < _hf[m]) m = r; if (m == i) break; (_hf[m], _hf[i]) = (_hf[i], _hf[m]); (_hi[m], _hi[i]) = (_hi[i], _hi[m]); i = m; }
			}
			return top;
		}
	}
}
