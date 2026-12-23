"""model.json and crops/ from render.sh's prints. usage: python -P measure.py"""
import json, pathlib, pymupdf
H = pathlib.Path(__file__).parent; (H/'crops').mkdir(exist_ok=True); MM = 72/25.4
m = {'crops': {}, 'words': {}, 'bbs': {}, 'detail': {}}
def lines(p): return [(''.join(s['text'] for s in l['spans']), [v/MM for v in l['bbox']], l['dir']) for b in p.get_text('dict')['blocks'] for l in b.get('lines', [])]
def save(o, name, box, dpi=170):
    pymupdf.open(H/f'out/{o}/P1 - Sheet 2.pdf')[0].get_pixmap(dpi=dpi, colorspace=pymupdf.csGRAY, clip=pymupdf.Rect(*[v*MM for v in box])).save(H/f'crops/{o}-{name}.png'); m['crops'][f'{o}-{name}'] = [box[2]-box[0], box[3]-box[1]]
for d in sorted((H/'out').iterdir()):
    o, f = d.name, json.loads((d/'facts.json').read_text(encoding='utf-8'))
    assert not any(s['refused'] for t in f['types'] for s in t['sheets']) and not f['types'][0]['details_left_out'], o
    m['bbs'][o] = [dict(zip(f['bbs']['headers'], r)) for r in f['bbs']['rows']]
    t = lines(pymupdf.open(d/'P1 - Sheet 2.pdf')[0])
    r = [(w, pymupdf.Rect(q)) for w, q, dr in t if dr == (1.0, 0.0) and 100 < q[0] < 600 and q[1] > 60]
    thin = lambda b: pymupdf.Rect(b.x0, b.y0+b.height*.2, b.x1, b.y1-b.height*.2)
    for i, (w, a) in enumerate(r):
        for w2, b in r[i+1:]: assert not thin(a).intersects(thin(b)), (o, w, w2)
    m['words'][o] = [w for w, q, dr in t if ' H20' in w and '@' in w or 'EQUALLY' in w or 'SPACES' in w]
    calls = [(w, q) for w, q, dr in t if w in m['words'][o] and q[0] < 330]
    for i, (w, q) in enumerate(calls):
        y = (q[1]+q[3])/2; save(o, f'call{i}', (q[0]-72, y-11, q[0]+72, y+11))
    y0 = min(q[1] for w, q, dr in t if w.startswith('RING ') and '1:' in w); y1 = max(q[3] for w, q, dr in t if w[:1].isdigit() and 'L = 38' in w and dr == (1.0, 0.0) and q[0] > 400)
    m['detail'][o] = y1 - y0
for o in ('T-04', 'A-04', 'B-04'): save(o, 'detail', (455, 312, 582, 546), 150)
for o in ('T-06', 'A-06', 'F-06'): save(o, 'detail', (427, 335, 554, 456), 150)
save('A-04', 'one', (455, 368, 582, 490), 150)
(H/'model.json').write_text(json.dumps(m, indent=1), encoding='utf-8'); print(m['words']); print(m['detail'])
