import dxf,math,sys,re
for f in sys.argv[1:]:
    e,t,P=dxf.ents(f); print('==',f)
    for k,p,b in e:
        d={}
        for c,v in p: d.setdefault(c,v)
        if b is None and k in('DIMENSION','ARC_DIMENSION'):
            g=lambda c:(float(d[c]),float(d[c+10]))
            if k=='DIMENSION': m=math.dist(g(13),g(14)); x=''
            else:
                m=0;x={c:v for c,v in p if c in(10,20,13,23,14,24,15,25,16,26,17,27,40,41,42,70)}
            print(k,d.get(3),repr(d.get(1)),'meas42',d.get(42),'dist %.4f'%m,'type70',d.get(70),x)
    print('MTEXT:',[ (d2.get(1)) for d2 in (dict(p) for k,p,b in e if b is None and k=='MTEXT' and ('annotation' in dict(p)[8]))])
