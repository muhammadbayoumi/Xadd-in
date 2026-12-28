import sys,os,glob; sys.path.insert(0,os.environ["SCR"]+"/chk")
from gen import *; import clip
I={}
for D in(1200,2000,2600,3000):
  for L in(9000,12000):
    for bot,tg in(("u",[100,15500]),("s",[75,300]),("e",[4000,5500])):
      for rq in(1000,2000):
        for cap in(1500,None):
          for cuts in([-2.0],[-2.0,-3.0]):
            I[f"r1920s-{D}-{L}-{bot}-{rq}-{cap}-{len(cuts)}"]=pile(D=D,cage=L,main=((L,40,32),),spiral=(),ring=((L,20,rq),),cap=cap,cut=cuts,toes=[cuts[i%len(cuts)]-L/1000-tg[i]/1000 for i in(0,1)],n=2 if 0 else 4)
R=go(I,4); n=0
for k,v in R.items():
    if not isinstance(v,list) or v[0][1]: print(k,str(v)[:200]); continue
    n+=1; f=glob.glob(f"{SC}/chk/out/{k}/*Sheet 2.pdf")[0]
    # past 675: into the 6 mm before the blocks column, which starts at 681
    p=[(t,round(b[2],1)) for t,b,c in clip.texts(f) if 420<b[0]<681 and b[2]>675 and c and c[0]>240 and c[2]<430]
    if p or clip.cut(f): print(k,p,clip.cut(f))
print(n)
