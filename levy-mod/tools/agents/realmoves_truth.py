#!/usr/bin/env python3
"""Per-call outcomes of real movement calls read from the run's own end events, beside realmoves_extract.py's sample-based outcome.

    realmoves_truth.py CALLS.jsonl.gz --root RUNS_ROOT [--call go_to] [--list]

realmoves_extract.py judges a call by the samples (the body action's name in each sample, the feet near the goal). That misreads three things in runs
that record action end events (3.1.2x on): a body call followed by a script whose own walks show the same action name ("replaced", "ended_short"),
a queue step whose queue ran on or finished, and a queue that ended the same tick as the next one started (its text is given to the next one's step).
This reads, per call:
  body tool   the first of: its action_done / action_failed event, a death, or the agent's next body call, cancel or script (cancelled / replaced);
  queue step  the queue's own end event: script_done -> every move step done; script_stuck "step k of n" -> steps before k done, step k failed with the
              queue's reason, later steps not run; script_cancelled at step k -> steps before k done, step k cancelled; a death -> died;
  script      its script_* event (as the extractor), plus "died_after" when the body died within 3 s of a script_done.
Standard library only.
"""
import argparse, gzip, json, os, glob, re, collections

P = argparse.ArgumentParser()
P.add_argument("calls"); P.add_argument("--root", required=True); P.add_argument("--call", default="go_to"); P.add_argument("--list", action="store_true")
A = P.parse_args()

calls = [json.loads(l) for l in gzip.open(A.calls, "rt")]
runs = sorted(set(c["run"] for c in calls))
CUTS = {"cancel_action", "cancel_script", "queue", "run_script"}
MOVES = {"body_go_to", "body_go_near", "body_dig_to", "body_build_up", "body_bridge_to", "body_climb_rope", "body_walk", "body_hold", "body_jump", "body_dig_hold", "body_rope_up"}
out = []
for run in runs:
    rd = sorted(glob.glob(os.path.join(A.root, run, "out", "run-*")))[-1]
    D = []; E = []
    for l in open(os.path.join(rd, "run.jsonl")):
        try: e = json.loads(l)
        except Exception: continue
        if e.get("t") == "d": D.append(e)
        elif e.get("t") == "e": E.append(e)
    qdec = [d for d in D if d["tool"] == "queue"]
    for c in [c for c in calls if c["run"] == run and c["call"].replace("script:", "") == A.call]:
        t0, ag = c["tick"], c["agent"]; truth, why = None, ""
        if c["source"] == "tool":
            if c["outcome"] in ("refused", "refused_busy"): truth, why = c["outcome"], (c.get("message") or "")[:120]
            else:
                tool = "body_" + c["call"]
                ev = next((e for e in E if e["tick"] >= t0 and e.get("agent") == ag and (e["kind"] in ("action_done", "action_failed") and (e.get("data") or {}).get("action") == tool or e["kind"] == "death")), None)
                cut = next((d for d in D if d["tick"] > t0 and d.get("agent") == ag and (d["tool"] in CUTS or d["tool"] in MOVES)), None)
                if ev and (cut is None or ev["tick"] <= cut["tick"]):
                    truth = "died" if ev["kind"] == "death" else ("done" if ev["kind"] == "action_done" else "failed"); why = ev.get("text", "")[:160]
                elif cut: truth, why = ("cancelled" if cut["tool"] in ("cancel_action", "cancel_script") else "replaced"), cut["tool"]
                else: truth = "unended"
        elif c["source"] == "queue":
            q = max((d for d in qdec if d["tick"] <= t0 + 30 and d.get("agent") == ag and any(st.get("action") == c["call"] and st.get("tile") == c["args"].get("tile") for st in ((d.get("args") or {}).get("steps") or []))), key=lambda d: d["tick"], default=None)   # (the extractor dates a step by its first sample, up to 15 ticks before the queue's own tick)
            if q is None: truth = "?"
            else:
                steps = (q.get("args") or {}).get("steps") or []
                idx = next((i for i, s in enumerate(steps) if s.get("action") == c["call"] and s.get("tile") == c["args"].get("tile")), None)
                # the queue's end: the first queue end event from its start tick on whose "of N" matches its step count (an end logged the same tick belongs to the queue it replaced)
                end = None
                for e in E:
                    if e["tick"] < q["tick"] or e.get("agent") != ag: continue
                    if e["kind"] == "death": end = e; break
                    if e["kind"] in ("script_done", "script_stuck", "script_cancelled", "script_died") and (e.get("data") or {}).get("name") == "queue":
                        m = re.search(r"of (\d+)", e.get("text", ""))
                        if e["tick"] == q["tick"] and m and int(m.group(1)) != len(steps): continue
                        end = e; break
                if end is None or idx is None: truth = "unended"
                elif end["kind"] == "death": truth, why = "died", end.get("text", "")[:120]
                elif end["kind"] == "script_done": truth, why = "done", "queue done"
                else:
                    m = re.search(r"step (\d+) of \d+", end.get("text", "")); k = int(m.group(1)) - 1 if m else None
                    if k is None: truth = end["kind"]
                    elif idx < k: truth, why = "done", f"queue went on to step {k + 1}"
                    elif idx == k: truth, why = ("failed" if end["kind"] == "script_stuck" else "cancelled"), end.get("text", "")[:160]
                    else: truth = "not_run"
        else:
            truth = c["outcome"]; why = (c.get("message") or "")[:120]
            if truth == "done":
                et = t0 + int(c["secs"] * 60)
                dd = next((e for e in E if et - 5 <= e["tick"] <= et + 180 and e.get("agent") == ag and e["kind"] == "death"), None)
                if dd: truth, why = "died_after", dd.get("text", "")[:120]
        out.append((c, truth, why))

C = collections.Counter((c["outcome"], t) for c, t, w in out)
print(f"{A.call}: {len(out)} calls; extractor outcome -> event outcome:")
for (a, b), n in sorted(C.items()): print(f"  {a:12} -> {b:12} {n}")
T = collections.Counter(t for c, t, w in out)
print("event outcomes:", dict(T))
if A.list:
    for c, t, w in out: print(c["run"], c["tick"], c["source"], c["start"], c.get("goal"), c["outcome"], "->", t, "::", w)
