using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// The agent's standing combat rules, carried out between its decisions (every 15 ticks) through the body's UseItem. Levy's AI still aims and dodges; these are
	/// the player-hand choices the agent set with set_tactics:
	///   heal_below (HP %): drink the strongest healing potion carried when below it (not under Potion Sickness); survival comes first, a running body action is cancelled;
	///   buff_potions (fight | boss | never): drink carried buff potions (Ironskin, Regeneration, Swiftness, Endurance, class potions...) not already active when a fight / a boss starts;
	///   explosives (boss | crowd:N | never): throw a carried explosive (Grenade, Bomb, Dynamite...) at the nearest enemy when a boss is within 25 tiles / N enemies within 10;
	///   sentries and summon (fight | boss | never): use a sentry staff / minion staff when a fight (or a boss fight) starts, once per fight;
	///   flee (true): when HP drops under retreat_hp, the running script is cancelled and the body walks home.
	/// Each rule acts only with what is in the bag. Nothing here is decided for the agent: with no rules set it does nothing.
	/// </summary>
	public static class TacticsRunner
	{
		private static readonly int[] BuffPotions = { ItemID.IronskinPotion, ItemID.RegenerationPotion, ItemID.SwiftnessPotion, ItemID.EndurancePotion, ItemID.ArcheryPotion, ItemID.MagicPowerPotion, ItemID.ManaRegenerationPotion, ItemID.SummoningPotion, ItemID.WrathPotion, ItemID.RagePotion, ItemID.LifeforcePotion, ItemID.ThornsPotion, ItemID.ObsidianSkinPotion, ItemID.TitanPotion, ItemID.HeartreachPotion };
		private static readonly int[] Explosives = { ItemID.Grenade, ItemID.StickyGrenade, ItemID.BouncyGrenade, ItemID.Bomb, ItemID.StickyBomb, ItemID.BouncyBomb, ItemID.Dynamite, ItemID.StickyDynamite, ItemID.BouncyDynamite, ItemID.Beenade, ItemID.MolotovCocktail, ItemID.PartyGirlGrenade };

		/// <summary>Lab switch: LEVY_TACTICSICK=0 lets heal_below cancel the body's action every 15 ticks while the body's own Potion Sickness refuses the drink (A/B).</summary>
		public static readonly bool TacticSickOn = Environment.GetEnvironmentVariable("LEVY_TACTICSICK") != "0";

		public static void Tick(Agent a)
		{
			if (a.Tactics.Count <= 2 || Main.GameUpdateCount % 15 != 0) return; // only stance and retreat_hp: nothing to do
			var body = a.Body; var n = a.Npc; if (body?.Bag == null || n == null) return;
			var bag = body.Bag;
			float hp = 100f * n.life / Math.Max(1, n.lifeMax);
			// healing
			// (the body's own cooldown counts: a levy body keeps Potion Sickness in SoldierNPC.PotionSickness, not as a buff, and UseItem refuses on it; d1 0:59-1:00 cancelled every go_to for 25 s, 15 ticks after each start; LEVY_TACTICSICK)
			if (Int(a, "heal_below", 0) is int hb && hb > 0 && hp < hb && !WorldScan.HasBuff(a, BuffID.PotionSickness) && !(TacticSickOn && a.Soldier != null && a.Soldier.PotionSickness > 0))
			{
				int best = -1, heal = 0;
				for (int i = 0; i < bag.Length; i++) if (!StatusBuilder.Empty(bag[i]) && bag[i].healLife > heal && bag[i].potion) { best = i; heal = bag[i].healLife; }
				if (best >= 0) { if (body.IsBusy) body.Cancel(); Use(a, body, best, null, "heal"); return; }
			}
			// fleeing
			if (Str(a, "flee") == "true" && hp < Int(a, "retreat_hp", 25) && !a.Fleeing)
			{
				a.Fleeing = true;
				if (a.Script != null && a.Script.Name != "return_home") ScriptEngine.Cancel(a, "fleeing at " + (int)hp + "% HP");
				try { ScriptEngine.Start(a, "return_home", null, null); } catch (Exception) { }
				return;
			}
			if (hp > Int(a, "retreat_hp", 25) + 20) a.Fleeing = false;
			// fight edges
			// potion rules (set_tactics "potions"): healing / mana below a percent, keep a buff up in fights (PotionRules)
			var prules = PotionRules.RulesOf(a);
			if (prules != null && prules.Count > 0)
			{
				bool pf = false, pb = false;
				if (a.View != null) foreach (var b in a.View.Beings) if (b.Visible && (b.Kind == "enemy" || b.Kind == "boss")) { if (b.Dist < 20) pf = true; if (b.Boss && b.Dist < 40) pb = true; }
				int manaPct = a.Record != null ? 100 * a.Record.Mana / Math.Max(1, a.Record.MaxMana) : 100;
				var (ps, pwhy) = PotionRules.Decide(prules, bag, (int)hp, manaPct, WorldScan.HasBuff(a, BuffID.PotionSickness) || (a.Soldier != null && a.Soldier.PotionSickness > 0), pf, pb, t => PotionRules.BuffLeft(n, t));
				bool drinking = body.IsBusy && body.CurrentAction == "use_item";
				if (ps >= 0 && !drinking && (pwhy == "heal" || !body.IsBusy)) { if (pwhy == "heal" && body.IsBusy) body.Cancel(); Use(a, body, ps, null, "potion:" + pwhy); return; }
			}
			var v = a.View; if (v == null || body.IsBusy) return;
			var foes = v.Beings.Where(b => b.Visible && (b.Kind == "enemy" || b.Kind == "boss")).ToList();
			bool fight = foes.Any(b => b.Dist < 20); bool boss = foes.Any(b => b.Boss && b.Dist < 40);
			if (!fight && !boss) { a.FightRulesUsed = 0; return; }
			var nearest = foes.OrderBy(b => b.Dist).FirstOrDefault();
			Vector2? aim = nearest != null ? new Vector2(nearest.X, nearest.Y) : null;
			if (Wants(a, "buff_potions", fight, boss) && (a.FightRulesUsed & 1) == 0)
			{
				a.FightRulesUsed |= 1;
				for (int i = 0; i < bag.Length; i++)
					if (!StatusBuilder.Empty(bag[i]) && BuffPotions.Contains(bag[i].type) && bag[i].buffType > 0 && !WorldScan.HasBuff(a, bag[i].buffType)) { Use(a, body, i, null, "buff"); return; }
			}
			if (Wants(a, "sentries", fight, boss) && (a.FightRulesUsed & 2) == 0)
			{
				a.FightRulesUsed |= 2;
				for (int i = 0; i < bag.Length; i++) if (!StatusBuilder.Empty(bag[i]) && bag[i].sentry) { Use(a, body, i, aim, "sentry"); return; }
			}
			if (Wants(a, "summon", fight, boss) && (a.FightRulesUsed & 4) == 0)
			{
				a.FightRulesUsed |= 4;
				for (int i = 0; i < bag.Length; i++) if (!StatusBuilder.Empty(bag[i]) && bag[i].shoot > ProjectileID.None && bag[i].buffType > 0 && bag[i].DamageType == DamageClass.Summon && !bag[i].sentry) { Use(a, body, i, aim, "summon"); return; }
			}
			string ex = Str(a, "explosives");
			if (ex != null && ex != "never" && aim.HasValue && Main.GameUpdateCount - a.LastExplosiveTick > 120)
			{
				bool go = ex == "boss" ? boss : ex.StartsWith("crowd") && foes.Count(b => b.Dist < 10) >= (int.TryParse(ex.Split(':').Last(), out int k) ? k : 3);
				if (go) for (int i = 0; i < bag.Length; i++) if (!StatusBuilder.Empty(bag[i]) && Explosives.Contains(bag[i].type)) { a.LastExplosiveTick = Main.GameUpdateCount; Use(a, body, i, aim, "explosive"); return; }
			}
		}

		private static bool Wants(Agent a, string key, bool fight, bool boss) { string s = Str(a, key); return s == "fight" && fight || (s == "boss" || s == "fight") && boss || s == "always"; }
		private static string Str(Agent a, string k) => a.Tactics.TryGetValue(k, out var s) ? s?.Trim().ToLowerInvariant() : null;
		private static int Int(Agent a, string k, int d) => a.Tactics.TryGetValue(k, out var s) && int.TryParse(s, out int v) ? v : d;

		private static void Use(Agent a, IAgentBody body, int slot, Vector2? aim, string why)
		{
			string name = body.Bag[slot].Name;
			AgentActionResult r;
			try { r = body.UseItem(slot, aim); } catch (Exception e) { r = AgentActionResult.Fail(e.Message); }
			AgentRunRecorder.Tactic(a, why, name, r);
		}
	}
}
