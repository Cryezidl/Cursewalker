"""Ruined wooden gate of the Ash Village in the brush-ink style.

Canvas 900x1080 at PPU 300 (3 x 3.6 units); ground line at y=1060, gate centre x=450.
The sign board is left blank (the village name is drawn on it in Unity with the ink font).
Usage: paint_village_gate.py <out png>
"""
import math
import sys

import numpy as np

from ink_paint import Canvas, hexc

W, H, G = 900, 1080, 1060
c = Canvas(W, H, seed=61)
c.brush_opts = {"fill_angle": -80.0}
WOOD, WOOD_DK = "#3d3337", "#33292d"

# stone footings behind the posts
for x in (118, 782):
    c.rock(x, G, 170, 70, base="#5c5257", shade="#2e272b", key=int(x))

# posts, slightly leaning, and diagonal braces
c.beam((126, G - 20), (138, 250), 62, base=WOOD, ink_w=5.5, jag=2.2, key=1, dark=0.75)
c.beam((776, G - 20), (760, 246), 62, base=WOOD, ink_w=5.5, jag=2.2, key=2, dark=0.75)
c.beam((150, 520), (300, 290), 26, base=WOOD_DK, ink_w=4.5, jag=1.8, key=3, dark=0.75)
c.beam((745, 520), (600, 288), 26, base=WOOD_DK, ink_w=4.5, jag=1.8, key=4, dark=0.75)
# crossbeams
c.beam((30, 286), (870, 278), 48, base=WOOD, ink_w=5.5, jag=2.0, key=5, dark=0.72)
c.beam((96, 352), (800, 348), 26, base=WOOD_DK, ink_w=4.5, jag=1.8, key=6, dark=0.72)

# gable filled with dark vertical planks, then the torn shingle roof over it
gable = [(70, 282), (450, 132), (830, 276)]
c.put(c.mask(c.jag(gable, 2.0, 12)), c.wood_tex("#2f272a", math.radians(90), dark=0.8, streak_density=0.9, key=12), 4.5)
for x in (250, 350, 450, 550, 650):
    top = 132 + abs(x - 450) * 150 / 380
    c.beam((x, top + 6), (x, 276), 3.0, base="#18121a", ink_w=1.4, jag=1.2)
roof = [(10, 262), (450, 92), (890, 254), (860, 270), (450, 128), (40, 276)]
tex = c.wood_tex("#6f6267", math.radians(-21), dark=0.7, streak_density=0.8, key=7)
c.put(c.mask(c.jag(roof, 3.0, 12, 0.08)), tex, 6.0)
c.spikes((20, 270), (440, 108), 24, 12, 40, 5, 12)
c.spikes((460, 110), (880, 262), 24, 12, 40, 5, 12)
roofbody = [(40, 266), (450, 120), (860, 262), (840, 300), (450, 170), (60, 300)]
tex = c.wood_tex("#5c5055", math.radians(-21), dark=0.75, streak_density=0.8, key=8)
c.put(c.mask(c.jag(roofbody, 2.0, 12, 0.05)), tex, 5.0)

# sign board hanging on two ropes
for x in (330, 570):
    c.beam((x, 300), (x + 2, 392), 5, base="#18121a", ink_w=2.0, jag=1.0)
board = [(286, 384), (614, 380), (622, 470), (282, 476)]
c.put(c.mask(c.jag(board, 2.0, 10, 0.03)), c.plaster_tex("#a69a96", "#7d7175", key=9), 5.5)
c.beam((300, 470), (600, 462), 4, base="#18121a", ink_w=1.4, jag=1.4)

# tattered red cloth on the left post, a broken lantern on the right
cloth = [(150, 360), (196, 368), (190, 470), (198, 560), (184, 540), (176, 600), (164, 548), (150, 590), (146, 520)]
c.put(c.mask(c.jag(cloth, 1.8, 9, 0.06)), np.broadcast_to(hexc("#5e1d23"), c.rgb.shape), 4.0)
c.beam((742, 362), (742, 420), 4, base="#18121a", ink_w=1.8, jag=0.8)
lantern = [(722, 420), (762, 420), (758, 486), (726, 486)]
c.put(c.mask(c.jag(lantern, 1.2, 8)), np.broadcast_to(hexc("#4a2a26"), c.rgb.shape), 4.5)
c.beam((716, 488), (768, 490), 8, base="#43393d", ink_w=2.5, jag=1.0)

# nailed warning boards across the right post
c.beam((700, 640), (830, 700), 30, base="#4a3f43", ink_w=4.0, jag=1.8, key=10, dark=0.7)
c.beam((706, 720), (820, 690), 26, base="#43393d", ink_w=4.0, jag=1.8, key=11, dark=0.7)

for x in (60, 200, 700, 860):
    c.grass(x, G, 34, n=7)
c.save(sys.argv[1], crop=False)
print("ok")
