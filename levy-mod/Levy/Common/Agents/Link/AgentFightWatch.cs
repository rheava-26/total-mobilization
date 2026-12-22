using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Agents.Parity;
using Levy.Common.Agents.Perception;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The fight_losing event (tools/agents/PARITY_AUDIT.md, task 2). A player sees its own health bar fall while its enemy's holds; an agent sees events. This watch tells the agent that its body is losing a fight:
	/// who is hitting it, how hard, the life left, and whether its hits are hurting them. It is information only: nothing here moves, stops, heals or retreats the body (Eve 12-22: the body never retreats on its own).
	/// <para/>Losing: in the last <see cref="WindowTicks"/> ticks named attackers (NPCs) took at least <see cref="MinNamedFrac"/> of the body's max life, the body is still being hit, its life is falling fast
	/// (<see cref="FastFrac"/> of max in the window) or is at <see cref="LowFrac"/> or less, and at the rates seen in the window its life runs out before theirs does (their life lost to anyone, the body's allies included).
	/// Throttle: once per fight; again only after <see cref="RefireTicks"/> and a further <see cref="WorseFrac"/> of max life lost. A fight ends after <see cref="QuietTicks"/> without a hit.
	/// </summary>
	public static class AgentFightWatch
	{
		public const int WindowTicks = 600, QuietTicks = 600, EvalEveryTicks = 15, RefireTicks = 300, StillHitTicks = 180;
		public const float MinNamedFrac = 0.15f, FastFrac = 0.35f, LowFrac = 0.5f, WorseFrac = 0.25f;

		private struct Hit { public uint Tick; public int Dmg, Strikes, Who; }
		private sealed class Foe { public int Type; public string Name; public int Life0, LifeMax; public uint First; }
		private sealed class Log
		{
			public readonly List<Hit> Hits = new();
			public readonly Dictionary<int, Foe> Foes = new();
			public uint LastHit, LastFire, LastEval; public bool Fired; public int FireLife; public int HitsSeen = -1;
		}
		private static readonly Dictionary<string, Log> _logs = new();
		/// <summary>The damage each agent body dealt (levy id to hits: tick, root NPC index, damage), fed by <see cref="Dealt"/>.</summary>
		private static readonly Dictionary<int, List<(uint Tick, int Who, int Dmg)>> _dealt = new();
		/// <summary>Counters the lab reads.</summary>
		public static long Fired, Evaluated;

		/// <summary>An agent body's own hit on an enemy (LootCredit.OnSoldierHit, every weapon family of Levy's combat AI). Server only; agent bodies only.</summary>
		public static void Dealt(SoldierNPC body, NPC target, int damage)
		{
			if (body?.Record == null || target == null || damage <= 0) return;
			NPC root = global::Levy.Common.Util.LevyUtil.RootNpc(target);
			if (!_dealt.TryGetValue(body.Record.Id, out var l)) { l = new List<(uint, int, int)>(); _dealt[body.Record.Id] = l; }
			l.Add((Main.GameUpdateCount, root.whoAmI, damage));
			if (l.Count > 400) l.RemoveRange(0, 200);
		}

		/// <summary>The hits an agent body's own attacks landed since <paramref name="since"/> (the lab reads them).</summary>
		public static List<(uint Tick, int Dmg)> DealtSince(int levyId, uint since)
		{
			var o = new List<(uint, int)>();
			if (_dealt.TryGetValue(levyId, out var l)) foreach (var d in l) if (d.Tick >= since) o.Add((d.Tick, d.Dmg));
			return o;
		}

		/// <summary>Forget an agent's fight (death, respawn, a new world).</summary>
		public static void Reset(Agent a) { if (a != null) _logs.Remove(a.Id); }
		public static void Clear() { _logs.Clear(); _dealt.Clear(); Fired = Evaluated = 0; }

		/// <summary>Once a tick per agent from <see cref="AgentWatch.Detect"/>: <paramref name="lost"/> is the life the body lost since the last tick (0 when none).</summary>
		public static void Tick(Agent a, NPC n, int lost)
		{
			if (a == null || n == null || !(n.ModNPC is SoldierNPC s) || s.Record == null) return;
			uint now = Main.GameUpdateCount;
			if (!_logs.TryGetValue(a.Id, out var log)) { log = new Log(); _logs[a.Id] = log; }
			int strikes = log.HitsSeen < 0 ? 0 : Math.Max(0, s.HitsTaken - log.HitsSeen);
			log.HitsSeen = s.HitsTaken;
			if (lost > 0)
			{
				int who = -1;
				int idx = s.LastAttackerIndex;
				if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active && !Main.npc[idx].friendly)
				{
					NPC root = global::Levy.Common.Util.LevyUtil.RootNpc(Main.npc[idx]);
					who = root.whoAmI;
					if (!log.Foes.TryGetValue(who, out var f) || f.Type != root.type)
						log.Foes[who] = new Foe { Type = root.type, Name = root.TypeName, Life0 = root.life, LifeMax = Math.Max(1, root.lifeMax), First = now };
				}
				log.Hits.Add(new Hit { Tick = now, Dmg = lost, Strikes = strikes, Who = who });
				log.LastHit = now;
			}
			if (log.Hits.Count == 0) return;
			if (now - log.LastHit > QuietTicks) { _logs.Remove(a.Id); return; } // the fight is over
			if (now - log.LastEval < EvalEveryTicks) return;
			log.LastEval = now;
			Evaluate(a, n, s, log, now);
		}

		private static int DealtTo(int levyId, int who, uint from, uint to)
		{
			if (!_dealt.TryGetValue(levyId, out var l)) return 0;
			int sum = 0; foreach (var d in l) if (d.Who == who && d.Tick >= from && d.Tick <= to) sum += d.Dmg;
			return sum;
		}

		private static void Evaluate(Agent a, NPC n, SoldierNPC s, Log log, uint now)
		{
			Evaluated++;
			uint from = now >= WindowTicks ? now - WindowTicks : 0;
			log.Hits.RemoveAll(h => h.Tick < from);
			if (log.Hits.Count == 0) return;
			int max = Math.Max(1, n.lifeMax), life = n.life;
			int total = 0, named = 0, strikes = 0;
			foreach (var h in log.Hits) { total += h.Dmg; if (h.Who >= 0) { named += h.Dmg; strikes += h.Strikes; } }
			if (named < MinNamedFrac * max) return;
			if (total < FastFrac * max && life > LowFrac * max) return; // neither falling fast nor low
			if (now - log.LastHit > StillHitTicks) return; // the hits have stopped for now
			// the attackers of the window: their life now and what they lost since the fight began (to anyone)
			var foes = new List<(int Who, Foe F, bool Alive, int Life, int Hits, int Dmg, int Dealt)>();
			foreach (var g in log.Hits.Where(h => h.Who >= 0).GroupBy(h => h.Who))
			{
				if (!log.Foes.TryGetValue(g.Key, out var f)) continue;
				NPC m = Main.npc[g.Key];
				bool alive = m.active && m.life > 0 && m.type == f.Type;
				foes.Add((g.Key, f, alive, alive ? m.life : 0, Math.Max(1, g.Sum(h => h.Strikes)), g.Sum(h => h.Dmg), DealtTo(s.Record.Id, g.Key, Math.Min(from, f.First), now)));
			}
			if (foes.Count == 0) return;
			int remaining = foes.Sum(x => x.Life);
			if (remaining <= 0) return; // every attacker is down: not a fight it is losing
			int foeLost = foes.Sum(x => Math.Max(0, x.F.Life0 - x.Life));
			float spanBody = Math.Max(60f, now - log.Hits[0].Tick + 1);
			float spanFoe = Math.Max(60f, now - foes.Min(x => x.F.First) + 1);
			float bodyTtd = total > 0 ? life / (total / spanBody) : float.MaxValue;   // ticks until the body's life runs out at the window's rate
			float foeTtd = foeLost > 0 ? remaining / (foeLost / spanFoe) : float.MaxValue;
			if (bodyTtd >= foeTtd) return; // trading back: they fall first at these rates
			bool due = !log.Fired || (now - log.LastFire >= RefireTicks && log.FireLife - life >= WorseFrac * max);
			if (!due) return;
			if (!PlayerRules.FightLosing) return;
			log.Fired = true; log.LastFire = now; log.FireLife = life; Fired++;
			Emit(a, n, foes, total, named, Math.Max(1, strikes), life, max, (int)Math.Ceiling(spanBody / 60f), bodyTtd, foeTtd);
		}

		private static void Emit(Agent a, NPC n, List<(int Who, Foe F, bool Alive, int Life, int Hits, int Dmg, int Dealt)> foes, int total, int named, int strikes, int life, int max, int secs, float bodyTtd, float foeTtd)
		{
			var top = foes.OrderByDescending(x => x.Dmg).ToList();
			var shown = top.Take(3).ToList();
			string Where(int who) { NPC m = Main.npc[who]; if (!m.active) return "down"; string d = SoundCues.Dir(n.Center, m.Center); int t = (int)Math.Round(m.Distance(n.Center) / 16f); return d == "here" ? "beside you" : $"{d}, {t} tile{(t == 1 ? "" : "s")}"; }
			string names = string.Join(" and ", shown.Select(x => $"{x.F.Name} ({Where(x.Who)})")) + (top.Count > 3 ? $" and {top.Count - 3} more" : "");
			bool one = top.Count == 1;
			int dealt = top.Sum(x => x.Dealt);
			string lifeTxt = string.Join(", ", shown.Select(x => x.Alive ? $"{x.F.Name} is at {(int)Math.Round(100.0 * x.Life / x.F.LifeMax)}% life" : $"{x.F.Name} is down"));
			int ttdS = Math.Max(1, (int)Math.Round(bodyTtd / 60f));
			string text = $"You are losing a fight with {names}. {(one ? "It" : "They")} hit you {strikes} time{(strikes == 1 ? "" : "s")} for {named} damage in {secs} s; your life is {life}/{max}. "
				+ (dealt > 0 ? $"{lifeTxt}; your hits took {dealt} life from {(one ? "it" : "them")}. " : $"{lifeTxt}, and your hits have not hurt {(one ? "it" : "them")}. ")
				+ $"At this rate your life runs out in about {ttdS} s.";
			var data = new JObject
			{
				["hp"] = life, ["hp_max"] = max, ["damage"] = total, ["damage_by_attackers"] = named, ["hits"] = strikes, ["seconds"] = secs, ["dealt"] = dealt,
				["life_runs_out_s"] = ttdS, ["attackers_down_s"] = foeTtd >= float.MaxValue / 2 ? null : (JToken)(int)Math.Round(foeTtd / 60f),
				["attackers"] = new JArray(top.Select(x => new JObject { ["name"] = x.F.Name, ["who"] = x.Who, ["hits"] = x.Hits, ["damage"] = x.Dmg, ["alive"] = x.Alive, ["life"] = x.Life, ["life_max"] = x.F.LifeMax, ["dealt"] = x.Dealt })),
			};
			AgentRegistry.Emit(a, "fight_losing", text, data);
		}
	}
}
