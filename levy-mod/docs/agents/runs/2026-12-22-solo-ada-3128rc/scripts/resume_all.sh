#!/usr/bin/env bash
# d1-d3 (3.1.28rc): (re)start every full run that is not complete and has no live server; then the 15-min checkpoint loop. Safe after a container restart.
cd /home/user/solo3128
for k in 1 2 3; do r=d$k; GP=$((9578+2*k)); LP=$((9579+2*k))
  grep -q "RUN COMPLETE" $r/operator.log 2>/dev/null && continue
  S=$(ls -d $r/seg* 2>/dev/null | sort -V | tail -1); [ -n "$S" ] && kill -0 $(cat $S/server.pid 2>/dev/null) 2>/dev/null && continue
  setsid nohup bash scripts/cfull.sh $r $GP $LP >> $r.launch.log 2>&1 < /dev/null & sleep 20
done
pgrep -f "solo3128/scripts/cloop.sh" > /dev/null || setsid nohup bash /home/user/solo3128/scripts/cloop.sh > /home/user/solo3128/cloop.log 2>&1 < /dev/null &
