using System;
using System.IO;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Agent mode switch and run options. OFF unless LEVY_AGENTMODE=1 is set or the run file &lt;save&gt;/Levy/AgentMode.json exists with "enabled": true.
	/// The run file is the "agent-mode config": it is read by the dedicated server only, never by an agent (agents have game tools and nothing else).
	/// Environment overrides: LEVY_AGENT_PORT (HTTP port, default 9330), LEVY_AGENT_ADMIN_TOKEN, LEVY_AGENT_PAUSE_ON (comma list of event kinds that freeze the world until the agent answers),
	/// LEVY_AGENT_SELFSTEP (1 = the mod steps the world itself when no client is connected; default on in agent mode), LEVY_AGENT_RECORD (1 = record the run), LEVY_AGENT_DIR (output folder).
	/// </summary>
	public static class AgentMode
	{
		private static bool? _on;
		/// <summary>True when agent mode is on for this process. Everything under Common/Agents checks this first and is inert otherwise.</summary>
		public static bool On => _on ??= Resolve();

		public static int Port = 9330;
		public static string AdminToken;
		/// <summary>Event kinds that pause the world while the agent handles them (freeze-frame). Empty = real time.</summary>
		public static string[] PauseOn = Array.Empty<string>();
		/// <summary>Seconds a freeze-frame waits for the agent before the world resumes on its own (0 = forever).</summary>
		public static int PauseTimeoutSec = 120;
		public static bool SelfStep = true;
		public static bool Record;
		/// <summary>Ticks between shared world scans (perception).</summary>
		public static int ScanEvery = 20;
		/// <summary>Minutes between progress reports of a running script, and between map snapshots of a recorded run.</summary>
		public static double ReportEveryMin = 2, MapEveryMin = 5;
		/// <summary>Agent-run recording: ticks between body samples.</summary>
		public static int RecordEvery = 30;
		public static string OutDir;
		public static JObject File;

		private static bool Resolve()
		{
			bool env = Environment.GetEnvironmentVariable("LEVY_AGENTMODE") == "1";
			bool file = false;
			try
			{
				string p = Path.Combine(Main.SavePath, "Levy", "AgentMode.json");
				if (System.IO.File.Exists(p)) { File = JObject.Parse(System.IO.File.ReadAllText(p)); file = (bool?)File["enabled"] ?? false; }
			}
			catch (Exception e) { ModContent.GetInstance<global::Levy.Levy>()?.Logger.Warn("[AgentLink] AgentMode.json unreadable: " + e.Message); }
			if (!env && !file && !ConfigSwitch()) return false;
			Port = Int(Env("LEVY_AGENT_PORT") ?? (string)File?["port"], 9330);
			AdminToken = Env("LEVY_AGENT_ADMIN_TOKEN") ?? (string)File?["adminToken"] ?? NewToken();
			string pause = Env("LEVY_AGENT_PAUSE_ON") ?? (string)File?["pauseOn"] ?? "";
			PauseOn = pause.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			PauseTimeoutSec = Int(Env("LEVY_AGENT_PAUSE_TIMEOUT") ?? (string)File?["pauseTimeoutSec"], 120);
			SelfStep = (Env("LEVY_AGENT_SELFSTEP") ?? (string)File?["selfStep"] ?? "1") != "0";
			Record = (Env("LEVY_AGENT_RECORD") ?? (string)File?["record"] ?? "0") == "1";
			ScanEvery = Math.Clamp(Int(Env("LEVY_AGENT_SCAN_EVERY") ?? (string)File?["scanEvery"], 20), 1, 600);
			ReportEveryMin = Dbl(Env("LEVY_AGENT_REPORT_MIN") ?? (string)File?["reportEveryMin"], 2);
			MapEveryMin = Dbl(Env("LEVY_AGENT_MAP_MIN") ?? (string)File?["mapEveryMin"], 5);
			OutDir = Env("LEVY_AGENT_DIR") ?? (string)File?["outDir"] ?? Path.Combine(Main.SavePath, "Levy", "AgentRuns");
			return true;
		}

		/// <summary>The server config's agent-mode switch (LevyConfig.AgentMode, added by the body builder), read by name so this builds without it.</summary>
		private static bool ConfigSwitch()
		{
			try { var c = global::Levy.Common.Config.LevyConfig.Get; var f = c?.GetType().GetField("AgentMode"); return f != null && f.FieldType == typeof(bool) && (bool)f.GetValue(c); }
			catch (Exception) { return false; }
		}

		private static string Env(string k) { string v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? null : v; }
		private static int Int(string s, int d) => int.TryParse(s, out int v) ? v : d;
		private static double Dbl(string s, double d) => double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : d;

		public static string NewToken()
		{
			var b = new byte[16]; System.Security.Cryptography.RandomNumberGenerator.Fill(b);
			return Convert.ToHexString(b).ToLowerInvariant();
		}

		public static bool PausesOn(string kind) { foreach (var k in PauseOn) if (k == kind || k == "*") return true; return false; }
	}
}
