#!/usr/bin/env python3
"""The recorder's fight rules, applied to recordings already on disk. Python 3, standard library only.

Shared by recview.py (--episodes, --split) and the site builders (fightviewer/make_site.py, curate_site.py), so an old file reads the same
way a format 11 recording is written. The C# originals are FightRecorder.DecideResult / LostWindowTicks / EventNpcTypes; the format doc is the
comment at the top of FightRecFormat.cs.

RESULT RULE  (won | lost | fled | ended)
  won     the last boss was killed (bdeath with the death hook, kh 1, or life 0; an old bdeath with no kh that no lethal blow explains, right after the commander's fall, is a boss that left).
  lost    a boss left alive (bdespawn) and the COMMANDER's fall is why: she was dead at that moment, or her latest cdeath is within
          LOST_WINDOW ticks (60 s) before it. A boss with no living player to target despawns, so her death reads as the boss leaving.
  fled    a boss left alive while the commander was alive and not recently fallen: dawn, distance, a timer. The army is not part of the
          rule: levies dead, alive or targeted change nothing, only the commander counts.
  ended   no boss end (the 20 minute limit, the recorder stopped, no boss) with no commander death; with a death and a boss seen: lost.

EVENT NPCs are not bosses: the four Celestial Pillars, the Martian Saucer and its parts, the Flying Dutchman and its cannons and the
Pumpkin Moon / Frost Moon wave bosses never start, extend or merge into a boss fight. Recordings made before format 11 kept the pillars in the
fight, so a Lunatic Cultist win became "Cultist, Solar Pillar, ... lost" and a pillar standing from the start glued every later boss into one
file. episodes() cuts such a file where no real boss stood for longer than the recorder's own grace and reads each part by the rule above.
"""
import copy, datetime, re

TICKS = 60
LOST_WINDOW = 60 * TICKS          # FightRecorder.LostWindowTicks
REDERIVE_WINDOW = 10 * TICKS      # FightAnalysis.RederiveWindowTicks: an old bdeath this soon after a cdeath, with no hook and no lethal blow, is a despawn
AUTO_GRACE = 300                  # FightRecorder.AutoGraceTicks: an automatic recording ends this long after the last boss is gone
LEAD = 60                         # ticks kept before an episode's first boss frame (the real recorder starts a little before the boss is in view)
DEAD_FLAG = 8192                  # frame p[5]: the commander is dead

# NPC ids (Terraria): pillars Solar 517, Vortex 422, Nebula 507, Stardust 493; Martian Saucer 392 turret 393 cannon 394 core 395; Flying Dutchman 491 and its cannon 492;
# Mourning Wood 325, Pumpking 327 and its blade 328, Everscream 344, Ice Queen 345, Santa-NK1 346
EVENT_NPC_TYPES = frozenset([517, 422, 507, 493, 392, 393, 394, 395, 491, 492, 325, 327, 328, 344, 345, 346])


def is_event_npc(t):
    return t in EVENT_NPC_TYPES


def decide(outcome, cmd_deaths, dead_at_end, end_tick, last_death_tick, bosses_seen=1):
    """FightRecorder.DecideResult. outcome: killed | despawn | none."""
    if outcome == "killed":
        return "won"
    if outcome == "despawn":
        fell = cmd_deaths > 0 and last_death_tick is not None and last_death_tick >= 0 and -10 <= end_tick - last_death_tick <= LOST_WINDOW
        return "lost" if (dead_at_end or fell) else "fled"
    return "lost" if cmd_deaths > 0 and bosses_seen > 0 else "ended"


def _frames(rows):
    return [r for r in rows if r.get("k") == "f"]


def _events(rows):
    return [r for r in rows if r.get("k") == "e"]


def dead_at(frames, tick):
    """True when the commander's last frame at or before tick has the dead flag."""
    last = None
    for f in frames:
        if f["t"] > tick:
            break
        last = f
    return bool(last and len(last.get("p", [])) > 5 and int(last["p"][5]) & DEAD_FLAG)


def end_is_kill(e, deaths):
    """Whether a bdeath / bdespawn event really is a kill (FightRecorder's kill rule: the death hook ran, or life 0).
    A file with the "kh" field (written since 2026-11-20) is read as written. An older file has no proof of a hook, and its recorder called a boss killed
    when it vanished within a second of a hit that left it under 1% life, so a commander's fall followed by a despawn read as a win (the Devourer of
    Gods at 14542 of 1836000). Such a bdeath is a boss that LEFT: no kh, life above 1 (Calamity's death animation sits at 1) and above the last hit's
    damage (a lethal blow explains that), within REDERIVE_WINDOW (10 s) after a cdeath: no living player, so the game removed it. A longer gap (she respawned, the army went on hitting)
    is not enough on its own and is only listed by suspect_end. `deaths` = the commander's cdeath ticks."""
    if e.get("e") != "bdeath":
        return False
    if "kh" in e:
        return True
    life, hd = e.get("life", 0), e.get("hd", 0) or 0
    if life > max(1, hd) and any(e["t"] - REDERIVE_WINDOW <= d <= e["t"] + 10 for d in deaths):
        return False
    return True


def suspect_end(e, deaths):
    """A bdeath with no kh whose life no lethal blow explains but with no recent commander fall: kept as won, listed for a human to look at."""
    return e.get("e") == "bdeath" and "kh" not in e and e.get("life", 0) > max(1, e.get("hd", 0) or 0) and end_is_kill(e, deaths)


def final_end(events):
    """The event naming the end of a fight: among bdeath / bdespawn events (event NPCs left out), the last one that was a real kill (end_is_kill), else the last one
    (FightRecorder.FinalEndIndex). None when there is none. Events carry final 0 or 1; a file that kept the pillars alive wrote final 0 for the Cultist."""
    ends = [e for e in events if e.get("e") in ("bdeath", "bdespawn") and not is_event_npc(e.get("npc", -1))]
    if not ends:
        return None
    deaths = [e["t"] for e in events if e.get("e") == "cdeath"]
    flagged = [e for e in ends if e.get("final", 1) != 0]
    pool = flagged or ends
    kills = [e for e in pool if end_is_kill(e, deaths)]
    return (kills or pool)[-1]


def classify(rows, t0=None, t1=None):
    """Result of a whole recording (or the ticks t0..t1 of it) by the rule. Returns dict(result, outcome, endTick, cmdDeaths, deadAtEnd, lastDeath)."""
    ev = _events(rows)
    fr = _frames(rows)
    if t0 is not None:
        ev = [e for e in ev if t0 <= e["t"] <= t1]
        fr = [f for f in fr if t0 <= f["t"] <= t1]
    deaths = [e["t"] for e in ev if e.get("e") == "cdeath"]
    fin = final_end(ev)
    seen = any(e.get("e") == "boss" and not is_event_npc(e.get("npc", -1)) for e in ev) or fin is not None or any(b[13] == 0 and not is_event_npc(b[0]) for f in fr for b in f.get("b", []))
    if fin is None:
        outcome, end_tick = "none", None
    else:
        outcome, end_tick = ("killed" if end_is_kill(fin, deaths) else "despawn"), fin["t"]
    if outcome == "despawn":
        # deaths after the boss was gone do not count; the rule looks at the latest fall at or before its end
        before = [d for d in deaths if d <= end_tick + 10]
    else:
        before = deaths
    last = before[-1] if before else None
    dead = outcome == "despawn" and dead_at(fr, end_tick)
    result = decide(outcome, len(before) if outcome == "despawn" else len(deaths), dead, end_tick if end_tick is not None else -1, last, 1 if seen else 0)
    return {"result": result, "outcome": outcome, "endTick": end_tick, "cmdDeaths": len(deaths), "deadAtEnd": dead, "lastDeath": last, "bossSeen": seen}


# ------------------------------------------------------------------ episodes
def has_event_npcs(rows):
    for f in _frames(rows):
        for b in f.get("b", []):
            if is_event_npc(b[0]):
                return True
    return any(e.get("e") in ("boss", "bdeath", "bdespawn") and is_event_npc(e.get("npc", -1)) for e in _events(rows))


def _present(f):
    return any(b[13] == 0 and not is_event_npc(b[0]) for b in f.get("b", []))


def episode_spans(rows, grace=AUTO_GRACE):
    """[(start_tick, end_tick)] of the fights in the recording: runs of frames with a real main boss (event NPCs ignored), joined when the gap is no longer than grace.
    A fight runs from LEAD ticks before its first boss frame to grace ticks after its last (what the live recorder would have kept)."""
    fr = _frames(rows)
    if not fr:
        return []
    last_t = fr[-1]["t"]
    runs = []
    for f in fr:
        if not _present(f):
            continue
        if runs and f["t"] - runs[-1][1] <= grace:
            runs[-1][1] = f["t"]
        else:
            runs.append([f["t"], f["t"]])
    out, prev_end = [], -1
    for a, b in runs:
        s = max(fr[0]["t"], a - LEAD, prev_end + 1)
        e = min(last_t, b + grace)
        out.append((s, e))
        prev_end = e
    return out


def category_of(rows):
    """What a recording is: boss, pvp, test, event or other (FightRecorder hdr.category / end.category). Older files carry neither: event from hdr.kind, pvp and
    test from the header's meta and headless flag, boss when a main boss was met, otherwise other."""
    hdr = next((r for r in rows if r.get("k") == "hdr"), {})
    end = next((r for r in reversed(rows) if r.get("k") == "end"), {})
    meta = hdr.get("meta") or {}
    if hdr.get("kind") == "event":
        return "event"
    for c in (end.get("category"), hdr.get("category")):
        if c in ("boss", "pvp", "test", "event", "other"):
            if c == "boss" and end.get("category") is None and not has_main_boss(rows):
                return "other"
            return c
    if hdr.get("pvp") or meta.get("pvp") == "1":
        return "pvp"
    src = str(meta.get("source", ""))
    if hdr.get("headless") or any(w in src for w in ("lab", "harness", "check")):
        return "test"
    return "boss" if has_main_boss(rows) else "other"


def has_main_boss(rows):
    return any(_present(f) for f in _frames(rows)) or any(e.get("e") == "boss" and not is_event_npc(e.get("npc", -1)) for e in _events(rows))


SEQ_TOUCH = 12                    # ticks: a boss that appears this soon after the last of the previous bosses is gone still follows them (frame sampling slack)


def sequence_spans(rows, grace=AUTO_GRACE):
    """Like episode_spans, but a run of frames is cut again where the fight's bosses are ALL gone and a different main boss appears (the live recorder's
    encounter rule: a boss that appears once the fight's bosses are gone is the next fight). A boss that appears while one stands joins it; the same boss
    type coming back stays one fight. Boss-rush recordings (several bosses killed back to back) come out as one span per boss group."""
    fr = _frames(rows)
    if not fr:
        return []
    first, last = {}, {}
    for f in fr:
        for b in f.get("b", []):
            if b[13] == 0 and not is_event_npc(b[0]):
                first.setdefault(b[0], f["t"])
                last[b[0]] = f["t"]
    groups = []                                   # [start, end, {types}]
    for ty in sorted(first, key=lambda k: first[k]):
        a, b = first[ty], last[ty]
        if groups and a <= groups[-1][1] + SEQ_TOUCH:
            groups[-1][1] = max(groups[-1][1], b)
            groups[-1][2].add(ty)
        else:
            groups.append([a, b, {ty}])
    last_t = fr[-1]["t"]
    out, prev_end = [], -1
    for n, (a, b, _t) in enumerate(groups):
        s = max(fr[0]["t"], a - LEAD, prev_end + 1)
        nxt = groups[n + 1][0] - LEAD if n + 1 < len(groups) else last_t
        e = min(last_t, b + grace, max(b, nxt - 1))
        out.append((s, e))
        prev_end = e
    return out


def episodes(rows, force=False):
    """Split a recording into its fights. Only a recording that contains event NPCs (pillars and the like) is split; any other comes back whole as one
    episode (rows untouched, end.result re-read by the rule). Each episode is a dict(rows, name, result, ...) whose rows form a complete recording of
    its own (ticks re-based to 0, one synthesized end record carrying the result, hdr.split saying where it came from)."""
    hdr = next((r for r in rows if r.get("k") == "hdr"), {})
    if hdr.get("split") and not force:   # an episode already cut out stays whole
        return [{"rows": rows, "whole": True, **classify(rows)}]
    spans = sequence_spans(rows)
    if not (force or has_event_npcs(rows) or len(spans) > 1):   # one fight and no event NPCs: the recording is already one fight
        return [{"rows": rows, "whole": True, **classify(rows)}]
    if not spans:
        return [{"rows": rows, "whole": True, **classify(rows)}]
    out = []
    for n, (s, e) in enumerate(spans, 1):
        out.append(_cut(rows, s, e, n, len(spans)))
    return out


ARENA_NEAR = 60                   # tiles: an arena record this close to the action stays with a split fight
CMD_NEAR = 100                    # tiles: the commander counts as in the fight only this close to the main boss (not on her way there, not respawned at base)


def action_points(rows):
    """[(x, y)] in tiles where the fight happened: the main boss in every frame it stood (event NPCs left out), and the living commander in
    those frames when she was within CMD_NEAR tiles of it."""
    pts = []
    for f in _frames(rows):
        mb = next((b for b in f.get("b", []) if b[13] == 0 and not is_event_npc(b[0])), None)
        if mb is None:
            continue
        bx, by = mb[2] / 16.0, mb[3] / 16.0
        pts.append((bx, by))
        p = f.get("p") or []
        if len(p) > 5 and not int(p[5]) & DEAD_FLAG:
            cx, cy = p[0] / 16.0, p[1] / 16.0
            if abs(cx - bx) <= CMD_NEAR and abs(cy - by) <= CMD_NEAR:
                pts.append((cx, cy))
    return pts


def fight_arenas(rows, near=ARENA_NEAR):
    """The arena (terrain) records that touch the fight: those overlapping or within `near` tiles of an action point. A recording split from a
    long one carries every arena of its source (older recorders captured terrain only where the recording began), so a fight held far from
    there keeps none, and the page says no terrain was recorded instead of framing a map from somewhere else."""
    arenas = [r for r in rows if r.get("k") == "arena"]
    pts = action_points(rows)
    if not pts:
        return arenas
    pts = pts[::max(1, len(pts) // 4000)]
    keep = []
    for a in arenas:
        x0, y0 = a.get("x0", 0) - near, a.get("y0", 0) - near
        x1, y1 = a.get("x0", 0) + a.get("w", 0) + near, a.get("y0", 0) + a.get("h", 0) + near
        if any(x0 <= x <= x1 and y0 <= y <= y1 for x, y in pts):
            keep.append(a)
    return keep


def _shift(o, base, keys=("t",)):
    o = dict(o)
    for k in keys:
        if k in o and isinstance(o[k], (int, float)):
            o[k] = o[k] - base
    return o


def _cut(rows, s, e, n, total):
    hdr = next((r for r in rows if r.get("k") == "hdr"), {})
    old_end = next((r for r in reversed(rows) if r.get("k") == "end"), {})
    fr = [f for f in _frames(rows) if s <= f["t"] <= e]
    ev = [x for x in _events(rows) if s <= x["t"] <= e]
    # names of the main bosses that stood in this span, in order of appearance (event NPCs left out)
    names_map = {}
    for r in rows:
        if r.get("k") == "names":
            names_map = r.get("npcs", {})
    seen_types, order = set(), []
    for f in fr:
        for b in f.get("b", []):
            if b[13] == 0 and not is_event_npc(b[0]) and b[0] not in seen_types:
                seen_types.add(b[0]); order.append(b[0])
    nm = [names_map.get(str(t), "npc %d" % t) for t in order]
    # the Twins read as one name, as the recorder names them
    if "Retinazer" in nm and "Spazmatism" in nm:
        nm = ["The Twins"] + [x for x in nm if x not in ("Retinazer", "Spazmatism")]
    name = nm[0] if len(nm) == 1 else (", ".join(nm[:-1]) + " and " + nm[-1] if nm else (hdr.get("boss") or "Fight").replace("_", " "))
    c = classify(rows, s, e)
    last_span = n == total
    reason = old_end.get("reason", "boss gone") if last_span else "boss gone"
    dm_boss = dm_all = 0
    for x in ev:
        if x.get("e") == "dmg":
            for d in x.get("d", []):
                if len(d) >= 7:
                    dm_all += d[5]
                    if d[4]:
                        dm_boss += d[5]
    end = {k: v for k, v in old_end.items()}
    end.update({"k": "end", "reason": reason, "ticks": e - s, "frames": len(fr), "events": len(ev), "outcome": c["outcome"], "result": c["result"],
                "durationSec": round((e - s) / TICKS, 1), "bossName": name, "bosses": len(order), "cmdDeaths": c["cmdDeaths"],
                "levyDeaths": sum(1 for x in ev if x.get("e") == "ldeath"), "dmgBoss": dm_boss, "dmgAll": dm_all, "reclassified": 1})
    new_hdr = dict(hdr)
    new_hdr["boss"] = re.sub(r"[^A-Za-z0-9]", "_", name)
    meta = dict(hdr.get("meta") or {})
    meta["bossName"] = name
    new_hdr["meta"] = meta
    new_hdr["split"] = {"episode": n, "of": total, "t0": s, "t1": e}
    if hdr.get("date"):                       # the episode's own start time, so each fight shows (and sorts by) when it began
        try:
            d0 = datetime.datetime.fromisoformat(hdr["date"])
            new_hdr["date"] = (d0 + datetime.timedelta(seconds=round(s / TICKS))).isoformat(timespec="seconds")
            new_hdr["split"]["srcDate"] = hdr["date"]
        except (TypeError, ValueError):
            pass
    out = [new_hdr]
    # only the terrain this fight touched (the source carries every arena of the whole recording)
    near = set(id(a) for a in fight_arenas([r for r in rows if r.get("k") == "arena"] + fr))
    for r in rows:
        k = r.get("k")
        if k in ("cam", "names") or (k == "arena" and id(r) in near):
            out.append(r)
    out.extend(_shift(f, s) for f in fr)
    out.extend(_shift(x, s) for x in ev)
    out.append(end)
    # order: hdr, arena/cam/names (kept as they were), frames and events interleaved by tick, end
    head = [r for r in out if r.get("k") in ("hdr", "arena", "cam")]
    body = sorted([r for r in out if r.get("k") in ("f", "e")], key=lambda r: (r["t"], 0 if r["k"] == "f" else 1))
    tail = [r for r in out if r.get("k") in ("names", "end")]
    return {"rows": head + body + tail, "whole": False, "name": name, "start": s, "end": e, "episode": n, "of": total, **c}


def file_name(src_name, ep):
    """YYYY-MM-DD_HH-MM_Boss_result[_epN].levyrec for an episode: the stamp is the minute the fight began (from its header), else the source's stamp; _epN marks which fight of the source it was."""
    m = re.match(r"^(\d{4}-\d{2}-\d{2}_\d{2}-\d{2})_", src_name)
    date = ((ep.get("rows") or [{}])[0].get("date") or "") if ep.get("rows") else ""
    dm = re.match(r"^(\d{4}-\d{2}-\d{2})T(\d{2}):(\d{2})", date)
    # the episode's own start minute when the header has it (a source named without a stamp gets one), else the source's stamp
    stamp = ("%s_%s-%s" % dm.groups()) if dm else (m.group(1) if m else "split")
    safe = re.sub(r"[^A-Za-z0-9]", "_", ep.get("name") or "Fight")
    return "%s_%s_%s%s.levyrec" % (stamp, safe, ep["result"], "" if ep.get("of", 1) == 1 else "_ep%d" % ep["episode"])


# ------------------------------------------------------------------ format 12: event recordings
# The C# originals are EventRecorder (DecideRecording, EventResult, DecideInvasion, DecideAcid, BaseImportance, FallbackMini, MinibossTypes, Priority)
# and the format 12 block at the top of FightRecFormat.cs. Keep the two identical.
#
# EVENT RESULT RULE  (won | survived | lost | ended | interrupted)
#   lost         the army was gone: no levy or militia body anywhere for 90 s (ARMY_GONE_TICKS) while an event still ran (never when the recording
#                had no levy at all, nor while the Old One's Army sentry mode stood the regulars down on purpose).
#   interrupted  the world closed (or the file was cut short: no end record).
#   survived     the 60 minute cap (EVENT_MAX_TICKS) or the file size cap stopped it.
#   ended        the setting went off, a write failed.
#   otherwise    the MAIN event's own result when it ended: invasions won when their size ran out (else ended); the Pumpkin and Frost Moons won when
#                wave 15 was reached before dawn, else survived; the Old One's Army won / lost (the crystal) / ended; the Celestial Pillars won;
#                Acid Rain won when the last points seen were at most 10 % of the start and at most 2, else survived; Blood Moon and Solar Eclipse survived.
#   The MAIN event is the first in EVENT_PRIORITY that the recording saw.
EVENT_PRIORITY = ["pillars", "martianmadness", "pirates", "goblinarmy", "frostlegion", "oldonesarmy", "pumpkinmoon", "frostmoon", "acidrain", "solareclipse", "bloodmoon"]
EVENT_NAMES = {"goblinarmy": "Goblin Army", "frostlegion": "Frost Legion", "pirates": "Pirate Invasion", "martianmadness": "Martian Madness", "pumpkinmoon": "Pumpkin Moon",
               "frostmoon": "Frost Moon", "solareclipse": "Solar Eclipse", "oldonesarmy": "Old One's Army", "bloodmoon": "Blood Moon", "pillars": "Celestial Pillars", "acidrain": "Acid Rain"}
ARMY_GONE_TICKS = 90 * TICKS        # EventRecorder.ArmyGoneTicks
EVENT_MAX_TICKS = 60 * 60 * TICKS   # EventRecorder.MaxTicks
FINAL_MOON_WAVE = 15
# importance: 2 boss, 1 miniboss, 0 normal (EventRecorder.BaseImportance and the fallback)
PILLARS = frozenset([517, 422, 507, 493])
BETSY = 551
MINIBOSS_TYPES = frozenset([471, 491, 492, 392, 393, 394, 395, 325, 327, 328, 344, 346, 345, 477, 564, 565, 576, 577, 618])
FALLBACK_RATIO, FALLBACK_MIN_LIFE, FALLBACK_MIN_TYPES = 6, 1000, 3


def event_name(eid):
    return EVENT_NAMES.get(eid, eid or "Event")


def is_event_recording(rows_or_hdr):
    hdr = rows_or_hdr if isinstance(rows_or_hdr, dict) else next((r for r in rows_or_hdr if r.get("k") == "hdr"), {})
    return hdr.get("kind") == "event"


def invasion_result(size_after):
    return "won" if size_after <= 0 else "ended"


def moon_result(wave_max):
    return "won" if wave_max >= FINAL_MOON_WAVE else "survived"


def dd2_result(won, lost):
    return "won" if won else "lost" if lost else "ended"


def acid_result(start_pts, last_pts):
    return "won" if last_pts is not None and 0 <= last_pts <= max(2, (start_pts or 0) // 10) else "survived"


def decide_recording(reason, main_result):
    """EventRecorder.DecideRecording. reason None = no end record (the file was cut short)."""
    if reason == "army gone":
        return "lost"
    if reason in ("world unloaded", "unloaded", None):
        return "interrupted"
    if reason in ("time limit", "size limit"):
        return "survived"
    if reason == "event over":
        return main_result or "ended"
    return "ended"


def fallback_mini(life_max, median):
    return median > 0 and life_max >= FALLBACK_MIN_LIFE and life_max >= FALLBACK_RATIO * median


def normal_median(imp, life):
    """Median of the largest life of every ordinary type (imp 0); 0 with fewer than FALLBACK_MIN_TYPES types."""
    v = sorted(life[t] for t in life if imp.get(t) == 0)
    return v[len(v) // 2] if len(v) >= FALLBACK_MIN_TYPES else 0


def base_importance(npc_type, boss_flag=False):
    if npc_type in PILLARS or npc_type == BETSY:
        return 2
    if npc_type in MINIBOSS_TYPES:
        return 1
    return 2 if boss_flag else 0


def importance_table(rows):
    """{type: imp} of a format 12 recording: the header roster, then every nt line (a later line wins)."""
    out = {}
    hdr = next((r for r in rows if r.get("k") == "hdr"), {})
    for t, v in (hdr.get("roster") or {}).items():
        out[int(t)] = v.get("imp", 1)
    for r in rows:
        if r.get("k") == "nt":
            out[r["type"]] = r.get("imp", 0)
    return out


def classify_event(rows):
    """The result of an event recording read from the file: per-event results from evend events (and end.results), the main event by priority, the reason
    from the end record (none: cut short, interrupted). Returns dict(result, main, name, results, reason, waveMax, kills, minibossKills, levyDeaths, dur, seen)."""
    hdr = next((r for r in rows if r.get("k") == "hdr"), {})
    end = next((r for r in reversed(rows) if r.get("k") == "end"), None)
    ev = _events(rows)
    seen = list(hdr.get("events") or ([hdr["event"]] if hdr.get("event") else []))
    results = {}
    wave_max = hdr.get("wave", 0) or 0
    for e in ev:
        k = e.get("e")
        if k == "evstart" and e.get("ev") not in seen:
            seen.append(e["ev"])
        elif k == "evend":
            results[e.get("ev")] = e.get("result")
        elif k == "wave":
            wave_max = max(wave_max, e.get("n", 0))
    if end:
        for k2, v in (end.get("results") or {}).items():
            results.setdefault(k2, v)
    pri = [x for x in EVENT_PRIORITY if x in seen] or [hdr.get("event")]
    main = pri[0]
    reason = end.get("reason") if end else None
    result = decide_recording(reason, results.get(main))
    fr = _frames(rows)
    dur = ((fr[-1]["t"] - fr[0]["t"]) / TICKS) if fr else 0
    kills = (end or {}).get("kills")
    mini = (end or {}).get("minibossKills")
    if kills is None:
        kc = [e for e in ev if e.get("e") == "kc"]
        kills = kc[-1].get("n", 0) if kc else 0
        mini = sum(1 for e in ev if e.get("e") == "ekill" and e.get("imp") == 1)
    return {"result": result, "main": main, "name": event_name(main), "results": results, "reason": reason, "waveMax": wave_max, "kills": kills or 0,
            "minibossKills": mini or 0, "levyDeaths": sum(1 for e in ev if e.get("e") == "ldeath"), "dur": round(dur, 1), "seen": seen}
