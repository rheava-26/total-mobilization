using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Body
{
	public sealed partial class AgentBody
	{
		[AgentDoc("Mine a whole vein: the connected blocks of the same ore or gem as the one at the tile (up to max, default 40), one after another with the real pickaxe swings, walking within reach as needed, then walk over the drops to collect them. The result says how many were mined and how much of it the bag holds now. Blocks that cannot be reached are named and skipped.")]
		public AgentActionResult MineVein([AgentParam("any block of the vein [x, y]")] Point tile, [AgentParam("most blocks to mine, 1 to 80 (default 40)")] int max = 40) => Begin(new MineVeinAction(tile, max, true));
	}

	/// <summary>
	/// A vein as the OreExcavator mod mines one with a held key: every block of the same ore touching the first (sides and corners), mined one by one by the body's own mining (<see cref="MineAction"/>: reach, swings, pick power,
	/// drops), nearest first. Standalone it walks as needed and sweeps up the drops; inside a dig (<paramref name="walk"/> false) it takes only what the body can reach where it stands.
	/// </summary>
	internal sealed class MineVeinAction : AgentAction
	{
		private readonly Point _t; private readonly int _max; private readonly bool _walk;
		private int _type, _bagBefore, _mined, _skipped, _vein, _retryAt = -1; private string _what = "ore";
		private readonly List<Point> _todo = new(), _all = new(), _unreachable = new();
		private readonly List<string> _whys = new(); private MineAction _child; private Point _childAt; private Walker _sweep; private int _sweepN; private readonly List<Point> _mineLog = new();
		public static long VeinsMined, BlocksMined;
		public MineVeinAction(Point t, int max, bool walk) { _t = t; _max = max; _walk = walk; }
		public override string Name => "mine_vein";
		public override int MaxTicks => 60 * 60 * 4;
		public int Mined => _mined;
		public string WhatMined => _what;

		public static bool IsVeinTile(Tile t)
		{
			if (!t.HasTile) return false;
			ushort ty = t.TileType;
			return TileID.Sets.Ore[ty] || ty == TileID.Amethyst || ty == TileID.Topaz || ty == TileID.Sapphire || ty == TileID.Emerald || ty == TileID.Ruby || ty == TileID.Diamond;
		}

		/// <summary>The blocks of the vein through a tile (same type, 8 neighbours), nearest the body first, at most <paramref name="max"/>.</summary>
		public static List<Point> Gather(Point from, Vector2 body, int max, out int total)
		{
			var seen = new HashSet<Point> { from }; var q = new Queue<Point>(); q.Enqueue(from); var list = new List<Point>();
			ushort type = Main.tile[from.X, from.Y].TileType;
			while (q.Count > 0 && seen.Count < 2000)
			{
				var p = q.Dequeue(); list.Add(p);
				for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
				{
					if (dx == 0 && dy == 0) continue;
					var o = new Point(p.X + dx, p.Y + dy);
					if (!TileNav.InBounds(o.X, o.Y) || seen.Contains(o)) continue;
					Tile t = Main.tile[o.X, o.Y];
					if (t.HasTile && t.TileType == type) { seen.Add(o); q.Enqueue(o); }
				}
			}
			total = list.Count;
			list.Sort((a, c) => Vector2.DistanceSquared(new Vector2(a.X * 16 + 8, a.Y * 16 + 8), body).CompareTo(Vector2.DistanceSquared(new Vector2(c.X * 16 + 8, c.Y * 16 + 8), body)));
			if (list.Count > max) list.RemoveRange(max, list.Count - max);
			return list;
		}

		private int Held(AgentBody b) { int n = 0; for (int i = 0; i < AgentInventory.CursorSlot; i++) { var it = b.Bag[i]; if (it != null && !it.IsAir && it.createTile == _type) n += it.stack; } return n; }

		public override AgentActionResult Start(AgentBody b)
		{
			if (!TileNav.InBounds(_t.X, _t.Y)) return Fail("the tile is outside the world");
			if (_max < 1 || _max > 80) return Fail("max must be 1 to 80");
			Tile t = Main.tile[_t.X, _t.Y];
			if (!t.HasTile) return Fail($"nothing to mine at {P(_t)}: {AgentWorld.TileName(_t.X, _t.Y)}");
			if (!IsVeinTile(t)) return Fail($"{AgentWorld.TileName(_t.X, _t.Y)} at {P(_t)} is not an ore or gem; a vein is the connected blocks of one ore (use mine for a single block)");
			if (AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick) < 0) return Fail("a vein needs a pickaxe or drill in the bag");
			_type = t.TileType; _what = AgentWorld.TileName(_t.X, _t.Y);
			_todo.AddRange(Gather(_t, b.Npc.NPC.Center, _max, out _vein)); _all.AddRange(_todo);
			_bagBefore = Held(b);
			return null;
		}

		private AgentActionResult Finish(AgentBody b, string why = null)
		{
			VeinsMined++; BlocksMined += _mined;
			int now = Held(b);
			string bag = _walk ? $"; the bag holds {now} ({(now - _bagBefore >= 0 ? "+" : "")}{now - _bagBefore} since the start)" : "";
			string skip = _unreachable.Count > 0 ? $"; {_unreachable.Count} could not be reached ({string.Join(", ", _unreachable.Take(4).Select(p => P(p)))}; {(_whys.Count > 0 ? _whys[0] : "")})" : "";
			string more = _vein > _max ? $"; the vein has {_vein} blocks, stopped at the limit of {_max}" : "";
			string drops = "";
			if (_mined > 0 && _walk && now - _bagBefore > 0 && now - _bagBefore < _mined)
			{
				var lie = new List<string>(); int onGround2 = 0;
				for (int i = 0; i < Main.maxItems; i++) { Item it = Main.item[i]; if (it.active && !it.IsAir && it.createTile == _type) { onGround2 += it.stack; if (lie.Count < 3) lie.Add($"({(int)(it.Center.X / 16f)},{(int)(it.Center.Y / 16f)})"); } }
				drops = $"; NOTE: {_mined} blocks broke but the bag gained {now - _bagBefore}" + (onGround2 > 0 ? $"; {onGround2} item(s) still lie on the ground, at {string.Join(", ", lie)} (walk over them)" : "; the rest is not on the ground near the vein either");
			}
			if (_mined > 0 && _walk && now - _bagBefore <= 0)
			{
				int onGround = 0; for (int i = 0; i < Main.maxItems; i++) { Item it = Main.item[i]; if (it.active && !it.IsAir && it.createTile == _type) onGround += it.stack; }
				drops = onGround > 0 ? $"; NOTE: none of it reached the bag: {onGround} {_what} item(s) lie on the ground near the vein (walk over them to pick them up)" : $"; NOTE: {_mined} blocks broke but no {_what} item is in the bag or on the ground near it (the block's drop is a different item: look at the bag, or the tile drops something else here)";
			}
			string text = $"mined {_mined} of {_vein} {_what} in the vein at {P(_t)}{more}{skip}{bag}{drops}" + (why != null ? "; " + why : "");
			return _mined > 0 ? Ok(text) : Fail(text);
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			var n = b.Npc.NPC;
			if (_child != null)
			{
				_child.Age++;
				var r = _child.Tick(b);
				if (r == null && _child.Age > _child.MaxTicks) r = Fail("timed out");
				if (r == null) { Progress = $"mining {_what}: {_mined} of {_all.Count} done"; return null; }
				_child = null;
				if (r.Ok || !Main.tile[_childAt.X, _childAt.Y].HasTile) { _mined++; _mineLog.Add(_childAt); }
				else { _skipped++; _unreachable.Add(_childAt); if (_whys.Count < 3) _whys.Add(r.Reason); }
			}
			if (_sweep != null)
			{
				var r = _sweep.Step(b);
				if (r == null) { Progress = "collecting the drops"; return null; }
				_sweep = null; b.Goal = null;
			}
			_todo.RemoveAll(p => { Tile t = Main.tile[p.X, p.Y]; return !t.HasTile || t.TileType != _type; });
			if (_todo.Count == 0 && _walk && _unreachable.Count > 0 && _mined > _retryAt) { _retryAt = _mined; _todo.AddRange(_unreachable); _unreachable.Clear(); } // what was out of reach may be open now that its neighbours are gone
			if (_todo.Count > 0)
			{
				Item tool = b.Bag[AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick)];
				int boost = tool?.tileBoost ?? 0;
				Point next = default; bool found = false; float best = float.MaxValue;
				foreach (var p in _todo)
				{
					bool reach = AgentWorld.InReach(n.position, p.X, p.Y, boost);
					if (!_walk && !reach) continue;
					float d = Vector2.DistanceSquared(new Vector2(p.X * 16 + 8, p.Y * 16 + 8), n.Center) + (reach ? 0f : 1e7f);
					if (d < best) { best = d; next = p; found = true; }
				}
				if (!found) { foreach (var p in _todo) _unreachable.Add(p); _todo.Clear(); }
				else
				{
					_todo.Remove(next); _childAt = next;
					var m = new MineAction(next, false); var r = m.Start(b);
					if (r == null) _child = m;
					else if (r.Ok || !Main.tile[next.X, next.Y].HasTile) { _mined++; _mineLog.Add(next); }
					else { _skipped++; _unreachable.Add(next); if (_whys.Count < 3) _whys.Add(r.Reason); }
					return null;
				}
			}
			// the drops: walk over what fell near the vein (the body grabs items within 5 tiles)
			if (_walk && _sweepN < 12 && _mineLog.Count > 0)
			{
				int bi = -1; float bd = float.MaxValue;
				for (int i = 0; i < Main.maxItems; i++)
				{
					Item it = Main.item[i]; if (!it.active || it.IsAir) continue;
					Vector2 c = it.Center; bool near = false;
					foreach (var p in _mineLog) if (Math.Abs(c.X - (p.X * 16 + 8)) < 6 * 16 && Math.Abs(c.Y - (p.Y * 16 + 8)) < 6 * 16) { near = true; break; }
					if (!near || Vector2.Distance(c, n.Center) < AgentBodySystem.GrabRange - 12f) continue;
					float d = Vector2.DistanceSquared(c, n.Center); if (d < bd) { bd = d; bi = i; }
				}
				if (bi >= 0)
				{
					_sweepN++;
					Point it = new Point((int)(Main.item[bi].Center.X / 16f), (int)(Main.item[bi].Center.Y / 16f));
					if (AgentWorld.StandFor(n.Bottom, it.X, it.Y, 0, false, out Point st)) { _sweep = new Walker(st, 1, 1) { NoProgressTicks = 60 * 4 }; return null; }
				}
			}
			// the last drops are still flying to the body (items fall and are pulled over a few ticks): the bag is read once they have arrived, or after a second and a half
			if (_walk && _mineLog.Count > 0 && _settle < 90)
			{
				bool flying = false;
				for (int i = 0; i < Main.maxItems && !flying; i++) { Item it = Main.item[i]; if (it.active && !it.IsAir && it.createTile == _type && Vector2.Distance(it.Center, n.Center) < AgentBodySystem.GrabRange + 48f) flying = true; }
				if (flying) { _settle++; Progress = "collecting the drops"; return null; }
			}
			return Finish(b);
		}
		private int _settle;
	}
}
