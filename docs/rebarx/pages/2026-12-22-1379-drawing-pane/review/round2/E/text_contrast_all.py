# Text and control contrast in the pane, every pack captured (boxes are image pixels in the single captures).
import warnings; warnings.filterwarnings('ignore')
from text_contrast import measure, find_text_box, F
PACKS = ['clay-light', 'clay-dark', 'mint-light', 'mint-dark', 'contrast']
def show(label, path, box):
    bg, ink, r, _ = measure(path, box)
    print(f'{label:44s} box {box} ink {ink} on {bg}: {r:.2f}:1')
for pack in PACKS:
    p = F.format(pack, 'o1a-types-p1', '1100x640')
    show(f'{pack} D2 heading (types-p1 1100)', p, find_text_box(p, (1240, 192, 1385, 232)))
    show(f'{pack} D2 chevron (types-p1 1100)', p, (1378, 196, 1420, 226))
    for sz, box in (('1100x640', (1243, 258, 1440, 290)), ('600x400', (540, 258, 760, 290))):
        show(f'{pack} left-out words (o1a-left-out {sz})', F.format(pack, 'o1a-left-out', sz), box)
p = F.format('clay-light', 'o1a-section-fails', '1100x640')
show('clay-light caption (section-fails 1100)', p, (1250, 500, 1405, 615))
p = F.format('clay-light', 'o1a-section-fails', '600x400')
show('clay-light failure words (section-fails 600)', p, (600, 436, 862, 462))
show('clay-light failure link (section-fails 600)', p, (628, 476, 830, 504))
for st in ['o1a-refused', 'o1a-types-star-blank', 'o1a-piles-type-renamed-keep']:
    for sz, region in (('1100x640', (1240, 300, 1690, 990)), ('600x400', (540, 240, 940, 630))):
        p = F.format('clay-light', st, sz)
        show(f'clay-light words ({st} {sz})', p, find_text_box(p, region))
