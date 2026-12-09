"""Level 01 "Дорога": from the forest to the car (follows the hand-drawn map).

Story path: start in the forest on a trail -> house (pistol + ammo) -> backpack next to it -> trail to a broken asphalt
road -> small village along the road (10 houses, random zombies and loot) -> petrol station (jerrycan) -> the road
ends at a collapsed bridge -> trail from the petrol station through the forest (a few zombies) -> road with the car.

World units (18 px each), map x 0..256, z 0..128. Outputs:
  l1_ground_<cx>_<cz>.png   ground chunks, 64 x 64 units (1152 px) each, cx 0..3, cz 0..1
  level01.json              everything the Unity builder places
"""
import json, math, os, sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt

PPU = 18
MW, MH = 256, 128
CH = 64
W, H = MW * PPU, MH * PPU
R = np.random.default_rng(101)


def px(x, z):
    return x * PPU, (MH - z) * PPU


def noise(scale, seed, shape=None, down=4):
    """Smooth noise. Large scales are made at a lower resolution and upscaled (much faster)."""
    shape = shape or (H, W)
    if scale >= 6:
        h, w = shape[0] // down, shape[1] // down
        n = gaussian_filter(np.random.default_rng(seed).standard_normal((h, w)), scale / down)
        n = np.kron(n, np.ones((down, down), np.float32))[:shape[0], :shape[1]]
        n = gaussian_filter(n, 1.5)
    else:
        n = gaussian_filter(np.random.default_rng(seed).standard_normal(shape), scale)
    return ((n - n.mean()) / (n.std() + 1e-6)).astype(np.float32)


# ---------------------------------------------------------------- layout
START = (14.0, 14.0)
HW, HD = 8.0, 7.5
ROAD_Z, ROAD_HALF = 56.0, 3.5
RIVER_X0, RIVER_X1 = 238.0, 252.0
NORTH_LIMIT = 114.0
CAR = (214.0, 10.5)

houses = [{"name": "House_Start", "x": 30.0, "z": 36.0, "kind": 0, "tag": "start"}]
north_x = [78, 94, 110, 126, 142]
south_x = [86, 102, 118, 134, 150]
kinds = [1, 2, 0, 2, 1, 0, 2, 1, 2, 0]
for i, x in enumerate(north_x):
    houses.append({"name": f"House_V{i + 1}", "x": float(x), "z": ROAD_Z + ROAD_HALF + 2.0 + HD / 2, "kind": kinds[i], "tag": "village"})
for i, x in enumerate(south_x):
    houses.append({"name": f"House_V{i + 6}", "x": float(x), "z": ROAD_Z - ROAD_HALF - 2.5 - HD / 2, "kind": kinds[i + 5], "tag": "village"})
houses.append({"name": "Shop_Station", "x": 189.0, "z": 70.0, "kind": 2, "tag": "shop"})


def door_out(h):
    return (h["x"] - 1.389, h["z"] - HD / 2 - 0.6)


BACKPACK = (36.5, 29.0)
CANOPY = {"x": 174.0, "z": 66.5, "w": 12.0, "d": 7.0}
PUMPS = [(171.0, 66.0), (177.0, 66.0)]
APRON = (162.0, 198.0, ROAD_Z + ROAD_HALF, 78.0)        # concrete around the station

def trail_pts():
    return [
        ("strong", [START, (17, 19), (22, 25), (26.5, 29.5), door_out(houses[0])]),                     # start -> house
        ("strong", [(31.5, 31.0), (38, 33), (44, 38), (48.5, 45), (51.5, 51.5), (53.5, ROAD_Z - ROAD_HALF + 0.3)]),  # house -> road
        ("strong", [(186.0, ROAD_Z - ROAD_HALF + 0.3), (189, 47), (195, 40), (202, 33), (207, 26), (211, 19), (213.5, 13)]),  # station -> car road (forest)
        ("faint", [(5, 8), (10, 11), START]),                                                             # trail continues behind the start
    ]


def yard_paths():
    out = []
    for h in houses[1:11]:
        dx, dz = door_out(h)
        if h["z"] > ROAD_Z:          # north row: door faces the road
            out.append(("medium", [(dx, ROAD_Z + ROAD_HALF - 0.3), (dx + 0.2, dz)]))
        else:                         # south row: walk round the side to the door at the back
            side = h["x"] + HW / 2 + 1.6
            out.append(("faint", [(side, ROAD_Z - ROAD_HALF + 0.3), (side, h["z"]), (side - 0.5, dz - 0.5), (dx + 1.5, dz - 0.6), (dx, dz)]))
    shop = houses[-1]
    dx, dz = door_out(shop)
    out.append(("faint", [(dx, APRON[2] + 0.5), (dx, dz)]))
    return out


MAIN_ROAD = [(-4, ROAD_Z + 1.5), (30, ROAD_Z + 0.5), (60, ROAD_Z), (160, ROAD_Z), (200, ROAD_Z - 0.3), (237.5, ROAD_Z)]
CAR_ROAD = [(128, -4), (138, 4), (152, 9.5), (180, 10.5), (236.5, 10.5)]
CAR_ROAD_HALF = 3.0

ZOMBIE_VILLAGE = [(72, 50), (82, 56), (90, 61), (98, 52), (106, 57.5), (114, 61), (120, 50), (130, 55), (138, 62),
                  (146, 52), (154, 58), (100, 40), (128, 72), (88, 72), (142, 40), (158, 66)]
ZOMBIE_FOREST = [(192, 38), (200, 44), (206, 30), (196, 26), (216, 30), (222, 22), (203, 18), (186, 32), (226, 40), (214, 40)]


def catmull(pts, steps=28):
    pts = [pts[0]] + list(pts) + [pts[-1]]
    out = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = map(np.array, pts[i - 1:i + 3])
        for t in np.linspace(0, 1, steps, endpoint=False):
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(np.array(pts[-2], float))
    return out


def centerline_mask(pts):
    m = np.zeros((H, W), bool)
    for a, b in zip(pts[:-1], pts[1:]):
        n = int(np.linalg.norm(np.array(b) - np.array(a)) * PPU) + 1
        for t in np.linspace(0, 1, n + 1):
            q = np.array(a) + (np.array(b) - np.array(a)) * t
            x, y = px(*q)
            if 0 <= int(y) < H and 0 <= int(x) < W: m[int(y), int(x)] = True
    return m


def dist_to(pts):
    return distance_transform_edt(~centerline_mask(pts)).astype(np.float32) / PPU


def seg_dist(x, z, pts):
    best = 1e9
    for a, b in zip(pts[:-1], pts[1:]):
        a, b = np.array(a, float), np.array(b, float)
        d = b - a
        t = np.clip(np.dot([x, z] - a, d) / max(np.dot(d, d), 1e-9), 0, 1)
        best = min(best, np.linalg.norm(a + d * t - [x, z]))
    return best


def main(out):
    os.makedirs(out, exist_ok=True)
    print("noise...");
    big, mid, small = noise(40, 1), noise(12, 2), noise(3, 3)
    dry = np.clip(noise(45, 4) - 0.5, 0, 2) * 0.7
    lush = np.clip(noise(25, 5) - 0.4, 0, 2) * 0.7
    grass = np.array([108, 129, 25], np.float32)
    img = np.empty((H, W, 3), np.float32)
    img[:] = grass
    img *= (1 + 0.07 * big + 0.05 * mid + 0.03 * small)[..., None]
    img += dry[..., None] * np.array([26, 18, 22], np.float32)
    img -= lush[..., None] * np.array([20, 18, 4], np.float32)
    img += R.uniform(-4, 4, (H, W, 1)).astype(np.float32)
    img += R.uniform(-3, 3, (H, W, 3)).astype(np.float32)
    del big, mid, small, dry, lush

    # ---------------- roads
    print("roads...")
    main_pts = catmull(MAIN_ROAD, 40)
    car_pts = catmull(CAR_ROAD, 40)
    d_main = dist_to(main_pts)
    d_car = dist_to(car_pts)
    road_edge_n = noise(2.0, 20) * 0.25
    road = np.clip((ROAD_HALF + road_edge_n - d_main) / 0.2, 0, 1)
    road = np.maximum(road, np.clip((CAR_ROAD_HALF + road_edge_n - d_car) / 0.2, 0, 1))
    shoulder = np.clip((ROAD_HALF + 1.1 + road_edge_n - d_main) / 0.4, 0, 1) - road
    shoulder = np.maximum(shoulder, np.clip((CAR_ROAD_HALF + 0.9 + road_edge_n - d_car) / 0.4, 0, 1) - road)
    shoulder = np.clip(shoulder, 0, 1)
    asphalt = np.array([96, 95, 90], np.float32)
    an = noise(6, 21)
    asp = asphalt * (1 + 0.05 * an)[..., None] + R.uniform(-6, 6, (H, W, 1)).astype(np.float32)
    # patches of newer / older asphalt
    for _ in range(120):
        cx, cz = R.uniform(0, 237), ROAD_Z + R.uniform(-3, 3)
        if R.random() < 0.3: cx, cz = R.uniform(150, 236), 10.5 + R.uniform(-2.5, 2.5)
        x0, y0 = px(cx, cz)
        w, h = int(R.uniform(1.2, 4) * PPU), int(R.uniform(0.8, 2.5) * PPU)
        k = R.choice([0.86, 0.92, 1.08])
        asp[int(y0):int(y0) + h, int(x0):int(x0) + w] *= k
    img = img * (1 - shoulder[..., None]) + (np.array([122, 114, 94], np.float32) + R.uniform(-10, 10, (H, W, 1)).astype(np.float32)) * shoulder[..., None]
    img = img * (1 - road[..., None]) + asp * road[..., None]
    del asp, an, shoulder
    onroad = road > 0.5
    # cracks with grass, potholes, worn markings
    for _ in range(900):
        if R.random() < 0.75: x, z = R.uniform(0, 237), ROAD_Z + R.uniform(-3.2, 3.2)
        else: x, z = R.uniform(140, 236), 10.5 + R.uniform(-2.7, 2.7)
        fx, fy = px(x, z)
        ang = R.uniform(0, 6.28)
        for i in range(R.integers(8, 40)):
            ix, iy = int(fx), int(fy)
            if 0 <= iy < H and 0 <= ix < W and onroad[iy, ix]:
                img[iy, ix] = (46, 46, 44) if R.random() > 0.18 else (84, 104, 30)
            ang += R.uniform(-0.6, 0.6)
            fx += math.cos(ang); fy += math.sin(ang)
    for _ in range(70):
        if R.random() < 0.8: x, z = R.uniform(0, 236), ROAD_Z + R.uniform(-2.8, 2.8)
        else: x, z = R.uniform(150, 235), 10.5 + R.uniform(-2.2, 2.2)
        cx, cy = px(x, z)
        rx, ry = R.uniform(0.4, 1.2) * PPU, R.uniform(0.3, 0.8) * PPU
        y0, y1, x0, x1 = max(0, int(cy - ry - 2)), min(H, int(cy + ry + 3)), max(0, int(cx - rx - 2)), min(W, int(cx + rx + 3))
        if y0 >= y1 or x0 >= x1: continue
        yy, xx = np.mgrid[y0:y1, x0:x1]
        d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
        puddle = R.random() < 0.35
        sub = img[y0:y1, x0:x1]
        sub[d < 1.3] = sub[d < 1.3] * 0.85
        sub[d < 1.0] = (62, 70, 72) if puddle else (58, 56, 52)
        sub[(d < 0.5) & puddle] = (78, 92, 96)
    # dashed centre line, faded and broken
    for p, q in zip(main_pts[:-1], main_pts[1:]):
        dl = np.linalg.norm(q - p)
        for t in np.linspace(0, 1, max(2, int(dl * PPU))):
            c = p + (q - p) * t
            if c[0] < 0 or c[0] > 237: continue
            if (c[0] % 6.0) > 3.0: continue
            if R.random() < 0.35: continue        # worn off
            x, y = px(*c)
            for oy in (0, 1):
                if 0 <= int(y) + oy < H and 0 <= int(x) < W: img[int(y) + oy, int(x)] = (170, 166, 140)

    # ---------------- river with mud banks and the collapsed bridge
    print("river...")
    xs_world = np.arange(W) / PPU
    zs_world = MH - np.arange(H) / PPU
    meander = 1.6 * np.sin(zs_world / 13.0) + 0.8 * np.sin(zs_world / 5.3 + 1)
    x0r = RIVER_X0 + meander
    x1r = RIVER_X1 + meander * 0.7
    XX = np.broadcast_to(xs_world[None, :], (H, W))
    bank = noise(2.0, 30) * 0.4
    water = ((XX > x0r[:, None] + bank) & (XX < x1r[:, None] - bank))
    mud = ((XX > x0r[:, None] - 1.6 + bank) & (XX < x1r[:, None] + 1.6 - bank)) & ~water
    img[mud] = np.array([104, 94, 68]) + R.uniform(-8, 8, (mud.sum(), 1))
    wn = noise(3, 31)
    wcol = np.array([50, 68, 66], np.float32) * (1 + 0.06 * wn[water])[:, None]
    img[water] = wcol
    flow = noise(1.2, 32)
    ripple = water & (np.sin(np.arange(H)[:, None] * 0.09 + wn * 1.5) > 0.975) & (flow > 0.6)   # sparse streaks along the flow
    img[ripple] = (92, 112, 108)
    del wn, XX
    # bridge: one deck piece still attached on each bank, the middle broke and fell into the water
    def deck(bx0, bx1, rot, k, left_broken, right_broken, sunk):
        for x in np.arange(bx0, bx1, 1 / PPU):
            for z in np.arange(ROAD_Z - 3.3, ROAD_Z + 3.3, 1 / PPU):
                # jagged broken ends
                jag = 0.5 * math.sin(z * 7.1 + bx0) + 0.3 * math.sin(z * 17.3)
                if left_broken and x < bx0 + 0.4 + jag * 0.6: continue
                if right_broken and x > bx1 - 0.4 + jag * 0.6: continue
                zz = z + (x - (bx0 + bx1) / 2) * rot
                X, Y = px(x, zz)
                if not (0 <= int(Y) < H and 0 <= int(X) < W): continue
                c = np.array([112, 110, 102]) * k * R.uniform(0.9, 1.06)
                if abs(z - ROAD_Z) > 3.0: c = c * 0.8                      # deck edge / kerb
                if sunk and math.sin(x * 2.3 + z * 0.7) > 0.7: c = np.array([60, 76, 74])   # water washing over
                img[int(Y), int(X)] = c
        # rebar sticking out of the broken ends
        for end, on in ((bx0, left_broken), (bx1, right_broken)):
            if not on: continue
            for z in np.arange(ROAD_Z - 2.8, ROAD_Z + 2.8, 0.55):
                X, Y = px(end + (0.3 if end == bx0 else -0.3), z + (end - (bx0 + bx1) / 2) * rot)
                ln = int(R.uniform(4, 10))
                dirx = -1 if end == bx0 else 1
                for i in range(ln):
                    xi = int(X) + dirx * i
                    yi = int(Y) + int(i * R.uniform(-0.3, 0.3))
                    if 0 <= yi < H and 0 <= xi < W: img[yi, xi] = (70, 52, 40)
        # cracks on the deck
        for _ in range(int((bx1 - bx0) * 6)):
            fx, fy = px(R.uniform(bx0 + 0.5, bx1 - 0.5), ROAD_Z + R.uniform(-2.8, 2.8))
            ang = R.uniform(0, 6.28)
            for i in range(R.integers(5, 16)):
                if 0 <= int(fy) < H and 0 <= int(fx) < W: img[int(fy), int(fx)] = (58, 56, 52)
                ang += R.uniform(-0.6, 0.6); fx += math.cos(ang); fy += math.sin(ang)
    deck(236.0, 240.2, 0.0, 1.0, False, True, False)
    deck(241.2, 244.0, 0.22, 0.74, True, True, True)
    deck(245.0, 247.6, -0.18, 0.68, True, True, True)
    deck(248.8, 254.0, 0.0, 1.0, True, False, False)
    for _ in range(60):   # rubble
        x, z = R.uniform(239, 251), ROAD_Z + R.uniform(-4, 4)
        X, Y = px(x, z)
        img[int(Y):int(Y) + 3, int(X):int(X) + 3] = (110, 106, 98)

    # ---------------- petrol station apron (concrete slabs) and paths
    print("apron, paths...")
    ax0, ax1, az0, az1 = APRON
    X0, Y1 = px(ax0, az0); X1, Y0 = px(ax1, az1)
    ap = img[int(Y0):int(Y1), int(X0):int(X1)]
    ap[:] = np.array([122, 120, 112]) + R.uniform(-6, 6, (ap.shape[0], ap.shape[1], 1))
    ap[::int(3 * PPU), :] = (96, 94, 88)
    ap[:, ::int(3 * PPU)] = (96, 94, 88)
    for _ in range(14):
        cx, cy = R.integers(0, ap.shape[1]), R.integers(0, ap.shape[0])
        r = R.integers(6, 18)
        yy, xx = np.ogrid[0:ap.shape[0], 0:ap.shape[1]]
        m = (xx - cx) ** 2 + ((yy - cy) * 1.4) ** 2 < r * r
        ap[m] *= 0.82
    # trails and yard paths
    WIDTH = {"strong": 1.9, "medium": 1.3, "faint": 0.9}
    dirt = np.array([118, 104, 80], np.float32)
    trail_dist = np.full((H, W), 99, np.float32)
    all_paths = trail_pts() + yard_paths()
    path_pts_world = []
    for i, (wear, wps) in enumerate(all_paths):
        pts = catmull(wps, 26)
        path_pts_world.append((wear, pts))
        d = dist_to(pts)
        trail_dist = np.minimum(trail_dist, d)
        half = WIDTH[wear] / 2
        v = np.clip((half + noise(2.5, 200 + i) * 0.18 - d) / 0.25, 0, 1)
        if wear == "faint":
            pale = img * 0.84 + np.array([36, 32, 26], np.float32)
            img = img * (1 - v[..., None] * 0.8) + pale * (v[..., None] * 0.8)
            sp = (R.random((H, W)) < 0.09) & (v > 0.5)
            img[sp] = dirt
        else:
            if wear == "medium": v = v * np.clip(0.75 + 0.45 * noise(2.2, 300 + i), 0, 1) * 0.85
            dcol = dirt + R.uniform(-8, 8, (H, W, 1)).astype(np.float32) + (noise(2, 400 + i)[..., None] * 8)
            img = img * (1 - v[..., None]) + dcol * v[..., None]
        del d, v

    # ---------------- trees, bushes, zombie spots
    print("placement...")
    def blocked(x, z, margin_road=4.6, margin_trail=1.8):
        if z < 1 or x < 1 or x > MW - 1: return True
        if RIVER_X0 - 3.5 < x < RIVER_X1 + 2.5: return True
        if abs(z - ROAD_Z) < margin_road and x < 240: return True
        if seg_dist(x, z, CAR_ROAD) < CAR_ROAD_HALF + 1.6: return True
        for wear, pts in path_pts_world:
            for p in pts[::3]:
                if (p[0] - x) ** 2 + (p[1] - z) ** 2 < (WIDTH[wear] / 2 + margin_trail) ** 2: return True
        for h in houses:
            if abs(x - h["x"]) < HW / 2 + 2.2 and h["z"] - HD / 2 - 3.0 < z < h["z"] + HD / 2 + 4.0: return True
        if APRON[0] - 2 < x < APRON[1] + 2 and APRON[2] - 1 < z < APRON[3] + 3: return True
        if (x - START[0]) ** 2 + (z - START[1]) ** 2 < 4.5 ** 2: return True
        if (x - BACKPACK[0]) ** 2 + (z - BACKPACK[1]) ** 2 < 3.5 ** 2: return True
        if abs(x - CAR[0]) < 6 and abs(z - CAR[1]) < 5: return True
        for p in ZOMBIE_VILLAGE + ZOMBIE_FOREST:
            if (x - p[0]) ** 2 + (z - p[1]) ** 2 < 2.2 ** 2: return True
        return False

    trees = []
    grid = {}
    def near_tree(x, z, r):
        gx, gz = int(x // 4), int(z // 4)
        for i in range(gx - 1, gx + 2):
            for j in range(gz - 1, gz + 2):
                for t in grid.get((i, j), []):
                    if (t[0] - x) ** 2 + (t[1] - z) ** 2 < r * r: return True
        return False
    def add_tree(kind, x, z, collide=True):
        trees.append({"type": kind, "x": round(float(x), 2), "z": round(float(z), 2), "collide": collide})
        grid.setdefault((int(x // 4), int(z // 4)), []).append((x, z))

    conifer = ["spruce_a", "spruce_b", "pine", "spruce_a"]
    decid = ["oak_a", "oak_b", "birch", "birch", "oak_a"]
    tries = 0
    while tries < 60000:
        tries += 1
        x, z = R.uniform(0, MW), R.uniform(0, MH)
        if z > NORTH_LIMIT - 1:   # dense, unreachable forest along the top
            if not near_tree(x, z, 2.4): add_tree(R.choice(conifer), x, z, False)
            continue
        village = 66 < x < 160 and 36 < z < 76
        p = 0.08 if village else 0.6 if 160 <= x < 236 and z < 52 else 0.55
        if R.random() > p: continue
        if blocked(x, z): continue
        # the crown hangs ~2.5 m north of the trunk: keep it off the trails, the backpack and the yards
        if z + 2.6 < NORTH_LIMIT - 1 and blocked(x, z + 2.6, margin_road=3.6, margin_trail=1.4): continue
        start_wood = x < 60 and z < 50
        if near_tree(x, z, 6 if village else 3.8 if start_wood else 3.1): continue
        # mixed forest: more conifers in the east forest and in the north, more broadleaf near the village and start
        east = x > 165
        kind = R.choice(conifer) if (east or z > 90 or R.random() < 0.45) else R.choice(decid)
        add_tree(kind, x, z)
    # east bank: a strip of trees beyond the river (no colliders needed, unreachable)
    for _ in range(200):
        x, z = R.uniform(RIVER_X1 + 3, MW + 2), R.uniform(0, MH)
        if abs(z - ROAD_Z) < 4: continue
        if not near_tree(x, z, 2.8): add_tree(R.choice(conifer + decid), x, z, False)

    bushes = []
    btypes = ["round", "berry", "flower", "dry", "fern", "tallgrass"]
    tries = 0
    while len(bushes) < 240 and tries < 40000:
        tries += 1
        x, z = R.uniform(1, MW - 1), R.uniform(1, NORTH_LIMIT - 1)
        if blocked(x, z, margin_road=4.4, margin_trail=1.0): continue
        if near_tree(x, z, 1.6): continue
        if any((b["x"] - x) ** 2 + (b["z"] - z) ** 2 < 3.0 ** 2 for b in bushes[-60:]): continue
        # more bushes along forest edges: near the road, the trails and the village
        edge = min(abs(z - ROAD_Z) - ROAD_HALF, min(seg_dist(x, z, w) for _, w in trail_pts()))
        if edge > 10 and R.random() < 0.7: continue
        bushes.append({"type": str(R.choice(btypes)), "x": round(float(x), 2), "z": round(float(z), 2)})

    # ---------------- forest floor under the trees, grass blades in the open
    print("forest floor, blades...")
    tmask = np.zeros((H // 4, W // 4), np.float32)
    for t in trees:
        X, Y = px(t["x"], t["z"])
        if 0 <= int(Y) // 4 < tmask.shape[0] and 0 <= int(X) // 4 < tmask.shape[1]: tmask[int(Y) // 4, int(X) // 4] += 1
    tmask = gaussian_filter(tmask, 4.5)
    tmask = np.clip(tmask * 9, 0, 1)
    tmask = np.kron(tmask, np.ones((4, 4), np.float32))[:H, :W]
    tmask *= (1 - road) * (trail_dist > 1.0)
    floor = np.array([86, 88, 40], np.float32) * (1 + 0.06 * noise(3, 50))[..., None]
    img = img * (1 - tmask[..., None] * 0.75) + floor * (tmask[..., None] * 0.75)
    needles = (R.random((H, W)) < 0.03 * tmask)
    img[needles] = (104, 86, 56)
    ok = (road < 0.3) & (trail_dist > 0.9) & (tmask < 0.6)
    nb = int(H * W * 0.016)
    bx = R.integers(1, W - 1, nb); by = R.integers(5, H - 1, nb)
    keep = ok[by, bx]
    for x, y in zip(bx[keep], by[keep]):
        base = img[y, x].copy()
        hgt = R.integers(2, 5)
        lean = R.choice([-1, 0, 0, 1])
        img[y, x] = base * 0.7
        for i in range(1, hgt):
            xx = x + (lean if i == hgt - 1 else 0)
            img[y - i, xx] = np.clip(base * 1.16 + (8, 8, 6), 0, 255) if i == hgt - 1 else base * 0.9
    nf = int(H * W * 0.0009)
    fx, fy = R.integers(1, W - 1, nf), R.integers(1, H - 2, nf)
    cols = np.array([[204, 202, 186], [196, 176, 96], [148, 128, 156]], np.float32)
    for x, y in zip(fx, fy):
        if ok[y, x]: img[y, x] = cols[R.integers(0, 3)]; img[y + 1, x] *= 0.7

    # ---------------- soft shadows (light from the top left)
    print("shadows...")
    sh = np.zeros((H, W), np.float32)
    def ellipse(cx, cz, rx, rz, v):
        X, Y = px(cx, cz)
        rx, ry = rx * PPU, rz * PPU
        y0, y1, x0, x1 = max(0, int(Y - ry)), min(H, int(Y + ry) + 1), max(0, int(X - rx)), min(W, int(X + rx) + 1)
        if y0 >= y1 or x0 >= x1: return
        yy, xx = np.mgrid[y0:y1, x0:x1]
        m = ((xx - X) / rx) ** 2 + ((yy - Y) / ry) ** 2 <= 1
        sh[y0:y1, x0:x1] = np.maximum(sh[y0:y1, x0:x1], m * v)
    TR = {"oak_a": 1.6, "oak_b": 1.5, "birch": 1.1, "spruce_a": 1.1, "spruce_b": 1.0, "pine": 1.0}
    for t in trees: ellipse(t["x"] + 0.9, t["z"] - 0.35, TR[t["type"]] * 1.25, TR[t["type"]] * 0.7, 1.0)
    for b in bushes: ellipse(b["x"] + 0.45, b["z"] - 0.2, 1.0, 0.5, 0.8)
    for h in houses:
        x0, _ = px(h["x"] + HW / 2, 0); x1, _ = px(h["x"] + HW / 2 + 1.1, 0)
        _, y0 = px(0, h["z"] + HD / 2 - 0.7); _, y1 = px(0, h["z"] - HD / 2 - 0.2)
        sh[int(y0):int(y1), int(x0):int(x1)] = 1
    ellipse(CAR[0] + 0.3, CAR[1] - 0.6, 4.2, 0.9, 1.0)
    sh = gaussian_filter(sh, 2.2)
    img *= (1 - 0.26 * np.clip(sh, 0, 1))[..., None]
    del sh

    # ---------------- save chunks
    print("saving...")
    img = np.clip(img, 0, 255).astype(np.uint8)
    cpx = CH * PPU
    for cx in range(MW // CH):
        for cz in range(MH // CH):
            x0 = cx * cpx
            y0 = H - (cz + 1) * cpx
            Image.fromarray(img[y0:y0 + cpx, x0:x0 + cpx], "RGB").save(os.path.join(out, f"l1_ground_{cx}_{cz}.png"))
    Image.fromarray(img[::6, ::6], "RGB").save(os.path.join(out, "l1_overview.png"))

    data = {
        "map": {"w": MW, "h": MH, "chunk": CH, "northLimit": NORTH_LIMIT, "riverX0": RIVER_X0 - 1.0, "riverX1": RIVER_X1 + 1.0},
        "start": START, "backpack": BACKPACK, "car": CAR,
        "houses": houses,
        "canopy": CANOPY, "pumps": PUMPS,
        "roadPoint": (53.5, ROAD_Z), "villagePoint": (72.0, ROAD_Z), "stationPoint": (176.0, ROAD_Z),
        "bridgePoint": (230.0, ROAD_Z), "forestExit": (213.5, 14.0),
        "zombiesVillage": ZOMBIE_VILLAGE, "zombiesForest": ZOMBIE_FOREST,
        "trees": trees, "bushes": bushes,
    }
    with open(os.path.join(out, "level01.json"), "w") as f:
        json.dump(data, f)
    print("trees", len(trees), "bushes", len(bushes))


if __name__ == "__main__":
    main(sys.argv[1])
