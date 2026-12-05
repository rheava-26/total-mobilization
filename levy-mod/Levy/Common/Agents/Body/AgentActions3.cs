using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	// =============================================================================================== DigTo
	/// <summary>
	/// Digs toward a tile: a passage as wide and tall as the body (two columns, three rows), a staircase when the goal is higher, a shaft when it is lower, one step at a time (mine what blocks the step,
	/// then walk onto it). Stops at lava with a reason. Every swing is a real <see cref="MineAction"/>.
	/// </summary>
	internal sealed class DigToAction : AgentAction
	{
		private readonly Point _goal; private MineAction _mine; private Walker _walk; private readonly Queue<Point> _todo = new(); private int _steps, _mined;
		public DigToAction(Point goal) { _goal = goal; }
		public override string Name => "dig_to";
		public override int MaxTicks => 60 * 600;

		public override AgentActionResult Start(AgentBody b)
		{
			if (!TileNav.InBounds(_goal.X, _goal.Y)) return Fail("the goal is outside the world");
			if (AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick) < 0) return Fail("digging needs a pickaxe or drill in the bag");
			return Plan(b);
		}

		private static bool Blocks(int x, int y) { if (!TileNav.InBounds(x, y)) return false; Tile t = Main.tile[x, y]; return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]; }

		/// <summary>A tile that is placed furniture or a station (a furnace, an anvil, a closed door, a chest, a bed, a table...): objects with a frame, not ground. A dig never breaks them; Mine does when told to.</summary>
		internal static bool IsFurniture(int x, int y)
		{
			if (!TileNav.InBounds(x, y)) return false;
			Tile t = Main.tile[x, y]; if (!t.HasTile) return false;
			ushort ty = t.TileType;
			return Main.tileFrameImportant[ty] && !Main.tileSolidTop[ty] && !Main.tileCut[ty] && !Main.tileRope[ty] && !Main.tileAxe[ty] && ty != TileID.Pots && ty != TileID.Torches;
		}

		/// <summary>A tile a dig must not break: furniture itself, the block furniture stands on, or the block it hangs from (breaking either drops it).</summary>
		internal static bool Protects(int x, int y, out int fx, out int fy)
		{
			foreach (var (dx, dy) in new[] { (0, 0), (0, -1), (0, 1) })
				if (IsFurniture(x + dx, y + dy)) { fx = x + dx; fy = y + dy; return true; }
			fx = fy = 0; return false;
		}

		private AgentActionResult Plan(AgentBody b)
		{
			var n = b.Npc.NPC;
			Point f = TileNav.FeetTile(n.Bottom);
			int lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1) / 16f);
			if (Math.Abs(_goal.X - f.X) <= 1 && Math.Abs(_goal.Y - f.Y) <= 1) return Ok($"dug through to ({_goal.X},{_goal.Y}): {_steps} steps, {_mined} blocks mined");
			if (++_steps > 400) return Fail($"gave up after {_steps} steps; still {Math.Abs(_goal.X - f.X)} across and {Math.Abs(_goal.Y - f.Y)} up/down from the goal");
			_todo.Clear();
			Point next;
			if (_goal.Y > f.Y + 1 && Math.Abs(_goal.X - f.X) <= 1)
			{
				// straight down: a shaft the body's width
				for (int x = lx; x <= rx; x++) if (Blocks(x, f.Y + 1)) _todo.Enqueue(new Point(x, f.Y + 1));
				next = new Point(f.X, f.Y + 1);
			}
			else
			{
				int dir = _goal.X > f.X ? 1 : _goal.X < f.X ? -1 : 1;
				int cx = dir > 0 ? rx + 1 : lx - 1;
				bool up = _goal.Y < f.Y - 1 || (_goal.Y < f.Y && Math.Abs(_goal.X - f.X) <= 2);
				bool down = _goal.Y > f.Y + 1;
				if (up)
				{
					for (int x = lx; x <= rx; x++) if (Blocks(x, f.Y - 3)) _todo.Enqueue(new Point(x, f.Y - 3)); // head room for the hop
					for (int y = f.Y - 3; y <= f.Y - 1; y++) if (Blocks(cx, y)) _todo.Enqueue(new Point(cx, y));
					next = new Point(cx, Blocks(cx, f.Y) || TileNav.IsFloor(cx, f.Y) ? f.Y - 1 : f.Y);
				}
				else if (down)
				{
					for (int y = f.Y - 2; y <= f.Y + 1; y++) if (Blocks(cx, y)) _todo.Enqueue(new Point(cx, y));
					next = new Point(cx, f.Y + 1);
				}
				else
				{
					for (int y = f.Y - 2; y <= f.Y; y++) if (Blocks(cx, y)) _todo.Enqueue(new Point(cx, y));
					next = new Point(cx, f.Y);
				}
			}
			foreach (var p in _todo) if (Protects(p.X, p.Y, out int pfx, out int pfy)) return Fail($"the dig is blocked by {AgentWorld.TileName(pfx, pfy)} at ({pfx},{pfy}) (it stands on or against the ground to dig); a dig does not break furniture or stations. Dig around it (dig_to a tile beside it), or break it yourself with body_mine if you mean to ({_steps} steps, {_mined} blocks mined so far)");
			foreach (var p in _todo) if (TileNav.HasLava(p.X, p.Y) || TileNav.HasLava(p.X, p.Y - 1)) return Fail($"lava at ({p.X},{p.Y}) next to the dig; stopped (block it with a block, or drink Obsidian Skin)");
			if (!TileNav.InBounds(next.X, next.Y)) return Fail("the dig reached the world's edge");
			_walk = null; _mine = null;
			// the step's stand: the next tile if it will be standable, else the nearest standable at it
			_next = next;
			return null;
		}
		private Point _next;

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_mine != null)
			{
				_mine.Age++;
				var r = _mine.Tick(b);
				if (r == null) { Progress = "digging: " + _mine.Progress; return null; }
				_mine = null;
				if (!r.Ok) return Fail("dig stopped: " + r.Reason);
				_mined++;
			}
			while (_todo.Count > 0)
			{
				Point p = _todo.Dequeue();
				if (!Blocks(p.X, p.Y)) continue;
				_mine = new MineAction(p, false);
				var r = _mine.Start(b);
				if (r == null) return null;
				_mine = null;
				if (!r.Ok) return Fail("dig stopped: " + r.Reason);
				_mined++;
			}
			// walk onto the step (a short hop: the movement code steps up one tile and drops down a shaft by itself)
			if (_walk == null)
			{
				Point st = _next;
				if (!TileNav.IsStandable(st.X, st.Y)) { if (!TileNav.NearestStandable(st.X, st.Y, 2, out st)) st = _next; }
				_walk = new Walker(st, 0, 1);
			}
			var w = _walk.Step(b);
			Progress = $"dig step {_steps}, {_mined} blocks mined";
			if (w == null && _walk.Ticks < 150) return null;
			_walk = null; b.Goal = null;
			return Plan(b);
		}
	}

	// =============================================================================================== BridgeTo
	/// <summary>Lays platforms (or the given placeable) along the floor row toward a tile, across a gap, walking onto each as it goes. Every placement is a real <see cref="PlaceAction"/>.</summary>
	internal sealed class BridgeAction : AgentAction
	{
		private readonly Point _goal; private int _type; private int _row = -1, _dir, _laid; private PlaceAction _place; private Walker _walk;
		public BridgeAction(Point goal, int type) { _goal = goal; _type = type; }
		public override string Name => "bridge_to";
		public override int MaxTicks => 60 * 300;

		public override AgentActionResult Start(AgentBody b)
		{
			if (_type <= 0)
			{
				for (int i = 0; i < AgentInventory.CursorSlot; i++) { Item it = b.Bag[i]; if (!it.IsAir && it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]) { _type = it.type; break; } }
				if (_type <= 0) return Fail("a bridge needs platforms (or name a block item) in the bag");
			}
			else if (b.Inv.Find(_type) < 0) return Fail("no " + AgentWorld.ItemName(_type) + " in the bag");
			Point f = b.FeetTile;
			if (b.Npc.NPC.velocity.Y != 0f) return Fail("the body is in the air; a bridge starts from where it stands");
			_row = f.Y + 1; _dir = _goal.X >= f.X ? 1 : -1;
			if (_goal.X == f.X) return Fail("the goal is straight above or below; a bridge runs sideways (use DigTo, ClimbRope or platforms by Place)");
			return null;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_place != null)
			{
				_place.Age++;
				var r = _place.Tick(b);
				if (r == null) { Progress = "placing: " + _place.Progress; return null; }
				_place = null;
				if (!r.Ok) return Fail($"bridge stopped after {_laid} pieces: {r.Reason}");
				_laid++;
			}
			if (_walk != null)
			{
				var r = _walk.Step(b);
				if (r == null && _walk.Ticks < 240) return null;
				_walk = null; b.Goal = null;
				if (r != null && !r.Ok) return Fail($"bridge stopped after {_laid} pieces: can't walk on: {r.Reason}");
			}
			var n = b.Npc.NPC;
			Point f = TileNav.FeetTile(n.Bottom);
			if ((_dir > 0 && f.X >= _goal.X) || (_dir < 0 && f.X <= _goal.X)) return Ok($"bridged to ({_goal.X},{f.Y}) with {_laid} pieces of {AgentWorld.ItemName(_type)}");
			// the first column ahead on the row with no floor
			int gapX = int.MinValue;
			for (int x = f.X + _dir; _dir > 0 ? x <= _goal.X : x >= _goal.X; x += _dir)
			{
				if (TileNav.IsSolid(x, _row - 1) || TileNav.IsSolid(x, _row - 2)) return Fail($"a block at ({x},{_row - 1}) stands in the bridge's way; mine it (DigTo) or bridge on another row");
				if (!TileNav.IsFloor(x, _row)) { gapX = x; break; }
			}
			if (gapX == int.MinValue)
			{
				Point end = new Point(_goal.X, _row - 1);
				if (!TileNav.IsStandable(end.X, end.Y)) return Ok($"bridged {_laid} pieces; the far end at ({end.X},{end.Y}) is not standable");
				_walk = new Walker(end, 0, 0); return null;
			}
			// in reach from here? else walk to the last floor before the gap
			if (AgentWorld.InReach(n.position, gapX, _row) && Math.Abs(gapX - f.X) <= 4)
			{
				if (b.Inv.Find(_type) < 0) return Fail($"ran out of {AgentWorld.ItemName(_type)} after {_laid} pieces; {Math.Abs(_goal.X - gapX) + 1} more needed");
				_place = new PlaceAction(new Point(gapX, _row), _type);
				var r = _place.Start(b);
				if (r == null) return null;
				_place = null;
				if (!r.Ok) return Fail($"bridge stopped after {_laid} pieces: {r.Reason}");
				_laid++;
				return null;
			}
			_walk = new Walker(new Point(gapX - _dir, _row - 1), 0, 0);
			Progress = $"{_laid} pieces laid";
			return null;
		}
	}

	// =============================================================================================== BuildUp
	/// <summary>
	/// Climbs by building, as a player does with platforms: it puts one platform just over its head (a platform cannot be placed on the body), jumps up through it and lands on top, and repeats, three tiles a piece.
	/// The pieces go in the body's own column against whatever wall stands beside it (a platform needs a block or wall next to it), so it climbs out of a one-wide shaft or up a cliff face. Every piece is a real
	/// <see cref="PlaceAction"/> from the bag; every jump is the body's own walk.
	/// </summary>
	internal sealed class BuildUpAction : AgentAction
	{
		private readonly int _tiles; private int _type, _startY, _goalY, _laid; private PlaceAction _place; private Walker _walk; private Point _stand;
		public BuildUpAction(int tiles, int type) { _tiles = tiles; _type = type; }
		public override string Name => "build_up";
		public override int MaxTicks => 60 * 180;

		private static bool IsPlatformItem(Item it) => it.createTile >= 0 && TileID.Sets.Platforms[it.createTile];

		public override AgentActionResult Start(AgentBody b)
		{
			if (_tiles < 1 || _tiles > 80) return Fail("build_up climbs 1 to 80 tiles");
			if (b.Npc.NPC.velocity.Y != 0f) return Fail("the body is in the air; build_up starts from where it stands");
			if (_type <= 0)
			{
				for (int i = 0; i < AgentInventory.CursorSlot && _type <= 0; i++) { Item it = b.Bag[i]; if (!it.IsAir && IsPlatformItem(it)) _type = it.type; }
				if (_type <= 0) return Fail("climbing by building needs platforms in the bag (a Wood Platform is made by hand: 1 wood makes 2; recipes item='Wood Platform')");
			}
			else
			{
				int slot = b.Inv.Find(_type); if (slot < 0) return Fail("no " + AgentWorld.ItemName(_type) + " in the bag");
				if (!IsPlatformItem(b.Bag[slot])) return Fail(AgentWorld.ItemName(_type) + " is not a platform");
			}
			Point f = b.FeetTile; _startY = f.Y; _goalY = f.Y - _tiles;
			if (!TileNav.InBounds(f.X, _goalY - 6)) return Fail("the climb would leave the world");
			return null;
		}

		private static bool Open(int x, int y) => TileNav.InBounds(x, y) && !TileNav.IsSolid(x, y);
		private string Hint(string why) => why.Contains("attach") ? ". A platform needs a wall or block beside it: build_up climbs a shaft or a cliff face, not open air" : "";

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_place != null)
			{
				_place.Age++;
				var r = _place.Tick(b);
				if (r == null) { Progress = "placing: " + _place.Progress; return null; }
				_place = null;
				if (!r.Ok) return Fail($"build_up stopped after {_laid} pieces ({_startY - b.FeetTile.Y} tiles up): {r.Reason}" + Hint(r.Reason));
				_laid++;
				_walk = new Walker(_stand, 1, 1);
			}
			if (_walk != null)
			{
				var r = _walk.Step(b);
				if (r == null && _walk.Ticks < 240) { Progress = $"jumping up ({_laid} pieces laid)"; return null; }
				_walk = null; b.Goal = null;
				if (r != null && !r.Ok) return Fail($"build_up stopped after {_laid} pieces ({_startY - b.FeetTile.Y} tiles up): can't get onto the new platform: {r.Reason}");
			}
			var n = b.Npc.NPC;
			if (n.velocity.Y != 0f) return null; // let the jump finish
			Point f = TileNav.FeetTile(n.Bottom);
			if (f.Y <= _goalY + 1) return Ok($"climbed {_startY - f.Y} tiles by building ({_laid} platforms of {AgentWorld.ItemName(_type)})");
			if (b.Inv.Find(_type) < 0) return Fail($"ran out of {AgentWorld.ItemName(_type)} after {_laid} pieces ({_startY - f.Y} of {_tiles} tiles up)");
			for (int k = 1; k <= 6; k++) if (!Open(f.X, f.Y - k)) return Fail($"{AgentWorld.TileName(f.X, f.Y - k)} at ({f.X},{f.Y - k}) is overhead: build_up needs 6 open tiles above the body; mine it (body_mine) or climb elsewhere ({_startY - f.Y} tiles up so far)");
			_stand = new Point(f.X, f.Y - 4);
			_place = new PlaceAction(new Point(f.X, f.Y - 3), _type);
			var pr = _place.Start(b);
			if (pr == null) return null;
			_place = null;
			if (!pr.Ok) return Fail($"build_up stopped after {_laid} pieces ({_startY - f.Y} tiles up): {pr.Reason}" + Hint(pr.Reason));
			_laid++; _walk = new Walker(_stand, 1, 1);
			return null;
		}
	}

	// =============================================================================================== ClimbRope
	/// <summary>Climbs a rope or chain at the body (up for negative tiles, down for positive), as a player holding up or down on it: the body is held on the rope's centre and moved at the player's climb speed.</summary>
	internal sealed class ClimbRopeAction : AgentAction
	{
		private readonly int _tiles; private int _x, _targetY; private bool _on;
		public ClimbRopeAction(int tiles) { _tiles = tiles; }
		public override string Name => "climb_rope";
		public override int MaxTicks => 60 * 60;
		public const float Speed = 3f;

		private static bool Rope(int x, int y) => TileNav.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tileRope[Main.tile[x, y].TileType];

		public override AgentActionResult Start(AgentBody b)
		{
			if (_tiles == 0) return Fail("climb by a non-zero number of tiles (negative is up)");
			var n = b.Npc.NPC;
			int cx = (int)(n.Center.X / 16f), cy = (int)(n.Center.Y / 16f);
			_x = -1;
			foreach (int dx in new[] { 0, -1, 1 }) for (int dy = -1; dy <= 2 && _x < 0; dy++) if (Rope(cx + dx, cy + dy)) _x = cx + dx;
			if (_x < 0) return Fail("no rope or chain at the body; stand at one (GoTo the rope's bottom)");
			_targetY = (int)(n.Bottom.Y / 16f) + _tiles;
			b.Kinematic = Step;
			return null;
		}

		private bool Step(SoldierNPC s)
		{
			if (!_on) { _on = true; s.NPC.noGravity = true; }
			var n = s.NPC;
			int dir = Math.Sign(_tiles);
			n.velocity = new Vector2(0f, dir * Speed);
			n.position.X = _x * 16 + 8 - n.width / 2f;
			return true;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			var n = b.Npc.NPC;
			int feet = (int)((n.Bottom.Y - 1) / 16f);
			int dir = Math.Sign(_tiles);
			Progress = $"on the rope at y={feet}, going to {_targetY}";
			if ((dir < 0 && feet <= _targetY) || (dir > 0 && feet >= _targetY)) return Ok($"climbed to ({_x},{feet})");
			int lead = dir < 0 ? (int)(n.position.Y / 16f) - 0 : (int)(n.Bottom.Y / 16f);
			if (!Rope(_x, lead) && !Rope(_x, lead + (dir < 0 ? 1 : -1))) return Ok($"reached the {(dir < 0 ? "top" : "bottom")} of the rope at ({_x},{feet})");
			if (TileNav.IsSolid(_x, dir < 0 ? (int)((n.position.Y - 2) / 16f) : (int)((n.Bottom.Y + 2) / 16f))) return Ok($"a block stops the climb at ({_x},{feet})");
			return null;
		}

		public override void Cleanup(AgentBody b) { var n = b.Npc; if (n != null) { n.NPC.noGravity = false; n.NPC.velocity.Y = 0f; } }
	}
}

namespace Levy.Common.Agents.Body
{
	// =============================================================================================== Interact with a tile (right-click)
	/// <summary>
	/// A player's right-click on a tile, through vanilla's own Player.TileInteractionsCheck on the dummy: doors open and shut, levers and switches fire their wires, buff stations (Crystal Ball, Ammo Box,
	/// Sharpening Station, Bewitching Table, War Table, Slice of Cake) give their buff (carried to the body), a mod tile's RightClick runs. Walks within reach first.
	/// </summary>
	internal sealed class InteractAction : AgentAction
	{
		private readonly Point _t; private Walker _w;
		public static long Interactions;
		public InteractAction(Point t) { _t = t; }
		public override string Name => "interact";
		public override int MaxTicks => 60 * 60;
		public override AgentActionResult Start(AgentBody b)
		{
			if (!WorldGen.InWorld(_t.X, _t.Y, 2)) return Fail("the tile is outside the world");
			if (!Main.tile[_t.X, _t.Y].HasTile) return Fail($"nothing to interact with at ({_t.X},{_t.Y})");
			if (AgentWorld.InReach(b.Npc.NPC.position, _t.X, _t.Y)) return Use(b);
			if (!AgentWorld.StandFor(b.Npc.NPC.Bottom, _t.X, _t.Y, 0, false, out Point st)) return Fail($"no place to stand within reach of ({_t.X},{_t.Y})");
			_w = new Walker(st, 0, 0);
			return null;
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			var r = _w.Step(b);
			if (r == null) { Progress = "walking within reach"; return null; }
			if (!r.Ok) return Fail("can't get within reach: " + r.Reason);
			return Use(b);
		}
		private AgentActionResult Use(AgentBody b)
		{
			Tile t = Main.tile[_t.X, _t.Y];
			string what = AgentWorld.TileName(_t.X, _t.Y);
			int type0 = t.TileType; short fx0 = t.TileFrameX, fy0 = t.TileFrameY;
			var buffs0 = new HashSet<int>(); var n = b.Npc.NPC; for (int i = 0; i < n.buffType.Length; i++) if (n.buffType[i] > 0) buffs0.Add(n.buffType[i]);
			var o = AgentFrame.Run(b, null, _t, 0, d =>
			{
				d.tileInteractAttempted = true; d.releaseUseTile = true; d.controlUseTile = true;
				d.TileInteractionsCheck(_t.X, _t.Y);
				d.tileInteractAttempted = false; d.controlUseTile = false;
			});
			if (!o.Ok) return Fail("the body's hands are busy (no free player slot); try again");
			Interactions++;
			if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, _t.X, _t.Y, 4);
			var gained = new List<string>(); for (int i = 0; i < n.buffType.Length; i++) if (n.buffType[i] > 0 && !buffs0.Contains(n.buffType[i])) gained.Add(Lang.GetBuffName(n.buffType[i]));
			Tile t2 = Main.tile[_t.X, _t.Y];
			string changed = !t2.HasTile ? "it is gone" : t2.TileType != type0 ? "it became " + AgentWorld.TileName(_t.X, _t.Y) : (t2.TileFrameX != fx0 || t2.TileFrameY != fy0) ? "it changed state" : null;
			return Ok($"used {what} at ({_t.X},{_t.Y})" + (changed != null ? ": " + changed : "") + (gained.Count > 0 ? "; buff " + string.Join(", ", gained) : "") + (changed == null && gained.Count == 0 ? " (nothing visible happened)" : ""));
		}
	}
}

namespace Levy.Common.Agents.Body
{
	/// <summary>The housing query: vanilla's own room check (WorldGen.StartRoomCheck, RoomNeeds) on the room around a tile, with what is missing named.</summary>
	internal sealed class HousingAction : AgentAction
	{
		private readonly Point _t;
		public HousingAction(Point t) { _t = t; }
		public override string Name => "housing_query";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b) => Query(_t);

		/// <summary>The housing query itself (also the agent link's build script's final check): Ok = valid housing, Fail names what is missing.</summary>
		public static AgentActionResult Query(Point _t)
		{
			if (!WorldGen.InWorld(_t.X, _t.Y, 12)) return AgentActionResult.Fail("the tile is outside the world");
			bool room = WorldGen.StartRoomCheck(_t.X, _t.Y);
			if (!room) return AgentActionResult.Fail($"not valid housing: {WorldGen.roomCheckFailureReason} (a room needs a closed frame of blocks, doors or platforms, background walls throughout, 60+ tiles in all)");
			bool needs = WorldGen.RoomNeeds(NPCID.Guide);
			if (!needs)
			{
				var miss = new List<string>();
				foreach (var f in new[] { ("roomChair", "a chair"), ("roomTable", "a table or other flat surface"), ("roomTorch", "a light source"), ("roomDoor", "a door") })
					if (typeof(WorldGen).GetField(f.Item1, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) is bool v && !v) miss.Add(f.Item2);
				return AgentActionResult.Fail("the room is enclosed but is missing " + (miss.Count > 0 ? string.Join(", ", miss) : "a comfort item"));
			}
			return AgentActionResult.Success($"valid housing: an enclosed room with a chair, a table, a light and a door");
		}
	}
}
