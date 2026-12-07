using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Scripts;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// What belongs to the squad and the humans, so loot detours and "interesting" events leave it alone: a chest an agent placed, a chest inside a valid house,
	/// and anything close to the squad's home (the world spawn, an agent's bed spawn, a human's bed or spawn point).
	/// </summary>
	public static class AgentTeam
	{
		/// <summary>Tiles around a home point that count as the team's own ground.</summary>
		public const int HomeRadius = 30;
		private static readonly Dictionary<long, (uint Tick, bool Team)> _cache = new();
		private const uint CacheTicks = 60 * 20;

		/// <summary>Home points: the world spawn, every agent's bed spawn (when set) and every human's bed or spawn point (when set).</summary>
		public static List<Point> HomePoints()
		{
			var l = new List<Point> { new Point(Main.spawnTileX, Main.spawnTileY) };
			foreach (var a in AgentRegistry.Snapshot())
			{
				if (a.Body is AgentBody ab && ab.Inv != null && ab.Inv.SpawnX >= 0 && ab.Inv.SpawnY >= 0) l.Add(new Point(ab.Inv.SpawnX, ab.Inv.SpawnY));
			}
			foreach (var h in AgentWorldDriver.HumanSlots())
			{
				var p = Main.player[h.Slot];
				if (p != null && p.SpawnX >= 0 && p.SpawnY >= 0) l.Add(new Point(p.SpawnX, p.SpawnY));
			}
			return l;
		}

		/// <summary>The tile is within <see cref="HomeRadius"/> tiles of a home point.</summary>
		public static bool InTeamZone(int x, int y)
		{
			foreach (var p in HomePoints()) if (Math.Abs(p.X - x) <= HomeRadius && Math.Abs(p.Y - y) <= HomeRadius) return true;
			return false;
		}

		/// <summary>The chest whose top-left tile is (x,y) is the team's: one an agent placed, one inside a valid house, or one near the squad's home. A house check is cached for 20 s.</summary>
		public static bool IsTeamChest(int x, int y)
		{
			foreach (var a in AgentRegistry.Snapshot()) if (a.Body is AgentBody ab && ab.Inv != null && ab.Inv.IsOwnChest(x, y)) return true;
			if (InTeamZone(x, y)) return true;
			long key = ((long)x << 32) | (uint)y; uint now = Main.GameUpdateCount;
			if (_cache.TryGetValue(key, out var c) && now - c.Tick < CacheTicks) return c.Team;
			bool house = false;
			try { house = BuildScript.HousingValid(x, y - 1); } catch (Exception) { }
			_cache[key] = (now, house);
			if (_cache.Count > 4000) _cache.Clear();
			return house;
		}

		public static void Reset() => _cache.Clear();
	}
}
