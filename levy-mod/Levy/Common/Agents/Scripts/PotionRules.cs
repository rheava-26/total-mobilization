using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Link;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// The agent's standing POTION RULES (set_tactics "potions"). Each rule is what a player does with a hand on the potion hotkey, carried out between decisions through the body's own UseItem (the real item use:
	/// Potion Sickness included, a healing potion refused while it lasts, the buff put on the body through the real buff update). Forms (a string, or a JSON list of strings / objects):
	///   "healing below 40%"            drink the strongest healing potion carried when life is below 40%   (also "heal under 40", "life below 40%")
	///   "mana below 25%"               drink the best mana potion carried
	///   "keep ironskin up"             while in a fight, drink Ironskin whenever it is missing or has under 5 s left   (also "keep regeneration up during bosses", "keep swiftness up always")
	///   {"drink":"healing","below":40} {"keep":"ironskin","during":"fight|boss|always"}
	/// Rules are joined with ";" or "," in a string. A rule with nothing carried does nothing; nothing is decided for the agent.
	/// </summary>
	public static class PotionRules
	{
		public enum Kind { Heal, Mana, Keep }
		public sealed class Rule { public Kind K; public int Below; public string Key = ""; public string During = "fight"; public override string ToString() => K == Kind.Keep ? $"keep {Key} up ({During})" : $"{K} below {Below}%"; }

		private static readonly Regex Below = new(@"(?<what>heal(?:ing)?|life|hp|health|mana)\b.*?(?:below|under|<|at)\s*(?<n>\d{1,3})\s*%?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
		private static readonly Regex Keep = new(@"keep\s+(?<k>[a-z' ]+?)(?:\s+potion)?\s+(?:up|active|on|running)(?:\s+(?:in|during|for|while)?\s*(?<d>fights?|combat|bosse?s?|always|all the time))?\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

		public static string LastError;

		/// <summary>Parses the tactic value (text or JSON). Unknown parts are named in <see cref="LastError"/> and skipped.</summary>
		public static List<Rule> Parse(string raw)
		{
			var rules = new List<Rule>(); LastError = null; if (string.IsNullOrWhiteSpace(raw)) return rules;
			var parts = new List<object>();
			string t = raw.Trim();
			if (t.StartsWith("[") || t.StartsWith("{")) { try { var tok = JToken.Parse(t); if (tok is JArray ja) foreach (var x in ja) parts.Add(x); else parts.Add(tok); } catch (Exception) { LastError = "potions: not valid JSON"; } }
			else foreach (var s in t.Split(new[] { ';', ',', '\n' }, StringSplitOptions.RemoveEmptyEntries)) parts.Add(s.Trim());
			var bad = new List<string>();
			foreach (var p in parts)
			{
				Rule r = null;
				if (p is JObject o) r = FromObject(o); else r = FromText(p is JValue v ? (string)v : p.ToString());
				if (r != null) rules.Add(r); else bad.Add(p.ToString());
			}
			if (bad.Count > 0) LastError = "potions: could not read '" + string.Join("', '", bad) + "' (try \"healing below 40%\", \"mana below 25%\", \"keep ironskin up during fights\")";
			return rules;
		}

		private static string Norm(string d) { d = (d ?? "fight").ToLowerInvariant(); return d.StartsWith("boss") ? "boss" : d.StartsWith("always") || d.StartsWith("all") ? "always" : "fight"; }

		private static Rule FromText(string s)
		{
			s = (s ?? "").Trim(); if (s.Length == 0) return null;
			var m = Keep.Match(s);
			if (m.Success) return new Rule { K = Kind.Keep, Key = m.Groups["k"].Value.Trim().ToLowerInvariant(), During = m.Groups["d"].Success ? Norm(m.Groups["d"].Value) : "fight" };
			m = Below.Match(s);
			if (m.Success) { bool mana = m.Groups["what"].Value.StartsWith("mana", StringComparison.OrdinalIgnoreCase); return new Rule { K = mana ? Kind.Mana : Kind.Heal, Below = Math.Clamp(int.Parse(m.Groups["n"].Value), 1, 99) }; }
			return null;
		}

		private static Rule FromObject(JObject o)
		{
			if (o["keep"] != null) return new Rule { K = Kind.Keep, Key = ((string)o["keep"] ?? "").Trim().ToLowerInvariant(), During = Norm((string)o["during"]) };
			string d = ((string)o["drink"] ?? "").ToLowerInvariant();
			if (d.StartsWith("mana")) return new Rule { K = Kind.Mana, Below = Math.Clamp((int?)o["below"] ?? 25, 1, 99) };
			if (d.StartsWith("heal") || d.StartsWith("life")) return new Rule { K = Kind.Heal, Below = Math.Clamp((int?)o["below"] ?? 40, 1, 99) };
			return null;
		}

		// ---- parse cache: the string only changes when the agent sets tactics ----
		private static readonly Dictionary<string, (string raw, List<Rule> rules)> _cache = new();
		public static List<Rule> RulesOf(Agent a)
		{
			if (!a.Tactics.TryGetValue("potions", out var raw) || string.IsNullOrWhiteSpace(raw)) return null;
			if (_cache.TryGetValue(a.Id, out var c) && c.raw == raw) return c.rules;
			var r = Parse(raw); _cache[a.Id] = (raw, r); return r;
		}

		/// <summary>The bag slot of the strongest healing potion carried (a potion with healLife), or -1.</summary>
		public static int BestHeal(Item[] bag) { int best = -1, heal = 0; for (int i = 0; i < bag.Length; i++) if (!StatusBuilder.Empty(bag[i]) && bag[i].potion && bag[i].healLife > heal) { best = i; heal = bag[i].healLife; } return best; }
		/// <summary>The bag slot of the best mana potion carried, or -1.</summary>
		public static int BestMana(Item[] bag) { int best = -1, m = 0; for (int i = 0; i < bag.Length; i++) if (!StatusBuilder.Empty(bag[i]) && bag[i].healMana > m && bag[i].consumable && bag[i].healLife <= 0) { best = i; m = bag[i].healMana; } return best; }
		/// <summary>The bag slot of a buff potion or food whose item name or buff name contains the key, or -1.</summary>
		public static int FindBuff(Item[] bag, string key)
		{
			if (string.IsNullOrEmpty(key)) return -1;
			for (int i = 0; i < bag.Length; i++)
			{
				var it = bag[i];
				if (StatusBuilder.Empty(it) || it.buffType <= 0 || it.healLife > 0 || !it.consumable || it.shoot > ProjectileID.None || it.damage > 0) continue;
				if (it.Name.ToLowerInvariant().Contains(key) || Terraria.Lang.GetBuffName(it.buffType).ToLowerInvariant().Contains(key)) return i;
			}
			return -1;
		}
		/// <summary>Ticks left on a buff of the body, 0 when it is not active.</summary>
		public static int BuffLeft(NPC n, int type) { int left = 0; for (int i = 0; i < NPC.maxBuffs; i++) if (n.buffType[i] == type && n.buffTime[i] > left) left = n.buffTime[i]; return left; }

		/// <summary>Which rule fires now: the bag slot to drink and why, or (-1, null). Pure: the lab calls it on a real body's bag.</summary>
		public static (int slot, string why) Decide(List<Rule> rules, Item[] bag, int lifePct, int manaPct, bool sick, bool fight, bool boss, Func<int, int> buffLeft)
		{
			if (rules == null) return (-1, null);
			foreach (var r in rules)
			{
				if (r.K == Kind.Heal && lifePct < r.Below && !sick) { int s = BestHeal(bag); if (s >= 0) return (s, "heal"); }
				if (r.K == Kind.Mana && manaPct < r.Below) { int s = BestMana(bag); if (s >= 0) return (s, "mana"); }
			}
			foreach (var r in rules)
			{
				if (r.K != Kind.Keep) continue;
				bool on = r.During == "always" || (r.During == "boss" ? boss : fight || boss);
				if (!on) continue;
				int s = FindBuff(bag, r.Key); if (s < 0) continue;
				if (buffLeft(bag[s].buffType) < 300) return (s, "keep " + r.Key);
			}
			return (-1, null);
		}
	}
}
