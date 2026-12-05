#!/usr/bin/env bash
# Start one Claude Code agent session that controls one Levy body, with the game tools and NOTHING else (no shell, no files, no other MCP servers).
#   run_agent.sh TOKENS_JSON AGENT_ID [prompt...]
#     TOKENS_JSON  the run's tokens.json (written by the server into its run folder); only this script reads it, never the agent
#     AGENT_ID     which agent (a1, a2, ...)
#   WIKI=1       also give the session WebFetch/WebSearch (the "wiki allowed" variant of a run)
#   MODEL=...    model for the session (default: the CLI's)
#   HEADLESS=1   run with -p (print mode) on the prompt instead of an interactive session
#   SUPERVISE=1  when the session exits before the wall limit, relaunch it with "You are continuing as <name>; your body and notes persist: start with status and your notes".
#                Every launch and relaunch is logged to $HOME_DIR/supervisor.log (and stderr).
#     WALL_S=3600       total wall seconds for the run, all sessions together (also ends a single unsupervised session when set)
#     MAX_RELAUNCH=5    relaunch cap;   RELAUNCH_WAIT=5  seconds between an exit and the relaunch
#   The default prompt (no prompt given) adds one sentence about WebFetch/WebSearch on terraria.wiki.gg and calamitymod.wiki.gg when WIKI=1.
#   Server side: LEVY_AGENT_PAUSE_UNATTENDED=1 stops the world from self-stepping while no agent call is running or has run in the last
#   LEVY_AGENT_UNATTENDED_SEC (20) seconds, so a dead or relaunching session does not play on.
# The session starts in an empty private folder, so no project instructions or files are in reach.
set -eu
TOK=${1:?tokens.json}; ID=${2:?agent id}; shift 2
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
read -r URL TOKEN NAME < <(python3 -I - "$TOK" "$ID" <<'EOF'
import json, sys
d = json.load(open(sys.argv[1])); a = next(x for x in d["agents"] if x["id"] == sys.argv[2])
print(d["url"], a["token"], a["name"].replace(" ", "_"))
EOF
)
HOME_DIR=$(mktemp -d "${TMPDIR:-/tmp}/levy-agent-$ID.XXXXXX")
cat > "$HOME_DIR/mcp.json" <<EOF
{"mcpServers": {"levy": {"command": "python3", "args": ["-I", "$HERE/levy_agent_mcp.py"], "env": {"LEVY_AGENT_URL": "$URL", "LEVY_AGENT_TOKEN": "$TOKEN"}}}}
EOF
# --tools picks which built-in tools exist; --allowedTools is what runs without a permission prompt (headless -p has nobody to ask, so a tool that is not allowed never runs)
TOOLS=""; ALLOWED="mcp__levy"
if [ "${WIKI:-0}" = 1 ]; then TOOLS="WebFetch,WebSearch"; ALLOWED="mcp__levy,WebFetch,WebSearch"; fi
# the client's MCP tool-call timeout (MCP_TOOL_TIMEOUT, ms; Claude Code's documented env var); the game caps a wait_for_event at 45 s, so 60 s would do, this leaves margin
export MCP_TOOL_TIMEOUT="${MCP_TOOL_TIMEOUT:-120000}"
ARGS=(--strict-mcp-config --mcp-config "$HOME_DIR/mcp.json" --tools "$TOOLS" --allowedTools "$ALLOWED" --setting-sources "")
[ -n "${MODEL:-}" ] && ARGS+=(--model "$MODEL")
PROMPT="${*:-You are $NAME, a soldier in a Terraria world (Calamity mod). Your only way to act is the levy tools: start with status, then decide. Keep notes with the notes tool.}"
if [ $# -eq 0 ] && [ "${WIKI:-0}" = 1 ]; then PROMPT="$PROMPT You can use WebFetch and WebSearch on terraria.wiki.gg and calamitymod.wiki.gg to look things up."; fi
cd "$HOME_DIR"
run_once() { # run_once PROMPT [SECONDS_LIMIT]
  local p="$1" lim="${2:-}" cmd=(claude "${ARGS[@]}")
  if [ "${HEADLESS:-0}" = 1 ]; then cmd+=(-p "$p"); else cmd+=("$p"); fi
  # headless: timeout takes the whole process group down at the limit; interactive needs --foreground to keep the terminal
  if [ -n "$lim" ]; then if [ "${HEADLESS:-0}" = 1 ]; then timeout -k 20 "$lim" "${cmd[@]}"; else timeout --foreground -k 20 "$lim" "${cmd[@]}"; fi; else "${cmd[@]}"; fi
}
if [ "${SUPERVISE:-0}" != 1 ]; then
  # one session; WALL_S (optional) ends it after that many seconds
  if [ -n "${WALL_S:-}" ]; then run_once "$PROMPT" "$WALL_S"; exit $?; fi
  if [ "${HEADLESS:-0}" = 1 ]; then exec claude "${ARGS[@]}" -p "$PROMPT"; else exec claude "${ARGS[@]}" "$PROMPT"; fi
fi
# SUPERVISE=1: when the session exits before the wall limit (it crashed, ran out of turns or context, or gave up), a new one starts and picks up from the body and its notes.
WALL_S=${WALL_S:-3600}; MAX_RELAUNCH=${MAX_RELAUNCH:-5}; RELAUNCH_WAIT=${RELAUNCH_WAIT:-5}
SLOG="$HOME_DIR/supervisor.log"; T0=$(date +%s); N=0
slog() { echo "[supervisor $(date +%H:%M:%S) +$(( $(date +%s) - T0 ))s] $*" | tee -a "$SLOG" >&2; }
CONT="You are continuing as $NAME; your body and notes persist: start with status and your notes"
CUR="$PROMPT"
while :; do
  LEFT=$(( WALL_S - ( $(date +%s) - T0 ) ))
  if [ "$LEFT" -le 5 ]; then slog "wall limit ${WALL_S}s reached: stopping"; break; fi
  slog "session $((N + 1)) starts (${LEFT}s of wall time left)"
  set +e; run_once "$CUR" "$LEFT"; RC=$?; set -e
  LEFT=$(( WALL_S - ( $(date +%s) - T0 ) ))
  if [ "$RC" = 124 ] || [ "$RC" = 137 ] || [ "$LEFT" -le 5 ]; then slog "session $((N + 1)) ended at the wall limit (rc=$RC)"; break; fi
  slog "session $((N + 1)) exited early (rc=$RC) with ${LEFT}s left"
  if [ "$N" -ge "$MAX_RELAUNCH" ]; then slog "relaunch cap ($MAX_RELAUNCH) reached: stopping"; break; fi
  N=$((N + 1)); slog "relaunch $N of $MAX_RELAUNCH in ${RELAUNCH_WAIT}s with the continuation prompt"
  sleep "$RELAUNCH_WAIT"; CUR="$CONT"
done
slog "done: $((N + 1)) session(s), $(( $(date +%s) - T0 ))s wall (log $SLOG)"
