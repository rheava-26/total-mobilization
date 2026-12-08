#!/usr/bin/env python3
"""Speaks the agents' chat lines on this computer, each agent in its own voice (Piper, offline).

    py -3 voice_play.py --tokens <run folder>/tokens.json         (Windows, Git Bash or a terminal)
    python3 voice_play.py --tokens <run folder>/tokens.json       (Linux, macOS)
    voice_play.py --test "Hello there." --voice grace             speak one line and stop

Run voice_setup.py once first. Start this after the server (and the agents); stop it with Ctrl+C.
It polls the server's speech feed (GET /admin/speech, admin token from tokens.json, loopback only), makes a WAV with Piper for each line and plays
the lines one at a time, in order. Settings live in voice_config.json (next to this file; made on first run, re-read while running, so a mute takes effect at once):

    {"max_age_s": 40, "volume": 1.0,
     "distance": {"full_tiles": 40, "max_tiles": 120, "min_volume": 0.15},
     "agents": {"a1": {"mute": false, "volume": 1.0, "voice": null}}}

 max_age_s   a line that waited longer than this many seconds (a long backlog) is skipped; 0 = never skip
 volume      overall volume 0..2 (the WAV samples are scaled, so it works with every player)
 distance    the agent's distance in tiles to the nearest player when it spoke: full volume within full_tiles, fading to min_volume at max_tiles,
             and the line is skipped beyond max_tiles. max_tiles 0 turns the rule off. A line with no distance (no human in the world) is played at full volume.
 agents      per agent id: mute, its own volume, and "voice" to use another voice id on this PC than the agent chose

Command line: --mute a1,a2  --volume 0.8  --max-age 20  --from-start (also say what was said before this started)  --no-play  --keep-wavs DIR
Standard library only, apart from the Piper program that voice_setup.py downloads.
"""
import argparse
import array
import json
import os
import queue
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import urllib.error
import urllib.request
import wave

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_CONFIG = {
    "max_age_s": 40,
    "volume": 1.0,
    "distance": {"full_tiles": 40, "max_tiles": 120, "min_volume": 0.15},
    "agents": {},
}


def out(*a):
    print(*a, flush=True)


# ---------------------------------------------------------------- config
class Config:
    """voice_config.json, re-read when the file changes."""

    def __init__(self, path):
        self.path, self.mtime, self.data = path, None, json.loads(json.dumps(DEFAULT_CONFIG))
        if not os.path.exists(path):
            try:
                with open(path, "w", encoding="utf-8") as f:
                    json.dump(DEFAULT_CONFIG, f, indent=1)
                    f.write("\n")
                out("made %s (mute and volume settings)" % path)
            except OSError:
                pass
        self.refresh()

    def refresh(self):
        try:
            m = os.path.getmtime(self.path)
        except OSError:
            return
        if m == self.mtime:
            return
        try:
            with open(self.path, encoding="utf-8-sig") as f:
                d = json.load(f)
            merged = json.loads(json.dumps(DEFAULT_CONFIG))
            for k, v in d.items():
                if k == "distance" and isinstance(v, dict):
                    merged["distance"].update(v)
                else:
                    merged[k] = v
            self.data, self.mtime = merged, m
        except (OSError, ValueError) as e:
            out("voice_config.json not read (%s); keeping the last settings" % e)
            self.mtime = m

    def agent(self, aid):
        a = self.data.get("agents", {}).get(aid)
        return a if isinstance(a, dict) else {}


def plan_line(cfg, row, muted_cli=(), cli_volume=None):
    """What to do with one feed line: (None, reason) to skip it, or (volume, voice id). Pure, so it can be tested."""
    a = cfg.agent(row.get("agent", ""))
    if row.get("agent") in muted_cli or a.get("mute"):
        return None, "muted"
    vol = float(cfg.data.get("volume", 1.0)) * float(a.get("volume", 1.0))
    if cli_volume is not None:
        vol *= cli_volume
    d = cfg.data.get("distance", {})
    dist = row.get("distance_tiles")
    full, far, floor = float(d.get("full_tiles", 40)), float(d.get("max_tiles", 0)), float(d.get("min_volume", 0.15))
    if far > 0 and isinstance(dist, (int, float)):
        if dist > far:
            return None, "too far (%.0f tiles)" % dist
        if dist > full:
            vol *= max(floor, 1.0 - (1.0 - floor) * (dist - full) / max(far - full, 1e-6))
    if vol <= 0.001:
        return None, "volume 0"
    return vol, a.get("voice") or row.get("voice")


# ---------------------------------------------------------------- text
_MENTION = re.compile(r"@(\w)")
_URL = re.compile(r"https?://\S+")


def speakable(text):
    """The line as it should be read aloud: no emoji or symbols, no @, no links, dashes as pauses. Empty when nothing is left to say."""
    t = _URL.sub(" ", text or "")
    t = t.replace("—", ", ").replace("–", ", ").replace("…", "...")
    t = _MENTION.sub(r"\1", t)
    t = "".join(" " if (ord(c) > 0x2000 and not c.isalnum() and c not in "‘’“”…") or ord(c) >= 0x1F000 or c in "️‍" else c for c in t)
    t = re.sub(r"[\r\n\t]+", " ", t)
    t = re.sub(r"\s+", " ", t)
    t = re.sub(r" +([,.!?;:])", r"\1", t).strip(" ,")
    return t if re.search(r"\w", t) else ""


# ---------------------------------------------------------------- piper
class Piper:
    def __init__(self, data_dir, catalog):
        self.dir = data_dir
        self.cat = {v["id"]: v for v in catalog["voices"]}
        self.order = [v["id"] for v in catalog["voices"]]
        exe = "piper.exe" if os.name == "nt" else "piper"
        self.exe = os.path.join(data_dir, "piper", exe)
        self.warned = set()

    def ready(self):
        return os.path.exists(self.exe)

    def model(self, vid):
        v = self.cat.get(vid)
        if not v:
            return None
        onnx = os.path.join(self.dir, "voices", os.path.basename(v["onnx_path"]))
        return (onnx, onnx + ".json", v) if os.path.exists(onnx) and os.path.exists(onnx + ".json") else None

    def pick(self, vid):
        """The wanted voice, else the first voice that is installed (said once)."""
        m = self.model(vid)
        if m:
            return vid, m
        for o in self.order:
            m = self.model(o)
            if m:
                if vid not in self.warned:
                    self.warned.add(vid)
                    out("voice '%s' is not installed here (voice_setup.py); using '%s' for it" % (vid, o))
                return o, m
        return None, None

    def synth(self, vid, text, wav_path):
        vid, m = self.pick(vid)
        if not m:
            raise RuntimeError("no voice model installed: run voice_setup.py")
        onnx, cfg, v = m
        cmd = [self.exe, "--model", onnx, "--config", cfg, "--length_scale", str(v.get("length_scale", 1.0)), "--output_file", wav_path]
        kw = {}
        if os.name == "nt":
            kw["creationflags"] = 0x08000000   # no console window
        p = subprocess.run(cmd, input=(text + "\n").encode("utf-8"), stdout=subprocess.PIPE, stderr=subprocess.PIPE, cwd=os.path.dirname(self.exe), timeout=120, **kw)
        if p.returncode != 0 or not os.path.exists(wav_path) or os.path.getsize(wav_path) < 100:
            raise RuntimeError("piper failed (%d): %s" % (p.returncode, p.stderr.decode("utf-8", "replace")[-300:]))
        return vid


def scale_wav(path, volume):
    """Scale a 16-bit PCM WAV in place (volume 1.0 = unchanged). Returns the duration in seconds."""
    with wave.open(path, "rb") as r:
        params, frames = r.getparams(), r.readframes(r.getnframes())
    dur = params.nframes / float(params.framerate or 1)
    if abs(volume - 1.0) < 0.01 or params.sampwidth != 2:
        return dur
    a = array.array("h")
    a.frombytes(frames)
    if sys.byteorder == "big":
        a.byteswap()
    k = max(0.0, volume)
    for i, s in enumerate(a):
        v = int(s * k)
        a[i] = 32767 if v > 32767 else -32768 if v < -32768 else v
    if sys.byteorder == "big":
        a.byteswap()
    with wave.open(path, "wb") as w:
        w.setparams(params)
        w.writeframes(a.tobytes())
    return dur


# ---------------------------------------------------------------- playing
def find_player():
    """The function that plays a WAV file and waits for it to end."""
    if os.name == "nt":
        import winsound

        def play_win(path):
            winsound.PlaySound(path, winsound.SND_FILENAME)
        return play_win, "winsound"
    for name, args in (("paplay", []), ("aplay", ["-q"]), ("afplay", []), ("play", ["-q"]), ("ffplay", ["-nodisp", "-autoexit", "-loglevel", "quiet"])):
        exe = shutil.which(name)
        if exe:
            def play_cmd(path, exe=exe, args=args):
                subprocess.run([exe] + args + [path], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=300)
            return play_cmd, name
    return None, None


# ---------------------------------------------------------------- the feed
class Feed:
    def __init__(self, url, admin):
        self.url, self.admin = url.rstrip("/"), admin
        self.since, self.boot = 0, None

    def get(self, since, limit=100):
        req = urllib.request.Request("%s/admin/speech?since=%d&limit=%d" % (self.url, since, limit))
        req.add_header("Authorization", "Bearer " + self.admin)
        with urllib.request.urlopen(req, timeout=15) as r:
            d = json.loads(r.read().decode("utf-8"))
        if not d.get("ok"):
            raise RuntimeError(d.get("error", "feed refused"))
        return d["result"]


def load_tokens(path):
    with open(path, encoding="utf-8-sig") as f:
        d = json.load(f)
    return d["url"], d["admin_token"]


def newest_tokens():
    """The newest run folder's tokens.json under the usual save folders, when --tokens is not given."""
    home = os.path.expanduser("~")
    roots = [os.path.join(home, "Documents", "My Games", "Terraria", "tModLoader", "Levy", "AgentRuns"),
             os.path.join(home, ".local", "share", "Terraria", "tModLoader", "Levy", "AgentRuns"),
             os.path.join(home, "Library", "Application Support", "Terraria", "tModLoader", "Levy", "AgentRuns")]
    best = None
    for r in roots:
        if os.path.isdir(r):
            for d in os.listdir(r):
                p = os.path.join(r, d, "tokens.json")
                if os.path.exists(p) and (best is None or os.path.getmtime(p) > os.path.getmtime(best)):
                    best = p
    return best


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--tokens", help="the run folder's tokens.json (default: the newest one in the usual save folders)")
    ap.add_argument("--url", help="override the link URL")
    ap.add_argument("--admin", help="override the admin token")
    ap.add_argument("--dir", default=os.path.join(HERE, "piper_data"), help="where voice_setup.py put Piper and the voices")
    ap.add_argument("--config", default=os.path.join(HERE, "voice_config.json"))
    ap.add_argument("--test", metavar="TEXT", help="speak this one line and stop")
    ap.add_argument("--voice", help="with --test: the voice id (default: the first in voices.json)")
    ap.add_argument("--mute", default="", help="agent ids to keep quiet, comma separated")
    ap.add_argument("--volume", type=float, help="overall volume factor (1.0 = as is)")
    ap.add_argument("--max-age", type=float, help="skip a line that waited longer than this many seconds (0 = never)")
    ap.add_argument("--from-start", action="store_true", help="also speak what was said before this started")
    ap.add_argument("--no-play", action="store_true", help="make the WAVs but do not play them (with --keep-wavs to look at them)")
    ap.add_argument("--keep-wavs", metavar="DIR", help="keep each WAV in this folder")
    ap.add_argument("--poll", type=float, default=0.7, help="seconds between feed polls")
    A = ap.parse_args()
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass
    with open(os.path.join(HERE, "voices.json"), encoding="utf-8") as f:
        catalog = json.load(f)
    piper = Piper(A.dir, catalog)
    if not piper.ready():
        raise SystemExit("Piper is not installed in %s. Run voice_setup.py first." % A.dir)
    cfg = Config(A.config)
    player, pname = (None, "none") if A.no_play else find_player()
    if player is None and not A.no_play:
        raise SystemExit("no way to play sound found (need winsound, paplay, aplay, afplay, play or ffplay); use --no-play --keep-wavs DIR to only make files")
    tmp = tempfile.mkdtemp(prefix="levy-voice-")
    if A.keep_wavs:
        os.makedirs(A.keep_wavs, exist_ok=True)
    counter = [0]

    def make_wav(vid, text, volume):
        counter[0] += 1
        wav = os.path.join(tmp, "line%05d.wav" % counter[0])
        used = piper.synth(vid, text, wav)
        dur = scale_wav(wav, volume)
        if A.keep_wavs:
            shutil.copy(wav, os.path.join(A.keep_wavs, "line%05d-%s.wav" % (counter[0], used)))
        return wav, used, dur

    def play(wav):
        if player:
            try:
                player(wav)
            except Exception as e:
                out("could not play: %s" % e)

    if A.test is not None:
        vid = A.voice or catalog["voices"][0]["id"]
        if vid not in piper.cat:
            raise SystemExit("unknown voice '%s'; ids: %s" % (vid, ", ".join(piper.order)))
        text = speakable(A.test)
        if not text:
            raise SystemExit("nothing to say after cleaning the text")
        wav, used, dur = make_wav(vid, text, (A.volume if A.volume is not None else 1.0) * float(cfg.data.get("volume", 1.0)))
        out("voice %s, %.1f s, player %s%s" % (used, dur, pname, ("; kept in " + A.keep_wavs) if A.keep_wavs else ""))
        play(wav)
        shutil.rmtree(tmp, ignore_errors=True)
        return

    tokens = A.tokens or newest_tokens()
    if not (A.url and A.admin):
        if not tokens:
            raise SystemExit("no tokens.json found: give --tokens <run folder>/tokens.json")
        url, admin = load_tokens(tokens)
        url, admin = A.url or url, A.admin or admin
    else:
        url, admin = A.url, A.admin
    feed = Feed(url, admin)
    muted = set(x.strip() for x in A.mute.split(",") if x.strip())
    out("voices: link %s, player %s, config %s" % (url, pname, A.config))

    q_text, q_play = queue.Queue(), queue.Queue()
    stop = threading.Event()

    def too_old(arrived):
        age = A.max_age if A.max_age is not None else float(cfg.data.get("max_age_s", 40))
        return age > 0 and time.time() - arrived > age

    def synth_worker():
        while not stop.is_set():
            try:
                row, arrived = q_text.get(timeout=0.3)
            except queue.Empty:
                continue
            try:
                cfg.refresh()
                if too_old(arrived):
                    out("  skipped (old): %s" % row["name"])
                    continue
                vol, why = plan_line(cfg, row, muted, A.volume)
                if vol is None:
                    out("  skipped (%s): %s: %s" % (why, row["name"], row["text"][:60]))
                    continue
                text = speakable(row["text"])
                if not text:
                    continue
                wav, used, dur = make_wav(why, text, vol)
                q_play.put((row, arrived, wav, used, dur, vol))
            except Exception as e:
                out("  could not speak a line from %s: %s" % (row.get("name"), e))

    def play_worker():
        while not stop.is_set():
            try:
                row, arrived, wav, used, dur, vol = q_play.get(timeout=0.3)
            except queue.Empty:
                continue
            try:
                if too_old(arrived):
                    out("  skipped (old): %s" % row["name"])
                else:
                    d = row.get("distance_tiles")
                    out("[%s | %s | %s] %s" % (row["name"], used, ("%.0f tiles" % d) if isinstance(d, (int, float)) else "no one near", row["text"]))
                    play(wav)
            finally:
                try:
                    os.remove(wav)
                except OSError:
                    pass

    threads = [threading.Thread(target=synth_worker, daemon=True), threading.Thread(target=play_worker, daemon=True)]
    for t in threads:
        t.start()
    first, warned = True, False
    try:
        while True:
            try:
                d = feed.get(feed.since)
                warned = False
                if feed.boot is not None and d["boot"] != feed.boot:
                    out("the game restarted; listening from its first line")
                    feed.since = 0
                    feed.boot = d["boot"]
                    continue
                feed.boot = d["boot"]
                if first:
                    first = False
                    if not A.from_start and d["latest"] > feed.since:
                        feed.since = d["latest"]   # do not replay history
                        out("listening (new lines only)")
                        continue
                    out("listening")
                for row in d["lines"]:
                    feed.since = max(feed.since, row["seq"])
                    q_text.put((row, time.time()))
                if d["latest"] < feed.since:
                    feed.since = d["latest"]
            except (urllib.error.URLError, OSError, ValueError, RuntimeError) as e:
                if not warned:
                    out("waiting for the game's link (%s)" % getattr(e, "reason", e))
                    warned = True
                time.sleep(2.0)
            time.sleep(A.poll)
    except KeyboardInterrupt:
        out("stopped")
    finally:
        stop.set()
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    main()
