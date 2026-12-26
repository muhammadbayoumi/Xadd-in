"""Where a sheet's texts overlap, cross a line or leave the sheet at the CAD file's size and not at the PDF's (#1261).
usage: python -X utf8 sizes.py <name> ...   reads <name>.dxf. A text's box: its Segoe UI width by its capital height."""
import dxf,math,sys,pymupdf
F=pymupdf.Font(fontfile='C:/Windows/Fonts/segoeui.ttf'); CAP=1434/2048
def quad(d,f):
    h=float(d[40])*f; ls=d[1].replace('\\{','{').replace('\\}','}').split('\\P'); a=math.atan2(float(d.get(21,0)),float(d.get(11,1)))
    w=max(F.text_length(l,h/CAP) for l in ls); H=h+(len(ls)-1)*h/.6; at=int(d[71])-1; x0=-w*(at%3)/2; y0=[-H,-H/2,0][at//3]
    c,s=math.cos(a),math.sin(a); X,Y=float(d[10]),float(d[20])
    return [(X+x*c-y*s,Y+x*s+y*c) for x,y in((x0,y0),(x0+w,y0),(x0+w,y0+H),(x0,y0+H))]
def bb(q): return min(p[0] for p in q),min(p[1] for p in q),max(p[0] for p in q),max(p[1] for p in q)
def hit(a,b,m=.05): return a[0]<b[2]-m and b[0]<a[2]-m and a[1]<b[3]-m and b[1]<a[3]-m
def seg(b,p,q,m=.05):   # does the segment pass through the box (Liang-Barsky)?
    t0,t1=0,1
    for d,lo,hi,o in((q[0]-p[0],b[0]+m,b[2]-m,p[0]),(q[1]-p[1],b[1]+m,b[3]-m,p[1])):
        if hi<=lo: return False
        if abs(d)<1e-9:
            if not lo<o<hi: return False
        else:
            u,v=sorted(((lo-o)/d,(hi-o)/d)); t0,t1=max(t0,u),min(t1,v)
            if t0>=t1: return False
    return True
for n in sys.argv[1:]:
    e,_,_=dxf.ents(n+'.dxf'); T=[];S=[]
    for k,p,b in e:
        if b is not None: continue
        d={}
        for c,v in p:d.setdefault(c,v)
        if k=='MTEXT': T.append(d)
        elif k in('DIMENSION','ARC_DIMENSION'):
            if k=='DIMENSION': a=math.atan2(float(d[24])-float(d[23]),float(d[14])-float(d[13]))
            else: a=math.pi/2
            if math.cos(a)<-1e-6: a+=math.pi
            if abs(math.cos(a))<1e-6: a=math.pi/2
            T.append({1:d[1],40:3.5,10:d[11],20:d[21],71:5,11:math.cos(a),21:math.sin(a),8:d[8]})
        elif k in('LWPOLYLINE',):
            q=list(zip([float(v) for c,v in p if c==10],[float(v) for c,v in p if c==20]))
            if int(d.get(70,0))&1:q.append(q[0])
            S+=[(d[8],q[i],q[i+1]) for i in range(len(q)-1)]
        elif k=='CIRCLE' and 'marks' in d[8]:
            r=float(d[40]);q=[(float(d[10])+r*math.cos(i*.2618),float(d[20])+r*math.sin(i*.2618)) for i in range(25)]; S+=[(d[8],q[i],q[i+1]) for i in range(24)]
    def faults(f):
        B=[bb(quad(d,f)) for d in T]; out={}
        for i,a in enumerate(B):
            for j in range(i+1,len(B)):
                if hit(a,B[j]): out[('text',T[i][1],T[j][1],i,j)]=round(min(a[2],B[j][2])-max(a[0],B[j][0]),1),round(min(a[3],B[j][3])-max(a[1],B[j][1]),1)
            ls={l for l,p,q in S if seg(a,p,q)}
            for l in ls: out[('line',T[i][1],l,i)]=tuple(round(v,1) for v in a)
            if a[0]<0 or a[2]>841 or a[1]<0 or a[3]>594: out[('sheet',T[i][1],i)]=tuple(round(v,1) for v in a)
        return out
    big,small=faults(1),faults(CAP); new=[k for k in big if k not in small]
    print('==',n,len(T),'texts; faults at CAD size',len(big),', at PDF size',len(small),', new',len(new))
    for k in new: print('  NEW',k[0],[x[:60] for x in k[1:] if isinstance(x,str)],big[k])
    for k in small: print('  both',k[0],[x[:60] for x in k[1:] if isinstance(x,str)],small[k])
