# Seat 4: AUTOMATION. The Clerk's register

The automation seat covers the machine branch: Automation, Robotics, Nanotech, War Walkers, Sky Fortresses, the drones, androids, Colossus, Nanofortress, the Sky Dock, the Grand Arsenal and the buildings that feed them. The Keeper audited 27 items. The Adversary re-checked the Keeper's code claims line by line. The Keeper proposed 11 verdicts other than KEEP, and 8 KEEP items carry a text or small change. Most of the Keeper's false text stands. The two largest proposals do not: the Autonomous Plant charge and the Nanofortress move to the Dock.

**The three changes that matter most:**
1. **Autonomous Plant spawns need their research.** Plants make androids without Robotics and shock troopers without Biotech. Both sides agree this is a bug. The Keeper's IC charge is contested.
2. **Nanofortress text and its ammo limit.** "Self-repairing" is false. The 8-rocket magazine is the likely reason nobody builds it. The Dock move is contested.
3. **Robotics mutiny immunity waits for v4.18.** The code it patches is being replaced by Total War, and the proposed filter frees the wrong units.

---

## The register

- [ ] **Nanofortress Airship: REWORK**
  Makes the Nanofortress a Sky Dock hull that repairs itself at 3% of its HP per second.
  - Keeper: `capital: true`, `facKey: 'skydock'`, upkeep 10, add to the Dock list (4015), `regen: true` (90 HP/s at 3,000 HP). Pays 10 IC/s like its Dock peers.
  - **CONTESTED.** Reject as written. The move is a hidden buff: it removes the 8-rocket magazine and the RTB trip (4898), the hangar slot (4450) and adds free CIWS (9993) and 90 HP/s regen (9952). No enemy answer is named. Instead, drop "Self-repairing" (3867) and consider `ammo: 24`.
  - **FALSE CLAIM:** "strictly beats every Dock ship." The Sky Railgun Ship outranges it (range 1700 at 3872, against 760 at 3867), and the Nanoforge carries 8 plus 4 aircraft (3873).

- [ ] **Autonomous Plant: REWORK**
  Plants stop making androids and shock troopers that the player has not researched.
  - Keeper: each spawn draws 35% of the unit cost from income (about 63 IC per android, 21 per shock trooper), and is skipped when IC is short.
  - **CONTESTED.** Keep the spawn free and fix the gate. Free units already exist elsewhere: garrison spawns (`spawnGarrison`, 4560, 5205). The one-rate arithmetic is not proof of blatant overpower. The Plant stops at the army cap (8231). Charging it adds hidden IC draws the player must watch.
  - **Agreed by both:** the spawn at 8231 picks `android` whenever Deep-Ore is up, with no Robotics check, and `shock` by default with no Biotech check. Gate `key` on research: android only with Robotics, shock only with Biotech, otherwise infantry.
  - **FALSE CLAIM:** "found nowhere else." Also the roadmap note is ROADMAP.md line 863, not 845.

- [ ] **Robotics: UPGRADE**
  Mechanical units stop mutinying in a crisis, and machine armies draw more electronic war.
  - Keeper: the mutiny pool (8441) excludes `d.mech || d.drone || d.elec || d.clone`. Jammer weight rises from 2 to 3 for machine-heavy armies. Call `society('machine')` (4175). Keep +15% damage and +12% armor.
  - **CONTESTED.** Defer the immunity to the v4.18 Total War desertion rule (ROADMAP 529, 533), with the filter `d.mech && !d.bio` plus `d.drone`. The Keeper's filter is wrong, because the family flags (UNIT_FAM, 3988) also cover Titans, clones, cyborgs and shapeshifters. Keep `society('machine')` as a question for the President, since it repaints the sky for the whole run.
  - **FALSE CLAIM:** "the ECM Hijacker answers androids." `updSwarmSupport` (10979-11011) only acts on `u.swarm` units. Androids and Colossi are not swarms.
  - Dead option: the Robotics event choice (1150) is off while `EVENTS_LIVE = false` (1156).

- [ ] **Colossus Walker: REWORK**
  The Colossus gets a rotary gun that can shoot down aircraft, as its text already claims.
  - Keeper: add `weapon2: 'rotary'`, `dmg2: 16`, `rate2: .8`, `range2: 620`, `wpn2Air: true`, `ceil2: .56`, copied from the Land Leviathan (7094). The beam is laser family, and the Fear laser axis already counters it (6985).
  - **CONTESTED on the enemy answer.** Accept it as a restoration of promised text, not a power change. The rotary does not widen reach: the beam already has `ceil .67` (3866), higher than the rotary's `.56`. The Hive hold is `STRATO_Y() - 18` (7093), which neither gun changes.

- [ ] **Combat Android: UPGRADE**
  Androids are re-armed with plasma in the Plasma Weapons era, like the rifleman and the tank.
  - Keeper: add `android: { era: 'plasma', name: 'Plasma Android', weapon: 'plasball', dmg: 66, rate: 3.0, range: 420, hp: 190 }` to `UPGRADES`, same shape as `inf` and `tank`. About +25% damage and HP at the same 180 IC.
  - **CONTESTED on the enemy answer only.** The Adversary backs the upgrade. `KB_FAM` (5792) is a damage label, not a plasma armor rule. Name the real counters: the Fear laser and robotic axes (6985-6987) and ground counters. State the plasma damage once, in the `ds`.

- [ ] **Battle-Droid Foundry: REWORK**
  Android and Colossus orders come in larger batches, and unit manpower costs 12% less.
  - Keeper: `gmod: { mechBatch: 2, mpAll: .12 }`, and add `grp += bm.mechBatch` next to 5254. Enemy answer: the existing ground counters (pelter, earthbreaker, rods) and the Fear robotic axis (7252).
  - **CONTESTED.** Merge it into the Factory. The Factory list already holds these units (5279). `facsFor` (12163) already counts the Foundry as a factory, so it adds to the 9% factory discount (4466). A batch bonus would stack a buff on a near-duplicate. If the President keeps it, name the enemy answer.

- [ ] **Automated Assembly Line: KEEP**
  A drone order that is too big fills what fits under the army cap, instead of being refused whole.
  - Keeper: in `queueUnit` (5257), set the batch to `floor((armyCap - combatWeight - queuedWeight) / defWeight(d))`. No power added.
  - Adversary: agrees, no objection. (touches held: army cap)

- [ ] **Data Center: UPGRADE**
  Data Centers also rearm drones, so drones stop flying back to an airbase.
  - Keeper: add the EMP shelter (9662) to the `ds`, and make the Data Center a drone rearm point inside 420 px.
  - **CONTESTED.** Text alone is not enough. Research is funded from influence draw-down, so faster research does not raise throughput, and the research bonus is invisible at normal income (5297). Either show the effect or lower the price. The rearm pad removes the airbase trip, so it is a buff. Name its answer (ECM jam fields, strikes on surface pads). It touches the drone pilots design. (touches held: drone pilots)

- [ ] **Drone swarm engine: KEEP**
  Swarm regrowth shows its IC price on the swarm card.
  - Keeper: show the per-body price in the swarm stat card (`swarmTxt`, 12403). Regrowth is `ic / 3` per body every 4 s (11001).
  - **FALSE CLAIM:** "invisible." A green ↻ prints over regrowing swarms (11630, 11678), and the card prints ↻ (12401). Only the IC amount is hidden. Show the price. Do not call the state invisible.

- [ ] **Sky Fortresses: REWORK**
  The node drops its false repair promise. The Sky Dock would also gain the Nanofortress.
  - Keeper: delete `g.regen = true` (4141) and the words "faster repairs". Re-word to "+30% IC. Unlocks the Sky Dock and its capital ships." Move the Airship into the Dock.
  - **CONTESTED on the Airship move only.** Move it only if the President wants that hull in the Dock, and then only with the Nanofortress changes above. The text fix stands.

- [ ] **War Walkers (Super-Heavy Ground Units): REWORK**
  The node names the Colossus and the Grand Arsenal's five hulls, with no stat change.
  - Keeper: rename the node "War Walkers" and list the five Arsenal hulls in its text (4140).
  - **CONTESTED on the rename.** Keep the current name, which fits the ground Arsenal. Fix the text only. Renaming is churn.

- [ ] **Deep-Ore Excavator: UPGRADE**
  The text gives the true rate of the Autonomous Plant android, and the node names its real prerequisites.
  - Keeper: `ds` becomes "+14 IC. Mech cost -15%. Autonomous Plants build an android every 4.8 s." The spawn interval is `spawnEvery * .3` (8231), which is 3.3 times the rate, not "70% faster". Node text: Space Age plus Automation (4067).
  - Adversary: the 4.8 s arithmetic is right. Add a caveat: spawns stop at the army cap, so the Plant is a bounded refill. The android spawn also needs the Robotics gate (see Autonomous Plant).

- [ ] **Mantle Forge: KEEP**
  The placement card shows the running total of stability cap lost, not only "-7 each."
  - Keeper: text "-7 stability cap each" (13289). The sum is right: 0.5 x 14 at the economy tick (8104).
  - Adversary: prosecuted. Ten Forges is -70 cap with no limit, and that scale is easy to miss. Line 13289 is the tooltip, not the tick.

- [ ] **Mantle Tap: KEEP**
  The placement card shows the income change at depth 3.
  - Keeper: add the Mantle Tap to the Automation node text (in Housekeeping).
  - Adversary: prosecuted. The player never sees 9 IC turn into 12 when the Tap buries itself (`abyssIc` at `ugLvl >= 3`, 8104). Show the number on the placement card.

- [ ] **Nanite Foundry: KEEP**
  The Foundry's heal scales with the size of the unit, not a flat amount.
  - Keeper: no change. The aura heals 7 HP/s flat, which is 0.3% per second on a 2,400 HP hull.
  - **CONTESTED.** Adversary: upgrade the heal to about 1% of max HP per second, so it matters for the large hulls the branch sells. Keep the Airship's regen out of the same aura.

---

## Housekeeping

- [ ] **Housekeeping: pure cleanup and false text (one tick for all)**
  - Automation node text: add the Mantle Tap, the Deep-Ore Excavator and the Autonomous Plant chain to `blds` and `eff` (RESEARCH.automation, 4137). No numbers move.
  - Hornet override: delete `kamikaze: false` (3928). There is no base flag to override.
  - Sky Fortresses: delete the no-op `g.regen = true` (4141), which repeats Nanotech.
  - Combat Drone text: replace "one army-cap slot" with the weight text (3863). Weight is .35 per 3 bodies (4432). (touches held: army cap)
  - Grand Arsenal text: replace "No army cap" (4021). Hulls weigh 4 to 6 and are refused at the cap (5257). (touches held: army cap)
  - Nanofortress text: drop "Self-repairing" (3867). Adversary agrees.
  - Stale comment: `isMechanical` (5173) says it is no longer called for cap purposes. It still drives build time (5271). Keep the function, fix the comment.
  - CLAUDE.md (not game code): Nanotech's unrest is a permanent stability cap loss (`G.dangCap`, 5340), not recoverable unrest. Fix the line.

## Missed items

- [ ] **Plasma Turret (4062):** never audited. It is the comparison target for the Nanite Turret.
- [ ] **Free garrison units:** Assembly Line (`garrison cdrone n:2`), Data Center (`n:1`) and Battle-Droid Foundry (`android n:1`) hand out free units at placement (4560). They weaken the Plant's "found nowhere else" argument.
- [ ] **Combat Drone batch rule:** the first order is one body (`grp: 1`), and each Assembly Line adds 3 (5254). The `ds` says "swarm of 3". Explain both together.
- [ ] **Full-swarm cap weight:** a 48-body swarm weighs 5.6 (4432). That is the true figure for the `ds`.
