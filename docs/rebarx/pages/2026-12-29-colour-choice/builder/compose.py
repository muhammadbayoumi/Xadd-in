import pathlib,sys
from playwright.sync_api import sync_playwright
D=pathlib.Path(sys.argv[1]).resolve(); O=D.parent/'sheets'; O.mkdir(exist_ok=True)
u=lambda n:(D/(n+'.png')).as_uri()
css='''body{margin:0;padding:28px;background:#fff;color:#202020;font:16px/24px "Segoe UI";width:max-content}
h1{font-size:24px;line-height:32px;margin:0 0 4px}p{margin:0 0 16px;color:#555}.r{display:flex;gap:24px;align-items:flex-start}
.c{display:flex;flex-direction:column;gap:12px}h2{font-size:18px;margin:0}.s{color:#555;margin:0;min-height:48px}img{display:block;border:1px solid #ddd}'''
def fig(n,w): return f'<img src="{u(n)}" style="width:{w}px">'
opts=[('A','A · Each part from a short list','Four lists. Every colour in them has been checked in the six looks.'),
      ('B','B · One ready set','One list: Grey or Coloured. All parts change together.'),
      ('C','C · Any colour','The user types or picks any value. Here a yellow spiral fades on the paper and laps look selected.')]
pages={'options':'<h1>How the user picks the bars’ colours</h1><p>Clay light. The main bars are selected, so they take the theme’s orange. Mock on the real window; nothing is built.</p><div class=r>'+''.join(
 f'<div class=c style="width:620px"><h2>{t}</h2><p class=s>{s}</p>{fig("clay.light-A-open" if k=="A" else f"clay.light-{k}-card",620)}{fig(f"clay.light-{k}",400)}</div>' for k,t,s in opts)+'</div>',
'looks':'<h1>Option A in the three looks, light and dark</h1><p>Spiral Magenta, rings Teal, the rest Standard; the main bars are selected. Laps: Standard is blue in Clay and Mint, ochre in mbi, whose selection is blue.</p>'+''.join('<div class=r style="margin-bottom:24px">'+''.join(
 f'<div class=c><h2>{n} {d}</h2>{fig(f"{i}.{d}-A",300)}</div>' for i,n in(('clay','Clay'),('supabase','Mint'),('mbi','mbi')))+'</div>' for d in('light','dark')),
'mbi-laps':'<h1>mbi: a blue lap beside a blue selection</h1><p>The main bars are selected. Everything else is Standard.</p><div class=r>'+''.join(
 f'<div class=c><h2>{t}, {d}</h2>{fig(f"mbi.{d}-{f}",300)}</div>' for d in('light','dark') for f,t in(('bluelap','Blue laps'),('grey','Ochre laps')))+'</div>',
'cards':'<h1>Option A’s Settings page in the other looks</h1><p></p>'+''.join('<div class=r style="margin-bottom:24px">'+''.join(
 f'<div class=c><h2>{n} {d}</h2>{fig(f"{i}.{d}-A-card",620)}</div>' for i,n in(('clay','Clay'),('supabase','Mint'),('mbi','mbi')))+'</div>' for d in('light','dark'))}
with sync_playwright() as p:
    b=p.chromium.launch(channel='msedge',headless=True); g=b.new_page(viewport={'width':2000,'height':900})
    for n,h in pages.items():
        f=D.parent/(n+'.html'); f.write_text(f'<!doctype html><meta charset=utf-8><style>{css}</style>{h}',encoding='utf8'); g.goto(f.as_uri()); g.locator('body').screenshot(path=str(O/(n+'.png')))
        print(n,g.evaluate('[...document.images].every(i=>i.naturalWidth>0)'))
