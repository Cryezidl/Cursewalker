"""Front-facing ruined half-timbered cottage in the hub reference's brush-ink style."""
import math
import sys

import numpy as np

from ink_paint import Canvas, hexc

W, H = 1400, 1340
G = 1290  # ground line
c = Canvas(W, H, ss=2, seed=11)

PLASTER, PL_SH = "#d8cacb", "#a8979c"
WOOD = "#6a5a60"
ROOF, ROOF_SH = "#cdb7b8", "#8c767c"
HOLE = "#3a2f35"

apex = (690, 190)
eaveL, eaveR = (330, 600), (1020, 600)

# ---- back: dark inside of the gable seen through the roof hole, lath/rubble mound behind left wall
c.put(c.mask(c.jag([(150, G), (180, 1060), (300, 980), (360, 1000), (360, G)], 6, 16, 0.1)),
      c.plaster_tex("#8d7c83", "#6c5c63", 3), 4)

# ---- plaster wall + gable
wall = [(345, G), (345, 610), apex, (1005, 610), (1005, G)]
c.put(c.mask(c.jag(wall, 3, 14, 0.03)), c.plaster_tex(PLASTER, PL_SH, 1), 4)

# broken plaster patches showing dark lath/stone
def patch(pts, key):
    m = c.mask(c.jag(pts, 7, 12, 0.18))
    tex = c.plaster_tex("#8e7d84", "#5f4f57", key)
    c.put(m, tex, 3.5)
    # lath strokes inside
    ys, xs = np.nonzero(m)
    y0, y1 = ys.min() / c.S, ys.max() / c.S
    x0, x1 = xs.min() / c.S, xs.max() / c.S
    y = y0 + 14
    while y < y1 - 8:
        sub = np.zeros_like(m)
        yy = int(y * c.S)
        sub[yy - 4:yy + 4] = True
        c.ink(sub & m, 0.85)
        y += 26

patch([(345, 1290), (345, 1060), (390, 1000), (450, 1040), (470, 1130), (430, 1200), (470, 1290)], 21)
patch([(1005, 1290), (1005, 1010), (960, 980), (920, 1060), (940, 1150), (900, 1220), (930, 1290)], 22)
patch([(760, 330), (800, 300), (840, 360), (820, 420), (770, 410)], 23)
patch([(800, 860), (850, 830), (880, 900), (840, 950), (790, 920)], 24)

# grime rising from the ground
gr = np.clip((c.yy / c.S - 1080) / 210, 0, 1)[..., None]
inside = (c.a > 0.5)[..., None]
c.rgb = np.where(inside, c.rgb * (1 - 0.35 * gr), c.rgb)

# ---- window (left bay): dark hole, frame, bars, diagonal plank
win = (420, 700, 620, 930)
c.put(c.mask(c.jag([(win[0], win[1]), (win[2], win[1]), (win[2], win[3]), (win[0], win[3])], 3, 12)),
      hexc(HOLE), 4)
c.beam((win[0] - 20, win[1]), (win[2] + 20, win[1]), 30, WOOD, key=31)
c.beam((win[0] - 20, win[3]), (win[2] + 22, win[3]), 30, WOOD, key=32)
c.beam((win[0], win[1]), (win[0], win[3]), 26, WOOD, key=33)
c.beam((win[2], win[1]), (win[2], win[3]), 26, WOOD, key=34)
for x in (485, 555):
    c.beam((x, win[1] + 10), (x, win[3] - 10), 15, WOOD, key=35 + x)
c.beam((win[0] - 5, win[3] - 60), (win[2] + 10, win[1] + 70), 30, "#7f6f74", key=39)

# ---- timber frame
c.beam((370, G + 10), (372, 585), 52, WOOD, key=1)            # left post
c.beam((688, G + 10), (690, 205), 50, WOOD, key=2)            # centre post to apex
c.beam((982, G + 10), (980, 585), 52, WOOD, key=3)            # right post
c.beam((300, 598), (1060, 588), 46, WOOD, key=4)              # cross beam
c.beam((960, 588), (712, 260), 38, WOOD, key=5)               # right brace
c.beam((392, 588), (668, 262), 38, WOOD, key=6)               # left brace
c.beam((690, 860), (985, 640), 30, WOOD, key=7)               # wall brace
c.beam((330, G - 12), (1020, G - 16), 34, "#5d4e54", key=8)   # sill

# ---- roof: long left slab sagging past the wall, broken right slope with rafters
def slab(p0, p1, thick, key, holes=()):
    x0, y0 = p0
    x1, y1 = p1
    L = math.hypot(x1 - x0, y1 - y0)
    nx, ny = (y1 - y0) / L, -(x1 - x0) / L  # normal pointing up-ish
    if ny > 0:
        nx, ny = -nx, -ny
    top = [(x0 + nx * thick, y0 + ny * thick), (x1 + nx * thick, y1 + ny * thick)]
    pts = [top[0], top[1], (x1, y1), (x0, y0)]
    # Ragged torn lower edge.
    jag = c.jag(pts, 5, 11, 0.12)
    m = c.mask(jag)
    for h in holes:
        m &= ~c.mask(c.jag(h, 6, 10, 0.2))
    ang = math.atan2(y1 - y0, x1 - x0)
    tex = c.wood_tex(ROOF, ang, dark=0.75, streak_density=0.9, key=key)
    # Shadow band along the lower edge, as in the reference.
    d = ((c.xx / c.S - x0) * nx + (c.yy / c.S - y0) * ny)
    band = np.clip(1 - d / (thick * 0.45), 0, 1)[..., None]
    tex = tex * (1 - band * 0.55) + hexc(ROOF_SH) * band * 0.55
    c.put(m, tex, 4.5)
    # Plank seams across the slab.
    for t in np.linspace(0.06, 0.94, int(L / 70)):
        t += c.rng.normal() * 0.01
        px, py = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        seam = c.jag([(px, py), (px + nx * thick * c.rng.uniform(0.6, 1.0), py + ny * thick * c.rng.uniform(0.6, 1.0))],
                     1.5, 8, closed=False)
        sm = np.zeros_like(m)
        from PIL import Image, ImageDraw
        im = Image.new("L", (W * c.S, H * c.S), 0)
        ImageDraw.Draw(im).line([(a * c.S, b * c.S) for a, b in seam], fill=255, width=int(3.5 * c.S))
        c.ink((np.asarray(im) > 127) & m)
    return (x0, y0), (x1, y1)

# right slope (behind the left slab at the ridge)
r0, r1 = slab((700, 215), (1200, 690), 95, 51,
              holes=[[(860, 320), (950, 390), (930, 450), (850, 420)]])
c.spikes((760, 260), (1190, 690), 70, 20, 95, 10, 26)
# rafters seen through the hole
c.beam((830, 300), (980, 470), 20, WOOD, key=52)
# splintered planks sticking out at the right eave
c.beam((1150, 640), (1255, 735), 22, ROOF, key=53)
c.beam((1110, 650), (1190, 760), 18, ROOF, key=54)

# left slab: long, sagging past the wall
l0, l1 = slab((720, 160), (60, 700), 120, 55, holes=[[(470, 330), (540, 280), (580, 330), (520, 390)]])
c.spikes((680, 195), (70, 700), 90, 25, 120, 12, 30)
c.beam((40, 690), (110, 760), 22, ROOF, key=56)
c.beam((150, 640), (95, 770), 16, ROOF, key=57)
# ridge cap and broken ridge pole
c.beam((640, 150), (780, 170), 34, WOOD, key=58)
c.beam((700, 165), (760, 70), 16, WOOD, key=59)

# ---- base: rocks and grass hiding where the walls meet the ground
c.rock(300, G + 2, 170, 85, key=61)
c.rock(470, G + 2, 120, 60, key=62)
c.rock(1040, G + 2, 150, 70, key=63)
for x, h in ((215, 90), (410, 70), (560, 60), (840, 75), (930, 95), (1120, 80)):
    c.grass(x, G + 4, h, n=10)

shape = c.save(sys.argv[1] if len(sys.argv) > 1 else "Cottage_painted.png")
print("saved", shape)
