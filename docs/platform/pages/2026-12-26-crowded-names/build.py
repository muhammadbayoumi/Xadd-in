"""The three ways to write the names of a crowded site plan, side by side with concept v26 (#2144).

Run `python build.py`: it puts p24.svg and p120.svg, which SitePlan and SceneSvg drew, and the concept's own drawing of the
same sites into page.html, and writes index.html.
"""
import json,os
d=os.path.dirname(os.path.abspath(__file__))
def v26(count,across,step):
    R=[('P%d'%(i+1),'P1',step*(i%across),step*(i//across)) for i in range(count)]
    x1=max(r[2] for r in R); y1=max(r[3] for r in R); sc=min(300/max(x1,1),180/max(y1,1))
    return '<svg viewBox="0 0 380 260" style="color:var(--drawing-annotation)"><g fill="none" stroke="currentColor" stroke-width="1.2">'+''.join('<circle cx="%.2f" cy="%.2f" r="9"/>'%(40+r[2]*sc,220-r[3]*sc) for r in R)+'<path d="M20 240H360M20 240V20" stroke-dasharray="3 3"/></g><g font-size="10.5" fill="currentColor">'+''.join('<text x="%.2f" y="%.2f">%s · %s</text>'%(52+r[2]*sc,216-r[3]*sc,r[0],r[1]) for r in R)+'<text x="330" y="254">E</text><text x="6" y="26">N</text></g></svg>'
sites={k:dict(svg=open(d+'/'+k+'.svg',encoding='utf-8').read(),v26=v26(*a)) for k,a in (('p24',(24,6,3.6)),('p120',(120,12,2.4)))}
open(d+'/index.html','w',encoding='utf-8').write(open(d+'/page.html',encoding='utf-8').read().replace('/*SITES*/',json.dumps(sites,ensure_ascii=False)))
