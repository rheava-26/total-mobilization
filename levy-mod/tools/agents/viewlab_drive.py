#!/usr/bin/env python3
"""Scripted agent session for the view-record lab (viewlab.sh): spawns one agent body and plays a few game minutes over the HTTP link the way a model would
(notes, say, gather wood, craft, place, night fight, dig down, mine), so the run folder holds real tiles, light, entities and inventory changes.
Standard library only.   viewlab_drive.py --url URL --admin TOKEN --out RUN --fifo FIFO --minutes N
"""
import argparse, json, os, time, urllib.error, urllib.request

P = argparse.ArgumentParser()
P.add_argument("--url", required=True); P.add_argument("--admin", required=True); P.add_argument("--out", required=True)
P.add_argument("--fifo"); P.add_argument("--minutes", type=float, default=6)
A = P.parse_args()


def call(path, args=None, token=None, timeout=60):
    req = urllib.request.Request(A.url + path, data=json.dumps(args or {}).encode(), method="POST")
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", "Bearer " + token)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r: return json.loads(r.read())
    except urllib.error.HTTPError as e:
        return json.loads(e.read() or b"{}")


def admin(cmd, **kw):
    r = call("/admin/" + cmd, kw, A.admin, 120)
    if not r.get("ok"): raise RuntimeError(f"admin {cmd}: {r}")
    return r["result"]


TOK = None


def tool(_n, timeout=60, **kw):
    r = call("/tool/" + _n, kw, TOK, timeout)
    print(f"  {_n} {json.dumps(kw)[:110]} -> {json.dumps(r)[:150]}", flush=True)
    return r.get("result", r)


def console(line):
    if A.fifo:
        with open(A.fifo, "w") as f: f.write(line + "\n")


def tick():
    try: return int(tool("status").get("tick", 0))
    except Exception: return 0


def body():
    s = tool("status"); b = s.get("body", {}) if isinstance(s, dict) else {}
    return b.get("x", 3200), b.get("y", 400), b


def wait_ticks(n, until=None, cap=240):
    t0 = tick(); t_end = time.time() + cap
    while time.time() < t_end:
        time.sleep(2)
        if tick() - t0 >= n: return True
        if until and until(): return True
    return False


def script_wait(cap=120):
    t_end = time.time() + cap
    while time.time() < t_end:
        time.sleep(3)
        r = tool("script_status")
        if isinstance(r, dict) and r.get("status") in ("done", "stuck", "cancelled", "failed", None): return r
    return None


def wait_idle(cap=40):
    t_end = time.time() + cap
    while time.time() < t_end:
        time.sleep(2)
        b = body()[2]
        if not b.get("busy"): return True
    return False


def main():
    global TOK
    r = admin("spawn_agent", id="a1", name="Pvt. Ada", start_kit=True)
    TOK = r["token"]; print("agent token ok", flush=True)
    time.sleep(3)
    t_start = tick(); goal = int(A.minutes * 3600)
    tool("notes", set="Pvt. Ada. Plan: wood, bench, shelter, then dig down for ore. Night is dangerous.")
    tool("say", text="Reporting for duty. I will gather wood first.")
    tool("set_tactics", stance="aggressive", retreat_hp=30)
    tool("run_script", name="gather", args={"what": "wood", "count": 30}, stop={"hp_below_pct": 40})
    script_wait(120)
    tool("body_craft", item="Work Bench")
    x, y, _ = body()
    tool("body_place", tile=[int(x) + 2, int(y)], item_type=36)
    wait_idle(); tool("body_craft", item="Wood Platform")
    tool("notes", append="Bench placed. Gathering done. Night is coming.")
    tool("say", text="Work bench is up. Dusk is coming, I will stay near the bench.")
    console("dusk")
    wait_ticks(1500)
    tool("say", text="Zombies are close. Fighting with the shortsword.")
    wait_ticks(1800)
    console("dawn")
    # dig down in three steps; the deeper rows are dark, which is what the light record is for
    for k in range(3):
        x, y, b = body()
        tool("body_dig_to", tile=[int(x) + 4, int(y) + 14])
        wait_idle(60)
    tool("notes", append="Dug down about 40 tiles in three steps. It gets dark below ground.")
    tool("say", text="It is dark down here. I will build a small ledge with dirt.")
    x, y, b = body()
    for k in range(6):
        tool("body_place", tile=[int(x) + 1 + (k % 3), int(y) + 1 - k // 3], item_type=2)
        wait_idle(15)
    while tick() - t_start < goal:
        x, y, _ = body()
        tool("body_dig_to", tile=[int(x) - 6, int(y) + 3]); wait_idle(40)
        tool("body_dig_to", tile=[int(x) + 4, int(y) + 5]); wait_idle(40)
    print("ticks played", tick() - t_start, flush=True)
    try:
        nm = admin("names", vanilla_only=True)
        json.dump(nm, open(os.path.join(A.out, "names_vanilla.json"), "w"), separators=(",", ":"))
        print("names", {k: len(v) for k, v in nm.items() if isinstance(v, dict)}, flush=True)
    except Exception as e: print("names failed", e)


main()
