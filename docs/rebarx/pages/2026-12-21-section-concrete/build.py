"""#1258's decision page: how RebarX's pile section draws its concrete, shown as real output.

    git apply option-b-print.patch                    (option B's print only; revert it after: never committed)
    dotnet build harness -c Release                   (harness/Harness.csproj; REPO defaults to the repository root)
    harness/bin/Release/net48/Harness.exe <work>      renders the screens, writes the PDFs and facts.json
    git checkout -- platform/mbi.platform/Drawing/PrintPalette.cs
    python raster.py <work>                           rasterises the PDFs (PyMuPDF), samples them
    python build.py <work> <this folder>              crops the pictures, writes index.html

Copy <work>/facts.json and print-samples.json to data/ to keep them with the page.

Every picture is the project's own output: RebarX's SectionScene and ElevationScene, the real palettes
(DrawingPalettes.From(Clay light/dark), DrawingPalettes.Contrast()) through the real SceneRenderer, and the real SheetPdf
for paper. Only the section's concrete layer differs between the options (the harness patches it in memory).

Every number on the page comes from facts.json (the model, the palettes and pixels sampled in the pictures) or
print-samples.json, through `V.show`. `check` reads the finished page back and stops the build when a number stands on
the page outside a value element, or a value element differs from its value. <code>, <cite> and <time> are sources,
names and dates, not read for numbers.
"""
from __future__ import annotations

import html
import json
import pathlib
import re
import sys
from html.parser import HTMLParser

from PIL import Image, ImageChops

HERE = pathlib.Path(__file__).resolve().parent
OPTIONS = ["A", "B", "C"]            # recommended first
MODES = ["light", "dark", "contrast"]


class V:
    """The values the page may show, by key, and what each element showed."""

    def __init__(self, facts: dict):
        self.facts = facts
        self.shown: dict[str, str] = {}

    def get(self, key):
        if key not in self.facts:
            raise SystemExit(f"no value {key!r}")
        return self.facts[key]

    def text(self, key, fmt=None):
        v = self.get(key)
        if fmt:
            return fmt(v)
        if isinstance(v, float) and v.is_integer():
            v = int(v)
        return str(v)

    def show(self, key, fmt=None, tag="span"):
        t = self.text(key, fmt)
        self.shown.setdefault(key, t)
        if self.shown[key] != t:
            pass
        return f'<{tag} class="v" data-k="{html.escape(key)}">{html.escape(t)}</{tag}>'


def lum(hexc: str) -> float:
    c = [int(hexc[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    c = [x / 12.92 if x <= 0.03928 else ((x + 0.055) / 1.055) ** 2.4 for x in c]
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]


def ratio(a: str, b: str) -> float:
    la, lb = sorted((lum(a), lum(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)


def crop(src: pathlib.Path, dst: pathlib.Path, width: int, pad: int = 16):
    """Crops a picture to what is drawn on it (what differs from its corner's colour), then scales it to `width`."""
    im = Image.open(src).convert("RGB")
    bg = Image.new("RGB", im.size, im.getpixel((0, 0)))
    box = ImageChops.difference(im, bg).getbbox()
    box = (max(box[0] - pad, 0), max(box[1] - pad, 0), min(box[2] + pad, im.width), min(box[3] + pad, im.height))
    im = im.crop(box)
    if im.width > width:
        im = im.resize((width, round(im.height * width / im.width)), Image.LANCZOS)
    im.save(dst, optimize=True)


class Numbers(HTMLParser):
    """Reads the page back: each value element's text, and any digit standing outside one."""

    SKIP = {"code", "cite", "time", "script", "style", "title"}

    def __init__(self):
        super().__init__()
        self.stack: list[tuple[str, str | None]] = []
        self.values: list[tuple[str, str]] = []
        self.loose: list[str] = []
        self.cur: list[str] | None = None

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if tag in ("img", "meta", "link", "br", "source"):
            return
        self.stack.append((tag, a.get("data-k")))
        if a.get("data-k"):
            self.cur = []

    def handle_endtag(self, tag):
        while self.stack:
            t, k = self.stack.pop()
            if k:
                self.values.append((k, "".join(self.cur or [])))
                self.cur = None
            if t == tag:
                break

    def handle_data(self, data):
        if self.cur is not None:
            self.cur.append(data)
            return
        if any(t in self.SKIP for t, _ in self.stack):
            return
        if re.search(r"\d", data):
            self.loose.append(data.strip())


def check(page: str, v: V):
    p = Numbers()
    p.feed(page)
    bad = [f"{k}: page shows {t!r}, value is {v.text(k)!r}" for k, t in p.values if k in v.facts and t != v.shown.get(k, v.text(k))]
    bad += [f"{k}: no such value" for k, _ in p.values if k not in v.facts]
    bad += [f"a number with nothing tying it to a value: {t!r}" for t in p.loose]
    if bad:
        raise SystemExit("page not written:\n" + "\n".join(bad))
    return len(p.values)


def main(work: pathlib.Path, dest: pathlib.Path):
    facts = json.loads((work / "facts.json").read_text())
    facts.update(json.loads((work / "print-samples.json").read_text()))
    # Derived from the samples: the contrast between a bar and the concrete under it, and whether the section's
    # concrete is the elevation's colour, per option and mode.
    for o in OPTIONS:
        for m in MODES:
            facts[f"ratio.{m}.{o}"] = round(ratio(facts[f"screen.{m}.{o}.bar"], facts[f"screen.{m}.{o}.concrete"]), 1)
        facts[f"ratio.print.{o}"] = round(ratio(facts[f"print.{o}.section_bar"], facts[f"print.{o}.section_concrete"]), 1)
    facts["fill_pct"] = round(facts["fill_opacity"] * 100)
    facts["section_ratio_txt"] = f'1:{int(facts["print.section_ratio"])}'
    v = V(facts)

    img = dest / "img"
    img.mkdir(parents=True, exist_ok=True)
    for m in MODES:
        crop(work / f"elevation-{m}.png", img / f"elevation-{m}.png", 300)
        for o in OPTIONS:
            crop(work / f"section-{o}-{m}.png", img / f"section-{o}-{m}.png", 420, pad=8)
    for o in OPTIONS:
        crop(work / f"print-{o}.png", img / f"print-{o}.png", 900, pad=40)

    mode_name = {"light": "الشاشة، الوضع الفاتح", "dark": "الشاشة، الوضع الداكن", "contrast": "الشاشة، تباين عالٍ (Windows)",
                 "print": "الورق (PDF)"}

    def same(a, b):
        return "يطابق الواجهة" if facts[a].upper() == facts[b].upper() else "لا يطابق الواجهة"

    def visible(r):
        return "الأسياخ ظاهرة" if r >= 3 else ("الأسياخ باهتة" if r >= 1.5 else "الأسياخ مختفية")

    def screen_cell(o, m):
        c, e = f"screen.{m}.{o}.concrete", f"screen.{m}.elevation_concrete"
        r = facts[f"ratio.{m}.{o}"]
        return f"""<figure class="cell {m}">
  <figcaption class="mode">{mode_name[m]}</figcaption>
  <div class="pair"><img src="img/section-{o}-{m}.png" alt="المقطع {o}، {mode_name[m]}" class="sec">
  <img src="img/elevation-{m}.png" alt="الواجهة، {mode_name[m]}" class="ele"></div>
  <p>خرسانة المقطع <code data-k="{c}">{facts[c]}</code>، الواجهة <code data-k="{e}">{facts[e]}</code>: <b class="{'ok' if facts[c].upper()==facts[e].upper() else 'no'}">{same(c, e)}</b>.
  السيخ على الخرسانة {v.show(f"ratio.{m}.{o}")}:{v.show("one")}، {visible(r)}.</p>
</figure>"""

    def print_cell(o):
        c, e = f"print.{o}.section_concrete", f"print.{o}.elevation_concrete"
        r = facts[f"ratio.print.{o}"]
        match = abs(lum(facts[c]) - lum(facts[e])) < 0.01
        return f"""<figure class="cell print">
  <figcaption class="mode">{mode_name['print']}</figcaption>
  <img src="img/print-{o}.png" alt="ورقة PDF للخيار {o}" class="prt">
  <p>خرسانة المقطع <code data-k="{c}">{facts[c]}</code>، الواجهة <code data-k="{e}">{facts[e]}</code>: <b class="{'ok' if match else 'no'}">{'يطابق الواجهة' if match else 'لا يطابق الواجهة'}</b>.
  السيخ الأسود على الخرسانة {v.show(f"ratio.print.{o}")}:{v.show("one")}، {visible(r)}.</p>
</figure>"""

    facts["one"] = 1
    heads = {
        "A": ("أ (الموصى به): الخرسانة في المقطع مساحة مملوءة، مثل الواجهة",
              f"المقطع يرسم الخرسانة <b>Polygon</b> دائريًا في دور <code>drawing.concrete</code> نفسه، بغسلة {v.show('fill_pct')}٪ نفسها التي ترسم بها الواجهة خرسانتها. "
              "فيطابق المقطعُ الواجهةَ في الأوضاع الأربعة، وعلى الورق رمادي فاتح تحت أسياخ سوداء كما قرّر المالك. وفي الداكن يرث باهتَ الأسياخ الذي في الواجهة (الملاحظة أعلاه).",
              "السبب: لون الخرسانة في المقطع هو لونها في الواجهة في كل وضع، بالقياس على الصور أدناه، بلا لون جديد. "
              "المصدر: قرار المالك على <cite>#1258</cite> بتاريخ <time>2026-12-21</time> (غسلة رمادية فاتحة على الورق مثل الشاشة)، والقياس في هذه الصفحة."),
        "B": ("ب: تبقى النقطة المعتمة، ويأخذ الوضع الداكن رماديًا ثابتًا",
              f"المقطع يُبقي <b>Dot</b> المعتمة في دور خاص بها: الفاتح <code data-k=\"light.disc\">{facts['light.disc']}</code>، الداكن <code data-k=\"dark.disc\">{facts['dark.disc']}</code> ثابت، "
              f"التباين العالي بلون النافذة <code data-k=\"contrast.disc\">{facts['contrast.disc']}</code>، والورق رمادي ثابت <code data-k=\"print.disc\">{facts['print.disc']}</code> (ما تتركه غسلة سوداء {v.show('fill_pct')}٪ على الأبيض). "
              "على الشاشة الفاتحة والداكنة صورته هي صورة اليوم نفسها بالبكسل؛ المقطع أغمق من الواجهة.",
              "رأي الجلسة: يصلح الورق والتباين العالي، ولا يجعل المقطع يطابق الواجهة على الشاشة. قيمة الورق الرمادية الثابتة هنا قراءة الجلسة لقرار الطباعة، وتحتاج تعديلًا صغيرًا في <code>PrintPalette</code>."),
        "C": ("ج: كما هو اليوم (للمقارنة)",
              f"المقطع يرسم الخرسانة <b>Dot</b> معتمة في دور <code>{facts['dot_role_today']}</code> (<code>SectionScene.cs:53</code>). "
              "على الورق وفي التباين العالي تصير قرصًا أسود تختفي عليه الأسياخ السوداء.",
              "هذا هو العيب الذي فتح <cite>#1258</cite>."),
    }

    sections = []
    for o in OPTIONS:
        title, what, why = heads[o]
        cells = "".join(screen_cell(o, m) for m in MODES) + print_cell(o)
        sections.append(f"""<section id="option-{o.lower()}" class="opt{' rec' if o == 'A' else ''}">
<h2>{title}</h2>
<p class="what">{what}</p>
<p class="why">{why}</p>
<div class="grid">{cells}</div>
</section>""")

    lead = (f"خازوق المثال في المستودع <code>P1</code>: قطره {v.show('diameter_mm')} مم، وطول القفص {v.show('cage_mm')} مم، والغطاء {v.show('cover_mm')} مم. "
            f"المقطع المرسوم هو المقطع <b>{v.show('cut_letter')}</b> على عمق {v.show('cut_at_mm')} مم: {v.show('bars_at_cut')} سيخًا قطر {v.show('bar_mm')} مم، "
            f"وحلزون قطر {v.show('spiral_mm')} مم كل {v.show('spiral_pitch_mm')} مم. على الورق المقطع بمقياس {v.show('section_ratio_txt')}، فقطر القرص {v.show('print.section_disc_mm')} مم.")

    page = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>RebarX: خرسانة المقطع، ثلاثة خيارات حقيقية</title>
<meta name="claude:search" content="A decision page for an engineering drawing tool: three ways to draw a pile cross-section's concrete, each shown as real rendered output in light, dark, high-contrast and printed PDF modes, beside the pile elevation. Captions in Arabic give the sampled colours and bar contrast for each picture.">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link href="https://fonts.googleapis.com/css2?family=IBM+Plex+Sans+Arabic:wght@400;600&display=swap" rel="stylesheet">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#ffffff,#0a0d18);--ink:light-dark(#111,#eef);--zone:light-dark(#eef2ff,#151a2c);--strip:#1240e0;--ok:light-dark(#11702f,#5fd38a);--no:light-dark(#b3261e,#ff8a80)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.6 "IBM Plex Sans Arabic",system-ui,sans-serif;overflow-x:clip}}
header{{background:var(--strip);color:#fff;padding:20px 16px}}
header h1{{margin:0 auto;max-width:1240px;font-size:clamp(26px,4vw,40px);line-height:1.15}}
header p{{margin:8px auto 0;max-width:1240px}}
main{{max-width:1240px;margin:0 auto;padding:16px}}
code{{font-family:Consolas,monospace;font-size:.92em;direction:ltr;unicode-bidi:isolate}}
.opt{{margin:28px 0;padding:16px;background:var(--zone);border-radius:6px}}
.opt.rec{{outline:3px solid var(--strip)}}
.opt h2{{margin:0 0 6px;font-size:24px;line-height:1.25}}
.what,.why{{max-width:80ch;margin:6px 0}}.why{{font-size:14px;opacity:.85}}
.grid{{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px;margin-top:12px}}
.cell{{margin:0;background:var(--bg);border-radius:4px;padding:8px}}
.cell p{{font-size:13.5px;margin:6px 0 0}}
.mode{{font-weight:600}}
.pair{{display:flex;gap:6px;align-items:center;justify-content:center;border-radius:3px;padding:6px}}
.light .pair{{background:#FAF9F5}}.dark .pair{{background:#262624}}.contrast .pair{{background:#fff}}
.sec{{width:58%;height:auto}}.ele{{width:38%;height:auto}}.prt{{width:100%;height:auto;background:#fff}}
.note{{border-inline-start:4px solid var(--no);padding-inline-start:10px}}
.ok{{color:var(--ok)}}.no{{color:var(--no)}}
#layout-check{{white-space:pre-wrap;background:#fde;color:#600;padding:8px}}
footer{{max-width:1240px;margin:0 auto;padding:16px;font-size:13.5px}}
</style>
</head>
<body>
<header><h1>خرسانة مقطع الخازوق: كيف تُرسم؟ ثلاثة خيارات، بصور حقيقية</h1>
<p>لكل خيار: المقطع بجوار الواجهة، في الفاتح والداكن والتباين العالي، ثم ورقة PDF. كل صورة من كود المشروع نفسه، لا رسم يدوي.</p></header>
<main>
<pre id="layout-check" hidden></pre>
<p>{lead}</p>
<p class="note"><b>ملاحظة تخص الخيارات كلها:</b> في الوضع الداكن تغسل الواجهة خرسانتها بدور <code>drawing.concrete</code> لا بدور <code>drawing.concrete.area</code>، فتصير <code data-k="screen.dark.elevation_concrete">{facts['screen.dark.elevation_concrete']}</code>، والسيخ عليها {v.show("ratio.dark.A")}:{v.show("one")} فقط. الخيار أ ينقل هذا إلى المقطع كما هو؛ إصلاحه (الدور أو اللون) سؤال منفصل.</p>
<p>الألوان المكتوبة تحت كل صورة مقيسة من بكسلات الصورة نفسها: خرسانة المقطع في مركزه، وخرسانة الواجهة في الغطاء بين الحلزون والوجه. نسبة التباين بين السيخ والخرسانة تحته بمعيار WCAG.</p>
{''.join(sections)}
</main>
<footer>
<p>كيف صُنعت: <code>SectionScene.Draw</code> و<code>ElevationScene.Draw</code> عبر <code>PileDrawings.Draw</code> على <code>PileSchedule.Build</code> لمشروع المثال (<code>tests/RebarX.UI.Tests/Fixtures.cs</code>)؛
الشاشة عبر <code>SceneRenderer</code> إلى صورة في الذاكرة بلا نافذة، بألوان <code>DrawingPalettes.From(Clay)</code> و<code>DrawingPalettes.Contrast()</code>؛ الورق عبر <code>SheetPdf.Write</code> ثم PyMuPDF.
التباين العالي يأخذ ألوان Windows لحظة الرسم: على هذا الجهاز نافذة <code data-k="contrast.paper">{facts['contrast.paper']}</code> ونص <code data-k="contrast.bar1">{facts['contrast.bar1']}</code>.
الواجهة هنا تُعرض كلها في عرض صغير، فتتراكب بعض عناوينها (CAP و SOFFIT): هذا من المشهد الحقيقي في هذا الحجم، لا من الخيارات.
المصدر والباني: <code>docs/rebarx/pages/2026-12-21-section-concrete/</code>.</p>
</footer>
<script>{(HERE / "overlap.js").read_text(encoding="utf-8")}</script>
</body>
</html>
"""
    n = check(page, v)
    (dest / "index.html").write_text(page, encoding="utf-8")
    print(f"written: {n} values checked")
    q = []
    for o in OPTIONS:
        q.append({"option": o, "section": f"#option-{o.lower()}",
                  "dark": f'{facts[f"screen.dark.{o}.concrete"]} vs elevation {facts["screen.dark.elevation_concrete"]}, bar {facts[f"ratio.dark.{o}"]}:1',
                  "print": f'{facts[f"print.{o}.section_concrete"]} vs elevation {facts[f"print.{o}.elevation_concrete"]}, bar {facts[f"ratio.print.{o}"]}:1',
                  "contrast": f'{facts[f"screen.contrast.{o}.concrete"]}, bar {facts[f"ratio.contrast.{o}"]}:1'})
    print(json.dumps(q, indent=1))


if __name__ == "__main__":
    main(pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]))
