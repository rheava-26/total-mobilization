#!/usr/bin/env python3
"""guide_measures.py RUNDIR... (merged run dirs with out/run-*/run.jsonl + view.jsonl): night deaths, shelter script use, digging near spawn,
time to first ore and ores held. Spawn x 3200, surface spawn y 404; 'near spawn' = within 30 tiles of x 3200. Item names from /home/user/solo3128/names.json."""
import json, sys, glob, re, collections
N = json.load(open('/home/user/solo3128/names.json'))['result']['item']
def hms(t): s = int(t / 60); return f"{s//3600}:{s%3600//60:02d}:{s%60:02d}"
for R in sys.argv[1:]:
    rd = sorted(glob.glob(R + '/out/run-*'))[0]; S = []; E = []; D = []
    for l in open(rd + '/run.jsonl'):
        try: e = json.loads(l)
        except Exception: continue
        t = e.get('t')
        if t == 's': S.append(e)
        elif t == 'e': E.append(e)
        elif t == 'd': D.append(e)
    def day_at(tk):
        prev = None
        for s in S:
            if s['tick'] > tk: break
            prev = s
        return prev.get('day') if prev else None
    deaths = [e for e in E if e.get('kind') == 'death' and 'not recorded' not in e.get('text', '')]
    night = [(hms(e['tick']), e['text'][16:70]) for e in deaths if day_at(e['tick']) is False]
    # shelter script
    shel_calls = [d for d in D if d['tool'] == 'run_script' and (d.get('args') or {}).get('name') == 'shelter']
    shel_ev = collections.Counter(e['kind'] for e in E if (e.get('kind') or '').startswith('script_') and (e.get('text') or '').startswith('shelter'))
    shel_night = sum(1 for d in shel_calls if day_at(d['tick']) is False)
    # digging near spawn: dig calls started with the body within 30 tiles of x 3200, and the deepest body y within that band
    pos_at = {}
    for s in S: pos_at[s['tick']] = s['a'][0]
    ticks = sorted(pos_at)
    import bisect
    def pos(tk):
        i = bisect.bisect_right(ticks, tk) - 1
        return pos_at[ticks[i]] if i >= 0 else None
    DIG = ('body_dig_hold', 'body_dig_to', 'dig_hold', 'dig_to')
    near_digs = []
    for d in D:
        a = json.dumps(d.get('args'))
        isdig = d['tool'] in DIG or (d['tool'] == 'queue' and 'dig' in a)
        p = pos(d['tick'])
        if isdig and p and p[3] > 0 and abs(p[1] - 3200) <= 30 and p[2] <= 420:
            x0 = p[1]; dep = max((a2[2] for s2 in S if d['tick'] <= s2['tick'] <= d['tick'] + 7200 for a2 in s2['a'] if a2[3] > 0 and abs(a2[1] - x0) <= 3), default=p[2])
            near_digs.append((hms(d['tick']), d['tool'], round(p[1]), round(p[2]), round(dep), a[:60]))
    near_deep = max((a[2] for s in S for a in s['a'] if a[3] > 0 and abs(a[1] - 3200) <= 30), default=None)
    near_deep_10 = max((a[2] for s in S for a in s['a'] if a[3] > 0 and abs(a[1] - 3200) <= 10), default=None)
    # ore: first time an Ore item is in the bag, and the most of each ore held at once
    first_ore = None; most = collections.Counter(); bag = {}
    for l in open(rd + '/view.jsonl'):
        if '"inv"' not in l[:30]: continue
        e = json.loads(l)
        if e.get('t') != 'inv': continue
        if e.get('full'): bag = {}
        for sl, it, st, pf in e.get('set', []): bag[sl] = (it, st)
        for sl in e.get('clr', []): bag.pop(sl, None)
        cnt = collections.Counter()
        for it, st in bag.values():
            nm = N.get(str(it), str(it))
            if nm.endswith(' Ore'): cnt[nm] += st
        if cnt and first_ore is None: first_ore = (hms(e['tick']), dict(cnt))
        for k, v in cnt.items(): most[k] = max(most[k], v)
    print(json.dumps({'run': R.split('/')[-1], 'deaths': len(deaths), 'night_deaths': len(night), 'night_list': night,
                      'shelter_calls': len(shel_calls), 'shelter_at_night': shel_night, 'shelter_events': dict(shel_ev),
                      'surface_digs_near_spawn_n': len(near_digs), 'surface_digs_near_spawn': near_digs[:6], 'max_depth_below_spawn_from_those': (max(x[4] for x in near_digs) - 404) if near_digs else 0, 'deepest_y_within30_of_spawn': round(near_deep) if near_deep else None,
                      'deepest_y_within10_of_spawn': round(near_deep_10) if near_deep_10 else None, 'first_ore': first_ore, 'most_ore_held': dict(most)}))
