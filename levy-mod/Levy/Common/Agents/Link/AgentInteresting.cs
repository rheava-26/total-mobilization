using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Perception;
using Levy.Common.Agents.Scripts;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The finds a player would call out, as events: valuable ore and gems newly on screen (ore_found), an abandoned house or cabin (house_found), an unusual biome or structure on screen
	/// (place_found: underground desert, glowing mushroom, granite or marble cave, jungle temple, dungeon, the evil biomes, a modded biome) and a cave mouth in the ground (place_found).
	/// Chests, crystals, hearts, Life Fruit and statues come from <see cref="AgentWatch"/>. Squadmates' and humans' notable pickups (ally_found) come from <see cref="AgentPeople"/>.
	/// All of them wake the agent by default (it wakes on every kind unless it narrows wake_rules; the group name "interesting" in wake_rules covers them).
	/// </summary>
	public static class AgentInteresting
	{
		/// <summary>Every "something worth a look" kind, for the wake_rules group "interesting".</summary>
		public static readonly string[] Kinds = { "chest_found", "crystal_found", "statue_found", "house_found", "ore_found", "place_found", "ally_found", "altar_found", "orb_found" };
		/// <summary>Seen things are news again after this long off screen.</summary>
		public const uint OreForget = 60 * 60 * 5, PlaceForget = 60 * 60 * 10;

		private sealed class State { public readonly Dictionary<string, uint> Seen = new(); public int Scans; }
		private static readonly ConditionalWeakTable<Agent, State> _st = new();

		/// <summary>True when the key was seen within <paramref name="forget"/> ticks (and refreshes it); false the first time or after it was gone that long.</summary>
		private static bool Known(State s, string key, uint forget)
		{
			uint now = Main.GameUpdateCount;
			bool known = s.Seen.TryGetValue(key, out uint last) && now >= last && now - last < forget;
			s.Seen[key] = now;
			return known;
		}

		public static void AfterScan(Agent a)
		{
			var v = a.View; if (v == null || Main.GameUpdateCount < 30) return;
			var s = _st.GetOrCreateValue(a); s.Scans++;
			Ore(a, v, s); House(a, v, s); Places(a, v, s);
			if (s.Scans % 5 == 0) CaveMouth(a, v, s);
		}

		private static string Dir(AgentView v, SeenThing t) => SoundCues.Dir(v.Body, new Vector2(t.X * 16 + 8, t.Y * 16 + 8));

		// ------------------------------------------------------------------------------------------------ valuable ore and gems
		private static void Ore(Agent a, AgentView v, State s)
		{
			var fresh = new List<SeenThing>();
			foreach (var g in v.Things.Where(t => (t.Kind == "ore" || t.Kind == "gem") && BodyScript.ValuableOre(t)).GroupBy(t => t.Name))
			{
				var near = g.OrderBy(t => t.Dist).First();
				if (Known(s, "ore:" + g.Key, OreForget)) continue;
				fresh.Add(near);
			}
			if (fresh.Count == 0) return;
			AgentRegistry.Emit(a, "ore_found", "Valuable ore on screen: " + string.Join(", ", fresh.Select(t => $"{t.Name} {Dir(v, t)} {t.Dist:0} tiles at ({t.X},{t.Y})")) + ".",
				new JObject { ["ores"] = new JArray(fresh.Select(t => new JObject { ["name"] = t.Name, ["x"] = t.X, ["y"] = t.Y })) });
		}

		// ------------------------------------------------------------------------------------------------ an abandoned house or cabin
		/// <summary>A house is the player-craftable house walls on screen (what a wooden cabin or a brick house is lined with): 60 or more tiles of them, a long way from the squad's home and with no build script running.</summary>
		private static void House(Agent a, AgentView v, State s)
		{
			if (!v.Counts.TryGetValue("house_wall", out int n) || n < 60) return;
			if (AgentRegistry.Snapshot().Any(o => o.Script is BuildScript)) return;
			int cx = v.Counts["house_x"] / n, cy = v.Counts["house_y"] / n;
			if (AgentTeam.InTeamZone(cx, cy)) return;
			int sx = cx / 40 * 40, sy = cy / 30 * 30;
			if (!a.Explored.Remember("house", "Abandoned house", sx, sy)) return;
			ExploredMap.Team.Remember("house", "Abandoned house", sx, sy);
			AgentRegistry.Emit(a, "house_found", $"A house or cabin on screen, about {SoundCues.Dir(v.Body, new Vector2(cx * 16 + 8, cy * 16 + 8))} ({cx},{cy}); {n} tiles of house wall. Nobody on your team built it.",
				new JObject { ["x"] = cx, ["y"] = cy, ["wall_tiles"] = n });
		}

		// ------------------------------------------------------------------------------------------------ places: biomes and structures
		private static void Places(Agent a, AgentView v, State s)
		{
			var names = new List<string>();
			void P(string key, int min, string name) { if (v.Counts.TryGetValue(key, out int n) && n >= min && !Known(s, "place:" + name, PlaceForget)) names.Add(name); }
			P("b_dungeon", 250, "Dungeon"); P("b_temple", 40, "Jungle Temple"); P("b_mushroom", 100, "Glowing Mushroom"); P("b_marble", 300, "Marble cave"); P("b_granite", 300, "Granite cave");
			P("b_udesert", 300, "Underground Desert"); P("b_corruption", 200, "Corruption"); P("b_crimson", 200, "Crimson"); if (Main.hardMode) P("b_hallow", 125, "Hallow"); P("b_hive", 100, "Bee Hive");
			foreach (var kv in v.Counts) if (kv.Key.StartsWith("b_mod:") && kv.Value >= 300) { string m = kv.Key.Substring(6); P(kv.Key, 300, m == "CalamityMod" ? "Calamity biome" : m + " biome"); }
			if (names.Count == 0) return;
			AgentRegistry.Emit(a, "place_found", "New place on screen: " + string.Join(", ", names) + ".", new JObject { ["places"] = new JArray(names) });
		}

		/// <summary>A cave mouth, seen from the surface: a column whose first ground lies 10 or more tiles below the ground on both sides 5 tiles away (a pit, a ravine, a hole that leads down), 8 or more tiles from the body (the body's own shaft does not count). Looked for every fifth scan.</summary>
		private static void CaveMouth(Agent a, AgentView v, State s)
		{
			var b = a.Body; if (b == null || b.FeetTile.Y >= Main.worldSurface) return;
			int bx = (int)(v.Body.X / 16f);
			for (int x = v.Rect.Left + 8; x < v.Rect.Right - 8; x += 3)
			{
				if (Math.Abs(x - bx) < 8 || !Terrain.InWorld(x - 5, 60) || !Terrain.InWorld(x + 5, 60)) continue;
				int g = BodyScript.SurfaceAt(x); if (g < 60 || g > Main.worldSurface + 60 || !v.IsLit(x, g - 2)) continue;
				int gl = BodyScript.SurfaceAt(x - 5), gr = BodyScript.SurfaceAt(x + 5), top = Math.Min(gl, gr);
				if (g - gl < 8 || g - gr < 8 || g - top < 10) continue;
				int sx = x / 40 * 40;
				if (!a.Explored.Remember("cave_entrance", "Cave entrance", sx, g / 30 * 30)) continue;
				ExploredMap.Team.Remember("cave_entrance", "Cave entrance", sx, g / 30 * 30);
				AgentRegistry.Emit(a, "place_found", $"A cave entrance in the ground, {SoundCues.Dir(v.Body, new Vector2(x * 16 + 8, g * 16 + 8))} {Math.Abs(x - bx)} tiles at ({x},{g}); it drops {g - top}+ tiles below the ground around it.", new JObject { ["places"] = new JArray("Cave entrance"), ["x"] = x, ["y"] = g });
				return;
			}
		}
	}
}
