using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// An agent levy's player inventory, saved with its <see cref="Soldiers.SoldierRecord"/>. Laid out exactly as a player's, so vanilla code that reads a player's inventory works on it
	/// when it is lent to the body's dummy Player for an action (<see cref="AgentFrame"/>):
	/// <list type="bullet">
	/// <item>Inventory[0..49] the bag (0..9 the hotbar), [50..53] coins, [54..57] ammo, [58] the cursor slot (kept empty).</item>
	/// <item>Vanity[0..9] the vanity armor and accessory slots (a player's armor[10..19]); Dyes[0..9]; MiscEquips/MiscDyes (pet, light pet, cart, mount, hook).</item>
	/// <item>Bank (Piggy Bank), Bank2 (Safe), Bank3 (Defender's Forge), Bank4 (Void Vault): 40 slots each.</item>
	/// </list>
	/// The armor and accessories that actually protect the body are the levy's <see cref="Soldiers.SoldierGear"/> (Equip moves an item there), so the combat AI and the stat pipeline see them as on every levy.
	/// </summary>
	public sealed class AgentInventory
	{
		/// <summary>Furniture and stations this agent placed with its own hands (tile and type): a dig goes through them, since the agent put them there (the newest 64).</summary>
		private readonly List<(int X, int Y, int Type)> _ownPlaced = new();
		/// <summary>Forgets what this agent placed (the lab starts each replayed trial from a clean memory).</summary>
		public void ClearPlaced() { _ownPlaced.Clear(); }
		public void NotePlaced(int x, int y, int type)
		{
			if (type >= 0 && type < TileID.Sets.BasicChest.Length && TileID.Sets.BasicChest[type]) { NoteOwnChest(x, y); return; } // a chest stays this agent's for good (the list below keeps only the newest 64 and is not saved)
			_ownPlaced.Add((x, y, type)); if (_ownPlaced.Count > 64) _ownPlaced.RemoveAt(0);
		}
		/// <summary>Chests this agent placed (the tile it placed into), saved with the body: a script that loots chests leaves these alone.</summary>
		public readonly List<(int X, int Y)> OwnChests = new();
		public void NoteOwnChest(int x, int y) { if (!OwnChests.Contains((x, y))) { OwnChests.Add((x, y)); if (OwnChests.Count > 256) OwnChests.RemoveAt(0); } }
		/// <summary>The chest whose top-left tile is (cx,cy) is one this agent placed (a chest is 2x2: the placement tile is within one tile of its origin).</summary>
		public bool IsOwnChest(int cx, int cy) { foreach (var p in OwnChests) if (Math.Abs(p.X - cx) <= 1 && Math.Abs(p.Y - cy) <= 1) return true; return false; }
		/// <summary>The tile at (x,y) is part of something this agent placed (the placement tile is its origin; objects are up to 6 wide and 6 tall).</summary>
		public bool IsOwnPlaced(int x, int y)
		{
			if (!WorldGen.InWorld(x, y, 1) || !Main.tile[x, y].HasTile) return false;
			int ty = Main.tile[x, y].TileType;
			foreach (var p in _ownPlaced) if (p.Type == ty && Math.Abs(p.X - x) <= 6 && Math.Abs(p.Y - y) <= 6) return true;
			return false;
		}
		public const int Slots = 59, MainSlots = 50, CoinStart = 50, AmmoStart = 54, CursorSlot = 58, BankSlots = 40;
		public Item[] Inventory = Blank(Slots);
		public Item[] Vanity = Blank(10);
		public Item[] Dyes = Blank(10);
		public Item[] MiscEquips = Blank(5);
		public Item[] MiscDyes = Blank(5);
		public Item[] Bank = Blank(BankSlots), Bank2 = Blank(BankSlots), Bank3 = Blank(BankSlots), Bank4 = Blank(BankSlots);
		/// <summary>The 1.4 equipment loadouts: three stored sets of what <see cref="LoadoutSlots"/> hold; <see cref="Loadout"/> is the one being worn (its stored set is kept empty while worn).</summary>
		public Item[][] Loadouts = { Blank(LoadoutWidth), Blank(LoadoutWidth), Blank(LoadoutWidth) };
		public int Loadout;
		/// <summary>The seventh accessory (Master Mode and a used Demon Heart: Common/Agents/Parity/BodySlots.cs) and whether the Demon Heart was used.</summary>
		public Item Acc7 = new Item(); public bool DemonHeart;
		public const int LoadoutWidth = 11;
		/// <summary>The levy gear slots a loadout swaps: head, body, legs, six accessories, wings, boots.</summary>
		public static readonly int[] LoadoutSlots = { Soldiers.SoldierGear.SlotHead, Soldiers.SoldierGear.SlotBody, Soldiers.SoldierGear.SlotLegs, Soldiers.SoldierGear.SlotAcc0, Soldiers.SoldierGear.SlotAcc0 + 1, Soldiers.SoldierGear.SlotAcc0 + 2, Soldiers.SoldierGear.SlotAcc0 + 3, Soldiers.SoldierGear.SlotAcc0 + 4, Soldiers.SoldierGear.SlotAcc0 + 5, Soldiers.SoldierGear.SlotWings, Soldiers.SoldierGear.SlotBoots };
		/// <summary>Bed spawn point (tile of the bed's spawn, as Player.SpawnX/Y), or -1 when none is set.</summary>
		public int SpawnX = -1, SpawnY = -1;
		/// <summary>The Angler quests this body has handed in (a player's anglerQuestsFinished: the reward tier), the Tax Collector's money waiting for it (copper) and its tax clock. Saved only once non-zero.</summary>
		public int AnglerQuests, TaxMoney; public double TaxTimer;
		/// <summary>Favourited bag slots are kept by deposit-all / quick stack and never sold or trashed by those helpers (the item's own favorited flag is the truth).</summary>
		public static Item[] Blank(int n) { var a = new Item[n]; for (int i = 0; i < n; i++) a[i] = new Item(); return a; }

		public static void Fix(Item[] a) { for (int i = 0; i < a.Length; i++) if (a[i] == null) a[i] = new Item(); }

		/// <summary>Total coin value in copper of the coin slots and any coins sitting in the bag.</summary>
		public long CoinValue()
		{
			long v = 0;
			for (int i = 0; i < CursorSlot; i++) { Item it = Inventory[i]; if (it != null && !it.IsAir && it.IsACoin) v += CoinWorth(it.type) * it.stack; }
			return v;
		}

		public static long CoinWorth(int type) => type switch { ItemID.CopperCoin => 1, ItemID.SilverCoin => 100, ItemID.GoldCoin => 10000, ItemID.PlatinumCoin => 1000000, _ => 0 };

		/// <summary>Removes <paramref name="fraction"/> of the carried coins (rounded down, as vanilla's softcore death drops half) and returns them as coin items (largest first).</summary>
		public List<Item> TakeCoinFraction(float fraction)
		{
			long total = CoinValue();
			long take = (long)Math.Floor(total * fraction);
			var res = new List<Item>();
			if (take <= 0) return res;
			// empty every coin, then give back what stays
			for (int i = 0; i < CursorSlot; i++) if (!Inventory[i].IsAir && Inventory[i].IsACoin) Inventory[i] = new Item();
			AddCoins(total - take);
			foreach (var it in CoinItems(take)) res.Add(it);
			return res;
		}

		/// <summary>Coin items worth <paramref name="copper"/>, largest coins first.</summary>
		public static List<Item> CoinItems(long copper)
		{
			var res = new List<Item>();
			int[] types = { ItemID.PlatinumCoin, ItemID.GoldCoin, ItemID.SilverCoin, ItemID.CopperCoin };
			foreach (int t in types)
			{
				long w = CoinWorth(t); long n = copper / w; copper -= n * w;
				while (n > 0) { int s = (int)Math.Min(n, 999); var it = new Item(); it.SetDefaults(t); it.stack = s; res.Add(it); n -= s; }
			}
			return res;
		}

		/// <summary>Adds coins worth <paramref name="copper"/> into the coin slots (merging, then free coin slots, then the bag). Returns false when they did not all fit (the rest is lost only if the caller ignores it).</summary>
		public bool AddCoins(long copper)
		{
			bool all = true;
			foreach (var it in CoinItems(copper)) if (!AddCoinItem(it)) all = false;
			return all;
		}

		private bool AddCoinItem(Item it)
		{
			for (int i = CoinStart; i < AmmoStart && !it.IsAir; i++) if (Inventory[i].type == it.type && Inventory[i].stack < Inventory[i].maxStack) Merge(i, it);
			for (int i = CoinStart; i < AmmoStart && !it.IsAir; i++) if (Inventory[i].IsAir) { Inventory[i] = it.Clone(); it.TurnToAir(); }
			if (!it.IsAir) it = AddToBag(it);
			return it.IsAir;
		}

		private void Merge(int slot, Item it)
		{
			int room = Inventory[slot].maxStack - Inventory[slot].stack;
			int n = Math.Min(room, it.stack);
			Inventory[slot].stack += n; it.stack -= n;
			if (it.stack <= 0) it.TurnToAir();
		}

		/// <summary>Puts an item into the bag the way a player's pickup does (stack onto the same item first, coins to the coin slots, ammo to the ammo slots, then the first free bag slot). Returns what did not fit (air when all of it did).</summary>
		public Item AddToBag(Item it)
		{
			if (it == null || it.IsAir) return new Item();
			it = it.Clone();
			if (it.IsACoin && !_inCoin) { _inCoin = true; try { long v = CoinWorth(it.type) * it.stack; if (AddCoins(v)) return new Item(); } finally { _inCoin = false; } }
			for (int i = 0; i < CursorSlot && !it.IsAir; i++)
			{
				Item s = Inventory[i];
				if (s.IsAir || s.type != it.type || s.stack >= s.maxStack) continue;
				if (!ItemLoader.CanStack(s, it)) continue;
				Merge(i, it);
			}
			if (it.IsAir) return it;
			if (it.ammo > 0 && !it.IsACoin) for (int i = AmmoStart; i < CursorSlot; i++) if (Inventory[i].IsAir) { Inventory[i] = it; return new Item(); }
			for (int i = 0; i < MainSlots; i++) if (Inventory[i].IsAir) { Inventory[i] = it; return new Item(); }
			return IntoVoidBag(it);
		}
		private bool _inCoin;

		/// <summary>A Void Bag in the bag extends it, as for a player: what no longer fits goes to the Void Vault (stacking first), never coins.</summary>
		private Item IntoVoidBag(Item it)
		{
			if (it.IsAir || it.IsACoin || !HasVoidBag) return it;
			for (int i = 0; i < Bank4.Length && !it.IsAir; i++)
			{
				Item s = Bank4[i];
				if (s.IsAir || s.type != it.type || s.stack >= s.maxStack || !ItemLoader.CanStack(s, it)) continue;
				int room = s.maxStack - s.stack, n = Math.Min(room, it.stack); s.stack += n; it.stack -= n; if (it.stack <= 0) it.TurnToAir();
			}
			for (int i = 0; i < Bank4.Length && !it.IsAir; i++) if (Bank4[i].IsAir) { Bank4[i] = it; VoidStashed++; return new Item(); }
			return it;
		}
		/// <summary>The bag holds a Void Bag (vanilla's "useVoidBag": the item anywhere in the inventory).</summary>
		public bool HasVoidBag { get { for (int i = 0; i < CursorSlot; i++) if (!Inventory[i].IsAir && Inventory[i].type == ItemID.VoidLens) return true; return false; } }
		/// <summary>The bag holds a Money Trough (the Piggy Bank wherever the body is).</summary>
		public bool HasMoneyTrough { get { for (int i = 0; i < CursorSlot; i++) if (!Inventory[i].IsAir && Inventory[i].type == ItemID.MoneyTrough) return true; return false; } }
		public static long VoidStashed;

		/// <summary>How many of <paramref name="type"/> the bag (with coin and ammo slots) holds.</summary>
		public int Count(int type)
		{
			int n = 0;
			for (int i = 0; i < CursorSlot; i++) if (!Inventory[i].IsAir && Inventory[i].type == type) n += Inventory[i].stack;
			return n;
		}

		/// <summary>The first bag slot holding <paramref name="type"/>, or -1.</summary>
		public int Find(int type) { for (int i = 0; i < CursorSlot; i++) if (!Inventory[i].IsAir && Inventory[i].type == type) return i; return -1; }

		public int FreeSlots() { int n = 0; for (int i = 0; i < MainSlots; i++) if (Inventory[i].IsAir) n++; return n; }

		/// <summary>Sorts the 40 non-hotbar slots (10..49) like vanilla's sort button roughly does: by type then stack, favourites left in place.</summary>
		public void Sort()
		{
			var items = new List<Item>();
			for (int i = 10; i < MainSlots; i++) if (!Inventory[i].IsAir && !Inventory[i].favorited) { items.Add(Inventory[i]); Inventory[i] = new Item(); }
			items.Sort((a, b) => a.type != b.type ? a.type.CompareTo(b.type) : b.stack.CompareTo(a.stack));
			foreach (var it in items) { var left = it; for (int i = 10; i < MainSlots; i++) if (Inventory[i].IsAir) { Inventory[i] = left; left = null; break; } if (left != null) AddToBag(left); }
		}

		// ---------------------------------------------------------------- save / load
		public TagCompound Save()
		{
			var tag = new TagCompound
			{
				["inv"] = SaveArr(Inventory), ["van"] = SaveArr(Vanity), ["dye"] = SaveArr(Dyes), ["misc"] = SaveArr(MiscEquips), ["miscDye"] = SaveArr(MiscDyes),
				["bank"] = SaveArr(Bank), ["bank2"] = SaveArr(Bank2), ["bank3"] = SaveArr(Bank3), ["bank4"] = SaveArr(Bank4),
				["spX"] = SpawnX, ["spY"] = SpawnY,
				["lo0"] = SaveArr(Loadouts[0]), ["lo1"] = SaveArr(Loadouts[1]), ["lo2"] = SaveArr(Loadouts[2]), ["lo"] = Loadout, ["demonHeart"] = DemonHeart, ["acc7"] = ItemIO.Save(Acc7),
			};
			if (AnglerQuests > 0) tag["angler"] = AnglerQuests;
			if (TaxMoney > 0) tag["tax"] = TaxMoney;
			if (OwnChests.Count > 0) tag["ownCh"] = OwnChests.SelectMany(c => new[] { c.X, c.Y }).ToList();
			return tag;
		}

		public static AgentInventory Load(TagCompound t)
		{
			var a = new AgentInventory();
			if (t == null) return a;
			LoadArr(t, "inv", a.Inventory); LoadArr(t, "van", a.Vanity); LoadArr(t, "dye", a.Dyes); LoadArr(t, "misc", a.MiscEquips); LoadArr(t, "miscDye", a.MiscDyes);
			LoadArr(t, "bank", a.Bank); LoadArr(t, "bank2", a.Bank2); LoadArr(t, "bank3", a.Bank3); LoadArr(t, "bank4", a.Bank4);
			LoadArr(t, "lo0", a.Loadouts[0]); LoadArr(t, "lo1", a.Loadouts[1]); LoadArr(t, "lo2", a.Loadouts[2]); a.Loadout = t.ContainsKey("lo") ? Math.Clamp(t.GetInt("lo"), 0, 2) : 0;
			if (t.ContainsKey("demonHeart")) a.DemonHeart = t.GetBool("demonHeart");
			if (t.ContainsKey("acc7")) { try { a.Acc7 = ItemIO.Load(t.GetCompound("acc7")); } catch (Exception) { a.Acc7 = new Item(); } }
			a.SpawnX = t.ContainsKey("spX") ? t.GetInt("spX") : -1; a.SpawnY = t.ContainsKey("spY") ? t.GetInt("spY") : -1;
			if (t.ContainsKey("angler")) a.AnglerQuests = t.GetInt("angler");
			if (t.ContainsKey("tax")) a.TaxMoney = t.GetInt("tax");
			if (t.ContainsKey("ownCh")) { var l = t.GetList<int>("ownCh"); for (int i = 0; i + 1 < l.Count; i += 2) a.OwnChests.Add((l[i], l[i + 1])); }
			return a;
		}

		private static List<TagCompound> SaveArr(Item[] arr)
		{
			var l = new List<TagCompound>();
			for (int i = 0; i < arr.Length; i++) if (arr[i] != null && !arr[i].IsAir) l.Add(new TagCompound { ["s"] = i, ["it"] = ItemIO.Save(arr[i]) });
			return l;
		}

		private static void LoadArr(TagCompound t, string key, Item[] arr)
		{
			if (!t.ContainsKey(key)) return;
			foreach (var e in t.GetList<TagCompound>(key))
			{
				int s = e.GetInt("s");
				if (s < 0 || s >= arr.Length) continue;
				try { arr[s] = ItemIO.Load(e.GetCompound("it")); } catch (Exception) { arr[s] = new Item(); }
			}
			Fix(arr);
		}
	}
}
