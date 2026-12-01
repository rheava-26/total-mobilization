# Seat 8: GROUND. The Keeper's paper

*Domain: every ground unit, garrisons, the Line (pin, cellars, walls), entrenchment, the Hammer, artillery. Audited in `title.html` (14,804 lines, v4.16.0). Line numbers are from that file as it stands today.*

I am the Keeper of the ground. The ground is the one-dimensional strip where the invasion lands and where the President's army stands and shoots. It is meant to be the cheap, massed, dug-in half of the game: you click, units come out, they march to the fight and hold. Today it is half good. The Line, the pin, entrenchment and the Hammer are real, automatic systems that fit the One-Button Law. But the garrison economy is switched off until you build a special building, one hidden cap quietly kills garrison scale, two ground units are copies of each other, and the damage model has a cliff at armour 4 that punishes exactly the cheap units the President wants massed. Most of what follows is fixes, not cuts.

---

## How the ground works today (the facts the entries lean on)

- **Ground units** are the 24 defs with `domain: 'ground'` (L3796-3910). Six are static (`speed: 0`): Hailstorm, Aegis-AA, Lance, the Pylon. They are turrets that cost army weight.
- **Army cap** is a weight budget: `armyCap()` = (12 + MP/25 + bonuses) x `ARMY_WEIGHT_MULT` 6 (L4433, L4416). Unit weight is `defWeight` = `d.wt` or `deriveWeight`: capitals 4-6, hp>=300 weighs 2, hp>=180 weighs 1.5, else 1 (L4423-4431).
- **Idle advance:** an idle ground unit with a weapon marches at 1.3x speed toward the nearest threat (L10251-10279, `GROUND_ADVANCE_MUL` L5417). Glass long-range units (armour <= 4, range >= 550) hold at 82% of their range and kite back (L10240-10247). Badly hurt, unsupported units fall back (L10265-10277).
- **Damage to ground units** goes through `_hurtCore` (L5832-5847). Armour counts x0.55, hits land x1.3, and a unit with armour under 4 takes a further x2.7 while armour 4 and up takes x1.9. Entrenchment then removes up to 60%.

---

## The audit: ground units

### Infantry
- **Today:** a three-body rifle squad (one unit, one army slot) with a built-in AT/AA trooper. 100 IC, 28 MP, hp 46 (spawned at 66% per body), armour 2, range 260, dmg 11 per rate 0.99 (L3796, `SQUAD_LOADOUT.inf` L4589). Its rifle rounds are tagged `pin` (L10414), and it is the only unit that enters rail-hub cellars (L7619).
- **Verdict: UPGRADE.**
- **Why:** it is the backbone of the Line (pin, cellars, emplacements) and the only unit with three real jobs. But it is the most expensive MP unit on the field, and it sits on the armour cliff: armour 2 takes x2.7 x1.3 = 3.5x hits, where Shock Troopers (armour 4) take 2.47x.
- **Change:** raise infantry armour 2 to 4 only through the smoothing in "Broken or invisible" 1, not a stat bump. Cut MP cost 28 to 20 so the one unit that holds the Line is not the one the cap starves. Enemy answer: the fleet's bombers, pelters and cluster ordnance are all splash, and the squad is still glass inside it. Nothing about the enemy changes.

### MBT "Aegis"
- **Today:** 120 IC, 14 MP, hp 110, armour 8, range 300, dmg 40 per 4.84, arcing shell, groups of 3 (L3797). Fusion makes it amphibious at speed 16 (L3933, `AMPH_SPEED` L3925). Plasma re-arms it to hp 150, dmg 66, range 560 (L3934).
- **Verdict: KEEP.**
- **Why:** the cheapest armour on the line, the Hammer's workhorse, and its ds is thin ("Main battle tank battery. Arcing cannon.", no numbers). Fix only the text: reach, damage, cadence, "groups of three".

### Heavy "Goliath"
- **Today:** 230 IC, 24 MP, hp 230, armour 16, range 320, dmg 70 per 6.16, needs 2 Heavy Alloy and the `metals` research (L3798). Plasma gives hp 300, range 600 (L3936).
- **Verdict: KEEP.**
- **Why:** the Mammoth beats it on paper (dps ~16 vs ~11, hp 340 vs 230 per about the same IC), but the Goliath is the research-only path and the Mammoth needs a Heavy Foundry. Two ways to the same slot is fine, because one is research and one is a building. Leave it.

### AA "Hailstorm"
- **Today:** a static rotary flak gun. 100 IC, hp 65, armour 3, range 440, reaches the mesosphere, dmg 11 per 0.45 (L3799).
- **Verdict: KEEP.**
- **Why:** cheap, strong anti-air that scales with volume. It does cost army weight where a Bunker does not, and it digs in and raises emplacements like any other ground unit (the dig-in code runs for every ground unit, L10293-10301). Armour 3 puts it on the glass side of the cliff.

### SPG "Thunder"
- **Today:** 170 IC, hp 55, armour 2, range 780, dmg 44 per 4.2, shell bursts for 60% in 36 px; when idle it fires one volley at the marked landing zone for half damage (L3800, `regFire` L5738).
- **Verdict: KEEP.**
- **Why:** it is the artillery that shows the Registered Targets idea best, and it is automatic. The splash radius means massed enemies pay for clumping. Plasma "Thunder-P" (L3938) is a real upgrade, not a reskin.

### MLRS "Tempest"
- **Today:** 190 IC, hp 50, armour 2, range 720, 4 rockets of 9 per 3 s (dps 12), needs `rocketry` (L3801).
- **Verdict: REWORK.**
- **Why:** it is strictly beaten by the Hydra. The Hydra (L3805) costs 210 IC, has hp 70, range 820 and dps 17.8, and needs only a Missile Works, no research. A researched unit that loses to a no-research unit in every column is dead weight.
- **Change:** make the Tempest the heavy saturation weapon. `burstN 4 -> 8`, `rate 3 -> 4.5`, `range 720 -> 900`, dmg 9 unchanged: 72 per salvo, dps 16, in one long ripple. It stays hp 50, armour 2. Enemy answer: a bigger ripple on a long cooldown is the same glass target, and the fleet's pelter ground artillery already out-ranges nothing here but kills glass fast. Keep the `ALLY_UPGRADE arty -> mlrs` rung (L9171) and `REG_KEYS` (L5485).

### SAM "Aegis-AA"
- **Today:** a static SAM. 220 IC, hp 55, armour 3, range 620, ceil 0.60, dmg 30 per 3.4, `rocketry` (L3802).
- **Verdict: KEEP.**
- **Why:** the guided answer to the air layer, and distinct from flak. Same army-weight and armour-3 notes as the Hailstorm.

### Railgun "Lance"
- **Today:** a static hypervelocity gun. 290 IC, hp 60, armour 4, range 1000, reaches any altitude (`ceil: 0`), needs `kinetics` and a Steel deposit (L3803).
- **Verdict: KEEP.**
- **Why:** the only ground gun that touches orbit, and the one place a strategic resource is a hard gate that the player feels. Steel also gives -18% ground costs (`srMult` L4436), so the deposit pays off twice.

### Hydra Rocket Battery
- **Today:** 210 IC, hp 70, armour 3, range 820, 4 rockets of 8 per 1.8 (dps 17.8), needs a Missile Works (L3805). The Works also garrisons a free Hydra per nearby Factory (L4052).
- **Verdict: KEEP.**
- **Why:** the no-research parallel path the design wants. After the Tempest rework the two are distinct: Hydra is the cheap fast ripple, Tempest the heavy long one.

### Mammoth Super-Heavy
- **Today:** 340 IC, hp 340, armour 22, range 360, 48 per 3.0 shell, 3 Heavy Alloy, needs a Heavy Foundry. Its shells hit anchored enemies, domes, fields and Walls for triple damage (`FIRE_CTX.br` L10335, `LN.BREACH_MUL` L7597, applied at L11051-11052).
- **Verdict: KEEP.**
- **Why:** it is the specialist: a huge bonus against the right target. The breach rule works against fields and domes (verified at L11051-11052). One caveat: `breachTarget()` (L7613) is dead code (see Dead weight), so the shell's breach hit on anchored bosses and Fear Walls is described but never used.

### TEL "Anvil"
- **Today:** a launcher truck. 300 IC, hp 120, armour 6, speed 4, a 4-dmg tracer gun, holds 2 rounds (L3812). Launches any strike from where it stands (`isSite` L8924).
- **Verdict: REWORK.**
- **Why:** nothing in the movement code excludes launchers (grep `launcher` finds no hit in the update loop). The idle-advance branch is gated only by `d.speed > 0 && d.weapon` (L10251). So the TEL has a speed and a gun, and it marches to within 70% of range (about 170 px) of the enemy, dragging the strategic launcher into the fight. That is a per-unit-attention defect in reverse: the player must babysit it.
- **Change:** skip the idle-advance and the Hammer for any `d.launcher` unit (one line: add `!d.launcher` to the L10251 condition). It stays where it was placed, which is what "dispersed launcher" means. Strike numbers belong to the `strikes` seat.

### Combat Androids
- **Today:** 180 IC, only 5 MP, hp 150, armour 12, range 360, 53 per 3.52 (dps 15), needs `robotics` (L3865). Also built by the Battle-Droid Foundry (L4074).
- **Verdict: KEEP.**
- **Why:** the "no manpower" path to a big army, which is the whole point of Robotics. Cheap in MP, mid in IC. No change.

### Colossus Walker
- **Today:** 620 IC, hp 900, armour 30, range 680, beam dmg 90 per 3.0, ceil 0.67, `wt` 5 (L3866). Built at the Battle-Droid Foundry.
- **Verdict: KEEP.**
- **Why:** a walking superweapon that reaches the mesosphere. It is in the Hammer list (L7003). Armour 30 is the hardest ground body outside the capitals.

### Land Dreadnought
- **Today:** a capital, 1,500 IC, hp 2,400, armour 32, range 1500, rail dmg 210 per 5.2, shield 500, upkeep 13 IC/s, from the Grand Arsenal (L3895).
- **Verdict: KEEP.**
- **Why:** the "rolling siege battleship" the Line needs: out-ranges everything on the ground. Upkeep comes out of income (L8110), as the rules want. It is in the Hammer list, but at speed 3 (4.5 amphibious) it cannot get anywhere in 45 s (see the Hammer entry).

### War Colossus
- **Today:** a capital, 1,750 IC, hp 2,800, armour 36, plasma arc 170 per 2.6, a missile battery for air, shield 700, upkeep 16 (L3898).
- **Verdict: KEEP.**
- **Why:** the best single ground body in the game and a good scale-up target for a rich player. The tenet says yes.

### Mobile Command Fortress
- **Today:** a capital, 1,300 IC, hp 2,200, a command aura (+25% fire rate, +20% range, 520 px), a 3-inf garrison of its own, shield 800, upkeep 12 (L3899).
- **Verdict: KEEP.**
- **Why:** the support capital. Its aura is automatic and its garrison is free. Nothing to fix.

### Shock Troopers
- **Today:** 60 IC, 9 MP, hp 70, armour 4, speed 20, 20 per 0.92 (dps 21.7), groups of 6, needs `biotech` (L3900).
- **Verdict: REWORK.**
- **Why:** it beats Infantry in every column (cost 60 vs 100 IC, hp 70 vs 46, speed 20 vs 14, MP 9 vs 28) and reaches that with one cheap research node. Infantry's only edge is the squad body count, the pin and the cellar. The result is that after Biotech nobody builds Infantry.
- **Change:** do not nerf Shock. Give them a cost that matches their job: IC 60 -> 80, and the dig-in is theirs (they have no pin, no cellar). The real fix is the Infantry buff above plus the armour smoothing. Enemy answer to a massed fast infantry army is splash, which the fleet already has.

### Veteran Guard
- **Today:** 150 IC, 22 MP, hp 140, armour 12, range 340, 37 per 2.86 (dps 12.9), needs a Veterans' Hall, no research (L3902).
- **Verdict: KEEP.**
- **Why:** the research-free elite. It costs 22 MP against the Cyborg's 8, so manpower is the price of skipping research, which is a fair trade. It is missing from the Hammer list (see below).

### Cybernetic Legion
- **Today:** 200 IC, 8 MP, hp 230, armour 16, range 400, 66 per 3.3 (dps 20), needs `transhuman` (L3903).
- **Verdict: KEEP.**
- **Why:** the elite infantry for the research path. Solid.

### Clone Battalion
- **Today:** 28 IC, 2 MP, hp 34, armour 2, 9 per 1.1, groups of 10 (L3904).
- **Verdict: KEEP.**
- **Why:** "scale and exponential growth" in one unit. Its armour 2 means each clone takes 3.5x hits, and that is the unit's price, not a bug. The smoothing change helps it a little (about 15% less damage).

### Titan
- **Today:** 760 IC, hp 1,300, armour 26, range 720, plasma arc 210 per 3.6, `wt` 6 (L3907). A living superweapon.
- **Verdict: UPGRADE (one line).**
- **Why:** it is the only heavy ground superweapon missing from `DF.HAM_KEYS` (L7003), so the Hammer never sends it. Add `titan: 1` to the list. It is the same class as the Colossus, which is in the list. Enemy answer: none needed, it only walks toward the drop zone the fleet announced.

### Psi-Troopers
- **Today:** 150 IC, 10 MP, hp 90, armour 5, range 520, plasma 44 per 2.2, reaches any altitude (`ceil: 0`), needs `psionics` (L3908).
- **Verdict: KEEP** (the `psi` seat owns the tech).
- **Why:** the ground unit that can pluck rods and busters from orbit. Good specialist.

### Telekinetic Pylon
- **Today:** a static superweapon, 560 IC, hp 300, armour 6, range 1150, 154 per 4.4 at any altitude (L3909).
- **Verdict: KEEP** (the `psi` seat owns it).
- **Why:** a static superweapon that is also a turret. It is a "ground unit" only by label; it cannot walk and it counts against the army cap.

### Shapeshifters
- **Today:** 300 IC, 6 MP, hp 260, armour 14, speed 24, plasma 75 per 1.98; latches onto armoured ground targets for +15% damage from all sources (L3910, mark at L5805).
- **Verdict: KEEP** (the `psi` seat owns it).
- **Why:** the only unit that makes other units stronger by touching the enemy. `crewed: true` is correct and documented.

---

## The audit: garrisons

### The garrison economy (global)
- **Today:** buildings with a `garrison` field raise free defenders every 22 s (`fillT`) up to a global weight budget `garrisonCap()` = the sum of `garrisonCap` on Stockpiles (+20 each) and the Fortress HQ (+12) (L4437, fill pass L8226-8240). Each live garrisoner costs 0.12 IC/s per weight (L4437, L8110).
- **Verdict: REWORK.**
- **Why:** with no Stockpile built, the cap is **0**, so every Barracks, Bunker, Factory and Ammo Depot garrison is dead (both the fill pass L8238 and the on-build spawn L4560 check `garrLive + gw <= G.garrCap`). The HUD cell shows `0/0`. The Barracks tells the player it "keeps a small standing garrison" (L4010) and the tip is titled "GARRISON IS FREE" (L14154). Neither is true until the player finds an obscure INFRA building. ROADMAP L454-463 already records the designer rejecting this abstract ceiling.
- **Change:** give every garrison building its own local slots with no global gate, and turn Stockpiles into a **bonus** (+20 weight reserve that refills destroyed garrisons faster), not a requirement. Concretely: base `garrisonCap()` = 12 + 20 per Stockpile + 12 per Fortress HQ. Enemy answer: garrisons still die to splash, still cost upkeep from income, and the fleet's drop zone is announced.

### Hidden local cap: shared "nearby" count
- **Today:** the per-building top-up counts every garrison unit of the same key within 220 px, whoever raised it (`nearby++` at L8237-8238, no home check).
- **Verdict: REWORK (bug).**
- **Why:** it caps garrison **by area, not by building count**. Ten Barracks inside 220 px of each other (an ordinary sprawl, the whole point of the game) share one set of three infantry. That directly violates "everything scales with volume" and the stacking rule.
- **Change:** count only garrisoners whose `garrHome === b`. The global weight budget and upkeep already bound it. No other change.

### Barracks
- **Today:** 70 IC, three infantry, weight 1 (L4010).
- **Verdict: KEEP.** The cheapest way to stand a line; see the garrison rework.

### Bunker (garrison part)
- **Today:** 110 IC, hardened auto-gun with one rifleman garrison (L4023). Counts as fortification 2 (the best cover) in `fortBonusAt` (L5174).
- **Verdict: KEEP.** The `defense` seat owns the gun; as ground it is the deepest dug-in post.

### Factory garrison
- **Today:** keeps tanks, infantry and AA, n 3 (L4008). Weight is the default 1 for each, tank included.
- **Verdict: UPGRADE (one number).**
- **Why:** a Garrison Factory's tank counts weight 3 (L4042) but a Factory's identical tank counts 1, so the same unit has two prices. Set the Factory's garrison `weight` to match the unit: tank 2, inf 1, aa 1 (use the `keys` weights), or default every garrisoned tank to `weight: 2`.

### Garrison Stockpile
- **Today:** 140 IC, +20 garrison weight budget, holds no units (L4041).
- **Verdict: REWORK.** See the global economy entry: a bonus, not a gate.

### Garrison Factory
- **Today:** 200 IC, two tanks weight 3, aura +80% garrison fill speed in 300 px (L4042).
- **Verdict: KEEP.** The fill-speed aura (`garrSpd`) works (L8232), and ROADMAP L463 wanted these retired, but they are the only way to fill a big sprawl fast. Keep.

### Mobilization Hub
- **Today:** 110 IC, +50% fill speed in 340 px, no troops (L4043).
- **Verdict: MERGE into Garrison Factory.**
- **Why:** it is a Garrison Factory aura without the tanks, at about half the price. Two buildings doing one job. Give the Factory a bigger radius (340) and cut the Hub.
- **Cut notes:** references to `mobhub` are the `UNIT_DEFS`/`BUILDINGS` entry and any build-bar listing; grep before removal. Old saves that hold one need the key kept as an alias for one release.

### Fortress HQ
- **Today:** 300 IC, armour 8, +12 garrison budget, tank + AA garrison, +50% fill aura (L4096).
- **Verdict: KEEP.** The one building that does the whole garrison job alone.

### Garrison Aura Works: Missile Works, Heavy Foundry, Armor Plate Mill (ground side)
- **Today:** each arms every Factory within 320 px with an extra standing Hydra, Mammoth or Goliath (L4052-4055, fill pass L8243-8262). Overlapping Works of one kind **stack** (`covering`).
- **Verdict: KEEP.**
- **Why:** this is the model the rest should copy: the stacking is intentional ("limited only by money") and the line is automatic. They share the global budget, which hits the same zero-cap problem above.

### Veterans' Hall and War Academy
- **Today:** the Hall (190 IC) unlocks Veteran Guard and keeps one on guard (L4095). The Academy (260 IC) gives +15% damage to every unit in 300 px, stacking (L4092).
- **Verdict: KEEP both.** The Academy aura is the only army-wide damage building and it stacks; the Hall is the research-free elite path.

---

## The audit: the Line

### Curtain Wall
- **Today:** 25 IC, 600 hp, armour 8; enemy ground units stop at its edge until it breaks; upkeep 0.5 IC per minute (L4037, `curtainClamp` L7604). Eight or more walls call Rampart Breakers (`BREAKER_WALLS` 8, L7679), which hit walls x4.
- **Verdict: KEEP.**
- **Why:** cheap, automatic, scales with volume, and it names the enemy's answer (the Breaker). That is exactly the pattern the tenet wants. The ds states the numbers.

### Infantry pin
- **Today:** a hit by an Infantry round pins a ground enemy for 3 s: x0.65 speed and x0.65 fire cadence, and x1.25 damage from shell, he, rail, rod, krod, bomb and rocket (`LN` L7597, `pinEnemy` L7612, speed/fire at L10962-10965, boost at L5807).
- **Verdict: UPGRADE (make it visible).**
- **Why:** it is good, automatic and a real specialisation: infantry pin, artillery punish. But the player can never see it. Grep finds no draw code for `_pinT`, and the only counters (`G._ln.pinned`, `pinBoost`) are never created (see Dead weight), so even the after-action report cannot show it.
- **Change:** draw a small chained-boot or yellow ring on pinned enemies (reuse the `_mark` latch tint), add "Pinned 31 times, +25% on 480 shell hits" to the after-action report, and turn the counters on by creating `G._ln = {pinned:0,pinBoost:0,rams:0}` in `newGame`. No balance change.

### Rail-hub cellars
- **Today:** Infantry within 250 px of a Rail Hub dive underground during a barrage (a buster or rod in flight, or the lock-on window) and come out 4 s after the all-clear (`cellarSense` L7614, `cellarEnter` L7619, `cellarStep` L7624; hooked at L9963).
- **Verdict: KEEP.**
- **Why:** the One-Button answer to bunker-busters: automatic, needs a building the player already wants (the hub), and the toast explains it (L7617). Only Infantry shelter: Shock, Clone, Cyborg and Veteran never do.
- **Optional upgrade:** let every `bio`-family or hp<100 infantry key shelter (`inf`, `shock`, `clone`, `veteran`). Enemy answer: a hub is a building and can be hit; busters that aim at a hub kill the shelter. Skip if the `defense` seat says otherwise.

### Rail redeploy
- **Today:** idle ground units with two or more hubs in range dive into the tunnels and ride to the hub nearest the fighting (L10322-10326; also the cellar check).
- **Verdict: KEEP.** Automatic, and it makes hubs worth a building.

### Mammoth breach shell
- **Today:** Mammoth shells x3 against fields and domes (L11051-11052).
- **Verdict: KEEP.** Real, specialised, and the only way to answer an enemy dome without a laser. See the Mammoth entry about the dead `breachTarget`.

### Entrenchment
- **Today:** a ground unit that holds still digs in (`entr` 0 to 1, rate 0.11/s in the open, 0.26/s inside a building footprint, L10293-10297); at full dig-in it takes up to 40% less damage in the open, 50% in any building footprint, 60% in an economic block or Bunker (`_hurtCore` L5847, `fortBonusAt` L5174). The loading tip says "up to 60%" (L12654).
- **Verdict: KEEP, fix the text.**
- **Why:** it works as described. But the player is told "soak up to 60%" when a field line only gets 40%. State all three numbers.
- **Interaction to watch:** moving at all drains dig-in at 0.6/s (L10296), so the Hammer (below) and the idle-advance march pull dug-in units off their dirt.

### Auto-emplacements (MG Nest, Flak Nest, Field Gun)
- **Today:** a fully dug-in ground unit builds one free mini-fort next to itself (L10300-10301, defs L5187-5191). The output is multiplied by 0.5 damage and 0.5 fire rate, so they deal a quarter of their listed dps (L5185-5192).
- **Verdict: REWORK.**
- **Why:** two problems. (1) The spawn is gated by `G.buildings.length < 170` (L10300). That counts **every building the player owns and every emplacement**, so in a built-up game the feature silently stops, and the player never learns why. It is a hard stacking cap on something the tip tells them to rely on. (2) The comment calls the x0.5 x0.5 the "one authorized exception to the power-fantasy tenet" with no evidence recorded. The 2026-11-28 clarification allows a nerf only with proof of blatant overpower.
- **Change:** (1) replace the 170 gate with a separate emplacement count: stop adding when `G.buildings.filter(b=>b.emplace).length` passes 400, and cull the oldest, which is the real perf limit. (2) Raise `EMPLACE_DMG_MUL` 0.5 to 0.7 and keep the rate at 0.5 (effective 35% of listed, up from 25%) until a playtest shows a wall that cannot be beaten. Enemy answer: they are 70-85 hp with armour 3-5, so every splash weapon, Pelter and bomb pass kills a row of them, and the player has to keep the line alive to keep them.

### The Hammer (Drop Forecast dispatch)
- **Today:** 10 game-seconds before a drop the landing zone is shown (plus 6 s per Hydrophone). Idle heavy armour within 2,400 px, not garrisoned (`fort` 0), not in the rail network and with no target, rushes the zone at x1.6 speed (on top of the x1.3 idle-advance), and deals +25% damage for up to 45 s; the rush ends on contact (`DF` L7003, `dfDispatch` L7007, timer L9986, move L10278, damage L10331).
- **Verdict: UPGRADE.**
- **Why:** it is automatic and good: the army answers the announced drop with no input. Three real gaps:
  1. **The reach is fiction.** Max distance in 45 s is speed x 1.3 x 1.6 x 45: MBT about 1,030 px, Goliath 560, Mammoth 470, Colossus 655, Titan (not in the list) 1,120, Land Dreadnought and Fortress about 280. `HAM_R` is 2,400. Anything beyond its reach is dispatched, runs for 45 s and stops short, wasting its dig-in. Units with a fused amphibious speed do better (MBT 16 gives about 1,500).
  2. **It is invisible.** The toast reports only the zone and countdown (L7006). `forecastLZ.n` (the number of units sent) is stored and never read (grep `\.n\b` finds no consumer). No marker on the dispatched units, no line, no count.
  3. **It misses units.** The list lacks Titan, Veteran Guard and Shapeshifters; the other seats' heavy bodies stay home.
- **Change:** (a) `hamT = min(HAM_MAX*2, dist / (speed*1.3*1.6) + 6)` per unit, and skip units that could not arrive in 90 s; (b) toast "N heavy units marching to the drop zone"; draw a faint arrow or dust trail on `hamGo` units; (c) add `titan: 1` to `HAM_KEYS`. Enemy answer: the +25% damage lasts only while it marches, the units leave their posts (the player may want to keep some home), and the fleet picks a new zone each wave.

### Retreat when outgunned and Ranged Hold
- **Today:** a unit under 30% hp with fewer than 2 friendly ground units within 260 px and an enemy within 420 px falls back at 0.8x speed (L10262-10277, consts L5441-5445). Glass long-range units hold at 82% of range (L10240-10247).
- **Verdict: KEEP.** Both are automatic and make the army look alive. The retreat check scans all units in a radius only for already-hurt units (cheap).

### Registered Targets (idle artillery volley)
- **Today:** an idle SPG, MLRS, Hydra or Mammoth fires one timed volley at the forecast zone for 50% damage so it lands with the drop (`regFire` L5738, `REG_FRAC` L5485).
- **Verdict: KEEP.**
- **Why:** this is the best-looking idea in the ground list: the artillery answers the forecast with no click. It is a good fit with the Hammer. Its visibility is also thin: no marker, no "volley away" line. Add one floating "REGISTERED" mark on each unit that fires (a one-line `floatText`).

### Fusion amphibious tracks and Plasma re-arm
- **Today:** Fusion Age makes MBT, Goliath, SPG, MLRS, Hydra, Mammoth, Dreadnought and Fortress amphibious at a faster speed (L3925, L3933-3945). Plasma re-arms Infantry, MBT, Goliath, AA and SPG with plasma guns (L3930-3938).
- **Verdict: KEEP** (the `ages` seat owns the spine).
- **Why:** it makes tech visible on units already owned, and the plasma-only-for-guns rule is clean.

---

## Dead weight

1. **`G._ln` is never created.** `pinEnemy` (L7612), `dealDamage` (L5807) and the Rampart Breaker (L7652) all increment `G._ln.pinned / pinBoost / rams` behind `if (G._ln)`. A grep for `_ln =` and `_ln:` finds nothing. The Line's telemetry has never run. Create it in `newGame` or delete the three guards.
2. **`breachTarget()` (L7613) is never called.** The Mammoth breach is applied directly in the projectile loop (L11051-11052). Delete the function or use it there.
3. **`isMechanical()` (L5173)** is no longer used for the army cap (comment at L4421), but it is still live: the Automated Assembly Line's `mechFast` build-time bonus reads it (L5271). Not dead. Leave it, and fix the stale comment so nobody cuts it by mistake.
4. **`LN.CELL_OUT` and others** are fine; but `LN.RAM_CD` is read at L7652 only, so keep.
5. **Unit `grp` and `mp` on garrison-only paths**, the old "Mobile Launcher" cleanup note (L620, v3.25 "removed the dispersed launchers") describes a state that no longer exists; the TEL is back. The changelog is history, so leave it, but any player-facing text must not.
6. **Mobilization Hub** (merge, above).

## Broken or invisible

1. **The armour cliff (L5841-5842).** The line `fragile ? HIT_BUFF * (rawArmor < 4 ? 2.7 : 1.9)` means a unit with armour 3 takes 3.51x damage and a unit with armour 4 takes 2.47x. That is a 42% jump over one armour point. The units on the wrong side are the cheap, massed ones the President loves: Infantry (2), Clone (2), SPG (2), Tempest (2), Hailstorm (3), Hydra (3), Aegis-AA (3). Replace the step with a ramp: `mult = max(1.9, 2.7 - 0.2 * rawArmor)`. Armour 4 and up is unchanged; armour 2 takes 2.3 instead of 2.7 (15% less damage), armour 3 takes 2.1 (22% less). This is not a power buff, it removes a cliff, and it also applies to enemies with armour under 4, so the fleet's own light units get a little tougher too. Hand to the `systems` seat as the owner of the damage model.
2. **Garrison off by default** (see the garrison economy entry): description says free standing defenders, code gives none until a Stockpile exists.
3. **Garrison shared-count cap** (L8237-8238): ten Barracks yield three men.
4. **The Hammer** reports nothing about what it did, and `forecastLZ.n` is stored and never shown.
5. **Pin** has no visual and its counters are dead.
6. **TEL walks to the front** (L10251) because nothing excludes launchers.
7. **The entrenchment tip says "up to 60%"** (L12654); only Bunkers and economic blocks give 60, an open field gives 40.
8. **The 170-building gate on emplacements** (L10300) switches the feature off in a big base with no message.
9. **Player-facing text drifts from the style rule.** Examples: MBT "Main battle tank battery. Arcing cannon." (no numbers), Shock "Fast and tough.", Clone "Endless expendable clones.", several lines end with "(Superweapon)". Rewrite each as: what it is, reach, the numbers, one special rule.
10. **Barracks text and the GARRISON tip** promise free defenders the code withholds (see 2).

## Missed chains

1. **Strategic resources:** Steel is the only one that touches ground (Railgun gate, -18% ground costs, `srMult` L4436). Uranium and Rare Earth do nothing for ground. Idea: Uranium Enrichment makes the Mammoth and Goliath shells x1.25 vs. armour (an "AP slug"), a bonus not a requirement, matching the President's "grant bonuses rather than act as requirements".
2. **Garrison and Fear / Alarm Panel:** the fleet reads army and emplacement value (L7511 and the Fear score at L5220 counts buildings that have a weapon or garrison). Garrison units are free, so they are not in the army value; a big garrison does not make the fleet respect you. Count `garrWeight` in the ARMY bar.
3. **Hammer and the Registered Targets:** both read the forecast zone but share no code. One toast, one marker, and one shared "answered the drop" counter would also feed the existing snowball logic (`answered` at L7020, based on survivors only).
4. **Rail hubs and cellars** are Infantry-only; the whole ground family could use them.
5. **Curtain Walls and artillery:** walls halt enemies at a known x, and a halted enemy is a perfect shell target. Add +25% to the pin's list for any enemy halted at a wall (`_blkT` already stored, L7610). Specialisation, with the Rampart Breaker as the answer.
6. **Garrison Aura Works and the Hammer:** Works put extra Hydra and Mammoth in range of a Factory. The Hammer sends only units without `fort`, so garrisoned heavies (the Works' own Mammoths) never march. Allow garrison units to join when the zone is within 900 px (the leash value at L5418).
7. **Superhuman and Shapeshifter upkeep** lives in the stability rules; no ground-family upkeep (the capitals pay IC, ordinary units pay nothing). That is intended and consistent.

---

## The Keeper's top 5

1. **Turn garrison on by default and remove the shared-count cap.** Base garrison budget 12 plus 20 per Stockpile and 12 per Fortress HQ; count only a building's own garrisoners (`garrHome === b`) at L8237. Today the Barracks and the "GARRISON IS FREE" tip promise what the code withholds, and ten Barracks make three men.
2. **Smooth the armour cliff.** Replace `rawArmor < 4 ? 2.7 : 1.9` with `max(1.9, 2.7 - 0.2*armor)` (L5842). It stops the game punishing exactly the cheap, massed units the President loves, and it is a fix to the damage model, not a buff to any one unit.
3. **Make the Hammer honest and visible.** Per-unit march time from real speed, show "N heavy units marching" and a trail, add Titan to the list, let garrisoned heavies within 900 px join. It is the best automatic defence idea on the ground, and nobody can see it work.
4. **Rework the Tempest and fix the TEL.** The Tempest becomes the heavy long ripple (8 rockets, 900 range) so it is no longer a worse Hydra; the TEL stays where it was placed instead of marching to the front with a 4-damage gun.
5. **Fix the emplacement gate and light up the Line.** Replace the hidden 170-building gate with a separate emplacement count (400, cull oldest), raise the damage multiplier to 0.7, create `G._ln` so the pin, wall and breach counters run, and draw the pin on enemies.
