# Seat 1: AGES. The Clerk's register

This seat covers the Information, Fusion and Space Ages, the `UPGRADES` table that re-arms units already in the field, the era gates, and the TECH ERA chip. The Keeper audited 20 distinct items and proposed a change to 8 of them, plus 4 bundles of pure cleanup. The Adversary contests 6 entries and proves 4 of the Keeper's claims false. The three changes that matter most are: (1) rewrite the Fusion card so it stops claiming an aircraft ceiling that does not exist and names the amphibious armor it actually gives; (2) give the Space Age a visible re-arm, which the Adversary says should be a railgun rung and not the SAM rung the Keeper proposed; (3) purge the dead gates and the unread research currency, with a headless boot check before it ships.

## The register

- [ ] **Fusion Age: REWORK**
  The card stops promising an aircraft ceiling and starts naming the amphibious tracked armor, the manpower gain and the real influence base.
  Change: rewrite `eff` (line 4127) to "+45% industry and manpower. +5 influence per second. Tracked armor drives over open water and moves faster. Combat drones become Hornets." Make the toast at line 5344 say the same. List the amphibious units under UNLOCKS, which needs a change to the card display at lines 13385-13390. Keep every number. Per the Keeper's missed chains, add a Fear line and a note that buying Fusion resets influence momentum. No enemy answer is needed because only text changes.
  Adversary: agrees with the rewrite. FALSE CLAIM on the Keeper's count: `resLocked` (line 5287) gates every tier-2 node, all ten, not "8 of 10". The Adversary also marks the Fear figure as a target nudge, so write "raises Fear" with no number. **CONTESTED** on the number only.

- [ ] **Space Age re-arm rung (sam "Aegis-AA" Exo): UPGRADE**
  The Space Age gives the existing SAMs a new job, reaching the thermosphere. The Adversary says the planned rung does not do that on most screens.
  Change (Keeper): add to `UPGRADES` an entry `sam` with `era: 'spaceage'`, `ceil: .40`, `range: 700`, and the text "Exo-atmospheric interceptors. Reaches the thermosphere. Cannot hit the exosphere." Same IC and manpower. Enemy answer (Keeper): exosphere platforms stay out of reach.
  Adversary: **CONTESTED**. Range 700 stops the rocket before the ceiling does, so the ceiling is mostly decorative (ground sits at 1.76 H, the `.40` line at 0.76 H, lines 1708-1711). The text would be false on most screens (reasoning, not measured). The SAM Battery building (`samsite`, line 4025) is in `BUILDINGS`, so `effDef` never touches it. The fleet's space response (`spaceReach`, lines 7238, 7254) never fires for a `.40` SAM. `ceilLabel` (line 12372) would print "up to stratosphere". Alternative: re-arm the railgun "Lance" (`ceil` 0, range 1000 to 1200 at Space Age, text "Mass-driver rails. Reaches any altitude."), because rail damage feeds `spaceReach` and the fleet really does answer it. The Space seat must confirm the numbers.

- [ ] **TECH ERA chip: REWORK**
  The chip shows the next Age's real price, opens the research tree when clicked, and shows research progress.
  Change: drop the Roman numeral (HTML line 872, update line 13521). Show the Age name large and under it the next Age's price, for example "SPACE AGE 448 INF", using `resCostOf` (line 5296) so Research Labs lower it. When research is in progress, show its percent from `G.research` (line 13413). Clicking opens the tree centred on the current Age (camera code at line 13367). New tooltip: "Your tech age. Fusion opens tier 2 research. Space Age opens tier 3." No enemy answer is needed because this is information only.
  Adversary: **CONTESTED** on the Fear note in the tooltip. Say "raises Fear" with no figure, because the Fear axis is a smoothed, capped log (lines 7517, 7529). The rest is agreed.

- [ ] **Hornet (cdrone upgraded to Heavy Drone "Hornet"): UPGRADE**
  The Hornet is a tougher, longer-ranged drone squadron, but its damage per second barely changes today.
  Change (Keeper): set the Hornet's `dmg` to 31 and `rate` to 2.2 (line 3928), so its damage per second rises. Rewrite `ds`: "Heavy combat drone squadron. Twice the hull, +17% range. Missile-armed. Refills from your airbase." Remove `kamikaze: false`, which has no effect because the base def has no such key (line 3863). Enemy answer (Keeper): the escort flak and point-defence walls, which already hunt drone swarms (swarm cap at line 4590).
  Adversary: **CONTESTED**. Reject the damage buff and keep only the text fix and the key removal. The Hornet already doubles hull HP from 30 to 60 at the same cost, applied to every fielded squad at research time (lines 4916-4934). Drones are the air class the President called overpowered and cheap. FALSE CLAIM on the number: 26 / 2.2 = 11.8 dps and 31 / 2.2 = 14.1 dps, which is +19.2%, not +17%. The +17% is the range gain (540 / 460). Range is also load-bearing: the enemy hijacker stands off at 560 to sit above the Hornet's 540 (lines 7087-7091, 10922).

- [ ] **Amphibious tracked armor (eight units, lines 3933-3944): UPGRADE**
  Eight tracked ground units cross open water at Fusion, which gives the Line a second road through the sea.
  Change (Keeper): keep all eight. Rewrite `AMPH_DS` (line 3926) to "Hover-assisted tracks cross open water. Moves about 45% faster on land." Add the TEL "Anvil" (line 3812) with speed raised from 4 to 6. Show every active rung in the selection panel, since line 12341 shows only the last one, so a plasma tank hides its amphibious rung. Enemy answer (Keeper): the fleet's sea hunters (the Walls), which the Keeper did not verify. The drowning rule (line 10302) still sinks every non-amphibious unit.
  Adversary: **CONTESTED** on the TEL. The comment at lines 3915-3924 limits the change to tracked armor, and a launcher is not armor. Over-water launch gives no new safety or risk, so it is either worthless or a free buff with no answer. Send the TEL to the Strikes seat and do not touch it here, since Desperation is rewriting launchers. FALSE CLAIM on the text: `AMPH_DS` is one sentence with two em-dash asides, not two sentences. The changelog at line 579 does mention amphibious armor, so call it hidden, not unmentioned.

- [ ] **Space Age (card and sky): UPGRADE** (touches held: the army cap)
  The Space Age card gets its army-cap figure right, says the sky changes, and tells the player about the rail launch.
  Change (Keeper): fix the army-cap text, because `armyCap()` multiplies by `ARMY_WEIGHT_MULT = 6` (lines 4416, 4433), so "+10" shows as +60 on the HUD. Add "The sky turns steel-blue." Add "Rail launch until you build a Space Station" (the station sets `noLaunch`, line 4897). Add a Fear line. Keep the `machine` society repaint. No enemy answer is needed for text.
  Adversary: **CONTESTED** on the army-cap fix. At least five research cards say "army cap" (lines 4124-4165), so fix them all in one pass or leave them all. Do not delete the `machine` society. Instead wire it to a real event or policy through the `req.society: 'machine'` hook at line 1123, which no event uses yet.

- [ ] **curTier and curEra: MERGE** (into `curEra()` with one `ERA_NAMES` table)
  Nothing changes for the player. The era names come from one table, not five hand-copied lists.
  Change (Keeper): merge `curTier()` (line 4170) into `curEra()` (line 1734) and add one `ERA_NAMES` table. Remove the hand-copied names at lines 12967, 13100, 13249, 13411 and 13521. Enemy answer: none, no behaviour change.
  Adversary: agrees. Keep the flag names `info`, `fusion` and `space` stable, because `starwars` (line 1034) and the After-Action rows (lines 12967, 13249) read them. Add `ERA_NAMES` rather than renaming any flag.

- [ ] **Research modal "Era" label: MERGE** (into `ERA_NAMES`)
  The research window's era header reads from the same table as the chip, so the two cannot drift apart.
  Change (Keeper): point the label at `ERA_NAMES` (line 13411) together with the chip.
  Adversary: no challenge recorded.

- [ ] **Information Age: KEEP**
  The root Age stays as the tree's anchor. Its text changes to a plain line.
  Change: keep the node and its six prerequisite edges. Adversary's text change: rewrite "full conventional arsenal already mobilized" (line 4126) to "Your starting era." Enemy answer: none, text only.
  Adversary: **CONTESTED** on the text. The line is true but reads like history, which breaks the player-text rule.

- [ ] **Era state in the world (cyan and magenta building outlines): KEEP**
  Buildings glow cyan at Fusion and magenta at Space Age, which is the only world-wide sign that the age changed.
  Change: none to the outline (lines 11474, 11504, 11928). The stale comment at line 1734 changes under Housekeeping, bundle D.
  Adversary: **FALSE CLAIM**. The Keeper said no aircraft code reads `curEra()`. Line 11516 draws an engine glow on every non-low aircraft when `curEra() > 0`: teal at Fusion, blue at Space Age. Keep the glow and do not cut it.

## Housekeeping

- [ ] **Bundle A: dead flags and dead gates (pure cleanup, one tick approves all)**
  - Remove the seven always-true unlock flags set at line 4210: `mobilize`, `metals`, `rocketry`, `navalpwr`, `avionics`, `orbital`, `kinetics`.
  - Remove the `req: '<flag>'` fields on about 14 unit and building defs, or those items will show "REQUIRES RESEARCH" with no research to unlock them (lines 4511, 5255, 12168 are examples).
  - Remove the about 12 "(req ...)" tails from unit text: Kinetic Weapons (3), Naval Power (3), Rocketry (2), Orbital Ops (2), Orbital Operations (1), Heavy Alloys (1). Lines 3798 and 3803 are among them.
  - Before shipping, run one headless boot and grep for `REQUIRES RESEARCH: undefined`. Check the production-line tables (lines 9166-9171, 9175) as well.

- [ ] **Bundle B: unread research-points currency (pure cleanup)**
  - Delete the `G.res` accrual at line 8125, and its setup at lines 4207 and 4217.
  - Delete `econ.res` and `mult.res` (lines 8102-8108).
  - Delete the `res: 'Research'` entry in `MULT_LABELS` (line 13237).
  - Leave the `hRes` and `resR` element ids alone (Adversary: renaming them is churn with no player gain). The Keeper wanted them renamed, so this is contested.

- [ ] **Bundle C: levers that nothing raises (pure cleanup)**
  - Delete the reads of `G.mult.airspd` and `G.mult.navalrng` at lines 4877, 9965, 10342, 10363, 12337-12338 and 13237, and the init at line 4217.
  - Adversary: deletion is harmless and it does not object. **CONTESTED** on the reason. Do not write "air was overpowered" as the reason, because these fields are a free hook for a future Age bonus. Deleting them is a tidy-up, not a pre-emptive nerf.

- [ ] **Bundle D: stale comments, false text and dead keys (pure cleanup)**
  - Remove `kamikaze: false` from the Hornet at line 3928. It has no effect.
  - Fix the comment at line 4129, which says the Space branch "branches off the SPACE AGE". `orbitalcmd` needs only Fusion (line 4130).
  - Fix the comment at line 1734. Replace "drives sleeker aircraft" with "engine glow" to match line 11516.
  - Fix the comment at line 3913. It says plasma re-arms the line past Fusion, but plasma is its own research (line 3929).
  - Fix the base `ds` of `cdrone` at line 3863, which refers forward to "the Fusion Age".
  - Rename the achievement "Space Age" at line 1027 to "Orbital Armada", since it means 40 space units. Adversary agrees. This belongs to the Frontend seat. The `starwars` achievement at line 1034 reads the research flag, so the rename is safe.

## Missed items

- [ ] **ERA UPGRADE label on the selection card (line 12341).** The label teaches the player that plasma is an Age. Rename it "RE-ARM" and show every active rung.
- [ ] **Text rule on the other re-arm strings.** Rewrite `ds` on `landdread` and `mobilefortress` (lines 3943-3944). Stop the plasma rungs for `tank`, `heavytank` and `arty` (lines 3934-3939) from appending `AMPH_DS` a second time.
- [ ] **Band labels (`ceilLabel`, line 12372).** It prints "up to stratosphere" for any ceiling below .6, which mislabels bands. A `.56` Microrocket Battery reaches the thermosphere. Fix the thresholds.
- [ ] **Hijacker standoff coupling (lines 7087-7091, 10922).** The enemy hijacker stands off at 560, which is tuned to sit above the Hornet's 540. Any Hornet range change breaks that. Check it before any range change.
- [ ] **The fleet's anti-orbital response (lines 7238, 7254, 6990, 7267).** The fleet reads player rail and rod damage as `spaceReach`, holds space bosses back and lands more ground forces. This is the only real enemy answer to orbital reach, and the Keeper never named it. Any Space Age buff to orbital reach should go through it.

## Paper corrections (no game change)

The Adversary corrected two of the Keeper's line citations. The `applyEraUpgrades` call is at line 5342, not 5343 (line 5343 is the plasma toast). The `hivemind` CUT comment is at line 4152, not 4165 (line 4165 is `};`).
