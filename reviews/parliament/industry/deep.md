# The Deep: sink the factories, drown the map, make the Navy matter

*Keeper of the `deep` seat.*

The sea is the one place in this game that the fleet's favourite weapon cannot reach. Orbital rods, bunker busters and ground-zero scans already skip seabed buildings (L10484, L10560, L10602, L10743), yet almost nobody builds there, because there is no reason to. The sea floor offers a few power buildings and a spotter (L4619-4621) and the surface Navy is "just better without the risk", as the President said. I propose one system with three layers: a short aquatic research branch that moves real industry under the water, a Navy that splits into a cheap exposed surface fleet and an expensive near-untouchable deep fleet, and a flooded world where the sea itself becomes the player's road. Everything is sized for the first playtester, who built three to five buildings and watched seven cities burn. Under the sea, those few buildings would have survived the opening bombardment, and that would have been the first thing that playtester learned.

## What exists, verified

- Seabed buildings need deep water, `elevAt < SEA_E - .2` (L5227), take x0.4 from every source (`SB.DMG`, L6542, L8492), skip the flood rule (L1600, L9431) and are left out of surface target lists.
- Only three exist: OTEC Plant (170 IC, +9 IC/s), Current Turbine (55 IC, +3) and Hydrophone Array (L4619-4621). A Power Plant is 120 IC for +7 (L4611). OTEC pays back in about 19 s, a Power Plant in about 17 s, so there is no early-industry reason to dive.
- The only risk is the Trench Lander, which the fleet sends once you hold 5 seabed buildings or 3 ships (L8526). It seeds up to 4 Hunters that bite for 40 every 1.2 s (L8492, L8505-8524).
- Every naval unit is clamped to its own body of water, `wx0..wx1` (L5610, L5621). Subs take x0.4 damage (L6574).
- The Drowning raises the sea over 120 s, up to +0.30 elevation or 27% of land (`GB`, L1533, plan at L1543). It floods surface buildings (L1600), drowns non-amphibious ground enemies (L1594-1595) and costs 6 warheads.

## The design

### 1. Hadal Works: the aquatic research branch (M)

A new branch `deep` of three nodes, placed after `fusion` on the `RESEARCH` board (L4743; compare the `def` branch at L4774). Each node also shows its project-style name in the tab.

| Node | Cost | Unlocks |
|---|---|---|
| **Pressure Hulls** (real: hadal-rated hulls, as on deep-diving submersibles) | 90 | Pressure Foundry, Habitat Ring, Deep Fleet hulls |
| **Sea-Floor Works** (real: subsea processing is a working oil-industry practice) | 160 | Subsea Factory, Subsea Yard, Moon Pool lift |
| **Tideway** (SCI-FI: engineered current grids) | 260 | Current Network, flooded-sea fleet speed, trench sites |

- **Pressure Foundry** is a seabed Factory-class building: 200 IC, +8 IC/s, makes Heavy Alloy at the same 0.35 rate as the surface Factory (L4623). It takes x0.25 damage in place of x0.4 once Pressure Hulls is owned (one constant, `SB.DMG`, read at L6542).
- **Habitat Ring** is a seabed Housing Block: +4 MP/s and +6 army cap.
- **Subsea Yard** is a Shipyard that sits on the floor and launches submerged hulls only (the surface Shipyard at L4626 is `needWater`, coastal and exposed).
- **Moon Pool** is a cheap surface marker that doubles the Hydrophone lead time (`SB.LEAD_PER`, L8492) and shows where the sea-floor industry is.

**What the player sees:** the Deep tab holds the same buildings they already know, drawn with the existing `seabedWash` blue (L5025), and cards that say "Sea floor. Out of reach of the bombardment." The first playtester's first three buys can all be seabed Foundries. They are cheaper to defend than to rebuild, and the opening bombardment that killed all seven cities would find them untouched.

**Early-industry hook (the President's point):** the Foundry and Habitat Ring give the early game its "sink it" moment. The early-game answer to "my base dies in 13 seconds" becomes "move it". The existing Research Lab discounts and the retooling seat's civilian tier can both point at seabed sites.

**Enemy answer:** the Fear ladder (`registerInvestment`, L8526) gains rungs. At 5 seabed buildings the Trench Lander comes, as it does now. At 12 a **Sounding Frigate** arrives. It is a sea-surface hull that pings the floor, and every seabed building inside 700 px loses its shelter (x1.0, not x0.25) for 20 s while the ping lasts. Surface fleets, bombers and rods can now hit what they marked, so the answer is to kill the Frigate. At 25 a **Trench Driller** (a bulky Hunter, 3x HP) bores a whole cluster. Each rung asks for a deeper commitment from the fleet only after the player has deepened theirs.

**Performance:** one extra `Set` of marked sites, checked only in `dealDamage` (L6542), which already branches on `d.seabed`. The Frigate ping is a timer per Frigate. Negligible.

**Tenet check:** it adds toys and names the answer. The Frigate is the cost of the shelter. Hunters remain the existing answer. Nothing is capped.

### 2. The Navy splits in two (M)

The surface Navy is currently better than ground and costless. I would not nerf it. I would make it **cheap and exposed**, and give the Deep Fleet to those who want risk-free power.

- **Surface hulls** (Destroyer 200 IC, Cruiser 290 IC, Arsenal Ship 420 IC, L4427-4437) keep every stat. They stay `needWater`-coastal at the Shipyard. They are what the bombardment, bombers and Hunters hit (L8515). Their risk is real, so the existing hulls feel fine.
- **Deep Fleet hulls** are new `submerged: true` units from the Subsea Yard, extending the sub (L4426): **Hunter-Killer** (anti-ship and anti-Hunter), **Missile Boat** (the Ballistic Sub already holds a 6-round magazine from the munitions stockpile), and the **Trench Carrier**, which launches drones from below. Submerged hulls take x0.4 (L6574) and can only be targeted by ships, subs and depth-gated fire (the `acquireEnemy` depth gate, L5735, L8491). When they fire they surface for 1.8 s, like a Hunter (`SB.SURF`).
- **Role:** the Deep Fleet is the sea-floor guard and the Hunter killer. In the water it has a unique ability that nothing on land has: **it cannot be shot except by the right counter**. That is specialisation, not power creep.

**Enemy answer:** the fleet's Interceptors and Bombers cannot touch submerged hulls, so it fields a **Depth-Charge Sloop**, which carries sonar and bombs and works only against submerged hulls and Hunters' counters, dropping from the stratosphere. They are worthless against surface fleets, so the existing army keeps its value.

**One-Button Law:** units stay on the Subsea Yard queue and rally. Nothing needs steering. Surfacing is automatic.

### 3. The Drowning becomes a current (L)

The Drowning (L1561) currently kills enemy ground units in deep water and floods your surface buildings. I would add a second half: **the Tideway**. Once `G.gb.drown.done` is set and the Tideway node is owned, all flooded land joins the sea, and:

- `waterBounds` (L5621) recomputes so the naval clamp (L5610) covers the whole flooded plain. Ships can now sail from coast to coast.
- Naval hulls move x2.5 in the flooded zone (the current), and **Landing Barges** carry up to 12 ground units, ignoring the drowning rule (they are amphibious, so L1594 and L11341 already exempt them). "Carry you basically anywhere."
- Current Turbines yield x3 in flooded water (+9 IC/s for 55 IC), which makes the Drowning an economic move as well as a weapon.
- It still costs 6 warheads, 8 Dread and the loss of every surface building below the line (L1560-1575). Those sea-floor Foundries are the ones still standing.

**Enemy answer:** the fleet's ground landings fail, so the fleet adapts in the next wave. It shifts to **amphibious Hulks** that cross the new sea on the surface, and to air and orbital fire, because ground waves drown (L1595). The existing Bulwark nuke platform fits. None of this makes your existing army worthless.

**Performance:** the clamp recompute is a one-off on flood completion, since `SEA_E` is stepped about once a second (L1529). The speed multiplier is a single compare per naval unit, using the `eCur` sample already taken at L11341. Cheap.

**Tenet check:** the costs are real (warheads, Dread, surface losses) but it is a huge, bold payoff. The player is never capped.

## The three hardest problems

**1. Water is not on every map.** `findWater` (L5121) can return null, and `canPlace` rejects a seabed site without deep water (L5227). If the first playtester's map has only a shallow pond, the branch is dead. *Solution:* the Moon Pool can dig a **trench** (the terrain editor has SINK, `TERRAIN_MODES`) and cards explain "SEABED SITES NEED DEEP WATER" with a pointer to the nearest valid x. Maps with no water at all show the branch greyed out with that reason, never hidden.

**2. Seabed sites are a limited number of slots.** Seabed buildings only collide with seabed buildings (L5227), but deep water is a thin strip. *Solution:* a floor-stacked building footprint is half the surface footprint, and the Habitat Ring raises the army cap, so volume scales without a wide sea. Trench sites (Tideway) open extra slots after flooding.

**3. Risk must not feel like a tax.** The player must never feel punished for diving, or the branch is a trap. *Solution:* every enemy rung (Lander, Frigate, Driller) is announced by the existing Fear panel with its answer named, and each can be killed for refund-style rewards (+10 stability like the bosses). The player always sees "the fleet has noticed your sea floor" before it acts.

## Would the first playtester have built more, and understood why?

Yes. The first buy would be a visible, labelled "safe from the bombardment" Foundry and Habitat Ring, which answers the question that actually killed the first playtester ("why did everything die?") in the card itself.

## Hot take

Water is the one place where the game's own physics already say yes, because it is hard to shoot into. We should lean on that rather than invent new rules. Moving industry under the sea is the clearest "mobilize past recognition" fantasy the game can offer a stranger in the first minute. The Navy deserves to be the quiet, near-untouchable arm, and the flooded world is the payoff for everyone who dug in.
