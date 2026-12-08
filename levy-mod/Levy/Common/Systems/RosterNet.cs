using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader.IO;
using Levy.Common.Net;
using Levy.Common.Soldiers;
using Levy.Common.Util;
using Levy.Content.NPCs;
using Levy.Content.TileEntities;

namespace Levy.Common.Systems
{
	/// <summary>
	/// Packet handlers for the roster (registered from RosterSystem.Load). Payload layouts follow LevyPackets exactly.
	/// Every client→server handler reads its whole payload first, then validates the sender: the sender must be the
	/// record's commander (any player may enlist). RosterSnapshot is the only server→client packet handled here.
	/// </summary>
	internal static class RosterNet
	{
		public static void Register()
		{
			LevyPackets.Register(LevyPacket.Enlist, OnEnlist);
			LevyPackets.Register(LevyPacket.Discharge, OnDischarge);
			LevyPackets.Register(LevyPacket.Promote, OnPromote);
			LevyPackets.Register(LevyPacket.Demote, OnDemote);
			LevyPackets.Register(LevyPacket.Reserve, OnReserve);
			LevyPackets.Register(LevyPacket.ActiveArmy, OnActiveArmy);
			LevyPackets.Register(LevyPacket.Order, OnOrder);
			LevyPackets.Register(LevyPacket.HoldFire, OnHoldFire);
			LevyPackets.Register(LevyPacket.SpreadOut, OnSpreadOut);
			LevyPackets.Register(LevyPacket.FocusTarget, OnFocusTarget);
			LevyPackets.Register(LevyPacket.FocusAttack, OnFocusAttack);
			LevyPackets.Register(LevyPacket.ArmoryReforge, OnArmoryReforge);
			LevyPackets.Register(LevyPacket.Rally, OnRally);
			LevyPackets.Register(LevyPacket.Rearm, OnRearm);
			LevyPackets.Register(LevyPacket.ResetLoadouts, OnResetLoadouts);
			LevyPackets.Register(LevyPacket.StripKit, OnStripKit);
			LevyPackets.Register(LevyPacket.Deposit, OnDeposit);
			LevyPackets.Register(LevyPacket.Withdraw, OnWithdraw);
			LevyPackets.Register(LevyPacket.HandAmmo, OnHandAmmo);
			LevyPackets.Register(LevyPacket.AssignPatrol, OnAssignPatrol);
			LevyPackets.Register(LevyPacket.FeedCrystal, OnFeedCrystal);
			LevyPackets.Register(LevyPacket.SetRebase, OnSetRebase);
			LevyPackets.Register(LevyPacket.SoldierGearSet, OnSoldierGearSet);
			LevyPackets.Register(LevyPacket.SoldierDyeSet, OnSoldierDyeSet);
			LevyPackets.Register(LevyPacket.TalkCall, OnTalkCall);
			LevyPackets.Register(LevyPacket.RosterSnapshot, OnRosterSnapshot);
			LevyPackets.Register(LevyPacket.MutinyRob, MutinySystem.OnRobPacket);
		}

		private static RosterSystem Roster => RosterSystem.Instance;

		private static Player Sender(int whoAmI) => whoAmI >= 0 && whoAmI < Main.maxPlayers && Main.player[whoAmI].active ? Main.player[whoAmI] : null;

		/// <summary>The record if the sender commands it (server), else null.</summary>
		private static SoldierRecord Owned(int soldierId, Player sender)
		{
			if (sender == null) return null;
			var rec = Roster.FindById(soldierId);
			return rec != null && rec.CommanderName == sender.name ? rec : null;
		}

		/// <summary>An agent levy (agent mode on, record flagged): its gear is its own and it walks only by its agent, so a human's gear swap, dye swap, handed ammo or call-over is refused for it. Always false for an ordinary levy.</summary>
		private static bool AgentOwnsBody(SoldierRecord rec) => rec != null && rec.AgentMode && global::Levy.Common.Agents.Body.AgentSwitch.Master;

		private static void OnEnlist(BinaryReader r, int whoAmI)
		{
			int barracksId = r.ReadInt32(); byte grade = r.ReadByte();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender == null || grade >= LevyConstants.GradeCpCost.Length) return;
			Roster.Enlist(SettlementSystem.Instance.GetBarracks(barracksId), sender, (Grade)grade);
		}

		private static void OnDischarge(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32();
			if (!LevyUtil.IsServer) return;
			var rec = Owned(soldierId, Sender(whoAmI));
			if (rec != null) Roster.Discharge(rec);
		}

		private static void OnPromote(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32(); byte grade = r.ReadByte();
			if (!LevyUtil.IsServer) return;
			var rec = Owned(soldierId, Sender(whoAmI));
			if (rec != null && grade < LevyConstants.GradeCpCost.Length) Roster.Promote(rec, (Grade)grade);
		}

		/// <summary>Server: lower a soldier to the named grade. Payload: int soldierId, byte grade. The system ignores a grade that is not below the soldier's current one.</summary>
		private static void OnDemote(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32(); byte grade = r.ReadByte();
			if (!LevyUtil.IsServer) return;
			var rec = Owned(soldierId, Sender(whoAmI));
			if (rec != null && grade < LevyConstants.GradeCpCost.Length) Roster.Demote(rec, (Grade)grade);
		}

		/// <summary>Server: take a soldier off active duty (true) or recall him (false). Payload: int soldierId, bool toReserve. The packet names the wanted state, so a repeat changes nothing.</summary>
		private static void OnReserve(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32(); bool toReserve = r.ReadBoolean();
			if (!LevyUtil.IsServer) return;
			if (soldierId == -1) { Roster.SetReserveAll(Sender(whoAmI), toReserve); return; } // every Regular of the sender at once
			var rec = Owned(soldierId, Sender(whoAmI));
			if (rec == null) return;
			if (toReserve) Roster.Demobilize(rec); else Roster.Remobilize(rec);
		}

		/// <summary>The sender's active army size (his own setting, sent when he enters the world and whenever he changes it). bool: say it in chat.</summary>
		private static void OnActiveArmy(BinaryReader r, int whoAmI)
		{
			int size = r.ReadInt32(); bool announce = r.ReadBoolean();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender == null || string.IsNullOrEmpty(sender.name)) return;
			Roster.SetArmyCap(sender.name, size, announce);
		}

		private static void OnOrder(BinaryReader r, int whoAmI)
		{
			byte order = r.ReadByte(); bool atBarracks = r.ReadBoolean();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender == null || (order > (byte)SoldierOrder.FreeRein && order != (byte)SoldierOrder.HoldBanners && order != (byte)SoldierOrder.Regroup)) return;
			Roster.IssueOrder(sender, (SoldierOrder)order, atBarracks);
		}

		private static void OnHoldFire(BinaryReader r, int whoAmI)
		{
			bool atBarracks = r.ReadBoolean();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender != null) Roster.ToggleHoldFire(sender, atBarracks);
		}

		private static void OnSpreadOut(BinaryReader r, int whoAmI)
		{
			bool atBarracks = r.ReadBoolean();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender != null) Roster.ToggleSpreadOut(sender, atBarracks);
		}

		private static void OnFocusTarget(BinaryReader r, int whoAmI)
		{
			int npcId = r.ReadInt32();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender != null) Roster.SetFocusTarget(sender, npcId);
		}

		private static void OnFocusAttack(BinaryReader r, int whoAmI)
		{
			bool set = r.ReadBoolean();
			float x = r.ReadSingle(), y = r.ReadSingle();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender != null) Roster.SetFocusAttack(sender, set, new Microsoft.Xna.Framework.Vector2(x, y));
		}

		private static void OnRally(BinaryReader r, int whoAmI)
		{
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender != null) Roster.Rally(sender);
		}

		/// <summary>Server: a client asked for the armory's weapons to be reforged up to a floor. Payload: int armoryId, byte floorIndex. The linked barracks treasury pays per roll.</summary>
		private static void OnArmoryReforge(BinaryReader r, int whoAmI)
		{
			int armoryId = r.ReadInt32(); byte floor = r.ReadByte();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender == null) return;
			if (!TileEntity.ByID.TryGetValue(armoryId, out var te) || te is not ArmoryTE armory) return;
			if (!LevyUtil.WithinTiles(sender.Center, armory.Center, LevyConstants.UI.ArmoryEditRangeTiles)) return;
			var payer = armory.LinkedBarracks();
			var result = armory.ReforgeToFloor(payer, floor);
			if (result.Rolls > 0)
			{
				armory.Sync();
				RosterSystem.SyncBarracks(payer);
			}
			ArmoryTE.ReportReforge(sender, result);
		}

		private static void OnRearm(BinaryReader r, int whoAmI)
		{
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender != null) Roster.Rearm(sender);
		}

		private static void OnStripKit(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32(); bool issue = r.ReadBoolean();
			if (!LevyUtil.IsServer) return;
			var rec = Owned(soldierId, Sender(whoAmI));
			if (rec != null) Roster.SetKit(rec, issue);
		}

		private static void OnResetLoadouts(BinaryReader r, int whoAmI)
		{
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender != null) Roster.ResetLoadouts(sender);
		}

		/// <summary>The client already removed the coins from its own inventory; the server only credits the treasury.</summary>
		private static void OnDeposit(BinaryReader r, int whoAmI)
		{
			int barracksId = r.ReadInt32(); long copper = r.ReadInt64();
			if (!LevyUtil.IsServer || Sender(whoAmI) == null || copper <= 0) return;
			var te = SettlementSystem.Instance.GetBarracks(barracksId);
			if (te == null) return;
			te.Treasury += copper;
			RosterSystem.SyncBarracks(te);
		}

		private static void OnWithdraw(BinaryReader r, int whoAmI)
		{
			int barracksId = r.ReadInt32(); long copper = r.ReadInt64();
			if (!LevyUtil.IsServer || copper <= 0) return;
			var sender = Sender(whoAmI);
			if (sender == null) return;
			if (!Roster.Withdraw(sender, SettlementSystem.Instance.GetBarracks(barracksId), copper)) RosterSystem.SendToPlayer(sender, LevyUtil.T("UI.NotEnoughMoney"));
		}

		/// <summary>Moves the ammo stack from the sender's inventory slot into the soldier's pouch, then re-syncs that slot to everyone.</summary>
		private static void OnHandAmmo(BinaryReader r, int whoAmI)
		{
			int npcIndex = r.ReadInt32(); int type = r.ReadInt32(); int count = r.ReadInt32();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender == null || npcIndex < 0 || npcIndex >= Main.maxNPCs || type <= 0 || count <= 0) return;
			var npc = Main.npc[npcIndex];
			if (!npc.active || npc.ModNPC is not SoldierNPC body || body.Record == null) return;
			if (AgentOwnsBody(body.Record)) { sender.QuickSpawnItem(sender.GetSource_Misc("Levy:HandAmmo"), type, count); return; } // the client already consumed the stack: an agent levy takes no ammo into a Levy pouch, so it goes back
			// the client already consumed the stack; add what fits and hand any overflow back to the sender
			int left = body.GiveAmmo(type, count);
			if (left > 0) sender.QuickSpawnItem(sender.GetSource_Misc("Levy:HandAmmo"), type, left);
		}

		private static void OnAssignPatrol(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32(); short ax = r.ReadInt16(), ay = r.ReadInt16(), bx = r.ReadInt16(), by = r.ReadInt16();
			if (!LevyUtil.IsServer) return;
			var rec = Owned(soldierId, Sender(whoAmI));
			if (rec != null) Roster.AssignPatrol(rec, new Point16(ax, ay), new Point16(bx, by));
		}

		/// <summary>The client already consumed one item; if the soldier cannot use it the server hands it back.</summary>
		private static void OnFeedCrystal(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32(); int itemType = r.ReadInt32();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			var rec = Owned(soldierId, sender);
			if (rec == null || itemType <= 0) return;
			if (Roster.FeedCrystal(rec, itemType)) return;
			if (itemType == ItemID.LifeCrystal || itemType == ItemID.LifeFruit || itemType == ItemID.ManaCrystal)
			{
				sender.QuickSpawnItem(sender.GetSource_Misc("Levy:CrystalRefused"), itemType, 1);
				RosterSystem.SendToPlayer(sender, LevyUtil.T("Roster.CrystalRefused", rec.Name));
			}
		}

		private static void OnSetRebase(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32(); int barracksId = r.ReadInt32();
			if (!LevyUtil.IsServer) return;
			var rec = Owned(soldierId, Sender(whoAmI));
			if (rec != null) Roster.Rebase(rec, SettlementSystem.Instance.GetBarracks(barracksId));
		}

		/// <summary>
		/// Hand-equip from a client. The client already took the item out of its own hands, so anything the server refuses (not the
		/// commander, wrong slot, wrong kind of item) goes straight back to the sender rather than vanishing.
		/// </summary>
		private static void OnSoldierGearSet(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32(); byte slot = r.ReadByte();
			Item item = ItemIO.Receive(r, readStack: true);
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender == null) return;
			var rec = Owned(soldierId, sender);
			Item extra = null;
			bool ok = rec != null && !AgentOwnsBody(rec) && ApplyGearSlot(rec, slot, item, out extra);
			if (!ok) Return(sender, item);
			else Return(sender, extra);
		}

		/// <summary>Hand-placed vanity dye from a client. Same contract as <see cref="OnSoldierGearSet"/>: anything refused goes back to the sender.</summary>
		private static void OnSoldierDyeSet(BinaryReader r, int whoAmI)
		{
			SoldierGear.ReadDyePayload(r, out int soldierId, out int dyeSlot, out Item item);
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			if (sender == null) return;
			var rec = Owned(soldierId, sender);
			Item extra = null;
			bool ok = rec != null && !AgentOwnsBody(rec) && ApplyDyeSlot(rec, dyeSlot, item, out extra);
			if (!ok) Return(sender, item);
			else Return(sender, extra);
		}

		/// <summary>Puts a dye (or air) into a soldier's vanity slot and refreshes his body and the clients. Server and single player.</summary>
		internal static bool ApplyDyeSlot(SoldierRecord rec, int dyeSlot, Item item, out Item overflow)
		{
			overflow = null;
			if (rec == null || rec.Gear == null) return false;
			if (!rec.Gear.TrySetDye(dyeSlot, item, rec.AccessorySlots, out overflow)) return false;
			if (rec.HasBody && Main.npc[rec.BodyIndex].ModNPC is SoldierNPC body) body.NotifyGearChanged();
			if (LevyUtil.IsServer) Roster.SendRosterSnapshot();
			return true;
		}

		/// <summary>The commander wants a levy beside them: the body walks over (see SoldierNPC.ReceiveTalkCall).</summary>
		private static void OnTalkCall(BinaryReader r, int whoAmI)
		{
			int soldierId = r.ReadInt32();
			if (!LevyUtil.IsServer) return;
			var sender = Sender(whoAmI);
			var rec = Owned(soldierId, sender);
			if (rec != null && !AgentOwnsBody(rec) && rec.HasBody && Main.npc[rec.BodyIndex].ModNPC is SoldierNPC body) body.ReceiveTalkCall(sender.whoAmI);
		}

		private static void Return(Player sender, Item it)
		{
			if (sender == null || it == null || it.IsAir || it.stack <= 0) return;
			sender.QuickSpawnItem(sender.GetSource_Misc("Levy:GearRefused"), it, it.stack);
		}

		/// <summary>
		/// Puts <paramref name="item"/> (or air, to empty the slot) into one of a soldier's gear slots and locks the slot against
		/// auto-issue while it holds something. A placement also lets the Armory fill what is still empty (e.g. ammo for a new bow).
		/// Used by the server handler and by single-player UIActions. <paramref name="overflow"/> is ammo above the pouch limit.
		/// </summary>
		internal static bool ApplyGearSlot(SoldierRecord rec, int slot, Item item, out Item overflow)
		{
			overflow = null;
			if (rec == null || rec.Gear == null) return false;
			if (!rec.Gear.TrySet(slot, item, rec.AccessorySlots, out overflow)) return false;
			if (!rec.Gear.Get(slot).IsAir && !rec.Reserve) // a soldier in reserve keeps exactly what he was given: he draws nothing more from the racks
			{
				var home = SettlementSystem.Instance.GetBarracks(rec.HomeBarracksId);
				var armory = home == null ? null : SettlementSystem.Instance.LinkedArmory(home);
				armory?.IssueGear(rec);
			}
			if (rec.HasBody && Main.npc[rec.BodyIndex].ModNPC is SoldierNPC body) body.NotifyGearChanged();
			if (LevyUtil.IsServer) Roster.SendRosterSnapshot();
			return true;
		}

		private static void OnRosterSnapshot(BinaryReader r, int whoAmI)
		{
			if (!LevyUtil.IsClient) return;
			Roster.ReadRoster(r);
		}
	}
}
