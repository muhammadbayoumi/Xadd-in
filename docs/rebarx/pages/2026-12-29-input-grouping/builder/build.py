"""Writes ../index.html from the pictures and the measured numbers. Every number on the page is put here from measured/."""
import json, pathlib

here = pathlib.Path(__file__).parent
got = {}
for f in (here / 'measured').glob('*.json'):
    got.update(json.loads(f.read_text(encoding='utf8')))
m = lambda count, size, of: got[f'{count} · {size} · {of}']

wheel = {of: m(500, '1100 open', of)['wheel'] for of in 'ab'}
small = {of: m(500, '600 closed', of)['wheel'] for of in 'ab'}
few = {of: m(5, '1100 open', of)['wheel'] for of in 'ab'}
rows = lambda t: (t['seen'] - 34) // 34
piles_today = rows(m(500, '1100 open', 'today')['first']['tables'][0])
piles_b = rows(m(500, '1100 open', 'b')['first']['tables'][1])
assert wheel['b'] > 100 > 10 > wheel['a'] and m(500, '1100 open', 'a')['first']['tables'][2]['seen'] == 0

def pic(name, says):
    return (f'<figure><picture><img class=l src="sheets/{name}-clay-light.png" alt="{says}"><img class=d src="sheets/{name}-clay-dark.png" alt="{says}"></picture>'
            f'<figcaption>{says}</figcaption></figure>')

options = [
  ('a', 'A: صفحتين، والقبعات قبل الخوازيق (الموصى به)', 'Geometry فيها Pile types ثم Pile caps ثم Piles. وReinforcement فيها Cage.',
   [('أول ما تفتح', 'a'), (f'بعد {wheel["a"]} لفات بالماوس', 'a-piles')],
   ['كل جدول بياخد من اللي فوقه: الخازوق بيختار نوعه وقبعته من قايمة، فلازم الاتنين يكونوا اتكتبوا قبله.',
    f'من أول الصفحة لجدول الخوازيق {wheel["a"]} لفات.', 'الخوازيق آخر جدول، فبتاخد طول الصفحة كله لما توصل لها.'],
   ['الخوازيق مش باينة أول ما تفتح لو القبعات كتير.']),
  ('b', 'B: صفحتين بترتيبك بالظبط', 'Geometry فيها Pile types ثم Piles ثم Pile caps. وReinforcement فيها Cage.',
   [('أول ما تفتح', 'b'), (f'بعد {wheel["b"]} لفة والماوس فوق الخوازيق', 'b-caps')],
   [f'{piles_b} خوازيق باينة أول ما تفتح.', f'لو المشروع 5 خوازيق، القبعات على بعد {"لفة واحدة" if few["b"] == 1 else few["b"]}.'],
   [f'لو المشروع 500 خازوق، لازم {wheel["b"]} لفة توصل للقبعات، لأن الماوس بيلف جدول الخوازيق كله الأول. أو تحرك الماوس بره الجدول.',
    'بتكتب الخازوق قبل ما قبعته تتكتب، فترجع له تاني تختارها.']),
  ('c', 'C: خمس صفحات زي النهارده تحت عنوانين', 'العنوان Geometry تحته Pile types وPile caps وPiles. والعنوان Reinforcement تحته Cage.',
   [('صفحة الخوازيق', 'c')],
   [f'كل جدول له الصفحة كلها: {piles_today} خازوق باينين.', 'أعداد الصفوف فاضلة في القايمة، وأقل شغل.'],
   ['لسه بتنقل بين 3 صفحات علشان تدخل شكل الخازوق.']),
]
def option(key, title, holds, pics, good, bad):
    return (f'<section id={key}><h2>{title}</h2><p>{holds}</p><div class=pics>' + ''.join(pic(n, s) for s, n in pics) + '</div>'
            '<div class=two><div><h3>أحسن</h3><ul>' + ''.join(f'<li>{x}</li>' for x in good) + '</ul></div><div><h3>أسوأ</h3><ul>' + ''.join(f'<li>{x}</li>' for x in bad) + '</ul></div></div></section>')

page = f'''<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>تجميع مدخلات الخازوق</title>
<meta name="claude:search" content="Compares ways to group the pile's input tables in a desktop window: two pages, Geometry and Reinforcement, or five pages under two headings. Real screenshots side by side with measured scrolling. Arabic, right to left.">
<meta name="viewport" content="width=device-width"><style>
:root{{color-scheme:light dark;--bg:light-dark(#fff,#0e0e0e);--ink:light-dark(#111,#f1f1f1);--soft:light-dark(#595959,#b0b0b0);--rule:light-dark(#d4d4d4,#3a3a3a)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}body{{margin:0;background:var(--bg);color:var(--ink);font:17px/1.65 "Segoe UI",Tahoma,sans-serif}}
main{{max-width:1240px;margin:auto;padding:32px 20px 64px}}h1{{font-size:clamp(28px,5vw,42px);line-height:1.2;margin:0 0 12px}}h2{{font-size:25px;line-height:1.3;margin:0 0 4px}}h3{{font-size:17px;margin:12px 0 0}}
p{{margin:0 0 14px;max-width:70ch}}section{{border-top:3px solid var(--ink);padding-top:18px;margin-top:44px}}.pics,.two{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,460px),1fr));gap:18px}}
figure{{margin:0}}img{{display:block;width:100%;border:1px solid var(--rule)}}figcaption{{color:var(--soft);font-size:15px;margin-top:4px}}ul{{margin:4px 0 0;padding-inline-start:22px}}
.d{{display:none}}:root[data-theme=dark] .d{{display:block}}:root[data-theme=dark] .l{{display:none}}
@media(prefers-color-scheme:dark){{:root:not([data-theme=light]) .d{{display:block}}:root:not([data-theme=light]) .l{{display:none}}}}
.small{{grid-template-columns:repeat(auto-fit,minmax(min(100%,320px),1fr))}}
</style></head><body><main>
<h1>أيوة، ينفع نجمع المدخلات في صفحتين</h1>
<p>الموصى به ترتيبك مع تبديل واحد: Pile caps قبل Piles. الصور من نافذة RebarX الحقيقية بمقاس 1100 × 640، ومشروع متألف فيه 3 أنواع و12 قبعة و500 خازوق. العدد جنب اسم الجدول هو الجديد الوحيد المرسوم، لأن الصفحة اللي فيها كذا جدول مالهاش عدد في القايمة. اللفة هنا سنّة واحدة في بكرة الماوس.</p>
{''.join(option(*each) for each in options)}
<section id=reinforcement><h2>صفحة Reinforcement في A وB</h2><p>نفس صفحة Cage النهارده باسم جديد. ومكانها يسيب مساحة لحديد القبعات بعدين.</p><div class=pics>{pic('reinforcement', 'Reinforcement')}{pic('today', 'النهارده: خمس صفحات، وكلها تحت Input')}</div></section>
<section id=small><h2>على نافذة صغيرة، 600 × 400</h2><p>في A توصل للخوازيق في {small['a']} لفات، وفي B توصل للقبعات في {small['b']} لفة.</p><div class="pics small">{pic('a-600', 'A')}{pic('b-600', 'B')}{pic('c-600', 'C')}</div></section>
<section id=same><h2>اللي مش هيتغير في أي اختيار</h2><p>الجداول وأعمدتها، وملف المشروع، وشيتات Excel، والحسابات، والرسومات. الرسم الجانبي يتبع الجدول اللي واقف فيه: المسقط مع الخوازيق، والقطاع الطولي مع الأنواع.</p></section>
</main></body></html>'''
(here.parent / 'index.html').write_text(page, encoding='utf8', newline='\n')
print(dict(wheel=wheel, small=small, few=few, piles_today=piles_today, piles_b=piles_b))
