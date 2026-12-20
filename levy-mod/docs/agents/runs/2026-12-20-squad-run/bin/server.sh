#!/usr/bin/env bash
# server.sh WORLD_NAME : boot the agent-mode server for the squad run on $RUN/world/<name>.wld (ports 9520 game / 9521 link)
set -u
. /home/user/total-mobilization/levy-mod/tools/ship/env.sh
R=/home/user/r1220; RUN=$R/run; W=$1
mkdir -p $RUN/out $RUN/world $RUN/logs
write_enabled $R/save/Mods SerousCommonLib MagicStorage CalamityModMusic CalamityMod Levy
use_dotnet8
[ -f $RUN/admin.token ] || echo "sq-admin-$(date +%s%N | sha256sum | cut -c1-24)" > $RUN/admin.token
FIFO=$RUN/stdin.fifo; rm -f $FIFO; mkfifo $FIFO
( exec sleep 200000 > $FIFO ) & echo $! > $RUN/hold.pid
export LEVY_AGENTMODE=1 LEVY_AGENT_PORT=9521 LEVY_AGENT_ADMIN_TOKEN=$(cat $RUN/admin.token) LEVY_AGENT_DIR=$RUN/out LEVY_AGENT_RECORD=1 \
  LEVY_AGENT_PAUSE_TIMEOUT=120 LEVY_AGENT_REPORT_MIN=2 LEVY_AGENT_MAP_MIN=2 LEVY_AGENT_PAUSE_UNATTENDED=1
( cd $R/tml && exec dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $R/save -port 9520 -maxplayers 8 -world $RUN/world/$W.wld < $FIFO >> $RUN/logs/server.console 2>&1 ) &
echo $! > $RUN/server.pid; echo "server pid $(cat $RUN/server.pid)"
for i in $(seq 1 300); do curl -s -m 3 http://127.0.0.1:9521/health >/dev/null 2>&1 && { echo "link up after $((i*2))s"; exit 0; }; kill -0 $(cat $RUN/server.pid) 2>/dev/null || { echo "server died"; tail -20 $RUN/logs/server.console; exit 2; }; sleep 2; done
echo "timed out"; exit 1
