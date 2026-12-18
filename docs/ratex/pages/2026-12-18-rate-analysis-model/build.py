"""Builds index.html: RateX's tables, version 3 (#679, 2026-12-18).

Version 3 answers the owner's «صلح المشاكل وشوف هل يمكن نقلص قليلا عدد الجداول ام لا» and the
quick-price question: 14 tables instead of 19, every problem of the critique fixed inside them,
and a quick price that needs only the item and the country (the project is the advanced stage).

Every figure on the page is computed here from the example rows below and checked by an assert,
so the page can never show a sum its own rows do not give. The prices are examples, not market
prices; the page says so beside them.

Rounding policy (fix 13): each line to 2 places; the direct cost is the sum of the rounded lines;
each markup amount to 2 places on the running subtotal; the rate is the sum of those parts.

Run: python -I -X utf8 build.py   (writes index.html beside this file)
"""
import json
import pathlib

HERE = pathlib.Path(__file__).parent

# The 14 tables of version 3. A line may only cite these.
TABLES = ["T_UNITS", "T_UNIT_CONVERSIONS", "T_CURRENCIES", "T_EXCHANGE_RATES", "T_LOCATIONS",
          "T_CLASSIFICATION_CODES", "T_CLASSIFICATION_ASSIGNMENTS", "T_RESOURCES", "T_RESOURCE_PRICES", "T_LANDED_COST_CHARGES",
          "T_COST_INDICES", "T_ASSEMBLIES", "T_ASSEMBLY_COMPONENTS", "T_PARAMETERS"]
assert len(set(TABLES)) == 14


def r2(x):
    return round(x + 1e-9, 2)


def line(kind, label, calc, value, tables, tag=None):
    assert set(tables) <= set(TABLES), tables
    d = {"kind": kind, "label": label, "calc": calc, "value": r2(value), "tables": tables}
    if tag:
        d["tag"] = tag
    return d


def priced(name, lines, markups, usd_per=None):
    direct = r2(sum(l["value"] for l in lines))
    running, amounts = direct, []
    for label, pct in markups:
        amount = r2(running * pct)
        amounts.append([label, pct, amount])
        running = r2(running + amount)
    shares = {}
    for l in lines:
        shares[l["kind"]] = shares.get(l["kind"], 0) + l["value"]
    v = {"name": name, "lines": lines, "direct": direct, "markups": amounts, "total": running,
         "shares": {k: round(s / direct * 100, 1) for k, s in shares.items()}}
    if usd_per:
        v["usd"] = r2(running / usd_per)
    return v


MARKUPS = [("مصاريف عمومية 10٪", 0.10), ("ربح 10٪", 0.10)]          # T_PARAMETERS, country defaults
MARKUPS_RISK = [("مصاريف عمومية 10٪", 0.10), ("مخاطر المشروع 3٪", 0.03), ("ربح 10٪", 0.10)]
USD_SAR = 3.75

# ------------------------------------------------------------ rate build-ups (fix 7)
fixer_rows = [("الأجر الأساسي", "شهرياً", 2200), ("السكن", "شهرياً", 400), ("المواصلات", "شهرياً", 150),
              ("الإعاشة", "شهرياً", 300), ("التأمينات الاجتماعية", "2٪ من الأساسي", 0.02 * 2200),
              ("رسوم الإقامة ورخصة العمل", "شهرياً", 800), ("التأمين الطبي", "شهرياً", 100),
              ("مخصص الإجازة والتذاكر ونهاية الخدمة", "15٪ من الأساسي", 0.15 * 2200)]
fixer_month = r2(sum(v for _, _, v in fixer_rows))
fixer_day = r2(fixer_month / 26)                      # T_PARAMETERS: working days a month, Saudi Arabia
assert fixer_month == 4324.00 and fixer_day == 166.31

price, life, salvage, interest, hours_year = 1_200_000, 10_000, 0.20, 0.08, 1_000
dep = price * (1 - salvage) / life
fin = interest * price * (1 + salvage) / 2 / hours_year
rep = 0.5 * dep
paver_hour = r2(dep + fin + rep)
assert (r2(dep), r2(fin), r2(rep), paver_hour, r2(paver_hour * 8)) == (96.00, 57.60, 48.00, 201.60, 1612.80)

buildups = [
    {"title": "حداد مسلح، السعودية: سعر اليوم من مكوناته", "ccy": "SAR",
     "rows": [[a, b, r2(c)] for a, b, c in fixer_rows],
     "sum": ["الشهر", fixer_month], "result": ["اليوم = الشهر ÷ 26 يوم عمل (من T_PARAMETERS)", fixer_day],
     "note": "السعر السريع في المثال الخامس يقرأ الحداد من هذا التحليل المعدل. تتغير رسوم أو تأمينات، فيتغير كل سعر يستخدم الحداد."},
    {"title": "فرادة أسفلت مملوكة، السعودية: تكلفة الساعة دون الوقود والمشغل", "ccy": "SAR",
     "rows": [["الإهلاك", "1,200,000 × (1 − 20٪ قيمة متبقية) ÷ 10,000 ساعة عمر", r2(dep)],
              ["الفائدة والتأمين والضرائب", "8٪ سنوياً × متوسط القيمة 720,000 ÷ 1,000 ساعة في السنة", r2(fin)],
              ["الإصلاحات", "50٪ من الإهلاك", r2(rep)]],
     "sum": ["الساعة", paver_hour], "result": ["اليوم = الساعة × 8 ساعات (من T_PARAMETERS)", r2(paver_hour * 8)],
     "note": "طريقة USACE EP 1110-1-8 المنشورة للعامة، مبسطة. الوقود يُحسب في الطاقم من سعر الديزل، والمشغل عامل في الطاقم. مثال الأسفلت يستأجر الفرادة بـ 3,200 في اليوم، وهو يشمل ربح المؤجر والمشغل ووقت التوقف؛ والشركة المالكة تضع هذا التحليل في طبقتها."},
]

examples = []

# ------------------------------------------------------------ 1. easy: paint, Egypt
paint = line("MATERIAL", "دهان بلاستيك", "0.1 لتر/م² للوجه × 2 وجه × 120 للتر (جردل 18 لتر = 2,160) × 1.05 هالك",
             0.1 * 2 * 120 * 1.05, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_UNIT_CONVERSIONS"])
painters = line("LABOR", "طاقم الدهان", "(نقاش 500 من طبقة شركتك + مساعد 350) ÷ 60 م²/يوم", (500 + 350) / 60,
                ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"], "طبقة الشركة")
paint_q = priced("—", [paint, painters], MARKUPS)
assert paint_q["direct"] == 39.37 and paint_q["total"] == 47.64, paint_q
examples.append({
    "id": "paint", "level": "سهل", "tab": "دهان", "unit": "م²", "ccy": "EGP",
    "title": "دهان بلاستيك داخلي وجهين، للمتر المربع", "codes": {"OWNER": "RX-09-910", "MASTERFORMAT": "09 91 00"},
    "why": "مادة واحدة وطاقم واحد.",
    "includes": "الدهان وجهين والعمالة", "excludes": "المعجنة والصنفرة (بند مستقل)",
    "modes": {
        "quick": {"context": "مصر · القاهرة (المدينة المرجعية)", "variants": [paint_q],
                  "notes": ["المكان: القاهرة، المدينة المرجعية لمصر.", "التاريخ اليوم، والطريقة الافتراضية.",
                            "النقاش من طبقة شركتك (500 بدل 550 في المكتبة): أسعار الشركة ليست معلومات مشروع، فتُطبَّق في السعر السريع.",
                            "مصاريف 10٪ وربح 10٪ من افتراضات مصر."]},
        "project": {"context": "مشروع: شقة في القاهرة", "variants": [paint_q],
                    "notes": ["لا شيء في هذا البند يتغير بالمشروع: السعر السريع هو سعر المشروع.",
                              "أغلب البنود السهلة كذلك، فيكفيها السعر السريع."]}}})

# ------------------------------------------------------------ 2. medium: plastering, Egypt
cement = line("MATERIAL", "أسمنت", "8 كجم × (210 ÷ 50 كجم) × 1.05 هالك", 8 * 210 / 50 * 1.05,
              ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_UNIT_CONVERSIONS"])
sand = line("MATERIAL", "رمل", "0.025 م³ × 400 × 1.10 هالك", 0.025 * 400 * 1.10, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"])
plaster_q = priced("—", [cement, sand,
    line("LABOR", "طاقم المحارة: عمالة", "(600 + 350) ÷ 20 م²/يوم", 950 / 20, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"]),
    line("EQUIPMENT", "طاقم المحارة: خلاطة", "200 ÷ 20 م²/يوم", 200 / 20, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"])], MARKUPS)
plaster_p = priced("—", [cement, sand,
    line("LABOR", "طاقم المحارة: عمالة", "(600 + 350) ÷ (20 × 0.80 ارتفاع فوق 3 م = 16 م²/يوم)", 950 / 16,
         ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_PARAMETERS"], "المشروع"),
    line("EQUIPMENT", "طاقم المحارة: خلاطة", "200 ÷ 16 م²/يوم", 200 / 16,
         ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_PARAMETERS"], "المشروع")], MARKUPS)
assert plaster_q["direct"] == 103.78 and plaster_q["total"] == 125.58, plaster_q
assert plaster_p["direct"] == 118.16 and plaster_p["total"] == 142.98, plaster_p
examples.append({
    "id": "plaster", "level": "متوسط", "tab": "محارة", "unit": "م²", "ccy": "EGP",
    "title": "محارة داخلية للحوائط، للمتر المربع", "codes": {"OWNER": "RX-09-020", "MASTERFORMAT": "09 20 00"},
    "why": "مادتان، طاقم فيه معدة، وإنتاجية تتغير بالظروف.",
    "includes": "المونة والعمالة والخلاطة", "excludes": "السقالات وزوايا الحماية",
    "modes": {
        "quick": {"context": "مصر · القاهرة", "variants": [plaster_q],
                  "notes": ["المكان: القاهرة.", "ظروف عادية: الإنتاجية 20 م²/يوم كما في سطر التحليل.",
                            "مصاريف 10٪ وربح 10٪ من افتراضات مصر."]},
        "project": {"context": "مشروع: مبنى إداري، حوائط بارتفاع 4 م", "variants": [plaster_p],
                    "notes": ["حوائط فوق 3 م: معامل 0.80 على إنتاجية المحارة، صف في T_PARAMETERS ينطبق على حرفة المحارة.",
                              "لو اجتمع ظرفان يُضرب المعاملان، فلا صف لكل تركيبة."]}}})

# ------------------------------------------------------------ 3. hard: asphalt wearing course, Saudi Arabia
hma_t = 0.05 * 2.35 * 1.03
fuel_day = 40 * 8 * 1.66


def asphalt(output, haul_km, tag):
    cycle = 0.5 + 2 * haul_km / 40
    per_t = 180 * cycle / 20
    t = tag or None
    return [
        line("MATERIAL", "خلطة أسفلتية", "0.05 م × 2.35 طن/م³ × 1.03 = 0.121 طن × 230 × (102 ÷ 100 مؤشر)", hma_t * 230 * 1.02,
             ["T_UNIT_CONVERSIONS", "T_RESOURCE_PRICES", "T_COST_INDICES"], "مؤشر"),
        line("MATERIAL", "طبقة لاصقة", "0.5 لتر × 1.0 كجم/لتر × 2.00 للكجم (رابط لجدول البيتومين في mbi-lab)", 0.5 * 1.0 * 2.0,
             ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"]),
        line("LABOR", "طاقم الرصف: عمالة", f"(450 + 6 × 150) ÷ {output:,.0f} م²/يوم", 1350 / output,
             ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"] + (["T_PARAMETERS"] if t else []), t),
        line("EQUIPMENT", "فرادة + هراسان", f"(3,200 + 1,400 + 1,300) ÷ {output:,.0f}", 5900 / output,
             ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"] + (["T_PARAMETERS"] if t else []), t),
        line("EQUIPMENT", "وقود المعدات", f"40 لتر/س × 8 س × 1.66 (رابط لجدول الديزل) ÷ {output:,.0f}", fuel_day / output,
             ["T_RESOURCES", "T_RESOURCE_PRICES", "T_PARAMETERS"], t),
        line("SUBCONTRACT", "نقل الخلطة",
             f"دورة الشاحنة 0.5 + 2 × {haul_km} كم ÷ 40 كم/س = {cycle:g} س × 180 ÷ 20 طن = {per_t:.2f} للطن × 0.121 طن",
             hma_t * per_t, ["T_ASSEMBLY_COMPONENTS", "T_PARAMETERS"], tag or "افتراضي الدولة"),
    ]


asphalt_q = priced("—", asphalt(4000, 20, None), MARKUPS, USD_SAR)
asphalt_p = priced("—", asphalt(3400, 35, "المشروع"), MARKUPS, USD_SAR)
assert asphalt_q["direct"] == 32.97 and asphalt_q["total"] == 39.90 and asphalt_q["usd"] == 10.64, asphalt_q
assert asphalt_p["direct"] == 34.14 and asphalt_p["total"] == 41.31 and asphalt_p["usd"] == 11.02, asphalt_p
examples.append({
    "id": "road", "level": "صعب", "tab": "أسفلت طرق", "unit": "م²", "ccy": "SAR",
    "title": "طبقة سطحية أسفلتية سمك 5 سم، للمتر المربع", "codes": {"OWNER": "RX-32-121", "MASTERFORMAT": "32 12 16"},
    "why": "تحويل بالكثافة، روابط mbi-lab، وقود محسوب، مؤشر، ونقل بمعادلة المسافة.",
    "includes": "الخلطة والطبقة اللاصقة والفرد والدمك والنقل", "excludes": "طبقة الأساس",
    "modes": {
        "quick": {"context": "السعودية · الرياض", "variants": [asphalt_q],
                  "notes": ["المكان: الرياض، المدينة المرجعية للسعودية.",
                            "بُعد المصنع 20 كم افتراضي السعودية؛ سرعة الشاحنة 40 كم/س، والتحميل والتفريغ 0.5 س.",
                            "ظروف عادية: لا معامل صيف.", "سعر الخلطة من 2026-06 رُفع بآخر مؤشر (102).",
                            "مصاريف 10٪ وربح 10٪ من افتراضات السعودية."]},
        "project": {"context": "مشروع: طريق خدمة، تنفيذ في الصيف", "variants": [asphalt_p],
                    "notes": ["بُعد المصنع 35 كم: نفس المعادلة بقيمة المشروع.",
                              "تنفيذ في الصيف: إنتاجية الأعمال الخارجية × 0.85 لمنع العمل وقت الظهيرة (4,000 ← 3,400 م²/يوم)."]}}})

# ------------------------------------------------------------ 4. hard: RC columns, Egypt, two methods
mix = 350 * 210 / 50 + 0.4 * 400 + 0.8 * 600 + 0.18 * 30
assert r2(mix) == 2115.40
inland = 900                                          # T_LANDED_COST_CHARGES: inland, Cairo to Aswan, per tonne
steel = line("LABOR", "طاقم الحدادة", "0.15 طن ÷ 1 طن/يوم × (700 + 350)", 0.15 * 1050, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"])


def columns(site):
    tag = "نقل داخلي" if site else None
    rebar = line("MATERIAL", "حديد تسليح",
                 "0.15 طن × (40,000 القاهرة + 900 نقل إلى أسوان) × 1.03 هالك" if site else "0.15 طن × 40,000 × 1.03 هالك",
                 0.15 * (40000 + (inland if site else 0)) * 1.03,
                 ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"] + (["T_LANDED_COST_CHARGES"] if site else []), tag)
    mix_here = mix + (0.35 * inland if site else 0)
    site_mix = priced("خلط بالموقع", [
        line("MATERIAL", "خلطة C30 (تحليل فرعي MIX-C30)",
             "2,115.40 + نقل الأسمنت 0.35 طن × 900 = 2,430.40 × 1.05 هالك" if site else "1.00 م³ × 2,115.40 × 1.05 هالك",
             mix_here * 1.05, ["T_ASSEMBLIES", "T_ASSEMBLY_COMPONENTS"] + (["T_LANDED_COST_CHARGES"] if site else []), tag),
        rebar,
        line("LABOR", "طاقم الصب: عمالة", "(900 + 6 × 350) ÷ 12 م³/يوم", 3000 / 12, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"]),
        line("EQUIPMENT", "خلاطة 0.5 م³ + هزاز", "(600 + 150) ÷ 12 م³/يوم", 750 / 12, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"]),
        steel], MARKUPS)
    ready = priced("خرسانة جاهزة", [
        line("MATERIAL", "خرسانة جاهزة C30",
             "1.00 م³ × 2,050 (سعر أسوان يغلب سعر القاهرة) × 1.03 هالك" if site else "1.00 م³ × 1,900 × 1.03 هالك",
             (2050 if site else 1900) * 1.03, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_LOCATIONS"],
             "سعر المدينة" if site else None),
        rebar,
        line("LABOR", "طاقم الصب: عمالة", "(900 + 4 × 350) ÷ 20 م³/يوم", 2300 / 20, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"]),
        line("EQUIPMENT", "هزاز", "150 ÷ 20 م³/يوم", 150 / 20, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"]),
        steel], MARKUPS)
    return [site_mix, ready]


cq, cp = columns(False), columns(True)
assert (cq[0]["direct"], cq[0]["total"], cq[1]["direct"], cq[1]["total"]) == (8871.17, 10734.12, 8417.00, 10184.57), cq
assert (cp[0]["direct"], cp[0]["total"], cp[1]["direct"], cp[1]["total"]) == (9340.97, 11302.58, 8710.55, 10539.77), cp
examples.append({
    "id": "columns", "level": "صعب", "tab": "خرسانة أعمدة", "unit": "م³", "ccy": "EGP",
    "title": "خرسانة مسلحة C30 للأعمدة، للمتر المكعب", "codes": {"OWNER": "RX-03-310", "MASTERFORMAT": "03 30 00"},
    "why": "تحليل فرعي، طاقمان، وطريقتا تنفيذ؛ والموقع يغيّر النقل والأسعار.",
    "includes": "الخرسانة والحديد والصب والهز", "excludes": "الشدة الخشبية (بند مستقل)",
    "modes": {
        "quick": {"context": "مصر · القاهرة", "variants": cq,
                  "notes": ["المكان: القاهرة.", "الطريقة الافتراضية: خلط بالموقع، والجاهزة معروضة للمقارنة.",
                            "الخلطة MIX-C30 تحليل فرعي: 350 كجم أسمنت + 0.4 م³ رمل + 0.8 م³ سن + 0.18 م³ مياه = 2,115.40 للمتر، تُعرّف مرة لكل بنود الخرسانة.",
                            "مصاريف 10٪ وربح 10٪."]},
        "project": {"context": "مشروع: عمارة في أسوان", "variants": cp,
                    "notes": ["الموقع أسوان. الحديد والأسمنت موردان «مشحونان» سعرهما في القاهرة، فيُضاف النقل الداخلي 900 جنيه/طن من T_LANDED_COST_CHARGES.",
                              "الرمل والسن والمياه موارد «محلية»: لا نقل.",
                              "الخرسانة الجاهزة لها سعر في أسوان (2,050)، فيغلب سعر القاهرة لأن المدينة أدق من الدولة."]}}})

# ------------------------------------------------------------ 5. complex: RC slab, Riyadh
cny_sar = 0.52
fob = 3800 * cny_sar
freight = 80 * USD_SAR
insurance = r2(0.005 * (fob + freight))
cif = r2(fob + freight + insurance)
duty = r2(0.05 * cif)
landed = r2(cif + duty + 40 + 60)
assert (fob, freight, insurance, cif, duty, landed) == (1976.00, 300.00, 11.38, 2287.38, 114.37, 2501.75)

rmx_sa = line("MATERIAL", "خرسانة جاهزة C30", "1.00 م³ × 280 × (102 ÷ 100 مؤشر) × 1.05 فاقد المضخة", 280 * 1.02 * 1.05,
              ["T_RESOURCE_PRICES", "T_COST_INDICES"], "مؤشر")
pump = line("EQUIPMENT", "مضخة خرسانة (بالساعة)", "350 للساعة ÷ 25 م³/ساعة", 350 / 25, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"])
pour = line("LABOR", "طاقم الصب", "(450 + 4 × 150) ÷ 40 م³/يوم", 1050 / 40, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"])
slab_q = priced("—", [
    line("MATERIAL", "حديد تسليح محلي", "0.130 طن × 2,600 (المكتبة، السعودية) × 1.03 هالك", 0.130 * 2600 * 1.03,
         ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"]),
    rmx_sa, pump, pour,
    line("LABOR", "طاقم الحدادة", f"0.130 طن ÷ 3 طن/يوم × (2 × {fixer_day:.2f} من التحليل المعدل)", 0.130 / 3 * 2 * fixer_day,
         ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_ASSEMBLIES"], "تحليل معدل")], MARKUPS, USD_SAR)
slab_p = priced("—", [
    line("MATERIAL", "حديد تسليح مستورد من الصين",
         f"0.130 طن × {landed:,.2f} على الموقع × 1.03 هالك", 0.130 * landed * 1.03,
         ["T_RESOURCE_PRICES", "T_EXCHANGE_RATES", "T_LANDED_COST_CHARGES"], "المشروع"),
    rmx_sa, pump, pour,
    line("LABOR", "طاقم حدادة دولي (يومية بالدولار)", "0.130 طن ÷ 3 طن/يوم × (2 × 60$ × 3.75)", 0.130 / 3 * 120 * USD_SAR,
         ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_EXCHANGE_RATES"], "المشروع")], MARKUPS_RISK, USD_SAR)
assert slab_q["direct"] == 702.68 and slab_q["total"] == 850.25 and slab_q["usd"] == 226.73, slab_q
assert slab_p["direct"] == 694.61 and slab_p["total"] == 865.69 and slab_p["usd"] == 230.85, slab_p
landed_steps = [["سعر المورد", "3,800 يوان × 0.52", fob], ["شحن بحري الصين ← الدمام", "80$ × 3.75", freight],
                ["تأمين بحري", "0.5٪ × (السعر + الشحن)", insurance], ["قيمة CIF", "", cif],
                ["جمارك", "5٪ × CIF", duty], ["ميناء وتخليص", "للطن", 40.00], ["نقل الدمام ← الرياض", "للطن", 60.00],
                ["على الموقع", "ضريبة الاستيراد 15٪ مستردة للمقاول المسجل، فليست تكلفة", landed]]
examples.append({
    "id": "slab", "level": "معقد", "tab": "سقف بحديد مستورد", "unit": "م³", "ccy": "SAR",
    "title": "خرسانة مسلحة C30 للأسقف، الرياض", "codes": {"OWNER": "RX-03-312", "MASTERFORMAT": "03 30 00"},
    "why": "ثلاث عملات، رسوم استيراد كاملة، مضخة بالساعة، مؤشر، تحليل معدل للعمالة، ومخاطر مشروع.",
    "includes": "الخرسانة والحديد والضخ والصب", "excludes": "الشدة",
    "landed": landed_steps,
    "modes": {
        "quick": {"context": "السعودية · الرياض", "variants": [slab_q],
                  "notes": ["المكان: الرياض.", "حديد محلي من المكتبة: 2,600 ريال/طن.",
                            f"الحداد من التحليل المعدل في أسفل الصفحة: {fixer_day:.2f} ريال/يوم.",
                            "الخرسانة الجاهزة سعرها من 2026-06 رُفع بالمؤشر (102).", "مصاريف 10٪ وربح 10٪؛ لا مخاطر."]},
        "project": {"context": "مشروع: برج سكني في الرياض", "variants": [slab_p],
                    "notes": ["عرض مورد لهذا العطاء (طبقة المشروع): حديد صيني 3,800 يوان/طن، فيغلب سعر المكتبة.",
                              "منشأ الحديد الصين ≠ السعودية، فتُضاف رسوم الاستيراد من T_LANDED_COST_CHARGES، مفصلة تحت الجدول.",
                              "طاقم حدادة دولي بالدولار (طبقة المشروع).", "مخاطر المشروع 3٪ بين المصاريف والربح."]}}})

for e in examples:
    for mode in e["modes"].values():
        for v in mode["variants"]:
            assert v["total"] == r2(v["direct"] + sum(m[2] for m in v["markups"])), v

data = {"examples": examples, "buildups": buildups, "tables": TABLES}
html = (HERE / "template.html").read_text(encoding="utf-8")
assert html.count("/*DATA*/null") == 1
html = html.replace("/*DATA*/null", json.dumps(data, ensure_ascii=False))
(HERE / "index.html").write_text(html, encoding="utf-8", newline="\n")
print("index.html written:", [(e["id"], {m: [(v["direct"], v["total"]) for v in e["modes"][m]["variants"]]
                                        for m in e["modes"]}) for e in examples])
