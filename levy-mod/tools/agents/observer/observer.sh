#!/usr/bin/env bash
# The observer ("boss") of an agent run: every PERIOD_S (1200) it posts the check-in question to the squad through the admin say channel ("High Command"),
# waits ANSWER_S (300), builds a read-only bundle of what is new in the run recorder (observer_bundle.py), and has a headless claude session (MODEL, default
# claude-opus-5-5, tools: Read only, no MCP, no game tools, no body) write one log entry, appended to LOG. It never gives orders and never touches the world.
#   observer.sh RUN_OUT_DIR ADMIN_TOKEN_FILE LINK_URL LOG [END_EPOCH]
set -u
OUT=$1; TOKF=$2; URL=$3; LOG=$4; END=${5:-$(( $(date +%s) + 86400 ))}
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PERIOD_S=${PERIOD_S:-1200}; ANSWER_S=${ANSWER_S:-300}; MODEL=${MODEL:-claude-opus-5-5}
Q="Check-in: what is the one problem holding you back most right now?"
WD=$(mktemp -d "${TMPDIR:-/tmp}/levy-observer.XXXXXX"); STATE=$WD/state.json; N=0
[ -n "${SEED_STATE:-}" ] && cp -f "$SEED_STATE" "$STATE"   # resume after a restart: start from these offsets
olog() { echo "[observer $(date -u +%H:%M:%S)] $*" >> "$WD/observer.log"; }
echo "observer workdir $WD" >&2
while [ "$(date +%s)" -lt "$END" ]; do
  T0=$(date +%s); N=$((N + 1))
  QT=$(curl -s -m 5 "$URL/health" | python3 -I -c 'import json,sys; print(json.load(sys.stdin).get("ticks", -1))' 2>/dev/null || echo -1)
  R=$(curl -s -m 30 -X POST -H "Authorization: Bearer $(cat "$TOKF")" -H 'Content-Type: application/json' -d "{\"text\": \"$Q\"}" "$URL/admin/say")
  olog "cycle $N: question posted at tick $QT: $R"
  sleep "$ANSWER_S"
  B=$WD/bundle-$N.md
  python3 -I "$HERE/observer_bundle.py" --out-dir "$OUT" --state "$STATE" --question-tick "$QT" > "$B" 2>> "$WD/observer.log"
  olog "cycle $N: bundle $(wc -c < "$B") bytes"
  ( cd "$WD" && timeout 600 claude -p "Write the log entry for the bundle in the file $B. $(cat "$HERE/prompt.md")" --model "$MODEL" --tools "Read" --allowedTools "Read" \
      --strict-mcp-config --setting-sources "" --output-format json > "$WD/entry-$N.json" 2>> "$WD/observer.log" )
  E=$(python3 -I -c 'import json,sys; d=json.load(open(sys.argv[1])); print(d.get("result") or ""); print("<!-- cost %s, model session %s -->" % (d.get("total_cost_usd"), d.get("session_id")), file=sys.stderr)' "$WD/entry-$N.json" 2>> "$WD/observer.log")
  [ -n "$E" ] || E="### $(date -u +%H:%M) UTC: the observer session gave no entry this cycle (see observer.log)"
  printf '\n%s\n' "$E" >> "$LOG"; olog "cycle $N: entry appended ($(echo "$E" | wc -w) words)"
  S=$(( PERIOD_S - ( $(date +%s) - T0 ) )); [ "$S" -gt 0 ] && sleep "$S"
done
olog "end of run"
