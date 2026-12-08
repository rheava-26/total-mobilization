using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Agents.Scripts;

namespace Levy.Common.Agents.Link
{
	/// <summary>One named wake timer of an agent.</summary>
	public sealed class AgentTimer
	{
		public string Name, Kind, Note, Text; public bool Repeat;
		/// <summary>clock: the in-game hour (0..24) to wake at; prev is the last clock read (a crossing fires it, so a night skipped by sleeping still wakes).</summary>
		public double Hour, PrevHour = -1;
		/// <summary>real: wall milliseconds (Environment.TickCount64); game: world ticks (Main.GameUpdateCount).</summary>
		public long Due, Interval;
		public Cond Cond; public bool Armed = true; public uint LastCheck; public int Fired;
		public long Created;
	}

	/// <summary>
	/// The timer tool: wake me at an in-game time (dawn, dusk, noon, midnight, HH:MM), after N real seconds, after N in-game minutes or hours, or when a condition holds (the Cond language: hp, dist:&lt;person&gt;,
	/// bag:&lt;item&gt;, enemy:&lt;type&gt;, enemies, time, biome...). One-off or repeating, named so it can be listed and cancelled. A firing timer is a "timer" event, which always wakes.
	/// </summary>
	public static class AgentTimers
	{
		public const int MaxTimers = 20; public const int TicksPerGameMinute = 60;

		public static double ClockHour() => ((Main.dayTime ? 4.5 : 19.5) + Main.time / 3600.0) % 24.0;
		public static string ClockText(double h) { int m = (int)Math.Round(h * 60) % 1440; return $"{m / 60:00}:{m % 60:00}"; }

		/// <summary>An in-game clock time: dawn 04:30, noon, dusk 19:30, midnight, or HH:MM (24 h, or 7:30pm).</summary>
		public static double ParseHour(string s)
		{
			string t = (s ?? "").Trim().ToLowerInvariant();
			switch (t) { case "dawn": case "sunrise": case "daybreak": return 4.5; case "noon": case "midday": return 12; case "dusk": case "sunset": case "nightfall": return 19.5; case "midnight": return 0; }
			var m = Regex.Match(t, @"^(\d{1,2})(?::(\d{2}))?\s*(am|pm)?$");
			if (!m.Success) throw new ArgumentException($"timer: can't read the time '{s}'. Use dawn, dusk, noon, midnight or HH:MM (in-game clock, 24 h; the sun comes up at 04:30 and goes down at 19:30)");
			int h = int.Parse(m.Groups[1].Value), mi = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
			if (m.Groups[3].Success) { if (h < 1 || h > 12) throw new ArgumentException($"timer: '{s}' is not a clock time"); h = h % 12 + (m.Groups[3].Value == "pm" ? 12 : 0); }
			if (h > 23 || mi > 59) throw new ArgumentException($"timer: '{s}' is not a clock time (HH:MM, 00:00 to 23:59)");
			return h + mi / 60.0;
		}

		private static bool Crossed(double prev, double cur, double target)
		{
			double d1 = ((target - prev) % 24 + 24) % 24, d2 = ((cur - prev) % 24 + 24) % 24;
			return d1 > 0 && d1 <= d2 && d2 < 12;
		}

		public static JObject Call(Agent a, JObject j)
		{
			string name = null; { var t = j["name"]; if (t != null && t.Type != JTokenType.Null) name = ((string)t).Trim(); }
			if (j["cancel"] != null && j["cancel"].Type != JTokenType.Null && !(j["cancel"].Type == JTokenType.Boolean && !(bool)j["cancel"]))
			{
				string c = j["cancel"].Type == JTokenType.Boolean ? name : (string)j["cancel"];
				int n;
				if (string.Equals(c, "all", StringComparison.OrdinalIgnoreCase)) { n = a.Timers.Count; a.Timers.Clear(); }
				else
				{
					if (string.IsNullOrEmpty(c)) throw new ArgumentException("timer cancel: give the name of the timer (or \"all\"); timer {list:true} shows them");
					n = a.Timers.RemoveAll(x => string.Equals(x.Name, c, StringComparison.OrdinalIgnoreCase));
					if (n == 0) throw new ArgumentException($"you have no timer '{c}'" + (a.Timers.Count > 0 ? "; yours: " + string.Join(", ", a.Timers.Select(x => x.Name)) : "; you have no timers"));
				}
				return new JObject { ["cancelled"] = n, ["timers"] = List(a) };
			}
			bool anySpec = new[] { "at", "in_s", "in_game_min", "in_game_hours", "when" }.Any(k => j[k] != null && j[k].Type != JTokenType.Null);
			if (!anySpec || (bool?)j["list"] == true) return new JObject { ["timers"] = List(a), ["game_clock"] = ClockText(ClockHour()), ["how"] = "set one with at (dawn|dusk|noon|midnight|HH:MM), in_s (real seconds), in_game_min, in_game_hours or when (a condition such as 'hp < 40%', 'dist:Montiago > 40', 'bag:Wood >= 50', 'enemy:Zombie > 0', 'enemies == 0', 'time == day', 'biome == jungle'); repeat:true for a repeating one; cancel:<name> removes one" };
			int given = new[] { "at", "in_s", "in_game_min", "in_game_hours", "when" }.Count(k => j[k] != null && j[k].Type != JTokenType.Null);
			if (given > 1) throw new ArgumentException("timer: give one of at, in_s, in_game_min, in_game_hours or when (set several timers for several wake-ups)");
			bool replaced = false;
			if (name == null) { int k = 1; while (a.Timers.Any(x => x.Name == "t" + k)) k++; name = "t" + k; }
			if (!Regex.IsMatch(name, @"^[A-Za-z0-9_\- ]{1,40}$")) throw new ArgumentException("timer: the name is 1 to 40 letters, digits, spaces, - or _");
			var old = a.Timers.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
			if (old == null && a.Timers.Count >= MaxTimers) throw new ArgumentException($"timer: you already have {MaxTimers} timers; cancel one first (timer {{list:true}})");
			var tm = new AgentTimer { Name = name, Note = (string)j["note"], Repeat = (bool?)j["repeat"] ?? false, Created = Environment.TickCount64 };
			double now = ClockHour(); string describe; string eta = null;
			if (j["at"] != null && j["at"].Type != JTokenType.Null)
			{
				string at = (string)j["at"]; tm.Kind = "clock"; tm.Hour = ParseHour(at); tm.PrevHour = now;
				double wait = ((tm.Hour - now) % 24 + 24) % 24; if (wait < 1e-6) wait = 24;
				describe = $"at in-game {ClockText(tm.Hour)} ({at.Trim()}){(tm.Repeat ? ", every day" : "")}"; eta = $"in about {wait * 60:0} in-game minutes ({wait * 3600 / 60:0} s at normal speed)";
			}
			else if (j["in_s"] != null && j["in_s"].Type != JTokenType.Null)
			{
				double s = (double)j["in_s"]; if (s < 1 || s > 86400) throw new ArgumentException("timer: in_s is 1 to 86400 real seconds");
				tm.Kind = "real"; tm.Interval = (long)(s * 1000); tm.Due = Environment.TickCount64 + tm.Interval; describe = $"after {s:0.#} real seconds{(tm.Repeat ? ", repeating" : "")}"; eta = $"in {s:0.#} s";
			}
			else if (j["in_game_min"] != null && j["in_game_min"].Type != JTokenType.Null || j["in_game_hours"] != null && j["in_game_hours"].Type != JTokenType.Null)
			{
				double min = j["in_game_min"] != null && j["in_game_min"].Type != JTokenType.Null ? (double)j["in_game_min"] : (double)j["in_game_hours"] * 60;
				if (min < 1 || min > 24 * 60 * 7) throw new ArgumentException("timer: in_game_min is 1 to 10080 (in_game_hours up to 168)");
				tm.Kind = "game"; tm.Interval = (long)(min * TicksPerGameMinute); tm.Due = (long)Main.GameUpdateCount + tm.Interval;
				describe = $"after {min:0.#} in-game minutes{(tm.Repeat ? ", repeating" : "")}"; eta = $"in {min * TicksPerGameMinute / 60.0:0} s at normal speed";
			}
			else
			{
				tm.Kind = "cond"; tm.Text = (string)j["when"]; tm.Cond = Cond.Parse(tm.Text, "timer when");
				string nowTxt = null; bool holds = false; try { holds = tm.Cond.Eval(a, out nowTxt); } catch (ArgumentException e) { nowTxt = e.Message; }
				describe = $"when {tm.Text}{(tm.Repeat ? " (again each time it becomes true anew)" : "")}"; eta = holds ? "the condition holds now, so it fires on the next tick" : "waiting for it to hold; now: " + nowTxt;
			}
			if (old != null) { a.Timers.Remove(old); replaced = true; }
			a.Timers.Add(tm);
			return new JObject { ["timer"] = name, ["wakes"] = describe, ["fires"] = eta, ["replaced"] = replaced, ["game_clock"] = ClockText(now), ["note"] = "a 'timer' event always wakes wait_for_event, whatever your wake_rules say" };
		}

		public static JArray List(Agent a)
		{
			var l = new JArray(); long rn = Environment.TickCount64; double now = ClockHour();
			foreach (var t in a.Timers)
			{
				var o = new JObject { ["name"] = t.Name, ["kind"] = t.Kind, ["repeat"] = t.Repeat, ["fired"] = t.Fired, ["note"] = t.Note };
				switch (t.Kind)
				{
					case "clock": o["at"] = ClockText(t.Hour); o["in_game_min"] = Math.Round(((t.Hour - now) % 24 + 24) % 24 * 60); break;
					case "real": o["in_s"] = Math.Max(0, (t.Due - rn) / 1000); break;
					case "game": o["in_game_min"] = Math.Max(0, (t.Due - (long)Main.GameUpdateCount) / TicksPerGameMinute); break;
					case "cond": o["when"] = t.Text; o["armed"] = t.Armed; break;
				}
				l.Add(o);
			}
			return l;
		}

		/// <summary>Per world tick (main thread): fires what is due.</summary>
		public static void Tick(Agent a)
		{
			if (a.Timers.Count == 0) return;
			long rn = Environment.TickCount64; uint gt = Main.GameUpdateCount; double now = ClockHour();
			foreach (var t in a.Timers.ToArray())
			{
				bool fire = false; string why = null;
				switch (t.Kind)
				{
					case "clock":
						if (t.PrevHour >= 0 && Crossed(t.PrevHour, now, t.Hour)) { fire = true; why = $"it is {ClockText(t.Hour)} in game"; }
						t.PrevHour = now; break;
					case "real":
						if (rn >= t.Due) { fire = true; why = $"{t.Interval / 1000.0:0.#} real seconds passed"; if (t.Repeat) t.Due = rn + t.Interval; } break;
					case "game":
						if (gt >= t.Due) { fire = true; why = $"{t.Interval / (double)TicksPerGameMinute:0.#} in-game minutes passed"; if (t.Repeat) t.Due = gt + t.Interval; } break;
					case "cond":
						if (gt - t.LastCheck < 10) break; t.LastCheck = gt;
						bool holds; string nowTxt;
						try { holds = t.Cond.Eval(a, out nowTxt); } catch (ArgumentException) { break; }
						if (!holds) { t.Armed = true; break; }
						if (t.Armed) { fire = true; why = $"{t.Text} holds ({nowTxt})"; t.Armed = false; }
						break;
				}
				if (!fire) continue;
				t.Fired++; if (!t.Repeat) a.Timers.Remove(t);
				string text = $"Timer '{t.Name}': {why}." + (string.IsNullOrEmpty(t.Note) ? "" : " " + t.Note);
				AgentRegistry.Emit(a, "timer", text, new JObject { ["name"] = t.Name, ["kind"] = t.Kind, ["note"] = t.Note, ["why"] = why, ["game_clock"] = ClockText(now), ["repeating"] = t.Repeat });
			}
		}
	}
}
