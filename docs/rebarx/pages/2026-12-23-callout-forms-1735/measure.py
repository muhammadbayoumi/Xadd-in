"""Reads the renders of render.sh into model.json and crops/: each option's callouts with the paper distance from each dot to
the nearest ring and spiral turn (the log the patched scene writes), and the crops the page shows, from the products' own PDFs.
It refuses a label of the elevation that overlaps another. usage: python -P measure.py"""
import json, pathlib, pymupdf
H = pathlib.Path(__file__).parent; (H/'crops').mkdir(exist_ok=True)
MM = 72/25.4
# name: which sheet, the box in mm of the sheet, dpi
CROPS = {'one': ('case01', (160, 300, 226, 420), 200), 'busy': ('C', (178, 303, 246, 378), 200),
         'one-near': ('case01', (168, 303, 222, 333), 400), 'busy-near': ('C', (186, 312, 246, 342), 400),
         'section': ('case01', (349, 262, 438, 394), 170), 'whole': ('C', (124, 60, 245, 580), 110)}
def sheet(o, w):
    d = pymupdf.open(H/f'out/{o}/case01/P1 - Sheet 2.pdf' if w == 'case01' else H/f'out/{o}/cs/cs09/cs09-{w}.pdf')
    return d, next(p for p in d if 'ELEVATION' in p.get_text())
model = {'crops': {}, 'options': {}}
for o in 'TABCD':
    rows = [l.split('|') for l in (H/f'log-{o}-case01').read_text(encoding='utf-8').splitlines()]
    c = [l.split('|') for l in (H/f'log-{o}-cs09').read_text(encoding='utf-8').splitlines()]
    start = next(i for i, r in enumerate(c) if r[1].startswith('(05, 06)'))          # type C's first callout: types run A, B, C
    as_ = lambda rs: [dict(kind=k, text=t, at=float(a), ring=float(r), turn=float(s)) for k, t, a, r, s in rs]
    model['options'][o] = {'case01': as_(rows), 'C': as_(c[start:])}
    for w, x in (('case01', (185, 240)), ('C', (205, 250))):
        d, p = sheet(o, w)
        boxes = [(pymupdf.Rect(l['bbox']), ''.join(s['text'] for s in l['spans'])) for b in p.get_text('dict')['blocks'] for l in b.get('lines', [])
                 if x[0] < l['bbox'][0]/MM < x[1] and 70 < l['bbox'][1]/MM < 560 and l['dir'] == (1.0, 0.0)]
        shrink = lambda r: pymupdf.Rect(r.x0, r.y0+r.height*.2, r.x1, r.y1-r.height*.2)
        for i, (a, ta) in enumerate(boxes):
            for b, tb in boxes[i+1:]:
                assert not shrink(a).intersects(shrink(b)), (o, w, ta, tb)
        print(o, w, len(boxes), 'labels, none overlaps')
    for name, (w, box, dpi) in CROPS.items():
        d, p = sheet(o, w)
        q = p.get_pixmap(dpi=dpi, clip=pymupdf.Rect(*[v*MM for v in box]), colorspace=pymupdf.csGRAY)
        q.save(H/f'crops/{o}-{name}.png'); model['crops'][name] = [box[2]-box[0], box[3]-box[1]]
(H/'model.json').write_text(json.dumps(model, ensure_ascii=False, indent=1), encoding='utf-8')
