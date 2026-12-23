

# ---- QUESTION: #1735, how the elevation's leaders point at the bars -------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "89f7eed5"
TOUCH = 1.0        # mm of paper: the session's own. The dot's radius is 0.6, and a turn or a ring has a width of its own.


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

    def img(o: str, name: str, times: float, words: str) -> str:
        """A crop at so many times the size it prints: its width in CSS mm."""
        data = base64.b64encode((crops / f"{o}-{name}.png").read_bytes()).decode("ascii")
        width = model["crops"][name][0] * times
        return (f'<figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{width:g}mm" '
                f'src="data:image/png;base64,{data}"><figcaption>{words}</figcaption></figure>')

    def side_by_side() -> str:
        """The five forms in one drawing, case 01 above and type C's lap below, each panel a crop at 1.0 of its paper mm."""
        body, x = [], 0.0
        w1, h1 = model["crops"]["one-near"]
        w2, h2 = model["crops"]["busy-near"]
        for i, (o, name) in enumerate((("T", "TODAY"), ("D", "D"), ("A", "A"), ("B", "B"), ("C", "C"))):
            x = i % 3 * (w2 + 6)
            y = i // 3 * (h1 + h2 + 16)
            body.append(f'<text x="{x:g}" y="{y + 5:g}" style="font-size:5px;font-weight:700">{nm_svg(name)}</text>')
            for name, w, h, top in (("one-near", w1, h1, y + 7), ("busy-near", w2, h2, y + 9 + h1)):
                data = base64.b64encode((crops / f"{o}-{name}.png").read_bytes()).decode("ascii")
                body.append(f'<image x="{x:g}" y="{top:g}" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data}"/>')
        width, height = 3 * w2 + 12, 2 * (h1 + h2) + 25
        return (f'<svg class="tb" style="max-width:none" viewBox="-2 -2 {width + 4:g} {height + 4:g}" role="img" aria-label="TODAY, D, A, B, C">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{height + 4:g}"/>{"".join(body)}</svg>')

    def shown(o: str, section: bool = True) -> str:
        figs = [img(o, "one-near", 2.0, f"الحالة {nm('01')}: مكبّرة للضعف"),
                img(o, "busy-near", 2.0, f"النوع {nm('C')}، منطقة الوصلة: مكبّرة للضعف"),
                img(o, "one", 1.0, f"الحالة {nm('01')} بمقاس الطباعة"),
                img(o, "busy", 1.0, f"النوع {nm('C')} بمقاس الطباعة")]
        if section:
            figs.append(img(o, "section", 1.0, f"القطاع {nm('A')} في الحالة {nm('01')} بمقاس الطباعة"))
        figs.append(img(o, "whole", 0.22, f"خازوق النوع {nm('C')} كاملًا، مصغّرًا"))
        return f'<div class="shots">{"".join(figs)}</div>'

    every = {o: model["options"][o]["case01"] + model["options"][o]["C"] for o in "TABCD"}
    mains = lambda o: [c for c in every[o] if c["kind"] in "ML"]
    on_ring = lambda o: [c for c in every[o] if c["kind"] != "R" and c["ring"] < TOUCH]
    on_turn = lambda o: [c for c in mains(o) if c["turn"] < TOUCH]
    if not {c["text"] for c in on_ring("T")} == {"(01) · 12 H25", "(07, 08) · H12 @150"}:
        raise BuildError("today's callouts that stand on a ring are no longer the two the page names")
    v.put("k.all", len(every["T"]))
    v.put("k.ring", len(on_ring("T")))
    v.put("k.turn", len(on_turn("T")))
    v.put("k.touch", TOUCH)
    v.put("k.dot", 1.2)
    for o in "ABCD":
        if on_ring(o) or on_turn(o):
            raise BuildError(f"option {o} still has a dot on a ring or a turn")
        v.put(f"{o}.n", len(every[o]))
        v.put(f"{o}.ring", min(c["ring"] for c in every[o] if c["kind"] != "R"))
        if mains(o):
            v.put(f"{o}.turn", min(c["turn"] for c in mains(o)))
    v.put("C.gone", len(every["T"]) - len(every["C"]))
    v.put("D.kinds", 2)
    v.put("B.kinds", 3)
    clear = lambda o: (f"أقرب علامة إلى حلقة ليست لها على بعد {v.show(o + '.ring', 1)} مم على الورق، "
                       f"وأقرب سيخ رئيسي أو وصلة إلى لفة حلزون على بعد {v.show(o + '.turn', 1)} مم.")

    title = f"{nm('#1735')}: كيف تشير الخطوط إلى الأسياخ في {L(nm('Elevation'))}؟"
    lead = (f'<p><span class="quote" data-name="" dir="rtl" style="direction:rtl">«المشاورة على الاسياخ فى Elevation مش افضل حاجة»</span></p>'
            f'<p>كل الرسوم هنا من رسم RebarX نفسه ({L("main " + nm(MAIN))})، على خازوقين: الحالة {nm("01")} التي طبعتها، '
            f'والنوع {nm("C")} من {L(nm("CS-09"))} لأنه الأكثر ازدحامًا. وأرقام الأسياخ بين قوسين كما طلبت ({nm("#1734")}).</p>')
    context = (
        "<h2>المشكلة اليوم</h2><ul>"
        f"<li>في الخازوقين {v.show('k.all')} إشارة. منها {v.show('k.ring')} تقف نقطتها على حلقة ليست لها: "
        f"{L(nm('(01) · 12 H25'))} في الحالة {nm('01')}، و{L(nm('(07, 08) · H12 @150'))} في النوع {nm('C')}.</li>"
        f"<li>و{v.show('k.turn')} من إشارات الأسياخ الرئيسية تلمس نقطتها لفة من الحلزون.</li>"
        f"<li>النهاية نفسها لكل الأنواع: نقطة قطرها {v.show('k.dot', 1)} مم.</li></ul>"
        + shown("T", section=False) +
        f'<p class="note">«على» و«تلمس» هنا: أقرب من {v.show("k.touch")} مم على الورق، وهو حدّ اختارته الجلسة. '
        "قطاعات اليوم بلا إشارات بعد؛ والشكل الذي تختاره سيُستعمل فيها أيضًا.</p>"
        "<h2>اليوم والخيارات جنبًا إلى جنب</h2>" + side_by_side() +
        f'<p class="note">في كل مربع: الحالة {nm("01")} فوق، ومنطقة الوصلة في النوع {nm("C")} تحتها.</p>'
        "<h2>ما هو مشترك في الخيارات كلها</h2>"
        "<p>النقطة أو السهم لا يقف على حلقة ولا على لفة حلزون، ولا يقطع خط إشارة علامة قطاع أو منسوب.</p>")

    options = [
        Option("D", "سهم على السيخ الرئيسي، ونقطة على الحلزون والحلقة",
               outcome=(f"<p>نهايتان ({v.show('D.kinds')}) بدل واحدة: السهم يعني سيخًا رئيسيًا، والنقطة تعني حلزونًا أو حلقة أو وصلة. "
                        f"تبقى كل الإشارات ({v.show('D.n')}). {clear('D')}</p>"),
               drawing=shown("D"), recommended=True,
               reason=("السهم يُقرأ حتى داخل منطقة الوصلة الداكنة، حيث تختفي الشرطة في B، ويفرّق السيخ الرئيسي عن الحلزون من أول نظرة. "
                       "والعلامتان مستعملتان في دليل التفصيل البريطاني."),
               source=(f"{L(nm('IStructE Standard Method, 4th ed.'))} ص {nm('62')}: سهم إلى طبقة الأسياخ، ونقطة كبيرة حيث يقطع خط الإشارة السيخ. "
                       "الدليل يرسمهما للبلاطات؛ وتوزيعهما على أنواع أسياخ الخازوق رأي الجلسة."),
               brief=f"سهم للرئيسي ونقطة للحلزون والحلقة. تبقى كل الإشارات ({v.show('D.n')}) ولا تقف واحدة على سيخ غيرها."),
        Option("A", "النقطة نفسها، في مكان خالٍ",
               outcome=(f"<p>تبقى كل الإشارات ({v.show('A.n')}) بنقطة واحدة لكل الأنواع. {clear('A')} "
                        "لكن العلامة وحدها لا تقول أي نوع من الأسياخ تعني.</p>"),
               drawing=shown("A"),
               brief=f"أقل تغيير: النقطة تنتقل إلى مكان خالٍ. تبقى كل الإشارات ({v.show('A.n')}) بعلامة واحدة."),
        Option("B", "علامة لكل نوع: سهم ونقطة وشرطة",
               outcome=(f"<p>{v.show('B.kinds')} علامات: سهم للسيخ الرئيسي، ونقطة للحلزون، وشرطة مائلة للحلقة. "
                        f"تبقى كل الإشارات ({v.show('B.n')}). {clear('B')} "
                        "الشرطة تكاد تختفي في منطقة الوصلة، والدليل نفسه يستعمل شرطة مائلة قصيرة لنهاية السيخ المقطوع "
                        f"(ص {nm('64')})، فقد تُقرأ خطأً.</p>"),
               drawing=shown("B"),
               brief=f"{v.show('B.kinds')} علامات. الشرطة على الحلقة ضعيفة، وتشبه علامة نهاية السيخ في الدليل."),
        Option("C", f"الأسياخ الرئيسية في القطاع وعمود {L(nm('MAIN BARS'))} فقط",
               outcome=(f"<p>يبقى على {L(nm('Elevation'))} {v.show('C.n')} إشارات للحلزون والحلقات، وتُحذف {v.show('C.gone')}: "
                        "إشارات الأسياخ الرئيسية والوصلة. الرسم أهدأ، لكن القارئ ينتقل إلى العمود أو القطاع ليعرف السيخ، "
                        f"ومنسوب الوصلة {L(nm('TOP'))} لا يبقى على الخازوق نفسه.</p>"),
               drawing=shown("C"),
               brief=f"أهدأ رسم: تبقى {v.show('C.n')} إشارات وتُحذف {v.show('C.gone')}، ومعها إشارة الوصلة."),
    ]
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>IStructE, Standard Method of Detailing Structural Concrete, 4th ed., 6.2.2.5, 6.2.2.6 (pp. 62, 64); the 3rd ed., pp. 51-52, "
            "says the same (your copies). Both are written for slabs and walls; neither has a rule for a pile's elevation.</cite></li>"
            "<li><cite>#1735, #1734, #1328 (the callouts' settled rules). The section callouts are drawn for this page: main has none yet.</cite></li>"
            f"<li><cite>The product's scenes on main {MAIN}, patched in a copy (patch.py); case 01 (docs/rebarx/cases) and CS-09 type C (#1513).</cite></li></ul>")
    return title, lead, context, [("ends", "أي شكل للإشارة؟", options)], tail
