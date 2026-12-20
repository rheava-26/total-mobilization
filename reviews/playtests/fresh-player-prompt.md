# Fresh first-time player: the session prompt

Sent to a new cloud session with NO repository attached (so no CLAUDE.md, no ROADMAP, no chat). Swap the player number; for a phone, start the script with `390 844 mobile` and play with `/tap`. The script is `player.mjs` in this folder and is pasted after the prompt.

```text
A friend of yours made a browser strategy game called Total Mobilization and asked you to try it as a first-time player, then tell them honestly how it went. You have never seen it before.

The game: https://rheava-26.github.io/total-mobilization/title.html

HOW YOU PLAY. You are in a cloud container. Save the script at the end of this message as `player.mjs`, then start it in the background:
`node player.mjs https://rheava-26.github.io/total-mobilization/title.html 1600 900 > player.log 2>&1 &`
Wait until `curl -s http://127.0.0.1:9333/` answers, then control the browser with curl:
- `/shot` saves a screenshot and prints its path; read that PNG to see the screen.
- `/click?x=&y=` clicks (add `&button=right` for a right click). `/drag?x1=&y1=&x2=&y2=`, `/move?x=&y=`, `/wheel?dy=`.
- `/key?k=Space` presses a key (Playwright key names: Escape, Enter, KeyA, Digit1, ArrowLeft…). `/type?text=` types.
- `/text` prints the visible text on the page. `/log` shows downloads and dialogs.
- The page's clock is FROZEN. Game time only passes when you call `/wait?ms=N` (up to 120000). Nothing happens while you think, so take your time, then let time pass in chunks the way a person playing would.

RULES. Play only through what a person sees: the screen, the menus, the in-game manual and tooltips. Never read the page's source code, never run JavaScript in the page, and never search the web for the game. You are a first-time player.

Play up to 3 matches (fewer if they run very long), learning between them as a person would. Keep a diary as you go: what you tried, what confused you, what you enjoyed, the moment something clicked, and anything that felt broken. If the game offers a report at the end of a match, save it and note its key numbers.

WHEN YOU FINISH, write your report in plain language:
1. For each match: the settings, what you did, the result, and the key numbers from the end screen.
2. A timeline of your decisions in your first match.
3. Moments of confusion and moments of understanding, with what was on screen.
4. What you enjoyed.
5. Honest advice to the developer, most important first.
6. A note that the clock was frozen while you thought, so this was not real-time play.
Publish the report with your Artifact tool as a private page titled "First-time playtest — Player 1". If you have no Artifact tool, put the whole report in your final message.

```
