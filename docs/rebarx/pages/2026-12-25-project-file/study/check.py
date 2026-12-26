import sys, glob, os, datetime
from openpyxl import load_workbook
cases = sys.argv[1]
def v2(v):
    if isinstance(v,(datetime.date,datetime.datetime)):
        d = v if isinstance(v,datetime.datetime) else datetime.datetime(v.year,v.month,v.day)
        return (d-datetime.datetime(1899,12,30)).total_seconds()/86400
    return v
def tables(p):
    out={}
    for ws in load_workbook(p,data_only=True):
        for t in ws.tables.values():
            c=[[v2(x.value) for x in r] for r in ws[t.ref]]
            rows=c[1:]
            if len(rows)==1 and all(v is None for v in rows[0]): rows=[]
            out[t.name]=(c[0],[[float(v) if isinstance(v,(int,float)) and not isinstance(v,bool) else v for v in r] for r in rows])
    return out
n=0
for p in sorted(glob.glob(cases+"/*/*.xlsx")):
    for f in ("net48","net8.0"):
        a,b=tables(p),tables(os.path.join("out",f,os.path.basename(p)))
        if a!=b: print("DIFF",f,p); n+=1
print("openpyxl compared; differences:",n)
