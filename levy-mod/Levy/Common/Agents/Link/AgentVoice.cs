using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Agent voices. Each agent has a speech voice: an id from the catalog (AgentVoices.json, shared with tools/agents/voice/voices.json), saved on its levy record (<c>SoldierRecord.Voice</c>, like its look),
	/// chosen by the agent with the <c>set_voice</c> tool or by the operator with <c>/admin/set_voice {agent, voice}</c>; until chosen it has a default picked from its levy id among the voices of its body's gender.
	/// Every <c>say</c> line is also appended to a speech feed (<c>GET /admin/speech?since=N</c>, admin token only): the player's PC reads it and speaks each line in the agent's voice (tools/agents/voice/).
	/// Nothing here is shown in game and no agent tool reads the feed.
	/// </summary>
	public static class AgentVoice
	{
		public sealed class VoiceInfo { public string Id, Model, Quality, Gender, Short, Description; public double LengthScale = 1; }

		private static List<VoiceInfo> _catalog;
		private static readonly object CatalogLock = new();
		public static List<VoiceInfo> Catalog()
		{
			lock (CatalogLock)
			{
				if (_catalog != null) return _catalog;
				var mod = ModContent.GetInstance<global::Levy.Levy>();
				var j = JObject.Parse(new UTF8Encoding(false).GetString(mod.GetFileBytes("Common/Agents/Link/AgentVoices.json")).TrimStart((char)0xFEFF));
				_catalog = ((JArray)j["voices"]).Select(v => new VoiceInfo { Id = (string)v["id"], Model = (string)v["model"], Quality = (string)v["quality"], Gender = (string)v["gender"], Short = (string)v["short"], Description = (string)v["description"], LengthScale = (double?)v["length_scale"] ?? 1 }).ToList();
				return _catalog;
			}
		}

		public static VoiceInfo Find(string id) => string.IsNullOrWhiteSpace(id) ? null : Catalog().FirstOrDefault(v => string.Equals(v.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

		/// <summary>The default voice of a levy: the same levy always gets the same one, from the voices of its body's gender.</summary>
		public static VoiceInfo DefaultFor(int levyId, bool male)
		{
			var all = Catalog(); var same = all.Where(v => v.Gender == (male ? "m" : "f")).ToList(); if (same.Count == 0) same = all;
			return same[((levyId % same.Count) + same.Count) % same.Count];
		}

		/// <summary>The voice an agent speaks in now: the one it chose, else its default.</summary>
		public static VoiceInfo Of(Agent a)
		{
			var rec = a.Record;
			var chosen = Find(rec?.Voice);
			return chosen ?? DefaultFor(a.LevyId, rec?.Male ?? true);
		}

		private static JArray ListJson() => new JArray(Catalog().Select(v => new JObject { ["id"] = v.Id, ["description"] = v.Description, ["gender"] = v.Gender == "m" ? "male" : "female" }));
		private static string ListText() => string.Join("; ", Catalog().Select(v => v.Id + " (" + v.Short + ")"));

		private static JObject Set(Agent a, string voice)
		{
			var v = Find(voice) ?? throw new ArgumentException("set_voice: no voice '" + voice + "'. Voices: " + ListText());
			var rec = a.Record ?? throw new ArgumentException("set_voice: no character record for this agent");
			rec.Voice = v.Id;
			return new JObject { ["voice"] = v.Id, ["description"] = v.Description, ["note"] = "saved with your character; your chat lines are spoken in this voice from now on" };
		}

		/// <summary>The agent tool: no argument lists the voices (and shows the current one); an id sets it; an unknown id is refused with the list.</summary>
		public static object SetVoiceTool(Agent a, JObject j)
		{
			string id = j["voice"] == null || j["voice"].Type == JTokenType.Null ? null : (string)j["voice"];
			if (string.IsNullOrWhiteSpace(id))
			{
				var cur = Of(a);
				return new JObject { ["your_voice"] = cur.Id, ["chosen"] = !string.IsNullOrEmpty(a.Record?.Voice), ["voices"] = ListJson(), ["note"] = "call set_voice with one id to choose; the human hears your say lines in it" };
			}
			return Set(a, id);
		}

		/// <summary>POST /admin/set_voice {agent, voice}: the operator picks an agent's voice; with no voice it lists the catalog.</summary>
		public static object SetVoiceAdmin(JObject j)
		{
			string aid = (string)j["agent"];
			if (string.IsNullOrEmpty(aid)) return new JObject { ["voices"] = ListJson() };
			var a = AgentRegistry.ById(aid) ?? throw new ArgumentException("no agent '" + aid + "'");
			string v = j["voice"] == null ? null : (string)j["voice"];
			if (string.IsNullOrWhiteSpace(v)) return new JObject { ["agent"] = a.Id, ["voice"] = Of(a).Id, ["voices"] = ListJson() };
			var r = Set(a, v); r["agent"] = a.Id; return r;
		}

		// ---------------------------------------------------------------- the speech feed
		private const int Keep = 2000;
		private static readonly List<JObject> Lines = new();
		private static long _seq;
		private static readonly string Boot = Guid.NewGuid().ToString("N").Substring(0, 12);

		/// <summary>Main thread (the say tool): one line of an agent's speech joins the feed with its voice, the tick and the speaker's distance in tiles to the nearest human player (null when none is in the world).</summary>
		public static void Record(Agent a, string text)
		{
			double? dist = null;
			try
			{
				var pos = a.Position;
				if (pos.HasValue)
					foreach (var h in AgentWorldDriver.HumanSlots())
					{
						var p = Main.player[h.Slot]; if (p == null || !p.active) continue;
						double d = Microsoft.Xna.Framework.Vector2.Distance(pos.Value, p.Center) / 16.0;
						if (dist == null || d < dist) dist = d;
					}
			}
			catch (Exception) { dist = null; }
			var o = new JObject { ["agent"] = a.Id, ["name"] = a.Name, ["voice"] = Of(a).Id, ["text"] = text, ["tick"] = (long)Main.GameUpdateCount, ["distance_tiles"] = dist.HasValue ? new JValue(Math.Round(dist.Value, 1)) : JValue.CreateNull() };
			lock (Lines)
			{
				o["seq"] = ++_seq;
				Lines.Add(o);
				if (Lines.Count > Keep) Lines.RemoveRange(0, Lines.Count - Keep);
			}
		}

		/// <summary>GET /admin/speech?since=N: the lines after seq N, oldest first (at most <paramref name="limit"/>). "latest" is the newest seq; "boot" changes when the server restarted (seq starts again at 1).</summary>
		public static JObject Feed(long since, int limit)
		{
			limit = Math.Max(1, Math.Min(limit, 1000));
			lock (Lines)
			{
				var rows = Lines.Where(l => (long)l["seq"] > since).Take(limit).Select(l => new JObject(l)).ToList();
				var o = new JObject { ["boot"] = Boot, ["latest"] = _seq, ["lines"] = new JArray(rows) };
				return o;
			}
		}

		public static void Reset() { lock (Lines) { Lines.Clear(); _seq = 0; } }
	}
}
