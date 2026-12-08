using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Perception
{
	/// <summary>
	/// The agent's screen as a picture with world tile coordinates: the look tool's default view.
	/// Tiles are drawn at <c>px</c> pixels each in map colour (lit tiles scaled by their light; tiles the body has seen before but cannot see now dimmed; Spelunker ore and Dangersense traps as the buffs show them; everything else black).
	/// Over them: a light line on every tile (px 10 and up) or every 5 tiles (smaller px), a stronger line every 10 tiles with its tile number along all four edges, the body's own tile and hitbox marked, and a footer with its coordinates.
	/// A labelled line is the LEFT (or TOP) edge of the tile it names: the column or row just right of (below) the line carries that number.
	/// The same call returns a legend that names every tile type in view with its colour, count and one example coordinate, so a colour never has to be guessed.
	/// </summary>
	public static class LookGrid
	{
		public const int DefaultW = 100, DefaultH = 60, MaxW = 160, MaxH = 100, MinPx = 4, MaxPx = 24, DefaultMaxPx = 16, MaxImageSide = 2000;
		/// <summary>Colour scale of a tile the body has seen before and cannot see now.</summary>
		private static readonly float[] Dim = { 0.20f, 0.22f, 0.30f };

		public sealed class Result { public byte[] Png; public JObject Meta; public string Text; }

		// ------------------------------------------------------------------------------------------------ the 3x5 font
		private static readonly Dictionary<char, string> Font = BuildFont();
		private static Dictionary<char, string> BuildFont()
		{
			var f = new Dictionary<char, string>();
			void G(char c, string rows) => f[c] = rows.Replace(" ", "");
			G('0', "111 101 101 101 111"); G('1', "010 110 010 010 111"); G('2', "111 001 111 100 111"); G('3', "111 001 111 001 111"); G('4', "101 101 111 001 001");
			G('5', "111 100 111 001 111"); G('6', "111 100 111 101 111"); G('7', "111 001 001 010 010"); G('8', "111 101 111 101 111"); G('9', "111 101 111 001 111");
			G('A', "010 101 111 101 101"); G('B', "110 101 110 101 110"); G('C', "011 100 100 100 011"); G('D', "110 101 101 101 110"); G('E', "111 100 110 100 111");
			G('F', "111 100 110 100 100"); G('G', "011 100 101 101 011"); G('H', "101 101 111 101 101"); G('I', "111 010 010 010 111"); G('J', "001 001 001 101 010");
			G('K', "101 101 110 101 101"); G('L', "100 100 100 100 111"); G('M', "101 111 111 101 101"); G('N', "110 101 101 101 101"); G('O', "010 101 101 101 010");
			G('P', "110 101 110 100 100"); G('Q', "010 101 101 111 011"); G('R', "110 101 110 101 101"); G('S', "011 100 010 001 110"); G('T', "111 010 010 010 010");
			G('U', "101 101 101 101 111"); G('V', "101 101 101 101 010"); G('W', "101 101 111 111 101"); G('X', "101 101 010 101 101"); G('Y', "101 101 010 010 010"); G('Z', "111 001 010 100 111");
			G(',', "000 000 000 010 100"); G('-', "000 000 111 000 000"); G('.', "000 000 000 000 010"); G(':', "000 010 000 010 000"); G('(', "001 010 010 010 001"); G(')', "100 010 010 010 100");
			G('=', "000 111 000 111 000"); G('/', "001 001 010 100 100"); G('+', "000 010 111 010 000"); G(' ', "000 000 000 000 000");
			return f;
		}
		private static int TextW(string s, int sc) => s.Length * (3 * sc + sc) - sc;
		private static void Text(byte[] img, int W, int H, int x0, int y0, string s, int sc, Color c)
		{
			int x = x0;
			foreach (char ch in s.ToUpperInvariant())
			{
				if (Font.TryGetValue(ch, out var rows))
					for (int r = 0; r < 5; r++) for (int k = 0; k < 3; k++) if (rows[r * 3 + k] == '1') Rect(img, W, H, x + k * sc, y0 + r * sc, sc, sc, c);
				x += 4 * sc;
			}
		}
		private static void Rect(byte[] img, int W, int H, int x0, int y0, int w, int h, Color c)
		{
			for (int y = Math.Max(0, y0); y < Math.Min(H, y0 + h); y++)
				for (int x = Math.Max(0, x0); x < Math.Min(W, x0 + w); x++) { int i = (y * W + x) * 3; img[i] = c.R; img[i + 1] = c.G; img[i + 2] = c.B; }
		}
		private static void Frame(byte[] img, int W, int H, int x0, int y0, int w, int h, int t, Color c)
		{
			Rect(img, W, H, x0, y0, w, t, c); Rect(img, W, H, x0, y0 + h - t, w, t, c); Rect(img, W, H, x0, y0, t, h, c); Rect(img, W, H, x0 + w - t, y0, t, h, c);
		}
		private static void Blend(byte[] img, int W, int H, int x, int y, Color c, float a)
		{
			if (x < 0 || y < 0 || x >= W || y >= H) return;
			int i = (y * W + x) * 3;
			img[i] = (byte)(img[i] * (1f - a) + c.R * a); img[i + 1] = (byte)(img[i + 1] * (1f - a) + c.G * a); img[i + 2] = (byte)(img[i + 2] * (1f - a) + c.B * a);
		}

		// ------------------------------------------------------------------------------------------------ the render
		private sealed class Kind { public string Name; public Color Color; public int Count, Dim; public int Ex, Ey; public float ExDist = float.MaxValue; }

		/// <summary>The default crop size for a view, and the pixels per tile that keep the picture under about 1300 x 800 (never above 16 unless asked).</summary>
		public static int AutoPx(int w, int h) => Math.Clamp((int)Math.Floor(Math.Min(1240.0 / w, 760.0 / h)), MinPx, DefaultMaxPx);

		/// <param name="cx">centre tile x (null: the body's tile)</param><param name="cy">centre tile y</param>
		/// <param name="w">width in tiles</param><param name="h">height in tiles</param><param name="px">pixels per tile (null: automatic)</param>
		public static Result Render(Agent a, int? cx, int? cy, int? w, int? h, int? px, bool grid = true)
		{
			var v = a.View; if (v == null) return null;
			int bx = (int)(v.Body.X / 16f), by = (int)(v.Body.Y / 16f);
			int W0 = Math.Clamp(w ?? DefaultW, 8, MaxW), H0 = Math.Clamp(h ?? DefaultH, 8, MaxH);
			int ccx = cx ?? bx, ccy = cy ?? by;
			// the crop stays inside the world
			int tx0 = Math.Clamp(ccx - W0 / 2, 0, Math.Max(0, Main.maxTilesX - W0)), ty0 = Math.Clamp(ccy - H0 / 2, 0, Math.Max(0, Main.maxTilesY - H0));
			W0 = Math.Min(W0, Main.maxTilesX); H0 = Math.Min(H0, Main.maxTilesY);
			int p = Math.Clamp(px ?? AutoPx(W0, H0), MinPx, MaxPx);
			int sc = p >= 10 ? 3 : 2;
			int mL = TextW("0000", sc) + 8, mT = 5 * sc + 8, mB = 5 * sc + 8 + 5 * sc + 8;
			while (p > MinPx && (W0 * p + 2 * mL > MaxImageSide || H0 * p + mT + mB > MaxImageSide)) p--;
			int gw = W0 * p, gh = H0 * p, W = gw + 2 * mL, H = gh + mT + mB;
			var img = new byte[W * H * 3];
			Rect(img, W, H, 0, 0, W, H, new Color(22, 22, 26));
			int gx0 = mL, gy0 = mT;

			var kinds = new Dictionary<string, Kind>();
			int remembered = 0, lit = 0, outside = 0, teamSeen = 0;
			var r = v.Rect;
			for (int ty = 0; ty < H0; ty++)
				for (int tx = 0; tx < W0; tx++)
				{
					int x = tx0 + tx, y = ty0 + ty; Color c = Color.Black; byte state = 0; // 0 unseen, 1 lit, 2 remembered, 3 sensed (Spelunker, Dangersense)
					if (x > 0 && y > 0 && x < Main.maxTilesX - 1 && y < Main.maxTilesY - 1)
					{
						bool inScreen = r.Contains(x, y);
						if (!inScreen) outside++;
						if (inScreen && v.IsLit(x, y))
						{
							float l = v.Light.At(x, y); c = TileColor(x, y, out var tk, out string nm); float k = Math.Min(1f, 0.25f + l); c = new Color((int)(c.R * k), (int)(c.G * k), (int)(c.B * k)); state = 1; lit++;
							Note(kinds, nm, tk, x, y, bx, by, false);
						}
						else
						{
							Tile t = Main.tile[x, y];
							bool near = Math.Abs(x - bx) <= WorldScan.SpelunkerTiles && Math.Abs(y - by) <= WorldScan.SpelunkerTiles;
							bool sensed = inScreen && near && t.HasTile && ((v.Spelunker && WorldScan.SpelunkerSees(t.TileType)) || (v.Danger && WorldScan.IsTrap(t.TileType)));
							if (sensed) { c = TileColor(x, y, out var tk, out string nm); state = 3; Note(kinds, nm, tk, x, y, bx, by, false); }
							else if (MapShare.Seen(a, x, y))
							{
								c = TileColor(x, y, out var tk, out string nm); c = new Color((int)(c.R * Dim[0]), (int)(c.G * Dim[1]), (int)(c.B * Dim[2])); state = 2; remembered++; if (!a.Explored.Seen(x, y)) teamSeen++;
								Note(kinds, nm, tk, x, y, bx, by, true);
							}
						}
					}
					Rect(img, W, H, gx0 + tx * p, gy0 + ty * p, p, p, c);
				}

			if (grid)
			{
				for (int tx = 0; tx <= W0; tx++)
				{
					int x = tx0 + tx; int px0 = gx0 + tx * p; if (px0 >= gx0 + gw) px0 = gx0 + gw - 1;
					bool t10 = x % 10 == 0, t5 = x % 5 == 0;
					bool draw = t10 || t5 || p >= 10; if (!draw) continue;
					var lc = t10 ? new Color(255, 225, 70) : Color.White; float al = t10 ? 0.75f : t5 ? 0.38f : 0.16f;
					for (int y = gy0; y < gy0 + gh; y++) Blend(img, W, H, px0, y, lc, al);
					int tick = t10 ? mT - 2 : t5 ? 7 : 3;
					Rect(img, W, H, px0, gy0 - tick, 1, tick, t10 ? new Color(255, 225, 70) : new Color(150, 150, 150)); Rect(img, W, H, px0, gy0 + gh, 1, tick, t10 ? new Color(255, 225, 70) : new Color(150, 150, 150));
					if (t10 && tx < W0) { string s = x.ToString(); Text(img, W, H, px0 + 2, 3, s, sc, new Color(255, 225, 70)); Text(img, W, H, px0 + 2, gy0 + gh + 4, s, sc, new Color(255, 225, 70)); }
				}
				for (int ty = 0; ty <= H0; ty++)
				{
					int y = ty0 + ty; int py0 = gy0 + ty * p; if (py0 >= gy0 + gh) py0 = gy0 + gh - 1;
					bool t10 = y % 10 == 0, t5 = y % 5 == 0;
					bool draw = t10 || t5 || p >= 10; if (!draw) continue;
					var lc = t10 ? new Color(255, 225, 70) : Color.White; float al = t10 ? 0.75f : t5 ? 0.38f : 0.16f;
					for (int x = gx0; x < gx0 + gw; x++) Blend(img, W, H, x, py0, lc, al);
					int tick = t10 ? mL - 2 : t5 ? 7 : 3;
					Rect(img, W, H, gx0 - tick, py0, tick, 1, t10 ? new Color(255, 225, 70) : new Color(150, 150, 150)); Rect(img, W, H, gx0 + gw, py0, tick, 1, t10 ? new Color(255, 225, 70) : new Color(150, 150, 150));
					if (t10 && ty < H0)
					{
						string s = y.ToString(); int ly = py0 + Math.Max(1, (p - 5 * sc) / 2);
						Text(img, W, H, gx0 - 6 - TextW(s, sc), ly, s, sc, new Color(255, 225, 70));
						Text(img, W, H, gx0 + gw + 6, ly, s, sc, new Color(255, 225, 70));
					}
				}
			}

			// ---- marks: things, beings, the body
			int Mx(float wx) => gx0 + (int)((wx / 16f - tx0) * p);
			int My(float wy) => gy0 + (int)((wy / 16f - ty0) * p);
			var things = new List<string>();
			foreach (var t in v.Things)
			{
				if (!(t.Kind == "chest" || t.Kind == "life_crystal" || t.Kind == "altar" || t.Kind == "orb")) continue;
				if (t.X < tx0 || t.Y < ty0 || t.X >= tx0 + W0 || t.Y >= ty0 + H0) continue;
				Frame(img, W, H, gx0 + (t.X - tx0) * p, gy0 + (t.Y - ty0) * p, 2 * p, 2 * p, 2, new Color(255, 150, 0));
				things.Add($"{t.Name} ({t.X},{t.Y})");
			}
			var beings = new List<string>();
			foreach (var b in v.Beings)
			{
				if (!b.Visible) continue;
				int tbx = (int)(b.X / 16f), tby = (int)(b.Y / 16f); if (tbx < tx0 || tby < ty0 || tbx >= tx0 + W0 || tby >= ty0 + H0) continue;
				var col = b.Kind == "enemy" ? new Color(255, 40, 40) : b.Kind == "boss" ? new Color(255, 0, 255) : b.Kind == "town" ? new Color(60, 255, 60) : new Color(60, 160, 255);
				int bw = (int)(p * 1.4f), bh = (int)(p * 2.6f);
				Frame(img, W, H, Mx(b.X) - bw / 2, My(b.Y) - bh / 2, bw, bh, 2, col);
				beings.Add($"{b.Kind} {b.Name} ({tbx},{tby})");
			}
			// the body: its hitbox in white, its own tile (the status tile) and its feet tile in yellow
			int fx = bx, fy = (int)((v.Body.Y + 20f) / 16f); // feet: the tile under the hitbox's bottom edge is the one it stands on; the body's centre is ~21 px above it
			var n = a.Npc; Point feet = n != null ? global::Levy.Common.Movement.TileNav.FeetTile(n.Bottom) : new Point(fx, fy);
			int hw = n != null ? n.width : 20, hh = n != null ? n.height : 42;
			Frame(img, W, H, Mx(v.Body.X) - hw * p / 32, My(v.Body.Y) - hh * p / 32, Math.Max(3, hw * p / 16), Math.Max(4, hh * p / 16), 2, Color.White);
			bool bodyIn = bx >= tx0 && by >= ty0 && bx < tx0 + W0 && by < ty0 + H0;
			if (bodyIn) Frame(img, W, H, gx0 + (bx - tx0) * p, gy0 + (by - ty0) * p, p, p, Math.Max(2, p / 6), new Color(255, 240, 0));
			if (feet.X >= tx0 && feet.Y >= ty0 && feet.X < tx0 + W0 && feet.Y < ty0 + H0) Frame(img, W, H, gx0 + (feet.X - tx0) * p, gy0 + (feet.Y - ty0) * p, p, p, 1, new Color(255, 240, 0));

			// ---- footer
			string foot = $"YOU {bx},{by} FEET {feet.X},{feet.Y}   VIEW X {tx0}-{tx0 + W0 - 1} Y {ty0}-{ty0 + H0 - 1}   {p} PX PER TILE";
			Text(img, W, H, 6, gy0 + gh + 5 * sc + 14, foot, sc, new Color(255, 255, 255));

			byte[] png = MapRender.Png(W, H, img, System.IO.Compression.CompressionLevel.Optimal);
			var meta = new JObject
			{
				["png_bytes"] = png.Length, ["image_px"] = new JArray(W, H), ["px_per_tile"] = p,
				["origin"] = new JArray(tx0, ty0), ["width_tiles"] = W0, ["height_tiles"] = H0,
				["you"] = new JArray(bx, by), ["feet"] = new JArray(feet.X, feet.Y), ["body_in_view"] = bodyIn,
			};
			var tiles = kinds.Values.OrderByDescending(k => k.Count + k.Dim).ToList();
			var jt = new JArray(tiles.Take(30).Select(k => new JObject { ["name"] = k.Name, ["color"] = Hex(k.Color), ["count"] = k.Count + k.Dim, ["example"] = new JArray(k.Ex, k.Ey) }));
			meta["tiles"] = jt; meta["kinds_in_view"] = tiles.Count;
			meta["lit_tiles"] = lit; meta["remembered_dim_tiles"] = remembered; meta["team_seen_tiles"] = teamSeen; if (outside > 0) meta["tiles_outside_screen"] = outside;

			var sb = new StringBuilder();
			sb.Append($"Tile map {W0}x{H0} tiles, x {tx0}-{tx0 + W0 - 1}, y {ty0}-{ty0 + H0 - 1}, {p} px per tile, image {W}x{H} ({png.Length / 1024} KB).\n");
			sb.Append($"You: tile ({bx},{by}), feet tile ({feet.X},{feet.Y}){(bodyIn ? "" : ", outside this view")}. White box = your body, yellow box = your tile.\n");
			sb.Append(grid ? "Grid: a yellow line every 10 tiles with its number on all four edges, a white line every 5 tiles" + (p >= 10 ? ", a faint line on every tile" : "") + ". A numbered line is the left (top) edge of the tile that carries that number: tile x 3150 is the column just right of the line labelled 3150.\n" : "No grid drawn.\n");
			sb.Append("Black = not seen. Dim = seen before, not lit now. Brightness follows the light. Colours below are at full light.\n");
			if (teamSeen > 0) sb.Append($"{teamSeen} of the dim tiles were seen by a teammate (an agent or a human player), not by you.\n");
			sb.Append("Marks: red box enemy, magenta boss, green townsfolk, blue ally, orange box chest / crystal / altar / orb.\n");
			sb.Append("Tiles in view (name, colour, count, one example tile):\n");
			foreach (var k in tiles.Take(30)) sb.Append($"  {k.Name} {Hex(k.Color)} x{k.Count + k.Dim} e.g. ({k.Ex},{k.Ey})\n");
			if (tiles.Count > 30) sb.Append($"  ... and {tiles.Count - 30} more kinds\n");
			if (beings.Count > 0) { sb.Append("Creatures: " + string.Join("; ", beings.Take(20)) + (beings.Count > 20 ? "; ..." : "") + "\n"); meta["creatures"] = new JArray(beings.Take(30)); }
			if (things.Count > 0) { sb.Append("Marked objects: " + string.Join("; ", things.Take(20)) + "\n"); meta["objects"] = new JArray(things.Take(30)); }
			string text = sb.ToString();
			meta["text"] = text;
			return new Result { Png = png, Meta = meta, Text = text };
		}

		private static string Hex(Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

		private static void Note(Dictionary<string, Kind> d, string name, Color col, int x, int y, int bx, int by, bool dim)
		{
			if (!d.TryGetValue(name, out var k)) { k = new Kind { Name = name, Color = col, Ex = x, Ey = y }; d[name] = k; }
			if (dim) k.Dim++; else k.Count++;
			float dist = Math.Abs(x - bx) + Math.Abs(y - by);
			if (dist < k.ExDist) { k.ExDist = dist; k.Ex = x; k.Ey = y; }
		}

		private static readonly Dictionary<int, string> _wallNames = new();
		private static string Spaced(string s) { var sb = new StringBuilder(); for (int i = 0; i < s.Length; i++) { if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) sb.Append(' '); sb.Append(s[i]); } return sb.ToString(); }

		/// <summary>A tile's map colour at full light and the name the legend gives it (tile, wall, liquid or air).</summary>
		private static Color TileColor(int x, int y, out Color legendColor, out string name)
		{
			Tile t = Main.tile[x, y];
			Color c = MapRender.TileColor(x, y); legendColor = c;
			if (t.HasTile) name = MapRender.MapName(t.TileType) ?? WorldScan.TileName(t.TileType);
			else if (t.LiquidAmount > 32) name = t.LiquidType == LiquidID.Lava ? "Lava" : t.LiquidType == LiquidID.Honey ? "Honey" : t.LiquidType == LiquidID.Shimmer ? "Shimmer" : "Water";
			else if (t.WallType > 0)
			{
				if (!_wallNames.TryGetValue(t.WallType, out name)) { try { name = "wall: " + Spaced(t.WallType < WallID.Count ? WallID.Search.GetName(t.WallType) : (Terraria.ModLoader.WallLoader.GetWall(t.WallType)?.Name ?? "wall " + t.WallType)); } catch (Exception) { name = "wall " + t.WallType; } _wallNames[t.WallType] = name; }
			}
			else name = y < Main.worldSurface ? "air (sky)" : "air (underground)";
			return c;
		}
	}
}
