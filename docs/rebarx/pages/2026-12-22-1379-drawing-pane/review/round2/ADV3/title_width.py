# E-S7 / G-O1: the elevation title's width at the scene's label size (11 DIP, Segoe UI regular, SceneRenderer), against
# the elevation canvas's width in O1 A (405 px at 1100x640, 345 px at 600x400) and today (453, 393), at 144 DPI.
# FreeType advance widths; GDI+ DrawString's own widths differ by a few px, so the margin is read with that in mind.
from PIL import ImageFont
px = 11 * 144 / 96
font = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', size=round(px * 64) / 64)
for text in ['P4-NORTH-ABUTMENT-TEMPORARY \u00b7 rings H20 @ 2.00 m',
             'P1 \u00b7 rings H20 @ 2.00 m',
             'drawn 4\u00d7 as tall as wide \u00b7 vertical 0.27',
             'P4-NORTH-ABUTMENT-TEMPORARY']:
    w = font.getlength(text)
    print(f'{w:7.1f} px  {text}')
print('canvases: O1 A 405 (1100x640), 345 (600x400); today 453, 393 (log elevationPx widths)')
