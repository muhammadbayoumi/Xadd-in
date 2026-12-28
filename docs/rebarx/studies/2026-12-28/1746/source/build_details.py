from pathlib import Path
from contextlib import contextmanager
import sys,re,json,html,io
import xml.etree.ElementTree as ET
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics as fm
from reportlab.pdfbase.ttfonts import TTFont
from pypdf import PdfReader, PdfWriter
if len(sys.argv) != 3:
    raise SystemExit('Usage: python source/build_details.py <TP1 check-cad directory> <output directory>')
src=Path(sys.argv[1])
out=Path(sys.argv[2])
out.mkdir(parents=True,exist_ok=True)
s=ET.parse(src/'TP1 - Sheet 2.svg').getroot()
f=json.loads((src/'facts.json').read_text(encoding='utf-8-sig'))
ty=f['types'][0]
head,toe=s[7],s[9]
assert ty['mark']=='TP1' and ty['diameter']==1000 and ty['cover']==f['preferences']['bottom_cover']==100
assert head[-1].text=='DETAIL: PILE HEAD   1:40' and toe[-1].text=='DETAIL: PILE TOE   1:40'
assert len(head)==94 and len(toe)==95
assert len(ty['lines'])==26 and all(k[0]['from']==-1700 for k in ty['lines'])
assert all(abs(l['gap_below_cage']-100)<1e-5 for l in ty['levels'])
assert f['bbs']['rows'][7][4]==14 and f['preferences']['spiral_end_turns']=='OneAndAHalf'
def points(obj):return list(map(float,re.findall(r'\d+(?:\.\d+)?',obj.get('d',''))))
assert 40*(points(head[0])[2]-points(head[0])[0])==40*(points(toe[0])[2]-points(toe[0])[0])==1000
assert abs(40*(points(head[54])[1]-points(head[25])[1])-1700)<.001
assert abs(40*(points(head[51])[1]-points(head[54])[1])-75)<.001
assert abs(40*(points(head[51])[1]-points(head[57])[1])-2500)<.001
assert abs(40*(points(toe[55])[1]-points(toe[58])[1])-100)<.001
assert abs(40*(points(toe[41])[1]-points(toe[40])[1])-825)<.001
assert abs(40*(points(toe[21])[1]-points(toe[19])[1])-150)<.001
assert len([el for el in head if 'drawing-bar-1' in el.get('stroke','')])==26
assert len([el for el in toe if 'drawing-bar-1' in el.get('stroke','')])==13
for k,font in [('r','segoeui'),('b','segoeuib'),('m','seguisb')]:fm.registerFont(TTFont(k,'C:/Windows/Fonts/'+font+'.ttf'))
ink='#102D40';soft='#405D70';faint='#AFC3CE';fog='#E9F3F6';paper='#FFFFFF';steel='#006969';copper='#B64011';black='#101A20'
W,H=420,297
sv=[];pages=[]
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

settings={
 'H':dict(level='Cap, cut-off and soffit levels',project='Bar projection above cut-off',embed='Pile embedment',thick='Cap thickness',spiral='Spiral marks and pitch',turn='Extra top turns',ring='Ring mark and spacing',count='Ring quantity in cage 01',main='Main bar mark and count'),
 'T':dict(level='Cage bottom and toe levels',bottom='Bottom cover',last='Final ring gap dimension',side='Side cover',spiral='Spiral marks and pitch',turn='Extra bottom turns',ring='Ring mark and spacing',count='Ring quantity in cage 03',main='Main bar mark and count',pitch='Separate pitch dimension')
}
modes=['Minimal','Standard','Detailed']
presets={m:{} for m in modes+['Custom']}
for end,items in settings.items():
 keys=list(items)
 presets['Minimal'][end]=keys[:3]
 presets['Standard'][end]=keys[:7]
 presets['Detailed'][end]=keys[:]
presets['Custom']['H']=['level','project','embed','main']
presets['Custom']['T']=['level','bottom','last','ring','spiral','turn']
def draw_end(end,left,y,mode):
 isHead=end=='H'
 a=head if isHead else toe
 x=left-(273 if isHead else 448)
 y-=28.89 if isHead else 42.49
 def use(lo,hi,shade=None,ddy=0):
  for el in a[lo:hi]:
   append_el(el,x,y+ddy,1,shade)
 if mode=='Current':
  use(0,len(a)-1)
  return
 active=presets['Detailed' if mode=='Interactive' else mode][end]
 def leader(i,slot,caption,col=steel,at=None):
  u,v=points(a[i])[:2] if at is None else at
  lx,elbow,tx=((336.98,339.18,339.98) if isHead else (503.108,505.308,506.108))
  if isHead and i==68:lx,elbow,tx=354,356.2,357
  poly([(u+x,v+y),(lx+x,slot+y),(elbow+x,slot+y)],col,.30)
  dot(u+x,v+y,.59,col)
  label(tx+x,slot+y+1.64,caption,4.42,'m',col,mx=46 if not isHead else 48)
 def field(key,action):
  if mode!='Interactive' and key not in active:return
  sv.append(f'<g data-key="{end}{key}">')
  action()
  sv.append('</g>')
 def rings():
  j,slot=(61,104) if isHead else (69,86)
  if mode=='Interactive':
   for full in (0,1):
    sv.append(f'<g data-count="{end}{full}">')
    leader(j,slot,a[j+1].text if full else '(08) · H20 @2000')
    sv.append('</g>')
  else:
   leader(j,slot,a[j+1].text if 'count' in active else '(08) · H20 @2000')
 def turns():
  if isHead: label(x+339.98,y+119.4,'+1.5 TURNS AT TOP',4.22,'m',steel)
  else:label(x+506.108,y+73.4,'+1.5 TURNS AT TOE',4.22,'m',steel)
 if isHead:
  use(0,51)
  use(77,78)
  field('project',lambda:use(78,85,copper))
  field('embed',lambda:use(85,93,copper))
  field('thick',lambda:use(70,77))
  field('level',lambda:use(51,60))
  field('main',lambda:leader(68,74,a[69].text,ink,(points(a[68])[0],74)))
  field('spiral',lambda:leader(64,111.4,a[65].text))
 else:
  use(0,55)
  field('level',lambda:use(55,61))
  field('bottom',lambda:use(72,80,copper))
  field('side',lambda:use(88,94))
  field('pitch',lambda:use(80,88,None,-26.25))
  def final_gap():
   u=x+470.108
   y1=points(a[40])[1]+y
   y2=points(a[41])[1]+y
   for yp in (y1,y2):
    line(x+478.108,yp,x+468.52,yp,copper,.25)
    dot(x+478.108,yp,.58,copper)
    line(u-1.058,yp-1.058,u+1.058,yp+1.058,copper,.29)
   line(u,y1,u,y2,copper,.25)
   label(u-1.9,(y1+y2)/2,'825',4.8,'m',copper,'middle',-90)
  field('last',final_gap)
  field('main',lambda:leader(62,51.3,a[63].text,ink))
  field('spiral',lambda:leader(65,65.4,a[66].text))
 field('ring',rings)
 field('turn',turns)
 if not isHead and mode=='Interactive':
  sv.append('<g data-last="1">')
  label(x+506.108,y+94.2,'LAST 825',4.22,'m',copper)
  sv.append('</g>')
def begin(t,n):
 global c,buf,sv
 sv=[];buf=io.BytesIO()
 c=canvas.Canvas(buf,pagesize=(W*mm,H*mm),pageCompression=1)
 c.scale(mm,mm);c.setLineCap(1);c.setLineJoin(1)
 label(10,13,'RebarX',8.4,'b',steel)
 line(46,6.7,46,14,faint,.4)
 label(52,12.8,t,7.15,'m')
 label(410,12.3,'TP1    /    A3    /    1:40    /    0'+str(n)+' OF 02',4.7,'b',soft,'end')
 line(10,18.5,410,18.5,ink,.45)
def end():
 line(10,279,410,279,ink,.42)
 label(10,288,'TP1    /    89e0de703    /    Dimensions in mm    /    Levels in m    /    Print A3 at 100% for 1:40',4.13,'m',soft)
 label(410,288,'DETAILS    /    FOR DISCUSSION',4.1,'b',steel,'end')
 c.showPage();c.save()
 pages.append(buf.getvalue())
def col(j,mode,intro,summary,shade=None):
 x=10+135*j
 if j:line(x-2.5,23,x-2.5,273,faint,.28)
 col=shade or ink
 label(x+3,29,mode,6.55,'b',col)
 label(x+3,36.5,intro,4.12,'m',soft,mx=126)
 line(x+3,40,x+127,40,faint,.27)
 for k,title,y in [('H','PILE HEAD',47.5),('T','PILE TOE',161.5)]:
  label(x+3,y,title,4.22,'b',soft)
  label(x+127,y,'1:40',4.22,'b',soft,'end')
  draw_end(k,x,54 if k=='H' else 168.5,mode)
 line(x+3,154,x+127,154,faint,.27)
 line(x+3,253,x+127,253,faint,.27)
 for k,r in enumerate(summary):label(x+3,261+k*6.6,r,4.13,'m',soft if k else col,mx=125)
begin('Pile head and toe   /   Compare the annotations',1)
col(0,'Minimal','Levels and critical end dimensions',('1700 above cut-off. Embedment 75.','Bottom cover 100. Final ring centres 825 apart.'))
col(1,'Standard','Add spiral and ring callouts, cap depth and side cover',('Show the spiral pitch and extra turns at each end.','The ring spacing is 2000 except for the final gap.'),steel)
col(2,'Detailed','Add main bars, ring counts and a pitch dimension',('Ring counts refer to each cage.','6 at the head, 5 in the middle, 3 at the toe.'))
end()
begin('Current export and one Custom example',2)
col(0,'Current','TP1 sheet 2, original dimensions and leaders',('The final ring spacing appears as LAST 825.','This is the reference drawing for both pages.'))
col(1,'Custom','Choose the head and toe annotations separately',('Head only shows the main bar leader.','Toe shows the spiral and ring leaders.'),steel)
line(277.5,23,277.5,273,faint,.28)
label(283,29,'Custom selections',6.55,'b')
label(283,36.5,'These switches produce the middle column.',4.12,'m',soft)
line(283,40,407,40,faint,.27)
for k,title,y in [('H','PILE HEAD',47.5),('T','PILE TOE',161.5)]:
 label(283,y,title,4.22,'b',soft)
 label(407,y,'SHOWN',4.22,'b',soft,'end')
 for n,(key,txt) in enumerate(settings[k].items()):
  yy=y+10+n*(9.5 if k=='H' else 8.55)
  on=key in presets['Custom'][k]
  label(283,yy,txt,4.05,'m' if on else 'r',ink if on else soft)
  label(407,yy,'Yes' if on else 'No',4.05,'b' if on else 'r',steel if on else soft,'end')
  line(283,yy+2.55,407,yy+2.55,faint,.17)
line(283,154,407,154,faint,.27)
line(283,253,407,253,faint,.27)
label(283,261,'Try the switches in the companion HTML file.',4.13,'m',steel)
label(283,267.6,'The cage and pile geometry stays fixed.',4.13,'m',soft)
end()
name='options'
writer=PdfWriter()
for j,raw in enumerate(pages):
 p=writer.add_page(PdfReader(io.BytesIO(raw)).pages[0])
 writer.add_outline_item(['Three detail profiles','Current and Custom'][j],j)
writer.add_metadata({'/Title':'TP1 | Pile head and toe details','/Author':'RebarX drawing study','/Subject':'Annotation options | 89e0de703 | A3 at 1:40'})
with (out/(name+'.pdf')).open('wb') as fpdf:writer.write(fpdf)
pdf=PdfReader(out/(name+'.pdf'))
assert len(pdf.pages)==2
for j,p in enumerate(pdf.pages):
 text=p.extract_text()
 for q in ['CUT-OFF −2.000','TOE −27.000','SOFFIT −2.075','1700','825','CAGE BOTTOM −26.900']:
  assert text.count(q)>=(3-j),(q,text.count(q))
 assert text.count('(01) · 26 H32')==1+j
 assert text.count('(02) · 13 H32')==1
print('Page geometry and PDF checks passed')

# Save the same primitives as switchable layers in an offline review page.
def vector(endname):
 global sv
 sv=[]
 draw_end(endname,0,4,'Interactive')
 h=104 if endname=='H' else 86
 return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 130 {h}" role="img" aria-label="TP1 pile {"head" if endname=="H" else "toe"} detail" fill="none" stroke-linecap="round" stroke-linejoin="round" font-family="Segoe UI, Arial, sans-serif" xml:space="preserve">'+''.join(sv)+'</svg>'
def view(endname):
 title='Pile head' if endname=='H' else 'Pile toe'
 lines=[]
 for key,caption in settings[endname].items():
  lines.append(f'<label><input type="checkbox" id="{endname}{key}" />{caption}</label>')
 choice=''.join(f'<option>{val}</option>' for val in presets)
 return f'<section id="panel{endname}"><div class="title"><h2>{title}</h2><select id="mode{endname}" aria-label="{title} profile">{choice}</select></div><div class="pane"><div class="canvas">{vector(endname)}</div><div class="switches">{"".join(lines)}</div></div></section>'
page="""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>RebarX / TP1 / Custom details</title>
<meta name="viewport" content="width=device-width,initial-scale=1"><style>
*{box-sizing:border-box}body{margin:0;background:#ecf2f4;font:15px/1.4 "Segoe UI",Arial,sans-serif;color:#102d40}
main{width:min(1780px,97%);margin:auto;padding:20px}
header,.title,.bar,footer{display:flex;justify-content:space-between;align-items:center;gap:12px;flex-wrap:wrap}header strong{color:#006969}
h1,h2,p{margin:0}h1{font-size:24px;font-weight:600}h1 strong{margin-right:22px}h2{font-size:21px}
p,footer{color:#405d70}p{margin:12px 0 20px}footer{padding-top:16px;font-size:14px}
.workspace{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px}
section{background:white;border-top:4px solid #006969;padding:20px;box-shadow:0 2px 6px #102d4012}
.title{padding-bottom:14px;border-bottom:1px solid #afc3ce}
select,button{font:inherit;color:#005f5f;font-weight:600;background:white;padding:7px 12px;border:1px solid #83a6ab;border-radius:4px;cursor:pointer}
button:first-child{background:#006969;color:white;border-color:#006969}
button:hover,select:hover{box-shadow:0 0 0 2px #93cdca}
.pane{display:grid;grid-template-columns:minmax(0,1fr) 234px;gap:4px;align-items:start;padding-top:16px}
svg{width:100%;height:auto;display:block}.switches{padding-top:2px;display:grid;gap:3px}
label{display:flex;gap:9px;cursor:pointer;align-items:center;padding:6px 0;line-height:1.25;font-size:14px}
input{margin:0;flex:0 0 17px;width:17px;height:17px;accent-color:#006969}label:has(:disabled){color:#6b7f87;cursor:default}
@media(max-width:1340px){.pane{grid-template-columns:100%}.switches{grid-template-columns:1fr 1fr;gap:3px 16px}}
@media(max-width:940px){.workspace{grid-template-columns:100%}main{padding:12px}}
@media(max-width:490px){.switches{grid-template-columns:1fr}h1{font-size:19px}section{padding:12px}}
@media print{body{background:white}.workspace{grid-template-columns:1fr 1fr}.pane{grid-template-columns:100%}.bar,.switches{display:none}}
</style></head><body><main><header><h1><strong>RebarX</strong>TP1 / Custom details</h1>
<div class="bar"><button id="example">Show PDF example</button><button id="reset">Standard for both</button></div></header>
<p>Choose a profile for each end. Edit a switch to make a Custom view. Ring counts belong to the selected cage. The final ring gap measures 825 mm.</p>
<div class="workspace">__VIEWS__</div>
<footer><span>Drawing study / 89e0de703 / Dimensions in mm / Levels in m</span><span>Use the A3 PDF for printing at 1:40.</span></footer>
</main><script>
const presets=__PRESETS__;
const saved={H:presets.Custom.H.slice(),T:presets.Custom.T.slice()};
const find=id=>document.getElementById(id);
function refresh(e){
 const tick=k=>find(e+k).checked;
 for(const [k,required] of [['count','ring'],['turn','spiral']])find(e+k).disabled=!tick(required);
 const visible=(node,on)=>node.style.display=on?'':'none';
 find('panel'+e).querySelectorAll('[data-key]').forEach(node=>{
   const box=find(node.dataset.key);
   visible(node,box.checked&&!box.disabled);
 });
 find('panel'+e).querySelectorAll('[data-count]').forEach(node=>{
   visible(node,node.dataset.count===e+(tick('count')?'1':'0'));
 });
 if(e==='T')visible(document.querySelector('[data-last]'),tick('ring')&&!tick('last'));
}
function choose(e,m){
 find('mode'+e).value=m;
 const show=m==='Custom'?saved[e]:presets[m][e];
 for(const k of presets.Detailed[e])find(e+k).checked=show.includes(k);
 refresh(e);
}
for(const e of ['H','T']){
 find('mode'+e).onchange=ev=>choose(e,ev.target.value);
 for(const k of presets.Detailed[e])find(e+k).onchange=()=>{
    find('mode'+e).value='Custom';
    saved[e]=presets.Detailed[e].filter(item=>find(e+item).checked);
    refresh(e);
 };
 choose(e,'Custom');
}
find('example').onclick=()=>{for(const e of ['H','T']){saved[e]=presets.Custom[e].slice();choose(e,'Custom');}};
find('reset').onclick=()=>{for(const e of ['H','T'])choose(e,'Standard');};
</script></body></html>"""
page=page.replace('__VIEWS__',view('H')+view('T')).replace('__PRESETS__',json.dumps(presets))
assert page.count('data-key=')==17 and page.count('type="checkbox"')==19 and page.count('data-count=')==4
assert len(re.findall('<svg ',page))==2
for img in re.findall(r'(<svg .*?</svg>)',page,re.S):ET.fromstring(img)
(out/'custom.html').write_bytes(page.encode('utf8'))
