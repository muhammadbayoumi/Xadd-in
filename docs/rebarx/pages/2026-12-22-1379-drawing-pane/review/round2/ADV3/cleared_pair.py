# E-O1: the cleared-keep and cleared-blank captures, pixel for pixel, at both sizes.
import sys
from PIL import Image, ImageChops
for size in ('1100x640', '600x400'):
    a = Image.open(sys.argv[1] + '/RebarX-clay-light-o1a-cleared-keep-' + size + '.png').convert('RGB')
    b = Image.open(sys.argv[1] + '/RebarX-clay-light-o1a-cleared-blank-' + size + '.png').convert('RGB')
    print(size, a.size == b.size, ImageChops.difference(a, b).getbbox())
