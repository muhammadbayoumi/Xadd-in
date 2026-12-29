import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=640)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.5,.5,.5); ink=(.1,.1,.1); FR=F.Font(fontfile=reg)
def t(x,y,s,fs=15,f='r',c=ink,mid=0):
    if mid: x-=FR.text_length(s,fs)/2
    p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if f=='b' else 'sr',fontfile=bold if f=='b' else reg,color=c)
def r(x,y,w,h,line=ink,lw=1.2): p.draw_rect(F.Rect(x,y,x+w,y+h),color=line,width=lw)
for j,k in enumerate('AB'):
    X=20+j*490; t(X,42,k+('  (recommended)' if k=='A' else ''),30,'b',blue)
    t(X,82,'Input page',17,'b')
    nums=['ABC-ST-0012','ABC-ST-0013'] if k=='A' else ['ABC-ST-0012']*2
    rows=[('Sheet','Drawing no.'),('P1, sheet 1',nums[0]),('P1, sheet 2',nums[1])] if k=='A' else [('Pile type','Drawing no.'),('P1',nums[0])]
    for i,(a,b) in enumerate(rows):
        y=94+i*40; hd=i==0
        r(X,y,200,40,(.6,.6,.6),1); r(X+200,y,270,40,(.6,.6,.6) if hd else blue,1 if hd else 2)
        t(X+10,y+26,a,15,'r',grey if hd else ink); t(X+210,y+26,b,15,'r',grey if hd else ink)
    for i in range(2):
        y=268+i*180; t(X,y-10,('Elevation and sections','Bar schedule')[i],16,'r',grey)
        r(X,y,470,60); r(X+300,y,170,60); r(X,y+60,470,66); r(X+300,y+60,170,66); r(X,y,470,126,ink,3)
        t(X+8,y+18,'UNITS',11,'r',grey); t(X+150,y+42,'mm / m',19,'r',ink,1); t(X+308,y+18,'SHEET',11,'r',grey); t(X+385,y+42,'%d OF 2'%(i+1),19,'r',ink,1)
        t(X+8,y+78,'DRAWING NO.',11,'r',grey); t(X+150,y+108,nums[i],25,'r',blue,1); t(X+308,y+78,'REV.',11,'r',grey); t(X+385,y+108,'A',25,'r',ink,1)
q=S+'/8-number-per-sheet-A-B.png'; p.get_pixmap(dpi=94).save(q)
