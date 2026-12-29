import sys
exec(open(sys.argv[1]+'/draw.py',encoding='utf-8').read().split("docs={x:")[0])
reg='C:/Windows/Fonts/segoeui.ttf'
def col(mp):
    d=F.open(); p=d.new_page(width=W,height=H); p.show_pdf_page(p.rect,src,0)
    p.draw_rect(R(680.7,9.7,831.3,584.3),color=(1,1,1),fill=(1,1,1),width=0); y=584
    for i in range(12,0,-1):
        if i in(7,8,9,10): continue
        a,b=B[i]; h=b-a; p.show_pdf_page(R(681-e,y-h-e,831+e,y+e),src,0,clip=R(681-e,a-e,831+e,b+e)); y-=h
    top=10
    if mp:
        top=80; g=(.72,.72,.72)
        P=lambda a,b:F.Point(a*k,b*k)
        p.insert_text(P(683,13.2),'LOCATION MAP',fontsize=5.6,fontname='sr',fontfile=reg,color=(.5,.5,.5))
        for a,b,w in((((683,60),(829,34)),0,3.2),(((720,16),(742,78)),0,3.2),(((790,16),(779,78)),0,2.2),(((683,27),(829,20)),0,1.6),(((742,78),(829,58)),0,1.6)):
            p.draw_line(P(*a[0]),P(*a[1]),color=g,width=w*k)
        p.draw_rect(R(750,50,768,60),color=(0,0,0),fill=(1,1,1),width=1.4)
        p.insert_text(P(753.5,56.4),'SITE',fontsize=10,fontname='sb',fontfile='C:/Windows/Fonts/segoeuib.ttf')
        p.draw_line(P(681,80),P(831,80),color=(0,0,0),width=.5*k)
    p.show_pdf_page(R(681.4,top+.4,741.4,top+5),src,0,clip=R(681.4,10.4,741.4,15))
    t0=top+(y-top-125)/2+2; p.show_pdf_page(R(682,t0,830,t0+125),src,0,clip=R(682,15.4,830,140.4))
    p.draw_rect(R(681,10,831,584),color=(0,0,0),width=.7*k); print(round(y-top)); return d
o=F.open(); p=o.new_page(width=1000,height=1030); f='C:/Windows/Fonts/segoeuib.ttf'
for j,(m,s) in enumerate(((1,'A  (recommended)'),(0,'B'))):
    X=20+j*490; p.insert_text(F.Point(X,40),s,fontsize=30,fontname='sb',fontfile=f,color=(.05,.35,.75))
    p.show_pdf_page(F.Rect(X,55,X+470,1020),col(m),0,clip=R(675,6,840,6+165*965/470))
from PIL import Image
q=S+'/11-location-map-A-B.png'; p.get_pixmap(dpi=94).save(q); Image.open(q).convert('RGB').quantize(48).save(q,optimize=True)
