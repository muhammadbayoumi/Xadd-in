import sys; sys.argv=[sys.argv[0],sys.argv[1]]
src_code=open(sys.argv[1]+'/draw.py',encoding='utf-8').read().split("docs={x:")[0]; exec(src_code)
from PIL import Image
def hidden(kind):
    d=F.open(); p=d.new_page(width=W,height=H); p.show_pdf_page(p.rect,src,0)
    p.draw_rect(R(680.7,9.7,831.3,584.3),color=(1,1,1),fill=(1,1,1),width=0)
    y=584
    for i in range(12,0,-1):
        a,b=B[i]; h=b-a
        extra=155.2 if (kind=='B' and i==2) else 0
        y0=y-h-extra
        p.show_pdf_page(R(681-e,y0-e,831+e,y0+h-(1.0 if extra else -e)),src,0,clip=R(681-e,a-e,831+e,b-(1.0 if extra else -e)),keep_proportion=False)
        p.draw_line(F.Point(681*k,y*k),F.Point(831*k,y*k),color=(0,0,0),width=.5*k)
        y=y0
    p.draw_line(F.Point(681*k,y*k),F.Point(831*k,y*k),color=(0,0,0),width=.5*k)
    p.draw_rect(R(681,10,831,584),color=(0,0,0),width=.7*k); print(kind,round(y-10,1))
    return d
o=F.open(); p=o.new_page(width=1000,height=1060); f='C:/Windows/Fonts/segoeuib.ttf'; blue=(.05,.35,.75)
for j,(x,t) in enumerate((('A','A  (recommended)'),('B','B'))):
    X=20+j*490; d=hidden(x)
    p.insert_text(F.Point(X,40),t,fontsize=30,fontname='sb',fontfile=f,color=blue)
    r=F.Rect(X,55,X+470,1050); hh=470*995/470
    c=R(675,6,840,6+165*995/470); p.show_pdf_page(r,d,0,clip=c)
    s=470/(165*k); yy=lambda mm:55+(mm-6)*k*s
    p.insert_text(F.Point(X+130,yy(85 if x=='A' else 250)),'FREE: 155 mm',fontsize=26,fontname='sb',fontfile=f,color=blue)
q=S+'/3-hidden-box-A-B.png'; p.get_pixmap(dpi=94).save(q); Image.open(q).convert('RGB').quantize(24).save(q,optimize=True)
