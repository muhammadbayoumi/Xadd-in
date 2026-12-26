"""Sets the linetype-generation flag (128) on every dashed LWPOLYLINE of a DXF copy. usage: gen_flag.py in out"""
import sys
L=open(sys.argv[1],encoding='utf-8').read().replace('\r\n','\n').split('\n'); P=[[L[i].strip(),L[i+1]] for i in range(0,len(L)-1,2)]
i=n=0
while i<len(P):
    if P[i]!=['0','LWPOLYLINE']: i+=1; continue
    j=i+1
    while P[j][0]!='0': j+=1
    flags=[p for p in P[i:j] if p[0]=='70']; kind=[p[1] for p in P[i:j] if p[0]=='6']
    if flags and kind and kind[0]!='ByLayer': flags[0][1]=str(int(flags[0][1])|128); n+=1
    i=j
open(sys.argv[2],'w',encoding='utf-8',newline='\r\n').write('\n'.join(f'{c}\n{v}' for c,v in P)+'\n'); print('dashed polylines set',n)
