"""Hub weapon merchant in the brush-ink style: a gaunt hunched figure in a torn
wide-brimmed hat leaning on a sword, in front of a crooked weapon rack.

Every part is painted on one shared canvas (design px, merchant's feet at the
origin) so the parts line up in Unity by pivot alone. Writes the parts, a shop
portrait and pivots.json into <out dir>.
Usage: paint_merchant.py <out dir>
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

from ink_paint import Canvas, INK, hexc

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)

W, H = 720, 720
OX, OY = 230, 690          # canvas px of the merchant's feet
NECK = (-62, -372)         # head pivot (design coords)
LANTERN_HOOK = (432, -566)

COAT, COAT_DK = hexc("#3a3236"), hexc("#271f23")
MANTLE = hexc("#4c4247")
HAT = hexc("#2c2528")
FACE = hexc("#cfc6c2")
HAND = hexc("#c4b9b6")
STEEL, GRIP = hexc("#958b90"), hexc("#43393d")
RED = hexc("#5e1d23")
PAPER = hexc("#cdc2bd")


class Painter:
    def __init__(self, w, h, ox, oy, s=1.0, seed=3):
        self.c = Canvas(w, h, ss=2, seed=seed)
        self.ox, self.oy, self.s = ox, oy, s

    def T(self, p):
        return (self.ox + p[0] * self.s, self.oy + p[1] * self.s)

    def poly(self, pts, fill, ink=4.0, jag=1.2, spike=0.0, step=9):
        c = self.c
        m = c.mask(c.jag([self.T(p) for p in pts], jag * self.s, step * self.s, spike))
        f = fill if getattr(fill, "ndim", 1) == 3 else np.broadcast_to(fill, c.rgb.shape)
        c.put(m, f, ink * self.s)
        return m

    def stroke(self, pts, width, alpha=1.0, clip=None):
        c = self.c
        im = Image.new("L", (c.W * c.S, c.H * c.S), 0)
        ImageDraw.Draw(im).line([(x * c.S, y * c.S) for x, y in (self.T(p) for p in pts)],
                                fill=255, width=max(1, int(width * self.s * c.S)), joint="curve")
        m = np.asarray(im) > 127
        if clip is not None:
            m &= clip
        c.ink(m, alpha)

    def taper(self, a, b, w, alpha=0.9, clip=None):
        """Dry brush fold: a thin lens between a and b."""
        c = self.c
        pa, pb = self.T(a), self.T(b)
        mx, my = (pa[0] + pb[0]) / 2, (pa[1] + pb[1]) / 2
        L = math.hypot(pb[0] - pa[0], pb[1] - pa[1]) + 1e-6
        nx, ny = -(pb[1] - pa[1]) / L * w * self.s / 2, (pb[0] - pa[0]) / L * w * self.s / 2
        im = Image.new("L", (c.W * c.S, c.H * c.S), 0)
        ImageDraw.Draw(im).polygon([(pa[0] * c.S, pa[1] * c.S), ((mx + nx) * c.S, (my + ny) * c.S),
                                    (pb[0] * c.S, pb[1] * c.S), ((mx - nx) * c.S, (my - ny) * c.S)], fill=255)
        m = np.asarray(im) > 127
        if clip is not None:
            m &= clip
        c.ink(m, alpha)

    def beam(self, a, b, w, fill, ink=3.5, jag=0.9):
        L = math.hypot(b[0] - a[0], b[1] - a[1]) + 1e-6
        nx, ny = -(b[1] - a[1]) / L * w / 2, (b[0] - a[0]) / L * w / 2
        return self.poly([(a[0] + nx, a[1] + ny), (b[0] + nx, b[1] + ny), (b[0] - nx, b[1] - ny),
                          (a[0] - nx, a[1] - ny)], fill, ink, jag)

    def wood(self, a, b, w, base="#3a3135", key=0, dark=0.72):
        c = self.c
        pa, pb = self.T(a), self.T(b)
        c.beam(pa, pb, w * self.s, base=base, ink_w=3.6 * self.s, jag=1.6 * self.s, key=key, dark=dark)

    def ellipse(self, cx, cy, rx, ry, n=18):
        return [(cx + rx * math.cos(t), cy + ry * math.sin(t)) for t in np.linspace(0, 2 * math.pi, n, endpoint=False)]

    def ground_shadow(self, x0, x1, y):
        c = self.c
        a0, a1 = self.T((x0, y)), self.T((x1, y))
        cx, cy = (a0[0] + a1[0]) / 2, a0[1]
        rx, ry = (a1[0] - a0[0]) / 2, 9 * self.s
        d = ((c.xx / c.S - cx) / rx) ** 2 + ((c.yy / c.S - cy) / ry) ** 2
        wob = c.noise(10, 77) * 0.08
        m = d < 1 + wob
        c.ink(m, 0.55)

    # ------------------------------------------------------------------ merchant
    def sword_cane(self):
        x = -132
        blade = [(x - 9, -168), (x + 9, -168), (x + 7, -30), (x, 0), (x - 7, -30)]
        self.poly(blade, STEEL, 3.4, 0.5)
        self.stroke([(x, -160), (x, -40)], 1.6, 0.35)
        self.beam((x - 34, -172), (x + 34, -176), 11, GRIP, 3.0)
        self.beam((x, -176), (x, -214), 12, GRIP, 3.0)
        self.poly(self.ellipse(x, -222, 10, 9, 12), GRIP, 3.0, 0.4)

    def body(self):
        # legs and boots, thin and dark under the coat
        for hx, fx in ((-18, -26), (20, 26)):
            self.beam((hx, -150), (fx, -14), 17, INK, 1.0)
            self.poly([(fx - 22, -18), (fx + 14, -20), (fx + 16, 0), (fx - 28, 0)], COAT_DK, 3.0, 0.6)
        # long coat, hunched: the back is the highest point, the head hangs forward
        coat = [(-34, -392), (36, -416), (78, -372), (88, -300), (84, -200), (90, -110), (100, -44),
                (76, -58), (64, -26), (40, -62), (22, -30), (0, -66), (-22, -34), (-44, -64), (-66, -40),
                (-76, -110), (-84, -220), (-92, -318), (-86, -360)]
        tex = np.broadcast_to(COAT, self.c.rgb.shape) * (1 + 0.06 * self.c.noise(12, 5)[..., None])
        m = self.poly(coat, tex, 4.6, 1.3, spike=0.03)
        for a, b, w in (((40, -380), (66, -200), 8), ((10, -300), (24, -80), 6), ((-40, -320), (-50, -120), 7),
                        ((60, -240), (80, -60), 5), ((-10, -200), (-6, -70), 4)):
            self.taper(a, b, w, 0.85, m)
        # buttons: a row of dull pale studs down the front
        for y in (-300, -262, -224, -186):
            self.poly(self.ellipse(-70 + (y + 300) * 0.05, y, 4.5, 4.5, 8), hexc("#8a8085"), 1.6, 0.2)
        # torn mantle over the shoulders
        mantle = [(-104, -352), (-62, -398), (8, -428), (60, -418), (96, -364), (98, -300), (80, -316),
                  (70, -280), (50, -312), (34, -270), (12, -306), (-12, -276), (-30, -310), (-56, -284),
                  (-70, -318), (-98, -296)]
        tex = np.broadcast_to(MANTLE, self.c.rgb.shape) * (1 + 0.07 * self.c.noise(8, 9)[..., None])
        m = self.poly(mantle, tex, 4.4, 1.2, spike=0.05)
        for a, b, w in (((20, -420), (40, -300), 7), ((-30, -400), (-36, -300), 6), ((70, -400), (84, -320), 5)):
            self.taper(a, b, w, 0.85, m)
        # sword he leans on, then the sleeve and the long pale hand over the pommel
        self.sword_cane()
        sleeve = [(-70, -360), (-40, -330), (-92, -262), (-118, -236), (-142, -246), (-112, -292)]
        tex = np.broadcast_to(COAT, self.c.rgb.shape) * (1 + 0.05 * self.c.noise(10, 6)[..., None])
        m = self.poly(sleeve, tex, 4.0, 1.0)
        self.taper((-70, -340), (-118, -262), 5, 0.8, m)
        self.poly([(-146, -246), (-112, -240), (-110, -228), (-150, -230)], COAT_DK, 3.0, 0.8, spike=0.2)
        hand = [(-150, -236), (-112, -234), (-108, -222), (-118, -212), (-140, -210), (-154, -220)]
        self.poly(hand, HAND, 3.0, 0.5)
        # too many, too long fingers draped over the guard
        for i, (fx, L, bend) in enumerate(((-152, 34, -7), (-143, 48, -4), (-133, 56, 3), (-123, 44, 7),
                                            (-114, 30, 9), (-106, 22, 6))):
            knuckle = (fx - 4, -214 + L * 0.45)
            tip = (fx + bend, -214 + L)
            self.beam((fx, -218), knuckle, 6.0, HAND, 2.0, 0.2)
            self.beam(knuckle, tip, 5.0, HAND, 2.0, 0.2)

    def head(self):
        # stringy hair hanging from under the brim at the back
        hair = [(-46, -444), (-8, -446), (6, -420), (2, -384), (-6, -400), (-12, -366), (-20, -394),
                (-30, -360), (-34, -396), (-44, -372), (-50, -410)]
        self.poly(hair, hexc("#1f191c"), 2.0, 1.2, spike=0.1)
        # neck stretched forward
        self.beam((-40, -380), (-72, -392), 22, FACE, 3.2)
        face = [(-52, -446), (-92, -450), (-108, -430), (-114, -414), (-128, -404), (-114, -396), (-116, -380),
                (-106, -356), (-84, -346), (-62, -362), (-50, -398)]
        fm = self.poly(face, FACE, 4.0, 0.7)
        # brim shadow over the upper face, eye socket with a pale pinprick
        c = self.c
        ty = self.T((0, -426))[1]
        wob = c.noise(2, 31) * 2.0 * self.s
        c.ink(fm & (c.yy / c.S < ty + wob), 0.92)
        ex, ey = -94, -418
        self.poly(self.ellipse(ex, ey, 8, 6, 10), INK, 1.0, 0.3)
        self.poly(self.ellipse(ex - 1, ey, 2.4, 2.4, 8), hexc("#e9e2dc"), 0.6, 0.0)
        # gaunt cheek and the sewn-shut mouth
        self.taper((-70, -410), (-84, -364), 4, 0.6, fm)
        self.stroke([(-114, -373), (-100, -371), (-86, -368)], 2.2)
        for sx in (-110, -102, -94, -87):
            self.stroke([(sx - 1, -379), (sx + 1, -364)], 1.6)
        # torn wide-brimmed hat with a dark red band
        brim = [(-176, -448), (-120, -466), (-40, -472), (30, -466), (52, -452), (20, -444), (-30, -440),
                (-100, -438), (-150, -430), (-170, -420)]
        self.poly(brim, HAT, 4.0, 1.4, spike=0.08)
        crown = [(-116, -462), (-110, -520), (-84, -548), (-46, -546), (-22, -528), (-24, -466)]
        tex = np.broadcast_to(HAT, c.rgb.shape) * (1 + 0.08 * c.noise(6, 12)[..., None])
        cm = self.poly(crown, tex, 4.2, 1.2)
        self.poly([(-116, -480), (-24, -484), (-24, -466), (-116, -462)], RED, 2.4, 0.8)
        self.taper((-70, -544), (-60, -486), 5, 0.8, cm)
        self.taper((-100, -520), (-104, -488), 4, 0.8, cm)

    # ------------------------------------------------------------------ stall
    def stall(self):
        # counter: planks on crooked legs
        self.wood((72, 0), (70, -214), 18, key=21)
        self.wood((356, 0), (360, -220), 18, key=22)
        for i, y in enumerate((-196, -150, -104, -58)):
            self.wood((60, y + (i % 2) * 3), (372, y - 4), 40, base="#40363a", key=30 + i, dark=0.66)
        self.wood((48, -224), (384, -232), 22, base="#463b40", key=40)
        # rack posts, brace and crossbar
        self.wood((40, -230), (44, -598), 22, key=1)
        self.wood((404, -230), (396, -604), 22, key=2)
        self.wood((44, -440), (150, -585), 12, key=3)
        self.wood((-8, -572), (452, -586), 20, key=4)
        # weapons hanging from cords
        p = self

        def cord(x, y0, y1):
            p.stroke([(x, y0), (x + 1.5, (y0 + y1) / 2), (x, y1)], 2.0)

        # sword, blade down
        cord(186, -578, -516)
        p.poly(p.ellipse(186, -508, 8, 8, 10), GRIP, 2.6, 0.3)
        p.beam((186, -500), (186, -470), 11, GRIP, 2.6)
        p.beam((160, -466), (212, -468), 10, GRIP, 2.6)
        p.poly([(178, -462), (194, -462), (192, -300), (186, -282), (180, -300)], STEEL, 3.2, 0.5)
        p.stroke([(186, -456), (186, -310)], 1.4, 0.35)
        # axe
        cord(262, -578, -540)
        p.beam((262, -540), (264, -330), 12, GRIP, 2.8)
        p.poly([(266, -520), (306, -540), (318, -500), (306, -458), (266, -476)], STEEL, 3.4, 0.9, spike=0.15)
        # long curved cleaver
        cord(336, -578, -548)
        p.beam((336, -548), (334, -500), 12, GRIP, 2.8)
        p.poly([(326, -500), (348, -500), (362, -420), (350, -330), (330, -350), (326, -420)], STEEL, 3.4, 0.8,
               spike=0.12)
        # halberd leaning on the right post
        p.beam((440, -8), (372, -610), 11, GRIP, 3.0)
        p.poly([(376, -574), (406, -594), (418, -554), (384, -546)], STEEL, 3.2, 0.7)
        p.poly([(366, -604), (372, -660), (380, -604)], STEEL, 3.0, 0.5)
        # on the counter: a ledger, a skull, two daggers
        p.poly([(96, -246), (150, -262), (204, -248), (200, -236), (150, -248), (100, -234)], PAPER, 3.0, 0.6)
        p.stroke([(150, -262), (150, -248)], 2.0)
        for i in range(3):
            p.stroke([(110 + i * 2, -244 - i * 3), (142, -252 - i * 3)], 1.3, 0.7)
            p.stroke([(160, -252 - i * 3), (194, -244 - i * 3)], 1.3, 0.7)
        sk = p.poly([(286, -236), (282, -270), (300, -290), (326, -288), (338, -266), (334, -240), (320, -234),
                     (318, -228), (296, -228)], hexc("#bdb2ae"), 3.4, 0.6)
        p.poly(p.ellipse(298, -262, 7, 8, 10), INK, 1.0, 0.3)
        p.poly(p.ellipse(322, -262, 6, 8, 10), INK, 1.0, 0.3)
        p.poly([(308, -250), (314, -250), (311, -242)], INK, 1.0, 0.1)
        p.taper((290, -280), (304, -284), 3, 0.6, sk)
        p.beam((220, -242), (270, -248), 7, STEEL, 2.4)
        p.beam((205, -241), (222, -242), 8, GRIP, 2.4)
        p.beam((236, -252), (276, -238), 6, STEEL, 2.2)

    def banner(self):
        # dark red tattered cloth from the left of the crossbar
        cl = [(54, -584), (150, -588), (146, -500), (152, -420), (138, -436), (130, -396), (116, -430),
              (104, -380), (92, -424), (80, -400), (70, -440), (60, -470)]
        tex = np.broadcast_to(RED, self.c.rgb.shape) * (1 + 0.08 * self.c.noise(8, 40)[..., None])
        m = self.poly(cl, tex, 4.0, 1.4, spike=0.06)
        for a, b, w in (((80, -580), (84, -450), 6), ((120, -584), (116, -440), 5), ((100, -560), (98, -470), 3)):
            self.taper(a, b, w, 0.8, m)
        # a crude pale sword sigil painted on it
        self.stroke([(102, -560), (102, -470)], 3.4, 1.0)

    def lantern(self):
        hx, hy = LANTERN_HOOK
        self.stroke([(hx, hy), (hx + 1, hy + 30)], 2.2)
        self.ox, self.oy, s0 = self.ox + hx * (1 - 1.6), self.oy + (hy + 30) * (1 - 1.6), self.s
        self.s = 1.6
        top = hy + 30
        self.poly([(hx - 14, top + 12), (hx, top), (hx + 14, top + 12)], GRIP, 2.6, 0.3)
        glass = hexc("#7a3226")
        self.poly([(hx - 15, top + 12), (hx + 15, top + 12), (hx + 13, top + 54), (hx - 13, top + 54)], glass, 3.0, 0.5)
        # dim ember core
        self.poly(self.ellipse(hx, top + 36, 5, 8, 10), hexc("#a5482f"), 0.8, 0.3)
        for x in (hx - 6, hx + 6):
            self.stroke([(x, top + 14), (x, top + 52)], 2.0)
        self.beam((hx - 17, top + 56), (hx + 17, top + 56), 7, GRIP, 2.4)
        self.s = s0
        self.ox, self.oy = OX, OY


def save_part(name, fn, pivot_design, pivots):
    p = Painter(W, H, OX, OY)
    fn(p)
    p.c.save(os.path.join(OUT, name + ".png"), crop=False)
    px, py = p.T(pivot_design)
    pivots[name] = {"pivot": [px / W, 1 - py / H], "size": [W, H]}


pivots = {}
save_part("MerchantStall", lambda p: (p.ground_shadow(-180, 470, 2), p.stall()), (0, 0), pivots)
save_part("MerchantBanner", lambda p: p.banner(), (100, -586), pivots)
save_part("MerchantLantern", lambda p: p.lantern(), LANTERN_HOOK, pivots)
save_part("MerchantBody", lambda p: p.body(), (0, 0), pivots)
save_part("MerchantHead", lambda p: p.head(), NECK, pivots)
with open(os.path.join(OUT, "pivots.json"), "w") as f:
    json.dump(pivots, f, indent=1)

# preview of the assembled stall on hub-ish paper
bg = Image.new("RGBA", (W, H), (150, 132, 138, 255))
for n in ("MerchantStall", "MerchantBanner", "MerchantLantern", "MerchantBody", "MerchantHead"):
    bg.alpha_composite(Image.open(os.path.join(OUT, n + ".png")))
bg.save(os.path.join(OUT, "_preview.png"))

# shop portrait: head and shoulders at 2.2x
s = 2.2
pw, ph = 760, 700
pp = Painter(pw, ph, pw / 2 + 40 * s, 560 * s + 30, s, seed=3)
pp.body()
pp.head()
pp.c.save(os.path.join(OUT, "MerchantPortrait.png"), crop=True)
print("ok", pivots)
