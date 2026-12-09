"""Player sprite sheets (48x48 cells, character drawn in the original 32x32 space) built on the ORIGINAL player model (player_sheet.png): same palette, head, hood,
torso, sleeves, two-tone jeans and shoes; new in-between frames and poses.

Outputs (48x48 cells, same grid; the 32x32 character is at offset 8,12):
  player_anim.png          body (no hands, no weapon - like the original)
  weapon_<name>.png        overlay layer: hands + the item, drawn over the body
  icon_<name>.png          16x16 inventory / pickup icons

Grid: column = dir * 6 + frame, dirs 0 down, 1 up, 2 right, 3 left (mirror of right).
Rows:
  0 idle (breathing)   1 walk   2 run          (overlay: item carried in the right hand)
  3 aim stand          4 aim walk   5 recoil   6 raise   7 reload   (pistol)
  8 melee swing (axe, machete, crowbar, stick)   9 stab / punch (knife, fists)
  10 crouch idle   11 crouch walk (silent sneaking)
Body cells get a shading pass (light from the top-left, rim shadows, cloth variation).
Walk/run: frames 0 and 3 are foot contacts (footstep sounds). Melee: frame 3 is the hit.
"""
import math, os, sys
from PIL import Image

F, COLS, ROWS = 48, 24, 12   # 48x48 cells; the 32x32 character sits at (OX, OY) so long weapons fit
OX, OY = 8, 12

# original palette (player_sheet.png)
SKIN = (230, 199, 179, 255)   # a
NECK = (136, 136, 136, 255)   # b
HOOD_D = (102, 102, 102, 255)  # c  shoulders / shadow
HOOD = (153, 153, 153, 255)   # d  torso
SLEEVE = (170, 170, 170, 255)  # e  sleeves
JEAN_F = (26, 43, 77, 255)    # f  navy leg
JEAN_G = (45, 106, 134, 255)  # g  teal leg
SHOE = (34, 34, 34, 255)      # h
SLEEVE_FAR = (150, 150, 150, 255)  # far arm in side view, a touch darker for depth
HOOD_M = (138, 138, 140, 255)      # pocket
SLEEVE_D = (142, 142, 146, 255)    # cuffs
STRING = (206, 204, 196, 255)      # hood drawstrings
SOLE = (70, 64, 58, 255)


def shade_c(c, k):
    return tuple(max(0, min(255, int(round(v * k)))) for v in c[:3]) + (255,)

GUN_D, GUN_M, GUN_H = (38, 38, 42, 255), (82, 82, 90, 255), (125, 125, 135, 255)
FLASH_Y, FLASH_O = (255, 236, 140, 255), (255, 160, 50, 255)


class Canvas:
    """Drawing uses the original 32x32 coordinates; pixels are stored in cell coordinates (+OX, +OY)."""
    def __init__(self, size=F, ox=OX, oy=OY):
        self.px = {}
        self.size, self.ox, self.oy = size, ox, oy

    def put(self, x, y, c):
        x, y = int(round(x)) + self.ox, int(round(y)) + self.oy
        if 0 <= x < self.size and 0 <= y < self.size:
            self.px[(x, y)] = c

    def rect(self, x0, y0, x1, y1, c):
        for y in range(int(round(y0)), int(round(y1)) + 1):
            for x in range(int(round(x0)), int(round(x1)) + 1):
                self.put(x, y, c)

    def line(self, x0, y0, x1, y1, c, w=1):
        n = int(max(abs(x1 - x0), abs(y1 - y0)) * 3) + 1
        for i in range(n + 1):
            t = i / n
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            for k in range(w):
                for j in range(w if w > 2 else 1):
                    self.put(x + k, y + j, c)

    def art(self, x0, y0, rows, pal):
        for j, row in enumerate(rows):
            for i, ch in enumerate(row):
                if ch in pal:
                    self.put(x0 + i, y0 + j, pal[ch])

    def mirrored(self):
        c = Canvas(self.size, self.ox, self.oy)
        for (x, y), col in self.px.items():
            c.px[(self.size - 1 - x, y)] = col
        return c

    def image(self):
        im = Image.new("RGBA", (self.size, self.size), (0, 0, 0, 0))
        for (x, y), col in self.px.items():
            im.putpixel((x, y), col)
        return im


PAL = {"a": SKIN, "b": NECK, "c": HOOD_D, "d": HOOD, "e": SLEEVE, "f": JEAN_F, "g": JEAN_G, "h": SHOE}

# ------------------------------------------------------------------ items (overlay)
# template: {(u, v): colour}; u runs from the grip along the item, +v is to the right of the axis
# (for an item pointing right, +v is down).
def tpl(parts):
    t = {}
    for (u0, u1, v0, v1, c) in parts:
        for u in range(u0, u1 + 1):
            for v in range(v0, v1 + 1):
                t[(u, v)] = c
    return t

WOOD, WOOD_D = (139, 94, 52, 255), (98, 64, 34, 255)
STEEL, STEEL_L, STEEL_D = (150, 156, 162, 255), (212, 216, 220, 255), (92, 96, 102, 255)
GRIP_D = (52, 38, 30, 255)
RED, RED_D = (168, 40, 36, 255), (112, 24, 22, 255)

ITEMS = {
    "pistol": tpl([(0, 4, -1, -1, GUN_D), (0, 4, -2, -2, GUN_M), (1, 1, -2, -2, GUN_H), (0, 1, 0, 1, GUN_D)]),
    "knife": tpl([(-1, 1, 0, 0, GRIP_D), (2, 2, -1, 1, STEEL_D), (3, 6, 0, 0, STEEL_L), (3, 5, 1, 1, STEEL), (7, 7, 0, 0, STEEL_L)]),
    "machete": tpl([(-1, 2, 0, 0, GRIP_D), (3, 11, 0, 0, STEEL_L), (3, 10, 1, 1, STEEL), (4, 11, -1, -1, STEEL_D), (12, 12, 0, 0, STEEL_L)]),
    "axe": tpl([(-2, 10, 0, 0, WOOD), (-2, -2, 0, 0, WOOD_D), (8, 10, -1, -1, STEEL_D), (8, 10, 1, 2, STEEL), (7, 11, 3, 3, STEEL_L), (11, 11, 0, 0, WOOD_D)]),
    "crowbar": tpl([(-1, 11, 0, 0, RED), (2, 9, -1, -1, RED_D), (-2, -2, -1, 0, STEEL_D), (12, 12, 0, 1, RED), (11, 11, 2, 2, STEEL_D)]),
    "stick": tpl([(-2, 11, 0, 0, WOOD), (-1, 10, 1, 1, WOOD_D), (4, 4, -1, -1, WOOD_D), (8, 8, 2, 2, WOOD_D)]),
    "fists": {},
}
SWING = ("axe", "machete", "crowbar", "stick")
STAB = ("knife", "fists")


def stamp_item(c, name, gx, gy, ang, scale=1.0):
    t = ITEMS[name]
    if not t:
        return
    a = math.radians(ang)
    ca, sa = math.cos(a), math.sin(a)
    for y in range(-c.oy, c.size - c.oy):
        for x in range(-c.ox, c.size - c.ox):
            dx, dy = x - gx, y - gy
            u = (dx * ca + dy * sa) / max(scale, 0.05)
            v = -dx * sa + dy * ca
            key = (int(round(u)), int(round(v)))
            if key in t:
                c.put(x, y, t[key])


def hand(c, hx, hy):
    c.rect(hx, hy, hx + 1, hy + 1, SKIN)


# ------------------------------------------------------------------ front / back (from frame 0 of the original)
FRONT_HEAD = [
    "..aaa..",
    ".aaaaa.",
    ".aaaaa.",
    ".aaaaa.",
    ".aaaaa.",
    "baaaaab",
]
# legs: liftL, liftR, fwdL, fwdR, bob, swingL, swingR (swing: + = arm toward the camera = longer)
WALK_FB = [(0, 0, 0, 1, 0, 1, -1), (1, 0, 0, 0, 1, 0, 0), (2, 0, 0, 0, 0, 0, 0),
           (0, 0, 1, 0, 0, -1, 1), (0, 1, 0, 0, 1, 0, 0), (0, 2, 0, 0, 0, 0, 0)]
RUN_FB = [(1, 0, 0, 1, 0, 2, -2), (2, 0, 0, 0, 1, 1, -1), (3, 1, 0, 0, -1, 0, 0),
          (0, 1, 1, 0, 0, -2, 2), (0, 2, 0, 0, 1, -1, 1), (1, 3, 0, 0, -1, 0, 0)]
IDLE_FB = [(0, 0, 0, 0, b, 0, 0) for b in (0, 0, 0, 1, 1, 0)]
CROUCH_FB = [(0, 0, 0, 0, b, 0, 0) for b in (3, 3, 3, 3, 3, 3)]
CROUCH_WALK_FB = [(0, 0, 0, 1, 3, 1, -1), (1, 0, 0, 0, 3, 0, 0), (0, 0, 0, 0, 3, 0, 0),
                  (0, 0, 1, 0, 3, -1, 1), (0, 1, 0, 0, 3, 0, 0), (0, 0, 0, 0, 3, 0, 0)]
STILL_FB = (0, 0, 0, 0, 0, 0, 0)


def fb_body(back, legs, arms="hang", run=False, arm_targets=None, crouch=False):
    """Returns (canvas, hand positions {'L':(x,y),'R':(x,y)}) - L/R are screen sides."""
    liftL, liftR, fwdL, fwdR, b, swL, swR = legs
    c = Canvas()
    colL, colR = (JEAN_G, JEAN_F) if back else (JEAN_F, JEAN_G)
    # legs: screen-left x14-16, screen-right x17-20 (as in the original); feet stay on the ground
    for x0, x1, lift, fwd, col in ((14, 16, liftL, fwdL, colL), (17, 20, liftR, fwdR, colR)):
        bottom = 23 + fwd - lift
        c.rect(x0, 16 + b, x1, bottom, col)
        if crouch:   # bent knees stick out to the sides, a darker crease behind them
            kx = x0 - 1 if x0 < 17 else x1 + 1
            c.rect(kx, 17 + b, kx, min(bottom, 19 + b), col)
            c.rect(x0, 19 + b, x1, 19 + b, shade_c(col, 0.78))
        else:
            c.put(x0 + 1, 19 + b + (fwd - lift) // 2, shade_c(col, 1.12))   # knee highlight
        c.rect(x0, bottom + 1, x1, bottom + 2, SHOE)
        c.rect(x0, bottom + 2, x1, bottom + 2, SOLE)
    # torso
    c.art(14, 2 + b, FRONT_HEAD, PAL)
    c.rect(14, 9 + b, 20, 15 + b, HOOD)
    c.art(13, 8 + b, ["cdd...ddc"], PAL)
    c.rect(16, 8 + b, 18, 8 + b, HOOD if back else SKIN)   # chin from the front, hood collar from the back
    if back:
        c.rect(15, 9 + b, 19, 10 + b, NECK)                  # hood lying on the back
        c.rect(16, 11 + b, 18, 11 + b, HOOD_D)               # its shadow
        c.put(17, 13 + b, HOOD_D)                            # back seam
    else:
        c.put(16, 9 + b, STRING); c.put(18, 9 + b, STRING); c.put(16, 10 + b, STRING); c.put(18, 11 + b, STRING)  # drawstrings
        c.rect(15, 13 + b, 19, 14 + b, HOOD_M)               # kangaroo pocket
        c.rect(15, 13 + b, 19, 13 + b, HOOD_D)
    c.rect(14, 15 + b, 20, 15 + b, HOOD_D)                   # ribbed hem
    c.rect(12, 9 + b, 13, 10 + b, HOOD_D)
    c.rect(21, 9 + b, 22, 10 + b, HOOD_D)
    hands = {}
    if arms == "hang":
        for side, x0, sw in (("L", 12, swL), ("R", 21, swR)):
            if run:   # bent arms: shorter, hands come up
                end = 14 + b + max(0, sw)
            else:
                end = 16 + b + sw
            c.rect(x0, 11 + b, x0 + 1, end, SLEEVE)
            c.rect(x0, end, x0 + 1, end, SLEEVE_D)                # cuff
            c.put(x0 + (1 if side == "L" else 0), end + 1, SLEEVE)  # tapered cuff like the original
            hands[side] = (x0, end + 1)
    else:
        for side, (hx, hy) in arm_targets.items():
            sx = 12 if side == "L" else 21
            c.line(sx, 11 + b, hx, hy, SLEEVE, 2)
            hands[side] = (hx, hy)
    return c, hands


# ------------------------------------------------------------------ side (from frames 2/3 of the original), facing right
SIDE_HEAD = [
    "...aaa.",
    "..aaaaa",
    "..aaaaa",
    "..aaaaa",
    ".daaaaa",
    "ddaaaaa",
    "ddddaaa",
    "ddcccd.",
    ".dcccd.",
    "..cccdd",
]
WALK_SIDE = [(26, 16), (12, 4), (0, 0), (-14, -20), (-20, -42), (16, -22)]
RUN_SIDE = [(34, 22), (12, -4), (-22, -30), (-32, -78), (8, -72), (44, 10)]
IDLE_SIDE = [(4, 0)] * 6
# crouch: near thigh forward, far knee low (almost kneeling)
CROUCH_NEAR = [(82, -6)] * 6
CROUCH_FAR = [(48, -88)] * 6
CROUCH_WALK_NEAR = [(86, -4), (78, -12), (66, -30), (50, -84), (62, -60), (76, -20)]
CROUCH_WALK_FAR = [(50, -84), (62, -60), (76, -20), (86, -4), (78, -12), (66, -30)]
THIGH, SHIN = 4.0, 4.0
HIP = (17, 18)


def leg_pts(hx, hy, a):
    t, s = math.radians(a[0]), math.radians(a[1])
    kx, ky = hx + THIGH * math.sin(t), hy + THIGH * math.cos(t)
    return (kx, ky), (kx + SHIN * math.sin(s), ky + SHIN * math.cos(s))


def side_body(near, far, flight=0, lean=0, arms="swing", run=False, arm_targets=None, swing_angle=0.0, hunch=0):
    c = Canvas()
    _, (_, fn) = leg_pts(0, 0, near)
    _, (_, ff) = leg_pts(0, 0, far)
    hip_y = 25 - round(max(fn, ff)) - flight      # lowest ankle on y=25, shoes on 26-27
    s = hip_y - HIP[1]
    hx = HIP[0]

    def leg(a, col):
        (kx, ky), (fx, fy) = leg_pts(hx, hip_y, a)
        c.line(hx - 1, hip_y, kx - 1, ky, col, 3)
        c.line(kx - 1, ky, fx - 1, fy, col, 3)
        c.rect(fx - 2, fy + 1, fx + 1, fy + 2, SHOE)

    leg(far, JEAN_F)
    L = lean
    sx, sy = 16 + L, 11 + s   # shoulder pivot
    hands = {}

    def swing_arm(angle, col, bent):
        a = math.radians(angle)
        ex, ey = sx + 3 * math.sin(a), sy + 3 * math.cos(a)
        fa = math.radians(angle + (80 if bent else 10))
        hx2, hy2 = ex + 3 * math.sin(fa), ey + 3 * math.cos(fa)
        c.line(sx, sy, ex, ey, col, 3 if col == SLEEVE else 2)
        c.line(ex, ey, hx2, hy2, col, 3 if col == SLEEVE else 2)
        return int(round(hx2)), int(round(hy2)) + 1

    if arms == "swing":
        hands["far"] = swing_arm(-swing_angle, SLEEVE_FAR, run)
    elif "far" in (arm_targets or {}):
        fx, fy = arm_targets["far"]
        c.line(sx, sy - 1, fx, fy, SLEEVE_FAR, 2)
        hands["far"] = (fx, fy)
    else:
        hands["far"] = swing_arm(0, SLEEVE_FAR, False)

    # body from the original side frame
    c.art(13 + L + hunch, 2 + s + hunch, SIDE_HEAD, PAL)
    c.rect(15 + L, 12 + s, 19 + L, 17 + s, HOOD)
    c.rect(15 + L, 12 + s, 15 + L, 17 + s, HOOD_D)
    c.rect(16 + L, 17 + s, 19 + L, 17 + s, HOOD_D)           # ribbed hem
    c.rect(17 + L, 15 + s, 19 + L, 15 + s, HOOD_M)           # pocket edge
    leg(near, JEAN_G)

    if arms == "swing":
        hands["near"] = swing_arm(swing_angle, SLEEVE, run)
    else:
        nx, ny = arm_targets["near"]
        c.line(sx, sy, nx, ny, SLEEVE, 2)
        hands["near"] = (nx, ny)
    return c, hands


# ------------------------------------------------------------------ poses
SWING_SIDE = [((17, 6), -100, 1), ((14, 4), -150, 1), ((20, 5), -45, 1), ((23, 10), 15, 1), ((21, 14), 65, 1), ((18, 15), 95, 1)]
SWING_FRONT = [((20, 5), -80, 1), ((19, 1), -95, 1), ((18, 7), -90, .35), ((16, 13), 95, .6), ((15, 15), 110, .9), ((19, 15), 80, 1)]
SWING_BACK = [((13, 5), -100, 1), ((14, 1), -85, 1), ((16, 3), -90, .8), ((16, 5), -90, .5), ((16, 8), -90, .3), ((13, 13), 100, 1)]
STAB_SIDE = [((19, 12), 0, 1), ((15, 12), -5, 1), ((21, 11), 0, 1), ((24, 11), 0, 1), ((21, 12), 5, 1), ((19, 12), 0, 1)]
STAB_FRONT = [((20, 14), 90, .6), ((21, 12), 80, .8), ((19, 14), 90, .5), ((17, 16), 90, .3), ((18, 15), 90, .5), ((20, 14), 90, .6)]
STAB_BACK = [((13, 13), -90, .6), ((12, 12), -95, .8), ((15, 10), -90, .5), ((16, 7), -90, .3), ((15, 10), -90, .5), ((13, 13), -90, .6)]
RELOAD_FREE = [(19, 12), (18, 15), (16, 17), (18, 15), (20, 12), (21, 10)]


def side_legs(row, f):
    if row == 10: return CROUCH_NEAR[f], CROUCH_FAR[f], 0, 1
    if row == 11: return CROUCH_WALK_NEAR[f], CROUCH_WALK_FAR[f], 0, 1
    if row == 1: return WALK_SIDE[f], WALK_SIDE[(f + 3) % 6], 0, 0
    if row == 2: return RUN_SIDE[f], RUN_SIDE[(f + 3) % 6], (1 if f in (2, 5) else 0), 1
    if row == 4: return WALK_SIDE[f], WALK_SIDE[(f + 3) % 6], 0, 0
    if row == 8 and f in (3, 4): return WALK_SIDE[0], WALK_SIDE[3], 0, 0   # lunge into the hit
    if row == 9 and f in (2, 3, 4): return WALK_SIDE[0], WALK_SIDE[3], 0, 0
    return IDLE_SIDE[f], IDLE_SIDE[f], 0, 0


def fb_legs(row, f):
    if row == 10: return CROUCH_FB[f]
    if row == 11: return CROUCH_WALK_FB[f]
    if row == 0: return IDLE_FB[f]
    if row in (1, 4): return WALK_FB[f]
    if row == 2: return RUN_FB[f]
    if row == 8 and f in (3, 4): return WALK_FB[3]
    if row == 9 and f in (2, 3, 4): return WALK_FB[3]
    return STILL_FB


def build(row, d, f, item):
    """Returns (body canvas, overlay canvas) for one cell; item = overlay item name."""
    body_only = item is None
    ov = Canvas()
    if d in (0, 1):
        back = d == 1
        grip_side = "L" if back else "R"     # the right hand is on screen-right when facing us
        free_side = "R" if back else "L"
        legs = fb_legs(row, f)
        b = legs[4]
        if row in (0, 1, 2, 10, 11):
            body, hands = fb_body(back, legs, "hang", run=row == 2, crouch=row >= 10)
            if item and item != "fists":
                hx, hy = hands[grip_side]
                ang = (100 if back else 80) if item != "pistol" else 90
                stamp_item(ov, item, hx + (1 if not back else 0), hy + 1, ang, 0.9 if item != "pistol" else 1)
                hand(ov, hx, hy)
            return body, ov
        if row in (3, 4, 5):
            r = -1 if row == 5 else 0
            if not back:
                body, _ = fb_body(back, legs, "targets", arm_targets={"L": (16, 13 + b + r), "R": (17, 13 + b + r)})
                if item == "pistol":
                    ov.rect(16, 15 + b + r, 18, 16 + b + r, GUN_D); ov.put(16, 15 + b + r, GUN_M); ov.put(17, 16 + b + r, (8, 8, 8, 255))
                    ov.rect(16, 13 + b + r, 18, 14 + b + r, SKIN)
                    if row == 5:
                        ov.rect(16, 17 + b + r, 18, 17 + b + r, FLASH_O); ov.put(17, 17 + b + r, FLASH_Y); ov.put(17, 18 + b + r, FLASH_Y)
                        ov.put(15, 16 + b + r, FLASH_O); ov.put(19, 16 + b + r, FLASH_O)
            else:
                body, _ = fb_body(back, legs, "targets", arm_targets={"L": (15, 7 + b), "R": (18, 7 + b)})
                if item == "pistol":
                    ov.rect(17, 0 + b + r + 1, 17, 1 + b + r + 1, GUN_D)
                    if row == 5: ov.put(17, 0, FLASH_Y); ov.put(16, 0, FLASH_O); ov.put(18, 0, FLASH_O)
            return body, ov
        if row == 6:
            if not back:
                body, _ = fb_body(back, legs, "targets", arm_targets={"L": (16, 14), "R": (17, 14)})
                if item == "pistol":
                    stamp_item(ov, "pistol", 18, 16, 90); ov.rect(16, 14, 18, 15, SKIN)
            else:
                body, _ = fb_body(back, legs, "targets", arm_targets={"L": (15, 9), "R": (18, 9)})
            return body, ov
        if row == 7:
            fr = RELOAD_FREE[f]
            if not back:
                gun_h, free_h = (18, 11), (13 + (fr[0] - 16) // 2, fr[1])
            else:
                gun_h, free_h = (14, 11), (20 - (fr[0] - 16) // 2, fr[1])
            body, _ = fb_body(back, legs, "targets", arm_targets={grip_side: gun_h, free_side: free_h})
            if item == "pistol":
                stamp_item(ov, "pistol", gun_h[0] + 1, gun_h[1], -60 if not back else -120)
                hand(ov, *gun_h)
                hand(ov, *free_h)
                if f in (2, 3): ov.rect(free_h[0], free_h[1] + 2, free_h[0], free_h[1] + 3, GUN_D)
            return body, ov
        if row in (8, 9):
            seq = (SWING_FRONT if row == 8 else STAB_FRONT) if not back else (SWING_BACK if row == 8 else STAB_BACK)
            (hx, hy), ang, sc = seq[f]
            hy += b
            if row == 8:
                targets = {"L": (hx - 1, hy), "R": (hx, hy)}
            else:
                rest = 16 + b
                targets = {grip_side: (hx, hy), free_side: ((12 if free_side == "L" else 21), rest)}
            body, _ = fb_body(back, legs, "targets", arm_targets=targets)
            if item:
                ok = (row == 8 and item in SWING) or (row == 9 and item in STAB)
                if ok:
                    stamp_item(ov, item, hx + 1, hy + 1, ang, sc)
                    hand(ov, hx, hy)
                    if row == 8: hand(ov, hx - 1, hy)
                    else:
                        fx, fy = targets[free_side]
                        if item == "fists": hand(ov, fx, fy + 1)
            return body, ov

    # side, facing right (left = mirror)
    near, far, flight, lean = side_legs(row, f)
    if row in (0, 1, 2, 10, 11):
        swing = 0 if row in (0, 10) else -near[0] * (1.2 if row == 2 else 0.9) if row != 11 else 12 - near[0] * 0.3
        body, hands = side_body(near, far, flight, lean, "swing", run=row in (2, 11), swing_angle=swing, hunch=1 if row >= 10 else 0)
        if item and item != "fists":
            hx, hy = hands["near"]
            arm_dir = 90 - swing   # degrees, 0 = forward
            ang = (arm_dir - 40) if item == "pistol" else (arm_dir - 25)
            stamp_item(ov, item, hx + 1, hy, ang, 0.9 if item != "pistol" else 1)
            hand(ov, hx, hy - 1)
        return body, ov
    if row in (3, 4, 5):
        r = -1 if row == 5 else 0
        body, _ = side_body(near, far, 0, 0, "targets", arm_targets={"near": (21 + r, 11 + r), "far": (21 + r, 10 + r)})
        if item == "pistol":
            stamp_item(ov, "pistol", 23 + r, 12 + r, 0)
            hand(ov, 22 + r, 11 + r)
            if row == 5:
                ov.rect(28 + r, 9 + r, 29 + r, 10 + r, FLASH_O); ov.put(28 + r, 9 + r, FLASH_Y); ov.put(30 + r, 10 + r, FLASH_Y)
                ov.put(28 + r, 8 + r, FLASH_O); ov.put(28 + r, 11 + r, FLASH_O)
        return body, ov
    if row == 6:
        body, _ = side_body(near, far, 0, 0, "targets", arm_targets={"near": (20, 14), "far": (20, 13)})
        if item == "pistol":
            stamp_item(ov, "pistol", 22, 15, 35)
            hand(ov, 20, 14)
        return body, ov
    if row == 7:
        fr = RELOAD_FREE[f]
        body, _ = side_body(near, far, 0, 0, "targets", arm_targets={"near": (20, 11), "far": fr})
        if item == "pistol":
            stamp_item(ov, "pistol", 21, 11, -20)
            hand(ov, 20, 11)
            hand(ov, fr[0], fr[1])
            if f in (2, 3): ov.rect(fr[0], fr[1] + 2, fr[0], fr[1] + 3, GUN_D)
        return body, ov
    if row in (8, 9):
        (hx, hy), ang, sc = (SWING_SIDE if row == 8 else STAB_SIDE)[f]
        if row == 8:
            targets = {"near": (hx, hy), "far": (hx, hy)}
        else:
            targets = {"near": (hx, hy)}
        body, _ = side_body(near, far, 0, 0, "targets", arm_targets=targets)
        if item and ((row == 8 and item in SWING) or (row == 9 and item in STAB)):
            stamp_item(ov, item, hx + 1, hy + 1, ang, sc)
            hand(ov, hx, hy)
        return body, ov
    raise ValueError(row)


GROUPS = {SKIN[:3]: "skin", NECK[:3]: "cloth", HOOD_D[:3]: "cloth", HOOD[:3]: "cloth", SLEEVE[:3]: "cloth", SLEEVE_FAR[:3]: "cloth",
          HOOD_M[:3]: "cloth", SLEEVE_D[:3]: "cloth", STRING[:3]: "cloth", JEAN_F[:3]: "jeans", JEAN_G[:3]: "jeans", SHOE[:3]: "shoe", SOLE[:3]: "shoe"}


def shade_image(im, groups=None, noise=True):
    """Light from the top-left: lit upper/left rims, shadowed lower/right rims, shadow where cloth meets the next part, light cloth variation."""
    groups = groups or GROUPS
    src = im.load()
    out = im.copy(); dst = out.load()
    w, h = im.size
    def g(x, y):
        if not (0 <= x < w and 0 <= y < h) or src[x, y][3] == 0: return None
        return groups.get(src[x, y][:3], "other")
    for y in range(h):
        for x in range(w):
            c = src[x, y]
            if c[3] == 0: continue
            me = g(x, y); k = 1.0
            up, dn, lf, rt = g(x, y - 1), g(x, y + 1), g(x - 1, y), g(x + 1, y)
            if up is None: k *= 1.12
            elif up != me and me in ("jeans", "cloth") and up in ("cloth", "skin"): k *= 0.82     # shadow under the part above
            if lf is None: k *= 1.06
            if rt is None: k *= 0.84
            if dn is None and me != "shoe": k *= 0.9
            if noise and me in ("cloth", "jeans"):
                hsh = (x * 7 + y * 13 + (x * y) % 5) % 9
                if hsh == 0: k *= 0.93
                elif hsh == 4: k *= 1.05
            dst[x, y] = shade_c(c, k)
    return out


def cell(row, d, f, item):
    body, ov = build(row, d if d != 3 else 2, f, item)
    if d == 3:
        body, ov = body.mirrored(), ov.mirrored()
    return body, ov


def icon(name, size=16):
    c = Canvas(size, 0, 0)
    t = ITEMS[name]
    us = [u for u, v in t]
    length = max(us) - min(us)
    mid = (max(us) + min(us)) / 2
    ang = -45 if name != "pistol" else 0
    a = math.radians(ang)
    gx = 8 - mid * math.cos(a) + 0.5
    gy = 8 - mid * math.sin(a) + (1 if name == "pistol" else 0.5)
    if name == "pistol":
        gx, gy = 5, 9
    stamp_item(c, name, gx, gy, ang)
    return c.image()


def main(out):
    os.makedirs(out, exist_ok=True)
    sheets = {None: Image.new("RGBA", (COLS * F, ROWS * F), (0, 0, 0, 0))}
    for it in ITEMS:
        sheets[it] = Image.new("RGBA", (COLS * F, ROWS * F), (0, 0, 0, 0))
    for row in range(ROWS):
        for d in range(4):
            for f in range(6):
                pos = ((d * 6 + f) * F, row * F)
                body, _ = cell(row, d, f, None)
                sheets[None].paste(shade_image(body.image()), pos)
                for it in ITEMS:
                    _, ov = cell(row, d, f, it)
                    sheets[it].paste(ov.image(), pos)
    sheets[None].save(os.path.join(out, "player_anim.png"))
    for it in ITEMS:
        sheets[it].save(os.path.join(out, f"weapon_{it}.png"))
        if it != "fists":
            icon(it).save(os.path.join(out, f"icon_{it}.png"))


if __name__ == "__main__":
    main(sys.argv[1])
