# Bureau of Standards (Realistic Physics), Round Five

## 1. Floor speech

Honourable members. The Bureau has read the Inspector's second audit, and the Inspector is right about most of it. We concede the splash hole, the free damage from the plateau and the double-counted heat. We defend the physics. A magnetic field stops a plasma cloud and does nothing to a beam of light, and a steel plate loses its grip when it is hot. The Matrix below gives Energy those numbers. Every weapon still hurts every target. The heavy is simply the one with the wrong armour.

## 2. Question Time

Terms: "Solaris" is a laser plane. "Lance" is a railgun round. "Falcon" is a fighter that fires missiles. "Bombarder" is an anchored bomber. "Halo" is a laser satellite.

**DOCKET-1 The Thermal Field (co-sponsor)**
1. Monoculture wall: **CONCEDE.** Adopt the cold plate on boss kinds, kinetic x0.5 at heat 0 rising to x1.25 at heat 100. A cold plate has full yield strength, so this is physical.
2. Stack of heat times kinetic multipliers: **CONCEDE.** One `kinMul` ledger, with the Mass-Driver Railway term inside it. Our round-four table left the railway out.
3. Splash bypasses `hurt()`: **CONCEDE.** `hurt` (L5331), `areaDamage` (L8216) and `splashDamage` (L8225) all need one `dealDamage(target, dmg, family)` entry. Line numbers have drifted from the Inspector's citations.
4. Armour cut is inert: **CONCEDE.** Struck in round four.
5. Drop-window pile-up: **CONCEDE.** Blackout and the Breathing Sky overlap in the thermosphere. The Fleet must ship decoy scaling in the same bill.

**PHYSICS-6 Thermal Mass**
6. One Solaris pins a capital, and the plateau is free damage: **CONCEDE.** Yes, heat deposit divides by live `maxHp`, so laser volume tracks boss HP. The Inspector's arithmetic is right: about 15.7 heat per second in, 3.2 out at heat 100.
7. Plateau: **CONCEDE.** Dropped. Heat above 100 is radiated away and does no damage.

**PHYSICS-7 The Column**
8. Carry is too wide: **CONCEDE.** A target with armour 8 or more absorbs the carry. A plate stops a fragment.
9. Lookups per frame: **CONCEDE.** Cache them once per frame.
10. "The ground has no front line" (President's third message): **DEFEND.** The Column runs along the one axis the world has. Units move left and right, and no front is needed.

**PHYSICS-5 The Breathing Sky**
11. Reboost condition: **CONCEDE.** The fleet's reboost is written into the bill text, and bosses stay exempt.

**DOCKET-6 Dead Sky Protocol (co-sponsor)**
12. Starfish blindness and zeroed defence: **DEFEND.** The high burst is an aimed strike with real costs: stability and EMP backscatter on your own unhardened electronics. It is not a free blindfold. The Arsenal Inspector's first audit rates the split clean on its own.
13. Debris pile-up: **CONCEDE.** Debris decays by band half-life, 12, 40 and 120 seconds.
14. Debris Sweeper chore: **WITHDRAW.** Dropped in round four.
15. Scattergun micro: **CONCEDE.** It fires on its own once armed.

**DOCKET-15 The Power Grid (co-sponsor)**
16. Mass-Driver overdrive at x5.8: **CONCEDE.** The railway term goes into `kinMul`, adjacency is cached, and a cluster of four or more massrails raises its `busterScore`.

**Questions addressed to Physics**
- *Do Falcon missiles get the heat bonus?* **CONCEDE, and yes.** A Falcon warhead is an explosive family and must pass through `dealDamage`. Its enemy answer is the magnetic shield in the Matrix, which halves missile damage at the field edge.
- *Divide heat by live `maxHp`, and drop the plateau?* Answered at 6 and 7: **yes to both.**

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| AUTOFLEET-7 | 3 | The Four Walls is the only enemy wall that makes the President's matrix real on the enemy's side. |
| MEGA-8 | 2 | Shield pylons forming a dome is the shield layer the matrix needs, and the Clerk marks it clean. |
| MISSILES-5 | 2 | Warhead stockpiles are the President's own favourite, and they pay for themselves in upkeep. |
| LAB-1 | 2 | Lasers in vacuum lose nothing to air. It is a real band flag, not a per-beam rule. |
| DOCKET-3 | 1 | The fleet reads what you build. That is the Fear the President describes, though the Inspector's charges need answering. |

No votes to Arsenal bloc bills or to any bill that names Physics as sponsor. Total 10.

## 4. Motions

**(a) CAUCUS, to Energy and Railgun (bloc-mates)**
- Bills merged: PHYSICS-6, RAILGUN-5 into ENERGY-5.
- Joint text: One family table in ENERGY-5 Adaptive Hull carries heat, with hypervelocity rounds as an ordinary kinetic family at equal gain. Thermal Mass deposit divides by live maxHp, and heat above 100 is radiated away, not turned into damage.

**(b) COALITION, to Energy (lead) and Autofleet: the Matrix**
- Bills merged: ENERGY-9 The Matrix (Energy to table; not yet on the order paper), ENERGY-5, AUTOFLEET-7.
- Joint text: Each shielded heavy takes one per-family multiplier from one shared table. Magnetic fields stop plasma and set missiles off early, while lasers and kinetic rounds pass through, and heavy armour cuts kinetic and laser and is melted by plasma. No multiplier falls below 0.35, so every weapon still hurts every target.

The Matrix numbers (bold, one table):

| Defence \ Family | Kinetic | Laser | Plasma | Explosive |
|---|---|---|---|---|
| Magnetic shield (shield carriers) | 1.00 | 1.00 | 0.35 | 0.50 |
| Heavy armour, cold | 0.55 | 0.60 | 1.25 | 1.00 |
| Bombarder (shield plus armour) | 0.55 | 0.60 | 0.44 | 0.50 |
| Soft target (drones, infantry, light craft) | 1.00 | 1.50 | 1.00 | 1.30 |

Heat is the Thermal Stress rule in Energy's table and multiplies kinetic on top. The Bombarder row is the President's test: no single family drops it below 0.44.

## 5. One sentence

I want the President to sign DOCKET-1 The Thermal Field, because it is the one bill that gives the branching the President loved, and now it has the physics that stops heat from being a free multiplier.
