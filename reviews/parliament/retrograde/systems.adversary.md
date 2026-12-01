# Seat 14: SYSTEMS (the Adversary's paper)

*I attacked the Keeper's paper `systems.md` against `title.html` (14,804 lines, read-only) and against `ROADMAP.md` and `CLAUDE.md`. Every line number below was read, not copied. The Keeper did not check two numbers that carry the paper: the districts per city and the "six dead cities" sum. I did both.*

I am the Adversary of the plumbing. The Keeper's audit is mostly honest. The dead-code list, the false-text list and the stability-cap entries all hold up. But the paper's two biggest asks, **stop buildings costing influence** and **make the district penalty decay**, both rest on weak ground. The first removes the one brake that still bites a rich player and breaks the President's own stated rhythm for winning. The second solves a problem the Reconstruction Depot already solves, and it leans on an enemy "answer" that does not exist in the code. Three more UPGRADEs are power gains with no real enemy answer. I would approve the small repairs and hold the big calls.

---

## 1. FACT-CHECK

### Checked and TRUE
- `stabCap` formula, regen/drift, boss and withdrawal gains: L8128, L8129, L8824, L7486.
- Cap buildings 0.5 / 1.1 / 0.3 times 14: L3998, L3999, L4026. Unrest buildings: L4065, L4082.
- Nine dangerous nodes sum to 72 (10+5+6+8+8+5+8+10+12): L4135-L4153.
- `psionicrelay` `econ.inf: -2` is never read. The tick loop reads only ic/mp/res/stab/cap (L8104), and `grep "econ.inf"` finds nothing else. Confirmed.
- `G.res` is written once (L8125) and never read. `mult.res` has no setter. Confirmed.
- No unit def sets `builder` (`grep "builder:"` and `"builder ="` both empty). About 36 lines still test it. Confirmed.
- All the no-caller functions: `nearestIdleConstructor`, `countQueued`, `prodListFor`, `applySafeMode`, `hideBanner`, `tutSwitchTab`, `xfFlush`, `blip`, `SQUAD_HITBOX_R`, `wyAt` each appear once. `autoCamY` appears twice, the second being a comment (L8461). `applySafeMode` really is superseded by Photosensitivity Mode (v4.12.1), so it is safe to cut.
- `G.dystopia` is never set true (only L4210 sets it false, L8122 reads it). `society('dystopia')` has no caller. Confirmed.
- Manual lines L771 and L785 still say "0 stability you lose". HUD influence tooltip (L854) wrongly says influence "caps your army size". HUD cell (L13517) prints army weight. Confirmed.
- `infCostOf` is `round(ic*.035)+2+3*dig` (L4509). Curtain Wall 3, a 300 IC building 13. Confirmed.
- Army cap reads banked manpower (L4433). Confirmed. Upkeep clamp `.6` (L8119). Confirmed.
- Terrain numbers: 35 IC, r 105, +.45, -.55, cap 220 (L4543-L4553, L1686). Confirmed.

### Keeper claim 1 (4 districts per city): TRUE, with two facts the Keeper left out
- `buildCity` makes `n = max(3, round(w/42))` (L4306). Cities are built at `w = 150` (L4250). `round(150/42) = round(3.57) = 4`. A dead city is one whose districts are all dead (`ct.hp` is the sum of district HP, L4329-L4330), so a dead city is 4 lost districts, a −10 penalty. True.
- Megacities (15 districts, −37.5) cannot appear at start. Seeded cities keep `MIN_CITY_SPACING = 360` apart (L1649), and a merge needs a gap under `(150+150)*.5+140 = 290` (L4319). Fusing only happens if the sprawl logic is bent.
- Each district has only 175 HP (`perHp = round(700/4)`, L4306). So a district is cheap for the enemy to kill, and the Keeper's concern is more real than the paper shows. Ten Phase 1 busters (changelog L504) can cost up to −25 in the opening seconds.

### Keeper claim 2 ("six dead cities zero out effective stability, 65 − 60 = 5"): FALSE as written
- 65 − 60 is **5**, not zero. The sentence contradicts itself.
- `effStab = stab − stabOffset − cityStabPenalty()` (L5180). `stab` is the bank, not the cap. With the Comms and Propaganda the Keeper praises (cap 100), six dead cities leave 100 − 60 = **40**. Zero needs a cap near 60 or less.
- The Keeper's second figure ("three or four dead cities do it" once dangerous research takes the cap down) is only true for a run that has researched about 25 or more cap points of dangerous doctrine and built no cap buildings.
- Six dead cities of seven is a lost game anyway. The loss test is "all cities lost or occupied" (L8397). Report 7 in `ROADMAP.md` (L767) was a **win** (withdrawal) with only 3 of 7 cities left, so four dead cities and a −40 penalty. The "death spiral" did not cost that run.

### Keeper claims that are FALSE or stale
| Keeper claim | Verdict | The real line |
|---|---|---|
| S8: Phase 4 "hits cities harder at low stability" (L7465) | **FALSE** | `tickPhase4` (L7461) starts when all Phase 3 landing zones stay dead 60 s. The ×1.3 city damage is flat (`damageDistrict`, L4333). Nothing in the fleet region (L6980-L7640) reads stability. The only `G.stab` there is a reward write (L7486). |
| S9: "Phase 3 and 4 already target the least-hit zones, so keeping stability high means more cities under fire" | **FALSE** | `pickLeastDamagedZones` (L7178) reads the damage-taken map, not stability. Phase 4 picks a random city (L7468). No enemy code calls `effStab`; its call sites are L5324, 7923, 7933, 8143, 8157, 8435, 9054, 13248, 13520, 14152, 14474. |
| S3: refill-by-tower-count is "an honesty fix, not a power change" | **FALSE** | The trigger is `G.stab < 100` (L8140), not `< cap`. See section 4. |
| S3: "comment at L8134 promises capped hard at 100" | partly right | The comment is also wrong in a second way: it says Comms, Propaganda and Radar bank a reserve (L8131). Only Comms has `stabRes` (one match in the whole file, L3998). The HUD title (L13520) says stability "holds at cap" when the code holds it at 100. |
| S2: a 12-point loss heals "in about 24 s" | **FALSE** (small) | Gain is `min(.5, gap*.05)`. It is 0.5/s only while the gap is 10 or more; then it is exponential. From a gap of 10 down to 1 takes `ln(10)/.05` about 46 s. A 12-point loss takes about 50 s. |
| C4: a Sky capital is "blatantly cheap (the unitCost bug at L4467)" | **FALSE / stale** | `unitCost` now reads `d.facKey ? facsForUnit(d) : facsFor(d.domain)` (L4466). The bug the ROADMAP (L750) reported at old L3835 is already fixed. |
| K3: a falling city "kills 45% of nearby units" | **FALSE** (small) | L8375 deals 45% of max HP to each unit; it kills none outright. |
| T1: LEVEL "does nothing a building needs" | **FALSE** | LEVEL sets height to at least `SEA_E + .15` (L4549) and `canPlace` rejects any spot below `SEA_E + .02` (L4503). LEVEL is the reclaim-land tool that makes water buildable. Only "flattens hills" is wrong. |
| T1: removing the cap is cheap because the cache rebuild is "already local" | unproven | `elevAtRaw` loops every level at every sample (L1676), so one edit costs range x levels. That function was the #1 per-unit cost in the profile (`ROADMAP.md` L417, L426). No benchmark was run. |
| S12 / S5 cites "gates at L4518 and L5251" | off by one | The gate lines are L4517 and L5252. |

---

## 2. DEFEND: things the Keeper cuts or reworks that the President may love

### I3. Buildings cost influence. **Reject the rework; KEEP.**
This is the Keeper's number one, and it fails on the President's own record.

1. **The President's words.** `CLAUDE.md`: influence is "the deliberate brake on the game: it stops you researching everything and spamming buildings." The Keeper's paper never quotes this.
2. **The President's doctrine** (`ROADMAP.md` L470, verbatim): "your time to bank influence is a time to make units since they don't need influence. buildings, research, allies, basically everything except unit production uses influence. so unit produce a lot in downtime." That is the rhythm the President wins by. Bank influence, burst on buildings and research, fill the gaps with free units. The roadmap says this single rule "explains the gap between three bot losses and two human flawless wins." Remove building cost and that rhythm is gone. It is also the "tension of the countdown" the brief tells every seat to protect.
3. **The history cuts against the Keeper.** In v3.83.0 (`ROADMAP.md` L959-L981) 42 Cadres drained influence and "locked out of placing buildings". The President's fix was to **remove the drain** and keep the building cost. In report_10 (L783) 1,432 influence went to buildings; the President's answer was "this is fine we just lost because i played badly... it's supposed to be relatively difficult."
4. **The Keeper's replacement brakes do not brake.** The paper says "the IC cost already does the work, plus upkeep". But C8 in the same paper says upkeep is "inert for a rich player", and the ROADMAP says the same (L748: a 212k IC hoard cannot be drained). The ROADMAP economy study (L468) says the binding constraint is "MANPOWER, never IC". So the only brake that still bites rich players is the one the Keeper proposes to delete.
5. **Wrong reading of the One-Button Law.** The Law bans per-unit, per-building and per-shot *attention*. Paying influence when you place a building takes no extra click. The cost is a price, not a chore.
6. **Hidden power gain.** Today every placement snaps momentum back to 1x (L4535). Without that, only research draws reset it, and the ramp to 3x income runs far more often. That is a big research-speed buff with no enemy answer.
7. **The Keeper's numbers are pre-Fusion.** "About 1.3/s" is the base at stability 65. Fusion adds +5/s (L4127), which the ROADMAP calls "the best purchase in the game" (L468). With Fusion, 100 buildings at about 7 influence each (700 total) is under two minutes of income, not ten.

**If the President wants scale relief,** the cheap, honest options are: lower the coefficient (`.035` to about `.02`), exempt anything under about 40 IC (walls, Curtain Wall at 3 influence for 25 IC is the silliest case), and show the influence cost on the build card (the dig line already does, L13287). Do not remove the brake.

### S7. Re-adding an influence drain for Superhuman Cadres. **Reject.**
The Keeper offers "-0.5 influence/s per Cadre, floored at 0 income" as an option. The President ordered the drain **removed entirely** (`ROADMAP.md` L961, L972) because about five Cadres zeroed influence and locked the player out. A 58-Cadre army at 0.5 each is 29/s against a base of 2/s, the same lockout. KEEP the current cap-only cost. The same history is the reason not to give the Psionic Relay a real `-2 inf/s` either. **Agree with the Keeper: cut the dead line and the false clause.**

### S8. Society states. **Do not cut `G.dystopia` or the dystopia branch yet.**
- The ROADMAP shows the President wants dystopia to become *real*: society "must become REAL" (L1300), a Project that flips you to dystopia/machine/verdant "as its cost makes society load-bearing" (L1013), and a written Dystopia doctrine event (L1249, L1261). The dead-code note at L569 says "audit note", not "cut".
- v4.17 PROJECTS and the v4.18 "WHAT YOU BECAME" verdict screens are the intended home. The Keeper's "derive society from army weight" design competes with the President's version (society as a chosen price), and its enemy answer is invented (section 1).
- The proposed DYSTOPIA effect is "+10 influence cap per 8 Propagandas". The cap is 600 (L9148). Ten points is invisible.
- Smallest safe repair: leave the branch, and make the "Literally 1984" achievement reachable some other way when Projects land. Delete nothing until v4.17 and v4.18 have decided.

### T1. Terrain LEVEL. **Defend it.** It is the reclaim-land tool (section 1). Fix the tooltip to say so, rather than "flat plateau".

### S9 / K6. The Reconstruction Depot already scales. See next section.

---

## 3. PROSECUTE: Keeper verdicts I would change

### S9 / K2. Make the district penalty decay. **Reject. Replace with Depot reach and a HUD line.**
1. **The "no counterplay" claim is wrong.** Each Depot keeps its own timer and picks the next dead district (L10504-L10508: `for (const b of G.buildings)`, own `b.rvT`, 60 IC per revive). Depots **stack**. Ten Depots restore ten districts every 20 s. That is volume scaling, "limited only by your money", exactly what the tenet wants. With 105k IC banked (report_10, L783) the whole penalty is clearable in minutes in any city still standing.
2. **The real hole is dead cities only.** The Depot skips `ct.hp <= 0` (L10506). That is what makes a dead city's −10 permanent. The fix that keeps the cost real: let Depots revive districts in dead cities at a higher price (say 2x IC). That keeps the penalty a real cost paid with money.
3. **It fights the Desperation design (in flight).** `ROADMAP.md` L478: "Low stability opens desperate options"; v4.18 Total War only fires below 30 effective stability and already adds an influence floor of 0.6-1.5/s "since influence income is 0 at stability 0" (L557-L561). The permanent penalty is the main thing that pushes a losing player into that band. A decay that forgets losses in three minutes removes the trigger exactly in the games Total War is for, and duplicates the floor v4.18 already adds.
4. **The enemy answer is invented** (section 1). The paper says "more drops". Nothing links stability to drops.
5. **It is a pure player buff.** Rule 1 says every buff names the enemy's answer. No true answer is given.
6. The Keeper's first point stands: the penalty is invisible. **Accept that:** add a `☠−N districts` readout beside the existing `⚠` and `⚡` ones in `hStab` (L13520).

### S3. Stability Reserve refill. **Hold. The bug is bigger than the paper says.**
See section 4 for why the paper's premise is false. Verdict: fix the 100-versus-cap behaviour first (and the HUD tooltip and the stale comment), then decide the refill rate.

### S6. Dangerous research "visible and fair". **UPGRADE the visibility.**
The research panel warns of the permanent loss (L13384), but afterwards the HUD shows only the temporary `⚠−N` (L13520). There is no readout for the permanent half, unlike the Cadre `⚡`. The manual (L785) says dangerous research adds "a temporary unrest that recovers on its own" and never mentions the permanent cap loss. The Keeper listed the manual as stale but missed this line.

### C8. Upkeep "KEEP, inert is fair". **Uneasy KEEP; this is a design hole, not a fair reading.**
The tenet names "a real cost (upkeep/logistics)" as the answer to anything too strong. The Keeper admits the cost does nothing to a rich player. The IC floor and "never the bank" rule make that structural. If upkeep is meant to be the tenet's lever, it needs a form that bites without draining the bank. That is a President call, and it is the reason I will not accept C9 below.

### S13. Demolish. **Partly agree, with a different fix.**
- The flat −10 is a real friction (L10571, L10577), but with a Comms reserve it is mostly absorbed (L8140).
- Dropping the stability cost *and* the influence cost (I3) *and* adding Shift-area demolish means a rebuild loop costs only 60% IC, and one misclick can erase a whole base. That is a new per-click hazard.
- Cheaper fix: charge the stability cost once per action, and only build area-demolish if the selection model already supports groups.

### T1. Terrain drag brush. **Agree, with conditions.**
Drag brush is right. But "one cost per 100 px" at 35 IC is **more expensive per pixel** than today's 35 IC per 210 px. State the intended price. The perf risk (section 1) means the uncapped list should bake into a height array rather than grow the `levels` list.

### K5. City gun tiers. **Hold: the answer is untested.**
The Keeper's change ("+1 gun per extra Works, uncapped") hides a big multiplier. `cityDefend` sets `ct.dcd = jitterCd(cfg.rate / guns)` (L10471), so guns are a **fire-rate divisor**, and `cfg.pd` is true for rotary and plasma, so city guns also call `acquireIncoming` (L10464-L10466) and shoot down busters and rods. The Keeper's answer ("busters and rods hit from above the guns' ceilings") is not what the code does. Ten Works would be a 12-gun city that swats the President's named top threat, bunker-busters (`ROADMAP.md` L470). The President also loves the rotary city (L470). Ask the enemy seat for a real answer before approving.

---

## 4. TEST THE TENET: UPGRADEs that are power creep or nerf-in-disguise

1. **S3 Reserve refill x tower count: a real power change, with a bug underneath.** The reserve tops stability up to **100** whenever `G.stab < 100` and the reserve is not latched (L8140). It does not compare against the cap. With a cap of 86 (3 Comms Towers) the reserve spends itself lifting stability to 100, above the cap, then stability drifts back down at up to 1/s (L8129) and the reserve drains again. So below cap 100 the reserve is mostly a burst of bonus stability, not a shock absorber. `effStab` feeds influence income (L8157), so a faster refill is more influence. This is a buff with no named answer, and it contradicts the Keeper's own claim that the paper only fixes honesty.
2. **S3 plus S9 together.** The Keeper's answer for S3 was "the permanent district penalty bypasses the reserve." Then S9 removes that permanence. Between them the two proposals remove both enemy answers to stability.
3. **C9 Logistics Hub clamp.** Removing the `.6` clamp is right in principle (rule 4: no stacking caps), but the Keeper's answer is "none needed". Rule 1 says every buff names the enemy's answer. Hubs having 230 HP is the only answer given, and it is thin. Also apply the rule evenly: the Research Lab floor (`Math.max(.3, ...)`, L5296) and the unit-cost floors (`Math.max(.22, ...)` and `Math.max(.1, ...)`, L4466-L4470) are the same kind of cap and were never audited.
4. **K5**: see section 3.
5. **S9 decay**: see section 3.
6. **S8 DYSTOPIA effect**: "+10 influence cap, -10 stability cap" is a trade the player can ignore for free; the enemy answer cited does not exist.
7. **S13 area-demolish**: removes a cost, adds no enemy answer; harmless on its own, risky stacked with I3.

---

## 5. WHAT THE KEEPER MISSED

1. **The Stalemate Watchdog** (L4482-L4491, L8398-L8407). A hard `STALEMATE_ABS_CAP = 900` game-seconds ends any invasion as a draw "no matter what", and the 240 s drought timer fires if no city falls and the fleet pool does not drop. The Keeper audited the crisis but not this system. It is a cap on a long, winning defence, and should be checked against "watching a huge army obliterate the invaders".
2. **The Research Lab cost floor and speed stack** (L5296, L5297): `Math.max(.3, ...)` on cost, uncapped on speed. This is the "single strongest influence lever" (`ROADMAP.md` L468) and is an influence rule, so it is in this seat.
3. **Reserve versus cap** (section 4), the stale comment (L8131), and the false HUD tooltip (L13520).
4. **City HP is 175 per district** (L4306), not just "4 districts". The opening busters make the penalty land fast.
5. **No permanent-cap HUD readout** for dangerous research (L13520).
6. **The manual line L785** omits the permanent cap loss, and says strikes lower stability (only taboo strikes do, L8853).
7. **Depots stack.** The Keeper wrote K6 as "a clean passive" and never noticed the volume scaling, which is why S9 is a non-problem for standing cities.
8. **Stability is never an enemy input.** The Keeper's "Missed chains" could have said so; instead the paper invents two chains (S8, S9).

---

## 6. WHERE I AGREE WITH THE KEEPER (so the Clerk can tick these)
Dead-code sweep (verified). Delete the false `inf: -2` clause. Fix the manual, the HUD influence tooltip and the army bracket (I6). Cut the crisis with v4.18 (and cut all 41 `crisis` references together). Show the influence cap loss from the first hire (I4). Show "(cap full)" and the penalty cause in the HUD. Terrain drag brush (with the conditions above). Record that army cap reads banked manpower (C1, HELD). AUTO strikes need an "all launchers" standing choice (strikes seat). `CLAUDE.md` is stale on Cadre influence upkeep, mechanical units and "recoverable" research.

---

## THE ADVERSARY'S TOP 5 (where I disagree most)

1. **I3, buildings stop costing influence: REJECT (KEEP).** It deletes the President's stated brake and the bank-then-burst rhythm the President wins by (`ROADMAP.md` L470). The replacement brakes (IC, upkeep) are inert by the Keeper's own C8. Offer a lower coefficient and a small-building exemption instead.
2. **S9, district penalty decay: REJECT.** The Depot already clears it with money and stacks. The Keeper's enemy "answer" is not in the code. It kills the low-stability trigger that v4.18 Total War and Desperation need. Fix: let Depots revive dead cities, add a `☠` HUD readout.
3. **S3, Reserve refill "honesty fix": HOLD.** The premise is false. The reserve tops stability to 100, not to the cap, so a faster refill raises stability and influence above the cap. Fix the 100-versus-cap bug and the tooltip first.
4. **S8, rebuild society from army mix: REJECT for now.** The enemy answer cited (L7465) does not exist, the effect is invisible, and the President's version (society flipped by a Project's price, L1013) is the intended path. Do not cut the dystopia branch until v4.17 and v4.18 decide.
5. **Buffs with no real answer (K5 uncapped city guns, C9 Hub clamp, S7 influence drain):** K5 and C9 need a named enemy answer first (city guns also shoot down busters, L10464-L10471); S7 reverses an explicit President order (`ROADMAP.md` L961).
