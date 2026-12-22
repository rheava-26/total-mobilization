using System;
using System.Collections.Generic;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// OVERLAP (tools/agents/OVERLAP_AUDIT.md): where Levy's own AI gives way to the action an agent chose. An agent body is still a levy underneath, and every Levy system that decides where a
	/// levy goes runs on it too; these rules make the agent's action lead (the weapon still fires, a reflex still steps off a shot) for agent bodies only. Each rule has a LEVY_*=0 switch read at boot;
	/// the lab flips them at run time (lab_overlap_switch) for an A/B in one server. An ordinary levy never reads any of them.
	/// </summary>
	public static class AgentOverlap
	{
		private static bool Env(string name) => Environment.GetEnvironmentVariable(name) != "0";

		/// <summary>LEVY_AGENTSTILL=0: the combat AI's footwork moves a body its action holds still (mining, placing, a dig's or a build's still step, crafting). On: the body stays, the weapon fires at a target it can see.</summary>
		public static bool Still = Env("LEVY_AGENTSTILL");
		/// <summary>LEVY_MARCHHOOK=0: a body an action walks or holds still casts its hook up toward a flying target (the march cleared the climb but not the hook's altitude intent).</summary>
		public static bool MarchHook = Env("LEVY_MARCHHOOK");
		/// <summary>LEVY_AGENTUNARMED=0: a body with no usable weapon backs off from a hostile or walks to its commander (the unarmed stand-away), whatever its agent asked.</summary>
		public static bool Unarmed = Env("LEVY_AGENTUNARMED");
		/// <summary>LEVY_AGENTRESUPPLY=0: a body with a dry weapon walks to an Armory within 40 tiles and takes its ammo; a nearly empty pouch is topped up from an Armory walked past.</summary>
		public static bool Resupply = Env("LEVY_AGENTRESUPPLY");
		/// <summary>LEVY_AGENTBODYGUARD=0: a body a boss has in its sights runs the decoy legs (or stands at 60 tiles from its commander), and a body near a boss's lane steps off it, while its agent's action or script runs.</summary>
		public static bool Bodyguard = Env("LEVY_AGENTBODYGUARD");
		/// <summary>LEVY_AGENTROUT=0: a routed body retreats from the threat or walks to its commander while its agent's action or script runs.</summary>
		public static bool Rout = Env("LEVY_AGENTROUT");
		/// <summary>LEVY_AGENTFLEE=0: a body runs 30 tiles from a Dungeon Guardian while its agent's action or script runs.</summary>
		public static bool Flee = Env("LEVY_AGENTFLEE");
		/// <summary>LEVY_AGENTFALLBACK=0: an Autonomous body (its commander a Spectator who read the Guide to Autonomy) falls back to its commander and regenerates below a third of its life.</summary>
		public static bool FallBack = Env("LEVY_AGENTFALLBACK");
		/// <summary>LEVY_AGENTHOOKFOLLOW=0: a body an action walks (its State reads Follow) casts its hook after a commander who swings on one.</summary>
		public static bool HookFollow = Env("LEVY_AGENTHOOKFOLLOW");
		/// <summary>LEVY_AGENTOOA=0: the Old One's Army takes an agent body off the field (and keeps it off), or calls it up to a human's sentry banner.</summary>
		public static bool Ooa = Env("LEVY_AGENTOOA");
		/// <summary>LEVY_AGENTROOM=0: an agent body waits to respawn while the army fills "Soldiers on screen" (the render cap), and a boss that needs NPC slots may take an agent body off the field.</summary>
		public static bool Room = Env("LEVY_AGENTROOM");
		/// <summary>LEVY_AGENTRESERVE=0: Stand down all (and a card's Reserve) puts an agent body in the reserve with its commander's army: the body leaves the world.</summary>
		public static bool Reserve = Env("LEVY_AGENTRESERVE");

		/// <summary>The switches by name (lab_overlap_switch).</summary>
		public static readonly string[] Names = { "AGENTSTILL", "MARCHHOOK", "AGENTUNARMED", "AGENTRESUPPLY", "AGENTBODYGUARD", "AGENTROUT", "AGENTFLEE", "AGENTFALLBACK", "AGENTHOOKFOLLOW", "AGENTOOA", "AGENTROOM", "AGENTRESERVE" };
		public static bool Get(string name) => name switch
		{
			"AGENTSTILL" => Still, "MARCHHOOK" => MarchHook, "AGENTUNARMED" => Unarmed, "AGENTRESUPPLY" => Resupply, "AGENTBODYGUARD" => Bodyguard, "AGENTROUT" => Rout,
			"AGENTFLEE" => Flee, "AGENTFALLBACK" => FallBack, "AGENTHOOKFOLLOW" => HookFollow, "AGENTOOA" => Ooa, "AGENTROOM" => Room, "AGENTRESERVE" => Reserve, _ => throw new ArgumentException("no overlap switch " + name),
		};
		public static void Set(string name, bool on)
		{
			switch (name)
			{
				case "AGENTSTILL": Still = on; break; case "MARCHHOOK": MarchHook = on; break; case "AGENTUNARMED": Unarmed = on; break; case "AGENTRESUPPLY": Resupply = on; break;
				case "AGENTBODYGUARD": Bodyguard = on; break; case "AGENTROUT": Rout = on; break; case "AGENTFLEE": Flee = on; break; case "AGENTFALLBACK": FallBack = on; break;
				case "AGENTHOOKFOLLOW": HookFollow = on; break; case "AGENTOOA": Ooa = on; break; case "AGENTROOM": Room = on; break; case "AGENTRESERVE": Reserve = on; break; default: throw new ArgumentException("no overlap switch " + name);
			}
		}

		/// <summary>Times each rule gave way to an agent (the lab's A/B reads them; counted always, they are a few integer adds a think on agent bodies only).</summary>
		public static readonly Dictionary<string, long> Gave = new();
		public static void Hit(string name) { Gave[name] = (Gave.TryGetValue(name, out long c) ? c : 0) + 1; Movement.SwitchHits.Hit(name); }

		// ---------------------------------------------------------------- the census (lab): which system decided for an agent body while its agent led
		/// <summary>Census slots. Brain slots count the thinks a system decided the body's goal (each think stands for 6 ticks); movement slots count the ticks a system moved the body instead of the walk.</summary>
		public const int COrder = 0, CMarch = 1, CHold = 2, CEngage = 3, CRouted = 4, CFlee = 5, CFallBack = 6, CGrace = 7, CResupply = 8, CUnarmed = 9, CBodyguard = 10, CBlast = 11, CArena = 12,
			CDodge = 13, CChargeLane = 14, CSetDash = 15, CHookFlight = 16, CHookAltitude = 17, CHookFollow = 18, CHookOther = 19, CKnock = 20, CAvatar = 21, CRoutLed = 22, COther = 23, CCount = 24;
		public static readonly string[] CNames = { "order", "march", "hold", "engage", "routed", "flee", "fallback", "grace", "resupply", "unarmed", "bodyguard", "blast", "arena",
			"dodge", "charge_lane", "set_dash", "hook_flight", "hook_altitude", "hook_follow", "hook_other", "knock", "avatar", "rout_led", "other" };
	}
}
