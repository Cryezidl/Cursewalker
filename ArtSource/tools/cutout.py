"""Cut generated hub art out of its flat background and slice prop sheets.

Usage: uv run --with numpy --with pillow --with scipy python cutout.py <src_dir> <out_dir>
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

SRC = Path(sys.argv[1])
OUT = Path(sys.argv[2])
OUT.mkdir(parents=True, exist_ok=True)


def load(name):
    return np.asarray(Image.open(SRC / name).convert("RGB")).astype(np.float32)


def border_bg(img):
    """Median colour of the outer 6 px frame."""
    b = np.concatenate([img[:6].reshape(-1, 3), img[-6:].reshape(-1, 3),
                        img[:, :6].reshape(-1, 3), img[:, -6:].reshape(-1, 3)])
    return np.median(b, axis=0)


def key_green(img):
    r, g, b = img[..., 0], img[..., 1], img[..., 2]
    spill = g - np.maximum(r, b)
    alpha = 1.0 - np.clip((spill - 25.0) / (110.0 - 25.0), 0, 1)
    out = img.copy()
    out[..., 1] = np.minimum(g, np.maximum(r, b) * 1.02)  # despill
    return out, alpha


def key_distance(img, bg, lo, hi):
    """Alpha from the colour distance to a (per-pixel) background colour."""
    d = np.linalg.norm(img - bg, axis=-1)
    alpha = np.clip((d - lo) / (hi - lo), 0, 1)
    a = np.maximum(alpha, 1e-3)[..., None]
    out = np.clip((img - (1 - a) * bg) / a, 0, 255)  # un-mix the background
    return out, alpha


def fill_small_holes(alpha, max_area):
    """Re-fill transparent specks enclosed by the object (keyed-out highlights)."""
    holes = alpha < 0.5
    lab, n = ndimage.label(holes)
    if n == 0:
        return alpha
    sizes = ndimage.sum(holes, lab, range(1, n + 1))
    edge = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]])))
    fill = np.zeros(n + 1, bool)
    for i, s in enumerate(sizes, 1):
        if s <= max_area and i not in edge:
            fill[i] = True
    a = alpha.copy()
    a[fill[lab]] = 1.0
    return a


def drop_specks(alpha, min_area):
    lab, n = ndimage.label(alpha > 0.1)
    if n == 0:
        return alpha
    sizes = ndimage.sum(alpha > 0.1, lab, range(1, n + 1))
    keep = np.concatenate([[False], sizes >= min_area])
    return alpha * keep[lab]


def save(rgb, alpha, name, crop=True, pad=4):
    a = np.clip(alpha * 255, 0, 255).astype(np.uint8)
    rgba = np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), a])
    if crop:
        ys, xs = np.nonzero(a > 8)
        y0, y1 = max(ys.min() - pad, 0), min(ys.max() + pad + 1, a.shape[0])
        x0, x1 = max(xs.min() - pad, 0), min(xs.max() + pad + 1, a.shape[1])
        rgba = rgba[y0:y1, x0:x1]
    Image.fromarray(rgba, "RGBA").save(OUT / name)
    print(f"{name}: {rgba.shape[1]}x{rgba.shape[0]}")


def slice_sheet(rgb, alpha, names, merge_px=14, min_area=400):
    """Split a sheet into objects; nearby pieces (grass blades) merge into one."""
    solid = ndimage.binary_dilation(alpha > 0.15, iterations=merge_px)
    lab, n = ndimage.label(solid)
    objs = ndimage.find_objects(lab)
    items = []
    for i, sl in enumerate(objs, 1):
        mask = (lab[sl] == i)
        area = (alpha[sl] * mask > 0.15).sum()
        if area < min_area:
            continue
        items.append((sl, mask))
    # reading order: rows by centre y (bucketed), then x
    items.sort(key=lambda it: (round((it[0][0].start + it[0][0].stop) / 2 / 120), it[0][1].start))
    print(f"sheet: {len(items)} objects")
    for (sl, mask), name in zip(items, names):
        save(rgb[sl], alpha[sl] * mask, name)
    for k, (sl, _) in enumerate(items[len(names):]):
        print("  unnamed extra object at", sl)


# Well: neutral light-grey background.
img = load("gen_well.png")
rgb, a = key_distance(img, border_bg(img), 14, 42)
a = drop_specks(fill_small_holes(a, 1500), 200)
save(rgb, a, "Well.png")

# Tree: white-to-mint vertical gradient background -> per-row background colour.
img = load("gen_tree.png")
row_bg = np.median(np.concatenate([img[:, :8], img[:, -8:]], axis=1), axis=1)  # (H,3)
bg = np.repeat(row_bg[:, None, :], img.shape[1], axis=1)
rgb, a = key_distance(img, bg, 30, 120)
a = drop_specks(a, 60)
save(rgb, a, "DeadTree.png")

# Chroma-green images.
for src, dst in [("gen_house.png", "Cottage.png")]:
    rgb, a = key_green(load(src))
    a = drop_specks(fill_small_holes(a, 800), 200)
    save(rgb, a, dst)

rgb, a = key_green(load("gen_ground.png"))
a = drop_specks(a, 40)
save(rgb, a, "GroundStrip.png", crop=False)

rgb, a = key_green(load("gen_props.png"))
a = fill_small_holes(a, 600)
slice_sheet(rgb, a, ["Fence.png", "StoneSteps.png",
                     "RockSmall.png", "RockMedium.png", "RockLarge.png",
                     "Grass1.png", "Grass2.png", "Grass3.png", "Grass4.png", "Grass5.png"])

# Backdrop is used as is (opaque far layer).
Image.open(SRC / "gen_backdrop.png").convert("RGB").save(OUT / "Backdrop.png")
print("Backdrop.png copied")
