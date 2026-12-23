#!/usr/bin/env bash
# one line per run: server, segment, total kept+current ticks, deaths
for k in 1 2 3; do R=/home/user/solo-guide/e$k; S=$(ls -d $R/seg* | sort -V | tail -1); kill -0 $(cat $S/server.pid) 2>/dev/null && a=up || a=DOWN
  kept=0; for d in $(ls -d $R/seg* | sort -V); do [ "$d" = "$S" ] && continue; kept=$((kept+$(cat $d/kept_ticks))); done
  t=$(tail -1 $S/health5.log 2>/dev/null | cut -d' ' -f2- | python3 -c "import json,sys; print(json.load(sys.stdin)['ticks'])" 2>/dev/null || echo 0)
  deaths=0; for f in $R/seg*/out/run-*/run.jsonl; do deaths=$((deaths+$(grep -c '"kind":"death"' $f))); done
  c=$(grep -c "RUN COMPLETE" $R/operator.log); echo "e$k $a $(basename $S) $((kept+t)) ticks ($(( (kept+t)/3600 )) min) deaths $deaths complete $c"; done
