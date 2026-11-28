# Roster Audit: every unit and building, before art phase 2

Read from `title.html` (`UNIT_DEFS`, `UPGRADES`, `BUILD_DEFS`, `RESEARCH`, `ART`), the ROADMAP, and match reports 11 and 12. 57 player units, 69 buildings, 31 enemy kinds.

**Totals: 96 KEEP, 24 MERGE, 1 CUT, 5 REWORK** (units 45/8/1/3, buildings 51/16/0/2).

## What the two matches say

- **R12 (flawless win)** was 3,145 recruits: 1,568 Kamikaze Drones, 384 Hornets, 227 Falcons, 342 ships. **R11 (defeat)** was ground-heavy: 1,076 ground, 282 air, no ships.
- **Not fielded in either match: 32 of 57 units.** Most are research-gated and neither match took those doctrines (R11: 4 doctrines, R12: 9, none exotic). Silence there is not proof a unit is bad. Where I say MERGE or CUT it is because another unit already does the job, not because of the zero.
- **No space unit in either match** and no capital ship. Space last showed up in report 7, where the whole fleet died.
- The construction lists look capped (R11 shows 20 entries, R12 23), so a dash means "not listed", which can mean zero or just cut off.

**Legend.** Numbers are IC cost · HP · damage per shot · range. `start*` means the unlock is one of the five conventional nodes (Heavy Alloys, Rocketry, Kinetic Weapons, Naval Power, Orbital Ops) that are already unlocked at game start. Their tooltips still say "(req ...)", which is misleading. Fielded counts add up era re-arms (Plasma Infantry counts as Infantry, Hornet as Combat Drone, Squall-P as Destroyer). Art: **NEW** = redrawn in v4.11; **OK** = a real drawing, not yet reviewed against the new standard; **WEAK** = 9 or fewer lines of drawing code, or a borrowed sprite. Line counts are a proxy only; the designer's eye overrides them.

### 1. Units

**GROUND**

| Unit (art key) | Role | IC · HP · dmg · range | Unlock | R11 / R12 | Art | Verdict |
|---|---|---|---|---|---|---|
| Infantry (`inf`) | rifle squad, AT/AA trooper | 100 IC · 46 HP · 11 · 260 | start | 270 / 99 | NEW | **KEEP** — Backbone; fielded in both. |
| MBT Aegis (`tank`) | main tank | 120 · 110 · 40 · 300 | start | 117 / 29 | NEW | **KEEP** — Core line; plasma era re-arms it. |
| Heavy Goliath (`goliath`) | breakthrough tank | 230 · 230 · 70 · 320 | start* | 54 / 18 | NEW | **KEEP** — Heavy tier; absorbs Mammoth. |
| Mammoth Super-Heavy (`mammoth`) | bigger Goliath | 340 · 340 · 48 · 360 | Heavy Foundry | 0 / 0 | NEW | **MERGE (into Goliath)** — Same job as Goliath, +48% HP; never built. Foundry should upgrade Goliath. |
| AA Hailstorm (`aa`) | flak | 100 · 65 · 11 · 440 · ceil .64 | start | 162 / 41 | NEW | **KEEP** — Cheap volume AA. |
| SPG Thunder (`artillery`) | long artillery | 170 · 55 · 44 · 780 | start | 72 / 78 | NEW | **KEEP** — Fielded both; long-range anchor. |
| MLRS Tempest (`mlrs`) | rocket artillery | 190 · 50 · 9 · 720 | start* | 62 / 36 | NEW | **KEEP** — Absorbs Hydra. |
| Hydra Rocket Battery (`mlrs (shared)`) | rocket artillery | 210 · 70 · 8 · 820 | Missile Works | 52 / 0 | NEW (shared) | **MERGE (into MLRS)** — Same job, same art; Missile Works should upgrade MLRS. |
| SAM Aegis-AA (`sam`) | static missile AA | 220 · 55 · 30 · 620 · ceil .60 | start* | 110 / 51 | NEW | **KEEP** — Fielded heavily; static by design. |
| Railgun Lance (`railgun`) | any-altitude gun | 290 · 60 · 70 · 1000 · any alt | start* + Steel | 177 / 80 | NEW | **KEEP** — Top performer, only unit that hits everything. |
| Veteran Guard (`shock (shared)`) | elite infantry | 150 · 140 · 37 · 340 | Veterans' Hall | 0 / 7 | WEAK (shared) | **MERGE (into Infantry)** — An armoured Infantry with a building gate; make the Hall an Infantry upgrade. |
| Shock Troopers (`shock`) | bio assault infantry | 60 · 70 · 20 · 280 | Biotech | 0 / 0 | OK | **KEEP** — Start of the bio infantry line; absorbs Cyborg. |
| Cybernetic Legion (`cyborg`) | elite infantry | 200 · 230 · 66 · 400 | Transhumanism | 0 / 0 | OK | **MERGE (into Shock)** — Same slot as Shock one tier up; make it the Transhumanism re-arm. |
| Combat Androids (`android`) | machine infantry | 180 · 150 · 53 · 360 | Robotics | 0 / 0 | OK | **KEEP** — Machine line; no manpower. |
| Clone Battalion (`clone`) | cheap swarm infantry | 28 · 34 · 9 · 230 | Cloning | 0 / 0 | WEAK | **KEEP** — Volume fantasy at its purest; needs art. |
| Psi-Troopers (`psitrooper`) | anti-ordnance infantry | 150 · 90 · 44 · 520 · any alt | Psionics | 0 / 0 | OK | **KEEP** — Unique: plucks rods and busters. |
| Shapeshifters (`shifter`) | 'becomes anything' | 300 · 260 · 75 · 560 | Shapeshifters | 0 / 0 | WEAK | **REWORK** — Shoots plasma and does not change shape; the combo should do something. |
| Titan (`titan`) | bio superweapon | 760 · 1300 · 210 · 720 | Living Titans | 0 / 0 | OK | **KEEP** — Bio-tree headline. |
| Colossus Walker (`colossus`) | laser walker | 620 · 900 · 90 · 680 · ceil .67 | War Walkers | 0 / 0 | OK | **KEEP** — Lower walker tier; art also used by enemy Leviathan. |
| Telekinetic Pylon (`pylon`) | static psi turret | 560 · 300 · 154 · 1150 · any alt | Telekinesis | 0 / 0 | OK | **REWORK** — Speed 0 'unit' that is really a turret; make it a building. |

**CAPITAL (Grand Arsenal)**

| Unit (art key) | Role | IC · HP · dmg · range | Unlock | R11 / R12 | Art | Verdict |
|---|---|---|---|---|---|---|
| Land Dreadnought (`cap_landdread`) | rail siege hull | 1500 · 2400 · 210 · 1500 | Grand Arsenal | 0 / 0 | OK | **KEEP** — Ground rail capital. |
| War Colossus (`cap_colossus`) | plasma line fortress | 1750 · 2800 · 170 · 720 | Grand Arsenal | 0 / 0 | OK | **KEEP** — Biggest shield; distinct from Titan. |
| Mobile Command Fortress (`cap_fortress`) | aura / area denial | 1300 · 2200 · 19 · 580 | Grand Arsenal | 0 / 0 | OK | **KEEP** — Support capital; no other aura of this size. |
| Grand Battleship (`cap_battleship`) | rail shore bombardment | 1550 · 2100 · 165 · 1900 · any alt | Grand Arsenal | 0 / 0 | OK | **KEEP** — Outranges rods. |
| Super Carrier (`cap_carrier`) | 8-fighter flagship | 1700 · 2000 · 26 · 560 | Grand Arsenal | 0 / 0 | OK | **KEEP** — Top naval tier. |

**NAVAL (Shipyard)**

| Unit (art key) | Role | IC · HP · dmg · range | Unlock | R11 / R12 | Art | Verdict |
|---|---|---|---|---|---|---|
| Destroyer Squall (`warship`) | gun / AA escort | 200 · 180 · 24 · 560 | start | 0 / 210 | OK | **KEEP** — 210 fielded: the ship players mass. |
| Missile Cruiser (`cruiser`) | Aegis AA escort | 290 · 210 · 13 · 480 | start* | 0 / 37 | WEAK | **KEEP** — Fielded; name says missile but job is AA (rename Aegis Cruiser). |
| Arsenal Ship Leviathan (`battleship`) | missile saturation | 420 · 320 · 88 · 1400 | start* | 0 / 25 | WEAK | **KEEP** — Longest reach; name clashes with enemy Leviathan. |
| Railgun Battlecruiser Tempest (`battlecruiser`) | rail ship | 460 · 300 · 90 · 1400 · any alt | start* | 0 / 35 | OK | **KEEP** — Fielded; name clashes with MLRS Tempest. |
| Carrier Sentinel (`carrier`) | 2-fighter airbase | 380 · 360 · 18 · 520 | start | 0 / 35 | OK | **KEEP** — Fielded. |

**AIR (Airbase / Heli-Depot)**

| Unit (art key) | Role | IC · HP · dmg · range | Unlock | R11 / R12 | Art | Verdict |
|---|---|---|---|---|---|---|
| 6th-Gen Fighter Falcon (`fighter`) | multirole fighter flight | 270 · 55 · 31 · 700 | start | 92 / 227 | OK | **KEEP** — Most-fielded real aircraft. |
| Strike Jet Warthog (`warthog`) | close air support | 170 · 70 · 48 · 460 | start | 36 / 1 | OK | **KEEP** — Cheap CAS; microrocket re-arm. |
| Laser Interceptor Warden (`pdjet`) | fast laser AA jet | 190 · 38 · 14 · 640 | Directed Energy | 66 / 36 | OK | **KEEP** — Fielded both; second interceptor but laser, no ammo. |
| Laser Plane Solaris (`laserjet`) | slow laser gunship | 240 · 80 · 30 · 720 | Directed Energy / Aero Works | 45 / 1 | OK | **KEEP** — Fielded R11. |
| Lancer Heavy Bomber (`lancer`) | carpet bomber | 280 · 90 · 60 · 500 | Aero Works | 22 / 0 | OK | **KEEP** — Only heavy bomber. |
| Attack Heli Kite (`heli`) | low CAS helicopter | 120 · 95 · 44 · 430 · ceil .78 | start | 9 / 78 | OK | **KEEP** — Fielded both; microrocket Kite. |
| Scout Heli Kestrel (`heliscout`) | anti-air heli | 110 · 70 · 35 · 470 | start | 9 / 0 | OK | **MERGE (into Kite)** — Falcon, Warden and AA already hunt aircraft; Kite takes the role. |
| Command Heli Overwatch (`heliscout (shared)`) | aura support | 170 · 85 · 13 · 260 | start | 3 / 69 | OK (shared) | **KEEP** — 69 fielded in R12: the aura is wanted. Needs own art. |
| Heavy Gunship Mastodon (`heligunship`) | heavy rocket heli | 340 · 380 · 88 · 480 | start | 0 / 0 | OK | **KEEP** — Distinct heavy tier; unseen yet. Needs a push. |
| Transport Heli Chinook (`heligunship (shared)`) | carries idle ground units | 160 · 160 · 7 · 200 | start | 0 / 0 | OK (shared) | **CUT** — Rail Hub already redeploys idle troops; reuses Mastodon art; never fielded. |
| Combat Drone Squadron (`cdrone`) | 3-drone swarm; Hornet in Fusion | 230 · 30 · 26 · 460 | Automation | 0 / 384 (Hornet) | WEAK | **KEEP** — Fusion Hornet: 384 in R12; art is tiny. |
| Kamikaze Drones (`kdrone`) | suicide swarm | 60 · 22 · 30 · 420 | Automation | 0 / 1568 | WEAK | **KEEP** — The R12 flawless win: half of 3,145 recruits. |
| Superhuman Cadre (`superhuman`) | flying demigod | 70 · 220 · 40 · 600 | Superhumans | 0 / 0 | OK | **KEEP** — Costs stability by design. |
| Nanofortress Airship (`airship`) | flying fortress | 700 · 3000 · 242 · 760 · ceil .7 | Sky Fortresses | 0 / 0 | OK | **MERGE (into Sky Dock line)** — Out-stats every Sky Dock ship for less IC, built at a plain Airbase; same art as enemy Hive. |

**SKY CAPITALS (Sky Dock)**

| Unit (art key) | Role | IC · HP · dmg · range | Unlock | R11 / R12 | Art | Verdict |
|---|---|---|---|---|---|---|
| Sky Patrol Ship (`skypatrol`) | light picket | 300 · 800 · 62 · 560 | Sky Fortresses | 0 / 0 | OK | **MERGE (into Sky Destroyer)** — Two escort sky ships; one tier is enough. |
| Sky Destroyer (`skydestroyer`) | escort sky ship | 460 · 1400 · 75 · 640 | Sky Fortresses | 0 / 0 | OK | **KEEP** — Escort tier (report 8 built 138 sky ships). |
| Sky Missile Cruiser (`skycruiser`) | standoff missiles | 640 · 1900 · 198 · 1200 | Sky Fortresses | 0 / 0 | OK | **KEEP** — Missile artillery. |
| Sky Railgun Ship (`skyrailgun`) | rail artillery | 820 · 2600 · 320 · 1700 | Sky Fortresses | 0 / 0 | OK | **KEEP** — Heaviest hitter. |
| Nanoforge Carrier (`nanoforge`) | flagship carrier | 1050 · 2400 · 132 · 520 | Sky Fortresses | 0 / 0 | OK | **KEEP** — 26 built in report 8. |

**SPACE (Space Center / Station)**

| Unit (art key) | Role | IC · HP · dmg · range | Unlock | R11 / R12 | Art | Verdict |
|---|---|---|---|---|---|---|
| Laser Sat Halo (`satlaser`) | orbital laser | 320 · 50 · 22 · 1200 | start* | 0 / 0 | WEAK | **KEEP** — Orbital anti-air. Art shared with enemy Laser Sat. |
| Missile Sat Volley (`missilesat`) | orbital missiles | 300 · 45 · 30 · 1100 | start* | 0 / 0 | WEAK | **REWORK** — No role Halo and Falcon don't have; make it anti-ship. |
| Tungsten Rods Zeus (`rods`) | orbital ground bombard | 370 · 40 · 95 · 1300 | start* | 0 / 0 | WEAK | **KEEP** — Ground bombardment; 1-line art, also the enemy Rail Sat. |
| Orbital Frigate (`spacefrig`) | orbital beam escort | 200 · 60 · 18 · 1000 | start* | 0 / 0 | WEAK | **MERGE (into Corsair)** — Same hunter job as Corsair. |
| Orbital Gunboat Corsair (`ogunboat`) | orbital warship | 340 · 110 · 48 · 1050 | start* | 0 / 0 | WEAK | **KEEP** — Orbital warship; absorbs Frigate. |
| Orbital Picket Warden-S (`opicket`) | anti-ordnance sat | 360 · 70 · 120 · 1150 | start* | 0 / 0 | WEAK | **KEEP** — Only orbital defence vs rods; name clashes with Warden. |
| Orbital Strike Fighter (`ostrike`) | space fighter | 220 · 55 · 62 · 1100 | Space Station | 0 / 0 | WEAK | **KEEP** — Fills fighter slot in orbit. |
| Antimatter Dreadnought (`dreadnought`) | one-shot orbital lance | 820 · 600 · 300 · 1400 | Antimatter | 0 / 0 | OK | **KEEP** — Space superweapon; art also used by enemy Annihilator. |

### 2. Buildings

**ECON**

| Building | IC | Unlock | R11 / R12 built | Verdict |
|---|---|---|---|---|
| Power Plant | 120 | start | 15 / 12 | **KEEP** — +7 IC. |
| Housing Block | 100 | start | 24 / 45 | **KEEP** — Most-built building in R12. |
| Comms Tower | 130 | start | 1 / 1 | **MERGE (into Propaganda)** — Same job: stability cap. |
| Propaganda Bureau | 140 | start | 2 / 2 | **KEEP** — Absorbs Comms. |
| Extractor | 90 | start | 8 / 8 | **KEEP** — Resource claim. |
| Industrial Combine | 300 | start | – / – | **REWORK** — A bigger Power Plant nobody built; give it a reason. |

**PRODUCTION**

| Building | IC | Unlock | R11 / R12 built | Verdict |
|---|---|---|---|---|
| Factory | 160 | start | 21 / – | **KEEP** — Ground production. |
| Barracks | 70 | start | – / – | **KEEP** — Cheap garrison. |
| Shipyard | 180 | start | – / 31 | **KEEP** — Naval production. |
| Airbase | 180 | start | 27 / 19 | **KEEP** — +6 air command. |
| Heli-Depot | 140 | start | – / 9 | **KEEP** — Rotor command. |
| Space Center | 280 | start | – / – | **KEEP** — Space production. |
| Sky Dock | 440 | Sky Fortresses | – / – | **KEEP** — Sky capital yard. |
| Grand Arsenal | 450 | War Walkers | – / – | **KEEP** — Capital yard. |
| Autonomous Plant | 260 | Nanotech | – / – | **MERGE (with Battle-Droid Foundry)** — Two self-producing mech plants. |

**DEFENCE**

| Building | IC | Unlock | R11 / R12 built | Verdict |
|---|---|---|---|---|
| Bunker | 110 | start | 19 / – | **KEEP** — Garrisoned auto-gun. |
| CIWS Sentry | 130 | start | 26 / – | **KEEP** — Anti-ordnance. |
| SAM Battery | 200 | start | 15 / – | **KEEP** — Static AA. |
| Radar | 100 | start | 15 / – | **KEEP** — Range aura. |
| Missile Silo | 420 | start | 20 / 40 | **KEEP** — Strike button; strike rework pending. |
| Aegis Battery | 200 | Point Defense | – / 27 | **KEEP** — Fielded R12. |
| Microrocket Battery | 240 | Microrockets | – / 11 | **KEEP** — Anti-swarm. |
| Anti-Missile Interceptor | 500 | start | 43 / 7 | **KEEP** — Most-built defence R11; name clashes with Falcon. |
| Shield Generator | 320 | Deflector Shields | – / 34 | **KEEP** — 34 in R12. |
| Particle Cannon | 440 | Particle Beams | – / – | **KEEP** — Any-altitude gun. |
| Orbital Gun | 460 | Orbital Command | – / – | **KEEP** — Absorbs Mass-Driver. |
| Mass-Driver Railway | 360 | start* | – / – | **MERGE (into Orbital Gun)** — Second giant orbit gun. |
| Laser Tower | 150 | Directed Energy | 32 / – | **KEEP** — Cheap laser. |
| Plasma Turret | 220 | Plasma Weapons | 8 / – | **KEEP** — Plasma defence. |
| Nanite Turret | 170 | Nanotech | – / – | **MERGE (into Nanite Foundry)** — Foundry fires the same rounds. |
| Ammunition Depot | 160 | start | 33 / – | **KEEP** — +25% fire-rate aura. |
| War Academy | 260 | start | – / – | **MERGE (into Ammo Depot)** — Second damage aura. |
| Field Hospital | 150 | start | – / – | **KEEP** — Cheap heal aura. |
| Logistics Hub | 220 | start | – / – | **KEEP** — -18% upkeep; R12 paid 99,723 IC upkeep without one. |
| Nanite Foundry | 300 | Nanotech | – / – | **KEEP** — Repair plus nanite rounds. |
| Rotary Cannon Works | 240 | start | 1 / 1 | **KEEP** — City defence tier 1. |
| Plasma Bastion Works | 360 | Plasma Weapons | – / – | **KEEP** — City defence tier 2. |

**INFRASTRUCTURE / GARRISON**

| Building | IC | Unlock | R11 / R12 built | Verdict |
|---|---|---|---|---|
| Rail Hub | 220 | start | – / – | **KEEP** — Auto-redeploy; replaces Chinook. |
| Garrison Stockpile | 140 | start | – / 10 | **KEEP** — Garrison budget. |
| Garrison Factory | 200 | start | – / – | **MERGE (into Stockpile)** — Garrison cluster is five buildings. |
| Mobilization Hub | 110 | start | – / – | **MERGE (into Stockpile)** — Fill speed only. |
| Fortress HQ | 300 | start | – / – | **MERGE (into Stockpile)** — Same: budget plus fill. |
| Missile Works | 200 | start | 6 / – | **REWORK** — Unlocks Hydra, which is merging; make it upgrade MLRS. |
| Heavy Foundry | 260 | start | – / – | **KEEP** — Absorbs Armor Plate Mill. |
| Armor Plate Mill | 220 | start | – / – | **MERGE (into Heavy Foundry)** — Alloy plus a Goliath guard: the Foundry's job. |
| Aero Works | 240 | start | – / – | **KEEP** — Unlocks Lancer; absorbs Avionics. |
| Avionics Works | 210 | start | – / 3 | **MERGE (into Aero Works)** — Airbase SAM guard. |
| Veterans' Hall | 190 | start | – / 1 | **MERGE (into Barracks)** — Goes with Veteran Guard. |
| Research Lab | 170 | start | 7 / 8 | **KEEP** — Research speed. |

**SPECIAL / TECH**

| Building | IC | Unlock | R11 / R12 built | Verdict |
|---|---|---|---|---|
| Psionic Relay | 180 | Psionic Studies | – / – | **KEEP** — Gates Telekinesis. |
| Cloning Facility | 220 | Cloning | – / – | **KEEP** — Clone discount. |
| Deep-Ore Excavator | 360 | Space Age | – / 1 | **KEEP** — IC boost. |
| Gene Facility | 200 | Biotech | – / – | **KEEP** — Bio quality. |
| Uranium Enrichment | 260 | start | 2 / 6 | **KEEP** — Strike gate; warhead stockpile later. |
| Automated Assembly Line | 240 | Automation | – / 4 | **KEEP** — Drone speed-up. |
| Data Center | 280 | Automation | – / – | **KEEP** — Free drones; research speed. |
| Antimatter Extractor | 360 | Antimatter | – / – | **KEEP** — Fragile by design. |
| Battle-Droid Foundry | 320 | Robotics | – / – | **MERGE (with Autonomous Plant)** — See above. |
| Space Station | 440 | Space Age | – / – | **KEEP** — Orbital yard. |
| Munition Factory | 220 | start | – / 8 | **KEEP** — -8% unit cost; ammo hub for strike rework. |
| Superconductor Facility | 260 | Directed Energy | – / 9 | **KEEP** — -30% high-tech cost. |
| Mantle Forge | 320 | Automation | – / – | **KEEP** — Mech discount. |
| Underground Airwing | 115 | start | – / – | **MERGE (into Airbase)** — Same job; let Airbase auto-bury. |
| Tractor Beam | 320 | Telekinesis | – / – | **KEEP** — Unique anti-orbit. |

**ALLIED**

| Building | IC | Unlock | R11 / R12 built | Verdict |
|---|---|---|---|---|
| Military Base | 380 | start | – / – | **KEEP** — Faster Allied clock; absorbs the other three. |
| Heavy Port | 420 | start | – / – | **KEEP** — Extra Allied ship (coastal). |
| Allied Air Foundry | 420 | start | – / – | **MERGE (into Military Base)** — Extra Allied bomber. |
| Allied AA Depot | 300 | start | – / – | **MERGE (into Military Base)** — Extra Allied AA. |
| Allied Armory | 380 | start | – / – | **MERGE (into Military Base)** — Extra Allied tanks. |

Building art lives in a separate table (`BART`) and was not touched in v4.11. It has no NEW buildings. Six buildings have no drawing at all and fall back to the Factory silhouette: Heli-Depot, Garrison Stockpile, Garrison Factory, Mobilization Hub, Armor Plate Mill, Avionics Works.

## 3. Oddities

1. **Dead art for ships and launchers that used to be buildings.** `BART` still draws Mobile Launcher, Arsenal Ship, Ballistic Sub, Dock, Conyard, MG/Flak/Art nests, but none exist in `BUILD_DEFS` now. CLAUDE.md still lists Mobile Launcher, Arsenal Ship and Ballistic Sub as buildings. The only strike source is the Silo; the planned units version is in the strike rework.
2. **Two units with one job (merges above):** Goliath/Mammoth (plus Armor Plate Mill and Heavy Foundry both making a Goliath guard); MLRS/Hydra; Infantry/Veteran Guard; Shock/Cyborg; Sky Patrol/Sky Destroyer; Frigate/Corsair; Comms/Propaganda; Orbital Gun/Mass-Driver; Nanite Turret/Nanite Foundry; Autonomous Plant/Battle-Droid Foundry; Underground Airwing/Airbase; Chinook/Rail Hub; five Allied buildings for one reinforcement clock.
3. **The Nanofortress Airship breaks the Sky Dock ladder.** 700 IC for 3,000 HP and 242 damage, built at a plain Airbase. Every Sky Dock ship (460 to 1,050 IC) is worse per IC, and the Sky Dock costs 440 on top. Its sprite is also the enemy Skyfortress "Hive".
4. **Name clashes.** Tempest: MLRS and Railgun Battlecruiser. Leviathan: Arsenal Ship, Super Carrier (player) and Land Leviathan (enemy). Warden: Laser Interceptor and Orbital Picket "Warden-S". Aegis: MBT, SAM, Aegis Battery, and the plasma MBT called "Plasma Pelter Aegis-P". Interceptor: the Falcon's role, the Laser Interceptor, the Anti-Missile Interceptor building, and the enemy Interceptor. Both the MBT and the SPG become a "Plasma Pelter", which is also an enemy kind (Pelter Artillery). "Missile Cruiser" is an air-defence ship. "Landed Armor" and "Walker Infantry" (enemy) are the player's tank and Combat Android sprites.
5. **Enemy kinds borrow player sprites** (and Veteran Guard, Command Heli and Chinook borrow other units' sprites): Landed Armor = `tank`, Walker Infantry = `android`, Hive = `airship`, Leviathan = `colossus`, Annihilator = `dreadnought`, Rail Sat = `rods` (a 1-line sprite, 92 kills across both reports), Laser Sat = `satlaser`, Hijacker = Interceptor, Support Ship = Shield Generator, Decoy and Shockwave Pod = Bomb Pod. Redrawing a player sprite changes the enemy too, and tinting is the only thing telling them apart.
6. **Orphan art with no unit:** `scout` (Lynx, redrawn NEW in v4.11, no unit uses it), `constructor`, `gunship` (the old player gunship; the enemy uses `egunship`), `stealthjet` (Wraith), `mech`. Either bring the Lynx back as a cheap recon vehicle or stop redrawing it.
7. **Era upgrades that change names, not roles.** Plasma re-arms (Infantry, MBT, Goliath, Rotator, SPG, Squall, Sky Patrol/Destroyer), Hornet and the three Microrocket aircraft only change numbers and a name. Sprites change only for ground plasma (new `_p` keys). Hornet, Squall-P, Microrocket Warthog, Lancer and Kite keep the base sprite, so the era is invisible on the unit that R12 fielded most (384 Hornets). Fusion's amphibious tier changes nothing visible either.
8. **Dead gating text:** many tooltips say "(req Heavy Alloys / Rocketry / Kinetic Weapons / Naval Power / Orbital Ops)". None of those exist as research nodes now. All are unlocked at start.
9. **Unreachable?** Nothing is truly unreachable. Combat Androids, Psi-Troopers, Shapeshifters and the capital ships just need research or buildings that neither match took.

## 4. Gaps

- **No engineer or repair unit.** `constructor` art exists; healing is only the Field Hospital and Nanite Foundry.
- **No submarine or mine-layer.** The Ballistic Sub was deleted, so the sea has no hidden threat to answer.
- **No cheap fast recon unit.** Lynx art is orphaned and nothing spots for artillery.
- **No mobile missile-defence unit.** Anti-ordnance is all buildings, plus the orbital Picket and Psi-Troopers.
- **No ground-launched strike unit** (TEL), which the strike rework wants to add.

## 5. Art phase 2 order

Rank = how many appear in big battles (R11 + R12 fielded) times how weak the sprite is. At zoom 1 units are 10 to 35 px, so silhouette and role colour matter more than detail.

**Player, in order:**

| # | Unit(s) | Seen | Why |
|---|---|---|---|
| 1 | Kamikaze Drones (`kdrone`) | 1,568 | 8 lines; the biggest crowd in the best match. Needs a swarm read, not a single plane. |
| 2 | Combat Drones / Hornet (`cdrone`) | 384 | 11 lines; Hornet should look different from the base drone. |
| 3 | Naval set: Destroyer (`warship`), Cruiser, Arsenal Ship, Battlecruiser, Carrier | 342 | 12 to 19 lines each; one family redraw. Cruiser and Arsenal Ship are the weakest. |
| 4 | Helicopters: Kite, Overwatch (own sprite), Mastodon | 168 | Overwatch borrows Kestrel's sprite. |
| 5 | Air line: Falcon, Warden, Solaris, Warthog, Lancer | 526 | 12 to 27 lines, already decent; polish after the above. |
| 6 | Clone, Shifter, Shock, Cyborg, Android | 0 so far | WEAK or middling; draw when someone researches them. |
| 7 | Space (Halo, Volley, Zeus, Frigate, Corsair, Picket, OSF) | 0 | All 7 lines or fewer and zero fielded in both matches. Last, unless space returns in play. |

Ground (the NEW set) is done. Sky capitals and Grand Arsenal hulls (13 to 29 lines) can wait.

**Enemy art.** Every enemy sprite is 6 to 10 lines, against 20+ for the new player air. Order by kills in R11 + R12:

1. **Rail Sat and Laser Sat** (92 kills each): give them their own sprites, `rods` is a 1-line shared bar.
2. **Interceptor** (267, plus Hijacker 35 on the same sprite): 7 lines.
3. **Escort Fighter** (195): 8 lines.
4. **Drone** (134), **Bomb Pod** (83, 1 line, shared with Decoy and Shockwave): swarm sprites, same family as player drones.
5. **Raider** (101), **Pelter** (81, 6 lines), **Strike Wing** (80), **Frigate** (71), **Gunship** (60, 8 lines), **Shield Generator** (40, shared with Support Ship), **Bomber** (41, 7 lines).
6. **Landed Armor and Walker Infantry** (294 and 198): they use the player tank and android, so they get the new tank for free but the android is only 12 lines. Give Walker Infantry its own enemy sprite.
7. Bosses (Hive, Leviathan, Annihilator, Bombarder, Flagship) are seen few at a time. Give Hive, Leviathan and Annihilator their own sprites so they stop being a tinted player unit.

**Buildings (last):** by construction counts, Housing Block (69), Missile Silo (60), Anti-Missile Interceptor (50), Shield Generator (34), Ammunition Depot (33), Laser Tower (32), Shipyard (31), Airbase (46), Aegis Battery (27), CIWS (26). First give the six fallback buildings their own drawings and delete the ten dead `BART` entries.
