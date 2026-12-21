#!/usr/bin/env bash
# ckloop.sh START_SEG : run checkpoint.sh every 30 minutes until 17:05 UTC 12-21
N=$1; END=$(date -d '2026-12-21 17:05:00 UTC' +%s)
while [ "$(date +%s)" -lt "$END" ]; do sleep 1800; echo "[ckloop $(date -u +%T)] checkpoint $N"; bash /home/user/r1220/bin/checkpoint.sh $N 2>&1 | tail -3; N=$((N+1)); done
