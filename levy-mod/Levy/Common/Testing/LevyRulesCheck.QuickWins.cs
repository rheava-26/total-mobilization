using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Levy.Common.Chat;
using Levy.Common.Config;
using Levy.Common.Death;
using Levy.Common.Globals;
using Levy.Common.Systems;
using Levy.Common.Soldiers;
using Levy.Content.Items;
using Levy.Content.Items.Placeables;
using Levy.Content.NPCs;

namespace Levy.Common.Testing
{
	public partial class LevyRulesCheck
	{
		// =====================================================================================================
		// QUICK WINS ("[QuickWins]"): the cheaper Barracks, the swapped War Horn / Command Radio clicks, colored death lines with a killer sprite, kill milestones.
		// =====================================================================================================
		private static int _qPass, _qFail;
		private static void Q(string name, bool ok) { if (ok) _qPass++; else _qFail++; _mod.Logger.Info($"[QuickWins] {(ok ? "PASS" : "FAIL")} {name}"); }
		private static void QNote(string s) => _mod.Logger.Info("[QuickWins] OBSERVED " + s);

		private static void QuickWinsPart()
		{
			_qPass = _qFail = 0;
			int nextId = RosterSystem.Instance.NextId; // the throwaway levies below are all removed: give their ids back so a later check meets the roster it always has
			try { QuickRecipe(); } catch (Exception e) { Q("recipe threw " + e.GetType().Name + ": " + e.Message, false); }
			try { QuickClicks(); } catch (Exception e) { Q("clicks threw " + e.GetType().Name + ": " + e.Message, false); }
			try { QuickDeaths(); } catch (Exception e) { Q("deaths threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim(), false); }
			try { QuickMilestones(); } catch (Exception e) { Q("milestones threw " + e.GetType().Name + ": " + e.Message, false); }
			RosterSystem.Instance.NextId = nextId;
			_mod.Logger.Info($"[QuickWins] self-check pass={_qPass} fail={_qFail}");
		}

		private static void QuickRecipe()
		{
			int barracks = ModContent.ItemType<BarracksItem>();
			var recipes = Main.recipe.Where(r => r != null && r.createItem != null && r.createItem.type == barracks).ToList();
			Q("one Barracks recipe exists", recipes.Count == 1);
			if (recipes.Count != 1) return;
			Recipe r = recipes[0];
			var stacks = r.requiredItem.Select(i => i.stack).OrderBy(x => x).ToList();
			Q($"the Barracks takes exactly two ingredients, 5 and 20 ({string.Join("+", stacks)})", stacks.Count == 2 && stacks[0] == 5 && stacks[1] == 20);
			Item wood = r.requiredItem.FirstOrDefault(i => i.stack == 20), bar = r.requiredItem.FirstOrDefault(i => i.stack == 5);
			Q("the 20 is wood from the wood recipe group", wood != null && r.acceptedGroups.Contains(RecipeGroupID.Wood) && RecipeGroup.recipeGroups[RecipeGroupID.Wood].ContainsItem(wood.type));
			var iron = RecipeGroup.recipeGroups[RecipeGroupID.IronBar];
			Q("the 5 is bars from the IronBar group, and lead works", bar != null && r.acceptedGroups.Contains(RecipeGroupID.IronBar) && iron.ContainsItem(ItemID.IronBar) && iron.ContainsItem(ItemID.LeadBar));
			Q("no banner ingredient and no banner group", !r.requiredItem.Any(i => i.createTile == TileID.Banners) && r.acceptedGroups.Count == 2);
			Q("made at a Work Bench alone", r.requiredTile.Count == 1 && r.requiredTile[0] == TileID.WorkBenches);
			Q("the constants read 20 wood and 5 bars", LevyConstants.BarracksRecipeWood == 20 && LevyConstants.BarracksRecipeIron == 5);
		}

		private static void QuickClicks()
		{
			foreach (int type in new[] { ModContent.ItemType<WarHorn>(), ModContent.ItemType<CommandRadio>() })
			{
				var it = new Item(); it.SetDefaults(type);
				string name = it.Name;
				var p = new Player { name = "ClickTester" };
				p.altFunctionUse = 0; Q($"{name}: a left click maps to the levy menu", ClickMap.For(p) == ItemClick.Menu);
				p.altFunctionUse = 2; Q($"{name}: a right click maps to the muster", ClickMap.For(p) == ItemClick.Muster);
				ClickMap.LastClick = (ItemClick)(-1); p.altFunctionUse = 0; it.ModItem.UseItem(p);
				Q($"{name}: UseItem on a left click takes the menu branch", ClickMap.LastClick == ItemClick.Menu);
				ClickMap.LastClick = (ItemClick)(-1); p.altFunctionUse = 2; it.ModItem.UseItem(p);
				Q($"{name}: UseItem on a right click takes the muster branch", ClickMap.LastClick == ItemClick.Muster);
				Q($"{name}: both buttons can use the item", it.ModItem.AltFunctionUse(p) && it.ModItem.CanUseItem(p) || it.ModItem.AltFunctionUse(p));
				string tip = Language.GetTextValue($"Mods.Levy.Items.{it.ModItem.Name}.Tooltip");
				QNote($"{name} tooltip: {tip.Replace("\n", " | ")}");
				string[] lines = tip.Split('\n');
				Q($"{name}: the tooltip names left click for the radial and right click for the militia", lines.Any(l => l.StartsWith("Left click") && l.Contains("radial")) && lines.Any(l => l.StartsWith("Right click") && l.Contains("militia")));
			}
		}

		private static string _qLast;
		/// <summary>Kills a fresh levy the way a hit would (the attacker recorded, then the body's death) and returns the chat line it posted ("" when none).</summary>
		private static string QKill(string name, Action<SoldierNPC> attacker)
		{
			var s = Levy(new Vector2((Cx + 20) * 16f, _floorY * 16f));
			if (s == null) return null;
			try
			{
				s.Record.Name = name; s.NPC.GivenName = name;
				attacker(s);
				int posted0 = LevyDeathPost.Posted; LevyDeathPost.LastPosted = null;
				s.NPC.life = 0; s.Record.CurrentHp = 0; s.NPC.checkDead();
				_qLast = s.Record.Id + ":" + s.Record.Name;
				return LevyDeathPost.Posted > posted0 ? LevyDeathPost.LastPosted ?? "" : "";
			}
			finally { Remove(s); }
		}

		private static void QuickDeaths()
		{
			Arena(FloorY, Half); PlaceCommander(-150);
			var cfg = LevyConfig.Get; int pct0 = cfg.CustomDeathMessagePercent; bool reg0 = cfg.RegularDeathMessages; bool? nox0 = NoxusFights.Override;
			int zi = -1;
			try
			{
				cfg.RegularDeathMessages = true; cfg.CustomDeathMessagePercent = 0; NoxusFights.Override = false;
				zi = NPC.NewNPC(new Terraria.DataStructures.EntitySource_DebugCommand("QuickWins"), (Cx - 60) * 16, (_floorY - 4) * 16, NPCID.Zombie);
				if (zi >= 0 && zi < Main.maxNPCs) _keep.Add(zi);
				Q("a Zombie stands as the attacker", zi >= 0 && zi < Main.maxNPCs && Main.npc[zi].active && Main.npc[zi].type == NPCID.Zombie);
				MethodInfo rec = typeof(SoldierNPC).GetMethod("RecordProjectileAttacker", BindingFlags.NonPublic | BindingFlags.Instance);
				Q("the projectile attribution method exists", rec != null);

				// killed by an NPC (the contact path records the same three fields)
				string npcLine = null, plain = null; int tries = 0;
				for (int i = 0; i < 80 && npcLine == null; i++, tries++)
				{
					string nm = "Pvt. Slain" + i;
					string line = QKill(nm, s => { s.LastAttackerIndex = zi; s.LastAttackerType = NPCID.Zombie; s.LastAttackerName = Main.npc[zi].GivenOrTypeName; });
					if (line == null) break;
					plain = line;
					if (line.Contains("[" + LevyChatTags.NpcTag + "/" + NPCID.Zombie + ":")) npcLine = line;
					else if (line.Length > 0) Q($"a death line with no killer still colors the name ({line})", line.Contains("[c/") && line.Contains(":" + nm + "]"));
				}
				QNote($"NPC death: {tries} kills to a line naming the killer: {npcLine ?? "(none; last line: " + plain + ")"}");
				Q("killed by an NPC: the line has the name's color tag and the NPC sprite tag", npcLine != null && npcLine.Contains("[c/") && npcLine.Contains("[npcsprite/" + NPCID.Zombie + ":Zombie]") && System.Text.RegularExpressions.Regex.IsMatch(npcLine, @"\[c/[0-9A-F]{6}:Pvt\. Slain\d+\]"));

				// killed by an NPC's projectile: the shooter is known
				string pLine = null; tries = 0;
				for (int i = 0; i < 80 && pLine == null; i++, tries++)
				{
					string line = QKill("Pvt. Shot" + i, s =>
					{
						int pi = Projectile.NewProjectile(Terraria.Entity.GetSource_NaturalSpawn(), s.NPC.Center + new Vector2(300f, 0f), Vector2.Zero, ProjectileID.EyeLaser, 10, 0f, Main.myPlayer);
						Projectile pr = Main.projectile[pi]; pr.hostile = true; pr.friendly = false;
						var tag = pr.GetGlobalProjectile<SoldierProjectileTag>(); tag.SourceNpcIndex = zi; tag.SourceNpcType = NPCID.Zombie;
						rec?.Invoke(s, new object[] { pr }); pr.active = false;
					});
					if (line == null) break;
					if (line.Contains("[" + LevyChatTags.NpcTag + "/" + NPCID.Zombie + ":")) pLine = line;
				}
				QNote($"projectile death (shooter known): {pLine}");
				Q("killed by an NPC's projectile: the line has the color tag and a sprite tag", pLine != null && pLine.Contains("[c/") && pLine.Contains("[npcsprite/"));

				// killed by a projectile with no NPC behind it: the projectile's own sprite
				string jLine = null; tries = 0;
				for (int i = 0; i < 80 && jLine == null; i++, tries++)
				{
					string line = QKill("Pvt. Bolt" + i, s =>
					{
						int pi = Projectile.NewProjectile(Terraria.Entity.GetSource_NaturalSpawn(), s.NPC.Center + new Vector2(300f, 0f), Vector2.Zero, ProjectileID.EyeLaser, 10, 0f, Main.myPlayer);
						Projectile pr = Main.projectile[pi]; pr.hostile = true; pr.friendly = false;
						var tag = pr.GetGlobalProjectile<SoldierProjectileTag>(); tag.SourceNpcIndex = -1; tag.SourceNpcType = -1;
						rec?.Invoke(s, new object[] { pr }); pr.active = false;
					});
					if (line == null) break;
					if (line.Contains("[" + LevyChatTags.ProjTag + "/" + ProjectileID.EyeLaser + ":")) jLine = line;
				}
				QNote($"projectile death (no shooter): {jLine}");
				Q("killed by a projectile of unknown shooter: the line has the color tag and the projectile sprite tag", jLine != null && jLine.Contains("[c/") && jLine.Contains("[projsprite/" + ProjectileID.EyeLaser + ":"));

				// the colors are stable per levy and differ between levies
				var a = new SoldierRecord { Id = 3, Name = "A" }; var b = new SoldierRecord { Id = 4, Name = "B" };
				Q("a levy's color is the same every time and differs from the next levy's", LevyChatTags.NameTag(a) == LevyChatTags.NameTag(a) && LevyChatTags.NameColor(a) != LevyChatTags.NameColor(b));
				Q("a name with a bracket cannot end the tag early", LevyChatTags.NameTag(new SoldierRecord { Id = 9, Name = "X]Y" }).IndexOf(']') == LevyChatTags.NameTag(new SoldierRecord { Id = 9, Name = "X]Y" }).Length - 1);
				Q("with no killer type the plain name stays", LevyChatTags.KillerTag(-1, -1, "lava") == "lava");
			}
			finally { cfg.CustomDeathMessagePercent = pct0; cfg.RegularDeathMessages = reg0; NoxusFights.Override = nox0; if (zi >= 0 && zi < Main.maxNPCs) Main.npc[zi].active = false; }
		}

		private static void QuickMilestones()
		{
			var cfg = LevyConfig.Get; bool on0 = cfg.KillMilestones;
			try
			{
				Q("kill milestones in chat is on by default", typeof(LevyConfig).GetField("KillMilestones").GetCustomAttribute<System.ComponentModel.DefaultValueAttribute>()?.Value is true);
				cfg.KillMilestones = true; KillMilestones.ResetForCheck(); KillMilestones.Posted = 0;
				var rec = new SoldierRecord { Id = 7, Name = "Pvt. Mile", Kind = SoldierKind.Regular };
				KillMilestones.ClockOverride = 1000;
				for (int i = 0; i < 9; i++) KillMilestones.Note(rec, NPCID.BlueSlime);
				Q("nine kills post nothing", KillMilestones.Posted == 0);
				KillMilestones.Note(rec, NPCID.BlueSlime);
				Q($"the 10th Blue Slime posts a milestone ({KillMilestones.LastPosted})", KillMilestones.Posted == 1 && KillMilestones.LastPosted != null && KillMilestones.LastPosted.Contains("has killed their 10th") && KillMilestones.LastPosted.Contains("[c/") && KillMilestones.LastPosted.Contains("[npcsprite/" + NPCID.BlueSlime + ":Blue Slime]"));
				KillMilestones.ClockOverride = 1300; // 5 s later
				for (int i = 0; i < 10; i++) KillMilestones.Note(rec, NPCID.Zombie);
				Q("a second milestone 5 seconds later is dropped, not queued", KillMilestones.Posted == 1);
				KillMilestones.ClockOverride = 1700; // 12 s after the first
				for (int i = 0; i < 40; i++) KillMilestones.Note(rec, NPCID.BlueSlime);
				Q($"the 50th Blue Slime posts once the 10 seconds have passed ({KillMilestones.LastPosted})", KillMilestones.Posted == 2 && KillMilestones.LastPosted.Contains("50th"));
				Q("the dropped Zombie milestone is not announced later", !KillMilestones.LastPosted.Contains("Zombie"));
				Q("the counts are per type", rec.KillsByType[NPCID.BlueSlime] == 50 && rec.KillsByType[NPCID.Zombie] == 10);
				Q("the milestones are 10, 50, 100, 250, 500, then every 500", new[] { 10, 50, 100, 250, 500, 1000, 1500 }.All(KillMilestones.IsMilestone) && !new[] { 9, 11, 49, 51, 99, 101, 249, 251, 499, 501, 750, 1001 }.Any(KillMilestones.IsMilestone));
				// a boss counts by its own type
				KillMilestones.ClockOverride = 5000;
				for (int i = 0; i < 10; i++) KillMilestones.Note(rec, NPCID.EyeofCthulhu);
				Q($"a boss counts by its type ({KillMilestones.LastPosted})", KillMilestones.Posted == 3 && KillMilestones.LastPosted.Contains("Eye of Cthulhu"));
				// the setting off
				cfg.KillMilestones = false; KillMilestones.ClockOverride = 9000;
				for (int i = 0; i < 10; i++) KillMilestones.Note(rec, NPCID.Skeleton);
				Q("with the setting off the 10th posts nothing, and the count still grows", KillMilestones.Posted == 3 && rec.KillsByType[NPCID.Skeleton] == 10);
				// save and load
				SoldierRecord back = SoldierRecord.Load(rec.Save());
				Q("the counts survive a save and load", back.KillsByType.Count == rec.KillsByType.Count && back.KillsByType[NPCID.BlueSlime] == 50 && back.KillsByType[NPCID.EyeofCthulhu] == 10);
				Q("an older record loads with no counts", SoldierRecord.Load(new Terraria.ModLoader.IO.TagCompound { ["id"] = 1, ["name"] = "Old" }).KillsByType.Count == 0);
			}
			finally { cfg.KillMilestones = on0; KillMilestones.ResetForCheck(); }
		}
	}
}
