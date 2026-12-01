# Quartermaster: the end of the army cap

I keep the ledgers, so I read the cap as a ledger. It is not a headcount. It is a weight budget that grows with banked manpower and housing, and in code it has done three jobs at once: it stopped the 9,000-drone slideshow, it throttled spending, and it kept the entity count playable. Abolishing it means each job needs a new owner. I propose to give them to three things the game already half-owns: a standing upkeep, a training throughput, and an entity-merge rule.

## What the cap really is (audited, `title.html`)

- `armyCap()` (4589) is `round((12 + floor(G.mp/25) + capb + Housing cap) × 6)`. `ARMY_WEIGHT_MULT = 6` (4572). Weight comes from `deriveWeight` (4579): line unit 1, 180+ HP 1.5, 300+ HP 2, drone body 0.35, capital hull 4 to 6.
- **The cap reads the manpower bank, not a counter.** Spending MP on a unit shrinks the cap by about 0.24 weight per MP, and the 48-MP rifle squad costs `28×1.7` MP (5422). Today you hoard manpower to afford headroom. Abolition removes a perverse incentive (found by code reading; not play-tested).
- Allies sit off the cap (`combatWeight`, 5361), garrisons are a separate budget (`garrisonCap`, 4590), and queued units reserve weight (`queuedWeight`, 5413).
- **The cap's performance job is real.** The v3.98 note (ROADMAP 439) records that uncapped drones reached ~9,000 and ~3 fps. Today only `cdrone` is a swarm (`swarm: true, nMax: 48`, 4747): 48 bodies are one `G.units` entry weighing 5.6 (`unitWeight`, 4588). The 4572 tuning comment puts the drone wall at 1,500 to 2,500 bodies. Everything else is one entity per order, so the cap bounds entities at roughly the cap value, in the hundreds to low thousands.

## The design: three owners for the cap's three jobs

### 1. The Standing Ledger (upkeep owns "how many can I afford")

**Player sees and does:** the ARMY cell stops reading `weight/cap` (14079) and reads `STANDING 412 w · −21 IC/s`.

**Numbers:** every fielded unit pays `0.05 IC/s × weight × rank rate` (Green 1.0, Regular 1.2, Veteran 1.5, Elite 1.9; rank is the Drill Hall's field). Garrisons keep their 0.12 per weight (4593). Logistics Hubs already cut total upkeep up to 60% (`upkeepCut`, 8422). A 1,000-weight army costs about 50 to 60 IC/s. These are placeholders: I could not find a late-game income figure to tune against.

**Enemy's answer:** none new. The Fear sampler already reads army value, `fearArmyValue` (7682), so a bigger army draws a bigger answer. Raids on power plants now bite twice: less income, and the upkeep bill is the same.

**Hooks:** delete the cap check in `queueUnit` (5414) and the autospawn check (8534). Extend the upkeep loop (8413), which already sums `d.upkeep` and garrison weight.

**Perf:** one multiply per unit in a loop that already runs. **Size: S.**

**The brake is the floor, not the bank.** Net income clamps at `IC_FLOOR = 8` (8342, 8423). Upkeep never drains banked IC and never disbands anyone. A player who overbuilds sits at +8/s and cannot buy more, which is "limited only by your money". `G.icFloored` (8423) already exists, so the HUD can say `FLOORED −34`.

### 2. Throughput (the training machine owns "how fast")

**Player sees and does:** a unit takes the same click as today, but it is paid for in seats. Production is already sequential: each building ticks only `queue[0]` (8590), at `build × 1.2` seconds (`queueUnit`, 5428). Throughput is already buildings times seats. The Drill Hall's Academy adds seats and the recruit pipeline; I only require that a seat finishes a unit with `u.rank` and `u.crew` set.

**Numbers:** MP is the recruit pool, capped at 900 (hard-coded at 8428 and 8588; `TUNE.MP_CAP` 14567 is a second copy). Make the cap one constant so the Desperation "doubles it" offer has a single hook.

**Enemy's answer:** the existing one. The fleet's skyfall (6827) lands whether or not you have trained, so a slow pipeline loses ground. **Size: S** (mine), M for the Drill Hall.

### 3. Host Merge and SIM LOAD (the entity rule owns "will it run")

**Player sees and does:** nothing. Infantry, tanks, androids and clones merge into hosts of many bodies, exactly as drone swarms do now. A "SIM LOAD" chip appears only when frame time is stressed.

**Numbers:**
- Extend `SQUAD_LOADOUT` (4746) to the mass classes: `swarm: true`, `nMax` 24 for ground line, 48 for clone and drone.
- Merge-on-delivery already exists (4886 to 4895). `swarmSlotOffset` already has an air/ground parameter (the `.3` ground squash).
- Per-body HP stays fixed, so a 24-body host is truly 24 bodies of HP and fire (4863 comment). Upkeep follows bodies automatically (`unitWeight`).
- SIM LOAD: the temporal LOD constant `LOD_N = 6` (10111) becomes dynamic. When the rolling `PERF.units` average (8344) passes 60% of the frame budget, cold entities rescan every 12, then 24 frames. This is the designer's own "SIM LOAD" lever (ROADMAP 422).

**Enemy's answer:** the hijacker already exists. It targets robotic mass: `robotic` weighs live bodies (7409 to 7412), `hijackMul` doubles the odds (7144), and `updSwarmSupport` kills 15% of a jammed swarm's bodies (11430) and flips them to enemy drones (11434). Hosts of androids and clones inherit exactly that vulnerability.

**Perf:** entity count falls roughly 8 to 24 times on merged classes. Per-body cost does not fall. **Size: L** (ground hosts need their own AI pass: entrench, fort bonus and the multi-target acquisition at 10702 were written for air swarms; staging at 10420 shows the kind of regression a merge can hide).

## Where the other systems fit

- **Ally hires:** unchanged. Off the ledger (5361), 70% quality (`applyAllyQuality`, 9517), and the permanent influence-cap shave (`INF_CAP`, 9451) is the price. Allies arrive trained to Regular and pay no upkeep, because they already paid in influence.
- **Garrisons:** keep their wall (`garrisonCap`, 4590; 2 Stockpiles per city, 4341). Garrison units are free to create (no IC, no MP), so only they still need a hard wall; paid units are limited by upkeep. They stay Green.
- **Manpower governor (v4.19):** it is not in `title.html` yet (grep finds no AUTO MANPOWER), so I rely on ROADMAP 492 and 539. With no cap it would build until income hits the floor. Give it one reserve setting: stand down when net IC income falls under a chosen floor. Its job becomes "keep recruits flowing into seats instead of idling at 900".
- **Desperation Levy:** also not in this tree. The natural reading, from the brief, is that it cuts manpower per unit, which maps to `mpEach` (5422) and `mpAll`. In the new system it trades proficiency for volume: Levy units arrive Green and skip training time. I could not verify the shipped lever's code.

## The prize pipeline: three papers, one conversion

The three "steal their ships" papers are one mechanism with three feeders. Build one pipeline and let the feeders differ only in gate and speed.

**Pipeline:** `convertKill(e, feeder)` runs at the head of `destroyEnemy` (9097). It maps `e.kind` to a friendly template (enemy hulls are ad hoc `spawnEnemy` kinds with no `UNIT_DEFS` entry, 7212, so a `PRIZE_DEFS` table is required), spawns the unit, tags `u.prize = true` and `u.crew = 'prize'`, and applies a quality cut copied from `applyAllyQuality` (9517). The flip is already proven in the other direction: ECM turns your bodies into `hijacked` enemy drones (11434).

**Feeders:**
- **Reclamation Yard.** Extend the existing Salvage Yard (4045; 700 px geometry and a refund at `salvageRefund`, 9092), not a new dock. A kill inside the radius rolls a conversion into a delayed spawn at the wreck point. No dragging hulk entity is needed: today wrecks are cosmetic particles (8849), which makes the analyst's L into an M. Quality 40% HP, 60% damage, 1 conversion per 4 s per yard. Crew: none, machine hulks run on code (this is where the drone-wing's ECM question applies).
- **Prize Crews.** A hull at 15% HP or below in space or low air flips instead of dying, paid in MP from the Marine Pool. 1 pod per 600 HP, quality 70%. It is the only feeder that can take a large hull, and this is where training matters: a boarded hull needs a crew of rank Green at minimum.
- **Swarm Dominion.** A timed claim, 40 s on light hulls under 120 HP, off the ledger. It is a timer, not a conversion, so it only shares the `u.prize` flag. The paper's `latchTick` model (9879) fits.

**Ledger rule:** prizes cost nothing to make and full upkeep to keep. Free to build, not free to keep. Prize weight comes from the mapped template, but hulls above 3,000 maximum HP are floored at weight 6 so a captured Flagship is not cheap.

**Enemy's answer:** one Fear axis, `salvage`, registered once (`registerInvestment`, 7679; the Alarm Panel already lists investments). Three tiers: Scuttle Charge (converted yield halves), Hulk Eaters (hunt yards), Mute Hulks (cancel Dominion fields). The fleet-analyst's own answer, Scuttling Doctrine (80 damage in 250 px), also kills prizes, so a prize army can be bled by its own source. `fearArmyValue` counts `d.ic` of any unit (7682), so prizes feed Fear automatically with no extra wiring.

**Perf:** one conversion per kill, no scans. **Size: M for one feeder, M more for the second.**

## The three hardest problems

**1. Performance without the cap, and I cannot measure it.** The repo's own benches are the only evidence: a 5,020-unit run at 301 ms/tick (ROADMAP 417), later reviews at about 3 µs per unit, linear from 100 to 3,200 (ROADMAP 846), and the ~28 µs per entity figure at 10094. I did not run the game. I cannot tell you the body count at which a real browser stops at 60 fps. The solution is structural, not a number: merge entities (Host Merge), degrade cold fidelity before the player sees it (SIM LOAD), and gate shipping on `bench5k` (ROADMAP 416) at 5,000 live bodies. Until that bench passes, I would keep the old cap on a switch.

**2. The floor hides the brake.** At `IC_FLOOR` the player stops spending but nothing visibly breaks, so upkeep can feel like a nothing. The fix is honest display: show the raw net (`G.icRRaw`, 8423) and the upkeep line in the top bar, and let research effects ("Logistics") reduce upkeep, not raise a cap. The governor needs its reserve setting for the same reason.

**3. The prize snowball.** "Every kill is a purchase" grows without bound. Three brakes already named: yields are tied to yard or Marine Pool seats, quality is cut, and every prize pays upkeep. The fourth is the enemy's: `fearArmyValue` rises with every hull you flip, so the fleet's next investment is aimed at the stolen force.

## Hot take

The army cap was never the game's brake; the manpower bank and the 9,000-drone wall were, and the weights only hid that. Replace it with upkeep and merged hosts and the player will build far more than today, which is the point, but ship the ground merge behind a benchmark before the cap goes. Pour the prize pipeline through one door (`destroyEnemy`) and one enemy answer, or the fleet will end up with three answers to one idea.
