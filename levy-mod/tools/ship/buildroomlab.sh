#!/usr/bin/env bash
# The [BuildRoom] lab: build_room from scratch on flat ground and on slopes, ending in valid housing with the body outside (ShipWorld copy, vanilla + Levy only, one tML server).
#   buildroomlab.sh            (needs a built Levy.tmod: BRLAB_TMOD, default $SAVE08/Mods/Levy.tmod)
# Overrides: BRLAB_DIR (private root, default /home/user/lab/buildroom), BRLAB_PORT (default 9271), BRLAB_TIMEOUT (s, default 900), EXTRA_ENV.
set -u
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
L=${BRLAB_DIR:-/home/user/lab/buildroom}; TMOD=${BRLAB_TMOD:-$SAVE08/Mods/Levy.tmod}
mkdir -p "$L/run/save/Mods"
ensure_install "$TML08" "$L/tml" || exit 1
[ -f "$LAB/world/ShipWorld.wld" ] || { echo "no ShipWorld at $LAB/world (run shipworld.sh once)"; exit 1; }
copy_fresh "$TMOD" "$L/run/save/Mods/Levy.tmod"
rm -f "$L/run/ShipWorld.twld" "$L/run/ShipWorld.wld.bak" "$L/run/ShipWorld.twld.bak" "$L/run/ShipWorld.wld.bak2"
copy_fresh "$LAB/world/ShipWorld.wld" "$L/run/ShipWorld.wld"
"$SHIP_DIR/tmlboot.sh" -i "$L/tml" -s "$L/run/save" -m "Levy" -w "$L/run/ShipWorld.wld" -p "${BRLAB_PORT:-9271}" \
  -e "LEVY_BUILDROOM_LAB=1 LEVY_AGENTMODE=1 LEVY_AGENT_PAUSE_ON=none ${EXTRA_ENV:-}" -x '\[BuildRoom\] self-check pass=' -q 3 -t "${BRLAB_TIMEOUT:-900}"
LOG="$L/tml/tModLoader-Logs/server.log"
grep -F "[BuildRoom]" "$LOG" | sed -E 's/^\[[^]]*\] \[[^]]*\] //' | cut -c1-900
echo "exceptions: $(grep -c -E -i "$EXC_RE" "$LOG")"
