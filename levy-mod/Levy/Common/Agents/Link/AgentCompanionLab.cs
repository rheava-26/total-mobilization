using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.GameContent.UI;
using Terraria.ID;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands for the companion checks (agentlink_test.py companion): a stand-in human player that is moved, hurt, killed, given items and zone flags, a map ping and an emote sent through the
	/// vanilla handlers, the check-in clock, and the emote list. Only with the lab on (LEVY_AGENTLINK_LAB=1). The stand-in is the co-op scene's lab_fake_human (an active Player in a free slot with a name).
	/// </summary>
	public sealed class AgentCompanionLab : ModSystem
	{
		private sealed class Pin { public Vector2 Pos; public bool Dead; public int Life = 100, LifeMax = 100; public HashSet<string> Zones = new(); public bool Has; }
		private static readonly Dictionary<int, Pin> Pins = new();

		/// <summary>Called from the lab's OnWorldLoad (one line there).</summary>
		public static void Register()
		{
			AgentAdmin.Extra["lab_human_set"] = j =>
			{
				int slot = (int)j["slot"]; var p = Main.player[slot]; if (!Pins.TryGetValue(slot, out var pin)) Pins[slot] = pin = new Pin();
				if (j["x"] != null) { pin.Pos = new Vector2((float)(double)j["x"] * 16f + 8f, (float)(double)j["y"] * 16f + 8f); pin.Has = true; }
				if (j["life"] != null) pin.Life = (int)j["life"];
				if (j["life_max"] != null) pin.LifeMax = (int)j["life_max"];
				if (j["dead"] != null) pin.Dead = (bool)j["dead"];
				if (j["zones"] is JArray z) { pin.Zones = new HashSet<string>(z.Select(x => (string)x)); }
				if (j["item"] != null) { var it = new Item(); it.SetDefaults((int)j["item"]); p.inventory[0] = it; p.selectedItem = 0; }
				if (j["name"] != null) p.name = (string)j["name"];
				Apply(slot, p, pin);
				if (j["kill"] != null)
				{
					// a death through the game's own KillMe (its death line goes to chat, ModPlayer.Kill reports the cause), as the server runs it for a remote player
					var reason = (string)j["kill"] == "fall" ? PlayerDeathReason.ByOther(0) : PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral((string)j["kill"]));
					pin.Dead = true; p.statLife = 1; p.KillMe(reason, 9999.0, 0); pin.Dead = true; Apply(slot, p, pin);
				}
				var q = AgentPeople.Of(slot, p);
				return new JObject { ["name"] = q.Name, ["x"] = q.Tile.X, ["y"] = q.Tile.Y, ["biome"] = q.Biome, ["layer"] = q.Layer, ["holding"] = q.Holding };
			};
			AgentAdmin.Extra["lab_human_item"] = j =>
			{
				int slot = (int)j["slot"]; var p = Main.player[slot]; var it = new Item(); it.SetDefaults((int)j["item"]); it.stack = (int?)j["count"] ?? 1;
				int at = (int?)j["at"] ?? 6; p.inventory[at] = it; return new JObject { ["slot"] = at, ["item"] = it.Name, ["rare"] = it.rare, ["notable"] = AgentPeople.Notable(it) };
			};
			AgentAdmin.Extra["lab_wormhole"] = j =>
			{
				// the server half of a Wormhole Potion click on an agent's map head: the same call the AgentWormhole packet makes for the sender
				int slot = (int)j["slot"]; var p = Main.player[slot]; int levy = j["agent"] != null ? (AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no such agent")).LevyId : (int)j["levy_id"];
				if (j["dead"] != null) p.dead = (bool)j["dead"];
				int potions = 0; for (int i = 0; i < 58; i++) if (p.inventory[i].type == AgentWormhole.PotionType) potions += p.inventory[i].stack;
				bool ok = AgentWormhole.TryTeleport(p, levy, out string why);
				int after = 0; for (int i = 0; i < 58; i++) if (p.inventory[i].type == AgentWormhole.PotionType) after += p.inventory[i].stack;
				var r = Systems.RosterSystem.Instance?.FindById(levy); Vector2 lv = r != null && r.HasBody ? Main.npc[r.BodyIndex].Center : Vector2.Zero;
				return new JObject { ["ok"] = ok, ["why"] = why, ["potions_before"] = potions, ["potions_after"] = after, ["x"] = p.position.X, ["y"] = p.position.Y, ["levy_x"] = lv.X, ["levy_y"] = lv.Y, ["teleports"] = AgentWormhole.Teleports };
			};
			AgentAdmin.Extra["lab_human_ping"] = j =>
			{
				// the real vanilla handler for a map ping, fed the packet body a client sends (two floats); the hook around it is what reports the ping
				int slot = (int)j["slot"]; var ms = new MemoryStream(); var w = new BinaryWriter(ms); w.Write((float)((double)j["x"] * 16.0)); w.Write((float)((double)j["y"] * 16.0)); w.Flush(); ms.Position = 0;
				bool ok = new Terraria.GameContent.NetModules.NetPingModule().Deserialize(new BinaryReader(ms), slot);
				return new JObject { ["handled"] = ok, ["pings_heard"] = AgentPeople.PingsHeard };
			};
			AgentAdmin.Extra["lab_human_emote"] = j =>
			{
				int slot = (int)j["slot"]; int id = (int?)j["id"] ?? -1;
				if (id < 0) id = AgentEmote.IdOf((string)j["name"]);
				int b = EmoteBubble.NewBubble(id, new WorldUIAnchor(Main.player[slot]), 360);
				return new JObject { ["bubble"] = b, ["emotes_heard"] = AgentPeople.EmotesHeard, ["name"] = AgentEmote.NameOf(id) };
			};
			AgentAdmin.Extra["lab_emotes"] = j => new JObject { ["names"] = new JArray(AgentEmote.Names()), ["bubbles"] = AgentEmote.ActiveBubbles() };
			AgentAdmin.Extra["lab_bubbles"] = j => AgentEmote.ActiveBubbles();
			AgentAdmin.Extra["lab_checkin"] = j =>
			{
				if (j["min"] != null) AgentMode.CheckInMin = (double)j["min"];
				if (j["agent"] != null) AgentFeedback.AskNow(AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no such agent"));
				return new JObject { ["min"] = AgentMode.CheckInMin, ["asked"] = AgentFeedback.Asked, ["written"] = AgentFeedback.Written };
			};
			AgentAdmin.Extra["lab_feedback_file"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no such agent"); string path = AgentFeedback.PathOf(a);
				return new JObject { ["path"] = path, ["exists"] = File.Exists(path), ["text"] = File.Exists(path) ? File.ReadAllText(path) : "" };
			};
			AgentAdmin.Extra["lab_quickchat"] = j => new JObject { ["lines"] = new JArray(AgentQuickChat.Lines.Select(l => new JObject { ["name"] = l.Name, ["line"] = l.Line })) };
			// what the cave mouth check sees at a column: the first ground there and 5 tiles either side, whether the agent's view calls the pit lit, and the clock
			AgentAdmin.Extra["lab_cave_probe"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no such agent"); int x = (int)j["x"];
				int g = Scripts.BodyScript.SurfaceAt(x), gl = Scripts.BodyScript.SurfaceAt(x - 5), gr = Scripts.BodyScript.SurfaceAt(x + 5);
				var v = a.View;
				return new JObject { ["g"] = g, ["gl"] = gl, ["gr"] = gr, ["lit_at_g_minus_2"] = v != null && v.IsLit(x, g - 2), ["on_screen"] = v != null && v.Rect.Contains(x, g), ["feet_y"] = a.Body?.FeetTile.Y, ["world_surface"] = (int)Main.worldSurface, ["day"] = Main.dayTime, ["scan_age"] = v == null ? -1 : (int)(Main.GameUpdateCount - v.Tick) };
			};
			AgentAdmin.Extra["lab_team"] = j =>
			{
				int x = (int)j["x"], y = (int)j["y"];
				return new JObject { ["team_zone"] = AgentTeam.InTeamZone(x, y), ["team_chest"] = AgentTeam.IsTeamChest(x, y), ["homes"] = new JArray(AgentTeam.HomePoints().Select(p => new JArray(p.X, p.Y))) };
			};
		}

		private static void Apply(int slot, Player p, Pin pin)
		{
			p.active = true; p.velocity = Vector2.Zero; p.dead = pin.Dead; p.statLifeMax = p.statLifeMax2 = pin.LifeMax; p.statLife = pin.Dead ? 0 : Math.Min(pin.Life, pin.LifeMax);
			if (pin.Dead) p.respawnTimer = 600;
			if (pin.Has) p.Center = pin.Pos;
			p.ZoneJungle = pin.Zones.Contains("jungle"); p.ZoneSnow = pin.Zones.Contains("snow"); p.ZoneDesert = pin.Zones.Contains("desert"); p.ZoneUndergroundDesert = pin.Zones.Contains("udesert");
			p.ZoneGlowshroom = pin.Zones.Contains("glowshroom"); p.ZoneGranite = pin.Zones.Contains("granite"); p.ZoneMarble = pin.Zones.Contains("marble"); p.ZoneDungeon = pin.Zones.Contains("dungeon");
			p.ZoneCorrupt = pin.Zones.Contains("corrupt"); p.ZoneCrimson = pin.Zones.Contains("crimson"); p.ZoneHallow = pin.Zones.Contains("hallow"); p.ZoneBeach = pin.Zones.Contains("beach");
		}

		/// <summary>The stand-in humans stay where the lab put them (a real client sets its own position and flags; a stand-in has no client to do it).</summary>
		public override void PostUpdateEverything()
		{
			if (!AgentLinkLab.On || Pins.Count == 0) return;
			foreach (var kv in Pins) { var p = Main.player[kv.Key]; if (p != null && p.active) Apply(kv.Key, p, kv.Value); }
		}

		public override void OnWorldUnload() => Pins.Clear();
	}
}
