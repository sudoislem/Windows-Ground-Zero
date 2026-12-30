"""Generate the Ground Zero application icon (assets/groundzero.ico)."""
from PIL import Image, ImageDraw, ImageFilter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets" / "groundzero.ico"
SIZE = 512

img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# Pastel blue rounded tile with a deeper blue rim.
d.rounded_rectangle((16, 16, SIZE - 16, SIZE - 16), radius=112, fill=(125, 184, 255, 255))
d.rounded_rectangle((16, 16, SIZE - 16, SIZE - 16), radius=112, outline=(88, 150, 242, 255), width=10)

# Soft top-left highlight, clipped to the tile shape.
highlight = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
hd = ImageDraw.Draw(highlight)
hd.ellipse((40, 20, SIZE - 150, 310), fill=(255, 255, 255, 95))
highlight = highlight.filter(ImageFilter.GaussianBlur(52))
mask = Image.new("L", (SIZE, SIZE), 0)
ImageDraw.Draw(mask).rounded_rectangle((16, 16, SIZE - 16, SIZE - 16), radius=112, fill=255)
highlight.putalpha(Image.composite(highlight.getchannel("A"), Image.new("L", (SIZE, SIZE), 0), mask))
img = Image.alpha_composite(img, highlight)
d = ImageDraw.Draw(img)

white = (247, 251, 255, 255)
navy = (12, 30, 54, 255)

# Crosshair ring + ticks, matching the logo in the app title bar.
cx = cy = SIZE // 2
r = 158
d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=white, width=34)
for (x0, y0, x1, y1) in [
    (cx, cy - 232, cx, cy - 88),
    (cx, cy + 88, cx, cy + 232),
    (cx - 232, cy, cx - 88, cy),
    (cx + 88, cy, cx + 232, cy),
]:
    d.line((x0, y0, x1, y1), fill=white, width=34)
    rr = 17
    for px, py in ((x0, y0), (x1, y1)):
        d.ellipse((px - rr, py - rr, px + rr, py + rr), fill=white)

# Core dot.
d.ellipse((cx - 58, cy - 58, cx + 58, cy + 58), fill=navy)

img.save(OUT, format="ICO", sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (16, 16)])
# Also keep a PNG mark for README / storefront use.
img.resize((256, 256), Image.LANCZOS).save(ROOT / "assets" / "groundzero.png")
print(f"Wrote {OUT}")
