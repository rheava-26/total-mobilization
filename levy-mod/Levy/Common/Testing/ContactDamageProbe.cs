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
		internal sealed class Result { public string Type; public int NpcDamage, Defense, Hits; public List<int> Taken = new(); public int Lo, Hi; public double Mean, ExpectedMean; public bool Within; }

		/// <summary>Vanilla's range for one contact hit (the player formula): DamageVar x(0.85..1.15), minus the defense share, floored at 1, plus one point of rounding.</summary>
		internal static (int lo, int hi, double mean) Expected(int npcDamage, int defense, float effectiveness)
		{
			var rng = new Random(1234); double sum = 0; int n = 600;
			for (int i = 0; i < n; i++) { int d = (int)Math.Round(npcDamage * (0.85 + 0.30 * rng.NextDouble())); sum += Math.Max(1, (int)(d - defense * effectiveness)); }
			int lo = Math.Max(1, (int)Math.Floor(npcDamage * 0.85 - defense * effectiveness) - 1), hi = (int)Math.Ceiling(npcDamage * 1.15 - defense * effectiveness) + 1;
			return (lo, Math.Max(lo, hi), sum / n);
		}

		internal static List<Result> Run(Action<int> step, int bodyIndex, int[] npcTypes, float effectiveness, Action<NPC> hold = null, int maxTicks = 700, int wantHits = 8)
		{
			var res = new List<Result>();
			NPC body = Main.npc[bodyIndex];
			foreach (int type in npcTypes)
			{
				var foe = new NPC(); int idx = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)body.Center.X, (int)body.Center.Y, type);
				if (idx < 0 || idx >= Main.maxNPCs) continue;
				foe = Main.npc[idx];
				hold?.Invoke(foe); foe.aiStyle = -1; foe.noGravity = true; foe.noTileCollide = true; foe.knockBackResist = 0f; foe.velocity = Vector2.Zero; foe.friendly = false;
				var r = new Result { Type = foe.FullName, NpcDamage = foe.damage };
				if (body.ModNPC is SoldierNPC s) r.Defense = s.Defense;
				body.life = body.lifeMax; int prev = body.life;
				for (int t = 0; t < maxTicks && r.Taken.Count < wantHits; t++)
				{
					foe.Center = body.Center; foe.velocity = Vector2.Zero; foe.active = true; foe.life = foe.lifeMax;
					step(1);
					if (body.life < prev) r.Taken.Add(prev - body.life);
					body.life = body.lifeMax; prev = body.life;
				}
				foe.active = false; foe.life = 0;
				r.Hits = r.Taken.Count;
				var (lo, hi, mean) = Expected(r.NpcDamage, r.Defense, effectiveness);
				r.Lo = lo; r.Hi = hi; r.ExpectedMean = mean; r.Mean = r.Taken.Count > 0 ? r.Taken.Average() : 0;
				r.Within = r.Hits > 0 && r.Taken.All(x => x >= lo && x <= hi);
				res.Add(r);
			}
			return res;
		}

		internal static string Describe(List<Result> rs) => string.Join(" | ", rs.Select(r => $"{r.Type} (npc damage {r.NpcDamage}, defense {r.Defense}): body took [{string.Join(",", r.Taken)}] mean {r.Mean:0.0}; vanilla player range {r.Lo}..{r.Hi} mean {r.ExpectedMean:0.0}"));
	}
}
