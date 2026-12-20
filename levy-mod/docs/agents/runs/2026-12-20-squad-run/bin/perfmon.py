#!/usr/bin/env python3
# perfmon.py : every 60 s append one JSON line to run/perf.jsonl: /health (ticks, attended, paused), and CPU% / RSS of the server and of each agent's processes (from the pid files)
import json, os, time, urllib.request, glob
RUN = '/home/user/r1220/run'; CLK = os.sysconf('SC_CLK_TCK'); prev = {}
def stat(pid):
    try:
        f = open(f'/proc/{pid}/stat').read().rsplit(')', 1)[1].split(); ut, st = int(f[11]), int(f[12])
        rss = int(open(f'/proc/{pid}/statm').read().split()[1]) * os.sysconf('SC_PAGE_SIZE')
        return (ut + st) / CLK, rss
    except Exception: return None
def kids(pid):
    out = [pid]
    for p in os.listdir('/proc'):
        if p.isdigit():
            try:
                if int(open(f'/proc/{p}/stat').read().rsplit(')', 1)[1].split()[1]) == pid: out += kids(int(p))
            except Exception: pass
    return out
while True:
    t = time.time(); row = {'t': round(t), 'utc': time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime(t))}
    try: h = json.load(urllib.request.urlopen('http://127.0.0.1:9521/health', timeout=5)); row['health'] = {k: h.get(k) for k in ('ticks', 'attended', 'paused', 'agents')}
    except Exception as e: row['health'] = {'error': str(e)}
    groups = {}
    try: groups['server'] = [int(open(f'{RUN}/server.pid').read())]
    except Exception: pass
    for pf in glob.glob(f'{RUN}/pids/*.pids'):
        aid = os.path.basename(pf)[:-5]; ps = []
        for line in open(pf):
            parts = line.split()
            if len(parts) >= 2 and parts[0] == 'supervisor' and parts[1].isdigit(): ps.append(int(parts[1]))
        groups[aid] = ps
    res = {}
    for g, roots in groups.items():
        cpu = rss = 0.0; n = 0
        allp = set()
        for r in roots: allp.update(kids(r))
        for p in allp:
            s = stat(p)
            if s: cpu += s[0]; rss += s[1]; n += 1
        key = g; dc = None
        if key in prev: dc = (cpu - prev[key][0]) / max(1e-6, t - prev[key][1]) * 100
        prev[key] = (cpu, t)
        res[g] = {'procs': n, 'cpu_pct': None if dc is None else round(dc, 1), 'rss_mb': round(rss / 1048576)}
    row['proc'] = res
    try: row['load'] = open('/proc/loadavg').read().split()[:3]; m = dict(l.split(':') for l in open('/proc/meminfo').read().splitlines()[:3]); row['mem_avail_mb'] = int(m['MemAvailable'].split()[0]) // 1024
    except Exception: pass
    open(f'{RUN}/perf.jsonl', 'a').write(json.dumps(row) + '\n')
    time.sleep(max(1, 60 - (time.time() - t)))
