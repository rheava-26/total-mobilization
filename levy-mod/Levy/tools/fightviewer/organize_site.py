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

  python3 organize_site.py --src OLD_SITE_DIR --agent AGENT_DIR --index NEW_INDEX.html --out OUT_DIR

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


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", required=True)
    ap.add_argument("--agent", required=True)
    ap.add_argument("--index", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()

    old = json.load(open(os.path.join(a.src, "data", "manifest.json")))
    out_data = os.path.join(a.out, "data")
    os.makedirs(out_data, exist_ok=True)

    entries, fixes, glued = [], [], []
    for s in old["sets"]:
        for f in s["fights"]:
            entries.append((s, f))

    used = set()
    alias = {}
    groups = collections.OrderedDict()          # (section, group key) -> set dict
    stats = collections.Counter()
    for s, f in entries:
        raw = json.load(open(os.path.join(a.src, f["file"])))
        cat = category(f, s["id"])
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
        # the date and the id the entry is known by
        date = (f.get("date") or "")[:16]
        stamp = date.replace("T", "-").replace(":", "-") if date else "undated"
        word = WORD_OF.get(res, res)
        epm = re.search(r"_ep(\d+)", f.get("src", ""))
        if cat == "boss":
            sid = "%s-%s-%s" % (slug(boss), stamp, word) + ("-ep" + epm.group(1) if epm else "")
        elif cat == "event":
            ev = f.get("event") or "event"
            sid = "event-%s-%s%s-%s" % (slug(ev), stamp, "-lab" if s["id"] == "events" else "", word) if s["id"] != "events" else "event-%s-lab-%s" % (slug(ev), slug(f["id"].split("__", 1)[1], 50))
        elif cat == "pvp":
            sid = "pvp-" + slug(f["id"].split("__", 1)[1], 80)
        else:
            sid = {"recorder-lab": "lab-recorder", "labcompare": "lab-compare", "summons-player-vs-levy": "test-summons"}.get(s["id"], "other") + "-" + slug(f["id"].split("__", 1)[1], 70)
        base, n = sid, 1
        while sid in used:
            n += 1
            sid = "%s-%d" % (base, n)
        used.add(sid)
        alias[f["id"]] = sid

        changed = (boss != old_boss) or (res != old_res and cat in ("boss", "event")) or (cat == "boss" and (raw.get("end") or {}).get("result") not in (None, word))
        idword = re.search(r"-(won|lost|ended|fled)(-\d+)?(-ep\d+)?$", f["id"])
        if boss != old_boss or (cat == "boss" and (res != old_res or (idword and idword.group(1) != word))) or (cat == "event" and res != old_res):
            fixes.append((f["id"], old_boss + ("" if not idword else " [id says " + idword.group(1) + "]"), old_res, boss, res))
        newf = dict(f)
        newf.update({"id": sid, "file": "data/%s.json" % sid, "boss": boss, "result": res, "cat": cat})
        if cat == "boss" and f.get("rule") is not None:
            newf["rule"] = WORD_OF.get(res, res)
        if s["id"] in ("events", "recorder-lab", "labcompare", "summons-player-vs-levy"):
            newf["lab"] = True
        # data file: byte for byte unless the recording's own header/end carry a wrong name or result
        dst = os.path.join(out_data, sid + ".json")
        if changed:
            patch_json(raw, boss, WORD_OF.get(res) if cat == "boss" else None, old_boss)
            with open(dst, "w", encoding="utf-8") as fh:
                json.dump(raw, fh, separators=(",", ":"), ensure_ascii=False)
            newf["bytes"] = os.path.getsize(dst)
        else:
            shutil.copyfile(os.path.join(a.src, f["file"]), dst)

        # which group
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
        g = groups.setdefault((sec, key), {"id": sec + "-" + slug(key), "title": title, "section": sec, "fights": []})
        if s["id"] in ("recorder-lab", "labcompare", "summons-player-vs-levy", "events") and s.get("intro"):
            g["intro"] = s["intro"]
        g["fights"].append(newf)
        stats[cat] += 1

    # order: groups within a section alphabetically (ignoring "The "), fights newest first
    def gkey(g):
        t = g["title"]
        return (t[4:] if t.startswith("The ") else t).lower()
    sec_order = {s["id"]: i for i, s in enumerate(SECTIONS)}
    sets = sorted(groups.values(), key=lambda g: (sec_order[g["section"]], gkey(g)))
    for g in sets:
        g["fights"].sort(key=lambda f: f.get("date") or "", reverse=True)
        w = sum(1 for f in g["fights"] if f["result"] == "win")
        l = sum(1 for f in g["fights"] if f["result"] == "loss")
        g["tally"] = {"win": w, "loss": l}

    links = []
    for name in sorted(os.listdir(os.path.join(a.agent, "agent"))):
        links.append({"id": "agent-" + slug(name), "title": {"ada-1": "Pvt. Ada, first run", "ada-2": "Pvt. Ada, second run"}.get(name, name), "ver": {"ada-1": "3.1.17", "ada-2": "3.1.18"}.get(name),
                      "href": "agent/%s/view.html" % name, "note": "A whole session played by an agent. Opens its own page."})

    man = {k: v for k, v in old.items() if k not in ("sets", "default")}
    man.update({"version": 3, "sections": SECTIONS, "sets": sets, "links": links, "alias": alias})
    json.dump(man, open(os.path.join(out_data, "manifest.json"), "w"), separators=(",", ":"))

    shutil.copyfile(a.index, os.path.join(a.out, "index.html"))
    shutil.copytree(os.path.join(a.agent, "agent"), os.path.join(a.out, "agent"), dirs_exist_ok=True)
    files, total = {}, 0
    for root, _d, names in os.walk(a.out):
        for nme in names:
            p = os.path.join(root, nme)
            rel = os.path.relpath(p, a.out)
            if rel == "files.json":
                continue
            files[rel] = rel
            total += os.path.getsize(p)
    json.dump(files, open(os.path.join(a.out, "files.json"), "w"), indent=0)
    n_out = sum(len(g["fights"]) for g in sets)
    print("fights in %d, out %d; per category %s" % (len(entries), n_out, dict(stats)))
    print("glued recordings met: %s" % (glued or "none"))
    print("labels/results changed (%d):" % len(fixes))
    for fid, ob, orr, nb, nr in fixes:
        print("  %-70s %-30s %-7s -> %-30s %s" % (fid[:70], ob[:30], orr, nb[:30], nr))
    print("files %d, bytes %d (%.1f MiB)" % (len(files) + 1, total, total / 1048576.0))


if __name__ == "__main__":
    main()
