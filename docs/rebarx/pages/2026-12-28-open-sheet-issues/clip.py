# every text of a printed sheet with its box in mm (y up) and the view it is clipped to
import re,sys,pymupdf
_f=pymupdf.Font(fontfile="C:/Windows/Fonts/segoeui.ttf"); _c={}; _w={}
for k in _f.valid_codepoints():
    g=_f.has_glyph(k)
    if g and g not in _c: _c[g]=chr(k); _w[g]=_f.glyph_advance(k)
def texts(pdf):
    with pymupdf.open(pdf) as d: s=d[0].read_contents().decode("latin1")
    clip=None; out=[]; size=0; tm=None; last=None
    for l in s.split("\n"):
        p=l.split()
        if not p: continue
        if p[-1]=="re": last=tuple(map(float,p[:4]))
        elif p[-1]=="n" and p[0] in("W*","W"): clip=last
        elif p[-1]=="Tf": size=float(p[1])
        elif p[-1]=="Tm": tm=tuple(map(float,p[:6]))
        elif p[-1]=="Tj":
            h=l[l.index("<")+1:l.index(">")]; g=[int(h[i:i+4],16) for i in range(0,len(h),4)]
            w=sum(_w.get(x,.5) for x in g)*size; t="".join(_c.get(x,"?") for x in g); a,b,c,d_,x,y=tm
            asc,desc=.74*size,-.0*size
            P=[(x+a*u+c*v,y+b*u+d_*v) for u in(0,w) for v in(desc,asc)]
            box=(min(q[0] for q in P),min(q[1] for q in P),max(q[0] for q in P),max(q[1] for q in P))
            out.append((t,box,clip))
    return out
def cut(pdf,tol=.02):
    r=[]
    for t,b,c in texts(pdf):
        cx=(c[0],c[1],c[0]+c[2],c[1]+c[3]); o=(cx[0]-b[0],cx[1]-b[1],b[2]-cx[2],b[3]-cx[3])
        if max(o)>tol: r.append((t,[round(v,2) for v in o]))
    return r
def over(pdf,tol=.15):
    T=texts(pdf); r=[]
    for i,(t,a,_) in enumerate(T):
        for u,b,_ in T[i+1:]:
            x=min(a[2],b[2])-max(a[0],b[0]); y=min(a[3],b[3])-max(a[1],b[1])
            if x>tol and y>tol: r.append((t,u,round(x,2),round(y,2)))
    return r
