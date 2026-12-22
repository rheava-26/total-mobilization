using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// Climbing with solid blocks the way a player pillars up: jump, and at the top of the jump place a block on the tile the feet just left, land on it, and again. Used when the bag holds no platforms:
	/// any block the player can place (Dirt Block, Stone Block, wood, bricks) works, the biggest stack first. A block in the way overhead is mined first.
	/// </summary>
	internal sealed class PillarUpAction : AgentAction
	{
		private readonly int _tiles; private int _type, _slot, _startY, _goalY, _placed, _mined, _fails; private TilePlacer _p; private MineAction _mine; private int _floorRow, _airTicks, _settle; private string _lastWhy = "";
		public PillarUpAction(int tiles, int type) { _tiles = tiles; _type = type; }
		/// <summary>Lab switch: LEVY_PILLARCLEAR=0 places the block once the feet are within 2 px over the tile (the body still overlaps it).</summary>
		internal static readonly bool PillarClearOn = Environment.GetEnvironmentVariable("LEVY_PILLARCLEAR") != "0";
		/// <summary>Lab switch: LEVY_PILLARROPE=0 leaves rope in the tile a pillar block goes into (vanilla then refuses the block).</summary>
		internal static readonly bool PillarRopeOn = Environment.GetEnvironmentVariable("LEVY_PILLARROPE") != "0";
		/// <summary>Lab switch: LEVY_PILLARTORCH=0 leaves a torch (or other small tile) in the tile a pillar block goes into (vanilla then refuses the block).</summary>
		internal static readonly bool PillarTorchOn = Environment.GetEnvironmentVariable("LEVY_PILLARTORCH") != "0";
		/// <summary>A tile a block cannot be placed into that the body may knock out: a torch, a sign of cave clutter, a plant stem: not solid, not a platform or rope, not grass that a placement cuts by itself.</summary>
		private static bool Blocker(int x, int y)
		{
			if (!TileNav.InBounds(x, y)) return false;
			Tile t = Main.tile[x, y]; if (!t.HasTile) return false;
			ushort ty = t.TileType;
			return !Main.tileSolid[ty] && !Main.tileSolidTop[ty] && !Main.tileRope[ty] && !Main.tileCut[ty] && !TileID.Sets.BreakableWhenPlacing[ty];
		}
		/// <summary>Lab switch: LEVY_PILLARALIGN=0 mines the wall column the body overlaps by a few px instead of sliding off it.</summary>
		internal static readonly bool PillarAlignOn = Environment.GetEnvironmentVariable("LEVY_PILLARALIGN") != "0";
		private int _aligns;
		/// <summary>
		/// The slide (px, smallest first, at most 6) that clears the two rows over the body's head of solid tiles in every column the body covers, the body staying clear of solids where it stands and over the pillar's column;
		/// 0 when the rows overhead are already clear or no slide clears them (a roof over the pillar column itself is mined as before).
		/// </summary>
		private static bool BuAlignOn => BuildUpAction.BuAlignOn;
		internal static float AlignShift(NPC n, int headRow)
		{
			bool Clear(float left)
			{
				// (the box's true right edge: a body 0.6 px into the next column bumps a block there as the collision sees it, where (width - 1) did not; seg3-064's pillar jumps hit it seven times)
				int x0 = (int)(left / 16f), x1 = BuAlignOn ? (int)Math.Ceiling((left + n.width) / 16f - 0.001f) - 1 : (int)((left + n.width - 1f) / 16f);
				for (int x = x0; x <= x1; x++) for (int k = 1; k <= 2; k++) if (TileNav.IsSolid(x, headRow - k)) return false;
				return true;
			}
			if (Clear(n.position.X)) return 0f;
			int cx = (int)(n.Center.X / 16f);
			for (int d = 1; d <= 6; d++)
				foreach (int sd in new[] { -1, 1 })
				{
					float left = n.position.X + sd * d;
					if ((int)((left + n.width / 2f) / 16f) != cx) continue;   // the body stays over the pillar's column
					if (Collision.SolidCollision(new Vector2(left, n.position.Y), n.width, n.height - 2)) continue;
					if (Clear(left)) return sd * d;
				}
			return 0f;
		}
		/// <summary>Lab switch: LEVY_PILLARWATER=0 waits for ground under a pillar started in deep water (there is none).</summary>
		internal static readonly bool PillarWaterOn = Environment.GetEnvironmentVariable("LEVY_PILLARWATER") != "0";
		/// <summary>Lab switch: LEVY_PILLARSTEP=0 fills the rows under a jump from the bottom up, also where a wall beside the column would hold one block at the top of the jump.</summary>
		internal static readonly bool PillarStepOn = Environment.GetEnvironmentVariable("LEVY_PILLARSTEP") != "0";
		private bool _stepJump;
		/// <summary>A block at (x, y) would hold by vanilla's rule (a block, rope or wall beside it, or a wall behind it), so a pillar jump can put its one block there.</summary>
		private static bool StepHolds(int x, int y, int create) => TileNav.InBounds(x, y) && (Main.tile[x, y].WallType > 0 || TileNav.IsSolid(x - 1, y) || TileNav.IsSolid(x + 1, y)) && PlaceRules.PlayerAttaches(x, y, create);
		/// <summary>Lab switch: LEVY_PILLARMULTI=0 puts one block under the feet a jump, the hands emptied between blocks.</summary>
		internal static readonly bool PillarMultiOn = Environment.GetEnvironmentVariable("LEVY_PILLARMULTI") != "0";
		private HeldPlacer _held;
		/// <summary>Lab switch: LEVY_PILLARROOM=0 clears only the centre column overhead before a pillar jump.</summary>
		internal static readonly bool PillarRoomOn = Environment.GetEnvironmentVariable("LEVY_PILLARROOM") != "0";
		public override string Name => "build_up";
		public override int MaxTicks => 60 * (60 + 10 * Math.Max(1, _tiles));

		/// <summary>A solid block the player can place as a floor: not a platform, not furniture, not a plant or a liquid.</summary>
		public static bool IsBlockItem(Item it) => it != null && !it.IsAir && it.createTile >= 0 && it.createTile < TileLoader_Count() && Main.tileSolid[it.createTile] && !Main.tileSolidTop[it.createTile] && !TileID.Sets.Platforms[it.createTile] && !Main.tileFrameImportant[it.createTile] && !Main.tileRope[it.createTile];
		private static int TileLoader_Count() => Terraria.ModLoader.TileLoader.TileCount;

		private static int Rank(Item it) => it.type == ItemID.DirtBlock ? 0 : it.type == ItemID.StoneBlock || it.type == ItemID.MudBlock || it.type == ItemID.AshBlock || it.type == ItemID.ClayBlock ? 1 : it.type == ItemID.Wood ? 3 : 2;

		/// <summary>The slot of the block to build with (the given type, else the biggest stack of blocks), or -1.</summary>
		public static int BlockSlot(AgentBody b, int type)
		{
			int best = -1;
			for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length; i++)
			{
				var it = b.Bag[i]; if (!IsBlockItem(it)) continue;
				if (type > 0) { if (it.type == type) return i; continue; }
				if (best < 0 || Rank(it) < Rank(b.Bag[best]) || Rank(it) == Rank(b.Bag[best]) && it.stack > b.Bag[best].stack) best = i; // dirt and stone first (a player pillars with what is cheap), the biggest stack among equals
			}
			return best;
		}
		public static bool HasBlocks(AgentBody b, int type) => BlockSlot(b, type) >= 0;

		public override AgentActionResult Start(AgentBody b)
		{
			if (_tiles < 1 || _tiles > 400) return Fail("build_up climbs 1 to 400 tiles");
			_slot = BlockSlot(b, _type);
			if (_slot < 0) return Fail(_type > 0 ? AgentWorld.ItemName(_type) + " is not a solid block in the bag (blocks and platforms both work for climbing)" : "climbing by building needs platforms or solid blocks in the bag (Dirt Block, Stone Block, Wood...); a Wood Platform is made by hand: 1 wood makes 2");
			_type = b.Bag[_slot].type;
			Point f = b.FeetTile; _startY = f.Y; _goalY = f.Y - _tiles;
			if (!TileNav.InBounds(f.X, _goalY - 6)) return Fail("the climb would leave the world");
			b.HeldJump = true;   // (agent) its jumps are held jumps (LEVY_HELDJUMP)
			return null;
		}

		private string Done(AgentBody b) => $"climbed {_startY - b.FeetTile.Y} tiles by pillaring ({_placed} blocks of {AgentWorld.ItemName(_type)} placed, {_mined} blocks mined)";

		public override AgentActionResult Tick(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			int fy = (int)((n.Bottom.Y - 1f) / 16f), cx = (int)(n.Center.X / 16f), headRow = (int)(n.position.Y / 16f);
			if (fy <= _goalY && b.Npc.AgentGrounded) return Ok(Done(b)); // standing there, not at the top of a jump
			int slot = BlockSlot(b, _type); if (slot < 0) return Fail($"ran out of blocks after {_placed}: " + Done(b));
			if (_mine != null)
			{
				_mine.Age++; var r = _mine.Tick(b);
				if (r == null && _mine.Age > _mine.MaxTicks) r = Fail("timed out");
				if (r == null) { Progress = "clearing the way overhead"; return null; }
				_mine = null; if (!r.Ok) return Fail($"build_up stopped ({Done(b)}) while clearing overhead: {r.Reason}"); _mined++;
			}
			if (_p != null)
			{
				var r = _p.Step(b);
				if (r == TilePlacer.R.Working) { Progress = "placing a block under the feet"; return null; }
				if (r == TilePlacer.R.Placed) { _placed++; _fails = 0; _settle = 0; _aligns = 0; } else { _fails++; _lastWhy = _p.Why; if (_fails >= 8) return Fail($"build_up stopped ({Done(b)}): a block would not go down: {_lastWhy}"); }
				_p = null; return null;
			}
			bool onGround = b.Npc.AgentGrounded;
			if (onGround)
			{
				_airTicks = 0; _floorRow = fy + 1;
				if (_held != null && !TilePlacer.Drain(b)) return null;   // (the held use of the last jump runs out before a pickaxe or a new use starts)
				if (++_settle < 4) return null; // land first: the pillar is stepped one block at a time
				// rope hanging in the tile the next block goes into (a rope climb that could not go on hung it there): taken down first, as vanilla puts no block on a rope tile (seg3-066, LEVY_PILLARROPE)
				if (PillarRopeOn && Ropes.IsRope(cx, fy)) { SwitchHits.Hit("PILLARROPE"); var rp = new Point(cx, fy); _mine = new MineAction(rp, false) { Careful = true }; var rr = _mine.Start(b); if (rr == null) return null; _mine = null; if (!rr.Ok) return Fail($"build_up stopped ({Done(b)}): the rope at {P(rp)} where the next block goes cannot be taken down: {rr.Reason}"); return null; }
				// a torch (a dig hangs one every few rows of its shaft) or other small tile in the tile the next block goes into: knocked out first, as vanilla puts no block there (Belle's 48-row pillar out of Ada's shaft stopped at once on a torch; LEVY_PILLARTORCH)
				if (PillarTorchOn && Blocker(cx, fy)) { SwitchHits.Hit("PILLARTORCH"); var tp = new Point(cx, fy); _mine = new MineAction(tp, false) { Careful = true }; var tr = _mine.Start(b); if (tr == null) return null; _mine = null; if (!tr.Ok) return Fail($"build_up stopped ({Done(b)}): the {AgentWorld.TileName(tp.X, tp.Y)} at {P(tp)} where the next block goes cannot be taken out: {tr.Reason}"); return null; }
				// (agent) the 20 px body overlaps the wall column of a 2-wide shaft by 2 px: it slides those few px off the wall rather than mine the wall at every row (Belle's pillar out of Ada's shaft mined a wall block a row; LEVY_PILLARALIGN)
				if (PillarAlignOn && _aligns < 20 && AlignShift(n, headRow) is float sh && sh != 0f)   // (a slide that does not come off in 20 ticks: the wall is mined as before)
				{ _aligns++; SwitchHits.Hit("PILLARALIGN"); n.position.X += Math.Sign(sh) * Math.Min(Math.Abs(sh), 2f); n.velocity.X = 0f; return null; }
				// a block overhead (a roof, the dirt that sealed a shaft) is mined before the jump: over both of the body's columns (the 20 px body bumped a block over its other edge and the jump fell short, LEVY_PILLARROOM)
				int lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1f) / 16f);
				for (int k = 1; k <= 2; k++)
					for (int x = PillarRoomOn ? lx : cx; x <= (PillarRoomOn ? rx : cx); x++)
						if (TileNav.IsSolid(x, headRow - k)) { if (x != cx) SwitchHits.Hit("PILLARROOM"); var mp = new Point(x, headRow - k); _mine = new MineAction(mp, false) { Careful = true }; var r = _mine.Start(b); if (r == null) return null; _mine = null; if (!r.Ok) return Fail($"build_up stopped ({Done(b)}): the way overhead at {P(mp)} cannot be cleared: {r.Reason}"); _mined++; return null; }
				if (PillarClearOn && !TilePlacer.Drain(b)) { SwitchHits.Hit("PILLARCLEAR"); return null; }   // the hands free before the jump: under a low roof the body is over the tile for a few ticks only
				// (agent) a tile that hurts on touch beside or over the rows the jump rises into: the pillar stops there with the reason (LEVY_CLIMBHAZARD)
				if (BuildUpAction.ClimbHazardOn && BuildUpAction.HazardOver(lx, rx, fy) is Point hz) { SwitchHits.Hit("CLIMBHAZARD"); return Fail($"build_up stopped ({Done(b)}): {AgentWorld.TileName(hz.X, hz.Y)} at ({hz.X},{hz.Y}) is over the climb and hurts on touch; climb elsewhere, or clear it first"); }
				if (!s.AgentJump(Math.Max(3, s.AgentAbilities?.JumpTiles ?? 3))) { _fails++; if (_fails >= 20) return Fail($"build_up stopped ({Done(b)}): the body cannot jump here"); }
				else _stepJump = PillarStepOn && fy - _goalY >= 3 && StepHolds(cx, Math.Max(_goalY + 1, fy - 5), b.Bag[slot].createTile);   // a wall or block beside the column where the jump tops out: one block there, near the top of the jump (a climb of a row or two fills under the feet as before)
				b.JumpHeld = true;
				return null;
			}
			_airTicks++;
			// (agent) swimming in deep water there is no ground to jump from: a block goes into the water under the feet and the body stands on it, as a player builds up out of a flooded shaft
			// (Sydney's pillar in a water pocket waited 40 s off the ground and stopped with no reason; LEVY_PILLARWATER)
			if (PillarWaterOn && n.wet && !n.lavaWet && !n.honeyWet && _floorRow == 0 && TileNav.InBounds(cx, fy + 1) && !TileNav.IsSolid(cx, fy + 1) && !TileNav.IsPlatform(cx, fy + 1) && TileNav.IsDeepWater(cx, fy) && AgentWorld.InReach(n.position, cx, fy + 1, 0))
			{
				SwitchHits.Hit("PILLARWATER");
				var wi = b.Bag[slot]; _p = new TilePlacer(slot, wi, new Point(cx, fy + 1)); Progress = "placing a block under the feet in the water"; return null;
			}
			// (agent) the use button held through the jump, as a player pillars: a block goes into every row the feet have cleared, one per use time (10 ticks), and the body lands on the highest
			// (one block a jump made the pillar a row per jump; LEVY_PILLARMULTI)
			// (agent) in a shaft whose walls hold a block, a player puts one block at the top of the jump, in the row just under the feet, and lands on it: six rows a jump and a block for them, as a
			// platform ladder goes (a block a row made the pillar two rows a jump: under the feet only two rows are in reach, and the jump outruns the use time; LEVY_PILLARSTEP)
			if (_stepJump && _floorRow > 0)
			{
				int r = Math.Max((int)Math.Ceiling((n.Bottom.Y + 2f) / 16f), _goalY + 1);   // (not past the goal's floor)
				bool top = n.velocity.Y >= -0.6f || (r == _goalY + 1 && n.Bottom.Y <= r * 16 - 2);
				if (top && r < _floorRow - 1 && r >= _goalY + 1 && !TileNav.IsSolid(cx, r) && !Main.tile[cx, r].HasTile && AgentWorld.InReach(n.position, cx, r, b.Bag[slot].tileBoost) && PlaceRules.PlayerAttaches(cx, r, b.Bag[slot].createTile))
				{
					if (_held == null || _held.Slot != slot || !_held.Matches(b)) _held = new HeldPlacer(slot, b.Bag[slot]);
					if (_held.Hold(b, new Point(cx, r))) { _placed++; _fails = 0; _settle = 0; _aligns = 0; _stepJump = false; SwitchHits.Hit("PILLARSTEP"); }
					Progress = "placing a block under the feet at the top of the jump"; return null;
				}
				if (!top || n.velocity.Y < 1.5f) { _held?.Release(b); Progress = $"pillaring, {_startY - fy} of {_tiles} tiles"; return null; }
				_stepJump = false;   // the top passed with no block down (it would not hold there): the rows under the feet are filled as the body comes down
			}
			if (PillarMultiOn && _floorRow > 0)
			{
				int row = _floorRow - 1; while (row > _goalY + 1 && TileNav.IsSolid(cx, row)) row--;
				bool placing = row >= _goalY + 1 && !TileNav.IsSolid(cx, row) && n.Bottom.Y <= row * 16 - 2 && AgentWorld.InReach(n.position, cx, row, b.Bag[slot].tileBoost);
				if (placing)
				{
					if (_held == null || _held.Slot != slot || !_held.Matches(b)) _held = new HeldPlacer(slot, b.Bag[slot]);
					if (_held.Hold(b, new Point(cx, row))) { _placed++; _fails = 0; _settle = 0; _aligns = 0; if (row < _floorRow - 1) SwitchHits.Hit("PILLARMULTI"); }
				}
				else _held?.Release(b);
				if (_airTicks > 120) { _airTicks = 0; _fails++; if (_fails >= 20) return Fail($"build_up stopped ({Done(b)}): " + (_lastWhy.Length > 0 ? _lastWhy : n.wet ? "the body floats in water with no ground under it to jump from" : $"the body stays off the ground at ({cx},{fy}) (falling or sliding) and no jump starts")); }
				Progress = placing ? "placing blocks under the feet" : $"pillaring, {_startY - fy} of {_tiles} tiles";
				return null;
			}
			// in the air, once the feet are clear of the row the body just left, put a block there; the body lands on it
			int placeRow = _floorRow - 1;
			if (PillarClearOn && n.Bottom.Y > placeRow * 16 - 2 && n.Bottom.Y <= placeRow * 16 + 2 && !TileNav.IsSolid(cx, placeRow)) SwitchHits.Hit("PILLARCLEAR");
			if (n.Bottom.Y <= placeRow * 16 + (PillarClearOn ? -2 : 2) && !TileNav.IsSolid(cx, placeRow))   // (the feet clear of the tile: vanilla refuses a block the body still overlaps, and under a low roof the next try came after the body had dropped back, LEVY_PILLARCLEAR)
			{
				var it = b.Bag[slot]; _p = new TilePlacer(slot, it, new Point(cx, placeRow)); Progress = "placing a block"; return null;
			}
			if (_airTicks > 120) { _airTicks = 0; _fails++; if (_fails >= 20) return Fail($"build_up stopped ({Done(b)}): " + (_lastWhy.Length > 0 ? _lastWhy : n.wet ? "the body floats in water with no ground under it to jump from" : $"the body stays off the ground at ({cx},{fy}) (falling or sliding) and no jump starts")); }   // (a stop always says why: Sydney's said nothing)
			Progress = $"pillaring, {_startY - fy} of {_tiles} tiles";
			return null;
		}
	}
}
