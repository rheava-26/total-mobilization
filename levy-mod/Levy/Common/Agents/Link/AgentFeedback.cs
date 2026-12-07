using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using Terraria;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The check-in: every <see cref="AgentMode.CheckInMin"/> minutes of game time each agent is asked what it wants to do next and why, and whether anything in the game or its tools bugs it.
	/// The answer (and anything else the agent wants the players and builders to read) goes in with the feedback tool: one text file per agent in the run folder, <c>feedback/&lt;id&gt;.txt</c>, every entry stamped.
	/// </summary>
	public static class AgentFeedback
	{
		public const string Question = "What do you want to do next, and why? Anything bugging you in the game or your tools? Answer with the feedback tool (it is written down for the players), then carry on.";
		private static readonly Dictionary<string, (uint Last, int N)> _state = new();
		public static long Asked, Written;

		public static string PathOf(Agent a) => Path.Combine(AgentRunRecorder.RunDir ?? Path.Combine(AgentMode.OutDir ?? ".", "loose"), "feedback", a.Id + ".txt");

		/// <summary>Per world tick and agent: the check_in event once the interval has passed (the first one comes a full interval after the agent is first seen).</summary>
		public static void Tick(Agent a)
		{
			if (AgentMode.CheckInMin <= 0) return;
			uint now = Main.GameUpdateCount; uint every = (uint)Math.Max(60, AgentMode.CheckInMin * 3600);
			if (!_state.TryGetValue(a.Id, out var s)) { _state[a.Id] = (now, 0); return; }
			if (now < s.Last) { _state[a.Id] = (now, s.N); return; }   // the tick counter restarted (a new world)
			if (now - s.Last < every) return;
			Ask(a, s.N);
		}

		private static void Ask(Agent a, int before)
		{
			_state[a.Id] = (Main.GameUpdateCount, before + 1); Asked++;
			Append(a, "check-in " + (before + 1) + " asked", Question);
			AgentRegistry.Emit(a, "check_in", Question, new JObject { ["n"] = before + 1, ["interval_min"] = AgentMode.CheckInMin });
		}

		/// <summary>Lab: asks one agent now.</summary>
		public static void AskNow(Agent a) => Ask(a, _state.TryGetValue(a.Id, out var s) ? s.N : 0);

		public static void Reset() { _state.Clear(); }

		private static void Append(Agent a, string label, string text)
		{
			try
			{
				string path = PathOf(a); Directory.CreateDirectory(Path.GetDirectoryName(path));
				var p = a.Position; string at = p.HasValue ? $" at ({(int)(p.Value.X / 16)},{(int)(p.Value.Y / 16)})" : "";
				string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [play {Main.GameUpdateCount / 3600.0:0.0} min, tick {Main.GameUpdateCount}{at}] {label}: {text.Replace('\n', ' ').Trim()}";
				File.AppendAllText(path, line + "\n");
			}
			catch (Exception e) { Terraria.ModLoader.ModContent.GetInstance<global::Levy.Levy>()?.Logger.Warn("[AgentLink] feedback not written: " + e.Message); }
		}

		/// <summary>The feedback tool: writes the agent's text (kind: answer, bug, idea or note) into its feedback file and says where.</summary>
		public static JObject Write(Agent a, string text, string kind)
		{
			text = (text ?? "").Trim(); if (text.Length == 0) throw new ArgumentException("feedback: write what you want the players and builders to read (what you want to do next and why, what bugs you in the game or the tools)");
			if (text.Length > 4000) text = text.Substring(0, 4000);
			kind = string.IsNullOrWhiteSpace(kind) ? "answer" : kind.Trim().ToLowerInvariant();
			Append(a, kind, text); Written++;
			return new JObject { ["saved"] = true, ["kind"] = kind, ["file"] = "feedback/" + a.Id + ".txt", ["note"] = "written down with the time; the players and builders read it" };
		}
	}
}
