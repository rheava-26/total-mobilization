using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.GameContent.UI;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The emote tool: the vanilla emote bubble (the one town NPCs and players use) over the agent's levy. The names come from the game's own EmoteID constants, read once;
	/// a few plain words (happy, sad, angry, surprised, "!", heart, skull...) point at the ones that fit them.
	/// </summary>
	public static class AgentEmote
	{
		private static Dictionary<string, int> _byName; private static Dictionary<int, string> _byId;
		private static readonly string[] Prefixes = { "emotion", "emote", "item", "town", "pet", "party", "weather", "boss" };
		/// <summary>Plain words and the game's names they stand for, in the order tried.</summary>
		private static readonly (string Word, string[] Names)[] Aliases =
		{
			("happy", new[] { "happiness", "happy", "laugh" }), ("laugh", new[] { "laugh" }), ("sad", new[] { "sadness", "sad", "cry" }), ("cry", new[] { "cry", "sadness" }),
			("angry", new[] { "anger", "angry" }), ("surprised", new[] { "surprise", "alert", "shock" }), ("!", new[] { "alert" }), ("?", new[] { "confused", "question" }),
			("heart", new[] { "love", "heart" }), ("love", new[] { "love" }), ("skull", new[] { "skull", "death", "fear" }), ("sleep", new[] { "sleep" }), ("kiss", new[] { "kiss" }),
			("wink", new[] { "wink" }), ("fear", new[] { "fear" }), ("scared", new[] { "fear" }), ("confused", new[] { "confused" }), ("fight", new[] { "fight" }), ("silly", new[] { "silly" }),
		};

		private static void Build()
		{
			if (_byName != null) return;
			var byName = new Dictionary<string, int>(); var byId = new Dictionary<int, string>();
			foreach (var f in typeof(EmoteID).GetFields(BindingFlags.Public | BindingFlags.Static))
			{
				if (f.FieldType != typeof(int) || f.Name == "Count" || f.Name == "Count_") continue;
				int v; try { v = (int)f.GetRawConstantValue(); } catch (Exception) { try { v = (int)f.GetValue(null); } catch (Exception) { continue; } }
				string n = Norm(f.Name);
				if (!byName.ContainsKey(n)) byName[n] = v;
				if (!byId.ContainsKey(v)) byId[v] = n;
			}
			_byId = byId; _byName = byName;
		}

		/// <summary>The game's name for an emote, lower case, without the Emote / Emotion / Item prefix ("laugh", "love", "alert").</summary>
		public static string Norm(string fieldName)
		{
			string s = fieldName.ToLowerInvariant();
			foreach (var p in Prefixes) if (s.StartsWith(p) && s.Length > p.Length) { s = s.Substring(p.Length); break; }
			return s.Trim('_');
		}

		public static string NameOf(int id) { Build(); return _byId.TryGetValue(id, out var n) ? n : "emote " + id; }

		/// <summary>Every name an agent can use: the game's own plus the plain words that resolve to one.</summary>
		public static List<string> Names()
		{
			Build();
			var l = new List<string>();
			foreach (var a in Aliases) if (a.Names.Any(n => Resolve(n, false) >= 0) && !l.Contains(a.Word)) l.Add(a.Word);
			foreach (var n in _byName.Keys.OrderBy(x => x)) if (!l.Contains(n)) l.Add(n);
			return l;
		}

		/// <summary>The id an emote name stands for, or -1.</summary>
		public static int IdOf(string name) => Resolve(name);

		private static int Resolve(string name, bool tryAlias = true)
		{
			Build(); string n = (name ?? "").Trim().ToLowerInvariant();
			if (n.Length == 0) return -1;
			if (_byName.TryGetValue(n, out int id)) return id;
			string stripped = Norm(n); if (_byName.TryGetValue(stripped, out id)) return id;
			if (tryAlias) foreach (var a in Aliases) if (a.Word == n) foreach (var g in a.Names) { if (_byName.TryGetValue(g, out id)) return id; var m = _byName.Keys.FirstOrDefault(k => k.Contains(g)); if (m != null) return _byName[m]; }
			if (int.TryParse(n, out int num) && _byId.ContainsKey(num)) return num;
			var part = _byName.Keys.Where(k => k.Contains(n)).ToList(); if (part.Count == 1) return _byName[part[0]];
			return -1;
		}

		/// <summary>Shows the bubble over the agent's levy (synced to clients by the game) and says which one.</summary>
		public static JObject Show(Agent a, string name)
		{
			if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("emote: give a name; the list: " + string.Join(", ", Names().Take(40)));
			int id = Resolve(name);
			if (id < 0) throw new ArgumentException($"emote: no emote called '{name}'. Names: " + string.Join(", ", Names()));
			var n = a.Npc; var rec = a.Record;
			if (n == null || rec == null || rec.Dead) throw new ArgumentException("emote: you have no body to show it over right now (dead agents can still say)");
			if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient) throw new ArgumentException("emote: only the server shows bubbles");
			int bubble = EmoteBubble.NewBubble(id, new WorldUIAnchor(n), 360);
			return new JObject { ["emote"] = NameOf(id), ["shown"] = bubble >= 0, ["bubble"] = bubble };
		}

		/// <summary>Lab: emote bubbles now active, as {id, emote id, anchor kind} (the lab checks one is anchored to a levy or a player).</summary>
		public static JArray ActiveBubbles()
		{
			var arr = new JArray();
			var f = typeof(EmoteBubble).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).FirstOrDefault(x => x.FieldType == typeof(Dictionary<int, EmoteBubble>));
			if (f?.GetValue(null) is not Dictionary<int, EmoteBubble> all) return arr;
			foreach (var kv in all.ToList())
			{
				var b = kv.Value; if (b == null) continue;
				var anchor = b.anchor; string at = "none";
				if (anchor != null) at = anchor.type == WorldUIAnchor.AnchorType.Entity ? (anchor.entity is NPC nn ? "npc " + nn.whoAmI : anchor.entity is Player pp ? "player " + pp.whoAmI : "entity") : "pos";
				arr.Add(new JObject { ["id"] = kv.Key, ["emote"] = b.emote, ["name"] = NameOf(b.emote), ["anchor"] = at });
			}
			return arr;
		}
	}
}
