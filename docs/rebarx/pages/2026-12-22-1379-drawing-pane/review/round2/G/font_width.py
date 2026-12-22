# Ink width of a string drawn by FreeType in candidate faces and pixel sizes, to compare with a measured line.
import sys
from PIL import Image, ImageDraw, ImageFont
text = sys.argv[1]
measured = int(sys.argv[2])
faces = {
    'Segoe UI': 'C:/Windows/Fonts/segoeui.ttf',
    'Segoe UI Bold': 'C:/Windows/Fonts/segoeuib.ttf',
    'Microsoft Sans Serif': 'C:/Windows/Fonts/micross.ttf',
    'Tahoma': 'C:/Windows/Fonts/tahoma.ttf',
}
for name, path in faces.items():
    for px in (16, 16.5, 18, 19.5, 21, 22.5):
        f = ImageFont.truetype(path, size=int(round(px)) if px == int(px) else px)
        l, t, r, b = f.getbbox(text)
        print(f"{name:22s} {px:5} px: ink width {r - l:4d} (measured {measured}, diff {r - l - measured:+d})")
