using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// The small condition vocabulary of queue steps ("until" and "if") and nothing more: comparisons over what a player knows, joined by and / or. No parentheses, no variables.
	///   hp, hp_pct, mana, mana_pct   your life and mana (a % after the number reads the percent: hp &lt; 40%)
	///   x, y                         your feet tile
	///   bag:&lt;item&gt;                  how many of an item you carry (a name or a unique part of one)
	///   enemies, enemy_dist, enemy_hp  hostiles within 30 tiles that you see, the distance in tiles of the nearest (999 when none), its life
	///   time                         day or night (bare words day and night work too)
	///   tile(x,y)                    the name of the tile at x,y (air when empty); only tiles on your screen
	/// Operators: == != &lt; &lt;= &gt; &gt;= (and the words below, above, is). An unknown term says what the terms are.
	/// </summary>
	public sealed class Cond
	{
		public const string Vocabulary = "terms: hp, hp_pct, mana, mana_pct, x, y (your feet tile), bag:<item name> (how many you carry), enemies (hostiles you see within 30 tiles), enemy_dist (tiles to the nearest, 999 when none), enemy_hp, time (day|night), biome (== jungle, forest, caves...), dist:<person> (tiles to a named person, 999 when absent), enemy:<type> (how many of that enemy type you see), tile(x,y) (that tile's name, air when empty; on your screen only). Compare with == != < <= > >= (or below, above, is); a % after a number reads hp and mana as percent; join with and / or, for example 'hp < 40%' or 'x == 3150 or enemy_dist < 6'.";
		private sealed class Cmp { public string Term, Op, Raw; public string Str; public double Num; public bool IsNum; public int TileX, TileY; public List<int> Items; public bool Pct; public string Name; }
		private readonly List<List<Cmp>> _or = new();
		public string Text { get; private set; }

		public static Cond Parse(string s, string where = "condition")
		{
			if (string.IsNullOrWhiteSpace(s)) throw new ArgumentException($"{where}: empty condition. {Vocabulary}");
			var c = new Cond { Text = s.Trim() };
			foreach (var orPart in Regex.Split(c.Text, @"\s+or\s+", RegexOptions.IgnoreCase))
			{
				var all = new List<Cmp>();
				foreach (var andPart in Regex.Split(orPart, @"\s+and\s+", RegexOptions.IgnoreCase)) all.Add(ParseCmp(andPart.Trim(), where));
				c._or.Add(all);
			}
			return c;
		}

		private static Cmp ParseCmp(string s, string where)
		{
			string t = s;
			t = Regex.Replace(t, @"\s+(below|under|less than)\s+", " < ", RegexOptions.IgnoreCase);
			t = Regex.Replace(t, @"\s+(above|over|more than)\s+", " > ", RegexOptions.IgnoreCase);
			t = Regex.Replace(t, @"\s+at least\s+", " >= ", RegexOptions.IgnoreCase);
			t = Regex.Replace(t, @"\s+at most\s+", " <= ", RegexOptions.IgnoreCase);
			t = Regex.Replace(t, @"\s+is not\s+", " != ", RegexOptions.IgnoreCase);
			t = Regex.Replace(t, @"\s+(is|equals)\s+", " == ", RegexOptions.IgnoreCase);
			var m = Regex.Match(t, @"^(.+?)\s*(<=|>=|==|!=|=|<|>)\s*(.+)$");
			var c = new Cmp { Raw = s };
			string term, val;
			if (m.Success) { term = m.Groups[1].Value.Trim(); c.Op = m.Groups[2].Value == "=" ? "==" : m.Groups[2].Value; val = m.Groups[3].Value.Trim(); }
			else
			{
				string w = t.Trim().ToLowerInvariant();
				if (w == "day" || w == "night") { term = "time"; c.Op = "=="; val = w; }
				else if (w == "enemies" || w == "enemy") { term = "enemies"; c.Op = ">"; val = "0"; }
				else throw new ArgumentException($"{where}: can't read '{s}'. {Vocabulary}");
			}
			term = term.ToLowerInvariant();
			c.Pct = val.EndsWith("%"); if (c.Pct) val = val.Substring(0, val.Length - 1).Trim();
			var tm = Regex.Match(term, @"^tile\s*\(\s*(-?\d+)\s*,\s*(-?\d+)\s*\)$");
			if (tm.Success) { c.Term = "tile"; c.TileX = int.Parse(tm.Groups[1].Value); c.TileY = int.Parse(tm.Groups[2].Value); }
			else if (term.StartsWith("dist:") || term.StartsWith("distance:")) { c.Term = "dist"; c.Name = term.Substring(term.IndexOf(':') + 1).Trim(); if (c.Name.Length == 0) throw new ArgumentException($"{where}: dist:<name> needs a person's name"); }
			else if (term.StartsWith("enemy:")) { c.Term = "enemy_type"; c.Name = term.Substring(6).Trim(); if (c.Name.Length == 0) throw new ArgumentException($"{where}: enemy:<type> needs an enemy name (a part of it is enough)"); }
			else if (term.StartsWith("bag:") || term.StartsWith("bag "))
			{
				var items = RecipeBook.Resolve(term.Substring(4).Trim(), out string why);
				if (items == null || items.Count == 0) throw new ArgumentException($"{where}: {why}");
				c.Term = "bag"; c.Items = items;
			}
			else
			{
				switch (term)
				{
					case "hp": case "life": c.Term = c.Pct ? "hp_pct" : "hp"; break;
					case "mana": c.Term = c.Pct ? "mana_pct" : "mana"; break;
					case "hp_pct": case "mana_pct": case "x": case "y": case "enemies": case "enemy_dist": case "enemy_hp": case "time": case "biome": c.Term = term; break;
					default: throw new ArgumentException($"{where}: '{term}' is not something to compare. {Vocabulary}");
				}
			}
			bool textTerm = c.Term == "time" || c.Term == "tile" || c.Term == "biome";
			if (double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double num) && !textTerm) { c.IsNum = true; c.Num = num; }
			else
			{
				if (!textTerm) throw new ArgumentException($"{where}: '{term}' is compared with a number, got '{val}'. {Vocabulary}");
				c.Str = val.Trim().Trim('\'', '"');
				if (c.Term == "time" && c.Str.ToLowerInvariant() != "day" && c.Str.ToLowerInvariant() != "night") throw new ArgumentException($"{where}: time is day or night, got '{c.Str}'");
				if (c.Op != "==" && c.Op != "!=") throw new ArgumentException($"{where}: {c.Term} compares with == or !=");
			}
			return c;
		}

		/// <summary>The current value of one comparison's term: a number, or text for time and tile. Throws an ArgumentException when the agent cannot know it (a tile off its screen).</summary>
		private static object ValueOf(Agent a, Cmp c)
		{
			var npc = a.Npc;
			switch (c.Term)
			{
				case "hp": return npc == null ? 0.0 : npc.life;
				case "hp_pct": return npc == null || npc.lifeMax <= 0 ? 0.0 : npc.life * 100.0 / npc.lifeMax;
				case "mana": return a.Record == null ? 0.0 : a.Record.Mana;
				case "mana_pct": return a.Record == null || a.Record.MaxMana <= 0 ? 0.0 : a.Record.Mana * 100.0 / a.Record.MaxMana;
				case "x": return a.Body == null ? 0.0 : a.Body.FeetTile.X;
				case "y": return a.Body == null ? 0.0 : a.Body.FeetTile.Y;
				case "time": return Main.dayTime ? "day" : "night";
				case "biome": { var f = a.Body?.FeetTile; return f == null ? "unknown" : string.Join(", ", Bounds.BiomesAt(f.Value.X, f.Value.Y)); }
				case "dist":
				{
					var pos = a.Position; if (pos == null) return 999.0;
					var pp = AgentPeople.Find(c.Name); Vector2? at = pp?.Pos;
					if (at == null) { var ag = AgentRegistry.ById(c.Name) ?? AgentRegistry.Snapshot().FirstOrDefault(x => x != a && x.Name != null && x.Name.IndexOf(c.Name, StringComparison.OrdinalIgnoreCase) >= 0); at = ag?.Position; }
					return at == null ? 999.0 : (double)(Vector2.Distance(pos.Value, at.Value) / 16f);
				}
				case "enemy_type":
				{
					int count = 0;
					if (a.View != null) foreach (var b in a.View.Beings) if ((b.Kind == "enemy" || b.Kind == "boss") && b.Visible && b.Name != null && b.Name.IndexOf(c.Name, StringComparison.OrdinalIgnoreCase) >= 0) count++;
					return (double)count;
				}
				case "bag":
				{
					long n = 0; var bag = a.Body?.Bag; if (bag == null) return 0.0;
					for (int i = 0; i < 50 && i < bag.Length; i++) { var it = bag[i]; if (it != null && !it.IsAir && c.Items.Contains(it.type)) n += it.stack; }
					return (double)n;
				}
				case "enemies": case "enemy_dist": case "enemy_hp":
				{
					int count = 0; float best = 999f; int hp = 0;
					if (a.View != null)
						foreach (var b in a.View.Beings)
							if ((b.Kind == "enemy" || b.Kind == "boss") && b.Visible && b.Dist <= 30f) { count++; if (b.Dist < best) { best = b.Dist; hp = b.Life; } }
					return c.Term == "enemies" ? (double)count : c.Term == "enemy_dist" ? (double)best : (double)hp;
				}
				case "tile":
				{
					int x = c.TileX, y = c.TileY;
					if (!Terraria.WorldGen.InWorld(x, y, 1)) throw new ArgumentException($"tile({x},{y}) is outside the world");
					if (a.View == null || !(a.View.Rect.Contains(x, y) || MapShare.Seen(a, x, y))) throw new ArgumentException($"tile({x},{y}) is not on your screen and you have not seen it, so you can't test it");
					var t = Main.tile[x, y];
					return t.HasTile ? (MapRender.MapName(t.TileType) ?? WorldScan.TileName(t.TileType)) : "air";
				}
			}
			throw new ArgumentException("unknown term " + c.Term);
		}

		private static bool Test(Agent a, Cmp c, out string now)
		{
			object v = ValueOf(a, c);
			if (v is string sv)
			{
				now = $"{c.Term}{(c.Term == "tile" ? $"({c.TileX},{c.TileY})" : "")} is {sv}";
				bool eq = string.Equals(sv, c.Str, StringComparison.OrdinalIgnoreCase) || (c.Term == "biome" && sv.IndexOf(c.Str, StringComparison.OrdinalIgnoreCase) >= 0) || (c.Term == "tile" && sv.IndexOf(c.Str, StringComparison.OrdinalIgnoreCase) >= 0 && c.Str.Length >= 3);
				return c.Op == "==" ? eq : !eq;
			}
			double d = (double)v;
			now = c.Term == "dist" ? $"{c.Name} is {d:0} tiles away" : c.Term == "enemy_type" ? $"{d:0} {c.Name} in view" : c.Term == "bag" ? $"you carry {d:0} of {(c.Items.Count > 0 ? Lang.GetItemNameValue(c.Items[0]) : "it")}" : $"{c.Term} is {(d == Math.Floor(d) ? d.ToString("0") : d.ToString("0.#"))}";
			switch (c.Op)
			{
				case "==": return Math.Abs(d - c.Num) < 0.5;
				case "!=": return !(Math.Abs(d - c.Num) < 0.5);
				case "<": return d < c.Num;
				case "<=": return d <= c.Num + 1e-9;
				case ">": return d > c.Num;
				case ">=": return d >= c.Num - 1e-9;
			}
			return false;
		}

		/// <summary>Whether the condition holds now; <paramref name="now"/> lists the values it looked at (for a refusal that says why).</summary>
		public bool Eval(Agent a, out string now)
		{
			var seen = new List<string>(); bool any = false;
			foreach (var and in _or)
			{
				bool all = true;
				foreach (var c in and) { bool r = Test(a, c, out string n); if (!seen.Contains(n)) seen.Add(n); if (!r) { all = false; break; } }
				if (all) any = true;
				if (any) break;
			}
			now = string.Join(", ", seen);
			return any;
		}

		public override string ToString() => Text;
	}
}
