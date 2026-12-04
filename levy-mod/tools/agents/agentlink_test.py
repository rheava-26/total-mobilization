#!/usr/bin/env python3
"""[AgentLink] lab client: drives a Levy agent-mode server over its HTTP link and logs PASS/FAIL lines into the server log.

    agentlink_test.py --url http://127.0.0.1:9330 --admin ADMIN_TOKEN --out RUN_DIR

Run by agentlink_lab.sh. Standard library only.
"""
import argparse, base64, json, os, statistics, sys, threading, time, urllib.error, urllib.request

P = argparse.ArgumentParser()
P.add_argument("--url", required=True); P.add_argument("--admin", required=True); P.add_argument("--out", required=True)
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


def main():
    for _ in range(60):
        try:
            code, h = call("/health")
            if code == 200: break
        except Exception as e: code, h = 0, {"error": str(e)}
        time.sleep(0.5)
    check("health answers on loopback", code == 200 and h.get("ok"), str(h))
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
        check("with the real body, its extra actions are tools (no property getters) and body_go_to moves it", len(extra) > 0 and not any("get_" in n for n in rnames) and gr.get("ok") and gr["result"].get("ok") and s1["x"] != s0["x"], f"{extra} {gr} {s0['x']}->{s1['x']}")
    else:
        note("no real agent body in this build (the body builder's code is not merged): real-body checks skipped")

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
