# Seat 13 `frontend`: register

The front end is the title screen, the options menu, every HUD element and tab, the build bar, the manual, the tutorial, the hotkeys, the medals, the music window, the recorder, the after-action report, accessibility and the mobile layout. The Keeper audited about 110 items across twelve sections: 27 options, the title screen and footer, the scenario panel and editor controls, six guidance presets and five toggles, about 45 HUD pieces, nine manual sections, 38 medals, the hotkeys, the music window, the recorder, the report tabs, accessibility and mobile. The Keeper proposed 40 verdict changes, and the Adversary prosecuted 3 KEEPs. This register holds 43 entries, 6 housekeeping bundles with 22 lines, and 8 missed items. The three changes that matter most: fix the false manual and HUD text (agreed by both sides, in housekeeping); merge the 27 options into about 14 controls through Graphics, Flashes and Guidance; and rebuild the hotkeys, where the Adversary says the key lane already being designed should win. The photosensitivity warning stays on every launch, as the President asked. No entry below touches a HELD item except the two army-cap text fixes, which are tagged.

## Register

- [ ] **Hotkeys: REWORK** Keys move from number-only menus to a letter and grid layout, and Options gets a Controls screen for rebinding.
  - Concrete: the Keeper proposes a grid of Q W E R T, A S D F G and Z X C V B (15 per page), verbs on P R S A Y I O, H V M N for hide HUD, zones, music and next track, F10 for record, Home/End/Backspace jumps, comma and period for city cycling, minus and equals for zoom, and Shift plus grid to queue five. Cost is about 150 lines in the HOTKEYS block.
  - Adversary: CONTESTED. The grid collides with the lane already being designed on R, A, S, Y, H, M, N, Tab, F and Shift plus letter. The lane should win, using its modeless category-then-slot layout. Take five ideas from the Keeper: keyboard zoom, Esc opening the pause menu, the input guard, Esc closing every window, and rebinding.

- [ ] **First-launch gate: REWORK** The intro plays once per browser, and the photosensitivity warning stays on every launch.
  - Concrete: the Keeper plays the intro once (tm_seenIntro, 14720), shows the warning only until it is answered once (14790), and shows the tutorial picker only on a fresh browser. ▶ INTRO stays in the footer.
  - Adversary: CONTESTED. Keep the warning gate at 14793–14801 exactly as it is, before every intro and every first match. The intro keeps its SKIP after the first view (14773). The picker change is not opposed.

- [ ] **Graphics: MERGE** Adaptive Effects, Full Effects and Cached Unit Art become one Graphics setting: AUTO (default), HIGH or LOW.
  - Concrete: AUTO runs the scaler with sprites on. HIGH pins FX_Q to 1. LOW is the low-end setting. The F9 sprite key stays as a dev key. The fxChip stays and gets new wording.
  - Adversary: CONTESTED. LOW must set fullFx to false and keep fxAuto on, or low-end players lose the count-based dial-backs (fxHeavy 8503, _heavyLOD 11416, _extremeLOD 11425, _partCap 1300). Today Full Effects OFF also disables auto-lowering (982). The sprite option is the parity oracle for the render gates (ROADMAP 759), so hide its row but do not delete it. Run the flashmeter in AUTO, HIGH and LOW with photo mode on before shipping.

- [ ] **Flash Reduction: MERGE** Flash Reduction joins the photosensitivity switch as one Flashes picker, FULL or REDUCED.
  - Concrete: the Keeper merges Flash Reduction (704) into a picker next to Photosensitivity Mode (700).
  - Adversary: CONTESTED. Keep both. Flash Reduction is the step below photo mode and dims nuke and muzzle flashes (6473, 6475, 8699, 11980, 11999). setPhoto saves and restores the player's own flashRed (PHOTO_PRE, 957, 965, 967), and a merge must keep that. Rename for clarity only.

- [ ] **Classic Tracers: CUT** The old long, thin tracer look goes, and its flag goes with it.
  - Concrete: delete CLASSIC_PROJ and its early returns in the 5634–5779 range (about seven returns, plus smoke at 11097, 11106 and 11134). Keeper's loss: the old tracer look only. Nothing else depends on it except the photo-mode test path.
  - Adversary: CONTESTED. CLASSIC_PROJ on turns off the impact flipbook and spark layer (imxCan 5634; hitFx and groundHitFx 5643, 5768). That is a real way for a photosensitive player to remove many small flashes, and the Options text never says so. Keep the flag, rename it "Fewer impact flashes" under Accessibility, and cut it only after a flashmeter run with photo mode on and no CLASSIC_PROJ shows the cut is safe.

- [ ] **Guidance: MERGE** Six presets and five toggles become three modes: GUIDED, LIGHT and NONE.
  - Concrete: OVERSIGHT becomes LIGHT (readiness panel and tips only). STREAMLINED becomes GUIDED. NO THANKS becomes NONE. The Guidance row (Options 21) and the five toggles (Options 22–26) go. The drawer entry stays. Gap in the Keeper paper: HEAVILY GUIDED is kept as a verdict (the spotlight walk), but the three-mode shape gives it no place. Decide where it goes before building.
  - Adversary: CONTESTED. Agrees with LIGHT and NONE. STREAMLINED to GUIDED is a regression, because Progressive Reveal (hideUnimportant, 13262) is its only feature, and GUIDED users would lose their build tabs. Make Progressive Reveal a visible checkbox inside GUIDED, or keep STREAMLINED as a fourth mode.

- [ ] **Changelog: UPGRADE** The changelog opens on the latest five entries, with older ones on request.
  - Concrete: the Keeper shows five entries and loads the rest from a separate changelog.html. The changelog is 174 entries and about 163 KB of HTML built into the page (478–665).
  - Adversary: CONTESTED. Reject the second file: the game is one file by decision, and a second file breaks offline and file:// play and the sw.js ASSETS list. Build the changelog DOM on first open instead, or trim history to the last 30 entries and link the ROADMAP. FALSE CLAIM: the changelog is 163,669 of 2,077,215 bytes, which is 7.9 percent of the file, not a fifth.

- [ ] **Turn Mode: REWORK** Turn mode moves out of the top bar and into Options.
  - Concrete: the ⏱ toggle (btnTurnMode, 862) leaves the top bar and becomes an Options row, "Turn Mode (no real-time pressure)". The step buttons (+1, +3, +5, +10) show only when it is on. The T key stays until the lane gives it a home.
  - Adversary: CONTESTED. Turn mode is opt-in, medal-flagged as assisted (G.ach.altered, 10622), and is the only no-time-pressure option in the game. That matters for players who cannot play a real-time game. Keep the top-bar button, hide the four step buttons (they already hide when it is off), and move the Options row under ACCESSIBILITY.

- [ ] **Performance tab: MERGE** The Performance tab leaves the in-game report and stays in the downloaded file.
  - Concrete: the Keeper removes the PERFORMANCE tab (pgPerf, 922) from the after-action report and keeps it in the HTML download.
  - Adversary: CONTESTED. The tab is the diagnostic the President used to find lag (v4.7 to v4.9, ROADMAP 759). A player with lag will not download a file to learn why. Keep the tab, label it DIAGNOSTICS, and collapse it by default.

- [ ] **02 HOW TO PLAY: REWORK** Button 02 stops opening a picker with the title How to Play.
  - Concrete: the Keeper renames 02 to FIELD MANUAL, with the manual as its opener, and moves the guidance picker to the scenario panel as a one-line row, "Guidance: GUIDED".
  - Adversary: CONTESTED. Keep 02 as the guidance door and rename it GUIDANCE or START HERE. Add a Manual link to the footer. A new player who presses "How to play" should meet the picker first, not nine collapsed sections.

- [ ] **Scenario panel: MERGE into BEGIN** The 03 SCENARIOS button goes, and the difficulty choice sits under BEGIN MOBILIZATION.
  - Concrete: the five difficulty options (RECRUIT, OFFICER, GENERAL, APOCALYPSE, EXTINCTION; .diff, 739) become a strip under 01 BEGIN MOBILIZATION, with CUSTOM beside it. BACK is removed with the panel.
  - Adversary: agrees with the merge, with one change: keep GENERAL as the default (pendingDiff, 739), not RECRUIT, and keep the EXTINCTION confirm (451–459).

- [ ] **Difficulty row: UPGRADE** Each difficulty shows its prep time, multiplier and intent before the player starts.
  - Concrete: print "PREP 450 s · x1.4 · intent" under the selected difficulty. Prep times are RECRUIT 200, OFFICER 135, GENERAL 450, APOCALYPSE 500 and EXTINCTION 500 (4204–4205, 4220). Multipliers are 0.7, 1, 1.4, 2 and 4.
  - Adversary: no objection raised.

- [ ] **Custom scenario editor: UPGRADE** The editor reaches every enemy kind, goes up to 4 times difficulty, and can share a setup as a code.
  - Concrete: (a) the difficulty slider (seDiff) tops out at 2.4; raise it to 4 to match EXTINCTION (4204). (b) The four superweapon toggles (seAnni, seHive, seLevi, seBomber, with fixed spawn times 3, 34, 50 and 60 at 12633) become a boss list read from the enemy table, with a spawn time per boss. This depends on the enemy seat. (c) A copy-paste code string of about 50 bytes saves and shares a setup.
  - Adversary: no objection raised. It confirms the 2.4 cap against EXTINCTION at 4 times.

- [ ] **Sound Effects RECORDED / SYNTH: CUT** The recorded or synth sound choice goes.
  - Concrete: remove the option (692, sndMode, 1302). The code already falls back to synth when a file fails to load (comment at 1301). Keep reading the tm_opts.snd key for old saves.
  - Adversary: CONTESTED in part. The ROADMAP gate list runs "Classic and Synth" as a test path, and a player with a bad audio device or a data cap may want synth. Keep the stored key as a dev override so the test harness still runs, and keep the choice visible if the President wants it.

- [ ] **Colorblind-Friendly Bars: UPGRADE** The colorblind option either changes the game's red and green colours, or it gets a smaller name.
  - Concrete: either apply a palette swap at the :root colour variables, or retitle the option "Health bar colours". Today only bar() (12024) reads cbMode, while the stability cell, income arrows, strike readouts and research nodes stay red and green.
  - Adversary: agrees the option should be upgraded. Prefers the :root palette swap, because the red and green research nodes, income arrows and Fear chip are the bigger problem.

- [ ] **Recording: MERGE** The recording mode leaves Options, and the record key moves off R.
  - Concrete: the Options row (709, REC.mode) moves into the record button's right-click menu. The key R moves to F10 (Keeper).
  - Adversary: CONTESTED on the key. Hide HUD is proposed for F10 in the Adversary's own key table, so the record key should be F12 or Shift+R.

- [ ] **Esc key: UPGRADE** Esc closes every open window, and opens the pause menu when nothing is open.
  - Concrete: Esc today closes only the options, scenario, research and drawer windows and the selection (13830). Add the Manual, Playlist, Achievements, Changelog, Status and Scenario editor. With nothing open, Esc opens the pause menu (only #backBtn does today, 13140).
  - Adversary: AGREE, with one guard. Esc must not dismiss #photoWarn or #extinctConfirm, because Esc on the warning acts as Continue and drops the player into the intro with photo mode off.

- [ ] **Space and M while typing: UPGRADE** Space and M stop firing while the player types in a text box.
  - Concrete: add an input guard to the second key handler (13828–13830), as R has at 13822 and the first handler has at 13765. Ignore keys when focus is in INPUT, TEXTAREA, SELECT or a contenteditable. Today a YouTube link containing an m toggles the music, and a space pauses the game.
  - Adversary: AGREE. Confirmed at 13828–13830; only R, H and V are guarded.

- [ ] **Controls screen with rebinding: UPGRADE** Options gets a Controls screen, and every key can be rebound.
  - Concrete: Options then Controls shows the full key table and rebinds any row, saved in tm_keys. Rebinding refuses a key already in use and never rebinds the photosensitivity key. The Manual key list (775–782) links to the screen.
  - Adversary: AGREE that it is needed now, with 40 or more bindings. Adds the two rules above.

- [ ] **WASD for camera: REWORK** WASD stops panning the camera, and the arrow keys and screen edges do the panning.
  - Concrete: the Keeper frees A, W, S and D from the camera (8451, 8456 today). The camera becomes arrows, edge scroll and minimap click, with a "Camera: WASD" option.
  - Adversary: CONTESTED. A, S and D are lane slot keys, so no "Camera: WASD" option can exist without disabling the slots. The camera becomes arrows, edge scroll, minimap click, F5–F8 bookmarks and H, J and K jumps. Keyboard players without arrow keys get bookmarks only. Say this plainly to the President.

- [ ] **Allies key: UPGRADE** Allies moves to the top bar once it is unlocked, and it gets a new key.
  - Concrete: the Allies button (btnAllies, 901, key 4) leaves the drawer and joins PRODUCE, RESEARCH and STRIKE on the top bar. It shows only when unlocked. Ally hires are the late-game influence sink.
  - Adversary: CONTESTED on the key. The lane gives 4 to Projects, so Allies needs Shift+4 or a fold into Measures. Agrees on top-bar placement.

- [ ] **TECH ERA cell: CUT** The tech-era cell leaves the sub bar. Proposed, pending the ages seat.
  - Concrete: remove hRes and resR (872, updated at 13521). The era still shows in the research window header (resEra) and the status report.
  - Adversary: CONTESTED, and not a frontend call. The brief gives the tech-era chip to seat 1 (ages), which may need the cell to carry the era-upgrade story. Defer to ages.

- [ ] **Rotor and Sky Caps: MERGE into Air** The production tabs drop from six to four, with Rotor and Sky Caps as filters inside Air.
  - Concrete: the tabs become Ground, Air, Naval and Space (PROD_GROUPS, 12188–12195). Rotor and Sky Caps become filter chips inside Air. The number keys for tabs (13662) shrink to match.
  - Adversary: DEFER to the airsea seat. Sky Caps got their own tab because the roster is large, so this is not a frontend call.

- [ ] **Stats window: UPGRADE** The Stats window shows warheads, the Fear level and damage by weapon family.
  - Concrete: openStats (13231) adds the warhead and round stockpile, the Fear level, and the per-weapon-family damage added in v4.15. It stays the only place that lists every modifier.
  - Adversary: no objection raised.

- [ ] **Achievements drawer button: CUT** The achievements button leaves the in-match drawer. It stays in the title footer.
  - Concrete: remove the achievements button from the drawer's MODES and TOOLS group. The title footer keeps it.
  - Adversary: DISAGREE, so this entry is CONTESTED. A medal that pops mid-fight, such as Dead Man's Switch, is something a player wants to open right then. One button costs nothing. KEEP.

- [ ] **INFRA buffs panel: REWORK** The garrison and buff summary moves off the INFRA tab.
  - Concrete: delete the ACTIVE SPECIAL-RESOURCE BUFFS and GARRISON BUDGET panel (13285–13287). The garrison line moves to the GARRISON cell's hover. The same data stays in the Stats window.
  - Adversary: AGREE.

- [ ] **Income cell: UPGRADE** The IND. CAP cell shows net income per second, with upkeep split out on hover.
  - Concrete: the cell (852) shows the net rate, for example +x/s. The hover splits income from upkeep. Upkeep lowers income and never drains the bank.
  - Adversary: no objection raised.

- [ ] **Touch tooltips: UPGRADE** Top-bar numbers explain themselves on a long press.
  - Concrete: the data-tip text (.has-tip) shows only on hover, and 20 or more numbers are explained only there. A long press shows the same text.
  - Adversary: CONTESTED. The FEAR chip (opens the Alarm Panel) and STABILITY (opens a preview) already act on a tap. Use a long press for text and a tap for the action, and say so in the Manual.

- [ ] **Mobile resources and descriptions: UPGRADE** Phone players see special resources, and building descriptions open on a long press.
  - Concrete: the special-resources bar (srBar, 873) is hidden under 900 px (400). Show a one-line icon row for Steel, Oil, Rare Earth, Uranium and the warhead stockpile. Building descriptions (card.title, 13280) open on a long press.
  - Adversary: no objection raised.

- [ ] **Field Manual rewrite: REWORK** The manual follows the style rule and matches the game.
  - Concrete: rewrite every section for the style rule: one to four short declarative sentences, no ALL-CAPS headings, no version history. Rewrite Controls for the new keymap (772–782). Add Fear, the Line, Walls, strike warheads and the drop forecast.
  - Adversary: AGREE with the rewrite. Do not rewrite the strike lines (797) yet, because v4.18 changes strike stability costs. Put one placeholder and a ROADMAP note.

- [ ] **Autofleet's plan: UPGRADE** The invasion plan opens with a one-screen summary.
  - Concrete: split the section (805–824) into a one-screen "What is coming" and the full text behind a click. Cover Fear, the Walls, the Hammer, seabed hunters and the drop forecast zone (7002).
  - Adversary: AGREE with the split. Keep the full long text. It is the answer to the President's old complaint that the plan was never explained.

- [ ] **Deorganized medal (lose_stab): CUT** The unreachable stability medal goes, and a crisis medal takes its place.
  - Concrete: remove lose_stab (1015). It tests the loss reason for "STAB", but no loss string contains it (8397, 8438). Add "Survived a Crisis", tested from G.crisisCount.
  - Adversary: CONTESTED. Agrees it is unreachable, but do not leave a hole. The stability crisis, which the President named as the jarring instant defeat, has no medal today.

- [ ] **Total Mobilization medal: UPGRADE** The 1,000-unit medal gets a 5,000-unit tier.
  - Concrete: keep the 1,000-unit medal (totalmob) and add a 5,000-unit tier.
  - Adversary: AGREE, and keep the 1,000 as well. Milestones need a ladder.

- [ ] **EXTINCTION medal: UPGRADE** EXTINCTION gets its own win medal.
  - Concrete: add win_extinction. EXTINCTION has no medal today, though it is the 4-times difficulty (4204).
  - Adversary: AGREE.

- [ ] **Medals for the four loves: UPGRADE** Three new medals reward scale, speed, tension and the one-button style.
  - Concrete: three medals built only from existing G.ach fields, such as winning with few manual orders or holding the line with 5,000 units. The President sets the numbers.
  - Adversary: no objection raised.

- [ ] **After-action report pages: UPGRADE** The report adds pages for warheads, the Walls and the Hammer.
  - Concrete: add pages for strike use and warheads, the Walls, and the Hammer's kills, from the strikes, ground and enemy seats. The v4.18 verdict screen becomes page 0, not a bolt-on.
  - Adversary: no objection raised.

- [ ] **Soundtrack: UPGRADE** The game ships with its own music, and the drawer has one music button.
  - Concrete: ship two or three licensed or original tracks, one PREP and one COMBAT, in audio/ as defaults. Keep YouTube and local files as "your own" music. Merge ♫ MUSIC and ≣ PLAYLIST into one button: a click mutes, and a long press or right-click opens the playlist. The NO ADS toggle goes once the defaults ship.
  - Adversary: no objection raised.

- [ ] **Orientation steps: UPGRADE** The opening walk-through teaches the newer systems.
  - Concrete: the spotlight walk (about 14101 onward) gets steps for the Line, Fear, the drop forecast, warheads and the Hammer, starting with the Fear chip and the strike stockpile, which the player sees from the first second.
  - Adversary: AGREE on the direction. The fix list must name at least one step for the Fear chip and one for the strike stockpile.

- [ ] **Rule lessons: UPGRADE** The lessons cover Fear and strikes, and drop the old army claim.
  - Concrete: the stability lesson (14153) still says influence funds the army, so rewrite it. Add lessons for Fear, the drop forecast, the strike stockpile and the Hammer.
  - Adversary: no objection raised.

- [ ] **Advisor tips: REWORK** The random tip deck becomes 8 to 10 steady tips, and the rest are driven by game state.
  - Concrete: replace the 40-tip deck (TIPS, 12640–12683) with 8 to 10 evergreen tips. Drive the rest from LESSONS by game state. Cut "Please don't research everything" (12676) and "You're cool." (12675).
  - Adversary: AGREE with the rework. Cut 12676 first: it tells the player to cap themselves, against tenet 1, and the stability cap it cites has been gone since v4.5. The strike line (12644) stays a placeholder until v4.18.

- [ ] **Photosensitivity line on the title: KEEP** The line stays where it is, and in-game play gets a PHOTO chip.
  - Concrete: the title line (447, updatePhotoLine 962) opens the accessibility group directly, not the top of Options.
  - Adversary: AGREE with opening the accessibility group. Prosecutes the KEEP: add a small PHOTO chip in the HUD during play, so a helper or parent can see the mode is on.

- [ ] **Pause menu: KEEP** The pause menu gets a Manual entry and a Changelog entry.
  - Concrete: the menu (461) keeps RESUME, OPTIONS and ABANDON MATCH. Esc opens it when nothing is open (see Esc key above).
  - Adversary: prosecutes the KEEP. The Manual and Changelog are reachable only from the drawer or the title footer. Add both to the pause menu, and add a key list.

- [ ] **Message toast: KEEP** Messages get two levels, info and alert.
  - Concrete: the single toast (12633) shares one 1.6-second slot among tips, errors, confirmations and jokes. Add an info level and an alert level, or a short queue.
  - Adversary: prosecutes the KEEP. The photosensitivity confirmation and the "TOO UNSTABLE" warning can overwrite each other in the same slot.

## Housekeeping

These bundles are pure cleanup. Each item below is not repeated in the register. Tick the bundle to approve every line in it.

- [ ] **Options to remove: CUT (bundle, 4 items; Options goes from 27 controls to about 14)**
  - Star Density slider (690): fold the star budget into Graphics. Adversary: agrees (stars are frozen in photo mode, 4298).
  - Sound Test button (693): move to the dev console. Adversary: agrees.
  - Classic Explosions toggle (708, CLASSIC_BOOM at 1693, 1773 and 5726): delete the flag only. FALSE CLAIM by the Keeper: boomClassic (6531) is not dead, because boom() sends melt and collapse through it (6499, 5726).
  - Feedback and Bug Reports row (718): remove it. It returns only when FEEDBACK_URL has a value.

- [ ] **Title screen items to remove: CUT (bundle, 2 items)**
  - 05 STAND DOWN button (data-act "exit", lines 445 and 12711). Adversary: agrees.
  - FEEDBACK footer button (449): remove it, and wrap it in if (FEEDBACK_URL) so it returns when a URL exists. Adversary: agrees, with that wrap.

- [ ] **HUD and drawer items to remove: CUT (bundle, 4 items)**
  - READINESS drawer button: remove it, since the readiness pill does the same job. Adversary: agrees.
  - TIP drawer button (💡 TIP): remove it. The tips are reworked in the register. Adversary: agrees.
  - Debug button (941): show it only with ?debug or Shift+Alt+D (12428). It sits on the build bar corner on small screens. Adversary: not raised.
  - The "+ = - _" entries in the hide-HUD key list (13827): remove them, since nothing handles those keys.

- [ ] **Tabs and cards to remove: MERGE and CUT (bundle, 2 items)**
  - TECH build tab (13262–13266): move its one building, the Research Lab, into the INFRA tab. Adversary: agrees.
  - WATCH A VIDEO card (1067): remove it. It says "coming soon". Adversary: agrees.

- [ ] **Dead code and hard-coded values: CUT (bundle, 4 items)**
  - pickDesignated no-op (10561–10564) and its callers (10426–10434). Owner: the systems seat. The code comment already says it is safe to delete. Adversary: says the Clerk should assign it, which this does.
  - Empty-state branch for achievements (1061, "No achievements defined yet"): remove it.
  - Achievements header comment (1003, "framework only"): remove it.
  - Share links (13111, 13127): read the base address from location instead of the hard-coded GitHub Pages address.

- [ ] **False text: FIX (bundle, 6 items)**
  - Manual building cost table (fillManualBuildings 13163–13178; bad line 13171): print infCostOf(d,0) (4509) and d.mp (4523) instead of the wrong formulas. Adversary: confirmed.
  - Manual Quick Start step 5 (771): "hit 0 stability and it's over" is wrong. The game enters a crisis (CRISIS_*, 4475–4481), not a defeat. Adversary: confirmed.
  - Manual ① ECONOMY (784–785): "At 0 stability you lose" is wrong, and "raises your army cap" is wrong. (touches held: army cap)
  - HUD INFLUENCE tooltip (854): it says influence caps army size. The army cap comes from manpower (armyCap, 4433). (touches held: army cap)
  - Header comment (945): it says v3.0.0. Change it to the current version. FALSE CLAIM dropped: the Keeper's stale service-worker shell claim is wrong, because sw.js serves pages network-first (lines 19–23), so no cache bump is needed.
  - Gap-check line (731): the hard-coded "Expect antimatter EMP warheads" line is wrong for RECRUIT and PROBING. Make it read the invasion intent.

## Missed items

Found by the Adversary. The Keeper never audited these.

- [ ] **Options toggles can be used from the keyboard.** Every toggle is a div with no tab stop or role (687–720). Make each one a switch that takes Space or Enter.
- [ ] **Global photosensitivity key, F4.** It works on the title, in the intro, in any window and in a fight. It bypasses the keyboard block for open windows (13749) and the intro key trap (14782). It shows a toast, "Photosensitivity Mode: On" or "Off".
- [ ] **Intro key trap.** The intro's key handler calls preventDefault on every key (14782), so any new global key is swallowed during the intro. Fix it together with the F4 key.
- [ ] **Flash gap for players who do not use photo mode.** momresetflash (83) and attnPulse (90) run in full for players with Flash Reduction on. Gate them on flashRed too.
- [ ] **Re-measure rotors and jet exhaust in photo mode.** ROADMAP 693 lists them as open. The photoMode branches (2682–2735 and 2156) may fix them, but no note says they were measured.
- [ ] **Load time for the real file size.** title.html is 2,077,215 bytes (2.08 MB), not the 537 KB in CLAUDE.md. Add a phone load-time check to the measure list.
- [ ] **Touch first-run overlay.** A one-screen guide to drag, pinch, tap and long press. Phone players do not read the manual.
- [ ] **Strike confirm on desktop.** Check that Enter fires once and the bar does not ask a second time. The confirm bar (#strikeConfirm, 931) is touch-only today.
