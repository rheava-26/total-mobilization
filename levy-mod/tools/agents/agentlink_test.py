#!/usr/bin/env python3
"""[AgentLink] lab client: drives a Levy agent-mode server over its HTTP link and logs PASS/FAIL lines into the server log.

    agentlink_test.py --url http://127.0.0.1:9330 --admin ADMIN_TOKEN --out RUN_DIR

Run by agentlink_lab.sh. Standard library only.
"""
import argparse, base64, json, os, statistics, sys, threading, time, urllib.error, urllib.request

P = argparse.ArgumentParser()
P.add_argument("--only-e2e", action="store_true"); P.add_argument("--e2e-stop-after", default=""); P.add_argument("--fix-bag", default=""); P.add_argument("--shaft-probe", action="store_true"); P.add_argument("--only-sys", action="store_true"); P.add_argument("--only-coop", action="store_true"); P.add_argument("--only-sp", action="store_true"); P.add_argument("--coop-noself", action="store_true"); P.add_argument("--only-input", action="store_true"); P.add_argument("--only-craft", action="store_true"); P.add_argument("--only-agentfix", action="store_true"); P.add_argument("--only-respawn", action="store_true"); P.add_argument("--only-companion", action="store_true"); P.add_argument("--only-mine", action="store_true"); P.add_argument("--only-placefix", action="store_true"); P.add_argument("--only-player", action="store_true"); P.add_argument("--only-store", action="store_true"); P.add_argument("--only-move", action="store_true"); P.add_argument("--move-part", default="course,walk,real,course2"); P.add_argument("--move-only", default=""); P.add_argument("--move-pairs", type=int, default=24); P.add_argument("--move-seed", type=int, default=7); P.add_argument("--move-keep", action="store_true"); P.add_argument("--go-dig-expect", default="reach"); P.add_argument("--move-hold", type=int, default=0); P.add_argument("--tml-port", type=int, default=9230); P.add_argument("--url", required=True); P.add_argument("--admin", required=True); P.add_argument("--out", required=True)
P.add_argument("--only-mission", action="store_true"); P.add_argument("--mission-shot", default=""); P.add_argument("--mission-hold", type=int, default=0)
P.add_argument("--climb-kits", default="blocks,platforms,rope,mixed"); P.add_argument("--climb-calls", default="climb_out,build_up,script_go_to,go_to,return_home"); P.add_argument("--climb-limit", type=float, default=1.0); P.add_argument("--climb-trials", default="", help="station/call/kit triples (fnmatch patterns), e.g. sh60_w2/*/*,sh200_w2/climb_out/rope")
P.add_argument("--rm-limit-scale", type=float, default=1.0, help="a separate, labelled measure only: the trial time limits times this (the bench itself always runs at 1)")
P.add_argument("--only-overlap", action="store_true"); P.add_argument("--only-realmove", action="store_true"); P.add_argument("--rm-run", default=""); P.add_argument("--rm-only", default=""); P.add_argument("--rm-cap", default=""); P.add_argument("--rm-max", type=int, default=0); P.add_argument("--rm-no-rewind", action="store_true"); P.add_argument("--rm-probe", action="store_true"); P.add_argument("--rm-probe-box", default=""); P.add_argument("--rm-cases", default=""); P.add_argument("--rm-terrain", default=""); P.add_argument("--rm-settle", type=float, default=2.0)
P.add_argument("--move-only-real", default="")
P.add_argument("--only-parity2", action="store_true"); P.add_argument("--p2-only", default="")
A = P.parse_args()
PASS = FAIL = 0
RESULTS = []


def call(path, args=None, token=None, timeout=30):
    data = json.dumps(args or {}).encode()
    req = urllib.request.Request(A.url + path, data=data if path != "/health" else None, method="POST" if path != "/health" else "GET")
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", "Bearer " + token)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r: return r.status, json.loads(r.read())
    except urllib.error.HTTPError as e:
        return e.code, json.loads(e.read() or b"{}")


def admin(cmd, **kw):
    code, r = call("/admin/" + cmd, kw, A.admin, timeout=120)
    if not r.get("ok"): raise RuntimeError(f"admin {cmd}: {code} {r}")
    return r["result"]


def tool(tok, _tool, timeout=30, **kw):
    code, r = call("/tool/" + _tool, kw, tok, timeout=timeout)
    return r


def log(line):
    try: admin("log", line="[AgentLink] " + line)
    except Exception as e: print("log failed", e)
    print(line, flush=True)


def check(name, ok, detail=""):
    global PASS, FAIL
    if ok: PASS += 1
    else: FAIL += 1
    log(f"{'PASS' if ok else 'FAIL'} {name}{(': ' + detail) if detail else ''}")


def note(s): log("OBSERVED " + s)


def events(tok, timeout=0.2, kinds=None):
    r = tool(tok, "wait_for_event", timeout=timeout + 15, timeout_s=timeout, **({"kinds": kinds} if kinds else {}))
    return r.get("result", {}).get("events", [])


def events_rules(tok, timeout):
    r = tool(tok, "wait_for_event", timeout=timeout + 15, timeout_s=timeout)
    return r.get("result", {}).get("events", [])


def bag_count(tok, name):
    r = tool(tok, "look", what="inventory")["result"]
    n = 0
    for line in r["bag"]:
        body = line.split(": ", 1)[1]
        if body == name or body.startswith(name + " x"):
            n += int(body.split(" x")[1]) if " x" in body else 1
    return n


def wait_idle(tok, max_s=60):
    t0 = time.time(); time.sleep(0.4)
    while time.time() - t0 < max_s:
        b = tool(tok, "status")["result"]["body"]
        if not b.get("busy"): return b
        time.sleep(0.4)
    return b


def run_to_end(tok, script, args, stop, kinds=("script_done", "script_stuck", "script_cancelled"), wait_s=240):
    r = tool(tok, "run_script", name=script, args=args, stop=stop)
    if not r.get("ok"): return None, r
    t0 = time.time()
    while time.time() - t0 < wait_s:
        for e in events(tok, 5.0):
            if e["kind"] in kinds: return e, r
    return None, r


def e2e():
    adm = admin("lab_real_setup")
    tk = adm["token"]; x0, y0 = adm["x0"], adm["y0"]
    note(f"e2e scene {json.dumps({k: adm[k] for k in ('x0', 'y0', 'ore', 'chest', 'build', 'spawn')})}")
    time.sleep(1.0)
    st = tool(tk, "status")["result"]
    check("e2e: the real agent exists, has a body, and its first status reports it at the strip (idle, with a bag)", st["body"].get("x") is not None and abs(st["body"]["x"] - (x0 + 26)) < 6 and "Copper Pickaxe" in json.dumps(st), json.dumps(st["body"])[:200])
    tl = [t["name"] for t in call("/tools", None, tk)[1].get("result", [])]
    new = [n for n in ("body_dig_to", "body_bridge_to", "body_climb_rope", "body_inventory", "body_move_slot", "body_set_spawn", "body_service", "body_interact", "body_housing_query") if n in tl]
    check("e2e: the body's new actions are tools with their names", len(new) == 9, f"{new}")

    # 1. the mine script digs copper ore and the body picks it up
    ev, r = run_to_end(tk, "mine_until", {"item": "Copper Ore", "count": 4, "detour_loot": False}, {"time_s": 150})
    have = bag_count(tk, "Copper Ore")
    sm = tool(tk, "status")["result"]["body"]; note(f"e2e after mining the body is at ({sm['x']},{sm['y']}) hp {sm['hp']}")
    note(f"e2e mine_until: event {ev and ev['kind']} {ev and ev['text'][:200]}; Copper Ore in bag {have}; start {r.get('result', r)}")
    check("e2e: mine_until through the real body mines copper ore and picks it up (bag holds 4+)", ev is not None and ev["kind"] == "script_done" and have >= 4, f"{ev and ev['kind']} have={have}")

    # 2. the chest is looted through body tools
    cx, cy, ci = adm["chest"]
    note(f"e2e chest: placed at {cx},{cy} index {ci}, the game says it sits at {adm.get('chest_at')}")
    r1 = tool(tk, "body_go_near", tile=[cx, cy], reach_tiles=3); pos = []
    for _ in range(40):
        time.sleep(0.4); b = tool(tk, "status")["result"]["body"]; pos.append((b["x"], b["y"]))
        if not b.get("busy"): break
    note(f"e2e go_near path {pos[::4]}")
    r2 = tool(tk, "body_open_chest", chest_index=ci); wait_idle(tk)
    r3 = tool(tk, "body_take_from_chest", chest_index=ci, slot=0, count=3); s3b = wait_idle(tk)
    s3 = tool(tk, "status")["result"]
    note(f"e2e chest: go_near {r1.get('result')} open {r2.get('result')} take {r3.get('result')}; potions in bag {bag_count(tk, 'Lesser Healing Potion')}; last {s3['body'].get('last_result')}")
    check("e2e: the agent walks to the chest, opens it and takes the potions (bag holds 3 Lesser Healing Potion)", bag_count(tk, "Lesser Healing Potion") == 3, f"{r1} {r2} {r3}")

    # 3. a passage dug with the body's own action
    s4 = tool(tk, "status")["result"]["body"]
    r4 = tool(tk, "body_dig_to", tile=[x0 + 10, y0 - 1])
    sb = wait_idle(tk, 120)
    note(f"e2e dig_to: {r4.get('result')}; x {s4['x']} -> {sb['x']}; last {sb.get('last_result')}; stone in bag {bag_count(tk, 'Stone Block')}")
    check("e2e: body_dig_to tunnels into the rock face and the stone lands in the bag", r4.get("ok") and r4["result"].get("ok") and sb["x"] <= x0 + 14 and bag_count(tk, "Stone Block") > 0, f"{r4} x={sb['x']}")

    # 4. the build script makes a room the housing query accepts
    bx, by = adm["build"]
    ev, r = run_to_end(tk, "build", {"template": "room", "x": bx, "y": by}, {"time_s": 600}, wait_s=420)
    note(f"e2e follower hops declined for the agent body: {admin('state').get('declined_hops')}")
    note(f"e2e build: event {ev and ev['kind']} {ev and ev['text'][:900]}; {r.get('result', r)}")
    hq = tool(tk, "housing_query", x=bx + 3, y=by - 2)
    hb = tool(tk, "body_housing_query", tile=[bx + 3, by - 2]); sh = wait_idle(tk, 10)
    note(f"e2e housing: tool {hq.get('result')}; body action {hb.get('result')} then last {sh.get('last_result')}")
    check("agentfix: a valid house result points to body_assign_room with a tile in the house", ev is not None and "body_assign_room" in ev["text"], f"{ev and ev['text'][-300:]}")
    check("agentfix: housing_query on a valid house names the next step (body_assign_room)", "body_assign_room" in str(hq.get("result", {}).get("next", "")), str(hq.get("result"))[:300])
    check("e2e: build makes a room and the housing query (tool and body action) says it is valid housing", ev is not None and ev["kind"] == "script_done" and hq.get("ok") and hq["result"].get("valid") is True, f"{ev and ev['text'][:200]} | {hq}")

    try:
        e2e_rebuild(tk, adm, bx, by)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("rebuild checks completed", False, f"{type(e).__name__}: {e}")

    # 5. the status / perception report reflects it all
    fin = tool(tk, "status", verbose=True)["result"]
    txt = fin.get("text", "")
    fr = tool(tk, "look", what="inventory")["result"]
    note("e2e final status text: " + txt.replace("\n", " | ")[:600])
    check("e2e: the status report shows the bag (copper ore, potions, stone) and the world around the finished room", "Copper Ore" in json.dumps(fin) and "Lesser Healing Potion" in json.dumps(fin) and ("Door" in txt or "door" in txt or "Torch" in txt or "torch" in txt), txt[:300])
    try:
        e2e_tooling(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("tooling checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_explore(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("explore checks completed", False, f"{type(e).__name__}: {e}")
    if A.e2e_stop_after == "explore": return   # investigation: the chain up to the explore checks
    try:
        e2e_queue(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("queue checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_agentfix(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("agentfix checks completed", False, f"{type(e).__name__}: {e}")
    if A.e2e_stop_after in ("agentfix", "shaft"): return   # investigation: the chain up to the agentfix checks, with the bag those sections leave
    try:
        e2e_night(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("night checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_agentfix2(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("agentfix2 checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_companion(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("companion detour checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_input(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("input checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_craft(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("craft checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_placefix(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("placefix checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_mine(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("mine checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_peek(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("peek checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_pickup(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("pickup checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_player(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("player checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_fx(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("fx checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_wormhole(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("wormhole checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_sys(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("sys e2e checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_overlap(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("overlap checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_unattended(tk)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("unattended pause checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_respawn(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("respawn checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_events(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("agentevents checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_parity2(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("parity2 checks completed", False, f"{type(e).__name__}: {e}")


def e2e_respawn(tk, adm):
    """Where an agent body appears: a random spot within 10 tiles of the spawn point (on a spawn that is fine), the nearest safe floor when the fall under the spawn point would hurt, the agent told how deep the drop is,
    a rejoin placed the same way, and a dig that leaves a drop under the spawn point says so. Every switch is also run OFF (the death loop of the 2026-12-20 squad run)."""
    aid = adm["id"]; x0, y0 = adm["x0"], adm["y0"]; spawn0 = adm["spawn"]
    def sw(**kw): return admin("lab_spawn_switch", **kw)
    def revive(max_s=90):
        """the body is back and stays alive for two looks 2.5 s apart (a body that fell into a chasm dies a moment after it lands)."""
        t0 = time.time(); ok = 0
        while time.time() - t0 < max_s:
            if admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): ok = 0; time.sleep(0.7); continue
            ok += 1
            if ok >= 2: return True
            time.sleep(2.5)
        return False
    def scene(**kw):
        """the scene is rebuilt first (a body that fell into the old chasm is dead or about to be), then the body is revived and put in the arena."""
        r = admin("lab_spawn_scene", **kw); revive(); time.sleep(0.5); tp(adm, x0 + 26, y0 - 1); return r
    def cycle(settle=6.0, max_s=45):
        """kill the body, let it respawn, watch the fall settle: (events, body)."""
        revive(); time.sleep(1.5); events(tk, 0.1)
        admin("lab_heal"); admin("lab_kill", agent=aid); time.sleep(0.8)
        admin("lab_fast_respawn", agent=aid, ticks=90)
        evs = []; t0 = time.time()
        while time.time() - t0 < max_s and not any(e["kind"] == "respawn" for e in evs): evs += events(tk, 2.0)
        time.sleep(settle); evs += events(tk, 0.3)
        return evs, body(tk)
    def respawn_text(evs): return next((e["text"] for e in evs if e["kind"] == "respawn"), "")
    def died_after_respawn(evs):
        ks = [e["kind"] for e in evs]
        return "respawn" not in ks or "death" in ks[ks.index("respawn"):]
    sw(spread=1, safe=1, digwarn=1)
    # ---- 1. a shaft under the spawn point, both on: the body appears on the floor beside it, unhurt, and is told the depth
    sc = scene(depth=40); SX, Y0 = sc["sx"], sc["y0"]
    note(f"respawn scene {sc}")
    res = []
    for i in range(6):
        evs, b = cycle(); res.append((evs, b))
        note(f"respawn shaft trial {i}: body ({b.get('x')},{b.get('y')}) hp {b.get('hp')}/{b.get('hp_max')}; respawn text: {respawn_text(evs)[:200]}; kinds {[e['kind'] for e in evs]}")
    xs = [r[1].get("x", 0) for r in res]
    check("respawn: over a 40-tile shaft the body appears on the floor beside it (on the floor row, within 12 tiles of the spawn point, not in the shaft)",
          all(r[1].get("y") == Y0 - 2 and 2 <= abs(r[1].get("x", 0) - SX) <= 12 for r in res), str([(r[1].get("x"), r[1].get("y")) for r in res]))
    check("respawn: over a 40-tile shaft no respawn costs a single hit point and none dies", all(r[1].get("hp") == r[1].get("hp_max") and not died_after_respawn(r[0]) for r in res), str([(r[1].get("hp"), r[1].get("hp_max")) for r in res]))
    check("respawn: the respawn event says it plainly, with the depth (\"Respawned beside spawn: the spawn point is over a 40-tile drop.\")", all("Respawned beside spawn" in respawn_text(r[0]) and "40-tile drop" in respawn_text(r[0]) for r in res), respawn_text(res[0][0])[:240])
    check("respawn: the spread differs from one respawn to the next (3 or more distinct columns in 6 respawns)", len(set(xs)) >= 3, str(xs))
    # ---- 2. the control: both off, the same shaft is the death loop of the squad run
    sw(spread=0, safe=0)
    evs, b = cycle(settle=8.0)
    note(f"respawn control (switches off): body ({b.get('x')},{b.get('y')}) hp {b.get('hp')}; kinds {[e['kind'] for e in evs]}; texts {[e['text'][:120] for e in evs if e['kind'] in ('respawn', 'death')]}")
    check("respawn: with LEVY_SPREAD and LEVY_SAFERESPAWN off the body respawns on top of the shaft, falls and dies (the loop the fix ends)", any(e["kind"] == "death" for e in evs) and "Respawned" not in respawn_text(evs), str([e["kind"] for e in evs]))
    # ---- 3. safe respawn alone (no spread): the nearest floor beside the shaft, not random
    sw(spread=0, safe=1)
    r3 = [cycle() for _ in range(2)]
    note(f"respawn safe only: {[(r[1].get('x'), r[1].get('y'), r[1].get('hp')) for r in r3]}")
    check("respawn: with spread off the safe spot is the nearest floor to the shaft, beside it, unhurt, and told the depth", all(r[1].get("y") == Y0 - 2 and 2 <= abs(r[1].get("x", 0) - SX) <= 5 and r[1].get("hp") == r[1].get("hp_max") and "40-tile drop" in respawn_text(r[0]) for r in r3), str([(r[1].get("x"), r[1].get("hp")) for r in r3]))
    # ---- 4. a spawn that is fine: random spread within 10 tiles, no drop line; spread off puts the body on the spawn tile
    sw(spread=1, safe=1); scene(depth=0)
    r4 = [cycle(settle=1.5) for _ in range(8)]; xs4 = [r[1].get("x", 0) for r in r4]
    note(f"respawn flat spread: {xs4} (spawn x {SX})")
    check("respawn: on a flat spawn the body lands within 10 tiles of the spawn point on the floor, hurt by nothing, with no drop line", all(abs(x - SX) <= 10 and r[1].get("y") == Y0 - 2 and r[1].get("hp") == r[1].get("hp_max") and "drop" not in respawn_text(r[0]) for x, r in zip(xs4, r4)), str(xs4))
    check("respawn: the flat-spawn spread differs from one respawn to the next (4 or more distinct columns and 5 or more tiles between the outermost, in 8 respawns)", len(set(xs4)) >= 4 and max(xs4) - min(xs4) >= 5, str(xs4))
    sw(spread=0, safe=1)
    r4b = [cycle(settle=1.5) for _ in range(2)]
    check("respawn: with spread off the body appears on the spawn tile (within a tile)", all(abs(r[1].get("x", 0) - SX) <= 1 for r in r4b), str([r[1].get("x") for r in r4b]))
    # ---- 5. a chasm wider than the search: nothing safe, the plain spawn is kept and the event says so
    revive(); tp(adm, x0 + 26, y0 - 1)   # off the spawn tile first: digging the chasm under a standing body kills it into a respawn loop
    sw(spread=1, safe=1); scene(depth=40, half=50)
    evs, b = cycle(settle=1.0)
    note(f"respawn chasm: {respawn_text(evs)[:240]}; body ({b.get('x')},{b.get('y')})")
    check("respawn: with no safe floor within 40 tiles the plain spawn is kept and the event names the drop and says no safe floor", "no safe floor" in respawn_text(evs) and "40-tile drop" in respawn_text(evs), respawn_text(evs)[:240])
    # ---- 6. a rejoin (add_agent on a saved levy with no body) is placed the same way
    sw(spread=1, safe=1); scene(depth=40)
    rj = []
    for i in range(3):
        orph = admin("lab_orphan_levy", name=f"Pvt. Rejoin{i}")
        r = admin("add_agent", id=f"rj{i}", levy_id=orph["levy_id"], name=f"Pvt. Rejoin{i}")
        time.sleep(7.0); rt = r["token"]; evs = events(rt, 0.5); st = tool(rt, "status")["result"]["body"]
        rj.append((r, evs, st)); note(f"respawn rejoin {i}: {r.get('rejoined')} body ({st.get('x')},{st.get('y')}) hp {st.get('hp')}/{st.get('hp_max')} dead {st.get('dead')} events {[(e['kind'], e['text'][:140]) for e in evs][:3]}")
    check("respawn: a rejoin over the shaft appears on the floor beside it, alive and unhurt, and the rejoined event names the drop",
          all(x[0].get("rejoined") is True and x[2].get("y") == Y0 - 2 and 2 <= abs(x[2].get("x", 0) - SX) <= 12 and x[2].get("hp") == x[2].get("hp_max") and not x[2].get("dead") and any("40-tile drop" in e["text"] for e in x[1] if e["kind"] == "rejoined") for x in rj), str([(x[2].get("x"), x[2].get("y"), x[2].get("hp")) for x in rj]))
    # ---- 7. the dig warning
    scene(depth=24); sw(spread=1, safe=1, digwarn=1)
    revive(); time.sleep(1.5); admin("lab_heal")
    admin("lab_teleport", agent=aid, x=SX, y=Y0 + 23); time.sleep(1.0)
    tool(tk, "body_dig_hold", direction="down", seconds=14, rope=False, torches=False); b = wait_idle(tk, 60)
    lr = str(b.get("last_result")); note(f"respawn dig under spawn: {lr[-260:]}")
    check("respawn: a dig_hold that deepens the shaft under the spawn point past a safe fall ends with the one-sentence warning (and the dig was not blocked)", "This shaft opens a" in lr and "tile drop under the spawn point." in lr and "mined" in lr and "mined nothing" not in lr, lr[-300:])
    scene(depth=24); sw(digwarn=0); revive(); admin("lab_heal"); admin("lab_teleport", agent=aid, x=SX, y=Y0 + 23); time.sleep(1.0)
    tool(tk, "body_dig_hold", direction="down", seconds=14, rope=False, torches=False); b = wait_idle(tk, 60); lr2 = str(b.get("last_result"))
    check("respawn: with LEVY_SPAWNDIGWARN off the same dig ends without the sentence", "under the spawn point" not in lr2 and "mined" in lr2, lr2[-240:])
    sw(digwarn=1); scene(depth=0); revive(); admin("lab_heal"); admin("lab_teleport", agent=aid, x=SX + 30, y=Y0 - 1); time.sleep(1.0)
    tool(tk, "body_dig_hold", direction="down", seconds=12, rope=False, torches=False); b = wait_idle(tk, 60); lr3 = str(b.get("last_result"))
    check("respawn: a dig far from the spawn column says nothing about the spawn point", "under the spawn point" not in lr3 and "dug down" in lr3, lr3[-240:])
    scene(depth=24); revive(); admin("lab_heal"); admin("lab_teleport", agent=aid, x=SX, y=Y0 + 23); time.sleep(1.0)
    rr = tool(tk, "body_dig_to", tile=[SX, Y0 + 30]); b = wait_idle(tk, 90); lr4 = str(b.get("last_result")); note(f"respawn dig_to under spawn: {lr4[-260:]}")
    check("respawn: dig_to down the spawn column past a safe fall ends with the same warning", "tile drop under the spawn point." in lr4, lr4[-300:])
    # ---- 8. the shaft starts AT the spawn tile with a plug laid one row above it (the live run's world): the body that spawns inside the plug still lands beside it
    sw(spread=1, safe=1); scene(depth=40, plug=1)
    r8 = [cycle() for _ in range(3)]
    note(f"respawn plug: {[(r[1].get('x'), r[1].get('y'), r[1].get('hp')) for r in r8]}; {respawn_text(r8[0][0])[:200]}")
    check("respawn: with the shaft starting at the spawn tile and a plug one row above it the body still appears on the floor beside the shaft, unhurt, and is told the drop", all(r[1].get("y") == Y0 - 2 and 2 <= abs(r[1].get("x", 0) - SX) <= 12 and r[1].get("hp") == r[1].get("hp_max") and not died_after_respawn(r[0]) and "40-tile drop" in respawn_text(r[0]) for r in r8), str([(r[1].get("x"), r[1].get("y"), r[1].get("hp")) for r in r8]))
    # ---- 9. a Recall Potion sends the body to the spawn point: it lands as a respawn does
    sw(spread=1, safe=1); scene(depth=40, plug=0); revive(); admin("lab_heal")
    admin("give", agent=aid, item="Recall Potion", count=3)
    rc = []
    for i in range(2):
        inv = tool(tk, "look", what="inventory")["result"]["bag"]
        slot = next(int(l.split(":")[0]) for l in inv if "Recall Potion" in l)
        tp(adm, x0 + 26, y0 - 1)
        ru = tool(tk, "body_use_item", bag_slot=slot); b = wait_idle(tk, 30); time.sleep(6.0); b2 = body(tk)
        rc.append((str(b.get("last_result")), b2)); note(f"respawn recall {i}: {ru.get('result')} {b.get('last_result')} -> ({b2.get('x')},{b2.get('y')}) hp {b2.get('hp')}/{b2.get('hp_max')}")
    check("respawn: a Recall Potion over the shaft puts the body on the floor beside it, unhurt, and the result names the drop", all(r[1].get("y") == Y0 - 2 and 2 <= abs(r[1].get("x", 0) - SX) <= 12 and r[1].get("hp") == r[1].get("hp_max") and "40-tile drop" in r[0] for r in rc), str([(r[1].get("x"), r[1].get("y"), r[1].get("hp"), r[0][-100:]) for r in rc]))
    # ---- 10. a saved body put back when the world loads (the roster's deployment pass, not add_agent's rejoin): over the shaft it lands on the floor beside it
    sw(spread=1, safe=1); scene(depth=40, plug=0); revive(); admin("lab_heal")
    wl = []
    for i in range(4):
        admin("lab_clear_hostiles"); admin("lab_heal"); r = admin("lab_world_load_place", agent=aid); time.sleep(5.0); b = body(tk)
        wl.append((r, b)); note(f"respawn world load {i}: {r}; body ({b.get('x')},{b.get('y')}) hp {b.get('hp')}/{b.get('hp_max')} dead {b.get('dead')}")
    check("respawn: a saved body put back at world load over a 40-tile shaft appears on the floor beside it, alive and unhurt",
          all(x[0].get("has_body") is True and x[1].get("y") == Y0 - 2 and 2 <= abs(x[1].get("x", 0) - SX) <= 12 and x[1].get("hp") == x[1].get("hp_max") and not x[1].get("dead") for x in wl), str([(x[0], x[1].get("x"), x[1].get("y"), x[1].get("hp")) for x in wl]))
    check("respawn: the world-load placement spreads over the floor (2 or more distinct columns in 4 loads)", len({x[1].get("x") for x in wl}) >= 2, str([x[1].get("x") for x in wl]))
    sw(spread=0, safe=0, ledge=0)   # the control turns off every guard against the old fall: the spread, the safe spot and AGENTLEDGE (an idle body never steps off a drop its route search refuses)
    r = admin("lab_world_load_place", agent=aid); time.sleep(1.0); wl0 = (r, body(tk))
    note(f"respawn world load, switches off: {wl0[0]} body ({wl0[1].get('x')},{wl0[1].get('y')})")
    check("respawn: with the spread and safe switches off the same world-load placement puts the body at the commander's spot beside or over the spawn tile (the placement is what the switches move)", wl0[0].get("has_body") is True and abs(wl0[1].get("x", 0) - SX) <= 3, str((wl0[0], wl0[1].get("x"), wl0[1].get("y"))))
    time.sleep(3.0); revive(); admin("lab_heal")
    # ---- restore the lab's world spawn and the agent
    sw(spread=1, safe=1, digwarn=1, ledge=1); admin("lab_set_spawn", x=spawn0[0], y=spawn0[1]); revive(); admin("lab_heal")
    tp(adm, x0 + 26, y0 - 1)


def e2e_events(tk, adm):
    """agentevents: the fall damage default (an agent body takes it whatever the setting says; an ordinary levy's setting stays off) and agent bodies never mutiny."""
    aid = adm["id"]
    # ---- fall damage: the setting is off, the agent body and its planner still count a fall as damaging
    fsw = admin("lab_fall_setting", config=0, override=-1)
    note(f"events fall setting {fsw}")
    check("events: with SoldiersTakeFallDamage off an agent body still counts falls as damaging and an ordinary levy does not", fsw["config"] is False and fsw["agent_fall_damage"] is True and fsw["levy_fall_damage"] is False, str(fsw))
    fsw1 = admin("lab_fall_setting", config=1, override=-1)
    check("events: with SoldiersTakeFallDamage on the agent body's switch is on as before", fsw1["agent_fall_damage"] is True and fsw1["levy_fall_damage"] is True, str(fsw1))
    fsw0 = admin("lab_fall_setting", config=0, override=0)
    check("events: the harness override 0 still turns the agent body's fall damage off", fsw0["agent_fall_damage"] is False and fsw0["levy_fall_damage"] is False, str(fsw0))
    admin("lab_fall_setting", config=0, override=-1)
    # ---- agent bodies never mutiny or desert: Wage Mutiny on, an unpaid ordinary levy revolts and the agents do not
    m = admin("lab_mutiny", on=1)
    note(f"events mutiny {m}")
    check("events: with Wage Mutiny on an unpaid ordinary levy revolts (the control)", m["enabled"] is True and m["control_mutinous"] is True, str(m))
    check("events: with Wage Mutiny on no agent body is mutinous, owes wages or has an unpaid day, through the mutiny start and two dawn payrolls", m["agents"] >= 1 and not any(m["agent_mutinous"]) and not any(m["agent_wage_owed"]) and not any(m["agent_days_unpaid"]), str(m))
    check("events: a mutinous flag forced onto an agent body is cleared and never acts, and no agent body deserted", m["agent_flag_survived_tick"] is False and m["agents_left"] == m["agents"], str(m))
    st = tool(tk, "status")["result"]["body"]
    check("events: the agent still has its body and is not mutinous after the dawns", st.get("x") is not None and not st.get("dead"), str({k: st.get(k) for k in ("x", "y", "hp", "dead")}))


def e2e_rebuild(tk, adm, bx, by):
    """build_room on a house that lost parts (run 2's state): it asks the bag only for the rest, waits out a town NPC standing in a tile, and says which tile and why when it cannot finish."""
    inner = lambda: tool(tk, "housing_query", x=bx + 3, y=by - 2).get("result", {})
    # the house loses a floor tile, two ceiling tiles and three wall tiles; a Guide stands in the floor tile
    brk = admin("lab_break", tiles=[[bx + 8, by, "t"], [bx + 5, by - 5, "t"], [bx + 6, by - 5, "t"], [bx + 9, by - 2, "w"], [bx + 9, by - 3, "w"], [bx + 10, by - 3, "w"]])
    hold = admin("lab_hold_npc", type=22, x=bx + 8, y=by)
    h0 = inner()
    note(f"rebuild: {brk} pieces removed, {hold['name']} holds the floor tile (covers {hold['hitbox']}); housing now: {json.dumps(h0)[:400]}")
    check("rebuild: housing_query names the exact open tiles of the damaged house", h0.get("valid") is False and ("(" + str(bx + 5) + "," + str(by - 5) + ")") in json.dumps(h0), json.dumps(h0)[:300])
    agent = adm.get("agent", "r1")
    admin("lab_set_item", agent=agent, item=9, count=4); admin("lab_set_item", agent=agent, item=93, count=4)  # exactly the wood and walls the damage needs: the rest of the house stands
    # A. the Guide never moves: the script says which tile and who
    ev, r = run_to_end(tk, "build", {"template": "room", "x": bx, "y": by}, {"time_s": 300}, wait_s=300)
    txt = (ev or {}).get("text", "")
    note(f"rebuild with the Guide held: {ev and ev['kind']} {txt[:700]}")
    check("rebuild: with the bag holding only the missing pieces the script does not demand the whole house's materials", ev is not None and "needs" not in txt[:80], txt[:200])
    check("rebuild: a town NPC in the tile ends the run naming the tile, the NPC and why", ev is not None and ("(" + str(bx + 8) + "," + str(by) + ")") in txt and hold["name"] in txt and "stands in the tile" in txt, txt[:500])
    # B. the Guide leaves while the script waits: the same run finishes the house
    tool(tk, "run_script", name="build", args={"template": "room", "x": bx, "y": by}, stop={"time_s": 300})
    time.sleep(6.0)
    admin("lab_release_npc", who=hold["who"])
    ev2 = None; t0 = time.time()
    while time.time() - t0 < 200 and ev2 is None:
        for e in events(tk, 5.0):
            if e["kind"] in ("script_done", "script_stuck", "script_cancelled"): ev2 = e
    t2 = (ev2 or {}).get("text", "")
    h1 = inner()
    note(f"rebuild after the Guide left: {ev2 and ev2['kind']} {t2[:500]} | housing {json.dumps(h1)[:300]}")
    check("rebuild: rerunning build_room after the NPC left finishes a valid house", h1.get("valid") is True, f"{t2[:300]} | {h1}")
    admin("lab_set_item", agent=agent, item=9, count=200); admin("lab_set_item", agent=agent, item=93, count=100)  # the bag as the later checks expect it


def e2e_explore(tk, adm):
    """explore picks reachable ground (not a sky island hundreds of tiles up), and a hostile the body cannot see does not freeze a script."""
    x0, y0 = adm["x0"], adm["y0"]
    si = admin("lab_sky_island")
    note(f"explore: sky island over x {si['x']} at y {si['island_y']}, ground at y {si['ground_y']}; the script's surface scan says {si['surface']} there and {si['surface_clear_column']} over a clear column")
    check("explore: the surface scan skips a floating island and finds the ground under it", abs(si["surface"] - si["ground_y"]) <= 2 and abs(si["surface_clear_column"] - si["ground_y"]) <= 2, str(si))
    go(tk, x0 + 30, y0 - 1, 120)
    hold = admin("lab_hold_npc", type=3, x=x0 + 16, y=y0 - 4)  # a zombie inside the rock face, ten tiles from the body: not on its screen
    b0 = body(tk)
    tool(tk, "run_script", name="explore", args={"direction": "E"}, stop={"time_s": 60})
    time.sleep(5.0)
    st = tool(tk, "script_status")["result"]; b1 = body(tk)
    note(f"explore with a hostile hidden in rock: status {st.get('status')} | note {st.get('note')} | body x {b0['x']} -> {b1['x']}")
    check("explore: a hostile the body cannot see (inside rock) does not suspend the script as 'fighting'", "fighting" not in str(st.get("status")), json.dumps(st)[:300])
    time.sleep(12.0)
    st2 = tool(tk, "script_status")["result"]; b2 = body(tk)
    note(f"explore E after 17 s: x {b0['x']} -> {b2['x']}, y {b0['y']} -> {b2['y']} | {st2.get('progress')} | note {st2.get('note')}")
    check("explore: heading east it walks along the ground (x grows, y stays at the ground)", b2["x"] > b0["x"] + 5 and abs(b2["y"] - b0["y"]) < 20, f"{b0} {b2}")
    tool(tk, "cancel_script"); admin("lab_release_npc", who=hold["who"])



# ====================================================================================================== the agentfix2 checks (the long run's reports)
FURNACE, CHEST_ITEM = 33, 48


def e2e_agentfix2(tk, adm):
    """Ada's 5-hour run: a body that held a key on a platform island and did not move, a rebind of a saved levy with no body, a station that never landed, the chest she placed looted by her own script,
    the housing line in status, plain error text, and routine arithmetic inside a condition."""
    x0, y0 = adm["x0"], adm["y0"]; aid = adm["id"]
    admin("lab_heal"); admin("lab_clear_hostiles"); settle(tk)
    # ---------------------------------------------------------------- 1. a body on a platform island in a shaft: a held key walks off the ledge
    sc = admin("lab_fix_scene", kind="shaft"); SB = x0 + 400
    tl = []
    for x in range(SB - 4, SB + 12):
        for y in range(y0 + 4, y0 + 40): tl.append([x, y, 1])
    admin("lab_set_tiles", tiles=tl)
    tl = []
    for x in range(SB, SB + 3):
        for y in range(y0 + 4, y0 + 32): tl.append([x, y, -1])      # a 3-wide shaft 28 deep
    for y in range(y0 + 20, y0 + 24): tl.append([SB, y, 19])       # a pillar of platforms in its left column: an island, the floor far below on the right
    admin("lab_set_tiles", tiles=tl)
    tp(adm, SB, y0 + 19); time.sleep(0.8); b0 = body(tk)
    note(f"agentfix2 island: body at ({b0['x']},{b0['y']}) on the platform pillar at x={SB}, y={y0 + 20}; shaft columns {SB}..{SB + 2}, floor at y={y0 + 32}")
    r = tool(tk, "body_hold", direction="right", ticks=60); b1 = wait_idle(tk, 20)
    note(f"agentfix2 hold right on the island: {r.get('result')} | {b1.get('last_result')} | x {b0['x']} -> {b1['x']}, y {b0['y']} -> {b1['y']}")
    check("agentfix2: holding right on a platform island walks off its edge (the body moves, as a player holding the key)", b1["x"] > b0["x"] or b1["y"] > b0["y"] + 2, f"{b0['x']},{b0['y']} -> {b1['x']},{b1['y']} {b1.get('last_result')}")
    # a wall beside the body: the held key stops and says why
    tp(adm, SB + 2, y0 + 31); time.sleep(0.5)
    r = tool(tk, "body_hold", direction="right", ticks=40); b3 = wait_idle(tk, 20)
    lr = str(b3.get("last_result"))
    note(f"agentfix2 hold into a wall: {lr}")
    check("agentfix2: holding a key against a wall ends with the reason it did not move (a wall, in plain words)", "did not move" in lr and "wall" in lr and "Exception" not in lr, lr[:240])
    tp(adm, x0 + 30, y0 - 1)

    # ---------------------------------------------------------------- 2. rebind: a saved levy with no body comes in at the spawn as a rejoin, not a death
    orph = admin("lab_orphan_levy", name="Pvt. Rebind")
    note(f"agentfix2 orphan levy {orph}")
    r = admin("add_agent", id="rb1", levy_id=orph["levy_id"], name="Pvt. Rebind")
    time.sleep(1.5)
    rt = r["token"]; evs = events(rt, 0.5); kinds = [e["kind"] for e in evs]
    stt = tool(rt, "status")["result"]["body"]; ph = admin("state")
    note(f"agentfix2 rebind: add_agent {r} | events {kinds} {[e['text'] for e in evs][:2]} | body ({stt.get('x')},{stt.get('y')}) dead={stt.get('dead')} | world paused {ph.get('paused')}")
    check("agentfix2: add_agent on a saved levy with no body brings the body in (a position, not (0,0)), emits rejoined (no death), and the world is not paused",
          r.get("rejoined") is True and "rejoined" in kinds and "death" not in kinds and stt.get("x", 0) > 10 and stt.get("dead") is False and not ph.get("paused"), f"{r} {kinds} {stt.get('x')},{stt.get('y')} paused={ph.get('paused')}")

    # ---------------------------------------------------------------- 3. stations: the game's own placement rule, up front
    FX = x0 + 410
    tl = []
    for x in range(FX - 4, FX + 14):
        for y in range(y0 - 6, y0): tl.append([x, y, -1])
        tl.append([x, y0, -1 if (x - (FX + 1)) % 3 == 0 and x != FX + 1 else 1])   # a hole in every third floor tile: no other three in a row anywhere near, so there is no spot to move the furnace to
        for y in range(y0 + 1, y0 + 5): tl.append([x, y, 1])
    admin("lab_set_tiles", tiles=tl)
    setitem(adm, FURNACE, 2)
    tp(adm, FX - 2, y0 - 1); time.sleep(0.5)
    # a bump under the middle of the 3 tiles under the furnace: the floor is not flat (the furnace stands 3 wide, 2 high: tile (FX+1, y0-1) is its bottom middle)
    admin("lab_set_tiles", tiles=[[FX + 1, y0, -1]])
    r1 = tool(tk, "body_place", item_type="Furnace", tile=[FX + 1, y0 - 1]); lr1 = json.dumps(r1.get("result"))
    wait_idle(tk, 10)
    note(f"agentfix2 furnace with a hole under its middle: {lr1[:320]}")
    check("agentfix2: placing a Furnace where the game would refuse it is refused up front with the reason (flat solid tiles), not 'started'", r1.get("result", {}).get("ok") is False and ("flat" in lr1 or "solid" in lr1) and "started" not in lr1, lr1[:240])
    admin("lab_set_tiles", tiles=[[FX + 1, y0, 1]])
    r2 = tool(tk, "body_place", item_type="Furnace", tile=[FX + 1, y0 - 1]); wait_idle(tk, 30)
    furn = admin("lab_find_tile", type=17, x0=FX - 4, x1=FX + 14, y0=y0 - 8, y1=y0)
    note(f"agentfix2 furnace on flat ground: {r2.get('result')} | furnace tiles {furn[:3]}")
    check("agentfix2: a Furnace on flat ground is accepted and lands (a Furnace tile is there afterwards)", r2.get("result", {}).get("ok") is True and len(furn) > 0, f"{r2.get('result')} {furn[:3]}")

    # ---------------------------------------------------------------- 4. a chest the agent placed is not looted by explore { loot_chests: true }; one it did not place is
    CX = x0 + 150
    admin("lab_set_tiles", tiles=[[CX + k, y0 - dy, (1 if dy == 0 else -1)] for k in range(-30, 14) for dy in range(0, 6)])
    tp(adm, CX, y0 - 1); setitem(adm, CHEST_ITEM, 1); time.sleep(0.5)
    r = tool(tk, "body_place", item_type="Chest", tile=[CX - 3, y0 - 1]); wait_idle(tk, 30)
    foreign = admin("lab_chest_make", x=CX - 14, y=y0 - 1, item=73, count=7)
    ownc = admin("lab_chest_at", x0=CX - 6, x1=CX, y0=y0 - 3, y1=y0)
    if ownc.get("chest", -1) >= 0: admin("lab_chest_put", chest=ownc["chest"], item=73, count=9)
    note(f"agentfix2 chests: own placed {r.get('result')} -> {ownc}; foreign {foreign}")
    admin("lab_heal"); admin("lab_clear_hostiles")
    r = tool(tk, "run_script", name="explore", args={"direction": "W", "loot_chests": True, "loot_pots": False, "stop_at_night": False}, stop={"time_s": 60})
    ev, smp = poll_script(tk, 120)
    cnt_own = admin("lab_chest_count", chest=ownc["chest"]) if ownc.get("chest", -1) >= 0 else -1; cnt_for = admin("lab_chest_count", chest=foreign["chest"])
    note(f"agentfix2 explore loot_chests: event {ev and ev['kind']} {ev and ev['text'][:160]} | own chest holds {cnt_own} (put 9), foreign chest holds {cnt_for} (put 7)")
    check("agentfix2: explore with loot_chests leaves the chest the agent placed full and empties a chest it did not place", cnt_own == 9 and cnt_for == 0, f"own {cnt_own} foreign {cnt_for}")
    settle(tk)

    # ---------------------------------------------------------------- 5. status says whether the body stands inside a valid house room
    HX = x0 + 440
    tl = []
    for x in range(HX - 10, HX + 16):
        for y in range(y0 - 12, y0): tl.append([x, y, -1])
        tl.append([x, y0, 1])
    for y in range(y0 - 8, y0):
        tl.append([HX, y, 30]); tl.append([HX + 13, y, 30])
    for x in range(HX, HX + 14): tl.append([x, y0 - 8, 30])
    admin("lab_set_tiles", tiles=tl)
    admin("lab_set_walls", x0=HX + 1, x1=HX + 12, y0=y0 - 7, y1=y0 - 1, wall=4)
    tp(adm, HX + 6, y0 - 1); time.sleep(0.8)
    st = tool(tk, "status")["result"]; htxt = st.get("housing", ""); txt = st.get("text", "")
    note(f"agentfix2 status inside a closed room: {htxt}")
    check("agentfix2: status has a Housing line that says the body is inside a closed room (not valid housing yet: no chair, table, light, door)", "Housing: inside a closed room" in txt or "Housing: inside a valid house room" in txt, htxt[:200])
    tp(adm, HX - 7, y0 - 1); time.sleep(0.8)
    st = tool(tk, "status")["result"]; htxt2 = st.get("housing", "")
    note(f"agentfix2 status outside: {htxt2}")
    check("agentfix2: standing outside the room, status says Housing: outside", htxt2.startswith("Housing: outside") and "Housing: outside" in st.get("text", ""), htxt2[:200])

    # ---------------------------------------------------------------- 6. agent-facing text carries no C#
    tp(adm, x0 + 30, y0 - 1)
    tool(tk, "body_wait", ticks=300); time.sleep(0.3)
    rb = tool(tk, "body_hold", direction="left", ticks=10)
    msg = json.dumps(rb)
    note(f"agentfix2 busy refusal: {msg[:300]}")
    check("agentfix2: a call made while the body is busy says to wait or call cancel_action (no IsBusy / Cancel() in the text)", "IsBusy" not in msg and "Cancel()" not in msg and "cancel_action" in msg, msg[:240])
    tool(tk, "cancel_action")
    bad = tool(tk, "run_script", name="no_such_script_x"); msg = json.dumps(bad)
    note(f"agentfix2 unknown script: {msg[:240]}")
    check("agentfix2: a refused argument names no exception class (no 'Exception' in the error)", "Exception" not in msg, msg[:240])

    # ---------------------------------------------------------------- 7. routines: $x+1 and $a+$b inside a condition and as a value
    settle(tk)
    bb = body(tk); px, py = bb["x"], bb["y"]
    rs = tool(tk, "routine_save", name="addtest", steps=[{"action": "mine", "tile": ["$x+1", "$y-3"], "if": "tile($x+1,$y-3) != air"}, {"action": "mine", "tile": ["$a+$b", "$y-3"], "if": "tile($a+$b,$y-3) != air"}], note="arithmetic inside text")
    note(f"agentfix2 routine_save: {rs.get('result')}")
    rq = tool(tk, "queue", routine="addtest", args={"x": px + 2, "y": py, "a": px, "b": 4})
    time.sleep(1.5)
    ss = tool(tk, "script_status")["result"]; txt = json.dumps(ss)
    note(f"agentfix2 routine run: {json.dumps(rq)[:200]} | {txt[:500]}")
    check("agentfix2: a routine's condition text takes $x+1 and $a+$b (the step that ran shows the resolved numbers)", f"tile({px + 3},{py - 3})" in txt and f"tile({px + 4},{py - 3})" in txt, txt[:300])
    settle(tk)
    try:
        hr = admin("lab_herb_rule"); note(f"agentfix2 herb rule (vanilla IsHarvestableHerbWithSeed): {hr}")
    except Exception as e:
        note(f"agentfix2 herb rule not available: {e}")


def e2e_overlap(tk, adm):
    """overlap (tools/agents/OVERLAP_AUDIT.md): the Levy systems that took an agent body from the action its agent chose. Each rule is A/B'd in this one server with its trigger present:
    its switch off (Levy's system acts: the overlap reproduced), then on (the action leads). The census (lab_overlap) counts the ticks each system decided for the body while its agent led it."""
    x0, y0 = adm["x0"], adm["y0"]; aid = adm["id"]; F = y0 - 1
    admin("lab_fix_scene", kind="strip"); admin("lab_heal"); admin("lab_clear_hostiles"); settle(tk)
    clock0 = admin("lab_set_time"); admin("lab_set_time", day=True)
    S = x0 + 200   # the start column on the strip (x0+151..x0+330: a flat brick floor at y0, open sky over it)
    spawned = []
    kit0 = admin("lab_ov_kit", agent=aid); kit0_type = 3507   # the lab agent's Copper Shortsword
    note(f"overlap: scene strip x {x0 + 151}..{x0 + 330} floor {y0}, start x {S}; world spawn (the stand-in commander) {adm.get('spawn')}; kit {kit0}")

    def spawn(t, x, y, hold=False):
        r = admin("lab_hold_npc" if hold else "lab_spawn_enemy", type=t, x=x, y=y); spawned.append(r["who"]); return r["who"]

    def clear():
        for w in spawned:
            try: admin("lab_release_npc", who=w)
            except Exception: pass
        spawned.clear(); admin("lab_clear_hostiles")

    def ready(x=S):
        settle(tk); clear(); admin("lab_heal"); tool(tk, "resume"); tp(adm, x, F); time.sleep(0.6); events(tk, 0.2)

    def go(tool_name, max_s, args, heal=False, during=None, after_s=None):
        """starts a body action, polls until its action_done / action_failed event (or max_s); the outcome, the census of the trip, the rules that gave way, and the path."""
        admin("lab_overlap", agent=aid, reset=True)
        t0 = time.time(); tick0 = admin("state")["tick"]
        r = tool(tk, tool_name, **args)
        ev = None; path = []; fired = False
        while time.time() - t0 < max_s:
            for e in events(tk, 0.4, ["action_done", "action_failed"]):
                if e["kind"] in ("action_done", "action_failed"): ev = e
            b = body(tk); path.append((b.get("x"), b.get("y")))
            if heal: admin("lab_heal")
            if during and not fired and (after_s is None or time.time() - t0 >= after_s): during(); fired = True
            if ev: break
        if ev is None: tool(tk, "cancel_action")
        ov = admin("lab_overlap", agent=aid); b = body(tk)
        return dict(ok=bool(ev and ev["kind"] == "action_done"), why=((ev or {}).get("text") or "timeout")[:160], secs=round((admin("state")["tick"] - tick0) / 60.0, 1),
                    census=ov["census"], gave=ov["gave"], end=(b.get("x"), b.get("y")), path=path[::4], start=(r.get("result") or r)) 

    def ab(rule, trial, on_first=False):
        """the trial with the rule's switch off (Levy's system acts) and on (the action leads), off first unless on_first (a rule whose plain arm leaves a cooldown behind); the switch is left on."""
        def arm(v):
            admin("lab_overlap_switch", name=rule, on=v)
            try: return trial()
            finally: admin("lab_overlap_switch", name=rule, on=True)
        if on_first: on = arm(True); off = arm(False)
        else: off = arm(False); on = arm(True)
        note(f"overlap {rule} off: {json.dumps(off)[:900]}")
        note(f"overlap {rule} on: {json.dumps(on)[:900]}")
        return off, on

    def c(r, k): return r["census"].get(k, 0)

    try:
        # ---- 1. AGENTSTILL: two zombies walk up while the body mines a vein from where it stands; the combat AI's footwork walked a melee body off its spot
        def still(zombies=True):
            ready(S)
            admin("lab_set_tiles", tiles=[[S + 2 + dx, F - k, 7] for dx in range(3) for k in range(4)])   # 12 copper ore, 3 wide and 4 high beside the body: every block in reach from where it stands
            if zombies: spawn(3, S - 14, F - 1); spawn(3, S - 20, F - 1)
            r = go("body_mine_vein", 45, dict(tile=[S + 2, F]), heal=True)
            admin("lab_set_tiles", tiles=[[S + 2 + dx, F - k, -1] for dx in range(3) for k in range(4)])
            return r
        ctl = still(zombies=False)
        note(f"overlap AGENTSTILL control (no zombies): {json.dumps(ctl)[:500]}")
        off, on = ab("AGENTSTILL", still)
        check("overlap AGENTSTILL: with the switch off the combat AI's footwork took the body while its mine_vein held it still (the overlap, zombies coming at it)", c(off, "engage") > 0, json.dumps(off)[:400])
        check("overlap AGENTSTILL: with it on the action holds the body (the census shows hold, never the fight's footwork) and the vein is mined", c(on, "engage") == 0 and c(on, "hold") > 0 and on["ok"], json.dumps(on)[:400])

        # ---- 2. MARCHHOOK: a flier hangs 10 tiles over the walk; the body carries a grappling hook
        def flier():
            ready(S); admin("lab_ov_kit", agent=aid, hook=84)
            spawn(2, S + 14, F - 10, hold=True)
            r = go("body_go_to", 40, dict(tile=[S + 40, F]), heal=True)
            admin("lab_ov_kit", agent=aid, hook=0)
            return r
        off, on = ab("MARCHHOOK", flier)
        check("overlap MARCHHOOK: with the switch off a walking body with a hook started a hook up toward the flier it fought (the overlap)", c(off, "hook_altitude") > 0, json.dumps(off)[:400])
        check("overlap MARCHHOOK: with it on the walk starts no hook toward the flier and arrives", c(on, "hook_altitude") == 0 and on["ok"], json.dumps(on)[:400])

        # ---- 3. AGENTUNARMED: no weapon in hand, a zombie (held still) 30 tiles east, the goal 18 tiles east
        def unarmed():
            ready(S); admin("lab_ov_kit", agent=aid, weapon=0)
            spawn(3, S + 30, F - 1, hold=True)
            r = go("body_go_to", 30, dict(tile=[S + 18, F]))
            admin("lab_ov_kit", agent=aid, weapon=kit0_type)
            return r
        off, on = ab("AGENTUNARMED", unarmed)
        check("overlap AGENTUNARMED: with the switch off an unarmed body was walked off its go_to by the stand-away (the overlap)", c(off, "unarmed") > 0 and not off["ok"], json.dumps(off)[:400])
        check("overlap AGENTUNARMED: with it on the unarmed body walks its go_to to the goal", c(on, "unarmed") == 0 and on["ok"], json.dumps(on)[:400])

        # ---- 4. AGENTRESUPPLY: a dry bow (no arrows) and an Armory 20 tiles west; the goal 25 tiles east
        def resupply():
            ready(S); admin("lab_ov_kit", agent=aid, weapon=39, ammo=0)
            arm = admin("lab_ov_armory", x=S - 20, y=F)
            r = go("body_go_to", 35, dict(tile=[S + 25, F]))
            r["armory"] = arm
            admin("lab_ov_armory", x=S - 20, y=F, remove=True); admin("lab_ov_kit", agent=aid, weapon=kit0_type, ammo=0)
            return r
        off, on = ab("AGENTRESUPPLY", resupply, on_first=True)
        check("overlap AGENTRESUPPLY: with the switch off a body with a dry bow went on an Armory errand instead of its go_to (the overlap)", c(off, "resupply") > 0, json.dumps(off)[:400])
        check("overlap AGENTRESUPPLY: with it on the body walks its go_to and never heads for the Armory", c(on, "resupply") == 0 and on["ok"] and on["gave"].get("AGENTRESUPPLY", 0) > 0, json.dumps(on)[:400])

        # ---- 5. AGENTBODYGUARD: a ranged body that King Slime (harmless here) has in its sights, walking 35 tiles
        def boss():
            ready(S); admin("lab_ov_kit", agent=aid, weapon=39, ammo=40, ammo_n=500)
            w = spawn(50, S - 12, F - 2); admin("lab_ov_npc", who=w, damage=0); time.sleep(1.0)
            r = go("body_go_to", 40, dict(tile=[S + 35, F]), heal=True)
            r["boss"] = admin("lab_ov_npc", who=w)
            admin("lab_ov_kit", agent=aid, weapon=kit0_type, ammo=0)
            return r
        off, on = ab("AGENTBODYGUARD", boss)
        check("overlap AGENTBODYGUARD: with the switch off the bodyguard rule rewrote the walk's goal while a boss had the body in its sights (the overlap)", c(off, "bodyguard") > 0, json.dumps(off)[:400])
        check("overlap AGENTBODYGUARD: with it on the bodyguard rule never takes the walking body and the go_to arrives", c(on, "bodyguard") == 0 and on["ok"], json.dumps(on)[:400])

        # ---- 6. AGENTROUT: the body routs (as from a boss fight) a second into a 40-tile walk
        def rout():
            ready(S)
            try: return go("body_go_to", 40, dict(tile=[S + 40, F]), during=lambda: admin("lab_rout", agent=aid, on=True), after_s=1.0)
            finally: admin("lab_rout", agent=aid, on=False)
        off, on = ab("AGENTROUT", rout)
        check("overlap AGENTROUT: with the switch off the routed retreat took the walking body (the overlap)", c(off, "routed") > 0, json.dumps(off)[:400])
        check("overlap AGENTROUT: with it on the walk leads the routed body (still Routed) and arrives", c(on, "routed") == 0 and c(on, "rout_led") > 0 and on["ok"], json.dumps(on)[:400])

        # ---- 6b. AGENTROUT during a body_wait: a wait guards its spot (placefix LEVY_WAITGUARD: it strikes within 4 tiles), so the rout must not walk the waiting body off it either
        def rout_wait():
            ready(S); sx = body(tk)["x"]
            tool(tk, "body_wait", ticks=900); time.sleep(0.5)
            admin("lab_overlap", agent=aid, reset=True)
            admin("lab_rout", agent=aid, on=True); xs = []; t0 = time.time()
            try:
                while time.time() - t0 < 6.0: xs.append(body(tk)["x"]); time.sleep(0.5)
                ov = admin("lab_overlap", agent=aid)
            finally: admin("lab_rout", agent=aid, on=False); tool(tk, "cancel_action")
            return dict(drift=max(abs(x - sx) for x in xs), census=ov["census"], gave=ov["gave"], xs=xs[::2], start=sx)
        off, on = ab("AGENTROUT", rout_wait)
        note(f"overlap AGENTROUT during body_wait: off {json.dumps(off)[:400]} | on {json.dumps(on)[:400]}")
        check("overlap AGENTROUT + body_wait: with the switch off the rout walked the waiting body off its spot (the overlap)", off["drift"] > 4, json.dumps(off)[:300])
        check("overlap AGENTROUT + body_wait: with it on the waiting body keeps its spot (the wait leads, as WAITGUARD's guard does)", on["drift"] <= 4 and c(on, "rout_led") > 0, json.dumps(on)[:300])

        # ---- 7. AGENTFLEE: a Dungeon Guardian (held still) 45 tiles east; the goal 20 tiles east
        def flee():
            ready(S); spawn(68, S + 45, F - 3, hold=True)
            return go("body_go_to", 30, dict(tile=[S + 20, F]))
        off, on = ab("AGENTFLEE", flee)
        check("overlap AGENTFLEE: with the switch off the flee ran the walking body off (the overlap)", c(off, "flee") > 0 and not off["ok"], json.dumps(off)[:400])
        check("overlap AGENTFLEE: with it on the go_to arrives", c(on, "flee") == 0 and on["ok"], json.dumps(on)[:400])

        # ---- 8. AGENTFALLBACK: the Autonomous buff (a Spectator commander who read the Guide to Autonomy) at 20% life
        def fallback():
            ready(S); admin("lab_p2_switch", name="AGENTAUTONOMY", on=False)   # parity3: an Autonomous agent body is the levy rule now (AGENTAUTONOMY on takes the buff's effects off it)
            admin("lab_autonomous", agent=aid, on=True, life=20)
            try: return go("body_go_to", 30, dict(tile=[S + 30, F]))
            finally: admin("lab_autonomous", agent=aid, on=False); admin("lab_heal"); admin("lab_p2_switch", name="AGENTAUTONOMY", on=True)
        off, on = ab("AGENTFALLBACK", fallback)
        check("overlap AGENTFALLBACK: with the switch off the Autonomous fall-back took the wounded walking body (the overlap)", c(off, "fallback") > 0, json.dumps(off)[:400])
        check("overlap AGENTFALLBACK: with it on the go_to arrives", c(on, "fallback") == 0 and on["ok"], json.dumps(on)[:400])

        # ---- 9. AGENTHOOKFOLLOW: the commander swings on a hook 16 tiles east, 10 up, while the body (with a hook) walks 40 tiles
        def hookfollow():
            ready(S); admin("lab_ov_kit", agent=aid, hook=84)
            admin("lab_commander", x=S + 16, y=F - 10, grapple=True)
            try: return go("body_go_to", 40, dict(tile=[S + 40, F]))
            finally: admin("lab_commander", restore=True); admin("lab_ov_kit", agent=aid, hook=0)
        off, on = ab("AGENTHOOKFOLLOW", hookfollow)
        check("overlap AGENTHOOKFOLLOW: with the switch off the walking body started a hook after the commander on a hook (the overlap)", c(off, "hook_follow") > 0, json.dumps(off)[:400])
        check("overlap AGENTHOOKFOLLOW: with it on no hook goes after the commander and the go_to arrives", c(on, "hook_follow") == 0 and on["ok"], json.dumps(on)[:400])

        # ---- 10. AGENTOOA: the Old One's Army starts; the fix arm runs first (the plain arm takes the body off the field)
        ready(S)
        admin("lab_overlap", agent=aid, reset=True)
        admin("lab_ooa", on=True); time.sleep(3.0)
        o_on = admin("lab_overlap", agent=aid)
        admin("lab_overlap_switch", name="AGENTOOA", on=False); time.sleep(3.0)
        o_off = admin("lab_overlap", agent=aid)
        admin("lab_ooa", on=False); admin("lab_overlap_switch", name="AGENTOOA", on=True); time.sleep(1.0)
        rb = adm_try("lab_respawn_body", agent=aid); time.sleep(1.5)
        note(f"overlap AGENTOOA on: {json.dumps(o_on)[:400]} | off: {json.dumps(o_off)[:400]} | respawned {rb}")
        check("overlap AGENTOOA: with the switch on the Old One's Army leaves the agent body on the field", o_on["has_body"] and o_on["gave"].get("AGENTOOA", 0) > 0, json.dumps(o_on)[:300])
        check("overlap AGENTOOA: with it off the event took the agent body off the field (the overlap)", not o_off["has_body"], json.dumps(o_off)[:300])

        # ---- 11. AGENTROOM: the army fills "Soldiers on screen" (5 ordinary bodies under a cap of 5); the agent body dies and is due to respawn at once
        def room():
            ready(S)
            rr = admin("lab_ov_room", cap=5, n=5)
            admin("lab_overlap", agent=aid, reset=True)
            admin("lab_kill", agent=aid); time.sleep(1.0); tool(tk, "resume")
            admin("lab_fast_respawn", agent=aid, ticks=30); time.sleep(3.0); tool(tk, "resume")
            o = admin("lab_overlap", agent=aid)
            admin("lab_ov_room", cap=rr["cap_was"], drop=rr["made"])
            for _ in range(6):
                if admin("lab_overlap", agent=aid)["has_body"]: break
                adm_try("lab_fast_respawn", agent=aid, ticks=1); tool(tk, "resume"); time.sleep(1.0)
            if not admin("lab_overlap", agent=aid)["has_body"]: adm_try("lab_respawn_body", agent=aid); time.sleep(1.0)
            return dict(has_body=o["has_body"], gave=o["gave"], bodies_before=rr["bodies"], cap=rr["cap"])
        off, on = ab("AGENTROOM", room, on_first=True)
        check("overlap AGENTROOM: with the switch off the agent body waited off the field while the army filled the render cap (the overlap)", not off["has_body"], json.dumps(off)[:300])
        check("overlap AGENTROOM: with it on the agent body respawns whatever the render cap", on["has_body"] and on["gave"].get("AGENTROOM", 0) > 0, json.dumps(on)[:300])

        # ---- 12. AGENTRESERVE: the agent's card in the Barracks panel gets Reserve (Stand down all asks it of every levy)
        def reserve():
            ready(S)
            admin("lab_overlap", agent=aid, reset=True)
            r = admin("lab_ov_reserve", agent=aid); time.sleep(0.5)
            o = admin("lab_overlap", agent=aid)
            admin("lab_ov_reserve", agent=aid, unreserve=True); time.sleep(1.0)
            return dict(has_body=o["has_body"], gave=o["gave"], demobilized=r["demobilized"])
        off, on = ab("AGENTRESERVE", reserve, on_first=True)
        check("overlap AGENTRESERVE: with the switch off a Reserve order took the agent body off the field (the overlap)", off["demobilized"] and not off["has_body"], json.dumps(off)[:300])
        check("overlap AGENTRESERVE: with it on the agent body is never stood down by a Levy order", not on["demobilized"] and on["has_body"] and on["gave"].get("AGENTRESERVE", 0) > 0, json.dumps(on)[:300])

        # ---- the reflexes, measured (not changed): a walk past three hopping slimes; the census shows the dodge, the knockback and the march
        ready(S)
        for k in range(3): spawn(1, S + 10 + 9 * k, F - 1)
        rx = go("body_go_to", 45, dict(tile=[S + 45, F]), heal=True)
        note(f"overlap reflexes (3 slimes on a 45-tile walk): {json.dumps(rx)[:700]}")
        check("overlap: the walk past three slimes arrives (the dodge, the knockback and the hop are reflexes that leave the goal alone)", rx["ok"], json.dumps(rx)[:300])
    finally:
        try:
            clear(); admin("lab_commander", restore=True); admin("lab_ooa", on=False); admin("lab_rout", agent=aid, on=False)
            for n in ("AGENTSTILL", "MARCHHOOK", "AGENTUNARMED", "AGENTRESUPPLY", "AGENTBODYGUARD", "AGENTROUT", "AGENTFLEE", "AGENTFALLBACK", "AGENTHOOKFOLLOW", "AGENTOOA", "AGENTROOM", "AGENTRESERVE"): admin("lab_overlap_switch", name=n, on=True)
            if not admin("lab_overlap", agent=aid)["has_body"]: adm_try("lab_respawn_body", agent=aid)
            admin("lab_ov_kit", agent=aid, weapon=3507, ammo=0, hook=0)
            admin("lab_set_time", day=clock0["day"], time=clock0["time"]); admin("lab_heal"); settle(tk)
        except Exception as e: note(f"overlap cleanup: {e}")


def e2e_parity2(tk, adm):
    """parity2 and parity3 (tools/agents/PARITY_AUDIT.md): an agent body against a player's rules, checked against Terraria's own player code. Each rule is A/B'd in this one server with its switch off (Levy's rule for a levy)
    and on (the player's rule); the switch is put back to its default after (every switch is on by default: Eve 12-23, "Agents should use the exact same measurements as players"). Also the fight_losing event: it fires in a losing
    fight and not in an even one; and the hit event names what hit the body.
    --p2-only defaults,formation,fight,iframes,death,drown,lava,whip,dodge,levydodge,mana,usespeed,hazards,meleehit,armory,stations,levy,autonomy,officers,services,hitby runs some groups (AL_MOVE_ARGS)."""
    x0, y0 = adm["x0"], adm["y0"]; aid = adm["id"]; F = y0 - 1
    admin("lab_fix_scene", kind="strip"); admin("lab_heal"); admin("lab_clear_hostiles"); settle(tk)
    clock0 = admin("lab_set_time"); admin("lab_set_time", day=True)
    S = x0 + 200   # the start column on the strip (a flat brick floor at y0, open sky over it)
    spawned = []
    kit0_type = 3507   # the lab agent's Copper Shortsword
    made2 = [False]
    only = set(x for x in A.p2_only.split(",") if x)
    sw0 = admin("lab_p2_switch"); defaults = sw0["defaults"]
    pause0 = admin("lab_set_pause_on", setting="none")   # the lab's hp_low freeze would stop the world under a fight; put back at the end
    note(f"parity2: scene strip floor {y0}, start x {S}; switches {json.dumps(sw0)}; pause_on was {pause0}")

    def spawn(t, x, y, hold=False):
        r = admin("lab_hold_npc" if hold else "lab_spawn_enemy", type=t, x=x, y=y); spawned.append(r["who"]); return r["who"]

    def clear():
        for w in spawned:
            try: admin("lab_release_npc", who=w)
            except Exception: pass
        spawned.clear(); admin("lab_clear_hostiles")

    def ready(x=S):
        settle(tk); clear(); admin("lab_heal"); tool(tk, "resume"); tp(adm, x, F); time.sleep(0.6); events(tk, 0.2)

    def sw(name, on): admin("lab_p2_switch", name=name, on=on)

    def ab(name, trial):
        """the trial with the switch off (Levy's rule), then on (the player's rule); the switch goes back to its default."""
        try:
            sw(name, False); off = trial()
            sw(name, True); on = trial()
        finally: sw(name, defaults[name])
        note(f"parity2 {name} off: {json.dumps(off)[:700]}"); note(f"parity2 {name} on: {json.dumps(on)[:700]}")
        return off, on

    def gaps_of(drops):
        t = [d[0] for d in drops]; g = [b - a for a, b in zip(t, t[1:])]
        return g, (max(set(g), key=g.count) if g else None)

    def heal_loop(secs, below, to):
        t0 = time.time()
        while time.time() - t0 < secs:
            time.sleep(0.4); b = body(tk)
            if b.get("hp") is not None and b["hp"] < below: admin("lab_p2_life", agent=aid, life=to); tool(tk, "resume")

    def revive_p2(max_s=60):
        t0 = time.time()
        while time.time() - t0 < max_s:
            r = admin("lab_fast_respawn", agent=aid, ticks=1)
            if not r.get("dead") and admin("lab_p2_body", agent=aid).get("has_body"): time.sleep(0.5); return True
            time.sleep(0.5)
        adm_try("lab_respawn_body", agent=aid); time.sleep(1.0); return False

    def sentences(t): return [x for x in t.split(". ") if x]

    # ---------------------------------------------------------------- TASK 1. AGENTFORMATION (decided: on by default)
    def g_formation():
        ready(S)
        admin("lab_second_agent", id="p2b", name="Pvt. Second", x=S + 3, y=F); made2[0] = True
        admin("lab_p2_levies", n=5, x=S - 8, y=F, step=2); time.sleep(1.5)
        fm = admin("lab_p2_formation", agent=aid, agent2="p2b", damage=50)
        note(f"parity2 AGENTFORMATION: {json.dumps(fm)}")
        off, on = fm["off"], fm["on"]
        check("parity2 AGENTFORMATION: with the switch off the agent body takes formation defense from the levies near it (Levy's rule)", off["agent_dr"] > 0 and off["agent_hit"] < on["agent_hit"], json.dumps(off))
        check("parity2 AGENTFORMATION: with it on the agent body gets no cut and takes the plain hit; the second agent body beside it gets none either", on["agent_dr"] == 0 and on["agent2_dr"] == 0 and on["agent_hit"] > off["agent_hit"] and off["agent2_dr"] > 0 and on["agent2_hit"] > off["agent2_hit"], json.dumps(on))
        check("parity2 AGENTFORMATION: an ordinary levy's formation is the same in both arms and still counts the agent bodies near it", off["control_dr"] == on["control_dr"] and on["control_hit"] == off["control_hit"] and on["control_dr"] > fm["control_without_agents_dr"] >= 0, json.dumps(fm)[:400])
        admin("lab_p2_levies", drop=True); admin("lab_remove_agent", agent="p2b"); made2[0] = False

    # ---------------------------------------------------------------- TASK 2. fight_losing: the body held at a spot with a zombie held against it (a steady stream of contact hits)
    def fight(weapon, zlife, zdmg, secs, stop_when_dead=True):
        ready(S); admin("lab_ov_kit", agent=aid, weapon=weapon); time.sleep(0.3)
        admin("lab_p2_pin", agent=aid, x=S, y=F)
        w = spawn(3, S + 1, F - 1, hold=True)
        admin("lab_npc", who=w, life=zlife); admin("lab_ov_npc", who=w, damage=zdmg)
        admin("lab_p2_fight", agent=aid, reset=True); f0 = admin("lab_p2_fight", agent=aid)
        evs = []; t0 = time.time(); low = 10 ** 6; dead_at = None
        try:
            while time.time() - t0 < secs:
                evs += events(tk, 0.4)
                b = body(tk); hp = b.get("hp")
                if hp is not None:
                    low = min(low, hp)
                    if hp < 45: admin("lab_p2_life", agent=aid, life=95); tool(tk, "resume")
                z = admin("lab_enemy_pos", who=w)
                if not z["active"] or z["life"] <= 0:
                    if dead_at is None: dead_at = round(time.time() - t0, 1)
                    if stop_when_dead: break
        finally: admin("lab_p2_pin", agent=aid, off=True)
        f1 = admin("lab_p2_fight", agent=aid); z = admin("lab_enemy_pos", who=w)
        fl = [e for e in evs if e["kind"] == "fight_losing"]
        return dict(fired=f1["fired"] - f0["fired"], events=[e["text"] for e in fl], data=[e.get("data") for e in fl][:1], hits=f1.get("hits_taken", 0) - f0.get("hits_taken", 0), low=low, zombie_alive=z["active"] and z["life"] > 0, zombie_life=z["life"], zombie_dead_s=dead_at, kinds=sorted({e["kind"] for e in evs}))

    def g_fight():
        lose = fight(0, 3000, 10, 12.0, stop_when_dead=False)
        note(f"parity2 fight_losing, losing (no weapon, a 3000-life zombie): {json.dumps(lose)[:900]}")
        txt = lose["events"][0] if lose["events"] else ""
        check("parity2 fight_losing: an unarmed body under a zombie it cannot hurt is told it is losing, once in 12 s (the throttle)", len(lose["events"]) == 1 and lose["fired"] == 1 and lose["hits"] >= 6, json.dumps(lose)[:400])
        check("parity2 fight_losing: the event names the attacker, how hard it hits, the life left and that the body's hits have not hurt it", "losing a fight with Zombie" in txt and "damage in" in txt and "your life is" in txt and "have not hurt it" in txt and (lose["data"][0] or {}).get("dealt") == 0, txt)
        check("parity2 fight_losing: the text is at most 4 sentences with no word in capitals", 1 <= len(sentences(txt)) <= 4 and not any(w.isupper() and len(w) > 2 for w in txt.replace("(", " ").replace(")", " ").replace(",", " ").replace(";", " ").split()), txt)
        trade = fight(273, 6000, 30, 8.0, stop_when_dead=False)
        note(f"parity2 fight_losing, losing while trading back (Night's Edge against a 6000-life zombie hitting for 30): {json.dumps(trade)[:900]}")
        t2 = trade["events"][0] if trade["events"] else ""
        check("parity2 fight_losing: a body whose hits land but cannot keep up is told it is losing, with what its hits took", len(trade["events"]) >= 1 and "your hits took" in t2 and (trade["data"][0] or {}).get("dealt", 0) > 0, json.dumps(trade)[:400])
        even = fight(273, 300, 10, 15.0)
        note(f"parity2 fight_losing, even (Night's Edge against a 300-life zombie hitting for 10): {json.dumps(even)[:900]}")
        check("parity2 fight_losing: an armed body that takes hits and trades them back (its zombie goes down) is not told it is losing", even["hits"] >= 2 and not even["zombie_alive"] and len(even["events"]) == 0 and even["fired"] == 0, json.dumps(even)[:400])
        admin("lab_ov_kit", agent=aid, weapon=kit0_type)

    # ---------------------------------------------------------------- TASK 3 fixes (on by default): a Terraria mechanic a player with the same gear gets differently
    def g_iframes():
        ifr = admin("lab_p2_iframes", agent=aid)
        note(f"parity2 AGENTIFRAMES windows: {json.dumps(ifr)}")
        check("parity2 AGENTIFRAMES: the body's post-hit window is Levy's 0.75 of a player's with the switch off and Player.Hurt's own (40, 20 for a 1-damage hit) with it on", ifr["off"] == [30, 15] and ifr["on"] == [40, 20], json.dumps(ifr))
        def hit_gaps():
            ready(S); admin("lab_ov_kit", agent=aid, weapon=0); admin("lab_p2_pin", agent=aid, x=S, y=F)
            w = spawn(3, S + 1, F - 1, hold=True); admin("lab_npc", who=w, life=5000); admin("lab_ov_npc", who=w, damage=5)
            admin("lab_p2_watch", agent=aid)
            try: heal_loop(5.0, 45, 95)
            finally:
                dr = admin("lab_p2_watch", agent=aid, read=True)["drops"]; admin("lab_p2_watch", agent=aid, off=True); admin("lab_p2_pin", agent=aid, off=True); clear(); admin("lab_ov_kit", agent=aid, weapon=kit0_type)
            g, mode = gaps_of(dr)
            return dict(hits=len(dr), mode=mode, gaps=g[:14])
        off, on = ab("AGENTIFRAMES", hit_gaps)
        check("parity2 AGENTIFRAMES: under a zombie that keeps touching it the body is hit every 30 ticks with the switch off and every 40 with it on (a player's 40)", off["mode"] == 30 and on["mode"] == 40, f"off {off} on {on}")

    def die(mode=-1, boss=False):
        ready(S)
        if boss: bw = spawn(50, S + 12, F - 3); admin("lab_ov_npc", who=bw, damage=0); time.sleep(0.6)
        try: r = admin("lab_p2_die", agent=aid, coins=[1, 3, 5, 7], gem=True, mode=mode)
        finally:
            time.sleep(0.6); clear(); revive_p2()
        return r

    def g_death():
        sw("AGENTRESPAWN", False); sw("AGENTDEATHDROP", False)
        try: d_off = die()
        finally: sw("AGENTRESPAWN", True); sw("AGENTDEATHDROP", True)
        d_on = die(); d_exp = die(mode=1); d_mst = die(mode=2); d_boss = die(boss=True)
        sw("AGENTRESPAWN", defaults["AGENTRESPAWN"]); sw("AGENTDEATHDROP", defaults["AGENTDEATHDROP"])
        for k, v in (("off", d_off), ("on classic", d_on), ("on expert", d_exp), ("on master", d_mst), ("on classic, boss near", d_boss)): note(f"parity2 death {k}: {json.dumps(v)}")
        check("parity2 AGENTRESPAWN: an agent body waits Levy's 60 s with the switch off and a player's 10 s with it on (Classic, no boss)", d_off["respawn_timer"] == 3600 and d_on["respawn_timer"] == 600, f"{d_off['respawn_timer']} {d_on['respawn_timer']}")
        check("parity2 AGENTRESPAWN: Expert and Master wait 15 s, and a boss near the body adds 10 s (Player.GetRespawnTime on a server)", d_exp["respawn_timer"] == 900 and d_mst["respawn_timer"] == 900 and d_boss["respawn_timer"] == 1200, f"{d_exp['respawn_timer']} {d_mst['respawn_timer']} {d_boss['respawn_timer']}")
        fo = d_off["fell"]; fc = d_on["fell"]; fe = d_exp["fell"]; fm2 = d_mst["fell"]
        check("parity2 AGENTDEATHDROP: with the switch off a softcore death drops half the coins' value, reminted, and keeps the Large Ruby (Levy's rule)", fo.get("Platinum Coin", 0) == 0 and fo.get("Gold Coin", 0) == 51 and "Large Ruby" not in fo, json.dumps(d_off))
        check("parity2 AGENTDEATHDROP: with it on Classic drops each stack but half of it (1 platinum, 2 gold, 3 silver, 4 copper) and the Large Ruby, as Player.DropCoins and KillMe do", fc == {"Platinum Coin": 1, "Gold Coin": 2, "Silver Coin": 3, "Copper Coin": 4, "Large Ruby": 1} and d_on["kept"] == {"Gold Coin": 1, "Silver Coin": 2, "Copper Coin": 3}, json.dumps(d_on))
        check("parity2 AGENTDEATHDROP: Expert keeps a quarter of each stack and Master keeps none", fe == {"Platinum Coin": 1, "Gold Coin": 3, "Silver Coin": 4, "Copper Coin": 6, "Large Ruby": 1} and fm2 == {"Platinum Coin": 1, "Gold Coin": 3, "Silver Coin": 5, "Copper Coin": 7, "Large Ruby": 1}, f"{json.dumps(d_exp)} | {json.dumps(d_mst)}")

    def pool(cx, kind, depth, wall_h):
        """a pool of liquid on the floor, 3 wide and depth deep, held by stone walls wall_h high; returns the liquid seen in it"""
        admin("lab_set_tiles", tiles=[[cx - 2, F - k, 1] for k in range(wall_h)] + [[cx + 2, F - k, 1] for k in range(wall_h)])
        admin("lab_liquid", kind=kind, tiles=[[cx + dx, F - k] for dx in (-1, 0, 1) for k in range(depth)])
        return admin("lab_liquid_box", x0=cx - 1, x1=cx + 1, y0=F - depth + 1, y1=F)

    def unpool(cx, wall_h): admin("lab_set_tiles", tiles=[[cx + dx, F - k, -1] for dx in range(-2, 3) for k in range(wall_h)])

    def g_drown():
        WX = S + 30
        def drown():
            ready(WX); admin("lab_p2_pin", agent=aid, x=WX, y=F)
            lq = pool(WX, "water", 4, 5)
            time.sleep(0.6); b0 = admin("lab_p2_body", agent=aid); admin("lab_p2_breath", agent=aid, breath=2)
            try: heal_loop(3.0, 45, 95); b1 = admin("lab_p2_body", agent=aid)
            finally: admin("lab_p2_pin", agent=aid, off=True); unpool(WX, 5)
            return dict(liquid_tiles=len(lq), wet=b0.get("wet"), drown_hits=b1["drown_hits"] - b0["drown_hits"], drown_damage=b1["drown_damage"] - b0["drown_damage"], breath=b1.get("breath"))
        off, on = ab("AGENTDROWN", drown)
        check("parity2 AGENTDROWN: with the switch off (and the setting at its default, off) the body never drowns under water with no breath left", off["wet"] and off["drown_hits"] == 0, json.dumps(off))
        check("parity2 AGENTDROWN: with it on the body drowns as a player does (Player.CheckDrowning: 2 life a step with the meter empty)", on["wet"] and on["drown_hits"] > 3 and on["drown_damage"] >= 2 * on["drown_hits"], json.dumps(on))

    def g_lava():
        LX = S + 60
        def lava():
            ready(LX); admin("lab_p2_body", agent=aid, crystals=15, fruit=20); time.sleep(1.0); admin("lab_heal")
            admin("lab_p2_pin", agent=aid, x=LX, y=F)
            lq = pool(LX, "lava", 2, 3); admin("lab_p2_watch", agent=aid, trace=6); time.sleep(0.5); b0 = admin("lab_p2_body", agent=aid)
            try: heal_loop(3.0, 200, 480); b = admin("lab_p2_body", agent=aid); lq1 = admin("lab_liquid_box", x0=LX - 1, x1=LX + 1, y0=F - 1, y1=F)
            finally:
                wr = admin("lab_p2_watch", agent=aid, read=True); dr = wr["drops"]; note(f"parity2 lava trace: {json.dumps(wr.get('trace', []))[:900]}"); admin("lab_p2_watch", agent=aid, off=True); admin("lab_p2_pin", agent=aid, off=True)
                unpool(LX, 3); tp(adm, S, F); admin("lab_p2_body", agent=aid, crystals=0, fruit=0); time.sleep(0.5); admin("lab_heal")
            big = [d for d in dr if d[1] >= 20]; g, mode = gaps_of(big)
            return dict(liquid=len(lq), liquid_end=len(lq1), at=(b0.get("x"), b0.get("y")), lava_wet0=b0.get("lava_wet"), lava_wet=b.get("lava_wet"), hits=len(big), dmg=sorted(set(d[1] for d in big))[:6], mode_gap=mode, on_fire=b["buffs"].get("On Fire!", 0), max_life=b.get("life_max"))
        off, on = ab("AGENTLAVA", lava)
        # a tick's drop can carry the On Fire! tick (1 life) with the strike
        check("parity2 AGENTLAVA: with the switch off lava strikes the body as an NPC: 50 every 30 ticks", off["hits"] >= 3 and off["mode_gap"] == 30 and off["dmg"] and all(50 <= d <= 52 for d in off["dmg"]), json.dumps(off))
        check("parity2 AGENTLAVA: with it on as a player (Player.Update's lava block): 80 (no defense) every 40 ticks and On Fire!", on["hits"] >= 3 and on["mode_gap"] == 40 and on["dmg"] and all(80 <= d <= 82 for d in on["dmg"]) and on["on_fire"] > 0, json.dumps(on))

    def g_whip():
        def whip():
            ready(S); admin("lab_ov_kit", agent=aid, weapon=4672); admin("lab_p2_pin", agent=aid, x=S, y=F)
            w = spawn(3, S + 5, F - 1, hold=True); admin("lab_p2_npc", who=w, life=20000, defense=0)
            t0 = admin("state")["tick"]
            try: heal_loop(4.0, 45, 95)
            finally:
                hits = admin("lab_p2_dealt", agent=aid, since=t0); admin("lab_p2_pin", agent=aid, off=True); clear(); admin("lab_ov_kit", agent=aid, weapon=kit0_type)
            d = sorted(h[1] for h in hits)
            return dict(hits=len(d), median=d[len(d) // 2] if d else 0, max=d[-1] if d else 0)
        off, on = ab("AGENTWHIP", whip)
        check("parity2 AGENTWHIP: with the switch off a Leather Whip lash hits for about 4x its 14 damage (Levy's WhipRealDamageMult), with it on for about its 14 (a player's lash)", off["hits"] > 0 and on["hits"] > 0 and off["median"] >= 40 and 10 <= on["median"] <= 20, f"off {off} on {on}")

    def g_dodge():
        ready(S); w = spawn(3, S + 20, F - 1, hold=True)
        admin("lab_p2_acc", agent=aid, slot=0, item=963); time.sleep(1.5)
        belt = admin("lab_p2_dodge", agent=aid, who=w, n=300, clear=False)
        admin("lab_p2_acc", agent=aid, slot=0, item=3223); time.sleep(1.5)
        brain = admin("lab_p2_dodge", agent=aid, who=w, n=300, clear=True)
        brain_cd = admin("lab_p2_dodge", agent=aid, who=w, n=60, clear=False)
        admin("lab_p2_acc", agent=aid, slot=0, item=0); clear()
        note(f"parity2 AGENTDODGE: belt {json.dumps(belt)} | brain {json.dumps(brain)} | brain without clearing its cooldown {json.dumps(brain_cd)}")
        check("parity2 AGENTDODGE: with a Black Belt the body never dodges with the switch off and dodges about 1 hit in 10 with it on (Player.Hurt)", belt["black_belt"] and belt["off"] == 0 and 12 <= belt["on"] <= 55, json.dumps(belt))
        check("parity2 AGENTDODGE: with a Brain of Confusion it dodges about 1 in 6 with the switch on, never with it off, and its 4 s cooldown holds the next dodge back", brain["off"] == 0 and 25 <= brain["on"] <= 80 and brain_cd["on"] <= 1, f"{json.dumps(brain)} | {json.dumps(brain_cd)}")

    def g_levydodge():
        """LEVYDODGE (levymove, Eve 12-23 "Dodge accessories should work for levies"): the vanilla dodges on an ORDINARY levy, one check per accessory, switch off (Levy's rule before) and on (Player.Hurt's rule).
        The sequence is the one its contact and projectile hits take; path=roll is a fall's or a spike's. Numbers from tML 2026.08 Player.Hurt / NinjaDodge / BrainOfConfusionDodge / ShadowDodge / UpdateBuffs / OnHurt_Part3."""
        ready(S); w = spawn(3, S + 20, F - 1, hold=True)
        lv = admin("lab_p2_levies", n=1, x=S + 6, y=F, name="Dodge Levy")["made"][0]; time.sleep(1.0)
        try:
            def run(**kw): return admin("lab_p2_levy_dodge", levy=lv, **kw)
            belt = run(who=w, n=300, clear=False, acc=[963], boots=0)
            ninja = run(who=w, n=300, clear=False, acc=[0], boots=984)
            brain = run(who=w, n=300, clear=True, acc=[3223], boots=0)
            brain_cd = run(who=w, n=60, clear=False, acc=[3223])
            brain_long = run(who=w, n=300, clear=True, acc=[3223, 554])
            roll = run(who=w, n=300, clear=False, acc=[963], path="roll")
            crit = run(acc=[3223], crit=True)
            conf = run(acc=[3223], confuse=6, n=20)
            holy = run(acc=[0], armor=[553, 551, 552], holy=True)
            holy_long = run(acc=[554], armor=[553, 551, 552], holy=True)
            for k, v in (("belt", belt), ("ninja", ninja), ("brain", brain), ("brain_cd", brain_cd), ("brain_long", brain_long), ("roll", roll), ("crit", crit), ("confuse", conf), ("holy", holy), ("holy_long", holy_long)):
                note(f"levymove LEVYDODGE {k}: {json.dumps(v)}")
            check("levymove LEVYDODGE: an ordinary levy with a Black Belt never dodges with the switch off and dodges about 1 hit in 10 with it on, with the player's 80-tick window (Player.NinjaDodge)",
                  belt["black_belt"] and belt["off"] == 0 and 12 <= belt["on"] <= 55 and belt["window"] == 80 and belt["agent_counted"] == 0, json.dumps(belt))
            check("levymove LEVYDODGE: Master Ninja Gear in the boots slot gives the same Black Belt dodge (Player.ApplyEquipFunctional sets blackBelt for item 984)",
                  ninja["black_belt"] and ninja["off"] == 0 and 12 <= ninja["on"] <= 55 and ninja["window"] == 80, json.dumps(ninja))
            check("levymove LEVYDODGE: with a Brain of Confusion it dodges about 1 in 6 with the switch on, never with it off, and the dodge leaves Cerebral Mindtrick on (Player.BrainOfConfusionDodge)",
                  brain["brain_item"] != "" and brain["off"] == 0 and 25 <= brain["on"] <= 80 and brain["window"] == 80 and brain["brain"] == brain["on"], json.dumps(brain))
            check("levymove LEVYDODGE: the Brain of Confusion's 4 s cooldown holds the next dodge back (no second dodge while buff 321 is on)", brain_cd["off"] == 0 and brain_cd["on"] <= 1, json.dumps(brain_cd))
            check("levymove LEVYDODGE: with a Cross Necklace the window after a dodge is 120 ticks (longInvince)", brain_long["long_invince"] and brain_long["window"] == 120 and brain_long["on"] >= 25, json.dumps(brain_long))
            check("levymove LEVYDODGE: a fall's or a spike's hit rolls the same dodge (Player.Update and ApplyTouchDamage hand it to Player.Hurt, dodgeable)", roll["off"] == 0 and 12 <= roll["on"] <= 55 and roll["window"] == 80, json.dumps(roll))
            check("levymove LEVYDODGE: Cerebral Mindtrick gives the dummy +10% crit and +10% summon damage (Player.UpdateBuffs, buff 321)",
                  abs(crit["crit_with"] - crit["crit_without"] - 10) < 1e-3 and abs(crit["summon_with"] - crit["summon_without"] - 0.1) < 1e-4, json.dumps(crit))
            check("levymove LEVYDODGE: a struck Brain of Confusion wearer confuses enemies beside it with the switch on, none with it off (Player.OnHurt_Part3: a chance of (300 + 2 x damage) / 500 each)",
                  conf["confuse_slimes"] == 6 and conf["confused_off"] == 0 and 40 <= conf["confused_on"] <= 115, json.dumps(conf))
            check("levymove LEVYDODGE: the Hallowed dodge keeps its 80-tick window without a Cross Necklace in both arms", holy["on_hit_dodge"] and holy["holy_off"] == 80 and holy["holy_on"] == 80, json.dumps(holy))
            check("levymove LEVYDODGE: with a Cross Necklace the Hallowed dodge's window is 120 ticks with the switch on, 80 with it off (Player.ShadowDodge: longInvince ? 120 : 80)", holy_long["on_hit_dodge"] and holy_long["holy_off"] == 80 and holy_long["holy_on"] == 120, json.dumps(holy_long))
            # live: the levy pinned in a held zombie that hits for 1, a Black Belt and a Brain of Confusion on it; 12 s with the switch off, 12 s with it on (healed at the start of each)
            admin("lab_p2_levy_dodge", levy=lv, acc=[963, 3223], boots=0); admin("lab_p2_npc", who=w, damage=1, life=200000)   # (the levy fights back: the zombie must outlast both phases)
            admin("lab_p2_pin", levy=lv, x=S + 20, y=F - 1)
            def live(on):
                admin("lab_p2_levy_counts", set=on); tool(tk, "resume"); c0 = admin("lab_p2_levy_counts", levy=lv, heal=True); time.sleep(12.0); c1 = admin("lab_p2_levy_counts", levy=lv)
                zm = admin("lab_p2_npc", who=w)
                return dict(hits=c1["hits"] - c0["hits"], dodges=(c1["belt"] - c0["belt"]) + (c1["brain"] - c0["brain"]), life=c1["life"], life_max=c1["life_max"], zombie_active=zm["active"], zombie_life=zm["life"])
            try: loff = live(False); lon = live(True)
            finally: admin("lab_p2_levy_counts", set=True); admin("lab_p2_pin", off=True)
            note(f"levymove LEVYDODGE live: off {json.dumps(loff)} | on {json.dumps(lon)}")
            check("levymove LEVYDODGE: in a real contact fight the ordinary levy is hit and never dodges with the switch off, and dodges with it on", loff["hits"] > 10 and loff["dodges"] == 0 and lon["hits"] > 10 and lon["dodges"] >= 1, f"off {loff} on {lon}")
        finally:
            admin("lab_p2_levies", drop=True); clear()

    def g_mana():
        def mana():
            ready(S); admin("lab_p2_body", agent=aid, mana_crystals=4); time.sleep(1.2)
            admin("lab_p2_mana", agent=aid, mana=100); time.sleep(0.4)
            t0 = admin("state")["tick"]; admin("lab_p2_mana", agent=aid, mana=0)
            time.sleep(3.0)
            t1 = admin("state")["tick"]; m = admin("lab_p2_mana", agent=aid, ref_ticks=max(1, t1 - t0), ref_from=0, ref_seen=100)
            return dict(max=m["max"], mana=m["mana"], player_ref=m.get("ref"), ticks=t1 - t0)
        try: off, on = ab("AGENTMANA", mana)
        finally: admin("lab_p2_body", agent=aid, mana_crystals=0)
        check("parity2 AGENTMANA: with the switch off an emptied 100-mana pool refills at Levy's flat rate, well past a player's", off["max"] == 100 and off["mana"] > (off["player_ref"] or 0) + 15, json.dumps(off))
        check("parity2 AGENTMANA: with it on it refills as a player's does (Player.UpdateManaRegen: within 6 of a fresh Player's own pass over the same ticks)", on["max"] == 100 and on["player_ref"] is not None and abs(on["mana"] - on["player_ref"]) <= 6, json.dumps(on))

    def g_usespeed():
        ready(S); admin("lab_p2_acc", agent=aid, slot=0, item=211); time.sleep(1.5)
        ut = admin("lab_p2_usetime", agent=aid, item=273)
        admin("lab_p2_acc", agent=aid, slot=0, item=0)
        note(f"parity2 AGENTUSESPEED: {json.dumps(ut)}")
        check("parity2 AGENTUSESPEED: with Feral Claws the body swings a Night's Edge at its listed use time with the switch off and at a player's use time and animation with it on", ut["off"] == [ut["use_time"], ut["use_anim"]] and ut["on"] == ut["player"] and ut["on"][0] < ut["use_time"] and ut["melee_speed"] > 1.0, json.dumps(ut))

    def g_hazards():
        HX = S + 90
        floor0 = admin("lab_tiles", at=[[HX + dx, y0] for dx in (-1, 0, 1)])
        def hot():
            ready(HX); admin("lab_set_tiles", tiles=[[HX + dx, y0, 58] for dx in (-1, 0, 1)])   # hellstone under the body
            admin("lab_p2_pin", agent=aid, x=HX, y=F); admin("lab_p2_watch", agent=aid)
            try: time.sleep(2.0); b = admin("lab_p2_body", agent=aid)
            finally:
                dr = admin("lab_p2_watch", agent=aid, read=True)["drops"]; admin("lab_p2_watch", agent=aid, off=True); admin("lab_p2_pin", agent=aid, off=True)
                admin("lab_set_tiles", tiles=[[HX + dx, y0, floor0[i]] for i, dx in enumerate((-1, 0, 1))]); admin("lab_heal")
            return dict(buffs=b["buffs"], lost=sum(d[1] for d in dr))
        off, on = ab("AGENTHAZARDS", hot)
        check("parity2 AGENTHAZARDS: with the switch off a body on hellstone catches Levy's On Fire! (3 s, 4 life a second)", "On Fire!" in off["buffs"] and "Burning" not in off["buffs"], json.dumps(off))
        check("parity2 AGENTHAZARDS: with it on it burns as a player does (Player.ApplyTouchDamage: Burning while touched, 30 life a second)", "Burning" in on["buffs"] and on["lost"] >= 2 * max(1, off["lost"]) and on["lost"] >= 30, json.dumps(on))
        def sand():
            ready(HX); admin("lab_p2_pin", agent=aid, x=HX, y=F)
            admin("lab_set_tiles", tiles=[[HX, F - k, 53] for k in range(3)])   # a column of sand where the body stands
            h0 = admin("lab_p2_hazard", agent=aid); admin("lab_p2_watch", agent=aid)
            try: time.sleep(2.0); b = admin("lab_p2_body", agent=aid); h1 = admin("lab_p2_hazard", agent=aid)
            finally:
                dr = admin("lab_p2_watch", agent=aid, read=True)["drops"]; admin("lab_p2_watch", agent=aid, off=True); admin("lab_p2_pin", agent=aid, off=True)
                admin("lab_set_tiles", tiles=[[HX + dx, F - k, -1] for dx in (-1, 0, 1) for k in range(4)]); admin("lab_heal")
            return dict(buffs=b["buffs"], lost=sum(d[1] for d in dr), suffocate_ticks=h1["suffocate_ticks"] - h0["suffocate_ticks"])
        off, on = ab("AGENTHAZARDS", sand)
        check("parity2 AGENTHAZARDS: with the switch off a body inside sand never suffocates (Levy's rule)", off["suffocate_ticks"] == 0 and "Suffocation" not in off["buffs"], json.dumps(off))
        check("parity2 AGENTHAZARDS: with it on it suffocates as a player does (Suffocation after 5 touches, 20 life a second)", on["suffocate_ticks"] > 30 and on["lost"] >= 20, json.dumps(on))

    def g_meleehit():
        ready(S); w = spawn(3, S + 20, F - 1, hold=True); admin("lab_p2_npc", who=w, life=100000, defense=30)
        admin("lab_p2_acc", agent=aid, slot=0, item=3212); admin("lab_p2_acc", agent=aid, slot=1, item=536); time.sleep(1.5)   # Shark Tooth Necklace (+5 armor penetration), Titan Glove (melee knockback x2)
        try: mh = admin("lab_p2_meleehit", agent=aid, who=w, item=273, n=200)
        finally: admin("lab_p2_acc", agent=aid, slot=0, item=0); admin("lab_p2_acc", agent=aid, slot=1, item=0); clear()
        note(f"parity2 AGENTMELEEHIT: {json.dumps(mh)}")
        check("parity2 AGENTMELEEHIT: with the switch off a melee strike carries the item's own knockback and no armor penetration from the gear", abs(mh["off"]["knockback"] - mh["item_kb"]) < 0.01, json.dumps(mh))
        check("parity2 AGENTMELEEHIT: with it on it carries the player's (Titan Glove doubles the knockback; the necklace's 5 armor penetration adds about 2.5 a hit against defense 30)", mh["on"]["knockback"] >= 1.9 * mh["item_kb"] and mh["armor_pen"] >= 5 and 1.5 <= mh["on"]["mean"] - mh["off"]["mean"] <= 3.5, json.dumps(mh))

    # ---------------------------------------------------------------- TASK 3 questions for Eve (off by default): a Levy mechanic that reaches the body because it is a levy
    def g_armory():
        AX = S - 60
        def armory():
            ready(AX + 6); arm = admin("lab_ov_armory", x=AX, y=F); admin("lab_p2_armory_stock", x=AX, y=F, count=10)
            admin("lab_p2_life", agent=aid, life=40, clear_sickness=True); time.sleep(2.0)
            b = admin("lab_p2_body", agent=aid); left = admin("lab_p2_armory_left", x=AX, y=F)["slot0"]
            admin("lab_ov_armory", x=AX, y=F, remove=True); admin("lab_heal"); admin("lab_p2_life", agent=aid, life=10 ** 6, clear_sickness=True)
            return dict(armory=arm.get("armory"), life=b["life"], sickness=b["potion_sickness"], potions_left=left)
        off, on = ab("AGENTARMORY", armory)
        check("parity2 AGENTARMORY (on by default, Eve 12-23): with the switch off a hurt agent body drinks a Levy Armory's potion for free (the levy rule)", off["armory"] and off["potions_left"] < 10 and off["sickness"] > 0, json.dumps(off))
        check("parity2 AGENTARMORY: with it on it drinks nothing from the Armory (a player drinks what it carries)", on["armory"] and on["potions_left"] == 10 and on["sickness"] == 0 and on["life"] < 60, json.dumps(on))   # natural regeneration gives a few points; a Lesser Healing Potion gives 50

    def g_stations():
        def stations():
            ready(S); admin("lab_p2_cmd_buff", buff=29); time.sleep(1.5)
            b = admin("lab_p2_body", agent=aid); admin("lab_p2_cmd_buff", buff=29, off=True); time.sleep(0.5)
            return dict(stations=b["stations"], crystal_ball=bool(b["stations"] & 128))
        off, on = ab("AGENTSTATIONS", stations)
        check("parity2 AGENTSTATIONS (on by default, Eve 12-23): with the switch off the commander's Crystal Ball buff reaches the agent body (the levy rule)", off["crystal_ball"], json.dumps(off))
        check("parity2 AGENTSTATIONS: with it on the agent body gets only what a player standing there gets", not on["crystal_ball"], json.dumps(on))

    def g_levy():
        ready(S); admin("lab_p2_levies", n=1, x=S + 2, y=F); time.sleep(1.0)
        try:
            ar = admin("lab_p2_armybuffs", agent=aid)
            note(f"parity2 AGENTARMYBUFFS: {json.dumps(ar)}")
            check("parity2 AGENTARMYBUFFS (on by default, Eve 12-23): with the switch off an officer's Morale aura and a round of Barracks Ale reach the agent body (the levy rule)", ar["off"]["agent_morale"] and ar["off"]["agent_ale"], json.dumps(ar["off"]))
            check("parity2 AGENTARMYBUFFS: with it on neither does; the ordinary levy beside it gets both in both arms", not ar["on"]["agent_morale"] and not ar["on"]["agent_ale"] and ar["on"]["control_morale"] and ar["off"]["control_morale"] and ar["on"]["control_ale"] == ar["off"]["control_ale"], json.dumps(ar))
            def fear():
                ready(S); r0 = admin("lab_p2_fear", agent=aid, set=True, fear=80); time.sleep(0.6); r1 = admin("lab_p2_fear", agent=aid)
                admin("lab_p2_fear", agent=aid, end=True); time.sleep(0.3)
                return dict(fear_set=r0["fear"], state=r1["state"], control_fear=r0["control_fear"], control_state=r1["control_state"])
            off, on = ab("AGENTFEAR", fear)
            check("parity2 AGENTFEAR (on by default, Eve 12-23): with the switch off (the commander no Spectator) the agent body takes fear and turns Shaken (the levy rule)", off["fear_set"] >= 79 and off["state"] in ("Shaken", "Routed"), json.dumps(off))
            check("parity2 AGENTFEAR: with it on the agent body takes no fear; the ordinary levy beside it does in both arms", on["fear_set"] == 0 and on["state"] not in ("Shaken", "Routed") and on["control_fear"] >= 79 and off["control_fear"] >= 79, json.dumps(on))
            dm = admin("lab_p2_dmgmult", agent=aid, setting=2.0)
            note(f"parity2 AGENTDMGSETTING: {json.dumps(dm)}")
            check("parity2 AGENTDMGSETTING (on by default, Eve 12-23): with the Soldier damage setting at 2 the agent body deals 2x with the switch off and its gear's damage with it on; an ordinary levy gets 2x in both", abs(dm["off"] - 2) < 1e-3 and abs(dm["on"] - 1) < 1e-3 and abs(dm["control_on"] - 2) < 1e-3, json.dumps(dm))
        finally: admin("lab_p2_levies", drop=True)

    # ---------------------------------------------------------------- PARITY3 (Eve 12-23: "Agents should use the exact same measurements as players. Levies can stay the exact same.")
    def g_defaults():
        flipped = ["AGENTARMORY", "AGENTSTATIONS", "AGENTARMYBUFFS", "AGENTFEAR", "AGENTDMGSETTING"]
        new = ["AGENTAUTONOMY", "AGENTOFFICERS", "AGENTSERVICES", "AGENTHITBY"]
        check("parity3: every switch is on by default (the player's rule), the five former questions and the four new switches included", all(defaults.get(n) is True for n in defaults) and all(defaults.get(n) is True and sw0["switches"].get(n) is True for n in flipped + new), json.dumps(sw0["switches"]))

    def g_autonomy():
        ready(S); admin("lab_p2_levies", n=1, x=S - 2, y=F); time.sleep(1.0)
        try:
            near = spawn(3, S + 3, F - 1, hold=True); far = spawn(3, S + 9, F - 1, hold=True)
            admin("lab_ov_npc", who=near, damage=10); admin("lab_ov_npc", who=far, damage=80); time.sleep(0.3)
            r = admin("lab_p3_autonomy", agent=aid, near=near, far=far)
            note(f"parity3 AGENTAUTONOMY: {json.dumps(r)}")
            off, on = r["off"], r["on"]
            check("parity3 AGENTAUTONOMY: with the switch off the agent body of a Spectator who read the Guide to Autonomy carries the Autonomous buff and its combat AI picks the far zombie that hits hard over the near one (the levy rule)", off["agent_buff"] and off["agent_autonomous"] and off["agent_pick"] == far, json.dumps(off))
            check("parity3 AGENTAUTONOMY: with it on the agent body carries no Autonomous buff and picks the near zombie (a player picks its own targets); the ordinary levy beside it is Autonomous in both arms", (not on["agent_buff"]) and (not on["agent_autonomous"]) and on["agent_pick"] == near and on["control_buff"] and off["control_buff"] and on["control_pick"] == far and off["control_pick"] == far, json.dumps(r))
        finally: clear(); admin("lab_p2_levies", drop=True)

    def bag_slot(name):
        for line in tool(tk, "look", what="inventory")["result"]["bag"]:
            k, b = line.split(": ", 1)
            if b == name or b.startswith(name + " x"): return int(k)
        return -1

    def officer(t, dx):
        r = admin("lab_p3_officer", type=t, x=S + dx, y=F); w = r["who"]; t0 = time.time()
        while time.time() - t0 < 8:
            o = [x for x in admin("lab_p3_officers")["officers"] if x["who"] == w]
            if o and o[0]["on_duty"] and o[0]["avatar"] >= 0: return w, o[0]
            time.sleep(0.4)
        return w, None

    def duty(cmd, **kw):
        """an officer read in a tick the officer is on duty: on this dedicated lab server the stand-in commander's slot 0 drops its active flag between hooks, and an officer whose commander is off line is off duty that tick"""
        for k in range(40):
            r = admin(cmd, **kw)
            if r.get("on_duty_now", 1) > 0: r["reads"] = k + 1; return r
            time.sleep(0.1)
        return r

    def g_officers():
        ready(S); admin("lab_p2_levies", n=1, x=S - 2, y=F); time.sleep(1.0)
        admin("lab_commander", x=S + 12, y=F)   # the stand-in commander near: an officer far from his commander catches up to him (Officer_ThinkFollow), away from the held spot
        try:
            # the passive services: the Arms Dealer (aim and free ammo) and the Guide (aim, volley) held 4 tiles off
            ad, ado = officer(19, 4)
            check("parity3 officers: a lab officer (the Arms Dealer) is on duty for the stand-in commander", ado is not None, json.dumps(admin("lab_p3_officers")))
            sp = duty("lab_p3_support", agent=aid); note(f"parity3 AGENTOFFICERS Arms Dealer: {json.dumps(sp)}")
            check("parity3 AGENTOFFICERS: with the switch off the Arms Dealer near the agent body steadies its aim and makes its ammo free (the levy rule)", sp["off"]["agent_aim"] < 1 and sp["off"]["agent_free_ammo"], json.dumps(sp["off"]))
            check("parity3 AGENTOFFICERS: with it on the agent body aims and spends ammo as a player; the ordinary levy beside it keeps both in both arms", sp["on"]["agent_aim"] == 1 and not sp["on"]["agent_free_ammo"] and sp["on"]["control_aim"] < 1 and sp["on"]["control_free_ammo"] and sp["off"]["control_free_ammo"], json.dumps(sp))
            admin("lab_p3_officer", remove=True); time.sleep(0.5)
            gd, gdo = officer(22, 4)
            vo = duty("lab_p3_volley", agent=aid); note(f"parity3 AGENTOFFICERS Guide volley: {json.dumps(vo)}")
            check("parity3 AGENTOFFICERS: with the switch off the Guide's volley pulls the agent body's next shot forward (the levy rule); with it on it does not, and the ordinary levy's is pulled in both arms", vo["off"]["agent_cooldown"] == 0 and vo["on"]["agent_cooldown"] == 3 and vo["on"]["control_cooldown"] == 0 and vo["off"]["control_cooldown"] == 0, json.dumps(vo))
            admin("lab_p3_officer", remove=True); time.sleep(0.5)
            # the Witch Doctor's venom on the agent body's hits, a held zombie the target
            z = spawn(3, S + 6, F - 1, hold=True); admin("lab_npc", who=z, life=5000)
            wd, wdo = officer(228, 4)
            ve = duty("lab_p3_venom", agent=aid, target=z, n=40); note(f"parity3 AGENTOFFICERS venom: {json.dumps(ve)}")
            check("parity3 AGENTOFFICERS: with the switch off the Witch Doctor's venom rides the agent body's hits (the levy rule); with it on none of its 40 hits envenom, while the ordinary levy's do in both arms", ve["off"]["agent_envenomed"] > 0 and ve["on"]["agent_envenomed"] == 0 and ve["on"]["control_envenomed"] > 0 and ve["off"]["control_envenomed"] > 0, json.dumps(ve))
            admin("lab_p3_officer", remove=True); time.sleep(0.5)
            # the marks' amp (the Dryad's and the Tax Collector's shred) and the Demolitionist's grenades need no officer on the field to be read
            mk = admin("lab_p3_mark", agent=aid, target=z); note(f"parity3 AGENTOFFICERS mark: {json.dumps(mk)}")
            check("parity3 AGENTOFFICERS: on a marked enemy the agent body's shot takes the mark's 25% with the switch off and none with it on (a player's own shot); the ordinary levy's shot takes it in both arms", abs(mk["off"]["agent_mult"] / mk["on"]["agent_mult"] - 1.25) < 0.01 and abs(mk["on"]["control_mult"] / mk["on"]["agent_mult"] - 1.25) < 0.01 and mk["off"]["control_mult"] == mk["on"]["control_mult"], json.dumps(mk))
            sa = admin("lab_p3_sappers", agent=aid, target=z); note(f"parity3 AGENTOFFICERS sappers: {json.dumps(sa)}")
            check("parity3 AGENTOFFICERS: the Demolitionist's sappers have the fighting agent body lob a grenade with the switch off and none with it on; the ordinary levy lobs one in both arms", sa["off"]["agent_threw"] >= 1 and sa["on"]["agent_threw"] == 0 and sa["on"]["control_threw"] >= 1 and sa["off"]["control_threw"] >= 1, json.dumps(sa))
            clear()
            # the paid officers: the Nurse heals the most wounded, the Merchant hands a potion to the hurt, the Goblin Tinkerer rerolls a weapon below the floor
            def hurt(frac):
                admin("lab_items_clear")   # hearts the earlier fights dropped would heal a hurt body that walks over them
                admin("lab_p2_life", agent=aid, life=int(admin("lab_p2_body", agent=aid)["life_max"] * frac), clear_sickness=True)
                admin("lab_p3_hurt_control", frac=frac)
            admin("lab_p2_pin", agent=aid, x=S, y=F)   # the body held at its spot for the paid officers' trials (the nearest soldier is served first)
            def nurse_trial():
                time.sleep(5.5); hurt(0.5); time.sleep(3.0)
                b = admin("lab_p2_body", agent=aid); c = admin("lab_p3_hurt_control", read=True)
                return dict(agent_life=b["life"], agent_max=b["life_max"], control_life=c["life"], control_max=c["max"])
            nu, nuo = officer(18, 3)
            off, on = ab("AGENTOFFICERS", nurse_trial)
            check("parity3 AGENTOFFICERS: with the switch off the Nurse heals the hurt agent body to full (the levy rule)", off["agent_life"] == off["agent_max"], json.dumps(off))
            check("parity3 AGENTOFFICERS: with it on she passes the agent body by (it stays hurt) and heals the hurt ordinary levy beside it, as in the off arm", on["agent_life"] < on["agent_max"] * 0.8 and on["control_life"] == on["control_max"] and off["control_life"] == off["control_max"], json.dumps(on))
            admin("lab_p3_officer", remove=True); time.sleep(0.5)
            def merchant_trial():
                hurt(0.3); time.sleep(4.0)
                b = admin("lab_p2_body", agent=aid); c = admin("lab_p3_hurt_control", read=True)
                return dict(agent_life=b["life"], agent_max=b["life_max"], agent_sickness=b["potion_sickness"], control_life=c["life"], control_max=c["max"], control_sickness=c["sickness"])
            me, meo = officer(17, 3)
            off, on = ab("AGENTOFFICERS", merchant_trial)
            check("parity3 AGENTOFFICERS: with the switch off the Merchant hands the hurt agent body a healing potion (life up, potion sickness on: the levy rule)", off["agent_sickness"] > 0 and off["agent_life"] > off["agent_max"] * 0.3 + 10, json.dumps(off))
            check("parity3 AGENTOFFICERS: with it on he hands it nothing (no sickness, still hurt), and the ordinary levy beside it gets its potion in both arms", on["agent_sickness"] == 0 and on["agent_life"] < on["agent_max"] * 0.5 and on["control_sickness"] > 0 and off["control_sickness"] > 0, json.dumps(on))
            admin("lab_p3_officer", remove=True); time.sleep(0.5); admin("lab_heal"); admin("lab_p2_life", agent=aid, life=10 ** 6, clear_sickness=True)
            def goblin_trial():
                # one weapon a visit (every 4 s), the nearest first: the body held 3 tiles from him, the control 5; wait for the visit that changes a weapon, then one more visit
                admin("lab_ov_kit", agent=aid, weapon=kit0_type); admin("lab_p3_hurt_control", weapon=kit0_type); t0 = time.time(); seen = None
                while time.time() - t0 < 16.0:
                    time.sleep(0.5); r = admin("lab_p3_hurt_control", read=True, agent=aid)
                    if seen is None and (r["agent_weapon"] != "Copper Shortsword" or r["weapon"] != "Copper Shortsword"): seen = time.time()
                    if seen is not None and time.time() - seen > 4.5: break
                r = admin("lab_p3_hurt_control", read=True, agent=aid)
                return dict(agent=r["agent_weapon"], control=r["weapon"], secs=round(time.time() - t0, 1))
            gb, gbo = officer(107, 3)
            off, on = ab("AGENTOFFICERS", goblin_trial)
            check("parity3 AGENTOFFICERS: with the switch off the Goblin Tinkerer rerolls the agent body's plain weapon (the levy rule); with it on he leaves it plain and rerolls the ordinary levy's", off["agent"] != "Copper Shortsword" and on["agent"] == "Copper Shortsword" and on["control"] != "Copper Shortsword", f"off {off} on {on}")
            admin("lab_p3_officer", remove=True); admin("lab_ov_kit", agent=aid, weapon=kit0_type)
        finally:
            clear(); adm_try("lab_p2_pin", agent=aid, off=True); adm_try("lab_p3_officer", remove=True); adm_try("lab_commander", restore=True); admin("lab_p2_levies", drop=True); admin("lab_heal"); admin("lab_p2_life", agent=aid, life=10 ** 6, clear_sickness=True)

    def g_services():
        ready(S)
        nurse = spawn(18, S + 2, F - 1, hold=True); time.sleep(0.4)
        admin("lab_set_item", agent=aid, item=73, count=40)   # 40 gold
        def heal_trial():
            admin("lab_items_clear")   # hearts the earlier fights dropped would heal the hurt body before the Nurse does
            admin("lab_p2_life", agent=aid, life=int(admin("lab_p2_body", agent=aid)["life_max"] * 0.6))
            admin("lab_p3_buff", agent=aid, buff=20, ticks=1200)   # Poisoned (the Nurse removes it)
            q = admin("lab_p3_quote", agent=aid, nurse=nurse)
            c0 = tool(tk, "look", what="inventory")["result"].get("coins", ""); events(tk)
            r = tool(tk, "body_service", npc_index=nurse, service="heal")
            hit, _ = await_kind(tk, ["action_done", "action_failed"], secs=8, scan=False)   # the Nurse stands 2 tiles off: the call itself can finish the heal and answer with its result
            hit = hit or [dict(kind="answer", text=json.dumps(r.get("result", r)))]
            b = admin("lab_p2_body", agent=aid); q2 = admin("lab_p3_quote", agent=aid, nurse=nurse)
            return dict(quote=q, coins_before=c0, coins_after=tool(tk, "look", what="inventory")["result"].get("coins", ""), life=b["life"], life_max=b["life_max"], poisoned="Poisoned" in b["buffs"],
                        text=[e.get("text", "") for e in hit][:1], last_price=q2["last_nurse_price"], last_health=q2["last_nurse_health"])
        try:
            sw("AGENTSERVICES", False); admin("lab_p2_life", agent=aid, life=10 ** 6); off = heal_trial()
            sw("AGENTSERVICES", True); time.sleep(0.5); on = heal_trial()
        finally: sw("AGENTSERVICES", defaults["AGENTSERVICES"]); admin("lab_release_npc", who=nurse); admin("lab_p3_buff", agent=aid, buff=20, off=True)
        note(f"parity3 AGENTSERVICES Nurse off: {json.dumps(off)[:700]}"); note(f"parity3 AGENTSERVICES Nurse on: {json.dumps(on)[:700]}")
        qn = on["quote"]; mult = qn["tier"] * (2 if qn["expert"] else 1)
        want_q = int((qn["missing"] + 100 * qn["removable_debuffs"]) * mult * qn["price_adjustment"])
        check("parity3 AGENTSERVICES: the Nurse's quote is vanilla's with the switch on (Main.GUIChatDrawInner: the missing life and 100 a removable debuff, times the world's progress, Expert and the town's price) and differs from Levy's", qn["removable_debuffs"] >= 1 and abs(qn["vanilla"] - want_q) <= 1 and qn["vanilla"] != qn["levy"], json.dumps(qn))
        want = int((on["last_health"] + 100 * qn["removable_debuffs"]) * mult * qn["price_adjustment"])
        check("parity3 AGENTSERVICES: with it on the paid heal takes vanilla's price for the wounds it healed, heals to full and treats the Poisoned debuff", on["life"] == on["life_max"] and not on["poisoned"] and abs(on["last_price"] - want) <= 1 and any("healed" in t and "treated 1 debuff" in t for t in on["text"]), json.dumps(on)[:500])
        check("parity3 AGENTSERVICES: with the switch off the paid heal is Levy's (healed to full; no vanilla price recorded)", off["life"] == off["life_max"] and any("healed" in t for t in off["text"]) and off["last_price"] == -1, json.dumps(off)[:500])
        # the Discount Card (worn in the first accessory slot): vanilla's reforge slot and shop take 20% off; Levy's agent actions never saw it
        def copper(txt):
            import re
            units = {"platinum": 1000000, "gold": 10000, "silver": 100, "copper": 1}
            return sum(int(n) * units[u] for n, u in re.findall(r"(\d+) (platinum|gold|silver|copper)\b", txt))
        gob = spawn(107, S - 2, F - 1, hold=True); mer = spawn(17, S + 3, F - 1, hold=True)
        admin("lab_p2_acc", agent=aid, slot=0, item=854); time.sleep(0.6)
        def card_trial():
            admin("lab_set_item", agent=aid, item=4, count=1); time.sleep(0.3)   # a plain Iron Broadsword
            k = bag_slot("Iron Broadsword")
            adj = admin("lab_p3_quote", agent=aid, nurse=gob)["price_adjustment"]   # the Goblin Tinkerer's town price now (his happiness can move between the arms)
            r = tool(tk, "body_service", npc_index=gob, service="reforge", bag_slot=k)
            hit, _ = await_kind(tk, ["action_done", "action_failed"], secs=8, scan=False)
            txt = hit[0].get("text", "") if hit else json.dumps(r.get("result", r))
            sh = tool(tk, "shop", npc=mer).get("result", {}); rows = sh.get("stock", [])
            prices = {row.split(": ", 1)[1].split(",")[0]: copper(row.split(",", 1)[1]) for row in rows if ": " in row and "," in row}
            return dict(slot=k, reforge_text=txt[:200], reforge=copper(txt.split(" for ", 1)[1]) if " for " in txt else -1, adj=adj, shop=prices)
        try: off, on = ab("AGENTSERVICES", card_trial)
        finally: admin("lab_p2_acc", agent=aid, slot=0, item=0); admin("lab_set_item", agent=aid, item=4, count=0)
        common = [n for n in off["shop"] if n in on["shop"] and off["shop"][n] >= 100]
        ratios = sorted(round(on["shop"][n] / off["shop"][n], 3) for n in common)
        rr = (on["reforge"] / on["adj"]) / (off["reforge"] / off["adj"]) if off["reforge"] > 0 and on["reforge"] > 0 and on["adj"] > 0 and off["adj"] > 0 else -1   # the town price taken out of both
        note(f"parity3 AGENTSERVICES Discount Card: reforge off {off['reforge']} (town price {off['adj']}) on {on['reforge']} (town price {on['adj']}): {rr:.3f}; shop ratios on/off {ratios[:12]}")
        check("parity3 AGENTSERVICES: with a Discount Card worn the reforge costs 20% less with the switch on (Main.DrawInventory) than with it off (Levy's), the town price taken out", 0.78 <= rr <= 0.82, f"{rr:.3f} off {off['reforge_text']} | on {on['reforge_text']}")
        check("parity3 AGENTSERVICES: with a Discount Card worn the Merchant's prices are 20% lower with the switch on (Player.GetItemExpectedPrice with discountAvailable) than off", len(ratios) >= 2 and all(0.78 <= x <= 0.82 for x in ratios), f"{ratios} {json.dumps(off['shop'])[:300]}")

    def g_hitby():
        def trial(kind):
            ready(S + 12); admin("lab_ov_kit", agent=aid, weapon=0)
            decoy = spawn(1, S, F - 1, hold=True); admin("lab_ov_npc", who=decoy, damage=0)   # the harmless slime is made harmless before the body stands on it
            time.sleep(0.3); admin("lab_p2_pin", agent=aid, x=S, y=F)
            if kind == "zombie": z = spawn(3, S + 1, F - 1, hold=True); admin("lab_npc", who=z, life=5000); admin("lab_ov_npc", who=z, damage=8)
            else: admin("lab_p3_buff", agent=aid, buff=24, ticks=600)   # On Fire!
            events(tk, 0.2); evs = []; t0 = time.time()
            try:
                while time.time() - t0 < 4.0:
                    evs += events(tk, 0.4)
                    b = body(tk)
                    if b.get("hp") is not None and b["hp"] < 45: admin("lab_p2_life", agent=aid, life=95); tool(tk, "resume")
            finally:
                admin("lab_p2_pin", agent=aid, off=True); adm_try("lab_p3_buff", agent=aid, buff=24, off=True); clear(); admin("lab_ov_kit", agent=aid, weapon=kit0_type)
            hits = [e for e in evs if e["kind"] == "hit"]
            return dict(n=len(hits), by=[(e.get("data") or {}).get("by") for e in hits][:4], texts=[e["text"] for e in hits][:3], sources=[(e.get("data") or {}).get("sources") for e in hits][:1])
        off, on = ab("AGENTHITBY", lambda: trial("zombie"))
        check("parity3 AGENTHITBY: with the switch off the hit event names the hostile nearest the body (a harmless slime held on it), not the zombie striking it", off["n"] >= 1 and all((b or "").startswith("Blue Slime") for b in off["by"]), json.dumps(off)[:400])
        check("parity3 AGENTHITBY: with it on the hit event names the zombie that struck the body", on["n"] >= 1 and all((b or "").startswith("Zombie") for b in on["by"]) and "(Zombie" in on["texts"][0], json.dumps(on)[:400])
        off, on = ab("AGENTHITBY", lambda: trial("fire"))
        check("parity3 AGENTHITBY: damage over time from On Fire! is named as On Fire! with the switch on (the nearest hostile with it off)", off["n"] >= 1 and all((b or "").startswith("Blue Slime") for b in off["by"]) and on["n"] >= 1 and all(b == "On Fire!" for b in on["by"]), f"off {json.dumps(off)[:300]} on {json.dumps(on)[:300]}")

    def g_armory_reforge():
        AX = S - 60
        ready(AX + 6); admin("lab_p2_levies", n=1, x=AX + 4, y=F); time.sleep(1.0)
        try:
            admin("lab_ov_armory", x=AX, y=F)
            rr = admin("lab_p3_armory_reforge", agent=aid, x=AX, y=F); note(f"parity3 AGENTARMORY reforge run: {json.dumps(rr)}")
            check("parity3 AGENTARMORY: an Armory's reforge run works on the agent body's weapon with the switch off (the levy rule) and leaves it alone with it on; the ordinary levy's weapon is on the run in both arms", rr["off"]["agent_weapons"] >= 1 and rr["on"]["agent_weapons"] == 0 and rr["on"]["control_weapons"] >= 1 and rr["off"]["control_weapons"] >= 1, json.dumps(rr))
        finally: adm_try("lab_ov_armory", x=AX, y=F, remove=True); admin("lab_p2_levies", drop=True)

    groups = [("defaults", g_defaults), ("formation", g_formation), ("fight", g_fight), ("iframes", g_iframes), ("death", g_death), ("drown", g_drown), ("lava", g_lava), ("whip", g_whip), ("dodge", g_dodge), ("levydodge", g_levydodge),
              ("mana", g_mana), ("usespeed", g_usespeed), ("hazards", g_hazards), ("meleehit", g_meleehit), ("armory", g_armory), ("armoryreforge", g_armory_reforge), ("stations", g_stations), ("levy", g_levy),
              ("autonomy", g_autonomy), ("officers", g_officers), ("services", g_services), ("hitby", g_hitby)]
    try:
        for name, fn in groups:
            if only and name not in only: continue
            try: fn()
            except Exception as e:
                import traceback; traceback.print_exc()
                check(f"parity2 {name} checks completed", False, f"{type(e).__name__}: {e}")
    finally:
        try:
            clear(); adm_try("lab_p2_levies", drop=True); adm_try("lab_p2_pin", agent=aid, off=True); adm_try("lab_p2_watch", agent=aid, off=True); adm_try("lab_p2_fear", agent=aid, end=True)
            adm_try("lab_p2_acc", agent=aid, slot=0, item=0); adm_try("lab_p2_acc", agent=aid, slot=1, item=0); adm_try("lab_p2_cmd_buff", buff=29, off=True); adm_try("lab_p2_body", agent=aid, crystals=0, fruit=0, mana_crystals=0)
            if made2[0]: adm_try("lab_remove_agent", agent="p2b")
            for n in defaults: admin("lab_p2_switch", name=n, on=defaults[n])
            if not (adm_try("lab_p2_body", agent=aid) or {}).get("has_body"): adm_try("lab_respawn_body", agent=aid)
            admin("lab_ov_kit", agent=aid, weapon=kit0_type, ammo=0, hook=0)
            admin("lab_set_time", day=clock0["day"], time=clock0["time"]); admin("lab_heal"); settle(tk)
            admin("lab_set_pause_on", setting=",".join(pause0) if pause0 else "none")
        except Exception as e: note(f"parity2 cleanup: {e}")


def e2e_unattended(tk):
    """LEVY_AGENT_PAUSE_UNATTENDED: the world waits while no agent call runs, and resumes on the next call."""
    admin("lab_unattended", on=True, sec=3, age_ms=0)
    time.sleep(1.0); h = call("/health")[1]; t_a = h["ticks"]
    time.sleep(1.5); h = call("/health")[1]; t_b = h["ticks"]
    check("unattended: with agent calls recent the world still runs", t_b - t_a > 30, f"{t_a} -> {t_b}")
    time.sleep(4.0); h = call("/health")[1]; t_c = h["ticks"]; att = h["attended"]
    time.sleep(3.0); h2 = call("/health")[1]; t_d = h2["ticks"]
    note(f"unattended: ticks {t_a} -> {t_b} (called) -> {t_c} (4 s idle) -> {t_d} (3 s more); attended {att}/{h2['attended']}")
    check("unattended: with no agent call for the set seconds the world does not advance", att is False and t_d - t_c <= 2, f"{t_c} -> {t_d}")
    tool(tk, "status"); time.sleep(1.0); h3 = call("/health")[1]; t_e = h3["ticks"]
    check("unattended: the next agent call resumes the world", t_e - t_d > 20 and h3["attended"] is True, f"{t_d} -> {t_e}")
    admin("lab_unattended", on=False, sec=20)


def body(tk):
    return tool(tk, "status")["result"]["body"]


def go(tk, x, y, max_s=90):
    r = tool(tk, "body_go_to", tile=[x, y]); b = wait_idle(tk, max_s); return r, b


def e2e_tooling(tk, adm):
    """The tooling fixes, observed on the real body through the HTTP link: recipes, craft by name, scripts and death, cancel, climbing by building, furniture the dig leaves alone, argument types, the wait cap."""
    x0, y0 = adm["x0"], adm["y0"]; bx, by = adm["build"]
    # ---- recipes and crafting by name (a work bench stands in the built room)
    tool(tk, "body_go_near", tile=[bx + 4, by - 1], reach_tiles=2); wait_idle(tk, 60)
    rc = tool(tk, "recipes", search="Wood Wall").get("result", {}).get("recipes", "")
    note("tooling recipes near the bench: " + rc.replace("\n", " || ")[:400])
    check("tooling: recipes lists Wood Wall with its stack, have/need counts and the Work Bench in reach", "Wood Wall x4" in rc and "Work Bench (in reach)" in rc and "craftable now" in rc and "(have " in rc, rc[:200])
    w0 = bag_count(tk, "Wood Wall")
    cr = tool(tk, "body_craft", item="Wood Wall", times=2); time.sleep(0.5)
    w1 = bag_count(tk, "Wood Wall")
    note(f"tooling craft by name: {cr.get('result')} | Wood Wall {w0} -> {w1}")
    check("tooling: body_craft item='Wood Wall' crafts it for real (the bag gains 8 walls from wood)", cr.get("ok") and cr["result"].get("ok") and w1 == w0 + 8, f"{cr} {w0}->{w1}")
    rb = tool(tk, "recipes", item="Lamp Post").get("result", {}).get("recipes", "")
    note("tooling recipe group: " + rb.replace("\n", " || ")[:300])
    check("tooling: a recipe group shows by name with a have count ('Any Iron Bar (have N)')", "Any Iron Bar (have " in rb, rb[:200])
    amb = tool(tk, "body_craft", item="Wall"); unk = tool(tk, "body_craft", item="Zzzqq Thing")
    check("tooling: an ambiguous name is refused with the matching items listed; an unknown name says so", amb["result"].get("ok") is False and "fits" in amb["result"]["reason"] and unk["result"].get("ok") is False and "no item named" in unk["result"]["reason"], f"{amb['result']} {unk['result']}")
    gl = tool(tk, "body_guide_lookup", item="Wood Wall")
    bad = call("/tool/guide_lookup", {}, tk)[1]
    note(f"tooling guide: {gl.get('result')} | unknown tool: {bad.get('error')}")
    check("tooling: body_guide_lookup takes an item name; the nonexistent guide_lookup is refused naming body_guide_lookup", gl.get("ok") and gl["result"].get("ok") and "Wood Wall is made" in gl["result"]["reason"] and "body_guide_lookup" in str(bad.get("error")), f"{gl} {bad}")
    go(tk, x0 - 10, y0 - 1, 120)
    far = tool(tk, "recipes", item="Wood Wall").get("result", {}).get("recipes", "")
    cf = tool(tk, "body_craft", item="Wood Wall")
    cfr = cf["result"]
    check("tooling: away from the bench the recipe shows the station NOT in reach and the craft walks to the placed bench (or names the one to place)", "Work Bench (NOT in reach)" in far and ((cfr.get("ok") is True and "walking to the Work Bench" in cfr.get("reason", "")) or (cfr.get("ok") is False and "Work Bench" in cfr.get("reason", ""))), f"{far[:200]} | {cfr}")
    tool(tk, "cancel_action"); time.sleep(0.5)
    # ---- argument types
    r1 = tool(tk, "run_script", name="build_room", args={"x": x0 + 60, "y": y0 - 1, "wall": True, "door": True, "chair": False})
    tool(tk, "cancel_script")
    r2 = tool(tk, "run_script", name="mine_until", args={"item": "Copper Ore", "count": True})
    r3 = tool(tk, "body_craft", recipe_index=True)
    note(f"tooling arg types: build_room wall=true -> {r1.get('ok')} {r1.get('error')} | mine_until count=true -> {r2.get('error')} | craft recipe_index=true -> {r3.get('error')}")
    check("tooling: a boolean for an item argument is accepted as the default item (no \"no item named 'True'\")", r1.get("ok") and "no item named" not in json.dumps(r1))
    check("tooling: a boolean where a number belongs is refused by name", (not r2.get("ok")) and "count" in str(r2.get("error")) and (not r3.get("ok")) and "number" in str(r3.get("error")), f"{r2} {r3}")
    # ---- cancel stops the body action (no script) and a script's action
    tool(tk, "body_dig_to", tile=[x0 - 25, y0 - 1]); time.sleep(1.5)
    busy0 = body(tk).get("busy")
    cs = tool(tk, "cancel_script"); time.sleep(0.6); b1 = body(tk)
    note(f"tooling cancel_script on a lone dig_to: busy before {busy0}; {cs.get('result')}; busy after {b1.get('busy')}; last {b1.get('last_result')}")
    check("tooling: cancel_script stops a body action started by hand (dig_to)", busy0 and cs["result"].get("body_action_cancelled") == "dig_to" and not b1.get("busy") and "cancel" in str(b1.get("last_result")), f"{busy0} {cs} {b1}")
    tool(tk, "run_script", name="explore", args={"direction": "W"}); time.sleep(1.5)
    busy1 = body(tk).get("busy")
    for _ in range(12):
        if busy1: break
        time.sleep(0.5); busy1 = body(tk).get("busy")
    cs2 = tool(tk, "cancel_script"); time.sleep(0.6); b2 = body(tk); st2 = tool(tk, "script_status")["result"]
    check("tooling: cancel_script ends a running script and the body action it was running", busy1 and cs2["result"].get("cancelled") is True and not b2.get("busy") and (st2.get("script") == "none" or st2.get("status") == "cancelled"), f"{busy1} {cs2} {b2.get('busy')} {st2}")
    tool(tk, "body_go_to", tile=[x0 + 130, y0 - 1]); time.sleep(1.0)
    ca = tool(tk, "cancel_action"); time.sleep(0.6); b3 = body(tk)
    check("tooling: cancel_action stops the plain body action", ca.get("ok") and ca["result"].get("cancelled") == "go_to" and not b3.get("busy"), f"{ca} {b3.get('busy')}")
    # ---- a dig leaves furniture alone
    sc = admin("lab_tooling_scene"); fx = sc["fx"]; y = y0 - 1
    check("tooling: the scene has an Iron Anvil and a Furnace set into a stone mass", sc["anvil_type"] >= 0 and sc["furnace_type"] >= 0, str(sc))
    go(tk, fx + 1, y, 120)
    dg = tool(tk, "body_dig_to", tile=[fx + 18, y]); bd = wait_idle(tk, 120)
    tl = admin("lab_tiles", at=[sc["anvil"], sc["furnace"], [fx + 5, y]])
    note(f"tooling dig past furniture: {dg.get('result')} | last {bd.get('last_result')} | tiles anvil/furnace/stone-at-start {tl} (types {sc['anvil_type']}/{sc['furnace_type']})")
    check("tooling: dig_to digs into the stone but leaves the Iron Anvil and the Furnace standing", tl[2] == -1 and tl[0] == sc["anvil_type"] and tl[1] == sc["furnace_type"], f"{tl} {bd.get('last_result')}")
    # ---- climbing out of a pit by building
    px = sc["pit_x"][0]
    go(tk, px, sc["pit_floor_feet_y"], 60); bp = body(tk)
    gu = tool(tk, "body_go_to", tile=[sc["top_x"], y0 - 1], walk_only=True); bg = wait_idle(tk, 60)   # (walk_only: a plain go_to builds up out of the pit with the bag's blocks)
    note(f"tooling pit: in at y {bp['y']}; go_to out: {gu.get('result')} last {bg.get('last_result')}")
    check("tooling: go_to walk_only out of a pit nine tiles deep is refused with body_build_up named", bp["y"] >= y0 + 6 and "body_build_up" in str(bg.get("last_result")), f"y={bp['y']} {bg.get('last_result')}")
    cp = tool(tk, "body_craft", item="Wood Platform", times=6); plat = bag_count(tk, "Wood Platform")
    bu = tool(tk, "body_build_up", tiles=bp["y"] - (y0 - 1)); bb = wait_idle(tk, 90)
    note(f"tooling craft platforms: {cp.get('result')} ({plat}); build_up: {bu.get('result')} -> y {bb['y']} last {bb.get('last_result')}; platforms left {bag_count(tk, 'Wood Platform')}")
    check("tooling: it crafts platforms from wood and builds up out of the pit (a real pillar of platforms, climbed)", plat >= 12 and bb["y"] <= y0 and bag_count(tk, "Wood Platform") < plat, f"{plat} y={bb['y']} {bb.get('last_result')}")
    # ---- the wait cap
    events(tk, 0.2)   # an action_done / action_failed event always wakes a wait: start from an empty inbox
    t = time.time(); wr = tool(tk, "wait_for_event", timeout=80, timeout_s=100, kinds=["no_such_kind"]); dt = time.time() - t
    note(f"tooling wait_for_event timeout_s=100 returned after {dt:.1f}s")
    check("tooling: a wait_for_event asked for 100 s is cut at 45 s", 40 < dt < 55 and wr.get("ok"), f"{dt:.1f}s")
    # ---- death ends the script and it does not resume
    admin("lab_heal"); go(tk, x0 + 120, y0 - 1, 60)
    tool(tk, "run_script", name="explore", args={"direction": "W"}); time.sleep(3.0); events(tk, 0.1)
    admin("lab_kill", agent=adm["id"]); time.sleep(0.8); admin("lab_fast_respawn", agent=adm["id"], ticks=150)
    evs = []; t0 = time.time()
    while time.time() - t0 < 40 and not any(e["kind"] == "respawn" for e in evs): evs += events(tk, 3.0)
    kinds = [e["kind"] for e in evs]
    sd = [e for e in evs if e["kind"] == "script_died"]
    ss = tool(tk, "script_status")["result"]; p0 = body(tk); trace = []
    for _ in range(6): time.sleep(1.0); trace.append(body(tk)["x"])
    p1 = body(tk); note(f"tooling death: x after respawn {p0['x']} then {trace}")
    note(f"tooling death: events {kinds}; script_died text {sd and sd[0]['text'][:160]}; script_status {ss}; body {p0['x']},{p0['y']} -> {p1['x']},{p1['y']} busy {p1.get('busy')}")
    check("tooling: a script ends with a clear reason when the body dies (script_died event)", bool(sd) and "died" in sd[0]["text"], str(kinds))
    check("tooling: after the respawn no script runs and the body stays put (nothing resumes: no script, no action, no walk back west where explore was heading)", "respawn" in kinds and ss.get("script") == "none" and p1["x"] >= p0["x"] - 2 and not p1.get("busy"), f"{ss} {p0} {p1}")


def qwait(tk, max_s=90):
    """Polls script_status until the queue (or script) has ended; returns the last status object."""
    t0 = time.time(); st = {}
    while time.time() - t0 < max_s:
        time.sleep(0.4)
        st = tool(tk, "script_status")["result"]
        if st.get("status") not in ("running", "suspended (fighting)"): return st
    return st


def tiles_at(pts):
    return admin("lab_tiles", at=[list(p) for p in pts])


def e2e_queue(tk, adm):
    """The queue: fine movement, guards, saved routines, aim-and-fire, refusals, override, items by name. Everything runs on the real body through the same actions as the body_* tools."""
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; S = x0 + 40
    aid = adm["id"]
    # an earlier section may have left the body dead (its position then reads 0): bring it back first
    tool(tk, "cancel_script")
    t0 = time.time()
    while time.time() - t0 < 90:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    time.sleep(1.5)
    note(f"queue sandbox start: body {json.dumps(body(tk))[:200]}")
    # a clear sandbox on the floor (the lab's torches stand every 6 tiles)
    admin("lab_set_tiles", tiles=[[x, f, -1] for x in range(S - 2, S + 36)] + [[x, f - 1, -1] for x in range(S - 2, S + 36)])
    for it, n in (("Stone Block", 40), ("Rope", 20), ("Handgun", 1), ("Musket Ball", 200), ("Lesser Healing Potion", 2)): admin("give", agent=aid, item=it, count=n)
    tl = call("/tools", None, tk)[1]["result"]
    names = [t["name"] for t in tl]
    new = [n for n in ("queue", "routine_save", "routines", "body_walk", "body_hold", "body_jump", "body_wait", "body_select", "body_face") if n in names]
    check("queue: the queue, routine and fine-control tools are listed", len(new) == 9, str(new))
    qd = next(t["description"] for t in tl if t["name"] == "queue")
    check("queue: the tool says routine work runs best as a script, and that it stops at the first refusal; the vocabulary is in the schema", "run_script does routine work best" in qd and "first refusal" in qd and "hp_pct" in json.dumps(next(t for t in tl if t["name"] == "queue")), qd[:160])
    # ---- an item by name in a single body action
    note(f"queue before teleport: body {json.dumps(body(tk))[:160]}")
    admin("lab_teleport", agent=aid, x=S + 1, y=f); time.sleep(1.0)
    note(f"queue after teleport: body {json.dumps(body(tk))[:200]} events {[e['kind'] for e in events(tk, 0.1)]}")
    r1 = tool(tk, "body_place", tile=[S - 1, f], item_type="Stone Block"); wait_idle(tk, 20)
    bad = tool(tk, "body_place", tile=[S - 1, f - 1], item_type="Wall")
    t = tiles_at([(S - 1, f)])
    note(f"queue item by name: place Stone Block -> {r1.get('result')} tile {t}; 'Wall' -> {bad.get('error') or bad.get('result')}")
    check("queue: body_place takes an item by name ('Stone Block'), and an ambiguous name is refused with the matches listed", r1["result"].get("ok") and t == [1] and "fits" in json.dumps(bad), f"{r1} {t} {bad}")
    # ---- a 3-block wall from walk + place steps
    time.sleep(0.8); b = body(tk); bx = b["x"]
    steps = [{"action": "walk", "tiles": 1}, {"action": "place", "tile": [bx, f], "item": "Stone Block"}, {"action": "walk", "tiles": 1}, {"action": "place", "tile": [bx + 1, f], "item": "Stone Block"},
             {"action": "walk", "tiles": 1}, {"action": "place", "tile": [bx + 2, f], "item": "Stone Block"}]
    st0 = tool(tk, "queue", steps=steps); st = qwait(tk, 90); wall = tiles_at([(bx, f), (bx + 1, f), (bx + 2, f)]); b2 = body(tk)
    note(f"queue wall: start {json.dumps(st0.get('result'))[:200]} | end {st.get('status')} {st.get('progress')} {st.get('note')} | tiles {wall} body x {bx}->{b2['x']}")
    check("queue: a 3-block wall built with walk and place steps stands (three stone blocks in a row)", st.get("status") == "done" and wall == [1, 1, 1], f"{st} {wall} x={b2['x']} want {bx + 3}")
    # ---- an until guard stops the repeated step
    b = body(tk); gx = b["x"] + 6
    st0 = tool(tk, "queue", steps=[{"action": "hold", "direction": "right", "ticks": 20, "until": f"x == {gx}", "max": 40}]); st = qwait(tk, 90); b2 = body(tk)
    note(f"queue until: goal x {gx}; end {st.get('status')} {st.get('last_step')} body x {b['x']}->{b2['x']}")
    check("queue: 'hold right until x == N' stops on the tile (the step repeated and stopped when the condition held)", st.get("status") == "done" and gx <= b2["x"] <= gx + 1 and "held" in st.get("last_step", ""), f"{st} x={b2['x']} want {gx}")
    tool(tk, "queue", steps=[{"action": "walk", "tiles": 3, "until": f"x >= {gx - 2}"}]); st = qwait(tk, 30)
    check("queue: an 'until' that already holds skips the step and says so", st.get("status") == "done" and "skipped" in json.dumps(st), json.dumps(st)[:300])
    tool(tk, "queue", steps=[{"action": "wait", "ticks": 5, "until": "x == 1", "max": 3}]); st = qwait(tk, 30)
    check("queue: an 'until' that never holds stops at 'max' runs with the current value in the reason", st.get("status") == "stuck" and "still false after 3 runs" in json.dumps(st) and "x is" in json.dumps(st), json.dumps(st)[:300])
    # ---- a saved routine: a rope column, run again with other parameters
    for ax in (S + 9, S + 12): admin("lab_set_tiles", tiles=[[ax, f - 6, 1]])
    sv = tool(tk, "routine_save", name="rope_column", steps=[{"action": "place", "tile": ["$x", "$y"], "item": "Rope"}, {"action": "place", "tile": ["$x", "$y+1"], "item": "Rope"}, {"action": "place", "tile": ["$x", "$y+2"], "item": "Rope"}], note="three ropes down from y")
    note(f"queue routine_save: {sv.get('result') or sv.get('error')}")
    check("queue: routine_save keeps a named routine and reports its $parameters", sv.get("ok") and sv["result"]["params"] == ["x", "y"], str(sv))
    badsave = tool(tk, "routine_save", name="bad one", steps=[{"action": "walk", "tiles": 1}])
    nosuch = tool(tk, "routine_save", name="oops", steps=[{"action": "dance"}])
    check("queue: a bad routine name or an unknown action is refused with what to use", not badsave.get("ok") and "letters" in json.dumps(badsave) and not nosuch.get("ok") and "no body action 'dance'" in json.dumps(nosuch), f"{badsave} {nosuch}")
    miss = tool(tk, "queue", routine="rope_column", args={"x": S + 16})
    check("queue: running a routine without a parameter is refused naming it", not miss.get("ok") and "'y'" in json.dumps(miss), str(miss))
    tool(tk, "queue", routine="rope_column", args={"x": S + 9, "y": f - 5}); st = qwait(tk, 90)
    r1t = tiles_at([(S + 9, f - 5), (S + 9, f - 4), (S + 9, f - 3)])
    tool(tk, "queue", routine="rope_column", args={"x": S + 12, "y": f - 5}); st2 = qwait(tk, 90)
    r2t = tiles_at([(S + 12, f - 5), (S + 12, f - 4), (S + 12, f - 3)])
    note(f"queue rope column: first {st.get('status')} tiles {r1t}; second {st2.get('status')} tiles {r2t}; routine field {st2.get('routine')}")
    check("queue: the rope_column routine builds a column of rope, and runs again at other coordinates", st.get("status") == "done" and all(v > 0 for v in r1t) and st2.get("status") == "done" and all(v > 0 for v in r2t) and st2.get("routine") == "rope_column", f"{st} {r1t} {st2} {r2t}")
    lst = tool(tk, "routines")["result"]["routines"]
    persisted = os.path.exists(os.path.join(A.out, "out", "routines", aid + ".json"))
    check("queue: the routines tool lists it with its steps, and it is written to the agent's own file", "rope_column" in lst and lst["rope_column"]["params"] == ["x", "y"] and persisted, f"{list(lst)} file={persisted}")
    # ---- aim and fire at a target dummy
    bag = tool(tk, "look", what="inventory")["result"]["bag"]
    slot = next(int(l.split(": ", 1)[0]) for l in bag if l.split(": ", 1)[1].startswith("Handgun"))
    dx = S + 16
    dm = admin("lab_hold_npc", type=3, x=dx, y=f - 1); who = dm["who"]; admin("lab_npc", who=who, life=100000)
    b = body(tk)
    note(f"queue dummy: npc {who} {dm.get('name')} at {dx},{f - 1}; body at {b['x']},{b['y']}")
    tool(tk, "queue", steps=[{"action": "select", "bag_slot": slot}, {"action": "face", "tile": [dx, f - 1]}, {"action": "use_item"}, {"action": "wait", "ticks": 20}, {"action": "use_item"}, {"action": "wait", "ticks": 20}, {"action": "use_item"}])
    st = qwait(tk, 12); d1 = admin("lab_npc", who=who)
    note(f"queue aim and fire: {st.get('status')} {st.get('last_step')} | dummy life {d1['life']}/{d1['life_max']}")
    check("queue: select + face + use_item fires the held gun at a target and the dummy loses life", d1["life"] < 100000, f"{st} {d1}")
    tool(tk, "cancel_script")  # a hostile in sight can suspend the queue while the body fights it; the shots are what this check is about
    admin("lab_release_npc", who=who)
    # ---- an if guard that does not fire, and one that does
    pslot = next(int(l.split(": ", 1)[0]) for l in tool(tk, "look", what="inventory")["result"]["bag"] if "Lesser Healing Potion" in l.split(": ", 1)[1])
    h0 = body(tk); admin("lab_hurt", agent=aid, damage=h0["hp"] - h0["hp_max"])  # full life (the fight above may have cost some)
    c0 = bag_count(tk, "Lesser Healing Potion")
    tool(tk, "queue", steps=[{"action": "use_item", "bag_slot": pslot, "if": "hp < 40%"}]); st = qwait(tk, 20)
    c1 = bag_count(tk, "Lesser Healing Potion")
    check("queue: an 'if hp < 40%' step is skipped at full life (no potion drunk) and the skip is reported", st.get("status") == "done" and c1 == c0 and "skipped" in json.dumps(st), f"{st} {c0}->{c1}")
    hb = body(tk); admin("lab_hurt", agent=aid, damage=int(hb["hp"] * 0.75)); hb2 = body(tk)
    tool(tk, "queue", steps=[{"action": "use_item", "bag_slot": pslot, "if": "hp < 40%"}]); st = qwait(tk, 20)
    c2 = bag_count(tk, "Lesser Healing Potion"); hb3 = body(tk)
    note(f"queue if: hp {hb['hp']} -> {hb2['hp']} -> {hb3['hp']}, potions {c1}->{c2}")
    check("queue: the same step fires when life is under 40% (the potion is drunk through the real item use and life rises)", st.get("status") == "done" and c2 == c1 - 1 and hb3["hp"] > hb2["hp"], f"{st} potions {c1}->{c2} hp {hb2['hp']}->{hb3['hp']}")
    # ---- a refusal stops the queue and reports the rest
    tool(tk, "queue", steps=[{"action": "walk", "tiles": -1}, {"action": "place", "tile": [S + 8, f], "item": "Gold Bar"}, {"action": "walk", "tiles": 1}, {"action": "wait", "ticks": 5}])
    st = qwait(tk, 30)
    note(f"queue refusal: {st.get('status')} step {st.get('failed_step')} reason {st.get('failed_reason')} not_run {st.get('steps_not_run')} remaining {json.dumps(st.get('remaining'))[:200]}")
    full = tool(tk, "script_status", details=True).get("result", {})
    check("queue: a refused step ends the queue with that step's reason; the default answer counts the steps that did not run (compact), details=true lists them", st.get("status") == "stuck" and st.get("failed_step") == 2 and st.get("steps_not_run") == 3 and "remaining" not in st and "args" not in st and st.get("failed_reason") and len(full.get("remaining", [])) == 3 and len(full.get("outcomes", [])) >= 2, json.dumps(st)[:400] + " || " + json.dumps(full)[:300])
    check("queue: the compact answer is short (under 1000 characters) where the full one carries every step", len(json.dumps(st)) < 1000 and len(json.dumps(full)) > len(json.dumps(st)), f"compact {len(json.dumps(st))} full {len(json.dumps(full))}")
    r30 = tool(tk, "queue", steps=[{"action": "wait", "ticks": 3}] * 30)
    n30 = len(json.dumps(r30)); tool(tk, "cancel_script")
    note(f"queue start answer for 30 steps: {n30} characters")
    check("queue: starting a 30-step queue answers compactly, not with every step echoed back", r30.get("ok") is True and n30 < 700 and "steps_total" in json.dumps(r30), f"{n30} chars: {json.dumps(r30)[:300]}")
    # ---- a bad step refuses the call and leaves a running queue alone
    tool(tk, "queue", steps=[{"action": "wait", "ticks": 300}]); time.sleep(0.5)
    badq = tool(tk, "queue", steps=[{"action": "walk", "tiles": 1}, {"action": "teleport", "tile": [1, 1]}]); live = tool(tk, "script_status")["result"]
    check("queue: a queue with a bad step is refused before anything runs, naming the step, and the running queue is untouched", not badq.get("ok") and "queue step 2" in json.dumps(badq) and live.get("status") == "running", f"{badq} {live.get('status')}")
    # ---- a hand-started body action takes the body from a running queue, and says so
    hj = tool(tk, "body_jump", hold_ticks=15); time.sleep(0.5); live = tool(tk, "script_status")["result"]
    note(f"queue override: {hj.get('result')} | script_status {live.get('status')} {live.get('note') or live.get('progress')}")
    check("queue: calling body_jump by hand cancels the running queue and the result reports which step and how many did not run", hj.get("ok") and hj["result"].get("ok") and hj["result"].get("overrode_queue", {}).get("steps_not_run", 0) >= 1, f"{hj} {live.get('status')}")
    wait_idle(tk, 20)
    # ---- a jump with a hold and a direction
    y_before = body(tk)["y"]; jr = tool(tk, "body_jump", hold_ticks=8, direction="right"); b = wait_idle(tk, 20)
    check("queue: body_jump with a hold and a direction jumps, moves and lands (a real jump through the body's own arc)", jr["result"].get("ok") and abs(b["y"] - y_before) <= 1 and "landed" in str(b.get("last_result")), f"{jr} {b.get('last_result')}")
    bad2 = tool(tk, "body_hold", direction="up", ticks=5)
    check("queue: a bad direction is refused saying what is allowed", "left or right" in json.dumps(bad2), str(bad2))


# ====================================================================================================== the agentfix checks
WOOD, WOODPLAT, COPPERPICK, WORKBENCH_ITEM, WORKBENCH_TILE, CRIMSONGRASS, SUNFLOWER, STONE = 9, 94, 3509, 36, 18, 199, 27, 1


def tp(adm, x, y):
    admin("lab_teleport", agent=adm["id"], x=x, y=y); time.sleep(0.5)


def setitem(adm, item, n):
    admin("lab_set_item", agent=adm["id"], item=item, count=n)


def poll_script(tk, max_s, kinds=("script_done", "script_stuck", "script_cancelled", "script_died"), sample=None):
    """Waits for a script's end event; returns (event, samples of (tick, x, y, script status))."""
    t0 = time.time(); samples = []
    while time.time() - t0 < max_s:
        evs = events(tk, 1.0, list(kinds))
        st = tool(tk, "status")["result"]
        b = st["body"]; sc = (st.get("script") or {}).get("status", "")
        extra = None
        if sample:
            try: extra = sample()
            except Exception as e: extra = str(e)[:60]
        samples.append((st["tick"], b.get("x"), b.get("y"), sc, b.get("hp"), str((st.get("script") or {}).get("note", ""))[:60], extra))
        for e in evs:
            if e["kind"] in kinds: return e, samples
    return None, samples


def settle(tk, max_s=20):
    """Stops whatever the body is doing (script and action), drains the pending events, and waits for the body to be idle."""
    tool(tk, "cancel_script"); tool(tk, "cancel_action")
    for _ in range(5):
        if not events(tk, 0.2): break
    return wait_idle(tk, max_s)


def e2e_travel(tk, adm, times):
    """agentfix 2: go_to over 150 tiles with five slimes on the road, in travel mode and in the old mode."""
    x0, y0 = adm["x0"], adm["y0"]; aid = adm["id"]
    for _rep in range(times):
        admin("lab_fix_scene", kind="strip")
        start, goal = x0 + 155, x0 + 305
        def trip(travel):
            tp(adm, start, y0 - 1); admin("lab_heal")
            before = adm_try("lab_hostiles_near", x=start + 75, y=y0 - 1, r=110)
            slimes = [admin("lab_spawn_enemy", type=1, x=start + 18 + 25 * k, y=y0 - 2)["who"] for k in range(5)]
            time.sleep(0.5)
            note(f"agentfix trip travel={travel}: hostiles on the strip before the slimes were placed: {before}; body {body(tk)}")
            tick0 = tool(tk, "status")["result"]["tick"]; t0 = time.time()
            r = tool(tk, "run_script", name="go_to", args={"place": f"{goal},{y0 - 1}", "travel": travel})
            ev, smp = poll_script(tk, 300, sample=lambda: (lambda q: (q["state"], q["why"], q["target"], q["fear"], q["vx"], q["immune"]))(admin("lab_body_brain", agent=aid)))
            tick1 = tool(tk, "status")["result"]["tick"]
            xs = [s[1] for s in smp if s[1] is not None]
            susp = sum(1 for s in smp if "suspended" in str(s[3]))
            west = 0; mx = start
            for xv in xs:
                mx = max(mx, xv); west = max(west, mx - xv)
            alive = sum(1 for w in slimes if admin("lab_enemy_pos", who=w)["active"])
            for w in slimes:
                try: admin("lab_release_npc", who=w)
                except Exception: pass
            b = body(tk)
            trace = [(sm[1], 1 if "suspended" in str(sm[3]) else 0, sm[4]) for sm in smp[::3]]
            note(f"agentfix trip travel={travel} trace (x, suspended, hp) every 3rd poll: {trace}")
            note(f"agentfix trip travel={travel} first polls (tick, x, status, hp, note, brain (state, why, target, fear, vx, immune)): {[(sm[0], sm[1], sm[3], sm[4], sm[5], sm[6]) for sm in smp[:16]]}")
            return dict(ev=ev, ticks=tick1 - tick0, wall=time.time() - t0, samples=len(smp), suspended_polls=susp, west=west, x_end=b["x"], hp=b["hp"], slimes_alive=alive, start=r.get("result", r))
        a = trip(True)
        note(f"agentfix travel (travel=true default): {a['ev'] and a['ev']['kind']} {a['ev'] and a['ev']['text'][:120]} | {a['ticks']} game ticks ({a['ticks'] / 60:.0f} game s), {a['wall']:.0f} wall s, polls {a['samples']}, 'suspended (fighting)' polls {a['suspended_polls']}, max westward drift {a['west']} tiles, ended x {a['x_end']}, hp {a['hp']}, slimes still alive {a['slimes_alive']}/5")
        arrived = lambda t: t["ev"] is not None and t["ev"]["kind"] == "script_done" and abs(t["x_end"] - goal) <= 5
        check("agentfix: go_to across 150 tiles of surface with 5 slimes on the road arrives (travel mode)", arrived(a), str({k: v for k, v in a.items() if k != 'ev'}) + " ev=" + str(a["ev"] and a["ev"]["text"][:200]))
        c = trip(False)
        note(f"agentfix travel (travel=false, the old behaviour): {c['ev'] and c['ev']['kind']} {c['ev'] and c['ev']['text'][:120]} | {c['ticks']} game ticks ({c['ticks'] / 60:.0f} game s), {c['wall']:.0f} wall s, 'suspended (fighting)' polls {c['suspended_polls']}, max westward drift {c['west']} tiles, ended x {c['x_end']}, slimes still alive {c['slimes_alive']}/5")
        check("agentfix: with travel:false the fight AI still takes over (the script is suspended while it fights), as before", (c["suspended_polls"] > 0 or c["slimes_alive"] < 5), str({k: v for k, v in c.items() if k != 'ev'}))
        check("agentfix: travel mode is suspended for fewer polls and takes fewer ticks than the old behaviour (drift is reported)", a["suspended_polls"] < c["suspended_polls"] and a["ticks"] < c["ticks"], f"travel: susp {a['suspended_polls']} west {a['west']} ticks {a['ticks']} | old: susp {c['suspended_polls']} west {c['west']} ticks {c['ticks']}")
        hf = admin("lab_holdfire", agent=aid)
        check("agentfix: hold-fire is off again after the trips (the stance is restored when a script ends)", hf.get("hold_fire") is False, str(hf))



def e2e_agentfix(tk, adm):
    """The agentfix checks on the real body: climbing out of a shaft (return_home, go_to, climb_out), travel past enemies, crafting at a placed station, build_room warnings, explore stops, pause defaults, dig_to decor and own stations."""
    x0, y0 = adm["x0"], adm["y0"]; aid = adm["id"]; bx, by = adm["build"]
    admin("lab_heal"); admin("lab_clear_hostiles"); settle(tk)
    clock0 = admin("lab_set_time")   # the lab's own clock, put back at the end: daylight changes what the older checks can see
    travel_only = int(os.environ.get("AL_TRAVEL_ONLY", "0") or 0)   # investigation: only the travel pair, this many times
    # ---------------------------------------------------------------- 1. climb out of a 30-deep shaft
    if travel_only: return e2e_travel(tk, adm, travel_only)
    sc = admin("lab_fix_scene", kind="shaft"); sx, fy = sc["shaft_x"][0], sc["floor_feet_y"]
    note(f"agentfix shaft scene: {sc}")
    home_x = sc["home_x"]
    admin("lab_set_spawn", x=home_x, y=y0)
    setitem(adm, WOODPLAT, 0); setitem(adm, WOOD, 40)
    for kv in [k for k in A.fix_bag.split(",") if ":" in k]: setitem(adm, int(kv.split(":")[0]), int(kv.split(":")[1]))   # investigation: items the earlier sections of a full run leave in the bag
    tp(adm, sx, fy); b0 = body(tk)
    note(f"agentfix shaft: body at the bottom ({b0['x']},{b0['y']}), 40 Wood, no platforms, home set to ({home_x},{y0})")
    if A.shaft_probe:   # investigation: craft platforms and build_up the shaft, sampling the body
        note(f"probe craft: {tool(tk, 'body_craft', item='Wood Platform', times=20).get('result')}"); time.sleep(0.5)
        note(f"probe build_up: {tool(tk, 'body_build_up', tiles=24).get('result')}")
        t0 = time.time(); ys = []
        while time.time() - t0 < 90:
            time.sleep(3); bb = tool(tk, "status")["result"]["body"]; ys.append((round(time.time() - t0), bb["x"], bb["y"], bb.get("busy")))
            if not bb.get("busy"): break
        note(f"probe samples (s,x,y,busy): {ys}; last {tool(tk, 'status')['result']['body'].get('last_result')}")
        return
    t0 = time.time(); tick0 = tool(tk, "status")["result"]["tick"]
    r = tool(tk, "run_script", name="return_home")
    ev, smp = poll_script(tk, 420)
    b1 = body(tk); tick1 = tool(tk, "status")["result"]["tick"]
    ys = [s[2] for s in smp if s[2] is not None]
    note(f"agentfix return_home from the shaft bottom: start {r.get('result', r)} | event {ev and ev['kind']} {ev and ev['text'][:300]} | body now ({b1['x']},{b1['y']}), {tick1 - tick0} game ticks ({(tick1 - tick0) / 60:.0f} game s), {time.time() - t0:.0f} wall s, min y seen {min(ys) if ys else None}, wood left {bag_count(tk, 'Wood')}, platforms left {bag_count(tk, 'Wood Platform')}")
    check("agentfix: return_home from the bottom of a 30-deep shaft with Wood in the bag climbs out and arrives (platforms crafted from the Wood, a real climb)", ev is not None and ev["kind"] == "script_done" and "arrived" in ev["text"] and b1["y"] <= y0 and abs(b1["x"] - home_x) <= 5, f"{ev and ev['text'][:200]} {b1['x']},{b1['y']}")

    # go_to out of the shaft with no Wood: dig stairs
    setitem(adm, WOODPLAT, 0); setitem(adm, WOOD, 0)
    tp(adm, sx, fy)
    t0 = time.time(); tick0 = tool(tk, "status")["result"]["tick"]
    r = tool(tk, "run_script", name="go_to", args={"place": f"{home_x},{y0 - 1}"})
    ev, smp = poll_script(tk, 600)
    b1 = body(tk); tick1 = tool(tk, "status")["result"]["tick"]
    note(f"agentfix go_to out of the shaft with no Wood (pickaxe only): event {ev and ev['kind']} {ev and ev['text'][:300]} | body ({b1['x']},{b1['y']}), {(tick1 - tick0) / 60:.0f} game s, {time.time() - t0:.0f} wall s")
    check("agentfix: go_to from the bottom of the shaft with a pickaxe and no Wood digs stairs out and arrives", ev is not None and ev["kind"] == "script_done" and b1["y"] <= y0 and abs(b1["x"] - home_x) <= 5, f"{ev and ev['text'][:200]} {b1['x']},{b1['y']}")
    if A.e2e_stop_after == "shaft": return   # investigation: stop after the shaft checks

    # no wood, no pickaxe: says what is missing
    setitem(adm, COPPERPICK, 0)
    # this check is about having nothing at all to climb with: every climbing aid the bag still holds from the earlier sections (rope from the queue checks, other pickaxes, blocks, a hook) is put aside for it and given back after
    aids = admin("lab_climb_aids", agent=aid, clear=True); left = admin("lab_climb_aids", agent=aid)
    note(f"agentfix climb_out with nothing: climbing aids put aside {aids['removed']}; left in the bag {left['aids']}")
    check("agentfix: the climb_out-with-nothing scene really has nothing to climb with (no rope, platforms, Wood, pickaxe, blocks or hook in the bag)", left["aids"] == [], str(left["aids"]))
    tp(adm, sx, fy)
    r = tool(tk, "run_script", name="climb_out")
    ev, smp = poll_script(tk, 120)
    note(f"agentfix climb_out with nothing to climb with: {ev and ev['kind']} {ev and ev['text'][:300]}")
    check("agentfix: climb_out with no platforms, no Wood and no pickaxe stops and says what is missing (Wood or a pickaxe)", ev is not None and ev["kind"] == "script_stuck" and "Wood" in ev["text"] and "pickaxe" in ev["text"], f"{ev and ev['text'][:200]}")
    admin("lab_climb_aids", agent=aid, restore=True)
    for blk in (2, 3): setitem(adm, blk, 0)   # the bag the later checks start from, as before this scene (Dirt and Stone gone, the rest given back)
    setitem(adm, COPPERPICK, 1); setitem(adm, WOOD, 100)
    tp(adm, x0 + 60, y0 - 1)
    admin("lab_fix_scene", kind="fill_shaft")

    e2e_travel(tk, adm, 1)

    # ---------------------------------------------------------------- 3. craft walks to a placed bench
    admin("lab_raw_tiles", tiles=[[x0 + 170, y0 - 1, WORKBENCH_TILE]])   # a bench of our own on the strip: the lab room's has been rebuilt and broken by the older checks
    settle(tk); admin("lab_clear_hostiles"); admin("lab_heal")
    hits = admin("lab_find_tile", type=WORKBENCH_TILE, x0=x0 + 169, x1=x0 + 171, y0=y0 - 3, y1=y0)
    if hits:
        benchx, benchy = hits[0]
        sx2 = benchx - 10
        tp(adm, sx2, y0 - 1)
        w0 = bag_count(tk, "Wood Wall")
        far = tool(tk, "recipes", item="Wood Wall").get("result", {}).get("recipes", "")
        cr = tool(tk, "body_craft", item="Wood Wall"); t0 = time.time()
        b = wait_idle(tk, 60); w1 = bag_count(tk, "Wood Wall"); bb = body(tk)
        note(f"agentfix craft from {abs(benchx - sx2)} tiles away: {cr.get('result')} | then {b.get('last_result')} | Wood Wall {w0} -> {w1} | body ({bb['x']},{bb['y']}) bench ({benchx},{benchy}) | recipes said: {far[:120]}")
        check("agentfix: body_craft with the Work Bench placed a few tiles out of reach walks to it and crafts (the bag gains the walls)", cr.get("ok") and cr["result"].get("ok") and "walking to the Work Bench" in cr["result"]["reason"] and w1 > w0 and abs(bb["x"] - benchx) <= 5, f"{cr} {w0}->{w1}")
    else:
        check("agentfix: the lab room's Work Bench was found", False, "no bench tile")
    settle(tk)
    tp(adm, x0 + 240, y0 - 1)
    setitem(adm, WORKBENCH_ITEM, 0)
    cf = tool(tk, "body_craft", item="Wood Wall")
    note(f"agentfix craft with no bench near and none carried: {cf.get('result')}")
    check("agentfix: with no bench placed within 60 tiles and none in the bag, the refusal says which station to craft or place", cf["result"].get("ok") is False and "no Work Bench is placed within" in cf["result"]["reason"] and "none is in the bag" in cf["result"]["reason"], str(cf["result"])[:240])
    setitem(adm, WORKBENCH_ITEM, 1)
    settle(tk)
    cf2 = tool(tk, "body_craft", item="Wood Wall")
    note(f"agentfix craft with a bench in the bag but none placed: {cf2.get('result')}")
    check("agentfix: with a Work Bench in the bag the refusal says 'place it from your bag first, e.g. body_place ...'", cf2["result"].get("ok") is False and "place it from your bag first" in cf2["result"]["reason"] and "body_place" in cf2["result"]["reason"], str(cf2["result"])[:240])
    f = body(tk)
    pl = tool(tk, "body_place", tile=[f["x"] + 2, y0 - 1], item_type="Work Bench")
    for _ in range(25):
        if admin("lab_find_tile", type=WORKBENCH_TILE, x0=f["x"] - 1, x1=f["x"] + 5, y0=y0 - 4, y1=y0): break
        time.sleep(0.4)
    settle(tk)
    cf3 = tool(tk, "body_craft", item="Wood Wall"); time.sleep(0.5)
    check("agentfix: following that advice (body_place the bench, craft again) works", pl.get("ok") and cf3["result"].get("ok"), f"{pl.get('result')} {body(tk).get('last_result')} {cf3.get('result')}")

    # ---------------------------------------------------------------- 4. build_room warns under 60 tiles
    ra = tool(tk, "run_script", name="build_room", args={"x": x0 + 215, "y": y0 - 1, "w": 4, "h": 3}); tool(tk, "cancel_script")
    wa = (ra.get("result") or {}).get("warning", "")
    rb = tool(tk, "run_script", name="build_room", args={"x": x0 + 215, "y": y0 - 1}); tool(tk, "cancel_script")
    note(f"agentfix build_room 4x3: warning {wa[:160]} | default room warning {(rb.get('result') or {}).get('warning')}")
    check("agentfix: build_room with a 4 x 3 room warns it has 12 open tiles and 60 are needed", "12 open tiles" in wa and "60" in wa, wa[:200])
    check("agentfix: the default 16 x 4 room gives no warning", rb.get("ok") and "warning" not in (rb.get("result") or {}), str(rb)[:200])

    # ---------------------------------------------------------------- 5. explore: night, hostile biomes
    settle(tk)
    tp(adm, x0 + 190, y0 - 1)
    admin("lab_set_time", day=False)
    r1 = tool(tk, "run_script", name="explore", args={"direction": "E"})
    r2 = tool(tk, "run_script", name="explore", args={"direction": "E", "stop_at_night": False}); tool(tk, "cancel_script")
    note(f"agentfix explore at night on the surface: {r1.get('error')} | with stop_at_night false: ok={r2.get('ok')}")
    check("agentfix: explore on the surface at night is refused with the reason and the override", (not r1.get("ok")) and "it is night" in str(r1.get("error")) and "stop_at_night:false" in str(r1.get("error")) and r2.get("ok"), str(r1)[:200])
    settle(tk)
    admin("lab_set_time", day=True); time.sleep(1.0)
    tool(tk, "run_script", name="explore", args={"direction": "E", "avoid_hostile_biomes": False, "loot_chests": False}); time.sleep(4.0)
    admin("lab_set_time", day=False)
    ev, smp = poll_script(tk, 60)
    note(f"agentfix explore when night falls mid-run: {ev and ev['kind']} {ev and ev['text'][:200]}")
    check("agentfix: explore stops when night falls on the surface and says so", ev is not None and ev["kind"] == "script_done" and "night fell" in ev["text"], f"{ev and ev['text'][:200]}")
    settle(tk)
    admin("lab_set_time", day=True); admin("lab_clear_hostiles")
    cx0 = x0 + 262
    admin("lab_raw_tiles", tiles=[[x, y, CRIMSONGRASS] for x in range(cx0, cx0 + 40) for y in range(y0, y0 + 4)])
    tp(adm, x0 + 205, y0 - 1)
    ev, smp = (lambda r: poll_script(tk, 200))(tool(tk, "run_script", name="explore", args={"direction": "E", "loot_chests": False}))
    b = body(tk)
    note(f"agentfix explore east toward a Crimson edge at x {cx0}: {ev and ev['kind']} {ev and ev['text'][:260]} | body stopped at x {b['x']} (edge {cx0 - b['x']} tiles ahead)")
    check("agentfix: explore walking east stops at the Crimson's edge and names it", ev is not None and ev["kind"] == "script_done" and "Crimson" in ev["text"] and b["x"] < cx0 - 3, f"{ev and ev['text'][:200]} x={b['x']}")

    settle(tk)
    # ---------------------------------------------------------------- 6. pause defaults and wake rules
    pdf = admin("lab_pause_defaults")
    note(f"agentfix pause defaults: {pdf}")
    d = pdf["unset"]
    check("agentfix: with no setting the world freezes on death, hp_low, boss_seen, script_done, script_stuck, nightfall and chat, not on enemy_seen or hit", all(k in d for k in ("death", "hp_low", "boss_seen", "script_done", "script_stuck", "nightfall", "chat")) and "enemy_seen" not in d and "hit" not in d and "*" not in d, str(d))
    check("agentfix: 'none' freezes on nothing, '*' on everything, a list as given", pdf["none"] == [] and pdf["star"] == ["*"] and pdf["custom"] == ["hp_low", "death"], str(pdf))
    wr = tool(tk, "wake_rules")["result"]; stx = tool(tk, "status")["result"]
    note(f"agentfix wake_rules: {wr} | status line: {[l for l in stx['text'].split(chr(10)) if l.startswith('Wake rules')]}")
    check("agentfix: wake_rules and status show what wakes the agent and what freezes the world", "pause_on" in wr and "wake_on" in wr and any(l.startswith("Wake rules:") for l in stx["text"].split("\n")) and "wake_rules" in stx, str(wr)[:200])

    # ---------------------------------------------------------------- 7. dig_to: decor and the agent's own bench do not block; foreign furniture still does
    settle(tk)
    dx = sc["dig_x"] - 20   # the far stone block: the holes are dug where the older lab checks do not walk
    def wet_note(tag):
        """The water on the dig ground and the columns the body covers: a pond on the scene decides whether a dig from the surface meets the water rule (go_near / dig_to stop at water ahead)."""
        lq = adm_try("lab_liquid_box", x0=dx - 4, x1=dx + 28, y0=y0 - 6, y1=y0 + 10) or []; bb = adm_try("lab_body_px", agent=aid) or {}
        note(f"agentfix dig_to scene {tag}: {len(lq)} liquid cells (x,y,amount,type,solid) on the dig ground {lq[:8]} | body hitbox x {bb.get('left')}..{bb.get('right')} px (tile columns {bb.get('left', 0) // 16}..{(bb.get('right', 1) - 1) // 16})")
        return lq
    dry0 = wet_note("at the start")
    check("agentfix: the dig_to scene is dry (no water has flowed onto the shaft block from the world around it)", len(dry0) == 0, f"{len(dry0)} liquid cells: {dry0[:8]}")
    tp(adm, dx, y0 - 1)
    admin("lab_raw_tiles", tiles=[[dx, y0 - 1, WORKBENCH_TILE], [dx + 8, y0 - 1, SUNFLOWER]])
    # a) foreign furniture on the dug ground: refused
    tp(adm, dx, y0 - 1)
    g1 = tool(tk, "body_dig_to", tile=[dx, y0 + 7]); s1 = wait_idle(tk, 30)
    note(f"agentfix dig_to under a Work Bench that was already there: {g1.get('result')} | {s1.get('last_result')}")
    check("agentfix: dig_to still refuses to dig out from under furniture it did not place (a Work Bench from the world)", "blocked by" in str(s1.get("last_result")) and "Work Bench" in str(s1.get("last_result")), str(s1.get("last_result"))[:200])
    # b) decor (sunflower)
    tp(adm, dx + 8, y0 - 1)
    g2 = tool(tk, "body_dig_to", tile=[dx + 8, y0 + 7]); s2 = wait_idle(tk, 90); b2 = body(tk)
    note(f"agentfix dig_to under a Sunflower: {g2.get('result')} | {s2.get('last_result')} | y {b2['y']}")
    check("agentfix: dig_to goes through a Sunflower (decor)", "dug through" in str(s2.get("last_result")) and b2["y"] >= y0 + 5, str(s2.get("last_result"))[:200])
    # c) the agent's own bench
    tp(adm, dx + 20, y0 - 1)
    setitem(adm, WORKBENCH_ITEM, 1)
    pl = tool(tk, "body_place", tile=[dx + 22, y0 - 1], item_type="Work Bench"); sp = wait_idle(tk, 30)
    f = body(tk); tp(adm, dx + 22, y0 - 1); wet3 = wet_note("before the own-bench dig")
    g3 = tool(tk, "body_dig_to", tile=[dx + 22, y0 + 7]); s3 = wait_idle(tk, 90); b3 = body(tk)
    note(f"agentfix dig_to under the agent's own Work Bench: place {pl.get('result')} {sp.get('last_result')} | dig {g3.get('result')} | {s3.get('last_result')} | y {b3['y']}")
    check("agentfix: dig_to goes through the Work Bench the agent placed itself", pl.get("ok") and "dug through" in str(s3.get("last_result")) and b3["y"] >= y0 + 5, f"place {pl.get('result')} {sp.get('last_result')} bench tiles {admin('lab_find_tile', type=WORKBENCH_TILE, x0=dx + 18, x1=dx + 26, y0=y0 - 4, y1=y0 + 8)} | {str(s3.get('last_result'))[:120]} y={b3['y']} | liquid cells on the dig ground before it {len(wet3)}")
    settle(tk)
    admin("lab_set_time", day=clock0["day"], time=clock0["time"]); note(f"agentfix: hostiles cleared at the end: {admin('lab_clear_hostiles')}, clock restored to {clock0}"); admin("lab_heal")
    tp(adm, x0 + 60, y0 - 1)


def e2e_night(tk, adm):
    """nightfall tells an agent where night matters: on the surface the zombies text and a freeze-frame, underground the 'nothing changes' text and no freeze-frame."""
    x0, y0 = adm["x0"], adm["y0"]
    settle(tk); admin("lab_heal"); admin("lab_clear_hostiles")
    clock0 = admin("lab_set_time"); old_pause = admin("lab_set_pause_on", setting="death,hp_low,boss_seen,script_done,script_stuck,nightfall,chat")
    try:
        admin("resume"); admin("lab_set_time", day=True); time.sleep(1.0); events(tk, 0.3)
        # ---- below the surface line
        tp(adm, x0 + 60, int(admin("lab_layer", agent=adm["id"])["surface"]) + 80); time.sleep(0.5)
        ly = admin("lab_layer", agent=adm["id"]); t0 = admin("state")["tick"]
        admin("lab_set_time", day=False); time.sleep(1.5)
        ev = [e for e in events(tk, 1.0, ["nightfall"]) if e["kind"] == "nightfall"]; st = admin("state"); t1 = st["tick"]
        note(f"night underground: layer {ly} | event {ev and ev[0]['text']} paused={ev and ev[0].get('world_paused')} | world paused {st['paused']} tick {t0}->{t1}")
        check("night: an agent below the surface is told it is night on the surface and that nothing changes underground", not ly["on_surface"] and len(ev) == 1 and ev[0]["text"] == "Night has fallen on the surface. Underground, nothing changes.", f"{ly} {ev}")
        check("night: nightfall does not freeze the world for an agent below the surface", len(ev) == 1 and not ev[0].get("world_paused") and not st["paused"] and t1 > t0, f"{ev} paused={st['paused']} tick {t0}->{t1}")
        # daybreak reads the same either way
        admin("lab_set_time", day=True); time.sleep(1.0)
        db = [e for e in events(tk, 1.0, ["daybreak"]) if e["kind"] == "daybreak"]
        check("night: daybreak says the sun is up", len(db) == 1 and db[0]["text"] == "The sun is up.", str(db))
        # ---- on the surface
        settle(tk); tp(adm, x0 + 60, y0 - 1); time.sleep(0.5)
        ly = admin("lab_layer", agent=adm["id"]); t0 = admin("state")["tick"]
        admin("lab_set_time", day=False); time.sleep(1.5)
        ev = [e for e in events(tk, 1.0, ["nightfall"]) if e["kind"] == "nightfall"]; st = admin("state"); t1 = st["tick"]
        note(f"night on the surface: layer {ly} | event {ev and ev[0]['text']} paused={ev and ev[0].get('world_paused')} | world paused {st['paused']} tick {t0}->{t1}")
        check("night: an agent on the surface is told zombies and Demon Eyes come out until dawn", ly["on_surface"] and len(ev) == 1 and ev[0]["text"] == "Night has fallen. On the surface, zombies and Demon Eyes come out until dawn.", f"{ly} {ev}")
        check("night: nightfall freezes the world for an agent on the surface until it answers", len(ev) == 1 and ev[0].get("world_paused") is True and st["paused"], f"{ev} paused={st['paused']}")
        tool(tk, "resume"); time.sleep(1.0)
    finally:
        admin("resume"); admin("lab_set_pause_on", setting=",".join(old_pause) or "none")
        admin("lab_set_time", day=clock0["day"], time=clock0["time"]); admin("lab_clear_hostiles"); admin("lab_heal"); events(tk, 0.3)
        tp(adm, x0 + 60, y0 - 1)


def advance(n, max_s=90):
    """Waits until the world has run n more ticks (the server may die: the admin call then raises)."""
    t0 = admin("state")["tick"]; t = time.time()
    while time.time() - t < max_s:
        cur = admin("state")["tick"]
        if cur >= t0 + n: return cur - t0
        time.sleep(0.25)
    return admin("state")["tick"] - t0


def coop():
    """Co-op: a real client is connected (a TCP connection to the game port: the server gives it slot 0, Netplay treats it as a joining client) while agent mode runs.
    The scene: self-step with no client; a client connects; ordinary levies spawn; an agent levy rejoins; 600 ticks. Nothing may throw, the world keeps running, the stand-in is gone, the agent body exists."""
    import socket
    admin("lab_attach", on=True)   # the attach option is off by default; this scene checks it works when switched on
    noself = A.coop_noself   # the server was started with self-stepping off (LEVY_AGENT_SELFSTEP=0): the host's client is in before any tick, as on Host & Play
    if not noself:
        st0 = admin("lab_coop_state"); a0 = admin("state"); time.sleep(1.0); a1 = admin("state")
        check("coop: with no client the world self-steps with the stand-in commander in slot 0", a1["self_ticks"] > a0["self_ticks"] and st0["standin"] and st0["client_sockets"] == 0, f"{st0} self {a0['self_ticks']}->{a1['self_ticks']}")
    sock = socket.create_connection(("127.0.0.1", A.tml_port), timeout=10)
    time.sleep(2.5)
    st = admin("lab_coop_state"); b0 = admin("state"); time.sleep(1.5); b1 = admin("state")
    note(f"coop after the client connected: {st}; state {b0} -> {b1}")
    check("coop: the server's network pass serves the connected client (a client socket is active)", st["client_sockets"] >= 1 and st["client_active"] >= 1, str(st))
    check("coop: a client is there, so the stand-in stops self-stepping and the world ticks on its own", b1["self_ticks"] == b0["self_ticks"] and b1["natural_ticks"] > b0["natural_ticks"], f"self {b0['self_ticks']}->{b1['self_ticks']} natural {b0['natural_ticks']}->{b1['natural_ticks']}")
    check("coop: the stand-in commander is gone from the client's slot", not st["standin"] and st["slot0_name"] != "AgentCommander", f"slot0 '{st['slot0_name']}' active={st['slot0_active']}")
    # the state of a server that never self-stepped (Host & Play: the host's client is in before the first tick): the network pass runs in full
    if not noself: admin("lab_world_hold", on=False)   # a self-step sets it again, so this is only the latch case's start
    # ordinary levies (no agent mode on them) spawn with the client connected
    r = admin("lab_coop_levy", body=True, n=3, name="Coop Levy"); r_ord = r["levy_ids"]
    adv = advance(300)
    s1 = admin("lab_coop_state")
    check("coop: ordinary levy bodies spawn with a client connected and 300 ticks pass", adv >= 300 and s1["bodies"] >= 3, f"advanced {adv}, {s1}")
    # an agent levy rejoins (add_agent: the designer's step)
    r = admin("lab_coop_levy", body=False, n=1, name="Pvt. Coop")
    lid = r["levy_ids"][0]
    ad = admin("add_agent", id="coop1", levy_id=lid)
    check("coop: add_agent brings the agent levy's body in (rejoined)", ad.get("rejoined") is True, str(ad))
    adv = advance(600)
    s2 = admin("lab_coop_state"); st2 = admin("state")
    check("coop: 600 ticks later the server is alive and the world kept running", adv >= 600, f"advanced {adv}")
    body = None
    try: body = tool(ad["token"], "status").get("result", {}).get("body")
    except Exception as e: note(f"coop status failed {e}")
    check("coop: the agent body exists and answers status", bool(body) and s2["agent_bodies"] >= 1, f"{body} {s2}")
    pi = admin("lab_player_instances"); nf = admin("lab_net_faults")
    note(f"coopnet: player slots by ModPlayer instance count {pi['by_length']} (expected {pi['expected']}); net faults {nf}")
    check("coopnet 1: every player slot holds all of the loaded ModPlayers (a short slot makes the network pass's PlayerDisconnect hook index past the end)", list(pi["by_length"].keys()) == [str(pi["expected"])], str(pi))
    try: coopnet()
    except Exception as e:
        import traceback; traceback.print_exc()
        check("coopnet checks completed", False, f"{type(e).__name__}: {e}")
    # crafting with a human client in the world (Host & Play): the recipe book, the Guide's lookup and body_craft must answer, not fail with a null reference
    try: coopcraft(ad)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("coopcraft checks completed", False, f"{type(e).__name__}: {e}")
    hold = None
    for _ in range(4):
        hold = admin("lab_lend_hold", ms=300)
        if hold["lent"] >= 1: break
    check("coop: dummies lent into free player slots survive a 300 ms lend (the network pass does not clear them)", hold["lent"] >= 1 and hold["still_active"] == hold["lent"], str(hold))
    check("coop: the client is still connected and the stand-in has not come back", s2["client_active"] >= 1 and not s2["standin"], str(s2))
    note(f"coop final: {s2}; state {st2}")
    try: coopux(ad, r_ord)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("coopux checks completed", False, f"{type(e).__name__}: {e}")
    try: coophuman(ad)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("coophuman checks completed", False, f"{type(e).__name__}: {e}")
    nf = admin("lab_net_faults")
    check("coopnet 2: the network pass threw nothing through the whole scene (contained faults stay 0)", nf["contained"] == 0, str(nf))
    sock.close()
    for _ in range(40):   # the server notices a closed socket on its next read: seconds on a loaded world
        time.sleep(0.5); st3 = admin("lab_coop_state")
        if st3["client_sockets"] == 0: break
    time.sleep(1.0); c0 = admin("state"); time.sleep(1.5); c1 = admin("state")
    if not noself: check("coop: when the client leaves the world carries on (self-step returns with the stand-in)", c1["tick"] > c0["tick"] and st3["client_sockets"] == 0, f"{st3} tick {c0['tick']}->{c1['tick']}")
def coopnet():
    """The network pass and the player slots: an unused slot that something leaves active for a moment, and a levy's dummy swapped into the flyer slot over and over, must not make the pass throw or clear the dummy."""
    r1 = admin("lab_orphan_slot", slot=12, ms=700)
    note(f"coopnet orphan slot: {r1}")
    check("coopnet 3: an active client-less Player in an unused slot is cleared by the network pass without a fault (PlayerDisconnect hooks run on a full Player)", r1["faults"] == 0 and r1["cleared_by_net_pass"] is True, str(r1))
    ad = admin("state"); time.sleep(0.2)
    r2 = admin("lab_swap_stress", agent="coop1", ms=2500)
    note(f"coopnet flyer-slot stress: {r2}")
    check("coopnet 4: swapping a dummy into the flyer slot 2.5 s over does not make the network pass throw", r2["faults"] == 0, str(r2))
    check("coopnet 4: and the network pass never clears the dummy mid-swap", r2["clobbered"] == 0, str(r2))
    check("coopnet 5: the pass still runs between swaps (it is held off only while a dummy stands in the slot)", r2["swaps"] > 50, str(r2))


def coopcraft(ad):
    tk = ad["token"]
    admin("lab_fake_human", slot=0, name="Eve")   # the host's own player: a real active Player in slot 0 (the raw socket never finishes joining)
    r = tool(tk, "recipes")
    check("coopcraft 1: recipes (the crafting menu) answers with a human client in the world", r.get("ok") is True and "crafting menu" in str(r.get("result")), str(r)[:300])
    r = tool(tk, "recipes", item="Wood Wall")
    check("coopcraft 1: recipes item=Wood Wall lists the recipe", r.get("ok") is True and "Wood Wall" in str(r.get("result")), str(r)[:300])
    r = tool(tk, "body_guide_lookup", item="Wood Wall")
    check("coopcraft 1: body_guide_lookup answers", r.get("ok") is True and "Wood" in str(r.get("result")), str(r)[:300])
    admin("lab_set_item", agent="coop1", item=9, count=20)   # Wood
    r = tool(tk, "body_craft", item="Work Bench")
    check("coopcraft 1: body_craft Work Bench from 20 wood works", r.get("ok") is True, str(r)[:300])
    r = tool(tk, "body_craft", item="Nonexistent Thing")
    check("coopcraft 1: an unknown item is a plain refusal, not a crash", "no item named" in str(r) and "could not do that" not in str(r), str(r)[:300])
    admin("lab_fake_human", slot=0, on=False)
    # a fault inside the game reaches the agent with what failed and where (not a bare null reference), and the trace is logged
    pf = admin("lab_plain_fault")
    check("coopcraft 2: a game fault is named to the agent (type, place, trace pointer)", "NullReferenceException" in pf and ", in " in pf and "server.log" in pf, pf)
    # the crafting pass throws for this body (a mod's recipe hook): the menu and the craft are worked out by hand and still answer
    admin("lab_set_item", agent="coop1", item=9, count=20)
    before = bag_count(tk, "Wood")
    ok_menu = tool(tk, "recipes", search="Work Bench")
    admin("lab_recipe_fallback", on=True)
    try:
        fb_menu = tool(tk, "recipes", search="Work Bench"); fb_make = tool(tk, "recipes", item="Wood Wall"); fb_guide = tool(tk, "body_guide_lookup", item="Work Bench")
        fb_craft = tool(tk, "body_craft", item="Work Bench")
        after = bag_count(tk, "Wood")
    finally: fs = admin("lab_recipe_fallback", on=False)
    check("coopcraft 3: with the game's crafting pass throwing, the recipes menu still lists what the bag can make", ok_menu.get("ok") is True and "craftable now" in str(fb_menu) and "Work Bench" in str(fb_menu), str(fb_menu)[:300])
    check("coopcraft 3: recipes item and the Guide lookup still answer", fb_make.get("ok") is True and "Wood Wall" in str(fb_make) and fb_guide.get("ok") is True and "Work Bench" in str(fb_guide), (str(fb_make) + str(fb_guide))[:300])
    check("coopcraft 3: body_craft still crafts and takes the wood by hand", fb_craft.get("ok") is True and "crafted 1 x Work Bench" in str(fb_craft) and before - after == 10, f"{str(fb_craft)[:160]} wood {before}->{after} fallbacks {fs}")
# ====================================================================================================== the co-op chat and commander checks (coopux)
# ====================================================================================================== single-player agent mode, decision code run "as if" on the server
def spmode():
    """Single player cannot run on a dedicated server, so the decision code runs as if (lab_sp as_if): the world-tick upkeep gate, the player's pause, the commander and the roster, a typed chat line, the
    input isolation of an agent frame. OBSERVED here = the code's decisions on a server tick; what the client's own loop does (when PostUpdateEverything fires, what Main.gamePaused is) needs the designer's PC (SP_TEST.md)."""
    admin("lab_attach", on=True)   # the real single-player start forces the agent levies to count as the player's (ApplySinglePlayer); this server-side simulation sets it the same way
    r = admin("lab_coop_levy", body=False, n=1, name="Pvt. Sp"); lid = r["levy_ids"][0]
    ad = admin("add_agent", id="sp1", levy_id=lid); tk = ad["token"]
    advance(60); drain(tk)
    st0 = admin("lab_sp", op="state")
    check("sp 0: a dedicated server is not single player (the paths are off)", (not st0["active"]) and st0["dedserv"] and st0["netmode"] == 2, str(st0))
    code, h0 = call("/health")
    check("sp 0: /health says it is not single player", h0.get("single_player") is False, str(h0))
    d = admin("lab_sp", op="decide")
    run = [k for k, v in d.items() if v == "Run"]
    check("sp 1: the world-tick gate runs the upkeep only when the game is not paused and the world really ran", run == ["paused=False ran=True frozen=False", "paused=False ran=True frozen=True"], str(run))
    check("sp 1: a paused game is never a tick, whatever else is true", all(v == "PlayerPaused" for k, v in d.items() if k.startswith("paused=True")), str({k: v for k, v in d.items() if k.startswith("paused=True")}))
    check("sp 1: no world update with no pause says 'no world tick', and an agent's freeze-frame says frozen", d["paused=False ran=False frozen=False"] == "NoWorldTick" and d["paused=False ran=False frozen=True"] == "FrozenByAgent", str(d))
    check("sp 1: the frame pass reads the pause flag, a menu, or a world that stopped counting ticks (not while an agent froze it)", d["frame: gamePaused"] is True and d["frame: menu"] is True and d["frame: no tick for 2 s"] is True and d["frame: no tick for 2 s but frozen by an agent"] is False and d["frame: running"] is False, str({k: v for k, v in d.items() if k.startswith("frame")}))
    fb = admin("lab_sp", op="fallback")
    check("sp 2: the typed-line fallback fires only for a plain line the chat spy missed, from the human's own slot", fb == {"spy heard it": False, "spy did not, plain line": True, "a command": False, "empty": False, "another slot": False}, str(fb))
    admin("lab_fake_human", slot=11, name="SpEve", on=True)
    st = admin("lab_sp", op="as_if", on=True, slot=11, wait_max_ms=1500)
    check("sp 3: as-if single player is on with the human's slot as the commander", st["active"] and st["as_if"] and st["human_slot"] == 11, str(st))
    code, h1 = call("/health")
    check("sp 3: /health says single player", h1.get("single_player") is True and h1.get("player_paused") is False, str(h1))
    try:
        # ---- the upkeep gate (the entry point the client's PostUpdateEverything calls)
        u = admin("lab_sp", op="upkeep", n=5, paused=True, world_ran=True)
        check("sp 4: while the game is paused the agent upkeep does not run (5 calls, 0 runs)", u["ran"] == 0 and u["skipped_paused"] == 5 and u["natural_ticks"] == 0, str(u))
        u = admin("lab_sp", op="upkeep", n=5, paused=False, world_ran=False)
        check("sp 4: a client update in which the world did not run is not a tick", u["ran"] == 0 and u["skipped_no_tick"] == 5, str(u))
        u = admin("lab_sp", op="upkeep", n=5, paused=False, world_ran=False, frozen=True)
        check("sp 4: during an agent's freeze-frame (the world update skipped) the upkeep does not run", u["ran"] == 0 and u["skipped_frozen"] == 5, str(u))
        u = admin("lab_sp", op="upkeep", n=5, paused=False, world_ran=True)
        check("sp 4: a world tick that ran runs the upkeep once per tick (5 calls, 5 runs, 5 ticks counted)", u["ran"] == 5 and u["upkeep_runs"] == 5 and u["natural_ticks"] == 5, str(u))
        # ---- the human's pause, as the agent sees it
        admin("lab_sp", op="player_pause", on=True); time.sleep(0.2)
        stj = tool(tk, "status").get("result", {}); txt = stj.get("text", "")
        check("sp 5: status says the game is paused by the player", "paused by the player" in txt and stj.get("world_paused") is True, txt[-300:].replace("\n", " "))
        code, h2 = call("/health")
        check("sp 5: /health reports the pause", h2.get("paused") is True and h2.get("player_paused") is True, str(h2))
        w = tool(tk, "wait_for_event", timeout=20, timeout_s=0.3)
        check("sp 5: wait_for_event reports world_paused", w.get("result", {}).get("world_paused") is True, str(w)[:200])
        t0 = time.time(); a = tool(tk, "set_tactics", timeout=40, stance="normal"); dt = time.time() - t0
        check("sp 5: an acting call waits while the player has the game paused, then says so (1.5 s here)", a.get("ok") is False and "paused by the player" in str(a.get("error")) and 1.3 <= dt <= 6, f"{dt:.1f}s {a}")
        res = {}

        def acting():
            t = time.time(); res["r"] = tool(tk, "set_tactics", timeout=40, stance="normal"); res["dt"] = time.time() - t
        th = threading.Thread(target=acting); th.start(); time.sleep(0.6); admin("lab_sp", op="player_pause", on=False); th.join(20)
        check("sp 5: the waiting call goes through when the player unpauses", res.get("r", {}).get("ok") is True and 0.4 <= res.get("dt", 0) < 1.45, str(res))
        st = tool(tk, "status").get("result", {})
        check("sp 5: after the unpause status no longer says paused", st.get("world_paused") is False and "paused by the player" not in st.get("text", ""), str(st.get("world_paused")))
        # ---- the commander
        at = admin("lab_sp", op="attach", agent="sp1")
        for _ in range(6):
            if at["agent_commander"] == "SpEve": break
            time.sleep(0.3); at = admin("lab_sp", op="attach", agent="sp1")
        check("sp 6: the human (the local player) is the agent levy's commander, with their slot", at["commander_now"] == "SpEve" and at["commander_slot"] == 11 and at["agent_commander"] == "SpEve" and at["agent_commander_index"] == 11, str(at))
        check("sp 6: the agent roster reaches this process's own client (right-click opens chat)", lid in at["roster_ids"], str(at))
        # ---- chat: a typed line, the agent's line
        drain(tk)
        ty = admin("lab_sp", op="typed", slot=11, text="@sp1 hello from single player")
        ev = chat_events(tk, 4)
        check("sp 7: a line the human types (ChatCommandProcessor, as single player submits it) reaches the agent once as a chat event", len(ev) == 1 and "hello from single player" in ev[0]["text"] and ty["fallback_lines"] == 0, f"{[e['text'] for e in ev]} {ty}")
        drain(tk)
        tool(tk, "say", text="the agent speaks"); raw = last_raw(3)
        n_say = len([x for x in raw if "the agent speaks" in x["text"]])
        check("sp 7: an agent's say line is in the chat exactly once", n_say == 1, str(raw))
        # ---- the human's input
        iso = admin("lab_sp", op="isolate")
        check("sp 8: during an agent frame the human's mouse buttons read as untouched", iso["inside"] == {"left": False, "right": False, "left_release": True, "right_release": True}, str(iso))
        check("sp 8: afterwards the buttons, the cursor item and the human's player slot are exactly as they were", iso["after"]["left"] is True and iso["after"]["right"] is True and iso["after"]["left_release"] is False and iso["after"]["cursor_restored"] and iso["after"]["slot0_restored"] and iso["after"]["slot_faults"] == 1, str(iso))
    finally:
        admin("lab_sp", op="player_pause", on=False)
        admin("lab_fake_human", slot=11, on=False)
        st = admin("lab_sp", op="as_if", on=False)
    check("sp 9: the as-if switch is off again and the server path is unchanged (no stand-in change, not single player)", (not st["active"]) and (not st["as_if"]) and st["dedserv"], str(st))
    time.sleep(2.0)
    i1 = admin("lab_agent_info", agent="sp1")
    check("sp 9: with the human gone the agent levy goes back to the stand-in commander", i1["commander"] == "AgentCommander", str(i1))


def chat_events(tok, secs=6.0):
    """chat events an agent receives within secs"""
    out = []; t = time.time()
    while time.time() - t < secs:
        out += [e for e in events(tok, 0.5) if e["kind"] == "chat"]
        if out and time.time() - t > secs * 0.6: break
    return out


def drain(*toks):
    for t in toks: events(t, 0.2)


def last_raw(n=1):
    r = admin("lab_chat_raw", last=n)
    return r[-1] if n == 1 and r else r


DD_AD = None


def coopdeath(ad0):
    """Every death event names its cause; a body that left without dying says so; the commander changing (a human joining and leaving) neither kills nor replaces the body."""
    tk0 = ad0["token"]
    admin("lab_set_pause_on", setting="none"); admin("resume", reason="coopdeath"); tool(tk0, "resume")   # coopux's last check leaves freeze kinds set and the world may be frozen
    r = admin("lab_coop_levy", body=False, n=1, name="Pvt. Dd"); ad = admin("add_agent", id="dd", levy_id=r["levy_ids"][0]); tk = ad["token"]   # its own agent: the vanish checks leave a levy's record rough
    advance(120)
    note(f"coopdeath: new agent {ad}; body at once: {admin('lab_agent_info', agent='dd')}; state {admin('state')}; status {tool(tk, 'status').get('result', {}).get('body')}")
    if not admin("lab_agent_info", agent="dd").get("has_body"): note(f"coopdeath: no body yet, spawning one: {admin('lab_respawn_body', agent='dd')}"); advance(60)
    def death_event(timeout=8.0):
        t = time.time()
        while time.time() - t < timeout:
            for e in events(tk, 0.5):
                if e["kind"] == "death": return e
        return None
    def revive():
        admin("lab_fast_respawn", agent="dd", ticks=30)
        for _ in range(60):
            if not tool(tk, "status").get("result", {}).get("body", {}).get("dead"): return True
            time.sleep(0.5)
        return False
    drain(tk)
    # a creature
    admin("lab_kill_as", agent="dd", type=3, name="Zombie"); e = death_event()
    check("coopdeath 1: a creature's kill names it", e is not None and "died of" in e["text"] and "Zombie" in e["text"] and e.get("data", {}).get("kind") == "creature", str(e)[:300])
    check("coopdeath 1: the death carries where, the HP a moment before and the clock", e is not None and all(k in e.get("data", {}) for k in ("x", "y", "hp_max", "clock")), str((e or {}).get("data")))
    revive(); drain(tk)
    # damage over time
    admin("lab_kill_as", agent="dd", dot=True, buff=24); e = death_event()   # On Fire!
    check("coopdeath 2: damage over time names the debuffs on the body", e is not None and e.get("data", {}).get("kind") == "damage_over_time" and "damage over time" in e["text"], str(e)[:300])
    revive(); drain(tk)
    # a fall
    admin("lab_kill_as", agent="dd", type=-1, name="Fall damage", fall=61); e = death_event()
    check("coopdeath 3: a fall says how many tiles", e is not None and "fall of 61 tiles" in e["text"], str(e)[:300])
    revive(); drain(tk)
    # no recorded source at all (the old death: no cause)
    admin("lab_kill_as", agent="dd", type=-1, name=""); e = death_event()
    check("coopdeath 4: a death with no recorded source says so instead of saying nothing", e is not None and "no recorded source" in e["text"] and e.get("data", {}).get("kind") == "unknown", str(e)[:300])
    revive(); drain(tk)
    # the body leaves without dying: the record forgets it (the body NPC stays), then remembers it again
    v = admin("lab_vanish", agent="dd"); e = death_event()
    check("coopdeath 5: a body that vanished says it did not die and why", e is not None and "did NOT die" in e["text"] and e.get("data", {}).get("kind") == "vanished" and e.get("data", {}).get("died") is False and "record" in e["text"], str(e)[:300])
    admin("lab_relink", agent="dd"); drain(tk); time.sleep(0.5); drain(tk)
    w1 = admin("lab_why_gone", agent="dd", who=-1)
    zb = tool(tk, "status")["result"]["body"]; z = admin("lab_spawn_enemy", type=3, x=zb["x"] + 80, y=zb["y"] - 2)
    w2 = admin("lab_why_gone", agent="dd", who=z["who"]); admin("lab_release_npc", who=z["who"])
    check("coopdeath 6: the reason names a body never placed, and an NPC slot another creature now holds", "not been in the world yet" in w1 and "Zombie" in w2 and "slot" in w2, f"{w1} | {w2}")
    global DD_AD
    DD_AD = ad
    return


def coophuman(ad0):
    """A human joins and leaves (the commander changes) with agent levies in the world: bodies stay, the human's own army size does not bench them. Runs after the chat checks (the fake human clears slot 11 on its own in a server that never self-stepped)."""
    tk0 = ad0["token"]; ad = DD_AD; tk = ad["token"]
    admin("lab_set_pause_on", setting="none"); admin("resume", reason="coophuman")
    drain(tk0, tk)
    # the commander changes: a human joins and leaves; the body stays the same body, alive, no death or respawn event
    b0 = admin("lab_agent_info", agent="dd"); who0 = admin("lab_body_debug", agent="dd") if False else None
    admin("lab_heal"); st0 = tool(tk, "status")["result"]["body"]; admin("lab_fake_human", slot=11, name="Eve", on=True); time.sleep(2.5)
    st1 = tool(tk, "status")["result"]["body"]
    # the human's own active army size (Levy: Performance) is a limit on HER levies: an agent levy attached to her is not benched by it
    admin("lab_army_cap", name="Eve", cap=1)
    time.sleep(1.5)
    st_cap = tool(tk, "status")["result"]["body"]; st_cap0 = tool(tk0, "status")["result"]["body"]; evs_cap = []; t = time.time()
    while time.time() - t < 1.5: evs_cap += [x for x in events(tk, 0.4) + events(tk0, 0.1) if x["kind"] in ("death", "respawn")]
    admin("lab_army_cap", name="Eve", cap=0)
    check("coophuman 2: a human's active army size does not bench the agent levies attached to her (two agent levies, a size of 1: both bodies stay)", not st_cap["dead"] and "x" in st_cap and not st_cap0["dead"] and "x" in st_cap0 and not evs_cap, f"{st_cap} {st_cap0} events {[x['text'] for x in evs_cap]}")
    # the speech feed with a human in the world: the speaker's distance in tiles to the nearest human is a number
    try:
        st_v = tool(tk, "status")["result"]["body"]
        vx, vy = st_v["x"], st_v["y"]
        admin("lab_human_set", slot=11, x=int(vx) + 30, y=int(vy)); time.sleep(1.0)
        v0 = admin("speech")["latest"]; tool(tk, "say", text="Voice distance check.")
        vr = admin("speech", since=v0)["lines"]
        d = vr[0]["distance_tiles"] if vr else None
        check("speech: with a human player in the world the speaker's distance in tiles to the nearest human is a number", isinstance(d, (int, float)) and 15 <= d <= 45, f"{d} (human put 30 tiles away; body {st_v['x']},{st_v['y']})")
    except Exception as e:
        import traceback; traceback.print_exc()
        check("speech distance check completed", False, f"{type(e).__name__}: {e}")
    admin("lab_fake_human", slot=11, on=False); time.sleep(2.5); st2 = tool(tk, "status")["result"]["body"]
    evs = []; t = time.time()
    while time.time() - t < 2.0: evs += [x for x in events(tk, 0.4) if x["kind"] in ("death", "respawn")]
    check("coophuman 1: a human joining and leaving changes the commander but neither kills, replaces nor moves the agent's body", not st0["dead"] and not st1["dead"] and not st2["dead"] and not evs and abs(st0["x"] - st2["x"]) <= 14 and st1["hp"] == st0["hp"], f"{st0['x']},{st0['y']} hp {st0['hp']} -> {st1['x']},{st1['y']} hp {st1['hp']} -> {st2['x']},{st2['y']} hp {st2['hp']} events {[x['text'] for x in evs]}")


def coopux(ad1, ordinary):
    """What a player sees and does beside agents: chat while dead, name colours, the overhead words, who a human's line wakes, High Command, whose levies the agents are, and what an agent is told about time."""
    import re, subprocess, stat
    a1 = ad1["token"]
    r = admin("lab_coop_levy", body=False, n=1, name="Pvt. Zed"); lid2 = r["levy_ids"][0]
    ad2 = admin("add_agent", id="zed", levy_id=lid2); a2 = ad2["token"]
    advance(120); drain(a1, a2)
    try: coopdeath(ad1)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("coopdeath checks completed", False, f"{type(e).__name__}: {e}")
    # ---- 1. say while dead
    admin("lab_kill", agent="coop1")
    dead = False
    for _ in range(40):
        b = tool(a1, "status").get("result", {}).get("body", {})
        if b.get("dead"): dead = True; break
        time.sleep(0.25)
    note(f"coopux: coop1 dead={dead}")
    f0 = admin("lab_floating")
    rs = tool(a1, "say", text="Still here while dead")
    rawd = last_raw()
    rc = tool(a1, "read_chat", last=3).get("result", {}).get("lines", [])
    check("coopux 1: say works while the body is dead (the call is answered and the line is in chat)", dead and rs.get("ok") is True and any("Still here while dead" in l for l in rc) and "Still here while dead" in rawd["text"], f"dead={dead} {rs} raw={rawd['text']}")
    check("coopux 3: a dead agent's words show no bubble (no body to speak from)", admin("lab_floating") == f0, f"floating {f0}->{admin('lab_floating')}")
    st_dead = tool(a1, "status").get("result", {}).get("text", "")
    check("coopux 1: status says say works while dead", "work while dead" in st_dead, st_dead.split("\n")[0][:200])
    admin("lab_fast_respawn", agent="coop1", ticks=60)
    for _ in range(80):
        b = tool(a1, "status").get("result", {}).get("body", {})
        if b and not b.get("dead"): break
        time.sleep(0.5)
    advance(60); drain(a1, a2)

    # ---- 2. name colours, plain white text
    tool(a1, "say", text="plain words here"); raw1 = last_raw()
    m1 = re.match(r"^\[c/([0-9A-F]{6}):Pvt\. Coop\]: plain words here$", raw1["text"])
    check("coopux 2: an agent's chat line is a coloured name tag then plain text, line colour white", bool(m1) and (raw1["r"], raw1["g"], raw1["b"]) == (255, 255, 255), f"{raw1}")
    tool(a2, "say", text="plain words too"); raw2 = last_raw()
    m2 = re.match(r"^\[c/([0-9A-F]{6}):Pvt\. Zed\]: plain words too$", raw2["text"])
    tool(a1, "say", text="and once more"); raw3 = last_raw()
    m3 = re.match(r"^\[c/([0-9A-F]{6}):", raw3["text"])
    check("coopux 2: two agent levies have different name colours and each keeps its own", bool(m1 and m2 and m3) and m1.group(1) != m2.group(1) and m1.group(1) == m3.group(1), f"{raw1['text']} | {raw2['text']} | {raw3['text']}")

    # ---- 3. the overhead bubble
    f0 = admin("lab_floating"); tool(a1, "say", text="Short and sweet"); f1 = admin("lab_floating")
    check("coopux 3: an agent's say puts its words over its levy (one floating line)", f1 == f0 + 1, f"floating {f0}->{f1}")
    longtxt = ("I am going down the shaft to look for iron and a place to build, keep the torches coming and tell me when the sun is up. " * 3).strip()
    bub = admin("lab_bubble", text=longtxt); tool(a1, "say", text=longtxt); rawl = last_raw()
    check("coopux 3: a long line is trimmed for the bubble at a word with '...' and the chat line carries the full text", bub is not None and len(bub) <= 140 and bub.endswith("...") and "iron" in bub and longtxt[:250] in rawl["text"], f"bubble={bub!r} chatlen={len(rawl['text'])}")
    ag = admin("lab_bark", levy_id=ad1.get("levy_id", None) or admin("lab_agent_info", agent="coop1")["levy_id"])
    od = admin("lab_bark", levy_id=ordinary[0])
    check("coopux 3: an agent levy plays none of the generic lines; an ordinary levy still does", ag["floating"] == 0 and od["floating"] >= 1, f"agent {ag} ordinary {od}")

    # ---- 4/6. a human player joins
    admin("lab_fake_human", slot=9, name="Eve", on=True); time.sleep(2.0)
    drain(a1, a2)
    admin("lab_human_say", slot=9, text="Anyone have spare torches?")
    e1 = chat_events(a1); e2 = chat_events(a2)
    check("coopux 4: a human's line with no name wakes every agent", len(e1) == 1 and len(e2) == 1 and "torches" in (e1 + e2)[0]["text"], f"a1 {[e['text'] for e in e1]} zed {[e['text'] for e in e2]}")
    admin("lab_human_say", slot=9, text="@zed come over here"); e1 = chat_events(a1, 4); e2 = chat_events(a2)
    check("coopux 4: a line naming one agent (@id) wakes that agent only", len(e1) == 0 and len(e2) == 1, f"a1 {[e['text'] for e in e1]} zed {[e['text'] for e in e2]}")
    admin("lab_human_say", slot=9, text="Pvt. Zed, hold the bridge"); e1 = chat_events(a1, 4); e2 = chat_events(a2)
    check("coopux 4: a line naming the levy's name wakes that agent only", len(e1) == 0 and len(e2) == 1, f"a1 {[e['text'] for e in e1]} zed {[e['text'] for e in e2]}")
    admin("lab_human_say", slot=9, text="@zed scout the east side"); time.sleep(0.3); admin("lab_human_say", slot=9, text="and bring torches back"); e1 = chat_events(a1, 4); e2 = chat_events(a2)
    check("coopux 4: a quick run of lines from one player arrives as one chat event with the whole text", len(e2) == 1 and "scout the east side" in e2[0]["text"] and "bring torches back" in e2[0]["text"] and len(e1) == 0, f"a1 {[e['text'] for e in e1]} zed {[e['text'] for e in e2]}")
    tool(a1, "say", text="hello team, nothing for anyone"); e2 = chat_events(a2, 3)
    check("coopux 4: an agent's line that addresses nobody wakes no other agent", len(e2) == 0, f"zed {[e['text'] for e in e2]}")
    tool(a1, "say", text="@zed over here"); e2 = chat_events(a2, 4); e1 = chat_events(a1, 1)
    check("coopux 4: an agent's line that addresses another agent with @ wakes it (and not the speaker)", len(e2) == 1 and len(e1) == 0, f"zed {[e['text'] for e in e2]} a1 {[e['text'] for e in e1]}")

    # ---- 6. whose levies the agents are
    drain(a1, a2)
    i1 = admin("lab_agent_info", agent="coop1"); i2 = admin("lab_agent_info", agent="zed"); io = admin("lab_agent_info", levy_id=ordinary[0]); stt = admin("state")
    note(f"coopux attach: coop1 {i1} zed {i2} ordinary {io} state humans={stt.get('humans')} attached_to={stt.get('attached_to')}")
    check("coopux 6: with a human player in the world the agent levies belong to that player", i1["commander"] == "Eve" and i2["commander"] == "Eve", f"{i1['commander']} {i2['commander']}")
    check("coopux 6: the player's slot is their commander index", i1["commander_index"] == 9, f"index {i1['commander_index']}")
    check("coopux 6: an ordinary levy keeps its commander", io["commander"] == "AgentCommander" and io["agent"] is False, str(io))
    admin("lab_fake_human", slot=10, name="Zoe", on=True); time.sleep(2.0)
    i1 = admin("lab_agent_info", agent="coop1")
    check("coopux 6: with two players the first who joined is the commander", i1["commander"] == "Eve", i1["commander"])
    admin("lab_fake_human", slot=9, on=False); time.sleep(2.0)
    i1 = admin("lab_agent_info", agent="coop1")
    check("coopux 6: when the first player leaves the next one is the commander", i1["commander"] == "Zoe", i1["commander"])
    admin("lab_fake_human", slot=10, on=False); time.sleep(2.0)
    i1 = admin("lab_agent_info", agent="coop1"); i2 = admin("lab_agent_info", agent="zed")
    check("coopux 6: when the last player leaves the agent levies go back to AgentCommander", i1["commander"] == "AgentCommander" and i2["commander"] == "AgentCommander", f"{i1['commander']} {i2['commander']}")

    # ---- 7. High Command
    drain(a1, a2)
    try: hc = admin("say", text="Hold the line until dawn")
    except Exception as e: hc = None; note(f"admin say failed: {e}")
    e1 = chat_events(a1, 4) if hc else []; e2 = chat_events(a2, 4) if hc else []
    rawh = last_raw()
    rc = tool(a1, "read_chat", last=3).get("result", {}).get("lines", [])
    check("coopux 7: admin say posts 'High Command' to chat in its own colour with white text", hc is not None and re.match(r"^\[c/FF3B3B:High Command\]: Hold the line until dawn$", rawh["text"]) is not None and (rawh["r"], rawh["g"], rawh["b"]) == (255, 255, 255) and any("High Command" in l and "Hold the line" in l for l in rc), f"{hc} raw={rawh['text']} chat={rc[-1:]}")
    check("coopux 7: admin say wakes every agent with a chat event from High Command", len(e1) == 1 and len(e2) == 1 and e1[0].get("data", {}).get("from") == "High Command" and "Hold the line" in e1[0]["text"], f"a1 {[e['text'] for e in e1]} zed {[e['text'] for e in e2]}")

    # ---- 8. what the agent is told about time
    old = admin("lab_set_pause_on", setting="none")
    try:
        txt = tool(a1, "status").get("result", {}).get("text", "")
        tl = [l for l in txt.split("\n") if l.startswith("Time:")]
        code, h = call("/health")
        check("coopux 8: with pauseOn none status says the world never pauses for the agent and a human sees real time", bool(tl) and "never pauses" in tl[0] and "human player" in tl[0] and "real time" in tl[0], f"{tl}")
        check("coopux 8: /health carries the same live time note", "never pauses" in str(h.get("time_note", "")) and h.get("pause_on") == [], f"{h}")
        toks = None
        for root, _, files in os.walk(os.path.join(A.out, "out")):
            if "tokens.json" in files: toks = os.path.join(root, "tokens.json")
        stub = os.path.join(A.out, "stub"); os.makedirs(stub, exist_ok=True)
        open(os.path.join(stub, "claude"), "w").write('#!/bin/sh\nprintf "%s\\n" "$@"\n'); os.chmod(os.path.join(stub, "claude"), 0o755)
        env = dict(os.environ, PATH=stub + os.pathsep + os.environ["PATH"], TMPDIR=A.out)
        out = subprocess.run(["bash", os.path.join(os.path.dirname(os.path.abspath(__file__)), "run_agent.sh"), toks, "coop1"], capture_output=True, text=True, env=env, timeout=60).stdout if toks else ""
        check("coopux 8: the agent's prompt carries the live time rule (never pauses, human sees real time)", "never pauses" in out and "human player" in out, out[-400:].replace("\n", " "))
        admin("lab_set_pause_on", setting="death,hp_low")
        txt = tool(a1, "status").get("result", {}).get("text", ""); tl = [l for l in txt.split("\n") if l.startswith("Time:")]
        check("coopux 8: with freeze kinds set status lists them", bool(tl) and "freezes on death, hp_low" in tl[0] and "human player" in tl[0], f"{tl}")
    finally:
        admin("lab_set_pause_on", setting=",".join(old) if old else "none")
# ====================================================================================================== the agentcraft checks: torches, rope, drops, motion, veins
def e2e_craft(tk, adm):
    """Agent craft: torches while digging in the dark, rope to climb and to hang behind a dig, a held key at a deep drop, the body's motion as a client would see it (speed, flips, sync sends), and vein mining.
    The same section runs on the old build: a feature that is not there fails its check and the old numbers are the OBSERVED lines."""
    import re as _re
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    tl = call("/tools", None, tk)[1]["result"]; names = [t["name"] for t in tl]
    has = {n: n in names for n in ("body_place_torch", "body_mine_vein", "body_rope_up", "body_dig_hold")}
    hold_drop = "drop" in json.dumps(next((t for t in tl if t["name"] == "body_hold"), {}).get("input_schema", {}))
    dig_opts = all(k in json.dumps(next((t for t in tl if t["name"] == "body_dig_hold"), {}).get("input_schema", {})) for k in ("torches", "rope", "vein"))
    note(f"craft tools: {has} hold drop param {hold_drop} dig_hold torches/rope/vein params {dig_opts}")
    settle(tk); tool(tk, "cancel_script"); admin("lab_set_time", day=True)
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    ids = {"torch": 8, "rope": 965, "vine_rope": 2996, "silk_rope": 3077, "web_rope": 3078, "wood": 9, "platform": 94}   # Rope is 965 (2340 is Minecart Track: the old id never cleared the rope)

    def clear_bag():
        for k in ids.values(): admin("lab_set_item", agent=aid, item=k, count=0)

    def stat(cmd, **kw): return adm_try(cmd, **kw) or {}

    def tiles_in(xa, xb, ya, yb, t): return adm_try("lab_count_tiles", x0=xa, x1=xb, y0=ya, y1=yb, type=t) or 0
    for it, n in (("Molten Pickaxe", 1), ("Copper Pickaxe", 1)): admin("give", agent=aid, item=it, count=n)

    def stage(extra=None, bottom=90):
        set_tiles(box_tiles(SX - 6, SX + 124, f - 30, f, -1) + box_tiles(SX - 6, SX + 124, y0, y0 + bottom, 1) + box_tiles(SX - 8, SX - 7, f - 30, y0 + bottom, 1) + box_tiles(SX + 125, SX + 126, f - 30, y0 + bottom, 1) + (extra or []))
        if not liquid_noted[0]:
            liquid_noted[0] = True; note(f"craft stage: liquid tiles cleared in the stage box (the world there is a lake: tiles set to air keep their water, and a torch cannot be placed in water): {adm_try('lab_clear_liquid', x0=SX - 6, x1=SX + 124, y0=f - 30, y1=y0 + bottom)}")
        else: adm_try("lab_clear_liquid", x0=SX - 6, x1=SX + 124, y0=f - 30, y1=y0 + bottom)

    def mass(x1, x2, extra=None): set_tiles(box_tiles(x1, x2, f - 24, f, 1) + (extra or []))
    TORCH, ROPE, GOLD, PLAT = 4, 213, 8, 19; liquid_noted = [False]

    # ------------------------------------------------ 1. torches: a dark tunnel with gold above it
    stage(); admin("lab_clear_hostiles")
    ores = [(SX + 44, f - 4), (SX + 44, f - 3), (SX + 45, f - 4), (SX + 45, f - 3), (SX + 62, f - 4), (SX + 62, f - 3), (SX + 63, f - 4), (SX + 63, f - 3), (SX + 80, f - 4), (SX + 80, f - 3), (SX + 81, f - 4), (SX + 81, f - 3)]
    probe = [[x, y] for (x, y) in ores]

    def tunnel_run(label, torches_in_bag, **dig):
        clear_bag(); mass(SX + 30, SX + 112, [[x, y, GOLD] for (x, y) in ores])
        if torches_in_bag: admin("give", agent=aid, item="Torch", count=40)
        tpx(adm, SX + 27, f); time.sleep(0.8)
        r, last, b = act(tk, "body_dig_hold", direction="right", seconds=45, max_s=90, **dig)
        admin("lab_scan_now"); L = stat("lab_light", agent=aid, tiles=probe)
        placed = tiles_in(SX + 28, SX + 112, f - 6, f, TORCH)
        if torches_in_bag: note(f"craft torch tiles listed: {adm_try('lab_tile_list', x0=SX + 28, x1=SX + 112, y0=f - 6, y1=f + 1, type=4)}")
        lit = sum(1 for v in (L.get("light_without_carried") or []) if v >= 0.07)
        note(f"craft torches {label}: {last[:330]}; body ({b['x']},{b['y']}); torch tiles in the tunnel {placed}; gold tiles lit by placed light {lit} of {len(ores)}; view carries={L.get('view_carries')} body light without carried {L.get('body_light_without')} with {L.get('body_light_with')}; counters {stat('lab_craft_stats')}")
        return last, placed, lit, L, b
    last0, placed0, lit0, L0, b0 = tunnel_run("OLD (no torches in the bag)", False)
    check("craft: with no torches in the bag the dark tunnel puts none up and the gold above stays unseen (old behaviour, measured)", placed0 == 0 and lit0 == 0 and L0.get("view_carries") in (False, None), f"torch tiles {placed0} lit {lit0} view_carries {L0.get('view_carries')} body_lit_without {L0.get('body_lit_without')}")
    check("craft: a dig in the dark with no torches says so (it was dark and the bag has no torches)", "no torches" in last0 or not dig_opts, last0[:260])
    last1, placed1, lit1, L1, b1 = tunnel_run("torches:false with torches in the bag", True, **({"torches": False} if dig_opts else {}))
    check("craft: the carried light is real while digging: torches in the bag light the body's own tile in the agent's view (the model's 'holds one')", L1.get("view_carries") is True and (L1.get("body_light_with") or 0) >= 0.99, f"view_carries {L1.get('view_carries')} light with {L1.get('body_light_with')}")
    note(f"craft carried light vs a player: LightModel counts a torch ANYWHERE in the bag as held (it lights the body even with the pickaxe in hand; a player's light needs the torch in hand); body tile lit without carried light: {L1.get('body_lit_without')}")
    last2, placed2, lit2, L2, b2 = tunnel_run("NEW default (torches in the bag)", True)
    check("craft: a dark tunnel dug with torches in the bag gets torches on its own (at least 3 over a 40-tile dig, spaced)", placed2 >= 3 and "placed" in last2 and "torch" in last2, f"torch tiles {placed2}: {last2[:220]}")
    check("craft: the torches light the gold above the tunnel (the placed light reaches the gold that touches the tunnel's roof: at least 4 of the 6 blocks in the first two clusters; the row behind a stone block stays dim)", lit2 >= 4, f"gold tiles lit {lit2} of {len(ores)}")
    if has["body_place_torch"]:
        admin("give", agent=aid, item="Torch", count=10)
        r, last, b = act(tk, "body_place_torch", max_s=30)
        note(f"craft body_place_torch at the end of the dug tunnel (floor is the only hold): {last[:400]}; counters {stat('lab_craft_stats')}")
        bb = body(tk); note(f"craft torch probe on the tunnel floor at ({bb['x'] - 2},{f}) and ({bb['x'] - 2},{f - 1}): {adm_try('lab_torch_probe', x=bb['x'] - 2, y=f)} {adm_try('lab_torch_probe', x=bb['x'] - 2, y=f - 1)}")
        stage(); mass(SX + 30, SX + 112); set_tiles(box_tiles(SX + 30, SX + 40, f - 2, f, -1)); admin("give", agent=aid, item="Torch", count=10); tpx(adm, SX + 33, f); time.sleep(0.6)
        n0 = tiles_in(SX + 28, SX + 44, f - 6, f, TORCH)
        r, last, b = act(tk, "body_place_torch", max_s=30)
        n1 = tiles_in(SX + 28, SX + 44, f - 6, f, TORCH)
        note(f"craft body_place_torch: {last}; torch tiles {n0}->{n1}; counters {stat('lab_craft_stats')}; tiles around: {adm_try('lab_tile_list', x0=SX + 28, x1=SX + 44, y0=f - 3, y1=f + 1, type=4)} body {body(tk)['x']},{body(tk)['y']}")
        check("craft: body_place_torch puts a torch at a spot that holds one (vanilla's placement), and says where", "placed" in last.lower() and n1 == n0 + 1, last[:200])
        clear_bag(); r, last, b = act(tk, "body_place_torch", max_s=20)
        check("craft: body_place_torch with no torch in the bag says so and places nothing", "no torch" in last.lower(), last[:200])
    else: check("craft: body_place_torch is a tool", False, "missing")

    # ------------------------------------------------ 2. rope: climb a shaft, hang rope behind a dig down
    def shaft_scene(w=2, depth=15):
        stage(); xs = SX + 10
        set_tiles(box_tiles(xs, xs + w - 1, y0, y0 + depth, -1))
    clear_bag(); shaft_scene()
    admin("give", agent=aid, item="Wood Platform", count=30); tpx(adm, SX + 10, y0 + 15); time.sleep(0.8)
    t_a = time.time(); r, last, b = act(tk, "body_build_up", tiles=15, max_s=240)
    note(f"craft climb OLD (30 Wood Platform, no rope) 15-tile shaft: {last[:200]}; {time.time() - t_a:.0f} s real; body ({b['x']},{b['y']}); platform tiles in the shaft {tiles_in(SX + 8, SX + 13, y0, y0 + 16, PLAT)}")
    check("craft: with only platforms in the bag the climb out of a 15-tile shaft is by platforms (old behaviour, measured)", b["y"] <= f + 1 and "latform" in last, f"({b['x']},{b['y']}) {last[:160]}")
    clear_bag(); shaft_scene(); admin("give", agent=aid, item="Rope", count=40); tpx(adm, SX + 10, y0 + 15); time.sleep(0.8)
    t_a = time.time(); r, last, b = act(tk, "body_build_up", tiles=15, max_s=240)
    rp = tiles_in(SX + 8, SX + 13, y0 - 2, y0 + 16, ROPE); pl = tiles_in(SX + 8, SX + 13, y0, y0 + 16, PLAT)
    note(f"craft climb NEW (40 Rope in the bag) 15-tile shaft: {last[:260]}; {time.time() - t_a:.0f} s real; body ({b['x']},{b['y']}); rope tiles {rp}, platform tiles {pl}; rope left {bag_count(tk, 'Rope')}; counters {stat('lab_craft_stats')}")
    check("craft: with rope in the bag, build_up climbs the shaft by rope (rope tiles hang in it, no platforms) and ends on the ground", rp >= 10 and pl == 0 and b["y"] <= f + 1 and "rope" in last.lower(), f"rope {rp} platforms {pl} body ({b['x']},{b['y']}) {last[:200]}")
    clear_bag(); shaft_scene(); admin("give", agent=aid, item="Rope", count=40); admin("give", agent=aid, item="Wood", count=40); tpx(adm, SX + 10, y0 + 15); time.sleep(0.8)
    ev, rr = run_to_end(tk, "climb_out", {}, {"time_s": 200}, wait_s=240); b = body(tk)
    note(f"craft climb_out script with rope+wood: {ev and ev['kind']} {ev and ev['text'][:200]}; body ({b['x']},{b['y']}); rope tiles {tiles_in(SX + 8, SX + 13, y0 - 2, y0 + 16, ROPE)}")
    check("craft: the climb_out script climbs by rope when the bag has rope and Wood", ev is not None and ev["kind"] == "script_done" and b["y"] <= f + 1 and tiles_in(SX + 8, SX + 13, y0 - 2, y0 + 16, ROPE) >= 8, f"{ev and ev['kind']} ({b['x']},{b['y']})")
    # dig down with rope behind
    clear_bag(); stage(); admin("give", agent=aid, item="Rope", count=40); tpx(adm, SX + 40, f); time.sleep(0.8)
    r, last, b = act(tk, "body_dig_hold", direction="down", seconds=10, max_s=40)
    rp = tiles_in(SX + 36, SX + 44, f - 2, y0 + 40, ROPE); depth = b["y"] - f
    note(f"craft dig down 10 s with rope: {last[:300]}; body ({b['x']},{b['y']}) {depth} down; rope tiles {rp}; rope left {bag_count(tk, 'Rope')}")
    check("craft: digging straight down with rope in the bag hangs rope behind the body (a rope piece for most rows)", depth >= 4 and rp >= max(3, depth - 3) and "rope" in last.lower(), f"depth {depth} rope {rp}: {last[:200]}")
    r, last, b = act(tk, "body_build_up", tiles=depth + 2, max_s=200)
    note(f"craft back up the dug shaft: {last[:200]}; body ({b['x']},{b['y']})")
    check("craft: the shaft dug with rope behind it is climbed back to the surface", b["y"] <= f + 1, f"({b['x']},{b['y']}) {last[:160]}")

    # ------------------------------------------------ 3. a held key at a deep drop
    fsw = admin("lab_fall_setting", config=0, override=-1)   # the ordinary-levy setting is off: the agent body still falls as a player does
    check("craft: with SoldiersTakeFallDamage off the agent body's fall damage and its route planner's view of falls stay on", fsw["agent_fall_damage"] is True and fsw["levy_fall_damage"] is False, str(fsw))
    clear_bag(); stage()

    def pit(depth, x=SX + 30): set_tiles(box_tiles(x, x + 3, y0, y0 + depth, -1))
    pit(44); tpx(adm, SX + 24, f); time.sleep(0.8); h0 = body(tk)["hp"]; fs0 = stat("lab_fall_stats", agent=aid)
    r, last, b = act(tk, "body_hold", direction="right", ticks=360, max_s=40)
    time.sleep(0.5); fs1 = stat("lab_fall_stats", agent=aid)
    note(f"craft hold right at a 44-tile pit: {last[:300]}; body ({b['x']},{b['y']}) hp {h0}->{b['hp']}; falls {fs0.get('fall_hits')}->{fs1.get('fall_hits')} damage {fs0.get('fall_damage_total')}->{fs1.get('fall_damage_total')} tiles {fs1.get('last_fall_tiles')}; alive {fs1.get('alive')}")
    check("craft: a held key stops at the edge of a 44-tile pit and says how deep it is and how to go anyway", b["x"] < SX + 30 and b["hp"] >= h0 and _re.search(r"\b4[3-6]-tile drop", last) is not None and "drop true" in last, f"({b['x']},{b['y']}) hp {b['hp']} {last[:260]}")
    admin("lab_heal"); tpx(adm, SX + 24, f); time.sleep(0.8); h0 = body(tk)["hp"]
    r, last, b = act(tk, "body_go_to", tile=[SX + 31, y0 + 43], max_s=60)
    note(f"craft go_to the bottom of the 45-tile pit: {last[:260]}; body ({b['x']},{b['y']}) hp {h0}->{b['hp']}")
    check("craft: go_to a tile at the bottom of a 45-tile pit does not walk the body off the edge (refused, stopped, or dug its way down with hp kept)", b["hp"] >= h0 and (b["y"] < y0 + 3 or "dug" in last), f"({b['x']},{b['y']}) hp {b['hp']} {last[:200]}")
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    stage(); pit(31); admin("lab_heal"); tpx(adm, SX + 24, f); time.sleep(0.8); fs0 = stat("lab_fall_stats", agent=aid); h0 = body(tk)["hp"]
    kw = {"drop": True} if hold_drop else {}
    r, last, b = act(tk, "body_hold", direction="right", ticks=360, max_s=40, **kw)
    time.sleep(1.0); fs1 = stat("lab_fall_stats", agent=aid); b = body(tk)
    tiles = fs1.get("last_fall_tiles", 0); lost = fs1.get("fall_damage_total", 0) - fs0.get("fall_damage_total", 0); defense = fs1.get("defense", 0)
    expect = max(1, (tiles - 25) * 10 - defense // 2) if tiles > 25 else 0
    note(f"craft fall damage: 31-tile pit, hold right{' with drop true' if hold_drop else ''}: {last[:200]}; fell {tiles} tiles, fall hits {fs1.get('fall_hits')}, damage taken {lost}, a player's rule ((tiles-25)*10 minus half the defense {defense}) gives {expect}; hp {h0}->{b['hp']} of {fs1.get('life_max')}; fall damage on {fs1.get('fall_damage_on')}")
    check("craft: the agent body takes a player's fall damage (the same rule as a player: 10 a tile past 25, less defense)", fs1.get("fall_hits", 0) > fs0.get("fall_hits", 0) and abs(lost - expect) <= max(10, expect // 5), f"tiles {tiles} lost {lost} expected {expect}")
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)

    # ------------------------------------------------ 3b. (dighold) dig_hold down on the last block of a ledge over a 44-row pit: never mined from under the body; with rope it is hung beside it and climbed down
    def ledge(depth=44): stage(); set_tiles(box_tiles(SX + 30, SX + 33, y0, y0 + depth, -1) + box_tiles(SX + 26, SX + 29, y0 + 1, y0 + depth, -1) + box_tiles(SX + 27, SX + 27, y0, y0, -1))   # (a two-block ledge, open on both sides under it, as at e2's cavern lip)
    for rope_n in (60, 0):
        clear_bag(); ledge(); admin("lab_heal")
        if rope_n: admin("give", agent=aid, item="Rope", count=rope_n)
        tpx(adm, SX + 29, f); time.sleep(0.8); fs0 = stat("lab_fall_stats", agent=aid); h0 = body(tk)["hp"]
        r, last, b = act(tk, "body_dig_hold", direction="down", seconds=20, torches=False, max_s=90)
        time.sleep(1.5); fs1 = stat("lab_fall_stats", agent=aid); b = body(tk); hits = fs1.get("fall_hits", 0) - fs0.get("fall_hits", 0)
        rp = tiles_in(SX + 26, SX + 34, f - 4, y0 + 46, ROPE)
        note(f"craft dig_hold down at a ledge over a 44-row pit, {rope_n} rope: {last[:400]}; body ({b['x']},{b['y']}) hp {h0}->{b['hp']}; fall hits {hits}; rope tiles {rp}; alive {fs1.get('alive')}")
        if rope_n: check("craft: dig_hold down on the last block of a ledge over a 44-row pit hangs rope beside it and climbs down: the body reaches the bottom with no fall and its life kept", bool(fs1.get("alive")) and hits == 0 and b["hp"] >= h0 and b["y"] >= y0 + 40 and rp >= 40 and "climbed down" in last, f"({b['x']},{b['y']}) hp {h0}->{b['hp']} hits {hits} rope {rp} {last[-240:]}")
        else: check("craft: with no rope, dig_hold down stops before mining the last block over a 44-row pit and says why; the body stays on the ledge unhurt", bool(fs1.get("alive")) and hits == 0 and b["y"] <= f + 1 and "last floor under you" in last, f"({b['x']},{b['y']}) hits {hits} {last[-240:]}")
        t0 = time.time()
        while time.time() - t0 < 60:
            if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
            time.sleep(1.0)

    # ------------------------------------------------ 4. the body's motion as a client sees it
    stage(); admin("lab_heal"); fs = stat("lab_fall_stats", agent=aid); top = float(fs.get("run_speed", 3.0) or 3.0)

    def motion(label, fn):
        if not adm_try("lab_motion_start", agent=aid, top_run=top): note(f"craft motion {label}: sampler missing"); return None
        fn(); m = adm_try("lab_motion_stop") or {}
        note(f"craft motion {label}: {m} (player run top {top} px a tick)"); return m
    tpx(adm, SX + 0, f); time.sleep(0.8)
    m1 = motion("hold right 240 ticks", lambda: act(tk, "body_hold", direction="right", ticks=240, max_s=20))
    if m1: check("craft: held on flat ground the body never moves faster than a player's run speed (no dash, no snap) and flips direction at most twice", m1["max_dx_px"] <= top + 0.6 and m1["dir_flips"] <= 2, str(m1))
    mass(SX + 30, SX + 112); tpx(adm, SX + 27, f); time.sleep(0.8)
    m2 = motion("dig_hold right 10 s", lambda: act(tk, "body_dig_hold", direction="right", seconds=10, max_s=40))
    if m2: check("craft: while digging the body does not flip direction more than 4 times and never goes faster than the run speed", m2["dir_flips"] <= 4 and m2["max_dx_px"] <= top + 0.6, str(m2))
    stage(); tpx(adm, SX + 0, f); time.sleep(0.8)
    m3 = motion("go_to 60 tiles", lambda: act(tk, "body_go_to", tile=[SX + 60, f], max_s=40))
    if m3:
        note("craft NPC sync: netAlways is on for the agent body; SendData(SyncNPC) calls for it with no joined client are only the explicit netUpdates (a vanilla server sends nothing per tick to nobody), so the per-tick rate to a real client is not measurable here")
        check("craft: the agent body is flagged netAlways (synced to clients every tick, as a moving player is) and no tick moves it further than a run step", m3["net_always"] is True and m3["max_dx_px"] <= top + 0.6, str(m3))

    # ------------------------------------------------ 5. vein mining
    stage(); clear_bag()
    blob = [[x, y, GOLD] for x in range(SX + 59, SX + 66) for y in (f - 5, f - 4)] + [[SX + 70, f - 5, GOLD], [SX + 66, f - 5, 9]]
    mass(SX + 40, SX + 112, blob); set_tiles(box_tiles(SX + 54, SX + 69, f - 3, f, -1))
    tpx(adm, SX + 62, f); time.sleep(0.8)
    if has["body_mine_vein"]:
        # several runs of the same vein: the pickup's dig once took the silver block and the lone gold block on its way to a drop still in the air
        bad = []
        for k in range(6):
            stage(); clear_bag(); adm_try("lab_items_clear")
            mass(SX + 40, SX + 112, blob); set_tiles(box_tiles(SX + 54, SX + 69, f - 3, f, -1)); tpx(adm, SX + 62, f); time.sleep(0.8)
            r, last, b = act(tk, "body_mine_vein", tile=[SX + 62, f - 4], max_s=200)
            lone = tiles_in(SX + 70, SX + 70, f - 5, f - 5, GOLD); silver = tiles_in(SX + 66, SX + 66, f - 5, f - 5, 9)
            if lone != 1 or silver != 1: bad.append(f"run {k}: lone gold {lone} silver {silver} {stat('lab_craft_stats').get('last_pickup')}")
        check("craft: body_mine_vein's pickup breaks neither the separate gold block nor the silver block, over 6 runs", not bad, str(bad)[:400])
        stage(); clear_bag(); adm_try("lab_items_clear")
        mass(SX + 40, SX + 112, blob); set_tiles(box_tiles(SX + 54, SX + 69, f - 3, f, -1)); tpx(adm, SX + 62, f); time.sleep(0.8)
        n0 = bag_count(tk, "Gold Ore"); g0 = tiles_in(SX + 55, SX + 72, f - 8, f, GOLD)
        r, last, b = act(tk, "body_mine_vein", tile=[SX + 62, f - 4], max_s=200)
        n1 = bag_count(tk, "Gold Ore"); g1 = tiles_in(SX + 55, SX + 72, f - 8, f, GOLD)
        try: left = admin("lab_items_near", x=SX + 62, y=f - 2, r=14)
        except Exception: left = None
        note(f"craft mine_vein leftovers: world items within 14 tiles after the call: {left}")
        note(f"craft mine_vein (all in reach): {last[:420]}; Gold Ore in the bag {n0}->{n1}; gold tiles in the area {g0}->{g1}; the lone gold block 6 tiles away and the silver block beside the blob stay; counters {stat('lab_craft_stats')}")
        check("craft: body_mine_vein mines the whole connected vein (14 gold blocks), leaves the separate block and the other ore, and the bag gains the ore", g0 - g1 == 14 and n1 - n0 >= 12 and tiles_in(SX + 70, SX + 70, f - 5, f - 5, GOLD) == 1 and tiles_in(SX + 66, SX + 66, f - 5, f - 5, 9) == 1, f"gold {g0}->{g1} bag {n0}->{n1} {last[:200]}")
        # a long flat vein the body has to walk along
        stage(); clear_bag()
        long_vein = [[x, y, GOLD] for x in range(SX + 75, SX + 89) for y in (f - 5, f - 4)]
        mass(SX + 40, SX + 112, long_vein); set_tiles(box_tiles(SX + 70, SX + 92, f - 3, f, -1)); tpx(adm, SX + 72, f); time.sleep(0.8)
        n0 = bag_count(tk, "Gold Ore"); g0 = tiles_in(SX + 70, SX + 92, f - 8, f, GOLD)
        r, last, b = act(tk, "body_mine_vein", tile=[SX + 75, f - 4], max_s=300)
        n1 = bag_count(tk, "Gold Ore"); g1 = tiles_in(SX + 70, SX + 92, f - 8, f, GOLD)
        note(f"craft mine_vein (a 14-wide vein, walking along it): {last[:420]}; Gold Ore in the bag {n0}->{n1}; gold tiles {g0}->{g1}; body ({b['x']},{b['y']})")
        check("craft: body_mine_vein walks along a vein wider than its reach and mines it all (28 gold blocks)", g0 - g1 >= 26 and n1 - n0 >= 24, f"gold {g0}->{g1} bag {n0}->{n1} {last[:200]}")
    else: check("craft: body_mine_vein is a tool", False, "missing")
    blob2 = [[x, y, GOLD] for x in range(SX + 59, SX + 66) for y in range(f - 4, f)]
    stage(); mass(SX + 40, SX + 112, blob2); tpx(adm, SX + 37, f); time.sleep(0.8)
    g0 = tiles_in(SX + 55, SX + 72, f - 8, f, GOLD)
    r, last, b = act(tk, "body_dig_hold", direction="right", seconds=60, tiles=0, max_s=100)
    g1 = tiles_in(SX + 55, SX + 72, f - 8, f, GOLD)
    note(f"craft dig_hold through a 28-block gold blob: {last[:300]}; gold tiles in the area {g0}->{g1}")
    check("craft: dig_hold through an ore blob takes the rest of the vein in reach (at least 22 of 28 gold blocks gone)", g0 - g1 >= 22, f"gold {g0}->{g1} {last[:200]}")
    stage()
    log("craft section done")


# ====================================================================================================== the agentinput checks: held jump, Smart Cursor digging, drop and give
def box_tiles(x0, x1, y0, y1, t):
    return [[x, y, t] for x in range(x0, x1 + 1) for y in range(y0, y1 + 1)]


def set_tiles(tl):
    for i in range(0, len(tl), 2500): admin("lab_set_tiles", tiles=tl[i:i + 2500])


def refused(r):
    """A tool answer that says no: the call failed, or the body action was refused."""
    return (not r.get("ok")) or not (r.get("result") or {}).get("ok", True)


def act(tk, name, max_s=60, **kw):
    """Starts a body tool, waits for the body to be idle, returns (start answer, the finished result text, the body)."""
    r = tool(tk, name, **kw)
    if refused(r): return r, (r.get("error") or json.dumps(r.get("result")))[:400], body(tk)
    b = wait_idle(tk, max_s)
    return r, b.get("last_result", ""), b


def sample_hold(tk, name, max_s=30, **kw):
    """Starts a body tool and samples the body's tile every poll until it is idle: [(seconds, x, y)] and the last result."""
    r = tool(tk, name, **kw); t0 = time.time(); out = []
    if refused(r): return r, out, (r.get("error") or json.dumps(r.get("result")))[:400]
    time.sleep(0.15)
    while time.time() - t0 < max_s:
        b = body(tk); out.append((round(time.time() - t0, 2), b["x"], b["y"]))
        if not b.get("busy"): return r, out, b.get("last_result", "")
    return r, out, "timeout"


def adm_try(cmd, **kw):
    """An admin call that may not exist in an older build (None then)."""
    try: return admin(cmd, **kw)
    except Exception as e:
        note(f"admin {cmd} unavailable: {str(e)[:120]}"); return None


def stall_s(samples, top_y):
    """The longest stretch (seconds) the body stood at one tile column while still below the ledge top (a stop at the wall). Samples carry the status y (the tile of the body's centre: one above its feet row), so the top is given as that."""
    best = 0.0; start = None; lastx = None
    for (t, x, y) in samples:
        if y <= top_y: break
        if lastx is None or x != lastx: start = t; lastx = x
        best = max(best, t - start)
    return best


def tpx(adm, x, y):
    """tp, with the stage kept calm: day, no hostiles, full health, the world running."""
    admin("lab_clear_hostiles"); admin("lab_heal"); tool(adm["token"], "resume")
    tp(adm, x, y)


def e2e_mine(tk, adm):
    """Mining a tile within reach in the tunnels the agents dig (3-high tunnels, 2-wide shafts): a tile 2 blocks away is mined from where the body stands, never refused with 'no path'."""
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    settle(tk); tool(tk, "cancel_script"); admin("lab_set_time", day=True)
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    for it, n in (("Molten Pickaxe", 1), ("Copper Pickaxe", 1)): admin("give", agent=aid, item=it, count=n)
    def stage():
        set_tiles(box_tiles(SX - 6, SX + 60, f - 30, f, -1) + box_tiles(SX - 6, SX + 60, y0, y0 + 40, 1))
    def mine(tx, ty, label, stand):
        r = tool(tk, "body_mine", tile=[tx, ty]); b = wait_idle(tk, 30) if not refused(r) else body(tk)
        txt = (r.get("error") or json.dumps(r.get("result"))) if refused(r) else b.get("last_result", "")
        gone = admin("lab_tiles", at=[[tx, ty]])[0] == -1
        ok = gone and "no path" not in txt and "within reach" not in txt
        check(f"mine: {label}: the tile {tx - stand[0]:+d},{ty - stand[1]:+d} from the body's feet is mined from where it stands", ok, f"{txt[:200]} | body ({b['x']},{b['y']}) from {stand} gone={gone}")
        return ok
    TY = y0 + 8          # the tunnel's top row
    # ---- a 3-high horizontal tunnel; the body near its mouth
    fx, fy = SX + 2, TY + 2          # feet tile (the lowest air row)
    for label, dx, dy in (("tunnel face 2 ahead at body height", 3, -1), ("tunnel face 2 ahead at the feet row", 3, 0), ("ceiling 2 up", 1, -3), ("floor 1 below", 1, 1), ("tunnel face 2 ahead, one up", 3, -2)):
        stage(); set_tiles(box_tiles(SX, SX + 2 + (2 if dx >= 3 else 10), TY, TY + 2, -1)); tpx(adm, fx, fy); time.sleep(0.7)
        mine(fx + dx, fy + dy, label, (fx, fy))
    # ---- a 2-wide vertical shaft, the body at the bottom; its walls 1 and 2 away, the floor and the stone below
    sx_, sy_ = SX + 20, y0 + 10
    for label, dx, dy in (("shaft wall 2 across at the feet row", 2, 0), ("shaft wall 2 across, one up", 2, -1), ("shaft floor 1 below", 0, 1), ("shaft floor 2 below (second block)", 0, 2), ("shaft wall left", -1, -1)):
        stage(); set_tiles(box_tiles(SX + 20, SX + 21, f - 6, y0 + 10, -1)); tpx(adm, sx_, sy_); time.sleep(0.7)
        mine(sx_ + dx, sy_ + dy, label, (sx_, sy_))
    # ---- beyond reach in solid rock with no place to stand: the body digs toward the tile (a player would) and mines it
    for label, dx, dy, kind in (("shaft floor 5 below (one past reach)", 0, 5, "shaft"), ("tunnel face 7 ahead through solid rock", 7, 0, "tunnel"), ("tunnel ore 6 ahead and 2 up", 6, -2, "tunnel")):
        stage()
        if kind == "shaft": set_tiles(box_tiles(SX + 20, SX + 21, f - 6, y0 + 10, -1)); fx_, fy_ = SX + 20, y0 + 10
        else: set_tiles(box_tiles(SX, SX + 2, TY, TY + 2, -1)); fx_, fy_ = SX + 1, TY + 2
        tpx(adm, fx_, fy_); time.sleep(0.7)
        mine(fx_ + dx, fy_ + dy, label, (fx_, fy_))
    # ---- a stair-stepped tunnel: the tile is 2 across and 3 up
    stage(); set_tiles(box_tiles(SX + 40, SX + 43, TY, TY + 2, -1) + box_tiles(SX + 44, SX + 45, TY - 2, TY, -1))
    tpx(adm, SX + 41, TY + 2); time.sleep(0.7)
    mine(SX + 43, TY - 1, "stair step 2 across, 3 up", (SX + 41, TY + 2))


# ====================================================================================================== placefix: placement spots and refusals, give by name, wait, bounds, vein drops, the shelter
def e2e_placefix(tk, adm):
    """The agent-tool problems of the 2026-12-20 squad run."""
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    BENCH, FURN, GRASS_T, TREE_T, AMETHYST_T, GOLD_T = 18, 17, 2, 5, 67, 8
    want = set((os.environ.get("AL_PLACEFIX") or "place,wait,give,bounds,vein,shelter").split(","))
    settle(tk); tool(tk, "cancel_script"); admin("lab_set_time", day=True)
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    admin("give", agent=aid, item="Copper Pickaxe", count=1)

    def stage():
        settle(tk)
        set_tiles(box_tiles(SX - 14, SX + 60, f - 20, f, -1) + box_tiles(SX - 14, SX + 60, y0, y0 + 20, 1))
        adm_try("lab_clear_liquid", x0=SX - 14, x1=SX + 60, y0=f - 20, y1=y0 + 20)
        adm_try("lab_items_clear")
        admin("lab_clear_hostiles"); admin("lab_heal"); tool(adm["token"], "resume")

    def at(x, y):
        tp(adm, x, y); time.sleep(0.7)

    def have(item, n):
        it = {"Work Bench": 36, "Furnace": 33, "Stone Block": 3, "Dirt Block": 2, "Grass Seeds": 62, "Wood": 9, "Gold Ore": 13, "Amethyst": 181, "Iron Bar": 22}[item]
        admin("lab_set_item", agent=aid, item=it, count=n)

    def txt(r, b): return (r.get("error") or json.dumps(r.get("result"))) if refused(r) else b.get("last_result", "")

    def place(item, x, y, max_s=30):
        r = tool(tk, "body_place", item_type=item, tile=[x, y]); b = body(tk) if refused(r) else wait_idle(tk, max_s)
        return r, txt(r, b)

    def tile(x, y): return admin("lab_tiles", at=[[x, y]])[0]

    if "place" in want:
        stage(); at(SX, f); have("Work Bench", 1)
        set_tiles([[SX + 4, y0, -1]])   # a one-tile hole under the asked spot; flat ground beside it
        r, t = place("Work Bench", SX + 3, f)
        n = len(admin("lab_find_tile", type=BENCH, x0=SX - 8, x1=SX + 12, y0=f - 4, y1=f))
        check("placefix place: a Work Bench asked over a hole goes to the nearest spot that takes it, and the answer says so", n == 2 and "nearest spot" in t, f"{t[:260]} | bench tiles {n}")
        stage(); set_tiles([[x, y0, -1] for x in range(SX - 14, SX + 30) if (x - SX - 4) % 3 == 0]); at(SX, f); have("Furnace", 1)
        r, t = place("Furnace", SX + 4, f)
        check("placefix place: with no spot anywhere the refusal names the gap and how to fill it", refused(r) and "flat solid tiles" in t and "fill the gap at (" in t, t[:400])
        stage(); at(SX, f); have("Stone Block", 5)
        r, t = place("Stone Block", SX + 3, f - 3)
        check("placefix place: a block in open air is refused in plain words (what holds a block)", refused(r) and "can hold" in t and "background wall" in t, t[:300])
        stage(); at(SX, f); have("Stone Block", 5); admin("lab_liquid", kind="water", tiles=[[SX + 4, f - 3]])
        r, t = place("Stone Block", SX + 3, f - 3)
        check("placefix place: water beside a tile holds no block, and that is said up front (not after five vanilla tries)", refused(r) and "can hold" in t and "tries" not in t, t[:300])
        stage(); set_tiles([[SX + 3, y0, GRASS_T]] + [[SX + 3, y, TREE_T] for y in range(f - 4, f + 1)]); at(SX, f)
        r = tool(tk, "body_mine", tile=[SX + 3, y0]); t = txt(r, body(tk) if refused(r) else wait_idle(tk, 20))
        check("placefix place: mining the grass under a tree says a tree stands on it", "a tree stands on it" in t, t[:300])
        stage(); at(SX, f); have("Stone Block", 5); set_tiles([[SX + 3, y0, GRASS_T]])
        r, t = place("Stone Block", SX + 3, y0)
        check("placefix place: asking for the ground tile itself says to place one above", refused(r) and "the ground itself" in t and f"({SX + 3},{f})" in t, t[:300])
        r, t = place("Stone Block", SX + 3, f)
        check("placefix place: a block goes on grass as a player places it", tile(SX + 3, f) == 1, t[:200])
        stage(); at(SX, f); have("Grass Seeds", 5); set_tiles([[SX + 3, y0, 0]])
        r, t = place("Grass Seeds", SX + 3, y0)
        check("placefix place: grass seeds are sown onto dirt as a player sows them", tile(SX + 3, y0) == GRASS_T, t[:300])

    if "wait" in want:
        # an enemy that stays away is left there: the wait does not walk off after it
        stage(); at(SX, f); admin("lab_heal"); time.sleep(2.0)
        sx = body(tk)["x"]; h = admin("lab_hold_npc", type=3, x=sx + 10, y=f - 1)
        tool(tk, "body_wait", ticks=600); tool(tk, "resume"); xs = []; t0 = time.time()
        while time.time() - t0 < 9:
            xs.append(body(tk)["x"]); time.sleep(0.8); tool(tk, "resume")
        note(f"placefix wait held enemy 10 tiles off: body x {xs} from {sx}")
        check("placefix wait: a waiting body does not walk off after an enemy that stays 10 tiles away", max(abs(x - sx) for x in xs) <= 4, f"from {sx}: {xs}")
        admin("lab_release_npc", who=h["who"]); admin("lab_heal"); settle(tk)
        stage(); at(SX, f)
        z = admin("lab_spawn_enemy", type=3, x=SX + 2, y=f)   # a zombie beside the waiting body
        life0 = admin("lab_npc", who=z["who"])["life"]
        r = tool(tk, "body_wait", ticks=600); seen = []
        t0 = time.time()
        while time.time() - t0 < 14:
            e = admin("lab_enemy_pos", who=z["who"]); seen.append(e["life"] if e["active"] else 0)
            if seen[-1] <= 0: break
            time.sleep(0.5)
        b = body(tk); lo = min(seen)
        note(f"placefix wait: zombie life {life0} -> {lo} over {len(seen)} samples; body ({b['x']},{b['y']}) {b.get('last_result')} dbg {adm_try('lab_fight_debug', agent=aid)}")
        check("placefix wait: a waiting body strikes the zombie beside it", lo <= life0 - 20 or lo == 0, f"zombie {life0} -> {lo}")
        admin("lab_clear_hostiles"); settle(tk)
        # what killed the squad's resting bodies: a Clad Crab (Calamity only), and a Demon Eye from above at night
        for label, who in (("Clad Crab", "CalamityMod/CladCrab"), ("Demon Eye", None)):
            t = (adm_try("lab_npc_type", name=who) or {}).get("type") if who else 2
            if not t: note(f"placefix wait: no {label} in this mod set"); continue
            stage(); at(SX, f); admin("lab_set_time", day=who is not None)
            z = admin("lab_spawn_enemy", type=t, x=SX + 3, y=f - (0 if who else 6))
            life0 = admin("lab_npc", who=z["who"])["life"]; hp0 = body(tk)["hp"]
            tool(tk, "body_wait", ticks=900); tool(tk, "resume"); seen = []; dbg = []; t0 = time.time()
            while time.time() - t0 < 20:
                e = admin("lab_enemy_pos", who=z["who"]); seen.append((e["life"] if e["active"] else 0, e["x"] - SX))
                d = adm_try("lab_fight_debug", agent=aid) or {}; dbg.append(f"{d.get('state')}/{d.get('target')}@{body(tk)['x'] - SX}")
                if seen[-1][0] <= 0: break
                time.sleep(0.8); tool(tk, "resume")
            lo = min(v[0] for v in seen); b = body(tk)
            note(f"placefix wait {label}: life {life0} -> {lo}; samples {seen[:30]}; brain {dbg[:30]}; body hp {hp0} -> {b['hp']} at ({b['x']},{b['y']})")
            check(f"placefix wait: a waiting body strikes the {label} that comes at it", lo < life0, f"{life0} -> {lo}")
            admin("lab_clear_hostiles"); settle(tk); t0 = time.time()
            while time.time() - t0 < 60:
                if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
                time.sleep(1.0)
            admin("lab_heal")
    if "give" in want:
        stage(); at(SX, f)
        friend = admin("lab_second_agent", id="pf2", name="Pvt. Porter", x=SX + 8, y=f); ft = friend["token"]; time.sleep(1.0)
        have("Wood", 0); have("Gold Ore", 0); have("Iron Bar", 0); have("Iron Bar", 7)
        inv = tool(tk, "look", what="inventory")["result"]["bag"]
        other = next(int(l.split(":")[0].split()[-1]) for l in inv if "Copper Pickaxe" in l)
        before = bag_count(ft, "Iron Bar")
        r = tool(tk, "body_give", item="Iron Bar", count=4, to="pf2", bag_slot=other); b = wait_idle(tk, 40); t = txt(r, b)
        after = bag_count(ft, "Iron Bar")
        check("placefix give: give by name hands over that item even when the named slot holds another", after - before == 4 and bag_count(tk, "Iron Bar") == 3 and bag_count(tk, "Copper Pickaxe") >= 1 and "Iron Bar" in t, f"{before}->{after}: {t[:260]}")
        r = tool(tk, "body_give", item="Gold Ore", to="pf2"); t = json.dumps(r)
        check("placefix give: a give of an item not carried is refused", refused(r) and "no Gold Ore" in t, t[:200])
        admin("lab_remove_agent", agent="pf2")

    if "bounds" in want:
        stage(); at(SX, f); tool(tk, "set_bounds", clear=True)
        r = tool(tk, "body_go_to", tile=[SX + 3, f], bounds={"max_distance": 6, "from": [SX, f]}); wait_idle(tk, 30)
        time.sleep(0.5)
        r = tool(tk, "body_dig_hold", direction="right", seconds=14, torches=False, rope=False); b = wait_idle(tk, 25); t = txt(r, b)
        r2 = tool(tk, "body_walk", tiles=12); b = wait_idle(tk, 25)
        check("placefix bounds: one call's bounds end with it; the next action is not held to its anchor", "your bounds" not in t, t[:300])
        stage(); set_tiles(box_tiles(SX + 4, SX + 30, f - 3, f, 1)); at(SX, f)
        tool(tk, "set_bounds", max_distance=6, **{"from": [SX, f]})
        r = tool(tk, "body_go_to", tile=[SX + 3, f]); wait_idle(tk, 30)
        tool(tk, "set_bounds", max_distance=60, **{"from": [SX, f]})
        r = tool(tk, "body_dig_hold", direction="right", seconds=14, torches=False, rope=False); b = wait_idle(tk, 25); t = txt(r, b)
        check("placefix bounds: new set_bounds hold for the next action", "your bounds" not in t and b["x"] > SX + 7, f"x {b['x']} {t[:300]}")
        tool(tk, "set_bounds", clear=True)

    if "vein" in want:
        for label, block, item, type_ in (("gold in a pit", GOLD_T, "Gold Ore", 13), ("amethyst in a pit", AMETHYST_T, "Amethyst", 181)):
            stage()
            vein = [[x, y, block] for x in (SX + 4, SX + 5) for y in (y0, y0 + 1)]
            set_tiles(vein); at(SX, f); have(item, 0)
            n0 = bag_count(tk, item)
            r = tool(tk, "body_mine_vein", tile=[SX + 4, y0]); b = wait_idle(tk, 90); t = txt(r, b); time.sleep(1.0)
            n1 = bag_count(tk, item)
            left = adm_try("lab_items_near", x=SX + 4, y=f, r=12, type=type_)
            check(f"placefix vein: {label}: all 4 drops reach the bag", n1 - n0 == 4, f"bag {n0}->{n1} left {left} body ({b['x']},{b['y']}) {t[:300]}")

        # drops at the bottom of a one-wide hole no walk reaches, silver lining one side: the pickup digs, and leaves the silver
        stage(); hole = [[SX + 4, y, -1] for y in range(y0 + 1, y0 + 9)]
        set_tiles([[SX + 4, y0, GOLD_T]] + [[SX + 3, y, 9] for y in range(y0, y0 + 9)] + hole); at(SX, f); have("Gold Ore", 0)
        s0 = adm_try("lab_craft_stats") or {}
        r = tool(tk, "body_mine_vein", tile=[SX + 4, y0]); b = wait_idle(tk, 120); t = txt(r, b); time.sleep(1.0)
        s1 = adm_try("lab_craft_stats") or {}; silver = sum(1 for y in range(y0, y0 + 9) if tile(SX + 3, y) == 9); got = bag_count(tk, "Gold Ore")
        note(f"placefix vein hole: bag {got} silver {silver}/9 digs {s1.get('drop_digs', 0) - s0.get('drop_digs', 0)} {s1.get('last_pickup')} body ({b['x']},{b['y']}) {t[:300]}")
        check("placefix vein: a drop no walk reaches is dug to or reported, and the dig breaks none of the silver beside it", silver == 9 and (got == 1 or "lie on the ground" in t), f"bag {got} silver {silver}/9 {t[:300]}")

    if "shelter" in want:
        stage(); set_tiles(box_tiles(SX - 14, SX + 60, y0, y0 + 9, 0)); set_tiles([[x, y0, GRASS_T] for x in range(SX - 14, SX + 60)]); at(SX, f); have("Dirt Block", 10); have("Stone Block", 0)
        admin("lab_set_time", day=False)

        def covered():
            bx = body(tk)["x"]; roof = admin("lab_find_tile", type=0, x0=bx - 2, x1=bx + 2, y0=y0, y1=y0)
            px = admin("lab_body_px", agent=aid); l, rt = int(px["left"] // 16), int((px["right"] - 1) // 16)
            return all(tile(x, y0) == 0 for x in range(l, rt + 1)) and px["top"] >= (y0 + 1) * 16, f"body px {px} under row {y0}: {[tile(x, y0) for x in range(l - 1, rt + 2)]}"
        ev, r = run_to_end(tk, "shelter", {"until": "told"}, {}, wait_s=120)
        ok, d = covered()
        check("placefix shelter: a pit is dug, the body is in it under a block roof", ev is not None and ev["kind"] == "script_done" and ok, f"{(ev or r).get('text', r)!s:.300} | {d}")
        z = admin("lab_spawn_enemy", type=3, x=body(tk)["x"] + 3, y=f); admin("lab_heal"); tool(tk, "resume")
        hp0 = tool(tk, "status")["result"]["body"]["hp"]; time.sleep(8.0); hp1 = tool(tk, "status")["result"]["body"]["hp"]
        check("placefix shelter: a zombie walking over the roof does not reach the body", hp1 >= hp0, f"hp {hp0}->{hp1}")
        admin("lab_clear_hostiles"); tool(tk, "resume")
        ev, r = run_to_end(tk, "shelter", {"open": True}, {}, wait_s=90)
        b = body(tk)
        check("placefix shelter: open=true opens the roof and the body climbs out", ev is not None and ev["kind"] == "script_done" and b["y"] < y0, f"body ({b['x']},{b['y']}) ground {y0}: {(ev or r)!s:.300}")
        # until dawn
        stage(); set_tiles(box_tiles(SX - 14, SX + 60, y0, y0 + 9, 0)); at(SX + 20, f); have("Dirt Block", 0); admin("lab_set_time", day=False); tool(tk, "resume")
        r = tool(tk, "run_script", name="shelter", args={}, stop={}); t0 = time.time(); closed = None
        while time.time() - t0 < 100 and not closed:
            for e in events(tk, 3.0):
                if "covered" in e.get("text", "") or e["kind"] in ("script_stuck", "script_done"): closed = e
        ok, d = covered()
        check("placefix shelter: with no blocks carried it roofs with the dirt it dug, and waits for dawn", r.get("ok") and closed is not None and closed["kind"] == "script_progress" and ok, f"{r.get('error')} {(closed or {}).get('text')!s:.200} | {d}")
        time.sleep(45.0); ss = tool(tk, "script_status")
        check("placefix shelter: waiting at night is not 'stuck'", "shelter" in json.dumps(ss) and "waiting for dawn" in json.dumps(ss), json.dumps(ss)[:300])
        admin("lab_set_time", day=True); tool(tk, "resume"); done = None; t0 = time.time()
        while time.time() - t0 < 90 and not done:
            for e in events(tk, 3.0):
                if e["kind"] in ("script_stuck", "script_done"): done = e
        b = body(tk)
        check("placefix shelter: at dawn it opens and climbs out", done is not None and done["kind"] == "script_done" and b["y"] < y0, f"body ({b['x']},{b['y']}) {(done or {}).get('text')!s:.300}")
        admin("lab_set_time", day=True)


def e2e_wormhole(tk, adm):
    """A Wormhole Potion click on an agent's map head, the server half: the sender must be alive and hold a potion and the levy must be an agent with a body; one potion is used and the player lands beside the levy."""
    x0, y0 = adm["x0"], adm["y0"]; aid = adm["id"]
    admin("lab_fake_human", slot=8, name="Eve2", on=True)
    admin("lab_human_set", slot=8, x=x0 + 300, y=y0 - 3, life=100, life_max=100)
    r0 = admin("lab_wormhole", slot=8, agent=aid)
    check("wormhole: without a potion nothing happens and the player is told", r0["ok"] is False and "Wormhole" in (r0["why"] or ""), str(r0))
    admin("lab_human_item", slot=8, item=2997, count=3, at=6)
    r1 = admin("lab_wormhole", slot=8, agent=aid)
    check("wormhole: with a potion the player lands beside the agent levy and one potion is used", r1["ok"] is True and r1["potions_before"] == 3 and r1["potions_after"] == 2 and abs(r1["x"] + 10 - r1["levy_x"]) <= 90 and abs(r1["y"] + 21 - r1["levy_y"]) <= 80, str(r1))
    r2 = admin("lab_wormhole", slot=8, agent=aid, dead=True)
    check("wormhole: not while dead (the potion is kept)", r2["ok"] is False and r2["potions_after"] == 2, str(r2))
    admin("lab_human_set", slot=8, dead=False, life=100)
    plain = admin("lab_coop_levy", body=False, n=1, name="Pvt. Plain")["levy_ids"][0]
    r3 = admin("lab_wormhole", slot=8, levy_id=plain)
    check("wormhole: an ordinary levy cannot be teleported to (the potion is kept)", r3["ok"] is False and r3["potions_after"] == 2, str(r3))
    admin("lab_fake_human", slot=8, name="Eve2", on=False)

def e2e_fx(tk, adm):
    """What an agent body does is sent to clients as sounds and dust (a dedicated server plays none itself): a pickaxe swing and a tile hit and break reach the relay, which counts what it caught (no client is connected here, so what is checked is the server half)."""
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    settle(tk); tool(tk, "cancel_script"); admin("lab_set_time", day=True)
    set_tiles(box_tiles(SX - 6, SX + 40, f - 30, f, -1) + box_tiles(SX - 6, SX + 40, y0, y0 + 20, 1))
    admin("lab_clear_hostiles"); tpx(adm, SX + 4, f); time.sleep(0.8)
    set_tiles([[SX + 7, f, 0], [SX + 7, f - 1, 0]])
    s0 = admin("lab_fx_stats")
    r, last, b = act(tk, "body_mine", tile=[SX + 7, f], max_s=30)
    s1 = admin("lab_fx_stats")
    check("fx: mining a block sends the swing and tile sounds to the relay (the server plays none; a client gets them in one AgentFx packet)", s1["sounds"] >= s0["sounds"] + 2 and "Terraria/Sounds/" in s1["last_sound"], f"{s0} -> {s1} {last[:120]}")
    check("fx: and the dust the hits and the break make", s1["dust"] > s0["dust"], f"{s0} -> {s1}")
    s2 = admin("lab_fx_stats"); pr = tool(tk, "body_place", item_type="Stone Block", tile=[SX + 7, f]); wait_idle(tk, 30); s3 = admin("lab_fx_stats")
    check("fx: placing a block is sent too (the tile's place sound)", s3["sounds"] > s2["sounds"], f"{s2} -> {s3} {json.dumps(pr.get('result'))[:120]}")
    note(f"fx: last sound relayed {s1['last_sound']}; packets sent {s1['packets']} (no client connected in this lab)")

def agent_looks():
    """Every agent levy has its own look (the record's, saved and sent to clients like an ordinary levy's), the operator can set it, and a new agent's is stable by levy id."""
    r1 = admin("spawn_agent", id="look1", name="Pvt. Look1", start_kit=False)
    r2 = admin("spawn_agent", id="look2", name="Pvt. Look2", start_kit=False)
    r3 = admin("spawn_agent", id="look3", name="Pvt. Look3", start_kit=False, appearance={"male": False, "hair": 7, "hair_color": "#112233", "shirt_color": [200, 10, 20]})
    a1, a2, a3 = r1.get("appearance") or {}, r2.get("appearance") or {}, r3.get("appearance") or {}
    check("looks: two new agents get different looks (they were identical)", bool(a1) and bool(a2) and a1 != a2, f"{a1} | {a2}")
    check("looks: the operator's appearance object is applied (male, hair style, colours as hex or r,g,b); the rest is rolled", a3.get("male") is False and a3.get("hair") == 7 and a3.get("hair_color") == "#112233" and a3.get("shirt_color") == "#c80a14" and a3.get("skin_variant") in (4, 5, 6, 7, 9), str(a3))
    s1 = admin("set_appearance", agent="look1", preset="a1")["appearance"]
    check("looks: set_appearance applies the table's look (Pvt. Ada: a woman, auburn bob, olive tunic) to a running agent", s1.get("male") is False and s1.get("hair_color") == "#5a2a1c" and s1.get("shirt_color") == "#5f6b3a" and s1.get("hair") == 8, str(s1))
    s2 = admin("set_appearance", agent="look1", gender="male", hair=3)["appearance"]
    check("looks: set_appearance changes only what is named, and a gender change puts the skin variant on that gender's list", s2.get("male") is True and s2.get("hair") == 3 and s2.get("shirt_color") == "#5f6b3a" and s2.get("skin_variant") in (0, 1, 2, 3, 8), str(s2))
    r5 = admin("spawn_agent", id="look5", name="Pvt. Look5", start_kit=False, appearance="a5")["appearance"]
    check("looks: spawn_agent appearance \"a5\" takes the table's look", r5.get("male") is False and r5.get("shirt_color") == "#7a7a4a", str(r5))
    bad = call("/admin/spawn_agent", {"id": "look4", "appearance": {"hair": 999}}, A.admin)
    check("looks: an appearance that is not a look is refused and makes no agent", bad[1].get("ok") is False and "hair" in json.dumps(bad[1]), str(bad)[:200])

def get_admin(path, token=None):
    """GET /admin/<path> (a query string allowed): (status, json)."""
    req = urllib.request.Request(A.url + "/admin/" + path, method="GET")
    if token: req.add_header("Authorization", "Bearer " + token)
    try:
        with urllib.request.urlopen(req, timeout=30) as r: return r.status, json.loads(r.read().decode("utf-8"))
    except urllib.error.HTTPError as e:
        return e.code, json.loads(e.read() or b"{}")


def agent_voice():
    """Agent voices: the catalog, set_voice (list, set, refuse), saved with the record across a rebind, and the speech feed (order, since, UTF-8, distance, admin only)."""
    here = os.path.dirname(os.path.abspath(__file__))
    cat = json.load(open(os.path.join(here, "voice", "voices.json"), encoding="utf-8"))["voices"]
    ids = [v["id"] for v in cat]
    r1 = admin("spawn_agent", id="voice1", name="Pvt. Voice1", start_kit=False); t1 = r1["token"]
    r2 = admin("spawn_agent", id="voice2", name="Pvt. Voice2", start_kit=False); t2 = r2["token"]
    mod_copy = os.path.join(here, "..", "..", "Levy", "Common", "Agents", "Link", "AgentVoices.json")
    if os.path.exists(mod_copy):
        check("voices: the mod's embedded catalog is the same file as tools/agents/voice/voices.json", open(mod_copy, "rb").read() == open(os.path.join(here, "voice", "voices.json"), "rb").read())
    lst = tool(t1, "set_voice").get("result", {})
    got = [v["id"] for v in lst.get("voices", [])]
    check("voices: set_voice with no argument lists the whole catalog with a plain description each and names the current voice", got == ids and all(v.get("description") for v in lst["voices"]) and lst.get("your_voice") in ids and lst.get("chosen") is False, str(lst)[:300])
    d1, d2 = lst["your_voice"], tool(t2, "set_voice").get("result", {}).get("your_voice")
    check("voices: a default voice is given per agent until it picks (stable between calls)", tool(t1, "set_voice").get("result", {}).get("your_voice") == d1 and d2 in ids, f"{d1} {d2}")
    bad = tool(t1, "set_voice", voice="no_such_voice")
    check("voices: an unknown voice id is refused and the refusal carries the list", bad.get("ok") is False and "Voices:" in json.dumps(bad) and ids[0] in json.dumps(bad), json.dumps(bad)[:200])
    pick = ids[-1] if d1 != ids[-1] else ids[-2]
    ok = tool(t1, "set_voice", voice=pick)
    again = tool(t1, "set_voice").get("result", {})
    check("voices: set_voice sets the voice and the list then shows it as chosen", ok.get("ok") and ok["result"]["voice"] == pick and again.get("your_voice") == pick and again.get("chosen") is True, str(ok)[:200] + str(again)[:100])
    pick2 = ids[1] if d2 != ids[1] else ids[2]
    op = admin("set_voice", agent="voice2", voice=pick2)
    check("voices: the operator sets a voice with /admin/set_voice and an unknown one is refused", op["voice"] == pick2 and call("/admin/set_voice", {"agent": "voice2", "voice": "zzz"}, A.admin)[1].get("ok") is False and tool(t2, "set_voice")["result"]["your_voice"] == pick2)
    rt = admin("lab_voice_roundtrip", agent="voice1", unbind=True)
    check("voices: the voice is saved with the levy record, loads back from the save, and an ordinary record carries no voice key", rt["saved"] == pick and rt["loaded"] == pick and rt["plain_has_key"] is False, str(rt))
    rb = admin("add_agent", id="voice1b", levy_id=rt["levy_id"])
    after = tool(rb["token"], "set_voice").get("result", {})
    check("voices: a rebound agent (same levy, new binding) still has the chosen voice", after.get("your_voice") == pick and after.get("chosen") is True, str(after)[:200])
    # the speech feed
    s0 = admin("speech")
    lines = ["First line.", "Second: em dash — and an emoji \U0001F600, café.", "Third line from the other agent."]
    tool(rb["token"], "say", text=lines[0]); tool(t2, "say", text=lines[1]); tool(rb["token"], "say", text=lines[2])
    sp = admin("speech", since=s0["latest"])
    rows = sp["lines"]
    check("speech: the say lines come back in order with seq, agent, name, voice, text and tick", [r["text"] for r in rows] == lines and [r["seq"] for r in rows] == sorted(r["seq"] for r in rows) and rows[0]["agent"] == "voice1b" and rows[1]["agent"] == "voice2" and rows[0]["voice"] == pick and rows[1]["voice"] == pick2 and all(isinstance(r["tick"], int) and r["name"] for r in rows), json.dumps(rows, ensure_ascii=False)[:400])
    check("speech: text keeps UTF-8 whole (em dash, emoji, accented letter)", rows[1]["text"] == lines[1] and "—" in rows[1]["text"] and "\U0001F600" in rows[1]["text"])
    c, g = get_admin("speech?since=" + str(rows[0]["seq"]), A.admin)
    check("speech: GET /admin/speech?since=N returns only the lines after N", c == 200 and [r["text"] for r in g["result"]["lines"]] == lines[1:], str(g)[:300])
    c, g2 = get_admin("speech?since=" + str(sp["latest"]), A.admin)
    check("speech: since the newest seq the feed is empty", c == 200 and g2["result"]["lines"] == [] and g2["result"]["latest"] == sp["latest"])
    long_t = "x" * 280 + " — end"
    tool(t2, "say", text=long_t)
    ln = admin("speech", since=sp["latest"])["lines"]
    check("speech: a long line is whole as said (only the say limit of 300 applies)", len(ln) == 1 and ln[0]["text"] == long_t, str(len(ln[0]["text"]) if ln else None))
    check("speech: with no human player in the world the speaker's distance is null", all(r["distance_tiles"] is None for r in rows), str([r["distance_tiles"] for r in rows]))
    # admin only
    c1, e1 = get_admin("speech?since=0")
    c2, e2 = get_admin("speech?since=0", rb["token"])
    c3, e3 = call("/admin/speech", {}, rb["token"])
    c4, e4 = call("/tool/speech", {}, rb["token"])
    c5, e5 = call("/tools", None, rb["token"])
    names = [t["name"] for t in e5.get("result", [])]
    check("speech: the feed needs the admin token (no token and an agent's token are refused) and no agent tool exposes it", c1 == 401 and c2 == 401 and c3 == 401 and e4.get("ok") is False and "speech" not in names and "set_voice" in names, f"{c1} {c2} {c3} {e4} voice tool listed {'set_voice' in names}")


def e2e_peek(tk, adm):
    """peek_chest: a chest within reach or seen within N tiles is listed, read only; an unseen or far one is refused with the reason."""
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    settle(tk); tool(tk, "cancel_script"); admin("lab_set_time", day=True)
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    tl = call("/tools", None, tk)[1]["result"]; names = [t["name"] for t in tl]
    check("peek: peek_chest is a tool", "peek_chest" in names, str(names)[:200])
    set_tiles(box_tiles(SX - 6, SX + 120, f - 30, f, -1) + box_tiles(SX - 6, SX + 120, y0, y0 + 20, 1))
    for x in range(SX - 6, SX + 40, 8): admin("lab_raw_tiles", tiles=[[x, f - 3, 4]])   # the strip is lit by its own torches: a body sees by the torches in its bag, and the sections before this one leave none (craft empties the bag)
    admin("lab_clear_hostiles"); tpx(adm, SX + 4, f); time.sleep(0.8)
    near = admin("lab_chest_make", x=SX + 8, y=f, item=9, count=37)        # 4 tiles away
    mid = admin("lab_chest_make", x=SX + 20, y=f, item=22, count=11)       # 16 tiles away
    mid2 = admin("lab_chest_make", x=SX + 30, y=f, item=22, count=12)      # 26 tiles away
    far = admin("lab_chest_make", x=SX + 100, y=f, item=23, count=5)       # 96 tiles away
    admin("lab_scan_now"); time.sleep(0.5); admin("lab_scan_now")
    bag0 = tool(tk, "look", what="inventory")["result"]["bag"]
    r = tool(tk, "peek_chest"); res = r.get("result", {})
    check("peek: with no argument the nearest seen chest is listed with its stacks, read only", r.get("ok") and res.get("chest") == near["chest"] and any("Wood x37" in l for l in res.get("items", [])) and res.get("read_only") is True, json.dumps(r)[:400])
    check("peek: a chest 4 tiles away is within reach", res.get("in_reach") is True, json.dumps(res)[:300])
    r2 = tool(tk, "peek_chest", chest=mid["chest"]); res2 = r2.get("result", {})
    check("peek: a seen chest 16 tiles away is listed (not in reach)", r2.get("ok") and res2.get("in_reach") is False and any("x11" in l for l in res2.get("items", [])), json.dumps(r2)[:400])
    r3 = tool(tk, "peek_chest", chest=mid2["chest"]); res3 = r3.get("result", {})
    check("peek: the default radius reaches 40 tiles; a chest 26 tiles away is listed", r3.get("ok") and any("x12" in l for l in res3.get("items", [])), json.dumps(r3)[:300])
    r3b = tool(tk, "peek_chest", chest=mid2["chest"], radius=20)
    check("peek: radius=20 refuses the chest 26 tiles away and says how far", "tiles away" in json.dumps(r3b) and "items" not in json.dumps(r3b), json.dumps(r3b)[:300])
    r4 = tool(tk, "peek_chest", chest=far["chest"], radius=60)
    check("peek: a chest 96 tiles away is refused whatever the radius", "tiles away" in json.dumps(r4) and "items" not in json.dumps(r4), json.dumps(r4)[:300])
    r5 = tool(tk, "peek_chest", tile=[near["x"] + 1, near["y"]]); res5 = r5.get("result", {})
    check("peek: tile=[x,y] on any tile of the chest names it", r5.get("ok") and res5.get("chest") == near["chest"], json.dumps(r5)[:300])
    r6 = tool(tk, "peek_chest", chest=9999)
    check("peek: an index with no chest is a plain refusal", "no chest with index" in json.dumps(r6), json.dumps(r6)[:200])
    bag1 = tool(tk, "look", what="inventory")["result"]["bag"]
    check("peek: nothing was taken (the chest still holds its 37 wood and the bag is unchanged)", admin("lab_chest_count", chest=near["chest"]) == 37 and bag0 == bag1, f"{admin('lab_chest_count', chest=near['chest'])} {bag0} vs {bag1}")


ITEM_SPARK = "WandofSparking"


def e2e_pickup(tk, adm):
    """Items a player leaves on the ground: the body picks up whatever it stands on without being told, items in grab range fly to it (the player's pull, synced), a popup with the item's name shows over its head, and a grab delay is kept."""
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    settle(tk); tool(tk, "cancel_script"); admin("lab_set_time", day=True)
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    set_tiles(box_tiles(SX - 6, SX + 120, f - 30, f, -1) + box_tiles(SX - 6, SX + 120, y0, y0 + 20, 1))
    admin("lab_clear_hostiles"); tpx(adm, SX + 4, f); time.sleep(1.0)
    def bp(): return admin("lab_body_px", agent=aid)
    def st(): return admin("lab_pickup_stats")
    def probe(k): return admin("lab_item_probe", item=k)
    # 1. an item right on the body: picked up with no call, popup over the head, nothing else needed
    b = bp(); w0 = bag_count(tk, "Wood"); s0 = st()
    k = admin("lab_item_at", px=b["x"], py=b["y"], item=9, count=20, delay=0)
    advance(20)
    p1 = probe(k); s1 = st()
    check("pickup 1: an item under the body goes into the bag with no call (the body picks up what it walks over)", not p1["active"] and bag_count(tk, "Wood") == w0 + 20, f"{p1} wood {w0}->{bag_count(tk, 'Wood')}")
    check("pickup 1: a popup with the item's name and count was sent for the whole server to show over the head", s1["popups"] == s0["popups"] + 1 and s1["last_popup"] == "Wood (20)", f"{s0} -> {s1}")
    k = admin("lab_item_at", px=b["x"], py=b["y"], item=ITEM_SPARK, count=1, delay=0)
    advance(20); s2 = st()
    check("pickup 1: a single item's popup is its name alone", s2["last_popup"] == "Wand of Sparking" and bag_count(tk, "Wand of Sparking") >= 1, str(s2))
    check("pickup 1: the popup of a rarity 0 item is white (it was black: the server's ItemRarity table is empty)", s1.get("last_popup_rgb") == [255, 255, 255], str(s1.get("last_popup_rgb")))
    note(f"pickup 1: what the old colour source gives on this server: ItemRarity.GetColor(0) = {s1.get('server_rare0_rgb')}, GetColor(1) = {s1.get('server_rare1_rgb')} (a rarity 1 item should be [150, 150, 255])")
    k = admin("lab_item_at", px=b["x"], py=b["y"], item=50, count=1, delay=0)  # Magic Mirror, rarity 1
    advance(20); s3 = st()
    check("pickup 1: the popup of a rarity 1 item is the rarity blue", s3["last_popup"] == "Magic Mirror" and s3.get("last_popup_rgb") == [150, 150, 255], str(s3))
    # 2. an item beside the body, inside the grab range but not touching: it flies to the body, then goes in
    b = bp(); w1 = bag_count(tk, "Wood"); s0 = st()
    k = admin("lab_item_at", px=b["right"] + 30, py=b["y"], item=9, count=5, delay=0)
    p0 = probe(k); dist0 = abs(p0["x"] - b["x"])
    advance(1); pa = probe(k)
    moved = pa["active"] and abs(pa["x"] - b["x"]) < dist0 - 1 and pa["vx"] < -1
    advance(30); pz = probe(k); s1 = st()
    check("pickup 2: an item 30 px from the body (inside the player's grab range) is pulled toward it", moved and s1["pulled"] > s0["pulled"], f"dist {dist0:.0f} -> {abs(pa['x'] - b['x']) if pa['active'] else 'gone'} vx {pa.get('vx')} pulled {s0['pulled']}->{s1['pulled']}")
    check("pickup 2: and goes into the bag when it reaches it", not pz["active"] and bag_count(tk, "Wood") == w1 + 5, f"{pz} wood {w1}->{bag_count(tk, 'Wood')}")
    # 3. an item far out of range stays where it is
    b = bp(); k = admin("lab_item_at", px=b["right"] + 140, py=b["y"], item=9, count=1, delay=0); advance(90); pf = probe(k)
    check("pickup 3: an item 140 px away is left alone", pf["active"] and abs(pf["vx"]) < 0.5, str(pf));
    # 4. a grab delay (what a thrown item carries) is respected, then the item is taken
    b = bp(); w2 = bag_count(tk, "Wood"); k = admin("lab_item_at", px=b["x"], py=b["y"], item=9, count=3, delay=100)
    advance(40); pd = probe(k)
    check("pickup 4: an item with 100 ticks of grab delay left under the body is not taken yet", pd["active"] and bag_count(tk, "Wood") == w2, f"{pd}")
    advance(120); pd2 = probe(k)
    check("pickup 4: and is taken once the delay is over", not pd2["active"] and bag_count(tk, "Wood") == w2 + 3, f"{pd2} wood {w2}->{bag_count(tk, 'Wood')}")
    # 5. an item slot index left on the thrown list by an item that is gone does not hold the next item that lands in that slot
    b = bp(); w3 = bag_count(tk, "Wood"); r = admin("lab_stale_thrown", px=b["x"], py=b["y"])
    advance(8); k5 = admin("lab_item_at", px=b["x"], py=b["y"], item=9, count=7, delay=0)
    advance(25); ps = probe(k5)
    check("pickup 5: a human's item landing in a slot the body once threw into is picked up at once (the stale thrown mark is dropped)", k5 == r["stale"] and not ps["active"] and bag_count(tk, "Wood") == w3 + 7, f"{r} item slot {k5} {ps} wood {w3}->{bag_count(tk, 'Wood')}")
    # 6. the grab range is the player's own rule for the body's gear
    gr = admin("lab_grab_range", agent=aid)
    check("pickup 6: the body's item grab range is the player's rule on its gear (at least the default 38 pixels, no Treasure Magnet worn)", 38 <= gr["range"] <= 80 and gr["treasure_magnet"] is False, str(gr))


def e2e_input(tk, adm):
    """Held jump (a ledge climbed in one hold), Smart Cursor digging, drop and give, on the real body in a stone stage far east of the arena."""
    import re as _re
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    tl = call("/tools", None, tk)[1]["result"]; names = [t["name"] for t in tl]
    has = {n: n in names for n in ("body_dig_hold", "body_drop", "body_give")}
    jump_param = "jump" in json.dumps(next((t for t in tl if t["name"] == "body_hold"), {}).get("input_schema", {}))
    check("input: body_dig_hold, body_drop, body_give are tools and body_hold takes jump", all(has.values()) and jump_param, f"{has} hold jump={jump_param}")
    settle(tk); tool(tk, "cancel_script")
    admin("lab_set_time", day=True)  # earlier sections may leave night and zombies about: a hit that freezes the world would stall the holds
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    # the stage: air over stone, 36 deep, 130 wide
    set_tiles(box_tiles(SX - 6, SX + 124, f - 30, f, -1) + box_tiles(SX - 6, SX + 124, y0, y0 + 36, 1))
    admin("lab_clear_hostiles"); time.sleep(0.5)
    for it, n in (("Wood", 60), ("Molten Pickaxe", 1), ("Copper Pickaxe", 1)): admin("give", agent=aid, item=it, count=n)
    tpx(adm, SX + 4, f); time.sleep(1.0)
    b = body(tk); note(f"input stage: body at ({b['x']},{b['y']}) want ({SX + 4},{f}); stage x {SX - 6}..{SX + 124}, floor row {y0}")
    check("input: the body stands on the stage floor (status y is the centre tile, one above the feet row)", abs(b["x"] - (SX + 4)) <= 3 and b["y"] in (f - 1, f), f"({b['x']},{b['y']})")

    # ---------------- 1. wall climb: hold right (with and without jump) against a ledge
    LX = SX + 14
    for h in (2, 3, 5):
        set_tiles(box_tiles(LX, LX + 30, f - 8, f, -1) + box_tiles(LX, LX + 30, f - h + 1, f, 1))
        top = f - h - 1  # the status y of a body standing on the ledge (its centre tile: one above its feet row f - h)
        res = {}
        for jmp in (False, True):
            tpx(adm, SX + 4, f); time.sleep(0.6)
            r, smp, last = sample_hold(tk, "body_hold", direction="right", ticks=170, jump=jmp)
            b = body(tk); stl = stall_s(smp, top)
            res[jmp] = (b["x"], b["y"], round(stl, 2), last)
            note(f"input climb {h}-tile ledge, hold right {'WITH jump' if jmp else 'without jump'} 170 ticks: start ({SX + 4},{f}) end ({b['x']},{b['y']}) ledge top (status y when on it) {top}, wall at x={LX}, longest stop at one column below the top {stl:.2f} s; result: {last[:150]}")
        x_, y_, st_, last_ = res[True]
        if h == 3:
            check(f"input: a {h}-tile ledge is climbed in one hold with jump, without stopping at the wall", jump_param and y_ <= top and x_ >= LX + 1 and st_ < 0.8, f"end ({x_},{y_}) on-top status y {top} stall {st_}s {last_[:120]}")
        elif h == 2:
            check(f"input: a {h}-tile ledge is climbed in one hold with jump", jump_param and y_ <= top and x_ >= LX + 1, f"end ({x_},{y_}) on-top status y {top} stall {st_}s")
        else:
            note(f"input a {h}-tile ledge with jump: end ({x_},{y_}), top {top}: {'climbed' if y_ <= top else 'not climbed'}")
    set_tiles(box_tiles(LX, LX + 30, f - 8, f, -1))

    # ---------------- 2. Smart Cursor digging
    def reset_mass(x1, x2, hh, extra=None):
        set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 36, 1) + box_tiles(x1, x2, f - hh + 1, f, 1) + (extra or []))

    def stat(): return (adm_try("lab_input_stats") or {"smart_picks": 0, "path_picks": 0, "swings": 0, "mined": 0, "thrown": 0}) if has["body_dig_hold"] else {"smart_picks": 0, "path_picks": 0, "swings": 0, "mined": 0, "thrown": 0}
    # the old route, measured: dig_to a tile 10 right of the face, one call
    reset_mass(SX + 40, SX + 90, 10)
    tpx(adm, SX + 36, f); time.sleep(0.6)
    t_a = time.time(); r_old, last_old, b_old = act(tk, "body_dig_to", tile=[SX + 46, f], max_s=150)
    dt_old = time.time() - t_a
    note(f"input OLD dig_to ({SX + 46},{f}) from ({SX + 36},{f}): {dt_old:.1f} s real, one call, body now ({b_old['x']},{b_old['y']}); result: {last_old[:160]}")
    # Smart Cursor dig, right, 12 s
    reset_mass(SX + 40, SX + 90, 10)
    tpx(adm, SX + 36, f); time.sleep(0.6); st0 = stat(); n0 = bag_count(tk, "Stone Block")
    r, last, b = act(tk, "body_dig_hold", direction="right", seconds=12, max_s=40)
    st1 = stat(); n1 = bag_count(tk, "Stone Block")
    note(f"input dig_hold right 12 s: {last}")
    if has["body_dig_hold"]:
        reset_mass(SX + 40, SX + 90, 10); tpx(adm, SX + 36, f); time.sleep(0.6)
        note("input smart cursor probe with the cursor on the first stone block: " + json.dumps(adm_try("lab_smart_probe", agent=aid, x=SX + 40, y=f - 1)))
    note(f"input dig_hold stats: smart cursor picks {st1['smart_picks'] - st0['smart_picks']}, path picks {st1['path_picks'] - st0['path_picks']}, swings {st1['swings'] - st0['swings']}, mined {st1['mined'] - st0['mined']}; Stone Block in bag {n0} -> {n1}")
    m = _re.search(r"mined (\d+) block", last); mined = int(m.group(1)) if m else 0
    moved = _re.search(r"moved (\d+) tiles? right", last)
    check("input: dig_hold right tunnels into stone: blocks mined, the body moved into the gap, and the result says why it stopped", has["body_dig_hold"] and mined >= 8 and moved is not None and int(moved.group(1)) >= 3 and "Stopped: the time was up" in last, last[:300])
    check("input: the vanilla Smart Cursor lookup named the swing's block (picks counted), swings are real tool uses", st1["smart_picks"] - st0["smart_picks"] > 0 and st1["swings"] - st0["swings"] >= mined // 2 > 0, f"{st1} vs {st0}")
    check("input: the mined blocks dropped and the body picked them up (Stone Block in the bag rose by about the mined count)", mined > 0 and n1 - n0 >= max(1, mined - 3), f"{n0}->{n1} mined {mined}")
    # a block limit
    reset_mass(SX + 40, SX + 90, 10); tpx(adm, SX + 36, f); time.sleep(0.6)
    r, last, b = act(tk, "body_dig_hold", direction="right", seconds=40, tiles=3, max_s=60)
    note(f"input dig_hold tiles=3: {last}")
    check("input: dig_hold stops at its block limit", "limit of 3 blocks" in last and "mined 3 block" in last, last[:250])
    # lava ahead
    pocket = box_tiles(SX + 48, SX + 49, f - 2, f, -1)
    reset_mass(SX + 40, SX + 90, 10, pocket); adm_try("lab_liquid", tiles=[[x, y] for x in (SX + 48, SX + 49) for y in (f - 2, f - 1, f)], kind="lava")
    tpx(adm, SX + 36, f); time.sleep(0.6)
    r, last, b = act(tk, "body_dig_hold", direction="right", seconds=60, max_s=90)
    note(f"input dig_hold toward lava: {last}")
    check("input: dig_hold stops before lava and says where", "lava is ahead" in last, last[:260])
    check("input: the body did not walk into the lava pocket", b["x"] < SX + 48, f"body x {b['x']}, pocket {SX + 48}")
    # protected furniture: an anvil in the tunnel
    reset_mass(SX + 40, SX + 90, 10, box_tiles(SX + 45, SX + 46, f, f, -1)); placed = adm_try("lab_place", tiles=[[SX + 45, f, 16]]); tpx(adm, SX + 36, f); time.sleep(0.6)
    note(f"input anvil placed in the tunnel floor row: {placed} tile now {tiles_at([(SX + 45, f), (SX + 46, f)])}")
    r, last, b = act(tk, "body_dig_hold", direction="right", seconds=60, max_s=90)
    note(f"input dig_hold toward an anvil: {last}")
    check("input: dig_hold will not break furniture or the block it stands on (an Iron Anvil), and says so", ("Anvil" in last or "anvil" in last) and "stands on or against" in last, last[:300])
    # a block the pickaxe cannot break
    reset_mass(SX + 40, SX + 90, 10, box_tiles(SX + 44, SX + 44, f - 3, f, 226)); tpx(adm, SX + 36, f); time.sleep(0.6)
    r, last, b = act(tk, "body_dig_hold", direction="right", seconds=60, max_s=90)
    note(f"input dig_hold toward Lihzahrd Brick: {last}")
    check("input: dig_hold stops at a block the pickaxe cannot break and names the pick power", "pick power" in last or "cannot be mined" in last, last[:300])
    # down
    reset_mass(SX + 40, SX + 90, 0); tpx(adm, SX + 50, f); time.sleep(0.6)
    r, last, b = act(tk, "body_dig_hold", direction="down", seconds=8, max_s=40)
    note(f"input dig_hold down 8 s: {last} body ({b['x']},{b['y']})")
    check("input: dig_hold down digs a shaft and the body goes down it", b["y"] >= f + 3 and "mined" in last, f"({b['x']},{b['y']}) {last[:200]}")
    # diagonal stairs down
    reset_mass(SX + 40, SX + 90, 0); tpx(adm, SX + 50, f); time.sleep(0.6)
    r, last, b = act(tk, "body_dig_hold", direction="down_right", seconds=10, max_s=50)
    note(f"input dig_hold down_right 10 s: {last} body ({b['x']},{b['y']})")
    check("input: dig_hold down_right cuts stairs down and to the right", b["x"] >= SX + 50 + 3 and b["y"] >= f + 2, f"({b['x']},{b['y']}) {last[:200]}")
    # left: the mirror of right, from the east side of the mass
    reset_mass(SX + 40, SX + 90, 10); tpx(adm, SX + 94, f); time.sleep(0.6)
    r, last, b = act(tk, "body_dig_hold", direction="left", seconds=6, max_s=40)
    note(f"input dig_hold left 6 s: {last}")
    check("input: dig_hold left tunnels into the mass from the other side", "moved" in last and "tiles left" in last and "mined" in last and b["x"] < SX + 90, f"({b['x']},{b['y']}) {last[:220]}")
    # up: a ceiling of three rows over a one-row gap above the head
    reset_mass(SX + 40, SX + 90, 0, box_tiles(SX + 44, SX + 58, f - 8, f - 4, 1)); tpx(adm, SX + 50, f); time.sleep(0.6)
    r, last, b = act(tk, "body_dig_hold", direction="up", seconds=10, max_s=40)
    note(f"input dig_hold up 10 s under a 5-row ceiling: {last}")
    gone = sum(1 for t in tiles_at([(x, y) for x in range(SX + 46, SX + 57) for y in range(f - 8, f - 3)]) if t == -1)
    check("input: dig_hold up mines the blocks overhead that are in reach and says what is left", "mined" in last and gone >= 3 and "nothing is left to mine overhead" in last, f"{gone} of 55 ceiling blocks gone; {last[:220]}")
    # the queue step
    reset_mass(SX + 40, SX + 90, 10); tpx(adm, SX + 36, f); time.sleep(0.6)
    st0_ = tool(tk, "queue", steps=[{"action": "dig_hold", "direction": "right", "seconds": 4}, {"action": "dig_hold", "direction": "down", "seconds": 4}]); st = qwait(tk, 60)
    note(f"input queue dig_hold x2: start {json.dumps(st0_.get('result') or st0_.get('error'))[:160]} end {st.get('status')} last {st.get('last_step')}")
    check("input: dig_hold is a queue step (right then down) and the queue finishes", st.get("status") == "done", json.dumps(st)[:300])
    bad = tool(tk, "body_dig_hold", direction="sideways", seconds=3)
    check("input: a bad direction is refused with the valid ones", refused(bad) and "direction must be" in json.dumps(bad), json.dumps(bad)[:260])
    set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 36, 1))

    # ---------------- 3. drop and give
    tpx(adm, SX + 8, f); time.sleep(0.6)
    wood0 = bag_count(tk, "Wood")
    inv = tool(tk, "look", what="inventory")["result"]["bag"]
    slot = next((int(l.split(":")[0].replace("slot", "").strip()) for l in inv if l.split(": ", 1)[1].split(" x")[0] == "Wood"), None)
    note(f"input bag slot of Wood: {slot} ({[l for l in inv if 'Wood' in l][:2]})")
    if slot is None: check("input: the bag has Wood to drop", False, str(inv)[:300]); return
    r = tool(tk, "body_drop", bag_slot=slot, count=10)
    time.sleep(0.3)
    near = admin("lab_items_near", x=SX + 8, y=f, r=14, type=9)
    w1 = bag_count(tk, "Wood")
    note(f"input drop 10 Wood: {json.dumps(r.get('result') or r.get('error'))[:260]}; bag {wood0}->{w1}; items near {near}")
    own = [adm_try("lab_item_info", slot=i["slot"]) or {} for i in near]
    check("input: body_drop throws a real world item (stack 10) and takes it from the bag; as a throw in multiplayer nobody owns it yet and nobody but the thrower waits to take it (no grab delay, owner 255)", not refused(r) and w1 == wood0 - 10 and sum(i["stack"] for i in near) == 10 and all(i["grab_delay"] == 0 for i in near) and all(o.get("owner") == 255 for o in own), f"{near} {own} bag {wood0}->{w1}")
    time.sleep(4.0)
    near2 = admin("lab_items_near", x=SX + 8, y=f, r=14, type=9); w2 = bag_count(tk, "Wood")
    check("input: the dropper does not pick its own drop straight back up (4 s later it is still on the ground, bag unchanged)", sum(i["stack"] for i in near2) == 10 and w2 == wood0 - 10, f"{near2} bag {w2}")
    # the lock is 8 s from the throw: wait it out, then stand on the drop (the item lies 4 or 5 tiles away, at the edge of the body's grab range)
    time.sleep(5.5)
    me = body(tk); its = admin("lab_items_near", x=SX + 8, y=f, r=14, type=9)
    note(f"input drop after the lock: body at ({me['x']},{me['y']}), items {[(i['x'], i['y'], i['stack'], i['grab_delay']) for i in its]}, bag {bag_count(tk, 'Wood')}")
    if its and bag_count(tk, "Wood") < wood0: act(tk, "body_go_to", tile=[int(its[0]["x"]), f], max_s=30)
    t_r = time.time(); w3 = bag_count(tk, "Wood")
    while time.time() - t_r < 6 and w3 < wood0:
        time.sleep(0.4); w3 = bag_count(tk, "Wood")
    note(f"input own drop picked back up: bag {w3} (state tick {admin('state')['tick']})")
    check("input: the body's own pickup still works (it takes the drop back once the lock is over)", w3 == wood0, f"bag {w3} want {wood0}")
    # give to a squadmate
    sec = adm_try("lab_second_agent", id="r2", name="Pvt. Friend", x=SX + 44, y=f)
    if sec is None: check("input: a second real agent for the give checks", False, "lab_second_agent missing in this build"); return
    tk2 = sec["token"]; time.sleep(1.5)
    admin("lab_teleport", agent="r2", x=SX + 44, y=f); time.sleep(0.8)
    wood_a = bag_count(tk, "Wood"); wood_b = bag_count(tk2, "Wood")
    th0 = (adm_try("lab_input_stats") or {}).get("thrown", 0)
    r = tool(tk, "body_give", bag_slot=slot, to="r2", count=15)
    seen_item = 0; t0 = time.time(); last = ""
    while time.time() - t0 < 60:
        its = admin("lab_items_near", x=SX + 44, y=f, r=60, type=9); seen_item = max(seen_item, sum(i["stack"] for i in its))
        b = body(tk)
        if not b.get("busy"): last = b.get("last_result", ""); break
        time.sleep(0.1)
    time.sleep(0.5)
    wa, wb = bag_count(tk, "Wood"), bag_count(tk2, "Wood"); a1x = body(tk)["x"]
    note(f"input give 15 Wood to r2 from {SX + 8} (friend at {SX + 44}): {json.dumps(r.get('result') or r.get('error'))[:120]}; result: {last}; bag a {wood_a}->{wa}, friend {wood_b}->{wb}; most Wood on the ground at once {seen_item}; giver now at x {a1x}")
    if wb != wood_b + 15:
        try:
            near = admin("lab_items_near", x=SX + 44, y=f, r=4, type=9)
            note("input give debug (why the friend does not take each Wood stack near it): " + json.dumps([(it["slot"], it.get("stack"), admin("lab_pickup_why", agent="r2", item=it["slot"])) for it in near])[:1200])
            note("input give debug: friend status " + json.dumps(tool(sec["token"], "status").get("result", {}).get("body")))
        except Exception as e: note(f"give debug failed {e}")
    check("input: body_give walks up to the friend and throws the stack: the friend ends up with 15 more, the giver 15 fewer", not refused(r) and wa == wood_a - 15 and wb == wood_b + 15 and "gave" in last, f"{last[:200]} a {wood_a}->{wa} b {wood_b}->{wb}")
    th1 = (adm_try("lab_input_stats") or {}).get("thrown", 0)
    # the friend may catch it within a tick of the throw (nobody but the thrower waits), quicker than this poll: the server's own count of thrown world items says it went through the world
    check("input: the give was a real item in the world (no direct transfer: seen on the ground, or one world item thrown for it), and the giver walked up to the friend", (seen_item >= 15 or th1 == th0 + 1) and abs(a1x - (SX + 44)) <= 5, f"on ground {seen_item}, world items thrown {th0}->{th1}, giver x {a1x} friend x {SX + 44}")
    nobody = tool(tk, "body_give", bag_slot=slot, to="nobody", count=1)
    check("input: body_give to someone who does not exist is refused with a reason", refused(nobody) and "no squadmate" in json.dumps(nobody), json.dumps(nobody)[:260])
    tool(tk, "queue", steps=[{"action": "give", "bag_slot": slot, "to": "r2", "count": 5}, {"action": "drop", "bag_slot": slot, "count": 1}]); st = qwait(tk, 60)
    check("input: give and drop are queue steps", st.get("status") == "done", json.dumps(st)[:300])
    try: give_scenes(tk, tk2, adm, SX, f, y0, slot)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("input give scenes completed", False, f"{type(e).__name__}: {e}")
    if has["body_dig_hold"]: note(f"input stats at the end: {admin('lab_input_stats')}")


def give_scenes(tk, tk2, adm, SX, f, y0, slot):
    """Giving between agents and to a human the way players hand items to each other, in the scenes a real game has: a friend walking past, a friend on a ledge, a human standing near the pair,
    a human as the receiver (items fresh from the admin, and items picked up in a world with a human in it, which the server had reserved for that human), and a plain drop in front of a friend.
    The human is the stand-in in slot 8; with lab_sim_client on, its client takes what a real client would: an item the server told it it owns (ItemOwner) that is within its grab range."""
    aid = adm["id"]; HUMAN = 8
    def wood(t): return bag_count(t, "Wood")
    def wslot():
        inv = tool(tk, "look", what="inventory")["result"]["bag"]
        return next((int(l.split(":")[0].replace("slot", "").strip()) for l in inv if l.split(": ", 1)[1].split(" x")[0] == "Wood"), slot)
    def give(to, n=5, max_s=40):
        r = tool(tk, "body_give", bag_slot=wslot(), to=to, count=n); t0 = time.time(); last = ""; seen = []
        while time.time() - t0 < max_s:
            for it in admin("lab_items_near", x=SX + 70, y=f, r=60, type=9):
                if it["slot"] not in seen: seen.append(it["slot"])
            b = body(tk)
            if not b.get("busy"): last = b.get("last_result", ""); break
            time.sleep(0.15)
        return r, last, [admin("lab_item_info", slot=s) for s in seen[-2:]]
    def calm():
        admin("lab_clear_hostiles"); admin("lab_heal"); tool(tk, "cancel_action"); tool(tk2, "cancel_action"); drain(tk, tk2)
    set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 6, 1))
    admin("give", agent=aid, item="Wood", count=200)
    # ---- 1. a friend walking past: it walks toward the giver, the stack is thrown as it comes
    calm(); admin("lab_teleport", agent=aid, x=SX + 60, y=f); admin("lab_teleport", agent="r2", x=SX + 76, y=f); time.sleep(0.8)
    w0 = wood(tk2); tool(tk2, "body_hold", direction="left", ticks=200)
    r, last, items = give("r2"); time.sleep(1.5); tool(tk2, "cancel_action"); time.sleep(0.5); w1 = wood(tk2)
    note(f"give scene 1 (friend walking past): {last[:220]} | friend Wood {w0}->{w1} | items {items}")
    check("give 1: a friend walking past the giver picks the thrown stack up on the way, as a player running past a thrown item does", "gave" in last and w1 == w0 + 5, f"{last[:200]} friend {w0}->{w1}")
    # ---- 2. a friend standing on a ledge two tiles up
    calm(); set_tiles(box_tiles(SX + 82, SX + 92, f - 1, f, 1))
    admin("lab_teleport", agent=aid, x=SX + 70, y=f); admin("lab_teleport", agent="r2", x=SX + 85, y=f - 2); time.sleep(1.0)
    w0 = wood(tk2); r, last, items = give("r2"); time.sleep(0.5); w1 = wood(tk2)
    note(f"give scene 2 (friend on a 2-tile ledge): {last[:220]} | friend Wood {w0}->{w1} | giver at {body(tk)['x']},{body(tk)['y']} | items {items}")
    check("give 2: a friend standing on a ledge two tiles up gets the stack", "gave" in last and w1 == w0 + 5, f"{last[:200]} friend {w0}->{w1}")
    set_tiles(box_tiles(SX + 82, SX + 92, f - 1, f, -1))
    # ---- 3. a human stands near the pair (the server reserves world items for the nearest player): the friend still gets it
    calm(); admin("lab_fake_human", slot=HUMAN, name="Eve", on=True); admin("lab_human_set", slot=HUMAN, x=SX + 46, y=f - 1)
    admin("lab_sim_client", slot=HUMAN, on=True)
    admin("lab_teleport", agent=aid, x=SX + 52, y=f); admin("lab_teleport", agent="r2", x=SX + 58, y=f); time.sleep(1.0)
    w0 = wood(tk2); r, last, items = give("r2"); time.sleep(0.5); w1 = wood(tk2); ev = admin("lab_sim_client", slot=HUMAN, on=True, reset=False)
    note(f"give scene 3 (friend, a human 12 tiles away): {last[:220]} | friend Wood {w0}->{w1} | the human's client took {ev['taken']} | items {items}")
    check("give 3: with a human standing near the pair, the friend gets the stack (not the human)", "gave" in last and w1 == w0 + 5 and not ev["taken"], f"{last[:200]} friend {w0}->{w1} human {ev['taken']}")
    # ---- 4. to the human: items fresh from the admin
    calm(); admin("lab_sim_client", slot=HUMAN, on=True)
    admin("lab_human_set", slot=HUMAN, x=SX + 66, y=f - 1); admin("lab_teleport", agent=aid, x=SX + 54, y=f); time.sleep(0.8)
    r, last, items = give("Eve"); time.sleep(0.5); ev = admin("lab_sim_client", slot=HUMAN, on=True, reset=False)
    note(f"give scene 4 (to the human, fresh items): {last[:220]} | the human's client took {ev['taken']} | items {items}")
    check("give 4: body_give to a human: the server hands the stack to the human's client (ItemOwner) and the client's pickup is reported as given", "gave" in last and ev["taken"].get("Wood") == 5, f"{last[:200]} human {ev['taken']} items {items}")
    # ---- 5. to the human: items the agent had picked up while the server reserved them for that human
    calm(); admin("lab_sim_client", slot=HUMAN, on=True); admin("lab_bag_owner", agent=aid, owner=HUMAN)
    admin("lab_teleport", agent=aid, x=SX + 54, y=f); time.sleep(0.8)
    r, last, items = give("Eve"); time.sleep(0.5); ev = admin("lab_sim_client", slot=HUMAN, on=True, reset=False)
    note(f"give scene 5 (to the human, bag items reserved for that human): {last[:220]} | the human's client took {ev['taken']} | items {items}")
    import re as _re5
    m5 = _re5.search(r"picked up ([0-9.]+) s later", last); t5 = float(m5.group(1)) if m5 else 99.0
    check("give 5: items in the bag that the server had reserved for the human are handed to the human's client at once (within 2 s of the throw, not after the server's 5 s reservation)", "gave" in last and ev["taken"].get("Wood") == 5 and t5 <= 2.0, f"{last[:200]} human {ev['taken']} after {t5} s items {items}")
    admin("lab_bag_owner", agent=aid, owner=255)
    # ---- 7. to the human, with a squadmate standing just past her: the stack is hers, the squadmate does not catch it on the way
    calm(); admin("lab_sim_client", slot=HUMAN, on=True)
    admin("lab_human_set", slot=HUMAN, x=SX + 66, y=f - 1); admin("lab_teleport", agent="r2", x=SX + 68, y=f); admin("lab_teleport", agent=aid, x=SX + 56, y=f); time.sleep(0.8)
    w0 = wood(tk2); r, last, items = give("Eve"); time.sleep(0.5); ev = admin("lab_sim_client", slot=HUMAN, on=True, reset=False); w1 = wood(tk2)
    note(f"give scene 7 (to the human, a squadmate 2 tiles past her): {last[:220]} | the human's client took {ev['taken']} | squadmate Wood {w0}->{w1}")
    check("give 7: a stack handed to the human is hers: a squadmate standing beside her does not catch it first", "gave Eve" in last and ev["taken"].get("Wood") == 5 and w1 == w0, f"{last[:200]} human {ev['taken']} squadmate {w0}->{w1}")
    admin("lab_sim_client", slot=HUMAN, on=False); admin("lab_fake_human", slot=HUMAN, on=False)
    # ---- 8. to a squadmate, with a third agent standing just past it
    third = adm_try("lab_second_agent", id="r3", name="Pvt. Third", x=SX + 66, y=f)
    if third:
        tk3 = third["token"]; time.sleep(1.0)
        calm(); admin("lab_teleport", agent="r3", x=SX + 66, y=f); admin("lab_teleport", agent="r2", x=SX + 64, y=f); admin("lab_teleport", agent=aid, x=SX + 52, y=f); time.sleep(0.8)
        w0, t0w = wood(tk2), wood(tk3); r, last, items = give("r2"); time.sleep(0.5); w1, t1w = wood(tk2), wood(tk3)
        note(f"give scene 8 (to a squadmate, a third agent 2 tiles past it): {last[:220]} | receiver Wood {w0}->{w1} | third {t0w}->{t1w}")
        check("give 8: a stack handed to a squadmate is theirs: a third agent standing beside them does not catch it first", "gave Pvt. Friend" in last and w1 == w0 + 5 and t1w == t0w, f"{last[:200]} receiver {w0}->{w1} third {t0w}->{t1w}")
        admin("lab_teleport", agent="r3", x=SX + 120, y=f)
    # ---- 6. a plain drop in front of a friend two tiles away
    calm(); admin("lab_teleport", agent=aid, x=SX + 60, y=f); admin("lab_teleport", agent="r2", x=SX + 62, y=f); time.sleep(0.8)
    tool(tk, "body_face", tile=[SX + 70, f - 1]); time.sleep(0.3)
    w0 = wood(tk2); rd = tool(tk, "body_drop", bag_slot=wslot(), count=5); time.sleep(4.0); w1 = wood(tk2)
    its = admin("lab_items_near", x=SX + 62, y=f, r=14, type=9)
    note(f"give scene 6 (drop toward a friend 2 tiles away): {json.dumps(rd.get('result'))[:160]} | friend Wood after 4 s {w0}->{w1} | on the ground {[(i['x'], i['y'], i['stack']) for i in its]}")
    check("give 6: a stack dropped toward a friend two tiles away is picked up by the friend as it flies past (no walking needed)", w1 == w0 + 5, f"friend {w0}->{w1} ground {its}")
    if w1 < w0 + 5 and its:
        act(tk2, "body_go_to", tile=[int(its[0]["x"]), f], max_s=30); time.sleep(1.0); w2 = wood(tk2)
        note(f"give scene 6: the friend walked onto it: Wood {w1}->{w2}")
    calm()


# ====================================================================================================== the companion checks: finds, people, emotes, check-in, quick chat, the prompt, loot detours
def await_kind(tok, kinds, secs=6.0, scan=True):
    """Events (all kinds) seen within secs, until one of `kinds` shows up; returns (matching events, all events)."""
    kinds = [kinds] if isinstance(kinds, str) else list(kinds)
    allev, hit = [], []; t = time.time()
    while time.time() - t < secs:
        if scan:
            try: admin("lab_scan_now")
            except Exception: pass
        for e in events(tok, 0.6):
            allev.append(e)
            if e["kind"] in kinds: hit.append(e)
        if hit: break
    return hit, allev


def quiet_kind(tok, kind, secs=3.0, scan=True):
    """True when no event of this kind arrives within secs."""
    hit, allev = await_kind(tok, kind, secs, scan)
    return not hit, allev


def adm_try2(cmd, **kw):
    try: return admin(cmd, **kw)
    except Exception as e: return {"_error": str(e)[:200]}


def prompt_run(env_extra=None, args=(), tokens=None, timeout=60):
    """Runs run_agent.sh with a stub claude that prints its arguments: returns stdout (the prompts a session would get)."""
    import subprocess
    toks = tokens
    if toks is None:
        for root, _, files in os.walk(os.path.join(A.out, "out")):
            if "tokens.json" in files: toks = os.path.join(root, "tokens.json")
    stub = os.path.join(A.out, "stub"); os.makedirs(stub, exist_ok=True)
    open(os.path.join(stub, "claude"), "w").write('#!/bin/sh\nprintf "%s\\n" "$@"\n'); os.chmod(os.path.join(stub, "claude"), 0o755)
    env = dict(os.environ, PATH=stub + os.pathsep + os.environ["PATH"], TMPDIR=A.out, **(env_extra or {}))
    ids = None
    try: ids = json.load(open(toks))["agents"][0]["id"]
    except Exception: ids = "a1"
    r = subprocess.run(["bash", os.environ.get("AL_RUN_AGENT") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "run_agent.sh"), toks, ids, *args], capture_output=True, text=True, env=env, timeout=timeout)
    return r.stdout + r.stderr


class section:
    """A block of checks that fails as one check when it throws (a build without the feature has no lab command for it), so the other blocks still run."""
    def __init__(self, name): self.name = name
    def __enter__(self): return self
    def __exit__(self, et, ev, tb):
        if ev is not None:
            check(f"companion {self.name}: the checks ran to the end", False, f"{et.__name__}: {str(ev)[:160]}"); return True
        return False


def companion(toks, setup):
    """What the designer's hour beside Ada showed was missing: the finds that wake an agent, the people in the world, emotes, the check-in, quick chat lines and the prompt that says what the game is for."""
    cx, fy = setup["cx"], setup["floor_y"]
    a1, a2, a3, a4, a5 = (toks[f"a{i}"] for i in range(1, 6))
    for t in toks.values(): events(t, 0.1)
    admin("lab_heal")
    # earlier checks moved the stub bodies (mine_until, explore, chat walks): put the four that matter back where the scene started them, then let the scan see the room
    for tk_, x_ in ((a1, cx), (a2, cx - 24), (a3, cx - 18), (a4, cx - 12)):
        tool(tk_, "cancel_script"); tool(tk_, "cancel_action"); tool(tk_, "body_go_to", tile=[x_, fy - 1])
    time.sleep(6.0)
    for tk_ in (a1, a2, a3, a4): wait_idle(tk_, 20)
    for t in toks.values(): events(t, 0.1)
    team = adm_try2("lab_team", x=cx + 6, y=fy - 1)
    note(f"companion scene: cx {cx} floor {fy}; team probe at the chest spot {team}")
    check("companion: the lab cavern is not near the squad's home (so finds there are not team ground)", team.get("team_zone") is False, str(team))

    # ---- 1. the prompt: what the game is for, notes in three parts, the wiki tools (the first prompt and the continuation prompt)
    with section("1. the prompt"):
        out1 = prompt_run({"WIKI": "1"})
        want = ["exploring and finding loot", "loose direction beats a fixed plan", "detour for anything interesting", "Death is cheap", "companion, not only a commander", "React out loud in your own voice", "start a conversation when something happens, without spamming", "Talk in chat like a player in a game", "do not announce your plan, coordinates or each step unless someone asks", "keep coordinates for when someone needs to find you",
                "lessons with their context", "people and world", "short loose wish list", "never chains of next steps", "wiki tools", "are there to look things up"]
        miss = [w for w in want if w not in out1]
        check("companion 1: the first prompt says the game is about exploring and loot, loose direction, detours, cheap death, the human as a companion, reacting out loud, the three kinds of notes and the wiki tools", not miss, "missing " + str(miss) + " | " + out1[-300:].replace("\n", " "))
        check("companion 1: the old task-shaped notes line is gone from the prompt", "Notes are for lessons with their context" not in out1, out1[-200:].replace("\n", " "))
        out2 = prompt_run({"SUPERVISE": "1", "WALL_S": "16", "RELAUNCH_WAIT": "2", "WIKI": "1"}, timeout=90)
        cont = out2.split("You are continuing as")[-1] if "You are continuing as" in out2 else ""
        miss2 = [w for w in want if w not in cont]
        check("companion 1: the continuation prompt carries the same text", bool(cont) and not miss2, "missing " + str(miss2) + " | " + (cont or out2)[-300:].replace("\n", " "))
        check("companion 1: neither prompt tells the agent how much time is left", all(w not in (out1 + out2) for w in ("minutes left", "wall clock", "time is up")), (out2 or "")[-200:].replace("\n", " "))
        out3 = prompt_run({}, ())
        check("companion 1: without WIKI=1 the prompt does not mention wiki tools", "wiki" not in out3, out3[-200:].replace("\n", " "))
        gl = [l for l in out1.split("\n") if "This game is about" in l]
        note("companion 1: the first prompt: " + (gl[0][:1700] if gl else out1[-600:]))

    # ---- 2. the finds
    with section("2. the finds"):
        drain(a1, a2, a3, a4)
        ch = admin("lab_chest_make", x=cx + 6, y=fy - 1, item=73, count=3)
        hit, allev = await_kind(a1, "chest_found", 8)
        check("companion 2: a chest that comes into view wakes the agent (chest_found)", bool(hit), f"{[e['text'] for e in allev]}")
        admin("lab_raw_tiles", tiles=[[cx + 9, fy - 4, 12]])
        hit, allev = await_kind(a1, "crystal_found", 8)
        check("companion 2: a Life Crystal in view wakes the agent (crystal_found)", bool(hit) and "Life Crystal" in hit[0]["text"], f"{[e['text'] for e in allev]}")
        admin("lab_raw_tiles", tiles=[[cx - 9, fy - 4, 105]])
        hit, allev = await_kind(a1, "statue_found", 8)
        check("companion 2: a statue in view wakes the agent (statue_found)", bool(hit) and "Statue" in hit[0]["text"], f"{[e['text'] for e in allev]}")
        drain(a1)
        admin("lab_raw_tiles", tiles=[[cx + 10, fy - 6, 8], [cx + 11, fy - 6, 8], [cx + 12, fy - 7, 64], [cx + 13, fy - 8, 7]])   # gold, gold, a ruby, copper
        hit, allev = await_kind(a1, "ore_found", 8)
        txt = hit[0]["text"] if hit else ""
        check("companion 2: gold ore and a ruby in view wake the agent (ore_found) and copper is not named", bool(hit) and "Gold Ore" in txt and "Ruby" in txt and "Copper" not in txt, f"{txt} | {[e['text'] for e in allev]}")
        q, allev2 = quiet_kind(a1, "ore_found", 3.5)
        check("companion 2: the same ore staying in view does not wake the agent again", q, f"{[e['text'] for e in allev2]}")
        drain(a2)
        admin("lab_set_walls", x0=cx - 34, x1=cx - 26, y0=fy - 12, y1=fy - 5, wall=4)
        hit, allev = await_kind(a2, "house_found", 10)
        check("companion 2: a house's worth of house wall in view wakes the agent (house_found)", bool(hit), f"{[e['text'] for e in allev]}")
        drain(a3)
        adm_try2("lab_raw_tiles", tiles=[[x, y, 70] for x in range(cx - 20, cx - 8) for y in range(fy - 12, fy - 2)])   # 120 tiles of mushroom grass
        hit, allev = await_kind(a3, "place_found", 10)
        check("companion 2: a glowing mushroom patch in view wakes the agent (place_found)", bool(hit) and any("Glowing Mushroom" in e["text"] for e in hit), f"{[e['text'] for e in allev]}")

        # team ground is not a find: a chest near the squad's home and the spawn
        homes = admin("lab_team", x=cx, y=fy)["homes"]; spawn0 = homes[0]
        admin("lab_set_spawn", x=cx - 24, y=fy - 2)
        tm = admin("lab_team", x=cx - 24, y=fy - 1)
        drain(a1, a2, a3)
        admin("lab_chest_make", x=cx - 26, y=fy - 1, item=73, count=2)
        q, allev = quiet_kind(a2, "chest_found", 5)
        admin("lab_set_spawn", x=spawn0[0], y=spawn0[1])
        check("companion 2: a chest beside the squad's home (the spawn) is a team chest and wakes nobody", tm["team_chest"] is True and q, f"{tm} {[e['text'] for e in allev]}")

    # ---- 2b. wake_rules: the group names, and a restricted agent
    with section("2b. wake_rules"):
        r = tool(a1, "wake_rules", kinds=["interesting", "hit"])["result"]
        wo = r.get("wake_on", [])
        check("companion 2: wake_rules takes the group name interesting (expands to the find kinds) and lists them", all(k in wo for k in ("chest_found", "crystal_found", "statue_found", "house_found", "ore_found", "place_found", "ally_found", "hit")) and "interesting" in r and "people" in r, f"{wo} {list(r.keys())}")
        tool(a1, "wake_rules", kinds=[])
        dflt = tool(a1, "wake_rules")["result"]
        check("companion 2: by default every kind wakes the agent (the finds and the people included)", dflt.get("wake_on") == "all", str(dflt.get("wake_on")))
        hp = admin("state"); pk = hp.get("pause_on") if isinstance(hp, dict) else None
        note(f"companion 2: freeze-frame kinds in this lab {pk}; the finds do not freeze the world (a human plays in real time)")

    # ---- 2c. an ally's notable pickup
    with section("2c. an ally's notable pickup"):
        drain(a1, a2, a3)
        time.sleep(1.0)
        admin("lab_give", agent="a2", item=273, count=1)   # Night's Edge (orange)
        hit, allev = await_kind(a1, "ally_found", 6, scan=False)
        check("companion 2: a squadmate picking up a rare item wakes the others (ally_found)", bool(hit) and "Night's Edge" in hit[0]["text"] and "Pvt. Agent2" in hit[0]["text"], f"{[e['text'] for e in allev]}")

    # ---- 3. people: a human in the world
    with section("3. people"):
        drain(a1, a2, a3)
        admin("lab_fake_human", slot=9, name="Eve", on=True)
        surf = admin("lab_layer", agent="a1")["surface"]
        hs = admin("lab_human_set", slot=9, x=cx + 110, y=fy - 3, life=100, life_max=100, zones=["jungle"], item=3509)
        note(f"companion 3: the stand-in human {hs}")
        hit, allev = await_kind(a1, "human_joined", 6, scan=False)
        check("companion 3: a human joining wakes the agent (human_joined)", bool(hit) and "Eve" in hit[0]["text"], f"{[e['text'] for e in allev]}")
        time.sleep(0.5)
        st = tool(a1, "status")["result"]; people = [l.strip() for l in st["text"].split("\n") if "(human player, not you)" in l]
        note(f"companion 3: status People lines {people}")
        check("companion 3: status has a People line for the human: where (tiles east, up or down), the biome, HP, alive, what they hold",
              len(people) == 1 and people[0].startswith("Eve (human player, not you): is 11") and "tiles east" in people[0] and "Jungle" in people[0] and "Their HP 100/100" in people[0] and "alive" in people[0] and "holding Copper Pickaxe" in people[0], str(people))
        check("companion 3: the structured status carries the people too", isinstance(st.get("people"), list) and st["people"] and st["people"][0]["name"] == "Eve" and st["people"][0]["their_hp"] == 100 and st["people"][0]["not_you"] is True and st["people"][0]["dead"] is False, str(st.get("people")))
        drain(a1)
        admin("lab_human_set", slot=9, x=cx + 22, y=fy - 3)
        hit, allev = await_kind(a1, "human_near", 6, scan=False)
        check("companion 3: a human coming within 30 tiles wakes the agent (human_near)", bool(hit) and "Eve" in hit[0]["text"], f"{[e['text'] for e in allev]}")
        admin("lab_human_set", slot=9, x=cx + 70, y=fy - 3)
        hit, allev = await_kind(a1, "human_away", 6, scan=False)
        check("companion 3: a human going away wakes the agent (human_away)", bool(hit) and "Eve" in hit[0]["text"], f"{[e['text'] for e in allev]}")
        drain(a1)
        admin("lab_human_set", slot=9, x=cx + 41, y=fy - 3, life=20)
        hit, allev = await_kind(a1, "human_hurt", 6, scan=False)
        check("companion 3: a human below 25% HP nearby wakes the agent (human_hurt)", bool(hit) and "badly hurt" in hit[0]["text"] and "20/100" in hit[0]["text"], f"{[e['text'] for e in allev]}")
        drain(a1)
        admin("lab_human_set", slot=9, dead=True)
        hit, allev = await_kind(a1, "human_died", 6, scan=False)
        st = tool(a1, "status")["result"]; dl = [l.strip() for l in st["text"].split("\n") if "(human player, not you)" in l]
        check("companion 3: a human dying nearby wakes the agent (human_died) and status says dead", bool(hit) and "died" in hit[0]["text"] and len(dl) == 1 and "dead" in dl[0], f"{[e['text'] for e in allev]} {dl}")
        admin("lab_human_set", slot=9, dead=False, life=100)
        drain(a1, a2)
        # a death far away reaches every agent too (a player reads every death line in chat), with the cause and where
        wmax = admin("lab_move_info")["max_x"]; fx = cx + 600 if cx + 600 < wmax - 80 else cx - 600; ew = "east" if fx > cx else "west"
        admin("lab_human_set", slot=9, x=fx, y=fy - 3, life=100)
        time.sleep(0.5); drain(a1, a2)
        kr = admin("lab_human_set", slot=9, kill="fall")
        hit, allev = await_kind(a1, "human_died", 8, scan=False)
        hit2, allev2 = await_kind(a2, "human_died", 8, scan=False)
        d1 = (hit[0].get("data") or hit[0].get("info") or {}) if hit else {}
        note(f"companion 3: far death {kr}: a1 {[(e['kind'], e['text']) for e in allev]} a2 {[e['text'] for e in allev2]}")
        check("companion 3: a human dying 600 tiles away wakes the agent (human_died) with the game's own cause and the distance and direction", bool(hit) and "Eve" in hit[0]["text"] and f"tiles {ew}" in hit[0]["text"] and "Eve died" not in hit[0]["text"], f"{[e['text'] for e in allev]}")
        check("companion 3: every agent gets the far death, not only the nearest", bool(hit2) and f"tiles {ew}" in hit2[0]["text"], f"{[e['text'] for e in allev2]}")
        cause = ((hit[0].get("data") or {}).get("cause") if hit else None) or ""
        chat = json.dumps(tool(a1, "read_chat", last=40).get("result", ""))
        check("companion 3: read_chat shows the game's own death line, the cause the event carries", len(cause) > 4 and cause.rstrip(".") in chat, f"cause {cause!r} chat {chat[-300:]}")
        # an agent body dying is told to the other agents too
        drain(a1, a2, a3)
        admin("lab_kill", agent="a2")
        hit3, allev3 = await_kind(a1, "squad_died", 8, scan=False)
        check("companion 3: a squadmate dying wakes the other agents (squad_died) with the cause", bool(hit3) and "died" in hit3[0]["text"] and "Pvt." in hit3[0]["text"], f"{[e['text'] for e in allev3]}")
        admin("lab_fast_respawn", agent="a2", ticks=30); time.sleep(1.0)
        admin("lab_human_set", slot=9, dead=False, life=100, x=cx + 40, y=fy - 3)
        drain(a1)
        # the human walks to the surface, then goes underground into a cave and a new biome
        admin("lab_human_set", slot=9, x=cx + 40, y=surf - 30, zones=["snow"]); time.sleep(3.0); drain(a1)
        admin("lab_human_set", slot=9, x=cx + 40, y=surf + 40, zones=["snow"])
        hit, allev = await_kind(a1, "human_biome", 8, scan=False)
        check("companion 3: a human going underground from the surface wakes the agent (human_biome: into a cave)", bool(hit) and "underground" in hit[0]["text"], f"{[e['text'] for e in allev]}")
        admin("lab_human_set", slot=9, x=cx + 40, y=surf + 40, zones=["jungle"])
        hit, allev = await_kind(a1, "human_biome", 8, scan=False)
        check("companion 3: a human entering a new biome wakes the agent (human_biome: Jungle)", bool(hit) and "Jungle" in hit[0]["text"], f"{[e['text'] for e in allev]}")
        drain(a1)
        pg = admin("lab_human_ping", slot=9, x=cx + 55, y=fy - 6)
        hit, allev = await_kind(a1, "human_ping", 6, scan=False)
        check("companion 3: a map ping from a human reaches the agent (human_ping) through the game's own ping handler", bool(hit) and f"({cx + 55}," in hit[0]["text"], f"{pg} {[e['text'] for e in allev]}")
        em = admin("lab_human_emote", slot=9, name="laugh")
        hit, allev = await_kind(a1, "human_emote", 6, scan=False)
        check("companion 3: a human's emote bubble reaches the agent (human_emote)", bool(hit) and "laugh" in hit[0]["text"].lower(), f"{em} {[e['text'] for e in allev]}")
        drain(a1)
        admin("lab_human_item", slot=9, item=273, at=7)
        hit, allev = await_kind(a1, "ally_found", 6, scan=False)
        check("companion 3: a human picking up a rare item wakes the agent (ally_found)", bool(hit) and "Eve" in hit[0]["text"] and "Night's Edge" in hit[0]["text"], f"{[e['text'] for e in allev]}")

        # follow and join (scripts)
        admin("lab_human_set", slot=9, x=cx + 50, y=fy - 3, zones=["jungle"], life=100)
        tool(a1, "cancel_script"); drain(a1)
        r = tool(a1, "run_script", name="follow", args={"who": "Eve", "distance": 8})
        time.sleep(8.0)
        s1 = tool(a1, "status")["result"]; px = s1["body"]["x"]
        check("companion 3: follow walks the agent up to the human and keeps it beside them", r.get("ok") is True and abs(px - (cx + 50)) <= 12 and (s1.get("script") or {}).get("name") == "follow", f"{r.get('result') or r} agent x {px} human x {cx + 50} script {(s1.get('script') or {}).get('status')}")
        admin("lab_human_set", slot=9, x=cx - 25, y=fy - 3); time.sleep(8.0)
        s2 = tool(a1, "status")["result"]; px2 = s2["body"]["x"]
        check("companion 3: follow keeps up when the human walks away", abs(px2 - (cx - 25)) <= 12, f"agent x {px2} human x {cx - 25}")
        admin("lab_fake_human", slot=9, on=False)
        hit, allev = await_kind(a1, ["script_done", "script_stuck"], 10, scan=False)   # (human_left arrives just before the script ends: waiting on it cut the wait short)
        kinds_seen = [e["kind"] for e in allev]
        check("companion 3: follow ends when the human leaves the world (script_done 'left the world') and the agent hears human_left", any(e["kind"] == "script_done" and "left the world" in e["text"] for e in allev) or ("human_left" in kinds_seen and any(e["kind"] == "script_done" for e in allev)), f"{[(e['kind'], e['text'][:70]) for e in allev]}")
        bad = tool(a1, "run_script", name="follow", args={"who": "Nobody"})
        check("companion 3: follow with nobody in the world is refused in plain words", bad.get("ok") is False and "no human" in json.dumps(bad), json.dumps(bad)[:200])
        admin("lab_fake_human", slot=9, name="Eve", on=True); time.sleep(1.5); admin("lab_human_set", slot=9, x=cx + 30, y=fy - 3, life=100)
        tool(a1, "cancel_script"); drain(a1)
        r = tool(a1, "run_script", name="join", args={"who": "Eve", "leash": 30}); time.sleep(8.0)
        s3 = tool(a1, "status")["result"]; sc = s3.get("script") or {}
        check("companion 3: join takes the agent to the human and explores alongside (running, near them)", r.get("ok") is True and sc.get("name") == "join" and abs(s3["body"]["x"] - (cx + 30)) <= 35, f"{r.get('result') or r} agent x {s3['body']['x']} human x {cx + 30} {json.dumps(sc)[:240]}")
        tool(a1, "cancel_script"); admin("lab_fake_human", slot=9, on=False); drain(a1)

    # ---- 4. emotes
    with section("4. emotes"):
        em = tool(a1, "emote", name="happy")
        bub = admin("lab_bubbles")
        ags = admin("lab_agent_info", agent="a1")
        mine = [b for b in bub if b["anchor"].startswith("npc")]
        check("companion 4: the emote tool shows a vanilla emote bubble over the agent's levy", em.get("ok") is True and em["result"].get("shown") is True and len(mine) >= 1, f"{em} bubbles {bub}")
        names = admin("lab_emotes")["names"]
        need = ["happy", "laugh", "sad", "angry", "surprised", "!", "heart", "skull"]
        check("companion 4: the emote names include happy, laugh, sad, angry, surprised, !, heart and skull", all(n in names for n in need), f"missing {[n for n in need if n not in names]}; names {names[:60]}")
        for nm in ("laugh", "!", "heart", "skull", "angry"):
            r = tool(a2, "emote", name=nm)
            if not r.get("ok"): check(f"companion 4: emote '{nm}' works", False, json.dumps(r)[:200])
        bad = tool(a1, "emote", name="no_such_emote_zzz")
        check("companion 4: an unknown emote name is refused with the list of names", bad.get("ok") is False and "happy" in json.dumps(bad), json.dumps(bad)[:240])
        note(f"companion 4: emote names {names}")

    # ---- 5. the check-in
    with section("5. the check-in"):
        drain(a1, a2); tool(a2, "wake_rules", kinds=["hit"])
        admin("lab_checkin", min=0.05)
        t0 = time.time(); got = []
        while time.time() - t0 < 25 and not got:
            got = [e for e in events_rules(a2, 3.0) if e["kind"] == "check_in"]
        dt = time.time() - t0
        tool(a2, "wake_rules", kinds=[])
        check("companion 5: every N minutes the agent gets a check_in event that asks what it wants to do next, why, and what bugs it (it wakes even an agent that narrowed its wake kinds)", bool(got) and "What do you want to do next, and why?" in got[0]["text"] and "bugging you" in got[0]["text"], f"{dt:.1f}s {[e['text'][:90] for e in got]}")
        fb = tool(a2, "feedback", text="Next I want to follow Eve into the cave, because that is where the fun is. The queue refused a step with no reason.", kind="answer")
        tool(a2, "feedback", text="body_dig_hold does not say how many tiles it moved", kind="bug")
        ff = admin("lab_feedback_file", agent="a2")
        import re as _re
        check("companion 5: the feedback tool writes the answer to <run folder>/feedback/<id>.txt with time stamps", fb.get("ok") is True and ff["exists"] and "follow Eve into the cave" in ff["text"] and bool(_re.search(r"\[\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\] \[play [\d.]+ min, tick \d+", ff["text"])) and "check-in 1 asked" in ff["text"] and "] bug:" in ff["text"], f"{fb} {ff['path']} {ff['text'][:400]}")
        admin("lab_checkin", min=0)
        emp = tool(a2, "feedback", text="  ")
        check("companion 5: an empty feedback is refused in plain words", emp.get("ok") is False and "write what" in json.dumps(emp), json.dumps(emp)[:200])
        ev0 = events(a2, 0.2); time.sleep(0.5)
        admin("lab_checkin", min=0)
        check("companion 5: with the interval at 0 the check-in is off", not [e for e in events(a2, 4.0) if e["kind"] == "check_in"], "")

    # ---- 6. quick chat (the client's keybinds: the lines; the keyboard itself needs a game window)
    with section("6. quick chat (the client's keybinds"):
        qc = admin("lab_quickchat")["lines"]
        wantq = ["Come here", "Follow me", "Look at this", "Help!", "Nice!", "Go explore", "Regroup at base"]
        check("companion 6: the quick chat lines are Come here, Follow me, Look at this, Help!, Nice!, Go explore, Regroup at base", [q["line"] for q in qc] == wantq, str(qc))
        src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Levy", "Common", "Agents", "Link", "AgentQuickChat.cs"), errors="replace").read() if os.path.exists(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Levy", "Common", "Agents", "Link", "AgentQuickChat.cs")) else ""
        if src: check("companion 6: the quick chat keybinds are registered unbound (Keys.None) and send the player's own chat line", "Keys.None" in src and "SendChatMessageFromClient" in src, "")
        # a human's quick line arrives like any chat line: wakes every agent when it names none
        admin("lab_fake_human", slot=9, name="Eve", on=True); time.sleep(1.5); drain(a1, a2)
        admin("lab_human_say", slot=9, text="Come here")
        e1 = chat_events(a1, 8); e2 = chat_events(a2, 2)
        check("companion 6: a quick chat line reaches the agents as an ordinary chat line from the player", len(e1) == 1 and "Come here" in e1[0]["text"] and "Eve" in e1[0]["text"] and len(e2) == 1, f"{[e['text'] for e in e1]} {[e['text'] for e in e2]}")
        admin("lab_fake_human", slot=9, on=False); drain(a1, a2)


def e2e_companion(tk, adm):
    """Loot detours on the real body: a script turns aside for the chest and the gold it passes, leaves a team chest, and keeps to its job with detour_loot false."""
    x0, y0 = adm["x0"], adm["y0"]; CX = x0 + 640
    admin("lab_heal"); admin("lab_clear_hostiles"); settle(tk)
    def scene(base=True):
        if base:
            tl = []
            for x in range(CX - 40, CX + 60):
                for y in range(y0 - 8, y0): tl.append([x, y, -1])
                tl.append([x, y0, 1])
            admin("lab_set_tiles", tiles=tl)
            for x in range(CX - 40, CX + 60, 8): admin("lab_raw_tiles", tiles=[[x, y0 - 3, 4]])   # torches along the strip keep it lit
        admin("lab_set_tiles", tiles=[[CX + 8, y0 - 1, 8], [CX + 8, y0 - 2, 8], [CX + 34, y0 - 1, 7], [CX + 34, y0 - 2, 7], [CX + 35, y0 - 1, 7], [CX + 35, y0 - 2, 7]])   # gold (id 8) near, the chest (CX-12) next, copper (id 7) clearly farther (mine_until loots in order of distance: with the copper as near as the chest the chest was a coin toss)
    scene()
    homes = admin("lab_team", x=CX, y=y0)["homes"]; spawn0 = homes[0]
    admin("lab_set_spawn", x=CX + 28, y=y0 - 2)   # the squad's home is east of the work: the chest beside it is a team chest
    foreign = admin("lab_chest_make", x=CX - 12, y=y0 - 1, item=73, count=7)
    teamc = admin("lab_chest_make", x=CX + 26, y=y0 - 1, item=73, count=5)
    note(f"companion detour: foreign chest {foreign}, chest by the spawn {teamc}, spawn was {spawn0}")
    tp(adm, CX, y0 - 1); setitem(adm, 3509, 1); admin("lab_heal"); time.sleep(0.5)
    cu0 = bag_count(tk, "Copper Ore")
    r = tool(tk, "run_script", name="mine_until", args={"item": "copper", "count": cu0 + 2}, stop={"time_s": 120})
    ev, smp = poll_script(tk, 150)
    gold = bag_count(tk, "Gold Ore"); cu = bag_count(tk, "Copper Ore")
    cf = admin("lab_chest_count", chest=foreign["chest"]); ct = admin("lab_chest_count", chest=teamc["chest"])
    note(f"companion detour (default): {ev and ev['kind']} {ev and ev['text'][:160]} | gold {gold} copper {cu} | foreign chest holds {cf}/7, chest by the spawn {ct}/5")
    check("companion 2: mine_until copper turns aside for the gold ore it passes (detour_loot on by default)", r.get("ok") is True and gold >= 1 and cu >= cu0 + 2, f"gold {gold} copper {cu0}->{cu} {ev and ev['text'][:120]}")
    check("companion 2: mine_until empties a chest it passes by default", cf == 0, f"foreign chest holds {cf}")
    check("companion 2: the chest beside the squad's home (the spawn) is left alone", ct == 5, f"holds {ct}")
    settle(tk); scene(False)
    admin("lab_chest_put", chest=foreign["chest"], item=73, count=7)
    tp(adm, CX, y0 - 1); admin("lab_heal"); time.sleep(0.5)
    g0 = bag_count(tk, "Gold Ore")
    r = tool(tk, "run_script", name="mine_until", args={"item": "copper", "count": bag_count(tk, "Copper Ore") + 2, "detour_loot": False}, stop={"time_s": 120})
    ev, smp = poll_script(tk, 150)
    gold2 = bag_count(tk, "Gold Ore"); cf2 = admin("lab_chest_count", chest=foreign["chest"])
    note(f"companion detour (off): {ev and ev['kind']} {ev and ev['text'][:140]} | gold {g0}->{gold2} | foreign chest holds {cf2}/7")
    check("companion 2: with detour_loot false mine_until sticks to its ore (the chest stays full and no gold is taken)", r.get("ok") is True and cf2 == 7 and gold2 == g0, f"gold {g0}->{gold2} chest {cf2}")
    bad = tool(tk, "run_script", name="mine_until", args={"item": "copper", "count": 1, "detour_loot": "no"})
    check("companion 2: detour_loot must be true or false", bad.get("ok") is False and "detour_loot" in json.dumps(bad), json.dumps(bad)[:200])
    # go_to turns aside for a chest on its road
    settle(tk); scene(False)
    admin("lab_chest_put", chest=foreign["chest"], item=73, count=7)
    tp(adm, CX - 30, y0 - 1); admin("lab_heal"); time.sleep(0.5)
    r = tool(tk, "run_script", name="go_to", args={"place": [CX + 5, y0 - 1]}, stop={"time_s": 90})
    ev, smp = poll_script(tk, 100)
    cf3 = admin("lab_chest_count", chest=foreign["chest"]); bb = body(tk)
    note(f"companion detour go_to: {ev and ev['kind']} {ev and ev['text'][:140]} | chest holds {cf3}/7 | body at {bb['x']}")
    check("companion 2: go_to turns aside for a chest on its road and then arrives", r.get("ok") is True and cf3 == 0 and ev is not None and ev["kind"] == "script_done" and abs(bb["x"] - (CX + 5)) <= 6, f"chest {cf3} {ev and ev['text'][:120]} x {bb['x']}")
    admin("lab_set_spawn", x=spawn0[0], y=spawn0[1])
    # a cave mouth seen from the surface wakes the agent (place_found): a strip of ground on the surface line (the arena itself lies below it), with a pit going down
    settle(tk); events(tk, 0.2)
    SY = admin("lab_layer", agent=adm["id"])["surface"] - 50; PX = CX + 40
    tl = []
    for x in range(CX - 30, CX + 60):
        for y in range(SY - 8, SY): tl.append([x, y, -1])
        for y in range(SY, SY + 45): tl.append([x, y, 1])
    admin("lab_set_tiles", tiles=tl)
    admin("lab_set_tiles", tiles=[[x, y, -1] for x in range(PX, PX + 3) for y in range(SY, SY + 16)])
    admin("lab_raw_tiles", tiles=[[x, SY - 3, 4] for x in range(CX - 30, CX + 60, 8)] + [[PX + 1, SY + 3, 4], [PX + 1, SY + 9, 4], [PX + 1, SY + 14, 4]])
    tp(adm, CX - 5, SY - 1); admin("lab_heal")
    lay = admin("lab_layer", agent=adm["id"])
    hit, allev = await_kind(tk, "place_found", 15)
    lay["probe"] = adm_try2("lab_cave_probe", agent=adm["id"], x=PX + 1)
    note(f"companion cave mouth: layer {lay}; events {[e['text'] for e in allev]}")
    check("companion 2: a cave entrance in the ground seen from the surface wakes the agent (place_found)", bool(hit) and any("cave entrance" in e["text"].lower() for e in hit), f"layer {lay}; {[e['text'] for e in allev]}")
    settle(tk)


# ====================================================================================================================== agentsys: timers, bounds, tool bugs, tooling
def sys_wait_timer(tok, name=None, secs=6.0):
    """The first 'timer' event (named <name> when given) within secs; waits with every kind but timer excluded, which a timer must still wake."""
    t0 = time.time(); got = []
    while time.time() - t0 < secs:
        for e in events(tok, 1.0, ["hit"]):
            got.append(e)
            if e["kind"] == "timer" and (name is None or (e.get("data") or {}).get("name") == name): return e, got
    return None, got


def sys_stub(toks, setup):
    """Timers, bounds, stopping, chat splitting and UTF-8 on the stub agents (no real body needed)."""
    import subprocess
    a1, a2, a3, a4, a5, a6, a7, a8, a9 = (toks[f"a{i}"] for i in range(1, 10))
    for t in toks.values(): events(t, 0.1)
    admin("lab_heal"); admin("lab_set_time", day=True)
    names = [t["name"] for t in call("/tools", None, a1)[1].get("result", [])]
    check("sys: timer, wake_at and set_bounds are tools", all(n in names for n in ("timer", "wake_at", "set_bounds")), str([n for n in ("timer", "wake_at", "set_bounds") if n not in names]))

    # ---------------------------------------------------------------- 1. timers
    with section("sys-1 timers"):
        tool(a2, "wake_rules", kinds=["hit"])   # narrowed: a timer must wake anyway
        r = tool(a2, "timer", name="soon", in_s=2, note="check the furnace")
        check("timer: in_s sets a named timer and says when it fires", r.get("ok") and (r["result"] or {}).get("timer") == "soon", str(r)[:300])
        e, got = sys_wait_timer(a2, "soon", 6)
        check("timer: after 2 real seconds a 'timer' event wakes the agent even with wake_rules narrowed to hit", e is not None and "check the furnace" in e["text"], str([x["kind"] for x in got]))
        tool(a2, "wake_rules", kinds=[])
        r = tool(a3, "timer", name="gm", in_game_min=1)
        e, got = sys_wait_timer(a3, "gm", 20)
        check("timer: in_game_min=1 fires after 60 world ticks", e is not None, str([x["kind"] for x in got]) + " " + str(r)[:200])
        # dawn: the clock reads 04:30 when the sun comes up; set the night's last seconds and wait for the crossing
        admin("lab_set_time", day=False, time=32300)
        r = tool(a4, "timer", name="dawn", at="dawn")
        check("timer: at='dawn' is accepted and names the in-game clock", r.get("ok") and "04:30" in json.dumps(r.get("result")), str(r)[:300])
        e, got = sys_wait_timer(a4, "dawn", 12)
        check("timer: a dawn timer fires when the sun comes up", e is not None and "04:30" in e["text"], str([x["kind"] for x in got]))
        admin("lab_set_time", day=True)
        bad = tool(a4, "timer", name="x", at="teatime")
        check("timer: an unreadable time is refused in plain words naming dawn/dusk/noon/midnight/HH:MM", not bad.get("ok") and "HH:MM" in json.dumps(bad), str(bad)[:300])
        check("timer: 7:30pm reads as the dusk clock", tool(a4, "timer", name="pm", at="7:30pm").get("ok"))
        # conditions (the queue's condition language, plus dist:, enemy:, biome)
        r = tool(a5, "timer", name="potions", when="bag:Lesser Healing Potion >= 3")
        check("timer: a bag-count condition is accepted", r.get("ok"), str(r)[:300])
        admin("lab_give", agent="a5", item=28, count=3)
        e, got = sys_wait_timer(a5, "potions", 8)
        check("timer: bag:<item> >= 3 fires when the bag reaches 3", e is not None and "Potion" in e["text"], str([x["kind"] for x in got]))
        tool(a6, "timer", name="hurt", when="hp < 50%")
        admin("lab_hurt", agent="a6", damage=70)
        e, got = sys_wait_timer(a6, "hurt", 8)
        check("timer: hp < 50% fires when the agent is hurt", e is not None, str([x["kind"] for x in got]))
        admin("lab_heal")
        for t in toks.values(): events(t, 0.1)
        tool(a7, "timer", name="near", when="dist:a8 < 4")
        q, ev = sys_wait_timer(a7, "near", 2.5)
        tool(a7, "timer", name="far", when="dist:a8 > 4")
        check("timer: dist:<person> < 4 does not fire while they are far", q is None, str([x["kind"] for x in ev]))
        e, got = sys_wait_timer(a7, "far", 4)
        check("timer: dist:<person> > 4 fires while they are far", e is not None, str([x["kind"] for x in got]))
        tool(a7, "timer", name="self", when="dist:a7 < 4")
        e, got = sys_wait_timer(a7, "self", 4)
        check("timer: dist:<person> < 4 fires when the named person is within 4 tiles (an agent's own id is 0 tiles away)", e is not None, str([x["kind"] for x in got]))
        for cnd in ("enemy:Slime > 0", "enemies == 0", "time == night", "biome == jungle", "x > 100"):
            r = tool(a9, "timer", name="c" + str(abs(hash(cnd)) % 99), when=cnd)
            check(f"timer: when '{cnd}' is accepted", r.get("ok"), str(r)[:240])
        bad = tool(a9, "timer", name="bad", when="banana > 3")
        check("timer: an unknown condition term is refused and lists the terms", not bad.get("ok") and "terms:" in json.dumps(bad), str(bad)[:300])
        # repeat, list, cancel
        tool(a1, "timer", name="rep", in_s=1, repeat=True)
        n_rep = 0; t0 = time.time()
        while time.time() - t0 < 4.5:
            for e in events(a1, 1.0, ["hit"]):
                if e["kind"] == "timer": n_rep += 1
        lst = tool(a1, "timer", list=True)["result"]
        check("timer: a repeating timer fires again and again and is listed", n_rep >= 2 and any(t["name"] == "rep" and t["repeat"] for t in lst["timers"]), f"fired {n_rep} {lst}"[:300])
        c = tool(a1, "timer", cancel="rep")
        for e in events(a1, 0.1): pass
        q, ev = sys_wait_timer(a1, "rep", 2.5)
        check("timer: cancel removes a timer and it stops firing", c.get("ok") and q is None and not tool(a1, "timer", list=True)["result"]["timers"], str(c)[:200] + str([x["kind"] for x in ev]))
        nocan = tool(a1, "timer", cancel="nothing-here")
        check("timer: cancelling a name you do not have says so", not nocan.get("ok") and "no timer" in json.dumps(nocan), str(nocan)[:200])
        tool(a9, "timer", cancel="all")

    # ---------------------------------------------------------------- 2. bounds on scripts (stub bodies move when told to)
    with section("sys-2 bounds"):
        sb = tool(a1, "set_bounds")
        check("set_bounds with no arguments shows the bounds", sb.get("ok") and "bounds" in sb["result"], str(sb)[:200])
        bad = tool(a1, "set_bounds", avoid_biomes=["narnia"])
        check("set_bounds: an unknown biome is refused and lists the known ones", not bad.get("ok") and "jungle" in json.dumps(bad), str(bad)[:300])
        bad = tool(a1, "run_script", name="explore", args={"direction": "E", "bounds": {"colour": 3}})
        check("run_script: an unknown bounds field is refused and lists the fields", not bad.get("ok") and "box" in json.dumps(bad), str(bad)[:300])
        p = tool(a1, "status")["result"]["body"]
        for t in toks.values(): events(t, 0.1)
        rs = tool(a1, "run_script", name="explore", args={"direction": "E", "stop_at_night": False, "bounds": {"max_distance": 14}}, stop={"time_s": 60})
        d = None; t0 = time.time()
        while time.time() - t0 < 80 and d is None:
            for e in events(a1, 10, ["script_done", "script_stuck", "script_cancelled"]):
                if e["kind"].startswith("script_"): d = e
        p2 = tool(a1, "status")["result"]["body"]
        check("bounds: explore with max_distance 14 stops at the leash and says which bound", d is not None and "bounds" in d["text"] and abs(p2["x"] - p["x"]) <= 22, f"{d and d['text'][:260]} | x {p['x']} -> {p2['x']}")
        ss = tool(a1, "script_status")
        ssj = json.dumps(ss.get("result"))
        check("explore: the finished script reports real progress (tiles walked, seconds suspended for fights, the number of fights, active seconds)", all(k in ssj for k in ("walked_tiles", "suspended_s", "fights", "active_s")) and "tiles walked" in ssj, ssj[:400])
        # the agent default is inherited, a script's own bounds override it, 'none' drops it for that script
        tool(a1, "cancel_script"); tool(a1, "set_bounds", clear=True, max_distance=10)
        p = tool(a1, "status")["result"]["body"]
        tool(a1, "run_script", name="explore", args={"direction": "E", "stop_at_night": False}, stop={"time_s": 60})
        d = None; t0 = time.time()
        while time.time() - t0 < 80 and d is None:
            for e in events(a1, 10, ["script_done", "script_stuck"]):
                if e["kind"].startswith("script_"): d = e
        p2 = tool(a1, "status")["result"]["body"]
        check("bounds: set_bounds is the default every script inherits (explore stops at 10 tiles)", d is not None and "bounds" in d["text"] and abs(p2["x"] - p["x"]) <= 18, f"{d and d['text'][:200]} | x {p['x']} -> {p2['x']}")
        far = [p["x"] + 80, p["y"]]
        r = tool(a1, "run_script", name="go_to", args={"place": far})
        d = None; t0 = time.time()
        while time.time() - t0 < 20 and d is None:
            for e in events(a1, 5, ["script_done", "script_stuck"]):
                if e["kind"].startswith("script_"): d = e
        check("bounds: go_to a goal outside the default bounds is refused with the reason", d is not None and "outside your bounds" in d["text"], f"{d and d['text'][:260]}")
        r = tool(a1, "run_script", name="go_to", args={"place": [p["x"] + 6, p["y"]], "bounds": "none"})
        check("bounds: bounds:'none' on a script drops the default for that script", r.get("ok"), str(r)[:200])
        tool(a1, "cancel_script"); tool(a1, "set_bounds", clear=True)
        sb = tool(a1, "set_bounds")["result"]
        check("set_bounds clear:true removes the default", not any(k in sb["bounds"] for k in ("max_distance", "box")), str(sb)[:200])

    # ---------------------------------------------------------------- 3. stopping an agent
    with section("sys-3 stop"):
        st0 = call("/ping", None, a9)[1]
        check("stop: /ping tells an agent token whether it was stopped", st0.get("ok") and st0.get("stopped") is False, str(st0))
        sr = admin("stop_agent", id="a9")
        c, r = call("/tool/status", {}, a9)
        pg = call("/ping", None, a9)[1]
        check("stop: /admin/stop_agent refuses every further tool call of that agent (HTTP 403, stopped:true)", sr.get("stopped") is True and c == 403 and r.get("stopped") is True, f"{c} {r}"[:300])
        check("stop: /ping still answers a stopped agent (so a supervisor can see it)", pg.get("stopped") is True, str(pg))
        c8, r8 = call("/tool/status", {}, a8)
        check("stop: other agents are untouched", c8 == 200 and r8.get("ok"), str(c8))
        admin("stop_agent", id="a9", undo=True)
        c, r = call("/tool/status", {}, a9)
        check("stop: undo lets the agent play again", c == 200 and r.get("ok"), str(c))

    # ---------------------------------------------------------------- 4. /admin/say splits long lines
    with section("sys-4 say split"):
        words = " ".join(f"word{i:03d}" for i in range(160))   # 1280 characters
        drain(a2); tool(a2, "read_chat")
        sr = admin("say", text=words)
        time.sleep(0.8)
        lines = [l for l in tool(a2, "read_chat")["result"]["lines"] if "High Command" in l]
        import re as _re2
        body_of = lambda l: _re2.sub(r"^.*?High Command[\]>]*:?\s*", "", l)
        joined = " ".join(body_of(l) for l in lines).split()
        check("say: a 1280-character admin line becomes several chat lines (each cut at a word boundary)", sr.get("lines", 1) >= 4 and len(lines) >= 4 and joined == words.split(), f"lines {sr.get('lines')} chat lines {len(lines)} words {len(joined)}/160 longest {max([len(l) for l in lines] or [0])}")
        check("say: no chat line is longer than the limit", all(len(body_of(l)) <= 280 for l in lines), str([len(l) for l in lines]))

    # ---------------------------------------------------------------- 5. UTF-8 through the HTTP link and the MCP bridge
    with section("sys-5 utf8"):
        txt = "dash — quote “q” accent café emoji \U0001F600 sparkle ✨"
        req = urllib.request.Request(A.url + "/tool/say", data=json.dumps({"text": txt}, ensure_ascii=False).encode("utf-8"), method="POST")
        req.add_header("Content-Type", "application/json"); req.add_header("Authorization", "Bearer " + a2)
        said = json.loads(urllib.request.urlopen(req, timeout=20).read().decode("utf-8"))
        check("utf8: raw UTF-8 bytes in a request body reach the game intact (em dash, curly quotes, accent, emoji)", (said.get("result") or {}).get("said") == txt, repr((said.get("result") or {}).get("said")))
        # the bridge as it runs on Windows: stdin and stdout default to the locale's code page (cp1252), simulated by wrapping them before the script starts
        shim = "import sys, io, runpy\nsys.stdin = io.TextIOWrapper(sys.stdin.buffer, encoding='cp1252', newline=None)\nsys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='cp1252', newline='\\n', write_through=True)\nrunpy.run_path(sys.argv[1], run_name='__main__')\n"
        env = dict(os.environ, LEVY_AGENT_URL=A.url, LEVY_AGENT_TOKEN=a3)
        mcp_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "levy_agent_mcp.py")
        pr = subprocess.Popen([sys.executable, "-I", "-c", shim, mcp_path], stdin=subprocess.PIPE, stdout=subprocess.PIPE, env=env)
        def rpc8(i, method, params=None):
            pr.stdin.write((json.dumps({"jsonrpc": "2.0", "id": i, "method": method, "params": params or {}}, ensure_ascii=False) + "\n").encode("utf-8")); pr.stdin.flush()
            return json.loads(pr.stdout.readline().decode("utf-8"))
        rpc8(1, "initialize", {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "lab", "version": "0"}})
        tool(a3, "read_chat")
        out = rpc8(2, "tools/call", {"name": "say", "arguments": {"text": txt}})
        rc = tool(a3, "read_chat")["result"]["lines"]
        pr.stdin.close(); pr.wait(timeout=10)
        check("utf8: the MCP bridge on a cp1252 console passes an em dash and an emoji to the game unchanged", any(txt in l for l in rc), f"{out} | {rc}"[:400])

    # ---------------------------------------------------------------- 6. stop_agent.sh ends the whole tree; /admin/stop_agent ends a supervised run
    with section("sys-6 stop"):
        here = os.path.dirname(os.path.abspath(__file__))
        toksf = None
        for root, _, files in os.walk(os.path.join(A.out, "out")):
            if "tokens.json" in files: toksf = os.path.join(root, "tokens.json")
        stub = os.path.join(A.out, "stubsleep"); os.makedirs(stub, exist_ok=True)
        open(os.path.join(stub, "claude"), "w").write("#!/bin/sh\nexec sleep 299.77\n"); os.chmod(os.path.join(stub, "claude"), 0o755)
        piddir = os.path.join(A.out, "pids"); os.makedirs(piddir, exist_ok=True)
        env6 = dict(os.environ, PATH=stub + os.pathsep + os.environ["PATH"], TMPDIR=A.out, LEVY_AGENT_PIDDIR=piddir, HEADLESS="1", SUPERVISE="1", WALL_S="150", STOP_POLL_S="2")
        def marker():
            n = 0
            for d in os.listdir("/proc"):
                if d.isdigit():
                    try:
                        if b"299.77" in open(f"/proc/{d}/cmdline", "rb").read(): n += 1
                    except Exception: pass
            return n
        def start6():
            pr = subprocess.Popen(["bash", os.path.join(here, "run_agent.sh"), toksf, "a9"], env=env6, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True)
            pf = os.path.join(piddir, "a9.pids"); t0 = time.time()
            while time.time() - t0 < 25 and not (os.path.exists(pf) and "claude" in open(pf).read() and marker() > 0): time.sleep(0.3)
            return pr, pf
        pr, pf = start6()
        roles = [l.split()[0] for l in (open(pf).read().splitlines() if os.path.exists(pf) else [])]
        check("stop: run_agent.sh writes a pid file with the supervisor, the claude session and a watcher", all(r in roles for r in ("supervisor", "claude", "watcher")) and marker() > 0, f"{roles} marker {marker()}")
        rc = subprocess.run(["bash", os.path.join(here, "stop_agent.sh"), "a9"], env=env6, capture_output=True, text=True, timeout=30)
        t0 = time.time()
        while time.time() - t0 < 10 and (marker() > 0 or pr.poll() is None): time.sleep(0.3)
        check("stop: stop_agent.sh ends the supervisor, the claude session and everything under it, and removes the pid file", marker() == 0 and pr.poll() is not None and not os.path.exists(pf), f"rc {rc.returncode} marker {marker()} supervisor {pr.poll()} pidfile {os.path.exists(pf)} | {rc.stdout[-300:]}")
        pr, pf = start6()
        admin("stop_agent", id="a9")
        t0 = time.time()
        while time.time() - t0 < 30 and (marker() > 0 or pr.poll() is None): time.sleep(0.5)
        check("stop: /admin/stop_agent ends a supervised run (the session is killed, the supervisor exits and does not relaunch)", marker() == 0 and pr.poll() is not None, f"marker {marker()} supervisor {pr.poll()}")
        if pr.poll() is None: pr.kill()
        admin("stop_agent", id="a9", undo=True)
        pf2 = os.path.join(piddir, "bridge.pids")
        env7 = dict(os.environ, LEVY_AGENT_URL=A.url, LEVY_AGENT_TOKEN=a9, LEVY_AGENT_PIDFILE=pf2)
        pb = subprocess.Popen([sys.executable, "-I", os.path.join(here, "levy_agent_mcp.py")], stdin=subprocess.PIPE, stdout=subprocess.PIPE, env=env7)
        time.sleep(1.0); pb.stdin.close(); pb.wait(timeout=10)
        check("stop: the MCP bridge records its own pid in the pid file", os.path.exists(pf2) and open(pf2).read().startswith("bridge "), open(pf2).read() if os.path.exists(pf2) else "no file")
        admin("stop_agent", id="a9")
        pb = subprocess.Popen([sys.executable, "-I", os.path.join(here, "levy_agent_mcp.py")], stdin=subprocess.PIPE, stdout=subprocess.PIPE, env=env7)
        pb.stdin.write((json.dumps({"jsonrpc": "2.0", "id": 1, "method": "tools/call", "params": {"name": "status", "arguments": {}}}) + "\n").encode()); pb.stdin.flush()
        out = json.loads(pb.stdout.readline().decode()); 
        try: pb.wait(timeout=10); gone = True
        except Exception: gone = False; pb.kill()
        admin("stop_agent", id="a9", undo=True)
        check("stop: a stopped agent's MCP bridge refuses the call and exits", out.get("result", {}).get("isError") and "stopped" in json.dumps(out) and gone, json.dumps(out)[:300])


def e2e_sys(tk, adm):
    """The agentsys checks on the real body in a stone stage: path cap, goals in blocks, bounds on digs and walks, dig_hold on walls and critters, down on grass, ropes, building up with blocks, veins, traps, water."""
    import re as _re
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    settle(tk); tool(tk, "cancel_script"); tool(tk, "set_bounds", clear=True)
    admin("lab_set_time", day=True)
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    admin("lab_clear_hostiles")
    for it, n in (("Wood", 60), ("Molten Pickaxe", 1), ("Copper Pickaxe", 1), ("Dirt Block", 90), ("Rope", 40)): admin("give", agent=aid, item=it, count=n)
    def stage(extra=None, walls=False):
        set_tiles(box_tiles(SX - 6, SX + 124, f - 30, f, -1) + box_tiles(SX - 6, SX + 124, y0, y0 + 36, 1) + (extra or []))
        admin("lab_set_walls", x0=SX - 6, x1=SX + 124, y0=f - 30, y1=y0 + 36, wall=0)
        if walls: admin("lab_set_walls", x0=SX + 30, x1=SX + 112, y0=f - 14, y1=y0 + 36, wall=2)
    stage(); admin("lab_clear_hostiles"); time.sleep(0.5)
    def at(x, y): tpx(adm, x, y); time.sleep(0.7)
    def pos(): b = body(tk); return b["x"], b["y"]

    # ---- 1. go_to: the path cap, a goal inside a block, a goal outside the bounds
    with section("sys-e2e 1 go_to"):
        at(SX + 4, f)
        r, last, b = act(tk, "body_go_to", tile=[SX + 90, f], max_s=60, bounds={"max_path_ratio": 0.3, "path_slack": 0})
        check("go_to: a route longer than the configured cap (0.3 x the straight distance) is refused saying how long it is and why", ("cap" in last and "route" in last) or ("cap" in json.dumps(r)), last[:300])
        at(SX + 4, f)
        r, last, b = act(tk, "body_go_to", tile=[SX + 40, f], max_s=60)
        check("go_to: with the default cap a plain 36-tile walk is not refused", "arrived" in last or b["x"] >= SX + 38, last[:200])
        at(SX + 4, f)
        r, last, b = act(tk, "body_go_to", tile=[SX + 12, y0 + 3], max_s=40)
        check("go_to: a goal inside solid stone walks to the nearest standable tile and says so", (not refused(r)) and "nearest standable" in (last + json.dumps(r)), f"{last[:200]} | {json.dumps(r)[:200]}")
        at(SX + 4, f)
        r, last, b = act(tk, "body_go_to", tile=[SX + 60, f], max_s=30, bounds={"box": {"x_max": SX + 20}})
        check("bounds: go_to a goal outside the box is refused naming the box edge", refused(r) and "bounds" in json.dumps(r) or "bounds" in last, f"{last[:200]} | {json.dumps(r)[:200]}")
        # a biome the route's goal stands in
        set_tiles(box_tiles(SX + 70, SX + 88, f - 8, f, 53))
        at(SX + 60, f)
        r, last, b = act(tk, "body_go_to", tile=[SX + 79, f - 9], max_s=30, bounds={"avoid_biomes": ["desert"]})
        check("bounds: avoid_biomes ['desert'] refuses a goal on a sand patch", "desert" in (last + json.dumps(r)), f"{last[:200]} | {json.dumps(r)[:200]}")
        stage()

    # ---- 2. dig_hold on walls, beside a critter, down on grass; the bounds of a dig
    with section("sys-e2e 2 dig_hold"):
        def mass(extra=None, walls=False):
            set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 36, 1) + box_tiles(SX + 40, SX + 90, f - 9, f, 1) + (extra or []))
            admin("lab_set_walls", x0=SX + 30, x1=SX + 112, y0=f - 14, y1=y0 + 36, wall=2 if walls else 0)
        mass(); at(SX + 36, f)
        r, last, b = act(tk, "body_dig_hold", direction="right", seconds=12, max_s=40)
        m0 = _re.search(r"mined (\d+) block", last); n0 = int(m0.group(1)) if m0 else 0; mv0 = _re.search(r"moved (\d+) tiles? right", last); d0 = int(mv0.group(1)) if mv0 else 0
        note(f"sys dig_hold right 12 s, no walls: mined {n0}, moved {d0}: {last[:160]}")
        mass(walls=True); at(SX + 36, f)
        r, last, b = act(tk, "body_dig_hold", direction="right", seconds=12, max_s=40)
        m1 = _re.search(r"mined (\d+) block", last); n1 = int(m1.group(1)) if m1 else 0; mv1 = _re.search(r"moved (\d+) tiles? right", last); d1 = int(mv1.group(1)) if mv1 else 0
        check("dig_hold: background walls (Dirt Unsafe Wall) behind the dig do not stall it (mines and moves as without walls)", n1 >= max(4, n0 - 3) and d1 >= max(3, d0 - 3), f"no walls mined {n0} moved {d0}; walls mined {n1} moved {d1}: {last[:200]}")
        mass(); at(SX + 36, f)
        sp = adm_try("lab_spawn_enemy", type=298, x=SX + 38, y=f - 1)
        note(f"sys critter spawned: {sp}")
        r, last, b = act(tk, "body_dig_hold", direction="right", seconds=12, max_s=40)
        m2 = _re.search(r"mined (\d+) block", last); n2 = int(m2.group(1)) if m2 else 0; mv2 = _re.search(r"moved (\d+) tiles? right", last); d2 = int(mv2.group(1)) if mv2 else 0
        check("dig_hold: a critter (a Cardinal) beside the dig does not stop it", sp is not None and n2 >= max(4, n0 - 3) and d2 >= max(3, d0 - 3), f"critter {sp} mined {n2} moved {d2}: {last[:200]}")
        admin("lab_clear_hostiles")
        # down on surface grass
        mass(extra=box_tiles(SX + 30, SX + 112, y0, y0, 2) + box_tiles(SX + 30, SX + 112, y0 + 1, y0 + 12, 0)); at(SX + 50, f)
        px, py = pos()
        r, last, b = act(tk, "body_dig_hold", direction="down", seconds=10, max_s=40)
        qx, qy = pos()
        check("dig_hold: on surface grass 'down' goes down (not sideways)", qy - py >= 4 and abs(qx - px) <= 2, f"({px},{py}) -> ({qx},{qy}): {last[:200]}")
        # the bounds of a dig
        mass(); at(SX + 36, f)
        r, last, b = act(tk, "body_dig_hold", direction="right", seconds=15, max_s=40, bounds={"box": {"x_max": SX + 46}})
        qx, qy = pos()
        check("bounds: dig_hold stops at the box edge and says 'bounds'", "bounds" in last and qx <= SX + 47, f"x {qx} (edge {SX + 46}): {last[:240]}")
        at(SX + 36, f)
        r, last, b = act(tk, "body_dig_to", tile=[SX + 60, f], max_s=60, bounds={"box": {"x_max": SX + 46}})
        qx, qy = pos()
        check("bounds: dig_to stops at the box edge and says 'bounds'", "bounds" in last and qx <= SX + 48, f"x {qx}: {last[:240]}")

    # ---- 3. veins and what a dig names
    with section("sys-e2e 3 veins and traps"):
        mass_iron = box_tiles(SX + 46, SX + 51, f - 2, f - 1, 6)
        set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 36, 1) + box_tiles(SX + 40, SX + 90, f - 9, f, 1) + box_tiles(SX + 38, SX + 45, f - 2, f, -1) + mass_iron)
        at(SX + 40, f); i0 = bag_count(tk, "Iron Ore")
        r, last, b = act(tk, "body_mine_vein", tile=[SX + 46, f - 1], max_s=90)
        i1 = bag_count(tk, "Iron Ore")
        note(f"sys mine_vein iron: bag {i0} -> {i1}: {last[:900]}")
        check("mine_vein: an Iron vein of 12 blocks yields Iron Ore in the bag and the result reports the bag", i1 - i0 >= 6 and "bag" in last and (i1 - i0 >= 10 or "lie on the ground" in last), f"bag {i0} -> {i1}: {last[:260]}")
        set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 36, 1) + box_tiles(SX + 40, SX + 90, f - 9, f, 1) + box_tiles(SX + 44, SX + 49, f - 2, f - 1, 6))
        at(SX + 36, f); i0 = bag_count(tk, "Iron Ore")
        r, last, b = act(tk, "body_dig_hold", direction="right", seconds=14, max_s=50)
        i1 = bag_count(tk, "Iron Ore")
        check("dig_hold: digging through an Iron vein reports the bag change (Iron Ore) in its result", ("Iron" in last) and ("bag" in last.lower()) and i1 > i0, f"bag {i0} -> {i1}: {last[:300]}")
        # a trap in the way: say what blocks
        set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 36, 1) + box_tiles(SX + 40, SX + 90, f - 9, f, 1) + box_tiles(SX + 40, SX + 46, f - 2, f, -1) + [[SX + 47, f - 1, 141]])
        at(SX + 42, f)
        r, last, b = act(tk, "body_dig_to", tile=[SX + 56, f - 1], max_s=60)
        note(f"sys dig_to past an Explosives tile: {last[:300]}")
        check("dig_to: an Explosives trap in the way is named (or the dig goes through it and says so)", "Explosives" in last or "explos" in last.lower(), last[:300])

    # ---- 4. water: go_near picks dry ground
    with section("sys-e2e 4 water"):
        stage(); PX = SX + 70
        set_tiles(box_tiles(PX, PX + 5, y0, y0 + 6, -1)); admin("lab_liquid", kind="water", tiles=[[x, y] for x in range(PX, PX + 6) for y in range(y0, y0 + 7)])
        at(SX + 60, f)
        r, last, b = act(tk, "body_go_near", tile=[PX + 2, y0 + 5], reach_tiles=6, max_s=40)
        qx, qy = pos()
        check("go_near: a goal in a water pool is approached from dry ground (the body does not end in the water)", not (PX <= qx <= PX + 5 and qy >= y0), f"({qx},{qy}) pool x {PX}..{PX + 5} from y {y0}: {last[:200]}")
        stage()

    # ---- 5. ropes and building up
    with section("sys-e2e 5 climbing"):
        RX = SX + 60
        set_tiles(box_tiles(RX - 2, RX + 2, f - 16, f - 15, 1) + box_tiles(RX, RX, f - 14, f - 3, 213) + box_tiles(RX - 4, RX - 1, f - 7, f - 7, 1))
        at(RX - 1, f - 8); time.sleep(0.2)
        y_a = pos()[1]
        r, smp, last = sample_hold(tk, "body_climb_rope", tiles=-4, max_s=30)
        y_b = min([y for (_, _, y) in smp] or [y_a])
        check("climb_rope: from the middle of a rope (not its bottom) the body climbs", y_a - y_b >= 3 and "climbed" in last, f"y {y_a} -> {y_b}: {last[:200]}")
        stage()
        at(SX + 50, f)
        y_a = pos()[1]
        r, last, b = act(tk, "body_build_up", tiles=6, item="Dirt Block", max_s=90)
        y_b = pos()[1]
        check("build_up: with only Dirt Blocks it pillars up (platforms preferred, then blocks)", y_a - y_b >= 5, f"y {y_a} -> {y_b}: {last[:300]}")
        stage()
        at(SX + 52, f)
        y_a = pos()[1]
        r, last, b = act(tk, "body_rope_up", tiles=6, max_s=90)
        y_b = pos()[1]
        check("rope_up: in the open with no ceiling (rope cannot hang) it still climbs, on blocks, and says so", y_a - y_b >= 5, f"y {y_a} -> {y_b}: {last[:300]}")
        stage()
        # rope hung from a ceiling: the body climbs what it hangs (placed rope is also climbed)
        set_tiles(box_tiles(SX + 48, SX + 54, f - 12, f - 11, 1))
        at(SX + 51, f); y_a = pos()[1]
        r, last, b = act(tk, "body_rope_up", tiles=6, max_s=90)
        y_b = pos()[1]
        check("rope_up: under a ceiling it hangs rope and climbs it (the climb is not left at the bottom)", y_a - y_b >= 5, f"y {y_a} -> {y_b}: {last[:300]}")
        stage()




# ====================================================================================================== the agent-player checks: an agent body moves only by its own actions, a player's box, honest status, every action ends loudly, chest memory
def e2e_player(tk, adm):
    """The designer's 3.1.24 findings, one check group each. 1 attach/orders: with the commander attached no Levy order, follow, hop or catch-up moves an agent body, and Levy's orders are cleared from the record (bind and load);
    set_tactics has an off. 2 the player's box: 20 x 42 px, a 3-tall tunnel and a 2-tile drop are walked, fallen and climbed. 3 status: the body block is "You (...)", people are a separate block of "Name (kind, not you)" lines.
    4 every body action started by a call ends with an action_done / action_failed event. 5 chest memory (chests tool) and the peek radius."""
    x0, y0 = adm["x0"], adm["y0"]; f = y0 - 1; SX = x0 + 440; aid = adm["id"]
    settle(tk); tool(tk, "cancel_script"); admin("lab_set_time", day=True)
    t0 = time.time()
    while time.time() - t0 < 60:
        if not admin("lab_fast_respawn", agent=aid, ticks=60).get("dead"): break
        time.sleep(1.0)
    admin("lab_clear_hostiles")
    set_tiles(box_tiles(SX - 6, SX + 124, f - 30, f, -1) + box_tiles(SX - 6, SX + 124, y0, y0 + 36, 1))
    for it, n in (("Wood", 60), ("Wood Platform", 40), ("Molten Pickaxe", 1), ("Copper Pickaxe", 1)): admin("give", agent=aid, item=it, count=n)
    tpx(adm, SX + 4, f); time.sleep(1.0)

    # ---------------- 1. attach and Levy orders
    att0 = admin("lab_attach")
    check("player 1: attachCommander is off by default (the lab sets none)", att0 is False, f"attach={att0}")
    admin("lab_fake_human", slot=8, name="Cmdr", on=True); admin("lab_human_set", slot=8, x=300, y=f - 3, life=100, life_max=100)
    admin("lab_attach", on=True); time.sleep(2.0)
    ao = admin("lab_agent_orders", agent=aid)
    check("player 1: with attach on the agent record names the human as its commander (the option still works)", ao["commander"] == "Cmdr", str(ao))
    bx0 = body(tk)["x"]; admin("lab_jumps", agent=aid, reset=True)
    admin("lab_set_order", agent=aid, order="Follow"); time.sleep(10.0)
    ao = admin("lab_agent_orders", agent=aid); jm = admin("lab_jumps", agent=aid); bx1 = body(tk)["x"]
    note(f"player 1: attached to a human 1,100 tiles away, a Follow order on the record, 10 s: jumps {jm}, x {bx0}->{bx1}, record {ao}")
    check("player 1: attached with a Follow order on its record, the agent body never hops to the commander (0 jumps, same place)", jm["jumps"] == 0 and abs(bx1 - bx0) <= 3, f"{jm} x {bx0}->{bx1}")
    check("player 1: the Follow order is cleared from the agent record (Hold, nothing walks)", ao["order"] in ("Hold",), str(ao))
    admin("lab_set_order", agent=aid, order="SearchDestroy"); admin("lab_jumps", agent=aid, reset=True); time.sleep(8.0)
    jm = admin("lab_jumps", agent=aid); bx1 = body(tk)["x"]
    check("player 1: a Search and Destroy order carried on the record does not make the body hop to the commander either", jm["jumps"] == 0 and abs(bx1 - bx0) <= 3, f"{jm} x {bx0}->{bx1}")
    issued = [admin("lab_issue_order", slot=8, order=oname) for oname in ("Follow", "ReturnToBarracks", "Patrol", "Regroup")]
    time.sleep(3.0); ao = admin("lab_agent_orders", agent=aid); bx1 = body(tk)["x"]; jm = admin("lab_jumps", agent=aid)
    check("player 1: a human's Levy orders (follow, go home, patrol, regroup) do not reach the agent body: no move, no jump, the record is not left on one", abs(bx1 - bx0) <= 3 and jm["jumps"] == 0 and ao["order"] in ("Hold", "SearchDestroy", "FreeRein") and not ao["stood_down"], f"x {bx0}->{bx1} {jm} {ao} {issued}")
    # a record that carries the human's old orders when it loads: the first sight after a load clears them
    admin("lab_set_order", agent=aid, order="SearchDestroy", hold_fire=True); admin("lab_forget_cleared"); time.sleep(1.5)
    ao = admin("lab_agent_orders", agent=aid)
    check("player 1: on load the agent record's old Levy orders are cleared (Search and Destroy and hold-fire from a human's army go)", ao["order"] == "Hold" and ao["hold_fire"] is False, str(ao))
    # bind: an ordinary levy that carries the human's Follow order becomes an agent
    ob = admin("lab_coop_levy", body=True, n=1, name="Pvt. Bound"); lid = ob["levy_ids"][0]
    admin("lab_set_order", levy_id=lid, order="Follow", hold_fire=True, stood_down=True)
    try:
        ad = admin("add_agent", id="pb1", levy_id=lid); time.sleep(0.3); ao2 = admin("lab_agent_orders", agent="pb1")
        check("player 1: add_agent clears the human's Levy orders off the record it binds (a Follow order, hold-fire and stood-down become Hold, fire free)", ao2["order"] == "Hold" and ao2["hold_fire"] is False and not ao2["stood_down"], str(ao2))
    except Exception as e:
        check("player 1: add_agent bound a levy", False, str(e)[:200])
    # set_tactics: stance off exists, order follow is a hold, aggressive keeps the body from hopping
    r = tool(tk, "set_tactics", stance="off"); ao = admin("lab_agent_orders", agent=aid)
    check("player 1: set_tactics stance 'off' is accepted: hold fire on, Hold order (the combat AI never engages by itself), and it says so", r.get("ok") and ao["hold_fire"] is True and ao["order"] == "Hold" and "off" in json.dumps(r.get("result")), f"{json.dumps(r)[:240]} {ao}")
    r = tool(tk, "set_tactics", stance="normal", order="follow"); ao = admin("lab_agent_orders", agent=aid)
    check("player 1: set_tactics order 'follow' is a hold for an agent body (Levy's follow never applies) and says so", r.get("ok") and ao["order"] == "Hold" and ao["hold_fire"] is False and "follow" in json.dumps(r.get("result")), f"{json.dumps(r)[:260]} {ao}")
    r = tool(tk, "set_tactics", stance="aggressive"); admin("lab_jumps", agent=aid, reset=True); time.sleep(8.0)
    ao = admin("lab_agent_orders", agent=aid); jm = admin("lab_jumps", agent=aid)
    check("player 1: stance aggressive (the agent's own search-and-destroy) runs the combat AI but never hops the body to the commander", ao["order"] == "SearchDestroy" and jm["jumps"] == 0, f"{ao} {jm}")
    tool(tk, "set_tactics", stance="normal")
    admin("lab_fake_human", slot=8, on=False); admin("lab_attach", on=False); time.sleep(1.0)

    # ---------------- 2. the player's box and the freeze
    bb = admin("lab_body_box", agent=aid)
    check("player 2: an agent body's box is a player's, 20 x 42 px (the body and its dummy)", bb["w"] == 20 and bb["h"] == 42 and bb["dummy_w"] == 20 and bb["dummy_h"] == 42, str(bb))
    def mass():
        set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 36, 1))
    mass()
    TY = f + 10   # the 3-tall tunnel's top row; its floor row is TY + 3
    set_tiles(box_tiles(SX + 34, SX + 70, TY, TY + 2, -1))              # 3 tall, exactly
    set_tiles(box_tiles(SX + 71, SX + 80, TY, TY + 4, -1))              # a pocket 5 tall: its floor is 2 tiles under the tunnel's
    tpx(adm, SX + 36, TY + 2); time.sleep(1.0)
    bb = admin("lab_body_box", agent=aid); b = body(tk)
    note(f"player 2: in the 3-tall tunnel: box {bb}, status ({b['x']},{b['y']}), tunnel rows {TY}..{TY + 2}")
    check("player 2: the body stands in a 3-tall tunnel (feet row TY+2, its 42 px under the 48 px roof)", b["y"] in (TY + 1, TY + 2) and not b.get("dead"), str(b))
    r, smp, last = sample_hold(tk, "body_hold", direction="right", ticks=420, max_s=25)
    b = body(tk)
    note(f"player 2: hold right 420 ticks through the 3-tall tunnel to a 2-tile drop: end ({b['x']},{b['y']}); {last[:200]}")
    check("player 2: held right along the 3-tall tunnel the body reaches its end and falls the 2-tile drop (it lands in the pocket)", b["x"] >= SX + 72 and b["y"] >= TY + 3, f"({b['x']},{b['y']}) {last[:240]}")
    r, last, b = act(tk, "body_jump", max_s=10)
    check("player 2: a jump in the pocket after the fall is a jump (it lands, no freeze)", not refused(r) and "landed" in last, f"{json.dumps(r)[:160]} {last[:160]}")
    r, smp, last = sample_hold(tk, "body_hold", direction="left", ticks=120, jump=True, max_s=15)
    b2 = body(tk)
    check("player 2: held left with jump from the pocket the body climbs the 2-tile step back into the tunnel", b2["x"] <= SX + 70 and b2["y"] <= TY + 2, f"({b2['x']},{b2['y']}) {last[:200]}")
    # dig_hold then the other inputs: the sequence the freeze followed
    mass(); tpx(adm, SX + 36, f); time.sleep(0.8)
    r, last, b = act(tk, "body_dig_hold", direction="down", seconds=6, max_s=40)
    y_a = b["y"]
    r2, last2, b2 = act(tk, "body_jump", max_s=10)
    r3, last3, b3 = act(tk, "body_dig_hold", direction="right", seconds=6, max_s=40)
    r4 = tool(tk, "body_build_up", tiles=4); b4 = wait_idle(tk, 40)
    note(f"player 2: after dig_hold down: ({b['x']},{b['y']}); jump -> {last2[:100]}; dig_hold right -> {last3[:160]}; build_up 4 -> {json.dumps(r4)[:140]} / {b4.get('last_result', '')[:200]} ({b4['x']},{b4['y']})")
    check("player 2: after dig_hold the next inputs work (jump lands; dig_hold right digs; build_up climbs): none answers 'did not move'", "landed" in last2 and "mined" in last3 and not refused(r4) and b4["y"] < b3["y"], f"{last2[:100]} | {last3[:140]} | {b4.get('last_result', '')[:160]} y {b3['y']}->{b4['y']}")
    # build_up reports the body's rows as a player's three, not four
    ru = tool(tk, "body_build_up", tiles=3); bu = wait_idle(tk, 40); lu = bu.get("last_result", "")
    note(f"player 2: build_up result text: {lu[:300]}")
    import re as _re2
    m4 = _re2.search(r"covers y(\d+)-(\d+)", lu)
    if m4: check("player 2: build_up names the body's rows as a player's (3 rows or fewer, not a 4-tall box)", int(m4.group(2)) - int(m4.group(1)) + 1 <= 3, lu[:200])
    set_tiles(box_tiles(SX + 30, SX + 112, f - 14, f, -1) + box_tiles(SX + 30, SX + 112, y0, y0 + 36, 1))

    # ---------------- 3. status: the body block, then the people block
    tpx(adm, SX + 8, f); time.sleep(0.8)
    admin("lab_fake_human", slot=8, name="Eve", on=True); admin("lab_human_set", slot=8, x=SX + 20, y=f - 3, life=3, life_max=100, item=3509)
    sec = adm_try("lab_second_agent", id="pe2", name="Pvt. Mate", x=SX + 24, y=f)
    time.sleep(2.0)
    st = tool(tk, "status")["result"]; lines = st["text"].split("\n")
    first = lines[0]
    note(f"player 3: status lines: {[l[:140] for l in lines[:2]]} ... people: {[l[:200] for l in lines if 'not you' in l]}")
    check("player 3: the first status line is the agent's own body block, labelled 'You (name):' with its HP", first.startswith("You (") and "HP " in first, first[:160])
    plines = [l for l in lines if "not you)" in l]
    eve = [l for l in plines if l.strip().startswith("Eve (human player, not you)")]
    check("player 3: Eve is on a people line that starts with her name and 'human player, not you', her HP written 'Their HP 3/100'", len(eve) == 1 and "Their HP 3/100" in eve[0], str(plines)[:400])
    check("player 3: no bare 'HP 3/100' anywhere: the only way Eve's HP is written is 'Their HP 3/100'", "Their HP 3/100" in st["text"] and st["text"].replace("Their HP", "").find("HP 3/100") < 0 and all("Their HP" in l or "HP" not in l for l in plines), str([l[:120] for l in lines if "HP" in l]))
    if sec:
        mate = [l for l in plines if l.strip().startswith("Pvt. Mate (squadmate")]
        check("player 3: a squadmate (another agent) is on the people block too, 'Name (squadmate, another agent, not you)'", len(mate) == 1 and "Their HP" in mate[0], str(plines)[:400])
    check("player 3: the people block has its own label line (people are not you)", any(l.startswith("People (") and "not you" in l for l in lines), str([l[:100] for l in lines if "People" in l]))
    pj = st.get("people") or []
    check("player 3: structured status: people entries say not_you and carry their_hp (never hp), the body block stays the agent's own", len(pj) >= 1 and all(p.get("not_you") is True and "their_hp" in p and "hp" not in p for p in pj) and st["body"].get("hp") is not None, json.dumps(pj)[:300])
    admin("lab_fake_human", slot=8, on=False)
    if sec: pass

    # ---------------- 4 and 5. chests: every action ends loudly, a busy chest is waited for, chest memory
    ch = admin("lab_chest_make", x=SX + 12, y=f, item=9, count=37); ci = ch["chest"]
    admin("lab_chest_set", chest=ci, slot=1, item=22, count=11)
    tpx(adm, SX + 8, f); time.sleep(0.6); admin("lab_scan_now"); time.sleep(0.4); admin("lab_scan_now")
    tool(tk, "set_tactics", stance="normal")
    events(tk, 0.3); drain(tk)
    r = tool(tk, "body_take_from_chest", chest_index=ci, slot=0, count=10)
    ev = await_kind(tk, ["action_done", "action_failed"], 15, scan=False)[0]
    check("player 4: body_take_from_chest says what moved: in the answer when it is done at once, else as an action_done event", not refused(r) and ("took 10" in json.dumps(r) or (len(ev) == 1 and ev[0]["kind"] == "action_done" and "took 10" in ev[0]["text"])) and bag_count(tk, "Wood") >= 10, f"{json.dumps(r.get('result'))[:140]} {[e['text'] for e in ev]}")
    tool(tk, "body_close_chest"); drain(tk)
    tpx(adm, SX - 3, f); time.sleep(0.6); drain(tk)
    r = tool(tk, "body_take_from_chest", chest_index=ci, slot=1, count=4)    # out of reach: it walks, so the end comes as an event
    ev = await_kind(tk, ["action_done", "action_failed"], 25, scan=False)[0]
    check("player 4: body_take_from_chest from 15 tiles away answers 'started' and then ends with an action_done event that says what moved", not refused(r) and "started" in json.dumps(r) and len(ev) == 1 and ev[0]["kind"] == "action_done" and "took 4" in ev[0]["text"], f"{json.dumps(r.get('result'))[:140]} {[e['text'] for e in ev]}")
    r = tool(tk, "body_put_in_chest", chest_index=ci, bag_slot=int(next((int(l.split(":")[0].replace("slot", "").strip()) for l in tool(tk, "look", what="inventory")["result"]["bag"] if l.split(": ", 1)[1].startswith("Wood")), 0)))
    ev = await_kind(tk, ["action_done", "action_failed"], 15, scan=False)[0]
    check("player 4: body_put_in_chest says what moved (answer or action_done event)", not refused(r) and ("put " in json.dumps(r) or (len(ev) == 1 and ev[0]["kind"] == "action_done" and "put" in ev[0]["text"])), f"{json.dumps(r.get('result'))[:140]} {[e['text'] for e in ev]}")
    # a sealed cell: no path, the failure arrives as an event with the reason
    set_tiles(box_tiles(SX + 90, SX + 96, f - 8, f - 3, 1) + box_tiles(SX + 92, SX + 94, f - 6, f - 5, -1))
    r = tool(tk, "body_go_to", tile=[SX + 93, f - 5], walk_only=True); evs = []   # (walk_only: a go_to that may build climbs to the ground nearest the cell)
    t = time.time()
    while time.time() - t < 40 and not [e for e in evs if e["kind"] in ("action_done", "action_failed")]: evs += events(tk, 2.0)
    done = [e for e in evs if e["kind"] in ("action_done", "action_failed")]
    check("player 4: a go_to into a sealed cell never goes quiet: refused with a reason at once, or an action_failed event that gives it", (refused(r) and len(json.dumps(r)) > 60) or (len(done) == 1 and done[0]["kind"] == "action_failed" and len(done[0]["text"]) > 25), f"{json.dumps(r)[:200]} {[e['text'] for e in done]}")
    set_tiles(box_tiles(SX + 90, SX + 96, f - 8, f - 3, -1))
    # a human holds the chest open: the agent waits for it and then opens
    admin("lab_fake_human", slot=8, name="Eve", on=True); admin("lab_human_set", slot=8, x=SX + 14, y=f - 3, life=100, life_max=100)
    tool(tk, "body_close_chest"); tpx(adm, SX + 8, f); time.sleep(0.5)
    admin("lab_player_chest", slot=8, chest=ci); drain(tk)
    r = tool(tk, "body_open_chest", chest_index=ci); ts = time.time()
    time.sleep(3.0); stw = tool(tk, "status")["result"]["body"]
    admin("lab_player_chest", slot=8, chest=-1)
    ev = await_kind(tk, ["action_done", "action_failed"], 15, scan=False)[0]; dt = time.time() - ts
    check("player 4: a chest another player holds open is waited for (status stays busy), not refused; it opens once they close it and the event says it waited", not refused(r) and stw.get("busy") is True and len(ev) == 1 and ev[0]["kind"] == "action_done" and "waited" in ev[0]["text"], f"{json.dumps(r.get('result'))[:160]} busy={stw.get('busy')} {[e['text'] for e in ev]} after {dt:.1f}s")
    tool(tk, "body_close_chest"); await_kind(tk, ["action_done", "action_failed"], 3, scan=False)
    admin("lab_player_chest", slot=8, chest=ci); drain(tk)
    r = tool(tk, "body_open_chest", chest_index=ci); ts = time.time()
    ev = await_kind(tk, ["action_done", "action_failed"], 75, scan=False)[0]; dt = time.time() - ts   # 20 s of game time: more than 20 s of wall clock when the server runs slow
    admin("lab_player_chest", slot=8, chest=-1); tool(tk, "cancel_action")
    check("player 4: a chest that stays in use ends with an action_failed event after the wait, naming who held it", len(ev) == 1 and ev[0]["kind"] == "action_failed" and "Eve" in ev[0]["text"] and 15 <= dt <= 70, f"{[e['text'] for e in ev]} after {dt:.1f}s")
    # give to a player who never picks it up: the failure is explicit
    admin("lab_human_set", slot=8, x=SX + 20, y=f - 1); tool(tk, "body_close_chest"); tpx(adm, SX + 8, f); time.sleep(0.5); drain(tk)
    admin("give", agent=aid, item="Wood", count=20)
    slot_w = next((int(l.split(":")[0].replace("slot", "").strip()) for l in tool(tk, "look", what="inventory")["result"]["bag"] if l.split(": ", 1)[1].split(" x")[0] == "Wood"), None)
    r = tool(tk, "body_give", bag_slot=slot_w, to="Eve", count=5)
    ev = await_kind(tk, ["action_done", "action_failed"], 40, scan=False)[0]
    check("player 4: body_give to a player ends with an explicit event: action_failed saying the stack is still on the ground, or action_done saying who picked it up", not refused(r) and len(ev) == 1 and ((ev[0]["kind"] == "action_failed" and "still on the ground" in ev[0]["text"]) or (ev[0]["kind"] == "action_done" and "gave" in ev[0]["text"])), f"{json.dumps(r.get('result'))[:140]} {[e['text'] for e in ev]}")
    admin("lab_fake_human", slot=8, on=False)
    # chest memory
    tpx(adm, SX + 8, f); time.sleep(0.6)
    def mk(xs, item, count):
        for xx in xs:
            try: return admin("lab_chest_make", x=xx, y=f, item=item, count=count)
            except Exception: pass
        raise RuntimeError("no chest could be placed")
    ch2 = mk((SX + 18, SX + 22, SX + 26, SX + 34), 23, 5); tpx(adm, ch2["x"] - 3, f); time.sleep(0.5); admin("lab_scan_now"); time.sleep(0.4); admin("lab_scan_now")
    tl = call("/tools", None, tk)[1]["result"]; names = [t["name"] for t in tl]
    check("player 5: chests is a tool", "chests" in names, str(names)[:160])
    cm0 = tool(tk, "chests").get("result", {})
    ids0 = [c["chest"] for c in cm0.get("chests", [])]
    check("player 5: chests lists the chest the agent opened and took from (its contents as last seen) and the one it put into", ci in ids0 and any("Wood" in s or "Gel" in s for c in cm0["chests"] if c["chest"] == ci for s in c["items"]) or ci in ids0, json.dumps(cm0)[:400])
    check("player 5: a chest the agent never looked into is not remembered", not any(c["chest"] == ch2["chest"] and not c.get("gone") for c in cm0.get("chests", [])), json.dumps(cm0)[:300])   # by identity: a memo at ch2's index that is not gone is at ch2's tile, so a memory of ch2; a gone one is an earlier chest whose index the world reused
    pk = tool(tk, "peek_chest", chest=ch2["chest"]); time.sleep(1.2)
    cm1 = tool(tk, "chests").get("result", {}); m2 = [c for c in cm1.get("chests", []) if c["chest"] == ch2["chest"]]
    check("player 5: after peek_chest the chest is remembered with its contents and when it was seen", len(m2) == 1 and any("x5" in s or "5" in s for s in m2[0]["items"]) and m2[0]["seen_s_ago"] >= 0 and "seen_at" in m2[0], json.dumps(m2)[:300])
    admin("lab_chest_set", chest=ch2["chest"], slot=0, item=0, count=0)   # someone empties it
    cm2 = tool(tk, "chests").get("result", {}); m3 = [c for c in cm2.get("chests", []) if c["chest"] == ch2["chest"]]
    check("player 5: the memory is what was seen, not what is there now (the emptied chest still lists its old contents until peeked again)", len(m3) == 1 and len(m3[0]["items"]) >= 1, json.dumps(m3)[:300])
    pk2 = tool(tk, "peek_chest", chest=ch2["chest"]); cm3 = tool(tk, "chests", chest=ch2["chest"]).get("result", {})
    check("player 5: a new peek updates the memory (now empty)", cm3.get("count") == 1 and cm3["chests"][0]["stacks"] == 0, json.dumps(cm3)[:300])
    cmf = tool(tk, "chests", item="wood").get("result", {})
    check("player 5: chests item='wood' keeps the chests where wood was seen", cmf.get("count", 0) >= 1 and all(any("wood" in s.lower() for s in c["items"]) for c in cmf["chests"]), json.dumps(cmf)[:300])
    pt = next((t for t in tl if t["name"] == "peek_chest"), {}); sch = json.dumps(pt)
    check("player 5: peek_chest takes radius with a default of 40 and a limit of 120, said in its description", "radius" in sch and "default 40" in sch and "120" in sch, sch[:300])
    try: far = mk((SX + 100, SX + 104, SX + 108, SX + 60), 23, 5)
    except Exception as e: far = None; note(f"player 5: no far chest could be placed in this scene ({e}); the clamp check is skipped")
    pr = tool(tk, "peek_chest", chest=far["chest"], radius=500) if far else {}
    if far: check("player 5: a radius over the limit is clamped to 120, not an error: a chest 96 tiles away that was never seen is refused as unseen or listed, never as 'radius'", "radius must" not in json.dumps(pr), json.dumps(pr)[:240])
    admin("lab_attach", on=False)
    try: player_ui(adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("player 6 checks completed", False, f"{type(e).__name__}: {e}")


def player_ui(adm):
    """6. The human's right-click on a levy, decided as the client decides it (the server's agent roster in the client's list): an agent levy opens no talk window and offers no Levy orders and no gear
    window, its hover says to right-click to chat; an ordinary levy keeps its talk window with Orders and Gear. The chat prefill the right-click opens is unchanged."""
    aid = adm["id"]
    r = admin("lab_coop_levy", body=True, n=1, name="Pvt. Plain"); lid = r["levy_ids"][0]; time.sleep(1.0)
    u = admin("lab_agent_ui", agent=aid, levy_id=lid)
    note(f"player 6: client decisions {json.dumps(u)[:900]}")
    ag, od, nr = u["agent"], u["ordinary"], u["no_roster"]
    check("player 6: a right-click on an agent levy opens no talk window (CanChat false) and its talk hooks offer no Orders and no Gear button", ag["agent_levy"] and ag["can_chat"] is False and ag["button1"] == "" and ag["button2"] == "", json.dumps(ag)[:300])
    check("player 6: where a talk window would show, an agent levy says its name and that a right-click opens chat; the hover shows name, life and the same hint", "Right-click to chat" in ag["chat_text"] and (ag["levy"] or "") in ag["chat_text"] and "Right-click to chat" in u["hover"] and (ag["levy"] or "") in u["hover"], f"{ag['chat_text']} | {u['hover']}")
    check("player 6: a click on an agent levy's chat buttons throws nothing (the radial and gear window a client would open are not seen on a server)", u["click_threw"] is None, str(u["click_threw"]))
    check("player 6: the gear and order windows refuse an agent record, also a client's copy that carries only the id (the roster decides)", ag["agent_record"] and u["client_copy_agent_record"], json.dumps(u)[:200])
    check("player 6: the right-click still opens the chat box holding '@name '", u["prefill"] == "@" + (ag["levy"] or "") + " ", u["prefill"])
    check("player 6: an ordinary levy is unchanged: talk window, its own line, Orders and Gear buttons", od["agent_levy"] is False and od["can_chat"] is True and od["button1"] not in ("", "x") and od["button2"] not in ("", "x") and "Right-click to chat" not in od["chat_text"] and od["agent_record"] is False, json.dumps(od)[:300])
    check("player 6: with no agent roster on the client (agent mode off) an agent levy's body is talked to as any levy", nr["can_chat"] is True and nr["button1"] not in ("", "x"), json.dumps(nr)[:300])



def e2e_store():
    """The store checks on their own strip: a town shop seen and used through the shop tool, the shared map (a human's and another agent's sight on this agent's map), and a real Magic Storage
    network (list, search, deposit, withdraw, craft at a Crafting Access, reach, a locked network) when Magic Storage is loaded; without it the storage tools are absent."""
    SX, FY = 2420, 330
    sc = admin("lab_store_scene", x=SX, floor_y=FY, w=48)
    ms = bool(sc.get("ms_loaded")); note(f"store scene {sc}")
    ag = adm_try("lab_second_agent", id="s1", name="Pvt. Store", x=SX + 2, y=FY - 1)
    if ag is None: check("store: a real agent for the store checks", False, "lab_second_agent missing"); return
    tk = ag["token"]; time.sleep(1.5); admin("lab_scan_now")
    code, tl = call("/tools", None, tk); names = [t["name"] for t in tl.get("result", [])]
    stools = ["storage", "storage_deposit", "storage_withdraw", "storage_craft"]
    check("store: the shop tool is listed, and the storage tools exist exactly when Magic Storage is loaded", "shop" in names and (all(n in names for n in stools) if ms else not any(n in names for n in stools)), f"ms {ms}; {[n for n in names if n.startswith('s')]}")
    descs = {t["name"]: t.get("description", "") for t in tl.get("result", [])}
    bad = [n for n in ["shop"] + (stools if ms else []) if not (0 < len(descs.get(n, "")) <= 420) or any(w in descs.get(n, "") for w in ("no longer", "used to", "instead of"))]
    check("store: the new tool descriptions are short plain sentences", not bad, str({n: descs.get(n) for n in bad}))

    # ---- shopping: a Merchant held beside the agent, coins in the bag
    admin("lab_set_item", agent="s1", item=73, count=5)   # 5 gold
    admin("lab_set_item", agent="s1", item=8, count=0)    # no torches
    hold = admin("lab_hold_npc", type=17, x=SX + 12, y=FY - 2); who = hold["who"]
    time.sleep(0.5); admin("lab_scan_now")
    st = tool(tk, "status")["result"]; txt = st.get("text", "")
    check("store: status names a shopkeeper with its npc index and that it keeps a shop, and points to the shop tool", f"npc {who}, shop" in txt and "shop tool" in txt, str([l for l in txt.split("\n") if l.startswith("Town")])[:300])
    sh = tool(tk, "shop").get("result", {})
    stock = sh.get("stock", [])
    torch = [s for s in stock if ": Torch," in s]
    check("store: shop with no npc lists the shopkeeper on screen: each item with its slot and price, beside the coins carried", bool(torch) and "copper" in torch[0] and "5 gold" in sh.get("coins", ""), json.dumps(sh)[:400])
    note("shop text: " + sh.get("text", "")[:500])
    nb = tool(tk, "shop", npc="Merchant", buy="Golden Bathtub")
    check("store: buying what the shop does not sell is refused with the stock listed", refused(nb) and "does not sell" in json.dumps(nb) and "Torch" in json.dumps(nb), json.dumps(nb)[:300])
    t0 = bag_count(tk, "Torch"); c0 = tool(tk, "look", what="inventory")["result"].get("coins", ""); events(tk)
    br = tool(tk, "shop", npc="Merchant", buy="Torch", count=3)
    hit, allev = await_kind(tk, ["action_done", "action_failed"], secs=25, scan=False)
    t1 = bag_count(tk, "Torch"); coins = tool(tk, "look", what="inventory")["result"].get("coins", "")
    check("store: shop buy walks to the Merchant and buys: 3 torches in the bag, coins spent, an action_done event", br.get("ok") and br["result"].get("ok") and t1 == t0 + 3 and any(e["kind"] == "action_done" for e in hit) and coins != c0,
          f"{json.dumps(br)[:200]} torches {t0}->{t1} coins {c0}->{coins} events {[(e['kind'], e.get('text', '')[:80]) for e in hit]}")
    admin("lab_release_npc", who=who)

    # ---- the shared map: tiles a human player saw, then tiles another agent saw, appear on this agent's map
    W = sc.get("world_w", 4200)
    def unseen_spot(x0):
        for dx in range(0, 600, 60):
            x = min(W - 80, x0 + dx)
            r = admin("lab_map_pass", x=x, y=FY - 4, agent="s1")
            w = tool(tk, "look", x=x, y=FY - 6, w=40, h=24).get("result", {})   # the whole window unseen by anyone, not just its centre
            if not r.get("team_seen") and w.get("remembered_dim_tiles", 1) == 0: return x
        return None
    hx = unseen_spot(SX + 260)
    if hx is None: check("store: an unexplored spot for the shared map check", False); return
    admin("lab_store_scene", x=hx - 20, floor_y=FY, w=40)
    st0 = tool(tk, "status")["result"]["map"]; lk0 = tool(tk, "look", x=hx, y=FY - 6, w=40, h=24).get("result", {})
    admin("lab_fake_human", slot=14, name="Eve", on=True); admin("lab_human_set", slot=14, x=hx, y=FY - 2); time.sleep(0.5)
    mp = admin("lab_map_pass", x=hx, y=FY - 4, agent="s1")
    lk1 = tool(tk, "look", x=hx, y=FY - 6, w=40, h=24).get("result", {}); st1 = tool(tk, "status")["result"]["map"]
    mapc = tool(tk, "look", what="map").get("result", {})
    check("store: a spot a human player sees is on the agent's map: look draws it dim as seen by a teammate, though the agent never saw it",
          lk0.get("team_seen_tiles", 0) == 0 and lk0.get("remembered_dim_tiles", 0) == 0 and mp.get("human_seen") and mp.get("team_seen") and not mp.get("agent_own_seen") and lk1.get("team_seen_tiles", 0) > 100 and "teammate" in lk1.get("text", ""),
          f"before {lk0.get('team_seen_tiles')}/{lk0.get('remembered_dim_tiles')} after {lk1.get('team_seen_tiles')}/{lk1.get('remembered_dim_tiles')}; pass {mp}")
    check("store: the world map marks the human's area as a teammate's and the team share rises", "+" in mapc.get("map", "") and "teammate" in mapc.get("legend", "") and st1["team_explored_pct"] > st0["team_explored_pct"], f"team {st0['team_explored_pct']} -> {st1['team_explored_pct']}; map has + {('+' in mapc.get('map', ''))}")
    admin("lab_fake_human", slot=14, on=False)
    ax = unseen_spot(hx + 180)
    if ax is not None:
        admin("lab_store_scene", x=ax - 20, floor_y=FY, w=40)
        ag2 = adm_try("lab_second_agent", id="s2", name="Pvt. Scout", x=ax, y=FY - 1)
        time.sleep(1.0); admin("lab_scan_now"); admin("lab_scan_now")
        lk2 = tool(tk, "look", x=ax, y=FY - 6, w=40, h=24).get("result", {})
        check("store: a spot another agent sees is on this agent's map too", ag2 is not None and lk2.get("team_seen_tiles", 0) > 100, f"{lk2.get('team_seen_tiles')}")
    else: note("no second unexplored spot for the agent-to-agent map check")

    if not ms:
        r = tool(tk, "storage")
        check("store: without Magic Storage the storage tool does not exist", refused(r) or "unknown tool" in json.dumps(r), json.dumps(r)[:200])
        return
    # ---- Magic Storage: a real network (Storage Access, Storage Heart, Storage Unit, Crafting Access with a Work Bench and a Furnace)
    nx = SX + 20
    nb_ = admin("lab_ms_build", x=nx, floor_y=FY)
    check("store: the lab network is built and linked (heart, unit, access, crafting access)", nb_.get("heart_ok") and nb_.get("linked_units", 0) >= 1 and nb_.get("access_heart") and nb_.get("crafting_heart"), json.dumps(nb_))
    admin("lab_ms_stock", x=nx, floor_y=FY, put=[[9, 50], [22, 10], [23, 5]])
    far = tool(tk, "storage")
    check("store: storage out of reach is refused, naming the nearest access and how to walk there", refused(far) and "body_go_near" in json.dumps(far) and f"({nx},{FY - 2})" in json.dumps(far), json.dumps(far)[:300])
    admin("lab_teleport", agent="s1", x=nx - 1, y=FY - 1); time.sleep(0.6); admin("lab_scan_now")
    ls = tool(tk, "storage").get("result", {})
    check("store: storage lists the network with counts", "Wood x50" in ls.get("items", []) and "Iron Bar x10" in ls.get("items", []), json.dumps(ls)[:300])
    se = tool(tk, "storage", search="iron").get("result", {})
    check("store: storage search narrows by name", se.get("items") == ["Iron Bar x10"], json.dumps(se)[:200])
    stt = tool(tk, "status")["result"].get("text", "")
    check("store: status names the Storage Access in reach", "Storage:" in stt and "in reach" in stt, str([l for l in stt.split("\n") if l.startswith("Storage")]))
    admin("lab_set_item", agent="s1", item=3, count=20)
    dp = tool(tk, "storage_deposit", item="Stone Block", count=15)
    n_net = admin("lab_ms_stock", x=nx, floor_y=FY, count_type=3)["count"]
    check("store: storage_deposit puts 15 of 20 stone into the network", dp.get("ok") and bag_count(tk, "Stone Block") == 5 and n_net == 15, f"{json.dumps(dp)[:200]} bag {bag_count(tk, 'Stone Block')} net {n_net}")
    i0 = bag_count(tk, "Iron Bar")
    wd = tool(tk, "storage_withdraw", item="Iron Bar", count=4)
    n_iron = admin("lab_ms_stock", x=nx, floor_y=FY, count_type=22)["count"]
    check("store: storage_withdraw takes 4 Iron Bars into the bag and 6 stay", wd.get("ok") and bag_count(tk, "Iron Bar") == i0 + 4 and n_iron == 6, f"{json.dumps(wd)[:200]} net {n_iron}")
    wn = tool(tk, "storage_withdraw", item="Unobtainium Bar")
    check("store: withdrawing what the network lacks is refused", refused(wn) and "holds no" in json.dumps(wn), json.dumps(wn)[:200])
    ch = tool(tk, "chests", item="iron").get("result", {})
    check("store: the chests tool remembers the network and what it held", any("Iron Bar" in " ".join(m.get("items", [])) for m in ch.get("storage_networks", [])), json.dumps(ch)[:300])
    cf = tool(tk, "storage_craft")
    check("store: storage_craft out of reach of the Crafting Access is refused naming it", refused(cf) and "Storage Crafting Interface" in json.dumps(cf), json.dumps(cf)[:300])
    admin("lab_teleport", agent="s1", x=nx + 5, y=FY - 1); time.sleep(0.6)
    cl = tool(tk, "storage_craft").get("result", {})
    check("store: storage_craft with no item lists what the network's items make at this access", "Wooden Sword" in cl.get("text", "") and "Work Bench" in cl.get("stations", ""), cl.get("text", "")[:400])
    s0 = bag_count(tk, "Wooden Sword")
    cw = tool(tk, "storage_craft", item="Wooden Sword")
    w_net = admin("lab_ms_stock", x=nx, floor_y=FY, count_type=9)["count"]
    check("store: storage_craft makes a Wooden Sword from the network's wood into the bag", cw.get("ok") and bag_count(tk, "Wooden Sword") == s0 + 1 and w_net == 43, f"{json.dumps(cw)[:200]} wood {w_net}")
    cp = tool(tk, "storage_craft", item="Iron Pickaxe")
    check("store: a recipe whose station is not in the Crafting Access is refused naming it", refused(cp) and "Anvil" in json.dumps(cp), json.dumps(cp)[:300])
    lx = SX + 36
    admin("lab_ms_build", x=lx, floor_y=FY, locked=True)
    admin("lab_teleport", agent="s1", x=lx - 1, y=FY - 1); time.sleep(0.6)
    lk = tool(tk, "storage")
    check("store: a locked network is refused (an agent has joined no security network)", refused(lk) and "locked" in json.dumps(lk), json.dumps(lk)[:300])
    admin("lab_teleport", agent="s1", x=SX + 2, y=FY - 1); time.sleep(0.6)
    pf = admin("lab_ms_portable", agent="s1", x=nx, floor_y=FY, kind="endgame")
    pl = tool(tk, "storage").get("result", {}); pc = tool(tk, "storage_craft")
    check("store: a carried, linked Portable Remote Storage Access opens its network from out of reach (the storage view only, not crafting)", pf.get("in_bag") and "Iron Bar x6" in pl.get("items", []) and "your " in pl.get("access", "") and refused(pc), f"{pf} {json.dumps(pl)[:200]} craft {json.dumps(pc)[:160]}")



# ================================================================================================ movement pass (--only-move)
MV_OUT = None
KD = [[3509, 1], [8, 30]]                         # Copper Pickaxe, torches
KW = KD + [[9, 40]]                               # + Wood
KR = KD + [[965, 60]]                             # + Rope
KP = KD + [[94, 40]]                              # + Wood Platforms
K0 = []
KWO = [[9, 40]]                                   # Wood only (blocks to pillar or bridge with)
KPO = [[94, 40]]                                  # Wood Platforms only
KDB = KD + [[2, 40]]                              # + Dirt Blocks (a dig or a pillar lays them)


def mv_trials(st):
    """The trials of one course station: (name, tool, args, kit, max_s, expect, start override or None, goal override or None)."""
    sid, (gx, gy), (sx, sy), ex = st["id"], st["goal"], st["start"], st.get("extra", {})
    go = lambda kit=KD, expect="reach", start=None, goal=None, max_s=40, name="go": (name, "body_go_to", {}, kit, max_s, expect, start, goal)
    walkonly = lambda kit=KD, expect="refuse", name="go_walk_only": (name, "body_go_to", {"walk_only": True}, kit, 30, expect, None, None)
    sgo = lambda kit=KD, expect="reach", start=None, goal=None, max_s=60, name="script_go_to": (name, "script:go_to", {}, kit, max_s, expect, start, goal)
    hold = lambda d="right", ticks=200, jump=False, name="hold", expect="reach": (name, "body_hold", {"direction": d, "ticks": ticks, "jump": jump}, KD, 20, expect, None, None)
    dig = lambda kit=KD, expect="reach", max_s=90, name="dig_to": (name, "body_dig_to", {}, kit, max_s, expect, None, None)
    climb = lambda kit=KD, expect="reach", name="climb_out", max_s=90: (name, "script:climb_out", {"y": gy}, kit, max_s, expect, None, None)
    T = {
        "flat": [go(), sgo()],
        "plat_pit_low": [go(), sgo(), hold()],
        "floor_cracks": [go(), sgo(), hold()],
        "perch": [go(), sgo(), hold()],
        "slope_pit": [go(), ("jump", "body_jump", {}, KD, 10, "either", None, None), hold(jump=True, name="hold_jump", expect="either"), ("build_up", "body_build_up", {"tiles": 4}, KP, 40, "reach", None, None), sgo(kit=KW)],
        "notch": [go(), hold(), hold(d="left", ticks=60, name="hold_left"), ("jump", "body_jump", {}, KD, 10, "either", None, None), ("dig_hold_down", "body_dig_hold", {"direction": "down", "seconds": 4}, KD, 15, "either", None, None), go(name="go_after_dig")],
        "plat_pit": [go(), sgo(), hold(), go(name="drop_through", goal=ex.get("bottom"))],
        "plat_ladder": [go(), sgo()],
        "plat_stairs": [go(), sgo()],
        "rope_shaft": [go(name="go_down"), go(name="go_up", start=[gx, gy], goal=ex.get("top")), sgo(name="script_up", start=[gx, gy], goal=ex.get("top")),
                       ("climb_rope_down", "body_climb_rope", {"tiles": 29}, KD, 30, "reach", [ex.get("rope_x", gx) - 2, sy], None),
                       ("climb_rope_up", "body_climb_rope", {"tiles": -29}, KD, 30, "reach", [gx, gy], [ex.get("rope_x", gx), sy - 1])],
        "vinerope_shaft": [go(), sgo(), climb(name="climb_out_kd"), walkonly(expect="reach", name="go_walk_only")],
        "hell2_dry": [go(kit=K0, expect="refuse"), sgo(expect="either"), go(kit=KR, name="go_rope_kit", expect="either")],
        "hell2_water": [go()],
        "hell1": [go(expect=A.go_dig_expect), dig(), walkonly()],
        "stairs": [go(), sgo()],
        "half_blocks": [go()],
        "tunnel3": [go(), hold()],
        "tunnel2": [go(expect=A.go_dig_expect), dig(), walkonly()],
        "low_ceiling": [go(), hold(jump=True, name="hold_jump")],
        "gap_runup": [go(), sgo(), hold(jump=True, name="hold_jump")],
        "ledge_high": [go(kit=K0, expect="refuse"), sgo(kit=KW, name="script_wood"), sgo(kit=KR, name="script_rope"), sgo(kit=KD, name="script_pick"),
                       ("build_up", "body_build_up", {"tiles": 9}, KP, 60, "reach", [gx - 8, sy], None), hold(jump=True, name="hold_jump", expect="refuse")],
        "water_shallow": [go(), sgo()],
        "water_deep": [go(), sgo()],
        "water_shaft": [go(), sgo()],
        "waterfall": [go()],
        "lava_gap": [go(expect="either"), sgo(expect="either")],
        "lava_beside": [go()],
        "honey": [go()],
        "doors": [go(name="go_out"), go(name="go_in", start=ex.get("outside_w"), goal=[sx, sy])],
        "tree": [go()],
        "vines": [go()],
        "sand_tunnel": [go(expect=A.go_dig_expect), dig(), walkonly()],
        "minecart": [go()],
        "thin_ice": [go(), go(name="go_onto_ice", goal=ex.get("on_ice"))],
        "cobweb": [go()],
        "fall_safe": [go()],
        "fall_lethal": [go(kit=K0, expect="refuse"), go(kit=KR, name="go_rope_kit", expect="either"), sgo(kit=KW, expect="either")],
        "pit_trapped": [go(kit=K0, expect="refuse"), sgo(kit=KW, name="script_wood"), climb(kit=KW, name="climb_out_wood"), climb(kit=K0, name="climb_out_nothing", expect="refuse"), climb(kit=KD, name="climb_out_pick")],
        "dig_wet": [dig(), ("dig_hold_down", "body_dig_hold", {"direction": "down", "seconds": 6}, KD, 20, "either", None, None)],
        "shaft20": [climb(kit=KD, name="climb_out_pick"), climb(kit=KW, name="climb_out_wood"), climb(kit=KR, name="climb_out_rope"), go(kit=K0, expect="refuse")],
        # travel that needs work: dig, build up, bridge (movepass2)
        "wall_thick": [go(max_s=60), go(kit=K0, expect="refuse", name="go_nothing"), walkonly(), sgo(max_s=90)],
        "pocket_low": [go(max_s=90), sgo(max_s=120), walkonly()],
        "cliff_up": [go(kit=KWO, name="go_wood", max_s=60), go(kit=KR, name="go_rope", max_s=60), go(kit=KD, name="go_pick", max_s=90), go(kit=KPO, name="go_platforms", max_s=60), walkonly(kit=KW)],
        "bridge_gap": [go(kit=KPO, name="go_platforms", max_s=60), go(kit=KWO, name="go_wood", max_s=60), go(kit=K0, expect="refuse", name="go_nothing")],
        "walk_round": [go(), sgo()],
        # the movepass4 findings (movepass4r)
        "dig_gap": [dig(kit=KDB, max_s=60), dig(kit=KD, name="dig_to_noblocks", expect="refuse", max_s=60), go(kit=KDB, max_s=60)],
        "hop_one": [walkonly(expect="reach"), go(kit=K0, name="go_nothing")],
        "notch_lean": [walkonly(expect="reach"), go()],
        "pillar_furniture": [("build_up", "body_build_up", {"tiles": 10}, KDB, 40, "refuse", None, None)],
        # the movepass4r-2 findings (--move-part course2)
        "lake_ledge": [go(max_s=40), sgo(max_s=60)],
        "lake_gap": [go(max_s=40), sgo(max_s=60)],
        "lake_lip": [go(max_s=40), sgo(max_s=60)],
        "place_pocket": [("place", "body_place", {"tile": ex.get("place"), "item_type": "Stone Block"}, KD + [[3, 20]], 20, "reach", None, None)],
        "pillar_torch": [("build_up", "body_build_up", {"tiles": 14, "item": "Dirt Block"}, KDB, 60, "reach", None, None)],
        "dig_tree": [dig(kit=KD, max_s=60), dig(kit=KD + [[3506, 1]], name="dig_to_axe", max_s=60)],
        "bridge_bump": [("bridge_to", "body_bridge_to", {}, KP, 60, "reach", None, None)],
    }
    return T.get(sid, [go()])


def mv_reset(tk, adm):
    adm_try("resume"); tool(tk, "cancel_script"); tool(tk, "cancel_action")
    b = body(tk)
    if b.get("dead") or b.get("x") is None:
        adm_try("lab_fast_respawn", agent=adm["id"], ticks=20)
        for _ in range(40):
            time.sleep(0.5); b = body(tk)
            if not b.get("dead") and b.get("x") is not None: break


def mv_trial(tk, adm, label, tname, tl, args, kit, max_s, start, goal, extra_rec=None, keep_samples=False, pre=None):
    """One trial: tp to start, set the bag, start the tracker, run the tool or script, wait, read the tracker. Returns the record.
    --move-only with a real-terrain label (real-dig2, real18-cavern) runs only those of the real part (the course's own filter is by station)."""
    ronly = [x for x in A.move_only.split(",") if x.startswith("real")]
    if ronly and label.startswith("real") and label not in ronly: return {}
    if A.move_only_real and label.startswith(("real", "walk")) and label not in A.move_only_real.split(","): return {}   # --move-only-real: only these labels of the real-terrain and walk parts
    aid = adm["id"]; sx, sy = start; gx, gy = goal
    mv_reset(tk, adm)
    admin("lab_set_time", day=True); admin("lab_clear_hostiles"); admin("lab_heal")
    tp(adm, sx, sy); admin("lab_move_kit", agent=aid, items=kit); time.sleep(0.5)
    if pre: pre()   # (the climb lab's detour: the walk down before the timed trip)
    hz = adm_try("lab_move_hazards", x0=sx, y0=sy, x1=gx, y1=gy) if not label.startswith(("plat", "rope", "vine", "hell", "stairs", "half", "tunnel", "low", "gap", "ledge", "water", "lava", "honey", "doors", "tree", "vines", "sand", "minecart", "thin", "cobweb", "fall", "pit", "dig_wet", "shaft", "floor", "perch", "notch", "slope", "flat", "wall", "pocket", "cliff", "bridge")) else None
    air = (extra_rec or {}).pop("air_arm", None) if extra_rec else None
    if air: admin("lab_spawn_when_airborne", agent=aid, type=air[0], dx=air[1], dy=air[2], min_drop=air[3])   # a hostile comes close the moment the body is over a drop of min_drop rows (move part "air")
    events(tk, 0.05)
    admin("lab_move_track", agent=aid, start=True)
    t0 = time.time(); text = ""; ended = "timeout"; started = ""; dbg = []
    if tl.startswith("script:"):
        sname = tl.split(":", 1)[1]; sargs = dict(args)
        if sname == "go_to": sargs["place"] = [gx, gy]
        r = tool(tk, "run_script", name=sname, args=sargs, stop={"time_s": max_s})
        started = json.dumps(r.get("result") if r.get("ok") else r.get("error"))[:300]
        if not r.get("ok"): ended = "refused"; text = started
        else:
            while time.time() - t0 < max_s + 8:
                done = None
                for e in events(tk, 2.0, ["script_done", "script_stuck", "script_cancelled", "script_died"]):
                    if e["kind"] in ("script_done", "script_stuck", "script_cancelled", "script_died"): done = e
                if done: ended = done["kind"]; text = done.get("text", ""); break
                admin("lab_clear_hostiles")
            else: tool(tk, "cancel_script")
    else:
        a2 = dict(args)
        if tl in ("body_go_to", "body_dig_to", "body_bridge_to"): a2["tile"] = [gx, gy]
        r = tool(tk, tl, **a2); started = json.dumps(r.get("result") if r.get("ok") else r.get("error"))[:300]
        if refused(r): ended = "refused"; text = started
        else:
            time.sleep(0.3); n = 0; lastpos = None
            while time.time() - t0 < max_s:
                b = body(tk)
                if not b.get("busy"): ended = "done"; text = b.get("last_result", ""); break
                time.sleep(0.5); n += 1
                if n % 6 == 0:
                    admin("lab_clear_hostiles")
                    pos = (b.get("x"), b.get("y"))
                    if pos == lastpos and len(dbg) < 4:
                        d = adm_try("lab_move_debug", agent=aid)
                        if d: dbg.append({"t": round(time.time() - t0, 1), "pos": pos, "still": d.get("still"), "route": (d.get("route") or "")[:420], "log": d.get("log")})
                    lastpos = pos
            else: tool(tk, "cancel_action"); text = body(tk).get("last_result", "")
    secs = round(time.time() - t0, 1)
    air_st = None
    if air: air_st = adm_try("lab_spawn_when_airborne", status=True); admin("lab_spawn_when_airborne", off=True)
    rep = admin("lab_move_track", agent=aid, stop=True) or {}
    try: deaths_ev = [e.get("text", "")[:300] for e in events(tk, 0.05, ["death"])]
    except Exception: deaths_ev = []
    b = body(tk); fx, fy = b.get("x"), b.get("y")
    feet_y = None if fy is None else fy + 1    # status y is the tile of the body's centre: one above the feet row
    tol = 4 if tl.startswith("script:") else 2
    reached = fx is not None and abs(fx - gx) <= tol and abs(feet_y - gy) <= tol
    if tl == "script:climb_out": reached = feet_y is not None and feet_y <= gy + 1 and (rep.get("deaths") or 0) == 0   # a climb passes when the feet reached the row
    if tl == "body_hold": reached = fx is not None and (rep.get("max_feet_y") or sy) <= sy + 1 and (rep.get("deaths") or 0) == 0   # a hold passes when the body never dropped below its start row
    if tl == "body_place": reached = (text or "").startswith("OK: placed") and (rep.get("deaths") or 0) == 0   # a placement passes when the block went down
    straight = ((gx - sx) ** 2 + (gy - sy) ** 2) ** 0.5
    rec = {"label": label, "trial": tname, "tool": tl, "args": args, "kit": [k[0] for k in kit], "start": [sx, sy], "goal": [gx, gy], "end": [fx, feet_y], "reached": bool(reached), "ended": ended,
           "text": (text or "")[:500], "started": started, "secs": secs, "straight": round(straight, 1)}
    for k in ("ticks", "path_tiles", "air_ticks", "wet_ticks", "lava_ticks", "honey_ticks", "falls", "fall_damage", "min_life", "deaths", "min_breath", "head_wet_ticks", "max_dive_ticks", "drown_hits", "drown_damage", "drown_deaths", "surfacings", "breath_log", "stuck_ticks", "stuck_spells", "stuck_max_ticks", "stuck_why", "jump_tiles", "gap_tiles", "run", "route_dbg", "max_feet_y", "travel", "plans", "progress", "climb_trace", "dig_trace", "switch_hits", "move_trace", "fight"):
        rec[k] = rep.get(k)
    rec["samples"] = rep.get("samples", []) if keep_samples else rep.get("samples", [])[-40:]; rec["dbg"] = dbg; rec["death_text"] = deaths_ev; rec["hazards"] = hz
    if extra_rec: rec.update(extra_rec)
    if air: rec["air_spawn"] = air_st
    with open(MV_OUT, "a") as f: f.write(json.dumps(rec) + "\n")
    log(f"MOVE {label}/{tname} [{tl}] reached={reached} ended={ended} {secs}s path={rec['path_tiles']} straight={rec['straight']} falls={rec['falls']}/{rec['fall_damage']}dmg deaths={rec['deaths']} stuck={rec['stuck_spells']}x{rec['stuck_max_ticks']}t :: {(text or '')[:220]}")
    return rec


def move_course(tk, adm, c):
    only = [x for x in A.move_only.split(",") if x]
    bad = [s["id"] for s in c["stations"] if not s["start_standable"] or not s["goal_standable"]]
    note(f"move course: {len(c['stations'])} stations, box {c['box']}; not standable start/goal: {bad}")
    jump = admin("lab_move_track", agent=adm["id"], start=True).get("jump_tiles") if False else None
    for st in c["stations"]:
        if only and st["id"] not in only: continue
        for (name, tl, args, kit, max_s, expect, start, goal) in mv_trials(st):
            s0 = start or st["start"]; g0 = goal or st["goal"]
            if not A.move_keep: admin("lab_move_course", **({"set": c["set"]} if c.get("set") else {}))   # every trial on a fresh course: what an earlier trial dug, hung or placed is gone
            orc = admin("lab_move_oracle", x0=s0[0], y0=s0[1], x1=g0[0], y1=g0[1], jump=jump or 5)
            try:
                rec = mv_trial(tk, adm, st["id"], name, tl, args, kit, max_s, s0, g0, {"expect": expect, "oracle": orc.get("reachable"), "station_extra": st.get("extra")})
                if jump is None and rec.get("jump_tiles"): jump = rec["jump_tiles"]
            except Exception as e:
                log(f"MOVE {st['id']}/{name} threw {type(e).__name__}: {e}")


def move_real(tk, adm, course_box):
    info = admin("lab_move_info"); note("move world " + json.dumps(info))
    avoid = [course_box, [2150, 3000, 250, 420]]  # the course, and the lab's own arena scenes
    pairs = admin("lab_move_pairs", n=A.move_pairs, seed=A.move_seed, avoid=avoid)
    note(f"move real: {len(pairs)} pairs")
    jump = 5
    for i, p in enumerate(pairs):
        s0, g0 = p["start"], p["goal"]
        orc = admin("lab_move_oracle", x0=s0[0], y0=s0[1], x1=g0[0], y1=g0[1], jump=jump)
        ex = {"expect": "either", "oracle": orc.get("reachable"), "kind": p["kind"]}
        try:
            rec = mv_trial(tk, adm, f"real{i:02d}-{p['kind']}", "go", "body_go_to", {}, KW, 45, s0, g0, ex)
            if rec.get("jump_tiles"): jump = rec["jump_tiles"]
            if i % 2 == 0: mv_trial(tk, adm, f"real{i:02d}-{p['kind']}", "script_go_to", "script:go_to", {}, KW, 75, s0, g0, ex)
        except Exception as e:
            log(f"MOVE real{i} threw {type(e).__name__}: {e}")
    caves = [p for p in pairs if p["kind"] in ("cavern", "underground")]
    for i, p in enumerate(caves[:4]):
        s0 = p["start"]
        try:
            mv_trial(tk, adm, f"real-explore{i}", "explore", "script:explore", {"direction": "cave", "stop_at_night": False}, KW, 40, s0, s0, {"expect": "either", "kind": "explore"})
            mv_trial(tk, adm, f"real-climb{i}", "climb_out", "script:climb_out", {}, KW, 90, s0, s0, {"expect": "either", "kind": "climb_out"})
            mv_trial(tk, adm, f"real-dig{i}", "dig_to", "body_dig_to", {}, KD, 90, s0, [s0[0] + 14, s0[1] + 10], {"expect": "either", "kind": "dig_to"})
            mv_trial(tk, adm, f"real-dighold{i}", "dig_hold", "body_dig_hold", {"direction": "right" if i % 2 == 0 else "down_left", "seconds": 8}, KD, 20, s0, [s0[0] + 10, s0[1]], {"expect": "either", "kind": "dig_hold"})
        except Exception as e:
            log(f"MOVE real script {i} threw {type(e).__name__}: {e}")
    surf = admin("lab_move_pairs", n=4, seed=A.move_seed + 99, kinds=["surface"], avoid=avoid)
    for i, p in enumerate(surf):
        home = p["start"]; s0 = p["goal"]
        admin("lab_set_spawn", x=home[0], y=home[1] + 1)
        try: mv_trial(tk, adm, f"real-home{i}", "return_home", "script:return_home", {}, KW, 90, s0, [home[0], home[1] - 1], {"expect": "reach", "kind": "return_home"})
        except Exception as e: log(f"MOVE home {i} threw {type(e).__name__}: {e}")
    # return_home on pairs a player walks both ways (the oracle reaches the goal from home and home from the goal), on the ground surface (movepass2: the pairs above put home on a sky island or behind cliffs)
    home2 = admin("lab_move_pairs", n=10, seed=A.move_seed + 123, kinds=["surface"], avoid=avoid, walkable=True, jump=6)
    good = []
    for p in home2:
        back = admin("lab_move_oracle", x0=p["goal"][0], y0=p["goal"][1], x1=p["start"][0], y1=p["start"][1], jump=6)
        if back.get("reachable"): good.append(p)
        if len(good) >= 4: break
    note(f"move return_home pairs (walkable both ways): {len(good)} of {len(home2)}")
    for i, p in enumerate(good):
        home = p["start"]; s0 = p["goal"]
        admin("lab_set_spawn", x=home[0], y=home[1] + 1)
        try: mv_trial(tk, adm, f"real-home2-{i}", "return_home", "script:return_home", {}, KW, 90, s0, [home[0], home[1] - 1], {"expect": "reach", "kind": "return_home", "oracle": True})
        except Exception as e: log(f"MOVE home2 {i} threw {type(e).__name__}: {e}")
    try:
        admin("lab_fake_human", slot=12, name="Eve", on=True)
        for i, p in enumerate(pairs[:3]):
            s0, g0 = p["start"], p["goal"]
            admin("lab_human_set", slot=12, x=g0[0], y=g0[1] - 1, life=100, life_max=100)
            mv_trial(tk, adm, f"real-join{i}", "join", "script:join", {"who": "Eve", "leash": 30}, KW, 45, s0, g0, {"expect": "either", "kind": "join"})
        admin("lab_fake_human", slot=12, on=False)
    except Exception as e:
        log(f"MOVE join threw {type(e).__name__}: {e}")


def move_walk(tk, adm, course_box):
    """Pairs the oracle walks (the goal is a cell reached on foot from the start): the body should arrive."""
    avoid = [course_box, [2150, 3000, 250, 420]]
    walk = admin("lab_move_pairs", n=max(6, A.move_pairs // 2), seed=A.move_seed + 17, avoid=avoid, walkable=True, jump=6, kinds=["surface", "underground", "cavern"])
    note(f"move real walkable: {len(walk)} pairs")
    for i, p in enumerate(walk):
        s0, g0 = p["start"], p["goal"]
        ex = {"expect": "reach", "oracle": True, "kind": "walk-" + p["kind"]}
        try:
            mv_trial(tk, adm, f"walk{i:02d}-{p['kind']}", "go", "body_go_to", {}, KW, 45, s0, g0, ex)
            if i % 2 == 1: mv_trial(tk, adm, f"walk{i:02d}-{p['kind']}", "script_go_to", "script:go_to", {}, KW, 75, s0, g0, ex)
        except Exception as e:
            log(f"MOVE walk{i} threw {type(e).__name__}: {e}")


def move_digs(tk, adm, course_box):
    """Only the dig trials from the real-terrain cave starts (the same pairs as the real part)."""
    avoid = [course_box, [2150, 3000, 250, 420]]
    pairs = admin("lab_move_pairs", n=A.move_pairs, seed=A.move_seed, avoid=avoid)
    caves = [p for p in pairs if p["kind"] in ("cavern", "underground")]
    for i, p in enumerate(caves[:4]):
        s0 = p["start"]
        try: mv_trial(tk, adm, f"real-dig{i}", "dig_to", "body_dig_to", {}, KD, 90, s0, [s0[0] + 14, s0[1] + 10], {"expect": "either", "kind": "dig_to"})
        except Exception as e: log(f"MOVE dig {i} threw {type(e).__name__}: {e}")


def move_freeze(tk, adm, c):
    """Ada's freeze candidates (movepass2): the body is put in each state on the flat station, then hold right, jump and go_to are tried; a state that stops all three reproduces a freeze."""
    st = [x for x in c["stations"] if x["id"] == "flat"][0]; x, f = st["x0"] + 10, st["f"]; goal = [st["x0"] + 26, f - 1]
    for mode in ["wedge_head", "wedge_feet", "sand", "edge", "slope"]:
        mv_reset(tk, adm); admin("lab_move_course"); admin("lab_clear_hostiles"); admin("lab_heal")
        admin("lab_move_kit", agent=adm["id"], items=KD); time.sleep(0.3)
        setup = admin("lab_move_freeze", agent=adm["id"], mode=mode, x=x, f=f); time.sleep(1.5)
        b0 = body(tk); res = {"mode": mode, "setup": setup, "start": [b0.get("x"), b0.get("y")]}
        def run(name, **kw):
            p0 = body(tk); r = tool(tk, name, **kw); t0 = time.time()
            while time.time() - t0 < 12:
                time.sleep(0.4)
                if not body(tk).get("busy"): break
            else: tool(tk, "cancel_action")
            p1 = body(tk); moved = abs((p1.get("x") or 0) - (p0.get("x") or 0)) + abs((p1.get("y") or 0) - (p0.get("y") or 0))
            return {"moved": moved, "end": [p1.get("x"), p1.get("y")], "result": (p1.get("last_result") or json.dumps(r))[:200]}
        res["hold"] = run("body_hold", direction="right", ticks=90)
        res["jump"] = run("body_jump")
        res["go_to"] = run("body_go_to", tile=goal, walk_only=True)
        res["frozen"] = all(res[k]["moved"] < 1 for k in ("hold", "jump", "go_to"))
        log(f"MOVE freeze/{mode}: frozen={res['frozen']} setup={setup} hold={res['hold']['moved']} jump={res['jump']['moved']} go={res['go_to']['moved']} :: {res['go_to']['result'][:160]}")
        with open(os.path.join(A.out, "move_freeze.jsonl"), "a") as fo: fo.write(json.dumps(res) + "\n")


# ------------------------------------------------ the climb lab (--move-part climb): how fast a body climbs out of a shaft or a cave with what its bag holds
cl_state = {}
CL_KITS = {"blocks": KD + [[2, 500], [3, 500]], "platforms": KD + [[94, 300]], "rope": KD + [[965, 500]],
           "mixed": KD + [[2, 300], [3, 300], [9, 60], [94, 40], [965, 60]], "mirror": KD + [[2, 300], [50, 1]],
           "potion": KD + [[2, 300], [2350, 2]], "phone": KD + [[2, 300], [5359, 1]]}
CL_ITEMS = {"Dirt Block": "blocks", "Stone Block": "blocks", "Wood Platform": "platforms", "Rope": "rope", "Wood": "wood",
            "Recall Potion": "recall", "Magic Mirror": "recall", "Shellphone (Spawn)": "recall"}
CL_PHASES = [("rope_place", ("hanging rope", "hanging the first rope")), ("rope_climb", ("rope climb",)), ("rope_exit", ("stepping off the rope",)),
             ("block_place", ("placing a block",)), ("pillar_air", ("pillaring",)), ("mine_overhead", ("clearing the way overhead", "overhead at", "clearing ")),
             ("plat_place", ("placing a platform", "stacking an anchor platform")), ("jump", ("jumping up",)), ("step", ("stepping up onto",)),
             ("swim", ("swimming up",)), ("plan", ("planning the way",)), ("dig", ("digging", "dig ")), ("walk", ("walking",))]


def cl_phase(text):
    t = (text or "").split(" [script]")[0]
    act, _, prog = t.partition(": ")
    if act in ("-", "") and not prog: return "between_actions"
    for name, keys in CL_PHASES:
        if any(k in prog for k in keys): return name
    return "other:" + act


def cl_metrics(rec, start_y, goal_y):
    """Where the time went (from the action's progress words, sampled every 15 ticks), rows climbed, slips back down, time to the goal row."""
    prog = rec.get("progress") or []; ticks = rec.get("ticks") or 0
    ph = {}
    for i, (t, p) in enumerate(prog):
        t1 = prog[i + 1][0] if i + 1 < len(prog) else ticks
        k = cl_phase(p); ph[k] = ph.get(k, 0) + max(0, t1 - t)
    samp = rec.get("samples") or []
    ys = [s[2] for s in samp] + ([rec["end"][1]] if rec.get("end") and rec["end"][1] is not None else []); best = min(ys) if ys else start_y
    slips = 0; slip_rows = 0
    for a, b in zip(ys, ys[1:]):
        if b >= a + 2: slips += 1; slip_rows += b - a
    t_goal = next((s[0] for s in samp if s[2] <= goal_y + 1), None)
    if t_goal is None and rec.get("reached"): t_goal = int((rec.get("secs") or 0) * 60)
    rows = max(0, start_y - best); secs = rec.get("secs") or 0
    return {"phases_s": {k: round(v / 60.0, 1) for k, v in sorted(ph.items(), key=lambda kv: -kv[1])}, "rows": rows, "rows_per_s": round(rows / secs, 2) if secs else 0,
            "slips": slips, "slip_rows": slip_rows, "goal_s": round(t_goal / 60.0, 1) if t_goal is not None else None}


def cl_bag(tk):
    r = tool(tk, "look", what="inventory").get("result", {}); n = {}
    for line in r.get("bag", []):
        body = line.split(": ", 1)[1] if ": " in line else line
        name, _, cnt = body.partition(" x")
        if name in CL_ITEMS: n[name] = n.get(name, 0) + (int(cnt) if cnt.isdigit() else 1)
    return n


def move_climb(tk, adm):
    only = [x for x in A.move_only.split(",") if x and not x.startswith("real")]
    kits = [k for k in A.climb_kits.split(",") if k]; calls = [c for c in A.climb_calls.split(",") if c]
    c = admin("lab_climb_course", **({"only": only} if only else {}))
    with open(os.path.join(A.out, "move_climb.json"), "w") as f: json.dump(c, f, indent=1)
    note(f"move climb: {len(c['stations'])} stations, box {c['box']}, kits {kits}, calls {calls}")
    for st in c["stations"]:
        sid, depth, ex = st["id"], st["depth"], st.get("extra", {})
        (sx, sy), (gx, gy) = st["start"], st["goal"]; top = ex.get("top_feet_row", gy)
        max_s = round((40 + 1.2 * depth) * A.climb_limit)
        for kit in kits:
            for call in calls:
                if sid.startswith("cave") and call in ("climb_out", "build_up"): continue   # a cave is walked: go_to only
                if (sid == "detour") != (call == "return_home"): continue   # the detour is the return_home station, and only it
                if A.climb_trials:
                    import fnmatch
                    if not any(fnmatch.fnmatch(f"{sid}/{call}/{kit}", pat) for pat in A.climb_trials.split(",") if pat): continue
                pre = None
                if call == "return_home":
                    tl, args, goal = "script:return_home", {}, [gx, gy]; home = ex.get("home", [gx, gy])
                    def pre(ex=ex, home=home, kit=kit):
                        # home is the room at the top (the world spawn moved there); the body walks down the long way with no pickaxe, then gets the trial's kit back
                        spawn0 = admin("lab_move_info").get("spawn"); cl_state["spawn0"] = spawn0
                        admin("lab_set_spawn", x=home[0], y=home[1] + 1); tp(adm, home[0], home[1]); admin("lab_move_kit", agent=adm["id"], items=[[8, 30]])
                        for wx, wy in ex.get("way_down", []):
                            r0, b0 = go(tk, wx, wy, 60)
                            if abs((b0.get("x") or 0) - wx) > 3 or abs((b0.get("y") or 0) + 1 - wy) > 3: note(f"CLIMB detour: the walk down to ({wx},{wy}) ended at ({b0.get('x')},{b0.get('y')}): {(b0.get('last_result') or json.dumps(r0))[:200]}")
                        bb = body(tk); note(f"CLIMB detour: walked down to ({bb.get('x')},{bb.get('y')})")
                        admin("lab_move_kit", agent=adm["id"], items=CL_KITS[kit])
                elif call == "climb_out": tl, args, goal = "script:climb_out", {"y": top}, [sx, top]
                elif call == "build_up": tl, args, goal = "body_build_up", {"tiles": sy - top}, [ex.get("shaft_x", sx), top]
                elif call == "script_go_to": tl, args, goal = "script:go_to", {}, [gx, gy]
                else: tl, args, goal = "body_go_to", {}, [gx, gy]
                admin("lab_climb_course", only=[sid])   # a fresh station for every trial
                rec = mv_trial(tk, adm, sid, f"{call}/{kit}", tl, args, CL_KITS[kit], max_s, [sx, sy] if call != "return_home" else ex.get("home", [sx, sy]), goal,
                               {"climb": {"station": sid, "depth": depth, "kit": kit, "call": call}}, keep_samples=True, pre=pre)
                if cl_state.get("spawn0"): sp = cl_state.pop("spawn0"); admin("lab_set_spawn", x=sp[0], y=sp[1])
                if not rec: continue
                given = {}
                for it in CL_KITS[kit]:
                    nm = {2: "Dirt Block", 3: "Stone Block", 94: "Wood Platform", 965: "Rope", 9: "Wood", 2350: "Recall Potion", 50: "Magic Mirror", 5359: "Shellphone (Spawn)"}.get(it[0])
                    if nm: given[nm] = given.get(nm, 0) + it[1]
                after = cl_bag(tk); used = {k: given[k] - after.get(k, 0) for k in given if given[k] != after.get(k, 0)}
                m = cl_metrics(rec, sy, top); m["used"] = used
                with open(os.path.join(A.out, "climb_results.jsonl"), "a") as f: f.write(json.dumps(dict(rec, climb=dict(rec.get("climb", {}), **m))) + "\n")
                note(f"CLIMB {sid} {call}/{kit}: {m['rows']} of {sy - top} rows in {rec['secs']} s ({m['rows_per_s']}/s), goal row at {m['goal_s']} s, slips {m['slips']}/{m['slip_rows']} rows, used {used}, phases {m['phases_s']}")


def e2e_move():
    global MV_OUT
    MV_OUT = os.path.join(A.out, "move_results.jsonl")
    open(MV_OUT, "w").close()
    admin("lab_set_pause_on", setting="none")   # an hp_low freeze-frame would stop the world mid-trial (nobody answers it here)
    c = admin("lab_move_course")
    with open(os.path.join(A.out, "move_course.json"), "w") as f: json.dump(c, f, indent=1)
    st0 = c["stations"][-1]
    adm = admin("lab_move_setup", id="m1", x=st0["start"][0], y=st0["start"][1])
    adm["id"] = "m1"; tk = adm["token"]; time.sleep(1.0)
    parts = A.move_part.split(",")
    if "course" in parts:
        try: move_course(tk, adm, c)
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move course threw {type(e).__name__}: {e}")
    if "digs" in parts:
        try: move_digs(tk, adm, c["box"])
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move digs threw {type(e).__name__}: {e}")
    if "walk" in parts:
        try: move_walk(tk, adm, c["box"])
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move walk threw {type(e).__name__}: {e}")
    if "freeze" in parts:
        try: move_freeze(tk, adm, c)
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move freeze threw {type(e).__name__}: {e}")
    if "real" in parts:
        try: move_real(tk, adm, c["box"])
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move real threw {type(e).__name__}: {e}")
    if "air" in parts:   # (combatleash, opt-in) a script's walk across a deep gap, with a hostile coming close mid-jump: the body must not drop into the gap
        try:
            for rep in range(3):   # an idle body (no action) with a slime across a deep shaft: Levy's own chase must not walk it off the edge
                ca = admin("lab_move_course", set="air"); st = [x for x in ca["stations"] if x["id"] == "idle_shaft"][0]; aid = adm["id"]
                mv_reset(tk, adm); admin("lab_set_time", day=True); admin("lab_clear_hostiles"); admin("lab_heal")
                tp(adm, *st["start"]); admin("lab_move_kit", agent=aid, items=KW); time.sleep(0.5)
                admin("lab_move_track", agent=aid, start=True)
                sl = admin("lab_spawn_enemy", type=1, x=st["goal"][0], y=st["goal"][1])
                time.sleep(20.0)
                rep_ = admin("lab_move_track", agent=aid, stop=True) or {}; b = body(tk); admin("lab_clear_hostiles")
                rec = {"label": f"idle_shaft{rep}", "trial": "idle", "tool": "-", "start": st["start"], "goal": st["goal"], "end": [b.get("x"), b.get("y")], "reached": (rep_.get("deaths") or 0) == 0 and (rep_.get("max_feet_y") or 0) < st["f"] + 3, "ended": "idle", "text": f"slime {sl}", "secs": 20}
                for k in ("deaths", "falls", "fall_damage", "min_life", "max_feet_y", "switch_hits", "samples", "fight_trace"): rec[k] = rep_.get(k)
                with open(MV_OUT, "a") as f: f.write(json.dumps(rec) + "\n")
                log(f"MOVE idle_shaft{rep}/idle alive={(rep_.get('deaths') or 0) == 0} max_feet_y={rep_.get('max_feet_y')} (floor {st['f'] - 1}) falls={rep_.get('falls')}/{rep_.get('fall_damage')}dmg min_life={rep_.get('min_life')} end={rec['end']}")
            for si in (0, 2):
                for rep, md in enumerate((20, 30, 40)):   # the hostile comes when the drop under the body first reaches md rows: early, mid and late in the jump
                    ca = admin("lab_move_course", set="air"); st = ca["stations"][si]
                    mv_trial(tk, adm, f"{st['id']}{rep}", "queue_go", "script:queue", {"steps": [{"action": "go_to", "tile": st["goal"], "walk_only": True}]}, KW, 40, st["start"], st["goal"], {"expect": "reach", "air_arm": [1, 2, -2, md]})
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move air threw {type(e).__name__}: {e}")
    if "breath" in parts:   # (breath, opt-in) water a player swims on one breath or does not: the body must never drown, and must arrive where one breath (or its gear) carries it
        try: move_breath(tk, adm)
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move breath threw {type(e).__name__}: {e}")
    if "course2" in parts:   # the movepass4r-2 stations, on a row of their own after everything else (the default course and the real pairs are as before)
        try:
            c2 = admin("lab_move_course", set="mp4r2"); c2["set"] = "mp4r2"
            with open(os.path.join(A.out, "move_course2.json"), "w") as f: json.dump(c2, f, indent=1)
            move_course(tk, adm, c2)
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move course2 threw {type(e).__name__}: {e}")
    if "climb" in parts:   # the climb lab: tall shafts and winding caves, climb pace per kit (opt-in; not in the default parts)
        try: move_climb(tk, adm)
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"move climb threw {type(e).__name__}: {e}")
    if A.move_hold > 0: note(f"move: holding the server {A.move_hold} s for probes"); time.sleep(A.move_hold)
    rows = [json.loads(l) for l in open(MV_OUT)]
    note(f"move done: {len(rows)} trials, reached {sum(r['reached'] for r in rows)}, deaths {sum((r.get('deaths') or 0) for r in rows)}, falls {sum((r.get('falls') or 0) for r in rows)}")


def move_breath(tk, adm):
    """(breath) The move part "breath" (set "breath" of lab_move_course): a flooded tunnel 150 long sealed by rock (no way round; the kit has no pickaxe), the same 92 long with an air bell halfway, a pool 30 deep
    with an idle body at its bottom, and a dig to a goal under the pool's floor. The switches flip at run time (lab_breath). Every trial must end with no drowning; the tunnel with an air bell and the tunnel with Diving Gear
    must be reached. The guard off and the plan off together is the control (OBSERVED only: it shows the course can drown a body)."""
    aid = adm["id"]
    def course(): return {x["id"]: x for x in admin("lab_move_course", set="breath")["stations"]}
    def sw(on=True, plan=True): return admin("lab_breath", on=on, plan=plan, event=True)
    def ok_dry(r): return (r.get("deaths") or 0) == 0 and (r.get("drown_deaths") or 0) == 0
    def line(r): return f"reached={r.get('reached')} ended={r.get('ended')} {r.get('secs')}s deaths={r.get('deaths')} drowned={r.get('drown_deaths')} breath_min={r.get('min_breath')} dive={r.get('max_dive_ticks')} surf={r.get('surfacings')} :: {(r.get('text') or '')[:200]}"
    res = {}
    try:
        for name, on, plan, wear, tl, sid, kit, max_s in (
                ("sealed", True, True, None, "body_go_to", "dive_sealed", K0, 60),
                ("sealed_reflex", True, False, None, "body_go_to", "dive_sealed", K0, 90),
                ("sealed_gear", True, True, "Diving Gear", "body_go_to", "dive_sealed", K0, 90),
                ("pocket", True, True, None, "body_go_to", "dive_pocket", K0, 60),
                ("pocket_script", True, True, None, "script:go_to", "dive_pocket", K0, 60),
                ("pool_dig", True, True, None, "body_dig_to", "pool_dig", KD, 75),
                ("sealed_control", False, False, None, "body_go_to", "dive_sealed", K0, 60)):
            c = course(); st = c[sid]; sw(on, plan); ev0 = admin("lab_breath")["events"]
            admin("lab_rm_kit", agent=aid, items=[], wear=[wear] if wear else [])
            r = mv_trial(tk, adm, f"breath_{name}", "go" if "go_to" in tl else "dig", tl, {}, kit, max_s, st["start"], st["goal"])
            admin("lab_rm_kit", agent=aid, items=[]); r["breath_events"] = admin("lab_breath")["events"] - ev0; res[name] = r
            log(f"MOVE breath_{name} (guard {on}, plan {plan}, wear {wear}) {line(r)} breath_low events {r['breath_events']}")
        c = course(); st = c["pool_idle"]; sw(True, True); ev0 = admin("lab_breath")["events"]
        mv_reset(tk, adm); admin("lab_set_time", day=True); admin("lab_clear_hostiles"); admin("lab_heal")
        tp(adm, *st["start"]); admin("lab_move_kit", agent=aid, items=K0); time.sleep(0.5)
        admin("lab_move_track", agent=aid, start=True); time.sleep(45.0)
        rep_ = admin("lab_move_track", agent=aid, stop=True) or {}; b = body(tk)
        ri = {"label": "breath_pool_idle", "trial": "idle", "tool": "-", "start": st["start"], "goal": st["goal"], "end": [b.get("x"), b.get("y")], "ended": "idle", "secs": 45, "breath_events": admin("lab_breath")["events"] - ev0}
        for k in ("deaths", "drown_deaths", "min_breath", "max_dive_ticks", "head_wet_ticks", "surfacings", "breath_log", "samples", "min_life"): ri[k] = rep_.get(k)
        ri["reached"] = ok_dry(ri); res["pool_idle"] = ri
        with open(MV_OUT, "a") as f: f.write(json.dumps(ri) + "\n")
        log(f"MOVE breath_pool_idle {line(ri)} breath_low events {ri['breath_events']}")
    finally:
        sw(True, True)
    for name in ("sealed", "sealed_reflex", "sealed_gear", "pocket", "pocket_script", "pool_dig", "pool_idle"):
        if name in res: check(f"breath {name}: the body does not drown", ok_dry(res[name]), line(res[name]))
    for name in ("sealed_gear", "pocket", "pocket_script"):
        if name in res: check(f"breath {name}: arrives (one breath, or Diving Gear, carries it)", bool(res[name].get("reached")) and ok_dry(res[name]), line(res[name]))
    if "pool_idle" in res: check("breath pool_idle: an idle body at the bottom of a pool comes up for air", (res["pool_idle"].get("surfacings") or 0) >= 1 and ok_dry(res["pool_idle"]), line(res["pool_idle"]))
    if "sealed_reflex" in res: check("breath sealed_reflex: the breath_low event came while the body dived", (res["sealed_reflex"].get("breath_events") or 0) >= 1, line(res["sealed_reflex"]))
    if "sealed_control" in res: note(f"breath control (guard and plan off) on the sealed tunnel: {line(res['sealed_control'])}")


# ================================================================================================ real-move benchmark (--only-realmove)
# Replays movement calls agents made in real runs (tools/agents/realmoves_extract.py -> realmoves/cases.jsonl) on that run's world (AL_WORLD).
RM_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "realmoves")
RM_ROPES = {"Rope", "Vine Rope", "Silk Rope", "Web Rope", "Chain"}


def rm_load():
    import gzip
    cases = [json.loads(l) for l in open(A.rm_cases or os.path.join(RM_DIR, "cases.jsonl"))]
    terr = {}
    tp_ = A.rm_terrain or os.path.join(RM_DIR, "terrain.jsonl.gz")
    if os.path.exists(tp_):
        with gzip.open(tp_, "rt") as f:
            for l in f:
                t = json.loads(l); terr[t["id"]] = t
    return cases, terr


def rm_pick(cases):
    """The cases of this run (--rm-run), --rm-only ids, then --rm-cap 'call=n,...' (evenly spaced picks per call kind)."""
    cs = [c for c in cases if not A.rm_run or c["run"] == A.rm_run]
    if A.rm_only: keep = set(A.rm_only.split(",")); cs = [c for c in cs if c["id"] in keep]
    caps = dict((k, int(v)) for k, v in (x.split("=") for x in A.rm_cap.split(",") if x)) if A.rm_cap else {}
    out = []
    for call in sorted(set(c["call"] for c in cs)):
        group = [c for c in cs if c["call"] == call]; n = caps.get(call, caps.get("*", len(group)))
        if n < len(group): step = len(group) / float(n); group = [group[int(i * step)] for i in range(n)]
        out += group
    out.sort(key=lambda c: c["tick"])
    return out[:A.rm_max] if A.rm_max else out


def rm_edits(t, world):
    """Cells where the view record saw something else than the world holds now, as rewind edits [x, y, class, name]."""
    x0, x1, y0, y1 = t["box"]; wx0, wx1, wy0, wy1 = world["box"]; pal = t["pal"]; edits = []
    for r, rle in enumerate(t["rows"]):
        y = y0 + r; x = x0
        if y < wy0 or y > wy1: continue
        wrow = world["rows"][y - wy0]
        for i in range(0, len(rle), 2):
            v, n = rle[i], rle[i + 1]
            if v >= 0:
                kind = v % 8; name = pal.get(str(v // 8), "")
                vc = 6 if kind == 4 and name in RM_ROPES else kind
                for xx in range(x, x + n):
                    if xx < wx0 or xx > wx1: continue
                    wc = int(wrow[xx - wx0])
                    if vc == wc: continue
                    if vc in (0, 1, 4) and wc in (0, 1, 4): continue
                    if vc in (0, 1) and wc == 2: edits.append([xx, y, 0, ""]); continue
                    if vc == 4 and wc == 2: continue
                    if vc == 2 and wc in (2, 4): continue
                    edits.append([xx, y, vc, name])
            x += n
    return edits


def rm_kitsum(kit):
    s = {"block": 0, "platform": 0, "rope": 0}; pick = None
    for name, n, ty, cls in kit:
        if cls in s: s[cls] += n
        if cls == "pickaxe" and pick is None: pick = name
    if pick: s["pickaxe"] = pick
    return s


def rm_limit(c, dist):
    call = c["call"]
    if call in ("go_to", "go_near", "bridge_to"): return min(60, 20 + dist * 0.6)
    if call == "dig_to": return min(90, 25 + dist * 1.5)
    if call in ("build_up", "climb_rope"): return 30
    return {"script:go_to": min(90, 30 + dist), "script:return_home": 75, "script:climb_out": 60}.get(call, 45)


def rm_trial(tk, adm, c, terr, jump):
    aid = adm["id"]; sx, sy = c["start"]; goal = c["goal"]; gx, gy = goal if goal else (sx, sy)
    dist = ((gx - sx) ** 2 + (gy - sy) ** 2) ** 0.5; max_s = rm_limit(c, dist) * A.rm_limit_scale
    rec = {"label": c["id"], "trial": c["call"], "tool": c["call"] if c["call"].startswith("script:") else "body_" + c["call"], "args": c["args"], "run": c["run"], "source": c["source"], "count": c.get("count", 1),
           "orig": {"outcome": c["outcome"], "reached": c["reached"], "secs": c["secs"], "end": c.get("end"), "message": c.get("message"), "stuck_spells": c.get("stuck_spells"), "originals": c.get("originals")},
           "start": [sx, sy], "goal": goal, "straight": round(dist, 1), "max_s": max_s, "kit": [k[0] + " x" + str(k[1]) for k in c.get("kit", [])], "wear": c.get("wear", [])}
    mv_reset(tk, adm)
    admin("lab_set_time", day=True); admin("lab_clear_hostiles"); admin("lab_heal")
    far = c["call"] in ("script:explore", "script:mine_until", "script:return_home")
    mx, my = (110, 70) if far else (45, 30)
    box = [min(sx, gx) - mx, max(sx, gx) + mx, min(sy, gy) - my, max(sy, gy) + my]
    if c["call"] == "script:return_home" and c.get("spawn"): box = [min(box[0], c["spawn"][0] - 20), max(box[1], c["spawn"][0] + 20), min(box[2], c["spawn"][1] - 20), max(box[3], c["spawn"][1] + 10)]
    admin("lab_rm_snap", box=box)
    try:
        # the terrain as the run's view record knew it at the moment of the call
        t = terr.get(c["id"]); rec["rewind"] = None
        if t and not A.rm_no_rewind:
            w = admin("lab_rm_classes", box=t["box"]); ed = rm_edits(t, w)
            near = lambda e, px, py: abs(e[0] - px) <= 3 and -3 <= e[1] - py <= 1
            rec["rewind"] = {"edits": len(ed), "near_start": sum(1 for e in ed if near(e, sx, sy)), "near_goal": sum(1 for e in ed if goal and near(e, gx, gy)),
                             "by_class": {str(k): sum(1 for e in ed if e[2] == k) for k in sorted(set(e[2] for e in ed))}}
            drops = []
            for i in range(0, len(ed), 4000): drops += (admin("lab_rm_rewind", edits=ed[i:i + 4000], **({"platforms": True} if c.get("rewind_platforms") else {})) or {}).get("drops") or []
            rec["rewind"]["drops"] = drops   # items the rewind broke loose (furniture whose floor it put back), cleared before the trial
            if c.get("trees"):   # the case asks for the view's trees back (the rewind leaves non-solid tiles alone): a trunk tile on every open cell the view saw a tree in
                tx0, tx1, ty0, ty1 = t["box"]; wx0, wx1, wy0, wy1 = w["box"]; tid = next((k for k, n in t["pal"].items() if n == "Trees"), None); put = []
                for r_, rle in enumerate(t["rows"]):
                    y = ty0 + r_; x = tx0
                    for i in range(0, len(rle), 2):
                        v, n = rle[i], rle[i + 1]
                        if v >= 0 and v % 8 == 4 and str(v // 8) == tid:
                            for xx in range(x, x + n):
                                if wx0 <= xx <= wx1 and wy0 <= y <= wy1 and w["rows"][y - wy0][xx - wx0] in "01": put.append([xx, y, 5])
                        x += n
                rec["rewind"]["trees"] = admin("lab_raw_tiles", tiles=put) if put else 0
        pr = admin("lab_rm_probe", x=sx, y=sy); rec["start_probe"] = pr
        if goal: rec["goal_probe"] = admin("lab_rm_probe", x=gx, y=gy, r=2)
        if not (pr.get("fits") and (pr.get("standable") or pr.get("wet") or pr.get("rope"))):
            if pr.get("nearest"): sx, sy = pr["nearest"]; rec["start_moved"] = [sx, sy]
            else: rec["skipped"] = "start inside blocks (no place to stand within 4 tiles)"
        ks = rm_kitsum(c.get("kit", []))
        if goal and not rec.get("skipped"):
            rec["oracle"] = admin("lab_rm_label", x0=sx, y0=sy, x1=gx, y1=gy, jump=jump or 6, kit=ks)
        if rec.get("skipped"):
            rec.update({"reached": False, "ended": "skipped", "text": rec["skipped"], "secs": 0})
            return rec
        tp(adm, sx, sy)
        k = admin("lab_rm_kit", agent=aid, items=c.get("kit", []), wear=c.get("wear", [])); rec["kit_given"] = k; time.sleep(0.4)
        late = (adm_try("lab_rm_clear_drops") or {}).get("drops") or []   # drops that came loose after the rewind (a frame update a tick later)
        hostile = bool(c.get("hostiles"))   # a case that names hostiles (type, x, y) gets them spawned and kept for the trial (the run's own enemies at that moment), not cleared
        if hostile:
            admin("lab_clear_hostiles"); rec["hostiles"] = [admin("lab_spawn_enemy", type=h[0], x=h[1], y=h[2]) for h in c["hostiles"]]
        if late:
            if rec.get("rewind") is None: rec["rewind"] = {}
            rec["rewind"]["drops"] = (rec["rewind"].get("drops") or []) + late
        if A.rm_probe:   # investigation: the world as the trial sees it (class digits: 0 open, 1 liquid, 2 solid, 3 platform, 4 other) and the route planner's own route start -> goal
            rec["map"] = admin("lab_rm_classes", box=[sx - 34, sx + 34, sy - 14, sy + 8])
            if goal: rec["route"] = adm_try("lab_move_route", agent=aid, x0=sx, y0=sy, x1=gx, y1=gy)
            if A.rm_probe_box:
                bx0, bx1, by0, by1 = (sx - 12, sx + 12, sy - 5, sy + 6) if A.rm_probe_box == "start" else [int(v) for v in A.rm_probe_box.split(":")]
                pts = [[x, y] for y in range(by0, by1 + 1) for x in range(bx0, bx1 + 1)]
                rec["types"] = {"box": [bx0, bx1, by0, by1], "t": admin("lab_tiles", at=pts)}
        if c.get("hostile_on_air"):   # a hostile that comes on screen when the body is first in the air over a drop of min_drop rows or more: [type, dx, dy, min_drop]
            ha = c["hostile_on_air"]; hostile = True
            admin("lab_spawn_when_airborne", agent=aid, type=ha[0], dx=ha[1], dy=ha[2], min_drop=ha[3], any_col=bool(ha[4]) if len(ha) > 4 else False)
        events(tk, 0.05)
        admin("lab_move_track", agent=aid, start=True)
        t0 = time.time(); text = ""; ended = "timeout"; dbg = []; started = ""
        if c["call"].startswith("script:"):
            sname = c["call"][7:]
            r = tool(tk, "run_script", name=sname, args=c["args"], stop={"time_s": int(max_s)})
            started = json.dumps(r.get("result") if r.get("ok") else r.get("error"))[:300]
            if not r.get("ok"): ended = "refused"; text = started
            else:
                while time.time() - t0 < max_s + 8:
                    done = None
                    for e in events(tk, 2.0, ["script_done", "script_stuck", "script_cancelled", "script_died"]):
                        if e["kind"] in ("script_done", "script_stuck", "script_cancelled", "script_died"): done = e
                    if done: ended = done["kind"]; text = done.get("text", ""); break
                    if not hostile: admin("lab_clear_hostiles")
                else: tool(tk, "cancel_script")
        else:
            r = tool(tk, "body_" + c["call"], **c["args"]); started = json.dumps(r.get("result") if r.get("ok") else r.get("error"))[:300]
            if refused(r): ended = "refused"; text = started
            else:
                time.sleep(0.3); n = 0; lastpos = None; then = c.get("then"); fired = None
                while time.time() - t0 < max_s:
                    b = body(tk)
                    if then and fired is None and b.get("y") is not None and b["y"] + 1 - sy >= then.get("when_dy", 10**9):   # (dighold) a second call once the body is this many rows down (Ada's go_to mid-fall at 46:09)
                        fr = tool(tk, then["tool"], **then.get("args", {})); fired = {"t": round(time.time() - t0, 1), "at": [b.get("x"), b.get("y")], "r": json.dumps(fr.get("result") if fr.get("ok") else fr.get("error"))[:300]}; rec["then"] = fired
                        if then["tool"] == "run_script":
                            while time.time() - t0 < max_s + 8:
                                done = None
                                for e in events(tk, 1.0, ["script_done", "script_stuck", "script_cancelled", "script_died"]):
                                    if e["kind"] in ("script_done", "script_stuck", "script_cancelled", "script_died"): done = e
                                if done: fired["end"] = done.get("text", "")[:300]; break
                            ended = "then"; text = fired.get("end", ""); break
                        continue
                    if not b.get("busy"): ended = "done"; text = b.get("last_result", ""); break
                    time.sleep(0.1 if then else 0.5); n += 1
                    if n % 6 == 0:
                        if not hostile: admin("lab_clear_hostiles")
                        pos = (b.get("x"), b.get("y"))
                        if pos == lastpos and len(dbg) < 3:
                            d = adm_try("lab_move_debug", agent=aid)
                            if d: dbg.append({"t": round(time.time() - t0, 1), "pos": pos, "still": d.get("still"), "route": (d.get("route") or "")[:300]})
                        lastpos = pos
                else: tool(tk, "cancel_action"); time.sleep(0.3); text = body(tk).get("last_result", "")
        rec["secs"] = round(time.time() - t0, 1)
        time.sleep(A.rm_settle)   # (realgoto) the body settles before the tracker stops: a call that ended "arrived" in mid-fall died after the trial, unseen (d3 1:32:10, x3-knock on the old build)
        if c.get("hostile_on_air"): rec["air_spawn"] = adm_try("lab_spawn_when_airborne", status=True); admin("lab_spawn_when_airborne", off=True)
        rep = admin("lab_move_track", agent=aid, stop=True) or {}
        b = body(tk); fx, fy = b.get("x"), b.get("y"); feet_y = None if fy is None else fy + 1
        tol = 4 if c["call"].startswith("script:") else (int(c["args"].get("reach_tiles", 4)) + 1 if c["call"] == "go_near" else 2)
        reached = goal is not None and fx is not None and abs(fx - gx) <= tol and abs(feet_y - gy) <= tol
        time_stop = "stop condition: time limit" in (text or "")
        if c["call"] == "build_up": reached = feet_y is not None and sy - feet_y >= max(1, int(c["args"].get("tiles", 1)) - 1)
        if c["call"] == "script:climb_out": reached = feet_y is not None and ((goal and feet_y <= gy + 1) or (not goal and ended == "script_done" and not time_stop))
        if c["call"] in ("script:explore", "script:mine_until"): reached = ended == "script_done"   # these run to the time limit; a stuck or died end is the failure
        elif goal is None and c["call"] != "script:climb_out": reached = ended == "script_done" and not time_stop
        reached = bool(reached) and (rep.get("deaths") or 0) == 0
        rec.update({"end": [fx, feet_y], "reached": reached, "ended": ended, "text": (text or "")[:500], "started": started, "dbg": dbg})
        for kk in ("ticks", "path_tiles", "air_ticks", "wet_ticks", "lava_ticks", "falls", "fall_damage", "min_life", "deaths", "stuck_ticks", "stuck_spells", "stuck_max_ticks", "stuck_why", "jump_tiles", "max_feet_y", "travel", "plans", "progress", "climb_trace", "dig_trace", "switch_hits", "route_dbg", "move_trace", "fight_trace", "fight", "min_breath", "head_wet_ticks", "max_dive_ticks", "drown_hits", "drown_damage", "drown_deaths", "surfacings", "breath_log"):
            rec[kk] = rep.get(kk)
        rec["samples"] = rep.get("samples", [])[-30:]
        return rec
    finally:
        try: rec["restore"] = admin("lab_rm_restore")
        except Exception as e: rec["restore"] = str(e)[:100]


def e2e_realmove():
    out = os.path.join(A.out, "realmove_results.jsonl"); open(out, "w").close()
    admin("lab_set_pause_on", setting="none")
    w = admin("lab_rm_world"); note("realmove world " + json.dumps(w))
    cases, terr = rm_load(); cs = rm_pick(cases)
    if not cs: check("realmove: there are cases to replay", False, f"run {A.rm_run}"); return
    if w.get("name") != "AdaCmp": note(f"realmove: the loaded world is {w.get('name')}, the cases come from AdaCmp (set AL_WORLD)")
    note(f"realmove: {len(cs)} cases of {len(cases)} (run {A.rm_run or 'all'}), {sum(1 for c in cs if c['id'] in terr)} with terrain to rewind")
    s0 = cs[0]["start"]
    adm = admin("lab_move_setup", id="m1", x=s0[0], y=s0[1]); adm["id"] = "m1"; tk = adm["token"]; time.sleep(1.0)
    jump = None; n_ok = 0; n = 0
    for i, c in enumerate(cs):
        try:
            rec = rm_trial(tk, adm, c, terr, jump)
        except Exception as e:
            import traceback; traceback.print_exc(); log(f"REALMOVE {c['id']} threw {type(e).__name__}: {e}"); continue
        if jump is None and (rec.get("jump_tiles") or 0) > 0: jump = rec["jump_tiles"]
        with open(out, "a") as f: f.write(json.dumps(rec) + "\n")
        n += 1; n_ok += bool(rec.get("reached"))
        orc = (rec.get("oracle") or {}).get("label", "-")
        log(f"REALMOVE {i + 1}/{len(cs)} {c['id']} {c['call']} {rec['start']}->{rec['goal']} oracle={orc} reached={rec.get('reached')} ended={rec.get('ended')} {rec.get('secs')}s path={rec.get('path_tiles')} falls={rec.get('falls')} deaths={rec.get('deaths')} drowned={rec.get('drown_deaths')} breath_min={rec.get('min_breath')} dive={rec.get('max_dive_ticks')} surf={rec.get('surfacings')} stuck={rec.get('stuck_spells')} orig={c['outcome']} :: {(rec.get('text') or '')[:160]}")
    rows = [json.loads(l) for l in open(out)]
    note(f"realmove done: {len(rows)} trials, reached {n_ok}, deaths {sum((r.get('deaths') or 0) for r in rows)}, skipped {sum(1 for r in rows if r.get('ended') == 'skipped')}")
    check("realmove: every picked case ran to a record", len(rows) == len(cs), f"{len(rows)}/{len(cs)}")



def get_raw(path, token=None, timeout=60):
    """GET a path: (status, content type, bytes)."""
    req = urllib.request.Request(A.url + path, method="GET")
    if token: req.add_header("Authorization", "Bearer " + token)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r: return r.status, r.headers.get("Content-Type", ""), r.read()
    except urllib.error.HTTPError as e:
        return e.code, e.headers.get("Content-Type", ""), e.read()


def png_size(b):
    return (int.from_bytes(b[16:20], "big"), int.from_bytes(b[20:24], "big")) if b[:8] == b"\x89PNG\r\n\x1a\n" else None


def mission(say_agent=None, say_text=None):
    """Mission control (/mission): the page needs the admin token, the state lists every agent with its position, HP and read-outs, the chat feed carries say lines, the map and the crop are PNGs, and the experiment tools are refused unless the run turns experiment mode on (then each one acts and is logged as an operator intervention)."""
    c0, _, b0 = get_raw("/mission")
    c1, _, b1 = get_raw("/mission?token=wrong-" + A.admin[:4])
    c2, ct2, b2 = get_raw("/mission?token=" + A.admin)
    check("mission: the page is refused without the admin token (none, or a wrong one)", c0 == 401 and c1 == 401, f"{c0} {c1}")
    check("mission: /mission?token=ADMIN serves the page (HTML)", c2 == 200 and "text/html" in ct2 and b"Mission control" in b2 and b"mission_state" in b2, f"{c2} {ct2} {len(b2)} bytes")
    reg = admin("agents"); some_tok = reg[0]["token"] if reg else None
    if some_tok:
        ca, ra = call("/admin/mission_state", {}, some_tok)
        cm, _, _ = get_raw("/admin/mission_map", some_tok)
        check("mission: an agent token cannot read mission control (state or map)", ca == 401 and cm == 401, f"{ca} {cm}")
    st = admin("mission_state", chat_since=-1)
    ids = {a["id"] for a in reg}; got = {a["id"]: a for a in st.get("agents", [])}
    check("mission: the state lists every agent the registry has", ids == set(got) and len(ids) > 0, f"registry {sorted(ids)} state {sorted(got)}")
    bad = [i for i, a in got.items() if not (a.get("x") is not None and a.get("hp_max", 0) > 0 and a.get("color", "").startswith("#") and a.get("name"))]
    check("mission: each agent has a position, HP, a colour and a name", not bad, f"missing on {bad[:5]}")
    w = st.get("world", {})
    check("mission: the state has the world, the clock and the pause state", w.get("w", 0) > 0 and w.get("h", 0) > 0 and ":" in st.get("clock", "") and "paused" in st, json.dumps({k: st.get(k) for k in ("clock", "paused", "tick")}))
    if say_agent:
        a = got.get(say_agent, {})
        feed = [l["text"] for l in st.get("chat", [])]
        check("mission: an agent's say line is its last say and is in the chat feed", say_text in (a.get("say") or "") and any(say_text in t for t in feed), f"say {a.get('say')!r} feed tail {feed[-3:]}")
        nxt = st.get("chat_next", 0); st2 = admin("mission_state", chat_since=nxt)
        check("mission: the chat feed reads on from chat_next without repeats", all(l["n"] >= nxt for l in st2.get("chat", [])), str([l["n"] for l in st2.get("chat", [])][:5]))
    t0 = time.time(); cw, ctw, bw = get_raw("/admin/mission_map", A.admin); dt = time.time() - t0
    sz = png_size(bw)
    check("mission: the world map is a PNG about 1400 pixels wide or less", cw == 200 and "image/png" in ctw and sz is not None and 0 < sz[0] <= 1400, f"{cw} {ctw} {sz} {len(bw)} bytes {dt:.2f}s")
    st3 = admin("mission_state"); note(f"mission map: {sz} {len(bw)} bytes, {dt:.2f}s wall, map_ms {st3.get('map_ms')} on the game thread")
    ax = next(iter(got.values()))
    cc, _, bc = get_raw(f"/admin/mission_map?x={int(ax['x']) - 80}&y={int(ax['y']) - 45}&w=160&h=90", A.admin)
    check("mission: the follow crop is a PNG at one tile per pixel (160 x 90)", cc == 200 and png_size(bc) == (160, 90), f"{cc} {png_size(bc)}")
    exp = bool(st.get("experiment"))
    if not exp:
        cr, rr = call("/admin/mission_act", {"op": "pause"}, A.admin)
        check("mission: the experiment tools are refused when experiment mode is off", not rr.get("ok") and "experiment mode is off" in rr.get("error", ""), str(rr)[:200])
        return
    # experiment mode: each tool acts and is logged
    sx, sy = w["spawn"]
    bx, by = sx + 40, sy - 30
    r = admin("mission_act", op="tiles", x0=bx, y0=by, x1=bx + 4, y1=by + 2, item="Stone Block")
    check("mission experiment: place a box of tiles", r.get("placed", 0) >= 10, str(r))
    r = admin("mission_act", op="clear", x0=bx, y0=by, x1=bx + 4, y1=by + 2)
    check("mission experiment: clear the box", r.get("cleared", 0) >= 10, str(r))
    r = admin("mission_act", op="spawn", x=sx + 30, y=sy - 3, npc="Blue Slime", count=2)
    check("mission experiment: spawn an NPC by its shown name", r.get("spawned") == 2, str(r))
    r = admin("mission_act", op="say", text="Mission control test line.")
    check("mission experiment: a High Command line", r.get("lines") == 1, str(r))
    admin("mission_act", op="pause"); p1 = admin("mission_state")["paused"]; admin("mission_act", op="resume"); p2 = admin("mission_state")["paused"]
    check("mission experiment: pause and resume the world", p1 is True and p2 is False, f"{p1} {p2}")
    cr, rr = call("/admin/mission_act", {"op": "tiles", "x0": bx, "y0": by, "x1": bx + 500, "y1": by, "item": "Stone Block"}, A.admin)
    check("mission experiment: a box past the size limit is refused", not rr.get("ok"), str(rr)[:200])
    time.sleep(1.5)
    ops = []
    for root, _, files in os.walk(os.path.join(A.out, "out")):
        if "run.jsonl" in files:
            with open(os.path.join(root, "run.jsonl")) as f: ops += [json.loads(l) for l in f if '"t":"op"' in l]
    kinds = [o.get("op") for o in ops]
    check("mission experiment: every intervention is in run.jsonl as an operator line with tick and time", all(k in kinds for k in ("tiles", "clear", "spawn", "say", "pause", "resume")) and all("tick" in o and "utc" in o for o in ops), str(kinds))


def mission_scene():
    """AL_ONLY_MISSION: three agent bodies doing different things, then mission(); --mission-shot DIR screenshots the page with Chromium."""
    toks = {}
    for i, (aid, nm) in enumerate([("m1", "Pvt. Ada"), ("m2", "Pvt. Montiago"), ("m3", "Pvt. Calypso")]):
        r = admin("spawn_agent", id=aid, name=nm, start_kit=True); toks[aid] = r["token"]
    time.sleep(1.0)
    tool(toks["m1"], "run_script", name="explore", args={"direction": "W"})
    tool(toks["m2"], "run_script", name="explore", args={"direction": "E"})
    tool(toks["m3"], "run_script", name="gather", args={"what": "wood", "count": 20})
    tool(toks["m1"], "say", text="Heading west to look for caves.")
    tool(toks["m2"], "say", text="East for me. Shout if you find ore.")
    time.sleep(1.0)
    tool(toks["m3"], "say", text="I'll chop wood near spawn.")
    time.sleep(1.0)
    mission("m3", "chop wood")
    time.sleep(max(0, A.mission_hold))
    if A.mission_shot:
        import subprocess
        here = os.path.dirname(os.path.abspath(__file__))
        r = subprocess.run(["node", os.path.join(here, "mission_shot.js"), A.url, A.admin, A.mission_shot], capture_output=True, text=True, timeout=180)
        note("mission screenshots: " + (r.stdout + r.stderr).strip()[-600:])
        check("mission: the page loads in Chromium with no page errors and shows every agent", r.returncode == 0, (r.stdout + r.stderr).strip()[-300:])


def main():
    for _ in range(60):
        try:
            code, h = call("/health")
            if code == 200: break
        except Exception as e: code, h = 0, {"error": str(e)}
        time.sleep(0.5)
    check("health answers on loopback", code == 200 and h.get("ok"), str(h))
    if A.only_sys:
        setup = admin("lab_setup", agents=10, real_last=True); toks = {a["id"]: a["token"] for a in setup["agents"]}; time.sleep(1.0)
        try: sys_stub(toks, setup)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("sys stub checks completed", False, f"{type(e).__name__}: {e}")
        try:
            adm = admin("lab_real_setup"); time.sleep(1.0); e2e_sys(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("sys e2e checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_mission:
        try: mission_scene()
        except Exception as e:
            import traceback; traceback.print_exc()
            check("mission checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_sp:
        spmode(); log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_coop:
        coop(); log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_agentfix:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_agentfix(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("agentfix checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_respawn:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_respawn(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("respawn checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_craft:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_craft(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("craft checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_input:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_input(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("input checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_player:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_player(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("player checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_move:
        e2e_move(); log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_overlap:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_overlap(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("overlap checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_parity2:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_parity2(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("parity2 checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_realmove:
        try: e2e_realmove()
        except Exception as e:
            import traceback; traceback.print_exc()
            check("realmove checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_placefix:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_placefix(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("placefix checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_mine:
        adm = admin("lab_real_setup"); time.sleep(1.0)
        try: e2e_mine(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("mine checks completed", False, f"{type(e).__name__}: {e}")
        try: e2e_peek(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("peek checks completed", False, f"{type(e).__name__}: {e}")
        try: e2e_pickup(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("pickup checks completed", False, f"{type(e).__name__}: {e}")
        try: e2e_fx(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("fx checks completed", False, f"{type(e).__name__}: {e}")
        try: e2e_wormhole(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("wormhole checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_e2e:
        e2e(); log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_store:
        try: e2e_store()
        except Exception as e:
            import traceback; traceback.print_exc()
            check("store checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    if A.only_companion:
        setup = admin("lab_setup", agents=10, real_last=True); toks = {a["id"]: a["token"] for a in setup["agents"]}; time.sleep(1.0)
        try: companion(toks, setup)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("companion checks completed", False, f"{type(e).__name__}: {e}")
        try:
            adm = admin("lab_real_setup"); time.sleep(1.0); e2e_companion(adm["token"], adm)
        except Exception as e:
            import traceback; traceback.print_exc()
            check("companion detour checks completed", False, f"{type(e).__name__}: {e}")
        log(f"self-check pass={PASS} fail={FAIL}"); return
    setup = admin("lab_setup", agents=10, real_last=True)
    toks = {a["id"]: a["token"] for a in setup["agents"]}
    note(f"scene {json.dumps({k: setup[k] for k in ('cx', 'floor_y', 'copper', 'chest', 'silver')})}; {len(toks)} agents")
    a1 = toks["a1"]
    time.sleep(1.0)

    # ---- tools list and the generic body pass-through
    code, tl = call("/tools", None, a1)
    names = [t["name"] for t in tl.get("result", [])]
    want = ["status", "look", "say", "read_chat", "set_tactics", "run_script", "cancel_script", "wait_for_event", "body_go_to", "body_mine", "body_place", "body_open_chest", "body_take_from_chest", "body_put_in_chest", "body_use_item", "body_craft", "body_buy", "body_sell", "body_equip", "body_go_near", "body_close_chest"]
    check("tool list has every tool and a body_* pass-through per body action", all(w in names for w in want), "missing " + str([w for w in want if w not in names]))

    # ---- status: lit ore and the chest seen, the sealed silver pocket not
    st = tool(a1, "status")
    s = st.get("result", {})
    with open(os.path.join(A.out, "status_a1.json"), "w") as f: json.dump(s, f, indent=1)
    notable = s.get("screen", {}).get("notable", [])
    kinds = {(n["kind"], n["name"]) for n in notable}
    check("status sees the lit copper ore", ("ore", "Copper Ore") in kinds, str(sorted(kinds)))
    chest = [n for n in notable if n["kind"] == "chest"]
    check("status sees the nearby chest with its index", bool(chest) and any(len(p) == 3 and p[2] == setup["chest"][2] for p in chest[0]["nearest"]), str(chest))
    check("status does NOT see the silver ore sealed in an unlit pocket", not any(n["name"] == "Silver Ore" for n in notable) and "Silver" not in s.get("text", ""), str(sorted(kinds)))
    check("status text is compact", 0 < len(s.get("text", "")) < 3000, f"{len(s.get('text', ''))} chars")
    note("status text a1:\n" + s.get("text", ""))

    # ---- look: a PNG of the screen
    lk = tool(a1, "look").get("result", {})
    png = base64.b64decode(lk.get("png_base64", "")) if lk.get("png_base64") else b""
    if png: open(os.path.join(A.out, "look_a1.png"), "wb").write(png)
    check("look returns a PNG of the screen", png[:8] == b"\x89PNG\r\n\x1a\n" and len(png) > 200, f"{len(png)} bytes")
    # ---- look: the coordinate grid (default view, a zoomed spot, a bad pairing)
    me = lk.get("you") or [0, 0]
    check("look grid: the default view names the origin, your tile, the pixels per tile, a legend of tile types and a text for it", isinstance(lk.get("origin"), list) and lk.get("px_per_tile", 0) >= 8 and isinstance(lk.get("tiles"), list) and len(lk["tiles"]) > 0 and bool(lk.get("text")), f"origin {lk.get('origin')} you {lk.get('you')} px {lk.get('px_per_tile')} kinds {lk.get('kinds_in_view')}")
    check("look grid: the image is a sane size (under 150 KB and 2000 px a side)", 0 < lk.get("png_bytes", 0) < 150000 and max(lk.get("image_px", [9999, 9999])) <= 2000, f"{lk.get('png_bytes')} bytes {lk.get('image_px')}")
    zm = tool(a1, "look", x=me[0], y=me[1], w=24, h=14).get("result", {})
    zpng = base64.b64decode(zm.get("png_base64", "")) if zm.get("png_base64") else b""
    if zpng: open(os.path.join(A.out, "look_a1_zoom.png"), "wb").write(zpng)
    check("look grid: x, y, w, h look at one spot (24 x 14 tiles centred on x,y, larger pixels per tile)", zm.get("width_tiles") == 24 and zm.get("height_tiles") == 14 and zm.get("origin") == [me[0] - 12, me[1] - 7] and zm.get("px_per_tile", 0) > lk.get("px_per_tile", 99), f"{zm.get('origin')} {zm.get('width_tiles')}x{zm.get('height_tiles')} px {zm.get('px_per_tile')} bytes {len(zpng)}")
    note(f"look sizes: default {lk.get('png_bytes')} bytes {lk.get('image_px')} at {lk.get('px_per_tile')} px/tile; zoom {len(zpng)} bytes {zm.get('image_px')} at {zm.get('px_per_tile')} px/tile; legend {[t['name'] for t in lk.get('tiles', [])][:8]}")
    badlk = tool(a1, "look", x=5)
    check("look grid: x without y is refused saying to give both", "both x and y" in json.dumps(badlk), str(badlk)[:200])
    mm = tool(a1, "look", what="minimap").get("result", {}).get("minimap", "")
    check("look minimap is a character map with the body", "@" in mm and "#" in mm, mm[:80])

    # ---- tokens isolate agents
    c1, r1 = call("/tool/status", {}, "not-a-token")
    check("an unknown token is refused", c1 == 401 and not r1.get("ok"), str(c1))
    c2, r2 = call("/admin/pause", {}, a1)
    check("an agent token cannot use admin controls", c2 == 401, str(c2))
    s2 = tool(toks["a2"], "status").get("result", {})
    check("each token names its own body", s.get("agent") == "a1" and s2.get("agent") == "a2" and s.get("name") != s2.get("name"), f"{s.get('agent')} {s2.get('agent')}")
    events(toks["a2"]); events(a1)
    admin("emit", agent="a2", kind="test_private", text="for a2 only")
    e1 = events(a1, 0.5); e2 = events(toks["a2"], 0.5)
    check("an agent never receives another agent's events", not any(e["kind"] == "test_private" for e in e1) and any(e["kind"] == "test_private" for e in e2), f"a1 {[e['kind'] for e in e1]} a2 {[e['kind'] for e in e2]}")
    br = tool(a1, "body_go_near", tile=[setup["cx"] - 30 + 6, setup["floor_y"] - 2], reach_tiles=2)
    time.sleep(1.0)
    p2a = s2["body"]["x"]; p2b = tool(toks["a2"], "status")["result"]["body"]["x"]
    check("a body action moves only the caller's body", br.get("ok") and p2a == p2b, f"{br} a2 x {p2a}->{p2b}")

    # ---- wake rules: a kind outside them queues without waking
    a8 = toks["a8"]; events(a8)
    tool(a8, "wake_rules", kinds=["hit"])
    admin("emit", agent="a8", kind="test_quiet", text="not worth waking for")
    t = time.time(); q = events_rules(a8, 2.0); dt = time.time() - t
    tool(a8, "wake_rules", kinds=[])
    check("wake_rules: an event outside the agent's wake kinds is queued, not woken for", dt > 1.5 and any(e["kind"] == "test_quiet" for e in q), f"{dt:.2f}s {[e['kind'] for e in q]}")

    # ---- chat
    events(toks["a2"])
    tool(a1, "say", text="@a2 copper here, come dig")
    time.sleep(0.5)
    e2 = events(toks["a2"], 2, ["chat"])
    rc = tool(toks["a2"], "read_chat").get("result", {}).get("lines", [])
    check("chat addressed to an agent wakes it and shows in read_chat", any(e["kind"] == "chat" and "copper here" in e["text"] for e in e2) and any("copper here" in l for l in rc), f"{[e['text'] for e in e2]} {rc[-2:]}")
    try: mission("a1", "copper here")
    except Exception as e:
        import traceback; traceback.print_exc()
        check("mission checks completed", False, f"{type(e).__name__}: {e}")

    # ---- pause, step, resume
    admin("pause", reason="lab")
    t0 = admin("state")["tick"]; time.sleep(1.5); t1 = admin("state")["tick"]
    sp = tool(toks["a3"], "status")
    check("pause freezes the world clock and status still answers", t1 == t0 and sp.get("ok") and sp["result"].get("world_paused") is True, f"tick {t0}->{t1}")
    admin("step", n=10); time.sleep(1.0); t2 = admin("state")["tick"]
    check("step advances a paused world by exactly N ticks", t2 == t1 + 10, f"tick {t1}->{t2}")
    admin("resume"); time.sleep(1.5); t3 = admin("state")["tick"]
    check("resume lets the world run again", t3 > t2 + 30, f"tick {t2}->{t3}")
    st_ = admin("state"); note(f"loop: natural ticks {st_['natural_ticks']}, self-stepped {st_['self_ticks']}, paused passes {st_['paused_passes']}, loop passes {st_['loop_passes']}")

    # ---- wait_for_event wakes on a hit
    a3 = toks["a3"]; admin("lab_heal"); time.sleep(0.3); events(a3)
    got = {}
    def waiter():
        t = time.time(); got["ev"] = events(a3, 20, ["hit"]); got["dt"] = time.time() - t
    th = threading.Thread(target=waiter); th.start(); time.sleep(1.0)
    admin("lab_hurt", agent="a3", damage=20)
    th.join(30)
    hits = [e for e in got.get("ev", []) if e["kind"] == "hit"]
    check("wait_for_event wakes on a hit", bool(hits) and got["dt"] < 6, f"{got.get('dt', 0):.2f}s {[e['text'] for e in got.get('ev', [])]}")

    # ---- freeze-frame: hp_low pauses the world until the agent answers
    a4 = toks["a4"]; events(a4)
    admin("lab_hurt", agent="a4", damage=10000)
    ev = events(a4, 10, ["hp_low"])
    low = [e for e in ev if e["kind"] == "hp_low"]
    ps = admin("state")
    tA = ps["tick"]; time.sleep(1.0); tB = admin("state")["tick"]
    check("a flagged event (hp_low) freezes the world for the agent", bool(low) and low[0].get("world_paused") and ps["paused"] and tA == tB, f"{low} paused={ps['paused']} tick {tA}->{tB}")
    tool(a4, "resume"); time.sleep(1.0); ps2 = admin("state")
    check("the agent's answer (resume) lets the world run", not ps2["paused"] and ps2["tick"] > tB, str(ps2))
    admin("lab_heal")

    # ---- standing tactics: heal_below drinks a carried potion through the body
    a7 = toks["a7"]; admin("lab_heal"); admin("lab_give", agent="a7", item=28, count=3)  # Lesser Healing Potion
    tr = tool(a7, "set_tactics", heal_below=50, flee=False)
    admin("lab_hurt", agent="a7", damage=75); time.sleep(1.5)
    hp7 = tool(a7, "status")["result"]["body"]
    check("set_tactics heal_below drinks a healing potion when HP drops under it", tr.get("ok") and hp7["hp"] > 25 and any("Potion Sickness" in b for b in hp7.get("buffs", [])), f"{tr.get('result')} -> {hp7}")
    admin("lab_heal")

    # ---- mine_until copper 10 with the stub body
    events(a1)
    rs = tool(a1, "run_script", name="mine_until", args={"item": "copper", "count": 10}, stop={"time_s": 240})
    check("run_script accepts mine_until", rs.get("ok"), str(rs))
    prog, done, t = [], None, time.time()
    while time.time() - t < 150 and done is None:
        for e in events(a1, 10, ["script_done", "script_stuck", "script_progress"]):
            if e["kind"] == "script_progress": prog.append(e)
            if e["kind"] in ("script_done", "script_stuck"): done = e
    note(f"mine_until: {len(prog)} progress events ({'; '.join(e['text'] for e in prog[:3])}); end: {done and done['text']}")
    check("mine_until reports progress events", len(prog) >= 1, str(len(prog)))
    check("mine_until finishes with a done event once the bag holds 10 copper", done is not None and done["kind"] == "script_done" and "10" in done["text"], str(done))
    inv = tool(a1, "status")["result"].get("inventory", {}).get("items", [])
    check("the bag holds the copper", any(i.startswith("Copper Ore x1") for i in inv), str(inv))

    # ---- explore (cave) and its stop conditions on a stub body
    a5 = toks["a5"]; events(a5)
    tool(a5, "run_script", name="explore", args={"direction": "W", "loot_chests": True, "loot_pots": True}, stop={"time_s": 10})
    d5 = None; t = time.time()
    while time.time() - t < 60 and d5 is None:
        for e in events(a5, 10, ["script_done", "script_stuck"]):
            if e["kind"] in ("script_done", "script_stuck"): d5 = e
    note(f"explore W on a5: {d5 and d5['text']}")
    check("explore runs and stops on its time limit", d5 is not None and "time limit" in d5["text"], str(d5))
    ev1 = [e["kind"] for e in events(a1, 0.3)]

    # ---- the companion checks (finds, people, emotes, check-in, quick chat, the prompt)
    try: companion(toks, setup)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("companion checks completed", False, f"{type(e).__name__}: {e}")

    # ---- agentsys: timers, bounds, stopping, chat splitting, UTF-8
    try: sys_stub(toks, setup)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("sys stub checks completed", False, f"{type(e).__name__}: {e}")

    # ---- the MCP wrapper a Claude Code session loads (stdio JSON-RPC)
    import subprocess
    env = dict(os.environ, LEVY_AGENT_URL=A.url, LEVY_AGENT_TOKEN=toks["a6"])
    mcp = subprocess.Popen([sys.executable, "-I", os.path.join(os.path.dirname(os.path.abspath(__file__)), "levy_agent_mcp.py")], stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True, env=env)
    def rpc(i, method, params=None):
        mcp.stdin.write(json.dumps({"jsonrpc": "2.0", "id": i, "method": method, "params": params or {}}) + "\n"); mcp.stdin.flush()
        return json.loads(mcp.stdout.readline())
    ini = rpc(1, "initialize", {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "lab", "version": "0"}})
    mcp.stdin.write(json.dumps({"jsonrpc": "2.0", "method": "notifications/initialized"}) + "\n"); mcp.stdin.flush()
    tl2 = rpc(2, "tools/list")
    stc = rpc(3, "tools/call", {"name": "status", "arguments": {}})
    lkc = rpc(4, "tools/call", {"name": "look", "arguments": {}})
    bad = rpc(5, "tools/call", {"name": "body_mine", "arguments": {"tile": [1, 1]}})
    mcp.stdin.close(); mcp.wait(5)
    mtools = [t["name"] for t in tl2.get("result", {}).get("tools", [])]
    st_text = stc.get("result", {}).get("content", [{}])[0].get("text", "")
    check("the MCP wrapper speaks MCP: initialize, tools/list from the game, status as text, look as an image, a refusal as an error result",
          ini.get("result", {}).get("protocolVersion") == "2025-06-18" and "wait_for_event" in mtools and "body_go_to" in mtools and "Pvt. Agent6" in st_text
          and lkc.get("result", {}).get("content", [{}])[0].get("type") == "image" and (bad.get("result", {}).get("isError") or "ok\":false" in json.dumps(bad)),
          f"{len(mtools)} tools; status '{st_text[:60]}'; look {lkc.get('result', {}).get('content', [{}])[0].get('type')}; bad {json.dumps(bad)[:160]}")

    # ---- 10 agents: status latency and the scan's cost
    lat, srv = [], []
    for rnd in range(3):
        for i in range(1, 11):
            t = time.time(); r = tool(toks[f"a{i}"], "status"); lat.append((time.time() - t) * 1000); srv.append(r.get("ms", 0))
    par = []
    def one(i):
        t = time.time(); tool(toks[f"a{i}"], "status"); par.append((time.time() - t) * 1000)
    ths = [threading.Thread(target=one, args=(i,)) for i in range(1, 11)]
    t = time.time(); [x.start() for x in ths]; [x.join() for x in ths]; wall = (time.time() - t) * 1000
    lat.sort(); p95 = lat[int(len(lat) * 0.95) - 1]
    note(f"status x30 sequential: median {statistics.median(lat):.1f} ms, p95 {p95:.1f} ms, max {lat[-1]:.1f} ms; 10 at once: all back in {wall:.1f} ms (slowest {max(par):.1f} ms)")
    check("10 agents' status calls stay under budget (p95 < 100 ms each, 10 at once < 400 ms)", p95 < 100 and wall < 400, f"p95 {p95:.1f} wall {wall:.1f}")
    perf = admin("lab_perf", ticks=300)
    note("perf " + json.dumps(perf))
    over = perf["tick_ms_with_agents"] - perf["tick_ms_without"]
    # budget: the scan's average under 1 ms per world tick (6% of a 16.7 ms frame), 99% of scanning ticks under 8 ms; the single worst tick is reported (a shared, loaded box puts stray spikes in it)
    check("the shared scan with 10 agents costs under 1 ms per tick on average and 99% of its ticks stay under 8 ms (ticks with a garbage collection apart)", perf["scan_ms_per_tick"] < 1.0 and perf["scan_ms_p99_tick"] < 8 and over < 2.0,
          f"scan {perf['scan_ms_per_tick']} ms/tick, scanning ticks p50 {perf['scan_ms_p50_tick']} / p99 {perf['scan_ms_p99_tick']} ms of {perf['scan_ticks_sampled']}, worst {perf['scan_ms_max_tick']} ms ({perf.get('scan_max_tick_what')}), worst with a GC {perf.get('scan_ms_max_tick_with_gc')} ms, full pass {perf['full_pass_ms']} ms, tick +{over:.3f} ms")

    # ---- the real body, when this build has one (agentbody merged): its own actions appear as tools and a body action runs
    real = [a for a in setup["agents"] if a.get("real_body")]
    if real:
        rt = real[0]["token"]
        code, tlr = call("/tools", None, rt)
        rnames = [t["name"] for t in tlr.get("result", [])]
        extra = [n for n in rnames if n.startswith("body_") and n not in want and n != "body_actions"]
        s0 = tool(rt, "status")["result"]["body"]
        gr = tool(rt, "body_go_to", tile=[s0["x"] + 2, s0["y"] + 1])
        time.sleep(4)
        s1 = tool(rt, "status")["result"]["body"]
        note(f"real body {real[0]['id']}: extra body tools {extra}; go_to {gr.get('result')}; x {s0['x']} -> {s1['x']}; last {s1.get('last_result')}")
        check("with the real body, its extra actions are tools (no property getters) and body_go_to moves it", len(extra) > 0 and not any("get_" in n for n in rnames) and gr.get("ok") and gr["result"].get("ok") and (s1["x"] != s0["x"] or "arrived" in str(s1.get("last_result"))), f"{extra} {gr} {s0['x']}->{s1['x']}")
    else:
        note("no real agent body in this build (the body builder's code is not merged): real-body checks skipped")

    # ---- END TO END on the real body, through the HTTP link, as an agent plays: spawn, mine script, chest, dig, build script, housing, status
    try:
        e2e()
    except Exception as e:
        import traceback; traceback.print_exc()
        check("end-to-end run on the real body completed", False, f"{type(e).__name__}: {e}")

    try: e2e_store()
    except Exception as e:
        import traceback; traceback.print_exc()
        check("store checks completed", False, f"{type(e).__name__}: {e}")

    # ---- recording
    mp = admin("map_snapshot", scale=4)
    ok_map = mp.get("path") and os.path.exists(mp["path"]) and open(mp["path"], "rb").read(8) == b"\x89PNG\r\n\x1a\n"
    check("a world map snapshot PNG is written on request", bool(ok_map), str(mp))
    runs = os.path.join(A.out, "out"); rj = None
    for d in sorted(os.listdir(runs)) if os.path.isdir(runs) else []:
        if os.path.exists(os.path.join(runs, d, "run.jsonl")): rj = os.path.join(runs, d, "run.jsonl")
    types = {}
    if rj:
        for line in open(rj):
            try: o = json.loads(line); types[o["t"]] = types.get(o["t"], 0) + 1
            except Exception: pass
    note(f"run.jsonl {rj}: {types}")
    check("the run log has samples, events, decisions, chat and maps", all(types.get(k, 0) > 0 for k in ("header", "s", "e", "d", "c", "m")), str(types))
    allk = [e["kind"] for e in events(a1, 0.3)]
    try: spmode()
    except Exception as e:
        import traceback; traceback.print_exc()
        check("sp checks completed", False, f"{type(e).__name__}: {e}")
    try: agent_looks()
    except Exception as e:
        import traceback; traceback.print_exc()
        check("look checks completed", False, f"{type(e).__name__}: {e}")
    try: agent_voice()
    except Exception as e:
        import traceback; traceback.print_exc()
        check("voice checks completed", False, f"{type(e).__name__}: {e}")
    coop()
    log(f"self-check pass={PASS} fail={FAIL}")


try:
    main()
except Exception as e:
    import traceback; traceback.print_exc()
    FAIL += 1
    log(f"FAIL client threw {type(e).__name__}: {e}")
    log(f"self-check pass={PASS} fail={FAIL}")
