using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Perception
{
	/// <summary>
	/// The squad's shared map. Every agent and every human player in the world is on one team, and a teammate's map shows what any of them has seen, the way a shared co-op map fills in.
	/// An agent's own sight goes in by the shared scan (<see cref="WorldScan"/>: the lit tiles of its screen, into its own map and <see cref="ExploredMap.Team"/>). A human's sight goes in here:
	/// once a second, the lit tiles of a player's screen (120 x 68 tiles around their character) by the same light estimate the agents see with, the player's own light counted when they hold a torch,
	/// wear a mining helmet or glow. The server cannot read a client's own map file, so a human's part is what they saw while in this world with agent mode on.
	/// Agents read the team map where a player reads their map: look (tiles seen by a teammate are drawn dim, like tiles seen before), look what=map and the minimap. Landmarks stay each agent's own.
	/// Ordinary Levy is untouched: nothing runs unless agent mode is on.
	/// </summary>
	public sealed class MapShare : ModSystem
	{
		/// <summary>Tiles any human player has seen (a part of <see cref="ExploredMap.Team"/>).</summary>
		public static readonly ExploredMap Humans = new();
		public const int EveryTicks = 60;
		public static long Passes, CellsFromHumans;

		/// <summary>Seen by the agent itself or by a teammate.</summary>
		public static bool Seen(Agent a, int x, int y) => a.Explored.Seen(x, y) || ExploredMap.Team.Seen(x, y);

		public override void PostUpdateEverything()
		{
			if (!AgentMode.On || Main.netMode == NetmodeID.MultiplayerClient) return;
			if (Main.GameUpdateCount % EveryTicks != 0) return;
			try { Pass(); } catch (Exception e) { AgentFault.Log("the shared map (a human player's sight)", e); }
		}

		/// <summary>One pass over the human players in the world (the lab calls it directly).</summary>
		public static int Pass()
		{
			int added = 0;
			foreach (var h in AgentWorldDriver.HumanSlots())
			{
				var p = Main.player[h.Slot];
				if (p == null || !p.active || p.dead) continue;
				var r = WorldScan.ScreenOf(p.Center);
				var carried = new List<Vector2>(); if (CarriesLight(p)) carried.Add(p.Center);
				var f = LightModel.Compute(r.X - WorldScan.LightPad, r.Y - WorldScan.LightPad, r.Width + 2 * WorldScan.LightPad, r.Height + 2 * WorldScan.LightPad, carried);
				int x0 = Math.Max(1, r.Left), x1 = Math.Min(Main.maxTilesX - 2, r.Right), y0 = Math.Max(1, r.Top), y1 = Math.Min(Main.maxTilesY - 2, r.Bottom);
				for (int y = y0; y < y1; y++)
					for (int x = x0; x < x1; x++)
					{
						if (!f.Lit(x, y)) continue;
						if (Humans.See(x, y)) CellsFromHumans++;
						if (ExploredMap.Team.See(x, y)) added++;
					}
			}
			Passes++;
			return added;
		}

		/// <summary>A player's own light, as vanilla gives it: a held torch or glowstick, a mining helmet, Shine, or a light pet.</summary>
		private static bool CarriesLight(Player p)
		{
			try
			{
				var held = p.HeldItem;
				if (held != null && !held.IsAir && (ItemID.Sets.Torches[held.type] || held.type == ItemID.Glowstick || held.type == ItemID.StickyGlowstick || held.type == ItemID.SpelunkerGlowstick)) return true;
				for (int i = 0; i < 3 && i < p.armor.Length; i++) if (p.armor[i].type == ItemID.MiningHelmet || p.armor[i].type == ItemID.UltrabrightHelmet) return true;
				for (int i = 0; i < p.buffType.Length; i++) { int t = p.buffType[i]; if (t <= 0 || p.buffTime[i] <= 0) continue; if (t == BuffID.Shine || (t < Main.lightPet.Length && Main.lightPet[t])) return true; }
			}
			catch (Exception) { }
			return false;
		}
	}
}
