#!/usr/bin/env python3
"""Reorganize a published fight-replay site into one entry per fight, in sections, with one hash route per fight.

Reads an existing site (data/manifest.json + data/*.json, page format v5) and writes a new one:

  Boss fights   (one group per boss, newest first)
  Events        (invasions, moons, pillars; lab pillar runs are marked "lab")
  PvP lab       (levy army against levy army; the result is the side that won)
  Tests and labs
  Agent runs    (links to the agent view pages, copied as they are)
  Other         (listed only when something does not fit the rest)

Every fight gets a slug (ASCII letters, digits, hyphens) that is its id, its data file name and its #hash route. Old ids still open through
manifest.alias. Nothing is dropped: the number of fights in equals the number out, and the tool says so.

What it fixes, by the recorder's rules (tools/recview/recrules.py):
  - a boss fight's result is re-read by the kill rule (recwin), not taken from the file name;
  - boss names that the recorder wrote badly ("Draedon" for the Exo Mechs, "Moon Lord s Core", lost commas);
  - a recording that holds several fights is found with recrules.sequence_spans and reported (the live page has none; the glued ones are
    recordings that were never published, they are cut by recview --episodes / make_site before they get here).
  - PvP matches show the winning side, not a boss result; summons and lab runs are marked as tests.

  python3 organize_site.py --src OLD_SITE_DIR [--extra MAKE_SITE_DIR] --agent AGENT_DIR --index NEW_INDEX.html --out MAIN_DIR --out-lab LAB_DIR [--main-url URL --lab-url URL]

Two pages: MAIN (Eve's boss fights, events, agent runs, plus --extra: her recordings that were never published, boss rushes already cut) and LAB (PvP lab,
tests and labs, the pillar army-size runs). A fight that is already published keeps its data file path; the slug is only its #route.

OLD_SITE_DIR holds data/manifest.json and data/*.json. AGENT_DIR holds agent/<name>/view.html (+ maps/). OUT_DIR gets index.html, data/, agent/ and files.json.
"""
import argparse, json, os, re, shutil, sys, collections

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "tools", "recview"))
import compact, recrules  # noqa: E402

RESULT_OF = {"won": "win", "lost": "loss", "fled": "fled", "ended": "ended"}
WORD_OF = {"win": "won", "loss": "lost", "fled": "fled", "ended": "ended", "timeout": "timeout", "survived": "survived", "interrupted": "interrupted"}

SECTIONS = [
    {"id": "boss", "title": "Boss fights", "intro": "One fight per entry, grouped by boss, newest first."},
    {"id": "event", "title": "Events", "intro": "Invasions, moons and the Celestial Pillars. Each entry is one event from its first wave to its last."},
    {"id": "pvp", "title": "PvP lab", "intro": "Levy armies against each other in a small arena. The result is the side that won."},
    {"id": "test", "title": "Tests and labs", "intro": "Lab runs and checks made to measure the levies. They are not real fights."},
    {"id": "agent", "title": "Agent runs", "intro": "Whole sessions played by an agent. Each opens its own page."},
    {"id": "other", "title": "Other", "intro": "Recordings that fit none of the sections above."},
]

NAME_FIX = {
    "Moon Lord s Core": "Moon Lord",
    "Supreme Witch  Calamitas": "Supreme Witch, Calamitas",
    "Yharon  Dragon of Rebirth": "Yharon, Dragon of Rebirth",
    "Leviathan and Anahita": "Anahita and the Leviathan",
    "Anahita": "Anahita and the Leviathan",
}


def slug(s, keep=60):
    s = re.sub(r"[^a-z0-9]+", "-", (s or "").lower()).strip("-")
    return s[:keep].strip("-") or "x"


def fix_boss(name, src, kind):
    n = re.sub(r"\s+", " ", name or "").strip() if name not in NAME_FIX else name
    if n in NAME_FIX:
        return NAME_FIX[n]
    if kind != "event" and n.startswith("Draedon"):
        return "Exo Mechs"          # the Exo Mechs fight starts with Draedon's name; the fight is the five mechs
    return n


def category(f, setid):
    if f.get("cat") in ("pvp", "event", "other") and setid != "eve":      # a page built after the recorder wrote categories says what each fight is
        return f["cat"]
    if f.get("pvp"):
        return "pvp"
    if f.get("kind") == "event":
        return "event"
    if setid in ("recorder-lab", "labcompare", "summons-player-vs-levy"):
        return "test"
    if setid == "eve":
        return "boss"
    return "other"


def patch_json(o, new_boss, new_result_word, old_boss):
    """Put the corrected name and result into the recording's own header and end record."""
    h = o.get("hdr") or {}
    if "boss" in h and new_boss:
        h["boss"] = new_boss
    m = h.get("meta")
    if isinstance(m, dict) and "bossName" in m and new_boss:
        m["bossName"] = new_boss
    e = o.get("end")
    if isinstance(e, dict):
        if "bossName" in e and new_boss:
            e["bossName"] = new_boss
        if new_result_word and e.get("result") != new_result_word:
            e["result"] = new_result_word


def to_rows(o):
    rows = [dict(o["hdr"], k="hdr")]
    for a in o.get("arenas") or []:
        rows.append(dict(a, k="arena"))
    if o.get("cam"):
        rows.append(dict(o["cam"], k="cam"))
    for f in o["frames"]:
        rows.append(dict(f, k="f"))
    for e in o["events"]:
        rows.append(dict(e, k="e"))
    if o.get("names"):
        rows.append(dict(o["names"], k="names"))
    for t, imp in (o.get("nt") or {}).items():
        rows.append({"k": "nt", "type": int(t), "imp": imp})
    if o.get("end"):
        rows.append(dict(o["end"], k="end"))
    return rows


EXO_NAMES = re.compile(r"\b(Ares|Thanatos|Artemis|Apollo|Hades|XF|XM|XS)\b", re.I)


def main_boss_names(o):
    """Names of the main bosses (not parts, not event NPCs) the frames show, from the recording's own name table."""
    nm = (o.get("names") or {}).get("npcs", {})
    seen = set()
    for fr in o["frames"]:
        for b in fr.get("b", []):
            if b[13] == 0 and not recrules.is_event_npc(b[0]):
                seen.add(nm.get(str(b[0]), "?"))
    return seen


def new_boss_name(boss, src, names):
    """The name of a fight from a recording that was never published: the recorder's name cleaned the same way, glitch names from the name table, a worm's
    segments and Moon Lord's parts as one boss, the Exo Mechs by their mechs (Draedon alone is not them)."""
    b = re.sub(r"\s+", " ", boss or "").strip()
    b = NAME_FIX.get(boss) or NAME_FIX.get(b) or b
    if any(EXO_NAMES.search(n_) for n_ in names):
        return "Exo Mechs"
    if "XG-07 Mars" in names:
        return "XG-07 Mars"
    if not re.search(r"[A-Za-z]{3}", b) or not b.isascii():
        clean = sorted(n_ for n_ in names if n_.isascii() and re.search(r"[A-Za-z]{3}", n_))
        if clean:
            return clean[0]
        return "Unknown boss (???)"
    toks = re.split(r", | and ", b)
    if len(toks) > 1 and len(set(toks)) == 1:
        return toks[0]
    if len(toks) > 1 and all(t.startswith("Moon Lord") for t in toks):
        return "Moon Lord"
    return b.replace("and The Leviathan", "and the Leviathan")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", required=True, help="the live site (data/manifest.json + data/*.json)")
    ap.add_argument("--extra", help="a make_site output with Eve's recordings that were never published (its set is treated as her fights)")
    ap.add_argument("--agent", required=True)
    ap.add_argument("--index", required=True)
    ap.add_argument("--out", required=True, help="the main page (her real fights, events, agent runs)")
    ap.add_argument("--out-lab", required=True, help="the lab page (PvP lab, tests and labs, the pillar army-size runs)")
    ap.add_argument("--out-more", help="a third page (part 2) for the newly added recordings that do not fit the main page's budget")
    ap.add_argument("--budget", type=int, default=240000000, help="bytes a page may hold")
    ap.add_argument("--more-url", default="MORE_URL")
    ap.add_argument("--main-url", default="MAIN_URL")
    ap.add_argument("--lab-url", default="LAB_URL")
    a = ap.parse_args()

    old = json.load(open(os.path.join(a.src, "data", "manifest.json")))
    outs = {"main": a.out, "lab": a.out_lab}
    if a.out_more:
        outs["more"] = a.out_more
    for o_ in outs.values():
        os.makedirs(os.path.join(o_, "data"), exist_ok=True)

    entries, fixes, glued = [], [], []
    for s in old["sets"]:
        for f in s["fights"]:
            entries.append((s, f, a.src, False))
    if a.extra:
        ex = json.load(open(os.path.join(a.extra, "data", "manifest.json")))
        for s in ex["sets"]:
            for f in s["fights"]:
                entries.append(({"id": "eve", "title": s["title"]}, f, a.extra, True))

    # which recording days of the new fights fit the main page: its published fights and the agent runs first, then the newest day first while the budget holds
    more_days = set()
    if a.extra:
        base_bytes = sum(f["bytes"] for s in old["sets"] if s["id"] == "eve" for f in s["fights"]) + 1700000
        for dp, _dn, fn in os.walk(os.path.join(a.agent, "agent")):
            base_bytes += sum(os.path.getsize(os.path.join(dp, x)) for x in fn)
        days = collections.OrderedDict()
        for s in ex["sets"]:
            for f in s["fights"]:
                days[(f.get("date") or "")[:10]] = days.get((f.get("date") or "")[:10], 0) + f["bytes"]
        for day in sorted(days, reverse=True):
            if base_bytes + days[day] <= a.budget:
                base_bytes += days[day]
            else:
                more_days.add(day)
        print("main page budget: days that go to part 2: %s" % sorted(more_days))
    used = set()
    alias = {k: {} for k in outs}
    groups = {k: collections.OrderedDict() for k in outs}
    stats = collections.Counter()
    plan = {"moved": [], "patched": [], "new": [], "new_more": [], "kept": []}      # published paths: moved to the lab page, patched in place, new, unchanged
    newlist = []
    for s, f, base_dir, is_new in entries:
        raw = json.load(open(os.path.join(base_dir, f["file"])))
        cat = category(f, s["id"])
        if is_new:
            cat = "event" if f.get("kind") == "event" else "boss"
        kind = f.get("kind")
        old_boss, old_res = f["boss"], f["result"]
        boss = fix_boss(old_boss, f.get("src", ""), kind)
        res = old_res
        if cat == "boss":
            o = json.loads(json.dumps(raw))
            compact.expand(o)
            rows = to_rows(o)
            sp = recrules.sequence_spans(rows)
            if len(sp) > 1:
                glued.append((f["id"], len(sp)))
            cls = recrules.classify(rows)["result"]
            res = RESULT_OF.get(cls, old_res)
            if is_new:
                boss = new_boss_name(f["boss"], f.get("src", ""), main_boss_names(o))
        elif cat == "event":
            o = json.loads(json.dumps(raw))
            compact.expand(o)
            ce = recrules.classify_event(to_rows(o))
            wmap = {"won": "win", "lost": "loss"}
            if ce["main"] and ce["main"] != f.get("event"):
                fixes.append((f["id"], "event " + str(f.get("event")), old_res, "event " + ce["main"], "(main event)"))
                f["event"] = ce["main"]
            res = wmap.get(ce["result"], ce["result"])
        elif cat == "pvp":
            w = (f["pvp"] or {}).get("win")
            res = "pvpa" if w == "a" else "pvpb" if w == "b" else ("cut" if f["pvp"].get("cut") else "draw")
        elif s["id"] == "summons-player-vs-levy":
            res = "test"
        elif s["id"] == "recorder-lab" and f.get("rule") is None and old_res == "loss":
            res = "ended"     # the lab stopped the run (the recording says "interrupted"), nobody lost
        lab = (not is_new) and s["id"] in ("events", "recorder-lab", "labcompare", "summons-player-vs-levy")
        page = "lab" if (cat in ("pvp", "test") or lab) else "more" if (is_new and (f.get("date") or "")[:10] in more_days) else "main"
        date = (f.get("date") or "")[:16]
        stamp = date.replace("T", "-").replace(":", "-") if date else "undated"
        word = WORD_OF.get(res, res)
        epm = re.search(r"_ep(\d+)", f.get("src", "")) or re.search(r"-ep(\d+)$", f["id"] if is_new else "")
        if cat == "boss":
            sid = "%s-%s-%s" % (slug(boss), stamp, word) + ("-ep" + epm.group(1) if epm else "")
        elif cat == "event":
            ev = f.get("event") or "event"
            sid = "event-%s-%s-%s" % (slug(ev), stamp, word) if s["id"] != "events" else "event-%s-lab-%s" % (slug(ev), slug(f["id"].split("__", 1)[1], 50))
        elif cat == "pvp":
            sid = "pvp-" + slug(f["id"].split("__", 1)[1], 80)
        else:
            sid = {"recorder-lab": "lab-recorder", "labcompare": "lab-compare", "summons-player-vs-levy": "test-summons"}.get(s["id"], "other") + "-" + slug(f["id"].split("__", 1)[1], 70)
        base, n = sid, 1
        while sid in used:
            n += 1
            sid = "%s-%d" % (base, n)
        used.add(sid)
        alias[page][f["id"]] = sid

        changed = (boss != old_boss) or (res != old_res and cat in ("boss", "event")) or (cat == "boss" and (raw.get("end") or {}).get("result") not in (None, word))
        if is_new:
            changed = changed and (boss != old_boss or (raw.get("end") or {}).get("result") not in (None, word))
        idword = re.search(r"-(won|lost|ended|fled)(-\d+)?(-ep\d+)?$", f["id"])
        if (not is_new) and (boss != old_boss or (cat == "boss" and (res != old_res or (idword and idword.group(1) != word))) or (cat == "event" and res != old_res)):
            fixes.append((f["id"], old_boss + ("" if not idword else " [id says " + idword.group(1) + "]"), old_res, boss, res))
        # PUBLISHED PATHS STAY: an entry already live keeps its data file path, the slug is only its #route; a new one gets data/<slug>.json
        path = f["file"] if not is_new else "data/%s.json" % sid
        newf = dict(f)
        newf.update({"id": sid, "file": path, "boss": boss, "result": res, "cat": cat})
        if cat == "boss" and f.get("rule") is not None:
            newf["rule"] = WORD_OF.get(res, res)
        if lab:
            newf["lab"] = True
        dst = os.path.join(outs[page], path)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        if changed:
            patch_json(raw, boss, WORD_OF.get(res) if cat == "boss" else None, old_boss)
            with open(dst, "w", encoding="utf-8") as fh:
                json.dump(raw, fh, separators=(",", ":"), ensure_ascii=False)
            newf["bytes"] = os.path.getsize(dst)
        else:
            shutil.copyfile(os.path.join(base_dir, f["file"]), dst)
        if is_new:
            plan["new" if page == "main" else "new_more"].append(path)
            newlist.append((sid, boss, res, f.get("date"), f.get("src")))
        elif page == "lab":
            plan["moved"].append(path)
            if changed:
                plan["patched"].append(path)
        elif changed:
            plan["patched"].append(path)
        else:
            plan["kept"].append(path)

        if cat == "boss":
            key, title, sec = boss, boss, "boss"
        elif cat == "event":
            if s["id"] == "events":
                key, title = "pillars-lab", "Celestial Pillars: lab runs (army size)"
            else:
                key, title = f.get("event") or "event", recrules.EVENT_NAMES.get(f.get("event"), boss)
            sec = "event"
        elif cat == "pvp":
            key, title, sec = f["boss"], f["boss"], "pvp"
        else:
            key, title, sec = s["id"], s["title"], "test"
        g = groups[page].setdefault((sec, key), {"id": sec + "-" + slug(key), "title": title, "section": sec, "fights": []})
        if s["id"] in ("recorder-lab", "labcompare", "summons-player-vs-levy", "events") and s.get("intro") and not is_new:
            g["intro"] = s["intro"]
        g["fights"].append(newf)
        stats[(page, cat)] += 1

    def gkey(g):
        t = g["title"]
        return (t[4:] if t.startswith("The ") else t).lower()
    sec_order = {s["id"]: i for i, s in enumerate(SECTIONS)}
    links = []
    for name in sorted(os.listdir(os.path.join(a.agent, "agent"))):
        links.append({"id": "agent-" + slug(name), "title": {"ada-1": "Pvt. Ada, first run", "ada-2": "Pvt. Ada, second run"}.get(name, name), "ver": {"ada-1": "3.1.17", "ada-2": "3.1.18"}.get(name),
                      "href": "agent/%s/view.html" % name, "note": "A whole session played by an agent. Opens its own page."})
    summary = {}
    for page, out in outs.items():
        sets = sorted(groups[page].values(), key=lambda g: (sec_order[g["section"]], gkey(g)))
        for g in sets:
            g["fights"].sort(key=lambda f: f.get("date") or "", reverse=True)
            g["tally"] = {"win": sum(1 for f in g["fights"] if f["result"] == "win"), "loss": sum(1 for f in g["fights"] if f["result"] == "loss")}
        used_secs = {g["section"] for g in sets}
        secs = [s for s in SECTIONS if s["id"] in used_secs or (s["id"] == "agent" and page == "main")]
        if page == "more":
            secs = [dict(s, intro="Eve's boss fights from the recordings that did not fit the main page, one fight per entry, newest first.") if s["id"] == "boss" else s for s in secs]
        man = {k: v for k, v in old.items() if k not in ("sets", "default")}
        man.update({"version": 3, "sections": secs, "sets": sets, "links": links if page == "main" else [], "alias": alias[page]})
        json.dump(man, open(os.path.join(out, "data", "manifest.json"), "w"), separators=(",", ":"))
        idx = open(a.index, encoding="utf-8").read()
        marker = '<p id="intro">'
        assert marker in idx
        if page == "main":
            link = '<p id="pages" style="margin:0;color:var(--dim);font-size:13px">Lab runs (PvP, tests, pillar army sizes): <a href="%s" style="color:var(--cyan)">Levy Lab Replays</a>' % a.lab_url
            if a.out_more:
                link += ' &middot; More of Eve\'s fights (part 2): <a href="%s" style="color:var(--cyan)">Levy Fight Replays, part 2</a>' % a.more_url
            link += '</p>\n  '
        elif page == "more":
            link = '<p id="pages" style="margin:0;color:var(--dim);font-size:13px">Part 2 of Eve\'s real fights. Main page: <a href="%s" style="color:var(--cyan)">Levy Fight Replays</a> &middot; <a href="%s" style="color:var(--cyan)">Levy Lab Replays</a></p>\n  ' % (a.main_url, a.lab_url)
            idx = idx.replace("<title>Levy Fight Replays</title>", "<title>Levy Fight Replays Part 2</title>").replace("<h1>LEVY FIGHT REPLAYS</h1>", "<h1>LEVY FIGHT REPLAYS, PART 2</h1>")
            idx = idx.replace('"Levy Fight Replays"', '"Levy Fight Replays, part 2"').replace("- Levy Fight Replays", "- Levy Fight Replays, part 2")
        else:
            link = '<p id="pages" style="margin:0;color:var(--dim);font-size:13px">Eve\'s real fights: <a href="%s" style="color:var(--cyan)">Levy Fight Replays</a></p>\n  ' % a.main_url
            idx = idx.replace("<title>Levy Fight Replays</title>", "<title>Levy Lab Replays</title>").replace("<h1>LEVY FIGHT REPLAYS</h1>", "<h1>LEVY LAB REPLAYS</h1>")
            idx = idx.replace('"Levy Fight Replays"', '"Levy Lab Replays"').replace("- Levy Fight Replays", "- Levy Lab Replays")
        idx = idx.replace(marker, link + marker, 1)
        open(os.path.join(out, "index.html"), "w", encoding="utf-8").write(idx)
        if page == "main":
            shutil.copytree(os.path.join(a.agent, "agent"), os.path.join(out, "agent"), dirs_exist_ok=True)
        files, total = {}, 0
        for root, _d, names in os.walk(out):
            for nme in names:
                p = os.path.join(root, nme)
                rel = os.path.relpath(p, out)
                if rel == "files.json":
                    continue
                files[rel] = rel
                total += os.path.getsize(p)
        json.dump(files, open(os.path.join(out, "files.json"), "w"), indent=0)
        summary[page] = (sum(len(g["fights"]) for g in sets), len(files) + 1, total + os.path.getsize(os.path.join(out, "files.json")))
    json.dump(plan, open(os.path.join(os.path.dirname(os.path.abspath(a.out)), "organize_plan.json"), "w"), indent=0)
    print("per page/category: %s" % {"%s/%s" % k: v for k, v in stats.items()})
    print("glued recordings met: %s" % (glued or "none"))
    print("labels/results changed on published entries (%d):" % len(fixes))
    for fid, ob, orr, nb, nr in fixes:
        print("  %-70s %-30s %-7s -> %-30s %s" % (fid[:70], ob[:30], orr, nb[:30], nr))
    print("new entries (%d):" % len(newlist))
    for sid, b_, r_, d_, s_ in sorted(newlist, key=lambda x: x[3] or ""):
        print("  %-60s %-28s %-7s %s  <- %s" % (sid[:60], b_[:28], r_, (d_ or "")[:16], s_))
    for page, (n_, f_, t_) in summary.items():
        print("%s page: %d fights, %d files, %d bytes (%.1f MiB)" % (page, n_, f_, t_, t_ / 1048576.0))
    print("paths: moved to lab %d, patched in place %d, new on main %d, new on part 2 %d, unchanged on main %d" % (len(plan["moved"]), len(plan["patched"]), len(plan["new"]), len(plan["new_more"]), len(plan["kept"])))


if __name__ == "__main__":
    main()
