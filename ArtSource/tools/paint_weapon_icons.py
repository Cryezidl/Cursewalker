"""Brush-ink weapon icons for the merchant window. Usage: paint_weapon_icons.py <out dir>"""
import math
import os
import sys

import numpy as np

from ink_paint import Canvas, hexc

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
STEEL, GRIP, RED = hexc("#9d9398"), hexc("#43393d"), hexc("#5e1d23")


def poly(c, pts, fill, ink=4.0, jag=1.0, spike=0.0):
    m = c.mask(c.jag(pts, jag, 8, spike))
    c.put(m, np.broadcast_to(fill, c.rgb.shape), ink)
    return m


def along(p, d, n, t, o):
    return (p[0] + d[0] * t + n[0] * o, p[1] + d[1] * t + n[1] * o)


def sword():
    c = Canvas(300, 300, seed=4)
    a = math.radians(-45)
    d, n = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
    g = (78, 222)
    P = lambda t, o=0: along(g, d, n, t, o)
    poly(c, [P(-40, -9), P(20, -9), P(20, 9), P(-40, 9)], GRIP, 3.6)
    poly(c, [(P(-52)[0] + 12 * math.cos(k), P(-52)[1] + 12 * math.sin(k)) for k in np.linspace(0, 6.28, 12, endpoint=False)], GRIP, 3.4, 0.4)
    poly(c, [P(22, -13), P(200, -10), P(232, 0), P(200, 10), P(22, 13)], STEEL, 4.0, 0.7, 0.03)
    poly(c, [P(14, -42), P(30, -42), P(30, 42), P(14, 42)], STEEL, 3.6, 0.6)
    poly(c, [P(-30, -11), P(-24, -11), P(-24, 11), P(-30, 11)], RED, 1.0, 0.2)
    c.save(os.path.join(OUT, "IconSword.png"))


def scythe():
    c = Canvas(300, 300, seed=5)
    a = math.radians(-62)
    d, n = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
    g = (110, 280)
    P = lambda t, o=0: along(g, d, n, t, o)
    poly(c, [P(-10, -8), P(250, -8), P(250, 8), P(-10, 8)], GRIP, 3.6, 0.8)
    outer, inner = [], []
    for u in np.linspace(0, 1, 14):
        t = 250 + 12 * math.sin(math.pi * u * 0.8) - 40 * u ** 2
        o = -(4 + 150 * u)
        outer.append(P(t, o))
        inner.append(P(t - 52 * (1 - u) ** 0.9, o + 6 * u))
    poly(c, outer + inner[::-1], STEEL, 4.0, 0.6)
    poly(c, [P(232, -10), P(252, -10), P(252, 10), P(232, 10)], RED, 2.4, 0.3)
    c.save(os.path.join(OUT, "IconScythe.png"))


sword()
scythe()
print("ok")
