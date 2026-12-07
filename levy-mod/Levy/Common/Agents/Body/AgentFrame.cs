using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Link;
using Levy.Common.Owner;
using Levy.Common.Weapons;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// Runs vanilla player code for an agent body: an owner frame (<see cref="SoldierOwner.Enter"/>: the dummy stands in its own slot as "the local player") with the agent's inventory, banks and open chest
	/// lent to the dummy for the span of the call, the cursor and Player.tileTargetX/Y on the target. Everything is put back in a finally. What the call leaves behind is carried over to the body afterwards:
	/// new projectiles become the levy's (tagged and re-owned like every soldier shot, and marked as the agent's so its blasts may break blocks), buffs the dummy gave itself go on the body, and a teleport
	/// of the dummy (Magic Mirror, Recall) moves the body.
	/// </summary>
	public static class AgentFrame
	{
		public static long Frames, Refused;
		/// <summary>The levy id whose frame is open right now, or -1.</summary>
		public static int CurrentLevy = -1;
		private static readonly bool[] _was = new bool[Main.maxProjectiles];
		private static readonly int[] _ident = new int[Main.maxProjectiles];
		private static readonly bool[] _itemWas = new bool[Main.maxItems + 1];

		/// <summary>The dummy's item-use state that belongs to the agent's own hands (the combat AI drives the same dummy for its weapon between the agent's frames): swapped in for a frame, swapped out after.</summary>
		public struct UseState
		{
			public int Anim, AnimMax, Time, TimeMax, Tool, Reuse; public bool Release, Channel;
			public static UseState Of(Player d) => new UseState { Anim = d.itemAnimation, AnimMax = d.itemAnimationMax, Time = d.itemTime, TimeMax = d.itemTimeMax, Tool = d.toolTime, Reuse = d.reuseDelay, Release = d.releaseUseItem, Channel = d.channel };
			public void To(Player d) { d.itemAnimation = Anim; d.itemAnimationMax = AnimMax; d.itemTime = Time; d.itemTimeMax = TimeMax; d.toolTime = Tool; d.reuseDelay = Reuse; d.releaseUseItem = Release; d.channel = Channel; }
			public static UseState Fresh => new UseState { Release = true };
		}

		public struct Outcome { public bool Ok; public List<Projectile> NewShots; public Vector2 DummyMoved; public bool Teleported; }

		/// <summary>Runs <paramref name="fn"/> with the dummy lent the agent's inventory. <paramref name="aimWorld"/>: the cursor (null: the body's centre); <paramref name="tile"/>: Player.tileTargetX/Y (null: from the cursor).</summary>
		public static Outcome Run(AgentBody b, Vector2? aimWorld, Point? tile, int selected, Action<Player> fn)
		{
			var res = new Outcome();
			SoldierNPC n = b.Npc; AgentInventory inv = b.Inv;
			if (n == null || inv == null || n.Dummy == null) return res;
			Vector2 aim = aimWorld ?? (tile.HasValue ? new Vector2(tile.Value.X * 16 + 8, tile.Value.Y * 16 + 8) : n.NPC.Center);
			for (int i = 0; i < Main.maxProjectiles; i++) { _was[i] = Main.projectile[i].active; _ident[i] = Main.projectile[i].identity; }
			for (int i = 0; i < Main.maxItems; i++) _itemWas[i] = Main.item[i].active;
			int buffCount = 0; int[] buffs = null;
			Player d = n.Dummy;
			Vector2 before = Vector2.Zero;
			using (var f = SoldierOwner.Enter(n, new OwnerFrameOptions { Aim = aim, FullSync = false }))
			{
				if (!f.Ok) { Refused++; return res; }
				Frames++; int prevLevy = CurrentLevy; CurrentLevy = b.LevyId;
				Item[] savedInv = d.inventory; int savedSel = d.selectedItem, savedChest = d.chest;
				Item[] b1 = d.bank.item, b2 = d.bank2.item, b3 = d.bank3.item, b4 = d.bank4.item;
				int ttx = Player.tileTargetX, tty = Player.tileTargetY;
				int[] savedBuffType = (int[])d.buffType.Clone(); int[] savedBuffTime = (int[])d.buffTime.Clone();
				var view = Main.GameViewMatrix;
				var human = AgentSp.BeginIsolate(); // single player: the human's mouse buttons and cursor item read as untouched while the body uses its item (put back in the finally)
				UseState combat = UseState.Of(d); // vanilla's use code reads Main.GameViewMatrix.Zoom for every item (ItemCheck_PlayInstruments); a dedicated server has none
				try
				{
					if (view == null) Main.GameViewMatrix = new Terraria.Graphics.SpriteViewMatrix(null);
					b.Hands.To(d);
					d.inventory = inv.Inventory; d.selectedItem = Math.Clamp(selected, 0, 57);
					d.chest = b.OpenChestIndex; d.bank.item = inv.Bank; d.bank2.item = inv.Bank2; d.bank3.item = inv.Bank3; d.bank4.item = inv.Bank4;
					d.noItems = false; d.mouseInterface = false; d.noBuilding = false;
					if (tile.HasValue) { Player.tileTargetX = tile.Value.X; Player.tileTargetY = tile.Value.Y; }
					else { Player.tileTargetX = (int)(aim.X / 16f); Player.tileTargetY = (int)(aim.Y / 16f); }
					d.direction = aim.X >= n.NPC.Center.X ? 1 : -1;
					for (int i = 0; i < d.buffType.Length; i++) { d.buffType[i] = 0; d.buffTime[i] = 0; }
					before = d.position;
					d.extraAccessory = inv.DemonHeart; // a Demon Heart used in this frame sets it (vanilla ItemCheck); kept on the record (Parity/BodySlots.cs)
					fn(d);
					if (d.extraAccessory) inv.DemonHeart = true;
					b.Hands = UseState.Of(d);
					res.DummyMoved = d.position;
					// buffs the use gave the dummy (a potion's, a food's, a flask's): carried to the body afterwards
					for (int i = 0; i < d.buffType.Length; i++) if (d.buffType[i] > 0 && d.buffTime[i] > 0) { buffs ??= new int[d.buffType.Length * 2]; buffs[buffCount * 2] = d.buffType[i]; buffs[buffCount * 2 + 1] = d.buffTime[i]; buffCount++; }
					res.Ok = true;
				}
				finally
				{
					CurrentLevy = prevLevy;
					AgentSp.EndIsolate(human);
					if (view == null) Main.GameViewMatrix = null;
					d.extraAccessory = false;
					combat.To(d);
					d.inventory = savedInv; d.selectedItem = savedSel; d.chest = savedChest;
					d.bank.item = b1; d.bank2.item = b2; d.bank3.item = b3; d.bank4.item = b4;
					Player.tileTargetX = ttx; Player.tileTargetY = tty;
					Array.Copy(savedBuffType, d.buffType, savedBuffType.Length); Array.Copy(savedBuffTime, d.buffTime, savedBuffTime.Length);
					AgentInventory.Fix(inv.Inventory);
				}
			}
			// after the frame: the shots it made are the levy's
			res.NewShots = new List<Projectile>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (!p.active || (_was[i] && _ident[i] == p.identity)) continue;
				res.NewShots.Add(p);
				if (p.bobber) { AgentFishing.Adopt(b, p); continue; } // a fishing line stays the body's own (its owner slot is the body's)
				try { WeaponUse.TagSoldierProjectile(n, p, p.DamageType); } catch (Exception) { }
				if (p.TryGetGlobalProjectile(out AgentShotTag tag)) tag.AgentLevyId = b.LevyId;
			}
			// world items the use made (a bag's or crate's contents, a broken pot's): the user's to pick up first, as vanilla reserves them for the player who opened them
			for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active && !_itemWas[i]) AgentBodySystem.ReservedFor[i] = (b.LevyId, Main.GameUpdateCount + 180u);
			for (int k = 0; k < buffCount; k++) { int t = buffs[k * 2], time = buffs[k * 2 + 1]; if (t > 0 && t != BuffID.PotionSickness) { n.NPC.AddBuff(t, time); n.StatsDirty = true; } }
			if (res.Ok && Vector2.DistanceSquared(res.DummyMoved, before) > 48f * 48f) { res.Teleported = true; n.AgentTeleport(res.DummyMoved + new Vector2(n.NPC.width / 2f, n.NPC.height)); }
			return res;
		}
	}
}
