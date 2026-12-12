"""Extend the reference house to the left, past the painting's frame, from its own pixels.

1. Cut the house from the reference (background flood, no frame trimming).
2. Continue the big roof slab down-left by copying its last stretch along the slope.
3. Add a corner post (copy of the left post) and close the wall.
4. Finish the slab with a torn, inked end.
Usage: build_full_house.py <reference.png> <out.png>
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

ref = np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(np.float32)
H, W = ref.shape[:2]
L = ref @ np.array([0.299, 0.587, 0.114], np.float32)
ink = L < 64
barrier = ndimage.binary_dilation(ink, iterations=1)
GROUND = 752
INK = np.array([26, 20, 24], np.float32)
rng = np.random.default_rng(5)


def poly(pts, w=W, h=H):
    im = Image.new("L", (w, h), 0)
    ImageDraw.Draw(im).polygon(pts, fill=255)
    return np.asarray(im) > 127


# ---- 1. cut the house (same seeds as extract_ref_props, no frame trim)
region = poly([(0, 300), (30, 272), (280, 160), (372, 146), (560, 140), (560, GROUND), (0, GROUND)])
region &= ~poly([(505, 590), (620, 590), (620, 760), (505, 760)])
free = region & ~barrier
lab, _ = ndimage.label(free)
seeds = [(500, 300), (540, 700), (450, 180), (520, 520), (470, 650), (548, 745), (325, 310), (370, 375)]
bg = np.isin(lab, [lab[y, x] for x, y in seeds if lab[y, x]]) | ~region
bg |= ndimage.binary_dilation(bg, iterations=2) & ~ink & region
house = ~bg
lab2, n2 = ndimage.label(house)
sizes = ndimage.sum(house, lab2, range(1, n2 + 1))
house = np.isin(lab2, 1 + np.nonzero(sizes > 400)[0])

# ---- canvas with room on the left
PAD = 190
CW = W + PAD
rgb = np.zeros((H, CW, 3), np.float32)
alpha = np.zeros((H, CW), np.float32)
rgb[:, PAD:] = ref
alpha[:, PAD:] = house


def paste(src_rgb, src_a, dx, dy, mask, fade_from=None, fade_to=None):
    """Paste canvas pixels shifted by (dx, dy) where mask is set; crossfade over destination
    x in [fade_from, fade_to] (reference coords) so the seam disappears."""
    a = src_a * mask
    sh_a = ndimage.shift(a, (dy, dx), order=0)
    sh_rgb = np.stack([ndimage.shift(src_rgb[..., k], (dy, dx), order=0) for k in range(3)], -1)
    w = (sh_a > 0.5).astype(np.float32)
    if fade_from is not None:
        # hard but ragged seam: irregular boundaries vanish in brush texture, blends ghost
        wob = ndimage.gaussian_filter1d(rng.normal(size=H), 7) * 40
        seam = (fade_from + fade_to) / 2 + wob[:, None]
        ramp = (xx < seam).astype(np.float32)
        ramp = np.broadcast_to(ramp, w.shape)
        w = w * np.where(alpha > 0.5, ramp, 1.0)
    rgb[:] = rgb * (1 - w[..., None]) + sh_rgb * w[..., None]
    alpha[:] = np.maximum(alpha, w)


xx = np.arange(CW)[None, :] - PAD
yy = np.arange(H)[:, None]
SL = 0.45
top = 288 - SL * xx
bot = 441 - 0.52 * xx + 26
# ---- 2. continue the slab down-left, one plank-length at a time, crossfading each seam
for k in (1, 2):
    band = ((yy > top - 16) & (yy < bot + 4) & (xx >= 0) & (xx < 160) & (alpha > 0.5)).astype(np.float32)
    dx, dy = -118 * k, int(round(SL * 118 * k))
    lo = 160 - 118 * k
    paste(rgb.copy(), alpha.copy(), dx, dy, band, fade_from=lo - 40, fade_to=lo)
    top = np.minimum(top, 288 - SL * xx)

# ---- 3. extend the wall: plaster from the window bay's plain left strip, then a corner post
wall = ((xx >= 128) & (xx <= 172) & (yy >= 470) & (yy <= GROUND) & (alpha > 0.5)).astype(np.float32)
paste(rgb.copy(), alpha.copy(), -150, 0, wall, fade_from=0, fade_to=22)
post = ((xx >= 78) & (xx <= 132) & (yy >= 455) & (yy <= GROUND) & (alpha > 0.5)).astype(np.float32)
paste(rgb.copy(), alpha.copy(), -150, 0, post)
rock = ((xx >= 75) & (xx <= 178) & (yy >= 688) & (yy <= GROUND) & (alpha > 0.5)).astype(np.float32)
paste(rgb.copy(), alpha.copy(), -150, 0, rock)

# ---- 4. torn slab end, perpendicular to the slope, with ink
end_x = -150
p0 = (end_x + PAD, 283 - 0.37 * end_x - 6)
p1 = (end_x + 58 + PAD, 441 - 0.52 * (end_x + 58) + 22)
pts = []
n = 16
for i in range(n + 1):
    t = i / n
    d = rng.normal() * 4 + (rng.random() < 0.3) * rng.choice([-1, 1]) * rng.uniform(8, 16)
    pts.append((p0[0] + (p1[0] - p0[0]) * t + d, p0[1] + (p1[1] - p0[1]) * t))
keep = poly(pts + [(CW, H), (CW, 0)], CW, H) if False else None
cut = poly([(0, 0)] + pts + [(0, H)], CW, H)
alpha[cut] = 0
line = Image.new("L", (CW, H), 0)
ImageDraw.Draw(line).line(pts, fill=255, width=1)
dist = ndimage.distance_transform_edt(~(np.asarray(line) > 127))
wid = 3.5 + 2.5 * np.abs(ndimage.gaussian_filter(rng.normal(size=(H, CW)), 3)) * 3
edge = (alpha > 0.5) & (dist < wid)
rgb[edge] = INK
# hand-drawn outer outline along the new left side: wobble the silhouette, then ink it
solid = alpha > 0.5
zone = (xx < 10) & (yy > 300)
wob = ndimage.gaussian_filter1d(rng.normal(size=H), 5) * 3.5
for y in range(300, H):
    row = solid[y] & zone[y if zone.shape[0] > 1 else 0]
    xs_ = np.nonzero(row)[0]
    if len(xs_) == 0:
        continue
    x_left = xs_.min()
    cut_to = int(round(x_left + 2 + wob[y]))
    if cut_to > x_left:
        alpha[y, x_left:cut_to] = 0
solid = alpha > 0.5
outline = solid & ~ndimage.binary_erosion(solid, iterations=1)
dist_o = ndimage.distance_transform_edt(~outline)
w_o = 3.0 + 2.0 * np.clip(ndimage.gaussian_filter(rng.normal(size=(H, CW)), 6) * 6, -1, 1)
side = solid & (dist_o < w_o) & (xx < 0) & (yy > 300)
rgb[side] = INK

# ---- crop, 2x upscale with clean alpha
a = alpha > 0.5
lab3, n3 = ndimage.label(a)
sizes = ndimage.sum(a, lab3, range(1, n3 + 1))
a = np.isin(lab3, 1 + np.nonzero(sizes > 300)[0])
ys, xs = np.nonzero(a)
y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
af = a[y0:y1, x0:x1].astype(np.float32)
col = rgb[y0:y1, x0:x1]
idx = ndimage.distance_transform_edt(af < 0.5, return_distances=False, return_indices=True)
col = col[idx[0], idx[1]]
S = 2
c_im = Image.fromarray(col.clip(0, 255).astype(np.uint8)).resize(((x1 - x0) * S, (y1 - y0) * S), Image.LANCZOS)
a_im = np.asarray(Image.fromarray((af * 255).astype(np.uint8)).resize(((x1 - x0) * S, (y1 - y0) * S), Image.BILINEAR)) / 255
a_im = np.clip((a_im - 0.5) * 2.2 + 0.5, 0, 1)
Image.fromarray(np.dstack([np.asarray(c_im), (a_im * 255).astype(np.uint8)]), "RGBA").save(sys.argv[2])
print("size", (x1 - x0) * S, (y1 - y0) * S, "ref x range", x0 - PAD, x1 - PAD)
