import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=1000,height=610)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.5,.5,.5); ink=(.1,.1,.1); lg=(.65,.65,.65); FR=F.Font(fontfile=reg)
def t(x,y,s,fs=15,f='r',c=ink,mid=0):
    if mid: x-=FR.text_length(s,fs)/2
    p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if f=='b' else 'sr',fontfile=bold if f=='b' else reg,color=c)
def r(x,y,w,h,line=ink,lw=1.2,fill=None): p.draw_rect(F.Rect(x,y,x+w,y+h),color=line,width=lw,fill=fill)
def logo(x,y,s=1):
    p.draw_circle(F.Point(x+14*s,y+14*s),13*s,color=blue,width=2.5*s); t(x+34*s,y+20*s,'LOGO',17*s,'b',blue)
def mp(x,y,w,h):
    r(x,y,w,h,lg,1); p.draw_line(F.Point(x+4,y+h*.75),F.Point(x+w-4,y+h*.3),color=lg,width=4); p.draw_line(F.Point(x+w*.35,y+3),F.Point(x+w*.5,y+h-3),color=lg,width=3)
rows=[('Contractor','Logo'),('Consultant','Logo'),('Location map','Picture')]
files=['Contractor-1.png','Consultant-1.png','Location-map.png']
for j,k in enumerate('AB'):
    X=20+j*490; t(X,42,k+('  (recommended)' if k=='A' else ''),30,'b',blue)
    t(X,84,'Input page' if k=='A' else 'Folder beside the project file',17,'b')
    if k=='A':
        for i,(a,b) in enumerate(rows):
            y=98+i*70; r(X,y,470,70,lg,1); t(X+12,y+32,a,16); t(X+12,y+52,b,12,'r',grey)
            if i<2: logo(X+175,y+20)
            else: mp(X+170,y+9,100,52)
            r(X+325,y+17,130,36,blue,1.6); t(X+390,y+41,'Choose file',15,'r',blue,1)
    else:
        r(X,98,470,210,lg,1); t(X+14,126,'Project.xlsx',16); t(X+14,158,'Logos',16,'b')
        for i,n in enumerate(files):
            y=190+i*38; t(X+44,y,n,17)
    t(X,350,'Printed on the sheet (the same)',16,'r',grey)
    r(X,362,470,100,ink,2.5); t(X+8,378,'LOCATION MAP',11,'r',grey); mp(X+120,372,230,80)
    r(X,462,470,80,ink,2.5); t(X+8,478,'CONTRACTOR',11,'r',grey); logo(X+180,488,1.2)
    t(X,575,'Kept inside the project file' if k=='A' else 'Kept in the folder, found by name',17,'b')
p.get_pixmap(dpi=94).save(S+'/12-pictures-A-B.png')
