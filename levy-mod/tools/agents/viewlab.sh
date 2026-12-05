#!/usr/bin/env bash
# View-record lab: boots a private agent-mode server on a copy of ShipWorld (record on, close-up view record on), drives one agent body through a short scripted
# session over the HTTP link (viewlab_drive.py), stops the server, and leaves the run folder (run.jsonl, view.jsonl, maps/) under $VL_OUT.
#   viewlab.sh [-m MINUTES]      game minutes of play (default 6)      ports $VL_PORT (9410) and $VL_LINK (9411); lab root $VL_LAB (/home/user/lab/agentview)
# Build Levy into the lab save first:  build_mod.sh -i $VL_LAB/tml08 -s $VL_LAB/save08 Levy
# Only the server this script starts is stopped (by its own pid). Run it under `nice -n 19`.
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$HERE/../ship/env.sh"
VL_LAB=${VL_LAB:-/home/user/lab/agentview}; VL_PORT=${VL_PORT:-9410}; VL_LINK=${VL_LINK:-9411}; MIN=6
while getopts "m:" o; do case $o in m) MIN=$OPTARG;; *) exit 64;; esac; done
INSTALL=$VL_LAB/tml08; SAVE=$VL_LAB/save08; RUN=${VL_OUT:-$VL_LAB/run}
[ -f "$SAVE/Mods/Levy.tmod" ] || { echo "build Levy into $SAVE first"; exit 1; }
rm -rf "$RUN"; mkdir -p "$RUN/out"; cp -f "${AL_WORLD:-/home/user/lab/shipworld/world/ShipWorld.wld}" "$RUN/ShipWorld.wld"
write_enabled "$SAVE/Mods" Levy; use_dotnet8; rm -rf "$INSTALL/tModLoader-Logs"
ADMIN=vl-admin-$(date +%s%N | sha256sum | cut -c1-24)
FIFO=$RUN/stdin.fifo; rm -f "$FIFO"; mkfifo "$FIFO"; ( exec sleep 7200 > "$FIFO" ) & HOLD=$!
export LEVY_AGENTMODE=1 LEVY_AGENT_PORT=$VL_LINK LEVY_AGENT_ADMIN_TOKEN=$ADMIN LEVY_AGENT_DIR=$RUN/out LEVY_AGENT_RECORD=1 LEVY_AGENT_PAUSE_ON=hp_low LEVY_AGENT_PAUSE_TIMEOUT=20 LEVY_AGENT_REPORT_MIN=1 LEVY_AGENT_MAP_MIN=${VL_MAP_MIN:-2}
( cd "$INSTALL" && exec dotnet tModLoader.dll -server -nosteam -tmlsavedirectory "$SAVE" -port "$VL_PORT" -maxplayers 1 -world "$RUN/ShipWorld.wld" < "$FIFO" > "$RUN/server.console" 2>&1 ) & SRV=$!
echo "server pid $SRV (ports $VL_PORT / $VL_LINK)"
for i in $(seq 1 240); do grep -q "Listening on port\|Server started" "$RUN/server.console" 2>/dev/null && break; kill -0 $SRV 2>/dev/null || { echo "server died at boot"; tail -20 "$RUN/server.console"; kill $HOLD; exit 2; }; sleep 2; done
sleep 4
python3 -I "$HERE/viewlab_drive.py" --url "http://127.0.0.1:$VL_LINK" --admin "$ADMIN" --out "$RUN" --fifo "$FIFO" --minutes "$MIN" 2>&1 | tee "$RUN/drive.out"
echo save > "$FIFO" & sleep 3; echo exit > "$FIFO" &
for i in $(seq 1 30); do kill -0 $SRV 2>/dev/null || break; sleep 1; done
kill -0 $SRV 2>/dev/null && { echo "server still up: stopping pid $SRV"; kill $SRV; sleep 3; kill -0 $SRV 2>/dev/null && kill -9 $SRV; }
kill $HOLD 2>/dev/null; cp -f "$INSTALL/tModLoader-Logs/server.log" "$RUN/server.log" 2>/dev/null
ls -la "$RUN"/out/run-*/ | head -20
