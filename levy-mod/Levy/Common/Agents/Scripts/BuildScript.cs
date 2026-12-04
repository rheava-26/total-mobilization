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
	///   room   (w=10, h=6 inside; block, wall, door, chair, table, torch item names): a house a town NPC accepts (frame, back wall, door, chair, table, light); checked with the housing query at the end;
	///   bridge (length=60; item=Wood Platform; campfire_every, lantern_every): a flat platform bridge;
	///   arena  (length=100, rows=4, spacing=8; item=Wood Platform; campfire_every=30, lantern_every=30): stacked platform rows for a boss fight;
	///   tiles  ("tiles": [[dx, dy, "Item Name" | itemId], ...]): any template the agent writes.
	/// Before starting it checks the bag holds what the template needs and finishes with the shortfall if not.
	/// </summary>
	public sealed class BuildScript : BodyScript
	{
		public string DefaultTemplate = "room";
		private readonly List<(Point P, int Item, bool Wall)> _todo = new();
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
			// the bag must hold what the plan uses
			var need = _todo.GroupBy(t => t.Item).Select(g => (Item: g.Key, N: g.Count())).ToList();
			var lack = new List<string>();
			foreach (var (it, n) in need)
			{
				int have = 0; var bag = A.Body?.Bag; if (bag != null) foreach (var i in bag) if (!StatusBuilder.Empty(i) && i.type == it) have += i.stack;
				if (have < n) lack.Add($"{n - have} more {Lang.GetItemNameValue(it)}");
			}
			if (lack.Count > 0) _missing = "needs " + string.Join(", ", lack);
		}

		private void Room()
		{
			int w = (int?)Args["w"] ?? 10, h = (int?)Args["h"] ?? 6;
			int block = ItemOf(Args["block"] ?? "Wood"), wall = ItemOf(Args["wall"] ?? "Wood Wall"), door = ItemOf(Args["door"] ?? "Wooden Door");
			int chair = ItemOf(Args["chair"] ?? "Wooden Chair"), table = ItemOf(Args["table"] ?? "Work Bench"), torch = ItemOf(Args["torch"] ?? "Torch");
			int x0 = _origin.X, yF = _origin.Y, x1 = x0 + w + 1, yC = yF - h - 1; // outer frame: floor row yF, ceiling row yC, side columns x0 and x1
			for (int x = x0; x <= x1; x++) { Add(x, yF, block); }
			for (int y = yF - 1; y > yC; y--) { if (y < yF - 3) Add(x0, y, block); Add(x1, y, block); } // left wall leaves a 3-tall door gap at the floor
			for (int x = x0; x <= x1; x++) Add(x, yC, block);
			for (int x = x0 + 1; x < x1; x++) for (int y = yC + 1; y < yF; y++) _todo.Add((new Point(x, y), wall, true));
			_todo.Add((new Point(x0, yF - 2), door, false));     // a door's middle tile
			_todo.Add((new Point(x0 + 2, yF - 1), chair, false));
			_todo.Add((new Point(x0 + 4, yF - 1), table, false));
			_todo.Add((new Point(x1 - 2, yC + 2), torch, false));
		}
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
			string s = ((string)t).Trim();
			if (int.TryParse(s, out int id)) return id;
			foreach (var kv in ContentSamples.ItemsByType) if (string.Equals(kv.Value.Name, s, StringComparison.OrdinalIgnoreCase)) return kv.Key;
			throw new ArgumentException("no item named '" + s + "'");
		}

		public override string Step(IAgentBody body)
		{
			if (_missing != null) { string m = _missing; _missing = null; Finish("stuck", "the bag " + m + " for the " + _template); return null; }
			if (RunPlan(body)) return null;
			while (_i < _todo.Count)
			{
				var (p, it, wall) = _todo[_i++];
				Tile t = Main.tile[p.X, p.Y];
				var ex = Sample(it);
				bool already = wall ? t.WallType != 0 && ex != null && t.WallType == ex.createWall : t.HasTile && ex != null && t.TileType == ex.createTile;
				if (already) { _skipped++; continue; }
				var pt = p; int item = it;
				Enqueue($"go near ({pt.X},{pt.Y})", b => Vector2.Distance(b.Position / 16f, pt.ToVector2()) <= 5 ? AgentActionResult.Success("in reach") : b.GoNear(pt, 4));
				Enqueue($"place {Lang.GetItemNameValue(item)} at ({pt.X},{pt.Y})", b => { var r = b.Place(pt, item); if (r.Ok) { _placed++; Progressed(); } return r; });
				return null;
			}
			string house = "";
			if (_template == "room" || _template == "house") house = "; housing: " + HousingQuery(_origin.X + 3, _origin.Y - 2);
			return $"{_template} built at ({_origin.X},{_origin.Y}): {_placed} placed, {_skipped} already there" + house;
		}

		public override string Progress() => $"{_template}: {_i}/{_todo.Count} spots done ({_placed} placed){(Refusals > 0 ? $", {Refusals} refused" : "")}";

		/// <summary>The housing query a player gets from the housing menu: whether (x,y) is in a valid house, and if not, why.</summary>
		public static string HousingQuery(int x, int y)
		{
			try
			{
				if (!WorldGen.StartRoomCheck(x, y)) return "not a valid house: " + RoomFail();
				if (!WorldGen.RoomNeeds(0)) return "not a valid house: missing " + Missing();
				return "a valid house";
			}
			catch (Exception e) { return "housing check failed: " + e.Message; }
		}
		private static string RoomFail() => WorldGen.numRoomTiles < 60 ? "too small or not enclosed" : WorldGen.numRoomTiles > 750 ? "too large" : "not enclosed (walls, blocks or a background wall missing)";
		private static bool Flag(string name)
		{
			var f = typeof(WorldGen).GetField(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
			return f == null || (bool)f.GetValue(null);
		}
		private static string Missing()
		{
			var l = new List<string>();
			if (!Flag("roomTorch")) l.Add("a light source"); if (!Flag("roomDoor")) l.Add("a door"); if (!Flag("roomChair")) l.Add("a chair"); if (!Flag("roomTable")) l.Add("a table");
			return l.Count > 0 ? string.Join(", ", l) : "something";
		}
	}
}
