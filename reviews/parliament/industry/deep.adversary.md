# Adversary paper: the `deep` seat

## Verdict
The Deep paper has the best fantasy in the Parliament (move the base under the sea and the bombardment misses it) and a sound enemy-answer ladder, but it misses the first playtester almost completely. Its payoff sits behind a research node, a water-dependent map and a late-tier event, so the new player is shown none of it, and the "sheltered industry" claim is mostly already true and unused.

## Fact-check
- Correct: `SB.DMG` x0.4 (L8492, applied L6542); seabed deep-water test `elevAt < SEA_E - .2` (L5227); OTEC 170 IC / +9 (L4619), Current Turbine 55 / +3 (L4620), Hydrophone (L4621); Power Plant 120 / +7 (L4611); payback numbers (19 s and 17 s); Factory `makes alloy .35` (L4623); sub x0.4 (L6574); skip lists at L10484, L10560, L10602, L10743; flood rule skips seabed (L1600); naval clamp (L5610); `waterBounds` (L5123); `findWater` can return null (L5121); `GB` constants (L1533); Drowning drowns non-exempt ground enemies (L1594-1595); Trench Lander investment (L8526) with N_BLD 5, N_SHIP 3.
- Wrong or loose: "x0.25 once Pressure Hulls is owned" is not "one constant". `SB.DMG` is a constant applied unconditionally at L6542; a research-dependent value needs a new read of `G.res`. Cheap, but not as stated.
- Wrong: the Drowning "costs 6 warheads" and is described as an ordinary tool. It is a `tier: 3` offer gated on Uranium Enrichment, a Warhead Plant and a stockpile of 6 nukes (L1561-1562). Part 3 therefore lives in the late game, which the paper does not say.
- Wrong: "Depth-Charge Sloop ... dropping from the stratosphere" contradicts itself. A sea hull does not fall from the stratosphere; the fleet's arrivals are re-entry drops, so the paper needs one coherent spawn.
- Wrong: the Sounding Frigate is a "new" rung, but `frigate` is an existing enemy kind (L14421). Rename it.
- Unverifiable: the Moon Pool trench claim (the terrain editor is player-driven and nothing links a building to it); the claim that seabed footprints can be halved (L5227 uses `d.w` for overlap, so this is a def change, not a free one); "Landing Barges ... already exempt" (L1594 exempts `e.sub`, `e.deep` and `GB.EXEMPT`, which covers enemies, not your units; L11341 is the player's amphibious rule and needs a check per unit).

## Attacks, by severity
1. **It does not reach the first playtester.** That match: 3-5 buildings, research first, 9k IC banked, wiped in 13 s. The paper's reach is a research branch (90 IC of influence that the first playtester spent on Fusion and Space Age anyway), then a card in a new tab. The coach steered to research; nothing here changes that. Worse, seabed buildings already exist, already survive, and the first playtester never built one. A tab of the same buildings behind a node does not change that. The cause is discovery, not availability.
2. **The 13-second loss is the cities, not the buildings.** The first playtester lost because all 7 cities fell (the loss condition). A sheltered Foundry under the sea does not keep a single city alive. The claim "the bombardment would have found them untouched" is true and irrelevant: the game was still lost. The paper must say what a sea-floor base does for the cities, or it solves a smaller problem than the one that ended the match.
3. **Water is a hidden prerequisite.** `findWater` can return null and `canPlace` refuses seabed sites without deep water. The paper names this as problem 1, then answers it with "grey out the branch", which means some first playtesters get a dead branch. Seabed slots are also thin (one overlap test per seabed building, L5227), so the veteran with 300 buildings runs out of floor. "Half footprint" is a hand-wave.
4. **Tenet: the Frigate ping is close to a nerf.** Removing the shelter (x1.0 for 20 s) on a building that was sold as sheltered is the enemy buff that makes an existing investment worthless, which the tenets forbid. It also costs the player attention: kill the Frigate within 700 px of a cluster, per cluster. Fix: the ping lowers shelter to x0.6, not x1.0, and the Frigate is announced with its range.
5. **One-Button Law.** The Deep Fleet "surfaces for 1.8 s" automatically. But the Depth-Charge Sloop, Trench Driller and amphibious Hulks are three new enemy kinds, each needing spawn logic, escorts, labels (L14421) and a Fear rung. The paper sizes this as M, M and L. It is closer to XL once the Fear panel, the readiness reasons and the after-action report are touched.
6. **Power creep risk in Part 3.** Current Turbines x3 in flooded water (+9 IC/s for 55 IC) beat every Power Plant 5 to 1 on cost. The answer should be a bigger fleet, not a quiet economic gift; as written the Drowning is both a weapon and the best income in the game. Nerfing it later would break the tenet, so size it now: x2, not x3.
7. **Veteran.** The President earns over 1,000 IC/s from hundreds of buildings. A 12-building Sounding trigger and a 25-building Driller rung are reached in the first minute of a veteran match, so the fleet's answer arrives before the veteran has any sea-floor payoff. Scale the rungs by share of income, as the existing `need` field does (L8526), not by raw count.
8. **Systems.** Not addressed: rewind (does a flooded sea rewind?), the pace chip (does a seabed Foundry's +8 count?), readiness reasons (does "bombardment" mention the sea floor?), and `waterBounds` caching keyed to `TERR_EDIT` (L11264). Flooding changes the height field, so the clamp recompute is not "one-off".

## What to keep
- The line "move it" as the answer to "my base dies in 13 seconds".
- The Frigate/Lander/Driller ladder, scaled to commitment. Each rung asks for a deeper investment only after the player deepened theirs.
- The Deep Fleet as the quiet near-untouchable arm, with a named counter that does nothing to the existing army.
- The flooded world as a payoff: ships coast to coast, and amphibious barges. It is exactly the kind of bold game-changer the President asks for.
-

## Amended design
1. Drop the new research branch. Fold Pressure Hulls into one node on the existing `def` or `info` line, 60 IC, so it is bought with the first Lab.
2. Add the discovery step: a prep-phase card "Sea floor: your base survives the bombardment" that appears when the bombardment readiness check fires, with a one-click "place a Foundry on the nearest deep water".
3. Pressure Foundry is the only new building at first (+8 IC/s, alloy). Its shelter is x0.4, not a new constant.
4. Rename the Frigate to "Sounding Hull"; ping lowers shelter to x0.6 for 20 s; rung scaled by income share.
5. Deep Fleet starts with one hull (Hunter-Killer); the Sloop is a Lander-class sea arrival, not a stratosphere drop.
6. Move Part 3 out of this seat and tie it to the Drowning's existing offer; Turbines x2.
7. Add the seabed Foundry to the pace chip and readiness reasons; say plainly that cities still need defending.
8. No deep water: say so on the card and offer the terrain SINK button once.
