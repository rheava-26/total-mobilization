# The Industrialization Parliament: a brief for every seat

*A new player builds five things and loses in 13 seconds. This Parliament asks how the game makes mass building the obvious, rewarding thing from the first minute, fixing the cause rather than adding more warnings. Seven seats each own one part of the answer. Each seat has a **Keeper**, who writes the design, and an **Adversary**, who attacks it. A Clerk turns each pair into a checklist the President ticks. Nothing is built from this Parliament until the President approves it.*

## The evidence: the first outside playtest (v4.20.3, 2026-12-14)
A first-time player, coached live by an AI assistant, played three matches on the default GENERAL / Full Invasion and lost all three.

| | The President (reports 11–13) | First playtester (rounds 1–3) |
|---|---|---|
| Buildings built | 250–330 | 3–5 |
| IC earned / spent | 245k–514k / 143k–183k | 5k–11k / 2.4k–7.4k |
| Peak IC income | 485–1,917 IC/s | 21–29 IC/s |
| Manpower earned / spent | 86k–151k / 50k–71k | 16k–22k / 0.8k–1.3k |
| Influence earned / spent | 4.3k–5.5k / 3.2k–4.4k | 3.9k–5.1k / 0.4k–1.1k |
| Combat time, kills | 3–5 min, 700–1,200 | 13–34 s, 6–15 |

**How each round went:**
- **Every round:** the coach steered toward research first (Fusion at about 1:00; Space Age by 1:47 in round 3).
- **The cities:** all 7 fell to the opening orbital bombardment.
- **The coach's report** called "the economy outruns spending" the biggest design issue: manpower sat at its 900 cap, and influence and IC piled up unspent.
- **Claude's reading:** the player never learned that buildings are what you spend on. Income was never too high; conversion was never taught.
- **UX problems in the report:**
  - advisory popups pause the game often;
  - Esc opens pause instead of backing out;
  - "How to Play" opens a long Field Manual;
  - every currency appears at once;
  - unlock hints don't say where new units come from;
  - "CANNOT BUILD HERE" doesn't say why;
  - the game's text disagrees about how you lose.
- **What the report praised:** the countdown, the research tree, Fear/Dread, and the T-20 s "here's what you're likely to lose to" check.

Already shipped since then:
- **v4.20.2:** RECRUIT is the default for new players; thin-economy and bombardment readiness warnings; an OVERRUN rank.
- **v4.20.3:** a prep income pace chip and checkpoint toasts.
- **v4.20.4:** harsher warnings, a "strong prep" order in the manual, a drop check with Rewind 300 s, and prep snapshots.

These are warnings. The President wants the cause fixed.

## The President's words (2026-12-15)
> "What if there's a retool button on starting out, like civilian buildings? It's cheaper than normal things. It gives you influence or it gives you production capacity or stuff like that. And then you build it and then boom, big bonus. And then you can keep retooling stuff, by just paying influence. And then you're eventually having to build regular power plants. I want to adjust the issue at the core rather than just throw shit at the problem."
>
> "Whenever you hit army cap, you usually need more manpower, and then you're filling out every single slot, so you can then build more influence. Normally, late-game influence is a little bit wonky, which is why I added a button to vent it out. Your IC is usually good by mid-game. It usually just refreshes almost immediately. And you're printing out hundreds or thousands of units at this point."
>
> "I want to make early game industrialization feel like it matters more."

**The President's own prep, in order:**
1. IC, from Power Plants.
2. Manpower, then waiting and using Factories to build a plethora of ground units.
3. Influence spent on Labs and research, plus some Airbases, Factories or Shipyards. Spend more money and wait for influence to build up; now you're building far more.
4. Army cap: build more buildings and fixed defenses.
5. Run out of influence and print more units.
6. The game starts.

**Water and the Navy:**
> "A lot of the current stuff for water feels a little bit out of place, mostly because it's just better and it doesn't have any of the risk. But it also doesn't feel strong enough to really warrant it on its own. Giving it unique abilities and usability, considering how important water is in real life and how hard it is to shoot into water, makes more sense, and it fits the theme of sci-fi. If you flood your entire surface, then boom, you have oceanic currents that can carry you basically anywhere. I think Navy would be a nice thing to rework."

The President also asked for an aquatic research branch for "moving your industry underwater".

**Projects and orbit:**
> "Plus one more hidden project isn't enough. There should be more than one that you can obviously know about. Include project names in the research tab so you can see what they are. I'd also like orbital stations eventually for actual combat. And if you build orbital stations, maybe extend the skybox a bit so you can have more exosphere to play with. Satellites should sit in the exosphere, not the thermosphere."

## The rules every paper obeys
1. **The tenet:** YES to the power fantasy. Difficulty comes from an overwhelming enemy, never from caps or nerfs. No power creep: every player buff names the enemy's answer, and no enemy buff makes the player's existing army worthless.
2. **The One-Button Law:** "You're supposed to just click a button and then you build units. Everything's really supposed to scale with volume." Nothing may need per-unit or per-building attention. Anything steerable is optional, automatic by default, or one standing choice.
3. **Upkeep** comes from income and never drains the bank.
4. **Be bold, and specialise:** big, game-changing numbers; a huge bonus against the right target is specialisation, not creep.
5. **Real science first;** label anything SCI-FI.
6. **Player text:** 1–4 short declarative sentences, with no history words and no ALL-CAPS.
7. **Verify** everything in `/home/user/total-mobilization/title.html` and cite line numbers.

**Relevant systems, all present in the code (re-grep):**
- **Economy and cities:**
  - `BUILD_DEFS` (around L4598): IC comes only from Power Plant +7, Extractor +4, OTEC Plant +9 (seabed), Current Turbine +3 (seabed) and Dam Section +6. Factories make Heavy Alloy; Housing makes manpower and cap.
  - Cities and their districts (`damageDistrict`) and the city manpower tick.
  - Influence momentum, and research draw-down funding.
- **Projects and Fear:**
  - the Ledger API (`registerProject`, `PFX`, `projReq`);
  - the Fear/Alarm Panel and `registerInvestment`;
  - the hidden project(s).
- **Prep guidance (v4.20.2–4):**
  - the pace chip (`PACE`, `paceNow`);
  - `READY_REASONS` (around L15978);
  - the drop check and rewind (`RW`, `rwTake`).
- **Water:**
  - seabed buildings (`seabed: true`), shipyards and naval units;
  - the Drowning measure, and the Hoover Spillway's flood;
  - the Seabed Hunter enemy.
- **Height bands:** `SPACE_Y` (22% of world height), `THERMO_Y` (56%) and others (L2297), with weapon `ceil`.
- **Tutorial, guided mode and lessons:** `LESSONS`, `fireLesson`; TIPS; the Field Manual.

## The seats (slug: domain)
1. `retooling`: the President's retool idea, developed fully into one system.
   - **Questions:**
     - What "civilian buildings" are? City districts, a new civilian tier, or both.
     - What a retool grants (influence, IC, production), and what it costs in influence.
     - How it hands off to Power Plants, and what the enemy answer is.
   - **Watch out:** this must make early building obvious and rewarding without becoming a second, slower economy that a veteran ignores.
2. `compounding`: make the economy feel compounding.
   - **Scope:**
     - payback times on cards;
     - visible income growth;
     - the first five buys being obvious;
     - industrial momentum;
     - why a stranger's second instinct is "more Power Plants".
   - **Respect the fantasy:** the President covers the ground in factories.
3. `staircase`: the President's stage list as the game's own structure.
   - **Scope:**
     - currencies revealed one at a time for new players;
     - the pace chip following the active stage (IC, then manpower, then influence, then cap, then units);
     - what each stage's "you're done, next" moment looks like.
4. `treasury`: surplus currencies.
   - **Scope:**
     - fun, scaling jobs for manpower at its cap, banked influence and mid-game IC that "refreshes almost immediately";
     - the President's influence vent;
     - how retooling and the army cap fit.
   - **Watch out:** no sink may feel like a tax.
5. `first-ten`: one coherent first-run flow.
   - **Scope:**
     - which popups pause;
     - guidance modes;
     - "How to Play";
     - unlock hints that name where units come from;
     - text that agrees with itself;
     - how the T-20 s check and the rewind teach.
   - Use the playtest report's specifics.
6. `deep`: the aquatic research branch and the Navy rework.
   - **Scope:**
     - water's unique abilities (it's hard to shoot into water);
     - real risk;
     - industry moved under the sea;
     - currents after flooding (the Drowning);
     - what the Navy becomes;
     - the enemy's answer.
   - **Tie it to early industry:** sinking industry out of reach of the bombardment.
7. `orbit-projects`: projects and orbit.
   - **Scope:**
     - more knowable projects plus several hidden ones;
     - project names in the research tab;
     - orbital combat stations;
     - an extended exosphere skybox when stations are built;
     - satellites in the exosphere, with the reach consequences.
   - **Tie it to the core question:** projects as the long-term reason to industrialize.

## Your paper (Keepers)
- **Location:** write ONE file, `reviews/parliament/industry/<slug>.md`. Edit nothing else. Do not commit.
- **Length:** 1,200–1,800 words.
- **Opening:** 3–5 sentences in character, then your **design**: one coherent system, not a list of loose ideas. For each mechanic give:
  - what the player sees and does;
  - the numbers;
  - the enemy's answer;
  - code hooks with real line numbers;
  - the performance cost;
  - the size (S/M/L);
  - a tenet check.
- **Then:** the 3 hardest problems in your domain and how you solve each.
- **Finish** with your single hot take in 3 sentences.
- **Every design must answer:** would the first playtester have built more, and understood why?

No model names. Refer to the designer as "the President", with no gendered pronouns. Refer to the playtester only as "the first playtester".
