# World pick for the 12-20 squad run

Operator: an Opus session on branch `run-1220-squad`. OBSERVED means measured from the .wld tile data with `levy-mod/tools/agents/worldpick.py`, or seen on its renders. INFERRED means reasoning.

The last world, AdaCmp, was a poor pick: the Jungle and the Crimson were both near spawn, there were holes everywhere, and the Shimmer sat under the ocean. This pick measures those things for each candidate instead of judging by eye.

## How the worlds were made
- tML 2026.10.2.3. Enabled mods: SerousCommonLib, MagicStorage, CalamityModMusic and CalamityMod (Calamity 2.2.2 from the pinned public source, built by `setup_toolchain.sh`). These are the run's mods without Levy. Levy has no worldgen pass (no `ModifyWorldGenTasks` or `GenPass` in its source), so leaving it out should not change the world. That is INFERRED, not tested.
- Each world: `tmlboot.sh ... -w <save>/Worlds/<seed>.wld -- -autocreate 2 -worldname <seed> -seed <seed> -difficulty 0 -pass "" -secure 0`, which gives a medium (6400x1800) Classic world. Without `-w`, tML ignores `-autocreate` and waits at the world menu.
- Seeds levy-squad-01 to 09. Seed 07 crashed inside world generation (`IndexOutOfRangeException` in a worldgen pass, `A problem was encountered during world generation`), so 09 was made instead.
- Measured with `python3 -I worldpick.py <worlds> --out DIR`. The script reads the vanilla tile data of the .wld. Modded blocks live in the .twld, so they read as empty: the Calamity Abyss shows as a water column at the Dungeon's edge of the map. Modded tiles near spawn are only ores, so the spawn measurements are unaffected (INFERRED).

## What was measured
- **Spawn:** the tile under the spawn point, the spread of ground height within ±10 columns, and lava or water within 40 tiles.
- **Holes:** a column whose ground lies more than 10 tiles below both rims (the highest ground within 15 columns on each side), within 150 tiles of spawn.
- **Caves:** air connected to the sky that reaches more than 25 tiles below the local ground, within 200 tiles. This is a cave you can walk into from the surface.
- **Trees:** trunk bases within 60 tiles.
- **Chests:** within 200 tiles across; "near surface" means between the ground and the rock layer. Sky-island chests (y < 200) are counted apart.
- **Jungle and evil:** mud, jungle grass and the world's evil blocks, counted from y 200 to 150 rows under the surface layer, in 100-column bins. The nearest bin with more than 1,500 jungle tiles or more than 300 evil tiles gives the distance, accurate to ±100 tiles. A first version (the evil and jungle blocks in the 60 rows under each column's ground) missed 03's eastern Crimson. That miss was caught on the map render, and the bin counts replaced it.
- **Shimmer:** the centre of the shimmer liquid. **Dungeon:** from the world header. **Oceans:** surface water at each edge.

## Measurements (OBSERVED)
| seed | evil | spawn (x,y) | ground under spawn | ground spread ±10 | holes >10 in 150 | caves in 200 (dx, depth) | trees in 60 | near-surface chests in 200 (sky) / all depths | nearest evil (dx) | nearest jungle (dx) | shimmer (dx, rows under surface layer) | dungeon dx |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 01 | Crimson | 3195,411 | grass | 9 | none | none | 43 | 3 (0) / 20 | +1405 E | -1495 W | -2607, 185 | +2545 E |
| 02 | Crimson | 3204,313 | grass | 0 | none | +193, 496 | 56 | 3 (0) / 18 | -1904 W | -804 W | -2590, 757 | +1768 E |
| 03 | Crimson | 3197,316 | grass | 1 | none | -104, 405; +135, 147 | 36 | 8 (3) / 28 | **+803 E** and -1497 W | +1503 E | +2532, 289 | -2505 W |
| 04 | Corruption | 3199,409 | grass | 16 | none | -122, 240 | 35 | 4 (4) / 20 | **-246 W** | +1005 E | +2990, 445 | -2541 W |
| 05 | Crimson | 3202,396 | grass | 2 | none | **-14, 248** (cave mouth at spawn) | 39 | 5 (2) / 20 | +1098 E | -802 W | -2536, 604 | +1981 E |
| 06 | Crimson | 3202,349 | grass | 1 | none | none | 46 | 2 (3) / 16 | -702 W | +798 E | +2524, 567 | -2147 W |
| 08 | Corruption | 3199,316 | grass | 6 | none | -152, 128 | 53 | 6 (4) / 31 | +1701 E | -699 W | -2559, 422 | +2500 E |
| 09 | Corruption | 3204,421 | grass | **316** (chasm at spawn) | none | **0, 369** | 48 | 4 (4) / 18 | **-253 W** | +1461 E | +2898, 723 | -2463 W |

No candidate has lava or water within 40 tiles of spawn. Oceans are at both edges in every world: the outer 260-400 columns, with their inner edges about 2,800-2,950 tiles from spawn. In every world the Shimmer is in the outer quarter on the side away from the Dungeon, inland of the ocean and not under it. The Calamity Abyss (the water column on the map) is on the Dungeon side.

sha256 (.wld): 01 `183fef9c…331d20`, 02 `324f41ed…24c97b8`, 03 `713e6d6b…a88`, 04 `ecfd1bf1…2ec1`, 05 `c7150cf1…aba`, 06 `2171e74d…1ffd`, 08 `2a4ccfa3…1141`, 09 `a40d7987…abda2`. The full hashes are in `2026-12-20-world-pick/all.json`. The .twld of 01 is `8c7766ad983ad5e92452faa836f488649cb954a9f17c08168867418f40c56868`, and of 08 `3a22fa19771503fde37c71d09e3c6054a6ff831ca131fc7658c839c4c78c6d2e`.

Renders are in `2026-12-20-world-pick/`. `<seed>_map.png` is the whole world at 1 px = 4 tiles, with the red ring on spawn and the white square on the Dungeon. `<seed>_spawn.png` is spawn ±200 tiles at 2 px per tile, with spawn marked red and chests boxed yellow. The colours are the script's own approximation, not the game's map colours.

## Ranking
1. **levy-squad-01 (recommended).** It is the best on what went wrong with AdaCmp. The Crimson is 1,400 tiles east and the Jungle 1,500 west, on opposite sides. Spawn is on flat grass, with no pits within 150 tiles and 43 trees within 60. The Shimmer sits well inland of the west ocean. Its cost is a quiet start: no cave mouth within 200 tiles and only 3 near-surface chests, so the squad has to dig or walk to find loot. On the render, a Desert starts about 200-600 tiles west and the Snow biome about 600 tiles east (INFERRED from the colours, not measured). Both are easy early biomes.
2. **levy-squad-08 (runner-up).** It is richer near spawn: 53 trees, 6 near-surface chests, 4 sky-island chests overhead, 31 chests within 200 at any depth, and a small cave mouth 152 tiles west. The Corruption is far (1,700 east). But the Jungle starts about 700 tiles west with the Desert right beside it, which is closer than Eve asked for.
3. **levy-squad-03.** It has the best exploration (two cave mouths within 135 tiles, 8 near-surface chests), but a second Crimson patch lies only about 800 tiles east.
4. **levy-squad-06.** The Crimson is 700 west and the Jungle 800 east; there are no caves near spawn.
5. **levy-squad-05.** A cave mouth opens 14 tiles from spawn (248 deep), and the Jungle is 800 west.
6. **levy-squad-02.** The Jungle is 800 west, on the same side as the Crimson (1,900 west), and the cave 193 east drops 496 tiles.
7. **levy-squad-04.** The Corruption is 250 tiles from spawn.
8. **levy-squad-09.** A chasm opens at spawn, and the Corruption is 250 tiles away.

## Regenerating 01 with Levy enabled (asked by the orchestrator)
The orchestrator asked for 01 to be regenerated with Levy enabled and its sha256 compared to the measured one. A raw .wld hash also covers the header's creation time and world GUID, so a control was made as well: the same seed regenerated again without Levy. Both ran at 20:13 UTC in the gen slots, niced, beside the running squad run.

OBSERVED:
- **Original** (no Levy, 19:25): `183fef9c…331d20`.
- **Control** (no Levy, 20:13): `77005b6c…986507`.
- **With Levy** (Levy 3.1.27 b061bb5 enabled after CalamityMod, ThoriumMod present but not enabled): `816fb0be…128805`.
- The raw hashes all differ, and so do the file sizes (6,832,328 / 6,828,604 / 6,831,687 bytes).
- The parsed worlds agree on spawn (3195, 411), the Dungeon (5740, 363), Crimson, and all 386 chests.
- Against the original, the control differs in 14 tiles, 2,821 liquid cells and 85 walls. The Levy build differs in 35 tiles, 2,942 liquid cells and 195 walls. Control and Levy differ from each other in 21 tiles.
- Every difference is at x 6071-6283, y 524-655 (spawn is x 3195): the Calamity Abyss and Sulphurous Sea at the east edge. Nothing differs within 200 tiles of spawn.

INFERRED: generation of this seed is not exactly repeatable even with the same mods, and the variation sits in Calamity's east-edge generation (liquid settling around modded blocks). Levy's result is inside that same noise, so there is no sign of a Levy worldgen effect, which agrees with the code reading. The run uses the original Levy-less generation (`183fef9c…`). It differs from a Levy-enabled generation only at the far east edge, about 3,000 tiles from spawn.
