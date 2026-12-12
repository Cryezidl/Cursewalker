"""Hooded wanderer in the hero reference style, painted as every animation frame.

Geometry is authored in the reference image's pixel space (feet at y=985, about
845 px tall) and mapped into each existing sprite file so pivots, sizes and clips
keep working. Usage: paint_hero.py <sprites dir> [only-name-prefix]
"""
import math
import os
import re
import sys

import numpy as np
from PIL import Image, ImageDraw

from ink_paint import Canvas, INK, hexc

SPR = sys.argv[1]
ONLY = sys.argv[2] if len(sys.argv) > 2 else ""
S_REF = 0.46          # reference px -> sprite px
FOOT = (640, 985)     # reference foot centre
HIP = (640, 820)

HOOD, FACE = hexc("#d9d1d1"), hexc("#e2dcda")
CLOAK, CLOAK_DK = hexc("#625860"), hexc("#3d353b")
BOOT, STEEL, GRIP = hexc("#6f666b"), hexc("#b3a9ad"), hexc("#4e4549")


def rot(p, c, deg):
    a = math.radians(deg)
    x, y = p[0] - c[0], p[1] - c[1]
    return (c[0] + x * math.cos(a) - y * math.sin(a), c[1] + x * math.sin(a) + y * math.cos(a))


class Pose:
    def __init__(self, **k):
        self.bob = k.get("bob", 0)            # upper body drops (ref px)
        self.lean = k.get("lean", 0)          # degrees, + leans forward
        self.legs = k.get("legs", ((0, 0), (0, 0)))  # (dx, lift) back foot, front foot
        self.trail = k.get("trail", 0)        # hem streams backwards
        self.lift = k.get("lift", 0)          # hem flares upward (air)
        self.weapon = k.get("weapon", ("back",))
        self.roll = k.get("roll", 0)          # whole body rotation about the feet (defeat)
        self.drop = k.get("drop", 0)          # whole body drops (defeat)
        self.shift = k.get("shift", 0)        # whole body slides (sprite px)
        self.eye = k.get("eye", "open")
        self.squash = k.get("squash", 1.0)


def paint(pose, kind, W, H, px, py, seed):
    c = Canvas(W, H, ss=2, seed=seed)
    c.ink_scale = 1.4
    c.brush_opts = {"fill_angle": -55.0}

    def upper(p, hem_w=0.0):
        x, y = p
        # hem trailing / flaring, weighted by how low the point sits on the cloak
        if hem_w:
            x -= pose.trail * hem_w
            y -= pose.lift * hem_w
        x, y = rot((x, y), HIP, pose.lean)
        y += pose.bob
        return (x, y)

    def world(p):
        x, y = p
        y = FOOT[1] + (y - FOOT[1]) * pose.squash
        x = FOOT[0] + (x - FOOT[0]) * (2 - pose.squash) ** 0.5
        x, y = rot((x, y), FOOT, -pose.roll)
        y += pose.drop
        return (px + pose.shift + (x - FOOT[0]) * S_REF, py + (y - FOOT[1]) * S_REF)

    def U(pts, hem=None):
        out = []
        for i, p in enumerate(pts):
            w = 0.0
            if hem is not None:
                w = max(0.0, (p[1] - 600) / 350.0)
            out.append(world(upper(p, w)))
        return out

    def poly(pts, fill, ink=5.0, jag=1.4, spike=0.0):
        m = c.mask(c.jag(pts, jag, 9, spike))
        c.put(m, fill if fill.ndim == 3 else np.broadcast_to(fill, c.rgb.shape), ink)
        return m

    def stroke(pts, width, alpha=1.0):
        im = Image.new("L", (W * c.S, H * c.S), 0)
        ImageDraw.Draw(im).line([(x * c.S, y * c.S) for x, y in pts], fill=255, width=max(1, int(width * c.S)), joint="curve")
        c.ink(np.asarray(im) > 127, alpha)

    def beam(a, b, w, fill, ink=4.0):
        L = math.hypot(b[0] - a[0], b[1] - a[1]) + 1e-6
        nx, ny = -(b[1] - a[1]) / L * w / 2, (b[0] - a[0]) / L * w / 2
        poly([(a[0] + nx, a[1] + ny), (b[0] + nx, b[1] + ny), (b[0] - nx, b[1] - ny), (a[0] - nx, a[1] - ny)], fill, ink, 0.8)

    def sword(grip, ang, front):
        """grip in sprite px, ang in degrees (0 = pointing right, screen y down)."""
        a = math.radians(ang)
        d = (math.cos(a), math.sin(a))
        n = (-d[1], d[0])
        s = S_REF
        P = lambda t, o=0: (grip[0] + d[0] * t * s + n[0] * o * s, grip[1] + d[1] * t * s + n[1] * o * s)
        # pommel, grip, guard, blade
        beam(P(-70), P(40), 26 * s, GRIP, 3.5)
        cx, cy = P(-82)
        r = 24 * s
        poly([(cx + r * math.cos(t), cy + r * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 16, endpoint=False)], GRIP, 3.5, 0.4)
        blade = [P(40, -27), P(330, -22), P(385, 0), P(330, 22), P(40, 27)]
        poly(blade, STEEL, 4.0, 0.6)
        stroke([P(70, 0), P(320, 0)], 2.2 * 1.0, 0.35)
        beam(P(40, -75), P(40, 75), 30 * s, STEEL, 3.5)

    def scythe(grip, ang, front):
        a = math.radians(ang)
        d = (math.cos(a), math.sin(a))
        n = (-d[1], d[0])
        s = S_REF
        P = lambda t, o=0: (grip[0] + d[0] * t * s + n[0] * o * s, grip[1] + d[1] * t * s + n[1] * o * s)
        beam(P(-230), P(470), 26 * s, GRIP, 3.5)
        # crescent blade sweeping out from the top of the snath, tip curling toward the handle
        outer, inner = [], []
        for u in np.linspace(0, 1, 14):
            t = 470 + 30 * math.sin(math.pi * u * 0.8) - 110 * u ** 2
            o = -(8 + 270 * u)
            outer.append(P(t, o))
            inner.append(P(t - 55 * (1 - u) ** 0.8, o + 6 * u))
        poly(outer + inner[::-1], STEEL, 4.0, 0.5)
        beam(P(430, -18), P(470, 18), 18 * s, GRIP, 3)

    weapon_fn = scythe if kind == "scythe" else sword

    # ---------------- weapon on the back (behind everything)
    if pose.weapon[0] == "back":
        if kind == "scythe":
            g = world(upper((560, 640)))
            weapon_fn(g, -112 + pose.lean - pose.roll, False)
        else:
            g = world(upper((455, 395)))
            weapon_fn(g, 62 + pose.lean - pose.roll, False)

    # ---------------- legs and boots
    feet = []
    for (dx, lift), hipx, fx in ((pose.legs[0], 585, 572), (pose.legs[1], 700, 728)):
        hip = world(upper((hipx, 800)))
        foot = world((fx + dx, FOOT[1] - lift))
        knee = ((hip[0] + foot[0]) / 2 + 10 * S_REF, (hip[1] + foot[1]) / 2)
        for a, b in ((hip, knee), (knee, foot)):
            beam(a, b, 52 * S_REF, INK, 1.0)
        feet.append((fx + dx, FOOT[1] - lift))
    for fxr, fyr in feet:
        boot = [(-48, -78), (12, -78), (14, -34), (52, -30), (62, -8), (56, 0), (-52, 0), (-56, -30)]
        poly([world((fxr + bx, fyr + by)) for bx, by in boot], BOOT, 4.5, 1.0)

    # ---------------- cloak
    cloak = [(575, 418), (770, 430), (782, 560), (796, 720), (803, 885), (770, 860), (752, 906), (730, 842),
             (700, 872), (672, 806), (640, 836), (612, 772), (580, 846), (548, 800), (520, 872), (470, 858),
             (440, 930), (392, 898), (288, 956), (372, 806), (470, 624), (556, 470)]
    hem = [p[1] > 640 for p in cloak]
    cl_pts = []
    for p, h in zip(cloak, hem):
        w = max(0.0, (p[1] - 600) / 350.0) if h else 0.0
        cl_pts.append(world(upper(p, w)))
    # Shading: darker toward the back edge, brush streaks near the shoulder.
    tex = np.broadcast_to(CLOAK, c.rgb.shape).copy()
    m = c.mask(c.jag(cl_pts, 1.6, 9, 0.02))
    sh = c.noise(14, 3)
    tex = tex * (1 + 0.05 * sh[..., None])
    c.put(m, tex, 5.0)
    for a, b, w in (((585, 450), (500, 640), 7), ((610, 470), (540, 600), 5), ((700, 560), (650, 690), 4),
                    ((600, 720), (520, 830), 5), ((560, 520), (430, 760), 9)):
        pa, pb = world(upper(a)), world(upper(b))
        mid = ((pa[0] + pb[0]) / 2 + 2, (pa[1] + pb[1]) / 2)
        sm = Image.new("L", (W * c.S, H * c.S), 0)
        ImageDraw.Draw(sm).polygon([(pa[0] * c.S, pa[1] * c.S), (mid[0] * c.S + w * c.S * 0.5, mid[1] * c.S),
                                    (pb[0] * c.S, pb[1] * c.S), (mid[0] * c.S - w * c.S * 0.5, mid[1] * c.S)], fill=255)
        c.ink((np.asarray(sm) > 127) & m, 0.9)

    # ---------------- hood
    hood = U([(512, 140), (566, 130), (880, 186), (826, 220), (856, 330), (830, 456), (566, 452), (494, 330)])
    m = c.mask(c.jag(hood, 0.7, 12))
    c.put(m, np.broadcast_to(HOOD, c.rgb.shape), 5.0)
    for a, b, w in (((540, 150), (515, 300), 6), ((560, 150), (530, 250), 4), ((515, 330), (560, 420), 4)):
        pa, pb = world(upper(a)), world(upper(b))
        mid = ((pa[0] + pb[0]) / 2, (pa[1] + pb[1]) / 2)
        sm = Image.new("L", (W * c.S, H * c.S), 0)
        ImageDraw.Draw(sm).polygon([(pa[0] * c.S, pa[1] * c.S), (mid[0] * c.S + w * c.S * 0.5, mid[1] * c.S),
                                    (pb[0] * c.S, pb[1] * c.S), (mid[0] * c.S - w * c.S * 0.5, mid[1] * c.S)], fill=255)
        c.ink((np.asarray(sm) > 127) & m, 0.85)
    # face in the hood opening, profile to the right
    face = U([(712, 236), (795, 226), (822, 258), (830, 300), (852, 334), (826, 348), (828, 376), (815, 412),
              (790, 440), (748, 446), (712, 418), (694, 360), (696, 290)])
    c.put(c.mask(c.jag(face, 0.8, 8)), np.broadcast_to(FACE, c.rgb.shape), 4.2)
    ex, ey = world(upper((790, 296)))
    if pose.eye == "shut":
        stroke([(ex - 5, ey), (ex + 5, ey + 1)], 3.0)
    else:
        r = 1.0
        el = [(ex + 4.2 * math.cos(t), ey + 8.5 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 14)]
        c.ink(c.mask(el))
    stroke([world(upper((802, 372))), world(upper((818, 368)))], 2.4)

    # ---------------- weapon in hand (front)
    if pose.weapon[0] == "hand":
        _, ang, hx, hy = pose.weapon
        g = world(upper((hx, hy)))
        weapon_fn(g, ang + pose.lean - pose.roll, True)
        r = 20 * S_REF
        poly([(g[0] + r * math.cos(t), g[1] + r * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 14, endpoint=False)],
             FACE, 3.5, 0.3)
    elif pose.weapon[0] == "ground":
        weapon_fn((px + 40, py - 6), -4, True)

    # ---------------- ground contact brush stroke
    if pose.roll == 0 and pose.legs[0][1] < 15 and pose.legs[1][1] < 15:
        x0, x1 = world((500, 990))[0], world((800, 990))[0]
        stroke(c.jag([(x0, py + 2), (x1, py + 2)], 0.8, 10, closed=False), 3.0, 0.8)
    return c


def walk(i, n, stride, lift, bob, lean=0, trail=0):
    t = i / n * 2 * math.pi
    s, co = math.sin(t), math.cos(t)
    return dict(legs=((-stride * s, max(0, co) * lift), (stride * s, max(0, -co) * lift)),
                bob=bob * abs(s), lean=lean, trail=trail + 10 * co)


def pose_for(name):
    base, idx = re.match(r"(?:Scythe)?([A-Za-z]+)_(\d+)", name).groups()
    i = int(idx) - 1
    if base == "Idle":
        return Pose(bob=(0, 4, 8)[i], trail=(0, 3, 6)[i])
    if base == "Walk":
        return Pose(**walk(i, 6, 48, 34, 10))
    if base == "Run":
        return Pose(weapon=("back",), **walk(i, 6, 95, 70, 16, lean=9, trail=70))
    if base == "Air":
        return Pose(legs=((-30, 60), (40, 90)), lift=(10, 55, 90)[i], trail=(60, 40, 20)[i], lean=4, bob=-10)
    if base == "Land":
        return Pose(legs=((-55, 0), (55, 0)), squash=(0.86, 0.95)[i], bob=(40, 15)[i], trail=-10)
    if base == "Attack":
        w = [("hand", -135, 760, 560), ("hand", -25, 800, 560), ("hand", 18, 800, 620), ("hand", 40, 780, 640)][i]
        lean = (-6, 10, 14, 6)[i]
        legs = [((-30, 0), (10, 0)), ((-60, 0), (70, 0)), ((-70, 0), (85, 0)), ((-50, 0), (60, 0))][i]
        return Pose(weapon=w, lean=lean, legs=legs, trail=(-10, 50, 70, 30)[i], bob=(0, 12, 18, 8)[i])
    if base == "Hurt":
        return Pose(lean=(-12, -7)[i], trail=(-50, -25)[i], eye="shut", legs=((-25, 0), (25, 0)), bob=(8, 4)[i])
    if base == "Defeat":
        return [Pose(bob=60, lean=18, legs=((-60, 0), (40, 0)), eye="shut", weapon=("ground",)),
                Pose(roll=40, lean=-10, eye="shut", weapon=("ground",), drop=10, shift=70, legs=((-20, 0), (30, 0))),
                Pose(roll=86, eye="shut", weapon=("ground",), drop=-120, shift=190, legs=((-10, 0), (20, 0)))][i]
    raise KeyError(name)


def pivot_of(meta):
    txt = open(meta, encoding="utf8").read()
    m = re.search(r"spritePivot: \{x: ([\d.]+), y: ([\d.]+)\}", txt)
    return float(m.group(1)), float(m.group(2))


done = 0
for fn in sorted(os.listdir(SPR)):
    if not fn.endswith(".png") or not fn.startswith(ONLY):
        continue
    path = os.path.join(SPR, fn)
    W, H = Image.open(path).size
    pvx, pvy = pivot_of(path + ".meta")
    name = fn[:-4]
    kind = "scythe" if name.startswith("Scythe") else "sword"
    c = paint(pose_for(name), kind, W, H, pvx * W, H - pvy * H, seed=hash(name) & 0xFFFF)
    c.save(path, crop=False)
    done += 1
    print(name, end=" ", flush=True)
print("\npainted", done)
