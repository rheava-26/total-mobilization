# Everything a Terraria player can do: the target for agent bodies

The goal is not "add the actions someone mentioned". An agent body should be able to do whatever a player can,
so the agent is free to invent its own strategy. Each line is marked by whoever builds it:
**B** = agentbody (body actions), **L** = agentlink (perception, scripts, tools), **B+L** = both.
Status lines (*Status (agentlink)*: DONE / PARTIAL / TODO + reason) are agentlink's own items, added 2026-12-04.

## Movement
- **B:** walk, run, jump, double jump (Cloud in a Bottle etc.), wings and rocket boots, dashes, grappling hooks.
- **B:** climb rope and chains, use platforms (drop through), open and close doors, swim (breath), lava handling.
- **B:** minecarts on rails, teleporters (wired), pylons, Magic Mirror, Recall, Wormhole to a teammate.
- **B:** avoid fall damage (Lucky Horseshoe, water), Gravitation Potion.
- **B:** get unstuck by mining or placing.
- **B+L:** go_to with clear reasons when there's no path.
  - *Status (agentlink):* PARTIAL: the link passes the body's refusal reason through (body_go_to / go_to script, which gives up with the reason after 3 refusals); the reasons themselves are the body's.

## Inventory
- **B:** 50 slots plus coins and ammo.
- **B:** favourite, trash, quick stack to nearby chests, deposit all, sort.
- **B:** equip armor, accessories, vanity and dyes.
- **B:** the three equipment loadouts (1.4).
- **B:** Piggy Bank, Safe, Defender's Forge, Void Bag.
- **B:** coin handling, coins dropped on softcore death and recovered.

## Using items
- **B:** any weapon the agent picks, with ammo choice: guns, bows, magic, summons, sentries, whips, thrown and rogue weapons, flails, yoyos, spears.
- **B:** tools: pickaxe, axe, hammer, drill, chainsaw.
- **B:** wands (Living Wood, Leaf), buckets and sponges (moving liquids).
- **B:** explosives: thrown dynamite, bombs and grenades, placed Explosives, boulders.
- **B:** consumables: every potion incl. buffs, food, Life Crystals, Mana Crystals, Life Fruit.
- **B:** boss and event summons, the Guide Voodoo Doll into lava.
- **B:** buff stations: Crystal Ball, Ammo Box, Sharpening Station, Bewitching Table, campfire, heart lantern.
- **B:** fishing: rod, bait, crates, quest fish.

## The world
- **B:** mine blocks and walls with real pick power.
- **B:** smash pots, Shadow Orbs and Crimson Hearts, and altars with a hammer.
- **B:** shake trees, cut grass for seeds, plant acorns and herbs, planter boxes, harvest.
- **B:** place blocks, walls, platforms, furniture, crafting stations, chests, beds (sets the spawn point — matters for respawn), torches, campfires, heart lanterns, a Hellforge.
- **B+L:** build an arena or bridge to a template.
  - *Status (agentlink):* DONE (link side): `build` script templates room / bridge / arena (platform rows, campfires and heart lanterns every N) / tiles (any template the agent writes); checks the bag first. Placing is the body's Place, untested with the real body here.
- **B:** wiring basics (switch, teleporter, trap). Later, nice to have.

## NPCs and the town
- **B+L:** build valid houses, use the housing query, assign rooms.
  - *Status (agentlink):* PARTIAL: `build_room` (frame, back wall, door, chair, table, torch) ends with the housing query; `housing_query` tool (on-screen spots only). Assigning a room to an NPC: TODO (needs a body action).
- **B:** talk to NPCs: the Guide's recipe help, the Nurse's heal (paid), Goblin Tinkerer reforges and combining accessories, Angler quests, all shops (buy and sell).
- **B:** buy pylons, use the Tax Collector, Party Girl events.
- **L:** NPC arrival conditions known through the wiki or the agent's own knowledge, not hard-coded hints.
  - *Status (agentlink):* DONE by design: no hints anywhere in status or scripts; the wiki is a run option (run_agent.sh WIKI=1).

## Information (what a player sees)
- **L:** the screen around the body: lit tiles, enemies, health bars on damaged enemies, dropped items, other players.
  - *Status (agentlink):* DONE: 120x68-tile screen, server-side light model (sky, light tiles, lava, carried torch, Underworld glow); notable tiles, enemies (HP % only when damaged), dropped items, agents / levies / players / townsfolk. Light is an estimate, not Terraria's engine (a headless server has none).
- **L:** sound cues as text: worms, enemies, bosses, the Voodoo Demon.
  - *Status (agentlink):* DONE (derived): enemies within 60 tiles not seen give a cue with direction and near/far (worm digging, wings, groans, roar, Voodoo Demon). INFERRED from NPC type, not from sound calls (a server plays none).
- **L:** the map the team has explored, and the minimap.
  - *Status (agentlink):* DONE: per-agent and team explored map (4x4 cells), remembered landmarks in status, `look what=map` (whole world) and `look what=minimap` (around the body).
- **L:** info accessories when worn: radar, Lifeform Analyzer, depth meter, compass, Metal Detector, watch.
  - *Status (agentlink):* DONE: from bag or worn (1.4 rule), incl. GPS / REK / Goblin Tech / PDA / Cell Phone / Shellphone; without a watch the time is a phase of day.
- **L:** the agent's own stats, buffs, defense, damage reduction, inventory and coins; time, moon phase, events, biome, depth.
  - *Status (agentlink):* DONE: biome is estimated from tile counts on screen (vanilla thresholds roughly); modded biomes are named by their mod only.
- **L:** a look tool: a picture of its screen or inventory.
  - *Status (agentlink):* PARTIAL: the screen is a PNG (map colours x light, marks for beings); the inventory is a text list, not a picture.

## Combat (the AI fights; the agent commands)
- **B+L:** Levy's combat AI aims and dodges.
  - *Status (agentlink):* DONE (link side): scripts suspend in fights and hand the body to the AI.
- **B+L:** the agent sets tactics:
  - *Status (agentlink):* PARTIAL: set_tactics maps stance / order / spread / hold fire onto the levy's orders; flee HP, heal_below, buff_potions, explosives (boss / crowd:N), sentries and summon run through the body's UseItem (TacticsRunner). TODO: range to keep, kite direction, focus target and weapon / ammo choice need hooks in Levy's combat AI (its kite constants are hard-coded); they are stored and reported as noted only.
  - range to keep, kite direction, focus target, flee HP
  - weapon and ammo choice
  - when to drink potions
  - when to throw explosives, place sentries or summon
- **L:** optional freeze-frame when hit hard or a boss appears.
  - *Status (agentlink):* DONE: LEVY_AGENT_PAUSE_ON=hp_low,boss_seen,... freezes the world until the agent acts or calls resume (timeout configurable); admin pause / step N / resume.

## Rules for real runs (no cheating)
- **L:** only the game tools; no shell, no commands, no world edits from outside, no live server state beyond the agent's tools.
  - *Status (agentlink):* DONE: per-agent token (one token = one body; admin controls refused), loopback only, run_agent.sh starts the session with --tools "" and only the levy MCP server in an empty folder. Not yet tried with a live Claude session.
- **L:** reading the wiki and a read-only copy of mod code is allowed.
  - *Status (agentlink):* PARTIAL: wiki via WIKI=1 (WebFetch/WebSearch). A read-only mod-code copy: TODO (would need a read-only file tool scoped to one folder).
- **L:** a separate "cheats allowed" run can hand them more.
  - *Status (agentlink):* TODO: no cheats tool set yet (the admin controls are the operator's, not an agent's).
