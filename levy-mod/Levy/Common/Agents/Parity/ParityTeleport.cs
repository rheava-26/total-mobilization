using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// HEADLESS TELEPORT (ticket 8a). Vanilla <c>Player.Teleport</c> has a block for the local player (<c>whoAmI == Main.myPlayer</c>: camera lerp, <c>Lighting.Clear</c>, screen position, <c>ForceUpdateBiomes</c>)
	/// that throws a NullReferenceException on a dedicated server (no lighting engine, no camera), caught silently by vanilla's own try/catch but cutting the teleport short (the shadow reset, the exit effect and
	/// <c>teleportTime</c> never run). An agent body's dummy stands in as "the local player" for the span of an <see cref="AgentFrame"/>, so a pylon / mirror teleport enters that block. For a body's frame on a
	/// server this hook lets another slot be the local player for the span of the call: the block is skipped, as it is for any remote player, and the rest of the teleport runs. Inert with agent mode off.
	/// </summary>
	public class ParityTeleport : ModSystem
	{
		public static long Guarded;
		public override void Load() { On_Player.Teleport += Hook; }
		public override void Unload() { On_Player.Teleport -= Hook; }

		private static void Hook(On_Player.orig_Teleport orig, Player self, Vector2 newPos, int style, int extraInfo)
		{
			if (AgentMode.On && Main.dedServ && AgentFrame.CurrentLevy >= 0 && self.whoAmI == Main.myPlayer)
			{
				int was = Main.myPlayer; Guarded++;
				Main.myPlayer = AgentSp.Active ? 255 : was == 0 ? 1 : 0; // single player: slot 0 is the human, so the stand-in 'not the local player' is the blank slot 255, never the human
				try { orig(self, newPos, style, extraInfo); } finally { Main.myPlayer = was; }
				return;
			}
			orig(self, newPos, style, extraInfo);
		}
	}
}
