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