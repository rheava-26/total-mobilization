#!/usr/bin/env python3
"""Real-move benchmark extractor: every movement call agents made in real runs, as replayable cases.

    realmoves_extract.py [--runs seg1,seg2,seg3,squad] [--root /home/user/long] [--out levy-mod/tools/agents/realmoves]

Reads, per run: out/run-*/run.jsonl (decisions "d", body samples "s" every 30 ticks, events "e") and out/run-*/view.jsonl
(the close-up record: the body's bag and gear over time, and the tiles around the body). Writes:
  cases.jsonl        one replayable case per line (near-identical repeats folded, with a count and their original outcomes)
  calls.jsonl.gz     every movement call before folding (nudges and busy refusals included), for the per-call numbers
  terrain.jsonl.gz   per case, the tiles around start and goal as the view record knew them at the moment of the call
                     (palette*8+kind per cell, -1 unknown; RLE), so the replay can put the terrain back as it was
Positions: a sample's (x, y) is the body's centre in tiles; the feet row is floor(y + 1.25) (body 42 px tall).
Standard library only.
"""
import argparse, glob, gzip, json, math, os, re, sys
from collections import defaultdict

P = argparse.ArgumentParser()
P.add_argument("--root", default="/home/user/long")
P.add_argument("--runs", default="seg1,seg2,seg3,squad")
P.add_argument("--out", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "realmoves"))
P.add_argument("--fold", type=int, default=3, help="fold calls whose start and goal are both within this many tiles (same run, same call kind)")
A = P.parse_args()

BODY_MOVES = {"body_go_to": "go_to", "body_go_near": "go_near", "body_dig_to": "dig_to", "body_build_up": "build_up", "body_bridge_to": "bridge_to", "body_climb_rope": "climb_rope",
              "body_walk": "walk", "body_hold": "hold", "body_jump": "jump"}
NUDGES = {"walk", "hold", "jump"}                       # extracted and counted, not replayed (sub-tile pushes whose effect depends on the exact pose)
SCRIPTS = {"go_to", "return_home", "climb_out", "explore", "mine_until", "gather"}
REPLAY_SCRIPTS = {"go_to", "return_home", "climb_out", "explore", "mine_until"}
QUEUE_MOVES = {"go_to", "go_near", "dig_to", "build_up", "bridge_to", "climb_rope", "walk", "hold", "jump"}
# the body action names a call shows in the samples while it runs
ACT_NAMES = {"go_to": {"go_to"}, "go_near": {"go_near", "go_to"}, "dig_to": {"dig_to"}, "build_up": {"build_up"}, "bridge_to": {"bridge_to"}, "climb_rope": {"climb_rope"},
             "walk": {"go_to", "walk"}, "hold": {"hold"}, "jump": {"jump"}}
# movement-relevant kit, by item name
def kit_class(name):
    n = name.lower()
    if "pickaxe" in n or n.endswith(" drill") or "picksaw" in n: return "pickaxe"
    if n in ("rope", "rope coil", "vine rope", "vine rope coil", "silk rope", "silk rope coil", "web rope", "web rope coil", "chain"): return "rope"
    if n.endswith("platform"): return "platform"
    if "hook" in n or n in ("ivy whip", "dual hook", "web slinger", "skeletron hand", "slime hook", "fish hook", "bat hook", "candy cane hook"): return "hook"
    if n == "torch" or n.endswith(" torch"): return "torch"
    if n.endswith(" block") or n in ("wood", "boreal wood", "rich mahogany", "ebonwood", "shadewood", "pearlwood", "palm wood", "ash wood", "dynasty wood", "spooky wood") or n.endswith(" brick") or n.endswith(" bricks"): return "block"
    return None


def feet(cy): return int(math.floor(cy + 1.25))


def runs():
    for name in A.runs.split(","):
        d = os.path.join(A.root, name)
        rd = sorted(glob.glob(os.path.join(d, "out", "run-*")))[-1]
        yield name, d, rd


class View:
    """Streams view.jsonl in tick order: tiles (chunk cells), item names, palette, and each agent's bag and gear."""
    def __init__(self, path):
        self.f = open(path); self.chunks = {}; self.pal = {}; self.names = {}; self.bag = defaultdict(dict); self.gear = {}; self.tick = -1; self.pending = None
    def advance(self, tick):
        while True:
            if self.pending is None:
                l = self.f.readline()
                if not l: return
                try: self.pending = json.loads(l)
                except Exception: continue
            e = self.pending; t = e.get("t"); et = e.get("tick", self.tick)
            if et is not None and et > tick and t in ("v", "inv"): return
            self.pending = None
            if t == "pal": self.pal[e["i"]] = e["n"]
            elif t == "nm": self.names.update({int(k): v for k, v in (e.get("item") or {}).items()})
            elif t == "v":
                self.tick = et
                for cx, cy, rle in e.get("k", []):
                    cells = []
                    for i in range(0, len(rle), 2): cells.extend([rle[i]] * rle[i + 1])
                    self.chunks[(cx, cy)] = cells
                for cx, cy, sp in e.get("d", []):
                    c = self.chunks.get((cx, cy))
                    if c is None: continue
                    for i in range(0, len(sp), 2): c[sp[i]] = sp[i + 1]
            elif t == "inv":
                a = e["a"]
                if e.get("full"): self.bag[a] = {}
                for s, ty, n, pre in e.get("set", []): self.bag[a][s] = (ty, n)
                for s in e.get("clr", []): self.bag[a].pop(s, None)
                if "g" in e: self.gear[a] = e["g"]
    def cell(self, x, y):
        c = self.chunks.get((x // 16, y // 16))
        return -1 if c is None else c[(y % 16) * 16 + (x % 16)]
    def kit(self, a):
        items = defaultdict(int)
        for ty, n in self.bag[a].values(): items[ty] += n
        out = []
        for ty, n in sorted(items.items()):
            nm = self.names.get(ty, f"item{ty}"); k = kit_class(nm)
            if k: out.append([nm, n, ty, k])
        g = self.gear.get(a) or []
        # gear: weapon, sidearm, head, body, legs, accessories..., wings, boots, hook, ammo
        acc = g[5:len(g) - 4] if len(g) >= 9 else []
        wear = [self.names.get(t, f"item{t}") for t in acc + (g[-4:-1] if len(g) >= 9 else []) if t]
        return out, wear
    def box(self, x0, x1, y0, y1):
        rows = []
        for y in range(y0, y1 + 1):
            row = []; prev = None; n = 0
            for x in range(x0, x1 + 1):
                v = self.cell(x, y)
                if v == prev: n += 1
                else:
                    if prev is not None: row += [prev, n]
                    prev, n = v, 1
            row += [prev, n]; rows.append(row)
        return rows


def extract(name, d, rd):
    hdr = None; samples = defaultdict(list); decisions = []; events = defaultdict(list)
    for l in open(os.path.join(rd, "run.jsonl")):
        try: e = json.loads(l)
        except Exception: continue
        t = e.get("t")
        if t == "header": hdr = e
        elif t == "s":
            for a in e["a"]:
                if a[1] is None: continue
                samples[a[0]].append((e["tick"], a[1], a[2], a[3], a[5], a[6], a[7], a[12] if len(a) > 12 else 0, a[13] if len(a) > 13 else ""))
        elif t == "d": decisions.append(e)
        elif t == "e": events[e.get("agent")].append(e)
    stick = {a: [s[0] for s in v] for a, v in samples.items()}
    import bisect
    def at(a, tick):
        """the last sample at or before tick"""
        i = bisect.bisect_right(stick[a], tick) - 1
        return samples[a][max(0, i)] if a in samples else None
    def after(a, tick):
        i = bisect.bisect_right(stick[a], tick)
        return samples[a][i:]
    dec_by_agent = defaultdict(list)
    for e in decisions: dec_by_agent[e.get("agent")].append(e)
    calls = []

    def follow(a, t0, kind, names, goal, tol, script_name=None):
        """Outcome of a body action from the samples: running while the sample's action is one of names (and, for a hand call, no script)."""
        s0 = at(a, t0); sx, sy = int(math.floor(s0[1])), feet(s0[2])
        later = after(a, t0); run = []; seen = False; end = None
        for s in later:
            on = s[5] in names and (script_name is None or s[6] == script_name)
            if on: seen = True; run.append(s)
            elif seen or s[0] - t0 > 90: end = s; break
        if end is None and later: end = later[min(len(later) - 1, len(run))]
        end = end or s0
        # an agent call that cut the action short
        cut = None
        for e in dec_by_agent[a]:
            if t0 < e["tick"] <= end[0] and (e["tool"] in ("cancel_action", "cancel_script") or e["tool"] in BODY_MOVES or e["tool"] in ("run_script", "queue")):
                if script_name is None: cut = e; break
        died = any(t0 < e["tick"] <= end[0] and e["kind"] == "death" for e in events[a])
        fx, fy = int(math.floor(end[1])), feet(end[2])
        # path and stuck spells from the samples (a stuck spell: four samples or more, 2 s, within a tile while the action runs)
        path = 0.0; spells = 0; cur = 0; anchor = (s0[1], s0[2]); px, py = s0[1], s0[2]
        for s in run + [end]:
            dd = math.hypot(s[1] - px, s[2] - py)
            if dd < 6: path += dd
            px, py = s[1], s[2]
            if math.hypot(s[1] - anchor[0], s[2] - anchor[1]) <= 1.0 and s in run: cur += 1
            else:
                if cur >= 4: spells += 1
                cur = 0; anchor = (s[1], s[2])
        if cur >= 4: spells += 1
        reached = goal is not None and abs(fx - goal[0]) <= tol and abs(fy - goal[1]) <= tol
        if kind == "build_up": reached = sy - fy >= max(1, (sy - goal[1]) - 1)
        if died: outcome = "died"
        elif cut is not None: outcome = "cancelled" if cut["tool"] in ("cancel_action", "cancel_script") else "replaced"
        elif goal is None: outcome = "ended"
        else: outcome = "done" if reached else "ended_short"
        return dict(start=[sx, sy], end=[fx, fy], end_tick=end[0], secs=round((end[0] - t0) / 60.0, 1), reached=reached, outcome=outcome, path_tiles=round(path, 1), stuck_spells=spells,
                    cut_by=cut["tool"] if cut else None, hp_start=s0[3])

    def goal_of(kind, args, sx, sy):
        tile = args.get("tile")
        if kind in ("go_to", "go_near", "dig_to", "bridge_to") and isinstance(tile, list) and len(tile) == 2: return [int(tile[0]), int(tile[1])]
        if kind == "build_up": return [sx, sy - int(args.get("tiles", 1))]
        if kind == "climb_rope": return [sx, sy + int(args.get("tiles", 0))]
        if kind == "walk": return [sx + int(args.get("tiles", 0)), sy]
        return None

    for e in decisions:
        a = e.get("agent"); tool = e["tool"]; t0 = e["tick"]
        if a not in samples: continue
        res = e.get("result")
        try: r = json.loads(res) if isinstance(res, str) else (res or {})
        except Exception: r = {"raw": str(res)[:200]}
        if not isinstance(r, dict): r = {"raw": str(r)[:200]}
        base = dict(run=name, agent=a, tick=t0)
        if tool in BODY_MOVES:
            kind = BODY_MOVES[tool]; args = e.get("args") or {}
            s0 = at(a, t0); sx, sy = int(math.floor(s0[1])), feet(s0[2])
            goal = goal_of(kind, args, sx, sy)
            tol = (int(args.get("reach_tiles", 4)) + 1) if kind == "go_near" else 2
            c = dict(base, source="tool", call=kind, args=args, goal=goal)
            if r.get("ok") is False:
                why = r.get("reason", "")
                c.update(start=[sx, sy], end=[sx, sy], secs=0.0, reached=False, outcome="refused_busy" if "busy" in why else "refused", message=why[:300])
            else:
                c.update(follow(a, t0, kind, ACT_NAMES[kind], goal, tol)); c["message"] = None
            calls.append(c)
        elif tool == "run_script":
            sname = (e.get("args") or {}).get("name"); sargs = (e.get("args") or {}).get("args") or {}
            if sname not in SCRIPTS: continue
            s0 = at(a, t0); sx, sy = int(math.floor(s0[1])), feet(s0[2])
            goal = None
            if sname == "go_to":
                p = sargs.get("place")
                if isinstance(p, str) and re.match(r"^\s*-?\d+\s*,\s*-?\d+\s*$", p): p = [int(v) for v in p.split(",")]
                goal = [int(p[0]), int(p[1])] if isinstance(p, list) and len(p) == 2 else None
            elif sname == "climb_out" and sargs.get("y") is not None: goal = [sx, int(sargs["y"])]
            c = dict(base, source="script", call="script:" + sname, args=sargs, goal=goal, start=[sx, sy])
            if isinstance(r, dict) and r.get("status") not in (None, "running"):
                c.update(end=[sx, sy], secs=0.0, reached=False, outcome="refused", message=json.dumps(r)[:300]); calls.append(c); continue
            if "error" in r or r.get("ok") is False:
                c.update(end=[sx, sy], secs=0.0, reached=False, outcome="refused", message=json.dumps(r)[:300]); calls.append(c); continue
            end = None
            for ev in events[a]:
                if ev["tick"] >= t0 and ev["kind"] in ("script_done", "script_stuck", "script_cancelled", "script_died") and (ev.get("data") or {}).get("name") == sname:
                    end = ev; break
            et = end["tick"] if end else (samples[a][-1][0])
            se = at(a, et); fx, fy = int(math.floor(se[1])), feet(se[2])
            run_s = [s for s in after(a, t0) if s[0] <= et]
            spells = 0; cur = 0; anchor = (s0[1], s0[2]); path = 0.0; px, py = s0[1], s0[2]
            for s in run_s:
                dd = math.hypot(s[1] - px, s[2] - py)
                if dd < 6: path += dd
                px, py = s[1], s[2]
                if math.hypot(s[1] - anchor[0], s[2] - anchor[1]) <= 1.0: cur += 1
                else:
                    if cur >= 4: spells += 1
                    cur = 0; anchor = (s[1], s[2])
            if cur >= 4: spells += 1
            reached = goal is not None and abs(fx - goal[0]) <= 4 and abs(fy - goal[1]) <= 4
            if sname == "climb_out" and goal is not None: reached = fy <= goal[1] + 1
            if goal is None:   # explore and mine_until run to a stop condition; return_home and climb_out must end done before their time runs out
                reached = bool(end) and end["kind"] == "script_done" and (sname in ("explore", "mine_until", "gather") or "stop condition: time limit" not in end.get("text", ""))
            oc = {"script_done": "done", "script_stuck": "stuck", "script_cancelled": "cancelled", "script_died": "died"}.get(end["kind"], "?") if end else "unended"
            c.update(end=[fx, fy], secs=round((et - t0) / 60.0, 1), reached=reached, outcome=oc, message=(end or {}).get("text", "")[:300], path_tiles=round(path, 1), stuck_spells=spells)
            calls.append(c)
        elif tool == "queue":
            steps = (e.get("args") or {}).get("steps") or []
            mv = [(i, s) for i, s in enumerate(steps) if s.get("action") in QUEUE_MOVES]
            if not mv: continue
            end = None
            for ev in events[a]:
                if ev["tick"] >= t0 and ev["kind"] in ("script_done", "script_stuck", "script_cancelled", "script_died") and (ev.get("data") or {}).get("name") == "queue":
                    end = ev; break
            et = end["tick"] if end else t0 + 600
            # the queue's body actions, in order, from the samples
            segs = []; cur = None
            for s in after(a, t0):
                if s[0] > et + 30: break
                act = s[5] if s[6] == "queue" else ""
                if cur and act == cur[0]: cur[2] = s
                else:
                    if cur: segs.append(cur)
                    cur = [act, s, s] if act else None
            if cur: segs.append(cur)
            stuck_step = None
            if end and end["kind"] == "script_stuck":
                m = re.search(r"step (\d+) of \d+ \((\w+)", end.get("text", ""))
                if m: stuck_step = int(m.group(1)) - 1
            si = 0
            for i, s in mv:
                kind = s["action"]; names = ACT_NAMES[kind]
                while si < len(segs) and segs[si][0] not in names and segs[si][0] not in ("mine", "place", "craft", "cut_plant", "interact", "harvest", "put_in_chest", "use_item", "face"): si += 1
                seg = None
                if si < len(segs) and segs[si][0] in names: seg = segs[si]; si += 1
                if seg is None and stuck_step != i: continue           # never ran (the queue stopped before it, or it ended within a sample)
                st_tick = (seg[1][0] - 15) if seg else (end["tick"] if end else t0)
                s0 = at(a, st_tick - 1); sx, sy = int(math.floor(s0[1])), feet(s0[2])
                goal = goal_of(kind, s, sx, sy)
                c = dict(base, tick=st_tick, source="queue", call=kind, args={k: v for k, v in s.items() if k != "action"}, goal=goal, start=[sx, sy])
                if seg is None:
                    c.update(end=[sx, sy], secs=0.0, reached=False, outcome="refused", message=end.get("text", "")[:300])
                else:
                    se = after(a, seg[2][0])[:1] or [seg[2]]; fs = se[0]; fx, fy = int(math.floor(fs[1])), feet(fs[2])
                    tol = 2 if kind != "go_near" else int(s.get("reach_tiles", 4)) + 1
                    reached = goal is not None and abs(fx - goal[0]) <= tol and abs(fy - goal[1]) <= tol
                    if kind == "build_up": reached = sy - fy >= max(1, (sy - goal[1]) - 1)
                    failed_here = stuck_step == i
                    c.update(end=[fx, fy], secs=round((fs[0] - st_tick) / 60.0, 1), reached=reached, outcome=("stuck" if failed_here else ("done" if reached or goal is None else "ended_short")),
                             message=end.get("text", "")[:300] if failed_here else None)
                calls.append(c)
    return hdr, calls


def main():
    os.makedirs(A.out, exist_ok=True)
    all_calls = []; cases = []; terrain = []
    for name, d, rd in runs():
        hdr, calls = extract(name, d, rd)
        world = os.path.join(d, "world", "AdaCmp.wld")
        # the view record: kit and gear, and the tiles, at each call's tick
        calls.sort(key=lambda c: c["tick"])
        v = View(os.path.join(rd, "view.jsonl"))
        for c in calls:
            v.advance(c["tick"])
            kit, wear = v.kit(c["agent"]); c["kit"] = kit; c["wear"] = wear
            c["world"] = world; c["spawn"] = hdr.get("spawn") if hdr else None
            gx, gy = (c["goal"] or c["start"])
            c["_box"] = [min(c["start"][0], gx) - 24, max(c["start"][0], gx) + 24, min(c["start"][1], gy) - 20, max(c["start"][1], gy) + 12]
            if c["source"] != "tool" or c["call"] not in NUDGES:
                b = c["_box"]
                if b[1] - b[0] <= 220 and b[3] - b[2] <= 160: c["_terrain"] = v.box(*b)
        all_calls += calls
        # fold near-identical repeats: same run and call kind, start and goal within --fold tiles
        reps = []
        for c in calls:
            replay = c["outcome"] not in ("refused_busy",) and not (c["call"] in NUDGES) and not (c["source"] == "script" and c["call"][7:] not in REPLAY_SCRIPTS)
            if not replay: continue
            hit = None
            for r in reps:
                if r["call"] == c["call"] and abs(r["start"][0] - c["start"][0]) <= A.fold and abs(r["start"][1] - c["start"][1]) <= A.fold and \
                   ((r["goal"] is None and c["goal"] is None) or (r["goal"] and c["goal"] and abs(r["goal"][0] - c["goal"][0]) <= A.fold and abs(r["goal"][1] - c["goal"][1]) <= A.fold)):
                    hit = r; break
            if hit: hit["count"] += 1; hit["originals"].append([c["agent"], c["tick"], c["outcome"], c["secs"], c["reached"]]); continue
            r = dict(c); r["count"] = 1; r["originals"] = [[c["agent"], c["tick"], c["outcome"], c["secs"], c["reached"]]]
            reps.append(r)
        for i, r in enumerate(reps):
            r["id"] = f"{name}-{i:03d}"
            if "_terrain" in r: terrain.append({"id": r["id"], "box": r["_box"], "pal": {str(k): n for k, n in v.pal.items()}, "rows": r.pop("_terrain")})
            r.pop("_box", None)
            cases.append(r)
        for c in calls: c.pop("_terrain", None); c.pop("_box", None)
        print(f"{name}: {len(calls)} movement calls, {len(reps)} cases", file=sys.stderr)
    with open(os.path.join(A.out, "cases.jsonl"), "w") as f:
        for c in cases:
            keep = {k: c[k] for k in ("id", "run", "agent", "tick", "source", "call", "args", "start", "goal", "kit", "wear", "outcome", "reached", "secs", "end", "message", "path_tiles", "stuck_spells", "cut_by", "count", "originals", "world", "spawn") if k in c}
            f.write(json.dumps(keep, separators=(",", ":")) + "\n")
    with gzip.open(os.path.join(A.out, "calls.jsonl.gz"), "wt") as f:
        for c in all_calls: f.write(json.dumps(c, separators=(",", ":")) + "\n")
    with gzip.open(os.path.join(A.out, "terrain.jsonl.gz"), "wt") as f:
        for t in terrain: f.write(json.dumps(t, separators=(",", ":")) + "\n")
    from collections import Counter
    print("calls by kind:", dict(Counter(c["call"] for c in all_calls)), file=sys.stderr)
    print("calls by outcome:", dict(Counter(c["outcome"] for c in all_calls)), file=sys.stderr)
    print("cases:", len(cases), dict(Counter(c["call"] for c in cases)), file=sys.stderr)


if __name__ == "__main__":
    main()
