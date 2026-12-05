#!/usr/bin/env python3
"""[AgentLink] lab client: drives a Levy agent-mode server over its HTTP link and logs PASS/FAIL lines into the server log.

    agentlink_test.py --url http://127.0.0.1:9330 --admin ADMIN_TOKEN --out RUN_DIR

Run by agentlink_lab.sh. Standard library only.
"""
import argparse, base64, json, os, statistics, sys, threading, time, urllib.error, urllib.request

P = argparse.ArgumentParser()
P.add_argument("--only-e2e", action="store_true"); P.add_argument("--url", required=True); P.add_argument("--admin", required=True); P.add_argument("--out", required=True)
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
    ev, r = run_to_end(tk, "mine_until", {"item": "Copper Ore", "count": 4}, {"time_s": 150})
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
    try:
        e2e_queue(tk, adm)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("queue checks completed", False, f"{type(e).__name__}: {e}")
    try:
        e2e_unattended(tk)
    except Exception as e:
        import traceback; traceback.print_exc()
        check("unattended pause checks completed", False, f"{type(e).__name__}: {e}")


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
    check("tooling: away from the bench the recipe shows the station NOT in reach and the craft is refused naming it", "Work Bench (NOT in reach)" in far and cf["result"].get("ok") is False and "Work Bench" in cf["result"]["reason"], f"{far[:200]} | {cf['result']}")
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
    gu, bg = go(tk, sc["top_x"], y0 - 1, 60)
    note(f"tooling pit: in at y {bp['y']}; go_to out: {gu.get('result')} last {bg.get('last_result')}")
    check("tooling: go_to out of a pit nine tiles deep is refused with body_build_up named", bp["y"] >= y0 + 6 and "body_build_up" in str(bg.get("last_result")), f"y={bp['y']} {bg.get('last_result')}")
    cp = tool(tk, "body_craft", item="Wood Platform", times=6); plat = bag_count(tk, "Wood Platform")
    bu = tool(tk, "body_build_up", tiles=bp["y"] - (y0 - 1)); bb = wait_idle(tk, 90)
    note(f"tooling craft platforms: {cp.get('result')} ({plat}); build_up: {bu.get('result')} -> y {bb['y']} last {bb.get('last_result')}; platforms left {bag_count(tk, 'Wood Platform')}")
    check("tooling: it crafts platforms from wood and builds up out of the pit (a real pillar of platforms, climbed)", plat >= 12 and bb["y"] <= y0 and bag_count(tk, "Wood Platform") < plat, f"{plat} y={bb['y']} {bb.get('last_result')}")
    # ---- the wait cap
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
    check("queue: a refused step ends the queue with that step's reason, and the steps that did not run are listed", st.get("status") == "stuck" and st.get("failed_step") == 2 and st.get("steps_not_run") == 3 and len(st.get("remaining", [])) == 3 and st.get("failed_reason"), json.dumps(st)[:400])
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


def main():
    for _ in range(60):
        try:
            code, h = call("/health")
            if code == 200: break
        except Exception as e: code, h = 0, {"error": str(e)}
        time.sleep(0.5)
    check("health answers on loopback", code == 200 and h.get("ok"), str(h))
    if A.only_e2e:
        e2e(); log(f"self-check pass={PASS} fail={FAIL}"); return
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
    log(f"self-check pass={PASS} fail={FAIL}")


try:
    main()
except Exception as e:
    import traceback; traceback.print_exc()
    FAIL += 1
    log(f"FAIL client threw {type(e).__name__}: {e}")
    log(f"self-check pass={PASS} fail={FAIL}")
