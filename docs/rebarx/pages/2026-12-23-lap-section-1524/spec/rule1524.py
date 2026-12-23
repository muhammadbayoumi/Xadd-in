"""Rule 1-5 of #1524's spec, run on printed cases' facts."""
import json,sys
def clear(a,b,laps):
    out=[];x=a
    for f,t in laps:
        if t<a or f>b: continue
        if f>x: out.append((x,min(f,b)))
        x=max(x,t)
    if x<b: out.append((x,b))
    return out
def place(a,b,laps):
    m=(a+b)/2
    if not any(f<=m<=t for f,t in laps): return m,False
    c=[]
    for x,y in clear(a,b,laps):
        c.append(min(max(m,x+200),y-200) if y-x>=400 else (x+y)/2)
    return (min(c,key=lambda p:(abs(p-m),p)),False) if c else (m,True)
def lapsof(lines):
    r=sorted((max(p['from'],q['from']),min(p['to'],q['to'])) for l in lines for i,p in enumerate(l) for q in l[i+1:] if min(p['to'],q['to'])-max(p['from'],q['from'])>1e-6)
    o=[]
    for f,t in r:
        if o and f<=o[-1][1]+1e-6: o[-1][1]=max(o[-1][1],t)
        else: o.append([f,t])
    return o
if __name__=='__main__':
    assert place(0,20000,[(8800,10720)])==(10920,False); assert place(0,20000,[(9000,11000)])==(8800,False)
    assert place(8700,11000,[(8800,10720)])==(10860,False); assert place(9000,10500,[(8800,10720)])==(9750,True)
    print('spec examples hold')
    for g in sys.argv[1:]:
        for t in json.load(open(g,encoding='utf-8'))['types']:
            if not t.get('lines'): continue
            laps=lapsof(t['lines']); L=sorted({0}|{z['to'] for z in t['zones'] if z['to']<t['cage']}); e=L+[t['cage']]
            r=[]
            for a,b in zip(e,e[1:]):
                p,al=place(a,b,laps); m=(a+b)/2
                if p!=m or al: r.append((a,b,m,'->',p,'AT LAP' if al else ''))
            print(g[-15:-13],t['mark'],'laps',laps,'moved',r)
