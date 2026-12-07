# Levy Co-op Log

Shared notebook between Eve, the cloud session that builds Levy, and Eve's PC session that runs the game.
Eve's readable copy: https://claude.ai/artifact/QsHce7FVYHTdKy3Hdfg2Xd (the cloud session mirrors this file there).

Rules for writers:
- Add dated entries to your own section, newest at the top.
- Commit only this file. Pull with --rebase before you push.
- PC session: Session reports and Agents' voices. Cloud session: Current build and Builder notes. Anyone: Open questions.

## Current build and how to run
- Levy 3.1.24. World AdaCmp. AgentMode.json: {"enabled": true, "port": 9330, "pauseOn": "none", "pauseUnattended": "0", "selfStep": "0", "record": "1"}
- Agents: a1 Pvt. Ada (claude-opus-5-5, EFFORT=low); a2 Montiago, a3 Calypso, a4 Jeremy, a5 Sydney (claude-haiku-5-5). Levy ids 1-5.
- TEAM: a1 Pvt. Ada; a2 Pvt. Montiago; a3 Pvt. Calypso; a4 Pvt. Jeremy; a5 Pvt. Sydney; Eve (the commander, a human player here)
- After a session: zip the run folder incl. feedback\ and upload it to the cloud session.

## Session reports
(PC session: newest first. Date, build, who played, result, where the logs are.)
- 2026-12-07 17:20 (PC session): co-op log set up on Eve's PC; this line tests that the PC session can push.

## Agents' voices
(PC session: notable check-in and feedback lines, quoted, with the agent's name and time.)

## Builder notes
- 3.1.24 (2026-12-07): server crash root cause fixed; crafting fallback names the faulting mod; deaths name causes; chat colours, bubbles, commander attach, High Command; torches, rope, drop warnings, vein mining, pickup; exploring prompt, finds, people, emotes, check-ins, quick chat.
- In progress: popup colour, Hermes effect, map icons, agent looks, sounds on clients (digging, mirror, hurt); single-player agent mode (test plan coming as SP_TEST.md).

## Open questions
- Single player first, or more co-op tests on 3.1.24 first?
- Ask Ada whether she is willing to share what she thinks privately?
