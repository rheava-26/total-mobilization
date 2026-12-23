using System;
using System.Collections.Generic;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Body;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// PARITY2 and PARITY3 (tools/agents/PARITY_AUDIT.md): an agent body takes a player's rules (Eve 12-23: "Agents should use the exact same measurements as players. Levies can stay the exact same."). Where Levy's own rule for a
	/// levy differs from what Terraria does to a player with the same gear, or a Levy perk reaches the body only because it is a levy, the agent body takes the player's rule. Each rule names the vanilla code it follows,
	/// has a LEVY_*=0 switch read at boot (0 gives the body Levy's rule back), and the lab flips it at run time (lab_p2_switch) for an A/B in one server. Every switch is on by default. An ordinary levy never takes a branch
	/// of these: every seam asks <c>SoldierNPC.AgentBodyOn</c> (the record's agent flag and the master switch) first.
	/// </summary>
	public static class PlayerRules
	{
		private static bool Env(string name) => Environment.GetEnvironmentVariable(name) != "0";

		/// <summary>LEVY_AGENTFORMATION=0: formation defense cuts an agent body's damage taken by 2% for each levy within 15 tiles. On: an agent body gets no such cut (Player.Hurt has no term for allies near), so no agent body's
		/// presence lowers another agent body's damage either. An agent body still counts toward an ordinary levy's formation (ordinary-levy behaviour, unchanged).</summary>
		public static bool NoFormation = Env("LEVY_AGENTFORMATION");
		/// <summary>LEVY_FIGHTLOSING=0: no fight_losing event (AgentFightWatch). Information only: the event changes nothing the body does.</summary>
		public static bool FightLosing = Env("LEVY_FIGHTLOSING");
		/// <summary>LEVY_AGENTIFRAMES=0: an agent body's post-hit immunity is Levy's 0.75 of a player's (HitImmuneScale: 30 ticks for 40). On: Player.Hurt's window as is (40, 20 for a 1-damage hit, doubled by Cross Necklace or Star Veil).</summary>
		public static bool FullIFrames = Env("LEVY_AGENTIFRAMES");
		/// <summary>LEVY_AGENTRESPAWN=0: an agent body waits Levy's 60 s (RegularRespawnTicks) to respawn. On: Player.GetRespawnTime (10 s; 20 s with a boss within 4000 px in multiplayer; x1.5 in Expert and Master).</summary>
		public static bool PlayerRespawn = Env("LEVY_AGENTRESPAWN");
		/// <summary>LEVY_AGENTDEATHDROP=0: a softcore agent death drops half the coins' value in any mode. On: Player.KillMe / DropCoins: each coin stack drops all but half (Classic), a quarter (Expert) or none (Master), and the large gems drop.</summary>
		public static bool DeathDrop = Env("LEVY_AGENTDEATHDROP");
		/// <summary>LEVY_AGENTDROWN=0: an agent body drowns only with the SoldiersCanDrown setting (off by default). On: it drowns as a player does (Player.CheckDrowning), whatever the setting says.</summary>
		public static bool Drown = Env("LEVY_AGENTDROWN");
		/// <summary>LEVY_AGENTARMORY=0: a hurt agent body near a Levy Armory drinks its healing, mana and buff potions for free, and the Armory's reforge run rerolls the weapons in its hands, as every levy's. On (Eve 12-23): it drinks only
		/// from its own bag and its weapons are its own, as a player's.</summary>
		public static bool NoArmoryPotions = Env("LEVY_AGENTARMORY");
		/// <summary>LEVY_AGENTSTATIONS=0: an agent body gets every station placed by a Levy Armory and the station buffs its commander switched on, as every levy does. On (Eve 12-23): the scene stations a player standing there gets (campfire, heart
		/// lantern, star in a bottle, sunflower, bast statue) and honey; a station that needs a use (Ammo Box, Sharpening Station, Crystal Ball, Bewitching Table, War Table, Slice of Cake) works when the body uses it.</summary>
		public static bool OwnStations = Env("LEVY_AGENTSTATIONS");
		/// <summary>LEVY_AGENTARMYBUFFS=0: Levy's army buffs reach an agent body (officer auras: Morale, Dryad's Blessing, Well Fed; the Holding Banner; drinks and meals served to the army). On (Eve 12-23): none of them do; a player gets none.</summary>
		public static bool NoArmyBuffs = Env("LEVY_AGENTARMYBUFFS");
		/// <summary>LEVY_AGENTFEAR=0: an agent body gains fear and turns Shaken (damage x0.6, wider aim) or Routed, as every levy does. On (Eve 12-23): it is fearless, as a player is (FearSystem.Immune).</summary>
		public static bool NoFear = Env("LEVY_AGENTFEAR");
		/// <summary>LEVY_AGENTDMGSETTING=0: the "Soldier damage" setting (SoldierDamageMultiplier, 1 by default) scales an agent body's damage, as every levy's. On (Eve 12-23): it deals its gear's damage whatever the setting says.</summary>
		public static bool NoDamageSetting = Env("LEVY_AGENTDMGSETTING");
		/// <summary>LEVY_AGENTWHIP=0: an agent body's whip lash deals 4 times the weapon's damage (WhipRealDamageMult). On: the weapon's damage, as a player's lash.</summary>
		public static bool PlayerWhip = Env("LEVY_AGENTWHIP");
		/// <summary>LEVY_AGENTDODGE=0: no Black Belt or Brain of Confusion dodge, and the Hallowed dodge's window is 80 ticks with a Cross Necklace too. On: Player.Hurt's dodges (Black Belt 1 in 10, Brain of Confusion 1 in 6 with its 4 s cooldown) with their 80 / 120 tick windows.</summary>
		public static bool Dodges = Env("LEVY_AGENTDODGE");
		/// <summary>LEVY_AGENTMANA=0: an agent body's mana comes back at Levy's flat rate (12 a second idle, 6 in a fight, or 40% / 20% of the pool). On: Player.UpdateManaRegen on its dummy (the delay after a spend, standing still, Mana Regeneration Band and potion, Star in a Bottle).</summary>
		public static bool PlayerMana = Env("LEVY_AGENTMANA");
		/// <summary>LEVY_AGENTLAVA=0: lava hits an agent body as an NPC (50 every 30 ticks, plus a 20-tick window against every other hit). On: as a player (80 through defense, its own 40-tick cooldown, On Fire! 7 s; the Obsidian Rose takes 45 and 3.5 s off).</summary>
		public static bool PlayerLava = Env("LEVY_AGENTLAVA");
		/// <summary>LEVY_AGENTUSESPEED=0: the combat AI uses a weapon at its listed use time. On: at the use time and animation a player gets (CombinedHooks.TotalUseTime / TotalAnimationTime: attack speed from gear and buffs).</summary>
		public static bool UseSpeed = Env("LEVY_AGENTUSESPEED");

		/// <summary>LEVY_AGENTHAZARDS=0: tile hazards hurt an agent body as a levy (only with the SoldiersTakeTileHazards setting, hot tiles give On Fire! for 3 s, sand and slush never suffocate, spikes start the general window). On: as a player
		/// (Player.GetHurtTile / ApplyTouchDamage) whatever the setting says: hot tiles give Burning while touched, a body inside sand or slush suffocates, spikes start their own cooldown (slot 0).</summary>
		public static bool Hazards = Env("LEVY_AGENTHAZARDS");
		/// <summary>LEVY_AGENTMELEEHIT=0: an agent body's melee swing strikes with the item's own knockback and no armor penetration from its gear. On: as Player.ProcessHitAgainstNPC (GetWeaponKnockback, GetWeaponArmorPenetration, the damage roll with its luck).</summary>
		public static bool MeleeHit = Env("LEVY_AGENTMELEEHIT");

		/// <summary>LEVY_AGENTAUTONOMY=0: an agent body of a Spectator who read the Guide to Autonomy carries the Autonomous buff, so its combat AI ranks bosses and hard hitters first (and it falls back hurt, unless overlap's AGENTFALLBACK stops that).
		/// On (Eve 12-23): it never carries it; a player picks its own targets (the buff sheds itself off a player: AutonomousBuff.Update).</summary>
		public static bool NoAutonomy = Env("LEVY_AGENTAUTONOMY");
		/// <summary>LEVY_AGENTOFFICERS=0: Levy's officers serve an agent body as a levy: the Nurse heals it, the Merchant hands it potions and ammo, the Goblin Tinkerer rerolls its weapon, the Guide and the Arms Dealer steady its aim, the Guide's
		/// volley pulls its shot forward, the Arms Dealer makes its ammo free, the Demolitionist has it lob his grenades, the Witch Doctor's venom rides its hits, and the Dryad's and Tax Collector's marks add to its shots. On (Eve 12-23): none of
		/// that; it uses town NPCs as a player does (the shop, the Nurse's paid heal, the Goblin Tinkerer's paid reforge).</summary>
		public static bool NoOfficers = Env("LEVY_AGENTOFFICERS");
		/// <summary>LEVY_AGENTSERVICES=0: the agent's paid services at Levy's price (the Nurse: the missing life in copper, x2 after the Eye, Skeletron and the Wall each; the reforge: the value / 3 with the town's price). On: the price and the
		/// rules of vanilla's own buttons (Main.GUIChatDrawInner for the Nurse, Main.DrawInventory for the reforge).</summary>
		public static bool PlayerServices = Env("LEVY_AGENTSERVICES");
		/// <summary>LEVY_AGENTHITBY=0: the agent's `hit` event names the hostile nearest the body. On: it names what hit it (the creature that struck it, the projectile's shooter, lava, a fall, drowning, a hazard tile, or the debuffs burning it).</summary>
		public static bool HitBy = Env("LEVY_AGENTHITBY");

		/// <summary>The compiled-in default of each switch: on for every one (parity2's fixes, and since Eve's 12-23 answer the Levy perks that reached the body because it is a levy).</summary>
		public static bool DefaultOn(string name) => true;

		/// <summary>The switches by name (lab_p2_switch).</summary>
		public static readonly string[] Names = { "AGENTFORMATION", "FIGHTLOSING", "AGENTIFRAMES", "AGENTRESPAWN", "AGENTDEATHDROP", "AGENTDROWN", "AGENTARMORY", "AGENTSTATIONS", "AGENTARMYBUFFS", "AGENTFEAR", "AGENTDMGSETTING", "AGENTWHIP", "AGENTDODGE", "AGENTMANA", "AGENTLAVA", "AGENTUSESPEED", "AGENTHAZARDS", "AGENTMELEEHIT",
			"AGENTAUTONOMY", "AGENTOFFICERS", "AGENTSERVICES", "AGENTHITBY" };
		public static bool Get(string name) => name switch
		{
			"AGENTFORMATION" => NoFormation, "FIGHTLOSING" => FightLosing, "AGENTIFRAMES" => FullIFrames, "AGENTRESPAWN" => PlayerRespawn, "AGENTDEATHDROP" => DeathDrop, "AGENTDROWN" => Drown,
			"AGENTARMORY" => NoArmoryPotions, "AGENTSTATIONS" => OwnStations, "AGENTARMYBUFFS" => NoArmyBuffs, "AGENTFEAR" => NoFear, "AGENTDMGSETTING" => NoDamageSetting, "AGENTWHIP" => PlayerWhip,
			"AGENTDODGE" => Dodges, "AGENTMANA" => PlayerMana, "AGENTLAVA" => PlayerLava, "AGENTUSESPEED" => UseSpeed, "AGENTHAZARDS" => Hazards, "AGENTMELEEHIT" => MeleeHit,
			"AGENTAUTONOMY" => NoAutonomy, "AGENTOFFICERS" => NoOfficers, "AGENTSERVICES" => PlayerServices, "AGENTHITBY" => HitBy,
			_ => throw new ArgumentException("no parity switch " + name),
		};
		public static void Set(string name, bool on)
		{
			switch (name)
			{
				case "AGENTFORMATION": NoFormation = on; break; case "FIGHTLOSING": FightLosing = on; break; case "AGENTIFRAMES": FullIFrames = on; break; case "AGENTRESPAWN": PlayerRespawn = on; break;
				case "AGENTDEATHDROP": DeathDrop = on; break; case "AGENTDROWN": Drown = on; break; case "AGENTARMORY": NoArmoryPotions = on; break; case "AGENTSTATIONS": OwnStations = on; break;
				case "AGENTARMYBUFFS": NoArmyBuffs = on; break; case "AGENTFEAR": NoFear = on; break; case "AGENTDMGSETTING": NoDamageSetting = on; break; case "AGENTWHIP": PlayerWhip = on; break;
				case "AGENTDODGE": Dodges = on; break; case "AGENTMANA": PlayerMana = on; break; case "AGENTLAVA": PlayerLava = on; break; case "AGENTUSESPEED": UseSpeed = on; break;
				case "AGENTHAZARDS": Hazards = on; break; case "AGENTMELEEHIT": MeleeHit = on; break;
				case "AGENTAUTONOMY": NoAutonomy = on; break; case "AGENTOFFICERS": NoOfficers = on; break; case "AGENTSERVICES": PlayerServices = on; break; case "AGENTHITBY": HitBy = on; break;
				default: throw new ArgumentException("no parity switch " + name);
			}
		}

		/// <summary>Times each rule acted for an agent body (the lab's A/B reads them).</summary>
		public static readonly Dictionary<string, long> Acted = new();
		public static void Hit(string name) { lock (Acted) Acted[name] = (Acted.TryGetValue(name, out long c) ? c : 0) + 1; global::Levy.Common.Movement.SwitchHits.Hit(name); }

		/// <summary>True for a levy record that is an agent body (its agent flag and the master switch), the record-side form of <c>SoldierNPC.AgentBodyOn</c>.</summary>
		public static bool IsAgent(global::Levy.Common.Soldiers.SoldierRecord r) => r != null && r.AgentMode && AgentSwitch.Master;
		/// <summary>True when NPC slot <paramref name="who"/> holds a live agent body.</summary>
		public static bool IsAgentNpc(int who) => who >= 0 && who < Main.maxNPCs && Main.npc[who].active && Main.npc[who].ModNPC is SoldierNPC s && s.AgentBodyOn;
		/// <summary>AGENTOFFICERS: true (and counted) when an officer's service must pass this body by: an agent body with the switch on.</summary>
		public static bool OfficerSkips(SoldierNPC s) { if (!NoOfficers || s == null || !s.AgentBodyOn) return false; Hit("AGENTOFFICERS"); return true; }

		// ---------------------------------------------------------------- AGENTRESPAWN
		private static MethodInfo _respawnTime; private static bool _respawnInit;
		/// <summary>The respawn wait a player dying where the body died gets: vanilla's own Player.GetRespawnTime run on the body's dummy, standing at the body (a boss within 4000 px adds 10 s in multiplayer; Expert and Master x1.5;
		/// For the Worthy doubles it with another player in the world). Falls back to Levy's when the method is missing.</summary>
		public static int RespawnTicks(SoldierNPC s)
		{
			Player d = s?.Dummy;
			if (d == null) return LevyConstants.RegularRespawnTicks;
			if (!_respawnInit) { _respawnInit = true; _respawnTime = typeof(Player).GetMethod("GetRespawnTime", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(bool) }, null); }
			if (_respawnTime == null) return LevyConstants.RegularRespawnTicks;
			var saved = d.Center;
			try { d.Center = s.NPC.Center; return Math.Max(1, (int)_respawnTime.Invoke(d, new object[] { false })); }
			catch (Exception) { return LevyConstants.RegularRespawnTicks; }
			finally { d.Center = saved; }
		}

		// ---------------------------------------------------------------- AGENTDEATHDROP
		/// <summary>The items a softcore (or journey) player's death drops from this bag, taken out of it: Player.KillMe drops every large gem (1522 to 1527, 3643), Player.DropCoins every coin stack but the part it keeps
		/// (half rounded down in Classic, a quarter rounded down in Expert, none in Master).</summary>
		public static List<Item> TakeSoftcoreDeathDrops(AgentInventory inv)
		{
			var drop = new List<Item>();
			for (int i = 0; i < AgentInventory.Slots && i < inv.Inventory.Length; i++)
			{
				Item it = inv.Inventory[i];
				if (it == null || it.IsAir || it.stack <= 0) continue;
				if ((it.type >= ItemID.LargeAmethyst && it.type <= ItemID.LargeDiamond) || it.type == ItemID.LargeAmber) { drop.Add(it.Clone()); inv.Inventory[i] = new Item(); continue; }
				if (!it.IsACoin) continue;
				int keep = it.stack / 2;
				if (Main.expertMode) keep = (int)(it.stack * 0.25);
				if (Main.masterMode) keep = 0;
				int lose = it.stack - keep;
				if (lose <= 0) continue;
				var d = it.Clone(); d.stack = lose; drop.Add(d);
				it.stack -= lose;
				if (it.stack <= 0) inv.Inventory[i] = new Item();
			}
			return drop;
		}
	}
}
