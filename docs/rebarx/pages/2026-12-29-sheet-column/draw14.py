import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=440)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.5,.5,.5); ink=(.1,.1,.1); FR=F.Font(fontfile=reg); FB=F.Font(fontfile=bold)
def t(x,y,s,fs=15,b=0,c=ink,mid=0):
    if mid: x-=(FB if b else FR).text_length(s,fs)/2
    p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if b else 'sr',fontfile=bold if b else reg,color=c)
for j,k in enumerate('AB'):
    X=20+j*490; t(X,42,k+('  (recommended)' if k=='A' else ''),30,1,blue)
    p.draw_rect(F.Rect(X,60,X+470,370),color=ink,width=2.5); t(X+10,80,'KEY PLAN (NTS)',13,0,grey)
    for a,b,n in((70,170,'P-03'),(230,170,'P-04'),(70,310,'P-01'),(230,310,'P-02')):
        p.draw_circle(F.Point(X+a,b),7,color=ink,fill=ink); t(X+a,b-14,n,14,0,ink,1)
    c=X+375; m=14; h=9*m; top=140
    w,n=(6*m,2.5*m) if k=='A' else (h*.5,h*.25)
    p.draw_polyline([F.Point(c,top),F.Point(c+w/2,top+h),F.Point(c,top+h-n),F.Point(c-w/2,top+h)],color=None,fill=(.55,.55,.55),closePath=True)
    t(c,top+h+48 if k=='A' else top-14,'N',44,1,ink,1)
    t(X,405,'N below the arrow (on the sheet today)' if k=='A' else 'N at the tip, thinner arrow',17,1)
p.get_pixmap(dpi=94).save(S+'/14-north-arrow-A-B.png')
