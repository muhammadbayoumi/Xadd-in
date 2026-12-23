"""Builds index.html from gate-study-data.csv. Run: python -I -X utf8 build.py

Every count on the page is computed here. FAULTS is the hand classification of the
serious user-facing findings: who found each one, read from the gate comments.
"""
import csv, html, pathlib
H = pathlib.Path(__file__).parent
rows = list(csv.DictReader(open(H / 'gate-study-data.csv', encoding='utf-8')))
n = lambda r, k: float(r[k] or 0)
g = [r for r in rows if r['kind'] == 'code' and r['mergedAt'] and n(r, 'agent_runs') > 0]
tot = lambda k: int(sum(n(r, k) for r in g))

# PR, what the user would have met, found by the user or tests reviewer?, covered by the interim third reviewer?
FAULTS = [
 (1282, 'مفتاح مكتوب في صف لسه بيتضاف ما كانش بيوصل لـ Excel', 1, 1),
 (1282, 'حذف صف لسه بيتضاف كان بيسيبه في Excel', 1, 1),
 (1282, 'قيمة مكتوبة كانت بتضيع لما الكتابة تتعاد', 1, 1),
 (1283, 'خلية بتتعدل في شيت محمي كانت بترجع سبب رفض غلط', 0, 1),
 (1283, 'نص شبه المعادلة كان بيتكتب كمعادلة أو يعلّق', 0, 1),
 (1343, 'البرنامج كان بيقع لو الجدول فضي وإنت بتكتب', 0, 1),
 (1346, 'الفلتر كان بيضيّع تعديل لسه مستني', 0, 1),
 (1352, 'حلقة رقم السيخ كانت بتترسم تحت الكلام في اللوحة', 1, 1),
 (1401, 'زرار Tab كان بيرمي القيمة المرفوضة ويكمّل', 1, 1),
 (1492, 'إشعارات التقطيع ما كانتش بتظهر في النافذة', 1, 1),
 (1507, 'الحلزون ما كانش بيتطبع بعرض السيخ', 1, 1),
 (1515, 'التأكيد ما كانش واصل لكل الأزرار، وكان بيدّي خطأ', 1, 1),
 (1515, 'الكارت كان بيقرا دقة الشاشة غلط', 0, 0),
 (1519, 'شكل الخلايا كان نصه بس متوصّل، من غير دليل ألوان', 1, 1),
 (1546, 'عدد الكانات في الرسمة كان غلط', 1, 1),
 (1546, 'طول وصلة مكتوب مالوش وجود بين أي سيخين', 1, 1),
 (1546, 'مضاعف الوصلة كان محسوب على قطر السيخ الغلط', 1, 1),
 (1588, 'Cancel كان بيكمّل التحديث ويضيّع ملفات مش محفوظة', 1, 1),
 (1607, 'صفحة Checks كانت مخبية ملاحظات', 1, 1),
 (1626, 'TRUE مكتوبة كنص كانت بتبان صح وتتحسب عكسها', 0, 1),
 (1665, 'عمود كان بيتقص بعد إعادة الحساب', 0, 0),
]
runs = tot('agent_runs')
user, internal = tot('must_user_distinct'), tot('must_internal_distinct')
assert len(FAULTS) == user and len(g) == 64
by_pr = {}
for f in FAULTS: by_pr[f[0]] = by_pr.get(f[0], 0) + 1
assert by_pr == {int(r['pr']): int(n(r, 'must_user_distinct')) for r in g if n(r, 'must_user_distinct')}
dropped = [f for f in FAULTS if not f[2]]
hole = [f for f in dropped if not f[3]]
s_user = tot('should_user') + tot('should_perf')
s_all = s_user + tot('should_test') + tot('should_docs') + tot('should_struct')
quiet = [r for r in g if not (n(r, 'must_user_distinct') + n(r, 'should_user') + n(r, 'should_perf'))]
q_runs, q_h = int(sum(n(r, 'agent_runs') for r in quiet)), round(sum(n(r, 'gate_hours') for r in quiet))
again = tot('rereview_runs_after_user_round')
capped = lambda c: int(sum(min(n(r, 'first_runs'), c) for r in g)) + again
A, B, C = capped(3), capped(2), runs
pct = lambda x: round(100 * (runs - x) / runs)
print(dict(runs=runs, user=user, internal=internal, dropped=len(dropped), hole=len(hole), s_user=s_user, s_all=s_all,
           quiet=len(quiet), q_runs=q_runs, q_h=q_h, A=A, B=B, save_A=pct(A), save_B=pct(B)))

L = lambda p: f'<a href="https://github.com/muhammadbayoumi/Xadd-in/pull/{p}"><bdi dir="ltr">#{p}</bdi></a>'
cells = ''.join(f'<li class="{"kept" if f[2] else "gone"}"><b>{L(f[0])}</b> {html.escape(f[1])}</li>'
                for f in sorted(FAULTS, key=lambda f: f[2]))
bar = lambda name, v, cls, note: f'<div class="row {cls}"><span>{name}</span><i><b style="width:{100*v/runs:.1f}%"></b></i><strong>{v}</strong><small>{note}</small></div>'
bars = (bar('أ', A, 'pick', f'أقل {pct(A)}%') + bar('ب', B, '', f'أقل {pct(B)}%') + bar('ج', C, '', 'زي الأول'))
page = f'''<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width">
<title>دراسة بوابة المراجعة</title>
<meta name="claude:search" content="A two-day study of the review gate on Xadd-in pull requests, 21 to 23 December 2026, in Arabic. It shows which serious faults reviewers caught before users met them, who found them, and three ways to run the gate, with a recommended one. Also called the merge gate study or review cost page.">
<link href="https://fonts.googleapis.com/css2?family=Cairo:wght@400;600;800&display=swap" rel="stylesheet">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#fff,#101418);--ink:light-dark(#101418,#f1f3f5);--mute:light-dark(#4c5661,#b4bdc6);--line:light-dark(#d5dade,#323a42);--y:#ffd84a;--bar:light-dark(#8a949e,#77828d)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.7 Cairo,"Segoe UI",sans-serif;overflow-x:clip}}
section,header{{padding:clamp(28px,4vw,52px) max(5vw,16px)}}section>*,header>*{{max-width:1100px;margin-inline:auto}}
h1{{font-size:clamp(30px,5vw,46px);line-height:1.25;font-weight:800;margin-block:0 12px}}h2{{font-size:26px;line-height:1.35;margin-block:0 10px}}h3{{margin:0 0 6px;font-size:20px}}
p{{margin-block:0 14px}}header p,section>p{{max-width:1100px}}a{{color:inherit}}
.slab{{background:var(--y);color:#101418}}
.faults{{list-style:none;padding:0;margin-block:18px 0;display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,300px),1fr));gap:8px}}
.faults li{{padding:8px 12px;border:1px solid var(--line);border-radius:6px;font-size:15px}}.faults .gone{{background:var(--y);color:#101418;border-color:var(--y)}}
.facts{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,230px),1fr));gap:24px}}.facts strong{{display:block;font-size:40px;line-height:1.2}}
.opts{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,290px),1fr));gap:16px;margin-block:20px}}
.opts article{{border:1px solid var(--line);border-radius:8px;padding:18px}}.opts .pick{{border:3px solid #d9ae00}}ul{{padding-inline-start:20px;margin:0}}
.row{{display:grid;grid-template-columns:28px minmax(0,1fr) 48px 84px;gap:12px;align-items:center;margin-block:8px}}.row i{{display:block;height:26px;background:light-dark(#eef0f2,#1d242b)}}.row i b{{display:block;height:100%;background:var(--bar)}}.row.pick i b{{background:var(--y)}}.row span{{font-weight:800}}small{{color:var(--mute);font-size:14px}}
.line{{border-top:1px solid var(--line)}}
</style></head><body>
<header><p><b>اختيارك يوم 23 ديسمبر: أ ود.</b> «موافق على تلات مراجعين وإعادة الفحص مرة واحدة»</p><h1>المراجعة لقت {user} غلطة كانت هتوصل لك، وربع شغلها تقريباً راح في حاجات مش هتشوفها</h1>
<p>من 21 لـ 23 ديسمبر، {len(g)} PR كود عدّوا على مراجعين. دي الـ {user} غلطة اللي لقوها قبل الدمج. الـ {len(dropped)} الصفرا ما لقاهمش غير مراجع الكود أو مراجع التصميم الداخلي، ودول اللي المراجعة الأخف الحالية شالتهم.</p>
<ul class="faults">{cells}</ul></header>
<section class="slab"><h2>المراجعة الأخف الحالية فيها ثغرة</h2>
<p>من الـ {len(dropped)} الصفرا، {len(dropped)-len(hole)} كانوا في بيانات بتكتبها، ودي ليها مراجع تالت دلوقتي. الاتنين الباقيين كانوا في شكل النافذة: {L(hole[0][0])} و{L(hole[1][0])}. دول ممكن يعدّوا، لأن شكل النافذة مالوش مراجع تالت. ممكن مراجع «اللي المستخدم هيشوفه» يلقطهم، بس في اليومين دول ما لقطهمش.</p></section>
<section><h2>الشغل اللي ما فرقش معاك</h2><div class="facts">
<div><strong>{q_runs} من {runs}</strong>مراجعة كانت على {len(quiet)} PR ما طلعش فيهم أي ملاحظة تخص المستخدم. أخدوا حوالي {q_h} ساعة.</div>
<div><strong>{s_user} من {s_all}</strong>ملاحظة متوسطة كانت تخص المستخدم (تصنيف تقريبي). الباقي اختبارات وترتيب كود وكلام سجلات.</div>
<div><strong>غلطة واحدة</strong>عدّت من المراجعة: اختبار اتمسح في {L(1626)} ورجع في {L(1673)}. ما وصلش للمستخدم منها حاجة.</div></div></section>
<section class="line"><h2>السؤال الأول: المراجعة تبقى إزاي بعد كده؟</h2>
<p>عدد المراجعات لو كل طريقة اتطبقت على نفس الـ {len(g)} PR:</p>{bars}
<p><small>أ و ب حد أقصى محسوب: أول جولة بعدد المراجعين الجديد، ومن غير إعادة قراية للجولات اللي ملاحظاتها داخلية بس.</small></p>
<div class="opts">
<article class="pick" id="a"><h3>أ · تلات مراجعين، والمستخدم بس يوقف الدمج (موصى به)</h3><ul><li>واحد للي المستخدم هيشوفه، وواحد يقرا الكود يدوّر على غلط هيوصل للمستخدم، وواحد للاختبارات.</li><li>اللي يوقف الدمج غلطة المستخدم هيشوفها بس.</li><li>بيرجّع المراجع اللي لقى الـ {len(dropped)} الصفرا.</li></ul></article>
<article id="b"><h3>ب · المراجعة الأخف الحالية زي ما هي</h3><ul><li>مراجعين اتنين، وتالت بس للأرقام أو بيانات المستخدم.</li><li>الأوفر، لكن أغلاط شكل النافذة ممكن تعدّي.</li></ul></article>
<article id="c"><h3>ج · نرجع للمراجعة الكاملة</h3><ul><li>كل المراجعين، وأي ملاحظة مهمة توقف الدمج حتى لو داخلية.</li><li>أكتر أمان للكود من جوه، وأبطأ وأغلى.</li></ul></article></div></section>
<section class="line"><h2>السؤال التاني: لو فحص main طلع أحمر بسبب اختبار معروف إنه بيقع لوحده؟</h2>
<p>main طلع أحمر 6 مرات في اليومين، والستة من اختبارات بتقع لوحدها ({L(1113)} و{L(1622)} و{L(1573)}). 3 دمجات اترجعت واتدمجت تاني من غير أي تغيير، و3 ملفات توثيق ما اترجعتش.</p>
<div class="opts"><article class="pick" id="d"><h3>د · نعيد الفحص مرة واحدة (موصى به)</h3><ul><li>بس لو الاختبار اللي وقع في القايمة المعروفة.</li><li>لو طلع أحمر تاني، الدمج يترجع فوراً.</li></ul></article>
<article id="e"><h3>هـ · نرجّع الدمج على طول</h3><ul><li>زي القاعدة المكتوبة دلوقتي.</li><li>أبسط، لكن كان هيرجّع 6 دمجات سليمة في يومين.</li></ul></article></div></section>
<section class="line"><h2>هيتعمل في كل الأحوال</h2><p>قبل المراجعة، فحص آلي يطلّع أي اختبار اتمسح في الـ PR، علشان ثغرة {L(1626)} ما تتكررش. متسجل على <a href="https://github.com/muhammadbayoumi/mbi-skills/issues/229"><bdi dir="ltr">mbi-skills#229</bdi></a>.</p></section>
</body></html>'''
page = page.replace('pull/1113"', 'issues/1113"').replace('pull/1622"', 'issues/1622"').replace('pull/1573"', 'issues/1573"')
(H / 'index.html').write_text(page, encoding='utf-8', newline='\n')
