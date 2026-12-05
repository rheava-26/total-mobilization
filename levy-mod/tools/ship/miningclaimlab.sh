#!/usr/bin/env bash
# The [MiningClaim] lab: real worker levies (agent mode OFF) on a Work order in rock slabs of a fresh ShipWorld copy.
#   miningclaimlab.sh [vanilla|cal]   (needs a built Levy.tmod: vanilla $SAVE08/Mods/Levy.tmod, cal $SAVE10/Mods/Levy.tmod)
# Overrides: MCLAB_SAVE10 (the save dir holding the Calamity-toolchain Levy.tmod, default $SAVE10 of env.sh), MCLAB_DIR (private root, default /home/user/lab/miningclaim), MCLAB_PORT (default 9230), MCLAB_TIMEOUT (s, default 1500), EXTRA_ENV.
set -u
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
MODE=${1:-vanilla}
SAVE10=${MCLAB_SAVE10:-$SAVE10}   # env.sh sets SAVE10 outright (the shared dir); a builder with a private one names it here
L=${MCLAB_DIR:-/home/user/lab/miningclaim}-$MODE
mkdir -p "$L/run/save/Mods"
if [ "$MODE" = cal ]; then
  INST=$TML10; SAVE=$SAVE10; MODS="CalamityModMusic,CalamityMod,Levy"
else
  INST=$TML08; SAVE=$SAVE08; MODS="Levy"
fi
ensure_install "$INST" "$L/tml" || exit 1
[ -f "$LAB/world/ShipWorld.wld" ] || { echo "no ShipWorld at $LAB/world (run shipworld.sh once)"; exit 1; }
for f in "$SAVE"/Mods/*; do copy_fresh "$f" "$L/run/save/Mods/$(basename "$f")"; done
rm -f "$L/run/ShipWorld.twld" "$L/run/ShipWorld.wld.bak" "$L/run/ShipWorld.twld.bak" "$L/run/ShipWorld.wld.bak2"
copy_fresh "$LAB/world/ShipWorld.wld" "$L/run/ShipWorld.wld"
"$SHIP_DIR/tmlboot.sh" -i "$L/tml" -s "$L/run/save" -m "$MODS" -w "$L/run/ShipWorld.wld" -p "${MCLAB_PORT:-9230}" \
  -e "LEVY_MININGCLAIM_LAB=1 ${EXTRA_ENV:-}" -x '\[MiningClaim\] self-check pass=' -q 3 -t "${MCLAB_TIMEOUT:-1500}"
LOG="$L/tml/tModLoader-Logs/server.log"
grep -F "[MiningClaim]" "$LOG" | sed -E 's/^\[[^]]*\] \[[^]]*\] //' | cut -c1-900
echo "exceptions: $(grep -c -E -i "$EXC_RE" "$LOG")"
grep -F "[Work]" "$LOG" | head -5
