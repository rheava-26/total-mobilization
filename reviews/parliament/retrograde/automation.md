# Seat 4: AUTOMATION. The Keeper's paper

*Keeper of the automation seat. All line numbers are `title.html` on this branch (14,804 lines). I read every cited line.*

I keep the machine branch: Automation, Robotics, Nanotechnology, Super-Heavy Ground Units (the War Walkers node) and Sky Fortresses. I also keep the drones, androids, Colossus and Nanofortress, the two shipyards the branch opens (Sky Dock, Grand Arsenal), and the buildings that feed them. This branch is where the President's love of scale lives: one click, a swarm of 48 bodies per order, and nobody touches it again. The swarm engine is the best thing here and it works. The rest is uneven. Three descriptions say things the code does not do. The Nanofortress strictly beats the ships of the shipyard built to hold it. Machines get no protection from the mutiny rule that the roadmap promised them.

Sources read: `RESEARCH` (4137-4141), `UNIT_DEFS` (3863-3873, 3895-3899), `UPGRADES.cdrone` (3928), `BUILD_DEFS` (4009-4085), `SQUAD_LOADOUT` (4585-4590), `queueUnit` (5251-5275), `updSwarmSupport` (10979-11011), `deriveWeight` (4421-4431), the economy tick (8102-8128, 8224-8231), `salvageRefund` (8789), `empMul` (7391), `detonatePlayerEmp` (9659-9662), the crisis block (8436-8444).

---

## THE AUDIT

### Research nodes

**1. Automation** (`RESEARCH.automation`, 4137, 60 IC, x1.6 at load by 4167). Gives +12% fire rate to everything (`g.mult.rof`) and unlocks Combat and Kamikaze Drones, the Assembly Line, Data Center, Mantle Forge.
- **Verdict: KEEP.** Fix the text only.
- **Why:** It is the cheap root, it opens the best mass mechanic in the game (the swarm), and every unit it names exists. The `eff` text omits the Mantle Tap (4009, `req: 'automation'`), the Deep-Ore Excavator (4067, `reqs: spaceage + automation`) and the Autonomous Plant chain. A player cannot discover three buildings from the node.
- **Change:** Add "Mantle Tap" to `blds` and the `eff` line. No numbers move.

**2. Robotics** (4138, 150 IC). Gives +15% damage and +12% armor globally and unlocks the Combat Android and the Battle-Droid Foundry.
- **Verdict: UPGRADE.**
- **Why:** Today it is a flat global stat node. It rewards you for owning robots you may never build. The roadmap promised "Robotics = immune machine army" (Fear section) and the code never did it. When a capitulation crisis fires, the mutiny pool is `G.units.filter(u => !u.d.builder)`, so drones, androids and Colossi mutiny exactly like conscripts (8441-8444). The Robotics event choice ("Guard drones escort", 1150) is dead because `EVENTS_LIVE = false` (1156).
- **Concrete change:** With Robotics researched, the mutiny pool excludes units where `d.mech || d.drone || d.elec || d.clone` (the same family flags as `UNIT_FAM`, 3993). Keep the +15% damage and +12% armor. The Robotics node text gains: "Machines never mutiny."
- **Enemy's answer:** The answer already exists. The ECM Hijacker steals 15% of a swarm's bodies every 6 s inside its field (`updSwarmSupport`, 10990-10996). Fear's `robotic` axis already doubles hijacker odds against mass machines (6987, `hijackMul = 2`). Add: a machine-dominant army also draws `jammer` weight 3 (currently 2). This makes machine armies safe from your own panic and exposed to the fleet's electronic war.

**3. Nanotechnology** (4139, 160 IC, `dang`, `sc: 5`). Gives +8% armor, +50% construction speed, buildings self-repair, and salvage IC from kills. It unlocks Autonomous Plant, Nanite Turret, Nanite Foundry.
- **Verdict: KEEP.**
- **Why:** Every promised effect is real. Construction speed is read at 8289 (`1 + G.mult.conspd + bmod().conspd`). Building repair is 5 HP/s flat at 8224. Salvage is 5 + 14% of enemy max HP, up to 400, at 8790 (against 3 + 6% without it). It pays for its permanent cap loss. Note for the player text: `dang` research cuts the stability CAP permanently (`G.dangCap += r.sc`, 5340), not as a recoverable unrest as CLAUDE.md says. The node costs -5 cap forever.
- **Change:** None. Do fix the CLAUDE.md claim.

**4. Super-Heavy Ground Units (the War Walkers node)** (4140, 300 IC). Gives +20% armor and +12% damage globally. It unlocks the Colossus Walker and the Grand Arsenal (five capital hulls).
- **Verdict: REWORK.**
- **Why:** It is two different things behind one node. The Colossus Walker is a 620 IC superweapon, and the Grand Arsenal holds five hulls up to 1,750 IC. The node name and the `eff` text speak of "Colossus Walker superweapon" and hide the Arsenal in the second sentence. The player sees a node that sounds like one unit.
- **Concrete change:** Rename the node "War Walkers" and write: "Unlocks the Colossus Walker and the Grand Arsenal." Move the five Arsenal hulls into the node text as a list. No stat change.

**5. Sky Fortresses** (4141, 380 IC, `dang`, `sc: 6`). Unlocks the Sky Dock, five sky warships and the Nanofortress Airship. Gives +30% IC and "faster repairs".
- **Verdict: REWORK.**
- **Why:** "Faster repairs" is false. The apply sets `g.regen = true` (4141), but Nanotech already set it (4139), and `G.regen` only repairs **buildings** at a flat 5 HP/s (8224). It does nothing for ships and nothing new at all. The +30% IC is real (`mult.econ`). The node bundles the Nanofortress, which is not a Sky Dock hull (see the Airship entry).
- **Concrete change:** Remove `g.regen = true` and the "faster repairs" words. Re-word: "+30% IC. Unlocks the Sky Dock and its capital ships." Move the Airship into the Dock (see unit 11).

### Units

**6. Combat Drone Squadron "cdrone"** (3863). Is a swarm of 3 bodies that grows to 48 (`SQUAD_LOADOUT.cdrone`, 4590: `swarm: true, nMax: 48`) for 230 IC, weight .35 per 3 bodies (`unitWeight`, 4432).
- **Verdict: KEEP.** Fix the description.
- **Why:** This is the swarm fantasy done right. One order merges into one entity with one brain (`bgEligible`, 4832), regrows bodies for IC near an Assembly Line (`updSwarmSupport`, 11001-11006), and has a real enemy answer in the ECM Hijacker. The `ds` says "one army-cap slot". That is stale: since v3.98 the cap is a weight budget (`deriveWeight`, 4425: `if (d.drone) return .35`) and a swarm weighs by live bodies.
- **Change:** `ds` becomes: "A swarm of 3 pilotless drones that grows to 48. Rearms at airbases. Regrows lost drones near an Assembly Line."
- **Tenet note:** Drones are exempt from hangar slots (`!d.drone`, 4450) but still carry 10 rockets (3863: `ammo: 10`; 4898) and fly home to rearm. That is automatic and costs no attention. See Missed chains.

**7. Heavy Drone "Hornet" (Fusion upgrade)** (`UPGRADES.cdrone`, 3928). Gives 60 HP bodies, 31 damage missiles, range 540.
- **Verdict: KEEP.** It is the proof that eras re-arm units.
- **Why:** It is one of two machine-line units that takes an era upgrade. Androids, Colossus and Kamikazes never do (see Missed chains). `kamikaze: false` in the override is dead data, because the base cdrone has no `kamikaze` flag at all.
- **Change:** Delete `kamikaze: false` (3928).

**8. Kamikaze Drones "kdrone"** (3864). 60 IC, 22 HP, 4 bodies per order, speed 340. They dive on the first target and do `dmg * 4` = 120 (10159).
- **Verdict: KEEP.**
- **Why:** Cheap, fast, readable, and a good use of the Assembly Line's +3 batch. The kill is one line (10159) that ignores armor tiers. They carry no ammo and need no airbase.
- **Change:** None.

**9. Combat Android** (3865). A 180 IC, 150 HP, armor 12 ground machine with a `tracer` gun (range 360, dmg 53).
- **Verdict: UPGRADE.**
- **Why:** It is the only mid-tier machine and it never changes. `UPGRADES` has no `android` key (keys list: cdrone, inf, tank, heavytank, aa, arty, mlrs, mammoth, hydra, landdread, mobilefortress, strikejet, bomber, heli, ships). So Plasma Weapons re-arms the rifleman, tank and gunship, and the android with the kinetic gun stays a tracer unit from minute 1 to minute 60. It is the Robotics flagship and the least visibly "researched" unit in the game.
- **Concrete change:** Add `android: { era: 'plasma', name: 'Plasma Android', weapon: 'plasball', dmg: 66, rate: 3.0, range: 420, hp: 190, ... }` (same shape as `inf`/`tank`). About +25% damage, +25% HP at the same 180 IC.
- **Enemy's answer:** Plasma bolts are stopped by shields and by plasma-family armor in the weapon matrix (v4.15, 5792 `KB_FAM`). The fleet's `strikewing` shield units are already weighted up against lasers and plasma-heavy grids (6985). No new enemy needed. This does not make the player's old army worthless, it improves it.

**10. Colossus Walker** (3866). 620 IC, 900 HP, armor 30, a `beam` cannon (range 680, dmg 90), `ceil .67`, speed 7, weight 5. Built at any ground factory and at the Droid Foundry.
- **Verdict: REWORK.**
- **Why:** The `ds` says "plus point-defense guns" and the unit has none. It has no `weapon2`, no `turrets`, and is not `capital`, so the free CIWS block (9993, `d.capital || d.domain === 'naval'`) skips it. It is also a lesser copy of the War Colossus (1,750 IC, 2,800 HP, armor 36, shield 700, plasarc plus missiles) built from the same node. The fleet's own boss "Land Leviathan" pairs a siege gun with a rotary AA gun (7094: `weapon2: 'rotary', wpn2Air: true`). The Colossus should mirror that.
- **Concrete change:** Add `weapon2: 'rotary', dmg2: 16, rate2: .8, range2: 620, wpn2Air: true, ceil2: .56` (the Leviathan's gun, 7094). It then does what the `ds` already says.
- **Enemy's answer:** The beam is a laser (laser family). The fleet already adapts: Fear's laser axis makes shielded strikewings that kinetic and laser fire cannot touch (6985). The rotary gun is range 620 and reaches only `ceil .56`, so the Hive's stratosphere bombers and the Annihilator stay out of reach.

**11. Nanofortress Airship** (3867). 700 IC, 3,000 HP, armor 30, a 700-point shield, five AA turrets, a 242-damage rocket (range 760), weight 7, speed 22, no upkeep.
- **Verdict: REWORK.**
- **Why:** Two problems. First, `ds` says "Self-repairing" and the def has no `regen` flag (the only flag that heals a unit by itself is `u.d.regen` at 9952, and the Nanoforge Carrier has it at 3873). Only the Shapeshifter research (`G.allRegen`) would heal it. Second, it strictly beats every ship the Sky Dock builds: it has 3,000 HP at 700 IC and 0 upkeep, while the Sky Railgun Ship is 820 IC for 2,600 HP and 8 IC/s upkeep, and the Nanoforge Carrier is 1,050 IC for 2,400 HP and 12 IC/s upkeep. A player never needs the Dock. It also takes a hangar slot (4450: it is air, not drone, not capital) while the Dock's ships take none.
- **Concrete change:** Make it a Dock hull: `capital: true, facKey: 'skydock', upkeep: 10`, add to `skydock.prodList` (4015), remove the line `req: 'airfortress'` from its own gate (it keeps the node's gate through the Dock). Add `regen: true` (3% max HP/s, 90 HP/s at 3,000 HP) so the `ds` is true. Net: it pays 10 IC/s like its peers.
- **Enemy's answer:** Upkeep is an income cost, not a cap (CLAUDE.md: upkeep lowers income and never drains the bank). The fleet's counter to big sky hulls is already in the Annihilator beam and the bulwark platform, and the Fear 'aa' axis weights `bulwark` 2.5 (6986).

**12. Sky Patrol Ship, Sky Destroyer, Sky Missile Cruiser, Sky Railgun Ship, Nanoforge Carrier** (3869-3873). Are the five sky capital ships (300 to 1,050 IC, 2 to 12 IC/s upkeep).
- **Verdict: KEEP** the line; UPGRADE gets covered by item 11.
- **Why:** They have a real ladder (patrol, escort, standoff missiles, spinal rail, carrier flagship). They have shield plus turrets plus upkeep. They are specialised. The Nanoforge self-repairs (3873: `regen: true`) and has a carrier hangar. The problem is that the Nanofortress outclasses them, which item 11 fixes.
- **Change:** None to the ships.

**13. Land Dreadnought, Grand Battleship, Super Carrier, War Colossus, Mobile Command Fortress** (3895-3899). Are the five Grand Arsenal hulls (1,300 to 1,750 IC, upkeep 12 to 17). These overlap with the `ground` and `airsea` seats, so I only cover what this node causes.
- **Verdict: KEEP.**
- **Why:** The ladder works. Shield, main gun, secondary, free CIWS. One real fault: the Arsenal `ds` says "No army cap" (4021) and that is false since v3.98. They weigh 4 to 6 (`deriveWeight`, 4422) against the weighted `armyCap()` (4433), and `queueUnit` rejects them at the cap (5257).
- **Change:** `ds` becomes: "Heaviest dry-dock and foundry. Builds the Land Dreadnought, Grand Battleship, Super Carrier, War Colossus and Mobile Command Fortress. Each hull has heavy upkeep."

### Buildings

**14. Automated Assembly Line** (`droneassembly`, 4070). 240 IC. Gives drone batch +3 per order, drone build -60%, mechanical build -40%, construction +30% sitewide, and a guardian drone. Nearby swarms regrow bodies for IC.
- **Verdict: KEEP.** This is the best building in the domain.
- **Why:** It is the one-button law in a box: more of these means bigger orders with no extra clicks (`queueUnit`, 5254: `grp += bm.droneBatch`). It stacks with no cap (the President's ruling). The floors are sane (5270 `Math.max(.2, ...)`, 5271 `Math.max(.3, ...)`). Two facts hurt it. A batch that would pass the weighted cap is refused outright (5257), so at the cap edge a stack of 5 Lines turns every order into a "cap reached" toast, instead of filling what fits. And the regrowth bill (IC only, see item 25) is silent.
- **Concrete change:** When the batch is too big, queue what fits: `grp = floor((armyCap - combatWeight - queuedWeight) / defWeight(d))`. One-Button friendly. No power is added.

**15. Data Center** (`datacenter`, 4071). 280 IC plus 200 MP. Drone orders cost 0 manpower, research is +40% faster, a guardian drone. Buildings within 400 px survive your own EMP strike (9662), and blackout zones are weaker (7401).
- **Verdict: UPGRADE.**
- **Why:** Good and strange. `resSpd` stacks additively with labs (5297: `1 + .14 * labs + resSpd`), so 10 Data Centers is +400% research speed. That is the intended "limited only by money." But research needs influence, not time: with income capped by influence, faster research barely helps. The EMP shelter is real but never mentioned in the `ds`.
- **Concrete change:** Add the EMP clause to the `ds`. Add the chain: a Data Center is a drone rearm point (see Missed chains).
- **Enemy's answer:** None needed, it is a logistics change.

**16. Mantle Forge** (`mantleforge`, 4082). 320 IC. Gives +10 IC income, mech cost -30% (stacking, floor 10%, 4469), and -0.5 stability cap points x14 = **-7 cap per Forge** (13289). It auto-buries.
- **Verdict: KEEP.**
- **Why:** It is a real price: income and cheap machines for stability. It scales with volume and the cost is honest. `ds` says "lowers your stability cap" and it does.
- **Change:** Show the number: "-7 stability cap each."

**17. Mantle Tap** (`mantletap`, 4009). 340 IC, buried 3 levels deep, 9 IC and 12 IC if at the deepest level (8104: `abyssIc` only at `ugLvl >= 3`). Cannot be reached by busters, rods or tunnel assault.
- **Verdict: KEEP.** The `ds` ("Gives 12 IC per second") is true only at depth 3, and it auto-buries to depth 3 (`autoBury: 3`), so it is true.
- **Change:** Add it to the Automation node text (item 1).

**18. Deep-Ore Excavator** (`deepore`, 4067). 360 IC, +14 IC, mech cost -15%, and `autoFast`: Autonomous Plants speed up and switch to androids.
- **Verdict: UPGRADE** (text fix, plus one chain).
- **Why:** `ds` says "Autonomous Plants nanofabricate 70% faster." The code sets the interval to `spawnEvery * .3` (8231), which is **3.3 times** the rate, not 70% more. See item 20 for what that does.
- **Change:** `ds`: "+14 IC. Mech cost -15%. Autonomous Plants build an android every 4.8 s." The excavator's research gate sits in `reqs` and nowhere on the tree: the node text should say Space Age plus Automation.

**19. Battle-Droid Foundry** (`droidfoundry`, 4074). 320 IC. A production building listing androids, cyborgs and Colossi; a free android guardian; "cuts global manpower -12%".
- **Verdict: REWORK.**
- **Why:** It has no purpose. The Factory already builds androids and Colossi (the plain factory lists every ground unit of its domain: `prodListFor`, 5279), so the Foundry's list adds nothing. The "-12% global manpower" is false: `mpAll` only cuts the manpower cost of **unit orders** (5261: `Math.max(.1, 1 - mpAll)`), not the manpower pool. Cloning Facility has the same `mpAll` (4066).
- **Concrete change:** Give it the mech version of the Assembly Line: `gmod: { mechBatch: 2, mpAll: .12 }`. Each Foundry adds +2 mech units to every order of androids and Colossi (a new `grp += bm.mechBatch` line next to 5254). Fix the `ds`: "Android and Colossus orders come in larger batches. Unit manpower costs -12%."
- **Enemy's answer:** Ground masses meet the fleet's existing ground counters (pelter, earthbreaker, rods); Fear's `robotic` axis (7252) counts androids and sends jammers (6987).

**20. Autonomous Plant** (`autofactory`, 4061). 260 IC. Gives +6 IC and a free shock trooper every 16 s, forever. With a Deep-Ore Excavator it gives a free android every 4.8 s.
- **Verdict: REWORK.**
- **Why:** This is the one place the branch hands out units with no cost (8231: `spawnUnit` with only the army-cap check, no IC, no MP). A Deep-Ore plant makes 180 IC of android every 4.8 s, about 37 IC/s of free value from a 260 IC building. The shock trooper def says `req: 'biotech'` (3900), but the spawn path checks only the weight cap (8231) and `spawnUnit` (4885) does not check research, so a plant spawns it without Biotech. The roadmap asked for it to be rethought (ROADMAP 845: "remove it/rework it? perhaps do stuff with nanofabrication").
- **Concrete change:** Make it a real nanofabricator: each spawn draws IC from income. Charge 35% of `unitCost` (about 63 IC per android, 21 per shock trooper), skip the spawn if IC is short. The unit key becomes `android` once Robotics is researched, `shock` only if Biotech is. This is a real cost (income), not a cap, and keeps the building as a "set and forget" press.
- **Enemy's answer:** None is needed: it is a cost, not a buff.
- **Evidence for this nerf-in-part:** the tenet says nerf only when blatant. It is: a free infinite unit source with no input, found nowhere else in the game.

**21. Nanite Turret** (`naniteturret`, 4063). 170 IC defensive gun, smart round, range 660, damage 18 each, `ceil .58`. The round latches and does damage over time (`smartDot`, 10748).
- **Verdict: KEEP.**
- **Why:** A clean specialist: chews armor and shields (5529, 8508). It is the Nanotech anti-heavy answer and costs less than a Plasma Turret (220 IC, 4062).
- **Change:** None.

**22. Nanite Foundry** (`nanitefoundry`, 4085). 300 IC. Heals units in 240 px (7 HP/s), construction +60%, a smart-round gun.
- **Verdict: KEEP.**
- **Why:** The `conspd .6` stacks with Nanotech's +50% and the Assembly Line's +30%, so building speed is limited only by money (the President's ruling). The aura heals 7 HP/s flat, which is small against a 2,400 HP hull (0.3%/s). It is a small-unit healer.
- **Change:** None.

**23. Sky Dock** (`skydock`, 4015). 440 IC. Builds the five sky capital ships, +0.4 alloy/s.
- **Verdict: KEEP** after item 11 gives it the Airship.
- **Why:** It is the only yard for sky hulls and "draws no air command" is true (4450 `!u.d.capital`).

**24. Grand Arsenal** (`grandarsenal`, 4021). 450 IC. Builds the five Arsenal hulls.
- **Verdict: KEEP.** Fix the `ds` (item 13).

### Systems

**25. Drone swarm engine** (`spawnSquad`, `updSwarmSupport`, 10979-11011). Merges drones within 260 px, regrows, jams, hijacks.
- **Verdict: KEEP.** It works and scales; do not touch. One honest cost: regrowth is `ic / 3` per body every 4 s per swarm (11001), which is invisible to the player. A 48-body swarm regrowing lost bodies drains 77 IC per 4 s per swarm with no feed on screen.
- **Change:** Show the regrowth bill in the swarm's stat card (the card already prints `swarmTxt`, 12403).

**26. Salvage** (`salvageRefund`, 8789). 3 + 6% of enemy max HP, or 5 + 14% with Nanotech, cap 400, Salvage Yard x1.5.
- **Verdict: KEEP.** Real, readable, and chains with the Salvage Yard.

**27. Machine army as a family** (`UNIT_FAM`, 3988; `isMechanical`, 5173). The family flags drive cost (4469), build time (5271) and the Fear `robotic` axis (7252).
- **Verdict: UPGRADE** through Robotics (item 2).

---

## DEAD WEIGHT

1. **Robotics event choice** (1150, 1135). Costs 200 IC and 3% stability for "Guard drones escort" with no benefit coded, and the whole engine is off (`EVENTS_LIVE = false`, 1156). It is a cost with no reward. When the event engine goes live, wire it to the mutiny immunity above, or remove it.
2. **`society('machine')`** (4175). The sky and tint exist, and no research or event ever calls `society('machine')` (the only calls I found set dystopia or verdant). The machine society is dead art. Robotics should call it.
3. **`g.regen = true` in Sky Fortresses** (4141). A no-op repeat of Nanotech's.
4. **`kamikaze: false` in the Hornet override** (3928). No base flag to override.
5. **`isMechanical`** (5173). The comment says "NO LONGER CALLED for cap purposes", but it still drives build time (5271) and the comment at 4421 says so. Keep it, but its comment is stale.
6. **The Autonomous Plant's `shock` default** (4061). It makes a Biotech unit without Biotech.

## BROKEN OR INVISIBLE

| Claim | What the code does | Line |
|---|---|---|
| Nanofortress: "Self-repairing" | No `regen` flag; nothing heals it | 3867, 9952 |
| Colossus: "plus point-defense guns" | No secondary weapon; capital CIWS skips it | 3866, 9993 |
| Sky Fortresses: "faster repairs" | Repeat of Nanotech's building-only repair | 4141, 8224 |
| Deep-Ore: "70% faster" | Spawn interval x0.3 = 3.3x the rate | 4067, 8231 |
| Droid Foundry: "cuts global manpower -12%" | Cuts unit-order manpower cost only | 4074, 5261 |
| Combat Drone: "one army-cap slot" | Weight .35 per 3 bodies, grows with bodies | 3863, 4432 |
| Grand Arsenal: "No army cap" | Hulls weigh 4-6 and are refused at the cap | 4021, 5257 |
| Nanotech: unrest "recoverable" (CLAUDE.md) | Permanent cap loss, `G.dangCap` | 5340 |
| Drone regrowth cost | Silent IC drain, 77 IC per body per 4 s | 11001 |
| Data Center EMP shelter | Real, but the `ds` never says so | 9662 |

## MISSED CHAINS

1. **Robotics x Crisis.** Machines should never mutiny (item 2). The roadmap's Fear section already says "mechanical units are immune" and the code never did it.
2. **Data Center / Assembly Line x Drone rearm.** Drones need an airbase to reload (`currentBase`, 5148; `limitAmmo`, 4898). A Data Center or Assembly Line should be a drone rearm pad inside 420 px (the swarm regrow radius, 10978). That makes the drone economy one place and one click, and it connects two buildings that never talk.
3. **Plasma x Android.** Plasma Weapons never re-arm the android (item 9).
4. **Nanotech x Superhumans/Shapeshifters.** Shapeshifter research needs Nanotech (4153) and then gives every unit regen (`G.allRegen`, 4.5%/s, 9952). A Nanofortress then regenerates about 135 HP/s with no Dock. The roadmap's Society Inspector already flagged that as OP; the Airship `regen: true` change above would let the two stack on a 3,000 HP hull. I flag it, I do not rule on it.
5. **Spinning Ring, the Fleet Will Return, drone pilots** (HELD). When drone pilots arrive, the cdrone's `ammo`/RTB loop (4898) is the hook. I propose nothing.
6. **v4.17 Projects / v4.18 Desperation.** The Megaproject Ledger will want a "Sky Fortress" and a "Walker" project: the Dock and Arsenal are the natural homes. The planned Overload and Scorch building orders should treat the Assembly Line as a target for "Overload" (a one-time mass order). Compliance Field would collide with Data Center's EMP shelter; decide which wins before both ship.

---

## THE KEEPER'S TOP 5

1. **Make the Nanofortress a Sky Dock hull** (item 11). It beats every Dock ship on cost, HP and upkeep, so the shipyard and five hulls have no reason to exist, and its description lies about self-repair. Add `capital`, `facKey: 'skydock'`, upkeep 10, and a real `regen`.
2. **Charge the Autonomous Plant** (item 20). It is the only free-unit tap in the game: 180 IC of android every 4.8 s with a Deep-Ore Excavator, no IC, no MP. Draw 35% of the unit cost from income. Roadmap line 845 already asked for this rethink.
3. **Make machines mutiny-proof through Robotics** (item 2). The promised "robot army ignores morale" is false (8441-8444), `society('machine')` is dead art (4175), and the Robotics event is dead (1156). One filter on the mutiny pool and one `society('machine')` call fix three problems and give the node an identity.
4. **Give the Colossus the guns its text promises, and give the Android its plasma re-arm** (items 9, 10). Both machine ground units have `ds` text or tech-era behaviour the code never delivers. A rotary AA gun on the Colossus (copied from the Leviathan) and a plasma override on the Android finish the branch's identity.
5. **Fix the Battle-Droid Foundry** (item 19) as the mech Assembly Line: `mechBatch +2`, so androids and Colossi get the same one-button mass order that makes drones fun. As it stands it does what the Factory does, and its description is wrong.

*Also fix in one pass: the five false descriptions in the Broken table, the missing Mantle Tap and Deep-Ore text on the Automation node, and the stale CLAUDE.md line on recoverable research unrest.*
