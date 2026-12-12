"""Make route obstacles readable against the backdrop: pale torn rim, contact shadow, a bit more contrast.
Pads the frame symmetrically so the centre pivot and the colliders stay where they were.
Usage: obstacle_rim.py <in png> <out png>"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage
src = np.asarray(Image.open(sys.argv[1]).convert("RGBA")).astype(np.float32)
P = 10
h, w = src.shape[:2]
im = np.zeros((h + 2 * P, w + 2 * P, 4), np.float32)
im[P:P + h, P:P + w] = src
a = im[..., 3] / 255
rgb = im[..., :3]
# more contrast inside the shape: darker darks, slightly lighter lights
lum = rgb.mean(-1, keepdims=True)
rgb = np.clip((rgb - 110) * 1.25 + 118, 0, 255)
solid = a > 0.4
r = np.random.default_rng(3)
n = ndimage.gaussian_filter(r.normal(size=a.shape), 2.0)
n = (n - n.mean()) / n.std()
dist = ndimage.distance_transform_edt(~solid)
rim = (dist > 0) & (dist < 4.5 + 1.8 * n)
rim &= ~(ndimage.gaussian_filter(r.normal(size=a.shape), 1.0) > 1.6)  # dry breaks
# soft contact shadow under the base
yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]].astype(np.float32)
cols = np.where(solid.any(0))[0]
x0, x1 = cols.min(), cols.max()
base = a.shape[0] - P - 3
sh = np.clip(1 - (((xx - (x0 + x1) / 2) / ((x1 - x0) / 2 + 12)) ** 2 + ((yy - base) / 7) ** 2), 0, 1) * 0.55
out_rgb = np.zeros_like(rgb)
out_a = np.zeros_like(a)
# shadow
out_rgb[:] = np.array([20, 14, 18], np.float32)
out_a = sh
# rim
rim_col = np.array([226, 214, 210], np.float32)
out_rgb[rim] = rim_col
out_a = np.where(rim, 0.92, out_a)
# original on top
out_rgb = out_rgb * (1 - a[..., None]) + rgb * a[..., None]
out_a = np.maximum(out_a, a)
Image.fromarray(np.dstack([out_rgb, out_a * 255]).clip(0, 255).astype(np.uint8), "RGBA").save(sys.argv[2])
print("ok", out_a.shape)
