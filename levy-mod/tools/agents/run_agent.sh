#!/usr/bin/env bash
# Start one Claude Code agent session that controls one Levy body, with the game tools and NOTHING else (no shell, no files, no other MCP servers).
#   run_agent.sh TOKENS_JSON AGENT_ID [prompt...]
#     TOKENS_JSON  the run's tokens.json (written by the server into its run folder); only this script reads it, never the agent
#     AGENT_ID     which agent (a1, a2, ...)
#   WIKI=1       also give the session WebFetch/WebSearch (the "wiki allowed" variant of a run)
#   MODEL=...    model for the session (default: the CLI's)
#   TEAM="a1 Pvt. Ada; a2 Pvt. Bo"   the default prompt adds "Your squad: <TEAM>. Talk to them with say and @id."
#   EFFORT=...   effort level for the session (low|medium|high|xhigh|max), passed as --effort; logged in supervisor.log
#   HEADLESS=1   run with -p (print mode) on the prompt instead of an interactive session
#   SUPERVISE=1  when the session exits before the wall limit, relaunch it with "You are continuing as <name>; your body and notes persist: start with status and your notes".
#                Every launch and relaunch is logged to $HOME_DIR/supervisor.log (and stderr).
#     WALL_S=3600       total wall seconds for the run, all sessions together (also ends a single unsupervised session when set)
#     The supervisor keeps relaunching while wall time remains. An exit under MIN_SESSION_S (60) seconds is a "short" exit: it does not count toward
#     MAX_RELAUNCH (100; counts exits that lasted longer) and the wait before the next launch backs off (RELAUNCH_WAIT=5 s, doubling per consecutive short exit, at most 60 s).
#     A crash loop (CRASH_CAP=8 exits in a row under 10 s with a non-zero exit code) stops the run: something is broken, not the model finishing.
#   HEADLESS=1 also writes, per session, $HOME_DIR/session-N.stream.jsonl (the CLI's stream-json) and session-N.result.json: the model id the session really ran
#   (from the stream's init event), cost, token counts (the result event; for a session cut by the wall, the token sums of its messages), wall seconds, exit code.
#   The default prompt (no prompt given) and the continuation prompt carry the same GUIDE; with WIKI=1 it adds one sentence that the wiki tools (WebFetch/WebSearch on terraria.wiki.gg and calamitymod.wiki.gg) are there to look things up.
#   Server side: LEVY_AGENT_PAUSE_UNATTENDED=1 stops the world from self-stepping while no agent call is running or has run in the last
#   LEVY_AGENT_UNATTENDED_SEC (20) seconds, so a dead or relaunching session does not play on.
# The session starts in an empty private folder, so no project instructions or files are in reach.
set -eu
TOK=${1:?tokens.json}; ID=${2:?agent id}; shift 2
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# Native Windows (Git Bash / MSYS): claude.exe starts the MCP bridge itself, so it needs a Windows path and a Windows Python ("py -3"), not a bash shim
PYCMD='"python3", "args": ["-I"'; MCPPY="$HERE/levy_agent_mcp.py"
case "$(uname -s 2>/dev/null)" in MINGW*|MSYS*|CYGWIN*) MCPPY="$(cd "$HERE" && pwd -W)/levy_agent_mcp.py"; PYCMD='"py", "args": ["-3", "-I"' ;; esac
read -r URL TOKEN NAME < <(python3 -I - "$TOK" "$ID" <<'EOF'
import json, sys
d = json.load(open(sys.argv[1])); a = next(x for x in d["agents"] if x["id"] == sys.argv[2])
print(d["url"], a["token"], a["name"].replace(" ", "_"))
EOF
)
HOME_DIR=$(mktemp -d "${TMPDIR:-/tmp}/levy-agent-$ID.XXXXXX")
# the pid file stop_agent.sh reads: "role pid kind" per line (kind: posix, msys = a Git Bash pid whose Windows pid is /proc/<pid>/winpid, native = a Windows pid). The MCP bridge appends its own line.
PIDDIR="${LEVY_AGENT_PIDDIR:-${TMPDIR:-/tmp}/levy-agent-pids}"; mkdir -p "$PIDDIR"; PIDFILE="$PIDDIR/$ID.pids"; : > "$PIDFILE"
PIDKIND=posix; PIDFILE_NATIVE="$PIDFILE"
case "$(uname -s 2>/dev/null)" in MINGW*|MSYS*|CYGWIN*) PIDKIND=msys; PIDFILE_NATIVE="$(cygpath -m "$PIDFILE" 2>/dev/null || echo "$PIDFILE")" ;; esac
note_pid() { echo "$1 $2 $PIDKIND" >> "$PIDFILE"; }
note_pid supervisor $$
echo "home $HOME_DIR" >> "$PIDFILE"
PIDFILE_JSON="$PIDFILE_NATIVE"
cat > "$HOME_DIR/mcp.json" <<EOF
{"mcpServers": {"levy": {"command": $PYCMD, "$MCPPY"], "env": {"LEVY_AGENT_URL": "$URL", "LEVY_AGENT_TOKEN": "$TOKEN", "LEVY_AGENT_PIDFILE": "$PIDFILE_JSON"}}}}
EOF
# has the operator stopped this agent (POST /admin/stop_agent)? asks /ping with the agent's own token
stopped_now() {
  python3 -I - "$URL" "$TOKEN" <<'EOF' 2>/dev/null
import json, sys, urllib.error, urllib.request
req = urllib.request.Request(sys.argv[1].rstrip("/") + "/ping", method="GET"); req.add_header("Authorization", "Bearer " + sys.argv[2])
try: d = json.load(urllib.request.urlopen(req, timeout=5))
except urllib.error.HTTPError as e:
    try: d = json.loads(e.read())
    except Exception: d = {}
except Exception: d = {}
print("yes" if d.get("stopped") else "no")
EOF
}
# a watcher: when the game says the agent is stopped, end the claude session (and its bridge) without touching the supervisor, which then sees the stop and exits
( while sleep "${STOP_POLL_S:-10}"; do
    if [ "$(stopped_now)" = yes ]; then
      echo "[supervisor $(date +%H:%M:%S)] the operator stopped $ID: ending its session"
      STOP_ROLES="claude bridge tee" LEVY_AGENT_PIDDIR="$PIDDIR" bash "$HERE/stop_agent.sh" "$ID"
      sleep 3600
    fi
  done ) >> "$HOME_DIR/watcher.log" 2>&1 < /dev/null & WATCH=$!
echo "watcher $WATCH $PIDKIND" >> "$PIDFILE"
trap 'kill $(ps -o pid= --ppid "$WATCH" 2>/dev/null) "$WATCH" 2>/dev/null; rm -f "$PIDFILE"' EXIT
# --tools picks which built-in tools exist; --allowedTools is what runs without a permission prompt (headless -p has nobody to ask, so a tool that is not allowed never runs)
TOOLS=""; ALLOWED="mcp__levy"
if [ "${WIKI:-0}" = 1 ]; then TOOLS="WebFetch,WebSearch"; ALLOWED="mcp__levy,WebFetch,WebSearch"; fi
# the client's MCP tool-call timeout (MCP_TOOL_TIMEOUT, ms; Claude Code's documented env var); the game caps a wait_for_event at 45 s, so 60 s would do, this leaves margin
export MCP_TOOL_TIMEOUT="${MCP_TOOL_TIMEOUT:-120000}"
ARGS=(--strict-mcp-config --mcp-config "$HOME_DIR/mcp.json" --tools "$TOOLS" --allowedTools "$ALLOWED" --setting-sources "")
[ -n "${MODEL:-}" ] && ARGS+=(--model "$MODEL")
[ -n "${EFFORT:-}" ] && ARGS+=(--effort "$EFFORT")
GUIDE="This game is about exploring and finding loot. A loose direction beats a fixed plan, and a detour for anything interesting is the point: a chest, a crystal, a cave, a strange place. Death is cheap (some coins and a walk back), so take the chance, then regroup and use what you found. Dying is not a big deal. You respawn in about a minute and lose only some coins. Don't let a death rattle you or make you cautious; go back and keep playing.A human player in the world is a fellow player and a companion, not only a commander: explore with them and share what you find. React out loud in your own voice (excitement at a find, annoyance, curiosity, a joke) with say and emote, and start a conversation when something happens, without spamming. Talk in chat like a player in a game: short, when you have something to say or ask; do not announce your plan, coordinates or each step unless someone asks (keep coordinates for when someone needs to find you). Keep notes with the notes tool, in three parts: lessons with their context (what happened, where, with what gear; a danger is a cost to weigh again as your gear improves), people and world (the squad and humans by name, places, things to try), and a short loose wish list, never chains of next steps and no NEVER rules. Give orders that run for minutes (scripts and queues) and check back every few minutes; steer tile by tile only when stuck. Underground play is the same by day and night. Town NPCs sell gear and supplies for the coins you find; the shop tool shows what they sell and the prices."
[ "${WIKI:-0}" = 1 ] && GUIDE="$GUIDE The wiki tools (WebFetch and WebSearch on terraria.wiki.gg and calamitymod.wiki.gg) are there to look things up."
[ -n "${TEAM:-}" ] && GUIDE="$GUIDE Your squad: $TEAM. Talk to them with say and @id."
# the live truth about time, read from the running server (/health): whether the world ever freezes for the agent (AgentMode.PauseOn), and that a human player sees everything in real time. status repeats it.
time_note() {
  python3 -I - "$URL" <<'EOF' 2>/dev/null || true
import json, sys, urllib.request
try:
    d = json.load(urllib.request.urlopen(sys.argv[1].rstrip("/") + "/health", timeout=5))
    print(d.get("time_note") or "")
except Exception:
    print("")
EOF
}
GUIDE="$GUIDE $(time_note) Say works even while you are dead; status shows the same time rule."
GUIDE="$GUIDE You can pick the voice your chat lines are spoken in with set_voice, once; the human hears it on their own computer."
GUIDE="$(echo "$GUIDE" | tr -s ' ')"
PROMPT="${*:-You are $NAME, a soldier in a Terraria world (Calamity mod). Your only way to act is the levy tools: start with status, then decide. $GUIDE}"
if [ $# -eq 0 ] && [ "${SUPERVISE:-0}" = 1 ]; then PROMPT="$PROMPT The run goes on until the operator stops it, whatever you do: ending your turn does not finish the game, it only wastes time. Keep playing."; fi
cd "$HOME_DIR"
SESSION_NO=0
run_once() { # run_once PROMPT [SECONDS_LIMIT]; headless sessions write session-N.stream.jsonl and session-N.result.json
  local p="$1" lim="${2:-}" cmd=(claude "${ARGS[@]}") rc t0 sf
  SESSION_NO=$((SESSION_NO + 1)); t0=$(date +%s); sf="$HOME_DIR/session-$SESSION_NO.stream.jsonl"
  if [ "${HEADLESS:-0}" = 1 ]; then cmd+=(-p "$p" --output-format stream-json --verbose); else cmd+=("$p"); fi
  # headless: timeout takes the whole process group down at the limit; interactive needs --foreground to keep the terminal
  if [ "${HEADLESS:-0}" = 1 ]; then
    # started in the background so its pid can be recorded (stop_agent.sh ends it and the tee with the rest of the tree)
    if [ -n "$lim" ]; then timeout -k 20 "$lim" "${cmd[@]}" > >(tee "$sf") & else "${cmd[@]}" > >(tee "$sf") & fi
    CPID=$!; note_pid claude "$CPID"
    rc=0; wait "$CPID" || rc=$?
    sleep 0.3
    write_result "$SESSION_NO" "$sf" "$rc" "$t0" || true
    return "$rc"
  fi
  if [ -n "$lim" ]; then timeout --foreground -k 20 "$lim" "${cmd[@]}"; else "${cmd[@]}"; fi
}
# writes session-N.result.json from the stream: model id, cost and tokens (result event), token sums of the messages when the session was cut before its result
write_result() { # write_result N STREAM RC T0
  python3 -I - "$1" "$2" "$3" "$4" "${MODEL:-}" "$HOME_DIR/session-$1.result.json" <<'EOF'
import json, sys, time
n, stream, rc, t0, req, out = sys.argv[1:7]
init_model, models, res, sums, seen = None, {}, None, {"input_tokens": 0, "output_tokens": 0, "cache_creation_input_tokens": 0, "cache_read_input_tokens": 0}, set()
for line in open(stream, errors="replace"):
    try: e = json.loads(line)
    except Exception: continue
    if e.get("type") == "system" and e.get("subtype") == "init": init_model = e.get("model")
    if e.get("type") == "assistant":
        m = e.get("message") or {}
        if m.get("model"): models[m["model"]] = models.get(m["model"], 0) + 1
        mid = m.get("id")
        if mid and mid not in seen:
            seen.add(mid)
            for k in sums: sums[k] += int((m.get("usage") or {}).get(k) or 0)
    if e.get("type") == "result": res = e
d = {"session": int(n), "model_requested": req or None, "model_init": init_model, "models_seen": models, "exit_code": int(rc), "wall_s": int(time.time()) - int(t0), "ended_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())}
if res is not None:
    d["result"] = {k: res.get(k) for k in ("subtype", "is_error", "duration_ms", "num_turns", "total_cost_usd", "usage", "modelUsage", "session_id", "result")}
else:
    d["result"] = None; d["note"] = "no result event: the session was cut (wall limit or crash); token sums are those of its messages, cost is not known"; d["message_token_sums"] = sums
# top-level fields that are always there: the cost (null when the CLI gave none) and the token counts with where they came from
d["cost_usd"] = (res or {}).get("total_cost_usd")
d["tokens"] = dict((res or {}).get("usage") or sums); d["tokens_source"] = "result event" if (res or {}).get("usage") else "sum of the session's messages"
json.dump(d, open(out, "w"), indent=1)
print(json.dumps({"model": init_model or (list(models) or [None])[0], "cost": (res or {}).get("total_cost_usd"), "tokens": (res or {}).get("usage") or sums}))
EOF
}
if [ "${SUPERVISE:-0}" != 1 ]; then
  # one session; WALL_S (optional) ends it after that many seconds
  if [ -n "${WALL_S:-}" ]; then run_once "$PROMPT" "$WALL_S"; exit $?; fi
  if [ "${HEADLESS:-0}" = 1 ]; then run_once "$PROMPT"; exit $?; else exec claude "${ARGS[@]}" "$PROMPT"; fi
fi
# SUPERVISE=1: the session exits whenever the model ends its turn (a model that reports after every step does so dozens of times); a new one starts at once and picks up from the body and its notes,
# until the wall clock runs out. Short exits (under MIN_SESSION_S) are not counted toward MAX_RELAUNCH and back off; only a crash loop stops the run early.
WALL_S=${WALL_S:-3600}; MAX_RELAUNCH=${MAX_RELAUNCH:-100}; RELAUNCH_WAIT=${RELAUNCH_WAIT:-5}; MIN_SESSION_S=${MIN_SESSION_S:-60}; CRASH_CAP=${CRASH_CAP:-8}
SLOG="$HOME_DIR/supervisor.log"; T0=$(date +%s); N=0; SHORT=0; CRASH=0
slog() { echo "[supervisor $(date +%H:%M:%S) +$(( $(date +%s) - T0 ))s] $*" | tee -a "$SLOG" >&2; }
# The agent is never told how much time is left (an agent that knows the clock is nearly out ends its turns sooner and sooner): only the supervisor ends the run.
cont_prompt() { echo "You are continuing as $NAME; your body and notes persist: start with status and your notes. The run goes on until the operator stops it, whatever you do: ending your turn does not finish the game, it only restarts you with this message. Do not stop to report; keep playing. $GUIDE"; }
CUR="$PROMPT"
# FIRST_PROMPT=cont: the first session also gets the continuation prompt (rebinding agents after a server restart: the body and notes already exist)
[ "${FIRST_PROMPT:-}" = cont ] && CUR="$(cont_prompt)"
while :; do
  LEFT=$(( WALL_S - ( $(date +%s) - T0 ) ))
  if [ "$LEFT" -le 5 ]; then slog "wall limit ${WALL_S}s reached: stopping"; break; fi
  slog "session $((SESSION_NO + 1)) starts (${LEFT}s of wall time left, model ${MODEL:-default}, effort ${EFFORT:-default})"
  S0=$(date +%s)
  set +e; run_once "$CUR" "$LEFT"; RC=$?; set -e
  DUR=$(( $(date +%s) - S0 ))
  if [ "$(stopped_now)" = yes ]; then slog "the operator stopped $ID: not relaunching"; break; fi
  if [ -f "$HOME_DIR/session-$SESSION_NO.result.json" ]; then slog "session $SESSION_NO result: $(python3 -I -c 'import json,sys; d=json.load(open(sys.argv[1])); r=d.get("result") or {}; t=d.get("tokens") or {}; print("model", d.get("model_init") or list(d.get("models_seen") or {}), "cost", r.get("total_cost_usd") if r.get("total_cost_usd") is not None else "n/a (session cut)", "tokens in", t.get("input_tokens"), "out", t.get("output_tokens"), "cache_write", t.get("cache_creation_input_tokens"), "cache_read", t.get("cache_read_input_tokens"), "(" + str(d.get("tokens_source")) + ")", "turns", r.get("num_turns"), "wall_s", d.get("wall_s"))' "$HOME_DIR/session-$SESSION_NO.result.json" 2>/dev/null)"; fi
  LEFT=$(( WALL_S - ( $(date +%s) - T0 ) ))
  if [ "$RC" = 124 ] || [ "$RC" = 137 ] || [ "$LEFT" -le 5 ]; then slog "session $SESSION_NO ended at the wall limit (rc=$RC)"; break; fi
  slog "session $SESSION_NO exited early (rc=$RC, ${DUR}s) with ${LEFT}s left"
  if [ "$DUR" -lt 10 ] && [ "$RC" != 0 ]; then CRASH=$((CRASH + 1)); else CRASH=0; fi
  if [ "$CRASH" -ge "$CRASH_CAP" ]; then slog "crash loop: $CRASH exits in a row under 10 s with a failure code; stopping (check the claude CLI and the link)"; break; fi
  WAIT=$RELAUNCH_WAIT
  if [ "$DUR" -lt "$MIN_SESSION_S" ]; then
    SHORT=$((SHORT + 1)); WAIT=$(( RELAUNCH_WAIT * (1 << (SHORT > 4 ? 4 : SHORT - 1)) )); [ "$WAIT" -gt 60 ] && WAIT=60
    slog "short exit #$SHORT (under ${MIN_SESSION_S}s): not counted toward MAX_RELAUNCH"
  else
    SHORT=0; N=$((N + 1))
    if [ "$N" -ge "$MAX_RELAUNCH" ]; then slog "relaunch cap ($MAX_RELAUNCH long sessions) reached: stopping"; break; fi
  fi
  if [ "$WAIT" -ge "$LEFT" ]; then slog "the wall clock ends before the next launch: stopping"; break; fi
  slog "relaunch in ${WAIT}s with the continuation prompt (long relaunches $N of $MAX_RELAUNCH)"
  sleep "$WAIT"; CUR="$(cont_prompt "$LEFT")"
done
slog "done: $SESSION_NO session(s), $(( $(date +%s) - T0 ))s wall (log $SLOG; per-session files in $HOME_DIR)"
