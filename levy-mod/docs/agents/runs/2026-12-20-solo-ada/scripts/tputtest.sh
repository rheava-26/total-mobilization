#!/usr/bin/env bash
# boots N throwaway servers on pristine copies (agent mode, self-stepping, one spawned agent, no session), measures ticks over 120 s each, stops them.
set -u; N=${1:-3}
. /home/user/total-mobilization/levy-mod/tools/ship/env.sh; use_dotnet8
for k in $(seq 1 $N); do
  R=/home/user/solo/tput$k; rm -rf $R; mkdir -p $R/save/Mods $R/world $R/out
  cp -a /home/user/solo/tml $R/tml; cp /home/user/solo/save/Mods/* $R/save/Mods/; cp /home/user/solo/pristine/AdaCmp.* $R/world/
  mkfifo $R/fifo; ( exec sleep 900 > $R/fifo ) & echo $! > $R/hold.pid
  ( cd $R/tml && LEVY_AGENTMODE=1 LEVY_AGENT_PORT=$((9590+k)) LEVY_AGENT_ADMIN_TOKEN=tp$k LEVY_AGENT_DIR=$R/out LEVY_AGENT_RECORD=1 LEVY_AGENT_PAUSE_ON=none LEVY_AGENT_REPORT_MIN=2 LEVY_AGENT_MAP_MIN=2 exec dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $R/save -port $((9580+k)) -maxplayers 1 -world $R/world/AdaCmp.wld < $R/fifo > $R/console 2>&1 ) & echo $! > $R/srv.pid
done
for k in $(seq 1 $N); do R=/home/user/solo/tput$k; for i in $(seq 1 200); do grep -q "Listening on port" $R/console && break; sleep 2; done; curl -s -X POST -H "Authorization: Bearer tp$k" -d '{"id":"a1","name":"Pvt. Ada"}' http://127.0.0.1:$((9590+k))/admin/spawn_agent >/dev/null; done
sleep 10
for k in $(seq 1 $N); do curl -s http://127.0.0.1:$((9590+k))/health > /home/user/solo/tput$k/h0; done; sleep 120
for k in $(seq 1 $N); do curl -s http://127.0.0.1:$((9590+k))/health > /home/user/solo/tput$k/h1; python3 -I -c "
import json,sys; a=json.load(open(sys.argv[1])); b=json.load(open(sys.argv[2])); print(sys.argv[3], {k:(a.get(k),b.get(k)) for k in a if 'tick' in k.lower()})" /home/user/solo/tput$k/h0 /home/user/solo/tput$k/h1 $k; done
uptime
for k in $(seq 1 $N); do R=/home/user/solo/tput$k; echo exit > $R/fifo & done; sleep 20
for k in $(seq 1 $N); do R=/home/user/solo/tput$k; kill $(cat $R/srv.pid) $(cat $R/hold.pid) 2>/dev/null; rm -rf $R/tml $R/save; done
