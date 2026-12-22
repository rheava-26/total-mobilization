#!/usr/bin/env python3
"""Overlap measure: how much of each agent action's time the body spent under one of Levy's own AI systems instead of the action.

    overlap_measure.py RUN.jsonl[.gz] [RUN2 ...] [--view VIEW.jsonl.gz ...] [--json out.json] [--label name]

Reads the run recorder's rows (see tools/agents/viewer/FORMAT.md):
  "s"  body samples every 30 ticks: [id, x, y, hp, hpmax, state, action, script, target, mana, manamax, defense, dead, scriptProgress]
  "e"  events (action_done / action_failed with the reason, script_*, death, hit)
  "d"  decisions (the agent's tool calls)
An action instance is a run of consecutive samples of one agent with the same body action (a gap over 2 s ends it). Per instance it counts
the samples by the Levy state the body was in (Follow = the action walks it, Idle = the action holds it or nothing runs, Engage = the combat
AI holds a target, Shaken / Routed = fear, Resupply / Haul = Levy's errands, SearchDestroy / FreeRein = a Levy hunt, '' = dead), the samples a
script spent suspended "fighting", the stuck spells (the body within 1 tile for 10 s or more while the action runs), and the outcome (the
action_done / action_failed event of a hand call). With --view the view record's nearby-things rows give, per sample, whether a hostile
shot (kind 5) or an enemy (kind 0/1) was within 12 tiles (for the dodge and threat columns). Standard library only.
"""
import argparse, bisect, gzip, json, math, re, sys
from collections import Counter, defaultdict

SAMPLE_S = 0.5   # 30 ticks
WALKERS = {"go_to", "go_near", "dig_to", "build_up", "bridge_to", "climb_rope", "walk", "mine", "mine_vein", "place", "dig_hold"}


def opener(p):
    return gzip.open(p, "rt") if p.endswith(".gz") else open(p)


def load(path):
    samples = defaultdict(list); events = defaultdict(list); decisions = defaultdict(list); hdr = None
    with opener(path) as f:
        for l in f:
            try: o = json.loads(l)
            except Exception: continue
            t = o.get("t")
            if t == "header": hdr = o
            elif t == "s":
                for a in o["a"]:
                    if a[1] is None: continue
                    samples[a[0]].append(dict(tick=o["tick"], x=a[1], y=a[2], hp=a[3], hpmax=a[4], state=a[5], action=a[6], script=a[7], target=a[8],
                                             dead=(a[12] if len(a) > 12 else 0), prog=(a[13] if len(a) > 13 else ""),
                                             ovb=(a[14] if len(a) > 14 else None), ovm=(a[15] if len(a) > 15 else None)))
            elif t == "e": events[o.get("agent")].append(o)
            elif t == "d": decisions[o.get("agent")].append(o)
    return hdr, samples, events, decisions


def load_view(path, agents):
    """per agent: sorted ticks and the nearby-things list of the 'en' rows (written only when they change)."""
    near = defaultdict(lambda: ([], []))
    with opener(path) as f:
        for l in f:
            if '"en"' not in l[:40]: continue
            try: o = json.loads(l)
            except Exception: continue
            if o.get("t") != "en": continue
            ts, vs = near[o.get("a")]; ts.append(o.get("tick")); vs.append(o.get("e") or [])
    return near


def view_at(near, a, s):
    """(a hostile shot within 12 tiles, an enemy within 12 tiles, nearest enemy in tiles) at sample s, from the last 'en' row at or before it."""
    ts, vs = near.get(a, ([], []))
    i = bisect.bisect_right(ts, s["tick"]) - 1
    if i < 0: return (False, False, 999.0)
    shot = enemy = False; nearest = 999.0
    for e in vs[i]:
        d = math.hypot(e[2] / 10.0 - s["x"], e[3] / 10.0 - s["y"])
        if e[0] == 5 and d <= 12: shot = True
        if e[0] in (0, 1):
            nearest = min(nearest, d)
            if d <= 12: enemy = True
    return (shot, enemy, nearest)


def instances(samples):
    """consecutive samples with the same non-empty action (or, with no action, the same non-empty script): (kind, name, [samples])."""
    out = []
    for a, ss in samples.items():
        cur = None
        for s in ss:
            key = ("act", s["action"]) if s["action"] else (("scr", s["script"]) if s["script"] else None)
            if cur and key == cur[1] and s["tick"] - cur[2][-1]["tick"] <= 120:
                cur[2].append(s); continue
            if cur: out.append(cur)
            cur = (a, key, [s]) if key else None
        if cur: out.append(cur)
    return out


def stuck_spells(run, need=20):
    """spells of >= need samples (10 s) with the body within 1 tile of the spell's first sample; returns [(i0, i1)]"""
    spells = []; i = 0
    while i < len(run):
        j = i
        while j + 1 < len(run) and math.hypot(run[j + 1]["x"] - run[i]["x"], run[j + 1]["y"] - run[i]["y"]) <= 1.0: j += 1
        if j - i + 1 >= need: spells.append((i, j)); i = j + 1
        else: i += 1
    return spells


def outcome_of(events, a, name, t0, t1):
    for e in events[a]:
        if e["kind"] in ("action_done", "action_failed") and t0 - 5 <= e["tick"] <= t1 + 90 and (e.get("data") or {}).get("action") == "body_" + name:
            return e
    return None


def classify_fail(reason):
    r = reason or ""
    if "no headway" in r: return "no headway"
    if "found no way" in r: return "no way"
    if "could not get past" in r: return "could not get past"
    if "cannot get onto the next step" in r: return "dig next step"
    if "timed out" in r: return "timed out"
    if r.startswith("no path") or "no way on foot" in r: return "no path"
    return "other"


def main():
    P = argparse.ArgumentParser()
    P.add_argument("runs", nargs="+")
    P.add_argument("--view", nargs="*", default=[])
    P.add_argument("--json")
    P.add_argument("--label", default="")
    A = P.parse_args()
    tot = defaultdict(Counter)          # per action kind: counters
    fails = defaultdict(Counter)        # per action kind: failure class -> count, split by engaged
    scr = defaultdict(Counter)          # per script: counters
    rows = []                           # the instances, for the json
    eng_fail_examples = []
    for ri, path in enumerate(A.runs):
        hdr, samples, events, decisions = load(path)
        near = load_view(A.view[ri], samples.keys()) if ri < len(A.view) else None
        for a, key, run in instances(samples):
            kind, name = key
            live = [s for s in run if s["state"] and not s["dead"]]
            st = Counter(s["state"] for s in live)
            n = len(run); secs = n * SAMPLE_S
            eng = st.get("Engage", 0)
            fought = sum(1 for s in run if s["prog"].startswith("fighting;"))
            dead = n - len(live)
            other = sum(v for k, v in st.items() if k not in ("Follow", "Idle", "Engage"))
            spells = stuck_spells(run)
            stuck = sum(j - i + 1 for i, j in spells)
            stuck_eng = sum(1 for i, j in spells for s in run[i:j + 1] if s["state"] == "Engage")
            shots = enem = 0
            if near is not None:
                for s in run:
                    sh, en, _ = view_at(near, a, s)
                    shots += sh; enem += en
            if kind == "act":
                c = tot[name]
                c["inst"] += 1; c["samples"] += n; c["engage"] += eng; c["dead"] += dead; c["other"] += other; c["fighting"] += fought
                c["stuck"] += stuck; c["stuck_eng"] += stuck_eng; c["shot_near"] += shots; c["enemy_near"] += enem
                for k, v in st.items():
                    if k not in ("Follow", "Idle", "Engage"): c["state:" + k] += v
                for s in run:
                    if s.get("ovb"): c["brain:" + s["ovb"]] += 1
                    if s.get("ovm"): c["move:" + s["ovm"]] += 1
                if eng: c["inst_eng"] += 1
                hand = all(not s["script"] for s in run)
                if hand:
                    ev = outcome_of(events, a, name, run[0]["tick"], run[-1]["tick"])
                    c["hand"] += 1
                    if eng: c["hand_eng"] += 1
                    if ev is not None:
                        ok = ev["kind"] == "action_done"
                        c["ended"] += 1; c["ok"] += ok
                        if eng: c["ended_eng"] += 1; c["ok_eng"] += ok
                        if not ok:
                            fc = classify_fail((ev.get("data") or {}).get("reason", ev.get("text", "")))
                            # the 8 s before the failure: was the combat AI holding the body?
                            last8 = [s for s in run if s["tick"] >= ev["tick"] - 8 * 60]
                            e8 = sum(1 for s in last8 if s["state"] == "Engage")
                            held = e8 >= max(1, len(last8) // 2)
                            fails[name][(fc, "held" if held else ("some" if eng else "free"))] += 1
                            if held and len(eng_fail_examples) < 40:
                                eng_fail_examples.append(dict(run=A.label or path.split("/")[-1][:40], agent=a, action=name, tick=ev["tick"], why=fc,
                                                              reason=(ev.get("data") or {}).get("reason", "")[:160], engage_s=eng * SAMPLE_S, secs=secs,
                                                              at=[run[-1]["x"], run[-1]["y"]], target=run[-1]["target"]))
                rows.append(dict(agent=a, action=name, tick=run[0]["tick"], secs=secs, engage_s=eng * SAMPLE_S, stuck_s=stuck * SAMPLE_S, script=run[0]["script"]))
            else:
                c = scr[name]
                c["inst"] += 1; c["samples"] += n; c["engage"] += eng; c["dead"] += dead; c["fighting"] += fought; c["stuck"] += stuck; c["stuck_eng"] += stuck_eng
                c["shot_near"] += shots; c["enemy_near"] += enem
                for k, v in st.items():
                    if k not in ("Follow", "Idle", "Engage"): c["state:" + k] += v
    # ---- report
    def s_(x): return f"{x * SAMPLE_S:.0f}"
    print(f"# overlap measure {A.label}\n")
    print("Body actions (s = seconds; engage = the sample's Levy state was Engage while the action ran):\n")
    print("| action | inst | secs | engage s | engage % | inst w/ engage | stuck s | stuck in engage s | shot near s | enemy near s | other states | hand calls ended | ok | ended w/ engage | ok w/ engage |")
    print("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|")
    for name, c in sorted(tot.items(), key=lambda kv: -kv[1]["samples"]):
        oth = ", ".join(f"{k[6:]} {v * SAMPLE_S:.0f}" for k, v in c.items() if k.startswith("state:"))
        pct = 100.0 * c["engage"] / max(1, c["samples"])
        print(f"| {name} | {c['inst']} | {s_(c['samples'])} | {s_(c['engage'])} | {pct:.1f} | {c['inst_eng']} | {s_(c['stuck'])} | {s_(c['stuck_eng'])} | {s_(c['shot_near'])} | {s_(c['enemy_near'])} | {oth or '-'} | {c['ended']} | {c['ok']} | {c['ended_eng']} | {c['ok_eng']} |")
    T = Counter()
    for c in tot.values(): T.update(c)
    print(f"| **all** | {T['inst']} | {s_(T['samples'])} | {s_(T['engage'])} | {100.0 * T['engage'] / max(1, T['samples']):.1f} | {T['inst_eng']} | {s_(T['stuck'])} | {s_(T['stuck_eng'])} | {s_(T['shot_near'])} | {s_(T['enemy_near'])} | | {T['ended']} | {T['ok']} | {T['ended_eng']} | {T['ok_eng']} |")
    if any(k.startswith("brain:") for k in T):
        print("\nWho decided the body's goal while each action ran (run recorder `brain`, 12-22 on), and what moved it instead of the walk (`move`), seconds:\n")
        bk = sorted({k for c in tot.values() for k in c if k.startswith("brain:")}); mk = sorted({k for c in tot.values() for k in c if k.startswith("move:")})
        print("| action | " + " | ".join(k[6:] for k in bk) + " | " + " | ".join("moved: " + k[5:] for k in mk) + " |")
        print("|---|" + "---|" * (len(bk) + len(mk)))
        for name, c in sorted(tot.items(), key=lambda kv: -kv[1]["samples"]):
            print(f"| {name} | " + " | ".join(s_(c[k]) for k in bk) + " | " + " | ".join(s_(c[k]) for k in mk) + " |")
    print("\nScripts with no body action running (the script between actions, or suspended):\n")
    print("| script | secs | engage s | suspended 'fighting' s | stuck s | stuck in engage s | other states |")
    print("|---|---|---|---|---|---|---|")
    for name, c in sorted(scr.items(), key=lambda kv: -kv[1]["samples"]):
        oth = ", ".join(f"{k[6:]} {v * SAMPLE_S:.0f}" for k, v in c.items() if k.startswith("state:"))
        print(f"| {name} | {s_(c['samples'])} | {s_(c['engage'])} | {s_(c['fighting'])} | {s_(c['stuck'])} | {s_(c['stuck_eng'])} | {oth or '-'} |")
    print("\nFailed hand calls by reason and by who held the body in the 8 s before the failure (held = Engage in half or more of those samples; some = Engage earlier in the call; free = never):\n")
    print("| action | reason | held | some | free |")
    print("|---|---|---|---|---|")
    for name, c in sorted(fails.items()):
        for fc in sorted({k[0] for k in c}):
            print(f"| {name} | {fc} | {c[(fc, 'held')]} | {c[(fc, 'some')]} | {c[(fc, 'free')]} |")
    if eng_fail_examples:
        print("\nFailures with the combat AI holding the body (first 40):\n")
        for e in eng_fail_examples: print("-", json.dumps(e))
    if A.json:
        with open(A.json, "w") as f: json.dump(dict(actions={k: dict(v) for k, v in tot.items()}, scripts={k: dict(v) for k, v in scr.items()},
                                                 fails={k: {f"{a}|{b}": n for (a, b), n in v.items()} for k, v in fails.items()}, held_examples=eng_fail_examples), f, indent=1)


if __name__ == "__main__":
    main()
