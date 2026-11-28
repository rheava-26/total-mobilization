# The Second Docket: the Signing Sheet

*From the Speaker to the President, at the close of the Second Session. The House filed 232 live bills. This sheet merges them into 24 packages, sorted by the system each one changes. Every package lists what it does in plain words, its votes in Round Five (37 seats, 370 votes), the Inspector's sharpest point, and my call. Units that already exist in the game are marked (live); units that do not yet exist are marked (new).*

**How to read my calls.**
- **SIGN**: build it.
- **SIGN, AMENDED**: build it with the change I name.
- **HOLD**: a good idea that is not ready, or that belongs to a bigger design still being drawn.
- **VETO**: do not build.

**Charges I struck.** The Inspectors filed some charges against things you told me are intended:
- Aura stacking (radars, ammunition depots) is limited only by your money.
- The ally hire's permanent influence-cap shave is the intended late-game sink.
- Upkeep lowers income and never drains the bank.

So I struck every clause that bills an upkeep against the banked IC: the Standing Plan's tax, the Trunk, the Orbital Ring and the Bourse's "Run". I also struck every diminishing-returns clause on stacked buildings: the Mantle Tap's −2% per neighbour, the Deep Harvest's −4% per extra source, and the Sky Dock floor of 0.6. Ten refineries are ten refineries.

**The overall picture.** The House agreed on three things:
1. Heat and a damage matrix that makes you mix your army.
2. A fleet that reads what you built and answers it.
3. A stockpile economy for strikes.

Everything else is a menu.

---

## Wave one: what I recommend signing now

### 1. The National Arsenal: warheads, launchers and rounds (MISSILES-5, DOCKET-14, DOCKET-7, INDUSTRY-1R, NAVAL-1, MISCH-1)
**What it does.**
- Every strike spends a round from a national stockpile.
  - Munition Factories (live) make conventional rounds.
  - Uranium Enrichment (live) makes nuclear warheads.
- Nukes cost warheads, not stability.
- A silo on AUTO fires every time it is loaded and ready, at the biggest cluster or the strongest target.
- Two mobile launchers become real units:
  - the Mobile Launcher (new, built at the Factory);
  - the Ballistic Submarine (new, built at the Shipyard). It hides from enemy air and fires on its own.
- Every gun can also draw from a shared stock of rounds. A supplied gun hits 35% harder and fires 15% faster. An empty stock leaves it at full baseline stats.

**Enemy answer.** Above 20 strikes a minute, the fleet fields Interceptor Frigates (new) that shoot down about two missiles a second each. The answer scales with how much you launch, not with how many silos you own.

**Votes.** 44 (17 seats) for the stockpile, the top of the ballot. Plus 19 for the Locker and 9 for National Stock.

**Inspector.** Clean on the stockpile. Fix the airburst rule so single-target guns never get it.

**Open choice.** When does a submarine reveal itself?
- Missiles' text: for 10 s after every salvo.
- Naval's text: for 3 s after firing, or whenever enemy air is within 300 px.

I prefer Naval's. It gives the fleet a real anti-submarine hunt that grows with your sub count.

**My call: SIGN.** The strike half is **already being built in v4.12** because you asked for it directly. Signing confirms it, and adds the gun-rounds half and the Interceptor Frigates. One stockpile, one HUD counter, no per-shot choices.

### 2. The Thermal Field and the Matrix (DOCKET-1, ENERGY-5, ENERGY-9, KINETIC-5, PHYSICS-6)
**What it does.**
- Every enemy carries a heat value.
  - Lasers, plasma and fire raise it.
  - Space and cold air bleed it off.
- Kinetic hits on a hot target multiply by the target's size class:
  - small ×1.5;
  - medium ×2;
  - heavy ×2.5;
  - capital ×3.
- A kinetic hit on a very hot hull sprays 25% of its damage into nearby enemies.
- All damage, including splash, runs through one function, so every rule applies everywhere.

**Votes.** 41 (18 seats), second on the ballot.

**Inspector.** One multiplier, not three. Today splash writes damage directly and skips every rule.

**Amendment, mine.** Adopt the Speaker's shield physics, which no council took up. This is the matrix you described:

| | Magnetic shield | Heavy armour | Soft swarm |
|---|---|---|---|
| Kinetic (guns, rails, rods) | ×1.5, too heavy to turn | ×0.5 cold, up to ×3 hot | ×1 |
| Laser | ×1.5, light passes the field | ×0.6, reflected | ×1.5 |
| Plasma | ×0.35, stopped cold | ×1.8, melts it | ×1 |
| Missiles and bombs | ×0.5, detonate early | ×1 | ×1.5 |

**Ground rules.**
- Every weapon still damages every target, and nothing goes below ×0.35. A wrong army is slow, never useless.
- This is the "be bold" rule. The ×3 bonus applies only to the right weapon against the right hull, which makes it specialisation rather than power creep.

**My call: SIGN, AMENDED (matrix as above).** This is the single most important system on the docket. It is the reason to build a second weapon family.

### 3. The Walls: enemy heavies that force the mix (AUTOFLEET-7, plus one new hull)
**What it does.** Four new enemy heavies arrive one at a time from the middle of the invasion. Each resists one weapon family:
- **Basalt** (new): a ground siege crawler. It shrugs off guns and shells until it is heated.
- **Prism** (new): a mirror-hulled sky frigate that reflects lasers.
- **Bastion** (new): a point-defence hulk that shoots down 6 missiles every 4 s.
- **Thornback** (new): a flak carpet that triples damage to your aircraft within 500 px.

**Amendment, mine.** Add a fifth hull, the **Aurora** (new): a magnetic-shield sky ship that stops plasma and makes missiles detonate early, but dies to lasers and rails. This is your "ship that flies through the air and doesn't get killed immediately by missiles". Also take plasma off Prism's list, because a mirror reflects light but plasma melts it.

**Votes.** 13. **Inspector.** Ship it after the Thermal Field. Stamp each shot's family once when it is fired.

**My call: SIGN, AMENDED (five hulls).** The Matrix needs enemies to read it. These are those enemies, and the scan picks them to meet whatever you spammed.

### 4. High Explosive (ARTILLERY-1, ARTILLERY-2)
**What it does.**
- Shells and rockets splash 60% of their damage. Thunder (live SPG) splashes 36 px and Tempest (live MLRS) 20 px. Today shells have no blast radius at all.
- **Registered Targets:** batteries also fire at a landing craft's predicted impact point while it descends, for half damage.

**Votes.** 13. **Inspector.** Clean.

**My call: SIGN.** It is small, it fixes a real gap, and it gives artillery a job on the Line: the thing that kills crowds.

### 5. The Alarm Panel: Fear on screen (AUTOFLEET-6, PACING-6, NEW-PLAYER-3, NEW-PLAYER-7, GAME-FEEL-6)
**What it does.**
- A Fear needle runs from 0 to 4 on the HUD, with three bars showing what feeds it.
- One live sentence explains it, generated from the real formula: "The fleet grows as your industry grows. It will commit X more hulls."
- A short cue plays when Fear crosses a band.

**Votes.** 10. **Inspector.** Clamp every term at zero, smooth over 60 s, and stop at 4.

**Amendment, mine.** Show what the fleet *bought* with your fear, not just the number. You asked for fear to make the fleet invest: a siege station, smoke, the walls in package 3. The panel lists each investment as it arrives.

**My call: SIGN, AMENDED.** You asked for this by name.

### 6. The Fleet Reads You (DOCKET-3, AIR-7, NAVAL-8, COMMAND-8)
**What it does.** The fleet scans for your air power, your sky navy, your command structure and your psionics. Today it never scans air or sky ships, which is why five air-heavy wins went unanswered. Then it answers:
- **Flak Belt** (new): six airburst pods dropped on your densest air column.
- **Cataphract** (new): an anti-ship frigate that hunts in packs of 2 to 4 when your sky navy is large.
- **Aura bombing:** the fleet's bombers prioritise dense radar and ammunition-depot rings, scaling smoothly.

**Votes.** 14. **Inspector.** Make the wings scale with volume and the thresholds continuous.

**My call: SIGN.** This is the "scarier enemy" engine the tenet asks for. Aura bombing does not cap your stacking. It means the fleet notices it, which is exactly what it should do.

### 7. The Drop Forecast (ARC-4, LAB-3, UNDERSEA-4, Crossbench)
**What it does.**
- The landing zone is fixed about ten seconds ahead, and an impact ellipse is drawn on the ground.
- Anti-air in reach gets +15% range against craft in re-entry.
- Each Hydrophone array (new seabed building) adds 6 s of warning.

**Votes.** 6. **Inspector.** Clean. It needs one new rail hook.

**My call: SIGN.** You said seeing where they land is good. It also gives the Registered Targets in package 4 a target.

### 8. The Undercut: Shapeshifters on the ground (BIO-6, RIFLE-4, PSI-5)
**What it does.** Shapeshifters (live: a 300 IC morphing swarm) dive onto any ground unit with armour 5 or more and latch onto it. A latched target takes +15% damage from every source. They keep their air reach.

**Votes.** 13. **Inspector, Society.** Ranks this first of five answers.

**My call: SIGN.** It answers your question: against a tank, a Shapeshifter stops being a fighter and becomes a marker that makes everything else hit harder. Drop the separate armour-strip bill (GROUND-6), because armour barely matters in today's damage math.

---

## Wave two: sign now, build after wave one

### 9. The Sea Floor (UNDERSEA-1, UNDERSEA-2, NAVAL-4)
**What it does.**
- Seabed buildings can be placed on water at least 30 px deep, and are sheltered from beams, orbital fire and ground fire.
- New seabed buildings:
  - the OTEC plant (+9 IC);
  - the Current Turbine (+3 IC);
  - Hydrophones.
- **Enemy answer:** Trench Landers (new) seed Hunters, seabed crawlers that any surface ship can kill.

**Votes.** 6. **Inspector.** The flood rule kills seabed buildings on placement, so exempt them.

**My call: SIGN.** You asked for underwater buildings, and the sea is most of the map.

### 10. The Deep Works (SUB-1, SUB-2, SUB-4, MISCH-4)
**What it does.**
- A burial setting per building: SURFACE, AUTO or ABYSSAL. The Abyssal layer sits at 150 px depth.
- The Mantle Tap (new) gives +9 IC, or +12 when Abyssal.
- Buried silos and airwings launch through hardened shafts for +25% sortie rate.
- **Enemy answer:** Burrowers (new) surface to dig at buried buildings. They come in proportion to the buried share of your income: one per landing above 30%, three above 70%.

**Votes.** Low (spread across bills). **Inspector.** "Launch never reads the underground flag", so keep only the sortie boost.

**My call: SIGN, with the Mantle Tap's −2% neighbour penalty struck.** You said the underground is underused for how important it is in the book. This makes it a real layer with its own enemy.

### 11. The Megaproject Ledger and the Civic Tag (MEGA-1, MEGA-5, STABILITY-5, LORE-5 to 7)
**What it does.**
- One framework where every megaproject is commissioned once and then fed by building sections.
- Each finished project writes three things:
  - a society tag, which repaints the sky;
  - a stability-cap change;
  - a Fear term.

**Votes.** 4 to 6 per bill. **Inspector.** The old stability path drops negatives, so use the civic-cap field.

**My call: SIGN.** It is the plumbing for "a megaproject should change what your civilization is". The projects plug into it, starting with package 12.

### 12. The Aegis of Earth (MEGA-8)
**What it does.**
- Shield Pylons (new) every 600 px. A fully covered stretch gets a visible dome of 1,500 HP per pylon in it.
- It regenerates outside combat.
- Society tag: Fortress.
- **Enemy answer:** the fleet adapts with shield-penetrating Breachers (new).

**Votes.** 15 (10 seats), fourth on the ballot. **Inspector.** Clean.

**My call: SIGN.** It is a planet-sized toy with a named enemy answer. It is also the first megaproject through the Ledger.

### 13. The Long Gun (DOCKET-10)
**What it does.**
- A turning superheavy railgun built in sections, with no section limit.
- It auto-fires at the highest-HP target, and each shot pierces one hull.
- **Enemy answer:** at 40 sections the fleet sends an anchor boss after it.

**Votes.** Carried from the first docket. **Inspector.** Heat per section placed, and anchor HP that scales with section count.

**My call: SIGN, AMENDED.** Strike the bank-billed upkeep, so it is paid from income.

### 14. Market or Command (DOCKET-12, COMMAND-3, MARKET-9, C20)
**What it does.**
- At the start of prep you choose MARKET or COMMAND, once.
  - Command researches anything at 1.5× cost and 1.5× effect.
  - Market gets broad, cheap research and builds faster.
- Each dangerous technology gets a Restrain, Standing or Unleash setting.

**Votes.** 8. **Inspector.** Clean. Assembly Speed and Shock Posture share one build-time multiplier, so they never stack.

**President's ruling (Nov 28): REDESIGN.** Market and Command is a whole system in the style of Victoria 3, not a button at the start. Market auto-builds with your IC: you are influence-rich, mostly on conventional doctrine (energy, plasma, fusion), with little fear. Command is IC-rich and influence-poor, and every decision is yours, with the fear factor and the dangerous doctrines. It links to the banked TM2 society memo. The Run (MARKET-7) stays struck.

~~My call: SIGN, with The Run struck.~~ You asked for ideology research by name. The Run drained 1% of the bank per second, which is the death spiral you ruled out. This choice is also what locks some Desperation measures (see the Desperation sheet).

### 15. The Regime: the events engine (BOOK-5, STREET-5, Crossbench)
**What it does.**
- Four to eight one-time moments per match, fired by real conditions such as a city falling, a famine of manpower, or a superweapon kill.
- Each offers two or three choices, moving the stability cap by at most 10% or IC by at most 150.
- An unanswered event takes its default after 20 s.

**Votes.** Low. **Inspector.** Clean. The modal needs a real-time default.

**My call: SIGN, AMENDED.** Make it the engine that offers the **Desperation gambits**. One events engine, two uses.

### 16. Civil Defence (CIVIL-1, CIVIL-2)
**What it does.**
- The Reconstruction Depot (new) revives one dead district every 20 s at 60% HP, for 60 IC, in cities you still hold.
- The Siren Net (new) evacuates districts when a bombardment starts, so stability loss is smaller while people are away.

**Votes.** 5 and 3. **Inspector.** Clean.

**My call: SIGN.** If stability falls only from damage, which is your Desperation rule, then protecting cities is the stability game. This is its toolkit.

### 17. The Line: infantry, tanks and walls (RIFLE-1, RIFLE-2, RIFLE-3, ARMOUR-1, ARMOUR-3, FORT-1)
**What it does.**
- **Infantry:**
  - shelters in rail hubs and cellars on a barrage warning;
  - pins what it hits, for −35% move and fire;
  - pinned targets take +25% from artillery, rails and bombs.
- **Tanks:** idle tanks rush a landing at +60% speed and +25% damage until contact, for at most 45 s.
- **Mammoth** (live super-heavy): fires Breach Shells at ×3 against anchored enemies, domes and buildings.
- **Curtain Wall** (new): a 25 IC, 600 HP wall that stops enemy ground until broken.

**Votes.** Low, spread. **Inspector.** Clean on infantry. Walls must be cheap density cells, not buildings.

**My call: SIGN.** On a one-dimensional front a wall is the most meaningful thing you can build. Pinning gives infantry a reason to exist next to tanks.

### 18. Salvage (LANCH-5, ARC-2, Crossbench)
**What it does.** Every kill refunds 3 IC plus 6% of the enemy's max HP, up to 400 IC. A Salvage Yard (new) adds a claim on nearby wrecks.

**Votes.** Low. **Inspector.** Clean.

**My call: SIGN.** Killing more pays for more. That is exponential growth, and it feeds the fear loop honestly.

---

## Hold

| # | Package | Why I hold it |
|---|---|---|
| 19 | **The Nerve** (DOCKET-2): Fear scales the fleet, with four exits (Attrition, Rout, Orbital Denial, Truce) | It overlaps the Desperation ladder and your "fear makes them invest" idea. Redesign the three together. |
| 20 | **The Fleet Will Return** (DOCKET-17): a second, stronger fleet after the first withdraws | A good mode, but a mode. Ship it as a scenario option once one invasion feels finished. |
| 21 | **Standing Plan, Trunk, Power Grid** (DOCKET-5, DOCKET-8, DOCKET-15) | Three large automation layers. The new hotkeys and the stockpile cover the same friction for now. |
| 22 | **Dead Sky Protocol** (DOCKET-6): EMP, debris and Kessler | Its EMP and orbital-burn ideas live on in the Desperation sheet as High-Altitude EMP and Burn the Thermosphere. |
| 23 | **One Net** (DOCKET-11): synchronised artillery timing | Big and invisible. High Explosive gives artillery its job first. |
| 24 | The other megaprojects: Orion, Orbital Ring, One City, Blue Belt, Living Continent, Pax Armata, Drowned Capital | Keep them as the Ledger's menu, and pick two after the Aegis ships. |

## Veto

- **SPACE-7's dock floor (0.6).** v4.12 already fixes the real bug: the discount now comes from the ship's own yard, so a Sky Railgun costs 820, not 180. A floor on top of that is a cap on stacking docks.
- **FOREIGN-1's one-time influence fee.** It removes the intended ally influence sink.
- **The Run (MARKET-7).** It drains the bank.

---

*Votes are from `tally_r5.md`. Coalitions (C1 to C30) are in `motions_r5.md`. The Inspectors' full charges are in `inspectors/`.*
