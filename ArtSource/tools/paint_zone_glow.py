"""Camera-filling mood layers tinted per zone in Unity: horizon fire glow and a dark vignette."""
import os, sys
import numpy as np
from PIL import Image
from scipy import ndimage
OUT = sys.argv[1]
H, W = 288, 512
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
def noise(s, seed):
    n = ndimage.gaussian_filter(np.random.default_rng(seed).normal(size=(H, W)).astype(np.float32), s)
    return (n - n.mean()) / n.std()
v = yy / H
glow = np.exp(-((v - 0.72) / 0.2) ** 2) + 0.35 * np.clip(v - 0.72, 0, 1) / 0.28
smoke = noise(14, 1) * 0.25 + noise(4, 2) * 0.08
streak = ndimage.gaussian_filter1d(noise(2, 3), 30, axis=1) * 0.15
a = np.clip(glow * (1 + smoke + streak), 0, 1)
Image.fromarray(np.dstack([np.full((H, W, 3), 255, np.float32), a * 255]).astype(np.uint8), "RGBA").save(os.path.join(OUT, "HorizonGlow.png"))
d = np.hypot((xx / W - 0.5) * 1.6, (v - 0.55) * 1.5)
a = np.clip(d - 0.25, 0, 1) ** 1.3 * 1.6 + np.clip(0.35 - v, 0, 1) * 1.2 + noise(18, 4) * 0.06
a = np.clip(a, 0, 1)
Image.fromarray(np.dstack([np.full((H, W, 3), 255, np.float32), a * 255]).astype(np.uint8), "RGBA").save(os.path.join(OUT, "ZoneDark.png"))
print("ok")
