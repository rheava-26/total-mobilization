# ENERGY: Question Time, Round Five

*Institute of Directed Energy. Slug `energy`. Arsenal bloc.*

## 1. Floor speech

*(A laser pointer is dropped on the floor. It does not roll. It burns a hole in the carpet.)*

Mr Speaker, the President wants a shield that stops missiles and a bomber nobody kills with one weapon. The Institute has the physics. Light passes through a magnetic field. Plasma does not. Heavy plate shrugs off a shell, melts under plasma, and cracks when hot. Our Inspector caught our arithmetic twice, so we have stopped trusting our own numbers and started trusting a table. We bring one table, one damage entry and one heat rule. We withdraw four of our own bills. Our Laser Tower is still on fire. We count that as a success.

## 2. Question Time

1. **Splash bypasses `hurt()`** (Arsenal, ENERGY-5). **CONCEDE.** Checked: `areaDamage` (L8216) and `splashDamage` (L8225) write `e.hp -=` directly. Fix: one `dealDamage(t, dmg, family, kind)`, and every hit point write calls it.
2. **Falcon missile path and enemy answer** (Arsenal, Q2). **CONCEDE.** Its burst takes the splash path, per the Inspector's citation. I did not trace the exact call site. Its family is explosive: halved by magnetic shields, normal on heavy plate, doubled on swarms. The enemy answer is the strikewing and the Bombarder.
3. **Adaptation meter: saturation and 0.25 or 0.35 floor** (Arsenal, Q2). **CONCEDE, meter withdrawn.** My `a = g/0.08` clips at 1, so the "0.48" was wrong. A static table replaces it. The floor is 0.5, shared with Four Walls. A 0.35 floor is a 5.7x gap, outside the 2-4x band.
4. **Deposit divides by baseHP, so bosses get pinned** (Physics, and our guard). **CONCEDE.** Deposit divides by live maxHp. At `t` = 29 one Solaris (laser plane) deposits about 1 heat per hit. Late heat needs volume, which is the rule.
5. **Cold plate, or one Solaris holds any boss** (Arsenal R1, Q1). **DEFEND (address3).** The heavy-armour column is the cold plate: kinetic does x0.5 when cold and up to x3.0 on a capital at heat 100. That is a large specialist bonus, which address3 calls specialisation. Point 4 answers "one Solaris".
6. **Drop window, pods arrive hot** (DOCKET-1). **WITHDRAW.** Removed from ENERGY-9. The re-entry window belongs to PHYSICS-1.
7. **Armour cut is inert** (DOCKET-1). **WITHDRAW, charge met.** Armour is now a column.
8. **Multiplier stacking, 441 to 1,389** (Arsenal R1). **CONCEDE the ledger.** One `kinMul` ledger holds research, matrix and stress. HIT_BUFF is unchanged. Worst single case is about 38x. The dual-defence rule (section 6) stops the matrix stacking on one target. The stress term gets a playtest gate.
9. **Massrail overdrive x5.8** (DOCKET-15, Arsenal R5). **CONCEDE.** Capacitor overdrive excludes the Mass-Driver Railway. Four or more massrails in a Bank's range set `busterScore` to 100. Adjacency is cached at build and destroy.
10. **IC debt has no bite** (DOCKET-15). **WITHDRAW, charge met.** IC_FLOOR bounds the shortfall, per the Inspector.
11. **Furnace micro and saturation** (ENERGY-H, R1). **WITHDRAW, charge met.** Auto-fire and mass division fix both, and the Round Five audit rules it clean.

Tally: CONCEDE 6 (items 1, 2, 3, 4, 8, 9). DEFEND 1 (item 5). WITHDRAW 4 (items 6, 7, 10, 11).

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| AUTOFLEET-7 | 3 | The Four Walls is the enemy wall the matrix needs, and its deafness becomes the 0.5 floor. |
| ARTILLERY-1 | 2 | Its splash must route through the one damage entry, and it is clean. |
| MEGA-8 | 2 | Its shield domes must read the magnetic column. |
| KINETIC-5 | 2 | Spall is the mechanical finisher on the heat table. Own bloc, within the five. |
| FOREIGN-2 | 1 | Five nations with different damage types fill the matrix's weak cells. |

Total 10. Own bloc 2 of 5. No votes to energy-sponsored bills.

## 4. Motions

**(a) CAUCUS**
- **To:** Physics, Kinetic-Arms and Railgun councils.
- **Bills merged:** ENERGY-3, ENERGY-5, DOCKET-1 (heat parts), PHYSICS-6, KINETIC-5 into ENERGY-9 THE MATRIX. RAILGUN-5 withdrawn, since it has no meter.
- **Joint text:** One damage entry, `dealDamage(target, damage, family, kind)`, applies every hit, including splash, spall, plasma burst and fighter missiles. Each family takes its row in section 6, and heat is a mass-scaled state on kinetic, rail and explosive hits. Heat deposit divides by live maxHp and goes through the same entry.

**(b) COALITION**
- **To Autofleet (observer delegation):** Bills merged: AUTOFLEET-7 with the carrier rows of ENERGY-9. Joint text: Basalt, Prism, Bastion and Thornback (heavy enemy walkers) keep their names, but each takes its column from section 6 instead of one family's x0.35. Strikewings and shield domes carry the magnetic column. Bombarders carry magnetic and armour together.
- **To Armour:** Bills merged: ARMOUR-2 into ENERGY-9's heavy-armour column. Joint text: Tank shells take the heavy-armour cells, so the Anvil's cold-hull and heat multipliers are deleted. Plasma tanks stay as the only tank heaters.
- **To Artillery:** Bills merged: ARTILLERY-1 into ENERGY-9's explosive row. Joint text: Splash from Thunder (self-propelled gun) and Tempest (rocket artillery) is explosive and takes the one damage entry. Direct shell hits stay kinetic. The 60% splash and its radii are unchanged.

## 5. The one bill

ENERGY-9 THE MATRIX. It is the only bill on the paper that makes the President's sentence true in code. It needs one table, one damage entry and no new choice, and no single weapon family can kill a Bombarder without heat.

## 6. ENERGY-9 The Matrix

Cell = damage multiplier / heat-deposit multiplier. Blank means the family does not deposit heat. Neutral is 1.0.

| Weapon family (rows) / Defence (columns) | Magnetic shield | Heavy armour | Soft or swarm |
|---|---|---|---|
| Kinetic: gun shells, rotary guns, anti-air pellets | 1.0 | 0.5 | 1.0 |
| Rail: rails, rods, Mass-Driver Railway | 2.0 | 0.5 | 0.5 |
| Laser and heat: beams, Laser Tower, Solaris, Furnace | 2.0 / 0.5 | 0.5 / 0.5 | 2.0 / 1.0 |
| Plasma and particle: charged bolts, particle cannon | 0.5 / 0.5 | 2.0 / 2.0 | 1.0 / 1.0 |
| Explosive: missiles, rockets, bombs | 0.5 | 1.0 | 2.0 |

**Reading the table.**
- A right type is 2.0 and a wrong type is 0.5. That is a 4x gap, and the lowest single cell is 0.5. Nothing is useless.
- Speaker's second reading is adopted for shields. The field turns charged plasma and detonates missiles early, so those halve. Light passes, so lasers double. A neutral kinetic slug is neutral, not weak. Rails are the anti-shield.
- The magnetic column's heat 0.5 applies while the shield is up. That is the President's "shields are good against heat".

**Heat is a state, not a column.**
- Deposit per hit = damage x k x heat cell x (300 / live maxHp)^0.6. k is 0.9 for lasers and 1.4 for plasma.
- Heat multiplies kinetic, rail and explosive hits by 1 + B x heat/100. B is 0.25 light, 0.8 medium, 1.5 heavy and 2.0 capital.
- Heat never multiplies lasers or plasma, so there is no energy-on-energy loop.

**Dual defence.** The Bombarder is magnetic and armoured. Its cells multiply to: kinetic 0.5, rail 1.0, laser 1.0, plasma 1.0, explosive 0.5. No family beats neutral when cold. Plasma heats it, and rails, kinetic and explosive then take stress.

**Carriers.**
- Magnetic: strikewing (shielded enemy dart), shield dome, Bombarder (anchored bomber boss). Player: shielded sky ship (PROPOSED, a flying hull under a magnetic shield). It halves missiles and plasma, and doubles lasers and rails.
- Armour: Leviathan (land siege walker, armour 22), gun tank (armour 6), mech (armour 8), Bombarder. Player: Goliath (heavy tank).
- Soft or swarm: drone, bomb pod, interceptor. Player: infantry and Combat Drones.
- Unlisted kinds are neutral. No unit is aimed, switched or chosen per shot.

**Hit coverage.**
- The family comes from `t.killBy`, which every hit site sets, or from the `kind` argument of `splashDamage` and `areaDamage`, through a lookup.
- The shield pool soaks after the multiplier, as now (`hurt`, L5336). Splash keeps its HIT_BUFF exemption, and only the matrix reaches it.
- **Changed rule.** L5336 currently lets energy and gun fire drain a shield while missiles break it. The table replaces that. The Inspectors should read it as a change.

**Worst case.** Research x2.55 x matrix x2.0 x stress x3.0 x HIT_BUFF x2.47 on a single-defence capital at heat 100 is about 38x. That is a playtest gate, not a cap.

*(End of paper.)*
