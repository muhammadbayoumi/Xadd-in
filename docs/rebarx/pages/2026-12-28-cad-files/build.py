"""The owner's page for #2769's open choice: python -X utf8 build.py. Every number comes from the trial's files."""
import base64
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
FILES = HERE.parents[1] / "studies" / "2026-12-28-cad-layouts" / "files" / "12-three-types"
read = {f["file"]: f for f in json.loads((FILES / "read.json").read_text(encoding="utf-8"))["files"]}
FRAME = "Frame A1.dwg"


def kb(name):
    return (FILES / name).stat().st_size / 1024


def tabs(name):
    return [l["name"] for l in read[name]["layouts"]]


types = ["P1.dwg", "P2.dwg", "P3.dwg"]
sheets = [f"P{t} - Sheet {n}.dwg" for t in (1, 2, 3) for n in (2, 3)]
options = {"A": types, "B": ["All types.dwg"], "C": sheets}
every = tabs("All types.dwg")
assert len(every) == 6
for names in options.values():
    assert sorted(t for n in names for t in tabs(n)) == sorted(every)
    assert all(l["xref"] == [".\\" + FRAME] and l["paper"] == [841, 594] for n in names for l in read[n]["layouts"])
facts = {k: (len(v) + 1, round(sum(map(kb, v)) + kb(FRAME))) for k, v in options.items()}


def drawing(key):
    names = options[key]
    y, out = 30, [f'<text x="12" y="20" class="f">{FRAME}</text>']
    for n in names:
        out.append(f'<text x="12" y="{y + 26}">{n}</text>')
        x = 190
        for t in tabs(n):
            label = t.replace(" - Sheet ", "-0")
            out.append(f'<rect x="{x}" y="{y + 8}" width="62" height="26" rx="3"/><text x="{x + 31}" y="{y + 26}" text-anchor="middle" class="t">{label}</text>')
            x += 68
        y += 38
    return f'<svg dir="ltr" viewBox="0 0 610 {y + 8}" aria-label="{key}">{"".join(out)}</svg>'


def card(key, title, text):
    files, size = facts[key]
    return f'<section><h2>{title}</h2><p class="n">عدد ملفات الـ DWG: <b>{files}</b>، حجمها <b>{size}</b> كيلوبايت</p>{drawing(key)}<p>{text}</p></section>'


def picture(name):
    return "data:image/png;base64," + base64.b64encode((HERE / name).read_bytes()).decode()


html = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>ملفات الـ CAD</title>
<meta name="claude:search" content="An Arabic decision page with three ways to split a project's CAD sheets into DWG files, each drawn as a list of files and tabs, with the recommended one first.">
<meta name="viewport" content="width=device-width,initial-scale=1"><style>
:root{{color-scheme:light dark;--bg:light-dark(#fff,#0e0e0e);--ink:light-dark(#111,#eee);--soft:light-dark(#f1f1f1,#1d1d1d);--red:light-dark(#c4001f,#ff6b7d)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}body{{margin:0;background:var(--bg);color:var(--ink);font:17px/1.7 "Segoe UI",Tahoma,sans-serif}}
main{{max-width:1000px;margin:auto;padding:28px 18px}}h1{{font-size:34px;line-height:1.25;margin:0 0 10px}}h2{{font-size:22px;margin:0}}
section{{border-top:4px solid var(--ink);padding:14px 0 18px;margin-top:22px}}section:first-of-type{{border-color:var(--red)}}.n b{{font-size:26px}}.n{{margin:4px 0}}
svg{{width:100%;max-width:720px;display:block;background:var(--soft);direction:ltr}}svg text{{font:14px "Segoe UI",sans-serif;fill:var(--ink)}}svg .t{{font-size:13px}}svg .f{{fill:var(--red)}}svg rect{{fill:var(--bg);stroke:var(--ink)}}svg text.overlap{{fill:red}}
.p{{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:12px}}figure{{margin:0}}img{{width:100%;background:#fff;border:1px solid var(--ink)}}
</style></head><body><main>
<h1>اللوحات تتقسم على كام ملف CAD؟</h1>
<p>اتفقنا على ملف للـ frame وملف للرسم بيقراه xref. الباقي: ملف الرسم يشيل كام لوحة؟ المثال مشروع تجربة فيه 3 أنواع خوازيق و{len(every)} لوحات. كل مربع هو layout (تاب) جوه الملف، والأحمر هو ملف الـ frame.</p>
{card("A", "أ. ملف لكل نوع خازوق (مُوصى به)", "كل لوحات النوع مع بعض. لو صدّرت نوع واحد، ملفه بس هو اللي بيتكتب من جديد، وملفات الأنواع التانية زي ما هي.")}
{card("B", "ب. ملف واحد لكل المشروع", "أقل عدد ملفات. بس أي تعديل في نوع بيكتب ملف المشروع كله من جديد، ومينفعش اتنين يعدلوا فيه في نفس الوقت.")}
{card("C", "ج. ملف لكل لوحة", "كل لوحة تتبعت لوحدها. بس الملفات كتير، ولوحات النوع الواحد متفرقة.")}
<section><h2>لوحتين من الملف، مطبوعين من AutoCAD</h2><p>النوع P1، من الاختيار أ.</p>
<div class="p"><figure><img src="{picture('s2.png')}" alt="Sheet 2"></figure><figure><img src="{picture('s3.png')}" alt="Sheet 3"></figure></div></section>
<pre id="layout-check" hidden></pre></main><script>{(HERE / 'overlap.js').read_text(encoding='utf-8')}</script></body></html>"""
for files, size in facts.values():
    assert f"<b>{files}</b>" in html and f"<b>{size}</b>" in html
(HERE / "index.html").write_text(html, encoding="utf-8", newline="\n")
for k, v in facts.items():
    print(k, "%d files, %d KB" % v)
