"""Shared palette and helpers for the hub pixel art (32 art px per world unit)."""
import numpy as np
from PIL import Image

PPU = 32          # art pixels per world unit (matches the hero and enemies)
UPSCALE = 8       # exported PNGs are nearest-upscaled, imported at PPU * UPSCALE

# Palette taken from the concept art: ink, mauve greys, bone plaster, timber, ember red.
HEX = {
    "ink": "17121a", "ink2": "2a2129", "shadow": "3b2f38", "deep": "4c3d47",
    "mauve": "5f4d58", "dusk": "76626c", "haze": "8e7a82", "mist": "a8949a",
    "fog": "bfadb0", "bone": "d6c7c4", "paper": "e6dad5",
    "wood0": "2e2423", "wood1": "4a3b38", "wood2": "66544e", "wood3": "86726a",
    "stone0": "3d3438", "stone1": "5e5257", "stone2": "8a7d80", "stone3": "b3a6a6", "stone4": "cfc3c0",
    "plaster0": "9c8b89", "plaster1": "c2b2ae", "plaster2": "ddd0cb",
    "grass0": "1f1a1f", "grass1": "362c33",
    "red0": "5c1f26", "red1": "8f2a33", "red2": "c0413f", "ember": "ff5a4f",
}
C = {k: np.array([int(v[i:i + 2], 16) for i in (0, 2, 4)] + [255], np.uint8) for k, v in HEX.items()}


def canvas(w, h):
    return np.zeros((h, w, 4), np.uint8)


def rect(img, x0, y0, x1, y1, col):
    """Fill [x0,x1) x [y0,y1) (clipped)."""
    h, w = img.shape[:2]
    x0, x1 = max(0, x0), min(w, x1)
    y0, y1 = max(0, y0), min(h, y1)
    if x0 < x1 and y0 < y1:
        img[y0:y1, x0:x1] = C[col] if isinstance(col, str) else col


def px(img, x, y, col):
    h, w = img.shape[:2]
    if 0 <= x < w and 0 <= y < h:
        img[y, x] = C[col] if isinstance(col, str) else col


def line(img, x0, y0, x1, y1, col, width=1):
    n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
    for t in np.linspace(0, 1, n):
        x, y = round(x0 + (x1 - x0) * t), round(y0 + (y1 - y0) * t)
        for dx in range(width):
            for dy in range(width):
                px(img, x + dx - width // 2, y + dy - width // 2, col)


def outline(img, col="ink"):
    """1 px outline around every opaque shape (4-neighbourhood, outside only)."""
    a = img[..., 3] > 0
    grown = a.copy()
    grown[1:] |= a[:-1]; grown[:-1] |= a[1:]; grown[:, 1:] |= a[:, :-1]; grown[:, :-1] |= a[:, 1:]
    ring = grown & ~a
    img[ring] = C[col]
    return img


def pad(img, left=1, right=1, top=1, bottom=0):
    h, w = img.shape[:2]
    out = canvas(w + left + right, h + top + bottom)
    out[top:top + h, left:left + w] = img
    return out


def save(img, path, upscale=UPSCALE):
    im = Image.fromarray(img, "RGBA")
    if upscale > 1:
        im = im.resize((im.width * upscale, im.height * upscale), Image.NEAREST)
    im.save(path)


def palette_image():
    keys = list(HEX)
    pal = Image.new("P", (1, 1))
    flat = []
    for k in keys:
        flat += list(C[k][:3])
    flat += [0, 0, 0] * (256 - len(keys))
    pal.putpalette(flat)
    return pal


def quantize(rgb_image):
    """Snap an RGB PIL image to the hub palette (no dithering)."""
    return rgb_image.convert("RGB").quantize(palette=palette_image(), dither=Image.Dither.NONE).convert("RGB")
