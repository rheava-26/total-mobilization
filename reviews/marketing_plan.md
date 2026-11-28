# TOTAL MOBILIZATION: Demo Marketing Plan

Written 2026-11-28 for a solo, non-coding designer. Doable this week, with Claude doing the writing and the build requests.

Honest starting point: you have no audience, the game is one huge HTML file, and the first minute of play decides most visits. Marketing cannot fix a bad first minute, so the order is: fix the first 30 seconds, record clips, then post. Week-one goal is not "go viral." It is 50 to 200 strangers playing and 10 telling you what happened.

Facts checked in the repo: the title screen has BEGIN MOBILIZATION / HOW TO PLAY / SCENARIOS / OPTIONS; a tutorial prompt offers six modes on every boot; a built-in ⏺ RECORD button (key R) saves a .webm clip with no HUD (v4.7.0); current version is v4.11.0 "Cinematic Fire"; 138 commits since 2026-10-21. Subreddit and itch.io rules change, so re-read each one on the day you post.

---

## 1. The hook

**Main pitch:**

> You have a countdown. Then an alien fleet falls from orbit. Turn your whole nation into a war machine before it lands.

**Alternatives:**
1. *Build thousands of units, then watch them hold the line. A free browser war game.* (Strategy and automation fans.)
2. *They fall from orbit. You have three minutes. Then you see what you built.* (Trailers and short video.)
3. *Research the sci-fi you choose: plasma, psionics, antimatter, shapeshifters. The fleet reads what you build and adapts.* (Tech-tree fans.)
4. *A strategy game where the enemy fleet is afraid of your factories.* (Curiosity. Comes from the parliament story.)

Your real differentiator is "no micromanagement": you set up the economy and defenses, and the fight scales with volume. Say that in plain words.

---

## 2. Where to post, in order

One place per day, not everything at once. Each post teaches you what to fix before the next.

1. **itch.io (page + devlog).** Free HTML5 game, "play in browser." It is where people expect free browser demos, and it gives you a permanent page. Zip `title.html`, tag it strategy, war, sci-fi, real-time, singleplayer, browser. Ask a Sonnet agent to confirm it works in itch's iframe (fullscreen, audio, localStorage). Keep the GitHub Pages link as backup. Use itch's AI disclosure setting honestly.
2. **3 to 5 friends or a small Discord, day 1 to 2.** They find crashes before strangers do. Ask the section 7 questions.
3. **r/WebGames, day 2 to 3.** Built for free browser games; low bar, quick feedback.
4. **r/playmygame and r/INAT, day 3 to 4.** These exist for developers who want playtesters. Expect rules on title format and flair. Read the sidebar.
5. **r/indiegames, r/RealTimeStrategy, r/strategygames, day 5 to 7.** Your real audience, and the strictest on self-promotion. Many subs expect you to be a regular member, and a common rule of thumb is that self-promotion should be a small share of your posts. Comment helpfully for a few days first. Post a clip, not a bare link. If unsure, message the mods.
6. **r/gamedev weekly showcase threads (Feedback Friday, Showoff Saturday).** Post inside the thread, not as a top-level post. Best home for the "how I made this" story.
7. **Short video: TikTok, YouTube Shorts, Reels.** Thousands of units shooting falling ships is exactly what short video rewards. Post 3 to 5 clips across the week, the same clip on all three. Link in your bio and a pinned comment.
8. **Discord showcase channels.** Join first, read the rules, use only the self-promo or showcase channel: itch.io's community server, indie-dev servers, servers for games you resemble (grand strategy, base builders, automation games). Never DM strangers.
9. **Week 2: small YouTube creators who play browser games and demos.** Five-line email and a link. Ask "want to try it?", not "will you cover it?"
10. **Week 2 or later: Show HN.** A single-file game with an AI-design story suits HN, but only post when you can answer comments for hours, and expect "is this AI slop?" Title: "Show HN: Total Mobilization, a free browser war game in a single HTML file."

Not yet: Steam. It needs a fee, capsule art, a trailer and months of lead time. A feedback-driven browser demo is the right step first. Collect a Discord or mailing list instead.

---

## 3. The first 30 seconds

Now a stranger meets five menu buttons, maybe an intro, then a six-way tutorial choice before anything exciting happens. A new player cannot judge "Heavily guided vs Streamlined vs Oversight." **Goal: within 30 seconds the player sees something fall from the sky and thinks "I want to stop that."**

Ask for, in order of value:

1. **Guided by default for first-time visitors.** One big button: BEGIN MOBILIZATION. No tutorial menu. Use the baby-fleet guided mode (v3.100.0) so the first fight is real but survivable. Keep the other modes in Options.
2. **Cut or make skippable the intro.** SKIP is currently hidden on the very first viewing. For a demo, show SKIP immediately and keep the intro under 10 seconds.
3. **Title screen shows the threat.** A slow loop of the Earth strip with re-entry fireballs falling in the distance. The subtitle already works: EARTH STANDS · THE FLEET DESCENDS · HOLD THE LINE.
4. **One plain line at the start of play:** "The fleet lands in 3:20. Build. Research. Prepare." Show it with the `T-` countdown.
5. **A reward inside 60 seconds.** The first placed building visibly raises an income number.
6. **A camera beat on `⚠ RE-ENTRY DETECTED`.** A short pan up to the sky, music ducking, fireballs falling. This is your best "oh no" moment.
7. **A DEMO label** on the title screen with the FEEDBACK link made obvious. People forgive roughness in a demo.
8. **A "watch a battle" button.** Replace "Watch a video (coming soon)" with a recorded clip of a big fight, or remove the line. Never ship "coming soon."
9. **Speed.** Test on a weak laptop and a phone. If a stranger gets 8 fps in the first minute, nothing else matters. Add a low-effects choice if frame rate drops.

Test yourself: open the link in a private window on someone else's computer and time how long until something exciting happens.

---

## 4. Trailer and clip beats

Record raw footage with ⏺ RECORD (game-only mode, no HUD). Record 10 to 20 clips of 15 to 30 seconds. Ask Claude for an edit list, then cut it in a free editor (CapCut, DaVinci Resolve, Clipchamp). Add a track you have rights to; in-game YouTube music is not captured.

**30-second trailer:**

| Time | Shot | System |
|---|---|---|
| 0-3s | Quiet Earth strip. Text: "You have 3 minutes." | Prep countdown |
| 3-6s | Fast montage: factories, power plants, cities spreading. | Build-out |
| 6-9s | Research tree opens, a node is chosen. | Research |
| 9-12s | Sky reddens. `⚠ RE-ENTRY DETECTED`. Fireballs fall from orbit. | Skyfall |
| 12-16s | Hundreds of tracers rise from SAMs, lasers, railguns. | Air defense, v4.10 rounds |
| 16-19s | Strike: aim bar, confirm, white flash, mushroom cloud. | Strategic strike, v4.11 |
| 19-24s | Wide shot: thousands of units, ground line holding, blasts on every layer. | Mass combat |
| 24-27s | The flagship and bombarder wall arrive. | v4.2 Orbital Fortress |
| 27-30s | Title card + "Free demo. Play in your browser." + link. | Title |

**GIF moments** (under 10 seconds, loopable):
1. The first fireball falling through the sky layers, with the warning banner.
2. The strike: confirm, climb, burn, flash, mushroom cloud.
3. A wall of tracers hitting falling ships.
4. A ground line of thousands holding with no clicks.
5. Burning debris from a dead hull exploding again.
6. A satellite shattering into a glittering debris shell in space.
7. The fleet withdrawing: survivors lifting off and climbing out (v4.6.0). The happy-ending shot.
8. The `⚠ AUTOFLEET ADAPTING` banner as the fleet counters your build.
9. The flagship arriving, huge and slow.
10. A sped-up prep phase: a base growing from nothing.

Captions: one plain line, e.g. "This is what three minutes of building looks like." No "EPIC." Do not post choppy clips.

---

## 5. Devlog series

You regret not keeping devlogs. The changelog and parliament chronicle already hold the story, and Claude can draft from them. Post on itch.io first, then Reddit if one does well. Publish the first three this week, then one every 2 to 3 days.

1. **Why I'm releasing a demo now.** Your own words: "I just need to get the demo out there, or I'm never going to get it out." What is in it, what is rough, what you want to know.
2. **The one rule: the game says yes.** The tenet. The game never nerfs your toys; it makes the enemy scarier. One concrete example.
3. **The enemy has a plan (v4.0.0).** Screening fire, blackout, all-out. How the invasion became a visible three-phase attack. Use clips of the banners.
4. **The fleet reads what you build (v4.0.1).** Every 45 seconds it checks your heaviest element and counters it. Why this ended "win five times with one trick."
5. **The wall of five (v4.2.0 to v4.4.0).** The flagship, bombarders and point defense that can be saturated. A boss fight made from a fleet.
6. **Every gun has a ceiling (v4.3.0).** Atmosphere layers and why a SAM cannot hit the exosphere. A diagram post.
7. **The rebalance I got wrong twice (v4.0.2 to v4.0.4).** Allies were too cheap; a flawless two-minute win on zero research proved it. Admitting mistakes earns trust.
8. **A collapse is a setback, not the end (v4.5.0).** Replacing instant defeat with stacked crises and recovery. This was on your own "what it did wrong" list.
9. **Breaking the fleet: how you win (v4.6.0).** The fleet withdraws at 15% of its arrival size. Why victory is a retreat you can see.
10. **Making explosions feel big (v4.10.0, v4.11.0).** Rounds that lead, muzzle flashes, blasts per layer. Many GIFs. Your most shareable post.
11. **Teaching a game with no tutorial culture (v3.100.0).** Six modes, the baby fleet, and what happened when new players were annihilated.
12. **Twenty-three AI councils designed my next update.** The parliament story. See below.

**The parliament angle.** `reviews/parliament/chronicle.md` is a genuine hook and is well written. Twenty-three AI "councils" (Air Staff, Navy, Market, Command, Psionic Conclave, and the enemy fleet itself in the twenty-third seat) write position papers, debate on a limited vote budget, and form coalitions. You are the President who signs or vetoes. It is funny, it found real bugs (a hidden cap that silently erased old terrain edits; a fleet scan with no column for aircraft), and it makes your design rule vivid. The Pacing Secretariat withdrawing its own bill under the constitution is a good anecdote. Trim it into one post and a thread.

**How audiences may react to AI involvement, honestly:**
- Many indie and gaming communities are hostile to AI-made games. Expect "AI slop" comments before anyone plays, downvotes, and some subs that ban AI content outright. Read each sub's rules.
- Gamedev, AI-curious and HN audiences are more receptive, and the parliament story does best there.
- Disclose. Use itch's AI disclosure. Hiding it and being found out is far worse than saying it.
- Say what is true: you design and decide, you are not a programmer, AI agents write the code and draft proposals, and you sign or veto every change. Do not oversell it as "AI made the game."
- Lead early posts with the game and the clips. Put the AI story in its own devlog that people can choose to read.
- Do not argue in comments. Answer once, plainly, then move on.
- Check that every piece of art, music and text in the game is usable commercially, and disclose any that is AI-generated.

---

## 6. Store page drafts

**Tagline (itch.io, under 100 characters):**

> Mobilize a nation. Survive the fleet from orbit. A free browser war game.

Alternative: *An alien fleet falls from orbit. You have one countdown to prepare.*

**Long description:**

> **TOTAL MOBILIZATION** is a real-time war game about turning a whole nation into a war machine.
>
> You command one nation on a side-on strip of Earth. A countdown runs. When it ends, the Autofleet drops from orbit. It does not stop.
>
> **Build.** Cover the map in power plants, factories, airbases, shipyards and silos. Place thousands of units. Most of your power comes from what you build.
>
> **Research.** Choose your own sci-fi path: fusion, plasma, directed energy, antimatter, robotics, cloning, psionics, shapeshifters. Combined research unlocks units no single branch can make.
>
> **Strike.** Launch ballistic, nuclear, kinetic and antimatter strikes. Each one costs stability.
>
> **Hold.** The fleet has a plan. It opens with screening fire, blacks out your defenses, then drops everything at once. Every 45 seconds it reads what you built and sends something to counter it.
>
> **Watch.** You do not steer units one by one. Set up your economy and defenses, then see them fight. Break the fleet to 15% of its landing size and the survivors withdraw.
>
> **This is a demo.** It runs in your browser and it is free. It is rough in places. Tell us what broke.
>
> - Prep countdown, then continuous invasion
> - Every weapon has a ceiling, from the ground to the exosphere
> - Land, sea, air and orbital units
> - Terrain editing and underground construction
> - Six tutorial modes, from fully guided to none
> - Built-in clip recorder: press R
>
> Mouse and touch. Space pauses.

Check every line against the build before posting. Remove anything you have not seen working.

---

## 7. What to measure, and what to ask

**Measure** (itch analytics and simple counts):
- Page views to plays. Under about 20% means the thumbnail or page is the problem.
- Average play time. Most leaving under 2 minutes means the first 30 seconds is the problem.
- How many reach the first landing and how many finish a match. Ask playtesters; if you want hard numbers, ask Claude for a tiny anonymous event count (tutorial mode, time of quit, win or loss) with a visible notice and nothing personal.
- Comments, FEEDBACK submissions and Discord messages.
- Which post sent players, using a separate link tag per place if possible.
- Bug reports, and which repeat.

Ignore upvotes. Twenty people who finish a match beat 500 who bounce.

**Ask playtesters (five questions):**
1. What did you think this game was in the first minute?
2. Where did you get stuck or confused?
3. Did you reach the invasion? What happened?
4. What was the best moment?
5. Would you play another match? Why or why not?

Also: "What did your base look like when you won or lost?" and "What computer and browser, and did it run smoothly?"

Best of all, watch two or three people play over a video call without helping. Note every hesitation. Reply to every comment in week one, fix the top two problems, and post an update. That is itself a devlog.

---

## 8. Things NOT to do

- **Do not spam.** One post per community, no same-day reposts, no cross-posting to subs you have not read. Obey each self-promotion rule.
- **Do not hide the AI.** Disclose it. Do not argue with critics.
- **Do not hype.** No "epic," "revolutionary," "next-gen." Your plain player-facing style is more credible.
- **Do not promise.** No dates, no "coming soon," no Steam promises.
- **Do not post an untested build.** Test a phone, a weak laptop and a private window first.
- **Do not buy followers, upvotes or reviews.**
- **Do not use music or art you lack rights to** in the game or trailer.
- **Do not post and vanish.** Be around for the first 48 hours after each post.
- **Do not wait for perfect.** A rough demo with a responsive designer beats a perfect game nobody has seen.
- **Do not bend the tenet to please critics.** Take feedback on clarity and bugs freely. If players say "too easy," the answer is a scarier enemy, not a nerf.

---

## This week's checklist

1. Ask Claude for: guided by default on first load, skippable short intro, title sky loop, DEMO label, camera beat on RE-ENTRY.
2. Test on a phone and a weak laptop.
3. Record 10 to 20 clips with R. Pick 3 GIFs and cut one 30-second trailer.
4. Create the itch.io page with the long description and AI disclosure.
5. Publish devlog 1. Send the link to 3 to 5 friends.
6. Post to r/WebGames, then r/playmygame, then the strategy subs with a clip. One short video a day.
7. Reply to everything. Fix the top two problems. Publish devlogs 2 and 3.
8. Update `ROADMAP.md` with what you learned.
