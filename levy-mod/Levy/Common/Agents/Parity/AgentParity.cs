using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Levy.Common.Agents.Body;
using Levy.Common.Agents.Link;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Targeting;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Parity
{
	/// <summary>
	/// PARITY LAYER: the game treats an agent body as a player for the systems vanilla and Calamity only run for Main.player[].
	/// One rule for every bridge in this folder: gated by <see cref="AgentMode.On"/> (the single agent-mode switch), inert (no per-tick work) with agent mode off, and a bridge never changes a normal levy.
	/// Bridges: <see cref="ParityBiomes"/> (Player.UpdateBiomes + SceneMetrics), <see cref="ParityLend"/> (NPC.SpawnNPC, NPC.CheckActive, Main.UpdateTime and the world checks that loop Main.player),
	/// <see cref="ParityWall"/> (Calamity WallOfFleshAI + vanilla Player.WOFTongue / NPC.TargetClosest_WOF / NPC.SpawnWOF), <see cref="ParityTargeting"/> (the first-kill rule and Player.aggro).
	/// This class is the shared part: which bodies are live agent bodies right now, and each one's parity state.
	/// </summary>
	public static class AgentParity
	{
		private static readonly List<SoldierNPC> _bodies = new(8);
		private static uint _stamp = uint.MaxValue;
		private static readonly Dictionary<int, ParityState> _state = new();

		/// <summary>The live agent bodies this tick (alive, with a dummy), rebuilt at most once per game tick. Empty with agent mode off.</summary>
		public static List<SoldierNPC> Bodies { get { Refresh(); return _bodies; } }

		/// <summary>True when agent mode is on and at least one agent body is alive. The first thing every bridge asks.</summary>
		public static bool Active
		{
			get
			{
				if (!AgentMode.On || Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient) return false;
				Refresh();
				return _bodies.Count > 0;
			}
		}

		private static void Refresh()
		{
			if (_stamp == Main.GameUpdateCount) return;
			_stamp = Main.GameUpdateCount;
			_bodies.Clear();
			if (!AgentMode.On) return;
			var roster = RosterSystem.Instance; if (roster == null) return;
			foreach (var r in roster.Regulars)
			{
				if (!r.AgentMode || !r.HasBody) continue;
				if (Main.npc[r.BodyIndex].ModNPC is SoldierNPC s && s.IsAlive && s.Dummy != null) _bodies.Add(s);
			}
		}

		/// <summary>Called from SoldierNPC.SyncDummyTransform in place of the commander mirror: an agent body's dummy gets its own biome flags and the Wall's Horrified / tongued flags. False: not an agent body, the caller mirrors the commander.</summary>
		public static bool SyncDummy(SoldierNPC s)
		{
			if (!ParityBiomes.Own(s)) return false;
			ParityWall.Mark(s);
			return true;
		}

		/// <summary>Forget the cached body list (a lab that builds or removes bodies inside one tick).</summary>
		public static void Invalidate() => _stamp = uint.MaxValue;

		/// <summary>This soldier is an agent body right now (agent mode on and its record flagged).</summary>
		public static bool IsAgent(SoldierNPC s) => s != null && s.Record != null && AgentSwitch.On(s.Record);
		public static bool IsAgent(ITargetBody b) => b is SoldierNPC s && IsAgent(s);
		public static bool IsAgent(NPC n) => n != null && n.active && n.ModNPC is SoldierNPC s && IsAgent(s);

		/// <summary>The parity state of an agent body (made on first use).</summary>
		public static ParityState StateOf(SoldierNPC s)
		{
			int id = s.Record.Id;
			if (!_state.TryGetValue(id, out var st)) { st = new ParityState(id); _state[id] = st; }
			return st;
		}

		internal static void Reset() { _state.Clear(); _bodies.Clear(); _stamp = uint.MaxValue; }

		/// <summary>True when the commander or any real player stands within <paramref name="px"/> (centre to centre) of the point. Lent stand-ins never count.</summary>
		public static bool RealPlayerNear(Vector2 at, float px)
		{
			float r2 = px * px;
			for (int i = 0; i < Main.maxPlayers; i++)
			{
				Player p = Main.player[i];
				if (p == null || !p.active || p.dead || p.ghost || ParityLend.IsLentSlot(i)) continue;
				if (Vector2.DistanceSquared(p.Center, at) < r2) return true;
			}
			return false;
		}
	}

	/// <summary>What the parity layer remembers about one agent body between ticks.</summary>
	public sealed class ParityState
	{
		public readonly int LevyId;
		public ParityState(int id) { LevyId = id; }
		/// <summary>Tick of the last biome scan (uint.MaxValue: never) and where it was taken.</summary>
		public uint BiomeStamp = uint.MaxValue;
		public Vector2 BiomeAt;
		/// <summary>Wall of Flesh: Horrified (Player.gross) and tongued (Player.tongued) as vanilla's WOFTongue sets them for a player.</summary>
		public bool Gross, Tongued;
		public int GrossTicks, TonguedTicks;
		/// <summary>Fractional life taken by the Expert tongue drain (Player.UpdateLifeRegen: tongued in Expert is lifeRegen -100, 50 life a second, no regeneration).</summary>
		public float TongueDrain;
		/// <summary>Counters a lab reads.</summary>
		public long Scans, Lends;
	}
}
