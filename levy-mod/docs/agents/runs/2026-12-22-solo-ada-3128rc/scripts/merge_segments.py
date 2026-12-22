#!/usr/bin/env python3
"""merge_segments.py RUN OUTDIR: one timeline from a segmented cfull.sh run. Each segment's rows are kept up to its kept tick (its last save; the
rest was rolled back by the restart) and shifted by the kept ticks of the segments before it. Writes OUTDIR/out/run-merged/{run.jsonl,view.jsonl}
and copies the last segment's notes. Rows without a tick (headers, name tables, palette) are kept."""
import glob, json, os, shutil, sys
R, O = sys.argv[1], sys.argv[2]
segs = sorted(glob.glob(R + '/seg*'), key=lambda p: int(p.rsplit('seg', 1)[1]))
od = os.path.join(O, 'out', 'run-merged'); os.makedirs(od, exist_ok=True)
off = 0; info = []
outs = {f: open(os.path.join(od, f), 'w') for f in ('run.jsonl', 'view.jsonl')}
for i, s in enumerate(segs):
    kept = int(open(s + '/kept_ticks').read().split()[0])
    rd = sorted(glob.glob(s + '/out/run-*'))[0]
    for f, w in outs.items():
        p = os.path.join(rd, f); n = dropped = 0
        if not os.path.exists(p): continue
        for line in open(p):
            try: e = json.loads(line)
            except Exception: continue
            if 'tick' in e:
                if e['tick'] > kept: dropped += 1; continue
                e['tick'] += off
            elif i > 0 and e.get('t') in ('header', 'vh'): continue
            e['seg'] = i + 1; w.write(json.dumps(e, separators=(',', ':')) + '\n'); n += 1
        info.append((os.path.basename(s), f, n, dropped))
    off += kept
for w in outs.values(): w.close()
last = sorted(glob.glob(segs[-1] + '/out/run-*'))[0]
for d in ('notes', 'feedback'):
    if os.path.isdir(os.path.join(last, d)): shutil.copytree(os.path.join(last, d), os.path.join(od, d), dirs_exist_ok=True)
print(json.dumps({'run': R, 'total_ticks': off, 'parts': info}))
