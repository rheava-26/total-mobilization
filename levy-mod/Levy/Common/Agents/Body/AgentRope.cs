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
		[AgentDoc("Climb by hanging rope from the bag (Rope, Vine Rope, Silk Rope, Web Rope): rope is placed above you one tile at a time within reach, each piece through the real item use, and you climb it with the rope's own climbing, a few tiles at a time, up to the row tiles higher. At the top you step off onto the nearest ground. Vanilla's own placement rule decides where a piece will stay; when it will not, this says so, and body_build_up then uses platforms.")]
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
			for (int y = r0; y <= r1; y++) { if (TileNav.IsSolid(_x - 1, y)) wl = true; if (TileNav.IsSolid(_x + 1, y)) wr = true; }
			if (n.width / 2f > 8f) { if (wl && !wr) cx = _x * 16 + n.width / 2f + 0.5f; else if (wr && !wl) cx = (_x + 1) * 16 - n.width / 2f - 0.5f; }
			n.velocity = new Vector2(0f, _vy); n.position.X = cx - n.width / 2f;
			return true;
		}

		/// <summary>Ground within three rows under a tile at the rope's top: the body steps off onto it and drops the last tile or two.</summary>
		private static bool FloorNear(int x, int fy) { for (int k = 1; k <= 3; k++) if (TileNav.IsFloor(x, fy + k)) return true; return false; }
		private string Done(AgentBody b) => $"climbed {Math.Max(0, _startY - b.FeetTile.Y)} tiles by rope ({_placed} pieces hung)";

		public override AgentActionResult Tick(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			int fy = (int)((n.Bottom.Y - 1f) / 16f), headTile = (int)(n.position.Y / 16f);
			if (_exit)
			{
				// at the top: slide sideways until there is floor under the body, then let go
				int footX = (int)(n.Center.X / 16f);
				if ((FloorNear(footX, fy) && footX != _x && !TileNav.IsSolid(footX, fy) && !TileNav.IsSolid(footX, fy - 1)) || Age > MaxTicks - 30) { b.Kinematic = null; n.noGravity = false; n.velocity = Vector2.Zero; Ropes.Climbed += _startY - fy; return Ok(Done(b) + $", stepped off at ({footX},{fy})"); }
				if (Math.Abs(n.Center.X / 16f - _x) > 6) { b.Kinematic = null; n.noGravity = false; return Fail("could not step off the rope at the top: " + Done(b)); }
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
				int dirX = 0;
				for (int k = 1; k <= 4 && dirX == 0; k++) foreach (int sd in new[] { -1, 1 })
					if (FloorNear(_x + sd * k, fy) && !TileNav.IsSolid(_x + sd * k, fy) && !TileNav.IsSolid(_x + sd * k, fy - 1)) { dirX = sd; break; }
				if (dirX == 0 || TileNav.IsFloor(_x, fy + 1)) { b.Kinematic = null; n.noGravity = false; Ropes.Climbed += _startY - fy; return Ok(Done(b)); }
				_exit = true; _exitDir = dirX; return null;
			}
			if (!_hang)
			{
				// begin: put the first piece at the feet tile if there is none
				if (!Ropes.IsRope(_x, fy))
				{
					int sl = Ropes.Slot(b, _type); if (sl < 0) return Fail("ran out of rope");
					_p = new TilePlacer(sl, b.Bag[sl], new Point(_x, fy)); return null;
				}
				_hang = true; b.Kinematic = Hold;
			}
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
				_p = new TilePlacer(rs, b.Bag[rs], new Point(_x, next)); return null;
			}
			if (needMore && rs < 0 && fy <= top) { b.Kinematic = null; n.noGravity = false; return Fail($"ran out of rope after {_placed} pieces: " + Done(b)); }
			if (fy <= top && needMore) { b.Kinematic = null; n.noGravity = false; return Fail($"the rope's top at ({_x},{top}) is out of reach of the next piece: " + Done(b)); }
			_vy = -Speed; // climb the rope that hangs there
			Progress = $"rope climb at y={fy}, rope top {top}, goal {_goalY}";
			return null;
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
			var rope = new RopeUpAction(_tiles, _ropeType);
			var r = rope.Start(b);
			if (r == null) { _cur = rope; return null; }
			if (!r.Ok) { _ropeNote = r.Reason; return StartPlatforms(b, _tiles); }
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
			if (_onPlatforms) return r.Ok && _ropeNote.Length > 0 ? Ok(r.Reason + " (the rope could not hang for the rest: " + _ropeNote + ")") : r;
			if (r.Ok) return r;
			// rope could not go on: platforms take the rest of the climb, from where the body is now
			_ropeNote = r.Reason; _cur.Cleanup(b);
			int left = Math.Max(1, _tiles - (_startY - b.FeetTile.Y));
			var p = StartPlatforms(b, left);
			return p;
		}
		public override void Cleanup(AgentBody b) { _cur?.Cleanup(b); }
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
