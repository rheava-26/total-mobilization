using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Levy.Common;
using Levy.Common.Config;
using Levy.Common.Dialogue;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Util;
using Levy.Common.Weapons;
using Levy.Content.TileEntities;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// The body of a soldier: a friendly NPC drawn with the player renderer. This file is the integration point (core);
	/// the brain, movement, combat, fear, damage intake and drawing live in partial files owned by other agents and
	/// plug in through the partial methods declared at the bottom. Logic runs on the server/single player; clients draw.
	/// </summary>
	public partial class SoldierNPC : ModNPC, Common.Targeting.ITargetBody
	{
		public const int BodyWidth = 20, BodyHeight = 42;
		public const int DummySlot = 255; // Main.maxPlayers: the vanilla null-player slot, never a real player

		// ---- bound data ----
		public SoldierRecord Record;
		/// <summary>Free-standing Player used as the render model and the stat engine. Never in Main.player[] except inside EnemyTargeting's swap.</summary>
		public Player Dummy;

		// ---- brain state (set by Brain, read by everyone) ----
		public SoldierState State = SoldierState.Idle;
		public int StateTimer;
		public int TargetIndex = -1;
		public bool HasMoveGoal; public Vector2 MoveGoal;
		public bool WantsToFallThrough;
		public bool HoldPosition;           // Hold order: engage in place
		public int ThinkOffset;

		// ---- combat state (set by Combat) ----
		public WeaponProfile Weapon;        // profile of the item in hand (weapon or sidearm), null = unarmed
		public bool UsingSidearm;
		public float AimRotation;
		public int AttackCooldown;
		/// <summary>Held-item animation driven by Combat (server) and mirrored on clients: ticks remaining / total of the current use.</summary>
		public int ItemAnimation, ItemAnimationMax;
		/// <summary>Uses (shots / swings) started inside the current <see cref="ItemAnimation"/>; Player.ItemUsesThisAnimation. Server only, not saved.</summary>
		public int UsesThisAnimation;
		/// <summary>The held item's reuseDelay captured when its last use began, applied as a pause when the animation ends (-1 = none recorded: use the weapon profile's). Server only, not saved.</summary>
		public int ReuseDelayPending = -1;
		/// <summary>Uses in a row in which the weapon's own hooks chose to make no shot (WeaponUse: a declined use is a use, up to LevyConstants.DeclinedUsesBeforeDud). Server only, not saved.</summary>
		public int DeclineStreak;
		/// <summary>Movement abilities read from gear (Movement agent fills via MovementAbilities.FromDummy after RefreshStats).</summary>
		public Common.Movement.MovementAbilities Abilities = new();
		public int Mana => Record?.Mana ?? 0;

		// ---- damage state (set by Damage) ----
		public int ImmuneTime;
		/// <summary>Ticks left of an all-types window (dash, parry, Hallowed dodge): Player.SetImmuneTimeForAllTypes, which also closes every boss immunity slot.</summary>
		public int AllImmune;
		/// <summary>Per immunity slot ticks left (Player.hurtCooldowns): a hit that names a slot (Moon Lord, the Empress, Calamity bosses) starts only that slot's window.</summary>
		public readonly int[] SlotImmune = new int[global::Levy.Common.Util.HostileContact.SlotCount];
		/// <summary>An all-types immunity window: the general one and every slot (Player.SetImmuneTimeForAllTypes).</summary>
		public void GrantAllTypeImmunity(int ticks) { ImmuneTime = Math.Max(ImmuneTime, ticks); AllImmune = Math.Max(AllImmune, ticks); }
		public int TicksSinceDamaged = 100000;
		public int PotionSickness;
		private bool _potionNetSeen;
		public int LastAttackerIndex = -1, LastAttackerType = -1;
		public string LastAttackerName = "";
		/// <summary>The hostile projectile type of the last hit by a projectile whose NPC is unknown, with the name it was recorded under (the death line shows its sprite only while LastAttackerName still equals it).</summary>
		public int LastAttackerProjType = -1; public string LastAttackerProjName = "";
		private bool _deathHandled;

		// ---- stats (RefreshStats) ----
		public int Defense;
		/// <summary>Flat defense bonus hook (Flavor: +4 near a barracks with A Guide to Fortification). Null = none.</summary>
		public static Func<SoldierNPC, int> ExtraDefense;
		/// <summary>Companion stat pass: called during the buff pass of RefreshStats with the dummy mid-refresh (after the equips and potion buffs, before the stats are read). A companion mod lays its own
		/// stat deltas on the dummy and returns the life-regen units it adds (0 for none). Null = none; a throwing delegate is ignored.</summary>
		public static Func<SoldierNPC, Player, int> ExtraBuffStats;
		/// <summary>Tick of the last melee hit this soldier landed (Combat sets; Brain steps back after it).</summary>
		public int LastMeleeHitTick = -1000;
		public float MoveSpeedMult = 1f;
		/// <summary>Taunt weight read from the dummy's equip pass (Player.aggro: Flesh Knuckles and tank armor raise it, stealth gear lowers it). Enemy targeting subtracts it from the soldier's distance, as vanilla does for players. Synced to clients.</summary>
		public int Aggro;
		public bool StatsDirty = true;
		/// <summary>Buff stations beside an armory this soldier is near (refreshed with the stats; server only). Damage.cs reads it for regen.</summary>
		public StationFlags Stations;
		private int _statsTimer; private bool _statsPhased;
		/// <summary>Per-soldier latch: tick (Main.GameUpdateCount) before which this soldier uses the manual stat fallback after its pipeline threw. Retried after <see cref="LevyConstants.PipelineRetryTicks"/>.</summary>
		private uint _pipelineRetryAt;
		private bool _pipelineWarned;
		/// <summary>Weapon item types whose GetWeaponDamage threw; they use the plain item damage while every other item keeps the pipeline.</summary>
		private static readonly System.Collections.Generic.HashSet<int> _badDamageItems = new();
		/// <summary>True when the vanilla stat pipeline is enabled and this soldier's latch is not holding it off.</summary>
		public bool PipelineOk => LevyConfig.Get.UseVanillaStatPipeline && Main.GameUpdateCount >= _pipelineRetryAt;
		/// <summary>Damage reduction (0..<see cref="LevyConstants.MaxEndurance"/>) read from the dummy's endurance stat (Endurance potion, accessories). Server only.</summary>
		public float Endurance;
		/// <summary>This levy's own lifesteal budget (vanilla's Player.lifeSteal) and the tick it was last brought up to date; NaN = never used, a full pool. See <see cref="Common.Weapons.LifeStealPool"/>.</summary>
		internal float LifeStealPool = float.NaN;
		internal uint LifeStealStamp;
		/// <summary>Life regen units contributed by potion buffs (Regeneration); Damage.StationRegen adds it to the station counter.</summary>
		private int _buffLifeRegen;

		// ---- fear (meter on the record; helpers here) ----
		public float Fear { get => Record?.Fear ?? 0f; set { if (Record == null) return; float v = MathHelper.Clamp(value, 0f, 100f); if (v > Record.Fear && global::Levy.Common.Fear.FearSystem.Immune(this)) return; Record.Fear = v; } } // a levy whose commander has the Spectator potion active gains no fear from any source
		public bool Shaken => Fear >= LevyConstants.Fear.ShakenThreshold;
		public bool IsRouted => State == SoldierState.Routed;

		// ---- convenience ----
		public bool IsMilitia => Record != null && Record.Kind == SoldierKind.Militia;
		public bool IsRegular => Record != null && Record.Kind == SoldierKind.Regular;
		public int CommanderIndex => Record?.CommanderIndex ?? -1;
		public Player Commander => CommanderIndex >= 0 && CommanderIndex < Main.maxPlayers && Main.player[CommanderIndex].active ? Main.player[CommanderIndex] : null;
		public BarracksTE Home => SettlementSystem.Instance.GetBarracks(Record?.HomeBarracksId ?? -1);
		public string SoldierName => Record?.Name ?? "Soldier";
		public Grade Grade => Record?.Grade ?? Grade.Levy;
		public float DamageMultiplier => (AgentBodyOn && global::Levy.Common.Agents.Parity.PlayerRules.NoDamageSetting ? 1f : LevyConfig.Get.SoldierDamageMultiplier) * (Shaken ? LevyConstants.ShakenDamageMult : 1f); // (agent) the setting never scales an agent body (AGENTDMGSETTING)
		/// <summary>
		/// Owner index for projectiles the soldier spawns. Must be Main.myPlayer: Projectile.NewProjectile only assigns ai[], sends the
		/// spawn packet and runs NPC hit detection when owner == Main.myPlayer (255 on a dedicated server). Loot credit is separate: see <see cref="CreditPlayer"/>.
		/// </summary>
		public int ProjectileOwner => Common.Weapons.SoldierMinions.TrueMyPlayer;
		/// <summary>Player index that receives loot/banner credit for this soldier's kills (commander, else the local player in single player, else -1).</summary>
		public int CreditPlayer => CommanderIndex >= 0 ? CommanderIndex : (Common.Util.LevyUtil.SinglePlayerLike ? Common.Weapons.SoldierMinions.TrueMyPlayer : -1);
		public bool IsAlive => NPC.active && NPC.life > 0 && !_deathHandled;
		// ITargetBody (enemy targeting treats soldiers and officers alike); Dummy is a field here, so the interface members forward to it.
		Player Common.Targeting.ITargetBody.Dummy => Dummy;
		int Common.Targeting.ITargetBody.TargetAggro => Aggro;

		public override string Texture => "Levy/Content/NPCs/SoldierNPC";

		public override void SetStaticDefaults()
		{
			Main.npcFrameCount[Type] = 1;
			NPCID.Sets.ActsLikeTownNPC[Type] = true;
			NPCID.Sets.NoTownNPCHappiness[Type] = true;
			NPCID.Sets.CantTakeLunchMoney[Type] = true;
			NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
			NPCID.Sets.ImmuneToRegularBuffs[Type] = false;
		}

		public override void SetDefaults()
		{
			NPC.width = BodyWidth; NPC.height = BodyHeight;
			NPC.friendly = true; NPC.townNPC = false;
			NPC.aiStyle = -1;
			NPC.damage = 0; NPC.defense = 0;
			NPC.lifeMax = LevyConstants.BaseHp; NPC.life = NPC.lifeMax;
			NPC.knockBackResist = 0f;
			NPC.npcSlots = 1f;
			NPC.HitSound = SoundID.PlayerHit; NPC.DeathSound = SoundID.PlayerKilled;
			NPC.lavaImmune = false; NPC.noGravity = false; NPC.noTileCollide = false;
			NPC.dontTakeDamageFromHostiles = false; NPC.immortal = false; NPC.dontTakeDamage = false;
			NPC.rarity = 0; NPC.value = 0f;
			NPC.scale = 1f;
			NPC.netAlways = true;
			EnsureDummy();
		}

		public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry) { }

		private bool _buffImmunityFixed;
		/// <summary>
		/// A levy acts like a town NPC, and Calamity makes every such NPC immune to regular buffs (NPCStats.SetDebuffImmunities), so a potion, a drink or a teammate's aura buff would be refused (NPC.AddBuff returns at
		/// buffImmune). Good buffs are the point of an ally: once per body, after every mod's SetDefaults has run, he stops resisting any buff that is not a debuff. Debuffs keep whatever immunity the load gave him.
		/// </summary>
		internal void AllowFriendlyBuffs()
		{
			for (int i = 1; i < NPC.buffImmune.Length; i++) if (!Main.debuff[i] || HitDebuffsOn) NPC.buffImmune[i] = false; // with the player hit sequence a debuff is refused only by the dummy's own gear immunity
		}

		/// <summary>Attach a record to this body (server; clients receive a visual copy via ReceiveExtraAI).</summary>
		public void Bind(SoldierRecord record)
		{
			Record = record;
			record.BodyIndex = NPC.whoAmI;
			record.Dead = false;
			record.CommanderIndex = LevyUtil.FindPlayerByName(record.CommanderName);
			NPC.lifeMax = Math.Max(1, record.MaxHp);
			NPC.life = Math.Clamp(record.CurrentHp <= 0 ? NPC.lifeMax : record.CurrentHp, 1, NPC.lifeMax);
			NPC.GivenName = record.Name;
			ThinkOffset = NPC.whoAmI % LevyConstants.ThinkIntervalTicks;
			State = SoldierState.Idle; StateTimer = 0; TargetIndex = -1; HasMoveGoal = false; _deathHandled = false; DiedOfDot = false;
			HoldPosition = record.Order == SoldierOrder.Hold || record.Order == SoldierOrder.HoldBanners || record.Order == SoldierOrder.Work;
			EnsureDummy();
			ApplyLooks();
			StatsDirty = true;
			Brain_OnBound();
			Combat_OnGearChanged();
			GearTalk_Bound();
			NPC.netUpdate = true;
		}

		/// <summary>
		/// A soldier's HP is its record's, never the difficulty balance's. Vanilla's own scaling (<c>NPC.ScaleStats</c>, Expert / Master / multiplayer) returns before it reaches this hook for a
		/// friendly body with no contact damage, which is what a soldier is, so on a normal run this is never called for one. It exists so that if any path does reach it, the record's value
		/// goes straight back (before a record is bound: the base) instead of a scaled one.
		/// </summary>
		public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
		{
			if (Record != null) { PinLifeMax(); return; }
			NPC.lifeMax = LevyConstants.BaseHp; NPC.life = NPC.lifeMax;
		}

		/// <summary>
		/// Holds this body's vitals at the record's: <c>NPC.lifeMax</c> at <see cref="SoldierRecord.MaxHp"/> (never above <see cref="LevyConstants.MaxSoldierHp"/>, the vanilla player's 500),
		/// <c>NPC.life</c> under it, and the record's mana under <see cref="SoldierRecord.MaxMana"/> (never above <see cref="LevyConstants.MaxMana"/>, 200). Nothing outside the record decides
		/// a soldier's maximum: another mod's NPC hook, a stale network write or difficulty scaling that raised it is put straight back. It runs at the start of every soldier tick, again
		/// just before a hit is applied, and once every NPC (and everything else) has updated (<see cref="SoldierHpPinSystem"/>), so what damage, healing, the roster cards and the nameplates read
		/// is always the record's value. A plain pin, not a rescale: repeated outside changes never drain or heal the soldier. An officer avatar takes its HP from the town NPC and is left alone.
		/// A client's record is a display copy without the crystal counts (and vanilla never syncs <c>lifeMax</c>), so there it can only refuse a maximum above the hard ceiling.
		/// </summary>
		public void PinLifeMax()
		{
			if (Record == null || OfficerMode || Hostile) return; // a hostile body keeps the life its band rules gave it
			if (!LevyUtil.IsServerOrSingle)
			{
				if (NPC.lifeMax > LevyConstants.MaxSoldierHp) NPC.lifeMax = LevyConstants.MaxSoldierHp;
				return;
			}
			int maxHp = Math.Max(1, Record.MaxHp);
			if (NPC.lifeMax != maxHp) NPC.lifeMax = maxHp;
			if (NPC.life > maxHp) NPC.life = maxHp;
			int maxMana = Record.MaxMana;
			if (Record.Mana > maxMana) Record.Mana = maxMana;
		}

		private void EnsureDummy()
		{
			if (Dummy != null) return;
			Dummy = new Player();
			Common.Owner.SoldierOwner.RegisterDummy(Dummy);
			Dummy.whoAmI = DummySlot;
			Dummy.active = true; Dummy.dead = false; Dummy.ghost = false;
			Dummy.width = BodyWidth; Dummy.height = BodyHeight;
			Dummy.direction = 1;
			Dummy.selectedItem = 0;
			Dummy.difficulty = 0;
		}

		internal void ApplyLooks()
		{
			if (Record == null) return;
			Dummy.name = Record.Name;
			Dummy.Male = Record.Male; Dummy.skinVariant = Record.SkinVariant; Dummy.hair = Record.Hair;
			Dummy.hairColor = Record.HairColor; Dummy.skinColor = Record.SkinColor; Dummy.eyeColor = Record.EyeColor;
			Dummy.shirtColor = Record.ShirtColor; Dummy.underShirtColor = Record.UnderShirtColor; Dummy.pantsColor = Record.PantsColor; Dummy.shoeColor = Record.ShoeColor;
			NPC.HitSound = Record.Male ? SoundID.PlayerHit : SoundID.FemaleHit; // vanilla Player.Hurt: Male ? PlayerHit : FemaleHit (SetDefaults only sets the male one)
		}

		/// <summary>
		/// Accessory slots the vanilla pipeline reads off the dummy (armor[3..7]). Slot 8 is the Demon Heart slot, gated on Expert mode and a flag, so a soldier's sixth accessory
		/// (the Guide to Expertise's) is applied by hand after UpdateEquips instead of through a slot that may be locked.
		/// </summary>
		private const int DummyAccessorySlots = 5;

		/// <summary>Applies the accessories beyond <see cref="DummyAccessorySlots"/> the way Player.UpdateEquips would for an unlocked slot (prefix, armor and equip effects).</summary>
		private void ApplyExtraAccessories(Player d)
		{
			Item[] acc = Record.Gear.Accessories;
			int slots = Math.Min(Record.AccessorySlots, acc.Length);
			for (int i = DummyAccessorySlots; i < slots; i++)
			{
				Item it = acc[i];
				if (it == null || it.IsAir || !it.accessory || (it.expertOnly && !Main.expertMode)) continue;
				if (it.type == ItemID.SporeSac && ReferenceEquals(GearUpkeep.Body, this) && GearUpkeep.Mode != 3) continue; // its trap step is hand-made (AccessoryProc.cs); the gear frame does not run it a second time
				d.GrantPrefixBenefits(it);
				d.GrantArmorBenefits(it);
				d.ApplyEquipFunctional(it, false);
			}
			ParityExtraAccessory(d); // an agent's seventh accessory (Master Mode and a Demon Heart)
			// the wings and boots slots: worn by every levy from the start, applied the same way as an accessory beyond the dummy's slots
			ApplyMobilityItem(d, Record.Gear.Wings);
			ApplyMobilityItem(d, Record.Gear.Boots);
		}

		private static void ApplyMobilityItem(Player d, Item it)
		{
			if (it == null || it.IsAir || !it.accessory || (it.expertOnly && !Main.expertMode)) return;
			d.GrantPrefixBenefits(it);
			d.GrantArmorBenefits(it);
			d.ApplyEquipFunctional(it, false);
		}

		/// <summary>The body shows the wings and boots of the mobility slots: PlayerFrame resolves the visible accessories from the dummy's own slots only, so the two are made visible here (draw only).</summary>
		private void ApplyMobilityVisuals(Player p)
		{
			var g = Record?.Gear; if (g == null) return;
			if (g.HasWings && p.wings <= 0) p.UpdateVisibleAccessory(3, g.Wings);
			if (g.HasBoots && p.shoe <= 0) p.UpdateVisibleAccessory(3, g.Boots);
		}

		/// <summary>Copies gear into the dummy's equipment arrays (references, not clones).</summary>
		private Item _blankSlot;
		public void EquipDummy()
		{
			if (Record == null) return;
			var g = Record.Gear;
			// One shared air item fills the unused armor/dye slots; vanilla equip code only reads these slots, never writes them.
			_blankSlot ??= new Item();
			for (int i = 0; i < Dummy.armor.Length; i++) Dummy.armor[i] = _blankSlot;
			for (int i = 0; i < Dummy.dye.Length; i++) Dummy.dye[i] = _blankSlot;
			Dummy.armor[0] = g.Head; Dummy.armor[1] = g.Body; Dummy.armor[2] = g.Legs;
			int slots = Record.AccessorySlots;
			for (int i = 0; i < DummyAccessorySlots && i < slots; i++) Dummy.armor[3 + i] = g.Accessories[i]; // slots past these are applied by hand (ApplyExtraAccessories)
			for (int i = 0; i < 3; i++) Dummy.dye[i] = g.Dyes[i];
			for (int i = 0; i < SoldierGear.AccessorySlots && i < slots; i++) Dummy.dye[3 + i] = g.Dyes[3 + i];
			Dummy.miscEquips[4] = g.HasHook ? g.Hook : _blankSlot; // the hook slot (QuickGrapple reads it)
			Dummy.inventory[0] = UsingSidearm && g.HasSidearm ? g.Sidearm : (g.HasWeapon ? g.Weapon : (_blankSlot ??= new Item()));
			Dummy.selectedItem = 0;
			ReserveWornItems(g);
			// ResetEffects rebuilds statLifeMax / statManaMax from the crystals and fruit the Player has consumed (PlayerLoader.ResetMaxStatsToVanilla): without these the dummy's maximum fell back to 100 life and 20 mana at every pass
			// while its life stayed the body's, and every effect that reads life as a fraction of the maximum (Calamity's regeneration items, Frost Flare, Nebulous Core, the low-health set bonuses) saw a levy at 400% life.
			Dummy.ConsumedLifeCrystals = Math.Clamp(Record.LifeCrystals, 0, LevyConstants.MaxLifeCrystals); Dummy.ConsumedLifeFruit = Math.Clamp(Record.LifeFruit, 0, LevyConstants.MaxLifeFruit); Dummy.ConsumedManaCrystals = Math.Clamp(Record.ManaCrystals, 0, 9);
			Dummy.statLifeMax = Dummy.statLifeMax2 = Math.Max(1, Record.MaxHp);
			Dummy.statLife = Math.Clamp(NPC.life, 1, Dummy.statLifeMax2); // the dummy's life is the body's: gear that reads it (Paladin's Shield above a quarter life, Auric and God Slayer at full life, Frost Flare below a threshold) saw its default 100 until the first gear frame
			Dummy.statManaMax = Dummy.statManaMax2 = Record.BaseMaxMana; // the stat pipeline adds the gear's mana on top (Record.GearMana); SyncDummyMana then holds the pool at the record's total
			SyncDummyMana();
		}

		/// <summary>
		/// A worn item knows whose it is: <c>Item.playerIndexTheItemIsReservedFor</c> is the Player slot the item was made for (SetDefaults stamps Main.myPlayer: the commander's slot in single player). Mods read the wearer through it
		/// (Calamity's reworked vanilla armor sets look up <c>Main.player[head.playerIndexTheItemIsReservedFor]</c> to find the armor being worn), so a levy's gear must name the dummy's slot or the sets are judged on the commander's armor.
		/// </summary>
		private static void ReserveWornItems(SoldierGear g)
		{
			void Mark(Item it) { if (it != null && !it.IsAir && it.playerIndexTheItemIsReservedFor != DummySlot) it.playerIndexTheItemIsReservedFor = DummySlot; }
			Mark(g.Head); Mark(g.Body); Mark(g.Legs);
			for (int i = 0; i < g.Accessories.Length; i++) Mark(g.Accessories[i]);
			Mark(g.Wings); Mark(g.Boots);
		}

		/// <summary>Mirrors the record's mana onto the dummy so modded Shoot / CanUseItem / CheckMana hooks see the real pool (HeldWeaponSwap sets it the same way around a held-weapon shot).</summary>
		private void SyncDummyMana()
		{
			if (Dummy == null || Record == null) return;
			Dummy.statManaMax = Dummy.statManaMax2 = Math.Max(0, Record.MaxMana);
			Dummy.statMana = Math.Clamp(Record.Mana, 0, Dummy.statManaMax2);
		}

		/// <summary>Recomputes defense/damage/movement from gear through the dummy's vanilla stat pipeline (with a manual fallback).</summary>
		public void RefreshStats()
		{
			StatsDirty = false;
			if (OfficerMode) { Officer_RefreshStats(); return; } // officers take their HP/defense from constants + the combat books, not from gear
			if (Record == null) return;
			EquipDummy();
			Stations = global::Levy.Common.Agents.Parity.PlayerRules.OwnStations && AgentBodyOn ? StationBuffSystem.ForPlayer(NPC.Center) : StationBuffSystem.For(NPC.Center, Commander); // (agent) what a player standing there gets: the scene stations and honey; a use station works when it uses it (AGENTSTATIONS)
			MarkStationBuffs();
			_upkeepGear = ComputeUpkeepNeed();
			bool ok = false;
			if (PipelineOk)
			{
				try
				{
					Dummy.position = NPC.position; Dummy.velocity = NPC.velocity;
					bool framed = false;
					if (UpkeepActive || StatFrameNeeded)
					{
						// the per-tick gear frame (SoldierNPC.GearUpkeep.cs) IS the stat pass for these soldiers: same steps, plus the timers, buffs and the mod hooks Player.Update runs
						GearUpkeep.PrepareCountsOncePerTick();
						long t0 = GearUpkeep.Timing ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
						_gearFullNext = true; // a stat refresh always builds in full (SoldierNPC.GearApprox.cs)
						try { GearFrame(); _upkeepFails = 0; framed = true; }
						catch (Exception e) { UpkeepFailed(e); }
						finally { _gearFullNext = false; }
						if (GearUpkeep.Timing) { GearUpkeep.Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - t0; GearUpkeep.Frames++; }
					}
					if (!framed)
					{
						ResetPotionDelayModifier(Dummy);
						Dummy.ResetEffects();
						Dummy.UpdateEquips(DummySlot);
						ApplyExtraAccessories(Dummy);
						UpdateDummyArmorSets(); // resolves head/body/legs first (SoldierNPC.ArmorSets.cs): the dummy never runs Player.Update, which is what fills them
						try { StationBuffSystem.Apply(Dummy, Stations); } catch (Exception e) { Levy.Instance.Logger.Warn("Levy: station buffs failed on a soldier: " + e.Message); }
						try { _buffLifeRegen = ApplyPotionBuffs(Dummy); } catch (Exception e) { _buffLifeRegen = 0; Levy.Instance.Logger.Warn("Levy: potion buffs failed on a soldier: " + e.Message); }
						_modRegenDelta = 0; NoteRegenBase(Dummy);
					}
					Endurance = Math.Clamp(Dummy.endurance, 0f, LevyConstants.MaxEndurance);
					Defense = Dummy.statDefense;
					MoveSpeedMult = Math.Max(0.5f, Dummy.moveSpeed);
					Abilities = Common.Movement.MovementAbilities.FromDummy(Dummy);
					if (global::Levy.Common.Agents.Parity.AgentParity.IsAgent(this)) { Abilities.ApplyPlayerJump(Dummy); if (Common.Movement.PathSearch.AgentNavOn) Abilities.ApplyAgentNav(); } // an agent jumps with a player's own jump numbers, and plans its routes as a player moves (ropes, water, falls, gaps)
					if (Par != null) { Par.LavaAllow = Abilities.LavaAllow = Common.Agents.Parity.BodyLava.AllowFor(this); } // PARITY: lava-proof gear opens lava to the planner
					Aggro = Dummy.aggro; // taunt/stealth gear (Flesh Knuckles +400, Putrid Scent -400, etc.) — EnemyTargeting weighs this exactly like a player's aggro
					ok = true;
				}
				catch (Exception e)
				{
					// Only THIS soldier falls back (and retries later): one bad modded item must not strip flight/dash from the whole army.
					_pipelineRetryAt = Main.GameUpdateCount + (uint)LevyConstants.PipelineRetryTicks;
					if (!_pipelineWarned) { _pipelineWarned = true; Levy.Instance.Logger.Warn("Levy: vanilla stat pipeline failed on soldier '" + SoldierName + "' (" + GearSummary() + "), using manual stats for " + LevyConstants.PipelineRetryTicks / 60 + "s then retrying: " + e); }
				}
			}
			if (!ok)
			{
				int def = 0; foreach (var it in Record.Gear.AllItems()) if (!it.accessory || true) def += it.defense;
				Defense = def; MoveSpeedMult = 1f; Aggro = 0; Endurance = 0f; _buffLifeRegen = 0; Abilities = new Common.Movement.MovementAbilities();
			}
			if (ExtraDefense != null) { try { Defense += ExtraDefense(this); } catch { } }
			if (Common.Options.LevyOptions.StatsOn) Defense = Common.Options.LevyOptions.AdjustDefense(this, Defense); // dev switch (LEVY_SURV=parity/veteran); off by default
			NPC.defense = Hostile ? Math.Min(Defense, HostileDefenseCap) : Defense;
			PinLifeMax(); // HP comes from the record, not from gear
		}

		/// <summary>Weapon damage after the dummy's stat pipeline (crit excluded). Manual fallback uses item damage.</summary>
		public int WeaponDamage(Item item)
		{
			if (item == null || item.IsAir) return 0;
			if (PipelineOk && !_badDamageItems.Contains(item.type))
			{
				try
				{
					Dummy.inventory[0] = item;
					int dmg = Dummy.GetWeaponDamage(item);
					if ((Stations & StationFlags.Sharpening) != 0 && item.CountsAsClass(DamageClass.Melee)) dmg += LevyConstants.SharpenedMeleeFlatDamage;
					return Math.Max(1, (int)Math.Round(dmg * WeaponUse.RateComp(item)));
				}
				catch (Exception e)
				{
					// Blacklist just this weapon type (plain item damage from now on); the pipeline stays on for every other item and soldier.
					if (_badDamageItems.Add(item.type)) Levy.Instance.Logger.Warn("Levy: GetWeaponDamage threw for item " + item.Name + " (type " + item.type + "); using its plain damage: " + e);
				}
			}
			return Math.Max(1, (int)Math.Round(item.damage * WeaponUse.RateComp(item)));
		}

		private string GearSummary()
		{
			try { var sb = new System.Text.StringBuilder(); foreach (var it in Record.Gear.AllItems()) if (it != null && !it.IsAir) sb.Append(it.Name).Append(", "); return sb.ToString().TrimEnd(',', ' '); }
			catch { return "?"; }
		}

		/// <summary>Keeps the dummy where the body is. Called every tick before Draw/partials run.</summary>
		public void SyncDummyTransform()
		{
			Dummy.position = NPC.position; Dummy.velocity = NPC.velocity;
			Dummy.oldPosition = NPC.oldPosition; Dummy.oldVelocity = NPC.oldVelocity; // modded minions that hover over their owner read Player.oldPosition (a zeroed one parks them outside the world)
			Dummy.direction = NPC.direction == 0 ? 1 : NPC.direction;
			Dummy.gravDir = 1f; Dummy.active = true; Dummy.dead = false; Dummy.ghost = false;
			Dummy.statLife = NPC.life; Dummy.statLifeMax2 = Math.Max(1, NPC.lifeMax);
			Dummy.whoAmI = DummySlot;
			if (!global::Levy.Common.Agents.Parity.AgentParity.SyncDummy(this)) global::Levy.Common.Targeting.BiomeMirror.Apply(Dummy, CommanderIndex, NPC.Center); // an agent body has its own biome flags (Common/Agents/Parity); every normal levy mirrors the commander
			SyncDummyMana();
		}

		public override void AI()
		{
			long pt = global::Levy.Common.Util.LevyProf.Begin();
			bool prevSide = Common.Targeting.HostileSide.Active; Common.Targeting.HostileSide.Active = Hostile; // HOSTILE SEAM: a hostile body asks every "who is my enemy" question for the other side (SoldierNPC.Hostile.cs)
			if (Hostile) global::Levy.Common.Movement.ThreatField.HostileSeen = Main.GameUpdateCount;
			int prevLava = Common.Movement.TileNav.LavaAllow; if (Par != null) Common.Movement.TileNav.LavaAllow = Par.LavaAllow; // PARITY (agent bodies only): a lava-proof body walks lava as open ground (BodyLava.AllowFor)
			try { AIBody(); } finally { Common.Movement.TileNav.LavaAllow = prevLava; Common.Targeting.HostileSide.Active = prevSide; global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.AI, pt); }
		}

		private void AIBody()
		{
			if (Record == null) { if (LevyUtil.IsServerOrSingle) { NPC.active = false; NPC.netUpdate = true; } return; }
			long pd = global::Levy.Common.Util.LevyProf.Begin();
			EnsureDummy();
			if (!_buffImmunityFixed) { _buffImmunityFixed = true; AllowFriendlyBuffs(); }
			PinLifeMax(); // before anything reads lifeMax (the dummy's life stats just below, damage, fear): a max another mod raised since last tick is put back first
			SyncDummyTransform();
			global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Dummy, pd);
			if (LevyUtil.IsClient)
			{
				// clients only animate; the server owns the brain. Mirror the held-item animation countdown so swings look smooth
				// between net updates (SendExtraAI carries ItemAnimation/ItemAnimationMax on every netUpdate).
				if (OfficerMode) { Officer_ClientTick(); return; } // drive the parked town NPC (vanilla draws and animates it from what the avatar feeds it)
				if (ItemAnimation > 0) ItemAnimation--;
				if (AttackCooldown > 0) AttackCooldown--;
				if (PotionSickness > 0) PotionSickness--; // mirrored cooldown for the nameplate pip; resynced on every netUpdate
				Movement_ClientAnimate();
				TickMovementFx(); // cosmetic dust and sound only (SoldierNPC.MovementFx.cs)
				return;
			}
			if (OfficerMode)
			{
				// An officer avatar reuses the soldier MOVEMENT unchanged, but posture (not the soldier brain) sets its goal, and it runs
				// the officer kit and its own weapon instead of soldier combat. No roster coupling: the synthetic record is never listed.
				if (StatsDirty || ++_statsTimer >= 60) { _statsTimer = 0; Officer_RefreshStats(); }
				Damage_Update();
				if (!IsAlive) return;
				Officer_Think();
				Movement_Update();
				TickMovementFx();
				Officer_Act();
				SyncDummyTransform();
				return;
			}
			pd = global::Levy.Common.Util.LevyProf.Begin();
			// The once-a-second stat refresh is staggered by body index: an army summoned or loaded in one tick otherwise refreshes all together, one tick in sixty carrying the whole army's re-equip (a ~10 ms tick).
			if (!_statsPhased) { _statsPhased = true; if (global::Levy.Common.Util.LevyProf.Opt) _statsTimer = NPC.whoAmI * 7 % 60; }
			bool dormant = UpdateGearDormancy(); // a levy that has stood calm and far from every enemy for a while (SoldierNPC.GearUpkeep.cs)
			_gearDormant = dormant;
			if (StatsDirty || ++_statsTimer >= (dormant ? DormantStatsTicks : 60)) { _statsTimer = 0; RefreshStats(); }
			else if (_upkeepGear) { if (!dormant || GearDormantDue()) GearTick(); } // per-tick gear upkeep (SoldierNPC.GearUpkeep.cs); RefreshStats ran the same frame this tick when it was due
			global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Stats, pd);
			pd = global::Levy.Common.Util.LevyProf.Begin();
			Rippers_Tick(); // Calamity's Rage and Adrenaline (SoldierNPC.Rippers.cs)
			global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Rip, pd);
			long pq = global::Levy.Common.Util.LevyProf.Begin();
			Damage_Update();
			global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Dmg, pq);
			if (!IsAlive) return;
			if ((int)Main.GameUpdateCount % LevyConstants.ThinkIntervalTicks == ThinkOffset && !MindControlled) Brain_Think(); // a mind-controlled body takes orders from its player (Common/Observe)
			pq = global::Levy.Common.Util.LevyProf.Begin();
			bool mind = MindDirect; // a player's keys drive this body: its own fear, goals, routes, hooks and dodges stay out of it (SoldierNPC.MindDrive.cs)
			if (!mind) Fear_Update();
			global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Fear, pq);
			MindControl_Drive();
			pq = global::Levy.Common.Util.LevyProf.Begin();
			if (mind) MindMove();
			else if (!Sit_Hold() && !Leisure_Hold() && !Fizz_Flight() && !Knock_Hold() && !Agent_Hold()) Movement_Update(); // Agent_Hold: an agent body moved by hand this tick (Common/Agents/Body) // a seated levy stays on its seat (SoldierNPC.Sit.cs); a knocked Fizzy body flies on its momentum (SoldierNPC.Fizz.cs)
			global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Move, pq);
			TickJumpEffects(); // the real OnStarted of every non-vanilla extra jump spent (SoldierNPC.JumpFx.cs)
			TickMovementFx(); // cosmetic dust and sound only (SoldierNPC.MovementFx.cs); a dedicated server returns at once
			pq = global::Levy.Common.Util.LevyProf.Begin();
			WormAimBegin((int)Main.GameUpdateCount);
			try { Combat_Update(); } finally { global::Levy.Common.Weapons.Aiming.Prefer = null; }
			global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Combat, pq);
			MindControl_Act();
			Record.CurrentHp = NPC.life;
			pd = global::Levy.Common.Util.LevyProf.Begin();
			SyncDummyTransform();
			global::Levy.Common.Util.LevyProf.End(global::Levy.Common.Util.LevyProf.Dummy, pd);
		}

		/// <summary>Vanilla's own NPC-vs-friendly-NPC contact (NPC.GetHurtByOtherNPCs) would strike the body a second time for the same touch: ContactDamage already takes it by the player's rules. A hostile body is still hurt by the friendly side.</summary>
		public override bool CanBeHitByNPC(NPC attacker) => global::Levy.Common.Util.HostileContact.AllowsVanillaStrike(Hostile);
		public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
		{
			PinLifeMax(); // the hit lands on the record's maximum, whatever ran since the last pin
			Fizz_ModifyHit(ref modifiers); // a Fizzy body takes six times the knockback and its knockback immunity becomes damage reduction (SoldierNPC.Fizz.cs)
			// NPC defense is half as effective as player defense in Classic; soldiers use the player's per-mode value.
			modifiers.DefenseEffectiveness *= PreResolved ? 0f : LevyUtil.ModeDefenseEffectiveness() / 0.5f; // after the player sequence the formula is already in the number
			if (Endurance > 0f && !PreResolved) modifiers.FinalDamage *= 1f - Endurance; // Player.Hurt applies endurance the same way (Endurance potion, Worm Scarf, Brain of Confusion)
			if (!PlayerHitOn) modifiers.FinalDamage *= Rippers_IncomingMult(); // a full Calamity adrenaline bar halves the hit (with the player sequence Calamity's own hook on the dummy does it)
			if (Common.Options.LevyOptions.SurvOn) modifiers.FinalDamage *= 1f - Common.Options.LevyOptions.FormationDr(this); // formation defense (config FormationDefense)
		}

		public override bool CheckDead()
		{
			if (_deathHandled) return true;
			_deathHandled = true;
			if (LevyUtil.IsServerOrSingle) { KillAnchoredProjectiles(); HookOnDeath(); } // minions, lashes, boomerangs and hooks go with their soldier
			if (OfficerMode) { if (LevyUtil.IsServerOrSingle) Officer_OnDeath(); return true; } // the officer fell: end the commission, un-park the town NPC (not the roster path)
			if (LevyUtil.IsServerOrSingle && Record != null)
			{
				Record.CurrentHp = 0;
				RosterSystem.Instance.OnBodyDied(this, LastAttackerType, LastAttackerName);
			}
			return true;
		}

		public override bool PreKill() => false; // no vanilla loot; the roster handles drops
		public override bool CheckActive() => false; // never despawn by distance
		public override bool? CanFallThroughPlatforms() => WantsToFallThrough ? true : null;
		public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
		public override bool? CanBeHitByItem(Player player, Item item) => false;
		public override bool? CanBeHitByProjectile(Projectile projectile) => projectile.friendly && !projectile.hostile ? false : null;
		public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;
		public override bool NeedSaving() => false;
		public override bool UsesPartyHat() => false;

		public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			if (Record == null) return false;
			bool drawn = false;
			long pt = global::Levy.Common.Util.LevyProf.Begin(); // LEVY_PROF=1 only (client profiler): the time of a levy body's draw
			Draw_PreDraw(spriteBatch, screenPos, drawColor, ref drawn);
			if (pt != 0) { global::Levy.Common.Util.ClientProf.SoldierBody += System.Diagnostics.Stopwatch.GetTimestamp() - pt; global::Levy.Common.Util.ClientProf.SoldiersDrawn++; }
			return !drawn; // if nothing drew the body, fall back to the placeholder texture
		}

		public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			if (Record == null) return;
			long pt = global::Levy.Common.Util.LevyProf.Begin();
			Draw_PostDraw(spriteBatch, screenPos, drawColor);
			if (pt != 0) global::Levy.Common.Util.ClientProf.SoldierPlate += System.Diagnostics.Stopwatch.GetTimestamp() - pt;
		}

		// ---- chat ----
		// Officer avatars stay chattable so a click on an officer always lands, whichever of the two co-located bodies the cursor picks (this one, or the parked
		// town NPC vanilla draws); a click that lands here is immediately re-pointed at the town NPC by RedirectOfficerShopTalk, so its own shop/chat opens as normal.
		public override bool CanChat() => Record != null && !AgentLevyOnScreen && (OfficerMode || (IsRegular && State != SoldierState.Routed)); // a levy can be talked to mid-fight; only a routed one (panicked, running) cannot. An agent levy has no talk window: a right-click opens the chat box (AgentClientTalk)
		public override string GetChat() => OfficerMode ? "" : AgentLevyOnScreen ? global::Levy.Common.Agents.Link.AgentClientTalk.Hint(Record?.Name) : DialogueSystem.ChatLine(this);

		/// <summary>True on a client or in single player when this levy is an agent levy (the server's agent roster lists it): the talk window, Levy orders and the gear window are not offered for it. Always false for an ordinary levy.</summary>
		private bool AgentLevyOnScreen => global::Levy.Common.Agents.Link.AgentClientTalk.IsAgentLevy(NPC);

		/// <summary>Hovering an agent levy shows its name, its life and how to talk to it; the vanilla hover (name and life, the talk cursor) is kept for every other levy.</summary>
		public override bool PreHoverInteract(bool mouseIntersects)
		{
			if (!AgentLevyOnScreen) return true;
			if (mouseIntersects && !Main.LocalPlayer.mouseInterface && !Main.mouseText) { Main.instance.MouseTextHackZoom(global::Levy.Common.Agents.Link.AgentClientTalk.HoverText(NPC)); Main.mouseText = true; }
			return false;
		}
		public override void SetChatButtons(ref string button, ref string button2)
		{
			if (OfficerMode) return; // the town NPC the talk is redirected to supplies its own buttons
			if (AgentLevyOnScreen) { button = ""; button2 = ""; return; } // an agent levy takes no Levy order and no gear swap
			button = LevyUtil.T("UI.ChatOrders");
			button2 = AcceptsAmmo(Main.LocalPlayer.HeldItem) ? LevyUtil.T("UI.ChatHandAmmo") : LevyUtil.T("UI.ChatGear");
		}

		/// <summary>
		/// Client: when the local player talks to an officer avatar, re-point talkNPC at the parked (co-located) town NPC so vanilla opens THAT NPC's shop/chat.
		/// Run after input each frame (LevyPlayer.PostUpdate), before the chat UI draws, so the avatar's own chat window is never shown.
		/// </summary>
		public static void RedirectOfficerShopTalk(Player player)
		{
			if (player == null || !player.active) return;
			int t = player.talkNPC;
			if (t < 0 || t >= Main.maxNPCs) return;
			NPC n = Main.npc[t];
			if (n.active && n.ModNPC is SoldierNPC s && s.OfficerMode)
			{
				NPC town = s.OfficerTownNpc;
				if (town != null && town.active) player.SetTalkNPC(town.whoAmI); // once: next frame talkNPC is the town NPC, not an avatar
			}
		}

		/// <summary>True when this soldier's ranged weapon can actually use the held ammo (not gel, coins, or the wrong ammo id).</summary>
		public bool AcceptsAmmo(Item stack)
		{
			if (stack == null || stack.IsAir || stack.ammo <= 0 || stack.IsACoin) return false;
			var w = Record?.Gear.Weapon;
			if (w == null || w.IsAir || w.useAmmo <= 0) return false;
			return stack.ammo == w.useAmmo;
		}

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (OfficerMode) return; // never the soldier radial for an officer; the redirect hands talk to the town NPC instead
			if (AgentLevyOnScreen) return; // an agent levy: no orders radial, no gear window, no ammo handed into a Levy pouch
			if (firstButton) { Common.UI.UISystem.Instance.ToggleRadial(); return; }
			var held = Main.LocalPlayer.HeldItem;
			if (!AcceptsAmmo(held)) { Common.UI.LevyInventorySystem.Open(Record); return; } // second button with nothing to hand over: the levy's gear window

			int type = held.type, count = held.stack;
			held.TurnToAir(); // the handing client consumes first (server-authoritative add), so the stack is never duplicated
			if (LevyUtil.IsClient) { var p = Common.Net.LevyPackets.New(Common.Net.LevyPacket.HandAmmo); p.Write(NPC.whoAmI); p.Write(type); p.Write(count); p.Send(); }
			else { int left = GiveAmmo(type, count); if (left > 0) Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_Misc("Levy:HandAmmo"), type, left); }
		}

		/// <summary>Adds up to <paramref name="count"/> of ammo type to the pouch (server). Returns the amount that did not fit or did not match the weapon.</summary>
		public int GiveAmmo(int type, int count)
		{
			if (Record == null || type <= 0 || type >= ItemLoader.ItemCount || count <= 0) return count;
			var w = Record.Gear.Weapon;
			if (w == null || w.IsAir || w.useAmmo <= 0 || ContentSamples.ItemsByType[type].ammo != w.useAmmo) return count;
			var pouch = Record.Gear.Ammo;
			if (!pouch.IsAir && pouch.type != type) return count;
			int room = LevyConstants.AmmoPouchMax - (pouch.IsAir ? 0 : pouch.stack);
			int take = Math.Min(room, count); if (take <= 0) return count;
			if (pouch.IsAir) { pouch.SetDefaults(type); pouch.stack = take; } else pouch.stack += take;
			Combat_OnGearChanged();
			return count - take;
		}

		/// <summary>Gear or grade changed from outside (promotion, crystals, armory issue): re-read the weapon profile and stats.</summary>
		public void NotifyGearChanged() { StatsDirty = true; Combat_OnGearChanged(); NPC.netUpdate = true; GearTalk_Check(); }

		/// <summary>Orders arrive here (server) from the roster.</summary>
		public void ReceiveOrder(SoldierOrder order)
		{
			if (Record == null) return;
			if (AgentBodyOn) return; // Levy's orders do not apply to an agent body (its own set_tactics and actions steer it)
			if (MutinySystem.IsMutinous(Record)) return; // a mutineer refuses every order until he is paid
			Record.Order = order; HoldPosition = order == SoldierOrder.Hold || order == SoldierOrder.Work;
			if (order == SoldierOrder.Hold || order == SoldierOrder.Work) Record.HoldPos = NPC.Center;
			Brain_OnOrder(order);
			NPC.netUpdate = true;
		}

		// ---- net sync: clients need enough to draw and label ----
		public override void SendExtraAI(BinaryWriter writer)
		{
			bool has = Record != null; writer.Write(has); if (!has) return;
			writer.Write(Record.Id); writer.Write(Record.Name ?? ""); writer.Write((byte)Record.Kind); writer.Write((byte)Record.Grade); writer.Write((byte)Record.Temperament); writer.Write(Record.Veteran);
			writer.Write((byte)State); writer.Write((short)TargetIndex); writer.Write(Record.Fear); writer.Write(UsingSidearm); writer.Write(AimRotation); writer.Write((short)ItemAnimation); writer.Write((short)ItemAnimationMax);
			writer.Write(Record.Hair); writer.Write(Record.SkinVariant); writer.Write(Record.Male);
			writer.WriteRGB(Record.HairColor); writer.WriteRGB(Record.SkinColor); writer.WriteRGB(Record.EyeColor); writer.WriteRGB(Record.ShirtColor); writer.WriteRGB(Record.UnderShirtColor); writer.WriteRGB(Record.PantsColor); writer.WriteRGB(Record.ShoeColor);
			writer.Write(Record.CommanderName ?? ""); writer.Write(Record.HomeBarracksId);
			Record.Gear.WriteVisual(writer);
			writer.Write((byte)Math.Min(255, (PotionSickness + 29) / 30)); // potion sickness, whole seconds remaining (rounded up)
			writer.Write((short)Math.Clamp(Aggro, short.MinValue, short.MaxValue)); // taunt weight, so client-side target searches weigh this soldier like the server
			writer.Write(Record.Mutinous); // balances the ReceiveExtraAI read below; also keeps the wage-mutiny tint in sync between roster snapshots
			// ---- officer avatar (OfficerMode only): clients need the link to find, co-locate and drive the town NPC (vanilla draws it) ----
			writer.Write(OfficerMode);
			if (OfficerMode) { writer.Write(OfficerTownIndex); writer.Write(OfficerTownType); }
			HookWriteNet(writer); // grappled: clients draw the chain
			writer.Write(Sit_NetFlag()); // seated: clients draw the sitting pose
			writer.Write(Leisure_NetByte()); // the pastime: clients draw the prop and the pose (SoldierNPC.Leisure.cs)
		}

		public override void ReceiveExtraAI(BinaryReader reader)
		{
			if (!reader.ReadBoolean()) { Record = null; return; }
			Record ??= new SoldierRecord();
			Record.Id = reader.ReadInt32(); Record.Name = reader.ReadString(); Record.Kind = (SoldierKind)reader.ReadByte(); Record.Grade = (Grade)reader.ReadByte(); Record.Temperament = (Temperament)reader.ReadByte(); Record.Veteran = reader.ReadBoolean();
			int prevAnim = ItemAnimation;
			State = (SoldierState)reader.ReadByte(); TargetIndex = reader.ReadInt16(); Record.Fear = reader.ReadSingle(); UsingSidearm = reader.ReadBoolean(); AimRotation = reader.ReadSingle(); ItemAnimation = reader.ReadInt16(); ItemAnimationMax = reader.ReadInt16();
			bool newUse = ItemAnimation > 0 && ItemAnimation == ItemAnimationMax && prevAnim != ItemAnimation;
			Record.Hair = reader.ReadInt32(); Record.SkinVariant = reader.ReadInt32(); Record.Male = reader.ReadBoolean();
			Record.HairColor = reader.ReadRGB(); Record.SkinColor = reader.ReadRGB(); Record.EyeColor = reader.ReadRGB(); Record.ShirtColor = reader.ReadRGB(); Record.UnderShirtColor = reader.ReadRGB(); Record.PantsColor = reader.ReadRGB(); Record.ShoeColor = reader.ReadRGB();
			Record.CommanderName = reader.ReadString(); Record.HomeBarracksId = reader.ReadInt32();
			Record.Gear.ReadVisual(reader);
			int prevSickness = PotionSickness;
			PotionSickness = reader.ReadByte() * 30;
			// a drink: the sickness jumps up by a potion's worth (the mirror only counts down between syncs). The server cannot play the sound, so each client plays it where the levy stands, as a player's drink is heard.
			if (_potionNetSeen && Main.netMode == NetmodeID.MultiplayerClient && PotionSickness - prevSickness > LevyConstants.PotionDrinkSoundJumpTicks) Terraria.Audio.SoundEngine.PlaySound(SoundID.Item3, NPC.Center);
			_potionNetSeen = true; // the first message of a new body only says where its sickness stands
			Aggro = reader.ReadInt16();
			Record.Mutinous = reader.ReadBoolean();
			bool wasOfficer = OfficerMode;
			OfficerMode = reader.ReadBoolean();
			if (OfficerMode) { OfficerTownIndex = reader.ReadInt32(); OfficerTownType = reader.ReadInt32(); if (!wasOfficer) _offDef = null; }
			else { OfficerTownIndex = -1; OfficerTownType = -1; }
			HookReadNet(reader);
			Sit_ReadNet(reader.ReadBoolean());
			Leisure_ReadNet(reader.ReadByte());
			Record.BodyIndex = NPC.whoAmI; Record.CommanderIndex = LevyUtil.FindPlayerByName(Record.CommanderName);
			NPC.GivenName = Record.Name;
			EnsureDummy(); ApplyLooks(); EquipDummy();
			if (newUse && !Main.dedServ)
			{
				var held = Dummy.inventory[0];
				if (held != null && !held.IsAir) { var useSound = WeaponUse.SoundOf(held); if (useSound.HasValue) Terraria.Audio.SoundEngine.PlaySound(useSound.Value, NPC.Center); }
			}
		}

		// =====================================================================================================
		// Partial method contracts. Each is implemented in exactly one other file (see PLAN.md §4). Unimplemented
		// parts compile to nothing, so every agent can build in isolation; integration greps that all exist.
		// =====================================================================================================
		partial void Brain_Think();                          // SoldierNPC.Brain.cs   — every 6 ticks, staggered
		partial void Brain_OnOrder(SoldierOrder order);      // SoldierNPC.Brain.cs
		partial void Brain_OnBound();                        // SoldierNPC.Brain.cs   — record just bound (spawn/respawn)
		partial void Movement_Update();                      // SoldierNPC.Movement.cs — every tick (server)
		partial void Movement_ClientAnimate();               // SoldierNPC.Movement.cs — every tick (client): leg/jump animation flags only
		partial void Movement_OnTeleported();                // SoldierNPC.Movement.cs
		partial void Combat_Update();                        // SoldierNPC.Combat.cs  — every tick (server)
		partial void Combat_OnGearChanged();                 // SoldierNPC.Combat.cs  — re-read Weapon profile, StatsDirty = true
		partial void Fear_Update();                          // SoldierNPC.Fear.cs    — every tick (server)
		partial void Fear_OnDamaged(int damage, int attackerIndex); // SoldierNPC.Fear.cs
		partial void Damage_Update();                        // SoldierNPC.Damage.cs  — every tick (server): immunity, contact damage, regen, potions
		partial void Draw_PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor, ref bool drawn); // SoldierNPC.Draw.cs
		partial void Draw_PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor);               // SoldierNPC.Draw.cs
	}

	/// <summary>
	/// Re-pins every soldier body's vitals to its record (<see cref="SoldierNPC.PinLifeMax"/>) after the other hooks have run. Another mod's NPC hooks (a global HP buff for friendly or
	/// town-like NPCs, say) run after the soldier's own <see cref="SoldierNPC.AI"/> in the same tick, so a pin inside AI alone would leave their value standing until the next tick. This
	/// pins once all NPCs have updated (before projectiles and items apply their hits) and once more at the very end of the tick (before anything draws), so the roster cards and
	/// nameplates never see a maximum the record did not give.
	/// </summary>
	public sealed class SoldierHpPinSystem : ModSystem
	{
		public override void PostUpdateNPCs() => PinAll();
		public override void PostUpdateEverything() => PinAll();

		private static void PinAll()
		{
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (n.active && n.ModNPC is SoldierNPC s) s.PinLifeMax();
			}
		}
	}
}
