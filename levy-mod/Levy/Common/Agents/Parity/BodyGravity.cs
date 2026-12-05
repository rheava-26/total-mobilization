using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Agents.Body;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// GRAVITATION POTION FLIP. A player with the Gravitation Potion (<c>Player.gravControl</c>) or a Gravity Globe (<c>gravControl2</c>) presses up and <c>gravDir</c> turns to -1: they fall toward the ceiling and walk on it,
	/// and the potion running out puts them back. For an agent body <c>flip_gravity</c> is that key press (refused without the buff or accessory, naming it). Flipped, the body is carried here instead of by the floor walker
	/// (the walker's route planner and jump rules assume a floor): <see cref="Hold"/> runs in the body's kinematic seam, takes the gravity off the NPC and falls it toward the ceiling with a player's rate (0.3 a tick up to
	/// maxFallSpeed), and <c>walk_ceiling</c> moves it along the ceiling. Inert (one int read) for a body that never flipped; unreachable with agent mode off.
	/// </summary>
	public static class BodyGravity
	{
		public static long Flips, CeilingTicks;
		const float G = 0.3f, MaxFall = 10f, Walk = 3f;

		/// <summary>Actions that need a floor under the body: refused while flipped.</summary>
		public static bool Refuses(string name) => name is "go_to" or "go_near" or "ride_track" or "use_pylon" or "place_track" or "shake_tree" or "cut_plant" or "harvest" or "assign_room" or "angler_quest" or "collect_taxes" or "party" or "take" or "put" or "buy" or "sell" or "fish" or "dig_to" or "bridge_to";

		public static AgentActionResult Flip(SoldierNPC s)
		{
			var st = s.Par ??= new BodyParityState();
			var perks = BodyParity.Perks(s.Record.Id);
			if (st.GravDir > 0)
			{
				if (!perks.GravControl) return AgentActionResult.Fail("gravity can only be flipped with a Gravitation Potion active or a Gravity Globe worn (it is the up key for them)");
				st.GravDir = -1; st.CeilGoal = -1; Flips++;
				return AgentActionResult.Success("gravity flipped: you fall toward the ceiling; flip again to come back, walk_ceiling to move along it");
			}
			Unflip(s, st);
			return AgentActionResult.Success("gravity back to normal: you fall to the floor");
		}

		private static void Unflip(SoldierNPC s, BodyParityState st) { st.GravDir = 1; st.CeilGoal = -1; s.NPC.noGravity = false; Flips++; }

		/// <summary>Once a tick: the potion ran out, or the body died, so gravity goes back.</summary>
		internal static void Tick(SoldierNPC s, BodyParityState st)
		{
			if (st.GravDir >= 0) return;
			if (!BodyParity.Perks(s.Record.Id).GravControl || !s.IsAlive) Unflip(s, st);
		}

		public static bool OnCeiling(NPC n) => Collision.SolidCollision(new Vector2(n.position.X, n.position.Y - 3f), n.width, 3);

		/// <summary>The kinematic seam (SoldierNPC.Agent_Hold): true while this body is flipped and carried here.</summary>
		public static bool Hold(SoldierNPC s)
		{
			var st = s.Par; if (st == null || st.GravDir >= 0) return false;
			NPC n = s.NPC; n.noGravity = true;
			if (OnCeiling(n)) { n.velocity.Y = 0f; CeilingTicks++; } else n.velocity.Y = Math.Max(-MaxFall, n.velocity.Y - G);
			float vx = 0f;
			if (st.CeilGoal >= 0)
			{
				float dx = st.CeilGoal * 16f + 8f - n.Center.X;
				if (Math.Abs(dx) <= 4f) st.CeilGoal = -1; else vx = Math.Sign(dx) * Walk;
			}
			n.velocity.X = vx;
			return true;
		}

		/// <summary>True when the ceiling is unbroken (a solid tile above the head) from the body to column x, at the body's height.</summary>
		public static bool CeilingRun(NPC n, int x, out int stopAt)
		{
			int cx = (int)(n.Center.X / 16f), row = (int)((n.position.Y - 3f) / 16f); stopAt = cx;
			int dir = Math.Sign(x - cx); if (dir == 0) return true;
			for (int c = cx + dir; ; c += dir)
			{
				bool solid = Movement.TileNav.IsSolid(c, row), blocked = Movement.TileNav.IsSolid(c, row + 1) || Movement.TileNav.IsSolid(c, row + 2);
				if (!solid || blocked) return false;
				stopAt = c; if (c == x) return true;
			}
		}
	}

	internal sealed class CeilingWalkAction : AgentAction
	{
		private readonly int _x; private int _stuck; private float _px;
		public CeilingWalkAction(int x) { _x = x; }
		public override string Name => "walk_ceiling";
		public override int MaxTicks => 60 * 40;
		public override AgentActionResult Start(AgentBody b)
		{
			var s = b.Npc; var st = s.Par; if (st == null || st.GravDir >= 0) return Fail("gravity is not flipped: flip_gravity first (needs a Gravitation Potion or a Gravity Globe)");
			if (!BodyGravity.OnCeiling(s.NPC)) return Fail("you are not on a ceiling yet: wait until the fall up ends");
			if (!BodyGravity.CeilingRun(s.NPC, _x, out int stop)) return Fail($"the ceiling is not unbroken to column {_x}: it runs to column {stop} (a gap or a wall stops it)");
			st.CeilGoal = _x; _px = s.NPC.position.X; return null;
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			var s = b.Npc; var st = s.Par;
			if (st == null || st.GravDir >= 0) return Fail("gravity went back to normal (the potion ran out?): you fell");
			if (st.CeilGoal < 0) return Ok($"walked along the ceiling to column {_x}");
			if (Math.Abs(s.NPC.position.X - _px) < 0.3f) _stuck++; else { _stuck = 0; _px = s.NPC.position.X; }
			if (_stuck > 60) { st.CeilGoal = -1; return Fail($"stopped at column {(int)(s.NPC.Center.X / 16f)}: something blocks the way"); }
			return null;
		}
		public override void Cleanup(AgentBody b) { var st = b.Npc?.Par; if (st != null) st.CeilGoal = -1; }
	}
}
