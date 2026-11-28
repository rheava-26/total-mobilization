# The Desperation Committee: brief

The game is TOTAL MOBILIZATION, a browser war game. You defend a side-on strip of Earth against an alien Autofleet that drops from orbit. The whole game is one file: `/home/user/total-mobilization/title.html`. Grep it read-only. Do not read it whole.

Also read:
- the design rules near the top of `/home/user/total-mobilization/CLAUDE.md` (the tenet, the One-Button Law, the intended stacking);
- `/home/user/total-mobilization/reviews/parliament/session2/address3.md`.

## What the President (the designer) wants: a Desperation layer
In the President's own words, across two messages:
- "If you're clearly losing, you should have gambits… I like the idea that if you're losing, you can do something fucking absolutely insane."
- "The whole thing is that you don't get to pick this. It's offered to you, and if you have those researches, you can unlock those." The offers should "pop up to you and then you say yes or no. They should come randomly, or more often if you scare your own population. They will allow you to do more bad things if they're more terrified."
- "The damage should be the planet itself." The President's examples:
  - a grey-goo nanite bomb that slowly eats the planet "but maybe stops them now";
  - chemicals in the atmosphere "so only the superhumans survive";
  - nuking Antarctica;
  - filling the atmosphere with smog so the Autofleet can't see what you're building;
  - min-maxing global warming.
- "More realistic ones. Nuclear weapons are not that hard to make. What are all the buildings you could set up to blow up and have it actually do something? You have a nuclear reactor over there? Do you want to overload it?"
- **Prep and interception.** "The most options you really get are things that can be intercepted or require prep, in the mid-game. If you don't get any research, you don't have a whole lot."
- "What if you have a giant plasma [weapon] that just runs across the entire planet? What if you kept letting that thing spin up?"
- More ideas from the President:
  - nukes buried under cities, as a cheap buildable that takes one warhead, so captured cities and stolen production are denied to the enemy;
  - igniting the thermosphere, or the whole atmosphere;
  - nuke-triggered volcanoes;
  - dragging an asteroid into orbit during prep;
  - arming the whole population ("throw entire housing blocks at the enemy");
  - allies pouring in money if you've already invested in them.
- **No capitulation.** "Even during the last days of World War II, arms production in Germany went up. You should work harder." At low stability, Total War production should kick in: units print faster but cost 10× the resources, or need less manpower, or you can demand more influence.
- **How stability is lost.** "The only real way you should lose stability now is by having your buildings or units destroyed. Not from your own weapons, because then you could just tank your stability artificially. No, you have to lose first. Or use decisions. Or special buildings: use psionics to terrify everyone into compliance."
- **Positive stability should also pay**, for example "stability armour". Comms towers already raise the stability cap.
- **Not free.** "Some things are locked because people won't let you do that. It's total mobilization, but right now you get all that for free. This should not be something you freely get. This would go so well with the market and command parts: people don't want to give all their rights up to companies. What if you have no other choice?"
- **Loss screens.** Special loss screens for desperate endings "would be very cool".
- **Drone pilots, a separate fix in the same spirit.** EMPs must really fry drones: "I had thousands. My drones didn't even flinch." Thousands of autonomous drones should need EITHER trained pilots ("you can't print out 7 billion drones if you don't have anyone able to pilot them"; "different types of training… can shape how your thing goes") OR autonomy that can be hacked and counter-hacked by smart AIs. Wingman drones and drones that talk to each other are also on the table.

## The rules you must respect
- The tenet: YES to the power fantasy; difficulty comes from the enemy; a real cost, not a cap.
- The One-Button Law: offers are yes or no; there is no micromanagement.
- The ground is a one-dimensional line, and its depth is vertical.
- Desperate measures cost the PLANET and the SOCIETY: what you destroy and what you become. Never a cheap loss screen.
- Gambits are gated by the research you already have, offered randomly, and offered more often as stability falls.

## Your output
Write your own paper to `/home/user/total-mobilization/reviews/parliament/desperation/<your-slug>.md`, under about 2,500 words. Your lens is in your summons. Include:
1. **A short in-character opening**, about 100 words.
2. **The ladder.** How offers appear: thresholds, randomness, how scaring your own people speeds them up, and the yes/no flow. Say what stays the same and what is new in the code. Grep `G.stab`, `stabCap`, `effStab`, the event engine (`EVENTS_LIVE`), and the society states (`society(`).
3. **10–15 gambits in your lens.** For each:
   - name;
   - plain description;
   - real-science basis (or SCI-FI with an internal logic);
   - research or building gate;
   - prep or interception window;
   - what it does to the enemy;
   - what it costs the planet and society;
   - its special loss or ending screen, if any;
   - rough build size.
4. **One hot take.**

Keep it plain: the President listens to these through text-to-speech. Never edit any file except your own paper.

Reply in under 80 words: the path, and your three best gambits.
