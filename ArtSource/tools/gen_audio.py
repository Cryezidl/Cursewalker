"""Procedural sound set for Cursewalker (no samples, no licences). Writes 16-bit WAVs.
Usage: gen_audio.py <sfx dir> <ambient dir> [group]"""
import os, sys, math
import numpy as np
from scipy import signal
from scipy.io import wavfile
SR = 44100
SFX, AMB = sys.argv[1], sys.argv[2]
GROUP = sys.argv[3] if len(sys.argv) > 3 else "all"
rng = np.random.default_rng(1)

def t_(d): return np.arange(int(d * SR)) / SR
def noise(d): return rng.normal(size=int(d * SR))
def bp(x, lo, hi, order=2):
    b, a = signal.butter(order, [lo / (SR / 2), min(hi / (SR / 2), 0.99)], "band"); return signal.lfilter(b, a, x)
def lp(x, f, order=2):
    b, a = signal.butter(order, min(f / (SR / 2), 0.99), "low"); return signal.lfilter(b, a, x)
def hp(x, f, order=2):
    b, a = signal.butter(order, f / (SR / 2), "high"); return signal.lfilter(b, a, x)
def env(n, a, d, curve=4.0):
    t = np.arange(n) / SR
    return np.clip(t / max(a, 1e-4), 0, 1) * np.exp(-np.maximum(0, t - a) * curve / max(d, 1e-4))
def sweep_bp(x, f0, f1, q=1.6):
    """time-varying band-pass via short overlapping blocks"""
    out = np.zeros_like(x); n = len(x); B = 512
    win = np.hanning(B * 2)
    for s in range(0, n, B):
        seg = x[max(0, s - B // 2): s + B + B // 2]
        k = s / max(1, n - 1); f = f0 * (f1 / f0) ** k
        y = bp(seg, f / q, f * q)
        w = np.hanning(len(y)); o = max(0, s - B // 2)
        out[o:o + len(y)] += y * w
    return out
def norm(x, peak=0.9):
    m = np.max(np.abs(x)) or 1; return x / m * peak
def fade(x, a=0.002, r=0.02):
    n = len(x); e = np.ones(n); na, nr = int(a * SR), int(r * SR)
    if na: e[:na] = np.linspace(0, 1, na)
    if nr: e[-nr:] *= np.linspace(1, 0, nr)
    return x * e
def reverb(x, size=0.35, mix=0.25, seed=0):
    r = np.random.default_rng(seed); L = int(size * SR * 3)
    ir = r.normal(size=L) * np.exp(-np.arange(L) / (size * SR)); ir = lp(ir, 5000)
    wet = signal.fftconvolve(x, ir); wet = norm(wet, 1) * np.max(np.abs(x))
    out = np.zeros(len(wet)); out[:len(x)] += x * (1 - mix); out += wet * mix; return out
def save(d, name, x, peak=0.9, stereo=None):
    x = norm(fade(x), peak)
    data = (x * 32767).astype(np.int16)
    if stereo is not None:
        st = norm(fade(stereo), peak); data = np.stack([data, (st * 32767).astype(np.int16)], 1)
    wavfile.write(os.path.join(d, name + ".wav"), SR, data); print(name)
def loopify(x, xf=2.0):
    n = int(xf * SR); head, tail = x[:n], x[-n:]
    w = np.linspace(0, 1, n)
    body = x[n:-n].copy() if len(x) > 3 * n else x[n:].copy()
    body[-n:] = body[-n:] * (1 - w) + head * w if len(body) >= n else body
    return np.concatenate([x[n:-n][:-n], tail * (1 - w) + head * w]) if False else _loop(x, n)
def _loop(x, n):
    w = np.linspace(0, 1, n)
    y = x[:-n].copy(); y[:n] = y[:n] * w + x[-n:] * (1 - w); return y

# ---------------- combat
def swing(i):
    d = 0.32 + 0.05 * i; x = noise(d)
    y = sweep_bp(x, 350 + 80 * i, 2600 + 300 * i, 1.5)
    n = len(y); e = np.sin(np.linspace(0, math.pi, n)) ** (2.2 - 0.3 * i)
    return y * e
def flesh(i, heavy=False):
    d = 0.42 if heavy else 0.28; n = int(d * SR); t = t_(d)
    thump = np.sin(2 * math.pi * (95 - 40 * t) * t * (1.25 if not heavy else 0.9)) * env(n, 0.002, 0.08 if not heavy else 0.16)
    wet = bp(noise(d), 300, 2200) * env(n, 0.001, 0.05 + 0.03 * i)
    squish = bp(noise(d), 700, 3200) * env(n, 0.01, 0.12) * (0.4 + 0.3 * np.sin(2 * math.pi * 31 * t))
    crack = hp(noise(d), 2500) * env(n, 0.0005, 0.012) * (0.8 if heavy else 0.4)
    y = thump * (1.0 if heavy else 0.8) + wet * 0.7 + squish * (0.6 if heavy else 0.3) + crack
    if heavy:
        drip = np.zeros(n)
        for k in range(5):
            s = int(rng.uniform(0.08, 0.35) * SR); m = int(0.03 * SR)
            if s + m < n: drip[s:s + m] += bp(noise(0.03), 900, 2400)[:m] * env(m, 0.001, 0.01) * 0.3
        y += drip
    return y
def wood(i):
    d = 0.3; n = int(d * SR); t = t_(d)
    modes = sum(np.sin(2 * math.pi * f * t) * np.exp(-t * dc) * a for f, dc, a in [(210 + 20 * i, 22, 1), (520, 35, 0.6), (1130, 50, 0.35), (1720, 70, 0.2)])
    return modes * env(n, 0.001, 0.3, 1) + bp(noise(d), 800, 4000) * env(n, 0.0005, 0.015) * 0.8
def hurt(i):
    d = 0.5; n = int(d * SR); t = t_(d)
    thud = np.sin(2 * math.pi * (70 - 20 * t) * t) * env(n, 0.002, 0.15)
    groan = np.sin(2 * math.pi * (150 - 50 * t + 8 * np.sin(2 * math.pi * 6 * t)) * t)
    groan = lp(np.sign(groan) * np.abs(groan) ** 0.6, 900) * env(n, 0.03, 0.25) * 0.35
    hit = bp(noise(d), 400, 3000) * env(n, 0.001, 0.04) * 0.7
    return thud + groan + hit
def step(i):
    d = 0.14; n = int(d * SR)
    grit = bp(noise(d), 1200 + 300 * i, 6000) * env(n, 0.002, 0.03) * 0.5
    body = lp(noise(d), 300) * env(n, 0.002, 0.04) * 2.0
    crunch = np.zeros(n)
    for k in range(6):
        s = int(rng.uniform(0, 0.05) * SR); m = 200
        crunch[s:s + m] += hp(rng.normal(size=m), 3000) * np.exp(-np.arange(m) / 40) * rng.uniform(0.2, 0.6)
    return grit + body + crunch
def land():
    d = 0.35; n = int(d * SR); t = t_(d)
    return np.sin(2 * math.pi * (60 - 20 * t) * t) * env(n, 0.002, 0.12) + bp(noise(d), 500, 5000) * env(n, 0.002, 0.08) * 0.6 + step(1)[:n].tolist() * 0 if False else \
        np.sin(2 * math.pi * (60 - 20 * t) * t) * env(n, 0.002, 0.12) + bp(noise(d), 500, 5000) * env(n, 0.002, 0.08) * 0.6
def jump():
    d = 0.22; x = noise(d); y = sweep_bp(x, 500, 1600, 1.4); n = len(y)
    return y * np.sin(np.linspace(0, math.pi, n)) ** 2 * 0.7 + np.pad(step(2), (0, max(0, n - int(0.14 * SR))))[:n] * 0.6
def enemy_step(i):
    d = 0.12; n = int(d * SR)
    return lp(noise(d), 500 + 200 * i) * env(n, 0.003, 0.03) * 1.5 + bp(noise(d), 1500, 4000) * env(n, 0.001, 0.015) * 0.3
def flap():
    d = 0.18; n = int(d * SR)
    return lp(noise(d), 700) * np.sin(np.linspace(0, math.pi, n)) ** 3
def fuse():
    d = 2.0; n = int(d * SR); t = t_(d)
    hiss = hp(noise(d), 2500) * (0.3 + 0.7 * t / d)
    crack = np.zeros(n)
    for k in range(60):
        s = int(rng.uniform(0, d - 0.01) * SR); m = 120
        crack[s:s + m] += rng.normal(size=m) * np.exp(-np.arange(m) / 25) * rng.uniform(0.3, 1.0) * (0.3 + t[s] / d)
    rumble = lp(noise(d), 120) * 3 * (t / d)
    return hiss * 0.4 + crack + rumble
def blast():
    d = 2.2; n = int(d * SR); t = t_(d)
    boom = np.sin(2 * math.pi * (55 * np.exp(-t * 2) + 28) * t) * env(n, 0.003, 0.5)
    roar = lp(noise(d), 900) * env(n, 0.002, 0.7) * 1.5
    crack = hp(noise(d), 1500) * env(n, 0.0005, 0.06)
    debris = np.zeros(n)
    for k in range(40):
        s = int(rng.uniform(0.1, 1.6) * SR); m = 600
        if s + m < n: debris[s:s + m] += bp(rng.normal(size=m), 1500, 6000) * np.exp(-np.arange(m) / 120) * rng.uniform(0.05, 0.25)
    return reverb(boom * 1.2 + roar + crack + debris, 0.5, 0.3)
def respawn():
    d = 1.6; n = int(d * SR); t = t_(d)
    rise = sweep_bp(noise(d), 200, 1800, 1.5) * (t / d) ** 2
    whoomp_t = t - 1.1; w = np.where(whoomp_t > 0, 1, 0)
    whoomp = lp(noise(d), 400) * w * np.exp(-np.maximum(0, whoomp_t) * 6) * 2.5
    tone = sum(np.sin(2 * math.pi * f * t) for f in (110, 164.8, 220)) * (t / d) ** 3 * np.exp(-np.maximum(0, whoomp_t) * 3) * 0.12
    return reverb(rise + whoomp + tone, 0.6, 0.35)
def pickup(i):
    d = 0.5; n = int(d * SR); t = t_(d)
    f = [880, 988, 1175][i % 3]
    tink = sum(np.sin(2 * math.pi * f * r * t) * np.exp(-t * (12 + 6 * k)) * a for k, (r, a) in enumerate([(1, 1), (2.76, 0.4), (5.4, 0.2)]))
    return reverb(tink * env(n, 0.001, 0.5, 0.5) + hp(noise(d), 4000) * env(n, 0.0005, 0.005) * 0.3, 0.25, 0.25)
def trace_drop():
    d = 1.8; n = int(d * SR); t = t_(d)
    beat = np.zeros(n)
    for s0 in (0.0, 0.22, 0.9, 1.12):
        tt = t - s0; m = tt > 0
        beat += m * np.sin(2 * math.pi * 52 * tt) * np.exp(-np.maximum(tt, 0) * 14)
    drone = lp(noise(d), 200) * env(n, 0.3, 0.8, 1.5) * 0.4
    return reverb(beat + drone, 0.7, 0.4)
def trace_pickup():
    d = 1.4; n = int(d * SR); t = t_(d)
    rev = sweep_bp(noise(d), 3000, 300, 1.4)[::-1] * (t / d) ** 1.5 * 0.0
    swell = sweep_bp(noise(d), 300, 2500, 1.6) * np.sin(np.linspace(0, math.pi, n)) ** 2
    chord = sum(np.sin(2 * math.pi * f * t) * 0.15 for f in (220, 261.6, 329.6, 440)) * env(n, 0.4, 0.8, 2)
    return reverb(swell * 0.7 + chord, 0.6, 0.4)
def zone_card():
    d = 3.0; n = int(d * SR); t = t_(d)
    gong = sum(np.sin(2 * math.pi * f * t) * np.exp(-t * dc) * a for f, dc, a in [(65, 0.9, 1), (131.7, 1.4, 0.5), (174, 1.8, 0.35), (233, 2.4, 0.25), (311, 3, 0.15)])
    return reverb(gong * env(n, 0.06, 3, 1) + lp(noise(d), 300) * env(n, 0.3, 1, 2) * 0.2, 0.9, 0.45)


# ---------------- boss (the Bellringer) & ui
def boss_swing(i):
    d = 0.7; n = int(d * SR); t = t_(d)
    w = sweep_bp(noise(d), 180 + 40 * i, 900, 1.8) * np.sin(np.linspace(0, math.pi, n)) ** 1.5
    chain = sum(bp(noise(d), 2500, 6000) * env(n, 0.001, 0.04) * np.roll(np.ones(n), 0) * (t > o) for o in (0.18, 0.24, 0.31)) * 0.25
    return reverb(w * 1.4 + chain, 0.4, 0.25, 10 + i)
def boss_charge():
    d = 1.3; n = int(d * SR); t = t_(d)
    rush = sweep_bp(noise(d), 120, 700, 1.5) * env(n, 0.25, 1.0, 2)
    stomps = np.zeros(n)
    for s0 in np.arange(0.05, 1.1, 0.16):
        tt = t - s0; stomps += (tt > 0) * np.sin(2 * math.pi * 46 * tt) * np.exp(-np.maximum(tt, 0) * 18)
    return reverb(rush * 1.2 + stomps * 0.9 + lp(noise(d), 90) * env(n, 0.2, 1, 2), 0.45, 0.25, 21)
def boss_leap():
    d = 0.8; n = int(d * SR); t = t_(d)
    grunt = sweep_bp(noise(d), 260, 140, 1.3) * env(n, 0.02, 0.3, 3)
    whoosh = sweep_bp(noise(d), 300, 1400, 1.7) * np.sin(np.linspace(0, math.pi, n)) ** 2 * 0.8
    return reverb(grunt * 1.3 + whoosh, 0.35, 0.2, 22)
def boss_slam(i):
    d = 1.8; n = int(d * SR); t = t_(d)
    boom = np.sin(2 * math.pi * (70 * np.exp(-t * 6) + 34 + 4 * i) * t) * env(n, 0.002, 0.55)
    crunch = bp(noise(d), 300, 2500) * env(n, 0.001, 0.12) * 1.2
    gravel = np.zeros(n)
    for k in range(30):
        s0 = int(rng.uniform(0.04, 0.9) * SR); m = 500
        gravel[s0:s0 + m] += bp(rng.normal(size=m), 900, 4000) * np.exp(-np.arange(m) / 90) * rng.uniform(0.05, 0.25)
    return reverb(boom * 1.4 + crunch + gravel, 0.55, 0.3, 23 + i)
def boss_hit(i):
    d = 0.5; n = int(d * SR); t = t_(d)
    thud = np.sin(2 * math.pi * (90 * np.exp(-t * 14) + 48) * t) * env(n, 0.001, 0.2)
    meat = bp(noise(d), 250 + 60 * i, 1600) * env(n, 0.001, 0.12) * 1.4
    clang = sum(np.sin(2 * math.pi * f * t) * np.exp(-t * 9) for f in (311 + 20 * i, 466, 740)) * 0.08
    return reverb(thud + meat + clang, 0.3, 0.2, 30 + i)
def boss_transform():
    d = 3.0; n = int(d * SR); t = t_(d)
    growl = sweep_bp(noise(d), 90, 420, 1.25) * (0.6 + 0.4 * np.sin(2 * math.pi * 23 * t)) * env(n, 0.3, 2.2, 1.6)
    tear = bp(noise(d), 700, 3500) * env(n, 0.001, 0.5, 3) * (t > 0.2) * 0.6
    sub = np.sin(2 * math.pi * 38 * t) * env(n, 0.5, 2.5, 1.2) * 0.6
    return reverb(growl * 1.3 + tear + sub, 0.9, 0.4, 33)
def boss_death():
    d = 4.5; n = int(d * SR); t = t_(d)
    wail = sweep_bp(noise(d), 600, 90, 1.3) * env(n, 0.05, 3.5, 1.3) * (0.7 + 0.3 * np.sin(2 * math.pi * 6 * t))
    bell = sum(np.sin(2 * math.pi * f * (1 - 0.06 * t / d) * t) * np.exp(-t * dc) * a for f, dc, a in [(98, 0.6, 1), (196.8, 0.9, 0.5), (262, 1.2, 0.35), (370, 1.6, 0.2)])
    fall = np.zeros(n)
    tt = t - 2.2; fall += (tt > 0) * np.sin(2 * math.pi * (60 * np.exp(-np.maximum(tt, 0) * 5) + 30) * tt) * np.exp(-np.maximum(tt, 0) * 3)
    fall += (tt > 0) * lp(noise(d), 500) * np.exp(-np.maximum(tt, 0) * 4) * 0.8
    return reverb(wail + bell * 0.5 + fall * 1.2, 1.0, 0.4, 34)
def ui_click(i):
    d = 0.12; n = int(d * SR); t = t_(d)
    tick = bp(noise(d), 1500 + 300 * i, 5000) * env(n, 0.0005, 0.02)
    body = np.sin(2 * math.pi * (420 + 60 * i) * t) * env(n, 0.001, 0.04) * 0.4
    return tick + body
def ui_buy():
    d = 1.1; n = int(d * SR); t = t_(d)
    out = np.zeros(n)
    for k, (s0, f) in enumerate([(0.0, 1046), (0.07, 1318), (0.14, 1568)]):
        tt = t - s0; m = tt > 0
        out += m * sum(np.sin(2 * math.pi * f * r * tt) * np.exp(-np.maximum(tt, 0) * (7 + 5 * j)) * a for j, (r, a) in enumerate([(1, 1), (2.76, 0.35), (5.4, 0.15)])) * 0.5
    clink = hp(noise(d), 3000) * env(n, 0.0005, 0.01) * 0.4
    return reverb(out + clink + np.sin(2 * math.pi * 110 * t) * env(n, 0.002, 0.25) * 0.3, 0.35, 0.3, 40)
def ui_deny():
    d = 0.35; n = int(d * SR); t = t_(d)
    return lp(noise(d), 500) * env(n, 0.002, 0.12) * 1.2 + np.sin(2 * math.pi * 92 * t) * env(n, 0.002, 0.2) * 0.6

# ---------------- ambience & music (stereo, looped)
def brown(d, seed):
    r = np.random.default_rng(seed); x = np.cumsum(r.normal(size=int(d * SR))); x = hp(x, 15); return x / np.max(np.abs(x))
def wind(d=32.0):
    out = []
    for ch in range(2):
        b = brown(d + 2, 10 + ch); t = t_(d + 2)
        lfo = 0.55 + 0.45 * np.sin(2 * math.pi * t / 9.0 + ch) * np.sin(2 * math.pi * t / 4.1 + 2 * ch)
        gust = sweep_bp(np.random.default_rng(20 + ch).normal(size=len(t)), 300, 900, 2.5) * (0.5 + 0.5 * np.sin(2 * math.pi * t / 6.3 + ch)) ** 3 * 0.4
        out.append(_loop(lp(b, 700) * lfo + gust, 2 * SR))
    return out
def fire(d=24.0):
    out = []
    for ch in range(2):
        r = np.random.default_rng(30 + ch); n = int((d + 2) * SR)
        roar = lp(r.normal(size=n), 250) * 0.6
        crack = np.zeros(n)
        for k in range(int(d * 30)):
            s = r.integers(0, n - 400); m = r.integers(60, 400)
            crack[s:s + m] += hp(r.normal(size=m), 1500) * np.exp(-np.arange(m) / (m / 5)) * r.uniform(0.1, 1.0) ** 2
        hiss = hp(r.normal(size=n), 3000) * 0.04
        out.append(_loop(roar * 0.5 + crack * 1.3 + hiss, 2 * SR))
    return out
def note(f, d, kind="pluck"):
    t = t_(d); n = len(t)
    if kind == "pluck":  # dark lute-ish
        y = sum(np.sin(2 * math.pi * f * h * t) / h ** 1.3 * np.exp(-t * (2.5 + h * 0.9)) for h in range(1, 7))
        return y * env(n, 0.003, d, 1)
    if kind == "bell":
        y = sum(np.sin(2 * math.pi * f * r * t) * np.exp(-t * dc) * a for r, dc, a in [(1, 0.6, 1), (2.0, 0.9, 0.5), (2.76, 1.3, 0.4), (5.4, 2.4, 0.2), (8.9, 3.5, 0.1)])
        return y * env(n, 0.002, d, 1)
def pad(freqs, d, seed, bright=900):
    r = np.random.default_rng(seed); t = t_(d); y = np.zeros(len(t))
    for f in freqs:
        for det in (-0.25, 0.0, 0.31):
            ph = r.uniform(0, 2 * math.pi)
            y += signal.sawtooth(2 * math.pi * (f + det) * t + ph) * 0.2
    return lp(y, bright, 3)
def music(kind, d=64.0):
    n = int((d + 3) * SR); L = np.zeros(n); R = np.zeros(n); t = t_(d + 3)
    root = 55.0  # A1
    if kind == "hub":
        prog = [(0, 3, 7), (-4, 0, 3), (-2, 2, 5), (-5, -2, 2)]  # Am, F, G, Em-ish
        bar = d / 8
        for k in range(9):
            ch = prog[k % 4]; s = int(k * bar * SR)
            p = pad([root * 2 * 2 ** (c / 12) for c in ch], bar + 3, k, 700) * env(int((bar + 3) * SR), 1.5, bar + 2, 2.5)
            e = min(n, s + len(p)); L[s:e] += p[:e - s] * 0.5; R[s:e] += p[:e - s] * 0.5
        scale = [0, 2, 3, 5, 7, 8, 10, 12]
        r = np.random.default_rng(5)
        tt = 0.5
        while tt < d:
            deg = scale[r.integers(0, 8)]; f = root * 8 * 2 ** (deg / 12)
            y = note(f, 2.5, "pluck") * r.uniform(0.25, 0.5); s = int(tt * SR); e = min(n, s + len(y))
            pan = r.uniform(0.3, 0.7); L[s:e] += y[:e - s] * (1 - pan); R[s:e] += y[:e - s] * pan
            tt += r.choice([0.75, 1.5, 1.5, 2.25, 3.0])
        drone = np.sin(2 * math.pi * root * t) * 0.25 + np.sin(2 * math.pi * root * 1.5 * t) * 0.1
        L += drone; R += drone
    else:  # route: dissonant, distant bells, slow heartbeat
        d1 = pad([root, root * 2 ** (1 / 12) * 2, root * 3 * 2 ** (6 / 12) / 2], d + 3, 9, 420)
        swell = 0.6 + 0.4 * np.sin(2 * math.pi * t / 16)
        L += d1 * swell * 0.7; R += pad([root * 1.002, root * 2.12, root * 2.83], d + 3, 10, 420) * swell * 0.7
        r = np.random.default_rng(8); tt = 3.0
        while tt < d:
            f = root * 4 * 2 ** (r.choice([0, 1, 6, 7, 10]) / 12)
            y = note(f, 5.0, "bell") * r.uniform(0.12, 0.25); s = int(tt * SR); e = min(n, s + len(y))
            pan = r.uniform(0.15, 0.85); L[s:e] += y[:e - s] * (1 - pan); R[s:e] += y[:e - s] * pan
            tt += r.uniform(5, 11)
        hb = np.zeros(n)
        for s0 in np.arange(0, d, 1.6):
            for off, a in ((0, 1), (0.24, 0.6)):
                tt0 = t - s0 - off; m = (tt0 > 0) & (tt0 < 0.3)
                hb += m * np.sin(2 * math.pi * 48 * tt0) * np.exp(-np.maximum(tt0, 0) * 16) * a
        L += hb * 0.35; R += hb * 0.35
    L = reverb(L, 1.2, 0.35, 1)[:n]; R = reverb(R, 1.2, 0.35, 2)[:n]
    return [_loop(L, 3 * SR), _loop(R, 3 * SR)]

if GROUP in ("all", "sfx", "boss"):
    for i in range(3): save(SFX, f"BossSwing_{i}", boss_swing(i), 0.8)
    save(SFX, "BossCharge", boss_charge(), 0.85); save(SFX, "BossLeap", boss_leap(), 0.75)
    for i in range(2): save(SFX, f"BossSlam_{i}", boss_slam(i), 0.95)
    for i in range(3): save(SFX, f"BossHit_{i}", boss_hit(i), 0.85)
    save(SFX, "BossTransform", boss_transform(), 0.9); save(SFX, "BossDeath", boss_death(), 0.95)
    for i in range(2): save(SFX, f"UiClick_{i}", ui_click(i), 0.5)
    save(SFX, "UiBuy", ui_buy(), 0.7); save(SFX, "UiDeny", ui_deny(), 0.6)

if GROUP in ("all", "sfx"):
    for i in range(3): save(SFX, f"Swing_{i}", swing(i), 0.7)
    for i in range(3): save(SFX, f"HitFlesh_{i}", flesh(i), 0.85)
    for i in range(2): save(SFX, f"Kill_{i}", flesh(i, True), 0.95)
    for i in range(2): save(SFX, f"HitWood_{i}", wood(i), 0.8)
    for i in range(2): save(SFX, f"HeroHurt_{i}", hurt(i), 0.9)
    for i in range(4): save(SFX, f"Step_{i}", step(i), 0.5)
    for i in range(3): save(SFX, f"EnemyStep_{i}", enemy_step(i), 0.5)
    save(SFX, "Land", land(), 0.7); save(SFX, "Jump", jump(), 0.55); save(SFX, "Flap", flap(), 0.5)
    save(SFX, "BlastFuse", fuse(), 0.6); save(SFX, "Blast", blast(), 0.95)
    save(SFX, "Respawn", respawn(), 0.85)
    for i in range(3): save(SFX, f"Pickup_{i}", pickup(i), 0.45)
    save(SFX, "TraceDrop", trace_drop(), 0.85); save(SFX, "TracePickup", trace_pickup(), 0.8)
    save(SFX, "ZoneCard", zone_card(), 0.7)
if GROUP in ("all", "amb"):
    w = wind(); save(AMB, "Wind", w[0], 0.6, w[1])
    f = fire(); save(AMB, "Fire", f[0], 0.6, f[1])
if GROUP in ("all", "music"):
    m = music("hub"); save(AMB, "MusicHub", m[0], 0.7, m[1])
    m = music("route"); save(AMB, "MusicRoute", m[0], 0.7, m[1])
