# TASK: توحيد ACTION_CLASS — إزالة الأسماء المكررة

## الحالة: ⏳ مؤجل (بعد تحديث كل Google Sheets)

## المشكلة

`ActionRouter` يقبل 3 أسماء لنفس الإجراء:

| الاسم | النوع | المصدر |
|---|---|---|
| `Export` | **الاسم الرسمي** | الجديد |
| `ExportEntity` | legacy alias | `RibbonControlEntity` default القديم |
| `ExportService` | legacy alias | `RibbonMenuBuilder` القديم |
| `Download` | **الاسم الرسمي** | الجديد |
| `DownloadService` | legacy alias | `ActionRouter` القديم |

## الهدف

توحيد إلى 3 أسماء فقط: `Export`, `Download`, `Stream`

## الملفات المطلوب تعديلها

### 1. `RibbonControlEntity.cs`
```csharp
// السطر ~172 — غيّر الافتراضي:
// قبل:
public string ACTION_CLASS { get; set; } = "ExportEntity";
// بعد:
public string ACTION_CLASS { get; set; } = "Export";
```

### 2. `RibbonControlService.cs` — 3 مواضع
```csharp
// ParseRow (~سطر 406):
// قبل:
ACTION_CLASS = SafeStr(row, "ACTION_CLASS") ?? "ExportEntity",
// بعد:
ACTION_CLASS = SafeStr(row, "ACTION_CLASS") ?? "Export",

// BuildButton (~سطر 610):
// قبل:
string actionClass = item.ACTION_CLASS ?? "ExportEntity";
// بعد:
string actionClass = item.ACTION_CLASS ?? "Export";

// ApplySingleRowToButton (~سطر 691):
// قبل:
string actionClass = pick.ACTION_CLASS ?? "ExportEntity";
// بعد:
string actionClass = pick.ACTION_CLASS ?? "Export";
```

### 3. `OnDynamicButtonClick` — في RibbonControlService.cs
```csharp
// ~سطر 949:
// قبل:
string actionClass = sep > 0 ? tag.Substring(0, sep) : "ExportEntity";
// بعد:
string actionClass = sep > 0 ? tag.Substring(0, sep) : "Export";
```

### 4. `ActionRouter.cs` — حذف aliases
```csharp
// قبل:
case "EXPORT":
case "EXPORTENTITY":      // legacy alias
case "EXPORTSERVICE":     // legacy alias
    _ = ExecuteExportAsync(key);
    break;

case "DOWNLOAD":
case "DOWNLOADSERVICE":   // legacy alias
    _ = ExecuteDownloadAsync(key, DownloadMode.Cached);
    break;

// بعد:
case "EXPORT":
    _ = ExecuteExportAsync(key);
    break;

case "DOWNLOAD":
    _ = ExecuteDownloadAsync(key, DownloadMode.Cached);
    break;
```

### 5. Google Sheet — `SYS_RIBBON_CONTROLS`
```
تحديث كل الصفوف:
  ACTION_CLASS = "ExportEntity"    →  "Export"
  ACTION_CLASS = "ExportService"   →  "Export"
  ACTION_CLASS = "DownloadService" →  "Download"
```

### 6. Google Sheet — `mbiXaddin_Sheet_Library` (إذا يستخدم onAction)
```
تحديث عمود onAction:
  "DownloadService" → "Download"
  "ExportService"   → "Export"
```

## شرط التنفيذ

❗ **لا تحذف aliases حتى يتم تحديث جميع Google Sheets**

الترتيب الآمن:
1. عدّل Google Sheets أولاً (كل الصفوف تستخدم الأسماء الجديدة)
2. Sync وتأكد أن كل شيء يعمل
3. عدّل الكود (defaults + حذف aliases)
4. Deploy

## التحقق بعد التنفيذ

```
ابحث في المشروع بالكامل (Ctrl+Shift+F):

"ExportEntity"     → يجب 0 نتائج (ما عدا comments/docs)
"ExportService"    → يجب 0 نتائج (ما عدا comments/docs)
"DownloadService"  → يجب 0 نتائج (ما عدا comments/docs)
```

## الأسماء الرسمية النهائية

| ACTION_CLASS | الوصف | مثال ACTION_TAG |
|---|---|---|
| `Export` | تصدير جدول/view إلى Excel | `T_BITUMEN` أو `T_BITUMEN\|EG` |
| `Download` | تحميل ملف من cache أو شبكة | `MBI_Sheet_Library` |
| `Stream` | تحميل مباشر بدون cache | `TEMPLATE_KEY` |
| `Menu` | حاوية قائمة فرعية (لا action) | `null` |
| `OpenView` | فتح TaskPane | `etl` أو `explorer` |




# وثيقة متطلبات تطوير: تفعيل القوائم المنسدلة التلقائية للمشاهد (Dynamic Expand Views)

## 🎯 الهدف من التطوير
نقل التحكم الكامل في توليد وإظهار القوائم المنسدلة (Sub-menus) الخاصة بمشاهد الجداول (Views) ليكون من خلال شيت التحكم بواجهة المستخدم (`SYS_RIBBON_CONTROLS`) بشكل آلي (Data-Driven)، مما يقلل من الإدخال اليدوي ويعزز من مرونة النظام.

---

## 🛑 المشكلة الحالية
في النظام الحالي، لكي نعرض قائمة منسدلة تحتوي على المشاهد (Views) المختلفة الخاصة بجدول معين (Entity)، نضطر إلى إدخال كل زر/مشهد كصف منفصل يدوياً في شيت إعدادات الريبون (عبر ربطها بـ `PARENT_KEY`). هذا الأمر يستهلك وقتاً طويلاً في إدخال البيانات ويجعل الشيت مزدحماً، كما أنه يتطلب تعديلاً يدوياً في شيت الريبون كلما تمت إضافة مشهد جديد للجدول.

---

## 🛠️ التطوير المطلوب (المهام للمطور)
المطلوب هو أتمتة عملية بناء هذه القوائم الفرعية من خلال تعديل محرك بناء القوائم (Ribbon Service) ليدعم الخطوات التالية:

1. **إضافة خاصية التمدد:** إضافة حقل/عمود جديد في نموذج بيانات واجهة المستخدم (شيت `SYS_RIBBON_CONTROLS`) تحت اسم `EXPAND_VIEWS` (نوعه منطقي Boolean: True/False).
2. **التحقق التلقائي عند البناء:** عند قيام النظام ببناء عناصر الريبون وقراءة الصفوف، يجب أن يتحقق مما إذا كان حقل `EXPAND_VIEWS` مفعلاً للزر الحالي.
3. **الاستخراج التلقائي للمشاهد:** إذا كان الحقل مفعلاً، يقوم النظام بأخذ اسم الجدول المستهدف (من خلال الـ `ACTION_TAG`)، والبحث عن كافة المشاهد (Views) المرتبطة بهذا الجدول والمسجلة مسبقاً في النظام.
4. **التحويل الديناميكي (Override):** بدلاً من رسم العنصر كزر عادي (Button)، يقوم النظام بتحويله تلقائياً في واجهة المستخدم إلى قائمة منسدلة (Menu Container).
5. **توليد الأزرار الفرعية:** يقوم النظام بإنشاء الأزرار الفرعية داخل هذه القائمة آلياً بناءً على المشاهد المستخرجة، مع الحفاظ على خصائص العرض (مثل: الاسم، الأيقونات، التجميع Grouping، والترتيب).

---

## 🚀 النتائج المتوقعة (Impact & Benefits)
1. **تقليل الإدخال اليدوي بشكل جذري:** سيحتاج مدير النظام إلى إضافة **صف واحد فقط** في شيت الريبون لتمثيل الجدول الأساسي، وسيتكفل النظام بتوليد شجرة المشاهد الفرعية بالكامل.
2. **تحديث ديناميكي فوري:** عند إضافة أي مشهد (View) جديد للجدول في المستقبل عبر شيت إعدادات المشاهد، سيظهر تلقائياً للمستخدم في القائمة المنسدلة للريبون دون الحاجة للرجوع وتعديل شيت واجهة المستخدم.
3. **معمارية أنظف (Separation of Concerns):** سيصبح شيت `SYS_RIBBON_CONTROLS` هو المتحكم الأوحد والأكثر ذكاءً في هيكل واجهة المستخدم، دون الاعتماد على إعدادات مخفية في شيتات أخرى لتوجيه واجهة المستخدم.
4. **تجنب أخطاء الإدخال:** تقليل الاعتماد على الـ `PARENT_KEY` اليدوي يقلل من احتمالية الأخطاء البشرية وفقدان الأزرار الفرعية بسبب أخطاء إملائية في ربط المفاتيح.



# وثيقة تطوير: معالجة تكرار القوائم المنسدلة (Smart Menu Flattening)

## 🎯 الهدف
تحسين تجربة المستخدم (UX) ومنع ظهور "قائمة داخل قائمة" (Redundant Sub-menus) عند ربط زر من نوع `Menu` في الـ XML بجدول واحد فقط مفعل له خاصية `Expand Views`.

---

## 🛑 وصف المشكلة الحالية
عندما نقوم بتعريف قائمة في ملف `Ribbon.xml` (مثلاً `mnuBOQ`)، ونربطها في شيت `SYS_RIBBON_CONTROLS` بجدول واحد مفعل له التمدد (`EXPAND_VIEWS = true`)، يقوم النظام بالسلوك التالي:
1. ينشئ القائمة الأساسية (من الـ XML).
2. يقرأ الصف من الشيت، وبسبب تفعيل `ExpandViews`، يقوم بإنشاء قائمة فرعية (Sub-menu) لتجميع المشاهد.
3. النتيجة: يضطر المستخدم للنقر على القائمة الأساسية، ثم الوقوف على قائمة فرعية وحيدة، لرؤية المشاهد، وهو تكرار غير مبرر لواجهة المستخدم.

---

## 💡 الحل المعماري (Smart Flattening)
بدلاً من تغيير إعدادات الشيت، سنجعل محرك بناء القوائم في `RibbonControlService` أكثر ذكاءً:
* **الشرط:** إذا اكتشف المحرك أن القائمة الأساسية لا تحتوي إلا على **عنصر واحد فقط** (جدول واحد)، سيقوم بإلغاء القائمة الفرعية و"سكب" (Flattening) المشاهد مباشرة داخل القائمة الأساسية.
* **المرونة:** إذا كانت القائمة الأساسية تحتوي على **عدة عناصر** (عدة جداول)، سيحتفظ النظام بالقوائم الفرعية لكل جدول للحفاظ على التنظيم.

---

## 🛠️ خطوات التنفيذ البرمجي (في ملف `RibbonControlService.cs`)

### الخطوة الأولى: إضافة دالة السكب المباشر
يُرجى إضافة هذه الدالة المساعدة داخل كلاس `RibbonControlService`. وظيفتها تعبئة المشاهد مباشرة داخل الـ `parentMenu` الممرر لها دون إنشاء `Sub-menu` وسيطة:
```csharp
private void PopulateExportViewsDirectly(RibbonFactory factory, RibbonMenu parentMenu, TableMetadataContext ctx, string actionClass)
{
    var views = ctx.ExportViews;
    var grouped = views.Where(v => !string.IsNullOrEmpty(v.GROUP_NAME)).GroupBy(v => v.GROUP_NAME);
    var ungrouped = views.Where(v => string.IsNullOrEmpty(v.GROUP_NAME));

    string finalActionClass = actionClass ?? "ExportEntity";

    // 1. المشاهد المجمعة (توضع كقوائم فرعية داخل القائمة الأب مباشرة)
    foreach (var grp in grouped.OrderBy(g => g.Key))
    {
        var grpMenu = factory.CreateRibbonMenu();
        grpMenu.Label = grp.Key;
        foreach (var view in grp.OrderBy(v => v.SORT_ORDER))
        {
            grpMenu.Items.Add(CreateViewButton(factory, ctx.EntityKey, view, finalActionClass));
        }
        parentMenu.Items.Add(grpMenu);
    }

    if (grouped.Any() && ungrouped.Any())
        parentMenu.Items.Add(factory.CreateRibbonSeparator());

    // 2. المشاهد الفردية (توضع كأزرار مباشرة داخل القائمة الأب)
    foreach (var view in ungrouped.OrderBy(v => v.SORT_ORDER))
    {
        parentMenu.Items.Add(CreateViewButton(factory, ctx.EntityKey, view, finalActionClass));
    }
}



# وثيقة تطوير: معالجة أخطاء تصدير المشاهد وتحسين هيكل القوائم

تحتوي هذه الوثيقة على متطلبات التعديل لمشكلتين رئيسيتين في واجهة المستخدم (Ribbon) ومحرك التصدير، مع الشرح المعماري للحلول المطلوبة.

---

## 1. مشكلة فشل التصدير عند استخدام المشاهد الممتدة (Export Failed on Expand Views)

### 🛑 وصف المشكلة
عند قيام المستخدم بالنقر على أي مشهد (View) تم توليده داخل القوائم الممتدة، يظهر خطأ يفيد بعدم العثور على الكيان في `MetadataRegistry`. 
السبب المعماري لهذا الخطأ هو أن دالة النقر المحلية في واجهة الريبون (`ExportEntity`) تقوم بتمرير الـ `Tag` الخاص بالزر (والذي يحتوي على اسم الجدول واسم المشهد معاً مفصولين بعلامة `|`) وترسله ككتلة نصية واحدة مباشرة إلى خدمة التصدير (Bypassing). خدمة التصدير تبحث عن هذا النص الكامل كاسم لجدول واحد، مما يؤدي إلى فشل العملية.

### 💡 الحل المعماري المطلوب (Centralized Routing)
* **توجيه الأوامر:** بدلاً من استدعاء خدمة التصدير مباشرة من ملف الواجهة، يجب تعديل الدالة المحلية لتوجيه أمر النقر إلى الموجه المركزي `ActionRouter`.
* **السبب:** الموجه المركزي (`ActionRouter`) يمتلك بالفعل المنطق البرمجي الصحيح لفحص النص؛ فإذا وجد علامة `|`، سيقوم تلقائياً بفصل اسم الجدول عن اسم المشهد، ثم يمررهما بشكل صحيح وآمن (Asynchronous) لخدمة التصدير.
* **النتيجة:** حل المشكلة جذرياً، منع تجميد شاشة الإكسيل أثناء التصدير، وتفعيل فتح الجداول المرتبطة (Linked Entities) تلقائياً.

---

## 2. مشكلة تكرار القوائم المنسدلة (Redundant Sub-menus / Menu Flattening)

### 🛑 وصف المشكلة (موجودة في كلا النظامين: RibbonControlService و RibbonContentBuilder)
في كلا محركي بناء القوائم (سواء النظام المعتمد على الجداول `RibbonControlService` أو النظام المبرمج `RibbonContentBuilder`)، عندما يتم بناء قائمة أساسية (Menu) وتحتوي على جدول **واحد فقط** مفعل له خاصية التمدد (Expand Views)، يقوم المحرك دائماً بإنشاء قائمة فرعية (Sub-menu) تحمل اسم الجدول، وبداخلها يضع المشاهد.
ينتج عن هذا "قائمة داخل قائمة" بلا مبرر تنظيمي، مما يضيف نقرة إضافية مزعجة للمستخدم للوصول إلى المشاهد في الحالات التي لا تحتوي فيها القائمة الرئيسية إلا على كيان واحد.

### 💡 الحل المعماري المطلوب (Smart Flattening)
يجب تطبيق منطق "السكب المباشر" أو "الذكاء الهيكلي" (Smart Flattening) في كلا المحركين (تحديداً داخل دالة `FillMenu` في `RibbonControlService`، وداخل دالة `BuildFlat` في `RibbonContentBuilder`).

* **آلية العمل المطلوبة للمحركين:**
  1. **التشخيص قبل البناء:** قبل أن يقوم المحرك بإنشاء القائمة الفرعية (Sub-menu) للجدول المُمدد، يجب أن يتحقق من عدد العناصر (الجداول/الكيانات) التي سيتم وضعها داخل هذه القائمة الأساسية.
  2. **حالة الكيان الوحيد (Single Entity):** إذا كان هناك جدول واحد فقط في هذه القائمة، يتخطى المحرك إنشاء القائمة الفرعية (Sub-menu)، ويقوم بـ "سكب" (Flattening) أزرار المشاهد (Views) مباشرة داخل القائمة الأساسية.
  3. **حالة الكيانات المتعددة (Multiple Entities):** إذا كان هناك عدة جداول (مثل: مواد، عمالة، معدات في نفس القائمة)، يحتفظ المحرك بالسلوك القديم وينشئ قائمة فرعية لكل جدول للحفاظ على التنظيم ومنع اختلاط المشاهد.

* **النتيجة:** واجهة مستخدم أنظف، تقليل عدد النقرات للمستخدم النهائي، وتوحيد السلوك الذكي (Smart UX) في جميع أجزاء النظام سواء المعتمدة على البيانات (Data-Driven) أو المبرمجة مسبقاً (Code-Driven).