"""Makes the main menu's planet textures from the menu planet art (Textures/Menu/):
menu_planet.png        - the planet's surface, lit all over (from noShadow.png), 2048 px, to spin
menu_planet_shadow.png - the night side, as black with alpha (Beta 6.png's lighting divided by
                         noShadow.png's), drawn over the spinning surface without spinning
Usage: make_menu_planet.py <Textures/Menu dir> <out dir>"""
import sys
import numpy as np
from PIL import Image, ImageFilter
Image.MAX_IMAGE_PIXELS = None
src, out = sys.argv[1], sys.argv[2]
SIZE = 2048
lit = Image.open(f"{src}/noShadow.png").convert("RGBA")
shaded = Image.open(f"{src}/Beta 6.png").convert("RGBA")
# Square crop around the planet (both images line up), with a little room for the glow
l, t, r, b = lit.getbbox()
cx, cy, half = (l + r) / 2, (t + b) / 2, max(r - l, b - t) / 2 * 1.02
box = (int(cx - half), int(cy - half), int(cx + half), int(cy + half))
lit = lit.crop(box).resize((SIZE, SIZE), Image.LANCZOS)
shaded = shaded.crop(box).resize((SIZE, SIZE), Image.LANCZOS)
lit.save(f"{out}/menu_planet.png")
a = np.asarray(lit, np.float32)
s = np.asarray(shaded, np.float32)
lum_a = a[..., :3].mean(-1) + 4
lum_s = s[..., :3].mean(-1)
dark = np.clip(1 - lum_s / lum_a, 0, 1)
dark = np.clip(dark * 1.2, 0, 1) ** 0.85 * a[..., 3] / 255                     # only on the planet
m = Image.fromarray((dark * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(SIZE / 120))
shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
shadow.putalpha(m)
shadow.save(f"{out}/menu_planet_shadow.png")
print("planet art, crop", box)
