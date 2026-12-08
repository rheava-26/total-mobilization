using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;

namespace Levy.Common.Agents.Perception
{
	/// <summary>
	/// What one agent's map shows: the tiles it has seen lit (kept in 4x4-tile cells, like a player's map fog lifting), and the landmarks it saw there
	/// (chests, altars, crystals, ore veins...), remembered with where and when. A player's map keeps both, so an agent keeps both; nothing here is
	/// filled in from tiles the agent never saw. The team map (<see cref="Team"/>) is the union of every agent's, like players sharing a map.
	/// </summary>
	public sealed class ExploredMap
	{
		public const int Cell = 4;
		private ulong[] _bits;
		private int _cw, _ch;
		public int CellsSeen;
		public int MinX = int.MaxValue, MaxX = int.MinValue, MinY = int.MaxValue, MaxY = int.MinValue;
		/// <summary>Landmarks keyed by kind:x:y (x,y = the object's top-left tile).</summary>
		public readonly Dictionary<string, Landmark> Landmarks = new();

		public sealed class Landmark { public string Kind, Name; public int X, Y; public uint FirstSeen, LastSeen; public int Count = 1; public bool Gone; }

		public static readonly ExploredMap Team = new();

		private void Ensure()
		{
			if (_bits != null && _cw == (Main.maxTilesX + Cell - 1) / Cell) return;
			_cw = (Main.maxTilesX + Cell - 1) / Cell; _ch = (Main.maxTilesY + Cell - 1) / Cell;
			_bits = new ulong[(_cw * _ch + 63) / 64];
		}

		/// <summary>Marks tile (x,y) seen; true when its cell was new.</summary>
		public bool See(int x, int y)
		{
			Ensure();
			int cx = x / Cell, cy = y / Cell; if (cx < 0 || cy < 0 || cx >= _cw || cy >= _ch) return false;
			int i = cy * _cw + cx; ulong m = 1UL << (i & 63);
			if ((_bits[i >> 6] & m) != 0) return false;
			_bits[i >> 6] |= m; CellsSeen++;
			if (x < MinX) MinX = x; if (x > MaxX) MaxX = x; if (y < MinY) MinY = y; if (y > MaxY) MaxY = y;
			return true;
		}
		public bool Seen(int x, int y)
		{
			if (_bits == null) return false;
			int cx = x / Cell, cy = y / Cell; if (cx < 0 || cy < 0 || cx >= _cw || cy >= _ch) return false;
			int i = cy * _cw + cx; return (_bits[i >> 6] & (1UL << (i & 63))) != 0;
		}

		/// <summary>Remembers a landmark; true when it is new to this map.</summary>
		public bool Remember(string kind, string name, int x, int y)
		{
			string k = kind + ":" + x + ":" + y;
			if (Landmarks.TryGetValue(k, out var l)) { l.LastSeen = Main.GameUpdateCount; l.Gone = false; return false; }
			Landmarks[k] = new Landmark { Kind = kind, Name = name, X = x, Y = y, FirstSeen = Main.GameUpdateCount, LastSeen = Main.GameUpdateCount };
			return true;
		}
		public void Forget(string kind, int x, int y) { if (Landmarks.TryGetValue(kind + ":" + x + ":" + y, out var l)) l.Gone = true; }

		/// <summary>Seen fraction of the world, in percent.</summary>
		public double Percent { get { Ensure(); return 100.0 * CellsSeen / Math.Max(1, _cw * _ch); } }

		/// <summary>Coarse explored map as rows of characters (one char per block of cells): '#' explored, '.' unexplored, '@' the body; with <paramref name="team"/>, '+' seen only by a teammate. For the status text.</summary>
		public List<string> Coarse(Vector2? body, int cols = 60, int rows = 16, ExploredMap team = null)
		{
			Ensure();
			var outRows = new List<string>(rows);
			int bw = Math.Max(1, _cw / cols), bh = Math.Max(1, _ch / rows);
			int bx = body.HasValue ? (int)(body.Value.X / 16 / Cell / bw) : -1, by = body.HasValue ? (int)(body.Value.Y / 16 / Cell / bh) : -1;
			for (int r = 0; r < rows; r++)
			{
				var sb = new System.Text.StringBuilder(cols);
				for (int c = 0; c < cols; c++)
				{
					if (c == bx && r == by) { sb.Append('@'); continue; }
					int seen = 0;
					for (int yy = r * bh; yy < Math.Min(_ch, (r + 1) * bh) && seen == 0; yy++)
						for (int xx = c * bw; xx < Math.Min(_cw, (c + 1) * bw); xx++) { int i = yy * _cw + xx; if ((_bits[i >> 6] & (1UL << (i & 63))) != 0) { seen = 1; break; } }
					if (seen == 0 && team != null && team._bits != null && team._cw == _cw)
						for (int yy = r * bh; yy < Math.Min(_ch, (r + 1) * bh) && seen == 0; yy++)
							for (int xx = c * bw; xx < Math.Min(_cw, (c + 1) * bw); xx++) { int i = yy * _cw + xx; if ((team._bits[i >> 6] & (1UL << (i & 63))) != 0) { seen = 2; break; } }
					sb.Append(seen == 1 ? '#' : seen == 2 ? '+' : '.');
				}
				outRows.Add(sb.ToString());
			}
			return outRows;
		}
	}
}
