"""Builds index.html: how RateX's tables build a rate analysis (#679, 2026-12-18).

Every figure on the page is computed here from the example rows below and checked by an
assert, so the page can never show a sum that its own rows do not give. The prices are
examples, not market prices; the page says so beside them.

Run: python -I -X utf8 build.py   (writes index.html beside this file)
"""
import json
import pathlib

HERE = pathlib.Path(__file__).parent

# ---------------------------------------------------------------- example rows, by table
RESOURCES = {
    # code: (type, Arabic name, base unit, extra)
    "MAT-CEMENT": ("MATERIAL", "أسمنت بورتلاندي", "KG", ""),
    "MAT-SAND": ("MATERIAL", "رمل", "M3", ""),
    "MAT-GRAVEL": ("MATERIAL", "سن (زلط)", "M3", ""),
    "MAT-WATER": ("MATERIAL", "مياه", "M3", ""),
    "MAT-REBAR": ("MATERIAL", "حديد تسليح", "T", ""),
    "MAT-HMA": ("MATERIAL", "خلطة أسفلتية ساخنة", "T", "كثافة 2.35 طن/م³"),
    "MAT-TACK": ("MATERIAL", "مستحلب لاصق (Tack coat)", "KG", "كثافة 1.0 كجم/لتر"),
    "LAB-FOREMAN": ("LABOR", "ملاحظ", "DAY", "مهارة: مشرف"),
    "LAB-PLASTERER": ("LABOR", "مبيض محارة", "DAY", "مهارة: ماهر"),
    "LAB-STEELFIXER": ("LABOR", "حداد مسلح", "DAY", "مهارة: ماهر"),
    "LAB-HELPER": ("LABOR", "عامل مساعد", "DAY", "مهارة: غير ماهر"),
    "EQP-MIXER-S": ("EQUIPMENT", "خلاطة مونة 0.15 م³", "DAY", "وقود 1.5 لتر/س"),
    "EQP-MIXER-L": ("EQUIPMENT", "خلاطة خرسانة 0.5 م³", "DAY", "وقود 4 لتر/س"),
    "EQP-VIBRATOR": ("EQUIPMENT", "هزاز خرسانة", "DAY", ""),
    "EQP-PAVER": ("EQUIPMENT", "فرادة أسفلت", "DAY", "وقود 20 لتر/س"),
    "EQP-ROLLER-T": ("EQUIPMENT", "هراس حديدي", "DAY", "وقود 10 لتر/س"),
    "EQP-ROLLER-P": ("EQUIPMENT", "هراس كاوتش", "DAY", "وقود 10 لتر/س"),
    "SUB-HAUL": ("SUBCONTRACT", "نقل الخلطة من المحطة", "T", ""),
}

# (country, resource) -> (price, currency, per base unit, basis, source)
PRICES = {
    ("EG", "MAT-CEMENT"): (210 / 50, "EGP", "210 للشيكارة 50 كجم", "OWNER"),
    ("EG", "MAT-SAND"): (400, "EGP", "للمتر المكعب، تسليم موقع", "OWNER"),
    ("EG", "MAT-GRAVEL"): (600, "EGP", "للمتر المكعب، تسليم موقع", "OWNER"),
    ("EG", "MAT-WATER"): (30, "EGP", "للمتر المكعب", "OWNER"),
    ("EG", "MAT-REBAR"): (40000, "EGP", "للطن", "OWNER"),
    ("EG", "LAB-FOREMAN"): (900, "EGP", "لليوم، تكلفة كاملة", "OWNER"),
    ("EG", "LAB-PLASTERER"): (600, "EGP", "لليوم، تكلفة كاملة", "OWNER"),
    ("EG", "LAB-STEELFIXER"): (700, "EGP", "لليوم، تكلفة كاملة", "OWNER"),
    ("EG", "LAB-HELPER"): (350, "EGP", "لليوم، تكلفة كاملة", "OWNER"),
    ("EG", "EQP-MIXER-S"): (200, "EGP", "لليوم، بالمشغل وبالوقود", "OWNER"),
    ("EG", "EQP-MIXER-L"): (600, "EGP", "لليوم، بالمشغل وبالوقود", "OWNER"),
    ("EG", "EQP-VIBRATOR"): (150, "EGP", "لليوم", "OWNER"),
    ("SA", "MAT-HMA"): (230, "SAR", "للطن من المحطة، سعر 2026-06", "OWNER"),
    ("SA", "MAT-TACK"): (2000 / 1000, "SAR", "2000 للطن (جدول البيتومين من mbi-lab)", "mbi-lab"),
    ("SA", "LAB-FOREMAN"): (450, "SAR", "لليوم، تكلفة كاملة", "OWNER"),
    ("SA", "LAB-HELPER"): (150, "SAR", "لليوم، تكلفة كاملة", "OWNER"),
    ("SA", "EQP-PAVER"): (3200, "SAR", "لليوم، بالمشغل بدون وقود", "OWNER"),
    ("SA", "EQP-ROLLER-T"): (1400, "SAR", "لليوم، بالمشغل بدون وقود", "OWNER"),
    ("SA", "EQP-ROLLER-P"): (1300, "SAR", "لليوم، بالمشغل بدون وقود", "OWNER"),
    ("SA", "SUB-HAUL"): (15, "SAR", "للطن", "OWNER"),
}

DIESEL_SA = 1.66          # SAR per litre, from mbi-lab's diesel table (example)
HOURS_PER_DAY = {"EG": 8, "SA": 8}  # T_COUNTRY_PARAMS
OVERHEAD = {"EG": 0.10, "SA": 0.10}  # T_COUNTRY_PARAMS
PROFIT = {"EG": 0.10, "SA": 0.10}    # T_COUNTRY_PARAMS
USD_PER = {"SAR": 1 / 3.75}          # T_EXCHANGE_RATES: 1 USD = 3.75 SAR
HMA_INDEX = (100.0, 102.0)           # T_COST_INDICES SA materials, 2026-06 -> 2026-09 (example)
HMA_DENSITY = 2.35                   # T_UNIT_CONVERSIONS: t per m3
TACK_DENSITY = 1.0                   # kg per litre


def price(country, code):
    return PRICES[(country, code)][0]


def crew_day(country, members, fuel_lph=0.0):
    """members: [(resource, qty)]; fuel in litres per hour for machines hired without fuel."""
    labour = sum(q * price(country, r) for r, q in members if r.startswith("LAB"))
    equip = sum(q * price(country, r) for r, q in members if r.startswith("EQP"))
    fuel = fuel_lph * HOURS_PER_DAY[country] * DIESEL_SA if fuel_lph else 0.0
    return labour, equip, fuel


def line(kind, label, calc, value, tables):
    return {"kind": kind, "label": label, "calc": calc, "value": round(value, 2), "tables": tables}


def money(x):
    return f"{x:,.2f}"


examples = []

# ---------------------------------------------------------------- 1. plastering, Egypt
lab, eq, _ = crew_day("EG", [("LAB-PLASTERER", 1), ("LAB-HELPER", 1), ("EQP-MIXER-S", 1)])
out = 20
cement = 8 * price("EG", "MAT-CEMENT") * 1.05
sand = 0.025 * price("EG", "MAT-SAND") * 1.10
lines = [
    line("MATERIAL", "أسمنت", "8 كجم × 4.20 × 1.05 هالك", cement, ["T_ASSEMBLY_LINES", "T_RESOURCE_PRICES"]),
    line("MATERIAL", "رمل", "0.025 م³ × 400 × 1.10 هالك", sand, ["T_ASSEMBLY_LINES", "T_RESOURCE_PRICES"]),
    line("LABOR", "طاقم المحارة: عمالة", f"(600 + 350) ÷ {out} م²/يوم", lab / out, ["T_ASSEMBLIES", "T_PRODUCTIVITY", "T_RESOURCE_PRICES"]),
    line("EQUIPMENT", "طاقم المحارة: خلاطة", f"200 ÷ {out} م²/يوم", eq / out, ["T_ASSEMBLIES", "T_PRODUCTIVITY", "T_RESOURCE_PRICES"]),
]
direct = sum(l["value"] for l in lines)
assert abs(direct - 103.78) < 0.005, direct
examples.append({
    "id": "plaster", "tab": "محارة داخلية", "unit": "م²", "country": "مصر", "ccy": "EGP",
    "title": "محارة داخلية للحوائط، للمتر المربع",
    "codes": {"OWNER": "RX-09-020", "MASTERFORMAT": "09 20 00", "UNICLASS": None},
    "lines": lines, "direct": round(direct, 2),
    "oh": OVERHEAD["EG"], "profit": PROFIT["EG"],
    "notes": ["الإنتاجية تهبط إلى 16 م²/يوم فوق ارتفاع 3 م: صف شرط في جدول الإنتاجية، والسعر يُعاد حسابه بلا بند جديد."],
    "rows": {
        "T_CLASSIFICATION": ["09 التشطيبات › 09.20 المحارة"],
        "T_RESOURCES": ["MAT-CEMENT", "MAT-SAND", "LAB-PLASTERER", "LAB-HELPER", "EQP-MIXER-S"],
        "T_RESOURCE_PRICES": ["5 صفوف، مصر، 2026-12"],
        "T_ASSEMBLIES": ["CR-PLASTER (طاقم)", "IT-PLASTER-INT (بند)"],
        "T_ASSEMBLY_LINES": ["3 أسطر للطاقم", "3 أسطر للبند"],
        "T_PRODUCTIVITY": ["20 م²/يوم عادي", "16 م²/يوم فوق 3 م"],
        "T_COUNTRY_PARAMS": ["مصر: مصاريف 10٪، ربح 10٪"],
    },
})

# ---------------------------------------------------------------- 2. RC columns, Egypt
mix = (350 * price("EG", "MAT-CEMENT") + 0.4 * price("EG", "MAT-SAND")
       + 0.8 * price("EG", "MAT-GRAVEL") + 0.18 * price("EG", "MAT-WATER"))
assert abs(mix - 2115.40) < 0.005, mix
lab_c, eq_c, _ = crew_day("EG", [("LAB-FOREMAN", 1), ("LAB-HELPER", 6), ("EQP-MIXER-L", 1), ("EQP-VIBRATOR", 1)])
out_c = 12
lab_s, _, _ = crew_day("EG", [("LAB-STEELFIXER", 1), ("LAB-HELPER", 1)])
rebar_t = 0.15
lines = [
    line("MATERIAL", "خلطة C30 (وصفة فرعية MIX-C30)", "1.00 م³ × 2,115.40 × 1.05 هالك", mix * 1.05, ["T_ASSEMBLIES", "T_ASSEMBLY_LINES"]),
    line("MATERIAL", "حديد تسليح", "0.15 طن × 40,000 × 1.03 هالك", rebar_t * price("EG", "MAT-REBAR") * 1.03, ["T_ASSEMBLY_LINES", "T_RESOURCE_PRICES"]),
    line("LABOR", "طاقم الصب: عمالة", f"(900 + 6 × 350) ÷ {out_c} م³/يوم", lab_c / out_c, ["T_ASSEMBLIES", "T_PRODUCTIVITY"]),
    line("EQUIPMENT", "طاقم الصب: خلاطة + هزاز", f"(600 + 150) ÷ {out_c} م³/يوم", eq_c / out_c, ["T_ASSEMBLIES", "T_PRODUCTIVITY"]),
    line("LABOR", "طاقم الحدادة", "0.15 طن ÷ 1 طن/يوم × (700 + 350)", rebar_t * lab_s, ["T_ASSEMBLIES", "T_PRODUCTIVITY"]),
]
direct = sum(l["value"] for l in lines)
assert abs(direct - 8871.17) < 0.005, direct
examples.append({
    "id": "concrete", "tab": "خرسانة أعمدة", "unit": "م³", "country": "مصر", "ccy": "EGP",
    "title": "خرسانة مسلحة C30 للأعمدة، للمتر المكعب (الشدة بند مستقل)",
    "codes": {"OWNER": "RX-03-310", "MASTERFORMAT": "03 30 00", "UNICLASS": None},
    "lines": lines, "direct": round(direct, 2),
    "oh": OVERHEAD["EG"], "profit": PROFIT["EG"],
    "notes": [
        "الخلطة MIX-C30 وصفة فرعية: 350 كجم أسمنت + 0.4 م³ رمل + 0.8 م³ سن + 0.18 م³ مياه = 2,115.40 جنيه للمتر. تُعرَّف مرة وتُستخدم في كل بنود الخرسانة.",
        "لو استُبدلت بخرسانة جاهزة: سطر واحد يتغير في الوصفة، والباقي كما هو.",
    ],
    "rows": {
        "T_CLASSIFICATION": ["03 الخرسانة › 03.30 خرسانة مصبوبة بالموقع"],
        "T_RESOURCES": ["MAT-CEMENT", "MAT-SAND", "MAT-GRAVEL", "MAT-WATER", "MAT-REBAR", "LAB-FOREMAN", "LAB-STEELFIXER", "LAB-HELPER", "EQP-MIXER-L", "EQP-VIBRATOR"],
        "T_RESOURCE_PRICES": ["10 صفوف، مصر، 2026-12"],
        "T_ASSEMBLIES": ["MIX-C30 (وصفة فرعية)", "CR-CONCRETE (طاقم)", "CR-STEEL (طاقم)", "IT-RC-COLUMN (بند)"],
        "T_ASSEMBLY_LINES": ["4 أسطر للخلطة", "4 للطاقمين", "4 للبند"],
        "T_PRODUCTIVITY": ["الصب 12 م³/يوم", "الحدادة 1 طن/يوم"],
        "T_COUNTRY_PARAMS": ["مصر: مصاريف 10٪، ربح 10٪"],
    },
})

# ---------------------------------------------------------------- 3. asphalt wearing course, Saudi Arabia
thick = 0.05
hma_t = thick * HMA_DENSITY * 1.03
hma = hma_t * price("SA", "MAT-HMA") * HMA_INDEX[1] / HMA_INDEX[0]
tack = 0.5 * TACK_DENSITY * price("SA", "MAT-TACK")
fuel_lph = 20 + 10 + 10
lab_p, eq_p, fuel_p = crew_day("SA", [("LAB-FOREMAN", 1), ("LAB-HELPER", 6), ("EQP-PAVER", 1), ("EQP-ROLLER-T", 1), ("EQP-ROLLER-P", 1)], fuel_lph)
assert abs(fuel_p - 531.20) < 0.005, fuel_p
out_p = 4000
haul = hma_t * price("SA", "SUB-HAUL")
lines = [
    line("MATERIAL", "خلطة أسفلتية", "0.05 م × 2.35 طن/م³ × 1.03 هالك × 230 × (102 ÷ 100 مؤشر)", hma, ["T_UNIT_CONVERSIONS", "T_RESOURCE_PRICES", "T_COST_INDICES"]),
    line("MATERIAL", "طبقة لاصقة", "0.5 لتر × 1.0 كجم/لتر × 2.00 للكجم", tack, ["T_SOURCE_MAP", "T_RESOURCE_PRICES"]),
    line("LABOR", "طاقم الرصف: عمالة", f"(450 + 6 × 150) ÷ {out_p:,} م²/يوم", lab_p / out_p, ["T_ASSEMBLIES", "T_PRODUCTIVITY"]),
    line("EQUIPMENT", "طاقم الرصف: فرادة + هراسان", f"(3,200 + 1,400 + 1,300) ÷ {out_p:,}", eq_p / out_p, ["T_ASSEMBLIES", "T_PRODUCTIVITY"]),
    line("EQUIPMENT", "وقود المعدات", f"40 لتر/س × 8 س × 1.66 ÷ {out_p:,}", fuel_p / out_p, ["T_RESOURCES", "T_SOURCE_MAP", "T_COUNTRY_PARAMS"]),
    line("SUBCONTRACT", "نقل الخلطة", "0.121 طن × 15 للطن", haul, ["T_RESOURCE_PRICES"]),
]
direct = sum(l["value"] for l in lines)
assert abs(direct - 33.16) < 0.005, direct
examples.append({
    "id": "road", "tab": "أسفلت طرق", "unit": "م²", "country": "السعودية", "ccy": "SAR",
    "title": "طبقة سطحية أسفلتية سمك 5 سم، للمتر المربع",
    "codes": {"OWNER": "RX-32-121", "MASTERFORMAT": "32 12 16", "UNICLASS": None},
    "lines": lines, "direct": round(direct, 2),
    "oh": OVERHEAD["SA"], "profit": PROFIT["SA"], "usd": USD_PER["SAR"],
    "notes": [
        "سعر الخلطة مسجل في 2026-06؛ مؤشر المواد السعودي (مثل مؤشر الهيئة العامة للإحصاء) رفعه إلى 2026-09 بنسبة 102 ÷ 100.",
        "الوقود لم يُدخل يدوياً: استهلاك كل معدة من جدول الموارد × سعر الديزل من جدول mbi-lab × ساعات اليوم من معاملات الدولة.",
    ],
    "rows": {
        "T_CLASSIFICATION": ["32 الأعمال الخارجية › 32.12 الرصف المرن"],
        "T_RESOURCES": ["MAT-HMA", "MAT-TACK", "LAB-FOREMAN", "LAB-HELPER", "EQP-PAVER", "EQP-ROLLER-T", "EQP-ROLLER-P", "SUB-HAUL"],
        "T_RESOURCE_PRICES": ["8 صفوف، السعودية"],
        "T_SOURCE_MAP": ["جدول البيتومين ← MAT-TACK", "جدول الديزل ← وقود المعدات"],
        "T_UNIT_CONVERSIONS": ["كثافة الأسفلت 2.35 طن/م³"],
        "T_ASSEMBLIES": ["CR-PAVING (طاقم)", "IT-ASPH-WEAR-50 (بند)"],
        "T_ASSEMBLY_LINES": ["5 أسطر للطاقم", "4 أسطر للبند"],
        "T_PRODUCTIVITY": ["4,000 م²/يوم"],
        "T_COST_INDICES": ["السعودية، مواد، 2026-06 = 100، 2026-09 = 102"],
        "T_COUNTRY_PARAMS": ["السعودية: 8 ساعات/يوم، مصاريف 10٪، ربح 10٪"],
        "T_EXCHANGE_RATES": ["1 دولار = 3.75 ريال"],
    },
})

for ex in examples:
    ex["total"] = round(ex["direct"] * (1 + ex["oh"]) * (1 + ex["profit"]), 2)
    shares = {}
    for l in ex["lines"]:
        shares[l["kind"]] = shares.get(l["kind"], 0) + l["value"]
    ex["shares"] = {k: round(v / ex["direct"] * 100, 1) for k, v in shares.items()}
    assert abs(sum(l["value"] for l in ex["lines"]) - ex["direct"]) < 0.011
assert examples[0]["total"] == 125.57, examples[0]["total"]
assert examples[1]["total"] == 10734.12, examples[1]["total"]
assert examples[2]["total"] == 40.12, examples[2]["total"]
assert round(examples[2]["total"] * USD_PER["SAR"], 2) == 10.70

html = (HERE / "template.html").read_text(encoding="utf-8")
html = html.replace("/*DATA*/null", json.dumps(examples, ensure_ascii=False))
(HERE / "index.html").write_text(html, encoding="utf-8", newline="\n")
print("index.html written:", [(e["id"], e["direct"], e["total"]) for e in examples])
