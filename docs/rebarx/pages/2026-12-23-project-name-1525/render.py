import json,os,subprocess,sys,glob
from names import *; from fit import form
book=glob.glob('main/docs/rebarx/cases/01*/*.xlsx')[0]; jobs=[]; m={}
for n,t in (('short',SHORT),('case',CASE),('long',LONG)):
    for o,most in (('T',0),('A',3),('B',1)):
        f,ok=(form(t,most) if most else ('',None)); f='' if f.startswith('4.2|') and f.count('|')==1 else f; m[f'{o}-{n}']=[f,ok,len(t)]
        jobs.append((o,n,subprocess.Popen([sys.executable,'-X','utf8','-P','runcase.py','main','bin/Cases.exe',book,f'out/{o}-{n}','Project='+json.dumps(t)],env={**os.environ,'RXNAME':f})))
assert not any(p.wait() for _,_,p in jobs)
json.dump(m,open('forms.json','w',encoding='utf-8'),indent=1); print(json.dumps(m,indent=1))
