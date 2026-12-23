using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common;
using Levy.Common.Owner;
using Levy.Common.Util;
using Levy.Common.Weapons;

namespace Levy.Content.NPCs
{
	/// <summary>
	/// THE PLAYER'S HIT SEQUENCE on a levy's gear dummy. Every hostile hit on a levy (contact and projectile) is decided by the sequence a real player's hit goes through, then applied to the body:
	/// <list type="number">
	/// <item><c>PlayerLoader.ModifyHurt</c> on the dummy: <c>CombinedHooks.ModifyHitByNPC / ModifyHitByProjectile</c> (the attacker's own ModifyHitPlayer hooks, every ModPlayer's ModifyHitByNPC / ModifyHitByProjectile
	/// such as Calamity's Tarragon and Bloodflare DR, Adrenaline DR and parries, the projectile difficulty multiplier) and every ModPlayer's ModifyHurt (energy shields via the <c>ModifyHurtInfo</c> event);</item>
	/// <item>the defense formula with the dummy's defense and the per-mode effectiveness (<c>HurtModifiers.ToHurtInfo</c>), which also yields the knockback and the immunity slot;</item>
	/// <item>the dodges: <c>PlayerLoader.FreeDodge</c> and <c>ConsumableDodge</c> (Calamity's dodge family);</item>
	/// <item>after the strike lands: <c>CombinedHooks.OnHitByNPC / OnHitByProjectile</c> and <c>Projectile.StatusPlayer</c> on the dummy (boss debuffs, Calamity's defense-damage flag), the debuffs the dummy caught moved onto the body, the knockback.</item>
	/// </list>
	/// Endurance (the dummy's, as a body field) and the set shields (solar, beetle, paladin) stay in the NPC's own intake after the formula, exactly where Player.Hurt applies them.
	/// <c>LEVY_PLAYERHIT=0</c> restores the earlier intake (A/B for the lab and the world check); <c>LEVY_HITDEBUFFS=0</c>, <c>LEVY_KNOCKBACK=0</c> and <c>LEVY_DEFDAMAGE=0</c> switch their part off alone.
	/// </summary>
	public partial class SoldierNPC
	{
		internal static readonly bool PlayerHitOn = Environment.GetEnvironmentVariable("LEVY_PLAYERHIT") != "0";
		internal static readonly bool HitDebuffsOn = PlayerHitOn && Environment.GetEnvironmentVariable("LEVY_HITDEBUFFS") != "0";
		internal static readonly bool KnockbackOn = PlayerHitOn && Environment.GetEnvironmentVariable("LEVY_KNOCKBACK") != "0";
		internal static readonly bool DefDamageOn = PlayerHitOn && Environment.GetEnvironmentVariable("LEVY_DEFDAMAGE") != "0";

		/// <summary>The strike being applied was decided by the player sequence (defense already subtracted in it): the NPC intake adds no defense.</summary>
		internal bool PreResolved;
		internal static long SeqRuns, SeqDodges, SeqErrors, DebuffMoves;

		internal struct HitResult { public bool Ran, Dodged; public int Damage; public Player.HurtInfo Info; public int DummyImmune; }
		internal HitResult LastProjectileResult;
		private int _knockTicks;
		private bool _gearHurtRan, _defDamageLive;
		private static readonly bool CalamityLoaded = ModLoader.HasMod("CalamityMod");
		private static System.Reflection.PropertyInfo _cdd; private static bool _cddInit; private static ModPlayer _cpBase;
		/// <summary>The dummy's Player.Hurt can run (the hit's on-hook step): the gear frame is on, or Calamity's defense damage needs the hit replayed on the dummy.</summary>
		private bool HurtFrameOk => UpkeepActive || (DefDamageOn && CalamityLoaded && !OfficerMode && Record != null && Dummy != null && PipelineOk);
		/// <summary>Calamity's CurrentDefenseDamage on the dummy (0 without Calamity).</summary>
		internal int CalDefenseDamageNow()
		{
			if (!CalamityLoaded || Dummy == null) return 0;
			try
			{
				if (!_cddInit) { _cddInit = true; _cpBase = ModContent.Find<ModPlayer>("CalamityMod/CalamityPlayer"); _cdd = _cpBase?.GetType().GetProperty("CurrentDefenseDamage"); }
				if (_cdd == null) return 0;
				return (int)_cdd.GetValue(Dummy.GetModPlayer(_cpBase));
			}
			catch (Exception) { return 0; }
		}
		/// <summary>The projectile whose hit GearOnHurt is replaying on the dummy (so the on-hit hooks see a projectile, as for a player).</summary>
		internal Projectile HurtProjectile;
		/// <summary>The sequence's source damage for the hit GearOnHurt is replaying (Calamity's defense damage is the damage the defense mitigated: source minus final).</summary>
		internal int SeqSourceDamage;
		private readonly System.Collections.Generic.Dictionary<int, int> _buffSnap = new();

		/// <summary>The immunity slot a hostile projectile's hit takes on a player (Projectile.Damage): Moon Lord's and the Empress's use slot 1, a ModProjectile names its own.</summary>
		internal static int ProjectileSlot(Projectile p)
		{
			int slot = -1;
			switch (p.type)
			{
				case 452: case 454: case 455: case 462: case 871: case 872: case 873: case 874: case 919: case 923: case 924: slot = 1; break;
			}
			if (p.ModProjectile != null) slot = p.ModProjectile.CooldownSlot;
			return slot;
		}

		/// <summary>The defense the sequence uses: the dummy's live number while the gear frame runs (Calamity's defense damage moves it every hit), else the body's.</summary>
		private int HitDefense()
		{
			Player d = Dummy;
			int def = !Hostile && d != null && UpkeepActive ? Math.Max(0, (int)d.statDefense) : NPC.defense;
			return Math.Max(0, def - DotDefenseDown);
		}

		private struct Opened { public FrameSlot Fs; public object Thorium; public SoldierNPC Prev; public int Spawn; public int SavedWho; public Vector2 SavedCenter; }

		private Opened OpenDummy()
		{
			Player d = Dummy;
			var o = new Opened { SavedWho = d.whoAmI, SavedCenter = d.Center, Prev = GearUpkeep.Body, Spawn = GearUpkeep.Spawned.Count };
			GearUpkeep.Body = this;
			d.Center = NPC.Center;
			o.Fs = EnterFrameSlot();
			o.Thorium = OwnerPuppet.SwapThorium(d, true);
			return o;
		}

		private void CloseDummy(Opened o, bool adopt)
		{
			Player d = Dummy;
			ExitFrameSlot(o.Fs);
			d.whoAmI = o.SavedWho; d.Center = o.SavedCenter;
			OwnerPuppet.RestoreThorium(o.Thorium);
			GearUpkeep.Body = o.Prev;
			if (adopt) AdoptUpkeepSpawns(o.Spawn, false);
		}

		/// <summary>
		/// Steps 1 to 3 for one hit. <paramref name="baseDamage"/> is what the player path hands Player.Hurt (contact: DamageVar of the attacker's damage; projectile: DamageVar of the projectile's damage, doubled).
		/// Returns Ran false when the sequence is off or threw (the caller then uses the earlier intake).
		/// </summary>
		internal HitResult PlayerSequence(NPC a, Projectile p, int baseDamage, int dir, int cooldownSlot, PlayerDeathReason environment = null)
		{
			var r = new HitResult();
			Player d = Dummy;
			if (!PlayerHitOn || d == null || LevyUtil.IsClient || Record == null) return r;
			Opened o = default; bool opened = false;
			try
			{
				o = OpenDummy(); opened = true; _gearHurtRan = false;
				d.immune = false; d.immuneTime = 0; Array.Clear(d.hurtCooldowns);
				_buffSnap.Clear(); for (int i = 0; i < d.buffType.Length; i++) if (d.buffType[i] > 0) _buffSnap[d.buffType[i]] = d.buffTime[i];
				var reason = environment ?? (a != null ? PlayerDeathReason.ByNPC(a.whoAmI) : PlayerDeathReason.ByProjectile(-1, p.whoAmI)); // environment: a hit with no attacker (an agent body's lava, parity2)
				var hm = new Player.HurtModifiers { DamageSource = reason, CooldownCounter = cooldownSlot, Dodgeable = true, HitDirection = dir };
				using var gsDodge = new GodSlayerDodgeScope(this); // mid God Slayer dash the dummy reads as dashing, so Calamity's own dodge takes the hit (SoldierNPC.SetDash.cs)
				PlayerLoader.ModifyHurt(d, ref hm);
				if (p != null) hm.ArmorPenetration += p.ArmorPenetration;
				if (Endurance > 0f) hm.FinalDamage *= 1f - Endurance; // Player.Hurt's ApplyVanillaHurtEffectModifiers: endurance (Endurance potion, Worm Scarf, Brain of Confusion, Calamity's DR)
				var info = hm.ToHurtInfo(Math.Max(1, baseDamage), HitDefense(), LevyUtil.ModeDefenseEffectiveness(), 4.5f, d.noKnockback);
				r.Info = info; r.Damage = info.Damage; r.Ran = true; SeqRuns++;
				int playerDodge = 0; _dodgeFx = -1;
				if (info.Cancelled) r.Dodged = true;
				else if (info.Dodgeable && PlayerLoader.FreeDodge(d, in info)) r.Dodged = true;
				else if (info.Dodgeable && (playerDodge = PlayerDodge(d)) > 0) r.Dodged = true; // Player.Hurt: the Black Belt and the Brain of Confusion, after FreeDodge and before the consumable dodges (agent bodies: AGENTDODGE; every other levy: LEVYDODGE)
				else if (info.Dodgeable && PlayerLoader.ConsumableDodge(d, in info)) r.Dodged = true;
				if (r.Dodged)
				{
					SeqDodges++; r.DummyImmune = d.immuneTime;
					if (SeqDodges <= 5) Levy.Instance?.Logger.Info($"[PlayerHit] dodge #{SeqDodges}: cancelled={info.Cancelled} dodgeable={info.Dodgeable} from {(a != null ? a.TypeName : p?.Name)} base={baseDamage} dmg={info.Damage} dummyImmune={d.immuneTime} shadow={d.shadowDodge}");
					int t = playerDodge > 0 ? PlayerDodgeWindow(playerDodge) : ImmuneScaled(d.immuneTime);
					if (t > 0) { if (t > ImmuneTime) ImmuneTime = t; if (t > AllImmune) AllImmune = t; }
				}
				d.immune = false; d.immuneTime = 0; Array.Clear(d.hurtCooldowns);
			}
			catch (Exception e)
			{
				SeqErrors++; r.Ran = false;
				if (GearUpkeep.WarnOnce(e)) Levy.Instance?.Logger.Warn("Levy: the player hit sequence threw on a soldier dummy (once per kind): " + e);
			}
			finally { if (opened) CloseDummy(o, false); }
			if (_dodgeFx >= 0) { DodgeFx((byte)_dodgeFx); _dodgeFx = -1; } // the dodge's look, outside the frame (which forces Main.dedServ)
			return r;
		}

		/// <summary>
		/// LEVY_LEVYDODGE=0: an ordinary levy (not an agent body) has no Black Belt or Brain of Confusion dodge, and its Hallowed dodge's window stays 80 ticks with a Cross Necklace (Levy's rule before 12-23).
		/// On (Eve 12-23: "Dodge accessories should work for levies"): the dodges Player.Hurt rolls for a player with the same gear, with their cooldown, buff, effects and windows (see <see cref="PlayerDodge"/>).
		/// Agent bodies keep their own switch (LEVY_AGENTDODGE). The lab flips it at run time.
		/// </summary>
		internal static bool LevyDodgesOn = Environment.GetEnvironmentVariable("LEVY_LEVYDODGE") != "0";
		/// <summary>Player.Hurt's vanilla dodges apply to this body: an agent body by AGENTDODGE, any other friendly body (a Regular, militia) by LEVYDODGE. A hostile (Warbands) body is left as it was.</summary>
		internal bool VanillaDodgesOn => AgentBodyOn ? global::Levy.Common.Agents.Parity.PlayerRules.Dodges : LevyDodgesOn && !Hostile;
		/// <summary>The all-types window after a vanilla dodge: an agent body's goes through its immunity rule (AGENTIFRAMES); an ordinary levy takes the player's own 80 / 120 ticks, as its Hallowed dodge always has (Levy's 0.75 is for the window after a hit).</summary>
		private int PlayerDodgeWindow(int ticks) => AgentBodyOn ? ImmuneScaled(ticks) : ticks;
		/// <summary>Counters the labs read: Black Belt and Brain of Confusion dodges taken by ordinary levies, and Brain of Confusion confusions after a landed hit (every body).</summary>
		internal static long LevyBeltDodges, LevyBrainDodges, BrainConfusions;
		/// <summary>The dodge the last roll took (-1 none): its look is shown once the gear frame is closed.</summary>
		private int _dodgeFx = -1;

		/// <summary>Counters the parity2 lab reads: Black Belt and Brain of Confusion dodges taken by agent bodies.</summary>
		internal static long AgentBeltDodges, AgentBrainDodges;

		/// <summary>
		/// The two dodges Player.Hurt rolls itself (tML 2026.08 Player.Hurt, after PlayerLoader.FreeDodge and before ShadowDodge and ConsumableDodge), which a levy's hit sequence skipped: the Black Belt (and Master Ninja Gear,
		/// both set Player.blackBelt in UpdateEquips), 1 in 10 (Player.NinjaDodge), and the Brain of Confusion, 1 in 6 while its Cerebral Mindtrick cooldown (buff 321, 240 ticks: +10% crit and +10% summon damage in
		/// Player.UpdateBuffs) is not running (Player.BrainOfConfusionDodge). Both take the hit and give an all-types window of 80 ticks, 120 with a Cross Necklace or Star Veil (longInvince).
		/// Returns the window (0: no dodge). Agent bodies by AGENTDODGE, every other friendly body by LEVYDODGE (<see cref="VanillaDodgesOn"/>).
		/// </summary>
		private int PlayerDodge(Player d)
		{
			if (d == null || !VanillaDodgesOn) return 0;
			bool agent = AgentBodyOn;
			int window = d.longInvince ? 120 : 80;
			if (d.blackBelt && Main.rand.Next(10) == 0)
			{
				if (agent) { AgentBeltDodges++; global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTDODGE"); } else { LevyBeltDodges++; global::Levy.Common.Movement.SwitchHits.Hit("LEVYDODGE"); }
				_dodgeFx = DodgeFxNinja; return window;
			}
			if (d.brainOfConfusionItem != null && !d.brainOfConfusionItem.IsAir && Main.rand.Next(6) == 0 && !NPC.HasBuff(BuffID.BrainOfConfusionBuff))
			{
				NPC.buffImmune[BuffID.BrainOfConfusionBuff] = false; NPC.AddBuff(BuffID.BrainOfConfusionBuff, 240); StatsDirty = true;
				if (agent) { AgentBrainDodges++; global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTDODGE"); } else { LevyBrainDodges++; global::Levy.Common.Movement.SwitchHits.Hit("LEVYDODGE"); }
				_dodgeFx = DodgeFxBrain; return window;
			}
			return 0;
		}

		/// <summary>
		/// The same two rolls for a hit that does not go through the player's hit sequence (a fall, a tile hazard for an ordinary levy, a hostile levy's blade): Player.Update hands a player's fall damage and Player.ApplyTouchDamage
		/// a spike's to Player.Hurt with dodgeable left true, so the Black Belt and the Brain of Confusion dodge those too. True when the hit is dodged: the window is set and the look shown.
		/// </summary>
		internal bool TryPlayerDodgeRoll()
		{
			if (LevyUtil.IsClient || !IsAlive || Dummy == null || !VanillaDodgesOn) return false;
			_dodgeFx = -1;
			int w = PlayerDodge(Dummy);
			if (w <= 0) return false;
			int t = PlayerDodgeWindow(w);
			if (t > ImmuneTime) ImmuneTime = t; if (t > AllImmune) AllImmune = t;
			if (_dodgeFx >= 0) { DodgeFx((byte)_dodgeFx); _dodgeFx = -1; }
			NPC.netUpdate = true;
			return true;
		}

		// ------------------------------------------------------------------------------------------------------------
		// The Brain of Confusion's other half: Player.Hurt(HurtInfo) runs Player.OnHurt_Part3 on a landed hit, which confuses nearby enemies (a chance of (300 + 2 x damage) / 500 each, within a range that grows
		// with the damage) and floats the brain's illusion (projectile 565). A levy's dummy runs the real Player.Hurt only inside the gear frame (GearOnHurt); without it the same vanilla method is run here.
		// ------------------------------------------------------------------------------------------------------------
		private static System.Reflection.MethodInfo _onHurt3; private static bool _onHurt3Init;
		/// <summary>After a landed hit: the dummy's own Player.OnHurt_Part3 with the hit's damage, standing at the body, when the gear frame did not already run the whole Player.Hurt (<paramref name="frameRan"/>).</summary>
		private void BrainOnHurt(int damage, bool frameRan)
		{
			Player d = Dummy;
			if (frameRan || damage <= 0 || d == null || LevyUtil.IsClient || !IsAlive || !VanillaDodgesOn || d.brainOfConfusionItem == null || d.brainOfConfusionItem.IsAir) return;
			if (!_onHurt3Init) { _onHurt3Init = true; _onHurt3 = typeof(Player).GetMethod("OnHurt_Part3", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(Player.HurtInfo) }, null); }
			if (_onHurt3 == null) return;
			Opened o = default; bool opened = false;
			try
			{
				o = OpenDummy(); opened = true;
				var info = new Player.HurtInfo { Damage = damage, SourceDamage = damage, DamageSource = PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral(SoldierName)), CooldownCounter = -1, Dodgeable = false };
				long before = 0; for (int i = 0; i < Main.maxNPCs; i++) if (Main.npc[i].active && !Main.npc[i].friendly && Main.npc[i].HasBuff(BuffID.Confused)) before++;
				_onHurt3.Invoke(d, new object[] { info });
				long after = 0; for (int i = 0; i < Main.maxNPCs; i++) if (Main.npc[i].active && !Main.npc[i].friendly && Main.npc[i].HasBuff(BuffID.Confused)) after++;
				if (after > before) BrainConfusions += after - before;
				if (AgentBodyOn) global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTDODGE"); else global::Levy.Common.Movement.SwitchHits.Hit("LEVYDODGE");
			}
			catch (Exception e) { SeqErrors++; if (GearUpkeep.WarnOnce(e)) Levy.Instance?.Logger.Warn("Levy: the Brain of Confusion's hurt step threw on a soldier dummy (once per kind): " + e); }
			finally { if (opened) CloseDummy(o, true); }
		}

		// ------------------------------------------------------------------------------------------------------------
		// The dodges' look: Player.NinjaDodge's smoke (dust 31 and gores 61-63), Player.BrainOfConfusionDodge's illusion ring (brainOfConfusionDodgeAnimationCounter, drawn by LegacyPlayerRenderer.DrawPlayerFull for
		// its first 30 of 300 ticks). Played where the game is drawn: here in single player, on every client from the server.
		// ------------------------------------------------------------------------------------------------------------
		internal const int DodgeFxNinja = 0, DodgeFxBrain = 1;
		/// <summary>Game tick a Brain of Confusion dodge's illusion started on this client (0: none).</summary>
		private uint _brainFxAt;
		private void DodgeFx(byte kind)
		{
			if (Main.netMode == NetmodeID.Server)
			{
				ModPacket pk = global::Levy.Common.Net.LevyPackets.New(global::Levy.Common.Net.LevyPacket.DodgeFx);
				pk.Write((short)NPC.whoAmI); pk.Write(kind); pk.Send();
			}
			else if (!Main.dedServ) PlayDodgeFx(kind);
		}

		internal void PlayDodgeFx(byte kind)
		{
			try
			{
				if (kind == DodgeFxBrain) { _brainFxAt = Main.GameUpdateCount == 0 ? 1u : Main.GameUpdateCount; return; }
				if (kind != DodgeFxNinja || !LevyUtil.IsOnScreen(NPC.Hitbox)) return;
				Player d = Dummy;
				var shader = d != null ? Terraria.Graphics.Shaders.GameShaders.Armor.GetSecondaryShader(d.cWaist, d) : null;
				for (int i = 0; i < 100; i++)
				{
					int k = Dust.NewDust(NPC.position, NPC.width, NPC.height, 31, 0f, 0f, 100, default, 2f);
					Dust dust = Main.dust[k];
					dust.position.X += Main.rand.Next(-20, 21); dust.position.Y += Main.rand.Next(-20, 21);
					dust.velocity *= 0.4f; dust.scale *= 1f + Main.rand.Next(40) * 0.01f; dust.shader = shader;
					if (Main.rand.Next(2) == 0) { dust.scale *= 1f + Main.rand.Next(40) * 0.01f; dust.noGravity = true; }
				}
				Vector2 at = new Vector2(NPC.position.X + NPC.width / 2f - 24f, NPC.position.Y + NPC.height / 2f - 24f);
				Vector2[] vel = { Vector2.Zero, new Vector2(1.5f, 1.5f), new Vector2(-1.5f, 1.5f), new Vector2(1.5f, -1.5f), new Vector2(-1.5f, -1.5f) };
				foreach (var v0 in vel)
				{
					int g = Gore.NewGore(NPC.GetSource_FromThis(), at, default, Main.rand.Next(61, 64));
					Gore gore = Main.gore[g]; gore.scale = 1.5f;
					gore.velocity = new Vector2(v0.X + Main.rand.Next(-50, 51) * 0.01f * (v0.X < 0f ? -1f : 1f), v0.Y + Main.rand.Next(-50, 51) * 0.01f * (v0.Y < 0f ? -1f : 1f)) * 0.4f;
				}
			}
			catch (Exception) { }
		}

		/// <summary>The Brain of Confusion's illusion ring around the body (LegacyPlayerRenderer.DrawPlayerFull: six copies at 60° steps, a radius from 2 to 120 px and the opacity rising over the counter's first 30 ticks). Inside the Immediate batch, before the body.</summary>
		private void DrawBrainFx(Vector2 pos)
		{
			if (_brainFxAt == 0 || Dummy == null) return;
			uint age = Main.GameUpdateCount - _brainFxAt;
			if (age > 30u) { _brainFxAt = 0; return; }
			float lerp = Utils.GetLerpValue(300f, 270f, 300f - age);
			float radius = MathHelper.Lerp(2f, 120f, lerp);
			Player p = Dummy;
			try
			{
				for (float a = 0f; a < MathHelper.TwoPi; a += MathHelper.Pi / 3f)
				{
					Vector2 at = pos + new Vector2(0f, radius).RotatedBy(MathHelper.TwoPi * lerp * 0.5f + a);
					Main.PlayerRenderer.DrawPlayer(Main.Camera, p, at, p.fullRotation, p.fullRotationOrigin, lerp);
				}
			}
			catch (Exception) { _brainFxAt = 0; }
		}

		/// <summary>Lab (lab_p2_levy_dodge): the Hallowed dodge made ready (as a hit on an enemy readies it), its cooldown cleared.</summary>
		internal void LabHolyReady() { _holyDodgeCooldown = 0; _holyDodgeReady = LevyConstants.HallowedReadyTicks; }
		/// <summary>Lab: the Brain of Confusion's hurt step for a landed hit of this much damage, as AfterHit runs it without the gear frame.</summary>
		internal void LabBrainOnHurt(int damage) => BrainOnHurt(damage, false);

		internal static void OnDodgeFxPacket(System.IO.BinaryReader r, int from)
		{
			short idx = r.ReadInt16(); byte kind = r.ReadByte();
			if (Main.netMode != NetmodeID.MultiplayerClient || idx < 0 || idx >= Main.maxNPCs || !Main.npc[idx].active || Main.npc[idx].ModNPC is not SoldierNPC s) return;
			s.PlayDodgeFx(kind);
		}

		/// <summary>Step 4: the hit landed. The attacker's on-hit hooks run on the dummy, the debuffs it caught move onto the body, the knockback is taken.</summary>
		internal void PlayerOnHit(NPC a, Projectile p, in HitResult res, int dir)
		{
			Player d = Dummy;
			if (!res.Ran || res.Dodged || d == null || LevyUtil.IsClient || !IsAlive) return;
			if (HitDebuffsOn)
			{
				Opened o = default; bool opened = false;
				try
				{
					o = OpenDummy(); opened = true;
					var info = res.Info;
					if (!_gearHurtRan) { if (a != null) CombinedHooks.OnHitByNPC(d, a, in info); else if (p != null) CombinedHooks.OnHitByProjectile(d, p, in info); } // the gear frame's Player.Hurt already ran them
					if (a != null) d.StatusFromNPC(a); else if (p != null) p.StatusPlayer(DummySlot);
					for (int i = 0; i < d.buffType.Length; i++)
					{
						int type = d.buffType[i], time = d.buffTime[i];
						if (type <= 0 || !Main.debuff[type]) continue;
						if (_buffSnap.TryGetValue(type, out int t0) && t0 >= time) continue;
						NPC.buffImmune[type] = d.buffImmune[type]; // the dummy's own gear immunity decides, as for a player
						NPC.AddBuff(type, time);
						d.DelBuff(i); i--; DebuffMoves++;
					}
				}
				catch (Exception e) { SeqErrors++; if (GearUpkeep.WarnOnce(e)) Levy.Instance?.Logger.Warn("Levy: the on-hit hooks threw on a soldier dummy (once per kind): " + e); }
				finally { if (opened) CloseDummy(o, true); }
			}
			if (KnockbackOn && res.Info.Knockback != 0f && dir != 0 && !OfficerMode)
			{
				NPC.velocity.X = res.Info.Knockback * dir;
				NPC.velocity.Y = res.Info.Knockback * -7f / 9f;
				_knockTicks = 12; NPC.netUpdate = true;
			}
		}

		/// <summary>The body is in a knockback: its steering waits (a few ticks) so the player's push is not cancelled the same tick.</summary>
		private bool Knock_Hold()
		{
			if (_knockTicks <= 0) return false;
			_knockTicks--;
			if (!IsAlive || NPC.wet || NPC.lavaWet) { _knockTicks = 0; return false; }
			if (_knockTicks < 9 && NPC.collideY && NPC.velocity.Y >= 0f) { _knockTicks = 0; return false; }
			OvMove(global::Levy.Common.Agents.Body.AgentOverlap.CKnock); // (agent) the census (lab only)
			return true;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Damage over time by the player's rules
		// ------------------------------------------------------------------------------------------------------------
		private static Player _dotScratch;
		private int _dotCount;
		/// <summary>Defense the body's debuffs take away (Ichor, Broken Armor ...), read from the game's own buff update on a scratch player.</summary>
		internal int DotDefenseDown;
		internal static long DotTicks, DotDamage;

		/// <summary>
		/// Base-game buffs the game flags as debuffs only so they cannot be clicked off, that never take life or defense: the station and candle buffs (Happy! from a Sunflower, Cozy Fire, Heart Lamp, Star in a Bottle,
		/// the Peace, Water and Shadow Candles, a monster banner) and the two sickness timers. A levy standing at the army's stations carries Happy! and Cozy Fire for good, and each of them made the step below run a
		/// whole player's ResetEffects, buff and regeneration pass on the scratch player every tick for every levy (lagsweep 11-17: 6.6 us a levy a tick on a plain load, 39 to 56 us with Calamity, about 2 ms a tick for
		/// 40 levies) to take nothing. With only these on the body the step is the no-debuff case. A modded debuff, or any other base-game one, still runs it. LEVY_DOTHARMLESS=0 runs it for these too (A/B).
		/// The world check runs the full step with these buffs and asserts it takes no life and no defense, with and without Calamity.
		/// </summary>
		internal static bool HarmlessSkipOn = Environment.GetEnvironmentVariable("LEVY_DOTHARMLESS") != "0";
		internal static readonly int[] HarmlessDebuffs = { BuffID.Sunflower, BuffID.Campfire, BuffID.HeartLamp, BuffID.StarInBottle, BuffID.PeaceCandle, BuffID.WaterCandle, BuffID.ShadowCandle, BuffID.MonsterBanner, BuffID.PotionSickness, BuffID.ManaSickness, BuffID.BrainOfConfusionBuff };
		internal static bool IsHarmlessDebuff(int type) => Array.IndexOf(HarmlessDebuffs, type) >= 0;

		/// <summary>
		/// The debuffs on the body, run through the game's own player rules: a scratch Player holds the same debuffs, UpdateBuffs and UpdateLifeRegen run on it (vanilla's switch and every ModBuff / ModPlayer
		/// life-regen hook, Calamity's included) and the life it loses is the body's loss, one point per 120 units of negative regeneration as for a player. The NPC's own damage over time is switched
		/// off for a levy (<see cref="LevyDotSystem"/>), whose numbers differ per mod.
		/// </summary>
		internal void DebuffDot()
		{
			if (!HitDebuffsOn || LevyUtil.IsClient || !IsAlive) return;
			bool any = false;
			for (int i = 0; i < NPC.maxBuffs; i++) { int b = NPC.buffType[i]; if (b > 0 && NPC.buffTime[i] > 0 && Main.debuff[b] && !(HarmlessSkipOn && IsHarmlessDebuff(b))) { any = true; break; } }
			if (!any) { _dotCount = 0; DotDefenseDown = 0; return; }
			Player s = _dotScratch ??= new Player { whoAmI = Main.maxPlayers, active = true, width = 20, height = 42 };
			_scratchReason = null;
			bool gate = SaveGate.Enter(); // tML's character save runs on its own thread: it may not start while Main.myPlayer is lent (SaveGate)
			Player prev = Main.player[Main.maxPlayers]; int prevMy = Main.myPlayer;
			try
			{
				Main.player[Main.maxPlayers] = s; Main.myPlayer = Main.maxPlayers; // a player's own rules run for the local player
				s.ResetEffects();
				Array.Clear(s.buffType); Array.Clear(s.buffTime);
				int k = 0;
				for (int i = 0; i < NPC.maxBuffs && k < s.buffType.Length; i++) if (NPC.buffType[i] > 0 && NPC.buffTime[i] > 0 && Main.debuff[NPC.buffType[i]]) { s.buffType[k] = NPC.buffType[i]; s.buffTime[k] = NPC.buffTime[i]; k++; }
				s.statLifeMax = s.statLifeMax2 = Math.Max(1, NPC.lifeMax); s.statLife = Math.Clamp(NPC.life, 1, s.statLifeMax2); int life0 = s.statLife; s.dead = false; s.lifeRegenCount = _dotCount; s.lifeRegenTime = 0f;
				s.position = NPC.position; s.width = NPC.width; s.height = NPC.height;
				s.UpdateBuffs(Main.maxPlayers);
				s.UpdateLifeRegen();
				int loss = Math.Max(0, life0 - s.statLife); _dotCount = s.lifeRegenCount; DotDefenseDown = s.statDefense.Negative; DotTicks++;
				if (loss > 0)
				{
					DotDamage += loss;
					NPC.life -= loss; NPC.netUpdate = true;
					if (Record != null) Record.CurrentHp = Math.Max(0, NPC.life);
					if (NPC.life <= 0) { NPC.life = 0; DiedOfDot = true; NPC.checkDead(); }
				}
			}
			catch (Exception e) { SeqErrors++; if (GearUpkeep.WarnOnce(e)) Levy.Instance?.Logger.Warn("Levy: the damage-over-time step threw on a soldier (once per kind): " + e); }
			finally { Main.player[Main.maxPlayers] = prev; Main.myPlayer = prevMy; SaveGate.Exit(gate); }
		}
	}

	/// <summary>Registers the dodge-look packet (SoldierNPC.DodgeFx).</summary>
	public sealed class DodgeFxNet : ModSystem
	{
		public override void Load() => global::Levy.Common.Net.LevyPackets.Register(global::Levy.Common.Net.LevyPacket.DodgeFx, SoldierNPC.OnDodgeFxPacket);
	}

	/// <summary>Switches the NPC's own buff damage over time off for a levy body (vanilla NPC.UpdateNPC_BuffApplyDOTs): the player-rule step in SoldierNPC.DebuffDot replaces it.</summary>
	public sealed class LevyDotSystem : ModSystem
	{
		private delegate void Orig(NPC self);
		public override void Load()
		{
			if (!SoldierNPC.HitDebuffsOn) return;
			try
			{
				var m = typeof(NPC).GetMethod("UpdateNPC_BuffApplyDOTs", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
				if (m == null) { Mod.Logger.Warn("Levy: NPC.UpdateNPC_BuffApplyDOTs not found; a levy's debuff damage stays the NPC's"); return; }
				MonoModHooks.Add(m, (Action<Orig, NPC>)Detour);
			}
			catch (Exception e) { Mod.Logger.Warn("Levy: damage-over-time hook failed: " + e.Message); }
		}
		private static void Detour(Orig orig, NPC self) { _hl_Detour_1++; if (self.ModNPC is SoldierNPC) return; orig(self); } private static int _hl_Detour_1;
	}
}
