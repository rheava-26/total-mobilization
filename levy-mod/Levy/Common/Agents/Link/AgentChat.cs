using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Chat;
using Levy.Common.Dialogue;

namespace Levy.Common.Agents.Link
{
	/// <summary>Where a chat line came from, for the wake rules.</summary>
	public enum ChatSource { System, Human, Agent, HighCommand }

	/// <summary>
	/// Chat for agent mode: how an agent's line looks (its own vivid name colour, plain white text), the overhead bubble text, who a line wakes, and the burst buffer that joins a human's quick run of lines into one event.
	/// Wake rules: a human's line that names no agent wakes every agent; a line that names agents (@id, @name, the name) wakes those only; an agent's line wakes only an agent it addresses with @;
	/// a High Command line wakes every agent at once.
	/// </summary>
	public static class AgentChat
	{
		public const string HighCommandName = "High Command";
		public const string HighCommandHex = "FF3B3B";
		/// <summary>Bright colours that read on Terraria's dark chat; an agent levy takes one by its levy id and keeps it.</summary>
		private static readonly string[] Palette = { "4DC3FF", "6BFF6B", "FFE94A", "FF6BE6", "A08CFF", "3DFFD0", "FF9A3D", "B6FF3D", "5C8DFF", "C86BFF" };
		public static string Hex(int levyId) => Palette[((levyId % Palette.Length) + Palette.Length) % Palette.Length];

		/// <summary>A bracket would open a chat tag, so it cannot be spoken.</summary>
		public static string Safe(string s) => (s ?? "").Replace('[', '(').Replace(']', ')');
		/// <summary>"[c/RRGGBB:Name]: text": the name in the agent's colour, the text plain.</summary>
		public static string Line(Agent a, string text) => "[c/" + Hex(a.LevyId) + ":" + LevyChatTags.Clean(a.Name) + "]: " + Safe(text);
		public static string HighCommandLine(string text) => "[c/" + HighCommandHex + ":" + HighCommandName + "]: " + Safe(text);

		/// <summary>A long line as several lines of at most <paramref name="max"/> characters, cut at word boundaries (a word longer than the limit is cut where it is).</summary>
		public static List<string> SplitLines(string text, int max = 280)
		{
			var l = new List<string>(); string t = Regex.Replace((text ?? "").Trim(), @"\s+", " ");
			while (t.Length > max)
			{
				int cut = t.LastIndexOf(' ', max); if (cut < max / 3) cut = max;
				l.Add(t.Substring(0, cut).TrimEnd()); t = t.Substring(cut).TrimStart();
			}
			if (t.Length > 0 || l.Count == 0) l.Add(t);
			return l;
		}

		/// <summary>The text over the head: one tidy line of at most <see cref="BubbleMax"/> characters (the chat line carries the whole text); a cut ends at a word with "...".</summary>
		public const int BubbleMax = 140;
		public static string BubbleText(string text)
		{
			string t = Regex.Replace((text ?? "").Trim(), @"\s+", " ");
			if (t.Length <= BubbleMax) return t;
			int cut = t.LastIndexOf(' ', BubbleMax - 4);
			if (cut < BubbleMax / 2) cut = BubbleMax - 4;
			return t.Substring(0, cut).TrimEnd(',', ';', ':', '-', ' ') + "...";
		}

		/// <summary>Shows the agent's own words over its levy (nothing when it has no body: a dead agent still speaks in chat).</summary>
		public static bool Bubble(Agent a, string text)
		{
			var s = a.Soldier;
			if (s == null || s.NPC == null || !s.NPC.active || s.Record == null || s.Record.Dead) return false;
			DialogueSystem.AgentSay(s, BubbleText(text));
			return true;
		}

		// ---------------------------------------------------------------- who a line addresses
		private static string BaseName(string name)
		{
			if (string.IsNullOrEmpty(name)) return "";
			int sp = name.IndexOf(' ');
			return sp > 0 && name[sp - 1] == '.' && sp + 1 < name.Length ? name.Substring(sp + 1) : name;
		}
		private static bool Word(string text, string word, bool at)
		{
			if (string.IsNullOrWhiteSpace(word)) return false;
			return Regex.IsMatch(text, (at ? "(?<![\\w])@" : "(?<![\\w@])") + Regex.Escape(word) + "(?![\\w])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		}
		/// <summary>True when the line names this agent with an @ (@id, @name).</summary>
		public static bool Mentions(Agent a, string text) => Word(text, a.Id, true) || Word(text, a.Name, true) || Word(text, BaseName(a.Name), true);
		/// <summary>True when the line names this agent at all: an @, its full name or its name without rank.</summary>
		public static bool Names(Agent a, string text) => Mentions(a, text) || Word(text, a.Name, false) || Word(text, BaseName(a.Name), false);
		public static bool AtAll(string text) => Word(text, "all", true) || Word(text, "everyone", true);

		// ---------------------------------------------------------------- a human's burst of lines
		private sealed class Burst { public string From; public readonly List<string> Lines = new(); public long LastMs; }
		private static readonly Dictionary<string, Burst> Bursts = new();
		private static volatile int _burstCount;
		public static long BurstsJoined, BurstsSent;

		/// <summary>Any thread: a human's line joins that player's open burst.</summary>
		public static void HumanLine(string from, string text)
		{
			lock (Bursts)
			{
				if (!Bursts.TryGetValue(from, out var b)) Bursts[from] = b = new Burst { From = from };
				else BurstsJoined++;
				b.Lines.Add(text); b.LastMs = Environment.TickCount64; _burstCount = Bursts.Count;
			}
		}

		/// <summary>Main thread, every loop pass: a burst whose last line is older than the quiet gap becomes one chat event.</summary>
		public static void Flush()
		{
			if (_burstCount == 0) return;
			List<Burst> due = null;
			lock (Bursts)
			{
				long now = Environment.TickCount64; long gap = (long)(AgentMode.ChatBurstSec * 1000);
				foreach (var b in Bursts.Values) if (now - b.LastMs >= gap) (due ??= new()).Add(b);
				if (due != null) { foreach (var b in due) Bursts.Remove(b.From); _burstCount = Bursts.Count; }
			}
			if (due == null) return;
			foreach (var b in due) { try { Deliver(b.From, string.Join(" ", b.Lines)); BurstsSent++; } catch (Exception e) { Terraria.ModLoader.ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] chat burst threw " + e.Message); } }
		}

		/// <summary>One human message to the agents: those it names, else every agent.</summary>
		private static void Deliver(string from, string text)
		{
			if (text.Length > 1200) text = text.Substring(0, 1200);
			var all = AgentRegistry.Snapshot(); if (all.Count == 0) return;
			var named = AtAll(text) ? all : all.Where(a => Names(a, text)).ToList();
			if (named.Count == 0) named = all;
			foreach (var a in named) AgentRegistry.Emit(a, "chat", "<" + from + "> " + text, new JObject { ["from"] = from, ["addressed"] = named.Count < all.Count || all.Count == 1 });
		}

		/// <summary>High Command's line: every agent hears it now.</summary>
		public static void HighCommand(string text)
		{
			foreach (var a in AgentRegistry.Snapshot()) AgentRegistry.Emit(a, "chat", "<" + HighCommandName + "> " + text, new JObject { ["from"] = HighCommandName, ["addressed"] = true });
		}

		/// <summary>An agent's line wakes only the agents it addresses with an @ (so two agents never wake each other by chatting).</summary>
		public static void AgentLine(Agent speaker, string text)
		{
			bool atAll = AtAll(text);
			foreach (var a in AgentRegistry.Snapshot()) if (a != speaker && (atAll || Mentions(a, text))) AgentRegistry.Emit(a, "chat", "<" + speaker.Name + "> " + text, new JObject { ["from"] = speaker.Name, ["addressed"] = true });
		}

		/// <summary>Anything else that reached the chat (the game's own lines): wakes an agent it names.</summary>
		public static void SystemLine(string text)
		{
			foreach (var a in AgentRegistry.Snapshot()) if (Names(a, text)) AgentRegistry.Emit(a, "chat", text, new JObject { ["from"] = "" });
		}

		public static void Clear() { lock (Bursts) { Bursts.Clear(); _burstCount = 0; } }
	}
}
