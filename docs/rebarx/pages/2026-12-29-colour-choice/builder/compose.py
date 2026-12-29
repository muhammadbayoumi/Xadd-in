import pathlib,sys
from playwright.sync_api import sync_playwright
D=pathlib.Path(sys.argv[1]).resolve(); O=D.parent/'sheets'; O.mkdir(exist_ok=True)
u=lambda n:(D/(n+'.png')).as_uri()
css='''body{margin:0;padding:28px;background:#fff;color:#202020;font:16px/24px "Segoe UI";width:max-content}
h1{font-size:24px;line-height:32px;margin:0 0 4px}p{margin:0 0 16px;color:#555}.r{display:flex;gap:24px;align-items:flex-start}
.c{display:flex;flex-direction:column;gap:12px}h2{font-size:18px;margin:0}.s{color:#555;margin:0;min-height:48px}img{display:block;border:1px solid #ddd}'''
def fig(n,w): return f'<img src="{u(n)}" style="width:{w}px">'
opts=[('A','A · Each part from a short list','Three lists. Here: main bars Ochre, spiral Teal, rings Magenta.'),
      ('B','B · One ready set','One list, Grey or Coloured. All the parts change together.'),
      ('C','C · Any colour','Any value. Here a yellow spiral fades and the rings look selected. The picker itself is not drawn.')]
looks=(('clay','Clay'),('supabase','Mint'),('mbi','mbi'))
two=lambda a,b,w: f'<div class=r style="gap:8px">{fig(a,w)}{fig(b,w)}</div>'
pages={'options':'<h1>How the user picks the bars’ colours</h1><p>Clay light. Under each Settings page: nothing selected, then the main bars selected. A mock on the real window; nothing is built.</p><div class=r>'+''.join(
 f'<div class=c style="width:620px"><h2>{t}</h2><p class=s>{s}</p>{fig("clay.light-A-open" if k=="A" else f"clay.light-{k}-card",620)}{two(f"clay.light-{k}-plain",f"clay.light-{k}",304)}</div>' for k,t,s in opts)+'</div>',
**{'looks-'+d:f'<h1>Today’s grey and option A in the three looks, {d}</h1><p>In each pair: nothing selected, then the main bars selected. A: main bars Ochre, spiral Teal, rings Magenta. Laps stay blue.</p>'+''.join(
 '<div class=r style="margin-bottom:24px">'+''.join(f'<div class=c><h2>{n}, {t}</h2>{two(f"{i}.{d}-{k}-plain",f"{i}.{d}-{k}",240)}</div>' for i,n in looks)+'</div>' for k,t in(('grey','Standard'),('A','option A'))) for d in('light','dark')},
'cards':'<h1>Option A’s Settings page in the six looks</h1><p></p>'+''.join('<div class=r style="margin-bottom:24px">'+''.join(
 f'<div class=c><h2>{n} {d}</h2>{fig(f"{i}.{d}-A-card",620)}</div>' for i,n in looks)+'</div>' for d in('light','dark'))}
with sync_playwright() as p:
    b=p.chromium.launch(channel='msedge',headless=True); g=b.new_page(viewport={'width':2000,'height':900})
    for n,h in pages.items():
        f=D.parent/(n+'.html'); f.write_text(f'<!doctype html><meta charset=utf-8><style>{css}</style>{h}',encoding='utf8'); g.goto(f.as_uri()); g.locator('body').screenshot(path=str(O/(n+'.png')))
        print(n,g.evaluate('[...document.images].every(i=>i.naturalWidth>0)'))
