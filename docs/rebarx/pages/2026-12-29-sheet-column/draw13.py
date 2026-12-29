import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=640)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.5,.5,.5); ink=(.1,.1,.1); FR=F.Font(fontfile=reg); FB=F.Font(fontfile=bold)
def t(x,y,s,fs=15,b=0,c=ink,mid=0):
    if mid: x-=(FB if b else FR).text_length(s,fs)/2
    p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if b else 'sr',fontfile=bold if b else reg,color=c)
def r(x,y,w,h,lw=1.2): p.draw_rect(F.Rect(x,y,x+w,y+h),color=ink,width=lw)
def l(x,y,X,Y): p.draw_line(F.Point(x,y),F.Point(X,Y),color=ink,width=1.2)
for j,k in enumerate('AB'):
    b=k=='A'; X=20+j*490; t(X,42,k+('  (recommended)' if b else ''),30,1,blue)
    r(X,60,470,120,2.5); t(X+10,84,'PROJECT NOTES:',16,b)
    for i,s in enumerate(['1.  ALL DIMENSIONS ARE IN mm AND LEVELS IN m.','2.  SHAPE CODES AND STEEL NOTATION TO BS 8666:2020.','3.  DO NOT SCALE.']): t(X+10,110+i*24,s,14)
    r(X,180,470,96,2.5)
    for i in(1,2): l(X,180+i*32,X+470,180+i*32)
    for x in(60,160,400): l(X+x,180,X+x,276)
    for i,row in enumerate([('A','2026-12-01','FIRST ISSUE','JD'),('REV','DATE','DESCRIPTION','BY')]):
        for x,s in zip((10,70,170,410),row): t(X+x,202+(i+1)*32,s,14,b and i==1)
    r(X,276,470,64,2.5); t(X+8,292,'PROJECT',11,0,grey); t(X+235,322,'SAMPLE BRIDGE PROJECT',20,b,ink,1)
    r(X,340,470,80,2.5); t(X+8,356,'DRAWING TITLE',11,0,grey); t(X+235,382,'PILE TYPE P1',19,b,ink,1); t(X+235,407,'REINFORCEMENT DETAILS',19,b,ink,1)
    r(X,420,470,84,2.5); l(X+300,420,X+300,504); t(X+8,436,'DRAWING NO.',11,0,grey); t(X+150,480,'ABC-ST-01-A',27,b,ink,1); t(X+308,436,'REV.',11,0,grey); t(X+385,480,'A',27,b,ink,1)
    t(X,540,'Titles and headings are bold' if b else 'One weight for every text (today)',17,1)
p.get_pixmap(dpi=94,clip=F.Rect(0,0,1000,560)).save(S+'/13-bold-A-B.png')
