using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;
using Levy.Common.Movement;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// What a player's placement allows, and the plain words for a refusal. Agent bodies only.
	/// <para/>LEVY_PLACEWHY=0 keeps the earlier attach rule and refusal texts. LEVY_PLACEFIT=0 keeps a multi-tile object on the asked tile only.
	/// </summary>
	internal static class PlaceRules
	{
		internal static readonly bool WhyOn = Environment.GetEnvironmentVariable("LEVY_PLACEWHY") != "0";

		private static string P(int x, int y) => "(" + x + "," + y + ")";

		/// <summary>Grass seeds and moss go ONTO their base block, as a player sows them.</summary>
		internal static bool SowsOnto(int create, int x, int y)
		{
			if (!WhyOn || create < 0) return false;
			Tile t = Main.tile[x, y]; if (!t.HasTile || t.IsActuated) return false;
			if (TileID.Sets.Grass[create] && create != TileID.MinecartTrack && create != 477 && create != 492) return t.TileType == TileID.Dirt;
			if (TileID.Sets.GrassSpecial[create]) return t.TileType == TileID.Mud;
			if (TileID.Sets.NeedsGrassFraming[create]) return t.TileType == TileID.Sets.NeedsGrassFramingDirt[create];
			if (Main.tileMoss[create]) return t.TileType == TileID.Stone || t.TileType == TileID.GrayBrick;
			return false;
		}

		/// <summary>A player's attach rule for a one-tile block (Player.PlaceThing_Tiles_BlockPlacementForAssortedThings): a solid block, beam or rope on one of the four sides, or a wall there or behind.
		/// A platform also takes any tile round it. A tree, a plant, furniture or liquid beside the tile holds nothing.</summary>
		internal static bool PlayerAttaches(int x, int y, int create)
		{
			if (SowsOnto(create, x, y)) return true;
			if (Main.tile[x, y].WallType > 0) return true;
			if (Main.tileAlch[create] || create == 227 || (create >= 275 && create <= 277)) return true;
			bool any = TileID.Sets.CanPlaceNextToNonSolidTile[create];
			int[] dx = { -1, 1, 0, 0 }, dy = { 0, 0, -1, 1 };
			for (int k = 0; k < 4; k++)
			{
				Tile u = Main.tile[x + dx[k], y + dy[k]];
				if (u.WallType > 0) return true;
				if (u.HasTile && (any || Main.tileSolid[u.TileType] || TileID.Sets.IsBeam[u.TileType] || Main.tileRope[u.TileType] || u.TileType == TileID.MinecartTrack)) return true;
			}
			if (TileID.Sets.Platforms[create])
				for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (Main.tile[x + i, y + j].HasTile) return true;
			return false;
		}

		internal static string NothingToAttach(int x, int y, string what) =>
			$"nothing at {P(x, y)} can hold a {what}. It needs a solid block right beside it (left, right, above or below) or a background wall, as for any player. A tree, a plant or furniture does not hold it. Build outward from the ground or a wall.";

		internal static string Occupied(int x, int y)
		{
			string name = AgentWorld.TileName(x, y);
			if (!WhyOn) return $"{P(x, y)} is occupied by {name}; mine it first";
			Tile t = Main.tile[x, y];
			if (TileID.Sets.IsATreeTrunk[t.TileType] || t.TileType == TileID.PalmTree) return $"{P(x, y)} is occupied by a tree. A block can't go into a tree. Chop it first with an axe, or pick an open tile beside it.";
			if (Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType] && !Main.tile[x, y - 1].HasTile)
				return $"{P(x, y)} is occupied by {name}: that is the ground itself. To put something on it, place at {P(x, y - 1)}.";
			return $"{P(x, y)} is occupied by {name}; mine it first";
		}

		/// <summary>Why a tile can't be broken: what stands on it, when something does.</summary>
		internal static string CantBreak(int x, int y, string otherwise)
		{
			if (!WhyOn || y < 1) return otherwise;
			Tile a = Main.tile[x, y - 1];
			if (!a.HasTile || a.TileType == Main.tile[x, y].TileType) return otherwise;
			bool tree = TileID.Sets.IsATreeTrunk[a.TileType] || a.TileType == TileID.PalmTree;
			bool held = tree || TileID.Sets.BasicChest[a.TileType] || TileID.Sets.BasicDresser[a.TileType] || a.TileType == TileID.DemonAltar || a.TileType == TileID.Hellforge || a.TileType == TileID.MushroomTrees;
			if (!held) return otherwise;
			string on = tree ? "a tree" : "a " + AgentWorld.TileName(x, y - 1);
			return $"{AgentWorld.TileName(x, y)} at {P(x, y)} can't be broken now: {on} stands on it, and that stops any player too. {(tree ? $"Chop the tree first (body_mine {P(x, y - 1)} with an axe)" : $"Take the {AgentWorld.TileName(x, y - 1)} off first")}, or dig beside it.";
		}

		/// <summary>How to make the asked spot take a multi-tile object: which gap to fill, which bump or slope to mine.</summary>
		internal static string FootprintFix(TileObjectData d, int x, int y, AgentBody b)
		{
			const string Plain = "Pick another spot, or clear and flatten the ground first (mine the bumps, place blocks in the dips)";
			if (!WhyOn || d == null) return Plain;
			var fix = new List<string>();
			try
			{
				int x0 = x - d.Origin.X, y0 = y - d.Origin.Y;
				for (int i = 0; i < d.Width; i++)
					for (int j = 0; j < d.Height && fix.Count < 4; j++)
					{
						int tx = x0 + i, ty = y0 + j; Tile t = Main.tile[tx, ty];
						if (t.HasTile && !Main.tileCut[t.TileType] && !TileID.Sets.BreakableWhenPlacing[t.TileType]) fix.Add($"mine the bump at {P(tx, ty)}");
					}
				if (d.AnchorBottom.type != Terraria.Enums.AnchorType.None)
					for (int i = 0; i < d.Width && fix.Count < 6; i++)
					{
						int tx = x0 + i, ty = y0 + d.Height; Tile t = Main.tile[tx, ty];
						if (!t.HasTile || !(Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType])) fix.Add($"fill the gap at {P(tx, ty)} with a block");
						else if (t.IsHalfBlock || t.Slope != SlopeType.Solid) fix.Add($"mine the slope at {P(tx, ty)} and put a block back there");
					}
			}
			catch (Exception) { }
			return fix.Count == 0 ? Plain : "To make this spot fit: " + string.Join(", ", fix) + ". Or pick another spot";
		}
	}

	internal sealed partial class PlaceAction
	{
		internal static readonly bool PlaceFitOn = Environment.GetEnvironmentVariable("LEVY_PLACEFIT") != "0";
		/// <summary>Set for the agent's own body_place (not a script's planned cell): a standing object that does not fit the asked tile goes to the nearest spot in reach that takes it, as a player moves the cursor.</summary>
		internal bool Near;
		private Point? _asked;
		internal const int FitTilesX = 4, FitTilesY = 3;

		/// <summary>The nearest cursor tile to the asked one where the game takes this object: first from where the body stands, then from a spot it can walk to. Only objects that stand on the ground move (never a door or a painting).</summary>
		private Point? FitNear(AgentBody b, Item it, TileObjectData data)
		{
			if (data.AnchorBottom.type == Terraria.Enums.AnchorType.None || data.AnchorWall || data.AnchorTop.type != Terraria.Enums.AnchorType.None) return null;
			var spots = new List<Point>();
			for (int dx = -FitTilesX; dx <= FitTilesX; dx++)
				for (int dy = -FitTilesY; dy <= FitTilesY; dy++)
					if ((dx != 0 || dy != 0) && WorldGen.InWorld(_t.X + dx, _t.Y + dy, 5)) spots.Add(new Point(_t.X + dx, _t.Y + dy));
			Point from = _t;
			spots.Sort((p, q) => (Math.Abs(p.X - from.X) + 2 * Math.Abs(p.Y - from.Y)).CompareTo(Math.Abs(q.X - from.X) + 2 * Math.Abs(q.Y - from.Y)));
			int dir = b.Npc.NPC.direction == 0 ? 1 : b.Npc.NPC.direction;
			var fits = new List<Point>();
			foreach (var p in spots)
			{
				bool can = false;
				try { can = TileObject.CanPlace(p.X, p.Y, it.createTile, it.placeStyle, dir, out _, onlyCheck: true) || TileObject.CanPlace(p.X, p.Y, it.createTile, it.placeStyle, -dir, out _, onlyCheck: true); }
				catch (Exception) { }
				if (!can) continue;
				if (AgentWorld.InReach(b.Npc.NPC.position, p.X, p.Y, it.tileBoost)) return p;
				fits.Add(p);
			}
			foreach (var p in fits) if (AgentWorld.StandFor(b.Npc.NPC.Bottom, p.X, p.Y, it.tileBoost, false, out _)) return p;
			return null;
		}
	}
}
