"""Hand-built pixel art for the hub (32 px per unit, light from the top left).

Every prop's bottom row is its ground contact, so with a bottom pivot it sits
exactly on the stone ledge. Run: uv run --with numpy --with pillow --with scipy python draw_hub_pixels.py <out_dir>
"""
import sys
from pathlib import Path

import numpy as np
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
from pixel_common import C, canvas, rect, px, line, outline, pad, save  # noqa: E402

OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(".")
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(1234)


def jitter(n, amp, smooth=1.5, seed=None):
    r = np.random.default_rng(seed) if seed is not None else rng
    return np.round(ndimage.gaussian_filter1d(r.normal(0, amp, n), smooth, mode="wrap")).astype(int)


# --------------------------------------------------------------------------- helpers
def noise2(w, h, scale, seed, wrap_x=False):
    r = np.random.default_rng(seed)
    n = r.normal(size=(h, w))
    mode = ("wrap" if wrap_x else "reflect")
    n = ndimage.gaussian_filter(n, scale, mode=["reflect", mode])
    return (n - n.mean()) / (n.std() + 1e-6)


def paint(img, mask, col):
    img[mask] = C[col]


# --------------------------------------------------------------------------- ground
def ground_tile(w=128, h=84):
    """Tileable stone ledge + fractured cliff. Row 0 is the walkable surface."""
    img = canvas(w, h)
    yy, xx = np.mgrid[:h, :w]
    n1 = noise2(w, h, 2.0, 11, wrap_x=True)
    n2 = noise2(w, h, 6.0, 12, wrap_x=True)
    # Cliff: tone by depth + large-scale noise, then fractured by diagonal ink cracks.
    depth = (yy - 7) / (h - 7) + 0.18 * n2
    tones = ["stone2", "stone1", "stone0", "shadow", "ink2", "ink"]
    for i, t in enumerate(tones):
        lo = -9 if i == 0 else [0.0, 0.12, 0.34, 0.58, 0.78, 0.92][i]
        hi = [0.12, 0.34, 0.58, 0.78, 0.92, 9][i]
        paint(img, (yy >= 6) & (depth >= lo) & (depth < hi), t)
    # Fractures: random walks going down, slanted, ink; lit pixel on their left.
    for k in range(16):
        x = float(rng.integers(0, w)); y = 6
        slant = rng.choice([-0.45, 0.35, 0.6, -0.25])
        ln = int(rng.integers(12, 70))
        for step in range(ln):
            xi = int(round(x)) % w
            px(img, xi, y, "ink")
            if y < 40 and step % 2 == 0:
                px(img, (xi - 1) % w, y, "stone2" if y < 22 else "stone1")
            y += 1
            x += slant + rng.normal(0, 0.35)
            if y >= h:
                break
            if rng.random() < 0.06:  # branch sideways
                bx = xi
                for j in range(int(rng.integers(3, 9))):
                    bx += 1 if slant < 0 else -1
                    px(img, bx % w, y + j // 3, "ink")
    # Dry-brush streaks and speckle.
    paint(img, (yy >= 8) & (n1 > 2.1), "ink")
    paint(img, (yy >= 8) & (yy < 34) & (n1 < -2.2), "stone3")
    # Slab course: uneven pale slabs, ink joints, chipped lip.
    x = 0
    while x < w:
        sw = int(rng.integers(9, 22))
        lift = int(rng.integers(0, 2))
        tone = rng.choice(["stone4", "stone3", "stone3", "plaster1"])
        for xi in range(x, min(x + sw, w)):
            for y in range(1 + lift, 6):
                c = tone if y < 3 + lift else ("stone3" if tone == "stone4" else "stone2")
                if y == 5:
                    c = "stone1"
                px(img, xi, y, c)
            px(img, xi, lift, "ink")
            if lift:
                px(img, xi, 0, (0, 0, 0, 0) and "ink")
        for y in range(0, 6):
            px(img, x, y, "ink")
        if rng.random() < 0.5:  # crack inside the slab
            cx = x + sw // 2
            for y in range(1 + lift, 5):
                px(img, cx + (y % 2), y, "stone1")
        x += sw
    lip = jitter(w, 0.9, 1.0, seed=5)
    for xi in range(w):
        for y in range(6, 7 + max(0, lip[xi])):
            px(img, xi, y, "ink")
    # Raised slabs leave the row-0 pixel empty on lowered ones: keep surface solid ink.
    rect(img, 0, 0, w, 1, "ink")
    return img


# --------------------------------------------------------------------------- shared props parts
def timber_v(img, x, y0, y1, wdt=5):
    rect(img, x, y0, x + wdt, y1, "wood1")
    rect(img, x, y0, x + 1, y1, "wood2")
    rect(img, x + wdt - 2, y0, x + wdt, y1, "wood0")
    for y in range(y0, y1):  # dry-brush grain
        if rng.random() < 0.35:
            px(img, x + int(rng.integers(1, wdt - 1)), y, "ink2")
        if rng.random() < 0.08:
            px(img, x + 1, y, "wood3")


def timber_h(img, x0, x1, y, hgt=5):
    rect(img, x0, y, x1, y + hgt, "wood1")
    rect(img, x0, y, x1, y + 1, "wood2")
    rect(img, x0, y + hgt - 2, x1, y + hgt, "wood0")
    for x in range(x0, x1):
        if rng.random() < 0.35:
            px(img, x, y + int(rng.integers(1, hgt - 1)), "ink2")
        if rng.random() < 0.06:
            px(img, x, y + 1, "wood3")
    for xe in (x0, x1 - 1):  # ragged, splintered ends
        px(img, xe, y + int(rng.integers(0, hgt)), (0, 0, 0, 0))


def ragged_roof(img, cx, peak_y, half_w, slope, thick, seed):
    """Two slopes of long torn planks with ink gaps and dangling broken ends."""
    r = np.random.default_rng(seed)
    roof = canvas(img.shape[1], img.shape[0])
    for side in (-1, 1):
        seg_left = 0
        tone = "stone3"
        for i in range(0, half_w + 1):
            x = cx + side * i - (1 if side < 0 else 0)
            ytop = peak_y + int(i * slope)
            if seg_left <= 0:  # new plank run along the slope
                seg_left = int(r.integers(5, 13))
                tone = r.choice(["stone3", "stone2", "plaster0", "stone3", "wood3"])
                gap = True
            else:
                gap = False
            seg_left -= 1
            hang = int(r.integers(0, 3))
            if r.random() < 0.16:
                hang += int(r.integers(3, 9))  # dangling torn strip
            for k in range(thick + hang):
                y = ytop + k
                band = k // 3
                c = tone
                if band % 2 == 1:
                    c = "stone2" if tone in ("stone3", "plaster0") else "wood2"
                if k == 0:
                    c = "stone4" if tone == "stone3" else tone
                if k >= thick:
                    c = "stone2" if (k - thick) % 3 else "ink2"
                if gap or (k % 3 == 2 and r.random() < 0.25):
                    c = "ink"
                px(roof, x, y, c)
    # Holes showing rafters.
    for _ in range(3):
        hx = cx + int(r.integers(-half_w + 8, half_w - 8)); i = abs(hx - cx)
        hy = peak_y + int(i * slope) + 2
        for y in range(hy, hy + 4):
            for x in range(hx, hx + int(r.integers(3, 6))):
                px(roof, x, y, "ink2")
        px(roof, hx + 1, hy + 1, "wood1")
    m = roof[..., 3] > 0
    img[m] = roof[m]


# --------------------------------------------------------------------------- cottage
def cottage(w=92, h=106):
    img = canvas(w, h)
    base = h - 1
    cx = w // 2
    wall_top, wall_l, wall_r = 50, 10, w - 11
    peak = 18
    yy, xx = np.mgrid[:h, :w]
    n = noise2(w, h, 1.4, 21)
    n_big = noise2(w, h, 4.0, 22)
    # Plaster area: gable triangle + walls.
    gable = (yy >= peak) & (yy < wall_top) & (np.abs(xx - cx + 0.5) <= (yy - peak) * (cx - wall_l) / (wall_top - peak))
    walls = (yy >= wall_top) & (xx >= wall_l) & (xx < wall_r) & (yy <= base)
    plaster = gable | walls
    paint(img, plaster, "plaster1")
    paint(img, plaster & (n > 1.0), "plaster2")
    paint(img, plaster & (n < -1.1), "plaster0")
    # Grime: darker toward the base, dithered.
    grime = plaster & (yy > base - 14) & (((xx + yy) % 2 == 0) | (yy > base - 6))
    paint(img, grime, "plaster0")
    paint(img, plaster & (yy > base - 5) & ((xx + yy) % 2 == 0), "stone1")
    # Big missing chunks along the timbers: dark holes with lath and ink rims.
    posts = [wall_l - 2, cx - 3, wall_r - 4]
    holes = np.zeros((h, w), bool)
    for px_ in posts:
        near = (np.abs(xx - (px_ + 3)) < 9) & walls & (n_big > 0.55)
        holes |= near
    holes |= gable & (n_big > 1.0)
    holes = ndimage.binary_opening(holes, iterations=1)
    paint(img, holes, "shadow")
    paint(img, holes & (yy % 4 == 0), "wood1")
    rim = ndimage.binary_dilation(holes, iterations=1) & ~holes & plaster
    paint(img, rim, "ink")
    # Cracks.
    for (x, y, d, ln) in [(24, 86, 1, 10), (60, 58, -1, 9), (34, 95, 1, 6), (73, 64, 1, 12), (cx + 9, 30, 1, 7)]:
        for i in range(ln):
            px(img, x + (i // 2) * d + (1 if i % 5 == 4 else 0), y + i, "ink2")
    # Timber frame.
    for x in posts:
        timber_v(img, x, wall_top - 1, base + 1, 6)
    timber_v(img, cx - 3, peak - 6, wall_top, 6)
    timber_h(img, wall_l - 6, wall_r + 6, wall_top - 2, 6)
    timber_h(img, wall_l - 2, wall_r + 2, base - 3, 4)
    for i in range(0, 24):  # gable braces
        for d in range(4):
            px(img, cx - 4 - i + d, wall_top - 3 - i, "wood1" if d else "wood2")
            px(img, cx + 3 + i - d, wall_top - 3 - i, "wood0" if d == 0 else "wood1")
    # Boarded window.
    wx0, wy0, wx1, wy1 = 18, 60, 34, 82
    rect(img, wx0 - 1, wy0 - 1, wx1 + 1, wy1 + 1, "ink")
    rect(img, wx0, wy0, wx1, wy1, "wood1")
    rect(img, wx0 + 2, wy0 + 2, wx1 - 2, wy1 - 2, "ink2")
    rect(img, wx0 + 7, wy0 + 2, wx0 + 9, wy1 - 2, "wood0")  # mullion
    rect(img, wx0 - 3, wy1, wx1 + 3, wy1 + 2, "wood2")
    rect(img, wx0 - 3, wy1 + 2, wx1 + 3, wy1 + 3, "ink")
    for i in range(wx1 - wx0 + 4):  # two crooked boards
        for d in range(3):
            px(img, wx0 - 2 + i, wy0 + 4 + i // 2 + d, ["wood3", "wood2", "wood0"][d])
            px(img, wx0 - 2 + i, wy1 - 5 - i // 3 + d, ["wood2", "wood1", "ink"][d])
    px(img, wx0, wy0 + 5, "stone4"); px(img, wx1 - 1, wy0 + 13, "stone4")
    # Merchant door (ajar) in the right bay.
    dx0, dx1, dy0 = 52, 66, 66
    rect(img, dx0 - 1, dy0 - 1, dx1 + 1, base - 2, "ink")
    rect(img, dx0, dy0, dx1, base - 2, "wood1")
    for x in range(dx0, dx1):
        if x % 4 == 3:
            rect(img, x, dy0, x + 1, base - 2, "wood0")
        elif x % 4 == 0:
            rect(img, x, dy0, x + 1, base - 2, "wood2")
    rect(img, dx1 - 4, dy0, dx1, base - 2, "ink2")
    rect(img, dx0 + 1, dy0 + 8, dx1 - 4, dy0 + 10, "wood0")
    rect(img, dx0 + 1, base - 14, dx1 - 4, base - 12, "wood0")
    px(img, dx0 + 2, dy0 + 18, "stone4")
    # Roof.
    ragged_roof(img, cx, 5, cx + 6, 0.98, 10, seed=31)
    rect(img, cx - 2, 2, cx + 2, 6, "wood1")  # ridge post top
    # Rubble at the base.
    for x0, wdt in ((12, 6), (44, 4), (72, 7)):
        rect(img, x0, base - 2, x0 + wdt, base + 1, "stone2")
        rect(img, x0 + 1, base - 3, x0 + wdt - 1, base - 2, "stone3")
    return outline(img)


# --------------------------------------------------------------------------- well
def well(w=62, h=66):
    img = canvas(w, h)
    base = h - 1
    ring_top = base - 20
    # Posts.
    for x in (10, 47):
        timber_v(img, x, 12, ring_top + 2, 5)
    # Axle, rope coil, crank.
    timber_h(img, 4, 58, 28, 4)
    for x in range(25, 37, 2):
        rect(img, x, 26, x + 1, 34, "plaster1")
        px(img, x, 26, "plaster2")
        px(img, x + 1, 33, "plaster0")
    rect(img, 1, 25, 4, 35, "wood1"); rect(img, 1, 33, 7, 35, "wood2")
    for y in range(34, 41):
        px(img, 31, y, "plaster0")
    # Bucket.
    rect(img, 25, 41, 37, 50, "wood1")
    rect(img, 25, 41, 37, 42, "wood3")
    rect(img, 25, 44, 37, 45, "stone1")
    rect(img, 34, 42, 37, 50, "wood0")
    for x in range(24, 38):
        px(img, x, 40 - (1 if 27 < x < 34 else 0), "ink2")
    # Red cloth on the right post.
    rect(img, 46, 28, 53, 33, "red1"); rect(img, 46, 28, 53, 29, "red2"); rect(img, 46, 32, 53, 33, "red0")
    tail = [(53, 33), (54, 34), (55, 35), (55, 36), (56, 37), (57, 38), (57, 39), (58, 41), (58, 42), (59, 44)]
    for i, (x, y) in enumerate(tail):
        rect(img, x - 2, y, x + 1, y + 1, "red1" if i % 3 else "red0")
        px(img, x - 2, y, "red2")
    # Roof.
    ragged_roof(img, 31, 2, 33, 0.42, 7, seed=41)
    # Stone ring: irregular rounded stones in two courses.
    rect(img, 3, ring_top, w - 3, base + 1, "ink")
    rect(img, 2, ring_top - 2, w - 2, ring_top + 2, "stone3")
    rect(img, 2, ring_top - 2, w - 2, ring_top - 1, "stone4")
    rect(img, 2, ring_top + 1, w - 2, ring_top + 2, "stone1")
    def stone(x0, y0, sw, sh, tone):
        for y in range(y0, y0 + sh):
            e = 1 if y in (y0, y0 + sh - 1) else 0
            rect(img, x0 + e, y, x0 + sw - e, y + 1, tone)
        rect(img, x0 + 2, y0 + 1, x0 + sw - 3, y0 + 2, "stone4")
        rect(img, x0 + 1, y0 + 2, x0 + 2, y0 + sh - 2, "stone3")
        rect(img, x0 + 1, y0 + sh - 2, x0 + sw - 1, y0 + sh - 1, "stone1")
        rect(img, x0 + sw - 2, y0 + 2, x0 + sw - 1, y0 + sh - 2, "stone1")
    x = 3
    for sw in (12, 15, 11, 14, 6):
        stone(x, ring_top + 3, sw, 8, rng.choice(["stone2", "stone3"])); x += sw
    x = 2
    for sw in (8, 14, 12, 16, 8):
        stone(x, ring_top + 11, sw, 9, rng.choice(["stone2", "stone3"])); x += sw
    return outline(img)


if __name__ == "__main__":
    g = ground_tile()
    save(g, OUT / "GroundTile.png")
    save(cottage(), OUT / "Cottage.png")
    save(well(), OUT / "Well.png")
    print("ok")
