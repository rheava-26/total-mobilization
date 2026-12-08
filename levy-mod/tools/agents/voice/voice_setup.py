#!/usr/bin/env python3
"""One-time setup for agent voices: downloads the Piper text-to-speech program and the voice models into a local folder.

    py -3 voice_setup.py                 (Windows, Git Bash or a terminal)
    python3 voice_setup.py               (Linux, macOS)
    voice_setup.py --voices grace,ryan   only these voices (ids from voices.json)
    voice_setup.py --list                show the voices and their sizes, download nothing
    voice_setup.py --yes                 do not ask

It lists what it will download with the sizes and asks before downloading. Running it again downloads only what is missing.
Everything goes into --dir (default: "piper_data" next to this file): "piper/" holds the program, "voices/" the models.
Standard library only. Piper: https://github.com/rhasspy/piper (release 2023.11.14-2); voices: https://huggingface.co/rhasspy/piper-voices
"""
import argparse
import json
import os
import platform
import shutil
import sys
import tarfile
import time
import urllib.error
import urllib.request
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
RELEASE_URL = "https://github.com/rhasspy/piper/releases/download/{rel}/{asset}"
UA = "levy-voice-setup/1"


def out(*a):
    print(*a, flush=True)


def platform_asset():
    """The Piper release file for this computer, and the program's file name inside it."""
    sysname = platform.system().lower()
    m = platform.machine().lower()
    arm = m in ("arm64", "aarch64")
    if sysname == "windows":
        return "piper_windows_amd64.zip", "piper.exe"
    if sysname == "darwin":
        return ("piper_macos_aarch64.tar.gz" if arm else "piper_macos_x64.tar.gz"), "piper"
    if sysname == "linux":
        if arm:
            return "piper_linux_aarch64.tar.gz", "piper"
        if m.startswith("armv7"):
            return "piper_linux_armv7l.tar.gz", "piper"
        return "piper_linux_x86_64.tar.gz", "piper"
    raise SystemExit("no Piper release known for " + platform.system())


def request(url, method="GET"):
    req = urllib.request.Request(url, method=method)
    req.add_header("User-Agent", UA)
    tok = os.environ.get("HF_TOKEN")
    if tok and "huggingface.co" in url:
        req.add_header("Authorization", "Bearer " + tok)
    return req


def remote_size(url):
    try:
        with urllib.request.urlopen(request(url, "HEAD"), timeout=30) as r:
            n = r.headers.get("Content-Length")
            return int(n) if n else None
    except Exception:
        return None


def mb(n):
    return "?" if n is None else "%.0f MB" % (n / 1e6) if n >= 1e6 else "%.0f KB" % (n / 1e3)


def download(url, dest, expect=None):
    """Download to dest (via dest.part). Retries with a pause when the server says slow down (HTTP 429/5xx)."""
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    part = dest + ".part"
    for attempt in range(1, 6):
        try:
            with urllib.request.urlopen(request(url), timeout=60) as r, open(part, "wb") as f:
                total = r.headers.get("Content-Length")
                total = int(total) if total else expect
                got, last = 0, 0.0
                while True:
                    b = r.read(1 << 16)
                    if not b:
                        break
                    f.write(b)
                    got += len(b)
                    if time.time() - last > 1.0:
                        last = time.time()
                        sys.stdout.write("\r  %s of %s   " % (mb(got), mb(total)))
                        sys.stdout.flush()
            sys.stdout.write("\r  %s done            \n" % mb(got))
            if expect and got != expect:
                raise IOError("size %d, expected %d" % (got, expect))
            os.replace(part, dest)
            return
        except urllib.error.HTTPError as e:
            if e.code in (429, 500, 502, 503, 504) and attempt < 5:
                out("  server said %d; waiting %d s and trying again" % (e.code, 15 * attempt))
                time.sleep(15 * attempt)
                continue
            raise
        except (urllib.error.URLError, IOError, OSError) as e:
            if attempt < 5:
                out("  failed (%s); trying again" % e)
                time.sleep(5 * attempt)
                continue
            raise
    raise SystemExit("could not download " + url)


def extract(archive, dest_dir):
    """Unpack the Piper release into dest_dir (it holds a top-level "piper" folder); refuses paths that leave the folder."""
    os.makedirs(dest_dir, exist_ok=True)
    root = os.path.realpath(dest_dir)

    def safe(name):
        p = os.path.realpath(os.path.join(root, name))
        if p != root and not p.startswith(root + os.sep):
            raise SystemExit("unsafe path in archive: " + name)

    if archive.endswith(".zip"):
        with zipfile.ZipFile(archive) as z:
            for n in z.namelist():
                safe(n)
            z.extractall(root)
    else:
        with tarfile.open(archive) as t:
            for m in t.getmembers():
                safe(m.name)
                if m.issym() or m.islnk():
                    safe(os.path.join(os.path.dirname(m.name), m.linkname))
            try:
                t.extractall(root, filter="fully_trusted")   # the paths were checked above
            except TypeError:
                t.extractall(root)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dir", default=os.path.join(HERE, "piper_data"), help="where Piper and the voices go (default: piper_data next to this file)")
    ap.add_argument("--voices", default="all", help="'all' or comma-separated voice ids from voices.json")
    ap.add_argument("--list", action="store_true", help="show the voices and sizes and stop")
    ap.add_argument("--yes", "-y", action="store_true", help="download without asking")
    ap.add_argument("--no-piper", action="store_true", help="voices only (Piper is already installed in --dir/piper)")
    A = ap.parse_args()
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass
    cat = json.load(open(os.path.join(HERE, "voices.json"), encoding="utf-8"))
    voices = cat["voices"]
    if A.voices != "all":
        want = [w.strip() for w in A.voices.split(",") if w.strip()]
        unknown = [w for w in want if w not in [v["id"] for v in voices]]
        if unknown:
            raise SystemExit("unknown voice(s) %s; the ids are: %s" % (", ".join(unknown), ", ".join(v["id"] for v in voices)))
        voices = [v for v in voices if v["id"] in want]
    base = cat["voices_base_url"]
    asset, exe = platform_asset()
    pdir = os.path.join(A.dir, "piper")
    exe_path = os.path.join(pdir, exe)
    vdir = os.path.join(A.dir, "voices")

    out("Voices (%d):" % len(voices))
    for v in voices:
        have = os.path.exists(os.path.join(vdir, os.path.basename(v["onnx_path"])))
        out("  %-9s %-36s %-7s %s%s" % (v["id"], v["model"], mb(v["size_bytes"]), v["short"], "   [already here]" if have else ""))
    if A.list:
        return
    todo = []
    piper_url = RELEASE_URL.format(rel=cat["piper_release"], asset=asset)
    piper_size = None
    if not A.no_piper and not os.path.exists(exe_path):
        piper_size = remote_size(piper_url)
        todo.append(("piper", piper_url, os.path.join(A.dir, asset), piper_size))
    for v in voices:
        onnx = os.path.join(vdir, os.path.basename(v["onnx_path"]))
        cfg = onnx + ".json"
        if not (os.path.exists(onnx) and os.path.getsize(onnx) == v["size_bytes"]):
            todo.append(("voice", base + v["onnx_path"], onnx, v["size_bytes"]))
        if not os.path.exists(cfg):
            todo.append(("voice config", base + v["config_path"], cfg, None))
    if not todo:
        out("Everything is already downloaded in %s. Nothing to do." % A.dir)
        return
    total = sum(t[3] or 0 for t in todo)
    out("")
    out("To download into %s:" % A.dir)
    for kind, url, dest, size in todo:
        if kind != "voice config":
            out("  %-6s %-8s %s" % (kind, mb(size), os.path.basename(dest)))
    out("  total about %s" % mb(total))
    if not A.yes:
        ans = input("Download now? [y/N] ").strip().lower()
        if ans not in ("y", "yes"):
            out("Nothing downloaded.")
            return
    for kind, url, dest, size in todo:
        if kind == "voice config":
            download(url, dest, size)
            continue
        out("Downloading %s: %s" % (kind, os.path.basename(dest)))
        download(url, dest, size)
        if kind == "piper":
            out("  unpacking")
            extract(dest, A.dir)
            os.remove(dest)
            if os.name != "nt" and os.path.exists(exe_path):
                os.chmod(exe_path, 0o755)
    if not A.no_piper and not os.path.exists(exe_path):
        raise SystemExit("Piper was unpacked but %s is not there; look inside %s" % (exe_path, A.dir))
    out("")
    out("Done. Try it:  %s voice_play.py --test \"Hello, this is a test.\" --voice %s" % ("py -3" if os.name == "nt" else "python3", voices[0]["id"]))


if __name__ == "__main__":
    main()
