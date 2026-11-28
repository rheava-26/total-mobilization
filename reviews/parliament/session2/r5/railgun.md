# RAILGUN DIRECTORATE, Round Five (`railgun`)

## 1. Floor speech

*(The Director raps the gavel. The gavel stays on the table. He has learned.)*

Mr Speaker. The Inspector-General charges us with wanting too much. Guilty, and we ask that the record show the sensible kind of excess. We did not strike the Lance (our rail gun, built 282 times). We did not strike the Long Gun (a barrel that grows one section at a time). We struck what was ours to strike: our own half-rate for the slug, a wear meter on every gun, a volley bonus nobody asked for, and a manual trigger that no code reads. The Directorate admits its mistakes quickly and its fantasies slowly. The fleet will now have to answer us, and we have sent it a list.

## 2. Question Time

**DOCKET-15, The Power Grid (Energy-led; we co-sponsor)**
1. **Overdrive on the Mass-Driver Railway (a line of rail segments that boost each other), ×5.8.** DEFEND the Capacitor Bank overdrive on it. The bank is an aura, and address3 says aura stacking is intended and limited only by money. The Railway's own neighbour term is uncosted, so CONCEDE that it moves into `kinMul` with the count cached at build and destroy (the scan at L9120 is O(n²)). CONCEDE the enemy answer: four or more Railway segments inside Bank range raise their `busterScore` (L8125) to 100.
2. **"Defend 7,365 per hit?"** Defended as the ceiling of a packed row of eight segments with every multiplier on. The fleet's answer in point 1 is what bounds it.
3. **Bore wear struck (Section 4.4).** CONCEDE. The overdrive's 0.4 IC per shot is the receipt. Wear is billed as an automatic IC reline, with no per-gun meter.

**RAILGUN-5, Hypervelocity Family (ours)**
4. **Rails adapt at half the rate (Q4, MONOCULTURE).** CONCEDE. Our half-gain made the most-built weapon the slowest to be learned, which is a buff in disguise. Equal gain, merged into ENERGY-5 (Motion 1).

**DOCKET-1, The Thermal Field (co-sponsored)**
5. **Splash bypasses `hurt()`, so "every kinetic gets stronger" is false.** DEFEND for rails. A rail slug is hit in the projectile loop (L9836-9838), which calls `hurt()` and so meets the whole stack. The splash bypass is the Falcon's path, not ours.
6. **Stack 441 to 1,389 (fresh capital 2,778).** CONCEDE. Overdrive ×1.5 is a true multiplier in the stack. We accept the cold plate (kinetic ×0.5 at heat 0, rising to ×1.25 at heat 100, boss kinds only, chaff untouched) as the enemy's answer. Sabot's armour cut is already gone; sabot is +40% against medium-or-heavy hulls only.

**DOCKET-7, Ammunition and the One Locker (co-sponsored)**
7. **Airburst is weak against single targets (Q5), and AUTO default.** CONCEDE AUTO, with AP at +40% against medium-or-heavy hulls. DEFEND no airburst on rails: a rail is a single slug, and rails are uninterceptable (L9198). Airburst belongs to the Hailstorm (a fast anti-air gun, KINETIC-1), so that question goes to Kinetic-arms.

**DOCKET-8, The Trunk, and RAILGUN-X, The Meridian Accelerator (ours)**
8. **"No enemy reaches buried tunnels" (Round Five charge).** DEFEND. The Earthbreaker (a ground walker that presses quakes) has `quake` set (L9460-9463). Within 320 px it hits any building, and a buried one takes `max(55, 50% maxHp)`. The Clerk records the same. CONCEDE that the bill must cite L9463 and state the 320 px reach.

**DOCKET-10, The Long Gun (ours in part)**
9. **`manual: true` is read by no code.** CONCEDE. The gun auto-fires at the highest-HP target in its arc. The flag is struck.
10. **+4% volley bonus per linked gun.** CONCEDE, struck. It is not in the docket text, and RAILGUN-2 is withdrawn.
11. **Superlinear upkeep, 6×N×(1+N/20).** DEFEND linear. address3 says upkeep lowers income and never drains the bank, and that is intended. At N=40 the Long Gun costs 240 IC/s, about 28% of Report 7's income. That is a real cost. The Silencer Wing (RAILGUN-6) answers size.
12. **Heat per section, and whether N=100 one-shots the anchor.** CONCEDE the text: sections deposit no heat, and the bill will say so. The slug pierces. If a headless run shows one-shot anchors, we raise the anchor's HP in `spawnSuper`, not the gun.

**RAILGUN-4, The Launch Rail (ours)**
13. **Bombarder escorts should target it.** CONCEDE, accepted as a rider.

**Tally: CONCEDE 9, DEFEND 5, WITHDRAW 0.**

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| AUTOFLEET-7 | 3 | The Four Walls (heavies each deaf to one weapon family) is the wall the Long Gun needs. Ship after the Thermal Field. |
| ENERGY-5 | 2 | Adaptive Hull with Thermal Stress: the one bounded wall for the Lance chain. Our bloc. |
| ARTILLERY-1 | 2 | High Explosive splash: the Inspector calls it a real fix and a volume scaler. |
| FOREIGN-2 | 2 | The Chancelleries: nations with delivery styles covering different damage types. |
| KINETIC-5 | 1 | The Finisher: one `kinMul` ledger, which the railway term needs. Our bloc. |

Total 10. Bloc votes 3 (limit 5). Votes to our own bills: none.

## 4. Motions

**(a) CAUCUS (bloc-mates)**

- **M1.** To: Energy. Bills merged: RAILGUN-5 into ENERGY-5. Text: One Adaptive Hull program covers medium and heavy hulls, keyed by one `dealDamage(t, dmg, family)` entry, with rail, rod, krod and amslug as plain families at equal gain. Thermal Stress keeps its single mass-class multiplier, and the 0.35 floor is shared with Four Walls.
- **M2.** To: Kinetic-arms and Energy. Bills merged: KINETIC-5 and DOCKET-15 (railway term only). Text: The `kinMul` ledger holds every multiplier on a shot, including the Mass-Driver Railway's neighbour term, counted once at build and destroy. Bank overdrive stays an aura inside that ledger, billed per shot.

**(b) COALITION (other councils)**

- **M3.** To: Autofleet and Armour. Bills merged: ARMOUR-2 into AUTOFLEET-7. Text: The Four Walls keep one wall per weapon family, with Basalt exempt from the hull meters so the two walls do not multiply. The Anvil's plasma tanks stay as heaters, and its other multipliers are deleted.
- **M4.** To: Autofleet (DOCKET-2 sponsor). Bills merged: RAILGUN-6 into DOCKET-2. Text: Each completed Long Gun section adds Fear weight, and every ten sections bring one Silencer hull (a dedicated orbital attacker) to the gun, with Fear tracking the live input and never ratcheting. A Long Gun hit on a Silencer interrupts its beam charge.

**(c) Summons motion, ENERGY-9 "The Matrix"**

- **M5.** To: Energy, ENERGY-9 "The Matrix". Bills merged: none. We table no rival matrix. Rail's row: heavy armour ×1.4; heat-softened armour up to ×1.25; magnetic shield ×1.0 (the neutral slug passes the field, per the Speaker's physics); light swarm ×0.5 (one slug at a time, no airburst); missile-spam ×1.0 (rails are uninterceptable, so we do not counter it). Each row is automatic per family and adds no per-shot choice.
  - *Note:* ENERGY-9 is not on the Round Five order paper or in any Energy paper I can find. The motion is lodged against the number as summoned and attaches to whichever bill the Clerk records as The Matrix. The nearest live vehicle is DOCKET-1.

## 5. The bill I most want signed

ENERGY-5 with RAILGUN-5 merged, because it is the only wall that bounds the Lance chain and gives the Long Gun a real enemy answer.
