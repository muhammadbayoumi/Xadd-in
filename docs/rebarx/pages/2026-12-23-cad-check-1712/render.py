"""Draws a DXF's entities (blocks of dimensions included) to a PDF page of paper millimetres, then compares its picture with the RebarX PDF's."""
import dxf,math,sys,pymupdf,numpy as np
from PIL import Image,ImageFilter
K=72/25.4; H=594
FONT=pymupdf.Font(fontfile='C:/Windows/Fonts/segoeui.ttf'); CAP=1434/2048; NOTEXT=len(sys.argv)>2 and sys.argv[1]=='-n'
def P(x,y): return pymupdf.Point(x*K,(H-y)*K)
def groups(p,*starts): pass
def draw(f,out):
    e,t,_=dxf.ents(f); lw={dict(p)[2]:int(dict(p)[370])/100 for k,p,b in t if k=='LAYER'}
    blocks={}; 
    for x in e:
        if x[2] is not None: blocks.setdefault(x[2],[]).append(x)
    doc=pymupdf.open(); page=doc.new_page(width=841*K,height=594*K); miss={}
    def one(k,p):
        d={}
        for c,v in p: d.setdefault(c,v)
        w=int(d.get(370,-1)); w=w/100 if w>=0 else lw.get(d.get(8),.25); w=max(w,.05)*K
        dash='[%f %f] 0'%(1.5875*K,1.0583*K) if d.get(6)=='RX-DASHED' else None
        s=page.new_shape()
        if k=='LWPOLYLINE':
            xs=[float(v) for c,v in p if c==10]; ys=[float(v) for c,v in p if c==20]
            assert not any(c==42 and float(v) for c,v in p)
            pts=[P(a,b) for a,b in zip(xs,ys)]
            s.draw_polyline(pts); s.finish(width=w,dashes=dash,closePath=bool(int(d.get(70,0))&1),lineCap=0)
        elif k=='LINE': s.draw_line(P(float(d[10]),float(d[20])),P(float(d[11]),float(d[21]))); s.finish(width=w,dashes=dash)
        elif k in('CIRCLE','ARC'):
            a,b=(float(d.get(50,0)),float(d.get(51,360))) if k=='ARC' else (0,360)
            if b<=a:b+=360
            cx,cy,r=float(d[10]),float(d[20]),float(d[40]); n=max(8,int((b-a)*2))
            s.draw_polyline([P(cx+r*math.cos(math.radians(a+(b-a)*i/n)),cy+r*math.sin(math.radians(a+(b-a)*i/n))) for i in range(n+1)]); s.finish(width=w,dashes=dash,closePath=False)
        elif k=='HATCH':
            i=next(j for j,(c,v) in enumerate(p) if c==91); loops=[];cur=None;edge=None
            j=i
            while j<len(p) and p[j][0]!=75:
                c,v=p[j]
                if c==92: cur=[];loops.append((int(v),cur))
                elif c==10 and int(loops[-1][0])&2: cur.append(P(float(v),float(p[j+1][1])))
                elif c==72 and not int(loops[-1][0])&2 and v.strip()=='2':
                    q=dict(p[j+1:j+7]); cx,cy,r=float(q[10]),float(q[20]),float(q[40]); cur.extend(P(cx+r*math.cos(a/36*math.pi),cy+r*math.sin(a/36*math.pi)) for a in range(72))
                j+=1
            for _,l in loops: s.draw_polyline(l+[l[0]])
            col=int(d[420]) if 420 in d else 0; rgb=((col>>16&255)/255,(col>>8&255)/255,(col&255)/255)
            op=1-(255-(int(d[440])&255))/255 if 440 in d else 1
            if d.get(70)=='1': s.finish(fill=rgb,color=None,even_odd=True,fill_opacity=op,width=0)
            else: miss['pattern hatch '+d.get(2,'')]=miss.get('pattern hatch '+d.get(2,''),0)+1; s.finish(width=.01)
        elif k=='MTEXT':
            if NOTEXT: return
            h=float(d[40]); fs=h/CAP*K; ang=math.atan2(float(d.get(21,0)),float(d.get(11,1))); tx=d.get(3,'')+d[1]
            for a,b in(('\\\\','\\'),('\\{','{'),('\\}','}')): tx=tx.replace(a,b)
            L=tx.split('\\P'); at=int(d[71]); x,y=float(d[10]),float(d[20]); lh=h/.6*1.0
            tot=h+(len(L)-1)*lh; v=(at-1)//3; top={0:0,1:tot/2,2:tot}[v]
            for q,line in enumerate(L):
                wd=FONT.text_length(line,fs)/K; dx=-wd*((at-1)%3)/2; dy=top-h-q*lh
                X=x+dx*math.cos(ang)-dy*math.sin(ang);Y=y+dx*math.sin(ang)+dy*math.cos(ang)
                s.insert_text(P(X,Y),line,fontname='seg',fontfile='C:/Windows/Fonts/segoeui.ttf',fontsize=fs,morph=(P(X,Y),pymupdf.Matrix(math.degrees(ang))))
        elif k in('DIMENSION','ARC_DIMENSION'):
            for kk,pp,_ in blocks.get(d.get(2),[]): one(kk,pp)
            return
        else: miss[k]=miss.get(k,0)+1; return
        s.commit()
    for k,p,b in e:
        if b is None and k not in('ENDSEC','VIEWPORT'): one(k,p)
    doc.save(out); return miss
def pic(f,dpi=150):
    pg=pymupdf.open(f)[0]; print(f,pg.rect.width/K,pg.rect.height/K); q=pg.get_pixmap(dpi=dpi,colorspace='gray'); return Image.frombytes('L',(q.width,q.height),q.samples)
if __name__=='__main__':
  for n in [x for x in sys.argv[1:] if x!='-n']:
    print('not drawn:',draw(n+'.dxf',n+'_mine.pdf'))
    
    if NOTEXT:
        q=pymupdf.open(n+'.pdf'); g=q[0]
        for blk in g.get_text('dict')['blocks']:
            for l in blk.get('lines',[]): 
                pass
        import re as _re
        for x in g.get_contents():
            q.update_stream(x,_re.sub(rb'BT\b.*?\bET\b',b'',q.xref_stream(x),flags=_re.S))
        q.save(n+'_notext.pdf')
    a,b=pic(n+('_notext' if NOTEXT else '')+'.pdf'),pic(n+'_mine.pdf'); 
    if a.size!=b.size: b=b.resize(a.size)
    near=lambda im:np.array(im.filter(ImageFilter.MinFilter(7)))<150
    A,B=np.array(a),np.array(b); onlyA=(A<110)&~near(b); onlyB=(B<110)&~near(a)
    print(n,'dark in PDF',(A<110).sum(),'only PDF',onlyA.sum(),'only DXF',onlyB.sum())
    o=np.stack([np.minimum(255,(A//2)+127)]*3,-1).astype('uint8'); o[onlyA]=(255,0,0); o[onlyB]=(0,0,255)
    Image.fromarray(o).save(n+('_lines' if NOTEXT else '')+'_diff.png')
