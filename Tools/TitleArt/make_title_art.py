"""Generates MechaHorde's original title-screen art (pixel art, upscaled with nearest neighbour).

ship_bay.png - the inside of Sara's ship looking out the open rear ramp: solid black silhouette,
               transparent where the opening shows space (the game draws the stars, planet and
               battle behind it).
lab.png      - the ship's lab: the main menu's backdrop. The big window is transparent so the
               red sky and drifting planet show through.
glow.png     - a soft white radial glow for explosions, engine flares and lights.
"""
import math, random, sys
from PIL import Image, ImageDraw

out = sys.argv[1]
random.seed(7)

def up(img, k):
    return img.resize((img.width * k, img.height * k), Image.NEAREST)

# ---------------------------------------------------------------- ship bay (240x135, x8)
W, H = 240, 135
bay = Image.new("RGBA", (W, H), (0, 0, 0, 255))
d = ImageDraw.Draw(bay)
CLEAR = (0, 0, 0, 0)
# The rear opening, in slight perspective (wider at the right, where it's nearer)
opening = [(62, 20), (232, 9), (240, 9), (240, 112), (226, 110), (64, 101)]
d.polygon(opening, fill=CLEAR)
# The lowered ramp: a lip that juts out into the opening, sloping away
d.polygon([(64, 101), (226, 110), (240, 112), (240, 135), (40, 135)], fill=(0, 0, 0, 255))
d.polygon([(110, 104), (226, 110), (214, 113), (118, 107)], fill=(0, 0, 0, 255))
# Hydraulic rams holding the ramp, one each side
for (x0, y0, x1, y1, w) in [(58, 30, 92, 104, 3), (240, 22, 205, 110, 4)]:
    d.line([(x0, y0), (x1, y1)], fill=(0, 0, 0, 255), width=w)
    d.line([(x0, y0), ((x0 + x1) / 2, (y0 + y1) / 2)], fill=(0, 0, 0, 255), width=w + 2)
# Cargo straps and cables hanging from the ceiling across the top of the opening
for (xa, xb, sag, w) in [(60, 150, 16, 1), (120, 240, 12, 1), (95, 185, 22, 2), (170, 240, 9, 1)]:
    pts = []
    for i in range(41):
        t = i / 40
        x = xa + (xb - xa) * t
        y = 12 + (20 - 12) * t + sag * 4 * t * (1 - t)
        pts.append((x, y))
    d.line(pts, fill=(0, 0, 0, 255), width=w)
# A loose strap end dangling down
d.line([(150, 30), (151, 46), (149, 52)], fill=(0, 0, 0, 255), width=1)
# Ceiling: a heavy frame across the top with greebles poking into the opening
d.polygon([(0, 0), (240, 0), (240, 9), (232, 9), (62, 20), (0, 24)], fill=(0, 0, 0, 255))
for x in range(70, 232, 18):
    y = 20 - (x - 62) * 11 / 170
    d.rectangle([x, y - 1, x + 6, y + 2], fill=(0, 0, 0, 255))
# A frame rib down the right edge of the opening (nearer, so bigger)
d.polygon([(234, 0), (240, 0), (240, 135), (229, 135), (232, 60)], fill=(0, 0, 0, 255))
up(bay, 8).save(f"{out}/ship_bay.png")

# ---------------------------------------------------------------- lab (320x180, x6)
W, H = 320, 180
lab = Image.new("RGBA", (W, H), (0, 0, 0, 255))
d = ImageDraw.Draw(lab)
wall, wall2, seam = (24, 27, 38, 255), (31, 35, 48, 255), (14, 16, 23, 255)
steel, steelhi = (46, 52, 68, 255), (70, 78, 98, 255)
cyan, cyandim = (90, 205, 255, 255), (30, 80, 110, 255)
red = (200, 40, 50, 255)
# Wall panels
d.rectangle([0, 0, W, H], fill=wall)
for x in range(0, W, 32):
    d.rectangle([x, 0, x + 31, H], fill=wall if (x // 32) % 2 == 0 else wall2)
    d.line([(x, 0), (x, H)], fill=seam)
# Ceiling
d.rectangle([0, 0, W, 9], fill=(12, 13, 19, 255))
for x in range(20, W, 64):
    d.rectangle([x, 9, x + 24, 10], fill=(150, 170, 190, 255))  # light strips
# The panoramic window (transparent), with a heavy frame and mullions
WX0, WY0, WX1, WY1 = 14, 16, 300, 98
d.rectangle([WX0 - 4, WY0 - 4, WX1 + 4, WY1 + 4], fill=steel)
d.rectangle([WX0 - 4, WY0 - 4, WX1 + 4, WY0 - 3], fill=steelhi)
d.rectangle([WX0, WY0, WX1, WY1], fill=CLEAR)
for x in range(WX0 + 57, WX1, 57):
    d.rectangle([x - 1, WY0, x + 1, WY1], fill=steel)
    d.line([(x - 1, WY0), (x - 1, WY1)], fill=steelhi)
# Faint reflections on the glass
for (x, y0, y1) in [(40, 20, 60), (44, 24, 50), (160, 22, 70), (240, 30, 90), (243, 30, 60)]:
    for y in range(y0, y1):
        xx = x + (y - y0) // 2
        if WX0 < xx < WX1:
            lab.putpixel((xx, y), (200, 230, 255, 26))
# Sill with a strip of cyan lights
d.rectangle([0, WY1 + 4, W, WY1 + 14], fill=steel)
d.line([(0, WY1 + 4), (W, WY1 + 4)], fill=steelhi)
for x in range(4, W, 10):
    d.rectangle([x, WY1 + 9, x + 4, WY1 + 10], fill=cyandim)
# Floor: metal deck with grating
FY = 150
d.rectangle([0, FY, W, H], fill=(20, 22, 30, 255))
d.line([(0, FY), (W, FY)], fill=steelhi)
for x in range(-200, W + 200, 16):
    d.line([(160 + (x - 160) * 0.55, FY + 1), (x, H)], fill=(28, 31, 42, 255))
for y in (158, 167, 178):
    d.line([(0, y), (W, y)], fill=(28, 31, 42, 255))
# Right: the dark doorway Sara walks out of
DX0, DX1, DY0 = 268, 306, 104
d.rectangle([DX0 - 5, DY0 - 6, DX1 + 5, FY], fill=steel)
d.line([(DX0 - 5, DY0 - 6), (DX1 + 5, DY0 - 6)], fill=steelhi)
d.rectangle([DX0, DY0, DX1, FY], fill=(0, 0, 0, 255))
d.rectangle([DX0 + 14, DY0 - 5, DX1 - 14, DY0 - 3], fill=red)  # warning light
# Left-centre: weapon rack with two rifles
d.rectangle([128, 108, 150, 146], fill=(18, 20, 28, 255))
d.rectangle([128, 108, 150, 109], fill=steelhi)
for y in (116, 128):
    d.rectangle([131, y, 147, y + 2], fill=(60, 66, 80, 255))
    d.rectangle([131, y + 3, 134, y + 6], fill=(60, 66, 80, 255))
    d.point((146, y + 1), fill=cyan)
# Centre: holo-table projecting a wireframe mech
d.polygon([(168, 140), (222, 140), (216, 150), (174, 150)], fill=steel)
d.rectangle([166, 136, 224, 140], fill=steelhi)
d.rectangle([168, 135, 222, 135], fill=cyan)
holo = Image.new("RGBA", (W, H), CLEAR)
hd = ImageDraw.Draw(holo)
hd.polygon([(170, 135), (220, 135), (208, 104), (182, 104)], fill=(90, 205, 255, 30))
hd.line([(188, 128), (192, 118)], fill=(90, 205, 255, 170))
hd.line([(202, 128), (198, 118)], fill=(90, 205, 255, 170))
hd.rectangle([189, 108, 201, 118], outline=(90, 205, 255, 170))
hd.rectangle([192, 104, 198, 108], outline=(90, 205, 255, 170))
hd.line([(189, 112), (183, 120)], fill=(90, 205, 255, 170))
hd.line([(201, 112), (208, 113)], fill=(90, 205, 255, 170))
for y in range(104, 135, 3):
    hd.line([(178, y), (212, y)], fill=(90, 205, 255, 18))
lab = Image.alpha_composite(lab, holo)
d = ImageDraw.Draw(lab)
# Wall screens and consoles
for (x, y) in [(232, 112), (240, 124)]:
    d.rectangle([x, y, x + 18, y + 10], fill=(10, 30, 40, 255))
    d.rectangle([x, y, x + 18, y + 10], outline=steel)
    for i in range(3):
        d.line([(x + 3, y + 3 + i * 2), (x + 3 + random.randint(4, 12), y + 3 + i * 2)], fill=cyandim)
d.rectangle([228, 136, 262, 150], fill=(26, 29, 40, 255))
d.line([(228, 136), (262, 136)], fill=steelhi)
for x in range(231, 260, 4):
    d.point((x, 139), fill=random.choice([cyan, red, (240, 200, 60, 255)]))
# Cables along the ceiling
for (xa, xb, sag) in [(70, 140, 5), (180, 260, 4)]:
    pts = [(xa + (xb - xa) * i / 30, 11 + sag * 4 * (i / 30) * (1 - i / 30)) for i in range(31)]
    d.line(pts, fill=(8, 9, 13, 255))
# Darkness creeping in from the doorway side, so she walks out of shadow
shade = Image.new("RGBA", (W, H), CLEAR)
sp = shade.load()
for x in range(W):
    a = 0 if x < 236 else min(150, int((x - 236) * 3.2))
    for y in range(H):
        if lab.getpixel((x, y))[3] > 0:
            sp[x, y] = (0, 0, 0, a)
lab = Image.alpha_composite(lab, shade)
up(lab, 6).save(f"{out}/lab.png")

# ---------------------------------------------------------------- glow (128x128)
g = Image.new("RGBA", (128, 128), CLEAR)
gp = g.load()
for y in range(128):
    for x in range(128):
        r = math.hypot(x - 63.5, y - 63.5) / 64
        a = max(0.0, 1 - r) ** 2.2
        gp[x, y] = (255, 255, 255, int(a * 255))
g.save(f"{out}/glow.png")
print("done")
