using Levy.Common.Agents.Link;
using Levy.Common.Soldiers;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// Agent mode is on for a levy only when the process-wide switch is on (<see cref="AgentMode.On"/>: server config <c>AgentMode</c>, env <c>LEVY_AGENTMODE=1</c>, or
	/// <c>&lt;save&gt;/Levy/AgentMode.json</c> with "enabled": true; read in that one place) AND its record's <see cref="SoldierRecord.AgentMode"/> is set.
	/// With either off, nothing in Common/Agents/Body does anything and the levy plays as every other levy.
	/// </summary>
	public static class AgentSwitch
	{
		public static bool Master => AgentMode.On;

		/// <summary>True when this record's body is an agent body right now.</summary>
		public static bool On(SoldierRecord r) => r != null && r.AgentMode && Master;
	}
}
