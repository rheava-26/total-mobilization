#!/usr/bin/env bash
# Stop one agent's whole process tree: the supervisor (run_agent.sh), the claude CLI, the MCP bridge and tee, and mark the agent stopped in the game.
#   stop_agent.sh AGENT_ID [TOKENS_JSON]
#     AGENT_ID     the agent (a1, a2, ...) a run_agent.sh was started for
#     TOKENS_JSON  optional: the run's tokens.json. With it the game is told too (POST /admin/stop_agent), so the agent's tool calls are refused from now on and a supervisor still running exits.
#                  Without it only the processes are ended.
# run_agent.sh writes <pid dir>/<id>.pids ("role pid kind" per line: supervisor, watcher, claude, bridge); the pid dir is $LEVY_AGENT_PIDDIR, else ${TMPDIR:-/tmp}/levy-agent-pids.
# kind: posix (kill the pid and its descendants), msys (a Git Bash pid: its Windows pid is read from /proc/<pid>/winpid and taskkill //F //T ends the Windows tree), native (already a Windows pid).
# Works in Git Bash on Windows (taskkill //F //T //PID) and elsewhere (kill).
set -u
ID=${1:?usage: stop_agent.sh AGENT_ID [TOKENS_JSON]}; TOK=${2:-${LEVY_TOKENS:-}}
PIDDIR="${LEVY_AGENT_PIDDIR:-${TMPDIR:-/tmp}/levy-agent-pids}"; PIDFILE="$PIDDIR/$ID.pids"
WIN=0; case "$(uname -s 2>/dev/null)" in MINGW*|MSYS*|CYGWIN*) WIN=1;; esac

if [ -n "$TOK" ] && [ -f "$TOK" ]; then
  python3 -I - "$TOK" "$ID" <<'EOF' 2>&1 | sed 's/^/stop_agent: /' || true
import json, sys, urllib.request
d = json.load(open(sys.argv[1]))
req = urllib.request.Request(d["url"].rstrip("/") + "/admin/stop_agent", data=json.dumps({"id": sys.argv[2]}).encode(), method="POST")
req.add_header("Content-Type", "application/json"); req.add_header("Authorization", "Bearer " + d["admin_token"])
try: print("game says", urllib.request.urlopen(req, timeout=10).read().decode())
except Exception as e: print("the game was not told (" + str(e) + ")")
EOF
fi

[ -f "$PIDFILE" ] || { echo "stop_agent: no pid file $PIDFILE (nothing started by run_agent.sh for $ID on this machine)"; exit 0; }
descendants() { local c; for c in $(ps -o pid= --ppid "$1" 2>/dev/null); do descendants "$c"; echo "$c"; done; }
kill_pid() { # kill_pid PID KIND
  local pid="$1" kind="$2" w
  case "$kind" in
    native) taskkill //F //T //PID "$pid" >/dev/null 2>&1 ;;
    msys)
      w=$(cat "/proc/$pid/winpid" 2>/dev/null || true)
      [ -n "$w" ] && taskkill //F //T //PID "$w" >/dev/null 2>&1
      kill -9 "$pid" 2>/dev/null ;;
    *) local all="$(descendants "$pid") $pid"; kill -TERM $all 2>/dev/null; sleep 0.5; kill -KILL $all 2>/dev/null ;;
  esac
  return 0
}
# the supervisor first (so nothing relaunches), then its helpers, then what is left
ROLES=${STOP_ROLES:-"supervisor watcher claude bridge tee"}   # STOP_ROLES narrows it (run_agent.sh's watcher ends the session without ending itself)
for role in $ROLES; do
  while read -r r pid kind; do
    [ "$r" = "$role" ] || continue
    [ -n "${pid:-}" ] || continue
    echo "stop_agent: ending $role $pid ($kind)"
    kill_pid "$pid" "${kind:-posix}"
  done < "$PIDFILE"
done
[ -z "${STOP_ROLES:-}" ] && rm -f "$PIDFILE"
echo "stop_agent: $ID stopped"
