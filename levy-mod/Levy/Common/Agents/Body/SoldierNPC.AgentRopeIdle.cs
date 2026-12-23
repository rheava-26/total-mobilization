using System;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Movement;
using Levy.Common.Agents.Body;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// (agent, dighold) A player on a rope who lets go of every key stays on it (Player.Update, pulley: with neither up nor down held the speed decays to 0 and there is no gravity), and lets go only when it presses a
	/// direction or jumps. An agent body whose rope descent ends half way down (the dig_hold cancelled or replaced, say for a find seen on the way) keeps hanging on the rope here until a new action moves it
	/// (a walk's goal, a climb, a rope run) or the rope under its grip is gone. Only a descent starts it. LEVY_ROPEIDLE=0: the body lets go and falls from there (its fall counted from the rope).
	/// </summary>
	public partial class SoldierNPC
	{
		internal static readonly bool AgentRopeIdleOn = Environment.GetEnvironmentVariable("LEVY_ROPEIDLE") != "0";
		private int _ropeIdleX = int.MinValue;
		internal static long AgentRopeIdles;
		/// <summary>Hang on the rope in column <paramref name="x"/> from now on; false when the switch is off or no rope is at the body's grip.</summary>
		internal bool AgentRopeIdleStart(int x)
		{
			if (!AgentRopeIdleOn || !OnRopeGrip(x)) return false;
			_ropeIdleX = x; NPC.noGravity = true; NPC.velocity = Vector2.Zero; AgentFallReset(); AgentRopeIdles++; SwitchHits.Hit("ROPEIDLE");
			return true;
		}
		private bool OnRopeGrip(int x) { int g = (int)((NPC.position.Y - 8f) / 16f); return Ropes.IsRope(x, g) || Ropes.IsRope(x, g + 1); }
		private bool AgentRopeIdleTick(AgentBody ctl)
		{
			if (_ropeIdleX == int.MinValue) return false;
			if (ctl == null || ctl.Goal.HasValue || ctl.Kinematic != null || _arPts != null || !NPC.active || !OnRopeGrip(_ropeIdleX)) { _ropeIdleX = int.MinValue; NPC.noGravity = false; AgentFallReset(); return false; }
			NPC.noGravity = true; NPC.velocity = Vector2.Zero; AgentFallReset();
			return true;
		}
	}
}
