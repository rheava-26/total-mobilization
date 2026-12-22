using System;
using System.Collections.Generic;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// PARITY2 (tools/agents/PARITY_AUDIT.md): where Levy's own rules for a levy differ from what Terraria does to a player with the same gear, an agent body takes the player's rule. Each rule names the vanilla code it follows,
	/// has a LEVY_*=0 switch read at boot (0 gives the body Levy's rule back), and the lab flips it at run time (lab_p2_switch) for an A/B in one server. An ordinary levy never takes a branch of these: every seam asks
	/// <c>SoldierNPC.AgentBodyOn</c> (the record's agent flag and the master switch) first.
	/// </summary>
	public static class PlayerRules
	{
		private static bool Env(string name) => Environment.GetEnvironmentVariable(name) != "0";

		/// <summary>LEVY_AGENTFORMATION=0: formation defense cuts an agent body's damage taken by 2% for each levy within 15 tiles. On: an agent body gets no such cut (Player.Hurt has no term for allies near), so no agent body's
		/// presence lowers another agent body's damage either. An agent body still counts toward an ordinary levy's formation (ordinary-levy behaviour, unchanged).</summary>
		public static bool NoFormation = Env("LEVY_AGENTFORMATION");
		/// <summary>LEVY_FIGHTLOSING=0: no fight_losing event (AgentFightWatch). Information only: the event changes nothing the body does.</summary>
		public static bool FightLosing = Env("LEVY_FIGHTLOSING");

		/// <summary>The switches by name (lab_p2_switch).</summary>
		public static readonly string[] Names = { "AGENTFORMATION", "FIGHTLOSING" };
		public static bool Get(string name) => name switch
		{
			"AGENTFORMATION" => NoFormation, "FIGHTLOSING" => FightLosing,
			_ => throw new ArgumentException("no parity2 switch " + name),
		};
		public static void Set(string name, bool on)
		{
			switch (name)
			{
				case "AGENTFORMATION": NoFormation = on; break; case "FIGHTLOSING": FightLosing = on; break;
				default: throw new ArgumentException("no parity2 switch " + name);
			}
		}

		/// <summary>Times each rule acted for an agent body (the lab's A/B reads them).</summary>
		public static readonly Dictionary<string, long> Acted = new();
		public static void Hit(string name) { lock (Acted) Acted[name] = (Acted.TryGetValue(name, out long c) ? c : 0) + 1; global::Levy.Common.Movement.SwitchHits.Hit(name); }
	}
}
