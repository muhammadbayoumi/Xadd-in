# SYS_RIBBON_MENU — دليل المستخدم الكامل

## نظام القوائم الديناميكية في mbiXaddin

> هذا الدليل يشرح كيفية بناء قوائم Ribbon ديناميكية تتغير حسب الدولة المختارة،
> مع دعم التسلسل الهرمي والوراثة التلقائية للأسماء والأيقونات.

---

## الفهرس

1. [نظرة عامة](#1-نظرة-عامة)
2. [الأعمدة — شرح تفصيلي](#2-الأعمدة)
3. [المفاهيم الأساسية](#3-المفاهيم-الأساسية)
4. [أمثلة عملية](#4-أمثلة-عملية)
5. [سلسلة وراثة الأسماء](#5-سلسلة-وراثة-الأسماء)
6. [التكامل مع الجداول الأخرى](#6-التكامل-مع-الجداول-الأخرى)
7. [سيناريوهات متقدمة](#7-سيناريوهات-متقدمة)
8. [مرجع سريع](#8-مرجع-سريع)
9. [الأخطاء الشائعة](#9-الأخطاء-الشائعة)
10. [خارطة الطريق](#10-خارطة-الطريق)

---

## 1. نظرة عامة

### ما هو SYS_RIBBON_MENU؟

جدول في Google Sheet يتحكم في **كل زر يظهر في قائمة Data** بالـ Ribbon.
تعديل الجدول + Sync = الأزرار تتغير فوراً. بدون كود. بدون deployment.

### ماذا يحل؟

| المشكلة | الحل |
|---------|------|
| أزرار ثابتة في الكود (Bitumen, Diesel) | أزرار ديناميكية من Google Sheet |
| كل الدول ترى نفس الأزرار | كل دولة ترى أزرارها فقط |
| إضافة زر = تعديل كود + deployment | إضافة زر = صف في Google Sheet |
| لا يوجد تنظيم هرمي | قوائم متداخلة بلا حدود |
| GARB BOQ (مصر) يظهر للسعودية | يظهر فقط عند اختيار مصر |

### كيف يعمل النظام؟

```
┌──────────────────┐     ┌──────────────┐     ┌──────────────┐
│   Google Sheet   │────▶│  SQLite DB   │────▶│    Ribbon    │
│ SYS_RIBBON_MENU  │ Sync│SYS_RIBBON_MENU│Read │ Dynamic Menu │
└──────────────────┘     └──────────────┘     └──────────────┘
                                                     │
                                              User clicks button
                                                     │
                                                     ▼
                                            ActionRouter.Execute()
                                                     │
                                          ┌──────────┴──────────┐
                                          │                     │
                                    ExportEntity         DownloadService
                                          │                     │
                                    ExportService         DownloadEngine
                                          │
                                  ┌───────┴───────┐
                                  │               │
                              Full Table    ExportView
                              "T_DIESEL"   "T_BITUMEN|EG"
                                              │
                                        WHERE Country='EGY'
```

---

## 2. الأعمدة

### جدول الأعمدة الكامل

| العمود | النوع | مطلوب | الافتراضي | الوصف |
|--------|-------|-------|-----------|-------|
| ITEM_KEY | TEXT | 🔴 نعم | — | معرّف فريد. بادئة `btn_` للأزرار، `mnu_` للقوائم |
| REGION | TEXT | 🔴 نعم | GLOBAL | أكواد الدول: `GLOBAL` / `EG` / `SA` / `EG,SA` |
| PARENT_KEY | TEXT | لا | null | null = مستوى أعلى. أو ITEM_KEY للأب |
| ORDER | INT | لا | 0 | ترتيب داخل الأب. استخدم فجوات: 10, 20, 30 |
| ACTION_CLASS | TEXT | 🔴 نعم | ExportEntity | نوع الإجراء عند الضغط |
| ACTION_TAG | TEXT | شرطي* | null | معرّف الهدف (entity/view/download) |
| LABEL | TEXT | لا | (يُورث) | اسم الزر. null = يرث تلقائياً |
| SCREEN_TIP | TEXT | لا | (يُورث) | عنوان التلميح. null = يرث تلقائياً |
| SUPER_TIP | TEXT | لا | (يُورث) | نص التلميح المفصّل. null = يرث تلقائياً |
| ICON | TEXT | لا | (يُورث) | أيقونة. null = يرث تلقائياً |
| IS_ACTIVE | BOOL | لا | true | false = مخفي من القائمة |

> *ACTION_TAG مطلوب لكل الأنواع ما عدا `Menu`

### تفصيل كل عمود

#### ITEM_KEY
```
القواعد:
  - فريد عالمياً (لا يتكرر)
  - UPPER_SNAKE_CASE
  - أقصى طول: 100 حرف
  - لا مسافات، لا أحرف خاصة ما عدا _

اصطلاحات التسمية:
  btn_   → زر عادي          btn_diesel, btn_bitumen_eg
  mnu_   → قائمة فرعية       mnu_materials, mnu_boq
  sep_   → فاصل (مستقبلي)   sep_after_materials

أمثلة:
  btn_bitumen_eg        ← زر بيتومين لمصر
  btn_bitumen_sa        ← زر بيتومين للسعودية
  mnu_materials         ← قائمة مواد
  mnu_boq               ← قائمة بنود
  btn_garb_boq          ← زر GARB BOQ
  btn_sheet_library     ← زر تحميل مكتبة الشيتات
```

#### REGION
```
القيم المتاحة:
  GLOBAL    → يظهر في كل الدول (الافتراضي)
  EG        → مصر فقط
  SA        → السعودية فقط
  AE        → الإمارات فقط
  IQ        → العراق فقط
  LY        → ليبيا فقط
  EG,SA     → مصر والسعودية
  EG,SA,AE  → مصر والسعودية والإمارات

القواعد:
  - أكواد ISO 3166-1 alpha-2 (حرفين كبيرين)
  - فاصلة بدون مسافات: "EG,SA" وليس "EG, SA"
  - GLOBAL = يظهر دائماً بغض النظر عن الاختيار
  - فارغ = يُعامل كـ GLOBAL

كيف يعمل الفلتر:
  المستخدم يختار "Egypt" من dropdown
  → النظام يعرض كل صف REGION = "EG" أو "GLOBAL"
  → باقي الصفوف مخفية

  المستخدم يختار "ALL"
  → النظام يعرض كل الصفوف بغض النظر عن REGION
```

#### PARENT_KEY
```
يُنشئ التسلسل الهرمي (الشجرة):

  null       → عنصر في المستوى الأعلى
  "mnu_boq"  → عنصر داخل قائمة mnu_boq

أمثلة:
  ITEM_KEY      PARENT_KEY     النتيجة
  ──────────────────────────────────────
  mnu_mats      (null)         قائمة رئيسية
  btn_bitumen   mnu_mats       داخل Materials
  btn_diesel    mnu_mats       داخل Materials
  mnu_boq       (null)         قائمة رئيسية
  btn_garb      mnu_boq        داخل BOQ
  mnu_roads     mnu_infra      قائمة داخل قائمة (3 مستويات)
  btn_asphalt   mnu_roads      داخل Roads (المستوى الثالث)

الشجرة:
  ├── Materials ▼
  │   ├── Bitumen
  │   └── Diesel
  ├── BOQ ▼
  │   └── GARB BOQ
  └── Infrastructure ▼
      └── Roads ▼
          └── Asphalt

قواعد مهمة:
  ✅ يمكن تعشيش بلا حدود (parent → child → grandchild → ...)
  ❌ لا يمكن أن يكون العنصر أب لنفسه (circular reference)
  🔄 القوائم الفارغة (بدون أطفال مرئيين) تختفي تلقائياً
```

#### ACTION_CLASS
```
يحدد ماذا يحصل عند الضغط على الزر:

  Menu           → حاوية فقط — تفتح قائمة فرعية (لا action)
  ExportEntity   → يصدّر جدول/view إلى Excel (الأكثر استخداماً)
  DownloadService→ يحمّل ملف عبر DownloadEngine
  OpenView       → يفتح TaskPane view

  مخصص:
  أي اسم كلاس مسجّل في ActionRouter يعمل تلقائياً.
  مثال: "PriceCompare" → ActionRouter.Execute("PriceCompare", tag)
```

#### ACTION_TAG
```
المعامل الذي يُمرر إلى الـ action handler:

  لـ ExportEntity:
    "T_DIESEL"          → تصدير الجدول كاملاً (كل الصفوف والأعمدة)
    "T_BITUMEN|EG"      → تصدير مع ExportView (VIEW_KEY=EG → WHERE filter)
    "T_GARB_BOQ|2021"   → تصدير مع ExportView (VIEW_KEY=2021)

  لـ DownloadService:
    "MBI_Sheet_Library"  → مفتاح التحميل في DownloadEngine
    "GARB_Template"      → مفتاح آخر

  لـ OpenView:
    "etl"                → فتح ETL Inspector
    "explorer"           → فتح Data Explorer

  لـ Menu:
    null أو فارغ         → القوائم لا تحتاج tag

الصيغة entity|view:
  "T_BITUMEN|EG" ينقسم إلى:
    EntityKey = "T_BITUMEN"
    ViewKey   = "EG"
  
  ExportService.RenderToSheet("T_BITUMEN", viewKey: "EG")
  → يقرأ SYS_EXPORT_VIEWS: WHERE_FILTER, COLUMNS, ALIASES
  → يطبّق الفلتر والأعمدة المحددة
```

#### LABEL / SCREEN_TIP / SUPER_TIP / ICON
```
كل هذه الأعمدة اختيارية — null يعني "ورّث تلقائياً".

سلسلة الوراثة (بالترتيب):
  1. SYS_RIBBON_MENU.[العمود]       ← إذا مكتوب → يُستخدم
  2. SYS_EXPORT_VIEWS.[العمود]      ← إذا TAG يحتوي | → يقرأ من view
  3. SYS_DEFINITIONS.RIBBON_CONFIG  ← fallback من entity
  4. SYS_DEFINITIONS.DISPLAY_NAME   ← آخر fallback لـ LABEL فقط
  5. ITEM_KEY                       ← آخر ملجأ (لا يحصل عملياً)

الأيقونات — صيغتان:
  "Mso:TableInsert"    → أيقونة Office مدمجة
  "fuel.svg"           → أيقونة مخصصة من IconService

أمثلة ScreenTip/SuperTip:
  SCREEN_TIP: "أسعار البيتومين"
  SUPER_TIP:  "بيانات محدثة أسبوعياً.\nالمصدر: هيئة الطرق والكباري."
  (الـ \n يُنشئ سطر جديد في التلميح)
```

---

## 3. المفاهيم الأساسية

### 3.1 أنواع العناصر

```
┌─────────────────────────────────────────────────────────────┐
│                                                              │
│  Menu Container (ACTION_CLASS = "Menu")                      │
│  ══════════════════════════════════════                      │
│  • لا يُنفّذ action عند الضغط                               │
│  • يفتح قائمة فرعية تحتوي أزرار أو قوائم أخرى             │
│  • يجب أن يكون له LABEL (لا يرث من entity)                 │
│  • ACTION_TAG = null                                        │
│  • يختفي تلقائياً إذا لا أطفال مرئيين                      │
│                                                              │
│  Button (ACTION_CLASS ≠ "Menu")                              │
│  ══════════════════════════════                              │
│  • يُنفّذ action عند الضغط                                  │
│  • ACTION_TAG مطلوب                                         │
│  • LABEL اختياري (يُورث إذا null)                           │
│  • يمكن أن يكون top-level أو داخل menu                     │
│                                                              │
└─────────────────────────────────────────────────────────────┘
```

### 3.2 الفلترة بالدولة

```
عند اختيار Egypt من dropdown:

الخطوة 1: فلترة الصفوف
  ✅ REGION = "GLOBAL"    → مرئي
  ✅ REGION = "EG"        → مرئي
  ✅ REGION = "EG,SA"     → مرئي (يحتوي EG)
  ❌ REGION = "SA"        → مخفي
  ❌ REGION = "AE"        → مخفي

الخطوة 2: بناء الشجرة من الصفوف المرئية فقط

الخطوة 3: إخفاء القوائم الفارغة
  إذا mnu_boq له أطفال بـ REGION=SA فقط
  وفي مصر لا أطفال مرئيين
  → mnu_boq يختفي تلقائياً

الخطوة 4: عرض القائمة النهائية
```

### 3.3 الوراثة التلقائية

```
┌─────────────────────────────────────────────────────────────┐
│  زر بـ LABEL = null و ACTION_TAG = "T_BITUMEN|EG"          │
│                                                              │
│  النظام يبحث:                                               │
│                                                              │
│  ① SYS_RIBBON_MENU.LABEL = null                             │
│     → لا شيء. نكمل...                                      │
│                                                              │
│  ② TAG يحتوي | → يبحث في SYS_EXPORT_VIEWS                  │
│     EntityKey = "T_BITUMEN", ViewKey = "EG"                 │
│     SYS_EXPORT_VIEWS.LABEL = "بيتومين مصر"                  │
│     → وجدناه! ✅                                            │
│                                                              │
│  النتيجة: الزر يظهر باسم "بيتومين مصر"                     │
│                                                              │
│  نفس المنطق لـ SCREEN_TIP, SUPER_TIP, ICON                 │
└─────────────────────────────────────────────────────────────┘
```

---

## 4. أمثلة عملية

### مثال 1: زر واحد بسيط — Diesel لكل الدول

```
SYS_DEFINITIONS:
  ENTITY_KEY = T_DIESEL
  DISPLAY_NAME = Diesel
  RIBBON_CONFIG = {"Label":"Diesel Fuel","ScreenTip":"Diesel prices","Icon":"Mso:ChartColumn"}

SYS_RIBBON_MENU:
  ITEM_KEY     | REGION | PARENT   | ORDER | ACTION_CLASS | ACTION_TAG | LABEL | ...
  btn_diesel   | GLOBAL | mnu_mats | 20    | ExportEntity | T_DIESEL   |       |

النتيجة:
  • يظهر في كل الدول
  • اسمه "Diesel Fuel" (من DEFINITIONS.RIBBON_CONFIG.Label)
  • عند الضغط: يصدّر T_DIESEL كاملاً
```

### مثال 2: نفس الجدول بأزرار مختلفة لكل دولة

```
SYS_EXPORT_VIEWS:
  ENTITY    | VIEW | LABEL          | WHERE_FILTER    | SCREEN_TIP     | ICON
  T_BITUMEN | EG   | بيتومين مصر     | Country='EGY'  | أسعار مصر       | eg.svg
  T_BITUMEN | SA   | بيتومين سعودي   | Country='SAU'  | أسعار السعودية   | sa.svg
  T_BITUMEN | AE   | بيتومين إماراتي  | Country='ARE'  | أسعار الإمارات   | ae.svg

SYS_RIBBON_MENU:
  ITEM_KEY      | REGION | PARENT   | ORDER | ACTION_CLASS | ACTION_TAG     | LABEL
  btn_bit_eg    | EG     | mnu_mats | 10    | ExportEntity | T_BITUMEN|EG   |
  btn_bit_sa    | SA     | mnu_mats | 10    | ExportEntity | T_BITUMEN|SA   |
  btn_bit_ae    | AE     | mnu_mats | 10    | ExportEntity | T_BITUMEN|AE   |

عند اختيار Egypt:
  [Materials ▼]
  ├── بيتومين مصر     ← LABEL ورث من EXPORT_VIEWS (VIEW_KEY=EG)
  └── Diesel Fuel     ← LABEL ورث من DEFINITIONS

عند اختيار Saudi:
  [Materials ▼]
  ├── بيتومين سعودي   ← LABEL ورث من EXPORT_VIEWS (VIEW_KEY=SA)
  └── Diesel Fuel

عند اختيار UAE:
  [Materials ▼]
  ├── بيتومين إماراتي  ← LABEL ورث من EXPORT_VIEWS (VIEW_KEY=AE)
  └── Diesel Fuel
```

### مثال 3: جدول خاص بدولة واحدة

```
SYS_DEFINITIONS:
  ENTITY_KEY = T_GARB_BOQ
  DISPLAY_NAME = GARB BOQ
  RIBBON_CONFIG = {"Label":"GARB BOQ","ScreenTip":"هيئة الطرق والكبارى","Icon":"Mso:TableDesign"}

SYS_RIBBON_MENU:
  ITEM_KEY    | REGION | PARENT  | ORDER | ACTION_CLASS | ACTION_TAG  | LABEL
  btn_garb    | EG     | mnu_boq | 10    | ExportEntity | T_GARB_BOQ  |

عند اختيار Egypt:  [BOQ ▼] → GARB BOQ ✅
عند اختيار Saudi:  [BOQ ▼] → (فارغ → القائمة تختفي!) ✅
```

### مثال 4: قائمة فرعية متداخلة (3 مستويات)

```
SYS_RIBBON_MENU:
  ITEM_KEY      | REGION | PARENT     | ORDER | ACTION_CLASS | ACTION_TAG  | LABEL
  mnu_infra     | GLOBAL |            | 30    | Menu         |             | Infrastructure
  mnu_roads     | GLOBAL | mnu_infra  | 10    | Menu         |             | Roads
  mnu_bridges   | GLOBAL | mnu_infra  | 20    | Menu         |             | Bridges
  btn_asphalt   | GLOBAL | mnu_roads  | 10    | ExportEntity | T_ASPHALT   |
  btn_gravel    | EG,SA  | mnu_roads  | 20    | ExportEntity | T_GRAVEL    |
  btn_sand      | EG     | mnu_roads  | 30    | ExportEntity | T_SAND      |
  btn_steel_br  | GLOBAL | mnu_bridges| 10    | ExportEntity | T_STEEL_BR  |
  btn_conc_br   | GLOBAL | mnu_bridges| 20    | ExportEntity | T_CONC_BR   |

عند اختيار Egypt:
  [Infrastructure ▼]
  ├── [Roads ▼]
  │   ├── Asphalt        ← GLOBAL
  │   ├── Gravel         ← EG,SA
  │   └── Sand           ← EG
  └── [Bridges ▼]
      ├── Steel Bridges  ← GLOBAL
      └── Concrete Br.   ← GLOBAL

عند اختيار UAE:
  [Infrastructure ▼]
  ├── [Roads ▼]
  │   └── Asphalt        ← GLOBAL (فقط!)
  └── [Bridges ▼]
      ├── Steel Bridges
      └── Concrete Br.
```

### مثال 5: زر تحميل ملف (ليس export)

```
SYS_RIBBON_MENU:
  ITEM_KEY      | REGION | PARENT | ORDER | ACTION_CLASS    | ACTION_TAG      | LABEL        | SCREEN_TIP
  btn_sheet_lib | GLOBAL |        | 50    | DownloadService | MBI_Sheet_Lib   | Sheet Library| Download formatted Excel files

عند الضغط:
  → ActionRouter.Execute("DownloadService", "MBI_Sheet_Lib")
  → DownloadEngine يحمّل الملف
  → ليس export بيانات — تحميل ملف Excel جاهز
```

### مثال 6: زر مخصص بـ LABEL صريح (يتجاوز الوراثة)

```
SYS_RIBBON_MENU:
  ITEM_KEY      | REGION | PARENT   | ORDER | ACTION_CLASS | ACTION_TAG    | LABEL          | SCREEN_TIP | ICON
  btn_promo_eg  | EG     | mnu_mats | 5     | ExportEntity | T_BITUMEN|EG  | عرض خاص مصر    | خصم 10%     | Mso:HappyFace

عند اختيار Egypt:
  [Materials ▼]
  ├── 😊 عرض خاص مصر   ← LABEL مكتوب صراحةً (لا وراثة)
  ├── بيتومين مصر       ← LABEL ورث من EXPORT_VIEWS
  └── Diesel Fuel       ← LABEL ورث من DEFINITIONS

  Tooltip: "خصم 10%" ← SCREEN_TIP مكتوب صراحةً
```

### مثال 7: جدول واحد بعدة Views في نفس الدولة

```
SYS_EXPORT_VIEWS:
  ENTITY      | VIEW    | LABEL         | WHERE_FILTER        | SCREEN_TIP
  T_GARB_BOQ  | 2018    | فئات 2018     | YEAR=2018           | أسعار قديمة
  T_GARB_BOQ  | 2021    | فئات 2021     | YEAR=2021           | أسعار محدثة
  T_GARB_BOQ  | 2024    | فئات 2024     | YEAR=2024           | أحدث الأسعار
  T_GARB_BOQ  | ALL     | كل الفئات     |                     | جميع السنوات
  T_GARB_BOQ  | EXPENSIVE| بنود غالية   | RATE_2024 > 5000    | بنود > 5000 جنيه

SYS_RIBBON_MENU:
  ITEM_KEY         | REGION | PARENT       | ORDER | ACTION_CLASS | ACTION_TAG        | LABEL
  mnu_garb         | EG     | mnu_boq      | 10    | Menu         |                   | GARB BOQ
  btn_garb_2024    | EG     | mnu_garb     | 10    | ExportEntity | T_GARB_BOQ|2024   |
  btn_garb_2021    | EG     | mnu_garb     | 20    | ExportEntity | T_GARB_BOQ|2021   |
  btn_garb_2018    | EG     | mnu_garb     | 30    | ExportEntity | T_GARB_BOQ|2018   |
  btn_garb_all     | EG     | mnu_garb     | 40    | ExportEntity | T_GARB_BOQ|ALL    |
  btn_garb_exp     | EG     | mnu_garb     | 50    | ExportEntity | T_GARB_BOQ|EXPENSIVE|

عند اختيار Egypt:
  [BOQ ▼]
  └── [GARB BOQ ▼]
      ├── فئات 2024      ← VIEW LABEL
      ├── فئات 2021
      ├── فئات 2018
      ├── كل الفئات
      └── بنود غالية      ← filtered: RATE > 5000
```

### مثال 8: زر يفتح view محدد مع linked entities

```
SYS_EXPORT_VIEWS:
  ENTITY      | VIEW  | LABEL       | WHERE_FILTER    | LINKED_VIEWS
  T_GARB_BOQ  | 2024  | فئات 2024   | YEAR=2024       | [{"EntityKey":"T_UNITS","ViewKey":"METRIC"}]

SYS_RIBBON_MENU:
  btn_garb_2024 | EG | mnu_garb | 10 | ExportEntity | T_GARB_BOQ|2024 |

عند الضغط:
  → ExportService.RenderToSheet("T_GARB_BOQ", viewKey: "2024")
  → Sheet 1: T_GARB_BOQ مع WHERE YEAR=2024
  → Sheet 2: T_UNITS مع VIEW_KEY=METRIC (linked automatically!)
  
  المستخدم يحصل على 2 sheets بضغطة واحدة ✅
```

### مثال 9: نفس الزر بتخصيص مختلف لكل دولة

```
SYS_RIBBON_MENU:
  ITEM_KEY      | REGION | PARENT   | ORDER | ACTION_CLASS | ACTION_TAG    | LABEL          | SCREEN_TIP
  btn_bit_eg    | EG     | mnu_mats | 10    | ExportEntity | T_BITUMEN|EG  | بيتومين         | أسعار الهيئة المصرية
  btn_bit_sa    | SA     | mnu_mats | 10    | ExportEntity | T_BITUMEN|SA  | Bitumen         | Saudi Aramco prices
  btn_bit_ae    | AE     | mnu_mats | 10    | ExportEntity | T_BITUMEN|AE  | بيتومين الإمارات | أسعار أدنوك

  مصر:    [Materials ▼] → "بيتومين"          tooltip: "أسعار الهيئة المصرية"
  سعودية: [Materials ▼] → "Bitumen"          tooltip: "Saudi Aramco prices"
  إمارات: [Materials ▼] → "بيتومين الإمارات"  tooltip: "أسعار أدنوك"

  نفس الجدول. نفس البيانات. عرض مختلف لكل دولة. ✅
```

### مثال 10: دولة جديدة (العراق) — بدون كود

```
الخطوة 1: أضف مصادر بيانات
  SYS_DATA_SOURCES:
    SRC_BITUMEN_IQ | T_BITUMEN | REGION=IQ | URL=https://...
    SRC_DIESEL_IQ  | T_DIESEL  | REGION=IQ | URL=https://...
    SRC_IRAQ_BOQ   | T_IRAQ_BOQ| REGION=IQ | URL=https://...

الخطوة 2: أضف تعريف للجدول الجديد
  SYS_DEFINITIONS:
    ENTITY_KEY=T_IRAQ_BOQ | DISPLAY_NAME=Iraq BOQ | RIBBON_CONFIG={"Label":"Iraq BOQ"}

الخطوة 3: أضف export views
  SYS_EXPORT_VIEWS:
    T_BITUMEN | IQ | بيتومين عراقي | Country='IRQ' | أسعار العراق | | iq.svg

الخطوة 4: أضف أزرار في SYS_RIBBON_MENU
  btn_bit_iq   | IQ | mnu_mats | 10 | ExportEntity | T_BITUMEN|IQ |     |
  btn_diesel_iq| IQ | mnu_mats | 20 | ExportEntity | T_DIESEL     |     |
  btn_iraq_boq | IQ | mnu_boq  | 10 | ExportEntity | T_IRAQ_BOQ   |     |

الخطوة 5: Sync

النتيجة:
  Region dropdown يظهر "IQ" تلقائياً ✅
  عند اختيار Iraq:
    [Materials ▼]
    ├── بيتومين عراقي   ← من EXPORT_VIEWS
    └── Diesel Fuel     ← GLOBAL
    [BOQ ▼]
    └── Iraq BOQ        ← من DEFINITIONS

  لم نلمس سطر كود واحد. ✅
```

---

## 5. سلسلة وراثة الأسماء

### مخطط الوراثة الكامل

```
لكل خاصية (LABEL, SCREEN_TIP, SUPER_TIP, ICON):

SYS_RIBBON_MENU.[الخاصية]
    │
    ├── مكتوب؟ → نعم → استخدمه ✅ (أولوية 1)
    │
    └── null → ACTION_TAG يحتوي "|" ؟
              │
              ├── نعم → SYS_EXPORT_VIEWS.[الخاصية]
              │         │
              │         ├── موجود؟ → نعم → استخدمه ✅ (أولوية 2)
              │         │
              │         └── null → SYS_DEFINITIONS.RIBBON_CONFIG.[الخاصية]
              │                   │
              │                   ├── موجود؟ → نعم → استخدمه ✅ (أولوية 3)
              │                   │
              │                   └── null → DISPLAY_NAME (لـ LABEL فقط)
              │                             │
              │                             └── null → ITEM_KEY (أولوية 5)
              │
              └── لا → SYS_DEFINITIONS.RIBBON_CONFIG.[الخاصية]
                       │
                       ├── موجود؟ → نعم → استخدمه ✅ (أولوية 3)
                       │
                       └── null → DISPLAY_NAME (لـ LABEL فقط)
                                 │
                                 └── null → ITEM_KEY (أولوية 5)
```

### جدول الأولويات

| الأولوية | المصدر | متى يُستخدم | مثال |
|----------|--------|-------------|------|
| 1 | SYS_RIBBON_MENU | دائماً إذا مكتوب | LABEL="عرض خاص" |
| 2 | SYS_EXPORT_VIEWS | إذا TAG يحتوي \| | TAG="T_BIT\|EG" → VIEW.LABEL |
| 3 | DEFINITIONS.RIBBON_CONFIG | fallback | RIBBON_CONFIG.Label |
| 4 | DEFINITIONS.DISPLAY_NAME | fallback لـ LABEL فقط | DISPLAY_NAME |
| 5 | ITEM_KEY | آخر ملجأ | "btn_bitumen_eg" |

---

## 6. التكامل مع الجداول الأخرى

### خريطة العلاقات

```
SYS_RIBBON_MENU
    │
    │ ACTION_TAG = "T_BITUMEN"
    │──────────────────────────▶ SYS_DEFINITIONS
    │                               │ RIBBON_CONFIG → Label, Icon, ScreenTip (fallback)
    │                               │ EXPORT_CONFIG → LinkedEntities (for full table export)
    │                               │
    │ ACTION_TAG = "T_BITUMEN|EG"   │
    │──────────────────────────▶ SYS_EXPORT_VIEWS
    │                               │ LABEL, SCREEN_TIP, SUPER_TIP, ICON (fallback)
    │                               │ WHERE_FILTER → row filtering
    │                               │ COLUMNS → column selection
    │                               │ ALIASES → column renaming
    │                               │ LINKED_VIEWS → linked sheets
    │                               │
    │ ACTION_CLASS                   │
    │──────────────────────────▶ ActionRouter
    │                               │ "ExportEntity" → ExportService
    │                               │ "DownloadService" → DownloadEngine
    │                               │ "OpenView" → TaskPaneManager
    │                               │
    │ REGION                        │
    │──────────────────────────▶ SYS_DATA_SOURCES.SOURCE_REGION
                                    │ regions extracted automatically
                                    │ dropdown populated from source regions
```

### من يفعل ماذا

```
┌──────────────────────┬────────────────────────────────────────┐
│ الجدول               │ المسؤولية                              │
├──────────────────────┼────────────────────────────────────────┤
│ SYS_RIBBON_MENU      │ أين يظهر الزر + في أي دولة            │
│ SYS_DEFINITIONS      │ ما هو الجدول + شكله الافتراضي          │
│ SYS_EXPORT_VIEWS     │ كيف يُصدّر + أي أعمدة + أي فلتر       │
│ SYS_DATA_SOURCES     │ من أين البيانات + أي دول متاحة         │
│ SYS_SCHEMA_RULES     │ أعمدة الجدول + أنواعها + خصائصها       │
│ SYS_DATA_MAP         │ كيف تُربط أعمدة المصدر بأعمدة الهدف   │
│ SYS_CONFIG_PRESETS   │ إعدادات مسبقة قابلة لإعادة الاستخدام   │
└──────────────────────┴────────────────────────────────────────┘
```

---

## 7. سيناريوهات متقدمة

### 7.1 زر يظهر في دولتين فقط

```
SYS_RIBBON_MENU:
  btn_sand | EG,SA | mnu_roads | 30 | ExportEntity | T_SAND |

  مصر: ✅ مرئي     سعودية: ✅ مرئي     إمارات: ❌ مخفي
```

### 7.2 نفس الـ entity بدون view وبدون فلتر — لكن بأسماء مختلفة

```
SYS_RIBBON_MENU:
  btn_mat_eg | EG | mnu_mats | 10 | ExportEntity | T_MATERIALS | مواد البناء    |
  btn_mat_sa | SA | mnu_mats | 10 | ExportEntity | T_MATERIALS | Building Mats  |

  نفس الجدول، نفس البيانات، اسم مختلف لكل دولة
```

### 7.3 قائمة تظهر فقط لدولة واحدة

```
SYS_RIBBON_MENU:
  mnu_garb     | EG | mnu_boq | 10 | Menu |        | GARB BOQ |
  btn_garb_2024| EG | mnu_garb| 10 | ExportEntity | T_GARB_BOQ|2024 |
  btn_garb_2021| EG | mnu_garb| 20 | ExportEntity | T_GARB_BOQ|2021 |

  مصر: [BOQ ▼] → [GARB BOQ ▼] → فئات 2024, فئات 2021
  سعودية: [BOQ ▼] → (فارغ → يختفي)
```

### 7.4 عدة أنواع actions في نفس القائمة

```
SYS_RIBBON_MENU:
  mnu_tools     | GLOBAL |        | 40 | Menu          |               | أدوات     |
  btn_export    | GLOBAL |mnu_tools| 10 | ExportEntity  | T_BITUMEN     | تصدير     |
  btn_download  | GLOBAL |mnu_tools| 20 | DownloadService| MBI_Template | تحميل     |
  btn_etl       | GLOBAL |mnu_tools| 30 | OpenView      | etl           | ETL       |

  [أدوات ▼]
  ├── تصدير      ← يصدّر بيانات
  ├── تحميل      ← يحمّل ملف
  └── ETL        ← يفتح TaskPane
```

### 7.5 إخفاء مؤقت لزر (بدون حذف)

```
قبل:
  btn_special | EG | mnu_mats | 5 | ExportEntity | T_SPECIAL | | | | | 1

بعد (أخفيه):
  btn_special | EG | mnu_mats | 5 | ExportEntity | T_SPECIAL | | | | | 0
                                                                       ↑
                                                                IS_ACTIVE = false
  
  الزر يختفي من القائمة لكن الصف يبقى في Google Sheet
  لإعادته: غيّر IS_ACTIVE إلى 1 وامسح Sync
```

### 7.6 تغيير ترتيب الأزرار

```
الترتيب الحالي:
  btn_bitumen  | ORDER=10  → أول
  btn_diesel   | ORDER=20  → ثاني
  btn_sand     | ORDER=30  → ثالث

أريد Sand أولاً:
  btn_sand     | ORDER=5   → أول (أقل رقم)
  btn_bitumen  | ORDER=10  → ثاني
  btn_diesel   | ORDER=20  → ثالث

أو أريد إضافة زر بين Bitumen و Diesel:
  btn_bitumen  | ORDER=10
  btn_NEW      | ORDER=15  ← في الفجوة
  btn_diesel   | ORDER=20
```

### 7.7 Region dropdown يُملأ تلقائياً

```
لا تحتاج جدول مرجعي للدول!

النظام يفحص SYS_DATA_SOURCES.SOURCE_REGION:
  SRC_BIT_EG → REGION=EG
  SRC_BIT_SA → REGION=SA
  SRC_BIT_AE → REGION=AE
  SRC_DIESEL_IQ → REGION=IQ

Region dropdown يعرض: ALL, AE, EG, IQ, SA
  (مستخرج تلقائياً + مرتب أبجدياً)

إضافة دولة جديدة:
  أضف مصدر بـ SOURCE_REGION="LY"
  → Sync
  → "LY" يظهر في dropdown تلقائياً
```

---

## 8. مرجع سريع

### ACTION_CLASS المتاحة

| القيمة | الوصف | ACTION_TAG مطلوب؟ |
|--------|-------|-------------------|
| Menu | حاوية قائمة فرعية | لا |
| ExportEntity | تصدير جدول/view إلى Excel | نعم |
| DownloadService | تحميل ملف | نعم |
| OpenView | فتح TaskPane | نعم |
| (أي كلاس مخصص) | أي action في ActionRouter | نعم |

### ACTION_TAG — الصيغ المتاحة

| الصيغة | المعنى | مثال |
|--------|--------|------|
| ENTITY_KEY | جدول كامل | T_DIESEL |
| ENTITY_KEY\|VIEW_KEY | جدول + view (فلتر + أعمدة) | T_BITUMEN\|EG |
| أي نص | مفتاح مخصص للـ action | MBI_Sheet_Lib |

### ICON — الصيغ المتاحة

| الصيغة | المعنى | مثال |
|--------|--------|------|
| Mso:ImageId | أيقونة Office مدمجة | Mso:TableInsert |
| filename.svg | أيقونة مخصصة من IconService | fuel.svg |
| (فارغ) | يرث أو يستخدم الافتراضي | |

### أيقونات Office شائعة

```
Mso:TableInsert           جدول
Mso:TableDesign           تصميم جدول
Mso:ChartColumnClustered  رسم بياني
Mso:DatabaseOpen          قاعدة بيانات
Mso:FileOpen              فتح ملف
Mso:RefreshAll            تحديث
Mso:ExportExcel           تصدير Excel
Mso:PivotTableReport      Pivot
Mso:QueryAppend           استعلام
Mso:HappyFace             وجه سعيد
Mso:Copy                  نسخ
Mso:Paste                 لصق
```

---

## 9. الأخطاء الشائعة

### خطأ 1: Menu بدون LABEL

```
❌ خطأ:
  mnu_boq | GLOBAL | | 20 | Menu | | |
  (LABEL فارغ → القائمة بدون اسم!)

✅ صحيح:
  mnu_boq | GLOBAL | | 20 | Menu | | BOQ |
  (Menu يجب أن يكون له LABEL دائماً)
```

### خطأ 2: Button بدون ACTION_TAG

```
❌ خطأ:
  btn_diesel | GLOBAL | mnu_mats | 20 | ExportEntity | |
  (ماذا يصدّر؟ لا يعرف!)

✅ صحيح:
  btn_diesel | GLOBAL | mnu_mats | 20 | ExportEntity | T_DIESEL |
```

### خطأ 3: PARENT_KEY يشير لنفسه

```
❌ خطأ:
  mnu_boq | GLOBAL | mnu_boq | 20 | Menu | | BOQ |
  (circular reference → خطأ حرج!)

✅ صحيح:
  mnu_boq | GLOBAL | | 20 | Menu | | BOQ |
  (top-level — بدون parent)
```

### خطأ 4: PARENT_KEY يشير لعنصر غير موجود

```
❌ خطأ:
  btn_diesel | GLOBAL | mnu_NOTEXIST | 20 | ExportEntity | T_DIESEL |
  (mnu_NOTEXIST غير موجود → الزر لن يظهر!)

✅ صحيح:
  btn_diesel | GLOBAL | mnu_mats | 20 | ExportEntity | T_DIESEL |
```

### خطأ 5: REGION بصيغة خاطئة

```
❌ خطأ:
  btn_bit | Egypt | mnu_mats | 10 | ExportEntity | T_BITUMEN |
  (Egypt ليس ISO code!)

❌ خطأ:
  btn_bit | EG, SA | mnu_mats | 10 | ExportEntity | T_BITUMEN |
  (مسافة بعد الفاصلة!)

✅ صحيح:
  btn_bit | EG | mnu_mats | 10 | ExportEntity | T_BITUMEN |
  btn_bit | EG,SA | mnu_mats | 10 | ExportEntity | T_BITUMEN |
```

### خطأ 6: VIEW_KEY غير موجود في EXPORT_VIEWS

```
❌ خطأ:
  btn_bit_eg | EG | mnu_mats | 10 | ExportEntity | T_BITUMEN|NOTEXIST |
  (VIEW_KEY=NOTEXIST غير موجود → ExportService يرفض!)

✅ صحيح:
  1. أنشئ VIEW في SYS_EXPORT_VIEWS أولاً
  2. ثم أشر إليه في ACTION_TAG
```

---

## 10. خارطة الطريق

### Phase 1 — الأساسي (الآن)

```
✅ RibbonMenuEntity.cs
⬜ SqlBuilderService — DDL + migration
⬜ MetadataOrchestrator — parse + store
⬜ LocalDbManager — save/load
⬜ RibbonMenuBuilder.FillDynamic()
⬜ mbiXRibbon — Region dropdown + dynamic group
⬜ Google Sheet — بيانات تجريبية
⬜ اختبار
```

### Phase 2 — تحسينات

```
⬜ أيقونات مخصصة لكل دولة (علم الدولة)
⬜ Separators بين المجموعات
⬜ keyboard shortcuts
⬜ Search في القائمة
⬜ Region dropdown يعرض اسم الدولة بدل الكود
⬜ Recent items (آخر 5 أزرار ضغطها المستخدم)
```

### Phase 3 — مستقبلي

```
⬜ Region كـ Ribbon Tab بدل dropdown
⬜ Contextual tabs (تظهر عند فتح sheet محدد)
⬜ Region auto-detect من IP أو Windows locale
⬜ Multi-language labels (AR/EN حسب لغة Office)
⬜ Ribbon state persistence (يتذكر آخر region)
```

---

## ملحق: Google Sheet Template

```
اسم الـ Tab: SYS_RIBBON_MENU

الأعمدة (بالترتيب):
A: ITEM_KEY
B: REGION
C: PARENT_KEY
D: ORDER
E: ACTION_CLASS
F: ACTION_TAG
G: LABEL
H: SCREEN_TIP
I: SUPER_TIP
J: ICON
K: IS_ACTIVE

ملاحظات:
- الصف الأول = headers
- IS_ACTIVE: استخدم 1 (نعم) أو 0 (لا) — أو TRUE/FALSE
- الأعمدة G-J اتركها فارغة للوراثة التلقائية
- انشر كـ TSV مثل باقي الجداول
```