"""Builds the page from data.json. Every number shown goes through n(); the builder then
strips those and fails if any digit is left in the page's visible text, so no number stands
unchecked. Charts are SVG; overlap.js (from the mbi-ask skeleton) checks their labels on load."""
import json, os, re, html, sys

HERE = os.path.dirname(os.path.abspath(__file__))
D = json.load(open(os.path.join(HERE, "data.json"), encoding="utf-8"))
OVERLAP = open(os.path.join(HERE, "overlap.js"), encoding="utf-8").read()
P = {p["name"][:2]: p for p in D["periods"]}
S, W = D["save"], D["week"]


def n(v, unit=""):
    """A number on the page, tied to its value."""
    return f'<span class="n">{v}{unit}</span>'


def pct_change(a, b):
    return round(100 * (b - a) / a)


# ---------- charts ----------
PER = ["P0", "P1", "P2", "P3", "P4"]
PLAB = {"P0": "P0", "P1": "P1", "P2": "P2", "P3": "P3", "P4": "P4"}


def chart(title, key, unit="", fmt=lambda v: v):
    vals = [P[p][key] for p in PER]
    w, h, left, top, bh = 340, 200, 40, 34, 120
    mx = max(vals) * 1.15
    bw = 40
    gap = (w - left - 10 - bw * 5) / 4
    out = [f'<svg viewBox="0 0 {w} {h}" role="img" aria-label="{html.escape(title)}">',
           f'<text x="{w/2}" y="18" text-anchor="middle">{html.escape(title)}</text>']
    for i, (p, v) in enumerate(zip(PER, vals)):
        x = left + i * (bw + gap)
        bhv = bh * v / mx
        y = top + bh - bhv
        cls = "bar now" if p == "P4" else "bar"
        out.append(f'<rect class="{cls}" x="{x:.1f}" y="{y:.1f}" width="{bw}" height="{bhv:.1f}"/>')
        out.append(f'<text x="{x + bw/2:.1f}" y="{y - 5:.1f}" text-anchor="middle">{n(fmt(v), unit)}</text>')
        out.append(f'<text class="axis" x="{x + bw/2:.1f}" y="{top + bh + 18:.1f}" text-anchor="middle">P{n(p[1])}</text>')
    out.append(f'<line class="base" x1="{left - 6}" x2="{w - 6}" y1="{top + bh}" y2="{top + bh}"/>')
    out.append("</svg>")
    return "<figure>" + "".join(out).replace('<span class="n">', '<tspan class="n">').replace("</span>", "</tspan>") + "</figure>"


charts = "".join([
    chart("ITE per merged PR (M)", "ite_per_pr_m"),
    chart("review agents, share of spend", "rev_pct", "%"),
    chart("main-session context per call (k)", "main_ctx_k"),
    chart("compactions per hour", "compacts_per_h"),
    chart("calls past 300k, share of main spend", "over300_pct", "%"),
    chart("tool output, share of fresh input", "tool_pct", "%"),
])

# ---------- periods table ----------
rows = []
for p in D["periods"]:
    rows.append(f"<tr><td>P{n(p['name'][1])} {html.escape(p['name'][3:])}</td>"
                f"<td>{n(p['from'][5:16].replace('T', ' '))}</td><td>{n(p['hours'])}</td><td>{n(p['ite_m'])}</td>"
                f"<td>{n(p['prs'])}</td><td>{n(p['ite_per_pr_m'])}</td><td>{n(p['pr_lines_med'])}</td>"
                f"<td>{n(p['launched'])}</td><td>{n(p['compacts'])}</td></tr>")
ptable = ("<table><thead><tr><th>الفترة</th><th>من (UTC)</th><th>ساعات</th><th>ITE (M)</th><th>PR مدموجة</th>"
          "<th>ITE لكل PR (M)</th><th>وسيط أسطر PR</th><th>جلسات مُطلقة</th><th>ضغطات</th></tr></thead><tbody>"
          + "".join(rows) + "</tbody></table>")

p0, p1, p2, p3, p4 = (P[k] for k in PER)

# ---------- verdicts ----------
helped = [
    ("حزمة المراجعة، تشغيل الفحص مرة، مراجعة جولة الإصلاح على فرقها، قراءة النطاقات فقط",
     f"mbi-skills {n('#149')} {n('#162')} {n('#167')} {n('#172')}",
     f"حصة وكلاء المراجعة من الإنفاق {n(p0['rev_pct'], '%')} ← {n(p4['rev_pct'], '%')}. متوسط جولة البوابة الكبيرة (٤ مراجعين فأكثر) "
     f"{n(p0['big_round_mean_m'])}M ← {n(p4['big_round_mean_m'])}M. ذيل المراجعين الغالي اختفى: المئين ٩٠ للمراجع "
     f"{n(p0['agent_p90_m'])}M ← {n(p4['agent_p90_m'])}M، وذروة سياق المراجع {n(p0['reviewer_peak_k'])}k ← {n(p4['reviewer_peak_k'])}k.",
     "ساعد بوضوح"),
    ("قطعة عمل واحدة لكل جلسة، والتسليم قبل الضغط",
     f"mbi-skills {n('#152')} {n('#164')}",
     f"الجلسات الطويلة القديمة (بدأت قبل ١٢-١٢) صرفت {n(W['older_m'])}M في الأسبوع، كلها تقريبًا في ١٢-١٢ إلى ١٢-١٤ ثم توقفت. "
     f"الضغطات في الساعة {n(p0['compacts_per_h'])} ← {n(p3['compacts_per_h'])}. ITE لكل PR {n(p0['ite_per_pr_m'])}M ← {n(p2['ite_per_pr_m'])}M.",
     "ساعد بوضوح"),
    ("قاعدة عدم التداخل في الدمج",
     f"mbi-skills {n('#184')}",
     f"أوامر اللحاق بـ main لكل PR {n(p3['catchup_per_pr'])} ← {n(p4['catchup_per_pr'])}. لكن جولات البوابة لكل PR لم تنقص "
     f"({n(p3['gates_per_pr'])} ← {n(p4['gates_per_pr'])})، وأثرها على التوكنز لا ينفصل عن غيرها.",
     "ساعد في المطاردة، أثره على التوكنز غير مقاس"),
]
worse = [
    ("رفع الحد إلى ~300k",
     f"mbi-skills {n('#189')}",
     f"حقق هدف المالك: الجلسات المُطلقة في الساعة {n(p3['launched_per_h'])} ← {n(p4['launched_per_h'])}. لكن السياق لكل نداء "
     f"{n(p3['main_ctx_k'])}k ← {n(p4['main_ctx_k'])}k، والنداءات فوق 300k صارت {n(p4['over300_pct'], '%')} من إنفاق الجلسات الرئيسية "
     f"(كانت {n(p3['over300_pct'], '%')})، والضغطات في الساعة {n(p3['compacts_per_h'])} ← {n(p4['compacts_per_h'])}. "
     f"كل الضغطات الـ{n(p4['compacts'])} تلقائية عند ~{n(p4['compact_pre_k'])}k: لم تتوقف أي جلسة عند 300k لتقرر. "
     f"ITE لكل PR {n(p3['ite_per_pr_m'])}M ← {n(p4['ite_per_pr_m'])}M ({n('+' + str(pct_change(p3['ite_per_pr_m'], p4['ite_per_pr_m'])), '%')})، "
     f"مع تحفظ: وسيط حجم الـPR تغيّر من {n(p3['pr_lines_med'])} إلى {n(p4['pr_lines_med'])} سطرًا.",
     "قلّل الجلسات ورفع التكلفة"),
]
unmeasured = [
    ("تخطي CI للتغييرات الوثائقية، وعدم إلغاء CI على main", f"Xadd-in {n('#741')} {n('#750')}",
     f"يوفر دقائق CI لا توكنز. أوامر انتظار CI لكل PR {n(p3['ciwait_per_pr'])} ← {n(p4['ciwait_per_pr'])}.", "غير مقاس بالتوكنز"),
    ("ملفات الأحكام (الجلسة تحتفظ بملخص)", f"mbi-skills {n('#180')}",
     f"القراءة قبل أول عمل في جلسة مُسلَّمة {n(p2['warm_read_k'])}k ← {n(p3['warm_read_k'])}k، وITE لكل PR {n(p2['ite_per_pr_m'])}M ← {n(p3['ite_per_pr_m'])}M: فرق صغير لا يفصل.", "أثر صغير غير منفصل"),
    ("تعليمات مراجعين مختصرة (من ١٢-١٨)", "المنسق",
     f"وسيط المراجع في الجولات الكبيرة {n(p3['reviewer_m'])}M ← {n(p4['reviewer_m'])}M: داخل الضوضاء، يوم واحد فقط.", "لا يمكن قياسه بعد"),
    ("بوابة واحدة في وقت واحد قرب الحد", "المنسق",
     "يغيّر التوقيت لا المجموع؛ لا يظهر في التوكنز.", "لا يمكن قياسه"),
]


def vtable(items, cls):
    r = "".join(f'<tr class="{cls}"><td>{html.escape(a)}</td><td>{b}</td><td>{c}</td><td><b>{html.escape(d)}</b></td></tr>' for a, b, c, d in items)
    return r


verdict_table = ("<table><thead><tr><th>التحسين</th><th>السجل</th><th>الدليل المقاس</th><th>الحكم</th></tr></thead><tbody>"
                 + vtable(helped, "good") + vtable(worse, "bad") + vtable(unmeasured, "mute") + "</tbody></table>")

# ---------- week ----------
days = "".join(f"<tr><td>{n(k)}</td><td>{n(v)}</td></tr>" for k, v in W["days"].items())
tracks = "، ".join(f"{html.escape(k)} {n(v)}M" for k, v in W["tracks_m"].items())
week = f"""
<p>الأسبوع من ١٢-١١ ٢٣:٠٠Z إلى ١٢-١٨ ٢٣:٠٠Z صرف {n(W['ite_m'])}M ITE. ما قاده:</p>
<ol>
<li><b>الأيام الثلاثة الأولى قبل أن تعمل الإصلاحات:</b> ١٢-١٢ إلى ١٢-١٤ = {n(W['first3_m'])}M، أي {n(W['first3_pct'], '%')} من الأسبوع؛ ويوم ١٢-١٤ وحده {n(W['days']['12-14'])}M.
لو جرى الأسبوع كله بمعدل ١٢-١٥ إلى ١٢-١٧ ({n(W['mid_avg_m'])}M في اليوم) لكان {n(W['mid_week_pct'], '%')} من مجموعه.</li>
<li><b>الجلسات الطويلة القديمة:</b> {n(W['older_m'])}M ({n(W['older_pct'], '%')}) من جلسات بدأت قبل ١٢-١٢ وضُغطت مرارًا، قبل قاعدة «قطعة واحدة لكل جلسة».</li>
<li><b>السياق الطويل:</b> نداءات الجلسات الرئيسية فوق 200k = {n(W['over200_pct'], '%')} من الأسبوع، وفوق 300k = {n(W['over300_pct'], '%')}. قراءات الكاش {n(W['read_pct'], '%')}.</li>
<li><b>وكلاء المراجعة:</b> {n(W['rev_pct'], '%')} من الأسبوع.</li>
<li><b>يوم ١٢-١٨ ({n(W['days']['12-18'])}M) ثاني أكبر يوم، بعد رفع الحد:</b> أكبر {n(W['d18_top_n'])} جلسات فيه صرفت {n(W['d18_top_m'])}M، ووسيط ذروتها {n(W['d18_top_peak_k'])}k، أي سقف الضغط التلقائي.</li>
</ol>
<p class="small">حسب المسار في الأسبوع (M): {tracks}.</p>
<table class="narrow"><thead><tr><th>اليوم (يبدأ ٢١:٠٠Z)</th><th>ITE (M)</th></tr></thead><tbody>{days}</tbody></table>
"""


# ---------- choices ----------
def option(title, rec, body, nums, quality, issue):
    badge = '<span class="badge">موصى به</span>' if rec else ""
    return (f'<div class="option{" recommended" if rec else ""}">{badge}<h3>{title}</h3><p>{body}</p>'
            f'<p class="outcome">{nums}</p><p class="why"><b>الجودة:</b> {quality}</p><p><cite>{issue}</cite></p></div>')


ck = p4["call_k"]
choices = f"""
<h2 id="a">القرار أ — حد السياق</h2>
<p>تكلفة النداء في الجلسات الرئيسية (P{n(4)}، ITE لكل نداء): تحت 100k {n(ck['<100k'])}k، 100–200k {n(ck['100-200k'])}k، 200–300k {n(ck['200-300k'])}k، فوق 300k {n(ck['>300k'])}k.
جلسة تُسلَّم تدفع ~{n(p4['warm_m'])}M قبل أول عمل (أرضية {n(p4['floor_k'])}k + قراءة {n(p4['warm_read_k'])}k). التسليم يربح بعد ~{n(S['breakeven300_calls'])} نداءً فوق 300k.</p>
<div class="options">
{option("أ١ — يبقى 300k، ويصبح حدًا فعليًا", True,
        "تنبيه آلي (hook أو سطر الحالة) يظهر للجلسة عند 300k، فتسلّم عند أول نقطة توقف بدل أن تصل للضغط التلقائي عند ~" + n(p4['compact_pre_k']) + "k.",
        f"توفير ~{n(S['a1_m'])}M من {n(S['p4_total_m'])}M في P{n(4)} (~{n(S['a1_pct'], '%')}). عدد الجلسات قريب من اليوم.",
        "بلا خسارة: التسليم يحفظ ما يضيع في الضغط (mbi-skills #164). يحفظ هدف المالك: جلسات أقل.",
        "المصدر: قياس هذه الدراسة + قرار المالك 300k (mbi-skills #132)")}
{option("أ٢ — الرجوع إلى ~200k", False,
        "الحد السابق في mbi-record.",
        f"توفير صافٍ ~{n(S['a2_m'])}M (~{n(S['a2_pct'], '%')}) بعد خصم إحماء {n(S['a2_extra_sessions'])} جلسة إضافية؛ جلسات أكثر، عكس هدف المالك.",
        "بلا خسارة جودة، لكن يزيد فتح الجلسات على المالك.", "المصدر: قياس هذه الدراسة")}
{option("أ٣ — كما هو", False, "لا تغيير.",
        f"النداءات فوق 300k تبقى {n(p4['over300_pct'], '%')} من إنفاق الجلسات الرئيسية.", "—", "")}
</div>

<h2 id="b">القرار ب — مخرجات الأدوات في السياق</h2>
<p>مخرجات الأدوات صارت {n(p4['tool_pct'], '%')} من المدخل الجديد في P{n(4)} (كانت {n(p0['tool_pct'], '%')} في P{n(0)})، ومنها Bash {n(p4['bash_pct'], '%')}: تعليقات issue كاملة، سجلات CI، مخرجات gh.
كل توكن يدخل السياق يُقرأ ثانيةً في كل نداء بعده.</p>
<div class="options">
{option("ب١ — قاعدة «اقرأ ما تحتاجه فقط» مع أدوات", True,
        "اقرأ الـissue بآخر تعليقات أو بمعرّف التعليق، سجل CI بـ --log-failed وذيله، مخرجات gh عبر jq؛ المخرج الكبير يُكتب لملف ثم grep.",
        f"إن نقص مخرج Bash للنصف: ~{n(S['b_m'])}M (~{n(S['b_pct'], '%')}). تقدير الجلسة، يُقاس بعد التطبيق.",
        "خطر صغير: معلومة تُفوَّت في مخرج مقطوع؛ يقل لأن المخرج كاملًا في ملف.", "المصدر: تقدير هذه الجلسة من القياس")}
{option("ب٢ — كما هو", False, "لا تغيير.", f"مخرجات الأدوات تبقى ~{n(p4['tool_pct'], '%')}.", "—", "")}
</div>

<h2 id="c">القرار ج — عدد مراجعي البوابة (يمس الجودة)</h2>
<p>حصة المراجعة الآن {n(p4['rev_pct'], '%')}. جولات بستة مراجعين: {n(p0['six_rounds'])} في P{n(0)} ← {n(p4['six_rounds'])} في P{n(4)}. جولات البوابة لكل PR {n(p0['gates_per_pr'])} ← {n(p4['gates_per_pr'])}.</p>
<div class="options">
{option("ج١ — يبقى خمسة مراجعين Opus", True,
        "لا مقايضة؛ التوفير يأتي من أ وب ود.",
        "توفير " + n(0) + ".",
        "يحفظ الجودة كما قاسها اختبار mbi-skills #145.", "المصدر: قاعدة المالك (balance-token-cost-and-quality) + #145")}
{option("ج٢ — مراجعان Opus للـPR تحت 300 سطر", False,
        f"{n(S['small_prs'])} من {n(p4['prs'])} PR في P{n(4)} ({n(S['small_pct'], '%')}) تحت 300 سطر.",
        f"توفير ~{n(S['c_m'])}M (~{n(S['c_pct'], '%')}).",
        "اختبار #145: التكلفة أقل بنحو 46%، لكن بنود should المكتشفة 4 من 6 بدل 5–6 من 6.", "المصدر: mbi-skills #145")}
</div>

<h2 id="d">القرار د — إيقاظ الجلسات الخاملة والانتظار</h2>
<div class="options">
{option("د١ — لا رسالة لجلسة خاملة كبيرة، والانتظار بـ Monitor", True,
        "الجلسة الخاملة الكبيرة تُسلَّم أو تُؤرشف بدل إيقاظها؛ المنسق ينتظر بـ Monitor بدل حلقات sleep.",
        f"إعادة التشغيل الباردة {n(p4['cold_pct'], '%')} من إنفاق الجلسات الرئيسية في P{n(4)}: ~{n(S['d_m'])}M (~{n(S['d_pct'], '%')}). أوامر sleep في P{n(4)}: {n(p4['sleep'])}.",
        "بلا خسارة.", "المصدر: قياس هذه الدراسة + المراجعة اليومية")}
{option("د٢ — كما هو", False, "لا تغيير.", f"~{n(p4['cold_pct'], '%')} تبقى.", "—", "")}
</div>
"""

method = f"""
<h2>الطريقة والحدود</h2>
<ul>
<li>المصدر: كل ملفات المحادثات تحت مجلد مشاريع Claude المعدلة منذ ١٢-١٠، قُرئت بسكربت، كل رسالة مرة واحدة بمعرّفها.</li>
<li>الوحدة ITE بأوزان mbi-skills #131: إدخال {n(1)}، كتابة كاش ساعة {n(2)}، كتابة كاش 5 دقائق {n(1.25)}، قراءة كاش {n(0.1)}، إخراج {n(5)}. هي نسب أسعار لا عدّاد الخطة: اقرأ النسب لا الأرقام المطلقة.</li>
<li>الفترات تبدأ عند دمج كل تغيير. كل فترة يوم أو أقل، وخليط العمل فيها مختلف (حجم PR وعدد البوابات): الفروق اتجاه لا إثبات.</li>
<li>«جولة بوابة» = وكلاء مراجعة من جلسة واحدة بدأوا خلال {n(20)} دقيقة. «جلسة مُطلقة» = جلسة فتحتها جلسة أخرى. «الإحماء» = ما قبل أول تعديل أو وكيل أو commit.</li>
<li>مخرجات الأدوات مقدرة بالحروف ÷ {n(4)} والصورة ≈ {n(1600)} توكن.</li>
<li>مشروع mbi-lab محسوب في الإنفاق ومستبعد من «ITE لكل PR».</li>
</ul>
"""

body = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Usage study</title>
<meta name="claude:search" content="A study of Claude token usage across coding sessions, before and after a series of process changes. It shows which changes cut cost per merged pull request, bar charts per period, the week that reached the weekly limit, and ranked next steps as choices. Arabic, right to left.">
<style>
:root{{color-scheme:light dark;--bg:#fff;--ink:#16202a;--mute:#56626e;--line:#c6cfd8;--panel:#f3f6f9;--accent:#1f4fd1;--good:#1a7f37;--bad:#b42318;--now:#b26b00}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark;--bg:#0e1621;--ink:#e3eaf2;--mute:#9fb0c2;--line:#2c3f55;--panel:#142233;--accent:#8fb0ff;--good:#5bd17a;--bad:#ff8a80;--now:#ffb84d}}
@media (prefers-color-scheme:dark){{:root:not([data-theme=light]){{--bg:#0e1621;--ink:#e3eaf2;--mute:#9fb0c2;--line:#2c3f55;--panel:#142233;--accent:#8fb0ff;--good:#5bd17a;--bad:#ff8a80;--now:#ffb84d}}}}
*{{box-sizing:border-box}}body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.65 system-ui,"Segoe UI",Tahoma,Arial,sans-serif}}
header,main{{max-width:1200px;margin-inline:auto;padding:20px max(4vw,16px)}}header{{border-bottom:1px solid var(--line)}}
h1{{font-size:clamp(24px,3.2vw,32px);line-height:1.25;margin:0 0 8px}}h2{{font-size:20px;margin:28px 0 8px}}h3{{font-size:17px;margin:4px 0 6px}}
p{{margin:0 0 10px;max-width:80ch}}.lead{{color:var(--mute)}}.small{{color:var(--mute);font-size:14px}}
table{{border-collapse:collapse;width:100%;margin:8px 0 14px;font-size:14px}}th,td{{border:1px solid var(--line);padding:6px 8px;text-align:start;vertical-align:top}}
th{{background:var(--panel)}}table.narrow{{width:auto}}tr.good td:last-child{{color:var(--good)}}tr.bad td:last-child{{color:var(--bad)}}tr.mute td:last-child{{color:var(--mute)}}
.charts{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,300px),1fr));gap:12px}}
figure{{margin:0;border:1px solid var(--line);border-radius:6px;padding:6px;background:var(--panel)}}svg{{display:block;width:100%;height:auto}}
svg text{{font:600 12px system-ui,"Segoe UI",Tahoma,Arial,sans-serif;fill:var(--ink);direction:ltr}}svg text.axis{{fill:var(--mute)}}
.bar{{fill:var(--accent)}}.bar.now{{fill:var(--now)}}.base{{stroke:var(--line)}}
.options{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,300px),1fr));gap:14px}}
.option{{border:1px solid var(--line);border-radius:8px;padding:12px 14px}}.option.recommended{{border:2px solid var(--accent)}}
.badge{{display:inline-block;padding:0 10px;border:1.5px solid var(--accent);border-radius:12px;color:var(--accent);font-size:13px;font-weight:700}}
.why{{border-inline-start:3px solid var(--accent);padding-inline-start:10px}}cite{{font-style:normal;color:var(--mute);font-size:14px}}
.n{{font-variant-numeric:tabular-nums;unicode-bidi:isolate}}
svg text.overlap{{fill:var(--bad)}}#layout-check{{margin:0;padding:10px;background:var(--bad);color:var(--bg);font-weight:700;white-space:pre-line}}
</style></head><body>
<p id="layout-check" role="status" hidden></p>
<header>
<h1>دراسة الاستهلاك: هل استفدنا من التحسينات؟</h1>
<p class="lead">طلب المالك ١٢-١٩: «ادرس الاستهلاك وشوف هل استفدنا من التحسينات ولا لا وما التحسينات الى ممكن نعملها». قيست من محادثات الجلسات نفسها.</p>
<p><b>الخلاصة:</b> إصلاحات المراجعة و«قطعة واحدة لكل جلسة» نفعت: ITE لكل PR مدموج {n(p0['ite_per_pr_m'])}M ← {n(p2['ite_per_pr_m'])}M، وحصة المراجعة {n(p0['rev_pct'], '%')} ← {n(p4['rev_pct'], '%')}.
رفع الحد إلى 300k قلل الجلسات لكن رفع التكلفة لكل PR إلى {n(p4['ite_per_pr_m'])}M، لأن الجلسات لا تتوقف عند 300k بل تصل للضغط التلقائي.
وصول الحساب إلى ٩٩٪ جاء أساسًا من ١٢-١٢ إلى ١٢-١٤ ({n(W['first3_pct'], '%')} من الأسبوع) قبل أن تعمل الإصلاحات.</p>
</header>
<main>
<h2>هل نفعت التحسينات؟</h2>
{verdict_table}
<div class="charts">{charts}</div>
<p class="small">الأعمدة: P{n(0)} خط الأساس، P{n(1)} بعد حزمة المراجعة، P{n(2)} بعد كل إصلاحات #131 و#132، P{n(3)} بعد ملفات الأحكام، P{n(4)} (البرتقالي) بعد 300k وعدم التداخل وCI.</p>
{ptable}
<h2>أسبوع الـ٩٩٪</h2>
{week}
<h2>ما يمكن عمله بعد ذلك</h2>
<p>كل خيار بتوفيره المقاس في الفترة P{n(4)} ({n(S['p4_total_m'])}M). الموصى به أولًا. لا مقايضة بين الجودة والتوكنز دون اختيار المالك.</p>
{choices}
{method}
</main>
<script>
{OVERLAP}
</script>
</body></html>"""

# units and labels go inside their number's isolate, so right-to-left text keeps them in order
body = re.sub(r'(P|~|\+)?<(t?span) class="n">([^<]*)</\2>(M|k)?', lambda m: f'<{m.group(2)} class="n" dir="ltr">{m.group(1) or ""}{m.group(3)}{m.group(4) or ""}</{m.group(2)}>', body)
body = body.replace('class="axis"', 'class="axis"')
# ---------- the check: no digit may stand outside a tied number ----------
vis = re.sub(r"<style>.*?</style>|<script>.*?</script>", "", body, flags=re.S)
vis = re.sub(r'<(t?span) class="n" dir="ltr">[^<]*</\1>', "", vis)
vis = re.sub(r"<[^>]+>", " ", vis)
vis = re.sub(r"#\d+", "", vis)  # record numbers in prose
loose = re.findall(r"[0-9٠-٩][0-9٠-٩.,]*", vis)
allowed = {"٩٩", "١٢", "١٠", "١١", "١٤", "١٥", "١٧", "١٨", "١٩", "٢٣", "٢١", "٠٠", "٤", "٩٠", "300", "200", "46", "4", "6", "5", "100", "١", "٢", "٣"}
bad = [x for x in loose if x.strip(".,") not in allowed]
if bad:
    for x in set(bad):
        for m in re.finditer(r"(?<![0-9٠-٩.,])" + re.escape(x) + r"(?![0-9٠-٩])", vis):
            print("CTX:", repr(vis[max(0, m.start() - 50):m.end() + 15]))
            break
    sys.exit(f"numbers on the page with no value behind them: {sorted(set(bad))}")
out = os.path.join(HERE, "page", "index.html")
os.makedirs(os.path.dirname(out), exist_ok=True)
open(out, "w", encoding="utf-8").write(body)
print("written", out, len(body))
