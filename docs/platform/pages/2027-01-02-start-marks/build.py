# Writes index.html, one file with its pictures inside. usage: python -X utf8 build.py [folder of the PNG shots]
import base64, glob, io, os, re, sys
here = os.path.dirname(os.path.abspath(__file__))
if len(sys.argv) > 1:
    from PIL import Image
    for f in glob.glob(os.path.join(sys.argv[1], '*.png')):
        n, i = os.path.basename(f)[:-4], Image.open(f).convert('RGB')
        if n.startswith('side-'): i = i.crop((0, 66, 354, 306))
        i.save(os.path.join(here, 'img', n + '.webp'), lossless=True)
def img(n, alt, w, h):
    data = base64.b64encode(open(os.path.join(here, 'img', n + '.webp'), 'rb').read()).decode()
    return f'<img alt="{alt}" width="{w}" height="{h}" src="data:image/webp;base64,{data}">'
src = open(os.path.join(here, 'draw', 'marks.mjs'), encoding='utf-8').read()
def svg(mark):
    line = re.search(r'^  ' + mark + r': \[(.*)\]', src, re.M)[0]
    out = [f'<path d="{d}"/>' for d in re.findall(r"'(M[^']+)'", line)]
    out += [f'<circle cx="{a}" cy="{b}" r="{r}"/>' for a, b, r in re.findall(r"c\('([\d.]+)', '([\d.]+)', '([\d.]+)'\)", line)]
    if "tag: 'rect'" in line: out.append('<rect x="4" y="2" width="16" height="20" rx="2"/>')
    return '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + ''.join(out) + '</svg>'
best = ' <mark>الموصى به</mark>'
def ribbon(product, mark, tone):
    both = ('rebarx', 'RebarX'), (mark, product)
    return f'<div class="ribbon {tone}">' + ''.join(f'<span>{svg(m)}<bdi>{n}</bdi></span>' for m, n in both) + '</div>'
def marks(product, rows):
    return '<div class="grid">' + ''.join(f'''<article><h3>{n}. {title}{best if n == 1 else ''}</h3><p>{why}</p>
{ribbon(product, m, 'light')}{ribbon(product, m, 'dark')}{img(f'mark-{m}-clay.light', title + '، شاشة البداية فاتح', 1230, 780)}{img(f'mark-{m}-clay.dark', title + '، شاشة البداية غامق', 1230, 780)}
<div class="sides">{img(f'side-{m}-clay.light', title + '، صغيرة جنب اسم المشروع', 354, 240)}{img(f'side-{m}-clay.dark', title + '، صغيرة وغامق', 354, 240)}</div></article>''' for n, (m, title, why) in enumerate(rows, 1)) + '</div>'
def lines(product, rows):
    return '<div class="grid">' + ''.join(f'<article><h3>{n}. <bdi>{text}</bdi>{best if n == 1 else ""}</h3><p>{why}</p>{img(f"line-{product}-{n}", text, 1230, 780)}</article>' for n, (text, why) in enumerate(rows, 1)) + '</div>'
parts = [
 ('ratex-mark', 'علامة <bdi>RateX</bdi>', marks('RateX', [('tag', 'بطاقة السعر', 'بتقول «سعر» من غير كلام، وأوضحهم وهي صغيرة.'), ('bill', 'المقايسة', 'بتقول «قايمة بنود»، بس شبه أي مستند.'), ('calculator', 'الآلة الحاسبة', 'معروفة، بس تفاصيلها بتزحم وهي صغيرة.')])),
 ('ratex-line', 'سطر <bdi>RateX</bdi>', lines('RateX', [('Rates and prices for bills of quantities', 'بكلام المهنة، وبيقول اللي هيتبني في أول نسخة: تحليل سعر البند وتسعير المقايسة.'), ('Prices for the items of a bill', 'أبسط، بس مبيقولش إن فيه تحليل أسعار.'), ('Pricing, tenders and cost control', 'أوسع، بس مراقبة التكلفة لسه مش في الخطة القريبة.')])),
 ('stationx-mark', 'علامة <bdi>StationX</bdi>', marks('StationX', [('bridge', 'كوبري', 'بتقول الشغل على إيه من أول نظرة، وواضحة وهي صغيرة.'), ('stations', 'محور طريق عليه محطات', 'أقرب لاسم البرنامج، بس محتاجة حد عارف يعني إيه محطات.'), ('route', 'مسار بين نقطتين', 'شكل معروف، بس شبه علامة الخرايط والمشاوير.')])),
 ('stationx-line', 'سطر <bdi>StationX</bdi>', lines('StationX', [('Bridge geometry along a road', 'نفس الكلام الموجود في البرنامج النهارده.'), ('Stations, levels and coordinates of bridges', 'بيقول النتايج نفسها، بس أطول ومن غير كلمة الطريق.')])),
]
page = '''<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>علامات وسطور البداية</title>
<meta name="claude:search" content="Choices for the icon and the one-line description of two desktop products, RateX and StationX, in Arabic. Each icon is drawn on a ribbon button, on the start screen and small beside a project name, in light and dark. A design comparison page with four sections.">
<link href="https://fonts.googleapis.com/css2?family=IBM+Plex+Sans+Arabic:wght@400;600&display=swap" rel="stylesheet"><style>
:root{color-scheme:light dark;--bg:light-dark(#e9eaec,#141517);--ink:light-dark(#000,#f1f1f2);--soft:light-dark(#4a4c50,#b4b6bb);--line:light-dark(#c9cbcf,#3a3c41);--dot:#ff4f00}
:root[data-theme=light]{color-scheme:light}:root[data-theme=dark]{color-scheme:dark}
*{box-sizing:border-box;min-width:0}body{margin:0;background:var(--bg);color:var(--ink);font:17px/1.7 "IBM Plex Sans Arabic","Segoe UI",Tahoma,sans-serif;overflow-x:clip}
header,section{padding:clamp(26px,3vw,46px) max(3vw,16px);max-width:1700px;margin:auto}section{border-top:1px solid var(--line)}
h1{font-size:clamp(30px,4vw,44px);line-height:1.25;margin:0 0 10px}h2{font-size:clamp(24px,2.6vw,32px);margin:0 0 14px}h3{font-size:19px;margin:0;min-height:3.4em}p{margin:0 0 12px;max-width:70ch}.note{color:var(--soft);font-size:15px}
mark{background:var(--dot);color:#000;font-size:14px;padding:2px 10px;border-radius:99px;white-space:nowrap}
.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,330px),1fr));gap:22px}
.grid p{min-height:3.4em;margin:0}.grid article{display:grid;grid-template-rows:auto auto;align-content:start;gap:8px}
img{display:block;width:100%;height:auto;border:1px solid var(--line);border-radius:8px}.sides{display:grid;grid-template-columns:1fr 1fr;gap:8px}
.ribbon{direction:ltr;display:flex;gap:8px;padding:8px 14px;border:1px solid var(--line);border-radius:8px;font:13px "Segoe UI",sans-serif}.ribbon span{display:grid;justify-items:center;gap:4px;width:72px}.ribbon svg{width:32px;height:32px}
.light{background:#f3f3f3;color:#1a1a1a}.dark{background:#2b2b2b;color:#f2f2f2}
</style></head><body><header><h1>علامة وسطر لكل برنامج</h1><p>العلامة بتظهر في تلات أماكن: زرار البرنامج في Excel، ونص شاشة البداية، وصغيرة جنب اسم المشروع. والسطر بيظهر تحت اسم البرنامج في شاشة البداية. <bdi>RebarX</bdi> علامته موجودة، فهي هنا للمقارنة.</p>
<p class="note">النافذة صور من صفحتها الحقيقية. زرار Excel رسم توضيحي. أسامي المشاريع أمثلة، ومفيش حاجة اتبنت.</p></header>
''' + ''.join(f'<section id="{i}"><h2>{t}</h2>{b}</section>' for i, t, b in parts) + '</body></html>'
open(os.path.join(here, 'index.html'), 'w', encoding='utf-8', newline='\n').write(page)
print(len(page), page.count('data:image'))
