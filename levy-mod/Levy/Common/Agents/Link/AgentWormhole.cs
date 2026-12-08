using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Levy.Common.Net;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// A Wormhole Potion takes a player to an agent levy the way it takes him to a teammate: on the fullscreen map the agent's head icon offers "teleport to" while the potion is in the bag (Common/UI/MapMarkers.cs) and a click lands
	/// the player beside the levy and uses up one potion. Vanilla's wormhole is client-side and for team players only (the client moves itself and tells the server, and does nothing in single player); an agent levy is an NPC, so a
	/// client sends <see cref="LevyPacket.AgentWormhole"/> (the levy's record id) and the SERVER does the rest: it checks the sender is alive and holds a potion and that the levy is an agent with a live body, finds a spot to stand beside it,
	/// takes the potion (the slot is synced back), teleports the player the vanilla way (Player.Teleport style 3, the Wormhole's, then TeleportEntity to every client so each plays the effect and sound) and loads the sections around.
	/// In single player the same checks and the same teleport run locally.
	/// </summary>
	public sealed class AgentWormhole : ModSystem
	{
		public const int PotionType = ItemID.WormholePotion, Style = 3;
		public static long Teleports, Refusals;

		public override void Load() => LevyPackets.Register(LevyPacket.AgentWormhole, Handle);

		/// <summary>Server: a client asked to teleport to an agent levy.</summary>
		private static void Handle(BinaryReader reader, int from)
		{
			int levyId = reader.ReadInt32();
			if (Main.netMode != NetmodeID.Server || from < 0 || from >= Main.maxPlayers) return;
			if (!TryTeleport(Main.player[from], levyId, out string why)) Tell(from, why);
		}

		private static void Tell(int who, string text)
		{
			try { Terraria.Chat.ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral(text), new Color(255, 120, 120), who); } catch (Exception) { }
		}

		/// <summary>The checks and the teleport (server and single player). False with a reason the player is told when it did not happen; the potion is only taken when it did.</summary>
		public static bool TryTeleport(Player p, int levyId, out string why)
		{
			why = null;
			if (p == null || !p.active) { why = "no player"; Refusals++; return false; }
			if (p.dead || p.ghost) { why = "You cannot use a Wormhole Potion while dead."; Refusals++; return false; }
			if (!p.HasUnityPotion()) { why = "You need a Wormhole Potion to teleport to a levy."; Refusals++; return false; }
			var rec = global::Levy.Common.Systems.RosterSystem.Instance?.FindById(levyId);
			if (rec == null || !rec.AgentMode || !rec.HasBody || rec.BodyIndex < 0 || rec.BodyIndex >= Main.maxNPCs || Main.npc[rec.BodyIndex].ModNPC is not SoldierNPC s || !s.IsAlive)
			{ why = "That levy cannot be reached right now."; Refusals++; return false; }
			if (!FindSpot(p, s.NPC, out Vector2 pos)) { why = "There is no safe place to stand beside " + rec.Name + "."; Refusals++; return false; }
			// take the potion (the player's own routine), and tell the owner's client which slot changed
			int[] before = new int[58]; for (int i = 0; i < 58; i++) before[i] = p.inventory[i].stack;
			p.TakeUnityPotion();
			if (Main.netMode == NetmodeID.Server)
				for (int i = 0; i < 58; i++) if (p.inventory[i].stack != before[i] || (before[i] > 0 && p.inventory[i].IsAir)) NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, i, p.inventory[i].prefix);
			p.Teleport(pos, Style);
			if (Main.netMode == NetmodeID.Server)
			{
				Terraria.RemoteClient.CheckSection(p.whoAmI, pos);
				NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, p.whoAmI, pos.X, pos.Y, Style);
			}
			Teleports++; LastPos = pos;
			return true;
		}

		public static Vector2 LastPos;

		/// <summary>A place for the player's body (top-left) beside the levy: its own spot if free, else a few steps either side, else a little above; never inside blocks.</summary>
		public static bool FindSpot(Player p, NPC levy, out Vector2 pos)
		{
			float baseX = levy.Center.X - p.width / 2f, baseY = levy.Bottom.Y - p.height;
			foreach (float dx in new[] { 0f, -24f, 24f, -48f, 48f, -72f, 72f })
				foreach (float dy in new[] { 0f, -16f, -32f, -48f })
				{
					var c = new Vector2(baseX + dx, baseY + dy);
					if (c.X < 32 || c.Y < 32 || c.X > Main.maxTilesX * 16 - 64 || c.Y > Main.maxTilesY * 16 - 64) continue;
					if (!Collision.SolidCollision(c, p.width, p.height)) { pos = c; return true; }
				}
			pos = default; return false;
		}

		/// <summary>Client: asks the server (multiplayer) or does it here (single player). The caller closes the map.</summary>
		public static void Request(int levyId)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient)
			{
				var pk = LevyPackets.New(LevyPacket.AgentWormhole); pk.Write(levyId); pk.Send();
			}
			else if (Main.netMode == NetmodeID.SinglePlayer && TryTeleport(Main.LocalPlayer, levyId, out string why) == false && why != null)
				Main.NewText(why, 255, 120, 120);
		}
	}
}
