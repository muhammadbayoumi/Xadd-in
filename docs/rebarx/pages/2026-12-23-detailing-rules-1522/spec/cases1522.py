"""The detailing checks of #1522 part a on each printed case, read from its workbook. usage: python -P -X utf8 cases1522.py <checkout>"""
import glob,math,os,sys
from openpyxl import load_workbook
def tables(p):
    out={}
    for ws in load_workbook(p,data_only=True):
        for t in ws.tables.values():
            r=[[c.value for c in x] for x in ws[t.ref]]; out[t.name[7:]]=[{k:v for k,v in zip(r[0],x) if v is not None} for x in r[1:] if any(v is not None for v in x)]
    return out
def zones(rows,mark):
    a=0; out=[]
    for z in sorted((z for z in rows if z.get('Type')==mark),key=lambda z:z['No.']): out.append((a,a+z['Length'],z)); a+=z['Length']
    return out
def rules(t):
    s=t['Settings'][0]
    for ty in t['PileTypes']:
        m,D,cage=ty['Type'],ty['Diameter'],ty['Cage length']; cover=ty.get('Cover',s.get('Cover',75)); bc=ty.get('Bottom cover',s.get('Bottom cover',75)); Ag=D*D
        L,S=zones(t['LongitudinalZones'],m),zones(t['SpiralZones'],m); shafts=[(p['Cut-off']-p['Toe'])*1000 for p in t['Piles'] if p['Type']==m and 'Toe' in p and 'Cut-off' in p]
        top=max(3000,3*D); top=min(top,max(shafts)-bc) if shafts else top; f=[]
        Lt=[z for z in L if z[0]<top-1e-6]; St=[z for z in S if z[0]<top-1e-6]
        n=min(z['Count'] for *_,z in Lt); share=min(100*z['Count']*z['Bar']**2/Ag for *_,z in Lt)
        if n<4: f.append(('D-01',f'{n} bars / 4'))
        if share<0.25-1e-9: f.append(('D-02',f'{share:.3f} % / 0.25 %'))
        reach=min(cage,L[-1][1])
        if cage<top-1e-6: f.append(('D-03',f'cage {cage:,.0f} / {top:,.0f}'))
        st=lambda A,B:[(max(a,c),min(b,d),x,y) for a,b,x in A for c,d,y in B if min(b,d)-max(a,c)>1e-6]
        w=[(x['Bar'],13 if y['Bar']>=36 or y.get('Bars per bundle',1)>=2 else 10,a,b) for a,b,x,y in st(St,Lt)]; bad=[q for q in w if q[0]<q[1]]
        if bad: f.append(('D-04',f'H{min(bad)[0]} / {min(bad)[1]} mm at {min(bad)[2]:,.0f}-{min(bad)[3]:,.0f}'))
        if s.get('Spiral end turns')=='None': f.append(('D-05','0 / 1'))
        if cover<75: f.append(('D-07',f'{cover} / 75'))
        for a,b,x,y in st(S,L):
            sh=100*y['Count']*y['Bar']**2/Ag; lim=min(16*y['Bar'],48*x['Bar'],D)
            if sh>1+1e-9 and x['Pitch']>lim+1e-9: f.append(('D-08',f"{x['Pitch']} / {lim}"))
        yield m,D,cage,top,share,max(100*z['Count']*z['Bar']**2/Ag for *_,z in L),reach,s.get('Spiral end turns'),cover,f
n=0; tot={}
for p in sorted(glob.glob(sys.argv[1]+'/docs/rebarx/cases/*/*.xlsx')):
    for r in rules(tables(p)):
        n+=1; print(os.path.basename(p)[:-5],*r[:3],f'top {r[3]:,.0f} least {r[4]:.2f} % most {r[5]:.2f} % reach {r[6]:,.0f} cover {r[8]}',r[9] or '-')
        for k,_ in r[9]: tot[k]=tot.get(k,0)+1
print(n,'types',tot)
