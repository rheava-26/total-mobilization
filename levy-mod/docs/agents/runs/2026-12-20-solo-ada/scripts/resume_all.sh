#!/usr/bin/env bash
# (re)start every full run that is not complete and has no live server; then the 15-min checkpoint loop. Safe to call after a container restart.
cd /home/user/solo
for k in 1 2 3; do r=c$k; GP=$((9478+2*k)); LP=$((9479+2*k))
  grep -q "RUN COMPLETE" $r/operator.log 2>/dev/null && continue
  S=$(ls -d $r/seg* 2>/dev/null | sort -V | tail -1); [ -n "$S" ] && kill -0 $(cat $S/server.pid 2>/dev/null) 2>/dev/null && continue
  setsid nohup bash cfull.sh $r $GP $LP >> $r.launch.log 2>&1 < /dev/null & sleep 20
done
pgrep -f "solo/scripts/cloop.sh" > /dev/null || setsid nohup bash /home/user/solo/scripts/cloop.sh > /home/user/solo/cloop.log 2>&1 < /dev/null &
