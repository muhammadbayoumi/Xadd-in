"""Sheet 2's text sizes: three options drawn on the title-block column the tool exported.

    python build.py sheet.pdf index.html

The model is the tool's own output: sheet 2 as RebarXSheet2.Of composes it and SheetPdf.Write writes it, from main
6d89f8ea (2026-12-22), sample pile type P1 (1200 mm, 18 m cage, 24 piles). Every text, cell and circle on the page is
read from that PDF; every width is measured with Segoe UI's own metrics (the font the tool draws with). Only the
options' sizes are typed, and each is an ISO 3098 nominal size, or the sheet's current size (option B).

A text's size here is its capital height (ISO 3098-0:1997 5.1; the owner, #1200). The em drawn is
cap / CAP_PER_EM, Segoe UI's OS/2 sCapHeight over its units per em (#1261).
"""
import html, os, sys, pathlib, re
import pymupdf

HERE = pathlib.Path(__file__).resolve().parent
FONT_FILE = os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", "segoeui.ttf")
FONT = pymupdf.Font(fontfile=FONT_FILE)
CAP_PER_EM = 1434 / 2048     # Segoe UI sCapHeight / unitsPerEm, as #1261 and SheetCad use
DESC_PER_EM = 0.21           # room under the baseline for a text with lower case or brackets
ISO = (1.8, 2.5, 3.5, 5.0, 7.0, 10.0, 14.0, 20.0)   # ISO 3098-0:1997 5.3
COL = (681.0, 831.0)

ROLES = [  # key, the owner's name for it
    ("label", "أسماء الخانات (CONTRACTOR، NOTES، DRAWN…)"),
    ("header", "رؤوس الجداول (REV، DATE، TYPE…)"),
    ("row", "صفوف المراجعات والمراجع والملاحظات"),
    ("second", "السطور الثانوية (العنوان، وصف اللوحة، تعليق الـ key plan)"),
    ("value", "القيم (أسماء الأطراف، التوقيعات، AS SHOWN، 2 OF 3)"),
    ("title", "عنوان اللوحة"),
    ("number", "رقم اللوحة"),
    ("project", "اسم المشروع"),
    ("pile", "أسماء الخوازيق في الـ key plan"),
    ("mark", "أرقام الأسياخ في الدوائر"),
]

# Each option's capital height per role, mm. None = keep the size the tool prints today (option B).
OPTIONS = [
    ("A", "مقاسات ISO حسب الدور", True,
     dict(label=1.8, header=1.8, row=2.5, second=1.8, value=2.5, title=3.5, number=3.5, project=5.0, pile=1.8, mark=2.5)),
    ("B", "شكل Rev 7 مع رفع الأصغر لـ 1.8", False,
     dict(label=1.8, header=1.8, row=1.8, second=1.8, value=None, title=None, number=None, project=None, pile=1.8, mark=1.8)),
    ("C", "درجة أكبر في كل دور", False,
     dict(label=2.5, header=2.5, row=3.5, second=2.5, value=3.5, title=5.0, number=5.0, project=7.0, pile=2.5, mark=3.5)),
]


def width(text, cap):
    return FONT.text_length(text, fontsize=cap / CAP_PER_EM)


def model(pdf):
    page = pymupdf.open(pdf)[0]
    mm = 841 / page.rect.width
    spans, rects, hs, vs, dots, circles = [], [], [], [], [], []
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            for s in l["spans"]:
                t = s["text"].strip()
                if not t:
                    continue
                x0, y0, x1, y1 = [v * mm for v in s["bbox"]]
                spans.append(dict(text=t, em=round(s["size"] * mm, 3), x0=x0, x1=x1, base=s["origin"][1] * mm,
                                  cx=(x0 + x1) / 2))
    for d in page.get_drawings():
        r = d["rect"]
        R = [r.x0 * mm, r.y0 * mm, r.x1 * mm, r.y1 * mm]
        if d.get("fill") is not None and COL[0] < R[0] and R[3] < 259 and R[2] - R[0] < 5 and abs((R[2] - R[0]) - (R[3] - R[1])) < 0.2:
            dots.append(((R[0] + R[2]) / 2, (R[1] + R[3]) / 2, (R[2] - R[0]) / 2))
        if R[0] < 80 and 170 < R[1] < 440 and abs((R[2] - R[0]) - (R[3] - R[1])) < 0.5 and R[2] - R[0] < 10:
            circles.append(((R[0] + R[2]) / 2, (R[1] + R[3]) / 2, (R[2] - R[0]) / 2))
        for it in d["items"]:
            if it[0] == "re":
                q = it[1]
                if q.x0 * mm > COL[0] - 1:
                    rects.append((q.x0 * mm, q.y0 * mm, q.x1 * mm, q.y1 * mm))
            elif it[0] == "l":
                a, c = it[1], it[2]
                if min(a.x, c.x) * mm < COL[0] - 1 or max(a.x, c.x) * mm > COL[1] + 1:
                    continue
                if abs(a.y - c.y) < 0.01:
                    hs.append((a.y * mm, min(a.x, c.x) * mm, max(a.x, c.x) * mm))
                elif abs(a.x - c.x) < 0.01:
                    vs.append((a.x * mm, min(a.y, c.y) * mm, max(a.y, c.y) * mm))
    col = [s for s in spans if COL[0] < s["x0"] < COL[1] and 240 < s["base"] < 585]
    piles = [s for s in spans if COL[0] < s["x0"] < COL[1] and s["base"] < 240 and re.fullmatch(r"P\d+", s["text"])]
    marks = [s for s in spans if s["x0"] < 80 and re.fullmatch(r"\d\d", s["text"])]
    return dict(col=col, piles=piles, marks=marks, rects=rects, hs=hs, vs=vs, dots=dots, circles=circles)


def cell_of(m, s):
    """The smallest box of the column's lines around a text's centre."""
    x, y = s["cx"], s["base"] - 0.5
    tops = [r[1] for r in m["rects"]] + [r[3] for r in m["rects"]] + [h[0] for h in m["hs"] if h[1] - 0.1 <= x <= h[2] + 0.1]
    lefts = [r[0] for r in m["rects"]] + [r[2] for r in m["rects"]] + [v[0] for v in m["vs"] if v[1] - 0.1 <= y <= v[2] + 0.1]
    y0 = max(t for t in tops if t < y - 0.3)
    y1 = min(t for t in tops if t > y + 0.3)
    x0 = max(l for l in lefts if l < x)
    x1 = min(l for l in lefts if l > x)
    return (round(x0, 2), round(y0, 2), round(x1, 2), round(y1, 2))


def role_of(s, cell):
    em, h = s["em"], cell[3] - cell[1]
    table = h <= 6.1
    if abs(em - 1.7) < 0.01:
        return "label"
    if abs(em - 1.9) < 0.01:
        return "header" if table else "second"
    if abs(em - 2.1) < 0.01 or abs(em - 2.2) < 0.01:
        if table or 261 < cell[1] < 262:   # a table row, or the notes block
            return "row"
        return "second"
    if em in (2.6, 2.8, 3.0):
        return "value"
    if abs(em - 3.6) < 0.01:
        return "title"
    if abs(em - 4.2) < 0.01:
        return "number" if cell[1] > 560 else "project"
    raise AssertionError(f"no role for {s['text']!r} at em {em}")


def has_desc(t):
    return bool(re.search(r"[a-z\[\]\(\),;gjpqy\u0600-\u06ff]", t))


def layout(m, sizes):
    """Each text of the column at the option's size, placed as the tool places it: a label top-left; a table cell's
    text centred in its row; a block's other texts stacked, centred, under its label."""
    placed, problems = [], []
    texts = []
    for s in m["col"]:
        cell = cell_of(m, s)
        role = role_of(s, cell)
        cap = sizes[role] if sizes[role] is not None else round(s["em"] * CAP_PER_EM, 2)
        texts.append(dict(s, cell=cell, role=role, cap=cap, w=width(s["text"], cap)))
    by_cell = {}
    for t in texts:
        by_cell.setdefault(t["cell"], []).append(t)
    for cell, ts in by_cell.items():
        x0, y0, x1, y1 = cell
        labels = [t for t in ts if t["role"] == "label"]
        rest = sorted([t for t in ts if t["role"] != "label"], key=lambda t: t["base"])
        top = y0
        for t in labels:
            t["x"], t["anchor"], t["y"] = x0 + 1.5, "start", y0 + 1.6 + t["cap"]
            top = max(top, t["y"])
        if not rest:
            continue
        if (y1 - y0) <= 6.1:      # a table row: centred in the row, at the tool's x
            for t in rest:
                left = t["x0"] - x0 < 4 and t["cx"] - x0 < (x1 - x0) / 2 - 0.5 and (x1 - x0) > 40
                t["x"], t["anchor"] = (t["x0"], "start") if left else (t["cx"], "middle")
                t["y"] = (y0 + y1) / 2 + t["cap"] / 2
            continue
        lines = []
        for t in rest:   # texts on one baseline (the note number and its text) form a line
            if lines and abs(lines[-1][0]["base"] - t["base"]) < 0.3:
                lines[-1].append(t)
            else:
                lines.append([t])
        area0 = top + (1.0 if labels else 0.0)
        area1 = y1 - 1.0
        heights = [max(t["cap"] for t in ln) for ln in lines]
        descs = [max((t["cap"] / CAP_PER_EM * DESC_PER_EM) if has_desc(t["text"]) else 0 for t in ln) for ln in lines]
        gaps = [0.5 * max(heights[i], heights[i + 1]) for i in range(len(lines) - 1)]
        total = sum(heights) + sum(gaps) + descs[-1]
        y = area0 + max(0.0, (area1 - area0 - total) / 2)
        if len(lines) == 1 and labels and (y1 - y0) < 13:      # the notes block: the line sits under its label
            y = area0 + 0.6
        for i, ln in enumerate(lines):
            y += heights[i]
            for t in ln:
                if len(ln) > 1 or (t["x0"] - x0 < 12 and t["role"] == "row"):
                    t["x"], t["anchor"] = t["x0"], "start"
                else:
                    t["x"], t["anchor"] = (x0 + x1) / 2 if t["role"] != "second" or True else t["cx"], "middle"
                t["y"] = y
            y += descs[i] + (gaps[i] if i < len(gaps) else 0)
    for t in texts:
        x = t["x"] - (t["w"] / 2 if t["anchor"] == "middle" else 0)
        d = (t["cap"] / CAP_PER_EM * DESC_PER_EM) if has_desc(t["text"]) else 0
        t["box"] = (x, t["y"] - t["cap"], x + t["w"], t["y"] + d)
        x0, y0, x1, y1 = t["cell"]
        b = t["box"]
        if b[0] < x0 + 0.4 or b[2] > x1 - 0.4:
            problems.append(f"«{t['text']}» أعرض من خانتها: {t['w']:.1f} مم في {x1 - x0 - 0.8:.1f} مم")
            t["misfit"] = True
        elif b[1] < y0 + 0.3 or b[3] > y1 - 0.3:
            problems.append(f"«{t['text']}» أطول من خانتها ({y1 - y0:.1f} مم)")
            t["misfit"] = True
        placed.append(t)
    for i, a in enumerate(placed):
        for b in placed[i + 1:]:
            A, B = a["box"], b["box"]
            if min(A[2], B[2]) - max(A[0], B[0]) > 0.1 and min(A[3], B[3]) - max(A[1], B[1]) > 0.1:
                problems.append(f"«{a['text']}» فوق «{b['text']}»")
                a["misfit"] = b["misfit"] = True
    # key plan: the pile labels keep their baseline and centre; two neighbours must not touch
    piles = []
    for s in m["piles"]:
        cap = sizes["pile"]
        w = width(s["text"], cap)
        piles.append(dict(s, cap=cap, w=w, box=(s["cx"] - w / 2, s["base"] - cap, s["cx"] + w / 2, s["base"])))
    for i, a in enumerate(piles):
        for b in piles[i + 1:]:
            A, B = a["box"], b["box"]
            if min(A[2], B[2]) - max(A[0], B[0]) > 0 and min(A[3], B[3]) - max(A[1], B[1]) > 0:
                problems.append(f"«{a['text']}» فوق «{b['text']}» في الـ key plan")
    # bar marks: the number inside its 7.2 mm circle, with 0.6 mm of room
    marks = []
    for s in m["marks"]:
        c = min(m["circles"], key=lambda c: abs(c[0] - s["cx"]) + abs(c[1] - (s["base"])))
        cap = sizes["mark"]
        w = width(s["text"], cap)
        inner = 2 * c[2] - 1.2
        if (w * w + cap * cap) ** 0.5 > inner:
            problems.append(f"رقم السيخ «{s['text']}» أكبر من دائرته ({2 * c[2]:.1f} مم)")
        marks.append(dict(text=s["text"], cap=cap, w=w, r=c[2]))
    return placed, piles, marks, problems


def f(v, n=2):
    return f"{v:.{n}f}".rstrip("0").rstrip(".") if n else f"{v:.0f}"


def svg_column(placed, m, y_from=244.0, y_to=585.0, cls=""):
    x0, x1 = COL[0] - 1, COL[1] + 1
    out = [f'<svg class="sheet" viewBox="{x0} {y_from} {x1 - x0} {y_to - y_from}" aria-label="title block {cls}" role="img">',
           f'<rect x="{x0}" y="{y_from}" width="{x1 - x0}" height="{y_to - y_from}" class="paper"/>']
    for r in m["rects"]:
        if r[3] > y_from and r[1] < y_to:
            out.append(f'<rect x="{r[0]:.2f}" y="{max(r[1], y_from):.2f}" width="{r[2] - r[0]:.2f}" height="{min(r[3], y_to) - max(r[1], y_from):.2f}" class="cellline"/>')
    for h in m["hs"]:
        if y_from < h[0] < y_to:
            out.append(f'<line x1="{h[1]:.2f}" y1="{h[0]:.2f}" x2="{h[2]:.2f}" y2="{h[0]:.2f}" class="cellline"/>')
    for v in m["vs"]:
        if v[2] > y_from and v[1] < y_to:
            out.append(f'<line x1="{v[0]:.2f}" y1="{max(v[1], y_from):.2f}" x2="{v[0]:.2f}" y2="{min(v[2], y_to):.2f}" class="cellline"/>')
    for t in placed:
        if not (y_from <= t["box"][1] and t["box"][3] <= y_to):
            continue
        em = t["cap"] / CAP_PER_EM
        c = ' class="misfit"' if t.get("misfit") else ""
        out.append(f'<text x="{t["x"]:.2f}" y="{t["y"]:.2f}" text-anchor="{t["anchor"]}" style="font-size:{em:.3f}px"{c}>{html.escape(t["text"])}</text>')
    out.append("</svg>")
    return "".join(out)


def svg_keyplan(piles, m):
    ys = [p["base"] for p in piles]
    y_from, y_to = min(ys) - 6.0, max(ys) + 4.0
    x0, x1 = min(p["box"][0] for p in piles) - 4, max(p["box"][2] for p in piles) + 4
    out = [f'<svg class="sheet" viewBox="{x0} {y_from} {x1 - x0} {y_to - y_from}" aria-label="key plan" role="img">',
           f'<rect x="{x0}" y="{y_from}" width="{x1 - x0}" height="{y_to - y_from}" class="paper"/>']
    for (cx, cy, r) in m["dots"]:
        if y_from < cy < y_to:
            out.append(f'<circle cx="{cx:.2f}" cy="{cy:.2f}" r="{r:.2f}" class="dot"/>')
    for p in piles:
        if y_from < p["base"] < y_to:
            out.append(f'<text x="{p["cx"]:.2f}" y="{p["base"]:.2f}" text-anchor="middle" style="font-size:{p["cap"] / CAP_PER_EM:.3f}px">{p["text"]}</text>')
    out.append("</svg>")
    return "".join(out)


def svg_mark(marks):
    a = marks[0]
    r = a["r"]
    s = 2 * r + 2
    return (f'<svg class="sheet" viewBox="0 0 {s:.2f} {s:.2f}" aria-label="bar mark" role="img" style="width:72px">'
            f'<rect width="{s:.2f}" height="{s:.2f}" class="paper"/><circle cx="{s / 2:.2f}" cy="{s / 2:.2f}" r="{r:.2f}" class="ring"/>'
            f'<text x="{s / 2:.2f}" y="{s / 2 + a["cap"] / 2:.2f}" text-anchor="middle" style="font-size:{a["cap"] / CAP_PER_EM:.3f}px">{a["text"]}</text></svg>')


def main(pdf, out):
    m = model(pdf)
    assert len(m["piles"]) == 24 and len(m["marks"]) == 4 and len(m["circles"]) == 4, (len(m["piles"]), len(m["marks"]), len(m["circles"]))
    now = {}
    for s in m["col"]:
        r = role_of(s, cell_of(m, s))
        now.setdefault(r, set()).add(round(s["em"] * CAP_PER_EM, 2))
    now["pile"] = {round(m["piles"][0]["em"] * CAP_PER_EM, 2)}
    now["mark"] = {round(m["marks"][0]["em"] * CAP_PER_EM, 2)}
    below_now = sorted(k for k, v in now.items() if min(v) < ISO[0])
    results = []
    for key, name, rec, sizes in OPTIONS:
        for r, v in sizes.items():
            assert v is None or v in ISO or v >= ISO[0], (key, r, v)
        placed, piles, marks, problems = layout(m, sizes)
        smallest = min([t["cap"] for t in placed] + [p["cap"] for p in piles] + [k["cap"] for k in marks])
        results.append(dict(key=key, name=name, rec=rec, sizes=sizes, placed=placed, piles=piles, marks=marks,
                            problems=problems, smallest=smallest))
    A, B, C = results
    assert not A["problems"], A["problems"]
    assert not B["problems"], B["problems"]
    assert C["problems"], "option C was expected to overflow some cells"
    assert all(r["smallest"] >= ISO[0] for r in results)

    def cell(r, role):
        v = r["sizes"][role]
        return f(v) if v is not None else " / ".join(f(x) for x in sorted(now[role])) + " (كما هي)"

    rows = "".join(
        f'<tr><td>{html.escape(n)}</td><td class="num">{" / ".join(f(x) for x in sorted(now[k]))}</td>'
        + "".join(f'<td class="num">{cell(r, k)}</td>' for r in results) + "</tr>"
        for k, n in ROLES)
    table = ('<table class="sizes"><thead><tr><th>النص</th><th>اليوم</th>'
             + "".join(f'<th>{r["key"]}</th>' for r in results) + "</tr></thead><tbody>" + rows
             + '<tr><td>نص الرسم نفسه (المناسيب، الأبعاد، الأسياخ)</td><td class="num">2.04 / 2.45</td>'
             + "".join('<td class="num">3.5</td>' for _ in results) + "</tr></tbody></table>")

    reason = {
        "A": ("كل مقاس من سلسلة ISO 3098، وأصغر نص 1.8 مم، والنصوص كلها بتدخل في خانات اللوحة زي ما هي. "
              "اسم المشروع 5 مم، ورقم اللوحة والعنوان 3.5 مم زي نص الرسم، والقيم والصفوف 2.5 مم، فتتقري لما تتصوّر أو تتصغّر."),
        "B": ("أقل تغيير: نفس شكل Rev 7 اللي وافقت عليه، والنصوص اللي تحت 1.8 مم بس هي اللي بتكبر لحد 1.8. "
              "لكن العنوان (2.52) ورقم اللوحة واسم المشروع (2.94) والقيم بتفضل بمقاسات مش من سلسلة ISO."),
        "C": ("كل دور درجة أكبر في السلسلة. أوضح في القراءة، لكن الخانات بمقاساتها الحالية مش بتكفي، "
              "فلازم يتعاد تصميم عمود الخانات وارتفاعاتها."),
    }
    opts = []
    for r in results:
        probs = r["problems"]
        plist = ("<ul class=\"probs\">" + "".join(f"<li>{html.escape(p)}</li>" for p in probs[:8])
                 + (f"<li>و{len(probs) - 8} غيرهم</li>" if len(probs) > 8 else "") + "</ul>") if probs else ""
        outcome = (f'<p class="outcome">أصغر نص: <b>{f(r["smallest"])} مم</b> · نصوص مش داخلة في خانتها: '
                   f'<b>{len(probs)}</b></p>')
        opts.append(
            f'<section class="option{" recommended" if r["rec"] else ""}" id="option-{r["key"]}">'
            + ('<span class="badge">الموصى به</span>' if r["rec"] else "")
            + f'<h2>{r["key"]} · {html.escape(r["name"])}</h2>{outcome}<p class="why">{reason[r["key"]]}</p>{plist}'
            + f'<figure>{svg_column(r["placed"], m, cls=r["key"])}<figcaption>عمود الخانات بالمقاس الحقيقي على A1 (من 244 لـ 585 مم)</figcaption></figure>'
            + f'<figure>{svg_keyplan(r["piles"], m)}<figcaption>جزء من الـ key plan</figcaption></figure>'
            + f'<figure class="markfig">{svg_mark(r["marks"])}<figcaption>رقم السيخ في دائرته ({f(2 * r["marks"][0]["r"], 1)} مم)</figcaption></figure>'
            + "</section>")

    template = (HERE / "page.html").read_text(encoding="utf-8")
    # The sheet's texts are measured by their ink band, capitals to descenders (cap = 0.70 em, descender 0.21 em),
    # not by the font's whole em box, which reaches 0.33 em past it and reads two stacked lines as touching.
    band = ("({ el, box: inkBand(el), text: el.textContent.trim() }))")
    check = (HERE / "overlap.js").read_text(encoding="utf-8").replace(
        'svg.querySelectorAll("text")]', 'svg.querySelectorAll("text:not(.misfit)")]').replace(
        "({ el, box: el.getBoundingClientRect(), text: el.textContent.trim() }))", band)
    check = ("function inkBand(el){const b=el.getBoundingClientRect();if(!el.closest('svg.sheet'))return b;"
             "const m=el.ownerSVGElement.getScreenCTM();const em=parseFloat(el.style.fontSize)*m.a;"
             "const y=el.getBBox?null:null;const base=m.f+parseFloat(el.getAttribute('y'))*m.d;"
             f"const desc=/[a-z\\[\\]\\(\\),;\\u0600-\\u06ff]/.test(el.textContent)?{DESC_PER_EM}*em:0;"
             f"return {{left:b.left,right:b.right,top:base-{CAP_PER_EM}*em,bottom:base+desc,width:b.width,height:{CAP_PER_EM}*em+desc}};}}\n") + check
    lead = (f"قست كل نص في اللوحة 2 اللي طلّعتها الأداة من main (6d89f8ea). حجم الخط هنا هو ارتفاع الحروف الكبيرة، "
            f"زي ما بيعرّفه ISO 3098-0 §5.1 وزي قرارك في #1200. أصغر مقاس في سلسلة ISO هو {f(ISO[0])} مم (§5.3). "
            f"النهارده {len(below_now)} أدوار تحت الحد ده. نص الرسم نفسه هيبقى 3.5 مم في كل الاختيارات، ده قرارك في #1200 وتنفيذه في #1261. "
            "السؤال هنا عن الـ title block والـ key plan وأرقام الأسياخ.")
    extra = ('<section class="ctx"><h2>المقاسات بالمليمتر (ارتفاع الحروف الكبيرة)</h2>' + table
             + '<p><cite>ISO 3098-0:1997 §5.1 و§5.3 · قرار المالك #1200 · القياس #1469</cite></p>'
             + '<p>لوحة A3 بترتيبها الخاص (اختيارك B في #1429) هتاخد نفس قاعدة الأدوار. الـ A1 لو اتصغّر لـ A3 مقاساته بتتقسم على 2، '
             + 'وعلشان كده A3 بيتصمم لوحده.</p></section>')
    css = ("svg.sheet{background:#fff;border-radius:4px}svg.sheet text{font:400 1px 'Segoe UI',sans-serif;fill:#111;direction:ltr}"
           "svg.sheet text.misfit{fill:#b42318}.paper{fill:#fff}.cellline{fill:none;stroke:#111;stroke-width:.25}"
           ".dot{fill:#111}.ring{fill:none;stroke:#111;stroke-width:.25}"
           "table.sizes{border-collapse:collapse;margin:8px 0 12px;font-size:14px}table.sizes td,table.sizes th{border:1px solid var(--line);padding:4px 8px}"
           ".num{font-variant-numeric:tabular-nums;text-align:center}.options{grid-template-columns:repeat(auto-fit,minmax(min(100%,340px),1fr))}"
           ".markfig{display:inline-block}.probs{color:var(--measure);font-size:14px}")
    page = (template.replace("{{LANG}}", "ar").replace("{{DIR}}", "rtl")
            .replace("{{PAGE_TITLE}}", "RebarX sheet 2: text sizes")
            .replace("{{TITLE}}", "مقاس الخط في اللوحة 2: ثلاث اختيارات")
            .replace("{{LEAD}}", html.escape(lead))
            .replace("{{WARNINGS}}", "")
            .replace("{{OPTIONS}}", "".join(opts))
            .replace("{{LAYOUT_CHECK}}", check)
            .replace("</style>", css + "</style>"))
    page = page.replace('<div class="options">', extra + '<div class="options">', 1)
    pathlib.Path(out).write_text(page, encoding="utf-8")
    for r in results:
        print(r["key"], "smallest", r["smallest"], "problems", len(r["problems"]))
        for p in r["problems"][:6]:
            print("   ", p)
    print("below ISO today:", below_now)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main(sys.argv[1], sys.argv[2])
