using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Link;
using Levy.Common.Targeting;
using Levy.Common.Globals;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// WALL OF FLESH BRIDGE (G12 and the Wall part of G1). Mirrors, for an agent body, what the Wall does to a player:
	///  - vanilla Player.WOFTongue (Player.cs): Horrified (buff 37, Player.gross) when below (maxTilesY-250)*16 and within 1920 px of the wall; tongued (buff 38) when Horrified and above the Underworld layer
	///    or more than 40 px behind the wall's centre; hurt (GetAttackDamage_ScaledByStrength(50)) inside the wall's x-range while Horrified; killed when tongued farther than 3000 px or the wall is outside the world edge.
	///    A dedicated server never runs WOFTongue (it is Main.myPlayer only), so <see cref="Tick"/> runs it for the bodies.
	///  - vanilla Player.Update tongued pull (11 px/tick, up to 22 in expert scaled by the wall's speed, toward wall centre + direction*200): <see cref="Pull"/> from the body's movement seam.
	///  - vanilla NPC.TargetClosest_WOF (Horrified players only, Manhattan distance minus Player.aggro): <see cref="TargetClosestWof"/> adds the Horrified bodies (distance minus the body's aggro) to the same contest.
	///  - Calamity WallOfFleshAI reads Main.player[NPC.target]: when a body wins the mouth, the body's dummy stands in slot 255 for the wall's AI (EnemyTargeting swap), so the 640 / 960 px slow-down and enrage
	///    distances, and the "target.gross" re-target check, measure the body. Mouth selection by the ordinary levy search is off while agent bodies exist (EnemyTargeting.Retarget / CompeteCore).
	///  - NPC.SpawnWOF (the Guide Voodoo Doll in lava) runs with the bodies' dummies in free player slots (ParityLend), so its player-avoidance and target index see the bodies.
	/// Inert when agent mode is off (nothing here is reached) or while no agent body is alive.
	/// </summary>
	public static class ParityWall
	{
		/// <summary>Ticks of immunity between two Wall hits on one body (a player's post-hit immune frames).</summary>
		public const int HurtGap = 40;
		private static readonly System.Collections.Generic.Dictionary<int, int> _lastHurt = new();
		public static long Hurts, Kills, Pulls, Picks;

		private static NPC Wall()
		{
			int w = Main.wofNPCIndex;
			return w >= 0 && w < Main.maxNPCs && Main.npc[w].active && Main.npc[w].type == NPCID.WallofFlesh ? Main.npc[w] : null;
		}

		/// <summary>The wall's mouth currently targets an agent body: ordinary targeting then lets the swap put that body's dummy in slot 255 for the wall's AI.</summary>
		public static bool MouthOnAgent(NPC npc)
		{
			if (!AgentParity.Active) return false;
			var data = LevyNpcData.Of(npc);
			var b = EnemyTargeting.LiveTarget(data.SoldierTarget);
			return b != null && AgentParity.IsAgent(b);
		}

		/// <summary>Called from SyncDummyTransform after the stat pass reset the dummy: re-apply Horrified / tongued.</summary>
		public static void Mark(SoldierNPC s)
		{
			var st = AgentParity.StateOf(s);
			s.Dummy.gross = st.Gross;
			s.Dummy.tongued = st.Tongued;
		}

		/// <summary>On_NPC.TargetClosest_WOF.</summary>
		public static void TargetClosestWof(On_NPC.orig_TargetClosest_WOF orig, NPC npc, bool faceTarget)
		{
			orig(npc, faceTarget);
			if (!AgentMode.On || npc.type != NPCID.WallofFlesh || !AgentParity.Active) return;
			float realBest = float.MaxValue;
			for (int i = 0; i < 255; i++)
			{
				Player p = Main.player[i];
				if (p == null || !p.active || p.dead || p.ghost || !p.gross || ParityLend.IsLentSlot(i)) continue;
				float d = Dist(npc, p.position.X + p.width / 2f, p.position.Y + p.height / 2f) - p.aggro;
				if (d < realBest) realBest = d;
			}
			SoldierNPC best = null; float bodyBest = float.MaxValue;
			foreach (var s in AgentParity.Bodies)
			{
				if (!AgentParity.StateOf(s).Gross) continue;
				var c = s.NPC.Center;
				float d = Dist(npc, c.X, c.Y) - s.Aggro;
				if (d < bodyBest) { bodyBest = d; best = s; }
			}
			var data = LevyNpcData.Of(npc);
			if (best == null || bodyBest >= realBest)
			{
				if (data.SoldierTarget >= 0)
				{
					EnemyTargeting.SetLock(npc, data, -1);
					if (EnemyTargeting.IsSwapped) EnemyTargeting.Unswap();
				}
				return;
			}
			Picks++;
			EnemyTargeting.SetLock(npc, data, best.NPC.whoAmI);
			npc.target = SoldierNPC.DummySlot;
			EnemyTargeting.Swap(best, SoldierNPC.DummySlot);
			var dm = best.Dummy;
			npc.targetRect = new Rectangle((int)dm.position.X, (int)dm.position.Y, dm.width, dm.height);
			if (faceTarget)
			{
				npc.direction = npc.targetRect.Center.X < npc.Center.X ? -1 : 1;
				npc.directionY = npc.targetRect.Center.Y < npc.Center.Y ? -1 : 1;
			}
		}

		/// <summary>A plain NPC.TargetClosest on the wall (Calamity's WallOfFleshAI calls it when the wall has no velocity yet) picks the nearest real player and would leave the mouth reading the commander for the rest of that AI call:
		/// while the mouth is locked on a Horrified body, hand the body's dummy back. Called from EnemyTargeting.CompeteCore for the wall.</summary>
		public static void KeepMouth(NPC npc)
		{
			var data = LevyNpcData.Of(npc);
			var b = EnemyTargeting.LiveTarget(data.SoldierTarget);
			if (b == null || !(b is SoldierNPC s) || !AgentParity.IsAgent(s) || !AgentParity.StateOf(s).Gross) return;
			npc.target = SoldierNPC.DummySlot;
			EnemyTargeting.Swap(b, SoldierNPC.DummySlot);
		}

		// vanilla's quirky operator precedence: x difference is (player centre - npc.position.X + npc.width / 2)
		private static float Dist(NPC n, float cx, float cy) => Math.Abs(cx - n.position.X + n.width / 2f) + Math.Abs(cy - n.position.Y + n.height / 2f);

		/// <summary>Player.WOFTongue for every agent body, once a tick (ModSystem.PostUpdateNPCs).</summary>
		public static void Tick()
		{
			NPC wall = Wall();
			var bodies = AgentParity.Bodies;
			if (wall == null)
			{
				foreach (var s in bodies) { var st = AgentParity.StateOf(s); st.Gross = st.Tongued = false; st.GrossTicks = st.TonguedTicks = 0; }
				return;
			}
			float num = wall.position.X + 40f;
			if (wall.direction > 0) num -= 96f;
			foreach (var s in bodies)
			{
				var st = AgentParity.StateOf(s);
				NPC b = s.NPC;
				float x = b.position.X, y = b.position.Y;
				if (st.GrossTicks > 0 && --st.GrossTicks == 0) st.Gross = false;
				if (st.TonguedTicks > 0 && --st.TonguedTicks == 0) st.Tongued = false;
				if (st.Gross && x + b.width > num && x < num + 140f)
				{
					uint now = Main.GameUpdateCount;
					if (!_lastHurt.TryGetValue(s.Record.Id, out int last) || (int)now - last >= HurtGap)
					{
						_lastHurt[s.Record.Id] = (int)now; Hurts++;
						b.SimpleStrikeNPC(wall.GetAttackDamage_ScaledByStrength(50f), wall.direction, false, 0f);
					}
				}
				if (!st.Gross && y > (Main.maxTilesY - 250) * 16 && x > num - 1920f && x < num + 1920f) { st.Gross = true; st.GrossTicks = 10; }
				if (st.Gross)
				{
					bool t = y < Main.UnderworldLayer * 16;
					float wc = wall.position.X + wall.width / 2f, bc = x + b.width / 2f;
					if (wall.direction < 0 ? bc > wc + 40f : bc < wc - 40f) t = true;
					if (t) { st.Tongued = true; st.TonguedTicks = 10; }
				}
				if (st.Tongued)
				{
					float dx = wall.position.X + wall.width / 2f - b.Center.X, dy = wall.position.Y + wall.height / 2f - b.Center.Y;
					bool dead = false;
					if (MathF.Sqrt(dx * dx + dy * dy) > 3000f) dead = true;
					else if (wall.position.X < 608f || wall.position.X > (Main.maxTilesX - 38) * 16) dead = true;
					if (dead) { Kills++; b.SimpleStrikeNPC(99999, 0, false, 0f); }
					else if (Main.expertMode)
					{
						// Player.UpdateLifeRegen: tongued && expertMode -> lifeRegen -= 100 (life counts 120 per point per tick: 0.833 a tick, 50 a second, ignoring defense)
						st.TongueDrain += 100f / 120f;
						int take = (int)st.TongueDrain;
						if (take > 0)
						{
							st.TongueDrain -= take; Drained += take;
							if (b.life <= take) b.SimpleStrikeNPC(99999, 0, false, 0f); else b.life -= take;
						}
					}
				}
				else st.TongueDrain = 0f;
			}
		}

		/// <summary>The tongue's pull (Player.Update, tongued branch). True: the body was moved this tick (the walk is skipped).</summary>
		public static bool Pull(SoldierNPC s)
		{
			if (!AgentMode.On || !AgentParity.IsAgent(s)) return false;
			var st = AgentParity.StateOf(s);
			if (!st.Tongued) return false;
			NPC wall = Wall();
			if (wall == null) { st.Tongued = false; return false; }
			NPC b = s.NPC;
			float tx = wall.Center.X + wall.direction * 200f, ty = wall.Center.Y;
			float dx = tx - b.Center.X, dy = ty - b.Center.Y, dist = MathF.Sqrt(dx * dx + dy * dy);
			float speed = 11f;
			if (Main.expertMode) speed = MathHelper.Lerp(11f, 22f, Math.Min(1f, wall.velocity.Length() / 5f));
			float k = 1f;
			if (dist > speed) k = speed / dist; else { st.Tongued = false; st.TonguedTicks = 0; }
			b.velocity = new Vector2(dx * k, dy * k);
			b.position += b.velocity;
			Pulls++;
			return true;
		}

		public static long Drained;
		internal static void Reset() { _lastHurt.Clear(); Hurts = Kills = Pulls = Picks = 0; Drained = 0; }
	}
}
