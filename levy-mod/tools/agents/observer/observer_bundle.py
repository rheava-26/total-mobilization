#!/usr/bin/env python3
"""Build the observer's read-only bundle: what is new in an agent run since the last look.
  observer_bundle.py --out-dir RUN_OUT --state STATE.json --since-utc ISO [--question-tick N]
Reads only the recorder's files (run.jsonl, notes/, feedback/, maps/) of every run folder under RUN_OUT; writes text to stdout and updates STATE.json
(byte offset per run.jsonl, feedback sizes). Standard library only."""
import argparse, collections, glob, json, os, time

ap = argparse.ArgumentParser(); ap.add_argument('--out-dir', required=True); ap.add_argument('--state', required=True); ap.add_argument('--question-tick', type=int, default=-1)
A = ap.parse_args()
st = json.load(open(A.state)) if os.path.exists(A.state) else {'off': {}, 'fb': {}}
runs = sorted(glob.glob(os.path.join(A.out_dir, 'run-*'))); out = []
P = lambda *s: out.append(' '.join(str(x) for x in s))
NOISY = {'enemy_seen', 'hit', 'script_progress', 'report', 'ally_found'}
hdr = None; last = {}; track = collections.defaultdict(list); ev = collections.defaultdict(list); chat = []; calls = collections.defaultdict(collections.Counter)
errs = collections.Counter(); recent = collections.defaultdict(list); noisy = collections.defaultdict(collections.Counter); tick0 = None; tick1 = None
for rd in runs:
    f = os.path.join(rd, 'run.jsonl'); off = st['off'].get(f, 0)
    if not os.path.exists(f): continue
    with open(f, 'rb') as fh:
        fh.seek(off); data = fh.read(); nl = data.rfind(b'\n'); data = data[:nl + 1] if nl >= 0 else b''
    st['off'][f] = off + len(data)
    for line in data.decode('utf-8', 'replace').splitlines():
        try: e = json.loads(line)
        except Exception: continue
        t = e.get('t'); tk = e.get('tick', 0)
        if t == 'header': hdr = e; continue
        if tick0 is None and tk: tick0 = tk
        tick1 = tk or tick1
        if t == 's':
            for r in e['a']:
                last[r[0]] = (tk, r, e.get('day'), e.get('time'))
                tr = track[r[0]]
                if not tr or tk - tr[-1][0] >= 3600: tr.append((tk, round(r[1]), round(r[2]), r[3]))
        elif t == 'e':
            k = e.get('kind')
            if k in NOISY: noisy[e.get('agent')][k] += 1
            else: ev[e.get('agent')].append((tk, k, (e.get('text') or '')[:260]))
        elif t == 'c': chat.append((tk, e.get('from'), (e.get('text') or '')[:400]))
        elif t == 'd':
            a = e.get('agent'); calls[a][e.get('tool')] += 1
            res = str(e.get('result', ''))
            if '"ok":false' in res.replace(' ', '') or '"error"' in res: errs[a] += 1
            recent[a].append((tk, e.get('tool'), json.dumps(e.get('args'))[:140], res[:160].replace('\n', ' ')))
surf = (hdr or {}).get('surface', 493); rock = (hdr or {}).get('rock', 679); spawn = (hdr or {}).get('spawn', [3195, 411])
P(f'# Bundle {time.strftime("%Y-%m-%d %H:%M UTC", time.gmtime())}; ticks {tick0} to {tick1} (60 ticks = 1 s of game; a full day is 86,400 ticks). Spawn {spawn}, surface layer y {surf}, rock layer y {rock} (bigger y = deeper).')
if A.question_tick >= 0: P(f'The check-in question was posted at tick {A.question_tick}.')
def layer(y): return 'sky/surface' if y < surf else ('underground' if y < rock else 'cavern')
P('\n## Agents now (last sample)')
for a, (tk, r, day, tm) in sorted(last.items()):
    P(f'- {a}: {"DEAD (respawning)" if r[3] == 0 else ""} x {round(r[1])} ({round(r[1]) - spawn[0]:+d} from spawn), y {round(r[2])} ({layer(r[2])}), HP {r[3]}/{r[4]}, state {r[5]}, action {r[6] or "-"}, script {r[7] or "-"}, dead {r[12] if len(r) > 12 else "?"}, {"day" if day else "night"}')
P('\n## Movement track (one point per 3,600 ticks: tick x y hp; x 0, y 0 means dead)')
for a, tr in sorted(track.items()): P(f'- {a}: ' + '; '.join(f'{t} {x},{y} {h}' for t, x, y, h in tr[-40:]))
P('\n## Events (deaths, stuck, done, finds; noisy kinds counted)')
for a in sorted(set(ev) | set(noisy), key=str):
    P(f'### {a}  (counts: {dict(noisy[a])})')
    for tk, k, tx in ev[a][-40:]: P(f'- {tk} {k}: {tx}')
P('\n## Chat (all lines)')
for tk, fr, tx in chat: P(f'- {tk} {fr}: {tx}')
P('\n## Tool use (counts, refusals/errors approx, last 6 calls)')
for a in sorted(calls, key=str):
    P(f'### {a}: {sum(calls[a].values())} calls, ~{errs[a]} refused/errors; top {calls[a].most_common(8)}')
    for c in recent[a][-6:]: P(f'- {c[0]} {c[1]} {c[2]} -> {c[3]}')
rd = runs[-1] if runs else None
if rd:
    P('\n## Notes (each agent\'s own notes file, last 2500 chars)')
    for n in sorted(glob.glob(os.path.join(rd, 'notes', '*.txt'))): P(f'### {os.path.basename(n)}\n' + open(n, errors='replace').read()[-2500:])
    P('\n## Feedback filed since the last look')
    for fb in sorted(glob.glob(os.path.join(rd, 'feedback', '*.txt'))):
        s = open(fb, errors='replace').read(); o = st['fb'].get(fb, 0); new = s[o:]; st['fb'][fb] = len(s)
        if new.strip(): P(f'### {os.path.basename(fb)}\n' + new[-3000:])
    maps = sorted(glob.glob(os.path.join(rd, 'maps', 'map_*.png')))
    if maps: P(f'\n## Latest map snapshot: {maps[-1]} (whole world, 4 tiles per pixel; agents are marked)')
json.dump(st, open(A.state, 'w'))
print('\n'.join(out))
