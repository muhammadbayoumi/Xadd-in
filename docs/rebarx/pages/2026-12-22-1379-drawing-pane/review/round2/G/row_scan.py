# Print pixel colours along a row (or column) of a picture, to find lines and their neighbours.
import sys
from PIL import Image
path, axis, fixed, a, b = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5])
im = Image.open(path).convert('RGB')
for v in range(a, b + 1):
    xy = (v, fixed) if axis == 'row' else (fixed, v)
    r, g, bb = im.getpixel(xy)
    print(v, '#%02X%02X%02X' % (r, g, bb))
