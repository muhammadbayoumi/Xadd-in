import sys
import pymupdf,glob,os
from PIL import Image,ImageDraw,ImageFont
W=sys.argv[1]
for n in ("01-simple-pile","16-bundled-bars"):
    ims=[]
    for b in ("mainbin","newbin"):
        q=pymupdf.open(sorted(glob.glob(os.path.join(W,"cases-"+b,n,"*Sheet 2.pdf")))[0])[0].get_pixmap(matrix=pymupdf.Matrix(1.1,1.1)); ims.append(Image.frombytes("RGB",(q.width,q.height),q.samples))
    w,h=ims[0].size; o=Image.new("RGB",(w,2*h+120),"white"); d=ImageDraw.Draw(o); f=ImageFont.truetype("segoeui.ttf",40)
    d.text((20,2),"BEFORE",fill="#b00020",font=f); o.paste(ims[0],(0,60)); d.text((20,h+62),"AFTER",fill="#006b3c",font=f); o.paste(ims[1],(0,h+120)); o.save(os.path.join(W,"before-after-%s.png"%n[:2])); print(o.size)
