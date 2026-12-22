#!/usr/bin/env bash
# checkpoint every 15 min while any full run is incomplete
n=0
while :; do sleep 900; n=$((n+1)); bash /home/user/solo3128/scripts/ccheckpoint.sh "checkpoint $(date -u +%m-%d\ %H:%M) UTC" >> /home/user/solo3128/cloop.log 2>&1
  done_all=1; for k in 1 2 3; do grep -q "RUN COMPLETE" /home/user/solo3128/d$k/operator.log 2>/dev/null || done_all=0; done; [ $done_all = 1 ] && break; done
