# ticks per second over 5 s intervals where the world ran (not paused, attended) at both ends; per run
import json, sys
for r in sys.argv[1:]:
    rows=[]
    for l in open(f"/home/user/solo/{r}/health5.log"):
        t, _, j = l.partition(" ")
        try: d=json.loads(j)
        except Exception: continue
        rows.append((int(t), d.get("ticks"), d.get("paused"), d.get("attended")))
    num=den=0; rates=[]
    for a,b in zip(rows, rows[1:]):
        if a[2] or b[2] or not a[3] or not b[3] or b[0]-a[0] > 8: continue
        dt=b[0]-a[0]; dk=b[1]-a[1]; num+=dk; den+=dt; rates.append(dk/dt)
    rates.sort()
    print(r, "running s", den, "ticks/s", round(num/den,1) if den else None, "median", rates[len(rates)//2] if rates else None, "n", len(rates))
