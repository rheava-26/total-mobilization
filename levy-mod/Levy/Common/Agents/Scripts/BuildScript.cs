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
	///   room   (w=16, h=4 inside, a body can reach its ceiling from the floor; block, wall, door, chair, table, torch item names): a house a town NPC accepts (frame, back wall, door, chair, table, light); checked with the housing query at the end;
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
			var need = _todo.Where(t => !Built(t.P, t.Item, t.Wall)).GroupBy(t => t.Item).Select(g => (Item: g.Key, N: g.Count())).ToList();
			var lack = new List<string>();
			foreach (var (it, n) in need)
			{
				int have = 0; var bag = A.Body?.Bag; if (bag != null) foreach (var i in bag) if (!StatusBuilder.Empty(i) && i.type == it) have += i.stack;
				if (have < n) lack.Add($"{n - have} more {Lang.GetItemNameValue(it)}");
			}
			if (lack.Count > 0) _missing = "needs " + string.Join(", ", lack);
		}

		private static bool Built(Point p, int it, bool wall)
		{
			if (!Terraria.WorldGen.InWorld(p.X, p.Y, 1)) return false;
			Tile t = Main.tile[p.X, p.Y]; var ex = Sample(it);
			return wall ? t.WallType != 0 && ex != null && t.WallType == ex.createWall : t.HasTile && ex != null && t.TileType == ex.createTile;
		}

		private static string SpotName(Point p, int it) => $"{Lang.GetItemNameValue(it)} at ({p.X},{p.Y})";

		private void Room()
		{
			int w = (int?)Args["w"] ?? 16, h = (int?)Args["h"] ?? 4; // 16 x 4 inside: 64 tiles, and the ceiling is within a standing body's reach (a taller room needs scaffolding the script does not build)
			int block = Arg("block", "Wood"), wall = Arg("wall", "Wood Wall"), door = Arg("door", "Wooden Door");
			int chair = Arg("chair", "Wooden Chair"), table = Arg("table", "Work Bench"), torch = Arg("torch", "Torch");
			int x0 = _origin.X, yF = _origin.Y, x1 = x0 + w + 1, yC = yF - h - 1; // outer frame: floor row yF, ceiling row yC, side columns x0 and x1
			// every block goes next to one already placed (the game refuses a floating block): floor, right wall up, ceiling across, then the left wall DOWN from the ceiling, leaving a 3-tall door gap at the floor
			for (int x = x0; x <= x1; x++) { Add(x, yF, block); }
			for (int y = yF - 1; y > yC; y--) Add(x1, y, block);
			for (int x = x1; x >= x0; x--) Add(x, yC, block);
			for (int y = yC + 1; y < yF - 3; y++) Add(x0, y, block);
			if (wall > 0) for (int x = x0 + 1; x < x1; x++) for (int y = yC + 1; y < yF; y++) _todo.Add((new Point(x, y), wall, true));
			if (door > 0) _todo.Add((new Point(x0, yF - 2), door, false));     // a door's middle tile
			if (chair > 0) _todo.Add((new Point(x0 + 2, yF - 1), chair, false));
			if (table > 0) _todo.Add((new Point(x0 + 4, yF - 1), table, false));
			if (torch > 0) _todo.Add((new Point(x1 - 2, yC + 2), torch, false));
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
				if (!Built(lp, li, lw)) _why[Key(lp.X, lp.Y) ^ li] = Why(body, lp);
				_lastSpot = -1;
			}
			for (;;)
			{
				while (_i < _todo.Count)
				{
					var (p, it, wall) = _todo[_i]; _lastSpot = _i; _i++;
					if (Built(p, it, wall)) { _skipped++; _lastSpot = -1; _why.Remove(Key(p.X, p.Y) ^ it); continue; }
					var pt = p; int item = it;
					Enqueue($"go near ({pt.X},{pt.Y})", b => Vector2.Distance(b.Position / 16f, pt.ToVector2()) <= 5 ? AgentActionResult.Success("in reach") : b.GoNear(pt, 4));
					Enqueue($"place {Lang.GetItemNameValue(item)} at ({pt.X},{pt.Y})", b => { var r = b.Place(pt, item); if (r.Ok) { _placed++; Progressed(); } return r; });
					return null;
				}
				// a pass is done: what is still open (a town NPC in the tile, a drop on it, a late refusal) is retried after a short wait, a few times
				var open = _spotsAll().Where(t => !Built(t.P, t.Item, t.Wall)).ToList();
				if (open.Count == 0 || _round >= 4) break;
				if (_waitUntil == 0) { _waitUntil = Main.GameUpdateCount + 120; }
				if (Main.GameUpdateCount < _waitUntil) return null;
				_waitUntil = 0; _round++;
				_todo = open; _i = 0; Note = $"retrying {open.Count} open spots (round {_round})";
			}
			string house = "";
			if (_template == "room" || _template == "house") house = "; housing: " + HousingQuery(_origin.X + 3, _origin.Y - 2);
			var left = _spotsAll().Where(t => !Built(t.P, t.Item, t.Wall)).ToList();
			string still = left.Count == 0 ? "" : $"; {left.Count} spots still open: " + string.Join(" | ", left.Take(6).Select(t => SpotName(t.P, t.Item) + " (" + (_why.TryGetValue(Key(t.P.X, t.P.Y) ^ t.Item, out var w) ? w : "not tried") + ")")) + (left.Count > 6 ? " | ..." : "");
			return $"{_template} built at ({_origin.X},{_origin.Y}): {_placed} placed, {_skipped} already there" + still + house + RefusalSummary();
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
