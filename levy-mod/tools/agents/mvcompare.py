"""mvcompare.py base.jsonl after.jsonl: totals per group on the trials both runs have (by label and trial), with each run's own expectation and with the base expectation, the trials whose pass or reach changed, and the trials only the after run has. Pass rule = mvreport.py's."""
import json, sys
def fix(r):
    e = r.get("end") or [None, None]
    if r["tool"] == "script:climb_out" and e[1] is not None: r["reached"] = e[1] <= r["goal"][1] + 1 and not (r.get("deaths") or 0)
    if r["tool"] == "body_build_up" and e[1] is not None: r["reached"] = e[1] <= r["start"][1] - ((r.get("args") or {}).get("tiles", 9) - 1)
    if r["tool"] == "body_hold" and r.get("max_feet_y") is not None: r["reached"] = r["max_feet_y"] <= r["start"][1] + 1 and not (r.get("deaths") or 0)
    return r
def ok(r, e=None):
    e = e or r.get("expect", "either")
    if e == "refuse": return not r["reached"] and r["ended"] in ("refused", "done", "script_stuck") and not (r.get("deaths") or 0)
    if e == "either": return not (r.get("deaths") or 0) and (r["reached"] or r["ended"] in ("refused", "done", "script_stuck", "script_done"))
    return r["reached"] and not (r.get("deaths") or 0)
def load(p):
    rows = [fix(json.loads(l)) for l in open(p) if l.strip()]
    return {(r["label"], r["trial"]): r for r in rows}
b = load(sys.argv[1]); n = load(sys.argv[2])
common = [k for k in b if k in n]
def grp(k):
    l = k[0]
    if l.startswith("walk"): return "walkable pairs"
    if l.startswith("real-"): return "real scripts"
    if l.startswith("real"): return "real go"
    return "course"
G = {}
for k in common:
    g = grp(k); G.setdefault(g, []).append(k)
def tot(rows, oldexp=None):
    return (sum(ok(r, (oldexp or {}).get((r["label"], r["trial"]))) for r in rows), sum(bool(r["reached"]) for r in rows), sum((r.get("deaths") or 0) for r in rows),
            sum((r.get("stuck_spells") or 0) for r in rows), sum(r["ended"] == "timeout" for r in rows), round(sum(r["secs"] for r in rows)))
oldexp = {k: b[k].get("expect") for k in common}
print(f"{'group':16} {'n':>4}  passed(own expect) b->a   passed(base expect) b->a   reached b->a   deaths b->a   stuck b->a   timeouts b->a   secs b->a")
allb, alla = [], []
for g, ks in list(G.items()) + [("ALL", common)]:
    tb = tot([b[k] for k in ks]); ta = tot([n[k] for k in ks]); ta2 = tot([n[k] for k in ks], oldexp)
    print(f"{g:16} {len(ks):>4}  {tb[0]:>4} -> {ta[0]:<4}             {tb[0]:>4} -> {ta2[0]:<4}             {tb[1]:>3} -> {ta[1]:<4}   {tb[2]:>3} -> {ta[2]:<4}  {tb[3]:>4} -> {ta[3]:<4} {tb[4]:>3} -> {ta[4]:<4}      {tb[5]:>5} -> {ta[5]}")
print("\nchanged:")
for k in common:
    ob, oa = ok(b[k]), ok(n[k])
    if ob != oa or b[k]["reached"] != n[k]["reached"]:
        print(f"  {k[0]:22} {k[1]:16} {'OK ' if ob else 'BAD'}->{'OK ' if oa else 'BAD'} R {int(b[k]['reached'])}->{int(n[k]['reached'])}  exp {b[k].get('expect')}->{n[k].get('expect')} :: {(n[k].get('text') or '')[:200]}")
new = [k for k in n if k not in b]
print(f"\nnew trials ({len(new)}): passed {sum(ok(n[k]) for k in new)}, reached {sum(bool(n[k]['reached']) for k in new)}, deaths {sum((n[k].get('deaths') or 0) for k in new)}")
for k in new:
    r = n[k]; print(f"  {'OK ' if ok(r) else 'BAD'} {k[0]:22} {k[1]:16} R={int(r['reached'])} {r['ended']:12} {r['secs']:6}s path={r.get('path_tiles')}/{r.get('straight')} :: {(r.get('text') or '')[:220]}")
