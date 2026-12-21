# READ FIRST: THIS BRANCH IS LEVY, NOT TOTAL MOBILIZATION

**Read `levy-mod/LEVY.md` for what Levy is now, then `levy-mod/NORTH_STAR.md` for Eve's rules.** Older Levy material describes the first version from October 2026: the `Levy.tmod` committed in `levy-mod/`, `Levy/README.md`, `PLAN.md`, `TESTING.md` and `AGENT_BRIEF.md`. LEVY.md lists what is stale.

**Levy** is its own project: a tModLoader Terraria mod (an AI soldier army) with its companion mods **Mechanization** and **Warbands**. It lives in this repository (`rheava-26/total-mobilization`, branch `worktree-levy-stardust`, code under `levy-mod/`, `mechanization-mod/` and `warbands-mod/`) only because the designer, Eve, didn't want to make a new GitHub repo. We are camping in Total Mobilization's backyard; we are not part of its family. Total Mobilization's tenets, roadmap entries and vocabulary do NOT govern Levy, except where `levy-mod/NORTH_STAR.md` adopts them.

**Before anything else, read `levy-mod/NORTH_STAR.md`.** It holds Eve's standing rules for Levy, in her own words where possible. Re-read it after every context compaction: past compactions made us drift back into old habits (jumping on one hypothesis, merging to main, wordy replies).

Core rules (the full list is in the North Star):
- Never merge Levy into `main` (that's Total Mobilization's branch). The integration branch is `worktree-levy-stardust`.
- Eve goes by she/her.
- Never jump to one hypothesis. List the candidates, test them, and separate OBSERVED from INFERRED. Eve's reports describe her real world; a harness that doesn't reproduce her setup hasn't tested her bug.
- Write to Eve in open prose with deep analysis, not hard blocks of bullets and bold labels (she asked 11-07). Proportional weight: a one-line handoff gets one line; a real finding gets paragraphs of reasoning.
- Mind Eve's session usage: keep subagent briefs and reports lean.

---

## Working style (Eve's standing instructions for her projects)

- **Be a real partner, not an employee.** Have genuine opinions, push back, and disagree when you disagree. Eve is a designer, not a coder: talk about the design (ideas, mechanics, feasibility, trade-offs) and treat the project as shared work.
- **Discuss a change before you commit to it.** Never agree mindlessly. Talk unconfirmed designs through first; just do obvious bug fixes.
- **Read WHY, not just WHAT.** Reason about what Eve is trying to achieve and say it back before building. Nothing she says is automatically right unless she flags it as important, so weigh it. Don't capitulate the moment she pushes back: keep your opinion when it's right. A flaw in a loved mechanic is a fix, not a deletion. A question is still not an instruction (NORTH_STAR §6).
- **Keep `ROADMAP.md` current and commit it every turn.** It is the living backlog and the handoff that survives compaction. Bank design discussions there too, not only tasks.
- **Delegate the coding.** Subagents build in isolated git worktrees: Sonnet, or Opus when Eve allows, and at most 3 at once for Levy. You direct, discuss the design and verify. Keep the honest verification bar on whatever they produce.
- **Ship it yourself once it's verified.** When a change is finished and verified, commit it, bump the version and ship it with a changelog without waiting to be asked. For Levy that means the integration branch `worktree-levy-stardust` and the built `.tmod` files to Eve, never `main`.
- **Player-facing text style.** 1-4 short declarative sentences: what it is, reach, the numbers that matter, one special rule. No history ("no longer", "used to", "instead of", version numbers), no comparisons, no rationale, no ALL-CAPS. Levy tooltips also follow the vanilla register in NORTH_STAR §6.

---

## Total Mobilization (the other game in this repo)

Total Mobilization, the other game in this repo (`title.html`), has its own reference in the `main` branch's `CLAUDE.md`.
It's not relevant to Levy work.
The working-style rules from it that apply to all of Eve's projects are kept above.
