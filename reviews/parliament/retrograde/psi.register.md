# Seat 6: `psi`: Clerk's register

The Psionics seat covers ten items: four research nodes, three units, the Psionic Relay, the Tractor Beam and the Mind-Forge strike. The Keeper proposed a change on all ten. Seven are verdicts other than KEEP, and three are KEEPs with edits. The Adversary agrees with only one of the ten (Telekinesis, as a KEEP). The three changes that matter most are: the Shapeshifter regeneration split, which the Adversary says is a nerf on stale proof and should be held; the Telekinetic Pylon Focus Beam, which the Adversary calls power creep and rejects; and the Relay Network, which the Adversary rejects in favour of a smaller Relay rework. Several of the Keeper's costs are sticker prices or wrong, so read every FALSE CLAIM line before ticking a buff.

---

- [ ] **Shapeshifters (research node): REWORK**
  Shapeshifters would heal the whole army 4.5% a second only inside a Relay or Nanite Foundry aura. Outside one, units would heal 1.5% a second and move at 1.3x speed instead of 1.6x.
  The change: `allRegen` (9952) becomes 4.5%/s inside the aura (radius 280) and 1.5%/s elsewhere. `infFast` (4877, 9965) becomes 1.3x outside an aura. The Keeper names the enemy answer as plasma Pelter and Earthbreaker fire plus heat-spall on the fleet. +15% armour and +15% damage stay.
  **CONTESTED.** The Adversary says HOLD: this is a nerf in disguise, because the node's headline (4153) promises self-regeneration for every unit. The proof run predates the weight cap (v3.98), the Matrix (v4.15) and the Undercut. The Adversary's alternative: run a fresh headless test, and if a flawless walk still happens, cut `infFast` first. The canon counter is thermal overload, built as a new enemy on the enemy seat.
  **FALSE CLAIM** on the heat-spall answer. Heat and spall run only on enemy targets (5805-5818), and `heatSpall` fires only for the kinetic family (5816-5817). Friendly shifters carry no heat, so this is a new system, not a toggle.
  (touches held: army cap, because the Keeper's claim that shifters sit on the army cap is also false; see the Shapeshifter unit entry)

- [ ] **Psi-Troopers: REWORK**
  Psi-Troopers would stop reaching orbit. They would fire at mesosphere height and gain one long-range bolt every 8 seconds.
  The change: `ceil: 0` (3908) becomes `ceil: .62`, the plasma default in `weaponCeil` (5120-5126). Add Psi Lash: one 132-damage bolt every 8 s at any altitude. Cost stays 150 IC, 10 MP, squad of 3. Point defence stays. The Keeper's enemy answer is that the orbital fleet keeps its exosphere privacy.
  **CONTESTED.** The Adversary says HOLD and drop the Lash. The 73% ground-kill finding came from a shifter-heavy army, so it does not prove the Trooper case. The Lash at volume puts orbital bolts back in, so the altitude puzzle is renamed, not restored. The Adversary's alternative: run Troopers alone through a headless wave test. If they are a large share of re-entry kills, strip `ceil: 0` and add nothing back.
  **FALSE CLAIM** on cost. The squad is not 150 IC. `grp: 3` (3908) and `cost = unitCost(d) * grp` (5262) make a squad cost 450 IC, so the per-IC gap to the Pylon is about 2x, not 6x.
  **FALSE CLAIM** on reach. Range is 520 (3908), while the Railgun Lance has range 1000 with `ceil: 0` (3803-3809). Only the altitude ceiling is unusual.
  Manual line 789 and the `weaponCeil` comment (5116-5119) both say psionic beams have no ceiling. Update both if this changes.

- [ ] **Psionic Relay: UPGRADE**
  Relays within 600 px of each other would link into one chain. Each link would add fire rate and aura radius to every member, and the link would show as a line.
  The change: +5% fire rate and +1 aura radius per link, with no cap. Cost stays 180 IC, 60 MP, 160 HP and -2 stability cap per Relay (4065). The enemy answer is a "Psionic Static" decoy that breaks a chain for 20 s.
  **CONTESTED.** The Adversary says REWORK, small, and rejects the Network. Auras add (`auraAt` 4404-4408; v3.90.0 at 529 and 844). Twenty linked Relays would give each overlapping unit about +2,260% fire rate, which is the stacking bug v3.90.0 fixed. The Relay is also dominated: an Ammunition Depot (4073) gives +25% fire rate in radius 260 for 160 IC, with no stability cost. The Adversary's alternative: delete the dead influence cost, fix the text, give the Relay's own aura bonus x2 for psi units only (Trooper, Pylon, Shapeshifter), and keep the EMP floor.
  **FALSE CLAIM** on influence. The Relay does not cost 2 influence a second. Its `inf: -2` (4065) is dead data, because the economy tick (8104) reads only `ic`, `mp`, `res` and `stab`. The only real cost is the stability cap, which floors at 20 (8128) and can be offset by Comms (3998) and Radar (4026).

- [ ] **Psionic Studies: REWORK**
  Psionic Studies would become the entry to a Psionic Network unlock, with a new decoy wave that jams unlinked Relays.
  The change: keep +4 influence per second and +8% fire rate, keep the permanent 5 stability cap (`sc 5`), and reword the stability line. The Keeper names a "Static Storm" decoy wave as the enemy answer.
  **CONTESTED.** The Adversary says KEEP, with a reword. The stability line is not false: +.15 stab is +4.5 cap (8128), and the permanent -5 (5340) shows in the detail panel (13384). Both numbers are real, so the Adversary wants both on screen: "+4.5% stability cap, -5% permanent." The Adversary also says the Network unlock fits a feature it argues against.
  **FALSE CLAIM** on cost. The node costs 112, not 70. Line 4167 multiplies every non-root cost by 1.6.

- [ ] **Mind-Forge (strike): KEEP**
  The Mind-Forge keeps its 3000 dps column, 90 IC, 12 s cooldown and 24 stability cost. The fleet gains a counter to it.
  The change: the Keeper proposes an "Orbital Laser Grid" wave. A carrier in range gets a 4 s reaction and drops a mirror screen that cuts the column radius to 70 px.
  **CONTESTED.** The Adversary says KEEP the lance but replace the counter. The beam is instant and lasts 2.5 s (9576), and `strikeEta` returns null for it (8881), so a 4 s reaction cannot happen. The Adversary's alternative: the fleet's screening phase hunts Antimatter Extractors (hp 110, armour 0, 4072). Extractors are the feed, so the brake is supply, not numbers.
  **FALSE CLAIM** on damage. `mfSlam` (8185, 10737) sets `e.hp = 0` on any airborne enemy in the column, bosses included. It is a kill, not 3000 dps. The 3000 dps applies to ground targets.
  **FALSE CLAIM** on uranium. The description says it drains a uranium core. `srReq: 'uranium'` (8848) only checks that a deposit is owned (`stratAvail`, 8856). `launchStrike` (8985-8994) spends IC, stability and antimatter only.

- [ ] **Telekinetic Pylon: UPGRADE**
  The Pylon would hit for 260 per shot instead of 154. Pylons within 600 px would share a Focus Beam that raises the damage the target takes.
  The change: damage 154 to 260 (`psibeam`, 3909). Focus Beam adds +10% damage taken per Pylon within 600 px, additive, capped at +60%. The Pylon stays the only psi unit with unlimited reach. Cost 560 IC and 300 HP stay. The Keeper's enemy answer is that the fleet hunts fixed defence with bunker-busters (Phase 1), and Focus Beam grids are prime decoys.
  **CONTESTED.** The Adversary says KEEP, with no stat change. This is +69% per shot. With the Focus Beam, two Pylons on one target do about 2.7x the old per-shot damage, which is the clearest power creep in the paper. The "+60% max" is a stacking cap, and brief rule 4 says no stacking caps. The Adversary's alternative: spend the effort on a visible beam and a first-sight card that tells the player what the Pylon is. The President asked for visibility, not numbers (roadmap 855).
  **FALSE CLAIM** on per-IC damage. The Keeper's "weakest per-IC damage dealer" uses the wrong squad cost. Per IC, Trooper is about 0.13 dps and Pylon about 0.06 dps (35 dps / 560 IC). The gap is 2x, not 6x.

- [ ] **Applied Psionics: UPGRADE**
  Psi-Troopers and Pylons would ignore the first hit of each enemy volley once every 6 seconds. The rest of the node stays.
  The change: a "Dangersense" rule with a 6 s cooldown per unit. It covers direct fire only, not area weapons or strikes. The node keeps +15% fire rate and +12% range and still unlocks Psi-Troopers. The Keeper says Earthbreaker and area weapons ignore it.
  **CONTESTED.** The Adversary says KEEP as is. The buff has no priced answer, and "area weapons ignore it" was never counted against real fleet damage. "Volley" has no definition in code, and hitscan `beamHit` (5617) resolves per beam, so it needs per-unit timers, which breaks the One-Button Law. Dangersense is Thermokinetic canon (roadmap 899-904), not psi.
  **FALSE CLAIM** on cost. The node costs 480 influence, not 300. The "worst price-for-payoff" argument depends on the wrong figure (4167).

- [ ] **Shapeshifter (unit): REWORK**
  Shapeshifter range would fall from 560 to 320 px. A latched Shapeshifter would deal 1.5x damage to its host.
  The change: `range` 560 to 320 (3910). Meld: damage x1.5 while latched. The latch itself (The Undercut, 9877-9892) stays exactly as it is. The Keeper names fast flankers and the Leviathan's siege range as the enemy answer.
  **CONTESTED.** The Adversary says keep the latch, set range to 400, and drop Meld. 320 sits barely above the dive reach `LATCH_R = 300` (9877), so the unit would lose its fire outside a latch. Meld raises damage on a state where direct fire cannot target the unit (5001), with no named answer.
  **FALSE CLAIM** on the enemy answer. The Leviathan cannot latch a shifter, because the latch excludes bosses (`e.boss`, 9888).
  **FALSE CLAIM** on army cap. Shapeshifters are not "on the army cap" through `crewed:true` (3910, 5173). The cap is a weight budget (`armyCap` 4433, `deriveWeight` 4423), and a shifter weighs 1.5. (touches held: army cap)

- [ ] **Tractor Beam: KEEP**
  The Tractor Beam keeps its drag, charge meter and targeting. Its description changes to match what it targets.
  The change: the Keeper proposes the description read "highest airborne enemies that have finished re-entry." The code skips `e.reentry` and `e.y >= TROPO_Y()` (10530).
  **CONTESTED.** The Adversary says keep the current text. Bombarders, pickets and shield carriers spawn with `reentry = false` (6882-6884), so "orbital" is accurate. The Adversary's alternative: keep the wording, and ask the President whether skipping re-entering ships is intended or a bug.
  **FALSE CLAIM** on bosses. The Keeper says the beam ignores boss hulls because it skips re-entry. The target loop (10530) has no boss check.
  Missed by the Keeper: every beam picks the same highest enemy (10530), so ten beams stack on one target. The Adversary's cheap fix is to skip enemies already tractored by another beam.

- [ ] **Telekinesis: KEEP**
  Telekinesis keeps its numbers. The buff panel would show every global bonus it gives.
  The change: text fix only. The Keeper says the node's +60% build speed, +25% range, +15% fire rate and +10 army cap are generous and should stay. (touches held: army cap)
  **Adversary agrees on KEEP but prosecutes it for legibility.** The buff panel (12331-12332) lists only Shapeshifter regen and speed. Add rows for the Telekinesis bonuses, so the player can see them.
  **FALSE CLAIM** on cost. The node costs 272, not 170. Line 4167 multiplies by 1.6.

---

## HOUSEKEEPING

- [ ] **Psi cleanup bundle (approve all with one tick):**
  - Delete the dead `inf: -2` from the Psionic Relay's econ block (4065). The economy tick never reads it (8104).
  - Remove the "uranium core" drain from the Mind-Forge description (8848). Uranium is a deposit check only (8856).
  - Delete the dead `FIRE_CTX.psi = b.key === 'psibeam'` assignment (10558). No building has that key. Routing the Pylon through it instead is a separate choice, listed under Missed items.
  - Reword the Psionic Studies stability line so it shows both numbers: "+4.5% stability cap, -5% permanent" (4149, 13384).
  - Add one sentence to the Psionic Relay description: its aura floors the EMP blackout at 85% (7400).

---

## MISSED ITEMS

- [ ] **Global stat stack:** the psi nodes together add +38% fire rate, +37% range, +15% damage, +15% armour, +60% build speed and +10 army cap to the whole army (4149-4153). The Keeper audited each node alone and never added them up. (touches held: army cap)
- [ ] **Real unit costs:** the Keeper used sticker prices. Each extra production building cuts unit cost by 9%, down to a 22% floor, and family discounts apply (`unitCost` 4465-4470). At ten factories a Trooper is about 33 IC.
- [ ] **Weight cap:** the army cap is a weight budget, `(12 + floor(MP/25) + capb + housing) x 6` (4433). Any unit-count argument needs this. (touches held: army cap)
- [ ] **Psi and bio cost link:** the Psi-Trooper and Shapeshifter are bio-tagged (UNIT_FAM 3991), so Gene Facility, Mantle Forge and Deep-Ore discounts apply (4469). A Shapeshifter can cost about 40% of sticker. The Keeper said nothing connects them, which is false.
- [ ] **Antimatter feed has no supply cap:** each Antimatter Extractor makes 1.2/s (4072, 8106). About fourteen sustain one Mind-Forge shot every 12 s.
- [ ] **v4.18 interplay:** "strikes cost no stability" (in flight) removes the Mind-Forge's 24-point brake. Stability Armour could also cancel the Relay's cap cost. Neither is chained in the Keeper's paper.
- [ ] **Dead psi wiring as a buff option:** routing the Pylon through `beamHit`'s 'psi' branch (5617) would make its damage true psionic x1, which shields do not stop. It needs an enemy answer for shielded units (strikewing, shield carriers).
- [ ] **Event hooks:** the "Persuade them to stay" choice (1149) and `EVT1.psionicsCapLoss` (1134) are dormant behind `EVENTS_LIVE = false` (1155). The Keeper calls them dead; the Adversary wants them kept until the events system is decided.
- [ ] **Hive Mind comment (4152):** the Keeper says delete it. The Adversary says keep it as a design warning. The Adversary also says the Keeper's "cost note" claim is false, because only this comment remains.
- [ ] **Fire Control:** Pylons are not on the Fire Control list (Bunker, Laser Tower, Orbital Gun, Mass Driver, Microrocket Battery, Particle Cannon), so no chain exists. Say so if asked.
- [ ] **Aegis of Earth name clash:** the v4.17 "pylons" probably means a shieldtech dome pylon (roadmap 519, 521), not the Telekinetic Pylon. Confirm and rename one of them.
