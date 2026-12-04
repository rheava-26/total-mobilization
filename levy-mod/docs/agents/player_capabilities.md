# Everything a Terraria player can do: the target for agent bodies

> **Status column (agentbody builder, 2026-12-04).** Each **B** line now ends with a status: **DONE** (built and seen working in the
> `[AgentBody]` lab: `levy-mod/tools/ship/agentbodylab.sh`), **BUILT** (code path exists, not yet exercised by a lab check),
> **PARTIAL** (some of it), **EXISTS** (Levy's levy brain already does it for every body), **TODO** (not built, with the reason).
> API: `Common/Agents/IAgentBody.cs`; implementation: `Common/Agents/Body/`. Gap numbers G1..G15 refer to `parliament/judgement.md` §4.

The goal is not "add the actions someone mentioned". An agent body should be able to do whatever a player can,
so the agent is free to invent its own strategy. Each line is marked by whoever builds it:
**B** = agentbody (body actions), **L** = agentlink (perception, scripts, tools), **B+L** = both.
Status lines (*Status (agentlink)*: DONE / PARTIAL / TODO + reason) are agentlink's own items, added 2026-12-04.

## Movement
- **B:** walk, run, jump, double jump (Cloud in a Bottle etc.), wings and rocket boots, dashes, grappling hooks. — **EXISTS** (the levy movement code steers every GoTo; jump height, wings, hooks and dashes come from the worn gear: vanilla dashType plus Calamity accessory dashes via `Compat/Calamity/CalamityDashes.cs`, e.g. Counter Scarf — dash speed only; a modded dash outside Calamity's DashID system gives nothing).
- **B:** climb rope and chains, use platforms (drop through), open and close doors, swim (breath), lava handling. — rope: **DONE** (`ClimbRope`, a kinematic climb on the rope column); platforms, doors (seen: the lab body walks through the house's doors), swimming, lava refusal: **EXISTS**. Lava *immunity* from Obsidian Skin / Lava Charm / Obsidian Skull / Molten Charm / Lava Waders: **DONE** (G5, `Parity/BodyLava.cs`; the route planner still treats lava as a wall for an immune body: **TODO**).
- **B:** minecarts on rails, teleporters (wired), pylons, Magic Mirror, Recall, Wormhole to a teammate. — Wormhole to another agent body: **DONE**; Recall: **DONE** (to the bed spawn, else the barracks, else the world spawn); Magic/Ice Mirror, Cell Phone, Shellphone: **BUILT** (same path); pylons, minecarts: **TODO** (a pylon teleport is a map-UI action on a client; Levy already follows the commander through pylons); wired teleporters via a lever: **BUILT** (`Interact` on the switch runs vanilla wiring). Pylons: **DONE** (`UsePylon`, `PylonList`: walks to the nearest pylon, vanilla's `HandleTeleportRequest` does the move, refusals name the town / danger / biome rule; lab-observed Victory to Underground pylon). Minecarts on rails: **TODO** (not built: needs vanilla's Minecart physics or a kinematic rail ride).
- **B:** avoid fall damage (Lucky Horseshoe, water), Gravitation Potion. — **DONE** for fall damage (the levy brain's, reading the dummy's `noFallDmg` / `slowFall`) and Featherfall (the body falls at a third of the fall speed, `Parity/BodyParity.cs`); **PARTIAL** for Gravitation: the flag reaches the body's perks (`BodyPerks.GravControl`), flipping gravity is a player's key press and is not built.
- **B:** get unstuck by mining or placing. — **DONE** (`DigTo`: stairs up, shafts down, two-wide passages; `BridgeTo`: platforms across a gap).
- **B+L:** go_to with clear reasons when there's no path. — body side **DONE** (`GoTo`/`GoNear` through the route planner; failures name the cause: solid goal, no floor and how deep, lava and where, a wall and its height vs the jump, a gap and its width, a long drop).
  - *Status (agentlink):* PARTIAL: the link passes the body's refusal reason through (body_go_to / go_to script, which gives up with the reason after 3 refusals); the reasons themselves are the body's.

## Inventory
- **B:** 50 slots plus coins and ammo. — **DONE** (`AgentInventory` on the record: 50 + 4 coin + 4 ammo slots in a player's layout, saved with the record; lent to the dummy Player for every action).
- **B:** favourite, trash, quick stack to nearby chests, deposit all, sort. — favourite, trash, sort: **DONE**; quick stack, deposit all: **BUILT** (`Inventory(op)`).
- **B:** equip armor, accessories, vanity and dyes. — armor, accessories, wings, boots, hook, weapon, sidearm, ammo: **DONE** (`Equip` moves the item into the levy's own gear, so stats and the combat AI use it); vanity and dyes: **PARTIAL** (stored, not drawn on the body). Accessory slots: an agent body has a player's (G8: 5 in Classic, 6 in Expert after a Demon Heart or in Master, 7 in Master after a Demon Heart; slot 31 of `Equip` is the seventh); a normal levy keeps its grade's.
- **B:** the three equipment loadouts (1.4). — **DONE** (`Inventory("loadout", n)` swaps armor, accessories, wings and boots; saved with the record).
- **B:** Piggy Bank, Safe, Defender's Forge, Void Bag. — Piggy Bank: **DONE** (placed on a bench, opened as chest index -2: put and take; it is the agent's own, saved with its record); Safe, Defender's Forge, Void Vault (-3..-5): **BUILT** (same path); Money Trough / Void Bag items: **TODO**. Money Trough (anywhere Piggy Bank) and Void Bag (anywhere Void Vault; overflow of a full bag goes into it): **DONE** (lab-observed trough; the Void Bag overflow is INFERRED from the code, not observed).
- **B:** coin handling, coins dropped on softcore death and recovered. — **DONE** (coins buy and sell; a softcore death drops half the coins where the body fell, mediumcore/hardcore the whole bag; walking over them picks them up).

## Using items
- **B:** any weapon the agent picks, with ammo choice: guns, bows, magic, summons, sentries, whips, thrown and rogue weapons, flails, yoyos, spears. — **DONE** for the combat AI's weapon (`Equip` to -1/-2/-4: the levy fights with it, every family Levy supports); direct one-off use (`UseItem` with a target) runs vanilla's ItemCheck: **BUILT**.
- **B:** tools: pickaxe, axe, hammer, drill, chainsaw. — pickaxe and hammer-on-wall: **DONE** (real ItemCheck swings, real pick power: Hellstone with copper is refused naming 65); axe: **BUILT**; drills/chainsaws (channelled): **BUILT**, untested.
- **B:** wands (Living Wood, Leaf), buckets and sponges (moving liquids). — **BUILT** (Place / UseItem through ItemCheck), untested.
- **B:** explosives: thrown dynamite, bombs and grenades, placed Explosives, boulders. — thrown Dynamite: **DONE** (hits a Target Dummy, breaks blocks, hurts its own thrower in the blast, never another levy or a player); bombs/grenades: **BUILT** (same path); Boulder crafted at a Heavy Work Bench and placed: **DONE**; Explosives block: **BUILT** (Place). Fuse-lead aim (G13): **DONE** (a slow fuse thrown at a moving enemy is aimed where it will be; lab-observed grenades 1.1 vs 8.9 tiles miss).
- **B:** consumables: every potion incl. buffs, food, Life Crystals, Mana Crystals, Life Fruit. — Ironskin, Mana Crystal, Life Crystal (with the max refusal), Recall: **DONE**; every potion and food buff now runs through vanilla's own `Player.UpdateBuffs` on the body (**G6, DONE**: 27 vanilla potions and foods checked against a real Player, Calamity's Bounding, Soaring, Zen, Zerg and Calcium; perception buffs become `BodyPerks` flags).
- **B:** boss and event summons, the Guide Voodoo Doll into lava. — **BUILT** (summons via ItemCheck on the dummy; the doll is thrown as a world item toward a target), not lab-tested (would start a boss). Bosses spawned this way target agent bodies (G1: **DONE**, parity bridge, lab-seen); the Guide Voodoo Doll in lava calls `NPC.SpawnWOF`, which now sees the bodies (**DONE** for SpawnWOF placement; the doll item's own lava burn: INFERRED, same call).
- **B:** buff stations: Crystal Ball, Ammo Box, Sharpening Station, Bewitching Table, campfire, heart lantern. — campfire / heart lantern / station buffs: **EXISTS** (StationBuffSystem); right-clicking a station: **DONE** (`Interact`: vanilla Player.TileInteractionsCheck; a Crystal Ball's Clairvoyance lands on the body). Doors, levers, a mod tile's RightClick: **BUILT** (same call).
- **B:** fishing: rod, bait, crates, quest fish. — **DONE** (G10: `Fish`, `Cast`, `ReelIn` with the real vanilla bobber: the body's own pond search, cast aim, bite roll, reel and catch into the bag, crates and quest fish; lab-observed 2 catches incl. a crate; opening crates is **BUILT**).

## The world
- **B:** mine blocks and walls with real pick power. — **DONE** (lab: a 15-column tunnel through stone and copper ore, 45 blocks, all through vanilla ItemCheck; ore and stone picked up).
- **B:** smash pots, Shadow Orbs and Crimson Hearts, and altars with a hammer. — **BUILT** (`Mine` picks the right tool kind; altars refused before Hardmode / under 80 hammer with the reason), untested. Mining furniture (a chair, a bed): **DONE**.
- **B:** shake trees, cut grass for seeds, plant acorns and herbs, planter boxes, harvest. — chopping (axe) and planting (Place): **BUILT**; shaking trees: **DONE** (`ShakeTree` calls vanilla's shake at the trunk; one shake per tree a day), `CutPlant` and `Harvest` (pickaxe or sword; a bloomed herb only), `Plant` (seeds onto planter boxes): **DONE** (lab-observed; the bloom was set by the lab).
- **B:** place blocks, walls, platforms, furniture, crafting stations, chests, beds (sets the spawn point — matters for respawn), torches, campfires, heart lanterns, a Hellforge. — **DONE** (lab: a 14x6 house of wood blocks, 48 walls, two doors, table, chair, torch that vanilla's housing check accepts; a bed that sets the spawn (Player.CheckSpawn rule); work bench, heavy work bench, boulder, target dummy). A dead agent body with a valid bed spawn respawns at its bed: **BUILT**.
- **B+L:** build an arena or bridge to a template.
  - *Status (agentlink):* DONE (link side): `build` script templates room / bridge / arena (platform rows, campfires and heart lanterns every N) / tiles (any template the agent writes); checks the bag first. Placing is the body's Place, untested with the real body here.
- **B:** wiring basics (switch, teleporter, trap). Later, nice to have. — flipping a switch/lever: **BUILT** (`Interact`); placing and cutting wire (`PlaceWire`, `CutWire`, wrenches and cutter from the bag) and actuators (`Actuate`): **DONE** (lab-observed).

## NPCs and the town
- **B+L:** build valid houses, use the housing query, assign rooms. — building: **DONE**; housing query: **DONE** (`HousingQuery`: vanilla StartRoomCheck + RoomNeeds, names what is missing; note: a bed counts as the chair in 1.4); assigning a town NPC a room: **TODO**. Assign a room: **DONE** (`AssignRoom`: the housing query names what is missing; vanilla's moveRoom answered nothing on the server, so the home is set on the room floor: lab-observed).
  - *Status (agentlink):* PARTIAL: `build_room` (frame, back wall, door, chair, table, torch) ends with the housing query; `housing_query` tool (on-screen spots only). Assigning a room to an NPC: TODO (needs a body action).
- **B:** talk to NPCs: the Guide's recipe help, the Nurse's heal (paid), Goblin Tinkerer reforges and combining accessories, Angler quests, all shops (buy and sell). — shops buy and sell: **DONE** (a Minishark bought from the Arms Dealer with its own coins, happiness pricing); Nurse heal: **DONE** (paid from its own coins; price is base life x boss-progress multipliers, a simplification of vanilla's); reforge: **BUILT**; Angler, Guide help: **TODO**. Angler quests: **DONE** (`AnglerQuest`: reads the quest, turns the fish in for vanilla's `GetAnglerReward`, one a day); Guide recipe lookup: **DONE** (`GuideLookup`).
- **B:** buy pylons, use the Tax Collector, Party Girl events. — buying a pylon: **BUILT** (any shop item); Tax Collector: **DONE** (`CollectTaxes`; taxes accrue per body since a server never runs a levy's player update); Party: **DONE** as the Party Center toggle (`StartParty`; the Party Girl does not start parties in vanilla).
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
- **B+L:** Levy's combat AI aims and dodges. — **EXISTS** (the agent body keeps fighting: actions run beside the brain; an agent's item use has its own use state, separate from the combat AI's).
  - *Status (agentlink):* DONE (link side): scripts suspend in fights and hand the body to the AI.
- **B+L:** the agent sets tactics: Hooks the brain reads: **DONE** (`KeepRange`, `Kite`, `Focus`, `FightWith` on the body; `set_tactics` range / kite / focus / weapon / ammo wired; unset = the code the combat AI always ran).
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

## Parity bridges: the world sees an agent body as a player (parityworld builder, 2026-12-04)
Folder `Common/Agents/Parity/`. One rule for every bridge: gated by `AgentMode.On`, inert (no per-tick work, no lend, no scan) with agent mode off, and a normal levy is never touched. Gap numbers G1..G15 are `parliament/judgement.md` §4. Lab: `[ParityWorld]` (`Common/Testing/ParityWorldLab.cs`, `tools/ship/parityworldlab.sh van|cal|off`); every result line is labelled OBSERVED (the world did it) or INFERRED (read from the code, not run).

| Bridge | Gap | What it mirrors (vanilla / Calamity) | Status |
|---|---|---|---|
| `ParityTargeting` | G1 | the first-kill-is-solo rule in `EnemyTargeting.BossAllowlisted` stays for normal levies; for an agent body `BossOpen` lifts it and `AgentsOnly` offers an unbeaten boss (and its parts and minions) only to agent bodies | **DONE**, OBSERVED (undowned Eye of Cthulhu picks the agent body, ignores a normal levy beside it) |
| `ParityBiomes` | G4 | vanilla `Player.UpdateBiomes` (zones, height bands, wall zones, tower and Old One's Army zones; the non-visual part) + `SceneMetrics.ScanAndExportToMain` on a private scene centred on the body + tML `BiomeLoader.UpdateBiomes` (every `ModBiome.IsBiomeActive`, so Calamity's Brimstone Crag, Sunken Sea, Abyss) instead of `BiomeMirror` copying the commander | **DONE**, OBSERVED (Crimson, Corruption, Underworld height; The Cauldron x0.2 mana in the Underworld, 30 to 6; Brimstone Crags from 540 slag tiles). Searing Lava (`ZoneCalamity && lavaWet`), the Perforator / Hive Mind despawn read: INFERRED (same flags) |
| `ParityLend` (spawns) | G2 | `NPC.SpawnNPC`: the live agent bodies' dummies stand in free `Main.player` slots for the pass (skipping a body within 2000 px of a real player or another lent body); zones, caps, `enemySpawns` (Battle), `calmed`, Calamity `EditSpawnRate` (Zerg, Chaos Candle, Rev rates) | **DONE**, OBSERVED (Underworld: body vs commander at the same spot, ratio 1.0; no doubling beside the commander; Battle x2.2, Calm x0.9, Zerg x3.2; a normal levy: none). Sky, Blood Moon, Crimson cysts, Water Candle: INFERRED (same pass) |
| `ParityLend` (`CheckActive`) | G2 | `NPC.CheckActive` (keeps an enemy alive and counts `nearbyActiveNPCs` near a body), only for an NPC with a body within 5000 px | DONE, OBSERVED (cost lab) |
| `ParityLend` (world checks) | G3 | `Main.UpdateTime` (Deerclops spawn loop, town NPC move-in), `Main.CanStartInvasion` / `StartInvasion`, `Main.AnyPlayerReadyToFightKingSlime`, `NPC.SpawnAllowed_Demolitionist / ArmsDealer / DyeTrader / Nurse / Merchant`, with the body's bag, banks and max life lent too | **DONE**, OBSERVED (Nurse by max life, Arms Dealer by Musket + balls, Demolitionist by grenades, Goblin Army by life crystals, Dungeon Guardian spawns for a body in the dungeon before Skeletron). King Slime readiness (`statDefense > 8`): INFERRED |
| `ParityWall` | G1, G12, Wall | vanilla `Player.WOFTongue` (Horrified buff 37, tongue buff 38, hurt inside the wall, kill beyond 3000 px or at the world edge; the server never runs it), the tongue pull in `Player.Update` (11 px/tick, 22 in Expert scaled by wall speed), `NPC.TargetClosest_WOF` (Horrified only, Manhattan distance minus `aggro`), `NPC.SpawnWOF`; Calamity `WallOfFleshAI` reads `Main.player[NPC.target]` so the body's dummy stands in slot 255 for the wall's AI | **DONE**, OBSERVED (SpawnWOF for a body places the wall 1213 px away; Horrified; mouth on the body; aggro decides between two bodies and Flesh Knuckles give +400; tongued and pulled 1424 to 608 px in 90 ticks; far-tongued body dies; hit inside the wall about once per 40 ticks). Calamity, in Revengeance (Calamity's override only exists there): tank within 640 px 2.1 px/tick vs 5.3 px/tick at 1500 px; enrage after 553 ticks beyond 960 px |

Not bridged (listed so nothing is assumed): `NPC.AnyoneNearCultists` (Lunatic Cultist gathering), `NPC.GetActivePlayerCount` (boss health scaling: owned by G9), per-player loot (`DropItemInstanced`), `Player.FindClosest` readers other than the swap's own, boss event projectiles that pick a player themselves (`EventProjectileAim`), a body that holds a Water or Peace Candle (read from the lent selected slot only when the candle is the held item), Calamity's boss despawn reads of other zones.

## Body: extras found on the way (status)
- **Treasure bags per body (G7):** **DONE** — in Expert/Master each living agent body that fought a boss (the boss rule's engaged list, or within 150 tiles) gets its own bag; `UseItem` on a bag/crate opens it through vanilla's own container code and the loot is reserved for the opener for 3 s.
- **Chest-in-use locks:** **DONE** (another agent holding a chest, or a real player with it open, is refused with who has it). Locked Gold/Shadow chests open with the key in the bag: **BUILT**.
- **Crafting as a player:** **DONE** (stations within Player.AdjTiles range of the body, materials from the bag plus the chest it holds open, Recipe.Create; refusals name the missing station and the missing ingredient counts).
- **Explosive rules:** the thrower is hurt by its own blast; other agents/levies/players are never hurt (PvP-off).
- **Boss HP, army vs players (G9):** **DONE** — config `AgentBossHpPlayers` (default off, boss HP unchanged). On, the active-player count used by boss scaling includes the agent bodies (Expert King Slime lifeMax 2800 with the army, 9618 with 4 agents counted).
- **Mana per body (G11):** **DONE** — each agent body has its own mana pool; Last Prism, Magic Missile and The Cauldron spend the body's mana, never the commander's.
- **Summoner penalty (G14):** **DONE (no fix needed)** — the penalty reads the dummy's HeldItem, which is the weapon in hand (a lent pickaxe during an action gives none). Levy minion hits never pass `ModifyHitNPCWithProj`, so levies are never mis-penalised.
- **Calamity Rage, Adrenaline, on-hit procs, Trinket of Chi (G15):** **DONE** — meters run every tick for agent bodies, Rage Mode and Adrenaline fire, Protolith/Batholith/Aerospec procs trigger, Chi regen is shared with the commander and the commander's other levies.

## Parity bridges
A layer in `Common/Agents/Parity/` that gives an agent body what a real Player has. It is gated by agent mode (`BodyParity.On`) and is inert otherwise: normal levies run the old code paths, and with agent mode off nothing in it runs. Lab: `LEVY_PARITYBODY_LAB=1`, `tools/ship/paritybodylab.sh [vanilla|cal|perfoff]`.

### Body
- **G6 potions and buffs:** every buff goes through the real `Player.UpdateBuffs` on the dummy; 27 vanilla potions/foods and 5 Calamity potions give the same deltas as a real Player.
- **G5 lava and fire:** Obsidian Skin, Lava Charm (420 frames, refills out of lava), Lava Waders, Molten/Obsidian gear, Hellstone fireWalk, Searing Lava and Flame-Licked Shell. TODO: the route planner still treats lava as a wall for an immune body.
- **G8 accessory slots:** 5/5/5/6/6/7 in Classic/Expert/Master with and without a Demon Heart, same as a real Player; slot 31 is the seventh.
- **Featherfall:** the fall speed cap is applied (10 px/tick bare, 3.33 with the potion). Gravitation is a flag only.
- **Perception flags** (`BodyParity.Perks(levyId)`): Spelunker, Hunter, Dangersense, NightOwl, Shine, BiomeSight, Gills, WaterWalking, Battle, Calm, Zen, Zerg, SlowFall, GravControl, LavaImmune, FireWalk.
- **Cost:** 10 bodies x 10 buffs, layer on vs off: median difference within noise (about 0.0005 ms per body per tick); zero with agent mode off. Agent bodies with live meters, modded gear or Calamity run the exact gear frame every tick (no GearApprox, dormancy or cache).

## What changes if the body becomes a real server-side Player
The agent layer was written against the dummy Player, so most of it carries over:
- **Carries over as is:** the action machine (`AgentBody`, actions, reasons), `AgentInventory` (it already has a player's layout; it would *be* `Player.inventory/bank*`), ItemCheck-driven mining, placing, item use, crafting (`Recipe.FindRecipes`/`Create`), shop buy/sell (`Player.BuyItem/SellItem`), bag opening, chest locks, reasons text.
- **Goes away / simplifies:** `AgentFrame`'s lending of the inventory and use state to the dummy (a real Player owns them); the hand-made pickup sweep (vanilla `GrabItems`); the hand-made potion/buff transfer (`AgentDrink`: a real Player gets every buff, fixing G6); the self-blast rule (vanilla `BombsHurtPlayers`); the Target-Dummy/never-target exceptions and the blast-guard exception (a real player's projectiles are not npcProj); per-body boss bags (vanilla instancing); bed respawn (vanilla `Player.Spawn`); the Wormhole/Recall/Mirror special cases.
- **Needs re-plumbing:** movement (`SoldierNPC.Agent_Think` / `Agent_Hold` steer an NPC body; a Player body needs the brain to drive `controlLeft/Right/Jump` instead), Equip (writes the levy's `SoldierGear`; would write `Player.armor`), and the death hook in `RosterSystem.OnBodyDied`.
