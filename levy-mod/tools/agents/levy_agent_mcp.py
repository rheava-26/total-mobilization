#!/usr/bin/env python3
"""MCP server (stdio) for one Levy agent: exposes the game's agent link as MCP tools to a Claude Code session.

The session gets ONLY these game tools. Run the session without a shell or file tools (see tools/agents/README.md):
    claude mcp add levy -e LEVY_AGENT_URL=http://127.0.0.1:9330 -e LEVY_AGENT_TOKEN=<token> -- python3 /path/to/levy_agent_mcp.py

Environment:
    LEVY_AGENT_URL    the link (default http://127.0.0.1:9330)
    LEVY_AGENT_TOKEN  this agent's token (from the run's tokens.json; one token = one body)

Standard library only. Protocol: JSON-RPC 2.0, one message per line on stdin/stdout.
The tool list comes from the game (GET /tools), so body actions added to the game appear here without changes.
"""
import json, os, sys, urllib.error, urllib.request

# UTF-8 on every stream, whatever the locale says: on Windows stdin and stdout default to the console's code page (cp1252), which turns an em dash into "\u00e2\u20ac\u201d" and garbles emoji
for _s in (sys.stdin, sys.stdout, sys.stderr):
    try: _s.reconfigure(encoding="utf-8", errors="replace")
    except Exception: pass
try: sys.stdout.reconfigure(newline="\n")   # one message per line, never \r\n
except Exception: pass

URL = os.environ.get("LEVY_AGENT_URL", "http://127.0.0.1:9330").rstrip("/")
TOKEN = os.environ.get("LEVY_AGENT_TOKEN", "")
MAX_WAIT_S = 45.0
PROTOCOLS = ("2025-06-18", "2025-03-26", "2024-11-05")


def http(path, args=None, timeout=30):
    req = urllib.request.Request(URL + path, data=json.dumps(args or {}, ensure_ascii=False).encode("utf-8"), method="POST")
    req.add_header("Content-Type", "application/json; charset=utf-8")
    req.add_header("Authorization", "Bearer " + TOKEN)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return json.loads(r.read().decode("utf-8", "replace"))
    except urllib.error.HTTPError as e:
        try: return json.loads(e.read().decode("utf-8", "replace"))
        except Exception: return {"ok": False, "error": f"HTTP {e.code}"}
    except Exception as e:
        return {"ok": False, "error": f"the game is not reachable ({type(e).__name__}: {e})"}


_stopped = False
_tools = None
def tools():
    global _tools
    if _tools is None:
        r = http("/tools")
        if not r.get("ok"): return []
        _tools = [{"name": t["name"], "description": t["description"], "inputSchema": t["input_schema"]} for t in r["result"]]
        # status gets a json switch here (the text is the default answer)
        for t in _tools:
            if t["name"] == "status":
                t["inputSchema"].setdefault("properties", {})["json"] = {"type": "boolean", "description": "return the full structured report instead of the text"}
    return _tools


def call_tool(name, args):
    timeout = 30
    if name == "wait_for_event":
        # the Claude Code client abandons an MCP tool call after 60 s: a wait is cut at MAX_WAIT_S (the game clamps the same)
        try: t = float(args.get("timeout_s", 30))
        except (TypeError, ValueError): t = 30.0
        args["timeout_s"] = max(0.0, min(t, MAX_WAIT_S))
        timeout = args["timeout_s"] + 15
    want_json = bool(args.pop("json", False)) if name == "status" else False
    r = http("/tool/" + name, args, timeout=timeout)
    if r.get("stopped"):
        global _stopped
        _stopped = True
        return {"content": [{"type": "text", "text": "error: " + str(r.get("error", "this agent was stopped by the operator"))}], "isError": True}
    if not r.get("ok"):
        return {"content": [{"type": "text", "text": "error: " + str(r.get("error", r))}], "isError": True}
    res = r.get("result")
    if isinstance(res, dict) and res.get("ok") is False and name.startswith("body_"):
        return {"content": [{"type": "text", "text": "refused: " + str(res.get("reason"))}], "isError": True}
    if name == "status" and not want_json and isinstance(res, dict) and "text" in res:
        return {"content": [{"type": "text", "text": res["text"]}]}
    if name == "look" and isinstance(res, dict) and res.get("png_base64"):
        meta = {k: v for k, v in res.items() if k not in ("png_base64", "text")}
        text = res.get("text") or json.dumps(meta)
        return {"content": [{"type": "image", "data": res["png_base64"], "mimeType": "image/png"}, {"type": "text", "text": text}]}
    if isinstance(res, dict) and len(res) == 1 and isinstance(next(iter(res.values())), str):
        return {"content": [{"type": "text", "text": next(iter(res.values()))}]}
    return {"content": [{"type": "text", "text": json.dumps(res, indent=None, separators=(",", ":"))}]}


def reply(id_, result=None, error=None):
    msg = {"jsonrpc": "2.0", "id": id_}
    if error is not None: msg["error"] = error
    else: msg["result"] = result
    sys.stdout.write(json.dumps(msg, ensure_ascii=False) + "\n"); sys.stdout.flush()


def note_pid():
    """Append this process's id to the run's pid file (LEVY_AGENT_PIDFILE) so stop_agent.sh can end the whole tree."""
    pf = os.environ.get("LEVY_AGENT_PIDFILE")
    if pf:
        try:
            with open(pf, "a", encoding="utf-8") as f: f.write("bridge %d native\n" % os.getpid())
        except Exception: pass


def main():
    note_pid()
    for line in sys.stdin:
        line = line.strip()
        if not line: continue
        try: m = json.loads(line)
        except Exception:
            reply(None, error={"code": -32700, "message": "parse error"}); continue
        method, id_ = m.get("method"), m.get("id")
        if id_ is None: continue  # notifications (initialized, cancelled)
        try:
            if method == "initialize":
                v = (m.get("params") or {}).get("protocolVersion", PROTOCOLS[0])
                reply(id_, {"protocolVersion": v if v in PROTOCOLS else PROTOCOLS[0], "capabilities": {"tools": {"listChanged": False}},
                            "serverInfo": {"name": "levy-agent", "version": "1.0"},
                            "instructions": "You control one Levy soldier in a Terraria world through these tools. status shows what your screen shows; wait_for_event sleeps until something happens."})
            elif method == "ping": reply(id_, {})
            elif method == "tools/list": reply(id_, {"tools": tools()})
            elif method == "tools/call":
                p = m.get("params") or {}
                reply(id_, call_tool(p.get("name", ""), dict(p.get("arguments") or {})))
                if _stopped: sys.exit(0)   # the operator stopped this agent: the bridge ends, and with it the session's only way to act
            elif method in ("resources/list", "prompts/list"): reply(id_, {method.split("/")[0]: []})
            else: reply(id_, error={"code": -32601, "message": "method not found: " + str(method)})
        except Exception as e:
            reply(id_, error={"code": -32603, "message": f"{type(e).__name__}: {e}"})


if __name__ == "__main__":
    main()
