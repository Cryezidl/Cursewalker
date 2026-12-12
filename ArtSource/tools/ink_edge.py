"""Readable-but-in-style edges: a dry dark ink contour (no pale sticker rim), punchier values,
optional contact shadow. Pads every side by P px so centred/known pivots can be re-derived.
Usage: ink_edge.py <P> <shadow 0/1> <in png> <out png> [<in> <out> ...]"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage
P = int(sys.argv[1]); shadow = sys.argv[2] == "1"
args = sys.argv[3:]
for k in range(0, len(args), 2):
    src = np.asarray(Image.open(args[k]).convert("RGBA")).astype(np.float32)
    h, w = src.shape[:2]
    im = np.zeros((h + 2 * P, w + 2 * P, 4), np.float32)
    im[P:P + h, P:P + w] = src
    a = im[..., 3] / 255
    rgb = im[..., :3]
    # values: deepen darks, keep a little light in the lights (foreground punch)
    rgb = np.clip((rgb - 100) * 1.3 + 98, 0, 255)
    solid = a > 0.35
    r = np.random.default_rng(11 + k)
    n = ndimage.gaussian_filter(r.normal(size=a.shape), 1.6)
    n = (n - n.mean()) / n.std()
    # darken the inner edge band a touch (brush pressure at the contour)
    din = ndimage.distance_transform_edt(solid)
    band = np.clip(1 - din / (5 + 1.5 * n), 0, 1) * solid
    ink = np.array([16, 11, 14], np.float32)
    rgb = rgb * (1 - 0.55 * band[..., None]) + ink * 0.55 * band[..., None]
    # outer dry contour, broken in places
    dout = ndimage.distance_transform_edt(~solid)
    edge = np.clip((2.2 + 1.0 * n) - dout + 1, 0, 1) * (dout > 0)
    edge *= ~(ndimage.gaussian_filter(r.normal(size=a.shape), 1.2) > 1.5)
    out_rgb = np.zeros_like(rgb); out_rgb[:] = ink
    out_a = edge * 0.95
    if shadow:
        yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]].astype(np.float32)
        cols = np.where(solid.any(0))[0]
        x0, x1 = cols.min(), cols.max()
        base = a.shape[0] - P - 3
        sh = np.clip(1 - (((xx - (x0 + x1) / 2) / ((x1 - x0) / 2 + 14)) ** 2 + ((yy - base) / 8) ** 2), 0, 1) * 0.6
        out_a = np.maximum(out_a, sh)
    out_rgb = out_rgb * (1 - a[..., None]) + rgb * a[..., None]
    out_a = np.maximum(out_a, a)
    Image.fromarray(np.dstack([out_rgb, out_a * 255]).clip(0, 255).astype(np.uint8), "RGBA").save(args[k + 1])
print("ok", len(args) // 2)
