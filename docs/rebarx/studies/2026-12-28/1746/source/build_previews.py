from pathlib import Path
from lxml import etree as ET
from math import *
import io,json,sys,re,html
from contextlib import contextmanager
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics as fm
from reportlab.pdfbase.ttfonts import TTFont
from pypdf import PdfReader,PdfWriter
from pypdf.generic import NameObject as N,DictionaryObject as DD,TextStringObject as SS, ArrayObject as AA,FloatObject as FF,NumberObject as NN
workspace=Path(__file__).resolve().parent
out=Path(sys.argv[1]).resolve()
tmp=out/'scratch'
tmp.mkdir(exist_ok=True,parents=True)
case=workspace/'render';dense=workspace/'dense'
s=ET.parse(str(case/'TP1 - Sheet 2.svg')).getroot()
d=ET.parse(str(dense/'P1 - Sheet 2.svg')).getroot()
bb={r[1][-2:]:r for r in json.loads((case/'facts.json').read_text(encoding='utf-8-sig'))['bbs']['rows']}
assert [b[4] for b in bb.values()]==[52,13,30,1,1,6,1,14]
assert [b[6] for b in bb.values()]==[12000,5400,12000,4725,7200,12000,1025,3125]
assert len(s[3])==494 and len(s[5])==19 and len(d[3])==821
for k,f in [('r','segoeui'),('b','segoeuib'),('m','seguisb'),('c','consola')]:fm.registerFont(TTFont(k,'C:/Windows/Fonts/'+f+'.ttf'))
ink='#102D40';soft='#405D70';dim='#365365';faint='#AFC3CE';fog='#E9F3F6';paper='#FFFFFF';steel='#006969';back='#56908E';copper='#B64011';cback='#C7714F';black='#101A20'
options={'levels':'Cap, cut-off and toe levels','diam':'Pile diameter','zones':'Zone lengths','sections':'Section markers','refs':'Head and toe references','cover':'Side and bottom cover','laps':'Lap lengths and top levels','joints':'Cage joint labels','subset':'Partial lap count','spiral':'Spiral marks and pitch','turns':'Closing turns','ring':'Ring marks and spacing','last':'Final non-uniform spacing','starts':'Ring and spiral start levels','long':'Main bar callouts on the right','bundles':'Bundle count on the right','left':'Longitudinal bar detail on the left','leftlaps':'Laps beside bar lengths'}
detailed=set(options)
standard=detailed-{'long','bundles'}
minimal=standard-{'spiral','turns','ring','last','starts'}
custom=standard-{'refs','starts','turns'}|{'long'}
profiles=dict(Minimal=minimal,Standard=standard,Detailed=detailed,Custom=custom)
styles={'Minimal':'Levels, dimensions, laps and covers','Standard':'Add spiral and ring spacing','Detailed':'Add main bar callouts','Custom':'Choose individual annotations'}
sv=[];pages=[];depth=0
def begin(title,w=420,h=594,project='TP1'):
 global buf,c,sv,W,H,pageidx,curr
 curr=title;pageidx=len(pages)+1;sv=[];W=w;H=h
 buf=io.BytesIO();c=canvas.Canvas(buf,pagesize=(W*mm,H*mm),pageCompression=1)
 c.scale(mm,mm);c.setLineCap(1);c.setLineJoin(1)
 label(10,13,'RebarX',9,'b',steel)
 line(47,6.3,47,14,faint,.38)
 label(53,12.8,title,7.55,'m')
 label(W-10,12,project+'    /    MAIN  723e5d275    /    '+('A1' if W>700 else 'A2')+'    /    NTS    /    0'+str(pageidx)+' OF 07',4.7,'m',soft,'end')
 line(10,18,W-10,18,ink,.47)
def finish(note,tail='ELEVATION   /   FOR DISCUSSION'):
 assert depth==0
 line(10,H-15,W-10,H-15,ink,.4)
 label(10,H-7,note,4.55,'m',soft)
 label(W-10,H-7,tail,4.5,'b',steel,'end')
 c.showPage();c.save()
 pages.append((buf.getvalue(),curr))
 svg=f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}mm" height="{H}mm" fill="none" stroke-linecap="round" stroke-linejoin="round" xml:space="preserve" font-family="Segoe UI,Arial,sans-serif"><rect width="{W}" height="{H}" fill="white"/>'+''.join(sv)+'</svg>'
 (tmp/f'page{pageidx}.svg').write_text(svg,'utf-8')
def label(x,y,t,size=4.65,font='r',col=ink,align='start',angle=0,mx=None):
 width=fm.stringWidth(t,font,size)
 if mx:assert width<=mx,(t,width,mx)
 xo={'start':0,'middle':-.5,'end':-1}[align]*width
 if angle==0: assert x+xo>1 and x+xo+width<W and y>1 and y<H,(x,y,t)
 c.saveState();c.translate(x,H-y);c.rotate(-angle);c.setFillColor(HexColor(col));c.setFont(font,size);c.drawString(xo,0,t);c.restoreState()
 weight={'b':700,'m':600,'r':400,'c':400}[font]
 family=' font-family="Consolas,monospace"' if font=='c' else ''
 sv.append(f'<text x="{x}" y="{y}" text-anchor="{align}" font-size="{size}"{family} font-weight="{weight}" transform="rotate({angle} {x} {y})" fill="{col}" textLength="{width:.3f}" lengthAdjust="spacingAndGlyphs">{html.escape(t)}</text>')
def mid(x,y,t,*p):label(x,y,t,*p,align='middle')
def path(seq,col=ink,width=.26,fill=None,dash=None,alpha=1):
 h=c.beginPath();s=[]
 for k,pt in seq:
  nums=[]
  for x,y in pt:nums.extend([x,H-y])
  if k=='M':h.moveTo(*nums)
  if k=='L':h.lineTo(*nums)
  if k=='C':h.curveTo(*nums)
  if k=='Z':h.close()
  s.append(k+' '.join(f'{v:.4f}' for p in pt for v in p))
 if col:c.setStrokeColor(HexColor(col));c.setLineWidth(width)
 if fill:c.setFillColor(HexColor(fill),alpha=alpha)
 ds=''
 if dash:
  c.setDash(dash,0);ds=' stroke-dasharray="'+' '.join(map(str,dash))+'"'
 c.drawPath(h,stroke=int(bool(col)),fill=int(bool(fill)))
 if dash:c.setDash()
 sv.append(f'<path d="{"".join(s)}" stroke="{col or "none"}" stroke-width="{width}" fill="{fill or "none"}"{ds}/>')
def poly(coords,col=ink,width=.25,dash=None):path([('M' if i==0 else 'L',[p]) for i,p in enumerate(coords)],col,width,dash=dash)
def line(x,y,x1,y1,col=ink,width=.25,dash=None):poly([(x,y),(x1,y1)],col,width,dash)
def box(x,y,w,h,col):path([('M',[(x,y)]),('L',[(x+w,y)]),('L',[(x+w,y+h)]),('L',[(x,y+h)]),('Z',[])],None,0,col)
def dot(x,y,r,col):
 c.setFillColor(HexColor(col));c.circle(x,H-y,r,fill=1,stroke=0);sv.append(f'<circle cx="{x}" cy="{y}" r="{r}" fill="{col}"/>')
@contextmanager
def layer(k):
 global depth
 depth+=1
 if pageidx==6:c._code.append('/OC /V'+k+' BDC')
 sv.append(f'<g data-show="{k}">')
 yield
 sv.append('</g>')
 if pageidx==6:c._code.append('EMC')
 depth-=1

def append_el(el,dx,dy,z=1,shade=None):
 a=el.attrib
 if 'd' in a:
  steps=[]
  for k,pts in re.findall(r'([MLCZ])([^MLCZ]*)',a['d']):
   xy=list(map(float,pts.split()))
   steps.append((k,[(x*z+dx,y*z+dy) for x,y in zip(xy[::2],xy[1::2])]))
  fill=None
  if a.get('fill'):fill=paper if 'paper' in a['fill'] else ('#ADB3B6' if 'fill-opacity' in a else (shade or black))
  if 'fill-opacity' in a:
   fill=black;c.saveState();c.setFillAlpha(float(a['fill-opacity']))
  path(steps,(shade or black) if 'stroke' in a else None,float(a.get('stroke-width',0))*z,fill,[float(x)*z for x in a['stroke-dasharray'].split()] if a.get('stroke-dasharray') else None,float(a.get('fill-opacity',1)))
  if 'fill-opacity' in a:
   c.restoreState();sv[-1]=sv[-1].replace('<path ',f'<path fill-opacity="{a["fill-opacity"]}" ')
 elif el.text:
  label(float(a['x'])*z+dx,float(a['y'])*z+dy,el.text,float(a['font-size'])*z,'r',shade or black,angle=-90 if 'transform' in a else 0)
def rings(root):
 return [float(t.get('d').split('L')[0].split(' ')[1]) for t in root[3] if 'drawing-ring' in t.get('stroke','')]
ry=rings(s);rd=rings(d)
assert len(ry)==14 and len(rd)==135
gaps=lambda ys,n:[(b-a)*n for a,b in zip(ys,ys[1:])]
tp=gaps(ry,25000/(564-86.334))
dr=gaps(rd,9000/(559.021-110.945))
assert max(abs(a-b) for a,b in zip(tp,[2000]*12+[825]))<.06
assert [round(i) for i in dr]==[74,51]+[74,74,52]*44
assert [t.text for t in d[3] if (t.text or '').startswith("LAST")]==['LAST 51']+['LAST 52']*44
assert len([t for t in d[3] if (t.text or '').startswith('(04) · 3 H20 @74')])==45
assert [round((float(t.get('d').split('L')[1].split()[1])-float(t.get('d').split('L')[0].split()[1]))*25000/(564-86.334)) for t in s[5][:5]]==[12000,12000,5400,12000,12000]
(tmp/'verification.json').write_text(json.dumps(dict(tp1_ring_spacings=tp,p1_ring_spacings=dr,stock=[12000,12000,5400,12000,12000],flags=len(options)),indent=2))
@contextmanager
def show(k,active):
 if k in active or pageidx==6:
  with layer(k):yield True
 else:yield False
def drawing(mode,dx=0,dy=0,z=1):
 a=s[3];bars=s[5]
 if mode=='main':
  for t in list(a)+list(bars):append_el(t,dx,dy,z)
  return
 active=profiles[mode]
 def draw(j,m=0,col=None):
  for el in a[j:(m or j+1)]:append_el(el,dx,dy,z,col)
 def at(x,y,t,size=5,font='r',col=black,**kw):label(dx+x*z,dy+y*z,t,size*z,font,col,**kw)
 def group(k,*ranges,col=None):
  with show(k,active) as yes:
   if yes:
    for lo,hi in ranges:draw(lo,hi,col)
 draw(0,368)
 with show('left',active) as on:
  if on:
   for j in [0,1,2,3,4,5,6,7,12,13,16,17,18]:append_el(bars[j],dx,dy,z)
   with show('leftlaps',active) as laps:
    if laps:
     for j in [8,9,10,11,14,15]:append_el(bars[j],dx,dy,z)
 group('sections',(368,374),(416,422))
 group('levels',(374,383),(480,482))
 group('refs',(488,494))
 group('diam',(482,488))
 group('cover',(469,472),(475,479))
 with show('zones',active) as on:
  if on:
   for j in range(383,416):
    if j in (388,394,400,406,412):
     t=a[j];cx=float(t.get('x'));cy=float(t.get('y'))-float(t.get('textLength'))/2
     if j==400:cy=239
     if j==406:cy=502
     if j==394:cy=535
     if j==388:cy=211
     at(cx,cy,{388:'SPIRAL',394:'SPIRAL',400:'MAIN BARS',406:'MAIN BARS',412:'RINGS'}[j],4.45,'m',soft,angle=-90,align='middle')
    else:draw(j,j+1)
 with show('laps',active) as on:
  if on:
   draw(433,437);draw(450,453);draw(454)
   group('joints',(437,438),(455,456))
   group('subset',(453,454))
 group('long',(425,428),(442,445),(456,459),col=ink)
 group('bundles',(472,475),col=ink)
 with show('ring',active) as on:
  if on:
   draw(422,425,steel);draw(438,441,steel);draw(459,461,steel)
   at(197.608,510.183,'(08) · 3 H20 @2000',4.999,'r',steel)
   group('last',(462,463),col=copper)
   group('starts',(441,442),(463,464),col=steel)
 with show('spiral',active) as on:
  if on:
   draw(428,432,steel);draw(445,449,steel);draw(464,467,steel)
   group('turns',(432,433),(468,469),col=steel)
   group('starts',(449,450),(467,468),col=steel)
 draw(479)
def intro():
 begin('Elevation options   /   Same pile, different callouts',841)
 for i,m in enumerate(['Minimal','Standard','Detailed']):
  left=11+275*i
  if i:line(left-5,21,left-5,577,faint,.32)
  label(left+1,30,f'0{i+1}',6.8,'c',steel)
  label(left+16,30,m,7.5,'b')
  label(left+262,30,styles[m],5.4,'m',soft,'end')
  line(left+1,34,left+263,34,faint,.28)
  drawing(m,dx=left+3,dy=9,z=.977)
 finish('The main bars at left, section cuts and reinforcement geometry are identical. Teal identifies spiral and ring information. Orange marks the final 825 mm gap.')
def sidebar(mode):
 x=272;right=408;end=572
 line(x-9,23,x-9,end,faint,.37)
 ismain=mode=='main'
 act=detailed if ismain else profiles[mode]
 label(x,36,'CURRENT EXPORT' if ismain else 'DISPLAY OPTIONS',5.25,'b',soft)
 label(x,52,'Main' if ismain else mode,10.5,'b',ink)
 label(x,63,'Original callouts from sheet 2' if ismain else styles[mode],5.6,'m',steel)
 line(x,70,right,70,faint,.39)
 label(x,83,'INCLUDED ON THIS VIEW',5,'b',soft)
 label(right,83,'ON',4.85,'b',soft,'end')
 y=96
 for i,(k,txt) in enumerate(options.items()):
  if i in (6,9,14,16):
   line(x,y-5,right,y-5,faint,.29);y+=5
  label(x,y,txt,5.2,'m',ink)
  dot(right-4,y-1.8,2.1,'#D5E1E6')
  with show(k,act) as on:
   if on:
    dot(right-4,y-1.8,2.1,steel)
    poly([(right-4.92,y-1.8),(right-4.23,y-1.15),(right-3.08,y-2.49)],paper,.49)
  y+=11.6
 line(x,325,right,325,ink,.42)
 label(x,339,'RING SPACING CHECK    /    TP1',5.35,'b',soft)
 label(x,352,'Last three rings at the toe',6.1,'m')
 label(x,362,'Actual positions from the main export',4.8,'r',soft)
 y0=380;cx=313;scale=.050
 vals=[y0+(v-ry[-3])*scale*25000/(564-86.334) for v in ry[-3:]]
 hw=25
 box(cx-hw,y0-9,2*hw,vals[-1]-y0+14,fog)
 for j in (-1,1):line(cx+hw*j,y0-9,cx+hw*j,vals[-1]+5,dim,.42)
 line(cx-hw,vals[-1]+5,cx+hw,vals[-1]+5,dim,.42)
 for j,yy in enumerate(vals):
  line(cx-17.5,yy,cx+17.5,yy,steel,1.15)
  label(cx-hw-2.1,yy+1.5,str(j+12),4.3,'c',soft,'end')
  line(cx+18.5,yy,cx+41,yy,faint,.3)
  line(cx+36.5,yy+1.4,cx+39.3,yy-1.4,dim,.4)
  if j:
   line(cx+37.9,vals[j-1],cx+37.9,yy,dim,.35)
   label(cx+42,(yy+vals[j-1])/2+1.7,'2,000 mm' if j==1 else '825 mm',6.0,'b',ink if j==1 else copper)
 label(x,541,'14 H20 rings per pile',5.65,'b',ink)
 label(x,552,'12 gaps at 2,000 mm and 1 gap at 825 mm.',5,'m',soft)
 label(x,563,'Spacing is measured along the pile axis.',4.85,'r',soft)
def portrait(mode):
 begin(('Current main' if mode=='main' else mode)+'   /   Elevation and main bars')
 drawing(mode,dx=0,dy=-2)
 sidebar(mode)
 finish('Dimensions in mm. Levels in m. The spacing check at right is for review only.','TP1    /    ELEVATION STUDY')
def densepage():
 begin('Repeated ring zones   /   One exception, then one pattern',594,420,'P1')
 a=d[3];m=d[5]
 z=.646
 for n in range(2):
  left=8+179*n
  label(left+4,30,'Current main' if not n else 'Proposed grouping',6.7,'b',ink)
  label(left+164,30,'45 labels' if not n else '2 labels',5.4,'b',steel,'end')
  line(left+4,34,left+165,34,faint,.29)
  if n:line(left-2,22,left-2,402,faint,.34)
  dx=left+2;dy=18
  def tx(u):return u*z+dx
  def ty(v):return v*z+dy
  if n==0:
   for t in list(a)+list(m):append_el(t,dx,dy,z)
  else:
   for t in m:append_el(t,dx,dy,z)
   for j,t in enumerate(a):
    if j<293 or j in [563,564,565,609,610] or 687<=j<=689 or 702<=j<=706 or 783<=j<=785 or j>=803:
     append_el(t,dx,dy,z)
   for top,btm,descr in [(110.945,120.903,'200'),(120.903,559.021,'44 × 200 = 8800')]:
    line(tx(79.655),ty(top),tx(79.655),ty(btm),black,.2)
    for val in [top,btm]:line(tx(78.597),ty(val-1.059),tx(80.713),ty(val+1.059),black,.22)
    if top<120:
     label(tx(77),ty(117.8),descr,2.7,'m',soft,'end')
    else:
     label(tx(76),ty(330),descr,3.4,'m',soft,'middle',-90)
   for j,(y,dy2,col,lines) in enumerate([(rd[2],140,copper,['ZONE 01','(04) · 3 H20 @74','LAST 51']),(rd[39],236,steel,['ZONES 02–45','3 H20 PER ZONE','(04) · @74','LAST 52 EACH'])]):
    ux=tx(161.08);uy=ty(y);ex=tx(177.425);ey=ty(dy2)
    poly([(ux,uy),(tx(173),ey),(ex-1,ey)],col,.28)
    dot(ux,uy,.53,col)
    for row,txt in enumerate(lines):label(ex,ey+1+row*5.7,txt,3.95,'b' if not row else 'm',col)
 line(366,22,366,402,faint,.35)
 x=377;rx=582
 label(x,36,'RING 04    /    135 H20 PER PILE',5.2,'b',soft)
 label(x,54,'45 zones. Two label groups.',9.1,'b')
 label(x,68,'The first zone has a different final gap.',5.75,'m',soft)
 label(x,78,'The next 44 zones share the same spacing.',5.75,'m',soft)
 line(x,89,rx,89,ink,.42)
 label(x,103,'ZONE',4.75,'b',soft)
 label(x+48,103,'QTY / ZONE',4.75,'b',soft)
 label(x+100,103,'PITCH',4.75,'b',soft)
 label(x+155,103,'LAST',4.75,'b',soft)
 for i,(txt,gap,col) in enumerate([('01','51 mm',copper),('02–45','52 mm',steel)]):
  y=119+i*18
  for v,xx in [(txt,x),('3 H20',x+48),('74 mm',x+100),(gap,x+155)]:
   label(xx,y,v,6.0,'m',col)
 line(x,147,rx,147,faint,.36)
 label(x,163,'FINAL GAP WITHIN EACH ZONE',5.0,'b',soft)
 for j,(title,step,col) in enumerate([('Zone 01',51,copper),('Each of zones 02–45',52,steel)]):
  y=203+69*j
  label(x,y-23,title,5.6,'b',col)
  xx=x+5
  for k,val in enumerate([74,step]):
   u=xx+val*1.43
   line(xx,y,u,y,soft,.35)
   for v in [xx,u]:
    line(v,y-8,v,y+8,col,1.35)
    dot(v,y,1.9,col)
   mid((xx+u)/2,y-4,str(val)+' mm',5.55,'b',ink if not k else col)
   xx=u
  label(x,y+19,'3 rings    /    2 centreline intervals' if not j else 'Each zone repeats the same 3-ring layout.',4.85,'m',soft)
 line(x,304,rx,304,faint,.35)
 label(x,321,'PROPOSED RULE',5.25,'b',soft)
 for j,txt in enumerate(['Combine adjacent zones only when the mark, size,','quantity, spacing and final gap all agree. Keep each','different final gap on a separate line.']):
  label(x,337+11*j,txt,5.9,'m')
 label(x,384,'All 135 rings stay in their original positions.',5.8,'b',steel)
 finish('P1    /    45-repeated input from the #1746 study. The original export at left retains its full set of labels.','GROUPING PROPOSAL')
intro()
for m in ('main','Minimal','Standard','Detailed','Custom'):portrait(m)
densepage()
w=PdfWriter();w.pdf_header='%PDF-1.7'
for idx,(buf,title) in enumerate(pages,1):
 p=w.add_page(PdfReader(io.BytesIO(buf)).pages[0])
 w.add_outline_item(f'{idx:02d}    {title}',idx-1)
 if idx!=6:continue
 opts=DD();on=AA();off=AA();alllayers=AA()
 for k,caption in options.items():
  obj=w._add_object(DD({N('/Type'):N('/OCG'),N('/Name'):SS(caption)}))
  opts[N('/V'+k)]=obj
  alllayers.append(obj)
  (on if k in custom else off).append(obj)
 p['/Resources'][N('/Properties')]=opts
 w._root_object[N('/OCProperties')]=DD({N('/OCGs'):alllayers,N('/D'):DD({N('/Name'):SS('06  Custom'),N('/Order'):alllayers,N('/BaseState'):N('/ON'),N('/OFF'):off,N('/ON'):on})})
w.add_metadata({'/Title':'RebarX | Elevation options and repeated ring zones','/Author':'RebarX drawing study','/Subject':'TP1 and P1 | 723e5d275 | Elevation review'})
with (out/'elevation-options.pdf').open('wb') as f:w.write(f)
print('Pages',len(pages),'layers',len(alllayers))

preview=(workspace/'custom.html.in').read_text('utf-8')
for token,n in (('__BASE__',2), ('__CUSTOM__',6)):
 preview=preview.replace(token,(tmp/f'page{n}.svg').read_text('utf-8'))
(out/'elevation-custom.html').write_bytes(preview.encode('utf-8'))

# Compare identical cage geometry. Only the ring labelling convention varies.
pages.clear()
a=d[3]
assert a[689].text=='(01) · 12 H25'
assert a[705].text=='+1.5 TURNS'
centres=[round((y-110.945)*9000/(559.021-110.945)) for y in rd]
assert centres==[75,149,200]+[n*200+delta for n in range(1,45) for delta in (74,148,200)]
assert len(set(centres))==135
gapsets=[centres[i+2]-centres[i+1] for i in range(0,135,3)]
assert gapsets==[51]+[52]*44
names=['One label per zone','Group matching zones','Use a ring table']
numbers=['45 leaders','2 leaders','1 leader + 2 rows']
description=['Each zone repeats its own quantity, pitch and final gap.',
             'Keep zone 01 separate. Label the other 44 zones once.',
             'Show the mark on the cage. Read the spacing in the table.']
def header(n):
 global c,buf,H,W,sv
 H,W=594,841
 sv=[]
 buf=io.BytesIO();c=canvas.Canvas(buf,pagesize=(W*mm,H*mm),pageCompression=1)
 c.scale(mm,mm);c.setLineCap(1);c.setLineJoin(1)
 label(15,20,'RebarX',10.2,'b',steel)
 line(57,11,57,21,faint,.42)
 label(65,20,'Elevation   /   Repeated ring zones' if n==1 else 'Elevation   /   Ring spacing at the cut-off',10,'m')
 label(826,19,'P1     /     RING 04     /     135 H20     /     45 ZONES     /     0'+str(n)+' OF 02',5.9,'b',soft,'end')
 line(15,29,826,29,ink,.55)
 for k in range(3):
  left=16+274*k
  if k:line(left-6,36,left-6,563 if n==1 else 328,faint,.31)
  label(left,46,'ABC'[k],9.5,'b',steel)
  label(left+14,46,names[k],8.25,'b',ink)
  label(left+258,46,numbers[k],6.2,'b',steel,'end')
  label(left,58,description[k],5.45,'m',soft)
  line(left,65,left+258,65,faint,.35)
def footer(n):
 line(15,571,826,571,ink,.44)
 label(15,584,'#1746    /    P1    /    Standard elevation study    /    Geometry from 723e5d275    /    Dimensions in mm    /    Levels in m    /    NTS',5.2,'m',soft)
 label(826,584,'DESIGN REVIEW    /    0'+str(n),5.4,'b',steel,'end')
 c.showPage();c.save()
 pages.append((buf.getvalue(),'Three labelling options' if n==1 else 'Zone boundaries and actual spacing'))
def bandtable(x,y,z):
 def txt(xx,yy,caption,col=ink,font='m',size=4.28):
  label(x+xx*z,y+yy*z,caption,size*z,font,col)
 txt(0,0,'RING (04)   /   H20',steel,'b',4.85)
 line(x,y+3*z,x+92*z,y+3*z,ink,.33*z)
 for j,(vals,clr) in enumerate([(('ZONE','QTY¹','PITCH','LAST¹'),soft),(('01','3','74','51'),copper),(('02-45','3','74','52'),steel)]):
  for xx,v in zip([0,25,47,70],vals):
   txt(xx,10+j*9,v,clr,'b' if j==0 or xx==70 else 'm')
  line(x,y+(13+j*9)*z,x+92*z,y+(13+j*9)*z,faint,.23*z)
 txt(0,38,'¹ Quantity and last gap per zone.',soft,'r',4.1)
 txt(0,46,'45 × 3 = 135 rings per pile',ink,'m',4.16)
def panel(k,zoom=False):
 left=16+274*k
 z=1.135 if zoom else .89
 dx=left-(52*z if zoom else 1)
 dy=74-92*z if zoom else 45
 tx=lambda v:dx+z*v
 ty=lambda v:dy+z*v
 def detail(x,y,txt,clr=ink,font='m',size=4.9):
  label(tx(x),ty(y),txt,size*z,font,clr)
 c.saveState()
 clip=c.beginPath()
 if zoom:clip.rect(left,H-321,258,247)
 else:clip.rect(left,H-564,258,494)
 c.clipPath(clip,stroke=0)
 for el in d[5]:
  if not zoom:append_el(el,dx,dy,z)
 for j,el in enumerate(a):
  if zoom and el.text and not 92 <= float(el.get('y')) <= 312:continue
  if j in (286,292):
   label(tx(float(el.get('x'))),ty(383 if j==286 else 257),'SPIRAL' if j==286 else 'MAIN BARS',4.1*z,'m',soft,'middle',-90)
  elif 687<=j<=689:continue
  elif j<293 or j in (563,564,565,609,610) or 702<=j<=706 or 783<=j<=785 or j>=803:
   append_el(el,dx,dy,z)
  elif k==0:
   append_el(el,dx,dy,z,(copper if 611<=j<615 else (steel if j>=615 else None)))
 if k>0:
  for top,btm in [(110.945,120.903),(120.903,559.021)]:
   line(tx(79.655),ty(top),tx(79.655),ty(btm),black,.31*z)
   for val in (top,btm):line(tx(78.597),ty(val-1.059),tx(80.713),ty(val+1.059),black,.32*z)
  label(tx(77.4),ty(117.8),'200',3.94*z,'m',soft,'end')
  label(tx(76),ty(218 if zoom else 323),'44 × 200 = 8800',4.1*z,'m',soft,'middle',-90)
 def lead(i,ey,col):
  yy=ty(rd[i])
  poly([(tx(161.08),yy),(tx(174.425),ty(ey)),(tx(178),ty(ey))],col,.46*z)
  dot(tx(161.08),yy,.84*z,col)
 if k==1:
  for i,ey,col,texts in [(2,135,copper,('ZONE 01','(04) · 3 H20 @74','LAST 51')),
                         (21,197,steel,('ZONES 02-45','(04) · 3 H20 @74','LAST 52 PER ZONE','44 × 3 = 132 RINGS'))]:
   lead(i,ey,col)
   for j,txt in enumerate(texts):detail(180,ey+1.6+6.9*j,txt,col,'b' if j==0 else 'm',5.05)
 if k==2:
  lead(5,139,steel)
  detail(180,140.6,'(04)   SEE RING TABLE',steel,'b',4.85)
  bandtable(tx(180),ty(160),z)
 c.restoreState()
 if zoom:line(left,321,left+258,321,faint,.35)
header(1)
for k in range(3):panel(k)
footer(1)
header(2)
for k in range(3):panel(k,True)
label(16,354,'Why the first zone stays separate',10.5,'b')
label(16,370,'Depth below cut-off. Each circle represents one ring centre. The ring at 200 mm belongs to zone 01 only.',6.5,'m',soft)
label(824,354,'135 RINGS    /    134 GAPS',6.25,'b',soft,'end')
def pos(v):return 51+v*1.83
for lo,hi,col,txt in [(0,200,copper,'ZONE 01    /    200 mm'),(200,400,steel,'ZONE 02    /    200 mm')]:
 mid((pos(lo)+pos(hi))/2,401,txt,7.6,'b',col)
 line(pos(lo)+1,409,pos(hi)-1,409,col,.72)
for dep in (0,200,400):
 line(pos(dep),405,pos(dep),485,soft,.4,[2,2])
line(pos(0),466,pos(400),466,ink,.7)
xs=[0]+centres[:6]
for i,(l,r) in enumerate(zip(xs,xs[1:])):
 col=soft if i==0 else (copper if i==2 else steel if i==5 else ink)
 xx=(pos(l)+pos(r))/2
 mid(xx,438,('OFFSET ' if i==0 else ('LAST ' if i in (2,5) else ''))+str(r-l),7.55,'b',col)
 line(pos(l)+2,445,pos(r)-2,445,col,.45)
 for point in (l,r):line(pos(point)-1.35,443.7,pos(point)+1.35,446.3,col,.6)
for i,x in enumerate(xs):
 col=ink if i==0 else (copper if i<4 else steel)
 line(pos(x),442,pos(x),479,col,.39)
 if i:dot(pos(x),466,3.05,col)
 mid(pos(x),493,str(x),7.25,'b',col)
 mid(pos(x),506,('CUT-OFF' if not i else ('BOUNDARY' if x in (200,400) else 'RING')),5.4,'m',soft)
line(16,521,825,521,faint,.36)
label(16,540,'01',6.9,'b',copper)
label(33,540,'First ring at 75. The next gaps are 74 and 51.',6.75,'m')
label(16,554,'02-45',6.9,'b',steel)
label(44,554,'Each zone starts 74 after the previous ring. The next gaps are 74 and 52.',6.75,'m')
label(825,540,'89 × 74 + 1 × 51 + 44 × 52 = 8925 mm',7.2,'b',ink,'end')
label(825,554,'First to last ring    /    9000 - 75 = 8925 mm',6.2,'m',soft,'end')
footer(2)
w=PdfWriter()
for idx,(raw,title) in enumerate(pages):
 page=w.add_page(PdfReader(io.BytesIO(raw)).pages[0])
 w.add_outline_item(title,idx)
 text=page.extract_text()
 assert text.count('(01) · 12 H25') == (3 if idx==0 else 0)
 if idx==0:
  assert text.count('LAST 51')==2 and text.count('LAST 52')==45
  assert text.count('SEE RING TABLE')==1
  assert text.count('H12 @150')==3
w.add_metadata({'/Title':'RebarX | P1 | Three ways to label ring zones','/Author':'RebarX drawing study'})
with (out/'1746-ring-options.pdf').open('wb') as f:w.write(f)
