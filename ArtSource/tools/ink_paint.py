"""Tiny procedural brush-ink painter, matching the hub reference style.

Every shape is a jagged polygon: black ink body, and a textured fill inset by a
noise-modulated brush width, so each piece gets a sharp irregular black outline.
Wood gets dry-brush grain along its axis, plaster gets blotches, roof edges get
hanging black spikes.
"""
import math

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

INK = np.array([24, 18, 23], np.float32)


def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32)


_BANK = {}


def bristle_bank(shape, nbins=12, along=11.0, across=0.6, seed=0):
    """Streaky noise (dry-brush bristles) pre-rotated into `nbins` directions."""
    key = (shape, nbins, along, across, seed)
    if key not in _BANK:
        h, w = shape
        D = int(math.ceil(math.hypot(h, w))) + 8
        base = np.random.default_rng(900 + seed).normal(size=(D, D)).astype(np.float32)
        f = ndimage.gaussian_filter(base, (across, along))
        y0, x0 = (D - h) // 2, (D - w) // 2
        bank = []
        for k in range(nbins):
            r = ndimage.rotate(f, 180.0 * k / nbins, reshape=False, order=1)[y0:y0 + h, x0:x0 + w]
            bank.append((r - r.mean()) / (r.std() + 1e-6))
        if len(_BANK) > 3:
            _BANK.clear()
        _BANK[key] = np.stack(bank).astype(np.float32)
    return _BANK[key]


def brushify(rgb, a, S, fill_angle=-20.0, strength=1.0, seed=0):
    """Turn clean vector-ish ink shapes into dry-brush ink.

    Streaks follow the local outline direction (and `fill_angle` in flat areas). Outer ink
    edges get scratched and grow bristle hairs, inner ink edges break into the fill, and
    fills get faint bristle streaks plus paper grain, like the hand-drawn reference.
    """
    if a.max() <= 0:
        return
    nb = 12
    bank = bristle_bank(a.shape, nb, 7.0 * S, 0.45 * S, seed)
    solid = a > 0.5
    lum = np.where(solid, rgb.mean(-1) / 255.0, 1.0)
    g = ndimage.gaussian_filter(lum, 1.2 * S)
    gx, gy = ndimage.sobel(g, 1), ndimage.sobel(g, 0)
    sm = 4.0 * S
    jxx = ndimage.gaussian_filter(gx * gx, sm)
    jyy = ndimage.gaussian_filter(gy * gy, sm)
    jxy = ndimage.gaussian_filter(gx * gy, sm)
    energy = jxx + jyy
    wgt = np.clip(energy / (np.percentile(energy[solid], 70) + 1e-9), 0, 1)
    # doubled-angle blend between the outline tangent and the global brush angle
    c2, s2 = (jyy - jxx), -2 * jxy          # tangent = gradient + 90 deg
    nrm = np.hypot(c2, s2) + 1e-9
    fa = math.radians(fill_angle) * 2
    c2 = c2 / nrm * wgt + math.cos(fa) * (1 - wgt)
    s2 = s2 / nrm * wgt + math.sin(fa) * (1 - wgt)
    ang = (np.arctan2(s2, c2) / 2) % math.pi
    # image y points down: flip so the bank angle (counter-clockwise in array space) matches
    kf = ((math.pi - ang) % math.pi) / math.pi * nb
    k0 = np.floor(kf).astype(np.int64) % nb
    k1 = (k0 + 1) % nb
    t = (kf - np.floor(kf)).astype(np.float32)
    n = np.take_along_axis(bank, k0[None], 0)[0] * (1 - t) + np.take_along_axis(bank, k1[None], 0)[0] * t

    ink = solid & (np.abs(rgb - INK).max(-1) < 34)
    fill = solid & ~ink
    dout = ndimage.distance_transform_edt(solid)
    # scratched outer edges
    a[ink & (dout < 1.2 * S) & (n > 1.25)] = 0
    a[ink & (dout < 2.2 * S) & (n > 2.0)] = 0
    # bristle hairs outside the ink
    din = ndimage.distance_transform_edt(~solid)
    near_ink = ndimage.binary_dilation(ink, iterations=int(2 * S))
    hair = ~solid & near_ink & (din < 2.2 * S) & (n > 1.7 - 0.25 * strength)
    rgb[hair] = INK
    a[hair] = 1.0
    # inner ink edges breaking into the fill
    if fill.any():
        dfill, (iy, ix) = ndimage.distance_transform_edt(~fill, return_indices=True)
        brk = ink & (dfill < 1.7 * S) & (n < -1.0)
        brk |= ink & (dfill < 3.0 * S) & (n < -1.9)
        rgb[brk] = rgb[iy[brk], ix[brk]]
        fill = fill | brk
    # dry ink body: faint grey bristle gaps inside thick strokes
    gap = ink & ~ndimage.binary_erosion(~ink, iterations=1) & (n > 1.9)
    rgb[gap] = rgb[gap] * 0.6 + np.array([90, 80, 86], np.float32) * 0.4
    # fills: bristle streaks + paper grain
    grain = ndimage.gaussian_filter(np.random.default_rng(77 + seed).normal(size=a.shape).astype(np.float32), 0.5 * S)
    grain /= grain.std() + 1e-6
    mod = 1 + strength * (0.045 * n + 0.022 * grain)
    mod = np.where(n > 1.45, mod - 0.10 * strength, mod)
    mod = np.where(n < -1.6, mod + 0.04 * strength, mod)
    rgb[fill] = np.clip(rgb[fill] * mod[fill][:, None], 0, 255)


class Canvas:
    def __init__(self, w, h, ss=2, seed=1):
        self.W, self.H, self.S = w, h, ss
        self.rgb = np.zeros((h * ss, w * ss, 3), np.float32)
        self.a = np.zeros((h * ss, w * ss), np.float32)
        self.rng = np.random.default_rng(seed)
        yy, xx = np.mgrid[0:h * ss, 0:w * ss].astype(np.float32)
        self.yy, self.xx = yy, xx
        self._noise = {}
        self.ink_scale = 1.0
        self.oy = 0.0  # vertical offset in canvas px applied to drawn shapes (extra headroom)

    # ---------- helpers ----------
    def noise(self, sigma, key=0):
        k = (sigma, key)
        if k not in self._noise:
            n = ndimage.gaussian_filter(self.rng.normal(size=self.a.shape).astype(np.float32), sigma * self.S)
            self._noise[k] = (n - n.mean()) / (n.std() + 1e-6)
        return self._noise[k]

    def jag(self, pts, amp=4.0, step=14.0, spike=0.0, closed=True):
        """Subdivide the outline and jitter points; optional occasional spikes."""
        out = []
        n = len(pts)
        segs = n if closed else n - 1
        for i in range(segs):
            x0, y0 = pts[i]
            x1, y1 = pts[(i + 1) % n]
            L = math.hypot(x1 - x0, y1 - y0)
            k = max(1, int(L / step))
            nx, ny = (-(y1 - y0) / (L + 1e-6), (x1 - x0) / (L + 1e-6))
            for j in range(k):
                t = j / k
                d = self.rng.normal() * amp
                if spike and self.rng.random() < spike:
                    d += self.rng.choice([-1, 1]) * amp * self.rng.uniform(2.5, 5)
                out.append((x0 + (x1 - x0) * t + nx * d, y0 + (y1 - y0) * t + ny * d))
        if not closed:
            out.append(pts[-1])
        return out

    def mask(self, pts):
        im = Image.new("L", (self.W * self.S, self.H * self.S), 0)
        ImageDraw.Draw(im).polygon([(x * self.S, (y + self.oy) * self.S) for x, y in pts], fill=255)
        return np.asarray(im) > 127

    # ---------- painting ----------
    def put(self, m, fill_rgb, ink_w=4.0, alpha=1.0, inkless_edges=None):
        """Paint mask m: ink everywhere, then the fill where it is deeper than the brush width."""
        ys, xs = np.nonzero(m)
        if len(ys) == 0:
            return
        pad = int(ink_w * 3 * self.S) + 4
        y0, y1 = max(0, ys.min() - pad), min(m.shape[0], ys.max() + pad + 1)
        x0, x1 = max(0, xs.min() - pad), min(m.shape[1], xs.max() + pad + 1)
        mm = m[y0:y1, x0:x1]
        d = ndimage.distance_transform_edt(mm)
        nz = self.noise(9, 7)[y0:y1, x0:x1]
        ink_w = ink_w * self.ink_scale
        r = np.clip(ink_w * self.S * (1 + 0.45 * nz), ink_w * self.S * 0.35, ink_w * self.S * 2.0)
        inner = d > r
        if inkless_edges is not None:
            inner |= mm & inkless_edges[y0:y1, x0:x1]
        sl = (slice(y0, y1), slice(x0, x1))
        rgb = self.rgb[sl]
        a = self.a[sl]
        rgb[mm] = rgb[mm] * (1 - alpha) + INK * alpha
        fr = fill_rgb[sl] if fill_rgb.ndim == 3 else np.broadcast_to(fill_rgb, rgb.shape)
        rgb[inner] = rgb[inner] * (1 - alpha) + fr[inner] * alpha
        a[mm] = np.maximum(a[mm], alpha)

    def ink(self, m, alpha=1.0):
        self.rgb[m] = self.rgb[m] * (1 - alpha) + INK * alpha
        self.a[m] = np.maximum(self.a[m], alpha)

    # ---------- textures ----------
    def wood_tex(self, base, angle, dark=0.55, streak_density=0.5, key=0):
        """Wood with dry-brush grain running along `angle` (radians)."""
        c, s = math.cos(angle), math.sin(angle)
        u = (self.xx * c + self.yy * s) / self.S
        v = (-self.xx * s + self.yy * c) / self.S
        rng = np.random.default_rng(100 + key)
        lines = rng.random(4096)
        vi = np.mod((v * 0.55).astype(np.int64), 4096)
        grain = lines[vi]
        # Streaks break up along the beam.
        along = np.sin(u * 0.045 + lines[np.mod(vi + 7, 4096)] * 40) * 0.5 + 0.5
        sk = (grain > 1 - streak_density * 0.35) & (along > 0.35)
        base = hexc(base) if isinstance(base, str) else base
        tex = np.broadcast_to(base, self.rgb.shape).copy()
        blot = self.noise(6, key) * 0.06 + 1
        tex *= blot[..., None]
        light = (grain < 0.12) & (along > 0.5)
        tex[light] = tex[light] * 0.6 + np.array([225, 210, 212], np.float32) * 0.4
        tex[sk] = tex[sk] * (1 - dark) + INK * dark
        return np.clip(tex, 0, 255)

    def plaster_tex(self, base, shade, key=0):
        n = self.noise(22, key) * 0.6 + self.noise(5, key + 1) * 0.4
        t = np.clip(n * 0.5 + 0.5, 0, 1)[..., None]
        return hexc(shade) * (1 - t) + hexc(base) * t

    # ---------- composite shapes ----------
    def beam(self, p0, p1, width, base="#6e5f64", ink_w=4.0, jag=3.0, key=0, dark=0.6):
        x0, y0 = p0
        x1, y1 = p1
        L = math.hypot(x1 - x0, y1 - y0)
        nx, ny = -(y1 - y0) / L * width / 2, (x1 - x0) / L * width / 2
        # Slightly irregular width along the beam.
        w0, w1 = self.rng.uniform(0.85, 1.1), self.rng.uniform(0.85, 1.1)
        pts = [(x0 + nx * w0, y0 + ny * w0), (x1 + nx * w1, y1 + ny * w1),
               (x1 - nx * w1, y1 - ny * w1), (x0 - nx * w0, y0 - ny * w0)]
        pts = self.jag(pts, amp=jag, step=12, spike=0.04)
        ang = math.atan2(y1 - y0, x1 - x0)
        self.put(self.mask(pts), self.wood_tex(base, ang, dark=dark, key=key), ink_w)

    def spikes(self, p0, p1, n, lmin, lmax, wmin, wmax, down=(0, 1)):
        """Black hanging spikes along a line (ragged eaves, torn thatch)."""
        polys = []
        for i in range(n):
            t = self.rng.uniform(0, 1)
            x = p0[0] + (p1[0] - p0[0]) * t
            y = p0[1] + (p1[1] - p0[1]) * t
            L = self.rng.uniform(lmin, lmax)
            w = self.rng.uniform(wmin, wmax)
            tilt = self.rng.normal() * 0.25
            dx, dy = down
            tx, ty = x + (dx + tilt) * L, y + dy * L
            polys.append([(x - w / 2, y - 3), (x + w / 2, y - 3), (tx, ty)])
        im = Image.new("L", (self.W * self.S, self.H * self.S), 0)
        dr = ImageDraw.Draw(im)
        for p in polys:
            dr.polygon([(px * self.S, (py + self.oy) * self.S) for px, py in p], fill=255)
        self.ink(np.asarray(im) > 127)

    def grass(self, x, y, h, n=9, spread=1.0):
        im = Image.new("L", (self.W * self.S, self.H * self.S), 0)
        dr = ImageDraw.Draw(im)
        for i in range(n):
            ang = -math.pi / 2 + self.rng.normal() * 0.55 * spread
            L = h * self.rng.uniform(0.45, 1.0)
            bx = x + self.rng.normal() * h * 0.12
            w = self.rng.uniform(2.5, 5.5)
            tx, ty = bx + math.cos(ang) * L, y + math.sin(ang) * L
            # Curved blade: quadratic through a bent midpoint.
            mx, my = bx + math.cos(ang) * L * 0.5 + self.rng.normal() * 4, y + math.sin(ang) * L * 0.5
            pts = [(bx - w, y), (mx - w * 0.5, my), (tx, ty), (mx + w * 0.5, my), (bx + w, y)]
            dr.polygon([(px * self.S, (py + self.oy) * self.S) for px, py in pts], fill=255)
        self.ink(np.asarray(im) > 127)

    def rock(self, cx, by, w, h, base="#cbbcbc", shade="#8f7f85", key=0):
        pts = []
        k = 14
        for i in range(k):
            t = math.pi + math.pi * i / (k - 1)
            rx = w / 2 * (1 + self.rng.normal() * 0.06)
            ry = h * (1 + self.rng.normal() * 0.08)
            pts.append((cx + math.cos(t) * rx, by + math.sin(t) * ry))
        pts = self.jag(pts, amp=2.5, step=10, spike=0.05)
        m = self.mask(pts)
        tex = self.plaster_tex(base, base, key)
        # Shadowed lower-right half.
        wob = self.noise(3, key + 40) * h * 0.08
        sh = (self.yy / self.S > by - h * 0.42 + wob) | ((self.xx / self.S - cx) / (w / 2) + (by - self.yy / self.S) / h * 0.4 > 0.78 + wob / h)
        tex[sh] = tex[sh] * 0.45 + hexc(shade) * 0.55
        self.put(m, tex, 3.6)
        # A crack.
        self.beam((cx - w * 0.1, by - h * 0.85), (cx + w * 0.05, by - h * 0.4), 3, base="#18121a", ink_w=1.5, jag=1.5)

    def save(self, path, crop=True, brush=True):
        if brush:
            brushify(self.rgb, self.a, self.S, **getattr(self, "brush_opts", {}))
        S = self.S
        rgb = self.rgb.reshape(self.H, S, self.W, S, 3)
        a = self.a.reshape(self.H, S, self.W, S)
        aw = a.mean((1, 3))
        col = (rgb * a[..., None]).sum((1, 3)) / np.maximum(a.sum((1, 3)), 1e-6)[..., None]
        out = np.dstack([np.clip(col, 0, 255), aw * 255]).astype(np.uint8)
        if crop:
            ys, xs = np.nonzero(out[..., 3] > 8)
            out = out[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
        Image.fromarray(out, "RGBA").save(path)
        return out.shape
