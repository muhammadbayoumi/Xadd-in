"""model.json and crops/ from render.sh's prints. usage: python -P measure.py"""
import json, math, pathlib, pymupdf
H = pathlib.Path(__file__).parent; (H/'crops').mkdir(exist_ok=True); MM = 72/25.4
THICK, EMBED, BAR, PROJ = 600, 75, 25, 40          # case 14's inputs
COVER = 50                                         # ACI 318-19 Table 20.5.1.3.1; SBC 304-18 Table 20.6.1.3.1
FC, FY = 30, 420                                   # MPa: the page's example for the anchorage, not an input of the case
m = dict(thick=THICK, embed=EMBED, bar=BAR, proj=PROJ, cover=COVER, up=PROJ*BAR, above=THICK-EMBED, room=THICK-EMBED-COVER,
         out=PROJ*BAR-(THICK-EMBED), fits=math.floor((THICK-EMBED-COVER)/BAR), need=PROJ*BAR+EMBED+COVER, fc=FC, fy=FY,
         compression=max(FY/(4.2*math.sqrt(FC)), .043*FY)*BAR, tension=FY/(1.7*math.sqrt(FC))*BAR, leg=300, prints={})
BOX = (100, 12, 198, 100)
for o in 'TSE':
    f = json.loads((H/f'out/{o}/facts.json').read_text(encoding='utf-8')); rows = [dict(zip(f['bbs']['headers'], r)) for r in f['bbs']['rows']]
    assert not f['findings'] and not any(s['refused'] for t in f['types'] for s in t['sheets'])
    p = pymupdf.open(H/f'out/{o}/P1 - Sheet 2.pdf')[0]
    cap = max((d['rect'] for d in p.get_drawings() if d.get('fill') and d['rect'].y0 < 100*MM and 60*MM < d['rect'].width < 150*MM and d['rect'].x0 < 200*MM), key=lambda r: r.width)
    top, soffit = cap.y0/MM, cap.y1/MM
    p.get_pixmap(dpi=170, colorspace=pymupdf.csGRAY, clip=pymupdf.Rect(*[v*MM for v in BOX])).save(H/f'crops/{o}.png')
    m['prints'][o] = dict(length=rows[0]['Length'], main=rows[0]['Mass'], kg=sum(r['Mass'] for r in rows), others=sum(r['Mass'] for r in rows[1:]),
                          top=top-BOX[1], limit=top-BOX[1]+COVER*(soffit-top)/THICK)
assert m['prints']['S']['length'] == 9000 + m['fits']*BAR
m['crop'] = [BOX[2]-BOX[0], BOX[3]-BOX[1]]
(H/'model.json').write_text(json.dumps(m, indent=1), encoding='utf-8'); print(m)
