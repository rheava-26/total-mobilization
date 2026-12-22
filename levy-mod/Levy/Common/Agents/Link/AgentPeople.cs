using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.GameContent.UI;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The human players in the world, as an agent perceives them: a People line in status (where, how hurt, holding what) and events when a human joins or leaves, comes close or goes away,
	/// is badly hurt or dies nearby, enters a cave or a new biome, pings the map or emotes. Squadmates' and humans' notable pickups ("ally_found") come from here too.
	/// Everything is read from the server's own copy of each player (position, life, held item, zone flags the client sends).
	/// </summary>
	public static class AgentPeople
	{
		/// <summary>The event kinds of this file.</summary>
		public static readonly string[] Kinds = { "human_joined", "human_left", "human_near", "human_away", "human_hurt", "human_died", "squad_died", "human_biome", "human_ping", "human_emote" };
		public const int NearTiles = 30, AwayTiles = 45, NearbyTiles = 100, HurtPct = 25, BiomeStableTicks = 90;

		public sealed class Person
		{
			public int Slot; public string Name; public Vector2 Pos; public int Life, LifeMax; public bool Dead; public int RespawnS; public string Biome, Layer, Holding;
			public Point Tile => new Point((int)(Pos.X / 16f), (int)(Pos.Y / 16f));
		}

		private sealed class HumanState
		{
			public int Slot; public bool Dead, HurtFired; public string Biome, Layer, CandBiome, CandLayer; public uint CandSince;
			public HashSet<int> Notable = new(); public bool Baselined;
		}
		private static readonly Dictionary<string, HumanState> _h = new();
		private static readonly HashSet<string> _near = new();
		private static readonly HashSet<string> _present = new();
		private static readonly Dictionary<string, HashSet<int>> _agentNotable = new();
		private static readonly Dictionary<string, uint> _lastAlly = new();
		public static long PingsHeard, EmotesHeard;

		public static void Reset() { lock (_cause) _cause.Clear(); _h.Clear(); _near.Clear(); _present.Clear(); _agentNotable.Clear(); _lastAlly.Clear(); PingsHeard = EmotesHeard = 0; }

		// ------------------------------------------------------------------------------------------------ what a human is
		public static List<Person> Now()
		{
			var l = new List<Person>();
			foreach (var h in AgentWorldDriver.HumanSlots())
			{
				var p = Main.player[h.Slot]; if (p == null || !p.active) continue;
				l.Add(Of(h.Slot, p));
			}
			return l;
		}

		public static Person Of(int slot, Player p)
		{
			string held = null; try { var it = p.HeldItem; if (it != null && !it.IsAir) held = it.Name; } catch (Exception) { }
			string layer = StatusBuilder.Layer(p.Center);
			return new Person { Slot = slot, Name = p.name, Pos = p.Center, Life = p.statLife, LifeMax = Math.Max(1, p.statLifeMax2 > 0 ? p.statLifeMax2 : p.statLifeMax), Dead = p.dead, RespawnS = Math.Max(0, p.respawnTimer / 60), Layer = layer, Biome = BiomeName(p, layer), Holding = held };
		}

		/// <summary>The biome a player stands in, from the zone flags the client sends the server; Forest or Caves when none is set.</summary>
		public static string BiomeName(Player p, string layer)
		{
			var l = new List<string>();
			if (p.ZoneDungeon) l.Add("Dungeon");
			if (p.ZoneLihzhardTemple) l.Add("Jungle Temple");
			if (p.ZoneCorrupt) l.Add("Corruption");
			if (p.ZoneCrimson) l.Add("Crimson");
			if (p.ZoneHallow) l.Add("Hallow");
			if (p.ZoneJungle) l.Add("Jungle");
			if (p.ZoneSnow) l.Add("Snow");
			if (p.ZoneUndergroundDesert) l.Add("Underground Desert"); else if (p.ZoneDesert) l.Add("Desert");
			if (p.ZoneGlowshroom) l.Add("Glowing Mushroom");
			if (p.ZoneGranite) l.Add("Granite cave");
			if (p.ZoneMarble) l.Add("Marble cave");
			if (p.ZoneHive) l.Add("Bee Hive");
			if (p.ZoneBeach) l.Add("Ocean");
			if (p.ZoneGraveyard) l.Add("Graveyard");
			if (l.Count == 0) l.Add(layer == "surface" ? "Forest" : layer == "space" ? "Space" : layer == "underworld" ? "Underworld" : "Caves");
			return string.Join(", ", l.Take(2));
		}

		/// <summary>"120 tiles east, 40 down" from one point to another; "right beside you" when both are within 3 tiles.</summary>
		public static string Rel(Vector2 from, Vector2 to)
		{
			int dx = (int)Math.Round((to.X - from.X) / 16f), dy = (int)Math.Round((to.Y - from.Y) / 16f);
			var parts = new List<string>();
			if (Math.Abs(dx) >= 3) parts.Add($"{Math.Abs(dx)} tiles {(dx > 0 ? "east" : "west")}");
			if (Math.Abs(dy) >= 3) parts.Add($"{Math.Abs(dy)} {(dy > 0 ? "down" : "up")}");
			return parts.Count == 0 ? "right beside you" : string.Join(", ", parts);
		}

		private static string Place(Person p) => (p.Layer == "surface" || p.Layer == "space" ? p.Biome : p.Biome + " (" + (p.Layer == "underground" ? "underground" : p.Layer) + ")");

		/// <summary>Everyone in the world who is not this agent, for status: the human players and the other agents (squadmates), as plain data. Their HP is theirs.</summary>
		private sealed class Other { public string Name, Kind, Biome, Layer, Holding; public Vector2 Pos; public int Life, LifeMax, RespawnS; public bool Dead; public Point Tile => new Point((int)(Pos.X / 16f), (int)(Pos.Y / 16f)); }

		private static List<Other> OthersOf(Agent a)
		{
			var l = new List<Other>();
			foreach (var p in Now()) l.Add(new Other { Name = p.Name, Kind = "human player", Pos = p.Pos, Life = p.Life, LifeMax = p.LifeMax, Dead = p.Dead, RespawnS = p.RespawnS, Biome = p.Biome, Layer = p.Layer, Holding = p.Holding });
			foreach (var o in AgentRegistry.Snapshot())
			{
				if (o == a || o.LevyId == a.LevyId) continue;
				var n = o.Npc; var rec = o.Record; var pos = o.Position; if (rec == null && n == null) continue;
				bool dead = rec != null && rec.Dead || n == null;
				string held = null; try { var w = rec?.Gear?.Weapon; if (w != null && !w.IsAir) held = w.Name; } catch (Exception) { }
				l.Add(new Other { Name = o.Name, Kind = "squadmate, another agent", Pos = pos ?? Vector2.Zero, Life = dead ? 0 : (n?.life ?? rec?.CurrentHp ?? 0), LifeMax = Math.Max(1, n?.lifeMax ?? rec?.MaxHp ?? 100), Dead = dead, RespawnS = rec != null ? Math.Max(0, rec.RespawnTimer / 60) : 0, Layer = pos.HasValue ? StatusBuilder.Layer(pos.Value) : null, Holding = held });
			}
			return l;
		}

		/// <summary>One line per other person for status, each starting with that person's name and the words "not you": where they are relative to this agent, their HP (written "Their HP", never a bare HP), dead or alive, what they hold. Humans and squadmates (other agents) both.</summary>
		public static List<string> StatusLines(Agent a)
		{
			var lines = new List<string>(); var pos = a.Position;
			foreach (var p in OthersOf(a))
			{
				string rel = pos.HasValue ? Rel(pos.Value, p.Pos) : "somewhere in the world";
				string who = $"{p.Name} ({p.Kind}, not you)";
				string place = p.Biome != null ? (p.Layer == "surface" || p.Layer == "space" ? p.Biome : p.Biome + " (" + (p.Layer == "underground" ? "underground" : p.Layer) + ")") : p.Layer;
				if (p.Dead) lines.Add($"{who}: dead (respawns in about {Math.Max(1, p.RespawnS)} s); died {rel}.");
				else lines.Add($"{who}: is {rel}{(place != null ? ", in the " + place : "")}. Their HP {p.Life}/{p.LifeMax}, alive, holding {p.Holding ?? "nothing"}.");
			}
			return lines;
		}

		public static JArray StatusJson(Agent a)
		{
			var arr = new JArray(); var pos = a.Position;
			foreach (var p in OthersOf(a))
				arr.Add(new JObject { ["name"] = p.Name, ["kind"] = p.Kind, ["not_you"] = true, ["x"] = p.Tile.X, ["y"] = p.Tile.Y, ["relative"] = pos.HasValue ? Rel(pos.Value, p.Pos) : null, ["distance_tiles"] = pos.HasValue ? (int)(Vector2.Distance(pos.Value, p.Pos) / 16f) : (JToken)null, ["biome"] = p.Biome, ["layer"] = p.Layer, ["their_hp"] = p.Life, ["their_hp_max"] = p.LifeMax, ["dead"] = p.Dead, ["holding"] = p.Holding });
			return arr;
		}

		/// <summary>A human by name (or part of it, any case), "human" / "commander" / null for the first one in the world. Null when none matches.</summary>
		public static Person Find(string who)
		{
			var all = Now(); if (all.Count == 0) return null;
			if (string.IsNullOrWhiteSpace(who) || who.Equals("human", StringComparison.OrdinalIgnoreCase) || who.Equals("commander", StringComparison.OrdinalIgnoreCase) || who.Equals("player", StringComparison.OrdinalIgnoreCase)) return all[0];
			return all.FirstOrDefault(p => p.Name.Equals(who, StringComparison.OrdinalIgnoreCase)) ?? all.FirstOrDefault(p => p.Name.IndexOf(who, StringComparison.OrdinalIgnoreCase) >= 0);
		}

		// ------------------------------------------------------------------------------------------------ events
		private static void ToAll(List<Agent> agents, string kind, string text, JObject data, Func<Agent, bool> only = null)
		{
			foreach (var a in agents) if (only == null || only(a)) AgentRegistry.Emit(a, kind, text, data);
		}
		private static float Dist(Agent a, Vector2 p) { var ap = a.Position; return ap.HasValue ? Vector2.Distance(ap.Value, p) / 16f : float.MaxValue; }

		/// <summary>Every 10 ticks: who joined and left, who came close or went away, who is hurt or dead, who changed biome, who picked up something notable.</summary>
		public static void Tick(List<Agent> agents)
		{
			if (Main.GameUpdateCount % 10 != 3 || agents.Count == 0) return;
			var now = Now(); var names = new HashSet<string>(now.Select(p => p.Name));
			uint tick = Main.GameUpdateCount;
			foreach (var n in _present.Where(n => !names.Contains(n)).ToList()) { _present.Remove(n); _h.Remove(n); foreach (var k in _near.Where(k => k.EndsWith("|" + n)).ToList()) _near.Remove(k); ToAll(agents, "human_left", $"{n} left the world.", new JObject { ["name"] = n }); }
			foreach (var p in now)
			{
				var pl = Main.player[p.Slot];
				bool isNew = _present.Add(p.Name);
				if (!_h.TryGetValue(p.Name, out var st)) { _h[p.Name] = st = new HumanState { Slot = p.Slot, Biome = p.Biome, Layer = p.Layer, CandBiome = p.Biome, CandLayer = p.Layer, CandSince = tick, Dead = p.Dead }; }
				st.Slot = p.Slot;
				if (isNew && tick > 120) ToAll(agents, "human_joined", $"{p.Name} joined the world, {PlaceText(p)}.", new JObject { ["name"] = p.Name, ["x"] = p.Tile.X, ["y"] = p.Tile.Y });
				// close / far
				foreach (var a in agents)
				{
					var ap = a.Position; if (!ap.HasValue) continue;
					float d = Vector2.Distance(ap.Value, p.Pos) / 16f; string key = a.Id + "|" + p.Name; bool was = _near.Contains(key);
					if (!was && d <= NearTiles)
					{
						_near.Add(key);
						if (!isNew) AgentRegistry.Emit(a, "human_near", $"{p.Name} is close: {Rel(ap.Value, p.Pos)}, in the {Place(p)}{(p.Holding != null ? ", holding " + p.Holding : "")}.", new JObject { ["name"] = p.Name, ["x"] = p.Tile.X, ["y"] = p.Tile.Y, ["distance"] = (int)d });
					}
					else if (was && d > AwayTiles)
					{
						_near.Remove(key);
						AgentRegistry.Emit(a, "human_away", $"{p.Name} went away: {Rel(ap.Value, p.Pos)} now, in the {Place(p)}.", new JObject { ["name"] = p.Name, ["x"] = p.Tile.X, ["y"] = p.Tile.Y, ["distance"] = (int)d });
					}
				}
				// hurt / died
				if (p.Dead && !st.Dead) { st.Dead = true; st.HurtFired = true; HumanDied(agents, p); }
				else if (!p.Dead && st.Dead) { st.Dead = false; st.HurtFired = false; }
				if (!p.Dead)
				{
					int pct = 100 * p.Life / p.LifeMax;
					if (!st.HurtFired && pct < HurtPct) { st.HurtFired = true; foreach (var a in agents) if (Dist(a, p.Pos) <= NearbyTiles) AgentRegistry.Emit(a, "human_hurt", $"{p.Name} is badly hurt: HP {p.Life}/{p.LifeMax}, {Rel(a.Position.Value, p.Pos)}.", new JObject { ["name"] = p.Name, ["hp"] = p.Life, ["hp_max"] = p.LifeMax, ["x"] = p.Tile.X, ["y"] = p.Tile.Y }); }
					else if (st.HurtFired && pct >= 40) st.HurtFired = false;
				}
				// biome or cave: a change that holds for a moment (a border does not flicker)
				if (p.Biome != st.CandBiome || p.Layer != st.CandLayer) { st.CandBiome = p.Biome; st.CandLayer = p.Layer; st.CandSince = tick; }
				else if ((st.CandBiome != st.Biome || st.CandLayer != st.Layer) && tick - st.CandSince >= BiomeStableTicks)
				{
					bool deeper = st.Layer == "surface" && (st.CandLayer == "underground" || st.CandLayer == "cavern");
					bool newBiome = st.CandBiome != st.Biome && !(st.Biome == "Forest" && st.CandBiome == "Caves" || st.Biome == "Caves" && st.CandBiome == "Forest");
					string what = deeper ? $"{p.Name} went underground into a cave" + (newBiome ? $" ({p.Biome})" : "") + "." : newBiome ? $"{p.Name} entered the {Place(p)}." : $"{p.Name} is now {p.Layer}.";
					st.Biome = st.CandBiome; st.Layer = st.CandLayer;
					foreach (var a in agents) AgentRegistry.Emit(a, "human_biome", what + (a.Position.HasValue ? $" ({Rel(a.Position.Value, p.Pos)})" : ""), new JObject { ["name"] = p.Name, ["biome"] = p.Biome, ["layer"] = p.Layer, ["x"] = p.Tile.X, ["y"] = p.Tile.Y });
				}
				// something notable in their pockets
				try { AllyPickups(agents, p.Name, pl, st); } catch (Exception) { }
			}
			// squadmates: an agent that picked up something notable tells the others
			foreach (var a in agents) { try { SquadPickups(agents, a); } catch (Exception) { } }
		}

		// ------------------------------------------------------------------------------------------------ deaths (world-wide, as a player reads them in chat)
		private static readonly Dictionary<string, string> _cause = new();

		/// <summary>ModPlayer.Kill on the server: the game's own death line for this human ("Eve fell to her death."), kept for the death event the next tick raises.</summary>
		public static void HumanKilled(Player pl, Terraria.DataStructures.PlayerDeathReason reason)
		{
			try
			{
				if (pl == null || string.IsNullOrEmpty(pl.name) || !AgentMode.On || !AgentWorldDriver.HumanSlots().Any(h => h.Slot == pl.whoAmI)) return;
				string t = reason?.GetDeathText(pl.name).ToString();
				if (!string.IsNullOrWhiteSpace(t)) lock (_cause) _cause[pl.name] = t.Trim();
			}
			catch (Exception) { }
		}

		/// <summary>The death line as the game put it in chat (the game picks one of several texts at random, so the line a player read is the one to quote); else the text the death reason gives.</summary>
		private static string Cause(string name)
		{
			string fallback = null;
			lock (_cause) { if (_cause.TryGetValue(name, out var t)) { _cause.Remove(name); fallback = t; } }
			try
			{
				lock (AgentWorldDriver.Chat)
				{
					for (int i = AgentWorldDriver.Chat.Count - 1; i >= 0; i--)
					{
						var c = AgentWorldDriver.Chat[i]; if (Main.GameUpdateCount - c.Tick > 300) break;
						if (string.IsNullOrEmpty(c.From) && c.Text != null && c.Text.StartsWith(name, StringComparison.Ordinal) && !c.Text.Contains("[")) return c.Text.Trim();
					}
				}
			}
			catch (Exception) { }
			return fallback;
		}

		/// <summary>"Eve fell to her death" from "Eve fell to her death." (a trailing full stop comes off so the place can follow).</summary>
		private static string NoStop(string s) => s.TrimEnd().TrimEnd('.', '!');

		/// <summary>A human died: every agent is told, wherever it was (a player sees the death line in chat from any distance), with the cause and where, relative to that agent. "near" in the data says it was within <see cref="NearbyTiles"/>.</summary>
		private static void HumanDied(List<Agent> agents, Person p)
		{
			string cause = Cause(p.Name);
			foreach (var a in agents)
			{
				var ap = a.Position; string head = cause != null ? NoStop(cause) : p.Name + " died";
				string text; int dist = -1;
				if (ap.HasValue) { dist = (int)(Vector2.Distance(ap.Value, p.Pos) / 16f); string rel = Rel(ap.Value, p.Pos); text = rel == "right beside you" ? $"{head} right beside you." : $"{head}, {rel}."; }
				else text = head + ".";
				AgentRegistry.Emit(a, "human_died", text, new JObject { ["name"] = p.Name, ["x"] = p.Tile.X, ["y"] = p.Tile.Y, ["cause"] = cause, ["distance"] = dist, ["near"] = dist >= 0 && dist <= NearbyTiles });
			}
		}

		/// <summary>An agent body died: the other agents hear of it wherever it was, with the cause the body's own death record gives.</summary>
		public static void SquadmateDied(Agent dead, JObject info)
		{
			try
			{
				string cause = info != null ? (string)info["cause"] : null; bool has = info?["x"] != null; int x = has ? (int)info["x"] : 0, y = has ? (int)info["y"] : 0;
				var at = new Vector2(x * 16f + 8f, y * 16f + 8f);
				foreach (var o in AgentRegistry.Snapshot())
				{
					if (o == dead || o.LevyId == dead.LevyId) continue;
					var op = o.Position; string rel = op.HasValue && has ? Rel(op.Value, at) : null;
					string text = $"{dead.Name} died" + (cause != null ? " of " + cause : "") + (rel == null ? "" : rel == "right beside you" ? " right beside you" : ", " + rel) + ".";
					AgentRegistry.Emit(o, "squad_died", text, new JObject { ["name"] = dead.Name, ["x"] = x, ["y"] = y, ["cause"] = cause, ["distance"] = op.HasValue && has ? (int)(Vector2.Distance(op.Value, at) / 16f) : -1 });
				}
			}
			catch (Exception) { }
		}

		private static string PlaceText(Person p) => $"in the {Place(p)}";

		// ------------------------------------------------------------------------------------------------ notable pickups
		/// <summary>An item worth a remark: rare (orange and up) or a rare-ish accessory; never coins.</summary>
		public static bool Notable(Item it) => it != null && !it.IsAir && !it.IsACoin && (it.rare >= ItemRarityID.Orange || it.accessory && it.rare >= ItemRarityID.Green);

		private static void AllyPickups(List<Agent> agents, string name, Player pl, HumanState st)
		{
			var cur = new HashSet<int>(); var fresh = new List<Item>();
			void Add(Item it) { if (!Notable(it)) return; cur.Add(it.type); if (st.Baselined && !st.Notable.Contains(it.type) && !fresh.Any(f => f.type == it.type)) fresh.Add(it); }
			foreach (var it in pl.inventory) Add(it); foreach (var it in pl.armor) Add(it);
			st.Notable = cur;
			if (!st.Baselined) { st.Baselined = true; return; }
			if (fresh.Count == 0 || fresh.Count > 6) return;
			string key = "h:" + name; uint now = Main.GameUpdateCount;
			if (_lastAlly.TryGetValue(key, out uint last) && now - last < 60 * 10) return;
			_lastAlly[key] = now;
			string items = string.Join(", ", fresh.Select(f => f.Name));
			foreach (var a in agents) AgentRegistry.Emit(a, "ally_found", $"{name} picked up {items}.", new JObject { ["who"] = name, ["items"] = new JArray(fresh.Select(f => f.Name)) });
		}

		private static void SquadPickups(List<Agent> agents, Agent a)
		{
			var bag = a.Body?.Bag; if (bag == null) return;
			var cur = new HashSet<int>(); var fresh = new List<Item>();
			bool had = _agentNotable.TryGetValue(a.Id, out var prev);
			foreach (var it in bag) if (Notable(it)) { cur.Add(it.type); if (had && !prev.Contains(it.type) && !fresh.Any(f => f.type == it.type)) fresh.Add(it); }
			_agentNotable[a.Id] = cur;
			if (!had || fresh.Count == 0 || fresh.Count > 6) return;
			string key = "a:" + a.Id; uint now = Main.GameUpdateCount;
			if (_lastAlly.TryGetValue(key, out uint last) && now - last < 60 * 10) return;
			_lastAlly[key] = now;
			string items = string.Join(", ", fresh.Select(f => f.Name));
			foreach (var o in agents) if (o != a) AgentRegistry.Emit(o, "ally_found", $"{a.Name} picked up {items}.", new JObject { ["who"] = a.Name, ["items"] = new JArray(fresh.Select(f => f.Name)) });
		}

		// ------------------------------------------------------------------------------------------------ pings and emotes (hooks below)
		/// <summary>A human pinged the map at a world position (vanilla's map ping, as the server received it).</summary>
		public static void HumanPinged(int slot, Vector2 world)
		{
			var pl = slot >= 0 && slot < Main.maxPlayers ? Main.player[slot] : null; string name = pl?.name; if (string.IsNullOrEmpty(name) || !IsHuman(slot)) return;
			PingsHeard++;
			foreach (var a in AgentRegistry.Snapshot())
			{
				var ap = a.Position;
				AgentRegistry.Emit(a, "human_ping", $"{name} pinged the map at ({(int)(world.X / 16)},{(int)(world.Y / 16)})" + (ap.HasValue ? $", {Rel(ap.Value, world)}." : "."), new JObject { ["name"] = name, ["x"] = (int)(world.X / 16), ["y"] = (int)(world.Y / 16) });
			}
		}

		/// <summary>A human played an emote bubble.</summary>
		public static void HumanEmoted(Player pl, int emoteId)
		{
			int slot = Array.IndexOf(Main.player, pl);
			if (pl == null || slot < 0 || !IsHuman(slot)) return;
			EmotesHeard++;
			string en = AgentEmote.NameOf(emoteId);
			foreach (var a in AgentRegistry.Snapshot())
				AgentRegistry.Emit(a, "human_emote", $"{pl.name} emoted: {en}" + (a.Position.HasValue ? $" ({Rel(a.Position.Value, pl.Center)})." : "."), new JObject { ["name"] = pl.name, ["emote"] = en, ["emote_id"] = emoteId });
		}

		private static bool IsHuman(int slot) { foreach (var h in AgentWorldDriver.HumanSlots()) if (h.Slot == slot) return true; return false; }
	}

	/// <summary>The two vanilla messages a human can send that the server sees: a map ping and an emote bubble. Both are hooked only to listen; nothing in the game changes.</summary>
	public sealed class AgentPeopleHooks : ModSystem
	{
		public override void Load()
		{
			Terraria.GameContent.UI.On_EmoteBubble.NewBubble += OnNewBubble;
			Terraria.GameContent.NetModules.On_NetPingModule.Deserialize += OnPing;
		}
		public override void Unload()
		{
			Terraria.GameContent.UI.On_EmoteBubble.NewBubble -= OnNewBubble;
			Terraria.GameContent.NetModules.On_NetPingModule.Deserialize -= OnPing;
		}

		private static int OnNewBubble(Terraria.GameContent.UI.On_EmoteBubble.orig_NewBubble orig, int emoticon, WorldUIAnchor anchor, int delay)
		{
			int r = orig(emoticon, anchor, delay);
			try
			{
				if ((Main.dedServ || AgentSp.Active) && AgentMode.On && anchor != null && anchor.type == WorldUIAnchor.AnchorType.Entity && anchor.entity is Player pl) AgentPeople.HumanEmoted(pl, emoticon);
			}
			catch (Exception) { }
			return r;
		}

		private static bool OnPing(Terraria.GameContent.NetModules.On_NetPingModule.orig_Deserialize orig, Terraria.GameContent.NetModules.NetPingModule self, BinaryReader reader, int userId)
		{
			Vector2? pos = null;
			try
			{
				if (Main.dedServ && AgentMode.On && reader.BaseStream.CanSeek) { long at = reader.BaseStream.Position; var v = new Vector2(reader.ReadSingle(), reader.ReadSingle()); reader.BaseStream.Position = at; pos = v; }
			}
			catch (Exception) { }
			bool ok = orig(self, reader, userId);
			try { if (pos.HasValue) AgentPeople.HumanPinged(userId, pos.Value); } catch (Exception) { }
			return ok;
		}
	}
}
