# PLAN A (independent): no-boss sprint, 5 mages + 3 summoners + 2 rangers, killing the Wall on a long, close-range bridge

*(The file name is historical. The ranger lean was withdrawn, and this is the plan I think is best.)*

**Setup:**
- Terraria 1.4.4 + **Calamity 2.2.2**: the version in `/home/user/shipcal/save/Mods/CalamityMod.tmod`, checked against the full source in `/home/user/tml-save-2026.10/ModSources/CalamityMod`.
- Large world, Master + Death, 10 softcore Levy bodies.

**Tags:**
- **[V]** = verified in Calamity source, the vanilla decompile (`scratchpad/calcode/vanilla`) or the Levy source (`levy-mod/Levy`).
- **[?]** = not verified; check it on the wiki in the 5-minute window.
- Untagged items are ordinary vanilla facts I'm confident in, but haven't checked line by line.

---

## 0. What the source code changed in my thinking (read this first)

1. **Calamity nerfed the vanilla ranger core.** [V] `Items/CalamityGlobalItemTweaks.cs`:

   | Weapon | Change |
   |---|---|
   | Minishark | 6 → **4** damage |
   | Phoenix Blaster | use time 14 → **20** |
   | Molten Fury | use time 22 → **28** |
   | Star Cannon | use time 12 → **18** |
   | Musket | 31 → **22** |
   | Undertaker | 19 → **15** |
   | Boomstick | 14 → **11** |
   | Demon Bow | 14 → **12** |
   | Tendon Bow | 19 → **17** |
   | Bee's Knees | 23 → **21**, use time 23 → **35** |
   | Silver/Tungsten bullets | → **8** |

   It **buffed** pre-Hardmode magic:

   | Weapon | Change |
   |---|---|
   | Space Gun | 17 → **23** |
   | Water Bolt | 19 → **23** |
   | Emerald Staff | 19 → **27** |
   | Sapphire Staff | 18 → **25** |
   | Flamelash | → 36 |
   | Amethyst/Topaz staff | mana cost 5 → **2** |

   Demon Scythe went 35 → 28.

2. **Hellstone buys little here.**
   - Imp Staff (17 bars) is a 21-damage minion. Calamity's free-to-craft Sun Spirit Staff and Belladonna Spirit Staff are **22** [V].
   - Molten Fury and Phoenix Blaster were nerfed.
   - Molten armor got a melee-only rework [V].
   - Hellstone needs a 65-power pickaxe, which needs the evil boss. **I skip both.**

3. **Bosses give us one bag, not ten.**
   - Levy bodies are NPCs that run a private dummy `Player` for stats [V `SoldierNPC.cs` EnsureDummy/RefreshStats]. They aren't real players, so expect **one** treasure bag per boss kill [?].
   - A Levy lab table in the scratchpad (`prehm_tab.md`, Levy NPC armies, gear unknown to me):
     - **Eye of Cthulhu in Death mode:** 11 levies won **6/10**, ~8 deaths per fight.
     - **Brain of Cthulhu in Revengeance:** 13 levies won **5/10**.
   - So bosses are slow, deadly and loot-poor for us. **Default: zero planned bosses.**

4. **Levy reads movement and defense from the vanilla stat pipeline** [V `MovementAbilities.FromDummy`]:

   | What Levy reads | From |
   |---|---|
   | Run speed | `accRunSpeed` (boots) |
   | Extra jumps | jump bottles |
   | Jump height | balloons, Frog Leg |
   | Wings | `wingTimeMax` |
   | Dash | **`dashType > 0` only** |

   - **Calamity's Counter Scarf sets `dashType = 0` and uses its own dash system** [V], so a body very likely **gets no dash from it**. Calamity's Adrenaline and dodge procs live in `CalamityPlayer` and probably don't fire on bodies [?].
   - **Rule: pick gear by vanilla stats** (defense, damage reduction, run speed, jumps, wings, life regen, damage %). Don't rely on proc effects.

5. **Levy summons are generic minion proxies** [V `SoldierNPC.Summon.cs`, `SoldierMinion.cs`].
   - Minion count = the dummy's `maxMinions` ÷ slot cost.
   - Each proxy dives at the nearest hostile (whip-tagged targets first) using the weapon's damage.
   - Special minion behaviour, like Sun Spirit "stacking", **doesn't carry over**. So base damage × minion count is all that matters.
   - Sentries (Harvest Staff) plant **one stationary tower**, which is useless on a moving Wall fight. Skip them.

6. **The Wall in Death mode, verified** [V `NPCs/VanillaNPCAIOverrides/Bosses/WallOfFleshAI.cs`]:
   - **Distances are measured from the Wall to its target.** Within **640 px (40 tiles)** it *slows down*: speed × (1 + (d − 640) × 0.002), floor ×0.4.
   - **Charge:** farther than **960 px (60 tiles)** in front for longer than `150 − 130 × (1 − life%)` ticks — **2.5 s at full HP, down to 0.33 s near death** — it **enrages**:
     - speed **× 3.25**
     - "enraged" laser volleys
     - It calms only once the target is back within 40 tiles.
   - **Death-mode speed boost:** up to +4 px/tick extra speed once the target is past 40 tiles.
   - **Base speed:** `(2 + 4·(1 − life%)) × 1.1` px/tick.
   - **HP ×2 in Revengeance/Death.**
   - **Below 40% HP in Death, the eyes detach** and fire **without line of sight**.
   - **Hungry:** up to **14**, and they respawn.
   - **More leeches.**
   - **Heat resistance:** the Wall resists heat damage-over-time (fire debuffs) and is weak to cold and sickness (poison) damage-over-time [V `CalamityGlobalNPC.cs`]. Hellfire is the worst element to bring.
   - **Levy's own boss-HP scaling:** +2% per command point of engaged soldiers, capped at +80% by default [V `LevyConfig`, `BossRule.ApplyScaling`]. Expect the Wall at **~25–45k HP** (vanilla Master base × 2 for Revengeance [?] + Levy scaling).
   - **Lab reference:** 28 Levy soldiers with on-tier kit killed Master+Death Wall in **35–40 s, 4/4, 0 deaths** (`hm_tab.md`). Ten bodies with weaker kit should take ~60–120 s.

**Conclusion:** the Wall is a **kiting-discipline** problem. Hold the targeted body **24–36 tiles** in front of the Wall and it crawls. Let anyone drift past 60 tiles and it charges. Damage comes most cheaply from **Space Guns (meteorite) and gem staves (common ore + gems)**, plus craftable summon staves. None of these need a boss.

---

## 1. Class split and roles

| Body | Class | Wall role | Prep jobs (in order) |
|---|---|---|---|
| **Q** "Quartermaster" | Mage | Damage, upper row, **Wall HP caller** | Base and NPC rooms → herb farm and alchemy → bank and shopping → watchdog |
| **M1** | Mage | Damage, upper row | Cave dive W → evil biome: smash **exactly 2** orbs → meteorite crew |
| **M2** | Mage | Damage, upper row | Cave dive E → Ice biome (Flinx Fur, Shiverthorn) → meteorite crew |
| **M3** | Mage | Damage, lower row | Surface W + sky islands → Hellevator digger |
| **M4** | Mage | Damage, lower row | Surface E + desert/Sunken Sea edge (amber, mandibles, palm wood) → bridge |
| **S1** | Summoner | Minions kill Hungry; whip | Base builder (NPC rooms) → Jungle loot and mats → bridge |
| **S2** | Summoner | Minions + whip | Cave dive down → Hellevator digger (top half) |
| **S3** | Summoner | Minions + whip; **rear-guard spotter** (calls Wall distance) | Underworld scout → Voodoo Demon hunter → bridge lights |
| **R1** | Ranger | Lower row; Star Cannon or bow | Surface/caves → **potion fisher** (Specular Fish, Armored Cavefish, Variegated Lardfish) → bridge |
| **R2** | Ranger | Lower row; Star Cannon or bow | Cave dive → **Fallen Star collector** each night → Underworld miner (obsidian) |

Why this split:
- **Five mages:**
  - Space Gun is the best pre-Hardmode damage after Calamity's changes.
  - The gem-staff fallback costs only ore and gems.
  - Body mana comes from Mana Crystals, which cost Fallen Stars that 10 bodies collect quickly at night.
- **Three summoners:** their minions automatically go for Hungry and Leeches, which keeps the lane clear while the mages hit the Wall.
- **Two rangers:**
  - Only because a **Star Cannon** (Minishark + 20 Meteorite Bars + 5 Fallen Stars [V recipe]) uses free Fallen Stars as ammo.
  - If meteorite is short, they turn into gem-staff mages. No point paying for musket balls on a 4-damage Minishark.

**Flex rule:** the class each body plays at the Wall is set at **Gate 3** by which weapons actually exist.

---

## 2. Exact progressions per class

**Shared assumptions:**
- Bodies have up to **5 accessory slots** (by grade) [V `SoldierGear.AccessorySlots = 5`].
- Body max HP and mana come from consumed Life and Mana Crystals [?]. Levy-side; confirm in the first 5 minutes.

### 2a. Mages (Q, M1–M4)

**Weapons, by phase**

**Phase 1 (bootstrap):**
- Wand of Sparking (surface chests) or **Amethyst/Topaz Staff** (copper/tin bars + 8 gems [?]; mana 2 in Calamity [V]).

**Phase 2 (exploration), first real weapon from whichever ore the world has:**
- **Emerald Staff**: 10 Tungsten Bars + 8 Emeralds [V]. 27 damage [V].
- **Sapphire Staff**: 10 Silver Bars + 8 Sapphires [V]. 25 damage [V].
- Ruby Staff (10 Gold + 8 Ruby [V]) or Diamond Staff (10 Platinum + 8 Diamond [V]): unbuffed, but fine.
- Calamity **Icicle Staff**: 3 Shiverthorn at an anvil [V]. 10 damage, use time 7 [V]. A volume weapon for the Hungry.

**Phase 3 (power): Space Gun**, 20 Meteorite Bars at an anvil [V]. Meteorite Bar = 3 Meteorite at a furnace [V].

**Meteorite priority list:**
1. Space Gun for Q.
2. Space Gun for M1–M4.
3. Meteor Helmet / Suit / Leggings (10 / 20 / 15 bars [V]) for Q and M1. In Calamity the Meteor set cuts magic-gun mana cost to ×0.33 [V `ModifyManaCost`]; it does *not* make the Space Gun free.
4. Star Cannons for R1 and R2.
5. Meteor Shot is **not** a priority. It's a coin sink on nerfed guns.

**Optional (Abyss chests):** Calamity **Black Anurian** (24 damage, use time 18 [V]). Each Abyss chest holds one item from a 10-item pool, each item at most twice per world [V `World/Abyss.cs`]. Only if the optional Abyss raid in §5 happens.

**Armor**
- **Platinum** if the world has platinum. Calamity gives the Platinum set **+10% damage reduction** [V `PlatinumArmorSetChange`]; best value pre-Hardmode for survival.
- Gold if gold-world. Calamity's Gold bonus is crit from carried gold coins [V], which matters little.
- Meteor set for the two mages who get it (lower defense, but cheaper Space Gun casts).
- Skip Jungle armor: Calamity cut its mana and crit [V].

**Mana:**
- 8–10 Mana Crystals each (5 Fallen Stars per crystal [V]).
- 20 Lesser Mana Potions (Merchant sells them [V]).
- Mana Regeneration potions (Moonglow + Daybloom + Fallen Star [V]).
- Magic Power potions (Moonglow + Deathweed + Fallen Star [V]).

**Wall loadout (mage)**
- **Weapons:** Space Gun (or Emerald/Sapphire Staff), plus Icicle Staff as a second weapon.
- **Armor:** Platinum (or Meteor).
- **Accessories:** Hermes-class boots; Cloud/Blizzard/Sandstorm in a Bottle; Shiny Red Balloon; Band of Regeneration (chests); Shield of Cthulhu if we have one.

### 2b. Summoners (S1–S3)

**Weapons (all unlimited, no boss)**

| Staff | Recipe [V] | Damage [V] | Notes |
|---|---|---|---|
| **Belladonna Spirit Staff** | 4 Vine, 5 Jungle Spores, 8 Stinger, 25 Rich Mahogany, at an anvil | 22 | Main staff (Jungle) |
| **Sun Spirit Staff** | 5 Amber, 3 Antlion Mandible, 10 Palm Wood, at an anvil | 22 | Main staff (Desert) |
| **Wulfrum Controller** | 10 Wulfrum Metal Scrap | 19 | Day-one option; scrap comes from surface Wulfrum robots |
| **Flinx Staff** | 6 Flinx Fur + 10 Gold/Platinum Bars, at a workbench | — | Option if Ice is closer than Jungle |

**Whips:**
- **Snapthorn**: 15 Stinger, 3 Vine, 12 Jungle Spores [V `ThornWhip` recipe].
- Or **Leather Whip** (`BlandWhip`): sold by the Zoologist once 10% of the bestiary is filled [V shop]. Ten exploring bodies get there fast.
- Levy uses whips as a summoner's *sidearm*, never the primary [V `ArmoryTE`].

**More minions** (Levy counts `maxMinions` [V]):
- **Flinx Fur Coat**: 10 Silk, 8 Flinx Fur, 8 Gold/Platinum Bars, at a Loom [V recipe]. +1 minion [?].
- **Summoning Potion**: Bottled Water + Variegated Lardfish + Moonglow [V]. R1 fishes for the Lardfish.
- Whether Levy applies potion buffs to `maxMinions`: `ApplyPotionBuffs` exists [V], but the coverage is unknown [?].

**Armor:** Flinx Fur Coat (body) + Platinum/Gold helmet and greaves. Defense beats summon bonus here.

**Wall loadout (summoner)**
- **Weapons:** Belladonna or Sun Spirit Staff, with Snapthorn as the sidearm.
- **Armor:** Flinx Fur Coat + Platinum helmet and greaves.
- **Accessories:** same mobility set as the mages.

### 2c. Rangers (R1, R2)

**Weapons:**
- Gold or Platinum Bow with **Jester's Arrows** (10 Wooden Arrows + 1 Fallen Star → 10 [V]) or **Frostburn Arrows** (10 Wooden Arrows + 1 Ice Torch → 10 [V]). The Wall is *weak* to cold damage-over-time [V].
- Musket or Undertaker: guaranteed from the **first** orb smashed, with 100 Musket Balls [V `WorldGen` orb loot].
- **Star Cannon** once meteorite allows; ammo is Fallen Stars.
- Wooden Arrows: 25 per Wood + Stone Block [V], or bought from the Merchant [V].
- Hellfire Arrows are the wrong element (the Wall resists heat damage-over-time [V]).

**Armor:** Platinum/Gold. Or **Fossil** from desert Sturdy Fossil [?] if B-desert has spare.

**Wall loadout (ranger)**
- **Weapons:** Star Cannon + 400 Fallen Stars, or bow + 2,000 Frostburn/Jester's Arrows.
- **Armor:** Platinum.
- **Accessories:** mobility set.

### 2d. Mobility and defense accessories: which ones Levy will use, by priority

1. **Boots** (`accRunSpeed`):
   - Hermes Boots, Flurry Boots (Ice chests), Sailfish Boots, Dunerider/Sand Boots, all from chests.
   - Upgrade: + Rocket Boots (Goblin Tinkerer sells them [V]) → Spectre Boots → + Anklet of the Wind + Aglet → **Lightning Boots**, all at a Tinkerer's Workshop [V recipes].
2. **Extra jump:**
   - Cloud in a Bottle, Blizzard in a Bottle (Ice), Sandstorm in a Bottle (Pyramid).
   - Each + Shiny Red Balloon → the matching Balloon; all three → **Bundle of Balloons**, all pre-Hardmode at a Tinkerer's Workshop [V].
3. **Jump height:** Shiny Red Balloon (sky islands), Frog Leg.
4. **Wings:**
   - **Fledgling Wings**: a 1-in-40 bonus roll in some worldgen chests [V the roll; which chest type [?]].
   - Calamity **Skyline Wings**: 10 Aerialite Bars + 5 Feathers [V]. But Aerialite is only mineable, and Aero Slimes only spawn, **after Hive Mind or Perforators** [V `AerialiteOreGen`, `AeroSlime.SpawnChance`]. **Not in this plan.**
5. **Dash:** only items that set vanilla `dashType` count [V].
   - Shield of Cthulhu (Eye of Cthulhu, Master bag) **only if the Eye comes to us** (§7).
   - **Counter Scarf won't work** [V reasoning above].
6. **Defense/regen:** Band of Regeneration, Obsidian Skull, any +defense item.
   - Calamity shrine items are one per world [V `UndergroundShrines`]: Trinket of Chi (surface), Gladiator's Locket (marble), Unstable Granite Core (granite), Luxor's Gift (desert), Frozen Cube (ice), Fungal Symbiote (mushroom).
   - They're mostly proc effects. Put them on the body most likely to have them work, and expect little [?].
7. **Grappling hooks:**
   - Gem hooks (15 gems each [V]).
   - Grappling Hook (Hook + 3 Chain [V], or bought from the Goblin Tinkerer [V]).

---

## 3. Bosses: which, why, when

| Boss | Decision | Reason |
|---|---|---|
| **Wall of Flesh** | **The goal** | — |
| King Slime, Eye of Cthulhu, Deerclops | **Don't summon** | One bag each; Death-mode bosses kill bodies (lab data, §0.3). **If the Eye spawns naturally** at night, fight it at the base platforms (§7). The upside is 1 Shield of Cthulhu + Demonite/Crimtane ore + the **Dryad** moving in |
| Eater of Worlds / Brain of Cthulhu | **Skip.** Smash at most **2** orbs; the 3rd summons the boss [V `shadowOrbCount >= 3`] | Its only real unlock is a 65-power pickaxe → hellstone → items Calamity made mediocre (§0.2). The 2 smashed orbs still give Musket/Undertaker + 100 balls, Goblin Army eligibility and meteorite chances [?] |
| Skeletron | **Skip** | Its best Calamity unlocks don't survive the Levy filter: Clothier's Counter Scarf gives no body dash [V]; the Arms Dealer's M1 Garand (20 gold [V]) is a channel holdout gun [?]. The Dungeon (Water Bolt, Cobalt Shield) costs a night fight plus 30+ minutes |
| Queen Bee | **Skip** | Bee items were nerfed (Bee's Knees) [V]. Belladonna covers the jungle |
| Calamity: Desert Scourge, Crabulon, Hive Mind / Perforators, Slime God | **Skip** | Desert Scourge: 0/10 Expert lab wins with 11 levies. Hive Mind / Perforators would unlock Aerialite (Skyline Wings), but that's a boss + a second mining trip + Aero Slime farming. **Only reconsider after a Wall wipe whose debrief says "we couldn't dodge vertically"** |

**Calamity events/biomes, and why they're optional:**
- **Abyss** (dungeon side): chests on islands in layers 2–3 [V].
  - Items: Archerfish (16 damage gun, saves 33% ammo [V]), Black Anurian (magic), Herring Staff (15 damage summon), Lionfish, Ball O' Fugu, plus Abyss-only accessories (Depth Charm, Iron Boots, Anechoic Plating).
  - Needs Gills potions (Waterleaf + Coral [V]) and light; Death-mode Abyss mobs.
  - Optional raid only (§5).
- **Sulphurous Sea / Acid Rain:** armor and Acid Gun need Sulphuric Scale from Acid Rain. Its start is a Caustic Tear [V] or natural triggers [?]. Skip.
- **Sunken Sea:** Sea Prism/Navystone gear. Its key material (Sea Remains) has a source I didn't find [?]. Skip unless a desert body is already there.

---

## 4. Phases, gates, times

**Day clock:** 24 real minutes per in-game day; the first dusk is ≈T+0:11 [?].

### Phase 1: Bootstrap (T+0:00 → 0:25)

**Gate 1:**
- [ ] **8 valid NPC rooms**, each with:
  - player-placed walls
  - a light, a chair and a table
  - a door
  - an enclosed area of 60–750 tiles
  - checked with Housing Query
- [ ] Stations: Workbench, Furnace, an anvil (iron/lead, **or bought from the Merchant** [V]), Sawmill, Loom, a bottle on a table (alchemy).
- [ ] **Bank**: one chest plus a **Piggy Bank** (Merchant [V]).
- [ ] Everyone has a pickaxe, an axe, 200 torches, 100 rope, a starter weapon, 5 Lesser Healing Potions (Merchant [V]).
- [ ] Merchant, Nurse, Arms Dealer, Demolitionist moved in (or their triggers in hand).
  - Arms Dealer: a gun or bullet carried.
  - Demolitionist: an explosive carried.

### Phase 2: Wide exploration (T+0:25 → 1:35)

**Gate 2, before Underworld operations:**
- [ ] **Life:** ≥8 bodies at ≥300 HP. Order: the 5 mages first, then the rest. Realistic target average **~340 HP**; the world probably can't supply 150 crystals [?].
- [ ] **Mobility:** ≥8 bodies with boots + an extra jump; all 10 with a grappling hook.
- [ ] **Armor:** all 10 in Platinum/Gold (or Tungsten/Silver minimum).
- [ ] **Weapons:**
  - Every mage has an Emerald/Sapphire/Ruby/Diamond Staff + 6 Mana Crystals.
  - Every summoner has Belladonna/Sun Spirit/Wulfrum Controller.
  - Rangers have a Gold/Platinum bow + 1,000 Frostburn/Jester's Arrows.
- [ ] **Orbs:** exactly 2 smashed. Meteor watch running.
- [ ] **Hellevator:** ≥70% dug.
- [ ] **Herb farm:** ≥6 pots each of Daybloom, Blinkroot, Moonglow, Waterleaf, Fireblossom, Deathweed, Shiverthorn.

### Phase 3: Underworld operations + meteorite (T+1:20 → 2:45)

**Gate 3, the class lock:**
- [ ] Meteorite mined if one landed. Space Guns made (target 5).
- [ ] Hellevator complete; Underworld landing; respawn bed rooms at the landing and on the bridge [?].
- [ ] **Bridge ≥1,500 tiles** (target 2,000) — spec in §6.
- [ ] **2 Guide Voodoo Dolls** banked.
- [ ] Each body's class assignment for the Wall announced (§1 flex rule).

### Phase 4: Wall go/no-go (T+2:45 → 3:00)

**Gate 4:**
- [ ] **HP:** ≥8 bodies at ≥320 HP; nobody below 260.
- [ ] **Mobility:** every body has boots + an extra jump + a hook.
- [ ] **Damage:**
  - ≥3 Space Guns **or** ≥5 gem staves.
  - 3 summoner staves.
  - Team estimate ≥ **500 DPS** (Q tallies each body's weapon damage × hits per second).
- [ ] **Potions, per body (×2 sets: attempt + retry):**
  - Ironskin, Regeneration, Swiftness, Endurance (needs Armored Cavefish), Obsidian Skin, 15 healing potions.
  - Mages: Magic Power + Mana Regeneration + 20 Lesser Mana.
  - Summoners: Summoning Potion.
- [ ] **Coins:** ≤5 gold on every body; the rest is in the Piggy Bank.

### Realistic times

| Phase | Median | Bad case |
|---|---|---|
| 1. Bootstrap | 25 min | 35 min |
| 2. Exploration | 70 min | 95 min |
| 3. Underworld + meteorite | 70 min | 100 min |
| 4. Go/no-go | 15 min | 20 min |
| Wall attempt | ~5 min | — |
| Retry | +20–40 min | — |

---

## 5. Jobs over time and scripts

### Assignment table

| Body | 0:00–0:25 | 0:25–1:30 | 1:20–2:45 |
|---|---|---|---|
| Q | BASE_BUILD | HERB_FARM + BANK + WATCHDOG | ALCHEMY_BATCH, crafting all kits |
| S1 | BASE_BUILD | JUNGLE_RUN | BRIDGE_BUILD (outer half) |
| M1 | CAVE_DIVE_W | ORB_RAID (2 orbs) → METEOR_WATCH | METEOR_MINE → Space Guns |
| M2 | CAVE_DIVE_E | ICE_RUN | METEOR_MINE / BRIDGE_BUILD |
| M3 | SURFACE_W | SKY_ISLANDS | HELLEVATOR (bottom half) → BRIDGE |
| M4 | SURFACE_E | DESERT_RUN | BRIDGE_BUILD (inner half) |
| S2 | CAVE_DIVE_DOWN | HELLEVATOR (top half) | BRIDGE ceiling crew |
| S3 | CAVE_DIVE_DOWN (2nd shaft) | UNDERWORLD_SCOUT at T+1:00 | VOODOO_HUNT + bridge lights |
| R1 | SURFACE_W far (ocean) | FISHING_RUN | BRIDGE_BUILD |
| R2 | CAVE_DIVE | STAR_SWEEP nightly + caves | OBSIDIAN/ASH supply for bridge |

**Rotation rules:**
1. When a script stops, the body reports. Q hands it the **highest open Gate item**.
2. Default filler job: CAVE_DIVE_NEAR (Life Crystals, pots).
3. **Every night, the 2 nearest-to-base bodies run STAR_SWEEP.**
4. Life Crystals: eat it if you're under 400 HP. A body already at 400 carries the crystal to Q, who routes it to the lowest-HP mage.

### Scripts
*(All scripts report every 5 minutes. Universal stops: HP < 35% with no healing potion; "RALLY" called; a boss spawns.)*

**BASE_BUILD (Q, S1)**
```
Chop trees within 80 tiles of spawn to 500 wood. Workbench, Furnace, Sawmill, Loom; anvil from first iron/lead or buy Iron Anvil from Merchant.
Build two stacked columns of rooms, each 10 wide x 6 tall inside, wood walls behind, platform floors, door, torch, chair, table.
Housing Query each; fix until valid. Place bank chest + labelled chests (ORE, BARS, GEMS, HERBS, FISH, POTIONS, AMMO, ACCS).
STOP: 8 valid rooms AND stations placed, OR T+0:30. REPORT invalid rooms by reason.
```

**SURFACE_W / SURFACE_E (M3, M4, R1)**
```
Walk the surface toward the edge. Enter every cave mouth to ~60 tiles deep; loot chests and pots; mine copper..platinum veins you pass;
kill Wulfrum robots (keep scrap); pick up Fallen Stars at night; note biome edges, sky islands overhead, pyramids, shrines (Calamity), marble/granite caves.
STOP: world edge OR 25 min OR HP<40%. REPORT position, crystals eaten, accessories found, biomes mapped.
```

**CAVE_DIVE_* (M1, M2, S2, S3, R2)**
```
Pick the nearest large cave in your sector; explore like a player (open passages, chasms, lakes, sideways before down);
loot all chests/pots, eat Life Crystals, mine gems (priority Emerald/Sapphire for staves, 15-gem hooks) and Gold/Platinum;
torch every 12 tiles; rope up dead ends; never dig into lava; avoid the evil biome until ORB_RAID.
STOP: 8 crystals OR 30 min OR HP<40% OR inventory full. Then mirror/recall home, dump loot.
```

**ORB_RAID (M1 + one escort)**
```
Enter the evil biome via an open chasm. Reach an orb/heart chamber (bombs/dynamite from the Demolitionist if blocks need clearing [?]).
Smash ONE orb, collect Musket/Undertaker + 100 balls; smash a SECOND orb. DO NOT smash a third (it summons the boss).
STOP: 2 orbs smashed OR 25 min OR HP<40%. REPORT orbs smashed count to chat (team-wide counter).
```

**METEOR_WATCH / METEOR_MINE (M1, M2)**
```
Each midnight after the orb raid, listen for the meteor landing message. On landing: drink Obsidian Skin [V recipe] if available,
mine all meteorite with a Gold/Platinum pickaxe [?], smelt at a furnace (3 ore → 1 bar).
Hand bars to Q: Space Guns first (20 each), then Meteor set pieces, then Star Cannons.
STOP: deposit fully mined OR 25 min.
```

**JUNGLE_RUN (S1)**
```
Collect: 50 Stinger, 15 Vine, 40 Jungle Spores, 75 Rich Mahogany (Belladonna x3 + Snapthorn x3), loot Ivy chests (Anklet of the Wind, Flower Boots, Boomstick),
Nature's Gift if found. Do not break hive larvae.
STOP: mats for 3 Belladonna + 3 Snapthorn OR 35 min.
```

**DESERT_RUN (M4)**
```
Collect 15 Amber, 9 Antlion Mandible (+ extra for Mining Potions), 30 Palm Wood (Sun Spirit x3), cactus for Swiftness,
Sandstorm in a Bottle (pyramid), Sturdy Fossil if trivial. Note the Sunken Sea entrance, don't enter.
STOP: mats done OR 35 min.
```

**ICE_RUN (M2)**
```
Kill Flinxes to 30 Flinx Fur (3 Flinx Fur Coats + spare), loot Ice chests (Blizzard in a Bottle, Flurry Boots, Ice Mirror),
gather 30 Shiverthorn (Icicle Staffs), collect Ice Torches/craft them for Frostburn Arrows.
STOP: 30 fur + 2 Ice chests OR 35 min.
```

**SKY_ISLANDS (M3, after getting an extra jump)**
```
Pillar or platform up to islands seen. Loot Skyware chests (Shiny Red Balloon, Lucky Horseshoe, Starfury, Fledgling Wings 1/40),
kill harpies for 20 Feathers. STOP: islands within 1/3 world visited OR 25 min.
```

**HERB_FARM + ALCHEMY (Q, background)**
```
Clay Pots (5 clay each at furnace [V]) on a sunny roof; >=6 of each herb. Glass (2 sand) → Bottles → Bottled Water.
Brew to Gate 4 targets; Lesser Healing x2 = Mushroom + 2 Gel + 2 Bottles; Healing = 2 Lesser + Glowing Mushroom [V].
```

**FISHING_RUN (R1)**
```
Underground/cavern water: Armored Cavefish (Endurance), Specular Fish (Recall/Wormhole), Variegated Lardfish (Summoning), Obsidifish if in lava? (skip).
STOP: 20 Cavefish + 10 Specular + 10 Lardfish OR 40 min.
```

**HELLEVATOR (S2 top, M3 bottom)**
```
3-wide shaft from base edge; rope column on one side; ledge every 150 tiles; dynamite hard sections; Lucky Horseshoe on the faller.
Mining Potion (Antlion Mandible + Blinkroot [V]) if brewed.
STOP: Underworld reached OR 40 min OR HP<40%.
```

**UNDERWORLD_SCOUT (S3)**
```
Obsidian Skin on. Map the ash surface from the shaft both ways ~1,500 tiles; mark lava lakes, the flattest run toward the world centre, ruined houses.
STOP: 30 min OR HP<40%.
```

**BRIDGE_BUILD (S1, M4, R1, M3; S2 ceiling)**
```
Height: ~12 tiles above lava, ~35 below the ash ceiling.
Lower deck: continuous 1-tile blocks (ash/stone/obsidian). Upper deck: platform row 9 tiles above.
Clear ash/hellstone above the decks to ~22 tiles clearance.
Every 50 tiles: campfire + Heart Lantern (Life Crystal + 4 Chain [V]; only if spare crystals) — Levy reads nearby station buffs [V StationBuffSystem; which stations [?]].
Bed rooms at the landing and at 50% and 80% of length.
Start at the OUTER end (toward the world edge) and build toward the world centre.
STOP: 2,000 tiles OR T+2:45 OR HP<35%.
```

**VOODOO_HUNT (S3 + R2)**
```
Stay on the finished bridge. Engage a Voodoo Demon only when it's over the bridge or solid ash; if it drifts over lava, back off.
(A doll falling in lava with the Guide alive summons the Wall early.)
STOP: 2 dolls banked OR T+2:45.
```

**STAR_SWEEP (nightly, 2 bodies)**
```
Run the surface ±800 tiles from base picking up Fallen Stars until dawn. Deliver: Mana Crystals first (5 stars each), then Star Cannon ammo, Jester arrows, potions.
```

**WATCHDOG (Q)**
```
Every 5 min check reports. 2 missed reports: ping, then reassign the job and send the nearest body with a Wormhole Potion
(3 Bottled Water + Specular Fish + Blinkroot → 3 [V]; Merchant also sells them when happy [V Calamity shop]).
```

**ABYSS_RAID (optional, only if Gate 3 is green early)**
```
Two bodies with Gills potions + Shine, 400 HP. Enter the Abyss chasm on the dungeon side, loot island chests in layers 2–3 only.
Targets: Black Anurian x2, Archerfish x2. STOP: 25 min OR HP<50% OR breath trouble.
```

---

## 6. The Wall fight

### Arena
- **Two decks**, ≥1,500 tiles (target 2,000), built outward from the edge end toward the world centre.
- **Summon point:** the edge end. The Wall spawns behind the summoner and travels toward the world centre [?]; confirm on the wiki.
- **Travel estimate:** if the targeted body holds ~25–35 tiles in front, the Wall moves at ×0.5–0.7 of its base speed [V formula]. That's ~1.3 px/tick at full HP, rising to ~3.7 px/tick near death, averaging ~9 tiles/s. A 100-s kill uses ~900 tiles, so 1,500 tiles leaves margin.

### Buffs (drunk at "MARK", 20 s before the doll)
- Everyone: Ironskin, Regeneration, Swiftness, Endurance, Obsidian Skin.
- Mages: Magic Power + Mana Regeneration.
- Summoners: Summoning.
- Rangers: Archery (Daybloom + Lens [V]).
- Campfire and Heart Lantern buffs come from the bridge stations.
- Whether Levy applies each potion is part of risk 2 [?].

### Formation and stance
- **Lower deck:** R1, R2, M3, M4. **Upper deck:** Q, M1, M2. **Summoners:** S1 and S2 on the lower deck; S3 at the rear of the upper deck.
- **`keep_distance` = 28 tiles** from the Wall front. Hard band: 24–36. **Never past 50** (60 tiles triggers the charge timer [V]).
- **`kite_direction`** = away from the Wall. **`retreat_HP`** = 45%: drink a potion, then drop back 4 tiles. Never sprint ahead.
- **`focus_target`:**
  - Mages and rangers: Wall. The eyes share its HP [V Levy `TryGetRoot` uses `realLife` for the eyes].
  - Summoners: default (their minions take the nearest hostile — Hungry and Leeches).
- **Hooks:** onto the deck only.

### Calls (Q calls Wall HP every 10 s; S3 calls distance)
- **"TOO FAR"**: any body >45 tiles ahead.
- **"40%"**: the eyes detach and fire without line of sight [V]. Spread across both decks and take a frozen-frame look.
- **"<20%"**: everything on the Wall; summoners whip the Wall to tag it.

### On a wipe
1. The Wall despawns once no targets remain [?]. The Guide is dead.
2. Respawn at the bridge beds or the landing. Coins dropped over lava are gone (≤5 gold each).
3. **5-minute debrief.**
   - Charge triggered? Reduce `keep_distance` by 4.
   - Swamped by Hungry? Move one mage to the Icicle Staff, the summoners forward.
   - Laser deaths? Spread across 3 rows (add a deck), raise `retreat_HP` to 55%.
4. **The Guide must respawn** before the second doll works. He's a town NPC needing a free valid room, probably by day [?]. Use the wait to brew and extend the bridge.

---

## 7. Contingencies

**Deaths in the Underworld**
- Respawn at the landing/bridge beds. Re-drink Obsidian Skin before going back.
- Coins: the ≤5-gold rule.

**Guide dies**
- He's needed for the doll. Keep him in an interior room with no outside door; Blood Moon zombies open doors.
- Keep one spare valid room so he can respawn [?].

**Nurse dies**
- Inconvenience only. Calamity Death mode doubles her price, and a live boss ×5 [V]. She isn't part of the Wall plan.

**Eye of Cthulhu spawns naturally**
1. Everyone mirrors to base. Bank coins.
2. Fight from the base platforms with healing potions.
3. If it goes badly, survive until dawn (it leaves) [?].
- Winning gives the **Dryad**, 1 Shield of Cthulhu (to Q) and Demonite/Crimtane ore.

**Blood Moon**
- Base doors shut. 2 bodies fish (Blood Moon catches) or farm coins on platforms. Nobody explores the surface.

**Goblin Army** (possible after an orb smash [?])
- Defend at base platforms. Reward: the Goblin Tinkerer: Rocket Boots, Grappling Hook, Tinkerer's Workshop [V shop] → Lightning Boots and balloon bundles.

**Bad world generation**
- **No meteorite by T+2:15:**
  - Mages go gem staves.
  - Rangers go Frostburn bows.
  - **Raise the bridge target to 2,000+ tiles**, since the kill will be slower.
- **Silver vs tungsten / gold vs platinum:** follow the ore (Sapphire Staff for silver worlds, Emerald for tungsten).
- **Gold world:** no Platinum damage reduction. Take Gold armor + Ironskin and Endurance, and push more Life Crystals.
- **Jungle far:** summoners use Sun Spirit (Desert) or Wulfrum Controller.
- **Desert far:** Belladonna for all three.
- **Corruption vs Crimson:** irrelevant (2 orbs either way).
- **Evil biome chasms sealed:** dynamite.

**A body stuck or idle**
- WATCHDOG script.
- Second failure: its jobs move to the next idle body by the Gate priority list.

**Accidental Wall summon**
- Everyone on the bridge kites as in §6. Everyone elsewhere mirrors home.
- If the bridge is under 600 tiles: retreat and let it despawn.

---

## 8. Honest time estimate and the 3 riskiest assumptions

**Estimate:**
- First Wall attempt **≈ T+3:00** (median).
- **Kill by ~3:20** (median); **80% by ~4:30**, allowing one retry and the Guide wait.
- Dropping every boss and hellstone saves ~60–90 min against a conventional route. That saving is the plan's main claim.

**Riskiest assumptions:**
1. **A meteorite lands in time.** Orb smashes enable it [?], but it isn't guaranteed, and the Space Gun core depends on it.
   - Fallback: gem staves + summons + bows. That's roughly −35% team DPS, which pushes the kill to ~100–150 s. That's still inside a 2,000-tile bridge.
2. **Levy body semantics:**
   - How Life/Mana Crystals map to body HP and mana.
   - Which potion buffs `ApplyPotionBuffs` honors.
   - Whether bodies kite cleanly in a 10-body lane.
   - Verified: Levy reads vanilla movement, defense and minion stats. Calamity dash and dodge items don't register as dashes.
   - Unverified: everything else Levy-side.
3. **Kiting discipline at Death-mode Wall speeds.** The source is unforgiving: at low HP the charge timer is **0.33 s** past 60 tiles [V]. If the Wall's chosen target body overshoots or falls off the deck, the Wall charges at ×3.25 with enraged lasers.
   - Mitigation: a 28-tile keep distance, two clean decks, S3 calling distance, a frozen-frame look at 40%.

**Honorable mention:** Life Crystal supply in a large world (150 for 10 × 400 HP is probably more than exists [?]). The plan already accepts a ~340 HP average.

---

## Source pointers

| Topic | File |
|---|---|
| Calamity weapon changes | `/home/user/tml-save-2026.10/ModSources/CalamityMod/Items/CalamityGlobalItemTweaks.cs` |
| Wall AI | `.../CalamityMod/NPCs/VanillaNPCAIOverrides/Bosses/WallOfFleshAI.cs` |
| Wall HP ×2, element resistances | `.../NPCs/CalamityGlobalNPC.cs` (RevDeathStatChanges; Demons +Cold/+Sickness/−Heat) |
| Shops (M1 Garand, Counter Scarf, Nature's Gift, Wormhole) | `.../NPCs/CalamityGlobalTownNPC.cs` (ModifyShop); vanilla `scratchpad/calcode/vanilla/Terraria.NPCShopDatabase.cs` |
| Aerialite gate | `.../World/AerialiteOreGen.cs`, `.../NPCs/NormalNPCs/AeroSlime.cs` |
| Abyss chests | `.../World/Abyss.cs` |
| Shrines | `.../World/UndergroundShrines.cs` |
| Vanilla recipes | `scratchpad/calcode/vanilla/Terraria.Recipe.cs` (parser: `scratchpad/agents/parliament/tools/rec.py`) |
| Levy bodies | `/home/user/total-mobilization/levy-mod/Levy/Content/NPCs/SoldierNPC.cs` (dummy Player stats), `.../Summon.cs`, `Common/Movement/MovementAbilities.cs` (dash = dashType), `Common/Boss/BossRule.cs` (boss HP scaling) |
