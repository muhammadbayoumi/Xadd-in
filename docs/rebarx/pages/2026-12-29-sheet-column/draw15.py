import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=800)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.5,.5,.5); ink=(.1,.1,.1); FR=F.Font(fontfile=reg); FB=F.Font(fontfile=bold)
def t(x,y,s,fs=15,b=0,c=ink,mid=0):
    if mid: x-=(FB if b else FR).text_length(s,fs)/2
    p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if b else 'sr',fontfile=bold if b else reg,color=c)
def r(x,y,w,h,lw=1.2,line=ink,fill=None): p.draw_rect(F.Rect(x,y,x+w,y+h),color=line,width=lw,fill=fill)
# box heights in mm, measured on case 01's sheet 2; A3 frame 400 x 277 mm
up=[('TITLE BLOCK',60),('CONTRACTOR',26.3),('CONSULTANT',26.3),('PROJECT',22),('REVISIONS',40),('REFERENCES',15),('NOTES',68.6)]
assert sum(h for _,h in up)<=277<sum(h for _,h in up)+55.4
k=470/400
def sheet(X,Y,name,extra=0):
    y=Y+277*k; cx=X+250*k; r(X,Y,470,277*k,2.5); p.draw_line(F.Point(cx,Y),F.Point(cx,y),color=ink,width=2.5)
    for n,h in up: y-=h*k; r(cx,y,150*k,h*k,1); t(cx+75*k,y+h*k/2+5,n,14,0,ink,1)
    if not extra: t(X+125*k,Y+140*k,name,18,0,grey,1); return
    f=(.88,.93,1)
    r(X,Y,250*k,110*k,1.2,ink,f); t(X+125*k,Y+58*k,'LOCATION MAP',16,1,blue,1)
    r(X,Y+110*k,140*k,167*k,1.2,ink,f); t(X+70*k,Y+196*k,'KEY PLAN',16,1,blue,1)
    r(X+140*k,Y+110*k,110*k,167*k,1.2,ink,f); t(X+195*k,Y+196*k,'LEGEND',16,1,blue,1)
    r(X,Y,470,277*k,2.5)
for j,q in enumerate('AB'):
    X=20+j*490; t(X,40,q+('  (recommended)' if q=='A' else ''),30,1,blue)
    t(X,70,'A3 sheets with drawings',16,0,grey); sheet(X,80,'DRAWINGS')
    if q=='A': t(X,436,'One more A3 sheet for each pile type',16,0,grey); sheet(X,446,'',1)
    else:
        t(X,436,'Not printed on A3',16,0,grey)
        for i,n in enumerate(('LOCATION MAP','KEY PLAN','LEGEND')): t(X+14,475+i*32,n,18,1,blue)
p.get_pixmap(dpi=94,clip=F.Rect(0,0,1000,785)).save(S+'/15-a3-column-A-B.png'); print(sum(h for _,h in up))
