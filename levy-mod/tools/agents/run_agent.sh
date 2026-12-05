#!/usr/bin/env bash
# Start one Claude Code agent session that controls one Levy body, with the game tools and NOTHING else (no shell, no files, no other MCP servers).
#   run_agent.sh TOKENS_JSON AGENT_ID [prompt...]
#     TOKENS_JSON  the run's tokens.json (written by the server into its run folder); only this script reads it, never the agent
#     AGENT_ID     which agent (a1, a2, ...)
#   WIKI=1       also give the session WebFetch/WebSearch (the "wiki allowed" variant of a run)
#   MODEL=...    model for the session (default: the CLI's)
#   HEADLESS=1   run with -p (print mode) on the prompt instead of an interactive session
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
cd "$HOME_DIR"
if [ "${HEADLESS:-0}" = 1 ]; then exec claude "${ARGS[@]}" -p "$PROMPT"; else exec claude "${ARGS[@]}" "$PROMPT"; fi
