"""Builds index.html: RateX's tables, their names and roles, the flow of a rate analysis,
workflows, and five worked items from easy to complex (#679, 2026-12-18, version 2).

Every figure on the page is computed here from the example rows below and checked by an
assert, so the page can never show a sum that its own rows do not give. The prices are
examples, not market prices; the page says so beside them.

Run: python -I -X utf8 build.py   (writes index.html beside this file)
"""
import json
import pathlib

HERE = pathlib.Path(__file__).parent


def r2(x):
    return round(x + 1e-9, 2)


def line(kind, label, calc, value, tables):
    return {"kind": kind, "label": label, "calc": calc, "value": r2(value), "tables": tables}


def variant(name, lines, factors, notes, usd_per=None):
    """factors: [(label, pct)] applied one after another on the direct cost."""
    direct = r2(sum(l["value"] for l in lines))
    total = direct
    for _, pct in factors:
        total *= 1 + pct
    shares = {}
    for l in lines:
        shares[l["kind"]] = shares.get(l["kind"], 0) + l["value"]
    v = {"name": name, "lines": lines, "direct": direct, "total": r2(total),
         "factors": [[lbl, pct] for lbl, pct in factors],
         "shares": {k: round(s / direct * 100, 1) for k, s in shares.items()}, "notes": notes}
    if usd_per:
        v["usd"] = r2(v["total"] / usd_per)
    return v


EG = [("مصاريف عمومية", 0.10), ("ربح", 0.10)]      # T_COUNTRY_PARAMS, Egypt
SA = [("مصاريف عمومية", 0.10), ("ربح", 0.10)]      # T_COUNTRY_PARAMS, Saudi Arabia
SA_PROJECT = [("مصاريف عمومية", 0.10), ("مخاطر المشروع", 0.03), ("ربح", 0.10)]  # + T_PROJECT_PARAMS

examples = []

# ------------------------------------------------------------ 1. easy: paint, Egypt
paint_l = 2160 / 18          # an 18 L bucket at 2,160 EGP
assert paint_l == 120
v = variant("—", [
    line("MATERIAL", "دهان بلاستيك", "0.2 لتر × 2 وجه × 120 للتر × 1.05 هالك", 0.2 * 2 * paint_l * 1.05,
         ["T_RECIPE_LINES", "T_RESOURCE_PRICES"]),
    line("LABOR", "طاقم الدهان", "(550 + 350) ÷ 60 م²/يوم", (550 + 350) / 60,
         ["T_RECIPES", "T_PRODUCTIVITY"]),
], EG, ["سعر الدهان مسجل للجردل 18 لتر؛ جدول الوحدات يحوله إلى سعر اللتر (2,160 ÷ 18 = 120)."])
assert v["direct"] == 65.40 and v["total"] == 79.13, v
examples.append({"id": "paint", "level": "سهل", "tab": "دهان", "unit": "م²", "country": "مصر", "ccy": "EGP",
    "title": "دهان بلاستيك داخلي وجهين، للمتر المربع", "codes": {"OWNER": "RX-09-910", "MASTERFORMAT": "09 91 00"},
    "variants": [v], "why": "مادة واحدة وطاقم واحد.",
    "rows": {"T_RESOURCES": ["MAT-PAINT", "LAB-PAINTER", "LAB-HELPER"], "T_RESOURCE_PRICES": ["3 أسعار، مصر"],
             "T_UNITS": ["L ← جردل 18 لتر"], "T_RECIPES": ["CR-PAINT", "IT-PAINT-2C"], "T_RECIPE_LINES": ["4 أسطر"],
             "T_PRODUCTIVITY": ["60 م²/يوم"], "T_COUNTRY_PARAMS": ["مصر: 10٪ + 10٪"]}})

# ------------------------------------------------------------ 2. medium: plastering, Egypt
v = variant("—", [
    line("MATERIAL", "أسمنت", "8 كجم × (210 ÷ 50) × 1.05 هالك", 8 * 210 / 50 * 1.05, ["T_RECIPE_LINES", "T_RESOURCE_PRICES"]),
    line("MATERIAL", "رمل", "0.025 م³ × 400 × 1.10 هالك", 0.025 * 400 * 1.10, ["T_RECIPE_LINES", "T_RESOURCE_PRICES"]),
    line("LABOR", "طاقم المحارة: عمالة", "(600 + 350) ÷ 20 م²/يوم", 950 / 20, ["T_RECIPES", "T_PRODUCTIVITY"]),
    line("EQUIPMENT", "طاقم المحارة: خلاطة", "200 ÷ 20 م²/يوم", 200 / 20, ["T_RECIPES", "T_PRODUCTIVITY"]),
], EG, ["فوق ارتفاع 3 م تهبط الإنتاجية إلى 16 م²/يوم: صف شرط في جدول الإنتاجية، لا بند جديد."])
assert v["direct"] == 103.78 and v["total"] == 125.57, v
examples.append({"id": "plaster", "level": "متوسط", "tab": "محارة", "unit": "م²", "country": "مصر", "ccy": "EGP",
    "title": "محارة داخلية للحوائط، للمتر المربع", "codes": {"OWNER": "RX-09-020", "MASTERFORMAT": "09 20 00"},
    "variants": [v], "why": "مادتان، طاقم فيه معدة، وإنتاجية تتغير بالشرط.",
    "rows": {"T_RESOURCES": ["MAT-CEMENT", "MAT-SAND", "LAB-PLASTERER", "LAB-HELPER", "EQP-MIXER-S"],
             "T_RESOURCE_PRICES": ["5 أسعار، مصر"], "T_RECIPES": ["CR-PLASTER", "IT-PLASTER-INT"],
             "T_RECIPE_LINES": ["6 أسطر"], "T_PRODUCTIVITY": ["20 م²/يوم عادي", "16 م²/يوم فوق 3 م"],
             "T_COUNTRY_PARAMS": ["مصر: 10٪ + 10٪"]}})

# ------------------------------------------------------------ 3. hard: asphalt wearing course, Saudi Arabia
hma_t = 0.05 * 2.35 * 1.03
fuel_day = (20 + 10 + 10) * 8 * 1.66
assert r2(fuel_day) == 531.20
v = variant("—", [
    line("MATERIAL", "خلطة أسفلتية", "0.05 م × 2.35 طن/م³ × 1.03 × 230 × (102 ÷ 100 مؤشر)", hma_t * 230 * 1.02,
         ["T_UNIT_CONVERSIONS", "T_RESOURCE_PRICES", "T_COST_INDICES"]),
    line("MATERIAL", "طبقة لاصقة", "0.5 لتر × 1.0 كجم/لتر × 2.00 للكجم (جدول البيتومين)", 0.5 * 1.0 * 2.0,
         ["T_SOURCE_LINKS", "T_RESOURCE_PRICES"]),
    line("LABOR", "طاقم الرصف: عمالة", "(450 + 6 × 150) ÷ 4,000 م²/يوم", 1350 / 4000, ["T_RECIPES", "T_PRODUCTIVITY"]),
    line("EQUIPMENT", "فرادة + هراسان", "(3,200 + 1,400 + 1,300) ÷ 4,000", 5900 / 4000, ["T_RECIPES", "T_PRODUCTIVITY"]),
    line("EQUIPMENT", "وقود المعدات", "40 لتر/س × 8 س × 1.66 (جدول الديزل) ÷ 4,000", fuel_day / 4000,
         ["T_RESOURCES", "T_SOURCE_LINKS", "T_COUNTRY_PARAMS"]),
    line("SUBCONTRACT", "نقل الخلطة", "0.121 طن × 15 للطن", hma_t * 15, ["T_RESOURCE_PRICES"]),
], SA, ["سعر الخلطة مسجل في 2026-06؛ المؤشر رفعه إلى 2026-09.",
        "الوقود محسوب: استهلاك كل معدة × سعر الديزل من جدول mbi-lab × ساعات اليوم."], usd_per=3.75)
assert v["direct"] == 33.16 and v["total"] == 40.12 and v["usd"] == 10.70, v
examples.append({"id": "road", "level": "صعب", "tab": "أسفلت طرق", "unit": "م²", "country": "السعودية", "ccy": "SAR",
    "title": "طبقة سطحية أسفلتية سمك 5 سم، للمتر المربع", "codes": {"OWNER": "RX-32-121", "MASTERFORMAT": "32 12 16"},
    "variants": [v], "why": "تحويل وحدة بالكثافة، جداول mbi-lab، وقود محسوب، مؤشر، وتحويل عملة.",
    "rows": {"T_UNIT_CONVERSIONS": ["كثافة الأسفلت 2.35 طن/م³"], "T_EXCHANGE_RATES": ["1 دولار = 3.75 ريال"],
             "T_RESOURCES": ["MAT-HMA", "MAT-TACK", "LAB-FOREMAN", "LAB-HELPER", "EQP-PAVER", "EQP-ROLLER-T", "EQP-ROLLER-P", "SUB-HAUL"],
             "T_RESOURCE_PRICES": ["8 أسعار، السعودية"], "T_SOURCE_LINKS": ["البيتومين ← MAT-TACK", "الديزل ← الوقود"],
             "T_RECIPES": ["CR-PAVING", "IT-ASPH-WEAR-50"], "T_RECIPE_LINES": ["9 أسطر"], "T_PRODUCTIVITY": ["4,000 م²/يوم"],
             "T_COST_INDICES": ["السعودية، مواد، 100 ← 102"], "T_COUNTRY_PARAMS": ["8 ساعات/يوم، 10٪ + 10٪"]}})

# ------------------------------------------------------------ 4. hard: RC columns, Egypt, two methods
mix = 350 * 210 / 50 + 0.4 * 400 + 0.8 * 600 + 0.18 * 30
assert r2(mix) == 2115.40
rebar = line("MATERIAL", "حديد تسليح", "0.15 طن × 40,000 × 1.03 هالك", 0.15 * 40000 * 1.03, ["T_RECIPE_LINES", "T_RESOURCE_PRICES"])
steel = line("LABOR", "طاقم الحدادة", "0.15 طن ÷ 1 طن/يوم × (700 + 350)", 0.15 * 1050, ["T_RECIPES", "T_PRODUCTIVITY"])
site = variant("خلط بالموقع", [
    line("MATERIAL", "خلطة C30 (وصفة فرعية MIX-C30)", "1.00 م³ × 2,115.40 × 1.05 هالك", mix * 1.05, ["T_RECIPES", "T_RECIPE_LINES"]),
    rebar,
    line("LABOR", "طاقم الصب: عمالة", "(900 + 6 × 350) ÷ 12 م³/يوم", 3000 / 12, ["T_RECIPES", "T_PRODUCTIVITY"]),
    line("EQUIPMENT", "خلاطة 0.5 م³ + هزاز", "(600 + 150) ÷ 12 م³/يوم", 750 / 12, ["T_RECIPES", "T_PRODUCTIVITY"]),
    steel,
], EG, ["الخلطة MIX-C30 وصفة فرعية: 350 كجم أسمنت + 0.4 م³ رمل + 0.8 م³ سن + 0.18 م³ مياه = 2,115.40 للمتر، تُعرّف مرة لكل بنود الخرسانة."])
ready = variant("خرسانة جاهزة", [
    line("MATERIAL", "خرسانة جاهزة C30", "1.00 م³ × 1,900 × 1.03 هالك", 1900 * 1.03, ["T_RECIPE_LINES", "T_RESOURCE_PRICES"]),
    rebar,
    line("LABOR", "طاقم الصب: عمالة", "(900 + 4 × 350) ÷ 20 م³/يوم", 2300 / 20, ["T_RECIPES", "T_PRODUCTIVITY"]),
    line("EQUIPMENT", "هزاز", "150 ÷ 20 م³/يوم", 150 / 20, ["T_RECIPES", "T_PRODUCTIVITY"]),
    steel,
], EG, ["نفس البند بطريقة ثانية: الوصفة لها عمود الطريقة، والمستخدم يختار."])
assert site["direct"] == 8871.17 and site["total"] == 10734.12, site
assert ready["direct"] == 8417.00 and ready["total"] == 10184.57, ready
examples.append({"id": "columns", "level": "صعب", "tab": "خرسانة أعمدة", "unit": "م³", "country": "مصر", "ccy": "EGP",
    "title": "خرسانة مسلحة C30 للأعمدة، للمتر المكعب (الشدة بند مستقل)", "codes": {"OWNER": "RX-03-310", "MASTERFORMAT": "03 30 00"},
    "variants": [site, ready], "why": "وصفة فرعية، طاقمان، وطريقتا تنفيذ للمقارنة.",
    "rows": {"T_RESOURCES": ["MAT-CEMENT", "MAT-SAND", "MAT-GRAVEL", "MAT-WATER", "MAT-RMX-C30", "MAT-REBAR", "LAB-FOREMAN", "LAB-STEELFIXER", "LAB-HELPER", "EQP-MIXER-L", "EQP-VIBRATOR"],
             "T_RESOURCE_PRICES": ["11 سعراً، مصر"], "T_RECIPES": ["MIX-C30", "CR-CONC-SITE", "CR-CONC-READY", "CR-STEEL", "IT-RC-COLUMN × طريقتين"],
             "T_RECIPE_LINES": ["أسطر الخلطة والطواقم والبند"], "T_PRODUCTIVITY": ["الصب 12 أو 20 م³/يوم", "الحدادة 1 طن/يوم"],
             "T_COUNTRY_PARAMS": ["مصر: 10٪ + 10٪"]}})

# ------------------------------------------------------------ 5. complex: RC slab, Riyadh, imported rebar
cny_sar, usd_sar = 0.52, 3.75
fob = 3800 * cny_sar
freight = 80 * usd_sar
duty = (fob + freight) * 0.05
landed = fob + freight + duty
assert (r2(fob), r2(freight), r2(duty), r2(landed)) == (1976.00, 300.00, 113.80, 2389.80)
v = variant("—", [
    line("MATERIAL", "حديد تسليح مستورد من الصين",
         "0.130 طن × [3,800 يوان × 0.52 + شحن 80$ × 3.75 + جمارك 5٪] = 0.130 × 2,389.80 × 1.03 هالك",
         0.130 * landed * 1.03, ["T_RESOURCE_PRICES", "T_EXCHANGE_RATES", "T_FREIGHT_RATES", "T_CUSTOMS_DUTIES"]),
    line("MATERIAL", "خرسانة جاهزة C30 محلية", "1.00 م³ × 280 × (102 ÷ 100 مؤشر) × 1.05 فاقد المضخة", 280 * 1.02 * 1.05,
         ["T_RESOURCE_PRICES", "T_COST_INDICES"]),
    line("EQUIPMENT", "مضخة خرسانة (بالساعة)", "350 للساعة ÷ 25 م³/ساعة", 350 / 25, ["T_RESOURCE_PRICES", "T_PRODUCTIVITY"]),
    line("LABOR", "طاقم الصب", "(450 + 4 × 150) ÷ 40 م³/يوم", 1050 / 40, ["T_RECIPES", "T_PRODUCTIVITY"]),
    line("LABOR", "طاقم الحدادة (يومية بالدولار)", "0.130 طن ÷ 3 طن/يوم × (2 × 60$ × 3.75)", 0.130 / 3 * 120 * usd_sar,
         ["T_RESOURCE_PRICES", "T_EXCHANGE_RATES", "T_PRODUCTIVITY"]),
], SA_PROJECT, ["الشحن والجمارك طُبّقا لأن بلد المنشأ (الصين) ≠ بلد المشروع (السعودية). الخرسانة المحلية لم يُضف لها شحن.",
                "الجمارك على قيمة الحديد + الشحن. كود HS من جدول الموارد، والنسبة من جدول الجمارك بتاريخها.",
                "المخاطر 3٪ من معاملات المشروع (طبقة المشاريع اللاحقة) فوق معاملات الدولة."], usd_per=usd_sar)
assert v["direct"] == 679.62 and v["total"] == 847.01 and v["usd"] == 225.87, v
examples.append({"id": "slab", "level": "معقد", "tab": "سقف مستورد الحديد", "unit": "م³", "country": "السعودية (الرياض)", "ccy": "SAR",
    "title": "خرسانة مسلحة C30 للأسقف، الرياض، بحديد مستورد من الصين", "codes": {"OWNER": "RX-03-312", "MASTERFORMAT": "03 30 00"},
    "variants": [v], "why": "ثلاث عملات، شحن وجمارك مشروطان ببلد المنشأ، معدة بالساعة، مؤشر، ومعاملات مشروع.",
    "rows": {"T_EXCHANGE_RATES": ["يوان ← ريال 0.52", "دولار ← ريال 3.75"],
             "T_RESOURCES": ["MAT-REBAR (HS 7214)", "MAT-RMX-C30", "EQP-PUMP", "LAB-STEELFIXER", "LAB-FOREMAN", "LAB-HELPER"],
             "T_RESOURCE_PRICES": ["الحديد: الصين، يوان", "الخرسانة: السعودية", "الحدادون: بالدولار"],
             "T_RECIPES": ["CR-CONC-PUMP", "CR-STEEL-INTL", "IT-RC-SLAB"], "T_RECIPE_LINES": ["أسطر الطاقمين والبند"],
             "T_PRODUCTIVITY": ["مضخة 25 م³/س", "صب 40 م³/يوم", "حدادة 3 طن/يوم"],
             "T_FREIGHT_RATES": ["الصين ← السعودية، بحري، 80$/طن"], "T_CUSTOMS_DUTIES": ["السعودية، HS 7214، 5٪"],
             "T_COST_INDICES": ["السعودية، مواد، 100 ← 102"], "T_COUNTRY_PARAMS": ["السعودية: مصاريف 10٪، ربح 10٪"],
             "T_PROJECT_PARAMS": ["مخاطر 3٪"]}})

html = (HERE / "template.html").read_text(encoding="utf-8")
html = html.replace("/*DATA*/null", json.dumps(examples, ensure_ascii=False))
(HERE / "index.html").write_text(html, encoding="utf-8", newline="\n")
print("index.html written:", [(e["id"], [(x["direct"], x["total"]) for x in e["variants"]]) for e in examples])
