import sys
import pymupdf
from PIL import Image,ImageChops
a,b,out=sys.argv[1:4]; k=72/25.4; pa,pb=pymupdf.open(a)[0],pymupdf.open(b)[0]; print(pa.rect,pb.rect); rows=[]
for box,z in [c.split(":") for c in sys.argv[4:]]:
    r=[]
    for p in (pa,pb):
        s=p.rect.width/ (841*k); q=p.get_pixmap(matrix=pymupdf.Matrix(float(z)/s,float(z)/s),clip=pymupdf.Rect(*[float(v)*k*s for v in box.split(",")])); r.append(Image.frombytes("RGB",(q.width,q.height),q.samples).convert("L"))
    r[1]=r[1].resize(r[0].size); r.append(Image.merge("RGB",(r[0],r[1],r[1])))
    rows.append([i.convert("RGB") for i in r])
w=max(sum(i.width+8 for i in r) for r in rows); o=Image.new("RGB",(w,sum(r[0].height+8 for r in rows)),"blue"); y=0
for r in rows:
    x=0
    for i in r: o.paste(i,(x,y)); x+=i.width+8
    y+=r[0].height+8
o.save(out); print(o.size)
