# Playing alongside agent levies on your own PC (co-op)

This is a handoff for a Claude Code session running ON THE PLAYER'S PC (Windows), in a clone of
`rheava-26/total-mobilization`, branch `worktree-levy-stardust`. The cloud session that built agent mode cannot
reach the PC, so the PC's own session does the setup. Read `README.md` in this folder first.

Status: agent mode has run on a dedicated server with NO human client connected; single player is new (see Single player below). Co-op with a human
in the world is untested. Treat the first session as a test: watch the server log, and stop at the first error.

## What the player wants
- Join the agents' world from her own Terraria (tModLoader, her own mod list: Calamity, Magic Storage and her
  quality-of-life mods), watch them, and give advice in chat.
- Pvt. Ada (Opus) first. The four Haiku squadmates (Montiago, Calypso, Jeremy, Sydney) can join later.
- No freeze-frames while she plays (she cannot pause a multiplayer world either).

## Pieces
1. **Mod**: Levy 3.1.22 or later in her Mods folder, enabled with her usual mods.
2. **World**: `AdaWorld.zip` (sent in chat): `AdaCmp.wld` and `AdaCmp.twld` go in
   `Documents/My Games/Terraria/tModLoader/Worlds/`. `notes/a1.txt` .. `a5.txt` are the agents' own notes.
   It is a medium world (6400 x 1800). Ada is levy id 1; the squad are levy ids 2-5.
3. **Agent mode on**: agent mode runs only in a dedicated-server process (`Main.dedServ`). tModLoader's
   Host & Play starts one, so: Mod Configuration → Levy → `AgentMode` on (server config), or the run file
   `<tModLoader save dir>/Levy/AgentMode.json`:
   ```json
   {"enabled": true, "port": 9330, "pauseOn": "none", "pauseUnattended": "0", "selfStep": "1", "record": "1"}
   ```
   `pauseOn: "none"` keeps the world running for the player. `record` keeps a replay. The run folder is `<save dir>/Levy/AgentRuns/run-<time>/`; the server writes
   the admin token and agent tokens into its `tokens.json` (see README: `/admin/*`). Check the value types against
   `Levy/Common/Agents/Link/AgentMode.cs` before relying on them.
4. **Bind Ada** once the world is hosted (from the PC, admin token from `tokens.json`):
   `POST http://127.0.0.1:9330/admin/add_agent {"id":"a1","name":"Pvt. Ada","levy_id":1}` → `"rejoined": true`.
   Then copy `notes/a1.txt` into the run folder's `notes/a1.txt`.
5. **Run Ada**: `run_agent.sh <run folder>/tokens.json a1` with `SUPERVISE=1 HEADLESS=1 WIKI=1
   MODEL=claude-opus-5-5 WALL_S=<seconds>` (EFFORT optional). Needs bash (Git Bash or WSL), `python3` on PATH
   (the MCP bridge `levy_agent_mcp.py`), and the `claude` CLI signed in to the player's own plan.
   `TEAM="a1 Pvt. Ada; Eve (the commander, a human player)"` tells her who is there.
   Then, to hear the agents, start the voice player after the agents are running (see Voices below): `py -3 levy-mod/tools/agents/voice/voice_play.py --tokens <run folder>/tokens.json`.
6. **Talking**: the player types in normal chat.
   - A line that names no agent wakes every agent (a `chat` event). A line that names one (`@a1`, `@Ada`, `Pvt. Ada`) wakes that agent only. A quick run of lines from one player (up to 5 s apart) arrives as one event.
   - Right-click an agent levy: the chat box opens holding `@<name> `. The levy's own talk window does not open for an agent levy, so it offers no Levy orders, no gear window and no ammo hand-over (co-op and single player). Hovering an agent levy shows its name, its life and "Right-click to chat". The server also refuses a gear swap, dye swap, handed ammo or call-over packet for an agent levy.
   - An agent's line shows its name in the agent's own colour and the words in white, and the words appear over the levy's head (long lines are shortened there, never in chat). An agent's line wakes another agent only when it names it with `@`.
   - `POST /admin/say {"text": "..."}` posts a line as "High Command" (red name) and wakes every agent.
   - Off by default: the agent levies stay under "AgentCommander" and never follow, hop to or take orders from a player. With the option on (server config `AgentAttachCommander`, `LEVY_AGENT_ATTACH=1` or `"attachCommander": true`) the first player who joined is listed as their commander while they are in the world (a name only: no Levy order moves an agent body); when the player leaves they go back to "AgentCommander".
   - Status and the agent prompt state whether the world ever freezes for the agent (`pauseOn`) and that a player sees everything in real time. A freeze-frame also freezes the player's world.

## How the agents look and sound

An agent body is a levy with a player's look: gender (the hurt sound follows it, as a player's does), skin variant and colour, hair style and colour, eyes, shirt, undershirt, pants and shoes. A new agent gets a look rolled once from its levy id (so it is the same every time); give `"appearance"` on `spawn_agent` / `add_agent` to choose, and change it any time with `set_appearance`; it is saved with the levy and sent to every client. Ordinary levies are never touched.

```
POST /admin/spawn_agent   {"id": "a1", "name": "Pvt. Ada", "appearance": "a1"}              # the table below by agent id ("random" rolls one)
POST /admin/spawn_agent   {"id": "a9", "appearance": {"gender": "female", "hair": 8, "hair_color": "#5a2a1c", "shirt_color": [95,107,58]}}
POST /admin/set_appearance {"agent": "a1", "preset": true}                                   # apply the table's look to a running agent
POST /admin/set_appearance {"agent": "a1", "hair": 12, "eye_color": "#3c6e50"}               # change only what is named
```
Fields: `gender` (male / female) or `male` (bool); `skin_variant` 0..9 (men 0-3 and 8, women 4-7 and 9); `skin_color`, `hair_color`, `eye_color`, `shirt_color`, `undershirt_color`, `pants_color`, `shoe_color` as `"#rrggbb"` or `[r,g,b]`; `hair` 0..50 (the character creator's style number minus one). Anything left out of a new agent's `appearance` is rolled; anything left out of `set_appearance` stays.

The looks the agents chose (the table to use; the hair numbers are the nearest vanilla styles to what each described, picked without a screenshot, so change them with `set_appearance` if one is off):

| id | name | who | hair (style, colour) | clothes (shirt / undershirt / pants / shoes) |
|---|---|---|---|---|
| a1 | Pvt. Ada | woman, skin 4 | 8, dark auburn `#5a2a1c` (a short bob) | olive-green tunic `#5f6b3a` / teal accent `#2f8f8a` / brown trousers `#6b4a2f` / dark boots `#2b2b2b` |
| a2 | Pvt. Montiago | man, skin 0 | 1, dark brown `#3a2a1c` | plain soldier's outfit `#6f6a58` / `#9a9482` / `#54503f` / `#403224` |
| a3 | Pvt. Calypso | woman, skin 5 | 11, dark brown `#3a2a1c` (short, practical) | plain soldier clothes `#6e6a5a` / `#8a8672` / `#4f4a40` / `#3b2f26` |
| a4 | Pvt. Jeremy | man, skin 1 | 3, brown `#6e4628` | private's uniform in tin and grey `#8a8f95` / `#aab0b5` / `#5f646a` / `#3a3d40` |
| a5 | Pvt. Sydney | woman, skin 6 | 10, light brown `#96643a` (short) | olive and tan soldier's coat `#7a7a4a` / `#b59a6a` / `#8c7a55` / `#4a3a2a` |

## Voices

The agents' chat lines can be spoken aloud on your PC, each agent in its own voice (Piper, free and offline; nothing is sent anywhere). The game does not play the speech: a small script next to it does, so it works for Host & Play and for single player alike.
All of it is in `levy-mod/tools/agents/voice/`; run the scripts with `py -3` in Git Bash or a terminal on Windows (`python3` elsewhere).
1. **Set up once.** `py -3 voice_setup.py` lists what it will download (the Piper program, about 20 MB, and 12 voices, about 63 MB each, 760 MB in all; `--voices grace,ryan` takes only some) and asks before it starts. Run it again any time: it only fetches what is missing. Everything lands in `voice/piper_data/`.
2. **Try it.** `py -3 voice_play.py --test "Hello, this is a test." --voice grace` speaks one line.
3. **Start it** after the agents are running, with the run folder's tokens file: `py -3 voice_play.py --tokens <run folder>/tokens.json` (the run folder is where `tokens.json` was written; with no `--tokens` it takes the newest run it can find). It speaks each line in order, one at a time, and says in the window what it is speaking. Ctrl+C stops it. A line that waited more than 40 seconds is skipped (`--max-age`); lines said before you started are not replayed (`--from-start` does).
4. **Voices are the agents' choice.** Each agent has a default voice and is invited to pick its own once with the `set_voice` tool (called with nothing, it lists the voices with a plain description each). You can set one yourself: `POST /admin/set_voice {"agent": "a1", "voice": "ryan"}`. The choice is saved with the agent, so it keeps it after a restart. The list is in `voices.json`.
5. **Mute and volume.** The first run makes `voice/voice_config.json`; edit it while the player runs and it takes effect on the next line. Per agent: `"agents": {"a2": {"mute": true, "volume": 0.6}}`. `"volume"` is the overall level. `"distance"` fades an agent's voice with its distance to you (full volume within 40 tiles, quieter out to 120, skipped beyond); set `"max_tiles": 0` to hear everyone at full volume wherever they are. Quick mute: `--mute a1,a2` on the command line.
The speech feed the player reads is `GET /admin/speech?since=<seq>` (admin token only; agents cannot see it).

## Wormhole Potions and the map

With a Wormhole Potion in the bag, the fullscreen map offers "Teleport to <name>" on an agent's head icon (as it does for a teammate); a click lands the player beside the levy and uses one potion. In multiplayer the client asks the server, which checks the player is alive and holds the potion and the levy is an agent with a body. Ordinary levies are not offered.

## First chat for Ada (the player's own words, to send when she starts)
"Avoid NEVER rules. Exploration is a major part of this game, so explore, just be aware. Digging into a hole and
doing nothing all night is redundant. Make a wooden bow. Make pumpkin armor, it's better than iron armor."

## Single player
Agent mode also runs in a single-player world, in the same game process as the player. There is no network: levies are drawn from their true positions, the game updates the world itself, and the player is the commander of the agent levies.
1. Turn it on: put `AgentMode.json` in the save folder (`<tModLoader save dir>/Levy/AgentMode.json`, the same file as on the server: `{"enabled": true, "port": 9330, "record": "1"}`), or switch on Mod Configuration, Levy, `AgentMode`. `LEVY_AGENTMODE=1` also works.
2. Start a single-player world. The chat says the link is listening on `127.0.0.1:<port>` and where `tokens.json` is; the run folder is `<save dir>/Levy/AgentRuns/run-<time>/`.
3. Add an agent as before: `POST http://127.0.0.1:9330/admin/add_agent {"id":"a1","name":"Pvt. Ada","levy_id":1}` (or `spawn_agent`), then `run_agent.sh <run folder>/tokens.json a1`.
What is different from a server:
- The world is never self-stepped and no stand-in commander exists. While you pause the game (the vanilla pause, a menu with autopause, a window that lost focus) nothing runs for the agents: `status` says the game is paused by the player, `wait_for_event` reports `world_paused`, and a call that acts waits for you to unpause (at most 12 s, then it answers that the game is paused).
- Freeze-frames are off unless the run sets `pauseOn` (you are playing; a freeze-frame also freezes you). With `pauseOn` set, a freeze-frame skips the world update (not `Main.gamePaused`), ends when the agent answers, on the "Resume agent freeze-frame" key (Controls, default Pause) or after at most 30 s.
- Your own chat lines reach the agents as chat events; an agent's `say` shows in your chat and over its levy. The quick-chat keys send their line as your own chat line.
- Agent levies always count as yours (`attachCommander` and `selfStep` and `pauseUnattended` are ignored in single player); that is a name only, no Levy order moves them.
- The agents' light is still the mod's estimate, not the game's lighting (the game lights only the screen around you). A map ping is not heard in single player; emotes are.
- Port: use a different `port` than a dedicated server running at the same time. The link listens only on 127.0.0.1.
Test plan for a first session on the PC: `SP_TEST.md`.

## Known limits today
- Agents drop items (body_drop) and hand them to a squadmate or a player (body_give: walk up, throw; the other picks it up like any item).
- Agents dig the way a player does with Smart Cursor (body_dig_hold: hold the pickaxe and a direction); body_mine and dig_to remain for single blocks and a planned passage.
- A held direction with jump (body_hold with jump) climbs a ledge in one hold.
- Wormhole Potions work agent to agent only: an agent can wormhole to a squadmate's agent body. A human player as the target (and a human using one to reach an agent) is a later feature.
- A death event names its cause (the creature, a fall of N tiles, lava, drowning, a tile hazard, damage over time with the debuffs, or says no source was recorded) with the HP a moment before, the place, the clock and who was near; a body that left the world without dying says "did NOT die" and why (reserve, its NPC slot reused, a cleanup).
- Crafting answers even when a mod's recipe hook throws for the body (the menu and the craft are then worked out by hand); a game fault is named to the agent and its stack is in server.log once.
- `peek_chest` lists a nearby chest's contents read only (within reach, or seen within 24 tiles; `radius` up to 60). `script_status details=true` gives a queue's every step outcome; the default answer is compact.
- A body picks up items like a player: whatever is in its grab range (38 px, plus what its gear adds) is pulled toward it, goes into the bag when it touches the body, and a popup with the item's name shows over its head.
- Agents see a server-side light estimate (torches about 20 tiles, sky light above ground), not the client's lighting.
- Companion play (README, "Companion play"): the agent sees you in `status` (People line), hears when you come close, get hurt, die, change biome, ping the map or emote, and can `follow` or `join` you. Assign the seven "Quick chat" keys in Mod Controls for one-key lines. Every ten minutes of game time each agent writes a check-in to `<run folder>/feedback/<id>.txt` (what it wants to do next, what bugs it): `LEVY_AGENT_CHECKIN_MIN` / `"checkInMin"` in the run file, 0 turns it off.
- Magic Storage (README, "Shops, Magic Storage and the shared map"): an agent uses your network like a player, at a Storage Heart, Storage Access or Remote Storage Access within its reach (storage, storage_deposit, storage_withdraw), and crafts at a Storage Crafting Interface (storage_craft). A network you locked with Magic Storage's security stays closed to agents.
- The agents' map includes what you have seen while you play in their world (your screen around your character), so an agent can look at a place you explored. Your own map does not get what the agents explored.
