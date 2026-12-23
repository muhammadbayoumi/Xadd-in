"""model.json and crops/ from render.sh's PDFs and logs: each option's cage height on paper, and the crops the page shows, cut from
the sheets. It refuses two labels of the elevation that overlap. usage: PYTHONPATH=. python -P measure.py"""
import json, pathlib, pymupdf
from look import sheet, axis, MM
H = pathlib.Path(__file__).parent; (H/'crops').mkdir(exist_ok=True)
CROPS = {'foot': ((-66, 503, 79, 578), 170), 'whole': ((-66, 32, 79, 578), 100)}      # x from the pile's axis, y on the sheet, mm
model = {'crops': {}, 'options': {}}
for o in ('T', 'A', 'B', 'C', 'D', 'E', 'F', 'AL', 'BL'):
    cage, height, gap = map(float, (H/f'log-{o}').read_text().split())
    model['options'][o] = {'cage': cage, 'height': height, 'gap': gap}
    if len(o) == 2: continue
    d, p = sheet(o); x = axis(p)
    rows = [(pymupdf.Rect(l['bbox']), ''.join(s['text'] for s in l['spans'])) for b in p.get_text('dict')['blocks'] for l in b.get('lines', [])
            if x-52 < l['bbox'][0]/MM and l['bbox'][2]/MM < x+75 and l['bbox'][1]/MM > 60 and l['dir'] == (1.0, 0.0)]
    thin = lambda r: pymupdf.Rect(r.x0, r.y0+r.height*.2, r.x1, r.y1-r.height*.2)
    for i, (a, ta) in enumerate(rows):
        for b, tb in rows[i+1:]: assert not thin(a).intersects(thin(b)), (o, ta, tb)
    print(o, round(height, 1), len(rows), 'labels, none overlaps')
    for name, (box, dpi) in CROPS.items():
        p.get_pixmap(dpi=dpi, colorspace=pymupdf.csGRAY, clip=pymupdf.Rect((x+box[0])*MM, box[1]*MM, (x+box[2])*MM, box[3]*MM)).save(H/f'crops/{o}-{name}.png')
        model['crops'][name] = [box[2]-box[0], box[3]-box[1]]
(H/'model.json').write_text(json.dumps(model, indent=1), encoding='utf-8')
