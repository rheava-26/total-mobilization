using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	/// <summary>
	/// G17 MOVEMENT: an agent body next to a real stand-in Player (a Player in an unused slot, wearing nothing, updated by its own Player.Update every tick on the same floor), tick by tick.
	/// Run: goes after a goal 100 tiles away (top speed, ticks to 90% of it, distance in the first 60 and 120 ticks) and after one 5 tiles away (ticks to arrive). Jump: the body's biggest jump against a held jump (rise in px, air ticks).
	/// Fall: dropped from 45 tiles up (ticks to land, terminal speed). Every number is OBSERVED (both sides are run, none is read off the source).
	/// </summary>
	public partial class ParityBodyLab
	{
		private const int StandSlot = 7;
		private sealed class Trace { public List<float> X = new(), Y = new(), Vx = new(), Vy = new(); public float Top; public int T90; public float D60, D120; public int Air; public float Rise, Vmax; public int Ticks; public int LifeLost; }

		private static Player MakeStand(Vector2 feet)
		{
			var p = new Player(); p.name = "Stand-in"; p.whoAmI = StandSlot; p.active = true; p.dead = false;
			Main.player[StandSlot] = p;
			p.statLifeMax = p.statLifeMax2 = 500; p.statLife = 500; p.statManaMax = p.statManaMax2 = 20;
			p.direction = 1; p.position = new Vector2(feet.X - p.width / 2f, feet.Y - p.height); p.velocity = Vector2.Zero;
			return p;
		}
		private static void DropStand(Player p) { if (p != null) p.active = false; Main.player[StandSlot] = new Player(); }
		private static float BodyX(NPC n) => n.Center.X;

		private static void Digest(Trace t, float x0)
		{
			t.Top = t.Vx.Count == 0 ? 0 : t.Vx.Max(v => Math.Abs(v));
			t.T90 = -1; for (int i = 0; i < t.Vx.Count; i++) if (Math.Abs(t.Vx[i]) >= 0.9f * t.Top) { t.T90 = i + 1; break; }
			t.D60 = t.X.Count >= 60 ? t.X[59] - x0 : float.NaN; t.D120 = t.X.Count >= 120 ? t.X[119] - x0 : float.NaN;
		}

		private static Trace BodyRun(IAgentBody a, SoldierNPC n, int tiles, int ticks)
		{
			var t = new Trace(); NPC npc = n.NPC;
			Unpin(npc); npc.velocity = Vector2.Zero; npc.Bottom = Feet(X0 - 20); n.AgentTeleport(Feet(X0 - 20)); Step(30);
			float x0 = BodyX(npc);
			var r = a.GoTo(new Point((int)(x0 / 16f) + tiles, Y0 - 1), true);
			if (!r.Ok) { Note("G17 body GoTo refused: " + R(r)); return t; }
			for (int i = 0; i < ticks; i++) { Step(1); t.X.Add(BodyX(npc)); t.Vx.Add(npc.velocity.X); if (!a.IsBusy && i > 5) { t.Ticks = i + 1; break; } }
			if (t.Ticks == 0) t.Ticks = ticks;
			if (a.IsBusy) a.Cancel();
			Digest(t, x0); return t;
		}

		private static Trace StandRun(int tiles, int ticks, bool stopAtGoal)
		{
			var t = new Trace(); var p = MakeStand(Feet(X0 - 20)); float x0 = p.Center.X, goal = x0 + tiles * 16f;
			try
			{
				p.controlRight = true;
				for (int i = 0; i < ticks; i++)
				{
					p.Update(StandSlot); t.X.Add(p.Center.X); t.Vx.Add(p.velocity.X);
					if (stopAtGoal && p.Center.X >= goal) { t.Ticks = i + 1; break; }
				}
				if (t.Ticks == 0) t.Ticks = ticks;
			}
			finally { DropStand(p); }
			Digest(t, x0); return t;
		}

		private static float GroundY => Y0 * 16f;

		private static Trace BodyJump(SoldierNPC n)
		{
			var t = new Trace(); NPC npc = n.NPC;
			npc.velocity = Vector2.Zero; Step(20);
			int tiles = n.Abilities.JumpTiles;
			var tj = typeof(SoldierNPC).GetMethod("TryJump", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			bool ok = (bool)tj.Invoke(n, new object[] { tiles });
			if (!ok) { Note("G17 the body would not jump"); return t; }
			float y0 = npc.Bottom.Y; float top = y0; int air = 0;
			for (int i = 0; i < 200; i++)
			{
				Step(1); top = Math.Min(top, npc.Bottom.Y); air++;
				if (i > 3 && npc.velocity.Y == 0f && Math.Abs(npc.Bottom.Y - y0) < 1.5f) break;
			}
			t.Rise = y0 - top; t.Air = air; t.Ticks = tiles; return t;
		}

		private static Trace StandJump(int holdTicks)
		{
			var t = new Trace(); var p = MakeStand(Feet(X0 - 20));
			try
			{
				for (int i = 0; i < 6; i++) p.Update(StandSlot); // settle on the floor, jump key up
				float y0 = p.Bottom.Y, top = y0; int air = 0;
				for (int i = 0; i < 200; i++)
				{
					p.controlJump = i < holdTicks; p.Update(StandSlot); top = Math.Min(top, p.Bottom.Y); air++;
					if (i > 3 && p.velocity.Y == 0f && Math.Abs(p.Bottom.Y - y0) < 1.5f) break;
				}
				t.Rise = y0 - top; t.Air = air;
			}
			finally { DropStand(p); }
			return t;
		}

		private static Trace BodyFall(SoldierNPC n, int tilesUp)
		{
			var t = new Trace(); NPC npc = n.NPC;
			int px = X0 - 20, py = Y0 - tilesUp;
			for (int x = px - 2; x <= px + 2; x++) SetTile(x, py, TileID.GrayBrick); // a ledge: the body is put on it, stands until a teleport's grace is over, and the ledge is taken away
			n.AgentTeleport(new Vector2(px * 16 + 8, py * 16)); Step(90);
			for (int x = px - 2; x <= px + 2; x++) { Main.tile[x, py].ClearEverything(); WorldGen.SquareTileFrame(x, py, true); }
			int life0 = npc.life; int hits0 = n.FallHits, dmg0 = n.FallDamageTotal; int i;
			for (i = 0; i < 400; i++)
			{
				Step(1); t.Vmax = Math.Max(t.Vmax, npc.velocity.Y);
				if (i > 3 && npc.velocity.Y == 0f && Math.Abs(npc.Bottom.Y - GroundY) < 1.5f) break;
			}
			t.Ticks = i + 1; t.LifeLost = n.FallDamageTotal - dmg0; Note($"G17 body fall: FallHits +{n.FallHits - hits0}, FallDamageTotal +{n.FallDamageTotal - dmg0}, life {life0}->{npc.life}, fall damage on: {SoldierNPC.FallDamageEnabled}"); return t;
		}

		private static Trace StandFall(int tilesUp)
		{
			var t = new Trace(); var p = MakeStand(new Vector2(Feet(X0 - 20).X, GroundY - tilesUp * 16f));
			try
			{
				int life0 = p.statLife; int i;
				for (i = 0; i < 400; i++)
				{
					p.Update(StandSlot); t.Vmax = Math.Max(t.Vmax, p.velocity.Y);
					if (i > 3 && p.velocity.Y == 0f && Math.Abs(p.Bottom.Y - GroundY) < 1.5f) break;
				}
				t.Ticks = i + 1; t.LifeLost = life0 - p.statLife;
			}
			finally { DropStand(p); }
			return t;
		}

		private static string Fmt(float v) => float.IsNaN(v) ? "-" : v.ToString("0.0");

		private static void G17Move(IAgentBody a, SoldierRecord rec, SoldierNPC n, bool cal)
		{
			string cfg = cal ? "Calamity" : "vanilla"; string tag = $"G17 movement ({cfg})";
			Unpin(n.NPC); n.NPC.velocity = Vector2.Zero;
			Step(30);
			var ab = n.Abilities;
			Note($"{tag}: body abilities: top run {ab.MaxRunSpeed:0.###} px/tick (ground {ab.GroundRun:0.###}, sprint {ab.SprintRun:0.###}), run accel {ab.RunAcceleration:0.####}, jump {ab.JumpTiles} tiles, NPC gravity {n.NPC.gravity:0.###}");
			var sp = new Player(); sp.name = "ref"; sp.ResetEffects();
			Note($"{tag}: stand-in Player fresh: maxRunSpeed {sp.maxRunSpeed:0.###}, runAcceleration {sp.runAcceleration:0.####}, moveSpeed {sp.moveSpeed:0.###}, jumpSpeed {Player.jumpSpeed:0.###}, jumpHeight {Player.jumpHeight}, gravity {Player.defaultGravity:0.###}, maxFallSpeed {sp.maxFallSpeed:0.###}");

			// ---- run (100 tiles away: the run itself) ----
			var br = BodyRun(a, n, 100, 150); var pr = StandRun(100, 150, false);
			Note($"{tag} RUN 100 tiles | body top {br.Top:0.00} px/tick, 90% at tick {br.T90}, {Fmt(br.D60)} px in 60 ticks, {Fmt(br.D120)} in 120 | stand-in top {pr.Top:0.00}, 90% at tick {pr.T90}, {Fmt(pr.D60)} px in 60, {Fmt(pr.D120)} in 120");
			n.AgentTeleport(Feet(X0 - 20)); Step(30);
			// ---- a short hop of 5 tiles ----
			var bs = BodyRun(a, n, 5, 200); var ps = StandRun(5, 200, true);
			Note($"{tag} RUN 5 tiles | body arrives in {bs.Ticks} ticks (top {bs.Top:0.00}) | stand-in covers 5 tiles in {ps.Ticks} ticks (top {ps.Top:0.00})");
			// ---- jump ----
			n.AgentTeleport(Feet(X0 - 20)); Step(30); var bj = BodyJump(n); var pj = StandJump(40);
			Note($"{tag} JUMP | body (best jump, {bj.Ticks} tiles of reach): rise {bj.Rise:0.0} px = {bj.Rise / 16f:0.00} tiles, {bj.Air} ticks in the air | stand-in (held jump): rise {pj.Rise:0.0} px = {pj.Rise / 16f:0.00} tiles, {pj.Air} ticks");
			// ---- fall ----
			Step(30); var bf = BodyFall(n, 45); Heal(n); var pf = StandFall(45);
			Note($"{tag} FALL from 45 tiles | body lands after {bf.Ticks} ticks, fastest {bf.Vmax:0.00} px/tick, life lost {bf.LifeLost} | stand-in lands after {pf.Ticks} ticks, fastest {pf.Vmax:0.00}, life lost {pf.LifeLost}");
			Note($"{tag} TABLE|run_top {br.Top:0.00}|{pr.Top:0.00}|t90 {br.T90}|{pr.T90}|d60 {Fmt(br.D60)}|{Fmt(pr.D60)}|hop5 {bs.Ticks}|{ps.Ticks}|rise_tiles {bj.Rise / 16f:0.00}|{pj.Rise / 16f:0.00}|air {bj.Air}|{pj.Air}|fall_ticks {bf.Ticks}|{pf.Ticks}|vmax {bf.Vmax:0.00}|{pf.Vmax:0.00}");
			Heal(n);

			// ---- checks (body | stand-in) ----
			Check($"{tag}: top run speed matches a player's (body {br.Top:0.00}, player {pr.Top:0.00})", pr.Top > 0 && Math.Abs(br.Top - pr.Top) <= 0.03f * pr.Top + 0.01f);
			Check($"{tag}: the body reaches 90% of its top speed when a player does (body tick {br.T90}, player tick {pr.T90})", pr.T90 > 0 && br.T90 > 0 && Math.Abs(br.T90 - pr.T90) <= Math.Max(3, 0.15f * pr.T90));
			Check($"{tag}: the body covers the ground a player covers in 120 ticks (the first 60 include the body's route-start latency: {Fmt(br.D60)} vs {Fmt(pr.D60)} px) ({Fmt(br.D120)} vs {Fmt(pr.D120)} px)", !float.IsNaN(br.D120) && !float.IsNaN(pr.D120) && Math.Abs(br.D120 - pr.D120) <= 0.08f * pr.D120 + 4f);
			Check($"{tag}: a 5-tile hop takes the body about what it takes a player ({bs.Ticks} vs {ps.Ticks} ticks)", Math.Abs(bs.Ticks - ps.Ticks) <= Math.Max(8, 0.25f * ps.Ticks));
			Check($"{tag}: the body's best jump rises what a player's held jump does ({bj.Rise / 16f:0.00} vs {pj.Rise / 16f:0.00} tiles)", Math.Abs(bj.Rise - pj.Rise) <= 12f);
			Check($"{tag}: the jump takes the same time in the air ({bj.Air} vs {pj.Air} ticks)", Math.Abs(bj.Air - pj.Air) <= Math.Max(4, 0.12f * pj.Air));
			Check($"{tag}: a long fall takes the same time and ends at the same speed ({bf.Ticks} vs {pf.Ticks} ticks, {bf.Vmax:0.0} vs {pf.Vmax:0.0} px/tick)", Math.Abs(bf.Ticks - pf.Ticks) <= Math.Max(4, 0.08f * pf.Ticks) && Math.Abs(bf.Vmax - pf.Vmax) <= 0.5f);
		}
	}
}
