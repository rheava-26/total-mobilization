using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	/// <summary>
	/// Contact-damage parity (shared by the [AgentBody] and [ParityBody] labs): the same hostile NPC types touch an agent body, and every hit it takes is set against what a vanilla Player with the same defense takes
	/// from the same NPC: Main.DamageVar(npc.damage) (+-15%) minus defense x the mode's defense effectiveness (0.5 in Classic), at least 1. The NPC is held in the body's tile (no AI), the body is topped up between hits.
	/// </summary>
	internal static class ContactDamageProbe
	{
		internal sealed class Result { public string Type; public int NpcDamage, Defense, Hits, Strikes; public long StrikeDamage; public List<int> Taken = new(); public int Lo, Hi; public double Mean, ExpectedMean; public bool Within; public string FoeEnd; }

		/// <summary>Vanilla's range for one contact hit (the player formula): DamageVar x(0.85..1.15), minus the defense share, floored at 1, plus one point of rounding.</summary>
		internal static (int lo, int hi, double mean) Expected(int npcDamage, int defense, float effectiveness)
		{
			var rng = new Random(1234); double sum = 0; int n = 600;
			for (int i = 0; i < n; i++) { int d = (int)Math.Round(npcDamage * (0.85 + 0.30 * rng.NextDouble())); sum += Math.Max(1, (int)(d - defense * effectiveness)); }
			int lo = Math.Max(1, (int)Math.Floor(npcDamage * 0.85 - defense * effectiveness) - 1), hi = (int)Math.Ceiling(npcDamage * 1.15 - defense * effectiveness) + 1;
			return (lo, Math.Max(lo, hi), sum / n);
		}

		/// <summary>Tops the body up the way a heal does: the NPC, the dummy player and the record all carry the same life, so none of them writes a stale value back.</summary>
		static void Refill(NPC body)
		{
			body.life = body.lifeMax;
			if (body.ModNPC is SoldierNPC s) { if (s.Dummy != null) s.Dummy.statLife = body.life; if (s.Record != null) s.Record.CurrentHp = body.life; }
		}

		/// <summary>The defense the body strikes against (a soldier's own number; a summoned unit and a conjured creature carry it on the NPC).</summary>
		static int DefenseOf(NPC body) => body.ModNPC is SoldierNPC s ? s.Defense : body.defense;
		/// <summary>The body kind's own count of contact strikes taken by the player's rules (a soldier counts them in HitDbg).</summary>
		static long OwnStrikes(NPC body) => body.ModNPC is SummonedUnitNPC ? SummonedUnitNPC.ContactStrikes : ConjuredGlobalNPC.IsConjured(body) ? ConjuredGlobalNPC.ContactStrikes : 0;
		/// <summary>Which kind of body this is, for the report.</summary>
		internal static string KindOf(NPC body) => body.ModNPC is SoldierNPC s ? (s.OfficerMode ? "officer avatar" : "soldier") : body.ModNPC is SummonedUnitNPC ? "summoned unit" : ConjuredGlobalNPC.IsConjured(body) ? "conjured creature" : body.TypeName;

		internal static List<Result> Run(Action<int> step, int bodyIndex, int[] npcTypes, float effectiveness, Action<NPC> hold = null, int maxTicks = 700, int wantHits = 8, float scale = 1f)
		{
			var res = new List<Result>();
			NPC body = Main.npc[bodyIndex];
			// no buff may change the defense under the probe (an Ironskin potion from an earlier check runs out in the middle of it): clear them and let the dummy settle
			for (int g = 0; g < NPC.maxBuffs && body.buffType[0] > 0; g++) body.DelBuff(0);
			step(4);
			foreach (int type in npcTypes)
			{
				var foe = new NPC(); int idx = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)body.Center.X, (int)body.Center.Y, type);
				if (idx < 0 || idx >= Main.maxNPCs) continue;
				foe = Main.npc[idx];
				hold?.Invoke(foe); foe.aiStyle = -1; foe.noGravity = true; foe.noTileCollide = true; foe.knockBackResist = 0f; foe.velocity = Vector2.Zero; foe.friendly = false;
				var r = new Result { Type = foe.FullName, NpcDamage = foe.damage };
				if (foe.damage <= 0) { foe.active = false; continue; } // a type that does no contact damage (a worm's Calamity part, a spawner) has nothing to measure
				r.Defense = DefenseOf(body);
				long own0 = OwnStrikes(body);
				Refill(body); int prev = body.life;
				SoldierNPC.HitDbg = new Dictionary<string, (long dmg, int n)>(); // the body's own count of the strikes it took (one per contact hit) and the damage each did
				for (int t = 0; t < maxTicks && r.Taken.Count < wantHits; t++)
				{
					foe.Center = body.Center; foe.velocity = Vector2.Zero; foe.active = true; foe.life = foe.lifeMax;
					for (int g = 0; g < NPC.maxBuffs && body.buffType[0] > 0; g++) body.DelBuff(0); // a debuff the foe applied would tick its own damage into the count
					step(1);
					int defNow = DefenseOf(body);
					if (defNow != r.Defense) { r.Defense = defNow; r.Taken.Clear(); Refill(body); prev = body.life; continue; } // the defense moved: the hits so far were taken at another value
					if (body.life < prev) r.Taken.Add(prev - body.life);
					Refill(body); prev = body.life;
				}
				r.FoeEnd = $"foe damage {foe.damage}, active {foe.active}, aiStyle {foe.aiStyle}, friendly {foe.friendly}, dontTakeDamage {foe.dontTakeDamage}";
				foe.active = false; foe.life = 0;
				foreach (var kv in SoldierNPC.HitDbg) if (kv.Key.StartsWith("contact:")) { r.Strikes += kv.Value.n; r.StrikeDamage += kv.Value.dmg; }
				SoldierNPC.HitDbg = null;
				if (!(body.ModNPC is SoldierNPC)) { r.Strikes = (int)(OwnStrikes(body) - own0); r.StrikeDamage = r.Taken.Sum(); }
				r.Hits = r.Taken.Count;
				var (lo, hi, mean) = Expected(r.NpcDamage, r.Defense, effectiveness);
				if (scale != 1f) { lo = Math.Max(1, (int)Math.Floor(lo * scale) - 1); hi = Math.Max(lo, (int)Math.Ceiling(hi * scale) + 1); mean *= scale; } // a banner (or any flat multiplier) on the hit
				r.Lo = lo; r.Hi = hi; r.ExpectedMean = mean; r.Mean = r.Taken.Count > 0 ? r.Taken.Average() : 0;
				r.Within = r.Hits > 0 && r.Taken.All(x => x >= lo && x <= hi);
				res.Add(r);
			}
			return res;
		}

		internal static string Describe(List<Result> rs) => string.Join(" | ", rs.Select(r => $"{r.Type} (npc damage {r.NpcDamage}, defense {r.Defense}): body took [{string.Join(",", r.Taken)}] mean {r.Mean:0.0} (the body counted {r.Strikes} strikes, {r.StrikeDamage} damage); vanilla player range {r.Lo}..{r.Hi} mean {r.ExpectedMean:0.0}{(r.Hits < 8 ? " [" + r.FoeEnd + "]" : "")}"));
	}
}
