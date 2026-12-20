# ExportService — Test Checklist

> اختبار شامل لكل خاصية يدعمها ExportService.  
> أنشئ entity اسمها `T_TEST_EXPORT` بالإعدادات أدناه ثم نفّذ الاختبار.

---

## 1. إعداد SYS_DEFINITIONS

| Column | Value |
|---|---|
| ENTITY_KEY | `T_TEST_EXPORT` |
| DISPLAY_NAME | `اختبار التصدير` |
| ENTITY_TYPE | `REFERENCE` |
| LICENSE_TIER | `Free` |
| IS_ACTIVE | `true` |
| IS_VISIBLE | `true` |
| UX_CONFIG | `{"TabColor":"#FF6600","Direction":"RTL","FreezePanes":"C2","ZoomLevel":85,"ShowGridlines":false}` |
| SYS_CONFIG | `{"AllowEdit":false}` |
| EXPORT_CONFIG | `{"FooterText":"هذا اختبار شامل — Source: Test 2025","FooterStyle":"Warning"}` |

---

## 2. إعداد SYS_SCHEMA_RULES

### 2.1 الأعمدة

| # | ATTRIBUTE_KEY | DISPLAY_HEADER | DATA_TYPE | ORDINAL | IS_PK | IS_VISIBLE | UX_CONFIG | LOGIC_CONFIG |
|---|---|---|---|---|---|---|---|---|
| 1 | `ITEM_CODE` | الكود | TEXT | 10 | ✅ | ✅ | `{"Width":12,"Align":"Left","HeaderColor":"#70AD47"}` | — |
| 2 | `ITEM_NAME` | اسم البند | TEXT | 20 | — | ✅ | `{"Width":30,"Align":"Right","WrapText":true}` | — |
| 3 | `UNIT` | الوحدة | TEXT | 30 | — | ✅ | `{"Width":8,"Align":"Center"}` | `{"ListSource":"Distinct"}` |
| 4 | `UNIT_PRICE` | سعر الوحدة | DECIMAL | 40 | — | ✅ | `{"$preset":"COL_PRICE"}` | `{"Min":0,"Max":999999}` |
| 5 | `CURRENCY` | العملة | TEXT | 50 | — | ✅ | `{"Width":10,"Align":"Center"}` | `{"ListSource":"Static","ListItems":"SAR,USD,EUR,EGP,AED","ListStrict":true}` |
| 6 | `STATUS` | الحالة | TEXT | 60 | — | ✅ | `{"Width":12,"Align":"Center","HeaderColor":"#FFC000"}` | `{"ListSource":"Static","ListItems":"Active,Pending,Closed","ListStrict":false}` |
| 7 | `QTY` | الكمية | INT | 70 | — | ✅ | — | `{"Min":1}` |
| 8 | `RATE_PCT` | النسبة | PERCENTAGE | 80 | — | ✅ | `{"Format":"0.0%"}` | `{"Min":0,"Max":100}` |
| 9 | `DATE_ADDED` | التاريخ | DATE | 90 | — | ✅ | `{"$preset":"COL_DATE"}` | — |
| 10 | `IS_APPROVED` | معتمد | BOOL | 100 | — | ✅ | `{"$preset":"COL_BOOL"}` | — |
| 11 | `INTERNAL_ID` | معرف داخلي | TEXT | 110 | — | ❌ | — | — |
| 12 | `NOTES` | ملاحظات | TEXT | 120 | — | ✅ | `{"Width":35,"WrapText":true}` | — |

### 2.2 ملاحظات

- العمود `INTERNAL_ID` له `IS_VISIBLE = false` — يجب أن لا يظهر في Excel
- العمود `UNIT` يستخدم `Distinct` — القيم تُستخرج من البيانات تلقائياً
- العمود `CURRENCY` يستخدم `Static` مع `ListStrict = true` — يرفض القيم غير الموجودة
- العمود `STATUS` يستخدم `Static` مع `ListStrict = false` — تحذير فقط

---

## 3. بيانات الاختبار

| ITEM_CODE | ITEM_NAME | UNIT | UNIT_PRICE | CURRENCY | STATUS | QTY | RATE_PCT | DATE_ADDED | IS_APPROVED | INTERNAL_ID | NOTES |
|---|---|---|---|---|---|---|---|---|---|---|---|
| MAT-001 | أسمنت بورتلاندي عادي | ton | 450.00 | SAR | Active | 100 | 0.15 | 2025-01-15 | 1 | SYS-001 | ملاحظة طويلة للاختبار لمعرفة هل WrapText يعمل بشكل صحيح |
| MAT-002 | حديد تسليح 12 مم | ton | 3200.50 | SAR | Active | 50 | 0.22 | 2025-02-20 | 1 | SYS-002 | |
| MAT-003 | رمل ناعم مغسول | m³ | 85.00 | SAR | Pending | 200 | 0.05 | 2025-03-10 | 0 | SYS-003 | يحتاج مراجعة السعر |
| MAT-004 | خشب موسكي 2×4 | m² | 120.75 | EGP | Closed | 75 | 0.10 | 2025-04-01 | 0 | SYS-004 | |
| MAT-005 | بلاط سيراميك 60×60 | m² | 55.00 | USD | Active | 500 | 0.08 | 2025-05-15 | 1 | SYS-005 | جودة عالية - درجة أولى |

---

## 4. Checklist — خصائص الشيت (Table Level)

| # | الخاصية | المصدر | المتوقع | ✓ |
|---|---|---|---|---|
| 1 | Sheet Name | DISPLAY_NAME | `اختبار التصدير` | ☐ |
| 2 | Tab Color | UX_CONFIG.TabColor | برتقالي `#FF6600` | ☐ |
| 3 | Direction | UX_CONFIG.Direction | RTL (من اليمين لليسار) | ☐ |
| 4 | Zoom Level | UX_CONFIG.ZoomLevel | 85% | ☐ |
| 5 | Gridlines | UX_CONFIG.ShowGridlines | مخفية | ☐ |
| 6 | Freeze Panes | UX_CONFIG.FreezePanes | صف 1 + عمودين A,B مجمّدين (C2) | ☐ |
| 7 | Protection | SYS_CONFIG.AllowEdit | الشيت محمي — لا يمكن تعديل الخلايا | ☐ |
| 8 | Sort while protected | — | الفرز يعمل رغم الحماية | ☐ |
| 9 | Filter while protected | — | الفلترة تعمل رغم الحماية | ☐ |

---

## 5. Checklist — الجدول (ListObject)

| # | الخاصية | المتوقع | ✓ |
|---|---|---|---|
| 10 | Table created | البيانات داخل Excel Table (مش range عادي) | ☐ |
| 11 | Table name | `T_TEST_EXPORT` | ☐ |
| 12 | Table style | `TableStyleMedium2` — header أزرق + banded rows | ☐ |
| 13 | AutoFilter | dropdown arrows على كل عمود | ☐ |
| 14 | Banded rows | ألوان متبادلة (فاتح/غامق) تلقائياً | ☐ |

---

## 6. Checklist — Header Colors

| # | العمود | المصدر | المتوقع | ✓ |
|---|---|---|---|---|
| 15 | الكود | HeaderColor `#70AD47` | خلفية خضراء + خط أبيض | ☐ |
| 16 | الحالة | HeaderColor `#FFC000` | خلفية صفراء + خط أسود | ☐ |
| 17 | باقي الأعمدة | TableStyle default | أزرق (من TableStyleMedium2) | ☐ |
| 18 | Header font | TableStyle | Bold (من الجدول — بدون كود يدوي) | ☐ |

---

## 7. Checklist — Column Width

| # | العمود | المصدر | المتوقع | ✓ |
|---|---|---|---|---|
| 19 | الكود | Width: 12 | 12 حرف | ☐ |
| 20 | اسم البند | Width: 30 | 30 حرف | ☐ |
| 21 | الوحدة | Width: 8 | 8 حرف | ☐ |
| 22 | سعر الوحدة | COL_PRICE preset (15) | 15 حرف | ☐ |
| 23 | العملة | Width: 10 | 10 حرف | ☐ |
| 24 | الحالة | Width: 12 | 12 حرف | ☐ |
| 25 | الكمية | Default INT (10) | 10 حرف | ☐ |
| 26 | النسبة | Default PERCENTAGE (14) | 14 حرف | ☐ |
| 27 | التاريخ | COL_DATE preset (12) | 12 حرف | ☐ |
| 28 | معتمد | COL_BOOL preset (8) | 8 حرف | ☐ |
| 29 | ملاحظات | Width: 35 | 35 حرف | ☐ |

---

## 8. Checklist — Alignment

| # | العمود | المصدر | المتوقع | ✓ |
|---|---|---|---|---|
| 30 | الكود | Align: Left | ← Left | ☐ |
| 31 | اسم البند | Align: Right | → Right (عربي) | ☐ |
| 32 | الوحدة | Align: Center | ↔ Center | ☐ |
| 33 | سعر الوحدة | COL_PRICE (Right) | → Right | ☐ |
| 34 | العملة | Align: Center | ↔ Center | ☐ |
| 35 | الحالة | Align: Center | ↔ Center | ☐ |
| 36 | الكمية | Default INT (Right) | → Right | ☐ |
| 37 | النسبة | Default PERCENTAGE (Right) | → Right | ☐ |
| 38 | معتمد | Default BOOL (Center) | ↔ Center | ☐ |
| 39 | ملاحظات | Default TEXT (Left) | ← Left | ☐ |

---

## 9. Checklist — Number Format

| # | العمود | المصدر | Input | المتوقع | ✓ |
|---|---|---|---|---|---|
| 40 | سعر الوحدة | COL_PRICE (`#,##0.00`) | 3200.50 | `3,200.50` | ☐ |
| 41 | الكمية | Default INT (`#,##0`) | 500 | `500` | ☐ |
| 42 | النسبة | Custom (`0.0%`) | 0.15 | `15.0%` | ☐ |
| 43 | التاريخ | COL_DATE (`dd/MM/yyyy`) | 2025-01-15 | `15/01/2025` | ☐ |
| 44 | الكود | Default TEXT (`@`) | MAT-001 | `MAT-001` (text) | ☐ |

---

## 10. Checklist — Wrap Text

| # | العمود | المتوقع | ✓ |
|---|---|---|---|
| 45 | اسم البند | WrapText = true — النص الطويل يلتف | ☐ |
| 46 | ملاحظات | WrapText = true — النص الطويل يلتف | ☐ |
| 47 | الكود | WrapText غير محدد — النص لا يلتف | ☐ |

---

## 11. Checklist — BOOL Display

| # | Input | المتوقع | ✓ |
|---|---|---|---|
| 48 | `1` | `TRUE` | ☐ |
| 49 | `0` | `FALSE` | ☐ |
| 49b | other (e.g. `yes`) | shown as-is + WARN logged | ☐ |

---

## 12. Checklist — IS_VISIBLE

| # | العمود | IS_VISIBLE | المتوقع | ✓ |
|---|---|---|---|---|
| 50 | INTERNAL_ID | `false` | العمود لا يظهر في Excel نهائياً | ☐ |
| 51 | باقي الأعمدة | `true` | كل الأعمدة ظاهرة | ☐ |
| 52 | عدد الأعمدة | — | 11 عمود (12 - 1 مخفي) | ☐ |

---

## 13. Checklist — Min/Max Validation

> لاختبار Min/Max: أزل الحماية مؤقتاً (أو اختبر مع `AllowEdit: true`)

| # | العمود | Min | Max | اختبار | المتوقع | ✓ |
|---|---|---|---|---|---|---|
| 53 | سعر الوحدة | 0 | 999999 | أدخل `-5` | warning يظهر | ☐ |
| 54 | سعر الوحدة | 0 | 999999 | أدخل `1000000` | warning يظهر | ☐ |
| 55 | سعر الوحدة | 0 | 999999 | أدخل `500` | لا تحذير | ☐ |
| 56 | الكمية | 1 | — | أدخل `0` | warning يظهر | ☐ |
| 57 | الكمية | 1 | — | أدخل `10` | لا تحذير | ☐ |
| 58 | النسبة | 0 | 100 | أدخل `150` | warning يظهر | ☐ |
| 59 | النسبة | 0 | 100 | أدخل `50` | لا تحذير | ☐ |

---

## 14. Checklist — List Dropdowns

### 14.1 Static List — العملة (Strict)

| # | اختبار | المتوقع | ✓ |
|---|---|---|---|
| 60 | اضغط على خلية في عمود العملة | dropdown arrow يظهر | ☐ |
| 61 | افتح الـ dropdown | 5 خيارات: SAR, USD, EUR, EGP, AED | ☐ |
| 62 | اختر SAR | القيمة تتغير بدون خطأ | ☐ |
| 63 | اكتب يدوياً `GBP` | ❌ **Stop error** — الإدخال مرفوض | ☐ |
| 64 | Error title | يظهر "العملة" | ☐ |

### 14.2 Static List — الحالة (Warning)

| # | اختبار | المتوقع | ✓ |
|---|---|---|---|
| 65 | افتح الـ dropdown | 3 خيارات: Active, Pending, Closed | ☐ |
| 66 | اختر Pending | القيمة تتغير بدون خطأ | ☐ |
| 67 | اكتب يدوياً `Draft` | ⚠ **Warning** — تحذير لكن القيمة تُقبل | ☐ |

### 14.3 Distinct List — الوحدة

| # | اختبار | المتوقع | ✓ |
|---|---|---|---|
| 68 | افتح الـ dropdown | القيم المستخرجة: m², m³, ton (مرتبة أبجدياً) | ☐ |
| 69 | اختر m³ | القيمة تتغير بدون خطأ | ☐ |
| 70 | اكتب يدوياً `kg` | ⚠ Warning (ListStrict غير محدد = false) | ☐ |

---

## 15. Checklist — Footer

| # | الخاصية | المتوقع | ✓ |
|---|---|---|---|
| 71 | Footer text | `هذا اختبار شامل — Source: Test 2025` | ☐ |
| 72 | Footer position | صف فاضي بعد آخر صف بيانات ثم الـ footer | ☐ |
| 73 | Footer style | **Warning**: bold + orange color | ☐ |
| 74 | Footer merge | ممتد على كل الأعمدة | ☐ |

---

## 16. Checklist — Presets

| # | العمود | Preset | الخاصية | المتوقع | ✓ |
|---|---|---|---|---|---|
| 75 | سعر الوحدة | COL_PRICE | Width | 15 | ☐ |
| 76 | سعر الوحدة | COL_PRICE | Format | `#,##0.00` | ☐ |
| 77 | سعر الوحدة | COL_PRICE | Align | Right | ☐ |
| 78 | سعر الوحدة | COL_PRICE | HeaderColor | `#4472C4` (أزرق) | ☐ |
| 79 | التاريخ | COL_DATE | Width | 12 | ☐ |
| 80 | التاريخ | COL_DATE | Format | `dd/MM/yyyy` | ☐ |
| 81 | التاريخ | COL_DATE | HeaderColor | `#ED7D31` (برتقالي) | ☐ |
| 82 | معتمد | COL_BOOL | Width | 8 | ☐ |
| 83 | معتمد | COL_BOOL | HeaderColor | `#FFC000` (أصفر) | ☐ |

---

## 17. النتيجة النهائية

```
إجمالي الاختبارات: 83
نجح:  ___ / 83
فشل:  ___ / 83

الملاحظات:
───────────────────────────────────────
1. ___________________________________
2. ___________________________________
3. ___________________________________
```

---

## 18. شكل الشيت المتوقع

```
┌─────────────────────────────────────────────────────────────────────────────────────────────────┐
│ [Tab: ████ #FF6600]  Sheet: "اختبار التصدير"  │  Zoom: 85%  │  Gridlines: OFF  │  RTL ◄──    │
├─────────────────────────────────────────────────────────────────────────────────────────────────┤
│                                                                                                 │
│  ملاحظات │ معتمد │ التاريخ │ النسبة │ الكمية │ الحالة │ العملة │ سعر الوحدة │ الوحدة │ اسم البند │ الكود │
│  ─────── │ ───── │ ────── │ ────── │ ────── │ ────── │ ────── │ ────────── │ ────── │ ──────── │ ───── │
│  (35w)   │(8w)██ │(12w)███│ (14w)  │ (10w)  │(12w)██ │ (10w)  │ (15w)████ │ (8w)  │ (30w)    │(12w)█ │
│  Left    │Center │Center  │ Right  │ Right  │Center  │Center  │  Right     │Center │ Right    │ Left  │
│  Wrap    │       │        │  0.0%  │ #,##0  │  ▼list │ ▼list  │ #,##0.00  │▼list  │ Wrap     │       │
│          │ Yes   │15/01/25│ 15.0%  │   100  │Active  │  SAR   │   450.00  │ ton   │أسمنت..   │MAT-001│
│          │ Yes   │20/02/25│ 22.0%  │    50  │Active  │  SAR   │ 3,200.50  │ ton   │حديد..    │MAT-002│
│          │  No   │10/03/25│  5.0%  │   200  │Pending │  SAR   │    85.00  │  m³   │رمل..     │MAT-003│
│          │  No   │01/04/25│ 10.0%  │    75  │Closed  │  EGP   │   120.75  │  m²   │خشب..     │MAT-004│
│          │ Yes   │15/05/25│  8.0%  │   500  │Active  │  USD   │    55.00  │  m²   │بلاط..    │MAT-005│
│          │       │        │        │        │        │        │           │       │          │       │
│  هذا اختبار شامل — Source: Test 2025                                       [Bold Orange]       │
│                                                                                                 │
│  🔒 Protected (AllowEdit=false) — Sort ✓ Filter ✓ Edit ✗                                       │
│  ❄ Frozen: Row 1 + Columns A,B                                                                 │
│  INTERNAL_ID: NOT SHOWN (IS_VISIBLE=false)                                                     │
└─────────────────────────────────────────────────────────────────────────────────────────────────┘
```