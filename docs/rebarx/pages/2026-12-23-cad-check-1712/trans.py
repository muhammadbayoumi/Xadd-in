"""Sets «Plot transparency» in a DXF copy's Model page setup: the layout's PLOTTRANSPARENCY extended data. usage: trans.py in out"""
import sys
L=open(sys.argv[1],encoding='utf-8').read().replace('\r\n','\n').split('\n')
P=[(L[i].strip(),L[i+1]) for i in range(0,len(L)-1,2)]
app=max(i for i,(c,v) in enumerate(P) if c=='0' and v.strip()=='APPID'); h=next(i for i,p in enumerate(P) if p[0]=='9' and p[1]=='$HANDSEED'); seed=int(P[h+1][1],16); own=next(v for c,v in P[app:] if c=='330'); print('seed',hex(seed),'layouts',[P[i+1:i+4] for i,(c,v) in enumerate(P) if c=='0' and v=='LAYOUT'])
out=[]; i=0; n=0
i=0
while i<len(P):
    if i==app: out+=[('0','APPID'),('5',f'{seed:X}'),('330',own),('100','AcDbSymbolTableRecord'),('100','AcDbRegAppTableRecord'),('2','PLOTTRANSPARENCY'),('70','0')]
    if P[i]==('0','LAYOUT'):
        j=i+1
        while P[j][0]!='0': j+=1
        out+=P[i:j]+[('1001','PLOTTRANSPARENCY'),('1071','1')]; n+=1; i=j; continue
    out.append(P[i]); i+=1
P=[(c,f'{seed+1:X}') if k and out[k-1]==('9','$HANDSEED') else (c,v) for k,(c,v) in enumerate(out)]
open(sys.argv[2],'w',encoding='utf-8',newline='\r\n').write('\n'.join(f'{c}\n{v}' for c,v in P)+'\n'); print('layouts set',n)
