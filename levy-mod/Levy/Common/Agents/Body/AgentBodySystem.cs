using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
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
		public override void OnWorldLoad() { _ctl.Clear(); ChestLocks.Clear(); ReservedFor.Clear(); AgentThrown.Clear(); DroppedBy.Clear(); }
		public override void OnWorldUnload() { _ctl.Clear(); ChestLocks.Clear(); ReservedFor.Clear(); AgentThrown.Clear(); DroppedBy.Clear(); }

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
		}

		public override void PostUpdateNPCs()
		{
			if (!AgentSwitch.Master || Main.netMode == NetmodeID.MultiplayerClient || _ctl.Count == 0 && !AnyAgent()) return;
			var roster = RosterSystem.Instance; if (roster == null) return;
			foreach (var r in roster.Regulars)
			{
				if (!r.AgentMode) continue;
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

		/// <summary>Grab range in pixels (a player's default reach for items, a little generous: the body does not run the player's magnet pull).</summary>
		public const float GrabRange = 5f * 16f;

		/// <summary>Picks up the world items in grab range into the bag, the way a player walking over them does (hearts and stars heal instead).</summary>
		internal static void PickUp(AgentBody c, SoldierNPC n)
		{
			var inv = c.Inv; if (inv == null) return;
			Vector2 me = n.NPC.Center;
			for (int i = 0; i < Main.maxItems; i++)
			{
				Item it = Main.item[i];
				if (!it.active || it.IsAir || it.noGrabDelay > 0) continue;
				if (Vector2.DistanceSquared(it.Center, me) > GrabRange * GrabRange) continue;
				if (AgentThrown.Contains(i)) { if (it.noGrabDelay <= 0 && it.timeSinceItemSpawned > 600) AgentThrown.Remove(i); else continue; }
				if (DroppedBy.TryGetValue(i, out var db)) { if (Main.GameUpdateCount > db.until || it.type != db.type) DroppedBy.Remove(i); else if (db.levy == c.LevyId) continue; }
				if (ReservedFor.TryGetValue(i, out var res)) { if (Main.GameUpdateCount > res.until) ReservedFor.Remove(i); else if (res.levy != c.LevyId) continue; }
				int t = it.type;
				if (t == ItemID.Heart || t == ItemID.CandyApple || t == ItemID.CandyCane) { n.NPC.life = Math.Min(n.NPC.lifeMax, n.NPC.life + 20); n.NPC.HealEffect(20); Kill(i); continue; }
				if (t == ItemID.Star || t == ItemID.SoulCake || t == ItemID.SugarPlum) { var rec = c.Rec; if (rec != null) rec.Mana = Math.Min(rec.MaxMana, rec.Mana + 100); Kill(i); continue; }
				if (ItemID.Sets.IsAPickup[t]) continue; // other pickups (nebula boosters...) are a player's only
				int before = it.stack;
				Item left = inv.AddToBag(it);
				if (left.IsAir) { PickedUp += before; PickedStacks++; Kill(i); }
				else if (left.stack < before) { PickedUp += before - left.stack; it.stack = left.stack; Sync(i); }
			}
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
				int b = roster.SpawnBody(r, new Vector2(x * 16 + 8, y * 16));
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
