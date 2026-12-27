import re,sys,glob
import pymupdf,clip
for c in sys.argv[1:]:
    for f in sorted(glob.glob(clip.__file__.replace("clip.py","out/")+c+"/*.pdf")):
        with pymupdf.open(f) as d: p=d[0]; dr=p.get_drawings(); H=p.rect.height
        k=72/25.4; T=[(t,b) for t,b,_ in clip.texts(f) if t.startswith("SECTION")]
        circ=[g["rect"] for g in dr if g.get("fill") and abs(g["rect"].width-g["rect"].height)<.05*k and .6*k<g["rect"].width<6*k and any(i[0]=="c" for i in g["items"])]
        for t,b in T:
            cx=(b[0]+b[2])/2; top=b[3]
            n=[r for r in circ if abs((r.x0+r.x1)/2/k-cx)<75 and 0<(H-(r.y0+r.y1)/2)/k-top<130]
            sizes={}
            for r in n: sizes[round(r.width/k,2)]=sizes.get(round(r.width/k,2),0)+1
            print(c,f[-5],t,sizes)
