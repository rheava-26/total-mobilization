using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Levy.Common.Movement;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	/// <summary>
	/// TRAVEL LAB, the levymove course (LEVY_TRAVEL_COURSE=levymove): the three ordinary-levy movement cases Eve approved on 12-23, one station per leg, camps every 150 from 20.
	/// <list type="bullet">
	/// <item>spikes (80..95): the road's top row is spikes; a platform bridge three rows up spans it with room to spare (72..103), so a safe way exists.</item>
	/// <item>hot (230..245): the same with meteorite (a hot tile: On Fire!), bridge 222..253.</item>
	/// <item>hole (380): a 2-wide hole 6 deep; a wall 40 high stands on the far edge and the way on is the tunnel under it (4 rows tall) and a ramp up the far side.</item>
	/// <item>shaft2 (530) and shaft3 (680): the same with a shaft 18 deep (within the 20-row fall a level trip plans), 2 and 3 wide.</item>
	/// </list>
	/// Measured per levy (levies.csv): hazard strikes and their damage, seconds with On Fire!, and the seconds spent on each drop's lip (grounded on the surface row over the edge column or the hole), with the
	/// times the walk turned round there (lipFlips). Measurement only.
	/// </summary>
	public partial class CombatHarness
	{
		private static bool TvLevyMove;
		private struct TvLmDrop { public string Name; public int X, W, D, WallEnd; }
		private static readonly TvLmDrop[] TvLmDrops =
		{
			new TvLmDrop { Name = "hole2x6", X = 380, W = 2, D = 6, WallEnd = 412 },
			new TvLmDrop { Name = "shaft2x18", X = 530, W = 2, D = 18, WallEnd = 562 },
			new TvLmDrop { Name = "shaft3x18", X = 680, W = 3, D = 18, WallEnd = 713 },
		};
		private const int TvLmSpikeA = 80, TvLmSpikeB = 96, TvLmHotA = 230, TvLmHotB = 246, TvLmBridgePad = 8, TvLmWallH = 40;
		/// <summary>uturn (830): a 2-wide hole 10 deep in the road whose way on goes back under the road it was reached by (a tunnel 4 rows tall from 812 to 829): the goal is in the tunnel (LEVY_TRAVEL_TO=820 LEVY_TRAVEL_GOALDY=10; a map order counts 6 rows as arrived).</summary>
		private const int TvLmUturnX = 830, TvLmUturnW = 2, TvLmUturnD = 10, TvLmUturnFrom = 812;

		private static string TvLmFeature(float off)
		{
			if (off >= TvLmSpikeA - TvLmBridgePad && off < TvLmSpikeB + TvLmBridgePad) return "spikes";
			if (off >= TvLmHotA - TvLmBridgePad && off < TvLmHotB + TvLmBridgePad) return "hot";
			foreach (var d in TvLmDrops) if (off >= d.X - 6 && off < d.WallEnd + d.D + 2) return d.Name;
			if (off >= TvLmUturnFrom - 2 && off < TvLmUturnX + TvLmUturnW + 4) return "uturn";
			return "flat";
		}

		/// <summary>The heightmap: flat road at 0; each drop's hole and tunnel at -D to its wall's end, then a ramp up one row a column.</summary>
		private static void TvDefineLevyMove()
		{
			Array.Clear(TvElev, 0, TvElev.Length); Array.Clear(TvWater, 0, TvWater.Length);
			foreach (var d in TvLmDrops)
			{
				for (int i = d.X; i < d.WallEnd; i++) TvElev[i] = -d.D;
				for (int k = 0; k < d.D; k++) TvElev[d.WallEnd + k] = -d.D + k + 1;
			}
			for (int i = TvLmUturnX; i < TvLmUturnX + TvLmUturnW; i++) TvElev[i] = -TvLmUturnD;
		}

		/// <summary>After the heightmap is carved: the spike and meteorite strips with their bridges, the walls over the tunnels.</summary>
		private void TvBuildLevyMove()
		{
			for (int off = TvLmSpikeA; off < TvLmSpikeB; off++) TvSet(TvX0 + off, TvG, TileID.Spikes);
			for (int off = TvLmHotA; off < TvLmHotB; off++) TvSet(TvX0 + off, TvG, TileID.Meteorite);
			foreach (var (a, b) in new[] { (TvLmSpikeA, TvLmSpikeB), (TvLmHotA, TvLmHotB) })
				for (int off = a - TvLmBridgePad; off < b + TvLmBridgePad; off++) TvPlat(TvX0 + off, TvG - 3);
			foreach (var d in TvLmDrops)
				for (int off = d.X + d.W; off < d.WallEnd; off++)
					for (int y = TvG - TvLmWallH; y <= TvG + d.D - 5; y++) TvSet(TvX0 + off, y, TileID.GrayBrick);   // the wall stands on the hole's far edge; the tunnel under it is 4 rows tall (a body steps up the ramp's first row only with a row over its head)
			for (int off = TvLmUturnFrom; off < TvLmUturnX; off++) for (int y = TvG + TvLmUturnD - 4; y < TvG + TvLmUturnD; y++) TvAir(TvX0 + off, y);   // the tunnel under the road, back from the hole's foot
			_tvEvents.AppendLine($"levymove course: spikes {TvLmSpikeA}..{TvLmSpikeB - 1}, meteorite {TvLmHotA}..{TvLmHotB - 1} (platform bridges at row G-3, {TvLmBridgePad} past each end); "
				+ string.Join(", ", Array.ConvertAll(TvLmDrops, d => $"{d.Name} at {d.X} ({d.W} wide, {d.D} deep, wall {d.X + d.W}..{d.WallEnd - 1}, ramp {d.WallEnd}..{d.WallEnd + d.D - 1})"))
				+ $"; uturn at {TvLmUturnX} ({TvLmUturnW} wide, {TvLmUturnD} deep, the tunnel back under the road {TvLmUturnFrom}..{TvLmUturnX - 1})");
		}

		/// <summary>
		/// Per levy, per tick while travelling (the levymove course and the world course): hazard and lip bookkeeping. On a lip = grounded with one of the box's columns (as the tile collision counts them) over a floor and
		/// the other over a drop of 3 rows or more: the place a body stands to step into a hole. A spell of 3 s there is logged with the body's state and route.
		/// </summary>
		private void TvLmTrack(TvLevy l, NPC n, SoldierNPC sn, float offNow)
		{
			l.HazHits = sn.HazardHits; l.HazDmg = sn.HazardDamageTotal;
			if (n.HasBuff(BuffID.OnFire)) l.FireTicks++;
			bool onLip = false;
			if (n.velocity.Y == 0f)
			{
				int fy = (int)((n.Bottom.Y - 1f) / 16f), x0 = (int)(n.position.X / 16f), x1 = (int)Math.Ceiling((n.position.X + n.width) / 16f) - 1;
				bool Drop(int x) { for (int k = 1; k <= 3; k++) if (TileNav.IsFloor(x, fy + k) || TileNav.IsSolid(x, fy + k)) return false; return true; }
				if (x0 < x1) { bool l0 = TileNav.IsFloor(x0, fy + 1), l1 = TileNav.IsFloor(x1, fy + 1); onLip = (l0 && !l1 && Drop(x1)) || (l1 && !l0 && Drop(x0)); }
			}
			if (onLip)
			{
				l.LipTicks++;
				int sgn = n.velocity.X > 0.05f ? 1 : n.velocity.X < -0.05f ? -1 : 0;
				if (sgn != 0 && l.LipSign != 0 && sgn != l.LipSign) l.LipFlips++;
				if (sgn != 0) l.LipSign = sgn;
				if (!l.OnLip) { l.OnLip = true; l.LipEps++; l.LipFrom = _tvTick; }
				if (_tvTick - l.LipFrom == 180 && l.LipLong < 4) { l.LipLong++; _tvEvents.AppendLine($"t={_tvTick} {l.Rec.Name}({l.Gear}) ON A LIP 3 s at {offNow:0.00} ({TvFeature(offNow)}) v={n.velocity.X:0.00},{n.velocity.Y:0.00} flips={l.LipFlips} why={sn.StillReason()} dropWhy={sn.DropWhy} {sn.DebugRoute()} {TvTiles(n)}"); }
			}
			else { l.OnLip = false; l.LipSign = 0; }
		}
	}
}
