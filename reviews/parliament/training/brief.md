# The Training Congress: a brief for every seat

*A small Congress on one design: a training system that replaces the army cap. Four seats each file one paper. An Inspector attacks the four papers, and a Clerk turns the survivors into a checklist the President ticks. Nothing is built from this Congress until the President approves a design.*

## The President's words
> "I think adding in a training system soon would make sense, because that could explain things like cloning being useful, and it could also explain, like, unit proficiencies and stuff like that. It also could let us finally abolish the army cap." (2026-12-01)
>
> "Planning out a huge feature like training troops is going to be pretty important for the game. It can also probably work with abolishing the army cap, honestly." (earlier)
>
> From the signed Desperation sheet: "Drones need pilots, or need code you can defend."

The President explicitly did not want this feature freehanded. This Congress is the planning step.

## Claude's starting sketch (from the Plan doc; attack it freely)
- Units need trained crews. Manpower becomes recruits; Barracks and Academies train them over time; every unit carries a crew with a proficiency level.
- The army cap disappears. The limit becomes how big a training machine you build, plus upkeep from income: "limited only by your money".
- Proficiency (Green, Regular, Veteran, Elite) adds accuracy and fire rate; survivors level up on their own.
- Cloning skips training: Clone Vats grow crews that arrive Regular at once.
- One standing doctrine per arm (Fast and Green, or Slow and Elite) is the only training choice the player ever makes.
- Drone pilots: drones need pilots from a Pilot School, or run on code from Data Centers that the fleet can hack.

## The game today (verify everything in `/home/user/total-mobilization/title.html`; cite lines)
- The army cap is **weight-based** (`armyCap`, `deriveWeight`, `combatWeight`): roughly 12 + manpower/25 + bonuses. Swarms count bodies at a fraction. Satellites count too.
- Manpower is capped at 900 by default. A Desperation offer doubles it.
- **Existing parts to build on:**
  - Barracks, the War Academy, garrisons and the Garrison Stockpile;
  - the drone swarm entity (many bodies, one unit);
  - Cloning Vats and the Cloning Facility;
  - the Gene Facility, Superhuman Cadres, Data Centers;
  - the enemy ECM hijacker (it steals drone swarms);
  - ally hires (each permanently shaves the influence cap, which is intended);
  - upkeep taken from income, never the bank.
- **Performance matters.** Part of the cap's job may be to keep the unit count playable. Find out what the swarm system and the cap do for frame time, and what abolishing the cap would cost. The game targets thousands of units.
- **In flight:**
  - v4.17 PROJECTS has shipped;
  - v4.18 DESPERATION (Dread, Measures, Total War with its Levy lever that cuts manpower per unit) is built;
  - v4.19 adds a manpower governor (AUTO MANPOWER keeps manpower below a set number by building a picked ground mix).

## The rules every proposal obeys
1. **The tenet:** YES to the power fantasy. Difficulty comes from an overwhelming enemy, never from caps or nerfs. No power creep: every buff names the enemy's answer.
2. **The One-Button Law:** click a button, build units. Nothing needs per-unit attention; anything steerable is optional, automatic by default, or one standing choice. Training must never become micro.
3. **Scale with volume.** Upkeep comes from income and never drains the bank. No stacking caps.
4. **Real science first; label SCI-FI.**
5. **Plain words.**

## The seats (slug: domain)
1. `drill-hall`: the training pipeline. Recruits, training buildings, throughput, proficiency levels, veterancy, how a unit gets its crew, and what the player sees.
2. `gene-vaults`: biology. Cloning that skips training, the Gene Facility, Transhumanism, the Superhuman Cadre, and militia. (The Home Front's Citizen Corps idea, in `reviews/parliament/congress/projects/home-front.md`, is relevant; Arm the Population is still held, so name it only as a hook.)
3. `drone-wing`: machines. Drone pilots versus code, Data Centers, the enemy hijacker as the answer, swarms, androids and robots, and whether machines need crews at all.
4. `quartermaster`: the end of the army cap. What replaces it, measured in performance, upkeep and throughput; how ally hires, garrisons, the manpower governor and the Desperation Levy fit; and the "steal their ships" ideas (the Reclamation Yard, Prize Crews, Swarm Dominion in the Congress papers) as a converted-unit pipeline.

## Your paper
- **Location:** write ONE file, `reviews/parliament/training/<slug>.md`. Edit nothing else. Do not commit.
- **Length:** 1,200–1,800 words.
- **Opening:** 3–5 sentences in character, then your **design**: one coherent system for your domain, not a list of loose ideas. For each mechanic give:
  - what the player sees and does;
  - numbers;
  - the enemy's answer;
  - code hooks with real line numbers;
  - the performance cost;
  - size (S/M/L).
- **Then:** the 3 hardest problems in your domain and how you solve each.
- **Finish** with your single hot take in 3 sentences.

No model names. Refer to the designer as "the President", with no gendered pronouns.
