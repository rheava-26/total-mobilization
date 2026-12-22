using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common;
using Levy.Common.Dialogue;
using Levy.Common.Movement;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Targeting;
using Levy.Common.Util;
using Levy.Common.Weapons;
using Levy.Content.TileEntities;
using AgentOverlap = Levy.Common.Agents.Body.AgentOverlap;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// The brain: a state machine that runs every <see cref="LevyConstants.ThinkIntervalTicks"/> ticks on the server and only
	/// DECIDES. It writes State, StateTimer, TargetIndex, HasMoveGoal/MoveGoal, WantsToFallThrough, HoldPosition and (for
	/// resupply only) UsingSidearm. Movement walks to MoveGoal; Combat fires at TargetIndex.
	/// Priority per think: Dead/Desert → Routed → Flee → Engage → Resupply → order state (ReturnHome / Follow / Haul / Patrol / Idle).
	/// Shaken and Routed are owned by the Fear agent: the brain never writes State while either is set. Routed is a FIGHTING
	/// retreat: it backs away from the nearest threat (toward home / the commander when that lies on the safe side), keeps a
	/// target and keeps firing at it (Combat applies the accuracy penalty). Shaken engages like Engage and never hauls.
	/// Ranged soldiers keep a standoff from every hostile (see RangedGoal): they hold in range, step away from anything that
	/// closes inside it, and never walk toward a target they can already shoot.
	/// </summary>
	public partial class SoldierNPC
	{
		// ---- brain scratch (private; allocation-free after construction) ----
		private readonly List<Item> _carried = new();
		private readonly int[] _haulRefusedType = new int[LevyConstants.HaulRefusedMemory];
		private readonly int[] _haulRefusedTick = new int[LevyConstants.HaulRefusedMemory];
		private SoldierState _lastSeenState = SoldierState.Idle;
		private int _thinkCount;
		private int _lastEngageBarkTick = -100000;
		private int _lastTeleportTick = -100000;
		private bool _outOfAmmoBarked;
		private bool _lastHoldFire;
		private int _idleNextDecisionTick;
		private Vector2 _idleAnchor;
		private bool _idleAnchorSet;
		private int _patrolLeg;
		private int _patrolPauseUntil;
		private ArmoryTE _resupplyArmory;
		private int _resupplyFailTick = -100000;
		private int _resupplySearchTick = -100000;
		private int _resupplyWaitUntil;
		private int _manaLowSinceTick = -1;
		private int _topUpTick = -100000;
		private int _haulTargetItem = -1;
		private int _haulCooldownUntil;
		private int _haulStartedTick;
		private int _commanderLookupTick = -100000;
		// ---- spawn grace / melee caution ----
		/// <summary>No advancing on anything before this game tick (set when the body is bound).</summary>
		private int _spawnGraceUntil;
		/// <summary>Nearest hostile (hitbox distance) a melee soldier will not charge (boss / lethal contact damage); -1 none. Only scanned for melee weapons.</summary>
		private int _dangerIdx = -1;
		private float _dangerTiles = float.MaxValue;
		// ---- engage scratch (standoff / reachability) ----
		private enum EngageMode : byte { None, Hold, Retreat, Approach }
		private EngageMode _engMode;
		/// <summary>The goal is an approach toward a target (not a kite step): Movement may path to it around gaps and walls.</summary>
		private bool _engPathOk;
		private int _threatIdx = -1;
		private float _threatTiles = float.MaxValue;
		private int _retreatDir;
		// Targets this body found unreachable, each ignored until its own tick (a small ring, see LevyConstants.Targeting.UnreachableMemorySlots: with a single slot two unreachable enemies
		// trade places on every think and each swap re-runs the whole firing-spot search). Use MarkUnreachable / IsUnreachable / UnreachableNow.
		private readonly int[] _unreachSlot = new int[LevyConstants.Targeting.UnreachableMemorySlots];
		private readonly int[] _unreachSlotUntil = new int[LevyConstants.Targeting.UnreachableMemorySlots];
		private readonly int[] _unreachScratch = new int[LevyConstants.Targeting.UnreachableMemorySlots];
		// ---- per-tick cost governors (see LevyConstants.Targeting: acquisition pacing and the army-wide path-probe budget) ----
		/// <summary>Earliest tick this body may run its next idle acquisition scan (0 = at once). A body that just lost its target or was hurt scans regardless.</summary>
		private int _acquireNextTick;
		/// <summary>Distance (tiles) to the nearest hostile as of this think's world scan (float.MaxValue when none).</summary>
		private float _nearestHostileTiles = float.MaxValue;
		/// <summary>Earliest tick a beam-firing swordsman holding a target looks for a nearer one.</summary>
		private int _nearerNextTick;
		/// <summary>The firing-spot search was told "not this tick" (the army's path-probe budget was spent): the target is neither reachable nor unreachable yet, so it must not be written off.</summary>
		private bool _spotDeferred;
		/// <summary>Focus Attack: this think's engagement is against the bare focus position (Combat fires at it). Reset at the start of every think.</summary>
		private bool _focusBare;
		/// <summary>The bare focus position found no route / firing line: leave it alone until this tick.</summary>
		private int _focusBareUnreachUntil;
		private int _spotTarget = -1, _spotTick = -100000;
		private bool _spotValid;
		private Vector2 _spot;
		private readonly List<Vector2> _probePath = new();
		// ---- tactical positioning (high ground + dispersion) ----
		/// <summary>Heading for a better firing spot (a ledge / platform / higher ground) picked by <see cref="TryPerch"/>.</summary>
		private bool _perchActive;
		private Vector2 _perchGoal;
		private int _perchTarget = -1, _perchStartTick;
		/// <summary>The active perch is reached on gear (extra jumps / wings / rocket boots through the aerial system), not by a ground path.</summary>
		private bool _perchAir;
		/// <summary>Earliest tick of the next perch evaluation; -1 until the first one is staggered per soldier.</summary>
		private int _perchNextTick = -1;
		private int _nudgeNextTick;
		// Perches a path search could not reach (feet tiles, each until its own tick), so the next search tries the next best spot instead of failing the same one again.
		// The memory belongs to one patch of ground: it is dropped once the soldier has moved well away from where it was recorded (see PrepareBadPerches).
		private readonly Point[] _perchBadTile = new Point[LevyConstants.Movement.PerchBadMemory];
		private readonly int[] _perchBadUntil = new int[LevyConstants.Movement.PerchBadMemory];
		private int _perchBadAnchorX = int.MinValue;
		// ---- engaging from cover (in reach, no firing line) ----
		/// <summary>Tick the line to the current target was first seen blocked while in reach; -1 while there is a line (or no target).</summary>
		private int _noLosSinceTick = -1, _noLosTarget = -1;
		/// <summary>Earliest tick of the next firing-angle search.</summary>
		private int _coverNextTick;
		// ---- mimics ----
		/// <summary>Nearest still-disguised mimic (hitbox-nearest point) from the last NPC scan; spots near it are never chosen.</summary>
		private bool _mimicNearValid;
		private Vector2 _mimicNearPos;
		/// <summary>Crowding read from the last NPC scan: which way to step (+ right / - left, weighted), how many friends, nearest gap in tiles.</summary>
		private float _crowdAway, _crowdNearestTiles = float.MaxValue;
		private int _crowdCount;
		// scratch shared by every soldier (the brain runs on one thread): friends near the search and the best-scoring candidate spots
		private static readonly Vector2[] _friendPos = new Vector2[LevyConstants.PerchFriendCap];
		private static int _friendN;
		/// <summary>From the last <see cref="GatherFriends"/>: friends mid gear-climb, and friends standing clearly higher than this soldier.</summary>
		private static int _friendClimbers, _friendHigher;
		private static readonly Vector2[] _candPos = new Vector2[Math.Max(Math.Max(LevyConstants.CoverCandidates, LevyConstants.Movement.OverheadPerchCandidates), Math.Max(LevyConstants.PerchCandidates, LevyConstants.EngageSpotCandidates))];
		private static readonly float[] _candScore = new float[Math.Max(Math.Max(LevyConstants.CoverCandidates, LevyConstants.Movement.OverheadPerchCandidates), Math.Max(LevyConstants.PerchCandidates, LevyConstants.EngageSpotCandidates))];
		private static int _candN;
		private const int HashMulX = 73856093, HashMulY = 19349663, HashMulId = 83492791;
		private const uint HashMix = 1274126177u;
		private const float SlotSaltAltitude = 0.37f, SlotSaltPhase = 0.71f, SlotSaltMelee = 0.13f, SlotSaltClimb = 0.29f, SlotSaltFly = 0.83f;
		// ---- search & destroy ----
		private bool _searchAnchorSet;
		private Vector2 _searchAnchor;
		private int _searchDir;
		private Vector2 _searchGoal;
		private int _searchGoalTick, _searchPauseUntil;
		private const float SlotSaltSearch = 0.53f;
		// ---- idle line (evenly spaced, deterministic slots) ----
		private const float SlotSaltIdle = 0.47f;
		private float _idleSlotX; private bool _idleSlotCompressed; private int _idleSlotTick = -100000, _idleSlotRetryTick;
		// ---- free rein (shares the search fields; these two are its own) ----
		private int _freeLegs, _freeScoutOffUntil;
		// ---- aerial engagement (brain -> Movement) ----
		/// <summary>The brain wants the body held at <see cref="AltitudeBottomY"/> (world Y of the feet) while it fights. Cleared at the top of every think.</summary>
		public bool WantsAltitude;
		public float AltitudeBottomY;
		private bool _altHeld;
		private WeaponProfile _brainMainProfile;
		private int _brainMainProfileType = -1;
		private int _brainMainProfilePrefix = -1;

		// =====================================================================================================
		// Contract entry points
		// =====================================================================================================

		partial void Brain_OnBound()
		{
			ResetBrainScratch();
			_spawnGraceUntil = (int)Main.GameUpdateCount + LevyConstants.SpawnGraceTicks; // a body that just appeared never charges at once
			_lastHoldFire = Record.HoldFire;
			if (IsMilitia)
			{
				State = SoldierState.SearchDestroy;
				DialogueSystem.Bark(this, DialogueTrigger.MUSTER, MakeContext());
			}
			else
			{
				switch (Record.Order)
				{
					case SoldierOrder.Follow: State = SoldierState.Follow; break;
					case SoldierOrder.Hold: HoldPosition = true; State = SoldierState.Idle; break;
					case SoldierOrder.HoldBanners: HoldPosition = true; State = SoldierState.Idle; break;
					case SoldierOrder.Work: HoldPosition = true; State = SoldierState.Idle; break;
					case SoldierOrder.Patrol: State = SoldierState.Patrol; break;
					case SoldierOrder.ReturnToBarracks: State = SoldierState.ReturnHome; break;
					case SoldierOrder.SearchDestroy: State = SoldierState.SearchDestroy; break;
					case SoldierOrder.FreeRein: State = SoldierState.FreeRein; break;
					case SoldierOrder.Regroup: State = EffOrder == SoldierOrder.FreeRein ? SoldierState.FreeRein : SoldierState.SearchDestroy; break;
					default: State = SoldierState.Idle; break;
				}
			}
			_lastSeenState = State;
			StateTimer = 0;
			TargetIndex = -1;
			HasMoveGoal = false; WantsToFallThrough = false;
		}

		partial void Brain_OnOrder(SoldierOrder order)
		{
			Sit_Stop(); // an order from the commander puts a seated levy on its feet
			Leisure_Stop(); // and ends a pastime
			_lzNextAt = 0;
			TargetIndex = -1;
			_acquireNextTick = 0; // a new order from the commander is acted on at the next think, not after the idle-scan pacing
			HasMoveGoal = false; WantsToFallThrough = false;
			_haulTargetItem = -1;
			_idleAnchorSet = false;
			_searchAnchorSet = false; _searchDir = 0; _searchPauseUntil = 0; // any new order (or a re-entry from fear) restarts the sweep
			_freeLegs = 0; _freeScoutOffUntil = 0;
			// Fear owns Shaken/Routed and the roster owns Desert/Dead: the order is recorded (core) and takes effect when they let go.
			if (State == SoldierState.Shaken || State == SoldierState.Routed || State == SoldierState.Desert || State == SoldierState.Dead) return;
			if (IsMilitia)
			{
				// Militia only ever stand down; every other order keeps them hunting around their settlement.
				SetState(order == SoldierOrder.ReturnToBarracks ? SoldierState.ReturnHome : SoldierState.SearchDestroy);
				_lastSeenState = State;
				return;
			}
			switch (order)
			{
				case SoldierOrder.Follow: HoldPosition = false; SetState(SoldierState.Follow); break;
				case SoldierOrder.Hold: HoldPosition = true; SetState(SoldierState.Idle); break;
				case SoldierOrder.HoldBanners: HoldPosition = true; Record.HoldPos = NPC.Center; _bnHasPost = false; SetState(SoldierState.Idle); break; // walks to its banner stand from the next think (SoldierNPC.Banner.cs); with no banner this is Hold
				case SoldierOrder.Patrol: HoldPosition = false; _patrolLeg = 0; _patrolPauseUntil = 0; SetState(SoldierState.Patrol); break;
				case SoldierOrder.ReturnToBarracks: HoldPosition = false; SetState(SoldierState.ReturnHome); break;
				case SoldierOrder.SearchDestroy: HoldPosition = false; SetState(SoldierState.SearchDestroy); break;
				case SoldierOrder.FreeRein: HoldPosition = false; SetState(SoldierState.FreeRein); break;
				case SoldierOrder.Work: HoldPosition = true; Record.HoldPos = NPC.Center; SetState(SoldierState.Idle); break; // works its claim from the next think (Common/Work)
				case SoldierOrder.Regroup: HoldPosition = false; SetState(EffOrder == SoldierOrder.FreeRein ? SoldierState.FreeRein : SoldierState.SearchDestroy); break;
			}
			_lastSeenState = State;
		}

		partial void Brain_Think() { long pt = global::Levy.Common.Util.LevyProf.Begin(); try { Brain_ThinkBody(); } finally { global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Brain, pt); } }
		private void Brain_ThinkBody()
		{
			if (Record == null || !NPC.active) return;
			_altHeld &= WantsAltitude; // the exit latch only carries over a think that was actually aloft
			WantsAltitude = false; // re-asserted below by TryEngage when there is still an airborne target worth climbing to
			int now = (int)Main.GameUpdateCount;
			SoldierState prevState = State; int prevTarget = TargetIndex;
			_thinkCount++; WhyB = Why.BUnk;
			_focusBare = false; // re-asserted by TryEngage when this think engages the bare focus position
			RefreshCommanderIndex(now);

			// Another module (Fear, Roster, Settlement) changed the state since the last think: restart the state clock.
			if (State != _lastSeenState) { StateTimer = 0; _lastSeenState = State; }
			else StateTimer += LevyConstants.ThinkIntervalTicks;

			// Hold-fire edge: drop the target and say so.
			if (Record.HoldFire && !_lastHoldFire) { TargetIndex = -1; DialogueSystem.Bark(this, DialogueTrigger.HOLD_FIRE, MakeContext()); }
			if (!Record.HoldFire && _lastHoldFire) _acquireNextTick = 0; // fire resumed: look for a target at once
			_lastHoldFire = Record.HoldFire;

			HangWatch.Brain(NPC.whoAmI, 2); // diagnostic breadcrumbs (see HangWatch): which soldier's brain is where
			OvBeginThink(); int ov = AgentOverlap.COther; // (agent) the census of who decides for an agent body while its agent leads (lab only; Common/Agents/Body/AgentOverlap.cs)
			ScanNpcs(out int fleeIdx, out float nearestHostileTiles);
			HangWatch.Brain(NPC.whoAmI, 3);
			Sit_Guard(now, fleeIdx, nearestHostileTiles); // a seated levy stands for a fight, a threat, a talk or an order (SoldierNPC.Sit.cs)
			Leisure_Guard(now, fleeIdx, nearestHostileTiles); // and a free-roaming levy drops its pastime for the same (SoldierNPC.Leisure.cs)
			if (RegroupSnapBack(now)) { _lastSeenState = State; return; } // Regroup & Engage: in a boss fight, a levy that is not on the boss hops back beside the commander (SoldierNPC.Regroup.cs)

			switch (State)
			{
				case SoldierState.Dead:
					break;
				case SoldierState.Desert:
					WhyB = Why.BFlee; ThinkDesert();
					break;
				case SoldierState.Routed:
					WhyB = Why.BRouted;
					if (AgentRoutLeads(now, nearestHostileTiles)) ov = AgentOverlap.CRoutLed;   // (agent) the agent's action leads a routed body; it keeps firing at its target (AGENTROUT, SoldierNPC.Agent.cs)
					else { ov = AgentOverlap.CRouted; ThinkRouted(nearestHostileTiles, now); }
					break;
				default:
					// Shaken is driven here too: it engages like Engage (Combat applies the penalties) and never hauls.
					if (Hostile) HostileThinkBody(now, fleeIdx, nearestHostileTiles); // HOSTILE SEAM: the band decides (SoldierNPC.Hostile.cs)
					else if (MutinySystem.IsMutinous(Record)) ThinkMutiny(now); // Wage Mutiny: no orders, no enemies, only the back pay
					else if (fleeIdx >= 0 && !(AgentOverlap.Flee && AgentLeads && OvGave("AGENTFLEE"))) { WhyB = Why.BFlee; ov = AgentOverlap.CFlee; ThinkFlee(fleeIdx); }   // (agent) an agent body whose agent leads it is not run off by Levy's flee (AGENTFLEE)
					else if (Autonomy_FallBack(now, nearestHostileTiles)) { WhyB = Why.BFallBack; ov = AgentOverlap.CFallBack; } // Autonomous levy below the fall-back threshold: retreat and heal
					else if (ThinkTalk(now)) { WhyB = Why.BTalk; } // a player has the chat window open (or called this soldier over): walk to them and hold, keep shooting
					else if (now < _spawnGraceUntil) { WhyB = Why.BGrace; ov = AgentOverlap.CGrace; ThinkSpawnGrace(); }
					else if (TryEngage(now))
					{
						Chatter_Note(true, now);
						ov = AgentOverlap.CEngage;
						if (_lzMode != 0) Leisure_StopAt(now, true); // a fight ends a pastime in the same think it starts
						// Return / a map order outrank a fight: the body keeps walking its order and shoots what is in reach on the way (State stays Engage so the weapon fires)
						if (MarchingOrder) MarchWhileEngaged(now, nearestHostileTiles);
						else if (AgentMarching) { AgentMarches++; ov = AgentOverlap.CMarch; SwitchHits.Hit("AGENTMARCH"); MarchWhileEngaged(now, nearestHostileTiles, agent: true); }   // (agent) an action walking the body somewhere outranks the fight's footwork; the weapon still fires (SoldierNPC.Agent.cs)
						else if (AgentHolding) { ov = AgentOverlap.CHold; AgentOverlap.Hit("AGENTSTILL"); MarchWhileEngaged(now, nearestHostileTiles, agent: true); }   // (agent) an action holding the body still (mining, placing, crafting) outranks the fight's footwork too; the weapon still fires (AGENTSTILL)
					}
					else
					{
						// resupply outranks the unarmed fallback (a dry soldier heads for the armory); a soldier with nothing to fight with stays out of it
						Chatter_Note(false, now);
						WhyB = CanFight(now) ? Why.BNoTarget : Why.BCantFight;
						if (TryResupply(now)) { WhyB = Why.BResupply; ov = AgentOverlap.CResupply; }
						else if (ThinkUnarmed(now)) { WhyB = Why.BUnarmed; ov = AgentOverlap.CUnarmed; }
						else if (Sit_Think(now, nearestHostileTiles)) { } // calm and idle: sit on a seat nearby and chat
						else if (Leisure_Think(now, nearestHostileTiles)) { } // calm on Free Rein: a pastime near home (kite, campfire, keg, bed)
						else { Chatter_Think(now, nearestHostileTiles); ThinkOrder(now, nearestHostileTiles); ov = AgentOverlap.COrder; } // a calm standing levy murmurs to a comrade now and then
					}
					break;
			}
			OvThink(ov);

			if (State != SoldierState.Dead && State != SoldierState.Desert)
			{
				bool hg = HasMoveGoal; Vector2 mg = MoveGoal; // (agent) the census counts the thinks each of these rewrote the goal of an agent body whose agent leads it (lab only)
				ApplyBodyguard(now); OvPost(ref hg, ref mg, AgentOverlap.CBodyguard);
				ApplyFightZone(now); OvPost(ref hg, ref mg, AgentOverlap.COther);
				ApplyBlastAvoid(now); OvPost(ref hg, ref mg, AgentOverlap.CBlast);
				ApplyArenaBox(now); OvPost(ref hg, ref mg, AgentOverlap.CArena);
			} // a boss's target draws it away from the army (SoldierNPC.Bodyguard.cs), inside the fight zone; out of a telegraphed blast before anything (SoldierNPC.Blast.cs)
			HangWatch.Brain(-1, 0); // this think finished (a stall after this point is not in the brain)
			if (!NPC.active) return; // despawned this think
			if (State != prevState) StateTimer = 0;
			_lastSeenState = State;
			if (State != prevState || TargetIndex != prevTarget) NPC.netUpdate = true;
		}

		/// <summary>Drops everything the soldier was hauling at its feet (death, dismissal, desertion). Server only.</summary>
		public void DropCarriedItems()
		{
			if (_carried.Count == 0) return;
			DropCarried(NPC.Center);
		}

		// =====================================================================================================
		// Shared helpers
		// =====================================================================================================

		private void ResetBrainScratch()
		{
			_carried.Clear();
			for (int i = 0; i < _haulRefusedType.Length; i++) { _haulRefusedType[i] = -1; _haulRefusedTick[i] = -100000; }
			_thinkCount = 0; _outOfAmmoBarked = false; _idleAnchorSet = false; _idleNextDecisionTick = 0;
			_patrolLeg = 0; _patrolPauseUntil = 0;
			_resupplyArmory = null; _resupplyFailTick = -100000; _resupplySearchTick = -100000; _resupplyWaitUntil = 0;
			_manaLowSinceTick = -1; _topUpTick = -100000;
			_haulTargetItem = -1; _haulCooldownUntil = 0; _haulStartedTick = 0;
			_lastTeleportTick = -100000; _lastEngageBarkTick = -100000; _commanderLookupTick = -100000;
			_engMode = EngageMode.None; _engPathOk = false; _threatIdx = -1; _threatTiles = float.MaxValue; _retreatDir = 0;
			for (int k = 0; k < _unreachSlot.Length; k++) { _unreachSlot[k] = -1; _unreachSlotUntil[k] = 0; }
			_acquireNextTick = 0; _nearerNextTick = 0; _spotDeferred = false; _searchDeferrals = 0;
			_spotTarget = -1; _spotTick = -100000; _spotValid = false;
			WantsAltitude = false; _altHeld = false;
			_perchActive = false; _perchTarget = -1; _perchNextTick = -1; _nudgeNextTick = 0;
			ForgetBadPerches();
			_noLosSinceTick = -1; _noLosTarget = -1; _coverNextTick = 0; _mimicNearValid = false;
			_crowdAway = 0f; _crowdCount = 0; _crowdNearestTiles = float.MaxValue;
			_searchAnchorSet = false; _searchDir = 0; _searchGoalTick = 0; _searchPauseUntil = 0;
			_freeLegs = 0; _freeScoutOffUntil = 0;
			_dangerIdx = -1; _dangerTiles = float.MaxValue;
		}

		/// <summary>Spread Out multiplier on every dispersion spacing (1 when off).</summary>
		private float SpreadMult => Record == null ? 1f : Record.SpreadOut ? LevyConstants.SpreadOutMult : Record.CloseUp ? LevyConstants.CloseUpMult : 1f;

		/// <summary>How far from the commander a Follow soldier may be dragged by a target (tiles). Close up shortens it so the squad fights near the commander.</summary>
		private int FollowChaseLimitTiles => Record != null && Record.CloseUp ? LevyConstants.CloseUpChaseLimit : LevyConstants.FollowChaseLimit;

		/// <summary>A commander who relogged gets a new player index; re-resolve the name once a second while the index is stale.</summary>
		private void RefreshCommanderIndex(int now)
		{
			if (!IsRegular || string.IsNullOrEmpty(Record.CommanderName) || Commander != null) return;
			if (now - _commanderLookupTick < 60) return;
			_commanderLookupTick = now;
			Record.CommanderIndex = LevyUtil.FindPlayerByName(Record.CommanderName);
		}

		/// <summary>Writes State unless the Fear agent owns the current label (Shaken, Routed): only Fear moves out of those.</summary>
		private void SetState(SoldierState s)
		{
			if (State == s) return;
			if (State == SoldierState.Routed || State == SoldierState.Shaken) return;
			State = s;
			StateTimer = 0;
			if (s != SoldierState.Idle) _idleAnchorSet = false;
			if (s != SoldierState.Haul) _haulTargetItem = -1;
			if (s != SoldierState.Resupply) { _resupplyArmory = null; _resupplyWaitUntil = 0; }
		}

		private void SetGoal(Vector2 goal)
		{
			HasMoveGoal = true; MoveGoal = goal;
			WantsToFallThrough = goal.Y > NPC.Bottom.Y + LevyConstants.FallThroughBelowTiles * LevyConstants.TilePx;
		}

		private void ClearGoal() { HasMoveGoal = false; WantsToFallThrough = false; }

		private DialogueContext MakeContext()
		{
			var home = Home;
			return new DialogueContext { Player = Commander?.name ?? "", Town = home != null ? SettlementSystem.Instance.TownName(home) : "" };
		}

		private static bool ValidNpc(int idx) => idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active;

		// =====================================================================================================
		// Per-tick cost governors. They bound how often one body re-runs a whole-world scan or a path search and how many path
		// searches the whole army may start in one tick; nothing here limits what the army fields or how hard it hits.
		// =====================================================================================================

		/// <summary>Ignore NPC <paramref name="idx"/> as a target until tick <paramref name="until"/> (it was found unreachable).</summary>
		private void MarkUnreachable(int idx, int until)
		{
			if (idx < 0) return;
			int slot = -1, soonest = 0;
			for (int k = 0; k < _unreachSlot.Length; k++)
			{
				if (_unreachSlot[k] == idx) { slot = k; break; }
				if (_unreachSlotUntil[k] < _unreachSlotUntil[soonest]) soonest = k;
			}
			if (slot < 0) slot = soonest; // the entry that runs out first (an expired one wins) makes room
			_unreachSlot[slot] = idx; _unreachSlotUntil[slot] = until;
		}

		/// <summary>True while NPC <paramref name="idx"/> is remembered as unreachable.</summary>
		private bool IsUnreachable(int idx, int now)
		{
			if (idx < 0) return false;
			for (int k = 0; k < _unreachSlot.Length; k++)
				if (_unreachSlot[k] == idx && now < _unreachSlotUntil[k]) return true;
			return false;
		}

		/// <summary>The NPC indices currently remembered as unreachable, for the pick functions to skip (a view over a per-body scratch array: use it at once).</summary>
		private ReadOnlySpan<int> UnreachableNow(int now)
		{
			int n = 0;
			for (int k = 0; k < _unreachSlot.Length; k++)
				if (now < _unreachSlotUntil[k]) _unreachScratch[n++] = _unreachSlot[k];
			return new ReadOnlySpan<int>(_unreachScratch, 0, n);
		}

		/// <summary>
		/// Ticks added to a scan interval for this body: 0, 1 or 2 whole thinks chosen from its NPC index, so bodies that were deployed (or given an order) on the same tick drift apart
		/// instead of all scanning on the same tick forever.
		/// </summary>
		private int ScanSpreadTicks() => NPC.whoAmI / LevyConstants.ThinkIntervalTicks % LevyConstants.Targeting.AcquireScanSpreadThinks * LevyConstants.ThinkIntervalTicks;

		/// <summary>
		/// Whether this think may run a full acquisition scan. A body that just lost a live target (<paramref name="lost"/>: it died or left reach), was hurt in the last think or has a
		/// hostile within <see cref="LevyConstants.Targeting.AcquireProximityTiles"/> scans at once, so a fight never goes quiet and a close threat is never ignored; a body that is merely looking
		/// around for something to shoot scans at most every <see cref="LevyConstants.Targeting.AcquireScanIntervalTicks"/>
		/// (plus its own spread), so a big army does not sweep every enemy slot on every think. Calling it with a "yes" answer books the next scan.
		/// </summary>
		private bool AcquireScanDue(int now, bool lost)
		{
			if (!lost && TicksSinceDamaged > LevyConstants.ThinkIntervalTicks && _nearestHostileTiles >= LevyConstants.Targeting.AcquireProximityTiles && now < _acquireNextTick) return false;
			_acquireNextTick = now + LevyConstants.Targeting.AcquireScanIntervalTicks + ScanSpreadTicks();
			return true;
		}

		private static uint _searchStamp;
		private static long _searchSpentTicks;
		private static readonly long SearchBudgetTicks = LevyConstants.Targeting.PathSearchBudgetMicros * System.Diagnostics.Stopwatch.Frequency / 1_000_000L;

		/// <summary>
		/// True while the army may still START a position search (firing spot, perch, cover angle, patrol leg) this tick: the time the tick's searches have already taken is under
		/// <see cref="LevyConstants.Targeting.PathSearchBudgetMicros"/>. One failed path search can burn its whole node budget (milliseconds), so searches that every soldier wants on the same
		/// tick (a fight starting, a target switching) are spread over the next thinks instead of landing on one tick. A search that has started always finishes, so the cost of one tick is
		/// bounded by the budget plus one search. The brain is single threaded; the account is shared by every body.
		/// </summary>
		private static bool SearchesAvailable()
		{
			uint stamp = Main.GameUpdateCount + 1u;
			return _searchStamp != stamp || _searchSpentTicks < SearchBudgetTicks;
		}

		/// <summary>How many thinks in a row this body has been told "not this tick" for a position search.</summary>
		private int _searchDeferrals;

		private static uint _forcedStamp;

		/// <summary>
		/// Whether this body may start a position search now: while the army's account for the tick is open, or - for a body that has been put off <see cref="LevyConstants.Targeting.SearchMaxDeferrals"/>
		/// thinks in a row, so a late NPC index never starves behind early ones - through a single "starved" lane that lets ONE such search per tick through whatever the account says (letting
		/// every starved body through at once would just rebuild the stampede). Call it only when the search would otherwise run; a "no" is counted.
		/// </summary>
		private bool SearchMayStart()
		{
			if (SearchesAvailable()) { _searchDeferrals = 0; return true; }
			if (_searchDeferrals >= LevyConstants.Targeting.SearchMaxDeferrals)
			{
				uint stamp = Main.GameUpdateCount + 1u;
				if (_forcedStamp != stamp) { _forcedStamp = stamp; _searchDeferrals = 0; return true; }
			}
			_searchDeferrals++;
			return false;
		}

		/// <summary>Charges a finished search (a <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> span) against this tick's account.</summary>
		private static void ChargeSearch(long ticks)
		{
			uint stamp = Main.GameUpdateCount + 1u;
			if (_searchStamp != stamp) { _searchStamp = stamp; _searchSpentTicks = 0; }
			_searchSpentTicks += ticks;
		}

		/// <summary>One pass over the NPC array: the nearest flee-list NPC inside the flee scan and the nearest hostile distance.</summary>
		private void ScanNpcs(out int fleeIdx, out float nearestHostileTiles)
		{
			fleeIdx = -1; float fleeBest = float.MaxValue; float hostileBest = float.MaxValue;
			Vector2 c = NPC.Center;
			float tileSq = LevyConstants.TilePx * LevyConstants.TilePx;
			_crowdAway = 0f; _crowdCount = 0; _crowdNearestTiles = float.MaxValue;
			float crowdReach = LevyConstants.DispersionMinGapTiles * SpreadMult + LevyConstants.DispersionVerticalTiles;
			float crowdSq = crowdReach * crowdReach * tileSq;
			float fleeScanSq = LevyConstants.FleeScanTiles * LevyConstants.FleeScanTiles * tileSq;
			// threat = nearest enemy that matters (hitbox distance, so a wide boss counts from its edge); prefilter on the centre distance
			float threatBest = LevyConstants.ThreatScanTiles * LevyConstants.ThreatScanTiles * tileSq; int threatIdx = -1;
			float threatPrefilterSq = (LevyConstants.ThreatScanTiles + 30f) * (LevyConstants.ThreatScanTiles + 30f) * tileSq;
			// a melee soldier also tracks the nearest hostile it will not charge (boss / lethal contact damage)
			bool meleeCare = PositionsAsMelee; // a beam-firing swordsman positions like a gunner
			float dangerBest = LevyConstants.ThreatScanTiles * LevyConstants.ThreatScanTiles * tileSq; int dangerIdx = -1;
			float mimicBest = float.MaxValue; _mimicNearValid = false;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var n = Main.npc[i];
				if (!n.active || i == NPC.whoAmI) continue;
				float dsq = Vector2.DistanceSquared(c, n.Center);
				if (n.friendly != Hostile) // own side: friendly NPCs for a levy, every non-friendly NPC for a hostile body (HOSTILE SEAM)
				{
					// Our own side (comrades, town NPCs, pets) is never a flee target, a hostile, a threat, a danger or a mimic: only crowding reads it. Skipping the rest here saves most of the
					// per-slot work for the army's own bodies, which fill a large part of the NPC array in a big muster.
					if (dsq < crowdSq && n.type == NPC.type && n.ModNPC is SoldierNPC mate && mate.State != SoldierState.Dead) AccumulateCrowd(n);
					continue;
				}
				if (dsq < fleeScanSq && dsq < fleeBest && SoldierTargeting.IsFleeTarget(n)) { fleeBest = dsq; fleeIdx = i; }
				if (dsq < hostileBest && LevyUtil.IsHostileTarget(n)) hostileBest = dsq;
				if (dsq < crowdSq && n.type == NPC.type && n.ModNPC is SoldierNPC friend && friend.State != SoldierState.Dead) AccumulateCrowd(n);
				if (dsq < threatPrefilterSq)
				{
					Vector2 nearPt = n.Hitbox.ClosestPointInRect(c);
					float hsq = Vector2.DistanceSquared(c, nearPt);
					bool mimic = IsMimicNpc(n);
					if (mimic && IsDisguisedMimicNpc(n) && hsq < mimicBest) { mimicBest = hsq; _mimicNearPos = nearPt; _mimicNearValid = true; }
					bool wantsThreat = hsq < threatBest, wantsDanger = meleeCare && hsq < dangerBest;
					// a sleeping mimic is never a target, but it is the most dangerous thing on the map to stand next to: it counts as a threat
					if ((wantsThreat || wantsDanger) && (mimic || !SoldierTargeting.IsNeverTarget(n)))
					{
						if (wantsThreat) { threatBest = hsq; threatIdx = i; }
						if (wantsDanger && IsMeleeLethal(n)) { dangerBest = hsq; dangerIdx = i; }
					}
				}
			}
			_dangerIdx = dangerIdx;
			_dangerTiles = dangerIdx < 0 ? float.MaxValue : MathF.Sqrt(dangerBest) / LevyConstants.TilePx;
			_threatIdx = threatIdx;
			_threatTiles = threatIdx < 0 ? float.MaxValue : MathF.Sqrt(threatBest) / LevyConstants.TilePx;
			nearestHostileTiles = hostileBest == float.MaxValue ? float.MaxValue : MathF.Sqrt(hostileBest) / LevyConstants.TilePx;
			_nearestHostileTiles = nearestHostileTiles; // read by AcquireScanDue: something this close is looked at on the very next think
		}

		/// <summary>The state the standing order asks for right now (no fear, no target, nothing to haul).</summary>
		private SoldierState OrderState()
		{
			if (IsMilitia)
			{
				// Stand-down is signalled by the settlement writing State = ReturnHome directly (and Mobilized = false); honour
				// both so a body on its way home is never turned back out to hunt. Re-mobilizing writes Idle, which lands on SearchDestroy.
				var home = Home;
				bool standingDown = State == SoldierState.ReturnHome || Record.Order == SoldierOrder.ReturnToBarracks || home == null || !home.Mobilized;
				return standingDown ? SoldierState.ReturnHome : SoldierState.SearchDestroy;
			}
			switch (Record.Order)
			{
				case SoldierOrder.Follow:
				{
					var cmd = Commander;
					if (cmd != null && !cmd.dead) return SoldierState.Follow;
					if (cmd != null && EnemyTargeting.LostFightHolds(NPC.Center)) return SoldierState.Follow; // a lost fight goes on: rally on the spot where he fell (ThinkFollow)
					return Home == null || NearHome() ? SoldierState.Idle : SoldierState.ReturnHome;
				}
				case SoldierOrder.Hold: return SoldierState.Idle;
				case SoldierOrder.HoldBanners: return SoldierState.Idle;
				case SoldierOrder.Work: return SoldierState.Idle;
				case SoldierOrder.Patrol: return SoldierState.Patrol;
				case SoldierOrder.SearchDestroy: return SoldierState.SearchDestroy;
				case SoldierOrder.FreeRein: return SoldierState.FreeRein;
				case SoldierOrder.Regroup: return EffOrder == SoldierOrder.FreeRein ? SoldierState.FreeRein : SoldierState.SearchDestroy;
				case SoldierOrder.ReturnToBarracks:
				{
					if (Home == null)
					{
						// Homeless (barracks destroyed): there is nowhere to return to, so fall in behind a living commander.
						var cmd = Commander;
						return cmd != null && !cmd.dead ? SoldierState.Follow : SoldierState.Idle;
					}
					return NearHome() ? SoldierState.Idle : SoldierState.ReturnHome;
				}
			}
			return SoldierState.Idle;
		}

		/// <summary>A regular under Return (not yet home) or a map order: it leaves the fight rather than standing in it.</summary>
		private bool MarchingOrder => IsRegular && Record != null && (Record.Order == SoldierOrder.GoTo || BannerMarching || (Record.Order == SoldierOrder.ReturnToBarracks && Home != null && !NearHome()));

		private void MarchWhileEngaged(int now, float nearestHostileTiles, bool agent = false)
		{
			_engMode = EngageMode.None; _engPathOk = true; /* the order walks the path planner */ _perchActive = false; WantsAltitude = false; _altHeld = false; _focusBare = false;
			int tgt = TargetIndex;
			if (agent && AgentOverlap.MarchHook && _hkAltSeen != 0) { _hkAltSeen = 0; AgentOverlap.Hit("MARCHHOOK"); }   // (agent) the fight's climb toward a flier is off while the action walks or holds the body: its hook's altitude intent too, not only WantsAltitude (MARCHHOOK)
			ThinkOrder(now, nearestHostileTiles); // sets the goal toward the muster point / map point (and may change State)
			if (!MarchingOrder && !AgentMarching && !AgentHolding) return; // arrived: the next think engages normally
			// (agent) a target the body cannot see from where it walks (a zombie inside rock) is not kept: walking, the body never learns it is out of reach, and a script it runs would wait on the "fight" for good
			if (agent && (tgt < 0 || tgt >= Main.maxNPCs || !Main.npc[tgt].active || !Collision.CanHitLine(NPC.position, NPC.width, NPC.height, Main.npc[tgt].position, Main.npc[tgt].width, Main.npc[tgt].height))) { TargetIndex = -1; return; }
			TargetIndex = tgt;
			State = SoldierState.Engage; // keep firing at the held target while walking
		}

		private bool NearHome()
		{
			var home = Home;
			return home != null && LevyUtil.WithinTiles(NPC.Center, home.MusterPoint, LevyConstants.NearHomeTiles);
		}

		private bool AtMusterPoint()
		{
			var home = Home;
			return home != null && LevyUtil.WithinTiles(NPC.Center, home.MusterPoint, LevyConstants.HomeArriveTiles);
		}

		/// <summary>Profile of the issued main weapon (not the sidearm), cached by type + prefix.</summary>
		private WeaponProfile MainProfile()
		{
			var w = Record.Gear.Weapon;
			if (w == null || w.IsAir) { _brainMainProfile = null; _brainMainProfileType = -1; return null; }
			if (_brainMainProfile == null || _brainMainProfileType != w.type || _brainMainProfilePrefix != w.prefix)
			{
				_brainMainProfile = WeaponClassifier.GetProfile(w); _brainMainProfileType = w.type; _brainMainProfilePrefix = w.prefix;
			}
			return _brainMainProfile;
		}

		private static bool ArmoryAlive(ArmoryTE a) => a != null && TileEntity.ByID.TryGetValue(a.ID, out var te) && ReferenceEquals(te, a);

		// =====================================================================================================
		// 1. Desert / 2. Routed / 3. Flee
		// =====================================================================================================

		private void ThinkDesert()
		{
			TargetIndex = -1;
			float leftX = LevyConstants.DesertEdgeMarginPx;
			float rightX = Main.maxTilesX * (float)LevyConstants.TilePx - LevyConstants.DesertEdgeMarginPx;
			float edgeX = NPC.Center.X - leftX < rightX - NPC.Center.X ? leftX : rightX;
			// Reaching the edge despawns the body here; the roster's TickDeserters force-despawns it after DesertDespawnTicks
			// regardless (it checks the body is still live, so a slot reused after this despawn is never touched).
			if (Math.Abs(NPC.Center.X - edgeX) < LevyConstants.DesertArriveTiles * LevyConstants.TilePx)
			{
				DropCarriedItems();
				ClearGoal();
				// The roster strikes the record when it rolls the desertion; only report the walk-off if it still owns the record.
				if (RosterSystem.Instance.Regulars.Contains(Record)) RosterSystem.Instance.OnBodyDeserted(this);
				NPC.active = false; NPC.netUpdate = true;
				return;
			}
			SetGoal(new Vector2(edgeX, NPC.Center.Y));
		}

		/// <summary>
		/// Fighting retreat. The body keeps (or picks) a target and Combat keeps firing at it with the routed accuracy penalty;
		/// this only decides where to run. Away from the nearest threat; to the anchor (home muster point, or the commander
		/// of a following regular) when the anchor lies on the safe side; with nothing near, walk to the anchor and stand.
		/// </summary>
		private void ThinkRouted(float nearestHostileTiles, int now)
		{
			_haulTargetItem = -1; _engPathOk = false; _engMode = EngageMode.None; _perchActive = false;
			KeepRoutedTarget(now);

			bool hasAnchor = RoutedAnchor(out Vector2 anchor);
			bool anchorArrived = hasAnchor && LevyUtil.WithinTiles(NPC.Center, anchor, LevyConstants.RoutedAnchorArriveTiles);
			bool leashed = hasAnchor && LevyConstants.RoutedLeashOn;
			float leashPx = LevyConstants.RoutedLeashTiles * LevyConstants.TilePx;
			if (leashed && Math.Abs(NPC.Center.X - anchor.X) > leashPx && !anchorArrived) { SetGoal(anchor); return; } // out past the leash: back to the anchor, still shooting
			if (_threatIdx >= 0 && _threatTiles < LevyConstants.ThreatScanTiles)
			{
				NPC threat = Main.npc[_threatIdx];
				float away = AwayDir(threat.Center);
				if (LevyUtil.IsBossNpc(threat) || threat.damage >= LevyConstants.StrafeDangerDamage) away = EscapeDir(away, threat, now);
				if (hasAnchor && !anchorArrived && Math.Sign(anchor.X - NPC.Center.X) == (int)away) SetGoal(anchor);
				else
				{
					float goalX = NPC.Center.X + away * LevyConstants.RoutedRetreatTiles * LevyConstants.TilePx;
					// the run stops at the leash: a goal that lies beyond it (and farther from the anchor than we already are) becomes a stand
					if (leashed && Math.Abs(goalX - anchor.X) > leashPx && Math.Abs(goalX - anchor.X) > Math.Abs(NPC.Center.X - anchor.X)) goalX = Math.Clamp(goalX, anchor.X - leashPx, anchor.X + leashPx);
					SetGoal(new Vector2(goalX, NPC.Center.Y));
				}
				return;
			}
			if (hasAnchor && !anchorArrived) SetGoal(anchor);
			else ClearGoal();
		}

		/// <summary>Direction (+1 / -1) that increases the distance from a point; sticks to the previous answer when directly above or below it.</summary>
		private float AwayDir(Vector2 from)
		{
			if (Record != null && Record.TacKiteDir != 0) { _retreatDir = Record.TacKiteDir > 0 ? 1 : -1; return _retreatDir; } // the commander named the way to kite (agent tactics); unset = away from the hostile as before
			float dx = NPC.Center.X - from.X;
			if (Math.Abs(dx) >= LevyConstants.TilePx) _retreatDir = dx > 0f ? 1 : -1;
			else if (_retreatDir == 0) _retreatDir = NPC.direction == 0 ? 1 : -NPC.direction;
			return _retreatDir;
		}

		/// <summary>Where a routed body runs for safety: the commander of a following regular, else the home muster point.</summary>
		private bool RoutedAnchor(out Vector2 anchor)
		{
			if (IsRegular && Record.Order == SoldierOrder.Follow)
			{
				var cmd = Commander;
				if (cmd != null && (!cmd.dead || EnemyTargeting.LostFightHolds(NPC.Center))) { anchor = cmd.Bottom; return true; } // a fallen commander in a lost fight: fall back around the spot where he fell, not to the barracks
			}
			var home = Home;
			if (home != null) { anchor = home.MusterPoint; return true; }
			if (LevyConstants.RoutedLeashOn) { var cmd2 = Commander; if (cmd2 != null && !cmd2.dead) { anchor = cmd2.Bottom; return true; } } // free-roaming levies with no home still have a rally point: their commander
			anchor = default; return false;
		}

		/// <summary>A routed body keeps shooting: hold the current target while it stays in reach, else take the best one in sight.</summary>
		private void KeepRoutedTarget(int now)
		{
			if (!CanFight(now)) { TargetIndex = -1; return; }
			float range = AcquireRangeTiles();
			if (ValidNpc(TargetIndex))
			{
				var t = Main.npc[TargetIndex];
				if (t.life > 0 && !SoldierTargeting.IsNeverTarget(t) && LevyUtil.WithinTiles(NPC.Center, t.Center, range * LevyConstants.TargetKeepRangeMult)) return;
			}
			bool lost = TargetIndex >= 0;
			TargetIndex = -1;
			if (!AcquireScanDue(now, lost)) return; // looking around is paced; a lost target is replaced at once
			int pick = SoldierTargeting.PickTarget(this, range, preferNearest: FiresBeamMelee);
			if (ValidNpc(pick) && Main.npc[pick].life > 0 && !SoldierTargeting.IsNeverTarget(Main.npc[pick])) TargetIndex = pick;
		}

		private int NearestHostileIndex()
		{
			int best = -1; float bestSq = float.MaxValue; Vector2 c = NPC.Center;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var n = Main.npc[i];
				if (!n.active || !LevyUtil.IsHostileTarget(n)) continue;
				float dsq = Vector2.DistanceSquared(c, n.Center);
				if (dsq < bestSq) { bestSq = dsq; best = i; }
			}
			return best;
		}

		private void RunAwayFrom(Vector2 threat)
		{
			float dir = NPC.Center.X >= threat.X ? 1f : -1f;
			SetGoal(new Vector2(NPC.Center.X + dir * LevyConstants.FleeRunTiles * LevyConstants.TilePx, NPC.Center.Y));
		}

		private void ThinkFlee(int fleeIdx)
		{
			TargetIndex = -1;
			_haulTargetItem = -1; _engMode = EngageMode.None; _engPathOk = false; _perchActive = false;
			if (State == SoldierState.Engage || State == SoldierState.Resupply || State == SoldierState.Haul) SetState(OrderState());
			RunAwayFrom(Main.npc[fleeIdx].Center);
		}

		// =====================================================================================================
		// 4. Engage (also drives Shaken)
		// =====================================================================================================

		/// <summary>True when the weapon in hand can actually be used right now.</summary>
		private bool CanFight(int now)
		{
			if (Record.HoldFire || Weapon == null || !Weapon.Supported) return false;
			if (Weapon.IsRanged && Weapon.UseAmmo > 0 && !Record.Gear.HasAmmo) return false;
			if (Weapon.Family == WeaponFamily.Magic && Weapon.Mana > 0 && ManaStarved(now)) return false;
			return true;
		}

		/// <summary>True for a blade / spear / whip that closes to contact. A sword that fires a real projectile (FiresProjectileMelee) stands off at beam range like a gunner.</summary>
		private bool PositionsAsMelee => Weapon != null && Weapon.IsMelee && (!Weapon.FiresProjectileMelee || Weapon.ShortShot);

		/// <summary>A sword that throws its own projectile: it stands off like a gunner but picks the NEAREST enemy rather than the one attacking us.</summary>
		private bool FiresBeamMelee => Weapon != null && Weapon.FiresProjectileMelee && !Weapon.ShortShot;

		private float AcquireRangeTiles() => PositionsAsMelee ? LevyConstants.MeleeAcquireRangeTiles : Weapon.RangeTiles * FireBuffer;

		/// <summary>Ranged weapons pick targets and open fire a little past their listed range (see <see cref="LevyConstants.RangedFireRangeBuffer"/>).</summary>
		private float FireBuffer => Weapon != null && Weapon.OpensEarly ? (IsFlamethrower ? LevyConstants.FlameOpenFireBuffer : LevyConstants.RangedFireRangeBuffer) : 1f;

		// Flamethrower family cache, keyed on the profile instance (a re-issued weapon is a new profile object, so the answer is recomputed).
		private WeaponProfile _flameFor; private bool _flameIs;

		/// <summary>
		/// A short-legged extended gun/caster whose shot is the Flamethrower AI (Flamethrower, Elf Melter): its RangeTiles is already the real
		/// flame reach (WeaponClassifier cuts it), so it opens fire a bit past it and walks IN to that reach rather than holding a ranged standoff.
		/// </summary>
		private bool IsFlamethrower
		{
			get
			{
				var w = Weapon;
				if (w == null) return false;
				if (!ReferenceEquals(w, _flameFor))
				{
					_flameFor = w;
					_flameIs = w.Extended && w.IsRanged && (w.Family == WeaponFamily.Gun || w.Family == WeaponFamily.Magic)
						&& WeaponClassifier.ProjectileSample(w.Shoot)?.aiStyle == ProjAIStyleID.Flamethrower;
				}
				return _flameIs;
			}
		}

		/// <summary>The reach a soldier plans its position against: the weapon's reach, pulled in to the close-in fraction for a flamethrower so the stream connects.</summary>
		private float PlanningRange(NPC target) => Weapon.RangeTiles * BossRangeMult(target) * (IsFlamethrower ? LevyConstants.FlameCloseInFraction : 1f);

		/// <summary>How much further this soldier's weapon reaches against <paramref name="target"/>: the weapon's boss multiplier for a boss, else 1.</summary>
		internal float BossRangeMult(NPC target) => Weapon != null && Weapon.BossReachMult > 1f && LevyUtil.IsBossNpc(target) ? Weapon.BossReachMult : 1f;

		/// <summary>Tiles from which this soldier opens fire on <paramref name="target"/>: weapon reach x fire buffer x boss multiplier.</summary>
		internal float FireRangeTiles(NPC target) => Weapon.RangeTiles * FireBuffer * BossRangeMult(target);

		private bool TargetStillValid(int idx, float rangeTiles)
		{
			if (!ValidNpc(idx)) return false;
			var n = Main.npc[idx];
			if (n.life <= 0 || SoldierTargeting.IsNeverTarget(n) || !LevyUtil.IsHostileTarget(n)) return false;
			rangeTiles *= BossRangeMult(n); // a boss held at its long reach stays the target
			if (!LevyUtil.WithinTiles(NPC.Center, n.Center, rangeTiles * LevyConstants.TargetKeepRangeMult)) return false;
			return WithinChaseBounds(n, rangeTiles);
		}

		/// <summary>
		/// For a beam-firing swordsman holding <paramref name="current"/>: the index of a clearly nearer legal enemy in sight (inside the order's chase bounds
		/// and not recently unreachable), or -1 to keep the current one.
		/// </summary>
		private int NearerBeamTarget(NPC current, float rangeTiles, int now)
		{
			// a full scan with line of sight, so it is paced: the held target is only reconsidered every NearerTargetScanIntervalTicks (it used to be every think, for every beam swordsman)
			if (now < _nearerNextTick) return -1;
			_nearerNextTick = now + LevyConstants.Targeting.NearerTargetScanIntervalTicks + ScanSpreadTicks();
			int pick = SoldierTargeting.PickTarget(this, rangeTiles, useFocus: false, preferNearest: true, alsoExclude: UnreachableNow(now));
			if (pick < 0 || pick == TargetIndex || !ValidNpc(pick)) return -1;
			var n = Main.npc[pick];
			if (n.life <= 0 || SoldierTargeting.IsNeverTarget(n) || !WithinChaseBounds(n, rangeTiles)) return -1;
			float ratio = LevyConstants.Targeting.NearestSwitchRatio;
			return Vector2.DistanceSquared(NPC.Center, n.Center) < Vector2.DistanceSquared(NPC.Center, current.Center) * ratio * ratio ? pick : -1;
		}

		private int _armourNextTick;
		/// <summary>Harness telemetry: held targets dropped because their armour shut and an open part was in sight.</summary>
		internal static long ArmourSwaps;

		/// <summary>
		/// The held target is a boss part behind closed armour (<see cref="SoldierTargeting.IsArmouredPart"/>): the index of a part in sight that can be hurt (the pick ranks those first), or -1 to keep it.
		/// Paced like the beam swordsman's nearer-target look, since it is a full scan with line of sight.
		/// </summary>
		private int OpenPartInstead(NPC current, float rangeTiles, int now)
		{
			if (now < _armourNextTick || !SoldierTargeting.IsArmouredPart(current)) return -1;
			_armourNextTick = now + LevyConstants.Targeting.NearerTargetScanIntervalTicks + ScanSpreadTicks();
			int pick = SoldierTargeting.PickTarget(this, rangeTiles * BossRangeMult(current), useFocus: false, preferNearest: FiresBeamMelee, alsoExclude: UnreachableNow(now));
			if (pick < 0 || pick == TargetIndex || !ValidNpc(pick)) return -1;
			var n = Main.npc[pick];
			if (n.life <= 0 || SoldierTargeting.IsNeverTarget(n) || SoldierTargeting.IsArmouredPart(n) || !WithinChaseBounds(n, rangeTiles * BossRangeMult(n))) return -1;
			ArmourSwaps++;
			return pick;
		}

		/// <summary>Posts, holds, settlements and commanders bound how far a soldier may be dragged by a target.</summary>
		private bool WithinChaseBounds(NPC target, float rangeTiles)
		{
			if (HoldPosition && !LevyUtil.WithinTiles(Record.HoldPos, target.Center, HoldTargetTiles(rangeTiles))) return false;
			if ((Record.Order == SoldierOrder.Patrol || (IsMilitia && !Roaming)) && TryNearestPatrolPoint(out var post)
				&& !LevyUtil.WithinTiles(post, target.Center, LevyConstants.PostChaseLimit + rangeTiles)) return false;
			if (IsMilitia)
			{
				var home = Home;
				if (home != null && Math.Abs(target.Center.X - home.Center.X) > (LevyConstants.SettlementRadiusX + rangeTiles) * LevyConstants.TilePx) return false;
			}
			if (IsRegular && Record.Order == SoldierOrder.Follow && !HoldPosition)
			{
				var cmd = Commander;
				if (cmd != null && !LevyUtil.WithinTiles(cmd.Center, target.Center, FollowChaseLimitTiles + rangeTiles)) return false;
			}
			if (Roaming && !(FreeReining ? FreeReinInBox(target.Center, rangeTiles) : LevyUtil.WithinTiles(RoamAnchor(), target.Center, RoamLeashTiles + rangeTiles))) return false;
			return true;
		}

		/// <summary>
		/// The commander's focus target when this soldier may act on it: a regular, in reach (x FocusRangeMult), inside the order's chase
		/// bounds and not recently found unreachable. Otherwise -1 and normal target selection applies.
		/// </summary>
		private int FocusTargetIndex(float rangeTiles, int now)
		{
			if (!IsRegular) return -1;
			int idx = SoldierTargeting.FocusTargetFor(this, rangeTiles);
			if (idx < 0) return -1;
			if (IsUnreachable(idx, now)) return -1;
			return WithinChaseBounds(Main.npc[idx], rangeTiles * BossRangeMult(Main.npc[idx])) ? idx : -1;
		}

		private bool TryEngage(int now)
		{
			_engPathOk = false;
			_spotDeferred = false; // set again by FindEngageSpot only if the army's path searches for this tick are used up
			if (!CanFight(now)) { TargetIndex = -1; _engMode = EngageMode.None; _perchActive = false; return false; }
			float range = AcquireRangeTiles();
			if (Roaming) range *= FreeReining ? LevyConstants.FreeReinAcquireRangeMult : LevyConstants.SearchAcquireRangeMult; // hunters run enemies down
			bool seekBoss = MeleeSeeksBoss(now); // a melee levy that has landed nothing for a few seconds looks for the boss across the field
			if (seekBoss) range = Math.Max(range, MeleeSeekTiles);
			NPC target = null;
			Leash_Lift(now); // (agent) a written-off target that hits the body or comes into a clear line in reach is a fight again (SoldierNPC.Leash.cs)
			int focus = FocusTargetIndex(range, now);
			// Focus Attack (the commander designated a position): a real hostile inside the focus radius outranks normal target choice;
			// critters in the radius and the bare spot only come after it (below). All inert while no position is set.
			bool hasFocusPos = false; Vector2 fpos = default; int fhostile = -1;
			if (focus < 0 && SoldierTargeting.FocusPositionFor(this, out fpos)
				&& LevyUtil.WithinTiles(NPC.Center, fpos, Math.Max(range * LevyConstants.FocusRangeMult, LevyConstants.Targeting.FocusAttackEngageTiles)))
			{
				hasFocusPos = true;
				fhostile = FocusAttackNpc(fpos, range, now, false);
			}
			if (focus >= 0) { TargetIndex = focus; target = Main.npc[focus]; } // the commander's designated target outranks everything
			else if (fhostile >= 0) { TargetIndex = fhostile; target = Main.npc[fhostile]; }
			else if (!IsUnreachable(TargetIndex, now) && TargetStillValid(TargetIndex, range))
			{
				// the held target costs nothing to keep: it is re-validated here (alive, legal, in reach, inside the order's bounds) and only replaced when that fails
				target = Main.npc[TargetIndex];
				int open = OpenPartInstead(target, range, now); // a held segment that shut its armour gives way to one that can be hurt
				if (open >= 0) { TargetIndex = open; target = Main.npc[open]; }
				else if (FiresBeamMelee) { int near = NearerBeamTarget(target, range, now); if (near >= 0) { TargetIndex = near; target = Main.npc[near]; } } // a closer threat steals the beam
			}
			else
			{
				// No valid target. A body that just LOST one (it died or left reach), was hurt or has a hostile close by looks again at once; one that is only looking around is paced
				// (AcquireScanDue), because each look sweeps every enemy slot and tests line of sight for the winners. A target it wrote off as unreachable was already cleared
				// (TargetIndex -1), so that is not a loss: it waits out the pacing, with the written-off target remembered and skipped.
				bool lost = TargetIndex >= 0;
				TargetIndex = -1;
				if (AcquireScanDue(now, lost))
				{
					HangWatch.Brain(NPC.whoAmI, 4);
					// every target found unreachable (not just the last) is skipped here, so the next-nearest enemy that CAN be reached is picked instead of going idle
					int pick = seekBoss ? SoldierTargeting.PickTarget(this, range, useFocus: false, bossesOnly: true, alsoExclude: UnreachableNow(now), noLos: true) : -1; // a boss to walk to needs no clear line from here
					if (pick < 0) pick = SoldierTargeting.PickTarget(this, range, useFocus: false, preferNearest: FiresBeamMelee, alsoExclude: UnreachableNow(now));
					if (ValidNpc(pick) && Main.npc[pick].life > 0 && !SoldierTargeting.IsNeverTarget(Main.npc[pick]) && WithinChaseBounds(Main.npc[pick], range))
					{
						TargetIndex = pick; target = Main.npc[pick];
					}
					else if (Weapon.BossReachMult > 1f && !PositionsAsMelee && SoldierTargeting.AnyBossNpcActive())
					{
						// nothing else in reach: a boss further out is still shot at from the long reach it earns (the scan is skipped when no boss exists: it could only return -1)
						float bossRange = range * Weapon.BossReachMult;
						int boss = SoldierTargeting.PickTarget(this, bossRange, useFocus: false, bossesOnly: true, preferNearest: FiresBeamMelee, alsoExclude: UnreachableNow(now));
						if (ValidNpc(boss) && Main.npc[boss].life > 0 && !SoldierTargeting.IsNeverTarget(Main.npc[boss]) && WithinChaseBounds(Main.npc[boss], bossRange))
						{
							TargetIndex = boss; target = Main.npc[boss];
						}
					}
				}
			}
			// a melee target the body could not path to is left alone for a while
			if (target != null && IsUnreachable(TargetIndex, now)) { TargetIndex = -1; target = null; }
			if (target != null && Leash_WriteOff(target, now)) { TargetIndex = -1; target = null; } // (agent) a target the body has neither hurt nor closed on for a while is written off (SoldierNPC.Leash.cs)
			if (target == null && hasFocusPos)
			{
				// nothing else to fight: a critter in the focus radius, else the bare spot itself (ranged weapons only: a blade cannot hit an empty point)
				int crit = FocusAttackNpc(fpos, range, now, true);
				if (crit >= 0) { TargetIndex = crit; target = Main.npc[crit]; }
				else if (Weapon.IsRanged && now >= _focusBareUnreachUntil)
				{
					NPC spot = SoldierTargeting.FocusPhantom(fpos, NPC.Center);
					if (WithinChaseBounds(spot, range)) { TargetIndex = -1; target = spot; _focusBare = true; }
				}
			}
			if (target == null) { _engMode = EngageMode.None; _perchActive = false; return false; }
			HangWatch.Brain(NPC.whoAmI, 5);

			if (State != SoldierState.Engage && State != SoldierState.Shaken)
			{
				SetState(SoldierState.Engage);
				if (now - _lastEngageBarkTick >= LevyConstants.EngageBarkCooldownTicks) { _lastEngageBarkTick = now; DialogueSystem.Bark(this, DialogueTrigger.ENGAGE, MakeContext()); }
			}

			if (AmbushGoal(target, now)) return true; // a Calamity rogue whose strike is worth it works the ambush cycle (SoldierNPC.Ambush.cs)
			if (PositionsAsMelee)
			{
				// never charge a boss / a hit that would maim us: prefer a safe mob in reach, else MeleeGoal holds a cautious distance
				if (MeleeAvoids(target))
				{
					int alt = FindSafeMeleeTarget(range, now);
					if (alt >= 0) { TargetIndex = alt; target = Main.npc[alt]; }
				}
				MeleeGoal(target, now);
				return true;
			}
			if (RangedGoal(target, now)) return true;
			// nothing to shoot from here and nowhere to shoot from: drop it so the soldier carries on with its order
			// (ignored until the cached "no route" answer expires, so the state does not flap every think)
			if (_focusBare) { _focusBare = false; _focusBareUnreachUntil = _spotTick + LevyConstants.EngageSpotRecheckTicks; } // the bare spot has no index to remember
			else MarkUnreachable(TargetIndex, _spotTick + LevyConstants.EngageSpotRecheckTicks);
			TargetIndex = -1; _engMode = EngageMode.None; _perchActive = false;
			WantsAltitude = false; _altHeld = false;
			return false;
		}

		/// <summary>
		/// Focus Attack pick: the nearest legal hostile (or, with <paramref name="critters"/>, critter) inside the focus radius that is not recently unreachable
		/// and inside the order's chase bounds. -1 when there is none.
		/// </summary>
		private int FocusAttackNpc(Vector2 fpos, float range, int now, bool critters)
		{
			int idx = SoldierTargeting.PickFocusAttackNpc(this, fpos, critters, -1, UnreachableNow(now));
			return idx >= 0 && WithinChaseBounds(Main.npc[idx], range) ? idx : -1;
		}

		/// <summary>
		/// Aerial engagement. A soldier with a flight kit whose target is well above it (and in reach) asks Movement for a firing
		/// altitude instead of shooting up from the ground. Written every think; Movement owns the climb, hover and budget.
		/// The altitude is the target's level less FiringAltitudeBelowTargetTiles, pushed further below it while the target is closer
		/// than the standoff (so the standoff holds in 2D), capped by the kit's reach, MaxAltitudeTiles over the last solid ground and the
		/// top of the world. A latch (VerticalEngageExitTiles) stops the intent flickering on the threshold. The climb starts a little
		/// before the target is in reach (AerialCommitRangeMult: the soldier climbs while it closes) and is kept a little past it.
		/// </summary>
		private void UpdateAltitudeIntent(NPC seg, float rangeTiles, float standoffTiles, bool melee)
		{
			WantsAltitude = false;
			HookAltitudeIntent(seg, rangeTiles, melee); // no flight kit but a hook: climb by hook (SoldierNPC.Hook.cs)
			if (!HasFlightKit || AerialMaxReachTiles < LevyConstants.Movement.AerialClimbBenefitTiles) { _altHeld = false; return; }
			float tilePx = LevyConstants.TilePx;
			float sepTiles = (NPC.Center.Y - seg.Center.Y) / tilePx; // > 0: the target is above the body centre
			float need = _altHeld ? LevyConstants.Movement.AerialEngageMinTiles - LevyConstants.VerticalEngageExitTiles : LevyConstants.Movement.AerialEngageMinTiles;
			if (sepTiles < need) { _altHeld = false; return; }
			if (!melee)
			{
				float reach = rangeTiles * LevyConstants.ShootableRangeFrac * (_altHeld ? LevyConstants.Movement.AerialHoldRangeMult : LevyConstants.Movement.AerialCommitRangeMult);
				if (Aiming.TilesToHitbox(NPC.Center, seg) > reach) { _altHeld = false; return; } // not close enough yet: the approach handles it
				if (GroundFirst && ShootsFromFloor(seg, rangeTiles)) { _altHeld = false; return; } // a player with a gun stays on the floor when the shot is there from it: no wing time spent on a target in reach
			}

			float capped = FiringAltitude(seg, standoffTiles, melee, out bool truncated);
			if (GroundFirst && !melee)
			{
				// a gun needs the target in reach, not level with it: climb only to the lowest height the shot reaches from (less flight spent, and further from the boss's own lane)
				float reachPx = rangeTiles * LevyConstants.ShootableRangeFrac * 0.9f * LevyConstants.TilePx, dxPx = Math.Abs(seg.Center.X - NPC.Center.X);
				if (reachPx > dxPx + LevyConstants.TilePx) capped = Math.Max(capped, seg.Center.Y + MathF.Sqrt(reachPx * reachPx - dxPx * dxPx) + BodyHeight * 0.5f);
			}
			// melee must actually reach its target; a jump-only kit has no hover, so it only goes when it can fully get there
			if (truncated && (melee || !AerialSustained)) { _altHeld = false; return; }
			float groundY = AerialGroundY == float.MinValue ? NPC.Bottom.Y : AerialGroundY;
			if (groundY - capped < LevyConstants.Movement.AerialClimbBenefitTiles * tilePx) { _altHeld = false; return; }
			if (RoofOverhead()) { _altHeld = false; return; } // indoors: the ground rules (and the way out) apply
			WantsAltitude = true; AltitudeBottomY = capped; _altHeld = true; _altWhy = 1;
		}

		/// <summary>The target is in reach, with a firing line, from where the body stands (or, aloft, from the floor under it): a ranged soldier has no reason to fly for it.</summary>
		private bool ShootsFromFloor(NPC seg, float rangeTiles)
		{
			Vector2 from = NPC.Center;
			if (NPC.velocity.Y != 0f && AerialGroundY != float.MinValue) from = new Vector2(NPC.Center.X, AerialGroundY - BodyHeight * 0.5f);
			if (Aiming.TilesToHitbox(from, seg) > rangeTiles * LevyConstants.ShootableRangeFrac) return false;
			return ShotIgnoresTiles() || LineClear(from + (WeaponUse.Muzzle(this) - NPC.Center), seg.Center);
		}

		/// <summary>A grounded body with a solid tile within RoofProbeTiles above its head: it is in a room or under an overhang, and a climb would only spend the flight on the ceiling. (A handful of tile reads per think, only for a soldier that is about to commit to a climb.)</summary>
		private bool RoofOverhead()
		{
			if (NPC.velocity.Y != 0f) return false; // already aloft: Movement ends a climb that meets a ceiling
			Point feet = TileNav.FeetTile(NPC.Bottom);
			for (int i = 0; i < LevyConstants.Movement.RoofProbeTiles; i++)
				if (TileNav.IsSolid(feet.X, feet.Y - 3 - i)) return true;
			return false;
		}

		/// <summary>
		/// The world Y of the feet to hold to shoot <paramref name="seg"/> from the air: its level less FiringAltitudeBelowTargetTiles (pushed further
		/// below while the target is inside the standoff, plus this soldier's own altitude slot), capped by the kit's reach, MaxAltitudeTiles over the last
		/// solid ground and the top of the world. <paramref name="truncated"/> is set when the cap kept the body well short of the wanted level.
		/// A soldier that can hover holds only AerialStandoffAltitudeFrac of the standoff by altitude; the rest is kept sideways by the step-away, so a flier
		/// ends level with a boss at the standoff instead of parked on the floor under it.
		/// </summary>
		private float FiringAltitude(NPC seg, float standoffTiles, bool melee, out bool truncated)
		{
			float tilePx = LevyConstants.TilePx;
			float belowTiles = LevyConstants.FiringAltitudeBelowTargetTiles;
			if (melee) belowTiles = 0f;
			else
			{
				float dxTiles = Math.Abs(seg.Center.X - NPC.Center.X) / tilePx;
				float holdTiles = AerialSustained ? standoffTiles * LevyConstants.Movement.AerialStandoffAltitudeFrac : standoffTiles;
				if (dxTiles < holdTiles) belowTiles = Math.Max(belowTiles, MathF.Sqrt(holdTiles * holdTiles - dxTiles * dxTiles));
				belowTiles += SlotFrac(SlotSaltAltitude) * LevyConstants.DispersionAltitudeSpreadTiles * SpreadMult; // hovering squads fan out in altitude, only ever further from the target
			}
			float bottom = seg.Center.Y + belowTiles * tilePx + BodyHeight * 0.5f;
			float groundY = AerialGroundY == float.MinValue ? NPC.Bottom.Y : AerialGroundY;
			float maxPx = Math.Min(LevyConstants.MaxAltitudeTiles, AerialMaxReachTiles * LevyConstants.MaxReachUseFrac) * tilePx;
			float capped = Math.Max(bottom, groundY - maxPx);
			capped = Math.Max(capped, (LevyConstants.WorldTopMarginTiles + 3) * tilePx);
			truncated = capped - bottom > LevyConstants.MeleeAerialSlackTiles * tilePx;
			return capped;
		}

		/// <summary>No floor within FlyPursuitMinAirTiles under the target: it is genuinely in the air, not just standing on a ledge a little higher up.</summary>
		private static bool TargetIsAirborne(NPC seg)
		{
			int x = (int)(seg.Center.X / 16f), y = (int)(seg.Bottom.Y / 16f);
			for (int i = 0; i <= LevyConstants.FlyPursuitMinAirTiles; i++) if (TileNav.IsFloor(x, y + i)) return false;
			return true;
		}

		/// <summary>
		/// Taking to the air after a target hanging above the soldier that is out of its reach. Only for a soldier whose kit sustains flight (wings or rocket boots;
		/// a jump-only body has no hover), a stable fraction of the squad (AerialPursuitAppetite), with the flight budget and relaunch cooldown intact. Closes to a fraction of the
		/// weapon's reach (never inside the standoff) and asks Movement for the firing altitude; the order's chase clamp still bounds the flight. When the
		/// budget runs dry the body lands and the normal rules (and the relaunch cooldown) apply, so an over-committed flyer is brave, not stuck.
		/// It is tried BEFORE the ground search: it costs no search, and the equipped soldier flies rather than first walking to a spot on the floor.
		/// </summary>
		private bool TryAerialPursuit(NPC seg, float range, float standoff)
		{
			if (!AerialSustained || AerialMaxReachTiles < LevyConstants.Movement.AerialClimbBenefitTiles) return false;
			if (_aerialSpent || (NPC.velocity.Y == 0f && _aerialCooldown > 0)) return false;
			if (SlotFrac(SlotSaltFly) >= LevyConstants.Movement.AerialPursuitAppetite) return false;
			if (Aiming.TilesToHitbox(NPC.Center, seg) > range * LevyConstants.FlyPursuitRangeMult) return false;
			if (!TargetIsAirborne(seg)) return false;
			float tilePx = LevyConstants.TilePx;
			float capped = FiringAltitude(seg, standoff, false, out _);
			float groundY = AerialGroundY == float.MinValue ? NPC.Bottom.Y : AerialGroundY;
			if (groundY - capped < LevyConstants.Movement.AerialClimbBenefitTiles * tilePx) return false; // it is not above us: nothing to climb to
			if (RoofOverhead()) return false; // indoors: walk out first
			float dxTiles = Math.Abs(seg.Center.X - NPC.Center.X) / tilePx;
			float holdTiles = Math.Max(range * LevyConstants.FlyPursuitHoldFrac, standoff + LevyConstants.FlyPursuitStandoffMarginTiles);
			float side = seg.Center.X >= NPC.Center.X ? 1f : -1f;
			Vector2 goal = new Vector2(dxTiles > holdTiles ? seg.Center.X - side * holdTiles * tilePx : NPC.Center.X, NPC.Bottom.Y);
			ApplyChaseClamp(ref goal);
			WantsAltitude = true; AltitudeBottomY = capped; _altHeld = true; _altWhy = 2;
			_engMode = EngageMode.Hold; _engPathOk = false;
			SetGoal(goal);
			return true;
		}

		/// <summary>Distance (tiles) inside which a ranged soldier backs away from any hostile.</summary>
		private static float StandoffTiles(float range)
			=> Math.Min(Math.Max(LevyConstants.KiteMin, range * LevyConstants.StandoffRangeFrac), range * LevyConstants.StandoffMaxRangeFrac);

		/// <summary>The standoff of THIS soldier: the commander's range to keep (agent tactics, <see cref="SoldierRecord.TacKeepTiles"/>, never beyond 95% of the reach so it can still shoot) or the brain's own.</summary>
		private float StandoffOf(float range)
			=> Record != null && Record.TacKeepTiles > 0f ? Math.Min(Record.TacKeepTiles, range * 0.95f) : StandoffTiles(range);

		/// <summary>Distance (tiles) a ranged soldier walks out to when it has to close on a target.</summary>
		private static float HoldMaxTiles(float range, float reachMult = 1f) => Math.Min(LevyConstants.KiteMax * reachMult, range * LevyConstants.KiteMaxRangeFrac);

		/// <summary>
		/// Gun / bow / magic. Priority: (1) anything hostile inside the standoff -> step away (still facing and firing);
		/// (2) a target in reach with a clear shot -> hold and shoot, never walk toward it (so a gap or pit between us is irrelevant);
		/// (3) otherwise find a spot that is both reachable and a firing line, or stand and wait if there is none.
		/// </summary>
		private bool RangedGoal(NPC target, int now)
		{
			bool flame = IsFlamethrower;
			float range = PlanningRange(target); // a boss pushes reach, standoff and approach distance out together; a flamethrower plans inside its real flame reach
			float standoff = flame ? LevyConstants.FlameStandoffTiles : Math.Min(StandoffOf(range) * HostileStandoffMult, range * 0.95f); // a flamethrower never backs off to a gunner's standoff: it wants contact range
			NPC seg = Aiming.NearestSegment(target, NPC.Center) ?? target;
			UpdateAltitudeIntent(seg, range, standoff, false); // independent of the horizontal plan below: climb, retreat and shoot compose
			if (TryWormWindow(seg, range, standoff, now)) return true; // a worm head that has just passed cannot come back at once: hold the ground and shoot
			if (TrySpreadFromWormTarget(now)) { WhyB = Why.BRetreat; return true; } // a worm's trail sweeps around its target: bystanders keep clear of him, he runs a long leg
			if (DanceMode >= 1 && SoldierNPC.MobilityMode >= 1 && !flame && (LevyUtil.IsBossNpc(target) || target.damage >= LevyConstants.StrafeDangerDamage)) DanceLift(seg);

			// leaving a retreat takes a little extra room (hysteresis), so the body does not stutter on the standoff line
			float standoffNow = KeepAwayFor(_threatIdx, standoff) + (_engMode == EngageMode.Retreat ? LevyConstants.StandoffHysteresisTiles : 0f);
			if (_threatIdx >= 0 && _threatTiles < standoffNow)
			{
				float away = AwayDir(Main.npc[_threatIdx].Center);
				if (LevyUtil.IsBossNpc(Main.npc[_threatIdx]) || Main.npc[_threatIdx].damage >= LevyConstants.StrafeDangerDamage) away = EscapeDir(away, Main.npc[_threatIdx], now);
				Vector2 step = new Vector2(NPC.Center.X + away * LevyConstants.KiteStepAwayTiles * LevyConstants.TilePx, NPC.Center.Y);
				ApplyChaseClamp(ref step);
				_engMode = EngageMode.Retreat; WhyB = Why.BRetreat;
				if (_perchActive) AbandonPerch(now); // the standoff outranks the climb to a better spot
				SetGoal(step);
				return true;
			}
			if (_engMode == EngageMode.Retreat) ClearGoal();

			// Against a boss or a hard hitter a player works the platform rows: up out of a ground charge, down out of a sweep (in reach or not)
			if (SoldierNPC.PlatMode >= 1 && SoldierNPC.MobilityMode >= 1 && !(WantsAltitude || _aerial) && (LevyUtil.IsBossNpc(target) || target.damage >= LevyConstants.StrafeDangerDamage) && TickPlatformPerch(now)) { WhyB = Why.BPlatform; return true; }

			float dT = Aiming.TilesToHitbox(NPC.Center, seg);
			bool los = HasFiringLine(seg);
			// the same buffered reach the fire gate uses; a flamethrower holds only once inside its close-in range (no open-fire buffer), otherwise it keeps walking in
			bool inReach = dT <= range * (flame ? 1f : FireBuffer) * LevyConstants.ShootableRangeFrac;
			if (!(inReach && !los) || target.whoAmI != _noLosTarget) _noLosSinceTick = -1; // the line is back (or a new target): the blocked clock restarts

			if (inReach && los)
			{
				// Aloft the aerial system owns position; on the ground, first look for better footing, then for elbow room.
				bool aloft = WantsAltitude || _aerial;
				if (_perchActive && _perchAir)
				{
					// a gear climb under way: an airborne target takes priority over it; otherwise the climb is flown to its end
					if (WantsAltitude) AbandonPerch(now);
					else
					{
						if (TryPerch(target, seg, range, standoff, now)) { WhyB = Why.BPerch; return true; }
						// arrived (or abandoned) while still airborne: let it settle onto the perch rather than strafe in mid-air
						if (NPC.velocity.Y != 0f) { _engMode = EngageMode.Hold; WhyB = Why.BPerchSettle; ClearGoal(); return true; }
					}
					aloft = WantsAltitude || _aerial;
				}
				else if (!aloft && !RowHolding(now) && TryPerch(target, seg, range, standoff, now)) { WhyB = Why.BPerch; return true; }
				if (_engMode == EngageMode.Approach) ClearGoal();
				_engMode = EngageMode.Hold;
				if (!aloft && _crowdCount > 0 && now >= _nudgeNextTick && TryDisperseStep(seg, range, standoff, now)) return true;
				// In the pocket: a small lateral shuffle every other think, only with room to spare past the standoff.
				// Against a boss or a hard hitter a player never stands still: the strafe runs on every think, with longer steps and the odd short hop. Aim and fire rate are untouched.
				bool danger = SoldierNPC.MobilityMode >= 1 && (LevyUtil.IsBossNpc(target) || target.damage >= LevyConstants.StrafeDangerDamage);
				if (danger && !aloft && TickPlatformPerch(now)) { WhyB = Why.BPlatform; return true; }
				if (danger && DanceMode >= 1 && DOn(16) && BossDance(seg, range, standoff, now)) return true;   // a flier keeps the air strafe below: the ground dance's long legs ran wing users into the boss
				if (!danger && (_thinkCount & 1) != 0) { WhyB = Why.BOddThink; return true; }
				if (_threatTiles < standoff + LevyConstants.StrafeMarginTiles) { WhyB = Why.BStandoffNoStrafe; return true; }
				float side = danger ? ((_thinkCount / 3) & 1) == 0 ? 1f : -1f : ((_thinkCount >> 1) & 1) == 0 ? 1f : -1f;
				int strafeTiles = danger ? LevyConstants.StrafeTiles * 2 : LevyConstants.StrafeTiles;
				if (danger && !aloft && NPC.velocity.Y == 0f && (_thinkCount % 5) == 0 && !LavaAhead((int)side)) TryJump(2);
				Vector2 shuffle;
				if (aloft) shuffle = new Vector2(NPC.Center.X + side * strafeTiles * LevyConstants.TilePx, NPC.Center.Y);
				else if (!FindSafeStep((int)side, strafeTiles, seg.Center, range, standoff, false, out shuffle, StrafeMinStepTiles)
					&& !FindSafeStep(-(int)side, strafeTiles, seg.Center, range, standoff, false, out shuffle, StrafeMinStepTiles)) { WhyB = Why.BLedgeNoStep; return true; } // a ledge edge: stay put
				WhyB = aloft ? Why.BAirStrafe : Why.BStrafe;
				ApplyChaseClamp(ref shuffle);
				SetGoal(shuffle);
				return true;
			}

			// In reach but behind cover: after a short debounce look for another ANGLE (higher ground / a flank with a firing line, outside the
			// standoff) instead of walking at the target; with none reachable it falls through to the plain approach search below.
			if (inReach && !los)
			{
				if (_noLosSinceTick < 0) { _noLosSinceTick = now; _noLosTarget = target.whoAmI; }
				bool debounced = now - _noLosSinceTick >= LevyConstants.CoverLosDebounceTicks;
				bool aloft = WantsAltitude || _aerial;
				if (!aloft)
				{
					if (!debounced && !_perchActive)
					{
						if (_engMode == EngageMode.Approach) return true; // already walking somewhere: let it finish; a blink of lost line changes nothing
						_engMode = EngageMode.Hold; WhyB = Why.BNoLos;
						return true; // wait out the debounce on the spot (the line often comes back as the target moves)
					}
					if (TryPerch(target, seg, range, standoff, now, true)) { WhyB = Why.BPerch; return true; }
				}
			}

			if (_perchActive) AbandonPerch(now); // out of reach or no line from here: the approach search takes over

			// A soldier with wings or rocket boots whose target hangs in the air takes to the air first. That costs no search at all, and a ground search cannot
			// do better against a target that far overhead.
			if (TryAerialPursuit(seg, range, standoff)) return true;

			if (FindEngageSpot(target, seg, range, standoff, now, out Vector2 spot))
			{
				ApplyChaseClamp(ref spot);
				_engMode = EngageMode.Approach; _engPathOk = true; WhyB = Why.BApproach;
				SetGoal(spot);
				return true;
			}
			// The army's path searches for this tick are used up: the target is neither reachable nor unreachable yet. Keep it (it is NOT written off), carry on walking if a route is
			// already under way, and ask again at the next think.
			if (_spotDeferred)
			{
				if (_engMode != EngageMode.Approach) _engMode = EngageMode.Hold;
				WhyB = Why.BDeferred; return true;
			}
			// No route to a firing line (or the target is across a gap out of reach): stand here rather than walk into the gap.
			if (_engMode == EngageMode.Approach) ClearGoal();
			_engMode = EngageMode.Hold; WhyB = Why.BNoRoute;
			return false;
		}

		/// <summary>A shot from the muzzle would reach the segment (projectiles that ignore tiles always can).</summary>
		private bool HasFiringLine(NPC seg) => ShotIgnoresTiles() || LineClear(WeaponUse.Muzzle(this), seg.Center);

		/// <summary>
		/// Somewhere to stand that is inside reach, outside the standoff, has a firing line to the target and can be walked to.
		/// A handful of candidates on the line from the target toward us (shifted sideways by this soldier's own slot so a squad
		/// does not converge on one tile), each SCORED (<see cref="SpotMerit"/>: height, ledge, platform, travel, crowding); the best
		/// get one path search each, in score order. The answer is cached per target for EngageSpotRecheckTicks.
		/// Against a target far overhead that line runs through the sky, so a sample with no footing near it gets the footing found
		/// straight below it (<see cref="FootingBelow"/>): the soldier closes on the target along the ground, and the higher footing wins.
		/// </summary>
		private bool FindEngageSpot(NPC target, NPC seg, float range, float standoff, int now, out Vector2 spot)
		{
			if (_spotTarget == target.whoAmI && now - _spotTick < LevyConstants.EngageSpotRecheckTicks) { spot = _spot; return _spotValid; }
			// A new search is due. It builds candidates and path-searches them, and the whole army only gets a few milliseconds of that per tick (LevyConstants.Targeting.PathSearchBudgetMicros):
			// once the tick's account is used up a new search waits for the next think. Meanwhile keep walking to the last good spot for this target if there is one, else report "not
			// decided yet" (the caller neither writes the target off nor gives up on it). A search that has started always finishes: cutting it short would throw its work away and repeat it.
			if (!SearchMayStart())
			{
				// (the old answer is only trusted while it is not much older than the recheck interval: a spot from long ago may no longer face the target)
				if (_spotTarget == target.whoAmI && _spotValid && now - _spotTick < 2 * LevyConstants.EngageSpotRecheckTicks) { spot = _spot; return true; }
				spot = default; _spotDeferred = true; return false;
			}
			HangWatch.Brain(NPC.whoAmI, 6);
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			bool found = SearchEngageSpot(target, seg, range, standoff, now, out spot);
			ChargeSearch(System.Diagnostics.Stopwatch.GetTimestamp() - t0);
			return found;
		}

		/// <summary>The search itself (see <see cref="FindEngageSpot"/>, which caches its answer and meters its cost).</summary>
		private bool SearchEngageSpot(NPC target, NPC seg, float range, float standoff, int now, out Vector2 spot)
		{
			_spotTarget = target.whoAmI; _spotTick = now; _spotValid = false; _spot = default;
			spot = default;

			Vector2 tc = seg.Center;
			Vector2 toUs = NPC.Center - tc;
			if (toUs.LengthSquared() < 1f) toUs = new Vector2(NPC.direction == 0 ? 1f : -NPC.direction, 0f);
			toUs.Normalize();
			float holdMax = HoldMaxTiles(range, BossRangeMult(target));
			float nearest = Math.Min(standoff + 2f, holdMax);
			int n = Math.Max(2, LevyConstants.EngageSpotCandidates);
			bool ignoresTiles = ShotIgnoresTiles();
			bool overhead = IsOverhead(tc);
			GatherFriends();
			float slotPx = SlotOffsetTiles(0f, LevyConstants.DispersionSpreadTiles * SpreadMult) * LevyConstants.TilePx;
			for (int pass = 0; pass < 2; pass++)
			{
				// pass 0 fans out by slot; pass 1 (only if the shifted points found nothing at all) is the plain line
				if (pass == 1 && (slotPx == 0f || _candN > 0)) break;
				float shift = pass == 0 ? slotPx : 0f;
				_candN = 0;
				for (int k = 0; k < n; k++)
				{
					float distTiles = MathHelper.Lerp(holdMax, nearest, k / (float)(n - 1));
					Vector2 pt = tc + toUs * distTiles * LevyConstants.TilePx;
					pt.X += shift;
					int px = (int)(pt.X / 16f), py = (int)(pt.Y / 16f);
					if (!TileNav.NearestStandable(px, py, LevyConstants.EngageSpotSearchRadius, out Point tile)
						&& !(overhead && FootingBelow(px, py, LevyConstants.Movement.OverheadDropScanTiles, out tile))) continue;
					Vector2 bottom = TileNav.BottomCentre(tile.X, tile.Y);
					if (!SpotFires(bottom, tc, range, standoff, LevyConstants.ShootableRangeFrac, 0f, ignoresTiles)) continue;
					if (overhead && !WithinChaseClamp(bottom)) continue; // a spot the order's leash would drag into mid-air is no spot (the perch search filters the same way)
					InsertCandidate(bottom, SpotMerit(bottom, tc, overhead), n);
				}
				int checks = 0;
				for (int i = 0; i < _candN; i++)
				{
					Vector2 bottom = _candPos[i];
					bool here = Vector2.Distance(NPC.Bottom, bottom) < 2f * LevyConstants.TilePx;
					if (!here)
					{
						// against an overhead target the spots are speculative (footing under the sky, not on the line to it): fewer, cheaper checks than the usual ones
						if (overhead && checks >= LevyConstants.Movement.OverheadApproachPathChecks) break;
						checks++;
						if (!Pathfinder.FindPath(NPC.Bottom, bottom, Abilities, _probePath, overhead ? LevyConstants.Movement.OverheadPathMaxNodes : LevyConstants.Movement.PathMaxNodes)) continue;
					}
					_spot = bottom; _spotValid = true; spot = bottom;
					return true;
				}
			}
			return false;
		}

		// =====================================================================================================
		// 4b. Tactical positioning: high ground (perch) and dispersion
		// =====================================================================================================

		/// <summary>This soldier's stable fraction in [0,1): a golden-ratio sequence over the body index, so neighbouring indices land far apart.</summary>
		private float SlotFrac(float salt) => SlotFracOf(NPC.whoAmI, salt);

		private static float SlotFracOf(int whoAmI, float salt)
		{
			float f = (whoAmI + 1) * LevyConstants.SlotGoldenStep + salt;
			return f - MathF.Floor(f);
		}

		/// <summary>This soldier's stable offset in [-spread, +spread) tiles.</summary>
		private float SlotOffsetTiles(float salt, float spreadTiles) => (SlotFrac(salt) - 0.5f) * 2f * spreadTiles;

		/// <summary>Deterministic per-soldier, per-tile noise in [-PerchJitter/2, +PerchJitter/2].</summary>
		private float TileJitter(int x, int y)
		{
			uint h = unchecked((uint)(NPC.whoAmI * HashMulId) ^ (uint)(x * HashMulX) ^ (uint)(y * HashMulY));
			h ^= h >> 13; h = unchecked(h * HashMix); h ^= h >> 16;
			return ((h & 0xFFFFu) / 65535f - 0.5f) * LevyConstants.PerchJitter;
		}

		/// <summary>Adds one friendly soldier in the crowding box to the push read by <see cref="TryDisperseStep"/>.</summary>
		private void AccumulateCrowd(NPC other)
		{
			float tilePx = LevyConstants.TilePx;
			float dx = other.Center.X - NPC.Center.X;
			float adx = Math.Abs(dx);
			float gapPx = LevyConstants.DispersionMinGapTiles * SpreadMult * tilePx;
			if (adx >= gapPx || Math.Abs(other.Bottom.Y - NPC.Bottom.Y) >= LevyConstants.DispersionVerticalTiles * tilePx) return;
			float weight = Math.Max(0.1f, 1f - adx / gapPx);
			float away = adx < 1f ? (NPC.whoAmI < other.whoAmI ? -1f : 1f) : (dx > 0f ? -1f : 1f); // exactly stacked: the lower index yields left
			_crowdAway += away * weight; _crowdCount++;
			_crowdNearestTiles = Math.Min(_crowdNearestTiles, adx / tilePx);
		}

		/// <summary>Friendly soldiers near enough to matter for crowding a perch; a soldier already travelling counts at its destination.</summary>
		private void GatherFriends()
		{
			_friendN = 0; _friendClimbers = 0; _friendHigher = 0;
			float highPx = LevyConstants.AirPerchMinRiseTiles * LevyConstants.TilePx;
			float reachPx = (LevyConstants.PerchSearchRadiusTiles + LevyConstants.DispersionSpacingTiles * SpreadMult) * LevyConstants.TilePx;
			for (int i = 0; i < Main.maxNPCs && _friendN < _friendPos.Length; i++)
			{
				var o = Main.npc[i];
				if (!o.active || i == NPC.whoAmI || o.type != NPC.type || Math.Abs(o.Center.X - NPC.Center.X) > reachPx) continue;
				if (o.ModNPC is not SoldierNPC f || f.Record == null || f.State == SoldierState.Dead) continue;
				// a friend already walking to a spot counts at its destination, so a squad takes different spots instead of funnelling to one
				if (f._perchActive && f._perchAir) _friendClimbers++;
				if (o.Bottom.Y < NPC.Bottom.Y - highPx) _friendHigher++;
				_friendPos[_friendN++] = f._perchActive ? f._perchGoal : f._engMode == EngageMode.Approach && f._engPathOk && f.HasMoveGoal ? f.MoveGoal : o.Bottom;
			}
		}

		/// <summary>Merit lost to friends standing on or near a spot (same height band only).</summary>
		private float CrowdPenalty(Vector2 bottom)
		{
			float tilePx = LevyConstants.TilePx, pen = 0f;
			float spacingPx = LevyConstants.DispersionSpacingTiles * SpreadMult * tilePx, bandPx = LevyConstants.DispersionVerticalTiles * tilePx;
			for (int i = 0; i < _friendN; i++)
			{
				float dx = Math.Abs(_friendPos[i].X - bottom.X);
				if (dx >= spacingPx || Math.Abs(_friendPos[i].Y - bottom.Y) >= bandPx) continue;
				pen += LevyConstants.DispersionCrowdPenalty * (1f - dx / spacingPx);
			}
			return pen;
		}

		/// <summary>The target's centre hangs at least OverheadTargetMinTiles above this soldier's feet: far enough up that the climb is worth scoring and the sky-line sampling cannot find footing.</summary>
		private bool IsOverhead(Vector2 tc) => (NPC.Bottom.Y - tc.Y) / LevyConstants.TilePx >= LevyConstants.Movement.OverheadTargetMinTiles;

		/// <summary>
		/// Footing under a point in mid-air: in column <paramref name="x"/> or the one either side, the first standable tile going down (the highest of the three),
		/// stopping where a column enters solid ground, so it never reports a cave floor. Used for the samples of a line that runs through the sky.
		/// </summary>
		private static bool FootingBelow(int x, int y, int maxDrop, out Point found)
		{
			int bestY = int.MaxValue, bestX = x;
			for (int k = 0; k < 3; k++)
			{
				int cx = x + (k == 0 ? 0 : k == 1 ? 1 : -1);
				for (int ty = y; ty <= y + maxDrop && ty < bestY; ty++)
				{
					if (!TileNav.InBounds(cx, ty) || TileNav.IsSolid(cx, ty)) break;
					if (TileNav.IsFloor(cx, ty + 1) && TileNav.IsStandable(cx, ty)) { bestY = ty; bestX = cx; break; }
				}
			}
			found = new Point(bestX, bestY == int.MaxValue ? y : bestY);
			return bestY != int.MaxValue;
		}

		/// <summary>
		/// How good a spot to shoot from is (higher is better), ignoring range and line of sight: height over the target, a ledge over
		/// open ground below, a platform underfoot, minus the walk there and any friends already standing around it, plus per-soldier
		/// noise that splits near-equal spots between soldiers. <see cref="GatherFriends"/> must have run for this search.
		/// Height counts up to PerchElevationCapTiles under the target's level and keeps counting (at OverheadElevationWeight) beyond that, so against a
		/// target far overhead every tile of climb still scores. With <paramref name="overhead"/> a spot steeper than a soldier on foot can climb loses merit
		/// (the walk there would fail), so the shortlist favours slopes and ledges the path search can actually reach.
		/// </summary>
		private float SpotMerit(Vector2 bottom, Vector2 tc, bool overhead = false)
		{
			float tilePx = LevyConstants.TilePx;
			float bodyY = bottom.Y - BodyHeight * 0.5f;
			float cap = LevyConstants.PerchElevationCapTiles;
			float elevation = (tc.Y - bodyY) / tilePx; // tiles the spot's body sits above (+) or below (-) the target's centre
			float merit = LevyConstants.PerchElevationWeight * MathHelper.Clamp(elevation, -cap, cap);
			if (elevation < -cap) merit -= LevyConstants.Movement.OverheadElevationWeight * (-cap - elevation);
			if (overhead)
			{
				float rise = (NPC.Bottom.Y - bottom.Y) / tilePx;
				if (rise > 0f)
				{
					// what this body can climb: its jump (a kit's gear reach for a flier) plus a gentle slope's worth per column of distance
					float climb = HasFlightKit ? Math.Max(Abilities.JumpTiles, AerialMaxReachTiles * LevyConstants.AirPerchReachUseFrac) : Abilities.JumpTiles;
					float excess = rise - climb - Math.Abs(bottom.X - NPC.Bottom.X) / tilePx * LevyConstants.Movement.WalkClimbTilesPerColumn;
					if (excess > 0f) merit -= LevyConstants.Movement.SteepClimbPenalty * excess;
				}
			}
			Point feet = TileNav.FeetTile(bottom);
			int below = TileNav.DropDepth(feet.X, feet.Y + 1); // empty tiles under this floor before the next one; -1 none within the scan, -2 lava
			float gap = below == -1 ? LevyConstants.PerchLedgeCapTiles : below < 0 ? 0f : Math.Min(below, LevyConstants.PerchLedgeCapTiles);
			merit += LevyConstants.PerchLedgeWeight * gap;
			if (TileNav.IsPlatform(feet.X, feet.Y + 1)) merit += LevyConstants.PerchPlatformBonus;
			merit -= LevyConstants.PerchTravelCostPerTile * Vector2.Distance(NPC.Bottom, bottom) / tilePx;
			merit -= CrowdPenalty(bottom);
			merit += TileJitter(feet.X, feet.Y);
			return merit;
		}

		/// <summary>The spot is inside reach (x rangeFrac), past the standoff (+ margin) and, unless the shot ignores tiles, has a firing line.</summary>
		private bool SpotFires(Vector2 bottom, Vector2 tc, float range, float standoff, float rangeFrac, float standoffMargin, bool ignoresTiles, bool checkLos = true)
		{
			Vector2 body = bottom - new Vector2(0f, BodyHeight * 0.5f);
			float d = Vector2.Distance(body, tc) / LevyConstants.TilePx;
			if (d > range * rangeFrac || d < standoff + standoffMargin) return false;
			if (_mimicNearValid && Vector2.Distance(bottom, _mimicNearPos) < LevyConstants.MimicKeepAwayTiles * LevyConstants.TilePx) return false; // never pick a spot beside a sleeping mimic
			return !checkLos || ignoresTiles || LineClear(body, tc);
		}

		/// <summary>Keeps the best <paramref name="cap"/> candidates sorted by score (descending); duplicates are dropped.</summary>
		private static void InsertCandidate(Vector2 pos, float score, int cap)
		{
			for (int i = 0; i < _candN; i++) if (Vector2.DistanceSquared(_candPos[i], pos) < 1f) return;
			int at = _candN;
			while (at > 0 && _candScore[at - 1] < score) at--;
			if (at >= cap) return;
			for (int j = Math.Min(_candN, cap - 1); j > at; j--) { _candPos[j] = _candPos[j - 1]; _candScore[j] = _candScore[j - 1]; }
			_candPos[at] = pos; _candScore[at] = score;
			_candN = Math.Min(_candN + 1, cap);
		}

		/// <summary>A chosen spot must be where the order lets this soldier stand (hold radius, post, settlement, commander leash).</summary>
		private bool WithinChaseClamp(Vector2 bottom)
		{
			Vector2 g = bottom;
			ApplyChaseClamp(ref g);
			return Vector2.DistanceSquared(g, bottom) < 4f;
		}

		private void AbandonPerch(int now)
		{
			_perchActive = false; _perchAir = false;
			_perchNextTick = Math.Max(_perchNextTick, now + LevyConstants.PerchFailCooldownTicks);
			if (_engMode == EngageMode.Approach) ClearGoal();
		}

		/// <summary>
		/// High ground. Called while the soldier can already shoot from where it stands. Scores its own footing against standable
		/// tiles in a box around it (every PerchColumnStepTiles-th column, PerchMaxRiseTiles up to PerchMaxDropTiles down), keeps the
		/// best few that are inside reach, past the standoff and within the order's leash, and relocates to the first of them (by score)
		/// that has a firing line and a walkable path, but only when it beats the current footing by PerchMinImprovement. Evaluated at
		/// most once per EngageSpotRecheckTicks, then PerchRelocateCooldownTicks after a decision and PerchSettleTicks after arriving.
		/// Returns true while a relocation is under way (the goal is set). Never called aloft or while backing off.
		/// With <paramref name="cover"/> (the target is in reach but the line is blocked) the same machinery hunts a firing ANGLE instead:
		/// a wider box, every candidate must already have a line to the target, no improvement over the current footing is needed (it has none),
		/// and the search is throttled by CoverFailCooldownTicks / CoverRelocateCooldownTicks. Candidates stay past the standoff, so it never closes to melee.
		/// </summary>
		private bool TryPerch(NPC target, NPC seg, float range, float standoff, int now, bool cover = false)
		{
			float tilePx = LevyConstants.TilePx;
			Vector2 tc = seg.Center;
			if (_perchActive)
			{
				bool air = _perchAir;
				// a gear climb has arrived once the feet are over the perch surface (it then lets go and settles onto it)
				bool arrived = Math.Abs(NPC.Bottom.X - _perchGoal.X) < LevyConstants.PerchArriveXTiles * tilePx
					&& (air ? NPC.Bottom.Y <= _perchGoal.Y + LevyConstants.AirPerchArriveBelowPx
						: Math.Abs(NPC.Bottom.Y - _perchGoal.Y) < LevyConstants.PerchArriveYTiles * tilePx);
				if (arrived)
				{
					_perchActive = false; _perchAir = false;
					_perchNextTick = Math.Max(_perchNextTick, now + (air ? LevyConstants.AirPerchSettleTicks : LevyConstants.PerchSettleTicks));
					return false;
				}
				bool stalled = !air && now - _perchStartTick > LevyConstants.PerchStallGraceTicks && _blockedHard && _path.Count == 0 && _pathFailTimer > 0;
				// a gear climb that never left the ground, ran out of flight budget, or took too long is written off
				bool airFailed = air && (_aerialSpent || (NPC.velocity.Y == 0f && !_aerial && now - _perchStartTick > LevyConstants.AirPerchLaunchGraceTicks));
				bool timedOut = now - _perchStartTick > (air ? LevyConstants.AirPerchTimeoutTicks : LevyConstants.PerchTravelTimeoutTicks);
				if (target.whoAmI != _perchTarget || stalled || airFailed || timedOut
					|| !SpotFires(_perchGoal, tc, range, standoff, LevyConstants.ShootableRangeFrac, 0f, ShotIgnoresTiles()))
				{
					// a walk that stalled or never got there was a perch this body cannot reach: do not offer it again for a while
					if (!air && (stalled || timedOut)) MarkBadPerch(TileNav.FeetTile(_perchGoal), now);
					AbandonPerch(now);
					return false;
				}
				_engMode = EngageMode.Approach; _engPathOk = !air; // a gear climb is flown straight at the perch, not routed over the ground
				if (air) { WantsAltitude = true; _altWhy = 3; AltitudeBottomY = _perchGoal.Y - LevyConstants.AirPerchHoverAboveTiles * tilePx; }
				SetGoal(_perchGoal);
				return true;
			}

			if (cover)
			{
				if (now < _coverNextTick) return false;
				if (NPC.velocity.Y != 0f) return false; // only judge footing while standing on it
				if (!SearchMayStart()) return false;    // the army's search time for this tick is used up: the search waits for the next think (its timer is left untouched)
				_coverNextTick = now + LevyConstants.CoverFailCooldownTicks; // provisional; a found angle extends it below
			}
			else
			{
				if (_perchNextTick < 0) { _perchNextTick = now + (int)(SlotFrac(SlotSaltPhase) * LevyConstants.EngageSpotRecheckTicks); return false; } // stagger the first look
				if (now < _perchNextTick) return false;
				if (!SearchMayStart()) return false;    // as above: not this tick, ask again at the next think
				_perchNextTick = now + LevyConstants.EngageSpotRecheckTicks;
				if (NPC.velocity.Y != 0f) return false; // only judge footing while standing on it
			}

			HangWatch.Brain(NPC.whoAmI, 7);
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			bool relocating = PerchSearch(target, tc, range, standoff, now, cover);
			ChargeSearch(System.Diagnostics.Stopwatch.GetTimestamp() - t0);
			return relocating;
		}

		/// <summary>
		/// The candidate scan and path vetting of <see cref="TryPerch"/> (its cooldowns are already booked; the cost is metered by the caller).
		/// Against a target far overhead (<see cref="IsOverhead"/>) the open high-ground search looks further, keeps more candidates and vets them
		/// with a capped path search (a failed one is cheap); every perch a path search could not reach is remembered, so the next search tries the next
		/// best instead of failing the same cliff top again. A spot only enters the shortlist once it has a firing line from where it stands.
		/// </summary>
		private bool PerchSearch(NPC target, Vector2 tc, float range, float standoff, int now, bool cover)
		{
			float tilePx = LevyConstants.TilePx;
			GatherFriends();
			bool ignoresTiles = ShotIgnoresTiles();
			bool overhead = IsOverhead(tc);   // height keeps paying and spots too steep to walk are discounted
			bool wide = overhead && !cover;   // the open high-ground search against such a target looks further, keeps more and vets cheaply
			float current = SpotMerit(NPC.Bottom, tc, overhead);
			float need = current + LevyConstants.PerchMinImprovement;
			// already well above the target: only a clear win is worth the walk (no pointless climbing)
			if ((tc.Y - (NPC.Bottom.Y - BodyHeight * 0.5f)) / tilePx >= LevyConstants.PerchGoodElevationTiles) need += LevyConstants.PerchGoodSpotExtraImprovement;
			if (cover) need = float.NegativeInfinity;
			Point feet = TileNav.FeetTile(NPC.Bottom);
			int r = cover ? LevyConstants.CoverSearchRadiusTiles : wide ? Math.Max(LevyConstants.PerchSearchRadiusTiles, LevyConstants.Movement.OverheadPerchRadiusTiles) : LevyConstants.PerchSearchRadiusTiles;
			int step = Math.Max(1, LevyConstants.PerchColumnStepTiles);
			int keep = cover ? LevyConstants.CoverCandidates : wide ? LevyConstants.Movement.OverheadPerchCandidates : LevyConstants.PerchCandidates;
			int phase = (int)(SlotFrac(SlotSaltPhase) * step);
			PrepareBadPerches(feet.X);
			_candN = 0;
			for (int cx = feet.X - r + phase; cx <= feet.X + r; cx += step)
			{
				for (int cy = feet.Y - LevyConstants.PerchMaxRiseTiles; cy <= feet.Y + LevyConstants.PerchMaxDropTiles; cy++)
				{
					if (Math.Abs(cx - feet.X) <= 1 && Math.Abs(cy - feet.Y) <= 1) continue;
					if (!TileNav.InBounds(cx, cy) || !TileNav.IsStandable(cx, cy)) continue;
					Vector2 bottom = TileNav.BottomCentre(cx, cy);
					// cover mode wants a firing line from the very first test; the high-ground search checks it once a spot would make the shortlist
					if (!SpotFires(bottom, tc, range, standoff, LevyConstants.PerchRangeFrac, LevyConstants.PerchStandoffMarginTiles, cover ? ignoresTiles : true, cover)) continue;
					if (!WithinChaseClamp(bottom)) continue;
					float merit = SpotMerit(bottom, tc, overhead);
					if (merit < need) continue;
					if (!cover)
					{
						if (_candN >= keep && merit <= _candScore[_candN - 1]) continue; // would not make the shortlist: no line-of-sight test for it
						if (IsBadPerch(cx, cy, now)) continue;
						if (!SpotFires(bottom, tc, range, standoff, LevyConstants.PerchRangeFrac, LevyConstants.PerchStandoffMarginTiles, ignoresTiles)) continue; // a firing line from the spot itself
					}
					InsertCandidate(bottom, merit, keep);
				}
			}

			int pathChecks = 0;
			int maxChecks = cover ? LevyConstants.CoverPathChecks : wide ? LevyConstants.Movement.OverheadPerchPathChecks : LevyConstants.PerchPathChecks;
			int nodeCap = wide ? LevyConstants.Movement.OverheadPathMaxNodes : LevyConstants.Movement.PathMaxNodes;
			for (int i = 0; i < _candN; i++)
			{
				Vector2 bottom = _candPos[i];
				// Walkable (or flyable) by the path search, else - in the open high-ground search only - reachable on the soldier's own gear.
				bool viaAir = false;
				if (pathChecks < maxChecks)
				{
					pathChecks++;
					if (!Pathfinder.FindPath(NPC.Bottom, bottom, Abilities, _probePath, nodeCap))
					{
						if (cover || !AirPerchFeasible(bottom, _candScore[i], need))
						{
							if (!cover) MarkBadPerch(TileNav.FeetTile(bottom), now); // out of this body's reach: the next search starts below it
							continue;
						}
						viaAir = true;
					}
				}
				else if (cover || !AirPerchFeasible(bottom, _candScore[i], need)) continue;
				else viaAir = true;
				_perchActive = true; _perchAir = viaAir; _perchGoal = bottom; _perchTarget = target.whoAmI; _perchStartTick = now;
				_perchNextTick = now + LevyConstants.PerchRelocateCooldownTicks;
				if (cover) _coverNextTick = now + LevyConstants.CoverRelocateCooldownTicks;
				_engMode = EngageMode.Approach; _engPathOk = !viaAir;
				if (viaAir) { WantsAltitude = true; _altWhy = 3; AltitudeBottomY = bottom.Y - LevyConstants.AirPerchHoverAboveTiles * tilePx; }
				SetGoal(bottom);
				return true;
			}
			// the vetting found nothing walkable: the shortlist is remembered as out of reach, and the next look waits a little longer than the usual recheck
			if (wide && pathChecks > 0) _perchNextTick = Math.Max(_perchNextTick, now + LevyConstants.Movement.OverheadFailRecheckTicks);
			return false;
		}

		/// <summary>Forgets the unreachable perches once this soldier has moved well away from the patch of ground they were recorded on (a cliff top out of reach from the valley may be easy from the hill).</summary>
		private void PrepareBadPerches(int feetX)
		{
			if (_perchBadAnchorX != int.MinValue && Math.Abs(feetX - _perchBadAnchorX) > LevyConstants.Movement.PerchBadForgetMoveTiles) ForgetBadPerches();
		}

		private void ForgetBadPerches()
		{
			for (int k = 0; k < _perchBadUntil.Length; k++) _perchBadUntil[k] = 0;
			_perchBadAnchorX = int.MinValue;
		}

		/// <summary>True while a perch within PerchBadRadiusTiles of (<paramref name="tx"/>, <paramref name="ty"/>) is remembered as out of this body's reach.</summary>
		private bool IsBadPerch(int tx, int ty, int now)
		{
			for (int k = 0; k < _perchBadUntil.Length; k++)
				if (now < _perchBadUntil[k] && Math.Abs(_perchBadTile[k].X - tx) <= LevyConstants.Movement.PerchBadRadiusTiles && Math.Abs(_perchBadTile[k].Y - ty) <= LevyConstants.Movement.PerchBadRadiusTiles) return true;
			return false;
		}

		/// <summary>Remembers a perch (feet tile) as out of reach; the entry that runs out first makes room.</summary>
		private void MarkBadPerch(Point tile, int now)
		{
			int feetX = TileNav.FeetTile(NPC.Bottom).X;
			PrepareBadPerches(feetX);
			if (_perchBadAnchorX == int.MinValue) _perchBadAnchorX = feetX;
			int slot = 0;
			for (int k = 1; k < _perchBadUntil.Length; k++) if (_perchBadUntil[k] < _perchBadUntil[slot]) slot = k;
			_perchBadTile[slot] = tile; _perchBadUntil[slot] = now + LevyConstants.Movement.PerchBadMemoryTicks;
		}

		/// <summary>
		/// A high-ground spot no ground path reaches but this soldier's own gear can: it has a flight kit with the budget and relaunch cooldown
		/// intact, the spot is a clear win (merit beats the footing by AirPerchExtraMerit on top of the usual improvement), it sits between
		/// AirPerchMinRiseTiles and the kit's computed reach above the feet (so extra jumps get low ledges, wings and rocket boots real height) and
		/// not far across, a lane to it is open (straight up then across, or across then up), this soldier is one of the stable fraction that ever
		/// climbs, and the squad has room for it (few already climbing, few already standing clearly higher). All of that keeps the line a line.
		/// </summary>
		private bool AirPerchFeasible(Vector2 bottom, float merit, float need)
		{
			if (!HasFlightKit || _aerialSpent || _aerialCooldown > 0) return false;
			if (merit < need + LevyConstants.AirPerchExtraMerit) return false;
			if (SlotFrac(SlotSaltClimb) >= LevyConstants.AirPerchAppetite) return false;
			float tilePx = LevyConstants.TilePx;
			float rise = (NPC.Bottom.Y - bottom.Y) / tilePx;
			if (rise < LevyConstants.AirPerchMinRiseTiles || rise > LevyConstants.PerchMaxRiseTiles) return false;
			if (rise > AerialMaxReachTiles * LevyConstants.AirPerchReachUseFrac) return false;
			if (Math.Abs(bottom.X - NPC.Bottom.X) > LevyConstants.AirPerchMaxDxTiles * tilePx) return false;
			if (_friendN > 0)
			{
				int maxClimbers = Math.Max(1, (int)MathF.Ceiling(_friendN * LevyConstants.AirPerchMaxClimbingFrac));
				int maxHigh = Math.Max(1, (int)MathF.Ceiling(_friendN * LevyConstants.AirPerchMaxHighFrac));
				if (_friendClimbers >= maxClimbers || _friendHigher >= maxHigh) return false;
			}
			Point a = TileNav.FeetTile(NPC.Bottom), b = TileNav.FeetTile(bottom);
			return (BodyColumnClear(a.X, b.Y, a.Y) && BodyRowClear(b.Y, a.X, b.X))
				|| (BodyRowClear(a.Y, a.X, b.X) && BodyColumnClear(b.X, b.Y, a.Y));
		}

		/// <summary>Every body position in column <paramref name="x"/> from feet row <paramref name="yTop"/> down to <paramref name="yBottom"/> is clear of walls and lava.</summary>
		private static bool BodyColumnClear(int x, int yTop, int yBottom)
		{
			for (int y = yTop; y <= yBottom; y++) if (!TileNav.InBounds(x, y) || !TileNav.IsBodyClear(x, y)) return false;
			return true;
		}

		/// <summary>Every body position in feet row <paramref name="y"/> between the two columns (inclusive) is clear of walls and lava.</summary>
		private static bool BodyRowClear(int y, int x0, int x1)
		{
			int lo = Math.Min(x0, x1), hi = Math.Max(x0, x1);
			for (int x = lo; x <= hi; x++) if (!TileNav.InBounds(x, y) || !TileNav.IsBodyClear(x, y)) return false;
			return true;
		}

		/// <summary>
		/// Elbow room. Steps sideways, away from the friends crowding this soldier, to roughly DispersionSpacingTiles of space, but only
		/// onto firm footing at the same level that is still a legal firing spot (standoff and reach hold). No spot: stays (the perch
		/// search can still move it). Rate-limited by DispersionNudgeCooldownTicks.
		/// </summary>
		private bool TryDisperseStep(NPC seg, float range, float standoff, int now)
		{
			if (Math.Abs(_crowdAway) < 0.01f) return false; // pressed from both sides equally
			int dir = _crowdAway > 0f ? 1 : -1;
			int steps = DisperseSteps();
			if (!FindSafeStep(dir, steps, seg.Center, range, standoff, true, out Vector2 dest)) return false;
			ApplyChaseClamp(ref dest);
			_nudgeNextTick = now + LevyConstants.DispersionNudgeCooldownTicks;
			SetGoal(dest);
			return true;
		}

		/// <summary>Columns one nudge covers: enough to reach the (Spread Out scaled) spacing from the nearest neighbour, capped by the (scaled) nudge length.</summary>
		private int DisperseSteps()
		{
			float m = SpreadMult;
			return Math.Clamp((int)Math.Ceiling(LevyConstants.DispersionSpacingTiles * m - _crowdNearestTiles), 1, (int)Math.Ceiling(LevyConstants.DispersionNudgeMaxTiles * m));
		}

		/// <summary>A standable tile up to <paramref name="maxSteps"/> columns away in <paramref name="dir"/> at the same level (+/- one row); no range or line tests. False if none, so a ledge edge is never stepped off.</summary>
		private bool FindFlatStep(int dir, int maxSteps, out Vector2 dest)
		{
			Point feet = TileNav.FeetTile(NPC.Bottom);
			for (int k = maxSteps; k >= 1; k--)
			{
				int x = feet.X + dir * k;
				for (int row = 0; row < 3; row++)
				{
					int y = feet.Y + (row == 0 ? 0 : row == 1 ? -1 : 1);
					if (!TileNav.InBounds(x, y) || !TileNav.IsStandable(x, y)) continue;
					dest = TileNav.BottomCentre(x, y);
					return true;
				}
			}
			dest = default;
			return false;
		}

		/// <summary>
		/// A standable tile up to <paramref name="maxSteps"/> columns away in <paramref name="dir"/> (the farthest that works) at the same
		/// level (+/- one row) that still satisfies the standoff and reach. False if none, so a ledge edge is never stepped off.
		/// </summary>
		/// <summary>A strafe shorter than this is a shuffle: on a foothold only one or two tiles wide the only step is back onto the tile it just left, so the body ping-pongs on the spot. With no step this long it stands still (and keeps firing).</summary>
		internal static int StrafeMinStepTiles = Environment.GetEnvironmentVariable("LEVY_STRAFEMIN") == "0" ? 1 : 2;

		private bool FindSafeStep(int dir, int maxSteps, Vector2 tc, float range, float standoff, bool checkLos, out Vector2 dest, int minSteps = 1)
		{
			Point feet = TileNav.FeetTile(NPC.Bottom);
			bool ignoresTiles = checkLos && ShotIgnoresTiles();
			for (int k = maxSteps; k >= Math.Max(1, minSteps); k--)
			{
				int x = feet.X + dir * k;
				for (int row = 0; row < 3; row++)
				{
					int y = feet.Y + (row == 0 ? 0 : row == 1 ? -1 : 1);
					if (!TileNav.InBounds(x, y) || !TileNav.IsStandable(x, y)) continue;
					Vector2 bottom = TileNav.BottomCentre(x, y);
					if (!SpotFires(bottom, tc, range, standoff, LevyConstants.ShootableRangeFrac, 0f, ignoresTiles, checkLos)) continue;
					dest = bottom;
					return true;
				}
			}
			dest = default;
			return false;
		}

		/// <summary>
		/// Melee closes on its target. If the direct walk has been refused (gap, wall, lava) and Movement's own path search found no
		/// route either, the target is unreachable: stop pushing at it and leave it alone for a few seconds.
		/// </summary>
		/// <summary>How close a melee soldier closes on its target: the blade reach, or a fraction of the lash's reach for a whip (which never needs to charge).</summary>
		private float MeleeHoldTiles() => Weapon != null && Weapon.IsTethered ? Math.Max(LevyConstants.RangeMelee, Weapon.RangeTiles * Weapon.TetherHoldFraction) : LevyConstants.RangeMelee;

		/// <summary>
		/// Close enough to stop closing. A whip / yoyo / flail holds at a fraction of its reach; a blade / spear / shortsword presses in until the
		/// target's hitbox is at its body (or the centre is near for a small target), so every swing lands.
		/// </summary>
		private bool MeleeInContact(NPC target)
		{
			if (Weapon != null && Weapon.IsTethered) return LevyUtil.WithinTiles(NPC.Center, target.Center, MeleeHoldTiles());
			NPC seg = Aiming.NearestSegment(target, NPC.Center) ?? target;
			float tiles = Aiming.TilesToHitbox(NPC.Center, seg);
			// A blade / spear / shortsword fights from the tip of its reach, not from inside the enemy: a long weapon holds at (reach - 1),
			// a short one keeps a small gap outside its own body (the measure runs from the body centre).
			if (Weapon != null && (Weapon.Family == WeaponFamily.Broadsword || Weapon.Family == WeaponFamily.Spear || Weapon.Family == WeaponFamily.Shortsword))
			{
				int reach = Weapon.MeleeReachTiles;
				if (reach >= LevyConstants.MeleeLongReachTiles) return tiles <= Math.Max(LevyConstants.MeleeContactTiles, reach - 1);
				float bodyHalfTiles = NPC.width * 0.5f / LevyConstants.TilePx;
				if (tiles <= bodyHalfTiles + Math.Min(LevyConstants.MeleeContactTiles, LevyConstants.MeleeShortGapReachFrac * reach)) return true;
				return LevyUtil.WithinTiles(NPC.Center, target.Center, LevyConstants.MeleeCloseCentreTiles);
			}
			if (LevyUtil.WithinTiles(NPC.Center, target.Center, LevyConstants.MeleeCloseCentreTiles)) return true;
			return tiles <= LevyConstants.MeleeContactTiles;
		}

		private void MeleeGoal(NPC target, int now)
		{
			Vector2 goal;
			// Caution first: anything we will not charge (boss / lethal contact) that is inside the caution distance is stepped away from,
			// exactly like the ranged standoff; a target of that kind is never approached, only watched from a distance.
			float cautionNow = KeepAwayFor(_dangerIdx, LevyConstants.MeleeCautionTiles) + (_engMode == EngageMode.Retreat ? LevyConstants.StandoffHysteresisTiles : 0f);
			if (_dangerIdx >= 0 && ValidNpc(_dangerIdx) && _dangerTiles < cautionNow && !(MeleeCommitted && _dangerIdx == target.whoAmI))
			{
				float away = AwayDir(Main.npc[_dangerIdx].Center);
				Vector2 step = new Vector2(NPC.Center.X + away * LevyConstants.KiteStepAwayTiles * LevyConstants.TilePx, NPC.Center.Y);
				ApplyChaseClamp(ref step);
				_engMode = EngageMode.Retreat; _engPathOk = false; WhyB = Why.BRetreat;
				WantsAltitude = false; _altHeld = false;
				SetGoal(step);
				return;
			}
			if (MeleeAvoids(target))
			{
				_engMode = EngageMode.Hold; _engPathOk = false; WhyB = Why.BMeleeAvoid;
				WantsAltitude = false; _altHeld = false;
				// a blade that will not charge a boss still moves like a player under it: long strafe legs, hops, a hover when it can fly
				if (DanceMode >= 1 && SoldierNPC.MobilityMode >= 1 && (LevyUtil.IsBossNpc(target) || target.damage >= LevyConstants.StrafeDangerDamage))
				{
					NPC dseg = Aiming.NearestSegment(target, NPC.Center) ?? target;
					DanceLift(dseg);
					if (BossDance(dseg, 80f, LevyConstants.MeleeCautionTiles, now)) return;
				}
				ClearGoal();
				return;
			}
			UpdateAltitudeIntent(target, 0f, 0f, true);
			// (only a tethered weapon backs off after a hit; a blade / spear / shortsword stays on the target and keeps swinging)
			if (Weapon != null && Weapon.IsTethered && now - LastMeleeHitTick < LevyConstants.MeleeStepBackWindowTicks)
			{
				float sx = NPC.Center.X >= target.Center.X ? 1f : -1f;
				goal = new Vector2(NPC.Center.X + sx * LevyConstants.MeleeStepBackPixels * 2, NPC.Center.Y);
				_engMode = EngageMode.Retreat;
			}
			else if (!MeleeInContact(target))
			{
				if (_blockedHard && _path.Count == 0 && _pathFailTimer > 0)
				{
					MarkUnreachable(TargetIndex, now + LevyConstants.UnreachableIgnoreTicks);
					TargetIndex = -1; _engMode = EngageMode.Hold;
					ClearGoal();
					return;
				}
				// each swordsman aims for its own spot beside the target, within the melee reach, so a squad does not stack on one tile
				goal = target.Center + new Vector2(SlotOffsetTiles(SlotSaltMelee, LevyConstants.DispersionMeleeSpreadTiles * (Record.SpreadOut ? LevyConstants.SpreadOutMult : 1f)) * LevyConstants.TilePx, 0f);
				_engMode = EngageMode.Approach; _engPathOk = true;
			}
			else { _engMode = EngageMode.Hold; WhyB = Why.BMeleeContact; ClearGoal(); return; }
			ApplyChaseClamp(ref goal);
			SetGoal(goal);
		}

		// =====================================================================================================
		// 4c. No-suicide: melee caution, spawn grace, unarmed fallback
		// =====================================================================================================

		/// <summary>
		/// True when touching this hostile would kill or maim the soldier: any boss, or contact damage (after this body's defense, the player
		/// formula) of at least MeleeLethalContactFrac of its CURRENT hit points. Hostile, damaging NPCs only.
		/// </summary>
		private bool IsMeleeLethal(NPC n)
		{
			if (n == null || !n.active || n.friendly || n.damage <= 0) return false;
			if (IsMimicNpc(n)) return true; // chest / biome mimics ambush whatever walks into them, awake or not
			if (n.boss || (n.type >= 0 && n.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[n.type])) return true;
			float hit = Math.Max(1f, n.damage - NPC.defense * 0.5f);
			return hit >= Math.Max(1, NPC.life) * LevyConstants.MeleeLethalContactFrac;
		}

		/// <summary>Chest mimic (aiStyle 25: Mimic, Ice Mimic, Present Mimic) or biome Big Mimic (aiStyle 87), hostile.</summary>
		private static bool IsMimicNpc(NPC n)
			=> n != null && n.active && !n.friendly && !n.townNPC && (n.aiStyle == NPCAIStyleID.Mimic || n.aiStyle == NPCAIStyleID.BiomeMimic);

		/// <summary>A mimic still posing as a chest (ai[0] == 0 until something comes close or it is hurt).</summary>
		private static bool IsDisguisedMimicNpc(NPC n) => IsMimicNpc(n) && n.ai[0] == 0f;

		/// <summary>The distance to keep from the threat/danger NPC: a sleeping mimic is kept out of its wake radius whatever the weapon's own standoff.</summary>
		private static float KeepAwayFor(int idx, float baseTiles)
			=> ValidNpc(idx) && IsDisguisedMimicNpc(Main.npc[idx]) ? Math.Max(baseTiles, LevyConstants.MimicKeepAwayTiles) : baseTiles;

		/// <summary>A melee soldier will not close on this target.</summary>
		private bool MeleeAvoids(NPC target) => target != null && IsMeleeLethal(target) && !MeleeStalled(target);

		/// <summary>The nearest hostile in reach a melee soldier is willing to charge (inside its chase bounds); -1 if none.</summary>
		private int FindSafeMeleeTarget(float rangeTiles, int now)
		{
			int best = -1; float bestSq = rangeTiles * rangeTiles * LevyConstants.TilePx * LevyConstants.TilePx;
			Vector2 c = NPC.Center;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var n = Main.npc[i];
				if (!n.active || n.life <= 0 || i == NPC.whoAmI || SoldierTargeting.IsNeverTarget(n)) continue;
				float dsq = Vector2.DistanceSquared(c, n.Center);
				if (dsq >= bestSq || IsMeleeLethal(n)) continue;
				if (IsUnreachable(i, now)) continue;
				if (!WithinChaseBounds(n, rangeTiles)) continue;
				best = i; bestSq = dsq;
			}
			return best;
		}

		/// <summary>
		/// Spawn grace: for SpawnGraceTicks after binding, the body engages nothing. A hostile inside SpawnGraceKeepAwayTiles is stepped away
		/// from (toward home / the commander when that is the safe way); otherwise it stands. Routed / flee / desert outrank this as usual.
		/// </summary>
		private void ThinkSpawnGrace()
		{
			TargetIndex = -1; _engMode = EngageMode.None; _engPathOk = false; _perchActive = false;
			WantsAltitude = false; _altHeld = false;
			if (State == SoldierState.Engage || State == SoldierState.Resupply || State == SoldierState.Haul) SetState(OrderState());
			if (!StandAway(LevyConstants.SpawnGraceKeepAwayTiles, LevyConstants.SpawnGraceKeepAwayTiles, false)) ClearGoal();
		}

		/// <summary>
		/// No usable weapon: nothing supported in hand (none issued and no sidearm), or the one in hand is dry / out of mana with no
		/// usable sidearm to fall back on. A magic user is only unarmed once its mana has been starved (a momentary dip is not).
		/// A soldier told to hold fire is not unarmed - it still has its weapon.
		/// </summary>
		private bool IsUnarmed(int now)
		{
			if (Record == null || Record.HoldFire) return false;
			if (Weapon == null || !Weapon.Supported) return true;
			if (CanUseHeldWeapon()) return false;
			return Weapon.Family != WeaponFamily.Magic || ManaStarved(now);
		}

		/// <summary>
		/// A soldier with no usable weapon (nothing issued and no sidearm, or the only weapon cannot be used) never advances: with a hostile
		/// inside UnarmedAlertTiles it backs off to UnarmedKeepAwayTiles or heads for its anchor when that is clear, then waits. Returns
		/// true when it took over this think. A soldier that gets a usable weapon (re-arm / issue) is no longer unarmed and resumes at once.
		/// </summary>
		private bool ThinkUnarmed(int now)
		{
			if (!IsUnarmed(now)) return false;
			if (AgentOverlap.Unarmed && AgentBodyOn) { if (_threatIdx >= 0 && _threatTiles <= LevyConstants.UnarmedAlertTiles) AgentOverlap.Hit("AGENTUNARMED"); return false; }   // (agent) an agent body with nothing to fight with stays under its agent's action, or where it stands: the stand-away walked it to its commander, the stand-in at the world spawn (AGENTUNARMED)
			TargetIndex = -1; _engMode = EngageMode.None; _engPathOk = false; _perchActive = false;
			WantsAltitude = false; _altHeld = false;
			if (!StandAway(LevyConstants.UnarmedKeepAwayTiles, LevyConstants.UnarmedAlertTiles, true)) return false;
			if (State == SoldierState.Engage || State == SoldierState.Haul) SetState(OrderState());
			return true;
		}

		/// <summary>
		/// Keeps clear of the nearest threat. Inside <paramref name="keepAwayTiles"/> it steps away (or walks to the anchor - the commander of a
		/// following regular, else the home muster point - when that lies on the safe side and is itself clear of the threat); beyond it, with
		/// <paramref name="returnToAnchor"/>, it walks to a clear anchor, else stands. False (no goal written) when no threat is within
		/// <paramref name="alertTiles"/>.
		/// </summary>
		private bool StandAway(float keepAwayTiles, float alertTiles, bool returnToAnchor)
		{
			if (_threatIdx < 0 || !ValidNpc(_threatIdx) || _threatTiles > alertTiles) return false;
			NPC threat = Main.npc[_threatIdx];
			float tilePx = LevyConstants.TilePx;
			float away = AwayDir(threat.Center);
			bool anchorClear = RoutedAnchor(out Vector2 anchor)
				&& LevyUtil.TileDistance(anchor, threat.Center) >= keepAwayTiles
				&& (Math.Sign(anchor.X - NPC.Center.X) == (int)away || Math.Abs(anchor.X - NPC.Center.X) < tilePx);
			bool anchorArrived = anchorClear && LevyUtil.WithinTiles(NPC.Center, anchor, LevyConstants.RoutedAnchorArriveTiles);
			if (_threatTiles < keepAwayTiles)
			{
				if (anchorClear && !anchorArrived) { SetGoal(anchor); return true; }
				float x = MathHelper.Clamp(NPC.Center.X + away * LevyConstants.UnarmedStepAwayTiles * tilePx, LevyConstants.UnarmedWorldMarginPx, Main.maxTilesX * tilePx - LevyConstants.UnarmedWorldMarginPx);
				SetGoal(new Vector2(x, NPC.Center.Y));
				return true;
			}
			if (returnToAnchor && anchorClear && !anchorArrived) SetGoal(anchor);
			else ClearGoal();
			return true;
		}

		private void ApplyChaseClamp(ref Vector2 goal, bool skipFollow = false)
		{
			if (HoldPosition) ClampToCircle(ref goal, Record.HoldPos, HoldLeash);
			if ((Record.Order == SoldierOrder.Patrol || (IsMilitia && !Roaming)) && TryNearestPatrolPoint(out var post)) ClampToCircle(ref goal, post, LevyConstants.PostChaseLimit);
			if (IsMilitia)
			{
				var home = Home;
				if (home != null)
				{
					float r = LevyConstants.SettlementRadiusX * LevyConstants.TilePx;
					goal.X = MathHelper.Clamp(goal.X, home.Center.X - r, home.Center.X + r);
				}
			}
			if (!skipFollow && IsRegular && Record.Order == SoldierOrder.Follow && !HoldPosition)
			{
				var cmd = Commander;
				if (cmd != null) ClampToCircle(ref goal, cmd.Center, FollowChaseLimitTiles);
			}
			if (Roaming) ClampToCircle(ref goal, RoamAnchor(), RoamLeashTiles);
			if (FreeReining) { FreeReinClampBox(ref goal); FreeReinStopAtGap(ref goal); FreeReinKeepOffRim(ref goal); } // SoldierNPC.FreeRein.cs: and never below the base floor's reach nor into the sky past it, nor on the rim of a hole
			if (FreeReining) // never chase a target out past the world margin into the edge void
				goal.X = MathHelper.Clamp(goal.X, LevyConstants.FreeReinWorldMarginTiles * LevyConstants.TilePx, (Main.maxTilesX - LevyConstants.FreeReinWorldMarginTiles) * LevyConstants.TilePx);
		}

		private static void ClampToCircle(ref Vector2 goal, Vector2 center, float radiusTiles)
		{
			float r = radiusTiles * LevyConstants.TilePx;
			Vector2 d = goal - center;
			float len = d.Length();
			if (len > r && len > 0.001f) goal = center + d * (r / len);
		}

		private bool TryNearestPatrolPoint(out Vector2 post)
		{
			var a = Record.PatrolA; var b = Record.PatrolB;
			bool hasA = a != Point16.NegativeOne, hasB = b != Point16.NegativeOne;
			if (!hasA && !hasB) { post = default; return false; }
			if (!hasA) { post = PatrolWorld(b); return true; }
			if (!hasB) { post = PatrolWorld(a); return true; }
			Vector2 wa = PatrolWorld(a), wb = PatrolWorld(b);
			post = Vector2.DistanceSquared(NPC.Center, wa) <= Vector2.DistanceSquared(NPC.Center, wb) ? wa : wb;
			return true;
		}

		/// <summary>Banner tile → world point: centred on the column, feet on the banner's bottom row.</summary>
		private static Vector2 PatrolWorld(Point16 p) => new Vector2(p.X * LevyConstants.TilePx + LevyConstants.TilePx * 0.5f, (p.Y + 3) * LevyConstants.TilePx);

		// =====================================================================================================
		// 5. Resupply
		// =====================================================================================================

		/// <summary>Magic: the pool has sat below one cast's cost for ManaStarvedTicks without recovering.</summary>
		private bool ManaStarved(int now)
		{
			var main = MainProfile();
			if (main == null || main.Family != WeaponFamily.Magic || main.Mana <= 0 || Record.Mana >= main.Mana) { _manaLowSinceTick = -1; return false; }
			if (_manaLowSinceTick < 0) { _manaLowSinceTick = now; return false; }
			return now - _manaLowSinceTick >= LevyConstants.ManaStarvedTicks;
		}

		private bool TryResupply(int now)
		{
			var main = MainProfile();
			bool dry = main != null && main.IsRanged && main.UseAmmo > 0 && !Record.Gear.HasAmmo;
			bool starved = !dry && main != null && main.Family == WeaponFamily.Magic && ManaStarved(now);
			bool dryThrown = !dry && !starved && ThrownNeedsRestock(main);
			if (!dry && !starved && !dryThrown)
			{
				_outOfAmmoBarked = false;
				if (State == SoldierState.Resupply) { SetState(OrderState()); ClearGoal(); }
				TopUp(now, main);
				return false;
			}

			if (State == SoldierState.Resupply && AgentOverlap.Resupply && AgentBodyOn) { SetState(OrderState()); ClearGoal(); _resupplyArmory = null; } // (agent) never on an errand to a Levy Armory (AGENTRESUPPLY)
			if (State == SoldierState.Resupply && StateTimer > LevyConstants.HaulGiveUpTicks)
			{
				// never walked up in time (stuck, or the armory is unreachable): give up and let the retry cooldown run
				_resupplyFailTick = now; _resupplyArmory = null;
				SetState(OrderState()); ClearGoal();
			}

			if (State == SoldierState.Resupply)
			{
				var armory = _resupplyArmory;
				if (!ArmoryAlive(armory))
				{
					SetState(OrderState()); // the armory is gone; search again below
				}
				else if (LevyUtil.WithinTiles(NPC.Center, armory.Center, LevyConstants.ArmoryArriveTiles))
				{
					ClearGoal();
					if (dry)
					{
						int taken = armory.TakeAmmo(main.UseAmmo, Record.Gear.Ammo, LevyConstants.AmmoPouchMax);
						if (taken > 0) { Rearmed(); return false; }
						_resupplyFailTick = now; // empty shelves: sidearm, try again later
						SetState(OrderState());
					}
					else if (dryThrown)
					{
						bool changed = armory.RestockThrown(Record);
						// nothing of that throwable on the shelves and the slot is free: issue SOME weapon so he is not left bare-handed
						if (!changed && !Record.Gear.HasWeapon && !Record.Gear.IsLocked(SoldierGear.SlotWeapon)) changed = armory.IssueGear(Record);
						if (changed) { NPC.netUpdate = true; Rearmed(); }
						else SetState(OrderState());
						// still short (partial stock, or nothing) -> hold off the next trip so he does not shuttle in and out of the armory
						if (!changed || ThrownNeedsRestock(MainProfile())) _resupplyFailTick = now;
						return false;
					}
					else
					{
						if (_resupplyWaitUntil == 0) _resupplyWaitUntil = now + LevyConstants.MagicRegenWaitTicks;
						if (now < _resupplyWaitUntil) return true;
						_manaLowSinceTick = -1;
						Rearmed(); return false;
					}
				}
				else
				{
					SetGoal(armory.Center);
					return true;
				}
			}

			if (State != SoldierState.Resupply && now - _resupplyFailTick >= LevyConstants.ResupplyRetryTicks && now - _resupplySearchTick >= LevyConstants.ResupplySearchIntervalTicks)
			{
				_resupplySearchTick = now;
				var armory = SettlementSystem.Instance.NearestArmory(NPC.Center, LevyConstants.ResupplyArmoryRadius);
				if (!ArmoryAlive(armory) && dryThrown && Home != null) armory = SettlementSystem.Instance.LinkedArmory(Home); // thrown stock: the home armory, however far
				if (ArmoryAlive(armory) && AgentOverlap.Resupply && AgentBodyOn) AgentOverlap.Hit("AGENTRESUPPLY"); // (agent) an agent body fights from its own bag: no trip to a Levy Armory and none of its ammo (AGENTRESUPPLY)
				else if (ArmoryAlive(armory))
				{
					SetState(SoldierState.Resupply);
					if (State == SoldierState.Resupply)
					{
						_resupplyArmory = armory; _resupplyWaitUntil = 0;
						SetGoal(armory.Center);
						return true;
					}
				}
			}

			// A thrown stack that is merely low still works: keep it (no sidearm swap, no out-of-ammo bark) until the retry window opens.
			if (dryThrown && Record.Gear.HasWeapon) return false;

			// No armory in reach (or it had nothing): sidearm if there is one, else carry on without engaging.
			if (Record.Gear.HasSidearm && !UsingSidearm)
			{
				UsingSidearm = true; StatsDirty = true;
				Combat_OnGearChanged();
				NPC.netUpdate = true;
			}
			if (!_outOfAmmoBarked) { _outOfAmmoBarked = true; DialogueSystem.Bark(this, DialogueTrigger.OUT_OF_AMMO, MakeContext()); }
			return false;
		}

		/// <summary>A thrown-weapon soldier whose stack ran dry (slot empty, type remembered) or sits under the top-up fraction and so wants the armory.</summary>
		private bool ThrownNeedsRestock(WeaponProfile main)
		{
			var g = Record.Gear;
			if (!g.HasWeapon) return g.ThrownRestockType > 0;
			return main != null && main.Family == WeaponFamily.Thrown && g.Weapon.stack < LevyConstants.ThrownCarryMax * LevyConstants.ThrownTopUpBelowFraction;
		}

		/// <summary>Back on the main weapon after a successful resupply.</summary>
		private void Rearmed()
		{
			_outOfAmmoBarked = false;
			_resupplyFailTick = -100000;
			bool changed = UsingSidearm;
			UsingSidearm = false; StatsDirty = true;
			Combat_OnGearChanged();
			if (changed) NPC.netUpdate = true;
			SetState(OrderState());
		}

		/// <summary>Walking past an armory with a nearly empty pouch: top it up.</summary>
		private void TopUp(int now, WeaponProfile main)
		{
			if (main == null || !main.IsRanged || main.UseAmmo <= 0) return;
			if (AgentOverlap.Resupply && AgentBodyOn) return; // (agent) an agent body's ammo is what its agent put in the pouch, never an Armory's (AGENTRESUPPLY)
			if (now - _topUpTick < LevyConstants.TopUpIntervalTicks) return;
			var pouch = Record.Gear.Ammo;
			int stack = pouch == null || pouch.IsAir ? 0 : pouch.stack;
			if (stack >= LevyConstants.AmmoPouchMax * LevyConstants.TopUpBelowFraction) return;
			_topUpTick = now;
			var armory = SettlementSystem.Instance.NearestArmory(NPC.Center, LevyConstants.TopUpArmoryTiles);
			if (!ArmoryAlive(armory)) return;
			int taken = armory.TakeAmmo(main.UseAmmo, Record.Gear.Ammo, LevyConstants.AmmoPouchMax);
			if (taken > 0) { StatsDirty = true; Combat_OnGearChanged(); }
		}

		// =====================================================================================================
		// 6–10. Order states: ReturnHome, Follow, Haul, Patrol, Idle
		// =====================================================================================================

		private void ThinkOrder(int now, float nearestHostileTiles)
		{
			HangWatch.Brain(NPC.whoAmI, 8);
			if ((Record.AgentMode || Record.Order == SoldierOrder.Work) && Agent_Think(now)) return; // an agent body's action steers it (Common/Agents/Body/SoldierNPC.Agent.cs); inert for every other levy
			if (Record.Order == SoldierOrder.GoTo && ThinkMapOrder(now)) return; // map-point march (Common/Observe/SoldierNPC.Observe.cs)
			if (Record.Order == SoldierOrder.HoldBanners && ThinkBannerOrder(now)) return; // walk to the banner stand and stay (SoldierNPC.Banner.cs)
			if (State == SoldierState.Haul) { ThinkHaul(now, nearestHostileTiles); return; }

			// Re-derive the state from the standing order every think so a returned commander, a finished walk home,
			// a dead commander or the end of a fight all flip it. A walk home finishes at the muster point, not at the
			// wider "near home" radius that keeps idlers from re-triggering it.
			SoldierState os = OrderState();
			if (State == SoldierState.ReturnHome && os == SoldierState.Idle && !AtMusterPoint()) os = SoldierState.ReturnHome;
			SoldierState behave;
			if (State == SoldierState.Shaken) behave = os; // the Fear agent's label stays; behave by the order underneath it
			else { if (State != os) SetState(os); behave = State; }

			bool mayHaul = State != SoldierState.Shaken && !Shaken && !Record.HoldFire && !HoldPosition && (!Roaming || IsMilitia);
			switch (behave)
			{
				case SoldierState.SearchDestroy:
				case SoldierState.FreeRein:
					if (mayHaul && IsMilitia && (Home?.Mobilized ?? false) && TryStartHaul(now, nearestHostileTiles)) return;
					ThinkSearch(now);
					break;
				case SoldierState.ReturnHome: ThinkReturnHome(now); break;
				case SoldierState.Follow:
					if (mayHaul && TryStartHaul(now, nearestHostileTiles)) return;
					ThinkFollow(now);
					break;
				case SoldierState.Patrol:
					if (mayHaul && IsMilitia && (Home?.Mobilized ?? false) && TryStartHaul(now, nearestHostileTiles)) return;
					ThinkPatrol(now);
					break;
				default:
					if (mayHaul && IsRegular && TryStartHaul(now, nearestHostileTiles)) return;
					ThinkIdle(now);
					break;
			}
		}

		// ---- 6. ReturnHome ----
		private void ThinkReturnHome(int now)
		{
			var home = Home;
			if (home == null)
			{
				if (IsMilitia) { Dismiss(); return; }
				var cmd = Commander;
				SetState(cmd != null && !cmd.dead ? SoldierState.Follow : SoldierState.Idle);
				ClearGoal();
				return;
			}
			if (LevyUtil.WithinTiles(NPC.Center, home.MusterPoint, LevyConstants.HomeArriveTiles))
			{
				ClearGoal();
				if (IsMilitia) { Dismiss(); return; }
				SetState(SoldierState.Idle);
				return;
			}
			SetGoal(home.MusterPoint);
		}

		private void Dismiss()
		{
			// Anything still carried goes into the books/armory first when possible, else on the floor.
			if (_carried.Count > 0)
			{
				if (HaulDestination(out _, out var armory)) Deliver(armory, NPC.Center, (int)Main.GameUpdateCount);
				else DropCarriedItems();
			}
			ClearGoal(); TargetIndex = -1;
			SettlementSystem.Instance.DismissMilitiaBody(this);
		}

		// ---- 7. Follow ----
		private int FollowSlotIndex()
		{
			int idx = 0;
			foreach (var r in RosterSystem.Instance.Regulars)
			{
				if (ReferenceEquals(r, Record) || r.Reserve || r.Order != SoldierOrder.Follow || r.Id >= Record.Id) continue; // a soldier in reserve holds no formation slot
				if (r.CommanderName == Record.CommanderName) idx++;
			}
			return idx;
		}

		/// <summary>
		/// Distance (tiles) of the n-th pair's follow slot: start + n * step out to perSide slots, then the next ring repeats them shifted in by a van der Corput fraction of a step,
		/// so a big army fills in between the first ring's slots instead of piling on the last one.
		/// </summary>
		private static float RingedSlot(int n, float start, float step, int perSide)
		{
			perSide = Math.Max(1, perSide);
			int ring = n / perSide, j = n % perSide;
			float back = 0f, bit = 0.5f; for (int r = ring; r > 0; r >>= 1, bit *= 0.5f) if ((r & 1) != 0) back += bit; // van der Corput: ring 1 sits half a step in, ring 2 a quarter, ring 3 three quarters, ...
			return Math.Max(start * 0.5f, start + j * step - back * step);
		}

		private void ThinkFollow(int now)
		{
			var cmd = Commander;
			// A fallen commander: the Follow levy walks home, unless the fight goes on without him (a beaten boss with the army inside its leash, EnemyTargeting.LostFightHolds). Then it keeps its slot around the spot where he fell,
			// so the boss keeps the army as its target there instead of following it to the barracks or fleeing once it is out of reach. It falls in behind him again the moment he lives.
			if (cmd == null || (cmd.dead && !EnemyTargeting.LostFightHolds(NPC.Center))) { SetState(Home != null && !NearHome() ? SoldierState.ReturnHome : SoldierState.Idle); ClearGoal(); return; }

			float distTiles = LevyUtil.TileDistance(NPC.Center, cmd.Center);
			if (!cmd.dead && distTiles > LevyConstants.TeleportDistance && now - _lastTeleportTick >= LevyConstants.TeleportCooldownTicks && !AvatarOwnsRecently && !VisibleToAnyPlayer())   // (in the Avatar fight the body's own rules bring it back: SoldierNPC.AvatarFlight.cs; the ground search here finds the caves round the middle of the world)
			{
				CatchUpTeleport(cmd);
				_lastTeleportTick = now;
				return;
			}

			if (TryFollowRowSlot(cmd, now, Record.SpreadOut, out Vector2 rowSlot))
			{
				// ROWS: a lane on one of the standing rows near the commander (SoldierNPC.FollowRows.cs); stops close to the lane so neighbours keep their gap
				float dRow = LevyUtil.TileDistance(NPC.Bottom, rowSlot);
				if (HasMoveGoal) { if (dRow < FollowRowStopTiles) ClearGoal(); else SetGoal(rowSlot); }
				else if (dRow > FollowRowStartTiles) SetGoal(rowSlot);
				return;
			}
			int facing = cmd.direction == 0 ? 1 : cmd.direction;
			int slotIdx = FollowSlotIndex();
			float slotTiles = (slotIdx + 1) * LevyConstants.FollowSlotSpacingTiles, slotSide = -facing;
			if (Record.SpreadOut)
			{
				// wide stance: alternate behind / ahead of the commander, a long stride apart per rank
				slotTiles = RingedSlot(slotIdx / 2, LevyConstants.SpreadOutFollowSpacingTiles, LevyConstants.SpreadOutFollowSpacingTiles, (int)(LevyConstants.SpreadOutFollowMaxTiles / LevyConstants.SpreadOutFollowSpacingTiles));
				slotSide = (slotIdx & 1) == 0 ? -facing : facing;
			}
			else if (Record.CloseUp)
			{
				// tight stance: alternate sides in narrow columns right at the commander's heels; several soldiers share a column
				slotTiles = RingedSlot(slotIdx / 2, LevyConstants.CloseUpFollowStartTiles, LevyConstants.CloseUpFollowStepTiles, (int)((LevyConstants.CloseUpFollowMaxTiles - LevyConstants.CloseUpFollowStartTiles) / LevyConstants.CloseUpFollowStepTiles) + 1);
				slotSide = (slotIdx & 1) == 0 ? -facing : facing;
			}
			float fogDrift = global::Levy.Common.Dialogue.RiftMood.FogDriftTiles(Record, TargetIndex >= 0, now); // the rift's fog: an idle levy drifts a few tiles further out (0 otherwise)
			slotTiles += fogDrift;
			Vector2 cmdBase = cmd.Bottom;
			if (cmd.gravDir < 0f && FollowerTravel.FindGroundBelow(cmd.Center, out Vector2 under)) cmdBase = under; // a commander walking on a ceiling (Gravitation Potion): wait on the ground beneath them, never path up to the ceiling
			Vector2 slot = cmdBase + new Vector2(slotSide * slotTiles * LevyConstants.TilePx, 0f);
			if (cmd.Center.Y / 16f > Main.worldSurface) slot = KeepSlotOutOfRock(cmdBase, slot); // underground only: surface slots are untouched
			if (FollowRowsMode >= 1 && Math.Abs(slot.Y - cmd.Bottom.Y) < 1f) { var frs = FollowRows.Get(cmd, now); if (frs != null && frs.Count >= 2) slot.X = FollowRows.ClampToRun(frs, slot.X); } // a plain slot never hangs off the end of a narrow platform
			float dSlot = LevyUtil.TileDistance(NPC.Bottom, slot);
			// Close up also tightens how close to the slot a soldier must stand before it stops: the normal 4 / 6 tile slack is what lets a squad sprawl.
			// Spread out needs the same: slots are 6 tiles apart, so a 4 / 6 tile slack would let neighbours stop on one spot.
			float stopTiles = Record.CloseUp ? LevyConstants.CloseUpFollowStopTiles : Record.SpreadOut ? LevyConstants.SpreadOutFollowStopTiles : LevyConstants.FollowDistance / 3f;
			float startTiles = Record.CloseUp ? LevyConstants.CloseUpFollowStartMoveTiles : Record.SpreadOut ? LevyConstants.SpreadOutFollowStartMoveTiles : LevyConstants.FollowDistance / 2f;
			if (fogDrift > 0f || global::Levy.Common.Dialogue.RiftMood.FogRegrouping(now)) { stopTiles = Math.Min(stopTiles, 1.5f); startTiles = Math.Min(startTiles, stopTiles + 1f); } // in the fog (and just after) the drift is walked out and back, not absorbed by the follow slack
			if (HasMoveGoal)
			{
				if (dSlot < stopTiles) ClearGoal();
				else SetGoal(slot);
			}
			else if (dSlot > startTiles) SetGoal(slot);
		}

		/// <summary>
		/// A follow slot whose body cells lie inside rock (a big army's far ranks, a shaft or a winding tunnel) is a spot nobody can walk to:
		/// the soldier would shove at a wall until the catch-up teleport. Pull such a slot back toward the commander, one tile at a time,
		/// to the first column whose three body cells are open. Open slots (everything on the surface) come back unchanged.
		/// </summary>
		private static Vector2 KeepSlotOutOfRock(Vector2 cmdBottom, Vector2 slot)
		{
			int fy = TileNav.FeetTile(slot).Y;
			if (BodyCellsOpen((int)(slot.X / 16f), fy)) return slot;
			float dx = slot.X - cmdBottom.X;
			for (int back = (int)(Math.Abs(dx) / LevyConstants.TilePx) - 1; back >= 0; back--)
			{
				float x = cmdBottom.X + Math.Sign(dx) * back * LevyConstants.TilePx;
				if (BodyCellsOpen((int)(x / 16f), fy)) return new Vector2(x, slot.Y);
			}
			return cmdBottom;
		}

		private static bool BodyCellsOpen(int tx, int fy)
			=> !TileNav.IsSolid(tx, fy) && !TileNav.IsSolid(tx, fy - 1) && !TileNav.IsSolid(tx, fy - 2);

		private static void ScreenHalfExtents(out float hx, out float hy)
		{
			int w = Main.screenWidth, h = Main.screenHeight;
			if (LevyUtil.IsServer || w <= 0 || h <= 0) { w = Math.Max(w, LevyConstants.ServerAssumedScreenW); h = Math.Max(h, LevyConstants.ServerAssumedScreenH); }
			hx = w * 0.5f + LevyConstants.TeleportOffscreenMarginPx;
			hy = h * 0.5f + LevyConstants.TeleportOffscreenMarginPx;
		}

		private bool VisibleToAnyPlayer()
		{
			ScreenHalfExtents(out float hx, out float hy);
			Vector2 c = NPC.Center;
			for (int i = 0; i < Main.maxPlayers; i++)
			{
				var p = Main.player[i];
				if (!p.active) continue;
				if (Math.Abs(c.X - p.Center.X) <= hx && Math.Abs(c.Y - p.Center.Y) <= hy) return true;
			}
			return false;
		}

		private void CatchUpTeleport(Player cmd)
		{
			if (AgentBodyOn) return; // an agent body never hops to a commander (Common/Agents/Body/SoldierNPC.Agent.cs)
			ScreenHalfExtents(out float hx, out _);
			int facing = cmd.direction == 0 ? 1 : cmd.direction;
			Vector2 behind = cmd.Center + new Vector2(-facing * (hx - LevyConstants.TeleportOffscreenMarginPx + LevyConstants.TeleportBehindExtraPx), 0f);
			Vector2 spot;
			if (!FollowerTravel.FindStandingSpot(behind, LevyConstants.TeleportSpotSearchTiles, out spot)
				&& !FollowerTravel.FindSafeGround(cmd.Center, LevyConstants.TeleportSpotSearchTiles, out spot))
				return; // no ground anywhere near the commander (they are over the void): stay put rather than land in the air
			spot = RosterSystem.SafeSpawnPosition(spot); // not into a boss's dash
			NPC.Bottom = spot;
			NPC.velocity = Vector2.Zero;
			NPC.netUpdate = true;
			ClearGoal();
			_haulTargetItem = -1;
			Movement_OnTeleported();
		}

		// ---- 8. Haul ----
		private bool HaulDestination(out Vector2 dest, out ArmoryTE armory)
		{
			var home = Home;
			armory = home != null ? SettlementSystem.Instance.LinkedArmory(home) : null;
			if (!ArmoryAlive(armory)) armory = null;
			if (armory != null) { dest = armory.Center; return true; }
			if (home != null) { dest = home.Center; return true; }
			dest = default; return false;
		}

		private bool IsRefusedType(int type, int now)
		{
			for (int i = 0; i < _haulRefusedType.Length; i++) if (_haulRefusedType[i] == type && now - _haulRefusedTick[i] < LevyConstants.HaulRefusedCooldownTicks) return true;
			return false;
		}

		private void NoteRefused(int type, int now)
		{
			int slot = 0, oldest = int.MaxValue;
			for (int i = 0; i < _haulRefusedType.Length; i++)
			{
				if (_haulRefusedType[i] == type) { _haulRefusedTick[i] = now; return; }
				if (_haulRefusedTick[i] < oldest) { oldest = _haulRefusedTick[i]; slot = i; }
			}
			_haulRefusedType[slot] = type; _haulRefusedTick[slot] = now;
		}

		private static bool IsPickupItemType(int type)
		{
			if (type <= 0 || type >= ItemID.Sets.IsAPickup.Length) return true;
			if (ItemID.Sets.IsAPickup[type] || ItemID.Sets.NebulaPickup[type] || ItemID.Sets.BossBag[type]) return true;
			switch (type)
			{
				case ItemID.Heart: case ItemID.CandyApple: case ItemID.CandyCane:
				case ItemID.Star: case ItemID.SoulCake: case ItemID.SugarPlum:
					return true;
			}
			return false;
		}

		private bool IsHaulable(Item it, bool armoryExists, int now)
		{
			if (it == null || !it.active || it.IsAir || it.stack <= 0) return false;
			if (it.noGrabDelay > 0 || it.beingGrabbed || it.instanced || it.shimmered) return false;
			if (IsPickupItemType(it.type)) return false;
			if (!armoryExists && EconomySystem.CoinValue(it) <= 0) return false; // no armory: only coins have somewhere to go
			if (IsRefusedType(it.type, now)) return false;
			Vector2 c = it.Center;
			for (int i = 0; i < Main.maxPlayers; i++)
			{
				var p = Main.player[i];
				if (p.active && LevyUtil.WithinTiles(c, p.Center, LevyConstants.HaulPlayerExclusion)) return false;
			}
			return true;
		}

		private int FindHaulItem(bool armoryExists, int now)
		{
			int best = -1; float bestSq = float.MaxValue; Vector2 c = NPC.Center;
			float rSq = LevyConstants.HaulPickupRadius * LevyConstants.HaulPickupRadius * (float)(LevyConstants.TilePx * LevyConstants.TilePx);
			for (int i = 0; i < Main.maxItems; i++)
			{
				var it = Main.item[i];
				if (!it.active || it.IsAir) continue;
				float dsq = Vector2.DistanceSquared(c, it.Center);
				if (dsq > rSq || dsq >= bestSq) continue;
				if (!IsHaulable(it, armoryExists, now)) continue;
				bestSq = dsq; best = i;
			}
			return best;
		}

		private bool TryStartHaul(int now, float nearestHostileTiles)
		{
			if (nearestHostileTiles < LevyConstants.HaulNoEnemyRadius) return false;
			if (_carried.Count > 0) { SetState(SoldierState.Haul); _haulStartedTick = now; return State == SoldierState.Haul; }
			if (now < _haulCooldownUntil) return false;
			if (_thinkCount % LevyConstants.HaulScanEveryThinks != 0) return false;
			if (!HaulDestination(out var dest, out var armory)) return false;
			if (!LevyUtil.WithinTiles(NPC.Center, dest, LevyConstants.HaulMaxTripTiles)) return false;
			int idx = FindHaulItem(armory != null, now);
			if (idx < 0) return false;
			SetState(SoldierState.Haul);
			if (State != SoldierState.Haul) return false;
			_haulTargetItem = idx; _haulStartedTick = now;
			SetGoal(Main.item[idx].Center);
			return true;
		}

		private void ThinkHaul(int now, float nearestHostileTiles)
		{
			bool haveDest = HaulDestination(out var dest, out var armory);
			bool calm = nearestHostileTiles >= LevyConstants.HaulNoEnemyRadius;
			if (now - _haulStartedTick > LevyConstants.HaulGiveUpTicks)
			{
				// Could not reach the item or the drop-off in time: leave everything here and go back to the order.
				DropCarriedItems(); _haulCooldownUntil = now + LevyConstants.HaulRefusedCooldownTicks / 2;
				SetState(OrderState()); ClearGoal(); return;
			}

			// Pick-up phase.
			if (_carried.Count < LevyConstants.HaulCarryMax && _haulTargetItem >= 0)
			{
				var it = _haulTargetItem < Main.maxItems ? Main.item[_haulTargetItem] : null;
				if (it == null || !IsHaulable(it, armory != null, now) || !LevyUtil.WithinTiles(NPC.Center, it.Center, LevyConstants.HaulPickupRadius * 2f)) _haulTargetItem = -1;
				else if (NPC.Hitbox.Intersects(it.Hitbox)) { PickUp(_haulTargetItem); _haulTargetItem = -1; _haulStartedTick = now; }
				else { SetGoal(it.Center); return; }
			}
			if (_carried.Count < LevyConstants.HaulCarryMax && calm && haveDest)
			{
				int next = FindHaulItem(armory != null, now);
				if (next >= 0) { _haulTargetItem = next; SetGoal(Main.item[next].Center); return; }
			}
			if (_carried.Count == 0) { SetState(OrderState()); ClearGoal(); return; }

			// Delivery phase.
			if (!haveDest) { DropCarriedItems(); SetState(OrderState()); ClearGoal(); return; }
			if (LevyUtil.WithinTiles(NPC.Center, dest, LevyConstants.HaulArriveTiles))
			{
				Deliver(armory, dest, now);
				SetState(OrderState()); ClearGoal();
				return;
			}
			SetGoal(dest);
		}

		private void PickUp(int idx)
		{
			var it = Main.item[idx];
			if (!it.active || it.IsAir) return;
			_carried.Add(it.Clone());
			it.active = false;
			it.TurnToAir();
			if (LevyUtil.IsServer) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, idx);
		}

		private void Deliver(ArmoryTE armory, Vector2 dest, int now)
		{
			var home = Home;
			float plunder = SettlementSystem.Instance.BookPlunder ? LevyConstants.PlunderCoinMult : 1f;
			for (int i = 0; i < _carried.Count; i++)
			{
				var it = _carried[i];
				if (it == null || it.IsAir) continue;
				long coins = EconomySystem.CoinValue(it);
				if (coins > 0)
				{
					if (home != null) { EconomySystem.Deposit(home, (long)(coins * plunder)); continue; }
					DropItemAt(it, dest); continue;
				}
				if (armory != null)
				{
					var rem = armory.Deposit(it);
					if (rem == null || rem.IsAir) continue;
					NoteRefused(rem.type, now);
					DropItemAt(rem, dest);
				}
				else DropItemAt(it, dest);
			}
			_carried.Clear();
		}

		private void DropCarried(Vector2 at)
		{
			for (int i = 0; i < _carried.Count; i++) { var it = _carried[i]; if (it != null && !it.IsAir) DropItemAt(it, at); }
			_carried.Clear();
		}

		private void DropItemAt(Item it, Vector2 at)
		{
			if (!LevyUtil.IsServerOrSingle) return;
			Item.NewItem(NPC.GetSource_FromAI(), at, it); // NewItem clones the instance and syncs on a server
		}

		// ---- 9. Patrol ----
		private void ThinkPatrol(int now)
		{
			var a = Record.PatrolA; var b = Record.PatrolB;
			bool hasA = a != Point16.NegativeOne, hasB = b != Point16.NegativeOne;
			if (!hasA && !hasB) { ThinkIdle(now); return; }
			if (!hasA) a = b;
			if (!hasB) b = a;
			if (now < _patrolPauseUntil) { ClearGoal(); return; }
			Vector2 target = PatrolWorld(_patrolLeg == 0 ? a : b);
			bool arrived = Math.Abs(NPC.Center.X - target.X) < LevyConstants.PatrolArriveXTiles * LevyConstants.TilePx
				&& Math.Abs(NPC.Bottom.Y - target.Y) < LevyConstants.PatrolArriveYTiles * LevyConstants.TilePx;
			if (arrived)
			{
				ClearGoal();
				_patrolPauseUntil = now + LevyConstants.PatrolPauseTicks;
				_patrolLeg ^= 1;
				return;
			}
			SetGoal(target);
		}

		// ---- 11. Search & Destroy / Free Rein ----
		private bool FreeReining => IsRegular && EffOrder == SoldierOrder.FreeRein;
		/// <summary>On a roaming order (Search &amp; Destroy or Free Rein): bounded by <see cref="RoamLeashTiles"/> around <see cref="RoamAnchor"/>.</summary>
		/// <remarks>Militia roam only while mustered out: a body walking home on stand-down (State ReturnHome) is not roaming.</remarks>
		private bool Roaming => IsRegular ? (EffOrder == SoldierOrder.SearchDestroy || EffOrder == SoldierOrder.FreeRein)
			: IsMilitia && Record.Order == SoldierOrder.SearchDestroy && State != SoldierState.ReturnHome;
		private int RoamLeashTiles => FreeReining ? FreeReinLeash : IsMilitia ? LevyConstants.MilitiaLeashTiles : LevyConstants.SearchLeashTiles;
		private Vector2 RoamAnchor() => FreeReining ? FreeReinBase() : SearchAnchor();

		/// <summary>
		/// Free Rein's fixed base, independent of any player: the soldier's home muster point, else the nearest settlement's, when within the
		/// outer leash of where the soldier stood when the order arrived; otherwise that spot. The outer safety circle is centred here.
		/// </summary>
		private Vector2 FreeReinBase()
		{
			if (RegroupLeashed && RegroupBase(out Vector2 rb)) return rb; // Regroup & Engage in a boss fight: the base is the commander, wherever they are (SoldierNPC.Regroup.cs)
			if (_searchAnchorSet) return _searchAnchor;
			Vector2 a = NPC.Center;
			var home = Home;
			int reach = FreeReinLegacy ? LevyConstants.FreeReinLeashTiles : FreeReinLeash * 2; // a levy farther from its barracks than that is out with the commander: the base is where he gave the order
			if (home != null && LevyUtil.WithinTiles(NPC.Center, home.MusterPoint, reach)) a = home.MusterPoint;
			else
			{
				var near = SettlementSystem.Instance.NearestBarracks(NPC.Center, reach);
				if (near != null) a = near.MusterPoint;
				else if (!FreeReinLegacy) a = FreeReinCommanderSpot(a);
			}
			_searchAnchor = a; _searchAnchorSet = true;
			if (!FreeReinLegacy) FreeReinAnchorSet(a);
			return a;
		}

		/// <summary>
		/// The nearest legal enemy inside <see cref="LevyConstants.FreeReinScoutTiles"/> (and inside the outer leash) — the fight a free
		/// soldier drifts toward. dx is the signed horizontal offset to it in px.
		/// </summary>
		private bool FindFreeReinScout(Vector2 anchor, out float dx)
		{
			dx = 0f; int best = -1; float bestSq = float.MaxValue;
			float tilePx = LevyConstants.TilePx, reach = (FreeReinLegacy ? LevyConstants.FreeReinScoutTiles : Math.Min(LevyConstants.FreeReinScoutTiles, FreeReinLeash)) * tilePx; reach *= reach;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var n = Main.npc[i];
				if (!n.active || i == NPC.whoAmI || SoldierTargeting.IsNeverTarget(n)) continue;
				float dsq = Vector2.DistanceSquared(NPC.Center, n.Center);
				if (dsq > reach || dsq >= bestSq || Math.Abs(n.Center.X - NPC.Center.X) < LevyConstants.SearchMinStepTiles * tilePx) continue;
				if (!(FreeReinLegacy ? LevyUtil.WithinTiles(anchor, n.Center, LevyConstants.FreeReinLeashTiles) : FreeReinInBox(n.Center))) continue; // never drawn toward a monster in the rock or past the box
				best = i; bestSq = dsq;
			}
			if (best < 0) return false;
			dx = Main.npc[best].Center.X - NPC.Center.X;
			return true;
		}

		/// <summary>
		/// Where the sweep is centred: the home muster point when the soldier stood within the leash of it when the order arrived, otherwise
		/// where the soldier stood (e.g. out with the commander). Fixed for the life of the order.
		/// </summary>
		private Vector2 SearchAnchor()
		{
			var home = Home;
			if (IsMilitia) return home != null ? home.MusterPoint : NPC.Center; // town defenders always sweep around their own settlement
			if (_searchAnchorSet) return _searchAnchor;
			_searchAnchor = home != null && LevyUtil.WithinTiles(NPC.Center, home.MusterPoint, LevyConstants.SearchLeashTiles) ? home.MusterPoint : NPC.Center;
			_searchAnchorSet = true;
			return _searchAnchor;
		}

		/// <summary>
		/// Search &amp; destroy / Free Rein with nothing to shoot: sweep outward from the anchor in legs of SearchStepTiles, pausing at each waypoint, turning
		/// round at the leash edge (SearchLeashTiles), the world margin or a dead end. Targets are found by TryEngage first (longer acquire
		/// range), so every standoff / retreat / perch / aerial rule applies as for any fight; this only decides where to look next, and never
		/// advances a ranged soldier toward a hostile it could not engage while that hostile is inside the standoff plus SearchHaltMarginTiles.
		/// Holding fire or a dry weapon makes the soldier stand its ground instead of roaming.
		/// </summary>
		private void ThinkSearch(int now)
		{
			if (SearchCatchUp(now)) return; // Search & Destroy only: far from the commander and unseen, hop to them (SoldierNPC.SearchCatchUp.cs)
			if (!CanFight(now)) { ClearGoal(); return; } // holding fire / nothing to shoot with: stand here rather than roam
			Vector2 anchor = RoamAnchor();
			bool free = FreeReining;
			int leash = RoamLeashTiles;
			float tilePx = LevyConstants.TilePx;
			bool melee = PositionsAsMelee;
			float standoff = melee ? LevyConstants.MeleeCautionTiles : IsFlamethrower ? LevyConstants.FlameStandoffTiles : StandoffOf(Weapon.RangeTiles);
			// the hostile a roaming soldier must not walk at: any threat for ranged, only a boss / lethal-contact one for melee
			int thIdx = melee ? _dangerIdx : _threatIdx; float thTiles = melee ? _dangerTiles : _threatTiles;

			// a hostile we are not engaging but that is close: never walk at it; back off when it is inside the standoff
			bool haveThreat = thIdx >= 0 && ValidNpc(thIdx);
			float threatSide = haveThreat ? Math.Sign(Main.npc[thIdx].Center.X - NPC.Center.X) : 0f;
			if (haveThreat) standoff = KeepAwayFor(thIdx, standoff);
			if (haveThreat && thTiles < standoff)
			{
				var step = new Vector2(NPC.Center.X + AwayDir(Main.npc[thIdx].Center) * LevyConstants.KiteStepAwayTiles * tilePx, NPC.Center.Y);
				ApplyChaseClamp(ref step);
				SetGoal(step);
				_searchGoal = default; _searchGoalTick = 0;
				return;
			}

			if (free && FrOn(4) && FreeReinRecall(now)) return; // outside its box (SoldierNPC.FreeRein.cs): walk home before anything else
			bool onWaypoint = HasMoveGoal && MoveGoal == _searchGoal && _searchGoalTick != 0;
			if (onWaypoint)
			{
				bool arrived = Math.Abs(NPC.Center.X - _searchGoal.X) < LevyConstants.SearchArriveXTiles * tilePx;
				bool blocked = _blockedHard && _path.Count == 0 && _pathFailTimer > 0;
				bool headingIntoThreat = haveThreat && thTiles < standoff + LevyConstants.SearchHaltMarginTiles && Math.Sign(_searchGoal.X - NPC.Center.X) == threatSide;
				if (headingIntoThreat) { ClearGoal(); _searchGoal = default; _searchGoalTick = 0; _searchPauseUntil = now + LevyConstants.SearchPauseTicks; return; }
				if (arrived) { ClearGoal(); _searchGoal = default; _searchGoalTick = 0; _searchPauseUntil = now + LevyConstants.SearchPauseTicks; return; }
				if (blocked || now - _searchGoalTick > (free ? LevyConstants.FreeReinGoalTimeoutTicks : LevyConstants.SearchGoalTimeoutTicks)) { SearchTurnAround(now); return; }
				return; // still walking to the waypoint
			}
			if (now < _searchPauseUntil) { if (HasMoveGoal && MoveGoal != _searchGoal) ClearGoal(); return; }

			// pick the next waypoint
			if (free)
			{
				// follow the fight: head for the nearest distant enemy; with none to follow, sweep a few legs one way then double back
				if (now >= _freeScoutOffUntil && FindFreeReinScout(anchor, out float sdx)) { _searchDir = Math.Sign(sdx); _freeLegs = 0; }
				else if (_freeLegs >= LevyConstants.FreeReinLegsBeforeTurn + (int)(SlotFrac(SlotSaltSearch) * LevyConstants.FreeReinLegsSpread))
				{ _searchDir = _searchDir == 0 ? 1 : -_searchDir; _freeLegs = 0; }
			}
			if (_searchDir == 0)
			{
				float off = NPC.Center.X - anchor.X;
				_searchDir = Math.Abs(off) > tilePx * 2f ? Math.Sign(off) : (SlotFrac(SlotSaltSearch) < 0.5f ? -1 : 1);
			}
			if (haveThreat && thTiles < standoff + LevyConstants.SearchHaltMarginTiles && _searchDir == (int)threatSide) { SearchTurnAround(now); return; }

			int margin = free ? LevyConstants.FreeReinWorldMarginTiles : LevyConstants.SearchWorldMarginTiles;
			float leftEdge = Math.Max(anchor.X - leash * tilePx, margin * tilePx);
			float rightEdge = Math.Min(anchor.X + leash * tilePx, (Main.maxTilesX - margin) * tilePx);
			float slotPx = SlotOffsetTiles(SlotSaltSearch, LevyConstants.SearchSlotSpreadTiles * SpreadMult) * tilePx;
			int spotRadius = free ? LevyConstants.FreeReinSpotRadiusTiles : LevyConstants.SearchSpotRadiusTiles;
			float stepTiles = free ? LevyConstants.FreeReinStepTiles : LevyConstants.SearchStepTiles;
			// a long leg that cannot be pathed (window, budget, cliff) is retried shorter before the soldier gives up and turns round
			int attempts = free ? 3 : 1;
			bool underworldBase = anchor.Y / tilePx >= Main.UnderworldLayer - LevyConstants.FreeReinUnderworldMarginTiles;
			Vector2 bottom = default; bool found = false;
			if (!SearchMayStart()) return; // the army's search time for this tick is used up: pick the next waypoint at the next think
			long searchStart = System.Diagnostics.Stopwatch.GetTimestamp();
			for (int t = 0; t < attempts && !found; t++)
			{
				float mult = t == 0 ? 1f : t == 1 ? LevyConstants.FreeReinStepRetryMult1 : LevyConstants.FreeReinStepRetryMult2;
				float gx = MathHelper.Clamp(NPC.Center.X + _searchDir * stepTiles * mult * tilePx + slotPx, leftEdge, rightEdge);
				if (Math.Abs(gx - NPC.Center.X) < LevyConstants.SearchMinStepTiles * tilePx) break; // leash edge or world margin: shorter legs only get shorter
				Point tile;
				if (free && FrOn(1)) { if (!FreeReinPickSpot(gx, underworldBase, out tile)) continue; } // a standing spot inside the box: dry, not under rock, not a pit floor (SoldierNPC.FreeRein.cs)
				else if (!TileNav.NearestStandable((int)(gx / tilePx), (int)(NPC.Bottom.Y / tilePx) - 1, spotRadius, out tile)) continue;
				Vector2 cand = TileNav.BottomCentre(tile.X, tile.Y);
				if (Vector2.DistanceSquared(cand, anchor) > (float)leash * leash * tilePx * tilePx) continue;
				if (free && !underworldBase && tile.Y >= Main.UnderworldLayer - LevyConstants.FreeReinUnderworldMarginTiles) continue; // never wander down into the underworld
				if (!Pathfinder.FindPath(NPC.Bottom, cand, Abilities, _probePath)) continue;
				if (free && FrOn(2) && !FreeReinRouteOk(cand)) continue; // the way there does not dip into a hole, and a lower spot has a way back
				bottom = cand; found = true;
			}
			ChargeSearch(System.Diagnostics.Stopwatch.GetTimestamp() - searchStart);
			if (!found) { SearchTurnAround(now); return; }
			_searchGoal = bottom; _searchGoalTick = now; _freeLegs++;
			SetGoal(bottom);
		}

		/// <summary>Reverses the sweep heading and rests a moment (leash edge, blocked route or an enemy ahead).</summary>
		private void SearchTurnAround(int now)
		{
			_searchDir = _searchDir == 0 ? 1 : -_searchDir;
			_searchGoal = default; _searchGoalTick = 0;
			_freeLegs = 0; _freeScoutOffUntil = now + LevyConstants.FreeReinScoutCooldownTicks; // a blocked / dead-end heading must not be re-picked by the scout pull at once
			_searchPauseUntil = now + LevyConstants.SearchTurnPauseTicks;
			ClearGoal();
		}

		// ---- 10. Idle ----
		/// <summary>
		/// The idle line. Idle and holding soldiers sharing an anchor (same hold post, same barracks, or the same spot) are ranked by their
		/// stable slot fraction and spaced evenly on one horizontal line centred on that anchor: spacing is DispersionSpacingTiles (times
		/// SpreadMult), squeezed if the group would overrun the line's half-width, which for a hold post never passes the hold chase limit.
		/// Sets the world X this soldier belongs on and whether the spacing had to be squeezed below the crowding gap. Cached per soldier.
		/// </summary>
		private void RefreshIdleSlot(int now, Vector2 anchor, float halfLimitTiles)
		{
			if (now - _idleSlotTick < LevyConstants.IdleSlotRefreshTicks) return;
			_idleSlotTick = now;
			float tilePx = LevyConstants.TilePx;
			var home = Home;
			float myFrac = SlotFrac(SlotSaltIdle);
			int n = 1, rank = 0; float sumX = anchor.X;
			float reachPx = LevyConstants.IdleLineGroupTiles * tilePx;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var o = Main.npc[i];
				if (!o.active || i == NPC.whoAmI || o.type != NPC.type) continue;
				if (o.ModNPC is not SoldierNPC f || f.Record == null || f.State == SoldierState.Dead) continue;
				Vector2 fa;
				if (HoldPosition)
				{
					if (!f.HoldPosition || Math.Abs(f.Record.HoldPos.X - Record.HoldPos.X) > reachPx || Math.Abs(f.Record.HoldPos.Y - Record.HoldPos.Y) > reachPx) continue;
					fa = f.Record.HoldPos;
				}
				else if (f.HoldPosition || f.State != SoldierState.Idle) continue;
				else if (home != null)
				{
					if (f.Record.HomeBarracksId != Record.HomeBarracksId) continue;
					fa = anchor;
				}
				else
				{
					if (f.Record.HomeBarracksId >= 0 && f.Home != null) continue;
					if (!f._idleAnchorSet || Math.Abs(f._idleAnchor.X - anchor.X) > reachPx || Math.Abs(f._idleAnchor.Y - anchor.Y) > reachPx) continue;
					fa = f._idleAnchor;
				}
				n++; sumX += fa.X;
				float ff = SlotFracOf(i, SlotSaltIdle);
				if (ff < myFrac || (ff == myFrac && i < NPC.whoAmI)) rank++;
			}
			float centreX = sumX / n;
			float half = halfLimitTiles;
			if (HoldPosition) half = Math.Min(half, LevyConstants.HoldChaseLimit - 1f - Math.Abs(centreX - Record.HoldPos.X) / tilePx);
			half = Math.Max(half, 1f);
			float nominal = LevyConstants.DispersionSpacingTiles * SpreadMult;
			float spacing = n > 1 ? Math.Min(nominal, 2f * half / (n - 1)) : nominal;
			_idleSlotCompressed = spacing < LevyConstants.DispersionMinGapTiles * SpreadMult;
			float x = centreX + (rank - (n - 1) * 0.5f) * spacing * tilePx;
			float drift = global::Levy.Common.Dialogue.RiftMood.FogDriftTiles(Record, TargetIndex >= 0, (int)Main.GameUpdateCount); // the rift's fog: idle levies drift a few tiles further apart (0 otherwise)
			if (drift > 0f) x += (x > centreX || (x == centreX && (NPC.whoAmI & 1) == 0) ? 1f : -1f) * drift * tilePx;
			if (HoldPosition) x = MathHelper.Clamp(x, Record.HoldPos.X - (LevyConstants.HoldChaseLimit - 1f) * tilePx, Record.HoldPos.X + (LevyConstants.HoldChaseLimit - 1f) * tilePx);
			_idleSlotX = x;
		}

		/// <summary>Sends this soldier toward world column <paramref name="x"/> on the anchor's level. False when no standable spot lies there.</summary>
		private bool GoToIdleColumn(float x, Vector2 anchor)
		{
			float tilePx = LevyConstants.TilePx;
			int row = (int)(anchor.Y / tilePx);
			if (!TileNav.NearestStandable((int)(x / tilePx), row, LevyConstants.IdleSlotSearchTiles, out Point tile) || Math.Abs(tile.Y - row) > LevyConstants.IdleSlotSearchTiles) return false;
			SetGoal(TileNav.BottomCentre(tile.X, tile.Y));
			return true;
		}

		/// <summary>
		/// Secondary correction only (Spread Out, slots not squeezed): when a friend is still crowding this soldier despite the even line,
		/// step a little away from them, never farther than IdleSlotLeewayTiles from its own slot. Returns true if it moved.
		/// </summary>
		private bool TrySpreadIdle(int now)
		{
			if (_idleSlotCompressed || _crowdCount == 0 || Math.Abs(_crowdAway) < 0.01f || now < _nudgeNextTick) return false;
			int dir = _crowdAway > 0f ? 1 : -1;
			if (!FindFlatStep(dir, DisperseSteps(), out Vector2 dest)) return false;
			float leeway = LevyConstants.IdleSlotLeewayTiles * LevyConstants.TilePx;
			dest.X = MathHelper.Clamp(dest.X, _idleSlotX - leeway, _idleSlotX + leeway);
			if (HoldPosition) ClampToCircle(ref dest, Record.HoldPos, HoldLeash);
			if (Math.Abs(dest.X - NPC.Center.X) < LevyConstants.TilePx) return false;
			_nudgeNextTick = now + LevyConstants.DispersionNudgeCooldownTicks;
			_idleNextDecisionTick = Math.Max(_idleNextDecisionTick, now + LevyConstants.DispersionNudgeCooldownTicks);
			SetGoal(dest);
			return true;
		}

		private void ThinkIdle(int now)
		{
			Vector2 anchor; float halfLimit;
			bool spread = Record.SpreadOut;
			float lineHalf = spread ? LevyConstants.IdleWanderTiles + LevyConstants.SpreadOutIdleExtraTiles : Record.CloseUp ? LevyConstants.CloseUpIdleLineHalfTiles : LevyConstants.IdleLineHalfTiles;
			if (HoldPosition) { anchor = Record.HoldPos; halfLimit = Math.Min(lineHalf, LevyConstants.HoldChaseLimit - 1f); }
			else
			{
				var home = Home;
				if (home != null) { anchor = home.MusterPoint; halfLimit = lineHalf; }
				else
				{
					if (!_idleAnchorSet) { _idleAnchor = NPC.Center; _idleAnchorSet = true; }
					anchor = _idleAnchor; halfLimit = lineHalf;
				}
			}
			RefreshIdleSlot(now, anchor, halfLimit);
			if (spread && TrySpreadIdle(now)) return;

			// off its slot: walk back to it now (retry-limited), not at the next idle decision
			bool offSlot = Math.Abs(NPC.Center.X - _idleSlotX) > LevyConstants.IdleSlotDeadzoneTiles * LevyConstants.TilePx;
			if (offSlot && now >= _idleSlotRetryTick)
			{
				_idleSlotRetryTick = now + LevyConstants.IdleSlotRetryTicks;
				if (GoToIdleColumn(_idleSlotX, anchor)) return;
			}
			if (now < _idleNextDecisionTick)
			{
				if (HasMoveGoal && Math.Abs(NPC.Center.X - MoveGoal.X) < LevyConstants.TilePx) ClearGoal();
				return;
			}
			_idleNextDecisionTick = now + Main.rand.Next(LevyConstants.IdleDecisionMinTicks, LevyConstants.IdleDecisionMaxTicks + 1);
			// On its slot: half the time stand (Movement faces whichever way), half the time bob a tile or so for life.
			if (offSlot || Main.rand.NextBool()) { ClearGoal(); return; }
			float bx = _idleSlotX + Main.rand.NextFloat(-LevyConstants.IdleBobTiles, LevyConstants.IdleBobTiles) * LevyConstants.TilePx;
			if (HoldPosition) bx = MathHelper.Clamp(bx, Record.HoldPos.X - (LevyConstants.HoldChaseLimit - 1f) * LevyConstants.TilePx, Record.HoldPos.X + (LevyConstants.HoldChaseLimit - 1f) * LevyConstants.TilePx);
			if (!GoToIdleColumn(bx, anchor)) ClearGoal();
		}
	}

	/// <summary>
	/// Death hook for the brain: a soldier that dies mid-haul drops what it carried. Lives on a GlobalNPC so the core's
	/// PreKill=false (which skips OnKill) and other agents' overrides are untouched. HitEffect runs after life is reduced and
	/// before checkDead, on server and clients; the drop itself is server-only.
	/// </summary>
	public class SoldierBrainDeathDrop : GlobalNPC
	{
		public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.type == ModContent.NPCType<SoldierNPC>();

		public override void HitEffect(NPC npc, NPC.HitInfo hit)
		{
			if (npc.life > 0 || !LevyUtil.IsServerOrSingle) return;
			if (npc.ModNPC is SoldierNPC s) s.DropCarriedItems();
		}
	}
}
