using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Agents.Body;
using Terraria.ID;
using Levy.Common.Agents.Link;
using Levy.Common.Agents.Perception;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// Shared machinery of the built-in scripts: a plan of body actions run one at a time when the body is idle, looting what is on screen
	/// (pots, chests, crystals, wanted ore), and player-like exploration: walk to the edge of what is lit along open ground and caves, never digging
	/// straight down unless nothing is open, and never twice to the same place.
	/// </summary>
	public abstract partial class BodyScript : ScriptRun
	{
		protected readonly Queue<(string What, Func<IAgentBody, AgentActionResult> Act)> Plan = new();
		protected readonly HashSet<long> Bad = new(), Visited = new(), Looted = new();
		protected int Refusals, Pots, Chests, ChestItems, OreMined, Crystals, Steps;
		protected string Mode = "cave"; protected int Dir = 0;
		protected bool LootPots = true, LootChests = true, LootCrystals = true;
		protected HashSet<string> OreWanted = new(StringComparer.OrdinalIgnoreCase); protected bool AllOre;
		protected Point Origin;
		/// <summary>explore only: never plan a hop into the Crimson, the Corruption or the Hallow (<see cref="HostileBiomeAt"/>); <see cref="BlockedBiome"/> names the one that stopped it.</summary>
		protected bool AvoidHostile; protected string BlockedBiome, StopReason;
		/// <summary>join only: exploration targets must pass this test (stay near the human), and nothing is dug when no open target is left.</summary>
		protected Func<Point, bool> Allowed; protected bool NoDig;

		/// <summary>The evil (or Hardmode Hallow) biome around a tile, from the tiles themselves (17 x 17 sampled every 2 tiles; 6 hits), or null.</summary>
		public static string HostileBiomeAt(int x, int y)
		{
			int cor = 0, cri = 0, hal = 0;
			for (int dx = -8; dx <= 8; dx += 2)
				for (int dy = -8; dy <= 8; dy += 2)
				{
					int tx = x + dx, ty = y + dy; if (!Terrain.InWorld(tx, ty)) continue;
					Tile t = Main.tile[tx, ty]; if (!t.HasTile) continue;
					ushort ty2 = t.TileType;
					if (TileID.Sets.Crimson[ty2]) cri++; else if (TileID.Sets.Corrupt[ty2]) cor++; else if (TileID.Sets.Hallow[ty2]) hal++;
				}
			return cri >= 6 ? "Crimson" : cor >= 6 ? "Corruption" : hal >= 6 && Main.hardMode ? "Hallow" : null;
		}

		protected static long Key(int x, int y) => ((long)x << 32) | (uint)y;
		/// <summary>The first bound a candidate target broke (for the stop reason when nothing inside the bounds is left).</summary>
		protected string BoundsHit;
		/// <summary>True when the tile is inside this run's bounds (always true with none).</summary>
		protected bool InBounds(int x, int y)
		{
			if (Bnd == null || Bnd.Empty) return true;
			string v = Bnd.Violation(A, x, y); if (v == null) return true;
			BoundsHit ??= v; return false;
		}
		protected string BoundsStop() => BoundsHit == null ? null : $"stopped at your bounds: nothing left to search inside them ({BoundsHit}). Widen them (set_bounds, or this script's bounds argument) or move and start again";

		public override void Begin()
		{
			var p = A.Position ?? Vector2.Zero; Origin = new Point((int)(p.X / 16), (int)(p.Y / 16));
			LootPots = (bool?)Args["loot_pots"] ?? true; LootChests = (bool?)Args["loot_chests"] ?? true; LootCrystals = (bool?)Args["loot_crystals"] ?? true;
			ReadDetour(40);
			if (Args["mine"] is JArray m) foreach (var x in m) { string s = (string)x; if (s == "all" || s == "*") AllOre = true; else OreWanted.Add(Normalize(s)); }
			else if (Args["mine"]?.Type == JTokenType.Boolean) { AllOre = (bool)Args["mine"]; }
			else if (Args["mine"]?.Type == JTokenType.String) { string s = (string)Args["mine"]; if (s == "all") AllOre = true; else OreWanted.Add(Normalize(s)); }
		}

		/// <summary>"copper" and "Copper Ore" both name the copper ore tile.</summary>
		public static string Normalize(string s)
		{
			s = (s ?? "").Trim();
			if (s.Length == 0) return s;
			if (!s.EndsWith(" Ore", StringComparison.OrdinalIgnoreCase) && !s.EndsWith("stone", StringComparison.OrdinalIgnoreCase) && !s.Contains(' ') && s.ToLowerInvariant() is "copper" or "tin" or "iron" or "lead" or "silver" or "tungsten" or "gold" or "platinum" or "demonite" or "crimtane" or "meteorite" or "cobalt" or "palladium" or "mythril" or "orichalcum" or "adamantite" or "titanium" or "chlorophyte" or "luminite")
				s = char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant() + " Ore";
			return s;
		}

		protected bool Idle(IAgentBody body) => !body.IsBusy;

		/// <summary>Runs the next planned action when the body is idle; true while a plan is in progress.</summary>
		protected bool RunPlan(IAgentBody body)
		{
			if (body.IsBusy) return true;
			if (_draining >= 0)
			{
				int ci = _draining; var c = ci < Main.maxChests ? Main.chest[ci] : null;
				int slot = -1; if (c != null) for (int s = 0; s < c.item.Length; s++) if (!StatusBuilder.Empty(c.item[s])) { slot = s; break; }
				if (slot >= 0 && ++_drainTries <= 45)
				{
					int n = c.item[slot].stack; string nm = c.item[slot].Name;
					var tr = body.TakeFromChest(ci, slot, n);
					if (tr.Ok) { ChestItems++; Progressed(); Note = $"took {nm} x{n} from chest #{ci}"; } else { Note = "take refused: " + tr.Reason; _drainTries += 10; }
					return true;
				}
				_draining = -1; Chests++; Progressed();
				try { body.CloseChest(); } catch (Exception) { }
				return true;
			}
			var lr = body.LastResult;
			if (_awaiting != null)
			{
				if (lr != null && !lr.Ok) { Note = _awaiting + " failed: " + lr.Reason; Refusals++; Refused(_awaiting + ": " + lr.Reason); Plan.Clear(); if (_awaitKey != 0) Bad.Add(_awaitKey); }
				_awaiting = null; _awaitKey = 0;
			}
			if (Plan.Count == 0) return false;
			var (what, act) = Plan.Dequeue();
			var before = body.LastResult;
			AgentActionResult r; try { r = act(body); } catch (Exception e) { r = AgentActionResult.Fail(e.Message); }
			Actions++;
			// a step that needed no body action ("already in reach") leaves the body's last result as it was: that result is the PREVIOUS action's, not this step's
			if (r != null && r.Ok && ReferenceEquals(body.LastResult, before) && !body.IsBusy) { Note = what; Steps++; return true; }
			if (r == null || !r.Ok) { ActionsFailed++; Refusals++; Note = what + " refused: " + (r?.Reason ?? "null"); Refused(what + ": " + (r?.Reason ?? "null")); Plan.Clear(); if (_planKey != 0) Bad.Add(_planKey); return false; }
			Note = what; _awaiting = what; _awaitKey = _planKey; Steps++;
			return true;
		}
		private string _awaiting; private long _awaitKey; protected long _planKey;
		/// <summary>The distinct reasons the body gave for refusing or failing this script's actions (first few), so a script that ends with refusals can say why.</summary>
		protected readonly List<string> RefusalLog = new();
		protected void Refused(string why) { why = why.Length > 330 ? why.Substring(0, 330) : why; int k = why.IndexOf(": ") + 2; string tail = k > 1 ? why.Substring(k) : why; if (RefusalLog.Count < 4 && !RefusalLog.Any(x => x.EndsWith(tail))) RefusalLog.Add(why); }
		protected string RefusalSummary() => RefusalLog.Count == 0 ? "" : "; refusals: " + string.Join(" | ", RefusalLog);

		protected void Enqueue(string what, Func<IAgentBody, AgentActionResult> act) => Plan.Enqueue((what, act));

		/// <summary>Plans looting something on screen; true when a plan was made.</summary>
		protected bool PlanLoot(IAgentBody body)
		{
			var v = A.View; if (v == null) return false;
			int reachChecks = 0;
			foreach (var t in v.Things.OrderBy(t => t.Dist))
			{
				if (t.Dist > 40) break;
				long k = Key(t.X, t.Y); if (Bad.Contains(k) || Looted.Contains(k)) continue;
				if (!InBounds(t.X, t.Y)) continue;
				var pt = new Point(t.X, t.Y);
				// loot the body cannot walk to (behind rock, up a cliff) is passed over: a walk to it stood the script still for its whole no-progress clock (three checks a plan; past that the walk is tried)
				bool wanted = t.Kind is "pot" or "chest" or "life_crystal" or "mana_crystal" or "life_fruit" || ((t.Kind == "ore" || t.Kind == "gem") && (AllOre || OreWanted.Contains(t.Name) || DetourReach(t) && ValuableOre(t)));
				if (wanted && reachChecks < 3 && t.Dist > 4) { reachChecks++; if (!QuickReach(body, pt)) { Bad.Add(k); continue; } }
				if (t.Kind == "pot" && (LootPots || DetourReach(t))) { _planKey = k; Looted.Add(k); Enqueue($"go to pot ({t.X},{t.Y})", b => b.GoNear(pt, 3, true)); Enqueue($"smash pot ({t.X},{t.Y})", b => { Pots++; Progressed(); return b.Mine(pt); }); return true; }
				if ((t.Kind == "life_crystal" || t.Kind == "mana_crystal" || t.Kind == "life_fruit") && (LootCrystals || DetourReach(t))) { _planKey = k; Looted.Add(k); Enqueue($"go to {t.Name}", b => b.GoNear(pt, 3, true)); Enqueue($"break {t.Name}", b => { Crystals++; Progressed(); return b.Mine(pt); }); return true; }
				if (t.Kind == "chest" && (LootChests || DetourReach(t)) && t.Chest >= 0 && !t.Name.StartsWith("Locked") && t.Name != "Trash Can")
				{
					if (body is Body.AgentBody mine && mine.Inv.IsOwnChest(t.X, t.Y) || AgentTeam.IsTeamChest(t.X, t.Y)) { Looted.Add(k); continue; } // a chest the agent or its team placed (or one in a valid house, or near the squad's home) is a store, not loot
					_planKey = k; Looted.Add(k); int ci = t.Chest;
					Enqueue($"go to chest #{ci}", b => b.GoNear(pt, 3, true));
					Enqueue($"open chest #{ci}", b => b.OpenChest(ci));
					Enqueue($"empty chest #{ci}", b => { _draining = ci; _drainTries = 0; return AgentActionResult.Success("emptying"); });
					return true;
				}
				if ((t.Kind == "ore" || t.Kind == "gem") && (AllOre || OreWanted.Contains(t.Name) || DetourReach(t) && ValuableOre(t) && PickOk(body, t)))
				{
					_planKey = k; Looted.Add(k);
					Enqueue($"go to {t.Name} ({t.X},{t.Y})", b => b.GoNear(pt, 4, true));
					Enqueue($"mine {t.Name} ({t.X},{t.Y})", b => { var r = b.Mine(pt); if (r.Ok) { OreMined++; Progressed(); } return r; });
					// the rest of the vein: neighbours of the same type, nearest first
					foreach (var n in Vein(t.X, t.Y, Main.tile[t.X, t.Y].TileType, 24).Skip(1))
					{
						var np = n; long nk = Key(np.X, np.Y); Looted.Add(nk);
						Enqueue($"mine {t.Name} ({np.X},{np.Y})", b => { if (!Main.tile[np.X, np.Y].HasTile) return AgentActionResult.Success("already gone"); var r = b.Mine(np); if (r.Ok) { OreMined++; Progressed(); } return r; });
					}
					return true;
				}
			}
			return false;
		}

		protected int _draining = -1, _drainTries;

		/// <summary>Connected tiles of one type from (x,y), breadth first, at most <paramref name="max"/>.</summary>
		protected static List<Point> Vein(int x, int y, int type, int max)
		{
			var outL = new List<Point>(); var q = new Queue<Point>(); var seen = new HashSet<long>();
			q.Enqueue(new Point(x, y)); seen.Add(Key(x, y));
			while (q.Count > 0 && outL.Count < max)
			{
				var p = q.Dequeue(); Tile t = Main.tile[p.X, p.Y];
				if (!t.HasTile || t.TileType != type) continue;
				outL.Add(p);
				foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
				{
					int nx = p.X + d.X, ny = p.Y + d.Y; if (!Terrain.InWorld(nx, ny) || !seen.Add(Key(nx, ny))) continue; q.Enqueue(new Point(nx, ny));
				}
			}
			return outL;
		}

		/// <summary>Plans one exploration move: to a standable, lit tile at the edge of what is seen, chosen by mode (W / E / surface / cave / down). Digs only when nothing open is left.</summary>
		protected bool PlanExplore(IAgentBody body)
		{
			var v = A.View; if (v == null) return false;
			var f = v.Light; int bx = (int)(v.Body.X / 16), by = (int)(v.Body.Y / 16);
			Visited.Add(Key(bx / 8, by / 8));
			if (Dir == 0) Dir = Mode == "W" ? -1 : Mode == "E" ? 1 : (bx < Main.maxTilesX / 2 ? 1 : -1);
			Point best = Point.Zero; double bestS = double.MinValue; bool blockedAhead = false;
			// (agent) the targets come from the planner: a walk-only flood from where the body stands says which frontier tiles it walks to and how far round that is (LEVY_EXPLOREPLAN)
			Wayfinder reach = null;
			if (ExplorePlanOn && body is AgentBody rb && rb.Npc != null)
			{
				try { reach = new Wayfinder(null, null); if (reach.BeginReach(rb, body.FeetTile, v.Rect)) reach.Step(Wayfinder.MaxNodes); else reach = null; }
				catch (Exception) { reach = null; }
			}
			try {
			for (int x = v.Rect.Left + 1; x < v.Rect.Right - 1; x += 2)
				for (int y = v.Rect.Top + 2; y < v.Rect.Bottom - 2; y++)
				{
					if (!Terrain.InWorld(x, y) || !f.Lit(x, y)) continue;
					if (!Standable(x, y)) continue;
					int dx = x - bx, dy = y - by; double dist = Math.Sqrt(dx * dx + dy * dy);
					if (dist < 6 || dist > 56) continue;
					if (Bad.Contains(Key(x, y)) || Visited.Contains(Key(x / 8, y / 8))) continue;
					if (Allowed != null && !Allowed(new Point(x, y))) continue;
					// frontier: unlit or unexplored within 4 tiles
					int unknown = 0;
					for (int ox = -4; ox <= 4; ox += 2) for (int oy = -4; oy <= 4; oy += 2) if (!f.Lit(x + ox, y + oy)) unknown++;
					if (unknown == 0 && !(Mode == "W" || Mode == "E" || Mode == "surface")) continue;
					double s = unknown * 2;
					if (reach != null)
					{
						// a tile the body cannot walk to is no target; one it walks to the long way round counts its detour against it; a "down" run takes only tiles below the feet (else it digs down)
						float rc = reach.ReachCost(x, y); if (float.IsPositiveInfinity(rc)) continue;
						if (Mode == "down" && dy < 2) continue;
						s -= Math.Max(0.0, rc - dist) * 0.25;
						SwitchHits.Hit("EXPLOREPLAN");
					}
					switch (Mode)
					{
						case "W": case "E": s += Dir * dx * 1.5 - Math.Abs(dy) * 0.8; break;
						case "surface": s += Dir * dx * 1.5 - Math.Abs(y - SurfaceAt(x)) * 2.0; break;
						case "down": s += dy * 1.5 + Math.Abs(dx) * 0.2; break;
						default: // cave: open caves first, sideways as much as down; above the surface it heads for cave mouths
							if (ExploreDepthOn && reach != null)
							{
								// (agent) "as much as" over the view: the view is wider than it is tall, so per tile a target down counts the view's width over its height; on a run near the surface the far side won
								// every time and the body ran 400 tiles along the grass (sq1-054; LEVY_EXPLOREDEPTH)
								double k = v.Rect.Height > 0 ? Math.Max(1.0, (double)v.Rect.Width / v.Rect.Height) : 1.0;
								s += Math.Abs(dx) * 0.8 + Math.Max(0, dy) * 0.9 * k + OpenAround(f, x, y) * 0.15;
								if (by < Main.worldSurface) s += Dir * dx * 0.6 / k;
								break;
							}
							s += Math.Abs(dx) * 0.8 + Math.Max(0, dy) * 0.9 + OpenAround(f, x, y) * 0.15;
							if (by < Main.worldSurface) s += Dir * dx * 0.6;
							break;
					}
					if (s > bestS)
					{
						if (!InBounds(x, y)) { Bad.Add(Key(x, y)); continue; }
						if (AvoidHostile && (HostileBiomeAt(x, y) ?? HostileBiomeAt((x + bx) / 2, (y + by) / 2)) is string hb) { BlockedBiome = hb; if (Dir * dx > 0) blockedAhead = true; Bad.Add(Key(x, y)); continue; }
						bestS = s; best = new Point(x, y);
					}
				}
			} finally { reach?.EndReach(); }
			// a W / E / surface run that was blocked by a hostile biome ahead does not turn round and wander back: it stops at the edge
			if (blockedAhead && (Mode == "W" || Mode == "E" || Mode == "surface") && (bestS == double.MinValue || Dir * (best.X - bx) <= 0))
			{
				StopReason = $"the way {(Dir < 0 ? "west" : "east")} runs into the {BlockedBiome}; explore stops at its edge (a hostile biome kills a body with this gear). Go back, explore another direction, or pass avoid_hostile_biomes:false";
				return false;
			}
			if (bestS > double.MinValue)
			{
				// the body's own short search says whether it can get there on foot: a frontier tile behind a wall it cannot climb is passed over for the next best (three tries; then the walk is tried anyway)
				if (reach == null && _reachTries < 3 && !QuickReach(body, best)) { _reachTries++; Bad.Add(Key(best.X, best.Y)); return PlanExplore(body); }
				_reachTries = 0;
				var target = best; _planKey = Key(target.X, target.Y); Bad.Add(_planKey); // visited once whatever happens
				Enqueue($"explore {Mode} to ({target.X},{target.Y})", b => b.GoTo(target, true));
				return true;
			}
			if (NoDig) return false;
			// nothing open: W/E/surface keep walking that way along the ground the body can reach from where it stands (never toward a distant sky island); cave/down dig a staircase
			if (Mode == "W" || Mode == "E" || Mode == "surface")
			{
				var g = GroundAhead(bx, by, Dir) ?? (GroundAhead(bx, by, -Dir) is Point back ? (Point?)back : null);
				if (g != null && AvoidHostile && HostileBiomeAt(g.Value.X, g.Value.Y) is string hb2) { BlockedBiome = hb2; StopReason = $"the way {(g.Value.X < bx ? "west" : "east")} runs into the {hb2} near ({g.Value.X},{g.Value.Y}); explore stops at its edge (a hostile biome kills a body with this gear). Go back, explore another direction, or pass avoid_hostile_biomes:false"; return false; }
				if (g != null && !InBounds(g.Value.X, g.Value.Y)) { StopReason = BoundsStop(); return false; }
				if (g != null)
				{
					var t = g.Value; if (Math.Sign(t.X - bx) != Dir) Dir = -Dir;
					_planKey = Key(t.X, t.Y); Bad.Add(_planKey);
					Enqueue($"walk {(Dir < 0 ? "W" : "E")} to ({t.X},{t.Y})", b => b.GoTo(t, true));
					return true;
				}
				// no standing ground to either side within reach: dig sideways like a cave explorer
			}
			// the body digs its own body-sized passage (stairs down and sideways) with its best pickaxe
			bool side = Mode == "W" || Mode == "E" || Mode == "surface"; var dig = new Point(Math.Clamp(bx + Dir * (side ? 12 : 8), 20, Main.maxTilesX - 20), Math.Min(Main.maxTilesY - 60, by + (side ? 0 : 8)));
			if (!InBounds(dig.X, dig.Y)) { StopReason = BoundsStop(); return false; }
			if (AvoidHostile && HostileBiomeAt(dig.X, dig.Y) is string hb3) { BlockedBiome = hb3; StopReason = $"every way on leads into the {hb3} (the next dig would go toward ({dig.X},{dig.Y})); explore stops here. Explore another direction, or pass avoid_hostile_biomes:false"; return false; }
			_planKey = Key(dig.X, dig.Y);
			Enqueue($"dig toward ({dig.X},{dig.Y})", b => b is AgentBody ab ? ab.DigToLit(dig) : b.DigTo(dig));
			return true;
		}

		private int _reachTries;
		private readonly List<Vector2> _reachPath = new();
		/// <summary>Lab switch: LEVY_WAYREACH=0 checks explore targets with the old 3000-node short search.</summary>
		internal static readonly bool WayReachOn = Environment.GetEnvironmentVariable("LEVY_WAYREACH") != "0";
		/// <summary>Lab switch: LEVY_EXPLOREPLAN=0 picks explore targets from the view and checks them one at a time with the short search (A/B).</summary>
		internal static readonly bool ExplorePlanOn = Environment.GetEnvironmentVariable("LEVY_EXPLOREPLAN") != "0";
		/// <summary>Lab switch: LEVY_EXPLOREDEPTH=0 scores a cave explore's targets per tile across and down alike (A/B).</summary>
		internal static readonly bool ExploreDepthOn = Environment.GetEnvironmentVariable("LEVY_EXPLOREDEPTH") != "0";
		/// <summary>The short route search (the body's own abilities, a few thousand nodes) finds a way on foot to the tile. A body that is not a real agent body always passes.</summary>
		private bool QuickReach(IAgentBody body, Point t)
		{
			var s = (body as AgentBody)?.Npc; if (s == null) { _reachTries = 0; return true; }
			try
			{
				if (!WayReachOn) return global::Levy.Common.Movement.Pathfinder.FindPath(s.NPC.Bottom, global::Levy.Common.Movement.TileNav.BottomCentre(t.X, t.Y), s.AgentAbilities, _reachPath, 3000);
				// the agent's own walk model (ropes, water, gaps, a body two columns wide) over the box of the trip, a larger budget: a detour or a rope-only way counts; a search that runs out of budget is left to the walk
				if (!global::Levy.Common.Movement.TileNav.IsStandable(t.X, t.Y) && !global::Levy.Common.Movement.TileNav.NearestStandable(t.X, t.Y, global::Levy.Common.LevyConstants.Movement.GoalSnapTiles, out t)) return false;   // (a chest, an ore tile: the ground next to it, as the short search snaps it)
				var wf = new Wayfinder(null, null);
				if (!wf.Begin((AgentBody)body, body.FeetTile, t, false)) return true;
				var st = wf.Step(20000);
				return st == Wayfinder.St.Found || st == Wayfinder.St.Running;
			}
			catch (Exception) { return true; }
		}

		private static int OpenAround(LightField f, int x, int y)
		{
			int n = 0; for (int ox = -8; ox <= 8; ox += 2) for (int oy = -6; oy <= 6; oy += 2) { if (!Terrain.InWorld(x + ox, y + oy)) continue; if (f.Lit(x + ox, y + oy) && !Terrain.Solid(Main.tile[x + ox, y + oy])) n++; }
			return n;
		}

		/// <summary>A body (3 tiles tall) can stand at (x,y): (x,y) is the tile above the feet, open for 3 tiles, with ground or a platform under it.</summary>
		public static bool Standable(int x, int y)
		{
			if (!Terrain.InWorld(x, y + 1) || !Terrain.InWorld(x, y - 2)) return false;
			for (int k = 0; k < 3; k++) { Tile t = Main.tile[x, y - k]; if (Terrain.Solid(t) || t.LiquidAmount > 200 && t.LiquidType == LiquidID.Lava) return false; }
			Tile g = Main.tile[x, y + 1];
			return g.HasTile && (Main.tileSolid[g.TileType] || Main.tileSolidTop[g.TileType]) && !g.IsActuated;
		}

		/// <summary>The first ground in a column, skipping floating islands: a land mass under 30 tiles thick with 14 open tiles beneath it hangs in the sky, it is not the ground.</summary>
		public static int SurfaceAt(int x)
		{
			x = Math.Clamp(x, 2, Main.maxTilesX - 3);
			for (int y = 40; y < Main.maxTilesY - 2; y++)
			{
				Tile t = Main.tile[x, y];
				if (t.LiquidAmount > 0 && !Terrain.Solid(t)) return y - 1;
				if (!(Terrain.Solid(t) || (t.HasTile && Main.tileSolidTop[t.TileType]))) continue;
				// a land mass: follow it down; a thin one with 14 open tiles in a row under it is a sky island
				int open = 0, yy = y, solid = 0;
				for (; yy < Main.maxTilesY - 2 && open < 14; yy++)
				{
					Tile u = Main.tile[x, yy];
					if (Terrain.Solid(u) || (u.HasTile && Main.tileSolidTop[u.TileType]) || u.LiquidAmount > 0) { open = 0; solid++; } else open++;
				}
				if (open < 14 || solid >= 30) return y - 1; // it goes on to the world's depths, or it is deep rock with a cave below: this is the ground
				y = yy; // an island: carry on below it
			}
			return (int)Main.worldSurface;
		}

		/// <summary>The farthest standable ground along the body's own level in direction dir (within 8..60 tiles, no more than 25 tiles above or below the feet), or null.</summary>
		protected Point? GroundAhead(int bx, int by, int dir)
		{
			for (int k = 60; k >= 8; k -= 4)
			{
				int x = Math.Clamp(bx + dir * k, 20, Main.maxTilesX - 20);
				for (int dy = 0; dy <= 25; dy++)
					foreach (int y in dy == 0 ? new[] { by } : new[] { by + dy, by - dy })
						if (Standable(x, y) && !Bad.Contains(Key(x, y))) return new Point(x, y);
			}
			return null;
		}

		protected string LootSummary() => $"{Pots} pots, {Chests} chests ({ChestItems} stacks taken), {Crystals} crystals, {OreMined} ore tiles";
	}

	/// <summary>explore(direction: W|E|surface|cave|down, loot_pots, loot_chests, loot_crystals, mine: [ore names] | "all").</summary>
	public sealed class ExploreScript : BodyScript
	{
		private int _moves; private bool _stopAtNight = true; private double _pct0;
		public override void Begin()
		{
			base.Begin(); _pct0 = A.Explored.Percent;
			string d = ((string)Args["direction"] ?? (string)Args["mode"] ?? "cave").Trim();
			Mode = d.ToUpperInvariant() switch { "W" or "WEST" or "LEFT" => "W", "E" or "EAST" or "RIGHT" => "E", "SURFACE" => "surface", "DOWN" => "down", _ => "cave" };
			_stopAtNight = (bool?)Args["stop_at_night"] ?? true; AvoidHostile = (bool?)Args["avoid_hostile_biomes"] ?? true;
			var f = A.Body?.FeetTile ?? Point.Zero;
			if (_stopAtNight && !Main.dayTime && f.Y < Main.worldSurface) throw new ArgumentException("explore: it is night and you are on the surface, where zombies, demon eyes and worse spawn: build or enter shelter and wait for day, or dig down. To explore anyway pass stop_at_night:false");
			if (AvoidHostile && HostileBiomeAt(f.X, f.Y) is string here) { AvoidHostile = false; Note = $"started inside the {here}: avoid_hostile_biomes is off for this run (you are already in it)"; }
		}
		public override string Step(IAgentBody body)
		{
			if (_stopAtNight && !Main.dayTime && StartedDay && body.FeetTile.Y < Main.worldSurface) return $"night fell: explore stopped at ({body.FeetTile.X},{body.FeetTile.Y}) on the surface. Shelter or go home (return_home), or explore again with stop_at_night:false";
			if (RunPlan(body)) return null;
			if (PlanLoot(body)) return null;
			if (PlanExplore(body)) { _moves++; return null; }
			if (StopReason != null) return StopReason;
			if (BoundsHit != null && Plan.Count == 0) return BoundsStop();
			return null;
		}
		public override string Progress()
		{
			var p = A.Position ?? Vector2.Zero;
			return $"explored {A.Explored.Percent:0.00}% of the world ({A.Explored.Percent - _pct0:+0.00;-0.00}% this run), {_moves} moves, {WalkedTiles:0} tiles walked, now {(int)(p.X / 16 - Origin.X):+0;-0} x, {(int)(p.Y / 16 - Origin.Y):+0;-0} y from the start; looted {LootSummary()}{FightText}";
		}
	}

	/// <summary>mine_until(item, count): mines the ore that drops <c>item</c> wherever it is seen, exploring caves to find more, until the bag holds <c>count</c>.</summary>
	public sealed class MineUntilScript : BodyScript
	{
		private string _item; private int _goal, _start;
		public override void Begin()
		{
			base.Begin();
			_item = Normalize((string)Args["item"] ?? throw new ArgumentException("mine_until needs item"));
			_goal = (int?)Args["count"] ?? 10; OreWanted.Clear(); OreWanted.Add(_item); AllOre = false;
			LootPots = (bool?)Args["loot_pots"] ?? false; LootChests = (bool?)Args["loot_chests"] ?? false; LootCrystals = (bool?)Args["loot_crystals"] ?? true;
			Mode = "cave"; _start = Count(A.Body, _item); ReadDetour(30);
		}
		public override string Step(IAgentBody body)
		{
			int have = Count(body, _item);
			if (have >= _goal) return $"have {have} {_item}";
			if (RunPlan(body)) return null;
			if (PlanLoot(body)) return null;
			// remembered veins of this ore first, then explore
			var mem = A.Explored.Landmarks.Values.Where(l => l.Kind == "ore" && string.Equals(l.Name, _item, StringComparison.OrdinalIgnoreCase) && !l.Gone && !Bad.Contains(Key(l.X, l.Y)) && InBounds(l.X, l.Y))
				.OrderBy(l => Vector2.Distance(new Vector2(l.X, l.Y), body.Position / 16f)).FirstOrDefault();
			if (mem != null && Vector2.Distance(new Vector2(mem.X, mem.Y), body.Position / 16f) > 20)
			{
				var pt = new Point(mem.X, mem.Y); _planKey = Key(mem.X, mem.Y); Bad.Add(_planKey); mem.Gone = true;
				Enqueue($"go to remembered {_item} at ({pt.X},{pt.Y})", b => b.GoNear(pt, 6, true)); return null;
			}
			if (!PlanExplore(body) && StopReason != null) return StopReason;
			return null;
		}
		public override string Progress() => $"{Count(A.Body, _item)}/{_goal} {_item} (+{Count(A.Body, _item) - _start} this run), {OreMined} ore tiles mined";
	}

	/// <summary>gather(what: wood|stars|herbs, count): fells trees, picks up fallen stars, cuts herbs; explores along the surface to find more.</summary>
	public sealed class GatherScript : BodyScript
	{
		private string _what, _item; private int _goal;
		public override void Begin()
		{
			base.Begin(); LootPots = LootChests = false; LootCrystals = false; ReadDetour(25);
			_what = ((string)Args["what"] ?? "wood").ToLowerInvariant(); _goal = (int?)Args["count"] ?? 50;
			_item = _what switch { "wood" => "Wood", "stars" or "star" => "Fallen Star", _ => null };
			Mode = (string)Args["direction"] is string d ? (d.ToUpperInvariant() == "W" ? "W" : "E") : "surface";
		}
		public override string Step(IAgentBody body)
		{
			int have = Have(body);
			if (have >= _goal) return $"have {have} {_what}";
			if (RunPlan(body)) return null;
			if (Detour && PlanLoot(body)) return null;
			var v = A.View; if (v == null) return null;
			string kind = _what switch { "wood" => "tree", "stars" or "star" => "fallen_star", _ => "herb" };
			var t = v.Things.Where(x => x.Kind == kind && !Bad.Contains(Key(x.X, x.Y)) && InBounds(x.X, x.Y) && (kind != "herb" || x.Name.Contains("blooming") || (bool?)Args["any_herb"] == true)).OrderBy(x => x.Dist).FirstOrDefault();
			if (t != null)
			{
				var pt = new Point(t.X, t.Y); _planKey = Key(t.X, t.Y); Bad.Add(_planKey);
				if (kind == "fallen_star") Enqueue($"pick up Fallen Star at ({pt.X},{pt.Y})", b => b.GoTo(pt, true));
				else { Enqueue($"go to {t.Name} ({pt.X},{pt.Y})", b => b.GoNear(pt, 3, true)); Enqueue($"{(kind == "tree" ? "chop" : "cut")} {t.Name} ({pt.X},{pt.Y})", b => { var r = b.Mine(pt); if (r.Ok) Progressed(); return r; }); }
				return null;
			}
			if (!PlanExplore(body) && StopReason != null) return StopReason;
			return null;
		}
		private int Have(IAgentBody b)
		{
			if (_item != null) return Count(b, _item);
			int n = 0; if (b?.Bag != null) foreach (var i in b.Bag) if (!StatusBuilder.Empty(i) && (i.type == ItemID.Daybloom || i.type == ItemID.Moonglow || i.type == ItemID.Blinkroot || i.type == ItemID.Deathweed || i.type == ItemID.Waterleaf || i.type == ItemID.Fireblossom || i.type == ItemID.Shiverthorn)) n += i.stack;
			return n;
		}
		public override string Progress() => $"{Have(A.Body)}/{_goal} {_what}";
	}

	/// <summary>go_to(place): "x,y" or [x,y], "spawn"/"home", "bed", an agent id, or a remembered landmark kind ("chest", "altar", "life_crystal"...); return_home is go_to(home) and uses a Magic Mirror / Recall Potion if carried.</summary>
	public sealed class GoToScript : BodyScript
	{
		/// <summary>Lab switch: LEVY_RECALL=0 has return_home walk and climb home even with a recall item (a mirror, a Cell Phone, a Shellphone, a Recall Potion) in the bag.</summary>
		internal static readonly bool RecallOn = Environment.GetEnvironmentVariable("LEVY_RECALL") != "0";
		public bool Home; private Point _target; private string _label; private bool _sent, _mirrored;
		private bool _travel = true; private Climber _climber; private int _climbs;
		/// <summary>go_to and return_home are trips: the body holds its fire and walks past hostiles while it is healthy (travel: false hands the road back to the combat AI).</summary>
		public override bool Travelling => _travel;
		public override bool Leashed => false;
		public override void Begin()
		{
			base.Begin();
			_travel = (bool?)Args["travel"] ?? true; ReadDetour(15, def: !Home); _from = A.Body?.FeetTile;
			var place = Args["place"] ?? Args["to"];
			if (Home || place == null || (place.Type == JTokenType.String && ((string)place == "home" || (string)place == "spawn"))) { _target = HomeTile(out _label); Home = true; if (Args["detour_loot"]?.Type != JTokenType.Boolean) Detour = false; return; }
			if (place is JArray arr && arr.Count >= 2) { _target = new Point((int)arr[0], (int)arr[1]); _label = $"({_target.X},{_target.Y})"; return; }
			string s = (string)place;
			var parts = s.Split(',', ' ', StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y)) { _target = new Point(x, y); _label = $"({x},{y})"; return; }
			var ag = AgentRegistry.ById(s); if (ag?.Position != null) { _target = (ag.Position.Value / 16f).ToPoint(); _label = "agent " + s; return; }
			var p = A.Position ?? Vector2.Zero;
			var lm = A.Explored.Landmarks.Values.Where(l => !l.Gone && (string.Equals(l.Kind, s, StringComparison.OrdinalIgnoreCase) || string.Equals(l.Name, s, StringComparison.OrdinalIgnoreCase)))
				.OrderBy(l => Vector2.Distance(new Vector2(l.X, l.Y), p / 16f)).FirstOrDefault();
			if (lm == null) throw new ArgumentException($"go_to: '{s}' is not a coordinate, home, an agent or anything this agent remembers");
			_target = new Point(lm.X, lm.Y); _label = $"{lm.Name} at ({lm.X},{lm.Y})";
		}
		/// <summary>Home is where Recall and a mirror take the body: its bed spawn, else its barracks, else the world spawn.</summary>
		private Point HomeTile(out string label)
		{
			if (A.Body is Body.AgentBody ab) { var v = Body.UseItemAction.HomeOf(ab, out string where); label = "home (" + where + ")"; return new Point((int)(v.X / 16), (int)(v.Y / 16) - 2); }
			label = "home"; return new Point(Main.spawnTileX, Main.spawnTileY - 2);
		}

		/// <summary>Lab switch: LEVY_ARRIVEGROUND=0 lets go_to report "arrived" for a body that passes within 4 tiles of the goal in the air (A/B).</summary>
		public static readonly bool ArriveGroundOn = Environment.GetEnvironmentVariable("LEVY_ARRIVEGROUND") != "0";
		/// <summary>(agent) The body is where it can stop: on the ground, in a liquid, or holding a rope. A body falling past the goal has not arrived (d3 1:32:10: "arrived ... 4 tiles from (3064,478)" 8 ticks before a 47-tile fall killed it).</summary>
		private bool Settled()
		{
			if (!ArriveGroundOn || !(A.Soldier is global::Levy.Content.NPCs.SoldierNPC sn)) return true;
			var c = sn.NPC.Center; bool rope = Math.Abs(sn.NPC.velocity.Y) < 1f && global::Levy.Common.Agents.Body.Ropes.IsRope((int)(c.X / 16f), (int)(c.Y / 16f));
			if (sn.AgentGrounded || sn.NPC.wet || rope) return true;
			global::Levy.Common.Movement.SwitchHits.Hit("ARRIVEGROUND"); return false;
		}
		/// <summary>Lab switch: LEVY_GOTOSTAND=0 makes go_to wait for the body within 4 tiles of the raw goal however the walk ended (A/B).</summary>
		public static readonly bool GotoStandOn = Environment.GetEnvironmentVariable("LEVY_GOTOSTAND") != "0";
		/// <summary>How far from the raw goal the stand the walk resolved may lie for go_to to call the trip done there.</summary>
		public const float GotoStandTiles = 12f;
		private static string Shorten(string t) { t = t ?? ""; int i = t.IndexOf(" (bag:", StringComparison.Ordinal); if (i > 0) t = t.Substring(0, i); return t.Length <= 160 ? t : t.Substring(0, 157) + "..."; }
		private bool _goalChecked; private int _suspAtSend;
		/// <summary>Lab switch: LEVY_GOTOCLIMB=0 lets a go_to or return_home trip that makes no headway under a goal high above run until the script's own no-progress stop.</summary>
		internal static readonly bool GotoClimbOn = Environment.GetEnvironmentVariable("LEVY_GOTOCLIMB") != "0";
		private int _wBestY = int.MaxValue, _wTicks; private float _wBestD = float.MaxValue;
		public override string Step(IAgentBody body)
		{
			if (!_goalChecked)
			{
				_goalChecked = true;
				if (!Home && Bnd != null && !Bnd.Empty && Bnd.Violation(A, _target.X, _target.Y) is string gv) return $"refused: the goal {_label} is outside your bounds ({gv}); go somewhere inside them or widen them (set_bounds, or this script's bounds argument)";
			}
			if (Vector2.Distance(body.Position / 16f, _target.ToVector2()) <= 4 && Settled()) return "arrived at " + _label;
			if (_climber != null)
			{
				switch (_climber.Step(body))
				{
					case Climber.R.Running: Note = "climbing toward " + _label + ": " + _climber.Describe(body); return null;
					case Climber.R.Failed: Finish("stuck", $"cannot reach {_label}: it is {Math.Max(0, body.FeetTile.Y - _target.Y)} tiles up and the climb failed: {_climber.Why}"); return null;
					default: Note = "climbed out (" + _climber.Status + "); walking on"; _climber = null; _sent = false; Refusals = 0; Progressed(); return null;
				}
			}
			if (Detour && DetourHealthy())
			{
				// a detour in progress runs first; while the walk is on, a chest or crystal that comes into view turns the walk aside (the walk resumes after the loot)
				if (LootActive) { if (RunPlan(body)) return null; }
				else if (_sent && body.IsBusy && Main.GameUpdateCount % 20 == 0 && DetourPlan(body)) { body.Cancel(); _sent = false; return null; }
				else if (!body.IsBusy && DetourPlan(body)) return null;
			}
			// (agent) a trip that has neither risen nor come nearer for 15 s, with the goal more than a jump up, is called off and the climb takes over (rope, platforms, blocks, stairs), as when the
			// trip is refused: the trip planner took the platform ladder in a 2-wide shaft for a walk the walk could not make, and planned the same walk again for 40 s (the full lab's shaft go_to;
			// LEVY_GOTOCLIMB)
			if (GotoClimbOn && _sent && body.IsBusy && _climber == null && _climbs < 5 && body is Body.AgentBody)
			{
				var fw = body.FeetTile; float dw = Vector2.Distance(fw.ToVector2(), _target.ToVector2());
				if (fw.Y < _wBestY - 1 || dw < _wBestD - 3f) { _wBestY = Math.Min(_wBestY, fw.Y); _wBestD = Math.Min(_wBestD, dw); _wTicks = 0; }
				else if (++_wTicks > 900 && fw.Y - _target.Y > 4)
				{
					int gy = Math.Max(_target.Y, Climber.SurfaceRow(fw.X)); _wTicks = 0;
					if (fw.Y > gy + 1) { SwitchHits.Hit("GOTOCLIMB"); body.Cancel(); _climbs++; _climber = new Climber(this); _climber.Begin(body, gy); Note = $"the trip made no headway for 15 s -> climbing {fw.Y - gy} tiles first"; _sent = false; return null; }
				}
			}
			if (body.IsBusy) return null;
			if (Home && !_mirrored && RecallOn && body is Body.AgentBody rb)
			{
				// (agent) a recall item in the body's own bag takes it home before any walking or climbing, as a player uses one: one that is not used up first (a mirror, a Cell Phone, a Shellphone
				// in home mode, a mod's item that does the same), else a Recall Potion; a Shellphone in spawn mode only when home is the world spawn (Eve, 12-22: "Levy should use their magic mirror if
				// they have a magic mirror"; LEVY_RECALL)
				_mirrored = true;
				var bag = body.Bag; var fe = body.FeetTile;
				if (Vector2.Distance(fe.ToVector2(), _target.ToVector2()) > 3f)
				{
					Body.UseItemAction.HomeOf(rb, out string where);
					int pick = -1, rank = 9;
					for (int i = 0; bag != null && i < AgentInventory.CursorSlot && i < bag.Length; i++)
					{
						if (StatusBuilder.Empty(bag[i])) continue;
						var k = Body.UseItemAction.Recall.Of(bag[i]);
						int r = k == Body.UseItemAction.Recall.Kind.None ? 9 : k == Body.UseItemAction.Recall.Kind.WorldSpawn ? (where.StartsWith("the world spawn") ? 2 : 9) : bag[i].consumable ? 1 : 0;
						if (r < rank) { rank = r; pick = i; }
					}
					if (pick >= 0) { int slot = pick; SwitchHits.Hit("RECALL"); if (Do("use " + bag[pick].Name + " to go home", () => body.UseItem(slot))) return null; }
				}
			}
			if (Home && Body.Trail.On && !_crumbOff && body is Body.AgentBody && CrumbStep(body)) return null;
			// (agent) the walk ended where it says it can get: the goal is inside blocks or in the air and the body stands on the nearest tile it can (the body's go_to resolves that stand). The script took only
			// "within 4 tiles of the raw goal" and sent the same walk again for as long as it ran: d2 1:05 ("8 tiles from (3645,420)" for 112 s at night while zombies took Ada to 22 HP), d2-019 / d2-020 on the bench (LEVY_GOTOSTAND)
			if (GotoStandOn && _sent && body.LastResult != null && body.LastResult.Ok && Settled() && Vector2.Distance(body.Position / 16f, _target.ToVector2()) <= GotoStandTiles)
			{ global::Levy.Common.Movement.SwitchHits.Hit("GOTOSTAND"); return $"arrived as near {_label} as the body can stand: {Shorten(body.LastResult.Reason)}"; }
			if (_sent && body.LastResult != null && !body.LastResult.Ok && CancelMark != _suspAtSend) { _sent = false; Note = "walk interrupted by a fight; going on"; Progressed(); } // a fight cancelled the walk: not a refusal, send it again
			if (_sent && body.LastResult != null && !body.LastResult.Ok)
			{
				var f = body.FeetTile; string why = body.LastResult.Reason;
				// the way is more than a jump up (a shaft, a cliff): climb with platforms and stairs, then walk on
				if (f.Y - _target.Y > 4 && _climbs < 5 && body is Body.AgentBody)
				{
					int goalY = Math.Max(_target.Y, Climber.SurfaceRow(f.X));
					if (f.Y > goalY + 1) { _climbs++; _climber = new Climber(this); _climber.Begin(body, goalY); Note = $"{why} -> climbing {f.Y - goalY} tiles first"; _sent = false; return null; }
				}
				Refusals++; Note = "go_to refused: " + why; if (Refusals >= 3) { Finish("stuck", "cannot reach " + _label + ": " + why); }
			}
			_suspAtSend = CancelMark; _sent = Do("go to " + _label, () => body.GoTo(_target)); _wBestY = int.MaxValue; _wBestD = float.MaxValue; _wTicks = 0;
			return null;
		}
		// ---- (agent) back the way the body came (LEVY_BREADCRUMB): home deep above and the trail leads there, so the trip goes back along the trail a stretch at a time, each stretch a go_to of its own
		// (a short plan; a drop the body fell down is climbed); after three stretches in a row fail, or once home is no longer deep above, the trip plans straight for home as before
		private List<Point> _crumb; private bool _crumbOff, _crumbSent; private int _ci, _cTarget, _crumbFails, _crumbLeg = CrumbLegTiles; private string _crumbWhy = "";
		/// <summary>The trail is followed only when home is at least this many rows above the feet.</summary>
		internal const int CrumbRows = 12;
		/// <summary>A stretch of the way back: this many tiles of trail, at most 28 tiles from the body in a straight line.</summary>
		internal const int CrumbLegTiles = 36;
		/// <summary>True while a stretch is under way or was just sent.</summary>
		private bool CrumbStep(IAgentBody body)
		{
			var tb = (Body.AgentBody)body; var f = body.FeetTile;
			if (_crumb == null)
			{
				_crumbOff = true;
				if (f.Y - _target.Y < CrumbRows) return false;
				_crumb = tb.Trail.Back(f, _target, 20, out _crumbWhy);
				if (_crumb == null) { Note = "no way back along the trail (" + _crumbWhy + "); going straight home"; return false; }
				_crumbOff = false; _ci = 0; SwitchHits.Hit("BREADCRUMB");
			}
			if (_crumbSent)
			{
				_crumbSent = false; var lr = body.LastResult;
				if (lr != null && lr.Ok) { _ci = Math.Max(_ci, _cTarget); _crumbFails = 0; _crumbLeg = CrumbLegTiles; Progressed(); }
				else if (CancelMark == _suspAtSend)   // (merge glue: the trail's walks count fight cancels the way realgoto's FIGHTPICKUP does; CancelMark is Suspensions with LEVY_FIGHTPICKUP=0)
				{
					_crumbFails++; _crumbLeg = Math.Max(6, _crumbLeg / 2);
					if (_crumbFails >= 3) { _crumbOff = true; Note = "the way it came is blocked (" + Trim(lr?.Reason) + "); going straight home"; return false; }
				}
			}
			// the body may be further along than the stretch's end: on from the furthest point it stands by
			for (int i = _crumb.Count - 1; i > _ci; i--) if (Math.Abs(_crumb[i].X - f.X) <= 2 && Math.Abs(_crumb[i].Y - f.Y) <= 2) { _ci = i; break; }
			if (_ci >= _crumb.Count - 1 || f.Y - _target.Y < CrumbRows / 2) { _crumbOff = true; Note = "back up the way it came; going on home"; return false; }
			int j = _ci; double len = 0;
			while (j + 1 < _crumb.Count)
			{
				double d = Vector2.Distance(_crumb[j].ToVector2(), _crumb[j + 1].ToVector2());
				if (j > _ci && (len + d > _crumbLeg || Vector2.Distance(_crumb[j + 1].ToVector2(), f.ToVector2()) > 28)) break;
				len += d; j++;
			}
			_cTarget = j; var pt = _crumb[j]; _suspAtSend = CancelMark;
			_crumbSent = Do($"go back the way it came, to ({pt.X},{pt.Y})", () => body.GoTo(pt));
			if (_crumbSent) { Note = $"back the way it came: point {j} of {_crumb.Count - 1} on the trail home"; return true; }
			if (++_crumbFails >= 3) { _crumbOff = true; return false; }
			return true;
		}
		private static string Trim(string s) => s == null ? "?" : s.Length > 120 ? s.Substring(0, 120) : s;

		public override string Progress()
		{
			var p = A.Position ?? Vector2.Zero;
			string s = $"{Vector2.Distance(p / 16f, _target.ToVector2()):0} tiles from {_label}";
			var body = A.Body; if (!Climber.TripSaysOn || body == null || _from == null) return s;
			// (agent) how far the trip got and what the bag still holds for the rest (LEVY_TRIPSAYS)
			var f = body.FeetTile; int up = f.Y - _target.Y, across = Math.Abs(f.X - _target.X);
			s += $": {(up > 0 ? up + " rows up" : up < 0 ? -up + " rows down" : "level")} and {across} across, {Vector2.Distance(_from.Value.ToVector2(), _target.ToVector2()):0} tiles at the start";
			if (up > 4) s += "; " + Climber.Kit(body);
			return s;
		}
		private Point? _from;
	}

	/// <summary>guard(x, y, radius, time_s): holds an area; Levy's AI fights whatever comes. Ends after time_s (if given).</summary>
	public sealed class GuardScript : BodyScript
	{
		private Point _at; private int _r; private double _secs; private int _kills0;
		public override void Begin()
		{
			base.Begin();
			var p = A.Position ?? Vector2.Zero;
			_at = new Point((int?)Args["x"] ?? (int)(p.X / 16), (int?)Args["y"] ?? (int)(p.Y / 16)); _r = (int?)Args["radius"] ?? 10; _secs = (double?)Args["time_s"] ?? 0;
			_kills0 = A.Record?.Kills ?? 0;
		}
		public override string Step(IAgentBody body)
		{
			Progressed(); // standing guard is the job
			if (_secs > 0 && (Main.GameUpdateCount - Started) / 60.0 >= _secs) return $"guarded ({_at.X},{_at.Y}) for {_secs:0} s";
			if (body.IsBusy) return null;
			if (Vector2.Distance(body.Position / 16f, _at.ToVector2()) > _r) Do("return to post", () => body.GoTo(_at, true));
			return null;
		}
		public override string Progress() => $"guarding ({_at.X},{_at.Y}) r{_r}, {(A.Record?.Kills ?? 0) - _kills0} kills";
	}

	/// <summary>stance(stance, retreat_hp, order...): sets tactics and finishes at once (see set_tactics).</summary>
	public sealed class StanceScript : ScriptRun
	{
		public override string Step(IAgentBody body) { string r = AgentTools.ApplyTactics(A, Args); return r ?? "tactics set"; }
		public override string Progress() => string.Join(", ", A.Tactics.Select(k => k.Key + "=" + k.Value));
	}

	/// <summary>farm(radius, seeds, time_s): harvests blooming herbs in the area and replants empty pots / planter boxes / grass with the seeds carried.</summary>
	public sealed class FarmScript : BodyScript
	{
		private Point _at; private int _r, _harvested, _planted;
		public override void Begin()
		{
			base.Begin(); LootPots = LootChests = LootCrystals = false;
			var p = A.Position ?? Vector2.Zero; _at = new Point((int?)Args["x"] ?? (int)(p.X / 16), (int?)Args["y"] ?? (int)(p.Y / 16)); _r = (int?)Args["radius"] ?? 20;
		}
		private static readonly int[] Seeds = { ItemID.DaybloomSeeds, ItemID.MoonglowSeeds, ItemID.BlinkrootSeeds, ItemID.DeathweedSeeds, ItemID.WaterleafSeeds, ItemID.FireblossomSeeds, ItemID.ShiverthornSeeds };
		public override string Step(IAgentBody body)
		{
			Progressed();
			if (RunPlan(body)) return null;
			for (int x = _at.X - _r; x <= _at.X + _r; x++)
				for (int y = _at.Y - _r; y <= _at.Y + _r; y++)
				{
					if (!Terrain.InWorld(x, y) || Bad.Contains(Key(x, y))) continue;
					Tile t = Main.tile[x, y];
					if (t.HasTile && t.TileType == TileID.BloomingHerbs)
					{ var pt = new Point(x, y); _planKey = Key(x, y); Bad.Add(_planKey); Enqueue("go to herb", b => b.GoNear(pt, 3, true)); Enqueue("harvest herb", b => { _harvested++; return b.Mine(pt); }); return null; }
					if (!t.HasTile && Main.tile[x, y + 1].HasTile && (Main.tile[x, y + 1].TileType == TileID.ClayPot || Main.tile[x, y + 1].TileType == TileID.PlanterBox))
					{
						int seed = SeedSlot(body); if (seed < 0) continue;
						var pt = new Point(x, y); int st = body.Bag[seed].type; _planKey = Key(x, y); Bad.Add(_planKey);
						Enqueue("go to pot", b => b.GoNear(pt, 3, true)); Enqueue("plant", b => { _planted++; return b.Place(pt, st); }); return null;
					}
				}
			if ((Main.GameUpdateCount - Started) % 1800 == 0) Bad.Clear(); // look again every 30 s
			double secs = (double?)Args["time_s"] ?? 0; if (secs > 0 && (Main.GameUpdateCount - Started) / 60.0 >= secs) return $"farmed {secs:0} s";
			return null;
		}
		private static int SeedSlot(IAgentBody b) { var bag = b.Bag; if (bag == null) return -1; for (int i = 0; i < bag.Length; i++) if (!StatusBuilder.Empty(bag[i]) && Seeds.Contains(bag[i].type)) return i; return -1; }
		public override string Progress() => $"harvested {_harvested}, planted {_planted} around ({_at.X},{_at.Y})";
	}
}
