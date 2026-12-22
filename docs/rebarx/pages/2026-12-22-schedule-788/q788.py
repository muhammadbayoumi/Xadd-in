# ---- QUESTION: #788, where the bar schedule that conforms to BS 8666 lives --------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "36195a5f"                       # main as the harness built on it
RUN = "y2020"                           # on BS 8666:2020, the owner's default (#1555)
SHOW = ("cs09", "C")                    # the schedule drawn: CS-09's type C, cut to 25 mm, 9 bar marks
# BS 8666:2020 Figure 1, its column widths in mm, in its order; portrait A4 is 210 mm wide with 5 and 6 mm margins.
FIG1 = [("MEMBER", 25), ("BAR|MARK", 9), ("TYPE|AND|SIZE", 9), ("NO|OF|MBRS", 9), ("NO|IN|EACH", 9), ("TOTAL|NO", 9),
        ("LENGTH|mm", 13), ("SHAPE|CODE", 13), ("A", 12), ("B", 12), ("C", 12), ("D", 12), ("E", 12), ("F", 12),
        ("R", 12), ("WEIGHT|kg", 13), ("REV", 6)]
EXCEL = ["Member", "Bar mark", "Type and size", "No. of members", "No. in each", "Total no.", "Length", "Shape code",
         "A", "B", "C", "Mass"]         # BbsSchedule.cs's columns on main, in its order
A4_W, A4_H, MARGIN, HEADER, HEADING, ROW, FOOT = 210, 297, 5, 35, 15, 10, 22
CASE = {f"cs{n:02d}": f"CS-{n:02d}" for n in range(1, 17)}


def nm(text: str) -> str:
    """A name in running text (CS-09, BS 8666:2020, A4): not a number the page shows."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr">{text}</span>'


def _png(path: pathlib.Path) -> str:
    return "data:image/png;base64," + base64.b64encode(path.read_bytes()).decode("ascii")


def crop(src: str, caption: str, cls: str = "") -> str:
    return (f'<figure class="crop {cls}"><img src="{src}" alt="{html.escape(plain(caption))}">'
            f'<figcaption>{caption}</figcaption></figure>')


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h3>{nm(o.letter)} · {o.title}</h3><p class="brief">{o.brief}</p>{o.drawing}'
            f'<div class="outcome">{o.outcome}</div>{why}</article>')


def rows_on_a4() -> int:
    return (A4_H - 2 * MARGIN - HEADER - HEADING - FOOT) // ROW


def a4_svg(v: Values, rows: list, member: str, foot: list) -> str:
    """BS 8666:2020 Figure 1's form on a portrait A4 sheet, to scale (S px a mm), filled with the model's rows."""
    s = 3.2
    x0, y0 = MARGIN, MARGIN
    xs = [x0]
    for _, w in FIG1:
        xs.append(xs[-1] + w)
    right = xs[-1]
    n = rows_on_a4()
    top_rows = y0 + HEADER + HEADING
    bottom = top_rows + n * ROW
    P = lambda mm: f"{mm * s:.1f}"
    out = [f'<rect class="paper" x="0" y="0" width="{P(A4_W)}" height="{P(A4_H)}"/>',
           f'<rect class="outline" x="{P(x0)}" y="{P(y0)}" width="{P(right - x0)}" height="{P(bottom + FOOT - y0)}"/>',
           f'<line class="outline" x1="{P(x0)}" y1="{P(y0 + HEADER)}" x2="{P(right)}" y2="{P(y0 + HEADER)}"/>',
           f'<line class="outline" x1="{P(x0)}" y1="{P(top_rows)}" x2="{P(right)}" y2="{P(top_rows)}"/>',
           f'<line class="outline" x1="{P(x0)}" y1="{P(bottom)}" x2="{P(right)}" y2="{P(bottom)}"/>']
    for x in xs[1:-1]:
        out.append(f'<line class="grid" x1="{P(x)}" y1="{P(y0 + HEADER)}" x2="{P(x)}" y2="{P(bottom)}"/>')
    for i in range(1, n):
        y = top_rows + i * ROW
        out.append(f'<line class="grid" x1="{P(x0)}" y1="{P(y)}" x2="{P(right)}" y2="{P(y)}"/>')
    # The header: Figure 1's fields, left, middle and right, and the schedule reference at the top right corner.
    out.append(f'<text class="big" x="{P(x0 + 2)}" y="{P(y0 + 7)}">CONSULTANT / DETAILER NAME / LOGO</text>')
    for i, label in enumerate(["PROJECT:", f"MEMBER: {member}", "LEVEL:", "POUR NO:"]):
        out.append(f'<text x="{P(x0 + 2)}" y="{P(y0 + 15 + 5 * i)}">{html.escape(label)}</text>')
    for i, label in enumerate(["JOB NO:", "DATE PREPARED:", "DATE REVISED:", "PREPARED BY:"]):
        out.append(f'<text x="{P(x0 + 78)}" y="{P(y0 + 15 + 5 * i)}">{label}</text>')
    for i, label in enumerate(["DRAWING NO:", "SHEET NO:", "REVISION:", "CHECKED BY:", "STATUS:"]):
        out.append(f'<text x="{P(x0 + 140)}" y="{P(y0 + 10 + 5 * i)}">{label}</text>')
    out.append(f'<text x="{P(x0 + 163)}" y="{P(y0 + 15)}">{nm_svg("1 OF 1")}</text>')
    out.append(f'<rect class="measure-box" x="{P(right - 30)}" y="{P(y0 + 1.5)}" width="{P(28.5)}" height="{P(5)}"/>')
    out.append(f'<text class="measure" x="{P(right - 29)}" y="{P(y0 + 5.2)}">SCHEDULE REF</text>')
    # The column headings, one word a line.
    for (label, _), xa, xb in zip(FIG1, xs, xs[1:]):
        words = label.split("|")
        for j, word in enumerate(words):
            y = y0 + HEADER + 4 + j * 3.6 + (3 - len(words)) * 1.8
            out.append(f'<text class="head" x="{P((xa + xb) / 2)}" y="{P(y)}" text-anchor="middle">{nm_svg(word)}</text>')
    # The rows, each number through `show`.
    for i, row in enumerate(rows):
        y = top_rows + i * ROW + 6.3
        if i == 0:
            out.append(f'<text class="cell" x="{P(x0 + 1.5)}" y="{P(y)}">{html.escape(member)}</text>')
        for col, cell in row.items():
            xa, xb = xs[col], xs[col + 1]
            out.append(f'<text class="cell" x="{P((xa + xb) / 2)}" y="{P(y)}" text-anchor="middle">{cell}</text>')
    # The foot: the sheet's own notes on the standard and the rounding, and the page's total weight.
    for i, line in enumerate(foot):
        out.append(f'<text class="measure" x="{P(x0 + 2)}" y="{P(bottom + 6 + 6 * i)}">{line}</text>')
    return (f'<svg class="a4" viewBox="0 0 {P(A4_W)} {P(A4_H)}" role="img" aria-label="a4-schedule">'
            f'{"".join(out)}</svg>')


def sizes_svg() -> str:
    """A1 and A4 side by side, to scale: what 5.3's limit means for the planned sheet."""
    s = 0.42
    out = ['<rect class="paper" x="0" y="0" width="560" height="290"/>',
           f'<rect class="block" x="20" y="20" width="{841 * s:.1f}" height="{594 * s:.1f}"/>',
           f'<rect class="block" x="{20 + 841 * s + 30:.1f}" y="20" width="{210 * s:.1f}" height="{297 * s:.1f}"/>',
           f'<text x="30" y="40">{nm_svg("A1")} {nm_svg("841 × 594")}</text>',
           f'<text x="{20 + 841 * s + 30:.1f}" y="{20 + 297 * s + 18:.1f}">{nm_svg("A4")}</text>',
           f'<text x="{20 + 841 * s + 30:.1f}" y="{20 + 297 * s + 34:.1f}">{nm_svg("210 × 297")}</text>']
    return f'<svg class="sizes" viewBox="0 0 560 290" role="img" aria-label="sizes">{"".join(out)}</svg>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = load(model_path)
    f = m.facts(work, RUN)
    cid, mark = SHOW
    case = next(c for c in f["cases"] if c["id"] == cid)
    t = next(t for t in case["types"] if t["mark"] == mark)
    if case["preferences"]["rounding"] != "TwentyFiveMm":
        raise BuildError(f"{cid} {mark} is not cut to 25 mm: its schedule could not state conformity (#1556)")
    sheets = [(c["id"], ty) for c in f["cases"] for ty in c["types"] if (ty.get("export") or {}).get("file")]
    most = max(len(ty["bars"]) for _, ty in sheets)
    n = rows_on_a4()
    if most > n:
        raise BuildError(f"a type has {most} bar marks, more than one A4 sheet's {n} rows")
    if sum(w for _, w in FIG1) + MARGIN + 6 != A4_W:
        raise BuildError("Figure 1's columns do not add up to A4's width")
    v.put("k.rows", n); v.put("k.most", most); v.put("k.sheets", len(sheets))
    v.put("k.fig1", len(FIG1)); v.put("k.excel", len(EXCEL)); v.put("A.sheets", len(sheets)); v.put("A.rows", n)
    v.put("B.sheets", len(sheets)); v.put("C.sheets", len(sheets))
    missing = [c for c, _ in FIG1 if c.split("|")[0].title() not in {e.split()[0].title() for e in EXCEL}]
    v.put("k.missing", len(missing) - 1)        # WEIGHT is BbsSchedule's Mass under another name

    letter = "H"
    rows = []
    for i, b in enumerate(t["bars"]):
        key = f"A.r{i}"
        v.put(f"{key}.mbrs", b["piles"]); v.put(f"{key}.each", b["per_pile"]); v.put(f"{key}.total", b["total"])
        v.put(f"{key}.len", b["length"]); v.put(f"{key}.kg", b["kg_total"])
        row = {1: nm_svg(b["mark"].split("-")[-1]), 2: nm_svg(f"{letter}{b['bar']}"),
               3: v.show(f"{key}.mbrs", tag="tspan"), 4: v.show(f"{key}.each", tag="tspan"),
               5: v.show(f"{key}.total", tag="tspan"), 6: v.show(f"{key}.len", tag="tspan"),
               7: nm_svg(b["shape"]), 15: v.show(f"{key}.kg", tag="tspan")}
        for col, dim, digits in ((8, "a", 0), (9, "b", 0), (10, "c", 2)):
            if b.get(dim) is not None:
                v.put(f"{key}.{dim}", b[dim])
                row[col] = v.show(f"{key}.{dim}", digits, tag="tspan")
        rows.append(row)
    v.put("A.kg", sum(b["kg_total"] for b in t["bars"])); v.put("A.marks", len(t["bars"]))
    v.put("k.marks", len(t["bars"]))
    notes = m.notes(work, RUN, cid, mark)
    conform = notes[1]
    rounding = notes[-1]
    if not conform.startswith("THIS SCHEDULE COMPLIES WITH BS 8666:2020") or "25 mm" not in rounding:
        raise BuildError(f"{cid} {mark}'s notes are not the conformity and 25 mm notes: {conform!r} {rounding!r}")
    foot = [nm_svg(conform), nm_svg(rounding),
            f'TOTAL WEIGHT: {v.show("A.kg", 1, tag="tspan")} kg']
    member = f"PILE TYPE {mark}"

    img = work / "img"
    img.mkdir(exist_ok=True)
    pdf = work / f"out-{RUN}" / cid / f"{cid}-{mark}.pdf"
    m.picture(pdf, img / f"sheet-{cid}-{mark}.png", 40)
    sheet = _png(img / f"sheet-{cid}-{mark}.png")

    title = f"المشكلة {nm('4')} · {nm('#788')}: أين يكون جدول تفريد الحديد (BBS) المطابق للمعيار؟"
    lead = (f"المعيار {nm('BS 8666:2020')} يضع للجدول الورقي حدًّا في الحجم: ورقة واحدة أو أكثر، كل ورقة ليست أكبر كثيرًا "
            f"من {nm('A4')} (البند {nm('5.3')})، بأعمدة الشكل {nm('1')} وترتيبها، ومرجع للجدول في ركنه الأعلى الأيمن، "
            f"وعبارة المطابقة عليه (البند {nm('5.1')}). وخطة {nm('#788')}، من إجاباتك يوم {nm('2026-12-18')}، تضع "
            f"الجدول على لوحة {nm('A1')} (اللوحة {nm('2')}، أو {nm('3')} إن لم يتسع)، ومعه أشكال الأسياخ.")
    context = (
        f'<h2>أين المشكلة</h2>'
        f'<p>لوحة {nm("A1")} أكبر من {nm("A4")} بثماني مرات في المساحة، فالجدول عليها لا يحقق البند {nm("5.3")} حتى '
        f'لو أخذ أعمدة الشكل {nm("1")}. واليوم: لوحات RebarX ({v.show("k.sheets")} لوحة في الحالات) ليس عليها جدول '
        f'بعد، لكن الملاحظة {nm("2")} تقول إنها تطابق المعيار. وجدول RebarX في Excel فيه {v.show("k.excel")} عمودًا من '
        f'أعمدة الشكل {nm("1")} الـ{v.show("k.fig1")}، ينقصه {v.show("k.missing")}: {nm("D")} و{nm("E")} و{nm("F")} '
        f'و{nm("R")} وعمود المراجعة {nm("REV")}، وليس فيه رأس الشكل ولا ذيله ولا مرجع الجدول.</p>'
        f'{sizes_svg()}'
        f'<p>وأكبر نوع في الحالات فيه {v.show("k.most")} أسياخ مرقّمة، وورقة {nm("A4")} بالشكل {nm("1")} تتسع لـ'
        f'{v.show("k.rows")} سطرًا، فجدول كل نوع ورقة {nm("A4")} واحدة.</p>')

    options = [
        Option("A", "الجدول المطابق على ورق A4 بالشكل 1، ولوحة A1 تحيل إليه",
               outcome=(f'<p>جدول RebarX (ملف Excel) يأخذ الشكل {nm("1")} كاملًا: أعمدته الـ{v.show("k.fig1")} '
                        f'بترتيبها، ورأسه، ومرجع الجدول في الركن الأعلى الأيمن، وذيله بعبارة المطابقة (حسب خانة '
                        f'{nm("#1556")}) ومجموع الوزن، ويُطبع على ورق {nm("A4")}: ورقة واحدة لكل نوع، لأن أكبر نوع '
                        f'يتسع في {v.show("A.rows")} سطرًا. فهو الجدول الإلكتروني (البند {nm("5.4")}) والورقي (البند '
                        f'{nm("5.3")}) معًا. ولوحة {nm("A1")} تحتفظ بجدولك مع أشكال الأسياخ للقراءة في الموقع، '
                        f'وتذكر مرجع جدول {nm("A4")}، ولا تدّعي هي المطابقة. في الرسم: جدول {nm("CS-09")} النوع '
                        f'{nm("C")}، {v.show("A.marks")} أسياخ، وزنها {v.show("A.kg", 1)} كجم.</p>'),
               drawing=a4_svg(v, rows, member, foot),
               recommended=True,
               reason=(f'البند {nm("5.3")} يحدد الورقة بما لا يزيد كثيرًا عن {nm("A4")}، ويُلزم بترتيب أعمدة الشكل '
                       f'{nm("1")}، والبند {nm("5.1")} يضع عبارة المطابقة على الجدول. وجدول Excel موجود اليوم، '
                       f'فيكفي أن يأخذ الشكل {nm("1")} ويُطبع على {nm("A4")}، دون مستند جديد. وأشكال الأسياخ التي '
                       f'اخترتها تبقى على لوحة {nm("A1")}، فلا يتغير ترتيب الشكل {nm("1")} في الجدول المطابق. أما أن '
                       f'يكون Excel هو الجدول المطابق، وأن تبقى نسخة {nm("A1")} للقراءة، فرأي الجلسة.'),
               source=(f'{nm("BS 8666:2020")}: البند {nm("5.1")}، والبند {nm("5.3")}، والبند {nm("5.4")}، والشكل '
                       f'{nm("1")}. وخطتك على {nm("#788")} ({nm("2026-12-18")}).'),
               brief=(f'جدول Excel يأخذ الشكل {nm("1")} كاملًا ({v.show("A.sheets")} نوعًا، ورقة {nm("A4")} واحدة '
                      f'لكل نوع، حتى {v.show("A.rows")} سطرًا) بمرجعه وعبارة المطابقة، ولوحة {nm("A1")} تحتفظ بجدولك '
                      f'مع أشكال الأسياخ للقراءة وتحيل إليه دون أن تدّعي المطابقة.')),
        Option("B", "الجدول على لوحة A1 وحدها، وتقول إنها تطابق",
               outcome=(f'<p>كما في خطة {nm("#788")}: الجدول على لوحة {nm("A1")} مع أشكال الأسياخ، والملاحظة '
                        f'{nm("2")} تقول إن الجدول يطابق المعيار، على {v.show("B.sheets")} لوحة. لكن اللوحة أكبر '
                        f'كثيرًا من {nm("A4")}، فهذا خروج على البند {nm("5.3")} مع ادعاء المطابقة.</p>'),
               drawing=crop(sheet, f'لوحة {nm("CS-09")} النوع {nm("C")} اليوم ({nm("A1")})، والجدول يُضاف إليها', "mid"),
               brief=(f'الجدول على لوحة {nm("A1")} فقط وتقول إنه يطابق ({v.show("B.sheets")} لوحة)، مع أن البند '
                      f'{nm("5.3")} يحدد الورقة بحجم {nm("A4")} تقريبًا.')),
        Option("C", "الجدول على لوحة A1 وحدها، ولا تدّعي المطابقة",
               outcome=(f'<p>الجدول على لوحة {nm("A1")} مع أشكال الأسياخ، والملاحظة {nm("2")} تقول فقط إن رموز '
                        f'الأشكال وحرف الحديد من المعيار (مثل خيار {nm("A")} في {nm("#1556")})، على '
                        f'{v.show("C.sheets")} لوحة. صادقة، لكن لا جدول مطابقًا للمعيار في أي مكان.</p>'),
               drawing=crop(sheet, f'لوحة {nm("CS-09")} النوع {nm("C")} اليوم ({nm("A1")})، والجدول يُضاف إليها', "mid"),
               brief=(f'الجدول على لوحة {nm("A1")} فقط، والملاحظة {nm("2")} لا تدّعي المطابقة ({v.show("C.sheets")} '
                      f'لوحة)، فلا يوجد جدول مطابق في أي مكان.')),
    ]
    tail = (f'<h2>المصادر</h2><ul>'
            f'<li>{nm("BS 8666:2020")}، نسخة المالك (قُرئت بالتعرّف الضوئي، والشكل {nm("1")} من صورة صفحته): البند '
            f'{nm("5.1")} (عبارة المطابقة)، والبند {nm("5.3")} (الجدول الورقي: ورقة ليست أكبر كثيرًا من {nm("A4")}، '
            f'وترتيب الأعمدة، ومرجع الجدول)، والبند {nm("5.4")} (الجدول الإلكتروني)، والشكل {nm("1")} (أعمدته '
            f'وعرضها ورأسه).</li>'
            f'<li>{nm("#788")}: خطتك يوم {nm("2026-12-18")}، اللوحة {nm("2")} ثم {nm("3")}، وأشكال الأسياخ ضمن '
            f'الجدول.</li>'
            f'<li>الكود: أعمدة {nm("BbsSchedule.cs")} على {nm("main " + MAIN)}، وملاحظات اللوحة من '
            f'{nm("SheetNotes")} مع {nm("patch2020.py")} (افتراض {nm("#1555")}).</li>'
            f'<li>السجل: تعليق مراجعة الأعراف على {nm("#788")}، ومراجعة الحالات {nm("#1513")}.</li></ul>')
    q = f"أين يكون جدول تفريد الحديد المطابق للمعيار؟"
    return title, lead, context, [("schedule", q, options)], tail


