"""Zombie sheet: takes the ORIGINAL enemy_sheet.png (6 frames of 32x32: 0-1 front, 2-3 right, 4-5 left) and adds
detail without changing the silhouette or the animation: eyes and mouth, blood stains and tears on the shirt,
dirt and a ripped knee on the trousers, then the same shading pass as the player (light from the top-left).
Usage: python make_zombie_sheet.py <enemy_sheet_original.png> <out.png>"""
import sys
from PIL import Image
sys.path.insert(0, __import__("os").path.dirname(__file__))
from make_player_sheet import shade_image

SKIN = (150, 166, 126)
SHIRT = [(122, 52, 48), (140, 64, 58), (84, 36, 34), (110, 46, 42)]
PANTS = [(70, 70, 74), (46, 46, 50)]
SHOE = (34, 34, 34)
GROUPS = {SKIN: "skin", SHOE: "shoe"}
for c in SHIRT: GROUPS[c] = "cloth"
for c in PANTS: GROUPS[c] = "jeans"

EYE, MOUTH = (44, 48, 30, 255), (92, 40, 36, 255)
BLOOD, BLOOD_D = (98, 22, 20, 255), (70, 14, 14, 255)
SKIN_TEAR = (128, 142, 106, 255)
DIRT = (96, 90, 78, 255)
GROUPS.update({EYE[:3]: "skin", MOUTH[:3]: "skin", BLOOD[:3]: "cloth", BLOOD_D[:3]: "cloth", SKIN_TEAR[:3]: "cloth", DIRT[:3]: "jeans"})


def bbox(px, w, h, x0, cols):
    pts = [(x, y) for y in range(h) for x in range(x0, x0 + 32) if px[x, y][3] and px[x, y][:3] in cols]
    if not pts: return None
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    return min(xs), min(ys), max(xs), max(ys)


def main(src, dst):
    im = Image.open(src).convert("RGBA")
    px = im.load()
    w, h = im.size
    def put(x, y, c, need=None):
        if 0 <= x < w and 0 <= y < h and px[x, y][3] and (need is None or px[x, y][:3] in need):
            px[x, y] = c
    for f in range(w // 32):
        x0 = f * 32
        facing = "front" if f < 2 else "right" if f < 4 else "left"
        head = bbox(px, w, h, x0, [SKIN])
        shirt = bbox(px, w, h, x0, SHIRT)
        pants = bbox(px, w, h, x0, PANTS)
        if head:
            hx0, hy0, hx1, hy1 = head
            ey = hy0 + 3
            if facing == "front":
                put(hx0 + 1, ey, EYE, [SKIN]); put(hx1 - 1, ey, EYE, [SKIN])
                put((hx0 + hx1) // 2, ey + 2, MOUTH, [SKIN])
            else:
                ex = hx1 - 1 if facing == "right" else hx0 + 1
                put(ex, ey, EYE, [SKIN])
                put(hx1 if facing == "right" else hx0, ey + 2, MOUTH, [SKIN])
        if shirt:
            sx0, sy0, sx1, sy1 = shirt
            cw, ch = sx1 - sx0, sy1 - sy0
            # blood: a streak down from the collar and a splash low on the side, mirrored for the left frames
            m = (lambda u: sx1 - u) if facing == "left" else (lambda u: sx0 + u)
            for (u, v, c) in ((cw * 0.55, 2, BLOOD), (cw * 0.55, 3, BLOOD_D), (cw * 0.45, 4, BLOOD), (cw * 0.3, ch - 2, BLOOD),
                              (cw * 0.3 + 1, ch - 2, BLOOD_D), (cw * 0.3, ch - 1, BLOOD)):
                put(int(round(m(u))), sy0 + v, c, SHIRT)
            # tears showing the skin, ragged hem
            put(int(round(m(cw * 0.75))), sy0 + ch // 2, SKIN_TEAR, SHIRT)
            put(int(round(m(cw * 0.2))), sy0 + ch // 2 + 1, SKIN_TEAR, SHIRT)
            for x in range(sx0, sx1 + 1):
                if (x * 3 + f) % 4 == 0 and px[x, sy1][:3] in SHIRT and px[x, sy1 + 1][3] and px[x, sy1 + 1][:3] in PANTS:
                    px[x, sy1] = px[x, sy1 + 1]
        if pants:
            qx0, qy0, qx1, qy1 = pants
            ky = qy0 + (qy1 - qy0) // 2
            put(qx0 + 1, ky, DIRT, PANTS); put(qx0 + 1, ky + 1, SKIN_TEAR, PANTS)
            put(qx1 - 1, ky + 2, DIRT, PANTS); put(qx1 - 2, qy1 - 1, DIRT, PANTS)
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    for f in range(w // 32):
        out.paste(shade_image(im.crop((f * 32, 0, f * 32 + 32, 32)), GROUPS), (f * 32, 0))
    out.save(dst)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
