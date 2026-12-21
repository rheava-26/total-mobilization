#!/usr/bin/env bash
# status.sh : quick health check of the run
R=/home/user/r1220/run; RD=$(ls -d $R/out/run-* | head -1)
date -u +%H:%M:%S; curl -s -m 5 http://127.0.0.1:9521/health | python3 -c "import json,sys; d=json.load(sys.stdin); print('ticks',d['ticks'],'attended',d['attended'],'paused',d['paused'])" 2>&1
kill -0 $(cat $R/server.pid) 2>/dev/null && echo "server up" || echo "SERVER DOWN"
for h in $R/agenthome/levy-agent-*; do echo "$(basename $h | cut -c12-13): $(tail -1 $h/supervisor.log | cut -c1-150)"; done
grep -c '"kind":"death"' $RD/run.jsonl | sed 's/^/deaths: /'; tail -1 $R/perf.jsonl | cut -c1-400
