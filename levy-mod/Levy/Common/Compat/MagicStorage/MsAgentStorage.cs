using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using MagicStorage.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;

namespace Levy.Common.Compat.MagicStorageLink
{
	/// <summary>
	/// An agent body at a Magic Storage network, as a player uses one: the storage view at a Storage Heart, Storage Access or Remote Storage Access (or a carried Portable Remote Storage Access in its range),
	/// and the crafting view at a Crafting Access (or a carried Portable Remote Crafting Access). The access tile must be within the body's reach (vanilla's tile reach), as a player's right-click needs.
	/// A network locked by Magic Storage's security (assigned to a network the player joins) is refused: an agent body has joined none. Storage is read and changed through Magic Storage's own
	/// <c>TEStorageHeart.GetStoredItems / DepositItem / Withdraw</c>, the calls its server runs for a client's request, then the clients viewing the network are told to refresh
	/// (<c>NetHelper.SendRefreshNetworkItems</c>). Crafting follows the Crafting Access's rule: the stations placed in that access, ingredients from the network, the result into the bag
	/// (what does not fit goes into the network). JIT'd only when Magic Storage is loaded (<see cref="AgentStorage"/> is the Magic-Storage-free entry).
	/// </summary>
	[JITWhenModsEnabled("MagicStorage")]
	internal static class MsAgentStorage
	{
		private sealed class Access
		{
			public TEStorageHeart Heart; public TEStorageComponent At; public string Kind; public Point16 Pos; public bool Portable; public TECraftingAccess Crafter;
			public string Where => Portable ? $"your {Kind}, linked to ({Pos.X},{Pos.Y})" : $"the {Kind} at ({Pos.X},{Pos.Y})";
		}

		private static FieldInfo _assigned;
		private static bool Locked(TEStorageComponent c)
		{
			if (c == null) return false;
			try { _assigned ??= typeof(TEStorageComponent).GetField("assignedNetwork", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); return _assigned != null && _assigned.GetValue(c) is int n && n >= 0; }
			catch (Exception) { return false; }
		}

		/// <summary>The name of the item that places an access tile (Storage Heart, Storage Access, Crafting Access, Remote Storage Access).</summary>
		private static string KindOf(Tile t)
		{
			try { if (TileLoader.GetTile(t.TileType) is StorageAccess sa) return Lang.GetItemNameValue(sa.ItemType(t.TileFrameX, t.TileFrameY)); } catch (Exception) { }
			return "Storage Access";
		}

		private static bool IsStorageView(ModTile mt) => mt is StorageAccess && mt is not CraftingAccess && mt is not DecraftingAccess && mt is not EnvironmentAccess;

		/// <summary>Every access tile entity of a kind (storage views or Crafting Accesses), with its top-left tile.
		/// A list, not an iterator: a compiler-made iterator class would implement an interface over a Magic Storage type, and tModLoader refuses to load Levy without Magic Storage then.</summary>
		private static List<(TEStorageComponent Te, Point16 Pos, Tile T)> Accesses(bool crafting)
		{
			var res = new List<(TEStorageComponent Te, Point16 Pos, Tile T)>();
			foreach (var te in TileEntity.ByID.Values.ToList())
			{
				if (te is not TEStorageComponent c) continue;
				if (!WorldGen.InWorld(c.Position.X, c.Position.Y, 1)) continue;
				Tile t = Main.tile[c.Position.X, c.Position.Y]; if (!t.HasTile) continue;
				var mt = TileLoader.GetTile(t.TileType);
				if (crafting ? mt is CraftingAccess && te is TECraftingAccess : IsStorageView(mt)) res.Add((c, c.Position, t));
			}
			return res;
		}

		private static bool InReach(BodyBox n, Point16 p)
		{
			for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < 2; dy++) if (AgentWorld.InReach(n.TopLeft, p.X + dx, p.Y + dy)) return true;
			return false;
		}
		private readonly struct BodyBox { public readonly Vector2 TopLeft, Center; public BodyBox(NPC n) { TopLeft = n.position; Center = n.Center; } }

		/// <summary>The network the body uses now: an access tile in reach, else a carried portable access whose range covers the body. Null with the reason (and where the nearest access is) when none.</summary>
		private static Access Find(AgentBody b, bool crafting, out string why)
		{
			why = null;
			var npc = b.Npc?.NPC ?? throw new ArgumentException("the body is not in the world (dead or in reserve)");
			var body = new BodyBox(npc);
			string want = crafting ? "Storage Crafting Interface" : "Storage Heart, Storage Access or Remote Storage Access";
			(TEStorageComponent Te, Point16 Pos, Tile T) best = default; float bd = float.MaxValue; bool reach = false;
			foreach (var x in Accesses(crafting))
			{
				float d = Vector2.Distance(body.Center / 16f, new Vector2(x.Pos.X + 1, x.Pos.Y + 1));
				bool r = InReach(body, x.Pos);
				if ((r && !reach) || (r == reach && d < bd)) { best = x; bd = d; reach = r; }
			}
			if (best.Te != null && reach)
			{
				var heart = best.Te.GetHeart();
				var acc = new Access { Heart = heart, At = best.Te, Kind = KindOf(best.T), Pos = best.Pos, Crafter = best.Te as TECraftingAccess };
				return Check(acc, out why) ? acc : null;
			}
			// a portable access in the bag, in its range
			var bag = b.Bag;
			if (bag != null)
				for (int i = 0; i < AgentInventory.CursorSlot && i < bag.Length; i++)
				{
					var it = bag[i]; if (it == null || it.IsAir || it.ModItem is not MagicStorage.Items.PortableAccess pa) continue;
					bool isCraft = pa is MagicStorage.Items.PortableCraftingAccess; if (isCraft != crafting) continue;
					Point16 loc = pa.Location;
					if (loc.X < 0 || loc.Y < 0) { why = $"your {it.Name} is not linked to a {(crafting ? "Storage Crafting Interface" : "Storage Heart")} in this world"; continue; }
					if (!TileEntity.ByPosition.TryGetValue(loc, out var te) || te is not TEStorageComponent comp) { why = $"your {it.Name} points at ({loc.X},{loc.Y}), where its {(crafting ? "Storage Crafting Interface" : "Storage Heart")} is gone"; continue; }
					var heart = comp.GetHeart();
					bool inRange = true; string rangeWhy = null;
					if (pa.GetEffectiveRange(out float playerRange, out int pylonRange) && playerRange >= 0)
					{
						var o = AgentFrame.Run(b, null, null, 0, d =>
						{
							inRange = global::MagicStorage.Utility.PlayerIsNearAccess(d, loc, playerRange)
								|| (global::MagicStorage.Utility.NearbyPylons(d, playerRange).Any() && (pylonRange < 0 || global::MagicStorage.Utility.StorageSystemHasNearbyPylon(d, heart, pylonRange)));
						});
						if (!o.Ok) { why = "the body's hands are busy; try again"; continue; }
						if (!inRange) rangeWhy = $"your {it.Name} reaches {(int)(playerRange / 16)} tiles to its network or to a pylon near it; you are out of that range";
					}
					if (!inRange) { why = rangeWhy; continue; }
					var acc = new Access { Heart = heart, At = comp, Kind = it.Name, Pos = loc, Portable = true, Crafter = comp as TECraftingAccess };
					if (Check(acc, out why)) return acc;
				}
			if (why != null) return null;
			if (best.Te != null)
			{
				int dist = (int)Math.Round(bd);
				why = $"no {want} is within reach. The nearest {KindOf(best.T)} is at ({best.Pos.X},{best.Pos.Y}), {dist} tiles away: walk there first (body_go_near tile=[{best.Pos.X},{best.Pos.Y}]).";
			}
			else why = $"no {want} is placed in this world" + (crafting ? "." : ", and you carry no linked Portable Remote Storage Access.");
			return null;
		}

		private static bool Check(Access acc, out string why)
		{
			why = null;
			if (acc.Heart == null) { why = $"{acc.Where} is not connected to a Storage Heart"; return false; }
			if (!acc.Heart.IsAlive) { why = $"the Storage Heart of {acc.Where} is gone"; return false; }
			if (Locked(acc.At) || Locked(acc.Heart)) { why = $"{acc.Where} belongs to a locked storage network; only its members can open it"; return false; }
			if (acc.Crafter == null && acc.At is TECraftingAccess ca) acc.Crafter = ca;
			return true;
		}

		/// <summary>The network's stored items (Magic Storage's own instances: read only).</summary>
		private static List<Item> Stored(TEStorageHeart h) => h.GetStoredItems().Where(it => it != null && !it.IsAir && it.stack > 0).ToList();

		/// <summary>Tells the clients viewing the network to refresh (a server), as Magic Storage's server does after a client's request.</summary>
		private static void Refresh(TEStorageHeart h, IEnumerable<int> types)
		{
			try { if (Main.netMode == NetmodeID.Server) global::MagicStorage.NetHelper.SendRefreshNetworkItems(h.Position, false, types?.Distinct().ToList()); }
			catch (Exception e) { AgentFault.Log("telling the clients a storage network changed", e); }
		}

		private static string Stack(string name, long n) => n > 1 ? name + " x" + n : name;

		// ------------------------------------------------------------------------------------------------ the storage view
		public static object List(Agent a, AgentBody b, JObject j)
		{
			var acc = Find(b, false, out string why) ?? throw new ArgumentException(why);
			string search = ((string)j["search"] ?? "").Trim(); int limit = Math.Clamp((int?)j["limit"] ?? 40, 1, 200);
			var items = Stored(acc.Heart);
			var groups = items.GroupBy(i => i.Name).Select(g => (Name: g.Key, N: g.Sum(i => (long)i.stack))).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
			AgentStorage.Remember(a, acc.Heart.Position.X, acc.Heart.Position.Y, acc.Where, groups.Select(g => Stack(g.Name, g.N)).ToList());
			var shown = search.Length == 0 ? groups : groups.Where(g => g.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
			int units = 0, full = 0; try { foreach (var u in acc.Heart.GetStorageUnits()) { units++; if (u.IsFull) full++; } } catch (Exception) { }
			var o = new JObject
			{
				["access"] = acc.Where, ["heart"] = new JArray(acc.Heart.Position.X, acc.Heart.Position.Y), ["kinds"] = groups.Count, ["units"] = units, ["full_units"] = full,
				["items"] = new JArray(shown.Take(limit).Select(g => Stack(g.Name, g.N))),
			};
			if (search.Length > 0) o["search"] = search;
			string head = search.Length == 0 ? $"The network at {acc.Where} holds {groups.Count} kinds of items in {units} storage units" + (full > 0 ? $" ({full} full)" : "") : $"{shown.Count} of {groups.Count} kinds match '{search}'";
			o["text"] = head + (shown.Count == 0 ? "." : ": " + string.Join(", ", shown.Take(limit).Select(g => Stack(g.Name, g.N))) + (shown.Count > limit ? $", and {shown.Count - limit} more" : ""));
			return o;
		}

		public static object Deposit(Agent a, AgentBody b, JObject j)
		{
			var acc = Find(b, false, out string why) ?? throw new ArgumentException(why);
			var bag = b.Bag; var inv = b.Inv;
			bool all = (bool?)j["all"] ?? false; string item = ((string)j["item"] ?? "").Trim(); int? slot = (int?)j["bag_slot"]; int count = (int?)j["count"] ?? int.MaxValue;
			if (!all && item.Length == 0 && slot == null) throw new ArgumentException("storage_deposit needs bag_slot, item (a name) or all=true");
			var slots = new List<int>();
			if (slot != null)
			{
				int s = slot.Value; if (s < 0 || s >= AgentInventory.CursorSlot || bag[s].IsAir) throw new ArgumentException($"bag slot {s} is empty or does not exist");
				slots.Add(s);
			}
			else if (all) { for (int s = 10; s < AgentInventory.MainSlots; s++) if (!bag[s].IsAir && !bag[s].favorited && !bag[s].IsACoin) slots.Add(s); }
			else
			{
				for (int s = 0; s < AgentInventory.CursorSlot; s++) if (!bag[s].IsAir && !bag[s].IsACoin && string.Equals(bag[s].Name, item, StringComparison.OrdinalIgnoreCase)) slots.Add(s);
				if (slots.Count == 0)
				{
					var part = Enumerable.Range(0, AgentInventory.CursorSlot).Where(s => !bag[s].IsAir && !bag[s].IsACoin && bag[s].Name.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
					var names = part.Select(s => bag[s].Name).Distinct().ToList();
					if (names.Count > 1) throw new ArgumentException($"'{item}' fits {string.Join(", ", names.Take(8))} in your bag; give the full name");
					slots = part;
				}
				if (slots.Count == 0) throw new ArgumentException($"your bag holds no '{item}'");
			}
			var done = new Dictionary<string, long>(); var types = new List<int>(); long left = count; string full = null;
			foreach (int s in slots)
			{
				if (left <= 0) break;
				Item it = bag[s]; if (it.IsAir) continue;
				int want = (int)Math.Min(it.stack, left);
				Item put = it.Clone(); put.stack = want; put.favorited = false;
				string name = it.Name; int type = it.type;
				try { acc.Heart.DepositItem(put); } catch (Exception e) { AgentFault.Log("a storage deposit", e); throw new ArgumentException("Magic Storage refused the deposit: " + e.Message); }
				int moved = want - (put.IsAir ? 0 : put.stack);
				if (moved <= 0) { full = "the network has no room for " + name; continue; }
				it.stack -= moved; if (it.stack <= 0) bag[s] = new Item();
				left -= moved; types.Add(type);
				done.TryGetValue(name, out long n); done[name] = n + moved;
				if (moved < want) full = "the network filled up";
			}
			Refresh(acc.Heart, types);
			if (done.Count == 0) throw new ArgumentException("nothing was deposited: " + (full ?? "nothing to deposit"));
			AgentStorage.Remember(a, acc.Heart.Position.X, acc.Heart.Position.Y, acc.Where, Stored(acc.Heart).GroupBy(i => i.Name).Select(g => Stack(g.Key, g.Sum(i => (long)i.stack))).ToList());
			string txt = "Deposited " + string.Join(", ", done.Select(d => Stack(d.Key, d.Value))) + $" at {acc.Where}." + (full != null ? " " + Cap(full) + "." : "");
			return new JObject { ["deposited"] = new JArray(done.Select(d => Stack(d.Key, d.Value))), ["text"] = txt };
		}

		public static object Withdraw(Agent a, AgentBody b, JObject j)
		{
			var acc = Find(b, false, out string why) ?? throw new ArgumentException(why);
			string item = ((string)j["item"] ?? "").Trim(); if (item.Length == 0) throw new ArgumentException("storage_withdraw needs item (a name); storage lists what the network holds");
			var stored = Stored(acc.Heart);
			var match = stored.Where(i => string.Equals(i.Name, item, StringComparison.OrdinalIgnoreCase)).ToList();
			if (match.Count == 0)
			{
				var part = stored.Where(i => i.Name.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
				var names = part.Select(i => i.Name).Distinct().ToList();
				if (names.Count > 1) throw new ArgumentException($"'{item}' fits {string.Join(", ", names.Take(10))}{(names.Count > 10 ? ", ..." : "")} in the network; give the full name");
				match = part;
			}
			if (match.Count == 0) throw new ArgumentException($"the network holds no '{item}'");
			string name = match[0].Name; long have = match.Sum(i => (long)i.stack);
			int maxStack = Math.Max(1, match[0].maxStack);
			long want = (int?)j["count"] is int c && c > 0 ? c : Math.Min(have, maxStack);
			var inv = b.Inv; long got = 0; string why2 = null; var types = new List<int>();
			foreach (var src in match.ToList())
			{
				if (got >= want) break;
				int room = Room(inv, src); if (room <= 0) { why2 = "your bag is full"; break; }
				var look = src.Clone(); look.stack = (int)Math.Min(Math.Min(want - got, src.stack), room);
				Item res;
				try { res = acc.Heart.Withdraw(look, true); } catch (Exception e) { AgentFault.Log("a storage withdraw", e); throw new ArgumentException("Magic Storage refused the withdraw: " + e.Message); }
				if (res == null || res.IsAir) continue;
				types.Add(res.type);
				int n = res.stack;
				var back = inv.AddToBag(res);
				if (!back.IsAir) { n -= back.stack; acc.Heart.DepositItem(back); why2 = "your bag is full"; }
				got += n;
			}
			Refresh(acc.Heart, types);
			if (got <= 0) throw new ArgumentException($"took nothing: {why2 ?? "the network would not give it (a favourited last item stays)"}");
			return new JObject { ["withdrew"] = Stack(name, got), ["left_in_network"] = Math.Max(0, have - got), ["text"] = $"Took {Stack(name, got)} from {acc.Where}; {Math.Max(0, have - got)} left there." + (got < want && why2 != null ? " " + Cap(why2) + "." : "") };
		}

		/// <summary>How many of the item fit in the bag now (stacks of it first, then free main slots).</summary>
		private static int Room(AgentInventory inv, Item it)
		{
			long room = 0; int max = Math.Max(1, it.maxStack);
			for (int i = 0; i < AgentInventory.MainSlots; i++) { var s = inv.Inventory[i]; if (s.IsAir) room += max; else if (s.type == it.type && s.prefix == it.prefix && s.stack < s.maxStack) room += s.maxStack - s.stack; }
			if (it.ammo > 0) for (int i = AgentInventory.AmmoStart; i < AgentInventory.CursorSlot; i++) if (inv.Inventory[i].IsAir) room += max;
			return (int)Math.Min(int.MaxValue, room);
		}

		private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

		// ------------------------------------------------------------------------------------------------ crafting at a Crafting Access
		private sealed class Plan { public Recipe Rec; public int Index; public int Max; public List<(string Name, int Need, long Have)> Ings = new(); public List<(string Name, bool Ok)> Stations = new(); public List<(string Text, bool Ok)> Conds = new(); }

		/// <summary>The stations of the access as the crafting view counts them (Magic Storage's own rule per station item), the conditions, and how many times each recipe can be made from the network.</summary>
		private static List<Plan> Evaluate(AgentBody b, Access acc, IEnumerable<int> indices, out string fault)
		{
			fault = null; var res = new List<Plan>(); string f = null;
			var stored = Stored(acc.Heart);
			var counts = new Dictionary<int, long>(); foreach (var it in stored) { counts.TryGetValue(it.type, out long n); counts[it.type] = n + it.stack; }
			var stations = acc.Crafter?.stations?.Where(s => s != null && !s.IsAir).ToList() ?? new List<Item>();
			var o = AgentFrame.Run(b, null, null, 0, d =>
			{
				Array.Clear(d.adjTile, 0, d.adjTile.Length); d.adjWater = d.adjLava = d.adjHoney = d.adjShimmer = false; d.alchemyTable = false;
				foreach (var st in stations) { try { global::MagicStorage.Utility.SetVanillaAdjTiles(st, out _, out _); } catch (Exception e) { f ??= e.Message; } }
				int ca = ModContent.TileType<CraftingAccess>(); if (ca < d.adjTile.Length) d.adjTile[ca] = true;
				foreach (int ri in indices)
				{
					Recipe rec = Main.recipe[ri]; if (rec == null || rec.createItem == null || rec.createItem.IsAir || rec.Disabled) continue;
					var p = new Plan { Rec = rec, Index = ri }; long max = long.MaxValue;
					foreach (Item need in rec.requiredItem)
					{
						if (need == null || need.IsAir) continue;
						long have = counts.TryGetValue(need.type, out long h0) ? h0 : 0; if (rec.acceptedGroups.Count > 0) foreach (var kv in counts) if (kv.Key != need.type && rec.AcceptedByItemGroups(kv.Key, need.type)) have += kv.Value;
						string g = null; foreach (int gi in rec.acceptedGroups) if (RecipeGroup.recipeGroups.TryGetValue(gi, out var grp) && grp.ContainsItem(need.type)) { try { g = grp.GetText(); } catch (Exception) { } break; }
						p.Ings.Add((g ?? need.Name, need.stack, have)); max = Math.Min(max, have / Math.Max(1, need.stack));
					}
					foreach (int t in rec.requiredTile) if (t >= 0) p.Stations.Add((AgentWorld.TileName(t), t < d.adjTile.Length && d.adjTile[t]));
					foreach (var c in rec.Conditions) { bool met = false; string txt = "a condition"; try { txt = c.Description.Value; met = c.IsMet(); } catch (Exception) { } p.Conds.Add((txt, met)); }
					bool avail = true; try { avail = RecipeLoader.RecipeAvailable(rec); } catch (Exception) { }
					bool ok = avail && p.Stations.All(s => s.Ok) && p.Conds.All(c => c.Ok);
					p.Max = ok ? (int)Math.Min(int.MaxValue, max == long.MaxValue ? 1 : max) : 0;
					res.Add(p);
				}
			});
			if (!o.Ok) { fault = "the body's hands are busy; try again"; return null; }
			if (f != null) fault = f;
			return res;
		}

		private static string Line(Plan p) =>
			$"#{p.Index} {Stack(p.Rec.createItem.Name, p.Rec.createItem.stack)}: " + string.Join(", ", p.Ings.Select(i => $"{i.Need} {i.Name} (network has {i.Have})"))
			+ (p.Stations.Count > 0 ? " | at " + string.Join(" + ", p.Stations.Select(s => s.Name + (s.Ok ? "" : " (not in this crafting interface)"))) : "")
			+ (p.Conds.Count > 0 ? " | " + string.Join("; ", p.Conds.Select(c => c.Text + (c.Ok ? "" : " (not met)"))) : "")
			+ (p.Max > 0 ? $" | craftable {p.Max} time(s)" : " | not craftable now");

		public static object Craft(Agent a, AgentBody b, JObject j)
		{
			var acc = Find(b, true, out string why) ?? throw new ArgumentException(why);
			string item = ((string)j["item"] ?? "").Trim(); string search = ((string)j["search"] ?? "").Trim();
			int times = Math.Clamp((int?)j["times"] ?? 1, 1, 9999); int limit = Math.Clamp((int?)j["limit"] ?? 25, 1, 100);
			string stationsTxt = acc.Crafter == null || acc.Crafter.stations.All(s => s == null || s.IsAir) ? "no stations" : string.Join(", ", acc.Crafter.stations.Where(s => s != null && !s.IsAir).Select(s => s.Name));
			if (item.Length == 0)
			{
				var all = Evaluate(b, acc, Enumerable.Range(0, Recipe.numRecipes), out string fault) ?? throw new ArgumentException(fault);
				var can = all.Where(p => p.Max > 0 && (search.Length == 0 || p.Rec.createItem.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
				var txt = new StringBuilder($"At {acc.Where} (stations: {stationsTxt}) the network's items make {can.Count} recipe(s)" + (search.Length > 0 ? $" with '{search}' in the name" : "") + ". Craft one with storage_craft item=<name>.");
				foreach (var p in can.Take(limit)) txt.Append('\n').Append(Line(p));
				if (can.Count > limit) txt.Append($"\n... and {can.Count - limit} more; narrow with search.");
				return new JObject { ["access"] = acc.Where, ["stations"] = stationsTxt, ["craftable"] = can.Count, ["text"] = txt.ToString() };
			}
			var typesWanted = RecipeBook.Resolve(item, out string rwhy) ?? throw new ArgumentException(rwhy);
			string nm = ContentSamples.ItemsByType[typesWanted[0]].Name;
			var idx = RecipeBook.Find(typesWanted, false);
			if (j["recipe_index"] != null) { int ri = (int)j["recipe_index"]; if (!idx.Contains(ri)) throw new ArgumentException($"recipe #{ri} does not make {nm}"); idx = new List<int> { ri }; }
			if (idx.Count == 0) throw new ArgumentException($"{nm} has no recipe (it is found, dropped, bought or fished)");
			var plans = Evaluate(b, acc, idx, out string f2) ?? throw new ArgumentException(f2);
			var plan = plans.FirstOrDefault(p => p.Max > 0);
			if (plan == null) throw new ArgumentException($"can't craft {nm} at {acc.Where} (stations: {stationsTxt}); the recipes:\n" + string.Join("\n", plans.Take(6).Select(Line)));
			int made = 0; string stop = null; var types = new List<int>(); var gotItems = new Dictionary<string, long>();
			for (int k = 0; k < Math.Min(times, plan.Max); k++)
			{
				// take every ingredient out of the network first; if one comes up short, put back what was taken and stop
				var taken = new List<Item>(); bool shortOf = false;
				foreach (Item need in plan.Rec.requiredItem)
				{
					if (need == null || need.IsAir) continue;
					int left = need.stack;
					foreach (var src in Stored(acc.Heart).Where(s => s.type == need.type || plan.Rec.AcceptedByItemGroups(s.type, need.type)).ToList())
					{
						if (left <= 0) break;
						var look = src.Clone(); look.stack = Math.Min(left, src.stack);
						var got = acc.Heart.Withdraw(look, true);
						if (got == null || got.IsAir) continue;
						taken.Add(got); left -= got.stack; types.Add(got.type);
					}
					if (left > 0) { shortOf = true; stop = $"the network ran short of {need.Name}"; break; }
				}
				if (shortOf) { foreach (var t in taken) acc.Heart.DepositItem(t); break; }
				Item result = plan.Rec.createItem.Clone(); result.Prefix(-1);
				try { RecipeLoader.OnCraft(result, plan.Rec, new Item()); } catch (Exception) { }
				string rn = result.Name; int rs = result.stack;
				var back = b.Inv.AddToBag(result);
				if (!back.IsAir) { acc.Heart.DepositItem(back); types.Add(back.type); if (!back.IsAir) { int w = Item.NewItem(b.Npc.NPC.GetSource_FromAI(), b.Npc.NPC.Hitbox, back); if (w >= 0) Main.item[w].noGrabDelay = 100; } stop = "your bag is full, so the rest went into the network"; }
				gotItems.TryGetValue(rn, out long gn); gotItems[rn] = gn + rs; made++;
			}
			Refresh(acc.Heart, types);
			if (made == 0) throw new ArgumentException($"crafted nothing: {stop}");
			if (made < times && stop == null) stop = $"the network had ingredients for {made}";
			return new JObject { ["crafted"] = made, ["made"] = new JArray(gotItems.Select(g => Stack(g.Key, g.Value))), ["recipe"] = plan.Index, ["text"] = $"Crafted {Stack(nm, made)} at {acc.Where} from the network's items; it is in your bag." + (stop != null ? " " + Cap(stop) + "." : "") };
		}

		// ------------------------------------------------------------------------------------------------ what status says
		/// <summary>One short line for status when an access tile is within 12 tiles: what it is, where, and whether it is in reach. Null when none.</summary>
		public static string Near(AgentBody b)
		{
			var npc = b.Npc?.NPC; if (npc == null) return null;
			var body = new BodyBox(npc); var parts = new List<string>();
			foreach (bool crafting in new[] { false, true })
			{
				(TEStorageComponent Te, Point16 Pos, Tile T) best = default; float bd = 12.5f;
				foreach (var x in Accesses(crafting)) { float d = Vector2.Distance(body.Center / 16f, new Vector2(x.Pos.X + 1, x.Pos.Y + 1)); if (d < bd) { bd = d; best = x; } }
				if (best.Te != null) parts.Add($"{KindOf(best.T)} at ({best.Pos.X},{best.Pos.Y}), {(int)Math.Round(bd)} tiles{(InReach(body, best.Pos) ? ", in reach" : "")}");
			}
			return parts.Count == 0 ? null : string.Join("; ", parts);
		}

		// ------------------------------------------------------------------------------------------------ lab
		/// <summary>Lab: a small real network on the ground row <paramref name="floorY"/> from <paramref name="x"/>: a Storage Access, the Storage Heart, a Storage Unit and a Crafting Access holding a Work Bench and a Furnace, side by side (touching, so they link as placed ones do).</summary>
		public static JObject LabBuild(int x, int floorY, bool locked)
		{
			int y = floorY - 2; var placed = new JObject();
			void Put<TTile, TTe>(int px, string key) where TTile : ModTile where TTe : ModTileEntity
			{
				ushort type = (ushort)ModContent.TileType<TTile>();
				for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < 2; dy++) { Tile t = Main.tile[px + dx, y + dy]; t.ClearTile(); t.HasTile = true; t.TileType = type; t.TileFrameX = (short)(dx * 18); t.TileFrameY = (short)(dy * 18); }
				var te = ModContent.GetInstance<TTe>();
				int id = te.Hook_AfterPlacement(px + 1, y + 1, type, 0, 1, 0);
				placed[key] = new JArray(px, y, id);
			}
			Put<StorageHeart, TEStorageHeart>(x + 2, "heart");
			Put<StorageAccess, TEStorageAccess>(x, "access");
			Put<StorageUnit, TEStorageUnit>(x + 4, "unit");
			Put<CraftingAccess, TECraftingAccess>(x + 6, "crafting");
			for (int px = x; px < x + 8; px++) for (int py = y; py < y + 2; py++) WorldGen.SquareTileFrame(px, py, false);
			TEStorageComponent.SearchAndRefreshNetwork(new Point16(x + 2, y));
			var heart = TileEntity.ByPosition.TryGetValue(new Point16(x + 2, y), out var h) ? h as TEStorageHeart : null;
			var ca = TileEntity.ByPosition.TryGetValue(new Point16(x + 6, y), out var c) ? c as TECraftingAccess : null;
			if (ca != null) { ca.stations.Clear(); foreach (int st in new[] { ItemID.WorkBench, ItemID.Furnace }) { var it = new Item(); it.SetDefaults(st); ca.stations.Add(it); } }
			if (locked) { _assigned ??= typeof(TEStorageComponent).GetField("assignedNetwork", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); foreach (var te in new TileEntity[] { heart, ca }) if (te != null) _assigned?.SetValue(te, 7); }
			int units = 0; try { units = heart?.GetStorageUnits().Count() ?? 0; } catch (Exception) { }
			placed["linked_units"] = units; placed["heart_ok"] = heart != null && heart.IsAlive;
			placed["access_heart"] = TileEntity.ByPosition.TryGetValue(new Point16(x, y), out var acc) && acc is TEStorageComponent sc && ReferenceEquals(sc.GetHeart(), heart);
			placed["crafting_heart"] = ca != null && ReferenceEquals(ca.GetHeart(), heart);
			return placed;
		}

		/// <summary>Lab: put items straight into the network (as a player's deposit), or count one item type in it.</summary>
		public static JObject LabStock(int x, int floorY, JArray put, int countType)
		{
			var heart = TileEntity.ByPosition.TryGetValue(new Point16(x + 2, floorY - 2), out var h) ? h as TEStorageHeart : null;
			if (heart == null) throw new ArgumentException("no lab Storage Heart there");
			if (put != null) foreach (var p in put) { var it = new Item(); it.SetDefaults((int)p[0]); it.stack = (int)p[1]; heart.DepositItem(it); }
			long n = countType > 0 ? heart.GetStoredItems().Where(i => i.type == countType).Sum(i => (long)i.stack) : -1;
			return new JObject { ["kinds"] = heart.GetStoredItems().Count(i => !i.IsAir), ["count"] = n };
		}

		/// <summary>Lab: a Portable Remote Storage Access (<paramref name="kind"/> "endgame": no range limit; "prehm": 500 tiles to the network or a pylon) linked to the lab Storage Heart, into the body's bag.</summary>
		public static JObject LabPortable(AgentBody b, int x, int floorY, string kind)
		{
			int type = kind == "prehm" ? ModContent.ItemType<MagicStorage.Items.PortableAccessPreHM>() : ModContent.ItemType<MagicStorage.Items.PortableAccess>();
			var it = new Item(); it.SetDefaults(type);
			((MagicStorage.Items.PortableAccess)it.ModItem).Location = new Point16(x + 2, floorY - 2);
			var left = b.Inv.AddToBag(it);
			return new JObject { ["item"] = it.Name, ["in_bag"] = left.IsAir };
		}
	}
}
