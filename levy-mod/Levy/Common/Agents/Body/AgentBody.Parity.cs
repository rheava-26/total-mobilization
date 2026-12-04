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
