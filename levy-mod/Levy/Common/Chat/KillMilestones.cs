using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Config;
using Levy.Common.Soldiers;
using Levy.Common.Util;

namespace Levy.Common.Chat
{
	/// <summary>Per-levy kill counts by enemy type and the chat line when one reaches 10, 50, 100, 250, 500 and every 500 after. One milestone line at most every 10 seconds across the army; the extras are dropped.</summary>
	public static class KillMilestones
	{
		public const int RateLimitTicks = 600;

		/// <summary>Self-check: null = the game clock, else the tick to pretend.</summary>
		public static uint? ClockOverride;
		/// <summary>Self-check read-back: the last milestone line posted and how many have been.</summary>
		public static string LastPosted; public static int Posted;
		private static uint _last; private static bool _any;

		private static uint Now => ClockOverride ?? Main.GameUpdateCount;

		public static bool IsMilestone(int n) => n == 10 || n == 50 || n == 100 || n == 250 || n == 500 || (n > 500 && n % 500 == 0);

		/// <summary>The levy killed one more of this NPC type. Server and single player.</summary>
		public static void Note(SoldierRecord rec, int npcType)
		{
			if (rec == null || npcType <= 0 || LevyUtil.IsClient) return;
			int n = rec.AddKill(npcType);
			if (!IsMilestone(n) || rec.Kind != SoldierKind.Regular) return;
			LevyConfig cfg = LevyConfig.Get;
			if (cfg != null && !cfg.KillMilestones) return;
			uint now = Now;
			if (_any && now >= _last && now - _last < (uint)RateLimitTicks) return; // dropped, not queued
			_any = true; _last = now;
			string enemy = LevyChatTags.KillerTag(npcType, -1, Lang.GetNPCNameValue(npcType));
			string line = LevyUtil.T("Roster.KillMilestone", LevyChatTags.NameTag(rec), n, enemy);
			LastPosted = line; Posted++;
			LevyUtil.Chat(line);
		}

		/// <summary>Self-check: forget the rate limit.</summary>
		public static void ResetForCheck() { _any = false; _last = 0; ClockOverride = null; LastPosted = null; }
	}
}
