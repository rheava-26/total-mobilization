using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Levy.Common.Owner
{
	/// <summary>
	/// The game builds Main.player[0..254] in a static constructor, before any mod has loaded: those Players carry NO ModPlayer instances (tModLoader re-makes only slot 255, and a slot a client has used is re-made by
	/// RemoteClient.Reset). On a dedicated server the network pass walks every slot below 255 and, for an active Player with no client behind it, runs every mod's <c>ModPlayer.PlayerDisconnect</c> on whatever Player stands
	/// in that slot. On one of the empty Players the hook list indexes past the end of an empty instance array and throws (<c>IndexOutOfRangeException</c> in <c>PlayerLoader.PlayerDisconnect</c>), as soon as any loaded mod
	/// overrides that hook. Any path that leaves an active client-less Player in a slot for a moment (a levy's dummy lent into a slot for an enemy's AI, a stand-in, another mod's scratch player) can trigger it.
	/// <para/>At world load on a server every unused slot below 255 that holds such a Player is replaced with a Player made now (with every loaded mod's ModPlayers), the way RemoteClient.Reset makes one. A slot with a client, or with
	/// any active Player, is never touched.
	/// </summary>
	public sealed class PlayerSlotRepair : ModSystem
	{
		/// <summary>Slots replaced at the last repair (lab / diagnostics).</summary>
		public static int Repaired;
		/// <summary>LEVY_SLOTREPAIR=0 switches the repair off (the lab's A/B for the old behaviour).</summary>
		public static readonly bool On = Environment.GetEnvironmentVariable("LEVY_SLOTREPAIR") != "0";

		public override void OnWorldLoad()
		{
			if (!On || Main.netMode != NetmodeID.Server) return;
			try { Repair(); } catch (Exception e) { Mod.Logger.Warn("Levy: player slot repair failed: " + e.Message); }
		}

		/// <summary>Replaces every inactive, client-less player slot below 255 whose Player lacks the loaded ModPlayers. Returns how many.</summary>
		public static int Repair()
		{
			int want = new Player().ModPlayers.Length, n = 0;
			for (int i = 0; i < Main.maxPlayers; i++)
			{
				Player p = Main.player[i];
				bool client = i < Netplay.Clients.Length && Netplay.Clients[i] != null && (Netplay.Clients[i].IsConnected() || Netplay.Clients[i].IsActive);
				if (client || (p != null && (p.active || SoldierOwner.IsDummy(p) || p.ModPlayers.Length == want))) continue;
				Main.player[i] = new Player { whoAmI = i };
				n++;
			}
			Repaired = n;
			return n;
		}
	}
}
