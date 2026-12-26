import sys,collections
def pairs(p):
    L=open(p,encoding='utf-8-sig').read().split('\n')
    return [(int(L[i]),L[i+1].rstrip('\r')) for i in range(0,len(L)-1,2) if L[i].strip()]
def ents(p):
    sec=None;out=[];cur=None;blk=None;P=pairs(p);i=0;tabs=[]
    while i<len(P):
        c,v=P[i]
        if c==0:
            if v=='SECTION': sec=P[i+1][1];cur=None
            else:
                cur=[v,[],blk]
                if sec=='ENTITIES': cur[2]=None;out.append(cur)
                elif sec=='BLOCKS':
                    if v=='BLOCK': 
                        blk=next(x for y,x in P[i+1:i+30] if y==2);cur[2]=blk
                    out.append(cur)
                elif sec=='TABLES': tabs.append(cur)
        elif cur is not None: cur[1].append((c,v))
        i+=1
    return out,tabs,P
if __name__=='__main__':
  for f in sys.argv[1:]:
    e,t,P=ents(f)
    print('==',f)
    n=collections.Counter((dict(x[1]).get(8),x[0],dict(x[1]).get(370,'-'),dict(x[1]).get(6,'-')) for x in e if x[2] is None)
    for k,v in sorted(n.items(),key=str): print('  ',v,k)
    for x in t:
        if x[0] in('LAYER','LTYPE','STYLE','DIMSTYLE'): print('  T',x[0],[(c,v) for c,v in x[1] if c not in(5,330,100,102)][:40])
