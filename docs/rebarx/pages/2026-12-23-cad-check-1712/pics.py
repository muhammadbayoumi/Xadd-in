"""The three pictures of #1712's faults, from the plots."""
import pymupdf
MM=72/25.4
def pic(out,clip,cols,dpi):
    c=pymupdf.Rect(*[v*MM for v in clip]); ims=[(t,pymupdf.open(f)[0].get_pixmap(dpi=dpi,clip=c)) for t,f in cols]
    w,h=ims[0][1].width,ims[0][1].height; d=pymupdf.open(); p=d.new_page(width=(w+24)*len(ims),height=h+50)
    for i,(t,m) in enumerate(ims):
        x=i*(w+24)+12; p.insert_text((x,28),t,fontsize=20,fontname='hebo'); p.insert_image(pymupdf.Rect(x,42,x+w,42+h),pixmap=m); p.draw_rect(pymupdf.Rect(x,42,x+w,42+h),color=(.6,.6,.6))
    p.get_pixmap().save(out)
A='../acad/c01.pdf'
pic('concrete.png',(10,20,400,590),[("RebarX's PDF",A),('DWG plotted, as exported','c01_dwg.pdf'),("DXF, Plot transparency on",'c01_on.pdf')],40)
pic('dimensions.png',(415,250,535,455),[("RebarX's PDF",A),('DWG plotted','c01_dwg.pdf')],110)
pic('dashes.png',(418,264,524,292),[("RebarX's PDF",A),('DWG plotted','c01_dwg.pdf'),('With the linetype flag','c01_gen.pdf')],110)
