using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// (agent) The way the body came: the tiles it stood on (walking, swimming, on a rope), one every few tiles, oldest first. A loop is cut out when the body comes back near where it stood before, a teleport or a
	/// death starts it again. return_home goes back along it when it leads home and home is deep above (LEVY_BREADCRUMB): the way down a body walked, fell or dug is open, where a straight way home is often rock.
	/// </summary>
	internal sealed class Trail
	{
		/// <summary>Lab switch: LEVY_BREADCRUMB=0 records no trail, and return_home plans straight for home.</summary>
		internal static readonly bool On = Environment.GetEnvironmentVariable("LEVY_BREADCRUMB") != "0";
		public const int Spacing = 3, Max = 4000, LoopTiles = 2;
		public readonly List<Point> Points = new();
		public static long Recorded, LoopsCut, Breaks;

		/// <summary>One tick of the body: a new point once the feet stand three tiles or more from the last one.</summary>
		public void Tick(AgentBody b, SoldierNPC n)
		{
			if (!On || n == null) return;
			if (!n.IsAlive) { Break(); return; }
			if (Main.GameUpdateCount % 6 != 0) return;
			var npc = n.NPC;
			bool footing = n.AgentGrounded || npc.wet || b.Kinematic != null;   // standing, swimming, or held on a rope
			if (!footing) return;
			var f = b.FeetTile;
			if (Points.Count > 0)
			{
				var last = Points[Points.Count - 1];
				if (Math.Abs(f.X - last.X) + Math.Abs(f.Y - last.Y) < Spacing) return;
				// back near a point it stood on before: the loop since then is cut out (the way back skips the wander)
				for (int i = Points.Count - 2; i >= 0; i--)
				{
					var p = Points[i];
					if (Math.Abs(p.X - f.X) <= LoopTiles && Math.Abs(p.Y - f.Y) <= LoopTiles) { Points.RemoveRange(i + 1, Points.Count - i - 1); LoopsCut++; break; }
				}
			}
			Points.Add(f); Recorded++;
			if (Points.Count > Max) Points.RemoveAt(0);
		}

		public void Break() { if (Points.Count > 0) Breaks++; Points.Clear(); }

		/// <summary>
		/// The way back to <paramref name="home"/> along the trail, from the body's end: the points from the one nearest the body back to the one nearest home (within <paramref name="homeTiles"/> of it), or null when
		/// the trail does not start near home, does not end near the body, or goes round more than four times the straight way plus 60 tiles. <paramref name="why"/> says which.
		/// </summary>
		public List<Point> Back(Point feet, Point home, int homeTiles, out string why)
		{
			why = "";
			if (Points.Count < 2) { why = "no trail"; return null; }
			int ih = -1; float bh = float.MaxValue;
			for (int i = 0; i < Points.Count; i++) { float d = Vector2.Distance(Points[i].ToVector2(), home.ToVector2()); if (d < bh) { bh = d; ih = i; } }
			if (bh > homeTiles) { why = $"the trail comes no nearer home than {bh:0} tiles"; return null; }
			int ib = -1; float bb = float.MaxValue;
			for (int i = Points.Count - 1; i > ih; i--) { float d = Vector2.Distance(Points[i].ToVector2(), feet.ToVector2()); if (d < bb) { bb = d; ib = i; } }
			if (ib < 0 || bb > 8) { why = "the trail does not pass where the body stands"; return null; }
			double len = 0; for (int i = ib; i > ih; i--) len += Vector2.Distance(Points[i].ToVector2(), Points[i - 1].ToVector2());
			float straight = Vector2.Distance(feet.ToVector2(), home.ToVector2());
			if (len > 4 * straight + 60) { why = $"the way it came is {len:0} tiles for {straight:0} straight"; return null; }
			var back = new List<Point>(ib - ih + 1);
			for (int i = ib; i >= ih; i--) back.Add(Points[i]);
			return back;
		}
	}
}
