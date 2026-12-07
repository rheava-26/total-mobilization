using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// The recipe browser: what a player sees in the crafting menu (the recipes the bag and the stations in reach allow right now) and in the Guide's recipe help (every recipe that makes an item, every recipe that uses it).
	/// One source for the <c>recipes</c> tool, the Guide lookup and <c>body_craft</c> by item name. "Craftable" is vanilla's own answer (<see cref="Recipe.FindRecipes"/> run for the body's dummy under its owner frame:
	/// its stations through <see cref="Player.AdjTiles"/>, its bag and open chest as the materials); the have/need counts and the stations in reach are shown beside it. Recipe groups ("Any Wood") show under their group name and count every member.
	/// </summary>
	internal static class RecipeBook
	{
		public sealed class Ing { public string Name; public int Need, Have; public bool Group; }
		public sealed class Entry
		{
			public int Index, ResultType, Stack; public string Result;
			public List<Ing> Ingredients = new();
			public List<(string Name, bool InReach)> Stations = new(); public List<int> StationTypes = new();
			public List<(string Text, bool Met)> Conditions = new();
			public bool Craftable; public int MaxTimes;
			public override string ToString()
			{
				var sb = new StringBuilder();
				sb.Append('#').Append(Index).Append(' ').Append(Result); if (Stack > 1) sb.Append(" x").Append(Stack); sb.Append(": ");
				sb.Append(string.Join(", ", Ingredients.Select(i => $"{i.Need} {i.Name} (have {i.Have})")));
				sb.Append(" | at ").Append(Stations.Count == 0 ? "no station (by hand)" : string.Join(" + ", Stations.Select(s => s.Name + (s.InReach ? " (in reach)" : " (NOT in reach)"))));
				if (Conditions.Count > 0) sb.Append(" | ").Append(string.Join("; ", Conditions.Select(c => c.Text + (c.Met ? " (met)" : " (NOT met)"))));
				sb.Append(Craftable ? $" | craftable now (up to {MaxTimes})" : " | not craftable yet");
				return sb.ToString();
			}
		}

		// ------------------------------------------------------------------------------------------------ item names
		private static Dictionary<string, List<int>> _byName; private static List<string> _names;
		private static void Index()
		{
			if (_byName != null) return;
			var d = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
			for (int i = 1; i < ItemLoader.ItemCount; i++)
			{
				if (!ContentSamples.ItemsByType.TryGetValue(i, out Item s) || s == null || string.IsNullOrWhiteSpace(s.Name)) continue;
				if (!d.TryGetValue(s.Name, out var l)) d[s.Name] = l = new List<int>();
				l.Add(i);
			}
			_names = d.Keys.ToList(); _byName = d;
		}

		/// <summary>An item by id ("2338"), exact name ("Wood Wall", any case) or a part of a name that fits one item only. Null with the reason when none or several fit.</summary>
		public static List<int> Resolve(string q, out string why)
		{
			why = null; Index();
			q = (q ?? "").Trim();
			if (q.Length == 0) { why = "name an item"; return null; }
			if (int.TryParse(q, out int id)) { if (id > 0 && id < ItemLoader.ItemCount) return new List<int> { id }; why = "no item with id " + id; return null; }
			if (_byName.TryGetValue(q, out var exact)) return exact;
			var part = _names.Where(n => n.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(n => n.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(n => n.Length).ToList();
			if (part.Count == 1) return _byName[part[0]];
			if (part.Count == 0) { why = $"no item named '{q}'"; return null; }
			why = $"'{q}' fits {part.Count} items: {string.Join(", ", part.Take(12))}{(part.Count > 12 ? ", ..." : "")}; give the full name";
			return null;
		}

		// ------------------------------------------------------------------------------------------------ evaluation
		private static int CountIn(Item[] arr, int cap, Recipe rec, Item need)
		{
			int have = 0; if (arr == null) return 0;
			for (int i = 0; i < cap && i < arr.Length; i++) { Item x = arr[i]; if (x == null || x.IsAir) continue; if (x.type == need.type || rec.AcceptedByItemGroups(x.type, need.type)) have += x.stack; }
			return have;
		}

		private static string GroupName(Recipe rec, Item need)
		{
			foreach (int g in rec.acceptedGroups)
				if (RecipeGroup.recipeGroups.TryGetValue(g, out var grp) && grp.ContainsItem(need.type)) { try { return grp.GetText(); } catch (Exception) { return "Any " + need.Name; } }
			return null;
		}

		/// <summary>Builds the entries for the given recipe indices as the body's crafting menu sees them. Needs a living body.</summary>
		public static List<Entry> Evaluate(AgentBody b, IEnumerable<int> indices, out List<int> menu)
		{
			var res = new List<Entry>(); var avail = new List<int>(); var want = indices?.ToList();
			var o = AgentFrame.Run(b, null, null, 0, d =>
			{
				Item guide = Main.guideItem; Main.guideItem = new Item();
				try
				{
					var set = new HashSet<int>(); bool vanilla = true;
					try
					{
						if (ForceFallback) throw new NullReferenceException("lab: a recipe hook that throws");
						d.AdjTiles(); Recipe.FindRecipes();
						for (int i = 0; i < Main.numAvailableRecipes; i++) { set.Add(Main.availableRecipe[i]); avail.Add(Main.availableRecipe[i]); }
					}
					catch (Exception ex)
					{
						// something under the crafting menu's own pass threw for this body (a mod's recipe hook or tile adjacency): the menu is worked out here from the same facts (bag, stations in reach, conditions)
						vanilla = false; set.Clear(); avail.Clear(); Fallbacks++;
						global::Levy.Common.Agents.Link.AgentFault.Log("the crafting menu (tile adjacency / Recipe.FindRecipes)", ex);
						ManualAdj(b, d);
						for (int ri = 0; ri < Recipe.numRecipes; ri++) if (ManualCraftable(b, d, Main.recipe[ri])) { set.Add(ri); avail.Add(ri); }
					}
					foreach (int ri in want ?? avail)
					{
						if (ri < 0 || ri >= Recipe.numRecipes) continue;
						Recipe rec = Main.recipe[ri]; if (rec == null || rec.createItem == null || rec.createItem.IsAir || rec.Disabled) continue;
						var e = new Entry { Index = ri, ResultType = rec.createItem.type, Result = rec.createItem.Name, Stack = rec.createItem.stack, Craftable = set.Contains(ri) };
						int max = int.MaxValue;
						foreach (Item need in rec.requiredItem)
						{
							if (need == null || need.IsAir) continue;
							int have = CountIn(b.Bag, AgentInventory.CursorSlot, rec, need);
							if (b.OpenChestIndex != -1) have += CountIn(b.ChestItems(b.OpenChestIndex), 40, rec, need);
							string g = GroupName(rec, need);
							e.Ingredients.Add(new Ing { Name = g ?? need.Name, Need = need.stack, Have = have, Group = g != null });
							max = Math.Min(max, have / Math.Max(1, need.stack));
						}
						e.MaxTimes = e.Craftable ? (max == int.MaxValue ? 1 : Math.Max(1, max)) : 0;
						foreach (int t in rec.requiredTile) if (t >= 0) { e.Stations.Add((AgentWorld.TileName(t), t < d.adjTile.Length && d.adjTile[t])); e.StationTypes.Add(t); }
						foreach (var c in rec.Conditions) { bool met = false; string txt = "needs a condition"; try { met = c.IsMet(); txt = "needs " + c.Description.Value; } catch (Exception) { } e.Conditions.Add((txt, met)); }
						res.Add(e);
					}
				}
				finally { Main.guideItem = guide; }
			});
			if (!Main.dedServ) { try { Recipe.FindRecipes(); } catch (Exception) { } } // the real player's crafting list, as it was
			menu = avail;
			return o.Ok ? res : null;
		}

		/// <summary>Times the crafting menu had to be worked out by hand because the game's own pass threw for the body (lab counter; the first of each kind is in server.log).</summary>
		public static long Fallbacks;
		/// <summary>Lab: forces the by-hand path (a stand-in for a mod's recipe hook that throws).</summary>
		public static bool ForceFallback;

		/// <summary>The stations in reach of the body, as vanilla's adjacency pass sets them (4 tiles across, 3 up or down of the body's centre; a table counts as Tables; a modded tile's own extra stations).</summary>
		internal static void ManualAdj(AgentBody b, Player d)
		{
			Array.Clear(d.adjTile, 0, d.adjTile.Length);
			Point f = b.FeetTile; int cx = (int)(d.Center.X / 16f), cy = (int)(d.Center.Y / 16f); if (f.X < 0) { cx = f.X; cy = f.Y; }
			for (int x = cx - 4; x <= cx + 4; x++)
				for (int y = cy - 3; y <= cy + 3; y++)
				{
					if (!WorldGen.InWorld(x, y, 2)) continue;
					Tile t = Main.tile[x, y]; if (!t.HasTile) continue;
					int ty = t.TileType; if (ty < d.adjTile.Length) d.adjTile[ty] = true;
					if (Main.tileTable[ty] && TileID.Tables < d.adjTile.Length) d.adjTile[TileID.Tables] = true;
					try { var mt = TileLoader.GetTile(ty); if (mt?.AdjTiles != null) foreach (int a in mt.AdjTiles) if (a >= 0 && a < d.adjTile.Length) d.adjTile[a] = true; } catch (Exception) { }
				}
		}

		/// <summary>The crafting menu's answer for one recipe, worked out by hand: every ingredient in the bag (and the open chest), every station in reach, every condition met.</summary>
		internal static bool ManualCraftable(AgentBody b, Player d, Recipe rec)
		{
			if (rec == null || rec.createItem == null || rec.createItem.IsAir || rec.Disabled) return false;
			foreach (Item need in rec.requiredItem)
			{
				if (need == null || need.IsAir) continue;
				int have = CountIn(b.Bag, AgentInventory.CursorSlot, rec, need);
				if (b.OpenChestIndex != -1) have += CountIn(b.ChestItems(b.OpenChestIndex), 40, rec, need);
				if (have < need.stack) return false;
			}
			foreach (int t in rec.requiredTile) if (t >= 0 && (t >= d.adjTile.Length || !d.adjTile[t])) return false;
			foreach (var c in rec.Conditions) { bool met = false; try { met = c.IsMet(); } catch (Exception) { } if (!met) return false; }
			try { if (!RecipeLoader.RecipeAvailable(rec)) return false; } catch (Exception) { }
			return true;
		}

		/// <summary>Takes a recipe's ingredients out of the bag (then the open chest), groups counted; the by-hand counterpart of Recipe.Create.</summary>
		internal static void ManualConsume(AgentBody b, Recipe rec)
		{
			foreach (Item need in rec.requiredItem)
			{
				if (need == null || need.IsAir) continue;
				int left = need.stack;
				void Take(Item[] arr, int cap) { if (arr == null) return; for (int i = 0; i < cap && i < arr.Length && left > 0; i++) { Item x = arr[i]; if (x == null || x.IsAir) continue; if (x.type != need.type && !rec.AcceptedByItemGroups(x.type, need.type)) continue; int n = Math.Min(left, x.stack); x.stack -= n; left -= n; if (x.stack <= 0) x.TurnToAir(); } }
				Take(b.Bag, AgentInventory.CursorSlot);
				if (left > 0 && b.OpenChestIndex != -1) Take(b.ChestItems(b.OpenChestIndex), 40);
			}
		}

		/// <summary>Recipe indices whose result is one of the types (makes) or that take the item or a group holding it (uses).</summary>
		public static List<int> Find(IEnumerable<int> types, bool uses)
		{
			var t = new HashSet<int>(types); var r = new List<int>();
			for (int i = 0; i < Recipe.numRecipes; i++)
			{
				Recipe rec = Main.recipe[i]; if (rec == null || rec.createItem == null || rec.createItem.IsAir || rec.Disabled) continue;
				if (!uses) { if (t.Contains(rec.createItem.type)) r.Add(i); }
				else foreach (Item need in rec.requiredItem) { if (need == null || need.IsAir) continue; bool hit = false; foreach (int ty in t) if (need.type == ty || rec.AcceptedByItemGroups(ty, need.type)) { hit = true; break; } if (hit) { r.Add(i); break; } }
			}
			return r;
		}

		// ------------------------------------------------------------------------------------------------ the tool
		/// <summary>The <c>recipes</c> tool. mode: craftable (the crafting menu now) | makes (every recipe that makes the item) | uses (every recipe that takes the item). item: name or id; search: part of a result's name.</summary>
		public static string Query(AgentBody b, string mode, string item, string search, int limit)
		{
			if (b == null || b.Npc == null) throw new ArgumentException("the body is not in the world (dead or in reserve): the crafting menu needs a living body");
			limit = Math.Clamp(limit <= 0 ? 25 : limit, 1, 100);
			mode = (mode ?? "").Trim().ToLowerInvariant();
			if (mode == "") mode = string.IsNullOrWhiteSpace(item) ? "craftable" : "makes";
			if (mode != "craftable" && mode != "makes" && mode != "uses") throw new ArgumentException("recipes: mode is craftable, makes or uses");
			List<Entry> all; string head; List<int> menu;
			if (mode == "craftable")
			{
				all = Evaluate(b, null, out menu); if (all == null) throw new ArgumentException("the body's hands are busy; try again");
				if (!string.IsNullOrWhiteSpace(search)) all = all.Where(e => e.Result.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).ToList();
				head = $"The crafting menu now (bag and stations in reach): {all.Count} recipe(s)" + (string.IsNullOrWhiteSpace(search) ? "" : $" with '{search.Trim()}' in the name");
			}
			else
			{
				if (string.IsNullOrWhiteSpace(item)) throw new ArgumentException($"recipes: mode {mode} needs an item (name or id)");
				var types = Resolve(item, out string why); if (types == null) throw new ArgumentException(why);
				string nm = ContentSamples.ItemsByType[types[0]].Name;
				var idx = Find(types, mode == "uses");
				if (!string.IsNullOrWhiteSpace(search)) idx = idx.Where(i => Main.recipe[i].createItem.Name.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).ToList();
				all = Evaluate(b, idx, out menu); if (all == null) throw new ArgumentException("the body's hands are busy; try again");
				head = mode == "makes" ? $"{all.Count} recipe(s) that make {nm}" : $"{all.Count} recipe(s) that use {nm}";
				if (all.Count == 0) head += mode == "makes" ? " (it is found, dropped, bought or fished, not crafted)" : " (it is an ingredient of nothing)";
				// craftable ones first
				all = all.OrderByDescending(e => e.Craftable).ThenBy(e => e.Index).ToList();
			}
			var sb = new StringBuilder(head).Append(". Craft one with body_craft (item name or recipe_index).");
			foreach (var e in all.Take(limit)) sb.Append('\n').Append(e);
			if (all.Count > limit) sb.Append($"\n... and {all.Count - limit} more; narrow with search or item, or raise limit (max 100).");
			return sb.ToString();
		}

		/// <summary>The Guide's help in one line: the recipes that make the item and what it goes into.</summary>
		public static string Guide(AgentBody b, string item)
		{
			var types = Resolve(item, out string why); if (types == null) throw new ArgumentException(why);
			string nm = ContentSamples.ItemsByType[types[0]].Name;
			var makes = Find(types, false); var uses = Find(types, true);
			var mk = Evaluate(b, makes.Take(6), out _) ?? new List<Entry>();
			string s1 = makes.Count == 0 ? $"{nm} has no recipe (it is found, dropped, bought or fished)" : $"{nm} is made: " + string.Join(" | ", mk.Select(e => e.ToString())) + (makes.Count > 6 ? $" | and {makes.Count - 6} more" : "");
			var useNames = uses.Select(i => Main.recipe[i].createItem.Name).Distinct().ToList();
			string s2 = useNames.Count == 0 ? "it is an ingredient of nothing" : $"it goes into {useNames.Count} recipe result(s): " + string.Join(", ", useNames.Take(12)) + (useNames.Count > 12 ? ", ..." : "");
			return s1 + "; " + s2 + ". The recipes tool lists them with have/need counts.";
		}

		// ------------------------------------------------------------------------------------------------ the station out of reach
		/// <summary>How far from the body (tiles across, and up or down) a placed station is looked for: the agent's base.</summary>
		public const int StationSearchX = 60, StationSearchY = 30;

		/// <summary>The nearest placed tile that counts as a station (the tile itself, or any table for a Tables station), within the search box; null when none.</summary>
		internal static Point? NearestStation(AgentBody b, int tileType)
		{
			Point f = b.FeetTile; Point? best = null; int bd = int.MaxValue;
			for (int x = Math.Max(2, f.X - StationSearchX); x <= Math.Min(Main.maxTilesX - 3, f.X + StationSearchX); x++)
				for (int y = Math.Max(2, f.Y - StationSearchY); y <= Math.Min(Main.maxTilesY - 3, f.Y + StationSearchY); y++)
				{
					Tile t = Main.tile[x, y]; if (!t.HasTile) continue;
					bool hit = t.TileType == tileType || (tileType == TileID.Tables && Main.tileTable[t.TileType]);
					if (!hit) continue;
					int d = Math.Abs(x - f.X) + Math.Abs(y - f.Y); if (d < bd) { bd = d; best = new Point(x, y); }
				}
			return best;
		}

		/// <summary>The crafts that fail only because a station is out of reach: walk to the nearest placed one and craft there, or say which station to place from the bag. Null when the failure is something else (materials, a condition).</summary>
		private static AgentActionResult WalkToStation(AgentBody b, List<Entry> es, string nm, int times)
		{
			// a recipe whose materials and conditions are in hand, and only a station is out of reach
			var cand = es.Where(e => e.Ingredients.All(i => i.Have >= i.Need) && e.Conditions.All(c => c.Met) && e.StationTypes.Count > 0 && e.Stations.Any(s => !s.InReach)).ToList();
			if (cand.Count == 0) return null;
			string lastWhy = null;
			foreach (var e in cand)
			{
				var missing = new List<(string Name, int Type)>();
				for (int i = 0; i < e.StationTypes.Count; i++) if (!e.Stations[i].InReach) missing.Add((e.Stations[i].Name, e.StationTypes[i]));
				var found = new List<(string Name, Point At)>(); string none = null;
				foreach (var m in missing)
				{
					var at = NearestStation(b, m.Type);
					if (at == null)
					{
						bool carried = false; if (b.Bag != null) for (int k = 0; k < AgentInventory.CursorSlot && k < b.Bag.Length; k++) { var it = b.Bag[k]; if (it != null && !it.IsAir && it.createTile == m.Type) carried = true; }
						Point f = b.FeetTile;
						none = carried ? $"no {m.Name} is placed within {StationSearchX} tiles of you; you carry one: place it from your bag first, e.g. body_place item='{m.Name}' tile=[{f.X + 2},{f.Y}], then craft {nm} again"
							: $"no {m.Name} is placed within {StationSearchX} tiles of you and none is in the bag: craft or place one first (recipes item='{m.Name}'), then craft {nm} again";
						break;
					}
					found.Add((m.Name, at.Value));
				}
				if (none != null) { lastWhy = none; continue; }
				var first = found[0]; Point st = first.At;
				int dist = (int)Vector2.Distance(b.Position / 16f, st.ToVector2());
				var r = b.BeginWork(new SeqAction("craft", new GoToAction(st, 2), new CraftAction(e.Index, times)));
				if (!r.Ok) return AgentActionResult.Fail($"{nm} needs the {first.Name} at {P(st)}, {dist} tiles away: could not start walking there: {r.Reason}");
				return AgentActionResult.Success($"walking to the {first.Name} at {P(st)} ({dist} tiles away), then crafting {times} x {nm}; the body is busy until it is done (status shows the result)");
			}
			return AgentActionResult.Fail($"can't craft {nm}: " + lastWhy);
		}
		private static string P(Point p) => "(" + p.X + "," + p.Y + ")";

		// ------------------------------------------------------------------------------------------------ craft by name
		/// <summary>body_craft with an item name: one recipe makes it, or one of several is craftable now (the first of them is used and the others named), else a refusal that lists them.</summary>
		public static AgentActionResult CraftItem(AgentBody b, string item, int times)
		{
			var types = Resolve(item, out string why); if (types == null) return AgentActionResult.Fail(why);
			string nm = ContentSamples.ItemsByType[types[0]].Name;
			var idx = Find(types, false);
			if (idx.Count == 0) return AgentActionResult.Fail($"{nm} has no recipe (it is found, dropped, bought or fished)");
			if (b.Npc == null) return AgentActionResult.Fail("the body is not in the world: crafting needs a living body");
			var es = Evaluate(b, idx, out _); if (es == null) return AgentActionResult.Fail("the body's hands are busy; try again");
			var ok = es.Where(e => e.Craftable).ToList();
			if (ok.Count == 0)
			{
				var walk = WalkToStation(b, es, nm, times); if (walk != null) return walk;
				string list = string.Join("\n", es.Take(8).Select(e => e.ToString()));
				return AgentActionResult.Fail($"can't craft {nm} now; {es.Count} recipe(s) make it:\n{list}" + (es.Count > 8 ? $"\n... and {es.Count - 8} more (recipes tool, item={nm})" : ""));
			}
			var r = b.Craft(ok[0].Index, times);
			if (r.Ok && ok.Count > 1) return AgentActionResult.Success(r.Reason + $"; {ok.Count} recipes make {nm} and are craftable now, used #{ok[0].Index}; the others: {string.Join("; ", ok.Skip(1).Take(4).Select(e => e.ToString()))} (pass recipe_index to pick one)");
			if (r.Ok && es.Count > 1) return AgentActionResult.Success(r.Reason + $" (recipe #{ok[0].Index} of {es.Count} that make {nm})");
			return r;
		}
	}
}
