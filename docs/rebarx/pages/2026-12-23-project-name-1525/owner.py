import pymupdf
F=pymupdf.Font(fontfile='C:/Windows/Fonts/segoeui.ttf'); CAP=1434/2048
w=lambda t,cap:F.text_length(t,cap/CAP)
def even(t,cap,room,most):
    ws=t.split()
    def g(r):
        o=[]
        for x in ws:
            if o and w(o[-1]+' '+x,cap)<=r: o[-1]+=' '+x
            else:o.append(x)
        return o if all(w(l,cap)<=room+1e-9 for l in o) else None
    a=g(room)
    if not a or len(a)>most: return None
    lo,hi=0,room
    for _ in range(40):
        m=(lo+hi)/2;h=g(m)
        if h and len(h)<=len(a): hi=m
        else: lo=m
    return g(hi)
def fit(t,room,height,full,most,pitch=1.5,least=1.8,step=.1):
    cap=full
    while True:
        n=[k for k in range(1,most+1) if cap*(1+pitch*(k-1))<=height+1e-9]
        r=even(t,cap,room,max(n)) if n else None
        if r: return round(cap,2),r
        if cap<=least+1e-9: return None
        cap=max(least,round(cap-step,2))
if __name__=='__main__':
    N={'short':'Ministry of Transport','mid':'Al Example Real Estate Development and Investment Company','long':'General Authority for Example Roads, Bridges and Ports of the Eastern Region','vlong':'The Example Holding Company for Industrial Development, Infrastructure and Logistics Services (Closed Joint Stock Company) and Partners'}
    for k,t in N.items():
        print(k,len(t),'width at 2.5:',round(w(t,2.5),1),'->',fit(t,69,4.6,2.5,2))
    t=N['vlong']; print('about chars: one line 2.5',int(69/(w(t,2.5)/len(t))),' one line 1.8',int(69/(w(t,1.8)/len(t))),' two lines 1.8',int(138/(w(t,1.8)/len(t))))
