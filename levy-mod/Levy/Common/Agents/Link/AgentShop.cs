using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// <c>shop</c>: what a town NPC sells and for how much, as the shop window shows it to this body (the same stock and prices <c>body_buy</c> pays: <see cref="ShopAction.ShopOf"/>), beside the coins the agent carries.
	/// The NPC must be on the agent's screen (or within talking range). With <c>buy</c> (an item name or a shop slot) it starts the same walk-and-buy as <c>body_buy</c>, which ends with an action_done or action_failed event.
	/// With no NPC named it lists the town NPCs on screen that keep a shop. Read only unless <c>buy</c> is given.
	/// </summary>
	internal static class AgentShop
	{
		public const string Desc = "What a town NPC on your screen sells and the price of each item, beside the coins you carry. npc is a name (such as 'Merchant') or the npc index from status; with no npc it lists the shopkeepers on screen. buy (an item name or slot) with count walks to them and buys, like body_buy.";

		public static bool HasShop(int type)
		{
			try { return NPCShopDatabase.TryGetNPCShop(NPCShopDatabase.GetShopName(type), out _); } catch (Exception) { return false; }
		}

		public static object Run(Agent a, JObject j)
		{
			var b = a.Body as AgentBody ?? throw new ArgumentException("this body cannot trade");
			var npc = b.Npc?.NPC ?? throw new ArgumentException("the body is not in the world (dead or in reserve)");
			long coins = b.Coins; string carry = ShopAction.Coins(coins);
			var seen = a.View?.Beings.Where(x => x.Visible && x.Kind == "town").Select(x => x.Who).ToHashSet() ?? new HashSet<int>();
			bool Visible(int i) { var t = Main.npc[i]; return t.active && (seen.Contains(i) || WalkToNpcAction.Near(b.Npc, t)); }
			var keepers = Enumerable.Range(0, Main.maxNPCs).Where(i => { var t = Main.npc[i]; return t.active && (t.townNPC || t.type == NPCID.SkeletonMerchant) && t.ModNPC is not global::Levy.Content.NPCs.SoldierNPC && HasShop(t.type) && Visible(i); })
				.OrderBy(i => Vector2.Distance(Main.npc[i].Center, npc.Center)).ToList();
			string Who(int i) { var t = Main.npc[i]; return $"{t.GivenOrTypeName} (npc {i}, {(int)(Vector2.Distance(t.Center, npc.Center) / 16f)} tiles away)"; }
			var q = j["npc"];
			if (q == null || q.Type == JTokenType.Null || (q.Type == JTokenType.String && ((string)q).Trim().Length == 0))
			{
				if (keepers.Count == 0) return new JObject { ["coins"] = carry, ["shopkeepers"] = new JArray(), ["text"] = $"No shopkeeper is on your screen. You carry {carry}." };
				if (j["buy"] == null && keepers.Count > 1) return new JObject { ["coins"] = carry, ["shopkeepers"] = new JArray(keepers.Select(Who)), ["text"] = $"Shopkeepers on your screen: {string.Join("; ", keepers.Select(Who))}. You carry {carry}. Name one with npc to see its stock." };
				q = keepers[0];
			}
			int who = -1;
			if (q.Type == JTokenType.Integer) who = (int)q;
			else
			{
				string s = ((string)q).Trim();
				if (int.TryParse(s, out int qi)) who = qi;
				else
				{
					var hits = Enumerable.Range(0, Main.maxNPCs).Where(i => { var t = Main.npc[i]; return t.active && (t.townNPC || t.type == NPCID.SkeletonMerchant) && t.ModNPC is not global::Levy.Content.NPCs.SoldierNPC && (t.GivenOrTypeName.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 || t.TypeName.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0); })
						.OrderByDescending(Visible).ThenBy(i => Vector2.Distance(Main.npc[i].Center, npc.Center)).ToList();
					if (hits.Count == 0) throw new ArgumentException($"no town NPC named '{s}' is in the world" + (keepers.Count > 0 ? "; on your screen: " + string.Join("; ", keepers.Select(Who)) : ""));
					who = hits[0];
				}
			}
			if (who < 0 || who >= Main.maxNPCs || !Main.npc[who].active) throw new ArgumentException($"no NPC with index {who}");
			NPC k = Main.npc[who];
			if (!Visible(who)) throw new ArgumentException($"{k.GivenOrTypeName} is not on your screen; walk until you see them (status lists the town NPCs you see)");
			if (!HasShop(k.type)) throw new ArgumentException($"{k.GivenOrTypeName} keeps no shop");
			var stock = ShopAction.ShopOf(b, k);
			var lines = new JArray(); var rows = new List<string>();
			for (int i = 0; i < stock.Count; i++)
			{
				var (it, price) = stock[i]; if (it == null || it.IsAir) continue;
				string p = price < 0 ? "a special currency" : ShopAction.Coins(price);
				string row = $"{i}: {it.Name}{(it.stack > 1 ? " x" + it.stack : "")}, {p}" + (price >= 0 && price > coins ? " (more than you carry)" : "");
				lines.Add(row); rows.Add(row);
			}
			if (j["buy"] != null && j["buy"].Type != JTokenType.Null)
			{
				int slot = -1; var bt = j["buy"];
				if (bt.Type == JTokenType.Integer) slot = (int)bt;
				else
				{
					string s = ((string)bt).Trim();
					if (!int.TryParse(s, out slot))
					{
						slot = -1;
						for (int i = 0; i < stock.Count && slot < 0; i++) if (!stock[i].item.IsAir && string.Equals(stock[i].item.Name, s, StringComparison.OrdinalIgnoreCase)) slot = i;
						if (slot < 0)
						{
							var part = Enumerable.Range(0, stock.Count).Where(i => !stock[i].item.IsAir && stock[i].item.Name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
							if (part.Count > 1) throw new ArgumentException($"'{s}' fits {string.Join(", ", part.Select(i => stock[i].item.Name).Take(8))} in {k.GivenOrTypeName}'s shop; give the full name");
							if (part.Count == 0) throw new ArgumentException($"{k.GivenOrTypeName} does not sell '{s}'. The stock: {string.Join("; ", rows)}");
							slot = part[0];
						}
					}
				}
				if (slot < 0 || slot >= stock.Count || stock[slot].item.IsAir) throw new ArgumentException($"{k.GivenOrTypeName}'s shop has no item in slot {slot}");
				int count = Math.Max(1, (int?)j["count"] ?? 1);
				b.ToolNext = true; b.ToolName = "shop";
				AgentActionResult r;
				try { r = b.Buy(who, slot, count); } finally { b.ToolNext = false; }
				return new JObject { ["ok"] = r.Ok, ["reason"] = r.Reason, ["buying"] = $"{count} x {stock[slot].item.Name} for {(stock[slot].price < 0 ? "a special currency" : ShopAction.Coins(stock[slot].price))} each", ["coins"] = carry };
			}
			string text = $"{k.GivenOrTypeName} (npc {who}) sells: {string.Join("; ", rows)}. You carry {carry}." + (rows.Count > 0 ? " Buy with shop buy=<name> count=<n>, or body_buy npc_index shop_slot count." : "");
			return new JObject { ["npc"] = who, ["name"] = k.GivenOrTypeName, ["coins"] = carry, ["stock"] = lines, ["text"] = text };
		}
	}
}
