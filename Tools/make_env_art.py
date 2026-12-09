"""Environment art (18 px = 1 m):
  tree_oak_a/b.png, tree_birch.png   deciduous: warm yellow-green crowns
  tree_spruce_a/b.png, tree_pine.png coniferous: cool dark blue-green
  blob_shadow.png                    soft shadow under characters
Every tree sprite stands on its trunk base at the bottom centre (2 px above the bottom edge).
"""
import math, os, sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

R = np.random.default_rng(11)


def C(r, g, b, a=255):
    return np.array([r, g, b, a], np.float32)


def save(a, path):
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA").save(path)


def blob_mask(w, h, circles):
    yy, xx = np.mgrid[0:h, 0:w]
    m = np.zeros((h, w), bool)
    for cx, cy, r in circles:
        m |= (xx - cx) ** 2 + (yy - cy) ** 2 <= r * r
    return m


def shade_crown(a, mask, pal, light=(-0.6, -0.8), clump=3.0, seed=0):
    """Leafy crown: clumps lit from the top-left, dark gaps, rim shadow at the bottom right."""
    rr = np.random.default_rng(seed)
    h, w = mask.shape
    yy, xx = np.mgrid[0:h, 0:w]
    ys, xs = np.nonzero(mask)
    cx, cy = xs.mean(), ys.mean()
    rad = max(xs.max() - xs.min(), ys.max() - ys.min()) / 2
    # leaf clumps: noise with blobs
    n = gaussian_filter(rr.standard_normal((h, w)), clump)
    n = (n - n.min()) / (np.ptp(n) + 1e-6)
    # lighting from the crown's centre direction
    lx, ly = light
    d = ((xx - cx) * lx + (yy - cy) * ly) / rad          # +1 toward the light
    edge = gaussian_filter(mask.astype(float), 1.2)       # soft inner edge
    v = 0.55 + 0.35 * d + 0.45 * (n - 0.5) - (1 - edge) * 0.5
    fine = rr.random((h, w))
    for y, x in zip(ys, xs):
        t = v[y, x] + (fine[y, x] - 0.5) * 0.12
        idx = int(np.clip(t * (len(pal) - 1) + 0.5, 0, len(pal) - 1))
        a[y, x] = pal[idx]
    # sparkle highlights on the lit side
    for _ in range(int(len(xs) * 0.03)):
        i = rr.integers(0, len(xs))
        y, x = ys[i], xs[i]
        if d[y, x] > 0.2: a[y, x] = pal[-1]


def trunk(a, x0, y0, w, h, col, dark, light):
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            c = col.copy()
            if x == x0: c = light
            elif x == x0 + w - 1: c = dark
            elif (x * 3 + y * 7) % 11 == 0: c = dark
            a[y, x] = c


def ground_contact(a, cx, y, w):
    for x in range(cx - w, cx + w + 1):
        if 0 <= x < a.shape[1] and a[y, x, 3] == 0:
            a[y, x] = C(36, 40, 26, 120)


DECID = [C(34, 40, 22), C(46, 56, 27), C(60, 72, 32), C(76, 90, 38), C(94, 106, 46), C(114, 124, 60), C(138, 142, 82)]
BIRCH = [C(56, 66, 32), C(74, 86, 40), C(94, 106, 50), C(116, 126, 62), C(138, 144, 82), C(160, 162, 106)]
SPRUCE = [C(20, 28, 26), C(28, 39, 34), C(37, 50, 42), C(48, 62, 50), C(62, 76, 60), C(80, 92, 74)]
PINE = [C(24, 32, 24), C(34, 45, 32), C(46, 58, 40), C(60, 72, 50), C(78, 88, 62)]


def oak(seed, w=64, h=74):
    rr = np.random.default_rng(seed)
    a = np.zeros((h, w, 4), np.float32)
    trunk(a, w // 2 - 3, h - 20, 6, 18, C(86, 70, 54), C(58, 46, 36), C(108, 90, 70))
    # roots
    for dx in (-4, -3, 3, 4):
        a[h - 3, w // 2 + dx] = C(72, 58, 44)
    circles = [(w / 2, 26, 22)]
    for _ in range(9):
        ang = rr.uniform(0, 2 * math.pi)
        r = rr.uniform(8, 13)
        circles.append((w / 2 + math.cos(ang) * rr.uniform(10, 18), 26 + math.sin(ang) * rr.uniform(8, 14), r))
    mask = blob_mask(w, h, circles) & (np.mgrid[0:h, 0:w][0] < h - 14)
    shade_crown(a, mask, DECID, seed=seed)
    ground_contact(a, w // 2, h - 2, 4)
    return a


def birch(seed, w=48, h=78):
    rr = np.random.default_rng(seed)
    a = np.zeros((h, w, 4), np.float32)
    # white trunk with black marks
    for y in range(18, h - 2):
        for x in range(w // 2 - 2, w // 2 + 2):
            c = C(206, 202, 190) if x < w // 2 + 1 else C(164, 160, 150)
            a[y, x] = c
        if rr.random() < 0.22:
            x = w // 2 - 2 + rr.integers(0, 3)
            a[y, x] = C(36, 34, 32); a[y, x + 1] = C(60, 58, 54)
    circles = [(w / 2 + rr.uniform(-6, 6), rr.uniform(14, 40), rr.uniform(7, 11)) for _ in range(10)]
    mask = blob_mask(w, h, circles) & (np.mgrid[0:h, 0:w][0] < h - 18)
    # airy crown: holes
    holes = gaussian_filter(rr.standard_normal((h, w)), 1.4) > 0.55
    mask &= ~holes
    shade_crown(a, mask, BIRCH, clump=2.0, seed=seed)
    ground_contact(a, w // 2, h - 2, 3)
    return a


def spruce(seed, w=44, h=82):
    rr = np.random.default_rng(seed)
    a = np.zeros((h, w, 4), np.float32)
    trunk(a, w // 2 - 2, h - 12, 4, 10, C(80, 64, 50), C(54, 42, 34), C(98, 82, 64))
    yy, xx = np.mgrid[0:h, 0:w]
    mask = np.zeros((h, w), bool)
    tiers = 7
    top, base = 3, h - 10
    for i in range(tiers):
        t0 = top + (base - top) * i / tiers
        t1 = top + (base - top) * (i + 1.35) / tiers
        half = 3 + (w / 2 - 3) * (i + 1) / tiers
        # each tier: triangle with jagged lower edge
        for y in range(int(t0), min(int(t1), base)):
            k = (y - t0) / (t1 - t0)
            hw = half * k + rr.uniform(-1, 1)
            mask[y, int(w / 2 - hw):int(w / 2 + hw) + 1] = True
    shade_crown(a, mask, SPRUCE, light=(-0.8, -0.3), clump=1.5, seed=seed)
    # tier shadow lines
    for i in range(1, tiers):
        y = int(top + (base - top) * (i + 1.0) / tiers)
        for x in range(w):
            if mask[y, x] and rr.random() < 0.8: a[y, x] = SPRUCE[0]
    ground_contact(a, w // 2, h - 2, 3)
    return a


def pine(seed, w=50, h=88):
    rr = np.random.default_rng(seed)
    a = np.zeros((h, w, 4), np.float32)
    # tall orange-brown trunk
    for y in range(24, h - 2):
        for x in range(w // 2 - 2, w // 2 + 2):
            c = C(146, 104, 76) if x < w // 2 else C(110, 80, 60)
            if y > h - 20: c = c * np.array([.8, .8, .8, 1])
            a[y, x] = c
    a[40, w // 2 + 2] = C(110, 80, 60); a[41, w // 2 + 3] = C(110, 80, 60)   # branch stub
    circles = [(w / 2 + rr.uniform(-8, 8), rr.uniform(10, 30), rr.uniform(7, 11)) for _ in range(8)]
    mask = blob_mask(w, h, circles) & (np.mgrid[0:h, 0:w][0] < 40)
    shade_crown(a, mask, PINE, clump=1.8, seed=seed)
    ground_contact(a, w // 2, h - 2, 3)
    return a


def blob_shadow(w=24, h=10):
    yy, xx = np.mgrid[0:h, 0:w]
    d = ((xx - (w - 1) / 2) / (w / 2)) ** 2 + ((yy - (h - 1) / 2) / (h / 2)) ** 2
    a = np.zeros((h, w, 4), np.float32)
    alpha = np.clip(1 - d, 0, 1) ** 0.8 * 110
    a[..., 0:3] = (20, 24, 18)
    a[..., 3] = np.round(alpha / 28) * 28      # banded, pixel-art friendly
    return a


TREES = {
    "oak_a": lambda: oak(1), "oak_b": lambda: oak(7, 58, 70), "birch": lambda: birch(3),
    "spruce_a": lambda: spruce(5), "spruce_b": lambda: spruce(9, 40, 72), "pine": lambda: pine(13),
}

if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for name, f in TREES.items():
        save(f(), os.path.join(out, f"tree_{name}.png"))
    save(blob_shadow(), os.path.join(out, "blob_shadow.png"))
    print("ok")
