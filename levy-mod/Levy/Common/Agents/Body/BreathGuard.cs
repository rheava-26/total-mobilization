using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// BREATH (agent bodies only; tools/agents/MOVEMENT_AUDIT.md, "breath"). A player manages the breath meter: it dives only as far as one breath carries, and comes up for air when the bubbles run low.
	/// The rules are Terraria's (Player.CheckDrowning, run on the body's dummy by AGENTDROWN): under water the meter falls one point every <c>breathCDMax</c> ticks (7; x6 with a Diving Helmet or Diving Gear; +1
	/// while a Breathing Reed is held) from <c>breathMax</c> (200), so a plain breath lasts 1,400 ticks; in air it comes back three points a tick. Gills (unless For the Worthy), a Neptune's or Celestial Shell (merfolk),
	/// the Turtle mount and shimmering breathe under water. Lava and shimmer never drown (Collision.DrownCollision skips them); water and honey do.
	/// <para/>Three parts: <see cref="Budget"/> (the planners' dive limit: LEVY_BREATHPLAN), the surfacing reflex (<see cref="SurfaceAction"/>, run by <see cref="AgentBody"/> ahead of the action: LEVY_BREATH), and the
	/// <c>breath_low</c> event (LEVY_BREATHLOW). Each switch is on unless set to 0. An ordinary levy never reaches this code.
	/// </summary>
	internal static class BreathGuard
	{
		/// <summary>LEVY_BREATH=0: no surfacing reflex (the body dives on until its action ends or it drowns, as before).</summary>
		internal static bool On = Environment.GetEnvironmentVariable("LEVY_BREATH") != "0";
		/// <summary>LEVY_BREATHPLAN=0: the route search and the trip planner take any stretch under water, however long.</summary>
		internal static bool PlanOn = Environment.GetEnvironmentVariable("LEVY_BREATHPLAN") != "0";
		/// <summary>LEVY_BREATHLOW=0: no breath_low event.</summary>
		internal static bool EventOn = Environment.GetEnvironmentVariable("LEVY_BREATHLOW") != "0";

		/// <summary>The share of a full breath a planned dive may use (the rest is the margin: the walk is slower than planned, the water moves, a fight).</summary>
		internal const float PlanShare = 0.6f;
		/// <summary>Ticks a swim step takes, by direction (measured on the bench, fix10b: 18 to 20 rows up in 250 to 270 ticks, about 13 a row; a wet NPC moves at half its velocity).</summary>
		internal const float TicksUp = 13f, TicksSide = 14f, TicksDown = 10f;

		/// <summary>Surfacings started so far (the lab reads the change over a trial).</summary>
		public static long Surfacings, Futile, Events;
		/// <summary>The last surfacing lines (lab).</summary>
		public static readonly List<string> Log = new();
		internal static void Note(string s) { Log.Add($"t{Main.GameUpdateCount} {s}"); if (Log.Count > 60) Log.RemoveAt(0); }

		// ---------------------------------------------------------------- the meter, read off the dummy
		/// <summary>The body drowns at all: drowning is on for it and nothing lets it breathe water (gills, merfolk, the Turtle mount, shimmering).</summary>
		internal static bool CanDrown(SoldierNPC s)
		{
			var d = s?.Dummy; if (d == null || !s.DrownsHere) return false;
			if (d.gills && !Main.getGoodWorld) return false;   // Player.CheckDrowning: gills flip the flag (For the Worthy: they drown in air instead)
			if (d.accMerman || d.shimmering) return false;
			if (d.mount != null && d.mount.Active && d.mount.Type == MountID.Turtle) return false;
			return true;
		}
		/// <summary>Ticks of breath a full meter holds, and what is left now (<c>breath x breathCDMax</c> less the step already counted).</summary>
		internal static void Meter(SoldierNPC s, out int full, out int now, out int cd)
		{
			var d = s.Dummy; cd = Math.Max(1, d.breathCDMax);
			full = Math.Max(1, d.breathMax) * cd; now = Math.Max(0, d.breath * cd - d.breathCD);
		}
		/// <summary>The body's head is under water (or honey), as Player.CheckDrowning tests it.</summary>
		internal static bool HeadWet(SoldierNPC s) { var n = s.NPC; return Collision.DrownCollision(n.position, n.width, n.height, s.Par != null && s.Par.GravDir < 0 ? -1f : 1f); }

		/// <summary>The dive the planners allow this body: ticks of a full breath they may spend under water (<paramref name="full"/>), and the ticks already spent on the current dive (<paramref name="spent"/>, 0 with the head
		/// in air). 0 and 0 when the body does not drown (or the switch is off): no limit.</summary>
		internal static void Budget(SoldierNPC s, out int full, out int spent)
		{
			full = 0; spent = 0;
			if (!PlanOn || s == null || !s.AgentBodyOn || !CanDrown(s)) return;
			Meter(s, out int f, out int now, out _);
			full = (int)(f * PlanShare);
			if (HeadWet(s)) spent = Math.Max(0, f - now);
		}

		/// <summary>A body with its feet in (x, y) has its head (the 10 x 12 px box Collision.DrownCollision tests at the top of the 42 px body) under water or honey: liquid in the tile two rows up that is not lava or shimmer.</summary>
		internal static bool HeadWetAt(int x, int y)
		{
			if (!TileNav.InBounds(x, y - 2)) return false;
			var t = Main.tile[x, y - 2];
			return t.LiquidAmount > 0 && t.LiquidType != LiquidID.Lava && t.LiquidType != LiquidID.Shimmer && !(t.HasUnactuatedTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]);
		}
		private static bool Wet(int x, int y) { if (!TileNav.InBounds(x, y)) return false; var t = Main.tile[x, y]; return t.LiquidAmount > 0 && t.LiquidType != LiquidID.Lava; }
		private static bool Fit(int x, int y) => TileNav.IsBodyClear(x, y) && (TileNav.IsBodyClear(x - 1, y) || TileNav.IsBodyClear(x + 1, y));

		// ---------------------------------------------------------------- the way to air
		private const int R = 40;
		private static float[] _g = new float[(2 * R + 1) * (2 * R + 1)]; private static int[] _from = new int[_g.Length]; private static int[] _stamp = new int[_g.Length]; private static int _gen = 1;
		private static readonly PriorityQueue<int, float> _pq = new();
		/// <summary>The nearest place (by swim time) where the body's head is out of water and it can stay there: a floor to stand on, or the top of the water. The way there in feet tiles (start excluded) and its ticks;
		/// false when none is within <see cref="R"/> tiles through open water and air (a flooded pocket sealed by rock).</summary>
		internal static bool WayToAir(Point start, List<Point> way, out float ticks, out bool land, List<Point> ban = null)
		{
			way.Clear(); ticks = 0; land = false;
			if (++_gen == int.MaxValue) { Array.Clear(_stamp, 0, _stamp.Length); _gen = 1; }
			int W = 2 * R + 1, ox = start.X - R, oy = start.Y - R;
			int Idx(int x, int y) => (x - ox) + (y - oy) * W;
			_pq.Clear();
			int si = Idx(start.X, start.Y); _stamp[si] = _gen; _g[si] = 0; _from[si] = -1; _pq.Enqueue(si, 0);
			int found = -1;
			while (_pq.TryDequeue(out int cur, out float pr))
			{
				if (pr > _g[cur] + 0.01f) continue;
				int cx = ox + cur % W, cy = oy + cur / W;
				if (cur != si && !HeadWetAt(cx, cy) && (PathSearch.AStand(cx, cy) || Wet(cx, cy) || Wet(cx, cy - 1)) && !Banned(ban, cx, cy)) { found = cur; land = PathSearch.AStand(cx, cy); break; }
				for (int dy = -1; dy <= 1; dy++)
					for (int dx = -1; dx <= 1; dx++)
					{
						if (dx == 0 && dy == 0) continue;
						int nx = cx + dx, ny = cy + dy;
						if (nx < ox || ny < oy || nx >= ox + W || ny >= oy + W || !TileNav.InBounds(nx, ny) || !Fit(nx, ny) || TileNav.HasLava(nx, ny) || TileNav.HasLava(nx, ny - 1)) continue;
						if (dx != 0 && dy != 0 && (!Fit(cx + dx, cy) || !Fit(cx, cy + dy))) continue;   // no corner cutting through rock
						if (!HeadWetAt(cx, cy) && dy >= 0 && !Wet(nx, ny) && !Wet(nx, ny - 1)) continue;   // (out of the water the search ends; a dry way on is a walk, not a swim)
						float c = dy < 0 ? TicksUp : dy > 0 ? TicksDown : TicksSide; if (dx != 0 && dy != 0) c *= 1.3f;
						float ng = _g[cur] + c; int ni = Idx(nx, ny);
						if (_stamp[ni] == _gen && ng >= _g[ni]) continue;
						_stamp[ni] = _gen; _g[ni] = ng; _from[ni] = cur; _pq.Enqueue(ni, ng);
					}
			}
			if (found < 0) return false;
			ticks = _g[found];
			for (int n = found; n != -1 && n != si; n = _from[n]) way.Add(new Point(ox + n % W, oy + n / W));
			way.Reverse();
			return true;
		}

		private static bool Banned(List<Point> ban, int x, int y) { if (ban == null) return false; foreach (var p in ban) if (Math.Abs(p.X - x) <= 2 && Math.Abs(p.Y - y) <= 2) return true; return false; }

		// ---------------------------------------------------------------- the reflex (AgentBody.Tick)
		/// <summary>Per body: the surfacing in hand, and the watch's own state.</summary>
		internal sealed class State
		{
			public SurfaceAction Surface; public uint NextCheck, Cooldown, LastEvent; public bool EventThisDive; public readonly List<Point> Way = new();
			public object DivesFor; public readonly List<Point> DiveSpots = new();
			/// <summary>An action asked for air before it plans (a trip planned from deep in a dive has little breath to plan with).</summary>
			public bool Force;
			/// <summary>This body's own swim pace against <see cref="WayToAir"/>'s estimate, from its last ways up (1 = as estimated; never below 0.8).</summary>
			public float Pace = 1f;
		}

		/// <summary>The breath the body keeps in hand at the turn: the way up's ticks with half again, and 2.5 s.</summary>
		internal static float Need(float wayTicks, float pace = 1f) => wayTicks * pace * 1.25f + 120f;

		/// <summary>True when the body should start up for air now (its head is under water, it drowns, and what is left of the breath is about what the nearest air takes, with a margin).</summary>
		internal static bool WantAir(SoldierNPC s, State st, out float wayTicks, out bool reachable)
		{
			wayTicks = 0; reachable = false;
			bool force = st.Force; st.Force = false;
			if (!HeadWet(s) || !CanDrown(s)) return false;
			Meter(s, out int full, out int now, out _);
			if (force && now < full) { reachable = WayToAir(TileNav.FeetTile(s.NPC.Bottom), st.Way, out wayTicks, out _); return reachable; }
			if (now > full * 0.8f) return false;   // a fresh breath: nothing to decide yet (and a body that just came up does not go up again)
			reachable = WayToAir(TileNav.FeetTile(s.NPC.Bottom), st.Way, out wayTicks, out _);
			if (!reachable) return false;
			return now <= Math.Max(Need(wayTicks, st.Pace), full * 0.25f);
		}

		/// <summary>An action about to plan a way from under water asks for air first when a third of the breath or more is gone: the plan then has a full breath to spend (TravelAction).</summary>
		internal static bool AskAirBeforePlan(AgentBody b)
		{
			if (!On || !PlanOn) return false;
			var s = b.Npc; if (s == null || !s.AgentBodyOn || !HeadWet(s) || !CanDrown(s)) return false;
			Meter(s, out int full, out int now, out _);
			if (now >= full * 0.65f) return false;
			b.Breath.Force = true; return true;
		}

		/// <summary>The breath_low event: under water, a third of the breath or less left (once a dive, at most once every 10 s).</summary>
		internal static void MaybeEvent(AgentBody b, SoldierNPC s, State st)
		{
			if (!EventOn) return;
			bool wet = HeadWet(s);
			Meter(s, out int full, out int now, out int cd);
			if (!wet && now >= full) { st.EventThisDive = false; return; }
			if (!wet || st.EventThisDive || now > full / 3 || !CanDrown(s) || Main.GameUpdateCount - st.LastEvent < 600) return;
			var ag = Link.AgentRegistry.ByLevy(b.LevyId); if (ag == null) return;
			st.EventThisDive = true; st.LastEvent = Main.GameUpdateCount; Events++;
			bool reach = WayToAir(b.FeetTile, st.Way, out float ticks, out bool land);
			int secs = Math.Max(0, now / 60);
			string where = reach && st.Way.Count > 0 ? $"the nearest air is {(land ? "ground" : "the water's surface")} at ({st.Way[^1].X},{st.Way[^1].Y}), about {Math.Max(1, (int)Math.Round(ticks / 60f))} s of swimming" : "no air is within reach through open water (dig or swim out, or the body drowns)";
			bool up = st.Surface != null;
			string text = $"You are under water and your breath is at {s.Dummy.breath}/{s.Dummy.breathMax}: about {secs} s before you start to drown (2 life every {cd} ticks after that). {where}."
				+ (up ? " Your body is swimming up for air, as a player does, and then goes on with what it was doing." : "");
			var data = new JObject { ["breath"] = s.Dummy.breath, ["breath_max"] = s.Dummy.breathMax, ["seconds_left"] = secs, ["air_reachable"] = reach, ["surfacing"] = up };
			if (reach && st.Way.Count > 0) { data["air"] = new JArray(st.Way[^1].X, st.Way[^1].Y); data["air_s"] = Math.Round(ticks / 60f, 1); data["air_is_ground"] = land; }
			Link.AgentRegistry.Emit(ag, "breath_low", text, data);
		}
	}

	/// <summary>
	/// Up for air, as a player does when the bubbles run low: the body swims the way <see cref="BreathGuard.WayToAir"/> found (the jump key held, the direction toward each step), holds there with its head out until the
	/// meter is full again, and hands the body back. It is run by <see cref="AgentBody"/> in place of the running action, which waits (its clock stopped) and then goes on from where the body is.
	/// </summary>
	internal sealed class SurfaceAction
	{
		private readonly List<Point> _way; private int _i, _ticks, _noGain, _replans; private float _best = float.MaxValue; public bool Breathing; public Point Air; public readonly Point From; public int Ticks => _ticks;
		public string Progress = "";
		private readonly bool _back; private List<Point> _bw; private int _j, _bNo; private float _bBest = float.MaxValue; public bool Back;
		/// <summary><paramref name="back"/>: after the breath the body swims back down the same way to where it turned (a dig goes on at its face: the dig's own steps down a flooded shaft wait on a floor each row).</summary>
		private readonly float _est; public float Pace = -1f; private readonly List<Point> _ban = new();
		public SurfaceAction(List<Point> way, Point from, bool back = false, float est = 0f) { _est = est; _way = new List<Point>(way); From = from; Air = way.Count > 0 ? way[^1] : from; _back = back; }

		/// <summary>One tick. True when done (the meter full again, or the way could not be swum: <paramref name="why"/> says which).</summary>
		public bool Tick(AgentBody b, SoldierNPC s, out string why)
		{
			why = null; _ticks++;
			var n = s.NPC; var f = b.FeetTile;
			BreathGuard.Meter(s, out int full, out int now, out _);
			bool wet = BreathGuard.HeadWet(s);
			if (!wet)
			{
				if (!Breathing && _est > 30f) Pace = _ticks / _est;   // the first breath: how long the way up really took against its estimate
				Breathing = true;
				if (now >= full && !Back)
				{
					if (!_back) { why = $"breathed at ({f.X},{f.Y})"; return true; }
					Back = true; _bw = new List<Point>(_way); _bw.Reverse(); _bw.Add(From); _j = 0;   // full again: back down the way it came up
				}
			}
			if (_ticks > 60 * 30) { why = "no air reached in 30 s"; return true; }
			Point tgt;
			if (Back)
			{
				if (wet && now < full / 2) { why = $"breathed, and turned back on the way down at ({f.X},{f.Y})"; return true; }
				while (_j < _bw.Count - 1 && Math.Abs(_bw[_j].X - f.X) + Math.Abs(_bw[_j].Y - f.Y) <= 1) _j++;
				if (Math.Abs(From.X - f.X) + Math.Abs(From.Y - f.Y) <= 1 || _ticks > 60 * 30) { why = $"breathed and swam back down to ({f.X},{f.Y})"; return true; }
				float bd = Vector2.Distance(n.Bottom, TileNav.BottomCentre(From.X, From.Y));
				if (bd < _bBest - 4f) { _bBest = bd; _bNo = 0; } else if (++_bNo > 90) { why = $"breathed; the way back down made no headway at ({f.X},{f.Y})"; return true; }
				tgt = _bw[_j];
			}
			else if (Breathing && !wet) tgt = Air;   // hold at the air: the goal over the feet keeps the body swimming up while it sinks
			else
			{
				while (_i < _way.Count - 1 && (Math.Abs(_way[_i].X - f.X) + Math.Abs(_way[_i].Y - f.Y) <= 1 || Passed(f, _way[_i]))) _i++;
				tgt = _way.Count > 0 ? _way[Math.Min(_i, _way.Count - 1)] : Air;
				float d = Vector2.Distance(n.Bottom, TileNav.BottomCentre(Air.X, Air.Y));
				if (d < _best - 4f) { _best = d; _noGain = 0; }
				else if (++_noGain > 60)
				{
					// no headway toward the air for 1.5 s: the way is found again from here (the water moved, a current, a body in the way)
					_noGain = 0; _best = float.MaxValue;
					if (++_replans > 3) { why = "the way up made no headway"; return true; }
					var w = new List<Point>(); _ban.Add(Air);   // (the air it could not get to is not tried again: seg3-031 swam at a dry cell beside it for 6 s, the same one each time)
					if (!BreathGuard.WayToAir(f, w, out _, out _, _ban) && !BreathGuard.WayToAir(f, w, out _, out _)) { why = "no air within reach any more"; return true; }
					_way.Clear(); _way.AddRange(w); _i = 0; Air = w.Count > 0 ? w[^1] : f;
					BreathGuard.Note($"surface: replanned from ({f.X},{f.Y}) to ({Air.X},{Air.Y})");
				}
			}
			// the goal is the step's feet tile; when it is above the feet the body swims up (SoldierNPC.SwimAssist); held a row over the air while it breathes in water
			Vector2 g = TileNav.BottomCentre(tgt.X, tgt.Y);
			// (the swim up only pushes while the goal is more than a tile over the feet: SoldierNPC.SwimAssist) a step up is aimed a little higher, and the water's top a row over the air, so the head comes out
			bool top = !Back && (Breathing || tgt == Air) && !PathSearch.AStand(tgt.X, tgt.Y);
			if (top) g.Y -= 24f; else if (tgt.Y < f.Y) g.Y -= 10f;
			// the 20 px body is wider than a tile: centred on a column it reaches 2 px into each neighbour, and a block beside the way up stops it (squad-123: pinned under a block of the column beside its shaft for
			// 7 s, OBSERVED in the move trace). It leans to the clear side, as the route search's body does (PathSearch.ALean): the narrowest of the next steps decides
			int lean = 3;
			var lw = Back ? _bw : _way; int li = Back ? _j : _i;
			for (int k = Math.Min(li, Math.Max(0, lw.Count - 1)), m = 0; k < lw.Count && m < 4; k++, m++) lean &= PathSearch.ALean(lw[k].X, lw[k].Y) is int l && l != 0 ? l : 3;
			if (lw.Count == 0) lean = PathSearch.ALean(tgt.X, tgt.Y);
			float cx = tgt.X * 16f + (lean == 1 ? 5f : lean == 2 ? 11f : 8f);
			g.X = cx;
			if (lean != 3 && lean != 0 && Math.Abs(n.Center.X - cx) > 0.5f)
			{
				// steering stops within 4 px of the goal (ArriveXPx): the last few px are a nudge, as the dig's lip step is (DIGLIP)
				float step = Math.Sign(cx - n.Center.X) * Math.Min(1.5f, Math.Abs(cx - n.Center.X));
				if (!Collision.SolidCollision(new Vector2(n.position.X + step, n.position.Y), n.width, n.height)) n.position.X += step;
			}
			b.Goal = g; b.Steer = true; b.Still = false; b.KeyDropMode = 0; b.JumpHeld = false;
			Progress = Back ? $"swimming back down to ({From.X},{From.Y}) to go on" : Breathing ? $"breathing at the surface ({s.Dummy.breath}/{s.Dummy.breathMax})" : $"swimming up for air to ({Air.X},{Air.Y}), breath {s.Dummy.breath}/{s.Dummy.breathMax}";
			return false;
		}
		private static bool Passed(Point f, Point w) => f.Y < w.Y - 1;   // the body rose past a step (it swims up faster than the way's corners)
	}
}
