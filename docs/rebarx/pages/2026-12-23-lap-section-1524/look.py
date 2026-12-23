import pymupdf
from PIL import Image
MM=72/25.4
F={'C1':'cs04/cs04-C1','L1':'cs03/cs03-L1'}
def lines(p): return [(''.join(s['text'] for s in l['spans']),[v/MM for v in l['bbox']],l['dir']) for b in p.get_text('dict')['blocks'] for l in b.get('lines',[])]
def sheet(o,t,text):
    d=pymupdf.open(f'out/{o}/{F[t]}.pdf')
    for p in d:
        for w,b,_ in lines(p):
            if w.startswith(text): return d,p,b
if __name__=='__main__':
    for o in 'CAB':
        for t,x in (('C1','SECTION A'),('L1','SECTION B')):
            d,p,b=sheet(o,t,x); print(o,t,p.number,x,[round(v,1) for v in b],[ (w,[round(v) for v in q]) for w,q,_ in lines(p) if w.startswith('(0') and abs(q[1]-b[1])<110 and q[0]>b[0]])
    d,p,b=sheet('C','C1','ELEVATION C1'); print('elev',[round(v,1) for v in b],[(w,[round(v) for v in q]) for w,q,_ in lines(p) if w in('A','LAP 1920 mm (60d)') or w.startswith('LAP')])
    ims=[]
    for o in 'CAB':
        d,p,b=sheet(o,'C1','SECTION A'); cx=(b[0]+b[2])/2
        q=p.get_pixmap(dpi=100,clip=pymupdf.Rect((cx-50)*MM,(b[1]-100)*MM,(cx+95)*MM,(b[3]+4)*MM)); ims.append(Image.frombytes('RGB',(q.width,q.height),q.samples))
    o=Image.new('RGB',(sum(i.width+8 for i in ims),ims[0].height),'red');x=0
    for i in ims:o.paste(i,(x,0));x+=i.width+8
    o.save('s.png');print(o.size)
