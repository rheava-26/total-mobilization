using System;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// The body's fine controls, the keys a player presses: walk a number of tiles, hold left or right for some ticks, jump (with a hold time), wait, pick a bag slot, face a point. They go through the same movement
	/// and item-use code as every other action (the route steering, the body's own jump arc, vanilla's ItemCheck on the dummy), so nothing teleports. They are body_* tools and queue steps.
	/// </summary>
	public sealed partial class AgentBody
	{
		/// <summary>The bag slot select picked (-1 none): use_item without a bag_slot uses it, the way a player uses the hotbar slot held.</summary>
		internal int SelectedSlot = -1;
		/// <summary>The point face last aimed at (world pixels): use_item without a target uses it.</summary>
		internal Vector2? AimPoint;

		[AgentDoc("Walk along the ground this many tiles, left (negative) or right, taking steps up and hops over gaps the way a player running does. Starts now and ends where you stand.")]
		public AgentActionResult Walk([AgentParam("tiles to walk; negative is left")] int tiles)
		{
			if (tiles == 0) return AgentActionResult.Fail("walk by a non-zero number of tiles (negative is left)");
			var n = Npc; if (n == null) return Begin(new WaitAction(1)); // Begin names why there is no body
			tiles = Math.Clamp(tiles, -300, 300);
			var f = FeetTile;
			return Begin(new GoToAction(new Point(f.X + tiles, f.Y), 0));
		}

		[AgentDoc("Hold left or right for a number of ticks (60 ticks are one second), as a player holds the key: the body speeds up as a player does and stops at a wall. With jump true the jump key is held too: the body jumps the full player jump every time it is on the ground, so a ledge two or three tiles high is climbed in one hold without stopping at the wall. It walks off a ledge a player could take, but stops at the edge of a fall of more than about 22 tiles (or into lava, or with no floor in sight) and says how deep it is; hold with drop true to go anyway. It ends after the ticks.")]
		public AgentActionResult Hold([AgentParam("left | right")] string direction, [AgentParam("how many ticks to hold, 1 to 1800")] int ticks, [AgentParam("true to hold the jump key as well (climbs ledges)")] bool jump = false, [AgentParam("true to walk off a deep drop as well (a fall of more than about 22 tiles hurts)")] bool drop = false) => Begin(new HoldAction(direction, ticks, jump, drop));

		[AgentDoc("Jump from the ground, as a player holds the jump key. A longer hold goes higher, up to the body's full jump at 15 ticks; give a direction to move through the air, or leave it empty to jump straight up. It ends when you land.")]
		public AgentActionResult Jump([AgentParam("ticks the jump key is held, 1 to 15 (default 15)")] int holdTicks = 15, [AgentParam("left | right | empty for straight up")] string direction = "") => Begin(new JumpAction(holdTicks, direction));

		[AgentDoc("Stand still for a number of ticks (60 ticks are one second). Your body still strikes what comes to it, with your equipped weapon; it does not chase. The answer says how often you were hit.")]
		public AgentActionResult Wait([AgentParam("ticks to wait, 1 to 3600")] int ticks) => Begin(new WaitAction(ticks));

		[AgentDoc("Pick a bag slot as the one in hand. use_item without a bag_slot then uses it. Ends at once.")]
		public AgentActionResult Select([AgentParam("bag slot 0..49")] int bagSlot)
		{
			if (bagSlot < 0 || bagSlot >= 50) return AgentActionResult.Fail($"bag slot {bagSlot} does not exist; slots 0 to 49 are the bag");
			SelectedSlot = bagSlot;
			var it = Bag[bagSlot];
			return AgentActionResult.Success(it == null || it.IsAir ? $"slot {bagSlot} selected (it is empty)" : $"slot {bagSlot} selected: {it.Name}");
		}

		[AgentDoc("Turn to face a tile and aim at it: use_item without a target then fires or throws toward it. The aim stays until you face another tile. Ends at once.")]
		public AgentActionResult Face([AgentParam("the tile to aim at [x, y]")] Point tile)
		{
			if (!TileNav.InBounds(tile.X, tile.Y)) return AgentActionResult.Fail($"the tile ({tile.X},{tile.Y}) is outside the world");
			var n = Npc; if (n == null) return AgentActionResult.Fail("the body is not in the world");
			AimPoint = new Vector2(tile.X * 16f + 8f, tile.Y * 16f + 8f);
			int dir = AimPoint.Value.X >= n.NPC.Center.X ? 1 : -1;
			n.NPC.direction = dir; n.NPC.spriteDirection = dir;
			return AgentActionResult.Success($"facing {(dir > 0 ? "right" : "left")}, aiming at ({tile.X},{tile.Y})");
		}
	}

	/// <summary>Holds a direction for some ticks: the body is asked to go on toward a point far along that side, so the levy's own steering (acceleration, steps, wall stops) moves it.</summary>
	internal sealed class HoldAction : AgentAction
	{
		private readonly string _dirText; private readonly int _ticks; private readonly bool _jump, _drop; private int _dir; private float _x0, _y0, _groundY; private bool _first = true;
		public HoldAction(string direction, int ticks, bool jump = false, bool drop = false) { _dirText = (direction ?? "").Trim().ToLowerInvariant(); _ticks = ticks; _jump = jump; _drop = drop; }
		public override string Name => "hold";
		/// <summary>Why a body that held a direction key stood still, in plain words: what is on that side of it.</summary>
		internal static string WhyStill(AgentBody b, int dir)
		{
			var s = b.Npc; var n = s.NPC; var f = TileNav.FeetTile(n.Bottom);
			int ax = (int)((n.Center.X + dir * (n.width / 2f + 4f)) / 16f);
			string side = dir < 0 ? "left" : "right";
			switch (s.MoveBlocked ? s.BlockWhy : (byte)0)
			{
				case 2: return "a closed door is in the way; use interact on it";
				case 9:
					if (s.AgentDropTiles == -2) return $"lava is at the bottom of the drop on the {side}; hold with drop true only if you mean to fall into it";
					if (s.AgentDropTiles < 0) return $"the ground drops away on the {side} with no floor in sight; a fall like that is not survivable. Hold with drop true to go anyway";
					return $"a {s.AgentDropTiles}-tile drop is ahead on the {side}; a fall of more than about 22 tiles hurts. Hold with drop true to go anyway, or find another way down (rope, body_build_up, body_dig_to)";
				case 3: return "lava is ahead on the " + side;
				case 4: return "deep water is ahead on the " + side;
				case 5: return "a block overhangs the way on the " + side + " at head height; mine it";
				case 6: { int h = 0; while (h < 14 && TileNav.IsSolid(ax, f.Y - h)) h++; return $"a wall {h} tiles high is on the {side}; mine through it (body_mine, body_dig_to) or climb it (body_hold with jump for a low one, else body_build_up)"; }
			}
			if (TileNav.IsSolid(ax, f.Y) || TileNav.IsSolid(ax, f.Y - 1)) return "a wall is right beside you on the " + side + "; mine it, or go the other way";
			string hz = AgentWorld.Hazards(f.X + dir * 2, f.Y - 1, 4); if (hz != null) return $"{hz} is on the {side} side; the body will not walk onto it and a dig does not break it. Dig around it, or break it from range";
			return "nothing blocks the " + side + " side, but the body did not move; try body_walk or body_jump with a direction";
		}
		public override int MaxTicks => 1800 + 60;
		public override AgentActionResult Start(AgentBody b)
		{
			if (_dirText == "left") _dir = -1; else if (_dirText == "right") _dir = 1; else return Fail($"direction must be left or right, got '{_dirText}'");
			if (_ticks < 1 || _ticks > 1800) return Fail("ticks must be 1 to 1800 (60 ticks are one second)");
			return null;
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			var s0 = b.Npc; var n = s0.NPC;
			if (_first) { _first = false; _x0 = n.Bottom.X; _y0 = _groundY = n.Bottom.Y; }
			b.Goal = new Vector2(n.Bottom.X + _dir * 16f * 30f, n.Bottom.Y); b.Still = false; b.Steer = true; b.KeyDropMode = _drop ? 2 : 1; // a held key walks off a ledge, as a player's does, but not into a fall it cannot take unless asked
			if (s0.MoveBlocked && s0.BlockWhy == 9 && Age > 2) { var f0 = TileNav.FeetTile(n.Bottom); return Fail($"held {_dirText} and stopped at the edge ({f0.X},{f0.Y}): {WhyStill(b, _dir)}"); }
			if (_jump)
			{
				b.JumpHeld = true; // a jump the look-ahead asks for (a wall ahead) is the full held jump too
				var s = b.Npc;
				if (s.AgentGrounded) _groundY = n.Bottom.Y;
				if (s.AgentGrounded) s.AgentJump(Math.Max(1, s.AgentAbilities?.JumpTiles ?? 3)); // the jump key held: off the ground again the moment the body lands
			}
			Progress = $"holding {_dirText}{(_jump ? " and jump" : "")}, {_ticks - Age} ticks left";
			if (Age >= _ticks)
			{
				var f = TileNav.FeetTile(n.Bottom);
				string held = _dirText + (_jump ? " with jump" : "");
				string rose = _jump && _y0 - _groundY >= 12f ? $", standing {(int)Math.Round((_y0 - _groundY) / 16f)} tiles higher than where it started" : "";
				if (Math.Abs(n.Bottom.X - _x0) < 4f) return Ok($"held {held} for {_ticks} ticks and did not move: {WhyStill(b, _dir)}. You stand at ({f.X},{f.Y})");
				return Ok($"held {held} for {_ticks} ticks, now at ({f.X},{f.Y}){rose}");
			}
			return null;
		}
	}

	/// <summary>A jump from the ground by the body's own arc; the hold time picks the height.</summary>
	internal sealed class JumpAction : AgentAction
	{
		private readonly int _hold; private readonly string _dirText; private int _dir; private float _y0;
		public JumpAction(int hold, string direction) { _hold = hold; _dirText = (direction ?? "").Trim().ToLowerInvariant(); }
		public override string Name => "jump";
		public override int MaxTicks => 60 * 8;
		public override AgentActionResult Start(AgentBody b)
		{
			if (_dirText == "left") _dir = -1; else if (_dirText == "right") _dir = 1; else if (_dirText == "" || _dirText == "up" || _dirText == "none") _dir = 0; else return Fail($"direction must be left, right or empty, got '{_dirText}'");
			if (_hold < 1 || _hold > 15) return Fail("hold_ticks must be 1 to 15 (a player's jump key counts 15 ticks of lift)");
			var s = b.Npc; var n = s.NPC;
			if (!s.AgentGrounded) return Fail("you are in the air: jump from the ground");
			int full = Math.Max(1, s.AgentAbilities?.JumpTiles ?? 3);
			int tiles = Math.Clamp((int)Math.Ceiling(full * _hold / 15f), 1, full);
			if (!s.AgentJump(tiles)) return Fail("the jump did not start: something overhead is in the way or you are not standing on the ground");
			_y0 = n.Bottom.Y;
			return null;
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			var n = b.Npc.NPC;
			if (_dir != 0) { b.Goal = new Vector2(n.Bottom.X + _dir * 16f * 30f, n.Bottom.Y); b.Still = false; b.Steer = true; b.KeyDropMode = 1; } else { b.Goal = null; b.Still = true; }
			Progress = "in the air";
			if (Age > 3 && b.Npc.AgentGrounded && n.velocity.Y >= 0f && (n.collideY || Math.Abs(n.Bottom.Y - _y0) < 2f))
			{
				var f = TileNav.FeetTile(n.Bottom);
				return Ok($"jumped and landed at ({f.X},{f.Y})");
			}
			return null;
		}
	}

	/// <summary>Stands still for some ticks.</summary>
	internal sealed class WaitAction : AgentAction
	{
		private readonly int _ticks; private int _life = -1, _hits, _lost;
		public WaitAction(int ticks) { _ticks = ticks; }
		public override string Name => "wait";
		public override int MaxTicks => 3600 + 60;
		public override AgentActionResult Start(AgentBody b)
		{
			if (_ticks < 1 || _ticks > 3600) return Fail("ticks must be 1 to 3600 (60 ticks are one second)");
			b.Npc?.AgentWaitHere();
			return null;
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			b.Still = true; b.Goal = null;
			var n = b.Npc.NPC;
			if (_life >= 0 && n.life < _life - 1) { _hits++; _lost += _life - n.life; b.Npc.AgentWaitHit(); }
			_life = n.life;
			Progress = $"{_ticks - Age} ticks left";
			if (Age < _ticks) return null;
			string hurt = _hits > 0 && Content.NPCs.SoldierNPC.WaitGuardOn ? $"; you were hit {_hits} times and lost {_lost} HP (now {n.life}/{n.lifeMax}). Your weapon strikes what comes within {Content.NPCs.SoldierNPC.WaitLeashTiles} tiles while you wait" : "";
			return Ok($"waited {_ticks} ticks{hurt}");
		}
	}
}
