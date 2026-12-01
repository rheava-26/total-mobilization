# Bureau of Electronic Warfare: Signals Paper

I have listened to the Autofleet for a long time. It falls out of orbit trusting three things: its scans, its datalinks and its decoys. It scans your grid every 45 seconds (`scanEnemyIntel`, line 7227) and reads your heaviest element. It reads your damage mix and your air, strike and aura counts (`fearAxes`, 7547). It answers with whatever it thinks you are. The fleet is a machine that believes its own sensors. Today you have no way to lie to it. Your only EW is one player EMP strike (`detonatePlayerEmp`, 9657). The enemy fields a jammer and a hijacker against you (lines 7078 and 7091). I want a branch that makes the Autofleet's own senses the weapon, scaling with how much signal infrastructure you build. Five nodes follow, each with a big specialised payoff and a named enemy answer.

**Branch structure.** One branch, `ew`, called SIGNALS. Root: **Signals Intelligence**. Two arms: DENY (Spoofing, then Cold Iron) and SEE (Counter-Battery, then Datalink Exploit). Real science first, SCI-FI labelled. No node is dangerous research. This is a quiet war, so stability is untouched.

---

## 1. SIGINT Net (root node and branch structure)
*Radars finally listen: every Radar and Antenna Array you own feeds one national signals picture that reads the Autofleet's plan.*

**Player sees and does:** Researching it adds a SIGINT meter to the Alarm Panel. It shows the fleet's current intent, its next Fear investment and its next drop forecast. You build Radars as you already do. Each one adds resolution.

**Mechanic and numbers:**
- Meter resolution scales with Radar count (diminishing in what it reveals, not in what it costs).
- 4 radars: next Fear investment named 30 s ahead.
- 12 radars: the target zone of the next skyfall is painted on the map.
- 33 radars: the 45 s `scanEnemyIntel` cycle is visible live, with the dominant element it is about to read.
- Every Radar also gains +15% detection range against stealth and re-entry hulls.
- All later nodes in the branch read this meter and get stronger with it.

**Enemy answer:** The fleet sends **Radar-Hunter missiles**. They are small anti-radiation drones that home on emitting Radars. They count as a Fear axis, `norm.sigint = radars / 20`. A buried Radar (the Rail Hub rule) is immune but sees at half range.

**Research gate and attachment:** Cost ~120 influence, requires `info` (the root era). Branch root in the Automation neighbourhood. Needs a Radar standing (`bReq`).

**Science:** Real. Signals intelligence and electronic order of battle.

**Code hooks:** `scanEnemyIntel` (7227), `fearAxes` (7547), `radarBoost` (10451).

**Size/Tier:** M, TM1. The Alarm Panel and Fear plumbing exist already.

**Why it's fun:** You stop being surprised by the thing that has been surprising you all game.

---

## 2. Spoofed Scans (the lie)
*Feed the fleet's 45-second read a false picture of your army, and choose which Fear answer it wastes its investment on.*

**Player sees and does:** A Spoof Beacon building (small, cheap, emits a false signature). One standing choice, set once: "Pose as: AIR / ROBOTIC / HEAVY / NAVAL." The Alarm Panel shows "Fleet reads: AIR (spoofed)". Nothing is steered per unit.

**Mechanic and numbers:**
- Each beacon adds +3 phantom elements to the composition count that `scanEnemyIntel` sees. It also adds +1.5 phantom fear points to the chosen `fearAxes` axis.
- Volume scaling: 20 beacons let you outvote a small real force. 100 beacons make the fleet read you as whatever you pick, whatever you actually field.
- Payoff: the fleet's adaptive counters (hijackers on robotic mass via `counterBias`, Flak Belts on air, Cataphracts on ships) target the wrong thing. A real robotic swarm posing as HEAVY is never ECM-hijacked, because `hijackMul` stays 1.
- Phantoms cost 6 IC each; the beacon is 40 IC, +0.2 IC/s upkeep (income, never bank).

**Enemy answer:** After three consecutive mis-reads the fleet builds **Ground-Truth Probes** (a Fear investment): physical scout hulls that fly over the grid and resolve the real mix. Each probe kills the spoof in a 600 px radius until shot down. They are fragile (60 HP), so the fight becomes protecting your lie. A Fear-4 fleet fields a Probe Escort Screen.

**Research gate and attachment:** ~170 influence, requires SIGINT Net. Unlocks the Spoof Beacon.

**Science:** Real. Deception: DRFM and false-target generation, order-of-battle spoofing. The phantom count is a game abstraction.

**Code hooks:** `scanEnemyIntel` (7227), `counterBias` (6983), `fearAxes` (7547).

**Size/Tier:** M, TM1.

**Why it's fun:** Making the fleet waste its best counter on a fake army is the signals chief's dream, and it scales by building more of the cheap box.

---

## 3. Cold Iron (deny the targeting)
*A wide jamming dome that makes enemy missiles and bunker-busters lose lock. Your jammers are the fleet's own trick turned round.*

**Player sees and does:** Build Jammer Masts. Each projects a visible dome. Inside it, enemy homing weapons fly dumb, enemy sensor range is halved, and the Autofleet's carried antimatter EMP warheads (`detonateEmpBurst`) detonate early on a false fuse.

**Mechanic and numbers:**
- Mast radius 420 px, stacks by coverage (overlap gives no extra strength, but a line of masts becomes a corridor).
- Enemy homing missiles inside: lose lock exactly as your own do in `jammed()`. Enemy fire rate x0.8 for sensor-guided hulls.
- The screening bunker-busters of Phase 1 land +250 px off target in a dome, which is the big payoff against the opening barrage.
- Hits to `empMul` zone effect: a Jammer Mast gives the same resistance as a Data Center (`m = .85`) to its dome.
- 150 IC, 2 IC/s upkeep.

**Enemy answer:** **Home-on-Jam Whistlers**: a Fear investment (axis `norm.jam = masts / 10`). They are drones that treat the jam as a beacon and dive straight at the strongest mast. They are cheap but fast (spd 340). Mast clusters need AA cover, which is a real cost. Un-jammed guided bunker-busters also come back as unguided saturation.

**Research gate and attachment:** ~210 influence, requires SIGINT Net plus `pointdefense`. Mast unlocked on the Defense side.

**Science:** Real. Noise and barrage jamming, home-on-jam seekers.

**Code hooks:** `jammed` (5623), `empMul` (7393), `detonateEmpBurst` (7355).

**Size/Tier:** M, TM1. Mirror `jammed()` for the enemy side.

**Why it's fun:** Watching the opening bombardment scatter harmlessly into the desert is the best first minute you can buy.

---

## 4. Counter-Battery (see the shooter)
*Every enemy artillery, bomber or orbital round gives away its origin, and your long guns shoot back at it automatically.*

**Player sees and does:** Counter-Battery Radar, a Radar upgrade that is one standing building. When an enemy fires a ballistic round (pelter, earthbreaker, bombarder bolt, Bulwark nuke), a red line traces back to the firing hull. Your artillery and railguns in range prefer that hull next, with no clicking.

**Mechanic and numbers:**
- Detection of a shell in flight: 1.2 s for the first radar, each extra radar within 800 px cuts 8% off the time (to a floor of 0.3 s).
- Tagged enemies take +60% damage from your artillery and +100% from railguns and Long Gun shells for 8 s. This is a huge bonus against the right target, not general power.
- The enemy's own bunker-buster salvos can be intercepted pre-impact by any AA, since their origin is known.

**Enemy answer:** **Shoot-and-Scoot hulls**: pelters and earthbreakers relocate after every salvo, and Smoke-and-Decoy launchers pop a false launch signature (a Fear investment at artillery volume). Tag time is wasted on a decoy on a miss, so you want more radars.

**Research gate and attachment:** ~260 influence, requires SIGINT Net plus `directedenergy` (the signal processing). Radar variant building.

**Science:** Real. Weapon-locating radar (AN/TPQ-36 style).

**Code hooks:** `acquireEnemy` / `updProj` projectile path (around 11213), `radarBoost` (10451).

**Size/Tier:** L, TM1. Needs a projectile-origin tag. The rest is existing damage mods.

**Why it's fun:** The big enemy gun fires once and the next thing you hear is the Long Gun answering.

---

## 5. Datalink Exploit (break the re-entry net)
*The fleet's drop is coordinated over a datalink. Cut it and a falling wave loses coordination: it scatters, drifts and lands where you chose.*

**Player sees and does:** A Datalink Cutter, an expensive tall mast that charges a pulse timed to the drop forecast. During re-entry, a hostile wave inside its umbrella loses its formation. The player sees ordered descent turn into scattered drift on the map.

**Mechanic and numbers:**
- Hulls in re-entry inside the dome: landing x randomised by +/-500 px, descent speed -30%. This stretches the window your high-reach guns get on them.
- Hijackers and jammers inside the dome lose their fields while the cut holds. The hijacker's stand-off AI (line 10917) stalls, so your swarms are safe.
- Stacking: more cutters widen the umbrella. Cutters cost 520 IC and 6 IC/s, and the pulse is 25 s cooldown, automatic (the One-Button Law).
- The cut costs nothing per shot and there is no bank drain.

**Enemy answer:** **Hardened Squads**: after two cut-ups the fleet drops a **Datalink Relay Hull** early in each wave, a hull that carries its own link and negates the cut in 700 px. Kill it first. Fear tracks cutter count as `norm.cut = cutters / 6`. Late waves carry autonomous fallback and are only 50% affected.

**Research gate and attachment:** ~330 influence, requires Spoofed Scans and Cold Iron (combo node), plus `spaceage` (it needs orbital geometry).

**Science:** Part real (datalink jamming and cyber-effects on tactical networks), part SCI-FI (jamming a planetary re-entry swarm). Internal logic: the fleet is a machine and its drop is a synchronised network.

**Code hooks:** `phase3Skyfall` / `doSkyfall` (landing-x logic), the `e.reentry` branch (10768), `updateInvPhases` (7811).

**Size/Tier:** L, TM2 for the re-entry formation model. A cheaper TM1 version only shifts landing x.

**Why it's fun:** You are no longer bracing for the landing: you are choosing where it falls.

---

## Hot take
**Make the Fear panel itself the battlefield.** The Autofleet is the only enemy in the genre that scans you, so let a late node, Doctrine Poisoning, make it fear the wrong things. At 100 or more beacons, the fleet commits its whole Fear budget to a wall you never built. Then the player removes the spoof and the fleet stands unprepared for the real force for a full 45-second window. A signals war is won in the read, not the fire.
