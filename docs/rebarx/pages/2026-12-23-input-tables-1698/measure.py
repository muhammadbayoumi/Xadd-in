"""Measures v26's input tables in Edge, light and dark: colours composited over what lies beneath, boxes in CSS px."""
import json, sys, os
from playwright.sync_api import sync_playwright
ROOT, OUT = sys.argv[1], sys.argv[2]
URL = "file:///" + ROOT + "/docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html"
JS = r"""
()=>{
const P=c=>{const m=c.match(/rgba?\(([^)]+)\)/);if(m){const a=m[1].split(/[ ,\/]+/).filter(Boolean).map(Number);return[a[0],a[1],a[2],a[3]===undefined?1:a[3]]}
 const s=c.match(/color\(srgb ([^)]+)\)/);if(s){const a=s[1].split(/[ \/]+/).filter(Boolean).map(Number);return[a[0]*255,a[1]*255,a[2]*255,a[3]===undefined?1:a[3]]}return[0,0,0,0]};
const over=(u,o)=>[0,1,2].map(i=>o[i]*o[3]+u[i]*(1-o[3])).concat(1);
const hex=c=>'#'+c.slice(0,3).map(x=>Math.round(x).toString(16).padStart(2,'0')).join('').toUpperCase();
const ground=el=>{const L=[];for(let e=el;e;e=e.parentElement)L.push(P(getComputedStyle(e).backgroundColor));let g=[255,255,255,1];for(const c of L.reverse())g=over(g,c);return g};
const d=(el,rel)=>{if(!el)return null;const c=getComputedStyle(el),r=el.getBoundingClientRect(),g=ground(el),b=rel&&rel.getBoundingClientRect();
 const o={ground:hex(g),text:hex(over(g,P(c.color))),font:c.fontSize+' '+c.fontWeight+(c.fontStyle!=='normal'?' '+c.fontStyle:''),fam:c.fontFamily.split(',')[0],w:+r.width.toFixed(2),h:+r.height.toFixed(2),pad:c.padding,rad:c.borderRadius,align:c.textAlign,opacity:c.opacity};
 const pg=el.parentElement?ground(el.parentElement):g;
 for(const s of['Top','Right','Bottom','Left']){const w=parseFloat(c['border'+s+'Width']);if(w)o['b'+s]=w+' '+c['border'+s+'Style']+' '+hex(over(g,P(c['border'+s+'Color'])))}
 if(c.boxShadow!=='none')o.shadow=c.boxShadow;if(b){o.dx=+(r.x-b.x).toFixed(2);o.dy=+(r.y-b.y).toFixed(2);o.right=+(b.right-r.right).toFixed(2)}return o};
const main=document.querySelector('#main'),out=[];
for(const t of main.querySelectorAll('.tbl')){let hid=[];for(let e=t;e&&e!==main;e=e.parentElement)if(getComputedStyle(e).display==='none'){hid.push([e,e.hidden,e.style.display]);e.hidden=false;e.style.display='block'}const tb=t.querySelector('table');if(!tb)continue;const rows=[...tb.querySelectorAll('tbody tr')];
 const cur=rows.find(r=>r.getAttribute('aria-current')==='true'),rest=rows.find(r=>r.getAttribute('aria-current')!=='true'&&!r.classList.contains('addrow')),add=rows.find(r=>r.classList.contains('addrow'));
 const cells=r=>r?[...r.children].map(x=>d(x)):null;
 const x=(rest||cur)&&(rest||cur).querySelector('button.ib');const inp=(rest||cur)&&(rest||cur).querySelector('input.in');const bd=main.querySelector('.badge');
 out.push({headers:[...tb.querySelectorAll('thead th')].map(h=>h.textContent+' ['+d(h).align+' '+d(h).w+']'),card:d(t,main),overflow:[t.scrollWidth,t.clientWidth],th:d(tb.querySelector('thead th')),
  rowRest:rest&&d(rest),cellRest:rest&&cells(rest)[1],lastRowCell:rows.length&&d(rows[rows.length-1].children[1]),rowCur:cur&&d(cur),cellCur:cur&&cells(cur)[1],first:rest&&d(rest.children[0]),
  add:add&&{cells:cells(add),text:add.textContent},x:x&&d(x,x.closest('td')),xsvg:x&&x.querySelector('svg')&&d(x.querySelector('svg'),x),xIsLast:x&&x.closest('td')===x.closest('tr').lastElementChild,input:inp&&d(inp,inp.closest('td')),
  titleGap:t.previousElementSibling?+(t.getBoundingClientRect().y-t.previousElementSibling.getBoundingClientRect().bottom).toFixed(2):null,
  der:d(tb.querySelector('td.der, td .der')),inh:d(tb.querySelector('td.inh')),mo:d(tb.querySelector('td.mo')),wasHidden:hid.length});for(const[e,h,q]of hid){e.hidden=h;e.style.display=q}}
const bs=[...main.querySelectorAll('.tbl .badge')].slice(0,3).map(b=>{const o=d(b);const q=getComputedStyle(b,'::before');o.words=b.textContent;o.dot=q.width+' '+hex(over(ground(b),P(q.backgroundColor)));o.gap=getComputedStyle(b).gap;return o});
const t=main.querySelector('.th')&&main.querySelector('.th').getBoundingClientRect();
return{mainPad:getComputedStyle(main).padding,mainGap:getComputedStyle(main).gap,mainGround:hex(ground(main)),tables:out,badges:bs,title:d(main.querySelector('.th h2')),swatch:d(main.querySelector('.th .sw'))}}
"""
STATES={"types":["#recog"],"cage":['[data-el="Pile"]'],"piles":["#recog",'#side [data-pg="piles"]']}
res={}
with sync_playwright() as p:
    b=p.chromium.launch(channel="msedge")
    for theme in sys.argv[3:]:
        for name,clicks in STATES.items():
            pg=b.new_page(viewport={"width":1600,"height":1100},color_scheme=theme,device_scale_factor=1.5)
            pg.goto(URL,wait_until="load")
            pg.evaluate("t=>document.documentElement.dataset.theme=t",theme)
            for s in clicks:
                if not pg.evaluate("s=>{const e=document.querySelector(s);if(e)e.click();return !!e}",s): print("MISSING",name,s)
            pg.wait_for_timeout(250)
            res[theme+"-"+name]=pg.evaluate(JS)
            res[theme+"-"+name]["look"]=pg.evaluate("()=>document.querySelector('#win,.win').dataset.look")
            pg.locator("#main").screenshot(path=os.path.join(OUT,f"v26-{theme}-{name}.png"))
            # the x under the pointer
            x=pg.locator("#main .tbl button.ib:not([aria-disabled=true]):visible").first
            if x.count():
                x.scroll_into_view_if_needed(timeout=3000); x.hover(timeout=3000)
                res[theme+"-"+name]["xHover"]=x.evaluate("e=>[getComputedStyle(e).backgroundColor,getComputedStyle(e).color]")
            pg.close()
    b.close()
json.dump(res,open(os.path.join(OUT,f"measured-{sys.argv[3]}.json"),"w",encoding="utf-8"),indent=1,ensure_ascii=False)
for k,v in res.items():
    print("=====",k,v["look"],"pad",v["mainPad"],"gap",v["mainGap"],"ground",v["mainGround"],"xHover",v.get("xHover"))
    if v["badges"]: print("badges",json.dumps(v["badges"],ensure_ascii=False))
    print("title",v["title"])
    for t in v["tables"]:
        for f in t:
            if t[f] is not None: print("  ",f,":",json.dumps(t[f],ensure_ascii=False)[:560])
        print("  --")
