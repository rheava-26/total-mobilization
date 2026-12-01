# Fleet Analyst: five megaprojects that fight the fleet's mind

I have watched the Autofleet for years. It does not grow. It *invests*. Every sample it reads your gross IC, your army value and your strike rate, averages them over 60 seconds into Fear, and answers whatever you are best at, once per band, at most every 90 seconds. That is a reflex, and reflexes can be fed. The President is right that we need more projects, but the Ledger should not be a shelf of bonuses. A megaproject should be an argument with the fleet. Each one below changes what the nation is, adds a Fear term, and draws a specific, frightening answer. Nothing here caps your toys. The fleet simply gets a worse day when you build them.

---

## 1. The Decoy Nation

**Pitch:** Build a second, false civilisation in sections and let the fleet spend its Fear investments on it.

**What the player sees and does:** Commit the project, then fund Decoy Districts: huge lit, radar-hot, hollow city shells on the flanks. The fleet's skyfall lands on them, the real cities breathe, and a banner reads "THE FLEET STRUCK A DECOY".

**Mechanic and numbers:**
- 6 sections at 140 IC each.
- Each section is a 400 px district with 900 HP, and it emits a fake aura-cluster, air and strike signature.
- The fleet's target picker (`doSkyfall`, `avoidCityCenter`) weighs decoys as capital-grade until it has "assessed" them.
- Each section adds +1 to the aura and air axes in `fearAxes`, so decoys can *steer which answer the fleet buys*.
- Sections tolerate being lost: a destroyed decoy refunds 40% IC and costs no stability.
- Society tag: **Theatre State**. Stability cap +4 per 2 sections standing, to a maximum of +12. Fear term: decoys count at 50% in `tA` (the fleet respects a bluff, not a fortress).

**Enemy answer:** the **Assessor**, registered as a Fear investment on a new axis `decoys`, minBand 2, cap 1 per band. It is a stratospheric survey frigate with a 900 px reveal ring. Anything revealed becomes a priority target for every penetrator for 90 seconds, and decoy districts inside the ring lose their false signature. Kill the Assessor and the bluff holds. Ignore it and the real capital is the next flagged target.

**Research gate and attachment:** Information Age plus Directed Energy (signature emitters), attached to the Ledger as a civic project.

**Science:** Real. Military deception (Operation Fortitude, inflatable tanks, decoy airfields). The only SCI-FI part is the emitter reach.

**Code hooks:** `doSkyfall` (6670) and `avoidCityCenter` pick the targets. `fearAxes` (7547) adds the decoy signature. `registerInvestment` (7519) takes the Assessor.

**Size:** M, TM1.

**Why it's fun:** you win a battle by being lied about, and then you get to watch the fleet find out.

---

## 2. The Re-entry Gauntlet

**Pitch:** Mine the fleet's drop corridors in the mesosphere so the slow, vulnerable re-entry becomes a death march.

**What the player sees and does:** Fund Corridor Stations, which are rocket-launched, buoyed minefields. Between two stations a glowing lane shows the corridor, and every drop that falls through it takes damage on the way down.

**Mechanic and numbers:**
- 5 stages. Each Corridor Station costs 200 IC and 1 rocket part and seeds a 700 px lane of 40 mines in the mesosphere.
- Each mine does 90 explosive damage, with 15% armour piercing against re-entry shells.
- Mines are consumed on detonation. A standing station reseeds one mine per 3 seconds, so volume (more stations) keeps lanes dense.
- Society tag: **Wall of Fire**. Stability cap +6. Fear term: a new `tD` (deterrence) term of +0.15 per active lane, capped at 0.6. Fear goes *up*, because you are visibly dangerous, and that is the price of the project.

**Enemy answer:** the **Sweeper Barge**, a new investment on axis `corridor`, minBand 2, cap 2. It is an armoured minesweeper that arrives *ahead of the main wave*, clears 12 mines per second inside 600 px, and then the real drop falls. Kill the barges early and the gauntlet bites. Miss them and the lanes are bare for the main wave. The fleet also lengthens its re-entry arc (`doSkyfall` timing) against lanes that have already cost it hulls.

**Research gate and attachment:** Point Defense plus Rocket Parts, attached to the Defense branch.

**Science:** Real. Naval mine warfare and fragmentation barrage. The mesosphere buoy is SCI-FI: it hangs in thin air on a balloon-and-rocket tether.

**Code hooks:** `doSkyfall` (6670) for the corridor geometry, and the re-entry slowdown the CLAUDE.md describes as the window for high-reaching weapons. `FLEET_INVEST` (7518) for the Barge.

**Size:** M, TM1.

**Why it's fun:** the fleet's own slow, scary drop becomes the thing you farm, and you can watch the lanes light up.

---

## 3. The Reclamation Yard

**Pitch:** Turn the fleet's wrecks into your army. Its own tactics, used on it.

**What the player sees and does:** Fund Reclamation Docks, which are huge cranes along the coast and the plains. Every enemy wreck within range becomes a salvage hulk that drags itself toward the dock and comes out as a Reclaimed unit a minute later.

**Mechanic and numbers:**
- 4 sections at 220 IC each, plus the standing salvage IC already paid per kill.
- Each dock claims wrecks inside 900 px. A wreck becomes a Reclaimed unit at 40% of the original hull's HP, with the matching damage family at 60%.
- Reclaimed units are mechanical, so they do not use the army cap.
- Throughput scales with docks: 1 wreck per 4 seconds per dock.
- Society tag: **Scavenger Republic**. Stability cap +3 per standing dock, to a maximum of +8. Fear term: reclaimed units add 50% of their IC value to `tA`.

**Enemy answer:** **Scuttling Doctrine**, a new investment on axis `salvage`, minBand 2, cap 1. Fleet hulls now carry a scuttling charge: on death they self-destruct with 80 explosive damage in 250 px, which damages docks and Reclaimed units. A second answer, the **Hulk Eater**, a ground-sieging crawler, hunts docks specifically. The fleet stops leaving you free hulls, and your docks become a priority target.

**Research gate and attachment:** Robotics plus Nanotechnology, attached to the Automation branch.

**Science:** Real in part (battlefield recovery, tank recovery vehicles). SCI-FI for the speed: nanite rebuilds on alien hulls, with the logic that the Autofleet is built from commodity parts.

**Code hooks:** `fearSpawn` (7557) tags `e.fearInv`, and kill handling exists for salvage IC. `fearArmyValue` (7522) takes the Reclaimed term.

**Size:** L, TM2 (needs a unit-conversion pipeline).

**Why it's fun:** every kill is also a purchase, so the bigger the fight, the bigger your army.

---

## 4. The Oracle Array

**Pitch:** Out-think the fleet. Read its Fear schedule before it commits.

**What the player sees and does:** Fund Deep-Sky Telescopes and a central Oracle Hall. The Alarm Panel gains a new tab: "NEXT ANSWER", showing the fleet's next owed investment and about when it will be granted. The player can build to the forecast.

**Mechanic and numbers:**
- 5 stages: 3 telescopes at 180 IC each, a Compute Hall at 300 IC and a Lens at 400 IC.
- It reads `f.owed`, `f.band` and the highest-scoring candidate in `fearSchedule`, then shows the likely answer 1 band ahead.
- Accuracy depends on telescopes: 60% with 1, 85% with 2, 100% with 3.
- Counter-play for the player: with a known answer, the player can buy the counter before it lands. Pre-built counters get a 25% damage bonus against the named hull for its first 60 seconds.
- Society tag: **Observatory State**. Stability cap +5. Fear term: none directly, but +0.1 on `tS` per 10 forecasts used.

**Enemy answer:** the **Deception Doctrine**, a new investment on axis `foresight`, minBand 3, cap 1. The fleet detects a watching eye and begins to *feint*: it grants one false answer (a hull that looks like a Prism but is soft) to burn your pre-built counters. It also fires a **Blinder** satellite-killer at the telescopes. Telescopes need fighters and AA, or the Oracle goes dark.

**Research gate and attachment:** Spaceage plus Data Center, attached to the Space branch.

**Science:** Real in part (strategic early warning, game theory of signalling). The oracle reading enemy decision trees is SCI-FI.

**Code hooks:** `fearSchedule` (7560) and `fearAxes` (7547) supply the forecast; the Alarm Panel (7802) shows `f.inv`. The existing drop forecast (`dfForecast`) is the natural twin.

**Size:** S/M, TM1.

**Why it's fun:** the Alarm Panel stops being a post-mortem and becomes a chess clock.

---

## 5. The Debris Crown

**Pitch:** Fill one orbital shell with deliberate shrapnel so the fleet's orbital presence cannot station itself.

**What the player sees and does:** Fund Crown Launches, which are mass shots of tungsten dust and sand from the Long Gun and the railgun grid into one chosen shell. A shimmering crown appears over the nation, and a ticker shows "ORBIT CONTESTED".

**Mechanic and numbers:**
- 6 stages at 180 IC and 1 rocket part each.
- Each stage adds 12 Crown Density. Above 40, any hull anchoring in the exosphere takes 6 damage per second, and Siege Stations take 20.
- Crown decays by 1 per 5 seconds, so you keep launching: more rails mean a denser crown.
- Your own satellites and the Aegis of Earth shield are hardened. Everything else in orbit also takes damage, including yours, so it is not free.
- Society tag: **Shrouded Planet**. Stability cap +4. Fear term: `tS` +0.2 while the crown is above 40.

**Enemy answer:** **Sweeper Barges** are the first reply, and the **Orbital Siege Station** comes with an armoured "Plough" variant that clears the shell. At Fear 3.5 the fleet escalates to an **Orbital Annihilator Wing**, which burns the crown out with its beam. The shell is contested: keep launching, and the fleet pays for every station it parks.

**Research gate and attachment:** Spaceage plus Mass Drivers, attached to the Space branch.

**Science:** Real (the Kessler syndrome, debris shells). Deliberate hardening against your own debris is SCI-FI.

**Code hooks:** `registerInvestment('siegestation', ...)` (7693) is the thing being denied. `FEAR.SIEGE_IC` and `FEAR.SIEGE_CAP` (7517) are the numbers it would otherwise cost you. `tickFear` (7574) adds the crown term.

**Size:** M, TM1.

**Why it's fun:** the sky above you is yours because you made it too dangerous for anyone else.

---

## Hot take

The fleet has one true weakness: it believes its own sensors. Every project above works because the Autofleet scores us from a 60-second average and answers the biggest axis, so a project can *lie*, *mine*, *steal* or *predict*. I would let the Decoy Nation and the Oracle Array run as a pair: the Oracle shows you the fleet's next answer, and the Decoys choose it. If the fleet buys a Flak Belt because your fake airbases looked tempting, you have written its war plan for it.
