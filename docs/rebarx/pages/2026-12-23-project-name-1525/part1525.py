# ---- QUESTION: #1525, a project name longer than its block --------------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "8139cd20"


def nm(text: str) -> str:
    """A name in running text, or a source's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))
    crops = pathlib.Path(model_path).parent / "crops"
    data = lambda o: base64.b64encode((crops / f"{o}.png").read_bytes()).decode("ascii")
    f, n, c = m["forms"], m["names"], m["chars"]

    def img(name: str, words: str) -> str:
        return (f'<figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{m["crops"][name][0] * 0.75:g}mm" '
                f'src="data:image/png;base64,{data(name)}"><figcaption>{words}</figcaption></figure>')

    def shots(*figures: str) -> str:
        return f'<div class="shots">{"".join(figures)}</div>'

    def beside() -> str:
        w, h = m["crops"]["T-case"]
        body = "".join(f'<text x="2" y="{i * (h + 12) + 8:g}" style="font-size:7px;font-weight:700">{nm_svg(name)}</text>'
                       f'<image x="0" y="{i * (h + 12) + 10:g}" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o + "-case")}"/>'
                       for i, (o, name) in enumerate((("T", "TODAY"), ("A", "A"), ("B", "B"))))
        height = 3 * (h + 12)
        return (f'<svg class="tb" style="max-width:150mm" viewBox="-2 -2 {w + 4:g} {height + 4:g}" role="img" aria-label="CS-09: TODAY, A, B">'
                f'<rect class="paper" x="-2" y="-2" width="{w + 4:g}" height="{height + 4:g}"/>{body}</svg>')

    if f["T-case"]["inside"] or not f["A-case"]["inside"] or not f["A-long"]["inside"] or not f["B-case"]["inside"] or f["B-long"]["inside"]:
        raise BuildError("the options no longer hold, or miss, the names the page says")
    if f["A-long"]["cap"] != f["T-case"]["cap"] or f["A-short"]["cap"] != f["T-short"]["cap"]:
        raise BuildError("A no longer keeps today's size")

    v.put("k.chars", n["case"])
    v.put("k.width", m["width"])
    v.put("k.block", m["block"])
    v.put("k.long", n["long"])
    v.put("k.cap", f["T-case"]["cap"])
    v.put("A.lines", f["A-case"]["lines"])
    v.put("A.most", f["A-long"]["lines"])
    v.put("A.full", c["three"])
    v.put("A.least", c["three_least"])
    v.put("A.floor", 1.8)
    v.put("B.cap", f["B-case"]["cap"])
    v.put("B.holds", c["one_least"])
    v.put("C.holds", c["one"])

    title = f"المشكلة {nm('#1525')}: اسم مشروع أطول من خانته"
    lead = (f'<p>اسم المشروع يُطبع في سطر واحد مهما طال. في الحالة {nm("CS-09")} الاسم {v.show("k.chars")} حرفًا، وعرضه {v.show("k.width")} مم في خانة '
            f'عرضها {v.show("k.block")} مم. فيخرج من الخانة من الجهتين ويُقطع عند حافة الورقة، دون أي تنبيه.</p>'
            f'<p>الصور من لوحة RebarX نفسها ({L("main " + nm(MAIN))})، وفي كل صورة خانة {L(nm("PROJECT"))} وحافة الورقة.</p>')
    context = f"<h2>الاسم نفسه: اليوم والخيارات</h2>" + beside()
    options = [
        Option("A", "يلتف على أسطر بالحجم نفسه",
               outcome=(f"<p>اسم {nm('CS-09')} ينقسم على {v.show('A.lines')} من الأسطر بحجم اليوم. الخانة تتسع لـ{v.show('A.most')} أسطر، أي نحو {v.show('A.full')} حرفًا. "
                        f"وما زاد على ذلك يصغر خطه حتى {v.show('A.floor', 1)} مم للحرف الكبير (نحو {v.show('A.least')} حرفًا)، وبعدها تنبيه في Settings.</p>"
                        "<p>الاسم القصير يبقى كما هو اليوم، والخانة لا تكبر.</p>"),
               drawing=shots(img("A-case", f"{nm('CS-09')}: {nm(str(n['case']))} حرفًا"), img("A-long", f"اسم من {nm(str(n['long']))} حرفًا")), recommended=True,
               reason="الاسم يبقى مقروءًا بالحجم نفسه على كل اللوحات، والخانة فيها مكان فارغ تحت السطر الأول اليوم.",
               brief=f"سطران بحجم اليوم، ويتسع لنحو {v.show('A.full')} حرفًا قبل أن يصغر الخط."),
        Option("B", "سطر واحد يصغر خطه",
               outcome=(f"<p>اسم {nm('CS-09')} يدخل في سطر واحد بارتفاع {v.show('B.cap', 2)} مم بدل {v.show('k.cap', 2)}. لكن الخط يختلف من مشروع لآخر، "
                        f"والحد الأقصى نحو {v.show('B.holds')} حرفًا. اسم من {v.show('k.long')} حرفًا يخرج من الخانة حتى بأصغر خط، فيظهر تنبيه.</p>"),
               drawing=shots(img("B-case", f"{nm('CS-09')}: {nm(str(n['case']))} حرفًا"), img("B-long", f"اسم من {nm(str(n['long']))} حرفًا: لا يدخل")),
               brief=f"خط أصغر ({v.show('B.cap', 2)} مم بدل {v.show('k.cap', 2)})، ويتسع لنحو {v.show('B.holds')} حرفًا فقط."),
        Option("C", "كما هو اليوم، مع تنبيه",
               outcome=(f"<p>الرسم لا يتغير، ويظهر تنبيه على خانة Project في Settings حين يزيد الاسم على عرض الخانة (نحو {v.show('C.holds')} حرفًا). "
                        "أنت تختصر الاسم بنفسك. لكن اسم العقد الرسمي قد لا يقبل الاختصار.</p>"),
               drawing=shots(img("T-case", "ما يُطبع حتى تختصر الاسم"), img("T-short", "بعد الاختصار")),
               brief=f"تنبيه فقط، وأنت تختصر الاسم إلى نحو {v.show('C.holds')} حرفًا."),
    ]
    tail = ('<h2>ملاحظة</h2><p>أسماء الشركات في خاناتها تُطبع أيضًا في سطر واحد. هذا السؤال لا يشملها.</p>'
            '<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>ISO 3098-0:1997, 5.1 and 5.3: a text's size is its capitals' height, and 1.8 mm is the smallest (read for #1469).</cite></li>"
            "<li><cite>#1525 (this problem), #1513's case CS-09 (the name), #1469 and #1557 (the title block's sizes, which do not cover this block).</cite></li>"
            "<li><cite>The counts of characters are for text like CS-09's name, measured in Segoe UI, the sheets' font.</cite></li>"
            f"<li><cite>The prints: RebarX at main {MAIN}, with each option patched in a copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("name", "كيف يُطبع اسم مشروع أطول من خانته؟", options)], tail
