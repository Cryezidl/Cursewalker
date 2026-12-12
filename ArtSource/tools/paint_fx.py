"""White, tintable brush-ink FX sprites: splashes, drops, stains, a rising ink column, ember, glow."""
import math, os, sys
import numpy as np
from PIL import Image
from scipy import ndimage
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)

def noise(shape, s, seed):
    n = ndimage.gaussian_filter(np.random.default_rng(seed).normal(size=shape).astype(np.float32), s)
    return (n - n.mean()) / (n.std() + 1e-6)

def save(name, a, shade=None):
    a = np.clip(a, 0, 1)
    v = np.full(a.shape, 255.0) if shade is None else 255 * np.clip(shade, 0, 1)
    Image.fromarray(np.dstack([v, v, v, a * 255]).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + ".png"))

def splash(seed, S=256):
    """Directional splash: a blot thrown toward +x with spikes and satellite drops."""
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    cx, cy = S * 0.36, S * 0.5
    ang = np.arctan2(yy - cy, xx - cx)
    d = np.hypot(xx - cx, yy - cy)
    rad = S * 0.16 * (1 + 0.25 * np.cos(ang))  # pushed toward +x
    spikes = np.zeros_like(d)
    for k in range(r.integers(9, 14)):
        a0 = r.normal(0, 0.9)
        L = S * r.uniform(0.12, 0.42) * (1.2 if abs(a0) < 0.6 else 0.7)
        w = r.uniform(0.05, 0.12)
        spikes = np.maximum(spikes, np.clip(1 - np.abs(np.angle(np.exp(1j * (ang - a0)))) / w, 0, 1) * L)
    edge = rad + spikes * np.clip(1 - d / (rad + spikes + 1e-3), 0, 1) ** 0 + noise((S, S), 2, seed) * 3
    a = (d < edge).astype(np.float32)
    for k in range(r.integers(8, 14)):
        a0 = r.normal(0, 0.7); dist = S * r.uniform(0.25, 0.47); rr = r.uniform(2, 7)
        px, py = cx + math.cos(a0) * dist, cy + math.sin(a0) * dist
        a = np.maximum(a, ((xx - px) ** 2 + (yy - py) ** 2 < rr ** 2).astype(np.float32))
    a = ndimage.gaussian_filter(a, 0.7)
    shade = 0.82 + 0.18 * np.clip(noise((S, S), 6, seed + 1), -1, 1)
    return a, shade

for i in range(3):
    a, sh = splash(10 + i); save(f"FxSplash_{i}", a, sh)
S = 48
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
for i in range(2):
    d = np.hypot(xx - 24, (yy - 24) * (1.0 + 0.3 * i)) + noise((S, S), 1.5, 30 + i) * 1.8
    save(f"FxDrop_{i}", ndimage.gaussian_filter((d < 15).astype(np.float32), 0.6))
H, W = 64, 192
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
d = np.hypot((xx - 96) / 90, (yy - 32) / 20) + noise((H, W), 3, 40) * 0.12
save("FxStain", ndimage.gaussian_filter((d < 0.8).astype(np.float32), 0.8) * (0.85 + 0.15 * noise((H, W), 5, 41).clip(-1, 1)))
# rising ink column (covers the hero, dissolves upward)
H, W = 512, 256
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
v = yy / H
width = 0.17 + 0.12 * v + 0.04 * noise((H, W), 18, 50)
body = np.abs(xx / W - 0.5) < width
wisps = noise((H, W), 9, 51) + noise((H, W), 2.5, 52) * 0.4
a = body * np.clip(0.6 + wisps * 0.5, 0, 1)
a *= np.clip((v - 0.02) / 0.35, 0, 1) ** 0.7  # thins out toward the top
a = ndimage.gaussian_filter(a.astype(np.float32), 1.0)
save("FxColumn", a, 0.85 + 0.15 * noise((H, W), 8, 53).clip(-1, 1))
# ember and soft glow
S = 32
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
d = np.hypot(xx - 16, yy - 16) / 16
save("FxEmber", np.clip(1 - d, 0, 1) ** 1.6)
S = 128
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
d = np.hypot(xx - 64, yy - 64) / 64
save("FxGlow", np.clip(1 - d, 0, 1) ** 2.2)
print("ok")
