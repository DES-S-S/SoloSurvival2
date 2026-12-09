"""Props for the faded palette (18 px = 1 m):
  bush_round / bush_berry / bush_flower / bush_dry / bush_fern / bush_tallgrass .png   small bushes (base at bottom centre)
  car_suv.png          old SUV, side view facing left (3/4 top-down style)
  fuel_pump.png        petrol pump
  canopy.png           petrol station canopy roof seen from above
  icon_jerrycan.png    16x16 inventory icon (also used on the floor)
"""
import math, os, sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter


def C(r, g, b, a=255):
    return np.array([r, g, b, a], np.float32)


def save(a, path):
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA").save(path)


def blobs(w, h, circles):
    yy, xx = np.mgrid[0:h, 0:w]
    m = np.zeros((h, w), bool)
    for cx, cy, r in circles:
        m |= (xx - cx) ** 2 + ((yy - cy) * 1.15) ** 2 <= r * r
    return m


def paint(a, mask, pal, seed, light=(-0.6, -0.8), clump=1.6):
    rr = np.random.default_rng(seed)
    h, w = mask.shape
    yy, xx = np.mgrid[0:h, 0:w]
    ys, xs = np.nonzero(mask)
    cx, cy = xs.mean(), ys.mean()
    rad = max(xs.max() - xs.min(), ys.max() - ys.min()) / 2 + 1
    n = gaussian_filter(rr.standard_normal((h, w)), clump)
    n = (n - n.min()) / (np.ptp(n) + 1e-6)
    d = ((xx - cx) * light[0] + (yy - cy) * light[1]) / rad
    edge = gaussian_filter(mask.astype(float), 1.0)
    v = 0.5 + 0.38 * d + 0.5 * (n - 0.5) - (1 - edge) * 0.55
    f = rr.random((h, w))
    for y, x in zip(ys, xs):
        t = v[y, x] + (f[y, x] - 0.5) * 0.14
        a[y, x] = pal[int(np.clip(t * (len(pal) - 1) + 0.5, 0, len(pal) - 1))]


def contact(a, y, x0, x1):
    for x in range(x0, x1 + 1):
        if a[y, x, 3] == 0: a[y, x] = C(34, 38, 24, 110)


LEAF = [C(30, 36, 20), C(40, 49, 24), C(52, 63, 29), C(66, 78, 34), C(82, 94, 42), C(100, 110, 54)]
DRY = [C(52, 46, 30), C(68, 60, 36), C(86, 76, 44), C(104, 94, 56), C(124, 112, 72)]
FERN = [C(30, 40, 22), C(42, 56, 26), C(58, 74, 32), C(76, 92, 40), C(96, 110, 52)]


def bush_round(seed=1, w=40, h=34):
    rr = np.random.default_rng(seed)
    a = np.zeros((h, w, 4), np.float32)
    c = [(w / 2, h / 2 + 1, 13)] + [(w / 2 + rr.uniform(-11, 11), h / 2 + rr.uniform(-6, 5), rr.uniform(6, 9)) for _ in range(7)]
    m = blobs(w, h, c) & (np.mgrid[0:h, 0:w][0] < h - 2)
    paint(a, m, LEAF, seed)
    contact(a, h - 2, w // 2 - 10, w // 2 + 10)
    return a


def bush_berry(seed=2):
    a = bush_round(seed, 36, 30)
    rr = np.random.default_rng(seed + 50)
    ys, xs = np.nonzero(a[..., 3] > 200)
    for _ in range(18):
        i = rr.integers(0, len(xs))
        y, x = ys[i], xs[i]
        a[y, x] = C(138, 52, 46);
        if y + 1 < a.shape[0] and a[y + 1, x, 3] > 0: a[y + 1, x] = C(92, 36, 34)
    return a


def bush_flower(seed=3):
    a = bush_round(seed, 38, 30)
    rr = np.random.default_rng(seed + 60)
    ys, xs = np.nonzero(a[..., 3] > 200)
    for _ in range(26):
        i = rr.integers(0, len(xs))
        y, x = ys[i], xs[i]
        a[y, x] = C(204, 196, 184) if rr.random() < 0.6 else C(186, 152, 166)
    return a


def bush_dry(seed=4, w=34, h=28):
    rr = np.random.default_rng(seed)
    a = np.zeros((h, w, 4), np.float32)
    c = [(w / 2 + rr.uniform(-9, 9), h / 2 + rr.uniform(-5, 4), rr.uniform(5, 8)) for _ in range(8)]
    m = blobs(w, h, c) & (np.mgrid[0:h, 0:w][0] < h - 2)
    m &= ~(gaussian_filter(rr.standard_normal((h, w)), 1.0) > 0.5)   # sparse, twiggy
    paint(a, m, DRY, seed)
    for _ in range(6):   # twigs
        x, y = w / 2 + rr.uniform(-3, 3), h - 3
        ang = rr.uniform(-2.4, -0.7)
        for i in range(rr.integers(6, 11)):
            xi, yi = int(x + math.cos(ang) * i), int(y + math.sin(ang) * i)
            if 0 <= xi < w and 0 <= yi < h: a[yi, xi] = C(70, 56, 40)
    contact(a, h - 2, w // 2 - 8, w // 2 + 8)
    return a


def bush_fern(seed=5, w=36, h=28):
    rr = np.random.default_rng(seed)
    a = np.zeros((h, w, 4), np.float32)
    bx, by = w / 2, h - 3
    for k in range(9):
        ang = -math.pi / 2 + (k - 4) * 0.33 + rr.uniform(-0.08, 0.08)
        ln = rr.uniform(13, 20)
        for i in range(int(ln)):
            t = i / ln
            x = bx + math.cos(ang) * i + math.sin(t * 3) * 0.5
            y = by + math.sin(ang) * i * 1.1 + t * t * 2      # fronds droop
            col = FERN[min(4, 1 + int((1 - t) * 3 + rr.uniform(0, 1.2)))]
            for s in (-1, 1):   # leaflets
                lx, ly = int(x + s * (1 + (1 - t) * 2) * math.sin(ang + 1.57)), int(y + s * 0.6)
                if 0 <= lx < w and 0 <= ly < h: a[ly, lx] = FERN[max(0, min(4, int((1 - t) * 3)))]
            if 0 <= int(x) < w and 0 <= int(y) < h: a[int(y), int(x)] = col
    contact(a, h - 2, w // 2 - 7, w // 2 + 7)
    return a


def bush_tallgrass(seed=6, w=30, h=30):
    rr = np.random.default_rng(seed)
    a = np.zeros((h, w, 4), np.float32)
    for k in range(26):
        x0 = w / 2 + rr.normal(0, 4)
        lean = rr.uniform(-0.35, 0.35)
        ln = rr.uniform(12, 26)
        dry = rr.random() < 0.35
        for i in range(int(ln)):
            t = i / ln
            x, y = int(x0 + lean * i + lean * t * t * 6), int(h - 3 - i)
            if 0 <= x < w and 0 <= y < h:
                c = (DRY if dry else FERN)[min(4, int(t * 4 + rr.uniform(0, 1)))]
                a[y, x] = c
    contact(a, h - 2, w // 2 - 6, w // 2 + 6)
    return a


# ---------------------------------------------------------------- vehicles and petrol station
def car_suv(w=140, h=66):
    """Old faded SUV, side view facing left, slightly seen from above (roof strip visible)."""
    a = np.zeros((h, w, 4), np.float32)
    body, body_d, body_l = C(98, 108, 94), C(72, 80, 70), C(126, 134, 118)
    rust = C(122, 84, 56)
    glass, glass_l = C(46, 58, 62), C(104, 122, 126)
    tyre, rim = C(28, 28, 28), C(116, 116, 112)
    rr = np.random.default_rng(9)
    # roof strip seen from above
    for y in range(4, 14):
        for x in range(30, 112):
            a[y, x] = body_l if y < 6 else body
    for x in range(34, 108, 6):   # roof rack bars
        a[3:5, x:x + 2] = C(60, 60, 58)
    # cabin with windows
    for y in range(14, 30):
        k = (y - 14) / 16
        x0 = int(24 - k * 6)
        for x in range(x0, 116):
            a[y, x] = body
    for (x0, x1) in ((28, 52), (56, 82), (86, 110)):
        for y in range(16, 28):
            for x in range(x0 + (2 if x0 == 28 else 0) - int((y - 16) * 0.3 if x0 == 28 else 0), x1):
                a[y, x] = glass if (x + y) % 9 > 1 else glass_l
    # lower body
    for y in range(30, 52):
        for x in range(4, 136):
            c = body if y < 46 else body_d
            if y == 30: c = body_l
            a[y, x] = c
    a[34:38, 4:10] = C(196, 186, 140)        # headlight (front = left)
    a[34:38, 130:136] = C(140, 52, 44)       # tail light
    a[42:46, 2:14] = C(70, 70, 68)           # bumper
    a[42:46, 128:138] = C(70, 70, 68)
    a[38:40, 60:68] = C(52, 52, 50)          # door handle
    a[30:52, 84:86] = body_d                 # door line
    a[30:46, 54:56] = body_d
    # rust and dirt
    for _ in range(40):
        x, y = rr.integers(6, 134), rr.integers(40, 52)
        a[y, x] = rust
    for _ in range(10):
        x, y = rr.integers(20, 120), rr.integers(30, 46)
        a[y, x:x + 2] = rust
    # wheels
    for cx in (30, 108):
        for y in range(40, 64):
            for x in range(cx - 13, cx + 14):
                d = math.hypot(x - cx, (y - 52) * 1.0)
                if d <= 12: a[y, x] = tyre
                if d <= 6: a[y, x] = rim
                if d <= 2: a[y, x] = C(70, 70, 68)
        a[38:41, cx - 15:cx + 16] = body_d    # wheel arch
    # shadow under the car
    for x in range(8, 134):
        if a[64, x, 3] == 0: a[64, x] = C(30, 32, 24, 120)
        if a[65, x, 3] == 0: a[65, x] = C(30, 32, 24, 70)
    return a


def fuel_pump(w=18, h=30):
    a = np.zeros((h, w, 4), np.float32)
    a[2:28, 2:16] = C(156, 150, 138)
    a[2:6, 2:16] = C(150, 74, 60)            # faded red top
    a[8:14, 4:14] = C(52, 60, 62)            # display
    a[9:11, 5:13] = C(110, 130, 110)
    a[16:24, 12:15] = C(40, 40, 40)          # nozzle holster + hose
    a[24:28, 13:17] = C(40, 40, 40)
    a[26:28, 2:16] = C(110, 106, 98)
    a[28:30, 1:17] = C(30, 32, 24, 110)
    a[2:28, 15:16] = C(118, 112, 102)
    return a


def canopy(w=216, h=126):
    rr = np.random.default_rng(4)
    a = np.zeros((h, w, 4), np.float32)
    for y in range(h):
        for x in range(w):
            c = C(170, 168, 160) + rr.uniform(-5, 5)
            if (x // 24) % 2: c = c * np.array([.96, .96, .96, 1])
            a[y, x] = c
    a[0:8, :] = C(150, 76, 62)      # faded red fascia, front and back
    a[h - 10:h, :] = C(150, 76, 62)
    a[h - 10:h - 8, :] = C(176, 96, 80)
    for x in range(10, w - 10, 30):   # white stripe pieces (lettering long gone)
        a[h - 7:h - 4, x:x + 14] = C(206, 202, 192)
    for _ in range(20):               # stains
        x, y = rr.integers(10, w - 10), rr.integers(12, h - 14)
        a[y:y + 3, x:x + rr.integers(3, 9)] = C(130, 124, 112)
    a[:, 0:2] = C(120, 116, 108); a[:, w - 2:w] = C(120, 116, 108)
    return a


def jerrycan(w=16, h=16):
    a = np.zeros((h, w, 4), np.float32)
    red, red_d, red_l = C(150, 62, 48), C(108, 44, 36), C(176, 88, 70)
    a[3:15, 3:13] = red
    a[3:15, 12:13] = red_d; a[14:15, 3:13] = red_d; a[3:4, 3:13] = red_l
    a[1:3, 4:9] = C(60, 60, 58)        # handle
    a[2:3, 10:12] = C(170, 160, 120)   # spout cap
    for y in range(5, 13):             # embossed X
        a[y, 3 + (y - 5)] = red_d; a[y, 12 - (y - 5) - 1] = red_d
    return a


if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for n, f in (("round", bush_round), ("berry", bush_berry), ("flower", bush_flower), ("dry", bush_dry), ("fern", bush_fern), ("tallgrass", bush_tallgrass)):
        save(f(), os.path.join(out, f"bush_{n}.png"))
    save(car_suv(), os.path.join(out, "car_suv.png"))
    save(fuel_pump(), os.path.join(out, "fuel_pump.png"))
    save(canopy(), os.path.join(out, "canopy.png"))
    save(jerrycan(), os.path.join(out, "icon_jerrycan.png"))
    print("ok")
