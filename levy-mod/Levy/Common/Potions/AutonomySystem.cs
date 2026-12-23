using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;
using Levy.Common.Flavor;
using Levy.Common.Systems;
using Levy.Common.Util;
using Levy.Content.Buffs;
using Levy.Content.Items.Books;
using Levy.Content.NPCs;

namespace Levy.Common.Potions
{
	/// <summary>The Guide to Autonomy's effects: the Autonomous buff on the levies of a Spectator, and the radio-free map order gate.</summary>
	public class AutonomySystem : ModSystem
	{
		public static bool Studied => GuideSystem.IsStudied("Autonomy");

		/// <summary>True for a levy body that is Autonomous right now (its commander is a Spectator and has studied the guide). Never for an agent body under AGENTAUTONOMY (a player picks its own targets).</summary>
		public static bool IsAutonomous(SoldierNPC s)
		{
			if (s == null || s.NPC == null || !s.NPC.active || !s.NPC.HasBuff(ModContent.BuffType<AutonomousBuff>())) return false;
			if (global::Levy.Common.Agents.Parity.PlayerRules.NoAutonomy && s.AgentBodyOn) { global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTAUTONOMY"); return false; } // (agent) a buff put on it some other way does nothing (AGENTAUTONOMY)
			return true;
		}

		/// <summary>Target priority for an Autonomous levy: 2 = boss, 1 = hits hard, 0 = anything else.</summary>
		public static int ThreatTier(NPC n) => LevyUtil.IsBossNpc(n) ? 2 : n.damage >= PotionConstants.AutonomousDangerDamage ? 1 : 0;

		public override void PostUpdateEverything()
		{
			if (!LevyUtil.IsServerOrSingle || !Studied) return;
			if (Main.GameUpdateCount % PotionConstants.AutonomousPulseTicks != 0) return;
			Pulse();
		}

		/// <summary>One pulse: the Autonomous buff on every living body whose commander is a Spectator (the lab runs it on demand).</summary>
		public static void Pulse()
		{
			var roster = RosterSystem.Instance;
			if (roster == null) return;
			int buff = ModContent.BuffType<AutonomousBuff>();
			foreach (SoldierNPC s in roster.ActiveBodies())
			{
				if (s == null || !s.IsAlive) continue;
				Player boss = s.Commander;
				if (!SpectatorPlayer.IsSpectator(boss)) continue;
				if (global::Levy.Common.Agents.Parity.PlayerRules.NoAutonomy && s.AgentBodyOn) { global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTAUTONOMY"); continue; } // (agent) a player never carries the Autonomous buff (AGENTAUTONOMY)
				s.NPC.AddBuff(buff, PotionConstants.AutonomousDurationTicks);
			}
		}
	}

	/// <summary>Slime Rain: any enemy may drop the Guide to Autonomy, 1 in <see cref="PotionConstants.AutonomyDropDenominator"/>, until it is studied in this world.</summary>
	public sealed class AutonomyDropCondition : IItemDropRuleCondition
	{
		public bool CanDrop(DropAttemptInfo info)
		{
			NPC n = info.npc;
			if (n == null || info.IsInSimulation || !Main.slimeRain || n.SpawnedFromStatue || AutonomySystem.Studied) return false;
			return IsEnemy(n);
		}

		public static bool IsEnemy(NPC n) => n != null && !n.friendly && !n.townNPC && n.damage > 0 && n.lifeMax > 5 && n.ModNPC is not SoldierNPC;

		public bool CanShowItemDropInUI() => true;
		public string GetConditionDescription() => LevyUtil.T("Potions.DropSlimeRain");
	}

	public class AutonomyDrops : GlobalNPC
	{
		private static readonly IItemDropRuleCondition SlimeRainDrop = new AutonomyDropCondition();

		public override void ModifyGlobalLoot(GlobalLoot globalLoot)
		{
			globalLoot.Add(ItemDropRule.ByCondition(SlimeRainDrop, ModContent.ItemType<GuideToAutonomy>(), PotionConstants.AutonomyDropDenominator));
		}
	}
}
