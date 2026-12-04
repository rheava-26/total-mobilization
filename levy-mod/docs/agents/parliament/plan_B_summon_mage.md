# Plan B: one evil-biome campaign, then the Underworld (6 mages + 4 summoners)

The designer removed the assigned leaning, so this is the plan I think is best for the setup. No boss
is treated as required. Each boss I fight is justified against the cheaper alternative, and there is a
full no-boss fallback (section 3.4).

**Tags.** **(V)** means I checked it in the decompiled Calamity code at
`scratchpad/calcode/src` (Calamity 2.x, matching the `.tmod` in `/home/user/shipcal/save/Mods`) or in
the decompiled vanilla `tModLoader.dll` (ItemID, NPC.SpawnWOF, ItemDropDatabase). **[?]** means not
verified. Anything without a tag is common vanilla knowledge that I'm confident in but did not re-check.

---

## 0. The facts this plan is built on

**From the code (V)**
- **The Wall in Death mode** (`WallOfFleshAI.cs`). Base speed is `2 + 4·(1 − life%)` px/frame, times
  1.1 in Death. A distance factor then scales it:
  - **Closer than 40 tiles (640 px):** the Wall **slows down**. The factor falls linearly to 0.4 at about
    21 tiles.
  - **Farther than 40 tiles:** Death adds up to +4 px/frame, rising between 40 and 100 tiles.
  - **More than 60 tiles away (960 px) for a short time:** the Wall **charges at 3.25× speed** until it
    is back within 40 tiles. The time allowed is 150 frames at full HP and about 20 frames at low HP.
    This is the designer's "it charges if you get too far".
  - In Death it fires demon sickles from the start, and it spawns more leeches as its HP drops.
  - Its HP is **×2** in Rev/Death (`RevDeathStatChanges`, case 113).
  - If its target is dead and nobody else can be targeted, it **despawns after about 3 s**. It also
    despawns at the world edge.
  - **Design consequence:** fight at **24–36 tiles** from the Wall's face. The Wall then moves at
    roughly 0.5–0.8× of its base speed, and you stay outside the Hungry's leash (≈19 tiles [?]).
- **Wall spawn** (vanilla `NPC.SpawnWOF`). The doll's lava position sets the side: left half of the
  world means the Wall spawns toward the left edge and walks right. The spawn point is pushed out
  until no *player* is within 75 tiles. If Levy bodies aren't `Main.player`, the Wall spawns right at
  the doll. Either way the plan stands the team 35+ tiles toward the world centre before the throw.
- **Calamity summoner penalty.** Minion damage is ×0.75 while you hold a non-summon weapon
  (`SummonerCrossClassNerf`). Pickaxes, axes and hammers are exempt. So **summoners can mine and build
  with full-strength minions**, but mage/summon hybrids are bad.
- **Aerialite** generates disenchanted (needs pick power 110). It becomes minable (pick 65) **only after
  the first Hive Mind or Perforators kill** (`AerialiteOreGen.Enchant`). The Hive Tumor and Perforator
  Cyst spawn naturally on evil-biome ground and summon the boss when killed. That avoids the Teratoma,
  which itself needs 7 Aerialite Bars. Aero Slimes in the sky drop 10–26 Aerialite Ore after that
  kill, with no pickaxe needed.
- **Calamity pick powers:** Platinum Pickaxe 55, Nightmare Pickaxe 66, Silver 50, Marnite Obliterator 59.
  Reaver Shark and Deathbringer are unchanged. Hellstone needs 65, so **hellstone effectively requires
  Shadow Scales or Tissue Samples**.
- **Evil-boss materials without treasure bags.** In Master, each EoW segment has a 1/10 chance to drop
  1–2 Shadow Scales and a 1/3 chance to drop 1–2 Demonite Ore. Each BoC Creeper has a 1/4 chance to
  drop 1–2 Tissue Samples. So scales and tissue arrive **even if Levy bodies never get bags**. Hive Mind
  and Perforators put their loot in the Normal-mode rule, so in Master it is bag-only [?].
- **Calamity adds pre-hardmode recipes for mobility accessories (V):**
  - Hermes Boots: 10 Silk + 5 Swiftness Potion @Loom
  - Aglet: 5 Copper/Tin Bar @Anvil
  - Anklet of the Wind: 15 Jungle Spores + 5 Cloud + 5 Pink Gel @Anvil
  - Cloud in a Bottle: Bottle + 30 Cloud + 2 Feather @Anvil
  - Blizzard in a Bottle: Bottle + 15 Cloud + 30 snow + 3 Feather
  - Sandstorm in a Bottle: Bottle + 15 Cloud + 40 sand + 3 Feather
  - Lucky Horseshoe: 8 Gold/Platinum Bar @Anvil
  - Lava Charm: 3 Lava Bucket + 5 Obsidian + 5 Gold/Platinum Bar @Anvil
  - Ice Skates: 3 Flinx Fur + 5 Iron/Lead Bar @Loom
  - Water Walking Boots: 5 Leather + 5 Water Walking Potion @Loom
  - Slime Staff: 6 Wood + 40 Gel @Anvil
  - Finch Staff: 1 Bird + 8 Wood @Work Bench
  - Wand of Sparking: 5 Wood + 3 Torch + 1 Fallen Star @Anvil
  - Shiny Red Balloon: White String + 10 Cloud @Solidifier. The Solidifier is a King Slime drop, so this
    one is out.
- **Weapon numbers (V)** (Calamity sets these on vanilla items):
  - Demon Scythe 28, Water Bolt 23, Magic Missile 23 (use time 10), Space Gun 23, Emerald Staff 27,
    Flamelash 36, Musket 22.
  - Bee Gun is only 11 and Minishark only 4. Don't chase either.
- **The Cauldron (V).** 56 damage, 30 mana, use time 60, lava bombs that split. Mana cost is
  **×0.2 in the Underworld** (6 mana per cast). Recipe: Lava Bucket + 8 Hellstone Bar + 20 Obsidian +
  20 Ash Block @Anvil. It is the best Wall weapon a pre-hardmode mage can make cheaply, and it is
  made *for* the Underworld.

**From the Levy boss labs in the scratchpad (`prehm_tab.md`, `hm_tab.md`, `labsets/wof/index.txt`)**
- **Wall of Flesh, Master+Death:** 28 Levies with on-tier gear won 4/4 in about 33–35 s with 0 deaths.
  With gear one tier lower they won in 41 s, again with 0 deaths. The Wall itself isn't the hard part;
  gear and logistics are.
- **Hive Mind and Perforators, Master+Death:** 100% wins, 28–32 s, with 22–24 Levies. **EoW (Expert):**
  100% with 13. **BoC (Rev):** 50–80%, with about 7 deaths per fight.
- **Eye of Cthulhu, Death:** 50–60% wins and about 8 deaths per fight with 11 Levies. **Desert Scourge
  (Expert):** 0/26 wins. **Queen Bee (Rev)** and **Skeletron (Expert):** 100%.
- **Caveat:** the labs used larger armies (13–28) and given kits. With 10 bodies and found gear, every
  fight is harder than the table says.

---

## 1. Class split: 6 mages, 4 summoners

**Why mages are the core.** The best cheap pre-Wall weapon is a mage weapon built for exactly this
fight: The Cauldron at 6 mana per cast in the Underworld. The mage tree is also deep without bosses:
Emerald or Diamond Staff, Mana Rose, Space Gun, Demon Scythe, Hellwing Staff, Flare Bolt. Mana is the
usual mage problem, and the Cauldron removes it at the Wall.

**Why exactly 4 summoners.** They are the workers. Tools don't trigger Calamity's summoner penalty, so a
summoner digging the hellevator, building the bridge or mining hellstone has full-strength minions
guarding them while they work. That is the most dangerous part of the run in Death, because dangerous
Underworld enemies spawn while you dig [?]. At the Wall, minions add damage that doesn't depend on the
AI's aim and keeps landing while their owner dodges.

**Why not rangers or rogues.** Calamity cut Minishark to 4 damage and Bee Gun to 11. Ranged's good
pre-Wall guns (Phoenix Blaster, Molten Fury) need the dungeon or a lot of hellstone, and its ammo is a
logistics tax. Rogue stealth play is the kind of micro I trust least to an automated combat AI. If the
labs show Levy is clearly better with one class, that overrides this split. Check it in the planning
chat.

| Agent | Class | Phase-1 job | Phase-3 job |
|---|---|---|---|
| **M1 "Quartermaster"** | Mage | Base: crafting stations, NPC apartments, storage, herb planters, potions, fishing; keeps the job board | Brews every Wall kit; crafts Cauldrons and Wings as materials land |
| **M2** | Mage | West deep caverns: life crystals, chests, ores, cobwebs, Blinkroot | Hellstone team |
| **M3** | Mage | East deep caverns: same | Bridge team |
| **M4** | Mage | West surface + desert: surface chests, cactus, Antlion Mandibles, Amber, sand, Waterleaf, Palm Wood | Voodoo Demon and Demon Scythe hunter, Fireblossom |
| **M5** | Mage | East surface + evil-biome scout: maps orbs and hearts and chasms; Rotten Chunks or Vertebrae, Deathweed | Sky team (Aerialite) |
| **M6** | Mage | Mid-depth crawl outward from the hellevator side tunnels: crystals, Fallen Stars at night | Sky team (Aerialite) |
| **S1** | Summoner | Hellevator digger (top half) | Bridge lead |
| **S2** | Summoner | Hellevator digger (bottom half, starting from the deepest cave reachable under the shaft line) | Hellstone lead |
| **S3** | Summoner | Jungle: spores, vines, stingers, Rich Mahogany, Moonglow, Nature's Gift or Jungle Rose, jungle chests (Anklet, Staff of Regrowth [?], Flower Boots) | Hellstone team |
| **S4** | Summoner | Sky islands (Cloud, Feathers, Skyware chests), then snow (Flinx Fur, Shiverthorn, ice chests) | Bridge team |

---

## 2. Gear progression per class

### 2.1 Shared baseline (everyone, by the end of Phase 1)
- **Pickaxe:** Copper start, then Iron/Lead, then Gold/Platinum (55 (V) for Platinum), then
  Nightmare/Deathbringer for the four hellstone and Aerialite miners.
- **Armor:** whatever metal you find, up to Gold/Platinum (around 16–25 defense [?]).
- **Utility:**
  - Magic Mirror (underground chests), or 5 Recall Potions as a fallback.
  - Lucky Horseshoe (V-craftable from 8 Gold/Platinum Bar). This makes hellevator drops free.
  - 99 torches, 50 platforms, 100 rope, a grappling hook (any gem hook, or a found hook).
- **Mobility:**
  - Cloud in a Bottle, crafted (V) from S4's sky clouds and feathers, or found.
  - Speed boots: found Hermes/Flurry/Sailfish/Dunerider, or the crafted Hermes Boots (V) from
    10 Silk + 5 Swiftness.
  - Aglet (V: 5 copper bars). It's cheap.

### 2.2 Mage progression

| Phase | Weapon (source) | Armor | Key accessories |
|---|---|---|---|
| 1, early | **Wand of Sparking** (V-craft: 5 Wood + 3 Torch + 1 Fallen Star). Then the best gem staff by local ore: **Emerald Staff** (27 dmg (V); 8 Emerald + 10 Tungsten Bar [?]) > Ruby (Gold) / Diamond (Platinum) / Amber (Fossil) [?] | Gold/Platinum, or Wizard Hat if found [?] | Cloud in a Bottle, Aglet, Band of Regeneration (chest) |
| 1, late | **Mana Rose** (V: 20 dmg; Nature's Gift *or* Jungle Rose + Mana Crystal + 5 Moonglow @Anvil; S3 brings the parts). **Frost Bolt** if a Bookcase is available (V: 25 dmg, bounces; 20 ice + 10 snow + 2 Shiverthorn + Sapphire @Bookcase) | Same, or Jungle armor [?] | Band of Starpower (orb loot) [?], Mana Flower [?] |
| 2 (evil campaign) | Same, plus **Space Gun** if a meteorite fell (23 dmg (V); 20 Meteorite Bar [?]) | **Shadow / Crimson armor** (Demonite/Crimtane + scales/tissue [?]) if materials are spare; otherwise stay in metal | same |
| 3 (Underworld) | **The Cauldron** (V) ×6. Backup by availability: **Demon Scythe** (V 28; drops from Demons and Voodoo Demons [?]) > **Flare Bolt** (V: 10 Hellstone Bar + 5 Fireblossom + Ruby @Bookcase) > **Hellwing Staff** (V: 10 Hellstone Bar + 10 Ash Wood @Anvil) > **Tradewinds** (V: 10 Aerialite Bar @Bookcase) > Space Gun / Emerald Staff | **Aerospec Hat + Breastplate + Leggings** (V: 10/20/15 Aerialite Bar + 1/2/2 Feather). The set gives reduced mana cost, move speed, magic crit, no fall damage, and homing feathers when hit hard. Defense is only 3/7/6, so swap the hat for a metal helmet if the lab shows Levies dying to chip damage | **Skyline Wings** (V: 10 Aerialite Bar + 5 Feather @Anvil), **Feather Crown** (V: Gold/Platinum Crown + 8 Aerialite + 8 Feather), **Harpy Ring** (V: 5 Aerialite + 5 Feather) |

**Mage loadout at the Wall**
- **Weapons:** Cauldron in the hotbar first, best backup second.
- **Accessories (6, or 7 if Master's slot works for Levies [?]):** Skyline Wings · speed boots (Hermes,
  or Lightning Boots if a Goblin Tinkerer exists) · Cloud in a Bottle · Lava Charm (V-craft) or
  Obsidian Skull · Band of Regeneration or Mana Flower · Feather Crown or Harpy Ring.
- **Mana:** ≥ 100 max (4 Mana Crystals). The Cauldron costs only 6 per cast down there.

### 2.3 Summoner progression

| Phase | Weapon (source) | Armor | Key accessories |
|---|---|---|---|
| 1 | **Finch Staff** (V-craft: Bird + 8 Wood) → **Slime Staff** (V-craft: 6 Wood + 40 Gel). **Sun Spirit Staff** (V: 22 dmg; 5 Amber + 3 Antlion Mandible + 10 Palm Wood @Anvil; grows stronger with repeated summons) for S1, S2 and S4 from M4's desert haul | Metal | Wulfrum Battery (V: +7% summon damage; Wulfrum enemy drop [?]) |
| 1, late | **Belladonna Spirit Staff** (V: 22 dmg; 4 Vine + 5 Jungle Spores + 8 Stinger + 25 Rich Mahogany @Anvil) for all 4 | **Flinx Fur Coat** (+1 minion [?]; Flinx Fur + Silk + Gold/Platinum [?]) | Same |
| 2 | Same | Same | **Spirit Glyph** (V: 5 Diamond + 15 Obsidian; minion hits grant summon damage, defense or regen) if diamonds allow |
| 3 | **Imp Staff** (vanilla: 17 Hellstone Bar @Anvil [?]) as the main minion. **Cinder Blossom Staff** (V: 10 Hellstone Bar + 10 Ash Wood + 5 Fireblossom; one flower) if bars are spare | **Aerospec Helmet (summon) + Breastplate + Leggings** (V: +1 max minion, summon damage, a Valkyrie minion) | Skyline Wings, same as mages |

**Summoner loadout at the Wall**
- **Minions:** Imps in most slots, plus a Belladonna spirit if the staff is fine mixed [?].
- **Minion count:** base 1 + Aerospec +1 + Flinx Fur Coat +1 [?] (if not in Aerospec, wear the coat
  instead of the breastplate) + Summoning Potion +1. That's 3–4 minions plus the Valkyrie.
- **Always hold the Imp Staff** to avoid the ×0.75 penalty. **No whips at the Wall:** their reach would
  put the summoner inside the Hungry's leash.
- **Accessories:** Skyline Wings · speed boots · Cloud in a Bottle · Lava Charm · Spirit Glyph or Band
  of Regeneration · Wulfrum Battery.

### 2.4 Things we deliberately don't chase
- Bee Gun (11 dmg (V)) and Minishark (4 dmg (V)).
- Statigel armor (Slime God) and Victide (Desert Scourge / Sunken Sea).
- Dungeon loot (Skeletron), Shield of Cthulhu (EoC).
- Counter Scarf: it's sold by the Clothier (V), so it needs Skeletron.
- OOA sentries.

---

## 3. Bosses: which ones, in what order, and why

### 3.1 What we fight: one "evil-biome campaign" (≈ T+0:55 to T+1:35)

All 10 agents go to the evil biome M5 mapped. Order:
1. **Smash 2 Shadow Orbs / Crimson Hearts.**
   - Loot: Musket/Undertaker, Band of Starpower or Panic Necklace, Vilethorn/Crimson Rod, Ball O' Hurt
     [?].
   - It sets the meteorite flag, so a meteorite may land at night and give M-tier Space Guns [?].
   - It may trigger a Goblin Army later; see contingencies.
   - **Don't smash the third orb yet.**
2. **Hive Mind or Perforators.** Wait on evil ground for a Hive Tumor or Perforator Cyst to spawn
   naturally (V), then break it.
   - **Why:** it is the only route to **Aerialite (V)**, which gives pre-Wall **flight for all 10**
     (Skyline Wings), Aerospec armor, Tradewinds and Feather Crown. Flight is the biggest single safety
     upgrade for the Underworld and the Wall.
   - The lab shows these are the easiest Calamity bosses in Master+Death (100%, ~30 s).
   - Drops (Dank Staff, Shaderain Staff, Blood Bath, Flesh of Infidelity, Demonite/Crimtane Bars) are
     bag-only in Master [?]. Treat them as a bonus.
3. **Smash the third orb, which summons EoW or BoC.**
   - **Why:** Shadow Scales or Tissue Samples (V) give a **Nightmare (66) or Deathbringer pickaxe**,
     which unlocks **hellstone** (Cauldron ×6, Imp Staff ×4, Hellwing/Flare Bolt) **and** the
     enchanted Aerialite (pick 65).
   - Expect ~10 scales per EoW kill from segments alone (V math: about 70 segments × 1/10 × 1.5 [?]).
     Each Nightmare pickaxe needs 6 [?], so plan **2 pickaxes per kill**. A second kill, from Worm Food
     or another orb trio [?], gets the other 2.
   - BoC Creepers: about 20 [?] × 1/4 × 1.5 ≈ 7 Tissue per kill (V rates).
   - Demon Heart (+1 accessory slot) only comes if Levies receive bags [?].

**Why this is worth roughly 40 minutes.** Without it, the best Wall weapons are a 27-damage gem staff or
lucky Demon Scythes, and nobody flies. With it, every mage carries a 56-damage splash weapon that costs
6 mana down there, and everyone has wings. In my judgment it halves the Wall fight's length, and with it
the time spent at the deadly low-HP speed tier. It also turns one wipe-prone bridge sprint into a
controllable fight.

### 3.2 What we skip, and why

| Boss | Why skip |
|---|---|
| **Eye of Cthulhu** | Lab: 50–60% wins and ~8 deaths per fight in Death. The value (Shield of Cthulhu, bag-only; Deathstare Rod) is low. If it spawns naturally ("You feel an evil presence…"), everyone goes underground and lets dawn remove it [?] |
| **King Slime** | Low value (Solidifier → balloon). Royal Gel is bag-only |
| **Queen Bee** | Bee Gun is nerfed to 11 (V). Hive Pack and Bee armor don't beat the Aerospec route. Easy (lab 100%) but a 20+ min detour |
| **Skeletron** | Needs night. The dungeon in Death is deadly. Its prizes (Water Bolt, Counter Scarf via Clothier, Shadow Key → Flamelash, Cobalt Shield) are matched by Cauldron + Wings. **Exception:** if the dungeon is within ~1,000 tiles and we're ahead of the gates at T+1:40, M2 and M3 may run it for Cobalt Shields (knockback immunity on the bridge) |
| **Desert Scourge** | Lab: 0 wins out of 26. Never |
| **Crabulon** | Easy, but Puff Shroom / Hyphae Rod / Fungal Clump don't change the Wall |
| **Slime God, Deerclops, Giant Clam** | Detours with no Wall payoff |

### 3.3 Revengeance/Death behaviours to brief agents on
- **Defense damage (V; floor 5 in pre-hardmode Death).** Getting hit lowers defense for a while, so
  avoiding hits beats stacking defense.
- **Calamity Adrenaline and Rage** in Rev+. The AI should spend full Adrenaline in the Wall's last 35%
  [?].
- **Boss enrage tied to biome.** Hive Mind and Perforators despawn outside their biome (V, summon-item
  text), so fight them *inside* the evil biome.

### 3.4 No-boss fallback (used if BoC or EoW fails twice, or if Crimson BoC looks unwinnable)
- **Mages:**
  - Weapons: Emerald/Diamond Staff, Mana Rose, Frost Bolt, Space Gun if a meteorite fell, and **Demon
    Scythe farmed in the Underworld** (M2, M4 and M6 farm for 25 min).
  - Mana: Mana Flower plus potions, since there's no Cauldron discount.
- **Summoners:** Belladonna Spirit Staff + Sun Spirit Staff + Slime Staff.
- **Mobility:** Hermes + Cloud + Aglet + Anklet, all V-crafts.
- **Bridge:** build 3,000 tiles instead of 2,400, because the fight will be longer.
- **Gates:** keep the HP gate; drop the hellstone and wings gates.

---

## 4. Gates

**Clock reference.** The world starts at dawn [?]. Day is 15 real minutes and night is 9 at speed ×1,
so nights fall at about T+0:15, 0:39, 1:03, 1:27, 1:51, 2:15, 2:39 and 3:03. **No phase depends on
night.** Nights are used to collect Fallen Stars and to land meteorites.

| Gate | When (target) | Must hit before moving on |
|---|---|---|
| **G0 Foundations** | T+0:20 | Apartment with ≥ 5 valid rooms (housing query says OK); Merchant moved in. Work Bench, Furnace, Iron/Lead Anvil, Sawmill, Loom, Placed Bottle, Cooking Pot at base. Labelled chests: Ores / Bars / Herbs / Potions / Accessories / Mats. Hellevator started. Every agent has a pickaxe, 99 torches, rope and a Magic Mirror or Recall plan |
| **G1 Ready for the evil campaign** | T+0:55 (hard cap T+1:10, then go anyway) | **HP:** average ≥ 220, minimum 180. Class weapon ≥ tier "gem staff / Belladonna / Sun Spirit". Metal armor ≥ Iron/Lead, with ≥ 6 agents in Gold/Platinum. Lucky Horseshoe + Cloud in a Bottle for ≥ 7 agents. Each agent carries 10 Lesser Healing Potions or Bottled Honey, 2 Ironskin, 2 Regeneration. Mages have ≥ 60 mana. Evil-biome arena: 3 rows of 60-tile platforms over the chasm, plus campfire and a Heart Lantern (Life Crystal + Chain recipe [?]; skip it if crystals are short) |
| **G2 Underworld entry** | T+1:35 | ≥ 2 Nightmare/Deathbringer pickaxes in hand (4 by T+1:55). Hellevator finished with a landing pad. Each Underworld agent has 3 Obsidian Skin Potions (Obsidian + Fireblossom + Waterleaf) or a Lava Charm. **HP:** average ≥ 260 |
| **G3 Wall go/no-go** | T+3:00 | See section 6.1 |

**Per-phase time (realistic)**
- Phase 1, spread: 0:00–0:55.
- Phase 2, evil campaign: 0:55–1:35, including mining Demonite/Crimtane and crafting pickaxes.
- Phase 3, Underworld + sky + potions: 1:35–3:00.
- Phase 4, Wall: 3:00–3:20, plus 20–40 min per retry.

**Life crystals are the binding constraint.**
- 10 agents × 15 crystals for 400 HP is 150 crystals. A large world has roughly 60–120 [?].
- So the gate is an average of 300, not 400. That is about 100 crystals team-wide.
- **Distribution rule:** a finder below the team median uses the crystal on the spot. Otherwise they
  deposit it, and M1 hands crystals to the lowest-HP agent, with mages and summoners treated equally.

---

## 5. Jobs over time, and the scripts

**Job board protocol**
- M1 posts a numbered priority list. An idle agent claims the top unclaimed job with `CLAIM #n` and
  posts `DONE #n` with a one-line result.
- Every script reports every 5 min:
  `[agent] HP x/y, mana, crystals found/used, key finds, position (tiles from spawn), job %`.
- **Heartbeat:** two missed reports (10 min) trigger the stuck protocol (§7).

### Phase 1 scripts (T+0:00–0:55)

```
M1 QUARTERMASTER (base)
  build: 2-column apartment, rooms 10 wide x 6 tall interior, wood background wall, torch, chair +
         table/work bench, door. Floors are platforms so each room's entrance is a platform in the floor
         (Blood-Moon zombies can't walk in) [?]. Stack 6 rooms by T+0:20, 10 by T+0:45. Verify each with
         the housing query and report "room n VALID".
  then:  place stations, label chests. Plant herb planter boxes: Daybloom, Blinkroot, Moonglow,
         Waterleaf, Shiverthorn, Deathweed, Fireblossom (as seeds arrive). Brew as soon as
         ingredients exist.
  idle:  fish in the nearest pond or ocean for Armored Cavefish, Variegated Lardfish, Golden Carp,
         Ebonkoi/Hemopiranha.
  stop:  never (base owner). Report every 5 min what's brewed and what's missing.

S1/S2 HELLEVATOR
  S1 digs a 3-wide shaft from 40 tiles beside the apartment straight down, rope on one side, a
     platform rest every 100 tiles; minions out at all times.
  S2 drops down the nearest cave under the shaft line and digs the lower segment, meeting S1.
  stop: shaft reaches the Underworld (ash/ash-wall layer) OR T+1:00 (then post the depth reached and
        resume after the evil campaign) OR HP<40% (retreat up the rope, drink, continue).
  report: depth every 5 min; any life crystal or chest within 15 tiles of the shaft (loot it).

M2/M3/M6 DEEP EXPLORE (west / east / around the shaft)
  explore caverns like a player: follow tunnels, enter chasms, open every chest, break pots, mine every
  ore vein seen (priority Gold/Platinum > Tungsten/Silver > Iron/Lead), collect cobwebs (Silk),
  Blinkroot, gems (Diamond, Ruby, Emerald, Sapphire). Drink a Spelunker Potion if M1 has brewed one.
  stop: 30 min OR 15 crystals found OR HP<40% with no potions OR inventory full (mirror home, deposit,
        come back via the shaft).
  report every 5 min: crystals, chests opened, notable accessories (Hermes, Cloud, Band of Regen,
        Magic Mirror, Lava Charm, Aglet, Anklet).

M4 WEST SURFACE + DESERT
  surface chests and cabins west; desert: 60 Cactus, 15 Antlion Mandible, 20 Amber, 60 Palm Wood,
  20 Waterleaf, 200 sand. Then the underground desert edge (chests: Sandstorm in a Bottle [?],
  Dunerider Boots [?]).
  stop: 35 min OR all quotas met; then join M2.

M5 EAST SURFACE + EVIL SCOUT
  find the evil biome; map orb/heart positions and chasm depth; collect 60 Rotten Chunks or Vertebrae,
  15 Deathweed (Vile/Vicious Powder for a second Worm Food comes later [?]).
  Mine 100 Demonite/Crimtane ore if pick ≥55. Do NOT smash any orb.
  stop: biome fully mapped + 3 orbs located OR 35 min; post the map coordinates.

S3 JUNGLE
  40 Jungle Spores, 20 Vine, 40 Stinger, 120 Rich Mahogany, 15 Moonglow, 2 Nature's Gift / Jungle Rose,
  5 Pink Gel if seen, jungle chests (Anklet of the Wind, Feral Claws, Flower Boots, Staff of
  Regrowth [?]).
  Craft Belladonna Spirit Staff x4 at an Anvil (bring an Iron Anvil). Minions out at all times.
  stop: quotas OR 40 min OR HP<40%.

S4 SKY + SNOW
  build a dirt/wood pillar under the nearest floating island (or use a Cloud in a Bottle). Collect
  ≥ 350 Cloud, ≥ 60 Feather (Harpies), open Skyware chests. Note any Aerialite veins (they'll be
  minable after the Hive Mind/Perforators).
  Then snow: 20 Flinx Fur, 20 Shiverthorn, ice chests.
  stop: 350 cloud + 60 feather OR 30 min for the sky leg; 20 min for the snow leg.
  hand-off: give M1 the clouds and feathers for 10x Cloud in a Bottle (V: 30 Cloud + 2 Feather + Bottle).

ALL, at night: if on or near the surface, collect Fallen Stars. Mages make Mana Crystals (5 stars)
up to 4; extra stars go to M1 for Wands of Sparking and Mana Rose.
```

### Phase 2 script (T+0:55–1:35): evil campaign, all 10

```
EVIL CAMPAIGN
  1. Build arena: 3 rows of 60-tile wood platforms, 8 tiles apart, over open ground next to the 3rd
     orb; campfire + Heart Lantern at the middle row.
  2. Smash orbs #1 and #2 (M5 with a hammer); loot goes to the job board.
  3. Everyone stands on corrupt/crimson ground near the arena. Stance: keep distance 20 tiles, focus
     "Hive Tumor"/"Perforator Cyst". When one spawns, kill it, which spawns the boss; focus the boss,
     retreat HP 35%.
     stop: boss dead OR 2 wipes (then post the cause and go to the fallback, §3.4).
  4. Smash orb #3, which spawns EoW/BoC. Stance: keep distance 25, focus head/brain (EoW: focus
     "nearest segment" is fine, since every segment drops scales); retreat HP 35%.
     stop: boss dead OR 2 wipes.
  5. Loot all scales/tissue; mine Demonite/Crimtane (S1, S2, S3 and M2 need 12 bars each for picks [?]).
     M1 crafts Nightmare/Deathbringer Pickaxes; priority order S2, S3, M2, M5.
  6. If scales are short for 4 pickaxes: buy/craft Worm Food / Bloody Spine [?] or smash another
     3 orbs for a second EoW/BoC (only if the first kill took < 90 s with ≤ 3 deaths).
```

### Phase 3 scripts (T+1:35–3:00): three teams in parallel, plus base

```
HELLSTONE TEAM (S2 lead, S3, M2): Nightmare picks, Obsidian Skin active, minions out.
  mine hellstone veins near the hellevator landing; carry a Water Bucket to make obsidian
  (or mine Obsidian from lava-water contact); grab a Hellforge from a ruined house [?].
  quota: 330 Hellstone + 110 Obsidian → 110 Hellstone Bars
        (6 Cauldrons x 8 = 48, 4 Imp Staffs x 17 = 68 [?] → 116; trim Imp Staffs to 3 if short).
  also: 120 Ash Block, 6 Lava Buckets (for Cauldrons), 40 Ash Wood (Hellwing/Cinder Blossom), Fireblossom.
  stop: quota OR T+2:40 OR 2 deaths in 10 min (then regroup at landing, re-buff).

BRIDGE TEAM (S1 lead, S4, M3)
  location: the hellevator side of the world (left or right third). Doll point P = 300 tiles from that
  world edge; the bridge runs from P-40 to P+2,400 toward the world centre.
  height: about 25 tiles above the lava surface, just above the ruined-house rooftops; tunnel through
  ash bulges (Nightmare pick for hellstone outcrops, or route over them).
  structure: one continuous row of Wood Platforms (1 wood → 2 platforms [?]); a second row 7 tiles
  below for the first 1,200 tiles; clear the ceiling to ≥ 12 tiles above the main row.
  staging pad at P+35..P+60: campfire, Heart Lantern, a 6-wide honey pool (Honey buff) [?],
  Sunflowers don't grow here.
  bed house: one valid room (walls, door, chair, table, torch, bed) at about P+1,300 as a forward
  respawn [?].
  segments: S1 from P outward, M3 from P+800, S4 from P+1,600; each ~800 tiles; 1,200 Wood gathered
  in advance by everyone (≈ 120 each).
  stop: bridge complete OR T+2:50; report every 5 min "tiles placed, obstacles".

SKY TEAM (M5 with a Nightmare pick, M6)
  mine enchanted Aerialite on floating islands (pick 65); kill Aero Slimes (V: 10–26 ore each, sky).
  quota: 300 ore → 100 bars → 10 Skyline Wings (10 bars + 5 Feather each); then Aerospec for summoners
  (45 bars each); mage Aerospec only if ore is still flowing.
  feathers: 50 for wings + 2 per Aerospec piece.
  stop: quota OR T+2:45 OR islands exhausted; then go hunt Voodoo Demons.

M4 UNDERWORLD HUNTER
  patrol the finished bridge segments; kill Demons and Voodoo Demons; collect Fireblossom.
  RULE: engage a Voodoo Demon only when it is over the bridge or solid ground (focus target + retreat
  if it drifts over lava), because a doll falling in lava with the Guide alive summons the Wall.
  quota: 3 Guide Voodoo Dolls (stored at base) + any Demon Scythes (to mages without a Cauldron).
  stop: 3 dolls OR T+2:50.

M1 QUARTERMASTER: brews the Wall kit (6.1) for 10, crafts Cauldrons/Imp Staffs/Wings as materials
  arrive, makes 4 Lava Charms (V) from Lava Buckets + Obsidian + Gold/Platinum Bars for whoever has none.
```

**Rotation rule:** when a team finishes, its members go to the next unfilled quota in this order:
dolls → bridge → hellstone → Aerialite → life crystals (re-explore unexplored map) → herbs.

---

## 6. The Wall fight

### 6.1 Go/no-go (G3, target T+3:00)
- **HP:** average ≥ 300, minimum 240. **Mages:** ≥ 100 mana.
- **Weapons:** ≥ 5 mages hold a Cauldron, and every mage has a backup weapon. ≥ 3 summoners hold an Imp
  Staff and have ≥ 3 minions.
- **Mobility:** ≥ 8 agents have Skyline Wings; everyone has speed boots and Cloud in a Bottle.
- **Lava:** everyone has Obsidian Skin running, or a Lava Charm.
- **Potions per agent:**
  - Healing: 10 Healing Potions (Lesser + Glowing Mushroom recipe [?]) or Bottled Honey.
  - Buffs: Ironskin, Regeneration, Swiftness, Endurance (if Armored Cavefish), Heartreach,
    Wrath/Rage, Obsidian Skin.
  - Class: mages Magic Power + 10 Mana Potions; summoners Summoning.
  - Well Fed food.
- **Logistics:** bridge ≥ 2,000 tiles; 2 dolls in stock; Guide alive in base; everyone Nurse-healed;
  **coins deposited** in the piggy bank or safe (carry < 1 gold).
- **Probe rule:** if it's past T+3:15 and only HP/weapons are short (bridge and dolls ready), go
  anyway. A failed attempt costs about 15–20 min, which is less than another farming block.

### 6.2 Setup and summon
1. Everyone buffs at the staging pad (P+35..60). Spread across both lanes: mages on the main row,
   summoners on the lower row.
2. **Thrower = M1** (best mobility, no other job). M1 stands on the bridge's first tile, drops the doll
   into lava just past P (left-half world → Wall spawns toward the edge (V)), and flies back to the pad.
3. Ask for a **frozen-frame look** the moment the Wall appears, to confirm its side, speed and lane
   alignment.

### 6.3 Positioning and stance (all agents)
- **Kite direction:** away from the Wall, toward the world centre, along the bridge. Always.
- **Distance:** keep 24–36 tiles from the Wall's face. That is the slowed band (V: speed factor
  ≈0.5–0.8), outside the Hungry leash [?] and inside the 40-tile no-boost line.
  - **Never above 50 tiles.** Above 40 it speeds up in Death; above 60 it charges at ×3.25 (V).
  - Never under 20.
- **Spread:** 3–5 tiles apart horizontally. Two lanes 7 tiles apart vertically, so one laser burst
  can't line up four agents.
- **Retreat HP:** drink at 55%. Below 35%, move to 42–45 tiles for a few seconds to break line, then
  come back. Don't flee toward the centre beyond 50 tiles.
- **Adrenaline:** pop at the Wall's 35% HP [?].

### 6.4 Targeting
- **M2–M6:** focus the Wall (mouth and eyes; any part counts).
- **M1 and S4 are the "Hungry/Leech cleaners":** focus any detached Hungry or Leech within 18 tiles of
  any agent, otherwise the Wall.
- **S1–S3:** minions auto-target. Hold the Imp Staff and resummon the Valkyrie/Imps after any death.
- **Frozen-frame checkpoints:** at 66% (sickles intensify), 33% (top speed tier), and whenever ≥ 2
  agents die within 10 s.

### 6.5 Expected fight and a sanity check
- Plan on a 2–3 min fight. At ~28 tiles' distance the Wall averages ~10 tiles/s across the fight (V
  formula, my integration), which is ~1,500–1,800 tiles.
- A 2,400-tile bridge gives margin. If the bridge runs out, keep kiting over natural ash with wings; the
  Wall only despawns at the world edge.

### 6.6 Deaths and wipes
- **Single deaths:** respawn at the forward bed (P+1,300) [?] or the base. Rejoin from ahead of the
  Wall via the bridge. Never re-engage from behind it, because of the Tongue/charge.
- **Full wipe:** the Wall despawns about 3 s after no target is alive (V). Softcore drops coins only,
  which is why they're banked.
- **Regroup:** everyone at base; Nurse-heal; each agent posts their cause of death.
- **Diagnose by cause:**
  - Lasers or sickles: increase the lane spread.
  - Hungry: increase distance to 30–36.
  - Charge: someone was > 50 tiles away; tighten the leash parameter.
  - Lava: Obsidian Skin and Lava Charm.
- **Re-summon:** when the Guide respawns (needs a free valid room [?]) and a doll is in stock. Max 2
  attempts back-to-back; after that, a 20-min block of more crystals, Demon Scythes and Imp Staffs.

---

## 7. Contingencies

| Event | Response |
|---|---|
| **Deaths in the Underworld (pre-Wall)** | Coins drop at the grave; if it's over lava they're gone, so bank coins before descending. Respawn at the base (or the forward bed), drop the hellevator (Lucky Horseshoe = no fall damage), and resume. Two deaths in 10 min on one team → that team regroups, re-buffs, and posts what killed them |
| **Accidental Wall summon** (doll in lava early) | If the bridge is ≥ 1,200 tiles and average HP ≥ 260, fight it with section 6. Otherwise everyone in the Underworld stays put and dies cheaply (coins banked), so the Wall despawns (V). Then wait for the Guide |
| **Guide dies** | Keep one spare valid room so he respawns [?]. Never throw a doll without confirming he's alive (the housing query shows him) |
| **Nurse dies or never arrives** (she needs the Merchant plus a "player" with > 100 HP; Levy bodies may not count [?]) | Heal with Regeneration + Honey + Heart Lantern + campfire instead; Bottled Honey becomes the Wall potion |
| **Blood Moon** | All agents stay underground or away from base. NPC rooms have platform-in-floor entrances. Nobody fishes or fights at base. Lost NPCs respawn |
| **Goblin Army** (after orb smashes [?]) | If it hits base: S-agents within 2 min of base come home, minions out, mages on rooftops; others ignore it. If two NPCs die, everyone pulls out and lets it pass. If we win, an explorer frees the Goblin Tinkerer (caverns). Then **Tinkerer's Workshop**: Hermes + Aglet + Anklet + Rocket Boots → Lightning Boots; Lucky Horseshoe + Obsidian Skull → Obsidian Horseshoe; reforge accessories to Warding |
| **Evil biome is Crimson** | BoC is the harder twin (lab Rev 50–80%, ~7 deaths). Raise G1 to average 250 HP, and fight Perforators first (they're easy, and flight comes first). If BoC fails twice → fallback §3.4 |
| **No floating island reachable** | Skip Wings; Cloud in a Bottle + Sandstorm/Blizzard; widen bridge lanes |
| **Silver-only or Tungsten-only world** | Emerald Staff needs Tungsten [?]; use Sapphire/Diamond/Ruby by ore. Gem staffs are a Phase-1 stopgap anyway |
| **No meteorite** | Irrelevant: Space Gun is only a backup |
| **Dungeon far or Sulphurous Sea near spawn** | Irrelevant to this route; never fish or explore Sulphurous water early |
| **Agent stuck or idle** | After 2 missed reports: (1) agent self-check: Magic Mirror home, re-post; (2) the nearest teammate checks the map position (Wormhole Potion if stocked [?]); (3) if still dead in the water after 15 min, M1 reassigns that job down the rotation and the agent restarts at base with a short job |
| **Enemy spawns not happening around Levy bodies** (no Voodoo Demons or Hive Tumors spawning) | This is the biggest unknown; see risk 1. Test it in the first 10 min: does anything spawn near a lone agent at night on the surface? If not, the whole doll plan depends on whether a host player exists, so raise it in chat immediately |

---

## 8. Honest time estimate and the three riskiest assumptions

**Estimate:** median **≈ 3 h 15 min**, with a realistic range of 2 h 45 min to 4 h 30 min. In detail:
- 0:55 to the evil campaign.
- 0:40 for the campaign and pickaxes.
- 1:25 Underworld/sky.
- 0:15 Wall.
- Plus ~20 min expected retry cost.

The no-boss fallback alone would be about 2 h 50 min to the Wall but has a much higher chance of a
failed first attempt.

**Riskiest assumptions**
1. **Levy bodies count as "players" where the engine asks for one.** This covers:
   - enemy spawning around them (Voodoo Demons, Hive Tumors, Aero Slimes);
   - the Wall's `SpawnWOF` placement and its targeting/Tongue;
   - treasure bags;
   - the Nurse's arrival.
   The labs show bosses *do* target Levies (100% "boss on levy"), but labs spawned bosses on a harness
   player. If spawns don't happen near Levies, dolls and the Hive Mind need a nearby host player.
2. **Life-crystal supply and HP.** The plan needs ~100 crystals found and used by T+3:00. A large world
   has 60–120 [?], and only explored ones count. If we're at an average of 240 at T+3:00, the Wall
   gets harder fast in Master+Death with only 10 bodies.
3. **The evil campaign goes cleanly.** It assumes:
   - Hive Mind/Perforators and EoW/BoC are winnable by 10 Levies in metal gear on the first or second
     try (the lab evidence used 13–24 Levies with kits);
   - segment-only scale drops give ≥ 4 pickaxes.
   A bad BoC can cost 30+ min before the fallback triggers.

**What I'm least sure of (verify in the planning chat with the wiki):**
- vanilla recipes for Nightmare/Deathbringer Pickaxe, Imp Staff, Healing Potion, Flinx Fur Coat and
  Hellforge;
- the Hungry leash length;
- whether Master's extra accessory slot applies to Levy bodies;
- Adrenaline activation for Levies.
