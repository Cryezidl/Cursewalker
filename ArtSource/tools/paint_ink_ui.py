"""Brush-ink UI pieces for the hub (merchant window, prompts, speech scraps).

Usage: paint_ink_ui.py <out dir>
"""
import math
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(11)
INK = np.array([24, 18, 23], np.float32)
PAPER = np.array([188, 176, 172], np.float32)


def noise(shape, sigma, seed):
    r = np.random.default_rng(seed)
    n = ndimage.gaussian_filter(r.normal(size=shape).astype(np.float32), sigma)
    return (n - n.mean()) / (n.std() + 1e-6)


def save(name, rgb, a):
    out = np.dstack([np.clip(rgb, 0, 255), np.clip(a, 0, 1) * 255]).astype(np.uint8)
    Image.fromarray(out, "RGBA").save(os.path.join(OUT, name + ".png"))


def torn_mask(h, w, margin, amp, seed):
    """Rectangle with a torn, fibrous edge."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum.reduce([xx, w - 1 - xx, yy, h - 1 - yy])
    edge = margin + noise((h, w), 6, seed) * amp + noise((h, w), 1.5, seed + 1) * amp * 0.35
    return (d > edge).astype(np.float32)


def paper_tex(h, w, seed, base=PAPER, stains=True):
    t = noise((h, w), 40, seed) * 0.03 + noise((h, w), 3, seed + 1) * 0.02 + noise((h, w), 0.8, seed + 2) * 0.02
    rgb = base[None, None] * (1 + t[..., None])
    if stains:
        st = noise((h, w), 55, seed + 3)
        rgb *= (1 - 0.06 * np.clip(st - 1.0, 0, 1))[..., None]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    v = ((xx / w - 0.5) ** 2 + (yy / h - 0.5) ** 2) ** 0.5
    rgb *= (1 - 0.32 * np.clip(v - 0.25, 0, 1) ** 1.2)[..., None]
    return rgb


def brush_frame(h, w, inset, width, seed, gaps=True):
    """Variable-width ink rectangle with overshooting corners and dry gaps."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    m = np.zeros((h, w), bool)
    n1 = noise((h, w), 14, seed)
    n2 = noise((h, w), 2.0, seed + 5)
    wv = width * (1 + 0.45 * n1)
    over = inset * 0.55
    sides = [
        (np.abs(yy - inset - n1 * 2) < wv / 2) & (xx > inset - over) & (xx < w - inset + over * 0.6),
        (np.abs(yy - (h - inset) - n1 * 2) < wv / 2) & (xx > inset - over * 0.6) & (xx < w - inset + over),
        (np.abs(xx - inset - n1 * 2) < wv / 2) & (yy > inset - over * 0.7) & (yy < h - inset + over * 0.5),
        (np.abs(xx - (w - inset) - n1 * 2) < wv / 2) & (yy > inset - over * 0.5) & (yy < h - inset + over * 0.7),
    ]
    for s in sides:
        m |= s
    if gaps:
        m &= ~(n2 > 1.7)  # dry brush breaks
    return m


def splatter(h, w, n, rmin, rmax, seed, region=None):
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    m = np.zeros((h, w), bool)
    for _ in range(n):
        if region is None:
            cx, cy = r.uniform(0, w), r.uniform(0, h)
        else:
            cx, cy = region(r)
        rad = r.uniform(rmin, rmax)
        m |= (xx - cx) ** 2 + (yy - cy) ** 2 < rad ** 2
    return m


# ---------------- big paper sheet for the shop window
H, W = 940, 1600
a = torn_mask(H, W, 14, 6, 1)
rgb = paper_tex(H, W, 2)
fr = brush_frame(H, W, 46, 9, 3)
rgb[fr] = INK
fr2 = brush_frame(H, W, 64, 2.6, 4)
rgb[fr2] = rgb[fr2] * 0.35 + INK * 0.65
corner = lambda r: (r.choice([r.uniform(20, 160), r.uniform(W - 160, W - 20)]),
                    r.choice([r.uniform(20, 140), r.uniform(H - 140, H - 20)]))
sp = splatter(H, W, 26, 1.5, 6, 5, corner)
rgb[sp] = INK
# dark ink wash band behind the portrait column
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
wash = np.clip(1 - np.abs(xx - 300) / 260 + noise((H, W), 20, 9) * 0.15, 0, 1) * 0.18
rgb *= (1 - wash)[..., None]
save("InkSheet", rgb, a)

# ---------------- item card frame (transparent centre, faint wash)
H, W = 170, 1000
a = np.zeros((H, W), np.float32)
rgb = np.broadcast_to(INK, (H, W, 3)).copy()
fr = brush_frame(H, W, 12, 4.2, 21)
wash = torn_mask(H, W, 16, 3, 22) * (0.10 + 0.04 * noise((H, W), 10, 23))
a = np.maximum(wash, fr.astype(np.float32))
save("InkCard", rgb, a)

# ---------------- brush stroke buttons
def stroke_button(name, color, seed, fade=1.0):
    H, W = 96, 380
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    u = xx / W
    # thick in the middle, dry and split toward the ends
    half = (H * 0.36) * (1 - 0.35 * np.abs(u - 0.45) ** 1.5) * (1 + 0.12 * noise((H, W), 10, seed)[..., ])
    cy = H / 2 + 4 * np.sin(u * 3.0 + seed)
    body = np.abs(yy - cy) < half
    start = 10 + noise((H, W), 4, seed + 1) * 10
    end = W - 14 + noise((H, W), 4, seed + 2) * 18
    body &= (xx > start) & (xx < end)
    bristle = noise((1, W * 4), 0.6, seed + 3)  # streaks along the stroke
    streak = np.repeat(noise((H, 1), 2.2, seed + 4), W, axis=1)
    dry = (streak > 0.9) & (u > 0.78 + 0.08 * noise((H, W), 6, seed + 5))
    body &= ~dry
    rgb = np.broadcast_to(color, (H, W, 3)).copy() * (1 + 0.06 * noise((H, W), 3, seed + 6))[..., None]
    save(name, rgb, body.astype(np.float32) * fade)


stroke_button("InkButton", INK, 31)
stroke_button("InkButtonHover", np.array([92, 26, 32], np.float32), 31)
stroke_button("InkButtonOff", np.array([110, 100, 104], np.float32), 31, 0.55)

# ---------------- speech scrap with a little tail
H, W = 230, 700
a = torn_mask(H, W, 10, 4, 41)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
a[(yy > H - 44)] = 0
tail = (yy > H - 52) & (np.abs(xx - W * 0.5) < (H - yy) * 0.55)
a = np.maximum(a, tail.astype(np.float32))
rgb = paper_tex(H, W, 42, stains=False)
solid = a > 0.5
outline = solid & ~ndimage.binary_erosion(solid, iterations=int(3 + 1))
wv = 5.5 + 2.0 * noise((H, W), 8, 43)
dist = ndimage.distance_transform_edt(solid)
rgb[(dist < wv) & solid] = INK
save("InkScrap", rgb, a)

# ---------------- silver coin
H = W = 72
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
r = np.hypot(xx - 36, yy - 36) + noise((H, W), 3, 51) * 1.2
a = (r < 30).astype(np.float32)
rgb = np.broadcast_to(np.array([168, 160, 164], np.float32), (H, W, 3)).copy()
rgb[(xx - yy) > 8] *= 0.72
rgb[(r > 24) | (np.abs(r - 15) < 1.6)] = INK
save("InkCoin", rgb, a)

# ---------------- key blob for "E" prompts
H = W = 120
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
ang = np.arctan2(yy - 60, xx - 60)
rr = 42 + 4 * np.sin(ang * 3 + 1) + 3 * np.sin(ang * 7) + noise((H, W), 2, 61) * 1.5
d = np.hypot(xx - 60, yy - 60)
a = (d < rr).astype(np.float32)
sp = splatter(H, W, 7, 1.5, 4, 62, lambda r: (60 + r.uniform(46, 56) * math.cos(t := r.uniform(0, 6.28)),
                                               60 + r.uniform(46, 56) * math.sin(t)))
a = np.maximum(a, sp)
save("InkKey", np.broadcast_to(INK, (H, W, 3)).copy(), a)

# ---------------- soft brush underline
H, W = 40, 600
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
u = xx / W
half = 7 * (1 - np.abs(u - 0.4) ** 1.3) + noise((H, W), 4, 71) * 1.2
m = (np.abs(yy - 20 - 3 * np.sin(u * 4)) < half) & (u > 0.02) & (u < 0.97)
m &= ~((np.repeat(noise((H, 1), 0.6, 72), W, 1) > 1.2) & (u > 0.7))
save("InkUnderline", np.broadcast_to(INK, (H, W, 3)).copy(), m.astype(np.float32))

# ---------------- dim lantern glow (tinted in Unity)
H = W = 256
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
d = np.hypot(xx - 128, yy - 128) / 128
a = np.clip(1 - d, 0, 1) ** 2.2
save("SoftGlow", np.full((H, W, 3), 255, np.float32), a)

# ---------------- dark screen vignette behind the shop
H, W = 270, 480
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
d = np.hypot((xx - W / 2) / (W / 2), (yy - H / 2) / (H / 2))
a = np.clip(0.62 + 0.38 * d + noise((H, W), 12, 81) * 0.04, 0, 1)
save("InkVignette", np.broadcast_to(np.array([14, 9, 12], np.float32), (H, W, 3)).copy(), a)
print("ok")
