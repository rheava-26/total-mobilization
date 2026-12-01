# Seat 1: AGES. The Keeper's paper

*Domain: the Ages spine (Information, Fusion, Space), the `UPGRADES` table that re-arms units, `effDef`, the era gates, and the TECH ERA chip. All line numbers are `title.html` on this branch (14,804 lines).*

## Opening

I keep the Ages. They are the spine of the research tree and the only part of it that is safe, so every other branch hangs off them. They are also the reason the President can see the tech level of an army: the `UPGRADES` table makes old units wear new gear. The spine does its main job well. It is a toll gate with a big payoff, and it feeds the exponential growth the President loves. But the Ages are the oldest text in the game and the player is told things that are not true. Fusion promises an aircraft ceiling that no code gives. The best thing Fusion does, amphibious armor, is not on its card. Space Age re-arms no unit at all. I want the text honest first, then one real visible payoff per Age.

---

## The audit

### A. The spine (RESEARCH nodes, lines 4125-4128)

**Information Age (`info`, line 4126).** The root node. Cost 0, no `apply`. `G.unlocked.info` is true at start (line 4210). Six nodes list it as a prerequisite (`directedenergy`, `automation`, `biotech`, `psistudies`, `pointdefense`, `fusion`), and `RES_EDGES` (line 4169) draws their lines from it.
- **Verdict: KEEP.**
- **Why:** it is only a graph anchor, but the tree cannot draw or gate without it. Nothing depends on its text being long. Its effect line "full conventional arsenal already mobilized" is true: the base units are free from game start.

**Fusion Age (`fusion`, line 4127).** Cost 110 × 1.6 = 176 influence (loop at line 4167), 16 sim-seconds. `apply` adds +0.45 to `G.mult.econ`, and `inf: 5` adds +5 to `G.infBonus` (line 5339). The card text is:
- "+45% Industrial Capacity": true, but also incomplete. `em = 1 + G.mult.econ` multiplies manpower too (`mpR *= (1 + G.mult.mp) * em`, line 8108). Manpower grows the army cap.
- "+5 influence/sec": the real income is `(2.0 + infBonus) × effStab/100 × momentum` (line 8157). Fusion takes the base from 2.0 to 7.0, so influence income is 3.5 times higher. The player sees "+5" but at 65% stability it is about +3.3 and rises with momentum.
- "Aircraft gain a higher ceiling": **FALSE.** Aircraft fly at `airTopY()` = `MESO_TOP()` (line 1726). That is a fixed constant. No code reads `unlocked.fusion` for flight. `G.mult.airspd` and `G.mult.navalrng` are read in five places (lines 4877, 9965, 10342, 10363, 12337-12338) but nothing in `RESEARCH` ever raises them. They are fossils of the old Fusion bonus.
- The card does not say that tracked armor becomes amphibious. That is the biggest visible thing Fusion does (see section C).
- **Verdict: REWORK (text and announcement), plus keep every number.**
- **Why:** this is the first big purchase of every game. It gates 8 of the 10 tier-2 nodes (`resLocked`, lines 5287-5288), so every player reads this card. It must not lie and must not hide its best effect.
- **Change:** rewrite `eff` to: "+45% industry and manpower. +5 influence per second. Tracked armor drives over open water and moves faster. Combat drones become Hornets." Drop the ceiling sentence. Make the toast at line 5344 say the same. List the amphibious units under UNLOCKS on the card (it shows only `units`/`blds`, lines 13385-13390, and Fusion has neither).
- **Enemy answer:** none needed, because only text changes. The existing answer to amphibious armor is that enemy ground armor (gtank, gmech) already rides the sea surface (line 10964).

**Space Age (`spaceage`, line 4128).** Cost 280 × 1.6 = 448, 30 sim-seconds, tier 2, needs Fusion. `apply`: +0.70 `mult.econ`, +10 `mult.capb`, `society('machine')`. It unlocks the Space Station and Deep-Ore Excavator (`blds`). The Excavator also needs Automation (`reqs`, line 4512).
- Total income multiplier after both Ages is ×2.15 on IC and manpower.
- "+10 army cap" is under-stated. `armyCap()` multiplies the sum by `ARMY_WEIGHT_MULT = 6` (lines 4416, 4433), so the HUD number moves by +60.
- "Railgun launch slings satellites to orbit" is true: `railLaunch` is set only if Space Age is researched (line 4901) and the climb is 560 against 150 (line 10164). It only covers units launched after the research.
- `society('machine')` only repaints the sky and tint (lines 4171-4175). Nothing reads `G.society === 'machine'`; only `dystopia` is tested (lines 1032, 1147). It is not on the card.
- **Verdict: UPGRADE.**
- **Why:** the Age is the strongest economic step in the game and unlocks all nine tier-3 nodes. But it is the only Age with no `UPGRADES` rung (nothing in the table uses `era: 'spaceage'`), so the army looks the same before and after.
- **Change:** add one visible Space Age re-arm (see section E, "the Space Age rung"). Fix the army-cap text to "+60 army weight" or say "+10" and show the weight scale (a Systems seat decision; I flag it). Add the sky change to the card: "The sky turns steel-blue."
- **Enemy answer:** the SAM reach grows to the thermosphere, so the exosphere platforms (bulwark, Orbital Annihilator, Autodrone Bombarder) remain out of its reach by design. They are the answer.

### B. The era gate machinery

**Tier 2 gate: "Requires the FUSION AGE" (`resLocked` line 5287; `prereqPending` line 5313).** Any tier-2 node needs Fusion researched or queued. Tier-2 nodes: `orbitalcmd`, `plasma`, `robotics`, `nanotech`, `transhuman`, `cloning`, `telekinesis`, `microrockets`, `shieldtech`, plus `spaceage` itself.
- **Verdict: KEEP.**
- **Why:** it is a real toll. It makes the first spend a decision about tempo. But it should be a visible rule: the node card says "requires Fusion Age" (line 13377), which is fine.
- **One flaw:** tier is a second, silent gate on top of `pre`. `plasma` has `pre: directedenergy` only, so the player is told "requires Fusion Age" even though the tree draws no line to Fusion. Draw a faint edge from `fusion` to every tier-2 node, or list the gate in the line text. See Dead weight.

**Tier 3 gate: "Requires the SPACE AGE" (line 5288; `prereqPending` line 5314).** Same pattern. Tier-3 nodes: `antimatter`, `colossus`, `airfortress`, `superhumans`, `titans`, `psionics`, `shapeshifter`, `particlebeam`, `minishield`.
- **Verdict: KEEP.**
- **Why:** this is the shape of the tree the President likes: early, mid, late. 448 influence is a fair price for all of the late game.

**`curTier()` (line 4170) and `curEra()` (line 1734).** Two functions for the same fact (1/2/3 against 0/1/2). Both are used. Names are copied by hand in at least five places: lines 12967, 13100, 13249, 13411, 13521.
- **Verdict: MERGE** into `curEra()` plus one `ERA_NAMES` table.
- **Why:** pure upkeep. Five arrays that can drift apart. No behaviour change.

**Era state in the world (`neonBuilding`, lines 11474, 11504, 11928).** Buildings get a cyan neon outline at Fusion and magenta at Space Age. The manual (line 803) mentions it.
- **Verdict: KEEP.**
- **Why:** it is the only world-wide "the age changed" signal, and it is cheap. The code comment at line 1734 also says it "drives sleeker aircraft". I found no aircraft code that reads `curEra()`. The comment is stale.

**Combat Drop era sets (line 9007).** `curEra()` picks four infantry, then shock/shock/tank, then android/android/cyborg. Each unit falls back to `inf` if its research is missing (the `req` filter).
- **Verdict: KEEP, note for Strikes seat.**
- **Why:** it is a nice use of the era. But a player at Space Age without Robotics or Transhumanism gets three infantry, so the "orbital landing" label is cosmetic until they research the units.

### C. The `UPGRADES` table (lines 3927-3968) and `effDef` (line 3971)

**`effDef(key)` (line 3971).** Returns the base def, or a cached copy with the unlocked rungs layered on. Array entries stack in order and are cached by signature (`base._upc`, lines 3975-3982). Single entries cache as `base._up` (line 3984). Identity is stable, so `airFilter` and others can memoise on it (line 5132).
- **Verdict: KEEP.**
- **Why:** it works, it is fast, and it handles stacked rungs. One loose end: the cache copies `base._upc` into the copy (`Object.assign({}, base)` after `_upc` is set), so each cached def points back at the cache. Harmless today, but nothing may ever serialise a def.

**`applyEraUpgrades()` (line 4916) and `upgradeSquadLoadout()` (line 4924).** When research finishes, every fielded unit swaps `u.d` to the new def and keeps its HP fraction. Swarms redo per-body HP.
- **Verdict: KEEP.**
- **Why:** this is why the President sees the army change under their feet. It is called from `finishResearch` (line 5343) and from the `microrkt`, `minishield` and `particlebeam` `apply`s.
- **One flaw:** `u.maxHp` is reset from `nd.hp * .66` (line 4918) and does not re-apply the Gene Facility `bioQual` bonus that `spawnUnit` adds (line 4896). A bio unit that gets a rung loses its bonus. Only bio units are affected, and only if a bio unit ever gets a rung, which none does now. Flag it for later.

**Fusion rung: `cdrone` to Heavy Drone "Hornet" (line 3928).** HP 30 to 60, range 460 to 540, dmg 26 to 31, but rate 2.2 to 2.64 (rate is seconds between shots, the Dreadnought comment at line 3911 confirms it). Damage per second is 11.8 before and 11.7 after. Cost is unchanged.
- **Verdict: UPGRADE.**
- **Why:** the Hornet is an honest tough-and-longer-range swap, but the card text says "car-sized, missile-armed", which is the only change the player reads. It really is a double-HP, +17% range unit at the same cost. Say so.
- **Change:** fix the rate so the Hornet does what a Fusion drone should: dmg 31, rate 2.2 (a real +17% damage per second). Rewrite `ds`: "Heavy combat drone squadron. Twice the hull, +17% range. Missile-armed. Refills from your airbase." The `kamikaze: false` key is a no-op: the base has no `kamikaze` key (line 3863).
- **Enemy answer:** drones are the unit the fleet's interceptors and flak already hunt. A swarm that grows to 48 bodies (`nMax`, line 4590) still dies to the escorts' point defence walls (v4.4 changelog).

**Fusion rung: amphibious tracked armor, eight units (lines 3933-3944).** `tank`, `heavytank`, `arty`, `mlrs`, `mammoth`, `hydra`, `landdread`, `mobilefortress`. Each gets `amphibious: true` and a faster `speed` from `AMPH_SPEED` (line 3925). The movement code lets amphibious units ride `landY` over water (lines 10281-10292), and the transport code will not set non-amphibious units down in water (lines 5466-5468, 10061-10066).
- **Verdict: UPGRADE** (keep all eight, add one, fix the text).
- **Why:** this is the cleanest answer to "ground units felt wonky" in the whole game. The Line stays one-dimensional on land, and the sea becomes a second road. It is real and visible and it is the best reason to research Fusion.
- **Changes:**
  1. Rewrite `AMPH_DS` (line 3926). It is ALL-CAPS ("FUSION AGE", "AMPHIBIOUS"), has history ("Past the"), and runs two sentences. New: "Hover-assisted tracks cross open water. Moves about 45% faster on land."
  2. Add the TEL "Anvil" (line 3812, speed 4, a tracked launcher) at speed 6. A mobile launcher that stops at the shoreline is the one tracked unit left behind. This is a small reach buff to a strike platform: the answer is that enemy skyfall drops land on the coast anyway and the landing waves hit a launcher on the water the same as on land.
  3. Show the rung in the selection panel. Line 12341 reads only the last unlocked era for stacked entries, so a plasma tank shows "Plasma Weapons" and the amphibious rung disappears. List every active rung.
- **Enemy answer:** the fleet's ground landings and naval units. The `drowning` rule still sinks every non-amphibious unit (line 10302), so infantry are not helped. The fleet's sea hunters (the Walls of the v4.x line) sit in the water the armor now enters.

**Plasma rungs: `inf`, `tank`, `heavytank`, `aa`, `arty` (lines 3930-3939); `destroyer`, `skypatrol`, `skydestroyer` (lines 3956-3958).** Eight units re-arm with plasma at Plasma Weapons. Numbers belong to the Energy seat. I audit only the table logic.
- **Verdict: KEEP (numbers to Energy).**
- **Why:** the ladder is clear and `effDef` stacks it cleanly. The `aa` Rotator sets `ceil: .60` against the Hailstorm's `.64` (line 3799), a real, unannounced reach buff of about 4% of the world height. The `ds` does say "mesosphere", so it is readable.

**Microrocket rungs: `strikejet`, `bomber`, `heli` (lines 3946-3948).** Three aircraft swap to `microrkt` weapon.
- **Verdict: KEEP (to Defense/AirSea seats).**
- **Why:** it matches the rule that missile planes keep missiles. Dmg per second: Warthog 48/3.52 = 13.6 to 35/4.4 = 8.0 per salvo, but each salvo splits into submunitions. I cannot verify the per-submunition count here, so the AirSea Keeper should check that the rung is not a hidden nerf.

**Particle rungs: `battlecruiser`, `skyrailgun` (lines 3960-3961).** Capital hulls swap to `particle`.
- **Verdict: KEEP (to Energy seat).**

**Minishield rungs: ten hulls (lines 3956-3967).** Each gets a personal shield pool: destroyer 90, battlecruiser 150, cruiser 130, battleship 160, carrier 170, skypatrol 330, skydestroyer 450, skycruiser 610, skyrailgun 750, nanoforge 950.
- **Verdict: KEEP (to Defense seat).**
- **Why:** this is a real visible effect with a clear owner. The shield scales with hull size.

**The Space Age rung that does not exist.** No entry uses `era: 'spaceage'`.
- **Verdict: UPGRADE (add one rung, below).**

### D. The TECH ERA chip

**TECH ERA cell (HTML line 872; update line 13521).** Shows a Roman numeral (I, II, III) and "INFO / FUSION / SPACE AGE". It sits in the subbar. The tooltip says "Advancing to Fusion or Space Age unlocks higher tiers."
- **Verdict: REWORK.**
- **Why:** the numeral and the name say the same thing twice. The tooltip tells the player nothing they cannot see. The chip does not show the one thing a player wants: what the next Age costs and whether they are saving for it. It also does not open anything. The Fear chip next to it does (line 871, "Click to open the Alarm Panel").
- **Change:**
  1. Drop the Roman numeral. Show the Age name large, and under it the next Age's price: "FUSION AGE" over "SPACE AGE 448 INF" (use `resCostOf`, line 5296, so Research Labs lower it).
  2. When research is paid for and in progress, show its percent (the data is already in `G.research`, line 13413).
  3. Click opens the research tree centred on the current Age (the camera code at line 13367 already does this).
  4. New tooltip: "Your tech age. Fusion opens tier 2 research. Space Age opens tier 3."
- **Enemy answer:** none needed, because this is information only. Fear is the real answer to Ages and the chip should say so (see Missed chains).

**Research modal "Era" label (`resEra`, line 13411).** A third copy of the same strings in the research header.
- **Verdict: MERGE** into the `ERA_NAMES` table with the chip (see `curTier`).

**After-Action "Era Reached" rows (lines 12721, 12967, 13100, 13249).** Four more readers.
- **Verdict: KEEP, point them at `ERA_NAMES`.**

### E. Proposed additions (named so the Clerk can tick them)

**The Space Age rung.** Add to `UPGRADES`:
`sam: { era: 'spaceage', name: 'SAM "Aegis-AA" Exo', ceil: .40, range: 700, ds: 'Exo-atmospheric interceptors. Reaches the thermosphere. Cannot hit the exosphere.' }`
- Today the SAM reaches `ceil .60` (line 3802) and the Hailstorm `.64`. The enemy comes down from orbit and spends the most dangerous part of its fall in the thermosphere (v4.3 "every gun has a ceiling" changelog), where only railguns and orbital units can hit it.
- The change gives every SAM in the field a real new job the moment Space Age lands, with no new unit to build. It is one standing choice: research once.
- **Enemy answer:** the exosphere platforms (bulwark, Orbital Annihilator, Autodrone Bombarder) sit above `.22` and stay out of reach. The Skyfortress "Hive" and shielded strikewings are broken only by missiles, so the SAM answers the strikewing, which is correct. The fleet's escort walls hold a point-defence budget (v4.4) and will spend it on the new rockets.
- **Cost check:** same IC and manpower. Range 620 to 700 is +13%. Not a nerf, not power creep, because the new reach only touches targets the player already had to pay railguns for.

---

## Dead weight

1. **Seven always-true unlock flags (line 4210):** `mobilize`, `metals`, `rocketry`, `navalpwr`, `avionics`, `orbital`, `kinetics` are set true at game start and are not `RESEARCH` nodes. `mobilize` and `avionics` have zero `req` users. The other five gate units and buildings that can never be locked (`orbital` 5 users, `kinetics` 4, `rocketry` 2, `navalpwr` 2, `metals` 1). The unit text still says "(req Heavy Alloys)" and "(req Kinetic Weapons)" (lines 3798, 3803), which names a gate that no longer exists. Strip the flags and the "(req …)" tails, or the player will keep looking for the research.
2. **`G.res`, `resR`, `mult.res`, `econ.res` (lines 4207, 4217, 8102-8108, 8125):** a research-points currency that accrues every tick and nothing reads. The `.cell.res` CSS class (line 80) and the `hRes` id belong to the TECH ERA chip, not to this currency, so the names mislead. Delete the accrual and rename the chip's ids.
3. **`G.mult.airspd` and `G.mult.navalrng` (lines 4217, 4877, 9965, 10342, 10363, 12337-12338):** read in five places, never raised. Either give a Fusion or Space Age effect to them (aircraft speed) or delete the reads. I vote delete, because air was called overpowered.
4. **Stale comments:** line 4129 says the Space branch "branches off the SPACE AGE", but `orbitalcmd` requires only Fusion (line 4130). Line 1734 says `curEra` drives "sleeker aircraft". Line 3913 says "Past the FUSION AGE your conventional line is re-armed with plasma", which is wrong since plasma is its own research (line 3929 says so).
5. **`kamikaze: false` on the Hornet (line 3928):** the base has no such key. No effect.
6. **Achievement named "Space Age" (line 1027):** it means "40 space units". It collides with the research node of the same name. Rename it "Orbital Armada".

## Broken or invisible

1. **Fusion's aircraft ceiling (line 4127)** does not exist in code. FALSE text.
2. **Fusion's amphibious armor** is not on the Fusion card or toast (lines 4127, 5344). Invisible to the player who is deciding whether to buy it.
3. **Fusion and Space Age manpower:** the econ multiplier (line 8108) raises manpower as well as IC. The card says IC only.
4. **"+5 influence/sec"** is really +5 to a base of 2.0, then scaled by stability and momentum (line 8157). It reads as a flat number but it is a ×3.5 multiplier.
5. **"+10 army cap"** is +60 on the HUD, because of `ARMY_WEIGHT_MULT = 6` (line 4416).
6. **The 'machine' society** (line 4128) repaints the sky only. No rule, event or text reads it. It is a dead state.
7. **Hornet damage per second** is unchanged (11.8 against 11.7). The player is told the squadron is "heavy", but the damage the player sees is the same.
8. **The era row in the selection panel (line 12341)** shows only the last rung of a stacked entry, so a plasma tank hides its amphibious rung.
9. **The tier gate has no line on the tree.** The player sees `plasma` hanging from Directed Energy and is told it "requires Fusion Age" with no edge to Fusion.
10. **Style:** `AMPH_DS` (line 3926) breaks the player-text rule (all caps, history phrase, two sentences). `cdrone` base `ds` (line 3863) says "Upgrades to heavy Hornet missile drones in the Fusion Age", a forward reference the rule forbids.

## Missed chains

1. **Ages and Fear.** `_icGross` (line 8108) is Fear's industry input. The industry axis is `0.33 × log2(gross / (24 × diff))` (line 7529). Fusion's ×1.45 adds about 0.18 Fear, and the full ×2.15 of Space Age adds about 0.36. The fleet commits an answer at each band (line 7519). So an Age is also a signal to the enemy, yet neither the Age card nor the TECH ERA chip says so. A line on each ("Raises Fear by about 0.2") makes the Age feel like a decision with a cost, with no cap and no nerf.
2. **Ages and the countdown.** At 176 influence, Fusion is out of reach at a start of 50 influence, so the PREP clock is also the Fusion clock. The research draw-down resets momentum (line 8157 and the `infSpentThisFrame` rule), which is the real price of buying Fusion early. The card should say "buying this resets your influence momentum".
3. **Space Age and Combat Drop.** The orbital landing (line 9007) needs Robotics and Transhumanism to be more than infantry. Space Age should also unlock the units that make its drop real: give the Space-era drop a fixed set (Colossus walker excluded) that does not wait for other research.
4. **Space Age and the Space Station.** The station's `req: 'spaceage'` (line 4075) is already the Age's reward, but the station is the one building that makes the satellites skip launch (`noLaunch`, line 4897). The Space Age's own rail launch (line 4901) is therefore a stop-gap that goes away once a station stands. Say so on the card: "Rail launch until you build a Space Station."
5. **Ages and the drop forecast / invasion plan.** The President said the scale of the invasion was never explained. The Ages could be the teacher: each Age completion toast could name the next wave band, since the fleet scales with elapsed time (`t = diff × (1 + invTime/70)`).
6. **Hive Mind cut.** The CUT comment at line 4165 says `hivemind` was a "bare stat combo". Fusion and Space Age are +% IC stat-sticks of the same kind, but they are the economy engine and the gate, which is why I keep them. The same standard should hold: every Age gets one visible thing (amphibious armor; the SAM rung) so that none is a bare stat-stick.

---

## The Keeper's top 5

1. **Make Fusion's card tell the truth.** Remove the false aircraft ceiling, list amphibious armor, say manpower and the ×3.5 influence base, and fix the toast (lines 4127, 5344). It is the first big purchase of every game.
2. **Give Space Age a visible re-arm.** Add the `sam` rung with `ceil .40`, range 700. Add one line saying the sky changes and that it raises Fear.
3. **Fix the TECH ERA chip.** Drop the numeral, show the next Age's real price, make it clickable to the tree, add the Fear note to its tooltip (line 872, 13521).
4. **Clear the dead gates and currencies.** Remove the seven always-true flags and the "(req …)" tails, the unread `G.res` currency, and the never-raised `airspd`/`navalrng` levers (lines 4210, 8125, 4217).
5. **Make the Hornet and the amphibious text honest and merge the era-name copies.** Hornet gets a real +17% damage per second; `AMPH_DS` follows the text rule; add the TEL to the amphibious list; merge `curTier` into `curEra` with one `ERA_NAMES` table.
