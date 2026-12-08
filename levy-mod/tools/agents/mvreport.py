"""Movement lab report: one line per trial, then per-group totals. Usage: mvreport.py base.jsonl [new.jsonl]"""
import json, sys
def fix(r):
    e = r.get("end") or [None, None]
    if r["tool"] == "script:climb_out" and e[1] is not None: r["reached"] = e[1] <= r["goal"][1] + 1 and not (r.get("deaths") or 0)
    if r["tool"] == "body_build_up" and e[1] is not None: r["reached"] = e[1] <= r["start"][1] - ((r.get("args") or {}).get("tiles", 9) - 1)
    if r["tool"] == "body_hold" and r.get("max_feet_y") is not None: r["reached"] = r["max_feet_y"] <= r["start"][1] + 1 and not (r.get("deaths") or 0)
    return r
def load(p):
    rows = [fix(json.loads(l)) for l in open(p) if l.strip()]
    return {(r["label"], r["trial"]): r for r in rows}, rows
def ok(r):
    e = r.get("expect", "either")
    if e == "refuse": return not r["reached"] and r["ended"] in ("refused", "done", "script_stuck") and not (r.get("deaths") or 0)
    if e == "either": return not (r.get("deaths") or 0) and (r["reached"] or r["ended"] in ("refused", "done", "script_stuck", "script_done"))
    return r["reached"] and not (r.get("deaths") or 0)
def short(r):
    if r is None: return "-"
    t = (r.get("text") or "").replace("\n", " ")
    return f"{'OK ' if ok(r) else 'BAD'} R={int(r['reached'])} {r['ended'][:9]:9} {r['secs']:5}s path={r.get('path_tiles')}/{r.get('straight')} f={r.get('falls')}/{r.get('fall_damage')} d={r.get('deaths')} st={r.get('stuck_spells')}x{r.get('stuck_max_ticks')} orc={r.get('oracle')} :: {t[:150]}"
b, brows = load(sys.argv[1])
n, nrows = load(sys.argv[2]) if len(sys.argv) > 2 else ({}, [])
keys = list(dict.fromkeys([(r["label"], r["trial"]) for r in brows] + [(r["label"], r["trial"]) for r in nrows]))
for k in keys:
    print(f"{k[0]:22} {k[1]:18} B: {short(b.get(k))}")
    if n: print(f"{'':41} N: {short(n.get(k))}")
def tot(rows, pred):
    rs = [r for r in rows if pred(r)]
    if not rs: return "0"
    return f"{sum(ok(r) for r in rs)}/{len(rs)} ok, reached {sum(r['reached'] for r in rs)}, deaths {sum((r.get('deaths') or 0) for r in rs)}, falls {sum((r.get('falls') or 0) for r in rs)} ({sum((r.get('fall_damage') or 0) for r in rs)} dmg), stuck spells {sum((r.get('stuck_spells') or 0) for r in rs)}, timeouts {sum(r['ended']=='timeout' for r in rs)}, path/straight {sum((r.get('path_tiles') or 0) for r in rs if r['reached']):.0f}/{sum(r['straight'] for r in rs if r['reached']):.0f}"
for name, pred in [("course", lambda r: not r["label"].startswith("real") and not r["label"].startswith("walk")), ("walkable pairs", lambda r: r["label"].startswith("walk")), ("real go", lambda r: r["label"].startswith("real") and r["trial"] in ("go", "script_go_to")),
                   ("real go oracle-yes", lambda r: r["label"].startswith("real") and r["trial"] in ("go", "script_go_to") and r.get("oracle")),
                   ("real go oracle-no", lambda r: r["label"].startswith("real") and r["trial"] in ("go", "script_go_to") and not r.get("oracle")),
                   ("real scripts", lambda r: r["label"].startswith("real-"))]:
    print(f"{name:20} B: {tot(brows, pred)}")
    if n: print(f"{'':20} N: {tot(nrows, pred)}")
