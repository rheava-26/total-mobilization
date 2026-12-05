using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Levy.Common.Agents.Perception
{
	/// <summary>
	/// Server-side light estimate for agent perception. A headless dedicated server never runs Terraria's lighting engine (it is part of drawing), so "what is lit" is
	/// recomputed here from the same sources the engine uses: sky light above the surface where no wall blocks it (weaker at night), light-emitting tiles
	/// (Main.tileLighted: torches, lamps, campfires, glowing plants...), lava and shimmer, the Underworld's glow, and the light carried by bodies (an agent with torches holds one).
	/// Light spreads tile to tile with a fall-off through air, water and solid blocks (light reaches about 20 tiles from a torch through open air and 2-3 tiles into rock),
	/// four directional sweeps twice over. A tile is SEEN when its light is at least <see cref="Seen"/>. Numbers are tuned to look like the game, not copied from it.
	/// </summary>
	public sealed class LightField
	{
		public int X0, Y0, W, H;
		/// <summary>Light per tile, 0..255 (bytes: a screen's field stays under the large-object size, so scanning makes no gen-2 garbage).</summary>
		public byte[] L;
		public bool Lit(int x, int y) { int i = Index(x, y); return i >= 0 && L[i] >= LightModel.SeenByte; }
		public bool LitAt(int x, int y, byte seen) { int i = Index(x, y); return i >= 0 && L[i] >= seen; }
		public float At(int x, int y) { int i = Index(x, y); return i < 0 ? 0f : L[i] / 255f; }
		public int Index(int x, int y) { x -= X0; y -= Y0; return x < 0 || y < 0 || x >= W || y >= H ? -1 : y * W + x; }
		public bool Contains(int x, int y) => x >= X0 && y >= Y0 && x < X0 + W && y < Y0 + H;
	}

	public static class LightModel
	{
		public const float Seen = 0.06f, AirDecay = 0.88f, WaterDecay = 0.80f, SolidDecay = 0.40f;
		public const byte SeenByte = 16; // ceil(0.06 * 255)
		private static float[] _work = new float[0];
		/// <summary>Brightness of a body's own light (a held torch), and the radius it is drawn as a source.</summary>
		public const float BodyLight = 1.0f;
		private static float[] _decay = new float[0];

		/// <summary>Light over a box. <paramref name="carried"/> are world positions of carried lights (bodies holding a torch).</summary>
		public static LightField Compute(int x0, int y0, int w, int h, List<Vector2> carried)
		{
			x0 = Math.Clamp(x0, 1, Main.maxTilesX - 2); y0 = Math.Clamp(y0, 1, Main.maxTilesY - 2);
			w = Math.Clamp(w, 1, Main.maxTilesX - 1 - x0); h = Math.Clamp(h, 1, Main.maxTilesY - 1 - y0);
			var f = new LightField { X0 = x0, Y0 = y0, W = w, H = h, L = new byte[w * h] };
			if (_decay.Length < w * h) _decay = new float[w * h];
			if (_work.Length < w * h) _work = new float[w * h];
			float[] L = _work, D = _decay;
			float sky = SkyLevel();
			int surface = (int)Main.worldSurface, hell = Main.maxTilesY - 200;
			for (int x = 0; x < w; x++)
			{
				int wx = x0 + x;
				int firstBlock = SkyBlockedFrom(wx, y0 + h);
				for (int y = 0; y < h; y++)
				{
					int wy = y0 + y, i = y * w + x;
					Tile t = Main.tile[wx, wy];
					bool solid = t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType] && !t.IsActuated;
					float src = 0f;
					if (t.LiquidAmount > 0)
					{
						if (t.LiquidType == LiquidID.Lava) src = 0.9f;
						else if (t.LiquidType == LiquidID.Shimmer) src = 0.6f;
					}
					if (t.HasTile && Main.tileLighted[t.TileType]) src = Math.Max(src, TileGlow(t.TileType));
					if (wy < surface && wy < firstBlock && t.WallType == 0) src = Math.Max(src, sky);
					if (wy >= hell) src = Math.Max(src, 0.22f);
					L[i] = src;
					D[i] = solid ? SolidDecay : t.LiquidAmount > 0 ? WaterDecay : AirDecay;
				}
			}
			foreach (var p in carried)
			{
				int i = f.Index((int)(p.X / 16f), (int)(p.Y / 16f));
				if (i >= 0) L[i] = Math.Max(L[i], BodyLight);
			}
			for (int pass = 0; pass < 2; pass++)
			{
				for (int y = 0; y < h; y++)
				{
					int r = y * w;
					for (int x = 1; x < w; x++) { float v = L[r + x - 1] * D[r + x]; if (v > L[r + x]) L[r + x] = v; }
					for (int x = w - 2; x >= 0; x--) { float v = L[r + x + 1] * D[r + x]; if (v > L[r + x]) L[r + x] = v; }
				}
				for (int x = 0; x < w; x++)
				{
					for (int y = 1; y < h; y++) { int i = y * w + x; float v = L[i - w] * D[i]; if (v > L[i]) L[i] = v; }
					for (int y = h - 2; y >= 0; y--) { int i = y * w + x; float v = L[i + w] * D[i]; if (v > L[i]) L[i] = v; }
				}
			}
			byte[] B = f.L;
			for (int i = 0; i < w * h; i++) { float v = L[i]; B[i] = v >= 1f ? (byte)255 : (byte)(v * 255f + 0.999f); }
			return f;
		}

		/// <summary>Sky light: full by day, fading at dawn and dusk, a moonlit 0.3 at night (0.15 on a new moon).</summary>
		public static float SkyLevel()
		{
			if (Main.dayTime)
			{
				double t = Main.time / Main.dayLength; // 0..1
				float edge = (float)Math.Min(1.0, Math.Min(t, 1 - t) * 8.0);
				return 0.35f + 0.65f * edge;
			}
			return Main.moonPhase == 4 ? 0.15f : 0.3f;
		}

		private static float TileGlow(int type)
		{
			switch (type)
			{
				case TileID.Torches: case TileID.Campfire: case TileID.Lamps: case TileID.Chandeliers: case TileID.Candelabras: case TileID.HangingLanterns:
					return 1f;
				case TileID.Candles: case TileID.WaterCandle: case TileID.PeaceCandle: return 0.6f;
				case TileID.Meteorite: case TileID.Hellstone: return 0.35f;
				case TileID.MushroomGrass: case TileID.MushroomPlants: case TileID.MushroomTrees: return 0.45f;
				case TileID.Heart: case TileID.LifeFruit: return 0.5f;
				default: return 0.7f;
			}
		}

		// per column: the first row from the top that blocks the sky (a solid block or a background wall), cached per pass
		private static readonly Dictionary<int, (int Found, int Searched)> _skyCache = new();
		private static uint _skyTick = uint.MaxValue;
		/// <summary>Row of the first sky-blocking tile in column x (int.MaxValue when none above min(limit, world surface)).</summary>
		public static int SkyBlockedFrom(int x, int limit)
		{
			if (_skyTick != Main.GameUpdateCount) { _skyCache.Clear(); _skyTick = Main.GameUpdateCount; }
			int stop = Math.Min(limit, (int)Main.worldSurface);
			int from = 1;
			if (_skyCache.TryGetValue(x, out var c)) { if (c.Found != int.MaxValue || c.Searched >= stop) return c.Found; from = c.Searched; }
			int found = int.MaxValue;
			for (int y = from; y < stop; y++)
			{
				Tile t = Main.tile[x, y];
				if ((t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType] && !t.IsActuated) || t.WallType != 0) { found = y; break; }
			}
			_skyCache[x] = (found, Math.Max(stop, c.Searched));
			return found;
		}
	}
}
