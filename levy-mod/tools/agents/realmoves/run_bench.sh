#!/usr/bin/env bash
# run_bench.sh LABEL [LEVYMOD_DIR] [RUNS] : replays the real-move cases of each run on that run's end-of-segment world, one lab boot per world (always built first, -b).
#   LABEL        name of the result set (results in $AL_LAB/results/LABEL/<run>.jsonl)
#   LEVYMOD_DIR  the levy-mod tree to build and run (default: this checkout's; an older build: export_build.sh COMMIT DIR, then DIR/levy-mod)
#   RUNS         default "seg1 seg2 seg3 squad"
# Env: AL_LAB (default /home/user/realmoves-lab), AL_TML_PORT / AL_PORT, RM_ROOT (the runs, default /home/user/long), RM_CAPS_<run> (--rm-cap per run), RM_EXTRA (more client args).
set -u
LABEL=${1:?label}; HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LM=${2:-$(cd "$HERE/../../.." && pwd)}; RUNS=${3:-"seg1 seg2 seg3 squad"}
export AL_LAB=${AL_LAB:-/home/user/realmoves-lab} AL_TML_PORT=${AL_TML_PORT:-9600} AL_PORT=${AL_PORT:-9601} AL_TIMEOUT=${AL_TIMEOUT:-12000}
RM_ROOT=${RM_ROOT:-/home/user/long}
# the sample per run: every case, except the long scripts (explore, mine_until, return_home) and squad's many digs, which are picked evenly
declare -A CAPS=( [seg1]="script:explore=3,script:mine_until=2,script:return_home=3" [seg2]="script:explore=3,script:mine_until=2,script:return_home=3"
                  [seg3]="script:explore=3,script:return_home=3" [squad]="script:explore=5,script:mine_until=3,script:return_home=4,dig_to=50" )
OUT=$AL_LAB/results/$LABEL; mkdir -p "$OUT"
for r in $RUNS; do
  W=$AL_LAB/worlds/$r; mkdir -p "$W"
  [ -f "$W/AdaCmp.wld" ] || cp "$RM_ROOT/$r/world/AdaCmp.wld" "$RM_ROOT/$r/world/AdaCmp.twld" "$W/"
  cap_var=RM_CAPS_$r; caps=${!cap_var:-${CAPS[$r]:-}}
  echo "[$(date -Is)] $LABEL $r: world $W, caps '$caps'"
  AL_ONLY_REALMOVE=1 AL_WORLD=$W/AdaCmp.wld AL_MOVE_ARGS="--rm-run $r ${caps:+--rm-cap $caps} ${RM_EXTRA:-}" \
    bash "$LM/tools/agents/agentlink_lab.sh" -b -t 08 > "$OUT/$r.lab.out" 2>&1
  cp -f "$AL_LAB/run08/realmove_results.jsonl" "$OUT/$r.jsonl" 2>/dev/null || echo "no results for $r"
  grep -E "self-check|exceptions:|boot rc" "$OUT/$r.lab.out" | tail -3
done
echo "[$(date -Is)] $LABEL done"; touch "$OUT/DONE"
