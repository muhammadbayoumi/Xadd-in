import sys,os,glob,re; sys.path.insert(0,os.environ["SCR"]+"/chk")
from gen import *; import clip
print("control rev0", clip.cut(glob.glob("docs/rebarx/cases/pdf/01-simple-pile - P1 - Sheet 2 - rev 0.pdf")[0]))
for c in ("16-bundled-bars - TP1","21-pairs-change-size - TP1"): print("control over",c,clip.over(glob.glob(f"docs/rebarx/cases/pdf/{c} - Sheet 2 - rev 0.pdf")[0])[:5])
I={}
for D in range(1800,3701,100):
  for L in(6000,18000):
    for cap in(None,1500,2500):
      for v,(m,s,r) in dict(a=(((L,40,25),),((L,12,150),),((L,20,2000),)), b=(((L/2,40,25),(L/2,20,25)),((1500,12,100),(L-3000,12,150),(1500,12,100)),((L/2,20,1000),(L/2,20,2000)))).items():
        I[f"r1757-{D}-{L}-{cap}-{v}"]=pile(D=D,cage=L,main=m,spiral=s,ring=r,cap=cap)
R=go(I,4); n=dr=0; bad=[]; ref=[]; wrong=[]; rings=0
for k,v in R.items():
    n+=1
    if not isinstance(v,list): print(k,v); continue
    if v[0][1]: ref.append((k,v[0][1][:110])); continue
    f=glob.glob(f"{SC}/chk/out/{k}/*Sheet 2.pdf")[0]; dr+=1
    c=clip.cut(f); 
    if c: bad.append((k,c))
    # spacing words as printed inside the elevation and as typed
    typed={"@1000","@2000"}; w=[t for t,b,cl in clip.texts(f) if cl and abs(cl[0]-52)<30 and "H20" in t]
    rings+=len(w); wrong+=[(k,t) for t in w if "@" in t and not any(re.search(q+r"(,|$|\s)",t) for q in typed)]
print(n,"drawn",dr,"cut",len(bad),"ring words",rings,"wrong",wrong[:5]); print(bad[:10]); print(len(ref)); [print(x) for x in ref[:40]]
