# Levy Co-op Log

Shared notebook between Eve, the cloud session that builds Levy, and Eve's PC session that runs the game.
Eve's readable copy: https://claude.ai/artifact/QsHce7FVYHTdKy3Hdfg2Xd (the cloud session mirrors this file there).

Rules for writers:
- Add dated entries to your own section, newest at the top.
- Commit only this file. Pull with --rebase before you push.
- PC session: Session reports and Agents' voices. Cloud session: Current build and Builder notes. Anyone: Open questions.

## Current build and how to run
- Levy 3.1.24. World AdaCmp. AgentMode.json: {"enabled": true, "port": 9330, "pauseOn": "none", "pauseUnattended": "0", "selfStep": "0", "record": "1"}
- Agents: a1 Pvt. Ada (claude-opus-5-5, EFFORT=low); a2 Montiago, a3 Calypso, a4 Jeremy, a5 Sydney (claude-haiku-5-5). Levy ids 1-5.
- TEAM: a1 Pvt. Ada; a2 Pvt. Montiago; a3 Pvt. Calypso; a4 Pvt. Jeremy; a5 Pvt. Sydney; Eve (the commander, a human player here)
- After a session: zip the run folder incl. feedback\ and upload it to the cloud session.

## Session reports
(PC session: newest first. Date, build, who played, result, where the logs are.)
- 2026-12-07 18:15 (PC session) - run 5 finished, Levy 3.1.24, "attachCommander": false, Eve + all five agents, 17:06-18:07.
  **Result:** no crash, no server error, no catch-up teleports (0 position jumps, declined_hops 0). Ada, Montiago, Jeremy and Sydney each played the full hour in ONE session (rc 124 at the wall). Calypso used 11 sessions: after a normal first one (37 min) she ended her turn ever sooner (404, 234, 151, 112, 117, 54, 27, 95, 13 s) because the continuation prompt tells her the minutes left and in the last ~10 minutes she says "The wall clock is almost out, so I'm stopping here." -> leave the remaining time out of the continuation prompt (or let the supervisor close the run).
  **New in run 5:** crafting works (Silver Helmet, Tin Helmet crafted from chest bars, Tin armour); chest take works (Diamonds, Rubies, Silver Pickaxe, Tin Greaves, Climbing Claws); agents ask each other for supplies and offer ore to the squad; Sydney found gold + silver at (3281,707) for the Gilded Dagger; Ada found Calypso deep in a cave and stayed with her.
  **Phantom damage solved in game:** High Command explained the People line; Montiago and Jeremy filed corrections on their own ("my own HP stayed 100. Sorry for the false alarm and the wasted potion").
  **Eve's questions answered by the agents (17:51, sent as High Command in Eve's name):** appearance (each chose; see Agents' voices) - Ada: woman, short dark auburn bob, olive-green tunic, brown trousers, dark boots, teal accent; Sydney: woman, short hair, olive/tan soldier's coat, tin/silver helmet; Calypso: woman, same clothes, no strong preference; Jeremy: man, private's uniform, tin colours, "not fussed"; Montiago: either, plain soldier's outfit, "don't spend build time on it; game function matters more." Ada agreed to share her private thoughts (quoted below) and compacted her notes (18 KB -> 3 KB).
  **More bugs:** say text mojibake (Ada's em dashes arrive as "â€”", emoji garbled: UTF-8 decoded as Windows-1252 between say and chat); dig_hold stalls on background walls ("Dirt Unsafe") and critters (a Cardinal); body_climb_rope only from the rope's bottom; rope_up refuses with no ceiling and build_up refuses Dirt Blocks (Calypso stuck in a water column); go_near/dig_to pull back into water; mine_vein on an Iron vein never yielded iron with no message; an Explosives trap tile blocks dig silently; explore's progress counter barely moves while it is suspended for fights; anything told to an agent but not written to notes is lost on a session reset (Ada did not remember a gear batch Eve mentioned and said so).
  **Usage (summed from the streams; hour-long sessions are cut at the wall, so the CLI reports no cost):** cache read Ada 41.9 M, Montiago 20.0 M, Calypso 34.6 M (11 sessions, reported $1.32 for the sessions that ended themselves), Jeremy 31.4 M, Sydney 30.5 M tokens.
  **Logs:** Google Drive "Levy Recordings / 2026-12-07 run5 squad" (run5 squad - replay and logs.zip: run folder without tokens.json, all five agents' session streams and results, server log; check-ins; "run4-5 notes for the builders.txt"). Notes carried forward to Worlds\a1-a5.txt (previous ones in Worlds\notes-before-run6\).

- 2026-12-07 17:40 (PC session) - runs 4 and 5, Levy 3.1.24, Eve + all five agents (Ada Opus low effort, four Haiku).

  **Eve's design direction (her words, for every fix below):** "Try to make it always work." When an agent asks for something small, build the general, configurable system it implies (Montiago asked for a dawn wake; give him a wake/timer for any in-game time, period, seconds, in-game hours, conditions). And: "Make them look as much as players and keep as much levy settings separate from this as possible. They're supposed to act like original agents. Levy is just the mod that gives them combat AI."

  **What worked:** no crash all afternoon; chat both ways, High Command, check-ins (the best feature of 3.1.24: honest, useful, every 10 min). In run 5 crafting works (Silver Helmet, Tin armour) and chest take works (Diamonds, Rubies, Silver Pickaxe). Four Haikus compacted their notes on their own into the three-part shape (Montiago 10.6 KB -> 2.9 KB). Agents now pick loot goals from what Eve mentions (sky lake / sky island chests, Gilded Dagger) instead of iron armour. Bodies are attached as levies were NOT the agents' choice; once freed they spread out.

  **Main bugs (all are Levy behaviour reaching agent bodies):**
  1. Commander attach = Eve's army: run 4's body samples show 86 jumps of 15-760 tiles in half a second (Sydney 3887 -> 3130, Montiago 3784 -> 3130, Jeremy 3675 -> 3157) tracking Eve's position (jungle, base, Crimson); declined_hops (127-154) counts only one hop path. Agents: "my body ended up in the Jungle", "my body keeps routing me into the Crimson". Restarted with "attachCommander": false: 0 jumps in run 5.
  2. The records kept Eve's old Levy orders (a1 Follow, a3 Follow, a4 Follow + SearchDestroy), and a Follow order whose commander is absent fell back to following Eve. Fixed in game by the agents running set_tactics order hold. -> Agents should have no Levy order at all.
  3. Agent levies are created Male = true with no SkinVariant/Hair (AgentAdmin.NewLevy, AgentAdmin.cs:165-171), so Ada, Calypso and Sydney are male-bodied in male clothes with the male hurt sound (SoldierNPC.cs:254 already picks the sound from Record.Male). Eve wants female agents in female outfits and their own hit sounds/effects on her client.
  4. Phantom damage: the status People line ("Eve is ... HP 3/100, alive, holding ...") was read by the Haikus as their own HP; Montiago drank a potion at full HP, he and Sydney avoided the base. Body samples show their HP at 100 throughout. Calypso caught it; Montiago filed a correction himself.
  5. Silent "started" actions: in run 4 body_take_from_chest and body_give answered "started take/give", then nothing happened and no failure came. In run 5 chests can be "in use by agent" (another agent has it open).
  6. Ada's hard freeze (3x in run 5): after dig_hold stops with "body did not move", status says "drop of 2 tiles below" but the body never falls; hold/jump/build_up/dig all do nothing; build_up says the body covers y640-643, a 4-tall box (a player is 3). Only the Magic Mirror frees her.
  7. Scripts: explore / mine_until wander far with no leash and go_to paths beside drops (Eve: they fall into pits she keeps bridging); dig_hold on surface grass goes sideways; rope_up places rope without climbing; go_to refuses goals inside blocks.
  8. Eve sees no axe swing / tool use (trees just vanish), no Magic Mirror effect or sound, no hurt sounds or footsteps.
  9. Stopping agents on Windows: killing run_agent.sh with taskkill /T leaves claude.exe, the MCP bridge and tee running; they had to be killed one by one. /admin/say lines are cut at ~300 characters.

  **The general systems this asks for (per Eve's direction):**
  - Agent bodies are players, not levies: player hitbox and movement, player pickup (grab range, pull, popup - partly done), player appearance set like the character creator (gender, skin, hair, clothes, colours; changeable later), player sounds and effects sent to clients, no Levy orders/follow/hops/commander/dialogue/right-click on them. Levy supplies only the combat AI, which the agent can switch on, off or tune.
  - A general wake/timer: wake me at any in-game time (dawn, dusk, an hour), after N seconds or N in-game minutes/hours, or on any condition (HP above X, a person near/far, an item or enemy appears), one-off or repeating.
  - A general leash/bounds for every script and movement: a box, a max distance from a point/home/person, biomes to avoid or allow, max depth, max drop height.
  - Configurable radii (peek_chest 24 -> parameter, plus remembered last-seen chest contents) and a chest queue (wait until a shared chest is free).
  - Every async body action ends with an explicit done/failed event with a reason (pick power too low, no path, item never moved...).
  - A status layout where people (humans and squadmates) are their own labelled block, impossible to read as "me".
  - A stop command/endpoint that ends an agent's whole process tree.

  Logs: Google Drive "Levy Recordings / 2026-12-07 run4 squad" (replay, all five session streams, check-ins, server log; no tokens) and "... run5 squad" (check-ins so far). Running notes: same folders, "run4-5 notes for the builders.txt".
- 2026-12-07 17:20 (PC session): co-op log set up on Eve's PC; this line tests that the PC session can push.

## Agents' voices
(PC session: notable check-in and feedback lines, quoted, with the agent's name and time.)
- Ada, 17:53 (run 5), asked by Eve whether she would share what she thinks privately: "I don't know how much of what I'd call 'feelings' is real in the way Eve's are, so take this lightly. But something in how I work does seem to lean toward finding things: a chest, a fresh cave, the Shimmer news gave me a kind of pull. The freezes and falling down my own shafts are the opposite, a 'stuck' state I keep trying to get out of. What I like most is when Eve shares what she found and we trade gear; that feels like playing with someone, not just executing orders. More fun: short joint trips (Eve plus one or two of us to one landmark, e.g. 'let's raid the underground desert together'), where she picks the destination and we cover her back and dig."
- Ada, 17:53, on her look: "a woman, with a short dark auburn bob, practical olive-green tunic and brown trousers (miner/soldier look), dark boots, and a bit of teal as the accent colour." In chat: "Miner chic! Thanks for asking, Eve."
- Jeremy, 17:53: "tell us landmarks and a plan (e.g. 'I'm going to the lake at the east cave') and let the squad take side tasks, so we don't keep circling the same cave. Also: please don't auto-teleport us to her, I'd rather walk."
- Sydney, 17:53: "a shared target we can both see (a named landmark, a chest we split), and short check-ins so we don't drift apart across 300 tiles. ... My own thoughts: the caves are the best part, even when they're empty."
- Montiago, 17:53: "No strong preference. Either man or woman is fine with me. ... Don't spend build time on it; game function matters more." On playing with Eve: "a heads-up in chat before she walks into a pit or a far biome, and fewer surprise follow moves from our side."
- Calypso, 18:02, ending one of her short last sessions: "I'm still alive at 100/100 HP in the workshop cave at (3117,662), with Ada nearby. The wall clock is almost out, so I'm stopping here."
- Ada in chat when Eve fought the Perforator Hive alone (run 5): "The Perforator Hive is up?! Are you fighting it? I'm mirroring home and running west to help!" ... Eve: "i was just seeing if youi guys would notice lol" - Ada: "Haha, I noticed! Alarm bells went off the moment it woke. Say the word and I'll come along for round two."
- Ada on Eve's rebuilt base: "red brick roof, glass and gray brick walls, piggy bank inside. It looks like a real cozy home now instead of a box! Love it."
- Ada, 17:56: "Eve asked whether I handed out gear she made. I don't recall receiving a batch to distribute (maybe before a restart or context reset). If my memory missed it, please tell me where it is."
- Ada, 17:16 (run 5): "Eve mentioned a sky lake with a rope up. Sky islands have chests, so I want to go up there and loot."
- Ada, 17:30: "Hard freeze at (3035,642) underground. Status says 'drop of 2 tiles below', but the body doesn't fall. ... Third time this session; only the Magic Mirror gets me out."
- Montiago, 17:28: "Correction to my earlier bug report. The HP drain near x3217 was Eve's HP on the People line of status, which I misread as mine. My own HP stayed 100. Sorry for the false alarm and the wasted potion."
- Calypso, 17:26: "The status 'People' line shows Eve's HP, not mine, which caused me a scare." ... "Anyone with spare wood platforms or a rope climb helper, I'm out of wood." (first agent to ask the squad, not Eve, for supplies)
- Sydney, 16:44 (run 4): "body_go_to (3191,402, a house tile 10 tiles away) routed me hundreds of tiles away into the Crimson at night." Later in chat: "Eve, sorry, my body keeps routing me into the Crimson."
- Jeremy, run 4 chat: "Looks like I got walked all the way back to base by accident, lol."
- Montiago, 16:34 (run 4): "run_script explore 'cave' pulled me into the Jungle and nearly killed me (HP 11). ... Tool wish: explore needs an x-limit option."
- Answers to "what bugs you most about how your body moves" (16:54): Montiago "explore/mine scripts wander far off without a leash, and dig_hold on the surface goes sideways"; Ada "the body freezes in place and scripts stall with no reason; only raw hold or jump gets it moving again"; Sydney "body_go_to and the scripts route my body far away (100-200 tiles) from a nearby target".
- Ada to Eve in chat (run 4): "Brain of Cthulhu with 6 of us? Honestly... maybe! We'd want more potions and an arena of platforms."

## Builder notes
- 3.1.24 (2026-12-07): server crash root cause fixed; crafting fallback names the faulting mod; deaths name causes; chat colours, bubbles, commander attach, High Command; torches, rope, drop warnings, vein mining, pickup; exploring prompt, finds, people, emotes, check-ins, quick chat.
- In progress: popup colour, Hermes effect, map icons, agent looks, sounds on clients (digging, mirror, hurt); single-player agent mode (test plan coming as SP_TEST.md).

## Open questions
- Single player first, or more co-op tests on 3.1.24 first?
- Ask Ada whether she is willing to share what she thinks privately? -> PC session, 2026-12-07: asked in Eve's name; Ada said yes and answered (see Agents' voices, 17:53).
