using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// An agent's own saved routines: a name and an ordered list of queue steps, kept in &lt;agent output folder&gt;/routines/&lt;agent id&gt;.json (one folder for every run, so a relaunch of the game keeps them,
	/// as it keeps the notes the agent writes). A step may carry parameters written as "$name" (a whole value, typed as given) or "$name+2" / "$name-1" (a number plus or minus a whole number);
	/// "$name" inside a longer text is replaced as text. Running a routine fills them from the args of the queue call.
	/// </summary>
	public static class Routines
	{
		public const int MaxRoutines = 40;
		private static string PathFor(Agent a) => Path.Combine(AgentMode.OutDir ?? ".", "routines", Safe(a.Id) + ".json");
		private static string Safe(string s) => Regex.Replace(s ?? "agent", @"[^A-Za-z0-9_\-]", "_");
		public static string CleanName(string n)
		{
			n = (n ?? "").Trim();
			if (!Regex.IsMatch(n, @"^[A-Za-z][A-Za-z0-9_\-]{0,39}$")) throw new ArgumentException($"routine name '{n}': use letters, digits, _ or -, starting with a letter (at most 40), such as rope_column");
			return n;
		}

		public static JObject LoadAll(Agent a)
		{
			try { string p = PathFor(a); if (File.Exists(p)) return JObject.Parse(File.ReadAllText(p)); } catch (Exception) { }
			return new JObject();
		}

		public static void Save(Agent a, string name, JArray steps, string note)
		{
			var all = LoadAll(a);
			if (all[name] == null && all.Count >= MaxRoutines) throw new ArgumentException($"you keep {all.Count} routines already (the most is {MaxRoutines}); delete one with routines {{delete: name}}");
			all[name] = new JObject { ["steps"] = steps, ["params"] = new JArray(ParamsOf(steps)), ["note"] = note ?? "" };
			string p = PathFor(a); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, all.ToString(Newtonsoft.Json.Formatting.Indented));
		}

		public static bool Delete(Agent a, string name)
		{
			var all = LoadAll(a); if (all[name] == null) return false;
			all.Remove(name); File.WriteAllText(PathFor(a), all.ToString(Newtonsoft.Json.Formatting.Indented)); return true;
		}

		private static readonly Regex Ph = new(@"\$([A-Za-z_][A-Za-z0-9_]*)");

		public static List<string> ParamsOf(JToken t)
		{
			var set = new List<string>();
			void Walk(JToken x)
			{
				if (x.Type == JTokenType.String) foreach (Match m in Ph.Matches((string)x)) if (!set.Contains(m.Groups[1].Value)) set.Add(m.Groups[1].Value);
				foreach (var c in x.Children()) Walk(c);
			}
			Walk(t); return set;
		}

		/// <summary>The steps with every $parameter replaced from args. A parameter with no value is an error that lists what the routine takes.</summary>
		public static JArray Fill(string name, JArray steps, JObject args)
		{
			var need = ParamsOf(steps); args ??= new JObject();
			var missing = need.Where(n => args[n] == null).ToList();
			if (missing.Count > 0) throw new ArgumentException($"routine '{name}' needs {string.Join(", ", missing.Select(m => "'" + m + "'"))} in args (it takes: {string.Join(", ", need)})");
			var extra = args.Properties().Select(p => p.Name).Where(n => !need.Contains(n)).ToList();
			if (extra.Count > 0) throw new ArgumentException($"routine '{name}' has no parameter {string.Join(", ", extra.Select(m => "'" + m + "'"))} (it takes: {(need.Count == 0 ? "none" : string.Join(", ", need))})");
			return (JArray)Sub(steps, args);
		}

		private static JToken Sub(JToken t, JObject args)
		{
			switch (t.Type)
			{
				case JTokenType.String:
				{
					string s = (string)t;
					var whole = Regex.Match(s, @"^\$([A-Za-z_][A-Za-z0-9_]*)(?:([+-])(\d+))?$");
					if (whole.Success)
					{
						var v = args[whole.Groups[1].Value];
						if (whole.Groups[2].Success)
						{
							if (v.Type != JTokenType.Integer && v.Type != JTokenType.Float) throw new ArgumentException($"parameter '{whole.Groups[1].Value}' is used as {s} and needs a number, got {v}");
							double d = (double)v + (whole.Groups[2].Value == "+" ? 1 : -1) * int.Parse(whole.Groups[3].Value);
							return v.Type == JTokenType.Integer ? new JValue((long)d) : new JValue(d);
						}
						return v.DeepClone();
					}
					return new JValue(Ph.Replace(s, m => { var v = args[m.Groups[1].Value]; return v == null ? m.Value : (v.Type == JTokenType.String ? (string)v : v.ToString(Newtonsoft.Json.Formatting.None)); }));
				}
				case JTokenType.Array: return new JArray(((JArray)t).Select(c => Sub(c, args)));
				case JTokenType.Object: { var o = new JObject(); foreach (var p in ((JObject)t).Properties()) o[p.Name] = Sub(p.Value, args); return o; }
				default: return t.DeepClone();
			}
		}
	}
}
