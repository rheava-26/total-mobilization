#!/usr/bin/env bash
# The [ParityWorld] lab: the world seeing agent bodies as players (Common/Agents/Parity), on a fresh copy of the ShipWorld, one tML server.
#   parityworldlab.sh van|cal|off      van = vanilla + Levy, agent mode on; cal = Calamity + Levy, agent mode on; off = vanilla + Levy, agent mode off (normal levies only, counters must stay zero)
# Needs a built Levy.tmod in the install's save dir (build_mod.sh [-t 10] -i INSTALL -s SAVE Levy).
# Overrides: PW_TML08/PW_SAVE08 (default /home/user/pw/tml08, save08), PW_TML10/PW_SAVE10, PW_RUN (default /home/user/pw/run), PW_PORT (default 9250), PW_TIMEOUT (s, default 900).
set -u
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
MODE=${1:-van}; RUN=${PW_RUN:-/home/user/pw/run}-$MODE; PORT=${PW_PORT:-9250}
case $MODE in
  van|off) INS=${PW_TML08:-/home/user/pw/tml08}; SAVE=${PW_SAVE08:-/home/user/pw/save08}; MODS=Levy; ENVS="LEVY_PARITYWORLD_LAB=$([ $MODE = off ] && echo off || echo 1)"; [ $MODE = van ] && ENVS="$ENVS LEVY_AGENTMODE=1 LEVY_AGENT_PAUSE_ON=none";;
  cal) INS=${PW_TML10:-/home/user/pw/tml10}; SAVE=${PW_SAVE10:-/home/user/pw/save10}; MODS=CalamityModMusic,CalamityMod,Levy; ENVS="LEVY_PARITYWORLD_LAB=1 LEVY_AGENTMODE=1 LEVY_AGENT_PAUSE_ON=none";;
  *) echo "usage: $0 van|cal|off"; exit 64;;
esac
[ -f "$LAB/world/ShipWorld.wld" ] || { echo "no ShipWorld at $LAB/world"; exit 1; }
mkdir -p "$RUN"; rm -f "$RUN"/ShipWorld.*
copy_fresh "$LAB/world/ShipWorld.wld" "$RUN/ShipWorld.wld"
"$SHIP_DIR/tmlboot.sh" -i "$INS" -s "$SAVE" -m "$MODS" -w "$RUN/ShipWorld.wld" -p "$PORT" -e "$ENVS LEVY_AGENT_PORT=$((PORT+5)) ${EXTRA_ENV:-}" -x '\[ParityWorld\] self-check pass=' -q 3 -t "${PW_TIMEOUT:-900}"
LOG="$INS/tModLoader-Logs/server.log"
grep -F "[ParityWorld]" "$LOG" | sed -E 's/^\[[^]]*\] \[[^]]*\] //' | cut -c1-600
echo "exceptions: $(grep -c -E -i "$EXC_RE" "$LOG")"
cp -f "$LOG" "/home/user/pw/logs/server-$MODE.log"
