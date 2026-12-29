"""Writes ../index.html from the pictures and the measured numbers. Every measured number on the page is put here from measured/."""
import json, pathlib

here = pathlib.Path(__file__).parent
seen = json.loads((here / 'measured/pictures.json').read_text(encoding='utf8'))
stack = json.loads((here / 'measured/500-1100-open.json').read_text(encoding='utf8'))['500 · 1100 open · b']['wheel']
today, one = seen['today']['rows'][0], seen['names']['rows'][0]
small, small_today = seen['names-600']['rows'][0], seen['today-600']['rows'][0]
assert today - one == 1 and seen['title']['rows'][0] == one and not any(each['cut'] or each['list'] for each in seen.values())

def pic(name, says):
    return (f'<figure><picture><img class=l src="sheets/{name}-clay-light.png" alt="{says}"><img class=d src="sheets/{name}-clay-dark.png" alt="{says}"></picture>'
            f'<figcaption>{says}</figcaption></figure>')
pics = lambda *each: '<div class=pics>' + ''.join(pic(*one) for one in each) + '</div>'
points = lambda *each: '<ul>' + ''.join(f'<li>{one}</li>' for one in each) + '</ul>'

page = f'''<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>تجميع مدخلات الخازوق</title>
<meta name="claude:search" content="Pile input tables gathered in one Geometry page of a desktop window, one table at a time with previous and next arrows. Compares arrows with every table name against arrows with one title, and the cage tables together or one by one. Real screenshots. Arabic, right to left.">
<meta name="viewport" content="width=device-width"><style>
:root{{color-scheme:light dark;--bg:light-dark(#fff,#0e0e0e);--ink:light-dark(#111,#f1f1f1);--soft:light-dark(#595959,#b0b0b0);--rule:light-dark(#d4d4d4,#3a3a3a)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}body{{margin:0;background:var(--bg);color:var(--ink);font:17px/1.65 "Segoe UI",Tahoma,sans-serif}}
main{{max-width:1240px;margin:auto;padding:32px 20px 64px}}h1{{font-size:clamp(28px,5vw,42px);line-height:1.2;margin:0 0 12px}}h2{{font-size:25px;line-height:1.3;margin:0 0 4px}}h3{{font-size:19px;margin:0 0 6px}}
p{{margin:0 0 14px;max-width:70ch}}section{{border-top:3px solid var(--ink);padding-top:18px;margin-top:44px}}.pics{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,460px),1fr));gap:18px}}
figure{{margin:0}}img{{display:block;width:100%;border:1px solid var(--rule)}}figcaption{{color:var(--soft);font-size:15px;margin-top:4px}}ul{{margin:4px 0 0;padding-inline-start:22px;max-width:70ch}}
.d{{display:none}}:root[data-theme=dark] .d{{display:block}}:root[data-theme=dark] .l{{display:none}}
@media(prefers-color-scheme:dark){{:root:not([data-theme=light]) .d{{display:block}}:root:not([data-theme=light]) .l{{display:none}}}}
</style></head><body><main>
<h1>جداول Geometry في صفحة واحدة، وتتنقل بينها بسهمين</h1>
<p>زي ما طلبت: Geometry في القايمة، وفي النص جدول واحد، والسهمين يودّوك للجدول اللي قبله أو اللي بعده. الترتيب: Pile types ثم Piles ثم Pile caps. وReinforcement فيها Cage.</p>
<p>الصور من صفحة النافذة الحقيقية بمقاس 1100 × 640، والسهمين والعلامات والأعداد مرسومين عليها. بعض الأعمدة مش ظاهرة. المشروع تجريبي: 3 أنواع و500 خازوق و12 Pile cap.</p>

<section id=q1><h2>السؤال الأول: إيه اللي يبان جنب السهمين؟</h2><div class=pics>
<div><h3>A: أسماء الجداول كلها (الموصى به)</h3>{pic('names', 'السهمين، وجنبهم أسماء الجداول وعدد صفوفها')}{points('تروح لأي جدول بضغطة واحدة.', 'تعرف إيه الموجود وإنت فين.', 'لو فيه مشكلة في جدول مش قدامك، العلامة على اسمه.')}</div>
<div><h3>B: اسم الجدول المفتوح بس</h3>{pic('title', 'السهمين، وجنبهم اسم الجدول المفتوح ورقمه')}{points('شكل أهدى.', 'من أول جدول لآخر جدول ضغطتين.', 'عدد صفوف الجدول المفتوح بس هو اللي يبان.', 'لو فيه مشكلة، تعرف إنها في جدول تاني بس مش أنهي واحد.')}</div></div>
<p>في الاتنين الصف الجديد بياخد مكان خازوق واحد: {one} باينين بدل {today} النهارده.</p></section>

<section id=issue><h2>لو فيه مشكلة في جدول مش قدامك</h2><p>هنا المشكلة في Pile caps وإنت واقف في Piles. هنضيف علامة كمان جنب Geometry في القايمة. ولو ضغطت على المشكلة من Issues، أو عملت Undo، يفتح الجدول الصح.</p>{pics(('names-issue', 'A'), ('title-issue', 'B'))}</section>

<section id=q2><h2>السؤال الثاني: جداول Cage التلاتة</h2><div class=pics>
<div><h3>A: تحت بعض زي النهارده (الموصى به)</h3>{pic('cage-together', 'Longitudinal وSpiral وRings في نفس الصفحة')}{points('جداول صغيرة، وتقارن أطوالها ببعض وإنت بتكتب.', 'Rings محتاجة تنزل بالماوس علشان تشوفها كلها.', 'لو أضفنا حديد الـ Pile caps بعدين، ياخد السهمين: Cage ثم حديد الـ Pile caps.')}</div>
<div><h3>B: جدول جدول بالسهمين</h3>{pic('cage-one', 'جدول واحد، وتحت صف الأنواع صف تاني للجداول')}{points('نفس طريقة Geometry.', 'كل جدول ظاهر كله من غير ما تنزل بالماوس.', 'صفين اختيارات فوق بعض، ونص الصفحة فاضي.', 'ضغطتين علشان تشوف التلاتة.')}</div></div></section>

<section id=ends><h2>السهمين بيشتغلوا إزاي</h2>{points('في أول جدول سهم «السابق» مطفي، وفي آخر جدول سهم «التالي» مطفي. مش بينقلوك لصفحة Reinforcement، علشان السهمين يفضل معناهم واحد: جداول الصفحة دي.', 'سهمين الشريط اللي فوق يفضلوا زي النهارده: بيرجعوك لآخر مكان كنت فيه، حتى لو جدول تاني في نفس الصفحة. لما تقف عليهم يقولوا Back وForward.', 'لما تقف على سهم الجداول يقولك اسم الجدول، مثلا Next table: Pile caps.', 'من الكيبورد: Ctrl+Page Down للجدول اللي بعده وCtrl+Page Up للي قبله، زي التنقل بين شيتات Excel. لو القيمة اللي بتكتبها مرفوضة، تفضل في مكانك.', 'أول مرة تفتح على Pile types، وبعد كده على آخر جدول كنت فيه، وعلى نفس الصف.', 'رسايل كل جدول تظهر معاه هو بس.')}<br>{pics(('names-first', 'أول جدول'), ('names-last', 'آخر جدول'))}</section>

<section id=small><h2>على نافذة صغيرة، 600 × 400</h2><p>الأسماء كلها داخلة، و{small} خوازيق باينين بدل {small_today} النهارده.</p>{pics(('names-600', 'A'), ('title-600', 'B'))}</section>

<section id=compare><h2>للمقارنة</h2><p>لو الجداول تحت بعض، ومعاك 500 خازوق والماوس واقف فوقهم، تحتاج {stack} حركة من بكرة الماوس علشان توصل للـ Pile caps. جدول واحد في المرة بيلغي المشكلة دي.</p>{pics(('today', 'النهارده: كل جدول صفحة في القايمة'), ('stack', 'الجداول تحت بعض'))}</section>

<section id=changes><h2>إيه اللي هيتغير وإيه لأ</h2>{points('مش هيتغير: أعمدة الجداول، وملف المشروع، وشيتات Excel، والحسابات، واللوحات.', 'مش هتتغير: النافذة القديمة اللي شغال بيها النهارده. التجميع في النافذة الجديدة بس.', 'هيتغير: عدد الصفوف يتنقل من القايمة لجنب اسم الجدول.', 'هيتغير: الرسم الجانبي يتبع الجدول المفتوح. المسقط مع Piles، والقطاع الطولي مع Pile types وPile caps.', 'هيتغير: زرار «Go to Cage» والجمل اللي زيه تقول Reinforcement.')}</section>
</main></body></html>'''
(here.parent / 'index.html').write_text(page, encoding='utf8', newline='\n')
print(dict(today=today, one=one, small=small, stack=stack))
