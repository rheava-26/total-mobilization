using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;
using Levy.Common.Soldiers;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// What a new agent body carries: exactly what a new player character starts with in the loaded mod set. The list is made by the game's own path for a new character,
	/// <c>Player.SetupPlayerStatsAndInventoryBasedOnDifficulty</c> on a fresh Player: vanilla's starting items (Copper Shortsword, Copper Pickaxe, Copper Axe) and then every mod's
	/// <c>ModPlayer.AddStartingItems</c> / <c>ModifyStartingInventory</c> under that mod's own conditions (Calamity: the Starter Bag; Levy: the Field Manual). The bag is opened later by the body's own item use
	/// (the right-click path, <see cref="UseItemAction"/>), so the mod's loot rules decide what is in it. The weapon the levy already holds in its weapon slot is not carried twice.
	/// The operator can switch the kit off (<see cref="AgentMode.StartKit"/>: env LEVY_AGENT_STARTKIT=0, "startKit": false in AgentMode.json, or "start_kit": false on spawn_agent) for labs that want an empty bag.
	/// </summary>
	public static class AgentStartKit
	{
		/// <summary>Bodies given the kit, and the items of the last kit (the lab reads them).</summary>
		public static int Granted; public static string LastKit = "";
		public static string LastError, LastPath = "";

		/// <summary>The items a new player character starts with now (a fresh list every call). Falls back to the vanilla pickaxe and axe if the game's own path throws.</summary>
		public static List<Item> NewPlayerItems()
		{
			var items = new List<Item>();
			try
			{
				var p = new Player();
				p.name = "Agent"; p.difficulty = 0;
				for (int i = 0; i < p.inventory.Length; i++) p.inventory[i] = new Item();
				var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
				// the game's own new-character setup, wherever this build keeps it; failing that the mod loader's start-inventory hook runs over the vanilla items
				System.Reflection.MethodInfo setup = null;
				foreach (var t in typeof(Player).Assembly.GetTypes()) { try { setup = t.GetMethod("SetupPlayerStatsAndInventoryBasedOnDifficulty", flags); } catch (Exception) { } if (setup != null) break; }
				if (setup != null && setup.DeclaringType == typeof(Player) && setup.GetParameters().Length == 0 && !setup.IsStatic) setup.Invoke(p, null);
				else
				{
					var vanilla = new List<Item>();
					foreach (int t in new[] { ItemID.CopperShortsword, ItemID.CopperPickaxe, ItemID.CopperAxe }) { var it = new Item(); it.SetDefaults(t); vanilla.Add(it); }
					var loader = typeof(ModContent).Assembly.GetType("Terraria.ModLoader.PlayerLoader") ?? throw new MissingMethodException("Terraria.ModLoader.PlayerLoader");
					LastPath = "PlayerLoader: " + string.Join("; ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(loader.GetMethods(flags), m => m.Name.Contains("Start")), m => m.ReturnType.Name + " " + m.Name + "(" + string.Join(", ", System.Linq.Enumerable.Select(m.GetParameters(), q => q.ParameterType.Name)) + ")"));
					var gsi = loader.GetMethod("GetStartingItems", flags) ?? throw new MissingMethodException("PlayerLoader.GetStartingItems");
					var all = (System.Collections.IEnumerable)gsi.Invoke(null, new object[] { p, vanilla, false }); // the vanilla items, then every mod's AddStartingItems and ModifyStartingInventory
					int k = 0; foreach (Item it in all) { if (k < 50) p.inventory[k++] = it; }
				}
				for (int i = 0; i < 50; i++) if (!p.inventory[i].IsAir) items.Add(p.inventory[i].Clone());
				LastError = null;
			}
			catch (Exception e0)
			{
				var e = e0 is System.Reflection.TargetInvocationException ti && ti.InnerException != null ? ti.InnerException : e0;
				LastError = e.GetType().Name + ": " + e.Message;
				try { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] the new-player kit could not be made, using a pickaxe and axe: " + LastError); } catch (Exception) { }
				items.Clear();
				foreach (int t in new[] { ItemID.CopperPickaxe, ItemID.CopperAxe }) { var it = new Item(); it.SetDefaults(t); items.Add(it); }
			}
			return items;
		}

		/// <summary>Puts the new-player kit in the body's bag (except the weapon it already holds). Returns the item names.</summary>
		public static List<string> Grant(SoldierRecord rec)
		{
			var names = new List<string>();
			if (rec?.Agent == null) return names;
			int heldWeapon = rec.Gear?.Weapon != null && !rec.Gear.Weapon.IsAir ? rec.Gear.Weapon.type : -1;
			bool skipped = false;
			foreach (var it in NewPlayerItems())
			{
				if (!skipped && it.type == heldWeapon && it.type == ItemID.CopperShortsword) { skipped = true; continue; } // the body already wields the new player's Copper Shortsword
				var left = rec.Agent.AddToBag(it);
				names.Add(it.Name + (it.stack > 1 ? " x" + it.stack : ""));
			}
			Granted++; LastKit = string.Join(", ", names);
			return names;
		}
	}
}
