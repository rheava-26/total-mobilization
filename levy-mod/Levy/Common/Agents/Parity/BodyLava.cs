using System;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.DataStructures;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// BODY LAVA AND FIRE (G5): a body gets what a player gets from Obsidian Skin, the Lava Charm, Obsidian Skull / Shield / Rose, Molten Charm, Lava Waders and Terraspark Boots.
	/// Mirrors <c>Player.lavaImmune</c> (Obsidian Skin, Lava Waders), <c>Player.lavaMax</c> / <c>Player.lavaTime</c> (Lava Charm 7 s, Molten Charm 5 s: free frames in lava, refilled out of it), <c>Player.fireWalk</c> (Hellstone and Meteorite
	/// do not burn: Collision.HurtTiles reads it on the dummy, which SoldierNPC.TileHazards already passes) and <c>Player.lavaRose</c>. The flags come off the dummy after the real equip and buff passes (<see cref="BodyBuffs.Capture"/>), so no
	/// item is listed here. Lava damage itself is the NPC's own: a body with protection this tick has <c>NPC.lavaImmune</c> (and Burning immunity) set from ProvisionsBody, the same seam Lava Shot uses.
	/// <para/>Calamity's Searing Lava (CalamityPlayerMiscEffects: <c>else if (ZoneCalamity &amp;&amp; !flameLickedShell) AddBuff(SearingLava)</c> while <c>lavaWet</c>): protection from lava does not cancel it; only the Flame-Licked Shell does.
	/// The Crags flag comes from the dummy's own biome (the world side's BiomeMirror); <see cref="ForceCrags"/> is the lab's.
	/// </summary>
	public static class BodyLava
	{
		/// <summary>Lab: -1 follow the dummy's biome flag, 0 off, 1 on.</summary>
		public static int ForceCrags = -1;
		public static long SearingApplied;

		private static bool _init; private static Type _cpT; private static ModPlayer _cpBase; private static FieldInfo _shell; private static PropertyInfo _crags; private static MethodInfo _get; private static int _searing = -1;
		private static void Init()
		{
			if (_init) return; _init = true;
			try
			{
				if (!ModLoader.TryGetMod("CalamityMod", out Mod cal) || cal.Code == null) return;
				_cpT = cal.Code.GetType("CalamityMod.CalPlayer.CalamityPlayer"); if (_cpT == null) return;
				_cpBase = ModContent.GetContent<ModPlayer>().FirstOrDefault(m => m.GetType() == _cpT);
				_shell = _cpT.GetField("flameLickedShell"); _crags = _cpT.GetProperty("ZoneCalamity");
				_get = typeof(Player).GetMethods().First(m => m.Name == "GetModPlayer" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1).MakeGenericMethod(_cpT);
				if (ModContent.TryFind("CalamityMod/SearingLava", out ModBuff b)) _searing = b.Type;
			}
			catch (Exception) { _searing = -1; }
		}

		/// <summary>True when this body's dummy stands in the Brimstone Crags and has no Flame-Licked Shell (Calamity's Searing Lava rule).</summary>
		public static bool SearingApplies(SoldierNPC s)
		{
			Init(); if (_searing < 0 || _cpBase == null) return false;
			try
			{
				object cp = _get.Invoke(s.Dummy, new object[] { _cpBase });
				bool crags = ForceCrags >= 0 ? ForceCrags == 1 : (bool)_crags.GetValue(cp);
				return crags && !(bool)_shell.GetValue(cp);
			}
			catch (Exception) { return false; }
		}

		/// <summary>What the route planner and the walker may do with lava for this body (TileNav.LavaAllow): int.MaxValue for permanent immunity (Obsidian Skin and the rest that set lavaImmune), a ford width in tiles for a
		/// Lava Charm (its frames at the swim's pace of about 0.6 px a tick), 0 (lava is a wall) for a body without either. Read at every stat pass.</summary>
		public static int AllowFor(SoldierNPC s)
		{
			var st = s.Par; if (st == null || !s.ParityOn) return 0;
			if (st.LavaImmune) return int.MaxValue;
			if (st.LavaMax >= 120) return Math.Max(1, (int)(st.LavaMax * 0.6f / 16f));
			return 0;
		}

		/// <summary>True while the body is protected from lava this tick (decided once a tick by <see cref="Tick"/>).</summary>
		public static bool Protected(SoldierNPC s) => s.Par != null && s.Par.LavaProtectNow;

		/// <summary>Once a tick after the NPCs update, for an agent body: lava time, the Searing Lava rule.</summary>
		internal static void Tick(SoldierNPC s)
		{
			BodyParityState st = s.Par; if (st == null || s.Dummy == null) return;
			NPC n = s.NPC; bool wet = n.lavaWet;
			if (!wet)
			{
				if (st.LavaTime < st.LavaMax) st.LavaTime++;       // Calamity's own refill rule reads the same: out of lava the free frames come back one a tick
				st.LavaProtectNow = st.LavaImmune || st.LavaTime > 0; // Obsidian Skin and the like, or a charm with frames left: protected before it is wet, so the first frame in lava is already safe (frames are only spent while wet)
				return;
			}
			BodyParity.LavaTicks++;
			if (st.LavaImmune) st.LavaProtectNow = true;
			else if (st.LavaTime > 0) { st.LavaTime--; st.LavaProtectNow = true; }
			else st.LavaProtectNow = false;
			if (!st.LavaProtectNow && PlayerRules.PlayerLava && s.AgentBodyOn) s.AgentLavaHit(); // (agent) the player's lava hit (AGENTLAVA); the NPC's own strike is held off after the AI (Agent_LavaPostAI)
			if (SearingApplies(s)) { n.buffImmune[_searing] = false; n.AddBuff(_searing, 2); SearingApplied++; }
		}

		/// <summary>Counters the lab reads: player-rule lava hits on agent bodies and the life they took.</summary>
		public static long PlayerLavaHits, PlayerLavaDamage;
	}
}

namespace Levy.Content.NPCs
{
	public partial class SoldierNPC
	{
		/// <summary>
		/// (agent, AGENTLAVA) Runs after the AI, before the NPC's collision step: the NPC's own lava strike (NPC.Collision_LavaCollision: 50 every 30 ticks and a 20-tick window against everything) is held off for this
		/// tick by lavaImmune, which ProvisionsBody's PreAI sets back to the body's real protection before the AI reads it next tick. BodyLava.Tick then takes the player's hit.
		/// </summary>
		internal void Agent_LavaPostAI()
		{
			if (!global::Levy.Common.Agents.Parity.PlayerRules.PlayerLava || !AgentBodyOn || global::Levy.Common.Util.LevyUtil.IsClient) return;
			NPC.lavaImmune = true;
		}

		/// <summary>
		/// (agent, AGENTLAVA) Lava on the player's rules (Player.Update, the lava block): with no lava immunity and no Lava Charm frames left, and the lava cooldown (hurtCooldowns[4]) run out, the body is hurt for 80
		/// (200 in a remix world) through the player's hit sequence (defense, damage reduction, the mods' ModifyHurt), which starts only the lava cooldown (40 ticks, 80 with a Cross Necklace or Star Veil), and catches On Fire! for 420 ticks (630).
		/// The Obsidian Rose takes 45 and 210 ticks off, the Ash Wood set halves the hit and takes 210 ticks off, both together cancel the burn.
		/// </summary>
		internal void AgentLavaHit()
		{
			if (!IsAlive || global::Levy.Common.Util.LevyUtil.IsClient || Record == null) return;
			Player d = Dummy; if (d == null) return;
			int slot = global::Levy.Common.Util.HostileContact.EffectiveSlot(ImmunityCooldownID.Lava);
			if (slot >= 0 ? SlotImmune[slot] > 0 : ImmuneTime > 0) return;
			int dmg = Main.remixWorld ? 200 : 80, fire = Main.remixWorld ? 630 : 420;
			if (d.ashWoodBonus && d.lavaRose) return;
			if (d.ashWoodBonus) { if (Main.remixWorld) dmg = 145; dmg /= 2; fire -= 210; }
			if (d.lavaRose) { dmg -= 45; fire -= 210; }
			if (dmg > 0)
			{
				HitResult seq = PlayerSequence(null, null, dmg, 0, ImmunityCooldownID.Lava, PlayerDeathReason.ByOther(2));
				if (seq.Ran && seq.Dodged) AfterDodge();
				else
				{
					LastAttackerIndex = -1; LastAttackerType = -1; LastAttackerName = global::Levy.Common.Util.LevyUtil.T("Damage.KillerLava");
					int done;
					_contactStriking = true; PreResolved = seq.Ran; PendingContactScale = IncomingSetScale();
					try { done = NPC.SimpleStrikeNPC(seq.Ran ? seq.Damage : dmg, 0, false, 0f, null, false, 0f, true); }
					finally { _contactStriking = false; PendingContactScale = 1f; PreResolved = false; }
					global::Levy.Common.Agents.Parity.BodyLava.PlayerLavaHits++; global::Levy.Common.Agents.Parity.BodyLava.PlayerLavaDamage += done;
					global::Levy.Common.Agents.Parity.PlayerRules.Hit("AGENTLAVA");
					AfterHit(done, -1, slot);
					if (!IsAlive) return;
				}
			}
			if (fire > 0) { NPC.buffImmune[BuffID.OnFire] = d.buffImmune[BuffID.OnFire]; NPC.AddBuff(BuffID.OnFire, fire); }
		}
	}
}
