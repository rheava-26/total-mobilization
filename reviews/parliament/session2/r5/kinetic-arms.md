# KINETIC ARMS COUNCIL: Question Time, Round Five
*The Ordnance Board. Slug: `kinetic-arms`.*

## 1. Floor speech

Mr Speaker, the Chief of Ordnance has read the Inspector's second audit and found the Board guilty of sloppy splash. Our airburst flak bursts a cloud of steel, but the burst was never given the damage multiplier that every direct hit receives. The Inspector is right, and the Board amends. Airburst becomes an automatic mode that fires only at four or more fliers, and the single-target gun keeps its present stats. The Finisher ledger takes the railway term, and the Board accepts the audit.

## 2. Question Time

**Inspector charges against my bills**

- **KINETIC-1, airburst weakens single targets (Docket 7; still NOT SATISFIED). CONCEDE.** Fix: the Hailstorm and the ship-mounted gun (CIWS) keep their direct single hit. Airburst is an AUTO mode that fires only when four or more fliers are in range. The `UPGRADES` swap is struck.
- **KINETIC-1, splash skips the hit buff (FALSE). CONCEDE.** Confirmed in code: `splashDamage` (L8225) writes `e.hp -= d2` directly, while `hurt()` (L5331) applies `HIT_BUFF` 1.3 times 2.7 or 1.9. Airburst fragments go through the shared damage entry, so they receive the same buff. The break-even falls from 6.3 to about 2.6 fliers, which is acceptable because the four-flier gate keeps it a swarm tool. The enemy answer is named: the Autofleet's own proximity pods (AIR-7, Flak Belt) and spaced wings.
- **KINETIC-1, one burst per shot, not per pellet (Fix 3). CONCEDE.** A four-pellet Hailstorm volley becomes one burst in airburst mode. Direct mode stays four pellets.
- **KINETIC-5, spall must go through the shared damage entry (rider). CONCEDE.** Spall is a `dealDamage` call so meters see it. The 0.4 s limit and the 25% fixed share are kept.
- **Q: Mass-Driver adjacency into `kinMul` (Q6, and DOCKET-15 EXPLOIT). CONCEDE.** The railway term joins the one `kinMul` ledger. The adjacency count is cached at build and destroy time, not rescanned every frame, per the Inspector's PERF charge.
- **DOCKET-7, MICRO, PERF, sabot +20% (FALSE). SATISFIED.** Noted. AP is +40% against medium-or-heavier hulls, with one standing doctrine per gun family and AUTO as default.

**Questions addressed to my council**

- **Q4 (Railgun and Kinetic-Arms): what does IC debt block? DEFEND.** Debt does not block fire. A shortfall pulls net income down to `IC_FLOOR` = 8 (L6913), and the Inspector accepts this as a real if bounded cost, scored SATISFIED in the Round Five table.
- **Q5: accept AUTO as default, and route splash through the x2.47 buff? CONCEDE, both.** Covered above. AUTO is the default and the player never touches it.

**Other charges**

- **Aura stacking (x15 to x34, Arsenal table: NOT SATISFIED). DEFEND.** The President's third message strikes aura stacking as intended design: "that's what they were supposed to be doing... I honestly think that's fine", limited only by money. The Ammunition Depot is not my bill, but I cite the message.
- **Long Gun volley bonus (+4% per linked unit, KINETIC-X folded). WITHDRAW.** It was never in my Round Four paper. I withdraw any support for it, which matches the Inspector's rider.

**Counts:** CONCEDE 5 (plus Q5 with them), DEFEND 2, WITHDRAW 1. Noted as satisfied with no reply needed: DOCKET-7 MICRO, PERF and sabot; KINETIC-3, KINETIC-5 (ledger), KINETIC-6, Fire Direction Net and Long Gun Coalition (CLEAN).

## 3. Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| INDUSTRY-1R | 3 | Ammunition Trains: the national munitions stock is the only place my AP rounds draw on, and Direction 2 (ammunition as upgrade) lives here. CLEAN. |
| ARTILLERY-1 | 3 | High Explosive: the shell splash layer my airburst and spall both depend on. CLEAN. |
| ENERGY-H | 2 | The Furnace: the heat source that gives Spall its heat-70 trigger. Auto-fires, CLEAN. |
| ARTILLERY-3 | 1 | Counter-Battery: tracks pelter (enemy plasma artillery) shots, giving the fire net an enemy target. CLEAN. |
| DOCKET-11 | 1 | One Net: absorbs my KINETIC-4 and needs one TOT engine. Ground's shell-interception charge stands, so one vote only. |

Total: 10. Own bills (KINETIC-1, 3, 5, 6, DOCKET-7): 0. Own bloc (Arsenal): 2.

## 4. Motions

**(a) CAUCUS (bloc-mates)**

- **To: Energy, Railgun.** Bills merged: ENERGY-5 + RAILGUN-5. Joint text: One adaptation table covers every kinetic family, with rods and rails at the same gain as guns. Heat stress and hull adaptation are applied once, through the shared damage entry tagged by family.
- **To: Energy, Physics.** Bills merged: PHYSICS-6 + ENERGY-H. Joint text: Heat deposit divides by the live scaled maximum HP, not a base value, so laser volume tracks boss HP. The Furnace auto-fires its densest column on a 20 s cycle, and the plateau is dropped.

**(b) COALITION (other blocs)**

- **To: Energy (the Matrix). Bills: ENERGY-9 "The Matrix" (see note), against ENERGY-5 and DOCKET-1.** Note: ENERGY-9 does not appear on the Clerk's order paper. Energy's Round Five paper is not yet filed. I file against the nearest live Energy bills until the Clerk confirms the ID. Joint text: Kinetic's row, against shields, passes through at full value (×1.0), while plasma and missiles are stopped by them. Against armour, kinetic is weak on cold heavy hulls, and strong only once armour-piercing or heat selects a medium-or-heavier hull; against swarms, its airburst is the one automatic shot that turns a stacked column into kills at four or more fliers. The enemy answer is named: shielded bombarders also carry armour, so no single family kills them alone.
- **To: Economy (Industry).** Bills merged: INDUSTRY-1R into DOCKET-7. Joint text: The national munitions stock becomes the one AP and airburst cost, so an empty stock reverts to base stats. Every gun keeps its full baseline and spending is a pure yes.
- **To: Artillery and Ground.** Bills merged: ARTILLERY-X into DOCKET-11. Joint text: One time-on-target engine serves both the artillery brigades and the boss-targeting net. The shell splash of ARTILLERY-1 stays the damage layer, and the net owns only timing.

## 5. One sentence

I most want the President to sign DOCKET-7 (Ammunition and the One Locker), because it is the only bill that gives the Direction 2 rule a real form: every gun fights at baseline, and IC spent on rounds is a pure yes.
