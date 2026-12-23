using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Levy.Common.Agents.Perception;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// Puts one item from the bag at one tile through the tool's real use (ItemCheck on the body's dummy), a few ticks at a time, for the actions that place things on the side (torches while digging, rope
	/// behind a dig, rope for a climb). The caller makes sure the tile is in reach. Same rules as <see cref="PlaceAction"/>: what vanilla refuses stays refused.
	/// </summary>
	internal sealed class TilePlacer
	{
		public enum R { Working, Placed, Failed }
		public readonly Point T; private readonly int _slot, _tileType; private int _uses, _prevAnim, _ticks, _inTile; private bool _drained;
		public string Why = "";
		public TilePlacer(int slot, Item item, Point t) { _slot = slot; _tileType = item.createTile; T = t; }

		/// <summary>Lets a swing or use in progress run out (ItemCheck with no key down): a player cannot change item in the middle of an animation, and an auto-reusing pickaxe never stops by itself. True once the hands are free.</summary>
		public static bool Drain(AgentBody b)
		{
			if (b.Hands.Anim <= 0) return true;
			b.Still = true; b.Goal = null;
			int pick = AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick); if (pick < 0) pick = 0;
			AgentFrame.Run(b, null, null, pick, d => { d.controlUseItem = false; d.controlUseTile = false; d.ItemCheck(); });
			return b.Hands.Anim <= 0;
		}

		public R Step(AgentBody b)
		{
			if (!_drained) { if (!Drain(b)) return R.Working; _drained = true; }
			_ticks++;
			Item it = b.Bag[_slot];
			if (it == null || it.IsAir || it.createTile != _tileType) { Why = "the item left the bag"; return R.Failed; }
			b.Still = true; b.Goal = null;
			int anim = 0;
			var o = AgentFrame.Run(b, null, T, _slot, d =>
			{
				d.controlUseItem = true; d.controlUseTile = false; if (d.itemAnimation == 0) d.releaseUseItem = true;
				d.ItemCheck();
				anim = d.itemAnimation;
			});
			if (!o.Ok) { Why = "the body's hands are busy"; return R.Failed; }
			if (anim > 0 && (_prevAnim == 0 || anim > _prevAnim)) { _uses++; var hb = b.Npc.NPC.Hitbox; if (hb.Intersects(new Rectangle(T.X * 16, T.Y * 16, 16, 16))) _inTile++; }
			_prevAnim = anim;
			Tile t = Main.tile[T.X, T.Y];
			if (t.HasTile && t.TileType == _tileType)
			{
				if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, T.X, T.Y, 5);
				return R.Placed;
			}
			if (_uses > 4 || _ticks > 60)
			{
				string what = t.HasTile ? $"; {AgentWorld.TileName(T.X, T.Y)} is in the tile" : _inTile > 0 ? $"; the body was in the tile at {_inTile} of the tries" : _uses == 0 ? "; the hands never came free to use it" : "";
				Why = $"vanilla refused to place {it.Name} at ({T.X},{T.Y}) after {_uses} tries{what}"; return R.Failed;
			}
			return R.Working;
		}
	}

	/// <summary>
	/// (agent) The use button held on a placeable item, the way a player holds the mouse button and moves the cursor: the item auto-reuses at its own use time (8 ticks for rope, 10 for blocks and
	/// platforms) and every use places at the tile the cursor is on at that moment, through the item's real use (ItemCheck on the body's dummy, vanilla's own reach and placement rules). The caller moves
	/// the cursor every tick; nothing is placed that vanilla refuses. Used by the climbs of LEVY_ROPEPACE and LEVY_PILLARMULTI.
	/// </summary>
	internal sealed class HeldPlacer
	{
		private readonly int _tileType; private bool _drained; public int Slot, Placed, Uses, Ticks; private int _prevAnim;
		public HeldPlacer(int slot, Item item) { Slot = slot; _tileType = item.createTile; }
		public bool Matches(AgentBody b) { var it = b.Bag[Slot]; return it != null && !it.IsAir && it.createTile == _tileType; }

		/// <summary>One tick with the button held and the cursor on <paramref name="t"/>; true when a piece went down there this tick. A swing of another item still running is let run out first.</summary>
		public bool Hold(AgentBody b, Point t)
		{
			if (!_drained) { if (!TilePlacer.Drain(b)) return false; _drained = true; }
			if (!Matches(b)) return false;
			Ticks++;
			Tile tile = Main.tile[t.X, t.Y]; bool had = tile.HasTile && tile.TileType == _tileType;
			int anim = 0;
			var o = AgentFrame.Run(b, null, t, Slot, d => { d.controlUseItem = true; d.controlUseTile = false; if (d.itemAnimation == 0) d.releaseUseItem = true; d.ItemCheck(); anim = d.itemAnimation; });
			if (!o.Ok) return false;
			if (anim > 0 && (_prevAnim == 0 || anim > _prevAnim)) Uses++;
			_prevAnim = anim;
			tile = Main.tile[t.X, t.Y];
			if (!had && tile.HasTile && tile.TileType == _tileType)
			{
				Placed++;
				if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, t.X, t.Y, 3);
				return true;
			}
			return false;
		}

		/// <summary>A tick with the button let go: the use in progress runs on (its timers count down), nothing new starts.</summary>
		public void Release(AgentBody b)
		{
			if (b.Hands.Anim <= 0 && b.Hands.Time <= 0) { _prevAnim = 0; return; }
			AgentFrame.Run(b, null, null, Slot, d => { d.controlUseItem = false; d.controlUseTile = false; d.ItemCheck(); });
			_prevAnim = b.Hands.Anim;
		}
	}

	/// <summary>Torch questions: is the body in the dark (by the same light model its eyes use, without its own carried light), is a torch near, and where would Smart Cursor put one.</summary>
	internal static class Torches
	{
		public static long Placed, SmartPicks, OwnPicks, NoSpot; public static string LastReject = "";

		public static int Slot(AgentBody b)
		{
			var bag = b.Bag; if (bag == null) return -1;
			for (int i = 0; i < AgentInventory.CursorSlot && i < bag.Length; i++) { var it = bag[i]; if (it != null && !it.IsAir && it.createTile >= 0 && ItemID.Sets.Torches[it.type]) return i; }
			return -1;
		}

		/// <summary>The light under which a player puts up a torch (a tile that has gone dim, well before it is black): the light model's own value at the body's tile under 0.3, carried light left out. The model's 'seen' line is 0.06, a torch reaches 22 tiles by it; a player's torches stand 8 or 9 tiles apart.</summary>
		public const float DimLight = 0.3f;
		/// <summary>The body's own tile is dim by the light model with no carried light: a torch is what would lift it. Lit by the sky, a lamp, lava or a torch that is already near: not dark.</summary>
		public static bool Dark(AgentBody b)
		{
			var n = b.Npc?.NPC; if (n == null) return false;
			int cx = (int)(n.Center.X / 16f), cy = (int)(n.Center.Y / 16f);
			if (!TileNav.InBounds(cx, cy)) return false;
			var f = LightModel.Compute(cx - 20, cy - 14, 41, 29, new List<Vector2>());
			return f.At(cx, cy) < DimLight;
		}

		public static bool TorchNear(int cx, int cy, int r = 8)
		{
			for (int x = cx - r; x <= cx + r; x++) for (int y = cy - r; y <= cy + r; y++)
			{
				if (!TileNav.InBounds(x, y)) continue;
				Tile t = Main.tile[x, y];
				if (t.HasTile && (t.TileType == TileID.Torches || TileID.Sets.Torch[t.TileType])) return true;
			}
			return false;
		}

		/// <summary>True when vanilla's own placement rule takes this torch here (a block beside or under it, or a wall behind it), either facing.</summary>
		public static bool CanHold(Item torch, int x, int y, int dir)
		{
			if (!TileNav.InBounds(x, y)) return false;
			Tile t = Main.tile[x, y];
			if (t.HasTile && !Main.tileCut[t.TileType] && !TileID.Sets.BreakableWhenPlacing[t.TileType]) return false;
			if (t.LiquidAmount > 0) return false;
			try { return TileObject.CanPlace(x, y, torch.createTile, torch.placeStyle, dir, out _, onlyCheck: true) || TileObject.CanPlace(x, y, torch.createTile, torch.placeStyle, -dir, out _, onlyCheck: true); }
			catch (Exception) { return false; }
		}

		/// <summary>The best spot near the body for a torch, as Smart Cursor picks one: vanilla's own lookup with the torch held and the cursor a few tiles behind the body is asked first; else the nearest tile in reach that holds a torch,
		/// at head height, beside or behind the body. <paramref name="dx"/>, <paramref name="dy"/>: the way a dig is going (a torch is never put where the dig is about to take its wall: not ahead of the body, not on the floor of a shaft
		/// going down, not under the roof of one going up). <paramref name="skip"/>: tiles that already failed.</summary>
		public static Point? Spot(AgentBody b, int slot, int dx, int dy, HashSet<Point> skip = null, bool smart = true)
		{
			var s = b.Npc; var n = s.NPC; Item torch = b.Bag[slot];
			int lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1) / 16f), top = (int)(n.position.Y / 16f), fy = TileNav.FeetTile(n.Bottom).Y;
			int dir = n.direction == 0 ? 1 : n.direction;
			int rAhead = 0, rRule = 0, rHold = 0, rReach = 0, rSkip = 0;
			bool Ok(int x, int y)
			{
				if (skip != null && skip.Contains(new Point(x, y))) { rSkip++; return false; }
				if (dx > 0 && x >= rx) { rAhead++; return false; } if (dx < 0 && x <= lx) { rAhead++; return false; }   // not ahead of the body, nor on the block in front of it (the dig takes it next)
				if (dy > 0 && y > top + 1) { rRule++; return false; }                                   // not on the floor the dig is taking
				if (dy < 0 && y < fy - 1) { rRule++; return false; }                                    // not under the roof it is taking
				if (!CanHold(torch, x, y, dir)) { rHold++; return false; }
				if (!AgentWorld.InReach(n.position, x, y, torch.tileBoost)) { rReach++; return false; }
				return true;
			}
			if (smart)
			{
				Point? sc = null;
				Point aim = new Point(Math.Clamp(dx > 0 ? lx - 3 : dx < 0 ? rx + 3 : (lx + rx) / 2 + dir * 3, 5, Main.maxTilesX - 5), (top + fy) / 2);
				AgentFrame.Run(b, new Vector2(aim.X * 16 + 8, aim.Y * 16 + 8), aim, slot, d => { sc = DigHoldAction.SmartCursorFor(d); });
				if (sc.HasValue && Ok(sc.Value.X, sc.Value.Y)) { SmartPicks++; return sc; }
			}
			Point? best = null; float bestScore = float.MaxValue; int headY = top + 1; float cxm = (lx + rx) / 2f;
			for (int x = lx - 3; x <= rx + 3; x++)
				for (int y = top - 1; y <= fy; y++)
				{
					if (!Ok(x, y)) continue;
					float score = Math.Abs(x - cxm) * 1.0f + Math.Abs(y - headY) * 0.7f;
					if (dx != 0 && Math.Sign(x - cxm) == dx) score += 1.5f;
					if (TileNav.IsSolid(x - 1, y) || TileNav.IsSolid(x + 1, y)) score -= 0.6f; // on the side of a block, as Smart Cursor prefers
					if (score < bestScore) { bestScore = score; best = new Point(x, y); }
				}
			if (best.HasValue) OwnPicks++; else { NoSpot++; LastReject = $"body tiles x {lx}..{rx}, y {top}..{fy}; tiles skipped {rSkip}, ahead of the dig {rAhead}, against the dig's direction {rRule}, nothing to hold a torch {rHold}, out of reach {rReach}"; }
			return best;
		}
	}

	/// <summary>
	/// What a player does without thinking while digging a dark tunnel: a torch on the wall every few tiles. Stepped once a tick by the dig actions; it takes the tick (and holds the body still) while it places one.
	/// Only when the body's own tile is dark by the light model (its carried light left out) and no torch stands within 8 tiles.
	/// </summary>
	internal sealed class TorchKeeper
	{
		public bool On = true; public int Placed; public bool DarkNoTorch;
		private int _cool = 20, _tries; private TilePlacer _p; private bool _wait; private readonly HashSet<Point> _bad = new();
		public string Summary() => (Placed > 0 ? $"placed {Placed} torch{(Placed == 1 ? "" : "es")}" : "") + (DarkNoTorch && Placed == 0 ? "it was dark and the bag has no torches" : "");

		/// <summary>True when this tick was spent on a torch (the caller skips its own work).</summary>
		public bool Step(AgentBody b, int dx, int dy = 0)
		{
			if (!On) return false;
			var n = b.Npc?.NPC; if (n == null) return false;
			if (_p != null)
			{
				var r = _p.Step(b);
				if (r == TilePlacer.R.Working) return true;
				if (r == TilePlacer.R.Placed) { Placed++; Torches.Placed++; _wait = true; _cool = 30; }
				else { _bad.Add(_p.T); _cool = 60; }
				_p = null; return true;
			}
			if (_wait) { if (!TilePlacer.Drain(b)) return true; _wait = false; }
			if (--_cool > 0) return false;
			_cool = 15;
			if (Math.Abs(n.velocity.Y) > 2f) return false;
			int cx = (int)(n.Center.X / 16f), cy = (int)(n.Center.Y / 16f);
			int slot = Torches.Slot(b);
			if (Torches.TorchNear(cx, cy)) return false;
			if (!Torches.Dark(b)) return false;
			if (slot < 0) { DarkNoTorch = true; return false; }
			var spot = Torches.Spot(b, slot, dx, dy, _bad);
			if (!spot.HasValue) { _cool = 90; return false; }
			_p = new TilePlacer(slot, b.Bag[slot], spot.Value);
			return true;
		}
	}

	public sealed partial class AgentBody
	{
		[AgentDoc("Place a torch from the bag at the best spot near you, the way Smart Cursor does: vanilla's own torch lookup first, else the nearest tile in reach that holds a torch (a block beside or under it, or a wall behind it), at head height and not in the way you are going. Says where it went, or why no spot holds one. Digs place torches on their own when it is dark.")]
		public AgentActionResult PlaceTorch() => Begin(new PlaceTorchAction());
	}

	internal sealed class PlaceTorchAction : AgentAction
	{
		private PlaceAction _place;
		public override string Name => "place_torch";
		public override int MaxTicks => 60 * 30;
		public override AgentActionResult Start(AgentBody b)
		{
			int slot = Torches.Slot(b);
			if (slot < 0) return Fail("no torch in the bag: craft one (a Torch is Wood + Gel) or take one from a chest");
			var n = b.Npc.NPC; int dir = n.direction == 0 ? 1 : n.direction;
			var spot = Torches.Spot(b, slot, 0, 0);
			if (!spot.HasValue) return Fail("no spot within reach holds a torch: a torch needs a block beside or under it, or a background wall behind it; step next to a wall or block (" + Torches.LastReject + ")");
			_place = new PlaceAction(spot.Value, b.Bag[slot].type);
			var r = _place.Start(b);
			return r;
		}
		public override AgentActionResult Tick(AgentBody b) { _place.Age = Age; return _place.Tick(b); }
	}
}
