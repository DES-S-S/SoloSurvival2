# Compose each house type like in the game: roof on top, facade below, door + window on the facade.
import sys
from PIL import Image
d = sys.argv[1]
types = [("log", "shingle", 0, 0), ("brick", "tile", 2, 1), ("plaster", "slate", 1, 1)]
doors = Image.open(f"{d}/doors.png"); wins = Image.open(f"{d}/windows.png")
out = Image.new("RGBA", (3 * 160, 160), (74, 96, 60, 255))
for i, (f, r, door_row, win_row) in enumerate(types):
    x0 = i * 160 + 8
    out.alpha_composite(Image.open(f"{d}/roof_{r}.png"), (x0, 10))
    out.alpha_composite(Image.open(f"{d}/facade_{f}.png"), (x0, 100))
    dc = doors.crop((22 if i == 1 else 0, door_row * 38, (22 if i == 1 else 0) + 22, door_row * 38 + 38))
    out.alpha_composite(dc, (x0 + 72 - 25 - 11, 100 + 45 - 38))
    wc = wins.crop((i * 22, win_row * 20, i * 22 + 22, win_row * 20 + 20))
    out.alpha_composite(wc, (x0 + 72 + 29 - 11, 100 + 45 - 18 - 20))
out = out.resize((out.size[0] * 3, out.size[1] * 3), Image.NEAREST)
out.save(sys.argv[2])
atl = Image.new("RGBA", (44 + 8 + 88, 114), (74, 96, 60, 255))
atl.alpha_composite(doors, (0, 0)); atl.alpha_composite(wins, (52, 0))
atl.resize((atl.size[0] * 5, atl.size[1] * 5), Image.NEAREST).save(sys.argv[3])
