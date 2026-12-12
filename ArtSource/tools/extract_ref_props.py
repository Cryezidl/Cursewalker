"""Cut the hub props straight out of the reference painting, in their original colours.

Background is whatever non-ink region is connected to a seed point; the black ink
outlines act as walls. Output is upscaled 2x with a smoothed alpha edge.
Usage: extract_ref_props.py <reference.png> <out dir>
"""
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

ref = Image.open(sys.argv[1]).convert("RGB")
OUT = sys.argv[2]
img = np.asarray(ref).astype(np.float32)
H, W = img.shape[:2]
L = img @ np.array([0.299, 0.587, 0.114], np.float32)
INK_T = 64
ink = L < INK_T
barrier = ndimage.binary_dilation(ink, iterations=1)
GROUND = 752  # top of the stone ledge in the reference

PIECES = {
    "House": dict(
        poly=[(0, 300), (30, 272), (280, 160), (372, 146), (560, 140), (560, GROUND), (0, GROUND)],
        seeds=[(500, 300), (540, 700), (450, 180), (520, 520), (470, 650), (548, 745), (325, 310), (370, 375)],
        hero=[(505, 590), (620, 590), (620, 760), (505, 760)],
        jag_left=True),
    "Well": dict(
        poly=[(728, 372), (1190, 372), (1190, GROUND), (728, GROUND)],
        seeds=[(740, 400), (1180, 400), (740, 600), (1180, 600), (1100, 700), (760, 690), (980, 375),
               (1090, 600), (1100, 560), (870, 600), (1015, 590), (900, 620), (1030, 620)],
        hero=[(700, 590), (735, 590), (735, 760), (700, 760)]),
    "Ledge": dict(
        poly=[(1205, 540), (1566, 540), (1566, GROUND + 6), (1205, GROUND + 6)],
        seeds=[(1215, 560), (1560, 545), (1300, 600), (1215, 690), (1480, 620)],
        jag_right=True),
}


def poly_mask(pts):
    im = Image.new("L", (W, H), 0)
    ImageDraw.Draw(im).polygon(pts, fill=255)
    return np.asarray(im) > 127


rng = np.random.default_rng(3)
for name, P in PIECES.items():
    region = poly_mask(P["poly"])
    if "hero" in P:
        region &= ~poly_mask(P["hero"])
    free = region & ~barrier
    lab, n = ndimage.label(free)
    bgl = set()
    for sx, sy in P["seeds"]:
        if lab[sy, sx]:
            bgl.add(lab[sy, sx])
    bg = np.isin(lab, list(bgl)) | ~region
    # The dilated barrier band next to the background is background too, unless it is real ink.
    band = ndimage.binary_dilation(bg, iterations=2) & ~ink
    bg |= band
    prop = ~bg
    # Drop specks (stray embers, isolated brush flecks).
    lab2, n2 = ndimage.label(prop)
    sizes = ndimage.sum(prop, lab2, range(1, n2 + 1))
    keep = np.zeros(n2 + 1, bool)
    keep[1:] = sizes > 400
    prop = keep[lab2]
    # Fill tiny holes.
    holes = ndimage.binary_fill_holes(prop) & ~prop
    hl, hn = ndimage.label(holes)
    hs = ndimage.sum(holes, hl, range(1, hn + 1))
    small = np.zeros(hn + 1, bool)
    small[1:] = hs < 60
    prop |= small[hl]

    rgb = img.copy()
    ys, xs = np.nonzero(prop)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    edge_ink = np.zeros_like(prop)
    if P.get("jag_left") or P.get("jag_right"):
        # Crumbled cut where the painting's frame sliced the prop, inked like a torn edge.
        yy = np.arange(H)
        wob = ndimage.gaussian_filter1d(rng.normal(size=H), 6) * 40 + rng.normal(size=H) * 3
        cut = 10 + np.abs(wob)
        xx = np.arange(W)[None, :]
        if P.get("jag_left"):
            gone = xx < (x0 + cut)[:, None]
        else:
            gone = xx > (x1 - 1 - cut)[:, None]
        prop &= ~gone
        d = ndimage.distance_transform_edt(~gone)
        edge_ink = prop & (d < 5 + 2 * np.abs(ndimage.gaussian_filter1d(rng.normal(size=H), 4))[:, None])
    rgb[edge_ink] = np.array([28, 22, 26], np.float32)

    crop = (slice(y0, y1), slice(x0, x1))
    a = prop[crop].astype(np.float32)
    col = rgb[crop]
    # Bleed prop colours outward so the upscaled edge has no background fringe.
    filled = col.copy()
    idx = ndimage.distance_transform_edt(a < 0.5, return_distances=False, return_indices=True)
    filled = filled[idx[0], idx[1]]
    im = Image.fromarray(filled.clip(0, 255).astype(np.uint8)).resize(((x1 - x0) * 2, (y1 - y0) * 2), Image.LANCZOS)
    am = Image.fromarray((a * 255).astype(np.uint8)).resize(((x1 - x0) * 2, (y1 - y0) * 2), Image.BILINEAR)
    am = np.asarray(am).astype(np.float32) / 255
    am = np.clip((am - 0.5) * 2.2 + 0.5, 0, 1)
    out = np.dstack([np.asarray(im), (am * 255).astype(np.uint8)])
    Image.fromarray(out, "RGBA").save(f"{OUT}/{name}.png")
    print(name, "ref box", (x0, y0, x1, y1), "->", out.shape[1], "x", out.shape[0])
