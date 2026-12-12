"""Brush-ink replacements for the route obstacles (fallen timber, slate rubble).

Same 112:46 frame and silhouettes as the old pixel sprites (4x: 448x184) so the existing
colliders still fit. Usage: paint_route_props.py <out dir>
"""
import math
import os
import sys

import numpy as np

from ink_paint import Canvas, hexc

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
W, H, G = 448, 184, 180  # G = ground line


def timber():
    c = Canvas(W, H, seed=21)
    c.brush_opts = {"fill_angle": 0.0}
    # branch stub first (behind the trunk)
    c.beam((300, 118), (346, 22), 30, base="#3a3034", ink_w=4.5, jag=1.6, key=3, dark=0.72)
    c.put(c.mask(c.jag([(330, 30), (356, 18), (362, 34), (344, 44)], 1.5, 6, 0.2)), np.broadcast_to(hexc("#2a2226"), c.rgb.shape), 3.5)
    # trunk: slightly tapered, bark grain along its length
    trunk = [(18, 168), (40, 104), (200, 92), (330, 96), (400, 100), (400, 176), (240, 178), (60, 178)]
    tex = c.wood_tex("#3d3337", math.radians(-2), dark=0.75, streak_density=0.7, key=5)
    m = c.mask(c.jag(trunk, 2.2, 10, 0.05))
    c.put(m, tex, 5.0)
    # broken splintered left end
    c.spikes((22, 120), (30, 170), 6, 10, 22, 4, 8, down=(-1, 0))
    # cut face with rings
    face = [(400 + 34 * math.cos(t), 138 + 40 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 22, endpoint=False)]
    c.put(c.mask(c.jag(face, 1.4, 8)), np.broadcast_to(hexc("#6b5c60"), c.rgb.shape), 4.5)
    for r in (24, 14, 6):
        ring = [(402 + r * 0.8 * math.cos(t), 138 + r * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 18, endpoint=False)]
        outer = c.mask(c.jag(ring, 0.8, 6))
        inner = c.mask([(402 + (r - 2.2) * 0.8 * math.cos(t), 138 + (r - 2.2) * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 18, endpoint=False)])
        c.ink(outer & ~inner, 0.8)
    # a crack and moss-dark patches
    c.beam((120, 110), (230, 122), 3, base="#18121a", ink_w=1.5, jag=1.2)
    c.beam((260, 150), (340, 140), 3, base="#18121a", ink_w=1.5, jag=1.2)
    c.grass(70, G, 26, n=6)
    c.grass(300, G, 20, n=5)
    c.save(os.path.join(OUT, "FallenTimber.png"), crop=False)


def rubble():
    c = Canvas(W, H, seed=33)
    c.brush_opts = {"fill_angle": -30.0}
    base, shade = "#5c5257", "#2e272b"
    c.rock(330, G, 210, 150, base=base, shade=shade, key=1)
    c.rock(150, G, 150, 62, base="#544a4f", shade=shade, key=2)
    c.rock(60, G, 90, 44, base=base, shade=shade, key=3)
    c.rock(420, G, 60, 40, base="#544a4f", shade=shade, key=4)
    c.rock(250, G, 80, 46, base=base, shade=shade, key=5)
    c.grass(200, G, 24, n=6)
    c.grass(18, G, 18, n=4)
    c.save(os.path.join(OUT, "SlateRubble.png"), crop=False)


timber()
rubble()
print("ok")
