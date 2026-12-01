# Seat 5: BIO. The Adversary's paper

*Against the Keeper's paper `bio.md`. All line numbers are `title.html` on this branch (14,804 lines), re-read for this paper. "HELD" marks anything that rests on the weighted army cap or the training system, which the President is designing separately. Those entries cannot be settled here.*

## Opening

The Adversary of Bio speaks. The Keeper's paper is careful and most of its numbers hold. Costs, the x1.6 research multiplier, the x6 cap, the stability floor, the shield code and the upkeep path are all real. But the paper's three loudest proposals each rest on a claim I could not confirm. The Transhumanism rework starts from a false premise. The Clone fix prices the unit against a drone figure that is three times off and ignores how the enemy already counters bio mass. The Titan buff names an enemy answer that the code does not support. I attack those first, then list every FALSE claim with its real line, then defend, prosecute and add what was missed.

---

## 1. Fact-check

Each line below is a Keeper claim I re-grepped. TRUE claims are not listed unless they matter. Summary: about 60 line citations checked. Most are right.

### FALSE or materially wrong

1. **FALSE: "the player is told 'Unlocks the Cybernetic Legion'" (Transhumanism entry, and top 1).** The `eff` string at `4144` reads: "★ Bio + Robotics. +20% armor & damage. Unlocks the Cybernetic Legion." The +20/+20 is stated up front. The node's problem is that it is only a flat stat plus a unit, not that the buff is hidden. The unit stat card also lists the research multipliers (`12335`: `rm.push(['Damage', G.mult.dmg])`, `['Armor', ...]`). The premise that the buff is silent is wrong.
2. **FALSE: "the biggest flat global buff in the tree" (Transhumanism).** Antimatter gives `mult.dmg += .4` alone (`4135`, cost 300 before x1.6). Particle Beams gives `+.25` (`4158`). Transhumanism gives `.2` damage plus `.2` armor (`4144`). It may be the biggest two-axis buff for the price. It is not the biggest buff. These multipliers also add into `(1 + G.mult.dmg)` (`10413`), so +.2 is a modest step on a late stack.
3. **FALSE: Gene Facility's HP hook covers "every new Shock Trooper, Infantry squad and Clone" (Mandatory Augmentation).** The hook at `4896` is `if (d.bio && bmod().bioQual)`. Infantry is not in `UNIT_FAM` (`3989-3991`), so it is not bio. Infantry is also a squad (`SQUAD_LOADOUT.inf`, `4589`) and routes to `spawnSquad` (`4888`). `spawnSquad` computes its own `hp0` (`4727`) and never reads `bioQual`. The option as written would not touch Infantry.
4. **FALSE: `society('machine')` as a Transhumanism flavour.** Space Age already calls `society('machine')` in its `apply` (`4128`). Anyone who has the Space Age gets no change. Anyone without it gets a sky tint and a -10 cap. The only other `society()` callers are Superhumans (`4146`) and the definition (`4171`). `G.society` is a single slot, last write wins, and the dystopia event also writes it (`1147`). So the Keeper's Verdant bonus can be overwritten by Mandatory Augmentation or by the dystopia choice, silently. The paper never mentions this.
5. **FALSE: "a drone body eats 0.35" (Clone entry, `4426`).** `deriveWeight` returns `.35` per unit order (`4426`). A Combat Drone order is one `G.units` entry of 3 bodies (`cdrone` `grp: 1`, `SQUAD_LOADOUT.cdrone` `n: 3, swarm: true`, `4590`). `unitWeight` for a swarm is `swarmBodies(u) * (.35 / 3)` (`4432`), about 0.117 per body. A clone at `wt: .35` would weigh three times as much per body as a drone body. The Keeper's "same as the drone family" is wrong by a factor of three. **HELD (weighted cap).**
6. **FALSE: Titan "39 HP/s" regen and "1,300 HP".** The Keeper's own opening facts say friendly spawn HP is `0.66 x def` (`4896`). A Titan fields at 858 HP. 3% of that is about 26 HP/s, or about 35 HP/s after one Gene Facility. The 39 figure uses unscaled HP.
7. **FALSE: "regeneration ticks only help between fights" (Titan enemy answer).** The heal at `9952` is `if (u.hp < u.maxHp) { ... if (u.d.regen) h = Math.max(h, u.maxHp * .03) ...}`. It runs every frame for every unit and is not gated by combat. The Keeper's enemy answer is invalid as written. See Test the tenet below.
8. **FALSE: "Housing Blocks are already the autofleet's declared bunker-buster target" as the answer to the Verdant housing bonus.** The arrival event's text names Housing (`1141`). But the actual targeting score, `busterScoreBase` (`9492`), gives Housing 26, the lowest tier above 12. Gene Facility and Cloning Facility score 72, DEF buildings 52. The code does not aim the busters at housing. The "answer" is flavour only.
9. **FALSE: "the player gets one unit and a sky tint" for ~2,360 influence (Superhumans).** The sum is correct (96+176+88+384+176+448+480+512 = 2,360). But the chain also buys the Space Age (+70% IC, `4128`), the Shield Generator (`4157`), Fusion (+45% IC, +5 influence/s, `4127`) and Miniaturized Shielding, which gives every capital and naval hull a shield and also re-shields fielded hulls (`4164`, `4919`). For a Space-going player the marginal cost of Superhumans is 96 (Biotech) + 512. The Keeper's framing overstates how badly the branch is priced.
10. **FALSE: "The cadre cap shave has no readout" (Broken or invisible 7).** The HUD shows it: `13520` appends `⚡−3N` with a tooltip "N Superhuman Cadres — each lowers your max stability by 3%". The real defect is the opposite. After the floor of 20 the readout keeps climbing while the cost is not being paid, so it overstates the price.
11. **PARTLY FALSE: "a single huge rail shot is wasted on [the shield], no overflow into HP (`5839` returns right after)."** True for `_hurtCore` (`5839`). But the lance path pre-credits shield absorption and lets overflow reach the hull (`11185`: "any overflow carrying through"). The claim holds for ordinary hits only. The Keeper should not list it as a general property.
12. **FALSE: Heavy Foundry at `4064`.** `4064` is a comment. The building is at `4053`.
13. **MISLEADING: "Shock Trooper ... about twice the damage per body" of Infantry (Shock entry).** The Keeper compares one 11-dmg shot per 0.99s. Infantry fires bursts: `burst: 3` (`4589`), and `m.burstLeft = cfg.burst` (`10448`) fires three rounds per cycle. A rifleman is closer to 33 dps at 11 per round. A 100 IC Infantry order is 3 bodies, one of them an AT specialist (`atDmgMul 1.6`). So Infantry's dps per IC is well above Shock's 0.36. Shock still wins on HP per body and per IC. "Best value in the early game" is true only on HP. **Verdict on the Shock KEEP is unaffected, but the comparison text must not reach the player.**
14. **MISLEADING: Cadre "twice the dps" of a Falcon.** The Falcon is a flight of 3 bodies (`SQUAD_LOADOUT.fighter`, `4591`): a lead plus two wingmen at 0.55 damage each. A Falcon flight is about 30 dps of rockets, not 16. The cadre at 40 dps is about 1.3x, not 2x. It is still far cheaper at 70 IC. The conclusion survives, the number does not.
15. **MINOR: "readers of `G.society` are 1032, 1123, 12968".** There is also the stats snapshot at `12721`. This changes nothing.

### Confirmed (spot list, so the Clerk can trust the rest)

Costs x1.6 (`4167`); Biotech/Transhumanism/Cloning/Titans/Superhumans 96/288/240/512/512; x6 cap and `armyCap` (`4433`); `defWeight` tiers (`4423-4431`); `bioQual` and `costBio` (`4896`, `4469`); `cloneFast` boolean (`5269`); `isMechanical` single caller (`5271`); `dangCap` (`5340`); unrest offset (`5326`); stability cap formula (`8128`); `G.superN` (`8127`); upkeep path (`8110`); hangar count (`4448-4450`) and refusal toast (`5259`); `G.synOn` read nowhere (only `4217`); tip at `12645`; jet laser CIWS (`9988`, 0.6s, 95 px, 6 damage); beam ceiling .62 mesosphere (`5126`); Titan def (`3907`); Cloning and Gene Facility defs (`4066`, `4068`).

---

## 2. Entry-by-entry

### Research nodes

**Biotechnology: KEEP.** Agree. The "+6% max stability" text fix is right (`8128`: `.2 x 30`). No dispute.

**Transhumanism: REWORK. I dispute the design, not the instinct.**
- The instinct is right: a combo that only unlocks a unit is the President's own complaint. The node should change the world.
- The premise is wrong (FALSE 1, 2). The cost 288 for +20/+20 is a decent but not extreme deal.
- Of the three options, only **Volunteer Program** is clean (-25% on one unit, no side effect). **Mandatory Augmentation** has three defects: the HP hook does not reach Infantry (FALSE 3), the `machine` society is a no-op for Space Age holders (FALSE 4), and the -10 cap hit stacks with Cloning's -8, Superhumans' -8 and `fearCapPen` on one cap that floors at 20 (`8128`). **Decline** is not a choice, it is the current node.
- The merge with the event at `1148` is right for one reason the Keeper missed. That event is `once: true` and fires at `prepTimer <= 35` (`1140`). A player who has not finished Transhumanism by about T-35 never sees the choice. It is a rarely seen button, so folding it into a standing choice costs nothing.
- **Adversary's counter-proposal:** keep the Volunteer idea (a real, visible discount). Make the second option a bio-family one that does not depend on society state: for example, "Cyborg Draft: Cybernetic Legions train 2 per order at +1 manpower each". Do not use the `machine` tint. This needs a numbers pass. **Enemy answer** for any such buff: the infantry counter (see Missed 1).
- **Dependency:** the Volunteer cost cut touches no cap. Mandatory Augmentation depends on the cap floor only indirectly. Not HELD.

**Cloning Vats: UPGRADE (text only).** Agree it is a text fix, but the verdict label is wrong: nothing about the node changes, so this is KEEP with a text edit. The real figures (+60 cap, -8% max stability) are right. **HELD:** "+60 army cap" in the proposed `eff` is a figure from the weighted cap. If the cap is redesigned, the text must follow.

**Superhumans: REWORK.**
- I accept that Verdant does nothing (confirmed: `society('verdant')` at `4174` only sets sky and tint; no code branches on `'verdant'` except the generic event gate at `1123`).
- I reject the fix as written. The housing bonus gets the wrong answer (FALSE 8), and a bonus gated on `G.society === 'verdant'` is lost when any later `society()` call or the dystopia event overwrites the slot (FALSE 4).
- **Counter-proposal:** do not gate on the society label. Attach the benefit to the research itself, as with every other node (`apply`). Or give Verdant its own flag so a later society change cannot erase it. The existing event system already supports `req: { society: 'verdant' }` (`1123`). A Verdant-only event with a real choice would make the state matter and costs almost no code. That also answers the President's "decision chains and news popups" complaint directly.
- Dispute "one unit and a sky tint" (FALSE 9).

**Living Titans: KEEP.** Agree. Note the eff text "+8 army cap" is the only text that must wait for the cap redesign. **HELD.**

### Units

**Shock Troopers: KEEP.** Agree. One addition: the Shock Trooper has no squad definition (not in `SQUAD_LOADOUT`), so an order of 6 is six separate `G.units` entries, each a separate AI think. That is fine at present, but it is the same perf shape that the swarm system (`4681`) was built to avoid for drones.

**Cybernetic Legion: KEEP.** Agree. Prosecute one omission: the Cyborg is `['mech', 'bio']` (`3991`), so `unitCost` subtracts both `costMech` and `costBio` (`4469`). Deep-Ore (-15% mech), the Gene Facility (-15% bio) and the Battle-Droid Foundry's `mpAll` all stack on it. Android only gets the mech discount. The Keeper's "11% more IC" for a clear step up is understated once buildings are up. This is intended stacking, but the paper should have said so.

**Clone Battalion: REWORK. I dispute the claim, the number and the safety.**
- The Keeper says the clone "loses on every axis except manpower". Check: HP per IC is 34/28 = 1.21 for Clone against 70/60 = 1.17 for Shock. That is a tie. Manpower per body is 2 against 9 raw (3 against 15 after the x1.7). That is a 4.5x gap, not a small one. Damage per IC is lower (0.29 against 0.36). So the clone loses on damage per IC and wins everywhere else. It is a cheap-manpower unit, as its text says.
- Late-game IC is moot. `unitCost` applies a production-building discount of up to 78% (`4466`: `disc = max(.22, ...)`) plus facility discounts, floored at 8 IC (`4470`). Clones hit the 8 IC floor easily. The binding limit is the army weight, which is exactly the HELD part.
- `wt: .35` is priced against a wrong drone figure (FALSE 5). At .35 per body a clone is three times heavier than a drone body. Three times heavier is not necessarily wrong, but the Keeper's justification is.
- **Perf risk the Keeper never raised.** Clones are not swarms. Each is its own `G.units` entry. The ARMY_WEIGHT_MULT comment says pure drone mass "walls out around ~1,500-2,500 bodies" (`4416`) because drones are one swarm object. At .35 a clone army could reach thousands of single entries. `bgEligible` (`4832`) is a visual grouping and its own comment says it exists for performance; it does not merge simulation. The proper fix is to make the Clone a swarm (`SQUAD_LOADOUT`, `swarm: true`), not to lower its weight.
- **Enemy answer is stronger than the Keeper says.** The fleet already adapts. `scanEnemyIntel` counts every bio unit as infantry (`7248`), and a bio-heavy army (about 20 units and 1.4x the next element, `7258-7260`) makes the fleet favour gunships and bombers (x2.5, x1.5) and pelters (x2) (`6988`). Mass clones make this permanent. That is a real, existing answer and should be named.
- **HELD:** the weight is the whole proposal. Do not decide it here.

**Superhuman Cadre: REWORK (cost shape).** I accept the direction and dispute the evidence.
- The floor argument holds: at `8128` the cap is clamped at 20. With Cloning, Superhumans and Biotech the base is 65 - 16 + 10.5 = 59.5 before buildings, so the cost vanishes around cadre 13 to 30 depending on Comms and Propaganda. "About 15 to 20" is fair.
- But the hangar cap is a real, scaling brake the Keeper underrates. Cadres use hangar slots (`4450`, 6 per Airbase). 40 cadres need 7 Airbases. The Keeper treats this as a missing text line; it is also the brake that makes "scale with volume" already partly true.
- The upkeep of 0.5 IC/s matches the capital ratio (a 1,700 IC ship pays 17 IC/s, `3897`). I support it. But it is a nerf and the Keeper brings no evidence of "blatantly overpowered" beyond a two-unit stat compare (and one of those numbers is wrong, FALSE 14). The tenet allows "a real cost (upkeep/logistics)" for something too strong. Make the case with a headless run or do not ship it.
- **Alternative the Keeper did not consider:** the original design charged influence, not IC (the CLAUDE.md reference: `-2 x superhumanCount` per second). A cost in influence per second would hit the stale research currency the President called "stale". That is a design call for the President, not a fact.
- The shield text and the "reflects" claim are right (`5837-5840`, ds at `3905`).
- Proposed text has 5 sentences. The house style is 1 to 4. See Text pass.

**Titan: UPGRADE. Power creep with an invalid answer.** See section 4.

### Buildings

**Gene Facility: KEEP.** Agree it works. Prosecute the invisibility the Keeper noted: the HP bonus is not shown and does not apply retroactively. I would side with the Keeper on a buff row. I would **reject** retroactive application to fielded units. A free permanent HP gain on every Titan and Cadre already on the field when a facility finishes is a power gain the Keeper did not price. It is also a mid-fight max-HP jump. Show the bonus, apply it to new units.

**Cloning Facility: KEEP with the small change.** Agree on volume scaling. Dispute the implementation: `mechFast` already applies to clones through `isMechanical` (`5271`, `d.clone`). If `cloneFast` becomes `max(.3, 1 - .5n)` and `mechFast` still multiplies, build time can fall to about 0.09 of base (0.3 x 0.3). Cap the product or drop the clone from `isMechanical`. **HELD:** its "+48 army cap" text.

### Systems

**Superhuman stability shave: REWORK.** See Cadre. The HUD readout exists (FALSE 10).

**Dangerous research cap shave: KEEP.** Agree. Add: cap clamp interactions are for Systems.

**Verdant society: REWORK.** See Superhumans. Do not gate benefits on a slot that others overwrite.

**Bio family tag: KEEP.** Agree. Add that the enemy reads this tag (`7248`), so it is also the hook for the enemy's counter.

**Transhuman event choice: MERGE.** Agree (see above).

**Achievements: KEEP both.** Agree.

---

## 3. Defend: anything the Keeper cut that the President might love

The Keeper cuts nothing. Two proposals lose something the President may love, so I defend them:

- **Clone mass (spectacle).** The President loves "9,000 units fighting". A cheap clone that is a few IC and 3 manpower is the most direct way to get there. The Keeper's `wt: .35` aims at the right feeling. I defend the goal and reject the means (perf, price). Make clones a swarm and the 9,000-body fantasy costs one `G.units` entry per 48 bodies.
- **The Cybernetic Legion's identity.** The Keeper's Mandatory Augmentation turns the Legion's research into a society that bends the whole army (bonus HP to Shock, Infantry, Clone). The Legion is the node's reason to exist (a hard, elite human-machine unit). Keep the Legion as the centre of the choice, not the whole army.

---

## 4. Test the tenet

| Proposal | Verdict | Reason |
|---|---|---|
| Titan `regen: true` (3%/s) | **Power creep, answer invalid** | The Keeper says regen "only helps between fights". It runs always (`9952`). A Titan under chip fire heals about 26 HP/s base, 35 with one Gene Facility, and scales with every facility (HP x1.35 each). "Burst" is still the answer, but the Keeper must say so correctly. Consider 2%/s, or regen that stops for 3 seconds after a hit. |
| Cadre upkeep 0.5 IC/s | **A nerf, defensible, thinly proven** | Tenet #1 allows a real cost. The case needs a headless run, and the dps and cost numbers need fixing (FALSE 14). Not blatant on the evidence given. |
| Clone `wt: .35` | **A buff with a named answer, wrongly sized** | The enemy's answer exists and is better than the Keeper's (area bombardment via the infantry counter, `6988`). But the sizing rests on a drone figure that is three times off. **HELD.** |
| Verdant housing +1 MP/s | **A buff with no answer** | Housing is not targeted (FALSE 8). Fix or name a real answer. |
| Verdant half-rate bio regen | **Power creep stacked on Titan regen** | Titan and Cadre would both heal for free in combat. Two regen buffs plus Nanite Foundry `auraHeal` plus `allRegen` all feed `max(h, ...)` (`9952`), which means they do not add, only the biggest wins. The Keeper's note about "not double-buffing" is true because of `max`, but then the Verdant regen adds nothing for any unit that already has 3%. For Titans it is dead text. |
| Mandatory Augmentation (+40% HP) | **Power creep if it worked** | It is a flat +40% HP on the main infantry line, on top of Gene Facility's +35% per building. The Keeper's answer ("explosive weapons") already applies to everything. Because it does not work on Infantry (FALSE 3), the net effect today would be only +40% on Shock and Clone, which stacks with Gene Facility. |
| Gene Facility retroactive `bioQual` | **Hidden buff** | Not tied to any cost or answer. |
| Cloning Facility `cloneFast` stacking | **Fine, with a floor** | See above. |

---

## 5. What the Keeper missed

1. **The enemy's real answer to bio mass.** `scanEnemyIntel` counts every `d.bio` unit as infantry (`7248`). With ~20 bio units and a 1.4x lead (`7258-7260`) the dominant element is "infantry" and `counterBias` gives `kindWeights { gunship: 2.5, bomber: 1.5 }` and `groundWeights { pelter: 2 }` (`6988`). Cadres (air) and Titans count as infantry too, and Cyborgs and Shapeshifters (`bio + mech`) count as both infantry and robotic (`7248-7252`). The paper cites "bombpods, pelters, earthbreakers" as the answer. The code has a stronger, adaptive one. Every buff in this seat should cite it.
2. **Production discount compresses the IC economy.** `unitCost` (`4466-4471`) applies up to a 78% factory discount, then facility discounts, floored at 8 IC. All IC comparisons in the paper (dps per IC, "clone reaches 0.58 dps per IC") ignore this. Late game, the binding limit is manpower (3 per clone, 15 per Shock) and the cap. **HELD.**
3. **Society is one slot.** Space Age writes `machine` (`4128`), Superhumans writes `verdant` (`4146`), a prep event writes `dystopia` (`1147`). The Keeper proposes two society-gated features without noting that any of them can erase the others.
4. **A Verdant event.** `req: { society }` is already supported by the event gate (`1123`). A choice event for Verdant would be the cheapest real answer to "society states are a sky-colour change".
5. **Two cost axes on the Cyborg.** Both `costMech` and `costBio` apply (`4469`), as does `mechFast` through `isMechanical`. See Cyborg above.
6. **Shock Trooper and Clone are single entries.** Not squads. Relevant to perf at the weights the Keeper proposes.
7. **`isMechanical` has exactly one live caller (`5271`).** The Keeper says delete the clone clause "or the whole helper when Automation decides". That is the right call and a one-line change; it should be done with the `cloneFast` change, not left open.
8. **Superhuman `lore_super` counts queued units** (`12179`), including Shapeshifters. The Keeper treats this as a harmless joke medal. It counts at queue time, so it can be earned by queuing and cancelling. Not worth a fix. Mention only.
9. **Ally hires reuse the bio keys.** `ALLY_UPGRADE.inf = ['shock']` (`9169`). Allied units are excluded from the cap (`5204`). So Biotech is a free upgrade for the ally package. Not a defect, but any Shock Trooper stat change moves the allies too.
10. **The Keeper's text pass has two style problems.** The Cadre text is 5 sentences (the house rule is 1 to 4). The Cloning Facility text claims "build twice as fast" while the paper proposes a different formula (`max(.3, 1 - .5n)`), so the card would be wrong the day the change ships.

---

## 6. HELD flags

Entries that depend on the weighted cap or the training system. Do not tick these until the cap design lands.

- Clone `wt: .35` (Clone entry, Keeper top 2).
- "+60 army cap" in the Cloning `eff`; "+48 army cap" in the Titans and Cloning Facility text; the Housing text (Keeper Broken 1, top 5).
- Titan weight 6 and the tip text at `12645` (Dead weight).
- The Cloning Facility's +8 `capb`.
- Any text that states a weight (Shock, Cyborg, Clone, Titan cards).
- The Cadre hangar slot is **not** HELD (air command is separate from the army cap).

---

## 7. The Adversary's top 5

Ranked by how far I am from the Keeper.

1. **Transhumanism rework: right instinct, wrong build. My verdict: REWORK, but redesign the options.** The premise "the player is told only about the unit" is false (`4144` states +20/+20). The `machine` society adds nothing for anyone with Space Age (`4128`). The +40% HP hook does not reach Infantry (`4723`, `4896`). Keep the Volunteer idea, replace Mandatory Augmentation with a Legion-centred option that needs no society, and fold in the event at `1148`, which most players never see (`once`, `prepTimer <= 35`).
2. **Clone `wt: .35`: do not ship on this evidence.** The drone figure is three times off (swarm weight `.35/3`, `4432`). Clones are single entries, so a low weight risks the perf the swarm system exists to avoid (`4681`). The real answer is making Clone a swarm, and the enemy already counters bio mass (`7248`, `6988`). **HELD** on the weighted cap; send the Keeper's idea to the cap design with these three facts.
3. **Titan regen: the enemy answer is false.** Regen is continuous, not between fights (`9952`), the HP base is 858 not 1,300 (`4896`), and Gene Facility stacking multiplies it. Accept a smaller regen (2%/s) or a regen that pauses after a hit. Do not accept the Keeper's stated answer.
4. **Verdant: do not gate bonuses on a shared society slot.** `G.society` is overwritten by Space Age (`4128`), the dystopia event (`1147`) and any future choice. Housing is not what the buster scoring targets (26 against 72 for facilities, `9492`). Attach the benefit to the research, or give Verdant its own flag, and add a Verdant event through the existing gate (`1123`).
5. **Cadre upkeep: agree on direction, reject the evidence and the "invisible" claims.** The HUD does show the shave (`13520`), the hangar slot is already a real brake (`4450`), and the Falcon comparison ignores the wingmen (`4591`). Run a headless fleet test before the upkeep ships. Keep the 0.5 IC/s. Fix the readout so it stops climbing after the floor, and consider an influence-per-second cost as the alternative.
