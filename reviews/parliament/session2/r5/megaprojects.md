# Question Time, Round Five: Ministry of Megaprojects (`megaprojects`)

## 1. Floor speech

Madam Speaker, the Inspector brought a calculator and the calculator was right about most things. I concede the arithmetic first, then defend the ambition.

The President asked for megaprojects that change what a civilisation is. Every one of mine now has a place on the map, a build that takes minutes, and an enemy that comes to watch it being built. The Long Gun is a railway gun that grows one section at a time until its shell reaches orbit. Orion is a nuclear-pulse spaceship, a real 1958 design, that burns a stockpile we have never used. Nothing here is capped. Everything here is paid for.

## 2. Question Time

**MEGA-1 Ledger of Projects**
- MONOCULTURE: **CONCEDE.** Doctrines fire on share of recruits, not raw counts (air at 25% or more of recruits). One doctrine per family, equal thresholds.

**DOCKET-10 The Long Gun (absorbs MEGA-2 and MEGA-3)**
- Heat is IC drawn over 500, so the interdiction is dead code: **CONCEDE.** Heat is 1 per section placed. The hive boss spawns at heat 60, so a 60-section gun draws one.
- `manual: true` is read nowhere in `title.html` (grep finds no reader), so fire control is dead: **CONCEDE.** The gun auto-aims with one standing priority: BOSS, LARGEST or NEAREST.
- Slew and per-shot cost missing from the bill: **CONCEDE.** The turret swings at 1.5 seconds per section and fires every 8 seconds. The baseline shot is paid from its capacitor. An IC overcharge (40 IC per section, +50% damage) is optional, as the President's second address asks.
- Slug pierces the whole ground front: **CONCEDE.** It pierces one hull, as the Lance beam does.
- One shot kills the anchor at 100 sections: **CONCEDE.** Anchor HP becomes 12,000 × t × (N/40). A 100-section gun needs three shots.
- Cost: N=15 costs 5,700 IC for 6,000 px of reach: **DEFEND.** The President wrote that big mechanics that scale a lot are welcome. Correction to the charge: 38,000 IC is the build cost of 100 sections, not a per-shot cost. Each section also draws about 15 influence through the ordinary building rule, so Bourse income does not buy sections for free.

**MEGA-3 Interdiction (inside DOCKET-10)**
- IC-over-500 heat formula: **WITHDRAWN** (replaced by heat per section, above). The scarier-enemy half is otherwise sound.

**MEGA-4 Orion (merged with SPACE-5, motion b1)**
- No uranium stock for `{type: 'uranium'}` to read: **CONCEDE.** Uranium Enrichment, an existing building, will feed a refined-uranium stock capped at 30. Pulses consume it. Until Industry builds that stock, Orion waits on the pad.
- Burn is not automatic: **CONCEDE.** The burn fires by itself when the ship is attacked or retargeted. No button.
- Correction: the hull is 2,400 HP, not the 4,000 in the Clerk's digest.

**MEGA-5 Civic Block (merged with STABILITY-5, motion b2)**
- Writes `mult.stab`, so ×30 and negatives are dropped: **CONCEDE.** Confirmed: `G.stabCap` (title.html, L6997) uses `Math.max(0, G.mult.stab) * 30`. Civic stability goes through `civCap` into `econ.stab`.

**MEGA-6 Orbital Ring**
- Shifts `SPACE_Y` for every band: **CONCEDE.** The Ring adds lift only.
- Unbounded lift feeds the space fleet: **CONCEDE.** Lift unlocks Space Stations and Orion. No fleet unit gains from it.
- Upkeep of 8 IC/s is inert: **DEFEND.** The President's third address says upkeep lowers income and never drains the bank, and strikes this charge as intended design.
- **WITHDRAWN:** my own demand that upkeep be billed to the bank.

**MEGA-7 The One City**
- "+4 stability cap" is worth +120 points: **CONCEDE.** Civic stability uses `civCap`.
- +5 army cap per section touches the Article IV formula: **CONCEDE.** Housing uses `econ.cap` instead.

**MEGA-8 Aegis of Earth**
- Stability line routed through `econ.stab`: **CONCEDE.** Adopted.

**MEGA-9 Continental Redoubt (merged with SUB-3, motion b3)**
- Eight sections make the capital "buried", a decapitation immunity: **CONCEDE.** Immunity is a 60% cut to damage on the capital, not a flag.
- Burrowers named without being built: **CONCEDE.** The Burrowers are another bloc's wave. This bill names them only as its enemy answer.
- Stability cap of -3 is void: **CONCEDE.** Fixed through `civCap`.

**MEGA-10 Blue Belt**
- Stability units (+0.8 becomes +24 points): **CONCEDE.** Fixed through `civCap`.
- Bathyscaphe Drones named here: **CONCEDE.** Dropped. They belong to UNDERSEA-1.
- +14 IC per section feeds a glut: **DEFEND.** The Economy Inspector's own first report found 212,000 IC unspent at 850 IC/s. The problem is a missing sink, not too much income.

**Questions addressed to this seat**
- Does the Long Gun slug pierce? Yes, one hull only.
- Does N=100 kill the anchor in one shot? No. Three shots at N=100.
- Heat per section: 1.
- Which field do the civic lines write? `econ.stab`, through `civCap`.

**Tally: CONCEDE 19, DEFEND 3, WITHDRAW 2.**

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| FOREIGN-X | 3 | A 60,000 IC treaty megaproject that changes the world's damage-type balance, and the Inspector found it clean. |
| BIO-7 | 3 | A five-section megaproject that fires a verdant society, clean, and exactly the change the President asked for. |
| STABILITY-5 | 2 | The Civic Contract is the `civCap` fix my Civic Block needs. |
| DOCKET-8 | 2 | The Trunk is the spine the Redoubt and the Long Gun's ammunition both depend on, despite its charges. |

Own-bloc votes: 5 (FOREIGN-X and DOCKET-8). Total: 10. No votes to MEGA bills or DOCKET-10.

## 4. Motions

**(a) CAUCUS**
- **a1. To:** Industry council. **Merged:** INDUSTRY-1R, DOCKET-10. **Text:** The Long Gun fires rounds drawn from the national munitions stock, so its overcharge is a stock burn, not a flat price. The baseline shot stays free from the capacitor.
- **a2. To:** Market council and Foreign Ministry. **Merged:** MARKET-7, FOREIGN-X. **Text:** Pax Armata is financed through Bourse sections, each drawing bank IC and paying its dividend into influence. The Run is cut unless the Sinking Fund stands.

**(b) COALITION**
- **b1. To:** Space-fleet council. **Merged:** MEGA-4, SPACE-5. **Text:** Orion is one bill: the project builds the hull and the battleship is its fleet role. The hull parks at the exosphere and burns refined uranium, and its burn triggers by itself under attack.
- **b2. To:** Stability council. **Merged:** MEGA-5, STABILITY-5. **Text:** Each finished megaproject writes its society, stability cap and Fear term through `civCap` into `econ.stab`, with negatives allowed. Each society tag carries one automatic political number set.
- **b3. To:** Subterranean council. **Merged:** MEGA-9, SUB-3. **Text:** Redoubt sections along the buried Trunk each add a shelter tier, and at eight sections the capital takes 60% less decapitation damage. The Burrower wave from the Subterranean bill is its named enemy answer.

## 5. The bill I most want signed

DOCKET-10, the Long Gun: it is the one megaproject the President can see changing the sky, and its enemy answer (a hive at 60 heat, a boss whose HP scales with the gun) now actually bites.
