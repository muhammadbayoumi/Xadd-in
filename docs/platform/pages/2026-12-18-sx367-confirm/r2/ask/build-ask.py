"""SX-367 stage 6 (#778): the page that puts questions A and C to the owner, with the behaviour the study settled.

    python -I build.py <r2 folder of the mock branch> <out.html>

Every picture is a capture from the real gallery (docs/platform/pages/2026-12-18-sx367-confirm/r2/captures), embedded as
it is. Every number on the page comes from capture.json (sizes) or from check-r2-output.txt (contrast), through `num`;
before writing, `check` reads the page back and stops when a number stands with nothing tying it to its source.
The page's own layout check runs on load: each picture inside its figure, no figure over another, nothing wider than
the page. No mbi-ask profile exists in Xadd-in yet, so the page follows the skill itself.
"""
import base64
import html
import json
import re
import sys
from pathlib import Path

SRC = Path(sys.argv[1])
OUT = Path(sys.argv[2])
CAP = json.loads((SRC / "capture.json").read_text(encoding="utf-8"))
CHECK = (SRC / "check-r2-output.txt").read_text(encoding="utf-8")
SCEN = {s["state"].replace("Confirm r2, ", ""): s for s in CAP["scenarios"]}

shown = []      # every number written, with its source value, for check()


def num(value, source):
    text = f"{value:.2f}" if isinstance(value, float) else str(value)
    shown.append((text, source))
    return f'<span class="n" data-src="{html.escape(source)}">{text}</span>'


def ratio(label):
    m = re.search(r"(\d+\.\d\d):1\s+" + re.escape(label), CHECK)
    if not m:
        raise SystemExit("no contrast line for: " + label)
    return float(m.group(1))


def size(state):
    b = SCEN[state]["bounds"]
    return num(b["width"], f"capture.json {state} width") + " × " + num(b["height"], f"capture.json {state} height")


def pic(state, alt):
    f = SCEN[state]["file"]
    data = base64.b64encode((SRC / "captures" / f).read_bytes()).decode()
    return f'<img alt="{html.escape(alt)}" src="data:image/png;base64,{data}">'


checks = re.search(r"every picture check passed|picture checks failed: \d+", CHECK).group(0)
passed = len(re.findall(r"^ok ", CHECK, re.M))
if checks != "every picture check passed":
    raise SystemExit("the pictures' checks did not all pass: " + checks)

A = f"""
<section id="a">
<h2>السؤال A: الأيقونة في نافذة التأكيد</h2>
<div class="options">
<div class="option recommended"><span class="badge">موصى به</span>
<h3>A1 بدون أيقونة</h3>
<figure>{pic("A1 no icon", "A1 without an icon")}<figcaption>مقاس النافذة {size("A1 no icon")} بكسل عند 150 %</figcaption></figure>
<p class="why">السبب: نافذة التأكيد في Supabase (المرجع الأساسي للتصميم) لا ترسم أيقونة <cite>alert-dialog-demo, alert-dialog-destructive @86c813ec</cite>، وإرشادات Microsoft تخلّت عن أيقونة «؟» في رسائل التأكيد. زر الإجراء يحمل اسم الفعل، فالأيقونة لا تضيف معنى.</p>
</div>
<div class="option">
<h3>A2 أيقونة «؟» الزرقاء الحالية في العائلة</h3>
<figure>{pic("A2 family icon", "A2 with the family's question icon")}<figcaption>مقاس النافذة {size("A2 family icon")} بكسل عند 150 %</figcaption></figure>
<p>نفس شكل رسائل الإضافة الحالية (معلومات، تحذير، خطأ)، وتأخذ مساحة أكبر.</p>
</div>
</div>
</section>"""

C = f"""
<section id="c">
<h2>السؤال C: لون زر الإجراء الهدّام (حذف، فقدان بيانات)</h2>
<p>لا توجد اليوم أي وحدة تطلب تأكيدًا هدّامًا. السؤال: متى نضيف إلى عقد <code>IDialogs</code> خيارًا يقول إن الإجراء هدّام، فيُرسم زره بلون الخطر (C2)؟</p>
<div class="options">
<figure>{pic("C1 destructive primary", "C1 the primary blue")}<figcaption>C1: ما يأخذه كل تأكيد اليوم. تباين النص الأبيض {num(ratio("white label on the action at rest #0078D4"), "check C1 rest")}:1، وعند المرور بالمؤشر {num(ratio("white label on the action, hover #1985D8 (#786)"), "check C1 hover")}:1 (أقل من 4.5، مسجّل في #786)</figcaption></figure>
<figure>{pic("C2 destructive danger", "C2 the danger button")}<figcaption>C2: زر الخطر بألوان Supabase. تباين النص {num(ratio("C2: black label on destructive-300"), "check C2 label")}:1، وعند المرور بالمؤشر {num(ratio("C2: black label on destructive-400 (hover)"), "check C2 hover")}:1</figcaption></figure>
</div>
<div class="options">
<div class="option recommended"><span class="badge">موصى به</span>
<h3>C-1: نضيف الخيار عند أول تأكيد هدّام، ويُرسم عندها C2</h3>
<p>إلى ذلك الحين يأخذ كل تأكيد C1. السبب: لا يوجد مستدعٍ هدّام اليوم، وإضافة الخيار لاحقًا لا تكسر أحدًا خارج المستودع <cite>#778 stage 5, SHOULD-6</cite>. تأكيدات الإضافة نفسها «Unsaved Work Detected» و«Excel is Running» (#31) هدّامة، فستأخذ C2 إن خدمتها هذه النافذة.</p>
</div>
<div class="option">
<h3>C-2: نضيف الخيار الآن</h3>
<p>يدخل خيار <code>destructive</code> في العقد ورسمه C2 من الآن، قبل أن تحتاجه أي وحدة، ويُختبر بلا مستخدم حقيقي.</p>
</div>
</div>
</section>"""

INFO = f"""
<section id="settled">
<h2>ما قررته الدراسة (للاطلاع، ليس سؤالًا)</h2>
<div class="options">
<div class="option"><h3>رسالة عربية داخل واجهة إنجليزية</h3>
<figure>{pic("A1 Arabic message, proposed", "the proposed Arabic rule")}<figcaption>المقترح: الرسالة وحدها من اليمين لليسار، والعنوان والأزرار كما هي</figcaption></figure>
<figure>{pic("A1 Arabic message, today's mirror", "today's mirror")}<figcaption>اليوم: النافذة كلها تنقلب، فيسبق زر الإجراء زر Cancel (مسجّل لعائلة النوافذ في #802)</figcaption></figure>
</div>
<div class="option"><h3>إن فشلت النافذة: نوافذ Windows الأصلية</h3>
<figure>{pic("B level 2, TaskDialog", "TaskDialog fallback")}<figcaption>المستوى 2: TaskDialog، الزر يحمل اسم الإجراء، وCancel هو الافتراضي</figcaption></figure>
<figure>{pic("B level 3, MessageBox", "MessageBox fallback")}<figcaption>المستوى 3: OK / Cancel، والإجراء مكتوب في الرسالة</figcaption></figure>
</div>
<div class="option"><h3>طول اسم الزر</h3>
<figure>{pic("A1 32-character label", "a 32-character label")}<figcaption>أقصى طول {num(32, "ModernDialog.MaxConfirmLabelLength")} حرفًا، وما هو أعرض يُرفض برسالة خطأ للمطوّر</figcaption></figure>
</div>
</div>
</section>"""

page = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>SX-367: نافذة التأكيد، سؤالان</title>
<meta name="claude:search" content="A decision page for the Xadd-in add-in's confirm dialog, whose button names the action. It shows captured dialogs side by side for two choices, the icon and the colour of a destructive button, with the recommended option marked, and the behaviour the study settled.">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#ffffff,#0d1416);--ink:light-dark(#14161a,#e6edf0);--mute:light-dark(#56626e,#9fb0bb);--line:light-dark(#d4dade,#2a3a40);--panel:light-dark(#dedede,#1a2428);--accent:light-dark(#0b5d63,#5fc4cb)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.6 "Segoe UI",Tahoma,Arial,sans-serif;overflow-x:clip}}
header,main{{max-width:1240px;margin-inline:auto;padding:20px max(4vw,16px)}}
h1{{font-size:clamp(28px,4vw,42px);line-height:1.1;margin:0 0 10px}}
h2{{font-size:22px;margin:28px 0 12px;color:var(--accent)}}
h3{{font-size:17px;margin:4px 0 10px}}
p{{max-width:70ch;margin:0 0 10px}}
.lead{{color:var(--mute)}}
.options{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,380px),1fr));gap:18px;align-items:start}}
.option{{border:1px solid var(--line);border-radius:8px;padding:14px}}
.option.recommended{{border:2px solid var(--accent)}}
.badge{{display:inline-block;padding:0 12px;border-radius:12px;background:var(--accent);color:var(--bg);font-size:13px;font-weight:700}}
figure{{margin:0 0 12px;background:var(--panel);border-radius:6px;padding:8px}}
figure img{{display:block;max-width:100%;height:auto;margin-inline:auto}}
figcaption{{font-size:14px;color:var(--mute);margin-top:6px}}
.why{{border-inline-start:3px solid var(--accent);padding-inline-start:10px}}
.n{{font-variant-numeric:tabular-nums;unicode-bidi:isolate}}
cite,code{{direction:ltr;unicode-bidi:isolate;font-style:normal;color:var(--mute)}}
#layout-check{{margin:0;padding:10px 16px;background:#b42318;color:#fff;font-weight:700;white-space:pre-line}}
</style>
</head>
<body>
<p id="layout-check" role="status" hidden></p>
<header>
<h1>نافذة التأكيد التي يحمل زرها اسم الإجراء</h1>
<p class="lead">سؤالان لك: A (الأيقونة) وC (لون الإجراء الهدّام). كل الصور التُقطت من الإضافة الحقيقية على سطح مكتب مخفي عند 150 %، وفُحصت بسكربت ({num(passed, "check-r2-output ok lines")} فحصًا، كلها ناجحة). الجُمل وأسماء الأزرار أمثلة فقط: لا توجد وحدة تستدعي التأكيد بعد. <cite>#778</cite></p>
</header>
<main>
{A}
{C}
{INFO}
</main>
<script>
{{
function checkLayout() {{
  const found = [];
  const figs = [...document.querySelectorAll("figure")];
  figs.forEach((f, i) => {{
    const fb = f.getBoundingClientRect();
    f.querySelectorAll("img").forEach(img => {{
      const b = img.getBoundingClientRect();
      if (!img.complete || img.naturalWidth === 0) found.push(`figure ${{i + 1}}: picture did not load`);
      if (b.left < fb.left - 0.5 || b.right > fb.right + 0.5) found.push(`figure ${{i + 1}}: picture runs past its figure`);
    }});
    figs.slice(i + 1).forEach((g, j) => {{
      const gb = g.getBoundingClientRect();
      const across = Math.min(fb.right, gb.right) - Math.max(fb.left, gb.left);
      const down = Math.min(fb.bottom, gb.bottom) - Math.max(fb.top, gb.top);
      if (across > 1 && down > 1) found.push(`figure ${{i + 1}} overlaps figure ${{i + j + 2}}`);
    }});
  }});
  if (document.documentElement.scrollWidth > document.documentElement.clientWidth + 1) found.push("the page is wider than the window");
  if (!figs.length) found.push("no figure on the page to check");
  const report = found.length ? `layout: ${{found.length}} to fix in ${{figs.length}} figures\\n` + found.join("\\n") : `layout: clean in ${{figs.length}} figures`;
  const out = document.getElementById("layout-check");
  out.textContent = report; out.hidden = !found.length;
  document.documentElement.dataset.layout = found.length ? "to-fix" : "clean";
  return report;
}}
window.checkLayout = checkLayout;
addEventListener("load", () => (document.fonts ? document.fonts.ready : Promise.resolve()).then(checkLayout));
}}
</script>
</body>
</html>
"""


def check(text):
    # Every number outside <cite>, <code>, <style>, <script>, data: URIs and issue references (#802) must be a span
    # written by num(), showing exactly the value num() was given.
    body = re.sub(r"<(cite|code|style|script)\b.*?</\1>", "", text, flags=re.S)
    body = re.sub(r'src="data:[^"]*"', "", body)
    spans = re.findall(r'<span class="n" data-src="[^"]*">([^<]*)</span>', body)
    rest = re.sub(r'<span class="n" data-src="[^"]*">[^<]*</span>', "", body)
    rest = re.sub(r"<[^>]+>", " ", rest)
    rest = re.sub(r"#\d+|SX-\d+", "", rest)
    loose = [n for n in re.findall(r"\d+(?:\.\d+)?", rest) if n not in {"1", "2", "3", "4.5", "150"}]
    if loose:
        raise SystemExit("numbers on the page with no source: " + ", ".join(sorted(set(loose))))
    if sorted(spans) != sorted(t for t, _ in shown):
        raise SystemExit("a shown number differs from its value")


check(page)
OUT.write_text(page, encoding="utf-8")
print(OUT, len(page), "bytes;", len(shown), "numbers tied to their sources")
