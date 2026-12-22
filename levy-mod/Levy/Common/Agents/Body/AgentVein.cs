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
		[AgentDoc("Mine a whole vein: the connected blocks of the same ore or gem as the one at the tile (up to max, default 40), one after another with the real pickaxe swings, walking within reach as needed, then walk over the drops to collect them; a drop no walk reaches is dug to, without breaking any other ore or gem. The result says how many were mined and how much of it the bag holds now. Blocks that cannot be reached are named and skipped.")]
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
		private readonly List<string> _whys = new(); private MineAction _child; private Point _childAt; private Walker _sweep; private int _sweepN, _settle; private readonly List<Point> _mineLog = new();
		public static long VeinsMined, BlocksMined, DropWalks, DropDigs;
		/// <summary>Lab: what the pickup did last (the drop it went for, how).</summary>
		internal static string LastPickup = "";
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

		private int Held(AgentBody b) { int n = 0; for (int i = 0; i < AgentInventory.CursorSlot; i++) { var it = b.Bag[i]; if (it != null && !it.IsAir && IsDrop(it)) n += it.stack; } return n; }
		/// <summary>The item this vein yields: the ore that places the tile, or the gem a gem tile gives.</summary>
		private bool IsDrop(Item it) => PickupOn && GemDrop(_type) is int gem && gem > 0 ? it.type == gem : it.createTile == _type;
		private static int GemDrop(int tile) => tile switch { TileID.Amethyst => ItemID.Amethyst, TileID.Topaz => ItemID.Topaz, TileID.Sapphire => ItemID.Sapphire, TileID.Emerald => ItemID.Emerald, TileID.Ruby => ItemID.Ruby, TileID.Diamond => ItemID.Diamond, _ => 0 };

		/// <summary>Lab switch: LEVY_VEINPICKUP=0 keeps the earlier walk over the drops.</summary>
		internal static readonly bool PickupOn = Environment.GetEnvironmentVariable("LEVY_VEINPICKUP") != "0";
		private const int DropSearchTiles = 14, MaxWalks = 24, MaxDigs = 3;
		private readonly HashSet<int> _walkFailed = new(), _dug = new(); private int _sweepItem = -1, _collectFrom = -1, _digs; private AgentAction _digDrop;

		/// <summary>After the last block: walk to every dropped ore near the vein until it is in grab range, as a player walks over what fell; one that no walk reaches is dug to.</summary>
		private AgentActionResult Collect(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			if (_collectFrom < 0) _collectFrom = Age;
			if (Age - _collectFrom > 60 * 45) return Finish(b);
			int best = -1; float bd = float.MaxValue; bool moving = false;
			for (int i = 0; i < Main.maxItems; i++)
			{
				Item it = Main.item[i]; if (!it.active || it.IsAir) continue;
				int reach = IsDrop(it) ? DropSearchTiles : 6; Vector2 c = it.Center; bool near = false;
				foreach (var p in _mineLog) if (Math.Abs(c.X - (p.X * 16 + 8)) < reach * 16 && Math.Abs(c.Y - (p.Y * 16 + 8)) < reach * 16) { near = true; break; }
				if (!near || AgentBodySystem.ThrownByBody(b.LevyId, i)) continue;
				// only an item that has come to rest is gone for: one still at the top of its toss or on its way down lands where a walk reaches it
				if (!AtRest(it)) { moving = true; continue; }
				if (InGrab(s, it, n.Bottom)) continue;
				float d = Vector2.DistanceSquared(c, n.Center) + (IsDrop(it) ? 0f : 1e9f);
				if (d < bd && !(_walkFailed.Contains(i) && (_dug.Contains(i) || !IsDrop(it)))) { bd = d; best = i; }
			}
			if (best >= 0)
			{
				Item it = Main.item[best]; Point at = new Point((int)(it.Center.X / 16f), (int)(it.Center.Y / 16f));
				if (!_walkFailed.Contains(best) && _sweepN < MaxWalks && GrabStand(s, it, at) is Point st)
				{
					DropWalks++; LastPickup = $"walk to {P(st)} for {it.stack} {it.Name} at {P(at)}";
					_sweepN++; _sweepItem = best; _sweep = new Walker(st, 0, 0) { NoProgressTicks = 60 * 4, AnyInTile = true };
					Progress = "collecting the drops"; return null;
				}
				_walkFailed.Add(best);
				if (!IsDrop(it)) return null;
				_dug.Add(best);
				if (_digs < MaxDigs)
				{
					var dig = new DigToAction(at); var r = Sparing(b, dig.Start);
					LastPickup = $"dig from {P(TileNav.FeetTile(n.Bottom))} to {P(at)} for {it.stack} {it.Name}: {(r == null ? "started" : r.Reason)}";
					if (r == null) { DropDigs++; _digDrop = dig; _digs++; SwitchHits.Hit("VEINPICKUP"); return null; }
				}
				return null;
			}
			if ((moving || AgentBodySystem.PullPending(b, s)) && _settle < 240) { _settle++; Progress = "collecting the drops"; b.Still = true; b.Goal = null; return null; }
			return Finish(b);
		}

		private static AgentActionResult Sparing(AgentBody b, Func<AgentBody, AgentActionResult> step)
		{
			DigToAction.SpareOres = true;
			try { return step(b); }
			finally { DigToAction.SpareOres = false; }
		}

		/// <summary>The item lies still: on a block or a platform, or in liquid.</summary>
		private static bool AtRest(Item it)
		{
			if (Math.Abs(it.velocity.X) > 0.2f || Math.Abs(it.velocity.Y) > 0.2f) return false;
			if (it.wet) return true;
			int y = (int)((it.position.Y + it.height + 2f) / 16f);
			for (int x = (int)(it.position.X / 16f); x <= (int)((it.position.X + it.width - 1f) / 16f); x++)
				if (TileNav.InBounds(x, y) && (TileNav.IsSolid(x, y) || TileNav.IsPlatform(x, y))) return true;
			return false;
		}

		/// <summary>The body would take the item from here (its grab range round a body whose feet are at <paramref name="bottom"/>).</summary>
		private static bool InGrab(Content.NPCs.SoldierNPC s, Item it, Vector2 bottom)
		{
			int range = AgentBodySystem.GrabRangeOf(s, it) - 6; var n = s.NPC;
			float left = bottom.X - n.width / 2f, top = bottom.Y - n.height;
			return !(it.position.X > left + n.width + range || it.position.X + it.width < left - range || it.position.Y > bottom.Y + range || it.position.Y + it.height < top - range);
		}

		/// <summary>The standable tile nearest the body from which the item is in grab range.</summary>
		private static Point? GrabStand(Content.NPCs.SoldierNPC s, Item it, Point at)
		{
			Point? best = null; float bd = float.MaxValue; Vector2 from = s.NPC.Bottom;
			for (int dx = -3; dx <= 3; dx++)
				for (int dy = -2; dy <= 4; dy++)
				{
					int x = at.X + dx, y = at.Y + dy;
					if (!TileNav.InBounds(x, y) || !TileNav.IsStandable(x, y)) continue;
					Vector2 p = TileNav.BottomCentre(x, y);
					if (!InGrab(s, it, p)) continue;
					float d = Vector2.DistanceSquared(p, from);
					if (d < bd) { bd = d; best = new Point(x, y); }
				}
			return best;
		}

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
				for (int i = 0; i < Main.maxItems; i++) { Item it = Main.item[i]; if (it.active && !it.IsAir && IsDrop(it)) { onGround2 += it.stack; if (lie.Count < 3) lie.Add($"({(int)(it.Center.X / 16f)},{(int)(it.Center.Y / 16f)})"); } }
				drops = $"; NOTE: {_mined} blocks broke but the bag gained {now - _bagBefore}" + (onGround2 > 0 ? $"; {onGround2} item(s) still lie on the ground, at {string.Join(", ", lie)} (walk over them)" : "; the rest is not on the ground near the vein either");
			}
			if (_mined > 0 && _walk && now - _bagBefore <= 0)
			{
				int onGround = 0; for (int i = 0; i < Main.maxItems; i++) { Item it = Main.item[i]; if (it.active && !it.IsAir && IsDrop(it)) onGround += it.stack; }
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
			if (_digDrop != null)
			{
				_digDrop.Age++; var dr = Sparing(b, _digDrop.Tick); Progress = "digging to the drops";
				if (dr == null && _digDrop.Age <= 60 * 30) return null;
				_digDrop = null; b.Goal = null; b.Still = false; _collectFrom = -1;
			}
			if (_sweep != null)
			{
				b.Steer = true; // a walk over the drops a few tiles off is walked straight, not routed: the drops lie in the gap the mining left, often too low for the body to stand in, and the grab range reaches them from its edge
				var r = _sweep.Step(b);
				if (r == null) { Progress = "collecting the drops"; return null; }
				if (!r.Ok && _sweepItem >= 0) _walkFailed.Add(_sweepItem);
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
					var m = new MineAction(next, false) { Careful = true }; var r = m.Start(b);
					if (r == null) _child = m;
					else if (r.Ok || !Main.tile[next.X, next.Y].HasTile) { _mined++; _mineLog.Add(next); }
					else { _skipped++; _unreachable.Add(next); if (_whys.Count < 3) _whys.Add(r.Reason); }
					return null;
				}
			}
			if (_walk && PickupOn && _mineLog.Count > 0) return Collect(b);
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
			// the last drops are still flying to the body (the player's pull takes a few ticks): a player does not call a vein done with ore in the air
			if (_walk && _mineLog.Count > 0 && _settle < 90 && AgentBodySystem.PullPending(b, b.Npc)) { _settle++; Progress = "collecting the drops"; return null; }
			return Finish(b);
		}
	}
}
