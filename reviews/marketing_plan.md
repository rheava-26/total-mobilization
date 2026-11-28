# TOTAL MOBILIZATION: Demo Marketing Plan

Written 2026-11-28. Built for a solo, non-coding designer. Everything here is doable this week with Claude doing the writing and building.

Honest starting point: you have no audience, the game is one huge HTML file, and the first minute of play is where most people will leave. Marketing cannot fix a bad first minute. So the order of work is: fix the first 30 seconds, record clips, then post. The goal for week one is not "go viral." It is 50 to 200 strangers playing, and 10 of them telling you what happened.

Facts I checked in the repo: the title screen has BEGIN MOBILIZATION, HOW TO PLAY, SCENARIOS, OPTIONS. A tutorial prompt asks how much help you want on every boot. There is a built-in ⏺ RECORD button (key R) that saves a .webm clip with no HUD (v4.7.0). The current version is v4.11.0, "Cinematic Fire". The repo has 138 commits since 2026-10-21 and a long, well-written changelog. Reddit and itch.io rules change often, so re-read each community's rules the day you post.

---

## 1. The hook

**Main pitch (use this everywhere):**

> You have a countdown. Then an alien fleet falls from orbit. Turn your entire nation into a war machine before it lands.

**Alternatives:**

1. *Build ten thousand units, then watch them hold the line. A free browser war game about total mobilization.* (Best for strategy and automation fans.)
2. *They fall from orbit. You have 200 seconds to get ready. Then you watch what you built.* (Best for trailers and short video.)
3. *Research whatever sci-fi you want: plasma, psionics, shapeshifters, antimatter. The alien fleet reads what you built and adapts.* (Best for tech-tree fans.)
4. *A strategy game where the fleet is afraid of your factories.* (Best for curiosity. It comes straight from the parliament story. See section 5.)

What makes it different from other browser strategy: you do not click units around. You set up an economy and a defense, and then the game plays out at scale. That is the "one button, scales with volume" law in CLAUDE.md, and it is your real selling point. Say "no micromanagement" in plain words, because that is what a lot of RTS-tired players want.

---

## 2. Where to post, in order

Post one place per day, not everything on day one. Each post teaches you what to change before the next.

**Step 0 (before any posting): put it on itch.io.** Free HTML5 game, "Play in browser" embed, no download. Itch is where people expect free browser demos, and the page becomes your permanent link. Upload `title.html` zipped as an HTML5 project. Pick the "playable in browser" option. Tags: strategy, war, sci-fi, real-time, singleplayer, base-building, browser. Keep the GitHub Pages link as a backup. Ask a Sonnet agent to check the file works inside an itch iframe (fullscreen button, audio, localStorage).

**Order:**

1. **itch.io page + itch devlog.** Why first: zero risk, no moderators, and the devlog format fits your changelog. Also the best place for the "demo" label.
2. **A few friends or a small Discord, day 1 to 2.** Why: 3 to 5 real people playing before the public does. They find the crashes. Ask them the questions in section 7.
3. **r/WebGames, day 2 to 3.** Why: made for free browser games. Low bar, quick feedback. Check the sidebar rules on the day.
4. **r/playmygame and r/INAT (and r/indiegames "Showcase" style posts), day 3 to 4.** Why: these exist for developers seeking playtesters. Many of them want a short pitch, a link, and a request for feedback. Check each sidebar for required flair or format.
5. **r/incremental_games is a maybe, not a sure thing.** It only fits if you frame the loop honestly. Your game is not an idle clicker, so only post there if a mod-approved format fits. Skip it if unsure.
6. **r/RealTimeStrategy and r/strategygames, day 5 to 7.** Why: your real audience, but the strictest on self-promotion. Many subreddits want you to be an active member, not only a poster, and some limit self-promo to a small share of your activity. Read the rules, comment helpfully on other posts for a few days first, then post with a clip, not just a link. Reddit's general rule of thumb is roughly "no more than about 1 in 10 of your posts should be your own project." Treat that as a guide and obey each sub's written rule.
7. **r/gamedev "Feedback Friday" / "Showoff Saturday" threads.** Why: gamedev subs run weekly threads for exactly this. Post in the thread, not as a top-level post. Also the right place for the devlog-style "how I made this" story.
8. **Short video: TikTok, YouTube Shorts, Instagram Reels.** Why: a clip of 10,000 units firing at falling ships is exactly what short video rewards. Use the ⏺ RECORD button. Post 3 to 5 clips across the week, same clip on all three platforms. Put the link in your profile bio and a pinned comment. Do not expect the link to be clicked from the video itself.
9. **Discord servers.** Join as a person first. Look for: an itch.io community server, indie-dev servers with a "showcase" channel, and server communities for games you resemble (grand strategy, base builders, Mindustry-like automation games). Use only the showcase/self-promo channel. Never DM strangers.
10. **YouTube strategy or small-creator outreach, week 2.** Not this week. Small creators who play browser games and demos can be emailed after you have a stable build and a good trailer. Keep the email to five lines and a link. Do not send keys or ask for coverage; ask "would you like to try it?"
11. **Hacker News "Show HN", week 2 or later.** Your game is a single HTML file with no dependencies and a story about AI-assisted design. HN likes both. But only post it when you are ready to answer comments for hours, and be ready for "is this AI slop?" Do it once, honestly, with the title "Show HN: Total Mobilization, a free browser war game in a single HTML file".

Not yet: Steam. A Steam page needs a fee, a trailer, capsule art and months of lead time. A browser demo that gets feedback is the right step first. Collect an email list or a Discord instead.

---

## 3. The first 30 seconds

What a stranger sees now: a title screen with five menu buttons, a possible intro text sequence, then a tutorial prompt with six modes. That is a lot of choices before anything exciting happens. Most people leave at a menu.

**Goal: in 30 seconds the player sees something fall from the sky and thinks "I want to stop that."**

Ask for these, in this order of value:

1. **Title screen background shows the threat.** A slow loop: the strip of Earth, small cities, and re-entry fireballs falling in the distance. No UI motion needed, just the sky. The subtitle already works: *EARTH STANDS · THE FLEET DESCENDS · HOLD THE LINE*.
2. **One big button for first-timers.** On a first visit, show one button: "BEGIN MOBILIZATION (guided)". The other menu items stay, smaller. Right now the first visit asks the player to pick a tutorial mode from six. A new player cannot judge that. Default new players into "Heavily guided" (baby fleet, survivable first fight) and let them change it later.
3. **Skip the intro text on first load, or cut it to 10 seconds.** Check how long the intro takes. Note the code hides SKIP on the first-ever viewing. For a demo, show SKIP from the start.
4. **Show the countdown and the threat in the first 10 seconds of play.** The HUD already shows `T-45s`. Add one plain line at the top at the start: "Fleet arrives in 3:20. Build. Research. Prepare." Use the game's player-facing style.
5. **Give an early reward.** Within 60 seconds the player should place something and see a number go up. Example: the first power plant placed shows income rising. Check that the Heavily guided steps do this.
6. **Show the re-entry warning with a camera beat.** The game already fires `⚠ RE-ENTRY DETECTED` 12 seconds before landing. Ask for a short camera pan up to the sky at that moment, with the music dropping. This is the best "oh no" moment you have.
7. **A demo label on the title screen:** "DEMO · v4.x · feedback welcome", with the FEEDBACK link made obvious. People who see "demo" forgive roughness.
8. **A "watch a battle" button.** A 60-second auto-play of a large pre-built army against the fleet. Many people only click play if they can see what they will get. The tutorial prompt already lists "Watch a video (coming soon)". A recorded clip, embedded, is a cheap version of this.
9. **Make sure it loads fast and works on a laptop.** A big single file can be slow on weak machines. Add a visible loading bar and a low-effects option on first load if frame rate drops. If a stranger gets 8 fps in the first minute, nothing else matters. (v4.8.0 "The Frame Budget" suggests this has been worked on; test on a weak machine anyway.)

Test it yourself: open the link on your phone or on a friend's computer in a private window, and time how long until something exciting happens. Aim for under 30 seconds.

---

## 4. Trailer and clip beats

Use ⏺ RECORD (game-only mode, no HUD) for raw footage. Record 10 to 20 clips of 15 to 30 seconds each, then ask Claude to describe an edit list; cut it in a free editor (CapCut, DaVinci Resolve, or Clipchamp). Use game audio or one music track you have the rights to. YouTube-backed music is not captured, so add a licensed track.

**30-second trailer shot list:**

| Time | Shot | Source system |
|---|---|---|
| 0-3s | Quiet Earth strip. Text: "You have 3 minutes." | Prep countdown `T-` on screen |
| 3-6s | Quick montage: factories, power plants, cities spreading across the strip. | Build-out, "turn the world into a fortress" |
| 6-9s | Research tree opens, you pick a node. Cut. | Research screen |
| 9-12s | Sky goes red. `⚠ RE-ENTRY DETECTED`. Fireballs fall from space. | Skyfall re-entry |
| 12-16s | Your SAMs, lasers and railguns fire upward, hundreds of tracers. | Ceiling-based air defense, rounds with tails (v4.10) |
| 16-19s | Strategic strike: aim bar, confirm, white flash, mushroom cloud. | Strategic strikes, v4.11 nukes |
| 19-24s | Wide shot: thousands of units, a ground line holding, explosions on every layer. | Mass units, layered explosions |
| 24-27s | Enemy flagship and bombarder wall arrive, huge. | v4.2 "Orbital Fortress", "Wall of Five" |
| 27-30s | Title card: TOTAL MOBILIZATION. "Free demo. Play in your browser." + link. | Title |

**GIF and short-clip moments (each under 10 seconds, loopable):**

1. **The first fireball falling** through the sky layers with the warning banner.
2. **The strike flash:** confirm click, missile climbs and burns, then a white flash and mushroom cloud.
3. **The wall of tracers:** one big air-defense volley at falling ships.
4. **The ground line holding:** thousands of units, no clicks.
5. **Chain explosion:** a bomber or enemy hull dying, burning debris exploding again.
6. **A satellite shattering** into a debris shell in space (v4.11 space blasts).
7. **The fleet withdraws:** the moment survivors lift off and climb out (v4.6.0). This is the happy ending shot.
8. **The AUTOFLEET ADAPTING banner:** text on screen as the fleet changes tactics against your build.
9. **The flagship arrival**, big and slow.
10. **Time-lapse of a city and base growing** over a full prep phase, sped up.

Caption style: one plain line. "This is what 3 minutes of building looks like against the fleet." Not "EPIC". Players trust plain captions.

Check before posting any clip: no UI glitches, no placeholder text, frame rate smooth. A choppy clip is worse than no clip.

---

## 5. Devlog series

You regret not keeping devlogs. The fix: the changelog and parliament chronicle already hold the story. Use the git history (138 commits since 2026-10-21) and the changelog as source. Claude drafts, you edit and approve. Post on itch.io devlog first, then copy to Reddit or a blog if it does well. Aim for one post every 2 to 3 days; the first three can go out this week.

1. **"Why I'm releasing a demo now."** The designer's own words: "I just need to get the demo out there, or I'm never going to get it out." Honest and short. What is in it, what is rough, what you want to know.
2. **"The one rule: the game says yes."** The tenet. The game never nerfs your toys; it makes the enemy scarier. Explain why with one example (the Autofleet getting a plan instead of the player's army being capped).
3. **"The enemy has a plan" (v4.0.0).** Screening fire, blackout, all-out. How the invasion became a visible three-phase attack. Includes a clip of the phase banners.
4. **"The fleet reads what you build" (v4.0.1).** It checks your heaviest element every 45 seconds and counters it. Why this fixed "five wins with one trick."
5. **"The wall of five: building a boss fight out of a fleet" (v4.2.0 / v4.2.1 / v4.4.0).** The flagship, bombarders, point-defense that can be saturated. Shows the "overwhelming enemy" idea in practice.
6. **"Every gun has a ceiling" (v4.3.0).** The atmosphere layers, why a SAM cannot hit the exosphere, and why that makes air defense a puzzle. A good explainer with a diagram.
7. **"Allies, and the rebalance I got wrong twice" (v4.0.2 to v4.0.4).** Honest post about mistakes: an ally system that was too cheap, a flawless two-minute win on zero research, and fixes. Developers like seeing you admit errors.
8. **"A collapse is a setback, not the end" (v4.5.0).** Replacing instant defeat with stacked crises and recovery. This one comes from the designer's own "what it did wrong" list.
9. **"Breaking the fleet: how you win" (v4.6.0).** The fleet withdraws at 15% of its arrival size. Why victory is a retreat you can see.
10. **"Making explosions feel big" (v4.10.0 and v4.11.0).** Rounds that lead, muzzle flashes, layer-specific blasts. Lots of GIFs. This is your most shareable post.
11. **"23 AI councils designed my next update."** The parliament story. See below.
12. **"Teaching a game with no tutorial culture" (v3.100.0 and onward).** Six tutorial modes, the baby fleet, and what you learned from new players being annihilated.

**The AI parliament angle.** `reviews/parliament/chronicle.md` is a real hook. Twenty-three AI "councils" (Air Staff, Navy, Market Council, Command Council, Psionic Conclave, and the enemy fleet itself holding the twenty-third seat) wrote position papers, debated with limited votes, and formed coalitions. The designer is the President who signs or vetoes. The Speaker rulings found real bugs, such as a hidden cap that silently erased old terrain edits, and a fleet scan with no column for aircraft. It is funny and readable. A trimmed version works as devlog 11 and as a standalone post.

**Honest warning about AI involvement.** Expect mixed reactions:
- Many indie game communities are hostile to "AI-made" games. Some Reddit communities and itch.io users will downvote or leave comments like "AI slop" before playing. Some subs ban AI-generated content outright; read each sub's rules.
- Itch.io has a tag and disclosure setting for generative AI. Use it honestly. Hiding AI use and being found out is far worse than disclosing it.
- Other people will be curious, especially in gamedev and AI-adjacent spaces. The parliament story does best there.
- The honest line: you are the designer, and the AI writes the code and drafts proposals; you decide. Do not oversell it as "AI made the game" and do not hide it. Say what is true: "I design it, I'm not a programmer, AI agents write the code, and I veto or sign every change."
- Practical advice: lead the first posts with the game and the clips, not the AI. Put the AI story in a separate devlog people can choose to read. Do not argue in comments. Answer plainly once, then move on.
- Check that any art, music and text in the game are things you may use commercially. If any of it is AI generated or from a library, say so on the store page.

---

## 6. Store page drafts

Written in the game's style: short, declarative, no hype words.

**Short description (itch.io tagline, under 100 characters):**

> Mobilize a nation. Survive the fleet from orbit. A free browser war game.

Alternative:

> An alien fleet falls from orbit. You have one countdown to prepare.

**Long description:**

> **TOTAL MOBILIZATION** is a real-time war game about turning a whole nation into a war machine.
>
> You command one nation on a side-on strip of Earth. A countdown runs. When it ends, the Autofleet drops from orbit. It does not stop.
>
> **Build.** Cover the map in power plants, factories, airbases, shipyards and silos. Place thousands of units. Most of your power comes from what you build.
>
> **Research.** Pick your own sci-fi path: fusion, plasma, directed energy, antimatter, robotics, cloning, psionics, shapeshifters. Combine research to unlock units no single branch can make.
>
> **Strike.** Call ballistic, nuclear, kinetic and antimatter strikes. Each one costs stability.
>
> **Hold.** The fleet has a plan. It opens with screening fire, blacks out your defenses, then drops everything at once. It reads what you build every 45 seconds and sends something to counter it.
>
> **Watch.** You do not steer units one by one. Set up your economy and defenses, then see them fight. Break the fleet to 15% of its landing size and the survivors withdraw.
>
> **This is a demo.** It runs in your browser. It is free. It is rough in places. Tell us what broke.
>
> Features:
> - Prep countdown, then continuous invasion
> - Every weapon has a ceiling, from ground to exosphere
> - Land, sea, air and orbital units
> - Terrain editing and underground construction
> - Six tutorial modes, from fully guided to none
> - Built-in clip recorder (press R)
>
> Controls: mouse and touch. Space pauses.

Check each line against the game before posting. If a feature is not in the build, remove it. Do not list anything you have not seen working.

---

## 7. What to measure, and what to ask

**Measure (itch.io analytics and simple counts):**
- Views to plays: what share of page visitors press Play. Under 20% means the page or thumbnail is the problem.
- Play time per session. If most people leave under 2 minutes, the first 30 seconds is the problem.
- How many get past the first fleet landing. Ask playtesters directly; you cannot see this without adding a counter. If you want one, ask Claude to add a tiny anonymous event log (tutorial mode chosen, time of quit, won or lost) only with a clear notice. Do not collect anything personal.
- Feedback count: number of comments, FEEDBACK button submissions, Discord messages.
- Which post sent the most players (use a different link tag per place, such as `?src=reddit`, if the page allows it).
- Crash and bug reports, and whether they repeat.

Do not obsess over upvotes. 20 people who finish a match matter more than 500 who bounce.

**Ask playtesters (keep it to 5 questions, in a short form or a pinned comment):**
1. What did you think the game was in the first minute? (Tests the hook.)
2. Where did you get stuck or confused?
3. Did you reach the invasion? What happened?
4. What was the best moment? (Gives you clip ideas.)
5. Would you play another match? Why or why not?

Optional: "What did your army or defense look like when you lost or won?" and "Did it run smoothly on your computer? What device?"

Better still, watch two or three people play on a video call without helping them. Note every place they hesitate. That is worth more than any metric.

Reply to every comment in the first week. Fix the top two problems and post an update. That alone makes a small devlog.

---

## 8. Things NOT to do

- **Do not spam.** One post per community. No reposting the same link across subs the same day. No cross-posting to a sub you have never read.
- **Do not break self-promotion rules.** Read each sidebar. If in doubt, message the mods first.
- **Do not hide the AI.** Disclose it on the store page and use itch's AI disclosure. See section 5.
- **Do not argue with critics.** Answer once, politely, with facts. Do not reply to "AI slop" with a long defense.
- **Do not hype.** No "the most epic", "revolutionary", "next-gen". The game's own text style is plain and credible. Keep it.
- **Do not promise features.** No release dates, no "coming soon" lists, no Steam promises. The tutorial's "Watch a video (coming soon)" line should either become real or be removed before launch.
- **Do not post a build you have not tested** on a phone, a weak laptop, and a private browser window.
- **Do not buy followers, reviews, or upvotes.** It is against rules and obvious.
- **Do not wait for perfect.** The goal is to ship the demo. A rough demo with a responsive designer beats a perfect game nobody has seen.
- **Do not change the design tenet to please critics.** If feedback says "too easy", the answer is a scarier enemy, not nerfs. Take feedback on clarity and bugs freely; weigh balance feedback against your own rule.
- **Do not use copyrighted music or art** in the trailer or the game without rights. YouTube-streamed music in the game is fine for play but is not captured in recordings; use a licensed track for trailers.
- **Do not post in many places at once and then disappear.** Plan to be around for the first 48 hours after each post.

---

## This week's checklist

1. Ask Claude for: guided-by-default on first load, shorter or skippable intro, a title-screen sky loop, a DEMO label, and the camera beat on RE-ENTRY.
2. Test on a phone and a weak laptop.
3. Record 10 to 20 clips with R. Pick the best 3 as GIFs and make one 30-second cut.
4. Create the itch.io page with the long description and the AI disclosure.
5. Publish devlog 1 on itch.io.
6. Send the link to 3 to 5 friends. Collect answers to the 5 questions.
7. Post to r/WebGames, then r/playmygame, then the strategy subs with a clip.
8. Post short-video clips, one a day.
9. Reply to every comment. Fix the top two problems. Publish devlog 2 and 3.
10. Update `ROADMAP.md` with what you learned.
