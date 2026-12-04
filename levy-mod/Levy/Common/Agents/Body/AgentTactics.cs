using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Soldiers;
using Levy.Common.Targeting;
using Levy.Common.Util;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// COMBAT TACTICS as body capabilities. The fields live on <see cref="SoldierRecord"/> (TacKeepTiles, TacKiteDir, TacFocusNpc, TacFocusType) and the combat brain reads them (SoldierNPC.StandoffOf / AwayDir,
	/// SoldierTargeting.FocusTargetFor); where they are unset the brain runs the code it always ran. The setters here act at once and need no free hands, so they work while another action runs.
	/// </summary>
	public static class AgentTactics
	{
		/// <summary>The enemy this levy was told to prefer, if it is alive, a legal target and within reach x FocusRangeMult; -1 otherwise.</summary>
		public static int FocusFor(SoldierNPC s, float rangeTiles)
		{
			var r = s.Record; if (r == null) return -1;
			Vector2 c = s.NPC.Center;
			if (r.TacFocusNpc >= 0)
			{
				int i = r.TacFocusNpc;
				if (i >= Main.maxNPCs || !Main.npc[i].active || Main.npc[i].life <= 0) r.TacFocusNpc = -1; // gone: the focus lapses
				else
				{
					NPC n = Main.npc[i];
					if (!SoldierTargeting.IsNeverTarget(n) && LevyUtil.IsHostileTarget(n) && LevyUtil.WithinTiles(c, n.Center, rangeTiles * s.BossRangeMult(n) * LevyConstants.FocusRangeMult)) return i;
				}
			}
			if (r.TacFocusType != 0)
			{
				int best = -1; float bd = float.MaxValue;
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC n = Main.npc[i];
					if (!n.active || n.type != r.TacFocusType || n.life <= 0) continue;
					float d = Vector2.DistanceSquared(c, n.Center);
					if (d >= bd || SoldierTargeting.IsNeverTarget(n) || !LevyUtil.IsHostileTarget(n)) continue;
					if (!LevyUtil.WithinTiles(c, n.Center, rangeTiles * s.BossRangeMult(n) * LevyConstants.FocusRangeMult)) continue;
					bd = d; best = i;
				}
				return best;
			}
			return -1;
		}

		/// <summary>Names for the range word the link takes (close, mid, far) in tiles; a number is taken as tiles.</summary>
		public static bool TryRange(string word, out float tiles)
		{
			tiles = 0f; word = (word ?? "").Trim().ToLowerInvariant();
			switch (word) { case "close": tiles = 6f; return true; case "mid": case "medium": tiles = 16f; return true; case "far": tiles = 30f; return true; case "default": case "auto": case "none": tiles = 0f; return true; }
			return float.TryParse(word, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out tiles) && tiles >= 0f;
		}
	}

	/// <summary>
	/// FUSE-LEAD AIM (G13). A slow-fuse explosive (Dynamite, bombs, grenades, sticky and bouncy ones) goes off a fixed time after the throw whether or not it hit anything, so thrown at a moving enemy it
	/// has to be put where the enemy WILL BE then. The projectile's own fuse (its sample's timeLeft), launch speed (the item's shootSpeed), the straight start of its flight and its gravity
	/// (aiStyle Explosive: 0.2 a tick after a few ticks) are simulated; the cursor is set to the launch direction whose flight passes closest to the enemy's predicted place at the fuse's end.
	/// </summary>
	public static class FuseLead
	{
		public static long Leads;
		/// <summary>Lab switch: with true the throw goes at the target's current place (to measure what the lead adds).</summary>
		public static bool Off;

		public static bool IsFused(Item it)
		{
			if (it == null || it.IsAir || it.shoot <= ProjectileID.None || !it.consumable || it.damage <= 0) return false;
			Projectile p = ContentSamples.ProjectilesByType.TryGetValue(it.shoot, out var s) ? s : null;
			return p != null && (p.aiStyle == ProjAIStyleID.Explosive || ProjectileID.Sets.Explosive[p.type]);
		}

		/// <summary>Fuse length in ticks of the projectile an item throws.</summary>
		public static int FuseTicks(Item it) => ContentSamples.ProjectilesByType.TryGetValue(it.shoot, out var s) ? Math.Min(180, s.timeLeft) : 180; // the sample's timeLeft is the 3600 every projectile starts with; the thrown ones blow after about 180 ticks (a Grenade measured 179)

		/// <summary>One simulated flight from the muzzle: the position after <paramref name="ticks"/> ticks for a launch direction (angle, radians).</summary>
		public static Vector2 Fly(Vector2 from, float angle, float speed, int ticks, int straight, float gravity = 0.2f)
		{
			Vector2 v = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * speed, p = from;
			for (int t = 1; t <= ticks; t++) { p += v; if (t > straight) { v.Y += gravity; } }
			return p;
		}

		/// <summary>The cursor point (world px) to throw <paramref name="it"/> at, so that its blast at the end of the fuse is on the target's predicted place. <paramref name="note"/> says what was done.</summary>
		public static Vector2 Aim(Vector2 from, Item it, NPC target, out string note)
		{
			int fuse = FuseTicks(it); float speed = Math.Max(1f, it.shootSpeed);
			int straight = it.shoot == ProjectileID.Grenade || it.shoot == ProjectileID.StickyGrenade || it.shoot == ProjectileID.BouncyGrenade ? 10 : 5;
			Vector2 v = target.velocity; if (target.noGravity == false && Math.Abs(v.Y) > 0.01f) v.Y = 0f; // a walker's fall is not led
			Vector2 want = target.Center + v * fuse;
			// where the target's feet will be: a walker stays on the floor row it is on now
			if (!target.noGravity) want.Y = target.Center.Y;
			float dir = Math.Sign(want.X - from.X); if (dir == 0) dir = 1f;
			float bestErr = float.MaxValue, bestAng = 0f; int bestT = fuse;
			for (int a = -85; a <= 85; a += 1)
			{
				// from the horizontal toward up and down, in the throw's direction
				float ang = dir > 0 ? (float)(a * Math.PI / 180.0) : (float)(Math.PI - a * Math.PI / 180.0);
				Vector2 v0 = new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * speed, p = from, vel = v0;
				for (int t = 1; t <= fuse; t++)
				{
					p += vel; if (t > straight) vel.Y += 0.2f;
					float e = Vector2.Distance(p, want);
					// a blast on the target's side of the floor: stop the flight where it reaches the target's level, falling
					if (e < bestErr) { bestErr = e; bestAng = ang; bestT = t; }
					if (p.Y > want.Y + 48f && vel.Y > 0f) break;
				}
			}
			Leads++;
			float tiles = bestErr / 16f;
			Vector2 aim = from + new Vector2((float)Math.Cos(bestAng), (float)Math.Sin(bestAng)) * 160f;
			note = tiles > 4f ? $"fuse {fuse / 60f:0.0} s: the target will be at ({(int)(want.X / 16)},{(int)(want.Y / 16)}) when it blows, out of a throw's reach: aimed to land as near as the throw gets ({tiles:0.0} tiles short)" : $"fuse {fuse / 60f:0.0} s: aimed at ({(int)(want.X / 16)},{(int)(want.Y / 16)}), where the target will be, {tiles:0.0} tiles error (flight {bestT / 60f:0.0} s)";
			return aim;
		}
	}
}
