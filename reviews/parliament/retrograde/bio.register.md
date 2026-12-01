# Seat 5: BIO. The Clerk's register

The Bio seat covers the Biotech-to-Titan branch, the Gene Facility and Cloning Facility, the Verdant society, and the stability and cap hooks these nodes use. The Keeper audited 19 items, and listed 5 dead-weight notes and 8 broken-or-invisible notes. The Keeper proposed 9 changes that are not KEEP, and 4 KEEP entries carry small edits or Adversary prosecution. The three changes that matter most are: turn Transhumanism into one standing world-changing choice (the Adversary keeps the direction but rejects the options); decide the clone's army weight and make it a swarm (HELD); and give the Superhuman Cadre a cost that keeps growing past the stability floor, through upkeep (the Adversary wants a headless test first). Two Keeper notes with no verdict, the Veteran Guard art (`3902`) and the Autonomous Plant's free Shock spawn that skips the Biotech gate (`4061`, `8231`), are not registered here; the Automation seat owns the spawn question.

---

## The register

- [ ] **Transhumanism: REWORK**
  Completing it still gives the whole army +20% damage and +20% armor, and it opens one standing doctrine choice instead of a one-time pop-up.
  Keeper's change: keep +20 damage and +20 armor (`4144`, `5748`, `5843`). Options, picked once: Volunteer Program (Cybernetic Legion costs -25% IC and manpower); Mandatory Augmentation (new Shock Troopers and Clones spawn with +40% HP through the `bioQual` hook at `4896`, and the cap loses 10); Decline (nothing changes). Fold the event at `1148` into this choice.
  Adversary: **FALSE CLAIM** that the player is told only "Unlocks the Cybernetic Legion". The effect line at `4144` states +20% armor and damage. **FALSE CLAIM** that Mandatory Augmentation reaches Infantry. Infantry is not bio (`3989-3991`) and `spawnSquad` (`4727`) never reads `bioQual`. **FALSE CLAIM** that `society('machine')` is a flavour. Space Age already writes it (`4128`), so anyone with Space Age gets nothing. **CONTESTED:** keep Volunteer, replace Mandatory with a Cyborg Draft (Cybernetic Legions train 2 per order, +1 manpower each) and make no society change. The `1148` event is `once` and fires only at `prepTimer <= 35` (`1140`), so most players never see it.

- [ ] **Clone Battalion: REWORK (touches held: army cap weight)**
  The clone becomes the cheap mass unit of the branch, and its weight on the army cap drops so ten clones no longer cost ten weight.
  Keeper's change: explicit `wt: .35` on `clone` (`3904`), so a squad of ten weighs 3.5. Card text: 34 HP, 9 damage a shot at 230 range, each clone weighs 0.35, costs and grow time fall with each Cloning Facility. Enemy answer: a 22-HP body dies to any hit, so area weapons (bombpods, pelters, earthbreakers, the Hive's bombs) answer it.
  Adversary: **FALSE CLAIM** that the clone matches a drone's weight. A drone body weighs about 0.117 (`.35 / 3` per body in a swarm, `4432`), so a clone at `.35` weighs three times a drone body. **FALSE CLAIM** that the clone "loses on every axis except manpower". HP per IC is a tie (34/28 against 70/60), and it loses only on damage per IC. **CONTESTED:** do not lower the weight. Make the Clone a swarm (`SQUAD_LOADOUT`, `swarm: true`, `4681`), because each clone is its own `G.units` entry and that is the perf risk. The enemy already counters bio mass (`7248`, `6988`), and that answer should be named. This is held for the cap design.

- [ ] **Superhuman Cadre: REWORK (cost shape and card text)**
  The cadre keeps its shield and beams, and its cost starts to scale with the number you field.
  Keeper's change: add `upkeep: 0.5` IC per second per cadre (existing path `8110`). Keep the -3% max stability per cadre (`8128`). Card text, 3 sentences: "Flying demigods in pairs. 220 HP and a 110-point shield recharging 8 a second, broken by explosives. Eye-beams hit 40 a shot at 600 range, up to the mesosphere. Each uses a hangar slot, costs 0.5 IC a second and lowers max stability by 3%." Enemy answer: explosive hits break the shield (`5838`). Everything else only drains it.
  Adversary: **FALSE CLAIM** that a cadre has "twice the dps" of a Falcon. A Falcon is a flight of three bodies (`4591`), about 30 dps, so the cadre is about 1.3 times that. **FALSE CLAIM** that a huge rail shot is wasted on the shield with no overflow. The lance path lets overflow through (`11185`). **CONTESTED:** the upkeep is a nerf with thin evidence. Run a headless fleet test first. The alternative is an influence-per-second cost, as in the original design (`-2 x superhumanCount`), which is a design call for the President. The hangar slot is already a real brake (`4450`).

- [ ] **Living Titan (Titan): UPGRADE**
  The Titan regenerates 3% of its max HP every second, so Gene Facility stacking matters on it.
  Keeper's change: `regen: true` on the Titan (`3907`), using the `d.regen` hook (`9952`). The Keeper's figure was 39 HP a second. At spawn the Titan fields at 858 HP (0.66 of 1,300, `4896`), so the real figure is about 26 HP a second, or about 35 after one Gene Facility. Enemy answer: burst damage from the Land Leviathan, the Bulwark's nukes, earthbreakers and orbital rods.
  Adversary: **FALSE CLAIM** that regeneration "only helps between fights". The heal at `9952` runs every frame and is not gated by combat. **FALSE CLAIM** that the 39 HP a second figure is right; it uses unscaled HP. **CONTESTED:** this is power creep with an invalid answer as written. Consider 2% a second, or regeneration that pauses for 3 seconds after a hit.

- [ ] **Verdant society: REWORK (touches held: Arm the Population, hook only)**
  Verdant is a sky tint today and nothing else. It should give manpower and regeneration.
  Keeper's change: while Verdant, each Housing Block gives +1 manpower a second on top of its +3 (`3997`), and bio units regenerate 1.5% of max HP a second (`9952`). The +4.5 cap from Superhumans stays. Enemy answer: the arrival event names Housing as a target (`1141`).
  Adversary: **FALSE CLAIM** that Housing is the real bunker-buster target. `busterScoreBase` (`9492`) scores Housing 26, against 72 for Gene and Cloning Facilities and 52 for DEF buildings. **CONTESTED:** do not gate on `G.society`. That single slot is overwritten by Space Age (`4128`), the dystopia event (`1147`) and any later `society()` write. Attach the bonus to the research, or give Verdant its own flag, and add a Verdant choice event through the existing `req: { society }` gate (`1123`). The half-rate regeneration adds nothing for any unit with 3% regeneration, because `max(h, ...)` at `9952` keeps only the largest value. Reject that part.

- [ ] **Superhumans: REWORK**
  The node unlocks the Cadre and sets Verdant. Its own bonus is +15% stability cap.
  Keeper's change: give Verdant a body (see the Verdant entry). Keep `mult.stab += .15`. Make the "Society -> Verdant" text true or remove it.
  Adversary: **FALSE CLAIM** that the chain buys "one unit and a sky tint" for about 2,360 influence. The chain also buys Space Age (`4128`), Fusion, the Shield Generator (`4157`) and Miniaturized Shielding (`4164`). For a Space-going player the marginal cost is 96 plus 512. **CONTESTED:** the same objection as the Verdant entry; the bonus must not hang on the shared society slot.

- [ ] **Superhuman stability shave: REWORK**
  Each cadre lowers max stability by 3%, but the cap never goes below 20 (`8128`). Past about 15 to 20 cadres the cost vanishes.
  Keeper's change: pair it with the cadre upkeep so the cost keeps scaling past the floor, and show the applied shave in the HUD.
  Adversary: **FALSE CLAIM** that the cap shave has no readout. The HUD appends `⚡−3N` with a tooltip (`13520`). The real defect is the reverse: after the floor the readout keeps climbing while the cost is not paid. Fix it to show the applied figure. The floor argument at `8128` holds.

- [ ] **Cloning Vats: UPGRADE (text only; touches held: army cap text)**
  The node stays, and its card shows the real numbers.
  Keeper's change: "+60% manpower income. +60 army cap. Permanently lowers max stability by 8%. Unlocks Clone Battalions and the Cloning Facility." The "+10 cap" text is six times too small, because `armyCap()` multiplies by 6 (`4433`).
  Adversary: **CONTESTED** on the label. Nothing about the node changes, so this is KEEP with a text edit. The real figures (+60 cap, -8% stability) are right. "+60 army cap" stays held until the cap design lands.

- [ ] **Cloning Facility: KEEP (small change; touches held: army cap text)**
  The facility stays. Each facility speeds clones further, so more facilities mean more volume.
  Keeper's change: `bt *= max(.3, 1 - .5 * bm.cloneFast)`, a floor of 30% (the same shape as `droneFast`, `5270`). Also remove the clone from `isMechanical` (`5271`) so `mechFast` does not stack on it.
  Adversary: **CONTESTED.** `mechFast` applies to clones through `isMechanical`, so build time falls to about 0.09 of base if both stack. Drop the clone clause in the same change. The card text "build twice as fast" will be wrong once the formula changes. "+48 army cap" stays held.

- [ ] **Transhuman event choice (`1148`): MERGE into the Transhumanism choice**
  The one-time pop-up becomes the standing doctrine choice on the Transhumanism node.
  Keeper's change: merge, as above.
  Adversary: agrees. It is `once` and fires at `prepTimer <= 35` (`1140`), so most players never see it.

- [ ] **Gene Facility: KEEP (buff row; no retroactive bonus)**
  The facility stays. Its +35% HP for bio units shows up on the stat card.
  Keeper's change: add a bio-quality row to the unit card, following the Shapeshifter regen row (`12331`). The Keeper also suggested applying the bonus to already-fielded units (pattern at `4919`).
  Adversary: **CONTESTED** on retroactive application. A free, permanent HP jump on fielded Titans and Cadres is an unpriced power gain, and a mid-fight jump. Show the bonus and apply it to new units only. Agrees on the buff row.

- [ ] **Cybernetic Legion: KEEP (text)**
  The Legion stays. Its card gets its numbers.
  Keeper's change: "Human minds in machine bodies. 230 HP, armor 16, 66 damage a shot at 400 range. Weighs 1.5 on the army cap." Weight is held.
  Adversary: agrees with KEEP. Prosecutes the paper's omission: the Cyborg is `['mech', 'bio']` (`3991`), so both `costMech` and `costBio` apply (`4469`), and `mechFast` applies through `isMechanical` (`5271`). The "11% more IC" comparison understates the real gap. Say that the discounts stack.

- [ ] **Tip text at `12645`: REWORK (touches held: Titan weight, army cap)**
  The tip tells the player that mechanical units do not count against the army cap. That has been false since the weighted cap.
  Keeper's change: remove it, or rewrite to "Drones weigh 0.35 of a unit on your army cap."
  Adversary: no dispute. Held until the cap design lands.

---

## Housekeeping

- [ ] **Bio housekeeping: dead flag and false text (one tick for all)**
  - `G.synOn: {}` (`4217`) is set and never read. The Systems seat confirms.
  - Biotechnology `eff` "+stability" becomes "+6% max stability" (`4143`).
  - Remove "(req Biotech)" from the Shock Trooper `ds` (`3900`).
  - Remove "(req Transhumanism)" from the Cyborg `ds` (`3903`).

---

## Missed items

- [ ] **Review: the enemy's adaptive counter to bio mass.** `scanEnemyIntel` counts every bio unit as infantry (`7248`). A bio-heavy army (over 20 units and 1.4 times the next element, `7258-7260`) shifts the fleet to gunships, bombers and pelters (`6988`). Every bio buff should name this answer.
- [ ] **Review: clones and Shock Troopers are single entries, not swarms.** Each clone is its own `G.units` entry. The Shock Trooper has no `SQUAD_LOADOUT` (`4589`), so six troopers make six AI thinks. Decide with the Clone change.
- [ ] **Review: the Cyborg pays two discounts and both stack.** `costMech` and `costBio` apply (`4469`), and `mechFast` applies through `isMechanical` (`5271`).
- [ ] **Review: society is one slot.** Space Age (`4128`), Superhumans (`4146`) and the dystopia event (`1147`) all write `G.society`, so any society bonus can be erased silently. The Systems seat decides.
- [ ] **Review: production discount floors.** `unitCost` gives up to a 78% factory discount, then facility discounts, floored at 8 IC (`4466`, `4470`). The IC comparisons in the Keeper's paper ignore this. The Economy seat decides.
- [ ] **Review: ally upgrades reuse bio keys.** `ALLY_UPGRADE.inf = ['shock']` (`9169`). Allied units are excluded from the cap (`5204`), so Shock stat changes also move allies.
- [ ] **Review: `lore_super` counts queued units.** It counts at queue time (`12179`), so queue-and-cancel earns it. Mention only.
- [ ] **Hook: the event gate already supports a Verdant choice.** `req: { society }` (`1123`) can carry a Verdant-only choice event, the cheapest real answer to "society states are a sky-colour change".
