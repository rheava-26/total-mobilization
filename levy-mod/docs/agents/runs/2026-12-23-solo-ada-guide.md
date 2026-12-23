# Solo Pvt. Ada with Eve's common-sense GUIDE lines (e1-e3) vs without (d1-d3), AdaCmp, Opus

Operator: an Opus session on a machine of its own. OBSERVED means read from the run recorder (`run.jsonl`, `view.jsonl`), session streams, supervisor and server logs. INFERRED means reasoning or code reading.

**Status:** running. The runs started 07:09-07:10 UTC on 12-23.

## Setup (d1-d3's recipe; the one intended change is the agent's instructions)
- **Recipe:** exactly d1-d3's, from `2026-12-22-solo-ada-3128rc.md`:
  - the same pristine AdaCmp files (wld `e0c611822e7a…`, twld `745ed004c418…`, checked);
  - the 3.1.19 kit (`spawn_agent` with `start_kit: false`, then the Copper Pickaxe and Copper Axe gives before the first call). All three first `status` calls read "Bag 2/59, no coins: Copper Pickaxe, Copper Axe";
  - the same server env (`PAUSE_ON='*'`, `PAUSE_TIMEOUT=120`, `REPORT_MIN=2`, `MAP_MIN=2`, `PAUSE_UNATTENDED=1`, `CHECKIN_MIN=0`, `RECORD=1`);
  - the `cfull.sh` harness (`SUPERVISE=1 HEADLESS=1 WIKI=1 WALL_S=9000 MAX_RELAUNCH=8 MODEL=claude-opus-5-5`, stop at 360,000 kept ticks, a console save every 5 minutes, restart-resume);
  - three runs in parallel, on ports 9680-9685.
- **Build:** shipped 3.1.28 code **ea0a741d**, built with `build_mod.sh -t 10` into a private tML 2026.10 copy (0 errors). d1-d3 ran e0eac59. The only game-code difference between the two is a `readonly` removed from a lab switch (`SoldierNPC.Agent.cs`, `AgentLedgeOn`), so play is the same; the other changes are lab-only.
- **The one change, the GUIDE.** `run_agent.sh` is `origin/run-1220-solo`'s, what d1-d3 used, plus only commit 6be70f0e's GUIDE change. The GUIDE line is checked byte-identical to 6be70f0e's. These three sentences are inserted after "Underground play is the same by day and night." (exact text):
  > At night on the surface, hide in a small covered pit, 2 wide and a few deep with the top blocked (run_script shelter does it). Ore is found in caves and deeper layers, not by digging under spawn. Do not dig shafts where people spawn.

  The rest of the prompt and the MCP bridge are the same as d1-d3. OBSERVED: the sentences appear in all three live `claude` command lines. The file is `2026-12-23-solo-ada-guide/scripts/run_agent.sh`.
- **First spawn:** e1 at (3194.5, 405.7), e2 at (3200.8, 404.7), e3 at (3204.5, 404.7). d1-d3 all spawned at (3200.8, 404.7). The build's spawn spread places a first spawn within 10 tiles of the spawn point. This is a small difference in the start, not an intended change.

## Operator acts (all of them)
- 07:08:40-07:10:15 UTC: started e1-e3. For each: spawn_agent (`start_kit` false) and the two kit gives before the agent started.
- Console saves every 5 minutes (`saves.log` per segment).
