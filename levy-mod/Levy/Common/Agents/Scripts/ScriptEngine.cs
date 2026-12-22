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
		/// <summary>The leash this run obeys (the agent default with the run's own "bounds" argument laid over it, anchored where the run began); null when there is none.</summary>
		public Bounds Bnd;
		/// <summary>False for a script that is told to go somewhere (go_to, return_home): its goal is checked at the start instead of the body's position every tick.</summary>
		public virtual bool Leashed => true;
		public uint Started, LastReport, LastProgressTick, FightTicks; public bool StartedDay, Suspended, Finished;
		/// <summary>How many times a fight has suspended this script (a script that started a body action reads it to tell a fight's cancel from a failure).</summary>
		public int Suspensions;
		/// <summary>Fights that cancelled the body's action under way (the queue and go_to send a step cancelled that way again; it is not the step's failure).</summary>
		public int FightCancels;
		private bool _suspCancelled, _pickupOnly;
		/// <summary>Lab switch: LEVY_FIGHTPICKUP=0 cancels the body's action the moment a seen hostile suspends the script, before the combat AI has taken one up (A/B).</summary>
		public static readonly bool FightPickupOn = Environment.GetEnvironmentVariable("LEVY_FIGHTPICKUP") != "0";
		/// <summary>The count a step's caller compares to tell a fight's cancel from the step's own failure.</summary>
		public int CancelMark => FightPickupOn ? FightCancels : Suspensions;
		public string Status = "running", Note = "", FinalReason = "";
		private Vector2 _anchor; private int _bagSig;
		public int Actions, ActionsFailed;
		/// <summary>Tiles the body really travelled while the script was running (not counting the time it was suspended for a fight), and the position it was last counted at.</summary>
		public double WalkedTiles; private Vector2 _lastP; private bool _haveP;
		public double ActiveS => Math.Max(0, (Main.GameUpdateCount - Started - FightTicks) / 60.0);
		public string FightText => FightTicks == 0 ? "" : $"; suspended for fights {FightTicks / 60.0:0} s of {(Main.GameUpdateCount - Started) / 60.0:0} s over {Suspensions} fight{(Suspensions == 1 ? "" : "s")}";

		/// <summary>The full report (a queue's every step outcome and the steps still to run); other scripts have nothing more to say.</summary>
		public virtual JObject DescribeFull() => Describe();
		public virtual JObject Describe() => new JObject { ["name"] = Name, ["status"] = Suspended ? "suspended (fighting)" : Status, ["running_s"] = (int)((Main.GameUpdateCount - Started) / 60), ["progress"] = Progress(), ["note"] = Note, ["args"] = Args, ["walked_tiles"] = (int)WalkedTiles, ["suspended_s"] = (int)(FightTicks / 60), ["fights"] = Suspensions, ["active_s"] = (int)ActiveS };

		public virtual void Begin() { }
		/// <summary>One step (body idle or busy); return a non-null reason to finish successfully.</summary>
		public abstract string Step(IAgentBody body);
		public abstract string Progress();
		/// <summary>A script never outlives the body that was running it: it ends at the death, and nothing resumes after the respawn.</summary>
		public virtual void OnDeath() => Died();
		private void Died()
		{
			if (Finished) return;
			try { if (A.Body != null && A.Body.IsBusy) A.Body.Cancel(); } catch (Exception) { }
			Finish("died", "the body died; the script ended and will not resume after the respawn. Look around, then start a script again");
		}

		/// <summary>Records forward progress (resets the stuck clock).</summary>
		protected void Progressed() => LastProgressTick = Main.GameUpdateCount;

		/// <summary>Issues a body action; refusals count toward stuck. True when accepted.</summary>
		protected bool Do(string what, Func<AgentActionResult> act)
		{
			AgentActionResult r;
			try { r = act(); } catch (Exception e) { r = AgentActionResult.Fail(Link.AgentHttpServer.Plain(e)); }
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
			if (rec != null && rec.Dead) { Died(); return; }
			RoadHits(); TravelStance(rec);
			// fights belong to Levy's AI (a travelling script walks on past them while the body is healthy: see Travelling)
			if (!Sheltered && InFight() && !TravelPasses())
			{
				// (agent) a body in the air finishes its jump or drop before the script lets go of it: a walk cancelled mid-jump over a chasm left the body falling where its speed carried it
				// (solo c3 1:14:57: a Giant Worm came on screen at the top of explore's jump at (3009,542), the walk was cancelled, and Ada fell 42 tiles at full HP; LEVY_SUSPENDLAND)
				if (!Suspended && body.IsBusy && SuspendLandOn && A.Soldier is global::Levy.Content.NPCs.SoldierNPC sn && !sn.AgentGrounded && !sn.NPC.wet) { if (_airHeld++ == 0) { AirDeferrals++; global::Levy.Common.Movement.SwitchHits.Hit("SUSPENDLAND"); } FightTicks++; LastProgressTick = Main.GameUpdateCount; return; }
				_airHeld = 0;
				// (agent) while the combat AI has not taken a hostile up (the pickup window, FIGHTREAL) the body's action goes on: a player does not stop walking because a monster came on screen.
				// It is cancelled when the combat AI holds a target (d1-d3: 368 of 598 suspensions never had a target, each cancelled the walk under way; a queue gives a step up after 6; LEVY_FIGHTPICKUP)
				bool cancel = !(FightPickupOn && _pickupOnly);
				if (!Suspended) { Suspended = true; Suspensions++; _suspCancelled = false; }
				if (cancel && !_suspCancelled) { _suspCancelled = true; if (body.IsBusy) { body.Cancel(); FightCancels++; } }
				else if (!cancel && !_suspCancelled && body.IsBusy) global::Levy.Common.Movement.SwitchHits.Hit("FIGHTPICKUP");
				FightTicks++; LastProgressTick = Main.GameUpdateCount; return;
			}
			_airHeld = 0;
			// (agent) after a fight a body still in the air lands before the script plans its next move: a move planned from mid-jump steered the body on over the drop (LEVY_SUSPENDLAND)
			if (Suspended && !body.IsBusy && SuspendLandOn && A.Soldier is global::Levy.Content.NPCs.SoldierNPC sl && !sl.AgentGrounded && !sl.NPC.wet) { LastProgressTick = Main.GameUpdateCount; return; }
			if (Suspended) { Suspended = false; Progressed(); }
			if (Main.GameUpdateCount % 10 == 0)
			{
				string why = Stop.Check(this);
				if (why != null) { Finish("done", "stop condition: " + why); return; }
				if (Bnd != null && !Bnd.Empty && Leashed)
				{
					var bf = body.FeetTile; string bv = Bnd.Violation(A, bf.X, bf.Y);
					if (bv != null) { if (body.IsBusy) body.Cancel(); Finish("bounds", $"stopped at your bounds: {bv}. Walk back inside (go_to), widen them with set_bounds or this script's bounds argument, or start the script again from here"); return; }
				}
			}
			// progress = moving, the bag changing, or a script milestone
			var p = body.Position;
			if (_haveP) { float dd = Vector2.Distance(p, _lastP) / 16f; if (dd < 12f) WalkedTiles += dd; }
			_lastP = p; _haveP = true;
			if (Vector2.Distance(p, _anchor) > 3 * 16) { _anchor = p; Progressed(); }
			int sig = BagSig(body); if (sig != _bagSig) { _bagSig = sig; Progressed(); }
			string done = Step(body);
			if (Finished) return;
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

		/// <summary>A fight the body can know about: the hostile is on the agent's screen (lit and in line of sight), or it is close enough to be touching it. A monster behind rock the body cannot see does not stop a script.</summary>
		private bool Perceived(int npcIndex, NPC t, NPC body)
		{
			if (t.Distance(body.Center) < 5 * 16) return true;
			var v = A.View; if (v == null) return true;
			foreach (var b in v.Beings) if (b.Who == npcIndex && b.Visible) return true;
			return false;
		}

		/// <summary>Lab switch: LEVY_FIGHTREAL=0 suspends a script for any hostile it can see in range, as before (A/B). On: only fights the body can take part in count (below).</summary>
		public static readonly bool FightRealOn = Environment.GetEnvironmentVariable("LEVY_FIGHTREAL") != "0";
		/// <summary>Ticks a seen hostile may wait for the combat AI to take it up before the script stops waiting for it.</summary>
		public const int FightPickupTicks = 180;
		public static long FightsIgnored, AirDeferrals;
		/// <summary>Lab switch: LEVY_SUSPENDLAND=0 cancels the body's action the moment a fight suspends the script, in the air or not (A/B).</summary>
		public static readonly bool SuspendLandOn = Environment.GetEnvironmentVariable("LEVY_SUSPENDLAND") != "0";
		private int _airHeld;
		private uint _idleSince; private bool _ignoredNoted;

		/// <summary>
		/// The script waits for a fight while Levy's combat AI has one the body can take part in: its held target (in range and seen), or hostiles in range that it can see while the combat AI
		/// takes one up within <see cref="FightPickupTicks"/>. A hostile the body has written off (no way to it, no line, nothing lands: SoldierNPC.Leash.cs) does not count, nor hostiles the
		/// combat AI leaves alone for that long (out of its chase bounds, hold fire, no weapon): waiting on them would never end.
		/// </summary>
		public bool InFight()
		{
			var s = A.Soldier; var n = A.Npc; if (n == null) return false;
			bool real = FightRealOn && s != null;
			if (s != null && s.TargetIndex >= 0 && s.TargetIndex < Main.maxNPCs)
			{
				var t = Main.npc[s.TargetIndex];
				if (t.active && !t.friendly && t.Distance(n.Center) < FightTiles * 16 * 2 && Perceived(s.TargetIndex, t, n) && !(real && s.CannotFight(s.TargetIndex))) { _idleSince = 0; _ignoredNoted = false; _pickupOnly = false; return true; }
			}
			bool seen = false;
			for (int i = 0; i < Main.maxNPCs && !seen; i++)
			{
				var t = Main.npc[i];
				if (t.active && !t.friendly && !t.townNPC && t.lifeMax > 5 && t.damage > 0 && !t.dontTakeDamage && t.Distance(n.Center) < FightTiles * 16 && Perceived(i, t, n) && !(real && s.CannotFight(i))) seen = true;
			}
			if (!seen) { _idleSince = 0; _ignoredNoted = false; return false; }
			if (!real) { _pickupOnly = false; return true; }
			uint now = Main.GameUpdateCount;
			if (_idleSince == 0) _idleSince = now;
			if (now - _idleSince <= FightPickupTicks) { _pickupOnly = true; return true; }
			if (!_ignoredNoted) { _ignoredNoted = true; FightsIgnored++; global::Levy.Common.Movement.SwitchHits.Hit("FIGHTREAL"); if (AgentLinkLab.On) global::Levy.Levy.Instance.Logger.Info($"[AgentLink] fightreal: {Name} goes on past hostiles the combat AI has not taken up in {FightPickupTicks / 60} s"); }
			return false;
		}

		/// <summary>A script that walks somewhere (go_to, return_home): while it runs the body holds its fire and the script is not suspended by a hostile in range, so a slime beside the road does not turn a trip into a fight. Below <see cref="TravelMinHpPct"/> % HP the body fights again and the script waits, as every script does.</summary>
		public virtual bool Travelling => false;
		/// <summary>A script that has shut itself in (shelter): a hostile outside does not suspend it.</summary>
		public virtual bool Sheltered => false;
		public const int TravelMinHpPct = 50;
		private bool _heldFire, _prevHoldFire;
		private bool TravelHealthy() { var n = A.Npc; return n == null || (n.life * 100 >= TravelMinHpPct * n.lifeMax && Main.GameUpdateCount >= _roadFightUntil); }
		/// <summary>Hits taken on the road: three within eight seconds (a slime the walk keeps meeting) hand the road to the fight AI for five seconds, as a player stops to kill what blocks the way.</summary>
		private readonly System.Collections.Generic.Queue<uint> _roadHits = new(); private int _roadLife = -1; private uint _roadFightUntil; public static long RoadFights;
		/// <summary>Lab switch: LEVY_ROADFIGHT=0 keeps travel's hold-fire on through repeated hits (A/B).</summary>
		public static readonly bool RoadFightOn = Environment.GetEnvironmentVariable("LEVY_ROADFIGHT") != "0";
		private void RoadHits()
		{
			var n = A.Npc; if (n == null || !Travelling) { _roadLife = -1; return; }
			uint now = Main.GameUpdateCount;
			if (_roadLife >= 0 && n.life < _roadLife - 1) _roadHits.Enqueue(now);
			_roadLife = n.life;
			while (_roadHits.Count > 0 && now - _roadHits.Peek() > 480) _roadHits.Dequeue();
			if (RoadFightOn && _roadHits.Count >= 3 && now >= _roadFightUntil) { _roadFightUntil = now + 300; _roadHits.Clear(); RoadFights++; }
		}
		private bool TravelPasses() => Travelling && TravelHealthy();
		private void TravelStance(global::Levy.Common.Soldiers.SoldierRecord rec)
		{
			if (rec == null) return;
			bool want = Travelling && TravelHealthy();
			if (want && !_heldFire) { _heldFire = true; _prevHoldFire = rec.HoldFire; rec.HoldFire = true; }
			else if (!want && _heldFire) { _heldFire = false; rec.HoldFire = _prevHoldFire; }
		}
		private void RestoreStance() { if (_heldFire) { _heldFire = false; var rec = A.Record; if (rec != null) rec.HoldFire = _prevHoldFire; } }
		/// <summary>Issues a body action for a helper that runs on this script's behalf (see <see cref="Climber"/>).</summary>
		internal bool DoAction(string what, Func<AgentActionResult> act) => Do(what, act);
		internal void NoteProgress() => Progressed();

		public void Finish(string status, string why)
		{
			if (Finished) return;
			RestoreStance();
			Finished = true; Status = status; FinalReason = why ?? "";
			var d = Describe(); d["reason"] = why; A.LastScript = (JObject)d.DeepClone();
			try { var f = DescribeFull(); f["reason"] = why; A.LastScriptFull = f; } catch (Exception) { A.LastScriptFull = null; }
			AgentRegistry.Emit(A, status == "done" || status == "bounds" ? "script_done" : status == "stuck" ? "script_stuck" : "script_" + status, $"{Name} {status}: {why}. {Progress()}", d);
		}
	}

	public static class ScriptEngine
	{
		public static readonly string[] Names = { "explore", "mine_until", "gather", "go_to", "return_home", "guard", "build_room", "build", "farm", "stance", "queue", "climb_out", "follow", "join", "shelter" };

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
			ScriptArgs.Check(name, args, stop);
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
				"queue" => new QueueScript(),
				"climb_out" => new ClimbOutScript(),
				"follow" => new FollowScript(),
				"join" => new JoinScript(),
				"shelter" when ShelterScript.On => new ShelterScript(),
				_ => throw new ArgumentException("unknown script '" + name + "'; built-ins: " + string.Join(", ", Names.Where(x => ShelterScript.On || x != "shelter"))),
			};
			r.A = a; r.Name = name; r.Args = args ?? new JObject(); r.Stop = StopConditions.From(stop);
			{
				var bt = r.Args.Property("bounds"); bool bclear = bt != null && (bt.Value.Type == JTokenType.Null || bt.Value.Type == JTokenType.String && (((string)bt.Value).Trim() is "none" or "off" or ""));
				var mb = Bounds.Merge(a.Bounds, bt == null ? null : Bounds.Parse(bt.Value, name + " bounds"), bclear);
				r.Bnd = mb.Empty && mb.PathRatio == null && mb.PathSlack == null ? null : mb.Bind(a);
			}
			r.Started = r.LastReport = r.LastProgressTick = Main.GameUpdateCount; r.StartedDay = Main.dayTime;
			if (r.Bnd != null && !r.Bnd.Empty && r.Leashed && a.Body != null)
			{
				var sf = a.Body.FeetTile; string sv = r.Bnd.Violation(a, sf.X, sf.Y);
				if (sv != null) throw new ArgumentException($"{name}: you are already outside your bounds: {sv}. Walk back inside first (go_to), or widen the bounds (set_bounds, or the bounds argument of this script)");
			}
			r.Begin(); // a script that refuses its arguments (a bad queue step) throws here, before the running one is touched
			if (a.Script != null && !a.Script.Finished) { try { a.Body?.Cancel(); } catch (Exception) { } a.Script.Finish("cancelled", "replaced by " + name); }
			a.Script = r;
			return r;
		}

		public static bool Cancel(Agent a, string why)
		{
			try { if (a.Body != null && a.Body.IsBusy) a.Body.Cancel(); } catch (Exception) { } // the running body action stops with the script (and without one)
			var r = a.Script; if (r == null) return false;
			r.Finish("cancelled", why); a.Script = null; return true;
		}
	}
}

namespace Levy.Common.Agents.Scripts
{
	/// <summary>Type checks of run_script arguments, so a wrong type is refused by name instead of turning into a text like "True".</summary>
	internal static class ScriptArgs
	{
		private const string I = "int", B = "bool", S = "str", N = "num", L = "list", It = "item", Any = "any";
		private static readonly Dictionary<string, string> Common = new() { ["loot_pots"] = B, ["loot_chests"] = B, ["loot_crystals"] = B, ["detour_loot"] = B, ["bounds"] = Any };
		private static readonly Dictionary<string, Dictionary<string, string>> PerScript = new()
		{
			["explore"] = new() { ["direction"] = S, ["mode"] = S, ["mine"] = Any, ["stop_at_night"] = B, ["avoid_hostile_biomes"] = B },
			["mine_until"] = new() { ["item"] = S, ["count"] = I },
			["gather"] = new() { ["what"] = S, ["count"] = I, ["direction"] = S, ["any_herb"] = B },
			["go_to"] = new() { ["place"] = Any, ["to"] = Any, ["travel"] = B },
			["return_home"] = new() { ["travel"] = B },
			["climb_out"] = new() { ["y"] = I },
			["guard"] = new() { ["x"] = I, ["y"] = I, ["radius"] = I, ["time_s"] = N },
			["farm"] = new() { ["x"] = I, ["y"] = I, ["radius"] = I, ["time_s"] = N },
			["queue"] = new() { ["steps"] = L },
			["follow"] = new() { ["who"] = S, ["name"] = S, ["distance"] = I },
			["join"] = new() { ["who"] = S, ["name"] = S, ["leash"] = I },
			["shelter"] = new() { ["depth"] = I, ["until"] = S, ["open"] = B },
			["build_room"] = Build(), ["build"] = Build(),
		};
		private static Dictionary<string, string> Build() => new() { ["template"] = S, ["x"] = I, ["y"] = I, ["w"] = I, ["h"] = I, ["length"] = I, ["rows"] = I, ["spacing"] = I, ["campfire_every"] = I, ["lantern_every"] = I, ["tiles"] = L,
			["block"] = It, ["wall"] = It, ["door"] = It, ["chair"] = It, ["table"] = It, ["torch"] = It, ["item"] = It, ["door_side"] = S };
		private static readonly Dictionary<string, string> StopTypes = new() { ["items"] = "obj", ["time_s"] = N, ["hp_below_pct"] = N, ["inventory_full"] = B, ["enemy_seen"] = Any, ["boss"] = B, ["night"] = B, ["day"] = B, ["event"] = B, ["stuck"] = B };

		public static void Check(string script, JObject args, JObject stop)
		{
			if (args != null && PerScript.TryGetValue(script, out var spec))
				foreach (var p in args.Properties())
				{
					if (!spec.TryGetValue(p.Name, out string t) && !Common.TryGetValue(p.Name, out t)) continue;
					string bad = Mismatch(t, p.Value); if (bad != null) throw new ArgumentException($"run_script {script}: argument '{p.Name}' {bad}");
				}
			if (stop != null)
				foreach (var p in stop.Properties())
				{
					if (!StopTypes.TryGetValue(p.Name, out string t)) throw new ArgumentException($"run_script: unknown stop condition '{p.Name}'; known: {string.Join(", ", StopTypes.Keys)}");
					string bad = Mismatch(t, p.Value); if (bad != null) throw new ArgumentException($"run_script: stop condition '{p.Name}' {bad}");
				}
		}

		private static string Mismatch(string t, JToken v)
		{
			var k = v.Type; string got = $"got {(k == JTokenType.Boolean ? v.ToString().ToLowerInvariant() : k.ToString().ToLowerInvariant() + " " + v)}";
			if (k == JTokenType.Null) return null;
			switch (t)
			{
				case I: if (k == JTokenType.Integer || (k == JTokenType.Float && Math.Abs((double)v - Math.Round((double)v)) < 1e-9)) return null; if (k == JTokenType.String && int.TryParse((string)v, out _)) return null; return "must be a whole number, " + got;
				case N: if (k == JTokenType.Integer || k == JTokenType.Float) return null; return "must be a number, " + got;
				case B: if (k == JTokenType.Boolean) return null; return "must be true or false, " + got;
				case S: if (k == JTokenType.String) return null; return "must be text, " + got;
				case L: if (k == JTokenType.Array) return null; return "must be a list, " + got;
				case "obj": if (k == JTokenType.Object) return null; return "must be an object, " + got;
				case It: if (k == JTokenType.String || k == JTokenType.Integer || k == JTokenType.Boolean) return null; return "must be an item name or id (true = the default item, false = leave it out), " + got;
				default: return null;
			}
		}
	}
}
