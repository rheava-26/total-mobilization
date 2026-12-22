using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Movement;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;
using Newtonsoft.Json.Linq;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// Where an agent body appears. A player who spawns over a hole steers aside or places a block in the first half second; an agent's model needs seconds, so the body supplies that reaction.
	/// (1) SPREAD: every agent body spawn (the first, a respawn, a rejoin) lands on a random column within <see cref="SpreadTiles"/> of the spawn point, on the nearest standable floor to it, so bodies do not stack in one column.
	/// (2) SAFE: when the fall below the spawn point would hurt (past the free fall the body's fall damage uses), the body appears on the nearest standable floor within <see cref="SearchTiles"/> instead, and the agent is told.
	/// Standable and hazard-free are the agent route planner's own tests (<see cref="PathSearch.AStand"/>). Agent bodies only; an ordinary levy never reaches this code.
	/// Switches: LEVY_SPAWNSPREAD=0 (spread), LEVY_SAFERESPAWN=0 (safe relocation + the event line), LEVY_SPAWNDIGWARN=0 (the dig warning).
	/// </summary>
	public static class AgentSafeRespawn
	{
		public static bool SpreadOn = Environment.GetEnvironmentVariable("LEVY_SPAWNSPREAD") != "0";
		public static bool SafeOn = Environment.GetEnvironmentVariable("LEVY_SAFERESPAWN") != "0";
		public static bool DigWarnOn = Environment.GetEnvironmentVariable("LEVY_SPAWNDIGWARN") != "0";
		/// <summary>Free fall of a body's fall damage (SoldierNPC.Fall_Update: 25 plus the gear's extra fall; the gear is not known before the body exists).</summary>
		public const int FreeFall = 25;
		public const int SpreadTiles = 10, SearchTiles = 40, SearchRows = 12;
		public static long Spread, Relocated, KeptPlain;
		public static string LastNote;

		/// <summary>What the next respawn event of a levy says (set when the body was placed; AgentWatch reads it).</summary>
		internal static readonly Dictionary<int, (string Text, JObject Info, uint Tick)> Notes = new();

		/// <summary>Rows a body falls from feet tile (x, feetY) before it lands: 0 on a floor, int.MaxValue into lava or out of the world. <paramref name="wet"/>: it lands in deep water (no damage).</summary>
		public static int DropDepth(int x, int feetY, out bool wet)
		{
			wet = false;
			int skip = TileNav.IsBodyClear(x, feetY) ? 0 : 3; // inside blocks (a plug over the hole): the three rows the blocks reach are not a narrow gap
			for (int k = 0; k < Main.maxTilesY; k++)
			{
				int y = feetY + k;
				if (!TileNav.InBounds(x, y + 1)) return int.MaxValue;
				if (TileNav.HasLava(x, y) || TileNav.HasLava(x, y + 1)) return int.MaxValue;
				if (TileNav.IsDeepWater(x, y)) { wet = true; return k; }
				if (k == 0 && !TileNav.IsBodyClear(x, y)) continue; // the spawn spot is inside blocks (a plug laid over the hole): the body is pushed out and falls on down the shaft
				if (TileNav.IsFloor(x, y + 1) || (TileNav.IsFloor(x - 1, y + 1) && TileNav.IsFloor(x + 1, y + 1)) || (k >= skip && !TileNav.IsBodyClear(x, y + 1))) return k;
			}
			return int.MaxValue;
		}

		/// <summary>The fall under the world spawn point (rows), for the dig warning.</summary>
		public static int SpawnDrop() { int d = DropDepth(Main.spawnTileX, Main.spawnTileY - 1, out bool wet); return wet ? 0 : d; }

		private static bool Hurts(int depth, bool wet) => !wet && depth > FreeFall && SoldierNPC.AgentFallDamageEnabled;

		/// <summary>
		/// The bottom-centre where agent <paramref name="rec"/>'s body should appear, for a spawn wanted at <paramref name="wanted"/> (bottom-centre, the spawn tile's top edge). <paramref name="label"/> names the point in the event ("spawn" or "bed").
		/// Anything unexpected returns the wanted position.
		/// </summary>
		public static Vector2 Adjust(SoldierRecord rec, Vector2 wanted, string label = "spawn", string verb = "Respawned")
		{
			try
			{
				if (rec != null) Notes.Remove(rec.Id); // a note is for the placement that made it
				bool spread = SpreadOn && label != "bed"; // a bed spawn stays on the bed unless the bed is over a hurting drop
				if (rec == null || !rec.AgentMode || (!spread && !SafeOn)) return wanted;
				int sx = (int)(wanted.X / 16f), sy = (int)(wanted.Y / 16f), feetY = sy - 1;
				int depth = DropDepth(sx, feetY, out bool wet);
				bool hurts = Hurts(depth, wet);
				Point? pick = null; int moved = 0;
				if (spread)
				{
					int target = sx + Main.rand.Next(-SpreadTiles, SpreadTiles + 1);
					pick = Nearest(sx, feetY, target, SpreadTiles);
					if (pick == null && hurts && SafeOn) pick = Nearest(sx, feetY, sx, SearchTiles);
					if (pick == null && !hurts) pick = Nearest(sx, feetY, target, SearchTiles); // nothing within the spread: any near floor, else the plain spawn
				}
				else if (hurts && SafeOn) pick = Nearest(sx, feetY, sx, SearchTiles);
				string note = null; JObject info = null;
				if (hurts && SafeOn)
				{
					string drop = depth == int.MaxValue ? "over lava or a drop with no floor" : $"over a {depth}-tile drop";
					string who = label == "bed" ? "your bed" : "the spawn point";
					if (pick != null)
					{
						note = $"{verb} beside {(label == "bed" ? "your bed" : "spawn")}: {who} is {drop}. Block the shaft to respawn on it again.";
						info = new JObject { ["spawn_drop"] = depth == int.MaxValue ? -1 : depth, ["relocated"] = true, ["at"] = new JArray(pick.Value.X, pick.Value.Y), ["point"] = label };
						Relocated++;
					}
					else
					{
						note = $"{verb} at {(label == "bed" ? "your bed" : "the spawn point")}: it is {drop} and no safe floor is within {SearchTiles} tiles.";
						info = new JObject { ["spawn_drop"] = depth == int.MaxValue ? -1 : depth, ["relocated"] = false, ["point"] = label };
						KeptPlain++;
						ModContent_Log($"agent {rec.Name}: spawn ({sx},{sy}) is {drop}; no safe floor within {SearchTiles} tiles, kept the plain spawn");
					}
				}
				if (note != null) { Notes[rec.Id] = (note, info, Main.GameUpdateCount); LastNote = note; }
				if (pick == null) return wanted;
				moved = pick.Value.X - sx; if (moved != 0 || pick.Value.Y != feetY) Spread++;
				return TileNav.BottomCentre(pick.Value.X, pick.Value.Y);
			}
			catch (Exception e) { ModContent_Log("safe respawn failed: " + e.Message); return wanted; }
		}

		private static void ModContent_Log(string s) { try { Levy.Instance?.Logger.Info("[AgentLink] " + s); } catch (Exception) { } }

		/// <summary>The standable, hazard-free tile within <paramref name="win"/> columns of (sx) and <see cref="SearchRows"/> rows of the spawn feet row that is nearest to column <paramref name="target"/>; same height preferred, a floor's lip disliked.</summary>
		private static Point? Nearest(int sx, int feetY, int target, int win)
		{
			Point? best = null; int bestCost = int.MaxValue;
			for (int x = sx - win; x <= sx + win; x++)
				for (int dy = -SearchRows; dy <= SearchRows; dy++)
				{
					int y = feetY + dy;
					if (!TileNav.InBounds(x, y) || !PathSearch.AStand(x, y)) continue;
					int cost = Math.Abs(x - target) * 2 + Math.Abs(dy) * 3;
					for (int c = x - 2; c <= x + 2; c++) if (!TileNav.IsFloor(c, y + 1)) cost += 3; // columns beside it with no floor: a lip or a shaft edge
					if (cost < bestCost) { bestCost = cost; best = new Point(x, y); }
				}
			return best;
		}

		/// <summary>The respawn event's text with the placement note, once.</summary>
		internal static string TakeNote(int levyId, out JObject info)
		{
			info = null;
			if (!Notes.TryGetValue(levyId, out var n)) return null;
			Notes.Remove(levyId);
			if (Main.GameUpdateCount - n.Tick > 3600) return null;
			info = n.Info; return n.Text;
		}
	}
}
