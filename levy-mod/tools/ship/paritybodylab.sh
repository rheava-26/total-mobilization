#!/usr/bin/env bash
# The [ParityBody] lab: the body half of the parity layer (potions, lava, slots, boss HP, mana, Calamity systems, perf) on a fresh copy of the ShipWorld, one tML server.
#   paritybodylab.sh [vanilla|cal|perfoff]     vanilla: tML 2026.08 + Levy; cal: tML 2026.10 + Calamity + Levy; perfoff: vanilla with agent mode OFF (perf only)
# needs the built Levy.tmod in $SAVE08/Mods (vanilla, perfoff) or $SAVE10/Mods (cal): build_mod.sh Levy / build_mod.sh -t 10 Levy.
# Overrides: PARITYLAB_DIR (private root, default /home/user/lab/paritybody), PARITYLAB_PORT (default 9266), PARITYLAB_TIMEOUT (s, default 900), EXTRA_ENV.
set -u
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
CFG=${1:-vanilla}
L=${PARITYLAB_DIR:-/home/user/lab/paritybody}/$CFG; PORT=${PARITYLAB_PORT:-9266}
mkdir -p "$L/run/save/Mods"
case "$CFG" in
  cal) INST=$TML10; FROM=${PARITYLAB_FROM10:-$SAVE10/Mods}; MODS=CalamityModMusic,CalamityMod,Levy; LAB_ENV="LEVY_PARITYBODY_LAB=1 LEVY_AGENTMODE=1 LEVY_AGENT_PAUSE_ON=none LEVY_AGENT_PORT=$((PORT+1))";;
  perfoff) INST=$TML08; FROM=$SAVE08/Mods; MODS=Levy; LAB_ENV="LEVY_PARITYBODY_LAB=perfoff LEVY_AGENT_PORT=$((PORT+1))";;
  *) INST=$TML08; FROM=$SAVE08/Mods; MODS=Levy; LAB_ENV="LEVY_PARITYBODY_LAB=1 LEVY_AGENTMODE=1 LEVY_AGENT_PAUSE_ON=none LEVY_AGENT_PORT=$((PORT+1))";;
esac
ensure_install "$INST" "$L/tml" || exit 1
[ -f "$LAB/world/ShipWorld.wld" ] || { echo "no ShipWorld at $LAB/world"; exit 1; }
IFS=, read -r -a ML <<< "$MODS"
for m in "${ML[@]}"; do copy_fresh "$FROM/$m.tmod" "$L/run/save/Mods/$m.tmod"; done
rm -f "$L/run/ShipWorld.twld" "$L/run/ShipWorld.wld.bak" "$L/run/ShipWorld.twld.bak" "$L/run/ShipWorld.wld.bak2"
copy_fresh "$LAB/world/ShipWorld.wld" "$L/run/ShipWorld.wld"
"$SHIP_DIR/tmlboot.sh" -i "$L/tml" -s "$L/run/save" -m "$MODS" -w "$L/run/ShipWorld.wld" -p "$PORT" \
  -e "$LAB_ENV ${EXTRA_ENV:-}" -x '\[ParityBody\] self-check pass=' -q 3 -t "${PARITYLAB_TIMEOUT:-900}"
LOG="$L/tml/tModLoader-Logs/server.log"
mkdir -p /home/user/pb/logs; cp -f "$LOG" "/home/user/pb/logs/paritybody_$CFG.log" 2>/dev/null
grep -F "[ParityBody]" "$LOG" | sed -E 's/^\[[^]]*\] \[[^]]*\] //' | cut -c1-900
echo "exceptions: $(grep -c -E -i "$EXC_RE" "$LOG")"
