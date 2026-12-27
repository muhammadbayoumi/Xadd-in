import sys,json,os,subprocess,copy,concurrent.futures as cf
sys.path.insert(0,"docs/rebarx/cases"); import run
SC=os.environ["SCR"]; EXE=SC+"/chk/bin/Cases.exe"
BASE=run.tables_of("docs/rebarx/cases/01-simple-pile/01-simple-pile.xlsx")
def pile(mark="P1",D=1200,cage=9000,cover=None,bc=None,main=((9000,12,25),),spiral=((9000,12,150),),ring=((9000,20,2000),),cap=1500,cut=-2.0,toes=None,n=4,step=None,**sets):
    t=copy.deepcopy(BASE)
    def rows(name,r): t[name]["rows"]=r
    rows("RebarX_PileTypes",[[mark,D,cover,cage,None,bc]])
    rows("RebarX_LongitudinalZones",[[mark,i+1,*z[:3],(z[3] if len(z)>3 else None)] for i,z in enumerate(main)])
    rows("RebarX_SpiralZones",[[mark,i+1,*z] for i,z in enumerate(spiral)])
    rows("RebarX_RingZones",[[mark,i+1,*z] for i,z in enumerate(ring)])
    step=step or 3*D/1000; toes=toes or [cut-cage/1000-.1]
    cuts=cut if isinstance(cut,list) else [cut]
    rows("RebarX_Piles",[[f"P-{i+1:02d}",mark,1000+step*(i%2),2000+step*(i//2),cuts[i%len(cuts)],toes[i%len(toes)],None,"PC1" if cap else None] for i in range(n)])
    rows("RebarX_PileCaps",[["PC1",cap]] if cap else [])
    h=t["RebarX_Settings"]["headers"]
    for k,v in sets.items(): t["RebarX_Settings"]["rows"][0][h.index(k.replace("_"," "))]=v
    return t
def go(items,jobs=3):
    out=SC+"/chk/out"; os.makedirs(out,exist_ok=True)
    def one(kv):
        k,t=kv; d=f"{out}/{k}"; os.makedirs(d,exist_ok=True); json.dump(t,open(d+"/tables.json","w",encoding="utf-8"))
        r=subprocess.run([EXE,"run",d+"/tables.json",d],capture_output=True,text=True)
        for e in ("dwg","dxf","svg"):
            for f in os.listdir(d):
                if f.endswith(e) and not k.startswith("K"): os.remove(d+"/"+f)
        if r.returncode: return k,"CRASH "+r.stderr[-300:]
        f=json.load(open(d+"/facts.json",encoding="utf-8")); return k,[(s["name"][-1],s["refused"]) for ty in f["types"] for s in ty["sheets"]]
    with cf.ThreadPoolExecutor(jobs) as p: return dict(p.map(one,items.items()))
