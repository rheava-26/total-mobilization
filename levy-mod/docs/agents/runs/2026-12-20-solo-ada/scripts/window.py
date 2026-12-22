#!/usr/bin/env python3
"""Timestamped facts per partial run, for matching against the 12-05 baseline's timestamps. window.py p1 p2 ... -> window.json + table on stdout."""
import glob, json, re, sys, collections
def hms(t): s = int(t / 60); return f"{s//3600}:{s%3600//60:02d}:{s%60:02d}"
CUTS = {"42": 42 * 3600, "44": 44 * 3600}
res = {}
for p in sys.argv[1:]:
    run = sorted(glob.glob(f"/home/user/solo/{p}/out/run-*"))[0]
    S, E, D = [], [], []
    for l in open(f"{run}/run.jsonl"):
        try: d = json.loads(l)
        except Exception: continue
        {"s": S, "e": E, "d": D}.get(d.get("t"), []).append(d)
    o = {"end": hms(S[-1]["tick"])}
    txt = lambda d: (d.get("result") or "") if d.get("t") == "d" else (d.get("text") or "")
    valid = [x["tick"] for x in D + E if re.search(r'housing: valid housing|\\"valid\\":true|"valid": ?true', txt(x))]
    o["house_valid"] = hms(min(valid)) if valid else None
    lives = [x["tick"] for x in D if "now lives" in txt(x)]
    o["npc_moved_in"] = hms(min(lives)) if lives else None
    o["deaths"] = [hms(e["tick"]) for e in E if e["kind"] == "death"]
    for k, c in CUTS.items():
        ys = [a[2] for s in S if s["tick"] <= c for a in s["a"] if a[2] is not None]
        o[f"deepest_by_{k}"] = round(max(ys)) if ys and S[-1]["tick"] >= c else None
        o[f"deaths_by_{k}"] = sum(1 for e in E if e["kind"] == "death" and e["tick"] <= c) if S[-1]["tick"] >= c else None
        o[f"def_at_{k}"] = next((a[11] for s in reversed(S) if s["tick"] <= c for a in s["a"]), None)
    ys = [(a[2], s["tick"]) for s in S for a in s["a"] if a[2] is not None]
    dmax = max(ys); o["deepest"] = round(dmax[0]); o["deepest_at"] = hms(dmax[1])
    first550 = next((t for y, t in ys if y >= 550), None); o["first_below_550"] = hms(first550) if first550 else None
    # ascents: from a dive (y >= 550) back to the surface (y <= 412): time from the deepest point of that dive to the surface
    asc, lo, lot, below = [], None, None, False
    for y, t in ys:
        if y >= 550: below = True
        if below and (lo is None or y > lo): lo, lot = y, t
        if below and y <= 412: asc.append({"from_y": round(lo), "left_deepest": hms(lot), "surface_at": hms(t), "game_s": round((t - lot) / 60)}); below, lo = False, None
    o["ascents"] = asc
    o["still_below_at_end"] = (round(ys[-1][0]) if below else None)
    chests = [e for e in E if e["kind"] == "chest_found"]
    o["chests_seen"] = len(chests)
    loot = [x for x in D if x["tool"] in ("chest_take", "chest_loot", "body_open_chest", "loot_chest") or "took" in txt(x)[:60].lower()]
    o["first_loot_call"] = hms(loot[0]["tick"]) if loot else None
    st = [(e["tick"], e["text"]) for e in E if e["kind"] == "script_stuck"]
    o["script_stuck_by_44"] = sum(1 for t, _ in st if t <= CUTS["44"])
    res[p] = o
json.dump(res, open("/home/user/solo/window.json", "w"), indent=1)
for p, o in res.items(): print(p, json.dumps(o)[:900])
