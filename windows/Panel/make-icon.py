"""Builds panel.ico (16–256 px) from the app's logo: the white mark on a dark rounded square, so it stays
visible on light and dark taskbars. Needs Pillow: python3 make-icon.py <icon-logo.png> <panel.ico>"""
import sys
from PIL import Image, ImageDraw

src = Image.open(sys.argv[1]).convert("RGBA")
corner = src.getpixel((2, 2))
frames = []
for size in (16, 20, 24, 32, 40, 48, 64, 128, 256):
    scale = 4  # draw large, then shrink for smooth edges
    big = size * scale
    tile = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    ImageDraw.Draw(tile).rounded_rectangle((0, 0, big - 1, big - 1), radius=int(big * 0.22), fill=(31, 41, 55, 255))
    pad = int(big * (0.16 if size >= 32 else 0.12))
    mark = src.resize((big - 2 * pad, big - 2 * pad), Image.LANCZOS)
    if corner[3] > 0:  # opaque logo background: keep only the light mark
        px = mark.load()
        for y in range(mark.height):
            for x in range(mark.width):
                r, g, b, a = px[x, y]
                lum = (r * 299 + g * 587 + b * 114) // 1000
                px[x, y] = (255, 255, 255, min(a, lum))
    tile.alpha_composite(mark, (pad, pad))
    frames.append(tile.resize((size, size), Image.LANCZOS))
# Uncompressed (BMP) frames: every Windows API and .NET Framework reads them.
frames[-1].save(sys.argv[2], format="ICO", sizes=[f.size for f in frames], append_images=frames[:-1], bitmap_format="bmp")
print("ok", sys.argv[2])
