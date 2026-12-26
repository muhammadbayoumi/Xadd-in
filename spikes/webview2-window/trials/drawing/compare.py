import sys, warnings; warnings.filterwarnings('ignore')
import pymupdf, numpy as np
from PIL import Image, ImageFilter, ImageChops
pdf, png, out = sys.argv[1:4]
web = Image.open(png).convert('L'); page = pymupdf.open(pdf)[0]
z = web.width / page.rect.width
pix = page.get_pixmap(matrix=pymupdf.Matrix(z, web.height / page.rect.height), alpha=False)
ref = Image.frombytes('RGB', (pix.width, pix.height), pix.samples).convert('L').crop((0, 0, web.width, web.height))
a, b = np.array(ref) < 140, np.array(web) < 140
near = lambda im, k: np.array(Image.fromarray((im * 255).astype('uint8')).filter(ImageFilter.MaxFilter(2 * k + 1))) > 0
for k in (1, 2):
    print('within %d px: PDF ink with no web ink %.3f%%, web ink with no PDF ink %.3f%%' % (k, 100 * (a & ~near(b, k)).sum() / a.sum(), 100 * (b & ~near(a, k)).sum() / b.sum()))
r = np.full(a.shape + (3,), 255, 'uint8'); r[b & a] = (120, 120, 120); r[a & ~near(b, 1)] = (220, 0, 0); r[b & ~near(a, 1)] = (0, 90, 255)
Image.fromarray(r).save(out); ys, xs = np.where((a & ~near(b, 2)) | (b & ~near(a, 2)))
print('size', web.size, 'far pixels', len(xs), 'at' if len(xs) else '', (xs.min(), ys.min(), xs.max(), ys.max()) if len(xs) else '')
