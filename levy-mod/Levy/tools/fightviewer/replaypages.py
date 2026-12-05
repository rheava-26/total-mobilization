#!/usr/bin/env python3
"""Split the fight-replay site into three pages by KIND and write the publish steps. Python 3, standard library only.

  Eve's Fights          her own play: boss fights and events, grouped by boss / event. Keeps the live URL.
  Levy Lab Fights       levies only, no human player: PvP lab, boss lab trials, summon tests, event lab runs.
  Levy Agents & Other   agent runs first, then anything that is not a fight or fits neither page.

Each recording is placed from EVIDENCE in its own data, never from its label alone (see classify()):
  lab signals   header meta.harness / who / pvp / label or source naming a lab, end.reason "lab done", header headless, hdr.category pvp/test,
                the origin folder (pvp-*, labcompare, recorder-lab, summons-player-vs-levy, solar-pillar)
  play signals  the live auto-recorder's header (meta.source "auto" + trigger), a commander that moved 200+ tiles, a boss aimed at the commander
Every call is graded high / medium; a medium one is listed in the report (classification.tsv, unclassified.txt) so a human can look.

  python3 replaypages.py build  --v2 DIR --lab DIR --more DIR --agent DIR --plan organize_plan.json --out-root DIR --plan-dir DIR [--main-url URL]
  python3 replaypages.py steps  --out-root DIR --plan-dir DIR --plan organize_plan.json --main-url URL
  python3 replaypages.py add-agent --page DIR --name ada-3 (--from DIR | --run RUN_DIR [--stream agent.stdout]) --title "Pvt. Ada, third run" --ver 3.1.20 [--note TEXT] --plan-dir DIR

Inputs of build are the three staged v2 sites (data/manifest.json + data/*.json) and the agent dir (agent/<run>/view.html + maps/).
Outputs are OUT_ROOT/replays_v3_eve, replays_v3_lab, replays_v3_other. A staged dir is exactly the set of files that page publishes.

ADDING AN AGENT RUN to the third page (one folder, one manifest line, one publish call):
  1. python3 replaypages.py add-agent --page replays_v3_other --name ada-3 --from /path/to/ada-3 --title "..." --ver 3.1.x --plan-dir replays_v3_plan
     (copies the folder to agent/ada-3/, adds one entry to data/manifest.json "links", checks the page stays under budget)
  2. sed -i 's|"url": "OTHER_URL"|"url": "<the Agents & Other URL>"|' replays_v3_plan/step_add_agent_ada-3*.json
  3. publish each step_add_agent_ada-3*.json (usually one call; a run over 60 MB or 250 files is split into several)
"""
import argparse, collections, json, os, re, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))

PAGE_BYTES = 240000000          # per page version (the host's hard cap is 256 MiB)
PAGE_FILES = 450                # per page
CALL_BYTES = 64 * 1000 * 1000   # per publish call (uploads only; server-side copies are free)
CALL_BUDGET = 60 * 1000 * 1000  # what the steps aim for, a little under the hard 64 MB
CALL_FILES = 255
AGENT_RESERVE = 120000000       # room page 3 keeps for three more agent runs (about 40 MB each)
MAIN_URL = "https://claude.ai/artifact/Q6aYA45u8MSxyB7VZxHSEH"

LAB_ORIGINS = ("pvp-armies", "pvp-champ", "labcompare", "recorder-lab", "summons-player-vs-levy", "solar-pillar")
MOVE_HUMAN = 200                # tiles the commander travels over a recording before it reads as played by a person
MOVE_STILL = 50                 # tiles: fewer than this over 50+ frames reads as standing still

PAGES = {
    "eve": {"dir": "replays_v3_eve", "title": "Eve's Fights",
            "intro": "Boss fights and events from Eve's own play. Eve commanded the levies in every recording here. Pick a fight to watch it; each has its own link.",
            "sections": [{"id": "boss", "title": "Boss fights", "intro": "One fight per entry, grouped by boss, newest first."},
                         {"id": "event", "title": "Events", "intro": "Invasions, moons and eclipses. Each entry is one event from its first wave to its last."}]},
    "lab": {"dir": "replays_v3_lab", "title": "Levy Lab Fights",
            "intro": "Fights with levies only, where no human plays. They are PvP matches, boss lab trials, summon tests and event runs made by the test harness. Pick one to watch it.",
            "sections": [{"id": "test", "title": "Boss lab tests", "intro": "Levy armies fight a boss in a test arena with a stand-in commander. Each entry is one trial."},
                         {"id": "summons", "title": "Summon tests", "intro": "Each summon staff is tried in the player's hands and in a levy's. A scripted commander walks the course. Each entry is one run."},
                         {"id": "event", "title": "Event lab runs", "intro": "Scripted event runs that measure the levy army."},
                         {"id": "pvp", "title": "PvP army matches", "intro": "Levy armies fight each other in a small arena. The result is the side that wins. Every matchup runs on five seeds."}]},
    "other": {"dir": "replays_v3_other", "title": "Levy Agents & Other",
              "intro": "Agent runs, then anything that is not a fight. Each agent run opens its own page with a map and an event log.",
              "sections": [{"id": "agent", "title": "Agent runs", "intro": "Whole sessions played by an agent. Each opens its own page."},
                           {"id": "other", "title": "Other recordings", "intro": "Recordings that are not a fight and fit neither of the other pages."}]},
}
ORDER = ("eve", "lab", "other")
GROUP_INTRO = {   # lab group intros (player-facing text style: short, declarative, no history)
    "test-labcompare": "Matched and shipped runs share armies, bosses and arenas. Shipped runs play by the game's current rules.",
    "test-recorder-lab": "Nameless Deity, Avatar of Emptiness and Ares in a lab arena. Beams and warning lines are drawn as lines. Turn on enemy names and click a projectile for its damage, pierce, time left and owner. The two Wrath of the Gods fights use a stand-in commander and 15 levies; the Exo Mechs fight uses 40.",
    "event-pillars-lab": "The same 40-second Solar Pillar fight with every soldier fielded, then capped at 30 and at 20. A capped army kills less, enemies pile up, and replacements arrive into the crowd.",
}
GROUP_TITLE = {"test-labcompare": "Lab compare: matched and shipped rules", "test-summons-player-vs-levy": "Summons: player and levy"}
AGENT_NOTE = "A whole session played by an agent. Opens its own page."
AGENT_META = {"ada-1": ("Pvt. Ada, first run", "3.1.17"), "ada-2": ("Pvt. Ada, second run", "3.1.18")}


def slug(s, keep=60):
    return (re.sub(r"[^a-z0-9]+", "-", (s or "").lower()).strip("-")[:keep].strip("-")) or "x"


def jload(p):
    with open(p, encoding="utf-8") as fh:
        return json.load(fh)


def jdump(o, p):
    os.makedirs(os.path.dirname(p) or ".", exist_ok=True)
    with open(p, "w", encoding="utf-8") as fh:
        json.dump(o, fh, separators=(",", ":"), ensure_ascii=False)


# ------------------------------------------------------------------ evidence
def features(o, f):
    """Facts about one recording, read from its data file (compact json: hdr, frames, end) and its manifest row."""
    h = o.get("hdr") or {}
    e = o.get("end") or {}
    meta = h.get("meta") or {}
    fr = o.get("frames") or []
    ps = [x["p"] for x in fr if x.get("p") and len(x["p"]) > 5]
    moved = sum(abs(a[0] - b[0]) + abs(a[1] - b[1]) for a, b in zip(ps, ps[1:])) / 16.0
    tgt = e.get("target") or {}
    return {"hdr_category": h.get("category") or e.get("category"), "headless": bool(h.get("headless")), "kind": h.get("kind"), "source": str(meta.get("source", "")),
            "trigger": meta.get("trigger"), "harness": meta.get("harness"), "who": meta.get("who"), "label": str(meta.get("label", "")),
            "pvp": bool(f.get("pvp") or h.get("pvp") or meta.get("pvp") == "1" or "idsA" in meta), "end_reason": e.get("reason"),
            "frames": len(fr), "moved_tiles": round(moved), "aimed_at_cmd": int(tgt.get("player") or 0), "cmd_deaths": int(e.get("cmdDeaths") or 0),
            "levy": h.get("levy"), "date": h.get("date")}


def classify(origin, ft):
    """Which page a recording belongs on, from its evidence. Returns (page, confidence, reasons, concerns): page eve | lab | other, confidence high | medium."""
    lab_hard, lab_soft, play = [], [], []
    if ft["harness"]:
        lab_hard.append("header meta.harness=%s" % ft["harness"])
    if ft["pvp"]:
        lab_hard.append("PvP match header")
    if ft["who"]:
        lab_hard.append("summon test header (meta.who=%s)" % ft["who"])
    if re.search(r"lab|harness|check", ft["source"]):
        lab_hard.append("header source '%s'" % ft["source"])
    if ft["end_reason"] == "lab done":
        lab_hard.append("end reason 'lab done'")
    if ft["headless"]:
        lab_hard.append("header headless")
    if ft["hdr_category"] in ("pvp", "test"):
        lab_hard.append("recorder category %s" % ft["hdr_category"])
    if origin in LAB_ORIGINS:
        lab_soft.append("origin folder %s" % origin)
    if ft["frames"] >= 50 and ft["moved_tiles"] < MOVE_STILL:
        lab_soft.append("commander stood still (%d tiles in %d frames)" % (ft["moved_tiles"], ft["frames"]))
    auto = ft["source"] == "auto" and ft["trigger"] in ("boss", "event")
    if auto:
        play.append("live auto-recorder header (source auto, trigger %s)" % ft["trigger"])
    moves = ft["moved_tiles"] >= MOVE_HUMAN
    if moves:
        play.append("commander moved %d tiles" % ft["moved_tiles"])
    if ft["aimed_at_cmd"] > 0 or ft["cmd_deaths"] > 0:
        play.append("boss aimed at the commander" if ft["aimed_at_cmd"] > 0 else "commander died")
    concerns = []
    if lab_hard:
        if len(lab_hard) >= 2 or not (moves and ft["aimed_at_cmd"] > 0):
            conf = "high"
        else:
            conf = "medium"
            concerns.append("one lab marker only, but the commander moves and is aimed at")
        return "lab", conf, lab_hard + lab_soft, concerns
    if origin in LAB_ORIGINS:
        if auto:
            concerns.append("header looks like a live auto-recording (no lab marker); placed by origin folder and a still commander")
        return "lab", ("medium" if auto else "high"), lab_soft, concerns
    if auto:
        targeted = ft["aimed_at_cmd"] > 0 or ft["cmd_deaths"] > 0
        if not moves and not targeted:
            concerns.append("commander moved only %d tiles in %d frames and the boss never aimed at her" % (ft["moved_tiles"], ft["frames"]))
        if ft["frames"] < 20:
            concerns.append("only %d frames recorded" % ft["frames"])
        return "eve", ("medium" if concerns else "high"), play, concerns
    return "other", "medium", [], ["no lab marker and no live-recorder header"]


# ------------------------------------------------------------------ build
def origin_of(old_id):
    return old_id.split("__", 1)[0] if old_id and "__" in old_id else (old_id or "")


def load_sources(args):
    out = []
    for key, d in (("v2", args.v2), ("lab", args.lab), ("more", args.more)):
        m = jload(os.path.join(d, "data", "manifest.json"))
        inv = {v: k for k, v in (m.get("alias") or {}).items()}
        for s in m["sets"]:
            for f in s["fights"]:
                out.append({"src": key, "dir": d, "set": s, "f": f, "orig": inv.get(f["id"], f["id"]), "base": m})
    return out


def group_for(page, e):
    """(section, group id, group title) of a fight on its page."""
    f, s = e["f"], e["set"]
    if page == "lab":
        sid = s["id"]
        if sid.startswith("pvp-"):
            return "pvp", sid, s["title"]
        if sid.startswith("test-summons"):
            return "summons", sid, s["title"]
        if sid.startswith("event-"):
            return "event", sid, s["title"]
        return "test", sid, s["title"]
    if page == "other":
        return "other", "other-" + slug(f["boss"]), f["boss"]
    return s["section"], s["id"], s["title"]


def gkey(g):
    t = g["title"]
    return (t[4:] if t.startswith("The ") else t).lower()


def page_html(template, page, urls):
    """The viewer template for one page: its title, h1, intro and the three-page nav (placeholders LAB_URL / OTHER_URL stay for sed)."""
    cfg = PAGES[page]
    names = {"eve": PAGES["eve"]["title"], "lab": PAGES["lab"]["title"], "other": PAGES["other"]["title"]}
    nav = []
    for k in ORDER:
        if k == page:
            nav.append('<b>%s</b>' % names[k].replace("&", "&amp;"))
        else:
            nav.append('<a data-page="%s" href="%s">%s</a>' % (k, urls[k], names[k].replace("&", "&amp;")))
    t = names[page].replace("&", "&amp;")
    out = template.replace("<title>Levy Fight Replays</title>", "<title>%s</title>" % t, 1).replace("<h1>LEVY FIGHT REPLAYS</h1>", "<h1>%s</h1>" % t, 1)
    m = re.search(r'<p id="intro">.*?</p>', out, re.S)
    assert m, "viewer template has no intro paragraph"
    out = out[:m.start()] + '<p id="pages">%s</p>\n  <p id="intro">%s</p>' % (" ".join(nav), cfg["intro"].replace("&", "&amp;")) + out[m.end():]
    return out


def tree_stats(d):
    n, b = 0, 0
    for root, _d, names in os.walk(d):
        for x in names:
            n += 1
            b += os.path.getsize(os.path.join(root, x))
    return n, b


def cmd_build(a):
    plan = jload(a.plan)
    live_main = set(plan["kept"]) | set(plan["patched"])      # published paths whose live content is current (kept) or patched (live path, new content)
    src = load_sources(a)
    template = open(os.path.join(HERE, "site", "index.html"), encoding="utf-8").read()
    urls = {"eve": a.main_url, "lab": "LAB_URL", "other": "OTHER_URL"}
    rows, cache = [], {}
    placed = {k: [] for k in ORDER}
    for e in src:
        f = e["f"]
        o = jload(os.path.join(e["dir"], f["file"]))
        ft = features(o, f)
        origin = origin_of(e["orig"])
        page, conf, why, concerns = classify(origin, ft)
        if page == "eve" and f.get("cat") == "other":      # a recording with no boss and no event is not a fight
            page, conf, why, concerns = "other", "medium", ["recorder category other"], ["no boss and no event in the recording"]
        e["page"] = page
        placed[page].append(e)
        rows.append({"id": f["id"], "orig": e["orig"], "origin": origin, "src": e["src"], "page": page, "conf": conf, "boss": f["boss"], "date": (f.get("date") or "")[:16],
                     "cat": f.get("cat"), "result": f["result"], "bytes": f["bytes"], "why": "; ".join(why), "concerns": "; ".join(concerns), "ft": ft})
    ids = collections.Counter(e["f"]["id"] for e in src)
    dup = [i for i, n in ids.items() if n > 1]
    assert not dup, "duplicate fight ids across sources: %s" % dup[:5]
    base = src[0]["base"] if src else {}
    for k in ORDER:
        out = os.path.join(a.out_root, PAGES[k]["dir"])
        if os.path.isdir(out):
            shutil.rmtree(out)
        os.makedirs(os.path.join(out, "data"))
    groups = {k: collections.OrderedDict() for k in ORDER}
    alias = {k: {} for k in ORDER}
    for k in ORDER:
        for e in placed[k]:
            f = e["f"]
            sec, gid, gtitle = group_for(k, e)
            g = groups[k].setdefault((sec, gid), {"id": gid, "title": GROUP_TITLE.get(gid, gtitle), "section": sec, "fights": []})
            if gid in GROUP_INTRO:
                g["intro"] = GROUP_INTRO[gid]
            nf = dict(f)
            g["fights"].append(nf)
            alias[k][e["orig"]] = f["id"]
            dst = os.path.join(a.out_root, PAGES[k]["dir"], f["file"])
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.copyfile(os.path.join(e["dir"], f["file"]), dst)
    for k in ORDER:
        sec_order = {s["id"]: i for i, s in enumerate(PAGES[k]["sections"])}
        sets = sorted(groups[k].values(), key=lambda g: (sec_order[g["section"]], gkey(g)))
        for g in sets:
            g["fights"].sort(key=lambda f: f.get("date") or "", reverse=True)
            g["tally"] = {"win": sum(1 for f in g["fights"] if f["result"] == "win"), "loss": sum(1 for f in g["fights"] if f["result"] == "loss")}
        used = {g["section"] for g in sets}
        secs = [s for s in PAGES[k]["sections"] if s["id"] in used or (k == "other" and s["id"] == "agent")]
        man = {x: base[x] for x in ("current", "eras", "hide") if x in base}
        man.update({"version": 4, "page": k, "sections": secs, "sets": sets, "links": [], "alias": alias[k]})
        if k == "eve":
            moved = {}
            for e in placed["lab"] + placed["other"]:
                tgt = {"p": e["page"], "s": e["f"]["id"]}
                moved[e["f"]["id"]] = tgt
                moved[e["orig"]] = tgt
            man["moved"] = moved
        if k == "other":
            man["linksFirst"] = True
            for name in sorted(os.listdir(os.path.join(a.agent, "agent"))):
                title, ver = AGENT_META.get(name, (name, None))
                man["links"].append({"id": "agent-" + slug(name), "title": title, "ver": ver, "href": "agent/%s/view.html" % name, "note": AGENT_NOTE})
            shutil.copytree(os.path.join(a.agent, "agent"), os.path.join(a.out_root, PAGES[k]["dir"], "agent"))
        jdump(man, os.path.join(a.out_root, PAGES[k]["dir"], "data", "manifest.json"))
        with open(os.path.join(a.out_root, PAGES[k]["dir"], "index.html"), "w", encoding="utf-8") as fh:
            fh.write(page_html(template, k, urls))
    os.makedirs(a.plan_dir, exist_ok=True)
    jdump(rows, os.path.join(a.plan_dir, "classification.json"))
    with open(os.path.join(a.plan_dir, "classification.tsv"), "w", encoding="utf-8") as fh:
        fh.write("page\tconf\tid\torigin\tboss\tdate\tresult\tbytes\tevidence\tconcerns\n")
        for r in sorted(rows, key=lambda r: (ORDER.index(r["page"]), r["conf"], r["date"])):
            fh.write("\t".join(str(x) for x in (r["page"], r["conf"], r["id"], r["origin"], r["boss"], r["date"], r["result"], r["bytes"], r["why"], r["concerns"])) + "\n")
    med = [r for r in rows if r["conf"] != "high"]
    with open(os.path.join(a.plan_dir, "unclassified.txt"), "w", encoding="utf-8") as fh:
        for r in sorted(med, key=lambda r: (r["page"], r["date"])):
            fh.write("%s | %s | %s %s | %s | %s\n" % (r["page"], r["conf"], r["boss"], r["date"], r["id"], r["concerns"]))
    for k in ORDER:
        n, b = tree_stats(os.path.join(a.out_root, PAGES[k]["dir"]))
        print("%s: %d fights, %d files, %d bytes" % (k, len(placed[k]), n, b))
    print("not high confidence: %d (see unclassified.txt)" % len(med))


# ------------------------------------------------------------------ publish steps
def rel_files(d):
    out = {}
    for root, _d, names in os.walk(d):
        for x in names:
            p = os.path.join(root, x)
            out[os.path.relpath(p, d).replace(os.sep, "/")] = p
    return out


def chunk(items, budget=CALL_BUDGET, maxfiles=CALL_FILES - 5):
    """items = [(path, bytes)] grouped so each group stays under the upload budget and the file cap."""
    out, cur, size = [], [], 0
    for p, n in items:
        if cur and (size + n > budget or len(cur) >= maxfiles):
            out.append(cur)
            cur, size = [], 0
        cur.append((p, n))
        size += n
    if cur:
        out.append(cur)
    return out


def step(root, index, files, url=None):
    s = {"file_path": os.path.join(root, index), "root": root, "files": files}
    if url:
        s = {"url": url, **s}
    return s


def cmd_steps(a):
    plan = jload(a.plan)
    roots = {k: os.path.abspath(os.path.join(a.out_root, PAGES[k]["dir"])) for k in ORDER}
    os.makedirs(a.plan_dir, exist_ok=True)
    live_unchanged = set(plan["kept"]) | (set(plan["moved"]) - set(plan["patched"]))   # live path, content identical to what a page stages
    live_data = set(plan["kept"]) | set(plan["moved"]) | set(plan["patched"])
    stage = {k: rel_files(roots[k]) for k in ORDER}
    steps = []

    def emit(name, desc, obj, _ignored=0, nulls=0):
        upload_bytes = os.path.getsize(obj["file_path"])        # the page itself is uploaded in every call
        for v in obj["files"].values():
            if isinstance(v, str):
                upload_bytes += os.path.getsize(os.path.join(obj["root"], v))
            elif isinstance(v, dict) and "from" in v:
                upload_bytes += os.path.getsize(v["from"])
        p = os.path.join(a.plan_dir, name + ".json")
        with open(p, "w") as fh:
            json.dump(obj, fh, indent=1)
        n_files = len(obj["files"]) + 1
        steps.append({"name": name, "desc": desc, "files": n_files, "upload_bytes": upload_bytes, "nulled": nulls, "url": obj.get("url")})

    def fobj(root, rel):
        return rel                                                   # a path under root: uploaded from disk

    # 1. create the Lab page: every unchanged live file is copied server-side from main
    files, up = {}, os.path.getsize(os.path.join(roots["lab"], "index.html"))
    for rel, p in sorted(stage["lab"].items()):
        if rel == "index.html":
            continue
        if rel in live_unchanged:
            files[rel] = {"artifact": a.main_url, "path": rel}
        else:
            files[rel] = rel
            up += os.path.getsize(p)
    emit("step_1_lab_create", "create Levy Lab Fights (no url); unchanged data is copied from main", step(roots["lab"], "index.html", files), up)
    # 2. create the Agents & Other page: view.html uploaded (html cannot be copied), maps copied from main
    files, up = {}, os.path.getsize(os.path.join(roots["other"], "index.html"))
    for rel, p in sorted(stage["other"].items()):
        if rel == "index.html":
            continue
        if rel.startswith("agent/") and not rel.endswith(".html"):
            files[rel] = {"artifact": a.main_url, "path": rel}
        else:
            files[rel] = rel
            up += os.path.getsize(p)
    emit("step_2_other_create", "create Levy Agents & Other (no url); agent maps are copied from main, view.html and the manifest are uploaded", step(roots["other"], "index.html", files), up)
    # 3. second pass on Lab: only its index, now that the Other URL is known
    emit("step_3_lab_index", "update Levy Lab Fights (url = LAB_URL): its index with the Other link filled in", step(roots["lab"], "index.html", {}, "LAB_URL"), os.path.getsize(os.path.join(roots["lab"], "index.html")))
    # main: the page is at its size limit already, so the moved data goes first (size) and every call leaves main consistent
    eve = stage["eve"]
    final_man = jload(os.path.join(roots["eve"], "data", "manifest.json"))
    new_paths = {rel for rel in eve if rel.startswith("data/") and rel != "data/manifest.json" and rel not in live_data}
    changed_paths = {rel for rel in eve if rel.startswith("data/") and rel in set(plan["patched"])}
    interim = json.loads(json.dumps(final_man))
    for g in interim["sets"]:
        g["fights"] = [f for f in g["fights"] if f["file"] not in new_paths]
    interim["sets"] = [g for g in interim["sets"] if g["fights"]]
    interim["alias"] = {k: v for k, v in interim["alias"].items() if any(f["id"] == v for g in interim["sets"] for f in g["fights"])}
    interim_path = os.path.join(a.plan_dir, "main_manifest_interim.json")
    jdump(interim, interim_path)
    moved_nulls = sorted(p for p in plan["moved"])
    agent_nulls = sorted(rel_files(os.path.join(a.agent, "agent")).keys()) if a.agent else []
    agent_nulls = ["agent/" + x for x in agent_nulls]
    files = {"data/manifest.json": {"from": interim_path, "contentType": "application/json"}}
    for p in moved_nulls:
        files[p] = None
    emit("step_4_main_switch", "update main: new index, interim manifest (every fight whose data is already live), null the 152 lab files", step(roots["eve"], "index.html", files, a.main_url),
         os.path.getsize(os.path.join(roots["eve"], "index.html")) + os.path.getsize(interim_path), len(moved_nulls))
    files = {p: None for p in agent_nulls}
    emit("step_5_main_drop_agents", "update main: null the agent files (page 3 holds them now)", step(roots["eve"], "index.html", files, a.main_url), 0, len(agent_nulls))
    todo = sorted(new_paths | changed_paths)
    items = [(p, os.path.getsize(eve[p])) for p in todo]
    for i, grp in enumerate(chunk(items), 1):
        files = {p: p for p, _n in grp}
        emit("step_%d_main_data_%d" % (5 + i, i), "update main: patched and new data files", step(roots["eve"], "index.html", files, a.main_url), sum(n for _p, n in grp))
    last = len(steps) + 1
    emit("step_%d_main_final" % last, "update main: the full manifest", step(roots["eve"], "index.html", {"data/manifest.json": "data/manifest.json"}, a.main_url), os.path.getsize(os.path.join(roots["eve"], "data", "manifest.json")))
    jdump({"steps": steps}, os.path.join(a.plan_dir, "steps.json"))
    for s in steps:
        print("%-24s %4d files %7.2f MB upload, %3d nulled  url=%s" % (s["name"], s["files"], s["upload_bytes"] / 1e6, s["nulled"], s["url"]))


# ------------------------------------------------------------------ add an agent run
def cmd_add_agent(a):
    page = os.path.abspath(a.page)
    mp = os.path.join(page, "data", "manifest.json")
    man = jload(mp)
    name = a.name
    assert re.match(r"^[A-Za-z0-9._-]+$", name), "run name: letters, digits, dot, dash, underscore"
    dst = os.path.join(page, "agent", name)
    if a.run:  # build the replay viewer from a raw run folder (run.jsonl, view.jsonl, maps/) first
        import tempfile
        sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "tools", "agents"))
        import runview
        a.from_dir = tempfile.mkdtemp(prefix="agentview_")
        runview.build(a.run, a.from_dir, stream=a.stream)
    assert a.from_dir, "give --from DIR (a built viewer) or --run RUN_DIR (a raw run folder)"
    assert os.path.exists(os.path.join(a.from_dir, "view.html")), "%s has no view.html" % a.from_dir
    assert not any(l["id"] == "agent-" + slug(name) for l in man["links"]), "run %s is already listed" % name
    if os.path.abspath(a.from_dir) != os.path.abspath(dst):
        if os.path.isdir(dst):
            shutil.rmtree(dst)
        shutil.copytree(a.from_dir, dst)
    n, b = tree_stats(page)
    assert b <= PAGE_BYTES and n + 1 <= PAGE_FILES, "page would be over its limits: %d files, %d bytes" % (n, b)
    title = a.title
    if not title:
        m = re.search(r"<title>(.*?)</title>", open(os.path.join(dst, "view.html"), encoding="utf-8").read(), re.S)
        title = m.group(1) if m else name
    man["links"].append({"id": "agent-" + slug(name), "title": title, "ver": a.ver, "href": "agent/%s/view.html" % name, "note": a.note or AGENT_NOTE})
    jdump(man, mp)
    rel = rel_files(dst)
    items = [("agent/%s/%s" % (name, r), os.path.getsize(p)) for r, p in sorted(rel.items())]
    grps = chunk(items)
    os.makedirs(a.plan_dir, exist_ok=True)
    for i, grp in enumerate(grps, 1):
        files = {p: p for p, _n in grp}
        if i == len(grps):
            files["data/manifest.json"] = "data/manifest.json"
        suffix = "" if len(grps) == 1 else "_%d" % i
        out = os.path.join(a.plan_dir, "step_add_agent_%s%s.json" % (name, suffix))
        with open(out, "w") as fh:
            json.dump(step(page, "index.html", files, "OTHER_URL"), fh, indent=1)
        print("wrote %s: %d files, %.1f MB" % (out, len(files) + 1, sum(n for _p, n in grp) / 1e6))
    print("page now %d files, %.1f MB of %.0f MB; room left %.1f MB (keep 120 MB free for three more runs)" % (n, b / 1e6, PAGE_BYTES / 1e6, (PAGE_BYTES - b) / 1e6))


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)
    b = sub.add_parser("build")
    b.add_argument("--v2", required=True)
    b.add_argument("--lab", required=True)
    b.add_argument("--more", required=True)
    b.add_argument("--agent", required=True)
    b.add_argument("--plan", required=True)
    b.add_argument("--out-root", required=True)
    b.add_argument("--plan-dir", required=True)
    b.add_argument("--main-url", default=MAIN_URL)
    s = sub.add_parser("steps")
    s.add_argument("--out-root", required=True)
    s.add_argument("--plan-dir", required=True)
    s.add_argument("--plan", required=True)
    s.add_argument("--agent", help="the agent dir that holds agent/<run>/ as published on main (for the nulls)")
    s.add_argument("--main-url", default=MAIN_URL)
    g = sub.add_parser("add-agent")
    g.add_argument("--page", required=True)
    g.add_argument("--name", required=True)
    g.add_argument("--from", dest="from_dir", help="a folder that already holds view.html")
    g.add_argument("--run", help="a raw run folder (run.jsonl, view.jsonl, maps/); the viewer is built from it")
    g.add_argument("--stream", help="agent.stdout for the thought bubbles (found next to the run when omitted)")
    g.add_argument("--title")
    g.add_argument("--ver")
    g.add_argument("--note")
    g.add_argument("--plan-dir", required=True)
    a = ap.parse_args()
    {"build": cmd_build, "steps": cmd_steps, "add-agent": cmd_add_agent}[a.cmd](a)


if __name__ == "__main__":
    main()
