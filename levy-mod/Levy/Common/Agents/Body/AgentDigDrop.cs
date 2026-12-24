using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// (agent, dighold) The last floor under a body over a fall that hurts. Terraria lets a player mine the block under its own feet whatever is under it (Player.PickTile asks only WorldGen.CanKillTile), and the
	/// player then falls and takes the fall (Player.Update: (rows - 25 - extraFall) x 10). A careful player at a cavern lip does not do that: it hangs a rope in the open column beside the block it stands on
	/// (rope stays on a tile beside it), lowers the rope to the ground by clicking it (Player.PlaceThing_Tiles_CheckRopeUsability puts the piece at the bottom of the rope, any depth under a rope piece in reach),
	/// and climbs down it with down held (Player.Update, pulley: velocity +0.2 a tick to 3, then +0.1, no fall under way while on the rope). e2 at 46:09: dig_hold down mined the last block at a cavern's lip,
	/// its drop check ran after the block was gone, and the rope it had hung behind it held nothing: a 48-tile fall at full HP.
	/// </summary>
	internal static class DigDrop
	{
		/// <summary>Lab switch: LEVY_DIGHOLDDROP=0 lets dig_hold mine the last floor under the body over any drop, checking the drop only after (the old order).</summary>
		internal static readonly bool On = Environment.GetEnvironmentVariable("LEVY_DIGHOLDDROP") != "0";
		/// <summary>Lab switch: LEVY_ROPEDESCEND=0 makes dig_hold stop at such a block instead of lowering a rope beside it and climbing down.</summary>
		internal static readonly bool RopeOn = Environment.GetEnvironmentVariable("LEVY_ROPEDESCEND") != "0";
		/// <summary>Lab switch: LEVY_MINEDROP=0 lets the mining that movement does on its way (a dig's steps, vein mining) break the last floor under the body over a fall that hurts.</summary>
		internal static readonly bool MineOn = Environment.GetEnvironmentVariable("LEVY_MINEDROP") != "0";
		public static long Refused, Descents, MineRefused;

		/// <summary>
		/// The body's fall if tile (<paramref name="x"/>,<paramref name="y"/>) were gone: 0 while a column of its box keeps a floor under the feet; otherwise the open rows under the feet down to where the first column
		/// lands (int.MaxValue for none in 600 rows). <paramref name="hurts"/>: that landing costs life by a player's rules (past the safe fall, not into a settled pool, not down a wall the body slides on with
		/// wall-climb gear), or is lava.
		/// </summary>
		internal static int FallIfGone(SoldierNPC s, int x, int y, out bool hurts, out bool lava)
		{
			hurts = false; lava = false;
			NPC n = s.NPC; var ab = s.AgentAbilities;
			int lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1f) / 16f), fy = TileNav.FeetTile(n.Bottom).Y;
			bool Gone(int cx, int cy) => cx == x && cy == y;
			for (int c = lx; c <= rx; c++) if (!Gone(c, fy + 1) && TileNav.IsFloor(c, fy + 1)) return 0;
			int best = int.MaxValue, bestCol = lx; int kind = 0;   // 1 floor, 2 water, 3 lava
			for (int c = lx; c <= rx; c++)
				for (int d = 1; d <= 600 && d <= best && TileNav.InBounds(c, fy + d); d++)
				{
					int yy = fy + d;
					if (TileNav.HasLava(c, yy)) { if (d < best || (d == best && kind != 3)) { best = d; bestCol = c; kind = 3; } break; }
					if (TileNav.IsDeepWater(c, yy)) { if (d < best) { best = d; bestCol = c; kind = 2; } break; }
					if (!Gone(c, yy) && TileNav.IsFloor(c, yy)) { if (d < best) { best = d; bestCol = c; kind = 1; } break; }
				}
			if (best == int.MaxValue) { hurts = true; return int.MaxValue; }
			int rows = best - 1;
			if (kind == 3) { hurts = lava = true; return rows; }
			bool takes = SoldierNPC.AgentFallDamageEnabled && ab != null && !ab.NoFallDamage && !ab.HasWings;
			if (!takes) return rows;
			int safe = ab.AgentSafeFall > 0 ? ab.AgentSafeFall : int.MaxValue;
			if (rows <= safe) return rows;
			if (kind == 2) { hurts = !PathSearch.APool(bestCol, fy + best + 1); return rows; }   // (as the route search plans a long drop: a settled pool two rows deep breaks it)
			int cx = (int)(n.Center.X / 16f);   // (the column the body falls in is its centre's: a wall beside the box's edge column, 14 px off the box, is not one it presses against; e2's 47-row drop had a 4-row step at the foot beside the edge column)
			if (ab.CanWallClimb && SoldierNPC.AgentWallCatchOn && PathSearch.SpikeSlideOn && PathSearch.SlideSafe(cx, fy, fy + rows, safe)) return rows;   // (a wall to slide down on with spikes: WALLCATCH)
			hurts = true; return rows;
		}

		/// <summary>The plain words for a refusal at such a block.</summary>
		internal static string Why(SoldierNPC s, int x, int y, int rows, bool lava)
		{
			string tile = AgentWorld.TileName(x, y);
			if (lava) return $"{tile} at ({x},{y}) is the last floor under you, and under it is a drop of {rows} tiles into lava";
			if (rows == int.MaxValue) return $"{tile} at ({x},{y}) is the last floor under you, and under it is an open drop with no floor in 600 tiles";
			int extra = s.AgentAbilities?.ExtraFall ?? 0; int dmg = Math.Max(10, (rows + 1 - (25 + Math.Max(0, extra))) * 10);
			return $"{tile} at ({x},{y}) is the last floor under you, and under it is a drop of {rows} tiles (a fall that far costs about {dmg} life; you have {s.NPC.life})";
		}
	}

	/// <summary>
	/// (agent, dighold) A careful player's way down past a cavern's lip, with rope from the bag (see <see cref="DigDrop"/>): from the ledge, a rope hung in the open column of the body's box beside the block it stands
	/// on, lowered to the ground piece by piece (the button held with the cursor on the rope; vanilla's own rule puts each piece under the rope's bottom), a piece or two over it up to the body's grip, then the
	/// climb down it, held on the rope's centre with no fall under way, at a player's speed with down held. The body stands on the ledge until the rope reaches the ground, so nothing hangs on a rope that is not there.
	/// </summary>
	internal sealed class RopeDescent
	{
		private enum S { Lower, Up, Climb, Land }
		private S _s = S.Lower;
		private readonly int _c, _fy, _land; private readonly int _start;
		private int _slot = -1, _prevAnim, _stall, _lastBottom, _upRow, _landTicks; private bool _drained; private float _vy; public int Placed;
		public string Progress = "lowering rope";
		public int Column => _c; public int LandRow => _land;
		public bool Climbing => _s == S.Climb;

		private RopeDescent(int c, int fy, int land) { _c = c; _fy = fy; _land = land; _lastBottom = fy; _upRow = fy; _start = fy; }

		private static bool Rope(int x, int y) => Ropes.IsRope(x, y);
		/// <summary>The row the body stops at going down column <paramref name="c"/> from under the feet: the first floor, liquid, or a row both sides of the column close (the 20 px body hangs on a rope's centre and needs one side open).</summary>
		private static int LandFor(int c, int fy, out bool lava)
		{
			lava = false;
			for (int r = fy + 1; r <= fy + 600 && TileNav.InBounds(c, r); r++)
			{
				if (TileNav.HasLava(c, r)) { lava = true; return r; }
				Tile t = Main.tile[c, r];
				if (t.LiquidAmount > 0) return r;
				if (TileNav.IsFloor(c, r) || (TileNav.IsSolid(c - 1, r) && TileNav.IsSolid(c + 1, r))) return r;
			}
			return int.MaxValue;
		}

		/// <summary>The rope column for this body at this block, and the rope it needs, or null with the reason.</summary>
		internal static RopeDescent Plan(AgentBody b, Point block, out string why)
		{
			why = null; var n = b.Npc.NPC;
			int lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1f) / 16f), fy = TileNav.FeetTile(n.Bottom).Y, cx = (int)(n.Center.X / 16f);
			int have = Ropes.Count(b);
			if (Ropes.Slot(b) < 0) { why = "no rope in the bag to climb down on"; return null; }
			string last = null;
			foreach (int c in new[] { cx, cx == lx ? rx : lx })
			{
				if (c < lx || c > rx || c == block.X) continue;
				Tile t = Main.tile[c, fy + 1];
				if (t.HasTile && !Rope(c, fy + 1) && !((Main.tileCut[t.TileType] && t.TileType != 484) || TileID.Sets.BreakableWhenPlacing[t.TileType])) { last = $"{AgentWorld.TileName(c, fy + 1)} at ({c},{fy + 1}) is in the way of the rope"; continue; }   // (a plant, vine or web there is cut by the placement, as a player's rope does: Player.PlaceThing_Tiles places over Main.tileCut and BreakableWhenPlacing tiles)
				int land = LandFor(c, fy, out bool lava);
				if (lava) { last = $"lava at ({c},{land}) under the column beside it"; continue; }
				if (land == int.MaxValue) { last = $"no ground in 600 tiles under ({c},{fy + 1})"; continue; }
				if (land <= fy + 2) { last = $"the open column beside it ({c}) is too narrow for the body at row {land}"; continue; }   // (a 1-wide gap between the block and a wall: the 20 px body does not pass it, so there is no climb down there)
				int need = Math.Max(0, land - (fy + 1)) + 3;
				if (have < need) { last = $"the rope down the open column beside it ({c}) needs about {need} pieces and the bag holds {have}"; continue; }
				return new RopeDescent(c, fy, land);
			}
			why = last ?? "no open column beside it to hang rope in";
			return null;
		}

		private int Bottom() { int y = _fy + 1; if (!Rope(_c, y)) return _fy; while (Rope(_c, y + 1)) y++; return y; }

		/// <summary>One use tick with the rope's button held and the cursor on <paramref name="t"/> (vanilla's ItemCheck; the hands drained first).</summary>
		private bool Use(AgentBody b, Point t)
		{
			if (!_drained) { if (!TilePlacer.Drain(b)) return false; _drained = true; }
			if (_slot < 0 || !Ropes.IsRopeItem(b.Bag[_slot])) _slot = Ropes.Slot(b);
			if (_slot < 0) return false;
			int anim = 0;
			var o = AgentFrame.Run(b, null, t, _slot, d => { d.controlUseItem = true; d.controlUseTile = false; if (d.itemAnimation == 0) d.releaseUseItem = true; d.ItemCheck(); anim = d.itemAnimation; });
			_prevAnim = anim;
			return o.Ok;
		}

		private bool Hold(SoldierNPC s)
		{
			var n = s.NPC; n.noGravity = true; s.AgentFallReset();   // on the rope no fall is under way (Player.Update: fallStart follows a player on a rope)
			float cx = _c * 16 + 8; int r0 = (int)(n.position.Y / 16f), r1 = (int)((n.Bottom.Y - 1f) / 16f); bool wl = false, wr = false;
			for (int y = r0; y <= r1 + 1; y++) { if (TileNav.IsSolid(_c - 1, y)) wl = true; if (TileNav.IsSolid(_c + 1, y)) wr = true; }
			if (n.width / 2f > 8f) { if (wl && !wr) cx = _c * 16 + n.width / 2f + 0.5f; else if (wr && !wl) cx = (_c + 1) * 16 - n.width / 2f - 0.5f; }
			n.position.X = cx - n.width / 2f;
			if (_s != S.Climb) { n.velocity = Vector2.Zero; return true; }
			// down held on a rope (Player.Update, pulley): +0.2 a tick up to 3, then +0.1, up to the fall speed cap; the feet stop on the ground row, the grip on the rope's bottom piece
			_vy = _vy < 3f ? _vy + 0.2f : _vy + 0.1f; if (_vy > 10f) _vy = 10f;
			float maxBottom = _land * 16f;
			float gripMax = (Bottom() + 1) * 16f - 1f + 8f + n.height;   // the grip row ((position.Y - 8) / 16) stays on rope
			float to = Math.Min(maxBottom, gripMax);
			float vy = Math.Min(_vy, Math.Max(0f, to - n.Bottom.Y));
			if (vy > 0f && Collision.SolidCollision(new Vector2(n.position.X, n.position.Y + vy), n.width, n.height)) vy = 0f;
			n.velocity = new Vector2(0f, vy);
			return true;
		}

		/// <summary>The descent's tick: null while it runs, else its end (ok: the body stands at the bottom).</summary>
		internal AgentActionResult Tick(AgentBody b, Func<string, bool, AgentActionResult> end)
		{
			var n = b.Npc.NPC; b.Goal = null; b.Still = true;
			switch (_s)
			{
				case S.Lower:
				{
					int bottom = Bottom();
					if (bottom >= _land - 1) { _s = S.Up; _upRow = _fy; return null; }
					if (Ropes.Slot(b) < 0) return end($"ran out of rope after lowering {Placed} pieces down to ({_c},{bottom}); you are still on the ledge", false);
					// the first piece goes into the open cell beside the block the body stands on (it stays by the block beside it); after it, the cursor on the rope: vanilla puts the piece under its bottom
					// a click on the rope extends it only into an empty cell (Player.PlaceThing_Tiles_CheckRopeUsability); a vine or plant under its bottom is placed over directly, the cursor on it, as a player would once the click does nothing
					Point aim = new Point(_c, _fy + 1);
					if (_stall >= 20 && bottom > _fy && Main.tile[_c, bottom + 1].HasTile && _slot >= 0 && AgentWorld.InReach(n.position, _c, bottom + 1, b.Bag[_slot]?.tileBoost ?? 0)) aim = new Point(_c, bottom + 1);
					Use(b, aim);
					int nb = Bottom();
					if (nb > bottom) { Placed += nb - bottom; Ropes.Placed += nb - bottom; _stall = 0; }
					else if (++_stall > 90)
					{
						int left = (_land - 1) - nb;
						var ab = b.Npc.AgentAbilities; int safe = ab != null && ab.AgentSafeFall > 0 ? ab.AgentSafeFall : int.MaxValue;
						if (nb > _fy && left <= safe - 3) { _s = S.Up; _upRow = _fy; return null; }   // the rest is a drop the body takes unhurt from the rope's end
						return end($"the rope would not hang lower than ({_c},{nb}) ({Placed} pieces lowered; {left} rows short of the ground at ({_c},{_land})); you are still on the ledge", false);
					}
					Progress = $"lowering rope down ({_c},{_fy + 1}): {Placed} pieces, bottom at row {Bottom()} of {_land - 1}";
					return null;
				}
				case S.Up:
				{
					// a piece or two over the rope's top, up to the body's grip ((position.Y - 8) / 16, the row Player.FindPulley reads), so the body holds the rope where it stands
					int grip = (int)((n.position.Y - 8f) / 16f);
					int next = _upRow;
					while (next >= grip && Rope(_c, next)) next--;
					if (next < grip || Main.tile[_c, next].HasTile || _stall > 60)
					{
						_s = S.Climb; _stall = 0; b.Kinematic = Hold; n.noGravity = true; DigDrop.Descents++; SwitchHits.Hit("ROPEDESCEND");
						Progress = $"climbing down the rope in column {_c}"; return null;
					}
					_upRow = next;
					int before = Rope(_c, next) ? 1 : 0; Use(b, new Point(_c, next));
					if (Rope(_c, next) && before == 0) { Placed++; Ropes.Placed++; _stall = 0; } else _stall++;
					Progress = $"hanging rope up to the grip at ({_c},{grip})";
					return null;
				}
				case S.Climb:
				{
					b.Kinematic = Hold;
					bool atGround = n.Bottom.Y >= _land * 16f - 0.5f;
					bool stopped = Math.Abs(n.velocity.Y) < 0.01f && _vy > 1f;
					if (atGround || (stopped && ++_stall > 20))
					{
						b.Kinematic = null; n.noGravity = false; n.velocity = Vector2.Zero; b.Npc.AgentFallReset(); _s = S.Land; _landTicks = 0;
						return null;
					}
					Progress = $"climbing down the rope in column {_c}: row {TileNav.FeetTile(n.Bottom).Y} of {_land - 1}";
					return null;
				}
				default:
				{
					if (++_landTicks < 6 && !(b.Npc.AgentGrounded && _landTicks > 2)) return null;
					var f = TileNav.FeetTile(n.Bottom);
					return end($"the next block down was the last floor over a drop; hung {Placed} rope down the open column beside it ({_c}) and climbed down {Math.Max(0, f.Y - _start)} tiles to ({f.X},{f.Y})", true);
				}
			}
		}

		/// <summary>The action ended while the body was on the rope: it lets go here (its fall counts from here).</summary>
		internal void Release(AgentBody b)
		{
			var s = b.Npc; if (s == null) return; b.Kinematic = null;
			if (s.AgentRopeIdleStart(_c)) return;   // (LEVY_ROPEIDLE) it stays on the rope
			s.NPC.noGravity = false; s.AgentFallReset();
		}
	}
}
