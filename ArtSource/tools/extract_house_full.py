"""Complete front-facing house cut from the hub reference.

The painting's frame slices the house's left side, so the cut follows the left post
(which becomes the house corner) and ends the big roof slab with a torn edge
perpendicular to the slope. Background is removed by flood from seeds; the new cut
edges get a brush-ink outline.
Usage: extract_house_full.py <reference.png> <out.png>
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

img = np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(np.float32)
H, W = img.shape[:2]
L = img @ np.array([0.299, 0.587, 0.114], np.float32)
ink = L < 64
barrier = ndimage.binary_dilation(ink, iterations=1)
GROUND = 752
rng = np.random.default_rng(12)


def jag_line(p0, p1, amp, step, notch=0.0):
    pts = []
    L_ = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
    n = max(2, int(L_ / step))
    nx, ny = -(p1[1] - p0[1]) / L_, (p1[0] - p0[0]) / L_
    for i in range(n + 1):
        t = i / n
        d = rng.normal() * amp
        if notch and 0 < i < n and rng.random() < notch:
            d += rng.choice([-1, 1]) * amp * rng.uniform(2, 3.5)
        pts.append((p0[0] + (p1[0] - p0[0]) * t + nx * d, p0[1] + (p1[1] - p0[1]) * t + ny * d))
    return pts


# Torn end of the roof slab: from its top edge (20,281) to its underside (74,411).
torn = jag_line((20, 281), (74, 411), 5, 7, notch=0.35)
cut_poly = ([(20, 281), (30, 272), (280, 160), (372, 146), (560, 140), (560, GROUND), (72, GROUND), (72, 690),
             (79, 660), (79, 418)] + torn[::-1])
im = Image.new("L", (W, H), 0)
ImageDraw.Draw(im).polygon(cut_poly, fill=255)
region = np.asarray(im) > 127
hero = Image.new("L", (W, H), 0)
ImageDraw.Draw(hero).polygon([(505, 590), (620, 590), (620, 760), (505, 760)], fill=255)
region &= ~(np.asarray(hero) > 127)

free = region & ~barrier
lab, _ = ndimage.label(free)
seeds = [(500, 300), (540, 700), (450, 180), (520, 520), (470, 650), (548, 745), (325, 310), (370, 375)]
bg = np.isin(lab, [lab[y, x] for x, y in seeds if lab[y, x]]) | ~region
bg |= ndimage.binary_dilation(bg, iterations=2) & ~ink & region
prop = ~bg
lab2, n2 = ndimage.label(prop)
sizes = ndimage.sum(prop, lab2, range(1, n2 + 1))
prop = np.isin(lab2, 1 + np.nonzero(sizes > 400)[0])

# Ink the artificial cut edges (left corner and torn slab end).
cutmask = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(cutmask)
d.line(torn, fill=255, width=1)
d.line([(79, 418), (79, 660), (72, 690), (72, GROUND)], fill=255, width=1)
cut = np.asarray(cutmask) > 127
dist = ndimage.distance_transform_edt(~cut)
wid = 3.2 + 1.6 * np.abs(ndimage.gaussian_filter(rng.normal(size=(H, W)), 3)) * 3
rgb = img.copy()
edge = prop & (dist < wid)
rgb[edge] = np.array([26, 20, 24], np.float32)
ys, xs = np.nonzero(prop)
y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
a = prop[y0:y1, x0:x1].astype(np.float32)
col = rgb[y0:y1, x0:x1]
idx = ndimage.distance_transform_edt(a < 0.5, return_distances=False, return_indices=True)
col = col[idx[0], idx[1]]
S = 2
c_im = Image.fromarray(col.clip(0, 255).astype(np.uint8)).resize(((x1 - x0) * S, (y1 - y0) * S), Image.LANCZOS)
a_im = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).resize(((x1 - x0) * S, (y1 - y0) * S), Image.BILINEAR)) / 255
a_im = np.clip((a_im - 0.5) * 2.2 + 0.5, 0, 1)
Image.fromarray(np.dstack([np.asarray(c_im), (a_im * 255).astype(np.uint8)]), "RGBA").save(sys.argv[2])
print("house box", (x0, y0, x1, y1), "size", (x1 - x0) * S, (y1 - y0) * S)
