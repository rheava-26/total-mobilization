using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Agents;
using Levy.Common.Agents.Body;
using Levy.Common.Movement;

namespace Levy.Common.Work
{
	/// <summary>
	/// Executes a <see cref="TunnelPlan"/>: walks to its start (a cell the worker can already reach), then for each step mines the blocks that stand in the way (a real <see cref="MineAction"/> each: real swings, real
	/// drops, the pickaxe's real power) and walks into the cell. Stretches that need no digging are walked in one go through the levy's route planner. It only ever digs inside the claim; at the claim's edge it stops.
	/// </summary>
	internal sealed class TunnelAction : AgentAction
	{
		private readonly TunnelPlan _p; private readonly Claim _claim;
		private int _i = -1; private Walker _walk; private MineAction _mine; private readonly Queue<Point> _todo = new();
		public int Mined; private Point? _after;
		public TunnelAction(TunnelPlan p, Claim c) { _p = p; _claim = c; }
		public override string Name => "work_tunnel";
		public override int MaxTicks => 60 * 400;

		private static bool Blocks(int x, int y) { if (!TileNav.InBounds(x, y)) return false; Tile t = Main.tile[x, y]; return t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]; }

		public override AgentActionResult Start(AgentBody b)
		{
			if (_p.Steps.Count == 0) return AgentActionResult.Fail("nothing to dig");
			var st = _p.Start;
			if (!Walker.At(b.Npc, st, 1, 1)) _walk = new Walker(st, 1, 1);
			return null;
		}

		private bool NeedsClear(TunnelStep s) { foreach (var t in s.Clear) if (Blocks(t.X, t.Y)) return true; return false; }

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_mine != null)
			{
				_mine.Age++;
				var r = _mine.Tick(b);
				if (r == null) { Progress = "digging: " + _mine.Progress; return null; }
				_mine = null;
				if (!r.Ok) return Fail("dig stopped: " + r.Reason);
				Mined++;
			}
			if (_walk != null)
			{
				Progress = "walking";
				var w = _walk.Step(b);
				if (w == null && _walk.Ticks < 600) return null;
				_walk = null; b.Goal = null;
				if (w != null && !w.Ok) return Fail("can't walk on: " + w.Reason);
			}
			while (_todo.Count > 0)
			{
				Point p = _todo.Dequeue();
				if (!Blocks(p.X, p.Y)) continue;
				if (!_claim.Contains(p.X, p.Y)) return Fail("the claim's edge is in the way");
				if (TileNav.HasLava(p.X, p.Y) || TileNav.HasLava(p.X, p.Y - 1)) return Fail("lava next to the dig");
				_mine = new MineAction(p, false);
				var r = _mine.Start(b);
				if (r == null) return null;
				_mine = null;
				if (!r.Ok) return Fail("dig stopped: " + r.Reason);
				Mined++;
			}
			if (_after.HasValue)
			{
				Point a = _after.Value; _after = null;
				if (!TileNav.IsStandable(a.X, a.Y) && !TileNav.NearestStandable(a.X, a.Y, 2, out a)) a = _p.Steps[_i].Cell;
				_walk = new Walker(a, 0, 1);
				return null;
			}
			// next step
			_i++;
			if (_i >= _p.Steps.Count) return Ok($"tunnel done, {Mined} blocks mined");
			var s = _p.Steps[_i];
			if (NeedsClear(s))
			{
				// top first, so nothing falls into the hole being cleared
				foreach (var t in s.Clear) _todo.Enqueue(t);
				_after = s.Cell;
				return null; // the loop above mines them on the next tick; then the walk below
			}
			// a run of open cells: walk to the end of it in one go
			int j = _i;
			while (j + 1 < _p.Steps.Count && !NeedsClear(_p.Steps[j + 1])) j++;
			_i = j;
			Point cell = _p.Steps[j].Cell;
			if (!TileNav.IsStandable(cell.X, cell.Y) && !TileNav.NearestStandable(cell.X, cell.Y, 2, out cell)) cell = _p.Steps[j].Cell;
			_walk = new Walker(cell, 0, 1);
			return null;
		}

		/// <summary>After the dig of a step the body walks into its cell: queue the walk when the todo list empties on a step that had blocks.</summary>
		public override void Cleanup(AgentBody b) { }
	}
}
