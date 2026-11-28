# The Drone Pilots Fix: paper from the Wing Commander (slug: pilots)

## 1. Opening

Mr. President, I flew the old swarm wars. I watched four thousand drones turn into confetti because one little jammer sat at the edge of range and sang the wrong song. Nobody flinched, because nobody was home. A drone with no one behind it is a bullet with opinions. You said you cannot print seven billion drones without anyone able to pilot them. You are right. So make that the choice. Either you train people, or you trust your machines, and the enemy gets to attack whichever one you picked. I will keep it to one button. Build the academy. Pick the doctrine. Never touch a pilot by hand.

## 2. How drones work today, with evidence

Your instinct is correct: the code says drones are nearly immortal to electronic war.

- **Drones are cheap and free of people.** `kdrone` costs 60 IC and mp 2 (the cost formula multiplies it by 1.7). `cdrone` is a three-body squadron at 230 IC and mp 12, and Hornet is its Fusion-era upgrade (`UPGRADES.cdrone`). Each drone body weighs 0.35 on the army cap (`deriveWeight`: `if (d.drone) return .35`). `isMechanical` no longer touches the cap at all, so drones are capped only by weight, never by crew.
- **The Data Center pays you to have no pilots.** `datacenter` carries `gmod: { droneNoMp: 1 }`. Line 4894 then sets `mpEach = 0` for any drone. Today the best answer to "who flies these?" is "nobody, for free."
- **EMP is a fire-rate tax and nothing else.** `empMul(x, 'drone')` returns 0.5 inside a `G.blackout` zone. The only consumer is the missile cooldown at line 9007, which doubles it. Nothing dies, nothing falls, nothing disconnects.
- **EMP is also easy to resist.** A Data Center within 400 px lifts the drone multiplier to 0.7. A Psionic Relay lifts it to 0.85. The zone lasts 14 seconds, with a radius of at most 700 px, from a warhead you can shoot down (`detonateEmpBurst`).
- **The hijacker barely bites.** `updSwarmSupport` fires once per `SWARM_JAM_HIJACK_T = 6` seconds. It kills at most 15% of bodies, capped at 6, and respawns them as enemy `drone`s. It only appears once the drone weight is 12 or more (the check at line 6193, 5% to 10% odds, doubled when the fleet reads you as "robotic"). A swarm of 48 bodies loses six every six seconds, then simply regrows near an Assembly Line (`SWARM_REGROW_EVERY = 4`).
- **The jammer only touches missiles.** `jammed()` blinds homing missiles and nothing else. Drone cannons ignore it.
- **The fleet reads drones as one number.** `scanEnemyIntel` counts drone bodies under "robotic" (`swarmBodies(u)`). It has no air column, and no idea whether your drones are piloted, autonomous, or sitting in a bunker.
- **Result:** in report 12, 1,568 kamikaze drones and 384 Hornets won flawlessly. Nothing in the enemy's toolbox targets what makes drones powerful, which is that they need nothing.

Good news: the swarm architecture is built. One unit holds up to 48 bodies, there is a regrowth tick, a hijack field, and a `wingman` art entry already in the fighter squad (line 4226). I am extending it, not replacing it.

## 3. The design

### 3.1 The core idea: a drone is either PILOTED or AUTONOMOUS, and you never choose per drone

Every drone body is in one of two states, set automatically by whether a pilot is available.

- **Piloted:** a trained pilot supervises it over a datalink. It shoots at full rate, takes smart evasive actions, and is immune to hijacking, because a human is overriding. Its weakness is the link. EMP and jamming cut the link, and the drone drops to autonomy.
- **Autonomous:** it has no pilot. It flies on its own onboard logic, fires at 0.7 of normal rate, and is open to hacking. Its weakness is the code. A hijack takes it permanently. EMP fries it outright.

This is not a cap. The tenet holds. You can field ten thousand drones. They simply run on autonomy when your pilots are used up, and the enemy then gets to hack and fry them. More drones than pilots is a legal army with a visible hole in it.

### 3.2 Pilots: the new resource

**Pilots** are a stock (call it `G.pilots`) built by **Pilot Academies** (a new SPEC building). Each academy trains pilots slowly, costing IC and manpower per graduate. Pilots are not units. They are a pool that the swarm code spends automatically.

Each pilot supervises a **link ratio** of drone bodies, set by your training doctrine. Every second, the swarm tick (`updSwarmSupport`, which already walks every swarm) hands out pilots to the swarms with the most bodies first, nearest to the enemy first. You never assign one. A swarm shows "Piloted 36/48" or "Autonomous."

Pilots are lost when the drones they fly are killed in bulk, or when an academy dies. Replacing them is the recurring cost, and that is the real price that replaces the Data Center's free ride.

### 3.3 Training doctrines (one standing choice at the academy)

You pick one doctrine when you build. You may change it, but retraining costs time.

1. **Gamer Corps.** The President's book. Millions of ordinary people trained through simulators. Pilots are cheap and fast, with a **wide link ratio of 1 pilot per 24 bodies**. Weak individual skill, so no damage bonus. Strength: volume. Weakness: they are civilians, so a large share of your manpower pool and some stability is spent training them, and mass casualties of pilots dent stability.
2. **Ace Program.** Slow, expensive, **1 pilot per 4 bodies**. Piloted drones get +25% damage and +30% hit chance. Immune to hijack and to link-jamming while the ace lives. Few pilots, small elite swarms.
3. **Command Mesh.** Medium cost, **1 pilot per 12 bodies**, and each pilot becomes a flight lead who unlocks wingmen (see 3.6). The all-rounder.

The doctrine is a building choice, not a unit choice. That keeps the One-Button Law.

### 3.4 EMP and hacking that really bite

**EMP.** Rework `empMul(x, 'drone')` and the blackout consumer so a blackout does three things to drones inside it:

- Piloted drones lose their datalink for the full 14 seconds. They fall back to autonomy, fire at 0.5 rate, and are exposed to hijacking while the link is down.
- Autonomous drones take a **burnout** tick: 4% of bodies fried per second. At the full 14 seconds that is roughly 43% of a swarm gone, not a fire-rate tax.
- A **hardened** drone ignores burnout. Hardened means it sits in range of a Data Center (existing 400 px check, but now it fully protects instead of lifting 0.5 to 0.7). I want that building to matter again.

**Hacking.** Replace the 6-second, 15% hijack with a **Compromise meter** per swarm. Autonomous bodies in a hijacker field fill it. Once past a threshold, the whole swarm flips: its remaining bodies turn into enemy drones, instantly, in place. Piloted bodies fill it at one quarter the rate. A hijacker field on an unprotected autonomous swarm of 48 is now a catastrophe, which is what the President expected the first time.

### 3.5 Counter-hacking: AI Cores

Upgrade the Data Center into the home of the answer. A new **AI Core** building (requires Automation plus a second research, call it "Machine Intelligence") gives the area three things, all automatic:

- **Firewall:** compromise accrues 60% slower within its radius.
- **Counter-virus:** it hunts hijacker fields. When a hijacker sits near an AI Core, the core auto-flips that hijacker's field off in 8 seconds and **reverses** any swarm bodies compromised in the last 10 seconds.
- **Hack back:** the strongest payoff. Every 40 seconds an AI Core takes over **one** enemy drone or jammer in range for 20 seconds. It is flavor and power fantasy, and it asks nothing of you.

The tradeoff is clear. Pilots protect you from hacking. AI Cores protect you from hacking too, and let you stay autonomous. But cores are fixed buildings: kill the core, and your swarms are naked again.

### 3.6 Wingmen and swarm links

- **Wingmen.** A piloted flight lead (Command Mesh) takes up to 7 autonomous wingmen. The wingman art and `hpShare` entries in the squad config already exist. Wingmen inherit the lead's pilot status for hijack and EMP purposes. Kill the lead, and the wingmen drop to autonomy. This is the veteran's classic: protect the lead.
- **Swarm links.** Drones that "talk" form a mesh. Each drone with a live link neighbor gains protection from link-jamming (+10% per neighbor, up to +60%). The cost is worm risk: if one body of a mesh gets compromised, the compromise meter of the whole mesh jumps by a fixed amount. Dense swarms resist jamming better, but a single hack spreads. A mesh is a gamble you choose with the doctrine, not unit by unit.

### 3.7 Reserve dumps

A **Drone Vault** (SPEC building, buried per the `autoBury` rules, underground at `UG_DEPTH = 50`) stores finished drones dormant. Dormant drones:

- do not count against the army cap or the pilot pool;
- cannot be hit by EMP or hacks, because they are powered off;
- cost a small IC upkeep per body.

You set one **standing trigger**, once: "release when stability falls below X," "release when the fleet lands," or "release when the bosses arrive." When it trips, the whole vault launches at once. A 3,000-body dump arrives fully autonomous, so the first thirty seconds are a hack and EMP gamble. If the enemy has no hijackers up, the dump is a flood. If it does, the dump is a gift to them.

## 4. The enemy's answer to each choice

- **Against pilots: the Decapitation Net.** Enemy raiders and bombers prioritize academies and flight-lead hulls. A new **Signal Eater** jammer cuts datalinks in a radius (unlike the current jammer, which only blinds missiles). Pilot-heavy armies see their drones drop to autonomy exactly when an EMP lands.
- **Against autonomy: the Worm.** The hijacker upgrade. More hijackers per wave, higher odds once autonomous bodies exceed the piloted count. Add a **Logic Bomb** carrier that sits outside range and fills the compromise meter from further away.
- **Against Gamer Corps:** the fleet strikes the academy cities, since stability loss from training deaths is real. Against Ace Program: it hunts the aces, who are few and fixed.
- **Against AI Cores:** a dedicated **Core Breaker** missile that goes after the Data Center. Once the core falls, the firewall and counter-virus go with it.
- **Against wingmen:** snipers target the flight lead first, since killing one body drops seven.
- **Against meshes:** the Worm spreads along links. Meshes are fast to flip.
- **Against reserve dumps:** the enemy adds a **Sleeper Scan** that finds vaults, then drops a bunker buster. Dumps released into a live hijacker field fold quickly.
- **The scan must learn this.** Change `scanEnemyIntel` so "robotic" splits into piloted and autonomous mass. Autonomous mass draws hackers and EMP warheads. Piloted mass draws Signal Eaters and academy strikes. A balanced mix gets no counter, which matches the existing rule.

## 5. Build size

Medium-large. About 700 to 900 lines of new code in one file, split into three passes that do not overlap:

1. **Pilots and doctrines (largest, ~350 lines):** Academy building, `G.pilots`, the link-ratio allocation in `updSwarmSupport`, piloted/autonomous state, the three doctrines, HUD readout.
2. **EMP and hacking (~250 lines):** burnout and datalink loss in the blackout path, Compromise meter replacing the 6-second hijack, AI Core with firewall, counter-virus and hack-back, Data Center hardening.
3. **Wingmen, mesh, vault (~250 lines):** flight leads and wingmen, mesh bonus and worm spread, Drone Vault with standing trigger.

Plus a small enemy pass: Signal Eater, Logic Bomb, Core Breaker, and the `scanEnemyIntel` split. Build the first two passes first. They deliver the President's complaint on their own.

## 6. Hot take

The Data Center's free manpower is the bug, not EMP. Everything else follows from the game quietly saying "drones need nothing." Turn that one sentence into "drones need either people or code," and the enemy suddenly has something worth attacking. And do not cap pilots. If the player can print ten thousand drones with nobody to fly them, let them. The fleet will say hello with a jammer, and the lesson will be taught in thirty seconds of burnout, not a paragraph of tooltip.
