using System;
using System.Collections.Generic;
using Terraria;
using Levy.Common;
using Levy.Common.Movement;
using Levy.Common.Util;
using Levy.Common.Weapons;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// (agent bodies only) The combat leash: an agent body's combat AI writes off a target it has neither hurt nor closed on for a while, remembers it as one it cannot fight, and hands the body back to
	/// the agent's own action. A player does the same with a slime under twenty rows of rock or a mob across a lake: they stop staring at it and go on with what they were doing.
	/// The evidence is the body's own: no hit landed by any of its blows or shots (<see cref="LastLandedTick"/>), and no 2 tiles closed on the target, for <see cref="LeashTicks"/>
	/// (no firing line or out of reach) or twice that (a clear line and in reach, but nothing lands). Bosses are never written off. Ordinary levies never reach this code.
	/// </summary>
	public partial class SoldierNPC
	{
		/// <summary>Lab switch: LEVY_COMBATLEASH=0 keeps the combat AI on such a target (the stall is still measured, nothing is written off).</summary>
		internal static readonly bool LeashOn = Environment.GetEnvironmentVariable("LEVY_COMBATLEASH") != "0";
		/// <summary>Seconds of no hit and no ground closed before a target with no line (or out of reach) is written off; a target in reach with a clear line gets twice this. Chosen from the lab's fight stalls (see MOVEMENT_AUDIT, combatleash).</summary>
		internal static readonly int LeashTicks = 60 * (int.TryParse(Environment.GetEnvironmentVariable("LEVY_LEASH_S"), out int ls) && ls > 0 ? ls : 12);
		/// <summary>How long a written-off target is remembered (doubles each time the same NPC is written off again, up to 4 minutes).</summary>
		internal const int LeashForgetTicks = 60 * 60, LeashForgetMaxTicks = 60 * 240;
		/// <summary>Lab counters: targets written off, stalls that would have been written off with the switch off, and the lengths (s) of the stalls that ended in a hit or ground closed.</summary>
		internal static long LeashWriteOffs, LeashWouldWriteOff;
		internal static readonly Dictionary<int, int> LeashStallEnds = new();
		internal static int LeashMaxProductiveStall;

		private int _lsTarget = -1, _lsProgressTick, _lsLanded, _lsRepeatNpc = -1, _lsRepeats;
		private float _lsBest; private bool _lsWould; private int _lsSeen;
		/// <summary>The last write-off: the NPC and its evidence, for the lab and the body's status.</summary>
		internal string LeashLast = "";

		/// <summary>Tick of the last hit this body landed with anything (a blow or a shot).</summary>
		internal int LastLandedTickLab => LastLandedTick;
		internal bool IsAgentCombat => Record != null && Record.AgentMode;

		/// <summary>True while this body has NPC <paramref name="idx"/> written off as a fight it cannot take part in (unreachable, no line, nothing lands).</summary>
		internal bool CannotFight(int idx) => IsUnreachable(idx, (int)Main.GameUpdateCount);

		/// <summary>Called by TryEngage with the target chosen this think. True when the target is written off (the caller drops it).</summary>
		private bool Leash_WriteOff(NPC target, int now)
		{
			if (!IsAgentCombat || target == null || TargetIndex < 0) { _lsTarget = -1; return false; }
			if (LevyUtil.IsBossNpc(target)) { _lsTarget = -1; return false; }
			NPC seg = Aiming.NearestSegment(target, NPC.Center) ?? target;
			float d = Aiming.TilesToHitbox(NPC.Center, seg);
			bool fresh = now - _lsSeen > 60; _lsSeen = now; // a target held again after a pause starts a new clock
			if (TargetIndex != _lsTarget || fresh) { _lsTarget = TargetIndex; _lsProgressTick = now; _lsBest = d; _lsLanded = LastLandedTick; _lsWould = false; return false; }
			bool landed = LastLandedTick > _lsLanded;
			if (landed || d <= _lsBest - 2f)
			{
				int stall = now - _lsProgressTick, sec = stall / 60;
				LeashStallEnds.TryGetValue(sec, out int c); LeashStallEnds[sec] = c + 1;
				if (stall > LeashMaxProductiveStall) LeashMaxProductiveStall = stall;
				if (stall >= 180 && global::Levy.Common.Agents.Link.AgentLinkLab.On) global::Levy.Levy.Instance.Logger.Info($"[AgentLink] leash: a stall of {stall / 60f:0.0} s on {target.TypeName} ended by {(landed ? "a hit" : "ground closed")} ({d:0} tiles)");
				_lsProgressTick = now; _lsBest = Math.Min(d, _lsBest); _lsLanded = LastLandedTick; _lsWould = false;
				if (_lsRepeatNpc == TargetIndex && landed) { _lsRepeatNpc = -1; _lsRepeats = 0; }
				return false;
			}
			int stalled = now - _lsProgressTick;
			if (stalled < LeashTicks) return false;
			float range = PlanningRange(target);
			bool reach = d <= range * FireBuffer * LevyConstants.ShootableRangeFrac;
			bool line = HasFiringLine(seg);
			if (reach && line && stalled < 2 * LeashTicks) return false;
			if (!LeashOn) { if (!_lsWould) { _lsWould = true; LeashWouldWriteOff++; if (global::Levy.Common.Agents.Link.AgentLinkLab.On) global::Levy.Levy.Instance.Logger.Info($"[AgentLink] leash: would write off {target.TypeName} after {stalled / 60} s ({d:0} tiles, {(line ? "line" : "no line")}, {(reach ? "in reach" : "out of reach")})"); } return false; }
			if (_lsRepeatNpc == TargetIndex) _lsRepeats++; else { _lsRepeatNpc = TargetIndex; _lsRepeats = 0; }
			int forget = Math.Min(LeashForgetMaxTicks, LeashForgetTicks << Math.Min(_lsRepeats, 3));
			MarkUnreachable(TargetIndex, now + forget);
			LeashWriteOffs++; SwitchHits.Hit("COMBATLEASH");
			LeashLast = $"wrote off {target.TypeName} (npc {TargetIndex}) after {stalled / 60} s: no hit landed, {d:0} tiles off and none closed, {(line ? "a clear line" : "no line of fire")}, {(reach ? "in reach" : "out of reach")}; ignored {forget / 60} s";
			if (global::Levy.Common.Agents.Link.AgentLinkLab.On) global::Levy.Levy.Instance.Logger.Info("[AgentLink] leash: " + LeashLast);
			_lsTarget = -1;
			return true;
		}

		/// <summary>The fight state for the lab's trace: state, target, why, the stall clock and the last write-off.</summary>
		internal string LeashTrace(int now)
		{
			string t = TargetIndex >= 0 && TargetIndex < Main.maxNPCs && Main.npc[TargetIndex].active ? $"{Main.npc[TargetIndex].TypeName}#{TargetIndex} {Aiming.TilesToHitbox(NPC.Center, Main.npc[TargetIndex]):0}t" : "-";
			return $"{State} tg {t} why {WhyB} eng {_engMode} landed {(LastLandedTick > 0 ? (now - LastLandedTick) / 60 + "s" : "never")} stall {(_lsTarget >= 0 ? (now - _lsProgressTick) / 60 + "s" : "-")}";
		}
	}
}
