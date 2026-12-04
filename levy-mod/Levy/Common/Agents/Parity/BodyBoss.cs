using System;
using Terraria;
using Terraria.ModLoader;
using Levy.Common.Config;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// AGENT BOSS HP (G9): a run option for how boss life scales when agent bodies fight it. Two modes:
	/// <list type="bullet">
	/// <item><b>army</b> (the default, and the only mode for normal play): Levy's own scaling (BossRule.OnSoldierDamagedNpc: command points x gear strength x BossHpArmyStrength).</item>
	/// <item><b>players</b>: agent bodies count as players for vanilla's multiplayer scaling. Mirrors <c>NPC.GetActivePlayerCount</c> (which <c>NPC.ScaleStats</c> reads when a boss spawns in Expert and Master: <c>GetStatScalingFactors(players)</c>
	/// raises life and tweaks damage per extra player) by adding the living agent bodies to it, and agent bodies stop adding to Levy's army scaling. Normal levies in the same world still scale the army way.</item>
	/// </list>
	/// Set by the config toggle <c>AgentBossHpPlayers</c> or env <c>LEVY_AGENT_BOSSHP=players|army</c> (env wins). Only read while agent mode is on; with it off the detour returns vanilla's count untouched.
	/// </summary>
	public sealed class BodyBoss : ModSystem
	{
		private static readonly string Env = Environment.GetEnvironmentVariable("LEVY_AGENT_BOSSHP");
		/// <summary>Lab override: -1 follow config / env, 0 army, 1 players.</summary>
		public static int ForceMode = -1;
		public static long Detours, Added;

		/// <summary>True when agent bodies scale bosses like players (agent mode on, an agent body, and the option set).</summary>
		public static bool PlayersMode(SoldierNPC s) => BodyParity.On(s) && PlayersModeOn();

		public static bool PlayersModeOn()
		{
			if (!Link.AgentMode.On) return false;
			if (ForceMode >= 0) return ForceMode == 1;
			if (!string.IsNullOrEmpty(Env)) return string.Equals(Env, "players", StringComparison.OrdinalIgnoreCase);
			try { return LevyConfig.Get?.AgentBossHpPlayers == true; } catch (Exception) { return false; }
		}

		/// <summary>Living agent bodies in the world.</summary>
		public static int AgentCount()
		{
			var roster = RosterSystem.Instance; if (roster == null) return 0;
			int n = 0;
			foreach (var r in roster.Regulars) if (r.AgentMode && r.HasBody && !r.Dead) n++;
			return n;
		}

		public override void Load() { On_NPC.GetActivePlayerCount += Detour; }
		public override void Unload() { try { On_NPC.GetActivePlayerCount -= Detour; } catch { } }

		private static int Detour(On_NPC.orig_GetActivePlayerCount orig)
		{
			int n = orig();
			if (!PlayersModeOn()) return n;
			Detours++;
			int a = AgentCount();
			Added += a;
			return n + a;
		}
	}
}
