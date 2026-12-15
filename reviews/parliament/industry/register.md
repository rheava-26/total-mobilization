# Industrialization Parliament: the register

The President ticks the lines to approve them. Nothing is built until a line is ticked. Each line is one buildable decision. "Call" is the Clerk's recommendation after weighing the Keeper against the Adversary. Where a call departs from a steer, the line says so.

---

## 1. Retooling

Steer: adopt the President's idea with the Adversary's economics.

- [ ] **A Retool button sits in the HUD from second zero and pulses until pressed.** Its label shows living districts, the IC/s it adds and the influence it costs. One press queues every living district, cheapest first, and pays as influence arrives.
  Size: M.
  Call: Adopt. One button with a number on its face is the first-minute lesson, and it follows the One-Button Law.

- [ ] **Tier I costs 18 IC and 2 influence per district and returns 0.4 IC/s.** A Power Plant returns about 0.058 IC/s per IC. Tier I returns about 0.022, so plants are always the better next buy.
  Size: S.
  Call: Adopt as amended. The Keeper's 1.2 IC/s beat a Power Plant and made plants pointless.

- [ ] **Tier II costs 40 IC and 9 influence per district and returns 3.0 IC/s. It needs any standing Power Plant, with no radius.** The button says "Build a Power Plant to retool beyond Tier I."
  Size: S.
  Call: Adopt as amended. One yes-or-no replaces the 350 px rule and the six-district feed. Counting the Tier I cost, Tier II still returns less per IC than a plant.

- [ ] **Tier III costs 120 IC and 24 influence per district and returns 6.5 IC/s.** Yields pass through the Industrial Capacity multiplier, so Fusion and Space Age scale them.
  Size: S.
  Call: Adopt. Cumulative cost per IC stays below a plant, and the research multipliers keep it worth pressing late.

- [ ] **A standing mandate picks what districts make: Workshops (IC), Offices (influence), Billets (manpower and cap). Auto is the default and fills the lowest of the three from the pace chip.** Offices yield 0.05 influence/s per district.
  Size: S.
  Call: Adopt as amended. At 0.10 influence/s, 34 districts nearly triple the research currency from one press, so Offices are halved.

- [ ] **A retool survives district loss.** The Reconstruction Depot rebuilds the district at its prior tier and charges only the original IC.
  Size: M.
  Call: Adopt. The enemy's price is the lost income window, and the player is never made to re-buy a lesson.

- [ ] **Industrial Interdiction uses the aurabomb pattern.** After the opening, the fleet announces a four-minute shell preference for retooled districts on the Fear panel. It never fires in the opening bombardment.
  Size: M.
  Call: Adopt as amended. The Keeper's registry hook only grants hulls and doctrines, so the shell picker needs new code. Without the delay it would wipe the first playtester's first investment twice.

- [ ] **An auto-retool toggle, remembered per profile, presses the button at prep start.**
  Size: S.
  Call: Adopt. At second zero influence momentum is still 1.0, so the veteran loses nothing.

- [ ] **The card states payback, and the thin-economy readiness line adds "Retool before T-30."**
  Size: S.
  Call: Adopt. A number the player can check is the whole teaching job. The Adversary's test needs one change: Tier I alone lifts income by about 14 IC/s, and the 40 IC/s target is met only after Tier II.

- [ ] **Retool state is saved with the match and with rewind snapshots.**
  Size: S.
  Call: Adopt. The Keeper's M-to-L sizing left this out, and a rewind that drops retools would teach the wrong lesson.

---

## 2. Compounding

Steer: adopt the payback line with the manpower-shortfall line, the plant-equivalent line on research cards and a glow for the first 8 economy buildings only. Hold the Grid. Build-a-row is its own M item on its own key.

- [ ] **Economy cards show "+7 IC/s, pays back in 17 s".** The figure uses live multipliers, so it tightens as research lands.
  Size: S.
  Call: Adopt. It is the cheapest truthful fix in the Parliament, and the veteran will not notice it.

- [ ] **When manpower is the limit, an amber line reads "Short 14 MP: 4 s".** The Power Plant text names its 55 manpower.
  Size: S.
  Call: Adopt. It explains the silent second gate in the same way "cannot build here" needs explaining.

- [ ] **Research cards that raise income show "= 1.7 Power Plants right now", and the line comes first on the card.**
  Size: S.
  Call: Adopt. It meets the research-first habit at the moment of choice, and forbids nothing.

- [ ] **The best-payback card pulses gold until 8 economy buildings stand, and never for a veteran.** The count includes Ocean Thermal, Combine, Turbine and Dam buildings.
  Size: S.
  Call: Adopt as amended. The Keeper's count missed four ECON types and the glow ran to 12 buildings.

- [ ] **One +N/s flash on the income cell when a building finishes, and one toast at the first income doubling.** No sparkline, no floating text, no repeat toasts.
  Size: S.
  Call: Adopt as amended. Four new surfaces on a crowded HUD is noise.

- [ ] **A readiness line fires when the Economy tab is unopened by 60 percent of prep: "You have 9,000 IC unspent. Plants return 7/s each."** It shares one toast slot with the first-ten "unspent IC" line.
  Size: S.
  Call: Adopt as amended. This is the sentence the first playtester most needed. Build it once, not twice.

- [ ] **Industrial Grid: each IC-producing building adds a percentage to every Power Plant.**
  Size: M.
  Call: Hold. No enemy answer is written, and the bonus favours the 250-building veteran over the first playtester. If it returns, count plants only and add it to the Uranium bonus.

- [ ] **Build-a-row on its own key, not Shift.** Drag along flat ground to lay a row of Power Plants. It stops at the first unaffordable slot and checks placement per slot.
  Size: M.
  Call: Adopt as its own item. It is the one line here that changes the President's 250-330 building matches. The Keeper's spec lacks slot spacing, terrain rules and a key, which this item must supply.

---

## 3. Staircase

Steer: adopt the stage label on the pace chip with no hiding. Pulse and dim, a first-run-only preset. Hiding stays in Streamlined.

- [ ] **A stage number from 1 to 5 is derived each second, moves forward only and lives with the match so rewind restores it.** Stages: power, manpower, influence, shield, print.
  Size: S.
  Call: Adopt. Every check reads a value the frame already computes.

- [ ] **The pace chip shows the stage and its number: "1 Power 21 / 60 IC/s".** A tooltip names the next stage.
  Size: S.
  Call: Adopt. The Keeper's one thing to ship, and the Adversary agrees.

- [ ] **Stage thresholds are fractions of the pace curve at the current time, not of the end target.** The chip shows the lowest unfinished stage. The 40 percent overlap rule is dropped.
  Size: S.
  Call: Adopt as amended. The Keeper's gates sat at two to five times the first playtester's best income, which strands them on step one.

- [ ] **The active stage's HUD cell pulses and later cells dim with the existing locked look, and every cell stays visible and clickable.**
  Size: S.
  Call: Adopt as amended. No cell is hidden, and the defence tab is not delayed.

- [ ] **A stage change is a 3-second toast and a chip flash, with no pause.**
  Size: S.
  Call: Adopt. It answers the popup complaint directly.

- [ ] **Stage 4 reads the existing bombardment-defence test and adds a per-city count for chip text only.**
  Size: S.
  Call: Adopt as amended. A per-city coverage scan is new code, so it feeds the text and gates nothing.

- [ ] **A first-run preset turns the stage chip on when no guidance setting is stored. Players with a stored setting are untouched.** The match counter is only a toast today, so this adds a real first-run flag.
  Size: S.
  Call: Adopt as amended. It must share the single first-run default with the first-ten Guided line below.

- [ ] **Dim and pulse classes are re-derived after a rewind. The after-action report names the stage reached and the time.**
  Size: S.
  Call: Adopt. The hiding classes are not part of the match state, so rewind would otherwise leave them stale.

- [ ] **Hide currency cells and tabs until their stage.**
  Size: M.
  Call: Cut. The first playtester would reach stage two holding 900 unspent manpower they never saw. Streamlined already hides unbuilt categories for anyone who wants it.

---

## 4. Treasury

Steer: adopt the Overflow Law, the Mandate with additive stacking, Drill with a named answer and a real hook, a default-on governor, a one-click Build a Factory, cut Capital Works, and reuse the AUTO MANPOWER mix list.

- [ ] **Overflow Law: only the clamped remainder of a currency is converted, and the bank is never touched.** A small meter on each currency cell appears once, at the first overflow.
  Size: M.
  Call: Adopt. It is the rule that keeps every sink from feeling like a tax.

- [ ] **The manpower governor is on for new saves once a ground factory stands, and its threshold is 850.** Saved settings are not overwritten.
  Size: S.
  Call: Adopt as amended. A visible gap below the cap keeps the overflow meter meaningful.

- [ ] **When manpower first hits the cap with no ground factory, one "Build a Factory" button places one at the nearest valid spot.**
  Size: S.
  Call: Adopt. A tooltip is a warning. A button is a fix.

- [ ] **Drill: manpower above the cap becomes Drill. Every 300 Drill adds one rank, and each rank gives ground units +4% damage and hit points.** It runs only when the governor has no room to queue.
  Size: M.
  Call: Adopt as amended. The hook is where unit damage and hit points are derived, not the building modifier accessor.

- [ ] **The Drill card names the answer: "Fleet ground waves scale with your Drill rank."** The rank feeds the ground spawn weight.
  Size: S.
  Call: Adopt. The answer is a scarier enemy, never a rank cap. Air and space armies gain nothing from Drill.

- [ ] **Mandate: each time influence would overflow at the cap, 100 fires a Decree for 60 s of +20% IC income and build speed.** Decree spends skip the momentum snap. Types: Industry, Levy, Doctrine.
  Size: M.
  Call: Adopt. It fires only when income is being clamped away, so saving keeps its 3x ramp.

- [ ] **Decrees of one type add strength, and the card shows the live total: "Industry +60%, 3 Decrees".**
  Size: S.
  Call: Adopt as amended. Additive stacking is bounded by timers, and the card makes it readable. The Adversary's call for a named enemy answer is on the Speaker's list.

- [ ] **Capital Works is dropped.** The project card gets a "Stage paid: x of y IC" line.
  Size: S.
  Call: Cut Capital Works. Stage payments already draw at full rate every tick, so it changes nothing. Adopt the card line.

- [ ] **One mix list serves every governor spend. There is no second IC standing order.**
  Size: S.
  Call: Adopt as amended. A veteran with 300 buildings already has the list set.

- [ ] **A headless check proves banked influence and momentum are identical up to the cap with the Mandate on and off.**
  Size: S.
  Call: Adopt. It proves the "I lost nothing" claim before the President has to take it on trust.

---

## 5. First-ten

Steer: single-source rule strings with a lint, lessons pause only in prep, the unspent IC toast, five-card How to Play ending in a Recruit match, T-20 s check outside Guided that pauses only on a high-severity gap, keep the heavy preset and babyFleet, and a separate `placeWhy()`.

- [ ] **One loss-rule string and one stability-rule string feed every screen that states them.** A headless lint fails the build on retired phrases such as "hit 0 stability" and on any currency name used in a lesson before the player has been shown it.
  Size: S.
  Call: Adopt. It is the only thing that stops the next contradiction.

- [ ] **Lessons and advisor tips pause the game only during prep. Once the invasion timer starts, or below T-30 s, they dock without pausing.** A card clears on click or Esc and is kept in a Lessons strip in the manual.
  Size: S.
  Call: Adopt as amended. A pause is free before the drop and costly after it.

- [ ] **When banked IC is above twice the cheapest buildable item for 20 s in prep, one non-pausing toast reads "You have 9,000 IC unspent. Power Plants and Factories turn it into income and units."**
  Size: S.
  Call: Adopt. It is the missing sentence, and it shares its slot with the compounding unspent line.

- [ ] **How to Play is five cards: build Power Plants, open Produce, queue units, watch the countdown, hold the cities.** The last card starts a Recruit match. The Field Manual moves to a Reference button.
  Size: S.
  Call: Adopt. Quick Start is built from the same five strings so they cannot drift.

- [ ] **The T-20 s check runs in every mode except Off and is built from the same reasons as the readiness pill.** It pauses only for a high-severity gap and is a toast otherwise. Each gap carries a "why it matters" half-line, including "Orbital units launch from a Space Center, in Produce."
  Size: M.
  Call: Adopt as amended. A pause at T-20 s would interrupt the veteran's final spend, so it must be earned.

- [ ] **The first match tells the player they can rewind, and the defeat screen shows one line from the check above the Rewind button.** The snapshot target is 135 s back, not 300 s.
  Size: M.
  Call: Adopt as amended. The Keeper's figure was wrong, and a rewind that teaches is cheap.

- [ ] **The "Watch a video" stub is removed and the heavy preset keeps babyFleet.** Modes become Guided, Streamlined, Oversight, Heavy and Off.
  Size: S.
  Call: Adopt as amended. Heavy is the only difficulty softener among the modes.

- [ ] **A separate `placeWhy(key, wx, ug)` returns the reason a spot fails. Placement stays a true-or-false check, and the "cannot build here" toast shows the reason.**
  Size: M.
  Call: Adopt as amended. A string-returning placement check invites a reason being read as success.

- [ ] **Unlock hints name the building that makes each new unit and whether it stands.**
  Size: S.
  Call: Adopt as amended. Audit the current build first and build only what is missing.

- [ ] **A first run with no stored preference starts in Guided with the prompt as an opt-out.** Anyone with a stored preference or a finished match keeps their setting. Name the storage key before building.
  Size: S.
  Call: Adopt as amended. It must be the same flag the staircase preset uses. Pause-menu hold-to-open on Esc is Hold, since the first-press fix is shipped.

---

## 6. Deep

Steer: keep a real aquatic branch with a cheap early first node. Discovery card, Pressure Foundry first, one-hull Deep Fleet, ping to x0.6, rungs by income share, Drowning currents on the existing offer with Turbines x2.

- [ ] **A new aquatic branch opens right after the Information Age. Its first node, Pressure Hulls, costs about 60 influence and unlocks the Pressure Foundry.**
  Size: M.
  Call: Adopt. The President asked for the branch directly. The Adversary is right that a costly node is never reached, so the first one is cheap and early.

- [ ] **Pressure Foundry: a seabed building, 200 IC, +8 IC/s, makes Heavy Alloy at the surface rate.** It keeps the existing seabed damage multiplier of x0.4.
  Size: S.
  Call: Adopt as amended. A new x0.25 constant needs a research read the existing code does not have.

- [ ] **At the bombardment readiness check, a discovery card reads "Sea floor survives the bombardment" with one button that places a Foundry on the nearest deep water.**
  Size: M.
  Call: Adopt. Seabed buildings already survive and the first playtester never built one. The cause is discovery.

- [ ] **With no deep water, the card says so once and offers the terrain Sink tool.** The branch stays visible and greyed.
  Size: S.
  Call: Adopt. The Keeper's Moon Pool trench claim has no hook in the code and is dropped.

- [ ] **The card and readiness line say plainly that cities still need defence.** The pace chip counts the Foundry's income.
  Size: S.
  Call: Adopt. A sheltered Foundry does not keep a city alive, and the loss condition is cities.

- [ ] **Sea-Floor Works (about 160) unlocks the Habitat Ring (+4 MP/s, +6 cap), the Subsea Yard and the Moon Pool.**
  Size: M.
  Call: Adopt as amended. The half-footprint idea is a building-definition change, so the build decides it.

- [ ] **The Deep Fleet starts with one hull: a Hunter-Killer from the Subsea Yard.** It stays submerged and surfaces for 1.8 s when it fires. Surface hulls keep every stat.
  Size: M.
  Call: Adopt. One hull proves the idea before three new enemy kinds are written.

- [ ] **The fleet's sea rungs scale by the player's share of income. At the first rung a Sounding Hull pings the sea floor within 700 px, and sheltered buildings take x0.6 for 20 s.** The Fear panel names the range and the answer. The Keeper's Sounding Frigate is renamed because a frigate enemy exists.
  Size: M.
  Call: Adopt as amended. A ping to x1.0 would void the shelter the player bought. Raw counts fire in the veteran's first minute.

- [ ] **The Depth-Charge Sloop is a sea arrival of the same kind as the Trench Lander.** It carries sonar and attacks only submerged hulls and Hunters.
  Size: M.
  Call: Adopt as amended. A sea hull cannot drop from the stratosphere. Hold the Trench Driller until the Sloop proves out.

- [ ] **Tideway (SCI-FI, about 260) ties into the existing Drowning offer. Flooded land joins the sea, ships move x2.5 there, and Current Turbines yield x2.** Landing Barges follow once the amphibious rule for player units is checked. The check also covers rewind and the cached water bounds.
  Size: L.
  Call: Adopt as amended. Turbines at x3 would beat every Power Plant 5 to 1 on cost. This sits in the late game, since the offer needs six warheads.

---

## 7. Orbit-projects

Steer: Layer A first. Payoffs scale as a percentage of IC. Skyhook needs 2 Space Stations. Hidden-project deeds must be reachable. Satellites are in progress. Stations and the extended exosphere are Hold.

- [ ] **A research-gated project shows as a locked card with its name, a teaser and one gate line, such as "Needs Deflector Shields".** A new `projFog` state, `named`, covers it. Only projects sealed by a deed stay anonymous.
  Size: S.
  Call: Adopt. This is the President's "names in the research tab" and the part that reaches the first playtester.

- [ ] **Every project card has a "Pays" line built from its existing effect, for example "Pays: +3 stability cap".**
  Size: S.
  Call: Adopt. It costs almost nothing, and the veteran sees it too.

- [ ] **Research nodes that lead to a project carry a "toward Aegis of Earth" tag and list the project in the detail pane.**
  Size: S.
  Call: Adopt. Choosing a node then reads as choosing a destination.

- [ ] **The six existing projects pay per section laid, scaled as a percentage of IC.** The Hoover Spillway's 6 IC per Dam Section is the pattern.
  Size: M.
  Call: Adopt as amended. A flat +200 IC/s is a rounding error at 1,000 IC/s and out of reach at 25.

- [ ] **The Skyhook is a known project. It needs Space Age and 2 Space Stations, then an anchor chain, and pays orbital lift and a station flag.**
  Size: M.
  Call: Adopt as amended. The Keeper's four stations put it out of every early player's reach.

- [ ] **The Solar Array (real science: space-based solar power) follows a Skyhook stage. Each section pays a percentage of IC.**
  Size: M.
  Call: Adopt as amended. It is a good late sink for mid-game IC once the payoff scales with income.

- [ ] **Hidden projects unlock by deeds a player can reach.** The Hollow Sky opens at 25 buildings in place of a flawless bombardment. The Kinetic Curtain opens at 20 Tungsten Rod platforms. The Lunar Foundry (SCI-FI, labelled) opens at 3 Space Stations. Each reveal fires a milestone toast.
  Size: M.
  Call: Adopt as amended. All seven cities fell in all three matches, so the Keeper's deed could never fire.

- [ ] **The Listening Net project is dropped.** The T-20 s check stays free and unlocked.
  Size: S.
  Call: Cut. The check is the best-liked idea in the report, and the player who needs it has no twelve Radars.

- [ ] **Satellites move to the exosphere with weapon range raised, so ground-side reach is unchanged.**
  Size: S.
  Call: In progress. This is handled in the v4.20.5 build. The President's correction stands. One check for the build: the exosphere is above `SPACE_Y` (22 percent of world height), so the Keeper's 30 percent value would still be thermosphere.

- [ ] **Orbital combat stations and the extended exosphere.**
  Size: L.
  Call: Hold. Later. Reuse the siege station as the enemy's answer. The sky extension is a sweep for code that assumes the top of the world is zero, and it has no use until stations exist.
