using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Levy.Common.Config;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Lab commands for the agentevents checks (agentlink_test.py, e2e_events):
	///   lab_world_load_place  puts the stand-in commander at the world spawn, takes an agent's body off the field without touching its record (what a world load leaves) and runs the roster's deployment pass: the placement a saved agent body gets on load. {agent};
	///   lab_mutiny            Wage Mutiny on: a plain unpaid levy record and the agent records go through the mutiny start and a dawn payroll; reports who revolted. {on: 0/1 restores the setting};
	///   lab_fall_setting      the SoldiersTakeFallDamage config value and the fall override, set and read: {config: 0/1, override: -1/0/1};
	///   lab_levy_fall         an ordinary levy and the agent's own body dropped from a height: the hits each takes.
	/// Only with the lab on (LEVY_AGENTLINK_LAB=1).
	/// </summary>
	public static class AgentEventsLab
	{
		public static void Register()
		{
			AgentAdmin.Extra["lab_world_load_place"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no such agent"); var rec = a.Record ?? throw new ArgumentException("no record");
				var roster = RosterSystem.Instance;
				AgentWorldDriver.CommanderAt = new Vector2(Main.spawnTileX * 16f + 8f, Main.spawnTileY * 16f - 24f);
				var cmd = Main.player[0];
				if (cmd != null && cmd.active && cmd.name == AgentWorldDriver.CommanderName) { cmd.Center = AgentWorldDriver.CommanderAt; cmd.velocity = Vector2.Zero; if (cmd.TryGetModPlayer(out global::Levy.Common.Potions.SpectatorPlayer s)) s.Anchor = cmd.Center; }
				if (rec.HasBody) RosterSystem.RetireBody(Main.npc[rec.BodyIndex].ModNPC as SoldierNPC);
				rec.BodyIndex = -1; rec.Dead = false; rec.CurrentHp = rec.MaxHp;
				roster.Deploy();
				return new JObject { ["has_body"] = rec.HasBody, ["x"] = rec.HasBody ? (int)(Main.npc[rec.BodyIndex].Bottom.X / 16f) : -1, ["y"] = rec.HasBody ? (int)(Main.npc[rec.BodyIndex].Bottom.Y / 16f) : -1, ["commander_online"] = cmd != null && cmd.active && cmd.name == rec.CommanderName };
			};
			AgentAdmin.Extra["lab_mutiny"] = j =>
			{
				var cfg = LevyConfig.Get; bool before = cfg.WageMutiny;
				try
				{
					cfg.WageMutiny = (int?)j["on"] != 0;
					var roster = RosterSystem.Instance;
					var control = new SoldierRecord { Id = roster.NextId++, Kind = global::Levy.Common.SoldierKind.Regular, Grade = global::Levy.Common.Grade.Levy, Name = "Pvt. Control" };
					var agents = roster.Regulars.Where(r => r.AgentMode).ToList();
					foreach (var r in agents) { r.DaysUnpaid = 0; r.Mutinous = false; }
					var unpaid = new List<SoldierRecord> { control }; unpaid.AddRange(agents);
					MutinySystem.Begin(unpaid, null);   // the unpaid dawn's mutiny start, with an ordinary levy in the same group as the control
					roster.OnDawn(); roster.OnDawn();   // two dawn payrolls (a barracks near no one, the agents' stand-in commander)
					var a0 = agents.FirstOrDefault(); bool forced = false;
					if (a0 != null) { a0.Mutinous = true; a0.WageOwed = 500; for (int i = 0; i <= global::Levy.Common.LevyConstants.Mutiny.SettleIntervalTicks + 1; i++) MutinySystem.Tick(); forced = a0.Mutinous || a0.WageOwed != 0; }
					return new JObject
					{
						["enabled"] = MutinySystem.Enabled, ["control_mutinous"] = MutinySystem.IsMutinous(control), ["agents"] = agents.Count,
						["agent_mutinous"] = new JArray(agents.Select(r => r.Mutinous || MutinySystem.IsMutinous(r))), ["agent_days_unpaid"] = new JArray(agents.Select(r => r.DaysUnpaid)), ["agent_wage_owed"] = new JArray(agents.Select(r => r.WageOwed)),
						["agent_flag_survived_tick"] = forced, ["regulars_after"] = roster.Regulars.Count(r => r.AgentMode), ["agents_left"] = agents.Count(r => roster.Regulars.Contains(r)),
					};
				}
				finally { if ((int?)j["restore"] != 0) cfg.WageMutiny = before; }
			};
			AgentAdmin.Extra["lab_fall_setting"] = j =>
			{
				var cfg = LevyConfig.Get;
				if (j["config"] != null) cfg.SoldiersTakeFallDamage = (int)j["config"] != 0;
				if (j["override"] != null) SoldierNPC.FallDamageOverride = (int)j["override"];
				return new JObject { ["config"] = cfg.SoldiersTakeFallDamage, ["override"] = SoldierNPC.FallDamageOverride, ["agent_fall_damage"] = SoldierNPC.AgentFallDamageEnabled, ["levy_fall_damage"] = SoldierNPC.FallDamageEnabled };
			};
			AgentAdmin.Extra["lab_fall_totals"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no such agent"); var s = a.Soldier ?? throw new ArgumentException("no body");
				return new JObject { ["hits"] = s.FallHits, ["damage"] = s.FallDamageTotal, ["last_tiles"] = s.LastFallTiles, ["life"] = s.NPC.life };
			};
		}
	}
}
