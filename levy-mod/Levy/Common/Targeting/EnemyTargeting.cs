using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
using Levy.Common.Boss;
using Levy.Common.Config;
using Levy.Common.Globals;
using Levy.Common.Officers;
using Levy.Common.Systems;
using Levy.Common.Util;
using Levy.Content.NPCs;

namespace Levy.Common.Targeting
{
	/// <summary>
	/// Enemy → soldier targeting. OWNED BY THE TARGETING AGENT.
	///
	/// Vanilla enemies only ever target players (NPC.TargetClosest / TargetClosestUpgraded scan Main.player[0..254]; the 300+ NPC-target
	/// scheme is honoured only by AIs that call GetTargetData()). Two mechanisms make them chase soldier bodies:
	///  * SWAP (default, styles in LevyConstants.Targeting.SwapAiStyles): after the vanilla search we set npc.target = 255 (the vanilla
	///    null-player slot and "no target" sentinel) and, for the duration of that NPC's AI call, put the soldier's free-standing Dummy
	///    Player into Main.player[255] (PreAI/PostAI). Every Main.player[target] read inside the AI then sees the soldier. Verified in
	///    NPC.cs: Fighters (3) re-run TargetClosest each tick via "target == 255 || !active"; Slimes (1) via their jump cadence; Demon eyes (2),
	///    Casters (8), Bats (14), Vultures (17), Antlions (19) call TargetClosest every tick; Worms (6), Piranhas (16), Jellyfish (18),
	///    Hovering fighters (22), Mimics (25), Spiders (40), Flying fish (44) re-check on "target == 255 || dead"; none of them uses GetTargetData.
	///  * NATIVE (types with NPCID.Sets.UsesNewTargetting: Old One's Army fighters/flyers/dark mages, Goblin Shark, Queen Bee's bees):
	///    npc.target = soldier.WhoAmIToTargettingIndex (whoAmI + 300); their AI reads GetTargetData(), which resolves NPC targets. Those AIs
	///    search through NPCUtils.TargetClosestOldOnesInvasion / TargetClosestNonBees / TargetClosestCommon, so those are detoured too.
	/// Flying (5, Eater of Souls, Hornets…) is GetTargetData-based but reads Main.player[target] unguarded, so neither mechanism is safe; it is excluded
		/// (details beside LevyConstants.Targeting.SwapAiStyles; only Queen Bee's bees, which carry UsesNewTargetting, take the native route).
		/// STICKY TARGETS: many swap-style AIs (Worms incl. the Wyvern, Piranhas, Jellyfish, Mimics, Spiders, Flying fish) only call TargetClosest when
		/// target == 255 or the target is dead. An enemy whose first search was won by the player (every soldier was farther than player distance + |aggro|,
		/// or none was alive yet) therefore kept that player forever. EnemyTargetingGlobalNPC.PreAI re-runs the search for every allowlisted enemy about once
		/// a second (staggered by whoAmI) so a de-aggroed player sheds such enemies onto the army as soon as a soldier wins the comparison.
	/// Bosses, ShouldBeCountedAsBoss types, realLife parts of bosses and known boss segments are never allowlisted (the boss rule owns them),
	/// except once BossesTargetSoldiers is on AND that boss type has been defeated in this world (BossDownedSystem): a first kill is always solo.
	/// An unlocked boss then takes the swap for any AI style that is not swap-unsafe (BossSwapIncompatibleAiStyles), or the native route for UsesNewTargetting types.
	/// Boss parts that carry neither a boss flag nor realLife (Moon Lord's True Eyes, Skeletron's hands…) are recognised through LevyConstants.BossParts and take the same gate.
	/// SPREAD: Compete first decides army or commander, then which soldier; see <see cref="AggroSpread"/> for how a horde is fanned out over the army instead of stacking on the nearest man.
	/// </summary>
	public static class EnemyTargeting
	{
		/// <summary>
		/// Live soldier bodies and active officers this tick (rebuilt in EnemyTargetingSystem.PreUpdateNPCs on every netmode; NPC AI runs on clients too).
		/// Public so a companion mod can append its own <see cref="ITargetBody"/> instances (e.g. Mechanization's turrets and combat drones) AFTER this
		/// system has rebuilt the list and before NPC AI runs — a mod that sorts after Levy does exactly that in its own PreUpdateNPCs.
		/// </summary>
		public static readonly List<ITargetBody> Bodies = new(64);
		private static readonly HashSet<int> _swapStyles = new(LevyConstants.Targeting.SwapAiStyles);
		private static readonly HashSet<int> _nativeStyles = new(LevyConstants.Targeting.NativeAiStyles);
		private static readonly HashSet<int> _swapIncompatible = new(LevyConstants.Targeting.SwapIncompatibleAiStyles);
		private static readonly HashSet<int> _bossParts = new(LevyConstants.Targeting.BossPartTypes);
		private static readonly HashSet<int> _swapExcludedTypes = new(LevyConstants.Targeting.SwapExcludedTypes);
		private static readonly HashSet<int> _bossSwapIncompatible = new(LevyConstants.Targeting.BossSwapIncompatibleAiStyles);
		/// <summary>LEVY_EOLFLY=0 keeps Empress-style bosses off the flyer slot (A/B switch for labs).</summary>
		internal static readonly bool BossFlyerOn = Environment.GetEnvironmentVariable("LEVY_EOLFLY") != "0";
		private static readonly HashSet<int> _bossFlyerSlotStyles = new(LevyConstants.Targeting.BossFlyerSlotAiStyles);
		private static readonly HashSet<int> _eventTowers = new(LevyConstants.Targeting.EventTowerTypes);

		// Scratch for one Compete call: the soldiers in reach, as (index into Bodies, NPC index, weighted distance). Compete is never re-entered, so one set is enough.
		private static float[] _candD = new float[64];
		private static int[] _candNpc = new int[64];
		private static int[] _candSlot = new int[64];

		// ---- the slot-255 swap ----
		private static Player _backup;
		private static bool _swapped;
		private static int _swapSlot = SoldierNPC.DummySlot;
		/// <summary>
		/// The slot a Flying-AI enemy's target is swapped into. GetTargetData() (all of AI_005) treats target 255 as "no target", so those enemies get the soldier's dummy in the LAST REAL player slot
		/// for the one AI call instead (and target 254). The slot is only used while it is empty (no 255th player online). Vanilla's own search would see the dummy there, so it is pulled out
		/// before every search (<see cref="PreSearch"/>); PostAI hands the enemy back target 255 so everything outside the AI call still reads "locked on a soldier".
		/// </summary>
		internal const int FlyerSlot = SoldierNPC.DummySlot - 1;
		private static Player _null254;
		internal static bool FlyerSlotUsable => (_swapped && _swapSlot == FlyerSlot) || (Main.player[FlyerSlot] != null && !Main.player[FlyerSlot].active);
		/// <summary>The slot this enemy's soldier target is swapped into.</summary>
		internal static int SlotFor(NPC npc) => UsesFlyerSlot(npc) && FlyerSlotUsable ? FlyerSlot : SoldierNPC.DummySlot;
		/// <summary>An enemy whose AI reads its target only through GetTargetData(): Flying-AI enemies and the boss styles in <see cref="LevyConstants.Targeting.BossFlyerSlotAiStyles"/> (Empress of Light).</summary>
		internal static bool UsesFlyerSlot(NPC npc) => NativeBehindCalamityOverride(npc) || (!UsesNativeTargeting(npc) && (npc.aiStyle == NPCAIStyleID.Flying || _bossFlyerSlotStyles.Contains(npc.aiStyle) || TargetReadScan.Reads(npc)));
		/// <summary>Before any vanilla target search: a dummy parked in the flyer slot would be found as a real player.</summary>
		private static void PreSearch() { if (_swapped && _swapSlot != SoldierNPC.DummySlot) Unswap(); }
		/// <summary>The Player instance that legitimately lives in Main.player[255] (vanilla null player). Captured whenever the slot is in its normal state.</summary>
		private static Player _nullPlayer;
		private static LevyConfig _cfg;

		internal static bool Enabled => (_cfg ??= LevyConfig.Get) != null && (_cfg.EnemiesTargetSoldiers || Potions.SpectatorPlayer.AnyActive); // a Spectator opts in to "my army fights this"
		internal static void RefreshConfig() => _cfg = LevyConfig.Get;

		/// <summary>Soldier body (live) that this enemy is locked on, or null.</summary>
		public static SoldierNPC SoldierTargetOf(NPC npc) => npc == null || !npc.active ? null : LiveBody(LevyNpcData.Of(npc).SoldierTarget);

		/// <summary>
		/// Live target body at an NPC index: a soldier, a summoned unit, or an active officer (a conscripted town NPC); null when the slot is
		/// empty or reused. Soldier-only callers (loot credit, minions, projectile tags) keep using <see cref="LiveBody"/>.
		/// </summary>
		public static ITargetBody LiveTarget(int npcIndex)
		{
			if (npcIndex < 0 || npcIndex >= Main.maxNPCs) return null;
			NPC npc = Main.npc[npcIndex];
			if (!npc.active) return null;
			if (npc.ModNPC is SoldierNPC s) return s.Record != null && s.IsAlive ? s : null;
			if (npc.ModNPC is Content.NPCs.SummonedUnitNPC u) return u.IsAlive ? u : null; // so an enemy sticks to a summoned unit without re-acquiring every tick
			if (npc.TryGetGlobalNPC(out Content.NPCs.ConjuredGlobalNPC conj) && conj.Active) return conj.IsAlive ? conj : null; // ...and to a creature an officer conjured
			// A companion mod's own body (a Mechanization turret or combat drone): any ModNPC that implements ITargetBody resolves here, so an enemy locked
			// on it is re-resolved each tick exactly as it is for a summoned unit. Reached only for external types — every Levy body is handled above.
			if (npc.ModNPC is ITargetBody ext) return ext.IsAlive ? ext : null;
			return OfficerSystem.Instance.BodyOf(npc);
		}

		/// <summary>Live soldier body at an NPC index, or null (guards reuse of the slot by another NPC).</summary>
		public static SoldierNPC LiveBody(int npcIndex)
		{
			if (npcIndex < 0 || npcIndex >= Main.maxNPCs) return null;
			NPC npc = Main.npc[npcIndex];
			if (!npc.active || npc.ModNPC is not SoldierNPC s || s.Record == null || !s.IsAlive) return null;
			return s;
		}

		/// <summary>True for types whose AI resolves 300+ NPC targets through GetTargetData() (vanilla marks them in UsesNewTargetting). Not while Calamity's override AI drives them (<see cref="NativeBehindCalamityOverride"/>).</summary>
		public static bool UsesNativeTargeting(NPC npc) => VanillaNative(npc.type) && !NativeBehindCalamityOverride(npc);

		private static bool VanillaNative(int type) => type >= 0 && type < NPCID.Sets.UsesNewTargetting.Length && NPCID.Sets.UsesNewTargetting[type];

		/// <summary>
		/// A native-targeting type (Deerclops, Queen Bee's bees) whose AI Calamity replaced. The replacement indexes Main.player[NPC.target] without a range check (Deerclops' shadow-hand lines, the bees' steering), so
		/// a 300+ NPC-target index throws IndexOutOfRange every tick (Deerclops then never finished an AI pass and despawned). It takes the flyer slot, like the Empress: a real player index (254) holding the soldier's dummy
		/// for the AI call, which GetTargetData() also resolves as a player.
		/// </summary>
		/// <remarks>
		/// Also every MODDED type that carries UsesNewTargetting unless <see cref="LevyConstants.Targeting.NativeSafeModdedTypes"/> names it (<see cref="ModdedNativeUnproven"/>): the native route hands the AI a target index of 300 and up, and any AI of a mod
		/// that indexes Main.player[NPC.target] (a boss that falls back to its own TargetClosest and then reads the player) throws on it every tick. A real player index holding the soldier's dummy is what such an AI can read.
		/// </remarks>
		internal static bool NativeBehindCalamityOverride(NPC npc) => VanillaNative(npc.type) && (CalamityTargetingCompat.OverrideBound(npc) || ModdedNativeUnproven(npc.type));

		/// <summary>A modded NPC type with UsesNewTargetting that nobody has proven reads its target only through GetTargetData(): it takes the flyer slot, not the 300+ index.</summary>
		/// <summary>LEVY_MODDEDNATIVE=1 gives every modded UsesNewTargetting type the native 300+ route again (A/B switch for the lab: what that route does to a boss that indexes Main.player[NPC.target]).</summary>
		private static readonly bool _moddedNativeOld = Environment.GetEnvironmentVariable("LEVY_MODDEDNATIVE") == "1";
		internal static bool ModdedNativeUnproven(int type)
		{
			if (type < NPCID.Count || !VanillaNative(type) || _moddedNativeOld) return false;
			ModNPC mn = NPCLoader.GetNPC(type);
			return mn == null || !LevyConstants.Targeting.NativeSafeModdedTypes.Contains(mn.Mod.Name + "/" + mn.Name);
		}

		/// <summary>
		/// Calamity's Draedon (the non-combat NPC that offers the Exo Mech choice). He always targets the real summoning player: his AI reads Main.player[npc.target] for the choice (the selection UI is opened on that player),
		/// the introduction and his hover, so a levy in his slot would make the choice impossible. Never lent a levy, never swapped, on every summon. The Exo Mechs he summons are not exempt (their army targeting is unchanged).
		/// </summary>
		internal static bool IsDraedon(NPC npc) => npc != null && npc.ModNPC != null && npc.ModNPC.Name == "Draedon" && npc.ModNPC.Mod.Name == "CalamityMod";
		/// <summary>Self-check switch: false puts Draedon back under the normal rules (the world check watches what that did).</summary>
		internal static bool DraedonExempt = true;

		/// <summary>Config on, not friendly, not a boss or boss part (unless its boss type is unlocked), and an AI style we verified against the chosen mechanism.</summary>
		public static bool IsAllowlisted(NPC npc)
		{
			if (npc == null || !npc.active || !Enabled) return false;
			if (npc.friendly || npc.townNPC || npc.ModNPC is SoldierNPC) return false;
			if (DraedonExempt && IsDraedon(npc)) return false;
			if (HoldFire.Any && HoldFire.Holds(npc)) return false; // a choice is open on it: it keeps facing the player whose choice it is
			int type = npc.type;
			if (type == NPCID.WallofFlesh && Agents.Parity.ParityWall.MouthOnAgent(npc)) return true; // PARITY: the wall's mouth chose an agent body as it chooses a Horrified player (ParityWall)
			if (type == NPCID.WallofFlesh && WofKinOn && !WofMouthSwaps && WallHasPlayerToWalkAt(npc)) return false; // the wall's walk stays on the real player; its eyes, Hungry and Leeches are what the army draws
			// Lunar Pillars: boss-class, but they only spawn event attacks (AI 94 reads Main.player[target] directly, swap-safe), so they take the swap without the boss unlock.
			if (_eventTowers.Contains(type)) return true;
			if (npc.boss) return BossAllowlisted(npc);
			if (type < 0 || type >= NPCID.Sets.ShouldBeCountedAsBoss.Length) return false;
			if (NPCID.Sets.ShouldBeCountedAsBoss[type] || _bossParts.Contains(type)) return BossAllowlisted(npc);
			if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].boss) return BossAllowlisted(npc);
			// Parts with neither boss nor realLife (Skeletron hands, Prime limbs, Golem fists, Moon Lord's True Eyes…) resolve to their boss through LevyConstants.BossParts.
			if (BossRule.IsMainBoss(LevyUtil.RootNpc(npc))) return BossAllowlisted(npc);
			int style = npc.aiStyle;
			if (UsesNativeTargeting(npc)) return _nativeStyles.Contains(style) || ConfigAllows(style);
			if (_swapExcludedTypes.Contains(type)) return false;
			if (NativeBehindCalamityOverride(npc)) return FlyerSlotUsable; // a native type Calamity's override drives (the bees): the flyer slot, as for every other Flying-AI enemy
			// A boss's own minions (Servants of Cthulhu, Brain's Creepers) go after the army exactly when their boss does (config + boss already beaten, or a Spectator on a beaten boss), never earlier:
			// the first kill of every boss is solo. Their AIs read Main.player[target] only, so they take the swap (Servants through the flyer slot, see <see cref="FlyerSlot"/>).
			NPC owner = MinionBoss(npc);
			if (owner != null) return BossAllowlisted(owner) && (!UsesFlyerSlot(npc) || FlyerSlotUsable);
			// Its boss is gone (killed while the worms it spawned are still alive: Calamity's Perforator Hive leaves its worms): the add keeps the army as its target once that boss type is beaten and the army may draw it,
			// instead of falling back to the hidden commander and digging away for lack of a target.
			if (KinOn && npc.ModNPC != null)
			{
				var od = LevyNpcData.Of(npc);
				if (od.BossOwner >= 0 && od.OwnerType >= 0 && ((BossDownedSystem.IsTypeDowned(od.OwnerType) && (Potions.SpectatorPlayer.AnyActive || ((_cfg ??= LevyConfig.Get) != null && _cfg.BossesTargetSoldiers))) || Agents.Parity.ParityTargeting.BossOpen(npc)) && style != NPCAIStyleID.Flying) return !TargetReadScan.Reads(npc) || FlyerSlotUsable;
			}
			// Flying AI (Eater of Souls, hornets, meteor heads, probes, moths...) reads its target through GetTargetData(), which rejects slot 255, so it takes the flyer slot instead.
			if (style == NPCAIStyleID.Flying) return FlyerSlotUsable;
			if (_swapIncompatible.Contains(style)) return false;
			return _swapStyles.Contains(style) || ConfigAllows(style);
		}

		private static int _lentWall = -1, _lentWallTarget;
		/// <summary>The wall's mouth reads as targeting this slot until <see cref="ReturnWallTarget"/>.</summary>
		internal static void LendWallTarget(int slot)
		{
			int w = Main.wofNPCIndex;
			if (w < 0 || w >= Main.maxNPCs || !Main.npc[w].active || Main.npc[w].type != NPCID.WallofFlesh || _lentWall >= 0) return;
			_lentWall = w; _lentWallTarget = Main.npc[w].target; Main.npc[w].target = slot;
		}
		internal static void ReturnWallTarget()
		{
			if (_lentWall < 0) return;
			if (Main.npc[_lentWall].active && Main.npc[_lentWall].type == NPCID.WallofFlesh) Main.npc[_lentWall].target = _lentWallTarget;
			_lentWall = -1;
		}

		/// <summary>A live, visible (not Spectator) player in the Underworld for the wall to walk at.</summary>
		private static bool WallHasPlayerToWalkAt(NPC wall)
		{
			for (int i = 0; i < Main.maxPlayers; i++)
			{
				Player p = Main.player[i];
				if (p.active && !p.dead && !p.ghost && !Potions.SpectatorPlayer.IsSpectator(p) && p.Center.Y / 16f >= Main.UnderworldLayer - 40) return true;
			}
			return false;
		}

		/// <summary>LEVY_KINTARGET=0 turns the boss-owner rule off (A/B switch for measuring).</summary>
		/// <summary>LEVY_WOFKIN=0 turns the Wall of Flesh's Hungry / Leech / eye rules off (A/B switch for measuring).</summary>
		internal static readonly bool WofKinOn = Environment.GetEnvironmentVariable("LEVY_WOFKIN") != "0";
		/// <summary>LEVY_WOFMOUTH=1: the mouth is picked off the commander like any boss (the old behaviour); default 0 = the wall keeps walking at the real player and only its eyes, Hungry and Leeches take the army.</summary>
		internal static readonly bool WofMouthSwaps = Environment.GetEnvironmentVariable("LEVY_WOFMOUTH") == "1";
		internal static readonly bool KinOn = Environment.GetEnvironmentVariable("LEVY_KINTARGET") != "0";
		/// <summary>The boss a minion belongs to while that boss is alive: any modded NPC a live boss spawned (<see cref="LevyNpcData.BossOwner"/>), Creepers to the Brain of Cthulhu (NPC.crimsonBoss), Servants of Cthulhu to the Eye of Cthulhu. Null for everything else.</summary>
		internal static NPC MinionBoss(NPC npc)
		{
			// A modded NPC a live boss spawned (Calamity's King Slime jewel, the Slime God Paladins and their splits): its AI picks targets its own way and no AI-style table can vouch for it, so it follows its boss's rule and the army draws it exactly when it draws the boss.
			// Vanilla minions keep the verified-style route below.
			int ow = KinOn && npc.ModNPC != null ? LevyNpcData.Of(npc).BossOwner : -1;
			if (ow >= 0 && ow < Main.maxNPCs) { NPC o = Main.npc[ow]; if (o.active && (o.boss || NPCID.Sets.ShouldBeCountedAsBoss[o.type])) return o; }
			if (npc.type == NPCID.Creeper)
			{
				int b = NPC.crimsonBoss;
				return b >= 0 && b < Main.maxNPCs && Main.npc[b].active && Main.npc[b].type == NPCID.BrainofCthulhu ? Main.npc[b] : null;
			}
			if (WofKinOn && (npc.type == NPCID.TheHungry || npc.type == NPCID.TheHungryII || npc.type == NPCID.LeechHead || npc.type == NPCID.LeechBody || npc.type == NPCID.LeechTail))
			{
				// The Wall of Flesh's own Hungry and Leeches go after the army exactly when their wall does.
				int w = Main.wofNPCIndex;
				return w >= 0 && w < Main.maxNPCs && Main.npc[w].active && Main.npc[w].type == NPCID.WallofFlesh ? Main.npc[w] : null;
			}
			if (npc.type != NPCID.ServantofCthulhu) return null;
			if (_eocStamp != Main.GameUpdateCount)
			{
				_eocStamp = Main.GameUpdateCount; _eocIdx = -1;
				for (int i = 0; i < Main.maxNPCs; i++) if (Main.npc[i].active && Main.npc[i].type == NPCID.EyeofCthulhu) { _eocIdx = i; break; }
			}
			return _eocIdx >= 0 && Main.npc[_eocIdx].active && Main.npc[_eocIdx].type == NPCID.EyeofCthulhu ? Main.npc[_eocIdx] : null;
		}
		private static uint _eocStamp = uint.MaxValue; private static int _eocIdx = -1;

		/// <summary>Opt-in: BossesTargetSoldiers is on and this boss (or the boss it belongs to) has been defeated in this world.</summary>
		public static bool BossAggroUnlocked(NPC npc)
		{
			if (!BossDownedSystem.IsBossDowned(npc)) return false; // the first kill of every boss is solo, spectating or not
			return Potions.SpectatorPlayer.AnyActive || ((_cfg ??= LevyConfig.Get) != null && _cfg.BossesTargetSoldiers); // a Spectator overrides the config for a downed boss
		}

		/// <summary>True for a boss that this world has not seen die yet (a boss-class NPC the first-kill rule applies to). Lunar Pillars are not bosses for this rule.</summary>
		public static bool IsUndownedBoss(NPC npc)
		{
			if (npc == null || !npc.active || npc.friendly || npc.townNPC) return false;
			int type = npc.type;
			if (type < 0 || type >= NPCID.Sets.ShouldBeCountedAsBoss.Length) return false;
			if (_eventTowers.Contains(type)) return false;
			if (!npc.boss && !NPCID.Sets.ShouldBeCountedAsBoss[type]) return false;
			return !BossDownedSystem.IsBossDowned(npc);
		}

		/// <summary>The first active undowned boss, or null. Used to refuse a Spectator potion and to end the buff.</summary>
		public static NPC FindUndownedBoss()
		{
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (n.active && (n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type]) && IsUndownedBoss(n)) return n;
			}
			return null;
		}

		/// <summary>True when a Spectator should be hidden from this NPC's search: never from an undowned boss (it sees the commander like any player). Every other NPC, boss minions included, never sees a Spectator; a boss minion follows its boss's targeting rule through <see cref="LevyNpcData.BossOwner"/> (<see cref="MinionBoss"/>), so it finds levies to target instead of an empty world.</summary>
		internal static bool HidesSpectatorFrom(NPC npc) => !IsUndownedBoss(npc);

		/// <summary>
		/// A boss, a boss part or segment, or something a boss spawned (its minions and their children: <see cref="LevyNpcData.BossOwner"/>, marked on spawn). Unlike <see cref="IsAllowlisted"/>'s guards this is
		/// a plain classification: it says nothing about whether the army may target it.
		/// </summary>
		internal static bool IsBossClass(NPC npc)
		{
			if (npc == null || !npc.active || npc.friendly || npc.townNPC) return false;
			int type = npc.type;
			if (type < 0 || type >= NPCID.Sets.ShouldBeCountedAsBoss.Length) return false;
			if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[type] || _bossParts.Contains(type)) return true;
			if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].active && Main.npc[npc.realLife].boss) return true;
			return LevyNpcData.Of(npc).BossOwner >= 0;
		}

		/// <summary>
		/// A boss, boss part or boss segment (the four exclusion guards of <see cref="IsAllowlisted"/>) that the army may draw. Needs the unlock; then any AI style
		/// works through the swap except the swap-unsafe ones. Native types (Deerclops, Betsy) keep the native route, whatever their style.
		/// </summary>
		private static bool BossAllowlisted(NPC npc)
		{
			if (!BossAggroUnlocked(npc) && !Agents.Parity.ParityTargeting.BossOpen(npc)) return false; // PARITY: an agent body is a player: no first-kill-is-solo rule for it (CompeteCore then offers an unbeaten boss only agent bodies)
			// The commander (every real player) is dead or gone. The unlock above already says this boss type was beaten before: it keeps fighting the levies, but only while one stands within
			// LostFightLeashTiles of it (a worm: of its head or its tail). With none that close the fight is over: the boss is not handed to the army, its own AI sees no live player, leaves and despawns as it does with no levies.
			// An unbeaten boss never gets here (no unlock), so it always leaves. Drones and turrets never count (LevyWithin skips machines).
			if (LostFightOn && !AnyLivePlayer() && !LevyWithin(npc, LevyConstants.Targeting.LostFightLeashPx)) return false;
			// Skeletron / Skeletron Prime must not be drawn onto the army once it is daytime: they enrage lethally at dawn and would
			// endlessly massacre the deathless, respawning soldiers. At day they fight the commander as vanilla and despawn on vanilla's terms.
			if (BossPersistenceGlobalNPC.IsDaytimeExcluded(npc)) return false;
			if (UsesNativeTargeting(npc)) return true;
			int style = npc.aiStyle;
			if (_bossFlyerSlotStyles.Contains(style) || NativeBehindCalamityOverride(npc) || TargetReadScan.Reads(npc)) return BossFlyerOn && FlyerSlotUsable && !_swapExcludedTypes.Contains(npc.type);
			return !_swapIncompatible.Contains(style) && !_bossSwapIncompatible.Contains(style) && !_swapExcludedTypes.Contains(npc.type);
		}

		/// <summary>Chest mimic (aiStyle 25) or biome Big Mimic (87) still waiting disguised: ai[0] == 0 until a target comes close or it is hurt.</summary>
		public static bool IsDisguisedMimic(NPC npc) => npc != null && (npc.aiStyle == NPCAIStyleID.Mimic || npc.aiStyle == NPCAIStyleID.BiomeMimic) && npc.ai[0] == 0f;

		private static bool ConfigAllows(int style)
		{
			var extra = _cfg?.ExtraTargetingAiStyles;
			return extra != null && extra.Contains(style);
		}

		// =====================================================================================================
		// Detours. Each calls the vanilla search first, then lets the nearest live soldier compete with vanilla's pick.
		// =====================================================================================================
		internal static void Hook()
		{
			On_NPC.TargetClosest += TargetClosest_Detour;
			On_NPC.TargetClosestUpgraded += TargetClosestUpgraded_Detour;
			On_NPCUtils.TargetClosestOldOnesInvasion += TargetClosestOldOnes_Detour;
			On_NPCUtils.TargetClosestNonBees += TargetClosestNonBees_Detour;
		}

		internal static void Unhook()
		{
			On_NPC.TargetClosest -= TargetClosest_Detour;
			On_NPC.TargetClosestUpgraded -= TargetClosestUpgraded_Detour;
			On_NPCUtils.TargetClosestOldOnesInvasion -= TargetClosestOldOnes_Detour;
			On_NPCUtils.TargetClosestNonBees -= TargetClosestNonBees_Detour;
		}

		private static void TargetClosest_Detour(On_NPC.orig_TargetClosest orig, NPC self, bool faceTarget)
		{ _hl_TargetClosest_Detour_4++;
			bool netBefore = self.netUpdate;
			PreSearch();
			if (DiagOn) Potions.SpectatorDiagnostic.NoteDetour(self, "TargetClosest");
			bool hid = HidesSpectatorFrom(self);
			if (hid) Potions.SpectatorPlayer.HideAll(); // a Spectator is not a candidate
			try
			{
				orig(self, faceTarget);
				// TryTrackingTarget measures |dx| + |dy| (with vanilla's own position/width quirk); mirror it so the comparison is fair.
				if (Compete(self, faceTarget, self.Center, manhattan: true, float.PositiveInfinity)
					&& self.target == self.oldTarget && self.direction == self.oldDirection && self.directionY == self.oldDirectionY)
					self.netUpdate = netBefore; // vanilla flagged a sync only because its interim player pick differed from the soldier we kept
			}
			finally { if (hid) Potions.SpectatorPlayer.ReleaseAll(); }
		} private static int _hl_TargetClosest_Detour_4;

		private static void TargetClosestUpgraded_Detour(On_NPC.orig_TargetClosestUpgraded orig, NPC self, bool faceTarget, Vector2? checkPosition)
		{ _hl_TargetClosestUpgraded_Detour_3++;
			PreSearch();
			if (DiagOn) Potions.SpectatorDiagnostic.NoteDetour(self, "TargetClosestUpgraded");
			bool hid = HidesSpectatorFrom(self);
			if (hid) Potions.SpectatorPlayer.HideAll();
			try { orig(self, faceTarget, checkPosition); Compete(self, faceTarget, checkPosition ?? self.Center, manhattan: false, float.PositiveInfinity); }
			finally { if (hid) Potions.SpectatorPlayer.ReleaseAll(); }
		} private static int _hl_TargetClosestUpgraded_Detour_3;

		private static void TargetClosestOldOnes_Detour(On_NPCUtils.orig_TargetClosestOldOnesInvasion orig, NPC searcher, bool faceTarget, Vector2? checkPosition)
		{ _hl_TargetClosestOldOnes_Detour_2++;
			PreSearch();
			if (DiagOn) Potions.SpectatorDiagnostic.NoteDetour(searcher, "OldOnes");
			bool hid = HidesSpectatorFrom(searcher);
			if (hid) Potions.SpectatorPlayer.HideAll();
			try
			{
				orig(searcher, faceTarget, checkPosition);
				// Vanilla only lets players within 200 px distract an Old One's Army enemy from the crystal; soldiers get the same rule.
				Compete(searcher, faceTarget, searcher.Center, manhattan: false, LevyConstants.Targeting.OldOnesSoldierRangePx);
			}
			finally { if (hid) Potions.SpectatorPlayer.ReleaseAll(); }
		} private static int _hl_TargetClosestOldOnes_Detour_2;

		private static void TargetClosestNonBees_Detour(On_NPCUtils.orig_TargetClosestNonBees orig, NPC searcher, bool faceTarget, Vector2? checkPosition)
		{ _hl_TargetClosestNonBees_Detour_1++;
			PreSearch();
			if (DiagOn) Potions.SpectatorDiagnostic.NoteDetour(searcher, "NonBees");
			bool hid = HidesSpectatorFrom(searcher);
			if (hid) Potions.SpectatorPlayer.HideAll();
			try { orig(searcher, faceTarget, checkPosition); Compete(searcher, faceTarget, searcher.Center, manhattan: false, float.PositiveInfinity); }
			finally { if (hid) Potions.SpectatorPlayer.ReleaseAll(); }
		} private static int _hl_TargetClosestNonBees_Detour_1;

		/// <summary>
		/// After a vanilla search: decide army or commander, then which soldier, and point the enemy at the chosen soldier. Returns true when a soldier was chosen.
		/// Step 1 compares the best soldier's weighted distance with vanilla's pick; step 2 (<see cref="AggroSpread.Pick"/>) takes the least crowded of the soldiers close to that best one.
		/// </summary>
		/// <summary>Diagnostic switch (/levyspec on). When false none of the diagnostic notes run.</summary>
		internal static bool DiagOn;
		/// <summary>Harness: when set, the last Compete verdict (and how many searches ran) per NPC index.</summary>
		internal static string[] WhyTrack = null; internal static int[] WhyCount; internal static string[] TgtTrace = new string[Main.maxNPCs + 1];
		private static string _why = "";

		private static bool Compete(NPC npc, bool faceTarget, Vector2 center, bool manhattan, float maxSoldierDist)
		{
			bool r = CompeteCore(npc, faceTarget, center, manhattan, maxSoldierDist);
			if (WhyTrack != null) { WhyTrack[npc.whoAmI] = (r ? "SOLDIER " : "") + _why; WhyCount[npc.whoAmI]++; }
			if (DiagOn) Potions.SpectatorDiagnostic.NoteCompete(npc, r, _why);
			return r;
		}

		/// <summary>After an external search that bypasses NPC.TargetClosest (Calamity's own targeting): the levies compete with the player it chose. Manhattan metric, like vanilla's.</summary>
		internal static void CompeteAfterExternalSearch(NPC npc) => Compete(npc, true, npc.Center, manhattan: true, float.PositiveInfinity);

		private static bool CompeteCore(NPC npc, bool faceTarget, Vector2 center, bool manhattan, float maxSoldierDist)
		{
			_why = "inactive";
			if (!npc.active) return false;
			if (npc.type == NPCID.WallofFlesh && Agents.Parity.AgentParity.Active) { _why = "wall mouth: parity (TargetClosest_WOF)"; Agents.Parity.ParityWall.KeepMouth(npc); return false; } // PARITY: see ParityWall
			_why = "boss-dash swap owns the slot";
			if (BossRuleGlobalNPC.IsDashSwapping(npc)) return false; // the boss rule is aiming this boss's dash at its spite target through the same slot
			LevyNpcData data = LevyNpcData.Of(npc);
			if (Bodies.Count == 0 || !IsAllowlisted(npc)) { _why = Bodies.Count == 0 ? "no live levy bodies" : "not allowlisted"; SetLock(npc, data, -1); return false; }

			float vanillaDist = float.PositiveInfinity;
			bool vanillaIsPlayer = false;
			bool heldSpectator = false;
			if (npc.target >= 0 && npc.target < Main.maxPlayers)
			{
				Player p = Main.player[npc.target];
				// A Spectator is never a candidate (HidesSpectatorFrom). When one still holds the pick here - Calamity's own search runs with the spectator hidden but leaves (or resets to) player 0, and the hide is
				// released before this compare - it must not out-weigh the army by being closer: it only stays the pick when no levy is in reach (n == 0 below).
				heldSpectator = CalamityTargetingCompat.Installed && HidesSpectatorFrom(npc) && Potions.SpectatorPlayer.IsSpectator(p);
				if (p.active && !p.dead && !p.ghost && !heldSpectator)
				{
					// targetRect is the player's hitbox, or the tank pet's when vanilla chose that
					Vector2 point = npc.targetRect.Width > 0 ? npc.targetRect.Center.ToVector2() : p.Center;
					vanillaDist = Metric(npc, center, point, manhattan) - p.aggro;
					if (p.npcTypeNoAggro[npc.type] && npc.direction != 0) vanillaDist += 1000f;
					vanillaIsPlayer = true; // the collective army pull below only ever weighs against a player
				}
			}
			else if (npc.HasNPCTarget)
			{
				int idx = npc.target - 300;
				if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active) vanillaDist = Metric(npc, center, Main.npc[idx].Center, manhattan);
			}

			// A sleeping mimic only reacts to something inside its wake radius, so soldiers compete for it only that close.
			if (IsDisguisedMimic(npc)) maxSoldierDist = Math.Min(maxSoldierDist, LevyConstants.Targeting.MimicWakeSoldierRangePx);
			// A pillar heals itself when its target is beyond 2000 px, so a soldier never takes it from a commander who is in range by pulling it past that.
			if (_eventTowers.Contains(npc.type)) maxSoldierDist = Math.Min(maxSoldierDist, LevyConstants.Targeting.EventTowerSoldierRangePx);

			// STEP 1 — army or commander. Same weighting vanilla applies to players (NPC.TryTrackingTarget / TargetClosestUpgraded: distance -= player.aggro), tilted toward the army so it
			// soaks the aggro and the commander is the exception (see LevyConstants.Targeting):
			//  * every soldier carries a flat SoldierBaseAggroPx discount, and its gear aggro (Flesh Knuckles) counts SoldierTauntMultiplier times;
			//  * a fixed per-(enemy, soldier) jitter keeps enemies from all ranking the soldiers in the same order;
			//  * each soldier near the enemy (ArmyPullRadiusPx) adds ArmyPullPerSoldierPx to the commander's weighted distance, so a cluster outweighs one player.
			// Soft weighting only: a soldier that is too far away still loses to a close commander, and with no soldier in reach the vanilla pick stands. The range limit uses the real distance.
			// The army's price here is the best soldier's distance with NO crowding in it, so how many enemies are already on the army never makes the commander the better target.
			int ownLock = data.SoldierTarget; // the soldier this enemy is on right now (already counted in the tally; Pick leaves its own tally out)
			// TIERS for a boss, its parts and its adds: players and levies first, machines (drones, turrets) strictly after. Pass 0 weighs levies only; machines get pass 1, and only for an add, only when
			// no player is a valid pick and no levy is in reach. A boss or boss part never takes a machine at all: a drone alone is no target to it, so a drone never holds it in a fight, never drags it
			// out of its arena and never trips an enrage that reads its target's position (Calamitas Clone turns invulnerable while her target stands outside her arena).
			// After the commander's death (no live player) only levies within LostFightLeashTiles of the boss count.
			bool tiered = BossTierOn && (IsBossClass(npc) || MinionBoss(npc) != null);
			bool lost = tiered && LostFightOn && !AnyLivePlayer();
			float leash2 = lost ? LevyConstants.Targeting.LostFightLeashPx * LevyConstants.Targeting.LostFightLeashPx : float.PositiveInfinity;
			Vector2 leashAt = lost ? LevyUtil.RootNpc(npc).Center : default;
			NPC leashTail = lost ? WormTail(LevyUtil.RootNpc(npc)) : null; // a worm: a levy within the leash of its tail counts too
			Vector2 tailAt = leashTail != null ? leashTail.Center : default;
			int n = 0, nearSoldiers = 0, nearest = -1; float dMin = float.PositiveInfinity;
			bool agentsOnly = Agents.Parity.ParityTargeting.AgentsOnly(npc); // PARITY: a boss the levies may not draw yet (first kill is solo) is offered only agent bodies
			for (int pass = 0; pass < 2; pass++)
			{
				if (pass == 1 && (!tiered || n > 0 || vanillaIsPlayer || lost || IsBossBodyOrPart(npc))) break;
			for (int i = 0; i < Bodies.Count; i++)
			{
				ITargetBody body = Bodies[i];
				if (!body.IsAlive) continue;
				if (agentsOnly && !Agents.Parity.AgentParity.IsAgent(body)) continue;
				if (tiered && IsMachineBody(body.NPC) != (pass == 1)) continue;
				if (lost && Vector2.DistanceSquared(body.NPC.Center, leashAt) > leash2 && (leashTail == null || Vector2.DistanceSquared(body.NPC.Center, tailAt) > leash2)) continue;
				float real = Metric(npc, center, body.NPC.Center, manhattan);
				if (real > maxSoldierDist) continue;
				if (real <= LevyConstants.Targeting.ArmyPullRadiusPx) nearSoldiers++;
				float d = real - SoldierPull(body.TargetAggro) + Spread(npc.whoAmI, body.NPC.whoAmI);
				if (n == _candD.Length) GrowScratch();
				_candSlot[n] = i; _candNpc[n] = body.NPC.whoAmI; _candD[n] = d;
				if (d < dMin) { dMin = d; nearest = n; }
				n++;
			}
			}
			if (n == 0) { _why = "no levy within reach"; SetLock(npc, data, -1); return false; }
			if (vanillaIsPlayer) vanillaDist += Math.Min(nearSoldiers, LevyConstants.Targeting.ArmyPullMaxSoldiers) * LevyConstants.Targeting.ArmyPullPerSoldierPx;
			if (dMin >= vanillaDist) { _why = $"vanilla pick (player {npc.target}) closer: levy {dMin:0} >= player {vanillaDist:0}"; SetLock(npc, data, -1); return false; }

			// STEP 2 — which soldier: among the ones close to the best, the least crowded (see AggroSpread). A worm's trailing segment is not an attacker of its own (it follows
			// the segment ahead), so it takes the plain nearest, as before, and stays out of the tally.
			int pick = CountsAsEnemy(npc) ? AggroSpread.Pick(_candD, _candNpc, n, dMin, ownLock) : nearest;
			if (pick < 0) { _why = "spread pick found nobody"; SetLock(npc, data, -1); return false; }
			ITargetBody best = Bodies[_candSlot[pick]];

			int slot = SlotFor(npc);
			npc.target = UsesNativeTargeting(npc) ? best.NPC.WhoAmIToTargettingIndex : slot;
			npc.targetRect = best.NPC.Hitbox;
			if (faceTarget)
			{
				// what SetTargetTrackingValues does for a player it decided to face
				npc.direction = best.NPC.Center.X < npc.Center.X ? -1 : 1;
				npc.directionY = best.NPC.Center.Y < npc.Center.Y ? -1 : 1;
				if (npc.confused) npc.direction *= -1;
			}
			SetLock(npc, data, best.NPC.whoAmI);
			data.RetargetTimer = 0;
			// This redirect may have happened inside the enemy's OWN AI call (e.g. a boss that re-runs TargetClosest every tick in its
			// active state), not via PreAI — which is the only place that otherwise puts the dummy in slot 255. Without the dummy there,
			// the rest of this AI call reads Main.player[255] as the inactive vanilla null player: a boss then sees "no valid target /
			// target far away" and bolts into its flee/despawn state the instant it is redirected to a soldier. Swap the dummy in now so
			// the live soldier is visible for the remainder of this AI call; PostAI / EnsureSlotRestored clears it as usual.
			// A re-lock inside the AI call must hand the NEW soldier's dummy to the rest of that call: PreAI had already swapped the OLD lock's dummy in, and a boss whose old lock stood more than 2000 px away
			// (Skeletron's leash) re-ran TargetClosest, was given a near soldier, then read the stale far dummy on the next line and bolted into its leave state (ai[1] = 3).
			if (!UsesNativeTargeting(npc) && (!_swapped || (SwapFixOn && (_swapSlot != slot || !ReferenceEquals(Main.player[slot], best.Dummy))))) Swap(best, slot);
			_why = "levy chosen";
			return true;
		}

		/// <summary>A soldier's effective aggro in px: the flat standing advantage plus its gear aggro (positive aggro multiplied so taunt gear dominates, negative used as-is).</summary>
		private static float SoldierPull(int gearAggro) =>
			LevyConstants.Targeting.SoldierBaseAggroPx + (gearAggro > 0 ? gearAggro * LevyConstants.Targeting.SoldierTauntMultiplier : gearAggro);

		/// <summary>Fixed pseudo-random offset in [-SpreadJitterPx, +SpreadJitterPx] for an (enemy, soldier) pair; stable, so retargets never flap.</summary>
		private static float Spread(int npcWho, int bodyWho)
		{
			uint h = (uint)(npcWho * 73856093) ^ (uint)(bodyWho * 19349663);
			h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
			return ((h & 0xFFFF) / 65535f * 2f - 1f) * LevyConstants.Targeting.SpreadJitterPx;
		}

		private static void GrowScratch()
		{
			int len = _candD.Length * 2;
			Array.Resize(ref _candD, len); Array.Resize(ref _candNpc, len); Array.Resize(ref _candSlot, len);
		}

		/// <summary>
		/// True when this enemy's lock counts as one attacker on its soldier. A worm's trailing segment does not: it follows the segment ahead (every segment re-runs the target
		/// search, and a long worm would otherwise put dozens of phantom enemies on the soldiers). Worms mark followers with realLife (their head's index); the Eater of Worlds
		/// clears realLife on every segment, so its body and tail are named.
		/// </summary>
		private static bool CountsAsEnemy(NPC npc) =>
			!IsFollowerSegment(npc) && npc.type != NPCID.EaterofWorldsBody && npc.type != NPCID.EaterofWorldsTail;

		/// <summary>
		/// Points an enemy's soldier lock at a body (its NPC index) or at nobody (-1) and keeps the per-body tally of locked enemies in step.
		/// Every write to <see cref="LevyNpcData.SoldierTarget"/> goes through here, so the tally the next enemy weighs is current within the same tick.
		/// </summary>
		internal static void SetLock(NPC npc, LevyNpcData data, int bodyIndex)
		{
			int prev = data.SoldierTarget;
			if (prev == bodyIndex) return;
			if (CountsAsEnemy(npc)) AggroSpread.Move(prev, bodyIndex);
			data.SoldierTarget = bodyIndex;
		}

		/// <summary>
		/// Recounts, from scratch, how many enemies are locked on each body. Once a tick (EnemyTargetingSystem.PreUpdateNPCs), so a lock that ended without passing through
		/// SetLock — the enemy died or despawned, its slot was reused — can never leave a stale count behind.
		/// </summary>
		internal static void RebuildLoad()
		{
			AggroSpread.Clear();
			if (Bodies.Count == 0) return;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.friendly || !CountsAsEnemy(n)) continue;
				AggroSpread.Count(LevyNpcData.Of(n).SoldierTarget);
			}
		}

		/// <summary>Nearest live soldier body to a point within maxDist (real distance), or null. For event projectiles that choose a target themselves.</summary>
		internal static ITargetBody NearestBody(Vector2 from, float maxDist, out float dist)
		{
			ITargetBody best = null; dist = float.PositiveInfinity;
			for (int i = 0; i < Bodies.Count; i++)
			{
				ITargetBody b = Bodies[i];
				if (!b.IsAlive) continue;
				float d = Vector2.Distance(from, b.NPC.Center);
				if (d > maxDist || d >= dist) continue;
				dist = d; best = b;
			}
			return best;
		}

		private static float Metric(NPC npc, Vector2 center, Vector2 point, bool manhattan)
		{
			if (!manhattan) return Vector2.Distance(center, point);
			// NPC.TryTrackingTarget: Abs(p.Center.X - position.X + width/2) + Abs(p.Center.Y - position.Y + height/2)
			return Math.Abs(point.X - npc.position.X + npc.width / 2) + Math.Abs(point.Y - npc.position.Y + npc.height / 2);
		}

		/// <summary>A worm segment that trails a live head (realLife = the head's index). A body segment promoted to head when the head dies (Calamity's Perforator worms) keeps a realLife that points at the dead head's slot: it is a head again, and must search for a soldier itself.</summary>
		internal static bool IsFollowerSegment(NPC npc) => npc.type != NPCID.WallofFleshEye && npc.realLife >= 0 && npc.realLife != npc.whoAmI && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].active;

		/// <summary>True on this enemy's staggered once-a-second slot when it is allowlisted, steers itself (worm segments follow their head) and a soldier exists.</summary>
		internal static bool ShouldPollForSoldier(NPC npc)
		{
			if (Bodies.Count == 0) return false;
			if (!TargetsSpectator(npc) && (Main.GameUpdateCount + (uint)npc.whoAmI) % (uint)LevyConstants.Targeting.RetargetIntervalTicks != 0) return false; // a spectator target is re-searched at once
			if (IsFollowerSegment(npc)) return false;
			return IsAllowlisted(npc);
		}

		/// <summary>True when the enemy's current target is a player with the Spectator buff.</summary>
		internal static bool TargetsSpectator(NPC npc) => npc.target >= 0 && npc.target < Main.maxPlayers && Potions.SpectatorPlayer.IsSpectator(Main.player[npc.target]);

		/// <summary>Re-run the vanilla search this enemy uses (the detours decide soldier vs player again). faceTarget false: never turns the sprite.</summary>
		internal static void Retarget(NPC npc)
		{
			int type = npc.type;
			if (type == NPCID.WallofFlesh && Agents.Parity.AgentParity.Active) return; // PARITY: with agent bodies about, the wall's mouth chooses only through its own TargetClosest_WOF (Horrified players and bodies), on vanilla's cadence
			if (type >= 0 && type < NPCID.Sets.BelongsToInvasionOldOnesArmy.Length && NPCID.Sets.BelongsToInvasionOldOnesArmy[type])
				NPCUtils.TargetClosestOldOnesInvasion(npc, faceTarget: false);
			else if (type == NPCID.Bee || type == NPCID.BeeSmall)
				NPCUtils.TargetClosestNonBees(npc, faceTarget: false);
			else
				npc.TargetClosest(faceTarget: false);
		}

		// =====================================================================================================
		// Swap bookkeeping. AI calls are sequential, so one backup/flag pair is enough; everything else is a safety net.
		// =====================================================================================================
		/// <summary>True while a soldier's dummy stands in Main.player[255] for an enemy's AI call.</summary>
		internal static bool IsSwapped => _swapped;
		/// <summary>Lab telemetry: called after an enemy's AI call, while its soldier's dummy is still in the slot. Null outside labs.</summary>
		internal static Action<NPC> AiProbe;
		internal static string WhyLast => _why;
		/// <summary>LEVY_SWAPFIX=0 restores the old behaviour (a re-lock inside an AI call keeps the previous soldier's dummy in slot 255). A/B switch.</summary>
		internal static readonly bool SwapFixOn = Environment.GetEnvironmentVariable("LEVY_SWAPFIX") != "0";

		internal static void Swap(ITargetBody body, int slot = SoldierNPC.DummySlot)
		{
			if (_swapped) Unswap();
			body.SyncDummyTransform(); // active, !dead, !ghost, position/velocity of the body, whoAmI 255
			_swapSlot = slot;
			// a slot below 255 is one the dedicated server's network pass walks: an active player there with no client behind it is cleared and every mod's PlayerDisconnect runs on whatever stands in the slot at that moment.
			// The swap holds the network thread's gate until it is undone (the swap is main thread, begun and ended inside one enemy's AI call).
			if (SwapGateOn && slot < SoldierNPC.DummySlot && global::Levy.Common.Owner.NetThreadGuard.Needed && !_swapGate) _swapGate = global::Levy.Common.Owner.NetThreadGuard.TryEnter();
			_backup = Main.player[slot];
			Main.player[slot] = body.Dummy;
			_swapped = true;
		}
		private static bool _swapGate;
		/// <summary>LEVY_SWAPGATE=0 switches the gate off (the lab's A/B for the old behaviour).</summary>
		internal static readonly bool SwapGateOn = Environment.GetEnvironmentVariable("LEVY_SWAPGATE") != "0";
		/// <summary>Lab counter: swaps whose dummy the network thread had already cleared (deactivated) when the swap was undone (only possible without the gate).</summary>
		internal static long SwapClobbered;

		internal static void Unswap()
		{
			if (!_swapped) return;
			if (_swapSlot < SoldierNPC.DummySlot && Main.player[_swapSlot] != null && !Main.player[_swapSlot].active) SwapClobbered++;
			Main.player[_swapSlot] = _backup ?? (_swapSlot == SoldierNPC.DummySlot ? _nullPlayer : _null254) ?? new Player();
			_backup = null;
			_swapped = false;
			_swapSlot = SoldierNPC.DummySlot;
			if (_swapGate) { _swapGate = false; global::Levy.Common.Owner.NetThreadGuard.Exit(); }
		}

		/// <summary>Never leave a soldier's dummy in the array: restore the real null player if anything (an exception mid-AI) skipped PostAI.</summary>
		internal static void EnsureSlotRestored()
		{
			ReturnWallTarget();
			if (_swapped) Unswap();
			Player fly = Main.player[FlyerSlot];
			if (fly == null) Main.player[FlyerSlot] = _null254 ?? new Player();
			else if (_null254 == null || ReferenceEquals(fly, _null254)) _null254 = fly;
			else if (IsAnyDummy(fly)) Main.player[FlyerSlot] = _null254;
			else _null254 = fly; // a real 255th player joined
			Player cur = Main.player[SoldierNPC.DummySlot];
			if (cur == null) { Main.player[SoldierNPC.DummySlot] = _nullPlayer ?? new Player(); return; }
			if (_nullPlayer == null || ReferenceEquals(cur, _nullPlayer)) { _nullPlayer = cur; return; }
			if (IsAnyDummy(cur)) Main.player[SoldierNPC.DummySlot] = _nullPlayer;
			else _nullPlayer = cur; // tModLoader re-creates the slot on load; adopt whatever legitimately lives there
		}

		/// <summary>
		/// True while a real player is alive: active, not dead, not a ghost (a Spectator hidden for a target search counts as alive), and not a levy's stand-in lent into the flyer slot. With none, a boss's fight
		/// is lost: it is not drawn onto the army (<see cref="BossAllowlisted"/>) nor kept alive by it (BossPersistenceGlobalNPC), so it flees and despawns on its own AI's terms.
		/// </summary>
		/// <summary>LEVY_LOSTFIGHT=0 turns the lost-fight rule off (A/B switch for the lab and the world check): a boss stays on the army after the commander dies.</summary>
		internal static readonly bool LostFightOn = Environment.GetEnvironmentVariable("LEVY_LOSTFIGHT") != "0";

		/// <summary>LEVY_BOSSTIER=0 restores the old rule (A/B switch): bosses weigh drones and turrets like levies.</summary>
		internal static readonly bool BossTierOn = Environment.GetEnvironmentVariable("LEVY_BOSSTIER") != "0";

		/// <summary>
		/// A companion mod's machine (a Mechanization turret or combat drone): an <see cref="ITargetBody"/> ModNPC from any mod but Levy. Bosses, their parts and their adds weigh machines in a tier strictly
		/// below players and levies (<see cref="CompeteCore"/>), and a machine never keeps a boss in a fight (<see cref="LevyWithin"/>, BossPersistenceGlobalNPC).
		/// </summary>
		public static bool IsMachineBody(NPC n) => n != null && n.ModNPC is ITargetBody && n.ModNPC.Mod != Levy.Instance;

		/// <summary>A boss itself, or a part or segment of one (not an add it spawned): what may never be drawn by a machine at all.</summary>
		internal static bool IsBossBodyOrPart(NPC npc)
		{
			if (npc == null || !npc.active) return false;
			int type = npc.type;
			if (type < 0 || type >= NPCID.Sets.ShouldBeCountedAsBoss.Length) return false;
			if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[type] || _bossParts.Contains(type)) return true;
			if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].active && Main.npc[npc.realLife].boss) return true;
			return BossRule.IsMainBoss(LevyUtil.RootNpc(npc));
		}

		/// <summary>
		/// A live levy, officer or summoned unit (never a machine) within <paramref name="px"/> of this NPC's boss (its root NPC), or, for a worm boss, of its tail (<see cref="WormTail"/>):
		/// a worm whose head has dug away while its body lies on the army is still in the fight. Not every segment: the head and the tail are two points, every segment would be a hundred.
		/// </summary>
		internal static bool LevyWithin(NPC npc, float px)
		{
			NPC root = LevyUtil.RootNpc(npc); float r2 = px * px;
			if (LevyNear(root.Center, r2)) return true;
			NPC tail = WormTail(root);
			return tail != null && LevyNear(tail.Center, r2);
		}

		private static bool LevyNear(Vector2 at, float r2)
		{
			for (int i = 0; i < Bodies.Count; i++)
			{
				ITargetBody b = Bodies[i];
				if (!b.IsAlive || (BossTierOn && IsMachineBody(b.NPC))) continue;
				if (Vector2.DistanceSquared(b.NPC.Center, at) <= r2) return true;
			}
			return false;
		}

		/// <summary>LEVY_WORMTAIL=0 turns the tail leash off (A/B switch for the lab; the world check flips it for one comparison): a worm is measured from its head alone.</summary>
		internal static bool WormTailOn = Environment.GetEnvironmentVariable("LEVY_WORMTAIL") != "0";
		private static readonly int[] _tailIdx = new int[Main.maxNPCs], _tailRootType = new int[Main.maxNPCs];
		private static readonly uint[] _tailAt = NewStamps();
		private static readonly Dictionary<int, int> _tailTypes = new();
		private static uint[] NewStamps() { var a = new uint[Main.maxNPCs]; Array.Fill(a, uint.MaxValue); return a; }

		/// <summary>
		/// The tail of a worm boss: <paramref name="root"/> is its head, and a worm is a head with at least LostFightWormMinSegments segments in its realLife pool, one segment type at least LostFightWormMinBody times (the body).
		/// The tail is the segment type that appears once and is neither the head's nor the body's (several: the one farthest from the head); with no such type, the segment farthest from the head.
		/// One scan of the NPC array, cached per head for LostFightTailRefreshTicks; a cached tail that died or left the pool is looked up again at once. Null for anything that is not a worm. Server / single player.
		/// </summary>
		internal static NPC WormTail(NPC root)
		{
			if (!WormTailOn || root == null || !root.active) return null;
			int w = root.whoAmI;
			if (w < 0 || w >= Main.maxNPCs) return null;
			uint now = Main.GameUpdateCount, at = _tailAt[w];
			if (at != uint.MaxValue && _tailRootType[w] == root.type && now >= at && now - at < LevyConstants.Targeting.LostFightTailRefreshTicks)
			{
				int c = _tailIdx[w];
				if (c < 0) return null;
				NPC cn = Main.npc[c];
				if (cn.active && cn.realLife == w && c != w) return cn;
			}
			_tailAt[w] = now; _tailRootType[w] = root.type; _tailIdx[w] = -1;
			_tailTypes.Clear();
			int segs = 0;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (i == w || !n.active || n.realLife != w) continue;
				segs++;
				_tailTypes[n.type] = _tailTypes.TryGetValue(n.type, out int k) ? k + 1 : 1;
			}
			if (segs < LevyConstants.Targeting.LostFightWormMinSegments) return null;
			int bodyType = -1, bodyCount = 0;
			foreach (var kv in _tailTypes) if (kv.Value > bodyCount) { bodyCount = kv.Value; bodyType = kv.Key; }
			if (bodyCount < LevyConstants.Targeting.LostFightWormMinBody) return null;
			int best = -1, far = -1; float bestD = -1f, farD = -1f;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (i == w || !n.active || n.realLife != w) continue;
				float d = Vector2.DistanceSquared(n.Center, root.Center);
				if (d > farD) { farD = d; far = i; }
				if (n.type != root.type && n.type != bodyType && _tailTypes[n.type] == 1 && d > bestD) { bestD = d; best = i; }
			}
			_tailIdx[w] = best >= 0 ? best : far;
			return _tailIdx[w] >= 0 ? Main.npc[_tailIdx[w]] : null;
		}

		/// <summary>LEVY_LOSTFIGHTRALLY=0 turns the rally off (A/B switch for the lab and the world check): Follow levies of a fallen commander walk home through a lost fight, as before.</summary>
		internal static readonly bool LostFightRallyOn = Environment.GetEnvironmentVariable("LEVY_LOSTFIGHTRALLY") != "0";
		private static uint _lfStamp = uint.MaxValue; private static bool _lfNoPlayer; private static readonly List<Vector2> _lfBosses = new(4);

		/// <summary>
		/// True while a lost fight goes on near <paramref name="at"/>: no real player is alive, and a boss this world has beaten (its army aggro unlocked; not Skeletron or Prime at dawn) stands within LostFightLeashTiles of it (a worm: its head or its tail).
		/// That boss keeps fighting the levies (<see cref="BossAllowlisted"/>, BossPersistenceGlobalNPC), so a Follow levy of the fallen commander rallies on the spot where he fell instead of walking home, and a levy routed by his death
		/// falls back around that spot (SoldierNPC.Brain: OrderState, ThinkFollow, RoutedAnchor; SoldierNPC.FightZone). Without it the army marched to its barracks, the boss followed it into town or, left behind, lost the leash and fled.
		/// The boss list is rebuilt once a tick.
		/// </summary>
		internal static bool LostFightHolds(Vector2 at)
		{
			if (!LostFightOn || !LostFightRallyOn || !Enabled) return false;
			uint now = Main.GameUpdateCount;
			if (_lfStamp != now)
			{
				_lfStamp = now; _lfBosses.Clear(); _lfNoPlayer = !AnyLivePlayer();
				if (_lfNoPlayer)
					for (int i = 0; i < Main.maxNPCs; i++)
					{
						NPC n = Main.npc[i];
						if (!n.active || n.friendly || !IsBossBodyOrPart(n) || !ReferenceEquals(LevyUtil.RootNpc(n), n)) continue;
						if (!BossAggroUnlocked(n) || BossPersistenceGlobalNPC.IsDaytimeExcluded(n)) continue;
						_lfBosses.Add(n.Center);
						NPC tail = WormTail(n); // a worm: its tail holds the fight as its head does
						if (tail != null) _lfBosses.Add(tail.Center);
					}
			}
			if (!_lfNoPlayer) return false;
			float r2 = LevyConstants.Targeting.LostFightLeashPx * LevyConstants.Targeting.LostFightLeashPx;
			for (int i = 0; i < _lfBosses.Count; i++) if (Vector2.DistanceSquared(_lfBosses[i], at) <= r2) return true;
			return false;
		}

		internal static bool AnyLivePlayer()
		{
			for (int i = 0; i < Main.maxPlayers; i++)
			{
				Player p = Main.player[i];
				if (p == null || !p.active) continue;
				if (p.dead || p.ghost) { if (p.TryGetModPlayer(out Potions.SpectatorPlayer sp) && sp.Hidden) return true; continue; }
				if (i == FlyerSlot && IsAnyDummy(p)) continue;
				if (Agents.Parity.ParityLend.IsLentSlot(i)) continue; // an agent body's dummy lent into a slot for a vanilla world check
				return true;
			}
			return false;
		}

		private static bool IsAnyDummy(Player p)
		{
			for (int i = 0; i < Main.maxNPCs; i++)
				if (Main.npc[i].ModNPC is SoldierNPC s && ReferenceEquals(s.Dummy, p)) return true;
			return false;
		}

		internal static void ResetState()
		{
			_swapped = false; _backup = null; Bodies.Clear(); AggroSpread.Clear();
			_nullPlayer = Main.player[SoldierNPC.DummySlot];
			_null254 = Main.player[FlyerSlot]; _swapSlot = SoldierNPC.DummySlot;
		}
	}

	/// <summary>
	/// Fans a horde out over the army. Keeps a tally of how many enemies are locked on each body (key: the body's NPC index) and picks, among the soldiers close to an enemy's best choice,
	/// the one with the lowest <c>weighted distance + LoadPenaltyPx x enemies already on him</c>. Plain arithmetic over arrays, no game state, so it can be exercised outside the game.
	///  * The enemy's own lock is left out of its soldier's count, and that soldier gets <c>LockStickinessPx</c> off, so an enemy standing on a soldier neither flees him for being "crowded" by itself
	///    nor swaps for a marginal gain when the search re-runs every tick (Fighter AIs do).
	///  * Only soldiers within <c>LoadWindowPx</c> of the best soldier compete, so crowding hands an enemy to a neighbour but never sends it past a much nearer man to a far one.
	///  * No cap and no diminishing returns: the more enemies on a soldier, the more the next one prefers someone else (inside the window). With nobody locked on anyone the pick is the plain nearest.
	/// </summary>
	internal static class AggroSpread
	{
		private static readonly int[] _load = new int[LevyConstants.Targeting.LoadSlots];

		/// <summary>Forget every count (world change, or the start of a tally rebuild).</summary>
		internal static void Clear() => Array.Clear(_load, 0, _load.Length);

		/// <summary>One more enemy is locked on this body (tally rebuild). Out-of-range indices, including -1 for "nobody", are ignored.</summary>
		internal static void Count(int bodyIndex)
		{
			if ((uint)bodyIndex < (uint)_load.Length) _load[bodyIndex]++;
		}

		/// <summary>An enemy's lock moved from one body to another (-1 = none).</summary>
		internal static void Move(int from, int to)
		{
			if (from == to) return;
			if ((uint)from < (uint)_load.Length && _load[from] > 0) _load[from]--;
			if ((uint)to < (uint)_load.Length) _load[to]++;
		}

		/// <summary>Enemies locked on this body, not counting the asking enemy's own lock (<paramref name="ownLock"/> is the body it is on now, or -1).</summary>
		internal static int LoadOf(int bodyIndex, int ownLock)
		{
			if ((uint)bodyIndex >= (uint)_load.Length) return 0;
			int load = _load[bodyIndex] - (bodyIndex == ownLock ? 1 : 0);
			return load > 0 ? load : 0;
		}

		/// <summary>
		/// The candidate (index into the arrays) the enemy should take, or -1 when none qualifies. <paramref name="d"/> are the candidates' weighted distances without any crowding,
		/// <paramref name="bodyIndex"/> their NPC indices, <paramref name="dMin"/> the smallest of the first <paramref name="n"/> distances.
		/// </summary>
		internal static int Pick(float[] d, int[] bodyIndex, int n, float dMin, int ownLock)
		{
			float reach = dMin + LevyConstants.Targeting.LoadWindowPx;
			int best = -1; float bestScore = float.PositiveInfinity;
			for (int k = 0; k < n; k++)
			{
				float dk = d[k];
				if (dk > reach) continue;
				int who = bodyIndex[k];
				float score = dk + LoadOf(who, ownLock) * LevyConstants.Targeting.LoadPenaltyPx;
				if (who == ownLock) score -= LevyConstants.Targeting.LockStickinessPx;
				if (score < bestScore) { bestScore = score; best = k; }
			}
			return best;
		}
	}

	/// <summary>Per-tick body cache, detour registration and the slot-255 safety net. Runs on server and clients (both run NPC AI).</summary>
	public class EnemyTargetingSystem : ModSystem
	{
		public override void Load() => EnemyTargeting.Hook();
		public override void Unload() { EnemyTargeting.Unhook(); EnemyTargeting.ResetState(); }
		public override void OnWorldLoad() { EnemyTargeting.ResetState(); EnemyTargeting.RefreshConfig(); }
		public override void OnWorldUnload() => EnemyTargeting.EnsureSlotRestored();

		public override void PreUpdateNPCs()
		{
			EnemyTargeting.RefreshConfig();
			EnemyTargeting.EnsureSlotRestored();
			var bodies = EnemyTargeting.Bodies;
			bodies.Clear();
			if (!EnemyTargeting.Enabled) { EnemyTargeting.RebuildLoad(); return; } // no bodies: just empties the tally
			foreach (SoldierNPC s in RosterSystem.Instance.ActiveBodies())
				if (s != null && s.IsAlive && s.Dummy != null) bodies.Add(s);
			// Officers (conscripted town NPCs) are targeted like soldiers; the list is the officer module's own per-tick cache.
			var officers = OfficerSystem.Instance.ActiveBodies;
			for (int i = 0; i < officers.Count; i++) bodies.Add(officers[i]);
			// Summoned units (an officer kit's squad) are targeted the same way, from their own per-tick cache.
			var summons = Content.NPCs.SummonedUnitSystem.Instance.ActiveBodies;
			for (int i = 0; i < summons.Count; i++) bodies.Add(summons[i]);
			// How many enemies are on each body right now, so the enemies choosing this tick can spread over the army.
			EnemyTargeting.RebuildLoad();
		}

		public override void PostUpdateNPCs() => EnemyTargeting.EnsureSlotRestored();

		// Event projectiles (EventProjectileAim) swap a soldier's dummy in for one AI call too; nothing may survive past the projectile pass.
		public override void PreUpdateProjectiles() => EnemyTargeting.EnsureSlotRestored();
		public override void PostUpdateProjectiles() => EnemyTargeting.EnsureSlotRestored();
	}

	/// <summary>Puts the targeted soldier's dummy into Main.player[255] for exactly one AI call of the enemy that targets it.</summary>
	public class EnemyTargetingGlobalNPC : GlobalNPC
	{
		/// <summary>Marks what a boss-class NPC spawns (Calamity's Slime God Core spawns the Paladins, a Paladin its split slimes) so <see cref="EnemyTargeting.IsBossClass"/> knows the family.</summary>
		private static readonly int[] _memOwner = new int[Main.maxNPCs + 1], _memType = new int[Main.maxNPCs + 1];
		private static readonly uint[] _memTick = new uint[Main.maxNPCs + 1];

		public override void OnSpawn(NPC npc, Terraria.DataStructures.IEntitySource source)
		{
			if (npc.whoAmI >= 0 && npc.whoAmI < Main.maxNPCs) _memTick[npc.whoAmI] = 0; // a real new spawn in this slot: nothing to inherit
			if (source is Terraria.DataStructures.EntitySource_Parent p && p.Entity is NPC parent && parent.whoAmI != npc.whoAmI && EnemyTargeting.IsBossClass(parent)) { int po = LevyNpcData.Of(parent).BossOwner; LevyNpcData.Of(npc).BossOwner = po >= 0 ? po : parent.whoAmI; LevyNpcData.Of(npc).OwnerType = po >= 0 ? LevyNpcData.Of(parent).OwnerType : parent.type; }
			// A boss that summons through EntitySource_BossSpawn (Calamity's Desert Scourge calling its Desert Nuisance worms) names no parent: take the live boss of the same mod.
			else if (source is Terraria.DataStructures.EntitySource_BossSpawn && npc.ModNPC != null && !npc.friendly && !npc.townNPC && npc.ModNPC is not SoldierNPC && LevyNpcData.Of(npc).BossOwner < 0)
			{
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC b = Main.npc[i];
					if (i != npc.whoAmI && b.active && !b.friendly && (b.boss || NPCID.Sets.ShouldBeCountedAsBoss[b.type]) && b.ModNPC != null && b.ModNPC.Mod == npc.ModNPC.Mod && LevyNpcData.Of(b).BossOwner < 0)
					{ LevyNpcData.Of(npc).BossOwner = b.whoAmI; LevyNpcData.Of(npc).OwnerType = b.type; break; }
				}
			}
			{ var od = LevyNpcData.Of(npc); if (od.BossOwner >= 0 && npc.whoAmI >= 0 && npc.whoAmI < Main.maxNPCs) { _memOwner[npc.whoAmI] = od.BossOwner; _memType[npc.whoAmI] = od.OwnerType; _memTick[npc.whoAmI] = Main.GameUpdateCount; } }
		}

		public override bool PreAI(NPC npc)
		{
			if (EnemyTargeting.DiagOn) Potions.SpectatorDiagnostic.NotePreAI(npc);
			Prepare(npc);
			return true;
		}

		/// <summary>
		/// Picks this tick's soldier lock and puts its dummy in slot 255. Called from PreAI, and also before Calamity's vanilla-AI override (which runs in a mod that loads before Levy,
		/// so its whole AI would otherwise run with the commander as target); runs once per NPC per tick.
		/// </summary>
		internal static void Prepare(NPC npc)
		{
			if (!EnemyTargeting.Enabled) return;
			if (EnemyTargeting.DraedonExempt && EnemyTargeting.IsDraedon(npc)) { LevyNpcData.Of(npc).SoldierTarget = -1; return; } // Draedon keeps the player he was summoned by
			LevyNpcData stamp = LevyNpcData.Of(npc);
			// A boss's worm that loses its head promotes the next body segment in place (Calamity's Perforator worms call SetDefaults with the head type): that resets this NPC's global data, ownership included,
			// without a new spawn. Remember the owner per slot every tick and give it back to the same slot (no OnSpawn in between) so the promoted head still belongs to its boss.
			if (EnemyTargeting.KinOn && npc.whoAmI >= 0 && npc.whoAmI < Main.maxNPCs)
			{
				int w = npc.whoAmI;
				if (stamp.BossOwner >= 0) { _memOwner[w] = stamp.BossOwner; _memType[w] = stamp.OwnerType; _memTick[w] = Main.GameUpdateCount; }
				else if (npc.ModNPC != null && _memTick[w] != 0 && Main.GameUpdateCount - _memTick[w] <= 10) { stamp.BossOwner = _memOwner[w]; stamp.OwnerType = _memType[w]; }
			}
			if (stamp.PreparedTick == Main.GameUpdateCount && EnemyTargeting.IsSwapped) return;
			stamp.PreparedTick = Main.GameUpdateCount;
			// Both this class and the boss rule's dash use Main.player[255] for one AI call; a boss mid-dash (or about to dash) keeps the boss rule's dummy.
			if (BossRuleGlobalNPC.IsDashSwapping(npc) || BossRuleGlobalNPC.DashSwapDue(npc)) return;
			LevyNpcData data = LevyNpcData.Of(npc);
			if (data.SoldierTarget < 0)
			{
				// Not locked on a soldier: give the army a chance once a second. Without this a Wyvern/worm/piranha/jellyfish whose first search
				// went to the player never searches again (their AIs only re-search on target == 255 or a dead target).
				if (!EnemyTargeting.ShouldPollForSoldier(npc)) { LendBossLock(npc); return; }
				EnemyTargeting.Retarget(npc);
				if (data.SoldierTarget < 0) { LendBossLock(npc); return; }
			}

			bool native = EnemyTargeting.UsesNativeTargeting(npc);
			ITargetBody body = EnemyTargeting.LiveTarget(data.SoldierTarget);
			if (body == null || !EnemyTargeting.IsAllowlisted(npc))
			{
				// The soldier died, despawned or the slot now holds another NPC: pick again right now so the enemy never
				// chases the null player at (0,0) or a stranger that inherited the index.
				int staleTarget = native ? data.SoldierTarget + 300 : EnemyTargeting.SlotFor(npc);
				EnemyTargeting.SetLock(npc, data, -1);
				// A flyer-slot enemy (Flying AI, Empress of Light) was handed target 255 by the last PostAI as its "locked on a soldier" sentinel. With that soldier gone, 255 reads "no target" to GetTargetData() and
				// these AIs do not re-search mid-attack (the Empress's dash then ran on an invalid target: her velocity blew up to NaN and she sat idle for the rest of the fight), so search again now.
				if (npc.target == staleTarget || (!native && EnemyTargeting.UsesFlyerSlot(npc) && npc.target == SoldierNPC.DummySlot)) EnemyTargeting.Retarget(npc);
				body = EnemyTargeting.LiveTarget(data.SoldierTarget);
				if (body == null) return;
			}
			else if (++data.RetargetTimer >= LevyConstants.Targeting.RetargetIntervalTicks)
			{
				// Styles that only re-search when their target dies (worms, piranhas, jellyfish) would otherwise follow a soldier forever.
				data.RetargetTimer = 0;
				EnemyTargeting.Retarget(npc);
				body = EnemyTargeting.LiveTarget(data.SoldierTarget);
				if (body == null) return;
			}

			if (native) return; // GetTargetData() resolves the 300+ index itself
			int slot = EnemyTargeting.SlotFor(npc);
			if (npc.target != slot) npc.target = slot;
			EnemyTargeting.Swap(body, slot);
			// A Wall of Flesh eye copies its target from the wall's mouth at the top of its own AI, which would put the commander back; the mouth carries the eye's soldier for this one call (PostAI puts it back).
			if (npc.type == NPCID.WallofFleshEye && EnemyTargeting.WofKinOn) EnemyTargeting.LendWallTarget(slot);
			if (EnemyTargeting.WhyTrack != null) EnemyTargeting.TgtTrace[npc.whoAmI] = "swapped(pre)=" + npc.target;
			return;
		}

		/// <summary>LEVY_PARTLEND=0 turns <see cref="LendBossLock"/> off (A/B switch for the lab and the world check).</summary>
		internal static readonly bool PartLendOn = Environment.GetEnvironmentVariable("LEVY_PARTLEND") != "0";
		/// <summary>Lab counter: AI calls of a boss part that read its boss's levy through the lend.</summary>
		internal static long PartLends;

		/// <summary>
		/// A boss part with no levy of its own (Plantera's hooks and tentacles, Skeletron's hands, Prime's limbs, Golem's head and fists, Moon Lord's hands and head) reads its target through its BOSS:
		/// Plantera's hook AI picks the tile it grabs near Main.player[Main.npc[NPC.plantBoss].target]. While the boss is locked on a levy its target is the stand-in slot (255), which outside the boss's own AI call holds vanilla's null player at the
		/// world's corner, so a hook that had not locked a levy itself picked a tile halfway to the top-left corner of the world and pulled Plantera away from the fight, out of the lost-fight leash, after which she fled.
		/// For the part's AI call the boss's own levy stands in the slot, so the part reads the target its boss is fighting. Nothing changes for a part that locked a levy itself, or for a boss that targets a player.
		/// </summary>
		private static void LendBossLock(NPC npc)
		{
			if (!PartLendOn || EnemyTargeting.IsSwapped || EnemyTargeting.Bodies.Count == 0) return;
			if (EnemyTargeting.DraedonExempt && EnemyTargeting.IsDraedon(npc)) return;
			if (!BossRule.TryGetRoot(npc, out NPC root, out _) || root == null || ReferenceEquals(root, npc) || !root.active) return;
			if (root.target != SoldierNPC.DummySlot || EnemyTargeting.UsesNativeTargeting(root)) return;
			ITargetBody body = EnemyTargeting.LiveTarget(LevyNpcData.Of(root).SoldierTarget);
			if (body == null || !EnemyTargeting.IsAllowlisted(root)) return;
			EnemyTargeting.Swap(body, SoldierNPC.DummySlot);
			PartLends++;
		}

		/// <summary>Harness telemetry (LEVY_CR_FLEEPROBE=1): what Skeletron's AI call saw in Main.player[target] on its last tick, to catch the tick it enters its leave state.</summary>
		internal static string FleeProbe = "";
		internal static readonly bool FleeProbeOn = Environment.GetEnvironmentVariable("LEVY_CR_FLEEPROBE") == "1";

		public override void PostAI(NPC npc)
		{
			if (FleeProbeOn && npc.type == NPCID.SkeletronHead)
			{
				int tg = npc.target; Player pl = tg >= 0 && tg < Main.maxPlayers + 1 ? Main.player[tg] : null;
				var d = LevyNpcData.Of(npc);
				FleeProbe = pl == null ? $"tick={Main.GameUpdateCount} target={tg} noPlayer ai1={npc.ai[1]}" :
					$"tick={Main.GameUpdateCount} target={tg} lock={d.SoldierTarget} swapped={EnemyTargeting.IsSwapped} plActive={pl.active} plDead={pl.dead} dx={(pl.position.X - npc.position.X) / 16f:0}t dy={(pl.position.Y - npc.position.Y) / 16f:0}t ai1={npc.ai[1]} ai2={npc.ai[2]} why={EnemyTargeting.WhyLast}";
			}
			if (EnemyTargeting.WhyTrack != null && EnemyTargeting.TgtTrace[npc.whoAmI] != null) EnemyTargeting.TgtTrace[npc.whoAmI] += " postAI=" + npc.target;
			EnemyTargeting.AiProbe?.Invoke(npc);
			EnemyTargeting.ReturnWallTarget();
			EnemyTargeting.Unswap();
			// A flyer was aimed through the flyer slot for this AI call only; outside it, "locked on a soldier" reads as 255 like every other swapped enemy.
			if (npc.target == EnemyTargeting.FlyerSlot && EnemyTargeting.UsesFlyerSlot(npc) && LevyNpcData.Of(npc).SoldierTarget >= 0) npc.target = SoldierNPC.DummySlot;
		}
	}
}
