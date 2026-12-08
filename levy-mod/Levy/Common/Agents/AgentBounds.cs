using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents
{
	/// <summary>
	/// A leash: where a script or a long walk or dig may take the body. Every field is optional; a script's own "bounds" argument overrides the agent-level default (set_bounds) field by field.
	///   box {x_min, x_max, y_min, y_max} (tiles; any subset) or [x0, y0, x1, y1]
	///   max_distance N + from: "start" (default: where the script began) | "home" | [x, y] | a person's name (follows them)
	///   avoid_biomes [..] / allow_biomes [..]: corruption, crimson, hallow, jungle, snow, desert, mushroom, dungeon, ocean, underworld, sky, forest, caves
	///   max_depth N: tiles below the row where the script began;  max_drop N: the tallest fall (open rows) a route or a dig may take
	///   max_path_ratio R + path_slack S: a walk's route may be at most R x the straight distance + S tiles (default 3 and 40; 0 turns the cap off)
	/// A script that would leave the bounds stops (explore and the other searchers never pick a target outside them) and says which bound it hit.
	/// </summary>
	public sealed class Bounds
	{
		public const string Vocabulary = "bounds fields: box {x_min,x_max,y_min,y_max} or [x0,y0,x1,y1]; max_distance (tiles) with from (\"start\" | \"home\" | [x,y] | a person's name); avoid_biomes / allow_biomes (corruption, crimson, hallow, jungle, snow, desert, mushroom, dungeon, ocean, underworld, sky, forest, caves); max_depth (tiles below where you started); max_drop (tallest fall in tiles); max_path_ratio and path_slack (a walk's route may be at most ratio x the straight distance + slack tiles; ratio 0 = no cap). Also clear:true.";
		public const double DefaultPathRatio = 3.0; public const int DefaultPathSlack = 40;
		private static readonly string[] Known = { "box", "x_min", "x_max", "y_min", "y_max", "max_distance", "from", "avoid_biomes", "allow_biomes", "max_depth", "max_drop", "max_path_ratio", "path_slack", "clear" };

		public int? XMin, XMax, YMin, YMax, MaxDepth, MaxDrop, PathSlack;
		public double? MaxDist, PathRatio;
		public string From; public Point? FromPt;
		public HashSet<string> Avoid, Allow;
		/// <summary>Where the script began (feet tile); set by <see cref="Bind"/>.</summary>
		public Point Start; public bool Bound;

		public bool Empty => XMin == null && XMax == null && YMin == null && YMax == null && MaxDist == null && MaxDepth == null && MaxDrop == null && PathRatio == null && PathSlack == null && (Avoid == null || Avoid.Count == 0) && (Allow == null || Allow.Count == 0);

		public static Bounds Parse(JToken t, string where = "bounds")
		{
			var b = new Bounds();
			if (t == null || t.Type == JTokenType.Null) return b;
			if (t.Type == JTokenType.String) { string s = ((string)t).Trim(); if (s == "" || s == "none" || s == "off") return b; throw new ArgumentException($"{where}: give an object. {Vocabulary}"); }
			if (!(t is JObject o)) throw new ArgumentException($"{where}: give an object. {Vocabulary}");
			foreach (var p in o.Properties()) if (!Known.Contains(p.Name)) throw new ArgumentException($"{where}: unknown field '{p.Name}'. {Vocabulary}");
			if (o["box"] is JArray ba && ba.Count == 4) { b.XMin = Math.Min((int)ba[0], (int)ba[2]); b.XMax = Math.Max((int)ba[0], (int)ba[2]); b.YMin = Math.Min((int)ba[1], (int)ba[3]); b.YMax = Math.Max((int)ba[1], (int)ba[3]); }
			else if (o["box"] is JObject bo) { b.XMin = (int?)bo["x_min"]; b.XMax = (int?)bo["x_max"]; b.YMin = (int?)bo["y_min"]; b.YMax = (int?)bo["y_max"]; }
			else if (o["box"] != null) throw new ArgumentException($"{where}: box is {{x_min,x_max,y_min,y_max}} or [x0,y0,x1,y1]");
			b.XMin ??= (int?)o["x_min"]; b.XMax ??= (int?)o["x_max"]; b.YMin ??= (int?)o["y_min"]; b.YMax ??= (int?)o["y_max"];
			if (b.XMin > b.XMax || b.YMin > b.YMax) throw new ArgumentException($"{where}: the box is empty (min above max)");
			b.MaxDist = (double?)o["max_distance"]; b.MaxDepth = (int?)o["max_depth"]; b.MaxDrop = (int?)o["max_drop"]; b.PathRatio = (double?)o["max_path_ratio"]; b.PathSlack = (int?)o["path_slack"];
			var f = o["from"];
			if (f is JArray fa && fa.Count >= 2) { b.FromPt = new Point((int)fa[0], (int)fa[1]); b.From = "point"; }
			else if (f != null && f.Type == JTokenType.String) b.From = ((string)f).Trim();
			else if (f != null && f.Type != JTokenType.Null) throw new ArgumentException($"{where}: from is \"start\", \"home\", [x,y] or a person's name");
			if (b.From != null && b.MaxDist == null) throw new ArgumentException($"{where}: from needs max_distance");
			b.Avoid = Names(o["avoid_biomes"], where); b.Allow = Names(o["allow_biomes"], where);
			return b;
		}

		private static HashSet<string> Names(JToken t, string where)
		{
			if (t == null || t.Type == JTokenType.Null) return null;
			var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			IEnumerable<string> src = t is JArray a ? a.Select(x => (string)x) : ((string)t).Split(',');
			foreach (var s in src) { string n = Canon((s ?? "").Trim()); if (n.Length == 0) continue; if (!BiomeNames.Contains(n)) throw new ArgumentException($"{where}: unknown biome '{s}'; known: {string.Join(", ", BiomeNames)}"); l.Add(n); }
			return l;
		}
		private static string Canon(string s)
		{
			s = s.ToLowerInvariant();
			return s switch { "evil" => "corruption", "corrupt" => "corruption", "ice" => "snow", "tundra" => "snow", "glowing mushroom" => "mushroom", "hell" => "underworld", "space" => "sky", "beach" => "ocean", "cave" => "caves", "cavern" => "caves", "caverns" => "caves", _ => s };
		}
		public static readonly string[] BiomeNames = { "corruption", "crimson", "hallow", "jungle", "snow", "desert", "mushroom", "dungeon", "ocean", "underworld", "sky", "forest", "caves" };

		/// <summary>This (the agent's default) with <paramref name="over"/> (a script's or a call's) laid on top, field by field. A clear:true in over drops the default.</summary>
		public Bounds Over(Bounds over, bool clear = false)
		{
			var r = clear ? new Bounds() : (Bounds)MemberwiseClone();
			if (over == null) return r;
			if (over.XMin != null) r.XMin = over.XMin; if (over.XMax != null) r.XMax = over.XMax; if (over.YMin != null) r.YMin = over.YMin; if (over.YMax != null) r.YMax = over.YMax;
			if (over.MaxDist != null) { r.MaxDist = over.MaxDist; r.From = over.From; r.FromPt = over.FromPt; }
			if (over.MaxDepth != null) r.MaxDepth = over.MaxDepth; if (over.MaxDrop != null) r.MaxDrop = over.MaxDrop; if (over.PathRatio != null) r.PathRatio = over.PathRatio; if (over.PathSlack != null) r.PathSlack = over.PathSlack;
			if (over.Avoid != null) r.Avoid = over.Avoid; if (over.Allow != null) r.Allow = over.Allow;
			return r;
		}
		public static Bounds Merge(Bounds def, Bounds over, bool clear = false) => (def ?? new Bounds()).Over(over, clear);

		/// <summary>Anchors "start" (and a max_depth) at the body's feet now.</summary>
		public Bounds Bind(Agent a)
		{
			var c = (Bounds)MemberwiseClone(); var f = a?.Body?.FeetTile; c.Start = f ?? Point.Zero; c.Bound = true; return c;
		}

		private Point? Centre(Agent a, out string label)
		{
			label = "";
			switch ((From ?? "start").ToLowerInvariant())
			{
				case "start": case "me": label = "where you started"; return Start;
				case "point": label = $"({FromPt.Value.X},{FromPt.Value.Y})"; return FromPt;
				case "home":
				case "spawn":
					label = "home";
					if (a?.Body is AgentBody ab) { var v = UseItemAction.HomeOf(ab, out _); return new Point((int)(v.X / 16f), (int)(v.Y / 16f)); }
					return new Point(Main.spawnTileX, Main.spawnTileY);
				default:
					label = From;
					var p = AgentPeople.Find(From); if (p != null) return p.Tile;
					var ag = AgentRegistry.ById(From) ?? AgentRegistry.Snapshot().FirstOrDefault(x => string.Equals(x.Name, From, StringComparison.OrdinalIgnoreCase));
					if (ag?.Position != null) return new Point((int)(ag.Position.Value.X / 16f), (int)(ag.Position.Value.Y / 16f));
					return null;
			}
		}

		/// <summary>Why the tile (x,y) is outside the bounds, or null when it is inside. <paramref name="path"/> skips the biome rules for tiles the route only crosses nowhere.</summary>
		public string Violation(Agent a, int x, int y)
		{
			if (XMin != null && x < XMin) return $"x {x} is west of your box edge x_min {XMin}";
			if (XMax != null && x > XMax) return $"x {x} is east of your box edge x_max {XMax}";
			if (YMin != null && y < YMin) return $"y {y} is above your box edge y_min {YMin}";
			if (YMax != null && y > YMax) return $"y {y} is below your box edge y_max {YMax}";
			if (MaxDist != null)
			{
				var c = Centre(a, out string lab);
				if (c != null) { double d = Math.Sqrt((double)(x - c.Value.X) * (x - c.Value.X) + (double)(y - c.Value.Y) * (y - c.Value.Y)); if (d > MaxDist) return $"({x},{y}) is {d:0} tiles from {lab}, more than max_distance {MaxDist:0.#}"; }
			}
			if (MaxDepth != null && y > Start.Y + MaxDepth) return $"y {y} is {y - Start.Y} tiles below where you started, more than max_depth {MaxDepth}";
			if ((Avoid != null && Avoid.Count > 0) || (Allow != null && Allow.Count > 0))
			{
				var bs = BiomesAt(x, y);
				if (Avoid != null) foreach (var n in bs) if (Avoid.Contains(n)) return $"({x},{y}) is in the {n}, which you avoid";
				if (Allow != null && Allow.Count > 0 && !bs.Any(Allow.Contains)) return $"({x},{y}) is in the {string.Join("/", bs)}, not one of your allowed biomes ({string.Join(", ", Allow)})";
			}
			return null;
		}
		/// <summary>The bounds in force for a body action of this body (the running script's, the call's, else the agent default); null when none.</summary>
		public static Bounds For(IAgentBody b) => b == null ? null : AgentRegistry.ByLevy(b.LevyId)?.ActiveBounds;
		public static readonly Bounds None = new Bounds();
		public bool Allows(Agent a, int x, int y) => Violation(a, x, y) == null;
		public bool Allows(Agent a, Point p) => Violation(a, p.X, p.Y) == null;

		public double RatioOrDefault => PathRatio ?? DefaultPathRatio;
		public int SlackOrDefault => PathSlack ?? DefaultPathSlack;
		/// <summary>The longest route (in tiles) allowed between two points that are <paramref name="straight"/> tiles apart; infinity when the cap is off.</summary>
		public double PathCap(double straight) => RatioOrDefault <= 0 ? double.PositiveInfinity : RatioOrDefault * straight + SlackOrDefault;

		public JObject Describe()
		{
			var o = new JObject();
			if (XMin != null || XMax != null || YMin != null || YMax != null) o["box"] = new JObject { ["x_min"] = XMin, ["x_max"] = XMax, ["y_min"] = YMin, ["y_max"] = YMax };
			if (MaxDist != null) { o["max_distance"] = MaxDist; o["from"] = From == "point" ? new JArray(FromPt.Value.X, FromPt.Value.Y) : (JToken)(From ?? "start"); }
			if (Avoid != null && Avoid.Count > 0) o["avoid_biomes"] = new JArray(Avoid);
			if (Allow != null && Allow.Count > 0) o["allow_biomes"] = new JArray(Allow);
			if (MaxDepth != null) o["max_depth"] = MaxDepth; if (MaxDrop != null) o["max_drop"] = MaxDrop;
			o["max_path_ratio"] = RatioOrDefault; o["path_slack"] = SlackOrDefault;
			return o;
		}

		// ---------------------------------------------------------------- biome of a tile, from the tiles themselves
		/// <summary>The named biomes around a tile (17 x 17 tiles sampled every 2), always at least one (forest on the surface, caves below).</summary>
		public static List<string> BiomesAt(int x, int y)
		{
			var l = new List<string>();
			int cor = 0, cri = 0, hal = 0, jg = 0, mud = 0, sn = 0, sa = 0, mu = 0, du = 0;
			for (int dx = -8; dx <= 8; dx += 2)
				for (int dy = -8; dy <= 8; dy += 2)
				{
					int tx = x + dx, ty = y + dy; if (tx < 1 || ty < 1 || tx >= Main.maxTilesX - 1 || ty >= Main.maxTilesY - 1) continue;
					Tile t = Main.tile[tx, ty];
					if (t.HasTile)
					{
						ushort ty2 = t.TileType;
						if (TileID.Sets.Crimson[ty2]) cri++; else if (TileID.Sets.Corrupt[ty2]) cor++; else if (TileID.Sets.Hallow[ty2]) hal++;
						else if (ty2 == TileID.JungleGrass || ty2 == TileID.LihzahrdBrick) jg++;
						else if (ty2 == TileID.Mud) mud++;
						else if (ty2 == TileID.SnowBlock || ty2 == TileID.IceBlock || ty2 == TileID.CorruptIce || ty2 == TileID.FleshIce || ty2 == TileID.HallowedIce) sn++;
						else if (ty2 == TileID.Sand || ty2 == TileID.HardenedSand || ty2 == TileID.Sandstone || ty2 == TileID.DesertFossil) sa++;
						else if (ty2 == TileID.MushroomGrass || ty2 == TileID.MushroomBlock) mu++;
						else if (ty2 == TileID.BlueDungeonBrick || ty2 == TileID.GreenDungeonBrick || ty2 == TileID.PinkDungeonBrick) du++;
					}
				}
			if (cor >= 6) l.Add("corruption"); if (cri >= 6) l.Add("crimson"); if (hal >= 6) l.Add("hallow");
			if (jg >= 6 || mud >= 25) l.Add("jungle"); if (sn >= 20) l.Add("snow"); if (sa >= 20) l.Add("desert"); if (mu >= 4) l.Add("mushroom"); if (du >= 10) l.Add("dungeon");
			if (y < Main.worldSurface && (x < 380 || x > Main.maxTilesX - 380)) l.Add("ocean");
			if (y >= Main.maxTilesY - 200) l.Add("underworld");
			if (y < Main.worldSurface * 0.35) l.Add("sky");
			if (l.Count == 0) l.Add(y < Main.worldSurface ? "forest" : "caves");
			return l;
		}
	}
}
