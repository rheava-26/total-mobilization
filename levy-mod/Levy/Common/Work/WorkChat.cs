using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.Chat.Commands;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Util;

namespace Levy.Common.Work
{
	/// <summary>
	/// What levies say about their work, and what a player can ask them in chat. Everything is decided on the server (or in single player) and sent out as ordinary chat lines, so a client only ever receives text.
	/// A levy's name is drawn in a colour made from its id, so the same levy always has the same colour. Item tags ([i:20], [i/s34:20]) make the item icon show in chat.
	/// <list type="bullet"><item>"Monica [i:20]?" or "Monica how many [i:20]" is answered with "Monica: 34 [i/s34:20]".</item>
	/// <item>"Monica what do you have" lists the stacks she carries.</item></list>
	/// </summary>
	public static class WorkChat
	{
		public static void Load() { On_SayChatCommand.ProcessIncomingMessage += OnSay; }
		public static void Unload() { try { On_SayChatCommand.ProcessIncomingMessage -= OnSay; } catch (Exception) { } }

		/// <summary>A stable colour per levy: a golden-ratio hue walk over its id, kept light enough to read on the chat background.</summary>
		public static Color NameColor(int id)
		{
			float h = (id * 0.61803398f) % 1f;
			return Main.hslToRgb(h, 0.62f, 0.68f);
		}

		public static string Tag(SoldierRecord r)
		{
			var c = NameColor(r.Id);
			return "[c/" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2") + ":" + r.Name + "]";
		}

		/// <summary>One line from a levy, to everyone (server broadcast or local text). Lines about a levy's own commander go to the commander alone.</summary>
		/// <summary>World checks only: sees every line before it is sent.</summary>
		internal static Action<string> Spy;

		internal static void Line(string text, Color c, Player only = null)
		{
			Spy?.Invoke(text);
			if (only != null) { RosterSystem.SendToPlayer(only, text, c); return; }
			LevyUtil.Chat(text, c);
		}

		/// <summary>A system line about a levy ("Monica goes to work Mining Claim 2.").</summary>
		internal static void Say(SoldierRecord r, string text, Player to) => Line(Tag(r) + ": " + text, new Color(230, 230, 210), to);

		public static string ItemTag(int type, int stack) => "[i/s" + stack + ":" + type + "]";

		/// <summary>"Monica hauled 34 [i/s34:20] 12 [i/s12:12] to the chest".</summary>
		internal static void ReportHaul(SoldierRecord r, Dictionary<int, int> got, string to)
		{
			var sb = new StringBuilder();
			sb.Append(Tag(r)).Append(' ').Append(LevyUtil.T("Work.Hauled"));
			foreach (var kv in got) sb.Append(' ').Append(ItemTag(kv.Key, kv.Value));
			sb.Append(' ').Append(to);
			Line(sb.ToString(), new Color(230, 230, 210), PlayerOf(r));
		}

		private static Player PlayerOf(SoldierRecord r) { int i = LevyUtil.FindPlayerByName(r.CommanderName); return i >= 0 ? Main.player[i] : null; }

		/// <summary>The player-facing name of a tile: the item that places it.</summary>
		public static string TileName(int x, int y) => AgentWorld.TileName(x, y);

		// ------------------------------------------------------------------ questions
		private static readonly Regex _tag = new(@"\[i(?:/[^:\]]*)?:([^\]]+)\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static void OnSay(On_SayChatCommand.orig_ProcessIncomingMessage orig, SayChatCommand self, string text, byte clientId)
		{
			orig(self, text, clientId);
			try { if (Main.netMode != NetmodeID.MultiplayerClient) Ask(text, clientId); } catch (Exception e) { Levy.Instance?.Logger.Warn("[WorkChat] " + e.Message); }
		}

		/// <summary>Answers a chat line that starts with a levy's name. Returns true when it was a question to a levy.</summary>
		public static bool Ask(string text, int fromPlayer)
		{
			if (string.IsNullOrWhiteSpace(text) || text.Length > 200 || text[0] == '/') return false;
			var roster = RosterSystem.Instance; if (roster == null) return false;
			string who = fromPlayer >= 0 && fromPlayer < Main.maxPlayers ? Main.player[fromPlayer].name : null;
			SoldierRecord rec = null; int len = 0;
			foreach (var r in roster.Regulars)
			{
				if (string.IsNullOrEmpty(r.Name) || r.Name.Length <= len) continue;
				if (who != null && r.CommanderName != who) continue;
				if (text.StartsWith(r.Name, StringComparison.OrdinalIgnoreCase) && (text.Length == r.Name.Length || !char.IsLetterOrDigit(text[r.Name.Length]))) { rec = r; len = r.Name.Length; }
			}
			if (rec == null) return false;
			string rest = text.Substring(len).Trim(' ', ',', ':', '-');
			string low = rest.ToLowerInvariant();
			var inv = rec.Agent;
			var types = new List<int>();
			foreach (Match m in _tag.Matches(rest)) { int t = ItemOf(m.Groups[1].Value); if (t > 0 && !types.Contains(t)) types.Add(t); }
			bool asksList = low.Contains("what do you have") || low.Contains("what have you got") || low.Contains("what are you carrying") || low.Contains("what you got") || low == "inventory" || low.Contains("what's in your");
			bool asksCount = types.Count > 0 && (low.Contains('?') || low.Contains("how many") || low.Contains("how much") || low.Contains("do you have"));
			if (!asksList && !asksCount) return false;
			var sb = new StringBuilder(); sb.Append(Tag(rec)).Append(':');
			if (asksCount)
			{
				foreach (int t in types) { int n = inv?.Count(t) ?? 0; sb.Append(' ').Append(n).Append(' ').Append(ItemTag(t, Math.Max(1, n))); }
			}
			else
			{
				var tot = new SortedDictionary<int, int>();
				if (inv != null) for (int i = 0; i < AgentInventory.MainSlots; i++) { var it = inv.Inventory[i]; if (it != null && !it.IsAir) tot[it.type] = (tot.TryGetValue(it.type, out int v) ? v : 0) + it.stack; }
				if (tot.Count == 0) sb.Append(' ').Append(LevyUtil.T("Work.Empty"));
				int shown = 0;
				foreach (var kv in tot) { if (shown++ >= 14) { sb.Append(" ..."); break; } sb.Append(' ').Append(kv.Value).Append(' ').Append(ItemTag(kv.Key, kv.Value)); }
			}
			Line(sb.ToString(), new Color(230, 230, 210));
			return true;
		}

		private static int ItemOf(string s)
		{
			s = s.Trim();
			if (int.TryParse(s, out int id)) return id > 0 && id < ItemLoader.ItemCount ? id : 0;
			if (ItemID.Search.TryGetId(s.Replace(" ", ""), out id)) return id;
			for (int i = 1; i < ItemLoader.ItemCount; i++) if (string.Equals(Lang.GetItemNameValue(i), s, StringComparison.OrdinalIgnoreCase)) return i;
			return 0;
		}
	}
}
