"""Brush-ink enemies, 4 poses each, matching BloodEnemy.RenderPose:
walkers   0 idle, 1 attack (bite / near claw), 2 crouch / far claw, 3 pounce / double cut
Calyptra  0 wing up, 1 wing down, 2 swoop, 3 latched
All face right (the game flips them). Usage: paint_enemies.py <out dir> [species ...]
"""
import json
import math
import os
import sys

import numpy as np

from ink_paint import INK, Canvas, hexc

OUT = sys.argv[1]
ONLY = set(sys.argv[2:])
os.makedirs(OUT, exist_ok=True)

FLESH, FLESH_LT, FLESH_DK = "#7a2a31", "#a3474d", "#3d0f15"
BONE, BONE_SH = "#cbbfb8", "#8f817c"
SPECS = {}


def tex(c, base, key, angle=0.0, dark=0.35, streak=0.6):
    return c.wood_tex(base, angle, dark=dark, streak_density=streak, key=key)


def flat(c, col, key=0, amt=0.06):
    return hexc(col)[None, None] * (1 + amt * c.noise(3, key))[..., None]


def poly(c, pts, fill, ink=3.0, amp=1.4, step=8, spike=0.0):
    c.put(c.mask(c.jag(pts, amp, step, spike)), fill, ink)


def tube(c, pts, w0, w1, fill, ink=2.6, amp=0.9):
    """Tapered limb along a polyline."""
    n = len(pts)
    seg = [math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) for i in range(n - 1)]
    total = sum(seg) + 1e-6
    left, right, acc = [], [], 0.0
    for i, (x, y) in enumerate(pts):
        if i < n - 1:
            dx, dy = pts[i + 1][0] - x, pts[i + 1][1] - y
        else:
            dx, dy = x - pts[i - 1][0], y - pts[i - 1][1]
        if 0 < i < n - 1:  # average joint normal
            px, py = x - pts[i - 1][0], y - pts[i - 1][1]
            dx, dy = dx / (math.hypot(dx, dy) + 1e-6) + px / (math.hypot(px, py) + 1e-6), dy / (math.hypot(dx, dy) + 1e-6) + py / (math.hypot(px, py) + 1e-6)
        L = math.hypot(dx, dy) + 1e-6
        nx, ny = -dy / L, dx / L
        t = acc / total
        hw = (w0 + (w1 - w0) * t) / 2
        left.append((x + nx * hw, y + ny * hw))
        right.append((x - nx * hw, y - ny * hw))
        if i < n - 1:
            acc += seg[i]
    poly(c, left + right[::-1], fill, ink, amp, 7)


def line(c, p0, p1, w=3.0):
    c.beam(p0, p1, w, base="#18121a", ink_w=max(1.0, w * 0.4), jag=0.6)


def lerp(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def rot(p, o, ang):
    s, co = math.sin(ang), math.cos(ang)
    x, y = p[0] - o[0], p[1] - o[1]
    return (o[0] + x * co - y * s, o[1] + x * s + y * co)


def teeth(c, p0, p1, n, length, down=True, col=BONE):
    for i in range(n):
        t = (i + 0.5) / n
        x, y = lerp(p0, p1, t)
        L = length * (0.6 + 0.4 * math.sin(i * 2.3) ** 2)
        d = L if down else -L
        poly(c, [(x - length * 0.28, y), (x + length * 0.28, y), (x + 1, y + d)], flat(c, col), 1.0, 0.3, 4)


def eye(c, x, y, r, col="#e9ddd6", pupil="#8a1b22"):
    pts = [(x + r * math.cos(t), y + r * 0.8 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 10, endpoint=False)]
    poly(c, pts, flat(c, col), 1.2, 0.3, 4)
    pts = [(x + r * 0.45 * math.cos(t), y + r * 0.45 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 8, endpoint=False)]
    c.put(c.mask(pts), flat(c, pupil), 0.6)


def two_bone(root, foot, l1, l2, bend):
    """Middle joint of a 2-bone limb; bend=+1 puts it ahead (+x), -1 behind."""
    dx, dy = foot[0] - root[0], foot[1] - root[1]
    d = max(1e-3, min(math.hypot(dx, dy), l1 + l2 - 0.5))
    a = math.atan2(dy, dx)
    cosk = (l1 * l1 + d * d - l2 * l2) / (2 * l1 * d)
    k = math.acos(max(-1.0, min(1.0, cosk)))
    cand = [(root[0] + math.cos(a + k) * l1, root[1] + math.sin(a + k) * l1),
            (root[0] + math.cos(a - k) * l1, root[1] + math.sin(a - k) * l1)]
    cand.sort(key=lambda p: p[0])
    return cand[1] if bend > 0 else cand[0]


def save(c, name, pivot):
    path = os.path.join(OUT, name + ".png")
    c.save(path, crop=False)
    SPECS[name] = {"w": c.W, "h": c.H, "pivot": pivot}


# --------------------------------------------------------------------------- quadrupeds
def quadruped(c, P, pose, key):
    """Fox / rat rig. P holds proportions and colours; pose picks joint positions."""
    G = P["G"]
    q = pose if isinstance(pose, dict) else P["poses"][pose]
    hip, sho = q["hip"], q["sho"]
    ax = (sho[0] - hip[0], sho[1] - hip[1])
    L = math.hypot(*ax)
    ang = math.atan2(ax[1], ax[0])
    nx, ny = math.sin(ang), -math.cos(ang)  # "up" normal of the body axis
    # far legs first (darker)
    for leg in q["legs_far"]:
        tube(c, leg, P["leg_w"], P["leg_w"] * 0.45, tex(c, P["leg_far"], key + 1, math.pi / 2, 0.4), 2.2)
    # tail
    tube(c, q["tail"], P["tail_w"], 2.5, tex(c, P["tail_col"], key + 2, 0, 0.4), 2.2)
    # torso: arched back, belly sagging, chest thicker toward the shoulder
    top, bot = [], []
    a0 = (hip[0] - ax[0] * 0.16, hip[1] - ax[1] * 0.16)
    a1 = (sho[0] + ax[0] * 0.14, sho[1] + ax[1] * 0.14)
    for i in range(17):
        t = i / 16
        cx, cy = lerp(a0, a1, t)
        rnd = math.sin(math.pi * t) ** 0.5  # rounded rump and chest
        tb = (t - 0.16 / 1.3) / (1 / 1.3)  # position along hip..shoulder
        up = (P["back"] * (0.8 + 0.2 * math.sin(math.pi * tb)) + P["arch"] * math.sin(math.pi * min(1, max(0, tb)))) * rnd
        dn = (P["belly"] * (0.75 + 0.25 * math.sin(math.pi * min(1, max(0, tb)))) + P["chest"] * max(0, tb)) * rnd
        top.append((cx + nx * up, cy + ny * up))
        bot.append((cx - nx * dn, cy - ny * dn))
    body = top + bot[::-1]
    poly(c, body, tex(c, P["skin"], key + 3, ang, 0.35, 0.7), 3.4, 1.6, 8, 0.03)
    # flayed flank: raw muscle patch with ribs
    flank = []
    fc = lerp(hip, sho, 0.55)
    fr_a, fr_b = L * 0.27, (P["belly"] + P["back"]) * 0.36
    for i in range(16):
        t = 2 * math.pi * i / 16
        wob = 1 + 0.12 * math.sin(3 * t + key)
        ex, ey = math.cos(t) * fr_a * wob, math.sin(t) * fr_b * wob
        flank.append((fc[0] + ex * math.cos(ang) - ey * nx * -1 * 0 + ey * -nx, fc[1] + ex * math.sin(ang) + ey * -ny - P["belly"] * 0.15 * -ny))
    poly(c, flank, tex(c, FLESH, key + 4, ang + 1.4, 0.3, 0.6), 2.4, 1.8, 7, 0.05)
    for i in range(P["ribs"]):
        t = 0.42 + 0.28 * i / max(1, P["ribs"] - 1)
        cx, cy = lerp(hip, sho, t)
        a0 = (cx + nx * fr_b * 0.55, cy + ny * fr_b * 0.55)
        a1 = (cx - nx * fr_b * 0.8 + ax[0] / L * 8, cy - ny * fr_b * 0.8 + ax[1] / L * 8)
        tube(c, [a0, lerp(a0, a1, 0.5), a1], 6, 3, flat(c, BONE, key + 5), 1.4, 0.4)
    # fur tufts along the back
    c.spikes(top[1], top[-2], P["tufts"], 6, P["tuft_len"], 4, 9, down=(nx * 0.4, -1))
    # near legs
    for leg in q["legs_near"]:
        tube(c, leg, P["leg_w"] * 1.15, P["leg_w"] * 0.5, tex(c, P["leg_near"], key + 6, math.pi / 2, 0.4), 2.6)
    # neck joins the chest to the head
    hc = q["head"]
    ntop = (sho[0] + nx * P["back"] * 0.4, sho[1] + ny * P["back"] * 0.4)
    tube(c, [ntop, lerp(ntop, hc, 0.55), hc], P["back"] * 1.5, P["head"] * 0.55, tex(c, P["skin"], key + 11, ang, 0.35, 0.7), 3.0)
    c.spikes(ntop, lerp(ntop, hc, 0.8), 5, 5, P["tuft_len"], 4, 8, down=(0, -1))
    ha = q["head_ang"]
    jaw = q["jaw"]
    s = P["head"]
    skull = [(-0.5, -0.45), (0.0, -0.55), (0.45, -0.3), (1.45, -0.12), (1.5, 0.05), (0.5, 0.12), (-0.4, 0.4), (-0.6, 0.0)]
    skull = [rot((hc[0] + x * s, hc[1] + y * s), hc, ha) for x, y in skull]
    lower = [(0.3, 0.08), (1.35, 0.06), (1.3, 0.22), (0.4, 0.35)]
    pivot = rot((hc[0] + 0.25 * s, hc[1] + 0.1 * s), hc, ha)
    lower = [rot(rot((hc[0] + x * s, hc[1] + y * s), hc, ha), pivot, jaw) for x, y in lower]
    poly(c, lower, flat(c, FLESH_DK, key + 7), 2.6, 1.0, 6)
    teeth(c, lower[0], lower[1], 6, s * 0.12, down=False)
    poly(c, skull, tex(c, P["head_col"], key + 8, ha, 0.3), 3.0, 1.2, 7)
    # exposed bone along the snout
    snout = [rot((hc[0] + x * s, hc[1] + y * s), hc, ha) for x, y in [(0.35, -0.22), (1.35, -0.1), (1.35, 0.0), (0.4, 0.02)]]
    poly(c, snout, flat(c, BONE, key + 9), 1.6, 0.7, 5)
    up0 = rot((hc[0] + 0.45 * s, hc[1] + 0.08 * s), hc, ha)
    up1 = rot((hc[0] + 1.42 * s, hc[1] + 0.04 * s), hc, ha)
    teeth(c, up0, up1, 7, s * 0.14, down=True)
    if P.get("incisor"):
        a = rot((hc[0] + 1.45 * s, hc[1] + 0.02 * s), hc, ha)
        poly(c, [(a[0] - 5, a[1]), (a[0] + 4, a[1]), (a[0] + 2, a[1] + s * 0.4)], flat(c, "#e2d3b4"), 1.4, 0.3, 4)
    # ears (torn) and eyes
    e0 = rot((hc[0] - 0.25 * s, hc[1] - 0.45 * s), hc, ha)
    poly(c, [(e0[0] - s * 0.18, e0[1] + 4), (e0[0] + s * 0.05, e0[1] - s * P["ear"]), (e0[0] + s * 0.25, e0[1] + 6)],
         flat(c, P["head_col"], key + 10), 2.4, 1.0, 5, 0.1)
    for ex, ey, r in P["eyes"]:
        p = rot((hc[0] + ex * s, hc[1] + ey * s), hc, ha)
        eye(c, p[0], p[1], r)


def legs(hip, sho, G, back, front, lift=0):
    """Helper: build a leg as [joint, knee, hock, paw]."""
    pass


FOX = {
    "G": 312, "leg_w": 15, "tail_w": 16, "back": 34, "belly": 30, "chest": 14, "arch": 10, "ribs": 5, "tufts": 14, "tuft_len": 22,
    "head": 62, "ear": 0.55, "stride": 28, "lift": 20, "bob": 5, "skin": "#5d5156", "leg_far": "#3a3034", "leg_near": "#4a3f43", "tail_col": "#4a3f43",
    "head_col": "#5d5156", "eyes": [(0.6, -0.2, 5), (0.85, -0.18, 3.5), (1.05, -0.17, 2.5)],
    "poses": {
        0: {"hip": (190, 160), "sho": (370, 165), "head": (420, 160), "head_ang": 0.25, "jaw": 0.15,
            "legs_far": [[(205, 170), (180, 225), (215, 272), (200, 312)], [(360, 185), (372, 250), (382, 312)]],
            "legs_near": [[(185, 170), (160, 228), (196, 274), (178, 312)], [(372, 190), (352, 252), (360, 312)]],
            "tail": [(170, 150), (110, 130), (60, 150), (30, 190)]},
        1: {"hip": (180, 165), "sho": (380, 172), "head": (445, 172), "head_ang": 0.05, "jaw": 0.75,
            "legs_far": [[(195, 175), (168, 228), (200, 274), (182, 312)], [(372, 192), (400, 250), (418, 312)]],
            "legs_near": [[(175, 175), (150, 230), (184, 276), (164, 312)], [(385, 195), (380, 255), (396, 312)]],
            "tail": [(160, 155), (100, 125), (50, 120), (20, 140)]},
        2: {"hip": (200, 200), "sho": (360, 215), "head": (418, 222), "head_ang": 0.1, "jaw": 0.35,
            "legs_far": [[(212, 210), (170, 250), (225, 285), (210, 312)], [(352, 232), (385, 270), (380, 312)]],
            "legs_near": [[(192, 212), (150, 255), (204, 288), (186, 312)], [(365, 235), (340, 275), (356, 312)]],
            "tail": [(180, 192), (120, 190), (70, 205), (40, 240)]},
        3: {"hip": (160, 180), "sho": (360, 130), "head": (418, 112), "head_ang": -0.2, "jaw": 0.5,
            "legs_far": [[(170, 190), (110, 225), (70, 250), (35, 262)], [(360, 145), (420, 175), (470, 190)]],
            "legs_near": [[(150, 192), (95, 235), (55, 262), (22, 278)], [(370, 150), (430, 160), (488, 165)]],
            "tail": [(140, 180), (90, 165), (40, 150), (10, 120)]},
    },
}

RAT = {
    "G": 166, "leg_w": 9, "tail_w": 7, "back": 34, "belly": 20, "chest": 4, "arch": 18, "ribs": 3, "tufts": 12, "tuft_len": 12,
    "head": 30, "ear": 0.6, "stride": 13, "lift": 10, "bob": 3, "skin": "#6e6266", "leg_far": "#3f3539", "leg_near": "#544a4e", "tail_col": "#9a7f80",
    "head_col": "#6e6266", "incisor": True, "eyes": [(0.55, -0.22, 4)],
    "poses": {
        0: {"hip": (110, 112), "sho": (190, 118), "head": (210, 120), "head_ang": 0.3, "jaw": 0.1,
            "legs_far": [[(118, 125), (104, 145), (118, 166)], [(186, 130), (195, 166)]],
            "legs_near": [[(104, 126), (92, 148), (106, 166)], [(194, 132), (184, 166)]],
            "tail": [(85, 112), (50, 125), (25, 150), (8, 158)]},
        1: {"hip": (104, 115), "sho": (196, 118), "head": (222, 118), "head_ang": 0.05, "jaw": 0.7,
            "legs_far": [[(112, 128), (98, 148), (112, 166)], [(194, 130), (212, 166)]],
            "legs_near": [[(98, 128), (86, 150), (100, 166)], [(200, 132), (198, 166)]],
            "tail": [(80, 115), (45, 120), (20, 140), (5, 150)]},
        2: {"hip": (112, 128), "sho": (186, 136), "head": (206, 140), "head_ang": 0.15, "jaw": 0.3,
            "legs_far": [[(120, 140), (96, 152), (118, 166)], [(182, 148), (200, 166)]],
            "legs_near": [[(106, 140), (84, 154), (104, 166)], [(190, 150), (178, 166)]],
            "tail": [(88, 128), (55, 140), (30, 158), (10, 162)]},
        3: {"hip": (95, 118), "sho": (190, 95), "head": (214, 88), "head_ang": -0.15, "jaw": 0.5,
            "legs_far": [[(100, 128), (70, 142), (45, 150)], [(192, 104), (225, 118), (248, 122)]],
            "legs_near": [[(92, 130), (62, 148), (35, 158)], [(196, 108), (232, 112), (258, 112)]],
            "tail": [(72, 120), (40, 115), (15, 100), (3, 80)]},
    },
}


def quad_anim(P, mode, i):
    """Walk (6 frames, trot) or idle (4 frames, breathing) built from pose 0 with leg IK."""
    b = P["poses"][0]
    n = 6 if mode == "walk" else 4
    ph = i / n
    tw = 2 * math.pi
    stride, lift = P["stride"], P["lift"]
    bob = (-abs(math.sin(tw * ph)) * P["bob"]) if mode == "walk" else math.sin(tw * ph) * P["bob"] * 0.5
    q = {"hip": (b["hip"][0], b["hip"][1] + bob), "sho": (b["sho"][0], b["sho"][1] + bob * (0.6 if mode == "walk" else 1.2))}
    def leg(rest, off):
        root = (rest[0][0], rest[0][1] + bob)
        paw = rest[-1]
        l1 = math.hypot(rest[1][0] - rest[0][0], rest[1][1] - rest[0][1])
        l2 = sum(math.hypot(rest[k + 1][0] - rest[k][0], rest[k + 1][1] - rest[k][1]) for k in range(1, len(rest) - 1))
        if mode == "walk":
            th = tw * (ph + off)
            foot = (paw[0] - stride * math.cos(th), paw[1] - lift * max(0.0, math.sin(th)))
        else:
            foot = paw
        return [root, two_bone(root, foot, l1, l2, -1), foot]
    q["legs_far"] = [leg(b["legs_far"][0], 0.0), leg(b["legs_far"][1], 0.5)]
    q["legs_near"] = [leg(b["legs_near"][0], 0.5), leg(b["legs_near"][1], 0.0)]
    sway = math.sin(tw * ph) * (0.18 if mode == "walk" else 0.1)
    t0 = b["tail"][0]
    q["tail"] = [rot((x, y + bob), (t0[0], t0[1] + bob), sway * (k / 3)) for k, (x, y) in enumerate(b["tail"])]
    hb = math.sin(tw * ph * (2 if mode == "walk" else 1)) * (3 if mode == "walk" else 2)
    q["head"] = (b["head"][0], b["head"][1] + bob * 0.7 + hb)
    q["head_ang"] = b["head_ang"] + math.sin(tw * ph) * 0.05
    q["jaw"] = b["jaw"] + (0.08 * (1 + math.sin(tw * ph)) if mode == "idle" else 0.05)
    return q


def paint_quad_anim(name, P, W, H, seed):
    for mode, n in (("walk", 6), ("idle", 4)):
        for i in range(n):
            c = Canvas(W, H, seed=seed + 50 + i)
            c.brush_opts = {"fill_angle": -10.0}
            quadruped(c, P, quad_anim(P, mode, i), seed * 10 + 7)
            save(c, f"{name}_{mode}_{i}", [0.5, (H - P["G"]) / H])


def paint_quad(name, P, W, H, seed):
    for pose in range(4):
        c = Canvas(W, H, seed=seed + pose)
        c.brush_opts = {"fill_angle": -10.0}
        quadruped(c, P, pose, seed * 10 + pose)
        c.ink_scale = 1.0
        save(c, f"{name}_{pose}", [0.5, (H - P["G"]) / H])


# --------------------------------------------------------------------------- humanoids
def humanoid(c, pose, key, kind, anim=None):
    """Hunched cursed villager. kind = 'claw' (giant bone claw arm) or 'ember' (charred, burning)."""
    G = c.H - 6
    bx = c.bx
    A = anim or {}
    lean = [0.0, 0.18, 0.28, -0.05][pose] + A.get("lean", 0.0)
    hipY = G - 150 + A.get("bob", 0.0)
    hip = (bx, hipY)
    neck = (bx + 70 * math.sin(lean) + 18, hipY - 150 * math.cos(lean) + 10)
    skin = "#5a4e52" if kind == "claw" else "#2a2124"
    rag = "#3a3034" if kind == "claw" else "#241c1f"
    # legs (far, near)
    stance = [(-18, 26), (-34, 40), (-40, 52), (-24, 30)][pose]
    if "feet" in A:
        (ff, fn) = A["feet"]
        r1, r2 = (bx + 6, hipY), (bx - 6, hipY)
        tube(c, [r1, two_bone(r1, ff, 76, 78, 1), ff], 26, 14, tex(c, "#2e262a", key + 1, math.pi / 2, 0.5), 2.6)
        tube(c, [r2, two_bone(r2, fn, 76, 78, 1), fn], 30, 16, tex(c, "#3a3034", key + 2, math.pi / 2, 0.5), 2.8)
    else:
        tube(c, [(bx + 6, hipY), (bx + stance[1] - 4, G - 70), (bx + stance[1], G)], 26, 14, tex(c, "#2e262a", key + 1, math.pi / 2, 0.5), 2.6)
        tube(c, [(bx - 6, hipY), (bx + stance[0] - 6, G - 74), (bx + stance[0], G)], 30, 16, tex(c, "#3a3034", key + 2, math.pi / 2, 0.5), 2.8)
    # far arm
    far = {"claw": [[(0, 0), (-20, 70), (-10, 130)], [(0, 0), (30, 60), (70, 80)], [(0, 0), (20, 70), (40, 120)], [(0, 0), (-10, -60), (30, -110)]],
           "ember": [[(0, 0), (-14, 70), (-4, 135)], [(0, 0), (40, 50), (90, 50)], [(0, 0), (50, 30), (110, 20)], [(0, 0), (-20, -60), (-10, -120)]]}[kind][pose]
    sh_far = (neck[0] - 14, neck[1] + 22)
    far = [rot(p, (0, 0), A.get("swing_far", 0.0)) for p in far]
    tube(c, [(sh_far[0] + x, sh_far[1] + y) for x, y in far], 20, 11, tex(c, skin, key + 3, 1.2, 0.5), 2.4)
    # torso: ragged robe
    w_top, w_bot = 70, 92
    ang = lean
    def tp(x, y):
        return (bx + x * math.cos(ang) + (hipY - y - hipY) * -math.sin(ang) * 0 + (hipY - y) * math.sin(ang) * 0.6, y)
    torso = [(neck[0] - w_top / 2 - 6, neck[1] + 4), (neck[0] + w_top / 2, neck[1] + 10),
             (bx + w_bot / 2 + 6, hipY + 40), (bx + w_bot / 2 - 10, hipY + 70), (bx, hipY + 58), (bx - w_bot / 2, hipY + 74), (bx - w_bot / 2 - 4, hipY + 30)]
    poly(c, torso, tex(c, rag, key + 4, math.pi / 2 + ang, 0.55, 0.9), 3.4, 2.0, 8, 0.05)
    c.spikes((bx - w_bot / 2, hipY + 64), (bx + w_bot / 2, hipY + 60), 9, 10, 30, 6, 12)
    if kind == "claw":
        # a sack of flesh bulging out of the back
        cxy = (neck[0] - 40, neck[1] + 50)
        pts = [(cxy[0] + 36 * math.cos(t) * (1 + 0.15 * math.sin(3 * t)), cxy[1] + 44 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 18, endpoint=False)]
        poly(c, pts, tex(c, FLESH, key + 5, 1.0, 0.3), 2.4, 1.2, 6)
        eye(c, cxy[0] + 6, cxy[1] - 6, 6)
    else:
        # glowing cracks
        for i in range(7):
            y0 = neck[1] + 20 + i * 22
            x0 = bx - 30 + (i * 17) % 50
            c.beam((x0, y0), (x0 + 18, y0 + 14), 4, base="#e2742c", ink_w=0.6, jag=1.5, dark=0.0)
    # head
    hc = (neck[0] + 10 + 30 * math.sin(lean), neck[1] - 22)
    if kind == "claw":
        # hooded, featureless, stitched mouth
        hood = [(hc[0] - 34, hc[1] + 24), (hc[0] - 30, hc[1] - 20), (hc[0] - 6, hc[1] - 44), (hc[0] + 26, hc[1] - 34), (hc[0] + 36, hc[1] - 4), (hc[0] + 30, hc[1] + 26)]
        poly(c, hood, tex(c, "#2e262a", key + 6, 1.4, 0.5), 3.0, 1.4, 6, 0.05)
        face = [(hc[0] + 2, hc[1] - 20), (hc[0] + 26, hc[1] - 16), (hc[0] + 30, hc[1] + 14), (hc[0] + 8, hc[1] + 18)]
        poly(c, face, flat(c, "#b5a7a2", key + 7), 2.0, 0.8, 5)
        line(c, (hc[0] + 10, hc[1] + 6), (hc[0] + 28, hc[1] + 4), 2.5)
        for x in range(12, 28, 5):
            line(c, (hc[0] + x, hc[1]), (hc[0] + x, hc[1] + 10), 1.5)
        eye(c, hc[0] + 20, hc[1] - 6, 4, pupil="#140f12")
    else:
        skull = [(hc[0] + 30 * math.cos(t), hc[1] + 32 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 14, endpoint=False)]
        poly(c, skull, tex(c, "#2a2124", key + 6, 1.0, 0.6), 3.0, 1.6, 6, 0.08)
        eye(c, hc[0] + 12, hc[1] - 4, 5, col="#f0a040", pupil="#ffd890")
        eye(c, hc[0] - 4, hc[1] - 4, 4, col="#f0a040", pupil="#ffd890")
        poly(c, [(hc[0] + 2, hc[1] + 12), (hc[0] + 24, hc[1] + 10), (hc[0] + 14, hc[1] + 22)], flat(c, "#e2742c"), 1.2, 0.5, 4)
    # near arm
    sh = (neck[0] + 16, neck[1] + 24)
    if kind == "claw":
        arm = [[(0, 0), (30, 80), (60, 140)], [(0, 0), (60, 30), (120, 30)], [(0, 0), (80, 0), (170, -10)], [(0, 0), (40, -70), (110, -120)]][pose]
        arm = [rot(p, (0, 0), A.get("swing_near", 0.0)) for p in arm]
        pts = [(sh[0] + x, sh[1] + y) for x, y in arm]
        tube(c, pts, 30, 22, tex(c, FLESH, key + 8, 0.4, 0.3), 2.8)
        hand = pts[-1]
        d = (pts[-1][0] - pts[-2][0], pts[-1][1] - pts[-2][1])
        a = math.atan2(d[1], d[0])
        for i, (spread, L) in enumerate(((-0.35, 150), (0.0, 175), (0.35, 140))):
            b = a + spread
            p1 = (hand[0] + math.cos(b) * L * 0.55, hand[1] + math.sin(b) * L * 0.55)
            p2 = (hand[0] + math.cos(b + 0.35) * L, hand[1] + math.sin(b + 0.35) * L)
            tube(c, [hand, p1, p2], 16, 1.5, tex(c, BONE, key + 9 + i, b, 0.25), 2.2, 0.5)
        knuck = [(hand[0] + 18 * math.cos(t), hand[1] + 18 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 10, endpoint=False)]
        poly(c, knuck, flat(c, BONE_SH), 2.4, 0.8, 5)
    else:
        arm = [[(0, 0), (16, 72), (12, 140)], [(0, 0), (50, 50), (110, 46)], [(0, 0), (60, 30), (130, 30)], [(0, 0), (20, -60), (40, -125)]][pose]
        arm = [rot(p, (0, 0), A.get("swing_near", 0.0)) for p in arm]
        pts = [(sh[0] + x, sh[1] + y) for x, y in arm]
        tube(c, pts, 22, 12, tex(c, "#2a2124", key + 8, 1.2, 0.6), 2.6)
        h = pts[-1]
        for k in range(4):
            b = math.atan2(pts[-1][1] - pts[-2][1], pts[-1][0] - pts[-2][0]) + (k - 1.5) * 0.3
            tube(c, [h, (h[0] + math.cos(b) * 26, h[1] + math.sin(b) * 26)], 6, 2, flat(c, "#2a2124"), 1.4, 0.3)
        c.beam((sh[0] + 4, sh[1] + 30), (pts[-1][0] - 10, pts[-1][1] - 6), 3, base="#e2742c", ink_w=0.6, jag=1.5, dark=0.0)


def humanoid_anim(mode, i, bx, G):
    tw = 2 * math.pi
    if mode == "walk":
        th = tw * i / 6
        stride, lift = 30, 20
        ff = (bx + 10 - stride * math.cos(th), G - lift * max(0.0, math.sin(th)))
        fn = (bx + 4 - stride * math.cos(th + math.pi), G - lift * max(0.0, math.sin(th + math.pi)))
        return {"feet": (ff, fn), "bob": abs(math.sin(th)) * -7 + 3, "lean": 0.06 + 0.03 * math.sin(2 * th),
                "swing_far": 0.32 * math.cos(th), "swing_near": -0.22 * math.cos(th)}
    th = tw * i / 4
    return {"bob": math.sin(th) * 3, "lean": 0.02 * math.sin(th), "swing_far": 0.05 * math.sin(th + 1),
            "swing_near": 0.07 * math.sin(th)}


def paint_humanoid_anim(name, kind, W, H, bx, seed):
    G = H - 6
    for mode, n in (("walk", 6), ("idle", 4)):
        for i in range(n):
            c = Canvas(W, H, seed=seed + 50 + i)  # hem tatters flutter per frame
            c.brush_opts = {"fill_angle": -75.0}
            c.bx = bx
            humanoid(c, 0, seed * 10 + 7, kind, humanoid_anim(mode, i, bx, G))
            save(c, f"{name}_{mode}_{i}", [bx / W, 6 / H])


def paint_humanoid(name, kind, W, H, bx, seed):
    for pose in range(4):
        c = Canvas(W, H, seed=seed + pose)
        c.brush_opts = {"fill_angle": -75.0}
        c.bx = bx
        humanoid(c, pose, seed * 10 + pose, kind)
        save(c, f"{name}_{pose}", [bx / W, 6 / H])


# --------------------------------------------------------------------------- Calyptra (flying)
def calyptra(c, pose, key, anim=None):
    cx, cy = c.W / 2, c.H / 2
    body_ang = [0.15, 0.1, 0.55, 0.35][pose]
    wing = [-1.25, 0.55, -2.6, -0.2][pose]
    if anim:
        wing, cy, body_ang = anim["wing"], cy + anim["bob"], body_ang + anim.get("tilt", 0.0)  # angle of the wing span (radians, 0 = horizontal back)
    # far wing (darker), then abdomen, thorax, near wing, head
    def wing_poly(root, ang, span, chord, shade):
        tip = (root[0] - math.cos(ang) * span, root[1] + math.sin(ang) * span)
        # leading edge bows outward, trailing edge scalloped
        side = (-math.sin(ang), -math.cos(ang))
        pts = [root]
        for i in range(1, 8):
            t = i / 7
            p = lerp(root, tip, t)
            bow = math.sin(math.pi * t) * chord * 0.25
            pts.append((p[0] + side[0] * bow, p[1] + side[1] * bow))
        for i in range(7, 0, -1):
            t = i / 7
            p = lerp(root, tip, t)
            depth = chord * (0.35 + 0.65 * math.sin(math.pi * min(1, t * 1.1)) ** 0.7)
            sc = 1 + 0.12 * math.sin(i * 2.7)
            pts.append((p[0] - side[0] * depth * sc, p[1] - side[1] * depth * sc))
        poly(c, pts, tex(c, shade, key + int(span), ang + 1.57, 0.35, 0.7), 3.2, 1.6, 7, 0.06)
        # veins and an eye spot
        for k in range(4):
            t = 0.3 + 0.18 * k
            p = lerp(root, tip, t)
            line(c, root, (p[0] - side[0] * chord * 0.5, p[1] - side[1] * chord * 0.5), 2.2)
        e = lerp(root, tip, 0.62)
        e = (e[0] - side[0] * chord * 0.28, e[1] - side[1] * chord * 0.28)
        ring = [(e[0] + 22 * math.cos(t), e[1] + 20 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 14, endpoint=False)]
        poly(c, ring, flat(c, "#7a2a31"), 2.4, 0.7, 5)
        eye(c, e[0], e[1], 11, col="#d8cbc4", pupil="#140f12")

    root = rot((cx + 10, cy - 18), (cx, cy), body_ang)
    wing_poly((root[0] + 6, root[1] - 4), wing + 0.18, 200, 120, "#3d3539")
    # abdomen: segmented, hanging back and down
    ab = [rot((cx - 30 - 26 * i, cy + 8 + 8 * i), (cx, cy), body_ang) for i in range(6)]
    for i, p in enumerate(ab):
        r = 30 - 3.5 * i
        seg = [(p[0] + r * math.cos(t), p[1] + r * 0.85 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
        poly(c, seg, tex(c, "#4a3f43" if i % 2 else "#5d5156", key + 20 + i, 1.6, 0.4), 2.4, 1.2, 6, 0.08)
    c.spikes(ab[0], ab[-1], 10, 6, 16, 3, 7, down=(0, 1))
    # legs dangling / gripping
    legs = [[(0, 0), (20, 40), (10, 80)], [(0, 0), (34, 34), (40, 74)], [(0, 0), (40, 24), (70, 44)]] if pose != 3 else \
        [[(0, 0), (40, 10), (86, 20)], [(0, 0), (46, 26), (92, 40)], [(0, 0), (40, 40), (80, 64)]]
    th = rot((cx + 8, cy + 6), (cx, cy), body_ang)
    for k, lg in enumerate(legs):
        pts = [rot((th[0] + x - 10 * k, th[1] + y), th, body_ang * 0.5) for x, y in lg]
        tube(c, pts, 7, 2, flat(c, "#241c1f"), 1.4, 0.4)
    # thorax
    tho = [(th[0] + 34 * math.cos(t), th[1] - 6 + 30 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 14, endpoint=False)]
    poly(c, tho, tex(c, "#6e6266", key + 30, 0, 0.3), 2.8, 1.6, 6, 0.12)
    # near wing
    wing_poly(root, wing, 230, 140, "#5a4f54")
    # head: small pale human face with black eyes and a long needle proboscis
    hc = rot((cx + 52, cy - 10), (cx, cy), body_ang)
    face = [(hc[0] + 22 * math.cos(t), hc[1] + 26 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 14, endpoint=False)]
    poly(c, face, flat(c, "#c3b5af", key + 31), 2.6, 0.8, 5)
    for ex in (-4, 10):
        pts = [(hc[0] + ex + 5 * math.cos(t), hc[1] - 6 + 7 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 8, endpoint=False)]
        c.put(c.mask(pts), flat(c, "#140f12"), 0.8)
    pa = [0.5, 0.45, 0.25, 0.9][pose] + body_ang * 0.3
    p0 = (hc[0] + 10, hc[1] + 12)
    p1 = (p0[0] + math.cos(pa) * 90, p0[1] + math.sin(pa) * 90)
    tube(c, [p0, lerp(p0, p1, 0.5), p1], 8, 1.5, flat(c, FLESH_DK), 1.6, 0.4)
    # antennae
    for k in (-1, 1):
        line(c, (hc[0] + 4, hc[1] - 22), (hc[0] + 30 + 18 * k, hc[1] - 60), 2.2)


def paint_calyptra_anim(seed):
    W, H = 560, 480
    frames = [(-1.35, -8, -0.04), (-0.55, -2, 0.0), (0.5, 7, 0.04), (-0.4, 2, 0.02)]
    for i, (w, b, t) in enumerate(frames):
        c = Canvas(W, H, seed=seed + 60 + i)
        c.brush_opts = {"fill_angle": -30.0}
        calyptra(c, 0, seed * 10 + 7, {"wing": w, "bob": b, "tilt": t})
        save(c, f"Calyptra_flap_{i}", [0.5, 0.5])


def paint_calyptra(seed):
    W, H = 560, 480
    for pose in range(4):
        c = Canvas(W, H, seed=seed + pose)
        c.brush_opts = {"fill_angle": -30.0}
        calyptra(c, pose, seed * 10 + pose)
        save(c, f"Calyptra_{pose}", [0.5, 0.5])


ALL_ANIM = {
    "FoxAnim": lambda: paint_quad_anim("Fox", FOX, 520, 320, 600),
    "AshRatAnim": lambda: paint_quad_anim("AshRat", RAT, 270, 172, 610),
    "ClawAnim": lambda: paint_humanoid_anim("Claw", "claw", 560, 520, 210, 620),
    "VillagerAnim": lambda: paint_humanoid_anim("Villager", "ember", 420, 520, 190, 630),
    "CalyptraAnim": lambda: paint_calyptra_anim(640),
}
ALL = {
    "Fox": lambda: paint_quad("Fox", FOX, 520, 320, 600),
    "AshRat": lambda: paint_quad("AshRat", RAT, 270, 172, 610),
    "Claw": lambda: paint_humanoid("Claw", "claw", 560, 520, 210, 620),
    "SmolderingVillager": lambda: paint_humanoid("Villager", "ember", 420, 520, 190, 630),
    "Calyptra": lambda: paint_calyptra(640),
}
ALL.update(ALL_ANIM)
spec_path = os.path.join(OUT, "specs.json")
if os.path.exists(spec_path):
    SPECS.update(json.load(open(spec_path)))
for name, fn in ALL.items():
    if ONLY and name not in ONLY:
        continue
    fn()
    print("painted", name, flush=True)
    json.dump(SPECS, open(spec_path, "w"), indent=1)
