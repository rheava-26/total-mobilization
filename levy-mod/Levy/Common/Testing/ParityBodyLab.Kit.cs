using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	/// <summary>
	/// G18 START KIT: a body spawned the way spawn_agent does it carries what a new player character carries in this mod set (the game's own start-inventory path), and with Calamity loaded that includes Calamity's Starter Bag,
	/// which the body opens through its own item use so Calamity's loot rules decide the contents. With the kit switched off the bag is empty. OBSERVED: the kit comes from a fresh Player run through the game's own setup.
	/// </summary>
	public partial class ParityBodyLab
	{
		private static string BagLine(Item[] bag) => string.Join(", ", bag.Take(50).Where(i => i != null && !i.IsAir).Select(i => i.Name + (i.stack > 1 ? " x" + i.stack : "")));

		private static void G18Kit(bool cal)
		{
			string tag = $"G18 start kit ({(cal ? "Calamity" : "vanilla")})";
			var player = AgentStartKit.NewPlayerItems();
			Note($"{tag}: a fresh new-player character holds: {string.Join(", ", player.Select(i => i.Name))} (error: {AgentStartKit.LastError ?? "none"}; path: {AgentStartKit.LastPath})");
			var rec = AgentAdmin.NewLevy("Pvt. Kit", Feet(X0 + 8), ItemID.CopperShortsword);
			Step(20);
			var a = rec == null ? null : AgentBodies.Get(rec.Id);
			Check($"{tag}: a spawned agent body exists", a != null && rec.HasBody);
			if (a == null || !rec.HasBody) return;
			var bag = a.Bag;
			Note($"{tag}: the new agent's bag: {BagLine(bag)}; weapon slot: {rec.Gear.Weapon.Name}");
			bool Has(string n) => bag.Take(50).Any(i => i != null && !i.IsAir && i.Name == n);
			Check($"{tag}: the bag holds the Copper Pickaxe and Copper Axe, and the Copper Shortsword is in the hand only", Has("Copper Pickaxe") && Has("Copper Axe") && rec.Gear.Weapon.type == ItemID.CopperShortsword && bag.Take(50).Count(i => i != null && !i.IsAir && i.type == ItemID.CopperShortsword) == 0);
			Check($"{tag}: every item a new player starts with (bar the sword already in hand) is in the bag", player.Where(i => i.type != ItemID.CopperShortsword).All(i => bag.Take(50).Any(b => b != null && !b.IsAir && b.type == i.type)));
			int slot = Array.FindIndex(bag, 0, 50, i => i != null && !i.IsAir && i.Name == "Starter Bag");
			if (cal)
			{
				Check($"{tag}: with Calamity loaded the bag holds Calamity's Starter Bag", slot >= 0);
				if (slot >= 0)
				{
					int before = bag.Take(50).Count(i => i != null && !i.IsAir);
					string beforeLine = BagLine(bag);
					var r = Wait(a, a.UseItem(slot), 300);
					Step(180); // the loot drops at the body and is picked up
					int after = bag.Take(50).Count(i => i != null && !i.IsAir);
					Note($"{tag}: opening the Starter Bag through use_item -> {R(r)}; bag now: {BagLine(bag)}");
					Check($"{tag}: the body opens the Starter Bag through its item use, the bag is used up and Calamity's contents are in the bag", r.Ok && !Has("Starter Bag") && after > before - 1 && BagLine(bag) != beforeLine);
				}
			}
			else Check($"{tag}: with no Calamity there is no Starter Bag", slot < 0);
			Retire(rec);

			var off = AgentAdmin.NewLevy("Pvt. Bare", Feet(X0 + 12), ItemID.CopperShortsword, false);
			Step(10);
			var b = off == null ? null : AgentBodies.Get(off.Id);
			Check($"{tag}: with start_kit false the body's bag is empty", b != null && b.Bag.Take(50).All(i => i == null || i.IsAir));
			if (off != null) Retire(off);
		}
	}
}
