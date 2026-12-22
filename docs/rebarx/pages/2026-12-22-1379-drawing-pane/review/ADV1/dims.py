import sys, glob, os
from PIL import Image
for p in sorted(glob.glob(os.path.join(sys.argv[1], '*.png'))):
    im = Image.open(p)
    print(os.path.basename(p), im.size, im.mode)
