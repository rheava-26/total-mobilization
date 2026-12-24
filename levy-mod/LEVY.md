# Levy: current reference

Dated **2026-12-21**. It describes **Levy 3.1.27** (shipped 2026-12-10; **3.1.28** shipped 2026-12-22, summarised in section 5 and documented in `tools/agents/MOVEMENT_AUDIT.md`, `OVERLAP_AUDIT.md` and `RC328.md`), **Mechanization 0.10.14** and **Warbands 0.6.2**, as built from the integration branch `worktree-levy-stardust` (tip `e1358fd`; every commit since 3.1.27 is a ROADMAP edit). It was written by reading the code, `ROADMAP.md`, the docs under `levy-mod/` and the git log. Where a doc and the code disagree, the code wins. "(unverified)" marks what could not be checked. Section 8 ages fastest. To change this file, verify against the code first and keep the date and version line current.

Read in this order: this file; `levy-mod/NORTH_STAR.md` (Eve's standing rules); the top ~800 lines of `ROADMAP.md` (the newest Levy work, despite the file's "TOTAL MOBILIZATION" title); then the doc for your area (index in `levy-mod/README.md`).

---

## 0. Things that mislead agents (read first)

- **No current build is committed.** A stale v0.7.0 `levy-mod/Levy.tmod` from 2026-10-16 sat here until 2026-12-21 and misled agents; it was removed. Shipped builds go to Eve directly and are not committed.
- **October documents.** `Levy/README.md` (titled "v0.1"), `Levy/PLAN.md`, `Levy/TESTING.md`, `Levy/PLAYTEST.md` and `Levy/AGENT_BRIEF.md` come from the first build week (10-14 to 10-15). PLAN.md §4-§5 still describe roughly how a levy body works, but many numbers, rules and file lists have changed. AGENT_BRIEF's paths (`./levy`, `/home/user/tml-src`, `/home/user/tools/compile.sh`) don't exist.
- **`Levy/description.txt`** (the in-game mod description) gives the old Barracks recipe (30 wood, 10 bars, a banner). The real recipe is 20 wood and 5 iron or lead bars.
- **`ROADMAP.md` holds both games.** Levy entries start in October. The newest are near the top, but the file is not strictly sorted: the 3.1.4 to 3.1.12 ship lines sit below 3.1.27. Grep for `✅✅` and `SHIPPED`.
- **Two defaults the North Star gets wrong.**
  - Fall damage: ordinary levies take none by default (`SoldiersTakeFallDamage` defaults to false, Eve 12-21). Agent bodies always take full fall damage, whatever the setting says (`SoldierNPC.AgentFallDamageEnabled`); only the harness override `FallDamageOverride` changes that.
  - Wage mutiny: NORTH_STAR §7 says it is on by default (Eve, 11-06), but `LevyConfig.WageMutiny` has defaulted to **false** since it was added (10-21), and no commit changed it. This is unresolved: ask Eve before changing either the code or the doc.
- **Words.** "Soldier" is the code's word for every Levy body. The player-facing names are more specific:
  - **levy / Regular**: a named, paid soldier who follows the player;
  - **militia**: a town's base-defence conscripts, a separate pool;
  - **officer**: a conscripted town NPC;
  - **agent**: a levy body driven by a Claude session.
  Eve is strict that militia are not levies.

---

## 1. What Levy is

Levy is a tModLoader content mod for Terraria 1.4.4, made by Eve (designer, not a coder) with Claude agents doing all the code. Her vision, from the North Star: you collect thousands of weapons but can wield only one, so you hand the whole arsenal to NPCs who fire it. You build a Barracks in a town and an Armory beside it, dump your unused loot into the Armory, and enlist **levies**: named AI soldiers, drawn with the player renderer, who arm themselves from the Armory and follow you. They use the real items by a player's rules. That means any weapon, armour, accessory, hook, wing, potion and set bonus a player can use, with player-rule damage, hit immunity, regen, potion sickness and fall damage. Levies are deliberately weak one by one: Eve wants to stay the strongest unit, at roughly 5-8 times a levy's DPS. They die and respawn, cost wages, complain and banter, and get stronger as the world progresses.

Around that core the mod adds:
- a settlement economy: treasury, wages, manpower, a militia, recruiting;
- officers conscripted from the town NPCs;
- the Armory's rules, logistics (crafting, buying and selling orders), reforging and vanity;
- boss rules for fighting with an army;
- observation tools and a fight recorder;
- deep compatibility with Calamity, Wrath of the Gods, Thorium and Magic Storage.

Since 3.1.15 Levy also carries **agent mode**: Claude models play Terraria as levy bodies through an HTTP/MCP link (section 4).

Two companion mods live in this repo. Both are built against Levy (`modReferences = Levy`), and Eve installs all three together:
- **Mechanization 0.10.14** (`mechanization-mod/`) is the machines.
  - The **Combat Drone** item places a drone that patrols 36 tiles to either side. It mounts the best spare ranged weapon from an Armory within 240 tiles and fires that weapon's real shots, or a plain bullet with no weapon.
  - The **Automatic Turret** works the same way from a fixed spot.
  - The **Armory Relay** links turrets and drones within 50 tiles to an Armory anywhere in the world or on the pylon network.
  - Barracks garrison drones (a spare ranged or magic weapon each) are unlocked by *A Guide to Engineering*. A keybind recalls and launches drones.
  - Settings:
    - by default drones and turrets hold fire on a boss you have never beaten ("fire on bosses you haven't beaten", off);
    - machines stand down during boss fights (off);
    - machines sleep when no player is near (on).
  - Vehicles were planned and never built. Eve's art brief is sci-fi concept art in Terraria's style, with covered side rotors.
- **Warbands 0.6.2** (`warbands-mod/`) is hostile levy bands. They run Levy's own soldier brain on the enemy side: `BandLevyNPC : SoldierNPC`, through the seams marked `HOSTILE SEAM` in Levy, all listed in `warbands-mod/SEAMS.md`.
  - **20 biome band types**, each with a Work Bench summoning item.
  - **Natural bands**: 12% per minute per player once the world is past the Eater of Worlds or Brain of Cthulhu (configurable); 90% start neutral; none during boss fights.
  - **Event bands**: Goblin Skirmishers, Pirate Boarders, Sandstorm Mages and a Slime Rain ninja clan.
  - Bounty notices are turned in at a Barracks.
  - Members have morale, carry Recall potions, hunt the player within 300 tiles, and dodge.
  - Speech bubbles come from an editable `Dialogue.txt`.
  - Cultist Archers stay vanilla unless the opt-in "Cultist Archer band" is on. Details: `warbands-mod/README.md`.

---

## 2. Player-facing systems

The in-game **Field Manual** is the best player-side summary. New characters start with one, and it is also crafted from 5 wood at a Work Bench. Its pages live in `Levy/Localization/en-US_Mods.Levy.Guide.hjson`, about 45 pages ordered by `Common/UI/GuidePages.cs`. Eve's rule: any builder who changes a player-facing mechanic updates the manual in the same change.

### 2.1 Settlements, Barracks and manpower
- **Barracks**: 20 wood and 5 iron or lead bars at a Work Bench.
  - It is a settlement: town NPCs housed within 120 tiles belong to it.
  - Right-click opens the Barracks panel: treasury, roster cards, enlisting, orders, Officers, Setup, militia.
- **Manpower**: each housed town NPC adds 15 to a pool (config `ManpowerPerTownNpc`; 25 with *A Guide to Conscription*).
  - Every Barracks near a pylon shares one pool across the pylon network, capped at 300 (`ManpowerCap`). A Barracks off the network keeps its own uncapped pool.
  - Manpower regrows at dawn. A daily **Recruiting drive** refills it for coins.
  - (The manual's Militia page still says 9 per NPC; the code says 15.)
- **Recruitment Office**: an Enchanted Sundial, 20 wood, 8 bars and 6 silk.
  - Right-click it for an instant rush drive at 4 times the daily wage per recruit; the price doubles with each rush drive since dawn.
  - Each Office rests for a day after a drive. Build as many as you like.
- **Logistical Center**: 4 chests and 12 bars at an anvil. It adds 250 slots to the nearest Armory within 40 tiles.
- **Patrol Banner** (2 wood, 1 silk) marks a patrol line. **Holding Banner** (8 wood, 3 silk) is the anchor for the "Hold the banners" order: soldiers within 5 tiles of it gain 12 defence and take 20% less damage.

### 2.2 Regulars: grades, command points, pay, reserve
- **Grades and their command-point costs**: Levy 1, Man-at-Arms 2, Champion 3. All grades are open from the start. Promote pays the difference; Demote refunds nothing.
  - Aim spread: Levy 6°, Man-at-Arms 3°, Champion 1°.
  - Accessory slots: Levy 1, Man-at-Arms 3, Champion 5, plus one each with *A Guide to Expertise*.
- **Command points cap the army.**
  - Defaults: 14 at the start, 28 by the end of pre-Hardmode, 34 by Moon Lord, 40 after the last boss, 60 at most.
  - Pre-Hardmode growth follows boss progress, using Boss Checklist positions when it is installed, so extra modded bosses don't slow it.
  - Set the counts with `/levysetup` or the config.
- **Wages and treasury.**
  - Enlisting costs a muster fee worth 5 days' wage.
  - Wages are paid at dawn from the Barracks treasury: a Levy earns 10 silver a day at the start, a Man-at-Arms 3 times that and a Champion 7 times. Wages rise with progress.
  - Return to barracks halves a wage; Reserve removes it. Hazard pay (once a day) cuts fear by 25% until dawn.
  - Idle or following soldiers collect coins and items within 6 tiles and carry them home (config `Spoils`).
- **Unpaid Regulars.** After 2 unpaid days a Regular may desert (25%, then 50% each dawn), and his kit returns to the Armory. With **Wage mutiny** on, unpaid Regulars refuse orders, rob townsfolk and attack you until paid (see section 0 for its default).
- **Reserve** takes a Regular off duty, with no wage and no command points, and keeps his gear. Up to 100 can wait in reserve. "Stand down all" and "Remobilize all" move everyone.
- **Active army size** (off by default; 30 suggested) fields only that many Regulars at once. A fallen soldier is replaced from reserve at once. The lag notes offer to set it.
- **Growth.** A Regular who survives 3 boss fights can become a Veteran: aim 40% truer and less fear. At most a quarter of the army can be Veterans.
  - Life Crystals, Life Fruit and Mana Crystals are fed per Regular, or automatically from the Armory (config). Life is capped at 500 and mana at 200, both following the vanilla player curve.
  - Fallen Stars can become Mana Crystals for mages (config).
- A fallen Regular **respawns after 60 seconds** at his Barracks. Each Regular has a temperament (Greenhorn, Sellsword, Zealot, Cynic), which flavours his lines.

### 2.3 Militia
- The War Horn's right-click near a Barracks (or `P` within 120 tiles) calls up the town's militia. Right-click again to stand them down.
- A town needs 2 town NPCs to raise a militia. Up to 10 are on the field at once (`MilitiaFieldCap`). They arm from the Armory, cost a small fee per head, and each one who falls uses 1 manpower.
- **Auto-muster** (on) calls them for invasions, the Blood Moon, eclipses and boss fights, and stands them down after. A config turns the boss-fight part off.
- Event and progression books raise militia aim, life and mana (2.14).

### 2.4 Orders and commands
- **Ways to give orders:**
  - **War Horn** (5 wood, 1 bar): left-click opens the orders radial; right-click raises the militia.
  - **Command Radio** (8 bars, 10 wood, 5 wire): from anywhere in your pack, orders and Rally reach every Regular in the world, and Shift+double-click on the map sends the army there.
  - Hotkeys, which need no item: Y follow, U hold, I return, O hold fire, P mobilize, K rally, N army overview.
  - Horn, radial and keys reach Regulars within 150 tiles. Farther Regulars say they could not hear.
  - The Barracks panel orders everyone, or one Regular, from any distance.
- **Movement orders.**
  - Follow me: ranks; fight within 30 tiles; catch-up teleport when more than 60 tiles away and out of sight.
  - Hold here.
  - Hold the banners.
  - Return to barracks.
  - Patrol between two Patrol Banners.
  - Send to map point: needs *A Guide to Autonomy*; double-click the full map.
- **Hunting orders.**
  - Search & destroy: roams up to 120 tiles from its anchor.
  - Free rein: fully autonomous within the Free Rein range (config, default 200 tiles); never teleports; off-duty pastimes (kites, marshmallows, drinks, sleep).
  - Regroup & engage: hunts, goes free-rein inside a boss fight, and respawns beside you.
- **Fire, ranks and focus.**
  - Hold fire / Fire at will, which also covers summons and officers.
  - Ranks cycle Spread out → Close up → Normal.
  - Focus attack: click an enemy, critter or spot.
  - Re-arm: return all kit and redraw.
  - Show names.
- **Rally** (`K`, once a minute) steadies shaken and routed Regulars within 30 tiles, or everyone with the Radio.
- **If you die** while a boss you have beaten is near, Regulars on Follow hold and keep fighting it. Otherwise they walk home until you respawn.

### 2.5 The Armory
- **Building and range.** 20 bars and a chest. It holds **1000 slots** (+250 per Logistical Center). It arms the soldiers of every Barracks within 120 tiles, best gear first. Armories in a pylon settlement pool their stock.
- **Tabs: Items, Rules, Vanity, Logistics.**
  - **Items**: storage, optional issue rows (a weapon rack, armour sets, ammo, potions), Deposit junk, Loot all, Sort, filters. Hovering a weapon shows its class and rank. An item a soldier carries shows as "in use"; click it to take it back.
  - **Rules**: class balance (how many levies per class), category rules (Include, Limit, At least, Only, Order, Prefer, Weight), item lists (never or only), and per-item rank overrides (Auto, Set, Never use, Prefer). Re-arm deals the army again at once; otherwise levies drift to new rules a few at a time.
  - **Vanity**: sets with dyes for everyone, a class or named levies. Looks only.
  - **Logistics**: crafting orders at stations within 30 tiles, which can buy missing materials up to a budget; a craft browser; Buy (including standing buys) and Sell from shopkeepers in reach; Shimmer back; To storage; Clear out below a tier (sell or decraft); a Storage page for what the army can't use; Find (with the Seeker potion).
- **Weapon ranking** (config) decides "best".
  - **Balanced** (default): sell price, lowered for weapons far behind your progress, raised for recent additions.
  - The alternatives are sell price, sell price plus materials, and damage.
  - Found weapons rank slightly above crafted ones. A "skip weapons that barely hurt armoured enemies" option is off by default.
- **Autosell**: point at an item and switch Sell on; copies above a kept number sell within seconds, into the treasury.
- **Reforge panel**: by weapon set and target modifier, paid from the treasury, with a spending cap.
- **Block-breaking consent** (Eve, 11-16).
  - Soldiers never break blocks or change the world until you allow it.
  - Depositing a weapon that breaks blocks, moves liquid or changes biomes opens Confirm/Cancel. Confirm is saved per world per weapon and synced to every client.
  - Tools (pick, axe, hammer, drill) are never issued as weapons.
- **Magic Storage**: the **Armory Heart** joins an Armory to a network (section 3).

### 2.6 Gear and loadouts
- **The rule: a levy uses an item the way a player would.**
  - Weapons: swords, spears, guns, bows, magic, whips, boomerangs, yoyos, flails, summon staves, sentries, held and channelled weapons, and thrown weapons. Levies charge charge weapons and switch alt-fire modes.
  - Shots go through the game's own shooting code inside an "owner frame" (6.3), so special effects, on-hit procs and set bonuses fire, and weapon effects start at the levy.
  - A few modded weapons that still don't work from a levy are stopgapped as unusable and tracked in the ROADMAP.
- **Slots on a levy:**
  - a weapon;
  - a class-matched sidearm (no off-class sidearm after Moon Lord);
  - a sentry staff and a minion staff (summoners lead with a whip; other classes carry at most one summon item);
  - head, body and legs;
  - accessories by grade;
  - Wings and Boots slots (since 2.0.65);
  - the best grappling hook;
  - a camera slot (GoPro only);
  - an ammo pouch holding one kind;
  - thrown stacks;
  - healing or mana potions from the Armory's first potion slot.
  Buff potions come only from the Armory's buff slots and apply to the whole army.
- **Classes** are melee, ranged, magic and summon, plus rogue (Calamity) and bard and healer (Thorium).
  - Armour follows the levy's weapon class when the Armory has some within 3 tiers of its best (config).
  - Class accessories go to their class first.
  - Levies prefer complete matching sets so the set bonus works, and they use key-started set abilities such as the God Slayer and Solar Flare dashes and the Forbidden storm.
- **Upgrades.** Soldiers swap to clearly better stocked gear, worst kit first, and return the old piece. A per-levy "Lock Loadout" skips this.

### 2.7 Combat behaviour
- **Movement in a fight.** Ranged levies keep their standoff and melee levies commit. All of them use double jumps, wings, dashes, hooks and wall climbs opportunistically. Eve: "line fighting is valid and good"; mobility is a tool, not a mandate.
- **Dodging and positioning:**
  - a threat-field dodge reads hostile shots and bodies;
  - worm dodge and worm spread;
  - levies cross boss charge lanes rather than running along them;
  - a decoy run for a targeted levy;
  - formation spread and ring formation;
  - platform rows when following.
- **Accuracy.** Aim error depends on grade, Veteran status, fear, drink and the "Levy aim accuracy" config. With Calamity Revengeance on, levies get their own Rage and Adrenaline.
- **Being targeted.**
  - Allowlisted enemy AIs chase the nearest soldier as they would a player (the slot-255 stand-in, 6.3).
  - Hostile projectiles hit levies, and so do boss minions and multi-part bosses.
  - **Formation defence** (on): each steady levy within 15 tiles cuts a levy's damage taken by 2%, up to 20%.
- **Doors.** A door custodian closes the doors levies and officers open.

### 2.8 Bosses and the army
- **Bosses target soldiers** (on): a boss you have already beaten chases the nearest soldier; a first kill stays solo.
- **Bosses punish soldiers** (on): shots and dashes go at soldiers who get close or hurt them.
- **Boss life from army strength** (1 = normal).
  - Each soldier who damages a boss adds 2% of its base life per command point, times his gear strength: 1 for gear of the boss's stage, about 2 for gear 3 tiers ahead, about 0.5 for 3 tiers behind.
  - The cap follows progress, from 80% before Hardmode to 400% after Yharon.
  - Parts that share life (worms, Ares's arms, the Exo Twins) gain the same share. The fight report states the life added.
- **Bosses adapt to armies** (off) is a prototype in which Calamity's Exo Mechs aim at the army.
- **After you lose:** a boss leaves a lost fight as it would without levies, but a boss you have beaten fights on while a levy is within 200 tiles.
- **Who bosses aim at:** never machines. Draedon always targets the real player, so the mech choice still works.
- **Boss lines.** With 3 or more standing Regulars, Calamity's Supreme Calamitas lines are swapped for army versions (`Localization/en-US_Mods.Levy.BossLines.hjson`). Eve approved them, and the rematch lines are her own text. Draedon still speaks Calamity's originals (`BossLines.DraedonHeld`) until Eve writes his army lines; his first meeting is meant to stay original. "Boss lines acknowledge your army" and "Show the original boss line too" are settings.
- **Spectator potion** (20 min): enemies ignore you and your weapons stop.
  - It is a bet: cancelling it in a boss fight, losing the whole army with no manpower left, or the boss leaving while your army stands kills you.
  - With *A Guide to Autonomy*, levies fight on their own while you watch.
- **Slot room.** NPC and projectile slots are reserved so a boss's segments and adds always fit ("boss room").

### 2.9 Healing and damage taken
- **Hits use the player's pipeline** (3.0 "player parity"): every hostile hit on a levy runs the player's hit sequence on the levy's gear dummy, covering the difficulty multiplier, mod hooks, contact amount, knockback and Calamity defence damage.
  - 3.1.19 fixed a bug that had given levies double contact damage (vanilla also struck them as NPCs).
  - Fall damage and tile hazards are on by default; drowning is an option (off).
  - **Dodges** (levymove, Eve 12-23, `LEVY_LEVYDODGE`): the Black Belt and Master Ninja Gear (1 in 10) and the Brain of Confusion (1 in 6, its 4 s Cerebral Mindtrick: +10% crit and summon damage, and its confusion of nearby enemies when the wearer is struck) dodge as in Player.Hurt, with the player's 80-tick window (120 with a Cross Necklace or Star Veil, also for the Hallowed dodge). Falls and spikes roll them too. `tools/agents/PARITY_AUDIT.md` section 17.
- **Regen and potions** follow player rules: natural regen, potion sickness, healing and mana potions from the Armory slot.
- **Healers.**
  - The Nurse officer heals the most wounded soldier to full, paid from the treasury.
  - A housed Nurse heals soldiers near her (`NurseHealsSoldiers`, on; unverified in play).
- **Heals and buffs work both ways** (Eve, 11-05): a player's heal and buff effects reach levies and officers (Thorium healers and bards, Spectre, and others); a levy's ally heals reach the commander; lifesteal heals the levy who hit; the Medical Bag points at the most wounded levy.
- **Calamity's Chalice of the Blood God** defers damage on a levy as on a player (`SoldiersBleedOut`, on).

### 2.10 Fear, morale and rally
- **Fear models.** Fear runs during boss fights and events.
  - **Events** (default): events, bosses, hits of 30% of a levy's life, deaths within 40 tiles and boss phase changes raise fear, which drains after 3 s without a hit.
  - **Proximity**: steady fear while a boss is in view.
- **Effects.** A **shaken** soldier deals 40% less damage and aims worse. A **routed** soldier backs away from the threat and recovers after 20 s out of a boss's sight, or on Rally. A soldier within 10 tiles of the player fears half as fast.
- **What lowers fear:** hazard pay, Veteran status, and a boss's trophy or relic near the soldier's Barracks (it lowers that boss's terror).
- **Morale** is a separate buff, from the Princess officer and meals: more damage, defence and crit.
- "**The line is breaking!**" warns when most of the army is shaken or falling fast in a boss fight.

### 2.11 Officers
- **Commissioning.** Press **Officers** on the Barracks panel to commission townsfolk from every town on the pylon network.
  - Command slots: 3 at the start, plus one each for the Wall of Flesh, a mechanical boss, Plantera, Golem and Moon Lord.
  - An officer costs a fee and a daily wage. Unpaid, he goes off duty. If he falls, he is gone until he is rehoused.
  - Officers take the army's orders and stances.
- **Support:**
  - Nurse: heals.
  - Guide: aim and volley.
  - Arms Dealer: aim, volley and no ammo use.
  - Princess: Morale.
  - Angler: Well Fed.
  - Dryad: marks enemies and gives defence and regen.
- **Utility:**
  - Merchant: coin per nearby kill; hands out ammo and potions.
  - Tax Collector: marks enemies and taxes their corpses.
  - Goblin Tinkerer: reforges soldiers' weapons on a timer.
  - Painter: paint lowers enemy defence and damage.
  - Demolitionist: grenades and dynamite.
  - Witch Doctor: venom and voodoo spirits.
- **Summoners:**
  - Pirate Captain: gunners and a cannon.
  - Clothier: skeletons.
  - Wizard: flying swords.
  - Zoologist: a Bestiary creature.
  - Cyborg: combat drones, plus an ore and treasure glow.
  Followers respawn on a timer and grow stronger as bosses fall. Each officer has his own voice and reacts to march, hold and fight.

### 2.12 Work orders: Mining Claims (3.1.18)
- The **Mining Claim** item (4 wood and a copper or tin bar) marks a rectangle with two left-clicks. Right-click the claim for its rules; right-click a levy to send it to work.
- **Rules**: what to take (ores; ores and gems; everything), whether workers may build (platforms, torches, bridges), where to haul (to you, to a chest, or keep it), and how many workers.
- **How workers dig.** A worker takes the best pickaxe in the Armory and digs only ore it has *seen*: light, line of sight and the Spelunker, Shine and Night Owl buffs decide what it sees. It explores open ground first and tunnels two wide only to a seen vein or to unreachable open ground.
- Any other order recalls a worker. Type a levy's name and an item in chat to ask how many he carries.
- **Eve's direction (12-04):** mining levies that take orders are the first step of agent-style "parity" flowing back into normal Levy. This deliberately reverses the old "soldiers never alter the world" rule for work orders.

### 2.13 Dialogue
- **The table.** Soldier, officer and mutiny lines live in one designer-editable table, `Levy/Dialogue/en-US.txt`: about 2,400 lines under about 280 triggers, counting the per-boss, per-officer and scene pools. The format is `TRIGGER | Temperament | text`. Triggers cover:
  - idle, biome, night and weather;
  - payday;
  - engage, kill, hurt and low-life;
  - boss-specific lines;
  - comrade down, shaken, routed and rallied;
  - drinks, pastimes, flight fear, armory gossip;
  - officer voices.
  Placeholders: `{Player} {Name} {Comrade} {Boss}` and the town NPCs. `/levydialogue export|reload|path` gives an editable copy in the save folder.
- **Channels:**
  - right-click chat;
  - floating combat lines;
  - idle chatter between levies (every 18-45 s near a player);
  - coloured death lines with the killer's sprite;
  - kill milestones.
- **Boss-related lines.** Calamity boss lines: 2.8. Wrath of the Gods scene lines and rift-sky moods: section 3.
- **Voice rules.** They are in NORTH_STAR §6: messy, aimed at someone, sincere and dry, with class archetypes and the invented gods. Since 11-24 **Eve writes all new dialogue herself**: builders don't draft lines (section 7).

### 2.14 Items and consumables (not covered above)
| Item | What it does |
|---|---|
| Spectator potion | 20 min watch-only bet (2.8). Can't be drunk within 5 s of damage or while an unbeaten boss lives. |
| Seeker potion | 12 min. Pick any item: tiles and chests that hold it glow (300×300 tiles, chests within 150), with an arrow to the nearest. |
| Meals: Fish Fry Platter, Fruit Basket, Happy Burger Box, Grand Feast | Feed the nearest 10 / 15 / 25 / 50 soldiers within 60 tiles: Well Fed for 30 min and Morale for 5 min. |
| Case of Fizz, Fizz Can | Low gravity and a double jump. Knockback hits much harder. |
| Iceberg Tray, Iceberg Shot | Lava and fire immunity and lava swimming, with more aim error. |
| Barracks Keg, Case of Stout, Rum Cooler (Tavernkeep) | Levies within 60 tiles get +8 defence, +15% damage or +10% crit for 5 min. They sway and aim 60% worse. |
| Levy Rod / Cane / Staff (Tavernkeep, Defender Medals) | During the Old One's Army: plant a sentry of 1 / 2 / 3 levies at the cursor for 5 Etherian Mana each. Regulars stand down during that event by default. |
| Event books (1/50 from events, once per world) | Conscription (Blood Moon): 25 manpower per NPC. Drill (Goblins): militia aim. Plunder (Pirates): +50% hauled coins. Fortification (Old One's Army): +4 defence near a Barracks. Discipline (Eclipse): tighter shots. |
| Progression books | Firepower (Wall of Flesh): militia life and mana, +2 Armory buff slots. Healthcare and Arcane Arts (crafted): militia life and mana. Expertise (Lunatic Cultist): +1 accessory slot. Engineering: Mechanization drones. Autonomy (Slime Rain): map orders and autonomous spectating. |
| Meteor Beacon | Calls a meteor at night. |
| GoPro, Static Camera, Mind Link, Spectral Lens | Watch through a GoPro levy; watch a placed camera; take direct control of the levy nearest the cursor (also while you are dead); see-through levies at 85, 95 or 99% (yours only). |

### 2.15 Recording, performance and settings
- **Fight recorder.** `/levyrec start|stop|status|folder` and the "Fight recorder" config (Off, Boss fights, All fights).
  - Files are `.levyrec` in `Levy/Recordings`, at most 200 MB each, with the oldest deleted past 2 GB.
  - After a boss fight, chat gets a fight report (result, your DPS, what killed you, how the army held), also saved as text.
  - The replay viewer and site builder are in `Levy/tools/fightviewer/` (`make_site.py`, `replaypages.py`, `viewer.html`).
  - Eve's rule: this recorder and viewer already exist; never offer to build one. Since 12-06 there are three replay pages by kind: "Eve's Fights", "Levy Lab Fights" and "Levy Agents & Other". The links are in ROADMAP.md (search "PUBLISHED 12-05").
- **Performance:**
  - an always-on analyzer, `/levyperf`, and a post-fight lag popup;
  - lag notes ("It's fine" for the session, "Don't ask again");
  - the "Levy: Performance" config: army entity budget, projectile and NPC slots kept free, boss room slots, Frame Skip, Lower levy effects, army sound volume;
  - "Soldiers on screen" (40): the rest wait at the Barracks as reinforcements;
  - Active army size (2.2).
  Levy's tick cost is a recurring theme. `docs/LAG_FINDINGS.md` and `Common/Observe/PERFORMANCE.md` hold the measured levers.
- **Setup.** A popup opens in a new single-player world; `/levysetup` reopens it. Presets:
  - **Default**;
  - **Relaxed**: more levies, bosses never target them;
  - **Hardcore**: fewer levies, beaten bosses target them;
  - **Customize**.
  Multiplayer hosts use the mod config. A startup notice lists the optional balance changes.
- **Progression assistance** has its own config page: recipes, drop multipliers, Dungeon Spirits, Chlorophyte, Luminite, armour costs and the Calamity options. It is off or neutral by default, except that invasions and event spawns scale with the army (Eve: events must not be trivialized) and the Merchant and Tax Collector bounties are on.
- **Other commands:**
  - `/levyrift` (Wrath of the Gods sky);
  - `/levyprof` and `/levyproof` (profiler);
  - `/levyaudio` (sound log);
  - `/levyspec` (Spectator diagnostics).

---

## 3. Mod compatibility

Policy, agreed with Eve:
- Compatibility goes through reflection or weak references only.
- Never ship another mod's sprites, sounds, code or verbatim text, and honour any opt-out request quickly.
- Nothing is exclusive to Thorium or Calamity: modded bosses feed the same progression rules.
- Calamity and Wrath of the Gods spoilers are fine. Eve has played both.

- **Calamity (CalamityMod 2.2.2; needs tML 2026.10).** The deepest integration, spread through the weapon, boss and progression code. `Common/Compat/Calamity/` holds the dedicated parts.
  - **Weapons**: rogue levies run stealth and stealth strikes against their own stealth bar (StealthGuard keeps the commander's bar untouched), with a measured per-weapon rogue policy, an ambush cycle (fall back, charge, strike) and Doomsday Device strikes. Also supported:
    - Ark swings and parries, Biome Blade attunements and Murasama;
    - holdout and cursor-reading weapons, through a player-sized aim view;
    - modded summon staves cast through their own code.
  - **Classes and set abilities**: Rage and Adrenaline for levies in Revengeance; Calamity dashes in the boots slot; the God Slayer dash and other set keys; Chalice of the Blood God bleed-out; Calamity defence damage applies to levies.
  - **Bosses**:
    - parts that share a life (Exo Twins, worms) share the army's life bonus;
    - closed arenas such as Supreme Calamitas's are the levies' world (they stay and plan inside the walls);
    - the army-aware Exo Mechs prototype (off);
    - Draedon always targets the real player;
    - army-aware Supreme Calamitas lines (2.8); Draedon's are held until Eve writes them.
  - **Progression assistance** (off by default):
    - the Superpowered Magnet re-forms the Exodium planetoids after Moon Lord;
    - the Slime Agitator starts a slime rain that includes Calamity's ore slimes;
    - a Scoria Ore recipe after Golem;
    - ore-generation multipliers and Auric Ore regeneration on repeat Yharon kills;
    - Uelibloom drops after Providence;
    - material drop-rate multipliers.
  - **Performance**: Calamity's per-player code is patched to skip pure-visual work for levy dummies.
- **Calamity: Wrath of the Gods (NoxusBoss).** Tested in the optional "wotg" ship configuration with its dependencies (Luminance, Daybreak, SubworldLibrary).
  - **The Avatar of Emptiness fight**: the army follows the commander into the Avatar's dimensions and through its portals. Winged levies fly beside the commander and the rest are carried (setting, on). During the fight only plain combat callouts play.
  - **Scene lines** (setting "Levies react in WotG fights", on): levies speak scene lines in the Avatar and Nameless Deity fights, never over the boss, Solyn or the subtitles.
  - **Rift-sky moods**: the covered sun changes the army's chatter and adds rift panic lines. `/levyrift` shows the sky state and replays the covering.
  - **The Emptiness Spray** kills a levy through its normal death path instead of silently erasing the body.
  - **Not built**: levies do not follow into the Nameless Deity's Eternal Garden subworld (research and proposal only: `docs/SUBWORLD_FOLLOW.md`). Explainer of the mod's books: `docs/WOTG_BOOKS_EXPLAINED.md`.
- **Thorium (ThoriumMod, weak reference).** Levy compiles against Thorium, so building Levy needs `ThoriumMod.tmod` in the Mods folder (6.4). At runtime the compat is inert unless Thorium is loaded (`ThoriumCompatSystem.Active`).
  - **Bard levies** play instruments through the real `Shoot`, with a per-levy Inspiration pool grown from Inspiration items in the Armory. They empower the squad and the commander with the instrument's own empowerments and play its real sound. **Bard Renown** (army bard damage, saved per world) raises every bard levy's Inspiration max.
  - **Healer levies** do radiant damage, heal wounded squadmates or the commander, and self-heal.
  - The player's own Thorium heals and empowerments reach levies and officers.
  - The Dark Gate and the Medical Bag are handled.
  - Thorium's local-player caches are pointed at the levy's dummy inside owner frames.
- **Magic Storage (0.7.0.11, weak reference).** Building Levy also needs `MagicStorage.tmod` and `SerousCommonLib.tmod` in the Mods folder.
  - The **Armory Heart** joins an Armory to a network. Orders and buying draw from the network, and overflow goes into it.
  - An Armory near a Storage Heart, Storage Access or Remote Access can issue gear from the network.
  - "Magic Storage crafts with armory racks" lets the network's Crafting Interface use the Armory (single player only).
  - The Armory-crafting duplicate Eve found on 3.1.2 was fixed by 3.1.6, after a labelled stopgap in 3.1.5.
  - Agents have storage tools (4.4).
- **Fargo's Mutant Mod / Fargo's Souls.** No dedicated integration. Both are loaded in the "wotg" test configuration (Souls with `WOTG_SOULS=1`). The progression checks tolerate Fargo recipes that use boss masks and trophies. Eve plays with Fargo's.
- **LuiAFK Reborn** (`miningcracks_take_on_luiafk`). Runtime repairs of its shops (the Fairy and Skeleton Merchant stock, a duplicate Steampunker item), and a guard so its UI reset never runs for a levy dummy.
- **Boss Checklist.** Its progression positions drive pre-Hardmode army growth and part of the officers' conjure roster.
- **Mechanica.** Its channelled weapons work, and its firing summon minions keep range and shoot instead of ramming.
- **AlchemistNPCLite.** Covered by the identity self-checks only (unverified beyond that).
- **Stars Above, Starlight River, Mod of Redemption, The Forgotten.** Compatible or audited. **Eve plays them blind. Write nothing else about them anywhere she might read it, and never name their bosses or story.**

---

## 4. Agent mode

### 4.1 What it is and how it was decided
Agent mode lets Claude Code sessions play Terraria as levy bodies. A local HTTP+JSON server inside the mod (`Common/Agents/Link/`) exposes the body as tools, and an MCP stdio wrapper (`tools/agents/levy_agent_mcp.py`) hands those tools to a `claude` session that has nothing else: no shell and no files. It is off unless switched on (4.3), and every agent system checks the switch first, so normal Levy is unchanged.

History in brief:
- Early December: Eve brought an "LLM agents" idea, discussion only at first. Plan drafts date from 12-02.
- 12-04: she said go.
- Plan E (her own Calamity Wall of Flesh strategy) was checked against the decompiled Calamity code. Three Opus planners ("the parliament") and a judge also wrote plans: `docs/agents/`.

Her decisions, which still stand:
- Agents are **levy NPC bodies that play like players**: full inventory, mining, chopping, placing, chests, crafting, shopping, any potion or consumable. They are not fake Player objects. Eve chose this so the design stays reusable in her own games.
- Player parity is built as a systematic layer (`Common/Agents/Parity/`), not one-off patches, so it can later flow into normal Levy.
- Agents are prompted as **players, not soldiers**.
- **"Levy is just the mod that gives them combat AI"** (12-07): no Levy order, follow, hop, catch-up teleport or Levy dialogue ever moves or speaks for an agent body. Levy settings stay out of their way.
- Eve: **"Try to make it always work"**. A small ask from an agent becomes a general, configurable system.
- No boss is mandatory. Agents may use the wiki. They may not cheat in real runs (4.7).

### 4.2 The cast
From `tools/agents/COOP.md`:

| id | name | model | look (the agents chose these) |
|---|---|---|---|
| a1 | **Pvt. Ada** | Opus (`claude-opus-5-5`), sometimes `EFFORT=low` | woman, short dark auburn bob, olive tunic, teal accent |
| a2 | Pvt. Montiago | Haiku (`claude-haiku-5-5`) | man, plain soldier's outfit |
| a3 | Pvt. Calypso | Haiku | woman, plain soldier clothes |
| a4 | Pvt. Jeremy | Haiku | man, private's uniform in tin and grey |
| a5 | Pvt. Sydney | Haiku | woman, olive and tan coat |
| a6 | Pvt. Belle | Haiku | added for the 12-20 squad run; look rolled (male) |

- Eve named the squad from her list (12-06).
- "High Command" is the operator's chat voice (`/admin/say`) and the observer's speaker. Eve is the field commander when she is in the world.
- Agents choose their own Piper voice once with `set_voice`.

### 4.3 Turning it on and running a world
- **The switch**: any one of `LEVY_AGENTMODE=1`, the server config `AgentMode`, or `<save>/Levy/AgentMode.json` with `"enabled": true`. It is read in one place, `AgentMode.On`. A levy is an agent body only when it is also marked by `spawn_agent` or `add_agent`.
- **Dedicated server** (labs and cloud runs):
  - The mod **self-steps** the world (an empty server would not tick) with a stand-in commander, who retires when a real client connects.
  - `pauseOn` freezes the world for the agent on chosen events. Default: death, hp_low, boss_seen, script_done, script_stuck, nightfall (surface only) and chat. `*` means all, `none` means never.
  - `LEVY_AGENT_PAUSE_UNATTENDED=1` stops the world when no session has called for 20 s.
  - `checkInMin` (10 game minutes) wakes each agent with "what next, and what bugs you"; the answers go to `feedback/<id>.txt`.
  - All the knobs: `tools/agents/README.md`.
- **Co-op**: Eve's tModLoader Host & Play starts a dedicated server process, so agent mode runs there with her client connected. It ran on her PC on 3.1.23 and 3.1.24 with her 40-mod list.
- **Single player** (3.1.25): the client's own loop steps the world, the player is the agents' commander, and pausing the game pauses the agents. **Never run on a real client.** The 13-step test plan for Eve's PC is `tools/agents/SP_TEST.md`.
- **Mission control**: `http://127.0.0.1:<port>/mission?token=<admin token>` (`mission_url` in tokens.json) is a page in the browser on the hosting PC: the world map with every agent, a card per agent (HP, script and progress, last call, last say, deaths, stuck scripts, finds) and the chat feed; click an agent to follow it. Experiment mode (`LEVY_AGENT_EXPERIMENT=1`, off by default) adds tile boxes, NPC and boss spawns, High Command lines and pause, each logged to run.jsonl as an operator intervention. `tools/agents/README.md`, "Mission control".
- **Admin endpoints**: `/admin/spawn_agent`, `add_agent` (rebind an existing levy with its bag), `set_appearance`, `pause`, `resume`, `step`, `state`, `perf`, `map_snapshot`, `say` (High Command), `set_voice`, `speech` (the voice feed) and `stop_agent`. The server writes `<run>/tokens.json` with one token per agent plus the admin token; agents never see it.
- **Starting a session**: `tools/agents/run_agent.sh <run>/tokens.json a1`.
  - The session gets `--tools ""` and a strict MCP config with only the game.
  - `WIKI=1` adds WebFetch and WebSearch for terraria.wiki.gg and calamitymod.wiki.gg.
  - `MODEL`, `EFFORT` and `TEAM` are passed through.
  - `HEADLESS=1` runs `-p` and writes `session-N.stream.jsonl` and `result.json` (model id, cost, tokens).
  - `SUPERVISE=1` with `WALL_S` is **the supervisor**: it relaunches a session that ended with a continuation prompt ("your body and notes persist"). It never tells the agent how much wall time is left: agents that knew ended their turns sooner and sooner. It backs off on short exits and stops a crash loop.
  - Native Windows (Git Bash) works.
- **Stopping**: `stop_agent.sh <id> [tokens.json]` ends the whole process tree, including `claude.exe`, the bridge and tee on Windows, and marks the agent stopped on the server.

### 4.4 The tools an agent has
Most tools are generated. Every method of `IAgentBody` and the other `IAgent*` interfaces becomes a `body_*` tool by reflection, so a new body action appears by itself.

- **Sense:**
  - `status`: own body block first, then a separate People block;
  - `look`: a PNG of the tiles with a coordinate grid, or a minimap, the inventory or the map as text;
  - `read_chat`, `recipes`, `housing_query`, `shop`;
  - `peek_chest` and `chests` (the remembered contents of chests seen);
  - `script_status`, `body_actions`.
  Perception is a server-side light model (the headless server has no lighting) and a shared scan. Agents share one explored map that also includes what human players have seen.
- **Talk:**
  - `say`: works while dead, and shows over the levy and in chat in the agent's colour;
  - `emote`: vanilla bubbles;
  - `set_voice`;
  - `feedback`.
  Chat that names nobody wakes every agent; `@id` or `@name` wakes one.
- **Act** (`body_*`):
  - movement: `go_to`, `go_near`, `walk`, `hold` (held keys, with jump), `jump`, `dig_to`, `dig_hold` (Smart Cursor digging with torches, rope and vein mining), `build_up`, `bridge_to`, `rope_up`, `climb_rope`, minecart track, gravity flip;
  - world: `mine`, `mine_vein`, `place`, `place_torch`, `interact`, wire, trees and herbs, farming;
  - items: `use_item`, `equip`, `inventory`, `drop`, `give`, `craft`, chests;
  - town: `buy`, `sell`, `service` (the Nurse and others), `assign_room`, `set_spawn`, pylons, Angler quests, taxes, parties;
  - fishing;
  - combat tactics, plus `set_tactics` (stance off, passive, normal, defensive or aggressive; order hold, free or search).
  Every action started by a call ends with an `action_done` or `action_failed` event that gives the reason.
- **Plan:**
  - `run_script` with stop conditions: explore, mine_until, gather, go_to, return_home, climb_out, guard, build_room/build, farm, stance, follow, join;
  - `queue` (ordered steps with `if` and `until`), `routine_save` and `routines`;
  - `cancel_script`, `cancel_action`.
  Scripts make loot detours for chests, crystals and valuable ore.
- **Time:**
  - `wait_for_event` (a long poll, at most 45 s);
  - `wake_rules`;
  - `timer` / `wake_at` (an in-game time, seconds, game minutes, or a condition such as `hp < 40%`);
  - `set_bounds` (a leash: box, distance, biomes, depth, drop, path ratio);
  - `resume`.
- **Magic Storage** (only when it is loaded): `storage`, `storage_deposit`, `storage_withdraw`, `storage_craft`.
- **Memory**: `notes`, kept per agent in the run folder, in three parts: lessons with their context, people and world, and a loose wish list. Notes and the prompt are an agent's only memory across sessions.
- **Events**:
  - the pauseOn kinds;
  - `fight_losing` (parity2): the body is losing a fight: who hits it, how hard, its life, whether its hits hurt them; once per fight, again only when it gets worse; information only;
  - `hit` names what hit the body (parity3): the creature or shooter, lava, a fall, drowning, spikes, or the debuffs burning it;
  - `breath_low` (breath): the body is under water with a third of its breath or less: the seconds left and the nearest air; once a dive;
  - finds: `chest_found`, `crystal_found`, `ore_found`, `house_found`, `place_found`, `statue_found`, `ally_found`;
  - people: `human_joined`, `human_left`, `human_near`, `human_away`, `human_hurt`, `human_died`, `human_biome`, `human_ping`, `human_emote`;
  - `check_in`, `timer`, `action_done`, `action_failed`, `script_died`, `world_paused`.
- **A player's rules** (parity2 and parity3, `tools/agents/PARITY_AUDIT.md`; Eve 12-23: "Agents should use the exact same measurements as players. Levies can stay the exact same."): an agent body takes the player's rule wherever Levy treated a levy differently from a player with the same gear (immunity window, respawn wait, death drops, drowning, lava, mana regeneration, use speed, dodges, whip damage, tile hazards, melee strikes, no formation defense, the paid services at vanilla's price), and gets none of the Levy perks that reached it because it is a levy (Armory potions and reforge runs, station and army buffs, fear, the damage setting, the Autonomous buff, officers' services). Each has a `LEVY_*=0` switch; all are on by default. It keeps the combat AI's aim error. Ordinary levies keep Levy's rules.
- **The default prompt** ("GUIDE" in `run_agent.sh`): the game is about exploring and loot; a loose direction beats a fixed plan; death is cheap; a human is a fellow player; react out loud; keep notes without NEVER rules; give orders that run for minutes; talk like a player, not a narrator.

### 4.5 Run tooling
- **Run recorder** (`LEVY_AGENT_RECORD=1`): writes to `<run>/`:
  - `run.jsonl`: decisions, body samples every 30 ticks, events;
  - `view.jsonl`: what the agent saw (tiles, light, bag);
  - map snapshots.
  `tools/agents/runview.py` builds a replay viewer from a run (`viewer/FORMAT.md`). `Levy/tools/fightviewer/replaypages.py add-agent` stages it for the "Levy Agents & Other" page.
- **Observer** (12-20, Eve's ask). On branch `run-1220-squad` and **not merged** into the integration branch.
  - It is a read-only Opus `claude -p` loop with only the Read tool, in `tools/agents/observer/`.
  - Every 20 minutes it posts "Check-in: what is the one problem holding you back most right now?" as High Command, bundles the new recorder data (`observer_bundle.py`), and appends an entry to the run doc's Observer log.
  - It never orders or hints.
- **Voices**: Piper, offline, on the player's PC: `tools/agents/voice/voice_setup.py` and `voice_play.py`, reading `/admin/speech`. Unverified on Windows.
- **Run reports and data**: `docs/agents/runs/`. Run branches carry their own world, transcripts and logs (`run-1220-squad`, `run-1220-solo`). The co-op log between Eve's PC session and the cloud session is the orphan branch `coop-log` (`COOP_LOG.md`).

### 4.6 Movement (the current focus)
- **How it is built.** Agent bodies plan and walk with their own profile, `MovementAbilities.AgentNav`. `LEVY_AGENTNAV=0` turns it off for A/B tests. Ordinary levies are untouched.
  - `body_go_to` is one A* search over tiles (`Body/AgentWayfinder.cs`, `AgentTravelGo.cs`) with walk, jump, fall, swim and rope edges, plus dig, build-up and bridge legs costed by the bag's real tools.
  - It walks when that is about as quick. Otherwise it runs the legs one at a time and replans after each (`walk_only` opts out).
  - It never mines furniture, chests, doors, traps, housed rooms or blocks beside lava.
  - Every fix since `movepass` has its own `LEVY_*=0` switch.
  - Breath (`breath`, `Body/BreathGuard.cs`): planned stretches under water stay within one breath from the body's gear and buffs, and the body comes up for air when the breath runs low, then goes on (`LEVY_BREATHPLAN`, `LEVY_BREATH`, `LEVY_BREATHLOW`).
- **Measured two ways.**
  - The movement course: `AL_ONLY_MOVE=1`, 45 stations plus walkable and random real-terrain pairs, compared against a player oracle.
  - The real-move benchmark: `AL_ONLY_REALMOVE=1` replays **361 movement calls agents really made** on their own worlds, with the bag of that moment (`tools/agents/realmoves/REALMOVES.md`).
- **Numbers on the real-move benchmark** (cases reached / 361; walkable means cases a player could walk, out of 149):

  | build | reached | walkable |
  |---|---|---|
  | 3.1.25 | 102 | 57 |
  | 3.1.26 | 107 | 63 |
  | movepass2 | 138 | 72 |
  | 3.1.27 (movepass3) | **155** | **84** |
  | movepass4 | 168 | — |

  movepass4's code was lost in the 12-20 container replacement and is being redone as `movepass4r`.
- **What still fails** (`tools/agents/MOVEMENT_AUDIT.md`, the end of each pass):
  - dig steps that "cannot get onto the next step";
  - 1-row climbs the planner offers as a 3.5-tile climb;
  - "a way exists but the body could not get past";
  - long digs and builds that flail at the time limit;
  - the pit and notch by Ada's house;
  - lake and cave pockets;
  - furniture taken on arrival.
- **Ordinary levies.** Changes to ordinary-levy movement are proposals only, and Eve decides. Nine came from movepass and a few more from movepass2 and 3, all in MOVEMENT_AUDIT.md. The coordinator's recommendation in the ROADMAP is no blind walking, platform drop-through only where the path goes down, and jumps from slopes first. Agent-only movement work may go ahead: Eve, 12-09, "just get their pathfinding functional, that's what's limiting the most."
  - Approved on 12-23 and built (`levymove`, MOVEMENT_AUDIT.md "levymove"): routes keep off spikes and other tiles that hurt on touch when a safe way exists, and a route over a platform bridge is not left by a drop onto them (`LEVY_LEVYSPIKES`); a levy held on a drop's lip steps off the floor's side instead of turning round there (`LEVY_LEVYLIP`); a perched levy whose route falls down the hole steps off its edge (`LEVY_LEVYHOLE`). The lab is the travel harness's `levymove` course.

### 4.7 Rules for real runs
- **No cheating** (Eve, 12-04): no commands, world edits or reading live server state beyond the tools. Agents may use the wiki and may read mod code for knowledge. A "cheats allowed" run would be a separate experiment.
- **Operators may only:**
  - restart crashed processes;
  - bind agents;
  - relaunch a supervisor with the standard continuation prompt;
  - copy the agents' own notes;
  - save the world.
  No give, teleport or state changes. Watching on mission control is fine; its experiment mode is never on in a real run. Never patch code mid-run without Eve's say-so and a disclosed restart. The 12-21 respawn fix was authorized that way.
- **Disclose every deviation** in the run doc, for example `pauseOn` left at its default for six agents, or `checkInMin=0` to replicate a 3.1.19 run.
- **Same seed, same prompt** for comparisons. Calamity worldgen is **not bit-repeatable**: the same seed differs at the Abyss and Sulphur Sea edge, so compare regenerated worlds by recorded crops, not hashes.
- **Checkpoint long runs every 30 minutes** to their branch. The 5-hour usage cap stops everything about 2 hours into an all-out burst.

### 4.8 What the runs found
- **Run 1** (12-05, 3.1.17, Opus Ada, `docs/agents/runs/2026-12-05-ada-run1.md`): she found the tooling gaps: recipe guessing (335 craft errors), scripts not ending on death, climbing. The run ended when the body **deserted** for lack of pay. Fix: agent bodies are on no payroll and respawn at the world spawn.
- **Run 2** (12-05, 3.1.18): the error rate fell from 50% to 7% with crafting by name. Problems left: no valid house, `build_up` failing, a 2x contact-damage finding that turned out to affect every levy (fixed in 3.1.19).
- **Model comparison** (12-05, 3.1.19, n=1 each, `2026-12-05-model-comparison.md`):
  - **Haiku**: cheap ($1.3); repeats a refused call instead of walking to the bench; stayed near spawn; 3 deaths.
  - **Sonnet**: ended its own turn 75 times; reporter-like; the only one to house NPCs; no armour all run.
  - **Opus**: planned the opening in one burst (house in 4 minutes); went 234 tiles deep; found a chest and a Silver Broadsword; spent about 45 game minutes climbing back.
  - Tool failures common to all three: getting back up, travel drift, crafting needing the station in reach, ids instead of names, housing, freeze-on-every-event.
- **Long Ada run** (12-06, 3 × 100 min): game days 3 to 15, an iron pickaxe and a silver bow, no life crystals, about $50 (partly estimated).
  - Eve was surprised by how little progress that was.
  - Measured: the world ran 94-97% of wall time, and Ada made about 3 calls per game minute. The slowness is micromanagement because scripts stalled, not thinking time.
- **Squad run** (12-06, 3.1.22, Ada plus 4 Haiku): the squad attempted a rescue on their own (platforms, routes, "no more solo walks"), but Haiku movement stalls defeated it.
- **Co-op on Eve's PC.**
  - 12-06, 3.1.23: the first runs crashed. Cause: agent-mode lends put dummy Players into client slots without the network gate. Fixed in `coopfix`, after which Eve and Ada played an hour together.
  - 12-07, 3.1.24, runs 4-5 with the whole squad: no crash. Check-ins were the best feature. Crafting and chest-taking worked, and the agents traded among themselves.
  - Problems those runs found: commander attach dragged bodies across the map, stale Levy orders, male bodies for everyone, Haikus reading Eve's HP as their own, silent "started" actions, Ada's hard freezes. They drove 3.1.25 ("agent player").
- **Squad run, 12-20** (in progress, `run-1220-squad`): Ada plus Montiago, Calypso, Jeremy, Sydney and Belle on world levy-squad-01, Levy 3.1.27.
  - Segment 1 had 39 deaths, **15 of them a respawn death loop**: Ada dug straight down from the spawn tile and left a shaft about 50 tiles deep under it, and respawned bodies fell in within 2 s. Belle diagnosed it herself, warned the squad and filed it with `feedback`.
  - The fix (`respawnfix`) was applied in a disclosed restart (section 8).
  - Other findings: `build_up` refusing Dirt, "no way" for a one-tile step, a lake pocket that trapped Calypso for about 13 minutes, stations refused in cave pockets.
- **Solo runs, 12-20/21** (in progress, `run-1220-solo`): three parallel 100-minute Opus Ada runs on a regenerated AdaCmp, 3.1.27 plus `respawnfix`. They replicate the 12-05 Opus run and measure movement per call.

### 4.9 What works well and what is weak
**Works (OBSERVED):**
- The link survives hours-long supervised runs and Eve's 40-mod Host & Play.
- Six agents run at about 43-52 ticks per attended second on the 4-core box, with the server at about 1.7-2.4 GB.
- Crafting by name, chests, shopping, giving and dropping, `build_room` producing valid houses, the Magic Storage tools (lab only), chat, High Command and check-ins.
- Body parity: buffs, lava rules, biomes, natural spawns around agents, the Wall of Flesh, NPC move-in, per-body boss bags.
- Agents keep and compact their own notes, help each other, and file genuinely useful bug reports.

**Weak:**
- **Movement on real terrain is the limit** (4.6), along with the spawn shaft (the fix is not merged yet).
- Survival judgement: night deaths and digging at dusk without armour. The wiki is almost never used.
- Slow progress per hour, and cost (Opus about $6-10 an hour in these runs).
- Single player has never run on a real client. Co-op client-side effects (sounds, tool swings) and the Windows voices are INFERRED.
- Sonnet ends its turn after small steps; Haiku loops on refusals.

---

## 5. Version history (summary)

There are about 230 Levy releases between 0.1.0 (2026-10-15) and 3.1.27. Every one is listed in **Appendix A** at the end. Since 0.2.0, `build.txt` has been bumped every ship so the Mods menu shows the build. The shipped file keeps the name `Levy.tmod` so Eve can drop it over the old one.

**3.1.x in detail** (verification numbers are in the ROADMAP ship lines):
- **3.1.29** (12-24): agents play by player rules, plus movement. `parity2`/`parity3` (player i-frames, whip, respawn, death drop, hazards, mana, use speed; no army perks, fear, stations or Armory; town NPC services as for a player; real attacker in hit events; FIGHTLOSING), `climbhome` (climb pace, jump parity, mirror/potion recall), `realgoto` (WALLCATCH, SPIKESLIDE, ARRIVEGROUND, FIGHTPICKUP), `breath` (breath guard; 0 drownings), `dighold` (no mining over a lethal drop; rope descent and idle hang). Ordinary levies: `levymove` (LEVYDODGE, LEVYSPIKES, LEVYLIP); .tmod 8.7 MB. Verify: full lab 685/1 (an officers timing flake, passes alone), boot A known only, shipworld B 106/0.
- **3.1.28** (12-22): agent movement, combat and AI overlap. `movepass4r` (about 45 dig, climb, swim and place fixes), `moveplan` (planner and walk fixes, AGENTMARCH), `overlap` (Levy's own AI gives way to an agent's action: AGENTSTILL and 11 more rules; the recorder's `brain`/`move` fields), `combatleash` (unreachable and unseen targets written off, scripts pause only for joinable fights, idle footwork never takes a refused drop), `placefix` (placement rules, the `shelter` script, gives by item name, the wait guard, mine_vein pickup), `respawnfix` (agent spawns spread within 10 tiles on safe floor), `agentevents` (human and squadmate death events; agents never mutiny), mission control (`/mission`), the one-command toolchain. Ordinary levies: fall damage off by default (Eve 12-21). Real-move bench 249/361 (3.1.27: 163).
- **3.1.27** (12-10): agent movement. `realmoves` (the real-move benchmark), `movepass2` (go_to plans dig, build-up and bridge legs; hazard-free agent routes; rope exits; a slime hop) and `movepass3` (wedged starts, one climb method, go_near travels, gap jumps to lower or higher landings, spike-aware Wood platforms). Benchmark 107 → 155. Built for tML 2026.08.
- **3.1.26** (12-08): agent movement pass 1 (ropes and vines, water, gaps, body width, digging, slopes) plus the movement lab and audit. Player-like give and drop. No talk window or orders on agent levies. Shop tool, Magic Storage tools, shared team map.
- **3.1.25** (12-08): agents as players. Attach off by default; no Levy order moves an agent; action end events; chest memory. Timers and wakes, bounds and leashes. Piper voices. Looks and gender. Single-player agent mode. Fixed the Hermes boots effect shown for ordinary levies without boots.
- **3.1.24** (12-07): co-op UX (chat colours, words in bubbles, right-click to chat, High Command). Torches while digging, rope-first climbing, drop warnings, vein mining. Companion play (finds, loot detours, people events, follow and join, emotes, check-ins and feedback, quick-chat keys). Crafting survives a throwing mod recipe; every death names its cause.
- **3.1.23** (12-06): co-op crash fix (`coopfix`); held-jump climbing, Smart Cursor `dig_hold`, drop and give (`agentinput`); `run_agent.sh` on native Windows.
- **3.1.22** (12-06): surface-aware nightfall that freezes only on the surface; squad and effort options; notes and long-orders guidance.
- **3.1.21** (12-06): `agentfix2`: held keys step off ledges (Ada's freeze), rebind counts as a rejoin, placement checks, plain errors, run cost.
- **3.1.20** (12-06): `agentkit` (look grid, order queue and routines, the new-player start kit, player-matched movement), `agentview` (agent replays), `agentfix` (climb out, travel stance, crafting at stations).
- **3.1.19** (12-05): `paritygaps` (minecarts, lava routes, gravity, tactics potions, perception perks, per-body loot, the Wall of Flesh in Death+Master). Agent tools 1-3 (recipes and crafting by name, `build_up`, `build_room`, supervisor). **For all levies: the double contact-damage bug fixed** (vanilla also struck the friendly body).
- **3.1.18** (12-05): **Mining Claims**.
- **3.1.17** (12-05): cheaper Barracks (20 wood, 5 bars); War Horn and Radio left-click opens the menu, right-click the militia; coloured death lines with killer sprites; kill milestones.
- **3.1.16** (12-04): the parity layer for agent bodies (world, body, actions), all behind the off-by-default Agent bodies setting.
- **3.1.15** (12-04): agent mode lands (`agentlink`, `agentbody`, `agentjoin`), off by default. Also spray deaths, officer pylons, projectile set-bonus on-hit and set mana, summon cast and intent fixes, a set-bonus audit.
- **3.1.14** (11-25): closed boss arenas are the levies' world (`scalarena`); summon staves at player parity (overcast trim, Midnight Sun Beacon); recorder format 15; AoE behaviour; Redemption sweep; combat fixes.
- **3.1.13** (11-25): pylon-network manpower pool and the Recruitment Office (`settle`); army-aware Supreme Calamitas lines and WotG scenes (`bossdialogue`), with Draedon held to Calamity's originals until Eve writes his; Exo Mechs army-aware prototype (off); gun parity; Chalice bleed-out; perf pass (allocation down 40%); the lag-note "It's fine" button.
- **3.1.12** (11-23): leash cap, God Slayer dash and Solar Flare ram (`setbonuskey`), multi-fight recordings, stealth drain, loadout fit (classes converge in one pass), Exo fixes, late-game summons.
- **3.1.11** (11-22): grind relief (progression assistance), the category Only rule and Include default, ally name tags, recorder fixes.
- **3.1.10** (11-22): `despoiler` (levy-held holdouts, charge plans, mode swap) and `brokenguns` (21 weapons now damage from the levy).
- **3.1.9** (11-21): bosses vanish correctly; lost-fight rules; gear helpers (pets) follow their levy; armour follows the levy's class.
- **3.1.8** (11-21): the Slime Agitator works in any weather (vanilla refuses a slime rain while it rains).
- **3.1.7** (11-21): Mechanization's machines sleep and stand down (settings); grade command-point costs 1/3/7 → 1/2/3 (`cpcost`); compat merge (Stars Above, Starlight River, WotG); class sidearms.
- **3.1.6** (11-21): boss room in the NPC slots, Magic Storage withdrawal fix, Armory rules fixes, facing fix, Calamity progression assistance, the Field Manual rewrite, movement2.
- **3.1.5** (11-20): Magic Storage armory withdrawal stopgap; beaten bosses fight on near levies (`bosstarget`).
- **3.1.4** (11-20): boss life scales with each soldier's gear strength (`bossscale`); rogue ambush cycle; rift dialogue round two and rift panic; UI polish.
- **3.1.3** (11-19): the Magic Storage armory-crafting duplicate fixed; bosses leave after a lost fight (`despawn`).
- **3.1.2** (11-19): tier-aware weapon picks with measured levy fit, Magic Storage crafting from armories (`armory2`); stealth-aware rogues and Doomsday Device (`rogue`); per-weapon lag cost.
- **3.1.1** (11-18): lag work (approximate gear frame, Calamity patches for dummies, Frame Skip in Levy's settings); WotG rift-sky mood; Star Shower and mind control rebuilt.
- **3.1.0** (11-18): decoy run, floor speeds, dash in the boots slot (`bodyguard`); dead `Projectile.AI` hooks revived plus a hook-liveness check; event recordings (format 12); the optional wotg ship configuration.

**3.0.x** (11-15 to 11-17):
- **3.0.0** (11-15): Eve's "ship now". Player parity for damage taken (`projparity`), player-rule regen, potions, fall damage and hazards, drowning option, no grade damage penalty (`levyrules`), the Spectator bet (`spectator3`).
- **3.0.1-3.0.9**: officer voices and punchy battle shouts; autosave vs player-slot swap safety; per-teleport ground search; fight analyzer and post-fight report (format 10); idle-army dormancy (big perf win); weapon-origin puppet; the always-on performance analyzer and `/levyperf`; the Regroup & engage order; custom death texts; Warbands 0.6.1.

**Earlier lines:**
- **2.0.x** (11-06 to 11-15, 68 releases): Armory 2.0 (tabs, rules, logistics, reforge, vanity), officers 2, cameras and Mind Link, map orders, Spectator and Seeker potions, Old One's Army staves and drinks, the Field Manual, the fight recorder (2.0.12) and replay site, Rage/Adrenaline, set-bonus abilities, hooks and travel passes, Holding Banners and Free Rein pastimes, provisions, Warbands 0.1-0.6, fixes from Eve's Calamity playthrough, army sound and perf work, the "army never alters the world" consent (2.0.63).
- **1.x** (10-22 to 11-06): 1.0 (10-22); the officer system (Guide, Angler, Pirate, then eight more, then the summoner roster); Engineering drones (1.4.0), moved to Mechanization (1.6.7); Thorium bard and healer, first as LevyThorium and then folded in (1.4.6-1.5.1); healing both ways (1.7.4); grappling hooks (1.7.6); the Balanced ranking default (1.7.7); Armory rules (1.8.0).
- **0.x** (10-14 to 10-22): the October build. Multi-agent module build from PLAN.md, then rapid playtest waves: orders, summoners, Magic Storage supply, the Command Radio, the weapon-family waves, wage mutiny (0.9.40), auto-upgrades.

---

## 6. Development

### 6.1 Repo layout
```
CLAUDE.md, ROADMAP.md     working rules and the living backlog (both games; Levy since October)
title.html, index.html    Total Mobilization (another game: ignore)
levy-mod/
  LEVY.md  README.md  NORTH_STAR.md
  Levy/                 the mod (folder name must stay "Levy"); build.txt carries the version
    Levy.cs  Levy.csproj  build.txt  description.txt
    Common/             systems (below)        Content/   NPCs, items, tiles, tile entities, buffs, projectiles
    Localization/       hjson (every UI string; Guide.hjson = the Field Manual)
    Dialogue/en-US.txt  soldier and officer lines
    docs/  tools/       older audits and labs (fightviewer lives in tools/); both are left out of the .tmod (build.txt buildIgnore, 12-23)
  docs/                 audits, lab results, agent plans and run reports (docs/agents/runs/)
  lab/                  the levylab boss-fight lab kit (README.md)
  tools/ship/           toolchain, build and ship scripts
  tools/agents/         agent-mode tooling (README, COOP, SP_TEST, MOVEMENT_AUDIT, realmoves/, voice/, viewer/)
  paused-stations/      parked bulk-station feature (not built)
mechanization-mod/Mechanization/   warbands-mod/Warbands/ (+ README.md, SEAMS.md, docs/)
```
Levy is about 208,000 lines of C# in 964 files. `Common/Testing` (boot and world self-checks, harnesses) is 55k of them, `Common/Agents` 20k, `Content/NPCs` 22k (`SoldierNPC` is one partial class over about 75 files), `Common/Weapons` 19k.

### 6.2 Branches
- **`worktree-levy-stardust`** is the Levy integration branch. Builders branch from it and merge back into it.
- **NEVER merge Levy into `main`.** `main` is Total Mobilization's.
- Builder and run branches are pushed to `origin` and named for the task: `movepass4r`, `respawnfix`, `run-1220-squad`, and so on.
- `coop-log` is an orphan branch with the shared PC/cloud co-op log.
- Release tags (`levy-3.1.x`) are **local only**: the git proxy refuses tag pushes with 403, and the local tags were lost with the 12-20 container.

### 6.3 How the code works
- **A levy is a `ModNPC`**: `Content/NPCs/SoldierNPC*.cs`, with a 20×42 hitbox, friendly, aiStyle −1. It is drawn with the vanilla player renderer through a **hidden `Player` "dummy"** per body. The dummy is also the stat engine: the levy's gear is equipped on it and vanilla's equip pass computes defence, speed and set bonuses.
- **Owner frames.**
  - `SoldierOwner.Enter` (`Common/Owner/`) puts the dummy into the levy's own player slot (`OwnerSlots`, slots 251 and down, never a real client's) and makes it `Main.myPlayer` for the span of one action. Real item use, hooks and other mods' code then run unmodified for the levy.
  - Inside a frame, `Main.dedServ` is forced and sound is muted. Everything is restored in a `finally`.
  - `IdentityGuard` decides what other mods' ModPlayers see. `NetThreadGuard` keeps the network thread out.
- **Enemies target levies** through the slot-255 stand-in. Vanilla AIs only read `Main.player[target]`, so an allowlisted NPC's AI runs with the levy's dummy swapped into slot 255 (`Common/Targeting/EnemyTargeting.cs`). Several bugs came from code that reads the target outside that swap.
- **Server-authoritative**: logic runs where `Main.netMode != MultiplayerClient`; clients draw and send `LevyPackets`.
- **Where things live:**
  - numbers in `Common/LevyConstants*.cs`;
  - strings in hjson;
  - dialogue in the txt table;
  - settings in `Common/Config/LevyConfig.cs`. The config's field names are frozen: `LevySettingsCheck.FrozenFields` only ever grows.
- **Self-checks** run at boot (`[Name] pass=N fail=0` log lines). World checks run when `LEVY_SELFCHECK_WORLD=1`. A hook-liveness check fails any installed hook that never ran. `LEVY_*=0` environment switches give A/B for most fixes.
- **Agent mode**: `Common/Agents/{Link,Body,Parity,Perception,Scripts}` behind `AgentMode.On`.

### 6.4 Toolchain (outside the repo; a container reset wipes it)
- `levy-mod/tools/ship/setup_toolchain.sh` is idempotent and makes a fresh machine ready: `FETCH_WORKSHOP=1 levy-mod/tools/ship/setup_toolchain.sh` (see "Fresh machine" in `README.md`). `--check` reports what is missing. It installs:
  - .NET 8 and .NET 10;
  - **tModLoader v2026.08.3.0** (the shipping toolchain, `/home/user/tml-bin/tml`);
  - **v2026.10.2.3** (the Calamity toolchain);
  - Calamity 2.2.2, CalamityModMusic 2.1, MagicStorage 0.7.0.11 and SerousCommonLib 1.0.7, built from pinned public sources;
  - private ship installs;
  - the Steam Workshop mods (opt-in, below) and the lab world.
  Paths are in `env.sh`.
- **Steam Workshop mods** are fetched only with `FETCH_WORKSHOP=1`: ThoriumMod (Workshop 2909886416; not open source, and Levy's build needs it) and the wotg set (NoxusBoss 2995193002, Luminance 3222493606, Daybreak 3478363753, SubworldLibrary 2785100219, Fargowiltas 2570931073, FargowiltasSouls 2815540735, LuiAFK Reborn 2831752947).
  - Eve approved fetching them anonymously with **DepotDownloader** (3.4.0; tModLoader app 1281930) on 11-14: `DepotDownloader -app 1281930 -pubfile <id> -dir /home/user/mods-cache/<Name>`.
  - ThoriumMod ends up at `/home/user/mods-cache/ThoriumMod.tmod` (the 2026.6 build) and LuiAFK at `/home/user/mods-cache/miningcracks_take_on_luiafk.tmod` (2024.3); the rest stay at `/home/user/mods-cache/<Mod>/<tML version>/<Mod>.tmod`. If an author drops a version folder, the script says which ones arrived, and `env.sh` needs updating.
  - **In a new child session the auto-mode classifier refuses this fetch until Eve approves the prompt in that session.** A typed approval did not count. Don't route around it; run without the variable.
- **The lab world** `ShipWorld.wld` (`/home/user/lab/shipworld/world/`): vanilla, small, seed `shipworld1`. `ensure_shipworld` in `env.sh` makes it, for both `setup_toolchain.sh` and `shipworld.sh`; `agentlink_lab.sh` needs it.

### 6.5 Building
- `levy-mod/tools/ship/build_mod.sh [-t 08|10] [-i INSTALL] [-s SAVE] Levy|Mechanization|Warbands` builds into a save's `Mods/`. It uses tML's own `-build`; Calamity and Magic Storage are built as csproj with the .NET 10 SDK.
- Levy's weak references (ThoriumMod, MagicStorage and its SerousCommonLib) must already be in that `Mods/`, or tML stops with TML002.
- Build Levy first: Mechanization and Warbands reference it.
- Builders use **private installs and save dirs** (`-i`/`-s`). Never touch `/home/user/tml-bin` or the shared saves.
- The old Roslyn `compile.sh` once said "OK" on a build tML refused: verify with the real build.

### 6.6 Verification suites
- **Agent lab**: `tools/agents/agentlink_lab.sh -b [-t 08|10]`. It boots agent mode on a copy of ShipWorld and runs `agentlink_test.py`: about 500 checks. The server limit `AL_TIMEOUT` defaults to 2400 s, and recent full runs used 6000.
  - `AL_ONLY_*=1` runs one section: E2E, INPUT, CRAFT, PLAYER, COMPANION, SYS, STORE, MOVE, REALMOVE, SP, COOP.
  - 3.1.27 result: 513/1.
  - Known flaky checks: the mine_vein pickup count and the companion 3 join. In earlier builds the travel-mode check, peek_chest and "a chest that stays in use" also flaked.
- **Boot suite A**: `tools/ship/shipboth.sh --no-world`, plus `SHIPWOTG=1` and `SHIPMS=1`.
  - It builds all three mods on tML 2026.08, boots vanilla, then Calamity on 2026.10 (`shipcal.sh`), then optionally the wotg and Magic Storage configurations.
  - The bar is zero exceptions and no unexpected FAIL lines.
  - Known failures: the vanilla summon-staff pick and the WotG Apathanull tier.
- **Shipworld B**: `shipworld.sh` runs the world self-checks on a copy of ShipWorld, vanilla and Calamity halves in parallel. The Calamity half needs a `SHIPWORLD_TIMEOUT` of 1200 s or more.
  - Known flickers: HoldoutWorld IonBlaster, AmmoWorld DryadsTear ratio, SetAbility (a slime contact hit), IdentityWorld rocket boots and mind control, Bodyguard distance, PerfBoss timing, MiningClaim drop count, ChatterWorld, LostFight rally.
  - **B is load-flaky: run the final pass on a quiet machine** (`SHIPWORLD_SERIAL=1` helps).
- **Part C**: the WotG world half (`shipwotg.sh --world`), run when WotG-facing code changes.
- **Optional configurations**: Redemption (`shiprede.sh`) and the Magic Storage world craft.
- **Smaller labs** in `tools/ship/`: `agentbodylab.sh`, `paritybodylab.sh`, `parityworldlab.sh`, `parityactlab.sh`, `buildroomlab.sh`, `miningclaimlab.sh`.

### 6.7 Labs and measurement
- **levylab** (`levy-mod/lab/README.md`): boss-fight A/B from a short YAML spec. `levylab run spec.yaml` runs every cell times seeds and prints a table with Fisher p-values. Don't read the harness C# or write run scripts.
- Eve's lab rules:
  - arenas, not flat ground;
  - a control group, 10+ seeds;
  - vanilla, Calamity and Thorium kept separate;
  - tier-correct gear.
- **Parity against a real player** is the default test shape: a levy and a stand-in player in the same setup, measured side by side. Test the next bug, not the last one (NORTH_STAR §4a).
- Notable fights are recorded (`LEVY_REC_DIR`) and added to the replay pages.

### 6.8 How a release ships
1. Merge builder branches into `worktree-levy-stardust`, never `main`.
2. Bump `levy-mod/Levy/build.txt`. Bump Mechanization's and Warbands' too when they changed.
3. Verify on a quiet machine:
   - the full agent lab when agent code changed;
   - boot suite A;
   - shipworld B;
   - part C when WotG-facing code changed.
   Compare against the last release's known flickers. Reruns separate flakes from regressions.
4. Tag `levy-X.Y.Z` locally.
5. Send Eve the `.tmod` files (named `Levy.tmod` and so on) with a CHANGELOG.
   - The ship output is kept off git, in the coordinator's scratchpad (`ship-X/out`).
   - Remind her to install all three mods: she once played an old Mechanization and an old Levy.
6. Add a `✅✅ X SHIPPED` line to ROADMAP.md with the verification numbers.

### 6.9 Builder conventions
- **Sonnet or Opus builders**, each in its own git worktree, at **most 3 at once**, one after another when usage is tight.
- **Each builder owns a port range** (for example 9630-9639) and private lab paths, so tML servers never collide.
- **Builders push their branch after every commit.** A container or usage stop loses anything unpushed: movepass4 was lost that way.
- **Reports keep OBSERVED and INFERRED apart**, list every plausible cause, and give numbers before and after.
- **Every fix carries a `LEVY_*` switch** where A/B matters.
- **Briefs stay lean** to save Eve's usage.

---

## 7. Working with Eve on Levy

`levy-mod/NORTH_STAR.md` is the canonical list; re-read it after every compaction. The ROADMAP's "LEVY WORKING STYLE (Eve, 2026-12-08)" adds to it. There is also a `working-with-eve` plugin skill for sessions that talk to her. The rules that matter most:
- **Eve writes all the dialogue** (11-24). Don't draft lines, including Calamity lore, boss lines and levy chatter. Her text goes in verbatim. Analysis of existing text is fine.
- **Ask before balance changes.** Restate her idea and confirm before building anything that shifts balance. She thinks out loud: an idea or a symptom is not an order, and a question is not an instruction.
- **Ask before changing ordinary levy movement.** Proposals only. Agent-only movement can go ahead.
- **Never fix by removing a feature.** A preference becomes a setting. A stopgap is labelled as one, with the real fix already assigned.
- **OBSERVED vs INFERRED in every report.** Never settle on one hypothesis: list every plausible cause and test before building on any. Reproduce her setup (her mods, her build) before calling something fixed or "not a bug". Never explain a bug as her using the mod wrong. Find causes, not the one visible symptom.
- **Player-facing text style.** Tooltips read like vanilla: one effect per line, under about 50 characters, numbers not adjectives, no explaining. Other text is 1-4 short declarative sentences: what it is, reach, the numbers that matter, one special rule. No history, no comparisons, no ALL-CAPS. Never echo her request back as UI text. Keep the Field Manual current.
- **No spoilers** for Stars Above, Starlight River, Redemption or The Forgotten. Calamity and WotG spoilers are fine.
- **Wage mutiny stays on** (NORTH_STAR §7: "honestly too nice" without it). The code default is off (section 0); raise it rather than guess.
- **Levies emulate real players.** Every weapon and accessory works as for a player, and heals and buffs work both ways. Levies are not meant to be strong one by one. The army never alters the world without the player's consent.
- **Never merge to `main`.** Push often. Ship with a version bump.
- **She/her.** Write to her in open prose with proportional weight, not bullet blocks. She listens by TTS, so put lines she should hear in plain text, not code blocks. Be a partner with opinions, and don't capitulate when you are right. Don't ask open-ended questions.
- **Her standing approval** (11-14): when she asks for something (a wiki page, a mod download, a Workshop file through anonymous DepotDownloader), that request is her yes. Things you fetch on your own initiative need a quick ask.
- **Remember earlier conversations.** Search `docs/LORE_NOTES.md`, the ROADMAP and the transcripts before saying you don't know something.
- No personal details in docs or outside requests.

---

## 8. Current state and what's next (as of early 2026-12-21 UTC)

This section ages fast; check the top of ROADMAP.md.
- **Released**: 3.1.27 (12-10) is the current build. Since then the integration branch has only ROADMAP commits; this doc was written on branch `levydocs`.
- **12-20: the container was replaced.**
  - The toolchain was rebuilt with `setup_toolchain.sh` plus the DepotDownloader mods.
  - Lost: the movepass4 code, the real-move benchmark worlds (`/home/user/long`), the ship outputs and the local tags.
  - A 5-hour usage stop that evening killed the local builders. Work restarted at 02:02 UTC on 12-21.
- **`respawnfix`** (branch, 041899c), not yet merged.
  - Agent bodies spawn, respawn, rejoin and recall onto safe floor in a random column within ±10 tiles of the spawn point (widening to about 40 if needed).
  - Agents are told when the spawn point sits over a drop, and digging under the spawn column gets a warning.
  - Switches: `LEVY_SPAWNSPREAD`, `LEVY_SAFERESPAWN`, `LEVY_SPAWNDIGWARN`.
  - Its full lab is rerunning after ShipWorld was recreated.
  - Known gap: on world load, saved bodies are placed on the world spawn tile, a path the fix doesn't cover. It is queued with the `agentevents` builder, which also sends death messages to every agent world-wide, as players see them in chat.
- **`movepass4r`** (Opus builder, pushed per commit) redoes the lost movepass4 fixes behind switches and goes on: rope-climb stalls, digging under trees and clutter, bridges that mine a block in the way. It is not merged, and its gates have not run.
- **`worlds-1220`** regenerates AdaCmp from its recipe and re-baselines the real-move benchmark on 3.1.27 ("regen327"). Because Calamity worldgen isn't bit-repeatable, it compares crops rather than hashes. When the builder was stopped, segments 1-3 of the baseline were done; the coordinator was finishing the squad part.
- **The squad run** (child session, branch `run-1220-squad`) restarted at 02:15 UTC with the respawn fix cherry-picked, and continues until 12-21 17:00 UTC with the observer and 30-minute checkpoints. **The solo runs** (`run-1220-solo`): three Opus Ada runs started 02:05 UTC, ending about 03:46.
- **Waiting on Eve:**
  - which ordinary-levy movement proposals to apply;
  - her PC tests: SP_TEST.md, voices on Windows, give to a human, Magic Storage on her version;
  - the wage-mutiny default (a discrepancy this doc found; not yet put to her).
- **Planned:**
  - move agent mode out of Levy into its own Levy-family **submod** after the current builders land, so a public Levy isn't bloated (12-08). Eve names it. Not started;
  - for the next runs, not mid-run: a GUIDE line of player common sense (a small night shelter instead of 150-tile shafts; follow caves for ore) and a seed with a cave mouth near spawn.
- **Ideas Eve floated** (not orders):
  - a Wall of Flesh squad run with about 10 agents (her "big thing");
  - repeatable experiments that fork a saved moment;
  - "will a busy AI drop its task to help a player in trouble?" Eve wants to watch them play first. Her later design: a standing order, then a boss summon appears in chat, to see who comes and whether they raise the conflict;
  - a research write-up of agent mode.

---

## Appendix A: every release, one line each

Dates are 2026, from the first commit that carried the version. Content comes from the version commits and the merges between them.

**3.1.x** is in section 5.

**3.0.x**
- 3.0.9 (11-17) Regroup & engage order; Spectator forfeit; recorder format 11 (commander shots); custom levy death texts; per-weapon army DPS sweep; dead projectile-AI hook found (`megagun`); Warbands 0.6.1 (bands hold during boss fights).
- 3.0.8 (11-17) always-on performance analyzer, `/levyperf`, post-fight lag popup, Lower levy effects.
- 3.0.7 (11-16) weapon-origin puppet for soldier shots; summon-loop fix.
- 3.0.6 (11-16) hostile pair cull and gear dormancy for calm levies (idle-army performance).
- 3.0.5 (11-16) fight analyzer (format 10), post-fight report, "The line is breaking!" warning.
- 3.0.4 (11-16) a hostile shot against a levy is decided by the hit test before mod hooks (performance).
- 3.0.3 (11-16) text and number boxes fixed; one ground search per follower teleport; take weapons back from levies in the Armory; block-breaking Confirm/Cancel warning.
- 3.0.2 (11-16) autosave and the player-slot swap made mutually exclusive.
- 3.0.1 (11-15) NPC-voiced officer lines; punchy battle shouts.
- 3.0.0 (11-15) player parity for damage taken, player-rule regen and potions, fall damage and hazards on, the Spectator bet (section 5).

**2.0.x**
- 2.0.67 (11-15) Twins/Leviathan share one downed state for the Spectator; Redemption audit; Destroyer and Moon Lord kill fixes; parity audit (docs).
- 2.0.66 (11-15) Deerclops and bees target levies under Calamity; Spectator no longer vetoes hostile shots at the army.
- 2.0.65 (11-15) Wings and Boots slots for every levy; thorns break on levy contact; recorder format 9.
- 2.0.64 (11-15) levies take contact damage exactly where a player would (`bosshitbox`); levies cross Leviathan charge lanes.
- 2.0.63 (11-15) shop lag fix; the army never alters the world (Armory consent); conjured creatures never aim at players; Empress targets levies; real whip projectiles; Warbands 0.6.0.
- 2.0.62 (11-14) ring formation; Wall of Flesh parts target levies; machines fire the weapon's real shot; pylon-network officers; automatic fight recording.
- 2.0.61 (11-14) IdentityGuard (other mods never see a levy dummy as the local player); per-levy gear cadence; platform-row spread.
- 2.0.60 (11-14) sell freeze fix; LuiAFK shop repairs; toolchain scripts saved in `tools/ship`.
- 2.0.59 (11-13) Armory Relay links anywhere and serves 50 tiles.
- 2.0.58 (11-12) modded summon staves cast through their own Shoot.
- 2.0.57 (11-12) machine launcher rounds fixed; machine rounds never touch the player.
- 2.0.56 (11-12) Holding Banners and the Hold the banners order; Free Rein leash and pastimes.
- 2.0.55 (11-12) travel lab; Fizz rework; rogue stealth policy; tooltips in vanilla style; QoL batch; Warbands 0.5.0.
- 2.0.54 (11-11) hooks never anchor on closed doors; winged levies fly arcs.
- 2.0.53 (11-11) army shots skip out-of-reach NPCs (perf); GoPro camera slot; gender-neutral lines; Warbands 0.3.0-0.4.1 (event bands).
- 2.0.52 (11-11) crowd: one summon item for non-summoners, entity budget, army sound caps.
- 2.0.51 (11-10) the Camper is a last-resort accessory (crowd work in progress).
- 2.0.50 (11-10) summoners get summon weapons first; class-useful accessories.
- 2.0.49 (11-10) lava catch for airborne levies, safer grappling, wing hold and release.
- 2.0.48 (11-10) Warbands: hostile levies run Levy's brain; 20 band types; provisions art.
- 2.0.47 (11-10) provisions re-theme (Fizz, Iceberg); loot and spawn audit; command points from bosses actually beaten; summon slots and Clear out.
- 2.0.46 (11-10) provisions: army meals, drinks.
- 2.0.45 (11-10) home Barracks re-derived after a world load (orders work on the first load).
- 2.0.44 (11-10) per-levy order delivery hardening and an order audit; `/levyaudio`.
- 2.0.43 (11-09) chain hook climbing, hook-jumps, lava fall-catch.
- 2.0.42 (11-09) Biome Blade attunements.
- 2.0.41 (11-09) combat fixes: cursor-reading shots, melee commits to bosses, rogue stealth.
- 2.0.40 (11-09) Combat Drone item (Mechanization 0.10.0); Static Camera fixes; pylon links.
- 2.0.39 (11-09) a pylon network links a settlement by area.
- 2.0.38 (11-09) wall-climb gear; route-planner drop fix.
- 2.0.37 (11-08) hooks in routing; climb out of pits; swim to shore.
- 2.0.36 (11-08) Calamity Ark family in levy hands.
- 2.0.35 (11-08) whole-trip route planner.
- 2.0.34 (11-08) officers from every town on the pylon network; levylab kit; accessory upgrade graph.
- 2.0.33 (11-08) Barracks Keg, Case of Stout and Rum Cooler; drunk sway.
- 2.0.32 (11-08) ales rebalanced; Champions and Men-at-Arms ungated; Meteor Beacon; commander Rage/Adrenaline upgrades apply to levies.
- 2.0.31 (11-07) Seeker scans 300×300 tiles.
- 2.0.30 (11-07) Seeker can look for any item.
- 2.0.29 (11-07) order hotkeys reach 150 tiles; silent guns fixed (sound throttle overflow).
- 2.0.28 (11-07) orders hold while engaged; Eve's first dialogue batches; bosses target soldiers by default (first kill solo).
- 2.0.27 (11-07) staves, sentries and whips rank on damage; rank audit.
- 2.0.26 (11-07) minion staves rank on damage; one mobility accessory first.
- 2.0.25 (11-07) the door custodian closes doors.
- 2.0.24 (11-07) hook chain draw, extra-jump side effects, row spread, fight zone.
- 2.0.23 (11-07) best-ammo Armory; Slime God and boss-spawned NPCs target levies; army sound throttle.
- 2.0.22 (11-07) Events fear model as default; formation defence; base buffs reach levies.
- 2.0.21 (11-07) armour visual effects; gear in recordings.
- 2.0.20 (11-07) recorder format 5 and viewer; replay site; fear-model options.
- 2.0.19 (11-07) mana-aware weapon issue; holdouts; sentry targeting.
- 2.0.18 (11-07) player-parity hit immunity; routed leash; Skeletron fixes.
- 2.0.17 (11-07) Calamity cursor-reading and holdout weapons work from levies.
- 2.0.16 (11-07) worm spread; boss minions retarget.
- 2.0.15 (11-07) blocked contact blades use a ranged sidearm against bosses.
- 2.0.14 (11-07) Spectator holds in Calamity Rev/Death; boss minions target levies.
- 2.0.13 (11-07) boss-fight mobility round 3.
- 2.0.12 (11-07) **fight recorder** (`/levyrec`) and viewer.
- 2.0.11 (11-07) air mobility; Mechanization 0.9.1.
- 2.0.10 (11-07) Armory Relay; Spectator 2; drones fly through platforms.
- 2.0.9 (11-07) Spectator fixes; short-reach melee fix.
- 2.0.8 (11-07) set-bonus abilities, Rage/Adrenaline, hook-chain fix, contact-blade penalty.
- 2.0.7 (11-06) drop options (Dungeon Spirits); Wulfrum and rogue fixes.
- 2.0.6 (11-06) worst-first gear upgrades; set-bonus detection.
- 2.0.5 (11-06) start with 10 levies; position-based early growth (14 since 11-10).
- 2.0.4 (11-06) the in-game Field Manual; teammate items; Armory intake fixes.
- 2.0.3 (11-06) hotfix: filter-bar crash on load; Mechanization 0.8.1.
- 2.0.2 (11-06) real modded minions with a flood guard.
- 2.0.1 (11-06) logistics search and filter; craft browser; pylon reach.
- 2.0.0 (11-06) **Levy 2.0**:
  - Armory tabs (Items, Rules, Vanity, Logistics), targeted reforge;
  - officers 2;
  - GoPro, cameras, map orders, Mind Link;
  - Old One's Army staves and drinks;
  - alt-fire;
  - progression assistance;
  - settings and setup;
  - Mechanization 0.8.0.

**1.x**
- 1.8.0 (11-06) Armory rule list and item info panel; banners buff levies; scarce ammo shared back.
- 1.7.8 (11-05) levies match player speed exactly; found weapons rank above crafted; aim accuracy option.
- 1.7.7 (11-05) Balanced ranking is the default.
- 1.7.6 (11-05) levies carry and use grappling hooks.
- 1.7.5 (11-05) weapon ranking is a config choice.
- 1.7.4 (11-05) healing works both ways.
- 1.7.3 (11-05) class-matched weapons (rogue, bard and healer are real classes); levy gear ticks like a player's.
- 1.7.2 (11-05) fair ammo sharing; reliable platform drops.
- 1.7.1 (11-05) weapon effects start at the levy (owner puppet).
- 1.7.0 (11-05) biome mirror, bard renown, share-based progression; Mechanization 0.7.0.
- 1.6.11 (11-04) target dummies mirror the commander's biome.
- 1.6.9 (11-04) levies shoot damageable orbs; female hurt sound.
- 1.6.8 (10-26) turrets and drones stop firing thorn lines through terrain.
- 1.6.7 (10-26) combat drones move to Mechanization 0.6.0.
- 1.6.6 (10-26) Thorium healer weapons rank by healing value.
- 1.6.5 (10-26) per-officer reactive dialogue.
- 1.6.4 (10-26) bard aim fix.
- 1.6.3 (10-25) officers obey posture and orders; talk-to dialogue.
- 1.6.2 (10-25) bard instruments' real sounds; real empowerments.
- 1.6.1 (10-25) officer summoner roster (Clothier, Wizard, Zoologist, Cyborg, Witch Doctor).
- 1.6.0 (10-25) every officer fires a real weapon; Pirate crew and cannon.
- 1.5.1 (10-25) the player's Thorium heals and empowerments reach levies.
- 1.5.0 (10-25) Thorium depth: healer taxonomy, per-soldier inspiration.
- 1.4.9 (10-25) Thorium compat folded into Levy (weak reference).
- 1.4.8 (10-25) a summon staff in the sidearm slot issues to any class.
- 1.4.7 (10-25) drones follow patrol banners.
- 1.4.6 (10-25) Thorium Bard and Healer (separate LevyThorium 0.1.0).
- 1.4.5 (10-25) officers fire their real weapon.
- 1.4.4 (10-25) officers paid from the whole settlement.
- 1.4.3 (10-25) Mechanization 0.3.0 (enemy aggro, caster turrets).
- 1.4.2 (10-25) modded-class weapons (first Thorium and Calamity compatibility).
- 1.4.1 (10-24) Zenith soldiers stand off at camera range.
- 1.4.0 (10-24) Engineering combat drones.
- 1.3.9 (10-24) watchdog names the render culprit.
- 1.3.8 (10-24) climb to high ground; fly more against flyers.
- 1.3.7 (10-24) officer rebuild; HP cap 500 and mana 200; militia guides.
- 1.3.6 (10-24) watchdog covers drawing.
- 1.3.5 (10-24) sky-drop weapons; demote and demobilize; map markers.
- 1.3.4 (10-23) set bonuses; Moon Lord targeting.
- 1.3.3 (10-23) moon-boss freeze fix; flat economy.
- 1.3.2 (10-23) held-beam kill freeze hotfix.
- 1.3.1 (10-23) officer avatars render via vanilla.
- 1.3.0 (10-23) eight officers (Princess, Dryad, Goblin Tinkerer, Tax Collector, Demolitionist, Arms Dealer, Merchant, Painter).
- 1.2.1 (10-23) Pirate officer.
- 1.2.0 (10-23) Guide and Angler officers; boss-gated slots.
- 1.1.0 (10-22) officer avatar rework.
- 1.0.4 (10-22) Armory status line.
- 1.0.3 (10-22) Skeletron and Skeletron Prime excluded from soldier targeting.
- 1.0.2 (10-22) summoner loadout fix.
- 1.0.1 (10-22) downed bosses backfilled from vanilla flags.
- 1.0 (10-22) **Levy 1.0**.

**0.x**
- 0.9.56 (10-22) guide caps; officer foundation (the Nurse).
- 0.9.55 (10-22) the 1.0 batch: armour effects, dialogue, lunar weapons, aggro, polish.
- 0.9.54 (10-22) Chlorophyte Crystal Leaf, Stardust.
- 0.9.53 (10-22) Stardust Dragon as a real minion.
- 0.9.52 (10-22) scoring and aim fixes; two whips; Shroomite steering.
- 0.9.51 (10-22) scoring and bullet-aim fixes.
- 0.9.50 (10-21) boss aggro toggle; real minions.
- 0.9.49 (10-21) weapon and armour class reconciliation.
- 0.9.48 (10-21) skyfall staves.
- 0.9.47 (10-21) coherent-kit loadouts.
- 0.9.46 (10-21) Discipline means better aim; summoners form up; Spectre mask bonus.
- 0.9.45 (10-21) Elf Melter flames.
- 0.9.44 (10-21) sidearm cap; reset-loadouts button.
- 0.9.43 (10-21) Armory search and filters.
- 0.9.42 (10-21) fluid loadouts across classes.
- 0.9.41 (10-21) hearts and stars on soldier cards.
- 0.9.40 (10-21) **wage mutiny**.
- 0.9.39 (10-21) burst-fire weapons; Spore Sac.
- 0.9.38 (10-21) Barracks UI polish, roster sort and filter.
- 0.9.37 (10-20) resizable Barracks panel.
- 0.9.36 (10-20) soldiers auto-upgrade to better weapons.
- 0.9.35 (10-20) deploy-and-persist weapons.
- 0.9.34 (10-20) Rainbow Gun flood fix.
- 0.9.33 (10-20) beam swords; wings build speed.
- 0.9.32 (10-20) ranged soldiers reach further.
- 0.9.31 (10-20) melee visuals; even Spread Out.
- 0.9.30 (10-19) swing facing, melee contact distance, mana regen.
- 0.9.29 (10-19) tier 1 review fixes.
- 0.9.28 (10-19) item-loss fixes.
- 0.9.27 (10-19) reusable melee throwers.
- 0.9.26 (10-19) alt-fires; Zenith and sentry classifier batch.
- 0.9.25 (10-19) throwing weapons and bombs.
- 0.9.24 (10-19) Soul Drain and Medusa drivers; mage mana economy.
- 0.9.23 (10-19) channel-guided missiles.
- 0.9.22 (10-19) held-projectile weapons run their real AI.
- 0.9.21 (10-19) armour-class and sentry sidearm fixes.
- 0.9.20 (10-19) soldier aggro wired (taunt gear works).
- 0.9.19 (10-19) movement visuals and sounds.
- 0.9.18 (10-19) sentry weapons.
- 0.9.17 (10-19) active whips; bulk reforge.
- 0.9.16 (10-19) melee sidearms, yoyos, flails, verticality.
- 0.9.15 (10-19) Serpent's Spear works.
- 0.9.14 (10-19) buff potions limited to issue slots.
- 0.9.13 (10-19) soldiers drink potions from the Armory.
- 0.9.12 (10-19) no owner-locking weapons issued.
- 0.9.11 (10-19) softcore soldiers keep their ammo.
- 0.9.10 (10-19) soldiers dodge dangerous bodies.
- 0.9.9 (10-19) militia defend their town.
- 0.9.8 (10-18) Flying Knife persists.
- 0.9.7 (10-18) vanilla HP progression; no grade cap.
- 0.9.6 (10-18) militia gear deletion fixed.
- 0.9.5 (10-18) Flying Knife seeks and returns.
- 0.9.4 (10-18) clear-focus toggle.
- 0.9.3 (10-18) one Focus attack order.
- 0.9.2 (10-18) Focus Attack; station buffs.
- 0.9.1 (10-18) cover, high ground, mimic avoidance.
- 0.9.0 (10-18) AI batch: weapons, targeting, aggro.
- 0.8.9 (10-18) radio-aware order hints.
- 0.8.8 (10-17) Mechanica summon compatibility.
- 0.8.7 (10-17) channelled modded weapons (Mechanica).
- 0.8.6 (10-17) Magic Storage integration (supply side).
- 0.8.5 (10-17) Command Radio; pylon armory sharing.
- 0.8.4 (10-17) Spoils: soldiers loot coins into the treasury.
- 0.8.3 (10-17) militia death no longer deletes kit.
- 0.8.2 (10-17) hardmode feedback batch.
- 0.8.1 (10-16) Terra Blade and Horseman's Blade effects.
- 0.8.0 (10-16) minion trails; ranged minions; on-hit audit.
- 0.7.0 (10-16) summoner soldiers (the build still committed as `levy-mod/Levy.tmod`).
- 0.6.0 (10-16) Armory sort; wider weapon compatibility; tier-aware ranking.
- 0.5.5 (10-16) militia field cap.
- 0.5.4 (10-16) boss call-out musters only near a player.
- 0.5.3 (10-16) safe spawn and spawn grace.
- 0.5.2 (10-16) Armory gear-loss drain fixed.
- 0.5.1 (10-15) Free Rein.
- 0.5.0 (10-15) Spread Out, Search & Destroy, Focus Target.
- 0.4.0 (10-15) aerial engagement; nameplate toggle.
- 0.3.0 (10-15) AI and movement overhaul; per-unit loadout menu.
- 0.2.0 (10-15) first combined playtest drop.
- 0.1.0 (10-14/15) the mod skeleton from PLAN.md, moved into `levy-mod/`.
