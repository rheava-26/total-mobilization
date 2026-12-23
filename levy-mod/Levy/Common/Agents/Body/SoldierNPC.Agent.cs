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
			bool hurts = AgentFallDamageEnabled && !(Abilities?.NoFallDamage ?? false) && !(Abilities?.HasWings ?? false);
			int safe = 25 + (Abilities?.ExtraFall ?? 0) - 3;
			return hurts && depth > safe;
		}

		/// <summary>Lab switch: LEVY_AGENTMARCH=0 lets the combat AI hold an agent body that an action is walking somewhere (A/B).</summary>
		internal static readonly bool AgentMarchOn = Environment.GetEnvironmentVariable("LEVY_AGENTMARCH") != "0";
		internal static long AgentMarches;
		/// <summary>(agent) An action of the agent wants the body somewhere (a walk, a trip's leg, the walk to a tile it mines or places): the body goes there and its weapon still fires at the target in reach, as a player walks and shoots.
		/// The combat AI used to hold the body on its target instead, and a target the body could never reach (a slime 20 rows down through rock, an enemy across a gap) held it for the whole walk: the walk ended after 8 s
		/// with "the route planner found no way" (squad run 12-20: a 1-tile place walk, and Calypso's 47,000 ticks on the mound at (3380,408)). With no action running, or a wait or hold, the combat AI fights as before. Always false for an ordinary levy.</summary>
		internal bool AgentMarching { get { if (!AgentMarchOn || !Abilities.AgentNav) return false; var c = AgentCtl; return c != null && c.Goal.HasValue; } }

		/// <summary>An agent body whose hold has the jump key down (body_hold with jump): a jump the look-ahead asks for rises the player's full held jump. Always false for an ordinary levy.</summary>
		internal bool AgentJumpHeld { get { var c = AgentCtl; return c != null && c.JumpHeld; } }

		// ---------------------------------------------------------------- OVERLAP: Levy's own AI gives way to the agent's action (Common/Agents/Body/AgentOverlap.cs, tools/agents/OVERLAP_AUDIT.md)
		/// <summary>(agent) An action holds the body still (mining, placing, a dig's or a build's still step, crafting, using an item; not a wait): the combat AI's footwork gives way and the weapon still fires at a target the
		/// body can see (AGENTSTILL). In the 12-20 runs the combat AI walked such a body 2+ tiles off its spot in most of the time it held it. A body_wait is left to the combat AI on purpose: it guards its spot and steps
		/// out to strike what comes within <see cref="WaitLeashTiles"/> (LEVY_WAITGUARD). Always false for an ordinary levy.</summary>
		internal bool AgentHolding { get { if (!AgentOverlap.Still || !Abilities.AgentNav || !AgentBodyOn) return false; var c = AgentCtl; return c != null && c.IsBusy && !c.Goal.HasValue && c.CurrentAction != "wait"; } }

		/// <summary>(agent) The body's agent leads it right now: an action runs (a body_wait too: it guards its spot, LEVY_WAITGUARD), or a script runs and is not waiting out a fight. Levy's retreats and decoy runs
		/// (the rout, the Dungeon Guardian flee, the bodyguard) give way while this holds. Always false for an ordinary levy.</summary>
		internal bool AgentLeads
		{
			get
			{
				if (!AgentBodyOn) return false;
				var c = AgentCtl;
				if (c != null && c.IsBusy) return true;
				var s = global::Levy.Common.Agents.Link.AgentRegistry.ByLevy(Record.Id)?.Script;
				return s != null && !s.Finished && !s.Suspended;
			}
		}

		/// <summary>The rout gave way to the agent's action this think (AGENTROUT): the walk keeps its planned path although the State reads Routed.</summary>
		private bool _ovRoutLed;

		/// <summary>(agent) A routed body whose agent leads it: the action walks or holds it; the routed target is kept and fired at with the routed aim. The label stays Routed (Fear owns it and ends it).
		/// Without this the Routed case never reached the action: the body walked to its commander (for an agent body, the stand-in at the world spawn or the human) or away from the threat. Always false for an ordinary levy.</summary>
		private bool AgentRoutLeads(int now, float nearestHostileTiles)
		{
			if (!AgentOverlap.Rout || !AgentLeads) return false;
			_haulTargetItem = -1; _engMode = EngageMode.None; _perchActive = false; WantsAltitude = false; _altHeld = false;
			KeepRoutedTarget(now);
			int tgt = TargetIndex;
			_ovRoutLed = true; _engPathOk = true;
			ThinkOrder(now, nearestHostileTiles);   // the agent's action (Agent_Think); SetState is a no-op while Routed
			TargetIndex = tgt;
			AgentOverlap.Hit("AGENTROUT");
			return true;
		}

		/// <summary>Census (lab): per slot of <see cref="AgentOverlap"/>, the ticks a system decided for this agent body while its agent led it. Null for an ordinary levy and outside the lab.</summary>
		internal int[] OvCensus;
		/// <summary>The agent led the body at the last think (the census counts only then).</summary>
		private bool _ovLead;
		/// <summary>An agent body (set each think): the run recorder's sample carries which system decided its goal at the last think and which moved it instead of the walk lately.</summary>
		private bool _ovRec;
		internal int OvBrainSlot = -1, OvMoveSlot = -1; internal uint OvMoveTick;
		/// <summary>The system that decided this agent body's goal at its last think (a census slot name), for the run recorder; "" for an ordinary levy.</summary>
		internal string OvBrainName => OvBrainSlot >= 0 ? AgentOverlap.CNames[OvBrainSlot] : "";
		/// <summary>The system that last moved this agent body instead of its walk (dodge, knockback, a hook, ...), if that was within <paramref name="window"/> ticks; else "".</summary>
		internal string OvMoveRecent(uint window) => OvMoveSlot >= 0 && Main.GameUpdateCount - OvMoveTick <= window ? AgentOverlap.CNames[OvMoveSlot] : "";
		private void OvBeginThink()
		{
			_ovRoutLed = false; _ovRec = AgentBodyOn;
			if (OvCensus == null) { if (!AgentBodyOn || !global::Levy.Common.Agents.Link.AgentLinkLab.On) { _ovLead = false; return; } OvCensus = new int[AgentOverlap.CCount]; }
			_ovLead = AgentBodyOn && AgentLeads;
		}
		/// <summary>The brain slot that decided this think (counts the think's ticks).</summary>
		private void OvThink(int slot) { if (_ovRec) OvBrainSlot = slot; if (OvCensus != null && _ovLead && slot >= 0) OvCensus[slot] += LevyConstants.ThinkIntervalTicks; }
		/// <summary>A movement slot that took this tick.</summary>
		private void OvMove(int slot) { if (_ovRec) { OvMoveSlot = slot; OvMoveTick = Main.GameUpdateCount; } if (OvCensus != null && _ovLead) OvCensus[slot]++; }
		/// <summary>A system after the think changed the goal the think left: it decided this think (the recorder's slot; the census counts it while the agent leads).</summary>
		private void OvPost(ref bool hadGoal, ref Vector2 goal, int slot)
		{
			if (!_ovRec) return;   // an ordinary levy: nothing is kept
			if (hadGoal == HasMoveGoal && (!HasMoveGoal || goal == MoveGoal)) return;
			OvBrainSlot = slot;
			if (OvCensus != null && _ovLead) OvCensus[slot] += LevyConstants.ThinkIntervalTicks;
			hadGoal = HasMoveGoal; goal = MoveGoal;
		}
		internal void OvReset() { if (OvCensus != null) Array.Clear(OvCensus, 0, OvCensus.Length); }
		/// <summary>Counts a rule that gave way to the agent; always true (for a condition chain).</summary>
		private static bool OvGave(string rule) { AgentOverlap.Hit(rule); return true; }
		/// <summary>Lab: rout this body now (fear immunity aside), as a big hit in a boss fight does.</summary>
		internal bool LabRout() => Fear_Rout(null, false);

		/// <summary>An agent body in body_wait guards its spot: it fights what comes to it and does not walk off after what stays away. LEVY_WAITGUARD=0 leaves a waiting body the hold leash of 15 tiles.</summary>
		internal static readonly bool WaitGuardOn = Environment.GetEnvironmentVariable("LEVY_WAITGUARD") != "0";
		/// <summary>How far (tiles) from its spot a waiting agent body goes to strike.</summary>
		internal const int WaitLeashTiles = 4;
		private bool AgentWaiting => WaitGuardOn && AgentBodyOn && AgentCtl?.CurrentAction == "wait";
		/// <summary>The leash of a holding body in tiles.</summary>
		private int HoldLeash => AgentWaiting ? WaitLeashTiles : LevyConstants.HoldChaseLimit;
		/// <summary>How far from the held spot a target may be: the leash plus the weapon's reach. A waiting melee body counts the leash alone, its acquire range is a hunting range.</summary>
		private float HoldTargetTiles(float rangeTiles) => AgentWaiting ? WaitLeashTiles + (PositionsAsMelee ? 0f : rangeTiles) : LevyConstants.HoldChaseLimit + rangeTiles;
		/// <summary>A hit while waiting (a knock across the floor included): the body guards where it is now, so what struck it is in its leash.</summary>
		internal void AgentWaitHit() { if (WaitGuardOn && AgentBodyOn) Record.HoldPos = NPC.Center; }
		/// <summary>body_wait starts: the spot it waits on is the one it guards.</summary>
		internal void AgentWaitHere() { if (!WaitGuardOn || !AgentBodyOn) return; HoldPosition = true; Record.HoldPos = NPC.Center; TargetIndex = -1; }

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
				if (ctl.Steer && Abilities.AgentNav) { if (_rt != null) RouteReset(); SetGoal(MapOrder.LegGoal(NPC.Center, NPC.Bottom, goal)); return true; } // a held key: the body walks that way, no route (a route to a point 30 tiles off, often in rock, held the body still)
				if (RouteLeg(now, goal, out Vector2 leg)) { SetGoal(leg); return true; }
				// (agent profile) no blind walking: while the route is being searched, or when there is none, the body waits where it is instead of heading straight at the goal (a blind walk dropped
				// through a platform bridge into the pit under it, and walked off ledges the planner would not take); the walk ends with the planner's reason when no route comes
				if (Abilities.AgentNav && Vector2.Distance(goal, NPC.Bottom) > 40f) { ClearGoal(); return true; }   // (a step of a tile or two, a dig's next step, is walked at once)
				SetGoal(MapOrder.LegGoal(NPC.Center, NPC.Bottom, goal));
				return true;
			}
			if (_agentGoalKey != long.MinValue) { _agentGoalKey = long.MinValue; RouteReset(); }
			if (ctl.WantStill)
			{
				ClearGoal(); SetState(SoldierState.Idle);
				HoldPosition = true; if (!AgentWaiting) Record.HoldPos = NPC.Center;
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
			if (ctl == null) { if (_arPts != null) AgentRopeCancel(); return false; }
			AgentJumpHoldTick();   // (agent) a climb's held jump (LEVY_HELDJUMP)
			return (Record.AgentMode && global::Levy.Common.Agents.Parity.ParityWall.Pull(this)) || AgentRopeIdleTick(ctl) || ctl.KinematicTick(this) || AgentRopeTick(); // the Wall's tongue pulls a Horrified body that strays, as it pulls a player (Common/Agents/Parity)
		}

		// ---------------------------------------------------------------- AGENT PROFILE: a rope or vine on a planned route (route kind 5; only an agent body's route has them)
		// A player climbs a rope by holding up or down on it: the body hangs on the rope's column with no gravity, moves along it at the climb speed, and at the end steps off sideways onto the ground the route
		// lands on (or stands at the rope's foot). RouteLeg hands the run over at its foot; this carries it. No fall is under way while the body holds the rope.
		private System.Collections.Generic.List<Point> _arPts; private int _arI, _arStall, _arAge; private Vector2 _arGoal, _arLast;
		internal static long AgentRopeRuns, AgentRopeDone, AgentRopeAborts;
		private const float RopeClimbPx = 3f, RopeSidePx = 2f;

		private static bool RopeAt(int x, int y) => TileNav.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tileRope[Main.tile[x, y].TileType] && Main.tile[x, y].TileType != TileID.MinecartTrack;
		private static bool RopeCell(Point p) => RopeAt(p.X, p.Y - 1) || RopeAt(p.X, p.Y - 2);

		internal void AgentRopeBegin(System.Collections.Generic.List<Vector2> pts, int i0, int e)
		{
			_arPts = new System.Collections.Generic.List<Point>();
			for (int i = i0; i <= e; i++) _arPts.Add(TileNav.FeetTile(pts[i]));
			_arI = 0; _arStall = 0; _arAge = 0; _arGoal = pts[e]; _arLast = NPC.Center; AgentRopeRuns++;
		}

		internal void AgentRopeCancel()
		{
			if (_arPts == null) return;
			_arPts = null; NPC.noGravity = false; AgentFallReset();
		}

		private bool AgentRopeTick()
		{
			if (_arPts == null) return false;
			var n = NPC; _arAge++;
			if (n.wet && n.lavaWet || _arAge > 60 * 40) { AgentRopeGiveUp(); return false; }
			n.noGravity = true; AgentFallReset();
			Point tp = _arPts[_arI]; Vector2 want = TileNav.BottomCentre(tp.X, tp.Y);
			bool last = _arI == _arPts.Count - 1;
			float dx = want.X - n.Center.X, dy = want.Y - n.Bottom.Y;
			if (last && !RopeCell(tp))
			{
				// stepping off: over the ground's column, let go (a row or two of drop onto it is a player letting go)
				if (Math.Abs(dx) <= 6f) { _arPts = null; n.noGravity = false; n.velocity = new Vector2(0f, 0f); AgentFallReset(); AgentRopeDone++; return false; }
				if (dy < -2f) { _arPts = null; n.noGravity = false; n.velocity = new Vector2(Math.Sign(dx) * 2.5f, -JumpSpeedFor(Math.Max(2, (int)Math.Ceiling(-dy / 16f) + 1))); AgentFallReset(); AgentRopeDone++; return false; } // ground a row up: a hop off the rope toward it, as a player jumps off a rope's top
				n.velocity = new Vector2(Math.Sign(dx) * RopeSidePx, 0f);
			}
			else
			{
				if (Math.Abs(dy) < 2.5f && Math.Abs(dx) < 10f)
				{
					if (last) { _arPts = null; n.noGravity = false; n.velocity = Vector2.Zero; AgentFallReset(); AgentRopeDone++; return false; }
					_arI++; return AgentRopeTick();
				}
				if (Math.Abs(dx) < 10f && AgentRopeCentreOn) { float cx = AgentRopeCentreX(tp.X); if (Math.Abs(cx - n.position.X) <= 10f) n.position.X = cx; dx = 0f; }   // held on the rope's centre, off a shaft wall the 20 px body would overlap (it stood on the wall's edge and the climb stalled: vinerope_shaft)
				n.velocity = new Vector2(Math.Abs(dx) < 10f ? 0f : MathHelper.Clamp(dx, -RopeSidePx, RopeSidePx), MathHelper.Clamp(dy, -RopeClimbPx, RopeClimbPx));   // on the rope's column already: no push sideways (in a 2-wide shaft the push went into the wall and the climb stalled)
			}
			if (Vector2.Distance(n.Center, _arLast) < 0.5f) { if (++_arStall > 45) { AgentRopeGiveUp(); return false; } } else _arStall = 0;
			_arLast = n.Center;
			return true;
		}

		/// <summary>The left edge (position.X) that holds the body on the rope in column <paramref name="ropeX"/>: the tile's centre, moved off a wall beside it that the body would overlap (a shaft two tiles wide), as climb_rope does.</summary>
		private float AgentRopeCentreX(int ropeX)
		{
			var n = NPC; float cx = ropeX * 16 + 8; int r0 = (int)(n.position.Y / 16f), r1 = (int)((n.Bottom.Y - 1f) / 16f); bool wl = false, wr = false;
			for (int y = r0 - 1; y <= r1; y++) { if (TileNav.IsSolid(ropeX - 1, y)) wl = true; if (TileNav.IsSolid(ropeX + 1, y)) wr = true; }
			if (n.width / 2f > 8f) { if (wl && !wr) cx = ropeX * 16 + n.width / 2f + 0.5f; else if (wr && !wl) cx = (ropeX + 1) * 16 - n.width / 2f - 0.5f; }
			return cx - n.width / 2f;
		}
		/// <summary>Lab switch: LEVY_ROPECENTRE=0 leaves the rope run's side position alone (A/B).</summary>
		internal static readonly bool AgentRopeCentreOn = Environment.GetEnvironmentVariable("LEVY_ROPECENTRE") != "0";

		/// <summary>The rope run came to nothing (a wall, a broken rope): let go, ban the step it was making for, and ask for a new route from here.</summary>
		private void AgentRopeGiveUp()
		{
			Point to = _arPts != null && _arPts.Count > 0 ? _arPts[_arPts.Count - 1] : TileNav.FeetTile(NPC.Bottom);
			_arPts = null; NPC.noGravity = false; AgentFallReset(); AgentRopeAborts++;
			RouteHookGiveUp(to);
		}

		/// <summary>
		/// (agent profile) A hostile on the ground in the next few tiles of the walk, no taller than the body, with head room over the body for a full jump: the walk jumps it, as a player jumps a slime on the road instead of
		/// walking into it (each touch knocked the body back and it walked in again). Only while the body walks somewhere (Follow), never in a fight.
		/// </summary>
		internal bool AgentHopHostile(int dir, Point feet)
		{
			var me = NPC; if (!AgentHopOn) return false; if (_agentHopCd > 0) { _agentHopCd--; return false; }
			float front = dir > 0 ? me.Right.X : me.Left.X;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var t = Main.npc[i];
				if (!t.active || t.friendly || t.townNPC || t.damage <= 0 || t.dontTakeDamage || t.lifeMax <= 5 || t.noTileCollide && t.noGravity) continue;
				if (t.height > 56 || t.Bottom.Y < me.Top.Y + 10f || t.Top.Y > me.Bottom.Y - 2f) continue;   // taller than a jump clears, or not on the body's rows
				float gap = dir > 0 ? t.Left.X - front : front - t.Right.X;
				if (gap < -6f || gap > 44f) continue;
				int clear = 0; for (int k = 1; k <= Abilities.JumpTiles; k++) { if (TileNav.IsSolid(feet.X, feet.Y - 2 - k)) break; clear = k; }
				if (clear < 3) return false;
				_agentHopCd = 20; AgentHops++;
				return true;
			}
			return false;
		}
		private int _agentHopCd; internal static long AgentHops;
		/// <summary>Lab switch: LEVY_AGENTHOP=0 turns the hop over a hostile on the road off (A/B in one build).</summary>
		internal static readonly bool AgentHopOn = Environment.GetEnvironmentVariable("LEVY_AGENTHOP") != "0";

		/// <summary>(agent) The body steers (a held key, a dig's step) to a goal less than a tile ahead whose column is not the ledge column <paramref name="ax"/> and that has a floor: the look-ahead's drop beyond it is not in the way.</summary>
		internal bool AgentShortStep(int ax, int dir)
		{
			var c = AgentCtl; if (c == null || !c.Steer || !c.Goal.HasValue || !AgentShortStepOn) return false;
			Vector2 g = c.Goal.Value; int gx = (int)(g.X / 16f), gy = (int)((g.Y - 1f) / 16f);
			if (gx == ax || !TileNav.IsFloor(gx, gy + 1)) return false;
			float d = (g.X - NPC.Center.X) * dir;
			return d > 0f && d < 20f;
		}
		/// <summary>Lab switch: LEVY_SHORTSTEP=0 keeps the ledge refusal for a dig's step beside a drop (A/B).</summary>
		internal static readonly bool AgentShortStepOn = Environment.GetEnvironmentVariable("LEVY_SHORTSTEP") != "0";

		/// <summary>(agent) The body stands with one edge of its box on the floor and the other over an open hole: the side to step toward to drop into it (0 = none). Only where the route goes down.</summary>
		internal int AgentHoleNudge()
		{
			if (!AgentHoleNudgeOn) return 0;
			var n = NPC; int fy = TileNav.FeetTile(n.Bottom).Y, x0 = (int)(n.position.X / 16f), x1 = (int)((n.position.X + n.width - 1f) / 16f);
			if (x0 >= x1) return 0;
			bool l = TileNav.IsFloor(x0, fy + 1), r = TileNav.IsFloor(x1, fy + 1);
			if (l && !r && !TileNav.HasLava(x1, fy + 1)) return 1;
			if (r && !l && !TileNav.HasLava(x0, fy + 1)) return -1;
			return 0;
		}
		/// <summary>The side a body standing on a lip steps to to fall: +1 when the floor is under its left column only, -1 under its right column only, else 0 (columns as the tile collision counts them).</summary>
		internal int AgentLipSide()
		{
			var n = NPC; int fy = TileNav.FeetTile(n.Bottom).Y, x0 = (int)(n.position.X / 16f), x1 = (int)Math.Ceiling((n.position.X + n.width) / 16f) - 1;
			if (x0 >= x1 || n.velocity.Y < 0f || n.velocity.Y > 2.5f) return 0;
			bool l = TileNav.IsFloor(x0, fy + 1), r = TileNav.IsFloor(x1, fy + 1);
			if (l && !r && !TileNav.HasLava(x1, fy + 1)) return 1;
			if (r && !l && !TileNav.HasLava(x0, fy + 1)) return -1;
			return 0;
		}
		/// <summary>Lab switch: LEVY_DROPLIP=0 aims a body on the lip of a drop by the route's onward direction only (it jittered where the way on is straight down).</summary>
		internal static readonly bool AgentDropLipOn = Environment.GetEnvironmentVariable("LEVY_DROPLIP") != "0";
		/// <summary>Lab switch: LEVY_HOLENUDGE=0 leaves a body perched on a hole's edge where it stands (A/B).</summary>
		internal static readonly bool AgentHoleNudgeOn = Environment.GetEnvironmentVariable("LEVY_HOLENUDGE") != "0";

		// ---------------------------------------------------------------- (agent) a jump straight up whose head room a block at one side overlaps
		private float _leanX = float.NaN, _leanGoalX, _leanGoalY, _leanClearY; private int _leanTicks; private bool _leanUp;
		internal static long AgentLeans;
		/// <summary>Lab switch: LEVY_JUMPLEAN=0 leaves the body under a waypoint overhead whose jump a block at its side refuses (A/B).</summary>
		internal static readonly bool AgentJumpLeanOn = Environment.GetEnvironmentVariable("LEVY_JUMPLEAN") != "0";

		/// <summary>The top (px) of the highest solid tile in the 32 px over the head with the body's left edge at <paramref name="left"/>; NaN when that room is clear (the goal jump's own head room check, at any x).</summary>
		private float HeadroomBlockTop(float left)
		{
			var n = NPC; int h = LevyConstants.Movement.GoalJumpHeadroomPx;
			if (!Collision.SolidCollision(new Vector2(left, n.position.Y - h), n.width, h)) return float.NaN;
			int x0 = (int)(left / 16f), x1 = (int)((left + n.width - 1f) / 16f), y0 = (int)((n.position.Y - h) / 16f), y1 = (int)((n.position.Y - 1f) / 16f);
			for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (TileNav.IsSolid(x, y)) return y * 16f;
			return n.position.Y - h;
		}

		/// <summary>
		/// (agent, decided before the goal-jump check) The route's next waypoint is overhead within the jump, and a block at one side overlaps the 20 px body's head room, so the goal jump is refused every tick (the notch at (3225,406)):
		/// the body steps to the nearest side where the head room is clear (up to 28 px, the goal's side first), jumps from there, and is held at that side until its feet are above the block. Returns the dx to steer by this tick.
		/// </summary>
		internal float AgentJumpLean(bool grounded, bool air, Vector2 goal, float dx, float dy)
		{
			var n = NPC;
			if (!float.IsNaN(_leanX))
			{
				_leanTicks++;
				if (!grounded || n.velocity.Y < 0f) _leanUp = true;
				bool goalMoved = Math.Abs(goal.X - _leanGoalX) > 16f || Math.Abs(goal.Y - _leanGoalY) > 16f;
				bool above = _leanUp && n.Bottom.Y <= _leanClearY + 1f;   // the feet are over the block: the body moves on to the waypoint
				bool landed = _leanUp && grounded && n.velocity.Y == 0f && _leanTicks > 8;
				if (goalMoved || above || landed || air || _leanTicks > 180) { _leanX = float.NaN; return dx; }
				return _leanX - n.Center.X;
			}
			if (air || !grounded || !_pathFromRoute || dy >= -LevyConstants.Movement.JumpUpAbovePx || Math.Abs(dx) > 40f) return dx;
			if ((int)Math.Ceiling(-dy / 16f - 0.25f) > Abilities.JumpTiles) return dx;   // out of the jump's reach anyway
			float top = HeadroomBlockTop(n.position.X);
			if (float.IsNaN(top)) return dx;   // the head room is clear: the goal jump goes as it is
			int pref = _path.Count > 1 ? Math.Sign(_path[1].X - n.Center.X) : Math.Sign(dx); if (pref == 0) pref = n.direction != 0 ? n.direction : 1;
			float best = float.NaN;
			foreach (int sd in new[] { pref, -pref })
			{
				int first = -1, last = -1;
				for (int off = 1; off <= 28; off++)
				{
					float left = n.position.X + sd * off;
					if (Collision.SolidCollision(new Vector2(left, n.position.Y), n.width, n.height - 2)) break;   // the body cannot slide further this way
					int fy = (int)((n.Bottom.Y + 1f) / 16f), x0 = (int)(left / 16f), x1 = (int)((left + n.width - 1f) / 16f); bool floor = false;
					for (int tx = x0; tx <= x1; tx++) if (TileNav.IsFloor(tx, fy)) floor = true;
					bool clear = floor && float.IsNaN(HeadroomBlockTop(left));
					if (clear) { if (first < 0) first = off; last = off; }
					else if (first >= 0) break;
				}
				if (first < 0) continue;
				int aim = Math.Min(last, first + 6);   // a few px into the clear room: the walk stops within a few px of where it aims
				best = n.Center.X + sd * aim;
				break;
			}
			if (float.IsNaN(best)) return dx;
			_leanX = best; _leanGoalX = goal.X; _leanGoalY = goal.Y; _leanClearY = top; _leanTicks = 0; _leanUp = false; AgentLeans++; SwitchHits.Hit("JUMPLEAN");
			return _leanX - n.Center.X;
		}

		/// <summary>Lab switch: LEVY_SINKGUARD=0 lets a body held still sink into the floor (the collision misses it).</summary>
		internal static readonly bool AgentSinkGuardOn = Environment.GetEnvironmentVariable("LEVY_SINKGUARD") != "0";
		/// <summary>
		/// (agent) A body held still (placing or mining from where it stands) whose feet are a few px into a solid tile under it is put back on top of that tile. The tile collision let such a body sink through the floor
		/// a fraction of a px at first and then at full fall speed: seg2-006 sank through its own bridge while it laid the next piece and fell 17 rows down the hole under it.
		/// </summary>
		private void AgentSinkGuard()
		{
			var n = NPC;
			if (n.velocity.Y <= 0f || n.wet || n.noTileCollide) return;
			int row = (int)(n.Bottom.Y / 16f); float top = row * 16f, sink = n.Bottom.Y - top;
			if (sink <= 0f || sink > 10f) return;
			int x0 = (int)(n.position.X / 16f), x1 = (int)((n.position.X + n.width - 1f) / 16f); bool under = false;
			for (int x = x0; x <= x1; x++)
			{
				if (!TileNav.IsSolid(x, row) || TileNav.IsPlatform(x, row)) continue;
				Tile t = Main.tile[x, row]; if (t.IsHalfBlock || t.Slope != SlopeType.Solid) return;   // (a body stands into a slope or a half block's row by design)
				under = true;
			}
			if (!under || Collision.SolidCollision(new Vector2(n.position.X, top - n.height), n.width, n.height - 1)) return;
			n.position.Y = top - n.height; n.velocity.Y = 0f; SwitchHits.Hit("SINKGUARD");
		}
		/// <summary>Lab switch: LEVY_SWIMTAKEOFF=0 lets a swimming body pass a route waypoint from two tiles off, as on land.</summary>
		internal static readonly bool AgentSwimTakeoffOn = Environment.GetEnvironmentVariable("LEVY_SWIMTAKEOFF") != "0";
		/// <summary>Lab switches (agent route following, SoldierNPC.Route.cs): LEVY_TAKEOFF=0 passes a jump's takeoff waypoint from 36 px off, as an ordinary levy does; LEVY_REFEED=0 hands the route's path to the movement code only when the leg's end moves.</summary>
		internal static readonly bool AgentTakeoffOn = Environment.GetEnvironmentVariable("LEVY_TAKEOFF") != "0", AgentRefeedOn = Environment.GetEnvironmentVariable("LEVY_REFEED") != "0";
		/// <summary>Lab switch: LEVY_SWIMJUMP=0 keeps a swimming body from jumping (it only swims up, and a bank over the water's surface stays out of reach).</summary>
		internal static readonly bool AgentSwimJumpOn = Environment.GetEnvironmentVariable("LEVY_SWIMJUMP") != "0";
		/// <summary>
		/// (agent) Swimming with the head out of the water: a player's jump out onto a bank or a ledge over the surface goes from here. An NPC is never "on the ground" while it swims, so the jump the route plans
		/// out of a pool was never made and the body stayed in the water under the ledge (seg3-041's lake; the squad's water pockets).
		/// </summary>
		internal bool AgentSwimJumpOk()
		{
			var n = NPC;
			if (!AgentSwimJumpOn || !n.wet || n.lavaWet || n.honeyWet) return false;
			int cx = (int)(n.Center.X / 16f), head = (int)(n.position.Y / 16f);
			if (TileNav.IsDeepWater(cx, head)) return false;   // the head is still under water: swimming up comes first
			SwitchHits.Hit("SWIMJUMP");
			return true;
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
		internal bool AgentJump(int tiles) => AgentGrounded && TryJump(tiles);

		/// <summary>The body stands on the ground: still, or resting on a slope. World gen slopes cave floors, and a body on a slope keeps a small downward speed, so a test for "vertical speed exactly 0" never holds there: a jump or
		/// an arrival that asked for it never came, and the body looked frozen.</summary>
		/// <summary>The executor's next waypoint (lab traces).</summary>
		internal Vector2? AgentNextWaypoint => _path.Count > 0 ? _path[0] : null;
		internal bool AgentGrounded => NPC.velocity.Y == 0f || (!NPC.noGravity && (NPC.wet ? Math.Abs(NPC.velocity.Y) < 1.5f : NPC.velocity.Y > 0f && NPC.velocity.Y < 2.2f) && Collision.SolidCollision(new Vector2(NPC.position.X, NPC.Bottom.Y), NPC.width, 4));   // (in water a standing body bobs: it stands when the floor is under its feet)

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

		/// <summary>(agent profile) Distance (px) from the body to the route's polyline between waypoints lo..hi (the first segment starts where the route started).</summary>
		internal float AgentRouteOff(System.Collections.Generic.List<Vector2> pts, int lo, int hi, Vector2 me)
		{
			float best = float.MaxValue;
			for (int i = lo; i <= hi && i < pts.Count; i++)
			{
				Vector2 a = i > 0 ? pts[i - 1] : (_rt != null ? TileNav.BottomCentre(_rt.Start.X, _rt.Start.Y) : pts[0]), b = pts[i], ab = b - a;
				float len2 = ab.LengthSquared(), t = len2 > 0f ? MathHelper.Clamp(Vector2.Dot(me - a, ab) / len2, 0f, 1f) : 0f;
				best = Math.Min(best, Vector2.Distance(me, a + ab * t));
			}
			return best;
		}

		/// <summary>(agent profile) The route's next step is down the column ahead (within two columns), and the drop there is one the route search takes: into water, or onto a floor no deeper than the player's safe fall, never onto lava.
		/// The look-ahead's own drop scan stops at 20 rows; the agent's route plans falls to 24, and any fall into water.</summary>
		internal bool AgentRouteDropOk(int ax, int fy)
		{
			if (_path.Count == 0 || _path[0].Y - NPC.Bottom.Y <= 24f || Math.Abs((int)(_path[0].X / 16f) - ax) > 2) return false;
			return AgentDropSafe(ax, fy);
		}

		/// <summary>Lab switch: LEVY_AGENTLEDGE=0 lets Levy's own footwork (a chase, a dodge, a stand-away) walk an agent body off any drop an ordinary levy would take (A/B).</summary>
		internal static bool AgentLedgeOn = Environment.GetEnvironmentVariable("LEVY_AGENTLEDGE") != "0";   // (not readonly: the respawn lab flips it at run time, lab_spawn_switch ledge)
		/// <summary>(agent) The drop down column <paramref name="ax"/> from the feet row is one the agent's route search takes: into water, or onto a floor no deeper than the player's safe fall, never onto lava.
		/// An agent body always takes a player's fall damage, so Levy's own footwork, which judges a drop by an ordinary levy's rules, asks this first (LEVY_AGENTLEDGE).</summary>
		internal bool AgentDropSafe(int ax, int fy)
		{
			int safe = Abilities.AgentSafeFall > 0 ? Abilities.AgentSafeFall : int.MaxValue;
			for (int d = 1; d <= 600 && TileNav.InBounds(ax, fy + d); d++)
			{
				int y = fy + d;
				if (TileNav.HasLava(ax, y)) return false;
				if (TileNav.IsDeepWater(ax, y)) { bool okDrop = d - 1 <= safe || !AgentDropPoolOn || PathSearch.APool(ax, y + 1); if (!okDrop) SwitchHits.Hit("DROPPOOL"); return okDrop; }   // (a drop past the safe fall lands only in a settled pool two rows deep or more, as the route search plans it: squad-159 fell 32 rows into a puddle)
				if (TileNav.IsFloor(ax, y)) return d - 1 <= safe || (Abilities.CanWallClimb && AgentWallCatchOn && PathSearch.SpikeSlideOn && !Abilities.HasWings && PathSearch.SlideSafe(ax, fy, y - 1, safe));   // (wall-climb gear: a drop down a shaft with a wall to slide on; LEVY_SPIKESLIDE)
			}
			return false;
		}
		/// <summary>Lab switch: LEVY_DROPPOOL=0 lets the executor walk off a drop past the safe fall into any deep water (A/B).</summary>
		internal static readonly bool AgentDropPoolOn = Environment.GetEnvironmentVariable("LEVY_DROPPOOL") != "0";

		/// <summary>A player holding a rope has no fall under way: the fall is measured again from where it lets go. The agent's rope holds call this every tick they carry the body (a 30-tile climb down a rope cost 40 life as a fall).</summary>
		internal void AgentFallReset() { _fallStartRow = (int)(NPC.position.Y / 16f); }

		/// <summary>Moves the body (and its dummy) to a world point, feet first, as a teleport does.</summary>
		internal void AgentTeleport(Vector2 bottom)
		{
			NPC.Bottom = bottom; NPC.velocity = Vector2.Zero; NPC.oldPosition = NPC.position;
			_fallImmuneTicks = LevyConstants.Movement.TeleportFallImmunityTicks; _fallStartRow = int.MinValue; // a jump in place is not a fall from where the body was
			RouteReset(); ClearGoal(); _agentGoalKey = long.MinValue;
			AgentCtl?.Trail.Break();   // (agent) a teleport starts the way it came anew (LEVY_BREADCRUMB)
			if (Record != null && Record.Order == SoldierOrder.Hold) Record.HoldPos = NPC.Center;
			NPC.netUpdate = true;
			SyncDummyTransform();
		}
	}
}
