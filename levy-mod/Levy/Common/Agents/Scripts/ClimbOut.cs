using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// Climbing up out of a hole or off a cliff face the way a player does, from what the bag holds, with the body's own actions (nothing is teleported or handed over):
	///  0. rope in the bag is hung and climbed first (body_build_up does it when there is rope; platforms take over where rope cannot hang);
	///  1. platforms in the bag (or crafted by hand from Wood in the bag: 1 Wood makes 2) carry the body up with build_up, a few tiles a platform;
	///  2. when the platforms run out, or a build_up cannot go on, a staircase is dug toward the surface with the best pickaxe (dig_to, a side step a tile up);
	///  3. with no platforms, no Wood and no pickaxe it stops and says what is missing.
	/// One <see cref="Climber"/> is stepped once a tick by the script that owns it (climb_out, go_to, return_home).
	/// </summary>
	internal sealed class Climber
	{
		public enum R { Running, Done, Failed }
		private readonly ScriptRun _o;
		public string Why = "", Status = "";
		private int _goalY, _dir = 1, _stall, _lastY, _buildFails, _cycles, _startY, _craftedPlatforms, _builds, _digs, _crafts;
		private int _busyY = int.MaxValue, _busyTicks; private bool _issued, _lastWasBuild, _noBuild, _ropeTried;
		/// <summary>Lab switch: LEVY_CLIMBWATCH=0 lets a rope or platform climb run on without headway (A/B).</summary>
		internal static readonly bool ClimbWatchOn = Environment.GetEnvironmentVariable("LEVY_CLIMBWATCH") != "0"; private int _markX = int.MinValue, _markY;
		private string _last = "";
		public Climber(ScriptRun owner) { _o = owner; }

		public int GoalY => _goalY;
		public void Begin(IAgentBody body, int goalY)
		{
			_goalY = goalY; _startY = body.FeetTile.Y; _lastY = _startY; _dir = body.FeetTile.X < Main.maxTilesX / 2 ? 1 : -1;
		}

		/// <summary>"climbed 12 of 30 tiles (2 platform builds, 1 stair digs, 6 platforms crafted)".</summary>
		public string Describe(IAgentBody body) => $"{Math.Max(0, _startY - body.FeetTile.Y)} of {Math.Max(1, _startY - _goalY)} tiles up to y={_goalY}; {_builds} rope or platform climbs, {_digs} stair digs, {_craftedPlatforms} platforms crafted from Wood" + (_last.Length > 0 ? "; last: " + Trim(_last) : "");
		private static string Trim(string s) => s.Length > 140 ? s.Substring(0, 140) : s;

		public static bool IsPlatform(Item i) => i != null && !i.IsAir && i.createTile >= 0 && TileID.Sets.Platforms[i.createTile];
		public static int Platforms(IAgentBody b) { int n = 0; if (b.Bag != null) for (int k = 0; k < AgentInventory.CursorSlot && k < b.Bag.Length; k++) if (IsPlatform(b.Bag[k])) n += b.Bag[k].stack; return n; }
		/// <summary>Wood in the bag that Wood Platform takes (the recipe's own "Wood" group, so Boreal and Palm Wood count).</summary>
		public static int WoodCount(IAgentBody b)
		{
			int n = 0; if (b.Bag == null) return 0;
			RecipeGroup g = null; try { if (RecipeGroup.recipeGroupIDs.TryGetValue("Wood", out int id)) g = RecipeGroup.recipeGroups[id]; } catch (Exception) { }
			for (int k = 0; k < AgentInventory.CursorSlot && k < b.Bag.Length; k++) { var i = b.Bag[k]; if (i == null || i.IsAir) continue; if (i.type == ItemID.Wood || (g != null && g.ContainsItem(i.type))) n += i.stack; }
			return n;
		}

		/// <summary>The row to stand on to be out of the ground around x: the middle of the surface rows 12 tiles either side (not the floor of a shaft the body is in).</summary>
		public static int SurfaceRow(int x)
		{
			var ys = new List<int>();
			for (int dx = -12; dx <= 12; dx += 3) ys.Add(BodyScript.SurfaceAt(x + dx));
			ys.Sort(); return ys[ys.Count / 2];
		}

		public R Step(IAgentBody body)
		{
			var ab = body as AgentBody;
			if (ab == null) { Why = "this body cannot climb"; return R.Failed; }
			// a stair dig or a platform climb that is moving the body is progress even before the row changes: the script's no-progress clock restarts whenever the body is 3 tiles from where it last counted
			{ var pf = body.FeetTile; if (_markX == int.MinValue || Math.Abs(pf.X - _markX) + Math.Abs(pf.Y - _markY) >= 3) { _markX = pf.X; _markY = pf.Y; _o.NoteProgress(); } }
			if (body.IsBusy)
			{
				// a rope or platform climb whose body has not risen to a new row for eight seconds is not working here (a rope with nothing to hang from, a shaft too narrow for the platforms): it is cancelled and the stairs are dug instead
				if (_issued && _lastWasBuild && ClimbWatchOn)
				{
					int fy = body.FeetTile.Y;
					if (fy < _busyY) { _busyY = fy; _busyTicks = 0; }
					else if (++_busyTicks > 480) { _busyTicks = 0; _noBuild = true; _last = "the climb made no headway for 8 s"; body.Cancel(); }
				}
				return R.Running;
			}
			Point f = body.FeetTile;
			if (f.Y <= _goalY + 1) { Status = "climbed " + Describe(body); return R.Done; }
			if (_issued)
			{
				_issued = false; var lr = body.LastResult;
				if (f.Y < _lastY - 1) { _stall = 0; _o.NoteProgress(); } else _stall++;
				if (lr != null && !lr.Ok)
				{
					_last = lr.Reason;
					if (_lastWasBuild) { if (f.Y >= _lastY - 1 && ++_buildFails >= 2) _noBuild = true; } else _dir = -_dir; // a dig that stopped: try the other side
				}
				else if (lr != null) _last = lr.Reason;
			}
			if (_stall >= 5) { Why = $"no headway after {_cycles} tries ({Describe(body)})"; return R.Failed; }
			int need = f.Y - _goalY;
			int plat = Platforms(body), wood = WoodCount(body), rope = Ropes.Count(body);
			int want = Math.Clamp(need / 3 + 3, 4, 40);
			if (!_noBuild && rope == 0 && plat < want && wood > 0)
			{
				int crafts = Math.Min(wood, (want - plat + 1) / 2);
				var cr = RecipeBook.CraftItem(ab, "Wood Platform", crafts);
				if (cr.Ok) { _craftedPlatforms += crafts * 2; _crafts++; plat = Platforms(body); _o.NoteProgress(); } else _last = cr.Reason;
			}
			_lastY = f.Y; _cycles++;
			// a rope or vine that already hangs at the body (the shaft's own rope): a player climbs it before building anything
			if (!_ropeTried && ab.Npc != null && ClimbRopeAction.Touches(ab.Npc.NPC))
			{
				_ropeTried = true; _issued = true; _lastWasBuild = true; _builds++; _busyY = int.MaxValue; _busyTicks = 0;
				if (_o.DoAction($"climb the rope that hangs here ({need} tiles up)", () => ab.ClimbRope(-need))) return R.Running;
				_issued = false;
			}
			if (!_noBuild && (plat > 0 || rope > 0))
			{
				_issued = true; _lastWasBuild = true; _builds++; _busyY = int.MaxValue; _busyTicks = 0;
				if (_o.DoAction(rope > 0 ? $"climb {need} tiles with rope" : $"build up {need} tiles with platforms", () => ab.BuildUp(need))) return R.Running;
				_issued = false; _noBuild = true; _last = body.LastResult?.Reason ?? _last;
			}
			int pick = AgentWorld.BestTool(body.Bag, AgentWorld.ToolKind.Pick);
			if (pick < 0)
			{
				int needP = Math.Max(1, need / 3 + 1), needWood = Math.Max(1, (needP + 1) / 2);
				Why = plat == 0 && wood == 0 ? $"cannot climb {need} tiles: no rope, no platforms, no Wood and no pickaxe in the bag; need {needWood} Wood (for {needWood * 2} platforms) or a pickaxe" + (_last.Length > 0 ? "; last: " + Trim(_last) : "")
					: $"cannot climb {need} tiles: no pickaxe to dig stairs, and the platforms ({plat}) are used up; need {Math.Max(0, needWood - wood)} more Wood for platforms or a pickaxe" + (_last.Length > 0 ? "; last: " + Trim(_last) : "");
				return R.Failed;
			}
			int step = Math.Min(need, 16);
			int gx = Math.Clamp(f.X + _dir * step, 20, Main.maxTilesX - 20), gy = f.Y - step;
			_issued = true; _lastWasBuild = false; _digs++;
			if (_o.DoAction($"dig stairs up toward ({gx},{gy})", () => ab.DigToLit(new Point(gx, gy)))) return R.Running;
			_issued = false; _dir = -_dir; _last = body.LastResult?.Reason ?? "dig refused";
			if (++_stall >= 5) { Why = $"cannot climb: {Trim(_last)} ({Describe(body)})"; return R.Failed; }
			return R.Running;
		}
	}

	/// <summary>
	/// climb_out(y?): gets the body up out of a hole, shaft or cave to the surface (or to the tile row y when given): platforms from the bag (made from Wood in the bag when needed), then stairs dug with the pickaxe.
	/// It says what is missing when it cannot (Wood for platforms, a pickaxe). return_home and go_to use the same climb when the way is more than a jump up.
	/// </summary>
	public sealed class ClimbOutScript : ScriptRun
	{
		private readonly Climber _c; private int _goalY; private bool _begun;
		public ClimbOutScript() { _c = new Climber(this); }
		public override bool Travelling => true;
		public override void Begin()
		{
			var b = A.Body; if (b == null) return;
			var f = b.FeetTile;
			_goalY = Args["y"] != null && Args["y"].Type != JTokenType.Null ? (int)Args["y"] : Climber.SurfaceRow(f.X);
		}
		public override string Step(IAgentBody body)
		{
			if (!_begun) { _begun = true; if (body.FeetTile.Y <= _goalY + 1) return $"already at the surface (y={body.FeetTile.Y}, surface {_goalY})"; _c.Begin(body, _goalY); Note = $"climbing to y={_goalY}"; }
			switch (_c.Step(body))
			{
				case Climber.R.Done: return _c.Status;
				case Climber.R.Failed: Finish("stuck", _c.Why); return null;
			}
			Note = _c.Describe(body);
			return null;
		}
		public override string Progress() => _begun ? _c.Describe(A.Body) : $"to climb to y={_goalY}";
	}
}
