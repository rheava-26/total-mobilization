using System;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab only (LEVY_AGENTMODE=1 and LEVY_AGENTLINK_LAB=1; the type does not load otherwise): a ModPlayer that overrides PlayerDisconnect, as a mod in a player's list does. It makes the network pass run the hook list for every
	/// player slot it clears, which is what exposes a slot whose Player holds no ModPlayer instances (see <see cref="Levy.Common.Owner.PlayerSlotRepair"/>).
	/// </summary>
	public sealed class LabDisconnectProbe : ModPlayer
	{
		public static long Calls;
		public override bool IsLoadingEnabled(Mod mod) => Environment.GetEnvironmentVariable("LEVY_AGENTLINK_LAB") == "1" && Environment.GetEnvironmentVariable("LEVY_AGENTMODE") == "1";
		public override void PlayerDisconnect() { Calls++; }
	}
}
