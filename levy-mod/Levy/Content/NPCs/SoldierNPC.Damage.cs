using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common;
using Levy.Common.Dialogue;
using Levy.Common.Fear;
using Levy.Common.Globals;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Targeting;
using Levy.Common.Util;
using Levy.Content.Buffs;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// Damage intake for a soldier body (server / single player): immune frames, enemy contact damage, hostile-projectile
	/// bookkeeping (attacker, fear, barks), natural regen, armory potions, hit effects and lava attribution.
	/// <para/>Vanilla facts this file leans on (Terraria 1.4.4.9 / tML 2026.08, read from the decompiled source):
	/// <list type="bullet">
	/// <item>Player.Update_NPCCollision: contact damage = Main.DamageVar(npc.damage * meleeMultiplier, -luck) with no extra mode
	/// factor (NPC.ScaleStats already multiplied npc.damage by the mode's EnemyDamageMultiplier). NPC.GetMeleeCollisionData widens
	/// the attacker rectangle / raises the multiplier for a few enemies. The Empress (636) cannot hurt while ai[0] is 0 or 10.</item>
	/// <item>Projectile.Damage: a hostile projectile hurts a PLAYER for Main.DamageVar(damage, -luck) * 2 in every mode, but hits
	/// a friendly NPC through modifiers.ToHitInfo(damage, ...) at x1. ModifyHitByProjectile doubles SourceDamage so soldiers die
	/// like players. Vanilla writes npc.immune[owner] (5-10 ticks) BEFORE OnHitByProjectile and has no global immunity for NPCs;
	/// <see cref="SoldierProjectileImmunity"/> (GlobalNPC.CanBeHitByProjectile) supplies the player-style window.</item>
	/// <item>NPC.StrikeNPC calls HitEffect BEFORE checkDead, and OnHitByProjectile runs AFTER StrikeNPC, so the killer of a
	/// projectile death is recorded in ModifyHitByProjectile (pre-strike) and lava is recognised inside HitEffect.</item>
	/// <item>NPC.Collision_LavaCollision: sets immune[255] = 30, adds Burning and strikes 50 (StrikeNPCNoInteraction) every 30 ticks;
	/// friendly NPCs are not exempt. NPCs take no fall damage anywhere in NPC.cs.</item>
	/// </list>
	/// </summary>
	public partial class SoldierNPC
	{
		private int _regenCounter;
		private int _buffPotionCooldown;
		private int _armoryRetry;
		/// <summary>Our own SimpleStrikeNPC is running: HitEffect must not re-attribute the hit.</summary>
		private bool _contactStriking;
		/// <summary>ModifyHitByProjectile ran this tick: HitEffect must not treat the strike as lava.</summary>
		private bool _projectileStriking;

		partial void Damage_Update()
		{
			if (ImmuneTime > 0) ImmuneTime--;
			if (AllImmune > 0) AllImmune--;
			for (int k = 0; k < SlotImmune.Length; k++) if (SlotImmune[k] > 0) SlotImmune[k]--;
			if (TicksSinceDamaged < LevyConstants.TicksSinceDamagedCap) TicksSinceDamaged++;
			if (PotionSickness > 0) PotionSickness--;
			if (_buffPotionCooldown > 0) _buffPotionCooldown--;
			if (_armoryRetry > 0) _armoryRetry--;
			_projectileStriking = false;
			_hitPaladins.Clear(); // a share picked for a hit that never landed (SoldierNPC.ArmorSets.cs)
			if (!IsAlive) return;
			Fall_Update();
			if (!IsAlive) return;
			// a hostile body takes no contact damage from the enemy side it belongs to. A hit with its own immunity slot (a boss's Bosses slot) is gated by that slot, not by the general window; an all-types window (dash, parry, dodge) closes both.
			if (!Hostile && (ImmuneTime == 0 || (HostileContact.Parity && HostileContact.Slots && AllImmune == 0))) ContactDamage();
			DebuffDot(); // the debuffs on the body hurt it by the player's rules (SoldierNPC.PlayerHit.cs)
			if (!IsAlive) return;
			Bleedout_Update(); // Calamity's Chalice of the Blood God: the part of a hit it deferred is taken a little each tick, as a player takes it (SoldierNPC.Bleedout.cs)
			if (!IsAlive) return;
			if (IsAlive && (ImmuneTime == 0 || AgentHazardRule)) TileHazards(); // spikes, thorns, meteorite and the like, when the setting is on (SoldierNPC.TileHazards.cs); an agent body's touch step runs every tick and keeps its own cooldown (AGENTHAZARDS)
			if (!IsAlive) return;
			Regen();
			Potions();
		}

		// ------------------------------------------------------------------------------------------------------
		// Contact damage from hostile NPCs (mirrors Player.Update_NPCCollision; vanilla has no NPC-vs-NPC contact)
		// ------------------------------------------------------------------------------------------------------
		private void ContactDamage()
		{
			if (AllImmune > 0 && HostileContact.Parity && HostileContact.Slots) return; // an all-types window closes the general window and every slot
			Rectangle mine = NPC.Hitbox;
			float cx = NPC.Center.X;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC a = Main.npc[i];
				if (!a.active || a.friendly || a.damage <= 0 || i == NPC.whoAmI) continue;
				if (!HostileContact.InBroadPhase(a, mine)) continue;
				if (!HostileContact.Hits(a, i, mine, Dummy ?? HostileContact.Stand, NPC, out int rawSlot, out float mult)) continue; // the player's own rules: the boss's CanHitPlayer, its collision data, then the rectangle
				int slot = HostileContact.EffectiveSlot(rawSlot);
				if (slot < 0 ? ImmuneTime > 0 : SlotImmune[slot] > 0) continue; // Player.Update_NPCCollision: a general hit waits on the general window, a slot hit on its own slot

				int dir = a.Center.X < cx ? 1 : -1;
				int raw = Math.Max(1, Main.DamageVar(a.damage * mult * global::Levy.Common.Officers.PaintGlobalNPC.DamageMult(a))); // a paint-soaked attacker hits softer
				ReflectThorns(a, raw, -dir); // Turtle / Cactus thorns hit back whether or not the blow lands (Player.Update_NPCCollision)
				if (TryShadowDodge()) return; // Hallowed armor's dodge: no wound, 80 ticks of immunity
				LastAttackerIndex = i; LastAttackerType = a.type; LastAttackerName = a.GivenOrTypeName;
				int done;
				HitResult seq = PlayerSequence(a, null, raw, dir, rawSlot); // the player's own hit sequence on the dummy (SoldierNPC.PlayerHit.cs)
				if (seq.Ran && seq.Dodged) { AfterDodge(); return; }
				_contactStriking = true;
				PreResolved = seq.Ran;
				PendingContactScale = IncomingSetScale() * global::Levy.Common.Util.BannerBuffs.Defense(CommanderIndex, a); // Solar shield / Beetle orbs / Paladin's Shield share, folded into the strike by SoldierSetHitScale
				try { done = NPC.SimpleStrikeNPC(seq.Ran ? seq.Damage : raw, dir, false, NPC.knockBackResist > 0f ? LevyConstants.FizzContactKnockback : 0f, null, false, 0f, true); } // ModifyIncomingHit applies the player defense formula (or, after the sequence, only the body's endurance); the server broadcasts the strike (a Fizzy body, the only one with knockback resistance above 0, is knocked back)
				finally { _contactStriking = false; PendingContactScale = 1f; PreResolved = false; }
				if (HitDbg != null)
				{
					HitDbgAdd("contact:" + a.TypeName + "/" + a.type, done);
					if (!HostileContact.PlayerRules(a, i, mine, Dummy ?? HostileContact.Stand, out _, out _)) HitDbgAdd("notplayer:" + a.TypeName, done); // harness: damage taken where a player standing there would not have been hit
				}
				SeqSourceDamage = seq.Ran ? seq.Info.SourceDamage : 0;
				try { AfterHit(done, i, slot); } finally { SeqSourceDamage = 0; }
				if (seq.Ran && IsAlive) PlayerOnHit(a, null, in seq, dir); // the attacker's on-hit hooks, the debuffs, the knockback
				return; // one contact hit per tick; immune frames gate the rest
			}
		}

		/// <summary>Shared bookkeeping after any attributed hit (contact or hostile projectile).</summary>
		internal int HitsTaken;
		/// <summary>Harness telemetry (null = off): damage a levy took by source, "contact:Queen Bee" or "proj:Stinger&lt;-Queen Bee" mapped to (damage, hits).</summary>
		internal static System.Collections.Generic.Dictionary<string, (long dmg, int n)> HitDbg;
		internal static void HitDbgAdd(string k, int d) { if (HitDbg == null) return; HitDbg.TryGetValue(k, out var v); HitDbg[k] = (v.dmg + d, v.n + 1); }
		/// <summary>
		/// Post-hit immunity window, player parity: Player.Hurt (case cooldownCounter -1) gives 40 ticks, 20 when the hit did exactly 1 damage, and
		/// Cross Necklace / Star Veil (longInvince) double it. The dummy's longInvince is current after RefreshStats. A soldier whose gear frame runs
		/// also takes the dummy's real Player.Hurt result in <see cref="GearOnHurt"/> (mod additions such as Calamity's Deific Amulet frames).
		/// </summary>
		internal int HitImmuneTicks(int damageDone)
		{
			if (!LevyConstants.PlayerParityIFrames) return LevyConstants.ImmuneTicksOnHit;
			bool longI = Dummy != null && Dummy.longInvince;
			return ImmuneScaled(damageDone <= 1 ? (longI ? 40 : 20) : (longI ? 80 : 40));
		}

		/// <summary>A post-hit window as this body takes it: Levy's <see cref="LevyConstants.HitImmuneScale"/> of the player's, or, for an agent body, the player's own (AGENTIFRAMES, Player.Hurt).</summary>
		internal int ImmuneScaled(int ticks)
		{
			if (global::Levy.Common.Agents.Parity.PlayerRules.FullIFrames && AgentBodyOn) { if (ticks > 0) global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTIFRAMES"); return Math.Max(0, ticks); }
			return LevyConstants.ScaledImmune(ticks);
		}

		/// <summary>Harness telemetry (null = off): per levy, the game tick of the previous body hit; gaps between consecutive hits go into <see cref="HitGapDbg"/> (gap in ticks to count).</summary>
		internal static System.Collections.Generic.Dictionary<int, int> HitGapDbg;
		private uint _lastHitTick;
		private void HitGapAdd(int dmg)
		{
			if (_lastHitTick != 0 && dmg > 0) { int g = (int)Math.Min(Main.GameUpdateCount - _lastHitTick, 300u); HitGapDbg.TryGetValue(g, out int c); HitGapDbg[g] = c + 1; }
			_lastHitTick = Main.GameUpdateCount;
		}

		private void AfterHit(int damageDone, int attackerIndex, int slot = -1)
		{
			HitsTaken++;
			if (DodgeDebug) Levy.Instance?.Logger.Info($"DODGEDBG-HIT t={Main.GameUpdateCount} {SoldierName} dmg={damageDone} vy={NPC.velocity.Y:0.0} yAboveFloorPx={(int)(NPC.Bottom.Y)} pend={_dodgePend}");
			if (slot >= 0 && slot < SlotImmune.Length) SlotImmune[slot] = HitImmuneTicks(damageDone); // Player.Hurt: a slot hit starts only its own cooldown
			else ImmuneTime = HitImmuneTicks(damageDone);
			Sit_Stop(); // a hit stands a seated levy up
			Leisure_Stop(); // and ends a pastime
			if (HitGapDbg != null) HitGapAdd(damageDone);
			TicksSinceDamaged = 0;
			_regenCounter = 0;
			if (attackerIndex >= 0 && attackerIndex < Main.maxNPCs && Main.npc[attackerIndex].active) SoldierTargeting.NoteAttacker(attackerIndex);
			if (Record != null) Record.CurrentHp = Math.Max(0, NPC.life);
			SetsOnHurt(damageDone, attackerIndex); // Paladin's Shield share, Solar flare burst, Beetle orb lost (SoldierNPC.ArmorSets.cs)
			if (!IsAlive) return; // the roster and FearSystem.OnComradeDied own the death
			int hurtCalls = GearUpkeep.HurtCalls;
			GearOnHurt(damageDone, attackerIndex); // hurt-driven gear (Star Cloak, mod on-hurt hooks) via the dummy's own Player.Hurt (SoldierNPC.GearUpkeep.cs)
			BrainOnHurt(damageDone, GearUpkeep.HurtCalls != hurtCalls); // the Brain of Confusion confuses enemies near a struck wearer (Player.OnHurt_Part3); the frame's Player.Hurt already ran it when it ran (SoldierNPC.PlayerHit.cs)
			Rippers_OnHurt(damageDone); // Calamity's adrenaline loss for a levy outside the gear frame (SoldierNPC.Rippers.cs)
			Fear_OnDamaged(damageDone, attackerIndex);
			FearSystem.OnComradeHit(this, damageDone);
			DialogueSystem.Bark(this, NPC.life * 4 < NPC.lifeMax ? DialogueTrigger.LOW_HP : DialogueTrigger.HURT);
			NPC.netUpdate = true;
		}

		// ------------------------------------------------------------------------------------------------------
		// Hostile projectiles (vanilla already strikes friendly NPCs; we fix the damage number and do the bookkeeping)
		// ------------------------------------------------------------------------------------------------------
		private void AfterDodge() { NPC.netUpdate = true; }
		private bool _projDodged, _projResolved;

		public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
		{
			if (!projectile.hostile) return;
			_projDodged = false; _projResolved = false; LastProjectileResult = default;
			bool own = projectile.TryGetGlobalProjectile<SoldierProjectileTag>(out var tag0) && tag0.HostileShot;
			float paint = 1f;
			if (projectile.TryGetGlobalProjectile<SoldierProjectileTag>(out var shooter) && shooter.SourceNpcIndex >= 0 && shooter.SourceNpcIndex < Main.maxNPCs)
				paint = global::Levy.Common.Officers.PaintGlobalNPC.DamageMult(Main.npc[shooter.SourceNpcIndex]); // a paint-soaked shooter hits softer
			if (!LevyUtil.IsClient && PlayerHitOn && !own)
			{
				// the player path: Projectile.Damage hands Player.Hurt DamageVar(damage) x 2; the sequence returns the damage after the hooks, the difficulty multiplier and the defense formula
				int dir = projectile.Center.X < NPC.Center.X ? 1 : -1;
				int baseDmg = Math.Max(1, (int)(Main.DamageVar(projectile.damage, 0f) * LevyConstants.HostileProjectileDamageMult * paint));
				HitResult res = PlayerSequence(null, projectile, baseDmg, dir, ProjectileSlot(projectile));
				if (res.Ran)
				{
					LastProjectileResult = res; _projResolved = true; _projDodged = res.Dodged;
					modifiers.SourceDamage = new StatModifier(0f, 1f, res.Damage, 0f); // the damage is final: ToHitInfo(damage) returns exactly it
					modifiers.DamageVariationScale *= 0f;
					modifiers.DefenseEffectiveness *= 0f;
					modifiers.FinalDamage = new StatModifier(); // the endurance, formation and Fizz cuts ModifyIncomingHit already folded in are inside the sequence's number
					if (Common.Options.LevyOptions.SurvOn) modifiers.FinalDamage *= 1f - Common.Options.LevyOptions.FormationDr(this);
					modifiers.TargetDamageMultiplier = new MultipliableFloat();
					if (res.Dodged) modifiers.SetMaxDamage(1);
				}
			}
			if (!_projResolved)
			{
				modifiers.SourceDamage *= LevyConstants.HostileProjectileDamageMult;
				modifiers.SourceDamage *= paint;
				if (!LevyUtil.IsClient) global::Levy.Common.Util.HostileProjectile.Modify(projectile, Dummy ?? global::Levy.Common.Util.HostileContact.Stand, ref modifiers); // earlier intake (LEVY_PLAYERHIT=0): the projectile's ModifyHitPlayer hooks and the difficulty multiplier
			}
			if (LevyUtil.IsClient) return;
			modifiers.FinalDamage *= global::Levy.Common.Util.BannerBuffs.Defense(CommanderIndex, global::Levy.Common.Util.BannerBuffs.BannerOf(projectile)); // the commander's banner for the shooter (Player.ApplyBannerDefenseBuff)
			modifiers.FinalDamage *= IncomingSetScale(); // Solar shield / Beetle orbs / Paladin's Shield share (Player.ApplyVanillaHurtEffectModifiers)
			// Attribution must exist before StrikeNPC reaches checkDead; OnHitByProjectile only fires afterwards.
			RecordProjectileAttacker(projectile);
			_projectileStriking = true;
		}

		public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
		{
			_projectileStriking = false;
			if (!projectile.hostile || LevyUtil.IsClient) return;
			RecordProjectileAttacker(projectile);
			if (_projDodged)
			{
				// a dodged hit: the strike cannot be cancelled from the hit hook, so its floor of 1 is given back and the dodge's own window stands
				NPC.life = Math.Min(NPC.lifeMax, NPC.life + damageDone); NPC.netUpdate = true; if (Record != null) Record.CurrentHp = Math.Max(0, NPC.life);
				_projDodged = false; _projResolved = false; return;
			}
			if (HitDbg != null) HitDbgAdd("proj:" + projectile.Name + "<-" + LastAttackerName, damageDone);
			HurtProjectile = _projResolved ? projectile : null;
			SeqSourceDamage = _projResolved ? LastProjectileResult.Info.SourceDamage : 0;
			try { AfterHit(damageDone, LastAttackerIndex, _projResolved ? HostileContact.EffectiveSlot(ProjectileSlot(projectile)) : -1); } finally { HurtProjectile = null; SeqSourceDamage = 0; }
			if (IsAlive && ImmuneTime > 0 && SpecialImmunity.On && (!_projResolved || HostileContact.EffectiveSlot(ProjectileSlot(projectile)) < 0))
			{
				// an attack that shortens a player's window on purpose (Nameless Deity's super cosmic beam) shortens the levy's too (Common/Util/SpecialImmunity.cs)
				bool longI = Dummy != null && Dummy.longInvince;
				int ordinary = damageDone <= 1 ? (longI ? 40 : 20) : (longI ? 80 : 40);
				int w = SpecialImmunity.Window(projectile, NPC, damageDone, ordinary);
				if (w < ordinary) ImmuneTime = Math.Min(ImmuneTime, Math.Max(1, ImmuneScaled(w)));
			}
			if (IsAlive && _projResolved) { var res = LastProjectileResult; PlayerOnHit(null, projectile, in res, projectile.Center.X < NPC.Center.X ? 1 : -1); }
			else if (IsAlive) global::Levy.Common.Util.HostileProjectile.OnHit(projectile, this, damageDone); // earlier intake: the debuffs a player would have caught
			_projResolved = false;
		}

		private void RecordProjectileAttacker(Projectile projectile)
		{
			int idx = -1, type = -1;
			if (projectile.TryGetGlobalProjectile<SoldierProjectileTag>(out var tag)) { idx = tag.SourceNpcIndex; type = tag.SourceNpcType; }
			if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active && (type <= 0 || Main.npc[idx].type == type))
			{
				NPC src = Main.npc[idx];
				LastAttackerIndex = idx; LastAttackerType = src.type; LastAttackerName = src.GivenOrTypeName;
			}
			else if (type > 0)
			{
				LastAttackerIndex = -1; LastAttackerType = type; LastAttackerName = Lang.GetNPCNameValue(type);
			}
			else
			{
				LastAttackerIndex = -1; LastAttackerType = -1; LastAttackerName = projectile.Name;
				LastAttackerProjType = projectile.type; LastAttackerProjName = LastAttackerName;
			}
		}

		// ------------------------------------------------------------------------------------------------------
		// Hit effects + lava attribution (HitEffect runs inside StrikeNPC before checkDead, on every machine)
		// ------------------------------------------------------------------------------------------------------
		public override void HitEffect(NPC.HitInfo hit)
		{
			Fizz_OnHit(hit); // a Fizzy body's launch is capped and its flight starts (SoldierNPC.Fizz.cs)
			if (LevyUtil.IsServerOrSingle && !_contactStriking && !_projectileStriking && NPC.lavaWet && NPC.immune[DummySlot] == LevyConstants.LavaStrikeImmuneTicks)
			{
				// Vanilla lava strike: no attacker. Players get immune frames from it too.
				LastAttackerIndex = -1; LastAttackerType = -1; LastAttackerName = LevyUtil.T("Damage.KillerLava");
				ImmuneTime = LevyConstants.ImmuneTicksOnHit;
				TicksSinceDamaged = 0; _regenCounter = 0;
				if (Record != null) Record.CurrentHp = Math.Max(0, NPC.life);
				if (IsAlive) DialogueSystem.Bark(this, NPC.life * 4 < NPC.lifeMax ? DialogueTrigger.LOW_HP : DialogueTrigger.HURT);
			}
			if (Main.dedServ) return;
			bool dead = NPC.life <= 0;
			int count = dead ? LevyConstants.DeathDustCount : LevyConstants.HitDustCount;
			float push = hit.HitDirection * (dead ? 2.5f : 1.5f);
			for (int i = 0; i < count; i++)
			{
				int d = Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Blood, push, -1f);
				if (dead) Main.dust[d].velocity *= 1.5f;
			}
		}

		// ------------------------------------------------------------------------------------------------------
		// Natural regen
		// ------------------------------------------------------------------------------------------------------
		private int _stationLifeCount, _stationManaTick;

		/// <summary>
		/// Puts the vanilla buffs a levy's surroundings stand for on the NPC itself, as a player would have them: Happy! near a Sunflower, Honey in honey.
		/// They are markers (the fear rule and anything reading the buff list see them); their stats come from the station flag.
		/// </summary>
		private void MarkStationBuffs()
		{
			if (LevyUtil.IsClient || NPC == null || !NPC.active) return;
			if ((Stations & StationFlags.Sunflower) != 0) NPC.AddBuff(BuffID.Sunflower, LevyConstants.StationMarkerBuffTicks);
			if ((Stations & StationFlags.Honey) != 0) NPC.AddBuff(BuffID.Honey, LevyConstants.StationMarkerBuffTicks);
		}

		/// <summary>
		/// Potion buffs live on the NPC (NPC.AddBuff), but the stat pipeline reads the dummy Player, which never runs UpdateBuffs, so each active buff's
		/// stat effect is applied to the dummy by hand (like StationBuffSystem.Apply; a station's stats come from its flag; the Happy! and Honey buffs it also puts on the NPC are markers with no stat case here, so nothing is applied twice).
		/// Returns the life-regen units to feed StationRegen. Call after UpdateEquips/UpdateArmorSets, before the stats are read.
		/// </summary>
		private int ApplyPotionBuffs(Player d)
		{
			int regen = 0;
			bool par = ParityInFrame; // agent body in the gear frame: its helpful buffs already ran through the real buff update (BuffPass), so the hand-made table skips them
			for (int i = 0; i < NPC.maxBuffs; i++)
			{
				if (NPC.buffType[i] <= 0 || NPC.buffTime[i] <= 0) continue;
				if (par && global::Levy.Common.Agents.Parity.BodyBuffs.Generic(NPC.buffType[i])) continue;
				regen += ApplyBuffEffect(d, NPC.buffType[i]);
			}
			if (ParityOn) global::Levy.Common.Agents.Parity.BodyBuffs.Capture(this, d); // the flags the gear and buffs left on the dummy (lava, fire, perception)
			ApplySetStats(d); // armor set bonuses vanilla applies through buffs (SoldierNPC.ArmorSets.cs)
			if (ExtraBuffStats != null) { try { regen += ExtraBuffStats(this, d); } catch (Exception) { } } // a companion mod's own stat deltas (Thorium bard empowerments)
			return regen;
		}

		/// <summary>One potion buff's stat effect on the dummy. Returns the life-regen units it adds..</summary>
		private static int ApplyBuffEffect(Player d, int buffType)
		{
			// The mod's own buffs: their types are assigned at load, so they cannot be switch cases and are matched by type here, ahead of the vanilla switch.
			if (buffType == ModContent.BuffType<HoldingBannerBuff>()) { HoldingBannerBuff.Apply(d); return 0; }                // near a Holding Banner: defense + damage reduction + no knockback
			if (buffType == ModContent.BuffType<MoraleBuff>()) { MoraleBuff.Apply(d); return 0; }                      // Princess / Guide / Merchant: damage + defense + crit
			if (global::Levy.Content.Buffs.DrinkBuffs.Apply(d, buffType)) return 0;                                            // Tavernkeep drinks: defense / damage / crit
			if (buffType == ModContent.BuffType<DryadsBlessingBuff>()) return DryadsBlessingBuff.Apply(d);              // Dryad: defense + thorns + regeneration
			if (buffType >= BuffID.Count && Common.Team.TeamItems.ApplyStatBuff(d, buffType)) return 0;                 // a team item's mod buff (Calamity Chi / Affliction / healing auras): the mod's own Update on the dummy

			switch (buffType)
			{
				case BuffID.Ironskin: d.statDefense += LevyConstants.IronskinDefense; break;
				case BuffID.Swiftness: d.moveSpeed += LevyConstants.SwiftnessMoveSpeed; break;
				case BuffID.Wrath: d.GetDamage(DamageClass.Generic) += LevyConstants.WrathDamage; break;
				case BuffID.Rage: d.GetCritChance(DamageClass.Generic) += LevyConstants.RageCrit; break;
				case BuffID.Endurance: d.endurance += LevyConstants.EnduranceReduction; break;
				case BuffID.Regeneration: return LevyConstants.RegenerationLifeRegen;
				case BuffID.MagicPower: d.GetDamage(DamageClass.Magic) += LevyConstants.MagicPowerDamage; break;
				case BuffID.ManaRegeneration: d.manaRegenBuff = true; break;
				case BuffID.AmmoReservation: d.ammoPotion = true; break;
				case BuffID.Archery: d.archery = true; d.GetDamage(DamageClass.Ranged) += LevyConstants.Officer.ArcheryRangedDamage; break; // vanilla Archery only speeds arrows; extend it to all ranged weapons so an Archery potion lifts gun soldiers too
				case BuffID.Summoning: d.maxMinions++; break;
				case BuffID.WellFed: return ApplyWellFed(d, 1);  // Well Fed
				case BuffID.WellFed2: return ApplyWellFed(d, 2); // Plenty Satisfied
				case BuffID.WellFed3: return ApplyWellFed(d, 3); // Exquisitely Stuffed
				case BuffID.Thorns: d.thorns += LevyConstants.Officer.DryadThornsReflectFrac; break; // the Thorns potion: reflect contact damage (capped in ReflectThorns)
				case BuffID.BrainOfConfusionBuff: d.GetCritChance(DamageClass.Generic) += 10f; d.GetDamage(DamageClass.Summon) += 0.1f; break; // Cerebral Mindtrick after a Brain of Confusion dodge (Player.UpdateBuffs: allCrit += 10, minionDamage += 0.1); a debuff by Main.debuff, so an agent body's real buff pass skips it too
			}
			return 0;
		}

		/// <summary>
		/// Vanilla Well Fed and its stronger tiers (Plenty Satisfied, Exquisitely Stuffed): a minor all-stat lift plus a gentle regen. The dummy never
		/// runs Player.UpdateBuffs, so the deltas are applied by hand. Vanilla values (Player.UpdateBuffs, buffs 26/206/207): defense and crit add
		/// (tier+1); damage and move speed add their per-step amount x (tier+1). Returns the life-regen units it adds.
		/// </summary>
		private static int ApplyWellFed(Player d, int tier)
		{
			d.wellFed = true; // the flag the player's life regeneration reads (Expert and Master halve an unfed player's regeneration)
			int step = tier + 1;                                                  // +2 / +3 / +4
			d.statDefense += step;
			d.GetCritChance(DamageClass.Generic) += step;
			d.GetDamage(DamageClass.Generic) += LevyConstants.WellFedDamageStep * step;   // +0.05 / +0.075 / +0.1
			d.moveSpeed += LevyConstants.WellFedMoveStep * step;                           // +0.2  / +0.3   / +0.4
			d.GetKnockback(DamageClass.Summon).Base += 0.25f * step;                            // minionKB +0.5 / +0.75 / +1
			d.pickSpeed -= 0.05f * tier;                                                   // mining speed, as the buff has it
			return 0;                                                                      // the food buffs give no regeneration of their own: Player.wellFed lifts the Expert and Master halving (set above)
		}

		// ------------------------------------------------------------------------------------------------------
		// Potions from the nearest armory. Heal/mana: issue slot 0 first, then bulk storage. Buffs: the buff slots (1..n) ONLY
		// (intentionally never bulk storage - the buff slots are the limited buff economy, so choosing the army's buffs stays a real decision).
		// ------------------------------------------------------------------------------------------------------
		/// <summary>Buff types drunk so far in the current Potions pass (empty between passes).</summary>
		private int[] _drunkBuffs = Array.Empty<int>();

		/// <summary>Healing potions drunk by soldier bodies that showed their heal number (self-checks), and the amount of the last one.</summary>
		internal static int PotionHealShown, PotionHealLast;

		/// <summary>
		/// A healing potion's life, as a player gets it: the amount the potion gives after every mod's heal hooks (<c>Player.GetHealLife</c> on the dummy, as a quick-heal), added to the body, and the same green number over it
		/// (<c>HealEffect</c>, which a server also sends to the clients). A hook that throws leaves the potion's own amount.
		/// </summary>
		private void DrinkHeal(Item potion)
		{
			int heal = potion.healLife;
			Player d = Dummy;
			if (d != null)
			{
				int hooked = heal;
				InFrame(() => hooked = d.GetHealLife(potion, true));
				if (hooked > 0) heal = hooked;
			}
			NPC.life = Math.Min(NPC.lifeMax, NPC.life + heal);
			NPC.HealEffect(heal, true);
			PotionHealShown++; PotionHealLast = heal;
		}

		private void Potions()
		{
			if (Record == null || _armoryRetry > 0 || Hostile) return; // a hostile body has no armory
			bool wantHeal = PotionSickness == 0 && NPC.life * 100 < NPC.lifeMax * LevyConstants.PotionDrinkBelowPercent;
			// Magic/summon soldiers top up an empty mana pool from Mana / Restoration / Super Mana potions.
			bool wantMana = _manaPotionGap == 0 && Record.MaxMana > 0 && Record.Mana * 100 < Record.MaxMana * LevyConstants.ManaPotionDrinkBelowPercent;
			bool wantBuff = _buffPotionCooldown == 0 && (State == SoldierState.Engage || TargetIndex >= 0);
			if (!wantHeal && !wantMana && !wantBuff) return;
			var armory = SettlementSystem.Instance.NearestArmory(NPC.Center, LevyConstants.ResupplyArmoryRadius);
			if (armory != null && global::Levy.Common.Agents.Parity.PlayerRules.NoArmoryPotions && AgentBodyOn) { global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTARMORY"); _armoryRetry = LevyConstants.PotionRetryTicks; return; } // (agent) a player drinks only what it carries (AGENTARMORY); the agent's own potion rules use its bag
			if (armory == null) { _armoryRetry = LevyConstants.PotionRetryTicks; return; }
			bool drank = false;
			if (wantHeal || wantMana)
			{
				// At most one restorative per check (PotionSickness then gates the next); heal is tried before mana. Only a potion that serves the need is removed.
				Item potion = null;
				if (wantHeal) potion = armory.TakeServingPotion(0, it => it.healLife > 0);
				if (potion == null && wantMana) potion = armory.TakeServingPotion(0, it => it.healMana > 0 && (PotionSickness == 0 || !it.potion)); // a potion that gives sickness waits for it; a mana potion does not
				if (potion != null && !potion.IsAir)
				{
					if (potion.healLife > 0) DrinkHeal(potion);
					if (potion.healMana > 0) Record.Mana = Math.Min(Record.MaxMana, Record.Mana + potion.healMana);
					if (potion.buffType > 0) { NPC.AddBuff(potion.buffType, Math.Max(1, potion.buffTime)); StatsDirty = true; }
					if (potion.potion || potion.healLife > 0) PotionSickness = PotionDelayFor(potion); else _manaPotionGap = Math.Max(1, potion.useTime); // the player's rule: only a healing potion brings potion sickness
					drank = true;
				}
				else _armoryRetry = LevyConstants.PotionRetryTicks;
			}
			if (wantBuff)
			{
				// Every buff slot (1..n; slot 0 is the restorative) gives one pure buff potion, issue-slot-only. A type already drunk this pass is skipped so two slots stocked alike do not double up.
				bool drankBuff = false;
				for (int slot = 1; slot < armory.IssuePotions.Length; slot++)
				{
					var potion = armory.TakeServingPotion(slot, it => it.buffType > 0 && it.healLife <= 0 && it.healMana <= 0 && Array.IndexOf(_drunkBuffs, it.buffType) < 0, allowStorage: false);
					if (potion == null || potion.IsAir) continue;
					NPC.AddBuff(potion.buffType, Math.Max(1, potion.buffTime));
					if (drankBuff) Array.Resize(ref _drunkBuffs, _drunkBuffs.Length + 1); else _drunkBuffs = new int[1];
					_drunkBuffs[_drunkBuffs.Length - 1] = potion.buffType;
					drankBuff = true;
				}
				_drunkBuffs = Array.Empty<int>();
				if (drankBuff)
				{
					StatsDirty = true;
					_buffPotionCooldown = LevyConstants.BuffPotionIntervalTicks;
					drank = true;
				}
				else _buffPotionCooldown = LevyConstants.PotionRetryTicks;
			}
			if (drank)
			{
				Record.CurrentHp = NPC.life;
				// CONTRACT-REQUEST: LevyPackets has no world-effect packet, so the drink sound is heard in single player only;
				// multiplayer clients see the HP jump through the SyncNPC that netUpdate triggers.
				SoundEngine.PlaySound(SoundID.Item3, NPC.Center);
				NPC.netUpdate = true;
			}
		}
	}

	/// <summary>
	/// Player-style projectile immunity for soldier bodies. Vanilla only tracks per-owner npc.immune[] for NPCs, which hostile
	/// projectiles write AFTER the hit (5-10 ticks) and which lava also uses (slot 255); this gate gives the body one immune window
	/// for every hostile projectile while <see cref="SoldierNPC.ImmuneTime"/> runs, like Player.immune does for a player.
	/// Cooldown slots (Moon Lord / Empress projectiles bypass a player's immunity) are folded into the single window.
	/// </summary>
	public sealed class SoldierProjectileImmunity : GlobalNPC
	{
		public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.type == ModContent.NPCType<SoldierNPC>();

		/// <summary>Lab A/B: LEVY_PROJSLOTS=0 folds the immunity slots into the one window. Read once: this hook runs for every (hostile shot, levy) pair the game tests, and the environment read was about 1% of a busy tick (perf pass).</summary>
		private static readonly bool ProjSlotsOn = Environment.GetEnvironmentVariable("LEVY_PROJSLOTS") != "0";

		public override bool? CanBeHitByProjectile(NPC npc, Projectile projectile)
		{
			if (projectile.hostile && npc.ModNPC is SoldierNPC s)
			{
				if (SoldierNPC.PlayerHitOn && HostileContact.Slots && HostileContact.Parity && ProjSlotsOn)
				{
					// Player.Hurt: a hit with its own immunity slot (Moon Lord, the Empress) waits on that slot, not on the general window; an all-types window closes every slot
					if (s.AllImmune > 0) return false;
					int slot = HostileContact.EffectiveSlot(SoldierNPC.ProjectileSlot(projectile));
					if (slot < 0 ? s.ImmuneTime > 0 : s.SlotImmune[slot] > 0) return false;
				}
				else if (s.ImmuneTime > 0) return false;
				if (!HostileContact.ProjectileAllows(projectile, npc, s.Dummy ?? HostileContact.Stand)) return false; // the projectile's own player rule: where a player standing here would not be hit, neither is the body
				if (!LevyUtil.IsClient && s.TryShadowDodge()) return false; // Hallowed armor's dodge turns the shot aside; its 80 immune ticks cover the rest
			}
			return null;
		}
	}
}
