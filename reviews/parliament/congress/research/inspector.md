# Inspector's report: the Research Congress

I read the brief and all four papers: the Academy, Electronic Warfare, Exotic Sciences and Geoengineering. I checked every code claim I challenge against `title.html` (14,804 lines, v4.16).

Two things to know before the verdicts:

- **Missing hooks.** This file has no Megaproject Ledger, Long Gun, Antenna Array, Desperation YES/NO offer code or verdict screens (grep: 0 hits each). Papers that lean on them (Academy 5, EW 4, Geoengineering "Planet Scar") lean on code that is not here. The brief says it is in progress or on another branch, so I treat those hooks as unverified, not false.
- **The Desperation offers.** The Smog Veil, The Drowning, Grey Goo, Scorched Earth and Reactor Overload do not exist in this file yet (grep: 0 for "smog", "grey goo", "scorched", "reactor overload"). Duplicate charges below are against the briefed designs, so the Clerk should confirm them.

## Intended designs that are NOT bugs

- **Aura stacking.** EW1 scales with 33 Radars, which is intended ("only limited by your money"). Do not add a cap.
- **Ally influence shave.** It is the late-game sink. Nothing in these papers touches it.
- **Upkeep from income.** It never drains the bank, and every upkeep line in these papers respects that.
- **Fear never grows the fleet.** Fear is investment only (`fearSchedule`, 7549+). Academy 2 ("a faster fleet investment") and Academy 3 ("the fleet scales its investment on a clock") use wording that implies the fleet grows. Rewrite them as "the fleet re-spends".

## Academy

**A1. The Docket: FIX.**
- Charge: **duplicate.** `startResearch` and `tryStartQueue` (5299, 5318) already auto-run a queue. A docket as "one click runs the whole strip" is a queue-a-branch button.
- Charge: **timid.** The real prize is the docket-to-docket junction that changes the world, and the paper buries it. The old combos only unlocked units.
- Fix: ship "QUEUE BRANCH" (one click queues every node of a branch in `pre` order) plus two or three junctions that write a society tag through `society()` (4171). Do not rebuild the 28-node board. Each finished junction names its Fear term.

**A2. The Reveal: FIX.**
- Charge: **micromanagement-free but information denial.** `resLocked` (5284) already returns the reason string, so the plumbing is cheap. "Deep dockets carry a Fear term as soon as they are visible" punishes looking. That is an answer with no buff behind it.
- Fix: silhouettes are cosmetic only, with no hidden state. Fear terms fire on completion, never on visibility. Keep the free first-sight toast.

**A3. Lead Time: CUT.**
- Charge: **tenet.** It delays the player's own toys. Lead is 0.6x the node time on top of pay time, with 4% of IC diverted. That is a nerf with no evidence of an OP node behind it.
- The "so the player is early" rationale is a timer-based denial. PREP already rewards early research through influence momentum.

**A4. Refit Convoys: CUT.**
- Charge: **tenet.** "A billion drones cannot be refitted by a click" is a stated denial of the player's power fantasy. The upgrade is meant to hit the whole army at once.
- Charge: **perf risk.** `effDef` (3971) is deliberately identity-stable, cached per base def by an era signature (`base._upc[sig]`). A per-unit `refitted` flag defeats that cache for every unit, every frame, and the army is the thing that must scale to 9,000.
- Charge: **FALSE as a gap.** "Un-refitted units fight with old stats" is not how `applyEraUpgrades` (4916) works.

**A5. Verdicts: FIX.**
- Charge: **duplicate.** This is the Desperation verdict screens and YES/NO offers (in progress). The paper cites "the Desperation YES/NO offer code is the model", which is not in this file.
- Charge: **degenerate loop.** `finishResearch` adds `dangCap` permanently (5340). If NO "refunds 50% and removes the `dangCap` hit" after completion, the player researches, says NO, banks half the cost and lifts the cap. They can then reopen the node later at "remaining cost" and re-take the hit.
- Fix: no refund, and no `dangCap` removal after completion. Offer the two-outcome choice only on `dang` nodes. Reuse the Desperation offer UI when it lands, as a single card.

## Electronic Warfare

**E1. SIGINT Net: KEEP.**
- Verified hooks: `scanEnemyIntel` 7227 and `fearAxes` 7547. The 45-second read and the Alarm Panel (42 hits) exist.
- Radar-count scaling is the intended aura stacking. The answer is Radar-Hunters on a `norm.sigint` axis, which fits the `FLEET_INVEST` pattern (7518).
- Note: "Antenna Array" has no hits in this file. Use Radar only.
- Rename the hunters so they do not clash with the `whistler` kind (7070, the antimatter harasser), which Exotic 1 and E3 also overload.

**E2. Spoofed Scans: FIX.**
- Charge: **FALSE.** The paper offers "AIR / ROBOTIC / HEAVY / NAVAL". The real axes in `scanEnemyIntel` (7261) are `aa, lasers, infantry, robotic, navy, spaceReach`. There is no HEAVY axis.
- Charge: **held-adjacent.** It leans on `hijackMul` (6987), which is the existing ECM hijacker's odds. Do not extend the hijacker or add any player-drone hacking.
- Fix: the standing choice maps onto the real axes: AA, LASERS, INFANTRY, ROBOTIC, NAVY, SPACE. Keep phantoms as additive counts into `norm`.
- Why keep: it is the best idea in the Congress. It is a specialisation (a lie that works only on a scanning AI). It scales with volume and has a named answer (Ground-Truth Probes).
- Note: Fear invests, never grows. A misdirected investment is wasted, not refunded, which is the point.

**E3. Cold Iron: FIX (merge with Phantom Lattice).**
- Verified: `jammed()` (5623) is the enemy `e.jammer` field blinding your missiles. The paper's "lose lock exactly as your own do in `jammed()`" has the direction backwards. The code to mirror is the enemy-to-player direction.
- Charge: **duplicate in part.** v3.71 and v3.88 already let anything shoot a missile out of the sky. The bunker-buster scatter is the new part.
- Fix: cite the bunker-buster spawn path (not given in the paper) and merge in Exotic 5 as the psi route.
- Home-on-jam hulls need their own kind name, not "Whistler".

**E4. Counter-Battery: FIX.**
- Charge: **duplicate.** "Enemy bunker-buster salvos can be intercepted pre-impact" is already true (v3.88, "interception is now universal").
- Charge: **FALSE hook.** "+100% from railguns and Long Gun shells": no Long Gun in this file.
- The +60% / +100% tag is a specialisation, which is fine. Its answer, Shoot-and-Scoot, is named. It is size L because it needs a projectile-origin tag.
- Fix: drop the interception bullet. Tag by the firing hull via a source field on the projectile. Fold the idea into E1 as the top Radar resolution tier.

**E5. Datalink Exploit: FIX.**
- Charge: **held-adjacent.** It stalls hijackers inside the dome ("the hijacker's stand-off AI (line 10917) stalls"). That is a hijack rule tweak. It is fine as a single line of effect, but must not become a hacking system.
- Charge: **internal contradiction.** The pitch says "choosing where it falls", but the mechanic is a random +/-500 px.
- Charge: **TM2 core.** The formation model does not exist.
- Fix: ship only the TM1 landing shift (`doSkyfall` 6670, `phase3Skyfall` 7439) with a set bias, not randomness. Drop the hijacker interaction.

## Exotic Sciences

**X1. Swarm Dominion: FIX.**
- Charge: **FALSE scaling.** "Light hulls under 120 HP" fails fast. Enemy HP scales with `t`: `drone hp: 16 * t` (7060), `bombpod 10 + 4 * t` (7061), and `t = diff * (1 + invTime / 70)`. Drones pass 120 HP at t of about 7.5, so the node dies in the late game.
- Charge: **held-adjacent.** It is the mirror of the enemy hijacker, and it exempts claimed units from the army cap. Abolishing the cap is held. `isMechanical` units are already exempt.
- Charge: **TM2 hiding as TM1.** There is no model for flipping an enemy struct into `G.units`. `latchTick` (9879) is a shifter dive, not a team flip.
- Fix: select by kind (drone, bombpod, kamikaze), not HP. Drop the cap exemption (just make claimed hulls timed and mechanical). Rename the answer so it does not reuse "Whistler".

**X2. Rust Culture: KEEP.**
- Clean specialisation: ground hulls only, 2%/s armor loss to -60%, spreads along a column. It uses the Matrix, since kinetic and explosive fire gets better as armor falls.
- The answer (Autoclave Landers and Scorch Drops, via heat) lets lasers and plasma counter it.
- Verified hooks: `genefac` (4068) and the damage path.
- Note only: Grey Goo is a Desperation offer of the same family (a consuming swarm). Keep Rust strictly ground armor shred so the two stay distinct.

**X3. Penning Minefield: FIX.**
- Charge: **flat damage against scaled HP.** 260 damage at x2.5 is a one-shot early and nothing at Fear 4. Hull HP is `n * t`.
- Fix: scale the burst by `t` (and clump size), and state it.
- Keep: the clump trigger turns the enemy's best opening (the dense skyfall) into a payoff. The answer, Dispersal Drops, is named. Antimatter stock is shared with the strike (300 cap), so there is a real cost.
- Check against Reactor Overload: both detonate stockpiles. Keep this one strictly a clump trigger in orbit.

**X4. Reclamation Swarm: CUT.**
- Charge: **duplicate (three ways).**
  - The Nanite Foundry and Nanite Turret already fire `weapon: 'smart'` disassembling nano-bolts (4063, 4085, 5529).
  - `salvageRefund` (8789) already pays Nanotech salvage at 5 IC + 14% of max HP.
  - It overlaps Grey Goo.
- Charge: **flat damage.** 30 dps cannot touch a Leviathan at `1700 * t`.
- The only fresh part is "+1 alloy per heavy wreck". Fold that into `salvageRefund`.

**X5. Phantom Lattice: CUT as standalone, merge into Cold Iron.**
- Charge: **duplicate.** It does the same job as E3 (enemy homing weapons lose lock). Missile interception is already universal.
- Keep from it: "the psi route to the same effect" as a node variant.

## Geoengineering

**G1. Cloud Seeding: FIX.**
- Charge: **diminishing returns.** "Strikes/s = 0.4 x arrays^0.8" is a built-in cap on the stack. That breaks the rule: no caps, scale with volume.
- Charge: **flat damage.** 60 damage per strike fails against `t`-scaled hulls.
- Charge: **internal conflict.** Rain extinguishes "every fire in the zone", which kills the player's own firestorms and Burn Belts.
- Charge: **ambiguous cost.** "Manpower lowered 1% per array, capped by upkeep only" is garbled.
- Fix: strikes linear in arrays, damage scales with `t`, one clear upkeep line.
- Verified: `emitArc` (5933) exists. The storm cell, the Earthed Hulls answer and the one-button setup are good.

**G2. Ridgeworks: FIX.**
- Charge: **FALSE.** "A Rampart above elevation 0.7 stops enemy ground units cold." `passable` (1718) is `elevAt(wx) >= SEA_E - .02`. It tests water only, and no code stops ground units at a high ridge. Moats and floods are real (water blocks walkers). Ramparts are not.
- Charge: **perf risk.** Each engine would push one level step of `r: 105` every 8 s. `capLevels` (1686) evicts past 220 and each push calls `rebuildTerrainRange`. 20 engines would churn the cap and rebuild constantly.
- Charge: **duplicate** (the moat half) of The Drowning.
- Fix: engines work only Moat and Plateau (which `passable` and `isWater` already honour). Raise the level cap with the engine count. Drop the Rampart or add a real elevation block as new code (size L, TM2).

**G3. Marine Brightening ("Fog Banks"): CUT.**
- Charge: **duplicate** of the Smog Veil (a veil that blinds enemy fire).
- Charge: **a cap.** "Up to 6 ships" caps the stack, against the no-stacking-caps rule.

**G4. Prescribed Inferno ("Burn Belts"): CUT.**
- Charge: **duplicate** of Scorched Earth (a standing burn zone on the ground).
- Charge: **duplicate** of the existing Firestorm strike (`igniteFirestorm` 9634, with AUTO silos).
- Charge: **a hidden cost.** "Stability cap drops 0.1 per 100 firestorms" and friendly fire of 70 HP/s on your own units make this a per-belt babysitting task.
- If the President wants an automatic belt, build it as Scorched Earth's auto-station and leave the stability tax out.

**G5. Quagmire: CUT.**
- Charge: **duplicate** of The Drowning (ground sinks).
- Charge: **FALSE hook.** "`isWater` for the sinking rule": `isWater` (1716) tests terrain, and no sinking rule exists.
- Charge: **flat damage.** 15 HP/s on heavy hulls does nothing to Leviathan-class hulls at `1700 * t`.
- The slow (x0.4) is the only fresh effect. Fold it into Ridgeworks' Moat as a shallows band if wanted.

**Planet Scar (shared system).**
- It is a new global stat painted through `soc.sky` (`society()` 4171). It overlaps the society tag from the Megaproject Ledger and the verdict screens.
- Its triggers are mostly cut or merged, so the stat has nothing to count.
- Do not build it unless Cloud Seeding and Ridgeworks survive. If it does, reuse the society tag instead of a new number.

## Held items

- **Drone pilots / hacking of player drones:** E2 (`hijackMul`), E5 (hijacker stall) and X1 (claim of enemy drones) all touch the hijacker. None proposes new player-drone hacking, but each needs a one-line note that the hijacker is not extended.
- **Market/Command:** no proposal touches it.
- **Held gambits:** no proposal touches them.
- **Army cap:** X1's cap exemption is the only touch. Drop it.

## Duplicates of the Desperation offers

| Proposal | Duplicates |
|---|---|
| Fog Banks (G3) | Smog Veil |
| Quagmire (G5), Ridgeworks Moat (G2) | The Drowning |
| Reclamation Swarm (X4), partly Rust Culture (X2) | Grey Goo |
| Burn Belts (G4) | Scorched Earth |
| Penning Minefield (X3) | brushes Reactor Overload; keep it a clump trigger |
| Verdicts (A5) | verdict screens and YES/NO offers |

## Merges

- **Cold Iron (E3) + Phantom Lattice (X5)** become one anti-guidance node with a Defense route and a Psi route.
- **Counter-Battery (E4)** becomes the top tier of **SIGINT Net (E1)**.
- **Reclamation (X4)** salvage perk is folded into `salvageRefund`. The rest is cut.
- **Verdicts (A5)** is folded into the Desperation verdict card, not a second system.

## The five best proposals, ranked

1. **Spoofed Scans (E2).** It is the only proposal that attacks the fleet's own read of you, so the Fear system becomes the battlefield. It scales with volume, it is a pure specialisation, and its answer (Ground-Truth Probes) is concrete.
2. **Rust Culture (X2).** Clean "anti-one-thing" design: a ground-only armor shred that spreads, with a named heat answer. It makes the bio branch finally matter against machines.
3. **Penning Minefield (X3).** It turns the enemy's densest opening into a payoff and teaches it to scatter. It needs `t`-scaled damage, but the idea is the best use of antimatter so far.
4. **Cold Iron + Phantom Lattice (E3 + X5).** One merged node that blunts the opening barrage and the missile salvos. It gives Defense a real doctrine and has a clear answer (home-on-jam hulls).
5. **SIGINT Net with Counter-Battery (E1 + E4).** Radars finally do something at volume, in the spirit of the 33-radar stack. It also gives the player the Alarm Panel read of the fleet's plan.

Honourable mention: the **QUEUE BRANCH and junction** half of The Docket (A1). The junction idea, a combo that changes the world, is the single most-wanted research change in the reference notes.
