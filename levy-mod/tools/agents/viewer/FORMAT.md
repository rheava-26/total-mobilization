# Agent replay data

Two recordings per run, both in the run folder, both JSON lines. `runview.py` reads them and writes the viewer.

## run.jsonl (existing, format 2 adds fields)

Row type is the `t` field: `header`, `s`, `d`, `e`, `c`, `m`.

- `header` has `format` (2 when `view.jsonl` exists), `view` ("view.jsonl"), world size, spawn and agent list.
- `s` sample every 30 ticks: `[id, x, y, hp, hpmax, state, action, script, target]` then, new runs only, `mana, manamax, defense, dead(0/1), scriptProgress`, then (overlap, 12-22 on) `brain, move`: the Levy system that decided the body's goal at its last think (`order` = the agent's action or its standing still, `march` / `hold` = the action led through a fight, `engage` = the combat AI's footwork, `routed`, `rout_led`, `flee`, `fallback`, `grace`, `resupply`, `unarmed`, `bodyguard`, `blast`, `arena`, `other`) and the one that moved it instead of its walk since the last sample (`dodge`, `charge_lane`, `set_dash`, `hook_flight`, `hook_altitude`, `hook_follow`, `hook_other`, `knock`, `avatar`; "" for none). `tools/agents/overlap_measure.py` reads them.
- `d` decision (a tool call and its result; args over 6000 chars are stored as `{_cut, _len}`), `e` event, `c` chat line.
- `m` map snapshot: a PNG in `maps/`, 2 tiles per pixel (4 when the view record is on), about every `LEVY_AGENT_MAP_MIN` minutes.

## view.jsonl (new, agent mode with recording only)

Written by `AgentViewRecorder`. Switch it off with `LEVY_AGENT_VIEW_EVERY=0`. Rows:

- `vh` header: `format` 1, `chunk` 16 (tiles per chunk side), `cell` 4 (explored-map cell size), `every`, `rx`, `ry` (crop half size in tiles), `kinds`, `light_levels` 16, world `w`, `h`.
- `pal`: `{i, c: "rrggbb", n: map name}`. Palette entry `i` is created the first time a colour is seen.
- `nm`: lazy name tables `{item:{id:name}, npc:{...}, proj:{...}, buff:{...}}`, only for ids that showed up.
- `v` tile and light record, every `every` ticks per agent: `{tick, a, c:[cx0,cy0,cx1,cy1], k, d, l, ld, sn}`.
  - `c` is the chunk range of the crop at that moment.
  - A cell value is `palette*8 + kind`. Kinds: 0 air or background, 1 wall, 2 liquid, 3 solid tile, 4 non-solid tile, 5 platform.
  - `k` is full chunks `[cx, cy, rle]`, where rle is `[value, run, value, run, ...]` over the 256 cells in row-major order.
  - `d` is small changes `[cx, cy, [cell, value, ...]]` (at most 12 cells in the chunk changed).
  - `l` and `ld` are the same two shapes for light, 0 to 15 per tile, this agent's own light field. "Seen" is light level 1 or more.
  - `sn` is newly explored 4x4-tile cells as `x, y` pairs (the remembered map, shown dimmed in her view).
- `en` nearby things, every 30 ticks, written only when they change: `{tick, a, e:[[kind, type, x10, y10, w, h, hp, hpmax], ...]}`. `x10` and `y10` are the centre in tenths of a tile. Kinds: 0 enemy, 1 boss, 2 town npc, 3 levy, 4 critter, 5 hostile shot, 6 friendly shot, 7 dropped item (hp holds the stack). A row with no `e` means nothing is near.
- `inv` inventory, written when it changes (checked every 90 ticks): `{tick, a, full?, set:[[slot, item, stack, prefix]], clr:[slot], g:[armor and accessory ids], co: coins, bf:[buff ids]}`. A full snapshot (`full:1`) is written every 18000 ticks so a seek never needs more than that to rebuild it.

## The viewer package (`runview.py` output)

- `view.html`: `viewer.html` with the data inlined by `<!--DATA-->`.
- `data/*.js`: each calls `LV.part(name, index, "<base64 of gzip of JSON>")`. The page unpacks them with `DecompressionStream`, so it needs a current browser; it works from `file://`.
- `maps/`: thinned (about one per 20 game-minutes) and palette-quantised world PNGs, with the agent marker painted out.
- Moments (deaths, combat, chests, crafts, houses, scripts, notes, day and night) are found by the builder, not recorded.

## Old runs

No `view.jsonl`: the viewer follows Ada over the nearest world map, with HUD, bubbles, log, notes, moments and timeline from `run.jsonl`. Her view, fog and entities are new-run only. The inventory is rebuilt from tool results when it can be, else it says "not recorded". Item names use the vanilla table only (`names_vanilla.json`), so modded items show as `Item 1234`.

## Size

See the figures in the README or the commit message for the measured bytes per game-minute.
