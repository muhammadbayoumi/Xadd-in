

# ---- QUESTION: #1524, a section cut that falls in a lap ---------------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "89f7eed5"
CLEAR = 200        # mm from the lap's end: the session's own (patch.py, ClearOfLap)


def nm(text: str) -> str:
    """A name in running text, or a source's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    model = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))
    crops = pathlib.Path(model_path).parent / "crops"
    data = lambda o, name: base64.b64encode((crops / f"{o}-{name}.png").read_bytes()).decode("ascii")

    def img(o: str, name: str, times: float, words: str) -> str:
        width = model["crops"][name][0] * times
        return (f'<figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{width:g}mm" '
                f'src="data:image/png;base64,{data(o, name)}"><figcaption>{words}</figcaption></figure>')

    def shown(o: str) -> str:
        return ('<div class="shots">' + img(o, "section", 1.0, f"القطاع {nm('A')} في {nm('CS-04')} بمقاس الطباعة")
                + img(o, "level", 1.0, f"مكان القطاع على {L(nm('Elevation'))} بمقاس الطباعة")
                + img(o, "second", 0.6, f"مثال ثانٍ مصغّر: القطاع {nm('B')} في {nm('CS-03')}") + "</div>")

    def beside() -> str:
        w, h = model["crops"]["section"]
        body = []
        for i, o in enumerate("CAB"):
            name = "TODAY = C" if o == "C" else o
            body.append(f'<text x="{i * (w + 4) + 4:g}" y="9" style="font-size:9px;font-weight:700">{nm_svg(name)}</text>'
                        f'<image x="{i * (w + 4):g}" y="12" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o, "section")}"/>')
        width = 3 * w + 8
        return (f'<svg class="tb" style="max-width:none" viewBox="-2 -2 {width + 4:g} {h + 18:g}" role="img" aria-label="TODAY = C, A, B">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{h + 18:g}"/>{"".join(body)}</svg>')

    cut = {o: model["cuts"][f"{o}-C1"][0] for o in "CAB"}
    second = {o: next(c for c in model["cuts"][f"{o}-L1"] if c["letter"] == "B") for o in "CAB"}
    if cut["B"] != cut["C"] or cut["A"]["lapped"] or cut["A"]["bars"] != cut["A"]["lines"]:
        raise BuildError("the three cuts are no longer what the options say")
    if {h[0] for h in model["study"]["lapped"]} != {"cs03", "cs04"}:
        raise BuildError("the cuts in a lap are no longer CS-03's and CS-04's")
    v.put("k.cuts", model["study"]["cuts"])
    v.put("k.lapped", len(model["study"]["lapped"]))
    v.put("k.bars", cut["C"]["lines"])
    v.put("k.dots", cut["C"]["bars"])
    v.put("k.at", cut["C"]["at"] / 1000)
    v.put("A.dots", cut["A"]["bars"])
    v.put("A.at", cut["A"]["at"] / 1000)
    v.put("A.clear", CLEAR)
    v.put("A.second", second["A"]["bars"])
    v.put("A.move", (cut["A"]["at"] - cut["C"]["at"]) / 1000)
    v.put("B.dots", cut["B"]["bars"])
    v.put("B.second", second["B"]["bars"])
    v.put("C.dots", cut["C"]["bars"])
    v.put("C.bars", cut["C"]["lines"])

    title = f"المشكلة {nm('#1524')}: قطاع يقع داخل وصلة الأسياخ"
    lead = (f'<p>في الحالة {nm("CS-04")} القفص {v.show("k.bars")} سيخًا. لكن القطاع {nm("A")} يُقطع عند {v.show("k.at")} م، وهي داخل الوصلة '
            f'حيث يوجد سيخان في كل مكان، فيرسم {v.show("k.dots")} نقطة. ومن يعدّ الأسياخ من القطاع يعدّ الضعف.</p>'
            f'<p>في الحالات الدراسية يحدث هذا في {v.show("k.lapped")} قطاعات من {v.show("k.cuts")}، في {nm("CS-03")} و{nm("CS-04")}. '
            f'الرسوم من رسم RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        "<h2>اليوم والخيارات جنبًا إلى جنب</h2>" + beside() +
        f'<p class="note">أسماء الأسياخ وعنوان القطاع مضافة لهذه الصفحة في كل الخيارات؛ البرنامج لا يكتبها على القطاعات بعد ({nm("#1328")}). '
        f'شكل الإشارة نفسه سؤال آخر ({nm("#1735")}).</p>'
        "<h2>ماذا تقول المراجع</h2><ul>"
        f"<li>{L(nm('IStructE Standard Method'))} ({nm('3.18')}): القطاع يُظهر ما في مستوى القطع فقط. فرسم السيخين داخل الوصلة صحيح.</li>"
        f"<li>لم أجد في {L(nm('IStructE'))} ولا {L(nm('ACI MNL-66'))} قاعدة تقول أين يُقطع القطاع بالنسبة للوصلة. "
        f"و{L(nm('MNL-66'))} يعرض قطاعات عند الوصلات (ص {nm('429')}) تحت عنوان يقول إنها عند الوصلات.</li></ul>")
    options = [
        Option("A", "القطاع يبتعد عن الوصلة",
               outcome=(f"<p>إذا وقع القطاع في وصلة، ينتقل إلى أقرب مكان خارجها في المنطقة نفسها، بعد طرفها بـ {v.show('A.clear')} مم. "
                        f"هنا من {nm('10')} إلى {v.show('A.at', 2)} م ({v.show('A.move', 2)} م)، فيرسم {v.show('A.dots')} نقطة؛ "
                        f"و{nm('CS-03')} يرسم {v.show('A.second')}. وإذا كانت المنطقة كلها وصلة، يبقى القطاع في منتصفها ويُكتب {L(nm('AT LAP'))}.</p>"
                        "<p>الثمن: القطاع لا يُظهر ازدحام الأسياخ داخل الوصلة.</p>"),
               drawing=shown("A"), recommended=True,
               reason="عدد النقاط يساوي عدد الأسياخ، والوصلة نفسها مرسومة ومكتوبة على Elevation.",
               brief=f"{v.show('A.dots')} نقطة، بعدد الأسياخ. القطاع ينتقل {v.show('A.move', 2)} م إلى خارج الوصلة."),
        Option("B", f"القطاع يبقى، ويُكتب {L(nm('AT LAP'))}",
               outcome=(f"<p>يبقى {v.show('B.dots')} نقطة في {nm('CS-04')} و{v.show('B.second')} في {nm('CS-03')}، والعنوان يشرح السبب. "
                        "يظهر الازدحام الحقيقي داخل الوصلة، لكن اللوحة لا تعرض القفص في مكانه العادي.</p>"),
               drawing=shown("B"),
               brief=f"{v.show('B.dots')} نقطة، والعنوان يقول إن القطاع عند الوصلة. يظهر ازدحام الوصلة."),
        Option("C", "كما هو اليوم",
               outcome=(f"<p>{v.show('C.dots')} نقطة لقفص من {v.show('C.bars')} سيخًا، ولا شيء في العنوان يشرح السبب.</p>"),
               drawing=shown("C"),
               brief=f"{v.show('C.dots')} نقطة لقفص من {v.show('C.bars')} سيخًا، بلا شرح."),
    ]
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>IStructE, Standard Method of Detailing Structural Concrete, 3rd ed., 3.18 (your copy).</cite></li>"
            "<li><cite>ACI MNL-66(20), p. 429, Fig. 10 of the reprinted article on column splices (your copy).</cite></li>"
            "<li><cite>#1524 (the finding), #404 (both bars of a lap are drawn), #1513 (the case studies, 19 pile types).</cite></li>"
            f"<li><cite>The product's scenes on main {MAIN}, patched in a copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("cut", "أين يُقطع القطاع إذا وقع في وصلة؟", options)], tail
