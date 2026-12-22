import sys
from PIL import Image
im = Image.open(sys.argv[1]).convert('RGB'); px = im.load()
mode = sys.argv[2]; at = int(sys.argv[3]); a, b = int(sys.argv[4]), int(sys.argv[5])
prev = None
for i in range(a, b + 1):
    c = px[i, at] if mode == 'row' else px[at, i]
    if c != prev:
        print(i, '#%02X%02X%02X' % c)
    prev = c
