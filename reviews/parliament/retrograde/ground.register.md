# Seat 8: GROUND. The Clerk's register

The ground domain is every ground unit, the garrisons, and the Line (pin, cellars, walls, entrenchment, the Hammer, artillery). The Keeper audited 46 items: 24 ground units, 11 garrison entries and 11 Line entries. The Keeper proposes 14 changes. The Adversary disputes 13 of them in whole or in part, proves several code and stat claims false, and asks for changes to five KEEPs. The three changes that matter most, and that both papers accept, are: count only each garrison building's own men (the shared 220 px count is a real bug); split the Hammer's march timer from its damage timer and show the march on screen; and replace the hidden 170-building emplacement gate with a separate, larger count. The armour ramp is on HOLD until a headless A/B run, and the claim that the garrison budget is zero is false.

---

## Top items (the Keeper's and the Adversary's top 5)

- [ ] **Garrison economy: REWORK** (touches held: Arm the Population, Corporate Charter)
  Each garrison building would fill its own slots, and Stockpiles would refill lost garrisons faster instead of unlocking them.
  - Change (Keeper): give each garrison building local slots with no global gate. Base budget becomes 12, plus 20 per Stockpile and 12 per Fortress HQ (`garrisonCap()` is at L4438, not L4437). Enemy answer: garrisons still die to splash and still pay upkeep of 0.12 IC/s per weight (L4437, L8110).
  - FALSE CLAIM (Adversary): the budget is not zero in a normal game. `seedInheritedNation` (L4188, called at L4265) seeds 2 Stockpiles per city, plus 1 in a megacity, across 7 cities (L4248). That is at least 280 weight from the first second. The HUD reads 0/0 only after the player loses every Stockpile, so the Barracks text and the GARRISON IS FREE tip are not false.
  - CONTESTED (Adversary): the proposed base of 12 is lower than the 280 a new game starts with, so it is a regression. The ROADMAP spec (L454-463) says to retire the weight ceiling and the `garrSpd` auras and to put upkeep on the Factories instead. Do not build a bonus on a ceiling the spec retires. Leave the budget to that spec.

- [ ] **Armour cliff in the damage model (`_hurtCore`): REWORK** (Keeper's top-5 item 2)
  Light units with armour 2 or 3 would take less damage, and enemy light units with armour 0 to 3 would take a little more.
  - Change (Keeper): replace `rawArmor < 4 ? 2.7 : 1.9` with `max(1.9, 2.7 - 0.2 * armour)`. Armour 2 takes 2.3x instead of 2.7x, armour 3 takes 2.1x instead of 2.7x, armour 4 and up are unchanged.
  - CONTESTED (Adversary: HOLD, do not list as a ground fix): the cliff is real, but it sits at L5845-5846, not L5841-5842. Damage taken drops 30-33% from armour 3 to 4. The ramp applies to every target, so enemy drones, interceptors and gunships get 7-22% tougher against the player's guns. ROADMAP records the designer's ruling to leave `hurt()` durability as it is. Bodies of about 10 hp still die to any hit. Needs an A/B headless run on identical seeds (kills per minute, losses at wave 10) and the systems seat.
  - FALSE CLAIM: the Keeper's "42%" is the raw multiplier ratio. After armour is subtracted, the jump is 44-49%. The Keeper also says armour can be raised "through the smoothing". The smoothing does not change armour, which stays at 2.

- [ ] **Hammer (Drop Forecast dispatch): UPGRADE**
  Idle heavy units would show their march to the drop zone, and the count would appear in a toast.
  - Change (Keeper): (a) per-unit march time, `hamT = min(HAM_MAX*2, dist / (speed*1.3*1.6) + 6)`, skipping units that cannot arrive in 90 s. (b) Toast "N heavy units marching" and a trail on marching units (`forecastLZ.n` is stored at L7006 and never read). (c) Add `titan: 1` to `HAM_KEYS` (L7003). Enemy answer: the units leave their posts, and the fleet picks a new zone each wave.
  - FALSE CLAIM (Adversary): the +25% damage does not stop at contact. Damage is keyed to `u.hamT > 0` (L10331), not to `hamGo`. Contact clears `hamGo` (L9986), but `hamT` keeps counting, so the buff runs the full 45 game-seconds after contact.
  - CONTESTED (Adversary): (a) doubling `hamT` doubles the damage window to 90 s. Split the timers: a march timer for the rush, and a damage window of 45 s plus a 10 s tail after contact. (c) Hold Titan until a real enemy answer is named, for example that a marching Titan has no dig-in (L10296 drains `entr`) and the drop is announced 10 s ahead (`DF.LEAD`). Garrisoned heavies joining from 900 px is rejected, because it pulls units off the Line. Both papers agree on (b).

- [ ] **MLRS Tempest: REWORK**
  The Tempest would fire eight rockets per salvo at range 900 instead of four at 720, so it becomes a long, heavy ripple.
  - Change (Keeper): `burstN` 4 to 8, `rate` 3 s to 4.5 s, `range` 720 to 900, damage 9 unchanged. That is 72 per salvo and dps 16. Hp 50 and armour 2 stay. Keep the `ALLY_UPGRADE arty -> mlrs` rung (L9171) and `REG_KEYS` (L5485). Enemy answer: the Keeper names the enemy's pelters, which is a target, not an answer.
  - FALSE CLAIM (Adversary): the Tempest is cheaper than the Hydra (190 IC and 12 MP against 210 and 14) and needs no research. `rocketry` is pre-unlocked in `newGame` (L4210). It loses only on hp, armour, range and dps, not in "every column".
  - CONTESTED (Adversary): the new numbers give +33% dps and +25% range at lower cost, so the Tempest becomes the better Hydra. That is power creep with no enemy answer. Keep the Tempest as it is and fix its text. Allied artillery contingents would also change (`resolveAllyKey`, L9179).

- [ ] **Anvil TEL (mobile launcher): REWORK**
  A transporter launcher would stay where it was placed instead of marching to the front with its gun.
  - Change (Keeper): add `!d.launcher` to the idle-advance condition, and skip the Hammer for launchers. The advance gate is at L10249, not L10251. Strike numbers belong to the strikes seat. Enemy answer: none needed.
  - FALSE CLAIM (minor, Adversary): the idle-advance gate is at L10249.
  - CONTESTED (Adversary): freezing the TEL makes it a worse Silo and deletes "mobile". Instead, idle TELs should fall back from the nearest threat, reusing the retreat branch (`RETREAT_SPEED_FRAC`, L10262-10277). Spacing from other launchers is an option.

- [ ] **Auto-emplacements (MG Nest, Flak Nest, Field Gun): REWORK**
  Dug-in units would keep building their mini-forts in a big base, instead of the feature stopping at 170 buildings.
  - Change (Keeper): replace `G.buildings.length < 170` (L10300) with a separate emplacement count. Stop at 400 and cull the oldest. Raise `EMPLACE_DMG_MUL` from 0.5 to 0.7, and keep the rate at 0.5. Enemy answer: the emplacements have 70-85 hp and armour 3-5, so splash kills them.
  - CONTESTED (Adversary): agrees that the 170 gate is a silent cap, because emplacements are pushed into `G.buildings` (L5196-5200). Lift the gate, but keep damage at 0.5 x 0.5. Revisit the multiplier only after a headless playtest shows the wall losing. The 400 figure is a guess, not a measured limit. Emplacements also count as fortification (`fortBonusAt`, L5174-5181), so uncapped emplacements raise dig-in and cover for nearby units. The x0.5 nerf is not "no evidence": ROADMAP records it as a designer decision ("RESOLVED (emplacement question)"), and the comment at L5183-5187 states the reason.

- [ ] **Infantry pin (`pinEnemy`): UPGRADE**
  Enemies hit by infantry rounds would show a visible pin marker, and the after-action report would count the pins.
  - Change (Keeper): draw a pin marker on pinned enemies, add "Pinned 31 times, +25% on 480 shell hits" to the after-action report, and create `G._ln` in `newGame`. No balance change.
  - FALSE CLAIM (Adversary): the pin is already drawn. An amber pin bar and arrow sit under each pinned ground enemy (L11525). Only the counters are missing, because `G._ln` is never created.
  - CONTESTED (Adversary): do not spend a build task on drawing the pin. Create `G._ln` and read it in the after-action report.

- [ ] **Shock Troopers: REWORK**
  Shock Troopers would cost 80 IC instead of 60.
  - Change (Keeper): IC 60 to 80. Dig-in stays theirs, because they have no pin and no cellar. The Keeper's real fix is the Infantry buff.
  - CONTESTED (Adversary: keep Shock at 60 IC): a 33% cost rise is a nerf, and the proof offered (Shock beats Infantry on cost, hp, speed and MP) shows Infantry is weak, not that Shock is blatantly overpowered. "Dig-in is theirs" is false, because every ground unit digs in (L10293-10301). Fix Infantry instead.

---

## The rest of the ground units

- [ ] **Infantry: UPGRADE**
  Infantry would cost 20 MP instead of 28, and the squad would be a little tougher where it stands.
  - Change (Keeper): MP cost 28 to 20. Armour 2 to 4 through the smoothing in the cliff entry, not a stat bump.
  - FALSE CLAIM (Adversary): Infantry is not "the most expensive MP unit on the field". It costs 28 MP, below the Mammoth and Titan at 30 and far below the capitals at 45-70. Real MP spend is `d.mp x 1.7` (`queueUnit`, L5266), about 48 per squad.
  - CONTESTED (Adversary): the smoothing does not raise armour. Alternatives are more body hp (splash is the enemy's answer), or a squad of 4 bodies instead of 3 (L4585). The comment at L4577 says 3 was chosen for performance, so check that first. The MP cut touches the army cap (touches held: army cap and training).

- [ ] **Titan: UPGRADE**
  The Titan would march to the drop zone when the Hammer dispatches heavies.
  - Change (Keeper): add `titan: 1` to `HAM_KEYS` (L7003). Enemy answer: none needed, because the Titan walks toward the announced zone.
  - CONTESTED (Adversary): the brief requires every buff to name the enemy's answer, and this one does not. Name one (for example, no dig-in, and the 10 s drop lead). Otherwise drop the Titan from this change.

- [ ] **Railgun Lance: KEEP** (Adversary prosecuted)
  The Lance would be buildable without a Steel deposit, and Steel would add a bonus instead of a gate.
  - Keeper: KEEP. It is the only ground gun that touches orbit, and Steel is a hard gate the player feels.
  - CONTESTED (Adversary: REWORK): the Steel gate (`srReq: 'steel'`, L3803) is the hard requirement the President has called the wrong design. Let the Lance be built without the deposit, and give +15% damage while a Steel Extractor stands. Keep Steel's -18% ground cost (`srMult`, L4440, not L4436).

- [ ] **Hailstorm and Aegis-AA: KEEP** (Adversary prosecuted)
  Static anti-air guns would weigh half an army slot each instead of one.
  - Keeper: KEEP. Notes that both cost army weight, with no change.
  - CONTESTED (Adversary: REWORK): give the static ground defs `wt: 0.5`. Both weigh 1 today (hp 65 and 55, under the 180 threshold in `deriveWeight`). This is a cost cut for a cheap unit, not a nerf. (touches held: army cap and training)
  - FALSE CLAIM: the Keeper says six ground units are static. There are four: `aa`, `sam`, `railgun` and `psibeam` (L3799, L3802, L3803, L3909).

- [ ] **Clone Battalion and the rail-hub cellars: KEEP, optional upgrade** (Adversary prosecuted the upgrade)
  Infantry would shelter in rail-hub cellars during barrages. The Keeper's optional change lets more infantry keys shelter.
  - Keeper: KEEP. Optional: let every bio or hp under 100 infantry key shelter (`inf`, `shock`, `clone`, `veteran`).
  - CONTESTED (Adversary): limit the shelter set to `inf` and `shock`. Clone Battalions (28 IC) hiding from the enemy's busters is power creep. Do not add Veteran (hp 140), which does not need shelter. The key check is at L7620 (`cellarEnter`, L7619).

- [ ] **Rail redeploy: KEEP** (Adversary: description partly false)
  Idle ground units near a rail hub would ride the tunnels to the hub nearest the fighting.
  - Keeper: KEEP. Automatic, and it makes hubs worth a building.
  - FALSE CLAIM (partly, Adversary): the unit must be within 150 px of a hub. Two hubs must exist anywhere. The front hub must be within 700 px of an enemy and more than 500 px from the unit (L10323-10325). That is much narrower than "two or more hubs in range".

- [ ] **Mammoth breach shell: KEEP** (Adversary prosecuted the Keeper's dead-code note)
  Mammoth shells would deal triple damage to anchored breachers, bosses, Walls and domes.
  - Keeper: KEEP. Notes that `breachTarget()` is dead code.
  - FALSE CLAIM (Adversary): `breachTarget()` is called at L11279 on every direct hit (`p.br && t.kind && breachTarget(t)`). Do not delete it. Remove the dead-code item for it.

- [ ] **Goliath: KEEP** (Adversary prosecuted the comparison)
  Nothing changes for the player.
  - Keeper: KEEP. The research-only path and the Mammoth comparison are the reasons.
  - FALSE CLAIM (Adversary): `metals` is pre-unlocked in `newGame` (L4210), so the Goliath needs no research. The Mammoth costs 340 IC and the Goliath 230, so "about the same IC" is wrong. Per IC they are equal, at about 1.0 hp per IC each.

- [ ] **Veteran Guard: KEEP** (Adversary prosecuted: no job named)
  Nothing changes for the player yet.
  - Keeper: KEEP. The research-free elite that costs 22 MP.
  - CONTESTED (Adversary): name one job. The Hammer sends idle heavy armour only, so line infantry like the Veteran are never sent. The cellars exclude it. Its real cost is about 37 MP against the Cyborg's about 14 MP, plus a 190 IC Veterans' Hall.

- [ ] **Land Dreadnought, War Colossus and Mobile Command Fortress: KEEP** (Adversary prosecuted lightly)
  Nothing changes for the player.
  - Keeper: KEEP, with no cap or IC check given.
  - CONTESTED (Adversary): the upkeep of 13, 16 and 12 IC/s is the only brake. With `armyCap` x6 and weights of 4 to 6 they fit, but the Keeper should state the number behind "a rich player scales up".

---

## Garrisons and the Line

- [ ] **Shared garrison count (L8238): REWORK (bug)** (touches held: Arm the Population, Corporate Charter)
  Each garrison building would get its own men, so ten Barracks would field thirty men instead of three.
  - Change (Keeper): count only garrisoners whose `garrHome === b`. The global budget and upkeep already bound the total. Enemy answer: none needed.
  - Adversary: agrees, and the reach is wider. The Barracks, Bunker, Ammunition Depot, War Academy and Fortress HQ all share one pool per key within 220 px. The mobile garrison (L8276) and the Works (120 px, L8258) use the same pattern.

- [ ] **Garrison Stockpile: REWORK** (touches held: Arm the Population, Corporate Charter)
  Stockpiles would refill lost garrisons faster, but would no longer be needed to unlock them.
  - Change (Keeper): a +20 weight bonus, not a gate. The 140 IC cost stays.
  - CONTESTED (Adversary): the ceiling itself should go. ROADMAP L454-463 says to retire the `garrisonCap` weight ceiling and to put upkeep on the Factories. A bonus on top of a retired ceiling makes no sense.

- [ ] **Mobilization Hub: MERGE into Garrison Factory** (Keeper)
  The Mobilization Hub would be removed, and the Garrison Factory's fill aura would reach 340 px.
  - Keeper's change: give the Factory a 340 px radius, cut the Hub, and keep the `mobhub` key as an alias for old saves.
  - CONTESTED (Adversary: CUT, do not merge): the `garrSpd` aura is a stat the designer already called meaningless. +80% on a 22 s fill saves about 10 s (ROADMAP v3.85 WORKS-AS-AURA). Cut the Hub, and cut the `garrSpd` effect on the Factory too, unless the ROADMAP spec is built. `mobhub` has one reference (L4043). The game has no save system (ROADMAP: session only), so drop the alias.

- [ ] **Factory garrison: UPGRADE**
  Garrisoned tanks at a Factory would weigh the same as the tanks at a Garrison Factory.
  - Change (Keeper): set garrison weights per unit key (tank 2, infantry 1, AA 1), or default every garrisoned tank to weight 2.
  - FALSE CLAIM (Adversary): the code reads one `g.weight` for the whole building (`gw = g.weight || 1`, L8234 and L4560). There are no per-key weights. The change is code work, not one number. The Factory tank has no weight (L4008, so 1). The Garrison Factory tank has weight 3 (L4042).

- [ ] **Garrison Factory: KEEP** (Adversary prosecuted the fill aura)
  The Garrison Factory would keep its tanks, but its fill-speed aura would be removed.
  - Keeper: KEEP. The fill-speed aura (`garrSpd`, L8232) is the only way to fill a big sprawl fast.
  - CONTESTED (Adversary): remove the +80% fill aura unless the ROADMAP spec is built. Over a 22 s fill it saves about 10 s.

- [ ] **Garrison Aura Works (Missile Works, Heavy Foundry, Armor Plate Mill): KEEP**
  Nothing changes for the player. Adversary found a missing Works (see Missed items).
  - Keeper: KEEP. Stacking is intentional, and the line is automatic.

- [ ] **Veterans' Hall and War Academy: KEEP**
  Nothing changes for the player.
  - Keeper: KEEP. The Academy's +15% damage aura stacks, and the Hall unlocks the Veteran Guard.

- [ ] **Entrenchment: KEEP, fix the text** (no Adversary dispute; the text fix is in Housekeeping)
  Dug-in units would take the damage reduction their position actually gives.
  - Keeper: KEEP. The tip "up to 60%" (L12654) needs the three numbers. Adversary agrees it is a text gap, not a bug.

- [ ] **Registered Targets (idle artillery volley): KEEP, add a marker** (no Adversary dispute)
  Each unit that fires a registered volley would show a floating "REGISTERED" mark.
  - Keeper: KEEP. Add one `floatText` per firing unit. Adversary agrees, and notes `regVolleys` (L5752) is never read.

---

## Housekeeping

- [ ] **Dead code and stale comments (approve all, one tick)**
  - `G._ln` is never created, so its guards at L5807, L7612 and L7652 never run. Delete the three guards, or create `G._ln` in `newGame` if the pin entry above is approved.
  - `G.regVolleys` is incremented at L5752 and never read. Delete it.
  - The comment at L4421 says `isMechanical` is no longer used for the army cap. It is still live (L5271, the Automated Assembly Line bonus). Fix the comment and keep the function.
  - Do NOT delete `breachTarget()`. It is live at L11279 (see Mammoth breach).

- [ ] **False or stale player text (approve all, one tick)**
  - MBT "Main battle tank battery. Arcing cannon." has no numbers. Rewrite it to reach, damage and cadence.
  - Shock "Fast and tough." and Clone "Endless expendable clones." Rewrite both to the style rule.
  - Ground unit lines that end in "(Superweapon)". Rewrite to the style rule.
  - Entrenchment tip (L12654) "up to 60%". State 40% in the open, 50% in a building footprint, and 60% in an economic block or Bunker.

---

## Missed items (found by the Adversary, never audited by the Keeper)

- [ ] City militia (`cityRecruit`, L4364-4378) makes free infantry every 28 s (18 s in a megacity) from the same garrison budget. (touches held: Arm the Population)
- [ ] Five garrison buildings were left out of the audit: Cloning Facility, Gene Facility, Ammunition Depot, Battle-Droid Foundry and War Academy. All share the 220 px pool.
- [ ] Avionics Works gives a `sam` garrison aura to Airbases. It was dropped from the Garrison Aura Works entry.
- [ ] Battlegroup followers move at `max(30, speed) x 1.4` (`battlegroupFollowMove`, L4875-4880) and skip the rail hop (L10323). The systems seat should check whether the Hammer reads followers.
- [ ] Allied hire uses `resolveAllyKey` (L9179). Any ground def change also changes what allies deliver.
- [ ] Ground unit weight (`deriveWeight`, L4423-4431) has not been examined. Shock weighs 1, Goliath 1.5 and Mammoth 2. (touches held: army cap and training)
- [ ] Each Infantry order lowers MP, which lowers the army cap until MP regrows (`armyCap()` reads `G.mp`, L4433). (touches held: army cap and training)
- [ ] The Nerve (held) would act on retreat and morale. The Keeper's verdicts do not discuss "Retreat when outgunned" (L10262-10277). (touches held: the Nerve)
- [ ] Arm the Population and the Corporate Charter (both held) touch city militia and garrisons. Name them as hooks on the garrison budget before any garrison change ships. (touches held: Arm the Population, Corporate Charter)
- [ ] Deadman Charge, Overload and Scorch (v4.18, in flight) act on idle ground units. No verdict says how the Hammer, the retreat or the Line meets them.
