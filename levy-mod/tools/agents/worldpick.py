#!/usr/bin/env python3
"""Measure a Terraria .wld for an agent run: is the spawn a good place to start?

  python3 -I worldpick.py WORLD.wld [WORLD2.wld ...] --out DIR [--json OUT.json]

Reads the vanilla tile data of the .wld (format 1.4.4, version 279). tModLoader keeps modded tiles in the .twld, so a modded
block (Calamity's Sulphurous Sea sand, modded ores) is read as empty here; the liquids are vanilla and are read.
Writes DIR/<name>_map.png (whole world, 1 px = 4 tiles) and DIR/<name>_spawn.png (spawn +-200 tiles across, 1 px = 1 tile, x2),
and prints one JSON object per world with the measurements. Standard library + numpy + Pillow.
"""
import argparse, hashlib, json, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw

# ---------------------------------------------------------------- reader
class R:
    def __init__(s, b, p=0): s.b, s.p = b, p
    def u8(s): v = s.b[s.p]; s.p += 1; return v
    def i16(s): v = struct.unpack_from('<h', s.b, s.p)[0]; s.p += 2; return v
    def i32(s): v = struct.unpack_from('<i', s.b, s.p)[0]; s.p += 4; return v
    def u32(s): v = struct.unpack_from('<I', s.b, s.p)[0]; s.p += 4; return v
    def u64(s): v = struct.unpack_from('<Q', s.b, s.p)[0]; s.p += 8; return v
    def f64(s): v = struct.unpack_from('<d', s.b, s.p)[0]; s.p += 8; return v
    def bool(s): return s.u8() != 0
    def s7(s):
        n = sh = 0
        while True:
            c = s.u8(); n |= (c & 0x7F) << sh; sh += 7
            if not c & 0x80: break
        v = s.b[s.p:s.p + n].decode('utf-8', 'replace'); s.p += n; return v

def read_world(path):
    b = open(path, 'rb').read(); r = R(b)
    ver = r.i32(); magic = b[4:11]; r.p = 11; ftype = r.u8(); rev = r.u32(); fav = r.u64()
    npos = r.i16(); pos = [r.i32() for _ in range(npos)]
    nimp = r.i16(); imp = []; byte = 0; bit = 128
    for _ in range(nimp):
        if bit == 128: byte = r.u8(); bit = 1
        else: bit <<= 1
        imp.append(bool(byte & bit))
    h = {}
    r.p = pos[0]
    h['name'] = r.s7(); h['seed'] = r.s7(); h['genver'] = r.u64(); r.p += 16; h['id'] = r.i32()
    r.p += 16; h['maxY'] = r.i32(); h['maxX'] = r.i32()
    h['gamemode'] = r.i32()
    flags = ['drunk', 'getgood', 'tenth', 'dontstarve', 'notthebees', 'remix', 'notraps', 'zenith']
    for f in flags: h[f] = r.bool()
    r.u64(); r.u8()  # creation time, moon type
    r.p += 4 * (3 + 4 + 3 + 4 + 3)
    h['spawnX'] = r.i32(); h['spawnY'] = r.i32(); h['surface'] = r.f64(); h['rock'] = r.f64()
    r.f64(); r.bool(); r.i32(); r.bool(); r.bool()
    h['dungeonX'] = r.i32(); h['dungeonY'] = r.i32(); h['crimson'] = r.bool()
    X, Y = h['maxX'], h['maxY']
    tile = np.full((Y, X), -1, np.int16)      # -1 = no tile
    wall = np.zeros((Y, X), np.int16)
    liq = np.zeros((Y, X), np.uint8)          # 0 none, 1 water, 2 lava, 3 honey, 4 shimmer
    r.p = pos[1]; bb = b
    for x in range(X):
        y = 0
        while y < Y:
            p = r.p; h1 = bb[p]; p += 1; h2 = h3 = 0
            if h1 & 1:
                h2 = bb[p]; p += 1
                if h2 & 1:
                    h3 = bb[p]; p += 1
                    if h3 & 1: p += 1
            t = -1; w = 0; lq = 0
            if h1 & 2:
                t = bb[p]; p += 1
                if h1 & 32: t |= bb[p] << 8; p += 1
                if t < len(imp) and imp[t]: p += 4
                if h3 & 8: p += 1
            if h1 & 4:
                w = bb[p]; p += 1
                if h3 & 16: p += 1
            lk = (h1 & 24) >> 3
            if lk:
                p += 1
                lq = 4 if h3 & 128 else lk
            if h3 & 64: w |= bb[p] << 8; p += 1
            k = (h1 & 192) >> 6
            if k == 0: n = 0
            elif k == 1: n = bb[p]; p += 1
            else: n = struct.unpack_from('<h', bb, p)[0]; p += 2
            r.p = p
            e = min(Y, y + n + 1)
            tile[y:e, x] = t; wall[y:e, x] = w; liq[y:e, x] = lq
            y = e
    r.p = pos[2]; nch = r.i16(); slots = r.i16(); chests = []
    for _ in range(nch):
        cx = r.i32(); cy = r.i32(); r.s7()
        for _s in range(slots):
            st = r.i16()
            if st > 0: r.i32(); r.u8()
        chests.append((cx, cy))
    h['version'] = ver; h['imp'] = imp
    return h, tile, wall, liq, chests

# ---------------------------------------------------------------- tile groups (vanilla ids)
NONSOLID = {3, 4, 5, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 24, 26, 27, 28, 31, 32, 33, 42, 49, 50, 51, 52, 61, 62, 69, 71, 72, 73, 74,
            77, 78, 79, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 110,
            113, 114, 115, 124, 125, 126, 128, 129, 132, 133, 134, 135, 136, 137, 141, 165, 172, 173, 184, 185, 186, 187, 201, 205, 207,
            209, 210, 213, 214, 215, 216, 217, 218, 219, 220, 227, 228, 231, 233, 236, 237, 238, 239, 240, 241, 242, 243, 244, 245, 246,
            247, 323, 324, 352, 353, 365, 366, 382, 444, 461, 485, 486, 487, 488, 489, 490, 491, 493, 494, 495, 496, 497, 499, 506, 509,
            510, 511, 518, 519, 520, 521, 522, 523, 524, 525, 526, 527, 528, 529, 530, 531, 549, 571, 572, 573, 582, 590, 591, 595, 615,
            617, 619, 620, 621, 622, 623, 624, 629, 630, 631, 632, 634, 636, 637, 638, 639, 640, 641, 642, 643, 644, 645, 646, 647, 648,
            649, 650, 651, 652, 653, 654, 655, 656, 657, 658, 659, 660, 661, 662, 663, 664, 665}
JUNGLE = {59, 60}                 # mud, jungle grass
CORRUPT = {23, 25, 112, 163, 398, 400}
CRIMSON = {199, 203, 234, 200, 399, 401}
TREE = 5
DUNGEON = {41, 43, 44}
CHESTT = {21, 467}
LIHZ = 226

def solid_mask(tile, imp):
    s = tile >= 0
    impa = np.zeros(max(len(imp), 1024), bool); impa[:len(imp)] = imp
    t = np.where(tile >= 0, tile, 0)
    s &= ~impa[t]
    ns = np.zeros(1024, bool); ns[list(NONSOLID)] = True
    s &= ~ns[t]
    return s

def measure(path):
    h, tile, wall, liq, chests = read_world(path)
    X, Y = h['maxX'], h['maxY']
    sol = solid_mask(tile, h['imp'])
    sx, sy = h['spawnX'], h['spawnY']; surf = int(h['surface']); rock = int(h['rock'])
    # surface: first solid or liquid tile from the top in each column
    blocked = sol | (liq > 0)
    top = np.where(blocked.any(0), blocked.argmax(0), Y)
    m = {'world': os.path.basename(path), 'seed': h['seed'], 'name': h['name'], 'size': [X, Y], 'evil': 'crimson' if h['crimson'] else 'corruption',
         'spawn': [sx, sy], 'surface_y': surf, 'rock_y': rock, 'sha256': hashlib.sha256(open(path, 'rb').read()).hexdigest()}
    # --- spawn ground
    below = [(y, int(tile[y, sx]), bool(sol[y, sx])) for y in range(sy, min(Y, sy + 3))]
    gy = next((y for y in range(sy - 3, sy + 6) if sol[y, sx]), None)
    m['spawn_ground'] = None if gy is None else {'y': gy, 'tile': int(tile[gy, sx])}
    win = top[max(0, sx - 10):sx + 11]
    m['spawn_flat'] = {'surface_range_pm10': int(win.max() - win.min()), 'surface_std_pm10': round(float(win.std()), 2)}
    box = liq[max(0, sy - 30):sy + 30, max(0, sx - 40):sx + 41]
    m['lava_within_40'] = int((box == 2).sum()); m['water_within_40'] = int((box == 1).sum())
    # --- open air reachable from the sky, flood fill (4-neighbour) down to the rock layer
    lim = min(Y, rock + 40)
    air = ~sol[:lim]; reach = np.zeros_like(air)
    reach[0] = air[0]
    from collections import deque
    q = deque((0, x) for x in range(X) if air[0, x])
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < lim and 0 <= nx < X and air[ny, nx] and not reach[ny, nx]:
                reach[ny, nx] = True; q.append((ny, nx))
    deep = np.where(reach.any(0), lim - 1 - np.argmax(reach[::-1], 0), 0)   # deepest sky-connected air per column
    # local ground level: median of the solid surface within +-12 columns (a narrow hole does not move it)
    # ground: first solid tile at or below row sy-130 (floating islands sit higher and are skipped)
    y0 = max(0, sy - 130); sub = sol[y0:]
    solidtop = np.where(sub.any(0), sub.argmax(0) + y0, Y)
    ground = np.array([int(np.median(solidtop[max(0, x - 12):x + 13])) for x in range(X)])
    cavedepth = deep - ground
    # pit depth: how far the ground of a column lies below the LOWER of its two rims (highest ground within 15 columns on each side)
    pit = np.zeros(X, int)
    for x in range(X):
        l = solidtop[max(0, x - 15):x]; r = solidtop[x + 1:x + 16]
        if len(l) and len(r): pit[x] = solidtop[x] - max(int(l.min()), int(r.min()))
    holedepth = pit
    def runs(x0, x1, thr, arr=None):
        arr = holedepth if arr is None else arr
        out = []; cur = None
        for x in range(max(0, x0), min(X, x1 + 1)):
            if arr[x] > thr:
                if cur is None: cur = [x, x, int(arr[x])]
                else: cur[1] = x; cur[2] = max(cur[2], int(arr[x]))
            elif cur is not None: out.append(cur); cur = None
        if cur is not None: out.append(cur)
        return out
    holes = runs(sx - 150, sx + 150, 10)
    m['holes_gt10_within150'] = [{'x': [a, b], 'dx_from_spawn': (a + b) // 2 - sx, 'depth': d} for a, b, d in holes]
    caves = runs(sx - 200, sx + 200, 25, cavedepth)
    m['sky_connected_caves_gt25_below_ground_within200'] = [{'x': [a, b], 'dx_from_spawn': (a + b) // 2 - sx, 'depth': d} for a, b, d in caves]
    # chasm right beside spawn
    m['hole_within_20'] = any(abs((a + b) // 2 - sx) <= 20 + (b - a) // 2 for a, b, d in holes)
    # --- trees within 60 (trunk bottoms: a tree tile on a solid non-tree tile)
    trees = 0
    for x in range(max(0, sx - 60), min(X, sx + 61)):
        col = tile[:lim, x]
        idx = np.where((col[:-1] == TREE) & (col[1:] != TREE) & sol[1:lim, x])[0]
        trees += len(idx)
    m['trees_within_60'] = trees
    # --- chests (all; near-surface within 200)
    cs = [(cx, cy) for cx, cy in chests]
    m['chests_total'] = len(cs)
    m['chests_within200_above_rock'] = sorted([[cx - sx, cy] for cx, cy in cs if abs(cx - sx) <= 200 and cy <= rock], key=lambda c: abs(c[0]))
    m['chests_within200_any_depth'] = sum(1 for cx, cy in cs if abs(cx - sx) <= 200)
    # --- biomes: a column is jungle / evil when >= 25 such tiles sit in the 60 rows under its ground
    def band_count(group):
        g = np.zeros(1024, bool); g[list(group)] = True
        t = np.where(tile >= 0, tile, 0); hit = g[t] & (tile >= 0)
        cnt = np.zeros(X, int)
        for x in range(X):
            y0 = min(Y - 1, solidtop[x]); cnt[x] = hit[y0:y0 + 60, x].sum()
        return cnt
    def nearest(cnt, thr=25):
        # contiguous runs (gaps under 20 columns bridged) at least 60 columns wide: a biome, not a stray patch
        xs = np.where(cnt >= thr)[0]; rr = []
        for x in xs:
            if rr and x - rr[-1][1] < 20: rr[-1][1] = x
            else: rr.append([x, x])
        rr = [r for r in rr if r[1] - r[0] >= 60]
        if not rr: return None
        best = min(rr, key=lambda r: 0 if r[0] <= sx <= r[1] else min(abs(r[0] - sx), abs(r[1] - sx)))
        edge = 0 if best[0] <= sx <= best[1] else (best[0] - sx if best[0] > sx else best[1] - sx)
        return {'dx_near_edge': int(edge), 'span': [int(best[0]), int(best[1])], 'all_spans': [[int(a), int(b)] for a, b in rr]}
    jc = band_count(JUNGLE); ec = band_count(CRIMSON if h['crimson'] else CORRUPT)
    m['jungle_nearest'] = nearest(jc); m['evil_nearest'] = nearest(ec)
    # --- shimmer, dungeon, oceans
    ys, xs = np.where(liq == 4)
    m['shimmer'] = None if len(xs) == 0 else {'center': [int(xs.mean()), int(ys.mean())], 'dx': int(xs.mean()) - sx, 'tiles': int(len(xs)),
                                               'rows_below_surface_layer': int(ys.mean()) - surf}
    m['dungeon'] = {'xy': [h['dungeonX'], h['dungeonY']], 'dx': h['dungeonX'] - sx, 'side': 'west' if h['dungeonX'] < sx else 'east'}
    oc = {}
    for side, rng in (('west', range(0, 400)), ('east', range(X - 400, X))):
        w = [x for x in rng if (liq[y0:surf, x] == 1).sum() > 15]
        oc[side] = None if not w else {'x': [min(w), max(w)], 'dx_inner_edge': (max(w) if side == 'west' else min(w)) - sx}
    m['oceans'] = oc
    m['_arrays'] = (tile, wall, liq, sol, chests, h)
    return m

# ---------------------------------------------------------------- render
def palette():
    p = np.zeros((1024, 3), np.uint8); p[:] = (150, 120, 90)        # default: dirt-ish
    def s(ids, c):
        for i in ids: p[i] = c
    s([0], (151, 107, 75)); s([1], (128, 128, 128)); s([2], (28, 216, 94)); s([53, 396, 397], (211, 198, 111)); s([59], (92, 68, 73)); s([60], (143, 215, 29))
    s([23], (170, 118, 255)); s([25, 112, 163, 398, 400], (98, 95, 167)); s([199], (190, 60, 60)); s([203, 234, 200, 399, 401], (150, 50, 50))
    s([5], (151, 107, 75)); s([41], (70, 90, 160)); s([43], (60, 140, 90)); s([44], (150, 70, 130)); s([147, 161, 162, 164], (220, 230, 250))
    s([226], (149, 80, 14)); s([40], (190, 90, 60)); s([57], (60, 50, 60)); s([58], (180, 60, 30)); s([7, 166], (150, 67, 22)); s([6, 167], (140, 101, 80))
    s([9, 168], (185, 164, 23)); s([8, 169], (185, 164, 23)); s([22, 204], (98, 80, 150)); s([21, 467], (255, 200, 0)); s([70], (93, 127, 255)); s([191, 192], (140, 100, 60))
    s([367, 368], (180, 170, 200)); s([179, 180, 181, 182, 183, 381, 534, 536, 539], (120, 200, 160))
    return p

def render(m, outdir):
    tile, wall, liq, sol, chests, h = m['_arrays']; Y, X = tile.shape; surf = int(h['surface']); rock = int(h['rock'])
    pal = palette()
    img = np.zeros((Y, X, 3), np.uint8)
    yy = np.arange(Y)[:, None]
    sky = np.where(yy < surf, 1, 0)
    img[:] = np.where(sky[..., None] == 1, np.array((132, 170, 248), np.uint8), np.array((60, 45, 38), np.uint8))
    img[(yy >= rock) & np.ones((1, X), bool)] = (45, 38, 40)
    img[wall > 0] = (85, 70, 60)
    t = np.where(tile >= 0, tile, 0); has = tile >= 0
    img[has] = pal[t][has]
    img[liq == 1] = (40, 80, 230); img[liq == 2] = (250, 70, 10); img[liq == 3] = (230, 180, 30); img[liq == 4] = (230, 140, 255)
    name = m['seed']
    big = Image.fromarray(img)
    full = big.resize((X // 4, Y // 4), Image.BOX)
    d = ImageDraw.Draw(full); sx, sy = h['spawnX'] // 4, h['spawnY'] // 4
    d.ellipse([sx - 4, sy - 4, sx + 4, sy + 4], outline=(255, 0, 0), width=2)
    dx, dy = h['dungeonX'] // 4, h['dungeonY'] // 4; d.rectangle([dx - 4, dy - 4, dx + 4, dy + 4], outline=(255, 255, 255), width=2)
    full.save(os.path.join(outdir, f'{name}_map.png'), optimize=True)
    x0 = max(0, h['spawnX'] - 200); x1 = min(X, h['spawnX'] + 200); y0 = max(0, h['spawnY'] - 80); y1 = min(Y, h['spawnY'] + 120)
    crop = big.crop((x0, y0, x1, y1)).resize(((x1 - x0) * 2, (y1 - y0) * 2), Image.NEAREST)
    d = ImageDraw.Draw(crop); cx, cy = (h['spawnX'] - x0) * 2, (h['spawnY'] - y0) * 2
    d.line([cx, cy - 30, cx, cy - 6], fill=(255, 0, 0), width=2)
    for cxx, cyy in chests:
        if x0 <= cxx < x1 and y0 <= cyy < y1:
            d.rectangle([(cxx - x0) * 2 - 3, (cyy - y0) * 2 - 3, (cxx - x0) * 2 + 5, (cyy - y0) * 2 + 5], outline=(255, 255, 0), width=1)
    for i in range(-200, 201, 50):
        xx = (h['spawnX'] + i - x0) * 2
        if 0 <= xx < crop.width: d.line([xx, 0, xx, 8], fill=(255, 255, 255)); d.text((xx + 2, 0), str(i), fill=(255, 255, 255))
    crop.save(os.path.join(outdir, f'{name}_spawn.png'), optimize=True)

if __name__ == '__main__':
    ap = argparse.ArgumentParser(); ap.add_argument('worlds', nargs='+'); ap.add_argument('--out', required=True); ap.add_argument('--json')
    a = ap.parse_args(); os.makedirs(a.out, exist_ok=True); allm = []
    for w in a.worlds:
        m = measure(w); render(m, a.out); m.pop('_arrays'); allm.append(m); print(json.dumps(m), flush=True)
    if a.json: json.dump(allm, open(a.json, 'w'), indent=1)
