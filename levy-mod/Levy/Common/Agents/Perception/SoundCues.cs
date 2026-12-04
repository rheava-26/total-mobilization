using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Levy.Common.Agents.Perception
{
	/// <summary>
	/// Sound cues as text: what a player would HEAR from an enemy that is near (within ~60 tiles) but not on screen or in the dark.
	/// A dedicated server plays no audio (the sound calls return early on a server), so the cue is derived from what makes the noise in the game:
	/// a worm digging through blocks, a flyer's wings, a zombie's groan, a boss's roar, the Voodoo Demon. Direction and distance are rounded the way an ear would place them.
	/// </summary>
	public static class SoundCues
	{
		public static string Of(NPC n)
		{
			if (n.boss) return "a boss roaring";
			switch (n.type)
			{
				case NPCID.VoodooDemon: return "a Voodoo Demon's wings and chanting";
				case NPCID.Demon: return "demonic wings";
				case NPCID.FireImp: return "an imp's fire crackling";
				case NPCID.Hellbat: case NPCID.CaveBat: case NPCID.JungleBat: case NPCID.IceBat: case NPCID.GiantBat: return "bat wings fluttering";
				case NPCID.Harpy: return "a harpy's shriek";
				case NPCID.Zombie: case NPCID.BaldZombie: case NPCID.PincushionZombie: case NPCID.SlimedZombie: case NPCID.SwampZombie: case NPCID.TwiggyZombie: case NPCID.FemaleZombie: case NPCID.ZombieEskimo: case NPCID.BloodZombie:
					return "zombies groaning";
				case NPCID.DemonEye: case NPCID.WanderingEye: return "a demon eye's squelch";
				case NPCID.Nymph: case NPCID.LostGirl: return "a girl crying for help";
				case NPCID.Mimic: return "a chest rattling";
			}
			if (n.aiStyle == NPCAIStyleID.Worm || IsWormPart(n))
			{
				if (n.realLife >= 0 && n.realLife != n.whoAmI) return null; // the head only
				return InBlocks(n) ? "something big digging through the ground (a worm)" : "a worm thrashing";
			}
			if (n.aiStyle == NPCAIStyleID.Slime) return "slime squelching";
			if (n.aiStyle == NPCAIStyleID.Fighter) return n.type == NPCID.Skeleton || n.type == NPCID.UndeadMiner || n.type == NPCID.ArmoredSkeleton ? "bones rattling" : "footsteps";
			if (n.noGravity) return "wings or something flying";
			return "something moving";
		}

		private static bool IsWormPart(NPC n) => n.type == NPCID.GiantWormHead || n.type == NPCID.DevourerHead || n.type == NPCID.DiggerHead || n.type == NPCID.BoneSerpentHead || n.type == NPCID.TombCrawlerHead;

		private static bool InBlocks(NPC n)
		{
			int x = (int)(n.Center.X / 16f), y = (int)(n.Center.Y / 16f);
			if (x < 1 || y < 1 || x >= Main.maxTilesX - 1 || y >= Main.maxTilesY - 1) return false;
			Tile t = Main.tile[x, y]; return t.HasTile && Main.tileSolid[t.TileType];
		}

		/// <summary>8-way direction from <paramref name="from"/> to <paramref name="to"/> (screen y grows downward), e.g. "NE".</summary>
		public static string Dir(Vector2 from, Vector2 to)
		{
			Vector2 d = to - from;
			if (d.LengthSquared() < 16f * 16f * 2.25f) return "here";
			double ang = Math.Atan2(-d.Y, d.X) * 180 / Math.PI; // 0 = E, 90 = N
			string[] names = { "E", "NE", "N", "NW", "W", "SW", "S", "SE" };
			int k = (int)Math.Round(((ang + 360) % 360) / 45.0) % 8;
			return names[k];
		}
	}
}
