"""Hand-drawn split-rail fence (black brush wood with pale dry-brush scratches), side view.

Ends with a leaning broken post so the end of the hub reads clearly.
Usage: paint_fence.py out.png
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw

from ink_paint import Canvas, INK, hexc

W, H = 1400, 340
G = 322
c = Canvas(W, H, ss=2, seed=21)
PALE = np.array([158, 145, 150], np.float32)


def dark_wood(angle, key):
    """Mostly-black wood with broken pale scratches along the grain, like the reference fence."""
    ca, sa = math.cos(angle), math.sin(angle)
    u = (c.xx * ca + c.yy * sa) / c.S
    v = (-c.xx * sa + c.yy * ca) / c.S
    r = np.random.default_rng(300 + key)
    lines = r.random(4096)
    vi = np.mod((v * 0.42).astype(np.int64), 4096)
    g = lines[vi]
    along = np.sin(u * 0.05 + lines[np.mod(vi + 11, 4096)] * 50) * 0.5 + 0.5
    along2 = np.sin(u * 0.13 + lines[np.mod(vi + 29, 4096)] * 30) * 0.5 + 0.5
    scratch = (g > 0.84) & (along > 0.5) & (along2 > 0.45)
    tex = np.broadcast_to(np.array([46, 37, 42], np.float32), c.rgb.shape).copy()
    tex[scratch] = PALE * 0.85 + tex[scratch] * 0.15
    faint = (g > 0.62) & (g <= 0.84) & (along > 0.72) & (along2 > 0.3)
    tex[faint] = tex[faint] * 0.6 + PALE * 0.4
    return tex


def plank(p0, p1, w0, w1, key, ragged_end=None):
    x0, y0 = p0
    x1, y1 = p1
    L = math.hypot(x1 - x0, y1 - y0)
    nx, ny = -(y1 - y0) / L, (x1 - x0) / L
    pts = [(x0 + nx * w0 / 2, y0 + ny * w0 / 2), (x1 + nx * w1 / 2, y1 + ny * w1 / 2)]
    if ragged_end == "end":
        # splintered end: a few teeth instead of a square cut
        dx, dy = (x1 - x0) / L, (y1 - y0) / L
        for k in range(1, 5):
            t = k / 5
            ox = nx * (w1 / 2 - w1 * t)
            oy = ny * (w1 / 2 - w1 * t)
            ext = c.rng.uniform(-14, 22)
            pts.append((x1 + ox + dx * ext, y1 + oy + dy * ext))
    pts += [(x1 - nx * w1 / 2, y1 - ny * w1 / 2), (x0 - nx * w0 / 2, y0 - ny * w0 / 2)]
    pts = c.jag(pts, 1.3, 14, 0.015)
    c.put(c.mask(pts), dark_wood(math.atan2(y1 - y0, x1 - x0), key), 3.0)


posts = [60, 390, 720, 1050, 1320]
tops = [70, 54, 78, 60, 96]
leans = [-2.5, 1.5, -1.0, 2.0, 11.0]
# rails first (behind posts)
rails = [
    # (x0, y0, x1, y1, width, ragged)
    (20, 128, 420, 118, 24, None), (360, 116, 760, 132, 22, None), (700, 130, 1080, 112, 24, None),
    (20, 214, 420, 226, 22, None), (360, 222, 560, 236, 20, "end"),   # broken lower rail...
    (560, 244, 700, 300, 18, "end"),                                     # ...its piece hanging down
    (700, 218, 1080, 210, 22, None),
    (1030, 118, 1250, 150, 20, "end"),                                   # last rail stub, cracked off
]
for i, (x0, y0, x1, y1, w, rag) in enumerate(rails):
    plank((x0, y0), (x1, y1), w * 1.35, w * 1.35 * c.rng.uniform(0.8, 1.0), 10 + i, rag)

for i, (x, top, lean) in enumerate(zip(posts, tops, leans)):
    a = math.radians(lean)
    bx, by = x, G + 6
    tx, ty = bx + math.sin(a) * (G - top), top
    plank((bx, by), (tx, ty), 44, 34, 40 + i, "end")

# grass tufts at the post feet, and a few between
for x in posts + [230, 560, 890, 1190]:
    c.grass(x + c.rng.uniform(-14, 14), G + 4, c.rng.uniform(45, 80), n=int(c.rng.uniform(7, 11)))

c.save(sys.argv[1], crop=False)
print("saved")
