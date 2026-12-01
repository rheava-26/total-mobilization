# Drone Wing: machines do not get trained, they get code

*Seat: `drone-wing`. All line numbers are in `title.html`.*

The President's sheet says "drones need pilots, or need code you can defend." I pick code, and I think the pilot half is a trap. A pilot school for drones is a second Barracks with a different skin, and every pilot is one more body that needs a seat, a name and a place in a queue. The real fantasy of machines is that they scale with money and not with people. So my paper says machines never get crews. They get **Fleet Code**, which is a standing resource that Data Centers produce, and the enemy's hijacker finally has a real job: taking that code away.

## The design: Fleet Code

**What exists today.** Data Centers (4115) give `droneNoMp` (5418, drones cost 0 manpower) and `resSpd`. Drone swarms are one `G.units` entry holding up to 48 bodies (cfg at 4747, ring layout at 4844). The hijacker jams a caught swarm and steals up to 15% of its bodies, at most 6, every 6 seconds (`updSwarmSupport`, 11418-11438). The Data Center also resists EMP blackouts (7561). Nothing connects these. A Data Center is a good building with no reason to build twenty.

**The rule.** Every machine unit (the `drone`, `mech` and `elec` families at 4031, plus androids at 3908) already counts as a weight (`unitWeight`, 4588). Add a global **Code Load**: the sum of those machine weights. Each Data Center adds 60 **Code Capacity**, about 500 swarm bodies. The ratio is **Coverage** = capacity / load.

**What the player sees and does.** The player does nothing new. One HUD readout beside the cap shows `CODE 140%` and a tier name. Build Data Centers and the tier climbs by itself. Nothing is assigned and no unit is ever selected for this.

**The tiers (all upside, nothing is taken away):**

| Coverage | Tier | Effect on every machine unit |
|---|---|---|
| any | **Scripted** (today's baseline) | Exactly what machines do now |
| 100% | **Networked** | +15% fire rate; the hijacker needs 9 s, not 6 s, to start stealing |
| 200% | **Hardened** | +30% fire rate; steal chunk halves (15% of the swarm becomes 7%) |
| 300% + Fleet Learning full | **Sovereign** | +30% fire rate, +20% accuracy; hijack becomes a plain kill (bodies die, none turn hostile) |

These are the same Regular/Veteran/Elite ladder the Drill Hall will use for people, with machine names. Machines never go below today's baseline. That is on purpose. A designer who owns a swarm today must never log in to find it worse. Under-provisioned code is simply not a bonus, and a lost Data Center drops you a tier, never below Scripted. That means no death spiral.

**Fleet Learning (SCI-FI label: a shared model).** Machine units do not level up one by one. Per-unit veterancy on 3,000 bodies is both per-unit bookkeeping and memory. Instead, kills by machine units fill one global meter (0 to 100%, +1% per 40 kills, slow decay when idle). It is one number, and it feeds the Sovereign tier. This is the machine answer to "survivors level up": the fleet learns, not the body. Real science: fleet-wide model updates from shared data are how loitering-munition and drone-swarm programs actually train. Calling it SCI-FI is only for the Sovereign tier's accuracy.

**Androids and robots.** Same rule. Combat Androids (3908), Colossus and Titan-class machine hulls count in Code Load by weight, so a Colossus (weight 2 to 6) loads the network like a squad of drones. Androids need no crew; they cost no training time at all. `droidfoundry` keeps its `mpAll` cut (4118).

**Pilots, kept in one place only.** The crewed Falcon already flies with two loyal-wingman drones (4749). Those wingmen inherit the **pilot's** proficiency from the Drill Hall, not Code. This is the only place a human pilot touches a drone. It is a nice story ("the pilot leads, the code follows") and it needs no new building. No Pilot School.

**Upkeep (income only, never the bank).** Each Data Center draws 3 IC/s from income. This is the real cost of an uncapped swarm: 300% coverage on a 10,000-body fleet is about 60 Data Centers, which is 180 IC/s of upkeep. It scales with volume, and nobody is told "no."

**The enemy's answer.** Three layers, each named:
1. **Hijackers read coverage.** The wave picker (7153) already spawns hijackers once `playerDroneWeight` (7095) passes 12 and doubles them against a robotic fleet (7144). Add: hijacker count per landing scales with `droneWeight / 150`, so a 10,000-body fleet meets about 10 per wave, not 1. This is "scale with volume" on the enemy side. A Networked fleet takes the 9-second timer; a Scripted fleet gets today's behavior unchanged.
2. **Data Centers become the target.** Add `datacenter` to `busterScoreBase` (9795) at about 88, just under airbases. A raid on your network is a clear, visible threat, and the fix (more Data Centers, buried or spread out) is a build, not a click.
3. **Blackout hits code.** The EMP warheads (7552-7561) already halve swarm fire rate in a zone. A Data Center within 400 px still resists, so its guardian drone and placement matter. No new rule is needed.

**Hijacked bodies** (spawned at 11431 as hostile `drone` re-entries) take the Scripted tier on the enemy side, so they die at roughly today's rate. No power creep: a Sovereign fleet is the answer to the hijacker, and the hijacker's buff (more of them) is the answer to the fleet.

**Performance.** One scalar, cached once per second: `codeCoverage()` sums machine weights using the same walk `combatWeight` (5361) already does every tick. The tier is a multiplier read where the fire cooldown is set (10722, next to `empMul`). That is one float multiply per body per shot and no new per-body field. Fleet Learning is one global. The expensive part of machines is not this system: it is `updSquadMembers` (10695) and unit separation (10232, which halves work only past 400 units), and those exist with or without Code. See problem 1.

**Size.** M. `codeCoverage()`, the HUD readout, the multiplier read at 10722/11429, wave-count tweak at 7153, buster score at 9795, Data Center upkeep. No new building.

## The three hardest problems

**1. Abolishing the cap and the frame budget.** The swarm system already ships the hard half of the perf answer: a 48-body swarm is one `G.units` entry with one AI think (4889), dead slots are trimmed (4867), and cold units rescan only every 6th frame (`LOD_N`, 10111). The cap's own comment says it walls pure drone spam at about 1,500 to 2,500 bodies instead of 9,000 (4571). That is about 30 to 50 swarm entries. Removing the cap lets that grow, but body-level work (`updSquadMembers`, drawing, projectile spawns) stays per body. My solution: do not keep a headcount cap. Make Code the *incentive* to build wide and let the Quartermaster pair it with an IC upkeep. The cost to watch is draw and projectile count, not units. Before the cap goes, the President should demand a headless run at 5,000 and 10,000 bodies and a swarm LOD rule (far swarms draw as one blob and fire as one volley). Drones are the cheapest thing to LOD because their bodies are identical.

**2. The hijacker in an uncapped world.** Today it steals at most 6 bodies per 6 seconds from one swarm. Against 50 swarms that is rounding error, and uncapped drone spam makes the hijacker dead content. Solution above: spawn count scales with drone weight, and coverage slows or ends the steal. The danger is the other direction: too many hijackers make mass drones unplayable, which breaks the tenet. So the rule is that the *answer exists and costs money* (Data Centers), never that drones get nerfed. If playtests show a Sovereign fleet is untouchable, the fix is a scarier enemy (a hijacker that targets a Data Center's guardian first), not a cap.

**3. Single point of failure versus the One-Button Law.** Data Centers are juicy targets, and "protect your server farm" can become micro (guard it, rebuild it, shift swarms near it). I keep Code global, not radius-based, so nothing needs positioning. The only radius left is the existing EMP resist (400 px). Losing one Data Center costs one tier step at most, never below Scripted, so a raid is a setback you notice, not a loss you must react to. The Data Center already garrisons a guardian drone (4115), which is the one defensive hook I need.

## Hot take

Machines should not be trained at all, because the fantasy of the drone wing is that money becomes force with no people in the loop. Code turns Data Centers into the thing you actually build twenty of, and gives the hijacker its first real reason to exist. The Drill Hall can own the whole story of people, and this wing can promise the President that nothing about a drone ever asks for a crew.
