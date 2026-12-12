"""Deepen and sharpen the black ink of cut-out sprites to match the reference print.
Usage: uv run --with numpy --with pillow --with scipy python ink_pass.py <png>...
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage

for path in sys.argv[1:]:
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)
    rgb, a = im[..., :3], im[..., 3:]
    blur = ndimage.gaussian_filter(rgb, (1.2, 1.2, 0))
    rgb = np.clip(rgb + (rgb - blur) * 0.5, 0, 255)
    lum = rgb @ np.array([0.299, 0.587, 0.114], np.float32)
    dark = np.clip((95 - lum) / 60, 0, 1)[..., None]
    rgb = rgb * (1 - dark * 0.5)
    Image.fromarray(np.dstack([rgb, a]).astype(np.uint8), "RGBA").save(path)
    print("inked", path)
