"""House pixel art for the 3/4 house template (18 px = 1 m).

  facade_log.png / facade_brick.png / facade_plaster.png   144 x 45   front wall, 8 m x 2.5 m
  roof_shingle.png / roof_tile.png / roof_slate.png        144 x 90   roof seen from above-front, 8 m x 5 m
  doors.png      atlas 2 x 3 cells of 22 x 38: columns closed / open, rows wood, painted, metal
  windows.png    atlas 4 x 2 cells of 22 x 20: columns intact / chipped / cracked / broken, rows carved wood / white
"""
import math, os, sys
import numpy as np
from PIL import Image

R = np.random.default_rng(42)


def new(w, h, c=(0, 0, 0, 0)):
    a = np.zeros((h, w, 4), np.float32)
    a[:, :] = c
    return a


def C(*rgb):
    return np.array(list(rgb) + [255], np.float32)


def put(a, x, y, c):
    h, w = a.shape[:2]
    if 0 <= x < w and 0 <= y < h:
        a[y, x] = c


def rect(a, x0, y0, x1, y1, c):
    a[max(0, y0):y1 + 1, max(0, x0):x1 + 1] = c


def shade(c, k):
    o = c.copy()
    o[:3] = np.clip(c[:3] * k, 0, 255)
    return o


def mix(c1, c2, t):
    return c1 * (1 - t) + c2 * t


def jitter(c, amt):
    o = c.copy()
    o[:3] = np.clip(c[:3] + R.uniform(-amt, amt), 0, 255)
    return o


def darken_band(a, y0, y1, k0, k1):
    for y in range(y0, y1):
        t = (y - y0) / max(1, (y1 - y0 - 1))
        a[y, :, :3] *= (k0 * (1 - t) + k1 * t)


def fade(a, amount=0.38):
    """Faded palette: pull colours toward their grey and a warm dusty tone."""
    o = a.copy()
    lum = (o[..., 0] * 0.3 + o[..., 1] * 0.59 + o[..., 2] * 0.11)[..., None]
    o[..., :3] = o[..., :3] * (1 - amount) + lum * amount
    o[..., :3] = o[..., :3] * 0.92 + np.array([150, 140, 120], np.float32) * 0.08
    return o


def save(a, path):
    Image.fromarray(np.clip(fade(a), 0, 255).astype(np.uint8), "RGBA").save(path)


W, FH, RH = 144, 45, 90
FOUND = 4  # foundation rows at the bottom of a facade

# ------------------------------------------------------------------ facades
def foundation(a, kind="stone"):
    y0 = FH - FOUND
    base = C(112, 110, 104) if kind == "stone" else C(122, 120, 114)
    for y in range(y0, FH):
        for x in range(W):
            a[y, x] = jitter(base, 7)
    if kind == "stone":   # rubble stones with dark joints
        x = 0
        while x < W:
            w = R.integers(4, 8)
            rect(a, x, y0, x, FH - 1, C(70, 68, 64))
            for y in range(y0, FH):
                for xx in range(x + 1, min(W, x + w)):
                    a[y, xx] = jitter(mix(base, C(140, 136, 126), R.uniform(0, .5)), 6)
            x += w
        rect(a, 0, y0 + 2, W - 1, y0 + 2, C(84, 82, 78))
    a[y0, :, :3] *= 0.75          # shadow line under the wall
    a[FH - 1, :, :3] *= 0.8       # ground contact


def eave_shadow(a):
    darken_band(a, 0, 4, 0.45, 0.92)


def facade_log():
    a = new(W, FH)
    wood = C(128, 88, 54)
    hi, sh, gap = C(160, 116, 74), C(84, 56, 34), C(52, 36, 24)
    oakum = C(150, 132, 100)
    LOG = 5
    y = 0
    row = 0
    while y < FH - FOUND:
        tone = R.uniform(0.9, 1.08)
        for x in range(W):
            for k in range(LOG):
                yy = y + k
                if yy >= FH - FOUND: break
                if k == 0: c = hi
                elif k == LOG - 1: c = sh
                else: c = wood
                c = shade(jitter(c, 6), tone)
                # grain streaks
                if 0 < k < LOG - 1 and (x * 7 + yy * 13 + row) % 23 == 0:
                    c = shade(c, 0.82)
                a[yy, x] = c
        # gap with oakum (пакля) between logs
        gy = min(y + LOG, FH - FOUND - 1)
        for x in range(W):
            a[gy, x] = oakum if R.random() < 0.35 else gap
        # knots
        for _ in range(R.integers(2, 5)):
            kx, ky = R.integers(10, W - 10), y + R.integers(1, LOG - 1)
            put(a, kx, ky, C(70, 46, 28)); put(a, kx + 1, ky, C(92, 62, 38))
        # cracks along the log
        for _ in range(R.integers(1, 3)):
            cx, cy, ln = R.integers(8, W - 30), y + 2, R.integers(6, 18)
            for i in range(ln): put(a, cx + i, cy, shade(wood, .7))
        y += LOG + 1
        row += 1
    # log ends at the corners (зруб "в чашу")
    y = 0
    while y < FH - FOUND:
        for cx in (2, W - 3):
            for dy in range(-1, LOG + 1):
                for dx in range(-3, 4):
                    if dx * dx * 1.0 + (dy - LOG / 2 + .5) ** 2 * 1.6 <= 9.5:
                        r2 = dx * dx + (dy - LOG / 2 + .5) ** 2
                        c = C(186, 148, 100) if r2 > 4 else C(204, 170, 120)
                        if 3.5 < r2 < 5.0: c = C(150, 112, 72)          # growth ring
                        if r2 < 0.8: c = C(120, 84, 50)                 # pith
                        put(a, cx + dx, y + dy, c)
            put(a, cx + 3, y + 1, C(70, 46, 28))
        y += LOG + 1
    eave_shadow(a)
    foundation(a, "stone")
    return a


def facade_brick():
    a = new(W, FH)
    mortar = C(170, 160, 146)
    a[:, :] = mortar
    BH, BW = 3, 7
    for r, y in enumerate(range(0, FH - FOUND, BH + 1)):
        off = 0 if r % 2 == 0 else -(BW + 1) // 2
        x = off
        while x < W:
            base = C(152, 66, 48)
            roll = R.random()
            if roll < 0.12: base = C(118, 50, 38)
            elif roll < 0.22: base = C(172, 84, 60)
            elif roll < 0.26: base = C(96, 56, 46)        # burnt brick
            tone = R.uniform(.92, 1.06)
            for yy in range(y, min(y + BH, FH - FOUND)):
                for xx in range(max(0, x), min(W, x + BW)):
                    c = shade(jitter(base, 8), tone)
                    if yy == y: c = shade(c, 1.08)
                    if xx == x + BW - 1 or yy == y + BH - 1: c = shade(c, .9)
                    a[yy, xx] = c
            if R.random() < 0.05:  # chipped corner
                put(a, x + BW - 1, y, mortar); put(a, x + BW - 2, y, shade(mortar, .9))
            x += BW + 1
    # soot and efflorescence
    for _ in range(14):
        cx, cy = R.integers(0, W), R.integers(4, FH - FOUND - 2)
        col = C(235, 230, 220) if R.random() < .5 else C(40, 36, 34)
        for _ in range(R.integers(3, 9)):
            x, y = cx + R.integers(-3, 4), cy + R.integers(-2, 3)
            if 0 <= x < W and 0 <= y < FH - FOUND:
                a[y, x] = mix(a[y, x], col, .35)
    # corner pilasters
    for x0 in (0, W - 4):
        for y in range(0, FH - FOUND):
            for x in range(x0, x0 + 4):
                a[y, x] = shade(a[y, x], 0.9 if x0 == 0 else 0.82)
    eave_shadow(a)
    foundation(a, "concrete")
    rect(a, 0, FH - FOUND - 1, W - 1, FH - FOUND - 1, C(140, 136, 128))   # drip ledge
    return a


def facade_plaster():
    a = new(W, FH)
    base = C(166, 167, 162)
    for y in range(FH):
        for x in range(W):
            a[y, x] = jitter(base, 5)
    # dirt streaks running down from the eave
    for _ in range(18):
        x, ln = R.integers(0, W), R.integers(6, 26)
        k = R.uniform(.85, .95)
        for y in range(3, min(FH - FOUND, 3 + ln)):
            for dx in range(R.integers(1, 3)):
                if x + dx < W: a[y, x + dx] = shade(a[y, x + dx], k + (y / ln) * (1 - k))
    # plaster fallen off: exposed bricks
    for _ in range(4):
        cx, cy = R.integers(10, W - 20), R.integers(8, FH - FOUND - 8)
        rx, ry = R.integers(5, 11), R.integers(3, 6)
        for y in range(cy - ry, cy + ry + 1):
            for x in range(cx - rx, cx + rx + 1):
                d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 + R.uniform(-.25, .25)
                if d < 1 and 0 <= x < W and 0 <= y < FH - FOUND:
                    if (y % 4 == 3) or ((x + (4 if (y // 4) % 2 else 0)) % 8 == 7):
                        a[y, x] = C(150, 140, 128)
                    else:
                        a[y, x] = jitter(C(146, 72, 54), 10)
                elif d < 1.35 and 0 <= x < W and 0 <= y < FH - FOUND:
                    a[y, x] = shade(a[y, x], .78)   # broken edge of the plaster
    # cracks
    for _ in range(6):
        x, y = float(R.integers(0, W)), float(R.integers(3, 20))
        for _ in range(R.integers(8, 20)):
            if 0 <= int(x) < W and 0 <= int(y) < FH - FOUND:
                a[int(y), int(x)] = shade(a[int(y), int(x)], .62)
            x += R.uniform(-1, 1); y += 1
    # cokol (painted base)
    rect(a, 0, FH - FOUND - 3, W - 1, FH - 1, C(104, 104, 102))
    for y in range(FH - FOUND - 3, FH):
        for x in range(W):
            a[y, x] = jitter(a[y, x], 5)
    rect(a, 0, FH - FOUND - 4, W - 1, FH - FOUND - 4, C(132, 132, 128))
    eave_shadow(a)
    a[FH - 1, :, :3] *= .8
    return a


# ------------------------------------------------------------------ roofs (far slope on top, ridge, near slope, eave)
RIDGE = 28


def roof_frame(a, edge):
    a[0:RIDGE, :, :3] *= 0.72                     # far slope gets less light
    rect(a, 0, RIDGE, W - 1, RIDGE + 2, shade(edge, 1.0))   # ridge cap
    rect(a, 0, RIDGE + 1, W - 1, RIDGE + 1, shade(edge, 1.25))
    rect(a, 0, RH - 3, W - 1, RH - 1, shade(edge, .8))      # eave / fascia board
    rect(a, 0, RH - 3, W - 1, RH - 3, shade(edge, 1.1))
    for x0, x1 in ((0, 1), (W - 2, W - 1)):        # gable boards
        rect(a, x0, 0, x1, RH - 1, shade(edge, .85))
    darken_band(a, RIDGE + 3, RIDGE + 6, .8, 1.0)   # shadow under the ridge cap


def chimney(a, x):
    y = RIDGE + 8
    for yy in range(y, y + 14):
        for xx in range(x, x + 9):
            c = C(150, 70, 52) if (yy - y) % 3 else C(160, 150, 136)
            if (xx - x + (2 if ((yy - y) // 3) % 2 else 0)) % 5 == 4: c = C(160, 150, 136)
            a[yy, xx] = jitter(c, 8)
    rect(a, x - 1, y - 2, x + 9, y - 1, C(120, 116, 110))   # cap
    rect(a, x + 2, y - 1, x + 6, y + 2, C(28, 24, 22))       # flue
    for yy in range(y, y + 16):                                # shadow on the roof
        for xx in range(x + 9, x + 13):
            if 0 <= xx < W and yy < RH: a[yy, xx, :3] *= .7


def roof_shingle():
    a = new(W, RH)
    base = C(122, 100, 78)
    y, r = 0, 0
    while y < RH:
        x = -R.integers(0, 6)
        while x < W:
            w = R.integers(4, 8)
            tone = R.uniform(.82, 1.12)
            c0 = shade(jitter(base, 10), tone)
            if R.random() < .08: c0 = mix(c0, C(84, 104, 58), .6)    # moss
            for yy in range(y, min(RH, y + 4)):
                for xx in range(max(0, x), min(W, x + w)):
                    c = c0
                    if yy == y + 3: c = shade(c0, .6)
                    elif xx == x + w - 1: c = shade(c0, .7)
                    elif yy == y: c = shade(c0, 1.08)
                    a[yy, xx] = jitter(c, 4)
            x += w
        y += 4; r += 1
    for _ in range(10):   # moss clusters
        cx, cy = R.integers(4, W - 4), R.integers(RIDGE + 6, RH - 6)
        for _ in range(R.integers(6, 16)):
            x, yy = cx + R.integers(-4, 5), cy + R.integers(-2, 3)
            if 0 <= x < W and 0 <= yy < RH: a[yy, x] = jitter(C(92, 112, 60), 10)
    roof_frame(a, C(96, 72, 50))
    chimney(a, int(R.integers(20, 50)))
    return a


def roof_tile():
    a = new(W, RH)
    base = C(170, 74, 50)
    for y in range(RH):
        row = y // 5
        for x in range(W):
            col = (x + (3 if row % 2 else 0)) % 6
            k = [1.18, 1.08, 1.0, .92, .84, .74][col]
            yy = y % 5
            if yy == 4: k *= .62
            elif yy == 0: k *= 1.05
            a[y, x] = jitter(shade(base, k * R.uniform(.97, 1.03)), 4)
    for _ in range(8):   # replaced / faded tiles
        x, y = R.integers(0, W - 6), R.integers(RIDGE + 4, RH - 8)
        y -= y % 5; x -= x % 6
        for yy in range(y, y + 4):
            for xx in range(x, x + 6):
                a[yy, xx, :3] *= R.choice([.8, 1.15])
    roof_frame(a, C(120, 56, 40))
    chimney(a, int(R.integers(90, 120)))
    return a


def roof_slate():
    a = new(W, RH)   # шифер: corrugated asbestos sheets
    base = C(150, 152, 146)
    SW, SH = 24, 22
    for y in range(RH):
        sr = y // SH
        for x in range(W):
            xs = x + (12 if sr % 2 else 0)
            k = [1.12, 1.0, .84, .96][xs % 4]
            a[y, x] = jitter(shade(base, k), 4)
            if xs % SW == 0: a[y, x] = shade(a[y, x], .8)          # sheet overlap
            if y % SH == SH - 1: a[y, x] = shade(a[y, x], .62)     # bottom edge of the sheet row
    for _ in range(16):   # lichen and stains
        cx, cy = R.integers(0, W), R.integers(0, RH)
        col = R.choice([0, 1])
        for _ in range(R.integers(5, 14)):
            x, y = cx + R.integers(-3, 4), cy + R.integers(-2, 3)
            if 0 <= x < W and 0 <= y < RH:
                a[y, x] = mix(a[y, x], C(110, 120, 70) if col else C(80, 76, 66), .5)
    # one broken corner
    bx, by = int(R.integers(60, 120)), RIDGE + 30
    for y in range(by, by + 6):
        for x in range(bx, bx + 8 - (y - by)):
            a[y, x] = C(46, 40, 34) if (x + y) % 5 else C(80, 60, 40)
    roof_frame(a, C(110, 110, 104))
    chimney(a, int(R.integers(20, 40)))
    return a


# ------------------------------------------------------------------ doors 22 x 38, leaf 20 x 36 inside a casing
DW, DH = 22, 38
DOOR_OPEN_DARK = C(26, 22, 20)


def door_leaf(kind):
    a = new(20, 36)
    if kind == "wood":
        for x in range(20):
            plank = x // 4
            tone = [1.0, .92, 1.06, .96, 1.02][plank]
            for y in range(36):
                c = shade(C(132, 92, 56), tone)
                if x % 4 == 3: c = shade(c, .65)
                if (x * 5 + y * 3 + plank) % 17 == 0: c = shade(c, .85)
                a[y, x] = jitter(c, 5)
        for y0 in (4, 30):   # battens
            rect(a, 0, y0, 19, y0 + 2, C(110, 76, 46)); rect(a, 0, y0 + 2, 19, y0 + 2, C(80, 54, 32))
        for i in range(24):   # diagonal brace
            x = int(1 + i * 18 / 24); y = 30 - i
            rect(a, x, y, x + 1, y, C(116, 80, 48))
        for y in (5, 31):
            put(a, 2, y, C(40, 40, 42)); put(a, 17, y, C(40, 40, 42))   # nails
        rect(a, 16, 17, 17, 18, C(36, 34, 34))                          # handle
    elif kind == "painted":
        green = C(72, 112, 84)
        for y in range(36):
            for x in range(20):
                a[y, x] = jitter(green, 5)
        for (x0, y0, x1, y1) in ((3, 3, 16, 15), (3, 19, 16, 32)):   # panels
            rect(a, x0, y0, x1, y0, shade(green, .7)); rect(a, x0, y0, x0, y1, shade(green, .7))
            rect(a, x0, y1, x1, y1, shade(green, 1.18)); rect(a, x1, y0, x1, y1, shade(green, 1.18))
        for _ in range(10):  # peeling paint shows the wood
            cx, cy = R.integers(1, 19), R.integers(1, 35)
            for _ in range(R.integers(2, 6)):
                x, y = cx + R.integers(-1, 2), cy + R.integers(-1, 2)
                if 0 <= x < 20 and 0 <= y < 36: a[y, x] = jitter(C(136, 104, 70), 8)
        rect(a, 16, 17, 17, 18, C(190, 170, 90))                         # brass knob
        put(a, 16, 20, C(30, 30, 30))                                   # key hole
    else:  # metal
        steel = C(112, 116, 120)
        for y in range(36):
            for x in range(20):
                a[y, x] = jitter(steel, 4)
        rect(a, 0, 0, 19, 0, shade(steel, 1.2)); rect(a, 0, 0, 0, 35, shade(steel, 1.15))
        rect(a, 19, 0, 19, 35, shade(steel, .7)); rect(a, 0, 35, 19, 35, shade(steel, .7))
        rect(a, 2, 12, 17, 12, shade(steel, .8)); rect(a, 2, 24, 17, 24, shade(steel, .8))
        for y in (2, 11, 13, 23, 25, 33):
            for x in (2, 17):
                put(a, x, y, C(70, 72, 76)); put(a, x, y - 1, C(160, 164, 168))   # rivets
        for _ in range(6):   # rust streaks
            x, y0 = R.integers(1, 19), R.integers(0, 20)
            for y in range(y0, min(36, y0 + R.integers(4, 12))):
                a[y, x] = mix(a[y, x], C(140, 74, 40), .55)
        rect(a, 15, 17, 17, 18, C(50, 50, 54)); put(a, 15, 17, C(150, 150, 156))
    return a


def door_cell(kind, open_):
    a = new(DW, DH)
    casing = {"wood": C(96, 66, 40), "painted": C(200, 196, 186), "metal": C(84, 86, 90)}[kind]
    rect(a, 0, 0, DW - 1, DH - 1, casing)
    rect(a, 0, 0, DW - 1, 0, shade(casing, 1.15)); rect(a, DW - 1, 0, DW - 1, DH - 1, shade(casing, .75))
    leaf = door_leaf(kind)
    if not open_:
        a[1:37, 1:21] = leaf
    else:
        rect(a, 1, 1, 20, 36, DOOR_OPEN_DARK)
        # floor boards seen through the doorway
        for y in range(28, 37):
            for x in range(1, 21):
                k = .35 + (y - 28) * .05
                a[y, x] = shade(C(150, 112, 74), k) if (x + y // 3) % 5 else shade(C(110, 80, 52), k)
        # light falling in
        for y in range(26, 37):
            for x in range(6, 16):
                a[y, x, :3] = np.clip(a[y, x, :3] * 1.25, 0, 255)
        # door leaf swung inwards: a thin strip on the hinge side
        a[1:37, 1:5] = shade(leaf[:, 0:4], .7)
        rect(a, 4, 1, 4, 36, shade(leaf[0, 0], .45))
    rect(a, 0, DH - 1, DW - 1, DH - 1, C(90, 88, 84))   # threshold
    return a


# ------------------------------------------------------------------ windows 22 x 20
WW, WH = 22, 20
GLASS = C(58, 76, 94)


def window_cell(frame, state, seed):
    rr = np.random.default_rng(seed)
    a = new(WW, WH)
    fc = C(116, 80, 48) if frame == "carved" else C(214, 212, 204)
    fd = shade(fc, .72)
    gx0, gy0, gx1, gy1 = 3, 4, 18, 16
    # frame
    rect(a, 1, 2, 20, 18, fc)
    # glass panes with sky reflection
    for y in range(gy0, gy1 + 1):
        for x in range(gx0, gx1 + 1):
            t = (y - gy0) / (gy1 - gy0)
            a[y, x] = mix(C(94, 116, 136), GLASS, t)
            if (x - y) % 9 in (0, 1) and x - y > -6: a[y, x] = mix(a[y, x], C(170, 196, 214), .55)
    rect(a, 10, gy0, 11, gy1, fc)       # mullion
    rect(a, gx0, 9, gx1, 10, fc)        # transom
    rect(a, gx0, gy0, gx1, gy0, shade(GLASS, .6))   # shadow under the frame top
    rect(a, 0, 18, 21, 19, shade(fc, .85)); rect(a, 0, 18, 21, 18, shade(fc, 1.1))   # sill
    if frame == "carved":  # наличник: decorative top with teeth and side boards
        rect(a, 0, 0, 21, 2, fc); rect(a, 0, 0, 21, 0, shade(fc, 1.2))
        for x in range(1, 21, 3): put(a, x, 3, fd)
        for x in (4, 10, 11, 17): put(a, x, 1, C(170, 130, 80))
        rect(a, 0, 2, 0, 18, fd); rect(a, 21, 2, 21, 18, fd)
    else:
        rect(a, 1, 1, 20, 1, shade(fc, .9))
        rect(a, 0, 2, 0, 18, shade(fc, .85)); rect(a, 21, 2, 21, 18, shade(fc, .85))

    dark = C(20, 20, 24)
    panes = [(gx0, gy0 + 1, 9, 8), (12, gy0 + 1, gx1, 8), (gx0, 11, 9, gy1), (12, 11, gx1, gy1)]
    if state == "chipped":   # a small hole in one pane
        x0, y0, x1, y1 = panes[rr.integers(0, 4)]
        cx, cy = rr.integers(x0 + 1, x1), rr.integers(y0 + 1, y1)
        for dx, dy in ((0, 0), (1, 0), (0, 1), (-1, 0), (0, -1), (1, 1)):
            put(a, cx + dx, cy + dy, dark)
        for d in ((2, -1), (-2, 1), (1, 2)): put(a, cx + d[0], cy + d[1], C(200, 214, 222))
    elif state == "cracked":
        cx, cy = rr.integers(5, 16), rr.integers(6, 14)
        for ang in rr.uniform(0, 6.28, 5):
            for i in range(1, 9):
                x, y = int(round(cx + math.cos(ang) * i)), int(round(cy + math.sin(ang) * i * .8))
                if gx0 <= x <= gx1 and gy0 + 1 <= y <= gy1 and not (10 <= x <= 11 or 9 <= y <= 10):
                    put(a, x, y, C(214, 226, 232))
        put(a, cx, cy, C(235, 240, 244))
    elif state == "broken":
        for (x0, y0, x1, y1) in panes:
            if rr.random() < .85:
                for y in range(y0, y1 + 1):
                    for x in range(x0, x1 + 1):
                        edge = min(x - x0, x1 - x, y - y0, y1 - y)
                        if edge >= rr.integers(0, 2) or rr.random() < .55:
                            a[y, x] = dark
                # jagged shard left in the frame
                sx = x0 + rr.integers(0, 3)
                for i in range(rr.integers(2, 5)):
                    put(a, sx, y0 + i, mix(GLASS, C(160, 186, 204), .5))
        if frame == "carved":
            rect(a, 2, 11, 19, 12, C(128, 96, 60)); rect(a, 2, 12, 19, 12, C(90, 64, 40))   # a board nailed across
            put(a, 3, 11, C(40, 40, 40)); put(a, 18, 11, C(40, 40, 40))
    return a


def main(out):
    os.makedirs(out, exist_ok=True)
    save(facade_log(), os.path.join(out, "facade_log.png"))
    save(facade_brick(), os.path.join(out, "facade_brick.png"))
    save(facade_plaster(), os.path.join(out, "facade_plaster.png"))
    save(roof_shingle(), os.path.join(out, "roof_shingle.png"))
    save(roof_tile(), os.path.join(out, "roof_tile.png"))
    save(roof_slate(), os.path.join(out, "roof_slate.png"))
    doors = new(DW * 2, DH * 3)
    for r, kind in enumerate(("wood", "painted", "metal")):
        for c, op in enumerate((False, True)):
            doors[r * DH:(r + 1) * DH, c * DW:(c + 1) * DW] = door_cell(kind, op)
    save(doors, os.path.join(out, "doors.png"))
    wins = new(WW * 4, WH * 2)
    for r, fr in enumerate(("carved", "white")):
        for c, st in enumerate(("intact", "chipped", "cracked", "broken")):
            wins[r * WH:(r + 1) * WH, c * WW:(c + 1) * WW] = window_cell(fr, st, r * 10 + c)
    save(wins, os.path.join(out, "windows.png"))


if __name__ == "__main__":
    main(sys.argv[1])
