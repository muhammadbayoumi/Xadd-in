import sys
from PIL import Image
# Find the window's outer edge in a single capture: the backdrop is uniform; scan the middle row and column.
for f in sys.argv[1:]:
    im = Image.open(f).convert('RGB')
    W, H = im.size
    bd = im.getpixel((2, 2))
    def diff(p): return sum(abs(a-b) for a, b in zip(p, bd))
    # horizontal scan along y = H//3
    y = H // 3
    xs = [x for x in range(W) if diff(im.getpixel((x, y))) > 30]
    x = W // 2
    ys = [yy for yy in range(H) if diff(im.getpixel((x, yy))) > 30]
    print(f.split('/')[-1], 'backdrop', bd, 'x', xs[0], xs[-1], 'w', xs[-1]-xs[0]+1, '| y', ys[0], ys[-1], 'h', ys[-1]-ys[0]+1)
