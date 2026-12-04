using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Events;
using Terraria.ModLoader;
using Levy.Common.Targeting;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// BIOME BRIDGE (G4). Mirrors vanilla Player.UpdateBiomes (Player.cs: the Zone* bits from Main.SceneMetrics, the height zones, the tower and Old One's Army zones, the wall zones) and
	/// tModLoader's BiomeLoader.UpdateBiomes (every ModBiome.IsBiomeActive writes Player.modBiomeFlags), but for the body's own position instead of copying the commander (<see cref="BiomeMirror"/>, which every
	/// normal levy keeps). The tile scan is SceneMetrics.ScanAndExportToMain on a private SceneMetrics centred on the body (the same scan a client runs for its player; Main.SceneMetrics is swapped to it for the
	/// length of the pass so a biome that reads it, and ModSystem.TileCountsAvailable counters such as Calamity's BiomeTileCounterSystem, see this body and not the last scan).
	/// Result: Brimstone Crag, Sunken Sea, Abyss and every other mod biome read true or false for the body's own tiles (Calamity's TheCauldron mana x0.2 and Searing Lava read Player.ZoneUnderworldHeight and the
	/// Crag zone of the body's dummy; the Perforator Hive and Hive Mind read ZoneCrimson / ZoneCorrupt of the targeted dummy).
	/// Cost: one scan (Main.buffScanAreaWidth x Height tiles) per body every <see cref="Period"/> ticks, staggered per body, only when agent mode is on.
	/// </summary>
	public static class ParityBiomes
	{
		/// <summary>Ticks between scans of one body (a client rescans about every 10; the zones change over seconds, a body walks 4 tiles in that time).</summary>
		public const int Period = 30;
		private static SceneMetrics _scene;
		private static ModBiome[] _biomes;
		public static long Scans; public static double ScanMs;

		/// <summary>Called from SoldierNPC.SyncDummyTransform in place of BiomeMirror.Apply. True when this body keeps its own flags (an agent body); false: the caller mirrors the commander as before.</summary>
		public static bool Own(SoldierNPC s)
		{
			if (!Link.AgentMode.On || !AgentParity.IsAgent(s) || Main.netMode == NetmodeID.MultiplayerClient) return false;
			ParityState st = AgentParity.StateOf(s);
			uint now = Main.GameUpdateCount;
			if (st.BiomeStamp != uint.MaxValue && now - st.BiomeStamp < (uint)Period + (uint)(s.NPC.whoAmI % 7)) return true;
			Scan(s, st);
			return true;
		}

		/// <summary>Scan now (the lab, and a body that has just teleported).</summary>
		public static void Scan(SoldierNPC s, ParityState st)
		{
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			Player d = s.Dummy; Vector2 c = s.NPC.Center;
			d.position = s.NPC.position; // the zones read the dummy's own position (Center, height); the sync that called us has not set it yet on a first tick
			var saved = Main.SceneMetrics;
			try
			{
				_scene ??= new SceneMetrics();
				Main.SceneMetrics = _scene;
				_scene.ScanAndExportToMain(new SceneMetricsScanSettings { VisualScanArea = null, BiomeScanCenterPositionInWorld = c, ScanOreFinderData = false });
				VanillaZones(d, c);
				ModZones(d);
			}
			finally { Main.SceneMetrics = saved; }
			st.BiomeStamp = Main.GameUpdateCount; st.BiomeAt = c; st.Scans++; Scans++;
			ScanMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
		}

		/// <summary>The non-visual part of vanilla Player.UpdateBiomes, for a player standing at <paramref name="c"/>.</summary>
		private static void VanillaZones(Player p, Vector2 c)
		{
			var m = _scene;
			Point tp = c.ToTileCoordinates();
			int x = (int)c.X / 16, y = (int)c.Y / 16;
			Tile here = Framing.GetTileSafely(x, y);
			p.ZoneDungeon = m.DungeonTileCount >= 250 && c.Y > Main.worldSurface * 16.0 && here != null && Main.wallDungeon[here.WallType];
			p.ZoneLihzhardTemple = here != null && here.WallType == WallID.LihzahrdBrickUnsafe;
			p.behindBackWall = here != null && here.WallType > 0;
			p.ZoneCorrupt = m.EnoughTilesForCorruption;
			p.ZoneCrimson = m.EnoughTilesForCrimson;
			p.ZoneHallow = m.EnoughTilesForHallow;
			p.ZoneJungle = m.EnoughTilesForJungle && c.Y / 16f < Main.UnderworldLayer;
			p.ZoneSnow = m.EnoughTilesForSnow;
			p.ZoneDesert = m.EnoughTilesForDesert;
			p.ZoneGlowshroom = m.EnoughTilesForGlowingMushroom;
			p.ZoneMeteor = m.EnoughTilesForMeteor;
			p.ZoneWaterCandle = m.WaterCandleCount > 0;
			p.ZonePeaceCandle = m.PeaceCandleCount > 0;
			p.ZoneShadowCandle = m.ShadowCandleCount > 0;
			p.ZoneGraveyard = m.EnoughTilesForGraveyard;
			bool shimmerDepth = y > Main.worldSurface + 50.0 && y < Main.maxTilesY - 330 - 100;
			p.ZoneShimmer = m.EnoughTilesForShimmer & shimmerDepth;
			p.ZoneUndergroundDesert = p.behindBackWall && p.ZoneDesert && c.Y > Main.worldSurface && here != null && (WallID.Sets.Conversion.Sandstone[here.WallType] || WallID.Sets.Conversion.HardenedSand[here.WallType]);
			p.ZoneGranite = p.behindBackWall && here != null && (here.WallType == WallID.GraniteUnsafe || here.WallType == WallID.Granite);
			p.ZoneMarble = p.behindBackWall && here != null && (here.WallType == WallID.MarbleUnsafe || here.WallType == WallID.Marble);
			p.ZoneHive = p.behindBackWall && here != null && (here.WallType == WallID.HiveUnsafe || here.WallType == WallID.Hive);
			p.ZoneGemCave = p.behindBackWall && here != null && here.WallType >= WallID.AmethystUnsafe && here.WallType <= WallID.DiamondUnsafe;
			p.ZoneUnderworldHeight = tp.Y > Main.UnderworldLayer;
			p.ZoneRockLayerHeight = tp.Y <= Main.UnderworldLayer && tp.Y > Main.rockLayer;
			p.ZoneDirtLayerHeight = tp.Y <= Main.rockLayer && tp.Y > Main.worldSurface;
			p.ZoneOverworldHeight = tp.Y <= Main.worldSurface && tp.Y > Main.worldSurface * 0.35;
			p.ZoneSkyHeight = tp.Y <= Main.worldSurface * 0.35;
			p.ZoneBeach = WorldGen.oceanDepths(tp.X, tp.Y);
			p.ZoneRain = Main.raining && tp.Y <= Main.worldSurface;
			p.ZoneSandstorm = (Main.remixWorld ? tp.Y >= Main.rockLayer : tp.Y <= Main.worldSurface) && p.ZoneDesert && !p.ZoneBeach && Sandstorm.Happening;
			p.ZoneTowerStardust = p.ZoneTowerNebula = p.ZoneTowerVortex = p.ZoneTowerSolar = p.ZoneOldOneArmy = false;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active) continue;
				switch (n.type)
				{
					case NPCID.LunarTowerStardust: if (Vector2.Distance(c, n.Center) <= 4000f) p.ZoneTowerStardust = true; break;
					case NPCID.LunarTowerNebula: if (Vector2.Distance(c, n.Center) <= 4000f) p.ZoneTowerNebula = true; break;
					case NPCID.LunarTowerVortex: if (Vector2.Distance(c, n.Center) <= 4000f) p.ZoneTowerVortex = true; break;
					case NPCID.LunarTowerSolar: if (Vector2.Distance(c, n.Center) <= 4000f) p.ZoneTowerSolar = true; break;
					case NPCID.DD2EterniaCrystal: if (Vector2.Distance(c, n.Center) <= 4000f) p.ZoneOldOneArmy = true; break;
				}
			}
		}

		/// <summary>tModLoader's BiomeLoader.UpdateBiomes without the OnEnter / OnLeave / OnInBiome callbacks (those are the local client's scene effects): each ModBiome's IsBiomeActive, in load order.</summary>
		private static void ModZones(Player p)
		{
			_biomes ??= ModContent.GetContent<ModBiome>().OrderBy(b => b.Type).ToArray();
			if (_biomes.Length == 0 || BiomeMirror.FlagsField == null) return;
			var flags = BiomeMirror.FlagsField.GetValue(p) as BitArray;
			if (flags == null || flags.Length != _biomes.Length) { flags = new BitArray(_biomes.Length); BiomeMirror.FlagsField.SetValue(p, flags); }
			foreach (var b in _biomes)
			{
				bool on = false;
				try { on = b.IsBiomeActive(p); } catch (Exception) { }
				if (b.Type < flags.Length) flags[b.Type] = on;
			}
		}

		internal static void Reset() { _biomes = null; }
	}
}
