#!/usr/bin/env python3
"""Hand-picked real-move cases that realmoves_extract.py does not make (a place step's walk, a spot named in a run report), with the terrain and kit of that tick.

    extra_cases.py SPEC.json --root RUNS_ROOT --out DIR      (writes DIR/extra_cases.jsonl and DIR/extra_terrain.jsonl.gz)

SPEC is a list of {"id", "run", "agent", "tick", "call", "args", "goal"?, "start"?}: call is any body tool without its "body_" prefix (go_to, place, ...) or
"script:<name>"; start defaults to the agent's body sample at the tick (feet row), goal to args.tile. Replayed by agentlink_test.py --only-realmove
(--rm-cases DIR/extra_cases.jsonl --rm-terrain DIR/extra_terrain.jsonl.gz). Standard library only.
"""
import gzip, json, math, os, sys, glob
HERE = os.path.dirname(os.path.abspath(__file__))
spec_path = sys.argv[1]; root = sys.argv[sys.argv.index("--root") + 1]; out = sys.argv[sys.argv.index("--out") + 1]
sys.argv = [sys.argv[0], "--root", root, "--out", out]
sys.path.insert(0, os.path.dirname(HERE))
import realmoves_extract as X   # (its argument parser reads the argv set above)

spec = json.load(open(spec_path)); cases = []; terr = []
for run in sorted(set(s["run"] for s in spec)):
    rd = sorted(glob.glob(os.path.join(root, run, "out", "run-*")))[-1]
    samples = {}
    for l in open(os.path.join(rd, "run.jsonl")):
        try: e = json.loads(l)
        except Exception: continue
        if e.get("t") == "s":
            for a in e["a"]:
                if a[1] is not None and a[1] > 0: samples.setdefault(a[0], []).append((e["tick"], a[1], a[2]))
    v = X.View(os.path.join(rd, "view.jsonl"))
    for s in sorted([s for s in spec if s["run"] == run], key=lambda s: s["tick"]):
        v.advance(s["tick"])
        sm = [p for p in samples[s["agent"]] if p[0] <= s["tick"]][-1]
        start = s.get("start") or [int(math.floor(sm[1])), X.feet(sm[2])]
        goal = s.get("goal") or (s["args"].get("tile") if isinstance(s["args"].get("tile"), list) else None)
        kit, wear = v.kit(s["agent"])
        for name in s.get("kit_add", []):   # items the call itself needs that are not movement kit (the block a place step puts down)
            tot = sum(n for (t2, n) in v.bag[s["agent"]].values() if v.names.get(t2) == name)
            ty = next((t2 for (t2, n) in v.bag[s["agent"]].values() if v.names.get(t2) == name), 0)
            if tot and not any(k[0] == name for k in kit): kit.append([name, tot, ty, "block"])
        gx, gy = goal or start
        box = [min(start[0], gx) - 24, max(start[0], gx) + 24, min(start[1], gy) - 20, max(start[1], gy) + 12]
        c = dict(id=s["id"], run=run, agent=s["agent"], tick=s["tick"], source="extra", call=s["call"], args=s["args"], start=start, goal=goal, kit=kit, wear=wear,
                 outcome=s.get("outcome", "failed"), reached=False, secs=0, end=start, message=s.get("message"), hostiles=s.get("hostiles"), trees=s.get("trees"), hostile_on_air=s.get("hostile_on_air"), count=1, originals=[[s["agent"], s["tick"], s.get("outcome", "failed"), 0, False]], world="", spawn=None)
        cases.append(c); terr.append({"id": s["id"], "box": box, "pal": {str(k): n for k, n in v.pal.items()}, "rows": v.box(*box)})
os.makedirs(out, exist_ok=True)
with open(os.path.join(out, "extra_cases.jsonl"), "w") as f:
    for c in cases: f.write(json.dumps(c, separators=(",", ":")) + "\n")
with gzip.open(os.path.join(out, "extra_terrain.jsonl.gz"), "wt") as f:
    for t in terr: f.write(json.dumps(t, separators=(",", ":")) + "\n")
print(f"{len(cases)} extra cases", file=sys.stderr)
