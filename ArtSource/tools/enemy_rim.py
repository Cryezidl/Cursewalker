"""Thin pale torn rim around enemy sprites so they read against busy ink backgrounds.
Pads every side by P px. Usage: enemy_rim.py <png> [<png> ...] (in place)"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage
P = 6
for path in sys.argv[1:]:
    src = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)
    h, w = src.shape[:2]
    im = np.zeros((h + 2 * P, w + 2 * P, 4), np.float32)
    im[P:P + h, P:P + w] = src
    a = im[..., 3] / 255
    solid = a > 0.4
    r = np.random.default_rng(7)
    n = ndimage.gaussian_filter(r.normal(size=a.shape), 1.5)
    n = (n - n.mean()) / n.std()
    dist = ndimage.distance_transform_edt(~solid)
    rim = (dist > 0) & (dist < 2.6 + 0.9 * n)
    rgb = im[..., :3]
    out_rgb = rgb * a[..., None] + np.array([222, 208, 204], np.float32) * (1 - a[..., None]) * rim[..., None]
    out_a = np.maximum(a, rim * 0.85)
    Image.fromarray(np.dstack([out_rgb, out_a * 255]).clip(0, 255).astype(np.uint8), "RGBA").save(path)
print("ok", len(sys.argv) - 1)
