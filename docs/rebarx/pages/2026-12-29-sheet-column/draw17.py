import pymupdf as F, sys
S=sys.argv[1]; k=3; X0=70; Y0=20; o=F.open(); p=o.new_page(width=X0+150*k+20,height=574*k+40)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.45,.45,.45); ink=(.08,.08,.08); lg=(.7,.7,.7); FR=F.Font(fontfile=reg); FB=F.Font(fontfile=bold)
P=lambda x,y:F.Point(X0+x*k,Y0+y*k)
def t(x,y,s,em=3.57,b=0,c=ink,mid=0):
    f=em*k; w=(FB if b else FR).text_length(s,f)/k
    if mid: x-=w/2
    assert x>=0 and x+w<=150,(s,x+w)
    p.insert_text(P(x,y),s,fontsize=f,fontname='sb' if b else 'sr',fontfile=bold if b else reg,color=c)
def l(a,b,c,d,w=.25,col=ink): p.draw_line(P(a,b),P(c,d),color=col,width=w*k)
def cap(x,y,s): t(x+1.5,y+3.4,s,2.57,0,grey)
H=[('LOCATION MAP',70),('KEY PLAN (NTS)',0),('LEGEND',55.4),('NOTES',68.6),('REFERENCE DRAWINGS AND DOCUMENTS',15),('REVISIONS',40),('PROJECT',22),('CONSULTANT',26.3),('CONTRACTOR',26.3),('',60)]
rest=574-sum(h for _,h in H); y=0; at={}
for i,(n,h) in enumerate(H):
    h=h or rest; at[n]=(y,h); cap(0,y,n)
    if y: l(0,y,150,y,.5)
    c=F.Point(32,Y0+(y+h/2)*k); p.draw_circle(c,20,color=blue,fill=blue); s=str(i+1); p.insert_text(F.Point(32-FB.text_length(s,24)/2,c.y+8.5),s,fontsize=24,fontname='sb',fontfile=bold,color=(1,1,1))
    y+=h
assert abs(y-574)<.01
y=at['LOCATION MAP'][0]
for a in((3,55,147,28,5),(38,7,62,67,5),(110,7,98,67,3),(3,20,147,12,2.5)): l(*a,col=lg)
p.draw_rect(F.Rect(P(70,45),P(90,56)),color=ink,fill=(1,1,1),width=1.4); t(80,52,'SITE',4,1,ink,1)
y,h=at['KEY PLAN (NTS)']; m=y+h/2
for a,b,n in((30,-32,'P-03'),(95,-32,'P-04'),(30,38,'P-01'),(95,38,'P-02')): p.draw_circle(P(a,m+b),1.7*k,color=ink,fill=ink); t(a,m+b-4,n,2.57,0,ink,1)
c=130; tp=m-45; p.draw_polyline([P(c,tp),P(c+2.6,tp+10.4),P(c,tp+7.8),P(c-2.6,tp+10.4)],fill=grey,color=None,closePath=True); t(c,tp-1.5,'N',5,1,ink,1)
t(75,y+h-8,'PILE TYPE P1: THIS DRAWING (4 PILES)',2.57,0,ink,1)
y=at['LEGEND'][0]
for i,(a,b) in enumerate((('12 H25','BARS: NUMBER, STEEL (NOTE 3), SIZE mm'),('@','SPACING OR PITCH, CENTRES, mm'),('48d','48 × NOMINAL BAR SIZE d (BS 8666)'),('L','CUT LENGTH, mm'),('(01)','BAR MARK'),('NTS','NOT TO SCALE'),('REV','REVISION'))): t(4,y+10+i*6,a); t(30,y+10+i*6,b)
y=at['NOTES'][0]; t(4,y+10,'PROJECT NOTES:',3.57,1)
for i,s in enumerate(('1.  ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.','2.  SHAPE CODES AND STEEL NOTATION TO BS 8666:2020.','3.  H: STEEL GRADE B500B OR B500C TO BS 4449.')): t(4,y+17+i*6,s)
y=at['REFERENCE DRAWINGS AND DOCUMENTS'][0]; t(4,y+11,'GENERAL ARRANGEMENT   ABC-ST-0100')
y=at['REVISIONS'][0]
for i in range(1,5): l(0,y+4+i*6,150,y+4+i*6)
l(0,y+4,150,y+4)
for x in(14,40,92,106,127): l(x,y+4,x,y+40)
for j,row in enumerate((('A','2026-12-01','FIRST ISSUE','AB','CD','EF'),('REV','DATE','DESCRIPTION','BY','CHECKED','APPROVED'))):
    for x,s in zip((2,16,42,94,107.5,128),row): t(x,y+(32.6 if j==0 else 38.6)-(0 if j else .6),s,3.57,j)
l(0,y+34,150,y+34)
y=at['PROJECT'][0]; t(75,y+15,'SAMPLE BRIDGE PROJECT',7.14,1,ink,1)
for n,s in(('CONSULTANT','SAMPLE CONSULTANT'),('CONTRACTOR','SAMPLE CONTRACTOR')):
    y=at[n][0]; p.draw_circle(P(16,y+15),6*k,color=blue,width=4); t(26,y+17,'LOGO',6,1,blue); t(60,y+13,s,4.5,1); t(60,y+20,'1 SAMPLE STREET, SAMPLE CITY',2.57)
# The title block's five rows are the sheet's own (SheetBlockContent.IsoTitleBlock, #1557): 10, 16, 10, 10 and 14 mm.
y=at[''][0]
def row(y,h,cells):
    x=0; l(0,y+h,150,y+h)
    for n,v,share,em in cells:
        w=150*share; cap(x,y,n); t(x+w/2,y+h-(3.5 if h==14 else 2),v,em,em==5,ink,1); x+=w
        if x<149: l(x,y,x,y+h)
row(y,10,(('LEGAL OWNER','SAMPLE CONTRACTOR',.5,3.57),('DOCUMENT TYPE','REINFORCEMENT SHOP DRAWING',.5,3.57)))
cap(0,y+10,'DRAWING TITLE'); t(75,y+19.7,'PILE TYPE P1',5,1,ink,1); t(75,y+23.7,'4 PILES · DIAMETER 1200 · ELEVATION AND SECTIONS',2.57,0,ink,1); l(0,y+26,150,y+26)
row(y+26,10,(('DRAWN','AB',1/3,3.57),('REVIEWED','CD',1/3,3.57),('APPROVED','EF',1/3,3.57)))
row(y+36,10,(('SCALE','AS SHOWN',.25,3.57),('SHEET SIZE','A1',.25,3.57),('UNITS','mm / m',.25,3.57),('SHEET','1 OF 2',.25,3.57)))
row(y+46,14,(('DRAWING NO.','ABC-ST-01-A',.5,5),('REV.','A',.125,5),('DATE','2026-12-01',.375,3.57)))
p.draw_rect(F.Rect(P(0,0),P(150,574)),color=ink,width=.7*k)
q=S+'/17-agreed-column.png'; p.get_pixmap(dpi=90).save(q)
from PIL import Image
im=Image.open(q); print(im.size)
