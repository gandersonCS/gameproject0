"""Original pixel art for the lab, in the Scifi Lab pack's palette (by ansimuz):
lab_floor.png   - a 64x32 metal floor tile (the room's floor, under the pack's back wall)
lab_console.png - the mission select console: a pedestal with a tilted holo screen"""
import sys
from PIL import Image, ImageDraw
out = sys.argv[1]
DARK, D2, MID, M2, HI, GLOW, ACC = (4, 19, 26), (10, 37, 37), (12, 47, 57), (19, 70, 74), (52, 149, 155), (185, 249, 251), (26, 95, 100)

# Floor tile
f = Image.new("RGBA", (64, 32), DARK + (255,))
d = ImageDraw.Draw(f)
d.rectangle([0, 0, 63, 2], fill=M2)          # the lit front edge of the floor
d.line([(0, 0), (63, 0)], fill=HI)
d.rectangle([0, 3, 63, 9], fill=MID)
for x in range(0, 64, 8):                     # grating
    d.line([(x, 3), (x, 9)], fill=D2)
d.line([(0, 10), (63, 10)], fill=D2)
for x in (0, 32):                             # panel seams on the lower floor
    d.rectangle([x, 11, x + 31, 31], fill=D2 if x else DARK)
    d.line([(x, 11), (x, 31)], fill=MID)
    d.point((x + 3, 14), fill=ACC); d.point((x + 28, 14), fill=ACC)
f.save(f"{out}/lab_floor.png")

# Console (56 x 96): feet on the bottom row
c = Image.new("RGBA", (56, 96), (0, 0, 0, 0))
d = ImageDraw.Draw(c)
d.polygon([(8, 95), (48, 95), (42, 86), (14, 86)], fill=MID)       # base
d.line([(8, 95), (48, 95)], fill=D2)
d.rectangle([22, 44, 34, 86], fill=D2)                              # column
d.line([(22, 44), (22, 86)], fill=M2); d.line([(34, 44), (34, 86)], fill=DARK)
for y in (56, 66, 76):
    d.rectangle([25, y, 31, y + 2], fill=ACC); d.point((28, y + 1), fill=HI)
d.polygon([(2, 40), (54, 40), (48, 48), (8, 48)], fill=MID)        # desk
d.line([(2, 40), (54, 40)], fill=HI)
for x in range(12, 46, 5):
    d.point((x, 44), fill=GLOW if x % 2 else ACC)
# the holo screen, floating over the desk, tilted toward the room
d.polygon([(6, 8), (50, 2), (50, 32), (6, 34)], fill=(20, 90, 100, 150))
d.line([(6, 8), (50, 2)], fill=GLOW); d.line([(6, 34), (50, 32)], fill=HI)
d.line([(6, 8), (6, 34)], fill=HI); d.line([(50, 2), (50, 32)], fill=HI)
# a globe and a few blips on the screen
d.ellipse([16, 10, 32, 26], outline=GLOW)
d.line([(16, 18), (32, 18)], fill=HI); d.line([(24, 10), (24, 26)], fill=HI)
for (x, y) in [(37, 10), (42, 15), (39, 22), (44, 26)]:
    d.rectangle([x, y, x + 2, y + 1], fill=(255, 120, 90, 255))
for i in range(3):                                                  # light from the screen
    d.line([(8 + i * 2, 38 - i), (48 - i * 2, 38 - i)], fill=(185, 249, 251, 40 - i * 10))
c.save(f"{out}/lab_console.png")
print("ok")
