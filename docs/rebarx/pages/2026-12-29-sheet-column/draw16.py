import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=500)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.5,.5,.5); ink=(.1,.1,.1); lb=(.88,.93,1); FR=F.Font(fontfile=reg); FB=F.Font(fontfile=bold)
def t(x,y,s,fs=15,b=0,c=ink,mid=0):
    if mid: x-=(FB if b else FR).text_length(s,fs)/2
    p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if b else 'sr',fontfile=bold if b else reg,color=c)
def r(x,y,w,h,lw=1.2,fill=None): p.draw_rect(F.Rect(x,y,x+w,y+h),color=ink,width=lw,fill=fill)
k=470/400; f=.5**.5
low=[('TITLE BLOCK',60),('CONTRACTOR',26.3),('CONSULTANT',26.3),('PROJECT',22),('REVISIONS',40),('REFERENCES',15)]
def stack(x,w,Y,boxes,fs):
    y=Y+277*k
    for n,h in boxes:
        y-=h*k; r(x,y,w*k,h*k,1,lb if n in('LOCATION MAP','KEY PLAN','LEGEND') else None); t(x+w*k/2,y+h*k/2+fs*.35,n,fs,0,ink,1)
Y=85
one=[(n,h*f) for n,h in low+[('NOTES',68.6),('LEGEND',55.4)]]; rest=277-sum(h for _,h in one)
one+=[('KEY PLAN',rest*.55),('LOCATION MAP',rest*.45)]; print('left for map and plan',round(rest,1),'width',round(150*f,1))
left=[('NOTES',85),('LEGEND',55.4),('KEY PLAN',76.6),('LOCATION MAP',60)]; assert sum(h for _,h in left)==277
for j,q in enumerate('AB'):
    X=20+j*490; t(X,40,q+('  (recommended)' if q=='A' else ''),30,1,blue)
    w=150*f if q=='A' else 200; cx=X+(400-w)*k
    r(X,Y,470,277*k,2.5)
    if q=='A': stack(cx,w,Y,one,11)
    else: stack(cx,100,Y,left,12.5); stack(cx+100*k,100,Y,low,12.5); p.draw_line(F.Point(cx+100*k,Y),F.Point(cx+100*k,Y+277*k),color=ink,width=1)
    p.draw_line(F.Point(cx,Y),F.Point(cx,Y+277*k),color=ink,width=2.5); r(X,Y,470,277*k,2.5)
    t(X+(400-w)*k/2,Y+150*k,'DRAWINGS',18,0,grey,1); t(X+(400-w)*k/2,Y+172*k,'%d mm'%round(400-w),16,0,grey,1)
    t(X,72,'A3',16,0,grey); t(X,Y+277*k+30,'One column, smaller text' if q=='A' else 'Two columns, text as on A1',17,1)
p.get_pixmap(dpi=94,clip=F.Rect(0,0,1000,460)).save(S+'/16-a3-all-boxes-A-B.png')
