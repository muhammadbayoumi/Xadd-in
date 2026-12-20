# Document Library — Complete Reference Guide

> **مكتبة مستندات ديناميكية داخل الـ Ribbon** — تعرض صفوف أي جدول (PDF, Excel, أي ملف) كقائمة
> متداخلة بأي عمق، وتفتح/تنزّل الملف عند النقر. كل شيء **مدفوع بالبيانات عبر `SEMANTIC_ROLE`** —
> لا أسماء أعمدة مكتوبة في الكود، ولإضافة مكتبة جديدة لا تكتب كوداً إطلاقاً.

---

## Table of Contents

1. [Overview](#1-overview)
2. [Architecture & Flow](#2-architecture--flow)
3. [The MENU_* Semantic Roles](#3-the-menu_-semantic-roles)
4. [Add a New Library — 5 Steps](#4-add-a-new-library--5-steps)
5. [URL Handling — Direct vs Drive](#5-url-handling--direct-vs-drive)
6. [File Format & Extension](#6-file-format--extension)
7. [N-Level Grouping](#7-n-level-grouping)
8. [On-Disk Folder Organization](#8-on-disk-folder-organization)
9. [Status Bar Feedback](#9-status-bar-feedback)
10. [License Enforcement (file deletion)](#10-license-enforcement)
11. [Worked Example — Eurocode CodeLibrary](#11-worked-example--eurocode-codelibrary)
12. [Troubleshooting](#12-troubleshooting)
13. [LibraryMenuBuilder Internals](#13-librarymenubuilder-internals)
14. [Running a Live Example](#14-running-a-live-example)

---

## 1. Overview

### What it does
عرّف جدولاً ككيان `ENTITY_TYPE = DOCUMENT_LIBRARY`، ووسّم أعمدته بأدوار `MENU_*`. عندها:

- كل **صف** في الجدول يصبح زر ملف في قائمة الـ Ribbon.
- التداخل (Group → SubGroup → …) **يُبنى من الأعمدة** لأي عمق.
- النقر ينزّل الملف ويفتحه بالبرنامج الصحيح (PDF بعارض النظام، Excel للشيتات).
- الملفات تُحفظ في فولدرات منظّمة تُطابق تعشير القائمة.

### Key principle — bind by ROLE, not by name
الربط بين "دور الحقل" و"العمود الفيزيائي" يعيش في صف `SYS_SCHEMA_RULES` (عمود `SEMANTIC_ROLE`)،
لا في الكود. فإعادة تسمية عمود لا تكسر شيئاً، وإضافة جدول جديد = بيانات فقط.

### Files
| File | Role |
|------|------|
| `Core/Entities/SchemaRuleEntity.cs` | تعريف أدوار `SemanticRole.MENU_*` |
| `Core/UI/LibraryMenuTree.cs` | **نقي/مُختبَر** — `LibraryMenuTreeBuilder.BuildTree` + `MenuNode` |
| `UI/Commands/RibbonControlService.cs` | المحرّك الموحّد للقوائم — عقدة `ACTION_CLASS="Library"` تستدعي `LibraryMenuBuilder` |
| `UI/Commands/LibraryMenuBuilder.cs` | يحلّ الأدوار، يقرأ الصفوف، يرسم الشجرة إلى Ribbon |
| `UI/Commands/ActionRouter.cs` | توجيه النقر → تنزيل/تصدير (واعٍ بالكيان) |
| `Infrastructure/Engines/DownloadEngine.cs` | تنزيل + فتح + امتداد + فولدرات + حذف بالترخيص |
| `Core/Utils/DriveUrlResolver.cs` | **نقي/مُختبَر** — تحويل رابط Drive → تنزيل مباشر |

---

## 2. Architecture & Flow

**Build (فتح القائمة):** `Library` نوع أكشن مثل `Export`/`Download`/`Stream` — يمرّ عبر **محرّك القوائم الموحّد**:
```
mnuDynamic_ItemsLoading  (المعالج العام الوحيد — sender.Name)
   → RibbonControlService.FillMenu(menu, controlKey)
        → يقرأ صفوف _SYS_RIBBON_CONTROLS ويوزّع كل صف بـ ACTION_CLASS:
             Menu → حاوية فرعية · Library → مكتبة بيانات · غير ذلك → زر أكشن
        → عقدة Library (ACTION_TAG = ENTITY[|VIEW]):
             → LibraryMenuBuilder.Fill(menu/sub, registry, db, entityKey, router.Execute, iconService, viewKey)
                  → resolve MENU_* roles from TableMetadataContext   (GetColumnByRole / GetColumnsByRole)
                  → SELECT only the tagged columns from SQLite
                  → LibraryMenuTreeBuilder.BuildTree(rows, roleMap)   ← PURE, unit-tested
                  → render MenuNode tree to RibbonMenu / RibbonButton
                       leaf Tag = "ACTION | ENTITY_KEY | ROW_KEY"
```
> **مسطّح مقابل مجلد:** إن كانت عقدة `Library` هي العقدة العليا الوحيدة للعنصر تُملأ القائمة **مباشرة** (مسطّحة —
> مثل `mnuEurocode`). عند وجودها بجانب عُقد أخرى تصبح **قائمة مجلد** مُعنونة، فتمتزج عدّة مكتبات في عنصر واحد.

**Click (فتح ملف):**
```
RibbonButton.Click → router.Execute("Download", "ENTITY_KEY|ROW_KEY")
   → ActionRouter (using _state.BeginUserAction() → status bar visible)
        → BuildLibraryConfig(entityKey)  → DownloadSourceConfig (from MENU_* roles)
        → DownloadEngine.DownloadAndOpenAsync(rowKey, config)
             → ResolveUrl  (MENU_URL as-is, OR MENU_DRIVE_URL → DriveUrlResolver)
             → save to  Library/<display>/<group1>/<group2>/<file.ext>
             → OpenFile  (spreadsheet → Excel, else → OS default app)
```

---

## 3. The MENU_* Semantic Roles

تُوضع في `SYS_SCHEMA_RULES.SEMANTIC_ROLE` على العمود المعني.

| Role | Cardinality | Purpose |
|------|:--:|---------|
| `MENU_KEY` | مفرد | مفتاح الصف الفريد (يُمرَّر للأكشن). يتراجع لـ `IS_PK` |
| `MENU_LABEL` | مفرد | نص الزر. يتراجع لـ `MENU_KEY` |
| `MENU_SCREENTIP` | مفرد | تلميح العنوان (Tooltip) |
| `MENU_SUPERTIP` | مفرد | تلميح التفاصيل |
| `MENU_ICON` | مفرد | أيقونة الزر (ملف أو `Mso:Id`) |
| `MENU_ACTION` | مفرد | اسم الأكشن (Download / Stream / Export) |
| `MENU_URL` | مفرد | رابط تنزيل **مباشر** — يُستخدم كما هو |
| `MENU_DRIVE_URL` | مفرد | رابط **Google Drive** — يُحوَّل لتنزيل مباشر تلقائياً |
| `MENU_FORMAT` | مفرد | نوع الملف (PDF/XLSX) — مصدر الامتداد والبرنامج |
| `MENU_ORDER` | مفرد | ترتيب داخل أعمق مجموعة |
| `MENU_GROUP` | **متعدد** | عمود تجميع — كل عمود = مستوى تداخل، بترتيب `ORDINAL_POS` |

**قواعد التحقق (`TableMetadataContext.ValidateCompleteness`):** تعمل على أي جدول به أدوار `MENU_*`
(سواء وُسم `DOCUMENT_LIBRARY` أم لا):
- يتطلب `MENU_KEY` أو مفتاحاً أساسياً (وإلا **خطأ**).
- تحذير عند غياب `MENU_URL`/`MENU_DRIVE_URL` أو `MENU_LABEL`.
- تحذير عند تكرار أي دور مفرد على أكثر من عمود.

> ### 📌 هل وسم `ENTITY_TYPE = DOCUMENT_LIBRARY` مطلوب؟ — لا (اختياري)
> القائمة، التنزيل، الفتح، الفولدرات، و**حذف الملفات عند انتهاء الرخصة** — كلها **مدفوعة بأدوار `MENU_*`**
> لا بوسم النوع. جدول تُوسَّم أعمدته بـ `MENU_*` (وخاصة `MENU_URL`/`MENU_DRIVE_URL`) يعمل بالكامل — بما
> فيه تنظيف الترخيص — حتى لو كان `ENTITY_TYPE` فارغاً أو غير `DOCUMENT_LIBRARY`. المفتاح: خاصية
> `TableMetadataContext.IsMenuSource` (وجود أي دور `MENU_*`) هي ما يُشغّل الـ validation، ووجود دور
> `MENU_URL`/`MENU_DRIVE_URL` هو ما يُشغّل حذف الملفات في `SyncManager.EnforceLicense`.
>
> يبقى الوسم **مُستحبّاً** كتصنيف واضح ولاستخدامه في الفلاتر (`EntityFilter`) والتوثيق.
>
> **الأداء — لا فرق:** بناء القائمة لا يفحص `ENTITY_TYPE` إطلاقاً، فزمن العرض/التنزيل متطابق. الوسم
> يضيف فقط بضعة فحوصات validation تافهة (O(1) lookups) مرة واحدة وقت المزامنة — أثر مُهمَل.

---

## 4. Add a New Library — 5 Steps

**مثال:** مكتبة أكواد بريطانية `T_BS_LIBRARY` من جدول `BS_Library`.

### Step 1 — تعريف الكيان (`SYS_DEFINITIONS`)
```
ENTITY_KEY = T_BS_LIBRARY   DISPLAY_NAME = British Standards
ENTITY_TYPE = DOCUMENT_LIBRARY   STORAGE_STRATEGY = ReplaceAll
IS_ACTIVE = 1   IS_VISIBLE = 1   LICENSE_TIER = Standard
```

### Step 2 — توسيم الأعمدة (`SYS_SCHEMA_RULES`)
صف لكل عمود، ضع الأدوار على الأعمدة ذات المعنى (الباقي `NONE`). انظر §3 والمثال الكامل §11.

### Step 3 — المصدر والمَاب (`SYS_DATA_SOURCES` + `SYS_DATA_MAP`)
لمزامنة صفوف الجدول إلى SQLite — نفس آلية أي جدول.

### Step 4 — عنصر Ribbon (مرة واحدة، زمن التصميم) + ربط ديناميكي بالبيانات
أضف `RibbonMenu` في المصمّم بـ **اسم ثابت** ووصّل الـ handler العام الوحيد `mnuDynamic_ItemsLoading`:
```csharp
this.mnuBritish.Dynamic = true;                                 // يعيد البناء عند كل فتح
this.mnuBritish.Name = "mnuBritish";                            // اسم ثابت — لا يتغير بتغيّر الجدول
this.mnuBritish.ItemsLoading += this.mnuDynamic_ItemsLoading;   // محرّك القوائم الموحّد
```
ثم اربط العنصر بالكيان في صف بجدول **`_SYS_RIBBON_CONTROLS`** (بيانات، لا كود):

| CONTROL_KEY | ACTION_CLASS | ACTION_TAG |
|---|---|---|
| `mnuBritish` | `Library` | `T_BS_LIBRARY` |

- `CONTROL_KEY` = اسم العنصر الثابت.
- `ACTION_TAG` = `ENTITY_KEY` (أو `ENTITY_KEY\|VIEW_KEY` لقائمة مفلترة — انظر أدناه).
- `ACTION_CLASS` = **`Library`** — نوع أكشن مثل `Export`/`Download`/`Stream`، لكنه يعرض شجرة صفوف الكيان.

> **الربط ديناميكي:** تغيير `ENTITY_KEY`/اسم الجدول = تعديل `ACTION_TAG` في صف الربط فقط — **صفر كود**.
> لا يُضبط أي `Tag` في الـ Designer (لا مفتاح كيان في الكود إطلاقاً)؛ إن غاب صف الربط تظهر رسالة توضيحية.

### Step 5 — مزامنة
شغّل زر Data. القائمة تُبنى تلقائياً. **صفر كود جديد.**

### أكشن كل ملف والقوائم المتعددة
- **العنصر مربوط بـ `ACTION_CLASS = "Library"`** (نوع عقدة القائمة). أكشن **كل ملف على حدة** يأتي من عمود
  `MENU_ACTION` في البيانات (متغيّر لكل صف)، وافتراضياً `Download` حين يخلو الصف من قيمة. أكشن مجهول → `ActionRouter` ينبّه.
- **قوائم متعددة مفلترة من جدول واحد:** لكل قائمة عنصر Ribbon + صف ربط بـ `ACTION_TAG = "ENTITY|VIEW"` + صف `SYS_EXPORT_VIEWS` بـ `WHERE_FILTER`:

| CONTROL_KEY | ACTION_TAG | ‖ | VIEW_KEY | WHERE_FILTER |
|---|---|---|---|---|
| mnuEC_Current | `T_EUROCODE_LIB\|EC_CURRENT` | ‖ | EC_CURRENT | `Status='CURRENT'` |
| mnuEC_Superseded | `T_EUROCODE_LIB\|EC_SUPERSEDED` | ‖ | EC_SUPERSEDED | `Status='Superseded'` |

الترتيب داخل كل قائمة يبقى بـ `MENU_ORDER`؛ الفلتر يحدّد أي صفوف تظهر.

---

## 5. URL Handling — Direct vs Drive

الدور يحدّد نوع الرابط — **لا تخمين**:

| Column tagged | Behaviour |
|---------------|-----------|
| `MENU_URL` | رابط تنزيل مباشر — يُستخدم كما هو |
| `MENU_DRIVE_URL` | رابط Drive (view/share) → `DriveUrlResolver.ToDirectDownload` يحوّله إلى `https://drive.usercontent.google.com/download?id={ID}&export=download&confirm=t` قبل التنزيل |

`DriveUrlResolver` يتعرّف على `…/file/d/{ID}/view` و`…/open?id={ID}`، وينقل الصيغة القديمة
`drive.google.com/uc?export=download&id={ID}` إلى الجديدة: القديمة تعيد صفحة HTML (تحذير الفحص) لأي ملف أكبر من
نحو 100 MB (#712). ويترك رابط `drive.usercontent.google.com` أو رابط تنزيل من موقع آخر أو غير المعروف كما هو.

بعد التنزيل، يفحص `DownloadedFileCheck` أول 1024 بايت من الملف (#721). يرفض الملف إذا كان فارغاً، أو إذا كان صفحة ويب (`<!DOCTYPE` أو `<html`) والملف ليس `.htm`/`.html`، أو إذا كان PDF لا يبدأ بـ `%PDF-`. الملف المرفوض يُحذف ولا يُحفظ، ويرى المستخدم السبب. والملف المحفوظ في الـ cache يُفحص بنفس القواعد قبل فتحه، فإذا لم يمر يُنزَّل من جديد. الأولوية: `MENU_URL` ثم `MENU_DRIVE_URL`.

> **شائع:** رابط Drive بصيغة `/file/d/…/view` لو وُسم `MENU_URL` سيحمّل صفحة HTML بدل الملف —
> وسّمه `MENU_DRIVE_URL`.

---

## 6. File Format & Extension

- وسّم عمود النوع (PDF/XLSX/DOCX…) بـ **`MENU_FORMAT`**.
- الامتداد يُشتقّ منه (`PDF` → `.pdf`)؛ يُستخدم لتسمية الملف المحفوظ ولاختيار برنامج الفتح.
- الفتح: امتدادات الجداول (`.xlsx/.xls/.xlsm/.csv/.tsv`) → **Excel**؛ الباقي → **البرنامج الافتراضي**
  للنظام (`Process.Start`). لذا الـ PDF يُفتح في عارض PDF لا في Excel.
- بلا `MENU_FORMAT` يتراجع النظام لامتداد اسم الملف ثم `.xlsx`.

---

## 7. N-Level Grouping

العمق **ديناميكي بالكامل** = عدد أعمدة `MENU_GROUP`، مرتّبة بـ `ORDINAL_POS`:

```
UIGroup (pos 10) + Discipline (pos 20) + PartTitle (pos 30)  →  3 مستويات

📁 Eurocode 2                       ← UIGroup
   📁 Design of concrete structures ← Discipline
      📁 Part 1-1                    ← PartTitle
         📄 EN 1992-1-1 (2023).pdf   ← صف بيانات
```
- مستوى واحد؟ وسّم عموداً واحداً. قائمة مسطّحة؟ لا توسّم شيئاً.
- المجموعات تُرتَّب بأقل `MENU_ORDER` داخلها؛ الصفوف بلا قيمة تجميع تظهر كأوراق في مستواها.
- كل مجموعة تحمل أيقونة Folder موحّدة (`Mso:Folder` — ثابت `GroupIconMso` في `LibraryMenuBuilder`).

---

## 8. On-Disk Folder Organization

الملفات تُحفظ تحت `Paths.LibraryDir` (`…\AppData\Local\<vendor>\<app>\Library`) في شجرة **تُطابق
تعشير القائمة**:
```
Library\<DISPLAY_NAME>\<group1>\<group2>\…\<file.ext>
```
مثال:
```
…\Library\Eurocodes\Eurocode 2\Design of concrete structures\Part 1-1\EN 1992-1-1.pdf
```
- `RootFolder = DISPLAY_NAME` و`FolderColumns = MENU_GROUP` (نفس أعمدة التعشير) — **بلا إعداد إضافي**.
- كل مقطع يُنقّى من الأحرف الممنوعة، والمجلدات تُنشأ عند الحاجة.
- الملفات المخبّأة تُخدَم من مكانها في المرات التالية (تُعاد إن تغيّر الرابط).

---

## 9. Status Bar Feedback

`ActionRouter` يغلّف التنزيل/التصدير بـ `_state.BeginUserAction()` كي يظهر شريط الحالة (وإلا يكون
صامتاً تحت أصل `Background`، فيظنّ المستخدم أن الأداة علّقت). الرسائل:
```
mbiXaddin > Download | Downloading <name>...
mbiXaddin > Download | Opening <name>...
mbiXaddin > Download | Downloaded <name>   (يختفي بعد 3 ثوانٍ)
```
> التنزيل **غير محجوب** لواجهة Excel (async).

---

## 10. License Enforcement

عند **تخفيض/انتهاء الرخصة**، `SyncManager.EnforceLicense` يشطب كل كيان `LICENSE_TIER > tier` الحالي:
يحذف جدوله من قاعدة البيانات، **وإن كان له عمود بدور `MENU_URL` أو `MENU_DRIVE_URL` يحذف أيضاً مجلد ملفاته، أياً كان `ENTITY_TYPE`**
(`DownloadEngine.DeleteLibraryFiles(DisplayName)`) — فلا تبقى ملفات خارج الرخصة على جهاز المستخدم.

> يعمل فقط على tier مُتحقَّق منه (ليس على Free بلا تحقق)، ويتم أثناء المزامنة.

---

## 11. Worked Example — Eurocode CodeLibrary

جدول `CodeLibrary` (Eurocode 0–9، ملفات PDF على Google Drive).

**`SYS_DEFINITIONS`:** `ENTITY_KEY=T_EUROCODE_LIB, DISPLAY_NAME=Eurocodes, ENTITY_TYPE=DOCUMENT_LIBRARY`.

**`SYS_SCHEMA_RULES` (الأعمدة ذات الأدوار):**
| ATTRIBUTE_KEY | IS_PK | SEMANTIC_ROLE | ORDINAL_POS |
|---|:--:|---|:--:|
| CodeKey | ✓ | MENU_KEY | — |
| label | | MENU_LABEL | — |
| screentip | | MENU_SCREENTIP | — |
| supertip | | MENU_SUPERTIP | — |
| IconKey | | MENU_ICON | — |
| onAction | | MENU_ACTION | — |
| URLSource | | **MENU_DRIVE_URL** | — |
| Format | | MENU_FORMAT | — |
| UIOrder | | MENU_ORDER | — |
| UIGroup | | MENU_GROUP | 10 |
| UISubGroup | | MENU_GROUP | 20 |
| *(بقية الأعمدة)* | | NONE | — |

**Ribbon:** قائمة `mnuEurocode` داخل مجموعة "Codes Library" في تبويب Repository،
`ItemsLoading → mnuDynamic_ItemsLoading` (بلا `Tag`). الربط: صف `_SYS_RIBBON_CONTROLS` بـ
`CONTROL_KEY="mnuEurocode"` · `ACTION_CLASS="Library"` · `ACTION_TAG="T_EUROCODE_LIB"`.

**النتيجة:** قائمة بمستويين (Eurocode ← Discipline ← ملفات)، النقر يحوّل رابط Drive ويحمّل الـ PDF
إلى `Library\Eurocodes\…` ويفتحه في عارض PDF، مع شريط حالة واضح.

---

## 12. Troubleshooting

| العرض | السبب / الحل |
|------|--------------|
| "No documents available." | لا صف ربط في `_SYS_RIBBON_CONTROLS` (`CONTROL_KEY`=اسم العنصر، `ACTION_CLASS="Library"`، `ACTION_TAG=ENTITY`)، أو الكيان غير مُزامَن. التفصيل التقني في `Debug` فقط |
| "has no MENU_KEY column…" | لا `MENU_KEY` ولا `IS_PK` — وسّم عمود المفتاح |
| القائمة مسطّحة بلا تعشير | لا يوجد عمود `MENU_GROUP` مُوسَّم |
| يُنزّل صفحة HTML بدل PDF | الرابط رابط Drive view لكنه مُوسَّم `MENU_URL` — استخدم `MENU_DRIVE_URL` |
| يُفتح PDF داخل Excel | لا يوجد `MENU_FORMAT` والاسم بلا امتداد — وسّم عمود Format |
| لا أيقونة على مجموعة | مقصود — كل المجموعات أيقونة Folder موحّدة (`GroupIconMso`) |
| ترتيب مستويات معكوس | `ORDINAL_POS` لعمود المستوى الأعلى يجب أن يكون **أصغر** |
| لا شريط حالة عند التنزيل | تأكد أن الأكشن يمرّ عبر `ActionRouter` (يغلّف بـ `BeginUserAction`) |

---

## 13. LibraryMenuBuilder Internals

`LibraryMenuBuilder.Fill(menu, registry, db, entityKey, action, iconService)` بأربع خطوات:

**1) Resolve roles — `ResolveRoles(ctx)`**
يبني `LibraryRoleMap` من الميتاداتا **بالدور لا بالاسم**:
```csharp
KeyCol   = GetColumnByRole(MENU_KEY)?.ATTRIBUTE_KEY ?? PrimaryKeyColumn?.ATTRIBUTE_KEY;
LabelCol = GetColumnByRole(MENU_LABEL)?.ATTRIBUTE_KEY;   // + screentip/supertip/icon/action/order
UrlCol   = GetColumnByRole(MENU_URL) ?? GetColumnByRole(MENU_DRIVE_URL);
GroupCols = GetColumnsByRole(MENU_GROUP).OrderBy(ORDINAL_POS).Select(ATTRIBUTE_KEY);  // ← العمق
```

**2) Read rows — `ReadRows(db, entityKey, roles)`**
`SELECT` للأعمدة المُوسَّمة **فقط** من `[entityKey]` → `List<IReadOnlyDictionary<string,string>>`
(قاموس عمود→قيمة لكل صف؛ يُبقي الطبقة التالية نقية بلا `System.Data`).

**3) Build tree — `LibraryMenuTreeBuilder.BuildTree(rows, roles)`**
**نقي ومُختبَر** (13 اختبار). يجمّع تعاودياً حسب `GroupCols` لأي عمق، يرتّب المجموعات بأقل
`MENU_ORDER`، والأوراق بـ `MENU_ORDER` ثم `Label`. لا يعتمد على VSTO إطلاقاً.

**4) Render — `Render(...)` (المُحوِّل الرقيق الوحيد غير المُختبَر)**
يحوّل شجرة `MenuNode` إلى `RibbonMenu`/`RibbonButton` متداخلة:
- كل **مجموعة** ← `RibbonMenu` بأيقونة `GroupIconMso` الموحّدة.
- كل **ورقة** ← `RibbonButton`، وسمها `Tag = "{action}|{ENTITY_KEY}|{ROW_KEY}"`.
- النقر → `action(actionName, "ENTITY_KEY|ROW_KEY")` → `ActionRouter`.

**تدهور لطيف:** كيان غير مُسجَّل أو بلا `MENU_KEY` → بند معطّل برسالة واضحة، بلا استثناء.

**مقطع الاختبار:** المنطق (الشجرة + تحويل Drive) نقي ومُختبَر؛ الرسم غلاف رقيق يعتمد على COM
فلا يُختبَر وحدوياً — نفس فلسفة الـ view models النقية في المشروع.

---

## 14. Running a Live Example

> VSTO add-in — يُشغَّل داخل Excel عبر Visual Studio (لا يمكن تشغيله من سطر أوامر عادي).

### خطوات
1. **بناء + تشغيل:** في Visual Studio اضغط **F5** (Debug) — يسجّل VSTO الإضافة ويفتح Excel.
   (أو بناء فقط: `MSBuild mbiXaddin.csproj /t:Build /p:Configuration=Debug`.)
2. **تأكد من البيانات:** يجب أن يكون الكيان مُؤلَّفاً في الـ Google Sheet (تعريف DOCUMENT_LIBRARY + أدوار
   `MENU_*` + مصدر/ماب). اضغط زر **Data** لمزامنة الميتاداتا والبيانات.
3. **افتح القائمة:** فعّل زر **Repository** (يُظهر التبويب) → مجموعة **Codes Library** → **Eurocodes**.
4. **تحقّق بصرياً:**
   - التعشير الصحيح والأيقونة على كل مجموعة.
   - انقر ملفاً → شريط الحالة: `Downloading… → Opening…` → يُفتح الـ PDF في عارض النظام.
   - افحص القرص: `…\AppData\Local\<vendor>\<app>\Library\<اسم المكتبة>\<المجموعات>\<الملف>.pdf`.
5. **حالات خاصة:** رابط Drive (يُحوَّل)، صيغة PDF (تُفتح خارج Excel)، وتخفيض الرخصة (احذف الوصول →
   مزامنة → تُحذف ملفات المكتبة من القرص).

### قائمة Repository المُرحَّلة
`mnuRepository` (تبويب Repository) صارت تستخدم هذا النظام أيضاً. الربط بالبيانات: صف في
`_SYS_RIBBON_CONTROLS` بـ `CONTROL_KEY="mnuRepository"` و`ACTION_CLASS="Library"` و
`ACTION_TAG="mbiXaddin_Sheet_Library"` (لا `Tag` في الـ Designer). لتعمل: سجّل الجدول
ككيان به أدوار `MENU_*` ووسّم أعمدته:
`SheetKey→MENU_KEY(+PK)` · `label→MENU_LABEL` · `screentip/supertip→MENU_SCREENTIP/MENU_SUPERTIP`
· `ICON_KEY→MENU_ICON` · `onAction→MENU_ACTION` · `DownloadURL→MENU_URL` · `UI_GROUP→MENU_GROUP`
· `UI_ORDER→MENU_ORDER`. (الشيتات `.xlsx` تُفتح في Excel تلقائياً بلا `MENU_FORMAT`.)

---

## 15. وضع البلاطات الكبيرة — `ItemSize=Large` (شكل Data Types)

أي قائمة `RibbonMenu` ديناميكية يمكن عرضها بشكل مجموعة **Data Types** في Excel (أيقونة 32px +
هيدر باسم المجموعة) بسطر واحد في الـ Designer — بلا أي تغيير في البيانات أو الربط:

```csharp
this.mnuX.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
```

**السلوك عندها** (مطبَّق حالياً على `mnuRepository`؛ `mnuEurocode` تبقى Regular بنفس الكود):

- `FillMenu` يقرأ `menu.ItemSize` ويمرّر `largeItems` لأسفل السلسلة (`BuildButton` → `ApplyIcon`،
  و`FillLibraryInto` → `LibraryMenuBuilder.Fill`).
- الشجرة تُرسَم **مسطّحة** عبر `LibraryMenuBuilder.RenderFlat`: كل مجموعة ← **فاصل بعنوان**
  (`RibbonSeparator.Title` — مكان "Highlighted" في Data Types) وأوراقها تتبعه مباشرة.
- تعدّد المستويات: الهيدر يحمل **المسار الكامل** مفصولاً بـ `▸` (مثال: `Technical Office ▸ Survey`).
- الأيقونات تُرسَم 32px (تُمرَّر صراحة — حجم العنصر يتبع `ItemSize` للقائمة لا `ControlSize` للزر).
- عدّاد المستندات (footer) يُتخطّى في هذا الوضع (سيظهر كبلاطة توحي أنها مستند).

**حدود المنصة (لا يمكن تعديلها من VSTO ولا Ribbon XML):** محاذاة النص الرأسية داخل العنصر
(يرسمه Office أعلى الصف)، عدد الأعمدة، حجم الخط، ألوان الهيدر.

### تعديلات `RenderFlat` المتاحة عند الطلب (غير مُنفَّذة — سجل مرجعي)

1. **صيغة الهيدر** — المسار الكامل (الحالي) ↔ اسم آخر مستوى فقط ↔ رمز فاصل مختلف (`›`، `—`).
2. **شكل الهيدر** — زر معطّل بارز بأيقونة فولدر بدل الفاصل النحيف.
3. **فاصل إضافي** فوق كل هيدر لتباين الأقسام.
4. **أيقونة افتراضية موحّدة** لأي مستند بلا `ICON_KEY`.
5. **المستندات بلا action** — تظهر معطّلة (الحالي) ↔ تُخفى تماماً ↔ تتجمّع في قسم "قيد التجهيز".
6. **إرجاع عدّاد المستندات** كفاصل بعنوان في ذيل القائمة.
7. **تحديد عمق التسطيح** — مستوى 1 هيدر + المستويات الأعمق قوائم فرعية متداخلة (هجين).
8. **ترتيب مخصص** — المجموعات أولاً ثم الأوراق السائبة، أو العكس.

> لتفعيل أي بند: عدّل `RenderFlat`/`CreateLeafButton` في `LibraryMenuBuilder.cs` — نقطة الرسم الوحيدة.

---

> **إضافة نوع مكتبة جديد مستقبلاً = صف تعريف + توسيم أعمدة + عنصر Ribbon موصول بـ `mnuDynamic_ItemsLoading` + صف ربط `_SYS_RIBBON_CONTROLS` بـ `ACTION_CLASS="Library"`. لا كود.**

