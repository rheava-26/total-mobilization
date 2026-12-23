using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Util;
using Levy.Common.Weapons;
using Levy.Content.NPCs;
using static Levy.Common.LevyConstants.Officer;

namespace Levy.Common.Officers
{
	/// <summary>
	/// THE SAPPER. The Demolitionist is a FRONTLINE officer that marches with the line and lobs arcing grenades at any enemy in reach, and on a
	/// cadence hurls a stick of dynamite at the nearest hostile for a heavy blast. The grenade is his <see cref="OfficerWeapon"/>; the dynamite is
	/// the kit's doing. Both blasts scale with the world's progress like a vanilla town NPC's shot.
	/// </summary>
	public static class DemolitionistOfficer
	{
		public static OfficerDef Create() => new OfficerDef
		{
			NpcType = NPCID.Demolitionist,
			Key = "Demolitionist",
			CostMult = DemolitionistCostMult,
			Aggro = DemolitionistAggro,
			Posture = OfficerPosture.Frontline,          // marches with the army and fights what comes in reach
			// The lobbed grenade: a slow arcing throw with a heavy gravity lead, so it falls onto a target in range.
			Weapon = new OfficerWeapon
			{
				Projectile = ProjectileID.Grenade,
				Speed = DemoGrenadeSpeed, GravityCorrection = DemoGrenadeGravityCorrection,
				Damage = DemoGrenadeDamage, Knockback = DemoGrenadeKnockback,
				Delay = 1, Cooldown = DemoGrenadeCooldown, RandomCooldown = DemoGrenadeRandomCooldown,
				WindUp = Math.Max(1, NPCID.Sets.AttackTime[NPCID.Demolitionist]),
				RangeTiles = DemoGrenadeRangeTiles,
			},
			Kit = new DemolitionistKit(),
		};
	}

	/// <summary>
	/// The Demolitionist's ability: every <see cref="LevyConstants.Officer.DemoDynamiteIntervalTicks"/> he lobs a stick of dynamite at the nearest
	/// hostile within <see cref="LevyConstants.Officer.DemoDynamiteRangeTiles"/> tiles for a heavy blast. The throw is gravity-led like his grenade
	/// and the damage scales with boss progress. Nothing within reach, no throw — the timer simply waits.
	/// </summary>
	public sealed class DemolitionistKit : OfficerKit
	{
		private sealed class State { public int Timer, SapperTimer; }

		public override object CreateState() => new State();

		// {0} seconds between dynamite throws
		public override object[] DescriptionArgs => new object[] { DemoDynamiteIntervalTicks / 60 };

		public override void Tick(OfficerContext ctx)
		{
			if (ctx.State is not State st) return;
			if (++st.SapperTimer >= DemoSapperCadenceTicks) { st.SapperTimer = 0; ArmSappers(ctx.Npc.Center); }
			if (ctx.Npc.ModNPC is SoldierNPC me && me.Record != null && me.Record.HoldFire) return; // hold fire: the dynamite waits too
			if (++st.Timer < DemoDynamiteIntervalTicks) return;
			st.Timer = 0;

			NPC demo = ctx.Npc;
			float reach = DemoDynamiteRangeTiles * LevyConstants.TilePx;
			NPC target = NearestInReach(demo.Center, reach);
			if (target == null) return;                        // nobody in blast range: hold the charge

			int dir = demo.spriteDirection == 0 ? 1 : demo.spriteDirection;
			float frac = MathHelper.Clamp(Vector2.Distance(demo.Center, target.Center) / reach, 0f, 1f);
			Vector2 aim = demo.DirectionTo(target.Center + new Vector2(0f, -DemoDynamiteGravityCorrection * frac));
			if (aim.HasNaNs()) aim = new Vector2(dir, -1f);
			aim *= DemoDynamiteSpeed;

			int dmg = (int)(DemoDynamiteDamage * OfficerBrain.TownDamageScale() * AttackDamageMult);
			if (Main.expertMode) dmg = (int)(dmg * Main.GameModeInfo.TownNPCDamageMultiplier);
			int idx = Projectile.NewProjectile(demo.GetSource_FromAI(), demo.Center.X + dir * 16f, demo.Center.Y - 2f,
				aim.X, aim.Y, ModContent.ProjectileType<global::Levy.Content.Projectiles.SapperCharge>(), Math.Max(1, dmg), DemoDynamiteKnockback, Main.myPlayer); // his own stick of dynamite: vanilla Dynamite breaks tiles and walls, the army never alters the world
			if (idx >= 0 && idx < Main.maxProjectiles) { Main.projectile[idx].npcProj = true; Main.projectile[idx].noDropItem = true; }

			demo.direction = target.Center.X < demo.Center.X ? -1 : 1; demo.spriteDirection = demo.direction;
		}

		/// <summary>
		/// THE SAPPERS. The soldiers near the Demolitionist are handed his grenades: up to <see cref="DemoSapperCount"/> fighting soldiers within <see cref="DemoSapperRadiusTiles"/> each lob one at the
		/// enemy they are fighting, on top of whatever they shoot. The grenade is the army's own (credited to the commander, amped by a mark, envenomed by a Witch Doctor like any army shot).
		/// </summary>
		public static int ArmSappers(Vector2 from)
		{
			float reach = DemoSapperRadiusTiles * LevyConstants.TilePx; reach *= reach;
			int thrown = 0;
			foreach (SoldierNPC s in RosterSystem.Instance.ActiveBodies())
			{
				if (thrown >= DemoSapperCount) break;
				if (s == null || !s.IsAlive || s.Record == null || s.Record.HoldFire || s.State != SoldierState.Engage) continue;
				if (s.TargetIndex < 0 || s.TargetIndex >= Main.maxNPCs || Vector2.DistanceSquared(from, s.NPC.Center) > reach) continue;
				NPC t = Main.npc[s.TargetIndex];
				if (!t.active || !LevyUtil.IsHostileTarget(t)) continue;
				float range = DemoGrenadeRangeTiles * LevyConstants.TilePx;
				float dist = Vector2.Distance(s.NPC.Center, t.Center);
				if (dist > range) continue;
				if (global::Levy.Common.Agents.Parity.PlayerRules.OfficerSkips(s)) continue; // (agent) a player throws only the grenades it carries (AGENTOFFICERS)
				Vector2 aim = s.NPC.DirectionTo(t.Center + new Vector2(0f, -DemoGrenadeGravityCorrection * MathHelper.Clamp(dist / range, 0f, 1f)));
				if (aim.HasNaNs()) continue;
				int dmg = (int)(DemoGrenadeDamage * OfficerBrain.TownDamageScale() * AttackDamageMult);
				if (Main.expertMode) dmg = (int)(dmg * Main.GameModeInfo.TownNPCDamageMultiplier);
				int idx = Projectile.NewProjectile(s.NPC.GetSource_FromAI(), s.NPC.Center.X, s.NPC.Center.Y - 4f, aim.X * DemoGrenadeSpeed, aim.Y * DemoGrenadeSpeed, ProjectileID.Grenade, Math.Max(1, dmg), DemoGrenadeKnockback, SoldierMinions.TrueMyPlayer);
				if (idx >= 0 && idx < Main.maxProjectiles) { Main.projectile[idx].npcProj = true; Main.projectile[idx].noDropItem = true; thrown++; }
			}
			return thrown;
		}

		/// <summary>The nearest hostile within <paramref name="reach"/> of <paramref name="from"/> (line of sight not required: a lobbed charge arcs over cover). Null when none is in range.</summary>
		private static NPC NearestInReach(Vector2 from, float reach)
		{
			NPC best = null; float bestD = reach;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || !LevyUtil.IsHostileTarget(n)) continue;
				float d = Vector2.Distance(from, n.Center);
				if (d < bestD) { bestD = d; best = n; }
			}
			return best;
		}
	}
}
