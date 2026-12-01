# Speaker's Digest: the Retrograde Parliament

Calls: YES builds it. NO drops it. HOLD needs a headless A/B run or a named enemy answer first. LATER waits for v4.17 PROJECTS, v4.18 DESPERATION or the held designs. Roadmap lines cited were read: 450, 454-463, 470, 498-501, 835, 967, 1170.

## 1. The 12 decisions that matter most

- [ ] **Dead code and dead flags sweep (all seats): YES.** Remove the seven always-true unlock flags and the `req:` tags that use them, `G.res`, `manual: true`, `g.shields`, `G.synOn`, dead strike and enemy fields, Fire Control leftovers and uncalled functions in one pass. Strip `req:` first, then the flags, then boot headless and grep `REQUIRES RESEARCH: undefined`.
- [ ] **False player text sweep (all seats): YES.** Fix every card, tip and manual line the code contradicts, such as Fusion's aircraft ceiling, "Self-repairing" Nanofortress and the wrong cost table. Stability, strike and army-cap figures wait for one rewrite after v4.18 and the cap design.
- [ ] **Combat Drop pays for its units (strikes): YES.** Charge each dropped unit its real IC and MP, and aim AUTO drops at weak flanks. 55 IC buys 400 to 560 IC of units today; counting drops against the army cap waits for the cap design.
- [ ] **Fix `busterScoreBase` keys (energy, economy, airsea, space): YES.** Rename `ugairwing`, `amextractor` and `spacecenter` to the real keys `airwing`, `antimatterex` and `spaceport`. The enemy is meant to hunt these and ignores them today.
- [ ] **Autonomous Plant needs its research (automation): YES.** Androids only with Robotics, shock troopers only with Biotech, else infantry; the spawn stays free. Both sides agree it is a bug.
- [ ] **A destroyed Extractor frees its deposit (economy): YES.** Recompute steel, oil and rare earth from live Extractors, as uranium already is. The new "second jobs" for deposits are HOLD until each names an enemy answer.
- [ ] **Particle bolt hits descending enemies (energy): YES.** Delete the re-entry skip in `particleHit`. It is a bug today and a buff against skyfall tomorrow, so say so in the changelog.
- [ ] **Air cost discount (airsea, economy): HOLD.** Ship a build card showing the real discount and its floor; change no curve. No real run shows air is too cheap, and the "unfinished buildings" fix does nothing.
- [ ] **Uranium Enrichment as a local boost (economy, strikes): HOLD.** A/B the 400 px version against the global +40% first. Stacking is meant to be "only limited by your money", and roadmap 501 is a recommendation, not a ruling.
- [ ] **Buildings stop costing influence (systems): NO.** Keep the price and the momentum reset. The President's doctrine (roadmap 470) puts buildings, research and allies on influence and units off it.
- [ ] **Options trim, 27 to about 14 (frontend): YES, with guards.** Merge three graphics toggles into AUTO, HIGH, LOW and remove dead rows. LOW keeps the scaler, Flash Reduction stays, and the photosensitivity warning stays on every launch.
- [ ] **Shapeshifter and Psi-Trooper nerfs (psi): HOLD.** Test each alone in a fresh headless run before touching regen, speed or ceiling. The proof run predates the weight cap, and the Keeper's heat-spall answer does not exist for friendly units.

## 2. Per seat

### Ages
- [ ] **Housekeeping A to D (ages): YES.** Dead flags and `req:` tails, unread research currency, unread `airspd` and `navalrng`, stale comments; leave `hRes` and `resR` ids alone.
- [ ] **Fusion card rewrite (ages): YES.** Name amphibious armor, manpower and the influence base; drop the false aircraft ceiling and write "raises Fear" with no number. The card lies today.
- [ ] **TECH ERA chip rework (ages): YES.** Show the next Age price and research percent, open the tree on click. Information only.
- [ ] **Space Age SAM rung (ages): HOLD.** The railgun rung is better but buffs orbital reach; test it against the fleet's `spaceReach` response first.
- [ ] **Hornet damage buff (ages): NO.** Keep the text fix; drones are the class the President called cheap, and the hijacker standoff (560) depends on Hornet range 540.
- [ ] **Amphibious armor text and one `curEra()` table (ages): YES.** Rewrite `AMPH_DS`, show every active re-arm, merge into one `ERA_NAMES`. TEL speed buff is NO.

Also in the register: 8 more entries (Space Age army-cap text is LATER with the cap design, Information Age text, era outline, five missed items).

### Space
- [ ] **Housekeeping (space): YES.** Remove `req: 'orbital'` and `'kinetics'`, `manual: true` and stale comments; fix Strike Fighter and Zeus text.
- [ ] **Orbital Command split (space): NO.** It strips 72 cap weight and 12% range and touches the held cap.
- [ ] **Constellation Link and Orbital Doctrine (space): NO.** Link is a flat x2 range the fleet cannot answer; Doctrine has no content.
- [ ] **Volley splash rework (space): NO.** No splash field exists, so it needs new code on a wrong armour claim.
- [ ] **Lift message names Stations and Orbital Command (space): YES.** Text fix.
- [ ] **Rocket parts uncap and Orbital Gun buff (space): LATER.** v4.17 may spend parts and replaces the gun.
- [ ] **Why the orbital fleet died in Report 7 (space): HOLD.** Analyse friendly spawn HP (66%) and railsat range before any orbital buff.

Also in the register: 17 more entries (Rare Earth, Station garrison, Station picture and Lance discount are NO; free-Halo, Railway "+60%" and one aggregate "in orbit" toast are YES).

### Energy
- [ ] **Cleanup (energy): YES.** Six `manual: true` flags; one `amCost: 40` field for the Dreadnought.
- [ ] **Extractor (energy): YES on the key, HOLD on hp 220.** Check bunker-buster damage first.
- [ ] **Antimatter overcharge (energy): HOLD.** The 400 px rule breaks the One-Button Law and the sixth Wall does not exist. Add the permanent "-10 stability cap" line to the node.
- [ ] **Plasma Mammoth rung (energy): NO.** It strips the Mammoth's triple damage against domes and Walls.
- [ ] **Superconductor (energy): YES.** Add `elec` to Warden and Solaris and show "at maximum discount"; skip the building discount.
- [ ] **Directed Energy +20% laser family (energy): NO.** It reaches Colossus and Superhuman and dodges the Prism Frigate.
- [ ] **Antimatter bank to 600 (energy): NO.** Three Mind-Forges from one bank has no answer.

Also in the register: 13 more entries (Laser Tower buff HOLD, Lance-Pb at 90 damage with the Basalt answer YES, heat manual page YES, heat bar NO, Bastion, Turret and Dreadnought text YES, Sky Particle Ship 405 to 480 YES, beam fade text).

### Automation
- [ ] **Housekeeping (automation): YES.** Remove `kamikaze: false` and the no-op `regen`, drop "Self-repairing", fix the `isMechanical` comment and Automation text.
- [ ] **Nanofortress to the Sky Dock (automation): NO.** Hidden buff (no magazine, free regen) with no answer; `ammo: 24` is HOLD.
- [ ] **Plant IC charge (automation): NO.** Gate only; free spawns already exist.
- [ ] **Robotics mutiny immunity (automation): LATER.** Total War replaces the mutiny code.
- [ ] **Colossus rotary gun and Android plasma rung (automation): YES.** The first makes the card's claim true; the Fear robotic axis answers the second.
- [ ] **Battle-Droid batch bonus (automation): HOLD.** Merge into Factory instead.
- [ ] **Assembly Line fill-to-cap and Data Center rearm (automation): LATER.** Held army cap and drone pilots.

Also in the register: 9 more entries (Sky Fortresses text YES, War Walkers rename NO, Deep-Ore text YES, Mantle placement numbers YES, Nanite 1% heal HOLD, swarm price YES, four missed).

### Bio
- [ ] **Housekeeping (bio): YES.** Delete `G.synOn`, "+6% max stability" text, two "(req ...)" tails.
- [ ] **Transhumanism doctrine choice (bio): HOLD.** Keep one standing choice merged with the event, but not these options (Infantry is not bio).
- [ ] **Clone weight and swarm (bio): LATER.** Held army cap.
- [ ] **Cadre IC upkeep (bio): HOLD.** Test first; the influence drain is NO (roadmap 967).
- [ ] **Titan regen (bio): HOLD.** Power creep with no fit answer; test 2% a second.
- [ ] **Verdant body (bio): LATER.** Needs a society design of its own, not the shared slot.
- [ ] **Cap-shave readout and Gene Facility card row (bio): YES.** Show applied loss and the bio HP row for new units; retroactive bonus NO.

Also in the register: 13 more entries (cap-text nodes LATER, Cloning Facility build-time stack HOLD, eight missed).

### Psi
- [ ] **Cleanup (psi): YES.** Dead `inf: -2`, Mind-Forge uranium line, `FIRE_CTX.psi`; both Studies stability numbers; Relay EMP floor.
- [ ] **Psi-Troopers (psi): HOLD.** Test alone; drop the Psi Lash either way.
- [ ] **Relay network (psi): NO.** Twenty linked Relays is the v3.90 stacking bug.
- [ ] **Mind-Forge counter wave (psi): NO.** The beam is instant; fix text to "kills airborne targets in the column".
- [ ] **Pylon +69% damage and Focus Beam (psi): NO.** Clearest power creep in the papers.
- [ ] **Applied Psionics Dangersense (psi): NO.** "Volley" is undefined and per-unit timers break the One-Button Law.

Also in the register: 15 more entries (Shapeshifter range cut HOLD, Telekinesis rows YES, dormant event hooks and Aegis name clash LATER, eleven missed).

### Defense
- [ ] **Housekeeping (defense): YES.** `manual: true`, `g.shields`, stale Fire Control comments.
- [ ] **Fire Control cut (defense): YES.** Delete `pickDesignated`; nothing live uses it.
- [ ] **Curtain Wall (defense): YES.** Block burying it; a buried wall stops nothing.
- [ ] **Anti-Missile Interceptor (defense): YES.** Remove the drone fallback, hold the last round for rods and busters; +1 magazine HOLD.
- [ ] **Shield Generator rework (defense): LATER.** After Aegis of Earth.
- [ ] **Emplacement strength (defense): NO.** The 0.5 nerf was the President's call (roadmap 1170).
- [ ] **Logistics Hub curve (defense): HOLD.** No enemy answer; `0.82^n` if built.
- [ ] **DEF drawer move (defense): NO.** The President placed these on purpose (roadmap 835).

Also in the register: 12 more entries (Radar "+4 cap" text YES, Deflector +10% HP NO, Microrocket swarm bonus on Microrocket Battery only HOLD, Field Hospital additive HOLD, five missed).

### Ground
- [ ] **Housekeeping (ground): YES.** Delete `G.regVolleys`, fix the `isMechanical` comment, keep `breachTarget()`, rewrite MBT, Shock and Clone text.
- [ ] **Armour cliff (ground): HOLD.** Makes every enemy 7 to 22% tougher; A/B on identical seeds.
- [ ] **Hammer (ground): YES.** Split march and damage timers, add the "N marching" toast and trail; Titan HOLD.
- [ ] **Garrison budget and Stockpile (ground): LATER.** Roadmap 454-463 retires the ceiling, and Arm the Population is held.
- [ ] **MLRS rework (ground): NO.** Better Hydra at lower cost, no answer.
- [ ] **Emplacement 170 gate (ground): YES.** Lift the silent cap, keep damage 0.5 by 0.5.
- [ ] **Shock to 80 IC (ground): NO.** A nerf with no proof. Infantry MP cut is LATER.

Also in the register: 27 more entries (Anvil TEL HOLD, pin counters via `G._ln` YES, Lance Steel as a bonus HOLD, Hailstorm weight LATER, Mobilization Hub cut, ten missed).

### Air and Sea
- [ ] **Housekeeping (airsea): YES.** Fix `ugairwing`, delete `avionics`, correct Sky Dock, Hydrophone ("up to 32 seconds") and Grand Arsenal cards.
- [ ] **Skyward and Abyssal research (airsea): NO.** Invisible stat bonuses; delete the dead hooks.
- [ ] **Submarine torpedo (airsea): NO.** New weapon, about seven times the damage, no answer.
- [ ] **Hangar and harbour text (airsea): YES.** Say Airship, Cadre and Carrier use a slot.
- [ ] **Airship and Cadre `noHangar` (airsea): NO.** The slot is their brake.
- [ ] **Carrier wing 2 to 4 (airsea): NO.** Twelve free jets with no upkeep.

Also in the register: 19 more entries (Hydrophone soft cap NO, Falcon-P NO, helicopter hover YES, Chinook flag NO, false OTEC and Airwing text goes, air discount per top list).

### Economy
- [ ] **Housekeeping (economy): YES.** Dead accumulator, four unset discounts, false comments and tips, Deep-Ore "3.3x" and Power Plant "55 MP" text.
- [ ] **Unit price card (economy): YES.** Show factory row and floor marker; at turn one n is 7.
- [ ] **Captured economy buildings (economy): YES.** They stop giving their bonus.
- [ ] **Components (economy): LATER.** Cut or uncap after v4.17; roadmap 498 leans toward cut.
- [ ] **Influence momentum (economy): NO.** Keep the reset.
- [ ] **Comms Tower refill (economy): LATER.** Collides with v4.18 Stability Armour.
- [ ] **Capital hull upkeep growth (economy): NO.** A nerf with no run behind it.

Also in the register: 11 more entries (Salvage additive HOLD, ammunition grade HOLD, ally idle card YES, hire price decay NO, Mantle Tap fuel NO, era-text manpower HOLD per roadmap 450, four missed).

### Strikes
- [ ] **Housekeeping (strikes): YES.** Dead `stab` fields, stale comment, text fixes, Arsenal Ship "launcher" claim; stability lines go with v4.18.
- [ ] **AUTO standing order (strikes): YES.** One order per strike, new launchers join, Heavy Missile AUTO, EMP OFF.
- [ ] **Nuke and MIRV on the Warhead Plant (strikes): HOLD.** Needs a new cost; decide with Enrichment.
- [ ] **Stability cost cut (strikes): LATER.** That is v4.18.
- [ ] **Tactical nuke (strikes): LATER.** The ATOMIC branch is undesigned (roadmap 499).
- [ ] **Nuclear upkeep tag (strikes): NO.** Turns Power Plants into buster magnets.
- [ ] **Repeat-last hotkey bug (strikes): YES.** TELs and submarines count.

Also in the register: 18 more entries (stall chip YES, Fear strike axis as tooltip only, ARM ALL re-aim, Firestorm ground-only AUTO, seven missed).

### Enemy
- [ ] **Housekeeping (enemy): YES.** Dead `skyfallT`, `fx`, `delaySpaceSupers`, `wallMul`; false text; one intent text source.
- [ ] **Flak Belt 24 pods (enemy): NO.** Makes a big air army worthless; scale pod HP instead (HOLD).
- [ ] **Siege Station tax (enemy): NO.** A tax on the player breaks tenet 1.
- [ ] **Glass and Decap match their words (enemy): YES.** Drop Glass landings, centre Decap on the capital; no x1.5 cadence.
- [ ] **Forecast and Alarm Panel in real seconds (enemy): YES.** Also extend the skyfall warning.
- [ ] **Custom scenario (enemy): YES.** Wall of five on bombard or orbital; flagship gets its own toggle.
- [ ] **Annihilator in the boss pool (enemy): NO as written.** Gate on `spaceReach` if revisited.
- [ ] **Fear army term, scheduler and Frigate point defence (enemy): LATER.** Held drone pilots and Fleet Will Return.

Also in the register: 10 more entries (Harvester cut HOLD, Flagship timing HOLD, Earthbreaker ring YES, six missed).

### Frontend
- [ ] **Housekeeping (frontend): YES.** Dead options, STAND DOWN, READINESS and TIP buttons, TECH tab, video card, dead code; fix cost table and tooltip. Warning untouched.
- [ ] **Hotkeys rebuild (frontend): LATER.** The designed lane wins; take zoom, input guard, Esc and rebinding.
- [ ] **First-launch gate (frontend): NO on the warning, YES on the intro.** Warning stays every launch until opted out.
- [ ] **Flash Reduction merge and Classic Tracers cut (frontend): NO.** Both are accessibility tools.
- [ ] **Guidance to three modes (frontend): YES, as four.** Keep Progressive Reveal visible.
- [ ] **Changelog on demand (frontend): YES, one file.** Build on first open or trim.
- [ ] **Input guard and Esc (frontend): YES.** Esc never dismisses the photosensitivity warning.

Also in the register: 36 more entries and 8 missed items (turn mode stays, Performance tab becomes DIAGNOSTICS, TECH ERA cut NO, Achievements stays, medals, manual, tutorial).

### Systems
- [ ] **Housekeeping (systems): YES.** Relay `inf`, dead accumulator, `.builder` guards, nine uncalled functions, wrong comments.
- [ ] **District penalty decay (systems): LATER.** Total War needs the trigger; add a readout now.
- [ ] **Society states (systems): LATER.** v4.18 verdict screens decide.
- [ ] **Capitulation Crisis cut (systems): LATER.** Part of Total War.
- [ ] **Terrain drag brush (systems): HOLD.** State the price first; fix the tooltip.
- [ ] **City gun tiers (systems): HOLD.** Ten Works swat busters, which the President named.
- [ ] **Permanent research cap loss readout (systems): YES.** Plus fix the influence cell tooltip.

Also in the register: 13 more entries (Reserve refill LATER, Cadre cap-only cost stays, demolition charge once per action, Stalemate Watchdog and cost floors for the President).

## 3. Cross-seat collisions

- **Hotkeys (frontend, systems):** the designed lane wins and waits for v4.17; never touch F4.
- **Logistics Hub (defense, systems, economy):** HOLD all three; one decision after the upkeep question.
- **`busterScoreBase` (energy, economy, airsea, space):** one edit; `spacestation` is correct.
- **Dead unlock flags (ages, space, airsea, systems):** one sweep, `req:` first, flags second.
- **Uranium Enrichment (economy, strikes):** HOLD; decide with the Warhead Plant gate.
- **Air discount (airsea, economy, ages):** card now, curve and Oil for the President.
- **`G.res` (ages, economy, systems):** delete; leave element ids.
- **`airspd` and `navalrng` (ages, airsea):** delete reads; Skyward nodes NO.
- **Relay `inf: -2` (psi, economy, systems):** delete.
- **Components (space, economy, systems):** LATER; decide once after v4.17.
- **Reserve refill (economy, systems):** LATER after Stability Armour.
- **Nanofortress (automation, airsea):** no Dock move, no free slot; text fix only.
- **Cadre (bio, airsea, systems):** no `noHangar`, no influence drain; IC upkeep HOLD.
- **TECH ERA chip (ages, frontend):** ages rework wins.
- **Fire Control (defense, frontend, systems):** one deletion.
- **Emplacements (defense, ground):** keep 0.5; lift the gate only.
- **Army-cap text (five seats):** LATER, one pass.
- **Stability and strike text (frontend, systems, strikes, psi):** rewrite once after v4.18.
- **Society (ages, bio, systems):** LATER; one shared slot.
- **Anvil TEL (ground, ages, strikes):** HOLD in strikes.
- **Hornet range (ages, enemy):** unchanged, because the hijacker standoff depends on it.
- **Hydrophone and forecast (airsea, enemy):** the lead must not overrun the 32 s wave gap.
- **Aegis of Earth (psi, defense):** LATER; rename one "pylon".
