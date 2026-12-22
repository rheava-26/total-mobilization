using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common;
using Levy.Common.Boss;
using Levy.Common.Dialogue;
using Levy.Common.Movement;
using Levy.Common.Targeting;
using Levy.Common.Util;
using Levy.Common.Weapons;
using Levy.Content.Projectiles;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// Combat layer: weapon profile in hand, sidearm switching, cooldowns and held-item animation, mana, ranged/magic firing through
	/// WeaponUse, broadsword swing hitboxes and thrust bookkeeping. Runs on the server/single player every tick. OWNED BY THE WEAPONS AGENT.
	/// </summary>
	public partial class SoldierNPC
	{
		private WeaponProfile _mainProfile, _sideProfile;
		private readonly HashSet<int> _swingHits = new();
		private float _manaFrac;
		private int _sidearmTick, _lastEngageTick = -100000, _thrustIndex = -1;

		// ------------------------------------------------------------------------------------------------------------
		// Gear
		// ------------------------------------------------------------------------------------------------------------
		partial void Combat_OnGearChanged()
		{
			if (Record == null) { Weapon = null; UsingSidearm = false; return; }
			var g = Record.Gear;
			// unsupported items keep a profile (Supported == false) so the stale check below stays quiet; they are never usable
			_mainProfile = g.HasWeapon ? WeaponClassifier.GetProfile(g.Weapon) : null;
			_sideProfile = g.HasSidearm ? WeaponClassifier.GetProfile(g.Sidearm) : null;
			UsingSidearm = WantSidearm(g);
			Weapon = SupportedOrNull(UsingSidearm ? _sideProfile : _mainProfile);
			ClearSwingHits();
			_sidearmTick = 0;
			StatsDirty = true;
			NPC.netUpdate = true;
		}

		/// <summary>Re-evaluates main weapon vs sidearm from ammo and mana; switches the profile in hand when needed.</summary>
		private void UpdateSidearm()
		{
			var g = Record.Gear;
			// gear swapped without a Combat_OnGearChanged call: rebuild the profiles
			if ((g.HasWeapon ? g.Weapon.type : 0) != (_mainProfile?.ItemType ?? 0) || (g.HasSidearm ? g.Sidearm.type : 0) != (_sideProfile?.ItemType ?? 0)) { Combat_OnGearChanged(); return; }
			bool wantSidearm = WantSidearm(g);
			WeaponProfile want = SupportedOrNull(wantSidearm ? _sideProfile : _mainProfile);
			if (wantSidearm != UsingSidearm || !ReferenceEquals(want, Weapon))
			{
				UsingSidearm = wantSidearm;
				Weapon = want;
				ClearSwingHits();
				if (ItemAnimation > 0) ItemAnimation = 0;
				UsesThisAnimation = 0; ReuseDelayPending = -1;
				StatsDirty = true;
				NPC.netUpdate = true;
			}
		}

		/// <summary>
		/// Main weapon or sidearm in hand. The primary is the hand weapon whenever it can be used; the sidearm is a fallback only (primary out of ammo,
		/// unsupported, or a mana-fed primary that cannot be cast again soon). A mana-fed primary (staff, mana held weapon) that is a cast short stays in
		/// hand, holding fire, while the pool will cover it within ManaWaitForPrimaryTicks; once the sidearm is out it stays out until a full cast is
		/// available again, so the hand does not flicker. A summon / sentry sidearm is never the hand weapon.
		/// </summary>
		private bool WantSidearm(Common.Soldiers.SoldierGear g)
		{
			bool sideUsable = _sideProfile != null && g.HasSidearm && !(_sideProfile.IsDeployer && !(_mainProfile?.IsDeployer ?? false)) && WeaponUse.HasResources(this, g.Sidearm, _sideProfile);
			if (MindDirect && MindSide >= 0) return MindSide == 1 && _sideProfile != null && g.HasSidearm; // the hotbar key she pressed decides the hand while she drives
			if (!sideUsable) return false;
			if (_mainProfile == null || !g.HasWeapon) return true;
			if (_mainProfile.IsDeployer) return true; // a summon weapon or sentry is not swung: the sidearm is the hand weapon
			if (SidearmHitsAtRange(_sideProfile) && ContactMeleeCannotEngage()) return true; // a contact blade facing a boss (never charged) or a flier out of reach: the sidearm that can actually hit takes the hand
			if (WeaponUse.HasResources(this, g.Weapon, _mainProfile)) return false;
			if (!UsingSidearm && ManaFed(_mainProfile))
			{
				int missing = WeaponUse.ManaCostOf(this, g.Weapon) - Record.Mana;
				if (missing > 0 && missing * ManaTicksPerPoint() <= LevyConstants.ManaWaitForPrimaryTicks) return false; // a moment from the next cast: keep the primary up
			}
			return true;
		}

		/// <summary>A sidearm that hurts from a distance: not a summon / sentry (those never take the hand) and not another contact weapon (a projectile blade, a boomerang, a thrown or ranged piece all qualify).</summary>
		private static bool SidearmHitsAtRange(WeaponProfile p) => p != null && p.Supported && !p.IsDeployer && !(p.IsMelee && (!p.FiresProjectileMelee || p.ShortShot));

		/// <summary>Harness A/B switch: LEVY_BLOCKED_SIDEARM=0 turns the blocked-blade sidearm swap off.</summary>
		internal static bool BlockedSidearmOff = Environment.GetEnvironmentVariable("LEVY_BLOCKED_SIDEARM") == "0";
		private int _meleeBlockedUntil; // tick until which a blocked contact blade keeps its ranged sidearm in hand (no flicker as the boss swoops in and out of reach)
		private int _meleeBlockedScan = -1000; private bool _meleeBlockedCached;

		/// <summary>
		/// The main weapon is a contact blade (positions as melee: plain broadsword / shortsword / spear / whip / yoyo / flail / short-shot blade) and it will not or cannot hit what the fight is about:
		/// a boss is alive and in the sidearm's boss reach (the brain never closes on a boss, so a blade deals nothing to one), the target it holds is one it avoids on contact, or the target is an airborne
		/// flier hanging out of blade reach with no flight kit to climb to it. Held for <see cref="LevyConstants.BlockedSidearmHoldTicks"/> after the last time it was true.
		/// </summary>
		private bool ContactMeleeCannotEngage()
		{
			var m = _mainProfile;
			if (BlockedSidearmOff || m == null || !m.IsMelee || (m.FiresProjectileMelee && !m.ShortShot)) return false; // a projectile blade fights at range anyway
			int now = (int)Main.GameUpdateCount;
			if (now < _meleeBlockedUntil) return true;
			if (now - _meleeBlockedScan < LevyConstants.SidearmCheckIntervalTicks) return _meleeBlockedCached;
			_meleeBlockedScan = now;
			bool blocked = false;
			if (TargetIndex >= 0 && TargetIndex < Main.maxNPCs && Main.npc[TargetIndex].active)
			{
				NPC t = Main.npc[TargetIndex];
				if (MeleeAvoids(t)) blocked = true;
				else if (FlierOutOfBladeReach(t, m)) blocked = true;
			}
			if (!blocked && _sideProfile != null && SoldierTargeting.AnyBossNpcActive())
			{
				float reachPx = _sideProfile.RangeTiles * Math.Max(1f, _sideProfile.BossReachMult) * LevyConstants.TilePx;
				float reachSq = reachPx * reachPx;
				for (int i = 0; i < Main.maxNPCs && !blocked; i++)
				{
					NPC n = Main.npc[i];
					if (n.active && !n.dontTakeDamage && LevyUtil.IsBossNpc(n) && Vector2.DistanceSquared(NPC.Center, n.Center) <= reachSq) blocked = true;
				}
			}
			_meleeBlockedCached = blocked;
			if (blocked) _meleeBlockedUntil = now + LevyConstants.BlockedSidearmHoldTicks;
			return blocked;
		}

		/// <summary>An airborne target (no floor within FlyPursuitMinAirTiles under it) hanging higher than the blade's reach plus a jump above the body's top, and this body cannot sustain flight to meet it.</summary>
		private bool FlierOutOfBladeReach(NPC t, WeaponProfile m)
		{
			if (!t.noGravity && t.velocity.Y == 0f) return false;
			if (HasFlightKit && AerialSustained) return false;
			float aboveTiles = (NPC.Top.Y - t.Center.Y) / LevyConstants.TilePx;
			if (aboveTiles <= m.MeleeReachTiles + LevyConstants.BladeJumpAllowanceTiles) return false;
			int x = (int)(t.Center.X / 16f), y = (int)(t.Bottom.Y / 16f);
			for (int i = 0; i <= LevyConstants.FlyPursuitMinAirTiles; i++) if (TileNav.IsFloor(x, y + i)) return false;
			return true;
		}

		private static bool ManaFed(WeaponProfile p) => p != null && p.Supported && (p.Family == WeaponFamily.Magic || (p.Family == WeaponFamily.HeldWeapon && p.UseAmmo <= 0));

		/// <summary>Mana per second this body regenerates right now (faster out of combat, scaling with the pool).</summary>
		private float ManaPerSecond()
		{
			bool recentCombat = (int)Main.GameUpdateCount - _lastEngageTick < LevyConstants.ManaCombatGraceTicks;
			return recentCombat
				? Math.Max(LevyConstants.ManaRegenCombatMinPerSec, Record.MaxMana * LevyConstants.ManaRegenCombatPoolFrac)
				: Math.Max(LevyConstants.ManaRegenIdleMinPerSec, Record.MaxMana * LevyConstants.ManaRegenIdlePoolFrac);
		}

		private float ManaTicksPerPoint() => 60f / Math.Max(0.01f, ManaPerSecond());

		/// <summary>Ticks this body needs to regenerate <paramref name="missing"/> mana right now (used to decide whether to save mana for an alt-fire).</summary>
		public float ManaWaitTicks(int missing) => missing * ManaTicksPerPoint();

		// Alt-fire (right-click) cadence state, used by WeaponUse.TryAltAttack. Not saved: it rebuilds from zero on load.
		/// <summary>GameUpdateCount before which no alt is attempted.</summary>
		public uint AltReadyTick;
		/// <summary>Tick the soldier began holding fire to save mana for an alt (0 = not holding).</summary>
		public uint AltHoldSince;
		/// <summary>Consecutive alt attempts that ran but produced nothing.</summary>
		public int AltFailStreak;

		private static WeaponProfile SupportedOrNull(WeaponProfile p) => p != null && p.Supported ? p : null;

		/// <summary>True while the weapon in hand can be used (ammo in the pouch, mana for magic).</summary>
		public bool CanUseHeldWeapon()
		{
			if (Record == null || Weapon == null) return false;
			return WeaponUse.HasResources(this, WeaponUse.HeldItem(this), Weapon);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Per tick
		// ------------------------------------------------------------------------------------------------------------
		partial void Combat_Update()
		{
			if (Record == null) return;
			if (AttackCooldown > 0) AttackCooldown--;
			if (ItemAnimation > 0)
			{
				ItemAnimation--;
				if (ItemAnimation <= 0)
				{
					ItemAnimation = 0;
					UsesThisAnimation = 0;
					ClearSwingHits();
					// the reuse delay is the pause after the whole animation (Player.ApplyReuseDelay); the item that was just used supplies it
					int reuse = ReuseDelayPending >= 0 ? ReuseDelayPending : Weapon?.ReuseDelay ?? 0;
					ReuseDelayPending = -1;
					if (reuse > 0) AttackCooldown = Math.Max(AttackCooldown, reuse);
				}
			}
			if (State == SoldierState.Engage || State == SoldierState.Shaken || State == SoldierState.Routed) _lastEngageTick = (int)Main.GameUpdateCount; // still fighting while shaken / routed
			RegenMana();
			MaintainMinions();
			MaintainSentries();
			MaintainAccessoryProjectiles();
			if (++_sidearmTick >= LevyConstants.SidearmCheckIntervalTicks) { _sidearmTick = 0; UpdateSidearm(); WeaponUse.ThrownRestockTick(this); WeaponUse.WeaponUpgradeTick(this); }

			bool fighting = State == SoldierState.Engage || State == SoldierState.Shaken || State == SoldierState.Routed; // a routed body backpedals and keeps shooting
			Common.Weapons.UseFrameShots.Tick(this, (fighting && !Record.HoldFire) || MindDirect); // a use that fires from its animation runs on every tick of it (UseFrameShots)
			if (MindDirect) { MindFire(); return; } // a player's buttons fire the weapon at the cursor (SoldierNPC.MindDrive.cs)
			if (!fighting && Weapon != null && Weapon.Supported && Weapon.IsWhip && !Record.HoldFire && !Hostile) { WhipOpportunity(); return; } // a whip lashes whatever is in its reach, whatever the body is doing
			if (!fighting || Record.HoldFire) return;
			NPC target;
			if (_focusBare && State != SoldierState.Routed && SoldierTargeting.FocusPositionFor(this, out Vector2 focusPos))
			{
				// Focus Attack on a bare spot: the brain engaged the position itself. Fire at it through a stand-in target (ranged weapons only).
				if (Weapon == null || !Weapon.Supported || !Weapon.IsRanged) return;
				target = SoldierTargeting.FocusPhantom(focusPos, NPC.Center);
			}
			else
			{
				if (TargetIndex < 0 || TargetIndex >= Main.maxNPCs) return;
				target = Main.npc[TargetIndex];
				// (a critter inside the commander's Focus Attack radius is the only non-hostile a soldier will shoot)
				if (!target.active || (!LevyUtil.IsHostileTarget(target) && !SoldierTargeting.FocusAllowsCritter(this, target))) return;
			}
			if (Weapon == null || !Weapon.Supported) return;
			if (Weapon.IsDeployer) return; // a summoner / sentry keeper with no hand weapon stands off while the flock or tower fights

			NPC seg = Aiming.NearestSegment(target, NPC.Center, preferOpen: true) ?? target; // the same segment the weapon will aim at (WeaponUse.TryAttack): an open vent before a shut plate
			if (!SwingFacingLocked && Math.Abs(seg.Center.X - NPC.Center.X) > 2f) NPC.direction = seg.Center.X < NPC.Center.X ? -1 : 1;

			if (Weapon.IsRanged)
			{
				float tiles = Aiming.TilesToHitbox(NPC.Center, seg);
				if (tiles > FireRangeTiles(target)) return; // a touch past the listed range, and much further against a boss
				Vector2 muzzle = WeaponUse.Muzzle(this);
				if (!ShotIgnoresTiles() && !LineClear(muzzle, seg.Center)) return;
				// Deploy-and-persist weapons (Rainbow Gun, Magnet Sphere, rain-cloud rods) fire once and hold while their own field still reaches the target.
				if (AttackCooldown <= 0 && ItemShots.HoldsFire(this, Weapon.ItemType, target)) return;
				// Routed shots are wilder: the shaken multiplier (already in the weapon layer while the meter is up) is topped up to RoutedAimMult.
				float extra = 1f;
				if (State == SoldierState.Routed) extra = Shaken ? LevyConstants.RoutedAimMult / LevyConstants.ShakenAimMult : LevyConstants.RoutedAimMult;
				Aiming.ExtraErrorScale = extra;
				bool fired;
				try { fired = WeaponUse.TryAttack(this, target); }
				finally { Aiming.ExtraErrorScale = 1f; }
				if (!fired && AttackCooldown <= 0) UpdateSidearm();
				return;
			}

			// melee
			if (Weapon.Family == WeaponFamily.Broadsword && ItemAnimation > 0) ProcessSwing(target);
			float meleeTiles = Aiming.TilesToHitbox(NPC.Center, seg);
			float blowReach = Weapon.MeleeReachTiles;
			float closeTrigger = blowReach + LevyConstants.MeleeEngageExtraTiles;
			if (Weapon.FiresProjectileMelee)
			{
				// Swing from out to the beam's reach so the projectile flies; up close the swing hitbox lands as always (no line of sight needed there).
				if (meleeTiles <= closeTrigger) { WeaponUse.TryAttack(this, target); return; }
				if (meleeTiles > Weapon.RangeTiles) return;
				if (!ShotIgnoresTiles() && !LineClear(WeaponUse.Muzzle(this), seg.Center)) return;
				WeaponUse.TryAttack(this, target);
				return;
			}
			// Pure melee: begin the swing/thrust as the enemy closes in, a little before it is strictly in reach (whips keep their lash for real targets).
			// Relentless: a blade / spear / shortsword starts every swing the moment the weapon is ready and a hostile is anywhere near its reach.
			float trigger = Weapon.IsTethered ? closeTrigger : Math.Max(blowReach + LevyConstants.MeleeRelentlessExtraTiles, blowReach * LevyConstants.MeleeRelentlessReachMult);
			// A whip lashes the instant a target is inside the lash's real reach (including the dummy's whip range bonus) and keeps lashing every period.
			if (Weapon.IsWhip)
			{
				float whipMult = Dummy != null && Dummy.whipRangeMultiplier > 0.5f ? Dummy.whipRangeMultiplier : 1f;
				trigger = Math.Max(LevyConstants.RangeMelee, Weapon.ThrustReachPx * whipMult / LevyConstants.TilePx);
			}
			if (meleeTiles <= trigger) { WeaponUse.TryAttack(this, target); return; }
			// The chosen target is still out of reach but another hostile is in it (a mob scrum, a target that just died or slipped away): keep swinging at that one.
			// A whip does the same at the length of its lash: whatever stands in its reach is lashed, as a player lashes it.
			if ((!Weapon.IsTethered || Weapon.IsWhip) && AttackCooldown <= 0 && ((int)Main.GameUpdateCount + NPC.whoAmI) % 3 == 0)
			{
				NPC near = NearestHostileWithin(Weapon.IsWhip ? trigger : blowReach + LevyConstants.MeleeEngageExtraTiles);
				if (near != null)
				{
					// face the enemy being swung at (the swing box is built from NPC.direction); the facing then holds for the swing
					if (Weapon.Family == WeaponFamily.Broadsword && ItemAnimation <= 0 && Math.Abs(near.Center.X - NPC.Center.X) > 2f) NPC.direction = near.Center.X < NPC.Center.X ? -1 : 1;
					WeaponUse.TryAttack(this, near);
				}
			}
		}

		/// <summary>
		/// A whip in hand and no fight on (the body follows, patrols, walks home, or a boss it will not charge stands in its reach with no target chosen): any hostile inside the lash's reach is lashed, the way a player
		/// lashes whatever the whip can touch. Every third tick while the lash is ready; the lash itself runs at the whip's own use rate (RealWhips).
		/// </summary>
		private void WhipOpportunity()
		{
			if (AttackCooldown > 0 || ((int)Main.GameUpdateCount + NPC.whoAmI) % 3 != 0) return;
			if (State == SoldierState.Dead || State == SoldierState.Desert || State == SoldierState.Mutiny || State == SoldierState.Resupply || OfficerMode) return;
			float whipMult = Dummy != null && Dummy.whipRangeMultiplier > 0.5f ? Dummy.whipRangeMultiplier : 1f;
			NPC near = NearestHostileWithin(Math.Max(LevyConstants.RangeMelee, Weapon.ThrustReachPx * whipMult / LevyConstants.TilePx));
			if (near == null) return;
			if (Math.Abs(near.Center.X - NPC.Center.X) > 2f) NPC.direction = near.Center.X < NPC.Center.X ? -1 : 1;
			WeaponUse.TryAttack(this, near);
		}

		/// <summary>A broadsword mid-swing keeps its facing, so the swing box stays on the side the blow was thrown.</summary>
		private bool SwingFacingLocked => Weapon != null && Weapon.Family == WeaponFamily.Broadsword && ItemAnimation > 0;

		/// <summary>The nearest legal hostile whose hitbox is within <paramref name="tiles"/> of the body, or null.</summary>
		private NPC NearestHostileWithin(float tiles)
		{
			NPC best = null; float bestD = tiles;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.life <= 0 || !LevyUtil.IsHostileTarget(n) || SoldierTargeting.IsNeverTarget(n)) continue;
				float d = Aiming.TilesToHitbox(NPC.Center, n);
				if (d <= bestD) { bestD = d; best = n; }
			}
			return best;
		}

		/// <summary>The projectile the weapon in hand would fire passes through tiles (no line-of-sight check needed).</summary>
		private bool ShotIgnoresTiles()
		{
			int projType = 0;
			if (Weapon.UsesAmmo)
			{
				var pouch = Record.Gear.Ammo; Item held = WeaponUse.HeldItem(this);
				if (pouch != null && !pouch.IsAir && held != null && !held.IsAir) projType = WeaponUse.ResolveProjectile(this, held, pouch);
				else if (pouch != null && !pouch.IsAir) projType = pouch.shoot;
			}
			if (projType <= 0) projType = Weapon.BeamProjType > 0 ? Weapon.BeamProjType : Weapon.Shoot;
			Item shotItem = WeaponUse.HeldItem(this);
			if (CombatFix.On(CombatFix.Through))
			{
				var heldPouch = Record.Gear.Ammo;
				int ammoShot = Weapon.IsHeld && shotItem != null && !shotItem.IsAir && shotItem.useAmmo > 0 && heldPouch != null && !heldPouch.IsAir ? heldPouch.shoot : 0;
				return ShotTiles.Passes(shotItem, projType, Weapon.IsHeld, ammoShot);
			}
			if (Weapon.IsHeld) return false; // the holder itself ignores tiles, but the arrows / beam it fires do not
			var sample = WeaponClassifier.ProjectileSample(projType);
			return sample != null && !sample.tileCollide;
		}

		/// <summary>The weapon in hand fires something that passes through tiles (so it needs no line of sight to fire and the soldier may pick a target behind a wall). Targeting reads it through here.</summary>
		internal bool ShotsPassTiles => Weapon != null && Weapon.Supported && ShotIgnoresTiles();

		private void RegenMana()
		{
			if (AgentBodyOn && global::Levy.Common.Agents.Parity.PlayerRules.PlayerMana && Dummy != null && PipelineOk) { AgentManaRegen(); return; } // (agent) Player.UpdateManaRegen (AGENTMANA)
			if (Record.Mana >= Record.MaxMana) { _manaFrac = 0f; if (Record.Mana > Record.MaxMana) Record.Mana = Record.MaxMana; return; }
			_manaFrac += ManaPerSecond() / 60f;
			int whole = (int)_manaFrac;
			if (whole > 0) { _manaFrac -= whole; Record.Mana = Math.Min(Record.MaxMana, Record.Mana + whole); }
		}

		/// <summary>The mana the agent body's pool held after the last regeneration pass (-1: none yet): a lower value now means mana was spent since.</summary>
		private int _agentManaSeen = -1;
		/// <summary>Harness telemetry: mana the player-rule regeneration gave an agent body.</summary>
		internal int AgentManaRegenTotal;

		/// <summary>
		/// (agent, AGENTMANA) An agent body's mana comes back by the player's rule: Player.UpdateManaRegen on its dummy, once a tick. A spend since the last pass restarts the delay as Player.CheckMana does
		/// (manaRegenDelay = maxRegenDelay, Player.Update: ((1 - mana / max) x 240 + 45) x 0.7); the delay runs out faster standing still and with a Mana Regeneration potion; then mana returns by max / 3 + 1 + the gear's bonus,
		/// doubled-ish standing still, scaled by the pool's fill, in units of 120 per point. The dummy's gear and buffs (Mana Regeneration Band, Celestial Cuffs, Star in a Bottle, Arcane Crystal) are already on it from the stat pass.
		/// </summary>
		private void AgentManaRegen()
		{
			Player d = Dummy; int max = Record.MaxMana, mana = Math.Clamp(Record.Mana, 0, Math.Max(0, max));
			if (max <= 0) { _agentManaSeen = -1; return; }
			if (_agentManaSeen >= 0 && mana < _agentManaSeen) d.manaRegenDelay = (int)(((1f - (float)_agentManaSeen / max) * 60f * 4f + 45f) * 0.7f);
			if (mana >= max) { Record.Mana = max; _agentManaSeen = max; return; } // full: nothing to regenerate (a spend from here restarts the delay above)
			d.statManaMax2 = max; d.statMana = mana; d.velocity = NPC.velocity;
			int mana0 = mana;
			try { InFrame(() => d.UpdateManaRegen()); }
			catch (Exception) { }
			mana = Math.Clamp(d.statMana, 0, max);
			if (mana > mana0) { AgentManaRegenTotal += mana - mana0; global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTMANA"); }
			Record.Mana = mana; _agentManaSeen = mana;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Broadsword swing
		// ------------------------------------------------------------------------------------------------------------
		/// <summary>Called by WeaponUse when a swing starts: resets the per-swing hit list.</summary>
		public void BeginSwing() => ClearSwingHits();

		/// <summary>True once this swing's one-per-swing weapon special (Volcano blast, Muramasa cut, Blood Butcherer / Tentacle Spike barb, Bat Bat leech) has fired.</summary>
		public bool SwingSpecialSpent;

		private void ClearSwingHits()
		{
			_swingHits.Clear();
			SwingSpecialSpent = false;
		}

		/// <summary>The weapon's own swing hooks for the first tick of a swing (the tick it starts on, at the full animation), which <see cref="ProcessSwing"/> runs for every later tick.</summary>
		internal void SwingStartTick(NPC target)
		{
			Item item = WeaponUse.HeldItem(this);
			if (item == null || item.IsAir || ItemAnimation <= 0) return;
			Rectangle box = SwingHitbox(item);
			using (global::Levy.Common.Weapons.OwnerPuppet.LendTransform(this)) // the weapon's swing hooks read the owner: the levy's facing and place, not the commander's
			{
				if (box.Width > 0 && box.Height > 0) MeleeEffects.SwingTick(this, item, box, target);
			}
		}

		/// <summary>Hits every hostile NPC whose hitbox meets the swing rectangle, once per swing.</summary>
		private void ProcessSwing(NPC primary)
		{
			Item item = WeaponUse.HeldItem(this);
			if (item == null || item.IsAir) return;
			if (item.noMelee && WeaponClassifier.IsAnchoredSwing(item)) return; // its blow is the slash its Shoot hook spawned; the item itself has no melee hitbox for a player either
			Rectangle box = SwingHitbox(item);
			if (box.Width <= 0 || box.Height <= 0) return;
			using (global::Levy.Common.Weapons.OwnerPuppet.LendTransform(this)) MeleeEffects.SwingTick(this, item, box, primary); // the weapon's own per-tick swing hooks, as Player.ItemCheck runs them every tick of the animation (the owner they read is the levy)
			if (Hostile) { HostileSwing(item, box); return; } // HOSTILE SEAM: the swing hurts the player's side
			int dmg = Math.Max(1, (int)(WeaponDamage(item) * DamageMultiplier));
			int critChance = -1;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || _swingHits.Contains(i)) continue;
				if ((!LevyUtil.IsHostileTarget(n) || SoldierTargeting.IsNeverTarget(n)) && !(SoldierTargeting.IsFocusCritter(n) && box.Intersects(n.Hitbox) && SoldierTargeting.FocusAllowsCritter(this, n))) continue;
				if (!box.Intersects(n.Hitbox)) continue;
				if (!n.noTileCollide && !Collision.CanHit(NPC.position, NPC.width, NPC.height, n.position, n.width, n.height)) continue;
				if (critChance < 0) critChance = CritChance(item);
				bool crit = Main.rand.Next(1, 101) <= critChance;
				int dir = n.Center.X < NPC.Center.X ? -1 : 1;
				LootCredit.Credit(n, this); // before the strike: StrikeNPC runs checkDead → NPCLoot synchronously on a killing blow
				// The strike runs the item's own hit hooks (ModItem / GlobalItem / ModPlayer) and item statuses; the vanilla hard-coded melee specials follow it.
				int done, sourceDamage;
				using (global::Levy.Common.Weapons.OwnerPuppet.LendTransform(this)) // the strike, the item's hit hooks and every global that looks at the owner read the levy's facing and place
				{
					done = MeleeEffects.StrikeNpc(this, item, n, dmg, dir, crit, item.knockBack, out sourceDamage);
					_swingHits.Add(i);
					MeleeEffects.ApplyVanillaMeleeHit(this, item, n, sourceDamage, box);
				}
				LastMeleeHitTick = (int)Main.GameUpdateCount;
				LootCredit.OnSoldierHit(n, this, done); // boss rule accounting, kill count, KILL bark
				OnMeleeHit(n, done); // armor set on-hit bonuses (SoldierNPC.ArmorSets.cs)
			}
		}

		/// <summary>Weapon crit chance through the dummy's stat pipeline, with the item's own crit plus the player base as a fallback.</summary>
		private int CritChance(Item item)
		{
			if (Dummy != null && PipelineOk)
			{
				try { Dummy.inventory[0] = item; return Math.Clamp(Dummy.GetWeaponCrit(item), 0, 100); } catch { }
			}
			return Math.Clamp(item.crit + LevyConstants.BaseCritChance, 0, 100);
		}

		/// <summary>
		/// Vanilla's swing rectangle (Player.ItemCheck_GetMeleeHitbox + ItemCheck_ApplyUseStyle for useStyle 1) on this body: the item frame
		/// scaled by the item scale, placed at the hand which swings from behind/above to in front over the animation.
		/// </summary>
		private Rectangle SwingHitbox(Item item)
		{
			int dir = NPC.direction == 0 ? 1 : NPC.direction;
			int frameW, frameH;
			if (!Main.dedServ && item.type > 0 && item.type < TextureAssets.Item.Length && TextureAssets.Item[item.type] != null && TextureAssets.Item[item.type].IsLoaded)
			{
				Rectangle f = Main.itemAnimations[item.type] != null ? Main.itemAnimations[item.type].GetFrame(TextureAssets.Item[item.type].Value) : TextureAssets.Item[item.type].Value.Frame();
				frameW = f.Width; frameH = f.Height;
			}
			else
			{
				frameW = item.width > 0 ? item.width : LevyConstants.MeleeHitboxFallbackPx;
				frameH = item.height > 0 ? item.height : LevyConstants.MeleeHitboxFallbackPx;
			}
			float scale = item.scale * (Dummy != null && Dummy.meleeScaleGlove ? LevyConstants.MeleeGloveScale : 1f);
			int anim = ItemAnimation, animMax = Math.Max(1, ItemAnimationMax);
			Vector2 hand = SwingHandPosition(frameW, frameH, anim, animMax, dir);
			var box = new Rectangle((int)hand.X, (int)hand.Y, (int)(frameW * scale), (int)(frameH * scale));
			if (dir == -1) box.X -= box.Width;
			box.Y -= box.Height;
			if (anim < animMax * 0.333)
			{
				if (dir == -1) box.X -= (int)(box.Width * 1.4 - box.Width);
				box.Width = (int)(box.Width * 1.4);
				box.Y += (int)(box.Height * 0.5);
				box.Height = (int)(box.Height * 1.1);
			}
			else if (!(anim < animMax * 0.666))
			{
				if (dir == 1) box.X -= (int)(box.Width * 1.2);
				box.Width *= 2;
				box.Y -= (int)(box.Height * 1.4 - box.Height);
				box.Height = (int)(box.Height * 1.4);
			}
			return box;
		}

		/// <summary>Where the hand holding a swung item is (vanilla itemLocation for useStyle 1, mount offset 0).</summary>
		private Vector2 SwingHandPosition(int frameW, int frameH, int anim, int animMax, int dir)
		{
			Vector2 pos = NPC.position; float w = NPC.width;
			if (anim < animMax * 0.333)
			{
				float ox = 10f;
				if (frameW > 32) ox = 14f;
				if (frameW >= 52) ox = 24f;
				if (frameW >= 64) ox = 28f;
				if (frameW >= 92) ox = 38f;
				return new Vector2(pos.X + w * 0.5f + (frameW * 0.5f - ox) * dir, pos.Y + 24f);
			}
			if (anim < animMax * 0.666)
			{
				float ox = 10f;
				if (frameW > 32) ox = 18f;
				if (frameW >= 52) ox = 24f;
				if (frameW >= 64) ox = 28f;
				if (frameW >= 92) ox = 38f;
				float oy = 10f;
				if (frameH > 32) oy = 8f;
				if (frameH > 52) oy = 12f;
				if (frameH > 64) oy = 14f;
				return new Vector2(pos.X + w * 0.5f + (frameW * 0.5f - ox) * dir, pos.Y + oy);
			}
			{
				float ox = 6f;
				if (frameW > 32) ox = 14f;
				if (frameW >= 48) ox = 18f;
				if (frameW >= 52) ox = 24f;
				if (frameW >= 64) ox = 28f;
				if (frameW >= 92) ox = 38f;
				float oy = 10f;
				if (frameH > 52) oy = 12f;
				if (frameH > 64) oy = 14f;
				return new Vector2(pos.X + w * 0.5f - (frameW * 0.5f - ox) * dir, pos.Y + oy);
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Thrust bookkeeping (spears / shortswords)
		// ------------------------------------------------------------------------------------------------------------
		/// <summary>WeaponUse records the index of the thrust it spawned for this body.</summary>
		public void NoteThrust(int projectileIndex) => _thrustIndex = projectileIndex;

		/// <summary>True while this body's thrust projectile is still out.</summary>
		public bool HasActiveThrust()
		{
			if (_thrustIndex < 0 || _thrustIndex >= Main.maxProjectiles) return false;
			Projectile p = Main.projectile[_thrustIndex];
			if (p.active && p.ModProjectile is SoldierThrust && (int)p.ai[0] == NPC.whoAmI) return true;
			_thrustIndex = -1;
			return false;
		}
	}
}
