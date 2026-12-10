using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// build(template, x, y, ...) / build_room(...): places a structure tile by tile through the body's Place action, walking within reach of each spot.
	/// Templates (x,y = the bottom-left floor tile, structures grow up and to the right):
	///   room   (w=16, h=3..4 inside, the height a standing body reaches the ceiling at; block, wall, door, chair, table, torch item names; door_side left|right, default the more open side): a house a town NPC accepts (frame, back wall, door, chair, table, light); checked with the housing query at the end.
	///          The way out stays open: the frame leaves the door gap, the inside is furnished through it, the body then steps outside and places the door last. Ground that stands in the room or in the door gap is mined away (a pickaxe in the bag); ground already standing where a frame block goes counts as that block;
	///   bridge (length=60; item=Wood Platform; campfire_every, lantern_every): a flat platform bridge;
	///   arena  (length=100, rows=4, spacing=8; item=Wood Platform; campfire_every=30, lantern_every=30): stacked platform rows for a boss fight;
	///   tiles  ("tiles": [[dx, dy, "Item Name" | itemId], ...]): any template the agent writes.
	/// Before starting it checks the bag holds what the template needs and finishes with the shortfall if not.
	/// </summary>
	public sealed class BuildScript : BodyScript
	{
		public string DefaultTemplate = "room";
		private List<(Point P, int Item, bool Wall)> _todo = new();
		private readonly Dictionary<long, string> _why = new(); private int _lastSpot = -1, _round; private long _waitUntil;
		private int _placed, _skipped, _i; private string _template; private Point _origin; private string _missing;
		// a room: the frame spots (solid ground there counts as built), the tiles to dig out first, the door and where the body leaves by
		private readonly HashSet<Point> _frame = new(); private readonly List<Point> _clear = new(); private int _ci, _cleared, _clearFail;
		private string _warning;
		private bool _isRoom, _exited; private Point _doorTile; private int _doorItem, _ds, _x0, _x1, _yF, _yC; private string _exitNote = "";

		public override void Begin()
		{
			base.Begin(); LootPots = LootChests = LootCrystals = false;
			_template = ((string)Args["template"] ?? DefaultTemplate).ToLowerInvariant();
			var p = A.Position ?? Vector2.Zero;
			_origin = new Point((int?)Args["x"] ?? (int)(p.X / 16) + 2, (int?)Args["y"] ?? (int)(p.Y / 16) + 1);
			switch (_template)
			{
				case "room": case "house": Room(); break;
				case "bridge": Row(_origin.Y, (int?)Args["length"] ?? 60); Extras(_origin.Y - 1, (int?)Args["length"] ?? 60); break;
				case "arena":
					{
						int len = (int?)Args["length"] ?? 100, rows = (int?)Args["rows"] ?? 4, sp = (int?)Args["spacing"] ?? 8;
						for (int r = 0; r < rows; r++) { Row(_origin.Y - r * sp, len); }
						Extras(_origin.Y - 1, len);
						break;
					}
				case "tiles":
					foreach (var t in (JArray)Args["tiles"] ?? new JArray())
					{
						var a = (JArray)t; int it = ItemOf(a[2]); var ex = Sample(it);
						_todo.Add((new Point(_origin.X + (int)a[0], _origin.Y + (int)a[1]), it, ex != null && ex.createWall > 0 && ex.createTile < 0));
					}
					break;
				default: throw new ArgumentException("build: unknown template '" + _template + "' (room, bridge, arena, tiles)");
			}
			// the bag must hold what the plan still uses: what is already standing counts as built, so a rerun asks only for the rest
			var need = _todo.Where(t => !Done(t)).GroupBy(t => t.Item).Select(g => (Item: g.Key, N: g.Count())).ToList();
			var lack = new List<string>();
			foreach (var (it, n) in need)
			{
				int have = 0; var bag = A.Body?.Bag; if (bag != null) foreach (var i in bag) if (!StatusBuilder.Empty(i) && i.type == it) have += i.stack;
				if (have < n) lack.Add($"{n - have} more {Lang.GetItemNameValue(it)}");
			}
			if (lack.Count > 0) _missing = "needs " + string.Join(", ", lack);
			if (_warning != null) Note = _warning;
		}

		public override JObject Describe() { var d = base.Describe(); if (_warning != null) d["warning"] = _warning; return d; }

		/// <summary>After a valid house: who could move in and how (the assign step is a body action, nothing happens by itself).</summary>
		private string AssignHint()
		{
			var homeless = new List<string>();
			for (int i = 0; i < Main.maxNPCs; i++) { var n = Main.npc[i]; if (n.active && n.townNPC && n.homeless && n.type != NPCID.OldMan) homeless.Add($"{n.GivenOrTypeName} (npc_index {i})"); }
			var at = new Point(_origin.X + 3, _origin.Y - 2);
			return homeless.Count > 0 ? $"; NEXT: move someone in with body_assign_room npc_index=<one of: {string.Join(", ", homeless.Take(6))}> tile=[{at.X},{at.Y}]"
				: $"; NEXT: when a townsperson is in the world without a home (status lists them), body_assign_room npc_index=<its index> tile=[{at.X},{at.Y}] moves it in";
		}

		private static bool Built(Point p, int it, bool wall)
		{
			if (!Terraria.WorldGen.InWorld(p.X, p.Y, 1)) return false;
			Tile t = Main.tile[p.X, p.Y]; var ex = Sample(it);
			return wall ? t.WallType != 0 && ex != null && t.WallType == ex.createWall : t.HasTile && ex != null && t.TileType == ex.createTile;
		}

		/// <summary>Solid ground or a block (not a platform) stands in the tile.</summary>
		private static bool Solid(int x, int y) { if (!Terraria.WorldGen.InWorld(x, y, 1)) return false; Tile t = Main.tile[x, y]; return t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]; }
		/// <summary>A spot is done when it is built, or (a room's frame) when solid ground already stands there.</summary>
		private bool Done((Point P, int Item, bool Wall) t) => Built(t.P, t.Item, t.Wall) || (_frame.Contains(t.P) && !t.Wall && Solid(t.P.X, t.P.Y));

		private static string SpotName(Point p, int it) => $"{Lang.GetItemNameValue(it)} at ({p.X},{p.Y})";

		private void Room()
		{
			int w = (int?)Args["w"] ?? 16, h = (int?)Args["h"] ?? 4; // 16 x 4 inside: 64 tiles; 3 is the door's height, 4 is the highest ceiling a standing body reaches from the floor
			if (h < 3 || h > 4) throw new ArgumentException($"build_room: h must be 3 or 4 (got {h}): the door is 3 tall and a body standing on the floor reaches 4 tiles up to the ceiling; for a taller room build the walls with build/tiles in stages (body_build_up climbs)");
			if (w < 4) throw new ArgumentException($"build_room: w must be at least 4 (got {w})");
			if (w * h < 60) _warning = $"WARNING: a {w} x {h} room has {w * h} open tiles inside and a town NPC needs at least 60 (the housing check refuses it: RoomIsTooSmall). Make it w x h >= 60, for example w=15 h=4 (60) or the default 16 x 4 (64); it will be built as asked";
			int block = Arg("block", "Wood"), wall = Arg("wall", "Wood Wall"), door = Arg("door", "Wooden Door");
			int chair = Arg("chair", "Wooden Chair"), table = Arg("table", "Work Bench"), torch = Arg("torch", "Torch");
			int x0 = _origin.X, yF = _origin.Y, x1 = x0 + w + 1, yC = yF - h - 1; // outer frame: floor row yF, ceiling row yC, side columns x0 and x1
			_isRoom = true; _x0 = x0; _x1 = x1; _yF = yF; _yC = yC; _doorItem = door;
			// the door goes on one side; the body must be able to walk in and out through that side's gap while the rest is built
			int ds = DoorSide(x0, x1, yF, door);
			_ds = ds; int doorX = ds < 0 ? x0 : x1, farX = ds < 0 ? x1 : x0, inward = -ds; // inward = the direction from the door into the room
			_doorTile = new Point(doorX, yF - 2);
			// dig out what stands in the way: the door gap, the tile column in front of it, and the ground that rises into the room (frame spots keep their solid ground, the inside does not)
			for (int y = yF - 3; y <= yF - 1; y++) { if (Solid(doorX, y)) _clear.Add(new Point(doorX, y)); if (Solid(doorX + ds, y)) _clear.Add(new Point(doorX + ds, y)); }
			for (int k = 1; k < w + 1; k++) for (int y = yF - 1; y > yC; y--) { int x = doorX + inward * k; if (Solid(x, y)) _clear.Add(new Point(x, y)); } // column by column from the door: the body (3 tall) always has a corridor to stand in
			void Frame(int x, int y) { _frame.Add(new Point(x, y)); Add(x, y, block); }
			// every block goes next to one already placed (the game refuses a floating block): the floor from the door side to the far side, the far wall up, the ceiling back across, the door side's wall above the gap
			for (int k = 0; k <= w + 1; k++) Frame(doorX + inward * k, yF);
			for (int y = yF - 1; y >= yC; y--) Frame(farX, y);
			for (int k = w; k >= 0; k--) Frame(doorX + inward * k, yC);
			for (int y = yC + 1; y < yF - 3; y++) Frame(doorX, y);
			if (wall > 0) for (int x = x0 + 1; x < x1; x++) for (int y = yC + 1; y < yF; y++) _todo.Add((new Point(x, y), wall, true));
			if (chair > 0) _todo.Add((new Point(doorX + inward * 2, yF - 1), chair, false));
			if (table > 0) _todo.Add((new Point(doorX + inward * 4, yF - 1), table, false));
			if (torch > 0) _todo.Add((new Point(farX - inward * 2, yC + 2), torch, false));
			if (door > 0) _todo.Add((_doorTile, door, false));     // last: the body steps out through the gap first, then closes it from outside
		}

		/// <summary>-1 = the door in the left column, +1 = the right. Asked for by door_side; else the side that already has a door; else the side with less ground in the way (door gap and the column in front of it); else the side the body stands on.</summary>
		private int DoorSide(int x0, int x1, int yF, int door)
		{
			string want = ((string)Args["door_side"])?.Trim().ToLowerInvariant();
			if (want == "left" || want == "west") return -1; if (want == "right" || want == "east") return 1;
			if (!string.IsNullOrEmpty(want)) throw new ArgumentException("build_room: door_side must be left or right");
			var d = Sample(door);
			if (d != null && d.createTile >= 0) for (int y = yF - 3; y <= yF - 1; y++) { if (Main.tile[x0, y].HasTile && Main.tile[x0, y].TileType == d.createTile) return -1; if (Main.tile[x1, y].HasTile && Main.tile[x1, y].TileType == d.createTile) return 1; }
			int Blocked(int xDoor, int xOut) { int n = 0; for (int y = yF - 3; y <= yF - 1; y++) { if (Solid(xDoor, y)) n++; if (Solid(xOut, y)) n++; } return n; }
			int l = Blocked(x0, x0 - 1), r = Blocked(x1, x1 + 1);
			if (l != r) return l < r ? -1 : 1;
			var p = A.Position; return p.HasValue && p.Value.X / 16f > (x0 + x1) / 2f ? 1 : -1;
		}

		/// <summary>Where the body stands outside the door: two tiles out from the door column, on the first ground below the gap.</summary>
		private Point OutsideSpot()
		{
			int x = (_ds < 0 ? _x0 : _x1) + _ds * 2;
			for (int y = _yF - 4; y < _yF + 12; y++) if (!Solid(x, y) && Solid(x, y + 1)) return new Point(x, y);
			return new Point(x, _yF);
		}
		private bool InsideRoom(Vector2 pos) { int tx = (int)(pos.X / 16f), ty = (int)(pos.Y / 16f); return tx > _x0 && tx < _x1 && ty > _yC && ty < _yF; }

		/// <summary>Step out of the room through the door gap (a door already standing is opened by walking into it).</summary>
		private AgentActionResult LeaveRoom(IAgentBody b)
		{
			if (!InsideRoom(b.Position)) { _exitNote = "outside"; return AgentActionResult.Success("already outside"); }
			var r = b.GoTo(OutsideSpot(), true);
			if (!r.Ok) _exitNote = "could not leave: " + r.Reason;
			return r;
		}
		/// <summary>An item argument: absent or true = the default, false = leave it out (0), else a name or id.</summary>
		private int Arg(string key, string dflt) { var t = Args[key]; if (t == null || t.Type == JTokenType.Null || (t.Type == JTokenType.Boolean && (bool)t)) return ItemOf(dflt); if (t.Type == JTokenType.Boolean) return 0; return ItemOf(t); }
		private void Row(int y, int len) { int it = ItemOf(Args["item"] ?? "Wood Platform"); for (int x = _origin.X; x < _origin.X + len; x++) Add(x, y, it); }
		private void Extras(int y, int len)
		{
			int ce = (int?)Args["campfire_every"] ?? (_template == "arena" ? 30 : 0), le = (int?)Args["lantern_every"] ?? (_template == "arena" ? 30 : 0);
			if (ce > 0) { int it = ItemOf("Campfire"); for (int x = _origin.X + ce / 2; x < _origin.X + len; x += ce) _todo.Add((new Point(x, y), it, false)); }
			if (le > 0) { int it = ItemOf("Heart Lantern"); for (int x = _origin.X + le; x < _origin.X + len; x += le) _todo.Add((new Point(x, y - 6), it, false)); }
		}
		private void Add(int x, int y, int item) => _todo.Add((new Point(x, y), item, false));

		private static Item Sample(int type) { if (type <= 0) return null; var i = new Item(); i.SetDefaults(type); return i; }

		/// <summary>An item by id or by (case-insensitive) name.</summary>
		public static int ItemOf(JToken t)
		{
			if (t == null) return 0;
			if (t.Type == JTokenType.Integer) return (int)t;
			if (t.Type != JTokenType.String) throw new ArgumentException($"an item must be a name or an id, got {t.Type.ToString().ToLowerInvariant()} {t}");
			string s = ((string)t).Trim();
			if (int.TryParse(s, out int id)) return id;
			foreach (var kv in ContentSamples.ItemsByType) if (string.Equals(kv.Value.Name, s, StringComparison.OrdinalIgnoreCase)) return kv.Key;
			throw new ArgumentException("no item named '" + s + "'");
		}

		public override string Step(IAgentBody body)
		{
			if (_missing != null) { string m = _missing; _missing = null; Finish("stuck", "the bag " + m + " for the " + _template); return null; }
			if (RunPlan(body)) return null;
			// the spot just worked on: if it is still not built, remember why (the body's own refusal, or what stands in the tile)
			if (_lastSpot >= 0 && _lastSpot < _todo.Count)
			{
				var (lp, li, lw) = _todo[_lastSpot];
				if (!Done((lp, li, lw))) _why[Key(lp.X, lp.Y) ^ li] = Why(body, lp);
				_lastSpot = -1;
			}
			while (_ci < _clear.Count)
			{
				var q = _clear[_ci++]; if (!Solid(q.X, q.Y)) continue;
				var qt = q;
				Enqueue($"go near ({qt.X},{qt.Y}) to dig it out", b => Vector2.Distance(b.Position / 16f, qt.ToVector2()) <= 4 ? AgentActionResult.Success("in reach") : b.GoNear(qt, 3, true));
				Enqueue($"mine ({qt.X},{qt.Y})", b => { var r = b.Mine(qt); if (r.Ok) { _cleared++; Progressed(); } else _clearFail++; return r; });
				return null;
			}
			for (;;)
			{
				while (_i < _todo.Count)
				{
					var (p, it, wall) = _todo[_i]; _lastSpot = _i; _i++;
					if (Done((p, it, wall))) { _skipped++; _lastSpot = -1; _why.Remove(Key(p.X, p.Y) ^ it); continue; }
					if (_isRoom && !_exited && it == _doorItem && p == _doorTile) { _exited = true; _i--; _lastSpot = -1; Enqueue("step out of the room", LeaveRoom); return null; } // the door is last: the body is outside before it closes
					var pt = p; int item = it;
					Enqueue($"go near ({pt.X},{pt.Y})", b => Vector2.Distance(b.Position / 16f, pt.ToVector2()) <= 5 ? AgentActionResult.Success("in reach") : b.GoNear(pt, 4, true));
					Enqueue($"place {Lang.GetItemNameValue(item)} at ({pt.X},{pt.Y})", b => { var r = b.Place(pt, item); if (r.Ok) { _placed++; Progressed(); } return r; });
					return null;
				}
				// a pass is done: what is still open (a town NPC in the tile, a drop on it, a late refusal) is retried after a short wait, a few times
				var open = _spotsAll().Where(t => !Done(t)).ToList();
				if (open.Count == 0 || _round >= 4) break;
				if (_waitUntil == 0) { _waitUntil = Main.GameUpdateCount + 120; }
				if (Main.GameUpdateCount < _waitUntil) return null;
				_waitUntil = 0; _round++;
				_todo = open; _i = 0; Note = $"retrying {open.Count} open spots (round {_round})";
			}
			if (_isRoom && !_exited) { _exited = true; Enqueue("step out of the room", LeaveRoom); return null; } // a room built without a door item still ends with the body outside
			string house = "";
			if (_template == "room" || _template == "house") { house = "; housing: " + HousingQuery(_origin.X + 3, _origin.Y - 2); if (HousingValid(_origin.X + 3, _origin.Y - 2)) house += AssignHint(); else if (_warning != null) house += "; " + _warning; }
			string where = "";
			if (_isRoom) { var bp = A.Position; where = bp.HasValue ? $"; body at ({(int)(bp.Value.X / 16f)},{(int)(bp.Value.Y / 16f)}), {(InsideRoom(bp.Value) ? "INSIDE the room" : "outside the room")}, door on the {(_ds < 0 ? "left" : "right")} at ({_doorTile.X},{_doorTile.Y})" + (_exitNote.StartsWith("could") ? " (" + _exitNote + ")" : "") : ""; if (_clear.Count > 0) where += $"; dug out {_cleared} of {_clear.Count} ground tiles" + (_clearFail > 0 ? $" ({_clearFail} refused: a pickaxe in the bag lets the body dig)" : ""); }
			var left = _spotsAll().Where(t => !Done(t)).ToList();
			string still = left.Count == 0 ? "" : $"; {left.Count} spots still open: " + string.Join(" | ", left.Take(6).Select(t => SpotName(t.P, t.Item) + " (" + (_why.TryGetValue(Key(t.P.X, t.P.Y) ^ t.Item, out var w) ? w : "not tried") + ")")) + (left.Count > 6 ? " | ..." : "");
			return $"{_template} built at ({_origin.X},{_origin.Y}): {_placed} placed, {_skipped} already there" + still + house + where + RefusalSummary();
		}

		private List<(Point P, int Item, bool Wall)> _all;
		private List<(Point P, int Item, bool Wall)> _spotsAll() => _all ??= new List<(Point P, int Item, bool Wall)>(_todo);

		/// <summary>Why a spot is not built: the body's last refusal, plus any creature standing in the tile.</summary>
		private static string Why(IAgentBody body, Point p)
		{
			string r = body.LastResult != null && !body.LastResult.Ok ? body.LastResult.Reason : "";
			var rect = new Rectangle(p.X * 16, p.Y * 16, 16, 16);
			for (int i = 0; i < Main.maxNPCs; i++) { var m = Main.npc[i]; if (m.active && m.life > 0 && m.Hitbox.Intersects(rect)) return $"{m.GivenOrTypeName} stands in the tile" + (r.Length > 0 ? "; " + r : ""); }
			for (int i = 0; i < Main.maxPlayers; i++) if (Main.player[i].active && Main.player[i].Hitbox.Intersects(rect)) return "a player stands in the tile";
			return r.Length > 0 ? (r.Length > 160 ? r.Substring(0, 160) : r) : "the placement did not take";
		}

		public override string Progress() => $"{_template}: {_i}/{_todo.Count} spots done ({_placed} placed){(Refusals > 0 ? $", {Refusals} refused" : "")}{RefusalSummary()}";

		/// <summary>The housing query a player gets from the housing menu: whether (x,y) is in a valid house, and if not, why. One implementation, the body's.</summary>
		public static bool HousingValid(int x, int y) { try { return Body.HousingAction.Query(new Point(x, y)).Ok; } catch (Exception) { return false; } }
		public static string HousingQuery(int x, int y)
		{
			try { return Body.HousingAction.Query(new Point(x, y)).Reason; }
			catch (Exception e) { return "housing check failed: " + e.Message; }
		}
	}
}
