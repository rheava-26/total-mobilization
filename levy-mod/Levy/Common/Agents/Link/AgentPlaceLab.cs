using System;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;

namespace Levy.Common.Agents.Link
{
	/// <summary>Lab commands of the placefix checks (agentlink_test.py --only-placefix). Inert without LEVY_AGENTLINK_LAB=1.</summary>
	internal static class AgentPlaceLab
	{
		public static void Register()
		{
			AgentAdmin.Extra["lab_items_clear"] = j => { int n = 0; for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active) { Main.item[i].TurnToAir(); Main.item[i].active = false; n++; } return n; };
			// the second agent of a check leaves again, so later checks count the agents they made
			AgentAdmin.Extra["lab_remove_agent"] = j => { var a = AgentRegistry.ById((string)j["agent"]) ?? throw new ArgumentException("no agent"); var rec = a.Record; AgentRegistry.Agents.Remove(a); if (rec != null) global::Levy.Common.Systems.RosterSystem.Instance.Discharge(rec); return true; };
			AgentAdmin.Extra["lab_npc_type"] = j => Terraria.ModLoader.ModContent.TryFind<Terraria.ModLoader.ModNPC>((string)j["name"], out var m) ? new JObject { ["type"] = m.Type } : new JObject();
			// what the body's combat brain sees right now: why a body does or does not fight
			AgentAdmin.Extra["lab_fight_debug"] = j =>
			{
				var a = AgentRegistry.ById((string)j["agent"]); var s = a?.Soldier ?? throw new ArgumentException("no body npc"); var r = a.Record;
				return new JObject { ["state"] = s.State.ToString(), ["order"] = r.Order.ToString(), ["hold_fire"] = r.HoldFire, ["target"] = s.TargetIndex, ["weapon"] = r.Gear.Weapon?.Name, ["why"] = s.WhyB.ToString() };
			};
		}
	}
}
