using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Levy.Common.Agents.Link;
using Levy.Common.Soldiers;

namespace Levy.Common.Agents.Perception
{
	/// <summary>
	/// The "status" tool: a compact report of what a player's screen and HUD show around the body, built from the latest shared scan (<see cref="WorldScan"/>).
	/// Nothing a player could not know: tiles only when lit, enemies only when lit (or heard, as a sound cue), health only for damaged enemies (the health bar appears
	/// after a hit), exact time / depth / position / ore finder / radar only with the matching info accessory carried (as in 1.4, from the inventory).
	/// Tile coordinates are given for everything on screen: they are the agent's pointer (what a player's cursor does), needed to name a target for an action.
	/// </summary>
	public static class StatusBuilder
	{
		private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

		/// <summary>One line: whether the body stands inside a closed room that is valid housing (the game's own room check, run on the tile at its middle), and the room's span; else that it is outside.</summary>
		private static string HousingLine(Vector2 pos)
		{
			try
			{
				int x = (int)(pos.X / 16f), y = (int)(pos.Y / 16f);
				if (!WorldGen.InWorld(x, y, 12)) return null;
				bool room = WorldGen.StartRoomCheck(x, y);
				if (!room) return "Housing: outside; not inside a closed room (" + WorldGen.roomCheckFailureReason.ToString() + ").";
				bool valid = WorldGen.RoomNeeds(Terraria.ID.NPCID.Guide);
				int Fld(string n) { var f = typeof(WorldGen).GetField(n, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static); return f != null ? (int)f.GetValue(null) : int.MinValue; }
				int x1 = Fld("roomX1"), x2 = Fld("roomX2"), y1 = Fld("roomY1"), y2 = Fld("roomY2");
				string span = x1 != int.MinValue && x2 != int.MinValue && y1 != int.MinValue && y2 != int.MinValue ? $" (x {x1} to {x2}, y {y1} to {y2})" : "";
				return valid ? "Housing: inside a valid house room" + span + "." : "Housing: inside a closed room" + span + " that is not yet valid housing (it needs a chair, a table, a light and a door).";
			}
			catch (Exception) { return null; }
		}

		public static JObject Build(Agent a, bool verbose = false)
		{
			var o = new JObject();
			var txt = new StringBuilder();
			var v = a.View; var n = a.Npc; var rec = a.Record; var body = a.Body;
			Vector2? pos = a.Position;
			var info = InfoAccessories(a);
			o["agent"] = a.Id; o["name"] = a.Name; o["tick"] = Main.GameUpdateCount;
			o["world_paused"] = AgentWorldDriver.WorldHeld;
			// ---- body
			var jb = new JObject();
			if (pos.HasValue) { jb["x"] = (int)(pos.Value.X / 16); jb["y"] = (int)(pos.Value.Y / 16); }
			if (n != null) { jb["hp"] = n.life; jb["hp_max"] = n.lifeMax; }
			else if (rec != null) { jb["hp"] = rec.Dead ? 0 : rec.CurrentHp; jb["hp_max"] = rec.MaxHp; }
			if (rec != null) { jb["mana"] = rec.Mana; jb["mana_max"] = rec.MaxMana; jb["dead"] = rec.Dead; if (rec.Dead) jb["respawn_s"] = rec.RespawnTimer / 60; }
			var s = a.Soldier;
			if (s != null) { jb["defense"] = s.Defense; jb["state"] = s.State.ToString(); if (s.Dummy != null) jb["damage_reduction_pct"] = (int)Math.Round(s.Dummy.endurance * 100); }
			if (s?.Dummy != null && s.Dummy.breath < s.Dummy.breathMax) { jb["breath"] = Math.Max(0, s.Dummy.breath); jb["breath_max"] = s.Dummy.breathMax; } // the breath meter a player sees under water (parity2: an agent body drowns)
			var buffs = Buffs(a); if (buffs.Count > 0) jb["buffs"] = new JArray(buffs);
			if (body is global::Levy.Common.Agents.Body.AgentBody abd && abd.Surfacing) jb["surfacing"] = abd.CurrentProgress;   // (BREATH) the body is up for air
			if (body != null) { jb["busy"] = body.IsBusy; if (body.CurrentAction != null) jb["action"] = body.CurrentAction; if (body.LastResult != null) jb["last_result"] = body.LastResult.ToString(); }
			if (rec?.Gear != null)
			{
				jb["weapon"] = ItemStr(rec.Gear.Weapon); if (!Empty(rec.Gear.Sidearm)) jb["sidearm"] = ItemStr(rec.Gear.Sidearm);
				if (!Empty(rec.Gear.Ammo)) jb["ammo"] = ItemStr(rec.Gear.Ammo);
				var arm = new[] { rec.Gear.Head, rec.Gear.Body, rec.Gear.Legs }.Concat(rec.Gear.Accessories).Concat(new[] { rec.Gear.Wings, rec.Gear.Hook }).Where(i => !Empty(i)).Select(i => i.Name).ToList();
				if (arm.Count > 0) jb["equipped"] = new JArray(arm);
			}
			jb["is"] = "you"; // this block is the agent's own body; the people block holds everyone else
			o["body"] = jb;
			if (a.Script != null) o["script"] = a.Script.Describe();
			txt.Append($"You ({a.Name}):");
			if (jb["hp"] != null) txt.Append($" HP {jb["hp"]}/{jb["hp_max"]}");
			if (jb["mana_max"] != null && (int)jb["mana_max"] > 0) txt.Append($" MP {jb["mana"]}/{jb["mana_max"]}");
			if (jb["defense"] != null) txt.Append($" DEF {jb["defense"]}");
			if (jb["breath"] != null) txt.Append($" breath {jb["breath"]}/{jb["breath_max"]}");
			if (jb["surfacing"] != null) txt.Append($" ({jb["surfacing"]})");
			if (pos.HasValue) txt.Append($" at ({jb["x"]},{jb["y"]})");
			if (rec != null && rec.Dead) txt.Append($" DEAD (respawns in about {Math.Max(1, rec.RespawnTimer / 60)} s; say, read_chat, notes and wait_for_event work while dead)");
			if (buffs.Count > 0) txt.Append(" buffs: " + string.Join(", ", buffs));
			if (jb["weapon"] != null) txt.Append($" | weapon {jb["weapon"]}");
			if (body?.CurrentAction != null) txt.Append($" | doing {body.CurrentAction}");
			txt.Append('\n');
			// ---- inventory
			if (body?.Bag != null)
			{
				var bag = body.Bag; int used = bag.Count(i => !Empty(i));
				var groups = bag.Where(i => !Empty(i) && !IsCoin(i)).GroupBy(i => i.Name).Select(g => (Name: g.Key, N: g.Sum(i => i.stack))).ToList();
				long coins = body.Coins;
				var ji = new JObject { ["slots_used"] = used, ["slots"] = bag.Length, ["coins"] = CoinStr(coins), ["items"] = new JArray(groups.Select(g => g.N > 1 ? g.Name + " x" + g.N : g.Name)) };
				o["inventory"] = ji;
				txt.Append($"Bag {used}/{bag.Length}, {CoinStr(coins)}: {string.Join(", ", groups.Take(verbose ? 60 : 24).Select(g => g.N > 1 ? g.Name + " x" + g.N : g.Name))}{(groups.Count > (verbose ? 60 : 24) ? ", ..." : "")}\n");
			}
			// ---- world and place
			var jw = new JObject();
			jw["time"] = info.Watch ? Clock(info.WatchMinutes) : TimePhase();
			jw["day"] = Main.dayTime; jw["moon"] = MoonName(); jw["hardmode"] = Main.hardMode;
			var ev = Events(); if (ev.Count > 0) jw["events"] = new JArray(ev);
			var bosses = new List<string>(); for (int i = 0; i < Main.maxNPCs; i++) { var b = Main.npc[i]; if (b.active && b.boss && (b.realLife < 0 || b.realLife == b.whoAmI)) bosses.Add(b.TypeName); }
			if (bosses.Count > 0) jw["bosses_active"] = new JArray(bosses.Distinct());
			if (pos.HasValue)
			{
				jw["layer"] = Layer(pos.Value);
				string biome = v != null ? BiomeOf(v, pos.Value) : null; if (biome != null) jw["biome"] = biome;
				if (info.Depth) jw["depth"] = DepthStr(pos.Value);
				if (info.Compass) jw["position"] = CompassStr(pos.Value);
			}
			o["world"] = jw;
			txt.Append($"{jw["time"]}, {(Main.dayTime ? "day" : "night")}, {jw["moon"]}{(ev.Count > 0 ? ", " + string.Join(", ", ev) : "")}{(bosses.Count > 0 ? " | BOSS: " + string.Join(", ", bosses.Distinct()) : "")} | {jw["layer"]}{(jw["biome"] != null ? ", " + jw["biome"] : "")}{(jw["depth"] != null ? ", " + jw["depth"] : "")}{(jw["position"] != null ? ", " + jw["position"] : "")}\n");
			// ---- housing: is the body inside a closed room that counts as housing, and where
			if (pos.HasValue) { string hz = HousingLine(pos.Value); if (hz != null) { o["housing"] = hz; txt.Append(hz + "\n"); } }
			// ---- people: the human players in the world, wherever they are
			var people = AgentPeople.StatusLines(a);
			if (people.Count > 0)
			{
				o["people"] = AgentPeople.StatusJson(a);
				txt.Append("People (other players and squadmates, not you; any HP on these lines is theirs):\n");
				foreach (var pl in people) txt.Append("  " + pl + "\n");
			}
			// ---- screen
			if (v != null && pos.HasValue)
			{
				var js = new JObject { ["rect"] = new JArray(v.Rect.X, v.Rect.Y, v.Rect.Width, v.Rect.Height), ["lit_pct"] = v.Tiles > 0 ? (int)(100.0 * v.LitTiles / v.Tiles) : 0, ["carries_light"] = v.CarriesLight, ["scan_age_ticks"] = (int)(Main.GameUpdateCount - v.Tick) };
				// notable tiles grouped
				var groups = v.Things.Where(t => t.Kind != "item" && t.Kind != "fallen_star").GroupBy(t => t.Kind + "|" + t.Name).OrderBy(g => g.Min(t => t.Dist)).ToList();
				var jn = new JArray(); var tn = new List<string>();
				foreach (var g in groups)
				{
					var near = g.OrderBy(t => t.Dist).Take(g.First().Kind == "chest" || g.First().Kind == "life_crystal" || g.First().Kind == "altar" || g.First().Kind == "orb" || g.First().Kind == "door" ? 4 : 2).ToList();
					var k = g.First();
					var e = new JObject { ["kind"] = k.Kind, ["name"] = k.Name, ["count"] = g.Count(), ["nearest"] = new JArray(near.Select(t => t.Chest >= 0 && t.Kind == "chest" ? new JArray(t.X, t.Y, t.Chest) : new JArray(t.X, t.Y))) };
					jn.Add(e);
					tn.Add($"{k.Name}{(g.Count() > 1 ? " x" + g.Count() : "")} @{string.Join(" ", near.Select(t => $"({t.X},{t.Y}){(t.Kind == "chest" && t.Chest >= 0 ? "#" + t.Chest : "")}"))}");
				}
				js["notable"] = jn;
				var items = v.Things.Where(t => t.Kind == "item" || t.Kind == "fallen_star").OrderBy(t => t.Dist).Take(10).ToList();
				if (items.Count > 0) js["dropped_items"] = new JArray(items.Select(t => $"{t.Name}{(t.Stack > 1 ? " x" + t.Stack : "")} ({t.X},{t.Y})"));
				var liq = new List<string>(); foreach (var l in new[] { "water", "lava", "honey", "shimmer" }) if (v.Counts.TryGetValue(l, out int c) && c > 0) liq.Add($"{l} {c} tiles");
				if (liq.Count > 0) js["liquids"] = new JArray(liq);
				var hints = Terrain.Hints(v, pos.Value); js["terrain"] = new JArray(hints);
				// beings
				var enemies = v.Beings.Where(b => b.Visible && (b.Kind == "enemy" || b.Kind == "boss")).OrderBy(b => b.Dist).Take(14).ToList();
				var je = new JArray(enemies.Select(b => BeingStr(b, pos.Value)));
				js["enemies"] = je;
				var others = v.Beings.Where(b => b.Visible && (b.Kind == "agent" || b.Kind == "player" || b.Kind == "levy")).OrderBy(b => b.Dist).Take(12).ToList();
				if (others.Count > 0) js["allies"] = new JArray(others.Select(b => $"{b.Kind} {b.Name} {SoundCues.Dir(pos.Value, new Vector2(b.X, b.Y))} {b.Dist:0} tiles ({(int)(b.X / 16)},{(int)(b.Y / 16)})"));
				var town = v.Beings.Where(b => b.Visible && b.Kind == "town").OrderBy(b => b.Dist).Take(10).ToList();
				if (town.Count > 0) js["town_npcs"] = new JArray(town.Select(b => $"{b.Name} (npc {b.Who}{(AgentShop.HasShop(b.Type) ? ", shop" : "")}) {SoundCues.Dir(pos.Value, new Vector2(b.X, b.Y))} {b.Dist:0} tiles ({(int)(b.X / 16)},{(int)(b.Y / 16)})"));
				var sounds = v.Beings.Where(b => !b.Visible && b.Sound != null).GroupBy(b => b.Sound).Select(g => { var b = g.OrderBy(x => x.Dist).First(); return $"{g.Key} to the {SoundCues.Dir(pos.Value, new Vector2(b.X, b.Y))}, {(b.Dist < 15 ? "close" : b.Dist < 35 ? "near" : "far")}"; }).Take(6).ToList();
				if (sounds.Count > 0) js["sounds"] = new JArray(sounds);
				o["screen"] = js;
				txt.Append($"Screen ({js["lit_pct"]}% lit{(v.CarriesLight ? ", torch in hand" : ", no light carried")}): ");
				txt.Append(tn.Count > 0 ? string.Join("; ", tn.Take(verbose ? 40 : 16)) : "nothing notable");
				txt.Append('\n');
				if (items.Count > 0) txt.Append("On the ground: " + string.Join(", ", js["dropped_items"].Select(x => (string)x)) + "\n");
				if (liq.Count > 0) txt.Append("Liquids: " + string.Join(", ", liq) + "\n");
				if (hints.Count > 0) txt.Append("Terrain: " + string.Join("; ", hints) + "\n");
				txt.Append(enemies.Count > 0 ? "Enemies: " + string.Join("; ", je.Select(x => (string)x)) + "\n" : "Enemies: none in sight\n");
				if (others.Count > 0) txt.Append("Allies: " + string.Join("; ", js["allies"].Select(x => (string)x)) + "\n");
				if (town.Count > 0) txt.Append("Town: " + string.Join("; ", js["town_npcs"].Select(x => (string)x)) + (town.Any(t => AgentShop.HasShop(t.Type)) ? " (the shop tool shows what they sell and the prices)" : "") + "\n");
				string storage = AgentStorage.Near(a); if (storage != null) { js["storage"] = storage; txt.Append("Storage: " + storage + " (the storage tools use it)\n"); }
				if (sounds.Count > 0) txt.Append("You hear: " + string.Join("; ", sounds) + "\n");
				// info accessories
				var acc = new JObject();
				if (info.Radar) { int c = CountHostiles(pos.Value, 100); acc["radar"] = c == 0 ? "no enemies nearby" : c + " enemies nearby"; }
				if (info.Lifeform) { string r = RareCreature(pos.Value); acc["lifeform_analyzer"] = r ?? "no rare creatures nearby"; }
				if (info.Metal) { string m = MetalDetector(pos.Value); acc["metal_detector"] = m ?? "no treasure detected"; }
				if (acc.Count > 0) { o["info"] = acc; txt.Append("Info: " + string.Join("; ", acc.Properties().Select(p => p.Name + ": " + p.Value)) + "\n"); }
			}
			else txt.Append("Screen: no view yet (the first scan runs within a second)\n");
			// ---- explored map
			var m2 = a.Explored;
			var jm = new JObject { ["explored_pct"] = Math.Round(m2.Percent, 2), ["team_explored_pct"] = Math.Round(ExploredMap.Team.Percent, 2) };
			if (m2.CellsSeen > 0) jm["extent"] = new JArray(m2.MinX, m2.MinY, m2.MaxX, m2.MaxY);
			var known = m2.Landmarks.Values.Where(l => !l.Gone).GroupBy(l => l.Kind + "|" + l.Name).Select(g =>
			{
				var near = pos.HasValue ? g.OrderBy(l => Vector2.Distance(new Vector2(l.X, l.Y), pos.Value / 16f)).Take(3) : g.Take(3);
				return $"{g.First().Name} x{g.Count()} @{string.Join(" ", near.Select(l => $"({l.X},{l.Y})"))}";
			}).ToList();
			if (known.Count > 0) jm["remembered"] = new JArray(known.Take(30));
			o["map"] = jm;
			txt.Append($"Map: {jm["explored_pct"]}% explored by you, {jm["team_explored_pct"]}% by the team{(known.Count > 0 ? "; remembered: " + string.Join("; ", known.Take(verbose ? 30 : 10)) : "")}\n");
			// ---- pending events
			int pending = a.Inbox.Count; if (pending > 0) { o["pending_events"] = pending; txt.Append($"{pending} event(s) waiting (wait_for_event)\n"); }
			if (AgentWorldDriver.Paused) txt.Append("WORLD PAUSED: " + AgentWorldDriver.PauseReason + "\n");
			else if (AgentSp.PlayerPaused) txt.Append(AgentSp.PausedText + "\n");
			var wr = WakeRules(a); o["wake_rules"] = wr;
			txt.Append("Wake rules: wakes on " + (string)wr["wake_on_text"] + "; the world freezes on " + (string)wr["pause_on_text"] + (AgentMode.PauseOn.Length > 0 ? " until you make any call or resume" : "") + "; change the wake kinds with wake_rules.\n");
			var humans = AgentWorldDriver.HumanNames();
			o["time"] = new JObject { ["world_pauses_for_you"] = AgentMode.PauseOn.Length > 0, ["pause_on"] = new JArray(AgentMode.PauseOn), ["humans"] = new JArray(humans), ["note"] = AgentMode.TimeNote() };
			txt.Append(AgentMode.TimeNote() + (humans.Count > 0 ? " Human players here now: " + string.Join(", ", humans) + "." : "") + "\n");
			o["text"] = txt.ToString();
			a.LastStatusTick = Main.GameUpdateCount;
			return o;
		}

		/// <summary>What wakes this agent and what freezes the world for it (the run's pause_on, narrowed by the agent's own wake kinds).</summary>
		public static JObject WakeRules(Agent a)
		{
			var pauses = AgentMode.PauseOn.Contains("*") ? new[] { "every event" } : AgentMode.PauseOn.Where(k => a.WakeOn == null || a.WakeOn.Contains(k)).ToArray();
			return new JObject
			{
				["wake_on"] = a.WakeOn == null ? (JToken)"all" : new JArray(a.WakeOn.OrderBy(x => x)),
				["wake_on_text"] = a.WakeOn == null ? "every event kind" : string.Join(", ", a.WakeOn.OrderBy(x => x)),
				["pause_on"] = new JArray(pauses), ["pause_on_text"] = pauses.Length == 0 ? "nothing (the world runs while you think)" : string.Join(", ", pauses),
				["pause_timeout_s"] = AgentMode.PauseTimeoutSec, ["report_min"] = a.ReportEveryTicks / 3600.0,
				["interesting"] = new JArray(AgentInteresting.Kinds), ["people"] = new JArray(AgentPeople.Kinds), ["check_in"] = AgentMode.CheckInMin <= 0 ? "off" : "every " + AgentMode.CheckInMin + " min of game time (always wakes)",
				["note"] = "resume is only needed to let a frozen world run without acting; any tool call that acts also resumes it; the finds (interesting) and the people kinds wake you unless you narrow the kinds",
			};
		}

		/// <summary>The minimap: rows of characters around the body at 2 tiles per character, from tiles this agent has seen ('#' block, ' ' open, '~' water, '!' lava, '=' platform, '?' never seen, '@' the body, 'e' enemy, 'a' ally).</summary>
		public static List<string> Minimap(Agent a, int cols = 60, int rows = 30, int scale = 2)
		{
			var outRows = new List<string>(); var p = a.Position; if (!p.HasValue) return outRows;
			int cx = (int)(p.Value.X / 16), cy = (int)(p.Value.Y / 16);
			var marks = new Dictionary<(int, int), char>();
			if (a.View != null) foreach (var b in a.View.Beings.Where(b => b.Visible)) marks[((int)(b.X / 16 - cx) / scale + cols / 2, (int)(b.Y / 16 - cy) / scale + rows / 2)] = b.Kind == "enemy" || b.Kind == "boss" ? 'e' : 'a';
			for (int r = 0; r < rows; r++)
			{
				var sb = new StringBuilder(cols);
				for (int c = 0; c < cols; c++)
				{
					if (c == cols / 2 && r == rows / 2) { sb.Append('@'); continue; }
					if (marks.TryGetValue((c, r), out char mk)) { sb.Append(mk); continue; }
					int x = cx + (c - cols / 2) * scale, y = cy + (r - rows / 2) * scale;
					if (x < 1 || y < 1 || x >= Main.maxTilesX - 1 || y >= Main.maxTilesY - 1 || !MapShare.Seen(a, x, y)) { sb.Append('?'); continue; }
					Tile t = Main.tile[x, y];
					if (t.LiquidAmount > 0) sb.Append(t.LiquidType == LiquidID.Lava ? '!' : '~');
					else if (t.HasTile && Main.tileSolidTop[t.TileType]) sb.Append('=');
					else if (t.HasTile && Main.tileSolid[t.TileType]) sb.Append('#');
					else sb.Append(' ');
				}
				outRows.Add(sb.ToString());
			}
			return outRows;
		}

		// ------------------------------------------------------------------------------------------------ helpers
		public static bool Empty(Item i) => i == null || i.IsAir || i.type <= 0 || i.stack <= 0;
		private static bool IsCoin(Item i) => i.type >= ItemID.CopperCoin && i.type <= ItemID.PlatinumCoin;
		private static string ItemStr(Item i) => Empty(i) ? "none" : i.stack > 1 ? i.Name + " x" + i.stack : i.Name;

		public static string CoinStr(long c)
		{
			if (c <= 0) return "no coins";
			var p = new List<string>();
			long pl = c / 1000000, g = c / 10000 % 100, s = c / 100 % 100, cp = c % 100;
			if (pl > 0) p.Add(pl + "p"); if (g > 0) p.Add(g + "g"); if (s > 0) p.Add(s + "s"); if (cp > 0) p.Add(cp + "c");
			return string.Join(" ", p);
		}

		private static List<string> Buffs(Agent a)
		{
			var l = new List<string>(); var seen = new HashSet<int>();
			void Add(int b, int time) { if (b <= 0 || time <= 0 || !seen.Add(b)) return; if (b == ModBuff()) return; l.Add(Lang.GetBuffName(b) + (time < 60 * 60 * 10 ? $" {time / 60}s" : "")); }
			var n = a.Npc; if (n != null) for (int i = 0; i < NPC.maxBuffs; i++) Add(n.buffType[i], n.buffTime[i]);
			var d = a.Soldier?.Dummy; if (d != null) for (int i = 0; i < d.buffType.Length; i++) Add(d.buffType[i], d.buffTime[i]);
			return l;
		}
		private static int ModBuff() => -1;

		private static string TimePhase()
		{
			if (Main.dayTime) { double t = Main.time / Main.dayLength; return t < 0.15 ? "early morning" : t < 0.45 ? "morning" : t < 0.6 ? "midday" : t < 0.85 ? "afternoon" : "dusk"; }
			double nt = Main.time / Main.nightLength; return nt < 0.15 ? "evening" : nt < 0.45 ? "night" : nt < 0.6 ? "midnight" : nt < 0.85 ? "late night" : "before dawn";
		}
		private static string Clock(int minutesPrecision)
		{
			double t = Main.time; if (!Main.dayTime) t += 54000.0; t = t / 86400.0 * 24.0; t = t - 7.5 - 12.0; if (t < 0) t += 24.0;
			int h = (int)t; int m = (int)((t - h) * 60); m = m / minutesPrecision * minutesPrecision;
			string ap = h >= 12 ? "PM" : "AM"; int h12 = h % 12; if (h12 == 0) h12 = 12;
			return $"{h12}:{m:00} {ap}";
		}
		private static string MoonName() => Main.moonPhase switch { 0 => "full moon", 1 => "waning gibbous", 2 => "third quarter", 3 => "waning crescent", 4 => "new moon", 5 => "waxing crescent", 6 => "first quarter", _ => "waxing gibbous" };

		public static List<string> Events()
		{
			var l = new List<string>();
			if (Main.bloodMoon) l.Add("Blood Moon"); if (Main.eclipse) l.Add("Solar Eclipse"); if (Main.pumpkinMoon) l.Add("Pumpkin Moon"); if (Main.snowMoon) l.Add("Frost Moon");
			if (Main.invasionType != 0) l.Add(AgentWorldDriver.InvasionName(Main.invasionType)); if (Main.slimeRain) l.Add("Slime Rain");
			if (Main.raining) l.Add(Main.cloudAlpha > 0.6f ? "heavy rain" : "rain"); if (Terraria.GameContent.Events.Sandstorm.Happening) l.Add("sandstorm");
			if (Terraria.GameContent.Events.BirthdayParty.PartyIsUp) l.Add("party"); if (Main.WindyEnoughForKiteDrops) l.Add("windy");
			return l;
		}

		public static string Layer(Vector2 p)
		{
			float y = p.Y / 16f;
			if (y < Main.worldSurface * 0.35) return "space";
			if (y < Main.worldSurface) return "surface";
			if (y < Main.rockLayer) return "underground";
			if (y < Main.maxTilesY - 200) return "cavern";
			return "underworld";
		}
		private static string DepthStr(Vector2 p)
		{
			int feet = (int)((p.Y / 16f - Main.worldSurface) * 2); // a tile is 2 ft
			return feet > 0 ? feet + " ft below the surface" : feet < 0 ? -feet + " ft above the surface" : "at the surface";
		}
		private static string CompassStr(Vector2 p)
		{
			int feet = (int)((p.X / 16f - Main.maxTilesX / 2f) * 2);
			return feet > 0 ? feet + " ft east" : feet < 0 ? -feet + " ft west" : "the world's center";
		}

		private static string BiomeOf(AgentView v, Vector2 p)
		{
			int Get(string k) => v.Counts.TryGetValue(k, out int c) ? c : 0;
			var parts = new List<string>();
			int x = (int)(p.X / 16f);
			if (Get("b_dungeon") > 250) parts.Add("Dungeon");
			if (Get("b_corruption") > 200) parts.Add("Corruption");
			if (Get("b_crimson") > 200) parts.Add("Crimson");
			if (Get("b_hallow") > 125) parts.Add("Hallow");
			if (Get("b_jungle") > 140 || Get("b_mud") > 600) parts.Add("Jungle");
			if (Get("b_snow") > 600) parts.Add("Snow");
			if (Get("b_desert") > 600) parts.Add(p.Y / 16f > Main.worldSurface ? "Underground Desert" : "Desert");
			if (Get("b_mushroom") > 100) parts.Add("Glowing Mushroom");
			if (Get("b_hive") > 100) parts.Add("Bee Hive");
			if (Get("b_marble") > 300) parts.Add("Marble cave");
			if (Get("b_granite") > 300) parts.Add("Granite cave");
			foreach (var kv in v.Counts) if (kv.Key.StartsWith("b_mod:") && kv.Value > 300) parts.Add(kv.Key.Substring(6) + " biome");
			if (p.Y / 16f < Main.worldSurface && (x < 380 || x > Main.maxTilesX - 380)) parts.Add("Ocean");
			if (parts.Count == 0) parts.Add(p.Y / 16f < Main.worldSurface ? "Forest" : "Caves");
			return string.Join(", ", parts);
		}

		private static string BeingStr(SeenBeing b, Vector2 from)
		{
			string hp = b.Life < b.LifeMax ? $" {(int)(100.0 * b.Life / Math.Max(1, b.LifeMax))}% HP" : "";
			return $"{(b.Boss ? "BOSS " : "")}{b.Name} {SoundCues.Dir(from, new Vector2(b.X, b.Y))} {b.Dist:0} tiles ({(int)(b.X / 16)},{(int)(b.Y / 16)}){hp}";
		}

		private static int CountHostiles(Vector2 p, int tiles)
		{
			int c = 0; for (int i = 0; i < Main.maxNPCs; i++) { var n = Main.npc[i]; if (n.active && !n.friendly && !n.townNPC && n.lifeMax > 5 && n.Distance(p) < tiles * 16) c++; }
			return c;
		}
		private static string RareCreature(Vector2 p)
		{
			NPC best = null; int bestRare = 0;
			for (int i = 0; i < Main.maxNPCs; i++) { var n = Main.npc[i]; if (n.active && n.rarity > bestRare && n.Distance(p) < 1300) { best = n; bestRare = n.rarity; } }
			return best?.TypeName;
		}
		private static string MetalDetector(Vector2 p)
		{
			int cx = (int)(p.X / 16), cy = (int)(p.Y / 16), best = -1; short bestPri = 0;
			for (int x = cx - 30; x <= cx + 30; x++) for (int y = cy - 30; y <= cy + 30; y++)
				{
					if (x < 1 || y < 1 || x >= Main.maxTilesX - 1 || y >= Main.maxTilesY - 1) continue;
					Tile t = Main.tile[x, y]; if (!t.HasTile) continue;
					short pri = Main.tileOreFinderPriority[t.TileType]; if (pri > bestPri) { bestPri = pri; best = t.TileType; }
				}
			return best < 0 ? null : WorldScan.TileName(best) + " detected nearby";
		}

		public sealed class Info { public bool Watch, Depth, Compass, Radar, Lifeform, Metal; public int WatchMinutes = 60; }
		/// <summary>Info accessories carried (anywhere in the bag or worn, as in 1.4) and their combined forms.</summary>
		public static Info InfoAccessories(Agent a)
		{
			var i = new Info();
			IEnumerable<Item> items = Enumerable.Empty<Item>();
			var b = a.Body; if (b != null) { if (b.Bag != null) items = items.Concat(b.Bag); if (b.Armor != null) items = items.Concat(b.Armor); }
			var g = a.Record?.Gear; if (g != null) items = items.Concat(g.Accessories);
			foreach (var it in items)
			{
				if (Empty(it)) continue;
				switch (it.type)
				{
					case ItemID.CopperWatch: case ItemID.TinWatch: i.Watch = true; i.WatchMinutes = Math.Min(i.WatchMinutes, 60); break;
					case ItemID.SilverWatch: case ItemID.TungstenWatch: i.Watch = true; i.WatchMinutes = Math.Min(i.WatchMinutes, 30); break;
					case ItemID.GoldWatch: case ItemID.PlatinumWatch: i.Watch = true; i.WatchMinutes = 1; break;
					case ItemID.DepthMeter: i.Depth = true; break;
					case ItemID.Compass: i.Compass = true; break;
					case ItemID.GPS: i.Watch = true; i.WatchMinutes = 1; i.Depth = i.Compass = true; break;
					case ItemID.Radar: i.Radar = true; break;
					case ItemID.LifeformAnalyzer: i.Lifeform = true; break;
					case ItemID.MetalDetector: i.Metal = true; break;
					case ItemID.REK: i.Radar = i.Lifeform = true; break;
					case ItemID.GoblinTech: i.Metal = true; break;
					case ItemID.PDA: case ItemID.CellPhone: case ItemID.Shellphone: case ItemID.ShellphoneDummy: case ItemID.ShellphoneHell: case ItemID.ShellphoneOcean: case ItemID.ShellphoneSpawn:
						i.Watch = true; i.WatchMinutes = 1; i.Depth = i.Compass = i.Radar = i.Lifeform = i.Metal = true; break;
				}
			}
			return i;
		}
	}
}
