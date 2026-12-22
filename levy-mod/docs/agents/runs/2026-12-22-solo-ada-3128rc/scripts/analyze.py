#!/usr/bin/env python3
"""Per-run numbers for the solo Ada comparison. analyze.py RUN [RUN...]  (RUN = /home/user/solo/<name>); writes <RUN>/analysis.json and prints a digest.
Sources: out/run-*/run.jsonl (samples, events, decisions), view.jsonl (bag), tmp/levy-agent-a1.*/session-N.stream.jsonl + result.json (tool calls, errors, cost),
realmoves extract (movement call outcomes; run realmoves_extract.py first, --out <RUN>/../rm)."""
import glob, gzip, json, os, re, sys, collections
NAMES = json.load(open("/home/user/solo3128/names.json"))["result"]["item"]
SPELL = 600  # ticks: a stuck spell is >= 10 s of game time within 1 tile while a movement call runs
MOVE_ACTS = {"go_to", "go_near", "dig_to", "build_up", "bridge_to"}
MOVE_SCRIPTS = {"go_to", "go_near", "dig_to", "build_up", "bridge_to", "climb_out", "return_home", "explore", "mine_until"}
def hms(ticks): s = int(ticks / 60); return f"{s//3600}:{s%3600//60:02d}:{s%60:02d}"

def analyze(R):
    name = os.path.basename(R.rstrip("/"))
    run = sorted(glob.glob(f"{R}/out/run-*"))[0]
    S, E, D = [], [], []
    for l in open(f"{run}/run.jsonl"):
        try: d = json.loads(l)
        except Exception: continue
        t = d.get("t")
        if t == "s": S.append(d)
        elif t == "e": E.append(d)
        elif t == "d": D.append(d)
    out = {"run": name}
    last = S[-1]["tick"] if S else 0
    out["ticks"] = last; out["game_min"] = round(last / 3600, 1); out["days"] = round(last / 3600 / 24, 2)
    ys = [(a[2], s["tick"]) for s in S for a in s["a"] if a[2] is not None]
    deep = max(ys) if ys else (None, None)
    out["deepest_y"] = deep[0]; out["deepest_at"] = hms(deep[1]) if deep[1] else None
    out["hp_max_end"] = S[-1]["a"][0][4] if S else None; out["hp_max_max"] = max(a[4] for s in S for a in s["a"])
    out["def_end"] = S[-1]["a"][0][11] if S else None; out["def_max"] = max(a[11] for s in S for a in s["a"])
    # deaths with the hits before them
    deaths = []
    for i, e in enumerate(E):
        if e["kind"] == "death":
            hits = [h["text"] for h in E[max(0, i - 8):i] if h["kind"] in ("hit", "hp_low") and e["tick"] - h["tick"] < 900]
            pos = next(((a[1], a[2]) for s in reversed(S) if s["tick"] <= e["tick"] for a in s["a"]), None)
            deaths.append({"at": hms(e["tick"]), "text": e["text"], "pos": pos, "hits_before": hits[-4:]})
    out["deaths"] = deaths
    ek = collections.Counter(e["kind"] for e in E); out["event_kinds"] = dict(ek)
    stuck = [e for e in E if e["kind"] == "script_stuck"]
    out["script_stuck"] = collections.Counter(e["text"].split(" stuck")[0] for e in stuck)
    out["script_stuck_list"] = [(hms(e["tick"]), e["text"][:220]) for e in stuck]
    scripts = collections.Counter((d["args"] or {}).get("name") for d in D if d["tool"] == "run_script")
    out["scripts_called"] = dict(scripts)
    # housing / NPCs from decision results and events
    house = [(hms(d["tick"]), d["tool"]) for d in D if "valid housing" in (d.get("result") or "").lower() and "not" not in (d.get("result") or "").lower()[:0]]
    out["valid_housing_mentions"] = house[:5]
    out["npc_moved_in"] = [(hms(d["tick"]), re.findall(r"[^\"]{0,60}now lives[^\"]{0,40}", d.get("result") or "")) for d in D if "now lives" in (d.get("result") or "")]
    # bag over time (view.jsonl inv records) -> items ever held; final bag
    bag, gear, ever = {}, [], set()
    vf = f"{run}/view.jsonl"
    if os.path.exists(vf):
        for l in open(vf):
            if '"t":"inv"' not in l[:12]: continue
            d = json.loads(l)
            if d.get("full"): bag = {}
            for slot, it, n, *_ in d.get("set", []):
                if it: bag[slot] = (it, n); ever.add(it)
                else: bag.pop(slot, None)
            if "g" in d: gear = [g for g in d["g"] if g]; ever.update(gear)
    nm = lambda i: NAMES.get(str(i), str(i))
    out["final_bag"] = sorted(f"{nm(i)} x{n}" for i, n in bag.values())
    out["final_gear"] = [nm(g) for g in gear]
    out["pickaxes_ever"] = sorted({nm(i) for i in ever if re.search(r"Pickaxe|Drill|Picksaw", nm(i))})
    # tool calls, errors, cost from the session streams
    H = sorted(glob.glob(f"{R}/tmp/levy-agent-a1.*"))[0]
    calls = collections.Counter(); errs = collections.Counter(); weapons = []; models = collections.Counter(); n_calls = n_err = 0
    pend = {}
    for sf in sorted(glob.glob(f"{H}/session-*.stream.jsonl"), key=lambda p: int(re.findall(r"session-(\d+)", p)[0])):
        for l in open(sf, errors="replace"):
            try: e = json.loads(l)
            except Exception: continue
            m = e.get("message") or {}
            if e.get("type") == "assistant":
                if m.get("model"): models[m["model"]] += 1
                for c in m.get("content") or []:
                    if c.get("type") == "tool_use": pend[c["id"]] = c["name"].replace("mcp__levy__", ""); calls[pend[c["id"]]] += 1; n_calls += 1
            if e.get("type") == "user":
                for c in m.get("content") or [] if isinstance(m.get("content"), list) else []:
                    if c.get("type") != "tool_result": continue
                    t = c.get("content"); t = t if isinstance(t, str) else json.dumps(t)
                    tn = pend.get(c.get("tool_use_id"), "?")
                    if c.get("is_error"): errs[tn] += 1; n_err += 1
                    if tn == "status":
                        w = re.findall(r"weapon ([^\\\n|\"]+?)(?:\\n|\n| \||\")", t)
                        if w: weapons.append(w[0].strip())
    out["tool_calls"] = n_calls; out["errors"] = n_err; out["error_rate_pct"] = round(100 * n_err / max(1, n_calls), 1)
    out["calls_by_tool"] = dict(calls.most_common()); out["errors_by_tool"] = dict(errs.most_common())
    out["craft"] = (calls.get("body_craft", 0), errs.get("body_craft", 0)); out["resume"] = calls.get("resume", 0)
    out["wiki"] = {k: calls.get(k, 0) for k in ("WebSearch", "WebFetch", "body_guide_lookup")}
    out["weapon_seq"] = list(dict.fromkeys(weapons)); out["weapon_end"] = weapons[-1] if weapons else None
    out["models"] = dict(models)
    cost, cut, toks = 0.0, [], collections.Counter()
    res = sorted(glob.glob(f"{H}/session-*.result.json"), key=lambda p: int(re.findall(r"session-(\d+)", p)[0]))
    for rf in res:
        r = json.load(open(rf))
        if r.get("cost_usd") is not None: cost += r["cost_usd"]
        else: cut.append(r["session"])
        for k, v in (r.get("tokens") or {}).items():
            if isinstance(v, int): toks[k] += v
    out["sessions"] = len(res); out["cost_usd_completed"] = round(cost, 2); out["sessions_cut"] = cut; out["tokens"] = dict(toks)
    sup = open(f"{H}/supervisor.log").read() if os.path.exists(f"{H}/supervisor.log") else ""
    out["supervisor_tail"] = sup.strip().splitlines()[-3:]
    # stuck spells from samples: a movement action/script running and the body within 1 tile for >= 10 s of game time
    spells, cur = [], None
    for s in S:
        a = s["a"][0]
        if a[1] is None: cur = None; continue
        mv = a[6] in MOVE_ACTS or (a[6] == "" and a[7] in MOVE_SCRIPTS and not (a[13] or "").startswith("fighting"))  # not fights, not mining or using an item inside a script
        if not mv or a[12]:
            if cur and cur["t1"] - cur["t0"] >= SPELL: spells.append(cur)
            cur = None; continue
        if cur and abs(a[1] - cur["x"]) <= 1 and abs(a[2] - cur["y"]) <= 1: cur["t1"] = s["tick"]; continue
        if cur and cur["t1"] - cur["t0"] >= SPELL: spells.append(cur)
        cur = {"t0": s["tick"], "t1": s["tick"], "x": a[1], "y": a[2], "act": a[6], "script": a[7], "prog": a[13]}
    if cur and cur["t1"] - cur["t0"] >= SPELL: spells.append(cur)
    out["stuck_spells"] = len(spells); out["stuck_total_s"] = round(sum(c["t1"] - c["t0"] for c in spells) / 60)
    gh = last / 216000 if last else 1
    out["stuck_spells_per_game_hour"] = round(len(spells) / gh, 1); out["script_stuck_per_game_hour"] = round(len(stuck) / gh, 1)
    worst = sorted(spells, key=lambda c: c["t0"] - c["t1"])[:5]
    def ctx(c):
        dd = [d for d in D if d["tick"] <= c["t0"]][-2:]
        ee = [e["text"][:160] for e in E if c["t0"] <= e["tick"] <= c["t1"] + 60 and e["kind"] in ("script_stuck", "action_failed", "script_done", "action_done", "death")][:2]
        return {"from": hms(c["t0"]), "secs": round((c["t1"] - c["t0"]) / 60), "pos": (c["x"], c["y"]), "action": c["act"], "script": c["script"], "progress": (c["prog"] or "")[:140],
                "calls_before": [f'{d["tool"]} {json.dumps(d["args"])[:120]}' for d in dd], "events": ee}
    out["worst_stuck"] = [ctx(c) for c in worst]
    # movement call outcomes from the realmoves extract
    rmf = os.path.join(os.path.dirname(R.rstrip("/")), "rm", "calls.jsonl.gz")
    if not os.path.exists(rmf) and os.path.exists(f"{R}/analysis.json"): out["movement"] = json.load(open(f"{R}/analysis.json")).get("movement")
    if os.path.exists(rmf):
        mv = collections.defaultdict(collections.Counter)
        for l in gzip.open(rmf, "rt"):
            c = json.loads(l)
            if c["run"] != name: continue
            k = c["call"].replace("script:", "").replace("body_", "")
            if k in ("walk", "hold", "jump", "gather"): continue
            mv[k]["calls"] += 1
            o = c["outcome"]; mv[k]["reached" if c.get("reached") else o] += 1
        out["movement"] = {k: dict(v) for k, v in sorted(mv.items())}
    if not out.get("movement"): out.pop("movement", None)
    json.dump(out, open(f"{R}/analysis.json", "w"), indent=1, default=str)
    return out

if __name__ == "__main__":
    for R in sys.argv[1:]:
        o = analyze(R)
        print(json.dumps({k: v for k, v in o.items() if k not in ("calls_by_tool", "errors_by_tool", "event_kinds")}, indent=1, default=str)[:6000])
