# Seat 13: `frontend` — Keeper's paper

*The Keeper of the front end. Audited against `title.html` at v4.16.0 (14,804 lines). All line numbers are that file.*

I keep everything the player touches before and around the war: the title screen, the options, every button and tab on the HUD, the manuals, the tutorial, the keys, the medals, the reports. This domain should be quiet. The player should see their army, not our menus. Today it is not quiet. Almost every layer ever added is still on screen: three performance toggles, two "classic" art toggles, four doors into the same tutorial picker, a feedback button that does nothing, a debug button on every player's screen, and a Field Manual that says the opposite of the HUD about what happens at 0 stability. Hotkeys work, but they are numbers-only and two levels deep, and they leave most of the keyboard dead. I recommend a big cut and one rebuild (the keys).

**Verdicts:** KEEP · UPGRADE · REWORK · MERGE (target named) · CUT.

---

## 1. Title screen and first-launch flow

**First-launch gate order.** On every page load the game shows: the photosensitivity warning (`#photoWarn`, 680–685; logic 14791–14801), then the intro cinematic (`startIntro`, 14767; plays every load, SKIP only after the first, per the comment at 14788–14790), then the tutorial-mode picker (`tutMaybePromptTitle`, 1088). Three gates before the first menu button.
- **Verdict: REWORK.** The intro is good the first time and a tax the tenth. Play it once (`tm_seenIntro` already exists, 14720) and keep ▶ INTRO in the footer. Show the photosensitivity warning only until it is answered once, not "every launch until the mode is on or the box is ticked" (14790). The tutorial picker should appear only on a fresh browser. Today the "Don't show this again" box (`tm_noTutPrompt`, 725) is the only brake.

**Title text** (kicker "PLANETARY DEFENSE COMMAND", `TOTAL MOBILIZATION`, subtitle "EARTH STANDS · THE FLEET DESCENDS · HOLD THE LINE", 434–439). KEEP. It sells the premise.

**01 BEGIN MOBILIZATION** (`data-act="play"` → `startDeploy`, 12711–12712). Starts a match with the pending difficulty (default GENERAL, 739). KEEP. One click to the game is the One-Button Law at its best.

**02 HOW TO PLAY** (`data-act="tutorial"` → `openTutPrompt`, 12711).
- Today: it opens the six-card Guidance picker, not a tutorial and not the manual. The Field Manual cannot be opened from the title at all; its only opener is the in-game `#btnHelp` (13160, the only non-CSS `openModal('helpModal')`).
- **Verdict: REWORK.** Rename "GUIDANCE" or make it open the manual. Recommend: 02 becomes **FIELD MANUAL** (new title opener); the picker moves to the scenario panel as a one-line row ("Guidance: GUIDED ▸"). One standing choice, as the Law wants.

**03 SCENARIOS** (`openModal('scenModal')`, 12711, panel at 736–742). Only one scenario exists, "OPERATION: UNPREPARED EARTH" (738). The panel is a difficulty picker plus the custom editor link.
- **Verdict: MERGE** into BEGIN. Make the difficulty row a strip under button 01 (RECRUIT … EXTINCTION) and put CUSTOM next to it. A menu with one scenario is a menu with no purpose. See §2.

**04 OPTIONS** (`openModal('optsModal')`). KEEP, but see §3: it must shrink by half.

**05 STAND DOWN** (`doAct('exit')` → `toast('THERE IS NO STANDING DOWN, COMMANDER')`, 12711). A joke button that quits nothing.
- **Verdict: CUT.** It is clutter, and a browser game has no exit. If the joke matters, put it on the tab-close prompt, not a main-menu slot. Nothing else references `data-act="exit"` (grep: lines 445 and 12711 only).

**Photosensitivity line** (`#photoLine`, 447; `updatePhotoLine`, 960). A clickable status on the title that opens Options. KEEP. Safety, and it is small. It should open the accessibility group directly, not the top of the long list.

**Footer** (`#footer`, 449): version, CHANGELOG, 🏆 ACHIEVEMENTS, ▶ INTRO, 💬 FEEDBACK.
- Version: KEEP.
- CHANGELOG ▸ (`#changelogModal`, 478–665): see §6 — **UPGRADE**.
- ACHIEVEMENTS: KEEP on the title; CUT the duplicate in-game drawer button only if the drawer is thinned (§5).
- ▶ INTRO: KEEP (it is the replay door).
- 💬 FEEDBACK: **CUT.** `FEEDBACK_URL = ''` (line 1000), so `openFeedback()` shows the toast "Feedback form coming soon!" (1001). It is also in Options (718). Two dead buttons. Restore it the day a URL exists.

**EXTINCTION confirm** (`#extinctConfirm`, 451–459; used at 12712). KEEP. A one-time "are you sure" for a 30× mode is the right amount of friction.

**Menu theme** (`menuThemeAudio`, 1442–1444; the one bundled track `audio/the_fire_rages.m4a`). KEEP. It is the only shipped music; in-game music is whatever the player pastes (§8).

---

## 2. Scenario panel and Custom Scenario editor

**Difficulty row** (`.diff` ×5, 739): RECRUIT (PROBING ATTACK) / OFFICER (DECAPITATION STRIKE) / GENERAL (FULL INVASION) / APOCALYPSE (ORBITAL ANNIHILATION) / EXTINCTION. Multipliers 0.7 / 1 / 1.4 / 2 / 4 and prep 200/135/450/500/500 (4204–4205, 4220). `DIFF_DESC` text at 13136. KEEP all five. Note the prep times do not rise with difficulty (OFFICER has the shortest, 135 s). That is a design choice for the enemy seat, not a UI defect, but the panel never shows prep time or fleet size. UPGRADE: print "PREP 450 s · ×1.4 · intent" under the selection so the choice is informed.

**BACK / CUSTOM SCENARIO / DEPLOY** (741). BACK: KEEP. DEPLOY: MERGE into the title's BEGIN. CUSTOM: KEEP as a link.

**Custom editor, control by control** (744–762, `launchCustomScenario`, 12630–12637):
- Prep time 30–700 s (`seTime`): KEEP.
- Difficulty 0.4–2.4× (`seDiff`): KEEP. It tops out at 2.4× while EXTINCTION is 4×; UPGRADE the max to 4×.
- Fleet size 0.2–2.2× (`seFleet`): KEEP.
- Orbital bombardment 0–60 (`seBomb`): KEEP.
- Ground landings 0–100% (`seGround`): KEEP.
- Mass skyfall drop 0–40 (`seSky`): KEEP.
- Target the capital (`seCap`): KEEP, but it is wired only to the Leviathan and the `capital` flag (12633–12634). If it does nothing for a skyfall-only setup, say so in its label.
- Pure orbital glassing (`seGlass`): KEEP. It zeroes skyfall and flank (12633).
- The four superweapon toggles (Annihilator `seAnni`, Hive `seHive`, Leviathan `seLevi`, Bombarder `seBomber`): **UPGRADE.** These are the only four enemy kinds the editor can choose, with hard-coded spawn times 3/34/50/60 (12633). Every other boss or enemy system added since (Fleet Flagship, Walls, Fear, Hammer, seabed hunters) is unreachable from the editor. Give it a "boss list" that reads the enemy table, plus per-boss spawn time. Cross-seat hook: `enemy`.
- Missing: no way to save or share a custom scenario. UPGRADE: a copy-paste code string (pure data, ~50 bytes).

---

## 3. Options menu — every option

27 controls in `#optsModal` (687–720). The persisted ones live in `tm_opts` (`saveOpts`, 13588); the tutorial ones in `tm_tut`.

| # | Option | What it does (code) | Verdict |
|---|---|---|---|
| 1 | UI Scale 60–140% (689, 13583) | sets `--ui-scale` | KEEP |
| 2 | Star Density 40–240 (690, 13584) | number of background stars (`buildStars`) | **CUT**. A pure cosmetic slider nobody tunes. Fold the star budget into the graphics preset. |
| 3 | Sound Effects Volume (691, 13609) | `sfxMaster()` | KEEP |
| 4 | Sound Effects: RECORDED / SYNTH (692, `sndMode`, 1302) | picks recorded field sounds or the synth set | **CUT**. The code already falls back to synth when a file fails to load (comment at 1301). Keep the `tm_opts.snd` read for old saves. |
| 5 | Sound Test (693, `#sndTest`) | buttons that play the next variant at camera centre | **CUT**. A developer tool. Move to the dev console. |
| 6 | Music Volume (694) | `MUS.vol` | KEEP |
| 7 | Edge Scroll (695, `edgeScroll`) | pan when the mouse is at the screen edge; off by default on touch (13595) | KEEP. It matters more if WASD is freed (§7). |
| 8 | Adaptive Effects (696, `fxAuto`) | scales visual quality down when frames run long (`fxTick`, 981–993) | **MERGE** → one "Graphics" choice (see 9–10). |
| 9 | Full Effects (697, `fullFx`) | raises particle/smoke budgets; turning it OFF also pins the adaptive scaler to full (line 982 `if (!fullFx || !fxAuto) { FX_Q = 1 ...}`) | **MERGE** (surprising: the low-end switch disables the auto-lowering). |
| 10 | Cached Unit Art (698, `SPRITES_ON`, F9 at 13634) | draws each unit from a baked sprite | **MERGE**. A speed trick that should never be a player's decision. |
| | **Merge target:** one control, **Graphics: AUTO (default) / HIGH / LOW.** AUTO runs the scaler with sprites on. HIGH pins `FX_Q=1`. LOW pins low. No toggle for sprites; F9 stays only as a dev key. Three toggles whose names do not explain each other become one with an obvious meaning. | | |
| 11 | Photosensitivity Mode (700, `setPhoto`, 961) | master switch; forces motion/shake/flash/grain off and locks four settings (`PHOTO_LOCKED`, 957) | KEEP. Protect it. |
| 12 | Cinematics FULL/SHORT/OFF (701, `cycleCine`, 13607) | first-sight zoom and slow-down on a boss kill or superweapon shot | KEEP |
| 13 | Reduced Motion (702) | stills aurora, meteors, planet spin | KEEP (accessibility) |
| 14 | Screen Shake (703) | `shakeOn` | KEEP |
| 15 | Flash Reduction (704) | dims nuke and muzzle flashes (`flashRed`) | **MERGE** with 11. With the master mode on it is locked anyway; on its own it is a half-measure. Keep one "Flashes: FULL / REDUCED" picker next to Photosensitivity. |
| 16 | Colorblind-Friendly Bars (705, `cbMode`) | swaps health-bar colours blue/orange; used in exactly one place, `bar()` (12024) | **UPGRADE**. The name promises more than it does: the HUD (stability, income arrows, strike readouts, red/green research nodes) is full of red/green that it never touches. Either apply a palette swap at the `:root` colour variables or retitle it "Health bar colours". |
| 17 | Film Grain & Vignette (706) | overlay `.grain` | KEEP |
| 18 | Classic Tracers (707, `CLASSIC_PROJ`; 5634–5779) | uses the old long-thin tracer look | **CUT**. A legacy switch: a second code path kept alive for an "original style" nobody was asked to preserve. Delete the flag and the dead branches (≈10 early-returns). |
| 19 | Classic Explosions (708, `CLASSIC_BOOM`; 1693, 1773, 5726) | uses the old explosion look | **CUT**. Same reason. |
| 20 | Recording mode (709, `REC.mode`) | game-only vs whole-tab capture | **MERGE** into the Record button's own right-click or a small menu (§5). A setting you touch once a month does not belong in Options. |
| 21 | Guidance Mode ▸ (712) | opens the picker | **MERGE** with the five rows below into one dropdown (§4). |
| 22 | ★ Readiness Panel (713, `tTutReady`) | show the PREP checklist | MERGE (§4) |
| 23 | T-20s Gap Check (714, `tTutDiag`) | pause with a warning card at T-20 | MERGE (§4) |
| 24 | Progressive Reveal (715, `tTutHide`) | hide build tabs until earned | MERGE (§4) |
| 25 | Advisor Tips (716, `tTutTips`) | coaching in the corner | MERGE (§4) |
| 26 | 📖 Lessons (717, `tTutLessons`) | rule cards that pause the fight | MERGE (§4) |
| 27 | Feedback & Bug Reports (718) | opens the empty `FEEDBACK_URL` | **CUT** (dead, see §1) |

**The footnote** (710) "Settings are saved on this device…" KEEP, one line.

Result: 27 controls become about 13 (UI Scale, SFX volume, Music volume, Edge Scroll, Graphics, Photosensitivity, Flashes, Cinematics, Reduced Motion, Screen Shake, Grain, Colorblind, Guidance, plus a **Controls** rebinding row, see §7).

**Pause menu** (`#pauseMenuModal`, 461): RESUME (primary), OPTIONS, ABANDON MATCH (small, red). KEEP. The reasoning in the comment (no fat-finger abandon) is correct; on touch it needs a 900 ms hold (13139–13150). I want one change: Esc with nothing open should open this menu (right now Esc never does; only `#backBtn` does, 13140).

**Abandon confirm** (`#abandonConfirmModal`). KEEP.

---

## 4. Tutorial and guidance (the picker, the six modes, the toggles)

**Guidance picker** (`#tutPromptModal`, 722–727; `TUT_MODES`, 1066–1079). Six presets: 📺 WATCH A VIDEO · 🖐 HEAVILY GUIDED · 🧭 GUIDED · 📋 STREAMLINED · 👁 OVERSIGHT · ✕ NO THANKS. It has four entry doors: the title's 02, the auto-prompt (1088), Options (712), and the in-game drawer (`#btnGuidanceMode`, 893).
- **📺 WATCH A VIDEO**: **CUT.** "Coming soon", it just starts a normal game with the readiness panel on (1067, `applyTutMode`, 1084). A card that promises a video that does not exist.
- **🖐 HEAVILY GUIDED**: KEEP. The full spotlight walk (`HAND_STEPS_HEAVY`, ~14101–14138), a "baby fleet" (`babyFleet`, 6645), lessons and tips.
- **🧭 GUIDED**: KEEP. Short opening, then released.
- **📋 STREAMLINED**: **MERGE** into GUIDED. Its only distinct feature is Progressive Reveal (hiding build tabs), which should be a hidden-by-default behaviour of the two guided modes, not its own mode.
- **👁 OVERSIGHT**: **MERGE** into the new "LIGHT" mode: readiness panel + tips only.
- **✕ NO THANKS**: KEEP (relabel "NONE").
- **New shape: three modes — GUIDED · LIGHT · NONE.** The five toggles in Options (22–26) disappear; they are the same switches the presets set. That removes the duplicate and the state where the picker says "Guided" and the toggles say something else.
- **Entry doors:** keep the first-launch prompt and the drawer entry; remove Options (21) and rename the title door (§1).

**Orientation steps** (hand-held opening, 14101+: HOLD THE LINE → Power Plant → Extractor → Factory → Infantry → Bunker+SAM → ALTITUDE → COUNTDOWN → RE-ENTRY → ON YOUR OWN). KEEP and UPGRADE. It teaches the old game: it never mentions warheads and magazines (strikes), the Walls, Fear, the drop forecast, the Hammer, the Line, or seabed. Every new system since v4.12 is untaught. Cross-seat hook: all seats.

**Rule lessons** (`LESSONS`, 14139–14175): `cycle`, `momentum`, `manpower`, `weight`, `stability`, `garrison`, `reentry`, `waves`. KEEP the structure. UPGRADE the content: the `stability` lesson (14153) still says influence funds "army"; there are no lessons for Fear, the drop forecast, strike stockpiles, or Hammer. Cross-seat hook: `enemy`, `strikes`.

**T-20s Gap Check** (`#tutDiagModal`, 729–734). KEEP as part of GUIDED. Its fixed text "Expect antimatter EMP warheads on your densest air defence" (731) is a hard-coded claim that is wrong for RECRUIT/PROBING; make it read the intent.

**Advisor Tips / 💡 TIP** (`TIPS`, 12640–12683; `btnTip`, 13161; `showTip`, 12706). 40 random tips on a shuffled deck. **REWORK.** Several are stale or false (see "Broken or invisible"), one is "You're cool." (12674, line "You're cool."), and a random fact tells the player nothing about *their* game. Replace the deck with 8–10 evergreen tips and drive the rest from `LESSONS` (state-triggered). Cut the 💡 TIP button; the toggle in GUIDED covers it.

**Readiness panel** (`#tutReady` pill, 13922–; `btnReadyToggle`, 889; `tm_readyPanel`). KEEP as part of GUIDED/LIGHT. The drawer button duplicates the pill's own click; **CUT the drawer entry**.

---

## 5. The HUD: every element and tab

### Top bar (always visible, 851–867)
- **IND. CAP** (`#hIc`, 851). KEEP. The tooltip says "Power Plants raise the rate." It does not mention upkeep (the Law: upkeep lowers income, never the bank). UPGRADE: show `+x/s net` with a hover split into income/upkeep.
- **MANPOWER** (853). KEEP.
- **INFLUENCE** (855, `data-tip` at 855–856) — **its tooltip is wrong**: "caps your army size and buys research". Army cap comes from manpower (`armyCap`, 4433: `12 + floor(MP/25) + ...`), not influence. FIX the text. KEEP the cell; the momentum readout "×N.N" and the gold/flash behaviour (v3.102 changelog 513) are great and visible.
- **STABILITY** (856–857). KEEP. Tooltip "Hitting 0 triggers a recoverable crisis" is correct (4475–4481, `CRISIS_*`); the manual is the one that is wrong.
- **ARMY** (858). KEEP. It reads `hArmy` as `used/cap`. The drone-pilot/army-cap system is HELD by the President; leave the cell as the hook.
- **PRODUCE (key 1)** (859). KEEP. Pulses until first use (`attn`, 12725).
- **RESEARCH (key 2)** with progress bar (`#resProgBar`, 860). KEEP.
- **☢ STRIKE (key 3)** (861). KEEP.
- **❚❚ pause** (862). KEEP.
- **Speed button** (`#btnSpeed`, 861; `SPEED_CYCLE = [0.5,1,2,3]`, 13230). KEEP.
- **⏱ TURN mode + step buttons +1/+3/+5/+10 + badge** (`btnTurnMode`, `stepBtns`, `turnModeBadge`, 862–865; `toggleTurnMode`, 10605). **REWORK.** It freezes real time so you step the sim yourself, and it contradicts what the President protects ("the tension of the countdown"). It is also an assist that marks achievements as assisted? (no: `G.ach.altered` is set only by the dev console). It spends four top-bar buttons, one badge, and one hotkey (T). Verdict: **MERGE into Options** as "Turn Mode (no real-time pressure)" and hide the step buttons unless it is on (they are already `display:none` when off; the toggle button is the clutter). Keep the feature for players who want it.
- **Objective block** (`#objBig/#objSub`, 867; update at 13523). KEEP. It is the T- countdown, the heart of the tension.

### Sub bar (870–876)
- **GARRISON** (871). KEEP.
- **FEAR chip** (872; click opens the Alarm Panel). KEEP. New and good.
- **TECH ERA** (873, `hRes`/`resR`). **CUT.** It shows "I / INFO AGE". The era is one of three states and is already shown in the research window header (`#resEra`, 13314) and the status report. A permanent HUD cell for a value that changes twice a match is clutter.
- **Special-resources bar** (`#srBar`, 874; hidden under 900 px, 400). KEEP on desktop; on phones it vanishes (see mobile).

### Build bar (`#buildbar`, 875)
- **⚙ BUILD header, ▾ minimize, 🛠 TOOLS toggle** (875, 13273). KEEP. The tools toggle already hides DIG and TERRAIN (`tm_bbTools`, 13274).
- **Category tabs ECON / PROD / DEF / TECH / INFRA / SPEC** (`buildBuildBar`, 13262–13266). Building counts by `cat`: ECON 11, PROD 9, DEF 22, INFRA 14, TECH 1, SPEC 24 (81 total).
  - **TECH tab holds 1 building** (the Research Lab). **MERGE TECH into INFRA** (or ECON). A whole tab and its hotkey slot for one card.
  - ECON, PROD, DEF, INFRA, SPEC: KEEP. DEF at 22 and SPEC at 24 are long lists (hotkeys page them at 10 per page, `KB_PAGE`, 13652); the economy and defense seats own whether sub-grouping is needed.
- **⛏ DIG cycle (OFF/SHALLOW/DEEP/ABYSSAL)** (13276). KEEP.
- **⛰ TERRAIN cycle (RAISE/LEVEL/SINK)** (13277–13278). KEEP; the `systems` seat decides whether terrain editing survives.
- **Ghint** (`#ghint`, 875; the "PREP PHASE — build…" line). KEEP; first-run only would be better.
- **INFRA tab buffs panel** (`ACTIVE SPECIAL-RESOURCE BUFFS` + `GARRISON BUDGET`, 13285–13287). **REWORK.** A live stat summary jammed into one build tab, so the player sees garrison and buff numbers only if they happen to open INFRA. Its data already exists in the 📊 STATS modal (`openStats`, 13231). Move the garrison line to the top-bar GARRISON cell's hover and delete the panel.
- **Building cards** (cost line, upkeep line, stab-cap line, dig line; 13279–13292). KEEP. Descriptions only on hover (`card.title`). On touch there is no hover (the `.has-tip` note at 387); descriptions are unreachable. UPGRADE: long-press shows the description.
- **Zoom +/−/⌂** (`#zoomctl`, 877; hidden on touch, 382). KEEP.

### Right-edge drawer (`#drawerTab ▤`, 879–897)
- **VIEW & AUDIO:** ♫ MUSIC (key M), ≣ PLAYLIST, ◎ COVERAGE ZONES (key V), 🖥 HIDE HUD (key H), ⏺ RECORD (key R).
  - ♫ MUSIC: KEEP. ≣ PLAYLIST: KEEP (§8). ◎ ZONES: KEEP (it is how stacked auras become readable). 🖥 HIDE HUD: KEEP (`hudEye` shows the way back, 880). ⏺ RECORD: KEEP (§9).
- **HELP:** ? FIELD MANUAL, 💡 TIP, 🎓 GUIDANCE MODE. MANUAL: KEEP. TIP: **CUT** (§4). GUIDANCE MODE: KEEP (the one in-game door).
- **MODES & TOOLS:** 📊 STATS, ★ READINESS, 🏆 ACHIEVEMENTS, [Allies].
  - 📊 STATS (`openStats`, 13231): KEEP. It is the only place the player sees every modifier. It does not show warheads/stockpile, Fear, or per-weapon-family damage (v4.15). UPGRADE.
  - ★ READINESS: **CUT** (duplicate of the pill).
  - 🏆 ACHIEVEMENTS: KEEP. It is not an in-match action; **CUT from the drawer** and leave the title footer, since the dev-assisted flag aside, nobody checks medals mid-war. (Verdict is soft; the Adversary may defend it.)
  - [Allies] (`#btnAllies`, 897; key 4): KEEP in the drawer? It is a top-level verb with its own hotkey (4), the same weight as PRODUCE/RESEARCH/STRIKE. **UPGRADE: promote it to the top bar** when it is unlocked; hide it until then. Cross-seat hook: `economy` (influence cap sink).

### Other HUD pieces
- **Produce panel** (`#produce`, 899–): header counts (air, rotor, lift, alloy…, 12211), tabs Ground / Air / Rotor / Sky Caps / Naval / Space (`PROD_GROUPS`, 12188–12195), a card grid, a detail pane, and a quantity picker (`G.prodQty`). KEEP. Rotor and Sky Caps are sub-tabs of Air that eat two tab slots and two hotkeys (digit keys 1–9 pick tabs, 13662); **MERGE Rotor and Sky Caps into Air** with a sub-filter chip, leaving four tabs (Ground, Air, Naval, Space). The `airsea` seat decides final grouping.
- **Selection info panel** (`#info`, 900). KEEP. It carries Tear-down (12395), the strike controls (8977), etc.
- **☰ MENU button** (`#backBtn`, 901): KEEP (it opens the pause menu).
- **Strike panel** (`#strikePanel`, 936) and **Allies panel** (`#alliesPanel`, 937): KEEP; the `strikes` seat owns the contents. Touch: aim tap then ☢ CONFIRM bar (`#strikeConfirm`, 912) KEEP.
- **Alarm Panel** (`#alarmPanel`, 7779–7790, CSS 13929–): KEEP. Fleet Fear, 0–4, with what the fleet has committed. `tm_alarmPanel` remembers open/hidden.
- **Alert banner** (`#alertBanner`, 913; `banner()`, 12684). KEEP.
- **Toast** (`#toast`, 12633 `toast()`). KEEP. Overused: tips, errors, confirmations and "THERE IS NO STANDING DOWN" all share one 1.6 s slot.
- **Super-event popups** (`#eventModal`, 674–678; `EVENTS`). KEEP (decision popups; they pause).
- **Research window** (`#resModal`, built at 13309–13318): header (Influence/Income/Era), branch tabs (`#resCats`, the 7 branches), board, detail pane, CLOSE. KEEP. Its legend line says "ONE research at a time" (13314) while the manual says "Click several nodes to queue" (794); both true, neither explains the other. UPGRADE the legend.
- **Now-playing line** (`#nowPlaying`, 915). KEEP.
- **⏺ rec dot** (`#recDot`, 907). KEEP.
- **fxChip** (`#fxChip`, 878; shows only when quality has dropped, 13509). KEEP (the one honest signal that the game is lowering visuals). Reword once Graphics is one setting.
- **perf overlay** (`?perf`, `perfOverlay`, 12473–12480). KEEP (URL-gated).
- **🐞 debug FAB** (`#dbgFab`, 941; CSS 340; opacity .35, bottom-left on every build). **CUT from the player UI.** Gate it behind `?debug` or Shift+Alt+D only (12428 already does the latter). It floats at `left:8px; bottom:8px`, exactly where the build bar sits on small screens.
- **Debug console** (`#debugConsole`, 938, `dbgToggle`, 12421) and **Dev console** (Ctrl+Shift+`, `toggleDevConsole`, 13182–13184, with "Grant ALL tech", "+5000 IC", "Max stability", `buildDevPanel`, 13194). KEEP as dev tools; mention in the manual no longer (line 779 lists it). The dev console marks the run `altered` so medals show "◇ assisted" (1061). Good.
- **📊 Status modal** — KEEP (above).
- **Stability preview** (`stabPreview`, 1006). KEEP (a hover hint on the stability cell).

### Minimap
Corner minimap (offscreen, 10 Hz, `drawMinimap`, 12033, 12597), click/drag to move the camera. KEEP. It also shows the drop-forecast zone (7002). Hidden with the HUD.

---

## 6. Manual, changelog, achievements

**Field Manual** (`#helpModal`, 764–827). Nine sections plus a quick start. Verdicts per section:
- **⚡ QUICK START** (766–771). **REWORK.** It is the best-placed text and it is out of date. Step 5 says "…or hit 0 stability — and it's over" (771). That is false (crisis, not defeat; `CRISIS_*`, 4475–4481; PREP-only coup, 8438). It also never mentions the Fear chip, warheads or the Line.
- **🕹 CONTROLS** (772–782). KEEP and rewrite for the new keymap (§7). It documents `F9`, `Ctrl+Shift+``, and Options text that no longer needs to be there.
- **① ECONOMY** (783–785). **FIX.** "At 0 stability you lose — watch it like a fuel gauge" (785). False; the HUD tooltip and the TIPS deck say the opposite. It also says influence "raises your army cap" (`INFLUENCE buys research & raises your army cap`, 784), which is the same wrong claim as the HUD tooltip.
- **② PRODUCE UNITS & AIR COMMAND** (786–793). KEEP; the `airsea` seat checks the numbers (Airbase +6 etc.).
- **③ RESEARCH** (794–795). KEEP.
- **④ ☢ STRIKES** (796–797). Already updated for v4.16 warheads. KEEP.
- **⑤ SPECIAL RESOURCES** (798–799). KEEP.
- **⑥ SUPERWEAPONS** (800–801). KEEP.
- **⑦ BUILDINGS & THEIR COSTS** (802–804, `fillManualBuildings`, 13162–13178). **BROKEN — the table lies.** It prints influence as `round(ic*.07)+4` and manpower as `round(mp*1.3)` (13171), but the game charges `infCostOf(d,0) = round(ic*.035)+2` (4509) and `mpc = d.mp` on the surface (placeBuilding, 4523). Every row shows about double the influence and 30% too much manpower. The fix is one line: call `infCostOf(d,0)` and `d.mp`.
- **⑧ THE AUTOFLEET'S PLAN** (805–824). **UPGRADE.** Thorough, and the best player-facing explanation of the invasion (the President's old complaint, "the plan was never explained"). But it is about 3,200 words of one block and ignores Fear (v4.15), the Walls, the Hammer, seabed hunters. Split into a one-screen "What is coming" and the details behind a click. Cross-seat hook: `enemy`.
- **⑨ CREDITS** (825). KEEP.
- **Style:** the manual breaks the standing rule ("1–4 short declarative sentences, no history, no comparisons"). It uses ALL-CAPS section headings, long paragraphs and "(v3…)" changelog phrases.

**Changelog** (`#changelogModal`, 478–665). 174 entries (`grep -c "<p><b>v"` = 174), about 163 KB of HTML inside the page (a fifth of the file, built at load whether or not anyone opens it).
- **Verdict: UPGRADE.** Show the latest five entries by default with "older ▸" that loads the rest on demand (from a separate `changelog.html` fetched lazily). Entries break the player-text style rule on purpose (they are history) so leave them. The payoff is load time and file weight, not appearance.
- Also reachable only from the title footer; add it to the pause menu.

**Achievements** (`ACHIEVEMENTS`, 1008–1051; 38 entries; `unlockAchievement`, 1058; `openAchievements`, 1061). The toast and "assisted ◇" marker are good. Per medal:
- Outcome: `win_recon` "That can't have been it…", `win_decap` "I need ammo, not a ride!", `win_invasion` "Independence Day", `win_glass` "Against the Glass", `win_all` "Our Finest Hour". KEEP. (EXTINCTION has no medal: UPGRADE, add `win_extinction`.)
- Loss and failure: `lose_stab` "Deorganized": **CUT — it can never unlock.** It tests `/STAB/.test(lostReason)`, but the only loss strings are `ALL CITIES LOST OR OCCUPIED` (8397) and `COUP — THE GOVERNMENT FELL…` (8438). No stability loss ends an invasion run any more (comment at 4480). `lose_city` "Dismantled": KEEP (matches "CIT"). `couped` "Regime Change": KEEP.
- Play-style: `pacifist` "Who Needs Science?" KEEP; `barely` "Barely Holding On" (win at ≤1% stability): KEEP, but with crisis it needs a rethink after v4.18 (Stability Armour); `nounits` "Did you know you can make units?" KEEP; `stonewall` "Stone Wall" KEEP; `onlyair` "Air force won!" KEEP; `onlynaval` "World of Warships" KEEP.
- Scale: `fire_drones` "Fire with Fire" (400 drones) KEEP; `lore_super` "Lore Accuracy" KEEP; `space40` "Space Age" KEEP; `totalmob` "Total Mobilization" (1,000 units) KEEP and UPGRADE the bar. 9,000-unit fights are the game's good memory (CLAUDE.md); a 1,000 target is an opening, not a milestone. Add 5,000.
- Buildings and research: `mantle5` "Running on Dry", `data10` "Nvidia", `prop1984` "Literally 1984", `tech8` "Your setting feels a bit directionless…", `starwars` "Star Wars", `wellrounded`, `infra`, `marvel`. KEEP. `starwars` hard-codes four research keys (1034) and `wellrounded`/`infra`/`marvel` count totals against live tables, so they re-balance automatically. `tech8` (8 techs) fights the "do not research everything" tip.
- Strikes and bosses: `deadman` "Dead Man's Switch" (10 strikes in flight), `kaiju` "Kaiju Hunter", `nukehappy` (10 nukes), `oops` (a nuke in PREP), `forgotresearch` "I Forgot to Research" (20 "Heavy Guided Missiles", `ballisticCount`, 8998). KEEP; check the strike names once the `strikes` seat renames things. `nukehappy`'s joke ("No Long-Term Consequences") dies when strikes stop costing stability (v4.18); re-title.
- Gags: `faketime`, `paused10`, `brute30`/`brute60`/`brute90`/`brute150` (the 150th attempt places the building free for 20% stability, 4533–4535), `everything` "Now what?". KEEP the escalating gag; they are the personality. **But** the brute chain counts failures to afford, which clicking a locked card fast produces by accident; low cost.
- Nothing rewards the four things the President loves: scale, speed of the opener, tension, or the one-button style. UPGRADE: add 3 medals tied to those (e.g. "Win with under N manual orders", "Hold the line with 5,000 units") — only if they are measurable from existing `G.ach` fields.
- The achievements modal header (`"// MEDALS"`) and the empty-state text ("No achievements defined yet…", 1061) are scaffolding; CUT the empty-state branch.

---

## 7. Hotkeys — the full audit and the rebuild

### What exists today (`kbCtx` and the dispatcher, 13746–13819; the second handler, 13821–13831; `KB`, 13650)
- **Camera:** `← →` / `A D` pan; `↑ ↓` / `W S` pan the tall sky (8451, 8456). Shift+wheel, wheel zoom. **No keyboard zoom** (the `+ = - _` entries in the hide-HUD "nav keys" list at 13827 imply otherwise; there is no handler).
- **Panels:** `1` Produce, `2` Research, `3` Strike, `4` Allies, `B` build mode (13808–13813, 13816).
- **Inside a panel:** a digit picks a category, then a digit picks an item; `1–9`, `0` is the tenth; `Tab`/`Shift+Tab` page 10 at a time (`KB_PAGE=10`, 13652); `Enter` commits; held `Enter` or digit repeats (300 ms then 90 ms, 13652); `Esc` backs out one level (13772–13782).
- **Strike:** `3`, then a digit arms a strike, `F` or `Enter` fires at the cursor, `F` alone repeats the last strike, `Shift+digit` arms all ready silos (13732, 13719).
- **Other:** `Space` pause (13830), `[` `]` speed (13814), `T` turn mode (13821), `H` hide HUD, `V` zones (13824–13826), `M` music (13830), `R` record (13822), `F9` sprite cache (13634), `Esc` close/cancel (13830), `Shift+Alt+D` debug (12428), `Ctrl+Shift+`` dev console (13182).
- **Visible key hints:** tooltips say "Key: 1" and the cards get a keycap badge in key mode (`kbSetBadge`, 13659; CSS 136).

### What is wrong with it
1. **It uses about 30 of ~100 keys.** Letters are used for six verbs. Everything else is digits, so the number row carries every menu, category, item and strike. A 24-card SPEC tab needs `Tab`, `Tab`, and a digit.
2. **Two-level mode.** Every panel is "category, then item". To place a Factory: `B`, `2`, `1`, `Enter`/click. The Law wants "click a button, build units". That is four presses to start.
3. **Digits mean three different things** depending on state (open a panel / pick a category / pick an item / arm a strike). A player cannot learn it by muscle memory.
4. **WASD is spent on the camera**, which the mouse already does (edge scroll default ON on desktop, 13595; minimap click). It takes the best key block.
5. **Missing keys that would help a big-army game:** zoom in/out, jump to capital / landing zone / last alert, open the Alarm panel, open Status, open Manual, open Options, pause menu on Esc, next music track.
6. **Space and `M` fire while typing in the playlist box** (the second handler at 13830 has no `INPUT` guard; `R` has one at 13822). Typing a YouTube link that contains `m` toggles the music; a space pauses the game. (The first handler has the guard at 13765; this one does not.)
7. **`Esc` does not close** the Manual, Playlist, Achievements, Changelog, Status or Scenario-editor windows (13830 closes only `optsModal`, `scenModal`, `resModal`, the drawer, and the selection).
8. **No rebinding and no printed key sheet.** The only list is a paragraph in the manual (775–782).

### My proposal (a guess at what the President wanted, to be ratified)
I do not know exactly what "aren't really what I wanted" means; my reading is: *the keys feel like a menu navigator, not a keyboard*. I propose a **grid layout**, as in a classic RTS, plus a real keymap screen.

**Principle:** left hand on the keyboard, right hand on the mouse. Every item reachable in one press once a menu is open; one press opens each menu; nothing needs a number except tabs.

| Job | Key | Replaces |
|---|---|---|
| Camera pan | `←` `→` `↑` `↓`, edge scroll, minimap | WASD freed |
| Zoom | `-` / `=` (and `Z` is free) | none today |
| Jump to capital / landing zone / last alert | `Home` / `End` / `Backspace` | none today |
| Cycle cities | `,` `.` | none today |
| Pause / pause menu | `Space` / `Esc` (when nothing to close) | Esc did nothing |
| Speed | `[` `]` (keep) | |
| Produce / Research / Strike / Allies | `P` `R` `S` `A` | `1 2 3 4` (keep digits too) |
| Build bar | `B` (keep) | |
| Fear panel / Status / Manual / Options | `Y` / `I` / `F1` / `O` | none today |
| Hide HUD / zones / music / next track | `H` / `V` / `M` / `N` | (keep H V M) |
| Record clip | `F10` | `R` (it collides with Research) |
| In a menu: tab | `1`–`9`, or `Tab` / `Shift+Tab` | same |
| In a menu: item | the **grid** `Q W E R T / A S D F G / Z X C V B` mapped to card positions, 15 per page | digits, 10 per page |
| Commit / repeat | `Enter`; hold a grid key to keep queuing | same |
| Queue ×5 | `Shift` + grid key | none today |
| Back | `Esc` | same |

- Grid keys are shadowed by global letters only while a menu is open (the dispatcher already has `kbCtx`, 13746), so `P` while the Produce menu is open closes it; `A` inside it is an item. That is consistent: a menu owns the letter block until you leave it.
- Each card prints its keycap (the badge code at 13659 already exists).
- **Options → Controls** shows the full table and lets the player rebind any row. One `tm_keys` JSON entry. This is the "entire keyboard" ask made visible.
- **Touch:** nothing changes (no keyboard).
- **One-Button Law check:** this is strictly fewer presses (4 → 2) and is all optional; the mouse path is untouched.
- **Cost:** about 150 lines in the `HOTKEYS` block, plus the manual paragraph. Low risk; no sim code is touched. The strike seat decides whether `F` stays "fire".
- The Adversary should attack: is WASD removal acceptable to players who learned it (keep an option "Camera: WASD").

---

## 8. Music player

**Soundtrack window** (`#musicModal`, 828–845): two lists (♫ PEACETIME, ☢ COMBAT), a YouTube-link adder (`#ytUrl`, `+ PEACETIME`, `+ COMBAT`), "USE LOCAL FILES (NO ADS)" toggle, local-file adders (`lmAddPrep`, `lmAddCombat`), a note line. In code: `MUS` (1439), YouTube API loader (1445), `YT_DEFAULT` (default list, 1384), local-file backend (1380s), `musToggle` (1481).
- **Verdict: KEEP, UPGRADE.** The game ships exactly one track (`audio/the_fire_rages.m4a`, menu only); in-game music depends on the player pasting YouTube links, or on the shipped `YT_DEFAULT` list, which streams third-party videos with ads (`adOn`/`adPoll`, 1439) and may be blocked or removed. That is fragile for a game whose "atmosphere and tension" the President listed as a core good.
- **Concrete:** ship 2–3 licensed or original tracks (PREP, COMBAT) in `audio/` as the default; keep YouTube and local files as the advanced "your own" option. Merge the two ♫ MUSIC and ≣ PLAYLIST drawer buttons into one ♫ button (click = mute; long-press or right-click = playlist).
- **Ads toggle** wording ("NO ADS") is a symptom: with bundled defaults it disappears.

---

## 9. Recorder

`REC` (7969), `recStart`/`recStop`/`recToggle` (8017), `recWrap` (7971), UI `recSetUi` (7970). Button in the drawer (`#btnRecord`, 886), red dot (`#recDot`), end-screen `⏺ SAVE RECORDING` (`#endRec`, 908), and an Options mode switch (game-only vs whole-tab).
- **Verdict: KEEP (the feature), MERGE (the settings).** The recorder makes the shareable clips that spread the game; keep. The Options mode toggle (#20) goes into a small menu on the record button. The key `R` moves to `F10`.
- Flag: "Recording needs Chrome, Edge or Firefox" toast (8023) is the only error; fine.

---

## 10. After-action report

`#endScreen` (903–): title, rank, DOWNLOAD REPORT (`downloadAARReport`, 13113), SHARE (`shareAARReport`, 13123), SAVE RECORDING, seven tabs (OVERVIEW, ECONOMY, MILITARY, COMBAT, RESEARCH & CONSTRUCTION, WORLD, PERFORMANCE; 914–921), RETURN TO COMMAND (`#endReturn`).
- OVERVIEW / ECONOMY / MILITARY / COMBAT / RESEARCH & CONSTRUCTION / WORLD: **KEEP.** The economy page includes the new Fear chart (12839–12842). Good; it is the one place the player can read what the war did. UPGRADE: add pages for warheads and strike use, the Walls, the Hammer's kills — everything the `strikes`, `ground` and `enemy` seats add.
- **PERFORMANCE tab: MERGE** into the downloadable file only. It is a developer diagnostic (frame timelines) shown to every player (`pgPerf`, 922). Keep it in the HTML report and drop the in-game tab.
- **DOWNLOAD REPORT / SHARE:** KEEP. The footer text hard-codes a GitHub Pages URL (13111, 13127). If the game moves, both share links break; read it from `location`.
- **Victory/defeat copy** (`end()`, 12717). The three outcomes (win/lose/stalemate) are good. v4.18 verdict screens are coming; leave the hook.

---

## 11. Photosensitivity and accessibility (full list)

Photosensitivity warning (`#photoWarn`), Photosensitivity Mode, Flash Reduction, Reduced Motion, Screen Shake, Film Grain, Cinematics, Colorblind Bars, UI Scale, Edge Scroll are covered in §3.
- The **screen-flash governor** (`FL`, `screenFlash`, 958–959: at most 2 peaks in any rolling second, ≥80 ms rise, 400 ms in photo mode) is exactly right. KEEP.
- `prefers-reduced-motion` on first run turns the mode on (13592–13593). KEEP.
- **Gap:** no text-size or contrast option beyond UI Scale; the HUD uses 8–10 px labels (`.cell .l`, `.ap-*` at 8–9 px). Cross-check: UI scale at 140% mostly fixes it.
- **Gap:** no keyboard focus path for the menus (title buttons are `button`s, good; HUD "buttons" are `div.hbtn`, not focusable). The grid hotkeys help; real tab-focus would be better.

---

## 12. Mobile layout

Three media blocks: `(pointer: coarse)` (379–390), `(max-width: 900px)` (391–420), `(max-width: 560px)` (52). Touch controls: drag-scroll, pinch-zoom, tap, long-press cancel, strike aim+confirm.
- **KEEP** the touch model. It is documented and tested in v3.18.
- **UPGRADE:** `#srBar` (special resources) is hidden under 900 px (400), so phone players cannot see their Steel/Oil/Rare Earth/Uranium status; it falls back to the Stats modal. These resources are an intended "bonuses, not requirements" system (CLAUDE.md); hiding them on the main platform for casual play is a mistake. Show a one-line icon row.
- **UPGRADE:** building descriptions live only in `card.title` (13280); touch has no hover. Long-press to read.
- The dbg FAB (🐞) and the fx chip fight for the bottom corners with the build bar. Cut the FAB (§5).
- `.has-tip` tooltips (`data-tip`) are hover-only; 20+ numbers are explained only there. A tap on a top-bar cell should open the same text.

---

## Dead weight

1. **STAND DOWN** (445, 12711): a button that cannot do anything.
2. **FEEDBACK** (449, 718, 1000–1001): two buttons to an empty URL.
3. **📺 WATCH A VIDEO** card (1067): "coming soon".
4. **TECH ERA** subbar cell (873), **TECH build tab** with one building, **★ READINESS** drawer button, **💡 TIP** drawer button.
5. **Classic Tracers / Classic Explosions** (`CLASSIC_PROJ`, `CLASSIC_BOOM`): two legacy code paths (about 20 early-returns, 5634–5779, 1693, 1773, 5726) preserved for a look no one chose.
6. **Star Density, Sound Test, SOUND: RECORDED/SYNTH** options.
7. **Cached Unit Art / Full Effects / Adaptive Effects**: three toggles for one concept (§3).
8. **Five guidance toggles** that duplicate the six-mode picker.
9. **`lose_stab` "Deorganized"**: an unreachable medal (1015).
10. **Empty-achievements branch** (1061) and `ACHIEVEMENTS` header comment (1003: "framework only (no achievements defined yet)"). Stale scaffolding text above 38 real medals.
11. **`pickDesignated`** (10561–10564): the code comment itself says Fire Control was removed and this is "a permanent, harmless no-op… safe to delete once those callers are gone". The calls are at 10426–10434. Not strictly front-end, but the comment is the only trace; flagged for `systems`/`defense`.
12. **Changelog inside the page** (163 KB). Dead weight at load.
13. **Header comment** `TOTAL MOBILIZATION — v3.0.0 (THE 3.0 UPDATE pt.2…)` at 945, while the game is v4.16.0. The sw cache key is still `tm-v1` (`sw.js`, line 6) with the comment "Bump CACHE to force a refresh"; it has never been bumped, so returning players can be served an old shell.
14. **`+ = - _` in the hide-HUD nav list** (13827): keys that do nothing.

## Broken or invisible

1. **Manual building-cost table is wrong** (13171 vs 4509/4523): influence shown ≈2× real; manpower shown ×1.3. (FALSE-looking numbers on the one page that promises exact costs.)
2. **Manual ① "At 0 stability you lose"** (785) and **Quick Start step 5** (771) contradict the code (crisis, not defeat; 4475–4481, 8438) and the HUD tooltip (856) and the TIPS (12651).
3. **Influence "caps your army size"** (HUD tooltip 855; manual 784). `armyCap` uses manpower (4433).
4. **`lose_stab` medal is unreachable** (1015 vs 8397, 8438).
5. **Colorblind option** changes only health bars (`bar()`, 12024); the rest of the HUD is untouched. The option name oversells.
6. **Space and `M` act while typing** in the playlist box (13830, no input guard).
7. **`Esc` leaves most windows open** (13830) and never opens the pause menu.
8. **`HOW TO PLAY` is not how to play** (opens the guidance picker, 12711). The Manual is unreachable from the title (only 13160).
9. **Full Effects OFF also disables auto-lowering** (982) — the "low-end" setting removes the low-end protection.
10. **Tips that contradict the game:** "Strikes cost stability, not just IC. Uranium Enrichment makes every strike cheaper in both" (12644, the manual at 797 says nuclear and MIRV cost a warhead and no stability); "Hitting 0 stability…recoverable crisis" is correct but contradicts the manual; "Allies costs influence once, permanently lowering your influence cap" is correct; "You should typically aim for about 400 mobile units in a Total Invasion" (12671) is from an old balance; "You're cool." (12674) is a joke slot in a coaching deck; "Please don't research everything" (12678) tells the player to cap themselves, against tenet #1.
11. **EXTINCTION is unmedalled and the custom editor stops at 2.4×** (748) while EXTINCTION is 4× (4204).
12. **Tooltips explain numbers only on hover**, not at all on touch.
13. **Share links hard-code** `https://rheava-26.github.io/total-mobilization/` (13111, 13127).

## Missed chains

- **Stats and strikes → HUD:** the stockpile of warheads and rounds is in the top bar per the manual (797) but the HUD cell list (851–867) has no such cell; I found no `hWarheads` or equivalent. The player cannot see their ammunition at a glance. (Cross-seat: `strikes`.)
- **Fear → tutorial:** the Fear chip and Alarm Panel exist, but no lesson, no tutorial step and no manual section explain what the bands mean. The `LESSONS` list (14139) has eight cards and none for Fear.
- **Drop forecast → minimap and manual:** the forecast zone is drawn on the ground and minimap (7002) but the manual's "Autofleet's plan" never says it exists.
- **Research combos → UI:** research nodes that need combos show prerequisites by line only; the research window never says "this unlocks the building Y". (Cross-seat: all research seats.)
- **Society states → HUD:** `soc` changes the sky and tint but the HUD never shows "your society is: Verdant". The research window has no society chip.
- **Achievements → everything:** none of the 38 medals reference Fear, Walls, the Hammer, seabed, warheads, allies or Dread. The in-flight v4.17–4.18 systems need medals at the same time they ship.
- **Verdict screens (v4.18) → AAR:** the report tab list is fixed at seven; build the new verdict screen as page 0, not a bolt-on.
- **Measures side panel (v4.18) → drawer:** the drawer is where a new panel will land. The drawer needs to be thinner first (§5) or it will carry a fourth section of 5–8 buttons.
- **PROJECTS tab (v4.17):** adds a tab. Do the TECH-into-INFRA merge now so the number of tabs does not grow.

---

## The Keeper's top 5

1. **Rebuild the hotkeys** as grid keys, one press per item (`Q…B`), letters for verbs, arrows for the camera, a real Controls screen with rebinding. This is the President's direct ask, and the only way the whole keyboard gets used.
2. **Cut the clutter in one pass:** STAND DOWN, both FEEDBACK buttons, WATCH A VIDEO, Star Density, Sound Test, the SYNTH toggle, Classic Tracers, Classic Explosions, TECH ERA cell, ★ READINESS and 💡 TIP drawer buttons, the 🐞 FAB. Options drops from 27 controls to about 13.
3. **Merge to three:** one **Graphics** setting (AUTO/HIGH/LOW) in place of three toggles, one **Guidance** setting (GUIDED/LIGHT/NONE) in place of six modes plus five toggles, one **Flashes** setting in place of two.
4. **Fix the lying text:** the Manual's building-cost table (13171), "0 stability you lose" (785, 771), "influence caps your army" (855, 784), the unreachable `lose_stab` medal (1015), the stale TIPS (12644, 12671, 12674, 12678). The manual is the one place the game must not mislead.
5. **Fix the first minute and Esc:** play the intro once, warn once, show the Manual from the title, make `Esc` open the pause menu and close every window, and stop `Space`/`M` firing inside text boxes (13830).
