"""Training dummy (straw sack on a post) in the hub's brush-ink style. Bottom-centre pivot."""
import math
import sys

import numpy as np

from ink_paint import Canvas, INK, hexc

W, H = 480, 640
c = Canvas(W, H, ss=2, seed=5)
G = 630
WOOD = "#4f4247"

# post and crossbar
c.beam((242, G + 4), (238, 150), 34, WOOD, ink_w=4.5, jag=1.6, key=1, dark=0.75)
c.beam((60, 300), (420, 290), 28, WOOD, ink_w=4.5, jag=1.6, key=2, dark=0.75)
# rope lashing at the cross
for dy in (-14, -2, 10):
    c.beam((222, 292 + dy), (258, 288 + dy), 7, "#a2948f", ink_w=2.2, jag=0.6, key=3)

# ragged cloth tunic hanging from the bar
tunic = [(120, 285), (360, 280), (372, 330), (350, 470), (362, 540), (330, 520), (318, 560), (292, 512),
         (262, 566), (238, 506), (210, 558), (190, 508), (160, 546), (150, 476), (118, 340)]
tex = c.plaster_tex("#8c7f86", "#6a5e65", 4)
c.put(c.mask(c.jag(tunic, 2.0, 10, 0.08)), tex, 5)
# brush shading on the tunic
for a, b in (((140, 320), (160, 500)), ((330, 320), (318, 470)), ((200, 300), (196, 380))):
    c.beam(a, b, 6, "#211a1f", ink_w=1.0, jag=1.0)
# straw sticking out of the sleeves
for x0, sgn in ((70, -1), (410, 1)):
    for k in range(6):
        y = 292 + (k - 2.5) * 6
        L = c.rng.uniform(18, 40)
        c.beam((x0, y), (x0 + sgn * L, y + c.rng.normal() * 9), 4, "#cdbb9e", ink_w=1.2, jag=0.5)

# painted target on the chest
cx, cy = 240, 400
for r, col in ((50, "#d8cfcd"), (32, "#9b2f35"), (14, "#d8cfcd")):
    pts = [(cx + r * math.cos(t), cy + r * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 28, endpoint=False)]
    c.put(c.mask(c.jag(pts, 1.4, 8)), hexc(col), 3.5)

# red rag tied to the bar, like the cloth on the well
rag = [(372, 300), (392, 296), (404, 360), (396, 420), (384, 380), (378, 440), (366, 360)]
c.put(c.mask(c.jag(rag, 1.5, 8, 0.1)), hexc("#8e3036"), 3.5)

# burlap sack head
head = [(190, 170), (210, 120), (240, 104), (272, 112), (292, 140), (296, 190), (284, 236), (246, 250),
        (206, 240), (190, 210)]
c.put(c.mask(c.jag(head, 1.6, 9, 0.05)), c.plaster_tex("#c9b9a7", "#a39181", 6), 5)
# stitched X eyes and mouth
for ex in (222, 266):
    c.beam((ex - 9, 160), (ex + 9, 178), 5, "#1a1418", ink_w=0.8, jag=0.4)
    c.beam((ex + 9, 160), (ex - 9, 178), 5, "#1a1418", ink_w=0.8, jag=0.4)
c.beam((214, 212), (270, 208), 4, "#1a1418", ink_w=0.8, jag=0.6)
for sx in range(220, 268, 10):
    c.beam((sx, 203), (sx + 2, 217), 3, "#1a1418", ink_w=0.6, jag=0.3)
# tie under the head
c.beam((214, 246), (270, 244), 12, "#a2948f", ink_w=2.5, jag=0.8)
# straw tuft on top
for k in range(7):
    a = -math.pi / 2 + (k - 3) * 0.28 + c.rng.normal() * 0.08
    L = c.rng.uniform(26, 46)
    c.beam((242, 114), (242 + math.cos(a) * L, 114 + math.sin(a) * L), 5, "#cdbb9e", ink_w=1.4, jag=0.5)

# planted foot: a dark brush shadow on the ground and grass tufts around the post
from PIL import Image, ImageDraw
sh = Image.new("L", (W * c.S, H * c.S), 0)
stroke = c.jag([(150, G - 2), (200, G - 7), (290, G - 6), (334, G - 1), (290, G + 5), (200, G + 6)], 2.0, 9, 0.15)
ImageDraw.Draw(sh).polygon([(x * c.S, y * c.S) for x, y in stroke], fill=255)
c.ink(np.asarray(sh) > 127, 0.85)
c.grass(222, G + 2, 46, n=7)
c.grass(266, G + 2, 56, n=8)
c.save(sys.argv[1], crop=False)
print("saved")
