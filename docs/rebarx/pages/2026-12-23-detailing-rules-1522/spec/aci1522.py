"""The rules of #1522's spec (ACI 318-25, the wound bar read as a tie: D-01 to D-05, D-07, D-08), run on the cases' facts. usage: python -P aci1522.py <facts.json> ..."""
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
    if n<4: out.append(('D-01',n,4))
    if r<0.0025-1e-9: out.append(('D-02',round(100*r,2),0.25))
    if t['cage']<top-1e-6: out.append(('D-03',t['cage'],top))
    both=[(z,l) for z in S for l in L if min(z['to'],l['to'])-max(z['from'],l['from'])>1e-6]   # the stretches one spiral zone shares with one main zone
    need=lambda l:13 if l['bar']>=36 or (l.get('bundle') or 1)>1 else 10
    thin=[(z['bar'],need(l)) for z,l in both if inside(z) and inside(l) and z['bar']<need(l)]
    if thin: out.append(('D-04',)+min(thin,key=lambda x:x[0]/x[1]))
    if p.get('spiral_end_turns')!='OneAndAHalf': out.append(('D-05',p.get('spiral_end_turns'),1))
    if t['cover']<75: out.append(('D-07',t['cover'],75))
    wide=[(z['pitch'],min(16*l['bar'],48*z['bar'],D)) for z,l in both if l['count']*A(l['bar'])/A(D)>0.01+1e-9]
    wide=[x for x in wide if x[0]>x[1]+1e-6]
    if wide: out.append(('D-08',)+max(wide,key=lambda x:x[0]/x[1]))
    return out
if __name__=='__main__':
    one=dict(mark='T',diameter=1500,cover=75,cage=12000,long_zones=[{'from':0,'to':12000,'count':12,'bar':25}],spiral_zones=[{'from':0,'to':12000,'bar':12,'pitch':150}])
    ok=dict(spiral_end_turns='OneAndAHalf',lap_spiral=None)
    ids=lambda p=ok,**k:[r[0] for r in rules({**one,**k},p)]
    z=lambda n,b,a=0,e=12000:{'from':a,'to':e,'count':n,'bar':b}
    s=lambda b,a=0,e=12000:{'from':a,'to':e,'bar':b,'pitch':150}
    assert ids()==[] and ids(diameter=1200,long_zones=[z(3,40)],spiral_zones=[s(16)])==['D-01'] and ids(diameter=1200,long_zones=[z(4,40)],spiral_zones=[s(16)])==[] and ids(long_zones=[z(14,20)])==['D-02'] and ids(long_zones=[z(15,20)])==[]
    assert ids(long_zones=[z(12,25,0,4500),z(3,16,4500)])==[] and ids(long_zones=[z(12,25,0,4499),z(3,16,4499)])==['D-01','D-02']
    assert ids(cage=4499)==['D-03'] and ids(cage=4500)==[] and ids(cage=2425,levels=[{'gap_below_cage':75}])==[]
    assert ids(spiral_zones=[s(8)])==['D-04'] and ids(spiral_zones=[s(10)])==[] and ids(spiral_zones=[s(12,0,4500),s(8,4500)])==[]
    assert ids({**ok,'spiral_end_turns':'None'})==['D-05']
    assert ids(cover=74)==['D-07'] and ids(cover=75)==[]
    assert ids(long_zones=[z(12,40)])==['D-04'] and ids(long_zones=[z(12,40)],spiral_zones=[s(16)])==[] and ids(long_zones=[z(12,32)])==[]
    assert ids(long_zones=[{**z(12,25),'bundle':2}])==['D-04'] and ids(long_zones=[{**z(12,25),'bundle':2}],spiral_zones=[s(16)])==[]
    w=lambda pitch,n,bar=16,a=0:dict(diameter=1000,long_zones=[z(n,bar)],spiral_zones=[{**s(12),'pitch':pitch}])
    # 40 H16 are 1.02 % of a 1000 pile, 39 are 0.998 %; 16 x 16 = 256
    assert ids(**w(257,40))==['D-08'] and ids(**w(256,40))==[] and ids(**w(257,39))==[]
    assert rules({**one,**w(300,40)},ok)==[('D-08',300,256)]
    v=dict(diameter=1000,long_zones=[z(17,25)],spiral_zones=[{**s(8,0),'pitch':385}]); assert ('D-08',385,384) in rules({**one,**v},ok)
    v=dict(diameter=300,cage=12000,long_zones=[z(2,32)],spiral_zones=[{**s(12),'pitch':301}]); assert ('D-08',301,300) in rules({**one,**v},ok)
    print('spec examples hold')
    total=0;types=0;cap=0;every=0
    for f in sys.argv[1:]:
        d=json.load(open(f,encoding='utf-8')); 
        for c in (d if isinstance(d,list) else d.get('cases') or [d]):
            for t in c['types']:
                r=rules(t,c['preferences']); every+=1; total+=len(r); types+=bool(r)
                if r: print(c.get('name') or c.get('case') or c.get('id') or f[-15:-13],t['mark'],r)
    print(f'{total} warnings on {types} of {every} types')
