"""Brush-ink HUD pieces: status panel, bottom strip, bar stroke, zone title swash.

Usage: paint_hud.py <out dir>
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
INK = np.array([24, 18, 23], np.float32)
PAPER = np.array([190, 178, 173], np.float32)


def noise(shape, sigma, seed):
    r = np.random.default_rng(seed)
    n = ndimage.gaussian_filter(r.normal(size=shape).astype(np.float32), sigma)
    return (n - n.mean()) / (n.std() + 1e-6)


def save(name, rgb, a):
    out = np.dstack([np.clip(rgb, 0, 255), np.clip(a, 0, 1) * 255]).astype(np.uint8)
    Image.fromarray(out, "RGBA").save(os.path.join(OUT, name + ".png"))


def torn(h, w, margin, amp, seed):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum.reduce([xx, w - 1 - xx, yy, h - 1 - yy])
    edge = margin + noise((h, w), 6, seed) * amp + noise((h, w), 1.4, seed + 1) * amp * 0.4
    return d > edge


def paper(h, w, seed):
    t = noise((h, w), 30, seed) * 0.035 + noise((h, w), 2.5, seed + 1) * 0.025 + noise((h, w), 0.7, seed + 2) * 0.02
    rgb = PAPER[None, None] * (1 + t[..., None])
    st = noise((h, w), 45, seed + 3)
    rgb *= (1 - 0.08 * np.clip(st - 0.8, 0, 1))[..., None]
    # fibres
    fib = noise((h, w * 3), 0.5, seed + 4)[:, ::3]
    fib = ndimage.gaussian_filter1d(fib, 6, axis=1)
    rgb *= (1 - 0.05 * np.clip(fib - 0.5, 0, 2))[..., None]
    return rgb


def ink_edge(solid, width, seed, gap=1.6):
    """Ink band hugging the inside of a torn shape, swelling and breaking like a dry brush."""
    h, w = solid.shape
    dist = ndimage.distance_transform_edt(solid)
    wv = width * (1 + 0.55 * noise((h, w), 16, seed)) + noise((h, w), 1.5, seed + 1) * 0.6
    band = (dist < wv) & solid
    band &= ~(noise((h, w), 1.8, seed + 2) > gap)
    return band


def scratches(h, w, n, length, seed, region):
    """Short dry hairline strokes (bristle drag) near the edges."""
    r = np.random.default_rng(seed)
    m = np.zeros((h, w), bool)
    for _ in range(n):
        x0, y0, horiz = region(r)
        ln = r.uniform(length * 0.4, length)
        t = np.linspace(0, 1, int(ln * 2))
        if horiz:
            xs = x0 + t * ln
            ys = y0 + np.sin(t * 3 + r.uniform(0, 6)) * 1.5
        else:
            xs = x0 + np.sin(t * 3 + r.uniform(0, 6)) * 1.5
            ys = y0 + t * ln
        xs = np.clip(xs.astype(int), 0, w - 1)
        ys = np.clip(ys.astype(int), 0, h - 1)
        m[ys, xs] = True
    return ndimage.binary_dilation(m, iterations=1)


def shadow(solid, blur, off, strength):
    s = ndimage.shift(solid.astype(np.float32), off, order=0)
    return ndimage.gaussian_filter(s, blur) * strength


# ---------------- status panel (top-left), 3x of 422x142
H, W = 426, 1266
pad = 20
solid = np.zeros((H, W), bool)
solid[pad:H - pad, pad:W - pad] = torn(H - 2 * pad, W - 2 * pad, 6, 3, 101)
rgb = paper(H, W, 102)
# ink wash creeping in from the left like a dirty thumb
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
wash = np.clip(1 - xx / 380 + noise((H, W), 22, 103) * 0.25, 0, 1) * 0.16
rgb *= (1 - wash)[..., None]
band = ink_edge(solid, 7.5, 104)
rgb[band] = INK
inner = ink_edge(ndimage.binary_erosion(solid, iterations=22), 1.8, 105, gap=1.2)
rgb[inner] = rgb[inner] * 0.4 + INK * 0.6
hair = scratches(H, W, 70, 120, 106, lambda r: (
    (r.uniform(pad, W - 160), r.choice([pad + r.uniform(2, 14), H - pad - r.uniform(2, 14)]), True)
    if r.random() < 0.7 else
    (r.choice([pad + r.uniform(2, 14), W - pad - r.uniform(2, 14)]), r.uniform(pad, H - 120), False))) & solid
rgb[hair] = INK
a = np.maximum(solid.astype(np.float32), shadow(solid, 8, (7, 9), 0.55))
rgb[~solid] = INK
save("HudPanel", rgb, a)

# ---------------- long strip for the controls / subtitle / boss bar
H, W = 120, 2600
pad = 12
solid = np.zeros((H, W), bool)
solid[pad:H - pad, pad:W - pad] = torn(H - 2 * pad, W - 2 * pad, 4, 3.5, 111)
rgb = paper(H, W, 112)
band = ink_edge(solid, 4.5, 113)
rgb[band] = INK
hair = scratches(H, W, 120, 160, 114, lambda r: (r.uniform(pad, W - 200),
                                                 r.choice([pad + r.uniform(1, 9), H - pad - r.uniform(1, 9)]), True)) & solid
rgb[hair] = INK
a = np.maximum(solid.astype(np.float32), shadow(solid, 5, (4, 5), 0.5))
rgb[~solid] = INK
save("HudStrip", rgb, a)

# ---------------- bar stroke (white, tinted in Unity). Full-length; cropped by UV for the fill amount.
H, W = 48, 900
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
u = xx / W
half = 15 * (1 - 0.25 * np.abs(u - 0.3)) * (1 + 0.1 * noise((H, W), 12, 121))
cy = H / 2 + 2.5 * np.sin(u * 5 + 1)
m = np.abs(yy - cy) < half
m &= (xx > 6 + noise((H, W), 3, 122) * 5) & (xx < W - 8 + noise((H, W), 3, 123) * 6)
streak = np.repeat(noise((H, 1), 1.4, 124), W, axis=1)
m &= ~((streak > 1.1) & (noise((H, W), 25, 125) > 0.2))  # dry bristle gaps along the stroke
m &= ~(noise((H, W), 1.2, 126) > 2.1)
shade = 1 - 0.18 * np.clip((yy - cy) / 15, 0, 1) + 0.05 * noise((H, W), 2, 127)
rgb = np.repeat((255 * shade)[..., None], 3, 2)
save("HudBar", rgb, m.astype(np.float32))

# ---------------- zone title swash: big dry ink brush stroke, transparent ends
H, W = 340, 2000
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
u = xx / W
start = 60 + noise((H, W), 10, 131) * 40
end = W - 170 + noise((H, W), 10, 132) * 70
half = 110 * (1 - 0.45 * np.abs(u - 0.42) ** 1.6) * (1 + 0.12 * noise((H, W), 30, 133))
cy = H / 2 + 14 * np.sin(u * 2.4 + 0.6) - 18 * (u - 0.5)
body = (np.abs(yy - cy) < half) & (xx > start) & (xx < end)
# heavy loaded start, splitting into bristles at the tail
streak = np.repeat(noise((H, 1), 2.6, 134), W, axis=1) + noise((H, W), 18, 141) * 0.25
dry_amt = np.clip((u - 0.55) / 0.4, 0, 1)
body &= ~((streak > 1.9 - 1.6 * dry_amt) & (dry_amt > 0))
body &= ~((noise((H, W), 1.0, 135) > 2.9 - 1.3 * dry_amt) & (dry_amt > 0))
# torn upper/lower lips
lip = np.abs(yy - cy) > half - 6 - noise((H, W), 2.0, 136) * 6
body &= ~(lip & (noise((H, W), 3.0, 137) > 0.9))
# splatter around the loaded start
r = np.random.default_rng(138)
sp = np.zeros((H, W), bool)
for _ in range(60):
    cx = r.uniform(30, 520); cyy = r.uniform(10, H - 10); rad = r.uniform(1.5, 7)
    if abs(cyy - H / 2) < 100 and cx > 90:
        continue
    sp |= (xx - cx) ** 2 + (yy - cyy) ** 2 < rad ** 2
body |= sp
val = INK[None, None] * (1 + 0.12 * noise((H, W), 9, 139)[..., None])
# wet pooling: darker, slightly redder along edges
dist = ndimage.distance_transform_edt(body)
pool = np.clip(1 - dist / 10, 0, 1)
rgb = val * (1 - 0.3 * pool[..., None]) + np.array([40, 6, 10], np.float32) * 0.0
alpha = body.astype(np.float32) * (0.9 + 0.1 * noise((H, W), 6, 140))
save("ZoneSwash", rgb, alpha)

# ---------------- thin red rule under the zone title
H, W = 36, 900
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
u = xx / W
half = 5 * (1 - np.abs(u - 0.5) * 1.6) + noise((H, W), 4, 141) * 0.8
m = (np.abs(yy - 18 - 2 * np.sin(u * 6)) < half) & (u > 0.03) & (u < 0.97)
m &= ~((np.repeat(noise((H, 1), 0.7, 142), W, 1) > 1.0) & (np.abs(u - 0.5) > 0.3))
save("ZoneRule", np.broadcast_to(np.array([120, 22, 30], np.float32), (H, W, 3)).copy(), m.astype(np.float32))
print("ok")
