#!/usr/bin/env bash
# agents.sh [ids...] : start the supervised headless agent sessions (default a1..a6) against the run's tokens.json
set -u
R=/home/user/r1220; RUN=$R/run; A=/home/user/total-mobilization/levy-mod/tools/agents
TOK=$(ls -t $RUN/out/run-*/tokens.json | head -1)
END=$(date -d '2026-12-21 17:00:00 UTC' +%s); WALL=$(( END - $(date +%s) ))
TEAM="a1 Pvt. Ada; a2 Pvt. Montiago; a3 Pvt. Calypso; a4 Pvt. Jeremy; a5 Pvt. Sydney; a6 Pvt. Belle"
mkdir -p $RUN/agenthome $RUN/pids $RUN/agents
IDS=${*:-a1 a2 a3 a4 a5 a6}
for id in $IDS; do
  M=claude-haiku-5-5; [ $id = a1 ] && M=claude-opus-5-5
  ( export FIRST_PROMPT=${FIRST_PROMPT:-} TMPDIR=$RUN/agenthome LEVY_AGENT_PIDDIR=$RUN/pids SUPERVISE=1 HEADLESS=1 WIKI=1 WALL_S=${WALL_OVERRIDE:-$WALL} MAX_RELAUNCH=100 MODEL=$M TEAM="$TEAM"
    exec setsid bash $A/run_agent.sh "$TOK" $id >> $RUN/agents/$id.stdout 2>> $RUN/agents/$id.stderr < /dev/null ) &
  echo "$id model $M wall ${WALL_OVERRIDE:-$WALL}s pid $!"; sleep 3
done
