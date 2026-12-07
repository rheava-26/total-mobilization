using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Chat;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Quick chat for the human player beside agents: seven keybinds, unbound until the player assigns keys (Settings, Controls, Mod Controls), each sending one preset line as the player's own
	/// chat line. The agents receive it as any chat line from a human (a line that names nobody wakes every agent). These are the player's words, not levy dialogue.
	/// Client only; in single player (no server to hear it) the line is only shown to the player.
	/// </summary>
	public sealed class AgentQuickChat : ModSystem
	{
		/// <summary>Keybind internal name and the line it sends.</summary>
		public static readonly (string Name, string Line)[] Lines =
		{
			("QuickComeHere", "Come here"), ("QuickFollowMe", "Follow me"), ("QuickLookAtThis", "Look at this"), ("QuickHelp", "Help!"),
			("QuickNice", "Nice!"), ("QuickGoExplore", "Go explore"), ("QuickRegroup", "Regroup at base"),
		};
		public static readonly Dictionary<string, ModKeybind> Keys = new();

		public override void Load()
		{
			if (Main.dedServ) return;
			foreach (var l in Lines) Keys[l.Name] = KeybindLoader.RegisterKeybind(Mod, l.Name, Microsoft.Xna.Framework.Input.Keys.None);
		}

		public override void Unload() => Keys.Clear();

		/// <summary>Sends one line as the local player's own chat line (the vanilla path of typing it in the chat box and pressing Enter).</summary>
		public static bool Send(string text)
		{
			if (Main.dedServ || string.IsNullOrWhiteSpace(text)) return false;
			if (Main.netMode == NetmodeID.MultiplayerClient) { ChatHelper.SendChatMessageFromClient(new ChatMessage(text)); return true; }
			if (AgentSp.Active) { Terraria.UI.Chat.ChatManager.Commands.ProcessIncomingMessage(new ChatMessage(text), Main.myPlayer); return true; } // single player with agents: the line is the human's own chat line, as typed, so the agents hear it
			Main.NewText(text, 255, 255, 255);   // single player: nobody to hear it
			return false;
		}
	}

	/// <summary>Reads the quick chat keys each frame for the local player.</summary>
	public sealed class AgentQuickChatPlayer : ModPlayer
	{
		public override void ProcessTriggers(TriggersSet triggersSet)
		{
			if (Main.dedServ || Player.whoAmI != Main.myPlayer || Main.drawingPlayerChat || Main.gameMenu) return;
			foreach (var l in AgentQuickChat.Lines)
				if (AgentQuickChat.Keys.TryGetValue(l.Name, out var k) && k != null && k.JustPressed) AgentQuickChat.Send(l.Line);
		}
	}
}
