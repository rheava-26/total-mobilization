using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.UI;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// Owns the agent controllers (one per agent levy id), advances their actions once a tick after the NPCs update, picks up items the bodies walk over, drops coins when one dies and wakes one at its bed.
	/// Installs <see cref="AgentBodies.Resolver"/>. With agent mode off (<see cref="AgentSwitch"/>) every hook returns at once.
	/// </summary>
	public sealed class AgentBodySystem : ModSystem
	{
		private static readonly Dictionary<int, AgentBody> _ctl = new();
		/// <summary>Chests an agent body holds open (chest index → levy id): another agent is refused while one does.</summary>
		internal static readonly Dictionary<int, int> ChestLocks = new();
		public static long PickedUp, PickedStacks;
		/// <summary>Follower hops (catch-up, wedge rescue, go-home) refused for an agent body.</summary>
		public static long DeclinedHops;

		public override void Load() { AgentBodies.Resolver = Resolve; On_Projectile.Damage += DamageDetour; }
		public override void Unload() { AgentBodies.Resolver = null; _ctl.Clear(); ChestLocks.Clear(); try { On_Projectile.Damage -= DamageDetour; } catch { } }

		private static readonly List<NPC> _dummies = new();
		public static long AgentDamagePasses, AgentDummyPasses;
		/// <summary>
		/// A shot an agent body made with its own hands hits a Target Dummy as a player's does. Every levy shot is an NPC shot (npcProj: the commander's on-hit effects and drops stay off it), and vanilla's hit pass skips
		/// immortal NPCs for NPC shots; for an agent's shot the dummies are made mortal for the length of its hit pass (their own AI puts their life back, as for a player's hit).
		/// </summary>
		private static void DamageDetour(On_Projectile.orig_Damage orig, Projectile self)
		{ _hl_DamageDetour++;
			if (!AgentMode.On || !AgentShotTag.IsAgentShot(self)) { orig(self); return; }
			_dummies.Clear();
			for (int i = 0; i < Main.maxNPCs; i++) { NPC n = Main.npc[i]; if (n.active && n.type == NPCID.TargetDummy && n.immortal) { n.immortal = false; _dummies.Add(n); } }
			AgentDamagePasses++; if (_dummies.Count > 0) AgentDummyPasses++;
			try { orig(self); }
			finally { foreach (var n in _dummies) n.immortal = true; _dummies.Clear(); }
		} private static int _hl_DamageDetour;
		public override void OnWorldLoad() { _ctl.Clear(); _ordersCleared.Clear(); ChestLocks.Clear(); ReservedFor.Clear(); AgentThrown.Clear(); DroppedBy.Clear(); }
		public override void OnWorldUnload() { _ctl.Clear(); _ordersCleared.Clear(); ChestLocks.Clear(); ReservedFor.Clear(); AgentThrown.Clear(); DroppedBy.Clear(); }

		private static IAgentBody Resolve(int id)
		{
			var r = RosterSystem.Instance?.FindById(id);
			if (!AgentSwitch.On(r)) return null;
			return Controller(id);
		}

		/// <summary>The controller for an agent levy id (made on first use). Callers check <see cref="AgentSwitch.On"/>.</summary>
		internal static AgentBody Controller(int id)
		{
			if (!_ctl.TryGetValue(id, out var c)) { c = new AgentBody(id); _ctl[id] = c; }
			return c;
		}

		/// <summary>Makes a record an agent body (lab and the agent link): sets the flag, gives it an inventory, locks its loadout so the Armory leaves its gear alone.</summary>
		public static void MakeAgent(SoldierRecord r)
		{
			if (r == null) return;
			r.AgentMode = true; r.Agent ??= new AgentInventory(); r.LoadoutLocked = true;
			ClearLevyOrders(r, true);
		}

		/// <summary>Records whose Levy orders were cleared since this world loaded (the first sight of an agent record after a load clears them once: a record saved from a human's army carries that army's Follow or Search and Destroy).</summary>
		private static readonly HashSet<int> _ordersCleared = new();
		/// <summary>The orders that belong to Levy's own order system (follow, patrol, go home, map point, banner, regroup): none of them may stand on an agent record. Hold, Search and Destroy and Free Rein are what the agent's own set_tactics writes (stance defensive / aggressive, order hold / search / free).</summary>
		internal static bool IsLevyOnlyOrder(SoldierOrder o) => o != SoldierOrder.Hold && o != SoldierOrder.SearchDestroy && o != SoldierOrder.FreeRein && o != SoldierOrder.Work;
		public static long OrdersCleared;

		/// <summary>Clears Levy's orders from an agent record: the order becomes Hold at the body's own place (the combat AI engages what is in reach, nothing walks), hold-fire and stood-down are off, and a map-point goal is dropped. <paramref name="all"/> false clears only an order of Levy's own system and leaves the agent's own stance.</summary>
		public static bool ClearLevyOrders(SoldierRecord r, bool all)
		{
			if (r == null) return false;
			bool levyOnly = IsLevyOnlyOrder(r.Order);
			if (!all && !levyOnly && !r.StoodDown) return false;
			if (r.Order == SoldierOrder.Work && r.WorkClaim < 0) { /* a stale work flag */ }
			r.Order = SoldierOrder.Hold; r.StoodDown = false;
			if (all) r.HoldFire = false;
			Observe.MapOrder.ClearGoal(r);
			if (r.HasBody && r.BodyIndex >= 0 && r.BodyIndex < Main.maxNPCs && Main.npc[r.BodyIndex].active) { r.HoldPos = Main.npc[r.BodyIndex].Center; if (Main.npc[r.BodyIndex].ModNPC is SoldierNPC s) s.HoldPosition = true; }
			_ordersCleared.Add(r.Id); OrdersCleared++;
			return true;
		}

		public override void PostUpdateNPCs()
		{
			if (!AgentSwitch.Master || Main.netMode == NetmodeID.MultiplayerClient || _ctl.Count == 0 && !AnyAgent()) return;
			var roster = RosterSystem.Instance; if (roster == null) return;
			foreach (var r in roster.Regulars)
			{
				if (!r.AgentMode) continue;
				if (_ordersCleared.Add(r.Id)) ClearLevyOrders(r, true); else if (IsLevyOnlyOrder(r.Order) || r.StoodDown) ClearLevyOrders(r, false);
				var c = Controller(r.Id);
				c.Tick();
				try { AgentFishing.TickLine(c); AgentTown.AccrueTaxes(c); } catch (Exception) { }
				var n = c.Npc;
				if (n != null && n.IsAlive) { PickUp(c, n); Parity.BodyParity.Tick(n); }
			}
		}

		private static uint _anyStamp; private static bool _any;
		private static bool AnyAgent()
		{
			if (Main.GameUpdateCount - _anyStamp < 60 && _anyStamp != 0) return _any;
			_anyStamp = Main.GameUpdateCount == 0 ? 1 : Main.GameUpdateCount; _any = false;
			var roster = RosterSystem.Instance; if (roster == null) return false;
			foreach (var r in roster.Regulars) if (r.AgentMode) { _any = true; break; }
			return _any;
		}

		/// <summary>A player's default reach for items in pixels (Player.defaultItemGrabRange); the real range of a body is <see cref="GrabRangeOf"/>.</summary>
		public const float GrabRange = 38f;
		/// <summary>Item pull speed and inertia, the player's own (Player.GrabItems: PullItem_Pickup(item, 12, 5)).</summary>
		private const float PullSpeed = 12f; private const int PullAcc = 5;
		public static long Pulled, PopupsSent; public static string LastPopup = ""; public static Color LastPopupColor = Color.White;
		/// <summary>The popup colour of an item: its rarity colour as a player's pickup text shows it (white for rarity 0, a rainbow for Expert, orange for Master). ItemRarity.GetColor is not used: on a server it holds no colours (never initialised) and rarity 0 comes out as the UI's text colour, which is black there.</summary>
		internal static Color PopupColor(Item it)
		{
			if (it.master || it.rare == -13) return new Color(255, 170, 0);
			if (it.expert || it.rare == -12) return Main.hslToRgb((float)(Main.GlobalTimeWrappedHourly * 0.5 % 1.0), 1f, 0.75f);
			Color c;
			switch (it.rare)
			{
				case -11: c = Colors.RarityAmber; break;
				case -1: c = Colors.RarityTrash; break;
				case 0: c = Color.White; break;
				case 1: c = Colors.RarityBlue; break;
				case 2: c = Colors.RarityGreen; break;
				case 3: c = Colors.RarityOrange; break;
				case 4: c = Colors.RarityRed; break;
				case 5: c = Colors.RarityPink; break;
				case 6: c = Colors.RarityPurple; break;
				case 7: c = Colors.RarityLime; break;
				case 8: c = Colors.RarityYellow; break;
				case 9: c = Colors.RarityCyan; break;
				case 10: c = Colors.RarityDarkRed; break;
				case 11: c = Colors.RarityDarkPurple; break;
				default:
					try { c = it.rare >= 12 ? RarityLoader.GetRarity(it.rare).RarityColor : Color.White; } catch (Exception) { c = Color.White; }
					break;
			}
			c.A = 255;
			if (c.R + c.G + c.B < 150) c = Color.White; // never a colour that vanishes against the text outline
			return c;
		}
		/// <summary>LEVY_PICKUPFX=0 gives the old pickup back (instant, 5 tiles, no pull, no popup): the lab's A/B.</summary>
		internal static readonly bool PickupFxOn = Environment.GetEnvironmentVariable("LEVY_PICKUPFX") != "0";

		/// <summary>The item grab range of the body in pixels: a player's own rule (Player.GetItemGrabRange on the body's dummy: the default 38 plus what its gear adds, a Treasure Magnet, a Gold Ring for coins, a mod's hooks).</summary>
		internal static int GrabRangeOf(SoldierNPC n, Item it)
		{
			try { int r = n.Dummy != null ? n.Dummy.GetItemGrabRange(it) : (int)GrabRange; return Math.Max((int)GrabRange, r); }
			catch (Exception) { return (int)GrabRange; }
		}

		/// <summary>True when the bag can take at least some of the item (a stack to join, a free slot, coins, a Void Bag): what a player's grab checks before it pulls an item.</summary>
		private static bool Room(AgentInventory inv, Item it)
		{
			if (it.IsACoin || inv.HasVoidBag) return true;
			for (int i = 0; i < AgentInventory.CursorSlot; i++) { Item s = inv.Inventory[i]; if (s.IsAir) { if (i < AgentInventory.MainSlots || (it.ammo > 0 && i >= AgentInventory.AmmoStart)) return true; continue; } if (s.type == it.type && s.stack < s.maxStack && ItemLoader.CanStack(s, it)) return true; }
			return false;
		}

		/// <summary>
		/// Picks up the world items around the body the way a player does: everything in grab range is pulled toward the body (the player's own pull, synced to clients), whatever touches the body goes into the bag with a pickup popup over its head
		/// (the item's name, and its count when more than one, in its rarity colour, shown to every client) and the grab sound. Hearts and stars heal instead. An item that was just thrown keeps its grab delay; what the body threw itself is its own to leave.
		/// </summary>
		internal static void PickUp(AgentBody c, SoldierNPC n)
		{
			var inv = c.Inv; if (inv == null) return;
			bool fx = PickupFxOn;
			Vector2 me = n.NPC.Center; Rectangle body = n.NPC.Hitbox;
			if (fx) AgentThrown.RemoveWhere(k => k < 0 || k >= Main.maxItems || !Main.item[k].active); // an index left behind by an item that is gone must not hold the next item that takes its slot
			Dictionary<int, (string name, Color color, int stack)> got = null;
			for (int i = 0; i < Main.maxItems; i++)
			{
				Item it = Main.item[i];
				if (!it.active || it.IsAir || it.noGrabDelay > 0) continue;
				int range = fx ? GrabRangeOf(n, it) : (int)(5f * 16f);
				if (fx) { if (it.position.X > body.Right + range || it.position.X + it.width < body.Left - range || it.position.Y > body.Bottom + range || it.position.Y + it.height < body.Top - range) continue; }
				else if (Vector2.DistanceSquared(it.Center, me) > range * range) continue;
				if (AgentThrown.Contains(i)) { if (it.noGrabDelay <= 0 && it.timeSinceItemSpawned > 600) AgentThrown.Remove(i); else continue; }
				if (DroppedBy.TryGetValue(i, out var db)) { if (Main.GameUpdateCount > db.until || it.type != db.type) DroppedBy.Remove(i); else if (db.levy == c.LevyId) continue; }
				if (ReservedFor.TryGetValue(i, out var res)) { if (Main.GameUpdateCount > res.until) ReservedFor.Remove(i); else if (res.levy != c.LevyId) continue; }
				int t = it.type;
				bool touching = !fx || it.Hitbox.Intersects(body);
				if (t == ItemID.Heart || t == ItemID.CandyApple || t == ItemID.CandyCane || t == ItemID.Star || t == ItemID.SoulCake || t == ItemID.SugarPlum)
				{
					if (!touching) { Pull(i, it, me, 7f, 1); continue; } // a heart or a star comes at the player's own slower, tighter pull
					if (t == ItemID.Heart || t == ItemID.CandyApple || t == ItemID.CandyCane) { n.NPC.life = Math.Min(n.NPC.lifeMax, n.NPC.life + 20); n.NPC.HealEffect(20); }
					else { var rec = c.Rec; if (rec != null) rec.Mana = Math.Min(rec.MaxMana, rec.Mana + 100); }
					Kill(i); continue;
				}
				if (ItemID.Sets.IsAPickup[t]) continue; // other pickups (nebula boosters...) are a player's only
				if (fx && !Room(inv, it)) continue;
				if (!touching) { Pull(i, it, me, PullSpeed, PullAcc); continue; }
				int before = it.stack; string nm = it.AffixName(); Color col = PopupColor(it);
				Item left = inv.AddToBag(it);
				int took = left.IsAir ? before : before - left.stack;
				if (left.IsAir) { PickedUp += before; PickedStacks++; Kill(i); }
				else if (left.stack < before) { PickedUp += before - left.stack; it.stack = left.stack; Sync(i); }
				if (fx && took > 0) { got ??= new(); got.TryGetValue(t, out var g); got[t] = (nm, col, g.stack + took); }
			}
			if (got != null) Popups(n, got);
		}

		/// <summary>True while a world item inside this body's grab range is on its way into the bag (the pull takes a few ticks): what a script waits out before it calls a job done.</summary>
		/// <summary>The item is this body's own throw (still locked to it) or one it threw away.</summary>
		internal static bool ThrownByBody(int levy, int i) => AgentThrown.Contains(i) || DroppedBy.TryGetValue(i, out var db) && db.levy == levy || ReservedFor.TryGetValue(i, out var res) && res.levy != levy;

		internal static bool PullPending(AgentBody c, SoldierNPC n)
		{
			var inv = c?.Inv; if (inv == null || n == null) return false;
			Rectangle body = n.NPC.Hitbox;
			for (int i = 0; i < Main.maxItems; i++)
			{
				Item it = Main.item[i];
				if (!it.active || it.IsAir || ItemID.Sets.IsAPickup[it.type] || AgentThrown.Contains(i)) continue;
				if (DroppedBy.TryGetValue(i, out var db) && db.levy == c.LevyId) continue;
				if (ReservedFor.TryGetValue(i, out var res) && res.levy != c.LevyId) continue;
				int range = GrabRangeOf(n, it);
				if (it.position.X > body.Right + range || it.position.X + it.width < body.Left - range || it.position.Y > body.Bottom + range || it.position.Y + it.height < body.Top - range) continue;
				if (Room(inv, it)) return true;
			}
			return false;
		}

		/// <summary>Lab: why this body does not take that world item right now (the checks of <see cref="PickUp"/> in order), or "would take it".</summary>
		internal static string WhyNot(AgentBody c, SoldierNPC n, int i)
		{
			Item it = Main.item[i]; var inv = c.Inv;
			if (inv == null) return "no inventory";
			if (!n.IsAlive) return "the body is not alive";
			if (!it.active || it.IsAir) return "the item is gone";
			if (it.noGrabDelay > 0) return "grab delay " + it.noGrabDelay;
			int range = GrabRangeOf(n, it); Rectangle body = n.NPC.Hitbox;
			bool inRange = !(it.position.X > body.Right + range || it.position.X + it.width < body.Left - range || it.position.Y > body.Bottom + range || it.position.Y + it.height < body.Top - range);
			if (!inRange) return $"out of range ({range} px): item at {it.position}, body {body}";
			if (AgentThrown.Contains(i)) return "on the body-threw list";
			if (DroppedBy.TryGetValue(i, out var db) && Main.GameUpdateCount <= db.until && it.type == db.type && db.levy == c.LevyId) return "its own throw, locked until tick " + db.until;
			if (ReservedFor.TryGetValue(i, out var res) && Main.GameUpdateCount <= res.until && res.levy != c.LevyId) return "reserved for levy " + res.levy;
			if (ItemID.Sets.IsAPickup[it.type]) return "a player-only pickup";
			if (!Room(inv, it)) return "no room in the bag (free " + inv.FreeSlots() + ")";
			return it.Hitbox.Intersects(body) ? "would take it" : "would pull it (item " + it.Hitbox + ", body " + body + ")";
		}

		/// <summary>The player's pull (Player.PullItem_Pickup): the item's velocity moves toward the body at <paramref name="speed"/> with inertia <paramref name="acc"/>; clients are told so it flies there on their screens too.</summary>
		private static void Pull(int i, Item it, Vector2 to, float speed, int acc)
		{
			Vector2 from = it.Center; Vector2 d = to - from; float len = d.Length(); if (len < 0.01f) return;
			d *= speed / len;
			it.velocity = new Vector2((it.velocity.X * (acc - 1) + d.X) / acc, (it.velocity.Y * (acc - 1) + d.Y) / acc);
			bool first = !it.beingGrabbed; it.beingGrabbed = true; Pulled++;
			if (Main.netMode == NetmodeID.Server && (first || (Main.GameUpdateCount + (uint)i) % 4 == 0)) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, i);
		}

		/// <summary>The pickup popups over the body's head, one per kind of item picked up this tick ("Wand of Sparking", "Wood (20)"), and the grab sound; sent to every client.</summary>
		private static void Popups(SoldierNPC n, Dictionary<int, (string name, Color color, int stack)> got)
		{
			try
			{
				Vector2 at = new Vector2(n.NPC.Center.X, n.NPC.Top.Y - 6f); int k = 0;
				foreach (var kv in got)
				{
					var g = kv.Value; string text = g.stack > 1 ? $"{g.name} ({g.stack})" : g.name; LastPopup = text; LastPopupColor = g.color;
					Vector2 p = at - new Vector2(0f, 14f * k++);
					if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.CombatTextString, -1, -1, Terraria.Localization.NetworkText.FromLiteral(text), (int)g.color.PackedValue, p.X, p.Y);
					else if (!Main.dedServ) CombatText.NewText(new Rectangle((int)p.X, (int)p.Y, 0, 0), g.color, text);
					PopupsSent++;
				}
				if (Main.netMode == NetmodeID.Server && SoundID.IndexByName != null && SoundID.IndexByName.TryGetValue("Grab", out ushort idx)) NetMessage.PlayNetSound(new NetMessage.NetSoundInfo(n.NPC.Center, idx));
			}
			catch (Exception) { }
		}

		/// <summary>World item slots the body itself threw (a Guide Voodoo Doll into lava, a dropped item): never picked straight back up.</summary>
		internal static readonly HashSet<int> AgentThrown = new();
		/// <summary>World items an agent threw with Drop or Give (item slot → the thrower's levy id, the tick its own lock ends, the item type): the thrower does not pick them back up before then; everyone else does as soon as the item's grab delay is over.</summary>
		internal static readonly Dictionary<int, (int levy, uint until, int type)> DroppedBy = new();
		/// <summary>World items an agent's own use made, kept for it for three seconds (item slot → levy id, expiry tick).</summary>
		internal static readonly Dictionary<int, (int levy, uint until)> ReservedFor = new();

		private static void Kill(int i) { Main.item[i].TurnToAir(); Main.item[i].active = false; Sync(i); }
		private static void Sync(int i) { if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncItem, -1, -1, null, i); }

		/// <summary>Roster hook: an agent body died. Softcore (the commander's difficulty) drops half its coins where it fell, as a player's death does; mediumcore and hardcore drop the whole bag.</summary>
		public static void OnBodyDied(SoldierNPC body, bool dropAll)
		{
			try
			{
				var r = body?.Record; if (r == null || r.Agent == null || !AgentSwitch.Master) return;
				global::Levy.Common.Agents.Link.AgentDeaths.Record(body, body.LastAttackerType, body.LastAttackerName);
				var c = Controller(r.Id); c.Cancel(); c.CloseChestNow();
				var inv = r.Agent; var src = body.NPC.GetSource_Death(); var box = body.NPC.Hitbox;
				var drop = new List<Item>();
				if (dropAll) { for (int i = 0; i < AgentInventory.CursorSlot; i++) if (!inv.Inventory[i].IsAir) { drop.Add(inv.Inventory[i]); inv.Inventory[i] = new Item(); } }
				else if (global::Levy.Common.Agents.Parity.PlayerRules.DeathDrop) { drop.AddRange(global::Levy.Common.Agents.Parity.PlayerRules.TakeSoftcoreDeathDrops(inv)); global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTDEATHDROP"); } // Player.KillMe / DropCoins: per coin stack by game mode, and the large gems (AGENTDEATHDROP)
				else drop.AddRange(inv.TakeCoinFraction(0.5f));
				foreach (var it in drop)
				{
					int k = Item.NewItem(src, box, it.Clone());
					if (k >= 0 && k < Main.maxItems) { Main.item[k].noGrabDelay = 100; LastDeathDrop = Main.item[k].type; }
					DeathDrops += it.IsACoin ? AgentInventory.CoinWorth(it.type) * it.stack : 0;
				}
			}
			catch (Exception e) { Levy.Instance?.Logger.Warn("Levy agent body: death drop failed: " + e.Message); }
		}
		public static long DeathDrops; public static int LastDeathDrop;

		/// <summary>Roster hook: a dead agent levy whose bed spawn is still a valid one wakes there (no manpower is spent: it is its own bed). False when it has none, or the bed is gone or no longer housing.</summary>
		public static bool TryRespawnAtBed(RosterSystem roster, SoldierRecord r)
		{
			try
			{
				if (!AgentSwitch.On(r) || r.Agent == null || r.Agent.SpawnX < 0) return false;
				int x = r.Agent.SpawnX, y = r.Agent.SpawnY;
				if (!WorldGen.InWorld(x, y, 2) || !Player.CheckSpawn(x, y)) { r.Agent.SpawnX = r.Agent.SpawnY = -1; return false; } // vanilla: "Spawn point removed!"
				r.Dead = false; r.CurrentHp = r.MaxHp; r.Mana = r.MaxMana; r.Fear = 0f;
				int b = roster.SpawnBody(r, AgentSafeRespawn.Adjust(r, new Vector2(x * 16 + 8, y * 16), "bed"));
				if (b < 0) { r.Dead = true; return false; }
				BedRespawns++;
				return true;
			}
			catch (Exception) { return false; }
		}
		public static int BedRespawns;
	}

	/// <summary>Marks a projectile an agent body made with its own hands (a thrown explosive, a tool's shot). The blast guard lets these break blocks as a player's do, and an explosive one hurts its own thrower when he stands in the blast (vanilla's BombsHurtPlayers rule); it never hurts another levy or a player (PvP off).</summary>
	public sealed class AgentShotTag : GlobalProjectile
	{
		public override bool InstancePerEntity => true;
		/// <summary>With agent mode off no projectile carries a tag at all: no instance is made and none of the per-projectile hooks below run.</summary>
		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => AgentMode.On;
		public int AgentLevyId = -1;
		public static long SelfHits, SelfDamage;

		public static bool IsAgentShot(Projectile p) => p != null && p.TryGetGlobalProjectile(out AgentShotTag t) && t.AgentLevyId >= 0 && AgentSwitch.Master;

		public override void OnSpawn(Projectile projectile, Terraria.DataStructures.IEntitySource source)
		{
			// a cluster's fragments and a bomb's children belong to the same thrower
			if (source is Terraria.DataStructures.EntitySource_Parent { Entity: Projectile parent } && parent.TryGetGlobalProjectile(out AgentShotTag pt) && pt.AgentLevyId >= 0) AgentLevyId = pt.AgentLevyId;
		}

		internal static readonly List<string> KillTrace = new();
		public override void OnKill(Projectile p, int timeLeft)
		{
			if (AgentLevyId >= 0 && KillTrace.Count < 20) KillTrace.Add($"{p.type} killed at ({p.Center.X / 16:0},{p.Center.Y / 16:0}) timeLeft={timeLeft} dmg={p.damage}");
		}

		private bool _blastChecked;
		/// <summary>Vanilla hurts a bomb's owner in Projectile.Damage on its last tick (BombsHurtPlayers, timeLeft 1, the blast-sized hitbox); an agent's shot is an NPC shot that rule skips, so the same test is made here.</summary>
		public override void PostAI(Projectile p)
		{
			if (AgentLevyId < 0 || _blastChecked || p.timeLeft > 1 || Main.netMode == NetmodeID.MultiplayerClient || !AgentSwitch.Master) return;
			if (p.aiStyle != ProjAIStyleID.Explosive && !ProjectileID.Sets.Explosive[p.type]) return;
			_blastChecked = true;
			if (p.damage <= 0) return;
			var r = RosterSystem.Instance?.FindById(AgentLevyId);
			if (r == null || !r.HasBody || Main.npc[r.BodyIndex].ModNPC is not SoldierNPC s || !s.IsAlive) return;
			if (!p.Hitbox.Intersects(s.NPC.Hitbox)) return;
			int dmg = Main.DamageVar(p.damage);
			int dir = s.NPC.Center.X < p.Center.X ? -1 : 1;
			SelfHits++; SelfDamage += dmg;
			s.NPC.SimpleStrikeNPC(dmg, dir, false, 6f);
		}
	}

	/// <summary>
	/// Treasure bags per body: in multiplayer every player who fought a boss gets a bag of its own (vanilla's per-player instanced drop). Agent bodies are not players, so when a boss whose loot has a bag
	/// dies in Expert or Master, each living agent body that fought it (the boss rule's engaged list, or standing within 150 tiles) is handed its own bag, into its bag (dropped at its feet when full).
	/// The world's normal drop (the bag for the real players) is untouched.
	/// </summary>
	public sealed class AgentBossBags : GlobalNPC
	{
		public static int Given;
		private static readonly Dictionary<int, int> _bagOf = new();
		private static readonly Dictionary<int, uint> _lastKill = new();

		public override void OnKill(NPC npc)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || !AgentSwitch.Master || !Main.expertMode) return;
			if (!npc.boss && !NPCID.Sets.ShouldBeCountedAsBoss[npc.type]) return;
			// once per death (a kill can run the loot pass more than once: other systems re-run it for credit)
			if (_lastKill.TryGetValue(npc.whoAmI, out uint t) && t == Main.GameUpdateCount) return;
			_lastKill[npc.whoAmI] = Main.GameUpdateCount;
			int bag = BagFor(npc.type);
			if (bag <= 0) return;
			Give(npc, bag, 1);
		}

		/// <summary>Hands <paramref name="stack"/> of an item to every living agent body that fought this boss (the engaged list or within 150 tiles), into its bag (at its feet when full). Returns how many bodies got it.</summary>
		public static int Give(NPC npc, int itemType, int stack)
		{
			var roster = RosterSystem.Instance; if (roster == null) return 0;
			int n = 0;
			foreach (var r in roster.Regulars)
			{
				if (!AgentSwitch.On(r) || !r.HasBody || Main.npc[r.BodyIndex].ModNPC is not SoldierNPC s || !s.IsAlive) continue;
				bool fought = r.EngagedBosses.Contains(npc.whoAmI) || Vector2.Distance(s.NPC.Center, npc.Center) < 150f * 16f;
				if (!fought) continue;
				var it = new Item(); it.SetDefaults(itemType); it.stack = Math.Max(1, stack);
				r.Agent ??= new AgentInventory();
				Item left = r.Agent.AddToBag(it);
				if (!left.IsAir) { int k = Item.NewItem(s.NPC.GetSource_Loot(), s.NPC.Hitbox, left); if (k >= 0 && k < Main.maxItems) Main.item[k].noGrabDelay = 0; }
				Given++; n++;
			}
			return n;
		}

		/// <summary>The boss bag in an NPC's own loot rules (ItemDropRule.BossBag and its kin), or 0.</summary>
		public static int BagFor(int npcType)
		{
			if (_bagOf.TryGetValue(npcType, out int b)) return b;
			b = 0;
			try
			{
				var stack = new Stack<Terraria.GameContent.ItemDropRules.IItemDropRule>();
				foreach (var r in Main.ItemDropsDB.GetRulesForNPCID(npcType, false)) stack.Push(r);
				int guard = 0;
				while (stack.Count > 0 && guard++ < 500 && b == 0)
				{
					var r = stack.Pop();
					if (r is Terraria.GameContent.ItemDropRules.CommonDrop cd && cd.itemId > 0 && cd.itemId < ItemID.Sets.BossBag.Length && ItemID.Sets.BossBag[cd.itemId]) { b = cd.itemId; break; }
					if (r is Terraria.GameContent.ItemDropRules.DropBasedOnExpertMode em) { if (em.ruleForExpertMode != null) stack.Push(em.ruleForExpertMode); if (em.ruleForNormalMode != null) stack.Push(em.ruleForNormalMode); }
					if (r.ChainedRules != null) foreach (var c in r.ChainedRules) if (c?.RuleToChain != null) stack.Push(c.RuleToChain);
				}
			}
			catch (Exception) { b = 0; }
			_bagOf[npcType] = b;
			return b;
		}
	}
}
