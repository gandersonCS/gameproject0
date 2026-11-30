"""Pre-renders the MECHAHORDE logo and the GHERAN credit as fixed artwork in Ethnocentric
(Typodermic's license allows the font in finished artwork, but not embedded in a game)."""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
FONT = sys.argv[1]; out = sys.argv[2]

def render(text, size, top, bottom, outline, tracking, name, glow=None):
    font = ImageFont.truetype(FONT, size)
    widths = [font.getbbox(c)[2] for c in text]
    W = int(sum(widths) + tracking * (len(text) - 1) + size)
    H = int(size * 1.6)
    mask = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(mask)
    x = size // 2
    for c, w in zip(text, widths):
        d.text((x, size * 0.25), c, font=font, fill=255)
        x += w + tracking
    bbox = mask.getbbox()
    pad = 24
    mask = mask.crop((bbox[0] - pad, bbox[1] - pad, bbox[2] + pad, bbox[3] + pad))
    W, H = mask.size
    m = np.asarray(mask, dtype=np.float32) / 255
    # Metallic vertical gradient with a bright band just above the middle
    y = np.linspace(0, 1, H)[:, None, None]
    top, bottom = np.array(top, np.float32), np.array(bottom, np.float32)
    grad = top + (bottom - top) * y
    band = np.exp(-((y - 0.47) / 0.05) ** 2) * 70
    color = np.clip(grad + band, 0, 255) * np.ones((H, W, 3))
    face = np.dstack([color, m * 255]).astype(np.uint8)
    face = Image.fromarray(face, "RGBA")
    # Dark outline and drop shadow
    edge = mask.filter(ImageFilter.MaxFilter(7))
    shadow = Image.new("RGBA", (W, H), outline + (0,)); shadow.putalpha(edge)
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    if glow:
        g = mask.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(14))
        gl = Image.new("RGBA", (W, H), glow + (0,)); gl.putalpha(g.point(lambda v: int(v * 0.6)))
        img.alpha_composite(gl)
    img.alpha_composite(shadow)
    img.alpha_composite(face)
    img.save(f"{out}/{name}.png")
    print(name, img.size)

render("MECHAHORDE", 120, (255, 236, 150), (170, 96, 20), (30, 8, 6), 10, "logo", glow=(200, 40, 30))
render("GHERAN", 96, (250, 248, 245), (140, 140, 150), (10, 10, 14), 18, "credit_gheran")
