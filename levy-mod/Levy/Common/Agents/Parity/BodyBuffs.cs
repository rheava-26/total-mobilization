using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// BODY BUFFS (G6): every potion, food and buff on an agent body goes through the game's own buff update, so it does what it does to a player and no hand-made table decides which ones count.
	/// Mirrors: <c>Player.UpdateBuffs</c> (the vanilla per-buff switch: Ironskin, Regeneration, Swiftness, Endurance, Lifeforce, Heartreach, Wrath, Rage, Inferno, Titan, Archery, Magic Power, Summoning, Obsidian Skin, Featherfall,
	/// Gravitation, Battle, Spelunker, Shine, Night Owl, Hunter, Gills, Water Walking, Warmth, Well Fed ...) and <c>BuffLoader.Update</c> / <c>ModBuff.Update(Player, ref int)</c> (Calamity's potions: Bounding, Soaring, Zen, Zerg, Calcium ...
	/// which raise flags on the CalamityPlayer that its later hooks read; the gear frame runs those hooks right after).
	/// <para/>How: the body's buffs live on the NPC (that is where the clock runs and where potions land). At the start of the gear frame's buff pass (<c>SoldierNPC.BuffPass</c>, the place Player.Update calls UpdateBuffs: after
	/// ResetEffects, before the equips) the helpful ones (not debuffs, pets, stations or this mod's own, which keep their hand-made handlers) are copied onto the dummy's buff slots, and the real UpdateBuffs runs.
	/// What it leaves on the dummy is the body's stats: Defense, endurance, move speed, jump, wings, damage / crit / speed per class, minion slots are read from the dummy as for every levy; this class carries what the levy keeps
	/// elsewhere: life regeneration (inside Player.lifeRegen, read by Levy's regeneration pass), max life and max mana bonuses (Lifeforce) on the record, lava and fire flags (BodyLava), and perception / spawn flags (<see cref="BodyPerks"/>).
	/// Inert for a normal levy: nothing here is reached (SoldierNPC.ParityOn is false).
	/// </summary>
	public static class BodyBuffs
	{
		private static HashSet<int> _skip;

		/// <summary>Vanilla buffs a station or a marker gives a levy through its station flags (StationBuffSystem.Apply): applying them here too would count twice.</summary>
		private static HashSet<int> Skip()
		{
			if (_skip != null) return _skip;
			_skip = new HashSet<int> { BuffID.Campfire, BuffID.HeartLamp, BuffID.Sunflower, BuffID.Honey, BuffID.StarInBottle, BuffID.Sharpened, BuffID.AmmoBox, BuffID.Clairvoyance, BuffID.Bewitched, BuffID.WarTable, BuffID.SugarRush, BuffID.CatBast, BuffID.PotionSickness };
			return _skip;
		}

		private static bool[] _generic; private static bool _genBuilt;
		/// <summary>True when buff <paramref name="type"/> runs through the real buff update on an agent body: a helpful buff (not a debuff, pet or light pet), not a station marker, not one of this mod's own buffs (their stat side is
		/// hand-made and kept), not a team-item buff (TeamItems.ApplyStatBuff runs those already).</summary>
		public static bool Generic(int type)
		{
			if (type <= 0 || type >= BuffLoader.BuffCount) return false;
			if (!_genBuilt) Build();
			return _generic[type];
		}

		private static void Build()
		{
			int n = BuffLoader.BuffCount; _generic = new bool[n]; var skip = Skip();
			for (int t = 1; t < n; t++)
			{
				if (Main.debuff[t] || Main.lightPet[t] || Main.vanityPet[t] || (t < BuffID.Sets.BasicMountData.Length && BuffID.Sets.BasicMountData[t] != null) || skip.Contains(t) || global::Levy.Common.Team.TeamItems.StatBuffs.Contains(t)) continue;
				if (t >= BuffID.Count) { ModBuff mb = BuffLoader.GetBuff(t); if (mb == null || mb.Mod.Name == "Levy") continue; }
				_generic[t] = true;
			}
			_genBuilt = true;
		}

		/// <summary>The body carries at least one buff that runs through the real update (a cheap scan of its buff slots).</summary>
		public static bool Has(NPC n)
		{
			for (int i = 0; i < NPC.maxBuffs; i++) if (n.buffTime[i] > 0 && Generic(n.buffType[i])) return true;
			return false;
		}

		/// <summary>A signature of the generic buffs the body carries: a change (one added, one run out) makes the stat pass run again.</summary>
		public static int Signature(NPC n)
		{
			int h = 17;
			for (int i = 0; i < NPC.maxBuffs; i++) if (n.buffTime[i] > 0 && Generic(n.buffType[i])) h = h * 31 + n.buffType[i];
			return h;
		}

		internal static void Load(SoldierNPC s, Player d)
		{
			BodyParityState st = s.Par ??= new BodyParityState();
			BodyParity.BuffLoads++;
			// the dummy keeps a mod's buffs between passes (the vanilla ones are cleared by the pass itself): take off what this bridge put there last time
			for (int k = 0; k < st.LoadedN; k++) { int i = d.FindBuffIndex(st.Loaded[k]); if (i >= 0) d.DelBuff(i); }
			st.LoadedN = 0;
			NPC n = s.NPC;
			for (int i = 0; i < NPC.maxBuffs; i++)
			{
				int type = n.buffType[i], time = n.buffTime[i];
				if (time <= 0 || !Generic(type)) continue;
				int slot = -1;
				for (int j = 0; j < d.buffType.Length; j++) if (d.buffType[j] <= 0) { slot = j; break; }
				if (slot < 0) break;
				d.buffType[slot] = type; d.buffTime[slot] = Math.Max(2, time);
				if (st.LoadedN < st.Loaded.Length) st.Loaded[st.LoadedN++] = type;
			}
			st.PreLife = d.statLifeMax2; st.PreMana = d.statManaMax2;
		}

		/// <summary>After the buff update: the max life and max mana the buffs gave (Lifeforce's +20%) go onto the record, where the body's maximum is read.</summary>
		internal static void AfterUpdate(SoldierNPC s, Player d)
		{
			BodyParityState st = s.Par; if (st == null || s.Record == null) return;
			if (d.mount != null && d.mount.Active) d.mount.Dismount(d); // a modded mount buff (Calamity's) calls SetMount on the dummy: a body rides nothing
			st.LifeBonus = Math.Max(0, d.statLifeMax2 - st.PreLife);
			st.ManaBonus = Math.Max(0, d.statManaMax2 - st.PreMana);
			s.Record.ParityLifeBonus = st.LifeBonus; s.Record.ParityManaBonus = st.ManaBonus;
		}

		/// <summary>After the equips and the potion pass: the flags the whole player pipeline (gear and buffs) left on the dummy that the body or its agent reads.</summary>
		internal static void Capture(SoldierNPC s, Player d)
		{
			BodyParityState st = s.Par ??= new BodyParityState();
			BodyParity.Captures++;
			var p = new BodyPerks
			{
				Spelunker = d.findTreasure, Hunter = d.detectCreature, Dangersense = d.dangerSense, NightOwl = d.nightVision, Shine = d.HasBuff(BuffID.Shine), BiomeSight = d.biomeSight,
				Gills = d.gills, SlowFall = d.slowFall, GravControl = d.gravControl || d.gravControl2, WaterWalking = d.waterWalk || d.waterWalk2, Battle = d.enemySpawns, Calm = d.calmed, Zen = BodyCalamity.Flag(d, "zen"), Zerg = BodyCalamity.Flag(d, "zerg"), LavaImmune = d.lavaImmune, FireWalk = d.fireWalk,
			};
			BodyCalamity.Capture(s, d, st);
			st.Perks = p; BodyParity.SetPerks(s.Record.Id, p);
			st.LavaImmune = d.lavaImmune; st.FireWalk = d.fireWalk; st.LavaRose = d.lavaRose; st.LavaMax = d.lavaMax;
			if (st.LavaTime < 0 || st.LavaTime > st.LavaMax) st.LavaTime = st.LavaMax;
		}
	}
}

namespace Levy.Content.NPCs
{
	using BodyBuffs = global::Levy.Common.Agents.Parity.BodyBuffs;
	using BodyParityState = global::Levy.Common.Agents.Parity.BodyParityState;
	public partial class SoldierNPC
	{
		/// <summary>The agent body's buffs run through the real update in this frame (the gear frame is the one that is running: GearUpkeep.Body is this body).</summary>
		private bool ParityInFrame => ParityOn && ReferenceEquals(GearUpkeep.Body, this);
		/// <summary>The stat pass must be a gear frame: an agent body carrying a buff the real update runs.</summary>
		private bool ParityBuffFrame => ParityOn && BodyBuffs.Has(NPC);
		internal void ParityBuffLoad(Player d) { if (ParityOn) BodyBuffs.Load(this, d); }
		internal void ParityBuffAfter(Player d) { if (ParityOn && Par != null) BodyBuffs.AfterUpdate(this, d); }
	}
}
