"""Builds index.html from template.html and the published lists, saved as TSV by survey (see README).
Usage: python -I -X utf8 build.py <folder of tsv files>. Every count is computed here, none is typed."""
import collections, html, pathlib, sys
SRC, HERE = pathlib.Path(sys.argv[1]), pathlib.Path(__file__).parent


def load(name):
    lines = [l for l in (SRC / f"{name}.tsv").read_bytes().decode("utf8").replace("\r\n", "\n").split("\n")]
    head = [c.strip() for c in lines[0].split("\t")]
    rows = [collections.defaultdict(str, zip(head, l.split("\t"))) for l in lines[1:] if l.strip()]
    return head, [r for r in rows if any(v.strip() for v in r.values())]


n = lambda name: len(load(name)[1])
diesel, sika = load("SRC_Diesel")[1], load("mbiLab_EG_SIKA_PRICES")[1]
sa = load("Agent_Saudi_Contractors_Authority_Price_Database")[1]
bit = load("SRC_Bitumen")[1]
aramco, gpp = load("mbiLab_SA_Aramco")[1], load("mbiLab_GPP_ENERGY")[1]
fx = load("mbiLab_EXCHANGE_RATES")[1]
ratex = {t: n("SRC_RATEX_" + t) for t in ("UNITS", "UNIT_CONVERSIONS", "CURRENCIES", "LOCATIONS", "PARAMETERS",
         "RESOURCES", "RESOURCE_PRICES", "ASSEMBLIES", "ASSEMBLY_COMPONENTS", "COST_INDICES")}
main_sa = max((r["effective_date"], r["current_price"]) for r in diesel if r["CountryKey"] == "SAU")
old_sa = [next(r["price"] for r in aramco if r["product_name"] == "Diesel"),
          next(r["effective_price"] for r in gpp if r["product_name"] == "DIESEL" and "saudi" in r["country"].lower())]
assert main_sa == ("2027-01-01", "2.21") and old_sa == ["1.79", "1.79"], (main_sa, old_sa)
products = len({r["Product_ID"] for r in sa})
months = sorted({(int(r["Report_Year"]), int(r["Report_Month_No"])) for r in sa})
assert months[0] == (2026, 1) and months[-1] == (2026, 6) and len(sa) == products * len(months)
assert all(ratex[t] == 0 for t in ("PARAMETERS", "RESOURCES", "RESOURCE_PRICES", "ASSEMBLIES", "ASSEMBLY_COMPONENTS", "COST_INDICES"))
assert {r["RATE_DATE"] for r in fx} == {"2026-12-17"} and not any("EGP" in (r["FROM_CCY"], r["TO_CCY"]) for r in fx)
assert {r["last_confirmed_on"] for r in sika} == {"2026-08-03"}
assert len(bit) == 98, len(bit)
emulsion = sum("mulsion" in r["Hydrocarbon"] + r["Category"] and bool(r["current_price"].strip()) for r in bit)
assert emulsion == 0

have = [  # what the ribbon holds, rows, newest figure, good for
    ("أسعار الديزل", len(diesel), "1 يناير 2027", "168 دولة. السعودية 2.21 ريال", 1),
    ("خامات السعودية", len(sa), "يونيو 2026", f"{products} خامة في {len(months)} شهور، فيها أسمنت ورمل وخرسانة وحديد", 1),
    ("سيكا مصر", len(sika), "3 أغسطس 2026", "كيماويات بناء، من غير ضريبة", 1),
    ("وقود وطاقة عالمي", len(gpp), "22 يوليو 2026", "لسه كاتب ديزل السعودية 1.79", 1),
    ("وقود أرامكو", len(aramco), "25 يوليو 2026", "لسه كاتب ديزل السعودية 1.79", 1),
    ("أسلاك مصر", 18, "8 يوليو 2026", "سلك المباني", 1),
    ("البيتومين", len(bit), "أبريل 2024", "3 صفوف بس بتوصل Excel، ومفيش سعر مستحلب", 1),
    ("بنود كباري مصر", 159, "أكتوبر 2025", "سعر البند كامل، مش تحليله", 1),
    ("موردين ومصانع مصر", n("SRC_EG_Suppliers_Companies") + n("SRC_EG_Factories"), "من غير تاريخ", "أسماء وعناوين، من غير أسعار", 1),
    ("الوحدات والعملات والأماكن", ratex["UNITS"] + ratex["UNIT_CONVERSIONS"] + ratex["CURRENCIES"] + ratex["LOCATIONS"], "ديسمبر 2026", "جاهزة بس مقفولة", 0),
    ("أسعار الصرف", len(fx), "17 ديسمبر 2026", "5 عملات خليجية ثابتة، ومفيش الجنيه. مقفولة", 0),
    ("جداول تحليل السعر", 0, "—", "6 جداول فاضية ومقفولة", 0),
    ("عمالة", 0, "—", "مفيش ولا رقم", 0),
    ("معدات", 0, "—", "مفيش ولا رقم", 0)]
assert sum(1 for r in load("SRC_lv_wires")[1] if r["Source"].strip()) == 18
assert sum(1 for r in load("SRC_EG_GARB_BOQ")[1] if r["Division"].strip()) == 159

need = [  # name, tables, key, example, who, how often, missing
    ("الخامات وأسعارها", "T_RESOURCES + T_RESOURCE_PRICES", "كود الخامة + المكان + التاريخ",
     "MAT-CEMENT · القاهرة · 200 جنيه · شيكارة 50 كجم · من غير ضريبة · المصدر والتاريخ", "mbi-lab", "كل شهر", "مصر: الرمل والدهان. الأسمنت موجود عند mbi-lab ولسه متنشرش"),
    ("أنواع المعدات", "T_EQUIPMENT_MODELS (جديد)", "الشركة + الموديل + النسخة + السوق",
     "Caterpillar · 426 · 66.4 كيلووات · 8,425 كجم · جردل 1.05 م³ · تانك 160 لتر", "mbi-lab، أول مصدر Caterpillar", "كل 3 شهور", "كله. نبدأ باللودر الحفار"),
    ("تكلفة المعدة", "T_RESOURCES + T_RESOURCE_PRICES", "كود المعدة + المكان + التاريخ",
     "EQP-BACKHOE · القاهرة · 4,000 جنيه في اليوم · 8 لتر في الساعة", "محتاج قرارك (سؤال 3)", "كل شهر", "كله: الإيجار واستهلاك الوقود"),
    ("العمالة", "T_RESOURCES + T_RESOURCE_PRICES", "كود الحرفة + المكان + التاريخ",
     "LAB-PAINTER · القاهرة · 600 جنيه في اليوم", "إنت (سؤال 2)", "كل 3 شهور", "كله. مفيش مصدر عام بينشره"),
    ("الأطقم والإنتاجية والهالك", "T_ASSEMBLIES + T_ASSEMBLY_COMPONENTS", "البند + الطريقة + رقم السطر",
     "بياض م² · طقم: مبيض + مساعد · 20 م² في اليوم · هالك 5٪", "إحنا نكتب، وإنت تصحح", "لما يتغير الشغل", "كله. المصادر المنشورة مش مقاسة في مصر"),
    ("الوحدات والتحويلات", "T_UNITS + T_UNIT_CONVERSIONS", "كود الوحدة", "M3 · متر مكعب · م3", "موجود", "نادر", "يتفتح"),
    ("الأماكن", "T_LOCATIONS", "كود المكان", "EGCAI · القاهرة · تابعة لمصر", "إحنا", "نادر", "القاهرة ومحافظتها، ويتفتح"),
    ("العملات وأسعار الصرف", "T_CURRENCIES + T_EXCHANGE_RATES", "اليوم + من عملة + إلى عملة", "1 يناير 2027 · دولار ← جنيه · 50.00 · البنك المركزي", "mbi-lab", "كل يوم", "الجنيه وكل العملات غير الثابتة، ويتفتح"),
    ("الموردين", "T_SUPPLIER + T_Factory", "رقم المنشأة", "شركة مثال · القاهرة · مواد بناء", "موجود", "كل سنة", "ملوش تاريخ ولا كود ثابت. مش لازم لأول سعر")]
e = html.escape
top = max(r[1] for r in have)
bars = "".join(f'<tr class="{"on" if a else "off"}"><td>{e(a_)}</td><td class="num">{r:,}</td><td>{e(d)}</td><td>{e(g)}</td></tr>' for a_, r, d, g, a in have)
cards = "".join(f'<article><h3>{e(a)}</h3><p class="t"><bdi>{e(t)}</bdi></p><dl><dt>كل صف</dt><dd>{e(k)}</dd><dt>مثال</dt><dd class="ex">{e(x)}</dd>'
                f'<dt>مين يملاه</dt><dd>{e(w)}</dd><dt>بيتغير</dt><dd>{e(o)}</dd><dt>الناقص</dt><dd><b>{e(m)}</b></dd></dl></article>' for a, t, k, x, w, o, m in need)
page = (HERE / "template.html").read_text("utf8")
for k, v in {"HAVE": bars, "NEED": cards, "PRODUCTS": str(products)}.items():
    assert "{{" + k + "}}" in page, k
    page = page.replace("{{" + k + "}}", v)
assert "{{" not in page
(HERE / "index.html").write_text(page, "utf8", newline="\n")
print("ok", len(page), {a: r for a, r, *_ in have})
