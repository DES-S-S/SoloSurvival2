"""Bakes the whole ground of the village (test scene) into one texture + places trees.

  ground_baked.png   1620 x 1620 px = 90 x 90 m (world x -13..77, z -15..75), 18 px per metre
                     lime grass with variation, grass blades, flowers, three kinds of paths, soft shadows
  trees.json         tree list for the Unity builder: type, x, z (trunk base)

Paths: "strong" (bare dirt), "medium" (dirt with grass), "faint" (barely trodden grass).
"""
import json, math, os, sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt

PPU = 18
X0, Z1, SIZE_M = -13.0, 75.0, 90.0
N = int(SIZE_M * PPU)
R = np.random.default_rng(2026)


def px(x, z):
    return (x - X0) * PPU, (Z1 - z) * PPU


def noise(scale, seed):
    r = np.random.default_rng(seed).standard_normal((N, N))
    n = gaussian_filter(r, scale)
    return (n - n.mean()) / (n.std() + 1e-6)


# ------------------------------------------------------------------ scene layout (metres, x / z)
HOUSES = {  # centre of roof + facade, 8 x 7.5 m; door 1.39 m left of centre on the south side
    "House_1": (17.5, 47.25), "House_2": (46.5, 47.25), "House_3": (11.5, 32.25),
    "House_4": (52.5, 32.25), "House_5": (17.5, 16.25), "House_6": (46.5, 16.25),
}
HW, HD = 8.0, 7.5
SQUARE = (24.0, 40.0, 25.0, 39.0)        # x0, x1, z0, z1
EXIT = (44.0, 58.0, 0.0, 3.5)
BUSHES = [(6, 47), (57, 22), (57, 15), (30, 11), (35, 8), (7, 7), (25, 46), (39.5, 30), (4, 27)]
BACKPACK = (17.5, 11.3)
PLAYER = (32, 30)
ROUTES = [
    [(23, 61), (23, 54), (11, 42), (5, 30), (11, 23), (11, 11), (25, 4), (20, -4)],
    [(42, 61), (42, 54), (53, 42), (60, 28), (52, 22), (56, 8), (40, 4), (30, -4)],
]


def door(h):
    cx, cz = HOUSES[h]
    return (cx - 1.389, cz - HD / 2 - 0.2)


PATHS = [
    # (wear, waypoints)
    ("strong", [door("House_3"), (13, 27), (18, 29.5), (24.5, 30.5)]),
    ("strong", [door("House_4"), (49, 27), (44, 29.5), (39.5, 30.5)]),
    ("strong", [(34, 25.5), (36, 20), (41, 12), (47, 7), (50, 3.2)]),
    ("medium", [door("House_5"), (17, 10), (22, 13), (25, 19), (27.5, 25.5)]),
    ("medium", [door("House_6"), (44, 9.5), (40, 14), (37.5, 20), (36.5, 25.5)]),
    ("medium", [door("House_1"), (16.5, 41), (21, 40.5), (26.5, 38.5)]),
    ("faint", [door("House_2"), (44.5, 41.5), (40, 40.5), (37.5, 38.5)]),
    ("faint", [door("House_3"), (9.5, 26), (10, 20), (13.5, 15), door("House_5")]),
    ("faint", [door("House_4"), (54, 26), (53.5, 20), (49, 13.5), door("House_6")]),
    ("faint", [(15.5, 51.5), (14, 56), (12, 63)]),          # behind House_1 to the north
    ("faint", [(29, 39), (30, 46), (27.5, 54), (25, 63)]),   # north from the square
    ("faint", [door("House_3"), (6, 27.5), (0, 29), (-6, 28)]),
]
WIDTH = {"strong": 1.45, "medium": 1.15, "faint": 0.85}


def catmull(pts, steps=24):
    pts = [pts[0]] + list(pts) + [pts[-1]]
    out = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = map(np.array, pts[i - 1:i + 3])
        for t in np.linspace(0, 1, steps, endpoint=False):
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(np.array(pts[-2]))
    return out


def path_points(wps, seed):
    rr = np.random.default_rng(seed)
    pts = catmull(wps, 30)
    # gentle wander so paths are not perfect curves
    phase = rr.uniform(0, 6.28)
    res = []
    for i, p in enumerate(pts):
        if 0 < i < len(pts) - 1:
            d = pts[min(i + 1, len(pts) - 1)] - pts[i - 1]
            nrm = np.array([-d[1], d[0]]) / (np.linalg.norm(d) + 1e-6)
            p = p + nrm * 0.25 * math.sin(i * 0.09 + phase)
        res.append(p)
    return res


def main(out):
    os.makedirs(out, exist_ok=True)
    yy, xx = np.mgrid[0:N, 0:N]

    # ---------------- grass
    base = np.array([108, 129, 25], np.float32)        # #6C8119 faded olive-salad green
    big = noise(40, 1); mid = noise(12, 2); small = noise(3, 3)
    dry = np.clip(noise(45, 4) - 0.5, 0, 2) * 0.7             # yellowish dry patches
    lush = np.clip(noise(25, 5) - 0.4, 0, 2) * 0.7            # darker lush patches
    img = np.zeros((N, N, 3), np.float32)
    k = 1 + 0.07 * big + 0.05 * mid + 0.03 * small
    img[:] = base
    img *= k[..., None]
    img += (dry[..., None] * np.array([26, 18, 22]))          # faded straw patches
    img -= (lush[..., None] * np.array([20, 18, 4]))
    img += R.uniform(-4, 4, (N, N, 1))
    img += R.uniform(-3, 3, (N, N, 3))              # a little hue grain so it is not one flat tone                  # pixel grain

    # ---------------- paths (distance fields)
    wear = {w: np.zeros((N, N), np.float32) for w in WIDTH}
    path_world = []
    for i, (w, wps) in enumerate(PATHS):
        pts = path_points(wps, 100 + i)
        path_world.append((w, pts))
        mask = np.zeros((N, N), bool)
        for p in pts:
            x, y = px(*p)
            if 0 <= int(y) < N and 0 <= int(x) < N: mask[int(y), int(x)] = True
        # densify
        for a, b in zip(pts[:-1], pts[1:]):
            for t in np.linspace(0, 1, 8):
                q = a + (b - a) * t
                x, y = px(*q)
                if 0 <= int(y) < N and 0 <= int(x) < N: mask[int(y), int(x)] = True
        dist = distance_transform_edt(~mask) / PPU      # metres
        half = WIDTH[w] / 2
        edge_noise = noise(2.5, 200 + i) * 0.18
        v = np.clip((half + edge_noise - dist) / 0.25, 0, 1)
        wear[w] = np.maximum(wear[w], v)

    dirt = np.array([118, 104, 80], np.float32)          # faded grey-brown earth
    dirt_light = np.array([142, 128, 102], np.float32)
    dn = noise(2, 7)
    dirt_img = dirt + (dirt_light - dirt) * np.clip(0.5 + 0.4 * dn, 0, 1)[..., None] + R.uniform(-6, 6, (N, N, 1))
    # strong: bare dirt, a little grass creeping in at the edge
    s = wear["strong"] * np.clip(1.0 - 0.35 * np.clip(noise(1.5, 8), 0, 3) * (1 - wear["strong"]), 0, 1)
    # medium: dirt broken by grass patches
    patches = np.clip(0.75 + 0.45 * noise(2.2, 9), 0, 1)
    m = wear["medium"] * patches * 0.85
    # faint: flattened, pale grass with a few dirt specks
    f = wear["faint"]
    pale = img * 0.84 + np.array([36, 32, 26])
    img = img * (1 - f[..., None] * 0.8) + pale * (f[..., None] * 0.8)
    specks = (R.random((N, N)) < 0.09) & (f > 0.5)
    img[specks] = dirt_img[specks]
    dmix = np.maximum(s, m)
    img = img * (1 - dmix[..., None]) + dirt_img * dmix[..., None]
    # pebbles on the strong paths
    peb = (R.random((N, N)) < 0.012) & (s > 0.7)
    img[peb] = np.array([150, 146, 134]) + R.uniform(-12, 12, (peb.sum(), 1))

    trodden = np.maximum(np.maximum(s, m), f * 0.85)   # where grass blades don't grow

    # ---------------- trees (placement needs the layout and the paths)
    def near_path(x, z, margin):
        for w, pts in path_world:
            for p in pts[::3]:
                if (p[0] - x) ** 2 + (p[1] - z) ** 2 < (WIDTH[w] / 2 + margin) ** 2: return True
        return False

    def near_route(x, z, margin):
        for r in ROUTES:
            for a, b in zip(r[:-1], r[1:]):
                a, b = np.array(a, float), np.array(b, float)
                t = np.clip(np.dot([x, z] - a, b - a) / np.dot(b - a, b - a), 0, 1)
                if np.linalg.norm(a + (b - a) * t - [x, z]) < margin: return True
        return False

    def blocked(x, z):
        for cx, cz in HOUSES.values():
            if abs(x - cx) < HW / 2 + 2.2 and cz - HD / 2 - 2.5 < z < cz + HD / 2 + 4.2: return True
        x0, x1, z0, z1 = SQUARE
        if x0 - 2.5 < x < x1 + 2.5 and z0 - 2 < z < z1 + 4: return True
        x0, x1, z0, z1 = EXIT
        if x0 - 3 < x < x1 + 3 and z0 - 3 < z < z1 + 3: return True
        for bx, bz in BUSHES:
            if (x - bx) ** 2 + (z - bz) ** 2 < 3.6 ** 2: return True
        for p in (BACKPACK, PLAYER):
            if (x - p[0]) ** 2 + (z - p[1]) ** 2 < 5 ** 2: return True
        return near_path(x, z, 1.6) or near_route(x, z, 1.8)

    trees = []
    kinds_edge = ["spruce_a", "spruce_b", "pine", "spruce_a", "oak_a"]
    kinds_in = ["oak_a", "oak_b", "birch", "birch", "oak_a", "spruce_b"]
    tries = 0
    while len(trees) < 70 and tries < 20000:
        tries += 1
        x, z = R.uniform(-4, 68), R.uniform(-5, 64)
        edge = min(x - 0, 64 - x, z - 0, 60 - z)
        p_accept = 0.9 if edge < 4 else 0.25 if edge < 10 else 0.08
        if R.random() > p_accept or blocked(x, z): continue
        if any((x - t["x"]) ** 2 + (z - t["z"]) ** 2 < 3.0 ** 2 for t in trees): continue
        kind = R.choice(kinds_edge if edge < 6 else kinds_in)
        trees.append({"type": str(kind), "x": round(float(x), 2), "z": round(float(z), 2)})
    # a small birch grove and an oak next to the start house (House_5) like on the map sketch
    for x, z, k in ((9.5, 14.5, "spruce_a"), (8.0, 18.5, "spruce_b"), (10.2, 21.5, "pine"), (25.5, 18.0, "birch")):
        if not blocked(x, z) or True:
            trees.append({"type": k, "x": x, "z": z})

    # ---------------- grass blades and flowers (not on trodden ground)
    ok = trodden < 0.3
    nb = int(N * N * 0.018)
    bx = R.integers(1, N - 1, nb); by = R.integers(4, N - 1, nb)
    for x, y in zip(bx, by):
        if not ok[y, x]: continue
        hgt = R.integers(2, 5)
        lean = R.choice([-1, 0, 0, 1])
        dark = img[y, x] * 0.70
        tip = np.clip(img[y, x] * 1.16 + np.array([8, 8, 6]), 0, 255)
        for i in range(hgt):
            xx2 = x + (lean if i == hgt - 1 else 0)
            yy2 = y - i
            if 0 <= xx2 < N and 0 <= yy2 < N:
                img[yy2, xx2] = dark if i == 0 else (tip if i == hgt - 1 else img[y, x] * 0.9)
    nf = int(N * N * 0.0012)
    for x, y in zip(R.integers(1, N - 1, nf), R.integers(1, N - 1, nf)):
        if not ok[y, x]: continue
        col = R.choice([0, 1, 2, 3])
        c = [np.array([204, 202, 186]), np.array([196, 176, 96]), np.array([148, 128, 156]), np.array([204, 202, 186])][col]
        img[y, x] = c
        img[y + 1, x] = img[y + 1, x] * 0.7
    # clover patches
    for _ in range(140):
        cx, cy = R.integers(4, N - 4), R.integers(4, N - 4)
        if not ok[cy, cx]: continue
        for _ in range(R.integers(6, 14)):
            x, y = cx + R.integers(-4, 5), cy + R.integers(-3, 4)
            if ok[y, x]: img[y, x] = np.array([88, 110, 30]) + R.uniform(-6, 6, 3)

    # ---------------- soft shadows (light from the top left -> shadows to the right and down)
    sh = np.zeros((N, N), np.float32)
    for cx, cz in HOUSES.values():
        x0, _ = px(cx + HW / 2, 0); x1, _ = px(cx + HW / 2 + 1.1, 0)
        _, y0 = px(0, cz + HD / 2 - 0.7); _, y1 = px(0, cz - HD / 2 - 0.2)
        for y in range(int(y0), int(y1)):
            off = int(min(y - y0, 0.6 * PPU))   # slanted top edge
            if y - y0 < 0.6 * PPU: sh[y, int(x0):int(x0) + off] = 1
            else: sh[y, int(x0):int(x1)] = 1
        # thin shadow under the facade
        _, yb = px(0, cz - HD / 2)
        xa, _ = px(cx - HW / 2 + 0.5, 0); xb, _ = px(cx + HW / 2 + 1.1, 0)
        sh[int(yb):int(yb) + 5, int(xa):int(xb)] = np.maximum(sh[int(yb):int(yb) + 5, int(xa):int(xb)], 0.55)
    TREE_R = {"oak_a": 1.6, "oak_b": 1.5, "birch": 1.1, "spruce_a": 1.1, "spruce_b": 1.0, "pine": 1.0}
    for t in trees:
        x, y = px(t["x"] + 0.9, t["z"] - 0.35)
        r = TREE_R[t["type"]] * PPU
        sh = np.maximum(sh, (((xx - x) / (r * 1.25)) ** 2 + ((yy - y) / (r * 0.7)) ** 2 <= 1).astype(np.float32))
    for bxm, bzm in BUSHES:
        x, y = px(bxm + 0.6, bzm - 0.5)
        r = 2.0 * PPU
        sh = np.maximum(sh, (((xx - x) / (r * 1.1)) ** 2 + ((yy - y) / (r * 0.7)) ** 2 <= 1).astype(np.float32) * 0.8)
    sh = gaussian_filter(sh, 2.2)
    img *= (1 - 0.26 * np.clip(sh, 0, 1))[..., None]     # soft, not strong

    a = np.concatenate([np.clip(img, 0, 255), np.full((N, N, 1), 255, np.float32)], axis=2)
    Image.fromarray(a.astype(np.uint8), "RGBA").save(os.path.join(out, "ground_baked.png"))
    with open(os.path.join(out, "trees.json"), "w") as fjs:
        json.dump({"trees": trees}, fjs)
    print("trees:", len(trees))


if __name__ == "__main__":
    main(sys.argv[1])
