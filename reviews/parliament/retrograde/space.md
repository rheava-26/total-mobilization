# Seat 2: SPACE — the Keeper's paper

I keep the orbital layer: one research node, two buildings that make lift, seven orbital units, one surface gun and the lift, parts and launch rules that tie them together. This domain is for answering the fleet where it starts, in the moat above the atmosphere. Today it is thin and lopsided. The Space branch is a single node (`orbitalcmd`, line 4130), and every space unit is gated on flags that are already true at game start. The lift system itself works and is the one honest brake on the orbital fleet. Most of the roster is fine to field but unexplained, and two of the seven units are plainly beaten by a sibling.

Method: all lines cited are in `/home/user/total-mobilization/title.html`. DPS figures are `dmg / rate` from the unit defs. "IC per DPS" ignores the discounts from Space Stations and Rare Earth.

---

## THE AUDIT

### Research

**Orbital Command (`orbitalcmd`, 4130)**
Does today: costs 240 (×1.6 on load, line 4167, so 384 influence), `pre: ['fusion']`. Triples orbital lift (`g.mult.orbLift *= 3`, read in `orbCap()` 4442), +12 army cap, +12% range, unlocks the Orbital Gun.
Verdict: **UPGRADE**.
Why: it is the only node in the branch and the whole space economy hangs on it. Without it a Space Center gives 5 lift and a Halo costs 3, so you field one satellite per Center and waste 2 lift. With it you field five. Report 7 (ROADMAP 721) built 42 Space Centers "for lift", which is the symptom. The node also bundles army cap and range, which have nothing to do with orbit, and the comment at 4129 still says it "branches off the SPACE AGE" while the code says `pre: ['fusion']`.
Change:
1. Keep the ×3 lift, but split the branch into three real nodes so it is a branch and not a switch.
2. **Orbital Command** (240): ×3 lift only, plus the Orbital Gun. Drop the +12 cap and +12% range (move the range to the Orbital Gun's own stats).
3. **Constellation Link** (new, ~300, `pre: orbitalcmd`): satellites (`d.sat`) share targeting. Each Halo, Volley and Zeus gets +25% range for each other satellite within 400 px, capped at +100%. This rewards mass (volume), asks for no steering, and the answer is the fleet: kill the cluster with a Siege Station or a stratospheric raid.
4. **Orbital Doctrine** (new, ~420, `pre: constellation`, dangerous, sc 6): unlocks one standing orbital choice (see Missed chains) and the Orbital Strike Fighter without a Space Station.
Enemy's answer: the enemy already reads `spaceReach` (7238, 6990) and holds space bosses back when you have reach. A denser constellation raises `spaceReach`; the fleet answers with its existing orbital-layer kinds (`railsat`, `siegestation`, 7111). No new enemy code is needed, only a bigger `spaceReach` weight.

**Space Age (`spaceage`, 4128)** — belongs to seat 1. Noted: it is the gate for the Space Station and for `railLaunch` (4901), so it is the only reason a launch looks different. Space Center lift does not need it. Keep as seat 1 decides.

### Buildings

**Space Center (`spaceport`, 4014)**
Does today: 280 IC, `prod: 'space'`, +5 lift, +0.5 rocket parts/s, garrisons one free Halo (`garrison: {key:'satlaser', n:1}`).
Verdict: **KEEP**.
Why: it is the funnel the whole chain flows through, and it chains three things (lift, parts, a free sat). The free Halo does not draw lift (`orbCapUsed` skips `x.garr`, 4443), so it is a real bonus per Center, not a trick.
Note: the 0.5 parts/s is capped at 60 total (`Math.min(60, …)`, 8103). One Center fills the cap in two minutes, so parts never limit a lift-capped fleet. Parts are a rate gate in prep and a non-gate afterwards. See Broken or invisible.

**Space Station (`spacestation`, 4075)**
Does today: 440 IC, needs Space Age, +8 lift, +0.8 parts/s, `noLaunch` (units skip the rocket climb), −30% space unit cost (`costSpace`, 4468). Draws a tethered platform in orbit (`drawOrbitalStation`, 11349).
Verdict: **UPGRADE**.
Why: it is the best building in the domain. 440 IC for 8 lift (24 after Orbital Command), a 30% discount and no launch delay is a great deal at volume. The weakness is what it does not do. The one unit that depends on it (`ostrikefighter`, `bReq`, 3836) only needs one to *stand*, so the second Station adds nothing except lift.
Change: each Station beyond the first adds a free picket slot: it garrisons one Warden-S (`garrison: {key:'opicket', n:1}`), free of lift like the Space Center's Halo. That makes mass Stations also mass point defence. Cost to the player is real: 440 IC each and a fat target. Enemy's answer: the Station's armor 20 / 520 HP is already high, and enemy `railsat` and `siegestation` hit it from above; the fleet does not need a buff, the Stations are the bait.

**Orbital Gun (`siegegun`, 4034)**
Does today: DEF building, 460 IC, hp 440, `ceil: 0` (reaches any altitude), range 1500, 72 dmg every 5.5 s (13 DPS), needs `orbitalcmd`.
Verdict: **UPGRADE**, with a handoff to v4.17.
Why: 13 DPS for 460 IC is the worst gun in the domain (35 IC per DPS, against 23 for a Zeus and 9 for an Orbital Strike Fighter). It is armored and cannot be shot down by an anti-sat raid, which is its only edge. v4.17 replaces it with a monumental gun, so the question is what stays. It carries `manual: true` (4034), a flag nothing reads (see Dead weight).
Change: do not tune this one now. When v4.17 lands, this def becomes the small "field gun" tier. Until then give it `dmg: 130` (+80%) so it reads as a real anti-orbital piece. Enemy's answer: it only reaches range 1500, and the enemy's `earthbreaker` and `pelter` (ground siege) already out-range nothing but they do press it; the fleet's bombardment (`orbitalBarrage`, 9436) still lands on it.

**Mass-Driver Railway (`massrail`, 4076)** — SPEC building, `req: 'orbital'` (always true), 360 IC, range 1500, dmg 64 / rate 5. The ds says "place several in a row". Belongs to the energy / defense seats' side of the house but it consumes the `orbital` flag, so I note it: **KEEP, no change here**. It shares the `manual: true` dead flag.

**Space Elevator platform (visual, `drawOrbitalStation`, 11349)**
Draws the Station's platform at `SPACE_Y() * 0.5` (11% of world height). Units station at `SPACE_STATION_Y() = worldH() * .48` (1733). The picture is nowhere near where the units hold.
Verdict: **REWORK** (cosmetic, tiny). Move the platform to the station line so a Station visibly anchors the fleet that sits under it. Zero balance impact.

### Units

DPS and efficiency for the roster, from the defs (3830–3836):

| Unit | IC | Lift | DPS | IC per DPS | Reach |
|---|---|---|---|---|---|
| Halo (satlaser) | 320 | 3 | 13.8 | 23 | 1200, air only |
| Volley (missilesat) | 300 | 3 | 10.0 | 30 | 1100, air only |
| Zeus (rods) | 370 | 3 | 15.8 | 23 | 1300, ground and air |
| Orbital Frigate | 200 | 2 | 12.9 | 15 | 1000, air only, mobile |
| Corsair (ogunboat) | 340 | 3 | 20.0 + tracer | 17 | 1050, mobile |
| Warden-S (opicket) | 360 | 3 | one 120 interceptor per 2.6 s | n/a | 1150 |
| Orbital Strike Fighter | 220 | 2 | 23.5 | 9 | 1100, mobile |

**Laser Sat "Halo" (`satlaser`, 3830)**
Does today: fixed satellite, beam, 22 dmg every 1.6 s, hits only airborne enemies (`airOnly`), holds the station line (10180).
Verdict: **KEEP**.
Why: the baseline of the domain. Cheap lift, the beam is hitscan and the Space Center garrisons one for free. Its job is volume AA at the top of the sky. Leave it alone; it is the unit that benefits most from the Constellation Link proposed above.

**Missile Sat "Volley" (`missilesat`, 3831)**
Does today: fixed satellite, rocket, 30 dmg every 3 s, airborne targets only.
Verdict: **REWORK**.
Why: 10 DPS for 300 IC and 3 lift makes it the weakest unit in the table by a clear margin, and a Halo is better for lift in every case. It is the unit that should be different, not just smaller. Its rocket is the only one in the roster that is interceptable by enemy point defence, so it is both weaker and harder to use. Report 7 lost 18/18 of them (ROADMAP 721).
Change: make it the **saturation** satellite. `weapon: 'rocket'` stays, `dmg: 12`, `rate: 0.6` (20 DPS), range 1100, plus `splash: 40 px`. It trades single-target damage for a wide burst, so it is good against drone and bomb-pod clouds (the enemy's mass kinds: `drone`, `bombpod`) and poor against bosses. Specialisation, not power creep. Enemy's answer: bosses and armored hulls (armor 8+) shrug off 12-damage splash, and `flakpod` / `shieldcarrier` screen it.

**Tungsten Rods "Zeus" (`rods`, 3832)**
Does today: satellite, `weapon: 'rod'`, 95 dmg every 6 s, range 1300. Hits ground and air targets (target filter `notSpaceStationed`, 5133). Its kills are tagged `killBy: 'rod'`. Also the unit the Kinetic Lance strike needs alive in orbit (`unitReq: 'rods'`, 8843; checked at 8856).
Verdict: **KEEP**.
Why: the only orbital unit that attacks ground, and the keystone of a strike. The strike's `unitReq` is the one place the space branch chains into another domain. Do not touch the numbers.
Note: `req: 'kinetics'` is a flag already true at start (4210), so the "(req Kinetic Weapons)" in its ds text names nothing the player can ever see or lack.

**Orbital Frigate (`spacefrigate`, 3833)**
Does today: mobile hull, beam 18 dmg every 1.4 s, `grp: 2` (built in pairs), hunts enemy satellites map-wide (`_hunt`, 10202).
Verdict: **KEEP**.
Why: the cheapest mobile hull, with the best lift-per-DPS of the cheap units. It is the answer to enemy `railsat` and `lasersat`. No change.

**Orbital Gunboat "Corsair" (`ogunboat`, 3834)**
Does today: mobile hull, rail 48 dmg every 2.4 s plus a tracer secondary, hp 110, armor 6. Needs `kinetics` (always true).
Verdict: **KEEP**.
Why: the sturdy hull of the fleet, the only mobile orbital unit with real armor. 32 of 64 survived Report 7, the best of the lot. The railgun shot is a `pierce`-style slug that ignores point defence. No change.

**Orbital Picket "Warden-S" (`opicket`, 3835)**
Does today: fixed satellite, `pd: true`, `noGround: true`, one interceptor missile (120 dmg) per 2.6 s at any altitude. There is no magazine: `limitAmmo` (4893) only applies to `domain === 'air'`.
Verdict: **UPGRADE**.
Why: this is the unit that actually answers the fleet's bunker-buster and rod barrage (its ds says so), and it never runs dry. That makes it the best defensive pick in the domain. It does not get the attention it deserves. The Anti-Missile Interceptor (DEF, 4030) has a magazine of 4 and a 10 s rearm (`AMI_REARM`, 10474); the Warden-S has neither limit, which is a quiet inconsistency, not a balance problem because the Warden-S costs 3 lift and 360 IC.
Change: keep it unlimited, but make the free Station garrison (above) a Warden-S, so mass Stations means mass PD. Show its intercept count in the unit panel so the player can see it work. Enemy's answer: the fleet's `decoy` pods and saturation barrages (3 decoys per buster since v3.71) already bait it; nothing else is needed.

**Orbital Strike Fighter (`ostrikefighter`, 3836)**
Does today: mobile, uses the Falcon's fighter AI (10186), rail 62 dmg every 2.64 s, speed 40, lift 2, `bReq: 'spacestation'`. The ds says "Built from a Space Station", but the Station has no `prod` field and the gate is just that one stands (`unitBReq`, 5248). The unit is actually queued from a Space Center.
Verdict: **UPGRADE** (text) and **KEEP** (stats).
Why: best DPS per IC and per lift in the whole domain (23.5 DPS, 220 IC, lift 2), all 37 of 37 lost in Report 7. It is already the strongest unit, so it needs no buff. It needs the sentence fixed.
Change: ds: "Space-superiority interceptor with railguns. Needs a Space Station standing." No number changes. If the table proves it too good, the answer is a scarier enemy: the fleet's `strikewing` and `escortfighter` already duel it.

**Antimatter Dreadnought (`dreadnought`, 3911)** — energy seat's unit. I note only that it draws 6 lift and 3 rocket parts, and that its cap on lift is what ties it to this seat. No verdict here.

### Systems

**Orbital lift (`orbCap`, `orbCapUsed`, `orbCapFree`, 4442–4444; gate in `unitReqUnmet`, 4461)**
Does today: lift = sum of `orbcap` on finished buildings, ×`orbLift`. Used lift counts living space units (not garrison) plus queued ones. The production card shows "NOT ENOUGH ORBITAL LIFT (free/total, need N) — build more Space Centers".
Verdict: **KEEP**.
Why: this is the correct kind of brake, and the tenet allows it. It is physical (buildings you can lose), scales with volume (more Centers, more fleet) and costs money rather than attention. It does not cap or nerf. The production header shows `⬆ used/cap lift` (12211).
Gap: the message says "build more Space Centers" even when a Space Station is cheaper per lift (8 for 440 IC vs 5 for 280 IC), and it never says that Orbital Command triples it.
Change: new text: "NOT ENOUGH ORBITAL LIFT (free/total, need N) — build a Space Center or Station{, or research Orbital Command}."

**Rocket parts (`COMP.rocketpart`, 3793; produced at 8103)**
Does today: Space Center 0.5/s, Station 0.8/s, Logistics Hub 0.3/s; capped at 60; each space unit eats 1 (Dreadnought 3).
Verdict: **UPGRADE**.
Why: parts are meant to be a second brake. They are not. The 60 cap fills in under two minutes from one Center, and a mass-built fleet that needs a few hundred parts still finds the stock full whenever it checks. Only a sudden burst of production feels the cap, and then it is a nuisance, not a choice.
Change: remove the 60 cap on rocket parts and let the stock bank (the design tenet: no stacking caps; upkeep and cost are the brake, not a ceiling). Keep the 1-part cost per unit. The real brake stays lift. Enemy's answer: none needed; this removes friction, it does not add power, because lift still limits the fleet.

**Launch sequence (`spawnUnit` 4897, `updUnits` space branch 10163)**
Does today: a new space unit starts on the ground, climbs at 150 px/s (560 with Space Age's railgun launch) to its patrol line, then toasts "IN ORBIT". A Space Station's `noLaunch` skips it.
Verdict: **KEEP**.
Why: it is the visible, tension-building part of the fantasy, a plume leaving the pad, and it costs the player nothing to watch. No attention needed.

**Station keeping (`SPACE_STATION_Y = worldH() * .48`, 1733; satellites hold, 10180)**
Does today: space units hold in the thermosphere and climb to the exosphere only to shoot. Fixed satellites stay at the x where they launched, so "holds above the Space Center that launched it" is true.
Verdict: **KEEP**.
Why: it is what keeps the Space Center worth placing. Note the consequence: a Center's satellites defend only that column's reach (≈1100–1300 px), so the placement of Centers is a real choice, and the fleet's `railsat` and `siegestation` can park out of reach.

**Rare Earth discount (`srMult`, 4440)**
Does today: owning a Rare Earth deposit gives −15% on space unit cost.
Verdict: **UPGRADE**.
Why: it is one of the strategic-resource bonuses the President wanted ("grant bonuses, not requirements"), and a good one. But it is invisible: it shows only in the unit's cost line (12347) and nowhere on the Space Center.
Change: also give a Rare Earth deposit **+25% rocket part output** at every Space Center and Station. Chains the resource into the build. Enemy's answer: the deposit is a map node the fleet's ground landings can take.

**Kinetic Lance strike (`STRAT.kinetic`, 8843; spawn 9014)** — belongs to seat 11, but the chain starts here: it needs a living Zeus. **KEEP** here; see Missed chains.

---

## DEAD WEIGHT

1. **`req: 'orbital'` and `req: 'kinetics'`** (3830, 3831, 3833, 3835, 3832, 3834, 4076). Both are set to `true` in the opening `unlocked` (4210), and neither is a `RESEARCH` node, so the gate can never fail. The "(req Orbital Ops)" and "(req Kinetic Weapons)" text in the descriptions names things the player cannot see or lack. Remove the keys and the parentheticals.
2. **`manual: true`** on `siegegun`, `massrail`, `particlecannon`, `bunker`, `lasertower` and `microbattery` (4023–4076). A grep for any read of `.manual` finds none in code outside the changelog. Fire Control was cut, so the flag is a leftover. (Seat 7 owns Fire Control; the two space buildings are listed here.)
3. **`orbitalcmd` comment at 4129** says the branch "branches off the SPACE AGE" while `pre` is `['fusion']`. The text contradicts the code. Either is a legitimate design; the comment is stale.
4. **The 60 cap on rocket parts** (8103) is a cap that never binds.
5. **The "no eligible unit is currently space-domain" comment** at 4883 is wrong: seven space-domain units exist. It sits in a fallback branch of `spawnUnit`.

## BROKEN OR INVISIBLE

1. **Orbital Strike Fighter text** says "Built from a Space Station". The Station has no `prod`; the fighter is queued from a Space Center and only needs a Station to stand (`unitBReq`, 5248; `bReq` 3836).
2. **Space Station platform** is drawn at 11% of world height (`SPACE_Y() * .5`, 11350) while the fleet holds at 48% (1733). The tether and the fleet do not line up.
3. **Orbital Command's +3× lift** is described only inside the research text. A player who builds Space Centers first meets "NOT ENOUGH ORBITAL LIFT … build more Space Centers" (4461) and is never told a node triples it. Report 7 built 42 Space Centers for this reason (ROADMAP 721).
4. **Rare Earth −15% space cost** (4440) is visible only in the cost breakdown; the Space Center never mentions it.
5. **The free Halo per Space Center** (garrison, 4014) is not mentioned in the unit panel; it is in the building's ds only.
6. **Warden-S has no magazine and no counter on screen**, so a player cannot tell it from a decorative satellite. Its intercepts are the whole point.
7. **Constellation geometry**: nothing shows a satellite's reach, so the player cannot see why a Center's column is covered or not.

## MISSED CHAINS

1. **Space to Strikes (seat 11).** The Kinetic Lance needs a living Zeus (8843, 8856). It should also get cheaper per satellite: each extra Zeus in orbit gives the strike −5% IC, down to −50%. That turns Zeus volume into strike economy, which is exactly the scaling the President loves, and costs no attention.
2. **Space to Economy (seat 10).** Rocket parts are made by Space Centers, Stations and the Logistics Hub only. A Rare Earth deposit should feed them (see the Rare Earth upgrade). Strategic resources "barely used" is on the President's wrong list.
3. **Space to Defense (seat 7).** The Warden-S is the best answer to a buster/rod barrage and the Anti-Missile Interceptor is the weaker one (magazine 4). Neither knows about the other. A Warden-S inside an AMI's range should refill that AMI's magazine at twice the rate (`AMI_REARM` 10 s to 5 s), so the two chain.
4. **Space to Enemy (seat 12).** The fleet reads `spaceReach` (7238) and delays its space bosses (6990) when you have reach. That is the right answer, but it is invisible: the player never sees the fleet reacting to the constellation. A line in the pre-drop forecast ("the autofleet is holding its orbital hulls back") would make the choice legible.
5. **Space to v4.17 PROJECTS.** The monumental Orbital Gun and the Long Gun both want a shared aim. A Constellation Link (above) should extend to them: a Zeus and a Gun in the same column share a target, which also sets up the Megaproject Ledger's later "Orbital Ring" cleanly.
6. **Space to Psi and Antimatter.** The Dreadnought and the Telekinetic Pylon both reach orbit with no lift or Station interaction. Station lift ×3 is the one place the branches could meet.

---

## THE KEEPER'S TOP 5

1. **Turn the Space branch into a real branch.** Split Orbital Command from the cap and range bonuses, then add Constellation Link and Orbital Doctrine nodes; the branch is one node today (4130).
2. **Tell the player about lift.** Fix the "NOT ENOUGH ORBITAL LIFT" message (4461) to name Stations and Orbital Command, and show lift and the ×3 on the Space Center card. Report 7 burned 42 Centers on this.
3. **Delete the dead gates and flags.** Remove `req: 'orbital'`, `req: 'kinetics'`, the "(req …)" text and `manual: true` on the space-side defs, and fix the Strike Fighter's "Built from a Space Station" line.
4. **Give the Missile Sat a job.** Rework the Volley into the saturation satellite (12 dmg × 0.6 s, 40 px splash) so it stops being the worst unit in the table.
5. **Uncap rocket parts and chain Rare Earth into them.** The 60 cap (8103) never binds, so lift stays the one brake; a Rare Earth deposit adds +25% parts output at every Center and Station.
