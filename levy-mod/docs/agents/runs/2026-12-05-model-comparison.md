# Agent model comparison: Haiku, Sonnet, Opus as Pvt. Ada (Levy 3.1.19, Calamity, Classic, medium world), 2026-12-05

Operator: Opus subagent. OBSERVED = run recorder (run.jsonl), server log, the CLI's stream-json result events or the agents' transcripts. INFERRED = code reading or reasoning.
Replays (not published): `scratchpad/replays_cmp/<haiku|sonnet|opus>/` (view.html + maps/), titled "Pvt. Ada: Haiku / Sonnet / Opus".
Raw folders: `/home/user/cmp/<model>/` (data/ holds run.jsonl, transcripts, supervisor logs, server.log, analysis.json, digest.txt; world/ holds the final world). Pristine world: `/home/user/cmp/pristine/`.
One run per model. Treat every difference below as an anecdote from n=1, not a measurement.

## Setup (identical across the three)
- Build: commit 8e3df57 (Levy 3.1.19), tML 2026.10.2.3, Calamity 2.2.2. Mods enabled: SerousCommonLib, MagicStorage, CalamityModMusic, CalamityMod, Levy (the run 2 set). Built with `build_mod.sh -t 10 -i /home/user/cmp/tml -s /home/user/cmp/save Levy` into a private install and save dir; each run copied that Mods folder into its own save dir. The shared `Levy.tmod` files were not written by this operator.
- World: generated once with `-autocreate 2 -worldname AdaCmp -seed ada-run2-quartz -difficulty 0` and Calamity enabled: medium 6400x1800, Classic, Crimson to the west (OBSERVED on the map). Run 2's seed gave the same spawn: body at (3199.8-3200.8, 404.7), on grass, no lava (checked on the first map snapshot, crop at `/home/user/cmp/spawn_crop.png`). Pristine copy kept (sha256 5392413477ff...); every model started from a fresh copy of it.
- Body: `spawn_agent {"id":"a1","name":"Pvt. Ada"}` on a fresh world (copper pickaxe and axe plus the shortsword). No give, teleport, world edits, server commands or state changes. No code patched mid-run.
- Server env as run 2 (`LEVY_AGENT_PAUSE_ON='*'`, 120 s pause timeout, report and map every 2 min, recording on) plus `LEVY_AGENT_PAUSE_UNATTENDED=1`. Ports 9390-9395.
- Agent: `SUPERVISE=1 HEADLESS=1 WIKI=1 WALL_S=6000 MAX_RELAUNCH=8 MODEL=<id> run_agent.sh tokens.json a1`, default prompt, unchanged. 6000 s wall (100 min) each, one model after another. The transcripts and the stream show exactly the requested model (`claude-haiku-5-5` 950 assistant messages, `claude-sonnet-5-5` 1604, `claude-opus-5-5` 955, no other id; a 100 s check in the run script confirmed it). No id was refused.
- One deviation from the stock script, disclosed: a `claude` shim earlier on PATH appends `--output-format stream-json --verbose`, so the CLI's result JSON (cost, tokens) is captured. It changes stdout only.
- Environment: another session's tML server (agentlink lab, ports 9404/9410) ran niced on the same machine for parts of the Sonnet and Opus runs (load average 1.5-2). Not started or touched by this operator. World speed was ~58 ticks per attended second in all three runs (OBSERVED: ticks / attached seconds).

## Interventions (all of them)
- Haiku: none. Supervisor relaunched 4 times (model ended its turn), cap never hit.
- Opus: none. Supervisor relaunched once.
- Sonnet: the model ended its own turn 75 times; the supervisor's `MAX_RELAUNCH=8` was used up 8 times (about every 2-15 minutes after minute 20). Each time the supervisor stopped ("relaunch cap (8) reached") the operator restarted it with the same continuation prompt (`You are continuing as Pvt._Ada; your body and notes persist: start with status and your notes`) and the remaining wall time. 8 operator restarts, at 20:26:07, 20:34:07, 20:38:07, 20:43:07, 20:50:07, 21:03:07, 21:14:08 and 21:36:08 UTC (each up to ~60 s after the supervisor stopped; the world waited meanwhile because of `PAUSE_UNATTENDED`). To do this the operator killed its own wrapper script (pid 9403, 20:23:52) and ran a replacement (`babysit.sh`) that restarts a stopped supervisor; the server (pid 9437) and the supervisor were not touched. Haiku and Opus ran with the original wrapper; the Opus run used the replacement only for shutdown and collection. Reason for the restarts: without them the run would have ended at minute ~24 of 100 with the world paused; the task says restarting a dead session is allowed.
- Server restarts: none. Servers stopped gracefully at the end (`exit` on stdin, world saved).

## Side by side
| | Haiku 5.5 | Sonnet 5.5 | Opus 5.5 |
|---|---|---|---|
| Game time reached (ticks) | 96.6 min, 4.0 days (347,760) | 93.6 min, 3.9 days (336,930) | 98.0 min, 4.1 days (352,680) |
| Wall with an agent attached | 99.6 min | 89.9 min (76 sessions, gaps between them) | 99.9 min |
| Sessions (supervisor relaunches) | 5 (4) | 76 (67 by the supervisor, 8 by the operator) | 2 (1) |
| Why sessions ended | model ended its turn after 60, 17, 19, 3 min; last cut by the wall | model ended its turn 75 times (median 39 s, max 9.2 min); last cut by the wall | model ended its turn after 85.7 min; last cut by the wall |
| Deaths | 3 | 1 | 2 |
| Deepest y (spawn y 405) | 410 (5 below spawn) | 489 (84 below) | 639 (234 below) |
| Max HP / defense at the end | 100 / 3 | 100 / 0 | 100 / 6 |
| Best pickaxe / weapon | Copper Pickaxe / Copper Shortsword | Copper Pickaxe / Copper Shortsword | Copper Pickaxe / Silver Broadsword (crafted from chest silver) |
| Valid house (housing check) | no (7 refusals) | yes, at 0:48:08 | yes, at 0:04:19 (reported by `build_room`) |
| NPC moved in | no | yes, both: `body_assign_room` "113-ATO now lives at (3180,404)", "Jacob Bryson now lives at (3178,404)" | no (never assigned; no evidence either way) |
| Bosses fought | none | none | none |
| Tool calls (with result) | 732 (731) | 1,224 (1,223) | 696 (696) |
| Errors, rate | 71, 9.7% | 82, 6.7% | 60, 8.6% |
| Craft calls / errors | 42 / 26 | 22 / 4 | 35 / 16 |
| Scripts called (stuck events) | 29 (build_room 6) | 25 (build_room 4, explore 3, go_to 2) | 22 (explore 5, go_to 4, return_home 2, mine_until 2, build_room 1) |
| `resume` calls (world freezes) | 77 (103) | 132 (162) | 6 (33) |
| Wiki use | 1 WebSearch, 1 `body_guide_lookup` | 0, 2 `body_guide_lookup` | 0 |
| Cost (result JSON, completed sessions) | $1.31 | $7.22 | $8.00 (+ ~$1.5 for the cut final session, INFERRED) |
| Output tokens / cache-read tokens (results) | 100k / 33.7M | 109k / 21.0M | 53k / 24.7M (session 1 only) |

Run 2 (the same Opus, Levy 3.1.18, same world) for scale: 135 game min, 888 calls (7.0% errors), 2 deaths, deepest 627, no valid house, Squirrel Squire Staff and an Iron Anvil, $13.6 over three sessions. Whether this Opus run is "better" than run 2 is not clear: valid house in 4 minutes instead of never, a silver weapon instead of a staff, the same depth, the same two night-1 deaths.

## Per-model sections

### Haiku 5.5
OBSERVED:
- 0:00:04 `gather` 50 wood, 0:00:22 crafted a Work Bench by name straight after (the run 1 recipe problem is gone). 0:00:28 `build_room` 4x3 asked for 12 Wood Wall, chair, table, torch, door: stuck, then crafted them at 0:05:18 once a bench was down.
- 0:07:22 `explore` direction "cave", mine "all", with the copper kit. 34 game seconds later the body was 356 tiles west in the Crimson (x 2851); death 1 at 0:08:05 to Crimera and a Face Monster (HP 54 to 17 in about 10 s, stop condition `hp_below_pct 40`).
- 0:16:09 death 2: zombies at night at x3127 (`body_go_to` was walking west). 1:24:41 death 3: three zombie hits (15, 34, 17) at night in front of its own house, defense 3, copper shortsword.
- Armor was slow: `body_craft Wood Breastplate/Helmet/Sword` was refused 10 times between 0:38 and 0:47 with "Work Bench NOT in reach" (3 items per retry, 25 such errors in all); first piece (breastplate) at 0:51:35, helmet 1:01:10, greaves 1:10:49.
- 13 `build_room` runs (4x3 and 4x4 rooms, one 15x4 at 1:14), all too small or open. Never valid (7 housing refusals: RoomIsTooSmall x5, HoleInWallIsTooBig x2; the first says "the room has only 12 open tiles, 60 are needed").
- 1:14:27 `build_room` with numeric `block`/`wall`/`door` ids (1, 36, 1): the script took them as item ids and reported "needs 43 more Iron Pickaxe, 59 more Work Bench". 5 `body_place` calls with a guessed id ("no Depth Meter / Gold Bar / Iron Axe / Iron Pickaxe in the bag"). 0:02 WebSearch "terraria wiki Work Bench item ID number" worked (results returned).
- Never dug below 5 tiles under spawn. Final bag: 7 copper ore, 47 wood, 72 Wood Wall, 79 torches, stone, gel, a Shackle.
- It ended its own turn 4 times with a status report ("I'm stopping here for now"); its reports read "alive at full HP" each time.
INFERRED: Haiku's plans were reasonable on paper (shelter first, then ore) but every step needed the one thing it did not do: walk to the station before crafting, build the room big enough. Cheapest run by a factor of 6-7 and it still got the most refusals per call among the successful actions.

Notable decisions: good, 0:00:22 craft by name and immediate bench; 0:48:35 bridged to reach the bench instead of waiting for `go_to`. Bad, 0:07:22 the day-1 `explore cave` into Crimson; repeating the same failing craft batch 10 times without moving (0:38-0:47); 1:14:27 numeric ids in `build_room`; staying on the surface for 100 minutes with DEF 3, so night 4 still killed it.

### Sonnet 5.5
OBSERVED:
- 76 sessions. Session 1 lasted 19 s ("gathered 40 wood and stopped"); the median was 39 s. Nearly every session ended with a short report ("I haven't finished the house ...") and its notes end with "Reporting" or "stopped, reporting" again and again (about 40% of its note appends mention a report). 181 `notes` calls, 132 `resume`, 286 `wait_for_event`.
- 0:14:57 first housing check ("HoleInWallIsTooBig; open at ..."), then 33 game minutes of patching the listed holes with `body_place` (66 calls, 18 errors), one `housing_query` after each. Valid at 0:48:08 (x3171-3185, door 3186). It used the "open at (x,y)" lists directly and the "only 56 open tiles, 60 are needed" message to widen the room. 0:48:48 it found `body_assign_room` (npc_index 2 = the Automaton, 1 = the Guide) and housed both.
- After that: no armor, no weapon, never a second bench use. 0:49-0:58 scripts `explore cave/down` stalled; `go_to` drifted it west ~50 and ~180 tiles (notes: "drifts W when go_to ... use passive+free for travel").
- 0:59:15 night, `dig_to` shaft at x3180 with DEF 0; death at 1:02:08 at (3184,481) to zombies (31, 17, 32 damage). Its note: "get armor first/avoid night underground". Respawned at night and was walked west again by `go_to` (x3009 by 1:08:51), survived to dawn at HP 44.
- 1:14 dug a second shaft: 5 tin ore, no copper or iron seen; slimes at y488; 1:16:25 learned `body_build_up` works with crafted platforms and used it for about 5 game minutes to climb. 1:21:47-1:32:15 stuck at 11-13 tiles under the surface with no wood for platforms and `dig_to` upward "no net progress".
- Tool-name slips: `mcp__levy__mcp__levy__notes` (1) and `run_script` without the prefix ("No such tool available", 1), the second cost a whole session (the model reported "run_script isn't available to me right now").
- Cost $7.22 for 75 completed sessions: 1.0M cache-write tokens (each relaunch re-reads context and notes), against 0.25-0.31M for the other two.
INFERRED: Sonnet treats each session as a task to complete and report on, so it quits when the next step looks uncertain. The unattended-pause setting made that harmless to the world, but the harness spent its relaunch budget on it. Its judgment on the house was the best of the three where it persevered (patch what the tool says is open) and the worst on survival (DEF 0 all run, shaft at night).

Notable decisions: good, 0:14-0:48 systematic hole patching from the tool's own coordinates; 0:48:48 `assign_room`; 1:16:24 platform climbing. Bad, never crafting wood armor (the bench was down and wood plentiful); digging at night with DEF 0 (1:02 death); going to the surface at night with `go_to` in normal stance (1:03-1:10); `body_build_up` with 0-4 platforms left (1:26).

### Opus 5.5
OBSERVED:
- 0:00:05 one `gather` for 150 wood; 0:00:57 bench; 0:01:24-0:01:36 crafted helmet, breastplate, greaves, door, chair, table, 10 walls, sword in 12 seconds; 0:04:19 `build_room` 10x4 reported "housing: valid housing". It never called `housing_query` or `body_assign_room`. Used `wake_rules` early (only script/hp/death/boss kinds wake it), which is why it needed 6 `resume` calls instead of 77 or 132.
- 0:05:53 started digging a shaft just before nightfall; 0:12:02 death 1 to zombies at night (hits of 11-12) near its shaft entrance, note "don't dig at night". 0:15:19 death 2 on the surface at night after respawn (HP 22% at 0:14:40; ate a mushroom and an apricot, no shelter use).
- 0:37:34 `chest_found` Gold Chest at (3177,635) 41 tiles away; opened (4 tries), took Shoe Spikes, 12 Silver Bar, 46 arrows, 2 Mining Potions; 0:40:38 crafted a Silver Broadsword at an Iron Anvil already in an underground cabin and equipped both. Only run with a real weapon.
- Deepest y 639 at ~0:42. 0:50:51 `return_home` from y 636: "232 tiles up and the body jumps 6". The way back took until ~1:35 (45 game minutes): dig_to stairs and `body_build_up` (10 calls, wood and platforms ran out at (3360,428) at 1:23; escaped by `dig_to` stairs at 1:29, regathered wood, 72+40 tiles of platform climbing at 1:32).
- 1:35:38 crafted a Furnace but never placed it; 8 `body_craft Iron Bar` calls from 1:35:52 to 1:37:40 were refused ("Furnace NOT in reach"), then `run_script build tiles Furnace` at 1:37:58 was refused by vanilla ("3x2 ... cursor"). 23 Iron Ore never became a bar. The run ended at game minute 98 with 23 iron ore, 14 tin ore, 4 silver bars, an Iron Anvil in the bag.
- Scripts stalled often (`explore` 5, `go_to` 4, `mine_until` 2, `return_home` 2 stuck events) and the agent fell back on `body_mine` (57 calls, 27 errors: 13 "nothing to mine" at a background wall, 7 "no place to stand") and `body_dig_to` (43 calls).
INFERRED: Opus planned the farthest ahead (armor and house first, ore, chest) and used the tools the most efficiently, but it took the largest risks (digging at dusk, descending 234 tiles with a small platform stock) and paid for them in climb time. It did not use the wiki or `body_guide_lookup` once in 696 calls, same as run 2.

Notable decisions: good, 0:01 armor and house in the first 5 minutes; `wake_rules`; chest loot and silver sword (0:40); 1:29 re-gathering wood before the climb. Bad, 0:05:53-0:11 digging at night (death 1); no stance or shelter at night 1 (death 2); descending 232 tiles with no way back; crafting the Furnace and then trying to craft bars 8 times without placing it.

## Character sketches
- **Haiku: the careful carpenter who never leaves the yard.** Fast, cheap and chatty with the crafting tool, it builds quickly and then repeats the same refused action instead of walking to the bench. It spent the whole run within 100 tiles of spawn, died to the first thing outside it (Crimson, day 1) and to zombies on two later nights, and ended every session by announcing it was stopping. Never found out it needed a 60-tile room or used an underground.
- **Sonnet: the diligent reporter.** Methodical and honest about what happened, it reads every refusal and patches exactly what the tool lists, which got it the one house with housed NPCs. But it hands control back after every small step (75 times), forgets survival basics (no armor all run, a night shaft at DEF 0) and writes "reporting" into its own notes. Mostly a stenographer of its own blocked state.
- **Opus: the ambitious tunneler.** Plans the opening in one burst (150 wood, armor, house, in five minutes), takes initiative (explores, digs, finds and loots a chest, crafts a silver sword) and runs one long session without being prompted. It overreaches: digs at dusk, goes 234 tiles down with no way back, and spent nearly half the run climbing out and then stalled one placement short of its first iron bar.

## What this says about the tools
### Failures any model hits (tool problems; OBSERVED in two or three runs)
1. **Getting back up.** Opus 45 game minutes (y 636 to the surface), Sonnet ~16 game minutes (1:16-1:32) climbing and then stuck 11-13 tiles under the surface. `return_home`/`go_to` refuse any climb above 6 tiles; `body_build_up` needs a platform stock the agent must hand-craft first and stops when it runs out; `dig_to` upward stalls ("no net progress") in a straight shaft. The error texts are accurate and still leave the agent to run a manual loop of 20-60 calls. Also the same as run 2 (build_up 0 for 8).
2. **Travel drifts or crawls.** Haiku could not get within reach of a bench 17 tiles away for 13 game minutes (0:38-0:51; `go_to`/`go_near` 8 calls) and finally placed a second bench beside itself; Sonnet's `go_to` took it ~50 and ~180 tiles west (notes: normal stance drifts toward enemies); Opus's `go_to` script stuck 4 times ("no floor under the goal", "a wall of Wood ... 0 tiles high"). INFERRED: the combat AI's Engage state pulls the body toward seen enemies (run 2 noted the same); `set_tactics passive` was the workaround two of three models found.
3. **Crafting needs the station in reach, with no help walking there.** 25 + 4 + 15 craft errors, all "NOT in reach". The refusal prints the recipe and station but not "no Furnace is placed within range, place the one in your bag" (Opus, 8 repeats) and offers no "go near the bench and craft". Haiku lost ~13 minutes.
4. **`body_place` and `build_room` speak item ids, not names.** `body_place.item_type` has an empty description and `recipes` prints recipe indexes (#939 Wood Wall) while placing needs item ids (93): 5 / 3 / 0 wrong-id errors, a WebSearch just to learn Work Bench = 36, and `build_room` silently reading numbers as items ("needs 43 more Iron Pickaxe").
5. **Housing is learnable but hard to find.** The 60-tile rule appears only in the refusal text; `build_room` accepts 4x3 plans (Haiku built four rooms that could never be valid) and re-checks the whole material list on every run (Haiku 6 `script_stuck`). A valid room does not move the NPC in: `body_assign_room` did it for Sonnet (found by accident at 0:48:48); `housing_query` and `build_room` say nothing about it, and Opus never found it.
6. **World freezes on every hit and sighting.** The operator setting (`PAUSE_ON='*'`) forces a `resume` after each of 103 / 162 / 33 frozen events (77 / 132 / 6 calls = 10% / 11% / 1% of calls). Only Opus discovered `wake_rules`.
7. **"busy" refusals** (4 / 23 / 13): a second action while the first runs is refused, so every `dig_to`+`mine` or `go_to`+`place` pair needs a `cancel_action` or wait. Sonnet did it the most.
8. **`dig_to` refuses at "furniture"**, including a Work Bench the agent placed itself, a Sunflower and a Copper Chandelier (3 / 3). Natural decor should not count (same stalactite family as run 2).
9. **Danger-blind scripts.** `explore` has no idea about Crimson or night: Haiku died 8 minutes in 356 tiles from spawn; `stop {hp_below_pct}` fired too late (54 to 17 in 10 s).
10. **Run harness.** The headless session ends whenever the model ends its turn (Sonnet 75 times, Haiku 4, Opus 1). `MAX_RELAUNCH=8` is spent in minutes by a model that stops after every step, and the cost line is lost for a session cut by the wall (no result event). Neither is a game problem but both decide what a comparison can see.

### Model judgment (differs between the three even with the same tools)
- Scale of the opening plan (Opus house in 4 minutes, Sonnet 48, Haiku never) with the same `build_room` and the same refusal texts.
- Whether to keep going: Haiku quits after report, Sonnet after nearly every step, Opus after 86 minutes.
- Survival basics: wood armor (Haiku and Opus crafted it, Sonnet never), not digging at night (all three did it or went out at night and died; Opus and Sonnet in shafts), not exploring a hostile biome on day 1 (Haiku).
- Using the tool surface: `wake_rules` (Opus only), `body_assign_room` (Sonnet only), `body_guide_lookup`/wiki (nobody in any useful way: 1 WebSearch, 2 guide lookups, 0 for Opus). The wiki is available and unused for the second run in a row.
- Judgement under refusal: Haiku repeats the same call, Sonnet patches exactly what the message lists, Opus switches tools (dig_to/build_up) but also misses the one fix in plain sight (place the furnace).

## Ranked tool fixes (INFERRED from the above)
1. **A "climb to the surface/ledge" action** that crafts platforms from wood on its own, digs stairs when platforms run out, and is what `return_home` and `go_to` use for climbs above 6 tiles. Cost per hit: 25-45 game minutes of a 100-minute run, in two of three models, and run 2.
2. **Travel that does not engage.** `go_to`/`go_near` that sets passive travel while moving and restores the stance, or ignores enemies farther than N tiles; fix the west drift. And a `body_craft` that walks to a placed station (or says "place the Furnace from your bag").
3. **Names everywhere.** `body_place` and `build_room` accept item names; `item_type` gets a description; `recipes` prints item ids. Removes the wrong-id class and the id/index confusion.
4. **Housing as one flow.** `build_room` refuses or warns on plans under 60 open tiles; reruns skip what is placed; a valid result calls the assign step (or says "use body_assign_room"); `housing_query` names the NPCs available.
5. **Pause policy.** Default `PAUSE_ON` to the kinds that matter (death, hp_low, boss) or auto-resume on the agent's next action; mention `wake_rules` in the status text. A tenth of the calls (a fifth for Sonnet) are `resume`.
6. **`dig_to` guard** exempt for decor (sunflower, chandelier, stalactite) and for stations the agent asks to dig around (Work Bench placed by itself).
7. **Dangerous-script stops.** `explore` stops or reroutes at a hostile biome edge (Crimson, Corruption, ocean) and at nightfall by default; `hp_below_pct` should act on the rate of loss.
8. **Harness.** `run_agent.sh` should write the result JSON (the shim here did), not count exits under ~60 s toward `MAX_RELAUNCH`, and log the model id per session.
9. **Opening hints, not code:** a one-line `status` note when the body has no armor and night is near, or `body_craft` listing the armor set when a wood count allows it. Model-side, but half of the deaths were night-1 with no armor or shelter.

## Data and files
- Per model: `/home/user/cmp/<model>/data/` has `transcripts/*.jsonl` (all sessions), `out/run-*/run.jsonl` (decisions, events, samples; maps deleted after the replay), `supervisor*.log`, `server.log`, `analysis.json`, `digest.txt`; `/home/user/cmp/<model>/agent/agent.stdout` is the stream-json with result events; `operator.log` lists every operator action.
- Scripts used: `/home/user/cmp/run_model.sh` (server + spawn + supervised agent), `babysit.sh`, `analyze.py`, `digest.py`, `agg.py`, `cost.py`, `errcat.py`, `deaths.py`, `mkreplay.py`.
- Cost caveat (INFERRED): a session cut by the wall limit emits no result event, so Haiku's 5th session (24 s), Sonnet's last and Opus's 2nd (14 min, 4.65M cache-read tokens) are not in the dollar figures. Scaling by cache-read tokens gives about $1.32 / $7.31 / $9.5 totals.
