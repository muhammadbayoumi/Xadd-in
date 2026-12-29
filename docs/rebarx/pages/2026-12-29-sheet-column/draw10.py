import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=600)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.5,.5,.5); ink=(.1,.1,.1); FR=F.Font(fontfile=reg)
def t(x,y,s,fs=15,f='r',c=ink,mid=0):
    if mid: x-=FR.text_length(s,fs)/2
    p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if f=='b' else 'sr',fontfile=bold if f=='b' else reg,color=c)
rows=['P1: Elevation and sections','P1: Bar schedule','P2: Elevation and sections','P2: Bar schedule']
for j,k in enumerate('AB'):
    X=20+j*490; t(X,42,k+('  (recommended)' if k=='A' else ''),30,'b',blue)
    for i,s in enumerate(rows):
        y=85+i*125+(12 if i>1 else 0); t(X,y-7,s,16,'r',grey)
        p.draw_rect(F.Rect(X,y,X+470,y+80),color=ink,width=2.5); p.draw_line(F.Point(X+300,y),F.Point(X+300,y+80),color=ink,width=1.2)
        t(X+8,y+18,'DRAWING NO.',11,'r',grey); t(X+150,y+56,'ABC-ST-%02d-A'%(i+1),25,'r',ink,1)
        t(X+308,y+18,'SHEET',11,'r',grey); t(X+385,y+56,'%d OF 4'%(i+1) if k=='A' else '%d OF 2'%(i%2+1),25,'r',blue,1)
q=S+'/10-sheet-box-A-B.png'; p.get_pixmap(dpi=94).save(q)
