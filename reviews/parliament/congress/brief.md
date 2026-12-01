# The Congresses: a brief for every seat

*Three small Congresses (Projects, Space, Research). Each has four seats and one Inspector. They are not the full Parliament: no rounds, no ballots. Each seat files one paper of proposals; the Inspector attacks them; a Clerk merges them into a checklist the President ticks.*

## The game, as it stands (v4.17, December 2026)
TOTAL MOBILIZATION is a single-file browser game (`/home/user/total-mobilization/title.html`, about 15,500 lines). It is a side-on strip of world, 6,000 px wide.
- **The setup:** you have a PREP countdown, then an alien **Autofleet** invades from orbit and never stops. You defend one nation, build an economy, research exotic doctrines and mass-produce an army.
- **Currencies:** IC (industry), MP (manpower), Influence (research and buildings), Stability.
- **The altitude bands are the real depth:** underground (4 levels, down to Abyssal at 150 px), surface, sea and seabed, troposphere, stratosphere, mesosphere, thermosphere, exosphere and space.

**Recently built (so don't re-propose it):**
- **The Matrix:**
  - damage families (kinetic, laser, plasma, explosive, antimatter, psionic, nuke, nanite) vs defence classes (shield, armor, soft, medium);
  - heat (lasers, plasma and fire heat hulls; kinetic hits up to ×3 on hot hulls);
  - spall.
- **Fear 0–4:** the fleet *invests*, never grows. It answers what you build: Flak Belt, Cataphract frigates, Interceptor Frigates, aura bombing, Burrowers, Trench Landers and Hunters, the Rampart Breaker, the Dome Breaker, Lure Hulks, the Orbital Siege Station (space-reach only), and five Walls (Basalt, Prism, Bastion, Thornback, Aurora). The Alarm Panel explains all of this.
- **Strikes:** a national munitions and warhead stockpile (Munition Factories, a staffed Warhead Plant), AUTO silos, Mobile Launchers, Ballistic Submarines, and a player EMP strike.
- **Deep and sea:** seabed buildings (OTEC, turbines, hydrophones); the Abyssal layer and Mantle Tap; districts rebuilt by depots; sirens evacuate cities; salvage IC per kill.
- **The Line:** walls, infantry pin, cellars in rail hubs, Mammoth breach shells. Drop forecast; tanks rush landings; artillery with real ballistics and HE splash; Shapeshifters latch onto armour.
- **Projects:** the **Megaproject Ledger** (a PROJECTS tab; commit, then build sections; each finished project writes a society tag, a stability-cap change and a Fear term), **Aegis of Earth** (pylon shield stretches over the sky), **The Long Gun** (a buried, sectioned railgun), and a colossal **Orbital Gun** that one-shots big hulls.
- **Desperation (in progress):** Dread, YES/NO offers, Total War instead of capitulation, Stability Armour, the Deadman Charge, the Smog Veil, the Compliance Field, The Drowning, Grey Goo, verdict screens.
- **Spectacle:** recorded audio, fluid-sim explosions, death-by-weapon, First Sight cinematics, Photosensitivity Mode.

**HELD by the President (don't propose these unless you name them as a hook for later):** drone pilots and abolishing the army cap; Market/Command as a system; the Nerve; the Fleet Will Return; the Spinning Ring; Burn the Thermosphere; the Quiet Air; Ignite the Atmosphere; Arm the Population; the Corporate Charter.

## The rules every proposal obeys
1. **The tenet:** the game says YES to the player's power fantasy. Difficulty comes from an overwhelming enemy, never from capping or nerfing the player. No power creep: **every buff names the enemy's answer**. Nerf only something blatantly overpowered, with proof.
2. **The One-Button Law:** "you're supposed to just click a button and then you build units. Everything's really supposed to scale with volume."
   - Nothing needs per-unit, per-building or per-shot attention.
   - Anything steerable is optional, automatic by default, or one standing choice.
3. **The Line:** the ground is one-dimensional (left and right only). Depth comes from altitude bands, underground and the sea.
4. **Be bold.** Big, scaling, game-changing mechanics are the point; specialisation is the point. Upkeep comes from income and never drains the bank. No stacking caps.
5. **Real science first; label SCI-FI.** Every unit and tech attaches to the research tree.
6. **Plain words.** Every proposal says in one sentence what the player sees and does.

## Your paper
- **Location:** write ONE file, `reviews/parliament/congress/<congress>/<your-seat-slug>.md`. Edit nothing else.
- **Length:** 1,200–1,800 words.
- **Opening:** 3–5 sentences in character, then **5 proposals**.
- **Each proposal** has:
  - **Name**, plus a one-sentence pitch.
  - **What the player sees and does:** 2–3 sentences, plain.
  - **Mechanic and numbers:** costs, HP, damage, timings, scaling with volume.
  - **Enemy answer:** how the Autofleet responds. It can register as a Fear investment.
  - **Research gate and attachment.**
  - **Science:** real, or SCI-FI with its internal logic.
  - **Code hooks:** grep the game to ground it (`title.html`), citing 1–3 real functions or line numbers.
  - **Size:** S/M/L, and TM1 (fits today) or TM2 (needs new architecture).
  - **Why it's fun:** one line.
- **Finish** with your single **hot take**: one bold idea in 3 sentences.

No model names. Refer to the designer as "the President", with no gendered pronouns.
