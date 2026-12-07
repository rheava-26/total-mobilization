using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Why an agent's body is gone. A death carries its cause (the killer a player's death would name: the creature, its projectile, lava, a fall of N tiles, drowning, a tile hazard, damage over time with the debuffs
	/// that were on the body, the emptiness spray), the HP the body had a moment before, where and when, and who was near; a body that left the world WITHOUT dying says that instead (put in reserve, its slot taken
	/// by another creature, taken off the field by a Levy cleanup, or simply no longer there) so an agent never has to guess.
	/// </summary>
	public static class AgentDeaths
	{
		private static readonly Dictionary<int, JObject> _last = new();
		public static long Recorded;

		/// <summary>Roster hook (the body's death path): works out the cause from what the body remembers of its last hit. Main thread.</summary>
		public static void Record(SoldierNPC b, int killerType, string killerName)
		{
			try
			{
				var rec = b?.Record; var n = b?.NPC; if (rec == null || n == null) return;
				var a = AgentRegistry.ByLevy(rec.Id);
				string kind, cause;
				var buffs = new List<string>();
				for (int i = 0; i < NPC.maxBuffs; i++) if (n.buffType[i] > 0 && n.buffTime[i] > 0 && Main.debuff[n.buffType[i]]) buffs.Add(BuffLabel(n.buffType[i]));
				string name = string.IsNullOrWhiteSpace(killerName) ? null : killerName.Trim();
				if (b.DiedOfDot) { kind = "damage_over_time"; cause = "damage over time" + (buffs.Count > 0 ? " from " + string.Join(", ", buffs) : " (no debuff was left on the body to name)"); }
				else if (killerType == LevyConstants.EnvKillerFall && b.LastFallTiles > 0 && (name == null || name == global::Levy.Common.Util.LevyUtil.T("Damage.KillerFall"))) { kind = "fall"; cause = $"a fall of {b.LastFallTiles} tiles (25 are free)"; }
				else if (killerType == LevyConstants.EnvKillerLava) { kind = "lava"; cause = "lava"; }
				else if (killerType == LevyConstants.EnvKillerDrowning) { kind = "drowning"; cause = "drowning (out of breath underwater)"; }
				else if (killerType == LevyConstants.EnvKillerHazard) { kind = "tile_hazard"; cause = "a hazardous tile (spikes, a trap or similar)"; }
				else if (killerType == LevyConstants.EnvKillerSpray) { kind = "spray"; cause = "the Emptiness Spray"; }
				else if (b.LastAttackerIndex >= 0 && b.LastAttackerIndex < Main.maxNPCs && Main.npc[b.LastAttackerIndex].active) { var k = Main.npc[b.LastAttackerIndex]; kind = "creature"; cause = (k.boss ? "the boss " : "") + (name ?? k.GivenOrTypeName) + $" ({(int)(k.Distance(n.Center) / 16f)} tiles away when the body fell)"; }
				else if (killerType > 0 && killerType < Terraria.ModLoader.NPCLoader.NPCCount) { kind = "creature"; cause = name ?? Lang.GetNPCNameValue(killerType); }
				else if (b.LastAttackerProjType >= 0 && name != null) { kind = "projectile"; cause = "a " + name + " (its owner is not known)"; }
				else if (name != null) { kind = "other"; cause = name; }
				else { kind = "unknown"; cause = "no recorded source: no creature, projectile, fall, lava, drowning, tile hazard or damage over time was noted before the body fell"; }
				var o = new JObject { ["cause"] = cause, ["kind"] = kind, ["x"] = (int)(n.Center.X / 16f), ["y"] = (int)(n.Center.Y / 16f), ["hp_max"] = rec.MaxHp, ["day"] = Main.dayTime, ["clock"] = ClockText() };
				if (a != null && a.LastLife >= 0) o["hp_before"] = a.LastLife;
				if (a != null && a.LastHitTick > 0) o["last_hit_s_ago"] = Math.Round((Main.GameUpdateCount - a.LastHitTick) / 60.0, 1);
				if (buffs.Count > 0) o["debuffs"] = new JArray(buffs);
				var near = Nearby(n); if (near.Count > 0) o["near"] = new JArray(near);
				if (n.lavaWet) o["in_lava"] = true; if (n.wet) o["in_water"] = true;
				o["commander"] = rec.CommanderName; var humans = AgentWorldDriver.HumanNames(); if (humans.Count > 0) o["humans_in_world"] = new JArray(humans);
				lock (_last) _last[rec.Id] = o;
				Recorded++;
			}
			catch (Exception e) { AgentFault.Log("the death cause", e); }
		}

		/// <summary>The recorded cause of this levy's last death (and forgets it), or null when the death path never ran for it.</summary>
		public static JObject Take(int levyId) { lock (_last) { if (_last.TryGetValue(levyId, out var o)) { _last.Remove(levyId); return o; } } return null; }

		/// <summary>Hostile creatures within 25 tiles, nearest first, with their distance (the cause may be one the body never recorded).</summary>
		private static List<string> Nearby(NPC body)
		{
			var l = new List<(float d, string s)>();
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC m = Main.npc[i]; if (!m.active || m.friendly || m.townNPC || m.lifeMax <= 5 || m.whoAmI == body.whoAmI) continue;
				float d = m.Distance(body.Center) / 16f; if (d <= 25f) l.Add((d, $"{m.GivenOrTypeName} {(int)d} tiles"));
			}
			return l.OrderBy(x => x.d).Take(5).Select(x => x.s).ToList();
		}

		private static string BuffLabel(int type) { try { string s = Lang.GetBuffName(type); return string.IsNullOrWhiteSpace(s) ? "buff " + type : s; } catch (Exception) { return "buff " + type; } }

		private static string ClockText()
		{
			double t = Main.time; if (!Main.dayTime) t += 54000.0; double h = (t / 3600.0 + 4.5) % 24.0;
			return $"{(int)h:00}:{(int)((h - Math.Floor(h)) * 60):00} {(Main.dayTime ? "day" : "night")}";
		}

		/// <summary>An agent whose record says alive and whose body NPC is no longer in the world: says why as far as the game knows. Null while the body is there.</summary>
		public static string WhyBodyGone(Agent a, int lastWho, int lastType)
		{
			var r = a.Record; if (r == null) return "the levy record is gone (removed from the roster)";
			if (lastWho < 0) return "the body has not been in the world yet: it is waiting to be deployed";
			if (r.Reserve) return "put in reserve (recalled off the field; the record is alive)";
			if (r.StoodDown) return "stood down";
			if (r.Dead) return "dead";
			if (lastWho >= 0 && lastWho < Main.maxNPCs)
			{
				NPC m = Main.npc[lastWho];
				if (m.active && !(m.ModNPC is SoldierNPC)) return $"its NPC slot ({lastWho}) was taken by a {m.GivenOrTypeName}: the body was removed without a death and the slot reused";
				if (m.active && m.ModNPC is SoldierNPC s && s.Record != null && s.Record.Id != r.Id) return $"its NPC slot ({lastWho}) now holds another levy ({s.Record.Name})";
				if (m.active) return "the body NPC is still there but the record no longer points at it (record BodyIndex " + r.BodyIndex + ")";
			}
			return "taken off the field without a death: a Levy cleanup (despawn, desertion, retire) or the game removed it; the record was never marked dead (HasBody=" + r.HasBody + ", BodyIndex=" + r.BodyIndex + ")";
		}
	}
}
