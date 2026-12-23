from PIL import Image, ImageDraw, ImageFont
import glob,os
f=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',30)
def pic(k,n): return Image.open(f'cap-{k}/RebarX-{n}.png').convert('RGB')
def sheet(out,items,cols,crop=None):
    ims=[(t,(p.crop((0,0,p.width,min(p.height,crop))) if crop else p)) for t,p in items]
    w=max(p.width for _,p in ims); h=max(p.height for _,p in ims)+50; rows=-(-len(ims)//cols)
    s=Image.new('RGB',(cols*(w+20)+20,rows*(h+20)+20),(120,120,120)); d=ImageDraw.Draw(s)
    for i,(t,p) in enumerate(ims):
        x=20+(i%cols)*(w+20); y=20+(i//cols)*(h+20); d.text((x,y),t,font=f,fill='white'); s.paste(p,(x,y+45))
    s.save(out); print(out,s.size)
P=[('Clay light','light','clay-light'),('Clay dark','dark','clay-dark'),('Mint light','other','mint-light'),('Mint dark','other','mint-dark')]
for z in ('1100x640','600x400'):
    sheet(f'b-{z}.png',[(f'{t}, {z}',pic(k,f'{n}-row-three-types-{z}')) for t,k,n in P],2)
st=[('Not drawn, not chosen','light','clay-light-row-error-not-chosen-1100x640'),('Not drawn, chosen (dark)','dark','clay-dark-row-error-1100x640'),
('Under the pointer (P2)','light','clay-light-row-hover'),('Keyboard focus (dark)','dark','clay-dark-row-focused-1100x640'),('Contrast theme','other','contrast-row-three-types-1100x640'),
('Forty types, the last chosen','light','clay-light-row-forty-types-last-chosen-1100x640'),('Pile types refused','light','clay-light-row-types-refused-1100x640'),('Long mark, its tooltip','light','clay-light-row-long-mark-1100x640')]
sheet('b-states.png',[(t,pic(k,n)) for t,k,n in st],2,560)
