#!/usr/bin/env bash
# The [AgentBody] lab: agent bodies doing a player's jobs on a fresh copy of the ShipWorld (vanilla + Levy only, one tML server).
#   agentbodylab.sh            (needs a built Levy.tmod: AGENTLAB_TMOD, default $SAVE08/Mods/Levy.tmod)
# Overrides: AGENTLAB_DIR (private root, default /home/user/lab/agentbody), AGENTLAB_PORT (default 9221), AGENTLAB_TIMEOUT (s, default 600), EXTRA_ENV.
# The world's mod data (.twld) is deleted before each run: a stale one carries the last run's soldiers into the next.
set -u
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
L=${AGENTLAB_DIR:-/home/user/lab/agentbody}; TMOD=${AGENTLAB_TMOD:-$SAVE08/Mods/Levy.tmod}
mkdir -p "$L/run/save/Mods"
ensure_install "$TML08" "$L/tml" || exit 1
[ -f "$LAB/world/ShipWorld.wld" ] || { echo "no ShipWorld at $LAB/world (run shipworld.sh once)"; exit 1; }
copy_fresh "$TMOD" "$L/run/save/Mods/Levy.tmod"
rm -f "$L/run/ShipWorld.twld" "$L/run/ShipWorld.wld.bak" "$L/run/ShipWorld.twld.bak" "$L/run/ShipWorld.wld.bak2"
copy_fresh "$LAB/world/ShipWorld.wld" "$L/run/ShipWorld.wld"
"$SHIP_DIR/tmlboot.sh" -i "$L/tml" -s "$L/run/save" -m "Levy" -w "$L/run/ShipWorld.wld" -p "${AGENTLAB_PORT:-9221}" \
  -e "LEVY_AGENTBODY_LAB=1 LEVY_AGENTMODE=1 LEVY_AGENT_PAUSE_ON=none ${EXTRA_ENV:-}" -x '\[AgentBody\] self-check pass=' -q 3 -t "${AGENTLAB_TIMEOUT:-600}"
LOG="$L/tml/tModLoader-Logs/server.log"
grep -F "[AgentBody]" "$LOG" | sed -E 's/^\[[^]]*\] \[[^]]*\] //' | cut -c1-700
echo "exceptions: $(grep -c -E -i "$EXC_RE" "$LOG")"
