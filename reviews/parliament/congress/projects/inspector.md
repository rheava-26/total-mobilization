# Inspector's Report: the Projects Congress

I read the brief, all four seat papers (20 proposals) and checked the code claims against `title.html` (v4.16, 14,804 lines). All four seats correctly said that `registerProject` and `PFX` are absent, so I do not fault them for it. I judged each proposal against the Ledger as the docket describes it: commissioned once, fed by sections, finishing with a society tag, a stability cap and a Fear term.

Code facts used below (all grepped):
- `registerInvestment` is at 7519, `FLEET_INVEST` at 7518, `fearAxes` at 7547, `fearSchedule` at 7560, `tickFear` at 7574.
- `G.stabCap` is at 8128. It clamps to 20–100 from a base of 65.
- The Alarm Panel already prints a "Next answer" row with a countdown (7803).
- `armyCap` is weight-based (4433). `isMechanical` is "NO LONGER CALLED for cap purposes" (5173).
- The Salvage Yard exists (4002), the Siren Net (4001), the Reconstruction Depot (4000), the Curtain Wall (4037, 25 IC, 600 HP) and the Propaganda Bureau (3999).
- A grep for mines, a day/night curve, "terror" and a regime-events engine finds nothing.

## Systemic findings (for the Clerk)

1. **Stability caps are about to be meaningless.** The cap starts at 65 and clamps at 100 (line 8128), so 35 points of headroom exist. The 20 proposals offer +3 to +20 each, and three finished projects already reach the ceiling. Every project writes a cap, so none of them is special. The Clerk should shorten the headroom (give each project a smaller, distinct number) or pair each cap rise with a real society cost, as the Home Front's Corps does.
2. **Fear terms stack to the ceiling.** `f.raw` is capped at 4, and band 4 is where the Orbital Siege Station arrives (IC ×0.85 and cap −8, line 7693). The Home Front alone proposes +1 per two sections (Shelter), +2 (Monument), +2 (Broadcast), +2 (Corps) and +1 (Bonds). Two projects reach band 4. The Clerk must budget Fear across projects, not per project.
3. **Tag collision.** BULWARK (Sea Wall) is already an enemy platform name. The two paper-names "Sweeper Barge" (Gauntlet and Debris Crown) are two different hulls.

**Intended designs, not bugs.** Aura stacking ("only limited by your money"), the ally influence shave, upkeep taken from income and never the bank, and Fear that makes the fleet invest and never grow. Several seats lean on these correctly: the Hoover Dam's +60 IC/s from one fixed site is a bold, tenet-friendly number, and the Shelter's 1 IC/s per section upkeep is the right shape.

---

## Engineer-General

**E1. The Grand Canal: CUT.**
- Charge: held, and a duplicate. It is a sea brought inland, which is the held Blue Belt in all but name.
- Verified: the SINK terrain mode (4542) already lets a player cut water for free, so the section adds only a cost.
- Name Blue Belt as the hook and leave it.

**E2. The Mantle Arcology: CUT (merge with U4).**
- Charge: duplicate of the held One City. It is also the same project as the Futurist's Halo Arcology.
- The "Spire Breaker costs 1 HP per 1 stage" line is unreadable and cannot be implemented as written.

**E3. The Meridian Rail: KEEP.**
- Charge: mild. The Fear term is not named (it says "invests in cutters", but `fearSchedule` needs an axis).
- Fix: score the Rail Cutter on `buried`/`strikes` or on a new `rail` axis.
- It is auto, scales with sections and has a clear answer.
- Verified: the Rail Hub exists (the building at 3735 is drawn), as does `UG_DEPTH` (4473).

**E4. The Hoover Spillway: KEEP.**
- Charge: low. 10 sections at 520 IC pay about 60 IC/s, which is a 90-second payback. That is large, but tenet-friendly. The Dam Buster and the flood wave are the answer.
- Fix: state that the valley is made automatically by SINK, so the player never aims a lake by hand.
- Note that "fallout" is an explosion flag on Uranium and Warhead buildings (4069, 4077), not a flood template.

**E5. The Great Sea Wall: CUT.**
- Charge: FALSE premise. "25% damage reduction against sea-launched weapons" has no target. Enemy ships (`efrigate`, 3324) are upper-atmosphere frigates, and the sea enemies (Trench Landers, Seabed Hunters) are drops, not launchers.
- A 16-section Curtain Wall (4037) already does the wall job at 25 IC each.

---

## Fleet Analyst

**F1. The Decoy Nation: KEEP (best of the Congress).**
- Charge: one false hook. The paper says `avoidCityCenter` (6661) "weighs decoys". It does the opposite, nudging landings away from city centres.
- Fix: put the decoy weight in the zone picker (`dfPickZone`/`dfForecast`, 7006), not `avoidCityCenter`.
- The Fear term and the Assessor are well formed: a new axis, `minBand 2`, `cap 1`, matching how `registerInvestment` works (7519).
- Rename the in-game "decoy" (the fleet's own bunker-buster decoys exist, 4489) to avoid confusion.
- It is a pure specialisation: it lies to the fleet instead of capping the player. It is also fully automatic.

**F2. The Re-entry Gauntlet: FIX (merge F5 into it).**
- Charge: "TM1" is false. A grep finds no mine or minefield system. It needs a new area-damage object, so it is TM2.
- Charge: a thin enemy answer. A Trench Lander has 700 HP × the wave scale (7120), so 90-damage mines are a tax, not a gauntlet.
- Fix: scale mines per lane with stations, call it TM2, drop the new `tD` term (reuse `tS`), and rename the Sweeper Barge.
- It is the right idea: the slow re-entry window is the game's most unique asset (CLAUDE.md's "high-reaching weapons" window).

**F3. The Reclamation Yard: FIX.**
- Charge: duplicate and FALSE. The Salvage Yard (4002) already recovers wreckage within 700 px for 50% more IC, so half of the pitch is built.
- "Reclaimed units are mechanical, so they do not use the army cap" is FALSE: the cap is weight-based and `isMechanical` is not called for it (5173).
- Fix: make it the Salvage Yard's upgrade path, make Reclaimed units count against `armyCap`, and keep the Scuttling answer.
- Its Scuttling Doctrine collides with the Rosetta Spire's Scrub Wave (U5), which is the same hook: hulls that blow up on death.
- It is a strong idea (every kill is also a purchase) but TM2.

**F4. The Oracle Array: FIX (small).**
- Charge: duplicate. The Alarm Panel already says "Next answer in N s" (7803), and the drop forecast (7006) already names the landing.
- The 25% damage bonus for pre-built counters is power creep with no tracked enemy, and it needs per-unit timers.
- The "feint" is an enemy buff that makes the player's counters worthless, which breaks the clarification in CLAUDE.md.
- Fix: add the hull's name to the existing "Next answer" row, gated on telescopes, and drop the bonus and the feint. It becomes an S-size UI project.

**F5. The Debris Crown: CUT (fold into F2).**
- Charge: 6 dps against a Siege Station of 1,500 × scale HP (7118) is a rounding error, even at 20 dps.
- It damages the player's own orbit units and depends on the Long Gun being built.
- It overlaps the held Spinning Ring and Orbital Ring (a shell round the planet).
- As a stage of the Gauntlet (exosphere), it is fine.

---

## Futurist

**U1. The Lattice Lens: FIX.**
- Charge: FALSE "TM1". There is no day/night curve (grep: only a cosmetic `nightMode` toggle, 12448), so the day curve and Night Battery are new systems. The curve is also a denial of the player's toy, which the tenet forbids without evidence.
- Charge: the Occluder reuses `fam:laser`, the same axis as the Prism Frigate (7743, `cap 1`), so the two answers fight for one slot.
- Charge: partial duplicate of the Laser Sat "Halo" (3830) and the Orbital Gun.
- Fix: delete the night curve and the Night Battery, give the Occluder its own axis, keep the volume-scaling beam.

**U2. The Tempest Spires: KEEP with FIX.**
- Charge: FALSE. "plasma, ignores the shield class" contradicts the Matrix (v4.15 notes: "Shields stop plasma").
- Charge: perf risk. Chain lightning, 3 strikes per second per cell and 3 chains per strike scales with spans and with enemy count.
- Fix: use a new damage family ("storm", shield-ignoring on purpose) and cap chain targets per frame.
- Its "Smog Veil" interaction names a Desperation offer that is not built, so delete that line.
- The cost (your own air −15%) is the right kind of cost: a real trade, not a cap.

**U3. The Weight: FIX (bold, hold for last).**
- Charge: it flattens the altitude puzzle, the game's "real depth". At strength 10, all enemy air holds at the surface. The answer arrives only "above 12 anchors", so a player who builds 11 wins.
- It is also TM2 (a per-frame altitude clamp) and gated on Telekinesis plus Antimatter, two dangerous branches.
- Fix: start Null Lances at 4 anchors (one per 3) and let the field push only one band regardless of count.
- The idea is good (symmetric, a power sink, volume-scaling).

**U4. The Halo Arcology: CUT (merge with E2).**
- Charge: held. One City and the Orbital Ring are the same thing.
- "+10, the single biggest cap in the Ledger" is false inside this Congress (Shelter gives +20).

**U5. The Rosetta Spire: FIX.**
- Charge: FALSE hook. The "Regime events engine" does not exist (grep). Stopping the signal does not remove an unlock: the +25% armour and +20% speed are permanent army-wide buffs once reached.
- That is power creep with a weak answer: the Scrub Wave only trims the +1% per 500 signal.
- Fix: make the unlocks depend on rings standing, so that cutting the Spire removes them. Drop the Regime event, and share the death-flash answer with F3 or change it.

---

## Home Front

**H1. The Deep Shelter Network: KEEP (second best).**
- Charge: "Civil Defence" is not a node (grep), and Dread is a Desperation system not yet in the file. Siren Net (4001) and Reconstruction Depot (4000) already do half of the "evacuate and rebuild" work.
- Fix: gate on the existing Siren Net plus the Rail Hub; do not name a new research node.
- The Fear term (+1 per two sections) will max out Fear by eight sections (see systemic finding 2). Cap it at +2.
- The Deep Hunter answer fits the live Burrower and Trench Lander line. The upkeep rule is right.

**H2. The Monument of the Unbroken: FIX.**
- Charge: degenerate. "Cannot be farmed" is FALSE. A Curtain Wall costs 25 IC and has 600 HP (4037), so at +0.4 stability per lost building a player can feed the fleet cheap walls.
- Fix: count only buildings above 100 IC, or only districts and cities.
- The +1% damage per 100 buildings lost (up to +25%) is a buff, and Iconoclasts is a named answer, so it passes.
- It is a perverse incentive to lose, which suits a Martyrs' Republic.

**H3. The Voice of the Nation: FIX.**
- Charge: duplicate of the Comms Tower and Propaganda Bureau (3999), which already raise the cap. "Replace the Propaganda Bureau" takes the player's toy away.
- Charge: FALSE. "Psionic terror buildings cost double stability" refers to a system that is not in the file (grep: no "terror").
- Fix: make the relays an extension of the Comms Tower, keep the Bureau and use the Jammer Hulk answer.

**H4. The Citizen Corps: CUT.**
- Charge: held. It is Arm the Population.
- It also relies on Total War's Levy, which is not built yet, and a TM2 city spawner.
- Its cap −10 is acceptable as a society cost, but it should not ship until its held parent is released.

**H5. The Victory Bonds Bureau: CUT.**
- Charge: held-adjacent (the Corporate Charter, Market and Command), and it breaks the Ledger's shape: stages pay out instead of costing.
- 5,400 IC for a 6% income haircut is a degenerate early loan, and "the cap falls 8 if a city dies while any issue is open" is a permanent cap hit for the rest of the match.
- Name it as a hook for Market and Command.

---

## Verdict count

KEEP: E3, E4, F1, H1 (4) and U2 (with fixes). FIX: F2, F3, F4, U1, U3, U5, H2, H3 (8). CUT: E1, E2, E5, F5, U4, H4, H5 (7). Held or duplicate: E1, E2, U4, H4, H5.

## Merges

- **E2 + U4**: one arcology slot, and it is held (One City, Orbital Ring).
- **F2 + F5**: the Gauntlet is the mesosphere lane, and the Crown becomes its exosphere stage.
- **F3 into the Salvage Yard**: the Yard's upgrade path, not a separate project.
- **F4 into the Alarm Panel**: a UI line, not a megaproject.
- **F3 and U5** share an enemy answer (hulls that blow up on death). Pick one owner.
- **H3 into the Comms Tower**: a cap-and-influence relay chain.

## The five best proposals

1. **F1, The Decoy Nation**: the only proposal that wins by lying to the fleet. It is automatic, scales with sections and has a real, killable answer (the Assessor).
2. **H1, The Deep Shelter Network**: it changes what the nation is (a second city below), uses the live depth and Burrower line, and has the cleanest upkeep and enemy answer.
3. **U2, The Tempest Spires**: a visible sky change that scales with volume, a genuine cost (your own air slows) and an answer that opens a window.
4. **F2, The Re-entry Gauntlet (with F5)**: it turns the game's slow, scary drop into the thing the player farms, once it is honestly sized as TM2.
5. **E4, The Hoover Spillway**: a bold, tenet-friendly +60 IC/s with a real risk (the flood), one fixed site and a named answer.

Honourable mention: **U3, The Weight**, for the best sense of "a tech tree of tags", if the Clerk accepts the altitude change.
