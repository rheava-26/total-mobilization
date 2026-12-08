using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Agents.Body;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// <c>peek_chest</c>: what a nearby chest holds, read only. A chest within reach (the body would open it where it stands) or a chest seen within N tiles (a landmark the agent has seen; default 40, at most 120) is listed
	/// stack by stack; nothing is taken, nothing is opened, no other player's use of the chest is disturbed. A locked chest says it is locked and shows nothing, as a player sees no contents through a lock.
	/// With no argument the nearest seen chest is listed; chest= (an index from look / status) or tile=[x,y] (any tile of the chest) names one.
	/// </summary>
	internal static class AgentChestPeek
	{
		public const int DefaultRadius = 40, MaxRadius = 120;

		public static object Run(Agent a, JObject j)
		{
			var b = a.Body as AgentBody ?? throw new ArgumentException("this body has no hands to look into a chest with");
			var n = a.Soldier; if (n == null) throw new ArgumentException("the body is not in the world (dead or in reserve): a chest can be looked into with a living body");
			int radius = Math.Clamp((int?)j["radius"] ?? DefaultRadius, 1, MaxRadius);
			Point f = b.FeetTile; int ci = -1;
			if (j["chest"] != null && j["chest"].Type != JTokenType.Null)
			{
				ci = (int)j["chest"];
				if (ci < 0 || ci >= Main.maxChests || Main.chest[ci] == null) throw new ArgumentException($"no chest with index {ci} (a chest's index is in status and look; peek_chest looks at world chests, 0 and up)");
			}
			else if (j["tile"] is JArray t && t.Count == 2)
			{
				int tx = (int)t[0], ty = (int)t[1];
				for (int dx = 0; dx >= -1 && ci < 0; dx--) for (int dy = 0; dy >= -1 && ci < 0; dy--) ci = Chest.FindChest(tx + dx, ty + dy);
				if (ci < 0) throw new ArgumentException($"no chest at ({tx},{ty})");
			}
			else
			{
				double best = double.MaxValue;
				foreach (var l in a.Explored.Landmarks.Values.ToList())
				{
					if (l.Kind != "chest" || l.Gone) continue;
					int idx = Chest.FindChest(l.X, l.Y); if (idx < 0) continue;
					double d = Dist(f, Main.chest[idx]); if (d < best) { best = d; ci = idx; }
				}
				if (ci < 0 || best > radius) throw new ArgumentException($"no chest seen within {radius} tiles of you" + (ci >= 0 ? $" (the nearest seen one is {best:0} tiles away: chest {ci})" : "") + "; explore, or raise radius (up to " + MaxRadius + ")");
			}
			Chest c = Main.chest[ci];
			double dist = Dist(f, c);
			bool inReach = AgentBody.ChestInReach(n, ci);
			bool seen = inReach || a.Explored.Landmarks.TryGetValue("chest:" + c.x + ":" + c.y, out var lm) && !lm.Gone;
			if (!inReach && dist > radius) throw new ArgumentException($"chest {ci} at ({c.x},{c.y}) is {dist:0} tiles away; peek_chest looks at a chest within reach or within {radius} tiles that you have seen (raise radius, up to {MaxRadius})");
			if (!inReach && !seen) throw new ArgumentException($"chest {ci} at ({c.x},{c.y}) has not been seen by you yet; walk until it is on screen, then peek");
			var o = new JObject { ["chest"] = ci, ["x"] = c.x, ["y"] = c.y, ["tiles_away"] = Math.Round(dist, 1), ["in_reach"] = inReach, ["read_only"] = true };
			if (!string.IsNullOrWhiteSpace(c.name)) o["label"] = c.name;
			if (Chest.IsLocked(c.x, c.y)) { o["locked"] = true; o["note"] = "locked: its contents cannot be seen. A Golden Key (a Shadow Key for a shadow chest) in the bag opens it with body_open_chest"; return o; }
			var lines = new JArray(); int stacks = 0;
			for (int i = 0; i < c.item.Length; i++)
			{
				Item it = c.item[i]; if (it == null || it.IsAir) continue;
				stacks++; lines.Add($"{i}: {it.Name}{(it.stack > 1 ? " x" + it.stack : "")}");
			}
			o["stacks"] = stacks; o["slots"] = c.item.Length; o["items"] = lines;
			AgentChestMemory.Remember(a, ci, "peek");
			o["note"] = stacks == 0 ? "empty" : "nothing was taken. " + (inReach ? "It is within reach: body_take_from_chest takes a stack where you stand." : "To take from it, body_take_from_chest walks to it and takes the stack you name.");
			return o;
		}

		/// <summary>Tiles from the body's feet to the chest's centre.</summary>
		private static double Dist(Point feet, Chest c) => Math.Sqrt((c.x + 1 - feet.X) * (double)(c.x + 1 - feet.X) + (c.y + 1 - feet.Y) * (double)(c.y + 1 - feet.Y));
	}
}
