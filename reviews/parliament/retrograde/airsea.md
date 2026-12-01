# Seat 9: `airsea` — the Keeper's paper

*Scope: every air unit, air command (hangars, rotor command, fuel, ammo, RTB), every naval unit, carriers, the sky and grand-arsenal capital ships, and the seabed buildings. All line numbers are `title.html` on this branch (v4.16.0). I read each one.*

## Opening

I keep the roads that do not run on the ground. Air, sea and sea floor are where the One-Dimensional Line gets its depth, and this domain should be where the President's "crazy sci-fi of your own choosing" meets the sky. It is in a strange state. The units are many and mostly well made: the fighter flight, the rotor arm, the carriers and the five sky capitals all work and look good. But the domain has no research of its own. Naval Power, Avionics, Kinetics and Metals are flags switched on at game start (L4210) with no tree node behind them. Four multipliers that were meant to reward air and sea (`airspd`, `navalrng`, `costAir`, `costNaval`) are read by the code and set by nothing. The navy is also pinned to whatever water it spawns in. I want to keep the spectacle and the scale, delete the ghosts, and give air and sea a real reason to be researched.

---

## The audit

### A. Fixed-wing aircraft

**6th-Gen Fighter "Falcon"** (`fighter`, L3827; squad shape L4591). One crewed jet plus two wingman bodies fly as one unit; 270 IC, 14 rockets, 38 s of fuel, multirole (ground and all air), hunts the whole map (`huntJet`, L9870).
- **Verdict: KEEP.**
- **Why:** it is the core of the air game and one click builds a whole flight. It spends one hangar slot for three bodies (`airUsed`, L4450). It is the unit the Airbase garrison hands out free (L4012).
- **Note:** the Falcon never gets an era re-arm. `UPGRADES` (L3927-3967) has no `fighter` entry, so Fusion, Plasma and Particle change nothing in the sky's main unit. The comment at L3969 says this is deliberate ("missiles keep their missiles"), but the player sees a 6th-gen jet forever. See "Missed chains".

**Strike Jet "Warthog"** (`strikejet`, L3828). Ground-attack jet, 170 IC, 8 rockets and a rotary gun that never runs dry (`weapon2: rotary`, `heavyGun`).
- **Verdict: KEEP.**
- **Why:** a clean CAS role with its own filter (`airFilter`, L5132: ground and low air only). It has a Microrockets re-arm (L3946), so it is the one jet where research visibly changes the machine.

**Laser Interceptor "Warden"** (`pdjet`, L3829). 190 IC, 38 HP, 340 speed, 640-range beam, no magazine, shoots down nearby missiles; needs Directed Energy.
- **Verdict: REWORK.**
- **Why:** the description says "the quickest climber in the fleet". No code treats climb rate differently. Its speed is 340, the same as the Falcon. The claim is invisible. It is also the most fragile unit in the game (38 HP, armor 0) and is only worth building in the three Expeditionary Air Wing rosters (L9126-9139) and by hand.
- **Change:** give it a real identity or cut the claim. Concretely: add a `climb: 1.8` multiplier to the vertical ease in the air AI (L10150, `u.vy += (dy - u.y) * 2.8 * dt`) so it reaches exosphere-adjacent targets first. Its job is to be first to the high bomber. Enemy answer: it stays 38 HP, so the enemy's flak (Flak Belt, `registerInvestment('flakbelt')`, L7680) deletes it.

**Lancer Heavy Bomber** (`bomber`, L3837). 280 IC, 6 bombs, 45 s fuel, carpet-bombs, needs an Aero Works.
- **Verdict: KEEP.**
- **Why:** the only air unit that is a pure ground-pounder with weight. Aero Works gates it, which gives the line-building a job. Microrockets re-arm exists (L3947).

**Laser Plane "Solaris"** (`laserplane`, L3839). 240 IC, 720-range belly laser, fuel only, ground and air; research (Directed Energy) or Aero Works unlocks it.
- **Verdict: KEEP.**
- **Why:** it shows the `prodUnlock` mechanism working (L4054) and is a clear early energy unit.

### B. Rotor arm (Rotor Command)

**Attack Heli "Kite"** (`heli`, L3842). 120 IC, hovers over its target, 10 rockets, tropo ceiling .78 so it cannot hit high enemies; draws rotor slots, not hangar slots.
- **Verdict: KEEP.**
- **Why:** the hover-CAS AI (L10084-10100) is distinct from jets. The ceiling keeps it out of the high-air meta. Microrockets re-arm exists (L3948).

**Scout Heli "Kestrel"** (`heliscout`, L3844). 110 IC, air-only, 14 missiles, low-altitude picket.
- **Verdict: KEEP.**
- **Why:** it is the only rotor anti-air and gives the arm a reason to exist against low enemy aircraft.

**Heavy Gunship "Mastodon"** (`heligunship`, L3846). 340 IC, 380 HP, three rotor slots (`rotorW: 3`), 3 IC/s upkeep.
- **Verdict: KEEP.**
- **Why:** a real investment with a real cost (slots plus upkeep), no cap. Good example of the tenet.

**Command Helicopter "Overwatch"** (`helicmd`, L3852). 170 IC, mobile aura: +20% fire rate, +12% range in 320 px; the aura follows the front by itself.
- **Verdict: KEEP.**
- **Why:** it is "intended stacking, limited only by money" (CLAUDE.md). It also obeys the One-Button Law: zero steering. The aura only counts while it is not docked (`auraU` filter, L8110). The enemy answer is already in the game: Aura Bombing (`registerInvestment('aurabomb')`, L7690) sends penetrators at aura clusters.

**Transport Helicopter "Chinook"** (`helilift`, L3861). 160 IC, automatically ferries idle rear ground units to 260 px short of the front (FERRY_* constants, L5458-5464).
- **Verdict: KEEP.**
- **Why:** it is the cleanest One-Button unit in the domain. It solves "ground units far from the fight" with no steering. It also crosses water the Rail Hub cannot.
- **Small defect:** `FERRY_MAX_CARGO_HP = 500` is compared to `cd2.hp` (L10045) of the base def, so a plasma Goliath (300 HP after re-arm, L3935) is ferried and a base Mammoth (340) too. Nothing broken, but the "no superweapons" intent works only by accident of HP. Make it a `d.noFerry` flag.

### C. Drones and exotic air (cross-seat; I only audit the air-command rules)

**Combat Drone Squadron / Hornet** (`cdrone`, L3863, Fusion re-arm L3928). Swarm that grows to 48 bodies; exempt from hangar slots (`airUsed` excludes `d.drone`).
- **Verdict: KEEP (automation seat owns the unit).**
- **Why:** hangar exemption is the stated doctrine ("swarming is their whole doctrine", L4445).
- **Chain I need:** drones skip hangars but they still fly out to refuel? Check: `cdrone` has `ammo: 10` but no `fuel`, so they RTB only for ammo to the nearest airbase (`currentBase`, L5147). That means drones need an airbase to rearm but not to exist. It is a fine rule, but it is invisible to the player.

**Kamikaze Drones** (`kdrone`, L3864). 60 IC, groups of 4, dive into the first target for 4× damage (L10159).
- **Verdict: KEEP (automation seat).**

**Nanofortress Airship** (`airship`, L3867). 700 IC, 3,000 HP, five AA turrets, shield 700.
- **Verdict: UPGRADE (a fix).**
- **Why:** it has `domain: 'air'` and no `capital` flag, so `airUsed` (L4450) counts it as one hangar slot and it must be built at an Airbase. The description never says so. The Sky Dock ships say "No hangar slot" in plain words. A 3,000 HP flying fortress eating a slot a Falcon could use is odd, and nobody can see why a 700 IC hull is refused ("AIR COMMAND AT CAPACITY", L5259).
- **Change:** set `capital: true` is wrong (it would change army weight and CIWS); instead add `noHangar: true` and read it in `airUsed` and the queue check. Weight stays `wt: 7`. No power change: it just stops competing with fighters.

**Superhuman Cadre** (`superhuman`, L3905; bio seat). 70 IC, flying demigod.
- **Verdict: KEEP (bio seat decides).**
- **Why (air-command angle only):** same trap as the Airship. It is `domain: 'air'`, so each cadre eats a hangar slot (`airUsed`, L4450) and needs an Airbase. The description never says so. Give it `noHangar: true` as well.

### D. Sky warships (Sky Dock capitals; the air side of "capital ships")

All five: `domain: 'air'`, `capital: true`, `facKey: 'skydock'`, shield, independent turrets, standing IC/s upkeep, no hangar slot, counted by the weighted army cap (`deriveWeight`, L4423: capital weight 4-6).

**Sky Patrol Ship** (`skypatrol`, L3869; 300 IC, 800 HP, upkeep 2). **Verdict: KEEP.** Cheap picket; Plasma re-arm (L3957) and mini-shield.
**Sky Destroyer** (`skydestroyer`, L3870; 460 IC, 1,400 HP, upkeep 4). **Verdict: KEEP.** AA escort, same ladder (L3958).
**Sky Missile Cruiser** (`skycruiser`, L3871; 640 IC, 1,900 HP, upkeep 6, reaches orbit). **Verdict: KEEP.** Only the mini-shield rung (L3966), no weapon rung. See "Missed chains".
**Sky Railgun Ship** (`skyrailgun`, L3872; 820 IC, 2,600 HP, upkeep 8, pierces point defence). **Verdict: KEEP.** It already has the Particle rung (L3961). It is the unit that reaches orbit with a slug point defence cannot stop, so it is also the unit the enemy's Cataphract is for (L7684).
**Nanoforge Carrier** (`nanoforge`, L3873; 1,050 IC, 2,400 HP, upkeep 12, 8 jets + 4 helis, self-repair). **Verdict: KEEP.** The best "one button, a whole air wing" unit in the game. The deck seeds instantly (L9957) and relaunches one craft per 3.5 s (`CARRIER_RELAUNCH`, L5408).

**Whole class verdict on the deck wing:** deck craft are `garr = true` (`carrierLaunch`, L4909), so they cost no IC, no manpower, no hangar slot, no army weight, no upkeep (`upkeep` loop skips `u.garr`, L8110; `combatWeight` skips `u.garr`, L5204), and refill free forever. That is a lot of free force. I do not call it blatantly overpowered (no proof it breaks a run), so I do not nerf it. The cost is the hull, 5-12 IC/s upkeep, and the enemy's Cataphract. I flag it for the Adversary and for the next report.

### E. Naval units

**Ballistic Submarine "Deep"** (`sub`, L3813). 560 IC, `submerged`: takes 0.4× damage (L5841), magazine of 6, tiny 6-damage gun, launches strikes from its own position.
- **Verdict: UPGRADE.**
- **Why:** it is strong as a launcher (strikes seat) and nearly useless as a ship. Its gun does 6 damage at range 240. The Sea Floor system says "ships and subs can hit Hunters" (`tlander`, L7738), but the depth gate only checks `sd.domain === 'naval'` (L5006), so a sub could in theory be the Hunter answer, and with 6 damage against armor 8 it is not.
- **Change:** give the sub a real torpedo: `weapon2: 'torpedo'` doing 90 damage at 320 range, `groundAtk` (hits ships, Hunters, anything on or below the waterline), rate 3.0. Cost 560 → 560 (no change). This makes the sub the intended answer to Trench Landers and Hunters, so the seabed economy has a proper defender. Enemy answer: the Cataphract frigate pack (L7684) targets ships first and hits subs at 0.4× damage taken; Hunters bite 40 per 1.2 s.

**Destroyer "Squall"** (`destroyer`, L3814). 200 IC, tracer + SAM turret, guard unit of the Shipyard. **Verdict: KEEP.** The base hull. Plasma re-arm and mini-shield (L3956) make it track the tree.

**Missile Cruiser** (`cruiser`, L3820). 290 IC, AEGIS interceptor secondary reaching orbit, weak primary. **Verdict: KEEP.** A clear role (fleet AA screen). It has only a mini-shield rung (L3963).
- **Defect:** the description ends "(req Naval Power)" but `navalpwr` is unlocked at start (L4210) and no research node exists. The tag is dead text.

**Arsenal Ship "Leviathan"** (`battleship`, L3824). 420 IC, range 1,400 VLS saturation, weak flak. **Verdict: KEEP.** Same dead "(req Naval Power)".

**Railgun Battlecruiser "Tempest"** (`battlecruiser`, L3825). 460 IC, spinal rail (`ceil: 0`), Particle rung (L3960). **Verdict: KEEP.** Same dead tag: "(req Kinetic Weapons)" is also pre-unlocked.

**Carrier "Sentinel"** (`carrier`, L3826). 380 IC, free wing of 2 fighters + 1 gunship heli, upkeep 5.
- **Verdict: UPGRADE.**
- **Why:** the description says "a free wing of 2 fighters" and never mentions the helicopter that `capH = 1` launches (L9954). The wing is also too small to feel like the "mobile airbase" fantasy next to a Nanoforge's 8 + 4.
- **Change:** `carrierN: 2 → 4` and add the heli to the description. IC 380 → 480. Enemy answer: Cataphract (anti-ship frigates) and the Thornback flak carpet (L7747, aircraft within 500 px take triple flak); both exist.

**Grand Battleship** (`grandbattleship`, L3896). 1,550 IC, spinal rail out-ranging a tungsten rod, SAM battery, needs open water, upkeep 15. **Verdict: KEEP.** Distinct role (shore bombardment) and no Particle rung exists for it. See "Missed chains".

**Super Carrier "Leviathan-class"** (`supercarrier`, L3897). 1,700 IC, wing of 8 fighters + 1 heli, biggest shield, upkeep 17.
- **Verdict: KEEP.**
- **Defect:** the building description says Grand Arsenal ships have "No army cap" (L4021). They do count (`deriveWeight`, capital 4-6), and the unit descriptions say "Heavy on army cap". The building text is false.

### F. Production and air-command buildings

**Airbase** (`airbase`, L4012). 180 IC, +6 hangar slots, garrison of 3 Falcons, "more airbases mean cheaper aircraft". **Verdict: KEEP.** See cost issue under "Broken or invisible".

**Underground Airwing** (`airwing`, L4083). 115 IC, +3 slots, buried, garrison of 2 Falcons. **Verdict: KEEP.** Half price per slot and survives busters. The buster score code names it `ugairwing` (L9492), a key that does not exist (the real key is `airwing`), so the score line never fires.

**Aero Works** (`aeroworks`, L4054). 240 IC, +4 slots, unlocks the Lancer and the Laser Plane, arms Airbases with an air screen. **Verdict: KEEP.**

**Heli-Depot** (`helidepot`, L4013). 140 IC, +6 rotor slots, keeps a gunship-heli. **Verdict: KEEP.** Cities give +3 each (`CITY_ROTOR`, L4455), so rotors are usable on minute one.

**Avionics Works** (`avionicsworks`, L4056). Arms Airbases in 340 px with a standing SAM battery. **Verdict: KEEP.** It is an air-base defense piece; the defense seat may want to review the garrison. Dead flag: the tech `avionics` is pre-unlocked and has no node, so the building's story ("avionics") has no tree.

**Shipyard** (`shipyard`, L4011). 180 IC, coastal, builds naval units, keeps one Destroyer. **Verdict: KEEP.**

**Sky Dock** (`skydock`, L4015). 440 IC, only place the five sky capitals are built. **Verdict: REWORK (text).** The description says "carries standing upkeep"; the building has no `upkeep` field, the ships do.

**Grand Arsenal** (`grandarsenal`, L4021). **Verdict: REWORK (text).** "No army cap" is false (see Super Carrier).

**Heavy Port** (`heavyport`, L4086). Coastal allied logistics. **Verdict: KEEP (allies are not my seat).**

### G. Seabed buildings (v4.16 DEEP & SEA)

**OTEC Plant** (`otec`, L4004). 170 IC, +9 IC/s, 0.4× damage taken, deep water only. **Verdict: KEEP.** Best IC per building in the game for its price (Power Plant is 120 IC for +7). That is the point: it is the reward for exploring the sea.
**Current Turbine** (`tidalturb`, L4005). 55 IC, +3 IC/s. **Verdict: KEEP.** Cheap volume.
**Hydrophone Array** (`hydrophone`, L4006). 140 IC, +6 s warning each, max 40 s (`SB.LEAD_PER`, `SB.LEAD_MAX`, L7704; `dfLead`, L7005).
- **Verdict: UPGRADE.**
- **Why:** `LEAD_MAX: 40` is a hard stacking cap, against the rule "no stacking caps". After 7 arrays the 8th does nothing and the player is not told. The seventh array is also invisible: the change shows up only in the forecast text.
- **Change:** keep +6 s each; replace the flat cap with diminishing time that never stops: lead = 40 + 20·(1 − 0.9^(n−7)) for n above 7, up to ~60 s. And add a visible readout on the forecast marker ("+N s from N arrays").
- **Enemy answer:** Trench Landers and Hunters already target seabed buildings (L7715-7735); arrays are first to be bitten.

**Seabed rules overall** (`SB`, L7704; `ugAllowed`, L4493; place rule L4500). **Verdict: KEEP.** The ×0.4 damage and "skipped by surface fire" give the sea its own survivability layer, matching what the President loves (build everywhere).

---

## Systems in the domain

**Air Command (hangar slots)** (`AIR_SLOTS` L4448, `airCap` L4449, `airUsed` L4450, queue check L5259). **Verdict: KEEP.** It is a bombable-infrastructure cap with a clear cause. It mirrors orbital lift.

**Rotor Command** (L4452-4457). **Verdict: KEEP.**

**Fuel / ammo / RTB** (`AIR_FUEL_BURN` L5143, fuel block L10002-10015, `rearmAircraft` L5154). Fuel 1 per second; RTB when fuel is just enough to reach base plus 5%; never crashes, only lands. **Verdict: KEEP.** The most careful logistics code in the file. One-Button Law holds: nothing needs steering.

**Spool (scramble time)** (`spool`, L4900, L10001). New aircraft sit 3-5 s before flying. **Verdict: KEEP.** It is the only visible production-to-sky beat.

**Massed Air Rally** (`AIR_RALLY_*`, L5450-5453; staging code L10116-10130). Jets spotting a far target gather at a staging point until 5 are there, or a boss or a 16-strong wave forces them. **Verdict: KEEP.** It makes a wing look like a wing.

**Evasion** (`evadeT`, L10133-10138). A jet with no reachable target that took a hit runs for base and dives. **Verdict: KEEP.**

**Naval AI** (L10211-10235; hold constants L5433-5436). Ships hold at 85% of range if they are glass and long reach; patrol toward threats inside their own water body. **Verdict: REWORK.**
- **Why:** a ship can never leave its harbour (`waterBounds`, clamp at L10232). On a map where the sea is a small pond, the whole navy is stranded, and every ship the Shipyard builds gets stuck near the shipyard. The tutorial only asks for 12% water (`tutWaterFrac() > 0.12`, L14095).
- **Change:** nothing to cap. Add a one-time warning at build: "This water reaches N px; your fleet fights only inside it." Show it in the Shipyard card. It costs nothing and removes the surprise. Later, a Canal (one terrain-edit tool, `TERRAIN_MODES`) can join bodies of water.

**Ship CIWS** (`SHIP_CIWS_*` L5410-5413, block L9993). Every capital and ship swats 2 incoming rounds per 0.3 s within 150 px. **Verdict: KEEP.**

**Era ladders for air and sea** (`UPGRADES`, L3927-3967). **Verdict: UPGRADE** — see below.

**Unit cost discount** (`unitCost`, L4462). −9% per additional facility of the domain, floor 22% of price; sky and grand-arsenal capitals fixed to count only their own yard (`facsForUnit`, L12165). **Verdict: REWORK** — see below.

**Oil** (`SR.oil`, L3785; `srMult`, L4440). −18% IC on air and naval units. **Verdict: KEEP.** One of the few resources that still has a clean effect.

**Expeditionary Air Wing** (`ALLY_PACKS.airwing`, L9125). Ally hire. Not mine; noted only because it fields Falcons, Warden and Lancer.

---

## Dead weight

1. **`G.mult.airspd` and `G.mult.navalrng`** are read at L4877, L9965, L10342, L10363 and shown at L12337-12338, but no research, building or perk ever sets them (grep for `airspd` and `navalrng` finds only the default at L4217, the readers and the labels at L13237). Both are dead.
2. **`bmod().costAir` and `costNaval`** are read at L4468 and shown at L12349-12350; the only writes are the zero defaults at L4393. Dead.
3. **Ghost unlock flags** `navalpwr`, `avionics`, `kinetics`, `metals`, `rocketry`, `orbital` are set true at game start (L4210) and have no node in `RESEARCH`. Units that say `req: 'navalpwr'` (cruiser, battleship) or `req: 'kinetics'` (battlecruiser, railgun, rods, gunboat) can never be locked. Their descriptions still say "(req Naval Power)" / "(req Kinetic Weapons)".
4. **Busters' `ugairwing` key** (L9492) matches nothing. The Underground Airwing's key is `airwing`.
5. **`isMechanical`** (L5204) is documented as "no longer called" for cap purposes; the v3.98 note says so. It is dead code in my domain's capital ships.
6. **`facsFor(dom)`** (L12163) counts buildings under construction and captured ones, because it has no `done !== false && !captured` filter, unlike `facsForUnit`. Under-construction airbases already cut the price of aircraft. Pure bug (see below).

## Broken or invisible

1. **Air discount counts unfinished and captured buildings.** `unitCost` uses `facsFor('air')` (L4462, L12163) which includes every `prod: 'air'` building, including heli-depots, even half-built or enemy-held. Ten air facilities cut a Falcon from 270 to about 59 IC (floor .22). This is almost certainly the "air was dirt cheap once you had many airbases" the President called wrong. The sky-capital version of this bug is already fixed; the ordinary jets and every ship still have it.
2. **The Warden's "quickest climber"** is not in the code (see Warden).
3. **Airship and Superhuman hangar slots** are charged but never stated (see C).
4. **Carrier description omits the helicopter.** Carrier "Sentinel" launches one gunship heli (`capH = 1`, L9954) and the text mentions only fighters.
5. **Sky Dock and Grand Arsenal text** says "standing upkeep" / "No army cap" and the code says otherwise (see F).
6. **Hydrophone cap of 40 s** is silent (see G).
7. **Sub torpedo claim** is in the Sea Floor text (L7738) but the sub's gun does 6 damage.
8. **Deck wings are never shown as free.** A player cannot tell a carrier's jets cost nothing and respawn. The unit card says "free wing" only.

## Missed chains

1. **Air and sea have no research.** The President loves "crazy sci-fi of your own choosing" and the research tree has no air node and no sea node. Propose one small branch, **Skyward and Abyssal**, in the Defense or Automation seats' space, wiring up the dead multipliers: a node that gives `airspd` +25%, one that gives `navalrng` +30%, one that gives `costAir` −10% and `costNaval` −10%. This also fixes dead-code items 1-3. Enemy answer: Flak Belt and Thornback for air, Cataphract and Trench Landers for sea (already registered, L7680-7747).
2. **Era re-arms skip the sky.** Fusion, Plasma and Particle change tanks, ships and the Sky Destroyer but never the Falcon, Warden, Solaris, Mastodon, Chinook or Sky Missile Cruiser. Give the Falcon a Plasma-era variant ("Falcon-P" with `microrkt` pods and +25% hp, not new numbers beyond the Warthog's Microrocket scale) and a Fusion-era `hover` for helis. Tie to Ages seat.
3. **Seabed and navy.** Hydrophones, OTEC and ships share the Trench Lander threat but nothing connects them. A **Sonar Net** aura (Hydrophone Array gives subs +25% range) would make the arrays matter to the navy, not only to the forecast.
4. **Air and strikes.** Carriers, sky ships and subs are dispersed launchers in spirit but only the sub and TEL/Arsenal Ship launch strikes. A Sky Missile Cruiser launching strikes would make the Sky Dock a second launcher family. (Strikes seat decides; Desperation v4.18 changes the cost.)
5. **Naval and Canal terrain.** Navy and the Terrain tool never meet. Canals would solve "stranded fleet".
6. **Air and v4.17 Aegis of Earth.** Pylon shield domes will cover ground and sea; they should explicitly cover carriers and anchored fleets, or the Sky Fortress line will out-armour the navy. Audit when it lands.
7. **Drone pilots and training (HELD).** Air units are the natural first users of pilot veterancy. I name it as a hook only.

---

## The Keeper's top 5

1. **Fix the air cost discount.** `facsFor` must count only finished, un-captured facilities (L12163), and the air discount should count Airbases and Heli-Depots separately. This is the one clear "air is too cheap" cause the President has already named, and fixing it is a bug fix, not a nerf. Pair it with the enemy's existing Flak Belt and Thornback as the visible answer.
2. **Give air and sea their own research, and wire the dead multipliers.** `airspd`, `navalrng`, `costAir`, `costNaval` are four dead hooks. One small branch (4-5 nodes) turns them on and gives the President a place to choose sci-fi for the sky and sea.
3. **Delete the ghost unlock flags and their text.** Remove `navalpwr`, `avionics`, `kinetics`, `metals`, `rocketry`, `orbital` from L4210 and drop every "(req Naval Power)" and similar tag, or give each a real node. Dead text in unit cards is what the player reads.
4. **Make the sub and the seabed one system.** Real torpedo for the Ballistic Submarine (90 dmg, 320 range), a visible Hydrophone readout, and a soft (never hard) cap on the warning time. The sea floor is the newest part of the domain and its defender is a launcher with a 6-damage gun.
5. **Tell the truth about hangars, decks and harbours.** Airship and Superhuman get `noHangar`; Carrier "Sentinel" text lists its heli (and wing 2 → 4); Sky Dock and Grand Arsenal text stops saying "upkeep" and "No army cap" wrongly; the Shipyard card warns how far its water reaches. Cheap fixes, and they remove every "why can't I build this?" moment.
