# Seat 2: SPACE, the Clerk's register

The space seat covers the orbital layer: the Space branch (one node today), the Space Center and Station, the Orbital Gun and Mass-Driver Railway, seven orbital units, lift, rocket parts and the launch rules. The Keeper gave 18 items a verdict and noted 3 more for other seats. The Keeper proposes 9 changes that are not KEEP, plus 2 new research nodes, 3 chain changes into other seats, and a text fix to the lift message. The Adversary agrees with the lift message, the rocket part uncap, the Strike Fighter and Zeus text, the dead-gate removals and the Warden-S counter. It rejects the branch split, the new nodes, the Volley rework and the Orbital Gun buff. The three changes that matter most are: (1) name Space Stations and Orbital Command in the lift message; (2) uncap rocket parts, since the 60 cap does bind; (3) decide the branch split, which carries the largest influence cost and touches the held army cap. Underneath all of it, nobody has explained why the orbital fleet died in Report 7 (ROADMAP.md 739), so the President should read the first Missed item before ticking any buff.

## Register

- [ ] **Orbital Command split into three nodes: UPGRADE** (touches held: army cap)
  The one node that triples lift would keep only the lift, and the army cap and range bonuses would move out of it.
  Keeper: Orbital Command (240) keeps the x3 lift and the Orbital Gun unlock (`orbitalcmd`, 4130). The +12 army cap and +12% range leave the node (4433, 4167). Two new nodes follow it (see below).
  Adversary: CONTESTED. Keep the node as it is. The split strips 72 weight of army cap and the 12% global range, and the rebuy costs about 1,150 more influence after the x1.6. Alternative: fix the stale comment at 4129 and leave the node alone.

- [ ] **Constellation Link (new node, about 300 IC): ADD**
  Satellites within 400 px would share targets, so each Halo, Volley and Zeus gains range for each other satellite nearby, up to +100%.
  Keeper: each neighbour adds +25% range, capped at +100%. No steering needed. The enemy answer is that a denser cluster raises `spaceReach` (7238), and the fleet answers with its orbital kinds.
  Adversary: FALSE CLAIM. `spaceReach` (7238) counts only dmg/rate for rod, rail or ceil-0 weapons, so Halo (beam), Volley (rocket) and Warden-S (missile) add nothing and range is not a term. The Siege Station it names fires nothing (`siegestation`, 7118). The cap is reached at 5 satellites, so it is a flat x2 that outranges the enemy railsat (1900) for good. Alternative: do not build; test orbital survivability first.

- [ ] **Orbital Doctrine (new node, about 420 IC, dangerous sc 6): ADD**
  A later node would unlock one standing orbital choice and the Strike Fighter without a Space Station.
  Keeper: new node after Constellation Link. The choice is not defined anywhere in the paper.
  Adversary: CONTESTED. The node has no content (a dangling dependency), and removing the Station gate from the Strike Fighter goes against the Keeper's own KEEP. Alternative: drop the node until a choice is written.

- [ ] **Volley (Missile Sat, `missilesat`, 3831): REWORK**
  The air-only satellite changes from a 30 damage rocket every 3 s into a 12 damage splash rocket every 0.6 s, with a wide burst.
  Keeper: `weapon: 'rocket'` stays, dmg 12, rate 0.6 (20 DPS), range 1100, splash 40 px. Enemy answer: bosses and armoured hulls (armour 8+) shrug splash off, and flakpod and shieldcarrier screen it.
  Adversary: FALSE CLAIM. No unit def has a splash field (no match in 3800 to 3911), so the change needs new code. The armour claim is wrong: the hit function (5842 to 5846) multiplies damage by 1.3 and by 2.7 or 1.9 before armour, so a 12 damage hit on the Siege Station (armour 14) lands about 22. flakpod (7115) and shieldcarrier (7075) are weapon 'none' and screen nothing. Alternative: keep it single-target and raise its DPS to Halo level, or merge it into the Halo.

- [ ] **Orbital lift limit message: KEEP (text fix)**
  The "NOT ENOUGH ORBITAL LIFT" message would name Space Stations and Orbital Command as ways out, and the Space Center card would show the x3 from Orbital Command.
  Keeper: message at 4461 becomes "NOT ENOUGH ORBITAL LIFT (free/total, need N) — build a Space Center or Station, or research Orbital Command." Lift stays the brake (`orbCap` family, 4442 to 4444).
  Adversary: agrees with the text fix. Adds that satellites also count against the army cap (see Missed items).

- [ ] **Rocket parts cap: UPGRADE**
  The 60 part cap is removed, so stock can bank above 60. Each unit still costs its parts, and lift stays the only brake.
  Keeper: remove `Math.min(60, ...)` at 8103. Unit part costs stay (1 per unit, Dreadnought 3). No enemy answer needed, since this removes friction and adds no power.
  Adversary: agrees with the uncap, for a stronger reason. FALSE CLAIM on "never binds": batch queueing (up to 50, 13442) of a 2-slot unit needs 100 parts, and `unitReqUnmet` (4462) refuses with "NEEDS 100 ROCKET PARTS (have 60)".

- [ ] **Rare Earth deposit: UPGRADE**
  A Rare Earth deposit would also add 25% rocket part output at every Space Center and Station, on top of its current 15% cut to space unit cost.
  Keeper: `srMult` (4440) keeps its -15%. Part output at Centers and Stations gets +25% when the deposit is owned. Enemy answer: the deposit is a map node that the fleet's ground landings can take.
  Adversary: CONTESTED. The bonus lands on parts, which never limit the fleet, so it is invisible in play. That is the problem the President named. Alternative: tie Rare Earth to lift or to the Station discount instead.

- [ ] **Space Station: UPGRADE**
  Each Space Station beyond the first would garrison one Warden-S for free, so mass Stations would also mean mass point defence.
  Keeper: `spacestation` (4075) gains a per-Station garrison `{key:'opicket', n:1}` beyond the first. Enemy answer: the Station's 520 HP and armour 20 are already high, and the enemy railsat and siegestation hit it from above.
  Adversary: FALSE CLAIM. The Keeper says a second Station "adds nothing except lift". `recalcBuildings` (4392) sums each Station's `costSpace .3`, and `unitCost` (4468 to 4471) floors space cost at 10%. So each Station is also a cost discount, and the "-30%" understates the real discount about threefold. That stacking is intended ("only limited by your money", CLAUDE.md). The garrison cannot be a def field (garrison is `{key, n}` per building, 8233), and it draws on the shared garrison cap (see Space Center). Alternative: no garrison change.

- [ ] **Orbital Gun (`siegegun`, 4034): UPGRADE**
  Until v4.17 replaces it, the gun's damage per shot rises from 72 to 130, so it reads as a real anti-orbital piece.
  Keeper: dmg 72 to 130 (+80%). The Keeper also says "do not tune this one now" in the same entry, which contradicts the change. The fleet's orbital barrage (9436) still lands on it.
  Adversary: CONTESTED. The Mass-Driver Railway gives +60% damage per adjacent Railway within 90 px (10556). Ten in a row give x6.4, about 82 DPS for 360 IC (about 4.4 IC per DPS), against this gun's 35. Alternative: do nothing now, or give the gun its own neighbour stacking, and let v4.17 decide.

- [ ] **Orbital Picket, Warden-S (`opicket`, 3835): UPGRADE**
  Its intercept count would show on its unit panel, so the player can see it work.
  Keeper: show the intercept count. Its magazine stays unlimited (`limitAmmo`, 4898, applies only to air). The Station garrison is covered under Space Station. Enemy answer: the fleet's decoy pods and saturation barrages already bait it.
  Adversary: agrees the counter should show. CONTESTED on the garrison (see Space Station). Disagrees with giving it more value: 37 of 42 Wardens died in Report 7. Alternative: show the counter and drop the garrison.

- [ ] **Orbital Strike Fighter (`ostrikefighter`, 3836): UPGRADE (text), KEEP (stats)**
  The description would read "Space-superiority interceptor with railguns. Needs a Space Station standing." The stats stay.
  Keeper: the description currently says "Built from a Space Station", but the Station has no `prod` field and the gate is `bReq` only (`unitBReq`, 5248). The unit is queued from a Space Center. If the table proves it too good, the answer is a scarier enemy: strikewing and escortfighter already duel it.
  Adversary: agrees with the text fix. CONTESTED on KEEP: "strongest unit" misreads 37 of 37 dead in Report 7 (ROADMAP.md 739), so KEEP is premature. Alternative: hold the stats KEEP until survivability is known.

- [ ] **Space Center (`spaceport`, 4014): KEEP**
  No change to the building. Its free Halo is the one bonus the Keeper calls real.
  Keeper: 280 IC, +5 lift, +0.5 parts/s, and one free Halo, which draws no lift (`orbCapUsed` skips garrison, 4443).
  Adversary: FALSE CLAIM. "The free Halo is a real bonus per Center" is false as stated. The garrison fill (8232 to 8239) spawns only when the garrison cap allows, `garrisonCap` (8228) comes from Garrison Stockpiles (4041, +20 each), and with no Stockpile the cap is 0. Alternative: show the free Halo on the card and say a Stockpile is needed, or drop it.

- [ ] **Laser Sat, Halo (`satlaser`, 3830): KEEP**
  No change to the numbers. The Adversary asks the paper to explain why 42 of 44 Halos died.
  Keeper: 22 damage every 1.6 s, air only, 320 IC, lift 3, range 1200. Friendly units spawn at 66% HP (4899), so a Halo starts near 33 HP. The enemy railsat (range 1900, 43 damage per hit, 7111) outranges it.
  Adversary: CONTESTED. The Halo dies to a single railsat hit from beyond its reach. Alternative: keep the numbers, and write the railsat counter into the paper before any change.

- [ ] **Tungsten Rods, Zeus (`rods`, 3832): KEEP**
  No change to the numbers: 95 damage every 6 s, range 1300. It is the unit the Kinetic Lance strike needs alive.
  Keeper: hits ground and air. Enemy answer: none claimed.
  Adversary: FALSE CLAIM. "Hits ground and air" is half true. The filter `notSpaceStationed` (5135) allows ground, reentry, targets below 50% height, and anchored bosses. It cannot touch ordinary air above that line. Alternative: describe it as a ground and low-air unit (see Housekeeping).

- [ ] **Orbital Frigate (`spacefrigate`, 3833): KEEP**
  No change. Cheapest mobile hull, built in pairs, hunts enemy satellites map-wide.
  Keeper: beam 18 damage every 1.4 s, `grp: 2`, `_hunt` (10202).
  Adversary: CONTESTED. The Frigate flies out into the enemy railsat grid, so KEEP is premature. Alternative: hold the verdict until orbital survivability is measured.

- [ ] **Orbital Gunboat, Corsair (`ogunboat`, 3834): KEEP**
  No change. The sturdiest mobile orbital hull.
  Keeper: rail 48 damage every 2.4 s, tracer secondary, hp 110, armour 6. Says "32 of 64 survived Report 7, the best of the lot."
  Adversary: FALSE CLAIM. ROADMAP.md line 739 lists 32 of 64 Corsairs as lost. The survivors came from late production refilling the hole.

- [ ] **Space Station platform drawing (`drawOrbitalStation`, 11349): REWORK (cosmetic)**
  The tether picture would move from 11% of world height to the 48% line where the fleet holds.
  Keeper: move the draw from `SPACE_Y() * .5` (11350) to `SPACE_STATION_Y()` (1733). No balance impact.
  Adversary: CONTESTED. The platform is meant to sit in the exosphere (comment at 11349), and the enemy Siege Station holds at `SPACE_Y * .6` (7118). Moving the picture into the swarm hides the satellites. Alternative: leave it where it is.

- [ ] **Mass-Driver Railway (`massrail`, 4076): KEEP**
  No change to the building in the Keeper's paper. The Adversary asks that it get a full audit.
  Keeper: 360 IC, range 1500, 64 damage every 5 s. The ds says "place several in a row".
  Adversary: CONTESTED. It is the strongest anti-orbital building in the seat, and the +60% per neighbour rule (10556) is never cited. Alternative: promote it to a first-class audited entry, with its ds stating the +60%, and let v4.17 decide the Orbital Gun.

- [ ] **Launch sequence: KEEP**
  No change to the climb: a new satellite climbs from the pad to its patrol line at 150 px/s (560 with Space Age).
  Keeper: `spawnUnit` (4897) and `updUnits` space branch (10163). Calls this the visible part of the fantasy.
  Adversary: CONTESTED. A Space Station sets `noLaunch` (4897), so the spectacle disappears once the best building is built. Each arrival fires `toast('IN ORBIT')` (10168), and `toast` (12638) overwrites one slot, so 40 arrivals wipe other messages. Alternative: one aggregate "N satellites in orbit" line.

- [ ] **Kinetic Lance strike, Zeus discount (seat 11, `STRAT.kinetic`, 8843): KEEP, chain proposed**
  The Kinetic Lance would cost 5% less for each living Zeus in orbit, down to 50% less. The Zeus requirement stays.
  Keeper: each Zeus gives -5% IC, down to -50%. The requirement is checked at 8856.
  Adversary: CONTESTED. The base cost is 40 IC, so the full discount saves 20 IC, which is a rounding error against 212k unspent IC in Report 7. The stability cost leaves in v4.18 anyway. Alternative: leave the strike as it is.

- [ ] **Warden-S refills Anti-Missile Interceptor (seat 7 chain): ADD**
  A Warden-S inside an Anti-Missile Interceptor's range would refill that interceptor's magazine at twice the rate.
  Keeper: `AMI_REARM` (10474) drops from 10 s to 5 s while a Warden-S is in range.
  Adversary: not contested; not addressed.

- [ ] **Forecast line for a held orbital fleet (seat 12 chain): ADD**
  The pre-drop forecast would say when the autofleet is holding its orbital hulls back because of your reach.
  Keeper: one forecast line, driven by `spaceReach` (7238) and the delayed space bosses (6990).
  Adversary: not addressed directly. Note that `spaceReach` counts only dmg/rate on rod, rail and ceil-0 weapons (F4 above), so the line should describe that rule, not range.

## Housekeeping

- [ ] **Pure cleanup bundle: dead gates, dead flags, false text (one tick for all)**
  - Remove `req: 'orbital'` and `req: 'kinetics'` from 3830, 3831, 3832, 3833, 3834, 3835 and 4076, plus their "(req ...)" text. Both are already true in `unlocked` (4210) and neither is a research node.
  - Remove `manual: true` from the defs at 4023, 4029, 4033, 4034, 4060 and 4076. Nothing reads `.manual`. Fire Control was cut.
  - Fix the comment at 4129: it says the branch "branches off the SPACE AGE", but `pre` is `['fusion']`.
  - Fix the stale comment at 4882 ("no eligible unit is currently space-domain"). It sits in `battlegroupFollowMove` (4876), not `spawnUnit`, and seven space units exist.
  - Change the Strike Fighter description from "Built from a Space Station" to "Needs a Space Station standing."
  - Change the Zeus description so it stops claiming general air reach (filter at 5135).
  - Paper only: the Keeper's cite "ROADMAP 721" should read 739.

## Missed items

- [ ] **Why the orbital fleet died in Report 7 is unexplained.** ROADMAP.md 739 records Halos 42 of 44, Wardens 37 of 42, Strike Fighters 37 of 37, Volleys 18 of 18 and Corsairs 32 of 64 lost. Before any buff, analyse friendly HP (satellites spawn at 66%), railsat range (1900), and whether tripled lift helped. Report 8 fielded no space units and still won (ROADMAP.md 739).
- [ ] **Satellites count against the army cap (touches held: army cap).** `deriveWeight` (4423 to 4429) gives satellites weight 1, and `combatWeight` (5204) counts them, so the fleet competes with ground units for the cap. Name it as a hook only; the army cap is being designed separately.
- [ ] **Logistics Hub also makes rocket parts.** It makes 0.3 parts/s (4094). The Keeper mentioned it only in passing.
- [ ] **Space descriptions carry rationale.** "Needs orbital lift and a rocket part" and the "(req ...)" lines break the text rule (one special rule, no rationale). The Keeper fixed only two lines.
