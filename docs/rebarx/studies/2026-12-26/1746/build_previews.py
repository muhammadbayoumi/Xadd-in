"""Rebuild the two vector previews from the archived TP1 print on Windows.

This study uses the fixed PDF viewports and marks in case 16 at c9715a48.
Run with Python, pypdf 6.21.4 and reportlab 4.4.10. See README.md.
"""
from pathlib import Path
import re, sys, io, json, math
from pypdf import PdfReader, PdfWriter
from pypdf.generic import NameObject as N, DictionaryObject as D, DecodedStreamObject, ArrayObject, NumberObject
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics as fm
from reportlab.pdfbase.ttfonts import TTFont
case = Path(__file__).resolve().parent / "cases"
if len(sys.argv) != 2:
    raise SystemExit("Usage: python build_previews.py <new folder>")
destination = Path(sys.argv[1])
destination.mkdir(parents=True, exist_ok=False)
output = destination / "1746-section-options.pdf"
src=PdfReader(case/'TP1 - Sheet 2.pdf').pages[0]
facts=json.loads((case/'facts.json').read_text(encoding="utf-8-sig"))
schedule={r[1][-2:]:r for r in facts["bbs"]["rows"]}
assert [schedule[n][4:7] for n in ('05','06','07','08','09','10','11')]==[[15,60,12000],[1,4,4725],[15,60,12000],[1,4,7200],[6,24,12000],[1,4,1025],[14,56,3125]]
assert [schedule[n][2] for n in ('05','06','07','08','09','10','11')]==['H16']*4+['H12']*2+['H20']
assert schedule['11'][8:10]==[700,960]
s=src.get_contents().get_data().decode('ascii')
at=[m.start() for m in re.finditer(r'(?m)^q\n.*? re\nW\* n',s)]+[len(s)]
chunks=[s[a:b].strip() for a,b in zip(at,at[1:])]
assert len(chunks)==11
for j,c in enumerate(chunks):
    assert c.splitlines().count("q")==c.splitlines().count("Q")


def omit(blob,ids):
    parts=list(re.finditer(r'(?ms)^BT\n.*?^ET\n',blob))
    for j in sorted(ids,reverse=True):
        a,b=parts[j].span();blob=blob[:a]+blob[b:]
    return blob
centres=[351.75,219.5,87.25]
pieces={'elev':chunks[1],'main':chunks[2],'head':chunks[3],'toe':chunks[4]}
dots=[]
for i in range(3):
    sec=chunks[5+2*i]
    assert sec.count('BT\n')==5
    pieces['cut'+str(i)]=omit(sec,[0])
    xy=re.findall(r'([0-9.]+) ([0-9.]+) m\n[^\n]+ c\n[^\n]+ c\n[^\n]+ c\n[^\n]+ c\nh\nf\n',sec)
    assert len(xy)==[52,26,13][i]
    dots.append([(float(x)-1.6-336.98,float(y)-centres[i]) for x,y in xy])
# Retain the source's helix, lap, pitch and dimensions. Show the marks at this cut only.
for i in (0,2):
    a=chunks[6+2*i]; cnt=a.count("BT\n")
    pieces['helix'+str(i)]=omit(a,[2]+list(range(4,cnt)))
assert chunks[8].count('BT\n')==4
pieces['ring']=omit(chunks[8],[2,3])
# Each block starts at a leader dot and ends at the next one. Keep the geometry,
# section letters, levels, joint callouts and both cover notes in all options.
elev=pieces['elev']
centers=re.findall(r'(?m)^([\d.]+) ([\d.]+) m\n[^\n]+ c\n[^\n]+ c\n[^\n]+ c\n[^\n]+ c\nh\nf\n[\d.]+ [\d.]+ m\n(?:[\d.]+ [\d.]+ l\n){1,2}S\nBT\n/F1 4.9986 Tf\n1 0 0 1 197.6083 [\d.]+ Tm',elev)
names=['03','01','spiral_top','lap_one','11','04','spiral_middle','lap_two','02','spiral_toe','bottom_cover','cover']
assert len(centers)==len(names)
starts=[elev.index(x+' '+y+' m\n') for x,y in centers]
assert starts==sorted(starts)


def optional(notes):
    text=elev
    for i in reversed(range(10)):
        if names[i] in notes:
            text=text[:starts[i]]+text[starts[i+1]:]
    return text
main_marks={'03','01','04','02'}
pieces['basic']=optional(main_marks|{'spiral_top','spiral_middle','spiral_toe','11'})
pieces['spacing']=optional(main_marks)
assert pieces['basic'].count('197.6083 ')==8
assert pieces['spacing'].count('197.6083 ')==15

# Select only the source forms used by each PDF.


def begin(keys):
    global w, forms
    w=PdfWriter()
    w.pdf_header='%PDF-1.7'
    res=src['/Resources'].clone(w)
    forms=D()
    for key in keys:
        b=pieces[key]
        f=DecodedStreamObject()
        f.set_data(('1 J 1 j\n'+b+'\n').encode('ascii'))
        f.update({N('/Type'):N('/XObject'),N('/Subtype'):N('/Form'),N('/BBox'):ArrayObject(map(NumberObject,(0,0,841,594))),N('/Resources'):res})
        forms[N('/'+key)]=w._add_object(f.flate_encode())

for k,tt in [('R','segoeui'),('M','seguisb'),('B','segoeuib'),('Num','consola')]:
    fm.registerFont(TTFont(k,'C:/Windows/Fonts/'+tt+'.ttf'))
ink='#102838';sub='#365768';teal='#006961';muted='#456170';black='#080e11';thin='#AEC2C7';pale='#EFF6F5'
modes=['Minimal','Standard','Detailed']


def page(width,height):
    global doc,buf,W,H,back
    buf=io.BytesIO()
    W,H=width,height
    doc=canvas.Canvas(buf,pagesize=(mm*W,mm*H),pageCompression=1)
    doc.scale(mm,mm)
    doc.setLineCap(1);doc.setLineJoin(1)
    back=[]


def end(bookmark):
    doc.showPage();doc.save()
    p=PdfReader(io.BytesIO(buf.getvalue())).pages[0]
    p=w.add_page(p)
    p['/Resources'][N('/XObject')]=forms
    content=DecodedStreamObject()
    content.set_data((f'q\n{mm:.8f} 0 0 {mm:.8f} 0 0 cm\n'+''.join(back)+'Q\n').encode('ascii')+p.get_contents().get_data())
    p[N('/Contents')]=w._add_object(content.flate_encode())
    w.add_outline_item(bookmark,len(w.pages)-1)


def place(k,x=0,y=0):
    assert '/'+k in forms
    back.append(f'q 1 0 0 1 {x:.5f} {y:.5f} cm /{k} Do Q\n')


def seg(x1,y1,x2,y2,col=thin,weight=.24):
    doc.setLineWidth(weight);doc.setStrokeColor(HexColor(col));doc.line(x1,y1,x2,y2)


def rect(x,y,dx,dy,col):
    doc.setFillColor(HexColor(col));doc.rect(x,y,dx,dy,stroke=0,fill=1)


def txt(x,y,t,size=4.8,font='R',col=black,align='l',maxw=0):
    doc.setFont(font,size);doc.setFillColor(HexColor(col))
    width=fm.stringWidth(t,font,size)
    if maxw: assert width<=maxw,(t,width,maxw)
    xx=x-{'l':0,'r':width,'c':width/2}[align]
    assert xx>0 and xx+width<W,(t,xx,width)
    doc.drawString(xx,y,t)


def mid(x,y,t,sz=4.8,ft='R',cl=black,mw=0):
    txt(x,y,t,sz,ft,cl,'c',mw)


def note(x,y,t):
    txt(x,y,t,4.35,'M',teal)


def leader(x,y,dx,dy,end,words):
    b=x+58
    seg(x+dx,y+dy,b,y+end,black,.28)
    seg(b,y+end,b+5,y+end,black,.28)
    doc.setFillColor(HexColor(black));doc.circle(x+dx,y+dy,.75,stroke=0,fill=1)
    for j,t in enumerate(words):
        txt(b+6.4,y+end-1.7+((len(words)-1)/2-j)*6.1,t,4.85,'R',black,'l',64)


def cut(x,y,i,mode):
    place('cut'+str(i),x-336.98,y-centres[i])
    if mode:
        if i==0:
            mid(x,y+1.35,'13 × 2H32',5.3,'M')
            mid(x,y-5.55,'+ 13 × 2H32',5.3,'M')
        else: mid(x,y-2.05,['','13 × 2H32','13 H32'][i],5.4,'M')
    if mode==2:
        group=[4,2,1][i]
        pair=dots[i][2*group:3*group]
        anchor=[sum(p[j] for p in pair)/group for j in range(2)]
        leader(x,y,*anchor,36,[['UPPER  (01, 03) · 26 H32','LOWER  (01, 04) · 26 H32'],['(01, 04) · 26 H32'],['(02) · 13 H32']][i])
        leader(x,y,[39.2,39.2,39][i],0,0,[[ '(05, 06) · H16 @150'],['(07, 08) · H16 @150'],['(09, 10) · H12 @150']][i])
        a=-math.radians(34.6153846)
        leader(x,y,34*math.cos(a),34*math.sin(a),-38,['(11) · H20 @2000'])


def spiral(x,y,i):
    origX,origY=(467.77,92.925) if i==2 else (468.02,362.625)
    place('helix'+str(2 if i==2 else 0),x-origX,y-origY)
    ms=[['05','06'],['07','08'],['09','10']][i]
    mid(x,y+49,'SPIRAL '+', '.join(ms)+'   1:10',6.75,'M')
    for j,n in enumerate(ms):
        row=schedule[n]
        mid(x,y-39-j*6.3,f'({n}) · {row[4]} {row[2]} · L = {row[6]:,}',5.0)
    if i!=1:mid(x,y-51.6,'+1.5 TURNS AT '+('TOP' if i==0 else 'TOE'),5.0)


def ring(x,y):
    place('ring',x-463.02,y-218.275)
    mid(x,y+49,'RING 11   1:10',6.75,'M')
    mid(x,y-52.5,'(11) · 14 H20 @2000 · L = 3,125',5.0)
    mid(x,y-58.8,'LAST 825 AT TOE',5.0)


def row(xs,y,i,mode):
    cut(xs[0],y,i,mode)
    spiral(xs[1],y,i)
    ring(xs[2],y)

# Approved section reference, including the comparison and three full sheets.
begin(['elev','main','head','toe','cut0','cut1','cut2','helix0','helix2','ring'])
page(594,420)
txt(9,406.2,'RebarX',8.6,'B',teal)
txt(47,406.5,'TP1   /   Section annotations at the lap',6.6,'M',ink)
txt(585,406.8,'CASE 16     /     A2     /     1:10     /     mm      •      DESIGN PREVIEW      01 / 04',4.45,'M',sub,'r')
seg(9,402.3,585,402.3,ink,.55)
for border in (271.9,141.45,11):
    seg(9,border,585,border,thin if border>11 else ink,.27 if border>11 else .45)
for x in (100,303,440):
    seg(x,11,x,402.3)
for mode,y in enumerate((340.25,209.8,79.35)):
    row((171,369,510),y,0,mode)
    t=mode+1
    rect(10,y+22,13,1.15,teal)
    txt(10,y+10,f'0{t}',7.6,'Num',teal)
    txt(10,y-3,modes[mode],10,'B',ink)
    desc=[('Section dimensions','and lap identification'),('Add the bar count','for each lapped cage'),('Add bar marks, spiral','and ring spacing')][mode]
    for j,t in enumerate(desc):txt(10,y-16-7*j,t,5.1,'R',sub)
txt(9,4.4,'TP1   /   ONE CUT, THREE OPTIONS',4.25,'M',teal)
txt(585,4.4,'Quantities are per pile. Repeated details reference the same bars.    ·    Main bars are shown beside the elevation on sheets 02–04.',4.4,'R',ink,'r')
end('01   /   A–A comparison')
for m in range(3):
    page(841,594)
    for k in ['main','elev','head','toe']:place(k)
    x0=275
    for a,b,c,d in [(9,9,832,9),(832,9,832,585),(832,585,9,585),(9,585,9,9)]:
        seg(a,b,c,d,ink,.45)
    seg(273,9,273,585,ink,.35)
    seg(641,418,641,585,thin,.35)
    seg(273,418,832,418,ink,.4)
    for v in (487,649):seg(v,20,v,418)
    for v in (285.5,153):seg(273,v,832,v)
    for i,y in enumerate((355.4,222.9,90.4)):
        row((353,565,733),y,i,m)
    seg(273,20.5,832,20.5,ink,.35)
    txt(281,13.3,'TP1    /    SECTIONS & BENDING DETAILS',4.7,'M',teal)
    txt(824,13.3,'Quantities are per pile. Ring 11 is shown at each section. The total remains 14 rings per pile.',4.6,'R',ink,'r')
    txt(652,566.5,'RebarX',10,'B',teal)
    txt(820,567,'CASE 16   /   TP1',5.4,'M',ink,'r')
    seg(652,558.5,820,558.5,teal,.55)
    txt(652,538,modes[m],13,'B',ink)
    txt(652,527,'Section annotation preview',6.15,'R',sub)
    seg(652,519,820,519)
    for j,(name,value) in enumerate([('Pile diameter','Ø1000'),('Cover to spiral','100 mm'),('Cage length','24,900 mm'),('Section scale','1:10')]):
        y=507-12*j
        txt(652,y,name,5.35,'R',sub);txt(820,y,value,5.35,'M',ink,'r')
    seg(652,463,820,463)
    txt(652,451,'Main bars follow the elevation at left.',5.0,'R',ink)
    txt(652,443,'Spiral and ring details follow each cut.',5.0,'R',ink)
    txt(652,429,'A1    /    DIMENSIONS IN mm    /    PREVIEW',4.6,'M',teal)
    txt(820,429,'0'+str(m+2)+' / 04',5.05,'M',ink,'r')
    end(f'0{m+2}   /   TP1   /   {modes[m]}')
w.add_metadata({'/Title':'RebarX 1746 | TP1 section options and bending details','/Subject':'Case 16 | Section, spiral and ring in each row. Preview for discussion.','/Author':'RebarX'})
with output.open('wb') as fd:w.write(fd)
print('Saved',output,output.stat().st_size)

# Draft elevation annotations for the next discussion.
begin(['main','basic','spacing','elev'])
output = destination / "1746-elevation-options.pdf"
page(841,594)
txt(10,579.5,'RebarX',9.4,'B',teal)
txt(55,579.8,'TP1    /    Elevation & main bars',7.4,'M',ink)
txt(831,580,'CASE 16     /     A1     /     NTS     /     mm     •     OPTIONS FOR DISCUSSION',5.35,'M',sub,'r')
seg(10,575.5,831,575.5,ink,.55)
dx=(831-10)/3
for m,key in enumerate(['basic','spacing','elev']):
    left=10+m*dx
    if m:seg(left,14,left,575.5)
    rect(left,553.5,dx,.22,thin)
    txt(left+6,561,'0'+str(m+1),7,'Num',teal)
    txt(left+19,560.8,modes[m],8.0,'B',ink)
    txt(left+dx-6,561.6,['Levels, cuts, laps and covers','Add spiral and ring spacing','Add main bar marks and counts'][m],5.35,'M',sub,'r')
    place('main',left+1,-10.0)
    place(key,left+1,-10.0)
seg(10,6,831,6,ink,.45)
end('TP1   /   Elevation options')
w.add_metadata({'/Title':'RebarX 1746 | TP1 elevation options','/Subject':'Comparison of three proposed elevation annotation levels. No selection yet.','/Author':'RebarX'})
with output.open('wb') as fd:w.write(fd)
print('Saved',output,output.stat().st_size)
