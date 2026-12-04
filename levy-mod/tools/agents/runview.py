#!/usr/bin/env python3
"""Agent run viewer: turns an agent run folder (run.jsonl + maps/) into highlights and a small replay page.

    runview.py RUN_DIR            prints highlights (deaths, bosses, finds, script ends, chat, freeze-frames) and writes RUN_DIR/view.html
    runview.py RUN_DIR --text     highlights only

The page shows the map snapshots with each agent's track (from the body samples) drawn over them, a time slider, and the event / decision / chat
log beside it. Standard library only; open view.html in a browser from the run folder.
"""
import json, os, sys

HIGHLIGHT = {"death", "respawn", "boss_seen", "chest_found", "crystal_found", "altar_found", "orb_found", "script_done", "script_stuck", "hp_low", "event_start", "event_end"}


def load(run):
    rows = []
    with open(os.path.join(run, "run.jsonl")) as f:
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


PAGE = """<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Agent run</title>
<style>:root{--bg:#111;--fg:#ddd;--mut:#888}body{margin:0;background:var(--bg);color:var(--fg);font:13px/1.4 system-ui,sans-serif}
#wrap{display:flex;flex-wrap:wrap;gap:12px;padding:12px}#map{position:relative;max-width:100%}canvas{max-width:100%;image-rendering:pixelated;border:1px solid #333}
#log{flex:1;min-width:280px;max-height:80vh;overflow:auto;font-family:ui-monospace,monospace;font-size:12px}#log div{padding:1px 0;border-bottom:1px solid #222}
.e{color:#fc6}.d{color:#8cf}.c{color:#9e9}input{width:100%}</style></head><body>
<div id="wrap"><div id="map"><canvas id="cv"></canvas><input id="sl" type="range" min="0" max="0" value="0"><div id="lbl"></div></div><div id="log"></div></div>
<script>const D=__DATA__;const cv=document.getElementById('cv'),cx=cv.getContext('2d'),sl=document.getElementById('sl'),lbl=document.getElementById('lbl'),log=document.getElementById('log');
const pal=['#fff','#f55','#5f5','#5af','#ff5','#f5f','#5ff','#fa3','#a5f','#ccc'];const imgs={};let maxT=0;D.samples.forEach(s=>maxT=Math.max(maxT,s.tick));sl.max=maxT;
function mapAt(t){let m=null;for(const x of D.maps)if(x.tick<=t)m=x;return m||D.maps[0]}
function draw(){const t=+sl.value,m=mapAt(t);lbl.textContent='tick '+t+(m?' | map '+m.file:'');if(!m){return}
 const go=im=>{cv.width=im.width;cv.height=im.height;cx.drawImage(im,0,0);const sc=m.scale;const tr={};
  D.samples.forEach(s=>{if(s.tick>t)return;s.a.forEach(a=>{if(a[1]==null)return;(tr[a[0]]=tr[a[0]]||[]).push([a[1]/sc,a[2]/sc])})});
  Object.keys(tr).forEach((id,i)=>{cx.strokeStyle=pal[i%pal.length];cx.lineWidth=2;cx.beginPath();tr[id].forEach((p,k)=>k?cx.lineTo(p[0],p[1]):cx.moveTo(p[0],p[1]));cx.stroke();const l=tr[id][tr[id].length-1];cx.fillStyle=pal[i%pal.length];cx.fillRect(l[0]-3,l[1]-3,7,7);cx.fillText(id,l[0]+5,l[1]-5)});
  log.innerHTML='';D.log.filter(r=>r[0]<=t).slice(-300).reverse().forEach(r=>{const d=document.createElement('div');d.className=r[1];d.textContent=r[2];log.appendChild(d)})};
 if(imgs[m.file]&&imgs[m.file].complete)go(imgs[m.file]);else{const im=new Image();im.onload=()=>go(im);im.src='maps/'+m.file;imgs[m.file]=im}}
sl.oninput=draw;sl.value=maxT;draw();</script></body></html>"""


def page(run, rows):
    samples = [{"tick": r["tick"], "a": r["a"]} for r in rows if r.get("t") == "s"]
    maps = [{"tick": r["tick"], "file": r["file"], "scale": r.get("scale", 2)} for r in rows if r.get("t") == "m"]
    lg = []
    for r in rows:
        t = r.get("t")
        if t == "e": lg.append([r.get("tick", 0), "e", f"{hms(r.get('tick', 0))} {r.get('agent')} [{r.get('kind')}] {r.get('text')}"])
        elif t == "d": lg.append([r.get("tick", 0), "d", f"{hms(r.get('tick', 0))} {r.get('agent')} > {r.get('tool')} {json.dumps(r.get('args'))[:200]} = {str(r.get('result'))[:160]}"])
        elif t == "c": lg.append([r.get("tick", 0), "c", f"{hms(r.get('tick', 0))} {r.get('text')}"])
    data = json.dumps({"samples": samples, "maps": maps, "log": lg})
    with open(os.path.join(run, "view.html"), "w") as f: f.write(PAGE.replace("__DATA__", data))


def main():
    if len(sys.argv) < 2: print(__doc__); sys.exit(64)
    run = sys.argv[1]; rows = load(run)
    hdr = next((r for r in rows if r.get("t") == "header"), {})
    print(f"run {run}: world {hdr.get('world')}, {sum(1 for r in rows if r.get('t') == 's')} samples, {sum(1 for r in rows if r.get('t') == 'e')} events, {sum(1 for r in rows if r.get('t') == 'd')} decisions, {sum(1 for r in rows if r.get('t') == 'm')} maps")
    for t, s in highlights(rows): print(f"  {hms(t)}  {s}")
    if "--text" not in sys.argv: page(run, rows); print("page:", os.path.join(run, "view.html"))


if __name__ == "__main__":
    main()
