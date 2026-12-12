"""Cut the front-facing cottage straight out of the hub concept art.

The reference crops the cottage at the left frame edge, so the sprite ends at the
left wall post and the roof overhang gets a torn, inked end instead.
Usage: uv run --with numpy --with pillow --with scipy python extract_ref_cottage.py <reference.png> <out.png>
"""
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

src, dst = sys.argv[1], sys.argv[2]
ref = np.asarray(Image.open(src).convert("RGB")).astype(np.float32)
H, W, _ = ref.shape
SS = 4  # supersampling for a smooth polygon edge

# Outline of the cottage in reference pixels (traced over a grid overlay).
outline = [
    (75, 746), (75, 702), (86, 690), (86, 470),      # left rock, left post
    (14, 462),                                        # underside of the left overhang
    (14, 268), (52, 232), (100, 196), (160, 178),     # top of the left roof slope
    (230, 160), (300, 147), (352, 142), (378, 150),   # ridge
    (392, 200), (404, 284), (440, 335), (468, 372),   # right roof slope
    (500, 418), (527, 458), (528, 565),               # right eave and its hanging shingles
    (402, 565), (402, 746),                           # right post down to the ground
]
mask_img = Image.new("L", (W * SS, H * SS), 0)
ImageDraw.Draw(mask_img).polygon([(x * SS, y * SS) for x, y in outline], fill=255)
alpha = np.asarray(mask_img.resize((W, H), Image.LANCZOS)).astype(np.float32) / 255

lum = ref @ np.array([0.299, 0.587, 0.114], np.float32)

# Sky inside the rough outline: the painted sky leans blue (B > G), while roof
# shingles and plaster are neutral. Flood from outside the outline through
# non-ink, bluish pixels so enclosed plaster and roof strips are never reached.
smooth = ndimage.gaussian_filter(ref, (1.5, 1.5, 0))
bluish = (smooth[..., 2] - smooth[..., 1]) > 2.2
passable = bluish & (ndimage.gaussian_filter(lum, 1.0) > 88)
outside = alpha < 0.5
reach, _ = ndimage.label(passable | outside)
seeds = np.unique(reach[outside & (reach > 0)])
sky = np.isin(reach, seeds) & passable
sky = ndimage.binary_opening(sky, iterations=1)
sky = ndimage.binary_dilation(sky, iterations=1)
alpha = np.minimum(alpha, 1 - ndimage.gaussian_filter(sky.astype(np.float32), 0.8))

# Sky seen through roof holes and slivers along the slopes (roof zone only; the
# mauve bushes at the wall base are bluish too and must stay).
roof_zone = np.zeros((H, W), bool)
roof_zone[:560] = True
holes = roof_zone & passable & ((smooth[..., 2] - smooth[..., 1]) > 3.0)
holes = ndimage.binary_opening(holes, iterations=1)
alpha = np.minimum(alpha, 1 - ndimage.gaussian_filter(holes.astype(np.float32), 0.7))

# The traced top of the left roof slope is a straight line: tear it like the rest.
top = np.full(W, H)
solid = alpha > 0.5
for x in range(W):
    col = np.nonzero(solid[:, x])[0]
    if col.size:
        top[x] = col[0]
xs = np.arange(W)
tear = 4 + np.abs(ndimage.gaussian_filter1d(rng_top := np.random.default_rng(11).normal(0, 9, W), 1.6)) + 5 * (np.sin(xs / 5.3) > 0.55)
torn_top = (np.arange(H)[:, None] < (top + tear)[None, :]) & (xs[None, :] < 245) & (np.arange(H)[:, None] < 300)
alpha = np.where(torn_top, 0, alpha)

# Right of the ridge the roof is pure ink: anything light there is leftover sky.
ridge_right = np.zeros((H, W), bool)
ridge_right[:300, 362:] = True
alpha = np.where(ridge_right & (ndimage.gaussian_filter(lum, 0.8) > 100), 0, alpha)

# Pink sky under the right eave: keep only the dark ink of the hanging shingles.
under_eave = np.zeros((H, W), bool)
under_eave[478:566, 396:529] = True
ink = np.clip((140 - lum) / (140 - 95), 0, 1)
alpha = np.where(under_eave, np.minimum(alpha, ink), alpha)

# Torn end of the left overhang: a jagged edge instead of the frame's straight cut.
rng = np.random.default_rng(3)
ys = np.arange(H)
jag = 22 + ndimage.gaussian_filter1d(rng.normal(0, 14, H), 2.2) + 10 * np.sin(ys / 7.0)
cut = np.arange(W)[None, :] < jag[:, None]
roof_band = (ys[:, None] >= 230) & (ys[:, None] <= 470)
alpha = np.where(cut & roof_band, 0, alpha)

# Ink the torn end: darken a few pixels just inside the new edge.
inside = (alpha > 0.5)
edge = inside & ~ndimage.binary_erosion(inside, iterations=6)
left_zone = np.zeros((H, W), bool)
left_zone[225:475, :70] = True
left_zone[:300, :245] = True  # the torn top of the left slope
rgb = ref.copy()
rgb[edge & left_zone] = rgb[edge & left_zone] * 0.12 + np.array([18, 14, 16]) * 0.88

# Deeper, crisper ink like the reference print: crush near-black, gentle unsharp.
blur = ndimage.gaussian_filter(rgb, (1.2, 1.2, 0))
rgb = np.clip(rgb + (rgb - blur) * 0.6, 0, 255)
l2 = rgb @ np.array([0.299, 0.587, 0.114], np.float32)
dark = np.clip((95 - l2) / 60, 0, 1)[..., None]
rgb = rgb * (1 - dark * 0.55)

out = np.dstack([rgb, alpha * 255]).astype(np.uint8)
ys_, xs_ = np.nonzero(alpha > 0.03)
out = out[ys_.min():ys_.max() + 1, xs_.min():xs_.max() + 1]
Image.fromarray(out, "RGBA").save(dst)
print("cottage", out.shape[1], "x", out.shape[0])
