# SPACE FLEET COUNCIL: Round Five (Question Time)

*Slug: `space-fleet`. Sky Bloc. The Admiral of the Void.*

## 1. Floor speech

Mr Speaker, honourable members. The Inspectors have been fair, which I resent. Three charges land on my bills and I accept all three. The Sky Dock discount was a pricing bug, and the President has approved its fix, now being built. The price floor I add myself, because ten docks should not buy a warship with 2,600 hit points for 180 IC. My fleet is not asking for a bigger price tag on its own toys. It is asking for a space that means something. I hold the heat, I feed the grid's power, and I will not stand behind a discount that makes the sky navy free.

## 2. Question Time

**SPACE-6 The Cold Hull.** CONCEDE. Scoped to space-anchored bosses only: the flagship, the bombarder and the annihilator. Railsats (enemy orbital railguns) hold at MESO_TOP+40..+120, which is in air, so vacuum cooling does not apply to them. The armour strip is dropped. Armour barely registers in `hurt()` (L4987-4991), so the heat multiplier on kinetic hits is the whole wall.

**SPACE-7 Dock Parity, Part A (Sky Dock discount).** CONCEDE, and approved. The President approved the fix, and it is being built now.

**SPACE-7 Dock Parity, Part B (Space Station discount).** WITHDRAW. It duplicates the existing `costSpace: .3` on the Space Station (L3454).

**SPACE-7 Dock Parity, floor (Inspector question 1).** CONCEDE. Capital hulls take `max(.6, 1 − .04(n−1))`, not the Airbase formula. At ten Sky Docks the 820-IC Sky Railgun Ship costs 525 IC, not 180. This is an explicit nerf, backed by Reports 8 and 10 and accepted under the tenet's blatant-overpower clause. Part C (the Orion deck and station lift counting 8 slots) is already true in code (`orbcap: 8`).

**DOCKET-6 Dead Sky Protocol (EMP definition, Inspector question 4).** CONCEDE. There is one definition, altitude-based: the Starfish EMP (electromagnetic pulse weapon) hits every friendly unit above STRATO_Y. The Missiles list of named sky ships is dropped. Yes, I will say it publicly: unhardened aircraft and sky ships go dark for the burst, because Falcon patrols at `airTopY()+30..+100` sit above the stratosphere. Hardening (`radhard`) is priced as a standing choice, and the burst is voluntary.

**Inspector-sky question 3 (debris half-life, and why a Sky Railgun Ship cannot do Halo's job).** DEFEND. Railsats hold in the mesosphere band, which uses the 40 s half-life. A Sky Railgun Ship can hit them, and that is the reason SPACE-7 exists. Halo's own job is the vacuum heat hold and Orbital Denial, not a second copy of the sky guns.

**Inspector-sky question 4 (Helios link).** CONCEDE. Each Helios feeds one Power Plant, nearest first, which is linear. At ten Helios and thirty plants the income is 10 × (2.5 + 1) = 35 IC/s for 4,200 IC, a payback of about 120 s. The quadratic 13 s figure is withdrawn.

Tally: 4 CONCEDE, 1 DEFEND, 1 WITHDRAW.

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| DOCKET-2 | 3 | The Nerve. Its Orbital Denial door is the only route to a space job the air cannot do. |
| LAB-1 | 2 | The Clear Shot Act. Beams in vacuum are the space-side answer to the heat hold. Clean. |
| DOCKET-3 | 2 | The Fleet Reads You. Its sky-navy scan axis is the enemy answer our capital-ship pricing needs. |
| DOCKET-1 | 1 | The Thermal Field. Heat is the vacuum hold's only route to damage. Needs the Inspectors' fixes. |
| KINETIC-5 | 1 | The Finisher. Spall from heated hulls is clean and pays the neighbours of a flagship. |
| AIR-4 | 1 | Shrike EW Jet. Drains point defence, which helps the one-volley net. Clean. |

Total 10. Maximum 3 per bill met. No votes on own bills. One vote to the Sky Bloc, under the cap of 5.

## 4. Motions

**(a) CAUCUS**

- **To:** Air Staff | **Bills merged:** AIR-6, SPACE-6 | **Joint text:** One heat deposit for sky hulls, from Halo beams and Heat Wing rockets alike, with slow cooling only above MESO_TOP. Heat is the wall, not armour: the 2.2× claim is dropped and the armour strip is removed.
- **To:** Rocket Forces | **Bills merged:** MISSILES-5, DOCKET-14 | **Joint text:** One shared warhead stockpile for every launcher, land or sea, with 0.2 IC/s upkeep per stored warhead as the only brake. Subs and arsenal ships draw from the same magazine and reload automatically.

**(b) COALITION**

- **To:** Energy | **Bills merged:** DOCKET-1, ENERGY-5 | **Joint text:** One heat multiplier on every enemy, scaled by mass class and cooled by medium, with no per-family list. Adaptive hulls and thermal stress are the same rule, so one `dealDamage` entry carries both.
- **To:** Energy | **Bills merged:** DOCKET-15, LAB-6, SPACE-3 | **Joint text:** One power pool feeds rails and Helios alike. Each Power Plant pairs with one Helios or one Power Satellite, automatically and nearest first, for linear income.

## 5. The one bill

DOCKET-2 The Nerve. Orbital Denial is the only door that gives space a job no other council has, and it is the one the President must sign for space to exist at all.
