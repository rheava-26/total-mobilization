using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common;
using Levy.Common.Agents.Body;
using Levy.Common.Movement;
using Levy.Common.Observe;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// AGENT BODY, soldier side: the two seams the body actions (Common/Agents/Body) use on a levy. Both are inert unless agent mode is on for this levy (<see cref="AgentSwitch.On"/>).
	/// <list type="bullet">
	/// <item><see cref="Agent_Think"/> runs at the top of ThinkOrder (after the fight checks, so the combat AI still engages what comes at the body): while an action wants the body somewhere, it marches it there
	/// through the same route planner and goal API as the map order (step-up, doors, wings, hooks, lava refusal all apply); while an action wants it still (swinging a pickaxe, placing), it holds it.</item>
	/// <item><see cref="Agent_Hold"/> replaces one tick of Movement_Update while an action moves the body by hand (a rope climb).</item>
	/// </list>
	/// </summary>
	public partial class SoldierNPC
	{
		private long _agentGoalKey = long.MinValue;

		/// <summary>True for a body that belongs to an agent (agent mode on, record flagged). Levy's own movement orders (follow, hop to the commander, rally, horn, banner, regroup, go home, pastimes) never apply to it: it moves by its agent's actions and scripts, knockback and physics only.</summary>
		internal bool AgentBodyOn => Record != null && Record.AgentMode && AgentSwitch.Master;

		/// <summary>The agent controller of this body, or null when it is not an agent body.</summary>
		internal AgentBody AgentCtl => Record != null && AgentSwitch.Body(Record) ? AgentBodySystem.Controller(Record.Id) : null;

		/// <summary>An agent body whose hold (or a jump with a direction) is pressing a direction key walks off a ledge instead of refusing it, as a player holding the key does; every other route to the same ground keeps the ledge refusals. Always false for an ordinary levy.</summary>
		internal bool AgentKeyDrop { get { var c = AgentCtl; return c != null && c.KeyDrop; } }

		/// <summary>An agent body whose hold asked to drop (hold with drop true): any ledge is walked off. Always false for an ordinary levy.</summary>
		internal bool AgentKeyDropAny { get { var c = AgentCtl; return c != null && c.KeyDropAny; } }
		/// <summary>The depth (rows) of the last drop a held key refused (-1: no floor within the scan, -2: lava on the way down), for the plain warning the hold gives.</summary>
		internal int AgentDropTiles; internal int AgentDropX;

		/// <summary>A held key at a ledge: true when the fall in the column ahead is more than the body can take (more than the free fall of a player, bottomless, or into lava). The drop is measured here in full, down to 150 rows.</summary>
		internal bool AgentDropRefused(int ax, int fy)
		{
			int depth = -1; bool lava = false;
			for (int ty = fy + 1; ty <= fy + 150 && TileNav.InBounds(ax, ty); ty++)
			{
				if (TileNav.HasLava(ax, ty)) { lava = true; depth = -2; break; }
				if (TileNav.IsFloor(ax, ty)) { depth = ty - (fy + 1); break; }
			}
			AgentDropTiles = depth; AgentDropX = ax;
			if (lava || depth < 0) return true;
			bool hurts = FallDamageEnabled && !(Abilities?.NoFallDamage ?? false) && !(Abilities?.HasWings ?? false);
			int safe = 25 + (Abilities?.ExtraFall ?? 0) - 3;
			return hurts && depth > safe;
		}

		/// <summary>An agent body whose hold has the jump key down (body_hold with jump): a jump the look-ahead asks for rises the player's full held jump. Always false for an ordinary levy.</summary>
		internal bool AgentJumpHeld { get { var c = AgentCtl; return c != null && c.JumpHeld; } }

		/// <summary>Brain hook (top of ThinkOrder). True when the agent action set the goal this think (the brain stops here).</summary>
		internal bool Agent_Think(int now)
		{
			var ctl = AgentCtl;
			if (ctl == null) return false;
			if (ctl.WantGoal(out Vector2 goal))
			{
				long key = ((long)(int)goal.X << 32) ^ (uint)(int)goal.Y;
				if (key != _agentGoalKey) { _agentGoalKey = key; RouteReset(); }
				HoldPosition = Record.Order == SoldierOrder.Work; // a worker keeps its leash while it walks (it defends itself, it does not chase)
				if (HoldPosition) Record.HoldPos = NPC.Center;
				SetState(SoldierState.Follow);
				if (RouteLeg(now, goal, out Vector2 leg)) { SetGoal(leg); return true; }
				SetGoal(MapOrder.LegGoal(NPC.Center, NPC.Bottom, goal));
				return true;
			}
			if (_agentGoalKey != long.MinValue) { _agentGoalKey = long.MinValue; RouteReset(); }
			if (ctl.WantStill)
			{
				ClearGoal(); SetState(SoldierState.Idle);
				HoldPosition = true; Record.HoldPos = NPC.Center;
				return true;
			}
			// no action running: the body stands where it is. Levy's brain never sweeps, follows or wanders for an agent body. The agent's own set_tactics stance "aggressive" (search and destroy) or "free" only lets the
			// combat AI chase what it finds (no leash to the standing point); with nothing to fight the body stays put.
			if (AgentBodyOn)
			{
				var o = Record.Order; bool hunt = o == SoldierOrder.SearchDestroy || o == SoldierOrder.FreeRein;
				ClearGoal(); SetState(SoldierState.Idle);
				HoldPosition = !hunt; Record.HoldPos = NPC.Center;
				return true;
			}
			return false;
		}

		/// <summary>An agent body falls and jumps under a player's gravity (0.4 a tick), not an NPC's (0.3, added by vanilla after the AI): the missing 0.1 is added at the end of the AI while the body is in the air and not in a liquid. Ordinary levies keep 0.3.</summary>
		internal void Agent_ExtraGravity()
		{
			if (global::Levy.Common.Util.LevyUtil.IsClient || Record == null || !global::Levy.Common.Agents.Parity.AgentParity.IsAgent(this)) return;
			var n = NPC;
			if (n.noGravity || n.wet || n.honeyWet || n.lavaWet || n.velocity.Y == 0f) return;
			float extra = Player.defaultGravity - 0.3f;
			if (n.velocity.Y < 10f) n.velocity.Y = Math.Min(10f, n.velocity.Y + extra);
		}

		/// <summary>Movement seam: true while an action moves the body itself this tick (Movement_Update is skipped).</summary>
		private bool Agent_Hold()
		{
			var ctl = AgentCtl;
			if (ctl == null) return false;
			return (Record.AgentMode && global::Levy.Common.Agents.Parity.ParityWall.Pull(this)) || ctl.KinematicTick(this); // the Wall's tongue pulls a Horrified body that strays, as it pulls a player (Common/Agents/Parity)
		}

		/// <summary>An action finished: a body under a Hold order stays where it now stands (as the map order's arrival does), instead of walking back to the old hold point.</summary>
		internal void AgentSettle()
		{
			if (Record == null) return;
			if (Record.Order == SoldierOrder.Hold) { HoldPosition = true; Record.HoldPos = NPC.Center; }
			ClearGoal(); _agentGoalKey = long.MinValue; RouteReset();
		}

		/// <summary>Planner state for a failure reason: whether the route search for the current goal failed or ran out.</summary>
		internal bool AgentRouteFailed => (_rt != null && _rt.State == Route.S.Failed) || RouteExhausted || RouteEndedShort;
		internal global::Levy.Common.Movement.Route AgentRoute => _rt;
		internal bool AgentRouteSearching => _rt != null && _rt.State == Route.S.Pending;
		internal MovementAbilities AgentAbilities => Abilities;
		/// <summary>A player's jump from the ground (the body's own jump arc, <paramref name="tiles"/> tiles high): used by a climb that places its own platforms, which the route planner does not plan a hop through in a shaft two tiles wide.</summary>
		internal bool AgentJump(int tiles) => NPC.velocity.Y == 0f && TryJump(tiles);

		/// <summary>Drinks a potion from the agent's own bag the way the body drinks one from the Armory: heal (with sickness), mana, and the buff on the body, where the stat pass reads it.</summary>
		internal string AgentDrink(Item potion)
		{
			if (potion.healLife > 0 && PotionSickness > 0 && potion.potion) return "potion sickness: " + (PotionSickness / 60 + 1) + " s left before another healing potion";
			if (potion.healLife > 0) DrinkHeal(potion);
			if (potion.healMana > 0 && Record != null) Record.Mana = Math.Min(Record.MaxMana, Record.Mana + potion.healMana);
			if (potion.buffType > 0) { NPC.AddBuff(potion.buffType, Math.Max(1, potion.buffTime)); StatsDirty = true; }
			if (potion.potion || potion.healLife > 0) PotionSickness = PotionDelayFor(potion);
			if (Record != null) Record.CurrentHp = NPC.life;
			return null;
		}

		/// <summary>Moves the body (and its dummy) to a world point, feet first, as a teleport does.</summary>
		internal void AgentTeleport(Vector2 bottom)
		{
			NPC.Bottom = bottom; NPC.velocity = Vector2.Zero; NPC.oldPosition = NPC.position;
			_fallImmuneTicks = LevyConstants.Movement.TeleportFallImmunityTicks; _fallStartRow = int.MinValue; // a jump in place is not a fall from where the body was
			RouteReset(); ClearGoal(); _agentGoalKey = long.MinValue;
			if (Record != null && Record.Order == SoldierOrder.Hold) Record.HoldPos = NPC.Center;
			NPC.netUpdate = true;
			SyncDummyTransform();
		}
	}
}
