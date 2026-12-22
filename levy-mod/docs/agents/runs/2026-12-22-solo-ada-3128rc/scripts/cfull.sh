#!/usr/bin/env bash
# One FULL solo Ada run that survives container restarts: cfull.sh NAME GAMEPORT LINKPORT
# First call: fresh pristine world, spawn_agent, default prompt. Any later call (after a restart killed the last segment): boots the last saved world,
# rebinds Ada with add_agent (levy 1, no start kit), copies her notes into the new run folder, relaunches with the standard continuation prompt.
# The world is saved through the console every 5 min (saves.log: wall time + tick before each save). A segment's kept game time = its tick at the last save
# (or its final tick on a clean end); the run ends when the kept game time of all segments reaches TARGET_TICKS (100 game min = 360000).
set -u
NAME=$1; GP=$2; LP=$3
# 3.1.28rc replication (d1-d3): the prompt/GUIDE and MCP bridge come from origin/run-1220-solo (the c1-c3 harness), the mod from rc328
RAGENT=/home/user/solo-wt/levy-mod/tools/agents/run_agent.sh
REPO=/home/user/total-mobilization; SOLO=/home/user/solo3128; R=$SOLO/$NAME; TARGET=${TARGET_TICKS:-360000}
. "$REPO/levy-mod/tools/ship/env.sh"
mkdir -p "$R"; OPLOG=$R/operator.log; op() { echo "[$(date -u +%FT%TZ)] $*" | tee -a "$OPLOG"; }
SEG=$(( $(ls -d "$R"/seg* 2>/dev/null | wc -l) + 1 )); S=$R/seg$SEG; mkdir -p "$S"
# kept ticks of earlier segments
KEPT=0
for d in $(ls -d "$R"/seg* 2>/dev/null | sort -V); do [ "$d" = "$S" ] && continue
  if [ -f "$d/kept_ticks" ]; then k=$(cat "$d/kept_ticks")
  else k=$(tail -1 "$d/saves.log" 2>/dev/null | awk '{print $2}'); k=${k:-0}; echo "$k" > "$d/kept_ticks"
    last=$(tail -1 "$d/health5.log" 2>/dev/null | python3 -I -c 'import sys,json; l=sys.stdin.read().split(" ",1); print(json.loads(l[1]).get("ticks") if len(l)>1 else 0)' 2>/dev/null)
    op "segment $(basename $d) was cut (no clean end): kept $k ticks (last save), last tick seen ${last:-?}, lost $(( ${last:-0} - k )) ticks ($(( (${last:-0} - k) / 3600 )) game min) to the rollback"; fi
  KEPT=$((KEPT + k)); done
op "segment $SEG starts; kept so far $KEPT ticks ($((KEPT / 3600)) game min) of $TARGET"
[ "$KEPT" -ge "$TARGET" ] && { op "target already reached: nothing to do"; exit 0; }
if [ "$SEG" = 1 ]; then
  [ -d "$R/tml" ] || cp -a "$SOLO/tml" "$R/tml"
  mkdir -p "$R/save/Mods" "$R/world"; cp -f "$SOLO/save/Mods/"*.tmod "$SOLO/save/Mods/enabled.json" "$R/save/Mods/"
  cp -f "$SOLO/pristine/AdaCmp.wld" "$SOLO/pristine/AdaCmp.twld" "$R/world/"
  op "world copied from pristine: $(sha256sum "$R/world/AdaCmp.wld" | cut -c1-12)"
else
  mkdir -p "$S/world_at_start"; cp -f "$R/world/AdaCmp.wld" "$R/world/AdaCmp.twld" "$S/world_at_start/"
  op "resuming from the last saved world: wld $(sha256sum "$R/world/AdaCmp.wld" | cut -c1-12), saved $(date -u -r "$R/world/AdaCmp.wld" +%T)"
fi
use_dotnet8; rm -rf "$R/tml/tModLoader-Logs"; mkdir -p "$S/out"
ADMIN=solo-admin-$(date +%s%N | sha256sum | cut -c1-24); echo "$ADMIN" > "$S/admin.token"
FIFO=$S/stdin.fifo; rm -f "$FIFO"; mkfifo "$FIFO"; ( exec sleep 40000 > "$FIFO" ) & HOLD=$!
export LEVY_AGENTMODE=1 LEVY_AGENT_PORT=$LP LEVY_AGENT_ADMIN_TOKEN=$ADMIN LEVY_AGENT_DIR=$S/out LEVY_AGENT_RECORD=1 \
  LEVY_AGENT_PAUSE_ON='*' LEVY_AGENT_PAUSE_TIMEOUT=120 LEVY_AGENT_REPORT_MIN=2 LEVY_AGENT_MAP_MIN=2 LEVY_AGENT_PAUSE_UNATTENDED=1 LEVY_AGENT_CHECKIN_MIN=0
( cd "$R/tml" && exec dotnet tModLoader.dll -server -nosteam -tmlsavedirectory "$R/save" -port "$GP" -maxplayers 1 -world "$R/world/AdaCmp.wld" < "$FIFO" > "$S/server.console" 2>&1 ) & SRV=$!
echo "$SRV" > "$S/server.pid"; op "server pid $SRV ports $GP/$LP"
for i in $(seq 1 300); do grep -q "Listening on port\|Server started" "$S/server.console" 2>/dev/null && break; kill -0 $SRV 2>/dev/null || { op "server died at boot"; kill $HOLD; exit 2; }; sleep 2; done
sleep 5
H() { curl -s -m 5 "http://127.0.0.1:$LP/health" | python3 -I -c 'import sys,json; print(json.load(sys.stdin).get("ticks",0))' 2>/dev/null || echo 0; }
if [ "$SEG" = 1 ]; then
  # the 3.1.19 kit: no new-player start kit (no Starter Bag, no Field Manual); the body wields the Copper Shortsword; Copper Pickaxe and Copper Axe in the bag
  SP=$(curl -s -X POST -H "Authorization: Bearer $ADMIN" -d '{"id":"a1","name":"Pvt. Ada","start_kit":false}' "http://127.0.0.1:$LP/admin/spawn_agent")
  op "spawn_agent (start_kit false): $(echo "$SP" | cut -c1-160)"
  for it in "Copper Pickaxe" "Copper Axe"; do op "give (start kit, before the agent starts): $(curl -s -X POST -H "Authorization: Bearer $ADMIN" -d "{\"agent\":\"a1\",\"item\":\"$it\",\"count\":1}" "http://127.0.0.1:$LP/admin/give")"; done
else
  SP=$(curl -s -X POST -H "Authorization: Bearer $ADMIN" -d '{"id":"a1","name":"Pvt. Ada","levy_id":1,"start_kit":false}' "http://127.0.0.1:$LP/admin/add_agent")
  op "add_agent: $(echo "$SP" | cut -c1-300)"
  RUN=$(ls -d "$S"/out/run-* | head -1); PREV=$(ls -d "$R"/seg$((SEG-1))/out/run-* | head -1)
  mkdir -p "$RUN/notes"; cp -f "$PREV/notes/a1.txt" "$RUN/notes/a1.txt" 2>/dev/null && op "notes copied from $(basename $(dirname $(dirname $PREV)))/$(basename $PREV) ($(wc -c < "$RUN/notes/a1.txt") bytes)"
fi
TOK=$(ls "$S"/out/run-*/tokens.json | head -1)
# health every 5 s; save every 5 min; stop the agent at the target
( n=0; while kill -0 $SRV 2>/dev/null; do t=$(date +%s); echo "$t $(curl -s -m 3 "http://127.0.0.1:$LP/health")" >> "$S/health5.log"
    n=$((n+1)); if [ $((n % 60)) = 0 ]; then tk=$(H); echo "$(date -u +%FT%TZ) $tk" >> "$S/saves.log"; echo save > "$FIFO"; fi
    tk=$(tail -1 "$S/health5.log" | python3 -I -c 'import sys,json; l=sys.stdin.read().split(" ",1); print(json.loads(l[1]).get("ticks",0))' 2>/dev/null || echo 0)
    if [ $((KEPT + ${tk:-0})) -ge "$TARGET" ] && [ ! -f "$S/target_reached" ]; then touch "$S/target_reached"; echo "$(date -u +%FT%TZ) target reached at segment tick $tk" >> "$OPLOG"
      curl -s -X POST -H "Authorization: Bearer $ADMIN" -d '{"id":"a1"}' "http://127.0.0.1:$LP/admin/stop_agent" >> "$OPLOG"; echo >> "$OPLOG"; fi
    sleep 5; done ) & HL=$!
NAME_=Pvt._Ada; URL=http://127.0.0.1:$LP; WIKI=1
if [ "$SEG" = 1 ]; then PROMPT_ARGS=(); else
  CONT=$(NAME=Pvt._Ada URL="http://127.0.0.1:$LP" WIKI=1 bash -c '
    RA=/home/user/solo-wt/levy-mod/tools/agents/run_agent.sh
    eval "$(sed -n "/^time_note() {/,/^}/p" $RA)"
    eval "$(grep -E "^(GUIDE=|\[ \"\\\$\{WIKI|\[ -n \"\\\$\{TEAM|GUIDE=\"\\\$GUIDE)" $RA)"
    eval "$(grep "^cont_prompt()" $RA)"; cont_prompt')
  echo "$CONT" > "$S/cont_prompt.txt"; PROMPT_ARGS=("$CONT"); op "continuation prompt: $(echo "$CONT" | cut -c1-120)... ($(echo "$CONT" | wc -c) chars)"
fi
op "agent start (segment $SEG): SUPERVISE=1 HEADLESS=1 WIKI=1 WALL_S=9000 MAX_RELAUNCH=8 MODEL=claude-opus-5-5"
mkdir -p "$S/tmp"; cd "$S" && TMPDIR=$S/tmp SUPERVISE=1 HEADLESS=1 WIKI=1 WALL_S=9000 MAX_RELAUNCH=8 MODEL=claude-opus-5-5 LEVY_AGENT_PIDDIR=$S/pids \
  bash "$RAGENT" "$TOK" a1 "${PROMPT_ARGS[@]}" > "$S/agent.stdout" 2> "$S/agent.stderr"
op "supervisor ended rc=$?"
tk=$(H); echo "$(date -u +%FT%TZ) $tk final" >> "$S/saves.log"; echo save > "$FIFO"; sleep 15; echo exit > "$FIFO"; op "save + exit sent at segment tick $tk"
echo "$tk" > "$S/kept_ticks"; op "segment $SEG kept $tk ticks; run total $((KEPT + tk)) ($(( (KEPT + tk) / 3600 )) game min)"
for i in $(seq 1 60); do kill -0 $SRV 2>/dev/null || break; sleep 1; done
kill -0 $SRV 2>/dev/null && { op "server still up: kill $SRV"; kill $SRV; }
kill $HOLD $HL 2>/dev/null; cp -f "$R/tml/tModLoader-Logs/server.log" "$S/server.log" 2>/dev/null
[ $((KEPT + tk)) -ge "$TARGET" ] && op "RUN COMPLETE: $((KEPT + tk)) ticks" || op "segment ended before the target (supervisor stopped): needs a look"
