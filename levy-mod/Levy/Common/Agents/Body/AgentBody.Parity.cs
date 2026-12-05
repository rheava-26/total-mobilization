using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Targeting;
using Levy.Common.Util;

namespace Levy.Common.Agents.Body
{
	/// <summary>The parity actions (see <see cref="IAgentParity"/>): fishing, pylons, tactics and what follows. Each one starts through <c>Begin</c> like every body action.</summary>
	public sealed partial class AgentBody : IAgentParity
	{
		// ---- fishing ----
		public AgentActionResult Fish(Point? water = null, int catches = 1, int seconds = 120) => Begin(new FishAction("fish", water, catches, seconds));
		public AgentActionResult Cast(Point water) => Begin(new FishAction("cast", water, 1, 60));
		public AgentActionResult ReelIn() => Begin(new FishAction("reel", null, 1, 20));

		// ---- travel ----
		public AgentActionResult UsePylon(Point pylon)
		{
			var at = AgentPylons.At(pylon); if (at == null) return AgentActionResult.Fail($"no pylon at ({pylon.X},{pylon.Y}); pylon_list names them");
			var n = Npc; var near = n == null ? null : AgentPylons.Nearest(n.NPC.Center);
			if (near == null) return Begin(new PylonTeleportAction(pylon));
			return Begin(new SeqAction("use_pylon", new GoToAction(new Point(near.Value.PositionInTiles.X, near.Value.PositionInTiles.Y), 3), new PylonTeleportAction(pylon)));
		}
		public AgentActionResult PylonList() => Begin(new PylonListAction());

		// ---- trees and plants ----
		public AgentActionResult ShakeTree(Point tile)
		{
			if (!WorldGen.InWorld(tile.X, tile.Y, 10)) return AgentActionResult.Fail("the tile is outside the world");
			var t = Main.tile[tile.X, tile.Y];
			if (!t.HasTile || t.TileType != TileID.Trees) return AgentActionResult.Fail($"({tile.X},{tile.Y}) is not a tree trunk");
			return Begin(new SeqAction("shake_tree", new GoToAction(tile, 3), new ShakeAction(tile)));
		}
		public AgentActionResult CutPlant(Point tile)
		{
			if (!WorldGen.InWorld(tile.X, tile.Y, 10)) return AgentActionResult.Fail("the tile is outside the world");
			var t = Main.tile[tile.X, tile.Y];
			if (!t.HasTile || !Main.tileCut[t.TileType]) return AgentActionResult.Fail($"nothing cuttable at ({tile.X},{tile.Y})" + (t.HasTile ? $" (it is {AgentWorld.TileName(t.TileType)})" : ""));
			int slot = AgentFarm.CutTool(Bag); if (slot < 0) return AgentActionResult.Fail("no pickaxe or sword in the bag to cut with");
			return Begin(new SeqAction("cut_plant", new GoToAction(tile, Bag[slot].pick > 0 ? 3 : 1), new ToolUseAction(slot, AgentWire.Center(tile), 2), new VerifyAction("cut_plant", () => { bool gone = !Main.tile[tile.X, tile.Y].HasTile || !Main.tileCut[Main.tile[tile.X, tile.Y].TileType]; if (gone) AgentFarm.Cuts++; return gone ? AgentActionResult.Success($"cut the plant at ({tile.X},{tile.Y})") : AgentActionResult.Fail("it is still standing (the swing did not reach it)"); })));
		}
		public AgentActionResult Plant(Point tile, int seed = 0)
		{
			int slot = AgentFarm.SeedSlot(Bag, seed);
			if (slot < 0) return AgentActionResult.Fail(seed > 0 ? "that seed is not in the bag" : "no seed in the bag (an acorn or a herb's seeds)");
			return Place(tile, Bag[slot].type);
		}
		public AgentActionResult Harvest(Point tile)
		{
			if (!WorldGen.InWorld(tile.X, tile.Y, 10)) return AgentActionResult.Fail("the tile is outside the world");
			var t = Main.tile[tile.X, tile.Y];
			if (!t.HasTile || !AgentFarm.IsHerb(t.TileType)) return AgentActionResult.Fail($"no herb at ({tile.X},{tile.Y})" + (t.HasTile ? $" (it is {AgentWorld.TileName(t.TileType)})" : ""));
			if (t.TileType != TileID.BloomingHerbs) return AgentActionResult.Fail("that herb is " + AgentFarm.Stage(t.TileType) + ": harvest it when it is in bloom (cutting it now would give only seeds)");
			int slot = AgentFarm.CutTool(Bag); if (slot < 0) return AgentActionResult.Fail("no pickaxe or sword in the bag to cut with");
			var snap = AgentFishing.Snapshot(Inv);
			return Begin(new SeqAction("harvest", new GoToAction(tile, Bag[slot].pick > 0 ? 3 : 1), new ToolUseAction(slot, AgentWire.Center(tile), 2), new VerifyAction("harvest", () => { bool gone = !Main.tile[tile.X, tile.Y].HasTile || !AgentFarm.IsHerb(Main.tile[tile.X, tile.Y].TileType); if (gone) AgentFarm.Harvests++; return gone ? AgentActionResult.Success($"harvested the herb at ({tile.X},{tile.Y}); it drops into the bag as the body picks it up") : AgentActionResult.Fail("the herb is still standing (the swing did not reach it)"); })));
		}

		// ---- wire ----
		private AgentActionResult Wire(Point tile, int slot, string tool, int uses, string name, Func<AgentActionResult> verify)
		{
			if (!WorldGen.InWorld(tile.X, tile.Y, 5)) return AgentActionResult.Fail("the tile is outside the world");
			if (slot < 0) return AgentActionResult.Fail(tool);
			var parts = new System.Collections.Generic.List<AgentAction> { new GoToAction(tile, 3) };
			parts.Add(new ToolUseAction(slot, AgentWire.Center(tile), uses));
			parts.Add(new VerifyAction(name, verify));
			return Begin(new SeqAction(name, parts.ToArray()));
		}
		public AgentActionResult PlaceWire(Point tile, string color = "red")
		{
			color = (color ?? "red").Trim().ToLowerInvariant();
			int[] wrenches = color switch { "red" => new int[] { ItemID.Wrench, ItemID.MulticolorWrench }, "blue" => new int[] { ItemID.BlueWrench, ItemID.MulticolorWrench }, "green" => new int[] { ItemID.GreenWrench, ItemID.MulticolorWrench }, "yellow" => new int[] { ItemID.YellowWrench, ItemID.MulticolorWrench }, _ => null };
			if (wrenches == null) return AgentActionResult.Fail("color is red | blue | green | yellow");
			if (AgentWire.Slot(Bag, ItemID.Wire) < 0) return AgentActionResult.Fail("no Wire in the bag");
			if (WorldGen.InWorld(tile.X, tile.Y, 5) && AgentWire.Has(Main.tile[tile.X, tile.Y], color)) return AgentActionResult.Fail($"that tile already has {color} wire");
			int slot = AgentWire.Slot(Bag, wrenches);
			return Wire(tile, slot, $"no {(color == "red" ? "Wrench" : char.ToUpper(color[0]) + color.Substring(1) + " Wrench")} (or a Multicolor Wrench) in the bag", 1, "place_wire", () =>
			{
				bool ok = AgentWire.Has(Main.tile[tile.X, tile.Y], color); if (ok) AgentWire.Placed++;
				return ok ? AgentActionResult.Success($"{color} wire placed at ({tile.X},{tile.Y})") : AgentActionResult.Fail($"no {color} wire appeared at ({tile.X},{tile.Y}): the wrench did not place (out of reach, or the wrench is not set to {color})");
			});
		}
		public AgentActionResult CutWire(Point tile)
		{
			if (!WorldGen.InWorld(tile.X, tile.Y, 5)) return AgentActionResult.Fail("the tile is outside the world");
			if (AgentWire.Count(Main.tile[tile.X, tile.Y]) == 0) return AgentActionResult.Fail("there is no wire on that tile");
			int slot = AgentWire.Slot(Bag, ItemID.WireCutter, ItemID.MulticolorWrench);
			return Wire(tile, slot, "no Wire Cutter in the bag", 4, "cut_wire", () =>
			{
				int left = AgentWire.Count(Main.tile[tile.X, tile.Y]);
				if (left == 0) { AgentWire.Cut++; return AgentActionResult.Success($"cut the wire at ({tile.X},{tile.Y})"); }
				return AgentActionResult.Fail($"{left} wire(s) still on ({tile.X},{tile.Y}) after four cuts");
			});
		}
		public AgentActionResult Actuate(Point tile, bool put = true)
		{
			if (!WorldGen.InWorld(tile.X, tile.Y, 5)) return AgentActionResult.Fail("the tile is outside the world");
			var t = Main.tile[tile.X, tile.Y];
			if (!t.HasTile) return AgentActionResult.Fail("there is no block at that tile to hold an actuator");
			if (put)
			{
				if (t.HasActuator) return AgentActionResult.Fail("that block already has an actuator");
				return Wire(tile, AgentWire.Slot(Bag, ItemID.Actuator), "no Actuator in the bag", 1, "place_actuator", () =>
				{
					bool ok = Main.tile[tile.X, tile.Y].HasActuator; if (ok) AgentWire.Actuated++;
					return ok ? AgentActionResult.Success($"actuator placed on ({tile.X},{tile.Y})") : AgentActionResult.Fail("no actuator appeared (out of reach)");
				});
			}
			if (!t.HasActuator) return AgentActionResult.Fail("that block has no actuator");
			return Wire(tile, AgentWire.Slot(Bag, ItemID.WireCutter, ItemID.MulticolorWrench), "no Wire Cutter in the bag", 3, "remove_actuator", () =>
			{
				bool ok = !Main.tile[tile.X, tile.Y].HasActuator;
				return ok ? AgentActionResult.Success($"actuator taken off ({tile.X},{tile.Y})") : AgentActionResult.Fail("the actuator is still there (the cutter in vanilla removes wire first; cut the wire, then try again)");
			});
		}

		// ---- town ----
		public AgentActionResult AssignRoom(int npcIndex, Point tile) => Begin(new SeqAction("assign_room", new WalkToNpcAction(npcIndex), new AssignRoomAction(npcIndex, tile)));
		public AgentActionResult AnglerQuest(int npcIndex) => Begin(new SeqAction("angler_quest", new WalkToNpcAction(npcIndex), new AnglerAction(npcIndex)));
		public AgentActionResult CollectTaxes(int npcIndex) => Begin(new SeqAction("collect_taxes", new WalkToNpcAction(npcIndex), new TaxAction(npcIndex)));
		public AgentActionResult StartParty()
		{
			var c = PartyAction.FindCenter(FeetTile); if (c == null) return AgentActionResult.Fail("no Party Center within 100 tiles: the manual party is started at one (place one first)");
			return Begin(new SeqAction("party", new GoToAction(c.Value, 3), new PartyAction()));
		}
		public AgentActionResult GuideLookup(int itemType) => Begin(new GuideAction(itemType));

		// ---- combat tactics (instant: they only set what the combat AI reads) ----
		private AgentActionResult Tac(Func<Soldiers.SoldierRecord, string> f)
		{
			var r = Rec; if (r == null) return AgentActionResult.Fail("no levy with id " + LevyId);
			return AgentActionResult.Success(f(r));
		}

		public AgentActionResult KeepRange(float tiles)
		{
			if (tiles < 0f || float.IsNaN(tiles)) return AgentActionResult.Fail("range must be a number of tiles, 0 or more (or close | mid | far | default in the link)");
			return Tac(x => { x.TacKeepTiles = tiles; return tiles <= 0f ? "range back to the combat AI's own" : $"keeping about {tiles:0.#} tiles from enemies (never more than 95% of the weapon's reach)"; });
		}
		public AgentActionResult Kite(string direction)
		{
			string d = (direction ?? "away").Trim().ToLowerInvariant();
			int v = d switch { "west" or "left" => -1, "east" or "right" => 1, "away" or "default" or "" or "none" => 0, _ => 2 };
			if (v == 2) return AgentActionResult.Fail("direction is away | west | east");
			return Tac(x => { x.TacKiteDir = v; return v == 0 ? "kiting away from the enemy (default)" : "backing " + (v < 0 ? "west" : "east") + " when an enemy gets inside the kept range"; });
		}
		public AgentActionResult Focus(int npcIndex = -1, int npcType = 0)
		{
			if (npcIndex >= 0 && npcType != 0) return AgentActionResult.Fail("give an npc index or an npc type, not both");
			if (npcIndex >= 0)
			{
				if (npcIndex >= Main.maxNPCs || !Main.npc[npcIndex].active || Main.npc[npcIndex].life <= 0) return AgentActionResult.Fail($"npc {npcIndex} is not alive");
				if (!LevyUtil.IsHostileTarget(Main.npc[npcIndex])) return AgentActionResult.Fail($"npc {npcIndex} ({Main.npc[npcIndex].FullName}) is not an enemy");
			}
			if (npcType != 0 && (npcType < 0 || npcType >= NPCLoader.NPCCount)) return AgentActionResult.Fail("no npc type " + npcType);
			return Tac(x =>
			{
				x.TacFocusNpc = npcIndex >= 0 ? npcIndex : -1; x.TacFocusType = npcType;
				return npcIndex >= 0 ? $"focusing npc {npcIndex} ({Main.npc[npcIndex].FullName}) while it is in reach" : npcType != 0 ? $"focusing every {Lang.GetNPCNameValue(npcType)} in reach, nearest first" : "focus cleared";
			});
		}
		public AgentActionResult FightWith(int weaponSlot, int ammoSlot = -1)
		{
			if (weaponSlot < -1 || weaponSlot >= AgentInventory.CursorSlot || ammoSlot < -1 || ammoSlot >= AgentInventory.CursorSlot) return AgentActionResult.Fail("bag slots are 0..57 (or -1 to leave it)");
			if (weaponSlot < 0 && ammoSlot < 0) return AgentActionResult.Fail("give a weapon slot or an ammo slot");
			if (IsBusy) return AgentActionResult.Fail($"busy with {CurrentAction}; the weapon swap needs free hands");
			if (weaponSlot >= 0 && Bag[weaponSlot].IsAir) return AgentActionResult.Fail($"bag slot {weaponSlot} is empty");
			if (ammoSlot >= 0 && Bag[ammoSlot].IsAir) return AgentActionResult.Fail($"bag slot {ammoSlot} is empty");
			AgentAction a = weaponSlot >= 0 && ammoSlot >= 0 ? new SeqAction("fight_with", new EquipAction(weaponSlot, -1), new EquipAction(ammoSlot, -4)) : weaponSlot >= 0 ? new EquipAction(weaponSlot, -1) : new EquipAction(ammoSlot, -4);
			return Begin(a);
		}
	}
}

namespace Levy.Common.Agents.Body
{
	public sealed partial class AgentBody
	{
		// ---- gravity (Gravitation Potion / Gravity Globe): see Parity/BodyGravity.cs ----
		public AgentActionResult FlipGravity()
		{
			var n = Npc; if (n == null) return AgentActionResult.Fail("no body");
			return global::Levy.Common.Agents.Parity.BodyGravity.Flip(n);
		}
		public AgentActionResult WalkCeiling(int tileX) => Begin(new global::Levy.Common.Agents.Parity.CeilingWalkAction(tileX));
	}
}
