using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// PER-PLAYER LOOT (G7). Vanilla's <c>NPC.DropItemInstanced</c> (the "everyone who fought it gets one" drop: boss bags and the instanced items beside them) sends the item to each real player
	/// in <c>playerInteraction</c> and nobody else, so an agent body (an NPC with a dummy player) never gets one. The boss-bag path (<see cref="AgentBossBags"/>) covers the bag itself; this detour covers
	/// every other instanced item a boss drops: after the vanilla call, each agent body that fought the boss (engaged list or within 150 tiles) gets its own copy into its bag. Only in Expert/Master and only
	/// for bosses, as the bags are; nothing at all with agent mode off (one static bool read).
	/// </summary>
	public sealed class ParityLootSystem : ModSystem
	{
		public override void Load() { On_NPC.DropItemInstanced += Detour; }
		public override void Unload() { try { On_NPC.DropItemInstanced -= Detour; } catch { } }

		public static long Given;

		private static void Detour(On_NPC.orig_DropItemInstanced orig, NPC self, Vector2 position, Vector2 hitboxSize, int itemType, int itemStack, bool interactionRequired)
		{
			orig(self, position, hitboxSize, itemType, itemStack, interactionRequired);
			if (!AgentMode.On || itemType <= 0 || Main.netMode == NetmodeID.MultiplayerClient) return;
			if (!Main.expertMode || !AgentSwitch.Master) return;
			if (!self.boss && !NPCID.Sets.ShouldBeCountedAsBoss[self.type]) return;
			if (itemType < ItemID.Sets.BossBag.Length && ItemID.Sets.BossBag[itemType]) return;   // the bag has its own path
			try { Given += AgentBossBags.Give(self, itemType, itemStack); } catch (Exception) { }
		}
	}
}
