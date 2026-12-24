using System;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Common.Agents.Link;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	// =============================================================================================== DigTo
	/// <summary>
	/// Digs toward a tile: a passage as wide and tall as the body (two columns, three rows), a staircase when the goal is higher, a shaft when it is lower, one step at a time (mine what blocks the step,
	/// then walk onto it). Stops at lava with a reason. Every swing is a real <see cref="MineAction"/>.
	/// </summary>
	internal sealed class DigToAction : AgentAction
	{
		private readonly Point _goal; private MineAction _mine; private Walker _walk; private readonly Queue<Point> _todo = new(); private int _steps, _mined; private readonly TorchKeeper _torch = new();
		public DigToAction(Point goal, bool torches = false) { _goal = goal; _torch.On = torches; }
		/// <summary>Blocks mined so far (a go_to that digs adds them up for its answer).</summary>
		internal int MinedCount => _mined;
		public override string Name => "dig_to";
		public override int MaxTicks => 60 * 600;

		public override AgentActionResult Start(AgentBody b)
		{
			if (!TileNav.InBounds(_goal.X, _goal.Y)) return Fail("the goal is outside the world");
			if (AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick) < 0) return Fail("digging needs a pickaxe or drill in the bag");
			return Plan(b);
		}

		private static bool Blocks(int x, int y) { if (!TileNav.InBounds(x, y)) return false; Tile t = Main.tile[x, y]; return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]; }

		/// <summary>
		/// Natural, ambient breakables a dig goes straight through, as a player's pickaxe does: stalactites and stalagmites, pots, rock piles and rubble, cobwebs, plants, vines and mushrooms, crystal shards and cave gems, boulders, a larva.
		/// Not tested by "has a frame": every object (a chest, a bed, a lamp, a sign) has one.
		/// </summary>
		internal static bool IsAmbient(ushort ty)
		{
			if (Main.tileCut[ty] || TileID.Sets.BreakableWhenPlacing[ty]) return true; // grass, plants, flowers, vines, cobwebs, mushrooms...
			switch (ty)
			{
				case TileID.Stalactite: case TileID.Pots: case TileID.SmallPiles: case TileID.LargePiles: case TileID.LargePiles2: case TileID.Cobweb: case TileID.Boulder:
				case TileID.ExposedGems: case TileID.Larva: case TileID.ShadowOrbs: case TileID.Cactus: case TileID.Crystals:
					return true;
			}
			return false;
		}

		/// <summary>A tile that is placed furniture or a station (a furnace, an anvil, a closed door, a chest, a bed, a table, a lamp...): player objects, not ground and not the cave's own clutter. A dig never breaks them; Mine does when told to.</summary>
		internal static bool IsFurniture(int x, int y)
		{
			if (!TileNav.InBounds(x, y)) return false;
			Tile t = Main.tile[x, y]; if (!t.HasTile) return false;
			ushort ty = t.TileType;
			return Main.tileFrameImportant[ty] && !TileID.Sets.Platforms[ty] && !Main.tileRope[ty] && !Main.tileAxe[ty] && ty != TileID.Torches && !IsAmbient(ty);
		}

		/// <summary>Decor that costs nothing to lose and that a dig goes through, as a pickaxe does: sunflowers, chandeliers, lanterns, banners, paintings, candles, lamps, statues, and the like.</summary>
		internal static bool IsDecor(ushort ty)
		{
			switch (ty)
			{
				case TileID.Sunflower: case TileID.Chandeliers: case TileID.HangingLanterns: case TileID.Banners: case TileID.Candles: case TileID.Candelabras: case TileID.Lamps: case TileID.Statues:
				case TileID.Painting2X3: case TileID.Painting3X2: case TileID.Painting3X3: case TileID.Painting4X3: case TileID.Painting6X4: case TileID.ChineseLanterns: case TileID.Mannequin: case TileID.WeaponsRack:
				case TileID.Fireplace: case TileID.Campfire: case TileID.Bookcases:
					return true;
			}
			return false;
		}

		/// <summary>A tile a dig must not break: furniture itself, the block furniture stands on, or the block it hangs from (breaking either drops it). Decor, and furniture or stations the agent placed itself (<paramref name="own"/>), do not protect: the dig goes through them and the pieces drop to be picked up.</summary>
		/// <summary>Set round the calls of a dig that may not take ore or gems (mine_vein's dig to a dropped item): they count as tiles the dig may not break.</summary>
		internal static bool SpareOres;
		internal static bool Protects(int x, int y, out int fx, out int fy, AgentInventory own = null)
		{
			if (SpareOres && TileNav.InBounds(x, y) && MineVeinAction.IsVeinTile(Main.tile[x, y])) { fx = x; fy = y; return true; }
			foreach (var (dx, dy) in new[] { (0, 0), (0, -1), (0, 1) })
				if (IsFurniture(x + dx, y + dy))
				{
					if (IsDecor(Main.tile[x + dx, y + dy].TileType) || (own != null && own.IsOwnPlaced(x + dx, y + dy))) continue;
					fx = x + dx; fy = y + dy; return true;
				}
			fx = fy = 0; return false;
		}

		/// <summary>(BREATH) Back from the air: the step in hand is dropped and the dig plans its next step from where the body is (the shaft it dug is open water now: the body swims back down it).</summary>
		public override Point? HeadedTo => _goal;
		public override bool BackToFace => true;
		public override AgentActionResult Resume(AgentBody b)
		{
			try { _mine?.Cleanup(b); } catch (Exception) { }
			_mine = null; _walk = null; _place = null; _clearAt = null; _clearing = false; _dropping = false; _todo.Clear();
			return Plan(b);
		}

		private AgentActionResult Plan(AgentBody b)
		{
			var n = b.Npc.NPC;
			Point f = TileNav.FeetTile(n.Bottom);
			int lx = (int)(n.position.X / 16f), rx = DigEdgeOn ? (int)Math.Ceiling((n.position.X + n.width) / 16f) - 1 : (int)((n.position.X + n.width - 1) / 16f);   // (agent) the last column the body's box reaches into, as the tile collision counts it: a body 0.8 px into a third column stood on it over the shaft it had dug (seg1-003; LEVY_DIGEDGE)
			if (Math.Abs(_goal.X - f.X) <= 1 && Math.Abs(_goal.Y - f.Y) <= 1) return Ok($"dug through to ({_goal.X},{_goal.Y}): {_steps} steps, {_mined} blocks mined" + (_bridged > 0 ? $", {_bridged} laid under steps" : "") + (_cleared > 0 ? $", {_cleared} tree{(_cleared == 1 ? "" : "s")} or clutter cleared from the way" : "") + (_torch.Summary().Length > 0 ? ", " + _torch.Summary() : "") + (_waterNote != null ? "; " + _waterNote : ""));
			if (++_steps > 400) return Fail((AgentWorld.Hazards(f.X, f.Y, 6) is string hzz ? $"{hzz} is near and blocks the dig; " : "") + $"gave up after {_steps} steps; still {Math.Abs(_goal.X - f.X)} across and {Math.Abs(_goal.Y - f.Y)} up/down from the goal" + (_torch.Placed > 0 ? $" ({_torch.Placed} torches placed on the way)" : ""));
			_todo.Clear(); _placeAt = null; _placeBridge = false; _holdTries = 0;
			if (DigBesideOn && _beside) { _beside = false; SwitchHits.Hit("DIGBESIDE"); }   // (agent) "dig down beside a hole" is one step's choice: it stuck for the rest of the dig and kept every later step from being bridged (seg2-006; LEVY_DIGBESIDE)
			// (agent) a block the body's own box reaches into (a body set down on a tile's centre is 2 px into a wall beside it): it is mined first, as every step assumes the body's own columns are clear
			// (seg1-053, seg1-058, seg1-060: the body never moved off its start, and the dig mined only the columns past the one it was stuck in; LEVY_DIGEMBED)
			if (DigEmbedOn)
				for (int x = lx; x <= rx; x++)
					for (int y = (int)(n.position.Y / 16f); y <= f.Y; y++)
						if (Blocks(x, y) && !(y == f.Y && (Main.tile[x, y].IsHalfBlock || Main.tile[x, y].Slope != SlopeType.Solid)) && WorldGen.CanKillTile(x, y) && !Protects(x, y, out _, out _, b.Inv) && !TileNav.HasLava(x, y - 1)) { _todo.Enqueue(new Point(x, y)); SwitchHits.Hit("DIGEMBED"); }   // (a slope or half block at the feet is what the body stands on, not in its way)
			Point next;
			if (_goal.Y > f.Y + 1 && Math.Abs(_goal.X - f.X) <= 1)
			{
				// straight down: a shaft the body's width (a platform under the feet too: the body stands on it, and the step down was never reached)
				for (int x = lx; x <= rx; x++) if (Blocks(x, f.Y + 1) || (ShaftPlatformsOn && TileNav.IsPlatform(x, f.Y + 1) && !Protects(x, f.Y + 1, out _, out _, b.Inv))) _todo.Enqueue(new Point(x, f.Y + 1));
				// (agent) a slope or a half block in the body's own rows holds it up by a corner: it goes too (seg1-025, seg1-026 hung 4 px over a cleared step in a flooded cave; LEVY_DIGHOLD)
				if (DigHoldOn) for (int x = lx; x <= rx; x++) for (int y = f.Y - 1; y <= f.Y; y++) if (Blocks(x, y) && !_todo.Contains(new Point(x, y))) { _todo.Enqueue(new Point(x, y)); SwitchHits.Hit("DIGHOLD"); }
				next = new Point(f.X, f.Y + 1);
			}
			else
			{
				int dir = _goal.X > f.X ? 1 : _goal.X < f.X ? -1 : 1;
				// a goal nearly straight overhead: the stairs keep going one way (flipping each step walked back along the same row and never climbed); a switchback only once they are 4 off
				if (_goal.Y < f.Y - 1 && Math.Abs(_goal.X - f.X) <= 3 && _upDir != 0) dir = _upDir; else _upDir = dir;
				int cx = dir > 0 ? rx + 1 : lx - 1;
				bool up = _goal.Y < f.Y - 1 || (_goal.Y < f.Y && Math.Abs(_goal.X - f.X) <= 2);
				bool down = _goal.Y > f.Y + 1;
				int cx2 = cx + dir; // the column after the step: the body is wider than a tile, and a step it cannot finish (the look-ahead meets the rock beyond it) stalls the walk (lab: a 2-tall tunnel took 6 s a step)
				if (up)
				{
					for (int x = lx; x <= rx; x++) if (Blocks(x, f.Y - 3)) _todo.Enqueue(new Point(x, f.Y - 3)); // head room for the hop
					for (int y = f.Y - 3; y <= f.Y - 1; y++) if (Blocks(cx, y)) _todo.Enqueue(new Point(cx, y));
					next = new Point(cx, Blocks(cx, f.Y) || TileNav.IsFloor(cx, f.Y) ? f.Y - 1 : f.Y);
					// open air where the step should be (the dig came out into a cave under the goal): a player puts a block down there and steps up onto it, from the blocks the dig filled the bag with
					if (StairBlocksOn && next.Y == f.Y && _goal.Y < f.Y - 1 && !TileNav.IsSolid(cx, f.Y) && TileNav.IsFloor(cx, f.Y + 1) && !TileNav.HasLava(cx, f.Y) && PillarUpAction.BlockSlot(b, 0) is int bs && bs >= 0)
					{ _placeAt = new Point(cx, f.Y); _placeType = b.Bag[bs].type; next = new Point(cx, f.Y - 1); }
					for (int y = next.Y - 3; y <= next.Y - 1; y++) if (Blocks(cx2, y)) _todo.Enqueue(new Point(cx2, y));
				}
				else if (down && !TileNav.IsFloor(cx, f.Y + 2) && !Blocks(cx, f.Y + 1) && !Blocks(cx, f.Y + 2))
				{
					// the next column is a shaft or a hole (no floor under the step): a player digs down beside it, two wide, rather than step off into it
					for (int x = lx; x <= rx; x++) if (Blocks(x, f.Y + 1)) _todo.Enqueue(new Point(x, f.Y + 1));
					if (Blocks(cx, f.Y + 1)) _todo.Enqueue(new Point(cx, f.Y + 1));
					next = new Point(f.X, f.Y + 1); _beside = true;
				}
				else if (down)
				{
					for (int y = f.Y - 2; y <= f.Y + 1; y++) if (Blocks(cx, y)) _todo.Enqueue(new Point(cx, y));
					next = new Point(cx, f.Y + 1);
					for (int y = next.Y - 2; y <= next.Y; y++) if (Blocks(cx2, y)) _todo.Enqueue(new Point(cx2, y));
				}
				else
				{
					for (int y = f.Y - 2; y <= f.Y; y++) if (Blocks(cx, y)) _todo.Enqueue(new Point(cx, y));
					next = new Point(cx, f.Y);
					for (int y = f.Y - 2; y <= f.Y; y++) if (Blocks(cx2, y)) _todo.Enqueue(new Point(cx2, y));
				}
				// (agent) a step over a gap: the step is open air with no floor under it (a hole, a cave's drop, a one-wide crack): a player lays a block or a platform there and walks on
				if (DigBridgeOn && !_beside && !_placeAt.HasValue && next.Y <= f.Y && TileNav.InBounds(next.X, next.Y + 2) && !TileNav.IsFloor(next.X, next.Y + 1) && !Blocks(next.X, next.Y + 1)
					&& !TileNav.HasLava(next.X, next.Y + 1) && !TileNav.HasLava(next.X, next.Y + 2) && BridgeSlot(b) is int brs && brs >= 0)
				{ _placeAt = new Point(next.X, next.Y + 1); _placeType = b.Bag[brs].type; _placeBridge = true; SwitchHits.Hit("DIGBRIDGE"); }
			}
			if (_placeAt.HasValue && _todo.Contains(_placeAt.Value)) { _placeAt = null; _placeBridge = false; }
			// (agent) a bridge piece with nothing beside it to attach to (the gap is two or more tiles across): the piece next to the floor the body stands on goes down first,
			// and the step is planned again from there, as a player bridges out from the edge (seg1-066, seg1-080: "a block needs a block next to it", planned until the dig gave up; LEVY_DIGANCHOR)
			// The same where the step's piece would hold but an open tile is left between the body's floor and the step: the body stood at the edge with the hole under its own
			// leading 2 px, and the walk refused the gap as a drop (seg2-035).
			if (DigAnchorOn && _placeBridge && _placeAt is Point pb)
			{
				int bd = Math.Sign(pb.X - f.X); Point? anchor = null;
				for (int k = 1, x = pb.X - bd; k <= 4 && bd != 0; k++, x -= bd)
				{
					if (TileNav.IsSolid(x, pb.Y) || TileNav.IsFloor(x, pb.Y) || TileNav.HasLava(x, pb.Y)) break;
					if (PlaceAction.AttachOk(x, pb.Y)) anchor = new Point(x, pb.Y);   // the open tile nearest the floor the body stands on
				}
				if (anchor.HasValue && (!PlaceAction.AttachOk(pb.X, pb.Y) || TileNav.IsFloor(anchor.Value.X - bd, pb.Y)))
				{ _placeAt = anchor; next = f; SwitchHits.Hit("DIGANCHOR"); if (AgentLinkLab.On) Tr($"plan {_steps}: an open tile lies between the body's floor and the step; laying ({anchor.Value.X},{anchor.Value.Y}) from the edge first"); }
			}
			// (agent) a block the step must mine that vanilla will not break while a tree, a cactus or a pot stands on it (the grass under a tree): a player fells the tree with an axe or breaks the clutter first,
			// and without an axe a step down goes straight down beside the tree instead (five digs from the surface stopped at once on "something rests on it"; LEVY_DIGTREE)
			if (DigTreeOn)
				for (int pass = 0; pass < 2 && Resting(_todo, out Point rp, out Point top); pass++)
				{
					bool tree = Main.tileAxe[Main.tile[top.X, top.Y].TileType];
					SwitchHits.Hit("DIGTREE");
					if (!tree || AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Axe) >= 0)
					{
						_todo.Clear(); _placeAt = null; _placeBridge = false; _clearAt = top; _next = f;
						if (AgentLinkLab.On) Tr($"plan {_steps}: {AgentWorld.TileName(top.X, top.Y)} at ({top.X},{top.Y}) stands on ({rp.X},{rp.Y}); clearing it first");
						return null;
					}
					if (pass > 0 && _sideSteps < 3 && SideStep(b, f, top.X, _goal, out Point side, out bool sideDrop))
					{
						// the body's own columns are under the tree too: a step aside, away from it, and the dig goes on from there
						_todo.Clear(); _placeAt = null; _placeBridge = false; _next = side; _dropping = sideDrop; _sideSteps++;
						if (AgentLinkLab.On) Tr($"plan {_steps}: the body stands under the tree too; stepping aside to ({side.X},{side.Y})");
						return null;
					}
					if (pass > 0 || next.Y <= f.Y || next.X == f.X || _beside)
						return Fail($"dig stopped: a {AgentWorld.TileName(top.X, top.Y)} at ({top.X},{top.Y}) stands on {AgentWorld.TileName(rp.X, rp.Y)} at ({rp.X},{rp.Y}), which the next step must mine, and vanilla does not break a block under a tree. Fell it with an axe (body_mine on it), or dig_to from a tile beside it ({_steps} steps, {_mined} blocks mined so far)");
					_todo.Clear(); _placeAt = null; _placeBridge = false;
					for (int x = lx; x <= rx; x++) if (Blocks(x, f.Y + 1) || (ShaftPlatformsOn && TileNav.IsPlatform(x, f.Y + 1) && !Protects(x, f.Y + 1, out _, out _, b.Inv))) _todo.Enqueue(new Point(x, f.Y + 1));
					next = new Point(f.X, f.Y + 1);
					if (AgentLinkLab.On) Tr($"plan {_steps}: a tree stands on ({rp.X},{rp.Y}) and the bag has no axe; this step goes straight down");
				}
			// (agent) furniture (or the block it stands on or hangs from) in the step's way: a step down goes straight down instead, and a body over it steps aside, as a player digs round a chest or a dropper
			// (seg1-007, seg1-041, seg1-042: digs by Ada's own furniture stopped at once; LEVY_DIGAROUND)
			if (DigAroundOn)
				for (int pass = 0; pass < 2 && FurnitureIn(_todo, b, out Point fu); pass++)
				{
					// furniture the body itself stands in or against (in its own columns and rows) is not dug round: the dig is refused, as a dig out from under furniture it did not place
					// (the full lab's "dig_to under furniture" check: a Work Bench of the world's under the body)
					if (fu.X >= lx && fu.X <= rx && fu.Y >= f.Y - 2 && fu.Y <= f.Y) break;
					SwitchHits.Hit("DIGAROUND");
					if (pass == 0 && next.Y > f.Y && next.X != f.X && !_beside)
					{
						_todo.Clear(); _placeAt = null; _placeBridge = false;
						for (int x = lx; x <= rx; x++) if (Blocks(x, f.Y + 1) || (ShaftPlatformsOn && TileNav.IsPlatform(x, f.Y + 1) && !Protects(x, f.Y + 1, out _, out _, b.Inv))) _todo.Enqueue(new Point(x, f.Y + 1));
						next = new Point(f.X, f.Y + 1);
						if (AgentLinkLab.On) Tr($"plan {_steps}: {AgentWorld.TileName(fu.X, fu.Y)} at ({fu.X},{fu.Y}) is in the step's way; this step goes straight down");
						continue;
					}
					if (_sideSteps < 3 && next.Y > f.Y && next.X == f.X && SideStep(b, f, fu.X, _goal, out Point side2, out bool sideDrop2))   // (a shaft step: from a column aside the shaft misses it)
					{
						_todo.Clear(); _placeAt = null; _placeBridge = false; _next = side2; _dropping = sideDrop2; _sideSteps++;
						if (AgentLinkLab.On) Tr($"plan {_steps}: {AgentWorld.TileName(fu.X, fu.Y)} at ({fu.X},{fu.Y}) is in the way down; stepping aside to ({side2.X},{side2.Y})");
						return null;
					}
					break;
				}
			foreach (var p in _todo) if (Protects(p.X, p.Y, out int pfx, out int pfy, b.Inv)) return Fail($"the dig is blocked by {AgentWorld.TileName(pfx, pfy)} at ({pfx},{pfy}) (it stands on or against the ground to dig); a dig goes through decor and what you placed yourself, not through other furniture or stations. Dig around it (dig_to a tile beside it), or break it yourself with body_mine if you mean to ({_steps} steps, {_mined} blocks mined so far)");
			foreach (var p in _todo) if (TileNav.HasLava(p.X, p.Y) || TileNav.HasLava(p.X, p.Y - 1)) return Fail($"lava at ({p.X},{p.Y}) next to the dig; stopped (block it with a block, or drink Obsidian Skin)");
			if (!TileNav.InBounds(next.X, next.Y)) return Fail("the dig reached the world's edge");
			var bnd = Bounds.For(b); var ag = AgentRegistry.ByLevy(b.LevyId);
			if (bnd != null && !bnd.Empty && ag != null && bnd.Violation(ag, next.X, next.Y) is string bv) return Fail($"dig stopped at your bounds: the next step ({next.X},{next.Y}) is outside them ({bv}); {_mined} blocks mined so far. Widen the bounds (set_bounds, or the bounds argument) or choose a goal inside them");
			if (bnd?.MaxDrop != null && _goal.Y > f.Y + 1 && next.Y - f.Y > 0 && !Blocks(next.X, next.Y) && !TileNav.IsFloor(next.X, next.Y + 1))
			{ int rows = 0; while (rows < 60 && TileNav.InBounds(next.X, next.Y + rows) && !TileNav.IsFloor(next.X, next.Y + 1 + rows)) rows++; if (rows > bnd.MaxDrop) return Fail($"dig stopped: an open drop of {rows} tiles opens under ({next.X},{next.Y}), more than your max_drop {bnd.MaxDrop}"); }
			if (_waterNote == null && (AgentWorld.Wet(next.X, next.Y) || WaterBy(f, next))) _waterNote = _goal.Y > f.Y + 1 ? "the shaft fills with water from where you stand; a side trench drains it" : "the dig goes through water; you swim where it is deep";
			if (_goal.Y > f.Y + 1 && next.Y > f.Y && _todo.Count > 0 && OpenDrop(next.X, next.Y, b) is string drop) return Fail(drop + $" ({_steps} steps, {_mined} blocks mined so far)");
			_walk = null; _mine = null;
			if (AgentLinkLab.On) Tr($"plan {_steps}: feet ({f.X},{f.Y}) px {n.position.X:0.0},{n.position.Y:0.0} v {n.velocity.X:0.00},{n.velocity.Y:0.00} wet {n.wet} next ({next.X},{next.Y}) todo {_todo.Count}{(_placeAt.HasValue ? $" place ({_placeAt.Value.X},{_placeAt.Value.Y}){(_placeBridge ? " bridge" : "")}" : "")}{(_beside ? " beside" : "")}");
			// the step's stand: the next tile if it will be standable, else the nearest standable at it
			_next = next;
			return null;
		}
		private Point _next; private bool _beside; private string _waterNote;
		/// <summary>Lab switch: LEVY_SHAFTPLATFORMS=0 leaves a platform under a straight-down dig standing (the step down is then never reached).</summary>
		internal static readonly bool ShaftPlatformsOn = Environment.GetEnvironmentVariable("LEVY_SHAFTPLATFORMS") != "0";
		private Point? _placeAt; private int _placeType, _stairBlocks; private PlaceAction _place;
		/// <summary>Lab switch: LEVY_STAIRBLOCKS=0 keeps the old stairs (no block placed where the step is open air).</summary>
		internal static readonly bool StairBlocksOn = Environment.GetEnvironmentVariable("LEVY_STAIRBLOCKS") != "0";
		/// <summary>Water at the feet, beside them, or in the tiles the step opens: the dig will be wet.</summary>
		private static bool WaterBy(Point f, Point next)
		{
			for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { int x = f.X + dx, y = f.Y + dy; if (TileNav.InBounds(x, y) && Main.tile[x, y].LiquidAmount > 0 && Main.tile[x, y].LiquidType == LiquidID.Water) return true; }
			return TileNav.InBounds(next.X, next.Y) && Main.tile[next.X, next.Y].LiquidAmount > 0 && Main.tile[next.X, next.Y].LiquidType == LiquidID.Water;
		}
		/// <summary>Mining the step down opens a fall under the body deeper than a fall it survives unhurt (no water to land in): the plain reason, or null.</summary>
		private static string OpenDrop(int x, int y, AgentBody b)
		{
			var ab = b.Npc.AgentAbilities; if (ab != null && (ab.NoFallDamage || ab.HasWings) || !SoldierNPC.AgentFallDamageEnabled) return null;
			int rows = 0;
			for (int k = 1; k <= 80 && TileNav.InBounds(x, y + k); k++) { if (TileNav.IsFloor(x, y + k) || Main.tile[x, y + k].LiquidAmount > 0) break; rows++; }
			int safe = 25 + (ab?.ExtraFall ?? 0);
			if (rows + 1 <= safe) return null;
			int dmg = (rows + 1 - safe) * 10;
			return $"dig stopped: the next row down opens a drop of {rows + 1} tiles under you at ({x},{y + rows}); a fall that far costs about {dmg} life (you have {b.Npc.NPC.life}). " + (DigDrop.On && DigDrop.RopeOn ? "With rope in the bag, body_dig_hold down hangs it down beside the last block and climbs down it (the rope a dig hangs behind it does not catch a fall); or dig beside it, or find another way down" : "Hang rope as you dig (body_dig_hold down puts rope behind you), place a platform below, or dig beside it");
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_torch.Step(b, Math.Sign(_goal.X - b.FeetTile.X), Math.Sign(_goal.Y - b.FeetTile.Y))) { Progress = "placing a torch"; return null; } // a dark tunnel gets a torch, as a player digging one does
			if (_mine != null)
			{
				_mine.Age++;
				var r = _mine.Tick(b);
				if (r == null) { Progress = (_clearing ? "clearing the way: " : "digging: ") + _mine.Progress; return null; }
				_mine = null;
				if (!r.Ok) return Fail("dig stopped: " + r.Reason);
				if (_clearing) { _clearing = false; _cleared++; return Plan(b); }
				_mined++;
			}
			if (_clearAt.HasValue)
			{
				// a tree (felled with the bag's axe) or clutter standing on the block the step must mine goes first, then the step is planned again
				var cp = _clearAt.Value; _clearAt = null;
				if (Main.tile[cp.X, cp.Y].HasTile)
				{
					_mine = new MineAction(cp, false) { Careful = true }; _clearing = true;
					var r = _mine.Start(b);
					if (r == null) return null;
					_mine = null; _clearing = false;
					if (!r.Ok) return Fail("dig stopped: " + r.Reason);
					_cleared++;
				}
				return Plan(b);
			}
			// (agent) a bridge piece under the step goes down before the step's blocks are mined: the body drifts on into the step's column while it swings, and fell 17 rows down the hole it was bridging (seg2-006; LEVY_DIGBRIDGEFIRST)
			if (DigBridgeFirstOn && _placeBridge && (_place != null || (_placeAt.HasValue && _walk == null)))
			{
				if (_place == null) SwitchHits.Hit("DIGBRIDGEFIRST");
				if (PlaceStep(b)) return null;
			}
			while (_todo.Count > 0)
			{
				Point p = _todo.Dequeue();
				if (!Blocks(p.X, p.Y) && !TileNav.IsPlatform(p.X, p.Y)) continue;
				_mine = new MineAction(p, false) { Careful = true };
				var r = _mine.Start(b);
				if (AgentLinkLab.On) { var nn = b.Npc.NPC; Tr($"mine ({p.X},{p.Y}) from px {nn.position.X:0.0},{nn.position.Y:0.0} v {nn.velocity.X:0.00},{nn.velocity.Y:0.00}: {(r == null ? "started" : r.Ok ? "done" : "failed: " + r.Reason)}"); }
				if (r == null) return null;
				_mine = null;
				if (!r.Ok) return Fail("dig stopped: " + r.Reason);
				_mined++;
			}
			if (PlaceStep(b)) return null;
			// walk onto the step (a short hop: the movement code steps up one tile and drops down a shaft by itself)
			if (_walk == null)
			{
				Point st = _next;
				bool nearOk = TileNav.IsStandable(st.X, st.Y) || AgentWorld.NearestDry(st.X, st.Y, 2, out st, out _);
				// (agent) the nearest stand to a step with no floor under it is where the body already stands: that walk moves nothing (seg2-006 planned it until the dig gave up);
				// the floor the step drops to is walked down to instead (LEVY_DIGSTEP)
				// (agent) toward a goal level with the feet or above, a step drops at most three rows: the hole under a level dig's step is bridged, not fallen into (seg2-006 fell 17 rows down the hole it was bridging; LEVY_DIGDROPCAP)
				int dropCap = DigDropCapOn && _goal.Y <= b.FeetTile.Y + 1 ? 3 : int.MaxValue;
				if (nearOk && DigStepOn && SafeDropOn && st == b.FeetTile && _next != st && SafeLanding(b, _next, out Point dip, dropCap) && dip != st) { st = dip; _dropping = true; SwitchHits.Hit("DIGSTEP"); }
				if (!nearOk)
				{
					// the step opens onto a drop (a cave under the dig): a fall the body takes unhurt onto a floor is walked off, as a player drops into the cave
					if (SafeDropOn && SafeLanding(b, _next, out Point land, dropCap)) { st = land; _dropping = true; }
					else if (dropCap < int.MaxValue && SafeDropOn && SafeLanding(b, _next, out _)) { SwitchHits.Hit("DIGDROPCAP"); return Fail($"dig stopped: the next step ({_next.X},{_next.Y}) is over a hole and the goal is not below" + (_bridgeWhy != null ? $"; a block under it would not go down ({_bridgeWhy})" : BridgeSlot(b) < 0 ? "; the bag has no block or platform to lay under it" : "") + $" ({_steps} steps, {_mined} blocks mined so far)"); }
					else { var hz = AgentWorld.Hazards(_next.X, _next.Y, 4); return Fail($"dig stopped: no tile to stand on at the next step ({_next.X},{_next.Y})" + (hz != null ? $"; {hz} is next to it (a dig does not break traps)" : "")); }
				}
				_walk = new Walker(st, 0, 0) { AnyInTile = true }; // arrived when the feet are in the step's tile: 'a tile early' had the dig plan the same row twice before the body dropped
			}
			if (_dropping) b.KeyDropMode = 1;   // the held key walks off the edge (a drop deeper than a safe fall is still refused)
			b.Steer = true; // a dig step is a tile or two through the passage the dig cut: walked straight, not routed (a route to it wandered 300 tiles in a real cave)
			var w = _walk.Step(b);
			// (agent) the feet on the step itself count as the step reached, also when the walk was aimed at the stand beside it (the step had no floor when it was planned):
			// a body that dropped onto the step was walked at a stand a wall kept it 1 px from, for 150 ticks a step (seg1-036; LEVY_DIGFEET)
			if (DigFeetOn && w == null && _walk.Stand != _next && b.FeetTile == _next && b.Npc.AgentGrounded) { w = AgentActionResult.Success($"on the step ({_next.X},{_next.Y})"); b.Goal = null; SwitchHits.Hit("DIGFEET"); }
			Progress = $"dig step {_steps}, {_mined} blocks mined";
			// (agent) a body held on the lip of the hole under the step by the 2 px of its box over the floor beside it steps off that floor's side, as the executor's hole nudge does on a route
			// (seg1-003: the walk aimed at the hole's centre, the floor beside it held a tree, and the dig stopped there; LEVY_DIGLIP)
			if (DigLipOn && w == null && _walk.Ticks >= 20 && b.FeetTile.Y < _next.Y && b.Npc.AgentGrounded && b.Npc.AgentLipSide() is int lip && lip != 0)
			{
				var ln = b.Npc.NPC; int lipX = lip > 0 ? (int)(ln.position.X / 16f) : (int)Math.Ceiling((ln.position.X + ln.width) / 16f) - 1, lipY = b.FeetTile.Y + 1;
				// (a solid block's edge only: a table or an anvil the body stands on is no lip; seg1-042 was walked back and forth over the anvil beside its step)
				if (TileNav.IsSolid(lipX, lipY) && !Collision.SolidCollision(new Vector2(ln.position.X + lip * 1.5f, ln.position.Y), ln.width, ln.height - 2)) { ln.position.X += lip * 1.5f; SwitchHits.Hit("DIGLIP"); }
			}
			// (agent) a body that has not moved for half a second above a step down, resting on a tile it only partly covers, is not waited on for the whole walk (LEVY_DIGHOLD)
			bool held = false;
			if (DigHoldOn && w == null && _holdTries < 2)
			{
				var nn = b.Npc.NPC;
				if (_walk.Ticks == 30) _holdPos = nn.position;
				else if (_walk.Ticks >= 60 && _walk.Ticks % 15 == 0 && Vector2.Distance(nn.position, _holdPos) < 2f && b.FeetTile.Y < _next.Y && Math.Abs(nn.velocity.Y) < 0.5f && HoldTiles(b, _next.Y).Count > 0) held = true;
			}
			if (w == null && _walk.Ticks < 150 && !held) return null;
			if (AgentLinkLab.On) Tr($"walk to ({_walk.Stand.X},{_walk.Stand.Y}) {(w == null ? "timed out" : w.Ok ? "arrived" : "failed: " + w.Reason)} after {_walk.Ticks} ticks; feet ({b.FeetTile.X},{b.FeetTile.Y}) still {b.Npc.StillReason()}");
			_walk = null; b.Goal = null; _dropping = false; b.KeyDropMode = 0;
			// (agent) on the step the body plants its feet: it arrived with run speed still on it and slid on into the next column while the next piece went down (seg2-006 slid off its bridge's end; LEVY_DIGSTOP)
			if (DigStopOn && w != null && w.Ok && b.Npc.AgentGrounded && Math.Abs(b.Npc.NPC.velocity.X) > 0.1f) { b.Npc.NPC.velocity.X = 0f; SwitchHits.Hit("DIGSTOP"); }
			// the step was not reached and nothing changed (the body cannot get onto it): three times running ends the dig with the reason, instead of planning the same step until the time runs out.
			// An "arrival" that moved nothing (the walk went to the tile the body already stood on, because the step itself had no floor) counts the same (LEVY_DIGSPIN): 12 digs planned that step 401 times in 8 s
			var fe = b.FeetTile; int placed = _stairBlocks + _bridged;
			// (agent) a step below not reached, and the body rests on a tile it covers only in part (a slope's low corner, the corner of the floor it stepped off): that tile is mined and the step walked again,
			// as a player breaks the block caught under a foot (seg1-025, seg1-026: "the step is under water", 4 px over a cleared step; LEVY_DIGHOLD)
			if (DigHoldOn && fe.Y < _next.Y && _holdTries < 2 && Math.Abs(b.Npc.NPC.velocity.Y) < 0.5f && HoldTiles(b, _next.Y) is List<Point> hold && hold.Count > 0)
			{
				_holdTries++; SwitchHits.Hit("DIGHOLD");
				foreach (var p in hold) _todo.Enqueue(p);
				if (AgentLinkLab.On) Tr($"the body rests above the step on {string.Join(" ", hold.ConvertAll(p => $"({p.X},{p.Y})"))}; mining it");
				return null;
			}
			bool same = fe == _lastFeet && _mined == _lastMined && (!DigSpinOn || placed == _lastPlaced);
			if (DigSpinOn && ((same && w != null) || (fe == _lastFeet && _mined == _lastMined && placed != _lastPlaced))) SwitchHits.Hit("DIGSPIN");
			if (same && (w == null || DigSpinOn)) { if (++_samePlans >= 3) return Fail(StuckText(b, fe)); }
			else _samePlans = 0;
			_lastFeet = fe; _lastMined = _mined; _lastPlaced = placed;
			return Plan(b);
		}

		/// <summary>The step's placement (a stair block or a bridge piece): started, or ticked while it runs. True while it is under way (the dig waits for it).</summary>
		private bool PlaceStep(AgentBody b)
		{
			if (_place != null)
			{
				_place.Age++; var pr = _place.Tick(b);
				if (AgentLinkLab.On && DigTraceTicks) { var nn = b.Npc.NPC; int ty = (int)((nn.Bottom.Y + 1f) / 16f); string tl = ""; for (int ux = (int)(nn.position.X / 16f) - 1; ux <= (int)((nn.position.X + nn.width) / 16f) + 1; ux++) { var tt = Main.tile[ux, ty]; tl += $" {ux}:{(tt.HasTile ? tt.TileType.ToString() : "-")}{(tt.IsActuated ? "A" : "")}{(tt.IsHalfBlock ? "H" : "")}{((int)tt.Slope != 0 ? "S" + (int)tt.Slope : "")}"; } Tr($"  placing a{_place.Age}: px {nn.position.X:0.0},{nn.position.Y:0.0} v {nn.velocity.X:0.00},{nn.velocity.Y:0.00} grounded {b.Npc.AgentGrounded} noTC {nn.noTileCollide} noG {nn.noGravity} kin {b.Kinematic != null} row {ty}:{tl}"); }
				if (pr == null && _place.Age < _place.MaxTicks) { Progress = _placeBridge ? "laying a block under the step" : "placing a step"; return true; }
				_place = null; Placed(pr ?? Fail("the placement timed out"));
			}
			else if (_placeAt.HasValue && _walk == null)
			{
				var pa = _placeAt.Value; _placeAt = null;
				if (!TileNav.IsSolid(pa.X, pa.Y) && !(_placeBridge && TileNav.IsFloor(pa.X, pa.Y)))
				{
					_place = new PlaceAction(pa, _placeType); _placeAtLast = pa; var pr = _place.Start(b);
					if (AgentLinkLab.On) { var nn = b.Npc.NPC; int fl = (int)(nn.position.X / 16f), fr = (int)((nn.position.X + nn.width - 1f) / 16f), fb = (int)((nn.Bottom.Y + 1f) / 16f); string under = ""; for (int ux = fl - 1; ux <= fr + 1; ux++) under += TileNav.IsSolid(ux, fb) ? "#" : TileNav.IsFloor(ux, fb) ? "=" : "."; Tr($"place ({pa.X},{pa.Y}){(_placeBridge ? " bridge" : "")} from px {nn.position.X:0.0},{nn.position.Y:0.0} v {nn.velocity.X:0.00},{nn.velocity.Y:0.00} under {fl - 1}..{fr + 1}@{fb} '{under}': {(pr == null ? "started" : pr.Ok ? "done" : "failed: " + pr.Reason)}"); }
					if (pr == null) { Progress = _placeBridge ? "laying a block under the step" : "placing a step"; return true; }
					_place = null; Placed(pr);
				}
			}
			return false;
		}
		private Point? _placeAtLast;
		private static readonly bool DigTraceTicks = Environment.GetEnvironmentVariable("LEVY_DIGTRACETICKS") == "1";
		/// <summary>Lab switch: LEVY_DIGBRIDGEFIRST=0 mines the step's blocks before the bridge piece under it goes down.</summary>
		internal static readonly bool DigBridgeFirstOn = Environment.GetEnvironmentVariable("LEVY_DIGBRIDGEFIRST") != "0";
		/// <summary>The end of a placement under or at the step: a stair block or a bridge piece counted, or the failure kept for the stuck text (a failed stair block makes the step the row under it).</summary>
		private void Placed(AgentActionResult pr)
		{
			if (AgentLinkLab.On && _placeAtLast.HasValue) { var q = _placeAtLast.Value; string row = ""; for (int ux = q.X - 3; ux <= q.X + 1; ux++) row += TileNav.IsSolid(ux, q.Y) ? "#" : TileNav.IsFloor(ux, q.Y) ? "=" : "."; Tr($"placed{(_placeBridge ? " bridge" : "")}: {(pr == null ? "timed out" : pr.Ok ? "ok" : "failed: " + pr.Reason)}; the tile holds {AgentWorld.TileName(q.X, q.Y)}; row {q.Y} x {q.X - 3}..{q.X + 1} '{row}'"); }
			if (pr != null && pr.Ok) { if (_placeBridge) _bridged++; else _stairBlocks++; }
			else if (_placeBridge) _bridgeWhy = pr?.Reason;
			else { _placeAt = null; _next = new Point(_next.X, _next.Y + 1); }
		}

		/// <summary>The slot of what a dig lays under a step over a gap: a solid block (what the dig filled the bag with), else a platform; -1 with neither.</summary>
		internal static int BridgeSlot(AgentBody b)
		{
			int s = PillarUpAction.BlockSlot(b, 0); if (s >= 0) return s;
			for (int i = 0; i < AgentInventory.CursorSlot && i < b.Bag.Length; i++) { var it = b.Bag[i]; if (it != null && !it.IsAir && it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]) return i; }
			return -1;
		}

		/// <summary>Why the body cannot get onto the next step, in plain words (the dig's stuck answer).</summary>
		private string StuckText(AgentBody b, Point fe)
		{
			string why = StepWhy(b, fe, _next);
			return $"dig stuck at ({fe.X},{fe.Y}): the body cannot get onto the next step ({_next.X},{_next.Y}). {why}. {_steps} steps, {_mined} blocks mined{(_bridged > 0 ? $", {_bridged} laid under steps" : "")}. Dig another way (body_dig_hold), or build up a step";
		}

		/// <summary>What stops the body from standing on the step at <paramref name="st"/> from <paramref name="fe"/>: the step's own floor, its room, a gap or a wall between, or the movement's own reason.</summary>
		private string StepWhy(AgentBody b, Point fe, Point st)
		{
			if (!TileNav.InBounds(st.X, st.Y + 1)) return "The step is at the world's edge";
			for (int y = st.Y - 2; y <= st.Y; y++)
				if (TileNav.IsSolid(st.X, y) || TileNav.HasLava(st.X, y))
					return TileNav.HasLava(st.X, y) ? $"Lava fills the step at ({st.X},{y})" : $"{AgentWorld.TileName(st.X, y)} at ({st.X},{y}) fills the step and a dig does not break it";
			if (!TileNav.IsFloor(st.X, st.Y + 1))
			{
				int d = 0; while (d < 40 && TileNav.InBounds(st.X, st.Y + 1 + d) && !TileNav.IsFloor(st.X, st.Y + 1 + d) && !TileNav.HasLava(st.X, st.Y + 1 + d)) d++;
				string drop = d >= 40 ? "a drop of more than 40 tiles" : TileNav.HasLava(st.X, st.Y + 1 + d) ? $"lava {d + 1} tiles down" : $"a drop of {d} tile{(d == 1 ? "" : "s")}";
				string piece = _bridgeWhy != null ? $"; a block under it would not go down ({_bridgeWhy})" : BridgeSlot(b) < 0 ? "; the bag has no block or platform to lay under it" : "";
				return $"The step is open air over {drop}" + piece;
			}
			bool fit = TileNav.IsBodyClear(st.X - 1, st.Y) || TileNav.IsBodyClear(st.X + 1, st.Y);
			if (!fit) return "The step is one tile wide and the body is wider";
			int rise = fe.Y - st.Y;
			if (rise >= 2) return $"The step is {rise} rows up";
			int dir = Math.Sign(st.X - fe.X);
			for (int x = fe.X + dir; dir != 0 && x != st.X; x += dir)
				if (!TileNav.IsFloor(x, fe.Y + 1) && !TileNav.IsFloor(x, st.Y + 1)) return $"A gap with no floor at ({x},{fe.Y + 1}) lies between the body and the step";
			if (AgentWorld.Wet(st.X, st.Y)) return "The step is under water";
			string still = Walker.StuckWords(b.Npc?.StillReason());
			return still != null ? "The walk onto it stopped at " + still : "The walk onto it made no headway";
		}
		private bool _dropping;
		/// <summary>Lab switch: LEVY_DIGDROP=0 stops a dig whose step opens onto a drop, as before.</summary>
		internal static readonly bool SafeDropOn = Environment.GetEnvironmentVariable("LEVY_DIGDROP") != "0";
		/// <summary>The floor the body lands on dropping down column <paramref name="at"/>.X from the step's row: no deeper than a fall it takes unhurt (or into water), no lava.</summary>
		private static bool SafeLanding(AgentBody b, Point at, out Point land, int maxRows = int.MaxValue)
		{
			land = default; var ab = b.Npc.AgentAbilities;
			int safe = ab != null && (ab.NoFallDamage || ab.HasWings) || !SoldierNPC.AgentFallDamageEnabled ? 200 : 25 + (ab?.ExtraFall ?? 0) - 3;
			safe = Math.Min(safe, maxRows);
			for (int d = 0; d <= safe && TileNav.InBounds(at.X, at.Y + d); d++)
			{
				int y = at.Y + d;
				if (TileNav.HasLava(at.X, y)) return false;
				if (TileNav.IsSolid(at.X, y)) return false;
				if (TileNav.IsDeepWater(at.X, y) || TileNav.IsStandable(at.X, y)) { land = new Point(at.X, y); return true; }
			}
			return false;
		}
		/// <summary>The last plans and step walks of the newest dig (the lab reads it per trial; recorded only with the lab on, so a real run builds no trace text).</summary>
		internal static readonly List<string> LastTrace = new();
		private static void Tr(string what) { LastTrace.Add($"t{Main.GameUpdateCount}: {what}"); if (LastTrace.Count > 60) LastTrace.RemoveAt(0); }
		private int _upDir, _samePlans, _lastMined = -1, _lastPlaced, _bridged; private Point _lastFeet = new Point(-1, -1); private bool _placeBridge; private string _bridgeWhy;
		/// <summary>Lab switch: LEVY_DIGBRIDGE=0 leaves a step over a gap as it is (no block or platform laid under it).</summary>
		internal static readonly bool DigBridgeOn = Environment.GetEnvironmentVariable("LEVY_DIGBRIDGE") != "0";
		/// <summary>Lab switch: LEVY_DIGSPIN=0 counts only a walk that timed out toward the dig's "cannot get onto the next step" (an arrival that moved nothing is planned again).</summary>
		internal static readonly bool DigSpinOn = Environment.GetEnvironmentVariable("LEVY_DIGSPIN") != "0";
		/// <summary>Lab switch: LEVY_DIGEDGE=0 counts the body's columns by whole pixels (a fraction of a px into a third column is left out of the shaft).</summary>
		internal static readonly bool DigEdgeOn = Environment.GetEnvironmentVariable("LEVY_DIGEDGE") != "0";
		/// <summary>Lab switch: LEVY_DIGSTOP=0 lets the body keep the speed it arrived on a dig step with.</summary>
		internal static readonly bool DigStopOn = Environment.GetEnvironmentVariable("LEVY_DIGSTOP") != "0";
		/// <summary>Lab switch: LEVY_DIGDROPCAP=0 lets a dig toward a goal level with the feet or above walk off a step into any hole it survives.</summary>
		internal static readonly bool DigDropCapOn = Environment.GetEnvironmentVariable("LEVY_DIGDROPCAP") != "0";
		/// <summary>Lab switch: LEVY_DIGBESIDE=0 keeps "dig down beside the hole" for the rest of the dig once a step chose it.</summary>
		internal static readonly bool DigBesideOn = Environment.GetEnvironmentVariable("LEVY_DIGBESIDE") != "0";
		/// <summary>Lab switch: LEVY_DIGSTEP=0 walks to the nearest stand of a floorless step even when that is where the body already is.</summary>
		internal static readonly bool DigStepOn = Environment.GetEnvironmentVariable("LEVY_DIGSTEP") != "0";
		/// <summary>A tile up to eight columns aside (toward the goal first, else away from the tree at <paramref name="treeX"/>) the body stands on with nothing resting on the blocks under its columns: the dig steps there and goes on (a forest has a tree every few columns).</summary>
		private static bool SideStep(AgentBody b, Point f, int treeX, Point goal, out Point side, out bool drop)
		{
			var inv = b.Inv; int goalX = goal.X; drop = false;
			int first = goalX != f.X ? Math.Sign(goalX - f.X) : (treeX >= f.X ? -1 : 1);
			foreach (int d in new[] { first, -first })
				for (int k = 1; k <= 8; k++)
				{
					int sx = f.X + d * k;
					if (!TileNav.IsBodyClear(sx, f.Y)) break;
					// a column with no floor on the way: toward a goal below, a hole the body drops into unhurt is the step aside (seg1-003: the shaft beside the tree leads down to the goal);
					// otherwise the walk aside would refuse the gap as a drop (seg1-041), and the search stops there
					if (!TileNav.IsFloor(sx, f.Y + 1)) { if (goal.Y > f.Y + 1 && SafeLanding(b, new Point(sx, f.Y), out Point land)) { side = land; drop = true; return true; } break; }
					if (!TileNav.IsStandable(sx, f.Y)) continue;
					bool clear = true;
					for (int x = sx - 1; x <= sx + 1 && clear; x++) if (Resting(new[] { new Point(x, f.Y + 1) }, out _, out _) || (DigAroundOn && Protects(x, f.Y + 1, out _, out _, inv))) clear = false;
					if (clear) { side = new Point(sx, f.Y); return true; }
				}
			side = default; return false;
		}
		/// <summary>Lab switch: LEVY_DIGAROUND=0 stops a dig at furniture in a step's way at once (no step straight down or aside).</summary>
		internal static readonly bool DigAroundOn = Environment.GetEnvironmentVariable("LEVY_DIGAROUND") != "0";
		private int _sideSteps, _holdTries; private Vector2 _holdPos;
		/// <summary>Lab switch: LEVY_DIGLIP=0 leaves a body on the lip of the hole under a dig step where it stands (the walk times out).</summary>
		internal static readonly bool DigLipOn = Environment.GetEnvironmentVariable("LEVY_DIGLIP") != "0";
		/// <summary>Lab switch: LEVY_DIGANCHOR=0 lays only the piece under the step (with nothing beside it to attach to, it never goes down).</summary>
		internal static readonly bool DigAnchorOn = Environment.GetEnvironmentVariable("LEVY_DIGANCHOR") != "0";
		/// <summary>Lab switch: LEVY_DIGEMBED=0 leaves a block the body's own box reaches into as it is (every step assumes the body's columns are clear).</summary>
		internal static readonly bool DigEmbedOn = Environment.GetEnvironmentVariable("LEVY_DIGEMBED") != "0";
		/// <summary>Lab switch: LEVY_DIGFEET=0 counts a dig step reached only at the walk's stand (feet already on the step beside it walk on).</summary>
		internal static readonly bool DigFeetOn = Environment.GetEnvironmentVariable("LEVY_DIGFEET") != "0";
		/// <summary>Lab switch: LEVY_DIGHOLD=0 leaves a slope or a tile corner under the body above a step down as it is (the step is walked at until the dig gives up).</summary>
		internal static readonly bool DigHoldOn = Environment.GetEnvironmentVariable("LEVY_DIGHOLD") != "0";
		/// <summary>The solid tiles the body's box (and the pixel under it) touches, down to the step's row: what holds it above a step down. Not furniture, not a block under a tree, not beside lava.</summary>
		private static List<Point> HoldTiles(AgentBody b, int stepY)
		{
			var n = b.Npc.NPC; var res = new List<Point>();
			int x0 = (int)(n.position.X / 16f), x1 = (int)Math.Ceiling((n.position.X + n.width) / 16f) - 1, y0 = (int)(n.position.Y / 16f), y1 = Math.Min((int)((n.Bottom.Y + 1f) / 16f), stepY);
			for (int x = x0; x <= x1; x++)
				for (int y = y0; y <= y1; y++)
					if (Blocks(x, y) && WorldGen.CanKillTile(x, y) && !Protects(x, y, out _, out _, b.Inv) && !TileNav.HasLava(x, y) && !TileNav.HasLava(x, y - 1)) res.Add(new Point(x, y));
			return res;
		}
		/// <summary>The furniture (or the furniture on or under a block) that keeps the first of <paramref name="todo"/> from being mined by a dig.</summary>
		private static bool FurnitureIn(IEnumerable<Point> todo, AgentBody b, out Point fu)
		{
			foreach (var p in todo) if (Protects(p.X, p.Y, out int fx, out int fy, b.Inv)) { fu = new Point(fx, fy); return true; }
			fu = default; return false;
		}
		/// <summary>Lab switch: LEVY_DIGTREE=0 stops a dig at a block a tree or clutter stands on, as before (vanilla will not break it).</summary>
		internal static readonly bool DigTreeOn = Environment.GetEnvironmentVariable("LEVY_DIGTREE") != "0";
		private Point? _clearAt; private bool _clearing; private int _cleared;
		/// <summary>The first tile of the step's mining that vanilla will not break because a tree, a cactus, a pot or other cave clutter stands on it (<see cref="WorldGen.CanKillTile(int, int)"/>): it and the tile standing on it. Furniture on it is left to the dig's furniture rule.</summary>
		private static bool Resting(IEnumerable<Point> todo, out Point at, out Point top)
		{
			foreach (var p in todo)
			{
				if (!TileNav.InBounds(p.X, p.Y - 1) || !Main.tile[p.X, p.Y].HasTile) continue;
				Tile up = Main.tile[p.X, p.Y - 1];
				if (!up.HasTile || up.TileType == Main.tile[p.X, p.Y].TileType || !(Main.tileAxe[up.TileType] || IsAmbient(up.TileType)) || IsFurniture(p.X, p.Y - 1)) continue;
				if (WorldGen.CanKillTile(p.X, p.Y)) continue;
				at = p; top = new Point(p.X, p.Y - 1); return true;
			}
			at = top = default; return false;
		}
	}

	// =============================================================================================== BridgeTo
	/// <summary>Lays platforms (or the given placeable) along the floor row toward a tile, across a gap, walking onto each as it goes. Every placement is a real <see cref="PlaceAction"/>.</summary>
	internal sealed class BridgeAction : AgentAction
	{
		private readonly Point _goal; private int _type; private int _row = -1, _dir, _laid, _mined; private PlaceAction _place; private Walker _walk; private MineAction _mine;
		public BridgeAction(Point goal, int type) { _goal = goal; _type = type; _auto = type <= 0; }
		private readonly bool _auto;
		/// <summary>Lab switch: LEVY_BRIDGEREFILL=0 ends a bridge whose own pick of platforms runs out (no other platforms or blocks from the bag).</summary>
		internal static readonly bool BridgeRefillOn = Environment.GetEnvironmentVariable("LEVY_BRIDGEREFILL") != "0";
		/// <summary>Lab switch: LEVY_BRIDGEMINE=0 stops a bridge at a block on its row, as before (no mining).</summary>
		internal static readonly bool BridgeMineOn = Environment.GetEnvironmentVariable("LEVY_BRIDGEMINE") != "0";
		public override string Name => "bridge_to";
		public override int MaxTicks => 60 * 300;

		public override AgentActionResult Start(AgentBody b)
		{
			if (_type <= 0)
			{
				for (int i = 0; i < AgentInventory.CursorSlot; i++) { Item it = b.Bag[i]; if (!it.IsAir && it.createTile >= 0 && TileID.Sets.Platforms[it.createTile]) { _type = it.type; break; } }
				if (_type <= 0) return Fail("a bridge needs platforms (or name a block item) in the bag");
			}
			else if (b.Inv.Find(_type) < 0) return Fail("no " + AgentWorld.ItemName(_type) + " in the bag");
			Point f = b.FeetTile;
			if (!b.Npc.AgentGrounded) return Fail("the body is in the air; a bridge starts from where it stands");
			_row = f.Y + 1; _dir = _goal.X >= f.X ? 1 : -1;
			if (_goal.X == f.X) return Fail("the goal is straight above or below; a bridge runs sideways (use DigTo, ClimbRope or platforms by Place)");
			return null;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_place != null)
			{
				_place.Age++;
				var r = _place.Tick(b);
				if (r == null) { Progress = "placing: " + _place.Progress; return null; }
				_place = null;
				if (!r.Ok) return Fail($"bridge stopped after {_laid} pieces: {r.Reason}");
				_laid++;
			}
			if (_mine != null)
			{
				_mine.Age++;
				var r = _mine.Tick(b);
				if (r == null && _mine.Age < _mine.MaxTicks) { Progress = "mining the way: " + _mine.Progress; return null; }
				_mine = null;
				if (r == null || !r.Ok) return Fail($"bridge stopped after {_laid} pieces: {(r == null ? "mining the way timed out" : r.Reason)}");
				_mined++;
			}
			if (_walk != null)
			{
				var r = _walk.Step(b);
				if (r == null && _walk.Ticks < 240) return null;
				_walk = null; b.Goal = null;
				if (r != null && !r.Ok) return Fail($"bridge stopped after {_laid} pieces: can't walk on: {r.Reason}");
			}
			var n = b.Npc.NPC;
			Point f = TileNav.FeetTile(n.Bottom);
			if ((_dir > 0 && f.X >= _goal.X) || (_dir < 0 && f.X <= _goal.X)) return Ok($"bridged to ({_goal.X},{f.Y}) with {_laid} pieces of {AgentWorld.ItemName(_type)}" + (_mined > 0 ? $"; mined {_mined} block{(_mined == 1 ? "" : "s")} in the way" : ""));
			// the first column ahead on the row with no floor
			int gapX = int.MinValue;
			for (int x = f.X + _dir; _dir > 0 ? x <= _goal.X : x >= _goal.X; x += _dir)
			{
				if (TileNav.IsSolid(x, _row - 1) || TileNav.IsSolid(x, _row - 2) || (BridgeMineOn && TileNav.IsSolid(x, _row - 3)))
				{
					// (agent) a block in the way on the bridge's row: a player with a pickaxe mines it and walks on (four bridges stopped at a bump in the floor; LEVY_BRIDGEMINE)
					if (!BridgeMineOn || AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick) < 0) return Fail($"a block at ({x},{_row - 1}) stands in the bridge's way; mine it (DigTo) or bridge on another row");
					for (int y = _row - 3; y <= _row - 1; y++)
						if (TileNav.IsSolid(x, y))
						{
							SwitchHits.Hit("BRIDGEMINE");
							_mine = new MineAction(new Point(x, y), false) { Careful = true };
							var r = _mine.Start(b);
							if (r == null) return null;
							_mine = null;
							if (!r.Ok) return Fail($"a block at ({x},{y}) stands in the bridge's way and cannot be mined: {r.Reason}");
							_mined++; return null;
						}
				}
				if (!TileNav.IsFloor(x, _row)) { gapX = x; break; }
			}
			if (gapX == int.MinValue)
			{
				Point end = new Point(_goal.X, _row - 1);
				if (!TileNav.IsStandable(end.X, end.Y)) return Ok($"bridged {_laid} pieces; the far end at ({end.X},{end.Y}) is not standable");
				_walk = new Walker(end, 0, 0); return null;
			}
			// in reach from here? else walk to the last floor before the gap
			if (AgentWorld.InReach(n.position, gapX, _row) && Math.Abs(gapX - f.X) <= 4)
			{
				// (agent) a bridge that picked the bag's platforms itself goes on with other platforms or blocks when they run out, as a player does (seg1-081: 3 platforms, 3 more pieces needed, a bag of blocks; LEVY_BRIDGEREFILL)
				if (b.Inv.Find(_type) < 0 && _auto && BridgeRefillOn && DigToAction.BridgeSlot(b) is int rs && rs >= 0) { SwitchHits.Hit("BRIDGEREFILL"); _type = b.Bag[rs].type; }
				if (b.Inv.Find(_type) < 0) return Fail($"ran out of {AgentWorld.ItemName(_type)} after {_laid} pieces; {Math.Abs(_goal.X - gapX) + 1} more needed");
				_place = new PlaceAction(new Point(gapX, _row), _type);
				var r = _place.Start(b);
				if (r == null) return null;
				_place = null;
				if (!r.Ok) return Fail($"bridge stopped after {_laid} pieces: {r.Reason}");
				_laid++;
				return null;
			}
			_walk = new Walker(new Point(gapX - _dir, _row - 1), 0, 0);
			Progress = $"{_laid} pieces laid";
			return null;
		}
	}

	// =============================================================================================== BuildUp
	/// <summary>
	/// Climbs the way a player does in a cave or a self-dug shaft, a few tiles a cycle:
	///  1. a platform (or block) already overhead or a ledge within a jump is a STEP: the body walks/jumps onto it, nothing is built;
	///  2. a block in the way overhead (a cave roof, the dirt that sealed the shaft) is MINED with the bag's pickaxe (never a chest, a door or a station);
	///  3. a platform goes just over the head (a platform cannot be placed on the body) where it has something to attach to: a block beside it, or a background wall behind it (the shaft's own side blocks and the cave's walls count);
	///     in open air with neither, a column of platforms is stacked on the floor beside the body first and the step attaches to that;
	///  4. the body jumps up through the platform and lands on it.
	/// Every swing, placement and jump is the body's own mine / place / walk (real <see cref="MineAction"/> and <see cref="PlaceAction"/> from the bag).
	/// </summary>
	internal sealed class BuildUpAction : AgentAction
	{
		private readonly int _tiles; private int _type, _startY, _goalY, _laid, _mined, _stepped, _airTicks; private AgentAction _child; private string _childWhat; private Walker _walk; private string _walkWhat;
		private bool _wantJump, _jumping; private int _jumpTiles, _jumpFrom, _jumpNeed;
		private int _pillarRow = -1, _pillarCol, _pillarFrom, _pillarTicks, _pillars; private bool _pillarPlaced;
		private readonly HashSet<long> _badStep = new(); private int _cycleFails; private string _lastWalkWhy = "";
		public BuildUpAction(int tiles, int type) { _tiles = tiles; _type = type; }
		public override string Name => "build_up";
		public override int MaxTicks => 60 * (60 + 8 * Math.Max(1, _tiles));

		private static bool IsPlatformItem(Item it) => it.createTile >= 0 && TileID.Sets.Platforms[it.createTile];
		private static long K(int x, int y) => ((long)x << 32) | (uint)y;

		public override AgentActionResult Start(AgentBody b)
		{
			if (_tiles < 1 || _tiles > 400) return Fail("build_up climbs 1 to 400 tiles");
			if (_type <= 0)
			{
				for (int i = 0; i < AgentInventory.CursorSlot && _type <= 0; i++) { Item it = b.Bag[i]; if (!it.IsAir && IsPlatformItem(it)) _type = it.type; }
				if (_type <= 0) return Fail("climbing by building needs platforms in the bag (a Wood Platform is made by hand: 1 wood makes 2; recipes item='Wood Platform')");
			}
			else
			{
				int slot = b.Inv.Find(_type); if (slot < 0) return Fail("no " + AgentWorld.ItemName(_type) + " in the bag");
				if (!IsPlatformItem(b.Bag[slot])) return Fail(AgentWorld.ItemName(_type) + " is not a platform");
			}
			Point f = b.FeetTile; _startY = f.Y; _goalY = f.Y - _tiles;
			if (!TileNav.InBounds(f.X, _goalY - 6)) return Fail("the climb would leave the world");
			b.HeldJump = true;   // (agent) its jumps are held jumps (LEVY_HELDJUMP)
			return null;
		}

		private static bool Open(int x, int y) => TileNav.InBounds(x, y) && !TileNav.IsSolid(x, y);
		private static bool IsPlatformAt(int x, int y) => TileNav.InBounds(x, y) && Main.tile[x, y].HasTile && TileID.Sets.Platforms[Main.tile[x, y].TileType];
		/// <summary>A platform placed at (x,y) would attach: a tile or a wall beside / above / below it, or a wall behind it (the same rule the place action uses).</summary>
		private static bool Anchored(int x, int y)
		{
			if (Main.tile[x, y].WallType > 0) return true;
			int[] dx = { -1, 1, 0, 0 }, dy = { 0, 0, -1, 1 };
			for (int k = 0; k < 4; k++) { Tile u = Main.tile[x + dx[k], y + dy[k]]; if (u.HasTile || u.WallType > 0) return true; }
			return false;
		}
		private string Done(AgentBody b) => $"climbed {_startY - b.FeetTile.Y} tiles ({_laid} platforms of {AgentWorld.ItemName(_type)} placed, {_mined} blocks mined, {_stepped} existing steps used, {_pillars} pillar jumps)";
		private string Where(AgentBody b) => $"{_startY - b.FeetTile.Y} tiles up so far";

		/// <summary>Starts a child action; null while it runs, else its result.</summary>
		private AgentActionResult Begin(AgentBody b, AgentAction a, string what)
		{
			var r = a.Start(b);
			if (r == null) { _child = a; _childWhat = what; return null; }
			if (!r.Ok) return Fail($"build_up stopped ({Where(b)}) while {what}: {r.Reason}" + Hint(r.Reason));
			if (a is MineAction) _mined++; else if (a is PlaceAction) _laid++;
			return null;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			if (_child != null)
			{
				_child.Age++;
				var r = _child.Tick(b);
				if (r == null && _child.Age > _child.MaxTicks) r = Fail(_child.Name + " timed out");
				if (r == null) { Progress = _childWhat + ": " + _child.Progress; return null; }
				var c = _child; _child = null;
				if (!r.Ok && c is PlaceAction && r.Reason.Contains("stands in the tile") && _cycleFails <= 6)
				{ _cycleFails++; _lastWalkWhy = r.Reason; _hop = null; return null; } // the body drifted onto the tile it was placing into: plan again from where it stands now
				if (!r.Ok) return Fail($"build_up stopped ({Where(b)}) while {_childWhat}: {r.Reason}" + Hint(r.Reason));
				if (c is MineAction) _mined++; else if (c is PlaceAction) { _laid++; if (_pillarRow >= 0) _pillarPlaced = true; else AfterPlace(b); }
			}
			if (_walk != null)
			{
				// (agent) the walk onto a step never goes down first: a route that drops under the row the walk started from gives the climb's height away (seg2-032: a step 3 tiles to the side was
				// reached by a route down to the cave's floor 7 rows lower, where the walk stood 5 s under a jump it could not make; LEVY_CLIMBNODROP)
				if (ClimbNoDropOn && StepWalkDrops(b)) { SwitchHits.Hit("CLIMBNODROP"); _lastWalkWhy = $"the way onto the step at ({_walk.Stand.X},{_walk.Stand.Y}) went down first"; _walk = null; b.Goal = null; b.Still = true; }
				else
				{
					var r = _walk.Step(b);
					if (r == null && _walk.Ticks < 300) { Progress = _walkWhat; return null; }
					_walk = null; b.Goal = null;
					if (r != null && !r.Ok) { _cycleFails++; _lastWalkWhy = r.Reason; }
				}
			}
			var n = b.Npc.NPC;
			if (_pillarRow >= 0)
			{
				// a pillar jump: leap, and put a platform into the tile the feet just left, as a player does under a roof he cannot reach
				_pillarTicks++;
				b.Still = true; b.Goal = null;
				if (_pillarMulti)
				{
					// (agent) the use button held through the jump: a platform into every row the feet clear while it is in reach (two rows under the feet), each on the one under it, as a player
					// pillars (one platform a jump made an open cave's climb a row a jump: seg2-029; LEVY_PLATMULTI)
					int slot = b.Inv.Find(_type);
					int row = _pillarNext;
					bool placing = slot >= 0 && row >= _goalY + 1 && n.Bottom.Y <= row * 16 - 2 && !TileNav.IsSolid(_pillarCol, row) && !Main.tile[_pillarCol, row].HasTile && AgentWorld.InReach(n.position, _pillarCol, row, b.Bag[slot].tileBoost);
					if (placing)
					{
						if (_platHeld == null || _platHeld.Slot != slot || !_platHeld.Matches(b)) _platHeld = new HeldPlacer(slot, b.Bag[slot]);
						if (_platHeld.Hold(b, new Point(_pillarCol, row))) { _laid++; _pillarPlaced = true; _pillarNext = row - 1; if (row < _pillarRow) SwitchHits.Hit("PLATMULTI"); }
					}
					else _platHeld?.Release(b);
				}
				else if (_child == null && !_pillarPlaced && n.Bottom.Y <= _pillarRow * 16 - 2)
				{
					var pa = new PlaceAction(new Point(_pillarCol, _pillarRow), _type);
					var r = pa.Start(b);
					if (r == null) { _child = pa; _childWhat = $"placing a platform under the feet at ({_pillarCol},{_pillarRow})"; return null; }
					if (r.Ok) { _laid++; _pillarPlaced = true; } else { _pillarPlaced = true; _lastWalkWhy = r.Reason; _cycleFails++; }
				}
				if (b.Npc.AgentGrounded && _pillarTicks > 4)
				{
					if (_pillarMulti && _platHeld != null && !TilePlacer.Drain(b)) return null;   // (the held use runs out before a pickaxe or a new use starts)
					int fy = TileNav.FeetTile(n.Bottom).Y; bool ok = fy <= _pillarFrom - 1; _pillarRow = -1;
					if (ok) { _pillars++; _cycleFails = 0; } else { _cycleFails++; if (_lastWalkWhy == "") _lastWalkWhy = "the pillar jump did not land on the new platform"; }
				}
				else if (_pillarTicks > 240) return Fail($"build_up: the pillar jump never landed ({Where(b)})");
				return null;
			}
			if (!b.Npc.AgentGrounded) { if (++_airTicks > 240) return Fail($"build_up: the body stays in the air ({Where(b)})"); return null; } // let a jump or a fall finish
			_airTicks = 0;
			Point fe = TileNav.FeetTile(n.Bottom);
			if (_jumping)
			{
				_jumping = false;
				if (fe.Y > _jumpFrom - _jumpNeed) { _cycleFails++; _lastWalkWhy = $"a jump from ({fe.X},{_jumpFrom}) reached only {_jumpFrom - fe.Y} tiles up"; } else _cycleFails = 0;
			}
			if (_wantJump)
			{
				_wantJump = false; b.Still = true; b.Goal = null;
				if (b.Npc.AgentJump(_jumpTiles)) { _jumping = true; _jumpFrom = fe.Y; _airTicks = 0; Progress = "jumping up"; return null; }
				_cycleFails++; _lastWalkWhy = "the body could not start a jump";
			}
			return Next(b);
		}

		private string Hint(string why) => why.Contains("attach") ? ". A platform needs a block or a wall beside it" : "";
		/// <summary>Lab switch: LEVY_CLIMBHAZARD=0 lets a climb step beside, or rise into, a tile that hurts on touch (spikes, thorns, a cactus where it hurts).</summary>
		internal static readonly bool ClimbHazardOn = Environment.GetEnvironmentVariable("LEVY_CLIMBHAZARD") != "0";
		/// <summary>A tile that hurts on touch in the body's columns and the one beside each, in the four rows over the head: what a climb from feet row <paramref name="fy"/> rises into
		/// (one beside the body's own rows is left behind as it rises).</summary>
		internal static Point? HazardOver(int lx, int rx, int fy)
		{
			for (int y = fy - 6; y <= fy - 3; y++) for (int x = lx - 1; x <= rx + 1; x++) if (PathSearch.Spike(x, y)) return new Point(x, y);
			return null;
		}

		private AgentActionResult Next(AgentBody b)
		{
			var n = b.Npc.NPC;
			Point f = TileNav.FeetTile(n.Bottom);
			int lx = (int)(n.position.X / 16f), rx = (int)((n.position.X + n.width - 1) / 16f);
			if (f.Y <= _goalY + 1) return Ok(Done(b));
			if (!TileNav.InBounds(f.X, f.Y - 8)) return Fail("build_up reached the top edge of the world");
			if (_cycleFails > 6) return Fail($"build_up made no headway ({Where(b)}): can't get up onto the steps it builds: " + (_lastWalkWhy.Length > 0 ? _lastWalkWhy : $"the jumps from ({f.X},{f.Y}) did not land on them"));   // (a stop always says why)

			// 1. a step already there: a platform overhead, a ledge, the edge of a roof hole within a jump
			int jump = Math.Min(4, b.Npc.AgentAbilities?.JumpTiles ?? 3);
			Point best = default; bool found = false;
			for (int sy = f.Y - 1; sy >= f.Y - jump && !found; sy--)
				for (int dx = 0; dx <= 3 && !found; dx++)
					foreach (int sx in dx == 0 ? new[] { f.X } : new[] { f.X - dx, f.X + dx })
					{
						if (_badStep.Contains(K(sx, sy)) || !TileNav.IsStandable(sx, sy)) continue;
						if (ClimbHazardOn && PathSearch.AHazard(sx, sy)) { SwitchHits.Hit("CLIMBHAZARD"); continue; }   // (agent) not a step beside or on a tile that hurts on touch (real-climb2 climbed into a cactus at the desert's top and died; LEVY_CLIMBHAZARD)
						if (BuStepOn && !StepReachable(f, sx, sy)) { SwitchHits.Hit("BUSTEP"); continue; }   // (a step behind a wall or under an overhang: the walk to it stood 5 s each time, six of them a 30 s stall)
						// (agent) a ledge to the side is no step when the body's own column is open higher up than the ledge's: the climb would leave an open shaft for a nook under rock (seg2-039 left the
						// 4-wide spawn shaft for a vine nook and dug up through dirt beside it; LEVY_CLIMBSTAY)
						if (ClimbStayOn && sx != f.X && OpenAbove(f.X, f.Y, 10) > OpenAbove(sx, sy, 10) + (f.Y - sy)) { SwitchHits.Hit("CLIMBSTAY"); continue; }
						best = new Point(sx, sy); found = true; break;
					}
			if (found)
			{
				_badStep.Add(K(best.X, best.Y)); _stepped++; Tr(b, $"use step {best}");
				if (Math.Abs(best.X - f.X) <= 1 && f.Y - best.Y >= 1) { _wantJump = true; _jumpTiles = f.Y - best.Y + 1; _jumpNeed = f.Y - best.Y - 1 > 0 ? f.Y - best.Y - 1 : 1; Progress = $"jumping up onto the step at ({best.X},{best.Y})"; return null; }
				_walk = new Walker(best, 1, 1); _walkWhat = $"stepping up onto ({best.X},{best.Y})"; _walkFromY = n.Bottom.Y;
				return null;
			}

			// (agent) a tile that hurts on touch beside or over the rows the body rises into: the climb stops there with the reason, instead of climbing into it (LEVY_CLIMBHAZARD)
			if (ClimbHazardOn && HazardOver(lx, rx, f.Y) is Point hz) { SwitchHits.Hit("CLIMBHAZARD"); return Fail($"{AgentWorld.TileName(hz.X, hz.Y)} at ({hz.X},{hz.Y}) is over the climb and hurts on touch ({Where(b)}); climb elsewhere, or clear it first"); }
			// (agent) the 20 px body a few px into the wall of a two-wide shaft (set down on a tile's centre): it slides off the wall, as the pillar does, instead of mining the wall at every row; the wall
			// rows out of the arm's reach also turned every step into a one-row pillar jump (the climb lab's 60-row shaft: a platform a row, 1 row a second; LEVY_BUALIGN)
			if (BuAlignOn && _aligns < 20 && PillarUpAction.AlignShift(n, (int)(n.position.Y / 16f)) is float sh && sh != 0f)
			{ _aligns++; SwitchHits.Hit("BUALIGN"); n.position.X += Math.Sign(sh) * Math.Min(Math.Abs(sh), 2f); n.velocity.X = 0f; return null; }
			_aligns = 0;
			// 2. the head room the next platform and the body on it need: rows f-3 (the platform) to f-6 (the head), both body columns
			int pick = AgentWorld.BestTool(b.Bag, AgentWorld.ToolKind.Pick);
			for (int dy = 3; dy <= 6; dy++)
				for (int x = lx; x <= rx; x++)
				{
					int y = f.Y - dy;
					if (!TileNav.InBounds(x, y)) return Fail("build_up reached the top edge of the world");
					if (TileNav.IsSolid(x, y) || (Main.tile[x, y].HasTile && !Main.tile[x, y].HasUnactuatedTile))
					{
						if (pick < 0) return Fail($"{AgentWorld.TileName(x, y)} at ({x},{y}) is overhead ({Where(b)}); build_up mines it with a pickaxe or drill, and the bag has none: bring one, or climb elsewhere");
						if (DigToAction.Protects(x, y, out int pfx, out int pfy, b.Inv)) return Fail($"{AgentWorld.TileName(pfx, pfy)} at ({pfx},{pfy}) stands on or against the block overhead at ({x},{y}) and build_up does not break furniture; climb beside it ({Where(b)})");
						if (TileNav.HasLava(x, y) || TileNav.HasLava(x, y - 1)) return Fail($"lava at ({x},{y}) just above the climb; stopped ({Where(b)}); block it off or drink Obsidian Skin");
						if (!AgentWorld.InReach(n.position, x, y, b.Bag[pick].tileBoost))
						{
							// the roof is thicker than the arm reaches: rise one tile at a time, a platform into the tile the feet leave (the rows nearer the head were mined first, so the head has room to jump)
							if (b.Inv.Find(_type) < 0) return Fail($"ran out of {AgentWorld.ItemName(_type)} after {_laid} platforms ({Where(b)} of {_tiles})");
							if (!Open(f.X, f.Y - 3) || !Open(f.X, f.Y - 4)) return Fail($"build_up at ({f.X},{f.Y}): {AgentWorld.TileName(x, y)} at ({x},{y}) is out of the arm's reach and the rows over the head are not clear ({Where(b)})");
							StartPillar(b, f, lx, rx);
							return null;
						}
						return Begin(b, new MineAction(new Point(x, y), false) { Careful = true }, $"mining the {AgentWorld.TileName(x, y)} overhead at ({x},{y})");
					}
				}
			// something standing in the platform's spot that is not a platform (a stalactite, a vine, a pot): clear it
			for (int x = lx; x <= rx; x++)
			{
				int y = f.Y - 3; Tile t = Main.tile[x, y];
				if (t.HasTile && !IsPlatformAt(x, y) && !Main.tileCut[t.TileType] && !TileID.Sets.BreakableWhenPlacing[t.TileType] && pick >= 0 && !DigToAction.IsFurniture(x, y))
					return Begin(b, new MineAction(new Point(x, y), false) { Careful = true }, $"clearing {AgentWorld.TileName(x, y)} at ({x},{y})");
			}
			if (b.Inv.Find(_type) < 0) return Fail($"ran out of {AgentWorld.ItemName(_type)} after {_laid} platforms ({Where(b)} of {_tiles})");

			// 3. a platform just over the head, where it attaches
			int py = f.Y - 3;
			var cols = new List<int> { f.X }; for (int x = lx; x <= rx; x++) if (x != f.X) cols.Add(x);
			// (agent) with open air seven rows over the head, the platform goes five rows over the feet, where the body's full jump lands on it: six rows a jump instead of four (LEVY_PLATSTEP)
			if (PlatStepOn && f.Y - 5 > _goalY && OpenOver(lx, rx, f.Y, 7) >= 7 && (b.Npc.AgentAbilities?.JumpTiles ?? 0) >= 6)
				foreach (int x in cols)
				{
					int hy = f.Y - 5;
					if (Main.tile[x, hy].HasTile && !Main.tileCut[Main.tile[x, hy].TileType]) continue;
					if (!Anchored(x, hy) || !AgentWorld.InReach(n.position, x, hy, 0)) continue;
					_stand = new Point(x, f.Y - 6); _tall = true; SwitchHits.Hit("PLATSTEP");
					return Place(b, new Point(x, hy));
				}
			foreach (int x in cols)
			{
				if (Main.tile[x, py].HasTile && !Main.tileCut[Main.tile[x, py].TileType]) continue;
				if (!Anchored(x, py)) continue;
				_stand = new Point(x, f.Y - 4); _tall = false;
				return Place(b, new Point(x, py));
			}
			// open air with nothing to attach to: rise the way a player does on a pillar of platforms (jump, and put a platform into the tile the feet left, which the floor or the platform below holds)
			if (Open(f.X, f.Y - 3) && Open(f.X, f.Y - 4) && StartPillar(b, f, lx, rx)) return null;
			return Fail($"build_up at ({f.X},{f.Y}) ({Where(b)}): nothing to attach a platform to above the body, and no floor beside it to stack a column of platforms on. A player would place a block or platform on the floor beside the body first (body_place), then retry");
		}

		private Point _stand;
		/// <summary>Lab switch: LEVY_CLIMBSTAY=0 lets build_up step sideways onto a ledge whose column is closed lower than the body's own.</summary>
		internal static readonly bool ClimbStayOn = Environment.GetEnvironmentVariable("LEVY_CLIMBSTAY") != "0";
		/// <summary>Rows of open air over the head of a body standing at (x, fy) in both of its columns (x and x+1), counted up to <paramref name="max"/>.</summary>
		internal static int OpenAbove(int x, int fy, int max)
		{
			int n = 0;
			for (int k = 3; k < 3 + max; k++) { if (TileNav.IsSolid(x, fy - k) || TileNav.IsSolid(x + 1, fy - k)) break; n++; }
			return n;
		}
		/// <summary>Rows of open air over the head of a body whose columns are <paramref name="lx"/>..<paramref name="rx"/> standing on feet row <paramref name="fy"/>, counted up to <paramref name="max"/>.</summary>
		private static int OpenOver(int lx, int rx, int fy, int max)
		{
			int n = 0;
			for (int k = 3; k < 3 + max; k++) { bool solid = false; for (int x = lx; x <= rx; x++) if (TileNav.IsSolid(x, fy - k)) solid = true; if (solid) break; n++; }
			return n;
		}
		private bool _tall; private int _aligns;
		/// <summary>Lab switch: LEVY_PLATMULTI=0 puts one platform under the feet a pillar jump (a small jump), the hands emptied between platforms.</summary>
		internal static readonly bool PlatMultiOn = Environment.GetEnvironmentVariable("LEVY_PLATMULTI") != "0";
		private bool _pillarMulti; private int _pillarNext; private HeldPlacer _platHeld;
		/// <summary>Lab switch: LEVY_BUALIGN=0 mines the wall a body overlaps by a few px at every row of a platform climb instead of sliding off it.</summary>
		internal static readonly bool BuAlignOn = Environment.GetEnvironmentVariable("LEVY_BUALIGN") != "0";
		/// <summary>Lab switch: LEVY_PLATSTEP=0 puts each platform three rows over the feet; on, five rows when the air over the body is open that high (a player's full jump lands on it).</summary>
		internal static readonly bool PlatStepOn = Environment.GetEnvironmentVariable("LEVY_PLATSTEP") != "0";
		/// <summary>Lab switch: LEVY_BUSTEP=0 lets build_up walk to any standable tile within a jump as a step, reachable or not.</summary>
		internal static readonly bool BuStepOn = Environment.GetEnvironmentVariable("LEVY_BUSTEP") != "0";
		/// <summary>A step the body can get onto from where it stands: room over its head for the rise, and the columns between clear for its three rows at the step's height.</summary>
		/// <summary>Lab switch: LEVY_CLIMBNODROP=0 lets a climb walk onto a step by a route that goes down first.</summary>
		internal static readonly bool ClimbNoDropOn = Environment.GetEnvironmentVariable("LEVY_CLIMBNODROP") != "0";
		private float _walkFromY;
		/// <summary>The walk onto a step goes more than a row under the row it started from: by the route the planner chose for it, or the body already on its way down.</summary>
		private bool StepWalkDrops(AgentBody b)
		{
			var s = b.Npc; var n = s.NPC;
			if (n.Bottom.Y > _walkFromY + 20f) return true;
			var rt = s.AgentRoute;
			if (rt != null && rt.Usable && Math.Abs(rt.Goal.X - _walk.Stand.X) <= 1 && Math.Abs(rt.Goal.Y - _walk.Stand.Y) <= 1)
				foreach (var p in rt.Pts) if (p.Y > _walkFromY + 20f) return true;
			return false;
		}
		private static bool StepReachable(Point f, int sx, int sy)
		{
			int rise = f.Y - sy;
			for (int k = 1; k <= rise; k++) if (TileNav.IsSolid(f.X, f.Y - 2 - k)) return false;
			int side = Math.Sign(sx - f.X);
			for (int x = f.X + side; side != 0 && x != sx; x += side) if (!TileNav.IsBodyClear(x, sy)) return false;
			return true;
		}
		/// <summary>A pillar jump: leap, and place a platform into the tile the feet left (held by the floor or platform below, or a wall or block beside it).</summary>
		private bool StartPillar(AgentBody b, Point f, int lx, int rx)
		{
			int col = -1;
			for (int pcx = lx; pcx <= rx; pcx++)
				if (Anchored(pcx, f.Y) && (!Main.tile[pcx, f.Y].HasTile || Main.tileCut[Main.tile[pcx, f.Y].TileType])) { col = pcx; if (pcx == f.X) break; }
			if (col < 0) return false;
			_pillarCol = col; _pillarRow = f.Y; _pillarFrom = f.Y; _pillarTicks = 0; _pillarPlaced = false; _lastWalkWhy = ""; _pillarNext = f.Y;
			// open air four rows or more over the head: the full jump, a platform into every row it clears (LEVY_PLATMULTI); under a low roof the small jump and one platform, as before
			_pillarMulti = PlatMultiOn && f.Y - _goalY >= 2 && OpenOver(lx, rx, f.Y, 4) >= 4 && (b.Npc.AgentAbilities?.JumpTiles ?? 0) >= 4;
			Tr(b, $"pillar jump at ({col},{f.Y})" + (_pillarMulti ? " (held use)" : ""));
			if (!b.Npc.AgentJump(_pillarMulti ? b.Npc.AgentAbilities.JumpTiles : 2)) { _pillarRow = -1; _cycleFails++; _lastWalkWhy = "the body could not start a jump"; }
			return true;
		}

		/// <summary>The last decisions of the newest climb (read by the lab when a climb fails).</summary>
		internal static readonly List<string> LastTrace = new();
		private static void Tr(AgentBody b, string what) { var n = b.Npc.NPC; LastTrace.Add($"px={n.position.X / 16f:0.00},py={n.position.Y / 16f:0.00}: {what}"); if (LastTrace.Count > 40) LastTrace.RemoveAt(0); }
		private AgentActionResult Place(AgentBody b, Point at, bool anchorColumn = false)
		{
			Tr(b, (anchorColumn ? "anchor " : "step ") + at);
			var pa = new PlaceAction(at, _type);
			var r = pa.Start(b);
			if (r == null) { _child = pa; _childWhat = anchorColumn ? $"stacking an anchor platform at ({at.X},{at.Y})" : $"placing a platform at ({at.X},{at.Y})"; _hop = anchorColumn ? null : _stand; if (_hop.HasValue) _badStep.Add(K(_hop.Value.X, _hop.Value.Y)); return null; }
			if (!r.Ok) return Fail($"build_up stopped ({_startY - b.FeetTile.Y} tiles up so far): {r.Reason}" + Hint(r.Reason));
			_laid++; if (!anchorColumn) { _wantJump = true; _jumpTiles = _tall ? 6 : 5; _jumpNeed = _tall ? 5 : 3; }
			return null;
		}
		private Point? _hop;

		// after a placed step platform the body jumps up onto it (set by Tick when the place child ends)
		private void AfterPlace(AgentBody b) { if (_hop.HasValue) { _wantJump = true; _jumpTiles = _tall ? 6 : 5; _jumpNeed = _tall ? 5 : 3; _hop = null; } }
	}

	// =============================================================================================== ClimbRope
	/// <summary>Climbs a rope or chain at the body (up for negative tiles, down for positive), as a player holding up or down on it: the body is held on the rope's centre and moved at the player's climb speed.</summary>
	internal sealed class ClimbRopeAction : AgentAction
	{
		private readonly int _tiles; private int _x, _targetY; private bool _on;
		public ClimbRopeAction(int tiles) { _tiles = tiles; }
		public override string Name => "climb_rope";
		public override int MaxTicks => 60 * 60;
		public const float Speed = 3f;

		private static bool Rope(int x, int y) => TileNav.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tileRope[Main.tile[x, y].TileType] && Main.tile[x, y].TileType != TileID.MinecartTrack;
		/// <summary>A rope or chain touches the body (its rectangle and a tile to each side), as climb_rope grabs one.</summary>
		internal static bool Touches(NPC n)
		{
			int lx = (int)(n.position.X / 16f) - 1, rx = (int)((n.position.X + n.width - 1) / 16f) + 1, top = (int)(n.position.Y / 16f), bot = (int)((n.Bottom.Y - 1f) / 16f) + 1;
			for (int x = lx; x <= rx; x++) for (int y = top; y <= bot; y++) if (Rope(x, y)) return true;
			return false;
		}

		public override AgentActionResult Start(AgentBody b)
		{
			if (_tiles == 0) return Fail("climb by a non-zero number of tiles (negative is up)");
			var n = b.Npc.NPC;
			int cx = (int)(n.Center.X / 16f), cy = (int)(n.Center.Y / 16f);
			_x = -1;
			// a player grabs a rope anywhere it touches the body: any rope tile in the body's rectangle (plus a tile to each side), the nearest column to the centre
			int lx = (int)(n.position.X / 16f) - 1, rx = (int)((n.position.X + n.width - 1) / 16f) + 1, top = (int)(n.position.Y / 16f), bot = (int)((n.Bottom.Y - 1f) / 16f) + 1; int bestD = int.MaxValue;
			for (int x = lx; x <= rx; x++) for (int y = top; y <= bot; y++) if (Rope(x, y) && Math.Abs(x - cx) < bestD) { bestD = Math.Abs(x - cx); _x = x; }
			if (_x < 0) return Fail("no rope or chain touches the body (within a tile of its sides, head to feet); walk to a rope (go_to a tile beside it) and call again");
			_targetY = (int)((n.Bottom.Y - 1f) / 16f) + _tiles;
			b.Kinematic = Step;
			return null;
		}

		private bool _exit, _held; private int _exitDir, _exitX, _extra, _hopAt, _hopRow; private string _end;
		private bool Step(SoldierNPC s)
		{
			var n = s.NPC;
			if (!_on) { _on = true; n.noGravity = true; }
			n.noGravity = true; s.AgentFallReset(); // a body on a rope has no fall under way (a player's fall counts from where it lets go)
			if (_exit) { n.velocity = new Vector2(_exitDir * 2f, 0f); return true; }
			int dir = Math.Sign(_tiles);
			n.velocity = new Vector2(0f, _held ? 0f : dir * Speed);
			n.position.X = Centre(n);
			return true;
		}

		/// <summary>The rope's centre, moved off the middle of the tile when a wall beside it would overlap the body (a shaft two tiles wide), as the rope-up hold does.</summary>
		private float Centre(NPC n)
		{
			float cx = _x * 16 + 8; int r0 = (int)(n.position.Y / 16f), r1 = (int)((n.Bottom.Y - 1f) / 16f); bool wl = false, wr = false;
			for (int y = r0; y <= r1; y++) { if (TileNav.IsSolid(_x - 1, y)) wl = true; if (TileNav.IsSolid(_x + 1, y)) wr = true; }
			if (n.width / 2f > 8f) { if (wl && !wr) cx = _x * 16 + n.width / 2f + 0.5f; else if (wr && !wl) cx = (_x + 1) * 16 - n.width / 2f - 0.5f; }
			return cx - n.width / 2f;
		}

		/// <summary>Ground to step onto beside the rope at the feet row (or a row or two below it), within three columns, with the body rows clear on the way: the column, or int.MinValue.</summary>
		private int ExitColumn(int fy, out int dir, out int row)
		{
			dir = 0; row = fy;
			for (int k = 1; k <= 3; k++)
				foreach (int sd in new[] { -1, 1 })
				{
					int x = _x + sd * k;
					for (int dy = -1; dy <= 2; dy++)
					{
						if (!TileNav.IsStandable(x, fy + dy)) continue;
						int r0 = Math.Min(fy, fy + dy) - 2, r1 = Math.Min(fy, fy + dy); bool clear = true;   // the body's rows at the height it steps over at
						for (int m = 1; m <= k && clear; m++) for (int r = r0; r <= r1; r++) if (TileNav.IsSolid(_x + sd * m, r)) clear = false;
						if (clear) { dir = sd; row = fy + dy; return x; }
					}
				}
			return int.MinValue;
		}

		public override AgentActionResult Tick(AgentBody b)
		{
			var n = b.Npc.NPC;
			int feet = (int)((n.Bottom.Y - 1) / 16f);
			int dir = Math.Sign(_tiles);
			if (_hopAt > 0)
			{
				// a hop off the rope's top onto ground a row up: done when the body stands again
				if (Age - _hopAt > 4 && b.Npc.AgentGrounded && n.velocity.Y >= 0f) return feet <= _hopRow ? Ok(_end + $", hopped off onto the ground at ({(int)(n.Center.X / 16f)},{feet})") : Fail(_end + $"; the hop off the rope toward ({_exitX},{_hopRow}) fell short, now at ({(int)(n.Center.X / 16f)},{feet})");
				if (Age - _hopAt < 30) n.velocity.X = _exitDir * 2.5f;
				Progress = "hopping off the rope";
				return null;
			}
			if (_exit)
			{
				// stepping off sideways at the top: let go once the body is over the ground it steps onto
				int cxT = (int)(n.Center.X / 16f);
				if ((_exitDir > 0 ? n.position.X >= _exitX * 16 - 2 : n.position.X + n.width <= (_exitX + 1) * 16 + 2) || Math.Abs(cxT - _x) > 4) { b.Kinematic = null; n.noGravity = false; n.velocity.X = 0f; return Ok(_end + $", stepped off onto the ground at ({_exitX},{feet})"); }
				if (Age > MaxTicks - 30) { b.Kinematic = null; n.noGravity = false; return Fail(_end + ", could not step off the rope"); }
				Progress = "stepping off the rope";
				return null;
			}
			Progress = $"on the rope at y={feet}, going to {_targetY}";
			string end = null;
			if ((dir < 0 && feet <= _targetY) || (dir > 0 && feet >= _targetY)) end = $"climbed to ({_x},{feet})";
			else
			{
				int lead = dir < 0 ? (int)(n.position.Y / 16f) - 0 : (int)(n.Bottom.Y / 16f);
				if (!Rope(_x, lead) && !Rope(_x, lead + (dir < 0 ? 1 : -1))) end = $"reached the {(dir < 0 ? "top" : "bottom")} of the rope at ({_x},{feet})";
				else if (TileNav.IsSolid(_x, dir < 0 ? (int)((n.position.Y - 2) / 16f) : (int)((n.Bottom.Y + 2) / 16f))) end = $"a block stops the climb at ({_x},{feet})";
			}
			if (end == null) return null;
			_held = true;
			// going down: the body stands at the bottom (or lets go a short way over the floor). Going up: a player steps off onto the ground beside the rope; with none, the body cannot stay on the rope once the climb ends
			if (dir > 0 || TileNav.IsFloor(_x, feet + 1) || TileNav.IsStandable((int)(n.Center.X / 16f), feet)) return Ok(end);
			int ex = ExitColumn(feet, out int ed, out int erow);
			if (ex != int.MinValue && erow < feet && (Rope(_x, erow - 1) || Rope(_x, erow - 2)) && _extra++ < 3) { _targetY = erow; _held = false; return null; } // the ground beside is a row up: climb that row first
			if (ex != int.MinValue && erow < feet) { b.Kinematic = null; n.noGravity = false; n.velocity = new Vector2(ed * 2.5f, -6.5f); _hopAt = Math.Max(1, Age); _hopRow = erow; _exitDir = ed; _exitX = ex; _end = end; return null; } // ground a row up and no rope above: a hop off the rope onto it, as a player jumps off a rope's top
			if (ex != int.MinValue) { _exit = true; _exitDir = ed; _exitX = ex; _end = end; return null; }
			return Fail(end + $"; no ground within 3 tiles of the rope to step onto at that height, so the body let go and drops (climb to a height with ground beside the rope, or place a block or platform beside it first)");
		}

		public override void Cleanup(AgentBody b) { var n = b.Npc; if (n != null) { n.NPC.noGravity = false; if (n.NPC.velocity.Y < 0f) n.NPC.velocity.Y = 0f; n.AgentFallReset(); } }
	}
}

namespace Levy.Common.Agents.Body
{
	// =============================================================================================== Interact with a tile (right-click)
	/// <summary>
	/// A player's right-click on a tile, through vanilla's own Player.TileInteractionsCheck on the dummy: doors open and shut, levers and switches fire their wires, buff stations (Crystal Ball, Ammo Box,
	/// Sharpening Station, Bewitching Table, War Table, Slice of Cake) give their buff (carried to the body), a mod tile's RightClick runs. Walks within reach first.
	/// </summary>
	internal sealed class InteractAction : AgentAction
	{
		private readonly Point _t; private Walker _w;
		public static long Interactions;
		public InteractAction(Point t) { _t = t; }
		public override string Name => "interact";
		public override int MaxTicks => 60 * 60;
		public override AgentActionResult Start(AgentBody b)
		{
			if (!WorldGen.InWorld(_t.X, _t.Y, 2)) return Fail("the tile is outside the world");
			if (!Main.tile[_t.X, _t.Y].HasTile) return Fail($"nothing to interact with at ({_t.X},{_t.Y})");
			if (AgentWorld.InReach(b.Npc.NPC.position, _t.X, _t.Y)) return Use(b);
			if (!AgentWorld.StandFor(b.Npc.NPC.Bottom, _t.X, _t.Y, 0, false, out Point st)) return Fail($"no place to stand within reach of ({_t.X},{_t.Y})");
			_w = new Walker(st, 0, 0);
			return null;
		}
		public override AgentActionResult Tick(AgentBody b)
		{
			var r = _w.Step(b);
			if (r == null) { Progress = "walking within reach"; return null; }
			if (!r.Ok) return Fail("can't get within reach: " + r.Reason);
			return Use(b);
		}
		private AgentActionResult Use(AgentBody b)
		{
			Tile t = Main.tile[_t.X, _t.Y];
			string what = AgentWorld.TileName(_t.X, _t.Y);
			int type0 = t.TileType; short fx0 = t.TileFrameX, fy0 = t.TileFrameY;
			var buffs0 = new HashSet<int>(); var n = b.Npc.NPC; for (int i = 0; i < n.buffType.Length; i++) if (n.buffType[i] > 0) buffs0.Add(n.buffType[i]);
			var o = AgentFrame.Run(b, null, _t, 0, d =>
			{
				d.tileInteractAttempted = true; d.releaseUseTile = true; d.controlUseTile = true;
				d.TileInteractionsCheck(_t.X, _t.Y);
				d.tileInteractAttempted = false; d.controlUseTile = false;
			});
			if (!o.Ok) return Fail("the body's hands are busy (no free player slot); try again");
			Interactions++;
			if (Main.netMode == NetmodeID.Server) NetMessage.SendTileSquare(-1, _t.X, _t.Y, 4);
			var gained = new List<string>(); for (int i = 0; i < n.buffType.Length; i++) if (n.buffType[i] > 0 && !buffs0.Contains(n.buffType[i])) gained.Add(Lang.GetBuffName(n.buffType[i]));
			Tile t2 = Main.tile[_t.X, _t.Y];
			string changed = !t2.HasTile ? "it is gone" : t2.TileType != type0 ? "it became " + AgentWorld.TileName(_t.X, _t.Y) : (t2.TileFrameX != fx0 || t2.TileFrameY != fy0) ? "it changed state" : null;
			return Ok($"used {what} at ({_t.X},{_t.Y})" + (changed != null ? ": " + changed : "") + (gained.Count > 0 ? "; buff " + string.Join(", ", gained) : "") + (changed == null && gained.Count == 0 ? " (nothing visible happened)" : ""));
		}
	}
}

namespace Levy.Common.Agents.Body
{
	/// <summary>The housing query: vanilla's own room check (WorldGen.StartRoomCheck, RoomNeeds) on the room around a tile, with what is missing named.</summary>
	internal sealed class HousingAction : AgentAction
	{
		private readonly Point _t;
		public HousingAction(Point t) { _t = t; }
		public override string Name => "housing_query";
		public override AgentActionResult Tick(AgentBody b) => Ok("done");
		public override AgentActionResult Start(AgentBody b) => Query(_t);

		/// <summary>The exact tiles behind a failed room check: a gap in the frame (open tiles with no house wall that touch the walled room), tiles with no house wall behind them, or too few tiles. Reads the world as the housing menu does.</summary>
		private static string Locate(Point start)
		{
			try
			{
				static bool Blocks(int x, int y) { if (!WorldGen.InWorld(x, y, 1)) return true; Tile t = Main.tile[x, y]; return t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType]; }
				static bool HouseWall(int x, int y) { int w = Main.tile[x, y].WallType; return w > 0 && w < Main.wallHouse.Length && Main.wallHouse[w]; }
				if (Blocks(start.X, start.Y)) return $"; the query tile ({start.X},{start.Y}) is inside {AgentWorld.TileName(start.X, start.Y)}: query a tile inside the room";
				const int Cap = 900;
				var seen = new HashSet<long> { ((long)start.X << 32) | (uint)start.Y }; var q = new Queue<Point>(); q.Enqueue(start); var region = new List<Point>();
				while (q.Count > 0 && region.Count < Cap)
				{
					var p = q.Dequeue(); region.Add(p);
					foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
					{
						int nx = p.X + d.X, ny = p.Y + d.Y; if (Blocks(nx, ny)) continue;
						if (seen.Add(((long)nx << 32) | (uint)ny)) q.Enqueue(new Point(nx, ny));
					}
				}
				bool leaked = region.Count >= Cap || q.Count > 0;
				var noWall = region.Where(p => !HouseWall(p.X, p.Y)).ToList();
				string tiles(IEnumerable<Point> l) { var a = l.OrderBy(p => Math.Abs(p.X - start.X) + Math.Abs(p.Y - start.Y)).Take(6).ToList(); return string.Join(", ", a.Select(p => $"({p.X},{p.Y})")); }
				if (leaked)
				{
					var gap = noWall.Where(p => new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) }.Any(d => seen.Contains((((long)(p.X + d.X)) << 32) | (uint)(p.Y + d.Y)) && HouseWall(p.X + d.X, p.Y + d.Y))).ToList();
					return gap.Count > 0 ? $"; open at {tiles(gap)} (a missing block, platform or door in the frame, or a missing wall behind an open tile: place it there)" : "; the room is open to the outside and no walled part was found: build a closed frame around the query tile";
				}
				if (noWall.Count > 0) return $"; {noWall.Count} of the room's {region.Count} tiles have no house wall behind them, e.g. {tiles(noWall)} (place a wall there)";
				if (region.Count < 60) return $"; the room has only {region.Count} open tiles, 60 are needed";
			}
			catch (Exception) { }
			return "";
		}

		/// <summary>The housing query itself (also the agent link's build script's final check): Ok = valid housing, Fail names what is missing.</summary>
		public static AgentActionResult Query(Point _t)
		{
			if (!WorldGen.InWorld(_t.X, _t.Y, 12)) return AgentActionResult.Fail("the tile is outside the world");
			bool room = WorldGen.StartRoomCheck(_t.X, _t.Y);
			if (!room) return AgentActionResult.Fail($"not valid housing: {WorldGen.roomCheckFailureReason}{Locate(_t)} (a room needs a closed frame of blocks, doors or platforms, background walls throughout, 60+ tiles in all)");
			bool needs = WorldGen.RoomNeeds(NPCID.Guide);
			if (!needs)
			{
				var miss = new List<string>();
				foreach (var f in new[] { ("roomChair", "a chair"), ("roomTable", "a table or other flat surface"), ("roomTorch", "a light source"), ("roomDoor", "a door") })
					if (typeof(WorldGen).GetField(f.Item1, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) is bool v && !v) miss.Add(f.Item2);
				return AgentActionResult.Fail("the room is enclosed but is missing " + (miss.Count > 0 ? string.Join(", ", miss) : "a comfort item"));
			}
			return AgentActionResult.Success($"valid housing: an enclosed room with a chair, a table, a light and a door");
		}
	}
}
