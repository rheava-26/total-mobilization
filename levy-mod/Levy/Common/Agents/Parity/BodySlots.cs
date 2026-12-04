using Terraria;
using Levy.Common.Agents.Body;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// BODY ACCESSORY SLOTS (G8): an agent body wears the accessory slots a player has, not its grade's. Mirrors <c>Player.IsItemSlotUnlockedAndUsable</c> (decompiled from the tML 2026.08 Terraria.dll):
	/// five slots always (armor[3..7]); slot 8, the Demon Heart's, only when the character has used a Demon Heart (<c>extraAccessory</c>, item 3335, which only works while <c>Main.expertMode</c>); slot 9 only in Master Mode
	/// (<c>Main.masterMode</c>, no item needed). So: Classic 5, Expert 5 (6 after a Demon Heart), Master 6 (7 after a Demon Heart).
	/// A levy's gear holds six accessories (SoldierGear.AccessorySlots), so the seventh lives on the agent's own inventory (<see cref="AgentInventory.Acc7"/>) and is applied beside the sixth (SoldierNPC.ApplyExtraAccessories).
	/// The Demon Heart is used through the body's UseItem (vanilla ItemCheck on the dummy sets <c>extraAccessory</c>); AgentFrame writes the flag onto <see cref="AgentInventory.DemonHeart"/> so it is kept and saved.
	/// Normal levies keep their grade's slots (that would be a balance change).
	/// </summary>
	public static class BodySlots
	{
		/// <summary>The player's accessory slot count for this agent record in this world.</summary>
		public static int PlayerSlots(SoldierRecord r)
		{
			int n = 5;
			if (r?.Agent != null && r.Agent.DemonHeart && Main.expertMode) n++; // slot 8
			if (Main.masterMode) n++;                                              // slot 9
			return n;
		}

		/// <summary>The agent has a seventh accessory slot (Master Mode and a used Demon Heart).</summary>
		public static bool HasSeventh(SoldierRecord r) => BodyParity.On(r) && PlayerSlots(r) > SoldierGear.AccessorySlots;
	}
}

namespace Levy.Content.NPCs
{
	public partial class SoldierNPC
	{
		/// <summary>The agent's seventh accessory, applied the way ApplyExtraAccessories applies the sixth (prefix, armor and equip effects of an unlocked slot).</summary>
		private void ParityExtraAccessory(Player d)
		{
			if (!ParityOn || !global::Levy.Common.Agents.Parity.BodySlots.HasSeventh(Record)) return;
			Item it = Record.Agent?.Acc7;
			if (it == null || it.IsAir || !it.accessory || (it.expertOnly && !Main.expertMode)) return;
			d.GrantPrefixBenefits(it);
			d.GrantArmorBenefits(it);
			d.ApplyEquipFunctional(it, false);
		}
	}
}
