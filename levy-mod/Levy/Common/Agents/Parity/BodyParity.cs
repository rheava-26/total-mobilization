using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// THE PARITY LAYER, body side (docs/agents/player_capabilities.md, "Parity bridges / Body"). An agent body is a Levy NPC with Levy's brain; this folder gives it what a player gets from the same item, buff or setting,
	/// each as one bridge that names the vanilla / Calamity code it mirrors. Every bridge is gated by <see cref="On"/> (agent mode on AND the record is an agent record) and is inert otherwise: a normal levy never enters
	/// a Body* method (the seams in the soldier files are a single flag read), and with agent mode off the master switch is one bool.
	/// <para/>Files: BodyBuffs (every potion and buff through the real Player.UpdateBuffs / ModBuff.Update on the dummy, and the stats and perception flags that come out), BodyLava (lava and fire rules),
	/// BodySlots (accessory slots), BodyMana (a body's own mana for holdouts), BodyBoss (boss HP run option), BodyCalamity (the summoner penalty's held item, Calamity's per-player hooks).
	/// </summary>
	public static class BodyParity
	{
		/// <summary>True when this body is an agent body right now (agent mode on and an agent record). The only gate every bridge uses.</summary>
		public static bool On(SoldierNPC s) => s != null && s.Record != null && s.Record.AgentMode && !LabOff && AgentMode.On;
		public static bool On(SoldierRecord r) => r != null && r.AgentMode && !LabOff && AgentMode.On;

		/// <summary>Lab only (the perf A/B): every bridge reads as off, as for a normal levy.</summary>
		public static bool LabOff;

		/// <summary>Counters the lab reads.</summary>
		public static long BuffLoads, Captures, LavaTicks;

		/// <summary>Once a tick for each living agent body (AgentBodySystem.PostUpdateNPCs): a change in the helpful buffs asks for a stat pass at once; the lava rules.</summary>
		public static void Tick(SoldierNPC s)
		{
			if (!On(s)) return;
			BodyParityState st = s.Par ??= new BodyParityState();
			int sig = BodyBuffs.Signature(s.NPC);
			if (sig != st.BuffSig) { st.BuffSig = sig; s.StatsDirty = true; }
			BodyLava.Tick(s);
			BodyGravity.Tick(s, st);
			BodyCalamity.Tick(s, st);
			// Featherfall / slowFall (Player.Update: a falling player with slowFall is held to maxFallSpeed / 3): the NPC body has its own fall, capped here
			if (st.Perks.SlowFall && s.Dummy != null) { float cap = s.Dummy.maxFallSpeed / 3f; if (s.NPC.velocity.Y > cap && !s.NPC.wet) s.NPC.velocity.Y = cap; }
		}

		private static readonly Dictionary<int, BodyPerks> _perks = new();
		/// <summary>What the body's buffs and gear make it perceive and attract, refreshed with every stat pass (about once a second and on every buff change). A default (all false) when the levy is not an agent body.</summary>
		public static BodyPerks Perks(int levyId) => _perks.TryGetValue(levyId, out var p) ? p : default;
		internal static void SetPerks(int levyId, BodyPerks p) => _perks[levyId] = p;
		internal static void Clear() => _perks.Clear();
	}

	/// <summary>
	/// Perception and spawn flags read off the body's dummy Player after the real buff and equip passes (Player.findTreasure, detectCreature, dangerSense, nightVision, shine, biomeSight, gills, waterWalk, enemySpawns, calmed ...).
	/// The agent link's perception reads these through <see cref="BodyParity.Perks(int)"/>: Spelunker, Hunter, Dangersense and Night Owl change what the agent is shown; Battle and Calm are for the spawn code.
	/// </summary>
	public struct BodyPerks
	{
		/// <summary>Spelunker potion (or a Metal-Detector-style item): ore, chests and other treasure glow through walls (Player.findTreasure).</summary>
		public bool Spelunker;
		/// <summary>Hunter potion: enemies show through walls (Player.detectCreature).</summary>
		public bool Hunter;
		/// <summary>Dangersense potion: traps and hazards glow (Player.dangerSense).</summary>
		public bool Dangersense;
		/// <summary>Night Owl potion: the dark is seen in a wider light (Player.nightVision).</summary>
		public bool NightOwl;
		/// <summary>Shine potion / Miner's light: the body carries a light (Player.shine).</summary>
		public bool Shine;
		/// <summary>Biome Sight potion: biome-coloured tiles (Player.biomeSight).</summary>
		public bool BiomeSight;
		/// <summary>Gills: breathes water (Player.gills); Water Walking (Player.waterWalk).</summary>
		public bool Gills, WaterWalking;
		/// <summary>Featherfall (Player.slowFall): the body falls at a third of the fall speed (BodyParity.Tick); Gravitation (Player.gravControl) is a flag for the agent: flipping gravity is a player's key press, not built.</summary>
		public bool SlowFall, GravControl;
		/// <summary>Battle potion raises the spawn rate (Player.enemySpawns); Calming lowers it (Player.calmed). For the world side's spawn code.</summary>
		public bool Battle, Calm;
		/// <summary>Calamity's Zen (spawn rate way down) and Zerg (spawn rate way up) potions (CalamityPlayer.zen, zerg): for the world side's spawn code.</summary>
		public bool Zen, Zerg;
		/// <summary>Obsidian Skin: lava and fire proof; Fire walking (Hellstone and Meteorite do not burn).</summary>
		public bool LavaImmune, FireWalk;
	}

	/// <summary>Per-body parity state, held on the soldier (null for every normal levy).</summary>
	internal sealed class BodyParityState
	{
		/// <summary>Buff types this bridge put on the dummy's slots last pass (the dummy keeps modded buffs between passes; they are taken off at the start of the next).</summary>
		public int[] Loaded = new int[24]; public int LoadedN;
		public int PreLife, PreMana;
		public int LifeBonus, ManaBonus;
		/// <summary>Lava rules read off the dummy after the equip pass.</summary>
		public int GravDir = 1; public int CeilGoal = -1; public int LavaAllow; public bool LavaImmune, FireWalk, LavaRose, LavaProtectNow; public int LavaMax; public int LavaTime = -1; public int BuffSig;
		public BodyPerks Perks;
		/// <summary>The dummy wears a Trinket of Chi (BodyCalamity).</summary>
		public bool Chi;
	}
}

namespace Levy.Content.NPCs
{
	public partial class SoldierNPC
	{
		internal global::Levy.Common.Agents.Parity.BodyParityState Par;
		/// <summary>Agent-body parity is on for this body (a flag read for a normal levy).</summary>
		internal bool ParityOn => Record != null && Record.AgentMode && !global::Levy.Common.Agents.Parity.BodyParity.LabOff && global::Levy.Common.Agents.Link.AgentMode.On;
	}
}
