"""Builds the suit-up sequence's art from Clio (WeRideForCoffee, OpenGameArt): Clio as a dark
silhouette (only her blonde hair keeps its color), standing and raising her hand, plus Sara's
armor pieces drawn to fit her, in Sara's suit colors. Everything is on a 40x58 canvas with her
feet 2 px above the bottom, drawn scaled up in the game.
Usage: make_suitup_art.py <Clio sprites dir> <out dir>"""
import sys
import numpy as np
from PIL import Image
src, out = sys.argv[1], sys.argv[2]
W, H = 40, 58
HAIR = {(220, 203, 135), (169, 156, 104)}
OUTLINE = {(76, 0, 0), (0, 0, 0)}
BODY, EDGE = (12, 12, 18, 255), (34, 16, 22, 255)
# Sara's suit
DARK, MID, LIGHT, HI, GLOW = (1, 56, 56), (52, 87, 106), (76, 139, 155), (107, 195, 201), (141, 255, 252)
ORANGE, ORANGE_D, ORANGE_DD = (253, 157, 33), (243, 80, 9), (187, 37, 0)

def place(name, dx):
    """A frame on the canvas, feet on the bottom row, shifted so her feet line up"""
    im = Image.open(f"{src}/{name}").convert("RGBA")
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    l, t, r, b = im.getbbox()
    canvas.paste(im, (dx, H - 2 - b))
    return canvas

def silhouette(img):
    a = np.asarray(img).copy()
    rgb = [tuple(p) for p in a[..., :3].reshape(-1, 3)]
    alpha = a[..., 3].reshape(-1)
    outp = a.reshape(-1, 4)
    for i, (c, al) in enumerate(zip(rgb, alpha)):
        if al == 0:
            continue
        is_hair = c in HAIR and i // W < 20          # (her belt is the same tan, lower down)
        outp[i] = (*c, 255) if is_hair else EDGE if c in OUTLINE else BODY
    return Image.fromarray(outp.reshape(a.shape))

# Poses: standing, then raising her hand to look at it (the gauntlet)
OFFSET_IDLE, OFFSET_HAND = 9, 12
silhouette(place("Clio/idle0.png", OFFSET_IDLE)).save(f"{out}/clio_idle.png")
for i in range(3):
    silhouette(place(f"lookAtHand{i}.png", OFFSET_HAND)).save(f"{out}/clio_hand{i}.png")

# Armor, fitted to the last hand pose (frame coordinates + the offset; feet on the bottom)
pose = np.asarray(place("lookAtHand2.png", OFFSET_HAND))[..., 3] > 0
X, Y = OFFSET_HAND, H - 2 - 54          # where the 26x54 frame's (0, 0) is on the canvas

def region(x0, x1, y0, y1):
    m = np.zeros((H, W), bool)
    m[Y + y0:Y + y1 + 1, X + x0:X + x1 + 1] = True
    return m & pose

def shade(mask, seams=5, glow=()):
    """Plates: lit on the left, dark edges, darker seams every few rows, and glowing studs"""
    img = np.zeros((H, W, 4), np.uint8)
    ys, xs = np.nonzero(mask)
    for y, x in zip(ys, xs):
        edge = not (mask[y - 1, x] and mask[y + 1, x] and mask[y, x - 1] and mask[y, x + 1])
        row = xs[ys == y]
        f = (x - row.min()) / max(1, row.max() - row.min())
        c = DARK if edge else HI if f < 0.2 else LIGHT if f < 0.5 else MID
        if not edge and (y - ys.min()) % seams == seams - 1:
            c = DARK if c == MID else MID
        img[y, x] = (*c, 255)
    for (gx, gy) in glow:
        img[Y + gy, X + gx] = (*GLOW, 255)
    return Image.fromarray(img)

forearms = region(17, 25, 19, 25) | region(3, 7, 26, 33)
legs = region(0, 25, 34, 53)
chest = region(0, 25, 16, 33) & ~forearms
head = region(4, 16, 3, 15)          # her skull, not the ponytail behind it
shade(forearms, 3, glow=[(23, 21), (5, 31)]).save(f"{out}/armor_gauntlets.png")
shade(legs, 6).save(f"{out}/armor_legs.png")
shade(chest, 5, glow=[(11, 20), (12, 20)]).save(f"{out}/armor_chest.png")

# The helmet: an orange dome a pixel bigger than her head, with a dark visor and a glowing slit
from scipy.ndimage import binary_dilation
dome = binary_dilation(head, iterations=1)
helmet = np.zeros((H, W, 4), np.uint8)
ys, xs = np.nonzero(dome)
top, bottom = ys.min(), ys.max()
for y, x in zip(ys, xs):
    edge = not (dome[y - 1, x] and dome[y + 1, x] and dome[y, x - 1] and dome[y, x + 1])
    row = xs[ys == y]
    f = (x - row.min()) / max(1, row.max() - row.min())
    c = ORANGE_DD if edge else ORANGE if f < 0.55 else ORANGE_D
    if top + 5 <= y <= top + 8 and f > 0.35:
        c = DARK                                  # the visor
        if y == top + 6 and not edge:
            c = GLOW
    if y >= bottom - 1:
        c = MID if not edge else DARK             # the collar
    helmet[y, x] = (*c, 255)
Image.fromarray(helmet).save(f"{out}/armor_helmet.png")

# The rifle, held down along her leg in the lowered hand, barrel pointing at the floor
gun = Image.new("RGBA", (W, H), (0, 0, 0, 0))
px = gun.load()
hx, hy = X + 4, Y + 31                             # her lowered hand
for y in range(hy - 3, hy + 13):
    px[hx - 1, y] = (*DARK, 255)
    px[hx, y] = (*LIGHT, 255) if y % 4 else (*HI, 255)
    px[hx + 1, y] = (*MID, 255)
for y in range(hy + 13, hy + 17):
    px[hx, y] = (*DARK, 255)                       # the barrel
px[hx, hy + 16] = (*GLOW, 255)
px[hx - 2, hy + 3] = (*DARK, 255); px[hx - 2, hy + 4] = (*MID, 255)   # the magazine
gun.save(f"{out}/armor_gun.png")
print("ok")
