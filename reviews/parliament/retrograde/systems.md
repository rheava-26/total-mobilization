# Seat 14: SYSTEMS (the Keeper's paper)

*Domain: stability (cap, regen, losses, society states), influence rules, every cap (army, lift, hangar, rotor, garrison, stockpiles), upkeep, terrain editing, underground, cities and districts, dead code, and a One-Button-Law sweep. All line numbers are in `/home/user/total-mobilization/title.html` (14,804 lines, v4.16.0) as read on 2026-12-01.*

I am the Keeper of the plumbing. Nobody loves this domain, and it is the part that decides whether the loved parts (scale, research, the countdown) can run at all. It is in better shape than the old notes say: stability no longer ends the run, influence has a real shape, and the caps are mostly honest. But it carries a lot of ghosts. A whole society system that nothing can trigger, a research currency that nothing spends, a buildings-cost-influence rule that fights the One-Button Law, and a manual that still says "0 stability and you lose". Most of my verdicts are small, honest repairs. Three are real design calls for the President: buildings costing influence, the terrain brush, and the permanent district penalty.

**Two things the old docs get wrong, so nobody trusts them.** `CLAUDE.md` says Superhuman Cadres cost 2 influence per second and "mechanical units don't count against the army cap". Neither is true in this code (see entries S7 and C2). Trust the code.

---

## PART 1. STABILITY

### S1. The stability cap (ceiling)
**What it does today:** `G.stabCap = clamp(20, 100, 65 + capBonus − capPenalty − dangCap + max(0, mult.stab)×30 − 3×superN − fearCapPen())` every tick (L8128). `capBonus` is the sum of building `econ.stab × 14` (L8104).
**Verdict:** KEEP.
**Why:** This is the v3.26 fix the President asked for ("instant defeat felt jarring"). Pressure lowers a ceiling you rebuild toward, it never bleeds the bank. The base is 65, so there is 35 points of headroom, and v4.17 adds +3 per project into that same headroom. Nothing here needs changing; the problems are around it.

### S2. Stability regen and drift
**What it does today:** below the cap, stability gains `min(0.5, gap×0.05)` per second; above it, it falls `max(−1, gap×0.1)` per second (L8129). Applied before the reserve.
**Verdict:** KEEP.
**Why:** Slow gain and a gentle fall is the intent, and it makes a boss-kill bonus (S10) a pleasant blip rather than a permanent gift. At a gap of 10 the climb is 0.5/s, so a typical 12-point loss takes about 24 seconds to heal. Fine.

### S3. Stability Reserve (Comms Tower `stabRes: 7`)
**What it does today:** each Comms Tower adds 7 to `resMax` (L8104). When stability is below 100 and the reserve is not latched empty, the reserve tops stability straight back up to 100 that tick, draining as it goes (L8140). Once empty it latches and refills at 0.15/s to full before it will give again (L8136-8141).
**Verdict:** UPGRADE (honesty fix, not a power change).
**Why:** The comment at L8134 promises "capped hard at 100 total" but nothing clamps `resMax`, so 15 Comms Towers bank 105. That is fine by the tenet ("limited only by your money"), so fix the comment, not the code. The real defect is that the reserve refills at a flat 0.15/s no matter how many towers you own, so the 15th tower makes the pool bigger but not faster. Make refill scale: `0.15 × (number of Comms Towers)` per second.
**Concrete change:** refill = `0.15 × commsCount`/s (a 15-tower reserve refills in ~47 s instead of ~700 s). The enemy's answer: the reserve only absorbs stability shocks, and the permanent district penalty (S9) and the cap penalties bypass it, so a siege that wrecks districts still wins.

### S4. The cap buildings: Comms Tower, Propaganda Bureau, Radar
**What they do today:** `econ.stab` 0.5 / 1.1 / 0.3, times 14, so +7 / +15.4 / +4.2 cap (L3998, L3999, L4026).
**Verdict:** KEEP.
**Why:** They are the only way to raise the ceiling and the player can see exactly what each gives. Past ~3 Propagandas the cap is pinned at 100 and the extra ones only offset `dangCap` and unrest buildings, which is what they are for. One thing to surface: nothing tells the player the cap is saturated. See "Broken or invisible".

### S5. Unrest buildings: Psionic Relay and Mantle Forge
**What they do today:** `econ.stab −0.143` and `−0.5`, times 14, so −2.0 and −7.0 cap each (L4065, L4082).
**Verdict:** KEEP the cap cost; CUT the dead influence line on the Relay.
**Why:** The Relay also declares `econ: { inf: −2 }` and its description says it "trickles away influence". The tick loop reads only `e.ic`, `e.mp`, `e.res`, `e.stab`, `e.cap` (L8104). Nothing ever reads `e.inf`. The text is false and the number does nothing. Delete `inf: -2` and the "trickles away influence" clause. **For CUT:** what is lost is nothing (never executed). Dependents: the string at L4065 only. If the President wants the Relay to really cost influence, that is a design call, not a bug fix (a real −2/s would be a fair price for a fire-rate and range aura).

### S6. Dangerous research: unrest offset plus permanent cap loss
**What it does today:** starting a `dang` node adds `sc` to `G.stabOffset` (L5326); the offset recovers at `0.5 + mult.stab×0.1` per second (L8159); finishing adds `sc` to `G.dangCap`, which lowers the cap forever (L5340, L8128). The research panel shows both (L13384). Gate: you cannot start one if `effStab() < sc + 5` (L5324).
**Verdict:** KEEP.
**Why:** This is the Faustian cost, and it is visible and fair. Nine nodes carry it (antimatter 10, nanotech 5, airfortress 6, cloning 8, superhumans 8, psistudies 5, telekinesis 8, psionics 10, shapeshifter 12 = 72 points). That is more than the whole 65 base, so a full dangerous tree forces real cap-building, which is a good chain. `CLAUDE.md` calls this "recoverable"; only the temporary half is.

### S7. Superhuman Cadre upkeep
**What it does today:** each living Cadre lowers the cap by 3 (L8128). There is no influence drain: the comment at L8157 says it was removed.
**Verdict:** KEEP.
**Why:** It is a clean "upkeep comes from income, never the bank" cost. The cap floors at 20, so with a base of 65 and no cap buildings it saturates at 15 Cadres, and past that more Cadres are free. That is acceptable (scale is the point), but it means the stated political price of "demigods" runs out. If the President wants it to keep biting, add the dropped influence cost back as an income drain (`−0.5 influence/s per Cadre`, floored at 0 income), which keeps the bank safe.

### S8. Society states (dystopia, verdant, machine)
**What they do today:** `society(kind)` repaints the sky and tints the screen (L4171-4176). Only two callers exist: Space Age sets `machine` (L4128) and Superhumans sets `verdant` (L4146). `society('dystopia')` is never called and `G.dystopia` is never set to true anywhere (grep: it is only read, at L8122).
**Verdict:** REWORK, or MERGE into the v4.17/4.18 "WHAT YOU BECAME" verdict screens.
**Why:** The President's own list says "the societal shift implied by total mobilization was never represented". Today it is a tint, and the last research done wins the tint (Superhumans after Space Age overwrites `machine`). Dystopia is a complete dead branch: the +20 cap penalty at L8122, the event choice gated on it (L1147), the achievement "Literally 1984" (L1032, impossible to earn), and the manual line about "dystopian doctrine" (L785).
**Concrete change:** do not keep three exclusive tints. Make society a derived readout from what the player actually built, shown in the report and as a small HUD word: MACHINE if mechanical and drone weight is more than 50% of the army, VERDANT if bio/clone/Titan weight is, PSIONIC for the Relay chain, and DYSTOPIA if Propaganda Bureaus >= 8. Give each a real, small, volume-scaling effect and name the enemy's answer. Example: DYSTOPIA = +10 influence cap per 8 Propagandas but −10 stability cap (enemy answer: the fleet's morale-bombing Phase 4, L7465, hits cities harder at low stability). If that is too much for this release, CUT `G.dystopia`, `society('dystopia')`, the +20 branch and the 1984 achievement (all references listed above), and leave verdant/machine as the cosmetic tints they are.

### S9. Stability losses (the whole drain table)
**What they do today:**
- City destroyed: −12 raw stability, times `civMul` (L8373).
- Each destroyed district: a PERMANENT +2.5 penalty to effective stability, never decays (`cityStabPenalty`, L5179); evacuated districts count 0.7 less.
- Each occupied city: a flat +6 penalty while held (L5179).
- Housing Block lost: −5 (L8364). Fallout breach: −6 (L8367).
- Hits on a city: `0.018 × damage × civMul` per hit (L5847); splash on districts `0.012 × dmg` (L9598).
- Annihilator beam over a city: −4 per second (L8182). Earthbreaker quake: −3 per 4-7 s (L10902). Dive-bomber crashes: −1.2/−2.5 each (L10971). Plasma-dive: −1.5 (L10913).
- Demolish: −10 (L10571, see S13). Strikes: taboo strikes only (S14).
**Verdict:** REWORK (one rule: the permanent district penalty).
**Why:** Everything on the list recovers except the district penalty. A normal city has 4 districts (`n = max(3, round(150/42))`, L4306), so each dead city is a permanent −10 effective stability on top of its −12 raw. Six dead cities zero out effective stability (65 − 60 = 5) for the rest of the run, and with dangerous research taking the cap down, three or four dead cities do it. Effective stability feeds influence directly (L8157), so the economy of ideas is switched off, and only a Reconstruction Depot (60 IC and 20 s per district, and only in cities still standing, L10506) gives anything back. That is exactly the "death spiral with no counterplay" that v3.26 swore off, and the HUD does not say why.
**Concrete change:** make the penalty decay. The penalty stays `2.5 × lost` but decays 1% per second (half-life about 70 s), so a fresh loss hurts and a loss from three minutes ago is mostly forgotten, while the −12 and the permanent district count in the after-action report stay. The enemy's answer to a stability-heavy player: more drops, because the Phase 3 and 4 logic already targets the least-hit zones (L7462), so keeping stability high means more cities under fire.

### S10. Stability gains (boss kill, withdrawal)
**What they do today:** boss kill +10, carrier flagship +15 (L8824); the fleet withdrawing +15 (L7486); both capped at 100.
**Verdict:** KEEP.
**Why:** It is a reward for the right target and it rides the S2 drift down. Nothing to fix.

### S11. Effective stability (`effStab`)
**What it does today:** `stab − stabOffset − cityStabPenalty()`, floored at 0; during a capitulation crisis it returns raw stab so the recovery ramp lands (L5180).
**Verdict:** KEEP (revisit when Total War lands).
**Why:** It feeds influence income, research gating and the HUD, so every drain flows through one function, which is good plumbing. v4.18 Total War reads stability bands (30/15/0); make sure it reads this function, not `G.stab`, or the permanent district penalty (S9) will silently not count.

### S12. The Capitulation Crisis
**What it does today:** at effective stability <= 0.5 (`CRISIS_TRIGGER`, L4474) a state machine fires once: 30/45/60% of units mutiny, building and unit production freeze (L5251, L4518), stability is forced up at 8 per second to a 40/30/20 floor, then a 20/12/8 second grace (L4471-4481, L8409-8450). Four stacked crises during PREP end the run as a coup (L8436).
**Verdict:** CUT (already scheduled: v4.18 Total War replaces it).
**Why:** The crisis is a fine bridge from "instant defeat", but it is the wrong shape for the game the President wants: a frozen economy is the opposite of "say yes". It is already on the removal list. Notes for the cut: the coup is already near-unreachable in PREP (nothing drains stability there except demolition; the research gate at L5324 stops dangerous nodes from taking you to zero). **What depends on it (grep):** `G.crisis` gates at L4518 (placeBuilding) and L5251 (queueUnit), `u.mutiny` in `updUnits`, `CRISIS_*` constants (L4474-4481), the HUD word at L13520, the overlay at L12599, tips at L12651, L14152 and the help text at L771 and L785. All must come out together.

### S13. Demolition
**What it does today:** `demolishSelected` refunds 40% of IC and costs a flat 10 stability (L10571-10583).
**Verdict:** REWORK.
**Why:** The cost is meant to make demolition "a real decision", but 10 stability for every building scales terribly: clearing 10 buildings to make room zeroes the player, which can now trigger a crisis. Demolish is also strictly per-building. It should scale and be one click.
**Concrete change:** demolition costs no stability; the real cost is the 60% IC loss (refund 40%). Add a "Demolish all of this type in the selected area" via Shift-click that applies in one action. The enemy's answer is not needed; this removes a cost, not adds power (a refund of 40% already existed).

### S14. Strikes spending stability
**What it does today:** only taboo strikes spend stability, floored at `STRIKE_STAB_FLOOR = 0` (L8855, L8991).
**Verdict:** KEEP for now (hook: v4.18 makes every strike cost 0 stability).
**Why:** Out of scope beyond one note: once strikes cost nothing, `STRIKE_STAB_FLOOR`, `stratStab`, the `desperate` flag (L8990) and the ⚠ warnings (L8979, L9073, L9728) are dead code. List them for the same cut.

### S15. Fear Siege cap penalty
**What it does today:** an active siege station takes 8 from the cap (`fearCapPen`, L7582; `FEAR.SIEGE_CAP = 8`, L7517).
**Verdict:** KEEP.
**Why:** The enemy pressuring the ceiling is exactly right, and the player's answer is to kill the station.

### S16. The "FINE. TAKE IT." gag
**What it does today:** the 150th failed build attempt builds free and costs 20 stability (L4527-4531).
**Verdict:** KEEP.
**Why:** It is an achievement joke that costs nothing in normal play. After the crisis is cut it should be re-tested (20 stability is no longer scary at 100).

---

## PART 2. INFLUENCE

### I1. Influence income
**What it does today:** `(2.0 + infBonus) × (effStab/100) × infMomentum`, bank clamped to `INF_CAP()` (L8157). `infBonus` comes from Fusion (+5), Psionic Studies (+4), and event penalties (L4127, L4149).
**Verdict:** KEEP.
**Why:** "Influence comes from stability" is the clearest chain in the economy, and the HUD shows both numbers. The lesson to protect: the stability cap multiplies research speed, so Comms/Propaganda are a real investment, not decoration. The only trouble is S9, which can turn it off.

### I2. Influence Momentum (saving ramps income to 3x)
**What it does today:** exponential ramp to 3× with a time constant of 25 s; any spend (research draw, building placement, ally hire) snaps it to 1× (L8153-8156).
**Verdict:** KEEP.
**Why:** It rewards patience, which is the tension the President loves, and the HUD shows it (L13518). It is, however, the reason item I3 matters.

### I3. Buildings cost influence
**What it does today:** every placement spends `round(ic × 0.035) + 2 (+3 per dig level)` influence (L4509), takes it from the bank (L4534), and resets momentum (`G.infSpent`, L4535). A 25 IC Curtain Wall costs 3; a 300 IC building costs 13.
**Verdict:** REWORK (the biggest design call in this paper).
**Why:** The President's rule says the game is "click a button and build units, everything scales with volume." Influence income is about 1.3/s at stability 65, so 100 buildings cost 600-1,300 influence, which is the whole bank plus more, and every placement resets momentum, so building and researching fight for the same slow pool. The ROADMAP's own audit says "about 12 influence per auto-building" is why the Standing Plan cannot drain the hoard. And this was designed when buildings were the brake; the doctrine now says units cost no influence on purpose. Spreading an industrial base is exactly the scale fantasy the President loves.
**Concrete change:** buildings stop costing influence and stop resetting momentum. Influence is spent on research, allies and (where it exists) Dread offers only. To keep a brake on spam, the IC cost already does the work, plus upkeep (E1). If the President wants influence involved in building, spend it only on the first of each kind (a one-time "charter" of 5 influence per new building type), which is a decision, not a toll. The enemy's answer: none needed, this does not make units stronger; the fleet already scales with `1 + invTime/70`.

### I4. Influence cap and allies
**What it does today:** `INF_CAP = max(100, 600 − allyInfPen)`; each hire permanently deducts exactly what it cost from the cap (L9148, L9313-9316). A shared cooldown `G.allyCd` paces hires.
**Verdict:** KEEP.
**Why:** It is the stated, intended late-game influence sink in the designer's clarification. The 100 floor means two big hires leave research possible. One caution: the HUD only shows `· cap N` when below 600 (L13517). Show it from the first hire with a hover that says why.

### I5. Research draw-down and queue
**What it does today:** research siphons up to `cost/time` per second and finishes when fully paid; a queue starts the next eligible item (L8148-8152, L5318).
**Verdict:** KEEP.
**Why:** Underfunding stretches rather than stalls, and the queue is the "one standing choice" the Law wants. It is the model for how a mechanic should work.

### I6. HUD influence cell
**What it does today:** the Influence cell prints the Army weight/cap in brackets (`hInf`, L13517) and its tooltip says influence "caps your army size" (L854). It does neither: the army cap is manpower-driven (`armyCap`, L4433).
**Verdict:** REWORK (fix).
**Why:** Wrong number, wrong claim, and it duplicates the ARMY cell (L13516). Remove the bracket; the tooltip should say "Influence buys research and allies. Generated by stability. Saving ramps income up to 3x over ~75 s; any spend resets it."

---

## PART 3. EVERY CAP

### C1. Army cap (HELD; hook only)
**What it does today:** `round((12 + floor(MP/25) + mult.capb + bmod.capb + housing 4 each) × 6)` weight (L4433, `ARMY_WEIGHT_MULT = 6`, L4416); blocks `queueUnit` when queued weight would exceed it (L5257).
**Verdict:** KEEP as is (named as a hook only; the President is designing drone pilots, the army cap and training separately).
**Why:** One fact the designers need: the cap reads the BANKED manpower, so spending MP on units lowers the cap (a 900 MP bank gives 288, a 600 MP bank 216). That is probably not intended and should go into the HELD design.

### C2. Unit weight
**What it does today:** `d.wt` if set, else drone 0.35, hp >= 300 → 2, hp >= 180 → 1.5, else 1, capitals 4-6 (L4417-4431). Garrison and allied units are exempt (L5204).
**Verdict:** KEEP.
**Why:** `CLAUDE.md` says mechanical units are off the cap; since v3.98 nothing is (L4417 comment). The comment is right, CLAUDE.md is stale.

### C3. Orbital lift
**What it does today:** Space Center +5, Space Station +8, times `mult.orbLift`; space units reserve `d.lift` (2-3 each; Antimatter Dreadnought 6) while alive or queued (L4442-4444, L4014, L4075).
**Verdict:** KEEP.
**Why:** It is a visible, attackable infrastructure cap, the same shape as hangars. It scales with money. No change.

### C4. Air Command (hangar slots)
**What it does today:** Airbase 6, Aero Works 4, Underground Airwing 3; crewed fixed-wing aircraft cost 1 slot living or queued; drones, helicopters and capitals are exempt (L4447-4450).
**Verdict:** KEEP.
**Why:** The President said air was too cheap; this is the answer and it is attackable. Note the loophole: a Sky capital ship is exempt from hangars and (per the ROADMAP's audit) is the thing that is blatantly cheap (the `unitCost` bug at L4467). That is the air/sea seat's call, not mine.

### C5. Rotor Command
**What it does today:** Heli-Depot 6, plus 3 per standing, unoccupied city (L4451-4456).
**Verdict:** KEEP.
**Why:** Gives cities a use outside defence and ties helicopters to the homeland, which is a good chain.

### C6. Garrison budget and upkeep
**What it does today:** Garrison Stockpile +20 weight, Fortress HQ +12; free auto-spawned defenders fill it and pay `0.12 IC/s` per weight (L4041, L4096, L4437). City militia draws on the same budget (L4378).
**Verdict:** KEEP.
**Why:** It is automatic, scales with volume and costs income not the bank. Exactly the model the Law asks for.

### C7. Hard resource caps
**What it does today:** Manpower 900 (L8125), Components 60 each (L8103), Antimatter 300 (L8106), Influence 600 (S-I4). IC has none.
**Verdict:** KEEP the Influence and Manpower caps; UPGRADE Components.
**Why:** The components cap of 60 means a Space Center cannot stockpile for a big build, only pace it. That is a stacking cap on exactly the thing the economy seat wants to chain. Give the economy seat the call, but note it is a cap, not a cost.

### C8. Upkeep and the IC floor
**What it does today:** unit and building upkeep (capital ships 2-17/s, Shield Generator 2, Curtain Wall 0.5, garrison 0.12/weight) lowers `icR`, clamped to a floor of +8 (`IC_FLOOR`, L8041, L8118-8121). The raw deficit is exposed as `G.icRRaw` (L8121).
**Verdict:** KEEP.
**Why:** This is the intended "income, never the bank". It is also, as the ROADMAP's economy audit notes, inert for a rich player. That is a fair reading of the tenet, not a defect.

### C9. Logistics Hub upkeep cut
**What it does today:** each Hub is −18% of total upkeep, clamped at −60% (`Math.min(.6, ...)`, L8119, L4094).
**Verdict:** UPGRADE.
**Why:** The clamp is a stacking cap, and the tenet says no stacking caps. Four Hubs reach −72%, so the fourth is wasted and the player gets no signal.
**Concrete change:** remove the `.6` clamp (additive, floored at 0 upkeep). Enemy's answer: none needed, since upkeep was never a hard brake and the IC floor protects the player anyway; Hubs also die (hp 230).

---

## PART 4. TERRAIN EDITING

### T1. The terrain tool (RAISE / LEVEL / SINK)
**What it does today:** a three-way toggle on the build bar; each click costs 35 IC and pushes a feathered edit of radius 105 px (`doTerrain`, L4543-4553, `pushLevel`, L1685). Raise adds 0.45, Level sets height to at least `SEA_E + .15`, Sink subtracts 0.55. The edit list is capped at 220 and the OLDEST edit is silently deleted when the 221st lands (`capLevels`, L1686).
**Verdict:** REWORK.
**Why:** It breaks the One-Button Law in three ways. (1) One click per 210 px; a 6,000 px world needs about 30 clicks per layer. (2) After 220 clicks the oldest edit silently reverts, so a long moat quietly un-digs itself. (3) "LEVEL → flat buildable plateau" is misleading: `canPlace` never checks slope or height, only water (L4504-4506), so levelling does nothing a building needs. What terrain really does today: SINK makes water, which lets shipyards and docks be placed (`needWater`, L4503), drowns your own buildings on it (L8361), and stops your own non-amphibious ground units (L10290). Per the ROADMAP, it does not stop enemy ground units (the moat premise was found false). This changes in v4.18 (The Drowning).
**Concrete change:** (a) make it a drag brush: hold and drag paints a stroke at one cost per 100 px; (b) remove the 220 cap (or raise it far above any real use; the cost is a rebuild of the local height cache, which is already local); (c) fix the tooltip: "Reshapes the ground. Sink makes water for harbours and moats." For the interaction with Drowning, the enemy's answer is that enemy ground units walk around, they are not stopped.

### T2. Flooding your own buildings
**What it does today:** any surface building whose ground drops below `SEA_E − .04` is destroyed as "FLOODED" (L8361).
**Verdict:** KEEP.
**Why:** It is the visible price of sinking land. Nobody can accidentally drown a base because SINK is a deliberate click. It does need the same drag-brush warning colour in the preview.

---

## PART 5. UNDERGROUND

### U1. Dig mode and the three depths
**What it does today:** a standing toggle cycles surface / shallow / deep / abyssal (L13276). Depth 1/2/3 sits 50/100/150 px down. Burying a surface building costs `1.5 + (lvl−1)×0.6` × IC (1.5×, 2.1×, 2.7×) and +30% MP, plus `3×lvl` influence (L4520-4523). Turrets, docks and node extractors cannot be buried unless flagged `ugFire` (L4493). Buildings designed for it (Rail Hub, Mantle Forge, Mantle Tap) pay no surcharge.
**Verdict:** KEEP.
**Why:** It is a standing choice (Law-clean) and a real tradeoff. Depth is the answer to the buster and the rod, and the earthquake is the counter (U3). It would be better if depth were visible to the player before placing; the build card shows the dig cost (L13287), which is enough.

### U2. Tunnel assault and the bunker-buster penetrator
**What it does today:** enemy ground units within 48 px of a buried building chew it at 9 hp/s (shallow) or 4 hp/s (deep), nothing at abyssal (L8396). The Buster does 1,400 to shallow, 520 to deep, nothing to abyssal (L9550).
**Verdict:** KEEP.
**Why:** The "safer, not invincible" promise holds because the Earthbreaker answers (U3).

### U3. Earthbreaker quake (the answer to abyssal)
**What it does today:** every 4-7 seconds an Earthbreaker deals `max(55, 50% max HP)` to every buried building within 320 px, at any depth, plus 20 to ground units within 280 px and −3 stability (L10902-10905).
**Verdict:** KEEP (cross-reference for the enemy seat).
**Why:** It is the single reason abyssal is not an immunity. State that in the Abyssal description: "Immune to busters and tunnel assault. Seismic weapons still reach it."

### U4. Rail Hub
**What it does today:** buried node; idle ground troops dive and redeploy to the hub nearest the fighting, and infantry shelter inside during barrages (L4036, L7622, L9964, L10325).
**Verdict:** KEEP.
**Why:** It is fully automatic (Law-clean) and the cellar mechanic is a good survival tool.

### U5. Dig-mode side effects
**What it does today:** switching dig mode clears terrain mode and pending placement (L13276, L13278).
**Verdict:** KEEP.

---

## PART 6. CITIES AND DISTRICTS

### K1. City generation
**What it does today:** 7 cities of width 150 and 700 HP at fixed spacing, capital at index 3 (L4247-4250); `n = max(3, round(w/42))` districts (4 for a normal city). Nearby cities fuse into megacities up to width 640 (L4324).
**Verdict:** KEEP.
**Why:** Cities are the victory points and the sprawl of destructible districts is a good target for the enemy.

### K2. District damage, loss and the stability link
**What it does today:** `damageDistrict` kills a district at 0 HP, counts it in `lostStructures` and shows "DISTRICT LOST — STABILITY −" (L4332-4339).
**Verdict:** REWORK (see S9; this is the permanent-penalty rule).

### K3. City death and occupation
**What it does today:** a city at 0 HP is dead (−12 stability, kills 45% of nearby units, 35% of nearby building HP, L8373). Enemy ground troops capture a city at `8 + 3×count` per second until 100; the player's ground troops uncapture at 16 per second (L8379). A held city seizes your productive buildings (`setCityCaptured`, L4352) and spawns siege guns (L8389).
**Verdict:** KEEP.
**Why:** It gives the ground a real job (the Line) and the siege guns are a great reason to retake. The loss condition is "all cities lost or occupied" (L8397); this is the Total War hook.

### K4. City auto-recruit
**What it does today:** an unbesieged city adds up to 0.5 MP/s (1.7× for megacity) and, every 28 s above 55% health, a free militia from the garrison budget (L4357-4380).
**Verdict:** KEEP.
**Why:** A small, automatic chain between cities, manpower and the garrison. It is a reward for holding the homeland.

### K5. City self-defence tiers (`bDef`)
**What it does today:** Rotary Cannon Works sets tier 1, Plasma Bastion Works tier 2 (take the maximum, so a second works does nothing). A city has `1 + round(w/150)` guns: 2 for an ordinary city, up to 5 for a megacity (L10457, L10467, L4079, L4080).
**Verdict:** UPGRADE.
**Why:** A second Rotary Works is wasted money; the system does not scale with volume. Cities cannot defend themselves in proportion to the player's spending, which is the Law's whole premise.
**Concrete change:** each additional Works adds +1 gun to every city (uncapped), and tier is the highest one built. Enemy's answer: bunker-busters and rods hit cities from above the guns' ceilings, and the Annihilator's beam ignores them entirely.

### K6. Reconstruction Depot
**What it does today:** revives one dead district every 20 s at 60% HP for 60 IC within 600 px of a standing city, and gives back its stability penalty (L4000, L10506).
**Verdict:** KEEP.
**Why:** It is the only recovery for S9 and a clean passive. If S9 is reworked, the Depot's value shifts from "the only fix" to "speeds the fix", which is healthier.

### K7. Siren Net
**What it does today:** when a rod, buster, bomb pod or annihilator beam targets a city within 600 px, it evacuates for 10 s and stability losses from it drop to 30% (L4001, L10493-10501, `civMul` L10489).
**Verdict:** KEEP.
**Why:** It is fully automatic and a clear counter. It does not cover artillery or ground assault, which is correct.

---

## PART 7. THE DORMANT EVENT ENGINE AND OTHER GHOSTS

### G1. Super Events (EVENTS and EVT1)
**What it does today:** one event ("Imminent Arrival of the Autofleet") with seven choices is code-complete but `EVENTS_LIVE = false` (L1155), so the scan returns immediately (L1156). Its knobs still run in the tick: `G.evt.capPenalty` (L8123), `housingShielded` upkeep (L8118) and `reassured` amplify (L8364), all dormant.
**Verdict:** KEEP the shell only; v4.18 revives the modal as the Offers engine.
**Why:** The "Strict guidelines" choice needs `society: dystopia`, which can never be true (S8), so one of seven choices is unreachable even when it goes live. Remove or re-gate it when the engine returns.

### G2. Allies (Hire)
**What it does today:** see I4 for the influence price.
**Verdict:** KEEP (outside this seat's detail).

---

## DEAD WEIGHT

1. **`G.dystopia`, `society('dystopia')`** (L4173, L8122), the 1984 achievement (L1032), the dystopia event choice (L1147), and the manual's "dystopian doctrine" (L785). Never reachable.
2. **`G.res`, `resR`, `mult.res`** (L4224, L8102, L8108, L8125, L13237): a "Research" currency that accumulates and nothing reads. Research is bought with influence. The `hRes` cell actually shows the Tech Era (L13521), and the `res` cell's id is a leftover.
3. **`.builder` unit flag** (35 guards in code, for example L10045, L5204; `nearestIdleConstructor` L4555; `u.job`): no unit definition sets `builder` (grep for `builder:` finds none). Construction is IC-funded sites with a visual crew (L4540). Dead guards.
4. **Functions with no caller:** `nearestIdleConstructor` (L4555), `countQueued` (L5277), `prodListFor` (L5279), `applySafeMode` (L994), `hideBanner` (L12708), `tutSwitchTab` (L14104), `xfFlush` (L6364), `autoCamY` (L8467, documented as kept "just in case"), `blip` (L1189, legacy). Unused constants: `SQUAD_HITBOX_R` (L4620), `wyAt` (L1738). Each appears once in the file.
5. **`CRISIS_LOSS_COUNT` coup** (L4480): near-unreachable in PREP, and being removed with the crisis (S12).
6. **`STRIKE_STAB_FLOOR = 0`** (L8855): `Math.max(0, ...)` is a no-op and goes with S14.
7. **Psionic Relay `econ.inf: -2`** (L4065): never read (S5).
8. **The EVENTS shell** (G1): code-complete, dormant. Keep for v4.18, but its `evtReqMet`, `EVT1` and `G.evt` plumbing in the tick loop should be audited again when it ships.

## BROKEN OR INVISIBLE

1. **The manual says "At 0 stability you lose" and "hit 0 stability and it's over"** (L771, L785). The code gives a recoverable crisis (S12) and the tooltips already say so (L853, L14152). The manual is the one place still wrong. With Total War, it will be wrong in a different way; rewrite it once.
2. **HUD influence tooltip says influence caps the army** (L854) and the cell shows army weight (L13517). False on both counts (I6).
3. **Psionic Relay "trickles away influence"** (L4065): false (S5).
4. **Comms "capped hard at 100"** (L8134): not clamped (S3).
5. **The permanent district penalty is invisible** (S9). The HUD shows effective stability but never says "−10 from 4 lost districts"; only the dossier (L13248) hints. A player at 12 effective stability cannot tell why.
6. **The cap saturating is invisible:** past ~3 Propagandas the cap is clamped at 100 and extra ones silently do nothing. A small "(cap full)" tag would save money.
7. **Abyssal immunity is hidden:** the build card and description do not say what abyssal is immune to or that quakes still reach it (U3).
8. **Terrain LEVEL promises "buildable plateau"** (L13278) but buildings never need one (T1).
9. **The terrain cap silently reverts** the oldest edit (T1).
10. **Army cap shrinks when you spend manpower** (C1): invisible, probably not intended.
11. **`CLAUDE.md` is out of date** on three points: Cadres' influence upkeep (none), mechanical units off the cap (not so), and dangerous research being "recoverable" (half of it is permanent).

## MISSED CHAINS

- **Stability to society:** society states (S8) should be read from what you built, not set by one research.
- **Terrain to the invasion:** a Sink moat should matter to the enemy. v4.18's Drowning (`SEA_E` becomes mutable, enemy ground drowning) will connect it; the drag brush (T1) is needed so players can use it at scale.
- **Underground to Fear:** burrowers are tied to buried share (the ROADMAP says 0/1/3 at 20/40/80%); the player cannot see that share. Show "buried: 37%" in the dossier.
- **Cities to economy:** cities give 0.5 MP/s and 3 rotor slots, but no IC or influence. A city that survives with its Depot, Siren and guns could give a small influence bonus (+0.3/s per standing city), which would make "hold the homeland" a research lever, not only a victory condition.
- **Upkeep to Overload/Scorch (v4.18):** upkeep is currently inert for a rich player (C8); Overload (building orders) should run through the same `upkeep` total so the player sees the cost in one number.
- **Allies to influence cap (I4):** show the cap loss in the HUD from the first hire.
- **Stability Armour to the cap (v4.18):** it reads absolute stability at 80/100; with a cap of 65, no player can reach 80 without cap buildings. That is the right chain, but only if the HUD marks the 80 line.
- **Army cap and manpower (HELD):** spending manpower lowers the cap (C1). Record this in the design.

## ONE-BUTTON-LAW SWEEP

Things that need per-unit, per-building or per-shot attention today:
1. **AUTO strike is per-launcher.** `toggleAutoStrike` sets `s.autoStrike` on the one selected site (L13437, L8945). With 26 launchers that is 26 clicks. `armSiloAll` arms once but does not toggle auto. Needs a global "AUTO ALL" standing choice (strikes seat to own; flagged here).
2. **Terrain brush: one click per 210 px** (T1).
3. **Demolish is one building at a time and costs 10 stability** (S13).
4. **Buildings cost influence per placement** (I3). The biggest per-building toll.
5. **Dig mode** is one standing toggle: fine. But a player who wants the whole industrial park buried must remember to switch it on before the first click and off after; consider a per-category default (buildings that benefit from burial default to bury).
6. **Fire Control** needs per-target designation (defence seat; its `pickDesignated` always returns null per the ROADMAP audit).
7. **Hiring allies** is one click per package with a shared cooldown: acceptable, it is a deliberate choice.
8. **Research** is a queue: Law-clean.
9. **Garrison, rail, siren, depot, city recruit:** all automatic. These are the model.

---

## THE KEEPER'S TOP 5

1. **Buildings stop costing influence (I3).** The single biggest Law violation in the economy: it throttles scale, resets momentum on every placement and fights research. Influence goes back to research, allies and offers.
2. **Make the district stability penalty decay (S9/K2).** Right now it is a permanent, invisible death spiral that switches off the influence economy; the President's own "no death spirals" rule says to fix it. Show it in the HUD.
3. **Cut the dead systems in one sweep (Dead weight 1-7).** Dystopia, `G.res`, the `.builder` guards, the unused functions, the Relay's false influence line. About 60 lines and 35 guards that mislead every future reader.
4. **Rewrite the terrain tool as a drag brush with no silent revert (T1)** and fix its tooltip, ready for The Drowning.
5. **Fix the lies in the text (Broken 1-4, 11):** the manual's "0 stability and you lose", the influence tooltip, the Relay and Comms descriptions, and `CLAUDE.md`. Do this once, after Total War lands, so it is only written one time.
