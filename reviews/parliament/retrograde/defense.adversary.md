# Seat 7: DEFENSE. The Adversary's paper

*Adversary of the `defense` seat. I re-read every line the Keeper cited in `title.html` (14,804 lines on this branch) and grepped for every "never read" and "no way to" claim. Where I cite a line, I read it. I also read `ROADMAP.md` for decisions the Keeper's changes would reverse.*

## Verdict in brief

The Keeper's best calls are sound: finish Fire Control, fix the interceptor drone fallback, and give the Shield Generator a real job. But the paper has three problems. First, two of the numbered "buffs" are nerfs in disguise (Logistics Hub, and arguably the shield plan). Second, several reworks reopen decisions the designer already made, without saying so. Third, a handful of code claims are wrong, and two of them (the buried Curtain Wall, and Radar as the "cheapest cap source") change the conclusion.

---

## 1. Fact-check

### Claims that hold up

- `g.shields` is set at 4157 and read nowhere. TRUE (grep for `.shields` finds only 4157).
- `manual: true` appears on exactly six buildings (4023, 4029, 4033, 4034, 4060, 4076) and no code reads `.manual` on a def. TRUE. The only prose hit is the v3.7.0 changelog at 640, which describes a hand-control feature that no longer exists in code.
- `pickDesignated` (10564) early-outs on `!G.fireControl`; `G.fireControl` and `G.designated` are never set. TRUE. Call sites 10426, 10431, 10434 are right.
- Stale Fire Control comments at 4604, 4671, 9794, 9980, 10026, 10377, 10433 are right. The Keeper missed the three-line comment block above the function itself (10561-10563), which also goes when the function goes. Changelog lines 626, 632, 638 are right.
- AMI falls back to `acquireEnemy` at 10544. TRUE. Magazine 4, `AMI_REARM = 10` at 10474. TRUE.
- Shield dome spends `dmg + 30 (+90 rod, +50 subbomb)` at 11050; recharge 28/s at 10517; `shieldBlocks` returns the first live dome at 11016. TRUE.
- Radar stability: `es * 14` at 8104, so 0.3 gives +4.2. TRUE.
- `auraHeal` uses `Math.max` (4413). TRUE. Field Hospital text admits it.
- Logistics floor `Math.min(.6, ...)` at 8119. TRUE.
- Aura stacking is additive in `auraAt` (`m += aura - 1`, line 4407). TRUE. The Keeper cites the function line 4404, not the add. Minor.

### FALSE or misplaced

| Keeper's claim | What the code says |
|---|---|
| "Radars are the cheapest cap source in the game" (Radar entry) | **FALSE.** Radar gives 4.2 cap per 100 IC (0.042/IC). Comms Tower (3998: `stab 0.5`) gives 7 per 130 IC (0.054/IC). Propaganda Bureau (3999: `stab 1.1`) gives 15.4 per 140 IC (0.11/IC). Radar is the *least* efficient cap source. The cap is also clamped to 100 at 8128, so nine radars already fill the whole range from 65. |
| "Burrowers dig under a radar's range per `fearEnemyTick`, line 7623" | **FALSE.** Line 7623 is a bare `}`. `fearEnemyTick` starts at 7628. Burrowers (7631-7635) path to the nearest buried building and surface when they arrive. They never react to radar range. The "enemy answer" for the radar-reveals-cloaked idea is invented. There is also no cloaked enemy anywhere (grep `cloak` returns nothing). |
| "Eight of the 19 DEF buildings are not defenses" (opening) | **FALSE.** Radar, Silo, Ammo Depot, Nanite Foundry, War Academy, Field Hospital, Logistics Hub is seven. The Dead weight section says five. The paper contradicts itself. |
| Bunker is "the only DEF gun that hits ground units" | **FALSE.** Laser Tower (4060), Plasma Turret (4062), Nanite Turret (4063), Particle Cannon (4033) and Orbital Gun (4034) have no `noGround`. Only CIWS, SAM, Aegis, interceptor carry it. |
| Logistics: "the 4th hub does nothing" | **FALSE.** Cut is `min(.6, .18 × n)`. Three hubs give .54; the 4th lifts it to .60. The 5th hub does nothing. |
| "Fear investments already tax large standing armies (`registerInvestment`, line 7678)" | **FALSE.** 7678 is `rampbreaker`, an answer to Curtain Walls. No investment in 7678-7761 targets army size or upkeep. |
| Auto-emplacement constants "at lines 5185-5186" | **FALSE.** 5185-5186 are comment lines. The constants are 5188-5189, and the bake loop is 5195. |
| Curtain Wall: "There is no way to build a wall underground, so that is fine" (7600) | **FALSE, and it is a live trap.** `ugAllowed(d)` (4493) allows any def with no `weapon`, `needWater`, `onNode` or `seabed`. `curtain` has none, so a player in dig mode (`digLevel`, 4494) can bury a wall at 1.5x cost. `curtainWalls` (7603) skips `b.ug`, so the buried wall stops nobody. This needs a fix, not a "hard rule" note. |
| "`updProj` skips `beam`... so the Annihilator's charged beam is untouched" (11037) | **Right conclusion, wrong mechanism.** The Annihilator's beam is not a projectile. `fireHostileColumn` (6933) pushes to `G.beams` with `hostile: true`. Line 11037 skips *friendly* visual beams. The only call to `shieldBlocks` in `updProj` is 11050. Any beam-absorb rule has to be built in `G.beams` handling, not in the projectile loop. |
| "`shieldBlocks` ... ten generators in a row act like ten separate small shields" | **Half-true.** `shieldBlocks` skips a dome at `shieldHp <= 0` (11016), so where domes overlap, the next live dome takes over. Overlap already stacks HP *in sequence*. A row spaced further than 260 px apart does not overlap at all, so a "shared pool" changes nothing for it. |
| `heavy` cosmetic read "at line 10559" | Line 10559 is `}`. The read is on 10558. |
| "buried-fire code at line 10555" / "`fireCeil` with `guidedpd`, line 10560" | 10555 is the plasma ceiling line; the buried-AA code is 10557 (`buriedAA`) and 10521. 10560 is `}`. `guidedpd` is read only on line 10558 and set on 4028. |
| Particle Cannon "cannot be intercepted (`PD_UNINTERCEPTABLE`, line 10634)" | That table lists only `rail` and `shell`. Particle is true hitscan (5533), so there is nothing in flight to intercept. The conclusion holds; the citation does not. |
| AMI "magazine of 4 cannot ever scale with volume" | **FALSE.** Each battery has its own magazine. ROADMAP 809 records the designer building about 20 AMI batteries. Volume is exactly how it scales. |

---

## 2. Defend (what the Keeper would remove or change that the President may love)

### The DEF drawer

The Keeper moves five aura buildings out of the DEF list. ROADMAP 857 (v3.85.0) says this was a **designer-corrected decision**: "Moved to DEF (radius-aura support, like Radar): War Academy, Field Hospital, Ammunition Depot, Logistics Hub, Nanite Foundry." The first attempt at placement was rejected. The Keeper does not mention this. The tenet in CLAUDE.md says do not re-litigate old decisions. If the President wants a "Support" drawer, that is a frontend call and needs a named reason, not "wrong drawer."

### Auto-emplacements (the Keeper's REWORK)

The Keeper calls the 0.5 / 0.5 multipliers a "hidden nerf" to be replaced with upkeep. Three problems.

1. It is not hidden. The constants are tagged `AUTO-EMPLACEMENT NERF` with a comment block (5182-5187). ROADMAP 1136 is headed **RESOLVED (emplacement question)**: "nerf the FREE auto-emplacements only." The designer decided this.
2. The tenet clarification allows a nerf "with a really good reason ... when something is blatantly overpowered and the evidence proves it." The reason is in the comment: the forts are free, number in the hundreds, and at full strength make "an unbeatable wall of bullets." The Keeper offers no evidence this has changed.
3. 0.05 IC/s per nest is not a brake. A fortified line with 300 nests costs 15 IC/s, which a mid-game economy shrugs off. Restoring x1 on dmg and rate also quadruples shots per nest. The ROADMAP records CIWS and tracer spam as the "phone-melt perf sink" (1099). Hundreds of buildings firing four times as often is a perf regression the tenet says to fix, not accept.

**My verdict: KEEP.** If the President wants the wall stronger, raise the constants toward 1.0 as the comment itself says. Do not add an upkeep system on top.

### Curtain Wall (KEEP, but fix)

I agree with the Keeper that this is the best new idea in the domain. Fix the buried-wall trap (see section 1). That is the one change.

---

## 3. Prosecute (KEEPs that are stale, invisible or break the One-Button Law)

- **Radar: KEEP is wrong, the text is not the issue.** The Keeper's UPGRADE is a text fix plus an invented cloak mechanic. Radar's real problem is that its strongest enemy answer is already in the game and the Keeper missed it: `aurabomb` (7690) says "Penetrators prefer Radar and Ammunition Depot clusters for the next 4 minutes." That is the designed counter to the stacking the designer endorsed. The paper should say so, and should *not* add a second, made-up counter. Drop the reveal-cloaked idea.
- **CIWS "ceiling is honest" (KEEP).** CIWS has `ceil: .4`, which is *higher* than SAM and Aegis (.60), Laser (.67) and every other DEF gun except the space-reaching ones. With range 560 it can still reach the thermosphere. That breaks the "clean altitude ladder" the Keeper praises two entries later. Either the ceiling is deliberate (then say so in the text) or it is a leftover and should be .6 like the SAM. The Keeper cites the number and never notices.
- **Field Hospital and Nanite Foundry are the same stat twice.** Both feed `auraHeal`'s `max` (4413). Foundry gives 7, hospital 4. A hospital next to a foundry adds nothing. The Keeper says Foundry has a "mild overlap" with the Nanite Turret but misses this one, which is a real overlap.
- **Silo "KEEP (strikes seat)":** fine, but it appears in DEF only for the build bar, and the player text for the DEF drawer never mentions it. No action needed.
- **Missing One-Button check on the Keeper's own changes.** The interceptor "battery link" (+1 magazine per 4 batteries within 600 px) needs a per-building neighbour count to be recomputed whenever any battery is built or lost, and the player cannot see which batteries are "linked." That is invisible state. A flat research bonus (+1 magazine, once) obeys the Law and is easier to read.

---

## 4. Test the tenet

| Keeper change | Verdict |
|---|---|
| **Logistics Hub: floor replaced by `1 / (1 + 0.18 × hubs)`** | **A NERF IN DISGUISE.** The Keeper says "this is a buff to the player's money." The numbers say otherwise. Remaining upkeep today (`1 - min(.6, .18n)`): 1 hub .82, 2 hubs .64, 3 hubs .46, 4+ hubs .40. The Keeper's curve: .85, .74, .65, .58, .53 (5), .41 (8), .36 (10). It is worse than today at every count up to 8 hubs, and only wins at 9 or more. Nobody has 9 hubs at 220 IC each and a 0.4 floor already reached at 4. A real buff with no wall is multiplicative: `0.82^n` gives .82, .67, .55, .45, .37, .30 (6) and never reaches zero. That preserves the Keeper's goal (no hard floor). The "answer" the Keeper names (7678) is also wrong; see section 1. Upkeep cuts also change nothing about the enemy; the brief says upkeep comes from income and never the bank, so there is no enemy answer needed, but say that, not a false citation. |
| **Shield Generator: radius 130 to 260, shared pool, beam absorb, upkeep unchanged** | **Power creep with no enemy answer named.** Radius doubling is four times the area for the same 320 IC and 2 IC/s. The Keeper's "enemy answers" are Autodrone Shieldgen carriers (they shield the *enemy*), Nanite turrets (the *player's* gun) and psionic bursts (no line cited, and I find no code that makes psi ignore domes: `shieldBlocks` has one call site and is not psi-aware). None of the three is an enemy counter to the player's dome. The Annihilator beam absorb removes the only thing a dome currently cannot stop, which is the boss's whole design. The enemy side needs a stated counter (for example a hostile `shield-breaker` investment through `registerInvestment`, the way `rampbreaker` answers walls). Without one, this change is a free win. Also see Aegis of Earth below. |
| **Deflector Shields: +10% max HP on all buildings** | **A blanket buff.** Every building, every type, no cost, no specialisation. The Keeper's answer is "armour-piercing busters ignore armour." `detonateBuster` (9541) is a pinpoint blast with no armour logic at all that I can find, and +10% HP is not armour. The tenet wants specialisation. If the node needs a payoff, tie it to the dome, not to every house. |
| **Field Hospital additive** | **Acceptable by the tenet** ("stacking is only limited by your money"), but the answer given ("Burrowers kill buildings, not units") is irrelevant to unit healing. Real answers exist: `aurabomb` could prefer hospital clusters. Name that. Also, 10 hospitals give +40 HP/s on every unit within 270 px of all of them, which is a lot for infantry with 46 HP. Test it before shipping. |
| **Microrocket node +40% rate vs swarms** | Reasonable specialisation. But it names the Aegis Battery, which fires one guided round per threat and has a rate of 0.99. A rate bonus does little for it. Apply it to the Microrocket Battery only. |
| **Emplacements: restore x1** | Reverses a designer-resolved nerf (see section 2). |

### Aegis of Earth (in flight)

ROADMAP 521 gives the in-flight design: dome HP 1,500 x n per pylon stretch, regen 4%/s after 5 s, reboot at 25%. The Keeper both raises the Shield Generator to 260 px *and* recommends it "stays the small, cheap, upkeep-paying dome." Those two statements contradict each other. Pick one: leave `shieldR` at 130 until Aegis of Earth lands, or make the generator bigger and drop the "small dome" role. I vote the first. A rework before the monument exists is guessing.

---

## 5. What the Keeper missed

1. **The buried Curtain Wall trap** (7603, 4493). Real bug, real cost for the player.
2. **Active ordnance defence outside the DEF list:** the Tractor Beam (4084) swats hostile ordnance off its path (10525-10529) and draws down a charge meter. It is a defense building the audit never mentions (psi seat owns the node, but it belongs in the "answers to bombardment" map).
3. **Siren Net** (4001, ECON) and **Rotary Cannon Works / Plasma Bastion Works** (INFRA, `bDef`) are the city-defense layer. The Keeper folds the last two into the `BDEF` entry in one sentence and skips the Siren Net completely.
4. **Mass-Driver Railway** appears in Dead weight (a `manual` flag) but has no entry. It is a 360 IC railgun with ceiling 0 and a neighbour bonus, which is a DEF gun in everything but its `cat`.
5. **The interceptor's second tier.** `acquireAmiTarget` (10475-10489) also returns "other" ordnance when no rod or buster is in range. So even without the drone fallback, a battery will burn rounds on any small missile. If the aim is "keep the rounds for rods," the fix is a reserve (hold the last round for rods and busters), not only removing line 10544.
6. **Evidence from the playtest reports.** ROADMAP 747 and 755 record players with 7 and 5 AMI batteries and **0 shields** in losing games. The Keeper's top-5 puts the Shield Generator at #2 with no playtest evidence that players want or use domes. The report that does exist says players are not building them, which points at a price, a research gate or visibility problem, not just the radius.
7. **Enemy domes.** `enemyDome` and `enemyField` (11051-11052) already make *enemy* domes block friendly shots. The Keeper's "friendly dome cancels enemy dome" hook is a new mechanic, not a one-line text hook, and needs its own cost/answer entry.
8. **Radar stacking is capped by the tenet text, not the code, and the cap clamp is 100.** The Keeper should say how many radars are useful for stability (nine), not that radars are "cheapest."

---

## 6. Top 5 disagreements and my verdicts

1. **Logistics Hub curve (Keeper: REWORK to `1/(1+0.18n)`, called a buff).** It is worse than today for 1 to 8 hubs. **Verdict: use `0.82^n`, or leave it.** Fix the false enemy-answer citation either way.
2. **Shield Generator rework (Keeper top-5 #2).** Doubling radius is four times the area with no named enemy counter, it fights the Aegis of Earth design, and the playtest reports show 0 shields built. **Verdict: hold it. Do the dead-flag cleanup now; take the radius question to the President together with Aegis of Earth.** If beams must be absorbed, build it in `G.beams`, not `updProj`.
3. **Auto-emplacement upkeep (Keeper top-5 #4).** The nerf is a designer-resolved exception (ROADMAP 1136) with a written reason, and the Keeper's 0.05 IC/s is no brake. Restoring x1 also quadruples nest shots, which is a perf risk. **Verdict: KEEP as is.** Say plainly in the nest text that the forts are weak by design.
4. **Move five aura buildings out of DEF (Keeper top-5 #5).** ROADMAP 857 shows the designer placed them in DEF on purpose. **Verdict: KEEP in DEF.** If the build bar is hard to scan, a sub-header inside DEF is the fix, and that is for the frontend seat.
5. **Curtain Wall "underground is fine."** The code allows buried walls and then ignores them. **Verdict: block `curtain` in `ugAllowed` (one line) or make buried walls work.** The Keeper's KEEP stands only after this. Add to it: Radar's "reveal cloaked units" idea is dropped (no cloaked enemies exist, the cited counter is wrong), and the real counter `aurabomb` is named instead.

Things I agree with the Keeper on and want kept in the Clerk's list: delete `pickDesignated`, `G.designated` and the six `manual` flags (add comment block 10561-10563 to the list); remove the AMI drone fallback (and add a rod reserve); delete `g.shields`; fix Radar's text to "+4 stability cap each."
