import sys
import pymupdf
from PIL import Image,ImageDraw
n=["pdf","old-plot","new-plot","newx-plot"]; P=[pymupdf.open(x+".pdf")[0] for x in n]
for x,p in zip(n,P): print(x,p.rect,p.rotation)
d=P[0]
for t in ("960","A =","B =","OWNER"):
    for r in d.search_for(t)[:4]: print(t,[round(v/72*25.4,1) for v in r])
def crop(name,box,z):
    ims=[]
    for p in P:
        k=72/25.4; c=pymupdf.Rect(*[v*k for v in box]); q=p.get_pixmap(matrix=pymupdf.Matrix(z,z),clip=c); ims.append(Image.frombytes("RGB",(q.width,q.height),q.samples))
    w=sum(i.width+12 for i in ims); o=Image.new("RGB",(w,ims[0].height+16),"white"); x=0
    for i,l in zip(ims,n): o.paste(i,(x,16)); ImageDraw.Draw(o).text((x+4,2),l,fill="red"); x+=i.width+12
    o.save(name); print(name,o.size)
if len(sys.argv)>1: crop(sys.argv[1],[float(v) for v in sys.argv[2].split(",")],float(sys.argv[3]))
