# E-M3: where the focused section and its caption end, at the bottom of the o1a-keyboard captures.
# The window sits at x 49, y 40 in each PNG; its height is 962 px (1100x640) and 602 px (600x400) (capture.json).
from PIL import Image
from contrast_lib import runs, ratio
for sz, x in (('1100x640', 1265), ('600x400', 570)):
    im = Image.open(f'../../../final4/RebarX-clay-light-o1a-keyboard-{sz}.png').convert('RGB')
    W, H = im.size
    print(sz, 'png', im.size, 'window bottom y =', 40 + (962 if sz == '1100x640' else 602))
    print('  down x=%d:' % x, runs(im, x, range(H - 140, H)))
print('focus frame (89,88,86) on paper (250,249,245): %.2f, on concrete (214,212,204): %.2f'
      % (ratio((89, 88, 86), (250, 249, 245)), ratio((89, 88, 86), (214, 212, 204))))
