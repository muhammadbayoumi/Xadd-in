import sys,os,glob; sys.path.insert(0,os.environ["SCR"]+"/chk")
from gen import *; import clip,slope
for f in sorted(glob.glob("docs/rebarx/cases/*/now/* - Sheet 2.pdf")):
    s=slope.slopes(f)
    if s: print("case",f.split("cases")[1][1:26],s)
for c in ("cs01","cs03","cs04","cs01-near"): print(c,slope.slopes(glob.glob(f"{SC}/chk/out/{c}/*Sheet 2.pdf")[0]))
I={}
for D in(600,900,1200,1500):
  for L in(6000,8000,9000,12000,15000,18000):
    for q in(100,125,150,200):
      for rs in(1500,2000,2500,3000): I[f"r1735-{D}-{L}-{q}-{rs}"]=pile(D=D,cage=L,main=((L,12,25),),spiral=((L,10,q),),ring=((L,16,rs),),cap=1500)
R=go(I,4); b=[];n=0
for k,v in R.items():
    if isinstance(v,list) and not v[0][1]:
        n+=1; s=slope.slopes(glob.glob(f"{SC}/chk/out/{k}/*Sheet 2.pdf")[0])
        if s: b.append((k,s[0]))
print(n,"drawn; sloped by 5 mm or more:",len(b),"by 50 or more:",sum(x[1][1]>=50 for x in b)); [print(x) for x in b[:60]]
