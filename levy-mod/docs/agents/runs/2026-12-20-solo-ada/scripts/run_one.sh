#!/usr/bin/env bash
# One solo Ada run: private install + save + fresh pristine world copy, agent-mode server, spawn Pvt. Ada, supervised Opus session for WALL_S.
#   run_one.sh NAME GAMEPORT LINKPORT
# Everything under /home/user/solo/NAME. operator.log lists every operator action.
set -u
NAME=$1; GP=$2; LP=$3
REPO=/home/user/total-mobilization; SOLO=/home/user/solo; R=$SOLO/$NAME
. "$REPO/levy-mod/tools/ship/env.sh"
OPLOG=$R/operator.log; mkdir -p "$R"
op() { echo "[$(date -u +%FT%TZ)] $*" | tee -a "$OPLOG"; }
[ -d "$R/tml" ] || cp -a "$SOLO/tml" "$R/tml"
mkdir -p "$R/save/Mods" "$R/world" "$R/out"
cp -f "$SOLO/save/Mods/"*.tmod "$SOLO/save/Mods/enabled.json" "$R/save/Mods/"
cp -f "$SOLO/pristine/AdaCmp.wld" "$SOLO/pristine/AdaCmp.twld" "$R/world/"
op "world copied from pristine: $(sha256sum "$R/world/AdaCmp.wld" | cut -c1-12)"
use_dotnet8; rm -rf "$R/tml/tModLoader-Logs"
ADMIN=solo-admin-$(date +%s%N | sha256sum | cut -c1-24); echo "$ADMIN" > "$R/admin.token"
FIFO=$R/stdin.fifo; rm -f "$FIFO"; mkfifo "$FIFO"; ( exec sleep 30000 > "$FIFO" ) & HOLD=$!
export LEVY_AGENTMODE=1 LEVY_AGENT_PORT=$LP LEVY_AGENT_ADMIN_TOKEN=$ADMIN LEVY_AGENT_DIR=$R/out LEVY_AGENT_RECORD=1 \
  LEVY_AGENT_PAUSE_ON='*' LEVY_AGENT_PAUSE_TIMEOUT=120 LEVY_AGENT_REPORT_MIN=2 LEVY_AGENT_MAP_MIN=2 LEVY_AGENT_PAUSE_UNATTENDED=1 LEVY_AGENT_CHECKIN_MIN=0
( cd "$R/tml" && exec dotnet tModLoader.dll -server -nosteam -tmlsavedirectory "$R/save" -port "$GP" -maxplayers 1 -world "$R/world/AdaCmp.wld" < "$FIFO" > "$R/server.console" 2>&1 ) & SRV=$!
echo "$SRV" > "$R/server.pid"; op "server pid $SRV ports $GP/$LP"
for i in $(seq 1 300); do grep -q "Listening on port\|Server started" "$R/server.console" 2>/dev/null && break; kill -0 $SRV 2>/dev/null || { op "server died at boot"; kill $HOLD; exit 2; }; sleep 2; done
sleep 5
TOK=$(ls "$R"/out/run-*/tokens.json 2>/dev/null | head -1); op "tokens: $TOK"
SP=$(curl -s -X POST -H "Authorization: Bearer $ADMIN" -H 'Content-Type: application/json' -d '{"id":"a1","name":"Pvt. Ada"}' "http://127.0.0.1:$LP/admin/spawn_agent")
echo "$SP" > "$R/spawn.json"; op "spawn_agent: $(echo "$SP" | cut -c1-300)"
TOK=$(ls "$R"/out/run-*/tokens.json | head -1)
# health log every 60 s (ticks, attended) for the ticks-per-attended-second check
( while kill -0 $SRV 2>/dev/null; do echo "$(date -u +%FT%TZ) $(curl -s -m 5 "http://127.0.0.1:$LP/health")" >> "$R/health.log"; sleep 60; done ) & HL=$!
op "agent start: SUPERVISE=1 HEADLESS=1 WIKI=1 WALL_S=${WALL_S:-6000} MAX_RELAUNCH=8 MODEL=claude-opus-5-5"
mkdir -p "$R/tmp"; cd "$R" && TMPDIR=$R/tmp SUPERVISE=1 HEADLESS=1 WIKI=1 WALL_S=${WALL_S:-6000} MAX_RELAUNCH=8 MODEL=claude-opus-5-5 LEVY_AGENT_PIDDIR=$R/pids \
  bash "$REPO/levy-mod/tools/agents/run_agent.sh" "$TOK" a1 > "$R/agent.stdout" 2> "$R/agent.stderr"
op "supervisor ended rc=$?"
op "agent home: $(ls -d $R/tmp/levy-agent-a1.* 2>/dev/null)"
echo save > "$FIFO"; sleep 15; echo exit > "$FIFO"; op "save + exit sent"
for i in $(seq 1 60); do kill -0 $SRV 2>/dev/null || break; sleep 1; done
kill -0 $SRV 2>/dev/null && { op "server still up: kill $SRV"; kill $SRV; }
kill $HOLD $HL 2>/dev/null; cp -f "$R/tml/tModLoader-Logs/server.log" "$R/server.log" 2>/dev/null
op "done"
