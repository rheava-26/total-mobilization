using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// BODY CALAMITY (G14, G15): Calamity's per-player systems on an agent body, read and run on the body's dummy through reflection (Calamity is a soft dependency; nothing here loads it).
	/// Mirrors: <c>CalamityUtils.ShouldTriggerSummonPenalty(Player, Item)</c> (the summoner cross-class penalty reads <c>Player.HeldItem</c>, which on the dummy is inventory[selectedItem]: the weapon in the body's hand, or the
	/// tool or item an agent action has lent it), <c>TrinketofChi.UpdateAccessory</c> (a wearer that is not the local player gives the local player of its team the Chi Regen buff every 10 ticks; a body is not a player on the
	/// commander's team, so the same share is made here to the commander and to every other levy of the same commander), and the Rage / Adrenaline flags (<c>CalamityPlayer.zen, zerg</c> spawn flags read into <see cref="BodyPerks"/>).
	/// Rage and Adrenaline themselves build in Calamity's own PostUpdateMiscEffects and hurt hooks, which the gear frame runs on the dummy, and fire in SoldierNPC.TickCalamityMeters: this class only reads them for the lab and for the agent.
	/// </summary>
	public static class BodyCalamity
	{
		private static bool _init, _ok; private static Type _cpT; private static ModPlayer _cpBase; private static MethodInfo _get; private static MethodInfo _penalty;
		private static readonly Dictionary<string, MemberInfo> _members = new();
		private static int _chiRegen = -1;

		private static void Init()
		{
			if (_init) return; _init = true;
			try
			{
				if (!ModLoader.TryGetMod("CalamityMod", out Mod cal) || cal.Code == null) return;
				_cpT = cal.Code.GetType("CalamityMod.CalPlayer.CalamityPlayer"); if (_cpT == null) return;
				_cpBase = ModContent.GetContent<ModPlayer>().FirstOrDefault(m => m.GetType() == _cpT);
				_get = typeof(Player).GetMethods().First(m => m.Name == "GetModPlayer" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1).MakeGenericMethod(_cpT);
				Type util = cal.Code.GetType("CalamityMod.CalamityUtils");
				_penalty = util?.GetMethod("ShouldTriggerSummonPenalty", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
				if (ModContent.TryFind("CalamityMod/ChiRegenBuff", out ModBuff b)) _chiRegen = b.Type;
				_ok = _cpBase != null;
			}
			catch (Exception) { _ok = false; }
		}

		/// <summary>Calamity is loaded and its player class was found.</summary>
		public static bool Loaded { get { Init(); return _ok; } }

		private static object Cp(Player d) => _get.Invoke(d, new object[] { _cpBase });
		private static MemberInfo Member(string name)
		{
			if (_members.TryGetValue(name, out var m)) return m;
			m = (MemberInfo)_cpT.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? _cpT.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			_members[name] = m; return m;
		}

		/// <summary>The value of a field or property of the dummy's CalamityPlayer (null when Calamity is not loaded or the member does not exist).</summary>
		public static object Get(Player d, string name)
		{
			Init(); if (!_ok || d == null) return null;
			try { var m = Member(name); object cp = Cp(d); return m is FieldInfo f ? f.GetValue(cp) : (m as PropertyInfo)?.GetValue(cp); } catch (Exception) { return null; }
		}
		public static bool Flag(Player d, string name) => Get(d, name) is bool b && b;
		public static float Num(Player d, string name) => Get(d, name) is float f ? f : Get(d, name) is int i ? i : 0f;
		/// <summary>Sets a field of the dummy's CalamityPlayer (the lab's).</summary>
		public static bool Set(Player d, string name, object v)
		{
			Init(); if (!_ok || d == null) return false;
			try { var m = Member(name) as FieldInfo; if (m == null) return false; m.SetValue(Cp(d), v); return true; } catch (Exception) { return false; }
		}

		/// <summary>Calamity's Rage or Adrenaline is switched on for this player (Revengeance, Shattered Community, Draedon's Heart): the meters build in <c>CalamityPlayer.PostUpdateMiscEffects</c> and the hurt hooks, which only a per-tick gear frame runs.</summary>
		public static bool MetersLive(Player d) => Loaded && (Flag(d, "RageEnabled") || Flag(d, "AdrenalineEnabled"));

		/// <summary>G14: does Calamity's summoner cross-class penalty apply to this player holding <paramref name="held"/> (null when Calamity is not loaded)?</summary>
		public static bool? SummonPenalty(Player d, Item held)
		{
			Init(); if (!_ok || _penalty == null) return null;
			try { return (bool)_penalty.Invoke(null, new object[] { d, held }); } catch (Exception) { return null; }
		}

		/// <summary>True while the body's dummy wears a Trinket of Chi (set in the stat pass).</summary>
		internal static void Capture(SoldierNPC s, Player d, BodyParityState st)
		{
			if (!Loaded) { st.Chi = false; return; }
			st.Chi = Flag(d, "trinketOfChi");
		}

		public static long ChiShares;
		/// <summary>Once a tick per agent body: a Trinket of Chi shares its regeneration (TrinketofChi.UpdateAccessory) with the commander and with the commander's other levies, every 10 ticks, for 20 ticks.</summary>
		internal static void Tick(SoldierNPC s, BodyParityState st)
		{
			if (!st.Chi || _chiRegen < 0 || s.Record == null) return;
			if ((Main.GameUpdateCount + (uint)s.NPC.whoAmI) % 10 != 0) return;
			int cmd = s.Record.CommanderIndex;
			if (cmd >= 0 && cmd < Main.maxPlayers && Main.player[cmd].active && !Main.player[cmd].dead) { Main.player[cmd].AddBuff(_chiRegen, 20, true); ChiShares++; }
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.whoAmI == s.NPC.whoAmI || n.ModNPC is not SoldierNPC o || o.Record == null || o.Record.CommanderIndex != cmd) continue;
				n.AddBuff(_chiRegen, 20); ChiShares++;
			}
		}
	}
}
