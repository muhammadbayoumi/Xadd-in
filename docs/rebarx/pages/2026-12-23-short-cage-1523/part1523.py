

# ---- QUESTION: #1523, a cage shorter than its pile ------------------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "57431699"


def nm(text: str) -> str:
    """A name in running text, or a source's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    model = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))
    crops, opts = pathlib.Path(model_path).parent / "crops", model["options"]
    data = lambda o, name: base64.b64encode((crops / f"{o}-{name}.png").read_bytes()).decode("ascii")

    def img(o: str, name: str, times: float, words: str) -> str:
        width = model["crops"][name][0] * times
        return (f'<figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{width:g}mm" '
                f'src="data:image/png;base64,{data(o, name)}"><figcaption>{words}</figcaption></figure>')

    def shown(o: str) -> str:
        foot = "" if o == "B" else img(o, "foot", 1.0, "أسفل الخازوق بمقاس الطباعة")
        whole = img(o, "whole", 0.45, "الخازوق كله، مصغّرًا") if o in "ABC" else ""
        return f'<div class="shots">{foot}{whole}</div>'

    def beside(names: list) -> str:
        """The forms side by side: each pile whole, in one drawing."""
        w, h = model["crops"]["whole"]
        body = []
        for i, (o, name) in enumerate(names):
            x = i * (w + 4)
            body.append(f'<text x="{x + w / 2:g}" y="21" text-anchor="middle" style="font-size:17px;font-weight:700">{nm_svg(name)}</text>'
                        f'<image x="{x:g}" y="28" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o, "whole")}"/>')
        width, height = len(names) * (w + 4) - 4, h + 30
        return (f'<svg class="tb" style="max-width:none" viewBox="-2 -2 {width + 4:g} {height + 4:g}" role="img" aria-label="{", ".join(n for _, n in names)}">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{height + 4:g}"/>{"".join(body)}</svg>')

    cage, gap = opts["T"]["cage"], opts["T"]["gap"]
    v.put("k.cage", cage / 1000)
    v.put("k.gap", gap / 1000)
    v.put("k.pile", (cage + gap) / 1000)
    v.put("k.height", opts["T"]["height"])
    v.put("k.long", (cage + opts["BL"]["gap"]) / 1000)
    v.put("k.more", (opts["D"]["gap"] - gap) / 1000)
    v.put("k.half", 6)
    v.put("k.piles", 12)
    if opts["A"]["height"] != opts["AL"]["height"]:
        raise BuildError("A's cage no longer keeps its height whatever the shaft's length")
    if opts["C"]["height"] != opts["T"]["height"]:
        raise BuildError("C's cage is no longer today's height")
    for o in "AB":
        v.put(f"{o}.height", opts[o]["height"])
        v.put(f"{o}.less", 100 * (1 - opts[o]["height"] / opts["T"]["height"]))
    v.put("B.long", opts["BL"]["height"])
    v.put("C.height", opts["C"]["height"])
    v.put("C.lines", 3)
    v.put("D.toes", 2)
    v.put("E.max", opts["E"]["gap"] / 1000)
    v.put("F.rows", 2)

    title = f"المشكلة {nm('#1523')}: قفص أقصر من خازوقه"
    lead = (f'<p>في الحالة {nm("CS-01")} الخازوق {v.show("k.pile")} م والقفص {v.show("k.cage")} م. لوحة {L(nm("Sheet 2"))} اليوم ترسم الخرسانة حتى '
            f'أسفل القفص وتتوقف، فيبدو الخازوق {v.show("k.cage")} م فقط. لا شيء عليها يقول إن {v.show("k.gap")} م من الخرسانة بلا حديد تحته، '
            f'ولا أين نهايته.</p><p>سؤالان: كيف يُرسم الجزء الذي بلا حديد (A وB وC)، وماذا يُكتب إذا اختلفت نهايات خوازيق النوع الواحد (D وE وF). '
            f'الرسوم من رسم RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        "<h2>اليوم والخيارات جنبًا إلى جنب</h2>" + beside([("T", "TODAY"), ("A", "A"), ("B", "B"), ("C", "C")]) +
        "<h2>لماذا يهم</h2><ul>"
        f"<li>قد يقرأ أحد {L(nm('8.00'))} على أنه طول الخازوق.</li>"
        f"<li>القفص الجزئي مسموح في {L(nm('ACI 318M-25'))} ({nm('13.4.4.1.1(c)')})، لكن {nm('GEC 10')} ({nm('6.3')}) يوصي بحديد على كامل الطول. "
        "فالقفص القصير قرار مقصود، ويجب أن تقوله اللوحة.</li>"
        f"<li>{nm('EN 1536')} ({nm('8.1.2')}) يقيس منسوب أعلى القفص بعد الصب على قيمة اسمية، فلا بد أن يُعرف مكان القفص في الخازوق.</li></ul>"
        "<h2>ما هو مشترك</h2>"
        f"<p>هذا للقفص الأقصر من خازوقه فقط. القفص الذي يصل إلى الأسفل، وتحته غطاء الخرسانة وحده، يبقى رسمه كما هو. "
        f"وتفصيلة نهاية الخازوق ({nm('#1411')}) عمل منفصل.</p>")
    q1 = [
        Option("A", "جزء مقطوع بخط كسر، بمنسوبيه وطوله",
               outcome=(f"<p>الخرسانة تكتمل حتى نهاية الخازوق بخط كسر، وعليها {L(nm('CAGE BOTTOM'))} و{L(nm('TOE'))} و{L(nm('UNREINFORCED'))}. "
                        f"القفص يُطبع بارتفاع {v.show('A.height')} مم بدل {v.show('k.height')} (أقصر {v.show('A.less')}%)، "
                        f"ويبقى كذلك مهما طال الخازوق.</p>"),
               drawing=shown("A"), recommended=True,
               reason=("يرى القارئ أن الخازوق يستمر، ويبقى القفص، وهو موضوع اللوحة، كبيرًا. خط الكسر يقول إن الجزء مختصر، والرقم يقول طوله."),
               brief=f"خط كسر ومنسوبان وطول. القفص {v.show('A.height')} مم على الورق (أقصر {v.show('A.less')}%) مهما طال الخازوق."),
        Option("B", "الخازوق كله بمقياس القفص",
               outcome=(f"<p>النسبة بين القفص والخازوق حقيقية أمام العين. لكن القفص ينزل إلى {v.show('B.height')} مم (أقصر {v.show('B.less')}%)، "
                        f"ولو كان الخازوق {v.show('k.long')} م بالقفص نفسه لصار {v.show('B.long')} مم فقط، فتتزاحم لفات الحلزون والإشارات.</p>"),
               drawing=shown("B"),
               brief=f"النسبة حقيقية، لكن القفص {v.show('B.height')} مم (أقصر {v.show('B.less')}%)، و{v.show('B.long')} مم في خازوق {v.show('k.long')} م."),
        Option("C", "كلمات فقط بجانب أسفل القفص",
               outcome=(f"<p>{v.show('C.lines')} أسطر، والقفص يبقى {v.show('C.height')} مم. لكن الرسم نفسه ما زال يُظهر الخازوق منتهيًا مع القفص، "
                        "ومن لا يقرأ الأسطر يخطئ كما اليوم.</p>"),
               drawing=shown("C"),
               brief=f"{v.show('C.lines')} أسطر ولا يتغير الرسم: يظل الخازوق يبدو منتهيًا مع القفص."),
    ]
    q2 = [
        Option("D", "المدى: من أعلى نهاية إلى أعمقها",
               outcome=(f"<p>يُكتب المنسوبان ({v.show('D.toes')}) والطولان في السطر نفسه. القفص واحد لكل الخوازيق، فلا يحتاج الحدّاد أكثر من ذلك. "
                        "لكن اللوحة لا تقول أي خازوق ينتهي أين.</p>"),
               drawing=shown("D"), recommended=True,
               reason="صحيح لكل الخوازيق، وسطر واحد مهما كان عددها. نهاية كل خازوق بعينه مكانها مسقط الخوازيق من المصمم، لا لوحة حديد لنوع.",
               brief=f"المنسوبان ({v.show('D.toes')}) في سطر واحد، صحيح لكل الخوازيق مهما كان عددها."),
        Option("E", "الأعمق فقط",
               outcome=(f"<p>يُكتب الأعمق وحده، وأكبر طول بلا حديد، {v.show('E.max', 1)} م. أقصر نص، "
                        "لكن من يقرؤه قد يظن أن كل الخوازيق بهذا العمق.</p>"),
               drawing=shown("E"),
               brief=f"أقصر نص: الأعمق وأكبر طول {v.show('E.max', 1)} م، وقد يُفهم أنه لكل الخوازيق."),
        Option("F", "جدول: كل منسوب وخوازيقه",
               outcome=(f"<p>سطر لكل منسوب ({v.show('F.rows')} هنا) بأرقام خوازيقه، فتكتمل المعلومة على اللوحة. "
                        "لكن نوعًا بمناسيب كثيرة يحتاج جدولًا أطول من المكان بجانب الخازوق.</p>"),
               drawing=shown("F"),
               brief=f"سطر لكل منسوب ({v.show('F.rows')} هنا) بأرقام خوازيقه، ويطول إذا كثرت المناسيب."),
    ]
    note = (f'ماذا يُكتب إذا اختلفت نهايات الخوازيق؟')
    q2[0].drawing = (f'<p class="note">المثال مفترض: {v.show("k.half")} من {v.show("k.piles")} خازوقًا في {nm("CS-01")} أعمق بـ {v.show("k.more", 1)} م. '
                     f'الرسم هنا بالشكل A.</p>' + q2[0].drawing)
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>ACI CODE-318-25 (SI) 13.4.4.1.1(c); BS EN 1536:2010+A1:2015 8.1.2; FHWA-NHI-18-024 (GEC 10) 6.3 (your copies). "
            "None of them says how a drawing shows a partial cage; the forms are this session's.</cite></li>"
            "<li><cite>#1523 (the finding, CS-01 of #1513), #1411 (the toe's detail), #1412 (the levels), #1560 (no comma in thousands on the sheets).</cite></li>"
            f"<li><cite>The product's scenes on main {MAIN}, patched in a copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("shaft", "كيف يُرسم الجزء الذي بلا حديد؟", q1), ("toes", note, q2)], tail
