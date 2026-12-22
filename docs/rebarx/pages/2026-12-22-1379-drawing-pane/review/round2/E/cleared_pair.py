# E-O1: the cleared pair, keep and blank, compared pixel by pixel at each size.
from PIL import Image, ImageChops
for sz in ('1100x640', '600x400'):
    a = Image.open(f'../../../final4/RebarX-clay-light-o1a-cleared-keep-{sz}.png').convert('RGB')
    b = Image.open(f'../../../final4/RebarX-clay-light-o1a-cleared-blank-{sz}.png').convert('RGB')
    print(sz, a.size == b.size, 'difference bbox:', ImageChops.difference(a, b).getbbox())
