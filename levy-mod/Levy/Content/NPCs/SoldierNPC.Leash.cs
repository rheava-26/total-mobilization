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
		private float _lsBest; private bool _lsWould, _lsSeenOnce; private int _lsSeen, _lsAcq;
		/// <summary>The last write-off: the NPC and its evidence, for the lab and the body's status.</summary>
		internal string LeashLast = "";

		/// <summary>Tick of the last hit this body landed with anything (a blow or a shot).</summary>
		internal int LastLandedTickLab => LastLandedTick;
		internal bool IsAgentCombat => Record != null && Record.AgentMode;

		/// <summary>True while this body has NPC <paramref name="idx"/> written off as a fight it cannot take part in (unreachable, no line, nothing lands).</summary>
		internal bool CannotFight(int idx) => IsUnreachable(idx, (int)Main.GameUpdateCount);

		private readonly int[] _lsOff = { -1, -1, -1 }; private readonly bool[] _lsOffOpen = new bool[3], _lsOffUnseen = new bool[3]; private int _lsOffN, _lsLife = -1;
		internal static long LeashLifts;

		/// <summary>A written-off target that hits the body is a fight again, and so is one written off for want of a line once it is in reach with a clear line: it is taken off the list at once (a player who
		/// gave up on a slime in the rock fights it when it comes out). One written off with a clear line (it was in sight, nothing landed) comes back only by hitting the body. Called every think before the target is chosen.</summary>
		private void Leash_Lift(int now)
		{
			if (!IsAgentCombat || !LeashOn) return;
			bool hurt = _lsLife >= 0 && NPC.life < _lsLife; _lsLife = NPC.life;
			for (int k = 0; k < _lsOff.Length; k++)
			{
				int idx = _lsOff[k]; if (idx < 0) continue;
				if (!IsUnreachable(idx, now) || !Main.npc[idx].active) { _lsOff[k] = -1; continue; }
				NPC t = Main.npc[idx]; NPC seg = Aiming.NearestSegment(t, NPC.Center) ?? t;
				bool hit = hurt && LastAttackerIndex == idx;
				if (_lsOffUnseen[k] && !hit) { if (!SeesTarget(t)) continue; ForgetUnreachable(idx); _lsOff[k] = -1; LeashLifts++; SwitchHits.Hit("LEASHLIFT"); continue; }
				bool open = !hit && !_lsOffOpen[k] && Aiming.TilesToHitbox(NPC.Center, seg) <= PlanningRange(t) * FireBuffer * LevyConstants.ShootableRangeFrac && HasFiringLine(seg);
				if (!hit && !open) continue;
				ForgetUnreachable(idx); _lsOff[k] = -1; LeashLifts++; SwitchHits.Hit("LEASHLIFT");
				if (global::Levy.Common.Agents.Link.AgentLinkLab.On) global::Levy.Levy.Instance.Logger.Info($"[AgentLink] leash: {t.TypeName} (npc {idx}) is a fight again: {(hit ? "it hit the body" : "in reach with a clear line")}");
			}
		}

		/// <summary>Lab switch: LEVY_UNSEEN=0 keeps a target the body has never seen (A/B).</summary>
		internal static readonly bool UnseenOn = Environment.GetEnvironmentVariable("LEVY_UNSEEN") != "0";
		internal const int UnseenForgetTicks = 60 * 10;
		internal static long LeashUnseen;
		/// <summary>The body can see the target: a clear line from its box to the target's, or the target within touching distance (5 tiles), as a script's fight check counts it.</summary>
		private bool SeesTarget(NPC t) => t.Distance(NPC.Center) < 5 * 16 || Collision.CanHitLine(NPC.position, NPC.width, NPC.height, t.position, t.width, t.height);

		private void ForgetUnreachable(int idx) { for (int k = 0; k < _unreachSlot.Length; k++) if (_unreachSlot[k] == idx) _unreachSlotUntil[k] = 0; }

		/// <summary>Called by TryEngage with the target chosen this think. True when the target is written off (the caller drops it).</summary>
		private bool Leash_WriteOff(NPC target, int now)
		{
			if (!IsAgentCombat || target == null || TargetIndex < 0) { _lsTarget = -1; return false; }
			if (LevyUtil.IsBossNpc(target)) { _lsTarget = -1; return false; }
			NPC seg = Aiming.NearestSegment(target, NPC.Center) ?? target;
			float d = Aiming.TilesToHitbox(NPC.Center, seg);
			bool fresh = now - _lsSeen > 60; _lsSeen = now; // a target held again after a pause starts a new clock
			if (TargetIndex != _lsTarget || fresh) { _lsTarget = TargetIndex; _lsProgressTick = now; _lsAcq = now; _lsSeenOnce = SeesTarget(target); _lsBest = d; _lsLanded = LastLandedTick; _lsWould = false; return false; }
			if (!_lsSeenOnce && SeesTarget(target)) _lsSeenOnce = true;
			// a target the body has never seen since it took it up (a zombie inside the rock: no line from the body, not within touching distance) is let go after a second, until it shows itself:
			// a player does not chase what is not on the screen (agentlab: the hidden zombie held explore and walked the body west into it; LEVY_UNSEEN)
			if (!_lsSeenOnce && UnseenOn && now - _lsAcq >= 60 && LastLandedTick <= _lsLanded)
			{
				MarkUnreachable(TargetIndex, now + UnseenForgetTicks);
				_lsOff[_lsOffN] = TargetIndex; _lsOffOpen[_lsOffN] = false; _lsOffUnseen[_lsOffN] = true; _lsOffN = (_lsOffN + 1) % _lsOff.Length;
				LeashUnseen++; SwitchHits.Hit("UNSEEN");
				LeashLast = $"let go of {target.TypeName} (npc {TargetIndex}): not seen in {(now - _lsAcq) / 60f:0.0} s ({d:0} tiles, no line from the body)";
				if (global::Levy.Common.Agents.Link.AgentLinkLab.On) global::Levy.Levy.Instance.Logger.Info("[AgentLink] leash: " + LeashLast);
				_lsTarget = -1; return true;
			}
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
			_lsOff[_lsOffN] = TargetIndex; _lsOffOpen[_lsOffN] = line; _lsOffUnseen[_lsOffN] = false; _lsOffN = (_lsOffN + 1) % _lsOff.Length;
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
