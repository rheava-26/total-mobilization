using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Agents.Link;

namespace Levy.Common.Agents.Scripts
{
	/// <summary>
	/// The agent's own list of body actions ("queue" tool, or a saved routine run with arguments). Every step is one body action with its arguments, started through the same call a body_* tool makes
	/// (<see cref="AgentTools.RunStep"/>), one at a time: the next starts when the body is idle again. A step may carry "if" (skipped when false when its turn comes) and "until" (the step repeats until the condition holds, at most "max" runs;
	/// a running step is cancelled the tick the condition holds). The queue stops at the first step the body refuses (at the call, or when the action ends in failure) and reports that step's reason with every step that did not run.
	/// It is a script like the others: it is the body's current activity, script_status shows it, cancel_script stops it, it suspends while Levy's AI fights and carries on after, and a stop condition ends it early (the unrun steps are reported then too).
	/// </summary>
	public sealed class QueueScript : ScriptRun
	{
		public const int MaxSteps = 400, MaxRetries = 6;
		private List<AgentTools.BodyStep> _steps;
		private int _next;                 // index of the step now running (or about to run)
		private bool _issued;              // the step at _next has been started and is still to be judged
		private AgentActionResult _instant; // the result of a step that finished at the call
		private bool _untilHit;
		private int _suspAtIssue, _retries, _reps;
		private string _last = "", _routine;
		private string _failed;            // set when the queue ended on a refusal
		private int _failedIndex = -1;
		private readonly List<string> _skipped = new();
		private readonly List<string> _outcomes = new(); // one short line per step that ended (kept in full for script_status details)
		private static string Short(string t, int n = 110) { t = (t ?? "").Replace("\r", " ").Replace("\n", " "); return t.Length <= n ? t : t.Substring(0, n - 3) + "..."; }
		private void Out(string line) { _last = line; if (_outcomes.Count < MaxSteps * 2) _outcomes.Add(Short(line)); }

		public int Total => _steps?.Count ?? 0;
		/// <summary>The 1-based number of the step running or next to run (Total + 1 once all ran).</summary>
		public int StepNo => _next + 1;

		public override void Begin()
		{
			var arr = Args["steps"] as JArray ?? throw new ArgumentException("queue needs steps: a list of {action, ...arguments}");
			_routine = (string)Args["routine"];
			if (arr.Count == 0) throw new ArgumentException("queue: steps is empty");
			if (arr.Count > MaxSteps) throw new ArgumentException($"queue: {arr.Count} steps; the most one queue holds is {MaxSteps}");
			_steps = new List<AgentTools.BodyStep>(arr.Count);
			for (int i = 0; i < arr.Count; i++)
			{
				if (!(arr[i] is JObject o)) throw new ArgumentException($"queue step {i + 1}: must be an object like {{\"action\":\"place\",\"tile\":[x,y],\"item\":\"Rope\"}}, got {arr[i]}");
				_steps.Add(AgentTools.ParseStep(A, o, i + 1));
			}
			var b = A.Body ?? throw new ArgumentException("no body attached to this agent");
			if (b.IsBusy) b.Cancel(); // a queue you start replaces what the body was doing by hand
		}

		public override string Progress() => $"step {Math.Min(_next + 1, Total)} of {Total}" + (_last != "" ? "; " + _last : "");

		private bool Holds(Cond c, string what, out string now)
		{
			try { return c.Eval(A, out now); }
			catch (ArgumentException e) { now = e.Message; throw new CondFailed(what + ": " + e.Message); }
		}
		private sealed class CondFailed : Exception { public CondFailed(string m) : base(m) { } }

		public override string Step(IAgentBody body)
		{
			try { return StepInner(body); }
			catch (CondFailed e) { return Refused(Math.Min(_next, Total - 1), e.Message); }
		}

		private string StepInner(IAgentBody body)
		{
			for (int guard = 0; guard < 64; guard++)
			{
				if (_issued && body.IsBusy)
				{
					var cur = _steps[_next];
					if (cur.Until != null && Holds(cur.Until, "until", out _)) { _untilHit = true; body.Cancel(); }
					else return null;
				}
				if (_issued)
				{
					// the step just ended: judge it
					var st = _steps[_next];
					var lr = _instant ?? body.LastResult;
					if (_untilHit)
					{
						Out($"step {_next + 1} {st.Action}: until '{st.Until}' held"); Advance(); continue;
					}
					bool fightCancelled = lr != null && !lr.Ok && _instant == null && Suspensions != _suspAtIssue;
					if (fightCancelled && _retries++ < MaxRetries) { _issued = false; Note = $"step {_next + 1} ({st.Action}) was interrupted by a fight; starting it again"; continue; }
					if (lr != null && !lr.Ok) return Refused(_next, lr.Reason);
					if (st.Until != null)
					{
						bool hold = Holds(st.Until, "until", out string now);
						if (hold) { Out($"step {_next + 1} {st.Action}: until '{st.Until}' held after {_reps + 1} run(s)"); Advance(); continue; }
						if (++_reps >= st.Max) return Refused(_next, $"'{st.Until}' was still false after {_reps} runs ({now}); raise max, or check that the step can make it true");
						_issued = false; _instant = null; Note = $"step {_next + 1} {st.Action} again ({now})"; continue;
					}
					Out($"step {_next + 1} {st.Action}: {(lr?.Reason ?? "ok")}"); Advance(); continue;
				}
				if (_next >= _steps.Count) return $"all {Total} steps ran" + (_skipped.Count > 0 ? $"; skipped: {string.Join("; ", _skipped)}" : "");
				var s = _steps[_next];
				if (_reps == 0)
				{
					if (s.If != null && !Holds(s.If, "if", out string inow)) { _skipped.Add($"step {_next + 1} ({s.Action}; if '{s.If}' was false: {inow})"); Out($"step {_next + 1} {s.Action} skipped: '{s.If}' is false ({inow})"); Advance(); continue; }
					if (s.Until != null && Holds(s.Until, "until", out string unow)) { _skipped.Add($"step {_next + 1} ({s.Action}; '{s.Until}' already held)"); Out($"step {_next + 1} {s.Action} skipped: '{s.Until}' already holds ({unow})"); Advance(); continue; }
				}
				AgentActionResult r;
				try { r = AgentTools.RunStep(A, s); }
				catch (System.Reflection.TargetInvocationException e) { r = AgentActionResult.Fail(Link.AgentHttpServer.Plain(e.InnerException ?? e)); }
				catch (Exception e) { r = AgentActionResult.Fail(e.Message); }
				Actions++;
				if (r == null || !r.Ok) { ActionsFailed++; return Refused(_next, r?.Reason ?? "null"); }
				Note = $"step {_next + 1} {s.Action}";
				_suspAtIssue = Suspensions; Progressed();
				_issued = true; _untilHit = false;
				_instant = body.IsBusy ? null : r; // an action that finished at the call (a craft, a select): its result is the one returned
			}
			return null;
		}

		private void Advance() { _issued = false; _instant = null; _untilHit = false; _retries = 0; _reps = 0; _next++; Progressed(); }

		/// <summary>The queue ends on a refusal: the step, its reason and what did not run. Ends as "stuck" (script_stuck wakes the agent) with the full report in the result.</summary>
		private string Refused(int index, string reason)
		{
			_failedIndex = index; _failed = reason; Out($"step {index + 1} {_steps[index].Action}: REFUSED: {reason}");
			Finish("stuck", $"step {index + 1} of {Total} ({_steps[index].Action} {Short(_steps[index].Describe(), 120)}) was refused: {reason}. {Total - index} steps did not run, starting with that one");
			return null;
		}

		/// <summary>Compact by default: where the queue is, the refused step and its reason, how many steps did not run and the last three outcomes. script_status details=true gives every step's outcome line and the steps still to run (<see cref="DescribeFull"/>).</summary>
		/// <summary>LEVY_QUEUECOMPACT=0 gives every answer in full (the lab's A/B for the old long answers).</summary>
		private static readonly bool Compact = Environment.GetEnvironmentVariable("LEVY_QUEUECOMPACT") != "0";

		public override JObject Describe()
		{
			if (!Compact) return DescribeFull();
			var d = base.Describe(); d.Remove("args");
			if (_routine != null) d["routine"] = _routine;
			d["steps_total"] = Total; d["steps_done"] = Math.Min(_next, Total);
			if (_failedIndex >= 0) { d["failed_step"] = _failedIndex + 1; d["failed_reason"] = Short(_failed, 240); }
			int from = _next < Total ? _next : Total;
			if (from < Total) d["steps_not_run"] = Total - from;
			if (_skipped.Count > 0) d["steps_skipped"] = _skipped.Count;
			if (_last != "") d["last_step"] = Short(_last, 160);
			if (_outcomes.Count > 1) d["recent"] = new JArray(_outcomes.Skip(Math.Max(0, _outcomes.Count - 3)));
			d["more"] = "script_status with details=true lists every step's outcome, the steps that did not run and the skipped ones";
			return d;
		}

		public override JObject DescribeFull()
		{
			var d = base.Describe();
			if (_routine != null) d["routine"] = _routine;
			d["steps_total"] = Total; d["steps_done"] = Math.Min(_next, Total);
			if (_failedIndex >= 0) { d["failed_step"] = _failedIndex + 1; d["failed_reason"] = _failed; }
			int from = _next < Total ? _next : Total;
			d["outcomes"] = new JArray(_outcomes);
			if (from < Total)
			{
				d["steps_not_run"] = Total - from;
				d["remaining"] = new JArray(_steps.Skip(from).Take(50).Select((s, i) => new JObject { ["step"] = from + i + 1, ["do"] = s.Raw }));
			}
			if (_skipped.Count > 0) d["skipped"] = new JArray(_skipped);
			if (_last != "") d["last_step"] = _last;
			return d;
		}
	}
}
