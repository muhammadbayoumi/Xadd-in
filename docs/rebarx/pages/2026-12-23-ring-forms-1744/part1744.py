

# ---- QUESTION: #1744, #1746 and #1459, how the rings are drawn, spaced and marked ------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "edaece56"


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

    def img(name: str, times: float, words: str) -> str:
        return (f'<figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{m["crops"][name][0] * times:g}mm" '
                f'src="data:image/png;base64,{data(name)}"><figcaption>{words}</figcaption></figure>')

    def shots(*figures: str) -> str:
        return f'<div class="shots">{"".join(figures)}</div>'

    def said(form: str, case: str, words: str) -> None:
        if words not in m["words"][f"{form}-{case}"]:
            raise BuildError(f"{form}-{case} no longer writes {words}")

    def spaced(form: str) -> str:
        return shots(img(f"{form}-15-call0", 1, f"توزيع متساوٍ يقبل القسمة (الحالة {nm('15')})"),
                     img(f"{form}-15b-call0", 1, "توزيع متساوٍ لا يقبل القسمة (المسافة المكتوبة " + nm("1400") + ")"),
                     img(f"{form}-04-call0", 1, f"الوضع الافتراضي، آخر مسافة قصيرة (الحالة {nm('04')})"))

    def beside() -> str:
        w, h = m["crops"]["T-04-detail"]
        body = []
        for i, (o, name) in enumerate((("T", "TODAY"), ("A", "A"), ("B", "B"))):
            x = i * (w + 8)
            body.append(f'<text x="{x + 4:g}" y="11" style="font-size:9px;font-weight:700">{nm_svg(name)}</text>'
                        f'<image x="{x:g}" y="16" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o + "-04-detail")}"/>')
        width = 3 * w + 16
        return (f'<svg class="tb" style="max-width:220mm" viewBox="-2 -2 {width + 4:g} {h + 22:g}" role="img" aria-label="case 04: TODAY, A, B">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{h + 22:g}"/>{"".join(body)}</svg>')

    def schedule(rows: list) -> str:
        cells = lambda tag, values: "<tr>" + "".join(f'<{tag} style="padding:2px 10px;border:1px solid #999">{nm(str(x))}</{tag}>' for x in values) + "</tr>"
        return ('<div style="overflow-x:auto"><table dir="ltr" style="border-collapse:collapse;margin:8px 0">' + cells("th", ["Bar mark", "Type and size", "No. in each", "Total no.", "Length", "A", "B"])
                + "".join(cells("td", r) for r in rows) + "</table></div>")

    ring = lambda o: [r for r in m["bbs"][o] if r["Shape code"] == "75"]
    four, six = ring("T-04"), ring("T-06")
    row = lambda r: [r["Bar mark"], r["Type and size"], r["No. in each"], r["Total no."], r["Length"], r["A"], r["B"]]
    if any(six[0][k] != six[1][k] for k in ("Type and size", "Length", "A", "B")) or len(six) != 2 or len(four) != 2:
        raise BuildError("the cases' rings are no longer the ones the page describes")
    one = row(six[0]); one[2] += six[1]["No. in each"]; one[3] += six[1]["Total no."]
    for form, case, words in (("T", "15", "04 · 6 H20 @2000"), ("C", "15", "04 · 6 H20 @1800"), ("C", "15b", "04 · 8 H20 @1286"),
                              ("C", "04", "05, 06 · 6 H20 @2000, LAST 1000"), ("D", "15", "04 · 6 H20 EQUALLY SPACED, MAX. 2000"),
                              ("E", "15b", "04 · 8 H20 (7 SPACES @1285.7)"), ("F", "06", "04 · 4 H20 @1000"), ("F", "06", "04 · 3 H20 @2000")):
        said(form, case, words)

    v.put("k.rings", four[0]["No. in each"] + four[1]["No. in each"])
    v.put("k.lost", four[0]["No. in each"])
    v.put("k.small", four[0]["A"])
    v.put("k.big", four[1]["A"])
    v.put("k.typed", 2000)
    v.put("k.real", 1800)
    v.put("A.more", m["detail"]["A-04"] - m["detail"]["T-04"])
    v.put("B.more", m["detail"]["B-04"] - m["detail"]["T-04"])
    v.put("C.even", 1800)
    v.put("C.odd", 1286)
    v.put("C.over", 7 * 1286 - 9000)
    v.put("D.max", 2000)
    v.put("E.gap", 1285.7)
    v.put("F.count", one[2])
    v.put("F.rows", 1)
    v.put("G.rows", len(six))

    title = f"رسم الحلقات: {nm('#1744')} و{nm('#1746')} و{nm('#1459')}"
    lead = (f'<p>ثلاث مشاكل في حلقات القفص. <b>التفصيلة:</b> في الحالة {nm("04")} حلقتان مختلفتان، واللوحة ترسم واحدة فقط ({v.show("k.big")} مم). '
            f'{v.show("k.lost")} حلقات من {v.show("k.rings")} مقاسها {v.show("k.small")} مم، ولا يظهر على اللوحة. '
            f'<b>المسافة:</b> في الحالة {nm("15")} الحلقات مرسومة كل {v.show("k.real")} مم ومكتوب {v.show("k.typed")}. '
            f'<b>العلامة:</b> في الحالة {nm("06")} حلقة واحدة لها علامتان.</p>'
            f'<p>لكل مشكلة سؤال. الرسوم من RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        f"<h2>التفصيلة في الحالة {nm('04')}: اليوم والخيارات</h2>" + beside() +
        "<h2>ما هو محسوم من قبل</h2><ul>"
        f"<li>للأسياخ الرئيسية اخترتَ «علامة واحدة» للسيخ المتطابق ({nm('#1459')}). السؤال الثالث هنا عن الحلقات والحلزون فقط.</li>"
        f"<li>الأطوال بلا فاصلة آلاف ({nm('#1560')}).</li></ul>")
    q1 = [
        Option("A", "تفصيلة واحدة وسطر لكل علامة",
               outcome=(f"<p>رسم واحد، وتحته سطر لكل علامة بمقاسها {L(nm('A'))} وطولها. يزيد الارتفاع {v.show('A.more')} مم فقط. "
                        "الثمن: الرسم بمقاس الحلقة الأكبر، والفرق يُقرأ من السطور.</p>"),
               drawing=shots(img("A-04-one", 0.8, f"الحالة {nm('04')}: مقاسان"), img("A-06-detail", 0.8, f"الحالة {nm('06')}: مقاس واحد وعلامتان")), recommended=True,
               reason="هكذا ترسم اللوحة الحلزون اليوم: تفصيلة واحدة وسطر لكل علامة. وكل حلقة تجد مقاسها.",
               brief=f"كل المقاسات مكتوبة، والارتفاع يزيد {v.show('A.more')} مم فقط. مثل تفصيلة الحلزون."),
        Option("B", "تفصيلة لكل علامة",
               outcome=(f"<p>كل حلقة برسمها ومقاسها، فلا لبس. لكنها تزيد الارتفاع {v.show('B.more')} مم لكل علامة، "
                        "وإذا لم يتسع العمود حذف RebarX كل التفاصيل من اللوحة.</p>"),
               drawing=shots(img("B-04-detail", 0.8, f"الحالة {nm('04')}")),
               brief=f"كل حلقة برسمها، لكن كل علامة تأخذ {v.show('B.more')} مم من ارتفاع اللوحة."),
    ]
    q2 = [
        Option("C", "المسافة المرسومة، بلا كسور، وآخر مسافة إن قصرت",
               outcome=(f"<p>{L(nm('@') + v.show('C.even'))} حين تتساوى، و{L(nm('@') + v.show('C.odd'))} حين لا تقبل القسمة (فرق {v.show('C.over')} مم على طول القفص كله)، "
                        f"و{L(nm('LAST 1000'))} لآخر مسافة قصيرة.</p>"),
               drawing=spaced("C"), recommended=True,
               reason=(f"رقم واحد يقيس به الحدّاد، في نفس صيغة اللوحة. و{L(nm('ACI MNL-66'))} (ص {nm('406')}) يقبل عدد القطع أو عدد المسافات ما دام واضحًا أيهما."),
               brief=f"المسافة الحقيقية: {v.show('C.even')}، أو {v.show('C.odd')} حين لا تقبل القسمة، ومعها آخر مسافة قصيرة."),
        Option("D", "المسافة المكتوبة حدًّا أقصى",
               outcome=(f"<p>{L(nm('EQUALLY SPACED, MAX. ') + v.show('D.max'))}. صحيح دائمًا، لكن الحدّاد يحسب المسافة بنفسه، والسطر أطول.</p>"),
               drawing=spaced("D"),
               brief=f"متساوية بحد أقصى {v.show('D.max')}. صحيح، لكن الحدّاد يحسب المسافة بنفسه."),
        Option("E", "عدد المسافات وطولها",
               outcome=(f"<p>الأدق: {L(nm('7 SPACES @') + v.show('E.gap', 1))}، ومجموعها طول القفص. "
                        f"هذه صيغة {L(nm('IStructE'))} و{L(nm('ACI MNL-66'))} لخط الأبعاد. لكن في السطر عددين قد يختلطان (الحلقات والمسافات)، وعُشر المليمتر لا يُقاس.</p>"),
               drawing=spaced("E"),
               brief=f"عدد المسافات وطولها ({v.show('E.gap', 1)}). الأدق، لكن في السطر عددين قد يختلطان."),
    ]
    marks = lambda form: shots(img(f"{form}-06-call0", 1, "المنطقة الأولى"), img(f"{form}-06-call1", 1, "المنطقة الثانية"))
    q3 = [
        Option("F", "علامة واحدة للمتطابق",
               outcome=(f"<p>سطر واحد في الجدول ({v.show('F.rows')}) بعدد {v.show('F.count')} حلقات للخازوق. وعلى الرسم تحمل المنطقتان العلامة {nm('04')}، ولكل منهما عددها ومسافتها. "
                        f"وينطبق هذا على الحلزون أيضًا (الحالة {nm('11')}).</p>"),
               drawing=marks("F") + schedule([one]), recommended=True,
               reason="هي قاعدتك نفسها للأسياخ الرئيسية: قطعة واحدة تُقص وتُربط مرة واحدة.",
               brief=f"{v.show('F.count')} حلقات في سطر واحد، مثل قرارك للأسياخ الرئيسية."),
        Option("G", "علامة لكل منطقة، كما هو اليوم",
               outcome=(f"<p>سطران في الجدول ({v.show('G.rows')}) لنفس الحلقة. العلامة تقول أين تُركّب، لكن المصنع يقص ويربط القطعة نفسها كصنفين.</p>"),
               drawing=marks("G") + schedule([row(r) for r in six]),
               brief=f"سطران ({v.show('G.rows')}) لنفس الحلقة. العلامة تقول أين تُركّب."),
    ]
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>ACI MNL-66(20), p. 406, the reprinted article's Example 3 and Fig. 4: a callout is clear when it says ties or spaces (your copy).</cite></li>"
            "<li><cite>IStructE, Standard Method of Detailing Structural Concrete, 3rd ed., p. 156, Fig. 7.32: spaces counted on a dimension line (your copy).</cite></li>"
            "<li><cite>#1744, #1746, #1459 (its answer for main bars, 2026-12-22), #1373 (which ring a detail draws), #1560 (no comma in thousands).</cite></li>"
            "<li><cite>Cases 04, 06 and 15 of docs/rebarx/cases (PRs #1750, #1751, #1753). The spacing that is not whole is case 15 with 1400 typed.</cite></li>"
            f"<li><cite>The prints: RebarX at main {MAIN}, patched in a copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("detail", "كم تفصيلة للحلقات؟", q1), ("spacing", "كيف تُكتب المسافة بين الحلقات؟", q2),
                                  ("mark", "الحلقات والحلزون المتطابقة: علامة واحدة أم علامة لكل منطقة؟", q3)], tail
