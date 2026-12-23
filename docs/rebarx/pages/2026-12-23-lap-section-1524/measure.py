"""model.json and crops/ from render.sh's PDFs and logs. The three-in-37 count is made from #1513's facts (runs/out-y2020 of the
#1522 page's folder): the cuts by PileSections' rule, and each type's laps. usage: PYTHONPATH=. python -P measure.py <facts.json>"""
import json, pathlib, sys, pymupdf
from look import sheet, lines, MM
H = pathlib.Path(__file__).parent; (H/'crops').mkdir(exist_ok=True)
model = {'crops': {}, 'cuts': {}, 'study': {}}
total, hit = 0, []
for c in json.loads(pathlib.Path(sys.argv[1]).read_text(encoding='utf-8'))['cases']:
    for t in c['types']:
        ends = sorted({0, t['cage']} | {z['to'] for k in ('long_zones', 'spiral_zones', 'ring_zones') for z in t[k] if z['to'] < t['cage']})
        for a, b in zip(ends, ends[1:]):
            total += 1
            if any(l['from'] <= (a+b)/2 <= l['to'] for l in t['laps']): hit.append([c['id'], t['mark'], (a+b)/2])
model['study'] = {'cuts': total, 'lapped': hit}
for o in 'CAB':
    for t in ('C1', 'L1'):
        model['cuts'][f'{o}-{t}'] = [dict(letter=r[0], at=float(r[1]), lapped=r[2] == 'True', bars=int(r[3]), lines=int(r[4])) for r in map(str.split, (H/f'cuts-{o}-{t}').read_text().splitlines())]
    def save(name, p, box, dpi):
        p.get_pixmap(dpi=dpi, colorspace=pymupdf.csGRAY, clip=pymupdf.Rect(*[v*MM for v in box])).save(H/f'crops/{o}-{name}.png'); model['crops'][name] = [box[2]-box[0], box[3]-box[1]]
    d, p, b = sheet(o, 'C1', 'SECTION A'); x = (b[0]+b[2])/2; save('section', p, (x-48, b[1]-97, x+88, b[3]+3), 170)
    d, p, b = sheet(o, 'L1', 'SECTION B'); x = (b[0]+b[2])/2; save('second', p, (x-48, b[1]-97, x+88, b[3]+3), 130)
    d, p, b = sheet(o, 'C1', 'ELEVATION C1'); x = (b[0]+b[2])/2; save('level', p, (x-35, 285, x+62, 348), 170)
    texts = [(w, pymupdf.Rect(q)) for w, q, dr in lines(p) if x-40 < q[0] < 415 and q[1] > 270 and dr == (1.0, 0.0)]
    thin = lambda r: pymupdf.Rect(r.x0, r.y0+r.height*.2, r.x1, r.y1-r.height*.2)
    for i, (w, r) in enumerate(texts):
        for w2, r2 in texts[i+1:]: assert not thin(r).intersects(thin(r2)), (o, w, w2)
    print(o, len(texts), 'labels, none overlaps')
(H/'model.json').write_text(json.dumps(model, indent=1), encoding='utf-8'); print(model['study'])
