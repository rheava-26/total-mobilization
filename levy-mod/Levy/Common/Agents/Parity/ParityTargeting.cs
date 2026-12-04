using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Link;
using Levy.Common.Targeting;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// TARGETING BRIDGE (G1, G12). Mirrors what vanilla does for a Player: a boss targets whoever is in its arena, with no "this boss type must have been killed before" rule.
	/// EnemyTargeting keeps that rule for every normal levy ("the first kill of every boss is solo"); for an agent body it does not apply: while agent mode is on and an agent body is alive,
	/// <see cref="BossOpen"/> lets a boss (and its parts and minions) be allowlisted at all, and <see cref="AgentsOnly"/> makes CompeteCore offer it only agent bodies until its type has been beaten
	/// (then it is the normal rule, normal levies included). The body's Player.aggro is the existing SoldierNPC.Aggro (the dummy's own aggro after the stat pass: Aerospec melee +300, Flesh Knuckles +400...),
	/// which the Wall bridge weighs exactly as vanilla weighs Player.aggro (<see cref="ParityWall"/>).
	/// </summary>
	public static class ParityTargeting
	{
		/// <summary>A boss may be drawn onto an agent body (agent mode on, an agent body alive), whether or not the boss type was ever beaten.</summary>
		public static bool BossOpen(NPC npc) => AgentMode.On && AgentParity.Active;

		/// <summary>The boss whose first-kill rule gates this NPC: its boss (a minion, part or child), itself (a boss or boss part), or null (not boss-class).</summary>
		internal static NPC GateBoss(NPC npc) => EnemyTargeting.MinionBoss(npc) ?? (EnemyTargeting.IsBossClass(npc) ? npc : null);

		/// <summary>True when this enemy is gated by the first-kill rule for levies (a boss-class enemy whose boss has never been beaten): only agent bodies are candidates for it.</summary>
		public static bool AgentsOnly(NPC npc)
		{
			if (!AgentMode.On || !AgentParity.Active) return false;
			NPC gate = GateBoss(npc);
			return gate != null && !EnemyTargeting.BossAggroUnlocked(gate);
		}
	}
}
