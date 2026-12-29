import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=560)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); green=(.05,.45,.2); red=(.7,.25,.05); vio=(.45,.2,.6); grey=(.5,.5,.5); ink=(.1,.1,.1); FB=F.Font(fontfile=bold)
def t(x,y,s,fs=15,f='r',c=ink): p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if f=='b' else 'sr',fontfile=bold if f=='b' else reg,color=c)
def num(x,y,parts,fs=23):
    for s,c in parts: t(x,y,s,fs,'b',c); x+=FB.text_length(s,fs)
t(20,30,'Fixed part',17,'b',blue); t(125,30,'Pile type',17,'b',vio); t(215,30,'Sheet',17,'b',green); t(277,30,'REV',17,'b',red)
rows=[('P1','Elevation and sections'),('P1','Bar schedule'),('P2','Elevation and sections'),('P2','Bar schedule')]
for j,k in enumerate('AB'):
    X=20+j*490; t(X,85,k+('  (recommended)' if k=='A' else ''),30,'b',blue)
    for i,(m,s) in enumerate(rows):
        y=105+i*105+(15 if i>1 else 0)
        p.draw_rect(F.Rect(X,y,X+470,y+95),color=(.65,.65,.65),width=1.2)
        t(X+12,y+28,m+': '+s,16,'r',grey)
        d=('-',ink); n='%02d'%((i%2 if k=='A' else i)+1)
        parts=[('ABC-ST',blue),d]+([(m,vio),d] if k=='A' else [])+[(n,green),d,('A',red)]
        num(X+12,y+70,parts,29)
q=S+'/9-drawing-number-A-B.png'; p.get_pixmap(dpi=94).save(q)
