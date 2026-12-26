import dxf,pymupdf,sys,collections,re
for n in sys.argv[1:]:
    e,_,_=dxf.ents(n+'.dxf'); T=[]
    for k,p,b in e:
        d={}
        for c,v in p:d.setdefault(c,v)
        if b is None and k in('MTEXT','DIMENSION','ARC_DIMENSION'): T+=d[1].split('\\P')
    pg=pymupdf.open(n+'.pdf')[0]
    w=collections.Counter(re.sub(r'\s','',pg.get_text())); w2=collections.Counter(re.sub(r'\s','',''.join(T)))
    sp=[''.join(s['text'] for s in l['spans']).strip() for b in pg.get_text('dict')['blocks'] for l in b.get('lines',[])]
    A,B=collections.Counter(re.sub(r'\s+',' ',x.strip()) for x in sp),collections.Counter(re.sub(r'\s+',' ',x.strip()) for x in T)
    print(n,'chars only PDF',dict(w-w2),'only CAD',dict(w2-w),'| lines only PDF',list((A-B))[:6],'only CAD',list((B-A))[:6])
