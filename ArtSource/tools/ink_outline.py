"""Brush-ink outlines for a Blender prop render.

Takes the flat colour render and an ID render (one flat colour per object), finds
every boundary between objects and around the silhouette, and paints thick black
ink of varying width along them, plus a little dry-brush texture.
Usage: uv run --with numpy --with pillow --with scipy python ink_outline.py color.png id.png out.png [width]
"""
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

color = np.asarray(Image.open(sys.argv[1]).convert("RGBA")).astype(np.float32)
ids = np.asarray(Image.open(sys.argv[2]).convert("RGBA")).astype(np.float32)
width = float(sys.argv[4]) if len(sys.argv) > 4 else 4.5
INK = np.array([22, 17, 21], np.float32)
h, w = color.shape[:2]
rng = np.random.default_rng(4)

alpha = color[..., 3] / 255
solid = alpha > 0.5
# Object boundaries: where the ID colour changes between neighbours.
idc = ids[..., :3]
diff = np.zeros((h, w), bool)
for dy, dx in ((0, 1), (1, 0), (1, 1), (1, -1)):
    a = idc[max(0, dy):h, max(0, dx):w + min(0, dx)]
    b = idc[0:h - dy, max(0, -dx):w - max(0, dx)]
    d = np.abs(a - b).sum(-1) > 40
    diff[max(0, dy):h, max(0, dx):w + min(0, dx)] |= d
diff &= solid
sil = solid & ~ndimage.binary_erosion(solid)
edges = diff | sil

# Variable brush width: smooth noise modulates the radius along the strokes.
n = ndimage.gaussian_filter(rng.normal(size=(h, w)), 18)
n = (n - n.mean()) / n.std()
radius = np.clip(width + 1.8 * n, width * 0.45, width * 1.8)
dist = ndimage.distance_transform_edt(~edges)
ink = dist <= radius
# Outer silhouette line straddles the edge: grow the alpha where ink reaches outside.
out_alpha = np.maximum(alpha, ink.astype(np.float32))

rgb = color[..., :3].copy()
rgb[ink] = INK
# Dry brush: sparse dark streaks hugging the inked edges.
near = (dist > radius) & (dist < radius + 5) & solid
streak = ndimage.gaussian_filter(rng.normal(size=(h, w)), (0.6, 3.5)) > 0.55
rgb[near & streak] = rgb[near & streak] * 0.35 + INK * 0.65

# Soft anti-aliased edge for the ink mask.
soft = np.clip(radius + 0.7 - dist, 0, 1)
rgb = rgb * (1 - soft[..., None] * (~ink)[..., None]) + INK * (soft[..., None] * (~ink)[..., None])
out_alpha = np.maximum(out_alpha, soft)

out = np.dstack([np.clip(rgb, 0, 255), out_alpha * 255]).astype(np.uint8)
ys, xs = np.nonzero(out[..., 3] > 10)
out = out[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
Image.fromarray(out, "RGBA").save(sys.argv[3])
print("inked", out.shape[1], "x", out.shape[0])
