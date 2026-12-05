using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Map;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Perception
{
	/// <summary>
	/// Tile renders as PNG without a graphics device (the server has none): the agent's screen ("look") and world map snapshots for a recorded run.
	/// Colours are Terraria's map colours (<see cref="MapHelper"/>), initialised here if the server never did; a tile type it cannot colour falls back to a fixed palette.
	/// </summary>
	public static class MapRender
	{
		private static bool _mapReady, _mapTried;
		private static Color[] _colors; private static ushort[] _wallLookup; private static int _sky, _dirt, _rock, _hell, _liquid;
		private static System.Reflection.MethodInfo _tileToLookup; private static int _covered = int.MaxValue;

		/// <summary>Terraria's map colour table, read from <see cref="MapHelper"/> (initialised here when the server never did). MapHelper.CreateMapTile needs the client's map, so the lookup is done directly.</summary>
		private static bool EnsureMap()
		{
			if (_mapTried) return _mapReady;
			_mapTried = true;
			try
			{
				const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
				var t = typeof(MapHelper);
				Color[] Get() => t.GetField("colorLookup", F)?.GetValue(null) as Color[];
				_colors = Get();
				if (_colors == null || _colors.Length == 0) { MapHelper.Initialize(); _colors = Get(); }
				_wallLookup = t.GetField("wallLookup", F)?.GetValue(null) as ushort[];
				_covered = Math.Min(((t.GetField("tileLookup", F)?.GetValue(null) as Array)?.Length) ?? int.MaxValue, ((t.GetField("tileOptionCounts", F)?.GetValue(null) as Array)?.Length) ?? int.MaxValue); // the game's tables hold the vanilla tile types only: a modded type has no map entry on a server
				int I(string n) { var f = t.GetField(n, F); return f == null ? -1 : System.Convert.ToInt32(f.GetValue(null)); }
				_sky = I("skyPosition"); _dirt = I("dirtPosition"); _rock = I("rockPosition"); _hell = I("hellPosition"); _liquid = I("liquidPosition");
				_tileToLookup = t.GetMethod("TileToLookup", F, null, new[] { typeof(int), typeof(int) }, null);
				_mapReady = _colors != null && _colors.Length > 0 && _tileToLookup != null;
			}
			catch (Exception e) { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] map colours unavailable, using a fixed palette: " + e.Message); _mapReady = false; }
			return _mapReady;
		}

		private static Color At(int i) => i >= 0 && i < _colors.Length ? _colors[i] : Color.Transparent;

		/// <summary>Tile types the game's own map lookup throws for (a type its tables do not cover); they take the fixed palette, and every other tile keeps the real map colours.</summary>
		private static readonly HashSet<int> _noLookup = new();
		/// <summary>How many lookups threw (the lab reads it): one bad tile type must never switch the real palette off for all the others.</summary>
		internal static int LookupErrors; internal static string LastLookupError;

		/// <summary>The game's map-colour index for a tile type, or -1 when its tables do not cover the type.</summary>
		private static int Lookup(int type)
		{
			if (type < 0 || type >= _covered || _noLookup.Contains(type)) return -1;
			try { return System.Convert.ToInt32(_tileToLookup.Invoke(null, new object[] { type, 0 })); }
			catch (Exception e)
			{
				_noLookup.Add(type); LookupErrors++;
				LastLookupError = $"tile type {type}: {(e is System.Reflection.TargetInvocationException ti && ti.InnerException != null ? ti.InnerException.GetType().Name : e.GetType().Name)}";
				return -1;
			}
		}

		/// <summary>Whether the real map lookup answers for this tile type (the lab).</summary>
		internal static bool LookupCovers(int type) => EnsureMap() && Lookup(type) >= 0;

		/// <summary>The map colour of a tile at full light (sky / background for empty tiles).</summary>
		public static Color TileColor(int x, int y)
		{
			Tile t = Main.tile[x, y];
			if (EnsureMap())
			{
				try
				{
					Color c = Color.Transparent;
					if (t.HasTile) { int li = Lookup(t.TileType); if (li >= 0) c = At(li); }
					else if (t.LiquidAmount > 32 && _liquid >= 0) c = At(_liquid + t.LiquidType);
					else if (t.WallType > 0 && _wallLookup != null && t.WallType < _wallLookup.Length) c = At(_wallLookup[t.WallType]);
					else c = At(y < Main.worldSurface ? _sky : y < Main.rockLayer ? _dirt : y < Main.maxTilesY - 200 ? _rock : _hell);
					if (c.A > 0 && (c.R | c.G | c.B) != 0) return c;
				}
				catch (Exception) { }
			}
			return Fallback(t, y);
		}

		private static Color Fallback(Tile t, int y)
		{
			if (t.HasTile)
			{
				int ty = t.TileType;
				if (TileID.Sets.Ore[ty]) return new Color(230, 170, 60);
				switch (ty)
				{
					case TileID.Dirt: return new Color(151, 107, 75);
					case TileID.Stone: return new Color(128, 128, 128);
					case TileID.Grass: return new Color(28, 216, 94);
					case TileID.Sand: return new Color(211, 198, 111);
					case TileID.Mud: return new Color(92, 68, 73);
					case TileID.JungleGrass: return new Color(143, 215, 29);
					case TileID.SnowBlock: return new Color(211, 236, 241);
					case TileID.IceBlock: return new Color(144, 195, 232);
					case TileID.Ash: return new Color(68, 68, 76);
					case TileID.Containers: case TileID.Containers2: return new Color(233, 207, 94);
					case TileID.Torches: return new Color(253, 221, 3);
					case TileID.Trees: return new Color(151, 107, 75);
					case TileID.WoodBlock: return new Color(170, 120, 84);
				}
				uint h = (uint)ty * 2654435761u; return new Color((int)(80 + (h & 127)), (int)(80 + ((h >> 8) & 127)), (int)(80 + ((h >> 16) & 127)));
			}
			if (t.LiquidAmount > 0) return t.LiquidType == LiquidID.Lava ? new Color(253, 32, 3) : t.LiquidType == LiquidID.Honey ? new Color(254, 194, 20) : new Color(9, 61, 191);
			if (t.WallType > 0) return new Color(52, 52, 52);
			return y < Main.worldSurface ? new Color(132, 170, 248) : y < Main.maxTilesY - 200 ? new Color(40, 30, 25) : new Color(60, 20, 10);
		}

		/// <summary>The agent's screen: lit tiles in map colour scaled by their light, unlit black; the body, allies and enemies drawn as marks. <paramref name="px"/> pixels per tile.</summary>
		public static byte[] Look(Agent a, int px = 4)
		{
			var v = a.View; if (v == null) return null;
			var r = v.Rect; int W = r.Width * px, H = r.Height * px;
			var img = new byte[W * H * 3];
			for (int ty = 0; ty < r.Height; ty++)
				for (int tx = 0; tx < r.Width; tx++)
				{
					int x = r.X + tx, y = r.Y + ty; Color c = Color.Black;
					if (x > 0 && y > 0 && x < Main.maxTilesX - 1 && y < Main.maxTilesY - 1)
					{
						float l = v.Light.At(x, y);
						if (l >= LightModel.Seen) { c = TileColor(x, y); float k = Math.Min(1f, 0.25f + l); c = new Color((int)(c.R * k), (int)(c.G * k), (int)(c.B * k)); }
					}
					Fill(img, W, tx * px, ty * px, px, px, c);
				}
			void Mark(float wx, float wy, Color c, int size)
			{
				int x = (int)((wx / 16f - r.X) * px), y = (int)((wy / 16f - r.Y) * px);
				Fill(img, W, x - size / 2, y - size, size, size * 2, c, H);
			}
			foreach (var t in v.Things) if (t.Kind == "chest" || t.Kind == "life_crystal" || t.Kind == "altar" || t.Kind == "orb") Outline(img, W, H, (t.X - r.X) * px, (t.Y - r.Y) * px, 2 * px, 2 * px, new Color(255, 255, 255));
			foreach (var b in v.Beings) if (b.Visible) Mark(b.X, b.Y, b.Kind == "enemy" ? new Color(255, 40, 40) : b.Kind == "boss" ? new Color(255, 0, 255) : b.Kind == "town" ? new Color(60, 255, 60) : new Color(60, 160, 255), Math.Max(3, px + 1));
			Mark(v.Body.X, v.Body.Y, new Color(255, 255, 255), Math.Max(4, px + 2));
			return Png(W, H, img);
		}

		/// <summary>A world map snapshot: one pixel per <paramref name="scale"/> tiles, every tile (the operator's view, for replays); agent positions and tracks marked.</summary>
		public static byte[] WorldMap(List<Agent> agents, int scale = 2, bool exploredOnly = false)
		{
			int W = Main.maxTilesX / scale, H = Main.maxTilesY / scale;
			var img = new byte[W * H * 3];
			for (int py = 0; py < H; py++)
				for (int px = 0; px < W; px++)
				{
					int x = px * scale, y = py * scale;
					if (x < 1 || y < 1 || x >= Main.maxTilesX - 1 || y >= Main.maxTilesY - 1) continue;
					Color c = exploredOnly && !ExploredMap.Team.Seen(x, y) ? Color.Black : TileColor(x, y);
					int i = (py * W + px) * 3; img[i] = c.R; img[i + 1] = c.G; img[i + 2] = c.B;
				}
			Color[] pal = { new(255, 255, 255), new(255, 80, 80), new(80, 255, 80), new(80, 160, 255), new(255, 255, 80), new(255, 80, 255), new(80, 255, 255), new(255, 160, 40), new(160, 80, 255), new(200, 200, 200) };
			for (int k = 0; k < agents.Count; k++)
			{
				var p = agents[k].Position; if (!p.HasValue) continue;
				int x = (int)(p.Value.X / 16 / scale), y = (int)(p.Value.Y / 16 / scale);
				Fill(img, W, x - 3, y - 3, 7, 7, pal[k % pal.Length], H);
			}
			return Png(W, H, img);
		}

		private static void Fill(byte[] img, int W, int x0, int y0, int w, int h, Color c, int H = int.MaxValue)
		{
			int rows = img.Length / 3 / W; H = Math.Min(H, rows);
			for (int y = Math.Max(0, y0); y < Math.Min(H, y0 + h); y++)
				for (int x = Math.Max(0, x0); x < Math.Min(W, x0 + w); x++) { int i = (y * W + x) * 3; img[i] = c.R; img[i + 1] = c.G; img[i + 2] = c.B; }
		}
		private static void Outline(byte[] img, int W, int H, int x0, int y0, int w, int h, Color c)
		{
			Fill(img, W, x0, y0, w, 1, c, H); Fill(img, W, x0, y0 + h - 1, w, 1, c, H); Fill(img, W, x0, y0, 1, h, c, H); Fill(img, W, x0 + w - 1, y0, 1, h, c, H);
		}

		// ------------------------------------------------------------------------------------------------ PNG (RGB8, zlib)
		public static byte[] Png(int w, int h, byte[] rgb)
		{
			using var ms = new MemoryStream();
			ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
			var ihdr = new byte[13];
			BE(ihdr, 0, (uint)w); BE(ihdr, 4, (uint)h); ihdr[8] = 8; ihdr[9] = 2; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
			Chunk(ms, "IHDR", ihdr);
			using (var raw = new MemoryStream())
			{
				using (var z = new ZLibStream(raw, CompressionLevel.Fastest, true))
				{
					for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgb, y * w * 3, w * 3); }
				}
				Chunk(ms, "IDAT", raw.ToArray());
			}
			Chunk(ms, "IEND", Array.Empty<byte>());
			return ms.ToArray();
		}
		private static void BE(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }
		private static void Chunk(Stream s, string type, byte[] data)
		{
			var len = new byte[4]; BE(len, 0, (uint)data.Length); s.Write(len);
			var td = new byte[4 + data.Length]; for (int i = 0; i < 4; i++) td[i] = (byte)type[i]; Buffer.BlockCopy(data, 0, td, 4, data.Length);
			s.Write(td); var crc = new byte[4]; BE(crc, 0, Crc(td)); s.Write(crc);
		}
		private static uint[] _crc;
		private static uint Crc(byte[] d)
		{
			if (_crc == null) { _crc = new uint[256]; for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; _crc[n] = c; } }
			uint r = 0xFFFFFFFFu; foreach (byte b in d) r = _crc[(r ^ b) & 0xFF] ^ (r >> 8); return r ^ 0xFFFFFFFFu;
		}
	}
}
