import pymupdf,glob,sys
from PIL import Image
MM=72/25.4
def sheet(o):
    for x in glob.glob(f'out/{o}/**/*.pdf',recursive=True):
        d=pymupdf.open(x)
        for p in d:
            if 'ELEVATION S1' in p.get_text(): return d,p
def axis(p):
    bb=[l['bbox'] for b in p.get_text('dict')['blocks'] for l in b.get('lines',[]) if 'ELEVATION S1' in ''.join(s['text'] for s in l['spans'])][0]
    return (bb[0]+bb[2])/2/MM
if __name__=='__main__':
    ims=[]
    for o in 'TABCDEF':
        d,p=sheet(o); cx=axis(p); print(o,round(cx,1))
        q=p.get_pixmap(dpi=58,clip=pymupdf.Rect((cx-70)*MM,30*MM,(cx+75)*MM,582*MM)); ims.append(Image.frombytes('RGB',(q.width,q.height),q.samples))
    o=Image.new('RGB',(sum(i.width+8 for i in ims),ims[0].height),'red');x=0
    for i in ims:o.paste(i,(x,0));x+=i.width+8
    o.save('s.png');print(o.size)
