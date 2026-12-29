"""Draws the study's questions: python -I -X utf8 build.py, then shot.sh takes the pictures."""
import html
from pathlib import Path

HERE = Path(__file__).parent
XL, CAD, MBI = "#217346", "#2f5f9e", "#c15f3c"


def t(x, y, s, size=13, fill="#29261f", w=400, a="start"):
    return f'<text x="{x}" y="{y}" font-size="{size}" fill="{fill}" font-weight="{w}" text-anchor="{a}">{html.escape(s)}</text>'


def host(x, y, w, h, name, col, dead=False):
    d = ' stroke-dasharray="5 4"' if dead else ""
    out = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="5" fill="{"#f4f2ec" if dead else "#fff"}" stroke="{"#b3261e" if dead else col}" stroke-width="1.5"{d}/>'
    if dead:
        return out + t(x + 10, y + 19, name + " closed", 13, "#b3261e", 600)
    return out + f'<path d="M{x} {y+26}V{y+5}q0-5 5-5H{x+w-5}q5 0 5 5V{y+26}Z" fill="{col}"/>' + t(x + 10, y + 18, name, 13, "#fff", 600)


def mbi(x, y, w, h, title, rows, banner=None, tone="#8a5a00", back="#fdf0d2", button=None, shut=False):
    """rows: (text, muted) lines of the project tree."""
    out = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="7" fill="#faf9f5" stroke="{MBI}" stroke-width="2"/>'
    out += t(x + 10, y + 19, title, 13, MBI, 700)
    out += f'<line x1="{x}" y1="{y+27}" x2="{x+w}" y2="{y+27}" stroke="#e3ded0"/>'
    yy = y + 27
    if banner:
        out += f'<rect x="{x+1}" y="{yy}" width="{w-2}" height="24" fill="{back}"/>' + t(x + 10, yy + 17, banner, 12.5, tone, 600)
        yy += 24
    for i, (s, muted) in enumerate(rows):
        out += t(x + 12, yy + 20 + 20 * i, s, 13, "#8d887a" if muted else "#29261f")
    if button:
        bw = 9 + 7.4 * len(button)
        out += f'<rect x="{x+10}" y="{y+h-32}" width="{bw}" height="23" rx="5" fill="#fff" stroke="#b9b3a2"/>' + t(x + 10 + bw / 2, y + h - 16, button, 12.5, a="middle")
    return out


def scene(label, body, h=236):
    return f'<svg viewBox="0 0 372 {h}" role="img" aria-label="{html.escape(label)}"><rect width="372" height="{h}" rx="8" fill="#e6e2d6"/>{body}</svg>'


R, S = ("RebarX · Bridge piles", False), ("StationX · Road A", False)
two = lambda dead=False: host(10, 12, 170, 92, "Excel", XL, dead) + host(192, 12, 170, 92, "Civil 3D", CAD)
one = host(10, 12, 352, 92, "Excel / AutoCAD", XL)
helper = f'<rect x="96" y="204" width="180" height="23" rx="5" fill="#fff" stroke="{MBI}" stroke-dasharray="4 3"/>' + t(186, 220, "mbi background program", 12.5, MBI, 600, "middle")

Q1 = [
    ("أ", "نافذة لكل برنامج", "موصى به", [
        (scene("A1", two() + mbi(18, 62, 160, 100, "mbi", [R]) + mbi(200, 62, 160, 100, "mbi", [S])), "نافذتين. كل واحدة فيها أداة برنامجها بس."),
        (scene("A2", one + mbi(70, 62, 232, 110, "mbi", [R, S])), "نافذة واحدة فيها الاتنين."),
        (scene("A3", two(True) + mbi(200, 62, 160, 100, "mbi", [S]) + t(18, 82, "RebarX comes back", 13, "#5c574a") + t(18, 100, "with Excel", 13, "#5c574a")), "نافذة Excel بس بتقفل، وشغلك بيرجع لما تفتحه. StationX شغّال."),
    ]),
    ("ب", "نافذة واحدة، ومعاها برنامج صغير في الخلفية", "", [
        (scene("B1", two() + mbi(70, 62, 232, 110, "mbi", [R, S]) + helper), "نافذة واحدة فيها الاتنين، رغم إن كل أداة في برنامج."),
        (scene("B2", one + mbi(70, 62, 232, 110, "mbi", [R, S]) + helper), "نفس الشكل: نافذة واحدة فيها الاتنين."),
        (scene("B3", two(True) + mbi(70, 62, 232, 110, "mbi", [("RebarX · Excel is closed", True), S]) + helper), "النافذة بتفضل مفتوحة، وتقول إن Excel مقفول."),
    ]),
    ("ج", "نافذة واحدة عند أول برنامج يفتح", "", [
        (scene("C1", two() + mbi(18, 62, 232, 110, "mbi (in Excel)", [R, S])), "نافذة واحدة، بس Excel هو صاحبها."),
        (scene("C2", one + mbi(70, 62, 232, 110, "mbi", [R, S])), "نفس الشكل: نافذة واحدة فيها الاتنين."),
        (scene("C3", two(True) + mbi(70, 74, 232, 86, "mbi closed", [("RebarX · Bridge piles", True), ("StationX · Road A", True)]) + f'<path d="M70 74L302 160M302 74L70 160" stroke="#b3261e" stroke-width="2" opacity=".55"/>'), "لو Excel وقع، نافذة StationX بتقع معاه وانت شغّال في Civil 3D."),
    ]),
]
C1 = ["RebarX في Excel و StationX في Civil 3D", "الاتنين في برنامج واحد", "Excel قفل فجأة"]

both = lambda a, b: host(10, 12, 170, 60, "Excel", XL) + host(192, 12, 170, 60, "AutoCAD", CAD) + a + b
first = mbi(12, 46, 168, 150, "RebarX", [("Bridge piles", False), ("P1  1000 mm", False), ("P2  1200 mm", False)])
Q2 = [
    ("أ", "التاني يفتحه للقراءة بس", "موصى به", [
        (scene("Q2A", both(first, mbi(194, 46, 168, 150, "RebarX", [("Bridge piles", False), ("P1  1000 mm", True), ("P2  1200 mm", True)], "View only · in Excel")), 208), "التاني يشوف المشروع كامل، ومكتوب فوقه إنه مفتوح في Excel. أول ما تقفله في Excel تقدر تعدّل هنا."),
    ]),
    ("ب", "الاتنين يعدّلوا، والدمج عند الحفظ", "الموجود النهارده", [
        (scene("Q2B", both(first, mbi(194, 46, 168, 150, "RebarX", [("Bridge piles", False), ("P1  1000 mm", False), ("P2  1500 mm", False)], "Joined · 1 to check", "#b3261e", "#fbe4e1")), 208), "كل واحد بيعدّل من غير ما يعرف بالتاني. عند الحفظ التعديلات بتتجمع، ولو الاتنين غيّروا نفس الخانة: اللي اتحفظ الأول هو اللي يفضل، ومعاه زرار يرجّع قيمتك."),
    ]),
    ("ج", "التاني ما يفتحوش", "", [
        (scene("Q2C", both(first, mbi(194, 46, 168, 150, "RebarX", [("Bridge piles is open", False), ("in Excel.", False)], None, button="Go to Excel")), 208), "رسالة إنه مفتوح في Excel، وزرار يوديك هناك. ما تقدرش حتى تبص عليه من هنا."),
    ]),
]


def page(name, title, note, heads, options):
    n = len(options[0][3])
    out = f'<h1>{title}</h1><p class="note">{note}</p>'
    if n == 1:
        out += '<div class="grid three">' + "".join(
            f'<section><h2><b>{k}</b> {o}{f"<i>{tag}</i>" if tag else ""}</h2>{sc[0][0]}<p>{sc[0][1]}</p></section>' for k, o, tag, sc in options) + "</div>"
    else:
        for k, o, tag, sc in options:
            out += f'<section><h2><b>{k}</b> {o}{f"<i>{tag}</i>" if tag else ""}</h2><div class="grid three">' + "".join(
                f"<div><h3>{h}</h3>{s}<p>{c}</p></div>" for h, (s, c) in zip(heads, sc)) + "</div></section>"
    css = """body{margin:0;padding:26px;background:#faf9f5;color:#29261f;font:17px/1.55 'Segoe UI',Tahoma,sans-serif;width:1200px;box-sizing:border-box}
h1{font-size:27px;margin:0 0 4px}.note{margin:0 0 16px;color:#5c574a}h2{font-size:20px;margin:0 0 10px}h2 b{display:inline-block;background:#c15f3c;color:#fff;border-radius:6px;padding:0 10px;margin-inline-end:4px}
h2 i{font:600 14px 'Segoe UI';background:#dcebdc;color:#1d5c2e;border-radius:20px;padding:3px 11px;margin-inline-start:8px;white-space:nowrap}h3{font-size:15.5px;margin:0 0 6px;color:#5c574a}
section{background:#fff;border:1px solid #e3ded0;border-radius:10px;padding:14px;margin-bottom:14px}.grid{display:grid;gap:14px}.three{grid-template-columns:repeat(3,1fr)}.three>section{margin:0}
p{margin:6px 0 0}svg{display:block;width:100%;direction:ltr}svg text{font-family:'Segoe UI',sans-serif}svg text.overlap{fill:red}#layout-check{color:red;direction:ltr}"""
    js = (HERE / "overlap.js").read_text(encoding="utf8")
    (HERE / f"{name}.html").write_text(f'<!doctype html><html lang="ar" dir="rtl"><meta charset="utf-8"><title>{title}</title><style>{css}</style><body>{out}<pre id="layout-check" hidden></pre><script>{js}</script></body></html>', encoding="utf8", newline="\n")


page("q1", "١ · نافذة mbi لما الأدوات تكون في أكتر من برنامج", "اللون البرتقاني هو نافذة mbi. كل صف طريقة، وكل عمود موقف.", C1, Q1)
page("q2", "٢ · نفس المشروع مفتوح في برنامجين على جهازك", "مثال: المشروع Bridge piles مفتوح في Excel، وبعدين فتحته من AutoCAD.", None, Q2)
