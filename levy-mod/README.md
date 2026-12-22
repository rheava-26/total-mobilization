# levy-mod

This folder is **Levy**, a tModLoader mod for Terraria in which an army of AI soldiers uses your spare gear, plus everything around it: docs, tools, labs and agent mode. Its companion mods live next door in `../mechanization-mod/` and `../warbands-mod/`. Total Mobilization, the browser game at the root of this repository, is unrelated.

**Current release: Levy 3.1.27** (shipped 2026-12-10), with Mechanization 0.10.14 and Warbands 0.6.2. The source is on branch `worktree-levy-stardust`. Never merge it into `main`.

**New here? Read [`LEVY.md`](LEVY.md) first.** It is the current reference: what Levy is, every system, compatibility, agent mode, version history and how development works.

## Install

Release builds are handed to Eve directly and are not committed. (A stale v0.7.0 `Levy.tmod` from 2026-10-16 used to sit in this folder; it was removed on 2026-12-21.)

### From a release build
1. Install tModLoader from Steam (the 1.4.4 line) and launch it once so its folders exist.
2. Put the release's `Levy.tmod`, `Mechanization.tmod` and `Warbands.tmod` in your Mods folder:
   - Windows: `Documents\My Games\Terraria\tModLoader\Mods`
   - Linux: `~/.local/share/Terraria/tModLoader/Mods`

   The files keep the same names every release, so a new build replaces the old one.
3. Enable all three in the Mods menu and Reload. Mechanization and Warbands require Levy. Install all three from the same release: an old companion beside a new Levy has caused confusing bugs.
4. New characters start with a **Field Manual**; you can also craft one from 5 wood at a Work Bench. It explains everything in game. A new single-player world opens the setup popup (`/levysetup` reopens it).

### tModLoader versions
- Release builds are made with **tModLoader v2026.08.3.0**, the shipping toolchain.
- The same source also builds and is tested on **v2026.10.2.3**, the version Calamity 2.2.2 needs. Every release is boot-tested on both.
- Eve plays on the Steam tModLoader. It was v2026.10.3.1 on 2026-12-06, running a 2026.08 build of Levy with about 40 other mods.
- Newer tModLoader versions are untested until someone runs them (unverified).

### From source
1. Copy `Levy/` into `Documents/My Games/Terraria/tModLoader/ModSources/`. Keep the folder name `Levy`: tModLoader names the mod after it.
2. Make sure `ThoriumMod.tmod`, `MagicStorage.tmod` and `SerousCommonLib.tmod` are in your Mods folder or subscribed.
   - Levy weak-references Thorium and Magic Storage, so the build stops with TML002 without them.
   - They don't need to be enabled to play.
3. In tModLoader: Workshop, Develop Mods, Levy, Build + Reload. Then build `../mechanization-mod/Mechanization` and `../warbands-mod/Warbands` the same way.

### Headless builds (cloud sessions)

#### Fresh machine
One command makes a new cloud machine ready:

```
FETCH_WORKSHOP=1 levy-mod/tools/ship/setup_toolchain.sh
```

It installs .NET, both tModLoader versions, Calamity, Magic Storage and SerousCommonLib (from source), ThoriumMod and the Wrath of the Gods test mods (Steam Workshop), and the lab world `ShipWorld.wld`. It skips whatever is already there, so it is safe to rerun.

- `FETCH_WORKSHOP=1` downloads about 1 GB anonymously from Steam with DepotDownloader. Some sessions' permission checks block that. Without the variable the script still finishes and exits 0, and lists each missing mod with the path it goes to. Levy does not build until ThoriumMod is there.
- `setup_toolchain.sh --check` changes no installs, reports what is missing and exits 1 if anything is.

Then build with `tools/ship/build_mod.sh -t 08 Levy` (or `-t 10`). LEVY.md section 6 covers the verification suites.

## Docs

Start with these:
1. [`LEVY.md`](LEVY.md): the current reference (2026-12-21, Levy 3.1.27).
2. [`NORTH_STAR.md`](NORTH_STAR.md): Eve's standing rules for Levy. Re-read it after every compaction.
3. [`../ROADMAP.md`](../ROADMAP.md): the living backlog and history. Its title says Total Mobilization, but it holds both games; the newest Levy work is near the top.
4. [`../CLAUDE.md`](../CLAUDE.md): session rules for this branch.
5. The in-game Field Manual, `Levy/Localization/en-US_Mods.Levy.Guide.hjson`: the current player guide.

Agent mode (Claude models playing as levies):
- [`tools/agents/README.md`](tools/agents/README.md): the link, the tools, scripts, run_agent.sh, the supervisor, timers and bounds, movement.
- [`tools/agents/COOP.md`](tools/agents/COOP.md): playing beside agents on the player's PC; single player; the agents' looks and voices.
- [`tools/agents/SP_TEST.md`](tools/agents/SP_TEST.md): the single-player test plan. It has not yet been run on a real client.
- [`tools/agents/MOVEMENT_AUDIT.md`](tools/agents/MOVEMENT_AUDIT.md): the movement passes, their numbers, what still fails, and proposals for ordinary levies.
- [`tools/agents/realmoves/REALMOVES.md`](tools/agents/realmoves/REALMOVES.md): the real-move benchmark.
- [`tools/agents/viewer/FORMAT.md`](tools/agents/viewer/FORMAT.md): the run recording format.
- [`docs/agents/`](docs/agents/): the agent plans (Eve's Plan E, the parliament, `player_capabilities.md`) and the run reports in `docs/agents/runs/`.

Development and measurement:
- `tools/ship/*.sh`: toolchain, build and ship scripts. Each header documents its use.
- [`lab/README.md`](lab/README.md): the levylab boss-fight lab kit.
- [`docs/`](docs/): audits and lab results, for example `PARITY_AUDIT.md`, `LAG_FINDINGS.md`, `ASKS_AUDIT_2026-11-20.md`, `SUBWORLD_FOLLOW.md`, `WOTG_BOOKS_EXPLAINED.md` and `LORE_NOTES.md` (lore from conversations with Eve).
- `Levy/docs/` and `Levy/tools/`: November audits and labs. The fight-replay site builder is in `Levy/tools/fightviewer/`.

Companion mods:
- [`../warbands-mod/README.md`](../warbands-mod/README.md) and [`SEAMS.md`](../warbands-mod/SEAMS.md): Warbands, and every place it touches Levy.
- `../mechanization-mod/Mechanization/docs/PLAN.md`: Mechanization's design plan from October and November. Parts are historical.

Historical documents from October 2026. They are out of date, so read LEVY.md first:
- `Levy/README.md`: the first player guide, titled v0.1.
- `Levy/PLAN.md`: the original architecture and build plan.
- `Levy/TESTING.md` and `Levy/PLAYTEST.md`: hand-test lists from before anything was played.
- `Levy/AGENT_BRIEF.md`: a builder brief whose paths no longer exist.
- `Levy/WEAPON_AUDIT.md`: the October weapon audit.
