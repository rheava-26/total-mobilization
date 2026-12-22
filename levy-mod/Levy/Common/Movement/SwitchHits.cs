using System;
using System.Collections.Generic;

namespace Levy.Common.Movement
{
	/// <summary>
	/// Lab only (LEVY_AGENTLINK_LAB=1): how often each agent movement switch's own code acted (a bridge piece planned under a dig step, a lean, a stale route dropped...). The movement lab reports the counts per trial,
	/// so a switch's A/B runs only on the trials where it acted at all. Outside the lab nothing is counted.
	/// </summary>
	public static class SwitchHits
	{
		private static readonly bool On = Environment.GetEnvironmentVariable("LEVY_AGENTLINK_LAB") == "1";
		public static readonly Dictionary<string, long> Counts = new();
		public static void Hit(string key) { if (!On) return; Counts[key] = (Counts.TryGetValue(key, out long c) ? c : 0) + 1; }
	}
}
