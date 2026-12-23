using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Movement;
using Levy.Common.Systems;
using Levy.Common.Weapons;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	// =============================================================================================== Use an item
	/// <summary>
	/// Uses an item from the bag. Most items go through vanilla's own Player.ItemCheck on the dummy (aimed at the target): thrown explosives, boss and event summons, weapons, wands, buckets, mirrors, a mod's
	/// UseItem. A few are the body's own because the body is an NPC: potions (heal, mana, buffs on the body), Life Crystals / Fruit / Mana Crystals (on the levy's record), the Wormhole Potion (to another agent
	/// body), and an item that cannot be used (useStyle 0: a Guide Voodoo Doll) is thrown toward the target as a world item, as a player drops it.
	/// </summary>
	internal sealed class UseItemAction : AgentAction
	{
		private readonly int _slot; private readonly Vector2? _target; private readonly int? _agent;
		private int _type, _ticks, _prevAnim, _uses; private bool _started; private string _name; private Vector2? _lead; private string _leadNote;
		public static long ItemChecks, ShotsMade, Opened;
		private static System.Reflection.MethodInfo _tryOpen;
		internal static readonly List<string> Trace = new();
		public UseItemAction(int slot, Vector2? target, int? agent) { _slot = slot; _target = target; _agent = agent; }
		public override string Name => "use_item";
		public override int MaxTicks => 60 * 10;

		public override AgentActionResult Start(AgentBody b)
		{
			if (_slot < 0 || _slot >= AgentInventory.CursorSlot) return Fail($"bag slot {_slot} does not exist (0..57)");
			Item it = b.Bag[_slot];
			if (it == null || it.IsAir) return Fail($"bag slot {_slot} is empty: look with what=inventory lists the slots and what is in them");
			_type = it.type; _name = it.Name;
			var n = b.Npc; var rec = b.Rec;
			if (!WorldAlter.AgentMayUse(rec, it)) return Fail("agent mode is off");
			// ---- the Wormhole Potion: to another agent body (vanilla: a teammate on the map) ----
			if (it.type == ItemID.WormholePotion)
			{
				if (!_agent.HasValue) return Fail("a Wormhole Potion needs targetAgentLevyId: the agent levy to teleport to");
				var other = AgentBodySystem.Controller(_agent.Value);
				if (!AgentSwitch.On(other.Rec)) return Fail($"levy {_agent.Value} is not an agent body (a wormhole goes to a teammate)");
				var on = other.Npc;
				if (on == null || !on.IsAlive) return Fail($"agent levy {_agent.Value} has no living body to teleport to");
				n.AgentTeleport(on.NPC.Bottom);
				Consume(b, _slot);
				return Ok($"drank a Wormhole Potion and teleported to agent levy {_agent.Value} at ({(int)(on.NPC.Center.X / 16)},{(int)(on.NPC.Center.Y / 16)})");
			}
			// ---- recall / mirrors: home (the bed spawn, else the barracks, else the world spawn: where the body respawns) ----
			var rk = Recall.Of(it);
			if (rk != Recall.Kind.None && (rk != Recall.Kind.Mod || RecallTimeOn))
			{
				// (agent) the use goes as a player's does (Player.ItemCheck_Inner): the body goes home at the item's own moment (a mirror half way through its 90 ticks, a Recall Potion 10 ticks into
				// its 30), and its hands stay busy to the end of the use; a cursed body cannot start it, and frozen, webbed or stoned ends it (LEVY_RECALLTIME; off: home at once on the press)
				if (RecallTimeOn && !_recallDue)
				{
					if (Recall.Cursed(n.NPC)) return Fail($"the body is cursed and can use no item, as a cursed player cannot: {_name} waits until the curse ends");
					_recallDue = true; _recallWait = Recall.TeleportTick(it, rk); _recallEnd = Math.Max(_recallWait, it.useAnimation); Progress = $"using {_name}"; return null;
				}
				Vector2 home; string where;
				if (rk == Recall.Kind.WorldSpawn) { where = $"the world spawn ({Main.spawnTileX},{Main.spawnTileY})"; home = new Vector2(Main.spawnTileX * 16 + 8, Main.spawnTileY * 16); }   // the Shellphone's spawn mode: Player.Shellphone_Spawn
				else home = HomeOf(b, out where);
				string pn = null;
				if (where.StartsWith("the world spawn") || where.StartsWith("its bed")) { home = AgentSafeRespawn.Adjust(rec, home, where.StartsWith("its bed") ? "bed" : "spawn", "Arrived"); pn = AgentSafeRespawn.TakeNote(rec.Id, out _); } // a recall or mirror lands as a respawn does: beside the spawn point, on safe floor
				n.AgentTeleport(home);
				bool used = it.consumable; try { if (used && n.Dummy != null) used = ItemLoader.ConsumeItem(it, n.Dummy); } catch (Exception) { }   // (vanilla: ItemLoader.ConsumeItem, then one off the stack)
				if (used) Consume(b, _slot);
				string msg = $"used {_name}: back at {where}" + (pn != null ? ". " + pn : "");
				if (RecallTimeOn && _recallAge < _recallEnd) { _recallHome = msg; return null; }   // the rest of the use: the hands are busy to its end
				return Ok(msg);
			}
			// ---- crystals and fruit: the levy's record (its HP and mana come from them) ----
			if (it.type == ItemID.LifeCrystal || it.type == ItemID.LifeFruit || it.type == ItemID.ManaCrystal)
			{
				string r = Crystal(b, it);
				if (r != null) return Fail(r);
				Consume(b, _slot);
				n.StatsDirty = true;
				return Ok($"used {_name}: {rec.MaxHp} max life, {rec.MaxMana} max mana");
			}
			// ---- potions and food: on the body ----
			bool drink = it.consumable && (it.healLife > 0 || it.healMana > 0 || (it.buffType > 0 && it.shoot <= ProjectileID.None && it.createTile < 0 && it.damage <= 0));
			if (drink)
			{
				string r = n.AgentDrink(it);
				if (r != null) return Fail(r);
				try { ItemLoader.OnConsumeItem(it, n.Dummy); } catch (Exception) { }
				Consume(b, _slot);
				return Ok($"used {_name}" + (it.buffType > 0 ? $": buff {Lang.GetBuffName(it.buffType)} on for {it.buffTime / 60} s" : "") + (it.healLife > 0 ? $": healed to {n.NPC.life}/{n.NPC.lifeMax}" : ""));
			}
			// ---- a container (boss bag, crate, goodie bag, present, a mod's right-click item): opened as a player's right-click in the inventory does; the loot lands at the body and is picked up ----
			if (ItemLoader.CanRightClick(it) && it.useStyle == ItemUseStyleID.None)
			{
				int before = b.Bag[_slot].stack;
				var o = AgentFrame.Run(b, null, null, _slot, d =>
				{
					Item held = d.inventory[_slot];
					_tryOpen ??= typeof(Terraria.UI.ItemSlot).GetMethod("TryOpenContainer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
					_tryOpen?.Invoke(null, new object[] { held, d });
					ItemLoader.RightClick(held, d);
				});
				if (!Main.dedServ) { try { Recipe.FindRecipes(); } catch (Exception) { } }
				if (!o.Ok) return Fail("the body's hands are busy (no free player slot); try again");
				Opened++;
				return Ok($"opened {_name}; its contents drop at the body and go into the bag");
			}
			// ---- an item that can't be used: thrown toward the target (the Guide Voodoo Doll into lava) ----
			if (it.useStyle == ItemUseStyleID.None)
			{
				if (!_target.HasValue) return Fail($"{_name} can't be used, only thrown: give a target point to throw it at");
				Throw(b, _slot, _target.Value);
				return Ok($"threw {_name} toward ({(int)(_target.Value.X / 16)},{(int)(_target.Value.Y / 16)})");
			}
			if (_target.HasValue && !FuseLead.Off && FuseLead.IsFused(it)) { NPC mover = null; float bd = 4f * 16f; for (int k = 0; k < Main.maxNPCs; k++) { NPC m = Main.npc[k]; if (!m.active || m.friendly || m.townNPC || m.lifeMax <= 5 || m.velocity.LengthSquared() < 0.25f) continue; float dd = Vector2.Distance(m.Center, _target.Value); if (dd < bd) { bd = dd; mover = m; } } if (mover != null) { _lead = FuseLead.Aim(n.NPC.Center, it, mover, out _leadNote); } } // a slow fuse thrown at a mover: aimed at where it will be when the fuse ends (G13)
			return null; // everything else: vanilla's own use, over ticks
		}

		/// <summary>Lab switch: LEVY_RECALLTIME=0 takes a body home at once when it uses a mirror or a Recall Potion (and leaves a mod's recall item to the plain item use).</summary>
		internal static readonly bool RecallTimeOn = Environment.GetEnvironmentVariable("LEVY_RECALLTIME") != "0";
		private bool _recallDue; private int _recallWait, _recallAge, _recallEnd; private string _recallHome;

		public override AgentActionResult Tick(AgentBody b)
		{
			Item it = b.Bag[_slot];
			if (_recallDue)
			{
				b.Still = true; b.Goal = null;
				++_recallAge;
				if (_recallHome != null) return _recallAge < _recallEnd ? null : Ok(_recallHome);
				if (Recall.CCed(b.Npc.NPC)) return Fail($"the use of {_name} was cut short: the body is frozen, webbed or stoned, which ends a player's item use too");
				if (it == null || it.IsAir || it.type != _type) return Fail("the item left the bag");
				if (_recallAge < _recallWait) return null;
				SwitchHits.Hit("RECALLTIME");
				return Start(b);   // the use's moment: home now (_recallDue stays set, so Start goes on to the move)
			}
			if ((it == null || it.IsAir || it.type != _type) && !_started) return Fail("the item left the bag");
			b.Still = true; b.Goal = null;
			Vector2 aim = _lead ?? _target ?? (b.Npc.NPC.Center + new Vector2(b.Npc.NPC.direction * 64f, 0f));
			int anim = 0, itime = 0; bool press = _ticks < 2 || (_started && _prevAnim > 0);
			var o = AgentFrame.Run(b, aim, null, _slot, d =>
			{
				d.controlUseItem = press; d.controlUseTile = false; if (d.itemAnimation == 0 && press && !_started) d.releaseUseItem = true; // one use: no re-press once it started (vanilla re-arms only an autoReuse item, in Player.Update, which the dummy does not run)
				d.ItemCheck();
				anim = d.itemAnimation; itime = d.itemTime;
			});
			if (Trace.Count < 24) Trace.Add($"{_name} t={_ticks} anim={anim} itemTime={itime} shots={o.NewShots?.Count ?? -1}");
			_ticks++; ItemChecks++;
			if (!o.Ok) return Fail("the body's hands are busy (no free player slot for its item use); try again");
			if (o.NewShots != null) ShotsMade += o.NewShots.Count;
			if (anim > 0 && (_prevAnim == 0 || anim > _prevAnim)) { _uses++; _started = true; }
			_prevAnim = anim;
			if (_started && anim == 0) return Ok($"used {_name}" + (o.NewShots?.Count > 0 ? $" ({o.NewShots.Count} projectile(s))" : "") + (o.Teleported ? " and was teleported" : "") + (_leadNote != null ? "; " + _leadNote : ""));
			if (!_started && _ticks >= 4)
				return Fail($"{_name} could not be used here and now (vanilla's or a mod's CanUseItem refused it: a boss summon outside its time or biome, no ammo or mana, a boss already alive, or potion sickness)");
			return null;
		}

		internal static void Consume(AgentBody b, int slot)
		{
			Item it = b.Bag[slot]; it.stack--; if (it.stack <= 0) b.Bag[slot] = new Item();
		}

		private static string Crystal(AgentBody b, Item it)
		{
			var r = b.Rec;
			if (it.type == ItemID.LifeCrystal) { if (r.LifeCrystals >= LevyConstants.MaxLifeCrystals) return "already at the Life Crystal maximum (" + LevyConstants.MaxLifeCrystals + ")"; r.LifeCrystals++; }
			else if (it.type == ItemID.LifeFruit) { if (r.LifeCrystals < LevyConstants.MaxLifeCrystals) return "Life Fruit needs all " + LevyConstants.MaxLifeCrystals + " Life Crystals first"; if (r.LifeFruit >= LevyConstants.MaxLifeFruit) return "already at the Life Fruit maximum"; r.LifeFruit++; }
			else { if (r.ManaCrystals >= 9) return "already at the Mana Crystal maximum (9)"; r.ManaCrystals++; }
			var n = b.Npc; if (n != null && it.type != ItemID.ManaCrystal) { n.NPC.lifeMax = r.MaxHp; n.NPC.life = Math.Min(n.NPC.lifeMax, n.NPC.life + (it.type == ItemID.LifeCrystal ? 20 : 5)); }
			return null;
		}

		/// <summary>Where Recall and a mirror take the body: its bed spawn, else its barracks' muster point, else the world spawn.</summary>
		internal static Vector2 HomeOf(AgentBody b, out string where)
		{
			var inv = b.Inv; var r = b.Rec;
			if (inv.SpawnX >= 0 && Player.CheckSpawn(inv.SpawnX, inv.SpawnY)) { where = $"its bed ({inv.SpawnX},{inv.SpawnY})"; return new Vector2(inv.SpawnX * 16 + 8, inv.SpawnY * 16); }
			if (r.HomePos.X >= 0 && TileNav.NearestStandable(r.HomePos.X, r.HomePos.Y, 10, out Point hp)) { where = $"its barracks ({hp.X},{hp.Y})"; return TileNav.BottomCentre(hp.X, hp.Y); }
			where = $"the world spawn ({Main.spawnTileX},{Main.spawnTileY})";
			return new Vector2(Main.spawnTileX * 16 + 8, Main.spawnTileY * 16);
		}

		/// <summary>
		/// (agent) The items that take a player home, as Player.ItemCheck_Inner uses them (tML 2026.08): the Magic Mirror (50), Cell Phone (3124), Ice Mirror (3199) and Shellphone in home mode (5358) take
		/// 90 ticks, and at itemTime == itemTimeMax / 2 the player's hooks come off and Spawn(PlayerSpawnContext.RecallFromItem) puts it at its bed spawn when CheckSpawn holds, else at the world spawn; they
		/// are not used up. The Shellphone in spawn mode (5359) goes to the world spawn (Shellphone_Spawn) at the same moment. A Recall Potion (2350) takes 30 ticks: at itemTime == 20 it does the same Spawn
		/// and is used up (ItemLoader.ConsumeItem). No item use starts while the player is cursed (noItems, ItemCheck_CheckCanUse), and being frozen, webbed or stoned (CCed) ends one (itemAnimation = 0);
		/// a hit does not. A mod's item does the same when its own code calls Player.Spawn(PlayerSpawnContext.RecallFromItem); its IL is read once per item type.
		/// The Potion of Return (4870) also leaves a portal back, which a body has no use for: it is not one of these.
		/// </summary>
		internal static class Recall
		{
			public enum Kind { None, Mirror, WorldSpawn, Potion, Mod }
			public static Kind Of(Item it)
			{
				if (it == null || it.IsAir) return Kind.None;
				switch (it.type)
				{
					case ItemID.MagicMirror: case ItemID.CellPhone: case ItemID.IceMirror: case ItemID.Shellphone: return Kind.Mirror;
					case ItemID.ShellphoneSpawn: return Kind.WorldSpawn;
					case ItemID.RecallPotion: return Kind.Potion;
				}
				return it.ModItem != null && ModRecalls(it.ModItem.GetType()) ? Kind.Mod : Kind.None;
			}
			/// <summary>Ticks from the start of the use to the move home: a mirror's half (itemTimeMax / 2), the Recall Potion's 10 (useTime 30, itemTime == 20), a mod item's half.</summary>
			public static int TeleportTick(Item it, Kind k) => Math.Max(1, k == Kind.Potion ? it.useTime - 20 : it.useTime / 2);
			public static bool Cursed(NPC n) => n.HasBuff(BuffID.Cursed);
			public static bool CCed(NPC n) => n.HasBuff(BuffID.Frozen) || n.HasBuff(BuffID.Webbed) || n.HasBuff(BuffID.Stoned);

			private static readonly Dictionary<Type, bool> _mod = new();
			private static System.Reflection.MethodInfo _spawn;
			/// <summary>A mod item class whose own methods call Player.Spawn with PlayerSpawnContext.RecallFromItem (the constant 2 pushed right before the call).</summary>
			internal static bool ModRecalls(Type t)
			{
				if (_mod.TryGetValue(t, out bool r)) return r;
				r = false;
				try
				{
					_spawn ??= typeof(Player).GetMethod("Spawn", new[] { typeof(PlayerSpawnContext) });
					foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
					{
						byte[] il; try { il = m.GetMethodBody()?.GetILAsByteArray(); } catch (Exception) { il = null; }
						if (il == null) continue;
						for (int i = 1; i + 4 < il.Length && !r; i++)
						{
							if ((il[i] != 0x28 && il[i] != 0x6F) || il[i - 1] != 0x18) continue;   // call / callvirt right after ldc.i4.2
							int tok = BitConverter.ToInt32(il, i + 1);
							try { if (m.Module.ResolveMethod(tok, t.IsGenericType ? t.GetGenericArguments() : null, m.IsGenericMethod ? m.GetGenericArguments() : null) is System.Reflection.MethodBase mb && mb.Name == "Spawn" && mb.DeclaringType == typeof(Player)) r = true; } catch (Exception) { }
						}
						if (r) break;
					}
				}
				catch (Exception) { r = false; }
				_mod[t] = r;
				return r;
			}
		}

		/// <summary>Throws a bag item as a world item toward a point (a player's throw: an arc, a short grab delay).</summary>
		internal static void Throw(AgentBody b, int slot, Vector2 target)
		{
			var n = b.Npc; Item it = b.Bag[slot];
			Item one = it.Clone(); one.stack = 1;
			Vector2 from = n.NPC.Center + new Vector2(0, -8);
			float dx = target.X - from.X;
			Vector2 vel = new Vector2(MathHelper.Clamp(dx / 30f, -9f, 9f), -4f);
			int k = Item.NewItem(n.NPC.GetSource_FromAI(), from, Vector2.Zero, one, noBroadcast: true);
			if (k >= 0 && k < Main.maxItems)
			{
				Main.item[k].velocity = vel; Main.item[k].noGrabDelay = 100; AgentBodySystem.AgentThrown.Add(k);
				if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, k, 1f);
			}
			Consume(b, slot);
		}
	}

	// =============================================================================================== Craft
	/// <summary>Crafts a recipe as a player does: the stations within the player's crafting range of the body (Player.AdjTiles), the bag plus the chest it holds open as the materials (Recipe.FindRecipes), Recipe.Create, the crafted item into the bag.</summary>
	internal sealed class CraftAction : AgentAction
	{
		private readonly int _r, _times;
		public static long Crafted;
		public CraftAction(int r, int times) { _r = r; _times = Math.Max(1, times); }
		public override string Name => "craft";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			if (_r < 0 || _r >= Recipe.numRecipes || Main.recipe[_r] == null || Main.recipe[_r].createItem.IsAir) return Fail($"no recipe with index {_r} (0..{Recipe.numRecipes - 1})");
			Recipe rec = Main.recipe[_r];
			string result = rec.createItem.Name; int made = 0; string why = null;
			var o = AgentFrame.Run(b, null, null, 0, d =>
			{
				Item guide = Main.guideItem; Main.guideItem = new Item();
				try
				{
					for (int k = 0; k < _times; k++)
					{
						bool avail = false, vanilla = true;
						try
						{
							if (RecipeBook.ForceFallback) throw new NullReferenceException("lab: a recipe hook that throws");
							d.AdjTiles();
							Recipe.FindRecipes();
							for (int i = 0; i < Main.numAvailableRecipes; i++) if (Main.availableRecipe[i] == _r) { avail = true; break; }
						}
						catch (Exception ex)
						{
							// the game's own crafting pass threw for this body (a mod's recipe hook or tile adjacency): decide it by hand from the same facts and take the ingredients by hand
							vanilla = false; RecipeBook.Fallbacks++;
							global::Levy.Common.Agents.Link.AgentFault.Log("crafting (tile adjacency / Recipe.FindRecipes)", ex);
							RecipeBook.ManualAdj(b, d); avail = RecipeBook.ManualCraftable(b, d, rec);
						}
						if (!avail) { why = WhyNot(d, rec, b); break; }
						Item item = rec.createItem.Clone();
						item.Prefix(-1);
						if (vanilla) rec.Create(); else RecipeBook.ManualConsume(b, rec);
						try { RecipeLoader.OnCraft(item, rec, new Item()); } catch (Exception) { }
						Item left = b.Inv.AddToBag(item);
						if (!left.IsAir) { int w = Item.NewItem(b.Npc.NPC.GetSource_FromAI(), b.Npc.NPC.Hitbox, left); if (w >= 0) { Main.item[w].noGrabDelay = 100; AgentBodySystem.AgentThrown.Add(w); } why = "the bag is full; the last one was dropped at its feet"; }
						made++; Crafted++;
					}
				}
				finally { Main.guideItem = guide; }
			});
			if (!o.Ok) return Fail("the body's hands are busy (no free player slot); try again");
			if (b.OpenChestIndex >= 0 && Main.netMode == NetmodeID.Server) for (int i = 0; i < Main.chest[b.OpenChestIndex].item.Length; i++) ChestMoveAction.Sync(b.OpenChestIndex, i);
			if (!Main.dedServ) { try { Recipe.FindRecipes(); } catch (Exception) { } } // the real player's crafting list, as it was
			if (made == 0) return Fail($"can't craft {result}: {why}");
			return Ok($"crafted {made} x {result}" + (made < _times ? $" of {_times}: {why}" : ""));
		}

		private static string WhyNot(Player d, Recipe rec, AgentBody b)
		{
			var parts = new List<string>();
			foreach (int t in rec.requiredTile)
				if (t >= 0 && (t >= d.adjTile.Length || !d.adjTile[t])) parts.Add($"needs a {AgentWorld.TileName(t)} within reach (4 tiles across, 3 up or down of the body)");
			foreach (var c in rec.Conditions) { try { if (!c.IsMet()) parts.Add("needs " + c.Description.Value); } catch (Exception) { } }
			foreach (Item need in rec.requiredItem)
			{
				int have = 0;
				void Count(Item[] arr, int cap) { for (int i = 0; i < cap && i < arr.Length; i++) { Item x = arr[i]; if (x == null || x.IsAir) continue; if (x.type == need.type || rec.AcceptedByItemGroups(x.type, need.type)) have += x.stack; } }
				Count(b.Bag, 58);
				if (b.OpenChestIndex != -1 && b.ChestItems(b.OpenChestIndex) is Item[] ci) Count(ci, 40);
				if (have < need.stack) parts.Add($"needs {need.stack} {need.Name}, has {have}");
			}
			if (parts.Count == 0) parts.Add("the recipe is not available (a mod's recipe condition)");
			return string.Join("; ", parts);
		}
	}

	// =============================================================================================== Shops
	internal sealed class ShopAction : AgentAction
	{
		private readonly int _npc, _slot, _count; private readonly bool _buy;
		public static long Bought, Sold;
		public ShopAction(int npc, int slot, int count, bool buy) { _npc = npc; _slot = slot; _count = count; _buy = buy; }
		public override string Name => _buy ? "buy" : "sell";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");

		/// <summary>The shop of a town NPC as this body would see it (conditions read as the dummy, the local player of the frame): items with their buy price in copper.</summary>
		public static List<(Item item, long price)> ShopOf(AgentBody b, NPC keeper)
		{
			var res = new List<(Item, long)>();
			AgentFrame.Run(b, null, null, 0, d =>
			{
				if (!NPCShopDatabase.TryGetNPCShop(NPCShopDatabase.GetShopName(keeper.type), out var shop)) return;
				var items = new List<Item>();
				shop.FillShop(items, keeper);
				d.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(d, keeper);
				if (global::Levy.Common.Agents.Parity.PlayerRules.PlayerServices) d.discountAvailable = d.discountEquipped; // Player.Update: a Discount Card or Greedy Ring takes 20% off (AGENTSERVICES); the dummy never runs Player.Update
				foreach (var it in items) { if (it == null || it.IsAir) { res.Add((new Item(), 0)); continue; } d.GetItemExpectedPrice(it, out _, out long buy); res.Add((it, it.shopSpecialCurrency != -1 ? -1 : buy)); }
			});
			return res;
		}

		public override AgentActionResult Start(AgentBody b)
		{
			NPC keeper = Main.npc[_npc];
			if (!keeper.active) return Fail("the NPC left");
			if (!WalkToNpcAction.Near(b.Npc, keeper)) return Fail($"too far from {keeper.GivenOrTypeName} to trade (stand within 5 tiles)");
			if (_buy)
			{
				if (!NPCShopDatabase.TryGetNPCShop(NPCShopDatabase.GetShopName(keeper.type), out _)) return Fail(keeper.GivenOrTypeName + " has no shop");
				var shop = ShopOf(b, keeper);
				if (_slot < 0 || _slot >= shop.Count || shop[_slot].item.IsAir) return Fail($"{keeper.GivenOrTypeName}'s shop has no item in slot {_slot} ({shop.Count} slots: " + string.Join(", ", ShopList(shop)) + ")");
				var (item, price) = shop[_slot];
				if (price < 0) return Fail($"{item.Name} is sold for a special currency (defender medals, etc.), not coins");
				int want = Math.Max(1, _count), got = 0; string why = null;
				for (int k = 0; k < want; k++)
				{
					if (b.Inv.CoinValue() < price) { why = $"can't afford: {item.Name} costs {Coins(price)}, carrying {Coins(b.Inv.CoinValue())}"; break; }
					Item probe = item.Clone(); if (!FitsInBag(b.Inv, probe)) { why = "the bag is full"; break; }
					bool paid = false;
					AgentFrame.Run(b, null, null, 0, d => { paid = d.BuyItem(price); });
					if (!paid) { why = $"the payment failed (costs {Coins(price)}, carrying {Coins(b.Inv.CoinValue())})"; break; }
					Item bought = item.Clone(); bought.buyOnce = false; bought.isAShopItem = false; bought.shopCustomPrice = null;
					b.Inv.AddToBag(bought); got++; Bought++;
				}
				if (got == 0) return Fail($"bought nothing: {why}");
				return Ok($"bought {got} x {item.Name} from {keeper.GivenOrTypeName} for {Coins(price * got)}; {Coins(b.Inv.CoinValue())} left" + (got < want ? $" ({why})" : ""));
			}
			else
			{
				if (_slot < 0 || _slot >= AgentInventory.CursorSlot || b.Bag[_slot].IsAir) return Fail($"bag slot {_slot} is empty or does not exist");
				Item it = b.Bag[_slot];
				if (it.IsACoin) return Fail("coins can't be sold");
				if (it.favorited) return Fail(it.Name + " is favourited; unfavourite it to sell it");
				long before = b.Inv.CoinValue(); bool ok = false; string name = it.Name; int st = it.stack;
				AgentFrame.Run(b, null, null, 0, d => { d.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(d, keeper); if (global::Levy.Common.Agents.Parity.PlayerRules.PlayerServices) d.discountAvailable = d.discountEquipped; ok = d.SellItem(it, st); });
				if (!ok) return Fail($"{keeper.GivenOrTypeName} won't buy {name} (it has no value)");
				b.Bag[_slot] = new Item(); Sold++;
				return Ok($"sold {st} {name} to {keeper.GivenOrTypeName} for {Coins(b.Inv.CoinValue() - before)}");
			}
		}

		private static bool FitsInBag(AgentInventory inv, Item it)
		{
			for (int i = 0; i < AgentInventory.CursorSlot; i++) { Item s = inv.Inventory[i]; if (i < AgentInventory.MainSlots && s.IsAir) return true; if (!s.IsAir && s.type == it.type && s.stack + it.stack <= s.maxStack) return true; }
			return false;
		}
		private static IEnumerable<string> ShopList(List<(Item item, long price)> shop) { for (int i = 0; i < shop.Count && i < 40; i++) if (!shop[i].item.IsAir) yield return i + ":" + shop[i].item.Name; }
		internal static string Coins(long c)
		{
			if (c <= 0) return "0 copper";
			var parts = new List<string>();
			long p = c / 1000000, g = c / 10000 % 100, s = c / 100 % 100, k = c % 100;
			if (p > 0) parts.Add(p + " platinum"); if (g > 0) parts.Add(g + " gold"); if (s > 0) parts.Add(s + " silver"); if (k > 0) parts.Add(k + " copper");
			return string.Join(" ", parts);
		}
	}

	/// <summary>Paid services: the Nurse's heal, the Goblin Tinkerer's reforge.</summary>
	internal sealed class ServiceAction : AgentAction
	{
		private readonly int _npc, _slot; private readonly string _svc;
		public ServiceAction(int npc, string svc, int slot) { _npc = npc; _svc = (svc ?? "").ToLowerInvariant(); _slot = slot; }
		public override string Name => _svc;
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			NPC k = Main.npc[_npc]; var n = b.Npc;
			if (_svc == "heal" && global::Levy.Common.Agents.Parity.PlayerRules.PlayerServices)
			{
				if (k.type != NPCID.Nurse) return Fail("only the Nurse heals");
				var q = NurseQuote(b, k);
				if (!q.CanHeal) return Fail("the Nurse won't heal now" + (string.IsNullOrWhiteSpace(q.Chat) ? "" : ": " + q.Chat));
				if (q.Price <= 0) return Fail("the body is at full health with nothing for the Nurse to treat");
				if (b.Inv.CoinValue() < q.Price) return Fail($"the heal costs {ShopAction.Coins(q.Price)}, carrying {ShopAction.Coins(b.Inv.CoinValue())}");
				bool paid2 = false; AgentFrame.Run(b, null, null, 0, d => paid2 = d.BuyItem(q.Price));
				if (!paid2) return Fail("the payment failed");
				global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTSERVICES");
				int healed = Math.Min(q.Health, n.NPC.lifeMax - n.NPC.life);
				if (healed > 0) { n.NPC.life += healed; n.NPC.HealEffect(healed); b.Rec.CurrentHp = n.NPC.life; }
				int cured = 0;
				if (q.RemoveDebuffs) for (int i = 0; i < n.NPC.buffType.Length; i++) { int t = n.NPC.buffType[i]; if (t > 0 && n.NPC.buffTime[i] > 0 && Main.debuff[t] && !BuffID.Sets.NurseCannotRemoveDebuff[t]) { n.NPC.DelBuff(i); i = -1; cured++; } }
				AgentFrame.Run(b, null, null, 0, d => { try { PlayerLoader.PostNurseHeal(d, k, q.Health, q.RemoveDebuffs, (int)Math.Min(int.MaxValue, q.Price)); } catch (Exception) { } });
				LastNursePrice = q.Price; LastNurseHealth = q.Health;
				return Ok($"the Nurse healed {healed} life" + (cured > 0 ? $" and treated {cured} debuff{(cured == 1 ? "" : "s")}" : "") + $" for {ShopAction.Coins(q.Price)}");
			}
			if (_svc == "heal")
			{
				if (k.type != NPCID.Nurse) return Fail("only the Nurse heals");
				int missing = n.NPC.lifeMax - n.NPC.life;
				if (missing <= 0) return Fail("the body is at full health");
				long price = missing; // vanilla: 1 copper a point, more with debuffs and after bosses; the base rule
				if (NPC.downedBoss1) price *= 2; if (NPC.downedBoss3) price *= 2; if (Main.hardMode) price *= 2;
				if (b.Inv.CoinValue() < price) return Fail($"the heal costs {ShopAction.Coins(price)}, carrying {ShopAction.Coins(b.Inv.CoinValue())}");
				bool paid = false; AgentFrame.Run(b, null, null, 0, d => paid = d.BuyItem(price));
				if (!paid) return Fail("the payment failed");
				n.NPC.life = n.NPC.lifeMax; n.NPC.HealEffect(missing); b.Rec.CurrentHp = n.NPC.life;
				for (int i = 0; i < n.NPC.buffType.Length; i++) if (n.NPC.buffType[i] > 0 && Main.debuff[n.NPC.buffType[i]] && n.NPC.buffType[i] != BuffID.PotionSickness) n.NPC.DelBuff(i--);
				return Ok($"the Nurse healed {missing} life for {ShopAction.Coins(price)}");
			}
			if (_svc == "reforge")
			{
				if (k.type != NPCID.GoblinTinkerer) return Fail("only the Goblin Tinkerer reforges");
				if (_slot < 0 || _slot >= AgentInventory.CursorSlot || b.Bag[_slot].IsAir) return Fail("bag slot " + _slot + " is empty");
				Item it = b.Bag[_slot];
				if (!it.CanHavePrefixes() || it.maxStack > 1) return Fail(it.Name + " can't be reforged");
				long price = it.value; // vanilla's reforge price: the item's value, with the shop discount
				bool canReforge = true;
				if (global::Levy.Common.Agents.Parity.PlayerRules.PlayerServices)
				{
					// Main.DrawInventory's reforge slot: value x stack; ItemLoader.ReforgePrice; a Discount Card takes 20% (when the hook allows it); the town's price; / 3 (AGENTSERVICES)
					AgentFrame.Run(b, null, null, 0, d =>
					{
						d.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(d, k);
						int v = it.value * it.stack; bool canApplyDiscount = true;
						if (ItemLoader.ReforgePrice(it, ref v, ref canApplyDiscount))
						{
							if (canApplyDiscount && d.discountEquipped) v = (int)(v * 0.8);
							v = (int)(v * d.currentShoppingSettings.PriceAdjustment);
							v /= 3;
						}
						price = v; canReforge = ItemLoader.CanReforge(it);
					});
					if (!canReforge) return Fail(it.Name + " can't be reforged now");
				}
				else
				{
					AgentFrame.Run(b, null, null, 0, d => { d.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(d, k); price = (long)(it.value * d.currentShoppingSettings.PriceAdjustment); });
					price = Math.Max(1, price / 3);
				}
				if (b.Inv.CoinValue() < price) return Fail($"the reforge costs {ShopAction.Coins(price)}, carrying {ShopAction.Coins(b.Inv.CoinValue())}");
				bool paid = false; AgentFrame.Run(b, null, null, 0, d => paid = d.BuyItem(price));
				if (!paid) return Fail("the payment failed");
				if (global::Levy.Common.Agents.Parity.PlayerRules.PlayerServices)
				{
					// Main.DrawInventory: PreReforge, ResetPrefix, Prefix(-2), PostReforge on the item itself (its mod data stays)
					global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTSERVICES");
					ItemLoader.PreReforge(it); it.ResetPrefix(); it.Prefix(-2); ItemLoader.PostReforge(it);
					LastReforgePrice = price;
					return Ok($"reforged into {it.AffixName()} for {ShopAction.Coins(price)}");
				}
				Item fresh = new Item(); fresh.netDefaults(it.netID); fresh.Prefix(-2); fresh.favorited = it.favorited; b.Bag[_slot] = fresh;
				return Ok($"reforged into {fresh.AffixName()} for {ShopAction.Coins(price)}");
			}
			return Fail("unknown service '" + _svc + "' (heal, reforge)");
		}

		/// <summary>The lab reads the last price paid.</summary>
		public static long LastNursePrice = -1, LastReforgePrice = -1; public static int LastNurseHealth = -1;

		/// <summary>The Nurse's quote as Main.GUIChatDrawInner makes it for a player talking to her (AGENTSERVICES): the missing life, 100 for each debuff she can remove with over a second left, times the world's progress
		/// (3 after the Eye, 10 after the Eater or the Brain, 25 after Skeletron or the Queen Bee, 60 in Hardmode, 100 after a mechanical boss, 150 after Plantera, 200 after Golem), twice in Expert, times the town's price; then
		/// tModLoader's ModifyNurseHeal and ModifyNursePrice hooks, run on the body's dummy.</summary>
		public static (long Price, int Health, bool RemoveDebuffs, bool CanHeal, string Chat) NurseQuote(AgentBody b, NPC nurse)
		{
			NPC body = b.Npc.NPC;
			int num5 = body.lifeMax - body.life;
			for (int j = 0; j < body.buffType.Length; j++) { int t = body.buffType[j]; if (t > 0 && Main.debuff[t] && body.buffTime[j] > 60 && !BuffID.Sets.NurseCannotRemoveDebuff[t]) num5 += 100; }
			int health = body.lifeMax - body.life; bool removeDebuffs = true; bool canHeal = true; string chat = "";
			if (NPC.downedGolemBoss) num5 *= 200; else if (NPC.downedPlantBoss) num5 *= 150; else if (NPC.downedMechBossAny) num5 *= 100; else if (Main.hardMode) num5 *= 60;
			else if (NPC.downedBoss3 || NPC.downedQueenBee) num5 *= 25; else if (NPC.downedBoss2) num5 *= 10; else if (NPC.downedBoss1) num5 *= 3;
			if (Main.expertMode) num5 *= 2;
			int price = num5;
			AgentFrame.Run(b, null, null, 0, d =>
			{
				d.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(d, nurse);
				price = (int)(num5 * d.currentShoppingSettings.PriceAdjustment);
				try { canHeal = PlayerLoader.ModifyNurseHeal(d, nurse, ref health, ref removeDebuffs, ref chat); PlayerLoader.ModifyNursePrice(d, nurse, health, removeDebuffs, ref price); } catch (Exception) { }
			});
			if (price < 0) price = 0;
			return (price, health, removeDebuffs, canHeal, chat);
		}
	}
}
