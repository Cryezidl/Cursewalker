"""Brush-ink props for level 1 (road to the village, Ash Village, well square, orchard,
belfry arena, end of the road).

Every prop is painted on its own canvas with the ground line near the bottom; the Unity
pivot is (0.5, ground / height). Sizes are listed in SPECS (pixels, PPU).
Usage: paint_village.py <out dir> [name ...]
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

from ink_paint import INK, Canvas, hexc

OUT = sys.argv[1]
ONLY = set(sys.argv[2:])
os.makedirs(OUT, exist_ok=True)

WOOD, WOOD_DK, CHAR = "#3d3337", "#2f272a", "#211a1e"
PLASTER, PLASTER_SH = "#8a7d81", "#5f5357"
STONE, STONE_SH = "#5c5257", "#2e272b"
FLESH, FLESH_LT, FLESH_DK = "#7a2a31", "#a3474d", "#3d0f15"
SPECS = {}


def flat(c, col):
    return np.broadcast_to(hexc(col), c.rgb.shape)


def rect(x0, y0, x1, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def char_over(c, m, key, amount=0.55, thresh=0.35, sigma=16):
    """Soot: darken big blotches of an already painted mask, heavier toward the top."""
    n = c.noise(sigma, key) + c.noise(4, key + 1) * 0.35
    ys = c.yy / c.S
    top = 1.0 - np.clip((ys - ys[m].min()) / max(1.0, float(np.ptp(ys[m]))), 0, 1) if m.any() else 0
    k = np.clip((n + top * 0.8 - thresh - 0.5) * 0.9, 0, 1) * amount
    k = k * (0.75 + 0.25 * np.clip(c.noise(1.2, key + 2), -1, 1))
    k = np.where(m, k, 0)[..., None]
    c.rgb[:] = c.rgb * (1 - k) + INK * k


def stones_wall(c, x0, y0, x1, y1, key, size=46):
    """Rubble masonry: rows of irregular stones in ink."""
    r = np.random.default_rng(key)
    y = y1
    row = 0
    while y > y0:
        h = size * r.uniform(0.7, 1.0)
        x = x0 - r.uniform(0, size * 0.6)
        while x < x1:
            w = size * r.uniform(1.0, 1.8)
            a, b = max(x, x0), min(x + w, x1)
            if b - a > 8:
                pts = c.jag(rect(a + 2, y - h + 2, b - 2, y - 2), 2.2, 9, 0.05)
                col = hexc(STONE) * r.uniform(0.82, 1.12)
                c.put(c.mask(pts), np.broadcast_to(col, c.rgb.shape) * (1 + 0.05 * c.noise(3, key)[..., None]), 3.2)
            x += w
        y -= h
        row += 1


def flesh(c, cx, cy, rx, ry, key, veins=6, pustules=5):
    """A bulging growth of raw flesh with veins and blisters."""
    r = np.random.default_rng(key)
    pts = []
    k = 26
    for i in range(k):
        t = 2 * math.pi * i / k
        f = 1 + 0.18 * math.sin(t * 3 + key) + 0.1 * math.sin(t * 7 + key * 2) + r.normal() * 0.04
        pts.append((cx + math.cos(t) * rx * f, cy + math.sin(t) * ry * f))
    m = c.mask(c.jag(pts, 1.6, 8, 0.03))
    yy, xx = c.yy / c.S - c.oy, c.xx / c.S
    d = np.clip(1 - np.hypot((xx - cx + rx * 0.25) / rx, (yy - cy + ry * 0.3) / ry), 0, 1)
    tex = hexc(FLESH)[None, None] * (1 - d[..., None]) * 0.85 + hexc(FLESH_LT)[None, None] * d[..., None]
    tex = tex + hexc(FLESH_DK)[None, None] * 0.15
    tex *= (1 + 0.08 * c.noise(3, key + 3))[..., None]
    c.put(m, tex, 4.0)
    for i in range(veins):
        a = r.uniform(0, 2 * math.pi)
        L = r.uniform(0.6, 1.5)
        x1, y1 = cx + math.cos(a) * rx * 0.3, cy + math.sin(a) * ry * 0.3
        x2, y2 = cx + math.cos(a) * rx * L, cy + math.sin(a) * ry * L
        c.beam((x1, y1), (x2, y2), r.uniform(3, 6), base=FLESH_DK, ink_w=1.2, jag=2.5, dark=0.2)
    for i in range(pustules):
        a = r.uniform(0, 2 * math.pi)
        rr = r.uniform(0.2, 0.75)
        px, py = cx + math.cos(a) * rx * rr, cy + math.sin(a) * ry * rr
        s = r.uniform(6, 13)
        circ = [(px + s * math.cos(t), py + s * 0.85 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
        c.put(c.mask(c.jag(circ, 0.8, 5)), flat(c, "#c0767a"), 2.0)


def window(c, x0, y0, x1, y1, key, broken=True):
    """Dark window hole with a cross bar, maybe smashed."""
    pts = c.jag(rect(x0, y0, x1, y1), 2.5, 9, 0.15 if broken else 0.0)
    c.put(c.mask(pts), flat(c, "#1b1418"), 4.0)
    mx = (x0 + x1) / 2
    c.beam((mx, y0 + 4), (mx + (8 if broken else 0), y1 - (20 if broken else 4)), 7, base=WOOD, ink_w=2.2, jag=1.2, key=key)
    c.beam((x0 + 4, (y0 + y1) / 2), (x1 - 4, (y0 + y1) / 2 + 3), 7, base=WOOD, ink_w=2.2, jag=1.2, key=key + 1)


def plank_door(c, x0, y0, x1, y1, key, ajar=0.0):
    c.put(c.mask(c.jag(rect(x0, y0, x1, y1), 2, 9)), flat(c, "#140f12"), 3.5)
    if ajar >= 0:
        sk = (x1 - x0) * ajar
        door = [(x0, y0), (x1 - sk, y0 + sk * 0.25), (x1 - sk, y1 - sk * 0.1), (x0, y1)]
        c.put(c.mask(c.jag(door, 2, 9)), c.wood_tex("#4a3f43", math.radians(90), dark=0.75, streak_density=0.9, key=key), 4.0)


def rafters(c, x0, x1, ridge_x, eave_y, ridge_y, n, key, broken=0.4):
    r = np.random.default_rng(key)
    for i in range(n):
        t = i / (n - 1)
        x = x0 + (x1 - x0) * t
        if x < ridge_x:
            yb = eave_y
            top = (ridge_x, ridge_y)
        else:
            yb = eave_y
            top = (ridge_x, ridge_y)
        cut = 1.0 if r.random() > broken else r.uniform(0.35, 0.7)
        tx = x + (top[0] - x) * cut
        ty = yb + (top[1] - yb) * cut
        c.beam((x, yb), (tx, ty), r.uniform(14, 20), base=CHAR, ink_w=3.5, jag=2.0, key=key + i, dark=0.8)


def shingles(c, pts, key, angle):
    tex = c.wood_tex("#6a5d62", math.radians(angle), dark=0.72, streak_density=0.85, key=key)
    c.put(c.mask(c.jag(pts, 3.0, 12, 0.08)), tex, 5.5)


def ground_bits(c, G, xs, h=30):
    for x in xs:
        c.grass(x, G, h, n=7)


def register(name, c, ground):
    SPECS[name] = {"w": c.W, "h": c.H, "ground": ground}


# --------------------------------------------------------------------------- houses
def house_a():
    """Two-storey timber house, right half of the roof burnt down to the rafters, flesh in a window."""
    W, H, G = 1500, 1360, 1330
    c = Canvas(W, H, seed=301)
    c.brush_opts = {"fill_angle": -70.0}
    # chimney behind the roof
    c.put(c.mask(c.jag(rect(1010, 150, 1120, 560), 2.5, 10, 0.05)), c.plaster_tex(STONE, STONE_SH, 11), 5.0)
    stones_wall(c, 1014, 160, 1116, 560, 12, 34)
    c.spikes((1010, 152), (1120, 150), 6, 10, 30, 6, 12, down=(0, -1))
    # walls
    wall = rect(170, 560, 1330, G - 120)
    m = c.mask(c.jag(wall, 2.0, 12, 0.02))
    c.put(m, c.plaster_tex(PLASTER, PLASTER_SH, 13), 5.5)
    char_over(c, m, 14, 0.6, 0.15)
    # timber framing
    for x in (180, 470, 800, 1100, 1320):
        c.beam((x, 560), (x + 4, G - 120), 34, base=WOOD, ink_w=4.5, jag=1.6, key=int(x), dark=0.75)
    c.beam((150, 900), (1350, 892), 36, base=WOOD, ink_w=4.5, jag=1.6, key=21, dark=0.75)
    c.beam((150, 570), (1350, 566), 40, base=WOOD, ink_w=4.5, jag=1.6, key=22, dark=0.75)
    c.beam((480, 900), (790, 600), 22, base=WOOD_DK, ink_w=3.5, jag=1.6, key=23)
    c.beam((1110, 900), (1310, 620), 22, base=WOOD_DK, ink_w=3.5, jag=1.6, key=24)
    # stone footing
    c.put(c.mask(c.jag(rect(140, G - 130, 1360, G), 2.5, 12, 0.03)), c.plaster_tex(STONE, STONE_SH, 25), 5.0)
    stones_wall(c, 146, G - 126, 1354, G - 4, 26, 52)
    # windows, door
    window(c, 250, 650, 400, 820, 31)
    window(c, 880, 640, 1030, 830, 33)
    window(c, 1150, 960, 1290, 1120, 35)
    plank_door(c, 560, 960, 730, G - 130, 37, ajar=0.45)
    window(c, 250, 970, 400, 1120, 39)
    # flesh bursting out of the upper window
    flesh(c, 950, 760, 120, 95, 41, veins=8, pustules=6)
    c.beam((900, 830), (880, 1010), 10, base=FLESH_DK, ink_w=2.0, jag=2.0, dark=0.2)  # drip down the wall
    c.beam((990, 840), (1004, 960), 8, base=FLESH_DK, ink_w=2.0, jag=2.0, dark=0.2)
    # roof: left half shingled, right half burnt to rafters
    ridge_x, ridge_y, eave = 760, 120, 590
    rafters(c, 780, 1420, ridge_x, eave, ridge_y, 8, 50, broken=0.55)
    c.beam((ridge_x, ridge_y + 10), (1430, eave - 6), 22, base=CHAR, ink_w=3.5, jag=2.0, key=58, dark=0.85)
    shingles(c, [(70, eave + 10), (ridge_x, ridge_y), (900, 230), (720, 330), (640, 520), (560, 470), (420, eave + 20)], 60, -34)
    c.spikes((80, eave + 6), (ridge_x - 10, ridge_y + 6), 28, 14, 46, 6, 13)
    c.spikes((560, 470), (900, 230), 14, 20, 60, 6, 14)  # burnt torn edge
    # charred ridge beam and smoke stains
    c.beam((60, eave + 30), (ridge_x + 6, ridge_y - 2), 26, base=CHAR, ink_w=4.0, jag=1.8, key=61, dark=0.85)
    ground_bits(c, G, (120, 470, 820, 1400))
    c.save(os.path.join(OUT, "HouseBurntA.png"), crop=False)
    register("HouseBurntA", c, G)


def house_b():
    """Small hut, roof caved in, door torn off, sacks by the wall."""
    W, H, G = 1150, 980, 950
    c = Canvas(W, H, seed=302)
    c.brush_opts = {"fill_angle": -60.0}
    wall = [(130, 470), (1020, 450), (1030, G - 80), (120, G - 80)]
    m = c.mask(c.jag(wall, 2.5, 12, 0.03))
    c.put(m, c.wood_tex("#4a3f43", math.radians(0), dark=0.7, streak_density=0.9, key=71), 5.5)
    char_over(c, m, 72, 0.6, 0.0)
    for x in (140, 560, 1010):
        c.beam((x, 440), (x + 6, G - 80), 34, base=WOOD_DK, ink_w=4.5, jag=1.6, key=int(x), dark=0.75)
    c.put(c.mask(c.jag(rect(100, G - 90, 1060, G), 2.5, 12)), c.plaster_tex(STONE, STONE_SH, 73), 5.0)
    stones_wall(c, 106, G - 86, 1054, G - 4, 74, 46)
    plank_door(c, 300, 620, 470, G - 90, 75, ajar=-1)
    window(c, 700, 580, 860, 720, 76)
    # caved roof: two halves slumping into the middle
    shingles(c, [(40, 500), (420, 200), (560, 390), (600, 470), (300, 520)], 77, -36)
    shingles(c, [(1110, 480), (760, 230), (640, 400), (600, 470), (900, 500)], 78, 34)
    c.spikes((50, 500), (420, 206), 16, 12, 40, 6, 12)
    c.spikes((760, 236), (1100, 480), 16, 12, 40, 6, 12)
    for p0, p1 in [((430, 200), (640, 540)), ((760, 230), (520, 520)), ((590, 160), (600, 470))]:
        c.beam(p0, p1, 20, base=CHAR, ink_w=3.5, jag=2.0, key=int(p0[0]), dark=0.85)
    # sacks and a pale hand sticking out of one
    for cx, w, h in ((900, 120, 110), (1000, 100, 90)):
        sack = [(cx - w / 2, G - 2), (cx - w / 2 + 10, G - h), (cx, G - h - 18), (cx + w / 2 - 6, G - h + 6), (cx + w / 2, G - 2)]
        c.put(c.mask(c.jag(sack, 2.0, 9)), c.plaster_tex("#7b6c66", "#4f4440", int(cx)), 4.0)
    hand = [(870, G - 100), (842, G - 150), (850, G - 154), (866, G - 120), (860, G - 172), (870, G - 172), (878, G - 124),
            (884, G - 168), (893, G - 166), (890, G - 118), (902, G - 150), (908, G - 146), (896, G - 100)]
    c.put(c.mask(hand), flat(c, "#b9aaa4"), 2.2)
    ground_bits(c, G, (80, 520, 1100))
    c.save(os.path.join(OUT, "HouseBurntB.png"), crop=False)
    register("HouseBurntB", c, G)


def house_ruin():
    """Only a chimney stack and a broken gable wall are left standing."""
    W, H, G = 1100, 1200, 1170
    c = Canvas(W, H, seed=303)
    c.brush_opts = {"fill_angle": -80.0}
    wall = [(120, G - 60), (130, 520), (300, 380), (380, 470), (430, 360), (520, 600), (640, 560), (700, 760), (760, 700), (820, G - 60)]
    m = c.mask(c.jag(wall, 3.0, 12, 0.1))
    c.put(m, c.plaster_tex(PLASTER, PLASTER_SH, 81), 5.5)
    char_over(c, m, 82, 0.65, -0.1)
    window(c, 250, 640, 380, 800, 83)
    c.put(c.mask(c.jag(rect(820, 160, 960, G - 50), 2.5, 10, 0.03)), c.plaster_tex(STONE, STONE_SH, 84), 5.0)
    stones_wall(c, 826, 170, 954, G - 54, 85, 40)
    c.spikes((820, 162), (960, 160), 7, 10, 34, 6, 12, down=(0, -1))
    hearth = rect(840, 860, 940, 1010)
    c.put(c.mask(c.jag(hearth, 2.0, 8)), flat(c, "#140f12"), 4)
    for p0, p1, w in [((160, G - 40), (620, 820), 26), ((420, G - 30), (900, 900), 22), ((60, G - 20), (360, G - 160), 24)]:
        c.beam(p0, p1, w, base=CHAR, ink_w=4.0, jag=2.0, key=int(p0[0]) + 3, dark=0.85)
    c.put(c.mask(c.jag(rect(80, G - 70, 1000, G), 2.5, 12)), c.plaster_tex(STONE, STONE_SH, 86), 4.5)
    stones_wall(c, 86, G - 66, 994, G - 4, 87, 44)
    for x, w, h in ((150, 150, 70), (560, 200, 90), (980, 120, 60)):
        c.rock(x, G, w, h, base=STONE, shade=STONE_SH, key=x)
    ground_bits(c, G, (60, 400, 700, 1060))
    c.save(os.path.join(OUT, "HouseRuin.png"), crop=False)
    register("HouseRuin", c, G)


# --------------------------------------------------------------------------- well square
def village_well():
    """Stone well with a collapsed hood; something fleshy is climbing out of it."""
    W, H, G = 1100, 1150, 1120
    c = Canvas(W, H, seed=304)
    c.brush_opts = {"fill_angle": -50.0}
    # posts and broken hood
    c.beam((250, G - 260), (270, 300), 40, base=WOOD, ink_w=4.5, jag=1.6, key=1, dark=0.75)
    c.beam((850, G - 260), (820, 330), 40, base=WOOD, ink_w=4.5, jag=1.6, key=2, dark=0.75)
    c.beam((200, 340), (900, 360), 30, base=WOOD_DK, ink_w=4.5, jag=1.6, key=3, dark=0.75)
    shingles(c, [(150, 330), (560, 120), (720, 220), (640, 300), (900, 360), (860, 380), (560, 200), (180, 360)], 4, -27)
    c.spikes((160, 330), (560, 124), 18, 12, 40, 6, 12)
    # winch and chain hanging into the shaft
    c.beam((280, 470), (810, 480), 26, base=WOOD, ink_w=4, jag=1.4, key=5)
    for i in range(14):
        y = 490 + i * 30
        link = [(548 + 9 * math.cos(t), y + 15 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
        inner = [(548 + 4 * math.cos(t), y + 9 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
        c.ink(c.mask(link) & ~c.mask(inner))
    # stone ring
    ring = [(150, G), (150, G - 280), (240, G - 330), (550, G - 350), (860, G - 330), (950, G - 280), (950, G)]
    c.put(c.mask(c.jag(ring, 2.5, 12, 0.03)), c.plaster_tex(STONE, STONE_SH, 6), 5.0)
    stones_wall(c, 156, G - 330, 944, G - 4, 7, 62)
    lip = [(130, G - 290), (300, G - 350), (800, G - 352), (970, G - 290), (960, G - 250), (140, G - 250)]
    c.put(c.mask(c.jag(lip, 2.5, 10, 0.04)), c.plaster_tex("#6b6166", STONE_SH, 8), 5.0)
    # flesh pouring over the rim, a hand and tendrils
    flesh(c, 470, G - 330, 160, 70, 9, veins=9, pustules=7)
    flesh(c, 690, G - 320, 110, 60, 10, veins=6, pustules=4)
    for x0, bend, L, w in ((380, -50, 200, 20), (560, 40, 250, 16), (770, 30, 160, 14), (470, -20, 120, 10)):
        n = 12
        left, right = [], []
        for i in range(n + 1):
            t = i / n
            cx = x0 + bend * math.sin(t * 2.4)
            cy = G - 300 + L * t
            hw = w * (1 - t) ** 0.8 + 1.5
            left.append((cx - hw, cy))
            right.append((cx + hw, cy))
        c.put(c.mask(c.jag(left + right[::-1], 1.2, 8)), flat(c, FLESH_DK), 2.0)
    hand = [(600, G - 360), (580, G - 440), (590, G - 446), (606, G - 400), (604, G - 470), (616, G - 472), (622, G - 404),
            (634, G - 466), (646, G - 462), (638, G - 398), (656, G - 430), (664, G - 424), (648, G - 360)]
    c.put(c.mask(hand), c.plaster_tex("#8e7b78", "#5d4c4a", 31), 3.0)
    # blood pooled at the base
    pool = [(120, G - 6), (300, G - 26), (700, G - 20), (1000, G - 4), (1000, G), (120, G)]
    c.put(c.mask(c.jag(pool, 3, 12)), flat(c, "#4e141b"), 1.5)
    ground_bits(c, G, (90, 1010), 36)
    c.save(os.path.join(OUT, "VillageWell.png"), crop=False)
    register("VillageWell", c, G)


# --------------------------------------------------------------------------- road / orchard props
def limb(c, x0, y0, x1, y1, w0, w1, key, base=WOOD_DK, bend=0.0):
    """Tapered, slightly bent limb; w1 near 0 gives a sharp twig tip."""
    L = math.hypot(x1 - x0, y1 - y0) + 1e-6
    nx, ny = -(y1 - y0) / L, (x1 - x0) / L
    left, right = [], []
    for i in range(9):
        t = i / 8
        bx = x0 + (x1 - x0) * t + nx * bend * math.sin(t * math.pi)
        by = y0 + (y1 - y0) * t + ny * bend * math.sin(t * math.pi)
        hw = (w0 + (w1 - w0) * t) / 2
        left.append((bx + nx * hw, by + ny * hw))
        right.append((bx - nx * hw, by - ny * hw))
    pts = c.jag(left + right[::-1], max(0.8, w0 * 0.05), 10, 0.03)
    ink = max(1.6, min(4.5, w0 * 0.16))
    c.put(c.mask(pts), c.wood_tex(base, math.atan2(y1 - y0, x1 - x0), dark=0.8, streak_density=0.8, key=key), ink)


def branch(c, x0, y0, ang, L, w, depth, key, rng):
    x1, y1 = x0 + math.cos(ang) * L, y0 + math.sin(ang) * L
    last = depth == 0 or w < 9
    w1 = w * (0.12 if last else 0.66)
    limb(c, x0, y0, x1, y1, w * 1.05, w1, key, bend=rng.normal() * L * 0.06)
    if last:
        return
    for k in range(rng.integers(2, 4)):
        branch(c, x1, y1, ang + rng.normal() * 0.6, L * rng.uniform(0.55, 0.75), w * 0.64, depth - 1, key * 3 + k, rng)


def dead_tree():
    W, H, G = 1600, 1500, 1470
    TOP = 350
    c = Canvas(W, H + TOP, seed=305)
    c.oy = TOP
    c_off = 250
    c.brush_opts = {"fill_angle": -85.0}
    rng = np.random.default_rng(5)
    trunk = [(x + c_off, y) for x, y in [(440, G), (480, G - 300), (470, 700), (520, 520), (580, 520), (600, 800), (640, G - 280), (720, G)]]
    c.put(c.mask(c.jag(trunk, 3.0, 12, 0.05)), c.wood_tex(WOOD_DK, math.radians(90), dark=0.8, streak_density=0.9, key=1), 5.5)
    for x0, y0, ang, L, w in ((520, 560, -2.1, 260, 46), (570, 540, -1.2, 280, 44), (600, 760, -0.4, 240, 36), (470, 820, -2.7, 210, 34)):
        branch(c, x0 + c_off, y0, ang, L, w, 3, int(x0 + y0), rng)
    for x, a in ((360, -0.5), (780, -2.6)):
        c.beam((560 + c_off, G - 20), (x + c_off, G - 4), 30, base=WOOD_DK, ink_w=4, jag=2, key=int(x))
    # a hanging cage with something inside
    o = c_off + 60
    c.beam((272 + o, 760), (276 + o, 870), 4, base="#18121a", ink_w=1.6, jag=0.8)
    cage = [(220 + o, 870), (330 + o, 870), (340 + o, 1050), (210 + o, 1050)]
    c.put(c.mask(c.jag(cage, 1.5, 9)), flat(c, "#1a1316"), 2.5)
    flesh(c, 275 + o, 970, 46, 66, 7, veins=3, pustules=2)
    for x in (230, 255, 280, 305, 330):
        c.beam((x + o, 874), (x + 2 + o, 1046), 5, base=WOOD, ink_w=1.6, jag=0.6)
    c.beam((210 + o, 870), (340 + o, 870), 10, base=WOOD, ink_w=2, jag=0.8)
    c.beam((210 + o, 1048), (340 + o, 1048), 10, base=WOOD, ink_w=2, jag=0.8)
    ground_bits(c, G, (580, 960, 1100), 40)
    c.save(os.path.join(OUT, "DeadTree.png"), crop=False)
    register("DeadTree", c, G + TOP)


def orchard_tree(seed, name):
    W, H, G = 1200, 900, 880
    TOP = 250
    c = Canvas(W, H + TOP, seed=seed)
    c.oy = TOP
    o = 200
    c.brush_opts = {"fill_angle": -80.0}
    rng = np.random.default_rng(seed)
    trunk = [(x + o, y) for x, y in [(330, G), (370, G - 200), (350, 520), (410, 420), (450, 440), (440, 600), (460, G - 200), (500, G)]]
    c.put(c.mask(c.jag(trunk, 2.5, 10, 0.05)), c.wood_tex(CHAR, math.radians(90), dark=0.85, streak_density=0.9, key=seed), 5.0)
    for ang in (-2.4, -1.9, -1.3, -0.7):
        branch(c, 420 + o, 450, ang + rng.normal() * 0.15, rng.uniform(160, 220), 30, 3, int(ang * 100) + seed, rng)
    # a few shrivelled black fruit
    for i in range(0):  # fruit removed: random spots did not sit on branches
        x, y = rng.uniform(250, 850), rng.uniform(220, 420)
        c.beam((x, y), (x + 2, y + 18), 3, base="#18121a", ink_w=1.2, jag=0.5)
        f = [(x + 10 * math.cos(t), y + 30 + 12 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 10, endpoint=False)]
        c.put(c.mask(c.jag(f, 1.0, 5)), flat(c, "#3a1218"), 2.0)
    ground_bits(c, G, (430, 710), 30)
    c.save(os.path.join(OUT, name + ".png"), crop=False)
    register(name, c, G + TOP)


def fence():
    W, H, G = 1000, 420, 400
    c = Canvas(W, H, seed=306)
    c.brush_opts = {"fill_angle": -80.0}
    rng = np.random.default_rng(6)
    xs = [60, 230, 420, 610, 800, 950]
    tops = [90, 140, 60, 200, 110, 170]
    for x, t in zip(xs, tops):
        lean = rng.normal() * 12
        c.beam((x, G), (x + lean, t), 34, base=WOOD, ink_w=4, jag=1.8, key=x, dark=0.75)
        c.spikes((x + lean - 14, t + 4), (x + lean + 14, t + 4), 3, 8, 24, 5, 10, down=(0, -1))
    c.beam((30, 190), (520, 210), 22, base=WOOD_DK, ink_w=3.5, jag=1.6, key=11)
    c.beam((400, 300), (980, 260), 22, base=WOOD_DK, ink_w=3.5, jag=1.6, key=12)
    c.beam((620, 220), (880, 330), 20, base=WOOD_DK, ink_w=3.5, jag=1.6, key=13)
    ground_bits(c, G, (140, 500, 880), 34)
    c.save(os.path.join(OUT, "FenceBroken.png"), crop=False)
    register("FenceBroken", c, G)


def stake_skull():
    W, H, G = 360, 900, 880
    c = Canvas(W, H, seed=307)
    c.brush_opts = {"fill_angle": -85.0}
    c.beam((180, G), (186, 120), 30, base=WOOD, ink_w=4, jag=1.4, key=1, dark=0.75)
    c.put(c.mask(c.jag([(170, 130), (200, 130), (188, 60)], 1.2, 6)), flat(c, WOOD), 3)
    skull = [(130, 260), (140, 200), (186, 176), (234, 200), (244, 260), (226, 300), (220, 330), (152, 330), (146, 300)]
    c.put(c.mask(c.jag(skull, 1.6, 8)), c.plaster_tex("#c3b6b1", "#8e807c", 2), 3.5)
    for ex in (164, 210):
        eye = [(ex + 17 * math.cos(t), 254 + 15 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 10, endpoint=False)]
        c.put(c.mask(c.jag(eye, 1.2, 5)), flat(c, "#140f12"), 2)
    c.put(c.mask([(180, 280), (194, 280), (187, 300)]), flat(c, "#140f12"), 1.5)
    for x in range(156, 224, 12):
        c.beam((x, 316), (x, 334), 3, base="#18121a", ink_w=1, jag=0.3)
    # crow on top
    crow = [(150, 150), (176, 120), (210, 112), (232, 96), (250, 102), (238, 116), (248, 126), (230, 132), (220, 160), (196, 172), (160, 168)]
    c.put(c.mask(c.jag(crow, 1.4, 6)), flat(c, "#1c161a"), 3)
    c.put(c.mask([(150, 150), (100, 168), (120, 150)]), flat(c, "#1c161a"), 2)
    c.grass(180, G, 40, n=8)
    c.save(os.path.join(OUT, "StakeSkull.png"), crop=False)
    register("StakeSkull", c, G)


def grave_cross():
    W, H, G = 420, 620, 600
    c = Canvas(W, H, seed=308)
    c.brush_opts = {"fill_angle": -85.0}
    c.beam((210, G), (216, 120), 36, base=WOOD, ink_w=4.5, jag=1.6, key=1, dark=0.75)
    c.beam((90, 240), (340, 226), 32, base=WOOD, ink_w=4.5, jag=1.6, key=2, dark=0.75)
    c.beam((150, 300), (260, 360), 6, base="#18121a", ink_w=1.5, jag=1)  # rope
    mound = [(40, G), (110, G - 50), (300, G - 60), (390, G)]
    c.put(c.mask(c.jag(mound, 3, 10)), c.plaster_tex("#4d4347", "#2e272b", 3), 4.0)
    c.grass(90, G, 30, n=6)
    c.grass(330, G, 26, n=5)
    c.save(os.path.join(OUT, "GraveCross.png"), crop=False)
    register("GraveCross", c, G)


def cart():
    W, H, G = 1100, 620, 600
    c = Canvas(W, H, seed=309)
    c.brush_opts = {"fill_angle": -10.0}
    # overturned body leaning on the ground
    body = [(120, G - 40), (180, 260), (840, 220), (930, G - 80), (880, G - 20)]
    c.put(c.mask(c.jag(body, 2.5, 12, 0.04)), c.wood_tex("#4a3f43", math.radians(-4), dark=0.75, streak_density=0.9, key=1), 5.5)
    char_over(c, c.mask(body), 2, 0.5, 0.2)
    for x in (300, 480, 660):
        c.beam((x, 250), (x + 30, G - 50), 16, base=WOOD_DK, ink_w=3, jag=1.2, key=x)
    # wheel
    cx, cy, r = 820, 420, 150
    rim = [(cx + r * math.cos(t), cy + r * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 30, endpoint=False)]
    inner = [(cx + (r - 26) * math.cos(t), cy + (r - 26) * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 30, endpoint=False)]
    c.put(c.mask(c.jag(rim, 2, 9)) & ~c.mask(inner), flat(c, WOOD), 4)
    for k in range(7):
        t = k * 2 * math.pi / 7 + 0.3
        if k == 3:
            continue
        c.beam((cx, cy), (cx + (r - 20) * math.cos(t), cy + (r - 20) * math.sin(t)), 14, base=WOOD, ink_w=2.5, jag=1, key=k)
    hub = [(cx + 24 * math.cos(t), cy + 24 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
    c.put(c.mask(hub), flat(c, "#2a2226"), 3)
    # shafts sticking up
    c.beam((120, G - 60), (20, 120), 22, base=WOOD_DK, ink_w=3.5, jag=1.5, key=21)
    c.beam((200, G - 40), (150, 90), 22, base=WOOD_DK, ink_w=3.5, jag=1.5, key=22)
    ground_bits(c, G, (60, 400, 1060), 30)
    c.save(os.path.join(OUT, "BrokenCart.png"), crop=False)
    register("BrokenCart", c, G)


# --------------------------------------------------------------------------- belfry arena
def belfry():
    """Stone tower with an open timber belfry. The bell itself is a separate sprite."""
    W, H, G = 1300, 2400, 2370
    c = Canvas(W, H, seed=310)
    c.brush_opts = {"fill_angle": -85.0}
    # stone tower, slightly tapering, cracked
    tower = [(230, G), (300, 1180), (1000, 1180), (1070, G)]
    m = c.mask(c.jag(tower, 2.5, 14, 0.02))
    c.put(m, c.plaster_tex(STONE, STONE_SH, 1), 6.0)
    stones_wall(c, 236, 1190, 1064, G - 4, 2, 70)
    char_over(c, m, 3, 0.4, 0.6)
    # big doorway (dark) and slit windows
    door = [(520, G), (520, 1900), (560, 1820), (650, 1790), (740, 1820), (780, 1900), (780, G)]
    c.put(c.mask(c.jag(door, 2, 10)), flat(c, "#140f12"), 5)
    for y in (1330, 1560):
        c.put(c.mask(c.jag(rect(620, y, 680, y + 150), 1.5, 8)), flat(c, "#140f12"), 4)
    # flesh creeping up the stones
    flesh(c, 330, G - 260, 110, 220, 4, veins=8, pustules=5)
    flesh(c, 980, 1500, 80, 150, 5, veins=6, pustules=3)
    for p0, p1 in [((340, G - 480), (420, 1500)), ((330, G - 470), (250, 1700)), ((980, 1640), (900, 1900))]:
        c.beam(p0, p1, 12, base=FLESH, ink_w=2.5, jag=3, dark=0.2)
    # cornice
    c.put(c.mask(c.jag(rect(250, 1120, 1050, 1200), 2.0, 12, 0.03)), c.plaster_tex("#6b6166", STONE_SH, 6), 5.5)
    # timber belfry: four posts, open, cross braces
    for x in (330, 560, 740, 970):
        c.beam((x, 1130), (x + (8 if x < 650 else -8), 520), 50, base=WOOD, ink_w=5, jag=1.8, key=x, dark=0.75)
    c.beam((300, 540), (1000, 530), 46, base=WOOD, ink_w=5, jag=1.6, key=11, dark=0.75)
    c.beam((300, 1000), (1000, 1010), 38, base=WOOD_DK, ink_w=4.5, jag=1.6, key=12, dark=0.75)
    c.beam((340, 1000), (560, 560), 22, base=WOOD_DK, ink_w=3.5, jag=1.6, key=13)
    c.beam((960, 1000), (740, 560), 22, base=WOOD_DK, ink_w=3.5, jag=1.6, key=14)
    # bell yoke beam (bell hangs from here, at y ~ 600)
    c.beam((540, 600), (760, 600), 30, base=CHAR, ink_w=4, jag=1.2, key=15, dark=0.8)
    # steep roof, half torn
    roof = [(200, 560), (650, 40), (1100, 550), (1050, 580), (650, 130), (250, 590)]
    c.put(c.mask(c.jag(roof, 3.0, 14, 0.06)), c.wood_tex("#6a5d62", math.radians(-49), dark=0.72, streak_density=0.85, key=16), 6.0)
    rb = [(250, 575), (650, 120), (1050, 565), (980, 610), (760, 420), (700, 470), (650, 330), (560, 420), (320, 610)]
    c.put(c.mask(c.jag(rb, 2.5, 12, 0.06)), c.wood_tex("#574b50", math.radians(-49), dark=0.75, streak_density=0.85, key=17), 5.5)
    c.spikes((210, 560), (650, 46), 30, 14, 50, 6, 14)
    c.spikes((650, 46), (1090, 548), 30, 14, 50, 6, 14)
    c.spikes((700, 470), (980, 610), 10, 20, 60, 6, 14)
    # spire with a bent iron cross
    c.beam((650, 60), (652, -40 + 60), 14, base=CHAR, ink_w=3, jag=0.8)
    c.beam((654, 70), (660, 10), 10, base="#18121a", ink_w=2, jag=0.6)
    c.beam((634, 30), (684, 22), 8, base="#18121a", ink_w=2, jag=0.6)
    # rubble around the base
    for x, w, h in ((200, 220, 90), (1100, 260, 110), (900, 160, 60)):
        c.rock(x, G, w, h, base=STONE, shade=STONE_SH, key=x)
    ground_bits(c, G, (120, 480, 840, 1220), 44)
    c.save(os.path.join(OUT, "Belfry.png"), crop=False)
    register("Belfry", c, G)


def bell():
    W, H = 460, 500
    c = Canvas(W, H, seed=311)
    c.brush_opts = {"fill_angle": -60.0}
    body = [(230, 30), (300, 50), (330, 130), (345, 300), (400, 400), (420, 440), (40, 440), (60, 400), (115, 300), (130, 130), (160, 50)]
    tex = c.plaster_tex("#4f4139", "#2e2420", 1)
    yy, xx = c.yy / c.S, c.xx / c.S
    hl = np.clip(1 - np.abs(xx - 190) / 50, 0, 1)[..., None] * 0.35
    tex = tex * (1 - hl) + np.array([190, 170, 150], np.float32) * hl
    c.put(c.mask(c.jag(body, 1.6, 10)), tex, 5.0)
    c.put(c.mask(c.jag(rect(50, 420, 410, 456), 1.5, 10)), flat(c, "#4f4038"), 4)
    for y in (140, 190):
        c.beam((132, y), (328, y), 6, base="#2a201c", ink_w=1.5, jag=0.6)
    # blood running from the lip
    for x, L in ((120, 30), (200, 40), (300, 26), (360, 34)):
        c.beam((x, 440), (x + 2, 440 + L), 8, base="#4e141b", ink_w=1.2, jag=0.6, dark=0.2)
    clapper = [(222, 440), (238, 440), (236, 470), (246, 490), (214, 490), (224, 470)]
    c.put(c.mask(clapper), flat(c, "#2a201c"), 2)
    loop = [(230 + 34 * math.cos(t), 30 + 26 * math.sin(t)) for t in np.linspace(math.pi, 2 * math.pi, 10)]
    c.beam(loop[0], loop[-1], 1, base=WOOD, ink_w=0.5)
    c.beam((200, 40), (215, 0), 14, base="#2a201c", ink_w=2.5, jag=0.6)
    c.beam((260, 40), (245, 0), 14, base="#2a201c", ink_w=2.5, jag=0.6)
    c.save(os.path.join(OUT, "BelfryBell.png"), crop=False)
    SPECS["BelfryBell"] = {"w": W, "h": H, "ground": 0}


def arena_pillar():
    W, H, G = 420, 1400, 1380
    c = Canvas(W, H, seed=312)
    c.brush_opts = {"fill_angle": -85.0}
    col = [(110, G), (130, 330), (180, 200), (240, 280), (290, 360), (310, G)]
    m = c.mask(c.jag(col, 3, 12, 0.1))
    c.put(m, c.plaster_tex(STONE, STONE_SH, 1), 5.5)
    stones_wall(c, 116, 260, 304, G - 4, 2, 52)
    char_over(c, m, 3, 0.4, 0.4)
    c.beam((180, 210), (186, 60), 10, base="#18121a", ink_w=2, jag=1)  # bent iron rod
    c.beam((186, 70), (240, 40), 8, base="#18121a", ink_w=2, jag=1)
    # chains with hooks
    for x in (150, 270):
        c.beam((x, 400), (x + 4, 700), 5, base="#18121a", ink_w=1.6, jag=0.8)
        c.put(c.mask([(x - 6, 700), (x + 12, 700), (x + 20, 740), (x + 4, 760), (x + 2, 730)]), flat(c, "#18121a"), 1.5)
    flesh(c, 210, 720, 50, 34, 4, veins=4, pustules=2)
    for x, w, h in ((80, 140, 60), (330, 160, 70)):
        c.rock(x, G, w, h, base=STONE, shade=STONE_SH, key=x)
    ground_bits(c, G, (60, 380), 34)
    c.save(os.path.join(OUT, "ArenaPillar.png"), crop=False)
    register("ArenaPillar", c, G)


# --------------------------------------------------------------------------- end of the road
def barricade():
    """Collapsed bridge-gate across the road: planks, stakes, a blank sign board."""
    W, H, G = 1400, 1100, 1080
    c = Canvas(W, H, seed=313)
    c.brush_opts = {"fill_angle": -60.0}
    for x, top, lean in ((180, 220, -10), (560, 140, 6), (900, 180, -8), (1240, 260, 12)):
        c.beam((x, G), (x + lean, top), 54, base=WOOD, ink_w=5, jag=2, key=x, dark=0.75)
        c.spikes((x + lean - 22, top + 6), (x + lean + 22, top + 6), 4, 14, 40, 8, 14, down=(0, -1))
    for p0, p1, w in [((100, 520), (1300, 470), 46), ((120, 720), (1320, 760), 46), ((140, 600), (900, 860), 34), ((600, 400), (1320, 900), 34), ((80, 900), (700, 380), 30)]:
        c.beam(p0, p1, w, base=WOOD_DK, ink_w=4.5, jag=2, key=int(p0[0] + p1[1]), dark=0.78)
    # sharpened stakes leaning outward
    for x in (300, 420, 740, 1060, 1160):
        c.beam((x, G), (x - 160, G - 380), 26, base=WOOD, ink_w=3.5, jag=1.4, key=x + 1)
    # sign board (text added in Unity)
    for x in (560, 840):
        c.beam((x, 160), (x + 2, 250), 5, base="#18121a", ink_w=2, jag=1)
    board = [(500, 240), (900, 236), (906, 340), (496, 346)]
    c.put(c.mask(c.jag(board, 2, 10, 0.03)), c.plaster_tex("#a69a96", "#7d7175", 9), 5.5)
    # a red rag and bones
    rag = [(1236, 300), (1280, 306), (1272, 420), (1290, 500), (1262, 470), (1246, 520), (1236, 440)]
    c.put(c.mask(c.jag(rag, 1.6, 8, 0.06)), flat(c, "#5e1d23"), 3.5)
    for x, w, h in ((640, 220, 80), (1000, 180, 70)):
        c.rock(x, G, w, h, base=STONE, shade=STONE_SH, key=x)
    ground_bits(c, G, (60, 470, 820, 1350), 40)
    c.save(os.path.join(OUT, "RoadBarricade.png"), crop=False)
    register("RoadBarricade", c, G)


# --------------------------------------------------------------------------- distant silhouettes
def silhouettes():
    """Pale far-off burnt rooftops and a smoke column, flat ink wash, no outline (parallax layer)."""
    W, H, G = 3200, 700, 690
    im = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(im)
    rng = np.random.default_rng(14)
    x = 0
    while x < W:
        w = rng.uniform(160, 320)
        h = rng.uniform(140, 300)
        roof = rng.uniform(80, 160)
        kind = rng.random()
        base = G - h
        if kind < 0.6:
            d.polygon([(x, G), (x, base), (x + w / 2, base - roof), (x + w, base), (x + w, G)], fill=255)
            if rng.random() < 0.6:  # chimney
                cx = x + w * rng.uniform(0.6, 0.8)
                d.rectangle([cx, base - roof * 0.9, cx + 22, base], fill=255)
            if rng.random() < 0.5:  # roof burnt open: rafters
                d.polygon([(x + w * 0.5, base - roof), (x + w * 0.7, base - roof * 0.2), (x + w * 0.55, base - roof * 0.1)], fill=0)
        elif kind < 0.8:
            d.polygon([(x, G), (x + 10, base + 40), (x + w * 0.3, base), (x + w * 0.45, base + 60), (x + w * 0.7, base + 20), (x + w, G)], fill=255)
        else:  # dead tree
            tx = x + w / 2
            d.polygon([(tx - 10, G), (tx - 4, base - 40), (tx + 4, base - 40), (tx + 10, G)], fill=255)
            for k in range(5):
                a = -math.pi / 2 + rng.normal() * 0.8
                L = rng.uniform(60, 140)
                yb = base + rng.uniform(-30, 80)
                d.line([(tx, yb), (tx + math.cos(a) * L, yb + math.sin(a) * L)], fill=255, width=7)
        x += w + rng.uniform(-30, 120)
    a = np.asarray(im).astype(np.float32) / 255
    from scipy import ndimage
    a = ndimage.gaussian_filter(a, 1.2)
    # fade into mist toward the bottom
    yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
    a *= np.clip(1.1 - (yy - (G - 260)) / 300, 0.25, 1)
    rgb = np.broadcast_to(np.array([92, 78, 84], np.float32), (H, W, 3))
    out = np.dstack([rgb, a * 255]).astype(np.uint8)
    Image.fromarray(out, "RGBA").save(os.path.join(OUT, "VillageSilhouettes.png"))
    SPECS["VillageSilhouettes"] = {"w": W, "h": H, "ground": G}


ALL = {
    "HouseBurntA": house_a, "HouseBurntB": house_b, "HouseRuin": house_ruin, "VillageWell": village_well,
    "DeadTree": dead_tree, "OrchardTreeA": lambda: orchard_tree(401, "OrchardTreeA"),
    "OrchardTreeB": lambda: orchard_tree(402, "OrchardTreeB"), "FenceBroken": fence, "StakeSkull": stake_skull,
    "GraveCross": grave_cross, "BrokenCart": cart, "Belfry": belfry, "BelfryBell": bell, "ArenaPillar": arena_pillar,
    "RoadBarricade": barricade, "VillageSilhouettes": silhouettes,
}
spec_path = os.path.join(OUT, "specs.json")
if os.path.exists(spec_path):
    SPECS.update(json.load(open(spec_path)))
for name, fn in ALL.items():
    if ONLY and name not in ONLY:
        continue
    fn()
    print("painted", name, flush=True)
json.dump(SPECS, open(spec_path, "w"), indent=1)
