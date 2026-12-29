import sys
exec(open(sys.argv[1]+'/draw.py',encoding='utf-8').read().split("docs={x:")[0])
from PIL import Image
def col(skip):
    d=F.open(); p=d.new_page(width=W,height=H); p.show_pdf_page(p.rect,src,0)
    p.draw_rect(R(680.7,9.7,831.3,584.3),color=(1,1,1),fill=(1,1,1),width=0); y=584
    for i in range(12,0,-1):
        if i in skip: continue
        a,b=B[i]; h=b-a; p.show_pdf_page(R(681-e,y-h-e,831+e,y+e),src,0,clip=R(681-e,a-e,831+e,b+e)); y-=h
    h=B[0][1]-B[0][0]; space=y-10; print(skip,round(space,1))
    p.show_pdf_page(R(681.4,10.4,741.4,15),src,0,clip=R(681.4,10.4,741.4,15))
    top=10+(space-h)/2+5
    p.show_pdf_page(R(682,top,830,top+125),src,0,clip=R(682,15.4,830,140.4))
    p.draw_rect(R(681,10,831,584),color=(0,0,0),width=.7*k); return d
o=F.open(); p=o.new_page(width=1000,height=1700); f='C:/Windows/Fonts/segoeuib.ttf'
for j,(x,s,t) in enumerate((('A',(7,8,9,10),'A  (recommended)'),('B',(),'B'))):
    X=20+j*490; p.insert_text(F.Point(X,40),t,fontsize=30,fontname='sb',fontfile=f,color=(.05,.35,.75))
    p.show_pdf_page(F.Rect(X,55,X+470,1690),col(s),0,clip=R(675,8,840,586))
q=S+'/5-empty-boxes-A-B.png'; p.get_pixmap(dpi=94).save(q); Image.open(q).convert('RGB').quantize(24).save(q,optimize=True)
