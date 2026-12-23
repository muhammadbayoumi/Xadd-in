"""#1698 part 1: v26's tables above the window's, light and dark in Clay, then Mint's. python compose.py <capture folder> <out folder>
<capture folder> holds v26-light, v26-dark (concept-check/capture_v26.py of 2026-12-22-grid-look/task3, once per colour
scheme) and clay/out, mint/out (task3/capture.ps1 of this head, with Mint added to RebarXScenarios' packs)."""
import os,sys
from PIL import Image,ImageDraw,ImageFont
src,out=sys.argv[1:3]; os.makedirs(out,exist_ok=True); F=ImageFont.truetype('segoeui.ttf',26)
o=lambda *p:Image.open(os.path.join(src,*p)).convert('RGB')
def column(items,ground):
    w=max(i.width for _,i in items)+40; h=sum(i.height+60 for _,i in items)+10
    s=Image.new('RGB',(w,h),ground); d=ImageDraw.Draw(s); y=8
    for t,i in items: d.text((20,y),t,font=F,fill='#888888'); s.paste(i,(20,y+42)); y+=i.height+60
    return s
def join(a,b):
    s=Image.new('RGB',(a.width+b.width,max(a.height,b.height)),'#808080'); s.paste(a,(0,0)); s.paste(b,(a.width,0)); return s
G={'light':'#FAF9F5','dark':'#262624'}
def win(pack,mode,page,h): return o(pack,'out',f'RebarX-{pack}-{mode}-data-{page}-1100x640.png').crop((526,104,1704,h))
for page,concept,h in(('pile-types',['pile-types'],520),('cage',['cage-longitudinal','cage-spiral','cage-rings'],990),('piles',['piles'],560),('pile-caps',[],420)):
    cols=[]
    for m in('light','dark'):
        items=[(f'Concept v26, Clay {m}: '+c,o(f'v26-{m}',f'v26-{c}-table.png')) for c in concept]
        items=[(t,i.crop((0,0,min(i.width,1500),i.height))) for t,i in items]+[(f'Window, Clay {m}',win('clay',m,page,h)),(f'Window, Mint {m}',win('mint',m,page,h))]
        cols.append(column(items,G[m]))
    p=join(*cols); p.save(os.path.join(out,page+'.webp'),quality=88); print(page,p.size)
s=join(*[column([(f'Window, {p.title()} {m}: Settings, the record view',o(p,'out',f'RebarX-{p}-{m}-data-settings-1100x640.png').crop((526,104,1704,700))) for p in('clay','mint')],G[m]) for m in('light','dark')]); s.save(os.path.join(out,'settings.webp'),quality=88)
