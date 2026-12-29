import pymupdf as F, sys
S=sys.argv[1]; src=F.open('docs/rebarx/cases/01-simple-pile/now/P1 - Sheet 2.pdf'); W,H=src[0].rect.width,src[0].rect.height
k=72/25.4; R=lambda a,b,c,d:F.Rect(a*k,b*k,c*k,d*k)
B=[(10,141.2),(143.2,198.6),(200.6,269.2),(271.2,286.2),(288.2,328.2),(330.2,356.5),(358.5,380.5),(382.5,408.8),(410.8,437.1),(439.1,465.4),(467.4,493.7),(495.7,522.0),(524.0,584.0)]
e=.25
def sheet(kind):
    d=F.open(); p=d.new_page(width=W,height=H); p.show_pdf_page(p.rect,src,0)
    if kind=='now': return d
    p.draw_rect(R(680.7,9.7,831.3,584.3),color=(1,1,1),fill=(1,1,1),width=0)
    n=len(B)
    x0,x1=(681,831) if kind=='A' else (683,829)
    bottom=584 if kind=='A' else 582
    gap=0 if kind=='A' else 2
    y=bottom
    for i in range(n-1,-1,-1):
        a,b=B[i]; h=b-a
        if i: 
            p.show_pdf_page(R(x0-e,y-h-e,x1+e,y+e),src,0,clip=R(681-e,a-e,831+e,b+e),keep_proportion=False)
            y-=h+gap
        else:
            top=10 if kind=='A' else 12
            # the key plan takes what is left: its label at the top, its picture in the middle
            p.show_pdf_page(R(x0,top+.4,x0+60,top+5),src,0,clip=R(681.4,10.4,741.4,15))
            hh=min(h-5.5,y-top-5.6); p.show_pdf_page(R(x0+1,y-hh-.6,x1-1,y-.6),src,0,clip=R(682,140.6-hh,830,140.6),keep_proportion=False)
            p.draw_rect(R(x0,top,x1,y),color=(0,0,0),width=.5*k)
    p.draw_rect(R(681,10,831,584),color=(0,0,0),width=.7*k)
    return d
def crop(d,r,dpi): return d[0].get_pixmap(dpi=dpi,clip=R(*r))
docs={x:sheet(x) for x in('now','A','B')}
AR='C:/Windows/Fonts/segoeuib.ttf'
# picture 1: today, numbered
o=F.open(); w,h=190,590
p=o.new_page(width=w*k,height=h*k); p.show_pdf_page(R(30,8,185,586),docs['now'],0,clip=R(678,8,833,586))
for i,(a,b) in enumerate(B):
    c=F.Point(16*k,(a+b)/2*k); p.draw_circle(c,7*k,color=(.05,.35,.75),fill=(.05,.35,.75))
    s=str(i+1); f=F.Font(fontfile=AR); fs=26; p.insert_text(F.Point(c.x-f.text_length(s,fs)/2,c.y+9),s,fontsize=fs,fontname='sb',fontfile=AR,color=(1,1,1))
p.get_pixmap(dpi=90).save(S+'/1-today-numbered.png')
# picture 2: A beside B
o=F.open(); p=o.new_page(width=1000,height=1130); f=F.Font(fontfile=AR)
for j,(x,t) in enumerate((('A','A  (recommended)'),('B','B'))):
    X=20+j*490; p.insert_text(F.Point(X,40),t,fontsize=30,fontname='sb',fontfile=AR,color=(.05,.35,.75))
    p.show_pdf_page(F.Rect(X,55,X+470,55+470*H/W),docs[x],0)
    p.show_pdf_page(F.Rect(X,410,X+470,1120),docs[x],0,clip=R(660,350,840,622-0) if 0 else R(655,320,838,594))
p.get_pixmap(dpi=130).save(S+'/2-one-rectangle-A-B.png')
