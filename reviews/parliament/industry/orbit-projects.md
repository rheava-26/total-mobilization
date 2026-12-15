# Orbit and Projects: the Keeper's paper

The Keeper of `orbit-projects` speaks. The President is right that one hidden project is not enough, and I would go further: the game already has six committed projects, and every one of them pays the same thing, +3 stability cap and a fear bump (`PFX.projCap(3)`, L4835, L4840, L8717, L11868, L14448, L14497). That is a trophy, not a reason. A stranger cannot see why a project matters, so the first playtester never sensed that the 250 buildings the President places are heading anywhere. My design makes projects the long road that mass building walks down, makes them visible from minute one, and sends the top of that road into orbit, where the enemy lives.

## 1. The Programme: one system, three layers

**Layer A. The Ledger shows its names (S).**
- Today `projFog` returns `'hidden'` when research is missing (L4868-4871), and `buildProjects` collapses those into "N undiscovered project(s) down the X path" (L15030, L15038).
- Change: a hidden-by-research project renders as a locked card with its name, teaser and one gate line, such as "Needs Deflector Shields". Only *sealed* projects (Layer B) stay anonymous.
- The research tab gets a badge. In `buildResearch` (L15045) every node whose key appears in some `p.research` shows a small "◈ Aegis of Earth" tag and lists the project in its detail pane. Picking Deflector Shields now reads as "toward Aegis".
- Every project card gains a "Pays" line, for example "Pays: +120 IC per second at completion, stability cap +3". It reads from the same `effect`, so there is no new data.

**Layer B. Payoffs that scale with volume (M).** A project's effect today is flat. I add a *standing order* to each: income or output proportional to how many sections you laid. `PFX` already has `econ`, `mod`, `rule` and `spawn` (L4817-4821); only a `perSection(key, fn)` helper is new.
- The Hoover Spillway already pays 6 IC per Dam Section (L4694), so it proves the pattern.
- Aegis: each Pylon beyond the third widens the dome's HP pool (already per-pylon, L4648).
- Long Gun: each Section already adds 120 px and 260 damage (L4692).
- New projects below follow the same shape: *lay more, get more*, uncapped.

Three new **known** projects (visible from the start, gated by research the player can see):
1. **The Skyhook (edifice).** Needs Space Age. Four Space Stations (L4691), then a ground Anchor Section chain. Payoff: the Orbital Reach rule (Layer C) and +40% orbital lift. It is the staircase from "I have satellites" to "I have a place in orbit".
2. **The Solar Array (forge, real science: space-based solar power).** Needs Space Age plus a Skyhook stage. Array Sections are cheap orbital panels, each beaming 4 IC per second down. At 50 sections that is +200 IC per second, a late-game answer to mid-game IC that "refreshes almost immediately". It is the long-term sink the `treasury` seat needs.
3. **The Listening Net (doctrine).** Needs Point Defense. Twelve Radars (a building that already exists) in a chain. Payoff: the T-20 s "here is what you will lose to" check names the *specific* wave composition instead of a category. Information as power.

Three **hidden** projects, sealed by deed rather than research so a veteran discovers them by playing:
1. **The Kinetic Curtain** reveals when you own 20 Tungsten Rod platforms (`rods`, L4445). Sealed card: "something falls from your own orbit".
2. **The Lunar Foundry (SCI-FI, labelled)** reveals when Space Age is done and 3 Space Stations stand. It mines material from beyond the well and pays Heavy Alloy, a conversion of IC into components.
3. **The Hollow Sky** reveals after you survive an opening bombardment with no city lost. Its payoff is cosmetic and structural: the exosphere extension at full height.

The `registerProject` API (L4830) takes all of this unchanged; only the reveal condition (`projFog`) gains a `sealed` flag.

## 2. Orbital combat stations (L)

**What the player sees.** A Space Station already draws a platform at `SPACE_Y() * .5` tethered by an elevator (L12762-12772, called from L12917). It is cosmetic. I make it a *station*: a real hostile-targetable entity, hp 4,000, armor 20, hosting the orbital units the player owns.
- **One button.** Space units (satellites, frigates, gunboats; defs L4443-4449) automatically dock at the nearest station, which assigns them slots. The `orbCap()` formula (L5175) already counts lift per station (8 each).
- **Automatic fire.** A station fires the combined weapons of its docked units, and its own point-defence swats incoming bunker-busters. No per-station attention.
- **Volume scaling.** Stations within 1,200 px link into a *battle line*: +15% damage per extra station, uncapped. The more you build, the better the line.
- **The enemy's answer.** The fleet already has `siegestation` (L7888, L8481, band 4+): it parks in the exosphere and cuts your income by 15%. I add an investment (`registerInvestment`, L8297) called **Station Breaker**: a heavy exosphere hull that arrives when your station count crosses a fear threshold (via `fearSample`, L8308). It shreds docked units first, so mass of cheap satellites beats few expensive ones. No existing army becomes worthless: ground and air are untouched.
- **Cost.** Stations carry upkeep from income only (0.8 IC per second each), never from the bank (rule 3).
- **Performance.** Dozens of stations is fine. Docked units skip per-unit pathing (they already hold position at `SPACE_STATION_Y`, L11231), so the new work is one tick per station. Size L.

## 3. The extended exosphere (M)

**Rule.** Building the first Skyhook stage (or the first Space Station) opens *High Orbit*: a band above the current top of the world. A second tier opens with the Hollow Sky project.

**Why not just raise `SKY_MULT`.** Every band is a fraction of `worldH()` (L2282-2297) and `seaBaseY` is `worldH() - H*.14` (L2285). Growing the world would slide every altitude and break `ceil` values on every weapon. Instead I add a *negative-Y headroom*: a new `HIGH_ORBIT_Y()` equal to `-(G.exoExt || 0)`, with `G.exoExt` at 0, 0.5H, then 1.0H. Existing fractions never change; camera and sky simply allow y below 0.
- **Touchpoints.** The sky gradient (L2408-2410, which holds black to .40 already, so it simply extends), `drawSkyStars` (L2168, uses `MESO_Y` as its band), the minimap `altY` (L13500), the camera's upper clamp, and the enemy spawn height (`spawnEnemy`, L7576, L7628).
- **What it buys.** More room for stations, new enemy staging ("hold" values up there, L7865-7888), and a visible reward: the sky opens above you. Re-entry gets longer, which gives high-reach weapons more time to kill the drop (the premise in `CLAUDE.md`).
- **Cost.** One extra band of cheap draws (stars are already baked). Size M.

## 4. Satellites in the exosphere, and what it costs and gives (S)

**Change.** `SPACE_STATION_Y` goes from `.48` to `.30` (L2307). Satellites then sit well inside the exosphere, not the upper thermosphere. The rod rule `notSpaceStationed` (L5864) already excludes targets at or above `.50`, so it keeps working.

**Reach, concretely** (assuming a 900 px viewport so `worldH` is 1,710 px, with the ground near y 1,580):
- At .48 a satellite is about 760 px above the ground. At .30 it is about 1,070 px up.
- Laser Halo (range 1,200, L4443) therefore reaches *horizontally* only about 540 px to the ground, down from about 930 px. It is `airOnly`, so it was never a ground gun; the loss is against low enemies in the troposphere (`TROPO_Y` .82).
- Against enemies in the mesosphere (.67) or above it still reaches well past 900 px sideways. Against the exosphere itself the satellites are *closer*, so they win the orbit fight.

**Compensation, so the tenet holds.** A satellite stationed at a station (Layer C) gains +450 px range ("a wider horizon") and its weapons keep the flat `ceil` of 0, which is unlimited (`weaponCeil`, L5407). Lower reach is paid back as range; the army is not nerfed.

**Enemy's answer.** The exosphere is where `bulwark` (hold `SPACE_Y * .92`, L7878), the annihilator (L7865) and the bombarder (L7866) live. Satellites now share their band and are in their range. That is the intended price of orbit: your high ground is contested ground.

## 5. The three hardest problems

1. **Skybox growth without re-basing every altitude.** I solve it with negative-Y headroom rather than a bigger `SKY_MULT` (section 3). The risk is the long tail of code that assumes `y >= 0`; I would have a Sonnet builder sweep for `y < 0` guards with a headless boot and a zero-pageerror bar.
2. **Projects as a reason, not a tax.** A project that only adds +3 cap is a trophy. Section 1B ties each to volume (more sections, more payoff) and uses the existing fear score (`projFear`, L8308) as the enemy's response, so a bigger project invites a bigger counter. A veteran is not slowed, since payoffs are bonuses, never gates for the existing army.
3. **Hidden projects discoverable by feel.** Sealed cards must not read as a bug. They show a silhouette name and a one-line riddle, and the deed that unlocks them is itself a milestone toast. The President's wish for "more than one you can obviously know about" is met by Layer A; the sealed trio keep the surprise.

## 6. Would the first playtester have built more, and understood why?

Yes. In the three rounds the first playtester placed 3 to 5 buildings and never saw what buildings were *for*. With names in the research tab, a visible "Pays +200 IC per second" line on the Solar Array card, and a Skyhook that is four Space Stations away, "build more" has a destination and a number. The prep pace chip (`PACE`, `paceNow`) can show the next project requirement as its last stage.

## 7. Tenet check
- **Yes to the fantasy:** no caps, only uncapped scaling payoffs and orbital toys.
- **No power creep:** the Station Breaker is the named answer; the exosphere reach loss is repaid.
- **One-Button Law:** docking, firing and linking are automatic.
- **Upkeep:** from income only.
- **Real science:** Solar Array is space-based solar power; the Lunar Foundry is labelled SCI-FI.

## Sizes
The first slice I would build is Layer A plus the satellite move.

## The hot take
Six projects that all pay +3 stability cap are six identical trophies, and the President's own instinct (more of them, named, visible) is the right fix. Make every project pay in proportion to how much you built, and send the best of them into orbit where the enemy waits. Then mass industry is not a chore the first playtester skips; it is the only road to the sky.
