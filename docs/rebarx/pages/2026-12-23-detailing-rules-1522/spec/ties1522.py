"""ACI 318-25's two readings of a pile's wound bar, on the cases' facts: a spiral (25.7.3: the clear gap at most 75 mm) or a
continuously wound tie (13.4.4.1.1(e), R25.7.2.3: the tie spacing of 25.7.2.1(b)). usage: python -P ties1522.py <facts.json> ..."""
import json,math,sys
def limit(D,main,tie): return min(16*main,48*tie,D)
def read(t):
    """One line a stretch of the cage with one main zone and one spiral zone: (from, to, pitch, gap, tie limit, steel %)."""
    D=t['diameter']; out=[]
    for z in t.get('spiral_zones') or []:
        for l in t.get('long_zones') or []:
            a,b=max(z['from'],l['from']),min(z['to'],l['to'])
            if b-a>1e-6: out.append((a,b,z['pitch'],z['pitch']-z['bar'],limit(D,l['bar'],z['bar']),100*l['count']*l['bar']**2/D**2,l['bar'],z['bar']))
    return out
assert limit(1000,25,12)==400 and limit(1000,16,12)==256 and limit(600,40,10)==480 and limit(600,40,16)==600
n=dict(types=0,cap=0,tie=0,tie_over=0,over=0,four=0,thirteen=0); near=[]
for f in sys.argv[1:]:
    d=json.load(open(f,encoding='utf-8'))
    for c in (d if isinstance(d,list) else d.get('cases') or [d]):
        for t in c['types']:
            r=read(t); n['types']+=1
            n['cap']+=any(x[3]>75 for x in r); w=[x for x in r if x[2]>x[4]+1e-9]; n['tie']+=bool(w)
            n['over']+=any(x[5]>1 for x in r); n['tie_over']+=any(x[5]>1 for x in w)
            n['four']+=any(z['count']<4 for z in t['long_zones']); n['thirteen']+=any(x[6]>32 and x[7]<13 for x in r)
            if r:
                m=max(r,key=lambda x:x[2]/x[4]); near.append((round(m[2]/m[4],2),c.get('id') or f[-18:-13],t['mark'],f'pitch {m[2]:g} of {m[4]:g}'))
            for x in w: print('  tie spacing exceeded:',c.get('id') or f,t['mark'],x)
print(n); print('closest:',sorted(near,reverse=True)[:4])
