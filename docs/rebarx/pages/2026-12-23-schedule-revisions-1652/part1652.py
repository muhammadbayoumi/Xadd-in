# ---- QUESTION: #1652, a revised schedule marks its changed lines ------------------------------------------------------------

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
    issues, shift = m["issues"], m["shift"]
    COLS = (("Bar mark", 20), ("Type and size", 24), ("No. in each", 20), ("Total no.", 17), ("Length", 16), ("Shape code", 19), ("A", 13), ("B", 11))

    def schedule(rows, marks, name, note=None, typed=False):
        """One issue's lines with their Rev, a changed line shaded."""
        w = sum(c for _, c in COLS) + 13
        h, out, x = 6.4, [], 0
        for label, c in COLS + (("Rev", 13),):
            out.append(f'<text x="{x + 1.5:g}" y="4.6" style="font-size:3px;font-weight:700">{nm_svg(label)}</text>'); x += c
        for i, r in enumerate(rows):
            y = (i + 1) * h
            rev = marks[r["Bar mark"]]
            if rev:
                out.append(f'<rect x="0" y="{y:g}" width="{w}" height="{h}" fill="#f3e2b8"/>')
            x = 0
            for label, c in COLS:
                cell = "" if r[label] is None else f'{r[label]:g}' if isinstance(r[label], (int, float)) else r[label]
                out.append(f'<text x="{x + 1.5:g}" y="{y + 4.5:g}" style="font-size:3.2px;fill:#16202a">{nm_svg(cell)}</text>'); x += c
            if rev or typed:
                box = f'<rect x="{x + .8:g}" y="{y + .9:g}" width="11.4" height="{h - 1.8:g}" fill="#fff" stroke="#3b6fb5" stroke-width=".35"/>' if typed else ""
                out.append(box + (f'<text x="{x + 4.6:g}" y="{y + 4.5:g}" style="font-size:3.4px;font-weight:700;fill:#16202a">{nm_svg(rev)}</text>' if rev else ""))
        for i in range(len(rows) + 2):
            out.append(f'<path d="M0 {i * h:g}H{w}" stroke="#7a8791" stroke-width=".2"/>')
        x = 0
        for _, c in COLS + (("", 13),):
            out.append(f'<path d="M{x} 0V{(len(rows) + 1) * h:g}" stroke="#7a8791" stroke-width=".2"/>'); x += c
        out.append(f'<path d="M{x} 0V{(len(rows) + 1) * h:g}" stroke="#7a8791" stroke-width=".2"/>')
        height = (len(rows) + 1) * h
        svg = (f'<svg class="tb" style="max-width:{w * 1.05:g}mm;direction:ltr" viewBox="-1 -1 {w + 2} {height + 2:g}" role="img" aria-label="{html.escape(name)}">'
               f'<rect class="paper" x="-1" y="-1" width="{w + 2}" height="{height + 2:g}"/>{"".join(out)}</svg>')
        return f'<p class="cap">{note or name}</p><div style="overflow-x:auto" dir="ltr"><div style="min-width:560px">{svg}</div></div>'

    def frame(title, body, height, name):
        """A sketch of a small window, for where the user acts."""
        return (f'<div style="overflow-x:auto" dir="ltr"><div style="min-width:420px"><svg class="tb" style="max-width:130mm;direction:ltr" viewBox="0 0 130 {height}" role="img" aria-label="{html.escape(name)}">'
                f'<rect x=".3" y=".3" width="129.4" height="{height - .6}" rx="2" fill="#fff" stroke="#7a8791" stroke-width=".4"/>'
                f'<text x="4" y="7" style="font-size:4px;font-weight:700;fill:#16202a">{nm_svg(title)}</text>{body}</svg></div></div>')

    say = lambda x, y, words, more="": f'<text x="{x}" y="{y}" style="font-size:3.5px;fill:#16202a;{more}">{nm_svg(words)}</text>'
    button = lambda x, y, w, words: (f'<rect x="{x}" y="{y}" width="{w}" height="8" rx="1.5" fill="#2f5f9e"/>'
                                     f'<text x="{x + w / 2:g}" y="{y + 5.3:g}" text-anchor="middle" style="font-size:3.5px;font-weight:600;fill:#fff">{nm_svg(words)}</text>')

    last = issues[-1]
    changed = {i["rev"]: sum(1 for x in i["marks"].values() if x == i["rev"]) for i in issues[1:]}
    if last["marks"] != {"P1-01": "2", "P1-02": "1", "P1-03": "1", "P1-04": ""} or set(shift["marks"].values()) != {"3"}:
        raise BuildError("the issues no longer change the lines the page describes")
    ring_was, ring_is = last["rows"][-1], shift["rows"][-1]
    if ring_was["Length"] != ring_is["Length"] or ring_was["Bar mark"] == ring_is["Bar mark"]:
        raise BuildError("the last issue no longer renumbers an unchanged ring")
    pitch = [i["rows"][1]["B"] for i in issues]
    count = [i["rows"][0]["No. in each"] for i in issues]

    v.put("k.p0", pitch[0]); v.put("k.p1", pitch[1])
    v.put("k.c1", count[1]); v.put("k.c2", count[2])
    v.put("k.lines1", changed["1"])
    v.put("k.lines2", changed["2"])
    v.put("A.shift", len(shift["rows"]))
    v.put("A.stock", 9000)
    c = m["counts"]
    if (c["right"], c["overwritten"]) != (1, 0) or c["wrong_file"] <= c["right"]:
        raise BuildError("the wrong workbook and the trial export no longer do what the page says")
    v.put("A.right", c["right"])
    v.put("B.right", c["right"])
    v.put("B.wrong", c["wrong_file"])
    v.put("B.lost", c["older_lost"])
    v.put("C.typed", c["typed"])
    v.put("D.right", c["right"])
    v.put("E.right", c["right"])
    v.put("E.marked", c["overwritten"])

    title = f"المشكلة {nm('#1652')}: جدول مُعدَّل لا يُظهر الأسطر التي تغيّرت"
    lead = (f'<p>حين تُصدر الجدول مرة ثانية، يجب أن يعرف المصنع أي أسطر تغيّرت. {L(nm("BS 8666:2020"))} (البند {nm("5.3")}) يطلب علامة على كل سطر '
            'تأثّر بالتعديل. لكن RebarX لا يحفظ أسطر الإصدار السابق، فيبقى عمود Rev فارغًا.</p>'
            f'<p>المثال: الحالة {nm("01")} في ثلاثة إصدارات. الإصدار {nm("1")} غيّر خطوة الحلزون من {v.show("k.p0")} إلى {v.show("k.p1")} مم. '
            f'والإصدار {nm("2")} زاد الأسياخ الرئيسية من {v.show("k.c1")} إلى {v.show("k.c2")}. الأعداد من RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        "<h2>ما سيظهر في الجدول: محسوم من المراجع</h2>"
        + schedule(last["rows"], last["marks"], "Case 01, issue 2", f"الإصدار {nm('2')} من جدول {nm('P1')}، والأسطر المعلَّمة مظللة هنا للشرح فقط")
        + "<ul>"
        f"<li>السطر الذي تغيّر يأخذ حرف الإصدار الجديد: {v.show('k.lines1')} في الإصدار {nm('1')}، و{v.show('k.lines2')} في الإصدار {nm('2')}.</li>"
        f"<li>السطر الذي لم يتغيّر يحتفظ بآخر إصدار غيّره، كما يوصي {L(nm('IStructE'))}. لذلك يبقى سطرا الحلزون على {nm('1')}.</li>"
        "<li>السطر الذي لم يتغيّر منذ الإصدار الأول يبقى فارغًا.</li></ul>"
        "<p>يبقى سؤالان: كيف يعرف RebarX ما كان في الإصدار السابق، ومتى يُعتبر الجدول صادرًا.</p>")
    typed = dict(last["marks"], **{"P1-03": ""})
    q1 = [
        Option("A", "RebarX يحفظ أسطر كل إصدار في ملف المشروع",
               outcome=("<p>عند كل إصدار تُحفظ أسطر الجدول داخل ملف Excel نفسه، ثم يقارن RebarX ويضع العلامات وحده. لا تكتب شيئًا، والملف يحمل تاريخه معه.</p>"
                        f"<p>انتبه: إذا أضاف تعديلٌ سيخًا جديدًا تحركت أرقام العلامات بعده. لو صار طول السيخ الخام {v.show('A.stock')} مم مثلًا، "
                        f"تتعلّم الأسطر الـ{v.show('A.shift')} كلها، حتى الحلقة التي لم يتغيّر مقاسها، لأن علامتها صارت {L(nm(ring_is['Bar mark']))} بدل {L(nm(ring_was['Bar mark']))}.</p>"),
               drawing=schedule(shift["rows"], shift["marks"], "Case 01, issue 3, marks renumbered", f"الإصدار {nm('3')}: علامة زادت، فتحركت كل العلامات بعدها"),
               recommended=True,
               reason="هي الوحيدة التي لا تعتمد على ذاكرة أحد: لا سطر يُنسى ولا ملف قديم يُطلب.",
               brief=f"المقارنة تلقائية من ملف المشروع نفسه. في الإصدار {nm('2')} تغيّر سطر واحد، فيعلّم {v.show('A.right')}."),
        Option("B", "تختار ملف الإصدار السابق ليقارن به",
               outcome=("<p>لا يُحفظ شيء في الملف. عند الإصدار تختار نسخة الملف السابقة، ويقارن RebarX الاثنين.</p>"
                        f"<p>لو اخترت في المثال نسخة الإصدار {nm('0')} بدل {nm('1')}، تتعلّم {v.show('B.wrong')} أسطر بدل {v.show('B.right')}، دون أن يعرف أحد. "
                        f"وملف واحد لا يخبر بالعلامات الأقدم، فيضيع Rev {nm('1')} عن {v.show('B.lost')} من الأسطر.</p>"),
               drawing=frame("Compare with the last issue", say(4, 16, "Last issue's workbook") + '<rect x="4" y="19" width="92" height="8" rx="1" fill="#fff" stroke="#7a8791" stroke-width=".35"/>'
                             + say(6, 24.4, "Tower A piles - Rev 1.xlsx") + button(100, 19, 26, "Choose"), 32, "Option B, a sketch"),
               brief=f"تختار النسخة السابقة كل مرة. في المثال نسخة خطأ تعلّم {v.show('B.wrong')} أسطر بدل {v.show('B.right')}."),
        Option("C", "تكتب Rev بيدك أمام كل سطر",
               outcome=(f"<p>عمود تكتب فيه الإصدار لكل علامة. هو الأبسط، لكن السطر المنسي لا ينبّه إليه أحد. في الصورة نُسي {L(nm('P1-03'))}، "
                        f"فقد يصنعه المصنع بالمقاس القديم. وإذا تحركت العلامات كما في A، تراجع الأسطر الـ{v.show('C.typed')} كلها بيدك.</p>"),
               drawing=schedule(last["rows"], typed, "Option C, typed by hand, one line missed", f"الإصدار {nm('2')} مكتوبًا باليد، وسطر منسي", typed=True),
               brief=f"الأبسط، لكن السطر المنسي لا ينبّه إليه أحد، وقد تكتب {v.show('C.typed')} أسطر في إصدار واحد."),
    ]
    q2 = [
        Option("D", "زر «Issue» تضغطه عند الإصدار",
               outcome=("<p>تضيف سطر الإصدار في جدول Revisions كما تفعل اليوم، ثم تضغط الزر مرة واحدة، فتُحفظ الأسطر باسم هذا الإصدار. "
                        f"كل تصدير قبله تجربة لا تُحفظ، فيبقى السطر المتغيّر في المثال ({v.show('D.right')}) معلَّمًا. وإذا أضفت إصدارًا جديدًا ولم تضغط الزر للسابق، ينبّهك RebarX.</p>"),
               drawing=frame("Issue Rev 2", say(4, 16, "1 line changed since Rev 1: P1-01.") + say(4, 22.5, "The schedule is kept as Rev 2 in this workbook.")
                             + button(98, 27, 28, "Issue"), 39, "Option D, a sketch"),
               recommended=True,
               reason="أنت وحدك تعرف متى خرج الجدول من المكتب، والنسيان هنا يظهر بتنبيه ولا يمر صامتًا.",
               brief=f"ضغطة لكل إصدار، والتصدير للتجربة لا يمحو علامة: يبقى السطر المتغيّر ({v.show('D.right')}) معلَّمًا."),
        Option("E", "كل تصدير PDF يُحفظ تلقائيًا",
               outcome=("<p>لا ضغطة إضافية: آخر تصدير باسم الإصدار هو الذي يُحفظ. لكن لو عدّلت بعد الإصدار ثم صدّرت للتجربة قبل أن تضيف الإصدار الجديد، "
                        f"تُستبدل الأسطر الصادرة بالمعدّلة. في المثال يتعلّم {v.show('E.marked')} سطر بدل {v.show('E.right')}، ودون تنبيه.</p>"),
               drawing=frame("Export PDF", say(4, 16, "Rev 2 was exported before. This export replaces what is kept for Rev 2.") + button(98, 21, 28, "Export"), 33, "Option E, a sketch"),
               brief=f"بلا ضغطة إضافية، لكن تصدير تجربة قد يمحو ما صدر فعلًا: {v.show('E.marked')} علامة بدل {v.show('E.right')}."),
    ]
    tail = ('<h2>ملاحظات</h2><p>السؤال الثاني يخص A. الصور الصغيرة في B وD وE رسوم توضيحية وليست تصميم النافذة. '
            'السحابة حول التعديل على اللوحات نفسها ليست في هذا السؤال.</p>'
            '<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>BS 8666:2020, 5.3: the lines a revision affects are indicated on the schedule, and the reference's revision goes up in order (your copy).</cite></li>"
            "<li><cite>IStructE, Standard Method of Detailing Structural Concrete, 3rd ed., chapter 2, electronic data interchange: a mark keeps the revision it was last changed at (your copy).</cite></li>"
            "<li><cite>#1652 (this problem), #1649 (the A4 schedule and its Rev column), #1264 (the Revisions table, one for the project).</cite></li>"
            f"<li><cite>The rows: case 01 of docs/rebarx/cases at main {MAIN}, with the pitch, the count and the stock length changed in turn; the marks by rev1652.py.</cite></li></ul>")
    return title, lead, context, [("rows", "كيف يعرف RebarX ما تغيّر عن الإصدار السابق؟", q1), ("issue", "متى تُحفظ أسطر الإصدار؟", q2)], tail
