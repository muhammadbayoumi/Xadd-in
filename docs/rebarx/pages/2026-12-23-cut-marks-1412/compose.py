import sys,pymupdf
from PIL import Image,ImageDraw,ImageFont
S=sys.argv[1]; O=sys.argv[2]; K=72/25.4
F=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',34)
def page(c,o): return pymupdf.open(f'{S}/o_{c}_{o}/P1 - Sheet 2.pdf')[0]
def cut(p,cl,dpi):
    i=p.get_pixmap(dpi=dpi,clip=pymupdf.Rect(*[v*K for v in cl])); return Image.frombytes('RGB',(i.width,i.height),i.samples)
def sheet(rows,name,cols=2):
    pass
opts=sys.argv[3].split(','); names=dict(T='TODAY',A='1  LINE WITH ARROW',B='2  LINE AND LETTER',C='3  BUBBLE')
where={'01':'sections on sheet 2','11':'sections on sheet 3'}
for kind,dpi in (('close',200),('whole',75)):
    for c in ('01','11'):
        ims=[]
        for o in opts:
            p=page(c,o); w=[b for b in p.get_text('words') if b[4].startswith('ELEVATION')][0]
            ax=[d['rect'] for d in p.get_drawings()]
            # cut A's level from today's print
            q=[b for b in page(c,'T').get_text('words') if b[4]=='A' and 60<b[0]/K<300 and b[1]/K>60]; y=(q[0][1]+q[0][3])/2/K; x0=min(b[0] for b in q)/K; x1=max(b[2] for b in q)/K
            cl=(x0-22,y-22,x1+48,y+20) if kind=='close' else (x0-40,18,x1+66,578)
            ims.append((o,cut(p,cl,dpi)))
        w,h=ims[0][1].size; cols=2 if kind=='close' else len(ims); rows=-(-len(ims)//cols)
        im=Image.new('RGB',(cols*(w+24),rows*(h+70)+60),'white'); d=ImageDraw.Draw(im); d.text((8,6),f'Pile {c}: {where[c]}','#555',font=F)
        for n,(o,q) in enumerate(ims):
            x,y=(n%cols)*(w+24),60+(n//cols)*(h+70); d.text((x+8,y+8),names[o],'black',font=F); im.paste(q,(x,y+56)); d.rectangle((x,y+56,x+w-1,y+55+h),outline='#999')
        im.save(f'{O}/{kind}-{c}.png'); print(kind,c,im.size)
