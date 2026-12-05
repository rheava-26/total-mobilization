using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Soldiers;

namespace Levy.Common.Chat
{
	/// <summary>Chat tags for levy death and kill lines: a levy's name in its own color, and a small sprite of the enemy or projectile that killed it.</summary>
	public static class LevyChatTags
	{
		public const string NpcTag = "npcsprite", ProjTag = "projsprite";

		/// <summary>A stable, readable color for a levy, from its id (golden-ratio hue steps, bright and a little soft so every one reads on the chat background).</summary>
		public static Color NameColor(SoldierRecord rec)
		{
			int id = rec?.Id ?? 0;
			float hue = (id * 0.61803399f) % 1f; if (hue < 0f) hue += 1f;
			return Main.hslToRgb(hue, 0.75f, 0.68f);
		}

		/// <summary>"[c/RRGGBB:Name]" for the levy; the name keeps its text but never a bracket that would end the tag early.</summary>
		public static string NameTag(SoldierRecord rec)
		{
			string name = Clean(rec?.Name);
			if (rec == null) return name;
			Color c = NameColor(rec);
			return "[c/" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2") + ":" + name + "]";
		}

		public static string Clean(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace('[', '(').Replace(']', ')').Replace(':', ' ');

		/// <summary>The killer as chat text: a sprite tag then the name, when the killer is an NPC type or (with no NPC known) a projectile type; the plain name otherwise.</summary>
		public static string KillerTag(int npcType, int projType, string name)
		{
			string n = Clean(name);
			if (string.IsNullOrWhiteSpace(n)) return n;
			if (npcType > 0 && npcType < NPCLoader.NPCCount) return "[" + NpcTag + "/" + npcType + ":" + n + "]";
			if (projType > 0 && projType < ProjectileLoader.ProjectileCount) return "[" + ProjTag + "/" + projType + ":" + n + "]";
			return n;
		}
	}
}
