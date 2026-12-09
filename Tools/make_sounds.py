"""Synthesizes the pistol sounds (CC0, made from scratch): shot, magazine out, magazine in, slide, dry click."""
import sys, os
import numpy as np
from scipy.signal import butter, sosfilt
from scipy.io import wavfile

SR = 44100
rng = np.random.default_rng(7)


def t_axis(sec):
    return np.arange(int(SR * sec)) / SR


def bp(x, lo, hi, order=4):
    return sosfilt(butter(order, [lo, hi], btype="band", fs=SR, output="sos"), x)


def lp(x, f, order=4):
    return sosfilt(butter(order, f, btype="low", fs=SR, output="sos"), x)


def hp(x, f, order=4):
    return sosfilt(butter(order, f, btype="high", fs=SR, output="sos"), x)


def env(t, attack, tau):
    a = np.clip(t / max(attack, 1e-6), 0, 1)
    return a * np.exp(-np.maximum(t - attack, 0) / tau)


def place(dst, src, at):
    i = int(at * SR)
    n = min(len(src), len(dst) - i)
    dst[i:i + n] += src[:n]


def norm(x, peak=0.89):
    return x / (np.max(np.abs(x)) + 1e-9) * peak


def save(path, x):
    wavfile.write(path, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))


def metal_ping(sec, freqs, tau, amp=1.0):
    t = t_axis(sec)
    y = np.zeros_like(t)
    for i, f in enumerate(freqs):
        y += np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) * np.exp(-t / (tau / (1 + i * 0.4))) / (1 + i * 0.5)
    return y * amp


def click(sec=0.03, lo=1800, hi=7000, tau=0.004):
    t = t_axis(sec)
    return bp(rng.standard_normal(len(t)), lo, hi) * env(t, 0.0003, tau)


def shot():
    dur = 1.4
    t = t_axis(dur)
    out = np.zeros_like(t)
    n = rng.standard_normal(len(t))
    # 1. supersonic crack: very short bright noise burst
    out += hp(n, 2500) * env(t, 0.0002, 0.006) * 1.4
    # 2. muzzle blast body: mid noise with a fast decay
    out += bp(n, 300, 2500) * env(t, 0.0005, 0.035) * 1.6
    # 3. low thump: sine sweep 140 -> 45 Hz
    f = 45 + 95 * np.exp(-t / 0.03)
    ph = 2 * np.pi * np.cumsum(f) / SR
    out += np.sin(ph) * env(t, 0.001, 0.09) * 1.2
    # 4. slide / mechanism click right after the shot
    place(out, click(0.03, 2000, 8000, 0.003) * 0.35, 0.045)
    place(out, metal_ping(0.12, [2900, 4600, 6900], 0.02, 0.12), 0.05)
    # 5. outdoor tail: low-passed noise with slow decay + a couple of echoes off the houses
    tail = lp(n, 1200) * env(t, 0.01, 0.28) * 0.35
    out += tail
    dry = out.copy()
    for delay, g in ((0.11, 0.28), (0.23, 0.16), (0.37, 0.09)):
        place(out, lp(dry, 1800) * g, delay)
    out = np.tanh(out * 1.8)  # a bit of saturation for punch
    fade = np.ones_like(t)
    fade[-int(0.2 * SR):] = np.linspace(1, 0, int(0.2 * SR))
    return norm(out * fade)


def mag_out():
    y = np.zeros(int(SR * 0.35))
    place(y, click(0.03, 1200, 6000, 0.005), 0.0)                 # release button
    t = t_axis(0.18)
    slide = bp(rng.standard_normal(len(t)), 1500, 5000) * env(t, 0.01, 0.05) * 0.4
    place(y, slide, 0.02)                                         # magazine slides out
    place(y, metal_ping(0.15, [1700, 3100], 0.03, 0.25), 0.03)
    return norm(y, 0.7)


def mag_in():
    y = np.zeros(int(SR * 0.3))
    t = t_axis(0.08)
    place(y, bp(rng.standard_normal(len(t)), 1000, 4500) * env(t, 0.005, 0.02) * 0.4, 0.0)
    place(y, click(0.04, 600, 5000, 0.008) * 1.3, 0.06)            # clack
    place(y, metal_ping(0.2, [1300, 2400, 3900], 0.04, 0.35), 0.06)
    return norm(y, 0.8)


def slide_rack():
    y = np.zeros(int(SR * 0.4))
    t = t_axis(0.09)
    pull = bp(rng.standard_normal(len(t)), 1800, 6000) * env(t, 0.02, 0.03) * 0.5
    place(y, click(0.03, 1500, 7000, 0.004), 0.0)
    place(y, pull, 0.01)
    place(y, click(0.05, 800, 6000, 0.007) * 1.4, 0.12)           # slide snaps forward
    place(y, metal_ping(0.25, [2100, 3500, 5600], 0.05, 0.4), 0.12)
    return norm(y, 0.8)


def dry_fire():
    y = np.zeros(int(SR * 0.15))
    place(y, click(0.03, 2500, 9000, 0.003), 0.0)
    place(y, metal_ping(0.1, [3800, 6100], 0.015, 0.2), 0.0)
    return norm(y, 0.6)


def whoosh():
    dur = 0.32
    t = t_axis(dur)
    n = rng.standard_normal(len(t))
    # band-passed noise whose band sweeps up and down = air moving past the blade
    out = np.zeros_like(t)
    for lo, hi, g in ((300, 900, 0.6), (700, 1800, 0.8), (1500, 3500, 0.5)):
        out += bp(n, lo, hi, 2) * g
    shape = np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 2.2
    return norm(out * shape, 0.7)


def melee_hit():
    dur = 0.35
    t = t_axis(dur)
    n = rng.standard_normal(len(t))
    out = lp(n, 900) * env(t, 0.001, 0.03) * 1.5                 # dull body impact
    f = 60 + 90 * np.exp(-t / 0.02)
    out += np.sin(2 * np.pi * np.cumsum(f) / SR) * env(t, 0.001, 0.06) * 1.3   # low thump
    out += bp(n, 1500, 5000) * env(t, 0.0005, 0.008) * 0.5      # crack
    out += lp(n, 2500) * env(t, 0.02, 0.07) * 0.25               # wet tail
    return norm(np.tanh(out * 1.5), 0.85)


def creak(dur, f0, f1, rough=0.6):
    """Stick-slip creak: a train of short pulses whose rate glides from f0 to f1, through a wooden body."""
    n = int(SR * dur)
    t = np.arange(n) / SR
    f = f0 + (f1 - f0) * (t / dur) + 25 * np.sin(2 * np.pi * 3.1 * t)
    ph = np.cumsum(f) / SR
    pulses = (np.diff(np.floor(ph), prepend=0) > 0).astype(float)
    pulses *= 1 + rough * rng.standard_normal(n)
    y = np.zeros(n)
    for fr, g in ((680, 1.0), (1350, .6), (2400, .35)):
        y += bp(pulses, fr * .85, fr * 1.15, 2) * g
    shape = np.sin(np.pi * np.clip(t / dur, 0, 1)) ** .7
    return y * shape


def latch(metal=False):
    y = np.zeros(int(SR * 0.25))
    place(y, click(0.03, 1500, 7000, 0.004), 0.0)
    place(y, metal_ping(0.18, [1900, 3300, 5100] if metal else [1200, 2600], 0.03, 0.5 if metal else 0.25), 0.0)
    return y


def door_sound(open_, metal):
    dur = 1.0
    y = np.zeros(int(SR * dur))
    if open_:
        place(y, latch(metal) * 0.8, 0.0)
        place(y, creak(0.6, 260 if not metal else 180, 420 if not metal else 300) * (0.9 if not metal else 0.6), 0.08)
        if metal: place(y, metal_ping(0.6, [420, 760, 1330], 0.15, 0.25), 0.1)
    else:
        place(y, creak(0.35, 380, 260) * 0.6, 0.0)
        t = t_axis(0.3)
        thud = lp(rng.standard_normal(len(t)), 300 if not metal else 700) * env(t, 0.001, 0.05)
        thud += np.sin(2 * np.pi * (70 if not metal else 110) * t) * env(t, 0.001, 0.08)
        place(y, thud * 1.4, 0.36)
        place(y, latch(metal), 0.38)
        if metal: place(y, metal_ping(0.7, [310, 590, 1120, 2050], 0.2, 0.5), 0.36)
    return norm(np.tanh(y * 1.2), 0.85)


def refuel():
    """Petrol poured from a jerrycan: liquid noise with glugs."""
    dur = 2.2
    t = t_axis(dur)
    n = rng.standard_normal(len(t))
    flow = bp(n, 400, 2200) * 0.25 * np.clip(t / 0.15, 0, 1) * np.clip((dur - t) / 0.3, 0, 1)
    y = flow
    tt = 0.05
    while tt < dur - 0.3:
        g = t_axis(0.09)
        f = 180 + rng.uniform(-30, 60) + 400 * g
        glug = np.sin(2 * np.pi * np.cumsum(f) / SR) * env(g, 0.005, 0.03)
        place(y, glug * 0.8, tt)
        tt += rng.uniform(0.18, 0.3)
    place(y, click(0.03, 1500, 6000, 0.004) * 0.6, 0.0)       # cap off
    return norm(y, 0.8)


def engine_drive():
    """Starter crank, engine catches, revs up and drives away into the distance."""
    dur = 5.0
    t = t_axis(dur)
    y = np.zeros_like(t)
    # starter: 0 .. 0.9 s
    crank = t_axis(0.9)
    pulses = (np.sin(2 * np.pi * 11 * crank) > 0.6).astype(float)
    starter = lp(pulses * rng.standard_normal(len(crank)) * 0.4 + np.sin(2 * np.pi * 170 * crank) * 0.15, 900) * 1.4
    place(y, starter, 0.0)
    # engine from 0.8 s: firing frequency rises (idle -> rev -> drive), then fades out with distance
    te = t[int(0.8 * SR):] - 0.8
    f = 28 + 18 * np.clip(te / 0.4, 0, 1) + 45 * np.clip((te - 1.1) / 1.2, 0, 1)
    ph = 2 * np.pi * np.cumsum(f) / SR
    eng = np.zeros_like(te)
    for k, g in ((1, 1.0), (2, 0.6), (3, 0.35), (4, 0.2), (6, 0.12)):
        eng += np.sin(ph * k) * g
    eng += bp(rng.standard_normal(len(te)), 80, 600) * 0.4 * (0.5 + 0.5 * np.sin(ph))   # rough combustion
    eng = lp(eng, 1400)
    vol = np.clip(te / 0.1, 0, 1) * np.clip(1 - (te - 2.0) / 2.2, 0, 1) ** 1.6       # drives away
    tyres = lp(rng.standard_normal(len(te)), 500) * 0.25 * np.clip((te - 1.2) / 0.8, 0, 1) * np.clip(1 - (te - 2.0) / 2.2, 0, 1)
    y[int(0.8 * SR):] += np.tanh(eng * 0.9) * vol + tyres
    return norm(y, 0.85)


if __name__ == "__main__":
    d = sys.argv[1]
    os.makedirs(d, exist_ok=True)
    save(os.path.join(d, "pistol_shot.wav"), shot())
    save(os.path.join(d, "pistol_mag_out.wav"), mag_out())
    save(os.path.join(d, "pistol_mag_in.wav"), mag_in())
    save(os.path.join(d, "pistol_slide.wav"), slide_rack())
    save(os.path.join(d, "pistol_dry.wav"), dry_fire())
    save(os.path.join(d, "melee_whoosh.wav"), whoosh())
    save(os.path.join(d, "melee_hit.wav"), melee_hit())
    for op in (True, False):
        for metal in (False, True):
            save(os.path.join(d, f"door_{'open' if op else 'close'}_{'metal' if metal else 'wood'}.wav"), door_sound(op, metal))
    save(os.path.join(d, "refuel.wav"), refuel())
    save(os.path.join(d, "engine_drive.wav"), engine_drive())
    print("ok")
