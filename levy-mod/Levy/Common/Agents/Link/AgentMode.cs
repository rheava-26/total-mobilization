using System;
using System.IO;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// THE agent mode switch (the only one: <see cref="Body.AgentSwitch.Master"/> reads this too) and run options. OFF unless one of three is set:
	/// env LEVY_AGENTMODE=1, the server config toggle (LevyConfig.AgentMode), or the run file &lt;save&gt;/Levy/AgentMode.json with "enabled": true.
	/// The run file is the "agent-mode config": it is read by the dedicated server or the single-player game only, never by an agent (agents have game tools and nothing else).
	/// Environment overrides: LEVY_AGENT_PORT (HTTP port, default 9330), LEVY_AGENT_ADMIN_TOKEN, LEVY_AGENT_PAUSE_ON (comma list of event kinds that freeze the world until the agent answers; default death,hp_low,boss_seen,script_done,script_stuck,nightfall,chat; none = never; * = all),
	/// LEVY_AGENT_SELFSTEP (1 = the mod steps the world itself when no client is connected; default on in agent mode), LEVY_AGENT_RECORD (1 = record the run), LEVY_AGENT_DIR (output folder), LEVY_AGENT_CHECKIN_MIN (minutes of game time between check_in events, default 10, 0 = off).
	/// </summary>
	public static class AgentMode
	{
		private static readonly bool EnvOn = Environment.GetEnvironmentVariable("LEVY_AGENTMODE") == "1";
		private static bool _on, _fileLooked, _fileOn; private static uint _offStamp = uint.MaxValue;
		/// <summary>True when agent mode is on for this process. Everything under Common/Agents checks this first and is inert otherwise.
		/// Once on it stays on for the process (the link's port and options are read once). While off it re-reads the config toggle at most every 2 s of game time, so a flip in the config takes effect.</summary>
		public static bool On
		{
			get
			{
				if (_on) return true;
				uint now = Main.GameUpdateCount;
				if (_offStamp != uint.MaxValue && now - _offStamp < 120 && now >= _offStamp) return false;
				_offStamp = now;
				if (!EnvOn && !ConfigSwitch() && !FileSwitch()) return false;
				Resolve(); return _on = true;
			}
		}

		public static int Port = 9330;
		public static string AdminToken;
		/// <summary>Event kinds that pause the world while the agent handles them (freeze-frame). Empty = real time.</summary>
		public static string[] PauseOn = Array.Empty<string>();
		/// <summary>The run set pauseOn itself (env or run file); single player's default is no freeze-frames otherwise.</summary>
		public static bool PauseOnSet;
		/// <summary>The freeze-frame kinds when the run sets none: the moments a player would stop and look (a death, low HP, a boss, a script that ended, nightfall, someone talking to the agent), not every sighting or hit. "none" turns it off, "*" freezes on everything.</summary>
		public const string DefaultPauseOn = "death,hp_low,boss_seen,script_done,script_stuck,nightfall,chat";
		/// <summary>Seconds a freeze-frame waits for the agent before the world resumes on its own (0 = forever).</summary>
		public static int PauseTimeoutSec = 120;
		public static bool SelfStep = true;
		/// <summary>New agent bodies start with what a new player character gets in the loaded mod set (LEVY_AGENT_STARTKIT=0 or "startKit": false turns it off for labs; spawn_agent start_kit overrides per body).</summary>
		public static bool StartKit = true;
		/// <summary>The world does not self-step while no agent session is polling (no tool call for <see cref="UnattendedSec"/> seconds): a run whose agent died or is thinking does not play on by itself.</summary>
		public static bool PauseUnattended;
		public static int UnattendedSec = 20;
		public static bool Record;
		/// <summary>Seconds of quiet that close a human's burst of chat lines into one chat event (LEVY_AGENT_CHAT_BURST, "chatBurstSec"; default 5).</summary>
		public static double ChatBurstSec = 5;
		/// <summary>While a human player is in the world the agent levies count as that player's levies (off by default; LEVY_AGENT_ATTACH=1, "attachCommander": true or the server config AgentAttachCommander turn it on). Attached or not, no Levy order, follow, hop or banner moves an agent body.</summary>
		public static bool AttachCommander;
		/// <summary>Minutes of game time between check_in events (LEVY_AGENT_CHECKIN_MIN, "checkInMin"; default 10, 0 = off): the agent is asked what it wants to do next and what bugs it, and answers with the feedback tool.</summary>
		public static double CheckInMin = 10;
		/// <summary>Ticks between shared world scans (perception).</summary>
		public static int ScanEvery = 20;
		/// <summary>Minutes between progress reports of a running script, and between map snapshots of a recorded run.</summary>
		public static double ReportEveryMin = 2, MapEveryMin = 5;
		/// <summary>Agent-run recording: ticks between body samples.</summary>
		public static int RecordEvery = 30;
		/// <summary>Tiles per pixel of the periodic world map (LEVY_AGENT_MAP_SCALE; 0 = 4 when the close-up view record is on, else 2).</summary>
		public static int MapScale;
		public static string OutDir;
		/// <summary>Mission control's experiment tools (edit tiles, spawn NPCs, High Command lines, pause) for operator experiments. Off by default; only LEVY_AGENT_EXPERIMENT=1 or "experiment": true in AgentMode.json turns it on. Real runs never do: their rule is no world edits.</summary>
		public static bool Experiment;
		public static JObject File;

		private static bool FileSwitch()
		{
			if (_fileLooked) return _fileOn;
			_fileLooked = true;
			try
			{
				string p = Path.Combine(Main.SavePath, "Levy", "AgentMode.json");
				if (System.IO.File.Exists(p)) { File = JObject.Parse(System.IO.File.ReadAllText(p)); _fileOn = (bool?)File["enabled"] ?? false; }
			}
			catch (Exception e) { ModContent.GetInstance<global::Levy.Levy>()?.Logger.Warn("[AgentLink] AgentMode.json unreadable: " + e.Message); }
			return _fileOn;
		}

		private static void Resolve()
		{
			FileSwitch(); // the run file also carries the options
			Port = Int(Env("LEVY_AGENT_PORT") ?? (string)File?["port"], 9330);
			AdminToken = Env("LEVY_AGENT_ADMIN_TOKEN") ?? (string)File?["adminToken"] ?? NewToken();
			PauseOnSet = (Env("LEVY_AGENT_PAUSE_ON") ?? (string)File?["pauseOn"]) != null;
			PauseOn = ParsePauseOn(Env("LEVY_AGENT_PAUSE_ON") ?? (string)File?["pauseOn"]);
			PauseTimeoutSec = Int(Env("LEVY_AGENT_PAUSE_TIMEOUT") ?? (string)File?["pauseTimeoutSec"], 120);
			SelfStep = (Env("LEVY_AGENT_SELFSTEP") ?? (string)File?["selfStep"] ?? "1") != "0";
			PauseUnattended = (Env("LEVY_AGENT_PAUSE_UNATTENDED") ?? (string)File?["pauseUnattended"] ?? "0") == "1";
			UnattendedSec = Math.Clamp(Int(Env("LEVY_AGENT_UNATTENDED_SEC") ?? (string)File?["unattendedSec"], 20), 1, 3600);
			StartKit = (Env("LEVY_AGENT_STARTKIT") ?? File?["startKit"]?.ToString().ToLowerInvariant() ?? "1") is not ("0" or "false");
			ChatBurstSec = Math.Clamp(Dbl(Env("LEVY_AGENT_CHAT_BURST") ?? (string)File?["chatBurstSec"], 5), 0.2, 60);
			AttachCommander = (Env("LEVY_AGENT_ATTACH") ?? File?["attachCommander"]?.ToString().ToLowerInvariant() ?? (ConfigAttach() ? "1" : "0")) is "1" or "true";
			CheckInMin = Math.Clamp(Dbl(Env("LEVY_AGENT_CHECKIN_MIN") ?? (string)File?["checkInMin"], 10), 0, 24 * 60);
			Record = (Env("LEVY_AGENT_RECORD") ?? (string)File?["record"] ?? "0") == "1";
			ScanEvery = Math.Clamp(Int(Env("LEVY_AGENT_SCAN_EVERY") ?? (string)File?["scanEvery"], 20), 1, 600);
			ReportEveryMin = Dbl(Env("LEVY_AGENT_REPORT_MIN") ?? (string)File?["reportEveryMin"], 2);
			MapEveryMin = Dbl(Env("LEVY_AGENT_MAP_MIN") ?? (string)File?["mapEveryMin"], 5);
			MapScale = Math.Clamp(Int(Env("LEVY_AGENT_MAP_SCALE") ?? (string)File?["mapScale"], 0), 0, 16);
			Experiment = (Env("LEVY_AGENT_EXPERIMENT") ?? File?["experiment"]?.ToString().ToLowerInvariant() ?? "0") is "1" or "true";
			OutDir = Env("LEVY_AGENT_DIR") ?? (string)File?["outDir"] ?? Path.Combine(Main.SavePath, "Levy", "AgentRuns");
		}

		/// <summary>Single player: the options a human playing in the same process needs. No self-step (the game updates the world), no waiting for an unattended agent (it would freeze the human), the agent levies always count as the human's, and
		/// no freeze-frames unless the run asks for them (the human is playing; a freeze-frame ends on the resume key or within 30 s).</summary>
		public static void ApplySinglePlayer()
		{
			SelfStep = false; PauseUnattended = false; AttachCommander = true;
			if (!PauseOnSet) PauseOn = Array.Empty<string>();
			PauseTimeoutSec = PauseTimeoutSec <= 0 ? 30 : Math.Min(PauseTimeoutSec, 30);
		}

		/// <summary>The server config's agent-mode toggle (LevyConfig.AgentMode).</summary>
		private static bool ConfigSwitch()
		{
			try { return global::Levy.Common.Config.LevyConfig.Get?.AgentMode == true; }
			catch (Exception) { return false; }
		}

		private static bool ConfigAttach()
		{
			try { return global::Levy.Common.Config.LevyConfig.Get?.AgentAttachCommander ?? false; }
			catch (Exception) { return false; }
		}

		/// <summary>The live truth about time for an agent: whether the world freezes for it (never, or on which event kinds) and that a human player sees everything as it happens. Shown in status and by /health.</summary>
		public static string TimeNote(string[] narrowedTo = null)
		{
			var kinds = narrowedTo ?? PauseOn;
			string human = AgentSp.Active ? " The human player runs this world on their own computer and sees everything in real time; if they pause the game, time stops for you too and your acting calls wait." : " A human player in the world sees everything in real time.";
			if (kinds.Length == 0) return "Time: the world never pauses for you. It keeps running in real time while you think." + human;
			string list = Array.IndexOf(kinds, "*") >= 0 ? "every event" : string.Join(", ", kinds);
			return $"Time: the world runs in real time except that it freezes on {list} until your next call (at most {(PauseTimeoutSec > 0 ? PauseTimeoutSec + " s" : "until you answer")})." + human;
		}

		private static string Env(string k) { string v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? null : v; }
		private static int Int(string s, int d) => int.TryParse(s, out int v) ? v : d;
		private static double Dbl(string s, double d) => double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : d;

		public static string NewToken()
		{
			var b = new byte[16]; System.Security.Cryptography.RandomNumberGenerator.Fill(b);
			return Convert.ToHexString(b).ToLowerInvariant();
		}

		/// <summary>The freeze-frame kinds for a setting: unset = <see cref="DefaultPauseOn"/>, "none" = never, otherwise the comma list ("*" = every kind).</summary>
		public static string[] ParsePauseOn(string setting)
		{
			string pause = string.IsNullOrWhiteSpace(setting) ? DefaultPauseOn : setting;
			return pause.Trim().Equals("none", StringComparison.OrdinalIgnoreCase) ? Array.Empty<string>() : pause.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		}

		public static bool PausesOn(string kind) { foreach (var k in PauseOn) if (k == kind || k == "*") return true; return false; }
	}
}
