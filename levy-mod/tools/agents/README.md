# Agent link: Claude Code sessions driving Levy bodies

Agent mode is OFF unless the dedicated server runs with `LEVY_AGENTMODE=1`, the Levy server config toggle `AgentMode` is on, or `<save>/Levy/AgentMode.json` says `"enabled": true`. One switch, read in one place (`AgentMode.On`); the body layer (`AgentSwitch.Master`) reads the same one, and a levy is an agent body only when it is also marked (`spawn_agent` / `add_agent` mark it; they use `AgentBodySystem.MakeAgent` and give the start kit below).
Operator extras: `give` (admin: put an item in an agent's bag), `step`/`pause`/`resume`, `state` (counts follower hops refused for agent bodies).
Normal Levy is unchanged: every agent system checks the switch first.

## The start kit
A new agent body starts as a new player character does in the loaded mod set. The kit is made by the game's own path for a new character (`Player.SetupPlayerStatsAndInventoryBasedOnDifficulty` on a fresh Player, which runs every mod's `AddStartingItems`): vanilla's Copper Shortsword (held), Copper Pickaxe and Copper Axe; Levy's Field Manual; and, with Calamity loaded and under Calamity's own condition (not a mediumcore death), Calamity's Starter Bag. The agent opens the bag with `body_use_item` (the right-click path), so Calamity's own loot rules decide what is inside.
Labs that want an empty bag turn the kit off: `LEVY_AGENT_STARTKIT=0`, `"startKit": false` in `AgentMode.json`, or `"start_kit": false` in the `spawn_agent` / `add_agent` call (which overrides the other two for that body).

## Pieces
- `Levy/Common/Agents/Link/` the server side: HTTP + JSON on 127.0.0.1, the world driver (self-stepping, pause, step), event bus and wake rules, the run recorder, admin controls, the lab scene.
- `Levy/Common/Agents/Perception/` what an agent senses: a server-side light model, one shared scan for all agents, status, terrain hints, sound cues, the explored map, PNG renders.
- `Levy/Common/Agents/Scripts/` goal scripts with stop conditions (explore, mine_until, gather, go_to, return_home, climb_out, guard, build_room / build, farm, stance). `go_to` and `return_home` are trips: the body holds its fire and walks past hostiles while it is above half health (`travel: false` hands the road back to the fight AI), and they climb out of a hole on their own (platforms crafted from Wood, else dug stairs; `climb_out` does only the climb). `explore` stops at the edge of a Corruption, Crimson or Hallow (`avoid_hostile_biomes`) and when night falls on the surface (`stop_at_night`), and says so; both can be overridden. `build_room` warns when the room has under 60 open tiles and skips what is already placed; a valid house points to `body_assign_room`.
- `levy_agent_mcp.py` the MCP (stdio) wrapper a Claude Code session loads. Standard library only.
- `run_agent.sh` starts one agent session with the game tools and nothing else.
- `runview.py` builds the replay viewer (`view.html`, `data/`, `maps/`) from a run folder: `python3 runview.py RUN_DIR --out DIR [--stream agent.stdout]`. The viewer lives in `viewer/viewer.html`, the recorded data format is in `viewer/FORMAT.md`. To publish: `replaypages.py add-agent --run RUN_DIR ...` (in `Levy/tools/fightviewer/`) builds it and writes the publish steps.
- `viewlab.sh` + `viewlab_drive.py` a short scripted session on a private server (ports 9410/9411) that records a run for the viewer: `bash viewlab.sh -m 10`.
- `agentlink_lab.sh` + `agentlink_test.py` the [AgentLink] lab check.

## Running a world for agents
```
LEVY_AGENTMODE=1 LEVY_AGENT_PORT=9330 LEVY_AGENT_RECORD=1 dotnet tModLoader.dll -server -world <world> ...
```
Options (environment or the same keys in AgentMode.json): `LEVY_AGENT_PORT`, `LEVY_AGENT_ADMIN_TOKEN` (`adminToken`),
`LEVY_AGENT_PAUSE_ON` (`pauseOn`, comma list of event kinds that freeze the world until the agent answers, `*` = all, `none` = never; unset = `death,hp_low,boss_seen,script_done,script_stuck,nightfall,chat`, so a long script is not frozen by every enemy sighting; nightfall freezes the world only for an agent on the surface (body tile y above `Main.worldSurface`); an agent below it gets the event without a freeze; the agent sees the live setting in `status` and `wake_rules`),
`LEVY_AGENT_PAUSE_TIMEOUT` (s, default 120), `LEVY_AGENT_SELFSTEP` (default 1), `LEVY_AGENT_RECORD`, `LEVY_AGENT_MAP_MIN`, `LEVY_AGENT_REPORT_MIN`,
`LEVY_AGENT_SCAN_EVERY` (ticks, default 20), `LEVY_AGENT_DIR` (run folders), `LEVY_AGENT_STARTKIT` (`startKit`, default 1: the new-player start kit).
With `LEVY_AGENT_RECORD=1` the run also writes `view.jsonl` (what the agent saw: tile crop, light, nearby things, inventory): `LEVY_AGENT_VIEW_EVERY` (ticks between tile records, default 60, 0 = off), `LEVY_AGENT_VIEW_RADIUS` (crop half-size in tiles, default `48x28`), `LEVY_AGENT_MAP_SCALE` (`mapScale`, tiles per pixel of the periodic world map, default 4 with the view record, else 2). `/admin/names` lists item, npc, projectile and buff names (`vanilla_only`) for the viewer's name table.
`LEVY_AGENT_PAUSE_UNATTENDED=1` (`pauseUnattended`) makes the world wait while no agent session is polling: it does not self-step when no tool call is running and none has run for `LEVY_AGENT_UNATTENDED_SEC` (`unattendedSec`, default 20) seconds. The next call resumes it. `/health` reports `attended` and the tick count; the server log says when the world waits and when it runs again.

A vanilla dedicated server does not update a world with no client connected. In agent mode the mod steps the world itself
(one Main.Update per server-loop pass, the same in-process step the world checks use) with a stand-in commander in slot 0 as the levies' owner.
When a real player connects the server ticks on its own and pausing skips the world part of each tick instead.
A client socket coming up retires the stand-in at once (it never touches a slot a client may hold) and the network pass runs in full; the agentlink lab's `coop` scene (`AL_ONLY_COOP=1`, `AL_COOP_NOSELF=1` for a server that never self-stepped) connects a TCP client and checks it. The parity lends (dummy Players in free slots for one vanilla call) hold the network thread's gate, as owner frames do; a fault inside the network pass is contained and logged as `[NetThreadGuard]`.

The server writes `<run folder>/tokens.json` (link URL, admin token, one token per agent). That file is the operator's; agents never see it.
Agents are bound with the admin controls:
```
POST /admin/spawn_agent {"id": "a1", "name": "Pvt. Ada", "start_kit": true}      -> a new levy at spawn bound to agent a1, its token (start_kit false: an empty bag)
POST /admin/add_agent   {"id": "a2", "levy_id": 17}           -> an existing levy
POST /admin/pause | resume | step {"n": 60} | state | perf | map_snapshot {"scale": 2}
```

## Starting an agent session
```
tools/agents/run_agent.sh <run folder>/tokens.json a1
```
The session gets `--tools ""` (no built-in tools: no shell, no files), `--strict-mcp-config` with only the levy server, and starts in an empty folder.
`WIKI=1` adds WebFetch and WebSearch to `--tools` and to `--allowedTools` (headless `-p` has nobody to approve a prompt, so a tool that is not allowed never runs; observed 2026-12-05: with the allow list the wiki page was fetched, without it the call was denied).
`SUPERVISE=1` keeps the run going until the wall clock ends: when a session exits it relaunches with a continuation prompt that says the run keeps going and the agent has not been stopped ("your body and notes persist: start with status and your notes"). `WALL_S` (default 3600 when supervising) is the total wall time for all sessions together. An exit under `MIN_SESSION_S` (60 s) is a short exit: it does not count toward `MAX_RELAUNCH` (100, counts the exits that lasted longer), and the wait before the next launch backs off (`RELAUNCH_WAIT`, 5 s, doubling per consecutive short exit, at most 60 s); `CRASH_CAP` (8) consecutive short exits stop a crash loop. Every launch, exit and relaunch is logged to `supervisor.log` in the session's private folder, with the model id of the session. With `HEADLESS=1` each session also writes `session-N.stream.jsonl` and `session-N.result.json` (the model id it really ran, cost in USD, token counts, turns, duration; token sums from the messages when the session was cut before its result event). `WALL_S` also ends an unsupervised session. With `WIKI=1` the default prompt tells the agent it may use WebFetch and WebSearch on terraria.wiki.gg and calamitymod.wiki.gg. `EFFORT` (low, medium, high, xhigh or max) is passed to the CLI as `--effort` and written to `supervisor.log` beside the model id. `TEAM="a1 Pvt. Ada; a2 Pvt. Bo"` adds "Your squad: <TEAM>. Talk to them with say and @id." to the default prompt. The default prompt also says notes are for lessons with their context (what happened, where, with what gear), that a danger is a cost to weigh again as gear improves, and that underground play is the same by day and night, and to give orders that run for minutes (scripts and queues), checking back every few minutes. Pair a supervised run with `LEVY_AGENT_PAUSE_UNATTENDED=1` on the server.
`MCP_TOOL_TIMEOUT` (ms) is exported as 120000 unless set: Claude Code's MCP client gives up on a tool call after 60 s (observed: a 75 s tool timed out with the default and returned with 120000). The game also cuts every `wait_for_event` at 45 s, so no wait reaches the limit.

## The tools an agent has
status, look (a PNG of the tiles around you with a coordinate grid and a legend: a line every 5 tiles, a numbered line every 10, your own tile marked, unlit tiles you saw before dimmed; `x`, `y`, `w`, `h` look at one spot; also minimap, inventory, map as text), say, read_chat, set_tactics, run_script, cancel_script (ends the script and the body action it was running), cancel_action (stops a body action started by hand), script_status, recipes (the crafting menu: `mode` craftable|makes|uses, `item`, `search`; shows have/need counts, stations and whether each is in reach), `body_craft` (by `item` name or `recipe_index`), `body_build_up` (climb out of a pit or up a cliff face with platforms from the bag),
`queue` (your own ordered list of body actions: walk, hold, jump, wait, select, face, use_item, place, mine and the other `body_*` actions by name; a step may carry `if` and `until` conditions and `max`; it stops at the first refusal with that step's reason and returns the steps that did not run; `script_status` and `cancel_script` work on it, and any body_* call made by hand takes the body from it and says so), `routine_save` / `routines` (named step lists with `$parameters`, kept per agent under `<agent folder>/routines/<id>.json`, run with `queue {routine, args}`), wait_for_event (long poll, at most 45 s per call), wake_rules (which kinds wake, periodic report events), resume, housing_query, notes, body_actions, and one `body_*` tool per body action (generated from IAgentBody and any
further IAgent* interface the body implements, so new body actions appear by themselves).
