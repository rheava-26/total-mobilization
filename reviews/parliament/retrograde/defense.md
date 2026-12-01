# Seat 7: DEFENSE. The Keeper's paper

*Keeper of the `defense` seat. All line numbers are `title.html` on this branch (v4.16.0). I read each one.*

## Opening

Defense is the part of the game that answers the sky. It has to turn "I built a lot of stuff" into "nothing gets through," with no clicking. Right now it is a wide, shallow pile. The research branch is only four nodes and two of them do almost nothing for the player. The DEF build category holds 19 buildings, and eight of those are not defenses at all: they are aura or support buildings. Fire Control is already gone from play but its corpse is still in the code. The good news is that the core guns (CIWS, SAM, Aegis, the Anti-Missile Interceptor) work and read well. The bad news is that the Shield Generator, the one defense that could carry the "fortress world" fantasy, is a tiny 130 px bubble.

---

## The audit

### A. Research nodes (branch `def`, lines 4155-4157, 4164)

**Point Defense** (`pointdefense`, 110 IC x1.6 = 176): +10% global range, and unlocks the Aegis Battery (line 4155; `apply` adds `g.mult.range += .1`).
**Verdict: KEEP.**
**Why:** It is the cheap tier-1 root and the global range buff is real, since `g.mult.range` is read by units and buildings alike (e.g. lines 10342, 10393). The Aegis Battery behind it is a good unit of defense.

**Microrockets** (`microrockets`, 200 x1.6 = 320): sets `g.microrkt`, re-arms Warthog, Lancer and Kite with microrocket pods (lines 3946-3948), unlocks the Microrocket Battery and the Micromissile Barrage strike (line 8845).
**Verdict: UPGRADE.**
**Why:** It is one of the few nodes that touches three systems (aircraft, a building, a strike), which is what the President wanted from chains. But the node's own text says it "re-arms strike aircraft," and the air seat has called air overpowered, so the aircraft half is a pure buff to the thing the President disliked.
**Change:** Keep the aircraft re-arm. Add one defensive payoff so the node belongs to Defense: the Microrocket Battery and Aegis Battery gain +40% rate while a swarm (10 or more small enemies) is inside range. The enemy answer is armoured, slow targets (Leviathan, Bulwark), which ignore the swarm bonus. This is specialisation, not a general buff.

**Deflector Shields** (`shieldtech`, 240 x1.6 = 384, needs Point Defense + Directed Energy): sets `g.shields = true` and unlocks the Shield Generator (line 4157).
**Verdict: REWORK.**
**Why:** `g.shields` is set and never read anywhere (grep finds only the line that sets it). The node's only real effect is unlocking one 130 px dome (see the Shield Generator entry). It is also a prerequisite of Miniaturized Shielding and, through that, of Superhumans (line 4146), so it carries more weight than its effect.
**Change:** Delete the dead `g.shields` flag. Make the node do something on its own: all friendly buildings take the free "ablative skin" of +10% max HP (a building HP buff the enemy answers with armour-piercing busters, which already ignore armour per `detonateBuster`, line 9541). Then the dome is a bonus, not the whole node.

**Miniaturized Shielding** (`minishield`, 300 x1.6 = 480, needs Deflector Shields + Space Age): every capital and naval hull gets a personal shield pool (line 4164; shield values at lines 3963-3967: cruiser 130, battleship 160, carrier 170, skycruiser 610, nanoforge 950).
**Verdict: KEEP.**
**Why:** It is a real chain node. It reaches into naval and capital ships and gates Superhumans (4146). That is the cross-branch linking the President asked for. The numbers are small for the top ships (950 on a 2,400 HP Nanoforge), but the fix belongs to the air/sea seat.

### B. Buildings in the DEF category

**Bunker** (line 4023): 110 IC, 200 HP, a tracer gun reaching 360 px and ceiling 0.80, garrisoned by one rifleman. It becomes plasma-armed after Plasma Weapons (`plasmaable`, read at line 10554).
**Verdict: KEEP.**
**Why:** Cheap, always available, and the only DEF gun that hits ground units. It is the base block of the Line. The `manual: true` flag on it is dead (see Dead weight).

**CIWS "Sentry"** (line 4024): 130 IC, rotary flak, range 560, ceiling 0.4, `noGround`. Shreds bombs, missiles and rods.
**Verdict: KEEP.**
**Why:** It is the cheap volume answer to ordnance and it scales with count, which fits the One-Button Law. The ceiling of 0.4 is honest: it cannot reach space.

**SAM Battery** (line 4025): 200 IC, rocket, range 620, ceiling 0.60, can be buried (`ugFire`, with the buried-fire code at line 10555).
**Verdict: KEEP.**
**Why:** Mid-altitude air cover that can hide underground. It is a clean altitude-ladder rung.

**Radar** (line 4026): 100 IC. An `aura: { range: 1.12 }` for +12% range, plus `econ.stab: 0.3`.
**Verdict: UPGRADE.**
**Why:** The aura stacks additively in `auraAt` (line 4404: `m += aura - 1`), so 33 radars give about +400% range. The designer has ruled that stacking is intended. But the text says it "slightly raises your stability cap," and the code gives `0.3 x 14 = +4.2` cap per radar (line 8104, `capBonus += es * 14`; confirmed by the info panel at 13289). That is not slight, and stability seat should know radars are the cheapest cap source in the game.
**Change:** Fix the text to say "+4 stability cap each." Add one reason to own radars beyond range: radars in the aura reveal enemy cloaked or burrowing units (the enemy's answer: Burrowers dig under a radar's range per `fearEnemyTick`, line 7623).

**Missile Silo** (line 4027): 420 IC, a launch site with a 3-round magazine reloading from the munitions stockpile.
**Verdict: KEEP (owned by the strikes seat).**
**Why:** It sits in the DEF category only for the build bar. I make no change here.

**Aegis Battery** (line 4028): 200 IC, guided interceptor `aegismsl`, range 700, ceiling 0.60, `guidedpd`, `noGround`, can be buried. One guided round per threat, sky only (`fireCeil` with `guidedpd`, line 10560).
**Verdict: KEEP.**
**Why:** This is the smart answer to saturation fire, and it uses a real homing sim (line 5530, turn rate 4.4, burn `MSL_BURN_AEGIS`). It needs no attention. The research gate (Point Defense) is cheap enough.

**Microrocket Battery** (line 4029): 240 IC, `microrkt`, range 860, rate 2.86, ceiling 0.56, can be buried.
**Verdict: KEEP.**
**Why:** It is the swarm shredder. The longest-range cheap gun in the DEF list, and it is hard to confuse with any other building.

**Anti-Missile Interceptor** (line 4031, the comment block above it at 4030): 500 IC, `ami: true`, magazine of 4, one round back every `AMI_REARM = 10` s (line 10474), `ceil: 0`, range 1250. `acquireAmiTarget` ranks rods and busters first and ignores decoys (line 10475).
**Verdict: UPGRADE.**
**Why:** This is the only DEF building that can touch space, and it is the answer to the Autofleet's bombardment, so it is the right shape. But the code at line 10544 falls back to `acquireEnemy` when no ordnance is in range, so an idle battery burns its four precious rounds on a passing drone. That is a trap: the player will find the magazine empty the moment a rod comes. Also, the description says "reloads one every ~10s," which is true, but a magazine of 4 cannot ever scale with volume.
**Change:** Remove the `acquireEnemy` fallback (line 10544). Interceptors only ever fire at ordnance. Add an upgrade path on the research tree: Point Defense adds +1 magazine per 4 built within 600 px (a "battery link" that scales with count, no steering). The enemy answer is already there: a saturation barrage or an Orbital Annihilator beam, which the interceptor cannot hit.

**Shield Generator** (line 4032): 320 IC, 300 HP, `shieldR: 130`, `shieldHp: 900`, upkeep 2 IC/s. `shieldBlocks` tests a point against the dome (line 11014), and `updProj` makes each hostile projectile spend `dmg + 30` (+90 for rods, +50 for sub-bombs) of the dome's pool (line 11050). Recharge is 28 HP/s (line 10517).
**Verdict: REWORK.**
**Why:** Three problems, all verified.
1. 130 px is tiny. A single city is wider than that, and a rod's splash is bigger than that.
2. `shieldBlocks` returns only the first dome whose bubble holds the point (line 11016), so overlapping domes do not share load or stack. Ten generators in a row act like ten separate small shields, not one big one.
3. The early-out at line 11050 only handles `updProj` projectiles. Beams (`k === 'beam'`, line 11037) and the hitscan particle line skip the shield entirely, so the Orbital Annihilator's charged beam is untouched by the thing that is supposed to stop orbital fire.
**Change:** Raise `shieldR` to 260 and make overlapping domes share one pool (sum the HP of every dome covering the point, spend from the strongest first). The upkeep of 2 IC/s stays; it is the real cost, per the tenet. Let the dome absorb enemy beams at 1 HP per damage dealt. The enemy answer: Autodrone Shieldgen carriers and the Nanite smart rounds (`naniteturret`, "chewing through shields") already exist, and psionic bursts ignore domes. *This interacts with Aegis of Earth (v4.17, in flight): do not build both at once. Decide which one owns the large dome.*

**Particle Cannon** (line 4033): 440 IC, `particle` hitscan (line 5533), 130 dmg, rate 4.5, range 1600, `ceil: 0`. Needs Particle Beams (energy seat).
**Verdict: KEEP.**
**Why:** True hitscan, hits any altitude, cannot be intercepted (`PD_UNINTERCEPTABLE`, line 10634 covers kinetic slugs). A strong, honest late tool.

**Orbital Gun** (line 4034): 460 IC, `rail`, 72 dmg, rate 5.5, range 1500, `ceil: 0`. Needs Orbital Command. A monumental version is in flight (v4.17).
**Verdict: KEEP (space seat owns it).**
**Why:** It is the early space-reaching gun. Nothing changes here until v4.17 lands.

**Laser Tower** (line 4060): 150 IC, `beam`, range 560, rate 1.9, ceiling 0.67. Needs Directed Energy.
**Verdict: KEEP.**
**Why:** Cheap and with a clear ceiling that makes its limits obvious ("lasers cannot punch into orbit").

**Plasma Turret** (line 4062): 220 IC, `plasball`, 75 dmg, range 640, ceiling 0.56. Needs Plasma.
**Verdict: KEEP.**
**Why:** It is the direct upgrade of the Bunker, in the right place.

**Nanite Turret** (line 4063): 170 IC, `smart` rounds, range 660. Needs Nanotechnology.
**Verdict: KEEP.**
**Why:** It is the one DEF gun that wins against armour and shields. That is real specialisation. The Nanite Foundry also fires the same round (below), which is a mild overlap.

**Ammunition Depot** (line 4073): 160 IC, aura +25% fire rate in 260 px, garrison 2. No research.
**Verdict: KEEP.**
**Why:** Stacks additively (`auraAt`), which is the designer-approved "only limited by your money." It is the clearest "huge bonus" building.

**Nanite Foundry** (line 4085): 300 IC, repairs 7 HP/s in 240 px, builds and digs +60% faster, fires smart rounds. Needs Nanotechnology.
**Verdict: KEEP (automation seat owns the node).**
**Why:** It is a legitimate multi-purpose building. Keeping it in the DEF list is fine.

**War Academy** (line 4092): 260 IC, +15% damage aura in 300 px, stacking, garrison 1.
**Verdict: KEEP.**
**Why:** A clean "volume" building. Its stack is intended.

**Field Hospital** (line 4093): 150 IC, heals 4 HP/s in 270 px, and "does not stack" (`auraHeal` takes the maximum, line 4410).
**Verdict: UPGRADE.**
**Why:** This is the one aura in the list that explicitly does not stack, which contradicts the "no stacking caps" rule and the "scale with volume" law. A player who builds 20 hospitals gets exactly the same heal as one.
**Change:** Make `auraHeal` additive (+4 HP/s per hospital in range). The enemy answer: the Autodrone Whistler and Pelter volley fire is burst damage that outpaces heal, and Burrowers kill buildings, not units. Heal does not fix burst.

**Logistics Hub** (line 4094): 220 IC, cuts total standing upkeep 18% per hub, and makes 0.3 Alloy and 0.3 Rocket Parts. The cut is floored: `Math.min(.6, bmod().upkeepCut)` (line 8119).
**Verdict: REWORK.**
**Why:** It is an economy building in the DEF list, and its hard floor of 40% is a stacking cap, which the rules forbid. The floor also means the 4th hub does nothing.
**Change:** MERGE it into the economy seat's list (move the entry out of `cat: 'DEF'`), and replace the floor with a diminishing curve, not a hard wall: `1 / (1 + 0.18 x hubs)`. With 10 hubs that is about 36% of raw upkeep, so it never reaches zero but it keeps paying. This is a buff to the player's money, so name the answer: the enemy's Fear investments already tax large standing armies (`registerInvestment`, line 7678 and nearby).

**Curtain Wall** (line 4037, category INFRA but assigned to this seat): 25 IC, 600 HP, armor 8, 0.5 IC per minute upkeep. `curtainClamp` halts a ground enemy at the first wall edge (line 7605). Eight or more walls call in Rampart Breakers (`LN.BREAKER_WALLS = 8`, line 7597), which hit walls four times as hard.
**Verdict: KEEP.**
**Why:** This is the best new defensive idea on this branch. It has a cost (upkeep), an enemy answer (the breaker), and it fits the one-dimensional Line exactly. The "8 walls summon the breaker" rule is the right kind of counter.
**One note:** the curtain is flagged `!b.ug`, so an underground wall is ignored by `curtainWalls` (line 7600). There is no way to build a wall underground, so that is fine, but it should be a hard rule, not an accident.

**Auto-Emplacements: MG Nest, Flak Nest, Field Gun** (lines 5191-5193): free forts raised by dug-in infantry, with `EMPLACE_DMG_MUL = 0.5` and `EMPLACE_FIRERATE_MUL = 0.5` (lines 5185-5186).
**Verdict: REWORK.**
**Why:** The comment on line 5184 itself calls this "the one authorized exception to the power-fantasy tenet." These are FREE, so the cost is not the player's money. A blanket halving of both damage and fire rate makes every nest do one quarter of its stated output. It is the single hard nerf in the domain.
**Change:** Give the cost back as a real cost, not a hidden multiplier. Put a standing upkeep on each nest (0.05 IC/s, drawn from income per the "upkeep from income" rule) and restore dmg and rate to x1. At hundreds of nests the upkeep becomes the brake, and the player decides. The enemy answer is already built: Pelters and Earthbreakers kill nests in volume.

**Populace self-defense and city tiers** (`BDEF`, line 10457; `populaceDefend`, line 10458; `cityDefend`, line 10466): every building has rifles; cities get rotary then plasma after the Rotary Cannon Works and Plasma Bastion Works.
**Verdict: KEEP.**
**Why:** It is a free floor under every building, and it scales without attention. The comment on line 10453 is right that the `pd` flag is not dead.

### C. Fire Control

**Fire Control** (the old hand-directed gun system): removed. `pickDesignated` (line 10564) early-outs on `!G.fireControl`, and `G.fireControl` is never set anywhere.
**Verdict: CUT (finish the job).**
**What is lost:** nothing. It is already a no-op.
**What depends on it (grep results):**
- `pickDesignated` is called at lines 10426, 10431 and 10434 (squad member targeting); each already falls through to `acqBody` or `sharedTgt`.
- A stale comment mentions it at lines 4604, 4671, 9794, 9980, 10026, 10377 and 10433.
- `G.designated` is read at line 10565 but never created anywhere, so any future code that sets `G.fireControl` would throw.
- The `manual: true` flag on six buildings (see below).
- The changelog entries for v3.9.0, v3.14.0 and v3.20.0 (lines 626, 632, 638). Leave those; they are history.
**Change:** Delete `pickDesignated`, replace the three call sites with their existing fallbacks, delete the comments.

---

## Dead weight

1. **`manual: true`** on the Bunker, Microrocket Battery, Particle Cannon, Orbital Gun, Laser Tower and Mass-Driver Railway (lines 4023, 4029, 4033, 4034, 4060, 4076). Grepping `\.manual\b` (outside `cam.manualT`) finds no read of it anywhere. It is a leftover Fire Control marker.
2. **`g.shields = true`** (line 4157) is set by Deflector Shields and never read.
3. **`pickDesignated` and `G.designated`** (lines 10564-10570), covered above.
4. **`heavy: true`**: only read for a screen-shake and smoke burst on firing (line 10559: `b.d.heavy || b.key === 'massrail'`). It is cosmetic; keep it but call it what it is.
5. **Five support buildings in a DEF list** (Ammunition Depot, Nanite Foundry, War Academy, Field Hospital, Logistics Hub). They are fine buildings in the wrong drawer. The build bar groups by `cat`, and a player hunting for a gun has to scroll past aura buildings.
6. **Event choice "Personal shield generators for the housing blocks"** (line 1146) uses the `shieldtech` gate and a flat +150 HP (`EVT1.shieldHpBonus`, line 1131) with a +1 IC/s upkeep per Housing Block. This is a second, unrelated "shield" system that shares only the name.

## Broken or invisible

1. **The Anti-Missile Interceptor wastes its magazine.** Line 10544 falls back to `acquireEnemy` when there is no ordnance, so it fires its four rounds at drones. The player sees "Interceptors 0 / 4" at the exact moment a rod appears (info panel, line 12387).
2. **Shield domes ignore beams.** `updProj` skips `beam`, `pbeam`, `particlebeam`, `pdfan` and `flakring` before reaching the shield test (line 11037). The text says it stops "rods, missiles and bombs," which is true, but a player will assume it covers the Orbital Annihilator's beam and it does not.
3. **Overlapping shield domes do not combine.** `shieldBlocks` returns the first dome (line 11016). A row of generators looks like a wall and behaves like separate small shields.
4. **Shield "recharge" is not what the text says.** The pool recharges 28/s even at zero or below (line 10517) and `shieldBlocks` only skips a dome at `<= 0`. A broken dome can be negative and takes time to climb back, but it never goes "down" with a visible state. The player cannot tell when it is broken.
5. **Radar's stability cap is +4.2 each** (`es * 14`, line 8104), while the text says "slightly."
6. **Field Hospital "does not stack"** is stated in the text and true in code (`auraHeal` takes `Math.max`, line 4413), which breaks the scale-with-volume rule.
7. **Logistics Hub floors at 40%** (line 8119) and the text mentions it, but the 4th hub is dead money.
8. **The Microrocket node text** says it "re-arms strike aircraft" and the air seat has called air overpowered. Check this with that seat.

## Missed chains

1. **Radar and the Anti-Missile Interceptor.** Radar boosts range (`radarBoost`, line 10451) and the interceptor uses it, so they already chain, but no text says so.
2. **Shield Generator and the Fear system.** The enemy has Shieldgen carriers, yet nothing in Defense says "my dome counters yours." Add a one-line hook: a friendly dome overlapping an enemy dome cancels both for the overlap.
3. **Point Defense should reach the strikes seat.** An interceptor magazine that scales with Point Defense would make "we shot down their rods" a real stat on the after-action report.
4. **Curtain Wall and the Hammer/ground seat.** Walls halt enemies at a fixed x; mortars and the Hammer could use that "halted" flag as a bonus-damage mark. Right now nothing rewards the player for having a wall plus artillery behind it.
5. **Aegis of Earth (v4.17).** The pylon domes will overlap the Shield Generator. Decide in advance which is the large dome, or the two will be redundant. I recommend the Shield Generator stays the small, cheap, upkeep-paying dome and the Aegis of Earth is the monumental one.
6. **Stability Armour (v4.18).** It will likely read the same "stability cap" as Radar. Radar's +4.2 per building will need a second look then.

## The Keeper's top 5

1. **CUT the dead Fire Control code and the `manual` flags.** Delete `pickDesignated`, `G.designated`, the six `manual: true` flags and the stale comments. Costs nothing, removes a trap.
2. **REWORK the Shield Generator.** Raise `shieldR` from 130 to 260, make overlapping domes share one pool, and make domes absorb enemy beams. Keep the 2 IC/s upkeep as the real cost.
3. **UPGRADE the Anti-Missile Interceptor.** Remove the drone fallback (line 10544) so the magazine is only ever spent on ordnance, and let Point Defense add +1 magazine per 4 batteries.
4. **REWORK the hidden nerf on auto-emplacements.** Replace `EMPLACE_DMG_MUL`/`EMPLACE_FIRERATE_MUL` = 0.5 with a small per-nest upkeep so the cost is visible and the player decides.
5. **REWORK Deflector Shields and the DEF drawer.** Give the node a real effect (+10% building HP) and delete `g.shields`, move the five aura buildings out of the DEF list, and replace the Logistics Hub's 40% floor with a diminishing curve.
