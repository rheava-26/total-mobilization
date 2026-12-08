using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Levy.Common.Net;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Client side of agent mode's chat: the server tells each client which levies are agent levies (<see cref="LevyPacket.AgentRoster"/>), and a right-click on one of them
	/// opens the chat box already holding "@Name ". Nothing happens on a server, in single player, or for an ordinary levy: with no agent levies in the list this does nothing.
	/// </summary>
	public sealed class AgentClientTalk : ModSystem
	{
		/// <summary>Levy record ids of the agent levies (client).</summary>
		public static HashSet<int> Ids = new();

		public override void Load() => LevyPackets.Register(LevyPacket.AgentRoster, Handle);

		private static void Handle(BinaryReader reader, int fromWhoAmI)
		{
			int n = reader.ReadInt32(); var set = new HashSet<int>();
			for (int i = 0; i < n && i < 4096; i++) set.Add(reader.ReadInt32());
			if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient) Ids = set;
		}

		public override void OnWorldUnload() => Ids = new();

		/// <summary>"@Pvt. Ada " (the name as the levy shows it).</summary>
		public static string Prefill(string name) => "@" + (name ?? "") + " ";

		public static bool IsAgentLevy(NPC n) => n != null && n.active && n.ModNPC is SoldierNPC s && s.Record != null && Ids.Contains(s.Record.Id);

		/// <summary>True for the record of an agent levy: on a client or in single player by the server's agent roster, in a process that runs agent mode by the record's own flag. The human-facing order and gear windows are not offered for it.</summary>
		public static bool IsAgentRecord(global::Levy.Common.Soldiers.SoldierRecord r) => r != null && (Ids.Contains(r.Id) || (r.AgentMode && global::Levy.Common.Agents.Body.AgentSwitch.Master));

		/// <summary>The line shown for an agent levy where a levy's talk window would open.</summary>
		public static string Hint(string name) => $"{(string.IsNullOrEmpty(name) ? "This levy" : name)} is played by an agent. Right-click to chat.";

		/// <summary>The hover text over an agent levy: its name and life, then how to talk to it.</summary>
		public static string HoverText(NPC n)
		{
			string name = (n?.ModNPC as SoldierNPC)?.Record?.Name ?? n?.GivenOrTypeName ?? "";
			string life = n != null && n.lifeMax > 1 ? $": {n.life}/{n.lifeMax}" : "";
			return name + life + "\nRight-click to chat";
		}
	}

	/// <summary>The local player right-clicks a levy that is an agent levy (in reach or not): the chat opens with "@name " typed in, and the levy's own talk window is not opened.</summary>
	public sealed class AgentTalkPlayer : ModPlayer
	{
		private int _lastTalk = -1; private bool _wasRight;

		public override void PostUpdate()
		{
			if (Main.dedServ || Player.whoAmI != Main.myPlayer || AgentClientTalk.Ids.Count == 0) { _lastTalk = -1; return; }
			bool click = Main.mouseRight && !_wasRight; _wasRight = Main.mouseRight;
			// the vanilla talk window opened on an agent levy (a right-click within reach): close it and open the chat instead
			int t = Player.talkNPC;
			if (t != _lastTalk)
			{
				_lastTalk = t;
				if (t >= 0 && t < Main.maxNPCs && AgentClientTalk.IsAgentLevy(Main.npc[t])) { Close(); OpenChat(Main.npc[t]); return; }
			}
			// a right-click on an agent levy out of reach: the same chat
			if (click && !Player.dead && !Player.mouseInterface && !Main.drawingPlayerChat && Player.talkNPC < 0 && !Main.gameMenu && !Main.ingameOptionsWindow)
			{
				NPC hit = Hovered();
				if (hit != null) OpenChat(hit);
			}
		}

		private void Close() { Player.SetTalkNPC(-1); Main.npcChatText = ""; Main.npcChatCornerItem = 0; _lastTalk = -1; }

		private static NPC Hovered()
		{
			Vector2 m = Main.MouseWorld;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!AgentClientTalk.IsAgentLevy(n)) continue;
				var box = n.Hitbox; box.Inflate(8, 8);
				if (box.Contains((int)m.X, (int)m.Y)) return n;
			}
			return null;
		}

		/// <summary>The same steps as pressing Enter for the chat box, with the text already in it.</summary>
		private static void OpenChat(NPC levy)
		{
			if (Main.drawingPlayerChat) return;
			string name = (levy.ModNPC as SoldierNPC)?.Record?.Name;
			Main.playerInventory = false;
			Main.OpenPlayerChat();
			Main.chatText = AgentClientTalk.Prefill(name);
		}
	}
}
