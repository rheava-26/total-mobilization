using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;
using Levy.Common.Soldiers;
using Levy.Common.Systems;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands of the "agent player" checks (agentlink_test.py, section player): an agent body must move only by its own actions. They poke what a human's Levy orders and an attached commander do to an agent body,
	/// and watch for jumps (a body moved far in one tick) the way the run recorder's body samples did. Registered next to the other lab commands (AgentLinkLab.OnWorldLoad); inert without LEVY_AGENTLINK_LAB=1.
	/// </summary>
	public sealed class AgentPlayerLab : ModSystem
	{
		private static readonly Dictionary<int, Vector2> _last = new();
		private static readonly Dictionary<int, (int Jumps, float Biggest, int TeleportsOk)> _jumps = new();
		/// <summary>A move this long in one tick (px) is a teleport: a fall tops out at 10 px a tick.</summary>
		private const float JumpPx = 96f;
		/// <summary>The lab's own moves (lab_teleport, a mirror) are expected: a window of ticks after one in which a jump is not counted.</summary>
		private static uint _quietUntil;

		public static void Quiet(int ticks = 20) => _quietUntil = Main.GameUpdateCount + (uint)ticks;

		public override void PostUpdateEverything()
		{
			if (!AgentLinkLab.On || Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient) return;
			foreach (var a in AgentRegistry.Snapshot())
			{
				var n = a.Npc; if (n == null) { _last.Remove(a.LevyId); continue; }
				if (_last.TryGetValue(a.LevyId, out var p) && Main.GameUpdateCount > _quietUntil)
				{
					float d = Vector2.Distance(p, n.Center);
					if (d > JumpPx) { _jumps.TryGetValue(a.LevyId, out var t); _jumps[a.LevyId] = (t.Jumps + 1, Math.Max(t.Biggest, d / 16f), t.TeleportsOk); }
				}
				_last[a.LevyId] = n.Center;
			}
		}

		public static void Register()
		{
			AgentAdmin.Extra["lab_attach"] = j => { if (j["on"] != null) AgentMode.AttachCommander = (bool)j["on"]; return AgentMode.AttachCommander; };
			AgentAdmin.Extra["lab_jumps"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent");
				_jumps.TryGetValue(a.LevyId, out var t);
				var o = new JObject { ["jumps"] = t.Jumps, ["biggest_tiles"] = Math.Round(t.Biggest, 1) };
				if ((bool?)j["reset"] == true) { _jumps.Remove(a.LevyId); _last.Remove(a.LevyId); }
				return o;
			};
			AgentAdmin.Extra["lab_quiet"] = j => { Quiet((int?)j["ticks"] ?? 30); return true; };
			AgentAdmin.Extra["lab_set_order"] = j =>
			{
				var rec = (j["agent"] != null ? AgentRegistry.ById((string)j["agent"])?.Record : RosterSystem.Instance.Regulars.FirstOrDefault(r => r.Id == (int)j["levy_id"])) ?? throw new ArgumentException("no record");
				if (j["order"] != null) rec.Order = Enum.Parse<SoldierOrder>((string)j["order"], true);
				if (j["hold_fire"] != null) rec.HoldFire = (bool)j["hold_fire"];
				if (j["stood_down"] != null) rec.StoodDown = (bool)j["stood_down"];
				return new JObject { ["order"] = rec.Order.ToString(), ["hold_fire"] = rec.HoldFire };
			};
			AgentAdmin.Extra["lab_agent_orders"] = j =>
			{
				var a = j["agent"] != null ? AgentRegistry.ById((string)j["agent"]) : AgentRegistry.ByLevy((int)j["levy_id"]); var rec = a?.Record ?? RosterSystem.Instance.Regulars.FirstOrDefault(r => r.Id == (int)j["levy_id"]) ?? throw new ArgumentException("no record"); var n = a?.Npc;
				return new JObject
				{
					["order"] = rec.Order.ToString(), ["hold_fire"] = rec.HoldFire, ["stood_down"] = rec.StoodDown, ["commander"] = rec.CommanderName, ["attach"] = AgentMode.AttachCommander,
					["x"] = n?.Center.X, ["y"] = n?.Center.Y, ["declined_hops"] = Body.AgentBodySystem.DeclinedHops,
				};
			};
			// a human's Levy order, as the order UI would send it (from a barracks, so no earshot test): the fake human of a slot gives it to every levy that names that player as its commander
			AgentAdmin.Extra["lab_issue_order"] = j =>
			{
				int slot = (int)j["slot"]; var p = Main.player[slot]; var o = Enum.Parse<SoldierOrder>((string)j["order"], true);
				try { RosterSystem.Instance.IssueOrder(p, o, true); return "issued"; }
				catch (Exception e) { return "threw " + e.GetType().Name + ": " + e.Message; }
			};
			AgentAdmin.Extra["lab_forget_cleared"] = j =>
			{
				var f = typeof(Body.AgentBodySystem).GetField("_ordersCleared", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
				if (f?.GetValue(null) is System.Collections.IEnumerable) { f.FieldType.GetMethod("Clear").Invoke(f.GetValue(null), null); return true; }
				return false;
			};
			AgentAdmin.Extra["lab_body_box"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent"); var n = a.Npc ?? throw new ArgumentException("no body");
				var s = a.Soldier;
				return new JObject { ["w"] = n.width, ["h"] = n.height, ["dummy_w"] = s?.Dummy?.width, ["dummy_h"] = s?.Dummy?.height, ["x"] = n.position.X, ["y"] = n.position.Y, ["vx"] = n.velocity.X, ["vy"] = n.velocity.Y, ["no_gravity"] = n.noGravity, ["collide_y"] = n.collideY, ["on_floor_px"] = n.Bottom.Y };
			};
			// a human holds a chest open (Player.chest), as a client that opened it does
			AgentAdmin.Extra["lab_player_chest"] = j => { int slot = (int)j["slot"]; Main.player[slot].chest = (int?)j["chest"] ?? -1; return Main.player[slot].chest; };
			// the chest at a tile, by index and contents
			AgentAdmin.Extra["lab_chest_items"] = j =>
			{
				int ci = (int)j["chest"]; var c = Main.chest[ci]; var arr = new JArray();
				for (int i = 0; i < c.item.Length; i++) if (!c.item[i].IsAir) arr.Add(new JObject { ["slot"] = i, ["name"] = c.item[i].Name, ["stack"] = c.item[i].stack });
				return arr;
			};
			AgentAdmin.Extra["lab_chest_set"] = j =>
			{
				int ci = (int)j["chest"]; var c = Main.chest[ci]; int slot = (int)j["slot"]; int type = (int)j["item"]; int n = (int?)j["count"] ?? 1;
				c.item[slot] = new Item(); if (type > 0) { c.item[slot].SetDefaults(type); c.item[slot].stack = n; }
				return true;
			};
		}
	}
}
