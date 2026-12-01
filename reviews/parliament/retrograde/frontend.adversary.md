# Seat 13: `frontend` — Adversary's paper

*Attacking the Keeper's paper (`frontend.md`). Every code claim was re-grepped against `title.html` as it stands (14,804 lines, 2,077,215 bytes). "FALSE" means the claim is wrong; "OFF" means the claim is right but the line number is not. Line numbers are the real ones.*

**My stance.** The Keeper's clean-up is mostly right and I will not waste the President's time defending dead buttons. Three things I fight hard. First, the Keeper weakens photosensitivity in four places while saying "protect it". Second, the Keeper's hotkey plan fights the lane that is already being designed. Third, a handful of the Keeper's facts are wrong in ways that change the verdict.

---

## 1. Fact-check

Line numbers in the Keeper's paper drift by a lot in the top half of the file, not "1–2". The HUD block is close, but the JS near the top is off by about 8.

| Keeper's claim | Result |
|---|---|
| `FEEDBACK_URL = ''` at 1000, `openFeedback` at 1001 | **OFF.** Real lines 992 and 993. Behaviour is right: empty URL, toast "Feedback form coming soon!". |
| `updatePhotoLine` at 960, `setPhoto` at 961, `PHOTO_LOCKED` at 957 | **OFF.** Real: 962, 963, 958. |
| `fxTick` 981–993; the line "if (!fullFx \|\| !fxAuto) { FX_Q = 1 …}" at 982 | **OFF by one on the start (980); line 982 is right and the claim is TRUE.** Full Effects OFF does pin the scaler to full. |
| `ACHIEVEMENTS` 1008–1051, header comment at 1003 | TRUE. |
| `lose_stab` at 1015 can never unlock | **TRUE.** The only loss strings are `ALL CITIES LOST OR OCCUPIED` (8397) and `COUP — …` (8438). The test `/STAB/` cannot match either. (A third `end(...)` at 9719 is a win.) |
| Manual cost table prints influence `round(ic*.07)+4` and MP `round(mp*1.3)`; game charges `infCostOf = round(ic*.035)+2` | **TRUE.** `fillManualBuildings` is at 13163 (Keeper: 13162); the bad line is 13171; `infCostOf` at 4509; surface `mpc = d.mp` at 4523. Good catch by the Keeper. |
| Quick Start step 5 "hit 0 stability and it's over" (771); Economy "At 0 stability you lose" (785) | **TRUE.** Real lines 771 and 785 match. Crisis constants at 4475–4481, coup at 8438. |
| Influence tooltip "caps your army size" (HUD line 854) | **TRUE** (line 854; the Keeper's "855" in the Broken list is off by one). `armyCap` is at 4433 and uses manpower. |
| `lose_stab`, `couped` etc. | See above. `couped` desc matches 8438. TRUE. |
| Changelog is "163 KB… a fifth of the file" | **FALSE.** 163,669 bytes of 2,077,215 is **7.9%**. The Keeper (and CLAUDE.md) think the file is ~537 KB; it is nearly four times that. The changelog is not the weight problem. The perf and art code is. |
| "174 entries" | TRUE (`grep -c '<p><b>v'` = 174). |
| Service worker: "cache key still `tm-v1`… returning players can be served an old shell" | **FALSE.** `sw.js` serves HTML **network-first** (`req.mode === 'navigate'` → `fetch`, cache only on failure, `sw.js` lines 19–23). Only icons, manifest, and the audio files are cache-first. Players do not get a stale `title.html`. Delete this line from Dead Weight 13. (The stale comment `v3.0.0` at 945 is real.) |
| `CLASSIC_BOOM` "≈10 early-returns, delete the flag and the dead branches" | **PARTLY FALSE.** `CLASSIC_PROJ` has about 7 early returns (5634, 5643, 5679, 5763, 5768, 5779, plus smoke at 11097/11106/11134). But `boomClassic` (6531) is not dead: `boom()` sends **melt and collapse** styles through it even with the flag off (6499, 5726). Deleting "the old path" would break those. Only the flag can go, not the function. |
| Colorblind option changes only `bar()` (12024) | TRUE. `cbMode` has exactly one use site (12024). |
| 38 achievements | Not re-counted; the list header at 1008 is real. |
| Esc handler at 13830 closes only `optsModal`, `scenModal`, `resModal`, drawer, selection | **TRUE** (13830). Keeper's second claim — "Space and `M` have no input guard" — also TRUE (13828–13830). Only the `R`/`H`/`V` lines are guarded. |
| Hotkey dispatcher 13746–13819 | TRUE; `kbCtx` is at 13746. It returns `null` while any modal other than research is open (13749). That matters below. |
| `KB_PAGE` 13652 | TRUE. |
| "27 controls" in Options | TRUE (I counted 27 rows, 687–718). The Keeper's "about 13" list actually names 13 plus Controls = 14. |
| Building counts ECON 11, PROD 9, DEF 22, INFRA 14, TECH 1, SPEC 24 | TRUE (81). |
| Photo warning "every launch until mode on or box ticked" at 14790 | TRUE as a comment, but the real gate is at 14793–14801. See §2. |
| dbg FAB at 341, `Shift+Alt+D` at 12428 | TRUE (FAB CSS at 340, markup 941, key at 12428). |

---

## 2. Photosensitivity: every cut I will fight

The President's words (ROADMAP line 719): *"I really do not want someone who's photosensitive to click the photosensitivity button and then it just does nothing… if I just lied, it would be fucked up."* and asked for an **"obnoxious full-screen launch warning"**. The recorded decision is "**every launch until opted out**", plus a title-screen state line. The Keeper's paper overrules this in the first section.

**A. The warning (Keeper §1: "show only until answered once") — REJECT.**
- Today the gate (14793–14801) re-shows unless photo mode is on or the player ticks "Don't show this again". That is already an opt-out. It costs one click.
- The Keeper's version makes a single "Continue" silence it forever. A shared computer, a sibling, a cleared profile, a browser update: any of these and the one safeguard is gone, with nothing to bring it back. The player who is not photosensitive loses one click; the player who is loses the only warning.
- Keep the President's rule exactly. If the intro is played once (see §4), the warning must still precede **every** intro play and **every** first-ever match. Do not couple the two.

**B. Flash Reduction merged with Photosensitivity into a "Flashes: FULL / REDUCED" picker (Keeper §3 #15) — REJECT the merge.**
- Today there are two real, different tools. Photo mode is the master switch and locks four toggles (`PHOTO_LOCKED`, 958). Flash Reduction (`flashRed`) is the small step *below* it: it dims nuke and muzzle flashes (6473, 6475, 8699, 11980, 11999) but keeps every other effect.
- `setPhoto` saves and restores the player's own `flashRed` (`PHOTO_PRE`, 957/965/967). A picker "next to" Photosensitivity must keep that save and restore, or turning photo mode off will silently re-enable flashes the player had turned down. The Keeper's one line does not say it will.
- A mild-sensitivity player (the likeliest real user) wants Flash Reduction **without** losing glow and beam brightness. Folding it into a picker adds nothing and risks a regression. Verdict: **KEEP both.** Rename for clarity only.

**C. Cut Classic Tracers (Keeper §3 #18) — DEFEND the lever, not the label.**
- `CLASSIC_PROJ` ON turns off the whole impact flipbook and spark layer: `imxCan` returns false (5634), `hitFx` and `groundHitFx` return early (5643, 5768), and the imp/spark particles are never made (5679, 5763, 5779). Those are exactly the bright, frequent, short flashes that `PPA`/`flashRed` dim but do not remove.
- So today a photosensitive player has a real way to remove thousands of small flashes per minute in a big fight, and the Options text never says so. Cutting the toggle removes that lever with no replacement. The ROADMAP's own photo-mode gates also run with Classic on (lines 659, 673: "photo ON, Classic and Synth").
- **Verdict: do not delete the flag.** Either (a) keep Classic Tracers but move it under ACCESSIBILITY with the honest label "Fewer impact flashes", or (b) make Photosensitivity Mode set it internally. Option (b) changes how the mode looks; I prefer (a). If the President wants it gone, the cut must be paired with a measured flashmeter result with photo ON and no `CLASSIC_PROJ`.
- Classic Explosions is *not* a flash lever (the v4.11 build-up flash is "classic-size", so classic is no gentler). That cut stands, **but see the `boomClassic` warning in §1.**

**D. "Graphics: AUTO / HIGH / LOW" (Keeper §3 #8–10) — the merge hides a trap.**
- "LOW pins low" is undefined. The real low-end switch is `fullFx = false`, which turns on the count-based dial-backs (`fxHeavy` 8503, `_heavyLOD` 11416, `_extremeLOD` 11425, `_partCap` 1300 at 11330). `FX_Q` alone does not do that. The merge must map LOW to `fullFx = false` **and** `fxAuto` on, or low-end players lose the very protection the Keeper complained was disabled (982).
- The Keeper also lists the Cached Unit Art toggle as a speed trick "nobody should decide". It is also the **exact-parity oracle** the render gates use (ROADMAP 759: "render-mutation gate byte-identical… `SPRITES_ON` … both persist"). Keep F9 and the stored key. Hide the Options row; do not remove the option.
- Sprite caching is not a photosensitivity lever, but the **zoom/effects ladder is**: when frames run long, the game thins particles. Photo mode must keep working in AUTO, HIGH and LOW. Ask the builder to run the flashmeter in all three, with photo ON.

**E. Gaps the Keeper never audited.**
1. **Options toggles are not keyboard-operable.** Every `.toggle` is a `div` with a click handler and no `tabindex` or `role` (lines 687–720; `grep tabindex` finds only `#photoLine` at 447). The Keeper's §11 notes HUD buttons are `div.hbtn`, but never names the Photosensitivity toggle. A keyboard-only or switch-access photosensitive player can reach the title line (it has `tabindex="0"`) and the warning's two real buttons. After that they cannot change anything. Make all toggles `role="switch"` with `tabindex="0"` and Space or Enter.
2. **No hotkey for the mode.** The Keeper proposes F-keys for Options and Manual but nothing that takes a player from "that flashed" to "mode on" in one press. Today, mid-fight, it is Esc → pause → Options → find the row (27 rows today) → click. See §3 for my proposal (a global key that works on the title, in the intro, in a modal, and in a fight).
3. **HUD and minimap flash paths are unmeasured.** ROADMAP 693 says the flashmeter is canvas-only. The Keeper praises the Influence-reset flash and the gold flash (HUD, v3.102) but never asks whether they are flagged. They are covered by `body.photo * { animation: none !important }` (422) and a static border (424), so they are safe in photo mode. But the **non-photo** Flash Reduction player gets the full `momresetflash` (83) and `attnPulse` (90). Say so, or gate them on `flashRed` too.
4. **Two open items from the ROADMAP (693): heli rotors and the jet exhaust wobble animate in photo mode.** The code now has `photoMode` branches around the rotors (2682–2735) and jet flame (2156), so the lines may be fixed, but there is no note that they were re-measured. The Keeper should have listed this as "verify", since the paper says "KEEP. Protect it."
5. **The intro is the first thing a new player sees and it has a 1 Hz cursor blink and a ~9 Hz text shake** (`tmBlink` 14664, `tmShake` 14666, `.11s` loop). Both are killed by the `body.photo` rule, **but only if photo mode is already on when the intro starts**. That is why the warning must stay before the intro on every play (A above). The Keeper's "play the intro once" is fine on its own; "warn once" is not.
6. **Esc must not dismiss the warning.** The Keeper wants "Esc closes every window". The `#photoWarn` dialog is an `alertdialog`; if a generic Esc closes it, it acts like "Continue" and drops straight to the intro with the mode off. Exclude `#photoWarn` and `#extinctConfirm` from any close-all.
7. **`prefers-reduced-motion` turns photo mode on at first run (13592–13593).** KEEP — the Keeper agrees. I would extend it: if the browser reports reduced motion, skip the warning's "Continue" being the default focus (it focuses "Turn on", which is already right at 14801). Fine; no change needed. Noted only so nobody "simplifies" it.

---

## 3. The hotkey proposal against the lane

**The lane's layout:** `1–5` Produce / Research / Strike / Projects / Measures · `Q W E R T Y` build categories · `A S D F G` and `Z X C V B` build slots · `Space` pause · `[ ]` speed · `Tab` latest alert · `H` capital · `J` thickest push · `K` biggest boss · `F5–F8` camera bookmarks · `M` minimap · `N` Alarm Panel · `Shift+Q/W/E` selected-building actions · `Delete` demolish · `F1` manual · `F2` options · `F3` report · `Esc` close.

**The Keeper's layout:** `P R S A` verbs · `Y` Fear · `I` Status · `O` Options · `H/V/M/N` hide HUD / zones / music / next track · `F10` record · `Home/End/Backspace` jumps · `, .` city cycling · `- =` zoom · `Q…B` grid of **15** items per page, with letters shadowed only while a menu is open · `Shift+grid` queue ×5 · rebinding.

### Direct collisions

| Key | Lane | Keeper | Result |
|---|---|---|---|
| `R` | build category | Research | clash; Keeper's own grid also uses `R` as an item |
| `A` `S` | build slot | Allies / Strike | clash |
| `Y` | build category | Fear panel | clash |
| `H` | jump to capital | hide HUD | clash |
| `M` | minimap | music | clash |
| `N` | Alarm Panel | next track | clash (and the Keeper's Fear panel at `Y` is the same panel) |
| `Tab` | latest alert | page the menu | clash |
| `F` | build slot | fire the strike (kept) | clash; 13820 treats `F` as fire in every context |
| `Shift` + letter | `Shift+Q/W/E` selected-building action | `Shift+grid` = queue ×5 | clash |
| `1–5` | five panels incl. Projects, Measures | `1–4`, with `4` = Allies | The lane drops Allies from the number row. |

The Keeper's paper was written without the lane. These are not small. **The lane should win**, because (a) the President asked for it, (b) it avoids the mode trick below, and (c) it keeps the verbs on the number row, which today's players already know.

### Where the Keeper's design is worse

1. **The Keeper's grid is modal by design.** "A menu owns the letter block until you leave it: `P` closes the menu, `A` is an item." That is the same overloaded-key problem the Keeper complained about in digits (§7 #3, "digits mean three different things"), moved to letters. The lane is modeless: category key, then slot key. Same two presses, no hidden state.
2. **15 per page versus the lane's 10.** The Keeper's 15 is a real advantage: DEF has 22 buildings and SPEC has 24 (lane: 3 pages for each; Keeper: 2). But 15 slots need `Q W E R T`, which the lane uses for categories. Take the lane's 10 slots and add a page key (Tab is taken, so `` ` `` or `.`), or fix it in the lane by splitting DEF and SPEC into sub-groups. The `economy` and `defense` seats own that.
3. **The Keeper's "4 → 2 presses" claim is not a gain over today's second press, it is a gain over today's third.** Under the lane the build bar must be armed. If the category letter arms it, the count is also 2. Make sure the lane does that (`Q` alone opens ECON and arms slots), or the lane is 3 presses (`B`, `Q`, `A`).
4. **Keeper's WASD removal with an option "Camera: WASD" cannot ship.** `A S D` are lane slot keys, so no option can restore WASD without disabling the slots. Say plainly: the camera is arrows, edge scroll, minimap click, `F5–F8` bookmarks and `H/J/K` jumps. That is enough, but keyboard-only players without arrows on a small keyboard have no pan except bookmarks. Note it for the President.
5. **Keeper's `Home/End/Backspace` and `, .` are redundant** with the lane's `H J K` and bookmarks. Drop them.

### What the Keeper has that the lane lacks (steal these)

- **Keyboard zoom** `- =` (no handler exists today; the "nav keys" list at 13827 names `+ = - _` but there is no code). The lane has no zoom key. Add it. Free in the lane.
- **`Esc` with nothing open opens the pause menu** (no handler today; only `#backBtn` at 13140). The lane says only "Esc close". Add the fallback, with the guard in §2E6.
- **Fix the missing input guard** on `Space` and `M` (13830). Whatever keys the lane ends with, the dispatcher must ignore keys while the focus is in `INPUT`, `TEXTAREA`, `SELECT` or a contenteditable. This is a real bug today (the YouTube link box).
- **Esc closing every window** (Manual, Playlist, Achievements, Changelog, Status, Scenario editor), except the two confirm dialogs in §2E6.
- **A Controls screen with rebinding** (`tm_keys`). With 40+ bindings this is now needed, not optional. Rebinding must refuse a key that is already in use and must never rebind the photosensitivity key (below).

### Homes the lane still needs (nobody has given them one)

| Function | Today | Suggestion |
|---|---|---|
| **Photosensitivity toggle** | none | **`F4`**. Global: works on the title, in the intro, in any modal, in a fight. It must bypass `kbCtx` (which returns null while a modal is open, 13749) and the intro's catch-all key handler (`onKey` swallows every key, 14782). Toast "Photosensitivity Mode: On/Off". F4 is free in the lane (F1–F3, F5–F8). |
| Hide HUD | `H` | `F9`? Taken today (sprite cache, dev only). Use `F10`. |
| Coverage zones | `V` | `V` is a slot. Use `Z`+`Shift`, or `F11`/`Shift+M`. Ask the lane. |
| Music toggle / next track | `M` | `Shift+M`, or in the drawer only. |
| Record clip | `R` | `F12` or `Shift+R`. The Keeper's `F10` is fine if hide-HUD moves. |
| Allies | `4` | The lane gives `4` to Projects. Either fold Allies into Measures, or give it `Shift+4`. The Keeper wants it on the top bar; I agree, it is a top-level verb. |
| Turn mode | `T` | Not in the lane. See §4. |
| Fire a strike | `F` (strike ctx) | `F` is a slot. Keep fire on `Enter`; repeat last strike needs a new key (suggest `Space`-hold is taken; use `Shift+Enter`). Ask the `strikes` seat. |
| Status modal | none | `F3` is the lane's report. Put Status on `Shift+F3`, or leave it to the 📊 button. |

---

## 4. Disagreements with specific verdicts

**Title and flow**
- **02 HOW TO PLAY → "FIELD MANUAL" (Keeper): DISAGREE on naming.** A new player pressing "How to play" who gets a wall of nine collapsed sections is worse than the picker that asks how much help they want. The picker is the better first door. Keep 02 as it is, rename it GUIDANCE or START HERE, and add a Manual link to the footer (the Keeper's `F1` is the lane's too). *Both* are cheap; the question is only what "02" does.
- **03 SCENARIOS merged into BEGIN (Keeper): AGREE, with one change.** Show the strip under BEGIN but keep GENERAL as the default and keep EXTINCTION's confirm (451–459). The Keeper puts RECRUIT first, which makes it the visual default for new players; that is fine, but do not change `pendingDiff` default (739).
- **05 STAND DOWN, both FEEDBACK buttons, WATCH A VIDEO: AGREE, CUT.** But keep a way for the President to restore feedback (a one-line `if (FEEDBACK_URL)` around the button).
- **"Play the intro once" (Keeper): PARTIAL.** The ROADMAP says "ALWAYS-PLAY GATE" was a deliberate choice (comment 14788). It is a tax on repeat players, so a shorter intro is fine, but it is also the **tension** the President cares about ("Atmosphere and building tension"). I would not cut it from the replay path, and the SKIP button already exists after first view (14773). The Keeper's real claim is that it costs a tenth-time player time. A skip already fixes it. **Verdict: KEEP as is.** Only the *warning* gating (§2A) matters more than the intro length.

**Options**
- **Star Density CUT: AGREE.** (Check the stars are not a photo concern; `buildStars` twinkle is gated on `photoMode` at 4298, so frozen. Fine.)
- **SOUND: RECORDED/SYNTH CUT: DISAGREE in part.** The Keeper says "the code already falls back to synth when a file fails". The ROADMAP's own gate list runs "Classic and Synth" as a test path. A player with a bad audio device or on a data cap might choose synth. If it goes, keep the `tm_opts.snd` key as a dev override so the harness still runs.
- **Sound Test CUT: AGREE.**
- **Turn Mode MERGE into Options (Keeper): REJECT as written.** The Keeper's argument ("contradicts the tension the President protects") is a taste call against an **opt-in** setting that is already medal-flagged as assisted (`G.ach.altered`, 10622). Turn mode is also the **only no-time-pressure option in the game**, which is a real accessibility tool for players who cannot play a real-time game at all. Moving it to Options without a hotkey makes it harder to find. Better: keep the one top-bar button, hide the four step buttons (already hidden when off), and **move the Options row under ACCESSIBILITY**. The `T` key needs a home in the lane.
- **Colorblind option "UPGRADE": AGREE** with the Keeper's both outs. My preference is the palette swap at `:root`, because the red/green research nodes, income arrows and the Fear chip are the larger problem.
- **Guidance: three modes GUIDED / LIGHT / NONE: AGREE**, but **STREAMLINED → GUIDED is a regression.** Its only distinct feature is Progressive Reveal (`hideUnimportant`; 13262 hides build tabs until earned). Making that "hidden by default behaviour of the two guided modes" means a returning player who picks GUIDED to get tips also loses tabs. The Keeper says nothing about whether it can be turned off. Make Progressive Reveal a visible checkbox inside GUIDED, or keep STREAMLINED as a fourth mode.

**HUD**
- **TECH ERA cell CUT (Keeper): CONTESTED, and not the Keeper's seat.** The brief puts "the tech-era chip" in seat 1 (`ages`). The cell is `#hRes` / `#resR` (872, updated at 13521). The `ages` Keeper may need it to carry the era-upgrade story. Defer to `ages`; mark this CUT as "proposed, pending `ages`". The Keeper is right that the research window header already shows the era (13411).
- **TECH build tab MERGE into INFRA: AGREE.** With the lane's six category keys (`Q W E R T Y`), the Keeper's merge leaves five and frees `Y`. Note: the lane has six *slots* for six categories today, so the merge is optional for the lane; the real reason is that one card does not deserve a tab.
- **Drawer: cut ★ READINESS and 💡 TIP: AGREE.** **Cut 🏆 ACHIEVEMENTS from the drawer: DISAGREE.** The Keeper calls its own verdict soft. A medal that pops in a fight ("Dead Man's Switch") is something a player wants to open right then. One button costs nothing. KEEP.
- **PERFORMANCE tab in the after-action report MERGE into the file only: DISAGREE.** It is a *diagnostic* the President uses to find lag (the whole of v4.7–v4.9 was driven by it, ROADMAP 759). A player with lag who cannot see why will not download an HTML file. Make the tab collapsed or labelled "DIAGNOSTICS" instead.
- **Rotor and Sky Caps MERGE into Air: DEFER.** `capital` aircraft (Sky Caps) were put in their own tab because the roster is large. The `airsea` seat owns this. Not a frontend call.
- **Changelog "UPGRADE: lazy-load from `changelog.html`": REJECT.** The game is a single file, by decision. A second fetched file breaks offline play (the sw cache list `ASSETS` at `sw.js:7` would have to learn it), breaks `file://` play, and the saving is 7.9% of a 2 MB file that is already downloaded. If the file must shrink, trim the history to the last 30 entries and link to the ROADMAP. A cheaper win: build the changelog DOM on first open.
- **INFRA tab buffs panel REWORK, move to GARRISON hover: AGREE.**

**Manual and text**
- **Fix the cost table, "0 stability you lose", "influence caps your army", the TIPS: AGREE, ship first.** These are plain lies.
- **Keeper missed:** the Manual strikes paragraph (797) says "**Nuclear and MIRV strikes cost a warhead and no stability; Firestorm, Antimatter Strike and Mind-Forge still spend stability**". TIP 12644 says "Strikes cost stability, not just IC. Uranium Enrichment makes every strike cheaper in both". The Keeper lists this TIP as stale, correct, but the in-flight v4.18 plan ("strikes cost no stability") will make the Manual stale **again** within a release. Do not rewrite the strike lines now; put one placeholder and a ROADMAP note.
- **The Keeper's TIPS verdict ("8–10 evergreen tips, drive the rest from `LESSONS`"): AGREE** but "Please don't research everything" (12676) is worse than stale. It tells the player to cap themselves, against tenet #1, and the stability-cap statement is gone since v4.5. Cut it first.
- **Whole-manual rewrite to the style rule: AGREE.** But the "Autofleet's Plan" section (805–824) is the answer to the President's old complaint ("the invasion plan was never explained"). Do not shorten it; **split it** (a one-screen summary first), as the Keeper said, and keep the long text.

**Achievements**
- `lose_stab` CUT: AGREE (unreachable). **But** replace it, do not leave a hole: the stability-crisis story has no medal at all. A "Survived a Crisis" medal is trivially testable from `G.crisisCount`. The Keeper wrote "nothing rewards what the President loves" and then added no medal for the crisis system, which is the President's own complaint (#7, "instant defeat felt jarring").
- `totalmob` raise to 5,000: **AGREE; also keep the 1,000.** Milestones need a ladder, not a move.
- `win_extinction` ADD: AGREE.
- "Empty-state branch CUT": trivial AGREE.

---

## 5. Prosecuting the Keeper's KEEPs

1. **Toast overuse (Keeper §5, KEEP).** The Keeper notes one 1.6 s slot is shared by tips, errors, confirmations and jokes, then keeps it. That is a defect: the photosensitivity confirmation and the "TOO UNSTABLE" warning can overwrite each other. Add a two-level toast (info, alert) or a short queue.
2. **`photoLine` on the title (KEEP; open accessibility group directly).** AGREE. Add a visible *state* in the HUD during play (a small "PHOTO" chip) so a helper or parent can see the mode is on. Today the only in-game sign is that things look dimmer.
3. **Pause menu (KEEP, 3 buttons).** The pause menu has no entry for the Manual or Changelog; the Keeper mentions the changelog only. Add MANUAL and a hotkey list. Right now the two docs are on the drawer, which is closed by default and hidden when the HUD is hidden.
4. **Tooltips "hover only on touch" (Keeper §12).** TRUE and good. But the Keeper's fix ("a tap on a top-bar cell opens the same text") conflicts with the top-bar cells that already have click actions (the FEAR chip opens the Alarm Panel; STABILITY opens a preview). One long-press for text, tap for the action, and say so in the Manual.
5. **The Keeper's "Orientation steps teach the old game" (§4).** TRUE, but the fix list stops at "UPGRADE". There are no steps for Walls, Fear, drop forecast, the Hammer, seabed, warheads. Specify at least that the spotlight walk gets **one new step** for the Fear chip and **one for the strike stockpile**, since those two are on the top bar and the player sees them from the first second.
6. **Fire Control residue.** `pickDesignated` (10564) is a no-op the code itself says is safe to delete, and its callers are at 10426–10434. The Keeper flags it "for systems/defense" and moves on. It is dead code with a comment inviting deletion; this is the `systems` seat's cut, but the Clerk should assign it, not leave it floating.

---

## 6. What the Keeper missed

- **Intro/keyboard trap:** `onKey` in the intro (14782) calls `preventDefault()` on every key. Any new global key (F4 photosensitivity, F2 options) is swallowed during the intro. The fix is part of §3.
- **`#photoWarn` and `#extinctConfirm` need the same Esc rule** (§2E6).
- **No in-game way to see the keymap** besides the Manual paragraph at 775–782. A `?` or `F1` sheet is cheap and is the lane's job.
- **Strike confirm bar on desktop.** `#strikeConfirm` (931) is touch-only. The Keeper keeps it. Fine, but the lane's `Enter` already confirms; make sure it does not ask twice.
- **The Alarm Panel is both `N` (lane) and `Y` (Keeper) and a click on the FEAR chip.** Three doors for one panel; pick `N`.
- **Allies is homeless in the lane** (§3). The President's earlier note says each ally hire is the intended late-game influence sink; the player must be able to reach it from the keyboard.
- **Projects (v4.17) and Measures (v4.18):** the lane gives them `4` and `5`, but the Keeper's drawer plan (§5, Missed chains) says the drawer should get thinner first. Agreed. Decide that the drawer never holds a verb that has a number key.
- **A "controls" screen for touch.** The Manual documents drag, pinch, long-press, but there is no first-run overlay that says so. Mobile players do not read nine sections.
- **The file is 2.08 MB, not 537 KB.** CLAUDE.md and the Keeper both have the old number. Nobody asked whether a 2 MB single HTML file loads acceptably on the phones the Keeper wants to support. Add a load-time check to the measure list.

---

## 7. Top 5 disagreements, with my verdict on each

1. **"Show the photosensitivity warning only once."** *Keeper vs ROADMAP 719.* The President asked for it every launch until opted out. **Verdict: REJECT.** Keep the gate at 14793–14801 exactly. Also: Esc must not dismiss it, a global key (`F4`) must toggle the mode from anywhere, and all Options toggles must be keyboard-operable (they are not today).
2. **Hotkeys: the Keeper's modal grid and verb letters (`P R S A Y I O`, 15 letters per page, letter shadowing) vs the lane.** Ten collisions (`R A S Y H M N Tab F Shift`), and a design that repeats the "same key means three things" fault. **Verdict: the lane wins.** Steal five things from the Keeper: keyboard zoom, Esc→pause menu, the input guard on `Space`/`M`, Esc closing every window, and a rebinding screen. Give Allies, hide-HUD, zones, music, record, turn mode and the photosensitivity toggle explicit homes (table in §3).
3. **Cutting Classic Tracers, merging Flash Reduction, and "Graphics LOW".** Classic Tracers removes the whole impact-flash and spark layer (5634–5779), a real photosensitivity lever. Flash Reduction restores the player's own value when photo mode ends. LOW must mean `fullFx = false`. **Verdict:** keep both toggles (rename them), keep the flag, map LOW explicitly, and require a flashmeter run in AUTO, HIGH, LOW with photo ON before anything ships.
4. **Lazy-loading the changelog from a second file, and the claim it is "a fifth of the file".** The changelog is 163,669 bytes of 2,077,215 (7.9%), and a second file breaks the single-file rule and offline play. The "stale service-worker shell" claim is also FALSE (HTML is network-first). **Verdict: REJECT the lazy-load; delete the service-worker claim.** Build the changelog DOM on first open if the President wants it lighter.
5. **Turn Mode moved into Options and the PERFORMANCE report tab folded into the download.** Both are the removal of a tool the President or an accessibility user needs, justified by taste. Turn mode is opt-in and medal-flagged and is the game's only no-time-pressure option. The performance tab is how lag is found. **Verdict: KEEP both**, relabelled (Turn Mode under ACCESSIBILITY; the report tab named DIAGNOSTICS).

*Honourable mentions.* The TECH ERA cell CUT belongs to `ages` before it belongs to `frontend`. The "02 = FIELD MANUAL" rename sends new players to a wall of text; keep the picker as the first door. `boomClassic` is live code for melt and collapse; delete the flag, not the function.
