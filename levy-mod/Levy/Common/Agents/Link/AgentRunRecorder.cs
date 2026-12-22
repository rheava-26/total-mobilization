using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The agent run's record, for watching and replays: one folder per run under <see cref="AgentMode.OutDir"/> (run-yyyyMMdd-HHmmss/):
	///   run.jsonl   header, then one JSON object per line: "s" body samples of every agent every <see cref="AgentMode.RecordEvery"/> ticks (record on), "e" events, "d" decisions
	///               (every acting tool call with its args and result), "c" chat lines, "m" map snapshots; tools/agents/runview.py turns it into highlights and a page;
	///   maps/       world map PNGs (Terraria map colours, agents marked) every <see cref="AgentMode.MapEveryMin"/> minutes (record on) and on request;
	///   notes/      each agent's notes (the notes tool);
	///   tokens.json the admin and agent tokens: the operator's file, never handed to an agent.
	/// Events, decisions and chat are always written in agent mode (they are small); samples and periodic maps only with record on.
	/// </summary>
	public static class AgentRunRecorder
	{
		public static string RunDir, TokenFile = "(not started)";
		private static StreamWriter _w; private static readonly object Lock = new();
		private static uint _lastMap; private static DateTime _lastFlush;
		public static long Lines;

		public static void Begin()
		{
			try
			{
				RunDir = Path.Combine(AgentMode.OutDir, "run-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
				Directory.CreateDirectory(Path.Combine(RunDir, "maps")); Directory.CreateDirectory(Path.Combine(RunDir, "notes"));
				_w = new StreamWriter(Path.Combine(RunDir, "run.jsonl"), false) { AutoFlush = false };
				TokenFile = Path.Combine(RunDir, "tokens.json");
				Write(new JObject { ["t"] = "header", ["format"] = 2, ["view"] = AgentMode.Record ? "view.jsonl" : null, ["world"] = Main.worldName, ["w"] = Main.maxTilesX, ["h"] = Main.maxTilesY, ["surface"] = (int)Main.worldSurface, ["rock"] = (int)Main.rockLayer, ["spawn"] = new JArray(Main.spawnTileX, Main.spawnTileY), ["record"] = AgentMode.Record, ["record_every"] = AgentMode.RecordEvery, ["pause_on"] = new JArray(AgentMode.PauseOn), ["experiment"] = AgentMode.Experiment, ["started"] = DateTime.Now.ToString("o") });
				WriteTokens();
				if (AgentMode.Record) AgentViewRecorder.Begin(RunDir);
				_lastMap = Main.GameUpdateCount;
			}
			catch (Exception e) { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] run recorder did not start: " + e.Message); _w = null; }
		}

		public static void End()
		{
			AgentViewRecorder.End();
			lock (Lock) { try { _w?.Flush(); _w?.Dispose(); } catch (Exception) { } _w = null; }
		}

		public static void WriteTokens()
		{
			try
			{
				var o = new JObject { ["url"] = $"http://127.0.0.1:{AgentMode.Port}", ["admin_token"] = AgentMode.AdminToken, ["mission_url"] = AgentMission.Url(), ["agents"] = new JArray(AgentRegistry.Snapshot().Select(a => new JObject { ["id"] = a.Id, ["name"] = a.Name, ["levy_id"] = a.LevyId, ["token"] = a.Token })) };
				File.WriteAllText(TokenFile, o.ToString());
			}
			catch (Exception) { }
		}

		public static string NotesPath(Agent a) => Path.Combine(RunDir ?? Path.Combine(AgentMode.OutDir ?? ".", "loose"), "notes", a.Id + ".txt");

		private static void Write(JObject o)
		{
			lock (Lock)
			{
				if (_w == null) return;
				_w.WriteLine(o.ToString(Formatting.None)); Lines++;
				if ((DateTime.UtcNow - _lastFlush).TotalSeconds > 1) { _w.Flush(); _lastFlush = DateTime.UtcNow; }
			}
		}

		public static void Event(Agent a, AgentEvent e) { var o = e.ToJson(); o["t"] = "e"; o["agent"] = a.Id; Write(o); }
		public static void ChatLine(string from, string text) => Write(new JObject { ["t"] = "c", ["tick"] = Main.GameUpdateCount, ["from"] = from ?? "", ["text"] = text });
		public static void Decision(Agent a, string tool, JObject args, JObject reply)
		{
			var res = reply["result"]; string r = res?.ToString(Formatting.None) ?? ""; if (r.Length > 400) r = r.Substring(0, 400) + "...";
			JToken ja = args; string aj = args?.ToString(Formatting.None) ?? "";
			if (aj.Length > 6000) ja = new JObject { ["_cut"] = aj.Substring(0, 6000), ["_len"] = aj.Length };
			if (args != null) foreach (var k in new[] { "item_type", "item", "type", "recipe_item" }) if (args[k]?.Type == JTokenType.Integer) AgentViewRecorder.NoteItem((int)args[k]);
			Write(new JObject { ["t"] = "d", ["tick"] = Main.GameUpdateCount, ["agent"] = a.Id, ["tool"] = tool, ["args"] = ja, ["result"] = r });
		}

		/// <summary>An operator intervention from mission control's experiment mode: the op, its arguments and what it did (or the error), with the game tick and wall time.</summary>
		public static void Operator(string op, JObject args, JObject result)
		{
			Write(new JObject { ["t"] = "op", ["tick"] = Main.GameUpdateCount, ["utc"] = DateTime.UtcNow.ToString("o"), ["op"] = op, ["args"] = args, ["result"] = result });
			ModContent.GetInstance<global::Levy.Levy>().Logger.Info("[AgentLink] operator intervention (mission control): " + op + " " + args.ToString(Formatting.None) + " -> " + (result?.ToString(Formatting.None) ?? ""));
		}

		public static void Tactic(Agent a, string why, string item, AgentActionResult r) => Write(new JObject { ["t"] = "d", ["tick"] = Main.GameUpdateCount, ["agent"] = a.Id, ["tool"] = "tactic:" + why, ["args"] = new JObject { ["item"] = item }, ["result"] = r?.ToString() ?? "null" });

		public static void Tick(List<Agent> agents)
		{
			if (!AgentMode.Record || _w == null) return;
			uint now = Main.GameUpdateCount;
			if (now % (uint)Math.Max(1, AgentMode.RecordEvery) == 0 && agents.Count > 0)
			{
				var arr = new JArray();
				foreach (var a in agents)
				{
					var p = a.Position; var n = a.Npc; var b = a.Body;
					arr.Add(new JArray(a.Id, p.HasValue ? Math.Round(p.Value.X / 16, 1) : (object)null, p.HasValue ? Math.Round(p.Value.Y / 16, 1) : (object)null, n?.life ?? 0, n?.lifeMax ?? 0, a.Soldier?.State.ToString() ?? "", b?.CurrentAction ?? "", a.Script?.Name ?? "", a.Soldier?.TargetIndex ?? -1,
						a.Record?.Mana ?? 0, a.Record?.MaxMana ?? 0, a.Soldier?.Defense ?? 0, a.Record != null && a.Record.Dead ? 1 : 0, ScriptProgress(a),
						a.Soldier?.OvBrainName ?? "", a.Soldier?.OvMoveRecent((uint)Math.Max(1, AgentMode.RecordEvery)) ?? ""));   // overlap (tools/agents/OVERLAP_AUDIT.md): the Levy system that decided the goal at the last think, and the one that moved the body instead of its walk since the last sample
				}
				Write(new JObject { ["t"] = "s", ["tick"] = now, ["day"] = Main.dayTime, ["time"] = (int)Main.time, ["a"] = arr });
			}
			if (AgentViewRecorder.On) AgentViewRecorder.Tick(agents, now);
			if (AgentMode.MapEveryMin > 0 && now - _lastMap >= AgentMode.MapEveryMin * 3600) { _lastMap = now; MapSnapshot("periodic", AgentMode.MapScale > 0 ? AgentMode.MapScale : AgentViewRecorder.On ? 4 : 2, false); }
		}

		public static string ScriptProgress(Agent a)
		{
			try { return a.Script == null || a.Script.Finished ? "" : (a.Script.Suspended ? "fighting; " : "") + a.Script.Progress(); } catch (Exception) { return ""; }
		}

		/// <summary>Writes a world map PNG into the run folder; returns its path.</summary>
		public static string MapSnapshot(string why, int scale, bool exploredOnly)
		{
			if (RunDir == null) return null;
			var png = MapRender.WorldMap(AgentRegistry.Snapshot(), Math.Clamp(scale, 1, 16), exploredOnly);
			string path = Path.Combine(RunDir, "maps", $"map_{Main.GameUpdateCount:D9}{(exploredOnly ? "_explored" : "")}.png");
			File.WriteAllBytes(path, png);
			Write(new JObject { ["t"] = "m", ["tick"] = Main.GameUpdateCount, ["why"] = why, ["file"] = Path.GetFileName(path), ["scale"] = scale, ["agents"] = new JArray(AgentRegistry.Snapshot().Select(a => { var p = a.Position; return new JArray(a.Id, p.HasValue ? (int)(p.Value.X / 16) : -1, p.HasValue ? (int)(p.Value.Y / 16) : -1); })) });
			return path;
		}
	}
}
