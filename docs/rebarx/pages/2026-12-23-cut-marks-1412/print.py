import importlib.util,os,json,subprocess,sys,pymupdf
from PIL import Image,ImageDraw,ImageFont
S=os.path.dirname(os.path.abspath(__file__)); H='docs/rebarx/cases/'; R=S+'/base'; b=S+'/bin-opt'
s=importlib.util.spec_from_file_location('r',H+'run.py'); r=importlib.util.module_from_spec(s); s.loader.exec_module(r)
q=subprocess.run(['dotnet','build',R+'/'+H+'harness/Cases.csproj','-p:REPO='+R.replace('/','\\'),'-o',b,'-v','q','-nologo','-clp:ErrorsOnly'],capture_output=True,text=True)
if q.returncode: print(q.stdout[-2500:]); sys.exit(1)
for c in ('01-simple-pile','11-four-sections'):
    d=H+c+'/'; t=r.tables_of(d+[x for x in os.listdir(d) if x.endswith('.xlsx')][0]); j=f'{S}/o_{c[:2]}.json'; json.dump(t,open(j,'w',encoding='utf-8'))
    for o in ('T','A','B','C'):
        x=subprocess.run([b+'/Cases.exe','run',j,f'{S}/o_{c[:2]}_{o}'],env=dict(os.environ,CUTOPT='' if o=='T' else o),capture_output=True,text=True)
        print(c,o,x.returncode,x.stderr[-300:])
