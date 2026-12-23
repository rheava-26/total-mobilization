using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	public sealed partial class AgentBody
	{
		[AgentDoc("Climb by hanging rope from the bag (Rope, Vine Rope, Silk Rope, Web Rope): you climb with the rope's use held, a piece going up above the rope's top each time the rope's use time allows, within its reach, each through the real item use, up to the row tiles higher. At the top you step off onto the nearest ground. Vanilla's own placement rule decides where a piece will stay; when it will not, this says so, and body_build_up then uses platforms.")]
		public AgentActionResult RopeUp([AgentParam("how many tiles to climb")] int tiles, [AgentParam("the rope item by name; omit for any rope in the bag")] string item = null)
		{
			int type = 0;
			if (!string.IsNullOrWhiteSpace(item)) { var t = RecipeBook.Resolve(item, out string why); if (t == null) return AgentActionResult.Fail(why); type = t[0]; }
			return Begin(new ClimbUpAction(tiles, 0, type, "rope_up")); // rope first; when none can hang here (no ceiling) or the bag has none, platforms or blocks carry the climb
		}
	}

	internal static class Ropes
	{
		public static long Placed, Climbed;
		public static bool IsRope(int x, int y) => TileNav.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tileRope[Main.tile[x, y].TileType];
		public static bool IsRopeItem(Item it) => it != null && !it.IsAir && it.createTile >= 0 && Main.tileRope[it.createTile] && it.createTile != TileID.MinecartTrack;
		public static int Slot(AgentBody b, int type = 0)
		{
			var bag = b.Bag; if (bag == null) return -1;
			for (int i = 0; i < AgentInventory.CursorSlot && i < bag.Length; i++) { var it = bag[i]; if (IsRopeItem(it) && (type == 0 || it.type == type)) return i; }
			return -1;
		}
		public static int Count(IAgentBody b)
		{
			int n = 0; if (b.Bag == null) return 0;
			for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length; i++) if (IsRopeItem(b.Bag[i])) n += b.Bag[i].stack;
			return n;
		}
	}

	/// <summary>
	/// Climbing with rope as a player does: a piece goes on the tile above the top of the rope (vanilla's own placement rule decides what it can hang from), the body hangs on the rope and climbs it, and so on up to the goal row.
	/// The body is held on the rope's centre while it places (the same hold as <see cref="ClimbRopeAction"/>) and steps off sideways onto ground at the top.
	/// </summary>
	internal sealed class RopeUpAction : AgentAction
	{
		private readonly int _tiles; private readonly int _type; private int _x, _goalY, _startY, _slot, _placed, _fails; private float _vy; private bool _hang, _exit; private int _exitDir; private TilePlacer _p;
		private string _lastWhy = "";
		public RopeUpAction(int tiles, int type) { _tiles = tiles; _type = type; }
		public override string Name => "rope_up";
		public override int MaxTicks => 60 * (60 + 6 * Math.Max(1, _tiles));
		public const float Speed = 3f;

		public override AgentActionResult Start(AgentBody b)
		{
			if (_tiles < 1 || _tiles > 400) return Fail("rope_up climbs 1 to 400 tiles");
			_slot = Ropes.Slot(b, _type);
			if (_slot < 0) return Fail("climbing by rope needs rope in the bag (Rope, Vine Rope, Silk Rope or Web Rope); recipes shows how to craft rope");
			var n = b.Npc.NPC; var f = TileNav.FeetTile(n.Bottom);
			_x = (int)(n.Center.X / 16f); _startY = f.Y; _goalY = f.Y - _tiles;
			if (!TileNav.InBounds(_x, _goalY - 4)) return Fail("the climb would leave the world");
			return null;
		}

		private bool Hold(SoldierNPC s)
		{
			var n = s.NPC; n.noGravity = true; s.AgentFallReset(); // on the rope no fall is under way
			if (_exit) { n.velocity = new Vector2(_exitDir * 2f, 0f); return true; }
			// the body hangs on the rope's centre, moved off the middle of the tile when a wall beside it would overlap the body (a shaft two tiles wide)
			float cx = _x * 16 + 8; int r0 = (int)(n.position.Y / 16f), r1 = (int)((n.Bottom.Y - 1f) / 16f); bool wl = false, wr = false;
			for (int y = r0 - (RopeHoldOn ? 1 : 0); y <= r1; y++) { if (TileNav.IsSolid(_x - 1, y)) wl = true; if (TileNav.IsSolid(_x + 1, y)) wr = true; }
			if (RopeHoldOn && (TileNav.IsSolid(_x - 1, r0 - 1) || TileNav.IsSolid(_x + 1, r0 - 1))) SwitchHits.Hit("ROPEHOLD");   // (and the row over the head: a wall the body would rise into by 2 px stopped the climb, seg2-007; LEVY_ROPEHOLD)
			if (n.width / 2f > 8f) { if (wl && !wr) cx = _x * 16 + n.width / 2f + 0.5f; else if (wr && !wl) cx = (_x + 1) * 16 - n.width / 2f - 0.5f; }
			n.velocity = new Vector2(0f, _vy); n.position.X = cx - n.width / 2f;
			return true;
		}

		/// <summary>Ground within three rows under a tile at the rope's top: the body steps off onto it and drops the last tile or two.</summary>
		private static bool FloorNear(int x, int fy) { for (int k = 1; k <= 3; k++) if (TileNav.IsFloor(x, fy + k)) return true; return false; }
		/// <summary>The row the feet land in stepping off at column <paramref name="x"/> (the first floor within three rows under the feet row), or int.MaxValue.</summary>
		private static int LandRow(int x, int fy) { for (int k = 1; k <= 3; k++) if (TileNav.IsFloor(x, fy + k)) return fy + k - 1; return int.MaxValue; }
		/// <summary>Lab switch: LEVY_ROPEMOUTH=0 ends a rope climb at a shaft's mouth with the feet level with the mouth and lets go there.</summary>
		internal static readonly bool RopeMouthOn = Environment.GetEnvironmentVariable("LEVY_ROPEMOUTH") != "0";
		private bool _mouthUp;
		/// <summary>Lab switch: LEVY_ROPELEDGE=0 steps off the rope's top toward the nearest floor within three rows under the feet, though a ledge level with the feet is a column or two further.</summary>
		internal static readonly bool RopeLedgeOn = Environment.GetEnvironmentVariable("LEVY_ROPELEDGE") != "0";
		private int _ledgeX = int.MinValue;
		/// <summary>Lab switch: LEVY_ROPELAND=0 steps off the rope's top onto any floor within three rows under the feet, also one lower than the climb's start.</summary>
		internal static readonly bool RopeLandOn = Environment.GetEnvironmentVariable("LEVY_ROPELAND") != "0";
		private string Done(AgentBody b) => $"climbed {Math.Max(0, _startY - b.FeetTile.Y)} tiles by rope ({_placed} pieces hung)";

		/// <summary>Lab switch: LEVY_ROPEHANG=0 lets go of the rope when a rope climb cannot go on in mid-air (out of rope, a block over it), and the body falls down the shaft.</summary>
		internal static readonly bool RopeHangOn = Environment.GetEnvironmentVariable("LEVY_ROPEHANG") != "0";
		private bool _landing; private string _landWhy = ""; private TilePlacer _land; private int _landTries;

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_landing) return LandTick(b);
			var r = TickInner(b);
			// (agent) a rope climb that cannot go on in mid-air keeps hold of the rope, puts a platform or block from the bag under its feet beside the rope and stands on it, as a player does, before the
			// platforms or blocks carry on: letting go dropped the body down the shaft (out of rope two rows under the top of a 60-row shaft: a 60-row fall and a death, the climb lab; LEVY_ROPEHANG)
			if (r != null && !r.Ok && RopeHangOn && _hang && !FloorUnder(b))
			{
				_landing = true; _landWhy = r.Reason; _exit = false; _vy = 0f; b.Kinematic = Hold; b.Npc.NPC.noGravity = true;
				return null;
			}
			return r;
		}

		/// <summary>The first row whose top edge is at or under the feet: a piece put there holds the body (a platform in a row the feet reach into by a pixel lets the body fall through it).</summary>
		private static int LandRow(NPC n) => (int)Math.Ceiling(n.Bottom.Y / 16f - 0.001f);
		/// <summary>A floor under the feet in one of the body's columns.</summary>
		private static bool FloorUnder(AgentBody b)
		{
			var n = b.Npc.NPC; int ly = LandRow(n), lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1f) / 16f);
			for (int x = lx; x <= rx; x++) if (TileNav.IsFloor(x, ly)) return true;
			return false;
		}
		private AgentActionResult LetGo(AgentBody b, string why) { b.Kinematic = null; b.Npc.NPC.noGravity = false; _landing = false; return Fail(why); }
		private AgentActionResult LandTick(AgentBody b)
		{
			var n = b.Npc.NPC; int ly = LandRow(n); _vy = 0f;
			if (FloorUnder(b)) return LetGo(b, _landWhy);
			if (_land != null)
			{
				var r = _land.Step(b);
				if (r == TilePlacer.R.Working) { Progress = "putting a piece under the feet beside the rope"; return null; }
				var at = _land.T; _land = null;
				if (r == TilePlacer.R.Placed) { SwitchHits.Hit("ROPEHANG"); return LetGo(b, _landWhy + $"; it put {AgentWorld.TileName(at.X, at.Y)} under its feet at ({at.X},{at.Y}) beside the rope and stands on it"); }
				if (++_landTries >= 3) return LetGo(b, _landWhy);
			}
			int slot = -1;
			for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length && slot < 0; i++) { var it = b.Bag[i]; if (it != null && !it.IsAir && it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]) slot = i; }
			if (slot < 0) slot = PillarUpAction.BlockSlot(b, 0);
			if (slot < 0) return LetGo(b, _landWhy);
			int lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1f) / 16f);
			for (int x = lx; x <= rx; x++)
			{
				if (x == _x || TileNav.IsSolid(x, ly) || Ropes.IsRope(x, ly)) continue;
				Tile t = Main.tile[x, ly]; if (t.HasTile && !Main.tileCut[t.TileType]) continue;
				_land = new TilePlacer(slot, b.Bag[slot], new Point(x, ly)); Progress = "putting a piece under the feet beside the rope"; return null;
			}
			return LetGo(b, _landWhy);
		}

		private AgentActionResult TickInner(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			int fy = (int)((n.Bottom.Y - 1f) / 16f), headTile = (int)(n.position.Y / 16f);
			if (_exit)
			{
				// at the top: slide sideways until there is floor under the body, then let go
				int footX = (int)(n.Center.X / 16f); Progress = $"stepping off the rope at ({footX},{fy})";
				// (agent) the floor stepped off onto is above the row the climb started from: a 1-row climb stepped off onto a floor 2 rows lower and answered "climbed 1 tiles" (seg3-045; LEVY_ROPELAND)
				bool landOk = !RopeLandOn || LandRow(footX, fy) < _startY;
				if (!landOk && FloorNear(footX, fy)) SwitchHits.Hit("ROPELAND");
				bool overLedge = _ledgeX == int.MinValue || (_exitDir < 0 ? n.position.X + 6f <= (_ledgeX + 1) * 16 : n.position.X + n.width - 6f >= _ledgeX * 16);   // (the box 6 px over the ledge's column: it stands there)
				if ((FloorNear(footX, fy) && landOk && footX != _x && !TileNav.IsSolid(footX, fy) && !TileNav.IsSolid(footX, fy - 1) && overLedge) || Age > MaxTicks - 30) { b.Kinematic = null; n.noGravity = false; n.velocity = Vector2.Zero; Ropes.Climbed += _startY - fy; return Ok(Done(b) + $", stepped off at ({footX},{fy})"); }
				if (Math.Abs(n.Center.X / 16f - _x) > 6) { b.Kinematic = null; n.noGravity = false; return Fail("could not step off the rope at the top: " + Done(b)); }
				if (RopeStallOn) { if (float.IsNaN(_stallX) || Math.Abs(n.position.X - _stallX) >= 1f) { _stallX = n.position.X; _stall = 0; } else if (++_stall > 30) { b.Kinematic = null; n.noGravity = false; SwitchHits.Hit("ROPESTALL"); return Fail($"could not step off the rope at ({_x},{fy}): {Blocker(n, _exitDir, 0)} is in the way; " + Done(b)); } }
				return null;
			}
			if (_p != null)
			{
				var r = _p.Step(b);
				if (r == TilePlacer.R.Working) { Progress = "hanging rope"; return null; }
				if (r == TilePlacer.R.Placed) { _placed++; Ropes.Placed++; _fails = 0; }
				else { _fails++; _lastWhy = _p.Why; if (!_hang) { b.Kinematic = null; return Fail($"rope can't hang here at ({_p.T.X},{_p.T.Y}): {_lastWhy}; rope needs rope or a block next to it to stay (body_build_up uses platforms)"); } }
				_p = null;
			}
			if (fy <= _goalY)
			{
				// at the goal: step off onto ground when the rope top is over a shaft
				_vy = 0f;
				int dirX = 0; _ledgeX = int.MinValue;
				// (agent) a ledge level with the feet within four columns is stepped onto first, as a player steps off a rope's top onto the ledge beside it, before a floor lower down (the step off
				// at seg1-006 let go over a two-row drop beside the ledge and fell back to a row over its start; LEVY_ROPELEDGE)
				if (RopeLedgeOn)
					for (int k = 1; k <= 4 && dirX == 0; k++) foreach (int sd in new[] { -1, 1 })
						if (TileNav.IsFloor(_x + sd * k, fy + 1) && !TileNav.IsSolid(_x + sd * k, fy) && !TileNav.IsSolid(_x + sd * k, fy - 1) && !TileNav.IsSolid(_x + sd * k, fy - 2) && (!RopeStallOn || PathClear(sd, k, fy))) { dirX = sd; _ledgeX = _x + sd * k; SwitchHits.Hit("ROPELEDGE"); break; }
				for (int k = 1; k <= 4 && dirX == 0; k++) foreach (int sd in new[] { -1, 1 })
					if (FloorNear(_x + sd * k, fy) && !TileNav.IsSolid(_x + sd * k, fy) && !TileNav.IsSolid(_x + sd * k, fy - 1) && (!RopeStallOn || PathClear(sd, k, fy))) { dirX = sd; break; }
				// at the goal at a shaft's mouth (the feet level with the ground's top row beside the rope, a ledge one row up): the climb asked for is done, as before
				// (handing it to blocks there had the pillar take the rope down: the full lab's craft rope checks)
				bool mouth = false;
				for (int k = 1; k <= 2 && !mouth; k++) foreach (int sd in new[] { -1, 1 }) if (TileNav.IsFloor(_x + sd * k, fy) && !TileNav.IsSolid(_x + sd * k, fy - 1) && !TileNav.IsSolid(_x + sd * k, fy - 2)) { mouth = true; break; }
				// (agent) at a shaft's mouth with the ground one row up and nothing level with the feet: one row more up the rope, then the step off onto the ground, as a player climbs over the lip
				// (the rope climb stops the feet at the goal row, level with the mouth, where letting go dropped the body back down the shaft: the full lab's craft rope check; LEVY_ROPEMOUTH)
				if (dirX == 0 && mouth && RopeMouthOn && RopePaceOn && !_mouthUp && !TileNav.IsFloor(_x, fy + 1)) { _mouthUp = true; _goalY = fy - 1; SwitchHits.Hit("ROPEMOUTH"); return null; }
				if (TileNav.IsFloor(_x, fy + 1) || (dirX == 0 && (mouth || !RopeStallOn))) { b.Kinematic = null; n.noGravity = false; Ropes.Climbed += _startY - fy; return Ok(Done(b)); }
				// (no ground a step off can reach and no ledge at the lip: the body would let go and drop back down the rope; the climb is handed to platforms or blocks, LEVY_ROPESTALL;
				// seg1-056 dropped back to its start when the climb ended here)
				if (dirX == 0) { b.Kinematic = null; n.noGravity = false; SwitchHits.Hit("ROPESTALL"); return Fail($"no ground to step onto from the rope at ({_x},{fy}) within 4 tiles; " + Done(b)); }
				_exit = true; _exitDir = dirX; _stall = 0; _stallX = n.position.X; return null;
			}
			if (!_hang)
			{
				// begin: put the first piece at the feet tile if there is none
				if (!Ropes.IsRope(_x, fy))
				{
					int sl = Ropes.Slot(b, _type); if (sl < 0) return Fail("ran out of rope");
					_p = new TilePlacer(sl, b.Bag[sl], new Point(_x, fy)); Progress = $"hanging the first rope at ({_x},{fy})"; return null;
				}
				_hang = true; b.Kinematic = Hold;
			}
			if (RopePaceOn) return PaceTick(b, n, fy);
			// the top of the rope above the feet
			int top = fy; while (Ropes.IsRope(_x, top - 1) && top > _goalY) top--;
			int next = top - 1;
			bool needMore = top > _goalY;
			bool canReach = AgentWorld.InReach(n.position, _x, next, 0);
			int rs = Ropes.Slot(b, _type);
			if (needMore && canReach && rs >= 0)
			{
				_vy = 0f;
				if (_fails >= 3) { b.Kinematic = null; n.noGravity = false; return Fail($"rope stopped hanging at ({_x},{next}) after {_placed} pieces: {_lastWhy}; " + Done(b)); }
				_p = new TilePlacer(rs, b.Bag[rs], new Point(_x, next)); Progress = $"hanging rope at ({_x},{next})"; return null;
			}
			if (needMore && rs < 0 && fy <= top) { b.Kinematic = null; n.noGravity = false; return Fail($"ran out of rope after {_placed} pieces: " + Done(b)); }
			if (fy <= top && needMore) { b.Kinematic = null; n.noGravity = false; return Fail($"the rope's top at ({_x},{top}) is out of reach of the next piece: " + Done(b)); }
			_vy = -Speed; // climb the rope that hangs there
			Progress = $"rope climb at y={fy}, rope top {top}, goal {_goalY}";
			// a climb that does not rise (a block over the head, a wall the body overlaps): the rope cannot carry it further, and the platforms or blocks take over (it hung 30 s under a ceiling: seg2-045, seg3-066; LEVY_ROPESTALL)
			if (RopeStallOn) { if (float.IsNaN(_stallY) || Math.Abs(n.position.Y - _stallY) >= 1f) { _stallY = n.position.Y; _stall = 0; } else if (++_stall > 40) { b.Kinematic = null; n.noGravity = false; SwitchHits.Hit("ROPESTALL"); return Fail($"the rope climb stopped at ({_x},{fy}): {Blocker(n, 0, -1)} is over the body; " + Done(b)); } }
			return null;
		}

		/// <summary>Lab switch: LEVY_ROPEPACE=0 stops on the rope for every piece (the hands emptied between pieces, a piece only within the plain reach) and climbs at a fixed 3 px a tick.</summary>
		internal static readonly bool RopePaceOn = Environment.GetEnvironmentVariable("LEVY_ROPEPACE") != "0";
		private HeldPlacer _held; private int _waitTicks, _refused;

		/// <summary>
		/// (agent) Climbing with rope at a player's pace (LEVY_ROPEPACE): the use button stays held, so a piece goes up above the rope's top at the rope's own use time (8 ticks) wherever the rope's own reach
		/// allows (4 tiles over the head plus its 3); meanwhile the body climbs the rope that is there with the player's climb (0.2 px a tick faster each tick up to 3, then 0.02 up to 8) while the tile over its
		/// head is rope (Player.Update's own test), and waits for the next piece when it is not. A block over the rope's top ends the rope climb with the reason, and the platforms or blocks carry on (ClimbUpAction).
		/// </summary>
		private AgentActionResult PaceTick(AgentBody b, NPC n, int fy)
		{
			// as Player.Update climbs a rope: up only while the tile 16 px over the head is rope, so the rope goes three rows over the goal row for the feet to reach it
			int ropeGoal = _goalY - 3;
			int top = fy; while (Ropes.IsRope(_x, top - 1) && top > ropeGoal) top--;
			int next = top - 1; bool needMore = top > ropeGoal; bool atTop = !Ropes.IsRope(_x, (int)(n.position.Y - 16f) / 16);
			int rs = Ropes.Slot(b, _type);
			if (needMore)
			{
				Tile nt = Main.tile[_x, next];
				bool blocked = TileNav.IsSolid(_x, next) || (nt.HasTile && !Main.tileRope[nt.TileType] && !Main.tileCut[nt.TileType] && !TileID.Sets.BreakableWhenPlacing[nt.TileType]);
				if (blocked && atTop) { b.Kinematic = null; n.noGravity = false; SwitchHits.Hit("ROPEPACE"); return Fail($"the rope stopped at ({_x},{top}): {AgentWorld.TileName(_x, next)} at ({_x},{next}) is over it; " + Done(b)); }
				if (rs < 0 && atTop) { b.Kinematic = null; n.noGravity = false; return Fail($"ran out of rope after {_placed} pieces: " + Done(b)); }
				if (!blocked && rs >= 0 && AgentWorld.InReach(n.position, _x, next, b.Bag[rs].tileBoost))
				{
					if (_held == null || _held.Slot != rs || !_held.Matches(b)) _held = new HeldPlacer(rs, b.Bag[rs]);
					if (_held.Hold(b, new Point(_x, next))) { _placed++; Ropes.Placed++; _waitTicks = 0; SwitchHits.Hit("ROPEPACE"); }
					else if (++_waitTicks > 45) { _waitTicks = 0; if (++_refused >= 3) { b.Kinematic = null; n.noGravity = false; return Fail($"rope stopped hanging at ({_x},{next}) after {_placed} pieces: vanilla refused it there; " + Done(b)); } }
				}
				else _held?.Release(b);
			}
			else _held?.Release(b);
			// the climb: up while the feet are under the rope's top, the speed building as a player's does; at the top the body waits for the next piece
			if (!atTop) { if (_vy > -3f) _vy -= 0.2f; else _vy -= 0.02f; if (_vy < -8f) _vy = -8f; }
			else _vy = 0f;
			Progress = $"rope climb at y={fy}, rope top {top}, goal {_goalY}";
			if (RopeStallOn && !atTop) { if (float.IsNaN(_stallY) || Math.Abs(n.position.Y - _stallY) >= 1f) { _stallY = n.position.Y; _stall = 0; } else if (++_stall > 40) { b.Kinematic = null; n.noGravity = false; SwitchHits.Hit("ROPESTALL"); return Fail($"the rope climb stopped at ({_x},{fy}): {Blocker(n, 0, -1)} is over the body; " + Done(b)); } }
			return null;
		}

		private int _stall; private float _stallX = float.NaN, _stallY = float.NaN;
		/// <summary>Lab switch: LEVY_ROPEHOLD=0 holds the body on the rope by the walls beside its own rows only.</summary>
		internal static readonly bool RopeHoldOn = Environment.GetEnvironmentVariable("LEVY_ROPEHOLD") != "0";
		/// <summary>Lab switch: LEVY_ROPESTALL=0 lets a rope climb that does not rise, a step off into a wall, or a top with no ground run on (they stood still 30 s).</summary>
		internal static readonly bool RopeStallOn = Environment.GetEnvironmentVariable("LEVY_ROPESTALL") != "0";

		/// <summary>The body's three rows at row <paramref name="fy"/> are clear in each column from the rope to the k-th one on side <paramref name="sd"/>: a step off at this height is not into a wall.</summary>
		private bool PathClear(int sd, int k, int fy)
		{
			for (int m = 1; m <= k; m++) for (int y = fy - 2; y <= fy; y++) if (TileNav.IsSolid(_x + sd * m, y)) return false;
			return true;
		}

		/// <summary>The block that stops the body (over its head for dy -1, beside it for a side), named with its tile.</summary>
		private static string Blocker(NPC n, int side, int dy)
		{
			int x0 = (int)(n.position.X / 16f), x1 = (int)((n.position.X + n.width - 1f) / 16f), top = (int)(n.position.Y / 16f), bot = (int)((n.Bottom.Y - 1f) / 16f);
			if (dy < 0) { for (int y = top - 1; y >= top - 2; y--) for (int x = x0; x <= x1; x++) if (TileNav.IsSolid(x, y)) return $"{AgentWorld.TileName(x, y)} at ({x},{y})"; }
			else { int x = side > 0 ? x1 + 1 : x0 - 1; for (int y = top; y <= bot; y++) if (TileNav.IsSolid(x, y)) return $"{AgentWorld.TileName(x, y)} at ({x},{y})"; }
			return "a block";
		}

		public override void Cleanup(AgentBody b) { b.Kinematic = null; var n = b.Npc; if (n != null) { n.NPC.noGravity = false; if (n.NPC.velocity.Y < 0f) n.NPC.velocity.Y = 0f; } }
	}

	/// <summary>
	/// The climb a player makes from what the bag holds: rope first (hung and climbed), then platforms, one action. Rope that cannot hang here (nothing to hang from within reach) hands the rest of the climb to the platforms
	/// when there are any. It is what body_build_up, climb_out, go_to and return_home start.
	/// </summary>
	internal sealed class ClimbUpAction : AgentAction
	{
		private readonly int _tiles, _type, _ropeType; private readonly string _name; private AgentAction _cur; private bool _onPlatforms; private int _startY; private string _ropeNote = "";
		public ClimbUpAction(int tiles, int type, int ropeType = 0, string name = "build_up") { _tiles = tiles; _type = type; _ropeType = ropeType; _name = name; }
		public override string Name => _name;
		public static bool HasPlatform(AgentBody b, int type)
		{
			for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length; i++) { var it = b.Bag[i]; if (it != null && !it.IsAir && it.createTile >= 0 && TileID.Sets.Platforms[it.createTile] && (type <= 0 || it.type == type)) return true; }
			return false;
		}
		public override int MaxTicks => 60 * (60 + 10 * Math.Max(1, _tiles));
		public static bool Wants(AgentBody b, int type) => type == 0 && Ropes.Slot(b) >= 0;

		public override AgentActionResult Start(AgentBody b)
		{
			_startY = b.FeetTile.Y;
			// in deep water a player swims up: the climb starts with a swim, and the rope or platforms carry on from where it rises no further (a pillar in a pool could not put a block down: seg3-033, LEVY_SWIMUP)
			var fe = b.FeetTile;
			if (SwimUp.On && !_swam && b.Npc.NPC.wet && TileNav.IsDeepWater(fe.X, fe.Y) && TileNav.IsDeepWater(fe.X, fe.Y - 1)) { _swam = true; SwitchHits.Hit("SWIMUP"); var sw = new SwimUp(_startY - _tiles); var sr = sw.Start(b); if (sr == null) { _cur = sw; return null; } }
			return StartRope(b);
		}
		private bool _swam;

		/// <summary>Lab switch: LEVY_ROPEROOF=0 starts a rope climb under a block that is right over the head (the rope then fails a few seconds later and the platforms or blocks take over).</summary>
		internal static readonly bool RopeRoofOn = Environment.GetEnvironmentVariable("LEVY_ROPEROOF") != "0";
		private AgentActionResult StartRope(AgentBody b)
		{
			// (agent) a block within two rows over the head in the rope's column: the rope cannot go up there, so the climb starts with the platforms or blocks (a climb under rock spent 4 s on rope
			// pieces vanilla refused before every pillar: squad-122; LEVY_ROPEROOF)
			if (RopeRoofOn && Ropes.Slot(b, _ropeType) >= 0)
			{
				var n = b.Npc.NPC; int rx = (int)(n.Center.X / 16f), head = (int)(n.position.Y / 16f);
				for (int y = head - 1; y >= head - 2; y--)
					if (TileNav.IsSolid(rx, y)) { SwitchHits.Hit("ROPEROOF"); _ropeNote = $"{AgentWorld.TileName(rx, y)} at ({rx},{y}) is over the head"; return StartPlatforms(b, Math.Max(1, _tiles - (_startY - b.FeetTile.Y))); }
			}
			var rope = new RopeUpAction(Math.Max(1, _tiles - (_startY - b.FeetTile.Y)), _ropeType);
			var r = rope.Start(b);
			if (r == null) { _cur = rope; return null; }
			if (!r.Ok) { _ropeNote = r.Reason; return StartPlatforms(b, Math.Max(1, _tiles - (_startY - b.FeetTile.Y))); }
			return r;
		}

		private AgentActionResult StartPlatforms(AgentBody b, int tiles)
		{
			_onPlatforms = true;
			AgentAction bu = !HasPlatform(b, _type) && PillarUpAction.HasBlocks(b, _type) ? new PillarUpAction(Math.Max(1, tiles), _type) : new BuildUpAction(Math.Max(1, tiles), _type);
			var r = bu.Start(b);
			if (r == null) { _cur = bu; return null; }
			if (!r.Ok && _ropeNote.Length > 0) return Fail(r.Reason + " (rope: " + _ropeNote + ")");
			if (r.Ok && _ropeNote.Length > 0) return Ok(r.Reason + " (rope could not hang: " + _ropeNote + ")");
			return r;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			_cur.Age++;
			var r = _cur.Tick(b);
			if (r == null && _cur.Age > _cur.MaxTicks) r = Fail(_cur.Name + " timed out");
			if (r == null) { Progress = _cur.Progress; return null; }
			if (_cur is SwimUp)
			{
				_cur.Cleanup(b); _swimNote = r.Reason;
				if (r.Ok) return Ok(r.Reason);
				var sr = StartRope(b); return sr == null ? null : sr.Ok ? Ok(sr.Reason + " (" + _swimNote + ")") : Fail(sr.Reason + " (" + _swimNote + ")");
			}
			if (_onPlatforms) return r.Ok && _ropeNote.Length > 0 ? Ok(r.Reason + " (the rope could not hang for the rest: " + _ropeNote + ")") : r;
			if (r.Ok) return r;
			// rope could not go on: platforms take the rest of the climb, from where the body is now
			_ropeNote = r.Reason; _cur.Cleanup(b);
			int left = Math.Max(1, _tiles - (_startY - b.FeetTile.Y));
			var p = StartPlatforms(b, left);
			return p;
		}
		public override void Cleanup(AgentBody b) { _cur?.Cleanup(b); }
		private string _swimNote = "";
	}

	/// <summary>Swimming up in deep water as a player does (the jump key held): the body rises toward the goal row and is done there, or where it rises no further (at the surface, or under a roof).</summary>
	internal sealed class SwimUp : AgentAction
	{
		private readonly int _goalY; private int _startY, _still; private float _lastY;
		/// <summary>Lab switch: LEVY_SWIMUP=0 starts a climb in deep water with rope or blocks as on dry ground.</summary>
		internal static readonly bool On = Environment.GetEnvironmentVariable("LEVY_SWIMUP") != "0";
		public SwimUp(int goalY) { _goalY = goalY; }
		public override string Name => "swim_up";
		public override int MaxTicks => 60 * 40;
		public override AgentActionResult Start(AgentBody b) { _startY = b.FeetTile.Y; _lastY = b.Npc.NPC.position.Y; return null; }
		public override AgentActionResult Tick(AgentBody b)
		{
			var n = b.Npc.NPC; var f = b.FeetTile;
			if (f.Y <= _goalY + 1) { b.Goal = null; b.Steer = false; return Ok($"swam up {_startY - f.Y} tiles to ({f.X},{f.Y})"); }
			b.Goal = new Vector2(n.Center.X, (_goalY + 1) * 16f); b.Steer = true; b.Still = false;   // the goal held over the head: the body swims up while it is above (SoldierNPC.SwimAssist)
			if (n.position.Y < _lastY - 1f) { _lastY = n.position.Y; _still = 0; }
			else if (++_still > 45) { b.Goal = null; b.Steer = false; return Fail($"swam up {_startY - f.Y} tiles and rose no further at ({f.X},{f.Y})"); }
			Progress = $"swimming up at y={f.Y}, goal {_goalY}";
			return null;
		}
		public override void Cleanup(AgentBody b) { b.Goal = null; b.Steer = false; }
	}

	/// <summary>
	/// Rope hung behind a dig that goes down: each time the body is a row or more below the last piece, the next piece goes on the tile above its feet, so the shaft can be climbed back. It takes the dig's tick while it places.
	/// Gives up (and says why) after three pieces vanilla would not hang, as there may be nothing to hang the first one from.
	/// </summary>
	internal sealed class RopeTrail
	{
		public bool On = true; public int Placed; public string Why = ""; private int _fails, _lastRow = int.MinValue, _x = int.MinValue; private TilePlacer _p; private bool _wait, _off;
		public string Summary() => Placed > 0 ? $"hung {Placed} rope" : _off ? "no rope hung: " + Why : "";
		public bool Step(AgentBody b)
		{
			if (!On || _off) return false;
			var n = b.Npc?.NPC; if (n == null) return false;
			if (_p != null)
			{
				var r = _p.Step(b);
				if (r == TilePlacer.R.Working) return true;
				if (r == TilePlacer.R.Placed) { Placed++; Ropes.Placed++; _fails = 0; _lastRow = _p.T.Y; _wait = true; }
				else { _fails++; Why = _p.Why; if (_fails >= 3) _off = true; }
				_p = null; return true;
			}
			if (_wait) { if (!TilePlacer.Drain(b)) return true; _wait = false; }
			int slot = Ropes.Slot(b); if (slot < 0) return false;
			int x = (int)(n.Center.X / 16f), fy = (int)((n.Bottom.Y - 1f) / 16f);
			if (_x != x) { _x = x; _lastRow = int.MinValue; }
			if (_lastRow == int.MinValue) { if (!(Ropes.IsRope(x, fy) || fy >= 0)) return false; _lastRow = fy - 1; }
			int next = _lastRow + 1;
			if (Ropes.IsRope(x, next)) { _lastRow = next; return false; }
			if (next > fy) return false;
			if (!AgentWorld.InReach(n.position, x, next, 0)) { _lastRow = fy - 1; return false; }
			_p = new TilePlacer(slot, b.Bag[slot], new Point(x, next));
			return true;
		}
	}
}
