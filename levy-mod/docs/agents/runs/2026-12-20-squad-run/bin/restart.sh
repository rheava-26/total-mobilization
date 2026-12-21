#!/usr/bin/env bash
# restart.sh : disclosed restart for a code fix. Stops the six supervisors (by their pid files), saves and exits the server, boots it again on the same world,
# rebinds a1..a6 to their existing levies (add_agent, no start kit, same tokens), copies each agent's own notes and feedback into the new run folder, starts the supervisors with the continuation prompt.
set -u
R=/home/user/r1220; RUN=$R/run; A=/home/user/total-mobilization/levy-mod/tools/agents; B=$R/bin/admin.sh
OLD=$(ls -d $RUN/out/run-* | tail -1); OLDTOK=$OLD/tokens.json
log() { echo "[restart $(date -u +%H:%M:%S)] $*" | tee -a $RUN/logs/operator.log; }
log "stopping supervisors a1..a6 (processes only, by pid file)"
for id in a1 a2 a3 a4 a5 a6; do LEVY_AGENT_PIDDIR=$RUN/pids bash $A/stop_agent.sh $id >> $RUN/logs/operator.log 2>&1; done
sleep 5
log "world save + exit (server pid $(cat $RUN/server.pid))"
echo save > $RUN/stdin.fifo; sleep 40; echo exit > $RUN/stdin.fifo
for i in $(seq 1 120); do kill -0 $(cat $RUN/server.pid) 2>/dev/null || break; sleep 1; done
kill -0 $(cat $RUN/server.pid) 2>/dev/null && { log "server did not exit; stopping it by pid"; kill $(cat $RUN/server.pid); sleep 5; }
kill $(cat $RUN/hold.pid) 2>/dev/null
cp -f $R/tml/tModLoader-Logs/server.log $RUN/logs/server-$(basename $OLD).log
log "server stopped; world files: $(ls -la --time-style=+%T $RUN/world/*.wld $RUN/world/*.twld | awk '{print $6, $7}' | tr '\n' ' ')"
bash $R/bin/server.sh levy-squad-01 | tee -a $RUN/logs/operator.log || exit 1
NEW=$(ls -d $RUN/out/run-* | tail -1); log "new run folder $NEW"
python3 -I - "$OLDTOK" <<'PY' > $RUN/rebind.list
import json,sys
for a in json.load(open(sys.argv[1]))["agents"]: print(a["id"], a["token"], a["name"])
PY
n=1; while read id tok name; do
  r=$($B add_agent "{\"id\":\"$id\",\"levy_id\":${id#a},\"token\":\"$tok\",\"start_kit\":false}"); log "add_agent $id: $(echo $r | cut -c1-220)"
done < $RUN/rebind.list
cp -r $OLD/notes/. $NEW/notes/; [ -d $OLD/feedback ] && mkdir -p $NEW/feedback && cp -r $OLD/feedback/. $NEW/feedback/
log "copied notes ($(ls $NEW/notes | tr '\n' ' ')) and feedback into the new run folder"
FIRST_PROMPT=cont bash $R/bin/agents.sh | tee -a $RUN/logs/operator.log
