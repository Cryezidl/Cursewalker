"""Turn the painted cut-outs into pixel art at the hero's density (32 px/unit).

Downscale with area averaging, snap alpha hard, quantise everything to one shared
palette built from all the sprites, then crush dark ink and add a 1 px ink outline.
Usage: uv run --with numpy --with pillow --with scipy python pixelize.py <src_dir> <out_dir> name:height_px ...
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

src, out = Path(sys.argv[1]), Path(sys.argv[2])
out.mkdir(parents=True, exist_ok=True)
specs = [a.split(":") for a in sys.argv[3:]]
INK = np.array([23, 18, 26], np.uint8)


def shrink(name, height):
    im = Image.open(src / f"{name}.png").convert("RGBA")
    a = np.asarray(im).astype(np.float32)
    rgb = a[..., :3] * (a[..., 3:] / 255)               # premultiply so edges don't go grey
    k = height / im.height
    w = max(1, round(im.width * k))
    pm = Image.fromarray(np.dstack([rgb, a[..., 3:]]).astype(np.uint8), "RGBA").resize((w, height), Image.BOX)
    s = np.asarray(pm).astype(np.float32)
    alpha = s[..., 3]
    col = s[..., :3] / np.maximum(alpha[..., None] / 255, 1e-3)
    solid = alpha > 110
    return np.clip(col, 0, 255), solid


smalls = {n: shrink(n, int(h)) for n, h in specs}

# One shared palette from every opaque pixel of every sprite.
pool = np.concatenate([c[m] for c, m in smalls.values()]).astype(np.uint8)
pool_img = Image.fromarray(pool[None, :, :], "RGB")
pal = pool_img.quantize(colors=30, method=Image.Quantize.MEDIANCUT)

for name, (col, solid) in smalls.items():
    q = Image.fromarray(col.astype(np.uint8), "RGB").quantize(palette=pal, dither=Image.Dither.NONE).convert("RGB")
    rgb = np.asarray(q).copy()
    lum = rgb @ np.array([0.299, 0.587, 0.114])
    rgb[lum < 62] = INK                                # crush ink to one black
    solid = ndimage.binary_opening(solid, iterations=1) | (solid & (lum < 62))
    lab, n = ndimage.label(solid)                       # drop specks
    if n:
        sizes = ndimage.sum(solid, lab, range(1, n + 1))
        solid &= np.concatenate([[False], sizes >= 4])[lab]
    ring = ndimage.binary_dilation(solid, structure=[[0, 1, 0], [1, 1, 1], [0, 1, 0]]) & ~solid
    ring[-1] = False                                    # keep the ground contact row flat
    img = np.zeros(rgb.shape[:2] + (4,), np.uint8)
    img[solid, :3] = rgb[solid]
    img[solid, 3] = 255
    img[ring, :3] = INK
    img[ring, 3] = 255
    # Trim transparent rows/cols; the last opaque row is the ground contact.
    ys, xs = np.nonzero(img[..., 3])
    img = img[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    Image.fromarray(img, "RGBA").resize((img.shape[1] * 8, img.shape[0] * 8), Image.NEAREST).save(out / f"{name}.png")
    print(name, img.shape[1], "x", img.shape[0])
