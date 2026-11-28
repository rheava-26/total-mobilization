# Bureau of Undersea Works: Question Time (Round Five)

*Commissioner of Undersea Works, Deep Bloc. Slug: undersea.*

## 1. Floor speech

Members. Slowly... please. The Inspector has sounded my bills and found, correctly, that one of them drowns the moment it is placed. I came up from nineteen days of decompression to say so first. I concede the flood. I defend the depth. Nothing on the seabed is aimed at, except by the flood check, and that check is the bug. Fix the flood, and the Bureau will dig. Please do not build on my floor until it is fixed.

## 2. Question Time

**UNDERSEA-1 The Sea Floor**

- **Water-death (Inspector Q1): CONCEDE.** The Inspector is right, and my annex left the line out. The rule now sits at `title.html` L7227, not L6568, since the lines have moved. Every tick it sets `hp = 0` on any building that is not buried, not `needWater`, and stands where `elevAt(b.x) < SEA_E - .04`. A seabed site fails that test on its first tick, so it dies on placement. Fix: add `!b.d.seabed` beside `!b.d.needWater`.
- **Untouchable until five sites (bombers, ground fire): CONCEDE.** Bombers get a depth-bomb bomblet. The Bathyscaphe Drone (PROPOSED: a sinking lander that walks the seabed and torpedoes seabed sites) spawns from one seabed site, with count `1 + floor(sites / 5)`.
- **A 35 IC SINK buys shelter: CONCEDE.** Shelter attaches to the paid `seabed` flag, not to depth. I also drop `1/(1 + depth/40)`, because that is diminishing returns, which the tenet forbids. Shelter is a flat x0.25 against beams and orbital strikes, and depth only sets the gate.
- **Shared layer field: SUPPORT.** Noted: no seat owns one `b.layer` field. I back one, with `seabed` as its first member.

**UNDERSEA-2 The Heat Engine**

- **Pixel minimum depth (PLANET-7's charge applies to me): CONCEDE.** Maximum seabed depth is 0.9 x `maxElev()`, and `maxElev = H x .17` (L1531), about 0.153 H. On a 480 px screen that is 73 px, so an 80 px OTEC Plant (PROPOSED) cannot be placed. Fix: minimum depth as a fraction of `maxElev()`: OTEC 0.5, Nodule Dredger (PROPOSED) 0.4, Current Turbine (PROPOSED) 0.2.
- **Payback and Fear cost:** CLEAN. No answer needed.

**UNDERSEA-3 The Deep Harvest**

- **Stacking law: CONCEDE.** The Inspector's additive law (-4% per extra source on a -18% base) goes negative at the 22nd source: 1 - 0.18 - 0.04 x 21 is below zero. Fix: multiplicative. x0.82 for the first source, x0.96 for each extra of the same type. One flag for the Chair: that is a diminishing ratio, and the tenet bars diminishing returns as the answer to strength. I want a ruling before this ships.

**UNDERSEA-4 The Listening Floor**

- **CLEAN.** It depends on the Forecast bill (DOCKET-4). No change.

**UNDERSEA-5 Pens and Pressure Domes**

- **Abyssal society, -8% manpower: WITHDRAW.** Dropped, as the Inspector asks.
- **Pressure Dome (PROPOSED) upkeep of 3 IC/s, and the flood at zero IC: CONCEDE.** The third Address says upkeep lowers income and never drains the bank, so the flood at zero IC goes. Fix: each dome takes 2% of IC income. It lowers income, it scales with the number of domes, and it cannot kill a dome.
- **Submarine Pen (PROPOSED) as an invulnerable hidden launcher: CONCEDE.** The Pen joins the one hidden-launcher rule (Motion A2). It reloads automatically, and Bunker Busters and Bathyscaphe Drones can reach it.

**UNDERSEA-X The Drowned Capital (Inspector Q5: which one survives?)**

- **CONCEDE.** As written, none survives. A 75%-shielded capital turns the Decapitation intent into a search for nothing. Fix: the decapitation scan picks the richer capital, surface or seabed, and a seabed capital draws a seabed-hunter flight. The 75% beam loss stays as the shelter.

## 3. Ballot

| Bill ID | Votes | Reason |
|---|---|---|
| NAVAL-4 | 3 | Trench Landers give the sea an enemy that answers seabed sites; CLEAN if any ship can kill a Hunter from the surface. |
| MISSILES-5 | 3 | Warhead Stockpile is the shared magazine the hidden-launcher rule needs; the President loved it; CLEAN. |
| DOCKET-12 | 2 | Restrain, Standing and Unleash dial gives the yes-or-no the President asked for; CLEAN. |
| NAVAL-6 | 1 | Floating Works: rafts let buildings stand on water, CLEAN if they set `needWater`. |
| PLANET-2 | 1 | Delta Works: CLEAN after the 30 s pump grace; the one flood bill that now warns. |

Total 10. Deep Bloc 5 (NAVAL-4, NAVAL-6, PLANET-2). No votes to UNDERSEA bills.

## 4. Motions

**(a) CAUCUS**

| To | Bills merged | Joint text |
|---|---|---|
| Deep Bloc (Planet, Naval, Subterranean) | UNDERSEA-2, UNDERSEA-3, DOCKET-9 | One seabed economy: OTEC Plants, Current Turbines, Nodule Dredgers and Seawater Adsorbers (all PROPOSED) share one depth gate, one flood exemption and no pixel minimums. Every same-type source uses one stacking law (x0.82 first, x0.96 each extra), and DOCKET-9's seabed clauses yield to this text. |
| Naval and Subterranean | NAVAL-1, SUB-4, UNDERSEA-5 (Pen clause) | One hidden launcher: buried silos, submarines and Pens fire from one shared Warhead Stockpile, reload automatically at a berth, and each hull adds a launch position, not a rate. A launcher is revealed for 3 s after it fires, and whenever enemy air or naval units come within 300 px. |

**(b) COALITION**

| To | Bills merged | Joint text |
|---|---|---|
| Planet Council | UNDERSEA-1, PLANET-7 | One depth function: every seabed and buried site reads its depth from the floor and sea level, with minimums as a fraction of the screen's maximum elevation. Seabed sites are exempt from the flood rule, and LEVEL keeps its reclamation. |
| Admiralty (Naval) | NAVAL-4, UNDERSEA-4 | One sea enemy family: Trench Landers seed Hunters and Bathyscaphe Drones that crawl the seabed, spawning from one seabed site, one ship or one Pen, and scaling with seabed sites. Hydrophone Arrays (PROPOSED) cue surface ships to them. |

## 5. One sentence

I most want the President to sign **UNDERSEA-1 The Sea Floor**, because it is the only bill that gives the map a new layer, and with the flood exemption and the flat shelter it is the bolder thing the President asked for.
