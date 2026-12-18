"""Builds index.html: RateX's tables, version 3 (#679, 2026-12-18).

Version 3 answers the owner's «صلح المشاكل وشوف هل يمكن نقلص قليلا عدد الجداول ام لا» and the
quick-price question: 14 tables instead of 19, every problem of the critique fixed inside them,
and a quick price that needs only the item and the country (the project is the advanced stage).

Every figure on the page is computed here from the example rows below and checked by an assert,
so the page can never show a sum its own rows do not give. The prices are examples, not market
prices; the page says so beside them.

Rounding policy (fix 13): each line to 2 places; the direct cost is the sum of the rounded lines;
each markup amount to 2 places on the running subtotal; the rate is the sum of those parts.

Step 1 (2026-12-18, the owner's «Start step 1») adds the columns of the six tables the quick price
reads, and the five examples' rows as they will sit in the sheet. A small pricer reads nothing but
those rows, and the asserts prove it gives every example's quick price, line by line, and reads
exactly the tables the example's lines cite.

Run: python -I -X utf8 build.py   (writes index.html beside this file)
"""
import ast
import json
import operator
import pathlib
import re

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
             0.1 * 2 * 120 * 1.05, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"])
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
              ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"])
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
             ["T_ASSEMBLY_COMPONENTS", "T_UNIT_CONVERSIONS", "T_RESOURCE_PRICES", "T_COST_INDICES"], "مؤشر"),
        line("MATERIAL", "طبقة لاصقة", "0.5 لتر × 1.0 كجم/لتر × 2.00 للكجم (رابط لجدول البيتومين في mbi-lab)", 0.5 * 1.0 * 2.0,
             ["T_ASSEMBLY_COMPONENTS", "T_UNIT_CONVERSIONS", "T_RESOURCE_PRICES"]),
        line("LABOR", "طاقم الرصف: عمالة", f"(450 + 6 × 150) ÷ {output:,.0f} م²/يوم", 1350 / output,
             ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"] + (["T_PARAMETERS"] if t else []), t),
        line("EQUIPMENT", "فرادة + هراسان", f"(3,200 + 1,400 + 1,300) ÷ {output:,.0f}", 5900 / output,
             ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES"] + (["T_PARAMETERS"] if t else []), t),
        line("EQUIPMENT", "وقود المعدات", f"40 لتر/س × 8 س × 1.66 (رابط لجدول الديزل) ÷ {output:,.0f}", fuel_day / output,
             ["T_RESOURCES", "T_RESOURCE_PRICES", "T_PARAMETERS"], t),
        line("SUBCONTRACT", "نقل الخلطة",
             f"دورة الشاحنة 0.5 + 2 × {haul_km} كم ÷ 40 كم/س = {cycle:g} س × 180 ÷ 20 طن = {per_t:.2f} للطن × 0.121 طن",
             hma_t * per_t, ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_PARAMETERS"], tag or "افتراضي الدولة"),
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
              ["T_ASSEMBLY_COMPONENTS", "T_RESOURCE_PRICES", "T_COST_INDICES"], "مؤشر")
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

# ============================================================ step 1: the six quick-price tables
TODAY, NOW, OLD, START = "2026-12-18", "2026-12-01", "2026-06-01", "2026-01-01"
LATER, PROJECT = "المرحلة 2", "مرحلة المشروع"
FILLED = "لا يُكتب: يملؤه RateX"                                  # a virtual column (IS_VIRTUAL)
BASE = ["T_LOCATIONS", "T_PARAMETERS", "T_RESOURCES", "T_RESOURCE_PRICES", "T_ASSEMBLIES",
        "T_ASSEMBLY_COMPONENTS", "T_UNITS", "T_CURRENCIES"]             # every quick price reads these

# (key, header, type, required, values, points to, meaning, used from)
COLUMNS = {
    "T_LOCATIONS": [
        ("LOCATION_CODE", "Location", "TEXT", "مفتاح", "WORLD، أو الدولة بـ ISO 3166-1 مثل EG، أو المنطقة بـ ISO 3166-2 مثل EG-ASN، أو المدينة بـ UN/LOCODE بلا مسافة مثل EGCAI", "", "كود المكان", ""),
        ("LOCATION_TYPE", "Type", "TEXT", "✓", "WORLD · COUNTRY · REGION · CITY", "", "مستوى المكان", ""),
        ("PARENT_CODE", "Parent", "TEXT", "✓ إلا WORLD", "", "T_LOCATIONS", "المكان الأعلى؛ منه يُستكمل ما ينقص", ""),
        ("NAME_EN", "Name", "TEXT", "✓", "", "", "", ""),
        ("NAME_AR", "Arabic name", "TEXT", "", "", "", "", ""),
        ("CURRENCY_CODE", "Currency", "TEXT", "✓ للدولة", "ISO 4217", "T_CURRENCIES", "المنطقة والمدينة ترثان عملة الدولة", ""),
        ("REFERENCE_CITY_CODE", "Reference city", "TEXT", "", "مدينة في الدولة نفسها", "T_LOCATIONS", "مكان السعر السريع: أسعارها تمثل الدولة", ""),
        ("FALLBACK_CODE", "Fallback", "TEXT", "", "دولة أخرى", "T_LOCATIONS", "منها يُستعار السعر الناقص، محولاً وبعلامة «مستعار»", ""),
        ("IS_ACTIVE", "Active", "BOOL", "", "TRUE · FALSE", "", "", ""),
        ("NOTE", "Note", "TEXT", "", "", "", "", "")],
    "T_PARAMETERS": [
        ("PARAMETER_KEY", "Key", "TEXT", "مفتاح، مخفي", "فريد", "", "مفتاح الصف", ""),
        ("PARAMETER_CODE", "Parameter", "TEXT", "✓", "من قائمة الحساب أدناه، أو كود جديد للمعادلات بأحرف كبيرة", "", "ما الذي يُفترض", ""),
        ("LOCATION_CODE", "Location", "TEXT", "✓", "WORLD أو مكان", "T_LOCATIONS", "نطاق القيمة؛ الأدق يغلب", ""),
        ("LAYER", "Layer", "TEXT", FILLED, "SHARED · COMPANY", "", "طبقة الصف من مصدره: المكتبة أو ورقة شركتك", ""),
        ("APPLIES_TO", "Applies to", "TEXT", "", "فارغ = الكل؛ أو حرفة مثل PLASTERING", "T_ASSEMBLIES (TRADE)", "لمعاملات الظروف", PROJECT),
        ("VALUE", "Value", "DECIMAL", "✓ أو VALUE_TEXT", "النسبة كسر: 10٪ = 0.10", "", "", ""),
        ("VALUE_TEXT", "Text value", "TEXT", "✓ أو VALUE", "مثل OFFICIAL", "", "للمعامل الذي قيمته كلمة", ""),
        ("UNIT_CODE", "Unit", "TEXT", "", "", "T_UNITS", "وحدة القيمة؛ فارغ للنسبة", ""),
        ("VALID_FROM", "Valid from", "DATE", "✓", "yyyy-mm-dd", "", "يسري من؛ الأحدث الساري يغلب", ""),
        ("SOURCE", "Source", "TEXT", "", "", "", "", ""),
        ("NOTE", "Note", "TEXT", "", "", "", "", "")],
    "T_RESOURCES": [
        ("RESOURCE_CODE", "Resource", "TEXT", "مفتاح", "بادئة النوع: MAT- · LAB- · EQP- · SUB-", "", "كود المورد", ""),
        ("RESOURCE_TYPE", "Type", "TEXT", "✓", "MATERIAL · LABOR · EQUIPMENT · SUBCONTRACT", "", "أنواع موارد IFC؛ الطاقم تحليل لا مورد", ""),
        ("NAME_EN", "Name", "TEXT", "✓", "", "", "", ""),
        ("NAME_AR", "Arabic name", "TEXT", "", "", "", "", ""),
        ("UNIT_CODE", "Unit", "TEXT", "✓", "", "T_UNITS", "وحدة الكمية في التحاليل", ""),
        ("SUPPLY_TYPE", "Supply", "TEXT", "✓ للمواد", "LOCAL · SHIPPED", "", "SHIPPED: سعره في المدينة المرجعية، ويُضاف نقله إلى مدينة أخرى", LATER),
        ("MATERIAL_CLASS", "Material class", "TEXT", "", "قيمة من عمود MATERIAL_CLASS", "T_UNIT_CONVERSIONS", "تحويلاته: الكثافة وغيرها", ""),
        ("HS_CODE", "HS code", "TEXT", "", "النظام المنسق، 6 أرقام على الأقل", "", "لرسوم الاستيراد", LATER),
        ("COST_INDEX_CODE", "Cost index", "TEXT", "", "", "T_COST_INDICES (INDEX_CODE)", "المؤشر الذي يرفع سعره القديم", ""),
        ("FUEL_RESOURCE_CODE", "Fuel", "TEXT", "", "مورد من نوع MATERIAL", "T_RESOURCES", "وقود المعدة", ""),
        ("FUEL_PER_HOUR", "Fuel per hour", "DECIMAL", "مع FUEL_RESOURCE_CODE", "بوحدة الوقود", "", "الوقود = الاستهلاك × ساعات اليوم × سعر الوقود", ""),
        ("IS_ACTIVE", "Active", "BOOL", "", "TRUE · FALSE", "", "", ""),
        ("NOTE", "Note", "TEXT", "", "", "", "", "")],
    "T_RESOURCE_PRICES": [
        ("PRICE_KEY", "Key", "TEXT", "مفتاح، مخفي", "فريد", "", "مفتاح الصف", ""),
        ("RESOURCE_CODE", "Resource", "TEXT", "✓", "", "T_RESOURCES", "", ""),
        ("LOCATION_CODE", "Location", "TEXT", "✓", "", "T_LOCATIONS", "مكان السعر", ""),
        ("LAYER", "Layer", "TEXT", FILLED, "SHARED · COMPANY", "", "طبقة الصف من مصدره: المكتبة أو ورقة شركتك", ""),
        ("PRICE_TYPE", "Price type", "TEXT", "✓", "VALUE · FEED · BUILDUP", "", "رقم مكتوب، أو رابط جدول من mbi-lab، أو تحليل معدل", ""),
        ("PRICE", "Price", "DECIMAL", "✓ لـ VALUE", "", "", "سعر العبوة إن وُجدت، وإلا سعر الوحدة", ""),
        ("CURRENCY_CODE", "Currency", "TEXT", "✓", "", "T_CURRENCIES", "", ""),
        ("UNIT_CODE", "Unit", "TEXT", "✓", "", "T_UNITS", "وحدة السعر، أو وحدة محتوى العبوة", ""),
        ("PACK_UNIT", "Pack", "TEXT", "", "bag · bucket · roll · box · piece", "", "شكل البيع", ""),
        ("PACK_SIZE", "Pack size", "DECIMAL", "مع PACK_UNIT", "", "", "كم UNIT_CODE في العبوة؛ RateX يقسم PRICE عليه ليحصل على سعر الوحدة", ""),
        ("PRICE_BASIS", "Basis", "TEXT", "", "Incoterms 2020: EXW · FCA · FOB · CFR · CIF · DAP · DDP؛ فارغ = DAP", "", "أين يُسلَّم بهذا السعر", LATER),
        ("ORIGIN_CODE", "Origin", "TEXT", "", "دولة", "T_LOCATIONS", "بلد المنشأ؛ إن خالف الموقع أُضيفت رسوم الاستيراد", LATER),
        ("FEED_TABLE", "Feed table", "TEXT", "✓ لـ FEED", "ENTITY_KEY في إعدادات الأداة", "1.TableDefinition", "", ""),
        ("FEED_FILTER", "Feed row", "TEXT", "✓ لـ FEED", "Column=value; Column=value", "", "الصف المطلوب؛ وعمود السعر هو العمود الذي دوره PRICE", ""),
        ("BUILDUP_CODE", "Build-up", "TEXT", "✓ لـ BUILDUP", "تحليل من نوع RATE", "T_ASSEMBLIES", "", ""),
        ("VALID_FROM", "Valid from", "DATE", "✓", "yyyy-mm-dd", "", "تاريخ السعر، وأساس المؤشر", ""),
        ("VALID_TO", "Valid to", "DATE", "", "yyyy-mm-dd", "", "بعده لا يُستخدم السعر", ""),
        ("PRIORITY", "Priority", "INT", "", "1 أولاً", "", "عند تساوي كل ما سبق", ""),
        ("SOURCE", "Source", "TEXT", "", "", "", "", ""),
        ("NOTE", "Note", "TEXT", "", "", "", "", "")],
    "T_ASSEMBLIES": [
        ("ASSEMBLY_KEY", "Key", "TEXT", "مفتاح", "الكود، ثم .الطريقة، ثم @المكان عند الحاجة", "", "تشير إليه المكونات", ""),
        ("ASSEMBLY_CODE", "Code", "TEXT", "✓", "البند RX-…، الطاقم CR-…، الخلطة MX-…، تحليل الأجر RT-…", "", "يتكرر بطرق أو أماكن مختلفة", ""),
        ("ASSEMBLY_TYPE", "Type", "TEXT", "✓", "ITEM · CREW · MIX · RATE", "", "", ""),
        ("METHOD", "Method", "TEXT", "", "فارغ لطريقة واحدة؛ مثل SITE_MIX · READY_MIX", "", "", ""),
        ("IS_DEFAULT", "Default", "BOOL", "", "TRUE · FALSE", "", "الطريقة التي يختارها السعر السريع", ""),
        ("LOCATION_CODE", "Location", "TEXT", "✓", "WORLD أو مكان", "T_LOCATIONS", "تحليل الدولة يغلب العام فيها", ""),
        ("LAYER", "Layer", "TEXT", FILLED, "SHARED · COMPANY", "", "طبقة الصف من مصدره: المكتبة أو ورقة شركتك", ""),
        ("NAME_EN", "Name", "TEXT", "✓", "", "", "", ""),
        ("NAME_AR", "Arabic name", "TEXT", "", "", "", "", ""),
        ("UNIT_CODE", "Unit", "TEXT", "✓", "", "T_UNITS", "ما يسعّره: م² للبند، يوم للطاقم، شهر لتحليل الأجر", ""),
        ("TRADE", "Trade", "TEXT", "", "PAINTING · PLASTERING · PAVING · CONCRETE · STEEL_FIXING …", "", "معاملات الظروف تنطبق بالحرفة", ""),
        ("INCLUDES", "Includes", "TEXT", "", "", "", "", ""),
        ("EXCLUDES", "Excludes", "TEXT", "", "", "", "", ""),
        ("MEASUREMENT_RULE", "Measurement", "TEXT", "", "", "", "كيف يُقاس البند", ""),
        ("VALID_FROM", "Valid from", "DATE", "✓", "yyyy-mm-dd", "", "يسري من؛ لا نسخ للمكتبة", ""),
        ("SOURCE", "Source", "TEXT", "", "", "", "", ""),
        ("NOTE", "Note", "TEXT", "", "", "", "", "")],
    "T_ASSEMBLY_COMPONENTS": [
        ("COMPONENT_KEY", "Key", "TEXT", "مفتاح، مخفي", "ASSEMBLY_KEY/LINE_NO", "", "", ""),
        ("ASSEMBLY_KEY", "Assembly", "TEXT", "✓", "", "T_ASSEMBLIES", "", ""),
        ("LINE_NO", "Line", "INT", "✓", "10، 20، 30…", "", "الترتيب؛ وبه تشير إليه المعادلات LINE(n)", ""),
        ("COMPONENT_TYPE", "Type", "TEXT", "✓", "RESOURCE · ASSEMBLY · AMOUNT", "", "مورد، أو تحليل فرعي، أو مبلغ مكتوب", ""),
        ("COMPONENT_CODE", "Component", "TEXT", "✓ لغير AMOUNT", "", "T_RESOURCES أو T_ASSEMBLIES", "", ""),
        ("DESCRIPTION", "Description", "TEXT", "✓ لـ AMOUNT", "", "", "", ""),
        ("QUANTITY", "Quantity", "DECIMAL", "✓ أو QUANTITY_FORMULA", "", "", "لكل وحدة من التحليل؛ وفي AMOUNT هو المبلغ", ""),
        ("QUANTITY_FORMULA", "Formula", "TEXT", "✓ أو QUANTITY", "انظر «المعادلات»", "", "", ""),
        ("UNIT_CODE", "Unit", "TEXT", "✓ لغير AMOUNT", "", "T_UNITS", "وحدة الكمية", ""),
        ("OUTPUT", "Output", "DECIMAL", "", "", "", "كم من الكمية ينتج يوم الطاقم أو ساعة المعدة", ""),
        ("WASTE_RATE", "Waste", "DECIMAL", "", "0.05 = 5٪", "", "", ""),
        ("CURRENCY_CODE", "Currency", "TEXT", "✓ لـ AMOUNT", "", "T_CURRENCIES", "", ""),
        ("SOURCE", "Source", "TEXT", "", "", "", "", ""),
        ("NOTE", "Note", "TEXT", "", "", "", "", "")],
    "T_COST_INDICES": [
        ("INDEX_KEY", "Key", "TEXT", "مفتاح، مخفي", "فريد", "", "مفتاح الصف", ""),
        ("INDEX_CODE", "Index", "TEXT", "✓", "مثل CONSTRUCTION_MATERIALS", "", "أي مؤشر؛ تشير إليه الموارد", ""),
        ("LOCATION_CODE", "Location", "TEXT", "✓", "دولة", "T_LOCATIONS", "بلد المؤشر", ""),
        ("PERIOD", "Month", "DATE", "✓", "أول الشهر: yyyy-mm-01", "", "شهر القيمة", ""),
        ("VALUE", "Value", "DECIMAL", "✓", "أكبر من صفر", "", "النسبة بين قيمتين هي ما يُضرب فيه السعر", ""),
        ("SOURCE", "Source", "TEXT", "", "", "", "", ""),
        ("NOTE", "Note", "TEXT", "", "", "", "", "")],
}
STAGE1 = list(COLUMNS)
assert len(STAGE1) == 7 and set(STAGE1) <= set(TABLES)


def full(name, rows):
    """Each row with every column of its table, so that a typo in a column name fails here."""
    keys = [c[0] for c in COLUMNS[name]]
    for r in rows:
        assert set(r) <= set(keys), (name, set(r) - set(keys))
    return [{k: r.get(k) for k in keys} for r in rows]


LOCATIONS = full("T_LOCATIONS", [
    dict(LOCATION_CODE="WORLD", LOCATION_TYPE="WORLD", NAME_EN="World", NAME_AR="العالم", IS_ACTIVE=True,
         NOTE="آخر مرجع للمعاملات"),
    dict(LOCATION_CODE="EG", LOCATION_TYPE="COUNTRY", PARENT_CODE="WORLD", NAME_EN="Egypt", NAME_AR="مصر",
         CURRENCY_CODE="EGP", REFERENCE_CITY_CODE="EGCAI", IS_ACTIVE=True),
    dict(LOCATION_CODE="EG-C", LOCATION_TYPE="REGION", PARENT_CODE="EG", NAME_EN="Cairo Governorate",
         NAME_AR="محافظة القاهرة", IS_ACTIVE=True),
    dict(LOCATION_CODE="EGCAI", LOCATION_TYPE="CITY", PARENT_CODE="EG-C", NAME_EN="Cairo", NAME_AR="القاهرة", IS_ACTIVE=True),
    dict(LOCATION_CODE="EG-ASN", LOCATION_TYPE="REGION", PARENT_CODE="EG", NAME_EN="Aswan Governorate",
         NAME_AR="محافظة أسوان", IS_ACTIVE=True),
    dict(LOCATION_CODE="EGASW", LOCATION_TYPE="CITY", PARENT_CODE="EG-ASN", NAME_EN="Aswan", NAME_AR="أسوان", IS_ACTIVE=True),
    dict(LOCATION_CODE="SA", LOCATION_TYPE="COUNTRY", PARENT_CODE="WORLD", NAME_EN="Saudi Arabia", NAME_AR="السعودية",
         CURRENCY_CODE="SAR", REFERENCE_CITY_CODE="SARUH", IS_ACTIVE=True),
    dict(LOCATION_CODE="SA-01", LOCATION_TYPE="REGION", PARENT_CODE="SA", NAME_EN="Riyadh Province",
         NAME_AR="منطقة الرياض", IS_ACTIVE=True),
    dict(LOCATION_CODE="SARUH", LOCATION_TYPE="CITY", PARENT_CODE="SA-01", NAME_EN="Riyadh", NAME_AR="الرياض", IS_ACTIVE=True),
    dict(LOCATION_CODE="KW", LOCATION_TYPE="COUNTRY", PARENT_CODE="WORLD", NAME_EN="Kuwait", NAME_AR="الكويت",
         CURRENCY_CODE="KWD", FALLBACK_CODE="SA", IS_ACTIVE=True,
         NOTE="لا أسعار بعد: يستعير أسعار السعودية محولة ومعلَّمة"),
])


def prm(key, code, place, value=None, unit=None, text=None, applies=None, note=None):
    return dict(PARAMETER_KEY=key, PARAMETER_CODE=code, LOCATION_CODE=place, LAYER="SHARED", APPLIES_TO=applies,
                VALUE=value, VALUE_TEXT=text, UNIT_CODE=unit, VALID_FROM=START, SOURCE="مثال", NOTE=note)


PARAMETERS = full("T_PARAMETERS", [
    prm("PRM-0001", "WORK_HOURS_PER_DAY", "WORLD", 8, "HR", note="اليوم بالساعات: الوقود وأسعار الساعة"),
    prm("PRM-0002", "WORK_DAYS_PER_MONTH", "WORLD", 26, "DAY", note="الشهر بالأيام: تحليل الأجر"),
    prm("PRM-0003", "OVERHEAD_RATE", "WORLD", 0.10),
    prm("PRM-0004", "RISK_RATE", "WORLD", 0),
    prm("PRM-0005", "PROFIT_RATE", "WORLD", 0.10),
    prm("PRM-0006", "FX_RATE_TYPE", "WORLD", text="OFFICIAL", note="نوع سعر الصرف المستخدم"),
    prm("PRM-0007", "OVERHEAD_RATE", "EG", 0.10),
    prm("PRM-0008", "PROFIT_RATE", "EG", 0.10),
    prm("PRM-0009", "OVERHEAD_RATE", "SA", 0.10),
    prm("PRM-0010", "PROFIT_RATE", "SA", 0.10),
    prm("PRM-0011", "HAUL_DISTANCE_KM", "SA", 20, "KM", note="بُعد المصنع الافتراضي؛ يغيّره المشروع"),
    prm("PRM-0012", "TRUCK_SPEED_KMH", "SA", 40, note="كم في الساعة"),
    prm("PRM-0013", "LOAD_UNLOAD_HOURS", "SA", 0.5, "HR"),
    prm("PRM-0014", "HEIGHT_OVER_3M_FACTOR", "WORLD", 0.80, applies="PLASTERING", note="لمرحلة المشروع"),
    prm("PRM-0015", "SUMMER_FACTOR", "SA", 0.85, applies="PAVING", note="لمرحلة المشروع"),
])


def res(code, kind, en, ar, unit, supply=None, cls=None, hs=None, index=None, fuel=None, per_hour=None, note=None):
    return dict(RESOURCE_CODE=code, RESOURCE_TYPE=kind, NAME_EN=en, NAME_AR=ar, UNIT_CODE=unit, SUPPLY_TYPE=supply,
                MATERIAL_CLASS=cls, HS_CODE=hs, COST_INDEX_CODE=index, FUEL_RESOURCE_CODE=fuel,
                FUEL_PER_HOUR=per_hour, IS_ACTIVE=True, NOTE=note)


RESOURCES = full("T_RESOURCES", [
    res("MAT-PAINT-EMULSION", "MATERIAL", "Emulsion paint", "دهان بلاستيك", "L", "LOCAL"),
    res("MAT-CEMENT", "MATERIAL", "Ordinary Portland cement", "أسمنت بورتلاندي عادي", "KG", "SHIPPED", hs="2523.29"),
    res("MAT-SAND", "MATERIAL", "Sand", "رمل", "M3", "LOCAL"),
    res("MAT-AGGREGATE", "MATERIAL", "Crushed stone aggregate", "سن", "M3", "LOCAL"),
    res("MAT-WATER", "MATERIAL", "Water", "مياه", "M3", "LOCAL", cls="Water"),
    res("MAT-REBAR", "MATERIAL", "Deformed steel bars", "حديد تسليح", "T", "SHIPPED", cls="Steel", hs="7214.20"),
    res("MAT-RMX-C30", "MATERIAL", "Ready-mix concrete C30", "خرسانة جاهزة C30", "M3", "LOCAL", cls="Plain concrete",
        index="CONSTRUCTION_MATERIALS"),
    res("MAT-HMA-WEARING", "MATERIAL", "Hot-mix asphalt, wearing course", "خلطة أسفلتية سطحية", "T", "LOCAL",
        cls="Hot mix asphalt", index="CONSTRUCTION_MATERIALS", note="سعرها في المصنع؛ النقل سطر في التحليل"),
    res("MAT-TACK-COAT", "MATERIAL", "Bitumen emulsion tack coat", "طبقة لاصقة (مستحلب بيتوميني)", "L", "SHIPPED",
        cls="Bitumen emulsion"),
    res("MAT-DIESEL", "MATERIAL", "Diesel", "ديزل", "L", "LOCAL"),
    res("LAB-PAINTER", "LABOR", "Painter", "نقاش", "DAY"),
    res("LAB-HELPER", "LABOR", "Trade helper", "مساعد", "DAY"),
    res("LAB-PLASTERER", "LABOR", "Plasterer", "مبيض محارة", "DAY"),
    res("LAB-FOREMAN", "LABOR", "Foreman", "ملاحظ عمال", "DAY"),
    res("LAB-LABORER", "LABOR", "Laborer", "عامل عادي", "DAY"),
    res("LAB-STEEL-FIXER", "LABOR", "Steel fixer", "حداد مسلح", "DAY"),
    res("EQP-MORTAR-MIXER", "EQUIPMENT", "Mortar mixer", "خلاطة مونة", "DAY"),
    res("EQP-CONCRETE-MIXER", "EQUIPMENT", "Concrete mixer, 0.5 m³", "خلاطة خرسانة 0.5 م³", "DAY"),
    res("EQP-VIBRATOR", "EQUIPMENT", "Concrete vibrator", "هزاز خرسانة", "DAY"),
    res("EQP-PAVER", "EQUIPMENT", "Asphalt paver", "فرادة أسفلت", "DAY", fuel="MAT-DIESEL", per_hour=20,
        note="الإيجار شامل المشغل، دون الوقود"),
    res("EQP-ROLLER-TANDEM", "EQUIPMENT", "Tandem roller", "هراس حديد مزدوج", "DAY", fuel="MAT-DIESEL", per_hour=10),
    res("EQP-ROLLER-PNEUMATIC", "EQUIPMENT", "Pneumatic roller", "هراس كاوتش", "DAY", fuel="MAT-DIESEL", per_hour=10),
    res("EQP-CONCRETE-PUMP", "EQUIPMENT", "Concrete pump", "مضخة خرسانة", "HR", note="بالساعة، شامل الوقود والمشغل"),
    res("SUB-HAUL-TRUCK-20T", "SUBCONTRACT", "Haulage, 20 t dump truck", "نقل بقلاب 20 طن", "HR",
        note="مقاول نقل بالساعة، شامل الوقود والسائق"),
])


def value(code, place, price, ccy, unit, layer="SHARED", pack=None, size=None, basis=None, since=NOW, note=None):
    return dict(RESOURCE_CODE=code, LOCATION_CODE=place, LAYER=layer, PRICE_TYPE="VALUE", PRICE=price,
                CURRENCY_CODE=ccy, UNIT_CODE=unit, PACK_UNIT=pack, PACK_SIZE=size, PRICE_BASIS=basis,
                VALID_FROM=since, SOURCE="مثال", NOTE=note)


def feed(code, place, ccy, unit, table, row, note=None):
    return dict(RESOURCE_CODE=code, LOCATION_CODE=place, LAYER="SHARED", PRICE_TYPE="FEED",
                CURRENCY_CODE=ccy, UNIT_CODE=unit, FEED_TABLE=table, FEED_FILTER=row, VALID_FROM=NOW,
                SOURCE="mbi-lab", NOTE=note)


PRICES = full("T_RESOURCE_PRICES", [
    value("MAT-PAINT-EMULSION", "EG", 2160, "EGP", "L", pack="bucket", size=18, note="120 للتر"),
    value("LAB-PAINTER", "EG", 550, "EGP", "DAY"),
    value("LAB-PAINTER", "EG", 500, "EGP", "DAY", layer="COMPANY", note="في ورقة شركتك، لا في المكتبة"),
    value("LAB-HELPER", "EG", 350, "EGP", "DAY"),
    value("MAT-CEMENT", "EG", 210, "EGP", "KG", pack="bag", size=50, note="4.20 للكيلو"),
    value("MAT-SAND", "EG", 400, "EGP", "M3"),
    value("LAB-PLASTERER", "EG", 600, "EGP", "DAY"),
    value("EQP-MORTAR-MIXER", "EG", 200, "EGP", "DAY"),
    value("MAT-AGGREGATE", "EG", 600, "EGP", "M3"),
    value("MAT-WATER", "EG", 30, "EGP", "M3"),
    value("MAT-REBAR", "EG", 40000, "EGP", "T", note="مورد SHIPPED: سعره في القاهرة"),
    value("LAB-STEEL-FIXER", "EG", 700, "EGP", "DAY"),
    value("LAB-FOREMAN", "EG", 900, "EGP", "DAY"),
    value("LAB-LABORER", "EG", 350, "EGP", "DAY"),
    value("EQP-CONCRETE-MIXER", "EG", 600, "EGP", "DAY"),
    value("EQP-VIBRATOR", "EG", 150, "EGP", "DAY"),
    value("MAT-RMX-C30", "EG", 1900, "EGP", "M3"),
    value("MAT-RMX-C30", "EGASW", 2050, "EGP", "M3", note="سعر مدينة: يغلب سعر الدولة في أسوان"),
    value("MAT-HMA-WEARING", "SA", 230, "SAR", "T", basis="EXW", since=OLD, note="سعر قديم: يرفعه المؤشر"),
    feed("MAT-TACK-COAT", "SA", "SAR", "KG", "T_BITUMEN", "Country=SA; Category=Emulsion",
         note="قيم الفلتر تُضبط على صفوف الجدول في الخطوة 2"),
    value("LAB-FOREMAN", "SA", 450, "SAR", "DAY"),
    value("LAB-LABORER", "SA", 150, "SAR", "DAY"),
    value("EQP-PAVER", "SA", 3200, "SAR", "DAY"),
    value("EQP-ROLLER-TANDEM", "SA", 1400, "SAR", "DAY"),
    value("EQP-ROLLER-PNEUMATIC", "SA", 1300, "SAR", "DAY"),
    feed("MAT-DIESEL", "SA", "SAR", "L", "T_DIESEL", "Country=SA"),
    value("SUB-HAUL-TRUCK-20T", "SA", 180, "SAR", "HR"),
    value("MAT-REBAR", "SA", 2600, "SAR", "T"),
    value("MAT-RMX-C30", "SA", 280, "SAR", "M3", since=OLD, note="سعر قديم: يرفعه المؤشر"),
    value("EQP-CONCRETE-PUMP", "SA", 350, "SAR", "HR"),
    dict(RESOURCE_CODE="LAB-STEEL-FIXER", LOCATION_CODE="SA", LAYER="SHARED",
         PRICE_TYPE="BUILDUP", CURRENCY_CODE="SAR", UNIT_CODE="DAY", BUILDUP_CODE="RT-STEEL-FIXER", VALID_FROM=NOW,
         SOURCE="مثال", NOTE="الشهر ÷ أيام العمل"),
])
for layer in ("SHARED", "COMPANY"):                       # each sheet numbers its own rows
    for i, r in enumerate(r for r in PRICES if r["LAYER"] == layer):
        r["PRICE_KEY"] = f"PRC-{i + 1:04d}"


def asm(key, code, kind, unit, en, ar, method=None, default=None, place="WORLD", trade=None, inc=None, exc=None,
        rule=None, source="مثال", note=None):
    return dict(ASSEMBLY_KEY=key, ASSEMBLY_CODE=code, ASSEMBLY_TYPE=kind, METHOD=method, IS_DEFAULT=default,
                LOCATION_CODE=place, LAYER="SHARED", NAME_EN=en, NAME_AR=ar, UNIT_CODE=unit, TRADE=trade,
                INCLUDES=inc, EXCLUDES=exc, MEASUREMENT_RULE=rule, VALID_FROM=START, SOURCE=source, NOTE=note)


COLUMNS_ITEM = dict(trade="CONCRETE", inc="الخرسانة والحديد والصب والهز", exc="الشدة الخشبية (بند مستقل)",
                    rule="بالأبعاد الهندسية")
ASSEMBLIES = full("T_ASSEMBLIES", [
    asm("RX-09-910", "RX-09-910", "ITEM", "M2", "Interior emulsion paint, two coats", "دهان بلاستيك داخلي وجهين",
        trade="PAINTING", inc="الدهان وجهين والعمالة", exc="المعجنة والصنفرة (بند مستقل)", rule="المسطح الصافي المدهون"),
    asm("RX-09-020", "RX-09-020", "ITEM", "M2", "Internal wall plaster", "محارة داخلية للحوائط", trade="PLASTERING",
        inc="المونة والعمالة والخلاطة", exc="السقالات وزوايا الحماية", rule="المسطح الصافي"),
    asm("RX-32-121", "RX-32-121", "ITEM", "M2", "Asphalt wearing course, 5 cm", "طبقة سطحية أسفلتية سمك 5 سم",
        trade="PAVING", inc="الخلطة والطبقة اللاصقة والفرد والدمك والنقل", exc="طبقة الأساس", rule="المسطح المرصوف"),
    asm("RX-03-310.SITE", "RX-03-310", "ITEM", "M3", "RC columns C30", "خرسانة مسلحة C30 للأعمدة", method="SITE_MIX",
        default=True, **COLUMNS_ITEM),
    asm("RX-03-310.READY", "RX-03-310", "ITEM", "M3", "RC columns C30", "خرسانة مسلحة C30 للأعمدة", method="READY_MIX",
        default=False, **COLUMNS_ITEM),
    asm("RX-03-312", "RX-03-312", "ITEM", "M3", "RC slab C30", "خرسانة مسلحة C30 للأسقف", trade="CONCRETE",
        inc="الخرسانة والحديد والضخ والصب", exc="الشدة", rule="بالأبعاد الهندسية"),
    asm("CR-PAINT", "CR-PAINT", "CREW", "DAY", "Painting crew", "طاقم دهان", trade="PAINTING"),
    asm("CR-PLASTER", "CR-PLASTER", "CREW", "DAY", "Plastering crew", "طاقم محارة", trade="PLASTERING"),
    asm("CR-PAVING", "CR-PAVING", "CREW", "DAY", "Asphalt paving crew", "طاقم رصف أسفلت", trade="PAVING"),
    asm("CR-POUR-SITE", "CR-POUR-SITE", "CREW", "DAY", "Concrete crew, site mixed", "طاقم صب بالخلط في الموقع",
        trade="CONCRETE"),
    asm("CR-POUR-RMX", "CR-POUR-RMX", "CREW", "DAY", "Concrete crew, ready-mix", "طاقم صب خرسانة جاهزة", trade="CONCRETE"),
    asm("CR-POUR-PUMP", "CR-POUR-PUMP", "CREW", "DAY", "Concrete crew, pumped", "طاقم صب بالمضخة", trade="CONCRETE"),
    asm("CR-STEEL-FIX", "CR-STEEL-FIX", "CREW", "DAY", "Steel fixing crew", "طاقم حدادة", trade="STEEL_FIXING"),
    asm("CR-STEEL-FIX@SA", "CR-STEEL-FIX", "CREW", "DAY", "Steel fixing crew", "طاقم حدادة", place="SA",
        trade="STEEL_FIXING", note="تركيبة السعودية: حدادان"),
    asm("MX-C30-SITE", "MX-C30-SITE", "MIX", "M3", "Concrete mix C30, site mixed", "خلطة خرسانة C30 بالموقع",
        trade="CONCRETE"),
    asm("RT-STEEL-FIXER@SA", "RT-STEEL-FIXER", "RATE", "MONTH", "Steel fixer, monthly cost", "حداد مسلح: تكلفة الشهر",
        place="SA"),
    asm("RT-PAVER-OWNED@SA", "RT-PAVER-OWNED", "RATE", "HR", "Owned asphalt paver, hourly cost",
        "فرادة أسفلت مملوكة: تكلفة الساعة", place="SA", source="USACE EP 1110-1-8، مبسطة",
        note="قالب للشركة المالكة: لا يربطه سعر في الأمثلة"),
])


def part(assembly, n, kind, code=None, qty=None, formula=None, unit=None, output=None, waste=None, desc=None,
         ccy=None, note=None):
    return dict(COMPONENT_KEY=f"{assembly}/{n}", ASSEMBLY_KEY=assembly, LINE_NO=n, COMPONENT_TYPE=kind,
                COMPONENT_CODE=code, DESCRIPTION=desc, QUANTITY=qty, QUANTITY_FORMULA=formula, UNIT_CODE=unit,
                OUTPUT=output, WASTE_RATE=waste, CURRENCY_CODE=ccy, NOTE=note)


def crew(assembly, *members):
    return [part(assembly, 10 * (i + 1), "RESOURCE", code, n, unit="DAY") for i, (code, n) in enumerate(members)]


def amounts(assembly, *rows):
    return [part(assembly, 10 * (i + 1), "AMOUNT", desc=d, ccy="SAR", **({"formula": a} if isinstance(a, str) else {"qty": a}))
            for i, (d, a) in enumerate(rows)]


HAUL = "QTY(MAT-HMA-WEARING, T) * (LOAD_UNLOAD_HOURS + 2 * HAUL_DISTANCE_KM / TRUCK_SPEED_KMH) / 20"
COMPONENTS = full("T_ASSEMBLY_COMPONENTS", [
    part("RX-09-910", 10, "RESOURCE", "MAT-PAINT-EMULSION", 0.2, unit="L", waste=0.05, note="0.1 لتر للوجه × وجهان"),
    part("RX-09-910", 20, "ASSEMBLY", "CR-PAINT", 1, unit="M2", output=60),
    part("RX-09-020", 10, "RESOURCE", "MAT-CEMENT", 8, unit="KG", waste=0.05),
    part("RX-09-020", 20, "RESOURCE", "MAT-SAND", 0.025, unit="M3", waste=0.10),
    part("RX-09-020", 30, "ASSEMBLY", "CR-PLASTER", 1, unit="M2", output=20),
    part("RX-32-121", 10, "RESOURCE", "MAT-HMA-WEARING", 0.05, unit="M3", waste=0.03, note="5 سم × 1 م²؛ طن بالكثافة"),
    part("RX-32-121", 20, "RESOURCE", "MAT-TACK-COAT", 0.5, unit="L"),
    part("RX-32-121", 30, "ASSEMBLY", "CR-PAVING", 1, unit="M2", output=4000),
    part("RX-32-121", 40, "RESOURCE", "SUB-HAUL-TRUCK-20T", formula=HAUL, unit="HR", waste=0.03,
         note="أطنان الخلطة × دورة الشاحنة ÷ حمولتها 20 طن"),
    part("RX-03-310.SITE", 10, "ASSEMBLY", "MX-C30-SITE", 1, unit="M3", waste=0.05),
    part("RX-03-310.SITE", 20, "RESOURCE", "MAT-REBAR", 0.15, unit="T", waste=0.03),
    part("RX-03-310.SITE", 30, "ASSEMBLY", "CR-POUR-SITE", 1, unit="M3", output=12),
    part("RX-03-310.SITE", 40, "ASSEMBLY", "CR-STEEL-FIX", formula="QTY(MAT-REBAR)", unit="T", output=1),
    part("RX-03-310.READY", 10, "RESOURCE", "MAT-RMX-C30", 1, unit="M3", waste=0.03),
    part("RX-03-310.READY", 20, "RESOURCE", "MAT-REBAR", 0.15, unit="T", waste=0.03),
    part("RX-03-310.READY", 30, "ASSEMBLY", "CR-POUR-RMX", 1, unit="M3", output=20),
    part("RX-03-310.READY", 40, "ASSEMBLY", "CR-STEEL-FIX", formula="QTY(MAT-REBAR)", unit="T", output=1),
    part("RX-03-312", 10, "RESOURCE", "MAT-REBAR", 0.13, unit="T", waste=0.03),
    part("RX-03-312", 20, "RESOURCE", "MAT-RMX-C30", 1, unit="M3", waste=0.05, note="فاقد المضخة"),
    part("RX-03-312", 30, "RESOURCE", "EQP-CONCRETE-PUMP", 1, unit="M3", output=25),
    part("RX-03-312", 40, "ASSEMBLY", "CR-POUR-PUMP", 1, unit="M3", output=40),
    part("RX-03-312", 50, "ASSEMBLY", "CR-STEEL-FIX", formula="QTY(MAT-REBAR)", unit="T", output=3),
    *crew("CR-PAINT", ("LAB-PAINTER", 1), ("LAB-HELPER", 1)),
    *crew("CR-PLASTER", ("LAB-PLASTERER", 1), ("LAB-HELPER", 1), ("EQP-MORTAR-MIXER", 1)),
    *crew("CR-PAVING", ("LAB-FOREMAN", 1), ("LAB-LABORER", 6), ("EQP-PAVER", 1), ("EQP-ROLLER-TANDEM", 1),
          ("EQP-ROLLER-PNEUMATIC", 1)),
    *crew("CR-POUR-SITE", ("LAB-FOREMAN", 1), ("LAB-LABORER", 6), ("EQP-CONCRETE-MIXER", 1), ("EQP-VIBRATOR", 1)),
    *crew("CR-POUR-RMX", ("LAB-FOREMAN", 1), ("LAB-LABORER", 4), ("EQP-VIBRATOR", 1)),
    *crew("CR-POUR-PUMP", ("LAB-FOREMAN", 1), ("LAB-LABORER", 4)),
    *crew("CR-STEEL-FIX", ("LAB-STEEL-FIXER", 1), ("LAB-HELPER", 1)),
    *crew("CR-STEEL-FIX@SA", ("LAB-STEEL-FIXER", 2)),
    part("MX-C30-SITE", 10, "RESOURCE", "MAT-CEMENT", 350, unit="KG"),
    part("MX-C30-SITE", 20, "RESOURCE", "MAT-SAND", 0.4, unit="M3"),
    part("MX-C30-SITE", 30, "RESOURCE", "MAT-AGGREGATE", 0.8, unit="M3"),
    part("MX-C30-SITE", 40, "RESOURCE", "MAT-WATER", 0.18, unit="M3"),
    *amounts("RT-STEEL-FIXER@SA", ("الأجر الأساسي", 2200), ("السكن", 400), ("المواصلات", 150), ("الإعاشة", 300),
             ("التأمينات الاجتماعية", "0.02 * LINE(10)"), ("رسوم الإقامة ورخصة العمل", 800), ("التأمين الطبي", 100),
             ("مخصص الإجازة والتذاكر ونهاية الخدمة", "0.15 * LINE(10)")),
    *amounts("RT-PAVER-OWNED@SA", ("الإهلاك", "1200000 * (1 - 0.20) / 10000"),
             ("الفائدة والتأمين والضرائب", "0.08 * 1200000 * (1 + 0.20) / 2 / 1000"), ("الإصلاحات", "0.5 * LINE(10)")),
])

# Rows the pricer also reads from tables that exist already, or come later.
UNITS = {"M": ("LENGTH", 1), "KM": ("LENGTH", 1000), "M2": ("AREA", 1), "M3": ("VOLUME", 1), "L": ("VOLUME", 0.001),
         "KG": ("MASS", 1), "T": ("MASS", 1000), "NO": ("COUNT", 1), "HR": ("TIME", None), "DAY": ("TIME", None),
         "MONTH": ("TIME", None)}                       # T_UNITS as it stands on 2026-12-18: dimension, factor to base
DECIMALS = {"EGP": 2, "SAR": 2, "USD": 2, "KWD": 3}     # T_CURRENCIES: ISO 4217 minor units
CONV_KEYS = ["CONV_KEY", "MATERIAL_CLASS", "RESOURCE_CODE", "FROM_UNIT", "TO_UNIT", "FACTOR", "BASIS", "SOURCE",
             "IS_VERIFIED", "NOTE"]
NEW_CONVERSIONS = [
    dict(CONV_KEY="HOT_MIX_ASPHALT_M3_T", MATERIAL_CLASS="Hot mix asphalt", RESOURCE_CODE=None, FROM_UNIT="M3",
         TO_UNIT="T", FACTOR=2.35, BASIS="density 2.35 t/m³", SOURCE="common engineering value", IS_VERIFIED=False,
         NOTE="Example row; check against the mix design."),
    dict(CONV_KEY="BITUMEN_EMULSION_L_KG", MATERIAL_CLASS="Bitumen emulsion", RESOURCE_CODE=None, FROM_UNIT="L",
         TO_UNIT="KG", FACTOR=1.0, BASIS="density 1.0 kg/L", SOURCE="common engineering value", IS_VERIFIED=False,
         NOTE="Example row."),
]
CONVERSIONS = [dict(zip(CONV_KEYS, (k, c, None, "M3", "T", f, None, None, False, None))) for k, c, f in (
    ("CONCRETE_PLAIN_M3_T", "Plain concrete", 2.4), ("CONCRETE_RC_M3_T", "Reinforced concrete", 2.5),
    ("STEEL_M3_T", "Steel", 7.85), ("WATER_M3_T", "Water", 1.0))] + NEW_CONVERSIONS      # the four live rows, then the new
RATE_KEYS = ["RATE_KEY", "RATE_DATE", "FROM_CCY", "TO_CCY", "RATE", "RATE_TYPE", "SOURCE", "NOTE"]
RATES = [dict(RATE_KEY="USD-SAR-2026-12-18", RATE_DATE=TODAY, FROM_CCY="USD", TO_CCY="SAR", RATE=3.75,
              RATE_TYPE="OFFICIAL", SOURCE="mbi-lab", NOTE="Example row.")]
INDICES = full("T_COST_INDICES", [
    dict(INDEX_KEY=f"IDX-{i + 1:04d}", INDEX_CODE="CONSTRUCTION_MATERIALS", LOCATION_CODE="SA", PERIOD=p, VALUE=v,
         SOURCE="مثال") for i, (p, v) in enumerate((("2026-06-01", 100.0), ("2026-11-01", 102.0)))])
FEEDS = {("T_BITUMEN", "Country=SA; Category=Emulsion"): 2.00, ("T_DIESEL", "Country=SA"): 1.66}   # today's feed values

LOC = {r["LOCATION_CODE"]: r for r in LOCATIONS}
RES = {r["RESOURCE_CODE"]: r for r in RESOURCES}
CODES = {a["ASSEMBLY_CODE"] for a in ASSEMBLIES}
CLASSES = {c["MATERIAL_CLASS"] for c in CONVERSIONS}
LAYER_RANK = {"COMPANY": 0, "SHARED": 1}

# Every reference in the rows points at a row or a value that exists.
for key, rows in (("LOCATION_CODE", LOCATIONS), ("PARAMETER_KEY", PARAMETERS), ("RESOURCE_CODE", RESOURCES),
                  ("PRICE_KEY", PRICES), ("ASSEMBLY_KEY", ASSEMBLIES), ("COMPONENT_KEY", COMPONENTS)):
    assert len({(r.get("LAYER"), r[key]) for r in rows}) == len(rows), key      # a key is unique in its own sheet
for r in LOCATIONS:
    assert all(r[k] in LOC for k in ("PARENT_CODE", "REFERENCE_CITY_CODE", "FALLBACK_CODE") if r[k]), r
    assert (r["CURRENCY_CODE"] in DECIMALS) == (r["LOCATION_TYPE"] == "COUNTRY"), r
for r in PARAMETERS:
    assert r["LOCATION_CODE"] in LOC and (r["UNIT_CODE"] is None or r["UNIT_CODE"] in UNITS), r
    assert (r["VALUE"] is None) != (r["VALUE_TEXT"] is None), r
for r in RESOURCES:
    assert r["UNIT_CODE"] in UNITS and r["MATERIAL_CLASS"] in CLASSES | {None}, r
    assert (r["FUEL_RESOURCE_CODE"] is None or r["FUEL_RESOURCE_CODE"] in RES) and (r["SUPPLY_TYPE"] is None) == (r["RESOURCE_TYPE"] != "MATERIAL"), r
for r in PRICES:
    assert r["RESOURCE_CODE"] in RES and r["LOCATION_CODE"] in LOC and r["UNIT_CODE"] in UNITS and r["CURRENCY_CODE"] in DECIMALS, r
    assert {"VALUE": r["PRICE"] is not None, "FEED": (r["FEED_TABLE"], r["FEED_FILTER"]) in FEEDS,
            "BUILDUP": r["BUILDUP_CODE"] in CODES}[r["PRICE_TYPE"]], r
    assert (r["PACK_UNIT"] is None) == (r["PACK_SIZE"] is None), r
for r in ASSEMBLIES:
    assert r["LOCATION_CODE"] in LOC and r["UNIT_CODE"] in UNITS, r
for r in COMPONENTS:
    assert r["ASSEMBLY_KEY"] in {a["ASSEMBLY_KEY"] for a in ASSEMBLIES} and (r["QUANTITY"] is None) != (r["QUANTITY_FORMULA"] is None), r
    assert {"RESOURCE": r["COMPONENT_CODE"] in RES, "ASSEMBLY": r["COMPONENT_CODE"] in CODES,
            "AMOUNT": r["DESCRIPTION"] and r["CURRENCY_CODE"] in DECIMALS}[r["COMPONENT_TYPE"]], r

OPS = {ast.Add: operator.add, ast.Sub: operator.sub, ast.Mult: operator.mul, ast.Div: operator.truediv}
QTY_CALL = re.compile(r"QTY\(\s*([A-Z0-9-]+)\s*(?:,\s*([A-Z0-9]+)\s*)?\)")
LINE_CALL = re.compile(r"LINE\(\s*(\d+)\s*\)")


def arithmetic(expr, name):
    """A formula is arithmetic only: numbers, + - * / and brackets, and parameter codes."""
    def ev(n):
        if isinstance(n, ast.Constant) and isinstance(n.value, (int, float)):
            return n.value
        if isinstance(n, ast.BinOp) and type(n.op) in OPS:
            return OPS[type(n.op)](ev(n.left), ev(n.right))
        if isinstance(n, ast.UnaryOp) and isinstance(n.op, ast.USub):
            return -ev(n.operand)
        if isinstance(n, ast.Name):
            return name(n.id)
        raise ValueError(f"not allowed in a formula: {expr}")
    return ev(ast.parse(expr, mode="eval").body)


def chain_of(place):
    out = [place]
    while LOC[out[-1]]["PARENT_CODE"]:
        out.append(LOC[out[-1]]["PARENT_CODE"])
    return out


class Missing(Exception):
    pass


class Pricer:
    """Prices from the rows above alone, by the model's rules: layer, then place, then date, then priority."""

    def __init__(self, place, indices=INDICES):
        self.chain = chain_of(place)
        country = next(c for c in self.chain if LOC[c]["LOCATION_TYPE"] == "COUNTRY")
        self.ccy, self.indices = LOC[country]["CURRENCY_CODE"], indices
        self.used = {"T_LOCATIONS", "T_UNITS", "T_CURRENCIES"}

    def rnd(self, x):
        return round(x + 1e-9, DECIMALS[self.ccy])

    def pick(self, rows, table):
        live = [r for r in rows if r["LOCATION_CODE"] in self.chain and r["VALID_FROM"] <= TODAY
                and not (r.get("VALID_TO") and r["VALID_TO"] < TODAY)]
        if not live:
            return None
        self.used.add(table)
        return min(live, key=lambda r: (LAYER_RANK[r["LAYER"]], self.chain.index(r["LOCATION_CODE"]),
                                        -int(r["VALID_FROM"].replace("-", "")), r.get("PRIORITY") or 99))

    def param(self, code, applies_to=None):
        r = self.pick([p for p in PARAMETERS if p["PARAMETER_CODE"] == code and p["APPLIES_TO"] == applies_to],
                      "T_PARAMETERS")
        if r is None:
            raise Missing(code)
        return r["VALUE"] if r["VALUE"] is not None else r["VALUE_TEXT"]

    def hours(self, unit):
        if unit == "HR":
            return 1
        days = {"DAY": 1, "MONTH": None}[unit] or self.param("WORK_DAYS_PER_MONTH")
        return days * self.param("WORK_HOURS_PER_DAY")

    def convert(self, qty, frm, to, resource=None):
        """A quantity in frm, in to: T_UNITS within a dimension, T_PARAMETERS for time, and T_UNIT_CONVERSIONS
        between dimensions, by the resource's own row or else its material class."""
        if frm == to:
            return qty
        (df, bf), (dt, bt) = UNITS[frm], UNITS[to]
        if df == dt == "TIME":
            return qty * self.hours(frm) / self.hours(to)
        if df == dt:
            return qty * bf / bt
        cls = RES[resource]["MATERIAL_CLASS"] if resource else None
        for r in CONVERSIONS:
            if (resource and r["RESOURCE_CODE"] == resource) or (cls and not r["RESOURCE_CODE"] and r["MATERIAL_CLASS"] == cls):
                for a, b, k in ((r["FROM_UNIT"], r["TO_UNIT"], r["FACTOR"]), (r["TO_UNIT"], r["FROM_UNIT"], 1 / r["FACTOR"])):
                    if UNITS[a][0] == df and UNITS[b][0] == dt:
                        self.used.add("T_UNIT_CONVERSIONS")
                        return self.convert(self.convert(qty, frm, a) * k, b, to)
        raise Missing(f"{resource}: {frm} to {to}")

    def rate(self, frm, to):
        kind = self.param("FX_RATE_TYPE")
        for x in sorted((x for x in RATES if x["RATE_TYPE"] == kind and x["RATE_DATE"] <= TODAY),
                        key=lambda x: x["RATE_DATE"], reverse=True):
            if (x["FROM_CCY"], x["TO_CCY"]) in ((frm, to), (to, frm)):
                self.used.add("T_EXCHANGE_RATES")
                return x["RATE"] if x["FROM_CCY"] == frm else 1 / x["RATE"]
        raise Missing(f"{frm} to {to}")

    def money(self, amount, ccy):
        return amount if ccy == self.ccy else amount * self.rate(ccy, self.ccy)

    def index(self, code, place, since):
        country = next((c for c in chain_of(place) if LOC[c]["LOCATION_TYPE"] == "COUNTRY"), None)
        rows = [i for i in self.indices if i["INDEX_CODE"] == code and i["LOCATION_CODE"] == country]
        base = next((i["VALUE"] for i in rows if i["PERIOD"][:7] == since[:7]), None)
        now = max((i for i in rows if i["PERIOD"] <= TODAY), key=lambda i: i["PERIOD"], default=None)
        if base is None or now is None or now["VALUE"] == base:
            return 1
        self.used.add("T_COST_INDICES")
        return now["VALUE"] / base

    def price(self, code):
        """The price of one unit, in this place's currency, and that unit."""
        r = self.pick([p for p in PRICES if p["RESOURCE_CODE"] == code], "T_RESOURCE_PRICES")
        if r is None:
            raise Missing(code)
        if r["PRICE_TYPE"] == "VALUE":
            p = r["PRICE"] / (r["PACK_SIZE"] if r["PACK_UNIT"] else 1)
        elif r["PRICE_TYPE"] == "FEED":
            p = FEEDS[(r["FEED_TABLE"], r["FEED_FILTER"])]
        else:
            a = self.assembly(r["BUILDUP_CODE"])
            p = self.rnd(a["cost"] * self.convert(1, r["UNIT_CODE"], a["unit"]))
        if RES[code]["COST_INDEX_CODE"]:
            p *= self.index(RES[code]["COST_INDEX_CODE"], r["LOCATION_CODE"], r["VALID_FROM"])
        return self.money(p, r["CURRENCY_CODE"]), r["UNIT_CODE"]

    def methods(self, code):
        """The assembly rows that apply here, one for each method, the default first."""
        rows = [a for a in ASSEMBLIES if a["ASSEMBLY_CODE"] == code]
        found = [self.pick([a for a in rows if a["METHOD"] == m], "T_ASSEMBLIES") for m in dict.fromkeys(a["METHOD"] for a in rows)]
        found = [a for a in found if a]
        if not found:
            raise Missing(code)
        return sorted(found, key=lambda a: not a["IS_DEFAULT"])

    def assembly(self, code):
        return self.cost(self.methods(code)[0])

    def cost(self, a):
        """One unit of the assembly: its lines, each rounded, and their sum."""
        self.used.add("T_ASSEMBLY_COMPONENTS")
        lines, net, by_line = [], {}, {}
        for c in sorted((c for c in COMPONENTS if c["ASSEMBLY_KEY"] == a["ASSEMBLY_KEY"]), key=lambda c: c["LINE_NO"]):
            q = c["QUANTITY"] if c["QUANTITY"] is not None else self.formula(c["QUANTITY_FORMULA"], net, by_line)
            if c["COMPONENT_TYPE"] == "AMOUNT":
                got = [("AMOUNT", self.rnd(self.money(q, c["CURRENCY_CODE"])))]
            else:
                net[c["COMPONENT_CODE"]] = (q, c["UNIT_CODE"])
                gross = q * (1 + (c["WASTE_RATE"] or 0))
                pricing = self.resource if c["COMPONENT_TYPE"] == "RESOURCE" else self.sub
                got = pricing(c["COMPONENT_CODE"], gross, c["UNIT_CODE"], c["OUTPUT"])
            lines += got
            by_line[c["LINE_NO"]] = sum(v for _, v in got)
        assert lines, a["ASSEMBLY_KEY"]
        return {"lines": lines, "cost": self.rnd(sum(v for _, v in lines)), "unit": a["UNIT_CODE"],
                "type": a["ASSEMBLY_TYPE"]}

    def resource(self, code, qty, unit, output):
        """A resource line, and the fuel its equipment burns."""
        self.used.add("T_RESOURCES")
        r = RES[code]
        use, use_unit = (qty / output, r["UNIT_CODE"]) if output else (qty, unit)
        p, p_unit = self.price(code)
        got = [(r["RESOURCE_TYPE"], self.rnd(self.convert(use, use_unit, p_unit, code) * p))]
        if r["FUEL_RESOURCE_CODE"]:
            fuel = RES[r["FUEL_RESOURCE_CODE"]]
            fp, f_unit = self.price(fuel["RESOURCE_CODE"])
            litres = self.convert(use, use_unit, "HR") * r["FUEL_PER_HOUR"]
            got.append(("FUEL", self.rnd(self.convert(litres, fuel["UNIT_CODE"], f_unit, fuel["RESOURCE_CODE"]) * fp)))
        return got

    def sub(self, code, qty, unit, output):
        """A sub-assembly: a crew gives a line for each kind (labour, equipment, fuel); a mix gives one line."""
        a = self.assembly(code)
        use = qty / output if output else self.convert(qty, unit, a["unit"])
        if a["type"] != "CREW":
            return [("MATERIAL" if a["type"] == "MIX" else a["type"], self.rnd(a["cost"] * use))]
        kinds = {}
        for k, v in a["lines"]:
            kinds[k] = kinds.get(k, 0) + v
        return [(k, self.rnd(v * use)) for k, v in kinds.items()]

    def formula(self, expr, net, by_line):
        def qty(m):
            q, u = net[m[1]]
            return repr(self.convert(q, u, m[2], m[1]) if m[2] else q)
        return arithmetic(LINE_CALL.sub(lambda m: repr(by_line[int(m[1])]), QTY_CALL.sub(qty, expr)), self.param)


def quick(item, country, usd=False, indices=INDICES):
    """The quick price: the item and the country; every other factor from the country's defaults.
    One result for each method of the item, with the tables that method read."""
    place = LOC[country]["REFERENCE_CITY_CODE"] or country
    out = []
    for i in range(len(Pricer(place, indices).methods(item))):
        pr = Pricer(place, indices)
        c = pr.cost(pr.methods(item)[i])
        direct = pr.rnd(sum(v for _, v in c["lines"]))
        running, marks = direct, []
        for code in ("OVERHEAD_RATE", "RISK_RATE", "PROFIT_RATE"):
            rate = pr.param(code)
            if rate:
                marks.append(pr.rnd(running * rate))
                running = pr.rnd(running + marks[-1])
        v = {"lines": c["lines"], "direct": direct, "markups": marks, "total": running}
        if usd:
            v["usd"] = pr.rnd(running * pr.rate(pr.ccy, "USD"))
        out.append((v, pr.used))
    return out


# The check: the rows alone give every example's quick price, and read exactly the tables its lines cite.
ITEMS = {"paint": ("RX-09-910", "EG"), "plaster": ("RX-09-020", "EG"), "road": ("RX-32-121", "SA"),
         "columns": ("RX-03-310", "EG"), "slab": ("RX-03-312", "SA")}
for e in examples:                  # the tables each variant reads, for the page's chips: one list, made here
    for mode in e["modes"].values():
        for v in mode["variants"]:
            cited = set(BASE) | {t for l in v["lines"] for t in l["tables"]} | ({"T_EXCHANGE_RATES"} if "usd" in v else set())
            v["read"] = [t for t in TABLES if t in cited]
checks = []
for e in examples:
    item, country = ITEMS[e["id"]]
    page = e["modes"]["quick"]["variants"]
    got = quick(item, country, "usd" in page[0])
    assert len(got) == len(page), e["id"]
    for (g, used), p in zip(got, page):
        assert (g["direct"], g["total"], g.get("usd")) == (p["direct"], p["total"], p.get("usd")), (e["id"], g, p)
        assert g["markups"] == [m[2] for m in p["markups"]], e["id"]
        kinds = sorted(("EQUIPMENT" if k == "FUEL" else k, v) for k, v in g["lines"])
        assert kinds == sorted((l["kind"], l["value"]) for l in p["lines"]), (e["id"], g["lines"])
        assert used == set(p["read"]), (e["id"], p["name"], sorted(used ^ set(p["read"])))
        checks.append([e["tab"], p["name"], g["direct"], g["total"], p["direct"], p["total"], len(used)])

# Without the indices table the two June prices stay as they are: the numbers for the open question.
noindex = {}
for key in ("road", "slab"):
    (got, used), = quick(*ITEMS[key], usd=True, indices=[])
    on_page = next(e for e in examples if e["id"] == key)["modes"]["quick"]["variants"][0]["total"]
    assert "T_COST_INDICES" not in used and got["total"] < on_page
    noindex[key] = got["total"]

# The two build-ups on the page come out of the rows too.
sa = Pricer("SARUH")
fixer = sa.assembly("RT-STEEL-FIXER")
assert [v for _, v in fixer["lines"]] == [r2(v) for _, _, v in fixer_rows] and fixer["cost"] == fixer_month
fixer_rows_day = sa.rnd(fixer["cost"] * sa.convert(1, "DAY", "MONTH"))
assert fixer_rows_day == fixer_day
paver = sa.assembly("RT-PAVER-OWNED")
assert [v for _, v in paver["lines"]] == [r2(dep), r2(fin), r2(rep)] and paver["cost"] == paver_hour
paver_rows_day = sa.rnd(paver["cost"] * sa.convert(1, "DAY", "HR"))
assert paver_rows_day == r2(paver_hour * 8)


def cell(v):
    if v is None:
        return ""
    if isinstance(v, bool):
        return "TRUE" if v else "FALSE"
    if isinstance(v, float):
        return str(int(v)) if v.is_integer() else f"{v:.10g}"
    return str(v)


def sheet(keys, rows):
    return [[cell(r.get(k)) for k in keys] for r in rows]


def written(table):
    """The columns a sheet holds: all but the ones RateX fills."""
    return [c[0] for c in COLUMNS[table] if c[3] != FILLED]


ROWS = dict(zip(STAGE1, (LOCATIONS, PARAMETERS, RESOURCES, PRICES, ASSEMBLIES, COMPONENTS, INDICES)))
AR = dict(zip(STAGE1, ("الأماكن", "المعاملات", "الموارد", "أسعار الموارد", "التحاليل", "مكونات التحاليل", "مؤشرات التكلفة")))
ROLES = dict(zip(STAGE1, (
    "شجرة الأماكن: العالم، ثم الدولة، ثم المنطقة، ثم المدينة. منها عملة الدولة ومدينتها المرجعية.",
    "كل رقم يُفترض: ساعات اليوم، أيام الشهر، المصاريف والربح، وقيم المعادلات؛ لكل منها نطاق مكان.",
    "قائمة الموارد: مواد وعمالة ومعدات ومقاولات، بوحدتها وخصائصها.",
    "سعر كل مورد في كل مكان وطبقة وتاريخ: رقم مكتوب، أو رابط جدول من mbi-lab، أو تحليل معدل.",
    "رأس كل تحليل: البند، والطاقم، والخلطة، وتحليل الأجر.",
    "مكونات كل تحليل بكمياتها وهالكها وإنتاجيتها.",
    "مؤشر لكل دولة وشهر: يرفع السعر القديم إلى اليوم.")))
NOTES = dict(zip(STAGE1, (
    ["يحل محل الجدول المخفي mbiXaddin_COUNTRY_REFERENCE: صفوف الدول هنا قائمة الدول الوحيدة.",
     "السعر السريع يُحسب في المدينة المرجعية للدولة: القاهرة لمصر، والرياض للسعودية.",
     "الكويت مثال لعمود FALLBACK_CODE: لا أسعار لها بعد."],
    ["النسب تُكتب كسوراً: 10٪ = 0.10.",
     "المعامل الناقص في المدينة يؤخذ من المنطقة، ثم الدولة، ثم WORLD؛ وإن غاب عن WORLD يقول الحساب «معامل ناقص» ولا يفترض صفراً.",
     "صفّا معاملات الظروف لمرحلة المشروع؛ لا يقرؤهما السعر السريع.",
     "التقريب بخانات العملة في T_CURRENCIES، لا بمعامل."],
    ["الطاقم ليس مورداً، بل تحليل من نوع CREW.",
     "شركتك تضيف مواردها في ورقتها بأكواد لا تكرر أكواد المكتبة.",
     "معدات الرصف تحمل استهلاك الوقود: 20 + 10 + 10 = 40 لتراً في الساعة، كما في مثال الأسفلت."],
    ["اختيار السعر: الطبقة (شركتك قبل المكتبة)، ثم المكان الأدق، ثم الأحدث الساري، ثم الأولوية.",
     "العبوة على صف السعر كما اخترت في 2026-12-17؛ وسعر الوحدة يحسبه RateX بقسمة PRICE على PACK_SIZE، ولا يُكتب.",
     "صف النقاش 500 يعيش في ورقة شركتك، لا في المكتبة.",
     "FEED: يقرأ الحساب العمود الذي دوره PRICE في الجدول المرتبط؛ القيمة في الأمثلة هي قيمة الرابط اليوم.",
     "صف FEED يذكر عملته ووحدته، والحساب يرفضه إن خالفا الجدول المرتبط.",
     "سعر الدولة لمورد SHIPPED هو سعره في المدينة المرجعية؛ ونقله إلى مدينة أخرى يُضاف في المرحلة 2."],
    ["طريقتا بند الأعمدة صفّان بالكود نفسه: SITE_MIX الافتراضية، وREADY_MIX للمقارنة.",
     "طاقم الحدادة له صف عام وصف للسعودية؛ الأدق يغلب، كالأسعار.",
     "RT-PAVER-OWNED قالب للشركة المالكة؛ لا يربطه سعر في الأمثلة."],
    ["الكمية لكل وحدة من التحليل: لكل م² في البند، ولكل يوم في الطاقم، ولكل شهر في تحليل الأجر.",
     "OUTPUT يحوّل الكمية إلى وقت: الطاقم يدهن 60 م² في اليوم، فالمتر الواحد 1/60 من يوم الطاقم.",
     "الطاقم في البند يظهر بسطر لكل نوع: عمالة، ومعدات، ووقود المعدات.",
     "حديد الأعمدة وحدادته: كمية الحدادة QTY(MAT-REBAR)، فلا تُكتب 0.15 مرتين."],
    ["أُضيف إلى المرحلة 1 بقرارك يوم 2026-12-18.",
     "السعر القديم يُضرب في مؤشر آخر شهر متاح مقسوماً على مؤشر شهر السعر؛ وإن غاب أحدهما بقي السعر كما هو، معلَّماً بتاريخه.",
     "حتى يأتي من mbi-lab يُكتب في RateX Data، حسب قاعدة مكان الجداول."])))
stage1 = {
    "tables": [{"name": t, "ar": AR[t], "role": ROLES[t], "columns": [list(c) for c in COLUMNS[t]],
                "keys": written(t), "notes": NOTES[t],
                "rows": sheet(written(t), [r for r in ROWS[t] if r.get("LAYER", "SHARED") == "SHARED"]),
                "company": sheet(written(t), [r for r in ROWS[t] if r.get("LAYER") == "COMPANY"])} for t in STAGE1],
    "extra": [
        {"name": "T_UNIT_CONVERSIONS", "status": "موجود: صفان جديدان", "pill": "old", "keys": CONV_KEYS,
         "rows": sheet(CONV_KEYS, NEW_CONVERSIONS)},
        {"name": "T_EXCHANGE_RATES", "status": "موجود: الصف الذي يحوّل الريال إلى دولار", "pill": "old",
         "keys": RATE_KEYS, "rows": sheet(RATE_KEYS, RATES)},
        {"name": "قيم الروابط اليوم", "status": "مثال", "pill": "later", "keys": ["FEED_TABLE", "FEED_FILTER", "PRICE"],
         "rows": [[t, f, cell(v)] for (t, f), v in FEEDS.items()]}],
    "params": [["WORK_HOURS_PER_DAY", "HR", "ساعات يوم العمل: تحوّل اليوم إلى ساعات"],
               ["WORK_DAYS_PER_MONTH", "DAY", "أيام العمل في الشهر: تحوّل الشهر إلى أيام"],
               ["OVERHEAD_RATE", "", "المصاريف العمومية، أولاً"],
               ["RISK_RATE", "", "المخاطر، ثانياً؛ الصفر لا يظهر"],
               ["PROFIT_RATE", "", "الربح، أخيراً"],
               ["FX_RATE_TYPE", "", "نوع سعر الصرف"],
               ["HAUL_DISTANCE_KM · TRUCK_SPEED_KMH · LOAD_UNLOAD_HOURS", "", "أمثلة لمعاملات تكتبها أنت وتقرؤها المعادلات"]],
    "checks": checks,
    "haul": HAUL,
    "buildups_line": f"والتحليلان المعدلان خرجا من الصفوف كذلك: الحداد في السعودية {fixer_rows_day:,.2f} ريال في اليوم، "
                     f"والفرادة المملوكة {paver_rows_day:,.2f} ريال في اليوم.",
    "question_intro": f"مثالا الأسفلت والسقف يرفعان سعرين من {OLD[:7]} بمؤشر مواد البناء ({INDICES[-1]['VALUE']:g} ÷ "
                      f"{INDICES[0]['VALUE']:g})، والمؤشرات في ترتيب البناء من المرحلة 2.",
    "counts": {"columns": sum(len(c) for c in COLUMNS.values()), "later": sum(1 for t in COLUMNS.values() for c in t if c[7]),
               "rows": sum(len(r) for r in ROWS.values())},
    "decision": {"date": TODAY, "chosen": 0,
                 "answers": [["الأعمدة", "Approve (Recommended)"], ["المؤشرات", "Stage 1 (Recommended)"]],
                 "options": [f"<b>أضفه للمرحلة 1 (موصى به):</b> 7 جداول جديدة بدل 6. الأسفلت {39.90:,.2f} والسقف {850.25:,.2f} ريال، كما في الأمثلة؛ والسعر القديم يُرفع بالمؤشر.",
                             f"<b>أبقه في المرحلة 2:</b> 6 جداول. حتى المرحلة 2 يظهر السعر القديم كما هو، بعلامة تاريخه: الأسفلت {noindex['road']:,.2f} والسقف {noindex['slab']:,.2f} ريال."]},
}
assert stage1["counts"] == {"columns": 92, "later": 5, "rows": 158}, stage1["counts"]

shown = sum(len(t["rows"]) + len(t["company"]) for t in stage1["tables"])
assert shown == stage1["counts"]["rows"] and all(len(r) == len(t["keys"]) for t in stage1["tables"] for r in t["rows"] + t["company"])
assert [len(t["company"]) for t in stage1["tables"]] == [0, 0, 0, 1, 0, 0, 0]

data = {"examples": examples, "buildups": buildups, "tables": TABLES, "stage1": stage1}
html = (HERE / "template.html").read_text(encoding="utf-8")
assert html.count("/*DATA*/null") == 1
html = html.replace("/*DATA*/null", json.dumps(data, ensure_ascii=False))
(HERE / "index.html").write_text(html, encoding="utf-8", newline="\n")
print("index.html written:", [(e["id"], {m: [(v["direct"], v["total"]) for v in e["modes"][m]["variants"]]
                                        for m in e["modes"]}) for e in examples])
