import sys
import os,json,subprocess,importlib.util
root,W=sys.argv[1],sys.argv[2]; bins=sys.argv[3:]
C=os.path.join(root,"docs","rebarx","cases"); sp=importlib.util.spec_from_file_location("run",os.path.join(C,"run.py")); run=importlib.util.module_from_spec(sp); sp.loader.exec_module(run)
for n in sorted(os.listdir(C)):
    d=os.path.join(C,n)
    if not n[:2].isdigit(): continue
    book=[f for f in os.listdir(d) if f.endswith(".xlsx") and not f.startswith("~$")][0]; row=[]
    for b in bins:
        o=os.path.join(W,"cases-"+b,n); os.makedirs(o,exist_ok=True); t=os.path.join(o,"t.json"); json.dump(run.tables_of(os.path.join(d,book)),open(t,"w",encoding="utf-8"))
        subprocess.run([os.path.join(W,b,"Cases.exe"),"run",t,o],check=True); f=json.load(open(os.path.join(o,"facts.json"),encoding="utf-8"))
        row.append(["%s%s%s"%(s["name"]," REFUSED: "+s["refused"][:170] if s["refused"] else " ok"," (details left out)" if ty["details_left_out"] else "") for ty in f["types"] for s in ty["sheets"]])
    print(n,"SAME" if row[0]==row[-1] else "CHANGED\n   was %s\n   now %s"%(row[0],row[-1]))
