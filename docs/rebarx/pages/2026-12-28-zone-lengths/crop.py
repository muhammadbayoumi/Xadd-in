import pymupdf,os
from PIL import Image,ImageDraw,ImageFont
k = 72 / 25.4; O = "."  # reads zc/<case><way>/P1 - Sheet 2.pdf, printed by the cases harness with ZC=A, B or C
T={'0':'Today','A':'A: name and length together, beside the line','B':'B: as today, lines farther apart','C':'C: name and length in a break of the line'}
F=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',44)
for c,b in (('26',(68,272,132,372)),('27',(68,152,132,262))):
    ims=[]
    for m in '0ABC':
        p=pymupdf.open(f'zc/{c}{m}/P1 - Sheet 2.pdf')[0]
        x=p.get_pixmap(dpi=440,clip=pymupdf.Rect(*[v*k for v in b])); im=Image.frombytes('RGB',(x.width,x.height),x.samples)
        o=Image.new('RGB',(im.width,im.height+80),'white'); o.paste(im,(0,80)); ImageDraw.Draw(o).text((16,12),T[m],font=F,fill='black')
        o.save(f'{O}/case-{c}-{"today" if m=="0" else m}.png'); ims.append(o.resize((o.width//2,o.height//2)))
    for i in ims: s.paste(i,(x,0)); x+=i.width+10
