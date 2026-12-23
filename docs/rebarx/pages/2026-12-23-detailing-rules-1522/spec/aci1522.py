"""The seven rules of #1522's spec (ACI 318-25), run on the cases' facts. usage: python -P aci1522.py <facts.json> ..."""
import json,math,sys
A=lambda d:math.pi*d*d/4
def rules(t,p):
    D=t['diameter']; L=[z for z in t.get('long_zones') or []]; S=[z for z in t.get('spiral_zones') or []]
    out=[]
    if not L or not S: return out
    top=max(3000,3*D)
    lens=[l['gap_below_cage']+t['cage'] for l in (t.get('levels') or []) if l.get('gap_below_cage') is not None]
    foot=t.get('bottom_cover'); foot=75 if foot is None else foot
    if lens: top=min(top,max(lens)-foot)     # a pile shorter than that: its own length, less the bottom cover
    inside=lambda z:z['from']<top-1e-6
    n=min(z['count'] for z in L if inside(z)); r=min(z['count']*A(z['bar']) for z in L if inside(z))/A(D)
    if n<6: out.append(('D-01',n,6))
    if r<0.0025-1e-9: out.append(('D-02',round(100*r,2),0.25))
    if t['cage']<top-1e-6: out.append(('D-03',t['cage'],top))
    b=min(z['bar'] for z in S if inside(z))
    if b<10: out.append(('D-04',b,10))
    if p.get('spiral_end_turns')!='OneAndAHalf': out.append(('D-05',p.get('spiral_end_turns'),1.5))
    lap=p.get('lap_spiral'); lap=48 if lap is None else lap
    for d in sorted({z['bar'] for z in S}):
        if max(300,lap*d)<max(300,48*d)-1e-6: out.append(('D-06',max(300,lap*d),max(300,48*d))); break
    if t['cover']<75: out.append(('D-07',t['cover'],75))
    return out
if __name__=='__main__':
    one=dict(mark='T',diameter=1500,cover=75,cage=12000,long_zones=[{'from':0,'to':12000,'count':12,'bar':25}],spiral_zones=[{'from':0,'to':12000,'bar':12,'pitch':150}])
    ok=dict(spiral_end_turns='OneAndAHalf',lap_spiral=None)
    ids=lambda p=ok,**k:[r[0] for r in rules({**one,**k},p)]
    z=lambda n,b,a=0,e=12000:{'from':a,'to':e,'count':n,'bar':b}
    s=lambda b,a=0,e=12000:{'from':a,'to':e,'bar':b,'pitch':150}
    assert ids()==[] and ids(long_zones=[z(5,40)])==['D-01'] and ids(long_zones=[z(14,20)])==['D-02'] and ids(long_zones=[z(15,20)])==[]
    assert ids(long_zones=[z(12,25,0,4500),z(5,16,4500)])==[] and ids(long_zones=[z(12,25,0,4499),z(5,16,4499)])==['D-01','D-02']
    assert ids(cage=4499)==['D-03'] and ids(cage=4500)==[] and ids(cage=2425,levels=[{'gap_below_cage':75}])==[]
    assert ids(spiral_zones=[s(8)])==['D-04'] and ids(spiral_zones=[s(10)])==[] and ids(spiral_zones=[s(12,0,4500),s(8,4500)])==[]
    assert ids({**ok,'spiral_end_turns':'None'})==['D-05'] and ids({**ok,'lap_spiral':47})==['D-06'] and ids({**ok,'lap_spiral':48})==[]
    assert ids(spiral_zones=[s(6)],p={**ok,'lap_spiral':40})==['D-04'] and ids(cover=74)==['D-07']
    print('spec examples hold')
    total=0;types=0;cap=0;every=0
    for f in sys.argv[1:]:
        d=json.load(open(f,encoding='utf-8')); 
        for c in (d if isinstance(d,list) else d.get('cases') or [d]):
            for t in c['types']:
                r=rules(t,c['preferences']); every+=1; total+=len(r); types+=bool(r)
                wide=[z['pitch']-z['bar'] for z in t.get('spiral_zones') or [] if z['pitch']-z['bar']>75]; cap+=bool(wide)
                if r: print(c.get('name') or c.get('case') or c.get('id') or f[-15:-13],t['mark'],r)
    print(f'{total} warnings on {types} of {every} types; a 75 mm cap on the spiral would add {cap} types')
