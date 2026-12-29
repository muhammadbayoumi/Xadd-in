import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=1010)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.5,.5,.5); ink=(.1,.1,.1)
def t(x,y,s,fs=15,f='r',c=ink): p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if f=='b' else 'sr',fontfile=bold if f=='b' else reg,color=c)
def box(x,y,w,s,c=ink,line=(.6,.6,.6),lw=1): p.draw_rect(F.Rect(x,y,x+w,y+34),color=line,fill=(1,1,1),width=lw); t(x+7,y+23,s,13.5,'r',c)
rows=[('KEY PLAN','When filled','Rest'),('LEGEND','When filled','Auto'),('NOTES','When filled','Auto'),('REFERENCES','When filled','Auto'),('REVISIONS','When filled','Auto'),('CLIENT','Always','30'),('PROJECT','When filled','22'),('PMO','Never','26'),("OWNER'S DESIGNER",'When filled','26'),("OWNER'S CONSULTANT",'When filled','26'),("CONTR. DESIGNER",'When filled','26'),('CONTRACTOR','When filled','26'),('TITLE BLOCK','Always','60')]
for j,k in enumerate('AB'):
    X=20+j*490; t(X,42,k+('  (recommended)' if k=='A' else ''),30,'b',blue)
    p.draw_rect(F.Rect(X,60,X+470,1000),color=(.75,.75,.75),width=1)
    t(X+16,92,'Sheet column',22,'b')
    for x,s in((44,'Name'),(236,'Show'),(366,'Height, mm')): t(X+x,120,s,13,'r',grey)
    for i,(a,b,h) in enumerate(rows):
        y=130+i*44
        for dx in(0,6):
            for dy in(0,6,12): p.draw_circle(F.Point(X+20+dx,y+11+dy),1.6,color=grey,fill=grey)
        ch=a=='CLIENT'
        box(X+44,y,182,a,ink,blue if ch else (.6,.6,.6),2 if ch else 1); box(X+236,y,120,b,grey if b=='When filled' else ink); box(X+366,y,88,h,ink if h=='30' else grey,blue if h=='30' else (.6,.6,.6),2 if h=='30' else 1)
    y=130+13*44+12; p.draw_line(F.Point(X+16,y),F.Point(X+454,y),color=(.8,.8,.8))
    g=[('Boxes','Joined'),('Space of a hidden box','Leave free')]
    if k=='A': g+=[('Column width, mm','150'),('Rows in Revisions','5')]
    for i,(a,b) in enumerate(g):
        yy=y+14+i*48; new=i>1
        t(X+16,yy+23,a,15.5,'b' if new else 'r',blue if new else ink); box(X+236,yy,218,b,ink,blue if new else (.6,.6,.6),2 if new else 1)
q=S+'/6-settings-page-A-B.png'; p.get_pixmap(dpi=94).save(q)
from PIL import Image; Image.open(q).convert('RGB').quantize(32).save(q,optimize=True)
