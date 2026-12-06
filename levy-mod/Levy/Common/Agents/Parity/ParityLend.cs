using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Link;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// LEND BRIDGE (G2, G3). Vanilla runs a number of world systems over Main.player[0..254] only: natural spawns, "is a player near this enemy" (despawn), town NPC move-in, invasion triggers, the King Slime and
	/// Dungeon Guardian gates, the Wall of Flesh placement. A body is an NPC, so none of them sees it. For the length of ONE such vanilla call the live agent bodies' dummy Players stand in free Main.player slots
	/// (253 downward, never 254 / 255 which Levy's targeting uses), with the bag, dyes, banks, max life, biome flags and spawn-rate buffs of the body, and are taken out again in a finally. No vanilla code is copied:
	/// the call runs unchanged and simply finds one more player.
	/// <list type="bullet">
	/// <item>NPC.SpawnNPC (NPC.cs, "for (int k = 0; k &lt; 255; k++) if (Main.player[k].active ...)": rates, caps, zones, spawn pools, NPCLoader.EditSpawnRate / SpawnChance read the dummy). A body within <see cref="DedupePx"/> of a real player or of an earlier body is left out, so the commander's own spawns are not doubled.</item>
	/// <item>NPC.CheckActive (the "player within activeRange" test that keeps an enemy alive and counts Player.nearbyActiveNPCs / townNPCs): an enemy spawned beside a body does not despawn for lack of a player.</item>
	/// <item>Main.UpdateTime (Main.cs: UpdateTime_SpawnTownNPCs, UpdateTime_StartNight / StartDay, the Deerclops SpawnOnPlayer loop, NPC.SpawnAllowed_*), Main.CanStartInvasion / StartInvasion (ConsumedLifeCrystals &gt;= 5),
	/// Main.AnyPlayerReadyToFightKingSlime, NPC.SpawnAllowed_Demolitionist / ArmsDealer / DyeTrader / Nurse / Merchant (inventory, max life), NPC.SpawnWOF (placement away from players, boss spawn source).</item>
	/// </list>
	/// Inert unless agent mode is on and an agent body is alive; zero work otherwise (one static bool read per hooked call).
	/// </summary>
	public sealed class ParityLendSystem : ModSystem
	{
		public override void Load()
		{
			On_NPC.SpawnNPC += ParityLend.SpawnNPC;
			On_NPC.CheckActive += ParityLend.CheckActive;
			On_Main.UpdateTime += ParityLend.UpdateTime;
			On_Main.CanStartInvasion += ParityLend.CanStartInvasion;
			On_Main.StartInvasion += ParityLend.StartInvasion;
			On_Main.AnyPlayerReadyToFightKingSlime += ParityLend.KingSlime;
			On_NPC.SpawnAllowed_Demolitionist += ParityLend.Demolitionist;
			On_NPC.SpawnAllowed_ArmsDealer += ParityLend.ArmsDealer;
			On_NPC.SpawnAllowed_DyeTrader += ParityLend.DyeTrader;
			On_NPC.SpawnAllowed_Nurse += ParityLend.Nurse;
			On_NPC.SpawnAllowed_Merchant += ParityLend.Merchant;
			On_NPC.SpawnWOF += ParityLend.SpawnWOF;
			On_NPC.AnyoneNearCultists += ParityLend.NearCultists;
			On_NPC.TargetClosest_WOF += ParityWall.TargetClosestWof;
		}

		public override void Unload()
		{
			On_NPC.SpawnNPC -= ParityLend.SpawnNPC;
			On_NPC.CheckActive -= ParityLend.CheckActive;
			On_Main.UpdateTime -= ParityLend.UpdateTime;
			On_Main.CanStartInvasion -= ParityLend.CanStartInvasion;
			On_Main.StartInvasion -= ParityLend.StartInvasion;
			On_Main.AnyPlayerReadyToFightKingSlime -= ParityLend.KingSlime;
			On_NPC.SpawnAllowed_Demolitionist -= ParityLend.Demolitionist;
			On_NPC.SpawnAllowed_ArmsDealer -= ParityLend.ArmsDealer;
			On_NPC.SpawnAllowed_DyeTrader -= ParityLend.DyeTrader;
			On_NPC.SpawnAllowed_Nurse -= ParityLend.Nurse;
			On_NPC.SpawnAllowed_Merchant -= ParityLend.Merchant;
			On_NPC.SpawnWOF -= ParityLend.SpawnWOF;
			On_NPC.AnyoneNearCultists -= ParityLend.NearCultists;
			On_NPC.TargetClosest_WOF -= ParityWall.TargetClosestWof;
			AgentParity.Reset(); ParityBiomes.Reset(); ParityLend.EndAll();
		}

		public override void OnWorldLoad() { AgentParity.Reset(); ParityLend.EndAll(); ParityWall.Reset(); }
		public override void OnWorldUnload() { ParityLend.EndAll(); AgentParity.Reset(); }
		public override void PostUpdateNPCs() { if (AgentMode.On) ParityWall.Tick(); }
	}

	public static class ParityLend
	{
		/// <summary>Bodies this close (px, centre to centre) to a real player or to a body already lent for the spawn pass are left out of it: they share that player's spawn area.</summary>
		public const float DedupePx = 2000f;
		private const float NearActivePx = 5000f;
		private const int FirstSlot = 253;
		private struct Sv
		{
			public SoldierNPC S; public int Slot; public Player Prev;
			public Item[] Inv, Dye, MiscDye, B1, B2, B3, B4; public int Sel, LifeMax, Who; public bool Full;
		}
		private static readonly Sv[] _sv = new Sv[64];
		private static int _n, _depth;
		private static readonly bool[] _lent = new bool[256];
		/// <summary>Lab counters: lends by kind.</summary>
		public static long SpawnLends, ActiveLends, TimeLends, OtherLends, SpawnBodies;
		/// <summary>Lab: when set, the time spent in the lends themselves (setting dummies in and out of Main.player, not the vanilla call between) is added to <see cref="LendMs"/>.</summary>
		public static bool Timing; public static double LendMs;
		private static long Now() => Timing ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
		private static void Add(long t0) { if (Timing) LendMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }

		public static bool IsLentSlot(int i) => i >= 0 && i < 256 && _lent[i];
		public static bool Lending => _n > 0;

		/// <summary>Puts the live agent bodies in free player slots. <paramref name="full"/> lends the body's bag, dyes and banks as well (the world checks that read inventories). <paramref name="dedupe"/>: the spawn pass's rule.</summary>
		public static int Begin(bool full, bool dedupe)
		{
			if (_n > 0) return 0;
			// the dummies stand in Main.player slots that have no client behind them; the dedicated server's network thread clears such a slot and runs every mod's PlayerDisconnect on it (observed in co-op:
			// an exception there ended the server). The lend holds the network thread's gate for its whole length, as a soldier's owner frame does; no gate in time, no lend this call.
			bool gated = global::Levy.Common.Owner.NetThreadGuard.Needed;
			if (gated && !global::Levy.Common.Owner.NetThreadGuard.TryEnter()) return 0;
			var bodies = AgentParity.Bodies; int slot = FirstSlot;
			for (int i = 0; i < bodies.Count && _n < _sv.Length; i++)
			{
				SoldierNPC s = bodies[i]; Player d = s.Dummy;
				if (dedupe)
				{
					Vector2 at = s.NPC.Center; bool shared = AgentParity.RealPlayerNear(at, DedupePx);
					for (int k = 0; k < _n && !shared; k++) if (Vector2.DistanceSquared(_sv[k].S.NPC.Center, at) < DedupePx * DedupePx) shared = true;
					if (shared) continue;
				}
				while (slot > 0 && (Main.player[slot].active || _lent[slot])) slot--;
				if (slot <= 0) break;
				ref Sv v = ref _sv[_n++];
				v.S = s; v.Slot = slot; v.Prev = Main.player[slot]; v.Who = d.whoAmI; v.Full = full;
				v.Inv = d.inventory; v.Dye = d.dye; v.MiscDye = d.miscDyes; v.B1 = d.bank.item; v.B2 = d.bank2.item; v.B3 = d.bank3.item; v.B4 = d.bank4.item; v.Sel = d.selectedItem; v.LifeMax = d.statLifeMax;
				if (full) s.SyncDummyTransform(); else { d.position = s.NPC.position; d.velocity = s.NPC.velocity; } // the per-NPC CheckActive lend only needs where the body is
				d.whoAmI = slot; d.active = true; d.dead = false; d.ghost = false;
				if (full) Fill(s, d);
				SpawnFlags(s, d);
				Main.player[slot] = d; _lent[slot] = true;
				slot--;
			}
			if (_n > 0) { _depth++; _gated = gated; }
			else if (gated) global::Levy.Common.Owner.NetThreadGuard.Exit();
			return _n;
		}

		public static void End()
		{
			if (_n == 0) return;
			for (int i = 0; i < _n; i++)
			{
				ref Sv v = ref _sv[i]; Player d = v.S.Dummy;
				if (!d.active) Clobbered++; // the network thread cleared a lent slot (only possible without the gate)
				Main.player[v.Slot] = v.Prev ?? new Player(); _lent[v.Slot] = false;
				d.whoAmI = v.Who == v.Slot ? SoldierNPC.DummySlot : v.Who;
				if (v.Full) { d.inventory = v.Inv; d.dye = v.Dye; d.miscDyes = v.MiscDye; d.bank.item = v.B1; d.bank2.item = v.B2; d.bank3.item = v.B3; d.bank4.item = v.B4; d.selectedItem = v.Sel; d.statLifeMax = v.LifeMax; }
				v.S = null; v.Prev = null; v.Inv = v.Dye = v.MiscDye = v.B1 = v.B2 = v.B3 = v.B4 = null;
			}
			_n = 0; _depth = 0;
			if (_gated) { _gated = false; global::Levy.Common.Owner.NetThreadGuard.Exit(); }
		}

		/// <summary>True while a lend holds the network thread's gate. Lab counter: lent dummies the network thread had cleared by the end of the lend.</summary>
		private static bool _gated; public static long Clobbered;

		/// <summary>Safety net (world unload, an exception inside a lent call): nothing stays in Main.player.</summary>
		internal static void EndAll() { try { End(); } catch (Exception) { } Array.Clear(_lent, 0, _lent.Length); _n = 0; _depth = 0; }

		/// <summary>The body's bag as a player's inventory for the call: what the town NPC and invasion checks read (items, coins, max life).</summary>
		private static void Fill(SoldierNPC s, Player d)
		{
			var inv = s.Record?.Agent; var r = s.Record;
			if (inv != null)
			{
				d.inventory = inv.Inventory; d.dye = inv.Dyes; d.miscDyes = inv.MiscDyes;
				d.bank.item = inv.Bank; d.bank2.item = inv.Bank2; d.bank3.item = inv.Bank3; d.bank4.item = inv.Bank4;
				d.selectedItem = 0;
			}
			if (r != null) d.statLifeMax = Math.Min(500, 100 + 20 * Math.Min(15, r.LifeCrystals)) + 5 * Math.Min(20, r.LifeFruit);
		}

		/// <summary>The spawn-rate effects of buffs, as vanilla's Player.UpdateBuffs sets them for a player (the dummy's stat pass drops vanilla buffs and maps only a few): Battle (enemySpawns), Calm (calmed).
		/// Mod buffs (Calamity's Zerg, Chaos Candle...) are the mod's own ModBuff.Update on the dummy, which the stat pass already ran.</summary>
		private static void SpawnFlags(SoldierNPC s, Player d)
		{
			d.enemySpawns = s.NPC.HasBuff(BuffID.Battle);
			d.calmed = s.NPC.HasBuff(BuffID.Calm);
			// a mod's buff on the body (Calamity's Zerg, Chaos Candle...): the body's buffs live on its NPC, the dummy's stat pass drops the vanilla ones and never receives these, so run the mod buff's own Update on the dummy
			// for this one call: it sets the mod's flag (Calamity().zerg), which the mod's EditSpawnRate reads. The dummy's next stat pass resets the flag.
			var nb = s.NPC.buffType;
			for (int i = 0; i < nb.Length; i++)
			{
				int t = nb[i];
				if (t < BuffID.Count || s.NPC.buffTime[i] <= 0) continue;
				ModBuff mb = BuffLoader.GetBuff(t);
				if (mb == null) continue;
				int idx = d.FindBuffIndex(t); if (idx < 0) idx = i; // the dummy's own slot for this buff when BodyBuffs has loaded it there (a ModBuff.Update that deletes or times its buff reads the index it is given)
				try { mb.Update(d, ref idx); } catch (Exception) { }
			}
		}

		private static void ResetCounts()
		{
			var b = AgentParity.Bodies;
			for (int i = 0; i < b.Count; i++) { Player d = b[i].Dummy; d.nearbyActiveNPCs = 0f; d.townNPCs = 0f; }
		}

		// ---------------------------------------------------------------- detours
		public static void SpawnNPC(On_NPC.orig_SpawnNPC orig)
		{
			if (!AgentMode.On || !AgentParity.Active || _n > 0) { orig(); return; }
			if (AgentLinkLab.On) { orig(); return; } // the [AgentLink] protocol lab runs scripted agents in a fixed scene: no natural spawns around its bodies (they freeze the lab's world with hp_low pauses mid-test); every other bridge stays on
			long t0 = Now(); int n = Begin(true, true); Add(t0); SpawnLends++; SpawnBodies += n;
			try { orig(); }
			finally { long t1 = Now(); End(); ResetCounts(); Add(t1); } // vanilla zeroes every player's counters right after the spawn pass; the dummies' are zeroed at the same point
		}

		public static void CheckActive(On_NPC.orig_CheckActive orig, NPC self)
		{
			if (!AgentMode.On || _n > 0 || !AgentParity.Active) { orig(self); return; }
			// vanilla's active range is under 3300 px: an NPC with no body within 5000 px is kept or despawned by the real players alone, so it is not worth a lend
			bool near = false; var bs = AgentParity.Bodies; Vector2 c = self.Center;
			for (int i = 0; i < bs.Count; i++) if (Vector2.DistanceSquared(bs[i].NPC.Center, c) < NearActivePx * NearActivePx) { near = true; break; }
			if (!near) { orig(self); return; }
			long t0 = Now(); Begin(false, false); Add(t0); ActiveLends++;
			try { orig(self); } finally { long t1 = Now(); End(); Add(t1); }
		}

		public static void UpdateTime(On_Main.orig_UpdateTime orig)
		{
			if (!AgentMode.On || _n > 0 || !AgentParity.Active) { orig(); return; }
			long t0 = Now(); Begin(true, false); Add(t0); TimeLends++;
			try { orig(); } finally { long t1 = Now(); End(); Add(t1); }
		}

		private static T Lent<T>(Func<T> f)
		{
			if (!AgentMode.On || _n > 0 || !AgentParity.Active) return f();
			Begin(true, false); OtherLends++;
			try { return f(); } finally { End(); }
		}

		public static bool CanStartInvasion(On_Main.orig_CanStartInvasion orig, int type, bool ignoreDelay) => Lent(() => orig(type, ignoreDelay));
		public static void StartInvasion(On_Main.orig_StartInvasion orig, int type) => Lent(() => { orig(type); return 0; });
		public static bool KingSlime(On_Main.orig_AnyPlayerReadyToFightKingSlime orig) => Lent(() => orig());
		public static bool Demolitionist(On_NPC.orig_SpawnAllowed_Demolitionist orig) => Lent(() => orig());
		public static bool ArmsDealer(On_NPC.orig_SpawnAllowed_ArmsDealer orig) => Lent(() => orig());
		public static bool DyeTrader(On_NPC.orig_SpawnAllowed_DyeTrader orig) => Lent(() => orig());
		public static bool Nurse(On_NPC.orig_SpawnAllowed_Nurse orig) => Lent(() => orig());
		/// <summary>The Lunatic Cultist ritual's "is any player within a screen of the cultist" (NPC.AnyoneNearCultists) reads Main.player[0..254]; a body near the cultist now counts.</summary>
		public static bool NearCultists(On_NPC.orig_AnyoneNearCultists orig) => Lent(() => orig());
		public static bool Merchant(On_NPC.orig_SpawnAllowed_Merchant orig) => Lent(() => orig());
		public static void SpawnWOF(On_NPC.orig_SpawnWOF orig, Vector2 pos) => Lent(() => { orig(pos); return 0; });
	}
}
