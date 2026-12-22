#!/usr/bin/env bash
# health sample every 5 s per run (ticks, paused, attended) into <run>/health5.log, until all three servers are gone
while :; do alive=0
  for k in 1 2 3; do R=/home/user/solo/r$k; P=$(cat $R/server.pid 2>/dev/null); kill -0 "$P" 2>/dev/null || continue; alive=1
    echo "$(date +%s) $(curl -s -m 3 http://127.0.0.1:$((9479+2*k))/health)" >> $R/health5.log; done
  [ $alive = 0 ] && break; sleep 5; done
