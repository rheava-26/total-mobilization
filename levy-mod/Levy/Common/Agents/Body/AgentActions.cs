using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.Enums;
using Levy.Common.Movement;
using Levy.Common.Agents.Link;
using Levy.Common.Weapons;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>One body action. Start returns a result when it is decided at once (refused, or done), null when it runs; Tick returns null while running.</summary>
	internal abstract class AgentAction
	{
		public abstract string Name { get; }
		public int Age;
		/// <summary>Give-up time; a timeout names <see cref="Progress"/>.</summary>
		public virtual int MaxTicks => 60 * 60;
		public string Progress;
		public abstract AgentActionResult Start(AgentBody b);
		public abstract AgentActionResult Tick(AgentBody b);
		public virtual void Cleanup(AgentBody b) { }
		/// <summary>The body was taken away for air (<see cref="BreathGuard"/>) and is handed back, somewhere else: the action goes on from where the body is now. A result ends it at once; null runs on.</summary>
		public virtual AgentActionResult Resume(AgentBody b) => null;
		/// <summary>(BREATH) Where the action is headed, when it has one place: the breath guard asks whether each dive got the body nearer to it.</summary>
		public virtual Point? HeadedTo => null;
		/// <summary>(BREATH) After the breath the body swims back to where it turned before the action goes on (a dig works at its face).</summary>
		public virtual bool BackToFace => false;
		protected static AgentActionResult Ok(string s) => AgentActionResult.Success(s);
		protected static AgentActionResult Fail(string s) => AgentActionResult.Fail(s);
		protected static string P(Point p) => "(" + p.X + "," + p.Y + ")";
	}

	/// <summary>Actions one after another; the first failure ends the run with its reason.</summary>
	internal sealed class SeqAction : AgentAction
	{
		private readonly string _name; private readonly AgentAction[] _parts; private int _i; private readonly List<string> _done = new();
		public SeqAction(string name, params AgentAction[] parts) { _name = name; _parts = parts; }
		public override string Name => _name;
		public override int MaxTicks { get { int t = 0; foreach (var p in _parts) t += p.MaxTicks; return t; } }
		public override AgentActionResult Start(AgentBody b) => StartFrom(b);
		public override AgentActionResult Resume(AgentBody b) => _i < _parts.Length ? _parts[_i].Resume(b) : null;
		public override Point? HeadedTo => _i < _parts.Length ? _parts[_i].HeadedTo : null;
		public override bool BackToFace => _i < _parts.Length && _parts[_i].BackToFace;
		private AgentActionResult StartFrom(AgentBody b)
		{
			while (_i < _parts.Length)
			{
				var r = _parts[_i].Start(b);
				if (r == null) return null;
				if (!r.Ok) return r;
				_done.Add(r.Reason); _i++;
			}
			return Ok(_done.Count > 0 ? _done[^1] : "done");
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			var cur = _parts[_i]; cur.Age++;
			var r = cur.Tick(b);
			if (r == null && cur.Age > cur.MaxTicks) r = Fail(cur.Name + " timed out" + (cur.Progress != null ? " (" + cur.Progress + ")" : ""));
			Progress = cur.Progress;
			if (r == null) return null;
			if (!r.Ok) return r;
			_done.Add(r.Reason); _i++;
			b.Goal = null; b.Still = false;
			return StartFrom(b);
		}
		public override void Cleanup(AgentBody b) { foreach (var p in _parts) try { p.Cleanup(b); } catch (Exception) { } }
	}

	/// <summary>Walks the body to a standing tile through the levy's route planner; gives up with a reason after six seconds without progress (three once the planner has given up).</summary>
	internal sealed class Walker
	{
		public readonly Point Stand; private readonly int _ax, _ay; private float _best = float.MaxValue; private int _bestTick, _routeFailTicks; public int Ticks;
		/// <summary>Lab switch: LEVY_WALKNEAR=0 counts headway only in whole tiles, also on the last tiles of a walk.</summary>
		internal static readonly bool WalkNearOn = Environment.GetEnvironmentVariable("LEVY_WALKNEAR") != "0";
		/// <summary>Give up when the distance to the stand has not shrunk by a tile for this long (sooner once the route planner has given up).</summary>
		public int NoProgressTicks = 60 * 8;
		/// <summary>A walk to "near" a target (its stand tile is the nearest standable one): standing anywhere in that tile counts as arrived, not only within 4 px of its centre. The levy's own steering stops a few px short of the centre, which left a body already in the tile (a pylon's, right after a teleport) failing with a route-planner error for a goal it was standing on.</summary>
		public bool AnyInTile;
		public Walker(Point stand, int ax = 1, int ay = 1) { Stand = stand; _ax = ax; _ay = ay; }
		private global::Levy.Common.Movement.Route _checked;
		/// <summary>The route the planner chose, held against the bounds: a route much longer than the straight line (the planner goes round a cliff or a lake, sometimes hundreds of tiles), one that drops too far, or one that leaves the bounds is refused with the reason.</summary>
		private string RouteWhy(AgentBody b)
		{
			var s = b.Npc; var rt = s.AgentRoute; if (rt == null || !rt.Usable || ReferenceEquals(rt, _checked) || rt.Pts.Count == 0) return null;
			_checked = rt; var n = s.NPC;
			var bnd = Bounds.For(b); var a = AgentRegistry.ByLevy(b.LevyId);
			double len = 0; Vector2 prev = n.Bottom; float far = 0; Point farTile = default;
			for (int i = 0; i < rt.Pts.Count; i++)
			{
				var p = rt.Pts[i]; len += Vector2.Distance(prev, p);
				float dd = Vector2.Distance(p, n.Bottom); if (dd > far) { far = dd; farTile = new Point((int)(p.X / 16f), (int)(p.Y / 16f)); }
				if (i > 0 && i < rt.Kinds.Count && rt.Kinds[i] == 0 && bnd?.MaxDrop != null && (p.Y - prev.Y) / 16f > bnd.MaxDrop) return $"refused: the route drops {(p.Y - prev.Y) / 16f:0} tiles at ({(int)(p.X / 16f)},{(int)(p.Y / 16f)}), more than your max_drop {bnd.MaxDrop}; choose another goal, raise max_drop, or build a way down (rope, platforms)";
				prev = p;
			}
			len /= 16.0; double straight = Vector2.Distance(n.Bottom, TileNav.BottomCentre(Stand.X, Stand.Y)) / 16.0;
			double capBase = CapBase(n.Bottom, Stand, straight, out string capWords);
			double cap = (bnd ?? Bounds.None).PathCap(capBase);
			if (len > cap) return $"refused: the planned route to ({Stand.X},{Stand.Y}) is {len:0} tiles long for a goal {straight:0} tiles away (cap {cap:0} = {(bnd ?? Bounds.None).RatioOrDefault:0.#} x {capWords} + {(bnd ?? Bounds.None).SlackOrDefault} tiles), and it goes as far as ({farTile.X},{farTile.Y}). Take the goal in stages, dig_to straight at it, or raise max_path_ratio / path_slack (set_bounds, or the bounds argument)";
			if (bnd != null && !bnd.Empty && a != null && bnd.Violation(a, Stand.X, Stand.Y) == null)
				for (int i = 0; i < rt.Pts.Count; i += Math.Max(1, rt.Pts.Count / 40))
				{
					var p = rt.Pts[i]; int tx = (int)(p.X / 16f), ty = (int)(p.Y / 16f);
					if (bnd.Violation(a, tx, ty) is string v) return $"refused: the planned route leaves your bounds at ({tx},{ty}): {v}; the goal is inside them but the way there is not. Go in stages, or widen the bounds";
				}
			return null;
		}

		/// <summary>Lab switch: LEVY_CAPCLIMB=0 holds a route against the straight distance alone (A/B).</summary>
		internal static readonly bool CapClimbOn = Environment.GetEnvironmentVariable("LEVY_CAPCLIMB") != "0";
		/// <summary>
		/// (agent) The distance the path cap is a multiple of: the tiles across plus the tiles up or down. A body walks, jumps, climbs and digs along the tile grid, so a way up a cliff 48 rows high and 20 across is at least 68 tiles
		/// long however straight it goes, and the straight line (52) let a fair climb look like a detour. A way round that is several times longer than across plus up is still refused (LEVY_CAPCLIMB).
		/// </summary>
		internal static double CapBase(Vector2 from, Point to, double straight, out string words)
		{
			words = "the straight distance";
			if (!CapClimbOn) return straight;
			Point f = TileNav.FeetTile(from); int ax = Math.Abs(to.X - f.X), ay = Math.Abs(to.Y - f.Y);
			if (ax + ay <= straight + 0.5) return straight;
			words = $"({ax} across + {ay} {(to.Y < f.Y ? "up" : "down")})"; SwitchHits.Hit("CAPCLIMB");
			return ax + ay;
		}

		public static bool At(SoldierNPC n, Point stand, int ax, int ay, bool anyInTile = false)
		{
			Vector2 g = TileNav.BottomCentre(stand.X, stand.Y);
			if (anyInTile && n.AgentGrounded && TileNav.FeetTile(n.NPC.Bottom) == stand) return true;
			return Math.Abs(g.X - n.NPC.Bottom.X) <= ax * 16 + 4 && Math.Abs(g.Y - n.NPC.Bottom.Y) <= ay * 16 + 2 && n.AgentGrounded;
		}

		public AgentActionResult Step(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			if (At(s, Stand, _ax, _ay, AnyInTile)) { b.Goal = null; return AgentActionResult.Success("arrived at (" + Stand.X + "," + Stand.Y + ")"); }
			b.Goal = TileNav.BottomCentre(Stand.X, Stand.Y); b.Still = false;
			Ticks++;
			if (Ticks % 10 == 3) { string why = RouteWhy(b); if (why != null) { b.Goal = null; return AgentActionResult.Fail(why); } }
			if (Ticks % 30 == 7) { var bnd = Bounds.For(b); var ag = AgentRegistry.ByLevy(b.LevyId); if (bnd != null && !bnd.Empty && ag != null) { var ft = TileNav.FeetTile(n.Bottom); if (bnd.Violation(ag, ft.X, ft.Y) is string v && bnd.Violation(ag, Stand.X, Stand.Y) == null) { b.Goal = null; return AgentActionResult.Fail($"stopped at your bounds on the way to ({Stand.X},{Stand.Y}): {v}"); } } }
			float d = Vector2.Distance(n.Bottom, b.Goal.Value);
			if (d < _best - (WalkNearOn && _best < 48f ? 4f : 16f)) { if (d >= _best - 16f) SwitchHits.Hit("WALKNEAR"); _best = d; _bestTick = Ticks; }   // (agent) within three tiles a few px closer is headway too: a 1-tile walk could never gain the 16 px it was held to (LEVY_WALKNEAR)
			if (s.AgentRouteFailed) _routeFailTicks++; else _routeFailTicks = 0;
			if (Ticks - _bestTick > NoProgressTicks || (_routeFailTicks > 180 && Ticks - _bestTick > 180))
				return AgentActionResult.Fail(FailText(s));
			return null;
		}

		/// <summary>
		/// Why the walk stopped, from what the planner and the body really did: no route at all (then the ground's likely reason), a route that only gets part of the way (where it ends), or a route the body could not
		/// follow at one spot (what stopped it there). A route that exists is never reported as "no path".
		/// </summary>
		private string FailText(SoldierNPC s)
		{
			var n = s.NPC; Point me = TileNav.FeetTile(n.Bottom); var rt = s.AgentRoute;
			int jump = s.AgentAbilities?.JumpTiles ?? 3; bool wings = s.AgentAbilities?.HasWings ?? false;
			string why = AgentWorld.WhyNoPath(n.Bottom, Stand, jump, wings);
			if (rt != null && rt.State == global::Levy.Common.Movement.Route.S.Ready && !s.RouteEndedShort)
			{
				string blk = StuckWords(s.StillReason());
				return $"stuck at ({me.X},{me.Y}) on the way to ({Stand.X},{Stand.Y}): a way exists, but the body could not get past this spot{(blk != null ? " (" + blk + ")" : "")}. Try again from a step or two back, go in stages, or dig through (body_dig_to)";
			}
			if (rt != null && rt.Usable && rt.Pts.Count > 0)
			{
				Point end = TileNav.FeetTile(rt.Pts[rt.Pts.Count - 1]);
				int left = (int)Math.Round(Math.Sqrt((end.X - Stand.X) * (end.X - Stand.X) + (end.Y - Stand.Y) * (end.Y - Stand.Y)));
				return $"no way on foot reaches ({Stand.X},{Stand.Y}); the nearest the body can walk to is ({end.X},{end.Y}), {left} tiles from it. {why}";
			}
			return why;
		}

		/// <summary>The movement's own reason for standing still, in plain words (null when it was not blocked).</summary>
		internal static string StuckWords(string still)
		{
			if (string.IsNullOrEmpty(still)) return null;
			if (still.Contains("goal-above")) return "the next step is higher than its jump";
			if (still.Contains(":door")) return "a door it could not open";
			if (still.Contains(":lava")) return "lava ahead";
			if (still.Contains(":water")) return "deep water ahead";
			if (still.Contains(":overhang")) return "a low overhang ahead";
			if (still.Contains(":wall")) return "a wall ahead taller than its jump";
			if (still.Contains(":void-gap")) return "a gap ahead with no floor in reach";
			if (still.Contains(":deep-drop")) return "a drop ahead deeper than it may fall";
			if (still.Contains(":agent-drop")) return "a drop ahead too deep to walk off";
			return null;
		}
	}

	// =============================================================================================== GoTo
	internal sealed class GoToAction : AgentAction
	{
		private readonly Point _t; private readonly int _near; private Walker _w; private string _note;
		public GoToAction(Point t, int near) { _t = t; _near = near; }
		public override string Name => _near > 0 ? "go_near" : "go_to";
		public override int MaxTicks => 60 * 150;
		/// <summary>The tile to stand on for a go_to (<paramref name="near"/> 0) or a go_near: the goal itself, the ground just under it, or the nearest dry standing tile. A goal inside a block with nothing to stand on near it is the goal itself when <paramref name="digTarget"/> (a go_to that may dig: it digs its way in). Null, or the refusal.</summary>
		internal static string ResolveStand(AgentBody b, Point _t, int _near, out Point stand, out string note, bool digTarget)
		{
			note = null; stand = _t;
			var n = b.Npc.NPC;
			if (!TileNav.InBounds(_t.X, _t.Y)) return ("the tile " + P(_t) + " is outside the world");
			if (_near > 0)
			{
				bool found = false; float best = float.MaxValue; stand = default; bool wetPick = false;
				for (int dx = -_near; dx <= _near; dx++) for (int dy = -_near; dy <= _near; dy++)
					{
						int x = _t.X + dx, y = _t.Y + dy;
						if (!TileNav.InBounds(x, y) || !TileNav.IsStandable(x, y)) continue;
						float d = Vector2.DistanceSquared(TileNav.BottomCentre(x, y), n.Bottom); bool wet = AgentWorld.Wet(x, y);
						if (wet) d += 1e8f; // a stand under water traps the body: any dry stand beats it
						if (d < best) { best = d; stand = new Point(x, y); found = true; wetPick = wet; }
					}
				if (found && wetPick) note = $"every tile to stand on near {P(_t)} is under water; going to {P(stand)} anyway";
				if (!found) return ($"no tile to stand on within {_near} tiles of {P(_t)}; {AgentWorld.WhyNoPath(n.Bottom, _t, b.Npc.AgentAbilities?.JumpTiles ?? 3, false)}");
			}
			else
			{
				stand = _t;
				if (!TileNav.IsStandable(_t.X, _t.Y))
				{
					// a goal one to three tiles above its ground is snapped down onto it
					bool snapped = false;
					for (int k = 1; k <= 3 && !snapped; k++) if (TileNav.InBounds(_t.X, _t.Y + k) && TileNav.IsStandable(_t.X, _t.Y + k) && !TileNav.IsSolid(_t.X, _t.Y)) { stand = new Point(_t.X, _t.Y + k); snapped = true; }
					if (!snapped)
					{
						string inside = TileNav.IsSolid(_t.X, _t.Y) ? AgentWorld.TileName(_t.X, _t.Y) : null;
						if (AgentWorld.NearestDry(_t.X, _t.Y, 8, out Point ns, out bool nsWet))
						{
							stand = ns; note = $"the goal {P(_t)} {(inside != null ? "is inside " + inside : "has no floor to stand on")}; walking to the nearest standable tile {P(ns)}{(nsWet ? " (under water)" : "")} instead";
						}
						else if (digTarget && TileNav.IsFloor(_t.X, _t.Y + 1)) { stand = _t; note = $"the goal {P(_t)} {(inside != null ? "is inside " + inside : "has no floor to stand on")}; digging to it"; }
						else return (AgentWorld.WhyNoPath(n.Bottom, _t, b.Npc.AgentAbilities?.JumpTiles ?? 3, b.Npc.AgentAbilities?.HasWings ?? false));
					}
				}
			}
			return null;
		}

		public override AgentActionResult Start(AgentBody b)
		{
			string fail = ResolveStand(b, _t, _near, out Point stand, out _note, false);
			if (fail != null) return Fail(fail);
			_w = new Walker(stand, _near > 0 ? 0 : 1, 1) { AnyInTile = _near > 0 };
			var bnd = Bounds.For(b); var ag = AgentRegistry.ByLevy(b.LevyId);
			if (bnd != null && !bnd.Empty && ag != null && bnd.Violation(ag, stand.X, stand.Y) is string bv) return Fail($"refused: {P(stand)} is outside your bounds ({bv}); pick a goal inside them or widen them (set_bounds, or the bounds argument)");
			if (Walker.At(b.Npc, stand, _near > 0 ? 0 : 1, 1, _near > 0)) return Ok((_note != null ? _note + "; " : "") + "already at " + P(stand));
			return null;
		}
		public override Point? HeadedTo => _w?.Stand;
		public override AgentActionResult Resume(AgentBody b) { if (_w != null) _w = new Walker(_w.Stand, _near > 0 ? 0 : 1, 1) { AnyInTile = _near > 0 }; return null; }   // (BREATH) the walk's headway clock starts again from the air
		public override AgentActionResult Tick(AgentBody b)
		{
			Progress = "walking, " + (int)(Vector2.Distance(b.Npc.NPC.Bottom, TileNav.BottomCentre(_w.Stand.X, _w.Stand.Y)) / 16) + " tiles to go";
			var r = _w.Step(b);
			if (r != null && r.Ok && _note != null) return Ok(r.Reason + " (" + _note + ")");
			return r;
		}
	}

	/// <summary>Walks within talking range of a town NPC (a player opens a shop within about 5 tiles).</summary>
	internal sealed class WalkToNpcAction : AgentAction
	{
		private readonly int _npc; private Walker _w;
		public WalkToNpcAction(int npc) { _npc = npc; }
		public override string Name => "walk_to_npc";
		public override int MaxTicks => 60 * 120;
		public const float TalkRange = 5f * 16f;
		public static bool Near(SoldierNPC s, NPC t) => Math.Abs(s.NPC.Center.X - t.Center.X) <= TalkRange && Math.Abs(s.NPC.Center.Y - t.Center.Y) <= TalkRange * 0.8f;
		public override AgentActionResult Start(AgentBody b)
		{
			if (_npc < 0 || _npc >= Main.maxNPCs || !Main.npc[_npc].active) return Fail("no NPC at index " + _npc);
			NPC t = Main.npc[_npc];
			if (!t.townNPC && t.type != NPCID.SkeletonMerchant) return Fail(t.GivenOrTypeName + " is not a town NPC");
			if (Near(b.Npc, t)) return Ok("next to " + t.GivenOrTypeName);
			return Retarget(b, t);
		}
		private AgentActionResult Retarget(AgentBody b, NPC t)
		{
			Point ft = TileNav.FeetTile(t.Bottom);
			if (!TileNav.NearestStandable(ft.X, ft.Y, 4, out Point st)) return Fail("no ground to stand on near " + t.GivenOrTypeName);
			_w = new Walker(st, 2, 2);
			return null;
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			NPC t = Main.npc[_npc];
			if (!t.active) return Fail("the NPC left");
			if (Near(b.Npc, t)) { b.Goal = null; return Ok("next to " + t.GivenOrTypeName); }
			if (TileNav.FeetTile(t.Bottom) is Point ft && Math.Abs(ft.X - _w.Stand.X) > 4) { var r = Retarget(b, t); if (r != null) return r; }
			Progress = "walking to " + t.GivenOrTypeName;
			return _w.Step(b);
		}
	}

	// =============================================================================================== Mine
	internal sealed class MineAction : AgentAction
	{
		private readonly Point _t; private readonly bool _wall; private int _slot; private AgentWorld.ToolKind _kind; private string _what; private Walker _w;
		private AgentAction _dig; private bool _digTried; public static long Approached;
		/// <summary>True for the agent's own mine (the body_mine tool and the queue's mine step): a tile it cannot walk up to is dug toward. Mining that other systems run (a levy's work, a dig's own swings) never starts a dig of its own.</summary>
		public bool Approach;
		/// <summary>LEVY_MINEDIG=0 switches the dig-toward-it approach off (the lab's A/B for the old refusal).</summary>
		internal static readonly bool DigOn = Environment.GetEnvironmentVariable("LEVY_MINEDIG") != "0";
		/// <summary>Mining a movement action does on the way (dig, build up, pillar, vein mining): a tile that is furniture, or that furniture stands on or hangs from, is refused unless the agent placed it itself (<see cref="DigToAction.Protects"/>). The agent's own body_mine is not careful: it breaks what it is told to.</summary>
		public bool Careful;
		/// <summary>Lab switch: LEVY_REACHSTOP=0 walks a mine or a placement all the way to its stand tile even once the tile is in reach.</summary>
		internal static readonly bool ReachStopOn = Environment.GetEnvironmentVariable("LEVY_REACHSTOP") != "0";
		/// <summary>Lab switch: LEVY_CAREFULMINE=0 lets a careful mine break furniture and what holds it (A/B).</summary>
		internal static readonly bool CarefulOn = Environment.GetEnvironmentVariable("LEVY_CAREFULMINE") != "0";
		public static long CarefulRefusals;
		private int _swings, _prevAnim, _useTicks, _fallbackTimer; private bool _fallback; private int _startType;
		public static long ItemCheckSwings, FallbackSwings, Mined;
		public MineAction(Point t, bool wall) { _t = t; _wall = wall; }
		public override string Name => _wall ? "mine_wall" : "mine";
		public override int MaxTicks => 60 * 90;

		public override AgentActionResult Start(AgentBody b)
		{
			int x = _t.X, y = _t.Y;
			if (!WorldGen.InWorld(x, y, 2)) return Fail("the tile " + P(_t) + " is outside the world");
			Tile t = Main.tile[x, y];
			Item[] bag = b.Bag;
			if (_wall)
			{
				if (t.WallType == 0) return Fail("no wall at " + P(_t));
				if (t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]) return Fail($"{AgentWorld.TileName(x, y)} covers the wall at {P(_t)}; mine the block first");
				_kind = AgentWorld.ToolKind.Hammer; _what = AgentWorld.WallName(t.WallType) + " wall";
			}
			else
			{
				if (!t.HasTile) return Fail($"nothing to mine at {P(_t)}: {AgentWorld.TileName(x, y)}");
				_kind = Main.tileAxe[t.TileType] ? AgentWorld.ToolKind.Axe : Main.tileHammer[t.TileType] ? AgentWorld.ToolKind.Hammer : AgentWorld.ToolKind.Pick;
				_what = AgentWorld.TileName(x, y); _startType = t.TileType;
			}
			_slot = AgentWorld.BestTool(bag, _kind);
			string toolWord = _kind == AgentWorld.ToolKind.Pick ? "pickaxe or drill" : _kind == AgentWorld.ToolKind.Axe ? "axe or chainsaw" : "hammer";
			int need = 0;
			if (_kind == AgentWorld.ToolKind.Pick) need = AgentWorld.RequiredPickPower(b.Npc.Dummy, x, y);
			if (_slot < 0) return Fail($"{_what} at {P(_t)} needs a {toolWord}{(need > 0 ? " with pick power " + need + "+" : "")}; none in the bag");
			Item tool = bag[_slot];
			if (!WorldAlter.AgentMayUse(b.Rec, tool)) return Fail("agent mode is off: a levy may not use tools");
			if (_kind == AgentWorld.ToolKind.Pick)
			{
				if (need < 0) return Fail($"{_what} at {P(_t)} cannot be mined with any pickaxe" + (Main.tileHammer[t.TileType] ? " (it needs a hammer)" : ""));
				if (tool.pick < need) return Fail($"{_what} needs pick power {need}; the best pickaxe in the bag is {tool.Name} ({tool.pick}). A stronger pickaxe is needed (e.g. 55 for Demonite and Crimtane, 65 for Hellstone and Obsidian)");
			}
			if (!_wall && t.TileType == TileID.DemonAltar && (!Main.hardMode || tool.hammer < 80))
				return Fail($"a {_what} needs Hardmode and a hammer of power 80+ (Pwnhammer); the best hammer is {tool.Name} ({tool.hammer}){(Main.hardMode ? "" : " and the world is not in Hardmode yet")}. A weaker hit hurts the user");
			if (!_wall && !WorldGen.CanKillTile(x, y)) return Fail(PlaceRules.CantBreak(x, y, $"{_what} at {P(_t)} can't be broken now: something rests on it (a chest, a tree, a pot, an altar) or it is protected; clear what sits on it first"));
			if (!_wall && Careful && CarefulOn && DigToAction.Protects(x, y, out int pfx, out int pfy, b.Inv))
			{
				CarefulRefusals++; SwitchHits.Hit("CAREFULMINE");
				return Fail(pfx == x && pfy == y ? $"{_what} at {P(_t)} is furniture; movement does not break furniture (body_mine does when you mean to)" : $"{AgentWorld.TileName(pfx, pfy)} at ({pfx},{pfy}) stands on or hangs from {_what} at {P(_t)}; movement does not break furniture or what holds it (body_mine does when you mean to)");
			}
			return Reach(b);
		}

		private AgentActionResult Reach(AgentBody b)
		{
			Item tool = b.Bag[_slot];
			if (AgentWorld.InReach(b.Npc.NPC.position, _t.X, _t.Y, tool.tileBoost)) { _w = null; return null; }
			if (!AgentWorld.StandFor(b.Npc.NPC.Bottom, _t.X, _t.Y, tool.tileBoost, false, out Point st))
				return StartDig(b, $"no place to stand within reach of {P(_t)} ({Player.tileRangeX + tool.tileBoost} tiles across, {Player.tileRangeY + tool.tileBoost} up or down)");
			_w = new Walker(st, 0, 0);
			return null;
		}

		/// <summary>A tile beyond reach that the body cannot walk up to (solid rock around it, or no way to the stand): a miner digs toward it, as a player would, and mines it from there. Once per mine; the dig is a DigTo (its own limits and refusals apply).</summary>
		private AgentActionResult StartDig(AgentBody b, string why)
		{
			if (!DigOn || !Approach || _dig != null || _digTried || AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick) < 0) return Fail(why + "; dig toward it (DigTo) or build up to it");
			_digTried = true; _w = null;
			var d = new DigToAction(_t); var r = d.Start(b);
			if (r == null) { _dig = d; Approached++; Progress = "digging toward " + P(_t); return null; }
			if (!r.Ok) return Fail(why + "; digging toward it was refused: " + r.Reason);
			return Reach(b); // already next to it
		}

		private bool Done()
		{
			Tile t = Main.tile[_t.X, _t.Y];
			return _wall ? t.WallType == 0 : !t.HasTile;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			var n = b.Npc;
			if (Done()) return Finish(b);
			if (_dig != null)
			{
				_dig.Age++; var dr = _dig.Tick(b); Progress = "digging toward " + P(_t) + (_dig.Progress != null ? " (" + _dig.Progress + ")" : "");
				if (dr == null) return _dig.Age > _dig.MaxTicks ? Fail("digging toward " + P(_t) + " timed out") : null;
				_dig = null;
				if (!dr.Ok) return Fail("can't get within reach of " + P(_t) + ": digging toward it stopped: " + dr.Reason);
				var rr = Reach(b); if (rr != null) return rr;
				if (_w != null) return null;
			}
			if (_w != null && ReachStopOn && b.Bag[_slot] is Item wt && !wt.IsAir && (n.AgentGrounded || n.NPC.wet) && AgentWorld.InReach(n.NPC.position, _t.X, _t.Y, wt.tileBoost)) { _w = null; b.Goal = null; SwitchHits.Hit("REACHSTOP"); }   // (agent) in reach on the way to the stand: a player swings from here (LEVY_REACHSTOP)
			if (_w != null)
			{
				Progress = "walking within reach";
				var r = _w.Step(b);
				if (r == null) return null;
				if (!r.Ok) return StartDig(b, "can't get within reach of " + P(_t) + ": " + r.Reason);
				_w = null;
			}
			Item tool = b.Bag[_slot];
			if (tool == null || tool.IsAir) return Fail("the tool left the bag");
			if (!AgentWorld.InReach(n.NPC.position, _t.X, _t.Y, tool.tileBoost)) { var r = Reach(b); if (r != null) return r; return null; }
			// (dighold) the mining a movement does on its way (a dig's steps, vein mining) never breaks the last floor under the body over a fall that hurts (LEVY_MINEDROP); body_mine breaks what it is told to
			if (!_wall && Careful && DigDrop.MineOn && !n.NPC.noGravity && !n.NPC.wet && global::Levy.Common.Agents.Parity.AgentParity.IsAgent(n) && Main.tile[_t.X, _t.Y].HasTile)
			{
				int rows = DigDrop.FallIfGone(n, _t.X, _t.Y, out bool hurts, out bool lv);
				if (rows > 0 && hurts) { DigDrop.MineRefused++; SwitchHits.Hit("MINEDROP"); return Fail(DigDrop.Why(n, _t.X, _t.Y, rows, lv) + "; movement does not mine it (body_mine does when you mean to)"); }
			}
			b.Still = true; b.Goal = null;
			Progress = $"swinging {tool.Name} at {_what} ({_swings} swings)";
			if (!_fallback)
			{
				int anim = 0; int dmg = 0;
				var o = AgentFrame.Run(b, null, _t, _slot, d =>
				{
					d.controlUseItem = true; d.controlUseTile = false; if (d.itemAnimation == 0) d.releaseUseItem = true;
					d.ItemCheck();
					anim = d.itemAnimation;
					int hb = d.hitTile.HitObject(_t.X, _t.Y, _wall ? 2 : 1); dmg = d.hitTile.data[hb].damage;
				});
				if (!o.Ok) return Fail("the body's hands are busy (no free player slot for its item use); try again");
				if (anim > 0 && (_prevAnim == 0 || anim > _prevAnim)) { _swings++; ItemCheckSwings++; }
				_prevAnim = anim; _useTicks++;
				if (Done()) return Finish(b);
				// vanilla's use did nothing three swings running (a mod's CanUseItem, a hook that refused the dummy): strike with the tool's own power directly (pickaxes and hammers on walls)
				if (_swings >= 3 && dmg == 0 && _useTicks > tool.useTime * 3 + 20) { _fallback = true; Note("fallback to direct PickTile for " + tool.Name); }
				if (_useTicks > 60 * 45) return Fail($"no progress on {_what} after {_swings} swings of {tool.Name}");
				return null;
			}
			// fallback: Player.PickTile / PickWall at the tool's own speed
			if (_fallbackTimer-- > 0) return null;
			_fallbackTimer = Math.Max(4, tool.useTime);
			var o2 = AgentFrame.Run(b, null, _t, _slot, d =>
			{
				if (_wall) d.PickWall(_t.X, _t.Y, (int)(tool.hammer * 1.5f));
				else if (_kind == AgentWorld.ToolKind.Pick) d.PickTile(_t.X, _t.Y, tool.pick);
			});
			_swings++; FallbackSwings++;
			if (_kind != AgentWorld.ToolKind.Pick && !_wall) return Fail($"the {tool.Name} swing did nothing to {_what} (vanilla refused the use)");
			if (Done()) return Finish(b);
			if (_swings > 80) return Fail($"no progress on {_what} after {_swings} swings of {tool.Name}");
			return null;
		}

		private AgentActionResult Finish(AgentBody b)
		{
			Mined++;
			if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, _t.X, _t.Y, 3);
			return Ok($"mined {_what} at {P(_t)} with {b.Bag[_slot]?.Name} in {_swings} swings");
		}

		internal static readonly List<string> Notes = new();
		private static void Note(string s) { if (Notes.Count < 40) Notes.Add(s); }
	}

	// =============================================================================================== Place
	internal sealed partial class PlaceAction : AgentAction
	{
		private Point _t; private readonly int _type; private int _slot, _countBefore, _uses, _prevAnim; private Walker _w; private bool _isWall; private string _name, _anchorWhy;
		public static long Placed;
		public PlaceAction(Point t, int type) { _t = t; _type = type; }
		public override string Name => "place";
		public override int MaxTicks => 60 * 60;

		public override AgentActionResult Start(AgentBody b)
		{
			int x = _t.X, y = _t.Y;
			if (!WorldGen.InWorld(x, y, 2)) return Fail("the tile " + P(_t) + " is outside the world");
			_slot = b.Inv.Find(_type);
			_name = AgentWorld.ItemName(_type);
			if (_slot < 0 || _slot >= AgentInventory.CursorSlot) return Fail($"no {_name} in the bag: look with what=inventory lists what you carry; craft it (recipes) or take it from a chest first");
			Item it = b.Bag[_slot];
			if (it.createTile < 0 && it.createWall <= 0) return Fail($"{_name} is not placeable (not a block, wall, platform or furniture)");
			_isWall = it.createTile < 0 && it.createWall > 0;
			Tile t = Main.tile[x, y];
			if (_isWall)
			{
				if (t.WallType > 0) return Fail($"there is already a {AgentWorld.WallName(t.WallType)} wall at {P(_t)}; hammer it out first (Mine with wall=true)");
				bool touch = false;
				for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { Tile u = Main.tile[x + dx, y + dy]; if ((dx != 0 || dy != 0) && (u.WallType > 0 || u.HasTile)) touch = true; }
				if (!touch) return Fail($"a wall at {P(_t)} needs a block or wall next to it");
			}
			else
			{
				bool rope = Main.tileRope[it.createTile];
				if (t.HasTile && !Main.tileCut[t.TileType] && !(rope && t.TileType == it.createTile) && !TileID.Sets.BreakableWhenPlacing[t.TileType] && !PlaceRules.SowsOnto(it.createTile, x, y))
					return Fail(PlaceRules.Occupied(x, y));
				if (TileNav.HasLava(x, y) && !rope) return Fail($"lava at {P(_t)}: a block can't be placed in it here; fill or drain it first");
				var data = TileObjectData.GetTileData(it.createTile, it.placeStyle);
				if (data != null && (data.Width > 1 || data.Height > 1 || data.AnchorBottom.type != AnchorType.None || data.AnchorWall))
				{
					// the game's own placement rule (TileObject.CanPlace, either facing) is asked up front: what vanilla would refuse is refused here with the reason, not started
					int dir = b.Npc.NPC.direction == 0 ? 1 : b.Npc.NPC.direction;
					bool can = true; try { can = TileObject.CanPlace(x, y, it.createTile, it.placeStyle, dir, out _, onlyCheck: true) || TileObject.CanPlace(x, y, it.createTile, it.placeStyle, -dir, out _, onlyCheck: true); } catch (Exception) { }
					if (!can)
					{
						string why = $"{_name} can't be placed at {P(_t)}: {FootprintWhy(data, x, y)}";
						if (!(Near && PlaceFitOn && (data.Width > 1 || data.Height > 1))) return Fail($"{why}. {PlaceRules.FootprintFix(data, x, y, b)}");
						if (FitNear(b, it, data) is not Point near) return Fail($"{why}. No spot within {FitTilesX} tiles of it takes the {_name} either. {PlaceRules.FootprintFix(data, x, y, b)}");
						_asked = _t; _t = near; x = near.X; y = near.Y; SwitchHits.Hit("PLACEFIT");
					}
				}
				else if (!rope && it.createTile != TileID.Torches && it.createTile != TileID.MinecartTrack && !(PlaceRules.WhyOn ? PlaceRules.PlayerAttaches(x, y, it.createTile) : AttachOk(x, y))) // (a minecart track hangs in the air and joins diagonally)
					return Fail(PlaceRules.WhyOn ? PlaceRules.NothingToAttach(x, y, _name) : $"a block at {P(_t)} needs a block or a wall next to it (or behind it) to attach to");
			}
			_countBefore = b.Inv.Count(_type);
			if (!WorldAlter.AgentMayUse(b.Rec, it)) return Fail("agent mode is off");
			return Reach(b);
		}

		internal static bool AttachOk(int x, int y)
		{
			Tile c = Main.tile[x, y];
			if (c.WallType > 0) return true;
			int[] dx = { -1, 1, 0, 0 }, dy = { 0, 0, -1, 1 };
			for (int k = 0; k < 4; k++) { Tile u = Main.tile[x + dx[k], y + dy[k]]; if (u.HasTile || u.WallType > 0 || u.LiquidAmount > 0) return true; }
			return false;
		}

		/// <summary>What stops a multi-tile object at the cursor tile: footprint tiles that are not empty, tiles under it that are not flat solid ground (a slope or a half block does not count), and the other anchor rules.</summary>
		private static string FootprintWhy(TileObjectData d, int x, int y)
		{
			var bad = new List<string>();
			try
			{
				int x0 = x - d.Origin.X, y0 = y - d.Origin.Y;
				for (int i = 0; i < d.Width && bad.Count < 4; i++)
					for (int j = 0; j < d.Height && bad.Count < 4; j++)
					{
						int tx = x0 + i, ty = y0 + j; Tile t = Main.tile[tx, ty];
						if (t.HasTile && !Main.tileCut[t.TileType] && !TileID.Sets.BreakableWhenPlacing[t.TileType]) bad.Add($"{AgentWorld.TileName(tx, ty)} fills ({tx},{ty})");
					}
				if (d.AnchorBottom.type != AnchorType.None)
					for (int i = 0; i < d.Width && bad.Count < 6; i++)
					{
						int tx = x0 + i, ty = y0 + d.Height; Tile t = Main.tile[tx, ty];
						if (!t.HasTile || !(Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType])) bad.Add($"nothing solid under ({tx},{ty})");
						else if (t.IsHalfBlock || t.Slope != SlopeType.Solid) bad.Add($"the ground at ({tx},{ty}) is sloped");
					}
			}
			catch (Exception) { }
			if (bad.Count == 0) return AnchorWhy(d, x, y);
			string rule = d.AnchorBottom.type != AnchorType.None ? $"it is {d.Width} tiles wide and {d.Height} high and needs {d.Width} flat solid tiles under it" : $"it is {d.Width}x{d.Height} tiles";
			return rule + "; " + string.Join(", ", bad);
		}

		private static string AnchorWhy(TileObjectData d, int x, int y)
		{
			var parts = new List<string>();
			parts.Add($"it is {d.Width}x{d.Height} tiles and the cursor sits at its tile ({d.Origin.X},{d.Origin.Y})");
			if (d.AnchorBottom.type != AnchorType.None) parts.Add("it must stand on " + AnchorKinds(d.AnchorBottom.type) + " under its whole width");
			if (d.AnchorWall) parts.Add("it needs a background wall behind it");
			if (d.AnchorTop.type != AnchorType.None) parts.Add("it hangs from " + AnchorKinds(d.AnchorTop.type) + " above");
			if (d.AnchorLeft.type != AnchorType.None || d.AnchorRight.type != AnchorType.None) parts.Add("it attaches to a block at its side");
			parts.Add("and all its tiles must be empty");
			return string.Join("; ", parts);
		}

		private static string AnchorKinds(AnchorType t)
		{
			var k = new List<string>();
			if ((t & (AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide)) != 0) k.Add("solid blocks");
			if ((t & AnchorType.Table) != 0) k.Add("a table, work bench or other flat furniture");
			if ((t & AnchorType.Platform) != 0) k.Add("platforms");
			if ((t & AnchorType.PlanterBox) != 0) k.Add("planter boxes");
			if ((t & AnchorType.AlternateTile) != 0) k.Add("its own kind of base tile");
			if ((t & AnchorType.Tree) != 0) k.Add("a tree");
			return k.Count == 0 ? "a fitting base" : string.Join(" or ", k);
		}

		private AgentActionResult Reach(AgentBody b)
		{
			Item it = b.Bag[_slot];
			bool solid = !_isWall && Main.tileSolid[it.createTile] && !Main.tileSolidTop[it.createTile];
			Vector2 tl = b.Npc.NPC.position;
			if (AgentWorld.InReach(tl, _t.X, _t.Y, it.tileBoost) && !(solid && AgentWorld.CoversTile(tl, _t.X, _t.Y))) { _w = null; return null; }
			if (!AgentWorld.StandFor(b.Npc.NPC.Bottom, _t.X, _t.Y, it.tileBoost, solid, out Point st))
				return Fail($"no place to stand within reach of {P(_t)}{(solid ? " that is not itself in the way" : "")}: build or dig toward it first");
			_w = new Walker(st, 0, 0);
			return null;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_w != null && MineAction.ReachStopOn && b.Bag[_slot] is Item pw && !pw.IsAir && (b.Npc.AgentGrounded || b.Npc.NPC.wet))
			{
				// (agent) in reach on the way to the stand, and the body is out of the tile: a player places from here (a 1-tile walk in a water pocket failed on the route and the place with it; LEVY_REACHSTOP)
				bool psolid = !_isWall && pw.createTile >= 0 && Main.tileSolid[pw.createTile] && !Main.tileSolidTop[pw.createTile];
				if (AgentWorld.InReach(b.Npc.NPC.position, _t.X, _t.Y, pw.tileBoost) && !(psolid && AgentWorld.CoversTile(b.Npc.NPC.position, _t.X, _t.Y))) { _w = null; b.Goal = null; SwitchHits.Hit("REACHSTOP"); }
			}
			if (_w != null)
			{
				Progress = "walking within reach";
				var r = _w.Step(b);
				if (r == null) return null;
				if (!r.Ok) return Fail("can't get within reach of " + P(_t) + ": " + r.Reason);
				_w = null;
			}
			Item it = b.Bag[_slot];
			if (it == null || it.IsAir || it.type != _type) { _slot = b.Inv.Find(_type); if (_slot < 0) return Fail($"ran out of {_name}"); it = b.Bag[_slot]; }
			bool solid = !_isWall && Main.tileSolid[it.createTile] && !Main.tileSolidTop[it.createTile];
			if (!AgentWorld.InReach(b.Npc.NPC.position, _t.X, _t.Y, it.tileBoost) || (solid && AgentWorld.CoversTile(b.Npc.NPC.position, _t.X, _t.Y))) { var r = Reach(b); return r; }
			b.Still = true; b.Goal = null;
			int anim = 0;
			var o = AgentFrame.Run(b, null, _t, _slot, d =>
			{
				d.controlUseItem = true; d.controlUseTile = false; if (d.itemAnimation == 0) d.releaseUseItem = true;
				d.ItemCheck();
				anim = d.itemAnimation;
			});
			if (!o.Ok) return Fail("the body's hands are busy (no free player slot for its item use); try again");
			if (anim > 0 && (_prevAnim == 0 || anim > _prevAnim)) _uses++;
			_prevAnim = anim;
			if (b.Inv.Count(_type) < _countBefore || Present())
			{
				Placed++;
				if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, _t.X, _t.Y, 5);
				string extra = "";
				if (!_isWall && (it.createTile == TileID.Beds || TileID.Sets.CanBeSleptIn[Math.Max(0, it.createTile)])) extra = SetSpawnAction.TrySet(b, _t, out _);
				if (!_isWall && it.createTile >= 0 && Main.tileFrameImportant[it.createTile]) b.Inv.NotePlaced(_t.X, _t.Y, it.createTile);
				return Ok($"placed {_name} at {P(_t)}" + (_asked is Point asked ? $" (the asked tile {P(asked)} could not take it; this is the nearest spot that could)" : "") + extra);
			}
			Progress = $"using {_name} ({_uses} tries)";
			if (_uses > 4) return Fail($"vanilla refused to place {_name} at {P(_t)} after {_uses} tries: {(_anchorWhy != null ? _anchorWhy : Diagnose(b))}");
			return null;
		}

		private bool Present()
		{
			Tile t = Main.tile[_t.X, _t.Y];
			if (_isWall) return t.WallType > 0;
			var sample = ContentSamples.ItemsByType[_type];
			return t.HasTile && t.TileType == sample.createTile;
		}

		private string Diagnose(AgentBody b)
		{
			Tile t = Main.tile[_t.X, _t.Y];
			if (!_isWall && t.HasTile) return "the tile now holds " + AgentWorld.TileName(_t.X, _t.Y);
			Rectangle r = new Rectangle(_t.X * 16, _t.Y * 16, 16, 16);
			for (int i = 0; i < Main.maxPlayers; i++) if (Main.player[i].active && Main.player[i].Hitbox.Intersects(r)) return "a player stands in the tile";
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC m = Main.npc[i];
				if (!m.active || m.life <= 0 || !m.Hitbox.Intersects(r)) continue;
				bool self = b.Npc != null && m.whoAmI == b.Npc.NPC.whoAmI;
				string who = self ? "the body itself" : (m.ModNPC is SoldierNPC ? "a levy (" + m.GivenOrTypeName + ")" : m.friendly || m.townNPC ? m.GivenOrTypeName + " (an NPC)" : m.GivenOrTypeName);
				return $"{who} stands in the tile (it covers x {m.Hitbox.X / 16}..{(m.Hitbox.Right - 1) / 16}, y {m.Hitbox.Y / 16}..{(m.Hitbox.Bottom - 1) / 16}); wait for it to move or place elsewhere";
			}
			return "the placement rules refused it here (anchor, overlap or a mod's CanPlace); try a neighbouring tile";
		}
	}

	// =============================================================================================== Bed spawn
	internal sealed class SetSpawnAction : AgentAction
	{
		private readonly Point _bed;
		public SetSpawnAction(Point bed) { _bed = bed; }
		public override string Name => "set_spawn";
		public override AgentActionResult Start(AgentBody b)
		{
			string r = TrySet(b, _bed, out bool ok);
			return ok ? Ok(r.TrimStart(';', ' ')) : Fail(r.TrimStart(';', ' '));
		}
		public override AgentActionResult Tick(AgentBody b) => Ok("done");

		/// <summary>Finds the bed at or next to <paramref name="t"/> and sets the agent's spawn as vanilla's bed right-click does (Player.CheckSpawn: the bed must be in valid housing).</summary>
		public static string TrySet(AgentBody b, Point t, out bool ok)
		{
			ok = false;
			for (int dx = -3; dx <= 3; dx++) for (int dy = -2; dy <= 2; dy++)
				{
					int x = t.X + dx, y = t.Y + dy;
					if (!WorldGen.InWorld(x, y, 2)) continue;
					Tile tile = Main.tile[x, y];
					if (!tile.HasTile || !(tile.TileType == TileID.Beds || TileID.Sets.CanBeSleptIn[tile.TileType])) continue;
					// vanilla: the spawn is the bed's foot tile, one below its bottom-left frame row
					int fx = tile.TileFrameX / 18, fy = tile.TileFrameY / 18;
					int left = x - fx % 4, top = y - fy % 2;
					int spX = left + ((tile.TileFrameX >= 72) ? 1 : 2), spY = top + 2;
					if (!Player.CheckSpawn(spX, spY)) return $"; the bed at ({left},{top}) is not in valid housing, so the spawn point was not set (a room with walls, a light, a table and a chair)";
					b.Inv.SpawnX = spX; b.Inv.SpawnY = spY; ok = true;
					return $"; spawn point set at the bed ({spX},{spY})";
				}
			return "; no bed found there";
		}
	}

	// =============================================================================================== Chests
	internal sealed class OpenChestAction : AgentAction
	{
		private readonly int _c; private readonly bool _quietIfOpen; private Walker _w;
		/// <summary>Seconds a chest in use by someone else is waited for (a short queue) before the open gives up with who held it.</summary>
		public const int WaitSeconds = 20;
		private bool _waiting; private int _waitStart; private string _heldBy;
		public OpenChestAction(int c, bool quietIfOpen = false) { _c = c; _quietIfOpen = quietIfOpen; }
		public override string Name => "open_chest";
		public override int MaxTicks => 60 * (90 + WaitSeconds);
		/// <summary>Who holds the chest open now, other than this body: a human player (by name) or another agent; null when it is free.</summary>
		private string InUseBy(AgentBody b)
		{
			if (_c < 0) return null;
			for (int i = 0; i < Main.maxPlayers; i++) if (Main.player[i].active && !Owner.SoldierOwner.IsDummy(Main.player[i]) && Main.player[i].chest == _c) return Main.player[i].name;
			if (AgentBodySystem.ChestLocks.TryGetValue(_c, out int who) && who != b.LevyId) { var oa = Link.AgentRegistry.ByLevy(who); return oa != null ? oa.Name : "agent levy " + who; }
			return null;
		}
		public override AgentActionResult Start(AgentBody b)
		{
			if (b.OpenChestIndex == _c && AgentBody.ChestInReach(b.Npc, _c)) return Ok(AgentBody.BankName(_c) + " is open");
			if (_c < 0)
			{
				int bt = AgentBody.BankTile(_c);
				if (bt < 0) return Fail("no chest with index " + _c + " (world chests are 0+, the agent's own banks are -2 Piggy Bank, -3 Safe, -4 Defender's Forge, -5 Void Vault)");
				if (AgentBody.ChestInReach(b.Npc, _c)) return Open(b);
				// the nearest such tile within 60 tiles
				Point f = b.FeetTile; Point best = new Point(-1, -1); int bd = int.MaxValue;
				for (int x = f.X - 60; x <= f.X + 60; x++) for (int y = f.Y - 40; y <= f.Y + 40; y++)
						if (WorldGen.InWorld(x, y, 2) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == bt) { int d = Math.Abs(x - f.X) + Math.Abs(y - f.Y); if (d < bd) { bd = d; best = new Point(x, y); } }
				if (best.X < 0) return Fail($"no {AgentBody.BankName(_c)} within 60 tiles; place one (or carry a Money Trough / Void Bag)");
				if (!AgentWorld.StandFor(b.Npc.NPC.Bottom, best.X, best.Y, 0, false, out Point bst)) return Fail($"no place to stand within reach of the {AgentBody.BankName(_c)} at ({best.X},{best.Y})");
				_w = new Walker(bst, 0, 0);
				return null;
			}
			if (_c >= Main.maxChests || Main.chest[_c] == null) return Fail("no chest with index " + _c);
			Chest c = Main.chest[_c];
			if (Chest.IsLocked(c.x, c.y))
			{
				Tile t = Main.tile[c.x, c.y];
				int key = (t.TileType == TileID.Containers && t.TileFrameX / 36 == 4) ? ItemID.ShadowKey : ItemID.GoldenKey;
				int ks = b.Inv.Find(key);
				if (ks < 0) return Fail($"chest {_c} at ({c.x},{c.y}) is locked; it needs a {AgentWorld.ItemName(key)} in the bag");
				if (!Chest.Unlock(c.x, c.y)) return Fail($"chest {_c} is locked and would not open with the {AgentWorld.ItemName(key)}");
				if (key == ItemID.GoldenKey) { b.Bag[ks].stack--; if (b.Bag[ks].stack <= 0) b.Bag[ks] = new Item(); }
				if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, c.x, c.y, 2);
			}
			_heldBy = InUseBy(b);
			if (_heldBy != null) { _waiting = true; _waitStart = Age; Progress = $"waiting for {_heldBy} to close chest {_c}"; return null; } // a short queue: the open goes on when it is free
			if (AgentBody.ChestInReach(b.Npc, _c)) return Open(b);
			return Walk(b);
		}
		private AgentActionResult Walk(AgentBody b)
		{
			Chest c = Main.chest[_c];
			if (!AgentWorld.StandFor(b.Npc.NPC.Bottom, c.x, c.y + 1, 0, false, out Point st) && !AgentWorld.StandFor(b.Npc.NPC.Bottom, c.x + 1, c.y + 1, 0, false, out st))
				return Fail($"no place to stand within reach of chest {_c} at ({c.x},{c.y})");
			_w = new Walker(st, 0, 0);
			return null;
		}
		private AgentActionResult Open(AgentBody b)
		{
			if (_c >= 0 && InUseBy(b) is string held) { _heldBy = held; _waiting = true; _waitStart = Math.Max(0, Age); b.Goal = null; Progress = $"waiting for {held} to close chest {_c}"; return null; } // someone got in first this tick
			if (b.OpenChestIndex != -1 && b.OpenChestIndex != _c) b.CloseChestNow();
			b.OpenChestIndex = _c;
			if (_c < 0) { int k = 0; foreach (var it in b.ChestItems(_c)) if (it != null && !it.IsAir) k++; return Ok($"opened its {AgentBody.BankName(_c)}: {k} stacks inside"); }
			AgentBodySystem.ChestLocks[_c] = b.LevyId;
			Chest c = Main.chest[_c];
			int n = 0; foreach (var it in c.item) if (it != null && !it.IsAir) n++;
			Link.AgentChestMemory.Remember(b.LevyId, _c, "open");
			return Ok($"opened chest {_c} at ({c.x},{c.y}): {n} stacks inside{(_waitStart > 0 || _heldBy != null ? $" (waited {Math.Max(0, Age - _waitStart) / 60.0:0.0} s for {_heldBy} to close it)" : "")}");
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			if (_waiting)
			{
				string held = InUseBy(b);
				if (held == null)
				{
					_waiting = false;
					if (AgentBody.ChestInReach(b.Npc, _c)) return Open(b);
					var wr = Walk(b); if (wr != null) return wr;
				}
				else
				{
					_heldBy = held; b.Goal = null; b.Still = true;
					int waited = Age - _waitStart; Progress = $"waiting for {held} to close chest {_c} ({waited / 60} s of {WaitSeconds})";
					if (waited > 60 * WaitSeconds) return Fail($"chest {_c} stayed in use by {held} for {WaitSeconds} s; try again later or open another chest");
					return null;
				}
			}
			if (AgentBody.ChestInReach(b.Npc, _c)) { b.Goal = null; return Open(b); }
			Progress = "walking to the chest";
			var r = _w.Step(b);
			if (r == null) return null;
			if (!r.Ok) return Fail("can't reach " + AgentBody.BankName(_c) + ": " + r.Reason);
			return AgentBody.ChestInReach(b.Npc, _c, 1) ? Open(b) : Fail("arrived but " + AgentBody.BankName(_c) + " is still out of reach");
		}
	}

	internal sealed class ChestMoveAction : AgentAction
	{
		private readonly int _c, _slot, _count; private readonly bool _take;
		public ChestMoveAction(int c, int slot, int count, bool take) { _c = c; _slot = slot; _count = count; _take = take; }
		public override string Name => _take ? "take_from_chest" : "put_in_chest";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			if (b.OpenChestIndex != _c) return Fail(AgentBody.BankName(_c) + " is not open (OpenChest first)");
			Item[] items = b.ChestItems(_c);
			if (items == null) return Fail("no chest with index " + _c);
			if (_take)
			{
				if (_slot < 0 || _slot >= items.Length) return Fail($"chest slot {_slot} does not exist (0..{items.Length - 1})");
				Item it = items[_slot];
				if (it == null || it.IsAir) return Fail($"chest slot {_slot} is empty");
				int n = _count <= 0 ? it.stack : Math.Min(_count, it.stack);
				Item part = it.Clone(); part.stack = n;
				Item left = b.Inv.AddToBag(part);
				int moved = n - (left.IsAir ? 0 : left.stack);
				if (moved <= 0) return Fail("the bag is full");
				it.stack -= moved; if (it.stack <= 0) items[_slot] = new Item();
				Sync(_c, _slot);
				if (_c >= 0) Link.AgentChestMemory.Remember(b.LevyId, _c, "take");
				return Ok($"took {moved} {part.Name} from {AgentBody.BankName(_c)}" + (moved < n ? " (the bag is full; the rest stayed)" : ""));
			}
			else
			{
				if (_slot < 0 || _slot >= AgentInventory.CursorSlot) return Fail($"bag slot {_slot} does not exist (0..57)");
				Item it = b.Bag[_slot];
				if (it == null || it.IsAir) return Fail($"bag slot {_slot} is empty");
				string name = it.Name; int before = it.stack;
				for (int i = 0; i < items.Length && it.stack > 0; i++)
				{
					Item s = items[i];
					if (s == null || s.IsAir || s.type != it.type || s.stack >= s.maxStack || !ItemLoader.CanStack(s, it)) continue;
					int k = Math.Min(s.maxStack - s.stack, it.stack); s.stack += k; it.stack -= k; Sync(_c, i);
				}
				for (int i = 0; i < items.Length && it.stack > 0; i++)
					if (items[i] == null || items[i].IsAir) { items[i] = it.Clone(); it.stack = 0; Sync(_c, i); }
				int moved = before - it.stack;
				if (it.stack <= 0) b.Bag[_slot] = new Item();
				if (moved == 0) return Fail($"{AgentBody.BankName(_c)} is full");
				if (_c >= 0) Link.AgentChestMemory.Remember(b.LevyId, _c, "put");
				return Ok($"put {moved} {name} into {AgentBody.BankName(_c)}" + (it.stack > 0 ? " (the chest is full; the rest stayed in the bag)" : ""));
			}
		}
		internal static void Sync(int chest, int slot) { if (chest >= 0 && Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncChestItem, -1, -1, null, chest, slot); }
	}

	// =============================================================================================== Equip
	internal sealed class EquipAction : AgentAction
	{
		private readonly int _bag, _eq;
		public EquipAction(int bag, int eq) { _bag = bag; _eq = eq; }
		public override string Name => "equip";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		/// <summary>Equip slots: 0 head, 1 body, 2 legs, 3..8 accessories, 9 wings, 10..19 vanity, 20 boots, 21..30 dyes; -1 weapon, -2 sidearm, -3 grappling hook, -4 ammo pouch, -9 the right slot for the item.</summary>
		public override AgentActionResult Start(AgentBody b)
		{
			var r = b.Rec; var g = r.Gear;
			if (_bag < 0 || _bag >= AgentInventory.CursorSlot) return Fail($"bag slot {_bag} does not exist (0..57)");
			Item it = b.Bag[_bag];
			int eq = _eq;
			if (eq == -9)
			{
				if (it.IsAir) return Fail("bag slot " + _bag + " is empty: nothing to equip");
				eq = it.headSlot >= 0 && !it.vanity ? 0 : it.bodySlot >= 0 && !it.vanity ? 1 : it.legSlot >= 0 && !it.vanity ? 2 : it.wingSlot > 0 ? 9 : it.dye > 0 ? 21 : Movement.HookInfo.IsHookItem(it) ? -3 : it.ammo > 0 && !it.IsACoin ? -4 : it.accessory ? (g.CanHold(Soldiers.SoldierGear.SlotBoots, it) ? 20 : FreeAcc(g, r)) : it.damage > 0 ? -1 : -100;
				if (eq == -100) return Fail(it.Name + " is not something to equip (armor, accessory, wings, dye, hook, ammo or weapon)");
			}
			if (eq == 31)
			{
				if (!Parity.BodySlots.HasSeventh(r)) return Fail("the seventh accessory slot needs Master Mode and a used Demon Heart");
				if (!it.IsAir && !it.accessory) return Fail(it.Name + " is not an accessory");
				Item old7 = b.Inv.Acc7 ?? new Item(); b.Inv.Acc7 = it.IsAir ? new Item() : it; b.Bag[_bag] = old7.IsAir ? new Item() : old7;
				var n7 = b.Npc; if (n7 != null) n7.StatsDirty = true;
				return Ok(it.IsAir ? $"took off {old7.Name} into bag slot {_bag}" : $"equipped {it.Name} in the seventh accessory slot");
			}
			if (eq >= 10 && eq <= 19) { Swap(b.Inv.Vanity, eq - 10, b, it); return Ok($"wearing {it.Name} as vanity"); }
			if (eq >= 21 && eq <= 30) { if (!it.IsAir && it.dye <= 0) return Fail(it.Name + " is not a dye"); Swap(b.Inv.Dyes, eq - 21, b, it); return Ok($"dye {it.Name} on"); }
			int gs = eq switch
			{
				-1 => Soldiers.SoldierGear.SlotWeapon, -2 => Soldiers.SoldierGear.SlotSidearm, -3 => Soldiers.SoldierGear.SlotHook, -4 => Soldiers.SoldierGear.SlotAmmo,
				0 => Soldiers.SoldierGear.SlotHead, 1 => Soldiers.SoldierGear.SlotBody, 2 => Soldiers.SoldierGear.SlotLegs, 9 => Soldiers.SoldierGear.SlotWings, 20 => Soldiers.SoldierGear.SlotBoots,
				_ => eq >= 3 && eq <= 8 ? Soldiers.SoldierGear.SlotAcc0 + (eq - 3) : -1,
			};
			if (gs < 0) return Fail($"equip slot {eq} does not exist (0-2 armor, 3-8 accessories, 9 wings, 10-19 vanity, 20 boots, 21-30 dyes, 31 the seventh accessory, -1 weapon, -2 sidearm, -3 hook, -4 ammo, -9 auto)");
			if (gs >= Soldiers.SoldierGear.SlotAcc0 && gs < Soldiers.SoldierGear.SlotAmmo && gs - Soldiers.SoldierGear.SlotAcc0 >= r.AccessorySlots) return Fail($"this body has {r.AccessorySlots} accessory slots open (a player's: 5, +1 after a Demon Heart in Expert, +1 in Master Mode); slot {eq} is closed");
			if (!it.IsAir && !g.CanHold(gs, it)) return Fail($"{it.Name} can't go in that slot{(WorldAlter.IsTool(it) ? " (a tool is used from the bag, never carried as a weapon)" : "")}");
			Item old = g.Get(gs) ?? new Item();
			g.Set(gs, it.IsAir ? new Item() : it); g.SetLocked(gs, !it.IsAir);
			b.Bag[_bag] = old.IsAir ? new Item() : old;
			r.LoadoutLocked = true;
			var n = b.Npc; if (n != null) { n.StatsDirty = true; }
			return Ok(it.IsAir ? $"took off {old.Name} into bag slot {_bag}" : $"equipped {it.Name}" + (old.IsAir ? "" : $" (the {old.Name} it replaced is in bag slot {_bag})"));
		}
		private static int FreeAcc(Soldiers.SoldierGear g, Soldiers.SoldierRecord r)
		{
			for (int i = 0; i < Math.Min(6, r.AccessorySlots); i++) if (g.Accessories[i] == null || g.Accessories[i].IsAir) return 3 + i;
			return 3;
		}
		private void Swap(Item[] arr, int i, AgentBody b, Item it) { Item old = arr[i]; arr[i] = it.IsAir ? new Item() : it; b.Bag[_bag] = old ?? new Item(); }
	}

	// =============================================================================================== Inventory housekeeping
	internal sealed class InventoryAction : AgentAction
	{
		private readonly string _op; private readonly int _a, _b;
		public InventoryAction(string op, int a, int b2 = -1) { _op = (op ?? "").ToLowerInvariant(); _a = a; _b = b2; }
		public override string Name => _op;
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b)
		{
			var inv = b.Inv; var bag = inv.Inventory;
			bool SlotOk(int s) => s >= 0 && s < AgentInventory.CursorSlot;
			switch (_op)
			{
				case "trash":
					if (!SlotOk(_a) || bag[_a].IsAir) return Fail("bag slot " + _a + " is empty or does not exist");
					if (bag[_a].favorited) return Fail(bag[_a].Name + " is favourited; unfavourite it first");
					{ string nm = bag[_a].Name; int st = bag[_a].stack; bag[_a] = new Item(); return Ok($"trashed {st} {nm}"); }
				case "favorite": case "unfavorite":
					if (!SlotOk(_a) || bag[_a].IsAir) return Fail("bag slot " + _a + " is empty or does not exist");
					bag[_a].favorited = _op == "favorite"; return Ok((_op == "favorite" ? "favourited " : "unfavourited ") + bag[_a].Name);
				case "sort": inv.Sort(); return Ok("sorted the bag (hotbar and favourites stay)");
				case "loadout":
				{
					if (_a < 0 || _a > 2) return Fail("loadouts are 0, 1 and 2");
					if (_a == inv.Loadout) return Ok("loadout " + _a + " is already worn");
					var g = b.Rec.Gear; var cur = inv.Loadouts[inv.Loadout]; var next = inv.Loadouts[_a];
					for (int k = 0; k < AgentInventory.LoadoutWidth; k++)
					{
						int gs = AgentInventory.LoadoutSlots[k];
						Item worn = g.Get(gs) ?? new Item();
						cur[k] = worn.IsAir ? new Item() : worn;
						Item put = next[k] ?? new Item();
						g.Set(gs, put.IsAir ? new Item() : put); g.SetLocked(gs, !put.IsAir);
						next[k] = new Item();
					}
					int was = inv.Loadout; inv.Loadout = _a; b.Rec.LoadoutLocked = true;
					if (b.Npc != null) b.Npc.StatsDirty = true;
					return Ok($"switched from loadout {was} to loadout {_a}");
				}
				case "move":
					if (!SlotOk(_a) || !SlotOk(_b)) return Fail("slots must be 0..57");
					(bag[_a], bag[_b]) = (bag[_b], bag[_a]); return Ok($"swapped bag slots {_a} and {_b}");
				case "depositall":
				{
					if (b.OpenChestIndex == -1) return Fail("open a chest first (OpenChest)");
					int moved = 0; var c = b.ChestItems(b.OpenChestIndex);
					for (int i = 10; i < AgentInventory.MainSlots; i++) { if (bag[i].IsAir || bag[i].favorited) continue; moved += IntoChest(c, b.OpenChestIndex, bag, i); }
					return Ok($"deposited {moved} items (the hotbar, coins, ammo and favourites stay)");
				}
				case "quickstack":
				{
					int moved = 0, chests = 0; var n = b.Npc;
					for (int ci = 0; ci < Main.maxChests; ci++)
					{
						var c = Main.chest[ci]; if (c == null) continue;
						if (Vector2.Distance(new Vector2(c.x * 16 + 16, c.y * 16 + 16), n.NPC.Center) > 12.5f * 16f) continue;
						if (AgentBodySystem.ChestLocks.TryGetValue(ci, out int who) && who != b.LevyId) continue;
						chests++;
						for (int i = 10; i < AgentInventory.MainSlots; i++)
						{
							if (bag[i].IsAir || bag[i].favorited) continue;
							bool has = false; foreach (var s in c.item) if (s != null && !s.IsAir && s.type == bag[i].type) { has = true; break; }
							if (has) moved += IntoChest(c.item, ci, bag, i);
						}
					}
					return chests == 0 ? Fail("no chest within 12 tiles") : Ok($"quick-stacked {moved} items into {chests} chests nearby");
				}
			}
			return Fail("unknown inventory op '" + _op + "' (trash, favorite, unfavorite, sort, move, depositall, quickstack, loadout)");
		}
		private static int IntoChest(Item[] c, int ci, Item[] bag, int i)
		{
			Item it = bag[i]; int before = it.stack;
			for (int k = 0; k < c.Length && it.stack > 0; k++) { Item s = c[k]; if (s == null || s.IsAir || s.type != it.type || s.stack >= s.maxStack) continue; int m = Math.Min(s.maxStack - s.stack, it.stack); s.stack += m; it.stack -= m; ChestMoveAction.Sync(ci, k); }
			for (int k = 0; k < c.Length && it.stack > 0; k++) if (c[k] == null || c[k].IsAir) { c[k] = it.Clone(); it.stack = 0; ChestMoveAction.Sync(ci, k); }
			int moved = before - it.stack; if (it.stack <= 0) bag[i] = new Item();
			return moved;
		}
	}
}
