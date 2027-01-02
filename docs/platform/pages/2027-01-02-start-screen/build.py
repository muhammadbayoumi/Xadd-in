# Writes index.html from the pictures in img/, which draw/shot.mjs takes. usage: python -X utf8 build.py
import os, html
here = os.path.dirname(os.path.abspath(__file__))
names = {'rebarx': 'RebarX', 'ratex': 'RateX', 'stationx': 'StationX'}
used = set()
def pic(file, words):
    assert os.path.exists(os.path.join(here, 'img', file + '.webp')), file
    used.add(file + '.webp')
    return f'<figure><a href="img/{file}.webp"><img src="img/{file}.webp" width="1290" height="840" loading="lazy" alt="{html.escape(words)}"></a><figcaption>{words}</figcaption></figure>'
def three(files): return '<div class="three">' + ''.join(files) + '</div>'
def option(n, title, words, good, bad, best=False):
    rows = ''.join(three([pic(f'o{n}-{p}-clay.{look}', f'<bdi>{names[p]}</bdi>، {ar}') for p in names]) for look, ar in (('light', 'فاتح'), ('dark', 'غامق')))
    return f'''<section class="band{' best' if best else ''}" id="option-{n}"><h2>{n}. {title}{' <mark>الموصى به</mark>' if best else ''}</h2><p>{words}</p>{rows}
<div class="two"><div><h3>المكسب</h3><ul>{''.join(f'<li>{g}</li>' for g in good)}</ul></div><div><h3>مين بيتنازل عن إيه</h3><ul>{''.join(f'<li>{b}</li>' for b in bad)}</ul></div></div></section>'''
body = option(1, 'صفحة واحدة، وفيها مكان للبرنامج', 'نفس الصفحة في التلاتة، والمشاريع الأخيرة على الشمال. البرنامج اللي محتاج بداية خاصة بيه بيحطها في مكان ثابت في النص. النهارده <bdi>RateX</bdi> بس اللي محتاجه: تكتب البند وتدوس Enter، والمشروع يتعمل والبند أول صف فيه.',
  ['شكل واحد وأزرار واحدة، ومن غير ما <bdi>RateX</bdi> يخسر أسرع بداية ليه.', 'لو <bdi>RebarX</bdi> أو <bdi>StationX</bdi> احتاج بداية خاصة بعدين، مكانها جاهز.', 'قريبة من نافذة Claude: الكتابة في النص، والشغل القديم في القايمة الجانبية.'],
  ['<bdi>RebarX</bdi>: جملة «Start or open a project» بيحل مكانها اسم البرنامج ووصفه. الأزرار زي ما هي.', '<bdi>RateX</bdi>: سؤال «What do you want to price?» بيحل مكانه اسمه ووصفه. مكان الكتابة باقي.', '<bdi>StationX</bdi>: مفيش. دي الصفحة اللي اخترتها له.'], True)
body += option(2, 'نفس الصفحة بالظبط في التلاتة', 'زرارين بس في كل برنامج: Open… وNew project. المشاريع الأخيرة على الشمال.',
  ['أبسط حاجة تتبني وتتفهم.', 'مفيش أي فرق بين البرامج غير الاسم والوصف.'],
  ['<bdi>RateX</bdi>: الكتابة من أول شاشة. هتدوس New project الأول، وبعدها تكتب البند في الجدول. يعني ضغطة زيادة كل مرة.', '<bdi>RebarX</bdi>: نفس اللي في الاختيار 1.', '<bdi>StationX</bdi>: مفيش.'])
body += option(3, 'المشاريع الأخيرة في نص الصفحة', 'الزرارين فوق، وتحتهم آخر المشاريع بالمكان والتاريخ. القايمة الجانبية مفيهاش مشاريع قديمة.',
  ['بتشوف مكان الملف وتاريخه من غير ما تقف عليه.', 'في الشاشة الصغيرة المشاريع الأخيرة بتفضل ظاهرة.'],
  ['<bdi>RateX</bdi>: الكتابة من أول شاشة، زي الاختيار 2.', 'التلاتة: بعد ما تفتح مشروع، القديم مش بيبقى قدامك. لازم تفتح Projects الأول.', 'أول مرة، ومفيش مشاريع، الصفحة بتبقى هي الاختيار 2.'])
states = [('first-rebarx', 'أول مرة: مفيش مشاريع، فمفيش قايمة Recent'), ('typing', '<bdi>RateX</bdi> وانت بتكتب'), ('others', 'ضغطت <bdi>RateX</bdi> ومشروع <bdi>RebarX</bdi> مفتوح: بداية <bdi>RateX</bdi> هي اللي تظهر'),
  ('gone', 'ملف اتنقل أو اتمسح'), ('slow', 'ملف بيتأخر في الفتح'), ('contrast', 'ألوان Windows عالية التباين')]
small = [(f'small-{p}', f'<bdi>{names[p]}</bdi>، أصغر مقاس للنافذة') for p in names]
looks = [(f'mbi-{p}', f'<bdi>{names[p]}</bdi>، شكل mbi الفاتح') for p in names] + [(f'mbid-{p}', f'<bdi>{names[p]}</bdi>، شكل mbi الغامق') for p in names]
page = '''<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>شاشة بداية واحدة</title>
<meta name="claude:search" content="Three options for one shared start screen (welcome screen) of three desktop products, RebarX, RateX and StationX, drawn side by side in light and dark, in Arabic. It compares what each option gains and gives up, and shows the empty, error, loading and small-window states. A design comparison page.">
<link href="https://fonts.googleapis.com/css2?family=IBM+Plex+Sans+Arabic:wght@400;500;600&display=swap" rel="stylesheet">
<style>
:root{color-scheme:light dark;--bg:light-dark(#e9eaec,#141517);--card:light-dark(#fff,#1f2023);--ink:light-dark(#000,#f1f1f2);--soft:light-dark(#4a4c50,#b4b6bb);--line:light-dark(#c9cbcf,#3a3c41);--dot:#ff4f00}
:root[data-theme=light]{color-scheme:light}:root[data-theme=dark]{color-scheme:dark}
*{box-sizing:border-box;min-width:0}
body{margin:0;background:var(--bg);color:var(--ink);font:17px/1.7 "IBM Plex Sans Arabic","Segoe UI",Tahoma,sans-serif;overflow-x:clip}
.band{padding-block:clamp(28px,3.5vw,52px);padding-inline:max(3vw,16px);max-width:1800px;margin:auto}
.band+.band{border-top:1px solid var(--line)}
h1{font-size:clamp(32px,4vw,46px);line-height:1.2;font-weight:600;margin:0 0 12px}
h2{font-size:clamp(24px,2.6vw,32px);line-height:1.35;font-weight:600;margin:0 0 8px}
h3{font-size:18px;font-weight:600;margin:0 0 4px}
p{max-width:70ch;margin:0 0 16px}
mark{background:var(--dot);color:#000;font-size:15px;font-weight:600;padding:3px 12px;border-radius:99px;white-space:nowrap;vertical-align:middle}
.three{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:14px;margin-bottom:14px}
figure{margin:0}img{display:block;width:100%;height:auto;border:1px solid var(--line);border-radius:8px}
a:focus-visible{outline:3px solid var(--dot);outline-offset:3px;border-radius:8px}
figcaption{font-size:14px;color:var(--soft);padding:4px 2px}
.two{display:grid;grid-template-columns:1fr 1fr;gap:14px 40px;margin-top:10px}
ul{margin:0;padding-inline-start:20px}li{margin-bottom:4px}
.note{color:var(--soft);font-size:15px}
dialog{width:min(1290px,96vw);max-width:none;padding:0;border:0;border-radius:10px;background:none}dialog::backdrop{background:#000b}
dialog img{border:0}dialog button{position:absolute;inset:10px 10px auto auto;min-height:44px;padding:0 18px;font:inherit;border:0;border-radius:8px;background:var(--dot);color:#000;cursor:pointer}
@media(max-width:700px){.three,.two{grid-template-columns:1fr}}
</style></head><body>
<header class="band"><h1>شاشة بداية واحدة للبرامج التلاتة</h1>
<p>ده اللي بيظهر أول ما تدوس على زرار <bdi>RebarX</bdi> أو <bdi>RateX</bdi> أو <bdi>StationX</bdi>. فيه تلات اختيارات، وكل اختيار مرسوم على البرامج التلاتة جنب بعض. دوس على أي صورة تكبر.</p>
<p class="note">الصور على صفحة النافذة الحقيقية بأزرارها وألوانها. المشاريع والأسعار والتواريخ أمثلة. علامتين <bdi>RateX</bdi> و<bdi>StationX</bdi> مؤقتين ولسه هتختارهم. مفيش حاجة من دي اتبنت.</p></header>
''' + body + '''
<section class="band" id="same"><h2>في أي اختيار منهم</h2><div class="two"><div><h3>ثابت في التلاتة</h3><ul>
<li>العلامة، وتحتها الاسم وسطر واحد بيقول البرنامج بيعمل إيه، في نفس المكان.</li><li>Open… وNew project بنفس الشكل والمكان. الكيبورد واقف على New project، أو على مكان الكتابة لو موجود.</li><li>Ctrl+N مشروع جديد، وCtrl+O فتح.</li><li>آخر خمس مشاريع للبرنامج اللي دوست عليه. لما تشيل مشروع من القايمة، الملف نفسه مش بيتمسح.</li><li>رسايل الملف اللي ضاع أو اتأخر.</li></ul></div>
<div><h3>كل برنامج بيحط بتاعه</h3><ul><li>اسمه وعلامته وسطر الوصف.</li><li>مشاريعه وملفاته.</li><li>سطر زيادة لو محتاجه، زي تاريخ أحدث سعر في <bdi>RateX</bdi>.</li><li>في الاختيار 1 بس: البداية الخاصة بيه.</li></ul></div></div></section>
<section class="band" id="states"><h2>الحالات التانية، على الاختيار 1</h2>''' + three([pic(*s) for s in states]) + '<h3>شكل mbi</h3>' + three([pic(*s) for s in looks]) + '<h3>أصغر نافذة</h3><p>القايمة الجانبية مقفولة، فالمشاريع الأخيرة ورا زرارها. Open… موجود في الصفحة.</p>' + three([pic(*s).replace('width="1290" height="840"', 'width="900" height="600"') for s in small]) + '''</section>
<dialog id="big" aria-label="الصورة مكبرة"><button id="shut">قفل</button><img id="bigimg" alt=""></dialog>
<script>{const big=document.getElementById('big'),img=document.getElementById('bigimg');
document.addEventListener('click',e=>{const a=e.target.closest('figure a');if(a){e.preventDefault();const of=a.querySelector('img');img.src=of.src;img.alt=of.alt;big.showModal()}else if(e.target===big||e.target===img||e.target.id==='shut')big.close()})}</script>
</body></html>'''
page = page.replace('alt="&lt;bdi&gt;', 'alt="').replace('&lt;bdi&gt;', '').replace('&lt;/bdi&gt;', '')
page = page.replace('Open…', '<bdi>Open…</bdi>')
open(os.path.join(here, 'index.html'), 'w', encoding='utf-8', newline='\n').write(page)
extra = set(os.listdir(os.path.join(here, 'img'))) - used
print('pictures', len(used), 'not used', extra)
