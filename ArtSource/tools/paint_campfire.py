"""Campfire in the hub's brush-ink style: stone ring + crossed logs, and flame flipbook frames.
Usage: paint_campfire.py <out dir>
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw

from ink_paint import Canvas, INK, hexc

OUT = sys.argv[1]
W, H = 440, 380
G = 362

# ---------- base: logs and stones
c = Canvas(W, H, ss=2, seed=31)
# ash bed
ash = c.jag([(110, G), (130, G - 18), (220, G - 26), (310, G - 18), (330, G)], 2, 10)
c.put(c.mask(ash), hexc("#2a2226"), 2.0)
# crossed logs
c.beam((120, G - 10), (300, G - 70), 34, "#2f272b", ink_w=3.5, jag=1.4, key=1, dark=0.8)
c.beam((320, G - 10), (150, G - 76), 32, "#352c30", ink_w=3.5, jag=1.4, key=2, dark=0.8)
c.beam((210, G - 6), (225, G - 96), 28, "#2f272b", ink_w=3.5, jag=1.4, key=3, dark=0.8)
# glowing charred ends
for x, y in ((296, G - 70), (154, G - 74), (224, G - 92)):
    pts = [(x + 11 * math.cos(t), y + 9 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
    c.put(c.mask(c.jag(pts, 1, 6)), hexc("#4e171d"), 2.5)
c.save(f"{OUT}/CampfireBack.png", crop=False)
c = Canvas(W, H, ss=2, seed=32)
# stone ring (front row only, side view), drawn in front of the flames
stones = [(70, 44, 40), (128, 50, 46), (192, 56, 42), (252, 54, 46), (312, 50, 44), (370, 46, 40)]
for i, (x, w, h) in enumerate(stones):
    c.rock(x, G + 2, w * 1.25, h, base="#4a4146", shade="#2a2427", key=50 + i)
c.save(f"{OUT}/CampfireFront.png", crop=False)

# ---------- flame frames
PAL = [hexc("#2a0e12"), hexc("#4d161c"), hexc("#712026"), hexc("#82302c")]
for f in range(5):
    fc = Canvas(W, H, ss=2, seed=100 + f)
    rng = np.random.default_rng(200 + f)
    cx, by = 220, G - 40
    sway = math.sin(f / 5 * 2 * math.pi) * 10
    for layer, (scale, col) in enumerate(zip((1.0, 0.78, 0.55, 0.32), PAL)):
        pts = []
        n_tongues = 3 + (layer < 2)
        hgt = 125 * scale * rng.uniform(0.85, 1.1)
        wid = 110 * scale
        # left base -> tongues along the top -> right base
        pts.append((cx - wid / 2, by))
        for k in range(n_tongues):
            t0 = (k + 0.15) / n_tongues
            t1 = (k + 0.5) / n_tongues
            x_tip = cx - wid / 2 + wid * t1 + sway * (1 - layer * 0.2) + rng.normal() * 6
            env = math.sin(math.pi * t1) ** 0.7
            tip = by - hgt * env * rng.uniform(0.7, 1.05)
            pts.append((cx - wid / 2 + wid * t0, by - hgt * env * 0.45))
            pts.append((x_tip, tip))
        pts.append((cx + wid / 2, by))
        pts.append((cx + wid * 0.25, by + 12))
        pts.append((cx - wid * 0.25, by + 12))
        m = fc.mask(fc.jag(pts, 1.5, 9))
        # outer layer gets a thin ink edge, inner ones are soft fills
        fc.put(m, col, 2.2 if layer == 0 else 0.0001)
    fc.save(f"{OUT}/CampfireFlame_{f + 1}.png", crop=False)
print("saved")
