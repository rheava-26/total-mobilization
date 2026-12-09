#!/usr/bin/env python3
"""Real-move benchmark report: per-category numbers for one or two result sets, and the worst real cases.

    realmoves_report.py RESULTS_DIR_A [RESULTS_DIR_B] [--worst 15] [--cases realmoves/cases.jsonl]

A results dir holds <run>.jsonl files written by run_bench.sh (one JSON line per trial, agentlink_test.py --only-realmove).
With two dirs, every table shows A -> B on the cases both ran. Standard library only.
"""
import argparse, glob, json, os, re
from collections import Counter, defaultdict

P = argparse.ArgumentParser()  # A and B: results dirs or .jsonl(.gz) files
P.add_argument("a"); P.add_argument("b", nargs="?")
P.add_argument("--worst", type=int, default=15)
P.add_argument("--cases", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "realmoves", "cases.jsonl"))
P.add_argument("--json", default="", help="also write the summary as JSON here")
A = P.parse_args()


def load(d):
    """a results dir (<run>.jsonl files) or one .jsonl / .jsonl.gz file"""
    import gzip
    rows = {}
    files = sorted(glob.glob(os.path.join(d, "*.jsonl"))) if os.path.isdir(d) else [d]
    for f in files:
        for l in (gzip.open(f, "rt") if f.endswith(".gz") else open(f)):
            r = json.loads(l); rows[r["label"]] = r
    return rows


def oracle(r): return (r.get("oracle") or {}).get("label") or ("-" if r.get("goal") else "no goal")


def msg_class(r):
    """What the end text says, in a few classes (the movement's own words)."""
    t = (r.get("text") or "").lower(); e = r.get("ended")
    if e == "skipped": return "skipped (start in blocks)"
    if (r.get("deaths") or 0) > 0: return "died"
    if r.get("reached"): return "ok"
    if e == "timeout": return "timeout (still busy)"
    if "stop condition: time limit" in t: return "time limit (not there)"
    if "busy" in t: return "refused: busy"
    if "gave up after" in t and "steps" in t: return "dig gave up (step limit)"
    if "dig stuck" in t or "cannot get onto the next step" in t: return "dig stuck (next step)"
    if "under water" in t or "water column" in t: return "dig stopped at water"
    if "can't get within reach" in t or "while placing" in t: return "build_up could not place"
    if "not standable" in t: return "bridge end not standable"
    if "route planner found no way" in t: return "no path"
    if "dig is blocked" in t or "stands in the bridge" in t or "blocked by" in t: return "blocked by a tile"
    if "no way on foot" in t or "no path" in t or "cannot reach" in t: return "no path"
    if "could not get past" in t or "stuck at" in t: return "stuck on the way"
    if "no progress" in t: return "script: no progress"
    if "drop" in t or "fall" in t: return "refused: drop"
    if "no floor" in t: return "refused: no floor"
    if e == "refused": return "refused: other"
    if t.startswith("ok") or "arrived" in t or "done" in t: return "ended short of the goal"
    return "failed: other"


def tot(rs):
    n = len(rs)
    if not n: return {"n": 0}
    return {"n": n, "reached": sum(bool(r.get("reached")) for r in rs), "deaths": sum(r.get("deaths") or 0 for r in rs), "falls": sum(r.get("falls") or 0 for r in rs),
            "fall_dmg": sum(r.get("fall_damage") or 0 for r in rs), "stuck_spells": sum(r.get("stuck_spells") or 0 for r in rs), "timeouts": sum(r.get("ended") == "timeout" for r in rs),
            "refused": sum(r.get("ended") == "refused" for r in rs), "skipped": sum(r.get("ended") == "skipped" for r in rs), "secs": round(sum(r.get("secs") or 0 for r in rs)),
            "weighted": f"{sum((r.get('count') or 1) for r in rs if r.get('reached'))}/{sum((r.get('count') or 1) for r in rs)}"}


def fmt(t):
    if not t.get("n"): return "-"
    return f"{t['reached']}/{t['n']} reached (calls {t['weighted']}), deaths {t['deaths']}, falls {t['falls']} ({t['fall_dmg']} dmg), stuck spells {t['stuck_spells']}, timeouts {t['timeouts']}, refused {t['refused']}, {t['secs']} s"


def orig_tot(rs):
    """the same cases as they went in the real run (the representative call; reached = ended at the goal, or a goal-less script ended done)"""
    n = len(rs)
    return f"{sum(bool(r['orig']['reached']) for r in rs)}/{n} reached in the run"


ra = load(A.a); rb = load(A.b) if A.b else {}
keys = sorted(set(ra) & set(rb)) if rb else sorted(ra)
nm = lambda p: os.path.basename(p.rstrip("/")).replace(".jsonl.gz", "").replace(".jsonl", "")
la, lb = nm(A.a), (nm(A.b) if A.b else "")
summary = {"a": la, "b": lb, "cases": len(keys), "tables": {}}


def table(title, keyf):
    print(f"\n## {title}\n")
    groups = defaultdict(list)
    for k in keys: groups[keyf(ra[k])].append(k)
    tab = {}
    for g in sorted(groups, key=lambda g: (-len(groups[g]), str(g))):
        ks = groups[g]; ta = tot([ra[k] for k in ks]); tb = tot([rb[k] for k in ks]) if rb else None
        tab[str(g)] = {"a": ta, "b": tb, "orig": orig_tot([ra[k] for k in ks])}
        print(f"- **{g}** ({len(ks)} cases; {orig_tot([ra[k] for k in ks])})")
        print(f"  - {la}: {fmt(ta)}")
        if rb: print(f"  - {lb}: {fmt(tb)}")
    summary["tables"][title] = tab


print(f"# Real-move benchmark: {la}" + (f" vs {lb}" if lb else "") + f" ({len(keys)} cases)")
print(f"\n- **all** {la}: {fmt(tot([ra[k] for k in keys]))}")
if rb: print(f"- **all** {lb}: {fmt(tot([rb[k] for k in keys]))}")
print(f"- the same cases in the real runs: {orig_tot([ra[k] for k in keys])}")
table("By call", lambda r: r["trial"])
table("By oracle label (the kit of that moment)", oracle)
table("By run", lambda r: r["run"])
table("By call x oracle (body moves with a goal)", lambda r: f"{r['trial']} / {oracle(r)}" if not r["trial"].startswith("script:") else "scripts")

for lab, rows in ([(la, ra)] + ([(lb, rb)] if rb else [])):
    print(f"\n## End classes, {lab}\n")
    c = Counter(msg_class(rows[k]) for k in keys)
    for m, n in c.most_common(): print(f"- {m}: {n}")
    summary.setdefault("classes", {})[lab] = dict(c)

if rb:
    print("\n## Flips\n")
    up = [k for k in keys if rb[k].get("reached") and not ra[k].get("reached")]; down = [k for k in keys if ra[k].get("reached") and not rb[k].get("reached")]
    print(f"- {la} failed, {lb} reached: {len(up)}: {', '.join(up)}")
    print(f"- {la} reached, {lb} failed: {len(down)}: {', '.join(down)}")
    summary["flips"] = {"up": up, "down": down}

# the worst real cases on the last build: not reached although the oracle says the kit gets there (or a dig with a pickaxe), weighted by how often agents asked it
last = rb or ra; lab = lb or la


def badness(r):
    w = r.get("count") or 1; o = oracle(r)
    feasible = 3 if o == "foot" else 2 if o == "build" else 2 if (o == "dig" or r["trial"] == "dig_to") else 1
    return (feasible * w * (0 if r.get("reached") else 1), (r.get("deaths") or 0), (r.get("stuck_spells") or 0), r.get("secs") or 0)


worst = sorted((k for k in keys if not last[k].get("reached") and last[k].get("ended") != "skipped"), key=lambda k: badness(last[k]), reverse=True)[:A.worst]
print(f"\n## The {len(worst)} worst real cases ({lab})\n")
for k in worst:
    r = last[k]; why = list((r.get("stuck_why") or {}).keys())[:1]
    other = f"; {la}: {'reached' if ra[k].get('reached') else msg_class(ra[k])}" if rb else ""
    print(f"- `{k}` {r['trial']} {r['start']}->{r['goal']} x{r.get('count', 1)}, oracle {oracle(r)}, real run: {r['orig']['outcome']}{other}. {msg_class(r)}: {(r.get('text') or '')[:200]}" + (f" [stuck: {why[0][:120]}]" if why else ""))
summary["worst"] = worst
if A.json:
    with open(A.json, "w") as f: json.dump(summary, f, indent=1)
