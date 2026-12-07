using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Perception
{
	/// <summary>A notable thing an agent saw on its screen (lit): ore, chest, pot, crystal, altar, herb, station, door, bed, tree, dropped item.</summary>
	public sealed class SeenThing
	{
		public string Kind, Name; public int X, Y; public int Type; public int Chest = -1; public int Stack;
		public float Dist; // tiles from the body
	}

	/// <summary>An NPC or player an agent perceives: on screen and lit (Visible) or only heard (a sound cue).</summary>
	public sealed class SeenBeing
	{
		public string Kind; // enemy, boss, town, agent, levy, player, critter
		public string Name; public int Who; public float X, Y, Dist; public int Life, LifeMax; public bool Visible; public string Sound; public int Type; public bool Boss;
	}

	/// <summary>One agent's view from the latest shared scan: its screen rectangle, the light over it, and what it saw and heard.</summary>
	public sealed class AgentView
	{
		public uint Tick; public Rectangle Rect; public LightField Light; public Vector2 Body;
		public readonly List<SeenThing> Things = new();
		public readonly List<SeenBeing> Beings = new();
		public readonly Dictionary<string, int> Counts = new(); // biome tiles, liquids, air
		public int LitTiles, Tiles;
		public bool CarriesLight; public bool Spelunker;
		/// <summary>Perception perks, as a player's buffs/flags give them: Hunter (enemies through darkness and walls, over the screen), Dangersense (traps, over the screen), NightOwl (lit reaches further: the seen-light threshold is lower).</summary>
		public bool Hunter, Danger, NightOwl; public byte SeenByte = LightModel.SeenByte;
		public bool IsLit(int x, int y) => Light.LitAt(x, y, SeenByte);
	}

	/// <summary>
	/// The shared perception scan: one pass every <see cref="AgentMode.ScanEvery"/> ticks for ALL agents. Screens that overlap share one light computation
	/// (rectangles are merged into clusters first); one pass over NPCs, players and dropped items feeds every agent. Each agent's status is a view into that pass,
	/// so ten agents standing together cost little more than one.
	/// </summary>
	public static class WorldScan
	{
		/// <summary>A player's screen at 1920x1080 and zoom 1: 120 x 68 tiles.</summary>
		public static int ScreenW = 120, ScreenH = 68;
		public const int LightPad = 24, HearTiles = 60, SpelunkerTiles = 40;
		public static int LastClusters; public static long Passes;

		public static void Reset() { Passes = 0; }

		public static Rectangle ScreenOf(Vector2 body)
		{
			int cx = (int)(body.X / 16f), cy = (int)(body.Y / 16f);
			return new Rectangle(cx - ScreenW / 2, cy - ScreenH / 2, ScreenW, ScreenH);
		}

		private sealed class Cluster { public Rectangle Box; public LightField Field; public readonly List<(Agent A, Vector2 P, Rectangle R)> Members = new(); }
		/// <summary>The cycle's work units: one agent each, in cluster order (a cluster's light is computed by its first unit and reused by the rest).</summary>
		private static readonly List<(Cluster C, int M)> _units = new();
		/// <summary>Extra margin of a shared light field, so bodies that move during the cycle stay inside it.</summary>
		public const int MoveMargin = 8;
		private static List<Cluster> _plan = new(); private static List<Vector2> _carried = new(); private static Dictionary<Agent, bool> _carries = new();

		/// <summary>Groups the agents' screens into clusters (overlapping screens share one light field) and notes who carries light.</summary>
		private static void Plan(List<Agent> agents)
		{
			_carried = new List<Vector2>(); _carries = new Dictionary<Agent, bool>();
			var clusters = new List<Cluster>();
			foreach (var a in agents)
			{
				var p = a.Position; if (!p.HasValue) continue;
				var r = ScreenOf(p.Value);
				bool c = CarriesLight(a); _carries[a] = c; if (c) _carried.Add(p.Value);
				var hit = clusters.FirstOrDefault(k => k.Box.Intersects(r));
				if (hit == null) { hit = new Cluster { Box = r }; clusters.Add(hit); } else hit.Box = Rectangle.Union(hit.Box, r);
				hit.Members.Add((a, p.Value, r));
			}
			for (bool merged = true; merged;)
			{
				merged = false;
				for (int i = 0; i < clusters.Count && !merged; i++) for (int j = i + 1; j < clusters.Count && !merged; j++)
						if (clusters[i].Box.Intersects(clusters[j].Box)) { clusters[i].Box = Rectangle.Union(clusters[i].Box, clusters[j].Box); clusters[i].Members.AddRange(clusters[j].Members); clusters.RemoveAt(j); merged = true; }
			}
			LastClusters = clusters.Count; _plan = clusters;
			_units.Clear(); foreach (var c in clusters) for (int m = 0; m < c.Members.Count; m++) _units.Add((c, m));
		}

		private static void ScanCluster(Cluster c)
		{
			var f = LightModel.Compute(c.Box.X - LightPad, c.Box.Y - LightPad, c.Box.Width + 2 * LightPad, c.Box.Height + 2 * LightPad, _carried);
			foreach (var (a, p, r) in c.Members)
			{
				var v = new AgentView { Tick = Main.GameUpdateCount, Rect = r, Light = f, Body = p, CarriesLight = _carries.TryGetValue(a, out bool cl) && cl, Spelunker = Perk(a, BuffID.Spelunker, d => d.findTreasure) };
				Perks(a, v);
				ScanTiles(a, v);
				a.View = v;
			}
			var who = c.Members.Select(m => m.A).ToList();
			ScanBeings(who); ScanItems(who);
		}

		/// <summary>Every agent's view at once (lab and setup).</summary>
		public static void Pass(List<Agent> agents)
		{
			Passes++; Plan(agents);
			foreach (var c in _plan) ScanCluster(c);
		}

		/// <summary>The scan spread over <see cref="AgentMode.ScanEvery"/> ticks: the clusters are planned on the first tick of a cycle and one agent at a time is scanned
		/// on the following ticks (the first agent of a cluster computes its light, the others reuse it), so no single tick pays for every agent. Returns the agents refreshed now.</summary>
		public static List<Agent> Tick(List<Agent> agents)
		{
			int every = Math.Max(1, AgentMode.ScanEvery), phase = (int)(Main.GameUpdateCount % (uint)every);
			if (phase == 0) { Passes++; Plan(agents); }
			var done = new List<Agent>();
			for (int u = phase; u < _units.Count; u += every)
			{
				var (c, m) = _units[u];
				var a = c.Members[m].A;
				if (!agents.Contains(a)) continue;
				var p = a.Position; if (!p.HasValue) continue;
				var r = ScreenOf(p.Value);
				if (c.Field == null || !c.Field.Contains(r.Left, r.Top) || !c.Field.Contains(r.Right - 1, r.Bottom - 1))
				{
					var box = c.Field == null ? Rectangle.Union(c.Box, r) : r;
					int pad = LightPad + MoveMargin;
					c.Field = LightModel.Compute(box.X - pad, box.Y - pad, box.Width + 2 * pad, box.Height + 2 * pad, _carried);
				}
				var v = new AgentView { Tick = Main.GameUpdateCount, Rect = r, Light = c.Field, Body = p.Value, CarriesLight = _carries.TryGetValue(a, out bool cl) && cl, Spelunker = Perk(a, BuffID.Spelunker, d => d.findTreasure) };
				Perks(a, v);
				ScanTiles(a, v);
				a.View = v;
				var one = new List<Agent> { a };
				ScanBeings(one); ScanItems(one);
				done.Add(a);
			}
			return done;
		}

		// ------------------------------------------------------------------------------------------------ tiles
		private static void ScanTiles(Agent a, AgentView v)
		{
			var r = v.Rect; var f = v.Light; var seenKey = new HashSet<long>();
			int bx = (int)(v.Body.X / 16f), by = (int)(v.Body.Y / 16f);
			int x0 = Math.Max(1, r.Left), x1 = Math.Min(Main.maxTilesX - 2, r.Right), y0 = Math.Max(1, r.Top), y1 = Math.Min(Main.maxTilesY - 2, r.Bottom);
			var counts = v.Counts;
			for (int y = y0; y < y1; y++)
				for (int x = x0; x < x1; x++)
				{
					v.Tiles++;
					Tile t = Main.tile[x, y];
					bool lit = v.IsLit(x, y);
					bool dang = !lit && v.Danger && t.HasTile && IsTrap(t.TileType) && Math.Abs(x - bx) <= SpelunkerTiles && Math.Abs(y - by) <= SpelunkerTiles;
					bool spel = !lit && v.Spelunker && t.HasTile && Math.Abs(x - bx) <= SpelunkerTiles && Math.Abs(y - by) <= SpelunkerTiles && SpelunkerSees(t.TileType);
					if (!lit && !spel && !dang) continue;
					if (lit)
					{
						v.LitTiles++;
						a.Explored.See(x, y); ExploredMap.Team.See(x, y);
						if (!t.HasTile || !Main.tileSolid[t.TileType]) { if (t.LiquidAmount == 0) Inc(counts, x < bx ? "air_w" : "air_e"); }
						if (t.LiquidAmount > 0) Inc(counts, t.LiquidType == LiquidID.Lava ? "lava" : t.LiquidType == LiquidID.Honey ? "honey" : t.LiquidType == LiquidID.Shimmer ? "shimmer" : "water");
						Biome(counts, t);
						if (t.WallType > 0 && t.WallType < Main.wallHouse.Length && Main.wallHouse[t.WallType]) { Inc(counts, "house_wall"); counts.TryGetValue("house_x", out int hx); counts["house_x"] = hx + x; counts.TryGetValue("house_y", out int hy); counts["house_y"] = hy + y; }
						if (y > Main.worldSurface && t.HasTile && (t.TileType == TileID.Sand || t.TileType == TileID.Sandstone || t.TileType == TileID.HardenedSand)) Inc(counts, "b_udesert");
					}
					if (!t.HasTile) continue;
					var th = Classify(t, x, y);
					if (th == null) continue;
					long key = ((long)th.X << 32) | (uint)th.Y;
					if (th.Kind != "ore" && th.Kind != "gem" && !seenKey.Add(key)) continue;
					th.Dist = Vector2.Distance(new Vector2(th.X, th.Y), new Vector2(bx, by));
					v.Things.Add(th);
				}
		}

		private static void Inc(Dictionary<string, int> d, string k) { d.TryGetValue(k, out int n); d[k] = n + 1; }

		private static void Biome(Dictionary<string, int> c, Tile t)
		{
			if (t.HasTile)
			{
				int y = t.TileType;
				if (TileID.Sets.Corrupt[y]) Inc(c, "b_corruption");
				else if (TileID.Sets.Crimson[y]) Inc(c, "b_crimson");
				else if (TileID.Sets.Hallow[y]) Inc(c, "b_hallow");
				else if (y == TileID.LihzahrdBrick) { Inc(c, "b_temple"); Inc(c, "b_jungle"); }
				else if (y == TileID.JungleGrass || y == TileID.LihzahrdBrick || y == TileID.JunglePlants || y == TileID.JungleVines) Inc(c, "b_jungle");
				else if (y == TileID.SnowBlock || y == TileID.IceBlock || y == TileID.CorruptIce || y == TileID.FleshIce || y == TileID.HallowedIce) Inc(c, "b_snow");
				else if (y == TileID.Sand || y == TileID.Sandstone || y == TileID.HardenedSand) Inc(c, "b_desert");
				else if (y == TileID.MushroomGrass) Inc(c, "b_mushroom");
				else if (y == TileID.BlueDungeonBrick || y == TileID.GreenDungeonBrick || y == TileID.PinkDungeonBrick) Inc(c, "b_dungeon");
				else if (y == TileID.Hive) Inc(c, "b_hive");
				else if (y == TileID.Marble) Inc(c, "b_marble");
				else if (y == TileID.Granite) Inc(c, "b_granite");
				else if (y == TileID.Mud) Inc(c, "b_mud");
				else if (y == TileID.Ash) Inc(c, "b_ash");
				else if (y == TileID.Stone) Inc(c, "b_stone");
				else if (y == TileID.Dirt || y == TileID.Grass) Inc(c, "b_dirt");
				else if (y >= TileID.Count) Inc(c, "b_mod:" + (TileLoader.GetTile(y)?.Mod.Name ?? "?"));
			}
		}

		private static Dictionary<int, string> _tileNames;
		/// <summary>A tile's player-facing name: the name of the item that places it (Copper Ore, Wooden Chest...), else its internal name. The table is built once.</summary>
		public static string TileName(int type, int style = 0)
		{
			if (_tileNames == null)
			{
				var d = new Dictionary<int, string>();
				try { foreach (var kv in ContentSamples.ItemsByType) { var it = kv.Value; if (it.createTile >= 0 && it.placeStyle == 0 && !d.ContainsKey(it.createTile)) d[it.createTile] = it.Name; } } catch (Exception) { }
				_tileNames = d;
			}
			if (_tileNames.TryGetValue(type, out var n) && !string.IsNullOrEmpty(n)) return n;
			string s = type < TileID.Count ? TileID.Search.GetName(type) : TileLoader.GetTile(type)?.Name ?? ("tile " + type);
			_tileNames[type] = s;
			return s;
		}

		private static readonly string[] Herbs = { "Daybloom", "Moonglow", "Blinkroot", "Deathweed", "Waterleaf", "Fireblossom", "Shiverthorn" };

		/// <summary>What a tile is, if it is something a player would note. Multi-tile objects are reported once, at their top-left tile.</summary>
		public static SeenThing Classify(Tile t, int x, int y)
		{
			int ty = t.TileType, fx = t.TileFrameX / 18, fy = t.TileFrameY / 18;
			if (TileID.Sets.Ore[ty]) return new SeenThing { Kind = "ore", Name = TileName(ty), X = x, Y = y, Type = ty };
			if (ty >= TileID.Sapphire && ty <= TileID.Amethyst || ty == TileID.ExposedGems || ty == TileID.Diamond) return new SeenThing { Kind = "gem", Name = TileName(ty), X = x, Y = y, Type = ty };
			if (TileID.Sets.BasicChest[ty] || ty == TileID.Containers || ty == TileID.Containers2)
			{
				int ox = x - fx % 2, oy = y - fy % 2;
				return new SeenThing { Kind = "chest", Name = ChestName(ty, t.TileFrameX / 36), X = ox, Y = oy, Type = ty, Chest = Chest.FindChest(ox, oy) };
			}
			switch (ty)
			{
				case TileID.Pots: return new SeenThing { Kind = "pot", Name = "Pot", X = x - fx % 2, Y = y - fy % 2, Type = ty };
				case TileID.Heart: return new SeenThing { Kind = "life_crystal", Name = "Life Crystal", X = x - fx % 2, Y = y - fy % 2, Type = ty };
				case TileID.ManaCrystal: return new SeenThing { Kind = "mana_crystal", Name = "Mana Crystal", X = x - fx % 2, Y = y - fy % 2, Type = ty };
				case TileID.LifeFruit: return new SeenThing { Kind = "life_fruit", Name = "Life Fruit", X = x - fx % 2, Y = y - fy % 2, Type = ty };
				case TileID.DemonAltar: return new SeenThing { Kind = "altar", Name = t.TileFrameX >= 54 ? "Crimson Altar" : "Demon Altar", X = x - fx % 3, Y = y - fy % 2, Type = ty };
				case TileID.ShadowOrbs: return new SeenThing { Kind = "orb", Name = t.TileFrameX >= 36 ? "Crimson Heart" : "Shadow Orb", X = x - fx % 2, Y = y - fy % 2, Type = ty };
				case TileID.Larva: return new SeenThing { Kind = "larva", Name = "Larva", X = x - fx % 3, Y = y - fy % 3, Type = ty };
				case TileID.MatureHerbs: case TileID.BloomingHerbs:
					return new SeenThing { Kind = "herb", Name = (fx >= 0 && fx < Herbs.Length ? Herbs[fx] : "Herb") + (ty == TileID.BloomingHerbs ? " (blooming)" : ty == TileID.MatureHerbs ? " (mature)" : ""), X = x, Y = y, Type = ty };
				case TileID.Trees:
					{ Tile below = Main.tile[x, y + 1]; if (below.HasTile && below.TileType == TileID.Trees) return null; return new SeenThing { Kind = "tree", Name = "Tree", X = x, Y = y, Type = ty }; }
				case TileID.ClosedDoor: case TileID.OpenDoor:
					{ Tile above = Main.tile[x, y - 1]; if (above.HasTile && (above.TileType == TileID.ClosedDoor || above.TileType == TileID.OpenDoor)) return null; return new SeenThing { Kind = "door", Name = ty == TileID.OpenDoor ? "Door (open)" : "Door", X = x, Y = y, Type = ty }; }
				case TileID.Beds: return Once(t, x, y, "bed", "Bed");
				case TileID.WorkBenches: case TileID.Furnaces: case TileID.Anvils: case TileID.MythrilAnvil: case TileID.Hellforge: case TileID.Bottles: case TileID.Sawmill: case TileID.Loom:
				case TileID.TinkerersWorkbench: case TileID.AdamantiteForge: case TileID.Tables: case TileID.Chairs: case TileID.CookingPots: case TileID.Kegs: case TileID.ImbuingStation: case TileID.HeavyWorkBench:
					return Once(t, x, y, "station", TileName(ty));
				case TileID.Torches: return Once(t, x, y, "torch", "Torch");
				case TileID.Campfire: return Once(t, x, y, "station", "Campfire");
				case TileID.HangingLanterns when t.TileFrameY / 36 == 9: return Once(t, x, y, "station", "Heart Lantern");
				case TileID.Explosives: return new SeenThing { Kind = "hazard", Name = "Explosives", X = x, Y = y, Type = ty };
				case TileID.Spikes: case TileID.WoodenSpikes: return Once(t, x, y, "hazard", "Spikes");
				case TileID.Traps: return Once(t, x, y, "hazard", t.TileFrameY / 18 == 0 ? "Dart Trap" : "Trap");
				case TileID.LandMine: return Once(t, x, y, "hazard", "Land Mine");
				case TileID.PressurePlates: return Once(t, x, y, "hazard", "Pressure Plate");
				case TileID.GeyserTrap: return Once(t, x, y, "hazard", "Geyser Trap");
				case TileID.Hellstone: return new SeenThing { Kind = "ore", Name = "Hellstone", X = x, Y = y, Type = ty };
				case TileID.Obsidian: return null;
				case TileID.Statues: return Once(t, x, y, "statue", "Statue");
				case TileID.Sunflower: return Once(t, x, y, "plant", "Sunflower");
				case TileID.Teleporter: return Once(t, x, y, "station", "Teleporter");
				case TileID.TeleportationPylon: return Once(t, x, y, "pylon", "Pylon");
				case TileID.WaterFountain: return null;
			}
			return null;
		}

		/// <summary>A multi-tile object counted once: only the tile with no same-type tile to its left or above.</summary>
		private static SeenThing Once(Tile t, int x, int y, string kind, string name)
		{
			Tile l = Main.tile[x - 1, y], u = Main.tile[x, y - 1];
			if (l.HasTile && l.TileType == t.TileType) return null;
			if (u.HasTile && u.TileType == t.TileType) return null;
			return new SeenThing { Kind = kind, Name = name, X = x, Y = y, Type = t.TileType };
		}

		private static string ChestName(int type, int style)
		{
			if (type == TileID.Containers)
				return style switch { 0 => "Wooden Chest", 1 => "Gold Chest", 2 => "Locked Gold Chest", 3 => "Shadow Chest", 4 => "Locked Shadow Chest", 5 => "Barrel", 6 => "Trash Can", 8 => "Rich Mahogany Chest", 10 => "Ivy Chest", 11 => "Frozen Chest", 12 => "Living Wood Chest", 13 => "Skyware Chest", 15 => "Web Covered Chest", 16 => "Lihzahrd Chest", 17 => "Water Chest", _ => "Chest" };
			return TileName(type);
		}

		// ------------------------------------------------------------------------------------------------ beings
		private static void ScanBeings(List<Agent> agents)
		{
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.lifeMax <= 1 && !n.townNPC) continue;
				foreach (var a in agents)
				{
					var v = a.View; if (v == null) continue;
					if (n.ModNPC is SoldierNPC sn && sn.Record != null && sn.Record.Id == a.LevyId) continue;
					float d = Vector2.Distance(n.Center, v.Body) / 16f;
					int tx = (int)(n.Center.X / 16f), ty = (int)(n.Center.Y / 16f);
					bool onScreen = v.Rect.Contains(tx, ty);
					bool visible = onScreen && (v.IsLit(tx, ty) || n.boss || d < 3f || Glows(n));
					string kind0 = n.townNPC ? "town" : n.friendly || n.CountsAsACritter || n.lifeMax <= 5 ? "critter" : "enemy";
					if (!visible && onScreen && v.Hunter && kind0 == "enemy") visible = true;   // Hunter: hostile creatures shown through darkness and walls
					string kind = n.ModNPC is SoldierNPC sn2 ? (AgentRegistry.ByLevy(sn2.Record?.Id ?? -1) != null ? "agent" : "levy") : n.townNPC ? "town" : n.boss ? "boss" : n.friendly || n.CountsAsACritter || n.lifeMax <= 5 ? "critter" : "enemy";
					if (visible)
						v.Beings.Add(new SeenBeing { Kind = kind, Name = BeingName(n), Who = i, X = n.Center.X, Y = n.Center.Y, Dist = d, Life = n.life, LifeMax = n.lifeMax, Visible = true, Type = n.type, Boss = n.boss });
					else if ((kind == "enemy" || kind == "boss") && d <= HearTiles)
					{
						string s = SoundCues.Of(n);
						if (s != null) v.Beings.Add(new SeenBeing { Kind = kind, Name = BeingName(n), Who = i, X = n.Center.X, Y = n.Center.Y, Dist = d, Visible = false, Sound = s, Type = n.type, Boss = n.boss });
					}
				}
			}
			for (int p = 0; p < Main.maxPlayers; p++)
			{
				Player pl = Main.player[p];
				if (pl == null || !pl.active || pl.dead || pl.name == AgentWorldDriver.CommanderName) continue;
				foreach (var a in agents)
				{
					var v = a.View; if (v == null) continue;
					int tx = (int)(pl.Center.X / 16f), ty = (int)(pl.Center.Y / 16f);
					if (v.Rect.Contains(tx, ty) && (v.IsLit(tx, ty)))
						v.Beings.Add(new SeenBeing { Kind = "player", Name = pl.name, Who = p, X = pl.Center.X, Y = pl.Center.Y, Dist = Vector2.Distance(pl.Center, v.Body) / 16f, Life = pl.statLife, LifeMax = pl.statLifeMax2, Visible = true });
				}
			}
		}

		private static bool Glows(NPC n) => n.type == NPCID.FireImp || n.type == NPCID.Hellbat || n.type == NPCID.LavaSlime || n.type == NPCID.DemonEye || n.type == NPCID.WanderingEye || n.type == NPCID.MeteorHead;

		public static string BeingName(NPC n)
		{
			if (n.ModNPC is SoldierNPC sn && sn.Record != null) return sn.Record.Name;
			if (n.townNPC && !string.IsNullOrEmpty(n.GivenName)) return n.GivenName + " the " + n.TypeName;
			return n.TypeName;
		}

		// ------------------------------------------------------------------------------------------------ dropped items
		private static void ScanItems(List<Agent> agents)
		{
			for (int i = 0; i < Main.maxItems; i++)
			{
				Item it = Main.item[i];
				if (it == null || !it.active || it.stack <= 0) continue;
				int tx = (int)(it.Center.X / 16f), ty = (int)(it.Center.Y / 16f);
				foreach (var a in agents)
				{
					var v = a.View; if (v == null || !v.Rect.Contains(tx, ty)) continue;
					bool star = it.type == ItemID.FallenStar;
					if (!star && !v.IsLit(tx, ty)) continue;
					v.Things.Add(new SeenThing { Kind = star ? "fallen_star" : "item", Name = it.Name, X = tx, Y = ty, Type = it.type, Stack = it.stack, Chest = i, Dist = Vector2.Distance(it.Center, v.Body) / 16f });
				}
			}
		}

		// ------------------------------------------------------------------------------------------------ helpers
		/// <summary>True when the body has its own light: torches (or a glowstick/flare) in the bag, a mining helmet, or the Shine buff.</summary>
		public static bool CarriesLight(Agent a)
		{
			var b = a.Body;
			if (b != null)
			{
				try
				{
					var bag = b.Bag;
					if (bag != null) foreach (var it in bag) if (it != null && !it.IsAir && (ItemID.Sets.Torches[it.type] || it.type == ItemID.Glowstick || it.type == ItemID.StickyGlowstick)) return true;
					var arm = b.Armor;
					if (arm != null) foreach (var it in arm) if (it != null && !it.IsAir && (it.type == ItemID.MiningHelmet || it.type == ItemID.UltrabrightHelmet)) return true;
				}
				catch (Exception) { }
			}
			if (HasBuff(a, BuffID.Shine)) return true;
			var s = a.Soldier;
			if (s?.Record?.Gear != null)
			{
				try { var h = s.Record.Gear.Get(global::Levy.Common.Soldiers.SoldierGear.SlotHead); if (h != null && (h.type == ItemID.MiningHelmet || h.type == ItemID.UltrabrightHelmet)) return true; } catch (Exception) { }
			}
			return false;
		}

		/// <summary>True when the buff is up OR the body's dummy player has the matching flag (potions and gear both set it for a real player).</summary>
		public static bool Perk(Agent a, int buff, Func<Player, bool> flag)
		{
			if (HasBuff(a, buff)) return true;
			var d = a.Soldier?.Dummy; try { return d != null && flag(d); } catch (Exception) { return false; }
		}
		private static void Perks(Agent a, AgentView v)
		{
			v.Hunter = Perk(a, BuffID.Hunter, d => d.detectCreature);
			v.Danger = Perk(a, BuffID.Dangersense, d => d.dangerSense);
			v.NightOwl = Perk(a, BuffID.NightOwl, d => d.nightVision);
			if (v.NightOwl) v.SeenByte = 8;   // lit reaches ~5 tiles further from a torch (threshold halved); INFERRED widening, vanilla scales brightness
		}
		/// <summary>Tiles a Spelunker potion shows through the dark: ore, life crystals, pots, chests, life fruit.</summary>
		public static bool SpelunkerSees(int ty) => TileID.Sets.Ore[ty] || ty == TileID.Heart || ty == TileID.Pots || TileID.Sets.BasicChest[ty] || ty == TileID.LifeFruit;
		/// <summary>Tiles Dangersense outlines: traps, mines, pressure plates, spikes, explosives.</summary>
		public static bool IsTrap(int ty) => ty == TileID.Traps || ty == TileID.LandMine || ty == TileID.PressurePlates || ty == TileID.GeyserTrap || ty == TileID.Spikes || ty == TileID.WoodenSpikes || ty == TileID.Explosives || ty == TileID.Boulder;

		public static bool HasBuff(Agent a, int buff)
		{
			var n = a.Npc;
			if (n != null) for (int i = 0; i < NPC.maxBuffs; i++) if (n.buffType[i] == buff && n.buffTime[i] > 0) return true;
			var d = a.Soldier?.Dummy;
			if (d != null) for (int i = 0; i < d.buffType.Length; i++) if (d.buffType[i] == buff && d.buffTime[i] > 0) return true;
			return false;
		}
	}
}
