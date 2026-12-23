"""model.json and crops/ from render.py's prints. usage: python -P measure.py"""
import json,pathlib,sys,pymupdf
sys.path.insert(0,'.')
from fit import *; from names import *
H=pathlib.Path('.'); (H/'crops').mkdir(exist_ok=True); MM=72/25.4; CAP=1434/2048
forms=json.load(open('forms.json',encoding='utf-8')); m={'forms':{},'crops':{}}
BOX=(681,378.5,831,400.5); FRAME=841.0
for o,(f,ok,n) in forms.items():
    d=pymupdf.open(H/f'out/{o}/P1 - Sheet 2.pdf'); p=d[0]
    t=[(''.join(s['text'] for s in l['spans']),[v/MM for v in l['bbox']],l['spans'][0]['size']/MM) for b in p.get_text('dict')['blocks'] for l in b.get('lines',[]) if l['bbox'][1]/MM>381.5 and l['bbox'][3]/MM<400.6 and l['bbox'][2]/MM>640 and l['bbox'][0]/MM<831.5 and l['bbox'][2]/MM>690]
    assert t,o
    wide_=max(q[2]-q[0] for _,q,_ in t); inside=all(q[0]>=BOX[0] and q[2]<=BOX[2] and q[1]>=BOX[1] and q[3]<=BOX[3] for _,q,_ in t)
    want={'T':wide(dict(short=SHORT,case=CASE,long=LONG)[o[2:]],FULL)<=ROOM}.get(o[0],ok); assert inside==want,(o,inside,want,t)
    if f and ok: assert [w for w,_,_ in sorted(t,key=lambda x:x[1][1])]==f.split('|')[1:],(o,t)
    m['forms'][o]=dict(lines=len(t),cap=round(t[0][2]*CAP,2),inside=inside,chars=n)
    c=(664,376.5,841,402.5); p.get_pixmap(dpi=170,colorspace=pymupdf.csGRAY,clip=pymupdf.Rect(*[v*MM for v in c])).save(H/f'crops/{o}.png'); m['crops'][o]=[c[2]-c[0],c[3]-c[1]]
one=wide(CASE,FULL)
m['width']=round(one); m['block']=150; m['names']=dict(case=len(CASE),long=len(LONG),short=len(SHORT))
m['chars']=dict(one=chars(CASE,1,FULL),three=chars(CASE,3,FULL),three_least=chars(CASE,3,LEAST),one_least=chars(CASE,1,LEAST))
json.dump(m,open('model.json','w',encoding='utf-8'),indent=1); print(json.dumps(m,indent=1))
