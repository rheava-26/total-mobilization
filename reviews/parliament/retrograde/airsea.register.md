# Seat 9: airsea, register for the President

The air, naval and seabed domain: fixed-wing aircraft, the rotor arm, the sky capitals, carriers and ships, the air command rules, and the seabed buildings. The Keeper audited 51 items: 40 units and buildings and 11 systems. The Keeper proposes 12 changes: 10 UPGRADE or REWORK verdicts, one new air and sea research branch, and one cleanup of unused unlock flags. The Adversary contests 8 of the 10 verdicts and agrees with the 2 text fixes. The three changes that matter most are: (1) the air cost discount, which the Keeper calls a bug and the Adversary calls a nerf; (2) the air and sea research branch, which the Adversary says must give the player visible things, not stat bonuses; (3) deleting the unused unlock flags, which both seats agree on, but only in a set order.

## Top five (the Keeper and the Adversary both rank these first)

- [ ] **Air cost discount (`unitCost`, L4465-4466): REWORK**
  Aircraft cost more when the player builds a mix of airbases and heli-depots, and unfinished or captured buildings stop counting.
  - Change (Keeper): `facsFor` (L12163) counts only finished, uncaptured buildings, and the air discount counts Airbases and Heli-Depots separately. Today ten facilities hit the 22% floor, so a Falcon costs 59 IC (about 49 with Oil). This is a nerf, not a buff, so no enemy answer is needed. The Keeper points to Flak Belt and Thornback as the visible air answer.
  - **FALSE CLAIM** and **CONTESTED**: The "unfinished buildings" half does nothing. Construction sits in `G.sites` (L4540), and a building joins `G.buildings` only in `finishSite` (L4557). The split is a nerf of an advertised mechanic, and the Keeper gives no proof of a broken run. Alternative: if the President wants air less cheap, pick a new floor (for example 40%) on purpose, show the numbers, and name the enemy answer. Either way, fix the card text so it says which buildings count. The discount also cuts the Nanofortress Airship (about 154 IC), the Superhuman Cadre (about 15 IC) and the Combat Drone Squadron (about 51 IC).

- [ ] **Skyward and Abyssal research: REWORK**
  Air and sea get their own research branch, and four multipliers that nothing sets start doing something.
  - Change (Keeper): four new nodes. One gives air speed +25% (`airspd`), one gives naval range +30% (`navalrng`), one gives air cost -10% (`costAir`), one gives naval cost -10% (`costNaval`). These are buffs. The enemy answers are Flak Belt and Thornback for air, and Cataphract and Trench Landers for sea.
  - **CONTESTED**: Four flat stat bonuses are invisible to the player. The code already removed `massdrivers` and `voidengine` for this reason (comment at L4131). Each node should unlock something the player sees: a unit, a building or a rule. The cost cut also stacks on the discount floor, so a Falcon goes from 59 IC to about 53 IC. `ages` and this seat both claim `airspd` and `navalrng`, so one seat must own them. Delete the four hooks unless a node gives them a visible job.

- [ ] **Unused unlock flags (L4210): REMOVE, in order**
  Unit and building tags that say "req Naval Power" or "req Kinetic Weapons" go, and seven flags leave the start-up line.
  - Change (Keeper): delete `mobilize`, `metals`, `rocketry`, `navalpwr`, `avionics`, `orbital` and `kinetics` from L4210, and drop the matching "(req ...)" text. The Keeper missed `mobilize`; the Adversary added it.
  - **Adversary agrees, with an order of operations**: strip every `req:` field first (the 17 units, one building and the Mass-Driver Railway). Deleting the flags first hides all of them, because `reqMissing` (L12228) blocks anything whose flag is missing. The `avionics` flag is safe to delete today, since nothing reads it.

- [ ] **Ballistic Submarine "Deep" (`sub`, L3813): UPGRADE**
  The submarine gains a torpedo that hits ships and seabed threats, at the same 560 IC.
  - Change (Keeper): `weapon2: 'torpedo'`, 90 damage, 320 range, rate 3.0, with ground attack. Today its gun does 6 damage. Enemy answer: the Cataphract pack (L7684) targets ships first and hits subs at 0.4 times damage, and Hunters bite 40 per 1.2 s.
  - **CONTESTED**: No torpedo exists yet (a search finds none), so this is a new weapon with new art and sound, not a number change. It is about seven times the sub's damage output at the same price, with no named answer. The Keeper's depth-gate point is true (L5006), but every naval hull already passes it, so any destroyer already hits Hunters. Hunters bite seabed buildings first (`sbHunterTick`, L7721-7735). Alternative: a Hydrophone-linked sonar that reveals Hunters on the map. That is information, not power.

- [ ] **Hangar and harbour text (the Keeper's top 5): REWORK (text)**
  Cards tell the truth about hangar slots and the carrier's helicopter. No stats change in this bundle.
  - Change (Keeper): the Airship and Superhuman cards say they use an air command slot; the Carrier card lists its helicopter; the Sky Dock and Grand Arsenal text is fixed (see Housekeeping); the Shipyard card warns about water reach (see Naval AI).
  - **Adversary agrees with the text fixes and rejects the buffs hidden inside them**: `noHangar` on the Airship and Superhuman, and the Carrier wing going from 2 to 4. See those entries.

## The rest

- [ ] **Nanofortress Airship (`airship`, L3867): UPGRADE**
  The 700 IC flying fortress stops taking a hangar slot, so a Falcon can use that slot instead.
  - Change (Keeper): `noHangar: true`, read in `airUsed` (L4450) and the queue check (L5259). Weight stays 7. The Keeper calls this "no power change."
  - **CONTESTED**: Removing the slot from a 3,000 HP flyer is a buff, and the "no power change" claim is wrong. The slot is the brake. Alternative: keep the slot and say "uses 1 air command" on the card.

- [ ] **Superhuman Cadre (`superhuman`, L3905): KEEP**
  Nothing changes in play. The card will say the cadre uses one air command slot.
  - Change (Keeper): `noHangar: true`. The bio seat decides the rest of the unit.
  - **CONTESTED**: Same as the Airship. The hangar cap is the one brake on mass cadres (220 HP, 460 speed), and their upkeep is the other. Keep the slot and state it on the card.

- [ ] **Sentinel Carrier (`carrier`, L3826): UPGRADE**
  The free wing grows from two fighter flights to four, and the hull costs 480 IC instead of 380.
  - Change (Keeper): `carrierN` from 2 to 4, IC from 380 to 480, and the helicopter added to the description. Enemy answers named: the Cataphract frigates (L7684) and the Thornback flak carpet (L7747).
  - **CONTESTED**: Keep the helicopter text and reject the bigger wing. Each fighter flight is three bodies, so four flights is 12 free jets. Deck craft cost no IC, manpower, slot or upkeep and refill for free (`garr`, L4909; `CARRIER_RELAUNCH`, L5408). With ten shipyards the carrier falls to about 106 IC. The named enemies fire on any large force, not on carrier count. If the President wants a bigger carrier, price it against an enemy that hunts carriers.

- [ ] **Naval AI, ship water reach (L10211-10235): REWORK**
  The Shipyard card says how far its water reaches before the fleet is built.
  - Change (Keeper): a one-time build warning on the Shipyard card, with the reach in pixels. Later, a Canal terrain tool joins water bodies.
  - **CONTESTED**: A warning does not free a stranded fleet. Alternative: adopt the r1 canal design (the r1 naval paper, lines 74-84), or keep the AI as it is and fix only the text. Under the One-Button Law, a better option is that the Shipyard refuses to build in a pond under N pixels, with the reason on its card. No map digging.

- [ ] **Hydrophone Array (`hydrophone`, L4006): UPGRADE (the Keeper's top 4)**
  Hydrophone arrays keep adding warning time past the old 40-second cap, with a readout on the forecast marker.
  - Change (Keeper): keep +6 s per array. Replace the cap with lead = 40 + 20 x (1 - 0.9^(n-7)), up to about 60 s. Add a readout ("+N s from N arrays").
  - **FALSE CLAIM** and **CONTESTED**: `dfLead` (L7005) is `min(40, 10 + 6n)`, so the cap is reached at 5 arrays, not 7. Waves come every 22 to 32 s (L8339), so any lead above 32 s adds nothing. The soft cap does nothing. Alternative: no soft cap; change the card to "up to 32 seconds," and consider a standing readout. A readout already exists as a toast (`dfForecast`, L7006), so the "no readout" claim is only half true.

- [ ] **Era upgrades for air and sea (`UPGRADES`, L3927-3967): UPGRADE**
  Helicopters gain a Fusion-era hover variant, and the Falcon gains a Plasma-era variant with rocket pods and 25% more HP.
  - Change (Keeper): Falcon-P gets `microrkt` pods and +25% HP. The heli gets a Fusion `hover` variant.
  - **CONTESTED**: Reject the Falcon-P. It adds a splitting rocket pod and 25% HP to the unit the President called overpowered, breaks the rule at L3969 that missile units keep their missiles, and names no enemy answer. If a fighter era step is wanted, make it cosmetic or give it a cost. The Adversary does not contest the helicopter hover.

- [ ] **Chinook Transport (`helilift`, L3861): KEEP**
  Nothing changes. The Chinook keeps ferrying idle rear units to the front.
  - Change (Keeper): a `noFerry` flag in place of the HP test (L10045).
  - **FALSE CLAIM**: The "plasma Goliath at 300 HP, L3935" cite is wrong. L3935 is the Fusion amphibious entry. The ferry test uses base HP (comment at L5464), and capital hulls are already excluded at L10045. The `noFerry` flag adds a field and fixes nothing. Reject.

- [ ] **Warden Laser Interceptor (`pdjet`, L3829): REWORK**
  The "quickest climber" claim either goes, or the Warden gets a real climb rate.
  - Change (Keeper): `climb: 1.8` on the vertical ease, so the Warden reaches high targets first. Enemy answer: Flak Belt (L7680) would still delete its 38 HP.
  - **FALSE CLAIM** and **CONTESTED**: The vertical ease line is L10156, not L10150. Aircraft fire up but do not fly up: the v3.38.1 note (L603) says so, and the same line clamps height to `airTopY()` (L10158). A faster climb cannot win the race to a shared ceiling. The Warden is also not the most fragile unit: Kamikaze Drones have 22 HP (L3864) and Combat Drones 30 HP (L3863). Alternative: delete the "quickest climber" text.

- [ ] **Oil (`SR.oil`, L3785): KEEP**
  Nothing changes. Oil keeps cutting air and naval prices by 18%.
  - Change: none.
  - Adversary prosecutes it but does not overturn it: Oil is a flat price cut, the pattern the President flagged, and it makes the air cost problem larger (about 49 IC for a Falcon at ten facilities). Decide the air discount first, then look at Oil again.

- [ ] **Massed Air Rally (`AIR_RALLY_*`, L5450-5453): KEEP**
  Nothing changes. Jets spotting a far target wait at a staging point until five are there.
  - Change: none.
  - **CONTESTED**: A player with four jets sees them hang back with no reason. Alternative: a visible "staging" label, or a timer that releases a small group.

- [ ] **Evasion (`evadeT`, L10133-10138): KEEP**
  Nothing changes. A jet with no reachable target that took a hit runs for base.
  - Change: none.
  - **CONTESTED**: The player cannot see why jets leave a fight. Alternative: a visible label on an evading jet.

- [ ] **Overwatch Command Helicopter (`helicmd`, L3852): KEEP**
  Nothing changes. The +20% fire rate aura follows the front.
  - Change: none.
  - **CONTESTED**: The aura switches off while the helicopter is docked (`auraU`, L8110), with no message. Alternative: a visible aura ring, and a message when the aura stops.

- [ ] **OTEC Plant (`otec`, L4004): KEEP**
  Nothing changes in play. The "best deal" claim goes.
  - Change: none in play. If a card says "best IC per building for its price," cut it.
  - **FALSE CLAIM**: OTEC returns 9 / 170 = 0.053 IC/s per IC. Power Plant returns 7 / 120 = 0.058 and Current Turbine 3 / 55 = 0.055. OTEC wins only per building slot and on survivability (0.4 times damage).

- [ ] **Underground Airwing (`airwing`, L4083): KEEP**
  Nothing changes in play. The card stops claiming "half price per slot."
  - Change: card text only.
  - **FALSE CLAIM**: 115 IC for 3 slots is 38 IC per slot. A surface Airbase is 180 for 6, or 30 per slot. The Airwing is cheaper in total (about 64%) but dearer per slot. Its "about half a surface airbase" text is also wrong.

## Housekeeping (approve all with one tick)

- [ ] **Housekeeping: dead code, dead flags and false text**
  - Buster score key `ugairwing` (L9492) matches nothing. Change it to `airwing`.
  - `avionics` flag (L4210) is never read. Delete it now.
  - Sky Dock card (L4015) says "standing upkeep." The ships carry the upkeep, not the building. Remove the phrase.
  - Grand Arsenal card (L4021) says "No army cap," but the capital ships count toward the army cap (`deriveWeight`). Remove the phrase. (touches held: the army cap)
  - Hydrophone card says "up to 40 seconds." The usable ceiling is 32 seconds. Change the number.
  - Not in this bundle: `isMechanical` (L5173) is still called at L5271, so it is live. Leave it.

## Missed items (the Adversary found these; the Keeper never audited them)

- [ ] **Heli-Depots discount fixed-wing aircraft.** A rotor building cuts jet prices (`prod: 'air'`, L4013), and no card says so.
- [ ] **Aero Works and Underground Airwing give slots but no discount.** Aero Works (L4054) and the Underground Airwing (L4083) do not count toward the discount, and no card says so.
- [ ] **Naval discount is never audited.** `facsFor('naval')` counts only Shipyards, so ten Shipyards cut a Carrier to 22% of its price.
- [ ] **Fusion card is false.** "Aircraft gain a higher ceiling" (L4127) is wrong, because the air ceiling is fixed by `airTopY()`. The Ages seat owns the card; this seat should list it.
- [ ] **Wingmen are never stated.** A Falcon is three bodies per slot and per launch (L4591). The Carrier's "2 fighters" is six bodies.
- [ ] **Hunters ignore ships at first.** `sbHunterTick` (L7721-7735) bites seabed buildings before ships, so a fleet far from the plants is never bitten.
- [ ] **Rotor pool shrinks without a message.** Seven cities give 21 rotor slots (`CITY_ROTOR`, L4455). Losing a city shrinks the pool, and the player is not told.
