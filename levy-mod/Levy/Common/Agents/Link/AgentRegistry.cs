using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Movement;
using Levy.Common.Agents.Perception;
using Levy.Common.Agents.Scripts;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Link
{
	/// <summary>One event an agent can wake on. Kinds: hit, hp_low, fight_losing, breath_low, death, respawn, rejoined, enemy_seen, boss_seen, script_progress, script_done, script_stuck,
	/// chest_found, crystal_found, chat, nightfall, daybreak, event_start, event_end, report, paused, resumed; the companion kinds (<see cref="AgentInteresting.Kinds"/>, <see cref="AgentPeople.Kinds"/>) and check_in (always wakes).</summary>
	public sealed class AgentEvent
	{
		public long Seq; public uint Tick; public string Kind; public string Text; public JObject Data;
		/// <summary>True when this event froze the world (freeze-frame run option): the world waits until the agent calls resume (or acts).</summary>
		public bool Paused;
		public JObject ToJson()
		{
			var o = new JObject { ["seq"] = Seq, ["tick"] = Tick, ["kind"] = Kind, ["text"] = Text };
			if (Paused) o["world_paused"] = true;
			if (Data != null) o["data"] = Data;
			return o;
		}
	}

	/// <summary>An LLM agent bound to one levy body. Owned by the registry; touched by the main thread (detection, scripts, perception) and the HTTP threads (event queue only).</summary>
	public sealed class Agent
	{
		public string Id, Name, Token; public int LevyId;
		public readonly ConcurrentQueue<AgentEvent> Inbox = new();
		public readonly SemaphoreSlim Signal = new(0, int.MaxValue);
		/// <summary>Event kinds this agent wakes on (null = every kind).</summary>
		public HashSet<string> WakeOn;
		public int ChatCursor;
		public readonly Dictionary<string, string> Tactics = new() { ["stance"] = "normal", ["retreat_hp"] = "25" };
		public readonly ExploredMap Explored = new();
		/// <summary>The chests this agent has looked into and what it saw there (chest index to memo); the chests tool lists them.</summary>
		public readonly Dictionary<int, ChestMemo> ChestMemos = new();
		public ScriptRun Script;
		/// <summary>What the last script (or queue) that ended reported, so script_status can still say how it ended and which queue steps did not run.</summary>
		public JObject LastScript, LastScriptFull;
		/// <summary>Latest perception (from the shared scan), null until the first scan.</summary>
		public AgentView View;
		// detection state (main thread)
		public int LastLife = -1, LastWho = -1; public bool WasDead; public uint LastHitTick; public bool HpLowFired;
		public readonly Dictionary<int, uint> SeenNpcs = new();
		public readonly HashSet<int> BossesAnnounced = new();
		public uint LastStatusTick; public string LastBiome;
		public long EventsSent;
		/// <summary>A pausing event is waiting for this agent's answer.</summary>
		public bool HoldingWorld;
		// tactics runner state (main thread)
		public uint ReportEveryTicks, LastReportTick;
		public bool Fleeing; public int FightRulesUsed; public uint LastExplosiveTick;
		/// <summary>Set by /admin/stop_agent: the operator stopped this agent; every further tool call is refused.</summary>
		public volatile bool Stopped;
		/// <summary>The agent-level default leash (set_bounds); a script's or a call's own bounds are laid over it.</summary>
		public Bounds Bounds; public Bounds CallBounds; public uint CallBoundsTick; private Bounds _defBound, _defBoundOf;
		/// <summary>Lab switch: LEVY_BOUNDSFRESH=0 keeps an earlier call's leash and anchor over the next action.</summary>
		internal static readonly bool BoundsFreshOn = Environment.GetEnvironmentVariable("LEVY_BOUNDSFRESH") != "0";
		/// <summary>A new body action starts: an earlier call's bounds are over, and the default leash is anchored anew.</summary>
		internal void NewActionBounds()
		{
			if (!BoundsFreshOn) return;
			if (CallBounds != null && CallBoundsTick != Main.GameUpdateCount) { CallBounds = null; SwitchHits.Hit("BOUNDSFRESH"); }
			_defBound = null;
		}
		/// <summary>Named wake timers (the timer tool).</summary>
		public readonly List<AgentTimer> Timers = new();
		/// <summary>Mission control's read-outs (written where they happen, never per tick): the notable events (deaths, stuck scripts, finds; lock it to read), the last say line, the last acting tool call, and the wall time of the last call of any kind.</summary>
		public readonly List<AgentEvent> Recent = new();
		public string LastSay, LastTool, LastToolArgs; public uint LastSayTick, LastToolTick; public DateTime LastCallUtc;
		/// <summary>The bounds in force for a body action started now: the running script's, else the one given on the call, else the default (anchored where the next action starts).</summary>
		public Bounds ActiveBounds
		{
			get
			{
				if (Script != null && !Script.Finished && Script.Bnd != null) return Script.Bnd;
				if (CallBounds != null) { if (Body?.IsBusy == true || Main.GameUpdateCount - CallBoundsTick < 2) return CallBounds; CallBounds = null; }
				if (Bounds == null || Bounds.Empty) return null;
				if (_defBound == null || Body?.IsBusy != true || (BoundsFreshOn && _defBoundOf != Bounds)) { _defBound = Bounds.Bind(this); _defBoundOf = Bounds; }
				return _defBound;
			}
		}

		public SoldierRecord Record => RosterSystem.Instance?.Regulars.FirstOrDefault(r => r.Id == LevyId);
		public IAgentBody Body => AgentBodies.Get(LevyId);
		public NPC Npc { get { var r = Record; return r != null && r.HasBody && r.BodyIndex >= 0 && r.BodyIndex < Main.maxNPCs && Main.npc[r.BodyIndex].active ? Main.npc[r.BodyIndex] : null; } }
		public SoldierNPC Soldier => Npc?.ModNPC as SoldierNPC;
		/// <summary>World position of the body: the body interface's, else the levy NPC's centre.</summary>
		public Vector2? Position { get { var b = Body; if (b != null) return b.Position; var n = Npc; return n?.Center; } }
	}

	public static class AgentRegistry
	{
		public static readonly List<Agent> Agents = new();
		private static long _seq;
		private static readonly object Lock = new();

		public static Agent ByToken(string token)
		{
			if (string.IsNullOrEmpty(token)) return null;
			lock (Lock) foreach (var a in Agents) if (FixedEq(a.Token, token)) return a;
			return null;
		}
		public static Agent ById(string id) { lock (Lock) return Agents.FirstOrDefault(a => a.Id == id); }
		public static Agent ByLevy(int levyId) { lock (Lock) return Agents.FirstOrDefault(a => a.LevyId == levyId); }
		public static List<Agent> Snapshot() { lock (Lock) return Agents.ToList(); }

		public static Agent Add(string id, string name, int levyId, string token = null)
		{
			lock (Lock)
			{
				if (Agents.Any(a => a.Id == id)) throw new InvalidOperationException("agent id taken: " + id);
				var a = new Agent { Id = id, Name = name, LevyId = levyId, Token = string.IsNullOrEmpty(token) ? AgentMode.NewToken() : token };
				Agents.Add(a);
				return a;
			}
		}
		public static void Clear() { lock (Lock) Agents.Clear(); }

		/// <summary>Constant-time token compare.</summary>
		private static bool FixedEq(string a, string b)
		{
			if (a == null || b == null || a.Length != b.Length) return false;
			int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i];
			return d == 0;
		}

		/// <summary>Kinds that wake an agent whatever its wake rules say: the question it is asked, and the end of a body action it started by hand (the answer it is waiting for).</summary>
		public static bool AlwaysWakes(string kind) => kind == "check_in" || kind == "timer" || kind == "action_done" || kind == "action_failed";

		/// <summary>Queues an event for one agent (any thread). A kind in <see cref="AgentMode.PauseOn"/> freezes the world until the agent answers.</summary>
		public static AgentEvent Emit(Agent a, string kind, string text, JObject data = null)
		{
			if (a == null) return null;
			var e = new AgentEvent { Seq = Interlocked.Increment(ref _seq), Tick = Main.GameUpdateCount, Kind = kind, Text = text, Data = data };
			if (AgentMode.PausesOn(kind) && (kind != "nightfall" || AgentWorldDriver.OnSurface(a)) && (a.WakeOn == null || a.WakeOn.Contains(kind)))
			{
				e.Paused = true; a.HoldingWorld = true;
				AgentWorldDriver.Pause("event " + kind + " for " + a.Id, timed: true);
			}
			a.Inbox.Enqueue(e); a.EventsSent++;
			AgentMission.NoteEvent(a, e);
			if (a.WakeOn == null || a.WakeOn.Contains(kind) || e.Paused || AlwaysWakes(kind)) a.Signal.Release();
			AgentRunRecorder.Event(a, e);
			return e;
		}

		/// <summary>Long-poll: returns queued events (oldest first), waiting up to <paramref name="timeoutMs"/> for the first wake-worthy one. Runs on an HTTP thread.</summary>
		public static async Task<List<AgentEvent>> WaitAsync(Agent a, int timeoutMs, HashSet<string> kinds)
		{
			var outList = new List<AgentEvent>();
			var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
			while (true)
			{
				bool wake = false;
				while (a.Inbox.TryDequeue(out var e))
				{
					outList.Add(e);
					if (kinds == null || kinds.Contains(e.Kind) || e.Paused || AlwaysWakes(e.Kind)) wake = true;
				}
				if (wake || (outList.Count > 0 && kinds == null)) return outList;
				int left = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
				if (left <= 0) return outList;
				await a.Signal.WaitAsync(Math.Min(left, 1000));
			}
		}
	}
}
