# Random piles, today's model against option A's. From the repository's root: python random_piles.py <option A's folder> <seed> <piles>
import sys, random, importlib.util
folder, seed, N = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
def load(p,n):
    sp=importlib.util.spec_from_file_location(n,p+"/pile_model.py"); m=importlib.util.module_from_spec(sp); sp.loader.exec_module(m); return m
T,A=load("tools/rebarx","t"),load(folder,"a"); R=random.Random(seed); ch=he=worse=0; ex=[];er=[];hv=[]
for _ in range(N):
    k=R.randint(3,5); cage=float(R.choice([12000,18000,24000])); cuts=[]; a=0
    for i in range(k-1): a+=R.choice([300,500,900,1300,1700,2500,4000]); cuts.append(float(a))
    cuts.append(cage)
    if cuts[-2]>=cage-200: continue
    p=T.warned_pile(cage=cage,diameter=1200.,laps=(R.choice([None,40.,60.]),48.,48.),added=R.choice(["AtZoneTop","OneLapAbove","AtLowerCageStart"]),lifted=R.choice([12000.,30000.]))
    p["preferences"].update(projection=R.choice([0.,40.]),fullStockBars=R.choice(["FromTop","FromBottom"]),barPastSizeChange="Larger")
    a=0.;L=[]
    for b in cuts: n=R.choice([8,12,16,24]); L.append({"type":"P1","from":a,"to":b,"count":n,"bar":R.choice([16.,20.,25.,32.]),"bundle":R.choice([1,1,1,2])}); a=b
    p["longitudinal"]=L
    try: t=T.schedule(p)
    except StopIteration: continue
    try: x=A.schedule(p)
    except Exception as e: ex.append((repr(e),L)); continue
    if t==x: continue
    ch+=1; w=lambda r:r["types"][0]["kgPerPile"] or 0; E=lambda r:[i["rule"] for i in r["issues"] if i["severity"]=="Error"]; z=[(q["to"],q["count"],q["bar"],q["bundle"]) for q in L]
    if len(E(x))>len(E(t)): er.append((E(t),E(x),z))
    if w(x)>w(t)+.05: hv.append((round(w(t),1),round(w(x),1),z))
    if any(i["rule"]=="Z-04" and "bar" in i["data"] for i in x["issues"]) is False: worse+=1
print("changed",ch,"new exceptions",len(ex),ex[:2],"new Errors",len(er),er[:3],"heavier",len(hv),sorted(hv,key=lambda h:h[0]-h[1])[:3],"no notice",worse)
