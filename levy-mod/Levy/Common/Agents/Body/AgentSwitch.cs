using System;
using Levy.Common.Soldiers;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// The master switch for agent bodies. Agent mode is on for a levy only when BOTH the master switch is on (server config <c>AgentMode</c>, or env <c>LEVY_AGENTMODE=1</c>) AND its record's
	/// <see cref="SoldierRecord.AgentMode"/> is set. With either off, nothing in Common/Agents/Body does anything and the levy plays as every other levy.
	/// </summary>
	public static class AgentSwitch
	{
		public static readonly bool Env = Environment.GetEnvironmentVariable("LEVY_AGENTMODE") == "1";

		public static bool Master
		{
			get
			{
				if (Env) return true;
				try { return Config.LevyConfig.Get?.AgentMode == true; } catch (Exception) { return false; }
			}
		}

		/// <summary>True when this record's body is an agent body right now.</summary>
		public static bool On(SoldierRecord r) => r != null && r.AgentMode && Master;
	}
}
