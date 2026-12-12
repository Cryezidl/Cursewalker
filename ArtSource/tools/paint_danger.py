"""Ink danger visuals: dry-brush ring, mottled ink wash disc, crescent slash cue. White/grey so they tint at runtime."""
import math, os, sys
import numpy as np
from PIL import Image
from scipy import ndimage
OUT = sys.argv[1]
r = np.random.default_rng(5)
def fnoise(shape, s):
    n = ndimage.gaussian_filter(r.normal(size=shape), s); return (n - n.mean()) / n.std()
def save(rgb, a, name):
    Image.fromarray(np.dstack([rgb, a * 255]).clip(0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + ".png"))
S = 512; c = S / 2
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
rad = np.hypot(xx - c, yy - c) / c; ang = np.arctan2(yy - c, xx - c)
# --- ring: radius ~0.9, thickness varies along the stroke, bristle streaks follow the tangent
t = (ang + math.pi) / (2 * math.pi)
press = 0.5 + 0.5 * np.sin(t * 2 * math.pi * 1 + 0.7) * 0.6 + 0.25 * np.sin(t * 2 * math.pi * 3 + 2)
wob = 0.012 * np.sin(t * 2 * math.pi * 5 + 1) + 0.008 * np.sin(t * 2 * math.pi * 11)
th = 0.035 + 0.03 * press
d = np.abs(rad - (0.88 + wob))
ring = np.clip((th - d) / 0.012, 0, 1)
# bristles: noise stretched along angle (sample in polar coords)
pol = fnoise((64, 2048), (0.6, 18))
ri = np.clip(((rad - 0.78) / 0.2 * 63), 0, 63).astype(int); ti = np.clip((t * 2047), 0, 2047).astype(int)
bristle = pol[ri, ti]
ring *= np.clip(1.15 + 0.6 * bristle, 0, 1)
ring *= np.where(bristle < -1.5, 0.15, 1)  # dry gaps
# stroke start/end overlap: a short tail past the start
tail = np.clip((th * 0.7 - np.abs(rad - (0.84 + wob))) / 0.01, 0, 1) * ((t > 0.02) & (t < 0.09))
ring = np.maximum(ring, tail * 0.8)
# a few splatter specks just outside
sp = (fnoise((S, S), 1.2) > 2.6) & (rad > 0.9) & (rad < 0.99)
ring = np.maximum(ring, sp * 0.9)
v = 235 + 20 * fnoise((S, S), 3)
save(np.dstack([v, v, v]), ring, "DangerRing")
# --- wash disc: mottled, pooled darker toward the rim
m = fnoise((S, S), 14) * 0.5 + fnoise((S, S), 4) * 0.25
wash = np.clip(0.3 + 0.6 * rad ** 4 + 0.2 * m, 0, 1) * np.clip((0.9 - rad) / 0.03, 0, 1)
wash *= np.clip(1 + 0.12 * fnoise((S, S), 2.5), 0.8, 1.1)
v = 230 + 15 * m
save(np.dstack([v, v, v]), np.clip(wash, 0, 1), "DangerWash")
# --- slash cue: crescent brush stroke, thick middle, tapered dry ends (500x360)
W, H = 520, 380
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
cx, cy, R = 70.0, 420.0, 340.0
rr = np.hypot(xx - cx, yy - cy); aa = np.arctan2(cy - yy, xx - cx)  # 0 = right, +up
a0, a1 = 0.12, 1.5
u = (aa - a0) / (a1 - a0)
inside = (u > 0) & (u < 1)
prof = np.maximum(0, np.sin(np.clip(u, 0, 1) * math.pi)) ** 0.7
th = 5 + 50 * prof * (1 - 0.35 * u)
d = rr - (R - 10 * prof)
stroke = np.clip((th - np.abs(d)) / 3, 0, 1) * inside
pol = fnoise((64, 1024), (0.5, 14))
ui = np.clip(u * 1023, 0, 1023).astype(int); di = np.clip((d / 80 + 0.5) * 63, 0, 63).astype(int)
br = pol[di, ui]
stroke *= np.clip(1.2 + 0.7 * br, 0, 1)
stroke *= np.where((br < -1.0) & (u > 0.75), 0.0, 1.0)  # dry-out at the tail
# colour: dark ink core, pale bone along the leading (outer) edge
edge = np.clip((d + th * 0.2) / (th * 0.8 + 1e-3), 0, 1)
core = np.array([70, 20, 24], np.float32); hi = np.array([250, 236, 228], np.float32)
rgb = core * (1 - edge[..., None] ** 2) + hi * (edge[..., None] ** 2)
save(rgb, stroke, "InkSlashCue")
print("ok")

# --- guidance arrow (points right): brush shaft + two tapered strokes for the head, dry ends
W, H = 256, 160
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
def seg_stroke(p0, p1, w0, w1):
    px, py = xx - p0[0], yy - p0[1]; dx, dy = p1[0] - p0[0], p1[1] - p0[1]; L2 = dx * dx + dy * dy
    u = np.clip((px * dx + py * dy) / L2, 0, 1); d = np.hypot(px - u * dx, py - u * dy)
    w = w0 + (w1 - w0) * u
    return np.clip((w - d) / 2.0, 0, 1), u
a = np.zeros((H, W), np.float32)
sh, u1 = seg_stroke((18, 84), (200, 78), 7, 12)
h1, u2 = seg_stroke((228, 78), (150, 26), 15, 4)
h2, u3 = seg_stroke((228, 80), (156, 136), 15, 4)
a = np.maximum.reduce([sh, h1, h2])
br = fnoise((H, W), (0.6, 6))
a *= np.clip(1.25 + 0.6 * br, 0, 1)
a = np.clip(a, 0, 1)
v = np.full((H, W), 245.0)
save(np.dstack([v, v, v]), a, "InkArrow")
print("arrow ok")
