using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// go_to as a player travels (agent bodies; walk_only false): a <see cref="Wayfinder"/> plan, set against the route planner's own walk. When the walk is about as quick as the plan (or the plan has no work in it) the body walks it,
	/// exactly as a plain go_to does. Otherwise the plan's legs run one at a time (walk, dig, climb, bridge) and the way is planned again from where each leg ends. A walk that gets stuck on the way hands over to a plan from there,
	/// with the stuck steps closed to walking. The answer says what was mined and placed.
	/// </summary>
	internal sealed class TravelAction : AgentAction
	{
		private readonly Point _t; private readonly int _near; private Point _stand; private string _note;
		private enum Ph { Plan, WalkAll, Leg }
		private Ph _ph; private Wayfinder _wf; private readonly HashSet<long> _banWalk = new(), _banAll = new(); private global::Levy.Common.Movement.Route _probe; private int _planTicks;
		private AgentAction _sub; private Walker _walk; private Wayfinder.Leg _leg; private Point _legFeet; private bool _walkStuck; private int _stuckBans;
		private int _climbFails, _bridgeFails, _plans, _fails, _mined, _climbed, _bridged, _digLegs, _climbLegs, _bridgeLegs; private string _lastWhy; private Dictionary<int, int> _bag0;
		public static long Trips, WorkTrips, Walked, LegsRun, LegFails; public static double PlanMs;
		/// <summary>Lab switch: LEVY_TRAVELWORK=0 makes every go_to walk only (the plain walk), for before / after runs in one build.</summary>
		public static readonly bool On = Environment.GetEnvironmentVariable("LEVY_TRAVELWORK") != "0";
		/// <summary>The last plan, for the lab ("walk>(x,y) dig>(x,y)x3").</summary>
		public static string LastPlan = "";
		public TravelAction(Point t, int near = 0) { _t = t; _near = near; }
		public override string Name => _near > 0 ? "go_near" : "go_to";
		public override int MaxTicks => 60 * 600;

		public override AgentActionResult Start(AgentBody b)
		{
			bool pick = AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick) >= 0;
			string fail = GoToAction.ResolveStand(b, _t, _near, out _stand, out _note, pick && _near == 0);
			if (fail != null) return Fail(fail);
			var bnd = Bounds.For(b); var ag = AgentRegistry.ByLevy(b.LevyId);
			if (bnd != null && !bnd.Empty && ag != null && bnd.Violation(ag, _stand.X, _stand.Y) is string bv) return Fail($"refused: {P(_stand)} is outside your bounds ({bv}); pick a goal inside them or widen them (set_bounds, or the bounds argument)");
			if (Walker.At(b.Npc, _stand, _near > 0 ? 0 : 1, 1, _near > 0)) return Ok((_note != null ? _note + "; " : "") + "already at " + P(_stand));
			_bag0 = DigHoldAction.Snap(b); Trips++;
			return Plan(b, true);
		}

		/// <summary>(BREATH) Back from the air: the leg in hand is dropped and the way is planned again from where the body is, with a full breath.</summary>
		public override Point? HeadedTo => _stand;
		public override bool BackToFace => _sub is DigToAction;
		public override AgentActionResult Resume(AgentBody b)
		{
			try { _sub?.Cleanup(b); } catch (Exception) { }
			_sub = null; _walk = null; _walkStuck = false; _legIdle = 0; _airAsked = false;
			return Plan(b, false);
		}

		private AgentActionResult Plan(AgentBody b, bool probe)
		{
			if (++_plans > 40) return Fail(Stopped(b, _lastWhy ?? "the way was planned 40 times without arriving"));
			var n = b.Npc; var feet = b.FeetTile;
			_wf = new Wayfinder(_banWalk, _banAll) { NoClimb = _climbFails >= 2, NoBridge = _bridgeFails >= 2, WorkAversion = _capReplanned ? CapReplanAversion : 1.2f };
			if (!_wf.Begin(b, feet, _stand, true)) _wf = null;
			_probe = probe ? RoutePlanner.Get(n.NPC.Bottom, TileNav.BottomCentre(_stand.X, _stand.Y), n.AgentAbilities, 0, new List<long>()) : null;
			_planTicks = 0; _ph = Ph.Plan; b.Goal = null; b.Still = true;
			return null;
		}

		/// <summary>The walk the route planner found, in tiles along its waypoints; -1 when it has none that reaches the goal.</summary>
		private double ProbeTiles(AgentBody b)
		{
			if (_probe == null || _probe.State != global::Levy.Common.Movement.Route.S.Ready || _probe.Pts.Count == 0) return -1;
			double len = 0; Vector2 prev = b.Npc.NPC.Bottom;
			foreach (var p in _probe.Pts) { len += Vector2.Distance(prev, p); prev = p; }
			return len / 16.0;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			switch (_ph)
			{
				case Ph.Plan:
				{
					_planTicks++;
					if (_wf != null && _wf.Status == Wayfinder.St.Running) { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); _wf.Step(2000); PlanMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
					bool probeWait = _probe != null && _probe.State == global::Levy.Common.Movement.Route.S.Pending && _planTicks < 240;
					if ((_wf != null && _wf.Status == Wayfinder.St.Running) || probeWait) { Progress = "planning the way"; b.Goal = null; b.Still = true; return null; }
					b.Still = false;
					return Decide(b);
				}
				case Ph.WalkAll:
				{
					Progress = "walking, " + (int)(Vector2.Distance(b.Npc.NPC.Bottom, TileNav.BottomCentre(_stand.X, _stand.Y)) / 16) + " tiles to go";
					var r = _walk.Step(b);
					if (r == null) return null;
					if (r.Ok) return Done(b, r.Reason);
					_lastWhy = r.Reason;
					if (InReach(b)) return Done(b, "within " + _near + " tiles of " + P(_t) + " at " + P(b.FeetTile));   // a go_near that the walk cannot finish at its stand tile but that stands within reach of the target is done
					if (!CanWork(b) || (r.Reason.StartsWith("refused") && !r.Reason.StartsWith("refused: the planned route")) || r.Reason.StartsWith("stopped at your bounds") || _stuckBans >= 3) return Fail(Stopped(b, r.Reason));   // (a walk the path cap refuses is planned again with work)
					_walkStuck = true; _walk = null; b.Goal = null;
					return Plan(b, false);
				}
				default:
				{
					AgentActionResult r;
					if (_walk != null)
					{
						r = _walk.Step(b);
						Progress = $"walking to {P(_leg.To)} on the way to {P(_stand)}";
					}
					else
					{
						_sub.Age++;
						r = _sub.Tick(b);
						if (r == null && _sub.Age > _sub.MaxTicks) r = Fail(_sub.Name + " timed out" + (_sub.Progress != null ? " (" + _sub.Progress + ")" : ""));
						Progress = $"{LegWord(_leg)} on the way to {P(_stand)}" + (_sub.Progress != null ? ": " + _sub.Progress : "");
					}
					if (r == null)
					{
						// a leg that makes no headway (the body stays within a tile and nothing is mined) for eight seconds ends as failed: the way is planned again around it
						var fe = b.FeetTile; int mined = _sub is DigToAction dg ? dg.MinedCount : 0;
						if (Math.Abs(fe.X - _legMark.X) + Math.Abs(fe.Y - _legMark.Y) >= 2) { _legMark = fe; _legMined = mined; _legIdle = 0; }
						else if (++_legIdle > (mined != _legMined ? 900 : 480) && WatchOn) { r = Fail($"no headway for {_legIdle / 60} s while {LegWord(_leg)}"); IdleAborts++; }   // (mining without moving gets 15 s, then it is no headway either)
						if (r == null) return null;
					}
					return LegEnd(b, r);
				}
			}
		}
		private bool _airAsked;
		private Point _legMark; private int _legMined, _legIdle; public static long IdleAborts;
		public static long Hops => global::Levy.Content.NPCs.SoldierNPC.AgentHops;
		/// <summary>Lab switch: LEVY_TRAVELWATCH=0 lets a leg run on without headway (A/B).</summary>
		internal static readonly bool WatchOn = Environment.GetEnvironmentVariable("LEVY_TRAVELWATCH") != "0";
		/// <summary>Lab switch: LEVY_CAPREPLAN=0 refuses a trip whose cheapest plan is longer than the path cap (no plan again with work cheap).</summary>
		internal static readonly bool CapReplanOn = Environment.GetEnvironmentVariable("LEVY_CAPREPLAN") != "0";
		private const float CapReplanAversion = 0.3f; private bool _capReplanned;
		/// <summary>Lab switch: LEVY_CLIMB1=0 asks build_up for exactly the climb leg's rows (it then stops a row short, and a one-row leg does not rise).</summary>
		internal static readonly bool Climb1On = Environment.GetEnvironmentVariable("LEVY_CLIMB1") != "0";

		/// <summary>Lab switch: LEVY_LEGROPE=0 climbs a trip's climb leg with platforms or blocks first, rope last, whatever the bag holds.</summary>
		internal static readonly bool LegRopeOn = Environment.GetEnvironmentVariable("LEVY_LEGROPE") != "0";
		/// <summary>Ground to stand on where the climb ends, or beside it within two columns (the rope climb steps off onto it; with none the body would hang in the air).</summary>
		private static bool GroundAtTop(Point to) { for (int dx = -2; dx <= 2; dx++) if (TileNav.IsStandable(to.X + dx, to.Y)) return true; return false; }
		/// <summary>The rope's column (the body's centre column) and the body's columns are open for <paramref name="rows"/> rows over the head.</summary>
		private static bool ColumnOpen(AgentBody b, int rows)
		{
			var n = b.Npc.NPC; int lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1f) / 16f), head = (int)(n.position.Y / 16f);
			for (int y = head - 1; y >= head - rows; y--) for (int x = lx; x <= rx; x++) if (TileNav.IsSolid(x, y)) return false;
			return true;
		}
		/// <summary>A go_near stands within its reach of the target (the body is on its feet or swimming, in a tile within <c>reach</c> tiles of the target).</summary>
		private bool InReach(AgentBody b) => _near > 0 && Vector2.Distance(b.FeetTile.ToVector2(), _t.ToVector2()) <= _near + 0.5f;
		private static bool CanWork(AgentBody b) => AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick) >= 0 || Ropes.Count(b) > 0 || ClimbUpAction.HasPlatform(b, 0) || PillarUpAction.HasBlocks(b, 0);

		private AgentActionResult Decide(AgentBody b)
		{
			var wf = _wf; bool usable = wf != null && (wf.Status == Wayfinder.St.Found || wf.Status == Wayfinder.St.Partial) && wf.Legs.Count > 0;
			// (BREATH) no way to the goal from deep in a dive (what is left of the breath limits the plan): up for air first; the way is planned again with a full breath (Resume). Asked before every plan, it
			// took bodies off short dives they could finish and planned them from the water's top (squad-074, OBSERVED on the bench)
			if (!_airAsked && (wf == null || wf.Status != Wayfinder.St.Found) && BreathGuard.AskAirBeforePlan(b)) { _airAsked = true; b.Goal = null; b.Still = true; Progress = "up for air before the way is planned"; return null; }
			bool work = usable && wf.Legs.Any(l => l.Kind != Wayfinder.EWalk);
			if (wf == null || wf.Status == Wayfinder.St.Failed) LabLog("plan failed: " + (wf == null ? "no window" : wf.Debug()));
			LastPlan = wf == null ? "no plan" : $"{wf.Status} cost {wf.Cost:0} nodes {wf.Expanded}: {wf.Describe()}";
			if (_walkStuck && usable && !work && _stuckBans < 3)
			{
				// the walk could not get past this spot though the plan walks it: close the plan's next steps to walking and plan again (a dig, a climb or another way round)
				_stuckBans++; int k = 0;
				foreach (var (p, kd) in wf.Path) { _banWalk.Add(Wayfinder.Key(p.X, p.Y)); if (++k >= 4) break; }
				return Plan(b, false);
			}
			double walk = ProbeTiles(b);
			var bnd = Bounds.For(b) ?? Bounds.None;
			double straight = Vector2.Distance(b.Npc.NPC.Bottom, TileNav.BottomCentre(_stand.X, _stand.Y)) / 16.0;
			double capBase = Walker.CapBase(b.Npc.NPC.Bottom, _stand, straight, out string capWords);
			bool walkFits = walk >= 0 && walk <= bnd.PathCap(capBase);
			if (!work || (!_walkStuck && walkFits && walk <= wf.Cost * 1.15 + 6))
			{
				if (_walkStuck && !work) return Fail(Stopped(b, _lastWhy ?? "the walk stopped and no other way was found"));
				Walked++; _walk = new Walker(_stand, _near > 0 ? 0 : 1, 1) { AnyInTile = _near > 0 }; _ph = Ph.WalkAll; LabLog($"walk from ({b.FeetTile.X},{b.FeetTile.Y}) to {P(_stand)}: route {walk:0} tiles, plan {(wf == null ? "none" : wf.Status + " cost " + wf.Cost.ToString("0") + (work ? " with work" : ""))}"); return null;
			}
			if (wf.PathTiles > bnd.PathCap(capBase))
			{
				// (agent) the cheapest way is a walk round longer than the path cap: the way is planned again with work cheap, so a dig or a climb straight at the goal wins, as a player digs through rather than go round
				// (seg2-044: 87 tiles round for a goal 6 tiles off, refused; LEVY_CAPREPLAN)
				if (CapReplanOn && !_capReplanned && CanWork(b)) { _capReplanned = true; SwitchHits.Hit("CAPREPLAN"); LabLog($"plan over the path cap ({wf.PathTiles:0} tiles, cap {bnd.PathCap(capBase):0}): planned again with work cheap"); return Plan(b, false); }
				return Fail($"refused: the route to {P(_stand)} is {wf.PathTiles:0} tiles long for a goal {straight:0} tiles away (cap {bnd.PathCap(capBase):0} = {bnd.RatioOrDefault:0.#} x {capWords} + {bnd.SlackOrDefault} tiles); take the goal in stages, or raise max_path_ratio / path_slack (set_bounds, or the bounds argument)");
			}
			if (_digLegs + _climbLegs + _bridgeLegs == 0) WorkTrips++;
			_walkStuck = false;
			_legs.Clear(); _legs.AddRange(wf.Legs); _li = 0;
			PlanLog.Add($"t{Main.GameUpdateCount} at ({b.FeetTile.X},{b.FeetTile.Y}): {wf.Describe()}"); if (PlanLog.Count > 40) PlanLog.RemoveAt(0);
			LabLog($"plan at ({b.FeetTile.X},{b.FeetTile.Y}) to {P(_stand)}: {wf.Status} cost {wf.Cost:0}: {wf.Describe()}");
			return NextLeg(b);
		}

		private readonly List<Wayfinder.Leg> _legs = new(); private int _li;
		/// <summary>The last plans made (lab): where the body was and the legs.</summary>
		public static readonly List<string> PlanLog = new();
		/// <summary>The plan's next leg; a walk leg the body already stands at is passed over.</summary>
		private AgentActionResult NextLeg(AgentBody b)
		{
			while (_li < _legs.Count && _legs[_li].Kind == Wayfinder.EWalk && _li < _legs.Count - 1 && (ClimbFootAt(_li) ? Walker.At(b.Npc, _legs[_li].To, 0, 1, true) : Walker.At(b.Npc, _legs[_li].To, 1, 1))) _li++;
			if (_li >= _legs.Count) return Plan(b, true);
			return StartLeg(b, _legs[_li++]);
		}

		/// <summary>The lab's server log gets every plan and failed leg of a trip (LEVY_AGENTLINK_LAB only).</summary>
		private static void LabLog(string line) { if (!AgentLinkLab.On) return; try { Terraria.ModLoader.ModContent.GetInstance<AgentMoveLab>().Mod.Logger.Info("[Travel] " + (line.Length > 400 ? line.Substring(0, 400) : line)); } catch (Exception) { } }
		private static string LegWord(Wayfinder.Leg l) => l.Kind switch { Wayfinder.EDig => $"digging to {P(l.To)}", Wayfinder.EClimb => $"climbing {l.Rows} tiles", Wayfinder.EBridge => $"bridging to {P(l.To)}", _ => $"walking to {P(l.To)}" };

		/// <summary>Lab switch, off by default: LEVY_CLIMBALIGN=1 makes the walk to a climb's foot end on the climb's own column. It fixed sq1-087 but lost real04-surface (a climb looped stepping east) and
		/// died in real02-cavern in the move lab, where WAYCANKILL alone fixes sq1-087 (combatleash).</summary>
		internal static readonly bool ClimbAlignOn = Environment.GetEnvironmentVariable("LEVY_CLIMBALIGN") == "1";
		/// <summary>(agent) The walk leg at index <paramref name="i"/> ends at the foot of the climb that follows it: it ends on the climb's own column. A walk that stopped a column short rose there instead, under a block the plan had
		/// gone round, and the trip gave up climbing (sq1-087: build_up at (3674,445) and (3676,445) under grass a tree stands on; the plan's column was clear; LEVY_CLIMBALIGN).</summary>
		private bool ClimbFootAt(int i) => ClimbAlignOn && i + 1 < _legs.Count && _legs[i + 1].Kind == Wayfinder.EClimb && _legs[i + 1].To.X == _legs[i].To.X && Hit("CLIMBALIGN");
		private bool ClimbFoot(Wayfinder.Leg leg) => ClimbAlignOn && _li < _legs.Count && _legs[_li].Kind == Wayfinder.EClimb && _legs[_li].To.X == leg.To.X && Hit("CLIMBALIGN");
		private static bool Hit(string sw) { SwitchHits.Hit(sw); return true; }

		private AgentActionResult StartLeg(AgentBody b, Wayfinder.Leg leg)
		{
			_leg = leg; _ph = Ph.Leg; _walk = null; _sub = null; LegsRun++; _legFeet = b.FeetTile; _legMark = _legFeet; _legMined = 0; _legIdle = 0;
			switch (leg.Kind)
			{
				case Wayfinder.EWalk: _walk = ClimbFoot(leg) ? new Walker(leg.To, 0, 1) { AnyInTile = true } : new Walker(leg.To, 1, 1); return null;
				case Wayfinder.EDig: _sub = new DigToAction(new Point(leg.To.X + leg.Dx, leg.To.Y + leg.Dy), true); _digLegs++; break;   // one step past the leg's end: a dig counts itself arrived a tile short of its goal
				case Wayfinder.EClimb:
					_climbLegs++;
					// the method the plan counted on (Wayfinder.ClimbPlan): platforms (made by hand from Wood in the bag when there are none), blocks, or rope; the body ends standing on what it built (the plan steps or jumps off the top); rope alone hangs it on the rope, and the plan steps off it at the top
					Wayfinder.ClimbPlan(b, out var cm, _wf?.WoodOk ?? true);
					if (cm == Wayfinder.ClimbMethod.Platform && !ClimbUpAction.HasPlatform(b, 0))
					{
						int wood = global::Levy.Common.Agents.Scripts.Climber.WoodCount(b);
						bool crafted = false;
						try
						{
							var types = RecipeBook.Resolve("Wood Platform", out _); var idx = types == null ? null : RecipeBook.Find(types, false); var es = idx == null || idx.Count == 0 ? null : RecipeBook.Evaluate(b, idx, out _);
							var okr = es?.FirstOrDefault(e => e.Craftable);
							// the craft runs inside this action (CraftAction.Start is immediate); the body's own craft call would replace the trip
							if (okr != null) { var cr = new CraftAction(okr.Index, Math.Max(1, Math.Min(wood, (leg.Rows + 2) / 2 + 1))).Start(b); crafted = cr != null && cr.Ok; }
						}
						catch (Exception) { }
						if (!crafted) cm = PillarUpAction.HasBlocks(b, 0) ? Wayfinder.ClimbMethod.Block : Wayfinder.ClimbMethod.Rope;
					}
					// (agent) rope in the bag for the whole climb and the column open over it: the rope is hung and climbed, the quickest climb a player has (seven rows a second against three to five
					// for platforms or blocks; LEVY_LEGROPE)
					if (LegRopeOn && RopeUpAction.RopePaceOn && leg.Rows >= 4 && Ropes.Count(b) >= leg.Rows + 2 && ColumnOpen(b, leg.Rows + 1) && GroundAtTop(leg.To)) { cm = Wayfinder.ClimbMethod.Rope; SwitchHits.Hit("LEGROPE"); }
					// (build_up ends once the feet are within a row of its goal: asked for the leg's rows it rises one short, and a one-row leg does not rise at all; it is asked for a row more, LEVY_CLIMB1)
					int buRows = leg.Rows + (Climb1On ? 1 : 0);
					if (Climb1On && cm == Wayfinder.ClimbMethod.Platform && ClimbUpAction.HasPlatform(b, 0)) SwitchHits.Hit("CLIMB1");
					if (cm == Wayfinder.ClimbMethod.Platform && ClimbUpAction.HasPlatform(b, 0)) _sub = new BuildUpAction(buRows, 0);
					else if (cm == Wayfinder.ClimbMethod.Block && PillarUpAction.HasBlocks(b, 0)) _sub = new PillarUpAction(leg.Rows, 0);
					else if (cm == Wayfinder.ClimbMethod.Rope) _sub = new ClimbUpAction(leg.Rows, 0);
					else if (ClimbUpAction.HasPlatform(b, 0)) _sub = new BuildUpAction(buRows, 0);
					else if (PillarUpAction.HasBlocks(b, 0)) _sub = new PillarUpAction(leg.Rows, 0);
					else _sub = new ClimbUpAction(leg.Rows, 0);
					break;
				default:
				{
					_bridgeLegs++; int type = 0;
					for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length; i++) { var it = b.Bag[i]; if (it != null && !it.IsAir && it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]) { type = it.type; break; } }
					if (type == 0) { int s = PillarUpAction.BlockSlot(b, 0); if (s >= 0) type = b.Bag[s].type; }
					_sub = new BridgeAction(leg.To, type);
					break;
				}
			}
			_sub.Age = 0;
			var r = _sub.Start(b);
			if (r == null) return null;
			return LegEnd(b, r);
		}

		private AgentActionResult LegEnd(AgentBody b, AgentActionResult r)
		{
			if (_sub != null) { if (_sub is DigToAction d) _mined += d.MinedCount; try { _sub.Cleanup(b); } catch (Exception) { } }
			b.Goal = null; b.Still = false; b.Steer = false; b.Kinematic = null; b.KeyDropMode = 0; b.JumpHeld = false; b.HeldJump = false;
			var leg = _leg; bool wasWalk = _walk != null; bool idle = _sub is DigToAction dd && dd.MinedCount == 0 && b.FeetTile == _legFeet; _sub = null; _walk = null;
			if (r.Ok && idle) r = Fail($"the dig toward {P(leg.To)} mined nothing and the body did not move");
			if (r.Ok && leg.Kind == Wayfinder.EClimb && b.FeetTile.Y >= _legFeet.Y) r = Fail($"the climb at ({_legFeet.X},{_legFeet.Y}) did not raise the body: {r.Reason}");   // (a build-up that ends at once without rising looped the plan 40 times: squad-068)
			if (r.Ok)
			{
				if (leg.Kind == Wayfinder.EClimb) _climbed += leg.Rows;
				if (leg.Kind == Wayfinder.EBridge) _bridged += leg.Rows;
				_fails = 0;
				if (Walker.At(b.Npc, _stand, _near > 0 ? 0 : 1, 1, _near > 0)) return Done(b, "arrived at " + P(_stand));
				if (leg.Kind == Wayfinder.EWalk && _li < _legs.Count) return NextLeg(b);   // a walk to where the work starts: the work follows at once
				return Plan(b, leg.Kind != Wayfinder.EWalk);
			}
			LegFails++; _lastWhy = r.Reason; LabLog($"leg failed at ({b.FeetTile.X},{b.FeetTile.Y}): {LegWord(leg)}: {r.Reason}");
			bool capRefusal = wasWalk && r.Reason.StartsWith("refused: the planned route");   // a walk leg whose route on foot is a long way round: a failed walk, planned again (with work) from here
			if ((r.Reason.StartsWith("refused") && !capRefusal) || r.Reason.Contains("your bounds") || ++_fails >= 4) return Fail(Stopped(b, r.Reason));
			if (wasWalk) { _walkStuck = true; _banWalk.Add(Wayfinder.Key(leg.To.X, leg.To.Y)); return Plan(b, false); }   // the walk to there failed: not planned on foot again
			_banAll.Add(Wayfinder.Key(leg.To.X, leg.To.Y));   // a dig, climb or bridge that failed here is not planned again the same way
			if (leg.Kind == Wayfinder.EClimb) _climbFails++; if (leg.Kind == Wayfinder.EBridge) _bridgeFails++;   // two failed climbs (or bridges) and the rest of the trip goes without them: dig or walk
			return Plan(b, false);
		}

		/// <summary>What the trip did: "dug 14 blocks, climbed 9 tiles, bridged 4 tiles (bag: +14 Dirt Block, -9 Rope)".</summary>
		private string WorkText(AgentBody b)
		{
			var parts = new List<string>();
			if (_mined > 0) parts.Add($"dug {_mined} block{(_mined == 1 ? "" : "s")}");
			if (_climbed > 0) parts.Add($"built up {_climbed} tile{(_climbed == 1 ? "" : "s")}");
			if (_bridged > 0) parts.Add($"bridged {_bridged} tile{(_bridged == 1 ? "" : "s")}");
			if (parts.Count == 0 && _digLegs + _climbLegs + _bridgeLegs == 0) return "";
			string bag = DigHoldAction.BagChange(b, _bag0, out _);
			return "; on the way it " + (parts.Count > 0 ? string.Join(", ", parts) : "worked at the way") + (bag.Length > 0 ? " (bag: " + bag + ")" : "");
		}

		private AgentActionResult Done(AgentBody b, string reason) => Ok(reason + WorkText(b) + (_note != null ? " (" + _note + ")" : ""));
		private string Stopped(AgentBody b, string why) { var f = b.FeetTile; string w = WorkText(b); return why + (w.Length > 0 ? $" (at ({f.X},{f.Y}){w})" : ""); }

		public override void Cleanup(AgentBody b) { try { _sub?.Cleanup(b); } catch (Exception) { } }
	}
}
