using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common;
using Levy.Common.Targeting;
using Levy.Common.Util;
using Levy.Common.Weapons;
using Levy.Content.Projectiles;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// Armor SET BONUS effects that vanilla runs through the wearing Player (its on-hit hooks, Player.Hurt, the buff handlers and the draw layers) and that therefore never
	/// happen for a soldier, whose projectiles are owned by the commander with npcProj set and whose hidden dummy Player never runs Update / UpdateBuffs / Hurt.
	/// <para/>THE ROOT: Player.UpdateArmorSets matches the head / body / legs FIELDS, which only Player.Update and PlayerFrame (the draw pass) ever fill. The dummy runs neither on a server,
	/// so no set bonus (stat or special) was ever recognised there, and on a client only once the soldier had been on screen. <see cref="UpdateDummyArmorSets"/> resolves them first.
	/// <para/>What lives here, soldier by soldier (server / single player; clients only mirror the numbers they draw from):
	/// <list type="bullet">
	/// <item>Beetle Might / Defense and Solar Flare: vanilla draws the orbiting beetles and the flare shields as PLAYER DRAW LAYERS (not projectiles) off beetleOrbs / solarShields, and the
	/// damage side from the same counters. They are run here every tick on the soldier's own counters and written to the dummy for the draw; the count rides NPC.ai[0] to clients.</item>
	/// <item>On-hit sets (Palladium, Orichalcum, Titanium, Hallowed, Nebula, Frost, Spectre Hood) off <see cref="OnProjectileHit"/> / <see cref="OnMeleeHit"/>, with per-soldier cooldowns.
	/// A Nebula magic hit throws a booster pickup out of the enemy that flies to the soldier (<see cref="Content.Projectiles.SoldierNebulaBooster"/>), who takes it on arrival.</item>
	/// <item>Damage intake (Solar and Beetle reduction, Paladin's Shield, Hallowed dodge, thorns) off the hooks in SoldierNPC.Damage.cs.</item>
	/// </list>
	/// The Spectre Mask's Wrath bolts are SoldierNPC.AccessoryProc.cs and the Stardust Guardian is SoldierNPC.StardustGuardian.cs (a standing helper, like the Chlorophyte leaf).
	/// Deferred as player-centric or owned elsewhere: Vortex stealth, Shroomite stealth, Forbidden storm and the Squire / Apprentice / Huntress / Monk sentry bonuses.
	/// </summary>
	public partial class SoldierNPC
	{
		private const int KindNone = 0, KindMight = 1, KindDefense = 2, KindSolar = 3;

		/// <summary>0 none, 1 Beetle Might, 2 Beetle Defense, 3 Solar Flare (decoded from NPC.ai[0] on clients) and the orb / shield count 0..3.</summary>
		private int _setKind, _setOrbs;
		/// <summary>The beetle / solar counter (vanilla beetleCounter / solarCounter) and Beetle Might's countdown.</summary>
		private float _setCounter;
		private int _beetleCountdown;

		/// <summary>Spectre Hood's lifeSteal pool: how much a magic hit may still heal (refills every tick, see <see cref="LevyConstants.HoodPoolRefill"/>).</summary>
		private float _hoodPool = LevyConstants.HoodPoolMax;

		/// <summary>Ticks left on each timer (all authority only): Hallowed ready / cooldown, Palladium regen, Titanium storm and its hit gap, Orichalcum and Nebula gaps.</summary>
		private int _holyDodgeReady, _holyDodgeCooldown, _palladiumTicks, _titaniumGap, _petalGap, _nebulaGap;
		/// <summary>Ticks of Titanium storm left; the soldier's shards (SoldierTitaniumShard) live exactly as long as this is positive.</summary>
		public int TitaniumStormTicks;
		/// <summary>Nebula booster levels and the ticks left on the current level: [0] life, [1] damage, [2] mana (the same order as <see cref="LevyConstants.NebulaPickupItem"/>).</summary>
		private readonly int[] _nebulaLevel = new int[3], _nebulaTicks = new int[3];
		/// <summary>True for a booster kind a teammate passed on (kept without the armor, like the vanilla buff).</summary>
		private readonly bool[] _nebulaTeam = new bool[3];
		/// <summary>Mana Booster's counter (Player.nebulaManaCounter): each level adds one a tick, and a mana point is paid out whenever it reaches <see cref="LevyConstants.NebulaManaCounterPerPoint"/>.</summary>
		private int _nebulaManaCounter;

		/// <summary>Scale the next contact hit takes (set around the strike, read by <see cref="SoldierSetHitScale"/>); 1 otherwise.</summary>
		internal float PendingContactScale = 1f;
		/// <summary>The Paladin's Shield wearer that will take a share of the hit now being resolved, and the guard against a soak chain.</summary>
		private readonly List<SoldierNPC> _hitPaladins = new();
		private bool _soakAfter;
		private Player _hitPaladinPlayer;
		private bool _soaking;

		// ------------------------------------------------------------------------------------------------------------
		// The root fix: resolve head / body / legs, then run the set pass safely
		// ------------------------------------------------------------------------------------------------------------
		/// <summary>
		/// Runs Player.UpdateArmorSets on the dummy with its head / body / legs resolved from the armor slots (vanilla fills them in Player.Update, which the dummy never runs).
		/// Two vanilla branches are kept from misfiring on a body that is not a real player: the Solar Flare shader burst (it needs the client-only GameShaders and its counter is
		/// ours, so it is held at 0) and every "whoAmI == Main.myPlayer" branch (the Stardust Guardian spawn, Bee Gun achievement) which on a dedicated server is true of the
		/// dummy's slot 255, so the call borrows a slot nobody holds. (The Guardian is therefore cast by hand: SoldierNPC.StardustGuardian.cs.)
		/// </summary>
		private void UpdateDummyArmorSets(int who = DummySlot - 2)
		{
			Player d = Dummy;
			d.head = d.armor[0].headSlot;
			d.body = d.armor[1].bodySlot;
			d.legs = d.armor[2].legSlot;
			d.solarCounter = 0;
			// ResetEffects zeroed the orbit state the draw layers read; hand it back so the pass does not snap the beetles / flare shield home once a second (and gives the Solar dash its shield test).
			d.beetleOrbs = _setKind == KindMight || _setKind == KindDefense ? _setOrbs : 0;
			d.solarShields = _setKind == KindSolar ? _setOrbs : 0;
			int savedWho = d.whoAmI;
			try
			{
				d.whoAmI = who;
				d.UpdateArmorSets(who == DummySlot - 2 ? DummySlot : who);
			}
			finally { d.whoAmI = savedWho; }
			LogRecognisedSets(d);
		}

		/// <summary>The first time a world sees the dummy recognise a set whose bonus is built by hand ("[Levy SETBONUS]" in the log), so "the set was never worn in full" can be told apart from "it was and nothing fired".</summary>
		private void LogRecognisedSets(Player d)
		{
			if (d.setNebula && SetBonusLog.First("set:nebula")) SetBonusLog.Write("Nebula set recognised on soldier '" + SoldierName + "' (head " + d.head + ", body " + d.body + ", legs " + d.legs + "): magic hits can now drop boosters.");
			if (d.ghostHurt && SetBonusLog.First("set:spectremask")) SetBonusLog.Write("Spectre Mask set recognised on soldier '" + SoldierName + "' (head " + d.head + ", body " + d.body + ", legs " + d.legs + "): magic hits can now loose Wrath bolts.");
			if (d.setStardust && SetBonusLog.First("set:stardust")) SetBonusLog.Write("Stardust set recognised on soldier '" + SoldierName + "' (head " + d.head + ", body " + d.body + ", legs " + d.legs + "): he fields a Stardust Guardian.");
		}

		// ------------------------------------------------------------------------------------------------------------
		// Per-tick upkeep (every machine): counters + timers on the authority, the numbers they draw from on clients
		// ------------------------------------------------------------------------------------------------------------
		public override void PostAI()
		{
			Agent_ExtraGravity();
			Agent_LavaPostAI(); // (agent) the NPC's own lava strike is held off; the player's lava hit is BodyLava's (parity2, AGENTLAVA)
			AgentWallCatch();   // (agent) wall-climb gear catches a fall that would hurt on a wall beside the body (Common/Agents/Body/SoldierNPC.AgentWallCatch.cs, LEVY_WALLCATCH)
			if (!LevyUtil.IsClient && global::Levy.Common.Compat.Calamity.ArenaBoxes.Active) NoteBoxHeld(global::Levy.Common.Compat.Calamity.ArenaBoxes.Contain(NPC)); // Calamity's arena box holds a levy as it holds a player (Common/Compat/Calamity/ArenaBoxes.cs)
			Player d = Dummy;
			if (d == null || Record == null) return;
			try
			{
				if (LevyUtil.IsClient) { int enc = (int)NPC.ai[0]; _setKind = enc / 10; _setOrbs = enc % 10; }
				else TickSetState(d);
				ApplySetVisuals(d);
				TickSetAbilityFx(); // the God Slayer dash's dust (SoldierNPC.SetDash.cs)
			}
			catch (Exception e)
			{
				if (_accessoryProcWarned.Add(-ItemID.BeetleHusk)) Levy.Instance?.Logger.Warn("Levy: armor set upkeep failed for a soldier: " + e.Message);
			}
		}

		private void TickSetState(Player d)
		{
			if (_holyDodgeCooldown > 0) _holyDodgeCooldown--;
			if (_holyDodgeReady > 0 && (--_holyDodgeReady == 0 || !d.onHitDodge)) _holyDodgeReady = 0;
			if (_palladiumTicks > 0) _palladiumTicks--;
			if (_titaniumGap > 0) _titaniumGap--;
			if (_petalGap > 0) _petalGap--;
			if (_nebulaGap > 0) _nebulaGap--;
			if (TitaniumStormTicks > 0 && (!d.onHitTitaniumStorm || --TitaniumStormTicks < 0)) TitaniumStormTicks = 0;
			for (int i = 0; i < _nebulaLevel.Length; i++)
			{
				if (_nebulaTicks[i] > 0 && --_nebulaTicks[i] == 0)
				{
					// Vanilla steps a booster down a level when its buff runs out and keeps the lower one for another full duration.
					_nebulaLevel[i]--;
					if (_nebulaLevel[i] > 0) _nebulaTicks[i] = LevyConstants.NebulaBoosterTicks;
					if (i == 1) StatsDirty = true;
				}
			}
			if (!d.setNebula)
			{
				// A booster picked up in the armor leaves with it; one a teammate passed on (TeamNebulaBooster) is a buff like in vanilla and stays until it runs out.
				for (int i = 0; i < _nebulaLevel.Length; i++)
				{
					if (_nebulaTeam[i] && _nebulaLevel[i] > 0) continue;
					if (i == 1 && _nebulaLevel[1] > 0) StatsDirty = true; // the damage booster's share leaves with the armor
					_nebulaLevel[i] = 0; _nebulaTicks[i] = 0; _nebulaTeam[i] = false;
				}
			}
			// Player.UpdateManaRegen: Mana Booster pays out a mana point whenever level-summed ticks reach six (10 / 20 / 30 a second at levels 1 / 2 / 3).
			if (_nebulaLevel[2] > 0 && Record != null && Record.MaxMana > 0)
			{
				_nebulaManaCounter += _nebulaLevel[2];
				if (_nebulaManaCounter >= LevyConstants.NebulaManaCounterPerPoint)
				{
					_nebulaManaCounter -= LevyConstants.NebulaManaCounterPerPoint;
					if (Record.Mana < Record.MaxMana) Record.Mana++;
				}
			}
			else _nebulaManaCounter = 0;
			_hoodPool = Math.Min(Main.expertMode ? LevyConstants.HoodPoolMaxExpert : LevyConstants.HoodPoolMax, _hoodPool + (Main.expertMode ? LevyConstants.HoodPoolRefillExpert : LevyConstants.HoodPoolRefill));

			bool alive = IsAlive;
			int kind = !alive ? KindNone : d.beetleOffense ? KindMight : d.beetleDefense ? KindDefense : d.setSolar ? KindSolar : KindNone;
			if (kind != _setKind) { _setKind = kind; _setCounter = 0f; _beetleCountdown = 0; SetOrbs(0); }
			switch (_setKind)
			{
				case KindMight: StepBeetleMight(); break;
				case KindDefense: StepOrbBuilder(LevyConstants.BeetleDefenseTicksPerOrb, LevyConstants.BeetleMaxOrbs, false); break;
				case KindSolar: StepOrbBuilder(LevyConstants.SolarTicksPerShield, LevyConstants.SolarMaxShields, true); break;
			}
			float enc = _setKind * 10 + _setOrbs;
			if (NPC.ai[0] != enc) { NPC.ai[0] = enc; NPC.netUpdate = true; }
		}

		private void SetOrbs(int n)
		{
			if (n == _setOrbs) return;
			_setOrbs = n;
			StatsDirty = true; // Beetle Might's melee bonus and the Solar dash read the count in RefreshStats
		}

		/// <summary>Beetle Might (Player.UpdateArmorSets): the counter bleeds 3 a tick plus countdown/20, melee damage feeds it, and 400 / 1600 / 5200 show 1 / 2 / 3 orbs.</summary>
		private void StepBeetleMight()
		{
			_setCounter -= LevyConstants.BeetleMightDecayPerTick;
			_setCounter -= _beetleCountdown / LevyConstants.BeetleMightCountdownDivisor;
			_beetleCountdown++;
			if (_setCounter < 0f) _setCounter = 0f;
			if (_setCounter > LevyConstants.BeetleMightCap) _setCounter = LevyConstants.BeetleMightCap;
			int n = _setCounter > LevyConstants.BeetleMightOrb3 ? 3 : _setCounter > LevyConstants.BeetleMightOrb2 ? 2 : _setCounter > LevyConstants.BeetleMightOrb1 ? 1 : 0;
			if (n < _setOrbs) _beetleCountdown = 0;
			else if (n > _setOrbs) _setCounter += LevyConstants.BeetleMightLevelUpBonus;
			SetOrbs(n);
		}

		/// <summary>Beetle Defense / Solar Flare: one more orb or shield every <paramref name="ticks"/> ticks, up to <paramref name="max"/>.</summary>
		private void StepOrbBuilder(int ticks, int max, bool burst)
		{
			_setCounter += 1f;
			if (_setCounter < ticks) return;
			if (_setOrbs < max)
			{
				SetOrbs(_setOrbs + 1);
				_setCounter = 0f;
				if (burst && !Main.dedServ)
				{
					for (int i = 0; i < 16; i++)
					{
						Dust dust = Main.dust[Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Torch, 0f, 0f, 100)];
						dust.noGravity = true; dust.scale = 1.7f; dust.fadeIn = 0.5f; dust.velocity *= 5f;
					}
				}
			}
			else _setCounter = ticks;
		}

		/// <summary>
		/// Writes the orbit state onto the dummy for the vanilla beetle / solar draw layers (they read beetleOrbs, beetlePos, solarShields and solarShieldPos) and runs vanilla's
		/// motion for them (the bodies of the beetles jitter around the wearer; the flare shield circles at his shoulder).
		/// </summary>
		private void ApplySetVisuals(Player d)
		{
			bool beetle = _setKind == KindMight || _setKind == KindDefense;
			d.beetleOffense = _setKind == KindMight;
			d.beetleDefense = _setKind == KindDefense;
			d.beetleOrbs = beetle ? _setOrbs : 0;
			d.solarShields = _setKind == KindSolar ? _setOrbs : 0;
			if (Main.dedServ) return;

			if (beetle)
			{
				d.beetleFrameCounter++;
				if (d.beetleFrameCounter >= 1) { d.beetleFrameCounter = 0; d.beetleFrame++; if (d.beetleFrame > 2) d.beetleFrame = 0; }
				for (int l = d.beetleOrbs; l < 3; l++) d.beetlePos[l] = Vector2.Zero;
				for (int m = 0; m < d.beetleOrbs; m++)
				{
					d.beetlePos[m] += d.beetleVel[m];
					d.beetleVel[m].X += Main.rand.Next(-100, 101) * 0.005f;
					d.beetleVel[m].Y += Main.rand.Next(-100, 101) * 0.005f;
					float x = d.beetlePos[m].X, y = d.beetlePos[m].Y, len = (float)Math.Sqrt(x * x + y * y);
					if (len > 100f)
					{
						len = 20f / len; x *= -len; y *= -len;
						d.beetleVel[m].X = (d.beetleVel[m].X * 9f + x) / 10f;
						d.beetleVel[m].Y = (d.beetleVel[m].Y * 9f + y) / 10f;
					}
					else if (len > 30f)
					{
						len = 10f / len; x *= -len; y *= -len;
						d.beetleVel[m].X = (d.beetleVel[m].X * 19f + x) / 20f;
						d.beetleVel[m].Y = (d.beetleVel[m].Y * 19f + y) / 20f;
					}
					if (d.beetleVel[m].Length() > 2f) d.beetleVel[m] *= 0.9f;
					d.beetlePos[m] -= d.velocity * 0.25f;
				}
			}
			if (d.solarShields > 0)
			{
				float turn = (Main.GameUpdateCount % 300u) / 100f * MathHelper.TwoPi;
				for (int n = d.solarShields; n < 3; n++) d.solarShieldPos[n] = Vector2.Zero;
				for (int n = 0; n < d.solarShields; n++)
				{
					d.solarShieldPos[n] += d.solarShieldVel[n];
					Vector2 v = (turn + n * (MathHelper.TwoPi / d.solarShields)).ToRotationVector2() * 6f;
					v.X = d.direction * 20;
					d.solarShieldVel[n] = (v - d.solarShieldPos[n]) * 0.2f;
				}
			}
		}

		/// <summary>The stat side of the set bonuses vanilla applies through buffs: called from ApplyPotionBuffs with the dummy mid-refresh (after the set pass, before the stats are read).</summary>
		private void ApplySetStats(Player d)
		{
			if (_setKind == KindMight && _setOrbs > 0)
			{
				d.GetDamage(DamageClass.Melee) += LevyConstants.BeetleMightBonusPerOrb * _setOrbs;
				d.GetAttackSpeed(DamageClass.Melee) += LevyConstants.BeetleMightBonusPerOrb * _setOrbs;
			}
			if (_nebulaLevel[1] > 0) d.GetDamage(DamageClass.Generic) += LevyConstants.NebulaDamagePerLevel * _nebulaLevel[1];
			if (d.shadowArmor) d.moveSpeed *= LevyConstants.ShadowArmorRunSpeed;
			if (_setKind == KindSolar && _setOrbs > 0) d.dashType = 3; // Player.UpdateArmorSets gives the Solar Flare dash while a shield is up; the shield count was reset by ResetEffects
		}

		/// <summary>Extra life-regeneration units a tick (120 = 1 HP) from Palladium's rapid healing and the Nebula life boosters; fed to StationRegen with the potion and station units.</summary>
		private int SetRegenUnits() => (_palladiumTicks > 0 ? LevyConstants.PalladiumRegenUnits : 0) + _nebulaLevel[0] * LevyConstants.NebulaLifeUnitsPerLevel;

		// ------------------------------------------------------------------------------------------------------------
		// Dealing damage: the on-hit set bonuses vanilla skips for npcProj shots and for a swing that is not a real item use
		// ------------------------------------------------------------------------------------------------------------
		/// <summary>Called for every enemy hit by one of this soldier's projectiles (server / single player), from SoldierProjectileTag.OnHitNPC.</summary>
		public void OnProjectileHit(Projectile source, NPC target, int damageDone)
		{
			if (LevyUtil.IsClient || Dummy == null || Record == null || target == null) return;
			SpectreWrathOnHit(source, target, damageDone);
			SpectreHealOnHit(source, target, damageDone);
			SetHitEffects(target, damageDone, source);
		}

		/// <summary>Called for every enemy hit by this soldier's melee swing (server / single player), from the swing in SoldierNPC.Combat.cs.</summary>
		public void OnMeleeHit(NPC target, int damageDone)
		{
			if (LevyUtil.IsClient || Dummy == null || Record == null || target == null) return;
			SetHitEffects(target, damageDone, null);
		}

		/// <summary>Projectiles vanilla keeps out of Player.OnHit (Projectile.TryDoingOnHitEffects): the petal, leaf shot, stardust bolts, Titanium shards.</summary>
		private static bool IsOnHitExcluded(int type) => type == ProjectileID.FlowerPetal || type == ProjectileID.CrystalLeafShot || type == ProjectileID.StardustCellMinionShot
			|| type == 729 || type == 977 || type == ProjectileID.TitaniumStormShard || type == ModContent.ProjectileType<SoldierTitaniumShard>();

		private void SetHitEffects(NPC target, int damageDone, Projectile source)
		{
			Player d = Dummy;
			if (target.friendly || target.lifeMax <= 5) return; // vanilla's own gate for every on-hit effect: a real enemy, not a critter-sized target
			bool proj = source != null;
			DamageClass dc = proj ? (source.DamageType ?? DamageClass.Default) : DamageClass.Melee;
			bool melee = dc.CountsAsClass(DamageClass.Melee), ranged = dc.CountsAsClass(DamageClass.Ranged), magic = dc.CountsAsClass(DamageClass.Magic);

			// Projectile.StatusNPC skips npcProj shots: Frost armor's frostburn on melee / ranged shots (a melee swing already ran Player.StatusToNPC).
			if (proj && d.frostBurn && (melee || ranged) && !target.immortal)
				target.AddBuff(LevyConstants.FrostburnBuff, 60 * Main.rand.Next(LevyConstants.FrostburnMinSeconds, LevyConstants.FrostburnMaxSeconds));

			// Beetle Might: melee damage feeds the counter (x3 / x2 / x1 by orb count for a projectile, plain damage for a swing).
			if (_setKind == KindMight && melee && !target.immortal)
			{
				int mult = !proj ? 1 : _setOrbs == 0 ? 3 : _setOrbs == 1 ? 2 : 1;
				_setCounter += damageDone * mult;
				_beetleCountdown = 0;
			}

			// Nebula armor (Projectile.Damage): a magic hit that lands (1 in 3, no more often than every 30 ticks) throws a booster pickup out of the enemy, which flies to the soldier.
			if (d.setNebula)
			{
				if (!magic) NoteNebulaMiss(proj ? source.type : -1, dc);
				else if (damageDone > 0 && _nebulaGap == 0 && Main.rand.Next(LevyConstants.NebulaChanceDenominator) == 0)
				{
					_nebulaGap = LevyConstants.NebulaCooldownTicks;
					DropNebulaBooster(target, Main.rand.Next(LevyConstants.NebulaPickupItem.Length), proj ? source.type : -1);
				}
			}

			if (proj && IsOnHitExcluded(source.type)) return;
			// Player.OnHit_Inner
			if (d.onHitTitaniumStorm && _titaniumGap == 0 && target.type != NPCID.TargetDummy && !target.SpawnedFromStatue)
			{
				_titaniumGap = LevyConstants.TitaniumHitGapTicks;
				TitaniumStormTicks = LevyConstants.TitaniumStormTicks;
				AddTitaniumShard();
			}
			if (d.onHitDodge && _holyDodgeCooldown == 0 && _holyDodgeReady == 0) _holyDodgeReady = LevyConstants.HallowedReadyTicks;
			if (d.onHitRegen) _palladiumTicks = LevyConstants.PalladiumRegenTicks;
			if (d.onHitPetal && _petalGap == 0)
			{
				_petalGap = LevyConstants.OrichalcumPetalCooldownTicks;
				LaunchPetal(target);
			}
		}

		private static string NebulaKindName(int kind) => kind == 0 ? "life" : kind == 1 ? "damage" : "mana";

		/// <summary>
		/// A Nebula magic hit has rolled a booster: the pickup (life, damage or mana, one in three each) pops out of the struck enemy and flies to the soldier, who takes it on arrival
		/// (<see cref="NebulaBoosterArrived"/>). If no projectile slot is free to carry it the soldier is given the booster on the spot, so the stat benefit never depends on the picture.
		/// </summary>
		private void DropNebulaBooster(NPC target, int kind, int projType)
		{
			if (SetBonusLog.First("nebula:proc"))
				SetBonusLog.Write("Nebula booster proc: soldier '" + SoldierName + "' landed a magic hit on " + target.GivenOrTypeName + " (projectile " + projType + "); a " + NebulaKindName(kind) + " booster is on its way to him.");
			Projectile orb = null;
			try { orb = LaunchNebulaOrb(target, kind); }
			catch (Exception e)
			{
				if (_accessoryProcWarned.Add(-ItemID.NebulaBreastplate)) Levy.Instance?.Logger.Warn("Levy: Nebula booster pickup failed on a soldier: " + e.Message);
			}
			if (orb == null) ApplyNebulaBooster(kind);
		}

		/// <summary>Throws the pickup out of the enemy the way vanilla drops it (sideways away from the wearer and a little up or down), as the courier projectile that carries it home.</summary>
		private Projectile LaunchNebulaOrb(NPC target, int kind)
		{
			int side = target.Center.X >= NPC.Center.X ? 1 : -1;
			Vector2 pop = new Vector2(side * Main.rand.NextFloat(LevyConstants.NebulaOrbPopXMin, LevyConstants.NebulaOrbPopXMax), Main.rand.NextFloat(LevyConstants.NebulaOrbPopYMin, LevyConstants.NebulaOrbPopYMax));
			Projectile orb = WeaponUse.Spawn(this, target.Center, pop, ModContent.ProjectileType<SoldierNebulaBooster>(), 1, 0f, DamageClass.Magic, NPC.whoAmI, kind);
			if (orb == null) return null;
			orb.damage = 0; orb.friendly = false; // a courier, not a hitter
			if (!Main.dedServ && LevyUtil.IsOnScreen(target.Hitbox))
			{
				for (int i = 0; i < LevyConstants.NebulaOrbPopDust; i++)
				{
					Dust dust = Dust.NewDustPerfect(target.Center, LevyConstants.NebulaPickupDust[kind], Main.rand.NextVector2Circular(3f, 3f), 100, default, 1.3f);
					dust.noGravity = true;
				}
			}
			return orb;
		}

		/// <summary>The booster pickup reached this soldier (server / single player, from SoldierNebulaBooster): Player.PickupItem -> NebulaLevelup.</summary>
		internal void NebulaBoosterArrived(int kind)
		{
			if (LevyUtil.IsClient || Dummy == null || !Dummy.setNebula) return; // he took the armor off while it flew: the boost leaves with it
			_nebulaTeam[Math.Clamp(kind, 0, 2)] = false;
			ApplyNebulaBooster(kind);
			Common.Team.TeamNebula.ShareFromLevy(this, kind); // vanilla relays a booster to every teammate within 700 px of the pickup
		}

		/// <summary>
		/// Player.NebulaLevelup: a booster of this kind (0 life, 1 damage, 2 mana) goes up one level (to 3) for 480 ticks and steps down a level each time that runs out
		/// (<see cref="TickSetState"/>). Life pays 3 HP a second a level, damage 15% a level, mana 10 points a second a level.
		/// </summary>
		private void ApplyNebulaBooster(int kind)
		{
			kind = Math.Clamp(kind, 0, _nebulaLevel.Length - 1);
			_nebulaLevel[kind] = Math.Min(LevyConstants.NebulaMaxLevel, _nebulaLevel[kind] + 1);
			_nebulaTicks[kind] = LevyConstants.NebulaBoosterTicks;
			if (kind == 1) StatsDirty = true;
			if (SetBonusLog.First("nebula:taken")) SetBonusLog.Write("Nebula booster taken: soldier '" + SoldierName + "' now has " + NebulaKindName(kind) + " booster level " + _nebulaLevel[kind] + " for " + LevyConstants.NebulaBoosterTicks / 60 + " s.");
		}

		/// <summary>A soldier in the Nebula set landed a hit that does not count as magic (as for a player, only magic damage drops boosters): written once per projectile type, so a weapon that should proc and does not is named in the log.</summary>
		private void NoteNebulaMiss(int projType, DamageClass dc)
		{
			if (!SetBonusLog.First("nebula:miss", projType)) return;
			SetBonusLog.Write("Nebula soldier '" + SoldierName + "' landed a non-magic hit (" + (projType < 0 ? "melee swing" : "projectile " + projType) + ", damage class " + (dc?.Name ?? "none") + "); only magic hits drop boosters.");
		}

		/// <summary>Titanium storm: one more shard in this soldier's ring, up to the vanilla cap.</summary>
		private void AddTitaniumShard()
		{
			int type = ModContent.ProjectileType<SoldierTitaniumShard>(), n = 0;
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == type && (int)p.ai[0] == NPC.whoAmI) n++;
			}
			if (n >= LevyConstants.TitaniumShardMax) return;
			int damage = Math.Max(1, (int)Math.Round(LevyConstants.TitaniumShardDamage * DamageMultiplier));
			WeaponUse.Spawn(this, NPC.Center, Vector2.Zero, type, damage, LevyConstants.TitaniumShardKnockback, DamageClass.Generic, NPC.whoAmI);
		}

		/// <summary>Orichalcum petal: vanilla throws it in from the edge of the screen at the struck enemy; here it starts a few hundred pixels off on the side he faces.</summary>
		private void LaunchPetal(NPC target)
		{
			int side = NPC.direction == 0 ? 1 : -NPC.direction;
			Vector2 from = target.Center + new Vector2(side * Main.rand.NextFloat(LevyConstants.OrichalcumPetalMinStartPx, LevyConstants.OrichalcumPetalMaxStartPx), Main.rand.NextFloat(-LevyConstants.OrichalcumPetalSpreadPx, LevyConstants.OrichalcumPetalSpreadPx));
			Vector2 aim = target.Center - from + new Vector2(Main.rand.Next(-50, 51), Main.rand.Next(-50, 51)) * 0.1f;
			Vector2 vel = aim.SafeNormalize(Vector2.UnitX) * LevyConstants.OrichalcumPetalSpeed;
			int damage = Math.Max(1, (int)Math.Round(LevyConstants.OrichalcumPetalDamage * DamageMultiplier));
			WeaponUse.Spawn(this, from, vel, ProjectileID.FlowerPetal, damage, 0f, DamageClass.Generic);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Spectre Hood set bonus (Player.ghostHeal -> Projectile.ghostHeal -> ProjectileID.SpiritHeal)
		// ------------------------------------------------------------------------------------------------------------
		/// <summary>
		/// Vanilla's ghostHeal for this body: a magic hit heals 20% of its damage (5% less for each target the shot already pierced), paid out of this soldier's own pool,
		/// and the heal rides a white bolt that flies back to HIM (vanilla picks the most hurt player in 3000 px; a soldier's hit heals the soldier who dealt it).
		/// </summary>
		public void SpectreHealOnHit(Projectile source, NPC target, int damageDone)
		{
			if (LevyUtil.IsClient || Dummy == null || !Dummy.ghostHeal) return;
			if (damageDone <= 1 || target.lifeMax <= 5 || target.immortal || !target.canGhostHeal || !source.friendly || source.hostile || !source.DamageType.CountsAsClass(DamageClass.Magic)) return;
			// The bolt goes to the MOST WOUNDED ally in reach (Projectile.ghostHeal), the wearer by default: the commander and every squadmate are allies too.
			SoldierNPC allySoldier = null; Player allyPlayer = null;
			int missing = NPC.lifeMax - NPC.life;
			Player commander = Common.Compat.Thorium.CompatAllies.CommanderOf(this);
			if (commander != null && Vector2.Distance(target.Center, commander.Center) <= LevyConstants.TeamSpectreRangePx)
			{
				int m = commander.statLifeMax2 - commander.statLife;
				if (m > missing) { missing = m; allyPlayer = commander; }
			}
			foreach (SoldierNPC mate in Common.Team.TeamItems.Levies(commander ?? Commander))
			{
				if (mate == this || Vector2.Distance(target.Center, mate.NPC.Center) > LevyConstants.TeamSpectreRangePx) continue;
				int m = mate.NPC.lifeMax - mate.NPC.life;
				if (m > missing) { missing = m; allySoldier = mate; allyPlayer = null; }
			}
			if (missing <= 0) return; // nothing to mend: keep the pool
			float fraction = LevyConstants.HoodHealFraction - source.numHits * LevyConstants.HoodHealPierceDecay;
			if (fraction <= 0f) return;
			float amount = damageDone * fraction;
			if ((int)amount <= 0 || _hoodPool <= 0f) return;
			_hoodPool -= amount;
			try
			{
				// ai[0]: the soldier who receives it (whoAmI), or -(player + 1) for the commander
				float who = allyPlayer != null ? -(allyPlayer.whoAmI + 1) : (allySoldier ?? this).NPC.whoAmI;
				Projectile bolt = WeaponUse.Spawn(this, target.Center, Vector2.Zero, ModContent.ProjectileType<SoldierSpectreHeal>(), 1, 0f, DamageClass.Magic, who, amount);
				if (bolt != null) { bolt.damage = 0; bolt.friendly = false; } // a courier, not a hitter
				Common.Team.TeamSpectre.LevyBolts++;
			}
			catch (Exception e)
			{
				if (_accessoryProcWarned.Add(ItemID.SpectreHood)) Levy.Instance?.Logger.Warn("Levy: Spectre Hood bolt failed on a soldier: " + e.Message);
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Taking damage: scale, dodge, thorns, shield share, orb loss
		// ------------------------------------------------------------------------------------------------------------
		/// <summary>True while this soldier carries a Paladin's Shield (Paladin's / Frozen / Hero Shield) in one of his open accessory slots.</summary>
		public bool WearsPaladinShield
		{
			get
			{
				if (Dummy != null && Dummy.hasPaladinShield) return true; // anything that raises the shield flag (Calamity's Rampart of Deities, the combined shields)
				var g = Record?.Gear;
				if (g == null) return false;
				int slots = Math.Min(Record.AccessorySlots, g.Accessories.Length);
				for (int i = 0; i < slots; i++)
				{
					Item it = g.Accessories[i];
					if (it != null && !it.IsAir && (it.type == ItemID.PaladinsShield || it.type == ItemID.FrozenShield || it.type == ItemID.HeroShield)) return true;
				}
				return false;
			}
		}

		/// <summary>
		/// The multiplier a hit takes after the set bonuses (Player.ApplyVanillaHurtEffectModifiers): Solar shield 0.8, Beetle Defense 0.85 / 0.7 / 0.55 by orb, and 0.75 when a Paladin's
		/// Shield wearer is in range to share it. Call once per hit; remembers which Paladin will take the share (<see cref="SetsOnHurt"/>).
		/// </summary>
		internal float IncomingSetScale(bool allowPaladin = true)
		{
			_hitPaladins.Clear(); _hitPaladinPlayer = null;
			float s = 1f;
			if (_setKind == KindSolar && _setOrbs > 0) s *= LevyConstants.SolarHitScale;
			if (_setKind == KindDefense && _setOrbs > 0) s *= 1f - LevyConstants.BeetleDefenseReductionPerOrb * _setOrbs;
			if (allowPaladin && !_soaking)
			{
				// every eligible wearer in reach (squadmates and the commander) shares the hit evenly (see SetsOnHurt)
				FindPaladins(_hitPaladins);
				Player cp = FindPaladinPlayer();
				if (_hitPaladins.Count > 0 || cp != null) s *= LevyConstants.PaladinAllyScale;
				_hitPaladinPlayer = cp;
			}
			return s;
		}

		/// <summary>The commander, when HE wears a Paladin's Shield (Player.hasPaladinShield, which Rampart of Deities raises too) within 800 px of this soldier, above a quarter of his life and out of immunity.</summary>
		private Player FindPaladinPlayer()
		{
			if (Record == null || Record.Mutinous) return null;
			Player c = Common.Compat.Thorium.CompatAllies.CommanderOf(this);
			if (c == null || !c.hasPaladinShield || c.immune || c.statLife <= c.statLifeMax2 * LevyConstants.PaladinHealthFloor) return null;
			return Vector2.Distance(c.Center, NPC.Center) < LevyConstants.PaladinRangePx ? c : null;
		}

		/// <summary>True when this soldier could take a Paladin's share now: alive, wearing a shield, above a quarter of his life, out of immunity and not already taking one.</summary>
		internal bool CanSoak => IsAlive && ImmuneTime <= 0 && !_soaking && !Record.Mutinous && NPC.life > NPC.lifeMax * LevyConstants.PaladinHealthFloor && WearsPaladinShield;

		/// <summary>Every other Paladin's Shield wearer of this soldier's commander within 800 px, above a quarter health and out of immune time (the pool a hit is shared across).</summary>
		private void FindPaladins(List<SoldierNPC> into)
		{
			into.Clear();
			if (Record == null || Record.Mutinous) return;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || i == NPC.whoAmI || n.ModNPC is not SoldierNPC p) continue;
				if (p.Record == null || p.Record.Mutinous || !p.IsAlive || p.ImmuneTime > 0 || p._soaking) continue;
				if (p.Record.CommanderName != Record.CommanderName) continue;
				if (p.NPC.life <= p.NPC.lifeMax * LevyConstants.PaladinHealthFloor || !p.WearsPaladinShield) continue;
				if (Vector2.Distance(p.NPC.Center, NPC.Center) < LevyConstants.PaladinRangePx) into.Add(p);
			}
		}

		/// <summary>Hallowed armor's dodge (Player.ShadowDodge): if it is ready the hit is avoided, 80 ticks of immunity follow and the next one is 30 s away.</summary>
		internal bool TryShadowDodge()
		{
			if (_holyDodgeReady <= 0 || Dummy == null || !Dummy.onHitDodge) return false;
			_holyDodgeReady = 0;
			_holyDodgeCooldown = LevyConstants.HallowedCooldownTicks;
			int holy = global::Levy.Common.Agents.Parity.PlayerRules.Dodges && AgentBodyOn && Dummy.longInvince ? 120 : LevyConstants.HallowedDodgeImmuneTicks; // (agent) Player.ShadowDodge: 120 with a Cross Necklace or Star Veil (AGENTDODGE)
			ImmuneTime = holy; AllImmune = holy; // Player.ShadowDodge: SetImmuneTimeForAllTypes
			if (!Main.dedServ)
			{
				for (int i = 0; i < 30; i++)
				{
					Dust dust = Main.dust[Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 100, default, 1.6f)];
					dust.noGravity = true; dust.velocity *= 2.5f;
				}
			}
			NPC.netUpdate = true;
			return true;
		}

		/// <summary>Thorns: contact damage thrown back at the attacker (Turtle armor 200% of the hit, the Cactus set a flat 15 / 30 / 45), as Player.Update_NPCCollision does for a player.</summary>
		private void ReflectThorns(NPC attacker, int rawDamage, int hitDirection)
		{
			Player d = Dummy;
			if (d == null || attacker == null || attacker.dontTakeDamage || attacker.friendly) return;
			float mult = d.turtleThorns ? LevyConstants.TurtleThornsMult : d.thorns;
			if (mult > 0f) StrikeBack(attacker, Math.Min(LevyConstants.ThornsDamageCap, (int)(rawDamage * mult)), hitDirection);
			if (d.cactusThorns) StrikeBack(attacker, Main.masterMode ? LevyConstants.CactusThornsDamageMaster : Main.expertMode ? LevyConstants.CactusThornsDamageExpert : LevyConstants.CactusThornsDamage, hitDirection);
		}

		private void StrikeBack(NPC attacker, int damage, int hitDirection)
		{
			if (damage <= 0 || !attacker.active) return;
			LootCredit.Credit(attacker, this);
			int done = attacker.SimpleStrikeNPC(damage, hitDirection, false, LevyConstants.ThornsKnockback, DamageClass.Generic, false, 0f, true);
			LootCredit.OnSoldierHit(attacker, this, done);
		}

		/// <summary>
		/// After a hit has landed (called from AfterHit): the Paladin's Shield wearer takes his third, a Solar shield bursts into a flare, a Beetle Defense orb pops
		/// (Player.OnHurt_Part2 / ConsumeSolarFlare).
		/// </summary>
		private void SetsOnHurt(int damageDone, int attackerIndex)
		{
			Player paladinPlayer = _hitPaladinPlayer; _hitPaladinPlayer = null;
			int holders = _hitPaladins.Count + (paladinPlayer != null ? 1 : 0);
			if (holders > 0 && damageDone > 0)
			{
				// one third of the hit leaves the victim, split evenly across the nearest wearers (at most PaladinMaxSplit, and never more payers than whole points of
				// damage): the total stays exactly a third, so a crowd of shields never turns one hit into many 1-damage shares (that cost +40% damage taken, paladin lab 11-08)
				int total = Math.Max(1, (int)(damageDone * LevyConstants.PaladinShareFraction));
				var cands = new List<(SoldierNPC lev, Player pl, float d)>();
				foreach (var pal in _hitPaladins) cands.Add((pal, null, Vector2.DistanceSquared(pal.NPC.Center, NPC.Center)));
				if (paladinPlayer != null) cands.Add((null, paladinPlayer, Vector2.DistanceSquared(paladinPlayer.Center, NPC.Center)));
				_hitPaladins.Clear();
				cands.Sort((a, b) => a.d.CompareTo(b.d));
				int n = Math.Min(Math.Min(cands.Count, total), LevyConstants.PaladinMaxSplit), each = total / n, extra = total % n;
				Common.Team.TeamPlayer.PaladinRawShared += total; Common.Team.TeamPlayer.PaladinHits++; Common.Team.TeamPlayer.PaladinHitDmg += damageDone;
				if (_soakAfter) Common.Team.TeamPlayer.PaladinNested++; // a payer's own wound found holders: would be a cascade
				for (int k = 0; k < n; k++)
				{
					int share = each + (k < extra ? 1 : 0);
					var c = cands[k];
					if (c.lev != null)
						try { c.lev.TakeSoak(share, attackerIndex, this); }
						catch (Exception e) { if (_accessoryProcWarned.Add(ItemID.PaladinsShield)) Levy.Instance?.Logger.Warn("Levy: Paladin's Shield share failed: " + e.Message); }
					else
						try { Common.Team.TeamNet.ShareToPlayer(c.pl, share, attackerIndex); }
						catch (Exception e) { if (_accessoryProcWarned.Add(ItemID.PaladinsShield)) Levy.Instance?.Logger.Warn("Levy: Paladin's Shield share to the commander failed: " + e.Message); }
				}
			}
			_hitPaladins.Clear();
			if (_setKind == KindSolar && _setOrbs > 0)
			{
				SetOrbs(_setOrbs - 1);
				_setCounter = 0f;
				if (IsAlive) DetonateSolarFlare();
			}
			else if (_setKind == KindDefense && _setOrbs > 0)
			{
				SetOrbs(_setOrbs - 1);
				_setCounter = 0f;
			}
		}

		/// <summary>The Solar Flare burst (projectile 608, a 160 px blast of 150 melee damage with 15 knockback), detonated on the spot.</summary>
		private void DetonateSolarFlare()
		{
			try
			{
				int damage = Math.Max(1, (int)Math.Round(Dummy.GetTotalDamage(DamageClass.Melee).ApplyTo(LevyConstants.SolarFlareDamage) * DamageMultiplier));
				Projectile flare = WeaponUse.Spawn(this, NPC.Center, Vector2.Zero, LevyConstants.SolarFlareProjectile, damage, LevyConstants.SolarFlareKnockback, DamageClass.Melee);
				flare?.Kill();
			}
			catch (Exception e)
			{
				if (_accessoryProcWarned.Add(ItemID.SolarFlareBreastplate)) Levy.Instance?.Logger.Warn("Levy: Solar flare burst failed on a soldier: " + e.Message);
			}
		}

		/// <summary>The Paladin's share for the COMMANDER: this soldier takes <paramref name="amount"/> (through his own defense) for the player who was just hit (server / single player).</summary>
		internal void SoakForPlayer(int amount, int attackerIndex, Player ally)
		{
			if (amount <= 0 || !CanSoak) return;
			if (attackerIndex >= 0 && attackerIndex < Main.maxNPCs && Main.npc[attackerIndex].active) { LastAttackerIndex = attackerIndex; LastAttackerType = Main.npc[attackerIndex].type; }
			int done;
			_soaking = true; _contactStriking = true;
			PendingContactScale = IncomingSetScale(false);
			try { done = NPC.SimpleStrikeNPC(amount, 0, false, 0f, null, false, 0f, true); }
			finally { PendingContactScale = 1f; _contactStriking = false; _soaking = false; }
			AfterHit(done, attackerIndex);
			if (Main.dedServ || ally == null) return;
			Vector2 from = NPC.Center, to = ally.Center;
			for (int i = 0; i < LevyConstants.PaladinBeamDust; i++)
			{
				Dust dust = Main.dust[Dust.NewDust(Vector2.Lerp(from, to, i / (float)LevyConstants.PaladinBeamDust), 0, 0, DustID.GoldFlame, 0f, 0f, 100, default, 1.2f)];
				dust.noGravity = true; dust.velocity *= 0.2f;
			}
		}

		/// <summary>A Nebula booster passed on by a teammate within 700 px of the pickup (vanilla relays it to every teammate): the same level, timer and effect as one this soldier picked up.</summary>
		/// <summary>Harness / self-check read: the level (0..3) of a Nebula booster kind (0 life, 1 damage, 2 mana).</summary>
		internal int NebulaLevelOf(int kind) => _nebulaLevel[Math.Clamp(kind, 0, _nebulaLevel.Length - 1)];

		/// <summary>Harness / self-check read: the regeneration units the soldier's buffs gave on the last stat pass.</summary>
		internal int BuffLifeRegenUnits => _buffLifeRegen;

		internal void TeamNebulaBooster(int kind) { if (!LevyUtil.IsClient && IsAlive) { _nebulaTeam[Math.Clamp(kind, 0, 2)] = true; ApplyNebulaBooster(kind); } }

		/// <summary>The Paladin's share: this soldier takes <paramref name="amount"/> (through his own defense) for an ally, and is credited with nothing but the wound.</summary>
		private void TakeSoak(int amount, int attackerIndex, SoldierNPC ally)
		{
			if (amount <= 0 || !IsAlive || ImmuneTime > 0 || _soaking) return;
			LastAttackerIndex = ally.LastAttackerIndex; LastAttackerType = ally.LastAttackerType; LastAttackerName = ally.LastAttackerName; // the enemy that hit the ally is who hurt him
			int done;
			_soaking = true; _contactStriking = true;
			PendingContactScale = IncomingSetScale(false);
			try { done = NPC.SimpleStrikeNPC(amount, 0, false, 0f, null, false, 0f, true); }
			finally { PendingContactScale = 1f; _contactStriking = false; _soaking = false; }
			Common.Team.TeamPlayer.PaladinSoaks++; Common.Team.TeamPlayer.PaladinSoakDone += Math.Max(0, done);
			_soakAfter = true;
			try { AfterHit(done, attackerIndex); } finally { _soakAfter = false; }
			if (Main.dedServ) return;
			// a gold thread from the shield to the soldier it is covering
			Vector2 from = NPC.Center, to = ally.NPC.Center;
			for (int i = 0; i < LevyConstants.PaladinBeamDust; i++)
			{
				Dust dust = Main.dust[Dust.NewDust(Vector2.Lerp(from, to, i / (float)LevyConstants.PaladinBeamDust), 0, 0, DustID.GoldFlame, 0f, 0f, 100, default, 1.2f)];
				dust.noGravity = true; dust.velocity *= 0.2f;
			}
		}
	}

	/// <summary>Applies the contact-hit scale (<see cref="SoldierNPC.PendingContactScale"/>) to a soldier's strike: the one place the vanilla hurt-effect multipliers (Solar, Beetle, Paladin) join the defense formula.</summary>
	public sealed class SoldierSetHitScale : GlobalNPC
	{
		public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.type == ModContent.NPCType<SoldierNPC>();

		public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
		{
			if (npc.ModNPC is SoldierNPC s && s.PendingContactScale != 1f) modifiers.FinalDamage *= s.PendingContactScale;
		}
	}
}
