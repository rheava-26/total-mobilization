# Deep Space Directorate — paper to the Space Congress

Admiral's log. The President says space "feels limited", and the audit agrees. The enemy owns orbit and we rent a sliver of it. Our space roster (`satlaser`, `missilesat`, `rods`, `spacefrigate`, `ogunboat`, `opicket`, `ostrikefighter`, `dreadnought`, `title.html` ~3830–3911) is a defensive crust that is held down by orbital lift (`orbCap()`, 4442): 5 per Space Center, 8 per Station, tripled by Orbital Command. The Autofleet's Flagship "Sovereign" (`spawnEnemy` kind `carrier`, line 7107) sits at `SPACE_Y()+40` with 9,000×t HP, armor 30 and a 3,000×t shield. It is anchored and untouchable except by the Orbital Gun, Long Gun or a lucky Dreadnought. The fleet falls on us every wave (`doSkyfall`, 6670) and we only meet it once it is already coming down. I want to go up and meet it.

## The audit: what is missing

1. **No orbital hangar.** The word "carrier" for us means a sea hull (`carrier`, 3826) or the ground-bound `supercarrier`. Space has no carrier, so there is no volume fantasy up there. Every orbital hull is a lone, lift-capped individual.
2. **No fleet to board.** The Flagship, bombarders and Hive hulls can only be killed, never taken. Capture exists for buildings (`b.captured`, 4345) and nothing else. Wrecks are only salvage IC.
3. **The drop is un-contestable.** Re-entry hulls carry `e.reentry` and are slow and vulnerable, but no space unit has a doctrine for them. The `ostrikefighter` is "hunts across the space band" with no standing orders.
4. **No off-map presence.** Nothing is "out there" at all. Lift is the only space resource, and it is a cap, not a place.
5. **No flagship campaign.** The Flagship is the objective of the war but there is no way to strike it that scales. Killing it is a lucky shot, not a plan.

Five fixes follow. Every one is automatic once bought, scales with how many you build, and names its enemy answer.

---

## 1. The Orbital Carrier "Bastion-Deck" — a hangar in the sky

*A space carrier that spawns its own fighter swarm and costs no extra lift per fighter.*

**Player sees and does:** Build the carrier at a Space Station. It parks in the exosphere trailing a cloud of tiny strike craft. One button, no orders: the wing hunts anything above the stratosphere, refills itself and returns to the deck by itself.

**Mechanic and numbers:** IC 900, MP 20, 30s build, HP 1,400, armor 14, lift 10 (a Station gives 8, so Orbital Command is effectively required). Each deck holds a wing of 12 "Dart" craft (HP 20, rail dmg 18, speed 45). They are free to refill (3 IC each, regrown at 1 every 2s), and bodies are drawn in a single swarm entity (the drone-swarm pattern, 48 bodies per unit). Volume scale: 10 carriers means 120 fighters on one lift bill of 100. Carriers also take the first-ever **Orbital Carrier Aura**: +10% fire rate to orbital hulls in 600 px. It stacks, "only limited by your money".

**Enemy answer:** Fear reads "orbital air" and the fleet fields **Flak Lattice hulls** (new escort frigates with a dense point-defence bubble that eats Darts one by one) plus **Hunter-Killer Wasps** that go for carrier decks specifically. The Flagship's interception budget (v4.4) already saturates; a carrier wing is a saturating force.

**Research gate and attachment:** `orbitalcmd` plus `particlebeam`, unlocked from the Space Station card (like `ostrikefighter`'s `bReq: 'spacestation'`).

**Science:** Real. Carrier-based spacecraft concepts (X-37B-style recoverable craft) plus swarm-launch logic.

**Code hooks:** `ostrikefighter`/`fighterAI` (3836); the swarm entity from v3.103.0 drones; `orbCapUsed()` (4443) for lift accounting.

**Size:** L, TM1 (reuses the swarm entity and `fighterAI`).

**Why it's fun:** Orbit finally has a volume play: a sky full of tiny craft pouring off a deck.

---

## 2. Prize Crews — boarding as an automatic hull-steal

*Disabled enemy hulls are towed in and flipped to our side by a standing crew pool.*

**Player sees and does:** You research it once and set one standing choice: "Capture or Kill" (default Capture). Any enemy hull that falls below 15% HP in orbit or low air is boarded by pods fired from your Stations and Carriers, and a few seconds later it flies under our colours.

**Mechanic and numbers:** Boarding pods are free ammunition drawn from a **Marine Pool** (1 MP per pod, regen 0.5/s per Station, banked up to 60 per Station). Each pod stuns the hull for 3s. A hull of HP H needs `H/600` pods. The captured hull joins as a **converted unit at 70% quality**, off the army cap (the same logic as ally hires) and with no lift cost. Large hulls (bombarders, Hive, Leviathan) are valid targets, and the Flagship itself is boardable once its shield is gone. Scales with volume: 10 Stations is 600 pods banked, so a whole wave of cripples flips at once. A captured hull flashes a society tag, and a captured Sovereign gives +10 stability, same as a boss kill (line 489).

**Enemy answer:** Fear gains a **Scuttle Charge**: damaged hulls self-destruct on a 4-second timer unless a **Boarder Screen** escort (drone pickets) is alive, which means they still die, but you lose the hull. A scuttled Flagship can cause blast damage. The cost is a visible Fear tag: the Alarm Panel says "THE FLEET SCUTTLES ITS WOUNDED".

**Research gate and attachment:** New node `boarding` on the SPACE branch (after `orbitalcmd`), with `robotics` as a prerequisite.

**Science:** Real in concept (opposed boarding). Pods use the same mass-driver launch as the Long Gun. The ownership flip is SCI-FI: alien hulls run a hackable autodrone core, which the 4.x **ECM Hijacker** already implies.

**Code hooks:** `b.captured` (4345) shows how ownership flips; ECM hijack odds (manual line 813); `spawnEnemy` entity flags.

**Size:** M, TM1.

**Why it's fun:** The best moment in the game becomes watching a bombarder turn around and fire on its own fleet.

---

## 3. The Interdiction Net — kill the drop before it falls

*A standing orbital patrol that engages re-entry hulls during their slow fall.*

**Player sees and does:** You pick one standing posture on the Space tab: **GUARD** (stay above our cities), **INTERDICT** (hunt re-entry corridors) or **FREE HUNT**. Under INTERDICT, your orbital hulls station themselves at the forecast drop corridors and shred the re-entry hulls as they light up, before any ground troops land.

**Mechanic and numbers:** Reuses the **Drop Forecast** (v4.x) to pick corridors. Re-entry hulls are `e.reentry` and slow; interdiction hulls get **×2 damage and ignore armor on re-entry targets** for the first 12s of the fall (the heat shield is open). Orbital Pickets (`opicket`) become **Net nodes**: three Pickets in range link into a +30% net. Volume scale: kill ratio goes from roughly 20% (today, with AA alone) to a design target of 60% with 12 carriers on INTERDICT, and the skyfall `n` (capped 450) simply never lands intact. A captured-by-fall shock: killed drops explode high and pelt the lower sky with debris, a cheap shower of spall for AA to use.

**Enemy answer:** **Decoy Falls**: the fleet seeds cheap empty pods that soak INTERDICT attention (Fear 2+), and **Aerobrake Skiffs** that flatten their fall to halve the exposure window. They arrive earlier and with escorts, which means more of the sky is occupied. The Alarm Panel explains this plainly.

**Research gate and attachment:** `pointdefense` plus `orbitalcmd`, under the SPACE branch.

**Science:** Real. Boost-phase and mid-course interception logic; re-entry plasma opens a short blackout window.

**Code hooks:** `doSkyfall` (6670) and `G._corr`/`pickSkyCorridors`; `e.reentry` is used all over combat (e.g. 5618).

**Size:** M, TM1.

**Why it's fun:** You stop waiting for the drop and start winning it.

---

## 4. The L-Point Anchorage — off-map orbital bases as stats

*A fixed base at an Earth-Moon Lagrange point that exists only as numbers.*

**Player sees and does:** A new Megaproject in the PROJECTS tab. Commit once, build in sections, and an **ANCHORAGE** chip appears on the HUD with its level and its lift, fuel and hangar stats. The base is never drawn on the strip.

**Mechanic and numbers:** Three tiers, each a section: **Moon Quarry** (+15 IC/s, +6 rocket parts/min), **L1 Dock** (+40 lift, doubles carrier refill speed, orbital units return home in half the time), **L2 Citadel** (a second army of reserve hulls that refit instantly and auto-reinforce any orbital loss at 50% IC). Cost scales with tier (3,000, 9,000, 24,000 IC). Upkeep comes out of income only, never the bank. Because nothing exists on the map, it cannot be bombed directly, but the fleet can **cut the supply line**: kill the Space Stations and the stats go dark.

**Enemy answer:** **The Blockade**: a Fear hull class that sits between Earth and L1 and slashes anchorage stats by 5% per hull. You kill them to restore the base. It also costs the fleet escorts it would otherwise use on the surface.

**Research gate and attachment:** `spaceage` plus `orbitalcmd`; a Megaproject Ledger entry, like Aegis of Earth.

**Science:** Real. L1 and L2 are textbook staging points, and lunar regolith is a classic ISRU target.

**Code hooks:** Megaproject Ledger (project registry); `orbCap()` (4442) extended with an anchorage term; the `COMP` rocket-part flow.

**Size:** M, TM1 (stats only, no new map architecture).

**Why it's fun:** There is a place off-screen that you are proud of, and the fleet wants it gone.

---

## 5. Decapitation Wing — the Flagship strike group

*A standing assassin force that peels the Sovereign's shield and splits its battle group.*

**Player sees and does:** Pick one standing choice, **FLAGSHIP PRIORITY**. All carrier wings and Dreadnoughts divert to the Sovereign as soon as it is in range of our stations, ignoring chaff. Its shield goes first, then its hull.

**Mechanic and numbers:** Each unit under the order marks the Flagship with **Target Paint**; damage stacks as a "paint level" (+4% damage per paint source, up to +200%, no cap, scaled by volume). Antimatter Dreadnoughts (300 dmg, 1,400 range) hit shields at ×2. Against 9,000×t HP, armor 30 and a 3,000×t shield, we need roughly 40 Dreadnoughts or 10 carriers plus the Orbital Gun to win in a few minutes, which is a real fleet, not one unit. A kill ends the invasion's command layer: the rest of the fleet **loses coordination** (its "adapt" re-tasking stops, v4.0.1) and the withdrawal check triggers sooner (v4.6.0 rule: 15% of arrival size).

**Enemy answer:** **The Flagship falls back**: when paint level is high, Sovereign jumps to a new position behind a Prism Wall of shield carriers (the Walls row from Fear). It also launches a **Decoy Flagship** (empty hull, same art) that wastes your fire. Both are a visible Fear step.

**Research gate and attachment:** `antimatter` plus `orbitalcmd`.

**Science:** SCI-FI. Target Paint is a laser-designation and ballistic-targeting network, and the +% scaling comes from shared sensor fusion across the hulls.

**Code hooks:** `kind === 'carrier'` spawn (7107) and `e.lastHitT` shield regen in `updEnemies`; `flagshipFlakBurst` (10683) for the escort response; `dreadnought` (3911).

**Size:** S, TM1.

**Why it's fun:** The whole war has a head, and you can finally take it off.

---

## Hot take

Boarding (proposal 2) is the one the game wants most. Every other idea makes us stronger against the fleet. This one makes the fleet **our** strength, and it matches the tenet because our toys grow with the enemy's size instead of being capped. If we only ship one thing from this paper, I would make it the Prize Crews: the fleet arrives overwhelming, and ends the war as ours.
