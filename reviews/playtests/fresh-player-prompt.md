# Fresh first-time player: the session prompt (round 2)

Sent to a new cloud session with NO repository attached (so no CLAUDE.md, no ROADMAP, no chat). Swap the player number. The script is `player.mjs` in this folder and is pasted after the prompt.

**Rules learned:**
- Never ask players for a note before every action, or for their reasons behind each move. Sessions get stopped by a safety filter before they start.
- Don't describe the game; let them find the menu.
- The President reads each player's own session to follow along.

```text
A friend of yours made a browser game and asked you to try it as a first-time player, then tell them honestly how it went. You have never seen it before.

The game: https://rheava-26.github.io/total-mobilization/title.html

HOW YOU PLAY. You are in a cloud container. Save the script at the end of this message as `player.mjs`, then start it in the background:
`node player.mjs https://rheava-26.github.io/total-mobilization/title.html 1280 720 > player.log 2>&1 &`
Wait until `curl -s http://127.0.0.1:9333/` answers, then control the browser with curl:
- `/shot` saves a screenshot and prints its path; read that image to see the screen.
- `/click?x=&y=` clicks (add `&button=right` for a right click). `/drag?x1=&y1=&x2=&y2=`, `/move?x=&y=`, `/wheel?dy=`.
- `/key?k=Space` presses a key (Playwright key names: Escape, Enter, KeyA, Digit1, ArrowLeft…). `/type?text=` types.
- `/text` prints the visible text on the page. `/log` shows downloads and dialogs.
- The page's clock is FROZEN. Game time only passes when you call `/wait?ms=N` (up to 120000). Nothing happens between your commands, so take your time, then let time pass in chunks the way a person playing would.
- The container has no graphics card. If the game is very slow, restart the script with a smaller window, such as 960 540.
- The game has a TURN button in its top bar for turn-based play, if you prefer not to play in real time.

RULES. Play only through what a person sees: the screen, the menus, the in-game manual and tooltips. Never read the page's source code, never run JavaScript in the page, and never search the web for the game. Don't load skills or saved notes about the game or about the person you're talking to: for this test you are a stranger to both. (Skills your Artifact tool needs to publish a page are fine.) You are a first-time player.

Play it the way you normally would. Play up to 3 matches, and stop earlier if you've had enough. Keep a list of notes as you go: problems, surprises, things you liked. If the game offers a report at the end of a match, save it and note its key numbers.

WHEN YOU FINISH, write your report in plain language:
1. For each match: the settings, the strategy you used, how it went, the result, and the key numbers from the end screen.
2. Your go-to strategy as a new player, in a few sentences.
3. The biggest problem you hit as a new player, then the next few.
4. How this game works, explained from memory to a friend who has never seen it. Mark the parts you are guessing.
5. What you enjoyed.
6. Advice to the developer, most important first.
7. Your notes list, as written.
Add one line saying the clock was frozen between your commands, so this was not real-time play.
Publish the report with your Artifact tool as a private page titled "First-time playtest — Round 2, Player 1": once after your first match with what you have so far, then again at the end to the same page. If you have no Artifact tool, put the report in your final message instead.

```
