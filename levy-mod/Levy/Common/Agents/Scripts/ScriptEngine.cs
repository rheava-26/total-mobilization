using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ID;
using Levy.Common.Agents.Link;
using Levy.Common.Agents.Perception;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// Stop conditions of a goal script, from the run_script "stop" object:
	///   items {"Copper Ore": 10} (any item count reached), time_s, hp_below_pct, inventory_full, enemy_seen (true or a list of names), boss, night, day, event, stuck (default on).
	/// </summary>
	public sealed class StopConditions
	{
		public Dictionary<string, int> Items = new(StringComparer.OrdinalIgnoreCase);
		public double TimeS; public int HpBelowPct; public bool InventoryFull, Boss, Night, Day, Event, Stuck = true, AnyEnemy;
		public HashSet<string> Enemies = new(StringComparer.OrdinalIgnoreCase);

		public static StopConditions From(JObject o)
		{
			var s = new StopConditions(); if (o == null) return s;
			if (o["items"] is JObject it) foreach (var p in it.Properties()) s.Items[p.Name] = (int)p.Value;
			s.TimeS = (double?)o["time_s"] ?? 0; s.HpBelowPct = (int?)o["hp_below_pct"] ?? 0;
			s.InventoryFull = (bool?)o["inventory_full"] ?? false; s.Boss = (bool?)o["boss"] ?? false; s.Night = (bool?)o["night"] ?? false; s.Day = (bool?)o["day"] ?? false; s.Event = (bool?)o["event"] ?? false;
			s.Stuck = (bool?)o["stuck"] ?? true;
			var e = o["enemy_seen"];
			if (e is JArray ea) foreach (var x in ea) s.Enemies.Add((string)x); else if (e != null && e.Type == JTokenType.Boolean) s.AnyEnemy = (bool)e; else if (e != null && e.Type == JTokenType.String) s.Enemies.Add((string)e);
			return s;
		}

		/// <summary>The reason to stop now, or null.</summary>
		public string Check(ScriptRun r)
		{
			var a = r.A; var body = a.Body; var n = a.Npc;
			foreach (var kv in Items) { int have = ScriptRun.Count(body, kv.Key); if (have >= kv.Value) return $"have {have} {kv.Key} (goal {kv.Value})"; }
			if (TimeS > 0 && (Main.GameUpdateCount - r.Started) / 60.0 >= TimeS) return $"time limit {TimeS:0} s reached";
			if (HpBelowPct > 0 && n != null && n.life * 100 < HpBelowPct * n.lifeMax) return $"HP {n.life}/{n.lifeMax} below {HpBelowPct}%";
			if (InventoryFull && body?.Bag != null && body.Bag.All(i => !StatusBuilder.Empty(i))) return "inventory full";
			if (Night && !Main.dayTime && r.StartedDay) return "night fell";
			if (Day && Main.dayTime && !r.StartedDay) return "day broke";
			if (Event && (Main.bloodMoon || Main.eclipse || Main.invasionType != 0 || Main.pumpkinMoon || Main.snowMoon)) return "an event started";
			if (Boss) for (int i = 0; i < Main.maxNPCs; i++) if (Main.npc[i].active && Main.npc[i].boss) return Main.npc[i].TypeName + " appeared";
			if ((AnyEnemy || Enemies.Count > 0) && a.View != null)
				foreach (var b in a.View.Beings) if (b.Visible && (b.Kind == "enemy" || b.Kind == "boss") && (AnyEnemy || Enemies.Contains(b.Name))) return b.Name + " seen";
			return null;
		}
	}

	/// <summary>
	/// A running goal script: a state machine stepped once per world tick through the agent's body (<see cref="IAgentBody"/>). It never fights:
	/// while Levy's combat AI is fighting (the levy has a target close by, or something hostile is within <see cref="FightTiles"/>) the script is SUSPENDED,
	/// any body action it started is cancelled, and it resumes when the fight is over. It reports progress as events every few minutes and when it stops.
	/// </summary>
	public abstract class ScriptRun
	{
		public const int FightTiles = 14, StuckTicks = 60 * 40;
		public Agent A; public string Name; public JObject Args; public StopConditions Stop;
		public uint Started, LastReport, LastProgressTick, FightTicks; public bool StartedDay, Suspended, Finished;
		public string Status = "running", Note = "";
		private Vector2 _anchor; private int _bagSig;
		public int Actions, ActionsFailed;

		public JObject Describe() => new JObject { ["name"] = Name, ["status"] = Suspended ? "suspended (fighting)" : Status, ["running_s"] = (int)((Main.GameUpdateCount - Started) / 60), ["progress"] = Progress(), ["note"] = Note, ["args"] = Args };

		public virtual void Begin() { }
		/// <summary>One step (body idle or busy); return a non-null reason to finish successfully.</summary>
		public abstract string Step(IAgentBody body);
		public abstract string Progress();
		public virtual void OnDeath() { Note = "died; resumes after respawn"; }

		/// <summary>Records forward progress (resets the stuck clock).</summary>
		protected void Progressed() => LastProgressTick = Main.GameUpdateCount;

		/// <summary>Issues a body action; refusals count toward stuck. True when accepted.</summary>
		protected bool Do(string what, Func<AgentActionResult> act)
		{
			AgentActionResult r;
			try { r = act(); } catch (Exception e) { r = AgentActionResult.Fail(e.GetType().Name + ": " + e.Message); }
			Actions++;
			if (r == null || !r.Ok) { ActionsFailed++; Note = what + " refused: " + (r?.Reason ?? "null"); return false; }
			Note = what; return true;
		}

		public static int Count(IAgentBody body, string itemName)
		{
			if (body?.Bag == null) return 0;
			int n = 0; foreach (var i in body.Bag) if (!StatusBuilder.Empty(i) && string.Equals(i.Name, itemName, StringComparison.OrdinalIgnoreCase)) n += i.stack;
			return n;
		}

		internal void Tick()
		{
			var body = A.Body;
			if (body == null) { Finish("stuck", "this agent has no body (agent mode body not attached)"); return; }
			var rec = A.Record;
			if (rec != null && rec.Dead) { Suspended = true; return; }
			// fights belong to Levy's AI
			if (InFight())
			{
				if (!Suspended) { Suspended = true; if (body.IsBusy) body.Cancel(); }
				FightTicks++; LastProgressTick = Main.GameUpdateCount; return;
			}
			if (Suspended) { Suspended = false; Progressed(); }
			if (Main.GameUpdateCount % 10 == 0)
			{
				string why = Stop.Check(this);
				if (why != null) { Finish("done", "stop condition: " + why); return; }
			}
			// progress = moving, the bag changing, or a script milestone
			var p = body.Position;
			if (Vector2.Distance(p, _anchor) > 3 * 16) { _anchor = p; Progressed(); }
			int sig = BagSig(body); if (sig != _bagSig) { _bagSig = sig; Progressed(); }
			string done = Step(body);
			if (done != null) { Finish("done", done); return; }
			if (Stop.Stuck && Main.GameUpdateCount - LastProgressTick > StuckTicks) { if (body.IsBusy) body.Cancel(); Finish("stuck", $"no progress for {StuckTicks / 60} s" + (Note != "" ? "; last: " + Note : "")); return; }
			double every = AgentMode.ReportEveryMin * 3600;
			if (every > 0 && Main.GameUpdateCount - LastReport >= every) { LastReport = Main.GameUpdateCount; AgentRegistry.Emit(A, "script_progress", $"{Name}: {Progress()}", Describe()); }
		}

		private static int BagSig(IAgentBody b)
		{
			int h = 17; var bag = b.Bag; if (bag == null) return 0;
			foreach (var i in bag) if (!StatusBuilder.Empty(i)) h = h * 31 + i.type * 7 + i.stack;
			return h;
		}

		public bool InFight()
		{
			var s = A.Soldier; var n = A.Npc; if (n == null) return false;
			if (s != null && s.TargetIndex >= 0 && s.TargetIndex < Main.maxNPCs)
			{
				var t = Main.npc[s.TargetIndex];
				if (t.active && !t.friendly && t.Distance(n.Center) < FightTiles * 16 * 2) return true;
			}
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				var t = Main.npc[i];
				if (t.active && !t.friendly && !t.townNPC && t.lifeMax > 5 && t.damage > 0 && !t.dontTakeDamage && t.Distance(n.Center) < FightTiles * 16) return true;
			}
			return false;
		}

		public void Finish(string status, string why)
		{
			if (Finished) return;
			Finished = true; Status = status;
			var d = Describe(); d["reason"] = why;
			AgentRegistry.Emit(A, status == "done" ? "script_done" : status == "stuck" ? "script_stuck" : "script_" + status, $"{Name} {status}: {why}. {Progress()}", d);
		}
	}

	public static class ScriptEngine
	{
		public static readonly string[] Names = { "explore", "mine_until", "gather", "go_to", "return_home", "guard", "build_room", "build", "farm", "stance" };

		public static void Tick(Agent a)
		{
			var r = a.Script; if (r == null) return;
			if (r.Finished) { a.Script = null; return; }
			r.Tick();
			if (r.Finished) a.Script = null;
		}

		/// <summary>Starts a script (replacing any running one, which is cancelled). Throws ArgumentException for a bad name or args.</summary>
		public static ScriptRun Start(Agent a, string name, JObject args, JObject stop)
		{
			ScriptRun r = name switch
			{
				"explore" => new ExploreScript(),
				"mine_until" => new MineUntilScript(),
				"gather" => new GatherScript(),
				"go_to" => new GoToScript(),
				"return_home" => new GoToScript { Home = true },
				"guard" => new GuardScript(),
				"build_room" => new BuildScript { DefaultTemplate = "room" },
				"build" => new BuildScript(),
				"farm" => new FarmScript(),
				"stance" => new StanceScript(),
				_ => throw new ArgumentException("unknown script '" + name + "'; built-ins: " + string.Join(", ", Names)),
			};
			if (a.Script != null && !a.Script.Finished) { try { a.Body?.Cancel(); } catch (Exception) { } a.Script.Finish("cancelled", "replaced by " + name); }
			r.A = a; r.Name = name; r.Args = args ?? new JObject(); r.Stop = StopConditions.From(stop);
			r.Started = r.LastReport = r.LastProgressTick = Main.GameUpdateCount; r.StartedDay = Main.dayTime;
			r.Begin();
			a.Script = r;
			return r;
		}

		public static bool Cancel(Agent a, string why)
		{
			var r = a.Script; if (r == null) return false;
			try { if (a.Body != null && a.Body.IsBusy) a.Body.Cancel(); } catch (Exception) { }
			r.Finish("cancelled", why); a.Script = null; return true;
		}
	}
}
