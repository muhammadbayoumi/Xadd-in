import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=800)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
def t(x,y,s,fs=17,f='r',c=(.1,.1,.1)): p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if f=='b' else 'sr',fontfile=bold if f=='b' else reg,color=c)
blue=(.05,.35,.75); grey=(.5,.5,.5)
rows=[('Project','Sample project','you'),('Owner','[Owner]','you'),('Drawn','AB','you'),('Document type','REINFORCEMENT SHOP DRAWING','auto'),('Drawing title','PILE TYPE P1','auto'),('Drawing no.','P1-02','auto'),('Scale','AS SHOWN','auto'),('Units','mm / m','lock'),('Sheet','2 OF 3','lock'),('Sheet size','A1','lock')]
for j,k in enumerate('AB'):
    X=20+j*490
    t(X,42,k+('  (recommended)' if k=='A' else ''),30,'b',blue)
    p.draw_rect(F.Rect(X,60,X+470,780),color=(.75,.75,.75),width=1)
    t(X+16,92,'Title block',22,'b'); t(X+16,122,'Box',14,'r',grey); t(X+136,122,'What it says',14,'r',grey); t(X+392,122,'From',14,'r',grey)
    for i,(a,b,s) in enumerate(rows):
        y=134+i*63; typed=False
        if k=='B' and s=='auto': s='lock'
        if k=='A' and a=='Drawing no.': b='ABC-ST-0012'; typed=True; s='you'
        t(X+16,y+34,a,16)
        box=F.Rect(X+132,y+6,X+382,y+50)
        p.draw_rect(box,color=blue if typed else (.55,.55,.55) if s!='lock' else (.9,.9,.9),fill=(1,1,1) if s!='lock' else (.93,.93,.93),width=2.2 if typed else 1)
        t(X+140,y+34,b,14.5,'r',(.1,.1,.1) if s=='you' else grey)
        t(X+392,y+34,'You' if s=='you' else 'RebarX',16,'b' if s=='you' else 'r',blue if s=='you' else grey)
q=S+'/4-auto-values-A-B.png'; p.get_pixmap(dpi=94).save(q)
from PIL import Image; Image.open(q).convert('RGB').quantize(32).save(q,optimize=True)
