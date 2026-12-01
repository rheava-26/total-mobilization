# The Retrograde Parliament: a brief for every seat

*The President wants to look back at everything already in the game and decide what gets changed, reworked, upgraded or removed. That covers gameplay, and also the title screen, the options menu, tabs and anything else that no longer makes sense to keep. Fourteen seats each own one domain. Each seat has a **Keeper**, who audits every item in the domain, and an **Adversary**, who attacks the Keeper's paper. A Clerk then turns each pair into a checklist the President ticks.*

## The President's words (2026-12-01)
> "I want to run a retrograde parliament ... look at everything we already have in the game and decide what gets changed and what gets reworked and what gets upgraded. Mostly because I want to actually get rid of some of the old stuff because it doesn't make sense to keep in. Not even just in gameplay, but in, like, the actual title screen, the options menu, stuff that doesn't really make sense for us to keep right now, like certain tabs ... Maybe one for each research upgrade ... or maybe a group, but, like, each one gets a subunit and then an adversarial one."

## The game, as it stands
TOTAL MOBILIZATION is a single-file browser game: `/home/user/total-mobilization/title.html`, about 14,800 lines on this branch (v4.16.0 DEEP & SEA). An alien Autofleet invades a 6,000 px side-on strip of world from orbit after a PREP countdown. You defend one nation: build an economy, research exotic doctrines, mass-produce an army.

**Sources (read before you audit):**
- `ROADMAP.md`: the living backlog. It records every release since v3.x, what was cut and why, and what is HELD.
- The changelog inside `title.html`: search for `v4.16.0 — DEEP` and read down through the `<p>` entries.
- `CLAUDE.md`: the tenets. Its description of the game is the ORIGINAL v1 and is out of date. Trust the code, then ROADMAP.

**In flight, not yet on this branch (do not re-propose it; you may audit how it will interact):**
- **v4.17 PROJECTS:** the Megaproject Ledger (a PROJECTS tab), Aegis of Earth (pylon shield domes), the Long Gun (a buried sectioned railgun) and a monumental Orbital Gun.
- **v4.18 DESPERATION:** Dread; a Measures side panel; Total War instead of capitulation; Stability Armour; strikes cost no stability; Overload and Scorch building orders; the Deadman Charge, Smog Veil, Compliance Field, The Drowning and Grey Goo; verdict screens.

**HELD by the President (name it only as a hook):**
- drone pilots, the army cap and a training system (being designed separately);
- Market/Command;
- the Nerve;
- the Fleet Will Return;
- the Spinning Ring;
- Burn the Thermosphere;
- the Quiet Air;
- Ignite the Atmosphere;
- Arm the Population;
- the Corporate Charter.

## The rules every verdict obeys
1. **The tenet:** the game says YES to the power fantasy. Difficulty comes from an overwhelming enemy, never from capping or nerfing the player.
   - Nerfing is allowed only when something is *blatantly* overpowered and you show the proof.
   - No power creep: every buff names the enemy's answer.
2. **The One-Button Law:** click a button, build units; everything scales with volume.
   - Anything that needs per-unit, per-building or per-shot attention is a defect.
   - Steerable things are optional, automatic by default, or one standing choice.
3. **The Line:** the ground is one-dimensional. Depth comes from altitude, underground and the sea.
4. **Be bold.** Specialisation is the point. Upkeep comes from income, never the bank. No stacking caps.
5. **What the President loves (protect these):**
   - scale and exponential growth;
   - crazy sci-fi research of your own choosing;
   - watching a huge army obliterate the invaders without micromanaging;
   - the tension of the countdown.
6. **What the President has called wrong:**
   - air was overpowered and cheap;
   - ground units felt wonky;
   - too arcadey;
   - repetitive balance;
   - influence and stability felt stale;
   - mechanics didn't chain (strategic resources barely used);
   - instant defeat at zero stability;
   - research combos only ever unlocked a unit;
   - the invasion plan was never explained;
   - Fire Control never worked.
7. **Verify in the code.** Every claim about how something works cites a function name or line number in `title.html` that you actually read. Do not guess.

## The seats (slug: domain)
1. `ages`: the Ages spine (Information, Fusion, Space Age), the era UPGRADES that re-arm units, the tech-era chip.
2. `space`: the Space branch, orbital units, lift, Space Center and Station, rods, the orbital strike and fighter units, the Orbital Gun as it stands on this branch.
3. `energy`: Directed Energy, Plasma, Antimatter, Particle Beams; their buildings and units (Laser Tower, Superconductor Facility, Antimatter Extractor and Dreadnought, Particle Cannon).
4. `automation`: Automation, Robotics, Nanotech, War Walkers, Sky Fortresses; drones, androids, the Colossus, the Nanofortress, and their buildings.
5. `bio`: Biotech, Transhumanism, Cloning, Superhumans, Living Titans; their units and buildings.
6. `psi`: every Psionics node, the Psionic Relay, Psi-Troopers, the Telekinetic Pylon, Hive Mind and Shapeshifters.
7. `defense`: the Defense branch (Point Defense, Microrockets, Shields); every DEF building (Bunker, CIWS, SAM, Radar, Silo, Aegis Battery, Microrocket Battery, Shield Generator, Particle Cannon, Curtain Wall and the rest); Fire Control.
8. `ground`: every ground unit, garrisons, the Line (pin, cellars, walls), entrenchment, the Hammer, artillery.
9. `airsea`: every air unit, air command (hangars, fuel, ammo, RTB), every naval unit, carriers, seabed units.
10. `economy`: IC, manpower, influence and its momentum; every ECON, PROD and SPEC building; production lines; strategic resources; components; power, uranium, warheads and munitions; salvage.
11. `strikes`: every strategic strike, silos and dispersed launchers, the munitions and warhead stockpile, AUTO silos, strike costs. (Desperation is in flight; audit only how it will meet the strikes.)
12. `enemy`: every enemy kind, the bosses, the Walls, Fear and its investments, intents, skyfall, drop forecast, the Alarm Panel.
13. `frontend`: the title screen, the options menu (every option), every HUD element and tab, the build bar, the manual, the tutorial, hotkeys, achievements, the scenario and custom editor, the after-action report, the music player, the recorder, photosensitivity, mobile layout.
14. `systems`: stability (cap, regen, losses, society states), influence rules, every cap (army, lift, hangar, garrison), upkeep, terrain editing, underground, cities and districts, the dead code you find, and a One-Button-Law sweep for anything that needs micromanagement.

## The Keeper's paper
- **Location:** write ONE file, `reviews/parliament/retrograde/<slug>.md`. Edit nothing else. Do not commit.
- **Length:** whatever the domain needs. Every item gets an entry; nothing is skipped.
- **Opening:** 3–5 sentences, in character as the Keeper of that domain, saying what the domain is for and what state it is in.
- **The audit:** one entry per item (each research node, unit, building, system, option, tab or screen) in this domain. Each entry has:
  - **Name** and what it does today, in one plain sentence, with the code reference (function or line).
  - **Verdict:** one of KEEP, UPGRADE, REWORK, MERGE (name the target), CUT.
  - **Why:** 1–3 sentences grounded in what the code does and in the tenets.
  - **For UPGRADE, REWORK or MERGE:** the concrete change, with numbers, and the enemy's answer for any buff.
  - **For CUT:** what is lost, and what depends on it (grep for every reference).
- **Then these sections:**
  - **Dead weight:** things that exist but no longer make sense (stale UI, orphaned options, dead code, systems nobody uses).
  - **Broken or invisible:** things whose description says one thing and whose code does another, or whose effect the player can never see.
  - **Missed chains:** where this domain should connect to another and doesn't.
  - **The Keeper's top 5:** the five changes that matter most, ranked.

## The Adversary's paper
- **Location:** write ONE file, `reviews/parliament/retrograde/<slug>.adversary.md`. Edit nothing else. Do not commit.
- Read the Keeper's paper in full, then attack it, entry by entry where it matters:
  - **Fact-check:** re-grep every code claim. Mark each wrong one FALSE, with the real line.
  - **Defend:** argue for anything the Keeper CUTs that the President might love (scale, crazy sci-fi, spectacle, tension).
  - **Prosecute:** argue against KEEPs that are stale, invisible or violate the One-Button Law.
  - **Test the tenet:** flag any UPGRADE that is power creep with no enemy answer, and any change that is really a nerf in disguise.
  - **Find what the Keeper missed:** items in the domain the Keeper never audited.
- **End with your top 5:** where you and the Keeper disagree most, and your verdict on each.

No model names. Refer to the designer as "the President", with no gendered pronouns. Plain words, short sentences.
