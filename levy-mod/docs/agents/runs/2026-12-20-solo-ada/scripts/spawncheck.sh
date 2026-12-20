#!/usr/bin/env bash
# boots a throwaway copy of the pristine world, spawns a1, prints status, takes a map snapshot, exits. Leaves /home/user/solo/spawncheck.
set -u
R=/home/user/solo/spawncheck; rm -rf "$R"; mkdir -p "$R/save/Mods" "$R/world" "$R/out"
. /home/user/total-mobilization/levy-mod/tools/ship/env.sh
cp -a /home/user/solo/tml "$R/tml"; cp /home/user/solo/save/Mods/* "$R/save/Mods/"; cp /home/user/solo/pristine/AdaCmp.* "$R/world/"
use_dotnet8; FIFO=$R/fifo; mkfifo "$FIFO"; ( exec sleep 900 > "$FIFO" ) & HOLD=$!
ADMIN=chk$RANDOM$RANDOM
( cd "$R/tml" && LEVY_AGENTMODE=1 LEVY_AGENT_PORT=9489 LEVY_AGENT_ADMIN_TOKEN=$ADMIN LEVY_AGENT_DIR=$R/out LEVY_AGENT_RECORD=1 LEVY_AGENT_PAUSE_ON='*' LEVY_AGENT_PAUSE_UNATTENDED=1 exec dotnet tModLoader.dll -server -nosteam -tmlsavedirectory "$R/save" -port 9488 -maxplayers 1 -world "$R/world/AdaCmp.wld" < "$FIFO" > "$R/console" 2>&1 ) & SRV=$!
for i in $(seq 1 200); do grep -q "Listening on port" "$R/console" && break; sleep 2; done; sleep 5
SP=$(curl -s -X POST -H "Authorization: Bearer $ADMIN" -d '{"id":"a1","name":"Pvt. Ada"}' http://127.0.0.1:9489/admin/spawn_agent); echo "$SP" | head -c 600; echo
T=$(python3 -I -c 'import json,sys; d=json.load(open(sys.argv[1])); print(next(a["token"] for a in d["agents"] if a["id"]=="a1"))' $(ls $R/out/run-*/tokens.json | head -1))
curl -s -X POST -H "Authorization: Bearer $T" -d '{}' http://127.0.0.1:9489/tool/status | head -c 2500; echo
curl -s -X POST -H "Authorization: Bearer $ADMIN" -d '{"scale":2}' http://127.0.0.1:9489/admin/map_snapshot | head -c 300; echo
echo exit > "$FIFO"; for i in $(seq 1 40); do kill -0 $SRV 2>/dev/null || break; sleep 1; done; kill $SRV $HOLD 2>/dev/null
ls -R $R/out | head -20
