#!/usr/bin/env python3
# digest.py RUN_DIR PERF.jsonl [since_tick] : per-agent summary from run.jsonl (deaths with cause, position, depth, calls, errors, stuck) + tick rate from perf.jsonl
import json, sys, collections
rd, perf = sys.argv[1], sys.argv[2]; since = int(sys.argv[3]) if len(sys.argv) > 3 else 0
A = collections.defaultdict(lambda: {'deaths': [], 'calls': 0, 'errors': 0, 'stuck': [], 'chat': 0, 'last': None, 'deepest': 0, 'xmin': 1e9, 'xmax': -1e9, 'tools': collections.Counter()})
lastdead = {}; tick = 0; day = None; tm = None
for l in open(f'{rd}/run.jsonl'):
    try: e = json.loads(l)
    except Exception: continue
    t = e.get('t'); tk = e.get('tick', 0)
    if t == 's':
        tick = tk; day = e.get('day'); tm = e.get('time')
        for r in e['a']:
            a = A[r[0]]; dead = len(r) > 12 and r[12] == 1
            if tk >= since:
                a['last'] = [round(r[1]), round(r[2]), r[3], r[4], r[5], r[7]]; a['deepest'] = max(a['deepest'], r[2]); a['xmin'] = min(a['xmin'], r[1]); a['xmax'] = max(a['xmax'], r[1])
            lastdead[r[0]] = dead
    if tk < since: continue
    if t == 'd':
        a = A[e['agent']]; a['calls'] += 1; a['tools'][e.get('tool')] += 1
        res = str(e.get('result', ''))[:300].lower()
        if '"error"' in res or 'refused' in res or res.startswith('error'): a['errors'] += 1
    elif t == 'e':
        a = A[e.get('agent')]; k = e.get('kind')
        if k == 'death': a['deaths'].append({'tick': tk, 'text': e.get('text', '')[:220], 'xy': [(e.get('data') or {}).get('x'), (e.get('data') or {}).get('y')]})
        if k == 'script_stuck': a['stuck'].append({'tick': tk, 'text': e.get('text', '')[:200]})
    elif t == 'c':
        for k2, v in A.items(): pass
names = {}
out = {'tick': tick, 'game_min': round(tick / 3600, 1), 'game_days': round(tick / 86400, 2), 'day': day, 'time': tm, 'agents': {}}
for k, a in sorted(A.items()):
    if k is None: continue
    out['agents'][k] = {'last [x,y,hp,hpmax,state,script]': a['last'], 'deepest_y': round(a['deepest']), 'x_range': [round(a['xmin']), round(a['xmax'])], 'calls': a['calls'], 'errors_approx': a['errors'],
                        'deaths': a['deaths'], 'stuck_events': len(a['stuck']), 'stuck_last3': a['stuck'][-3:], 'top_tools': a['tools'].most_common(8)}
# tick rate: ticks gained per second over samples where the world was attended
rows = [json.loads(l) for l in open(perf)]
att_s = 0; dt_ticks = 0
for p, q in zip(rows, rows[1:]):
    hp, hq = p.get('health', {}), q.get('health', {})
    if 'ticks' in hp and 'ticks' in hq and hq.get('attended'):
        att_s += q['t'] - p['t']; dt_ticks += hq['ticks'] - hp['ticks']
out['ticks_per_attended_s_whole_run'] = round(dt_ticks / att_s, 1) if att_s else None
print(json.dumps(out, indent=1))
