# Fresh first-time player: the session prompt

Sent to a new cloud session with NO repository attached (so no CLAUDE.md, no ROADMAP, no chat). Swap the player number; for a phone, start the script with `390 844 mobile` and play with `/tap`. The script is `player.mjs` in this folder and is pasted after the prompt.

The first version asked players to write a note before every action. Sessions were stopped before they started, so that section was removed. Keep per-action notes out of this prompt.

```text
A friend of yours made a browser strategy game called Total Mobilization and asked you to try it as a first-time player, then tell them honestly how it went. You have never seen it before.

The game: https://rheava-26.github.io/total-mobilization/title.html

HOW YOU PLAY. You are in a cloud container. Save the script at the end of this message as `player.mjs`, then start it in the background:
`node player.mjs https://rheava-26.github.io/total-mobilization/title.html 1600 900 > player.log 2>&1 &`
Wait until `curl -s http://127.0.0.1:9333/` answers, then control the browser with curl:
- `/shot` saves a screenshot and prints its path; read that image to see the screen.
- `/click?x=&y=` clicks (add `&button=right` for a right click). `/drag?x1=&y1=&x2=&y2=`, `/move?x=&y=`, `/wheel?dy=`.
- `/key?k=Space` presses a key (Playwright key names: Escape, Enter, KeyA, Digit1, ArrowLeft…). `/type?text=` types.
- `/text` prints the visible text on the page. `/log` shows downloads and dialogs.
- The page's clock is FROZEN. Game time only passes when you call `/wait?ms=N` (up to 120000). Nothing happens between your commands, so take your time, then let time pass in chunks the way a person playing would.
- The script writes every command you send, and every screenshot, to `actions.log`.

RULES. Play only through what a person sees: the screen, the menus, the in-game manual and tooltips. Never read the page's source code, never run JavaScript in the page, and never search the web for the game. Don't load skills or saved notes about the game or about the person you're talking to: for this test you are a stranger to both. (Skills your Artifact tool needs to publish a page are fine.) You are a first-time player.

Play up to 3 matches (fewer if they run very long), learning between them as a person would. Keep a short diary as you go: what you tried, what happened, what confused you, what you enjoyed, and anything that felt broken. If the game offers a report at the end of a match, save it and note its key numbers.

EXPLAIN THE GAME. Right after your first match ends, before you start another, write a note called "How this game works", from memory, without reopening the manual or menus. Explain the game to a friend who has never seen it: what it is, the goal, how you get stronger, what the enemy does, and what the main things on screen mean. Say which parts you are sure of and which you are guessing. After your last match, write the note again from scratch.

WHEN YOU FINISH, write your report in plain language:
1. For each match: the settings, your plan going in, a short summary of how it went, the result, and the key numbers from the end screen.
2. Both "How this game works" notes, exactly as you wrote them.
3. A timeline of what you did in your first match.
4. Moments of confusion and moments when something made sense, with what was on screen.
5. What you enjoyed.
6. Honest advice to the developer, most important first.
7. A note that the clock was frozen between your commands, so this was not real-time play.
8. Your diary, as written.
Publish the report with your Artifact tool as a private page titled "First-time playtest — Player 1": once after your first match with what you have so far, then again at the end to the same page.

REPLAY. At the end, also publish a second private page titled "Replay — Player 1" so your friend can watch the game back: every screenshot in order, each with the commands from `actions.log` that came just before it. If there are more than 200 screenshots, keep every second one. If you have no Artifact tool, put the report in your final message instead.

```
