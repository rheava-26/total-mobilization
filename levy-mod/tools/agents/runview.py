#!/usr/bin/env python3
"""Agent run viewer builder: turns an agent run folder into a static replay page that follows the agent (view.html + data/ + maps/).

    runview.py RUN_DIR                       build RUN_DIR/replay/view.html (open it in a browser; it works from the folder, offline)
    runview.py RUN_DIR --out DIR             build into DIR instead
    runview.py RUN_DIR --stream agent.stdout add the model's own text between tool calls (thought bubbles); found by itself at RUN_DIR/agent.stdout or
                                             RUN_DIR/../../agent/agent.stdout when not given
    runview.py RUN_DIR --text                highlights only (deaths, bosses, finds, script ends, chat)
    runview.py RUN_DIR --names names.json    item / npc / projectile / buff names of this run (from /admin/names); default: RUN_DIR/names.json, then the
                                             vanilla table next to this script

Inputs: run.jsonl (header, s samples, d decisions, e events, c chat, m map snapshots), maps/*.png, notes/*.txt, view.jsonl (the close-up record of runs made
after the view recorder: tile chunks, light, seen cells, entities, inventory; older runs do not have it and open on the coarse world map instead).
Output: view.html (the viewer, viewer/viewer.html with the data tags filled in), data/*.js (gzip + base64 parts the page unpacks itself), maps/ (a thinned,
palette-quantised set of the world map snapshots). Standard library, plus Pillow for the maps when it is installed. See tools/agents/viewer/FORMAT.md.
"""
import argparse, base64, bisect, collections, gzip, json, os, re, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
VIEWER = os.path.join(HERE, "viewer", "viewer.html")
VANILLA = os.path.join(HERE, "viewer", "names_vanilla.json")
TPS = 60
HIGHLIGHT = {"death", "respawn", "boss_seen", "chest_found", "crystal_found", "altar_found", "orb_found", "script_done", "script_stuck", "hp_low", "event_start", "event_end"}
COMBAT_EV = {"enemy_seen", "hit", "hp_low", "boss_seen", "death"}
STATIONS = re.compile(r"work ?bench|furnace|anvil|forge|loom|sawmill|kiln|alchemy|cooking|crafting|table|bookcase|chest|altar|fabricator|workstation|extractinator|campfire|bed\b|piano|dresser|keg|tinkerer", re.I)


def load(run):
    rows = []
    with open(os.path.join(run, "run.jsonl"), encoding="utf-8", errors="replace") as f:
        for line in f:
            try: rows.append(json.loads(line))
            except Exception: pass
    return rows


def hms(tick):
    s = int(tick) // 60
    return f"{s // 3600}:{s // 60 % 60:02d}:{s % 60:02d}"


def highlights(rows):
    out = []
    for r in rows:
        t = r.get("t")
        if t == "e" and (r.get("kind") in HIGHLIGHT or r.get("world_paused")):
            out.append((r.get("tick", 0), f"{r.get('agent')}: [{r.get('kind')}] {r.get('text')}" + (" (froze the world)" if r.get("world_paused") else "")))
        elif t == "c":
            out.append((r.get("tick", 0), f"chat {r.get('text')}"))
        elif t == "d" and r.get("tool") in ("run_script", "say", "set_tactics"):
            out.append((r.get("tick", 0), f"{r.get('agent')} decided {r.get('tool')} {json.dumps(r.get('args'))[:160]}"))
    return sorted(out, key=lambda x: x[0])


# ------------------------------------------------------------------------------------------------ names
class Names:
    def __init__(self, run, names_path=None, view_names=None):
        self.t = {"item": {}, "npc": {}, "proj": {}, "buff": {}}
        for p in (VANILLA, names_path or os.path.join(run, "names.json")):
            if p and os.path.exists(p):
                try:
                    d = json.load(open(p, encoding="utf-8"))
                    for k in self.t: self.t[k].update({str(a): b for a, b in (d.get(k) or {}).items()})
                except Exception as e: print("names:", p, e, file=sys.stderr)
        for k, v in (view_names or {}).items():
            if k in self.t: self.t[k].update({str(a): b for a, b in v.items()})
        self.by_name = {v.lower(): int(k) for k, v in self.t["item"].items() if k.isdigit()}

    def item(self, i):
        try: return self.t["item"].get(str(int(i))) or f"item #{int(i)}"
        except Exception: return str(i)


# ------------------------------------------------------------------------------------------------ small text helpers
TAG = re.compile(r"\[(?:c|n|i|g|a|npcsprite|itemsprite)(?:/[^:\]]*)?:([^\]]*)\]")


def strip_tags(s):
    return TAG.sub(lambda m: m.group(1), s or "")


def parse_result(r):
    """(ok, reason, obj) of a decision's result string (cut to 400 chars by the recorder, so a regex backs up the JSON parse)."""
    if r is None: return None, "", None
    if isinstance(r, (dict, list)): obj = r
    else:
        obj = None
        try: obj = json.loads(r)
        except Exception: pass
    ok = reason = None
    if isinstance(obj, dict):
        ok = obj.get("ok"); reason = obj.get("reason") or obj.get("error") or obj.get("note")
    else:
        s = str(r)
        m = re.search(r'"ok":\s*(true|false)', s)
        if m: ok = m.group(1) == "true"
        m = re.search(r'"(?:reason|error)":\s*"((?:[^"\\]|\\.)*)"', s)
        if m: reason = m.group(1).replace('\\"', '"')
    return ok, (reason or ""), obj


def short(s, n=140):
    s = re.sub(r"\s+", " ", str(s)).strip()
    return s if len(s) <= n else s[: n - 1] + "…"


def xy(args, key="tile"):
    t = (args or {}).get(key)
    if isinstance(t, (list, tuple)) and len(t) >= 2: return f"{t[0]}, {t[1]}"
    if isinstance(args, dict) and "x" in args and "y" in args: return f"{args['x']}, {args['y']}"
    return None


def clean_reason(r):
    r = re.sub(r"\s*\(?\d+,\s*\d+\)?:?", lambda m: m.group(0), r)
    r = r.strip().rstrip(".")
    r = re.sub(r"^nothing to mine at \(\d+,\d+\): ", "nothing to mine: ", r)
    return r[:1].lower() + r[1:] if r else r


def count_steps(args):
    for k in ("steps", "routine", "actions", "queue"):
        v = (args or {}).get(k)
        if isinstance(v, list): return len(v)
    return None


def sentence(d, names):
    """Plain-English sentence for one decision row, and whether it failed."""
    tool = d.get("tool", ""); a = d.get("args") if isinstance(d.get("args"), dict) else {}
    ok, reason, obj = parse_result(d.get("result"))
    tool = re.sub(r"^mcp__levy__", "", tool)
    fail = ok is False
    why = clean_reason(reason) if fail else ""
    p = xy(a)

    def tried(what):
        return f"Tried to {what}" + (f" — {why}" if why else "")
    if tool.startswith("tactic:"):
        return "Reflex: " + tool[7:].replace("_", " ") + (f" ({short(d.get('result'), 80)})" if d.get("result") else ""), fail
    if tool == "body_place":
        it = names.item(a["item_type"]) if "item_type" in a else a.get("item", "a block")
        return (tried(f"place {it} at {p}") if fail else f"Placed {it} at {p}"), fail
    if tool == "body_mine": return (tried(f"mine {p}") if fail else f"Mined {p}"), fail
    if tool == "body_dig_to": return (tried(f"dig to {p}") if fail else f"Started digging to {p}"), fail
    if tool == "body_go_to": return (tried(f"walk to {p}") if fail else f"Walked to {p}"), fail
    if tool == "body_go_near": return (tried(f"go near {p}") if fail else f"Went near {p}"), fail
    if tool == "body_bridge_to": return (tried(f"bridge to {p}") if fail else f"Bridged toward {p}"), fail
    if tool == "body_craft":
        m = re.search(r"crafted (\d+) x ([^\"]+?)(?:[\".;]|$)", d.get("result") or "")
        what = a.get("item") or (f"recipe {a['recipe_index']}" if "recipe_index" in a else "something")
        if m and not fail: return f"Crafted {m.group(1)} × {m.group(2)}", False
        return (tried(f"craft {what}") if fail else f"Crafted {what}"), fail
    if tool == "run_script":
        sa = a.get("args") or {}; nm = a.get("name", "a script")
        bits = ", ".join(f"{k} {v}" for k, v in sa.items() if not isinstance(v, (dict, list)))
        return f"Started the {nm} script" + (f" ({short(bits, 70)})" if bits else ""), fail
    if tool == "cancel_script": return "Cancelled her script", False
    if tool == "cancel_action": return "Stopped what she was doing", False
    if tool == "script_status": return "Checked how her script is going", False
    if tool == "set_tactics": return "Set tactics: " + ", ".join(f"{k} {v}" for k, v in a.items()), False
    if tool == "notes":
        if "set" in a: return "Rewrote her notes", False
        if "append" in a: return "Added to her notes", False
        return "Read her notes", False
    if tool == "recipes": return "Checked what she can craft", False
    if tool == "wake_rules": return "Chose what should wake her up", False
    if tool == "resume": return "Resumed the game", False
    if tool == "body_actions": return "Checked her action list", False
    if tool in ("look", "status", "read_chat"): return {"look": "Looked around", "status": "Checked her status", "read_chat": "Read the chat"}[tool], False
    if tool == "say": return "Said: " + short(a.get("text", ""), 120), False
    if tool == "body_equip": return (tried("equip something") if fail else (reason or "Equipped an item")[:1].upper() + (reason or "Equipped an item")[1:]), fail
    if tool == "body_fight_with": return (tried("pick a weapon") if fail else (reason[:1].upper() + reason[1:] if reason else "Picked a weapon")), fail
    if tool == "body_use_item": return (tried("use an item") if fail else (reason[:1].upper() + reason[1:] if reason else "Used an item")), fail
    if tool == "body_open_chest": return (tried(f"open chest {a.get('chest_index')}") if fail else f"Opened chest {a.get('chest_index')}"), fail
    if tool == "body_close_chest": return "Closed the chest", fail
    if tool == "body_take_from_chest": return (tried("take from a chest") if fail else (reason[:1].upper() + reason[1:] if reason else "Took an item from a chest")), fail
    if tool == "body_put_in_chest": return (tried("put an item in a chest") if fail else "Put an item in a chest"), fail
    if tool == "body_build_up": return (tried("build upward") if fail else f"Started building up {a.get('tiles', '')} tiles".replace("  ", " ")), fail
    if tool == "body_climb_rope": return (tried("climb the rope") if fail else f"Climbed the rope {abs(a.get('tiles', 0))} tiles " + ("up" if a.get("tiles", 0) < 0 else "down")), fail
    if tool in ("body_housing_query", "housing_query"): return "Checked whether her house counts as housing" + (": " + short(reason, 80) if reason else ""), False
    if tool == "body_dig_hold":
        dr = str(a.get("direction", "")).replace("_", " ")
        return (tried(f"dig {dr}") if fail else (reason[:1].upper() + reason[1:] if reason else f"Dug {dr}")), fail
    if tool == "body_hold":
        dr = a.get("direction", "")
        return (tried(f"hold {dr}") if fail else ("Held " + str(dr) + (" and jump" if a.get("jump") else "") + (" for " + str(a["ticks"]) + " ticks" if a.get("ticks") else ""))), fail
    if tool == "body_drop": return (tried("drop an item") if fail else (reason[:1].upper() + reason[1:] if reason else "Dropped an item")), fail
    if tool == "body_give": return (tried(f"give an item to {a.get('to', 'a friend')}") if fail else (reason[:1].upper() + reason[1:] if reason else f"Gave an item to {a.get('to', 'a friend')}")), fail
    if tool == "queue":
        n = count_steps(a)
        return (f"Wrote a {n}-step routine" if n else "Ran a queued routine"), fail
    if tool == "routine_save": return f"Saved the routine '{a.get('id') or a.get('name', '')}'" + (f" ({count_steps(a)} steps)" if count_steps(a) else ""), fail
    if tool == "routines": return "Checked her saved routines", False
    if tool == "wait_for_event": return "Waited for something to happen", False
    if tool == "body_inventory": return "Checked her bag", False
    # generic
    nm = tool.replace("body_", "").replace("_", " ")
    js = json.dumps(a, separators=(",", ":"))
    if len(js) > 160: return f"Used {nm} with a long payload ({len(js)} characters)", fail
    if fail: return tried(nm + (f" {p}" if p else "")), fail
    return nm[:1].upper() + nm[1:] + (f" {p}" if p else ""), fail


# ------------------------------------------------------------------------------------------------ thoughts from the agent's stream-json
def read_stream(path):
    """[(wall_epoch, kind, payload)] kind 'text' (str) or 'tool' ((name, input))."""
    import datetime
    out = []
    if not path or not os.path.exists(path): return out

    def ep(s):
        try: return datetime.datetime.fromisoformat(s.replace("Z", "+00:00")).timestamp()
        except Exception: return None
    with open(path, encoding="utf-8", errors="replace") as f:
        for line in f:
            if '"type":"assistant"' not in line: continue
            try: r = json.loads(line)
            except Exception: continue
            if r.get("type") != "assistant": continue
            w = ep(r.get("timestamp") or r.get("written_at") or "")
            if w is None: continue
            for b in (r.get("message") or {}).get("content") or []:
                if b.get("type") == "text" and (b.get("text") or "").strip(): out.append((w, "text", b["text"].strip()))
                elif b.get("type") == "tool_use": out.append((w, "tool", (re.sub(r"^mcp__levy__", "", b.get("name", "")), b.get("input") or {})))
    return out


def align_thoughts(stream, decisions, header):
    """Thought bubbles: each text block is put at the game tick of the next tool call that the run recorder also logged (the same tool and arguments, in order)."""
    if not stream: return []
    canon = lambda o: json.dumps(o, sort_keys=True, separators=(",", ":"))
    D = [(d["tick"], re.sub(r"^mcp__levy__", "", d.get("tool", "")), canon(d.get("args") or {})) for d in decisions if not str(d.get("tool", "")).startswith("tactic:")]
    anchors = []  # (stream index, tick)
    j = 0
    for i, (w, k, p) in enumerate(stream):
        if k != "tool": continue
        name, inp = p
        c = canon(inp)
        for q in range(j, min(len(D), j + 12)):
            if D[q][1] == name and D[q][2] == c:
                anchors.append((i, D[q][0])); j = q + 1; break
    if not anchors: return []
    last_tick = 0
    out = []
    ai = 0
    for i, (w, k, p) in enumerate(stream):
        if k != "text": continue
        while ai < len(anchors) and anchors[ai][0] < i: ai += 1
        if ai < len(anchors): tick = anchors[ai][1]
        else: tick = anchors[-1][1] + 60
        tick = max(0, tick - 20)
        out.append({"t": tick, "x": p})
    return out


# ------------------------------------------------------------------------------------------------ the build
def build(run, out=None, stream=None, names_path=None, quiet=False, max_map_mb=6.0, map_gap_min=20):
    run = os.path.abspath(run); out = os.path.abspath(out or os.path.join(run, "replay"))
    rows = load(run)
    hdr = next((r for r in rows if r.get("t") == "header"), {})
    if stream is None:
        for c in (os.path.join(run, "agent.stdout"), os.path.join(run, "..", "agent.stdout"), os.path.join(run, "..", "..", "agent", "agent.stdout"), os.path.join(run, "..", "agent", "agent.stdout")):
            if os.path.exists(c): stream = c; break

    # ---- the close-up record
    view_path = os.path.join(run, "view.jsonl")
    view_lines, view_names = [], {}
    if os.path.exists(view_path):
        with open(view_path, "rb") as f:
            for ln in f:
                ln = ln.rstrip(b"\r\n")
                if not ln: continue
                view_lines.append(ln)
                if ln.startswith(b'{"t":"nm"'):
                    try:
                        for k, v in json.loads(ln).items():
                            if k != "t": view_names.setdefault(k, {}).update(v)
                    except Exception: pass
    names = Names(run, names_path, view_names)

    # ---- agents and samples
    agents = collections.OrderedDict()
    for r in rows:
        if r.get("t") == "s":
            for a in r.get("a", []):
                agents.setdefault(a[0], {"id": a[0], "name": None})
        elif r.get("t") in ("e", "d") and r.get("agent"): agents.setdefault(r["agent"], {"id": r["agent"], "name": None})
    try:
        tk = json.load(open(os.path.join(run, "tokens.json")))
        for a in tk.get("agents", []):
            if a["id"] in agents: agents[a["id"]]["name"] = a.get("name")
    except Exception: pass
    for a in agents.values(): a["name"] = a["name"] or a["id"]

    pool, pidx = [], {}

    def P(s):
        s = s or ""
        if s not in pidx: pidx[s] = len(pool); pool.append(s)
        return pidx[s]
    samples = {aid: [] for aid in agents}; clock = []
    last_sig = {}
    for r in rows:
        if r.get("t") != "s": continue
        t = r["tick"]; day = 1 if r.get("day") else 0; tm = int(r.get("time", 0))
        clock.append([t, day, tm])
        for a in r["a"]:
            aid = a[0]
            if a[1] is None: continue
            ext = a[9:] + [0] * max(0, 14 - len(a))
            row = [t, round(a[1], 1), round(a[2], 1), a[3], a[4], P(a[5]), P(a[6]), P(a[7]), a[8], ext[0], ext[1], ext[2], ext[3], P(ext[4] if isinstance(ext[4], str) else "")]
            sig = (row[1:], day, tm - t)
            L = samples[aid]
            # a stretch of identical rows keeps its first and last row (the viewer fills in between)
            if L and last_sig.get(aid) == sig and len(L) >= 2 and L[-1][1:] == row[1:] and L[-2][1:] == row[1:]: L[-1] = row
            else: L.append(row)
            last_sig[aid] = sig
    # clock: keep rows where the day flag or the offset changes
    ck = []
    for c in clock:
        if len(ck) >= 1 and ck[-1][1] == c[1] and ck[-1][2] - ck[-1][0] == c[2] - c[0]:
            if len(ck) >= 2 and ck[-2][1] == c[1] and ck[-2][2] - ck[-2][0] == c[2] - c[0]: ck[-1] = c
            else: ck.append(c)
        else: ck.append(c)
    end_tick = max([r.get("tick", 0) for r in rows if "tick" in r] or [0])

    # ---- events, decisions, chat
    ev = [r for r in rows if r.get("t") == "e"]
    ds = [r for r in rows if r.get("t") == "d"]
    chats = []
    seen_c = set()
    for r in rows:
        if r.get("t") != "c": continue
        key = (r.get("tick"), r.get("text"))
        if key in seen_c: continue
        seen_c.add(key); chats.append(r)

    log, moments, bubbles = [], [], []
    crafted, notes_v, cur_notes = set(), [], ""
    inv_recon = collections.OrderedDict()
    deaths = []
    loot_buf = None
    housing_valid = None

    def moment(t, kind, label, end=None, combat=False, prio=1, agent=None):
        m = {"t": t, "k": kind, "l": label, "c": 1 if combat else 0, "p": prio}
        if end and end > t: m["e"] = end
        if agent: m["a"] = agent
        moments.append(m)

    for d in ds:
        t = d["tick"]; tool = re.sub(r"^mcp__levy__", "", d.get("tool", "")); args = d.get("args") if isinstance(d.get("args"), dict) else {}
        sent, fail = sentence(d, names)
        raw = {"tool": d.get("tool"), "args": args, "result": d.get("result")}
        log.append({"t": t, "k": "c" if tool == "say" else "x", "s": sent, "f": 1 if fail else 0, "r": raw, "a": d.get("agent")})
        ok, reason, obj = parse_result(d.get("result"))
        if tool == "say" and args.get("text"): bubbles.append({"t": t, "k": "say", "x": args["text"], "a": d.get("agent")})
        if tool == "notes" and ("set" in args or "append" in args):
            if "set" in args: cur_notes = args["set"]
            else: cur_notes = (cur_notes + ("\n" if cur_notes and not cur_notes.endswith("\n") else "") + args["append"])
            notes_v.append({"t": t, "x": cur_notes, "m": "set" if "set" in args else "add"})
            moment(t, "note", "Wrote her notes", prio=1, agent=d.get("agent"))
        if tool == "body_craft" and ok is not False:
            m = re.search(r"crafted (\d+) x ([^\"]+?)(?:[\".;]|$)", d.get("result") or "")
            nm = m.group(2).strip() if m else args.get("item")
            if nm:
                inv_recon[nm] = inv_recon.get(nm, 0) + (int(m.group(1)) if m else 1)
                if nm.lower() not in crafted:
                    crafted.add(nm.lower())
                    moment(t, "station" if STATIONS.search(nm) else "craft", ("Built a new station: " if STATIONS.search(nm) else "First time crafting ") + nm, prio=3 if STATIONS.search(nm) else 2, agent=d.get("agent"))
        if tool == "body_take_from_chest" and ok is not False:
            if loot_buf and t - loot_buf["end"] < 1800 and loot_buf["chest"] == args.get("chest_index"):
                loot_buf["n"] += 1; loot_buf["end"] = t
            else:
                loot_buf = {"t": t, "end": t, "n": 1, "chest": args.get("chest_index")}
                moment(t, "chest", "Looted chest", prio=3, agent=d.get("agent")); loot_buf["m"] = moments[-1]
            loot_buf["m"]["l"] = f"Looted chest {loot_buf['chest']} ({loot_buf['n']} item{'s' if loot_buf['n'] != 1 else ''})"; loot_buf["m"]["e"] = loot_buf["end"] + 120
            mm = re.search(r"took (\d+) (.+?) from chest", reason or "")
            if mm: inv_recon[mm.group(2)] = inv_recon.get(mm.group(2), 0) + int(mm.group(1))
        if tool == "body_equip" and ok is not False and reason:
            mm = re.search(r"equipped (.+?)(?: \(|$)", reason)
            if mm: inv_recon.setdefault(mm.group(1), 0)
        if tool in ("body_housing_query", "housing_query"):
            txt = (d.get("result") or "")
            v = "valid housing" in txt.lower() and "not" not in txt.lower()[: txt.lower().find("valid housing")][-12:]
            if v and housing_valid is not True: moment(t, "house", "Her house counted as valid housing", prio=3, agent=d.get("agent"))
            housing_valid = v

    for e in ev:
        t = e.get("tick", 0); k = e.get("kind"); txt = e.get("text") or ""
        if k == "chat":
            chats.append({"tick": t, "text": txt, "from": ""}); continue
        log.append({"t": t, "k": "e", "s": short(strip_tags(txt), 200), "ek": k, "a": e.get("agent")})
        if k == "death" and t <= 1 and not any(h.get("kind") == "hit" and h.get("tick", 0) < t for h in ev): pass  # a death logged at tick 1 with no hit before it is a body that was not in the world yet, not a death
        elif k == "death": deaths.append(t); moment(t, "death", "Ada died" if len(agents) == 1 else f"{e.get('agent')} died", end=t + 600, combat=True, prio=5, agent=e.get("agent"))
        elif k == "respawn": moment(t, "respawn", "Respawned", prio=1, agent=e.get("agent"))
        elif k == "chest_found": moment(t, "chest", "Found " + (e.get("data", {}).get("name") or "a chest"), prio=3, agent=e.get("agent"))
        elif k in ("crystal_found", "altar_found", "orb_found"): moment(t, "chest", short(txt, 60), prio=3, agent=e.get("agent"))
        elif k == "script_done":
            moment(t, "script", "Script done: " + short((e.get("data") or {}).get("name") or txt, 50), prio=2, agent=e.get("agent"))
            if "valid housing" in txt.lower() and "not valid" not in txt.lower() and "invalid" not in txt.lower() and housing_valid is not True:
                moment(t, "house", "Her house counted as valid housing", prio=3, agent=e.get("agent")); housing_valid = True
        elif k == "script_stuck": moment(t, "stuck", "Script stuck: " + short((e.get("data") or {}).get("name") or txt, 50), prio=2, agent=e.get("agent"))
        elif k == "boss_seen": moment(t, "boss", short(strip_tags(txt), 70), end=t + 1200, combat=True, prio=4, agent=e.get("agent"))
        elif k in ("event_start", "event_end"): moment(t, "event", short(strip_tags(txt), 70), prio=2, agent=e.get("agent"))
    # combat: clusters of enemy_seen / hit / hp_low (a stretch with a gap under 12 s)
    ce = sorted((e for e in ev if e.get("kind") in COMBAT_EV and e.get("kind") not in ("death",)), key=lambda e: e.get("tick", 0))
    cl = []
    for e in ce:
        if cl and e["tick"] - cl[-1][-1]["tick"] <= 720: cl[-1].append(e)
        else: cl.append([e])
    for c in cl:
        kinds = collections.Counter(e["kind"] for e in c)
        foes = collections.Counter()
        dmg = 0
        for e in c:
            dd = e.get("data") or {}
            if e["kind"] == "hit":
                dmg += dd.get("damage", 0)
                if dd.get("by"): foes[re.sub(r" [NSEW]{1,2}$", "", dd["by"])] += 1
            for ty in dd.get("types", []) or []: foes[ty] += 1
        names_s = ", ".join(n for n, _ in foes.most_common(3))
        if kinds.get("hit") or kinds.get("hp_low") or len(c) >= 3: label = ("Fight" + (f" with {names_s}" if names_s else "")) + (f", took {dmg} damage" if dmg else "")
        else: label = "Saw " + (names_s or "an enemy")
        moment(c[0]["tick"] - 120 if c[0]["tick"] > 120 else c[0]["tick"], "combat", label, end=c[-1]["tick"] + 420, combat=True, prio=3 if kinds.get("hit") or kinds.get("hp_low") else 2, agent=c[0].get("agent"))
    # night and day from the clock
    prev = None
    for t, day, tm in ck:
        if prev is not None and day != prev:
            moment(t, "day" if day else "night", "Sunrise" if day else "Nightfall", prio=1)
        prev = day
    if ck and not ck[0][1]: moment(ck[0][0], "night", "Night", prio=1)
    # chat: a line "<Name> text" is her speech (the same words as a say call count once); other lines are the game's own messages
    chats.sort(key=lambda c: c.get("tick", 0))
    for c in chats:
        raw_txt = c.get("text") or ""
        t = c.get("tick", 0)
        m = re.match(r"^<([^>]+)> (.*)$", strip_tags(raw_txt), re.S)
        if m:
            if any(b["k"] == "say" and b["x"].strip() == m.group(2).strip() and abs(b["t"] - t) < 240 for b in bubbles): continue
            bubbles.append({"t": t, "k": "say", "x": m.group(2), "a": next((a["id"] for a in agents.values() if a["name"] == m.group(1)), None)})
            log.append({"t": t, "k": "c", "s": "Said: " + short(m.group(2), 200), "r": {"chat": raw_txt}})
        else:
            log.append({"t": t, "k": "c", "s": short(strip_tags(raw_txt), 200), "r": {"chat": raw_txt}, "g": 1})
    # a say decision and the chat line it makes are one bubble
    bubbles.sort(key=lambda b: b["t"])
    ded = []
    for b in bubbles:
        if ded and ded[-1]["k"] == "say" and b["k"] == "say" and ded[-1]["x"] == b["x"] and abs(ded[-1]["t"] - b["t"]) < 120: continue
        ded.append(b)
    bubbles = ded
    # thoughts
    thoughts = align_thoughts(read_stream(stream), ds, hdr) if stream else []
    for th in thoughts:
        bubbles.append({"t": th["t"], "k": "think", "x": th["x"]})
        log.append({"t": th["t"], "k": "t", "s": "Thought: " + short(th["x"], 200), "r": {"thought": th["x"]}})
    bubbles.sort(key=lambda b: b["t"])
    for b in bubbles: moment(b["t"], "talk", ("Said: " if b["k"] == "say" else "Thought: ") + short(b["x"], 60), prio=1)
    log.sort(key=lambda x: x["t"]); moments.sort(key=lambda m: (m["t"], -m["p"]))
    # the final notes file wins when the replayed text differs (the recorder cuts long results)
    for a in agents.values():
        npath = os.path.join(run, "notes", a["id"] + ".txt")
        if os.path.exists(npath):
            fin = open(npath, encoding="utf-8", errors="replace").read()
            if notes_v and fin and fin != notes_v[-1]["x"] and len(agents) == 1: notes_v.append({"t": end_tick, "x": fin, "m": "final"}) if not fin.startswith(notes_v[-1]["x"][:50]) else notes_v[-1].__setitem__("x", fin)

    # ---- maps
    maps = [r for r in rows if r.get("t") == "m"]
    kept = pick_maps(run, out, maps, max_map_mb, map_gap_min, quiet)

    meta = {
        "v": 2, "title": os.path.basename(run), "world": {k: hdr.get(k) for k in ("world", "w", "h", "surface", "rock", "spawn", "day0") if hdr.get(k) is not None}, "started": hdr.get("started"),
        "format": hdr.get("format", 1), "agents": list(agents.values()), "end": end_tick, "hasView": bool(view_lines), "maps": kept, "moments": moments, "log": log, "bubbles": bubbles,
        "notes": notes_v, "deaths": deaths, "recon": [[k, v] for k, v in inv_recon.items()], "hasStream": bool(thoughts), "pool": pool,
    }
    parts = {"meta": json.dumps(meta, separators=(",", ":")).encode(), "samples": json.dumps({"rows": samples, "clock": ck}, separators=(",", ":")).encode(),
             "names": json.dumps({k: v for k, v in names.t.items()}, separators=(",", ":")).encode()}
    os.makedirs(os.path.join(out, "data"), exist_ok=True)
    files = []
    for name, data in parts.items(): files.append(write_part(out, name, 0, data))
    if view_lines:
        blob, i, cur, n = [], 0, bytearray(), 0
        for ln in view_lines:
            cur += ln + b"\n"
            if len(cur) >= 12_000_000: files.append(write_part(out, "view", i, bytes(cur))); i += 1; cur = bytearray()
        if cur: files.append(write_part(out, "view", i, bytes(cur)))
    html = open(VIEWER, encoding="utf-8").read()
    tags = "\n".join(f'<script src="data/{f}"></script>' for f in files)
    title = f"{meta['agents'][0]['name'] if meta['agents'] else 'Agent'} — replay"
    html = html.replace("<!--DATA-->", tags).replace("<!--TITLE-->", title)
    open(os.path.join(out, "view.html"), "w", encoding="utf-8").write(html)
    tot = sum(os.path.getsize(os.path.join(dp, f)) for dp, _d, fs in os.walk(out) for f in fs)
    if not quiet:
        print(f"built {out}: {len(files)} data parts, {len(kept)} maps, {len(moments)} moments, {len(log)} log lines, {len(bubbles)} bubbles ({len(thoughts)} thoughts), total {tot / 1e6:.2f} MB")
    return {"out": out, "bytes": tot, "end": end_tick, "files": files}


def write_part(out, name, idx, data):
    fn = f"{name}{'' if name in ('meta', 'samples', 'names') else '_%d' % idx}.js"
    z = gzip.compress(data, 9, mtime=0)
    with open(os.path.join(out, "data", fn), "w") as f:
        f.write(f'LV.part({json.dumps(name)},{idx},"{base64.b64encode(z).decode()}");\n')
    return fn


def pick_maps(run, out, maps, max_mb, gap_min, quiet):
    """A thinned, palette-quantised set of world map snapshots under max_mb: the first, the last, and one about every gap_min game minutes."""
    if not maps: return []
    maps = sorted(maps, key=lambda m: m["tick"])
    chosen, last = [], None
    for m in maps:
        if last is None or m["tick"] - last >= gap_min * 3600: chosen.append(m); last = m["tick"]
    if maps[-1] not in chosen: chosen.append(maps[-1])
    try: from PIL import Image
    except Exception: Image = None
    os.makedirs(os.path.join(out, "maps"), exist_ok=True)
    kept, total = [], 0
    for m in chosen:
        src = os.path.join(run, "maps", m["file"])
        if not os.path.exists(src): continue
        dst = os.path.join(out, "maps", m["file"])
        if Image:
            im = Image.open(src).convert("RGB")
            px = im.load(); sc = m.get("scale", 2) or 2
            for ag in m.get("agents", []):  # the snapshot paints a 7x7 marker on each agent: paint the rows above over it, the replay draws her own
                try: cx, cy = int(ag[1] / sc), int(ag[2] / sc)
                except Exception: continue
                for yy in range(cy - 3, cy + 4):
                    for xx in range(cx - 3, cx + 4):
                        if 0 <= xx < im.width and 0 <= yy < im.height:
                            sy = yy - 8 if yy - 8 >= 0 else yy + 8
                            if 0 <= sy < im.height: px[xx, yy] = px[xx, sy]
            q = im.quantize(colors=96, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
            q.save(dst, optimize=True)
        else: shutil.copyfile(src, dst)
        total += os.path.getsize(dst)
        kept.append({"t": m["tick"], "f": "maps/" + m["file"], "s": m.get("scale", 2), "ag": m.get("agents", [])})
    while total > max_mb * 1e6 and len(kept) > 3:  # too big: drop every other map from the middle
        for i in range(len(kept) - 2, 0, -2):
            f = os.path.join(out, kept[i]["f"]); total -= os.path.getsize(f); os.remove(f); del kept[i]
    if not quiet: print(f"maps: {len(kept)} of {len(maps)} kept, {total / 1e6:.2f} MB")
    return kept


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("run"); ap.add_argument("--out"); ap.add_argument("--stream"); ap.add_argument("--names"); ap.add_argument("--text", action="store_true")
    ap.add_argument("--max-map-mb", type=float, default=6.0); ap.add_argument("--map-gap-min", type=float, default=20)
    a = ap.parse_args()
    rows = load(a.run)
    hdr = next((r for r in rows if r.get("t") == "header"), {})
    print(f"run {a.run}: world {hdr.get('world')}, {sum(1 for r in rows if r.get('t') == 's')} samples, {sum(1 for r in rows if r.get('t') == 'e')} events, {sum(1 for r in rows if r.get('t') == 'd')} decisions, {sum(1 for r in rows if r.get('t') == 'm')} maps")
    if a.text:
        for t, s in highlights(rows): print(f"  {hms(t)}  {s}")
        return
    r = build(a.run, a.out, a.stream, a.names, max_map_mb=a.max_map_mb, map_gap_min=a.map_gap_min)
    print("page:", os.path.join(r["out"], "view.html"))


if __name__ == "__main__":
    main()
