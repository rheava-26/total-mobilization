using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Wake rules: turns what happens to an agent's body and on its screen into events. Per world tick (cheap): hits taken, HP low, death and respawn.
	/// After each shared scan: an enemy type newly on screen, a boss anywhere (players get the "has awoken" message world-wide), a chest, life crystal, altar or orb seen for the first time.
	/// </summary>
	public static class AgentWatch
	{
		/// <summary>Hits closer together than this are one "hit" event (the damage is summed).</summary>
		public const int HitMergeTicks = 45;
		/// <summary>An enemy type off screen this long is news again when it comes back.</summary>
		public const int EnemyForgetTicks = 60 * 30;
		private static readonly System.Collections.Generic.Dictionary<string, (int Dmg, uint First)> _pendingHits = new();
		/// <summary>AGENTHITBY: what hurt the body in the pending hit's window (label to damage, in the order first seen), and the body's strike and drowning counters at the last tick.</summary>
		private static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<HitSource>> _pendingBy = new();
		private static readonly System.Collections.Generic.Dictionary<string, (int Who, int Hits, int Drown)> _hitSeen = new();
		private sealed class HitSource { public string By, Kind; public int Dmg, Who = -1; }
		/// <summary>The debuffs whose damage over time Player.UpdateLifeRegen takes (Poisoned, Venom, On Fire!, Hellfire, Frostburn, Frostbite, Cursed Inferno, Burning, Suffocation, Electrified, The Tongue in Expert).</summary>
		private static readonly int[] DotBuffs = { 20, 70, 24, 323, 44, 324, 39, 67, 68, 144, 38 };

		public static void Detect(Agent a)
		{
			if (a.ReportEveryTicks > 0 && Main.GameUpdateCount - a.LastReportTick >= a.ReportEveryTicks)
			{
				a.LastReportTick = Main.GameUpdateCount;
				try { var st = StatusBuilder.Build(a); string t = (string)st["text"] ?? ""; AgentRegistry.Emit(a, "report", t.Length > 600 ? t.Substring(0, 600) + "..." : t); } catch (Exception) { }
			}
			var rec = a.Record; var n = a.Npc;
			bool dead = rec != null ? rec.Dead || n == null && !rec.HasBody : false;
			if (rec != null)
			{
				if (dead && !a.WasDead) { int hpBefore = a.LastLife; a.WasDead = true; a.LastLife = -1; AgentFightWatch.Reset(a); EmitDeath(a, rec, hpBefore); ScriptsOnDeath(a); }
				else if (!dead && a.WasDead && n != null) { a.WasDead = false; string pn = global::Levy.Common.Agents.Body.AgentSafeRespawn.TakeNote(rec.Id, out JObject pinfo); AgentRegistry.Emit(a, "respawn", a.Name + " is back on its feet at " + Where(n.Center) + "." + (pn != null ? " " + pn : ""), pinfo); }
			}
			if (n == null) return;
			a.LastWho = n.whoAmI;
			int life = n.life;
			try { AgentFightWatch.Tick(a, n, a.LastLife >= 0 && life < a.LastLife ? a.LastLife - life : 0); } catch (Exception e) { AgentFault.Log("the fight watch", e); } // fight_losing: information only
			var sb = n.ModNPC as global::Levy.Content.NPCs.SoldierNPC;
			int strikes = 0, drowned = 0;
			if (sb != null)
			{
				if (_hitSeen.TryGetValue(a.Id, out var seen) && seen.Who == n.whoAmI) { strikes = Math.Max(0, sb.HitsTaken - seen.Hits); drowned = Math.Max(0, sb.DrownDamageTotal - seen.Drown); }
				_hitSeen[a.Id] = (n.whoAmI, sb.HitsTaken, sb.DrownDamageTotal);
			}
			if (a.LastLife >= 0 && life < a.LastLife)
			{
				int dmg = a.LastLife - life;
				if (_pendingHits.TryGetValue(a.Id, out var p)) _pendingHits[a.Id] = (p.Dmg + dmg, p.First); else _pendingHits[a.Id] = (dmg, Main.GameUpdateCount);
				a.LastHitTick = Main.GameUpdateCount;
				if (sb != null) { try { NoteSource(a.Id, Source(sb, n, strikes, drowned), dmg); } catch (Exception e) { AgentFault.Log("the hit source", e); } }
			}
			if (_pendingHits.TryGetValue(a.Id, out var ph) && Main.GameUpdateCount - ph.First >= HitMergeTicks)
			{
				_pendingHits.Remove(a.Id);
				_pendingBy.TryGetValue(a.Id, out var srcs); _pendingBy.Remove(a.Id);
				if (global::Levy.Common.Agents.Parity.PlayerRules.HitBy && sb != null)
				{
					// AGENTHITBY: what hit the body, not the hostile nearest it
					var named = srcs == null ? new System.Collections.Generic.List<HitSource>() : srcs.Where(x => x.By != null).OrderByDescending(x => x.Dmg).ToList();
					if (named.Count > 0) global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTHITBY");
					string by = named.Count > 0 ? named[0].By : null;
					string tail = named.Count == 0 ? "" : named.Count == 1 ? " (" + by + ")" : " (" + string.Join(", ", named.Take(3).Select(x => x.Dmg + " from " + x.By)) + (named.Count > 3 ? $", {named.Count - 3} more" : "") + ")";
					var arr = new JArray(named.Select(x => { var o = new JObject { ["by"] = x.By, ["kind"] = x.Kind, ["damage"] = x.Dmg }; if (x.Who >= 0) o["who"] = x.Who; return (JToken)o; }));
					AgentRegistry.Emit(a, "hit", $"Took {ph.Dmg} damage{tail}; HP {life}/{n.lifeMax}.", new JObject { ["damage"] = ph.Dmg, ["hp"] = life, ["hp_max"] = n.lifeMax, ["by"] = by, ["sources"] = arr });
				}
				else
				{
					string by = NearestHostile(n);
					AgentRegistry.Emit(a, "hit", $"Took {ph.Dmg} damage{(by != null ? " (" + by + ")" : "")}; HP {life}/{n.lifeMax}.", new JObject { ["damage"] = ph.Dmg, ["hp"] = life, ["hp_max"] = n.lifeMax, ["by"] = by });
				}
			}
			int thr = 25; if (a.Tactics.TryGetValue("retreat_hp", out var s) && int.TryParse(s, out int v)) thr = Math.Clamp(v, 1, 99);
			float pct = n.lifeMax > 0 ? 100f * life / n.lifeMax : 100f;
			if (!a.HpLowFired && pct < thr) { a.HpLowFired = true; AgentRegistry.Emit(a, "hp_low", $"HP low: {life}/{n.lifeMax} ({pct:0}%).", new JObject { ["hp"] = life, ["hp_max"] = n.lifeMax }); }
			else if (a.HpLowFired && pct > thr + 15) a.HpLowFired = false;
			a.LastLife = life;
		}

		/// <summary>The death event: what killed the body (or, when the body left without dying, that it did not die and why), with the HP it had a moment before, where, and who was near.</summary>
		private static void EmitDeath(Agent a, global::Levy.Common.Soldiers.SoldierRecord rec, int hpBefore)
		{
			string tail = rec.RespawnTimer > 0 ? $"; respawn in about {rec.RespawnTimer / 60} s" : ".";
			JObject info = null; string text;
			try
			{
				if (rec.Dead)
				{
					info = AgentDeaths.Take(rec.Id);
					if (info == null) info = new JObject { ["kind"] = "unknown", ["cause"] = "not recorded: the roster marked the body dead without the body's own death path running (a spawn that failed, or the levy was removed)" };
					if (hpBefore >= 0 && info["hp_before"] == null) info["hp_before"] = hpBefore;
					string where = info["x"] != null ? $" at ({(int)info["x"]},{(int)info["y"]})" : "";
					string hp = info["hp_before"] != null ? $", HP {(int)info["hp_before"]}/{rec.MaxHp} a moment before" : "";
					string near = info["near"] is JArray na && na.Count > 0 ? "; near: " + string.Join(", ", na.Select(x => (string)x)) : "";
					text = $"{a.Name} died of {(string)info["cause"]}{where}{hp}{near}{tail}";
				}
				else
				{
					string why = AgentDeaths.WhyBodyGone(a, a.LastWho, -1);
					info = new JObject { ["kind"] = "vanished", ["cause"] = why, ["died"] = false };
					if (hpBefore >= 0) info["hp_before"] = hpBefore;
					text = $"{a.Name} did NOT die: the body vanished ({why}){(hpBefore >= 0 ? $"; HP was {hpBefore}/{rec.MaxHp} a moment before" : "")}.";
				}
			}
			catch (Exception e) { AgentFault.Log("the death event", e); text = a.Name + " died" + tail; }
			AgentRegistry.Emit(a, "death", text, info);
			if (rec.Dead) AgentPeople.SquadmateDied(a, info);
		}

		private static void ScriptsOnDeath(Agent a) { if (a.Script != null) a.Script.OnDeath(); }

		private static void NoteSource(string id, (string By, string Kind, int Who) src, int dmg)
		{
			if (!_pendingBy.TryGetValue(id, out var l)) { l = new System.Collections.Generic.List<HitSource>(); _pendingBy[id] = l; }
			var e = l.FirstOrDefault(x => x.By == src.By);
			if (e == null) l.Add(new HitSource { By = src.By, Kind = src.Kind, Dmg = dmg, Who = src.Who }); else e.Dmg += dmg;
		}

		/// <summary>What took this tick's life from the body: the strike it took this tick (the creature that struck it or shot at it, a projectile with no known shooter, a fall, lava, a hazard tile), else drowning, lava it stands in,
		/// or the debuffs whose damage over time a player takes (Player.UpdateLifeRegen). By is null when nothing is known.</summary>
		private static (string By, string Kind, int Who) Source(global::Levy.Content.NPCs.SoldierNPC s, NPC body, int strikes, int drowned)
		{
			if (strikes > 0)
			{
				int idx = s.LastAttackerIndex;
				if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active)
				{
					NPC root = global::Levy.Common.Util.LevyUtil.RootNpc(Main.npc[idx]);
					return (root.TypeName + " " + SoundCues.Dir(body.Center, root.Center), "creature", root.whoAmI);
				}
				if (s.LastAttackerType == LevyConstants.EnvKillerFall) return (s.LastFallTiles > 0 ? $"a fall of {s.LastFallTiles} tiles" : "a fall", "fall", -1);
				if (s.LastAttackerType == LevyConstants.EnvKillerHazard) return ("spikes", "tile_hazard", -1);
				if (s.LastAttackerType == LevyConstants.EnvKillerSpray) return ("the Emptiness Spray", "spray", -1);
				if (s.LastAttackerName == global::Levy.Common.Util.LevyUtil.T("Damage.KillerLava")) return ("lava", "lava", -1);
				if (!string.IsNullOrWhiteSpace(s.LastAttackerName)) return (s.LastAttackerName, s.LastAttackerType > 0 ? "creature" : "projectile", -1);
				return (null, "unknown", -1);
			}
			if (drowned > 0) return ("drowning", "drowning", -1);
			if (body.lavaWet) return ("lava", "lava", -1);
			var dots = new System.Collections.Generic.List<string>();
			for (int i = 0; i < NPC.maxBuffs; i++)
			{
				int t = body.buffType[i];
				if (t <= 0 || body.buffTime[i] <= 0) continue;
				if (Array.IndexOf(DotBuffs, t) >= 0 || t >= Terraria.ID.BuffID.Count && Main.debuff[t]) dots.Add(Lang.GetBuffName(t));
			}
			return dots.Count > 0 ? (string.Join(" and ", dots), "damage_over_time", -1) : (null, "unknown", -1);
		}

		private static string NearestHostile(NPC body)
		{
			NPC best = null; float bd = 30 * 16;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.friendly || n.townNPC || n.lifeMax <= 5) continue;
				float d = n.Distance(body.Center); if (d < bd) { bd = d; best = n; }
			}
			return best == null ? null : best.TypeName + " " + SoundCues.Dir(body.Center, best.Center);
		}

		public static void AfterScan(Agent a)
		{
			var v = a.View; if (v == null) return;
			uint now = Main.GameUpdateCount;
			// enemies newly on screen (one event per scan, listing the new types)
			var fresh = new System.Collections.Generic.List<SeenBeing>();
			foreach (var b in v.Beings)
			{
				if (!b.Visible || b.Kind != "enemy" && b.Kind != "boss") continue;
				if (a.SeenNpcs.TryGetValue(b.Type, out uint last) && now - last < EnemyForgetTicks) { a.SeenNpcs[b.Type] = now; continue; }
				a.SeenNpcs[b.Type] = now; fresh.Add(b);
			}
			if (fresh.Count > 0)
			{
				var names = fresh.GroupBy(f => f.Name).Select(g => (g.Count() > 1 ? g.Count() + " " : "") + g.Key + " " + SoundCues.Dir(v.Body, new Microsoft.Xna.Framework.Vector2(g.First().X, g.First().Y)) + $" {g.Min(x => x.Dist):0} tiles");
				AgentRegistry.Emit(a, "enemy_seen", "Enemy on screen: " + string.Join(", ", names) + ".", new JObject { ["types"] = new JArray(fresh.Select(f => f.Name).Distinct()) });
			}
			// a boss anywhere in the world (players are told when one awakens)
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || !n.boss || a.BossesAnnounced.Contains(n.whoAmI)) continue;
				if (n.realLife >= 0 && n.realLife != n.whoAmI) continue;
				a.BossesAnnounced.Add(n.whoAmI);
				AgentRegistry.Emit(a, "boss_seen", $"{n.TypeName} has awoken, {SoundCues.Dir(v.Body, n.Center)} {n.Distance(v.Body) / 16f:0} tiles away.", new JObject { ["boss"] = n.TypeName, ["who"] = n.whoAmI });
			}
			a.BossesAnnounced.RemoveWhere(w => !Main.npc[w].active || !Main.npc[w].boss);
			// landmarks seen for the first time
			foreach (var t in v.Things)
			{
				if (t.Kind == "ore" || t.Kind == "gem" || t.Kind == "item" || t.Kind == "fallen_star" || t.Kind == "tree" || t.Kind == "torch") continue;
				bool isNew = a.Explored.Remember(t.Kind, t.Name, t.X, t.Y);
				ExploredMap.Team.Remember(t.Kind, t.Name, t.X, t.Y);
				if (!isNew) continue;
				string ev = t.Kind switch { "chest" => "chest_found", "life_crystal" => "crystal_found", "mana_crystal" => "crystal_found", "life_fruit" => "crystal_found", "altar" => "altar_found", "orb" => "orb_found", "statue" => "statue_found", _ => null };
				if (ev == "chest_found" && AgentTeam.IsTeamChest(t.X, t.Y) || ev == "statue_found" && AgentTeam.InTeamZone(t.X, t.Y)) ev = null;   // the team's own chests and the statues beside the home are not finds
				if (ev != null && now > 30)
					AgentRegistry.Emit(a, ev, $"{t.Name} at ({t.X},{t.Y}), {SoundCues.Dir(v.Body, new Microsoft.Xna.Framework.Vector2(t.X * 16 + 8, t.Y * 16 + 8))} {t.Dist:0} tiles" + (t.Chest >= 0 ? $" (chest #{t.Chest})" : "") + ".",
						new JObject { ["x"] = t.X, ["y"] = t.Y, ["name"] = t.Name, ["chest"] = t.Chest });
			}
			// ore, houses, places, cave mouths: the finds a player would call out
			AgentInteresting.AfterScan(a);
			// ore veins: remembered per type at the nearest seen tile (for the map summary), no event
			foreach (var g in v.Things.Where(t => t.Kind == "ore" || t.Kind == "gem").GroupBy(t => t.Name))
			{
				var near = g.OrderBy(t => t.Dist).First();
				a.Explored.Remember("ore", g.Key, near.X / 8 * 8, near.Y / 8 * 8);
				ExploredMap.Team.Remember("ore", g.Key, near.X / 8 * 8, near.Y / 8 * 8);
			}
		}

		public static string Where(Microsoft.Xna.Framework.Vector2 p) => $"({(int)(p.X / 16)},{(int)(p.Y / 16)})";
	}
}
