

# ---- QUESTION: #1747, main bars that come out of a thin cap ---------------------------------------------------------------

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
    crops, prints = pathlib.Path(model_path).parent / "crops", m["prints"]
    data = lambda o: base64.b64encode((crops / f"{o}.png").read_bytes()).decode("ascii")

    def shot(o: str, words: str) -> str:
        return (f'<div class="shots"><figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{m["crop"][0]}mm" '
                f'src="data:image/png;base64,{data(o)}"><figcaption>{words}</figcaption></figure></div>')

    def finding(level: str, title: str, detail: str) -> str:
        return ('<div dir="ltr" style="border:1px solid #888;border-radius:6px;padding:8px 12px;margin:8px 0;max-width:150mm;text-align:left">'
                f'<b>{nm(level)}</b> · {nm(title)}<br>{nm(detail)}</div>')

    def beside(names: list) -> str:
        w, h = m["crop"]
        body = []
        for i, (o, name) in enumerate(names):
            x, limit = i * (w + 5), prints[o]["limit"] + 14
            body.append(f'<text x="{x + w / 2:g}" y="9" text-anchor="middle" style="font-size:7px;font-weight:700">{nm_svg(name)}</text>'
                        f'<image x="{x:g}" y="14" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o)}"/>'
                        f'<line x1="{x + 28:g}" x2="{x + w - 2:g}" y1="{limit:g}" y2="{limit:g}" style="stroke:#c0261d;stroke-width:.6;stroke-dasharray:3 2"/>')
        width, height = len(names) * (w + 5) - 5, h + 16
        return (f'<svg class="tb" style="max-width:none" viewBox="-2 -2 {width + 4:g} {height + 4:g}" role="img" aria-label="the pile\'s head: {", ".join(n for _, n in names)}">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{height + 4:g}"/>{"".join(body)}</svg>')

    for key in ("thick", "embed", "bar", "proj", "cover", "up", "room", "out", "fits", "need", "fc", "fy", "compression", "tension"):
        v.put("k." + key, m[key])
    v.put("k.kg", prints["T"]["kg"])
    v.put("A.kg", prints["T"]["kg"])
    v.put("B.kg", prints["T"]["others"])
    v.put("C.fits", m["fits"])
    v.put("C.room", m["room"])
    v.put("D.from", prints["T"]["length"])
    v.put("D.to", prints["S"]["length"])
    v.put("D.less", prints["T"]["main"] - prints["S"]["main"])
    v.put("E.leg", m["leg"])
    v.put("E.times", m["leg"] / m["bar"])

    title = f"المشكلة {nm('#1747')}: أسياخ تخرج من أعلى القاعدة"
    lead = (f'<p>في الحالة {nm("14")} سمك القاعدة {v.show("k.thick")} مم، والأسياخ تدخلها {v.show("k.proj")} مرة القطر، أي {v.show("k.up")} مم. '
            f'فيخرج كل سيخ {v.show("k.out")} مم فوق سطح القاعدة. اللوحة ترسمه هكذا، والجدول يطلبه بهذا الطول، ولا ينبّه RebarX إلى شيء.</p>'
            f'<p>سؤالان: ما درجة التنبيه (A وB)، وماذا يقترح (C وD وE). الرسوم من RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        "<h2>اليوم والخيارات جنبًا إلى جنب</h2>" + beside([("T", "TODAY"), ("S", "C, D"), ("E", "E")]) +
        f'<p class="note">الخط الأحمر المتقطع هو أعلى حد مسموح لطرف السيخ. أضفته أنا للصفحة وليس على اللوحة.</p>'
        "<h2>الحد نفسه محسوم من الكود</h2>"
        f"<p>طرف السيخ يقف تحت سطح القاعدة بغطاء {v.show('k.cover')} مم. هذا ما يطلبه {L(nm('ACI 318-19'))} (الجدول {nm('20.5.1.3.1')}) "
        f"و{L(nm('SBC 304-18'))} (الجدول {nm('20.6.1.3.1')}) لقاعدة تلامس التربة وسيخ قطره {v.show('k.bar')} مم. والأسياخ حتى {nm('16')} مم غطاؤها {nm('40')} مم.</p>"
        f"<p>فالمتاح هنا: {v.show('k.thick')} − {v.show('k.embed')} (دخول رأس الخازوق) − {v.show('k.cover')} = {v.show('k.room')} مم، أي {v.show('k.fits')} مرة القطر. "
        f"ولكي تتسع القاعدة لـ {v.show('k.proj')} مرة القطر يلزم سمك {v.show('k.need')} مم. حديد القاعدة العلوي لا يعرفه RebarX، وقد يقلل المتاح أكثر.</p>"
        "<h2>لماذا لا يكفي تقصير السيخ</h2>"
        f"<p>السيخ يدخل القاعدة ليثبت فيها. مثال: خرسانة {v.show('k.fc')} وحديد {v.show('k.fy')} {L(nm('MPa'))}. طول التثبيت حسب "
        f"{L(nm('ACI 318'))} نحو {v.show('k.compression')} مم في الضغط، فيكفيه المتاح. لكنه في الشد نحو {v.show('k.tension')} مم ({nm('25.4.2.3')} و{nm('25.4.9.2')})، فلا يكفيه. "
        "RebarX لا يعرف هل الخازوق في شد، فالقرار لمصمم المنشأ.</p>")
    words = "They project 1,000 mm above the cut-off (40Ø). The cap has room for 475 mm: 600 thick, less 75 embedment and 50 cover."
    q1 = [
        Option("A", f"تحذير ({L(nm('Warning'))})",
               outcome=(f"<p>التنبيه يظهر في النتائج، واللوحة والجدول ({v.show('A.kg')} كجم) يصدران كما هما. "
                        "الثمن: يمكن لأحد أن يتجاهل التحذير ويصدر لوحة لا تُنفّذ.</p>"),
               drawing=finding("Warning", "P1: main bars come out of the pile cap", words), recommended=True,
               reason=(f"هكذا يعامل RebarX الحالة الشبيهة: القفص الأطول من خازوقه تحذير ({nm('P-05')}). الأطوال محسوبة صح حسب المدخلات، "
                       "وغالبًا الخطأ في سمك القاعدة المكتوب."),
               brief=f"التنبيه يظهر، واللوحة والجدول ({v.show('A.kg')} كجم) يصدران كما هما، مثل القفص الأطول من خازوقه."),
        Option("B", f"خطأ ({L(nm('Error'))})",
               outcome=(f"<p>الأسياخ الرئيسية تخرج من الجدول، فيبقى {v.show('B.kg')} كجم من {v.show('k.kg')}، ولا تصدر {L(nm('Sheet 2'))} حتى يُصلح المدخل. "
                        "لا تخرج لوحة خطأ أبدًا، لكن من لم يصله سمك القاعدة النهائي يتوقف عمله.</p>"),
               drawing=finding("Error", "P1: main bars come out of the pile cap", words + " Sheet 2 is not made until this is fixed."),
               brief=f"لا لوحة حتى الإصلاح، والجدول بلا الأسياخ الرئيسية: {v.show('B.kg')} كجم من {v.show('k.kg')}."),
    ]
    q2 = [
        Option("C", "يقول أطول دخول ممكن، والقرار للمهندس",
               outcome=(f"<p>التنبيه يكتب أن المتاح {v.show('C.fits')} مرة القطر ({v.show('C.room')} مم)، وأن استخدامه يحتاج موافقة المصمم على التثبيت، أو تُزاد القاعدة. "
                        f"إذا كتب المهندس {nm('19')} في {L(nm('Settings'))} صارت اللوحة كما في الرسم.</p>"),
               drawing=finding("Suggestion", "Bar projection: 19Ø is the most that fits.", "Use it only if the designer confirms the anchorage, or use a thicker cap.")
               + shot("S", "بعد أن يختار المهندس المتاح"), recommended=True,
               reason="يعطي الرقم الجاهز، ولا يغيّر التثبيت دون علم أحد.",
               brief=f"يكتب المتاح: {v.show('C.fits')} مرة القطر ({v.show('C.room')} مم)، بشرط موافقة المصمم على التثبيت."),
        Option("D", "تقصير السيخ تلقائيًا",
               outcome=(f"<p>طول السيخ ينزل من {v.show('D.from')} إلى {v.show('D.to')} مم، والحديد يقل {v.show('D.less')} كجم. الرسم نفسه كما في C. "
                        "لكن التثبيت قلّ إلى أقل من النصف دون قرار من المصمم.</p>"),
               drawing=shot("S", "اللوحة مباشرة، بلا تغيير من المهندس"),
               brief=f"السيخ من {v.show('D.from')} إلى {v.show('D.to')} مم تلقائيًا، والتثبيت يقل دون قرار من المصمم."),
        Option("E", "المتاح الآن، والسيخ المثني لاحقًا",
               outcome=(f"<p>كل ما في C، ثم يُبنى سيخ بطرف مثني داخل القاعدة: رجل {v.show('E.leg')} مم ({v.show('E.times')} مرة القطر، {L(nm('ACI 318'))} الجدول {nm('25.3.1')}). "
                        "المثني يثبت في سمك أقل. لكنه شكل جديد في الرسم والجدول والوصلات، والثني يعيق صب الخازوق إذا نُفّذ قبله.</p>"),
               drawing=shot("E", "شكل مقترح، لا يرسمه RebarX اليوم"),
               brief=f"مثل C الآن، ثم شكل جديد برجل {v.show('E.leg')} مم داخل القاعدة. عمل أكبر."),
    ]
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>ACI 318-19 (the bilingual copy), 20.5.1.3.1 and Table 20.5.1.3.1; 13.2.8 (development in pile caps); 18.13.6.2 (SDC C to F: pile bars embedded a development length in the cap).</cite></li>"
            "<li><cite>SBC 304-CR-18, 20.6.1.3.1 and Table 20.6.1.3.1 (your library). It carries the same covers. The 2024 edition was not checked: its text could not be read by search.</cite></li>"
            "<li><cite>ACI CODE-318-25 (SI), 25.3.1, 25.4.2.3, 25.4.9.2. The anchorage example takes every factor as 1.0.</cite></li>"
            "<li><cite>#1747 (the finding), case 14 of docs/rebarx/cases (PR #1753), #923 (first seen).</cite></li>"
            f"<li><cite>The prints: RebarX at main {MAIN}. E is a patched copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("level", "ما درجة التنبيه؟", q1), ("suggest", "ماذا يقترح التنبيه؟", q2)], tail
