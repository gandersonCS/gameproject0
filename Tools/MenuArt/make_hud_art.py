"""
Makes the HUD and pickup art added for Sara's health:

  python make_hud_art.py <icons pack PNG folder> <output Assets/Textures folder>

- HUD/low_health_edges.png: white, transparent in the middle and opaque at the screen's edges;
  the HUD tints it red and stretches it over the screen when Sara is hurt or low on health.
- Pickups/repair_kit.png: the wrench icon (8.png) from CraftPix's free sci-fi icons pack, cut
  out of its starry background (its largest bright shape, filled in dark blue) and shrunk to 32px.

Needs Pillow, numpy and scipy.
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage

icons, out = sys.argv[1], sys.argv[2]

# The red edges
W, H = 320, 180
y, x = np.mgrid[0:H, 0:W]
edge = np.minimum(np.minimum(x, W - 1 - x) / (W * 0.5), np.minimum(y, H - 1 - y) / (H * 0.5))
alpha = np.clip(1 - edge / 0.35, 0, 1) ** 2.2
img = np.zeros((H, W, 4), np.uint8)
img[..., :3] = 255
img[..., 3] = (alpha * 255).astype(np.uint8)
Image.fromarray(img).save(f"{out}/HUD/low_health_edges.png")

# The wrench
a = np.asarray(Image.open(f"{icons}/8.png").convert("RGBA")).astype(float)
lum = a[..., :3].max(axis=2)
bright = lum > 150
labels, count = ndimage.label(ndimage.binary_dilation(bright, iterations=2))
sizes = ndimage.sum(bright, labels, range(1, count + 1))
wrench = labels == 1 + int(np.argmax(sizes))
filled = ndimage.binary_fill_holes(ndimage.binary_closing(wrench, iterations=3))
cut = np.zeros_like(a)
cut[filled & ~ndimage.binary_dilation(bright & wrench, iterations=1)] = [20, 60, 140, 200]
outline = wrench & (lum > 90)
cut[outline, :3] = a[outline, :3]
cut[outline, 3] = np.clip((lum[outline] - 60) * 2.2, 0, 255)
ys, xs = np.where(filled)
im = Image.fromarray(cut.astype(np.uint8)).crop((xs.min() - 2, ys.min() - 2, xs.max() + 3, ys.max() + 3))
side = max(im.size)
square = Image.new("RGBA", (side, side))
square.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
small = np.asarray(square.resize((32, 32), Image.BOX)).astype(float)
small[..., 3] = np.where(small[..., 3] > 40, np.minimum(255, small[..., 3] * 1.6), 0)
small[..., :3] = np.minimum(255, small[..., :3] * 1.15)
Image.fromarray(small.astype(np.uint8)).save(f"{out}/Pickups/repair_kit.png")
