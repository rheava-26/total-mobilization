using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Link;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// Loot detours: while a script does its job (explore, mine_until, gather, go_to) it turns aside for loot it passes: chests, pots, Life and Mana Crystals, and valuable ore
	/// (gold and platinum and up, gems, any modded ore) even when the script was asked for another ore. On by default; <c>detour_loot: false</c> turns it off.
	/// Never from a team chest (one an agent placed, one inside a valid house, one near the squad's home), and only within a few tiles of where the body is (the script's own radius).
	/// </summary>
	public abstract partial class BodyScript
	{
		/// <summary>The detour option (run_script argument detour_loot, default true) and the farthest a detour goes (tiles).</summary>
		protected bool Detour = true; protected int DetourMax = 30;

		protected void ReadDetour(int max, bool def = true)
		{
			var t = Args?["detour_loot"];
			Detour = t != null && t.Type == JTokenType.Boolean ? (bool)t : def; DetourMax = max;
		}

		/// <summary>Valuable ore: gold and platinum and up, gems, any modded ore. Not copper, tin, iron, lead, silver, tungsten, and not hellstone (it sits in lava).</summary>
		public static bool ValuableOre(SeenThing t)
		{
			if (t == null) return false;
			if (t.Kind == "gem") return true;
			if (t.Kind != "ore") return false;
			if (t.Type >= TileID.Count) return true;
			return t.Type switch
			{
				TileID.Copper or TileID.Tin or TileID.Iron or TileID.Lead or TileID.Silver or TileID.Tungsten or TileID.Hellstone => false,
				_ => true,
			};
		}

		/// <summary>The pick power a vanilla ore needs (the game's own gates); 0 for gems and modded ore (the body tries and the refusal is remembered).</summary>
		public static int MinPick(int type) => type switch
		{
			TileID.Meteorite => 50, TileID.Demonite or TileID.Crimtane => 55, TileID.Cobalt or TileID.Palladium => 100, TileID.Mythril or TileID.Orichalcum => 110,
			TileID.Adamantite or TileID.Titanium => 150, TileID.Chlorophyte => 200, TileID.LunarOre => 225, _ => 0,
		};

		protected bool PickOk(IAgentBody body, SeenThing t)
		{
			int need = MinPick(t.Type); if (need == 0) return true;
			int best = 0; var bag = body?.Bag; if (bag != null) foreach (var i in bag) if (!StatusBuilder.Empty(i) && i.pick > best) best = i.pick;
			return best >= need;
		}

		/// <summary>The thing is within the detour radius when the detour option is on (and the agent did not say loot_chests, loot_pots or loot_crystals false for its kind).</summary>
		protected bool DetourReach(SeenThing t)
		{
			if (!Detour || t.Dist > DetourMax) return false;
			// an explicit "no" from the agent for this kind of loot wins over the detour
			string arg = t.Kind == "chest" ? "loot_chests" : t.Kind == "pot" ? "loot_pots" : t.Kind == "life_crystal" || t.Kind == "mana_crystal" || t.Kind == "life_fruit" ? "loot_crystals" : null;
			var j = arg == null ? null : Args?[arg];
			return !(j != null && j.Type == JTokenType.Boolean && !(bool)j);
		}

		/// <summary>A loot plan is queued or one of its actions is running.</summary>
		protected bool LootActive => Plan.Count > 0 || _draining >= 0 || _awaiting != null;

		/// <summary>A trip turns aside for loot only while the body is healthy (above half HP).</summary>
		protected bool DetourHealthy() { var n = A.Npc; return n == null || n.life * 100 >= ScriptRun.TravelMinHpPct * n.lifeMax; }

		/// <summary>Plans a detour to loot in view; the refusals of looting never count against the script that made the detour.</summary>
		protected bool DetourPlan(IAgentBody body) { int r0 = Refusals; bool b = PlanLoot(body); Refusals = r0; return b; }
	}
}
