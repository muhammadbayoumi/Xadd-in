# Crops each capture to the window and puts the 40 % dim (which the hidden desktop draws opaque) back over the window behind a card.
import os,sys
from PIL import Image, ImageChops
src='shots/all'; out='shots/final'; os.makedirs(out,exist_ok=True)
GREY=(222,222,222)
base={'13-close-one':'05-unsaved','14-close-two':'12-three','15-other-content':'05-unsaved'}
def box(i):
    d=ImageChops.difference(i,Image.new('RGB',i.size,GREY)); return d.getbbox()
for f in sorted(os.listdir(src)):
    i=Image.open(f'{src}/{f}').convert('RGB')
    for k,b in base.items():
        if k in f:
            under=Image.open(f'{src}/'+f.replace(k,b)).convert('RGB')
            dark=under.point(lambda v:int(v*0.6))
            mask=i.convert('L').point(lambda v:255 if v==0 else 0)
            # the card holds no pure black pixel beyond its text; keep the card's own box
            w,h=i.size; px=i.load()
            m=Image.eval(mask,lambda v:255-v); bb=None
            inner=m.crop((60,60,w-60,h-60)).getbbox()
            card=(inner[0]+60,inner[1]+60,inner[2]+60,inner[3]+60)
            c=i.crop(card); i=under.copy(); wb=box(under); i.paste(dark.crop(wb),wb[:2]); i.paste(c,card[:2])
    i.crop(box(i)).save(f'{out}/'+f.replace('ProjectFile-clay-',''))
