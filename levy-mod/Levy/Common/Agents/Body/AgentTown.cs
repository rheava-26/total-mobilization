using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.Localization;
using Levy.Common.Systems;

namespace Levy.Common.Agents.Body
{
	/// <summary>Town services a player gets by talking to a town NPC, as body actions: the Angler's quest, the Tax Collector's money, a room for an NPC, the Party Center and the Guide's recipe help.</summary>
	internal static class AgentTown
	{
		public static long QuestsDone, TaxPaid, Rooms, Parties;
		public const double TaxEveryTicks = 3600; // vanilla's own interval (Player.taxTimer): a tax round a minute

		/// <summary>Taxes accrue per body: vanilla accrues them on a player's own Update, which a dedicated server never runs for a levy.</summary>
		public static void AccrueTaxes(AgentBody b)
		{
			var inv = b.Inv; var n = b.Npc; if (inv == null || n?.Dummy == null || !NPC.taxCollector) return;
			inv.TaxTimer += 1.0;
			if (inv.TaxTimer < TaxEveryTicks) return;
			inv.TaxTimer = 0.0;
			Player d = n.Dummy; int keep = d.taxMoney;
			try { d.taxMoney = inv.TaxMoney; d.CollectTaxes(); inv.TaxMoney = d.taxMoney; } finally { d.taxMoney = keep; }
		}

		public static string Coins(long copper) => $"{copper / 1000000} platinum {copper / 10000 % 100} gold {copper / 100 % 100} silver {copper % 100} copper".Replace("0 platinum ", "").Replace(" 0 gold", "").Replace(" 0 silver", "");

		public static NPC Find(int idx, int type, string who, out string why)
		{
			why = null;
			if (idx < 0 || idx >= Main.maxNPCs || !Main.npc[idx].active) { why = "no NPC at index " + idx; return null; }
			var n = Main.npc[idx];
			if (n.type != type) { why = $"{n.GivenOrTypeName} is not the {who}"; return null; }
			return n;
		}
	}

	/// <summary>The Angler: reads today's quest, or turns the quest fish in for vanilla's reward (<c>Player.GetAnglerReward</c>).</summary>
	internal sealed class AnglerAction : AgentAction
	{
		private readonly int _npc;
		public AnglerAction(int npc) { _npc = npc; }
		public override string Name => "angler_quest";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			var t = AgentTown.Find(_npc, NPCID.Angler, "Angler", out string why); if (t == null) return Fail(why);
			if (!WalkToNpcAction.Near(b.Npc, t)) return Fail("too far from the Angler to talk");
			if (Main.anglerQuest < 0 || Main.anglerQuest >= Main.anglerQuestItemNetIDs.Length) return Fail("the Angler has no quest today yet");
			int fish = Main.anglerQuestItemNetIDs[Main.anglerQuest];
			string name = AgentWorld.ItemName(fish);
			string me = b.Rec?.Name ?? "";
			if (Main.anglerWhoFinishedToday.Contains(me)) return Fail($"already turned in a quest fish today (one a day); today's was the {name}");
			var inv = b.Inv; bool has = false;
			for (int i = 0; i < AgentInventory.CursorSlot; i++) if (!inv.Inventory[i].IsAir && inv.Inventory[i].type == fish) has = true;
			if (!has) return Ok($"today's quest: bring the {name} ({Lang.AnglerQuestChat(false)}); fish for it and ask again. {inv.AnglerQuests} quest(s) done so far");
			Item before = null; var snap = AgentFishing.Snapshot(inv); bool done = false;
			var o = AgentFrame.Run(b, null, null, 0, d =>
			{
				int slot = d.FindItem(fish); if (slot < 0) return;
				d.inventory[slot].stack--; if (d.inventory[slot].stack <= 0) d.inventory[slot] = new Item();
				d.anglerQuestsFinished = inv.AnglerQuests; d.anglerQuestsFinished++;
				d.GetAnglerReward(t, fish);
				inv.AnglerQuests = d.anglerQuestsFinished; done = true;
			});
			if (!o.Ok) return Fail("the body's hands are busy; try again");
			if (!done) return Fail("the quest fish left the bag");
			Main.anglerQuestFinished = true; Main.anglerWhoFinishedToday.Add(me);
			AgentTown.QuestsDone++;
			string got = AgentFishing.Gained(snap, AgentFishing.Snapshot(inv), out _, out _);
			return Ok($"turned in the {name}; quest {inv.AnglerQuests} done; rewarded: {got}");
		}
	}

	/// <summary>The Tax Collector pays out what has accrued to this body (vanilla's amount: 50 copper per housed NPC a minute, up to 25 gold).</summary>
	internal sealed class TaxAction : AgentAction
	{
		private readonly int _npc;
		public TaxAction(int npc) { _npc = npc; }
		public override string Name => "collect_taxes";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			var t = AgentTown.Find(_npc, NPCID.TaxCollector, "Tax Collector", out string why); if (t == null) return Fail(why);
			if (!WalkToNpcAction.Near(b.Npc, t)) return Fail("too far from the Tax Collector to talk");
			var inv = b.Inv; int owed = inv.TaxMoney;
			if (owed <= 0) return Fail("no taxes collected for you yet (they accrue each minute while the Tax Collector lives, 50 copper per housed town NPC, up to 25 gold)");
			long v = owed;
			foreach (var (type, unit) in new[] { (ItemID.PlatinumCoin, 1000000L), (ItemID.GoldCoin, 10000L), (ItemID.SilverCoin, 100L), (ItemID.CopperCoin, 1L) })
			{
				long c = v / unit; v %= unit;
				while (c > 0) { var it = new Item(); it.SetDefaults(type); it.stack = (int)Math.Min(c, 999); c -= it.stack; var left = inv.AddToBag(it); if (!left.IsAir) { Item.NewItem(new Terraria.DataStructures.EntitySource_Gift(t), b.Npc.NPC.getRect(), left); } }
			}
			inv.TaxMoney = 0; AgentTown.TaxPaid += owed;
			return Ok("collected " + AgentTown.Coins(owed) + " in taxes");
		}
	}

	/// <summary>Moves a town NPC into the room around a tile: the housing menu's assignment (<c>WorldGen.MoveRoom</c>), after the housing check names what is wrong.</summary>
	internal sealed class AssignRoomAction : AgentAction
	{
		private static void NetMessageHome(NPC n) { if (Main.netMode == NetmodeID.Server) NetMessage.SendData(60, -1, -1, null, n.whoAmI, n.homeTileX, n.homeTileY, n.homeless ? 1f : 0f); }
		private readonly int _npc; private readonly Point _t;
		public AssignRoomAction(int npc, Point t) { _npc = npc; _t = t; }
		public override string Name => "assign_room";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			if (_npc < 0 || _npc >= Main.maxNPCs || !Main.npc[_npc].active) return Fail("no NPC at index " + _npc);
			var n = Main.npc[_npc];
			if (!n.townNPC || n.type == NPCID.SkeletonMerchant) return Fail(n.GivenOrTypeName + " is not a town NPC that takes a room");
			var q = HousingAction.Query(_t); if (!q.Ok) return Fail($"cannot house {n.GivenOrTypeName} there: " + q.Reason);
			if (!WorldGen.RoomNeeds(n.type)) return Fail($"{n.GivenOrTypeName} needs more in a room than this one has");
			WorldGen.moveRoom(_t.X, _t.Y, _npc); // vanilla's own assignment (what the housing menu sends)
			if (n.homeless)
			{
				// moveRoom answers nothing on a dedicated server for a body that is not a client: set the home the way it ends, on the room's floor under the tile
				int fy = _t.Y; while (fy < _t.Y + 30 && !(Main.tile[_t.X, fy + 1].HasTile && Main.tileSolid[Main.tile[_t.X, fy + 1].TileType])) fy++;
				n.homeless = false; n.homeTileX = _t.X; n.homeTileY = fy; n.netUpdate = true;
				NetMessageHome(n);
			}
			AgentTown.Rooms++;
			return Ok($"{n.GivenOrTypeName} now lives at ({n.homeTileX},{n.homeTileY})");
		}
	}

	/// <summary>The Party Center: right-click it for the world's manual party (vanilla's toggle), or again to end it.</summary>
	internal sealed class PartyAction : AgentAction
	{
		private Point _tile;
		public override string Name => "party";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public static Point? FindCenter(Point from)
		{
			Point? best = null; int bd = int.MaxValue;
			for (int x = Math.Max(10, from.X - 100); x < Math.Min(Main.maxTilesX - 10, from.X + 100); x++)
				for (int y = Math.Max(10, from.Y - 60); y < Math.Min(Main.maxTilesY - 10, from.Y + 60); y++)
				{
					var t = Main.tile[x, y]; if (!t.HasTile || t.TileType != TileID.PartyMonolith) continue;
					int d = Math.Abs(x - from.X) + Math.Abs(y - from.Y); if (d < bd) { bd = d; best = new Point(x, y); }
				}
			return best;
		}
		public override AgentActionResult Start(AgentBody b)
		{
			var c = FindCenter(b.FeetTile); if (c == null) return Fail("no Party Center within 100 tiles: the manual party is started at one (place one first)");
			_tile = c.Value; bool was = BirthdayParty.ManualParty;
			var o = AgentFrame.Run(b, null, _tile, 0, d => BirthdayParty.ToggleManualParty());
			// the toggle itself is vanilla's; the right-click's own checks (reach) are the walk's job
			if (BirthdayParty.ManualParty == was) return Fail("the party did not change state");
			AgentTown.Parties++;
			return Ok(BirthdayParty.ManualParty ? "a party is on" : "the party ended");
		}
	}

	/// <summary>The Guide's recipe help: the recipes that make an item and the ones that use it.</summary>
	internal sealed class GuideAction : AgentAction
	{
		private readonly int _type;
		public GuideAction(int t) { _type = t; }
		public override string Name => "guide_lookup";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			if (_type <= 0 || _type >= ItemLoader_Count) return Fail("no item type " + _type);
			string nm = AgentWorld.ItemName(_type);
			var makes = new List<string>(); var uses = new List<string>();
			for (int i = 0; i < Recipe.numRecipes; i++)
			{
				var r = Main.recipe[i]; if (r.createItem == null || r.createItem.IsAir) continue;
				string stations = r.requiredTile.Count == 0 ? "by hand" : "at " + string.Join(" + ", r.requiredTile.Select(t => TileName(t)));
				if (r.createItem.type == _type) makes.Add($"{(r.createItem.stack > 1 ? r.createItem.stack + " " : "")}{nm} from {string.Join(", ", r.requiredItem.Select(x => x.stack + " " + (x.IsAir ? "?" : x.Name)))} {stations}");
				else if (r.requiredItem.Any(x => !x.IsAir && x.type == _type) && uses.Count < 400) uses.Add(r.createItem.Name);
			}
			var useList = uses.Distinct().ToList();
			string s1 = makes.Count == 0 ? $"{nm} has no recipe (it is found, dropped, bought or fished)" : $"{nm} is made: " + string.Join(" | ", makes.Take(6)) + (makes.Count > 6 ? $" | and {makes.Count - 6} more" : "");
			string s2 = useList.Count == 0 ? "it is an ingredient of nothing" : $"it goes into {useList.Count} recipe(s): " + string.Join(", ", useList.Take(12)) + (useList.Count > 12 ? ", ..." : "");
			return Ok(s1 + "; " + s2);
		}
		private static int ItemLoader_Count => Terraria.ModLoader.ItemLoader.ItemCount;
		private static string TileName(int tileType) { for (int i = 1; i < Terraria.ModLoader.ItemLoader.ItemCount; i++) { var it = ContentSamplesItem(i); if (it != null && it.createTile == tileType) return it.Name; } return "tile " + tileType; }
		private static Item ContentSamplesItem(int i) => Terraria.ID.ContentSamples.ItemsByType.TryGetValue(i, out var it) ? it : null;
	}
}
