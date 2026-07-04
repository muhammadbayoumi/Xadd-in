# دليل نظام الـ Logging و الـ Messaging — mbiXaddin

**الإصدار:** 2.0 (بعد تحديث Error Tracking)
**النطاق:** كل قنوات تسجيل وعرض الرسائل في الـ add-in
**الجمهور:** المطورون الذين يضيفون features جديدة أو يستكشفون مشاكل

---

## 1. نظرة عامة معمارية

### 1.1 الفلسفة

النظام يفصل بين **3 أنواع من الرسائل** بشكل صارم:

| النوع | الجمهور | الدوام | المثال |
|------|---------|-------|--------|
| **Diagnostic Logs** | المطور | 7 أيام | "Connection retry attempt 2/3" |
| **Pipeline Events** | المستخدم المتقدم | 30 يوم | "T_DIESEL: 1247 rows ingested in 3.2s" |
| **Persistent Alerts** | المستخدم العادي | حتى الإصلاح | "T_LV_WIRES: EXPORT_CONFIG malformed" |
| **User Dialogs** | المستخدم العادي | فوري | "Update available — install now?" |
| **Status Messages** | المستخدم العادي | لحظي | "Syncing T_DIESEL... 45%" |

### 1.2 الخريطة الكاملة

```
┌──────────────────────────────────────────────────────────────────┐
│  CHANNELS — قنوات التسجيل المتاحة                                │
├──────────────────────────────────────────────────────────────────┤
│                                                                  │
│  1. ILoggerService           → ملفات نصية (file system)          │
│     LogTrace, LogDebug, LogInfo, LogWarning, LogError, LogCritical│
│                                                                  │
│  2. PipelineLogger.Session   → SQLite (_SYS_PIPELINE_LOG)         │
│     LogSyncStart, LogIngest, LogMapFail, LogValidate, ...         │
│                                                                  │
│  3. PipelineLogger.Alert     → SQLite (_SYS_PERSISTENT_ALERTS)    │
│     LogPersistentAlert, RaiseAlert(AlertCatalog.X, ...)           │
│                                                                  │
│  4. ITelemetryService        → HTTP (Google Apps Script)          │
│     TrackEvent, TrackException, TrackIdentity                     │
│                                                                  │
│  5. DialogHelper             → Modal popup (UI thread)            │
│     ShowInfo, ShowError, ShowWarning, ShowConfirm                 │
│                                                                  │
│  6. IStatusBarService        → Excel status bar                   │
│     SetMessage, SetProgress, Clear                                │
│                                                                  │
└──────────────────────────────────────────────────────────────────┘
```

```
┌──────────────────────────────────────────────────────────────────┐
│  SINKS — أين تنتهي الرسائل                                        │
├──────────────────────────────────────────────────────────────────┤
│                                                                  │
│  📁 File System: %LocalAppData%\mbiXaddin\Logs\                  │
│     └── MBI_YYYYMMDD.log   (rolling daily, 7-day retention)      │
│                                                                  │
│  💾 SQLite: %LocalAppData%\mbiXaddin\Database\mbiX.db            │
│     ├── _SYS_PIPELINE_LOG       (30-day retention)               │
│     └── _SYS_PERSISTENT_ALERTS  (until resolved)                 │
│                                                                  │
│  ☁️ Cloud: Google Apps Script (telemetry endpoint)                │
│     └── analytics events + critical exceptions                   │
│                                                                  │
│  👁️ UI:                                                          │
│     ├── ETL Inspector (5 tabs: Dashboard/Info/Flow/Log/Summary)  │
│     ├── DiagnosticsPanel (DB integrity)                          │
│     ├── LogViewerPanel (live tail)                               │
│     ├── SyncLogPanel (history)                                   │
│     ├── ModalDialog (DialogHelper)                               │
│     └── Excel Status Bar                                         │
│                                                                  │
└──────────────────────────────────────────────────────────────────┘
```

---

## 2. القناة 1 — `ILoggerService` (Diagnostic Logs)

### 2.1 الغرض
سجلات تشخيصية للمطور. **ليست للمستخدم**. تُستخدم لتتبع تنفيذ الكود وحل المشاكل.

### 2.2 API الكامل

```csharp
public interface ILoggerService
{
    void LogTrace(string message, string source = null);    // التفاصيل الدقيقة
    void LogDebug(string message, string source = null);    // معلومات تطوير
    void LogInfo(string message, string source = null);     // أحداث عامة
    void LogWarning(string message, string source = null);  // مشاكل غير حرجة
    void LogError(string message, Exception ex = null, string source = null);
    void LogCritical(string message, Exception ex = null, string source = null);
}
```

### 2.3 مستويات الـ Severity

| المستوى | متى تُستخدم | مثال |
|---------|-------------|------|
| `TRACE` | تتبع الـ execution path | `"Entering ResolveAttribute()"` |
| `DEBUG` | متغيرات وقيم intermediate | `"User region resolved: GCC"` |
| `INFO` | أحداث طبيعية | `"Sync started for T_DIESEL"` |
| `WARN` | مشاكل غير حرجة | `"Cache miss for icon 'export-32'"` |
| `ERROR` | فشل operation | `"HTTP 404 fetching SYS_DEFINITIONS"` |
| `FATAL` | فشل غير قابل للإصلاح | `"DB file corrupted, cannot start"` |

### 2.4 المعامل `source`

**إلزامي عملياً:** كل ملف يجب أن يحتوي:
```csharp
private const string SourceName = "MyComponent";
```

ويمرّر `SourceName` في كل استدعاء:
```csharp
_log.LogInfo("Operation started", SourceName);
```

**القائمة الكاملة لقيم `SourceName` المُستخدَمة الآن (21 module):**

| Source | الموقع |
|--------|--------|
| `Bootstrapper` | Bootstrapper.cs |
| `DataCommand` | DataCommand.cs |
| `DeviceFingerprintService` | DeviceFingerprintService.cs |
| `DownloadEngine` | DownloadEngine.cs |
| `ExportService` | Exportservice.cs |
| `HttpClientService` | HttpClientService.cs |
| `IconService` | IconService.cs |
| `Ingestion` | DataIngestionService.cs |
| `LicenseService` | LicenseService.cs |
| `LocalDb` | LocalDbManager.cs |
| `MetaOrch` | MetadataOrchestrator.cs |
| `MetadataRegistry` | MetadataRegistry.cs |
| `PipelineLog` | PipelineLogger.cs |
| `Ribbon` | mbiXRibbon.cs |
| `RibbonCtrl` | RibbonControlService.cs |
| `SecurityContext` | SecurityContext.cs |
| `Services` | AddinServices.cs |
| `SubCommand` | SubscriptionCommand.cs |
| `SyncManager` | SyncManager.cs |
| `TaskPaneManager` | TaskPaneManager.cs |
| `UpdatePrompt` | UpdatePromptService.cs |

### 2.5 المخرَج (الملف)

**المسار:** `%LocalAppData%\mbiXaddin\Logs\MBI_YYYYMMDD.log`

**الصيغة:**
```
[2026-05-08 14:23:17.123] [INFO ] [SyncManager        ] Sync started for T_DIESEL
[2026-05-08 14:23:17.456] [WARN ] [Ingestion          ] Cache miss for source S_DIESEL_001
[2026-05-08 14:23:18.789] [ERROR] [HttpClientService  ] HTTP 404 fetching SYS_DEFINITIONS
                                                       Exception: System.Net.WebException...
```

**Retention:** 7 أيام (الملفات الأقدم تُحذف تلقائياً عند بدء الـ add-in).

### 2.6 متى تستخدمها

✅ **استخدمها لـ:**
- تتبع flow الكود
- تسجيل قيم intermediate لـ debugging
- تسجيل الـ exceptions للـ post-mortem analysis
- تسجيل أحداث infrastructure (DI registration, bootstrap, shutdown)

❌ **لا تستخدمها لـ:**
- معلومات يحتاجها المستخدم (استخدم Pipeline Events أو Alerts)
- بيانات يجب أن تظهر في UI (استخدم Status Bar أو Dialog)
- معلومات حساسة (PII, passwords, API keys) — قد يشاركها المستخدم في support tickets

### 2.7 مثال كامل

```csharp
public class MyService
{
    private const string SourceName = "MyService";
    private readonly ILoggerService _log;

    public async Task DoWorkAsync()
    {
        _log.LogInfo("DoWork started", SourceName);

        try
        {
            var result = await SomeOperationAsync();
            _log.LogDebug($"Result: {result.Count} items", SourceName);
        }
        catch (HttpRequestException ex)
        {
            // CRITICAL: لا تترك catch فارغ — قاعدة #6
            _log.LogError("HTTP call failed", ex, SourceName);
            throw;
        }
    }
}
```

---

## 3. القناة 2 — `PipelineLogger.Session` (Pipeline Events)

### 3.1 الغرض
سجل تفصيلي لكل خطوة في عملية الـ Sync/ETL. مرئي للمستخدم في **ETL Inspector** tabs.

### 3.2 آلية العمل

```csharp
using (var session = _pipeLog.BeginSession(entityKey, sourceKey))
{
    session.LogSyncStart("Fetching T_DIESEL from source 1/3");

    // ... actual work ...

    session.LogIngest(inserted: 1247, dropped: 0, totalSource: 1247, durationMs: 3200);
    session.LogSyncEnd(success: true, rowCount: 1247);
}
// Dispose() => Flush() to DB automatically
```

### 3.3 الـ API الكامل (29 method)

#### 3.3.1 Lifecycle (دورة حياة الـ Sync)

| Method | متى | معلومات إضافية |
|--------|-----|-----------------|
| `LogSyncStart(message)` | بداية sync لـ entity أو source | اختياري: رسالة وصفية |
| `LogSyncEnd(success, rowCount, message)` | نهاية sync (نجاح أو فشل) | success boolean, row count |
| `LogSyncSkip(reason)` | تخطي sync (cached, blocked, inactive) | السبب |

#### 3.3.2 Validation

| Method | متى |
|--------|-----|
| `LogValidate(passed, errorCount, warnCount, message)` | نتيجة فحص ValidationOrchestrator |

#### 3.3.3 Schema Events

| Method | متى |
|--------|-----|
| `LogSchemaDrift(oldHash, newHash, columnCount)` | اكتشاف schema تغيّر |
| `LogSchemaCreate(columnCount)` | إنشاء جدول جديد |

#### 3.3.4 Mapping (Column Resolution)

| Method | متى |
|--------|-----|
| `LogMapResolve(column, sourceExpression, matchMode, sourceType)` | عمود تم mapping بنجاح |
| `LogMapFail(column, sourceExpression, reason)` | فشل mapping عمود |
| `LogMapConstant(column, value)` | عمود قيمته ثابتة |

#### 3.3.5 Transform Pipeline

| Method | متى |
|--------|-----|
| `LogTransform(column, chain, rawValue, result, rowIndex)` | transform نجح |
| `LogTransformFail(column, chain, rawValue, error, rowIndex)` | transform فشل |

#### 3.3.6 Data Ingestion

| Method | متى |
|--------|-----|
| `LogIngest(inserted, dropped, totalSource, durationMs)` | ملخص نتيجة الـ ingest |
| `LogRowDrop(rowIndex, reason, pkValue)` | صف مرفوض |
| `LogDefaultUsed(column, defaultValue, affectedRows, rowIndex)` | استخدام default value |
| `LogNullStored(column, affectedRows)` | تخزين NULL لأن لا default |
| `LogTypeConvert(column, rawValue, convertedValue, dataType, rowIndex)` | تحويل نوع نجح |
| `LogTypeConvertFail(column, rawValue, targetType, error, rowIndex)` | تحويل نوع فشل |

#### 3.3.7 Preset Resolution

| Method | متى |
|--------|-----|
| `LogPresetOk(presetKey, targetBag, propertyCount)` | preset تم تحميله |
| `LogPresetMissing(presetKey, referencedFrom)` | preset غير موجود |
| `LogPresetFail(presetKey, error)` | preset JSON خاطئ |

#### 3.3.8 Cross-Entity Issues

| Method | متى |
|--------|-----|
| `LogOrphanColumn(entityKey, columnCount)` | columns بدون entity |
| `LogOrphanSource(entityKey)` | source بدون entity |
| `LogNoMapping(sourceKey, profileKey)` | profile بدون mappings |
| `LogDuplicateKey(key, table, displayName)` | مفتاح مكرر |

#### 3.3.9 Access Control

| Method | متى |
|--------|-----|
| `LogAccessBlocked(sourceKey, reason)` | source محظور بسبب license |
| `LogRegionBlocked(sourceKey, reason)` | source محظور بسبب region |

#### 3.3.10 Generic

| Method | متى |
|--------|-----|
| `LogWarning(message, columnKey)` | تحذير عام |
| `LogError(message, details)` | خطأ عام |
| `LogInfo(message)` | معلومة عامة |

### 3.4 الـ Storage

**الجدول:** `_SYS_PIPELINE_LOG`

**الأعمدة:**
```sql
LOG_ID          INTEGER PRIMARY KEY AUTOINCREMENT
SESSION_ID      TEXT    NOT NULL    -- GUID يربط كل أحداث sync run واحد
ENTITY_KEY      TEXT    NOT NULL    -- T_DIESEL, T_BITUMEN, etc.
SOURCE_KEY      TEXT                -- S_DIESEL_001 (null للـ entity-level)
EVENT_TYPE      TEXT    NOT NULL    -- SYNC_START, MAP_FAIL, INGEST, ...
SEVERITY        TEXT    NOT NULL    -- INFO, WARN, ERROR, CRITICAL
MESSAGE         TEXT    NOT NULL
COLUMN_KEY      TEXT                -- لو الحدث column-specific
RAW_VALUE       TEXT                -- القيمة الأصلية قبل transform
RESOLVED_VALUE  TEXT                -- القيمة بعد transform/default
DETAILS_JSON    TEXT                -- بيانات إضافية كـ JSON
ROW_COUNT       INTEGER             -- لـ INGEST, ROW_DROP events
DURATION_MS     INTEGER             -- لـ SYNC_START → SYNC_END
CREATED_AT      TEXT    NOT NULL
```

**Retention:** 30 يوم.
**التنظيف:** تلقائي عند first-flush بعد startup (يحدث مرة في كل session).

### 3.5 الـ EVENT_TYPE constants (40+ نوع)

كل الأنواع موجودة في `PipelineEvent` static class:

```csharp
PipelineEvent.SyncStart        = "SYNC_START"
PipelineEvent.SyncEnd          = "SYNC_END"
PipelineEvent.MapResolve       = "MAP_RESOLVE"
PipelineEvent.MapFail          = "MAP_FAIL"
PipelineEvent.Ingest           = "INGEST"
PipelineEvent.Transform        = "TRANSFORM"
PipelineEvent.TransformFail    = "TRANSFORM_FAIL"
PipelineEvent.RowDrop          = "ROW_DROP"
PipelineEvent.DefaultUsed      = "DEFAULT_USED"
PipelineEvent.TypeConvert      = "TYPE_CONVERT"
PipelineEvent.TypeConvertFail  = "TYPE_CONVERT_FAIL"
PipelineEvent.PresetOk         = "PRESET_OK"
PipelineEvent.PresetFail       = "PRESET_FAIL"
PipelineEvent.PresetMissing    = "PRESET_MISSING"
PipelineEvent.SchemaDrift      = "SCHEMA_DRIFT"
PipelineEvent.SchemaCreate     = "SCHEMA_CREATE"
PipelineEvent.OrphanColumn     = "ORPHAN_COLUMN"
PipelineEvent.OrphanSource     = "ORPHAN_SOURCE"
PipelineEvent.NoMapping        = "NO_MAPPING"
PipelineEvent.DuplicateKey     = "DUPLICATE_KEY"
PipelineEvent.AccessBlocked    = "ACCESS_BLOCKED"
PipelineEvent.RegionBlocked    = "REGION_BLOCKED"
// ... + 10 أخرى
```

### 3.6 العرض في الـ UI

تظهر الأحداث في **ETL Inspector** عبر:
- `EtlLogBuilder.Build()` — في tab "Log"
- `EtlSummaryBuilder.BuildAlerts()` — ملخص في tab "Summary"
- `EtlFlowBuilder.Build()` — visualization للـ flow في tab "Flow"

### 3.7 متى تستخدمها

✅ **استخدمها لـ:**
- تتبع تقدم sync لكل entity/source
- تسجيل تفاصيل mapping/transform/validation
- توثيق ما حدث للـ data (لـ post-mortem)

❌ **لا تستخدمها لـ:**
- مشاكل تظل حتى الإصلاح (استخدم Persistent Alerts)
- رسائل debugging سريعة (استخدم ILoggerService)
- إشعارات للمستخدم العادي (استخدم Dialog أو Status Bar)

---

## 4. القناة 3 — `PipelineLogger.Alerts` (Persistent Alerts)

### 4.1 الغرض
**أهم قناة للمستخدم.** تنبيهات تظل ظاهرة حتى تُحَلّ. مرئية في **ETL Inspector → Persistent Alerts**.

### 4.2 الفرق عن Pipeline Events

| الجانب | Pipeline Event | Persistent Alert |
|--------|----------------|------------------|
| الدوام | session-scoped, 30-day retention | حتى الإصلاح |
| Deduplication | لا (كل event صف جديد) | نعم (UPSERT بـ OCCURRENCE) |
| الجمهور | المستخدم المتقدم | المستخدم العادي |
| العرض | تفاصيل في tab "Log" | شريط إشعارات في كل tab |
| المثال | "MAP_FAIL: column X" (شيء حدث) | "PK_MISSING: T_DIESEL needs a primary key" (شيء يحتاج إصلاح) |

### 4.3 الـ API

#### الطريقة الموصى بها (الجديدة)

```csharp
_pipeLog.RaiseAlert(
    entityKey: "T_LV_WIRES",
    descriptor: AlertCatalog.InvalidJson,
    message: "EXPORT_CONFIG malformed: starts with '['",
    sourceKey: "SYS_DEFINITIONS",     // اختياري
    severityOverride: null);          // اختياري — لو null يأخذ من descriptor
```

#### الطريقة القديمة (للـ legacy code)

```csharp
_pipeLog.LogPersistentAlert(
    entityKey: "T_LV_WIRES",
    sourceKey: null,
    severity: PipelineSeverity.Warn,
    alertType: AlertCatalog.InvalidJson.Type,   // = "INVALID_JSON"
    message: "EXPORT_CONFIG malformed");
```

### 4.4 الـ Alert Types المُسجَّلة (8 حالياً)

كل types معرّفة في `AlertCatalog` (في `PipelineDomain.cs`). الإضافة الجديدة تحتاج فقط ملف واحد.

#### 4.4.1 User Data Alerts (المستخدم يصلحها)

| Type | Severity | Badge | متى |
|------|----------|-------|-----|
| `INVALID_JSON` | WARN | JSON | JSON property خاطئ في Sheet |
| `KEY_SPACES` | WARN | SPACES | ATTRIBUTE_KEY فيه مسافات |
| `VALIDATION_FAIL` | ERROR | VALID | Critical/Error من Validate() |
| `VALIDATION_WARN` | WARN | VALID | Warning من Validate() |

#### 4.4.2 Configuration Alerts (cross-sheet issues)

| Type | Severity | Badge | متى |
|------|----------|-------|-----|
| `PK_MISSING` | ERROR | PK | Primary key بدون mapping |
| `MANDATORY_UNMAPPED` | ERROR | REQ | عمود إلزامي بدون mapping |
| `ORPHAN_MAPPING` | WARN | ORPHAN | mapping لعمود غير موجود |
| `SCHEMA_CHANGED` | WARN | SCHEMA | schema drift detected |

### 4.5 الفئات (Categories)

```csharp
public enum AlertCategory
{
    UserData,       // المستخدم يصلحها في Sheet
    Configuration,  // mismatch بين sheets
    System          // مشكلة تقنية
}
```

### 4.6 Storage

**الجدول:** `_SYS_PERSISTENT_ALERTS`

**الأعمدة:**
```sql
ALERT_ID    INTEGER PRIMARY KEY AUTOINCREMENT
ENTITY_KEY  TEXT    NOT NULL
SOURCE_KEY  TEXT
SEVERITY    TEXT    NOT NULL DEFAULT 'WARNING'
ALERT_TYPE  TEXT    NOT NULL    -- يطابق AlertCatalog.X.Type
MESSAGE     TEXT    NOT NULL    -- max 2000 chars
FIRST_SEEN  TEXT    NOT NULL DEFAULT (datetime('now'))
LAST_SEEN   TEXT    NOT NULL DEFAULT (datetime('now'))
OCCURRENCE  INTEGER NOT NULL DEFAULT 1
IS_RESOLVED INTEGER NOT NULL DEFAULT 0
RESOLVED_AT TEXT
```

**Indexes:**
```sql
IDX_ALERTS_ENTITY    ON (ENTITY_KEY)
IDX_ALERTS_RESOLVED  ON (IS_RESOLVED)
IDX_ALERTS_DEDUP     ON (ENTITY_KEY, ALERT_TYPE, IS_RESOLVED)  -- جديد
```

**Thread safety:** `LogPersistentAlert` تحت `lock(_alertLock)` لمنع duplicate inserts عند المعالجة المتوازية.

**Retry على contention:** SQLite Busy/Locked → 3 retries مع exponential backoff (50ms, 100ms, 150ms).

### 4.7 الـ Resolve Workflow

```csharp
// عند إصلاح المشكلة (مثلاً user أصلح Sheet):
_pipeLog.ResolvePersistentAlert(alertId);

// أو دفعة واحدة لـ entity كامل:
_pipeLog.ResolveAllAlertsForEntity(entityKey);
```

**ملاحظة:** حالياً الـ resolve يحدث تلقائياً عبر deduplication — لو نفس الـ alert لم يتكرر في 30 يوم، يُحذَف بـ `PurgeResolvedAlerts`.

### 4.8 إضافة Alert Type جديد

**الخطوة الوحيدة:** أضف entry في `AlertCatalog` (في `PipelineDomain.cs`):

```csharp
public static readonly AlertDescriptor MyNewAlert = new AlertDescriptor(
    type: "MY_NEW_ALERT",                          // ✅ uppercase snake_case
    badgeStyle: "warn",                            // err | warn | info | skip
    badgeText: "MINE",                             // 3-7 أحرف
    defaultSeverity: PipelineSeverity.Warn,        // Info | Warn | Error | Critical
    category: AlertCategory.UserData,              // أو Configuration | System
    description: "Description of when this fires");

// ثم أضفها للـ master list:
private static readonly AlertDescriptor[] _all = {
    PkMissing,
    // ... الموجودة ...
    MyNewAlert       // ← الجديدة
};
```

**النتيجة الفورية:**
- `_pipeLog.RaiseAlert(key, AlertCatalog.MyNewAlert, msg)` يعمل مباشرة
- ETL Inspector يعرض الـ badge صحيح تلقائياً (لا تعديل في `EtlLogBuilder`)
- Dashboard health summary يحسب الـ count صحيح

### 4.9 متى تستخدمها

✅ **استخدمها لـ:**
- مشاكل في data المستخدم تتطلب إصلاح
- issues تتكرر مع كل sync حتى الإصلاح
- شيء يجب أن يراه المستخدم بدون فتح log files

❌ **لا تستخدمها لـ:**
- transient errors (استخدم session events)
- معلومات معروفة للمستخدم (مثل "sync completed")
- debugging info (استخدم ILoggerService)

---

## 5. القناة 4 — `ITelemetryService` (Cloud Analytics)

### 5.1 الغرض
إرسال events anonymized إلى Google Apps Script للتحليل وتتبع crashes.

### 5.2 API

```csharp
public interface ITelemetryService
{
    void TrackEvent(string eventName, string category, string detail = null);
    void TrackException(Exception ex, string context, string severity = "WARNING");
    void TrackIdentity();
}
```

### 5.3 الاستخدامات الموجودة

| Method | متى |
|--------|-----|
| `TrackIdentity()` | مرة عند bootstrap |
| `TrackEvent("ButtonClick", "UI", "Export")` | UI events |
| `TrackException(ex, "Sync", "ERROR")` | crashes |

### 5.4 المخرَج

HTTP POST إلى Google Apps Script endpoint (محدّد في `Endpoints.TelemetryUrl`).

**ملاحظة على PII:** لا تُرسل بيانات حساسة:
- ❌ `TrackEvent("Login", "Auth", userEmail)` — PII!
- ✅ `TrackEvent("Login", "Auth", "Success")`

### 5.5 متى تستخدمها

✅ **استخدمها لـ:**
- Anonymized usage analytics (feature popularity)
- Crash reporting لـ post-release monitoring
- Identity tracking (license validation telemetry)

❌ **لا تستخدمها لـ:**
- Logging تفصيلي (استخدم ILoggerService)
- معلومات شخصية للمستخدم

---

## 6. القناة 5 — `DialogHelper` (Modal Dialogs)

### 6.1 الغرض
رسائل modal للمستخدم تتطلب اهتمام فوري.

### 6.2 API

```csharp
DialogHelper.ShowInfo(message, title);
DialogHelper.ShowError(message, title);
DialogHelper.ShowWarning(message, title);
DialogHelper.ShowSuccess(message, title);
DialogHelper.ShowConfirm(message, title, primaryButton, secondaryButton);
DialogHelper.ShowMessage(message, title, type, primaryButton, secondaryButton);
```

### 6.3 الاستخدامات الموجودة

| الموقع | متى |
|--------|-----|
| `LicenseService` | "Trial expired" |
| `UpdatePromptService` | "Update available" |
| `Bootstrapper` | "Failed to initialize" |
| `Exportservice` | "No view selected" |

### 6.4 الـ Implementation

`DialogHelper.ShowXxx` تستخدم `ModernDialog.cs` تحت السطح — modal WPF-style window.

**Thread Safety:** يجب الاستدعاء من UI thread فقط. لو من background thread:
```csharp
addinState.UIDispatcher.Invoke(() =>
    DialogHelper.ShowError("...", "Error"));
```

### 6.5 متى تستخدمها

✅ **استخدمها لـ:**
- قرارات تحتاج موافقة المستخدم ("Continue?")
- أخطاء تتطلب اهتمام فوري ("License expired")
- نجاح عمليات حرجة ("Update installed successfully")

❌ **لا تستخدمها لـ:**
- معلومات routine (استخدم Status Bar)
- مشاكل تظل (استخدم Persistent Alert)
- Spam المستخدم بـ dialogs متتالية

---

## 7. القناة 6 — `IStatusBarService` (Excel Status Bar)

### 7.1 الغرض
تحديثات لحظية في شريط حالة Excel السفلي.

### 7.2 API

```csharp
public interface IStatusBarService
{
    void SetMessage(string service, string detail = null);
    void SetProgress(int percent, string service, string detail = null);
    void Clear();

    // Scoped progress reporter:
    IProgressScope BeginScope(string service);
}
```

### 7.3 مثال

```csharp
using (var scope = _statusBar.BeginScope("Sync"))
{
    scope.Update("Fetching metadata...");
    // ... work ...

    scope.ReportProgress(50, "Sync", "T_DIESEL (1/3)");
    // ... work ...

    scope.Complete("Sync completed: 3 entities");
}
// Auto-clears on Dispose
```

### 7.4 العرض

```
Excel status bar:
[Sync] Fetching metadata...                          [══════----] 45%
```

### 7.5 متى تستخدمها

✅ **استخدمها لـ:**
- progress للـ long-running operations
- معلومات سريعة لا تحتاج dialog
- background tasks visibility

❌ **لا تستخدمها لـ:**
- معلومات يجب أن يقرأها المستخدم بدقة (يختفي بسرعة)
- مشاكل تتطلب action

---

## 8. UI Panels — أين تظهر الرسائل

### 8.1 ETL Inspector (الأهم)

**الموقع:** TaskPane → ETL Inspector
**الـ Tabs:**

| Tab | المحتوى | المصدر |
|-----|---------|--------|
| 📊 **Dashboard** | Health summary, persistent alerts global, orphan tables | `EtlDashboardBuilder` |
| 📋 **Info** | Entity definition, columns, sources, mappings | `EtlInfoBuilder` |
| ▶ **Flow** | Visual pipeline diagram | `EtlFlowBuilder` |
| 📈 **Log** | Pipeline events for last sync session | `EtlLogBuilder` |
| 📑 **Summary** | High-level summary + alerts for entity | `EtlSummaryBuilder` |

### 8.2 DiagnosticsPanel

**الموقع:** TaskPane → Diagnostics
**المحتوى:**
- DB integrity check
- Orphan tables/files
- Performance metrics
- Memory usage

### 8.3 LogViewerPanel

**الموقع:** TaskPane → Log Viewer
**المحتوى:** Live tail لـ `MBI_YYYYMMDD.log`

### 8.4 SyncLogPanel

**الموقع:** TaskPane → Sync History
**المحتوى:** ملخص كل sync runs عبر آخر 30 يوم

### 8.5 Schema Guide Panel

**الموقع:** TaskPane → Schema Guide
**المحتوى:** Documentation للـ system tables (SYS_DEFINITIONS, SYS_SCHEMA_RULES, etc.)

---

## 9. Severity Conventions الموحَّدة

### 9.1 الـ 4 Scales

| Scale | القيم | الاستخدام |
|-------|-------|----------|
| **ValidationSeverity** (enum) | Info, Warning, Error, Critical | داخل `Validate()` methods |
| **PipelineSeverity** (string consts) | "INFO", "WARN", "ERROR", "CRITICAL" | في `_SYS_PIPELINE_LOG.SEVERITY` |
| **LoggerService** (string) | "TRACE", "DEBUG", "INFO ", "WARN ", "ERROR", "FATAL" | في log files |
| **DB SEVERITY** (free text) | متغير (legacy: "WARNING") | في `_SYS_PERSISTENT_ALERTS.SEVERITY` |

### 9.2 التحويل الموحَّد عبر `SeverityMapper`

```csharp
// من Validation enum إلى string (لـ persistent alerts):
string sev = SeverityMapper.FromValidation(ValidationSeverity.Error);
// → "ERROR"

// لتنظيف القيم القادمة من DB (يحل WARN/WARNING inconsistency):
string canonical = SeverityMapper.Normalize(rowSeverity);
// "WARNING" → "WARN", "Critical" → "CRITICAL"

// لتحويل لـ CSS class في ETL HTML:
string cls = SeverityMapper.ToCssClass(severity);
// → "error" | "warning" | "info"

// للفحص هل blocking error:
bool blocking = SeverityMapper.IsBlocking(ValidationSeverity.Critical);
// → true (Critical and Error are blocking)

bool isError = SeverityMapper.IsErrorLevel("CRITICAL");
// → true
```

### 9.3 القاعدة الذهبية

**كل تحويل بين severity scales يجب أن يمر عبر `SeverityMapper`.**

❌ لا تكتب: `severity == "ERROR"` أو `severity.ToLower() == "warn"`
✅ اكتب: `SeverityMapper.IsErrorLevel(severity)` أو `SeverityMapper.Normalize(severity) == PipelineSeverity.Warn`

---

## 10. Logging Best Practices

### 10.1 لا تترك `catch` فارغ (قاعدة #6)

```csharp
// ❌ خاطئ — يبتلع الخطأ بصمت
try { DoWork(); }
catch { }

// ❌ خاطئ — message عام
try { DoWork(); }
catch (Exception ex) { _log.LogError("Error", ex, SourceName); }

// ✅ صحيح — context محدد
try { DoWork(); }
catch (HttpRequestException ex)
{
    _log.LogError(
        $"DoWork failed during HTTP call to {endpointUrl}: {ex.Message}",
        ex, SourceName);
    throw; // أو fallback مناسب
}
```

### 10.2 PII Safety

```csharp
// ❌ يكشف email في log
_log.LogInfo($"User {userEmail} logged in", SourceName);

// ✅ آمن
_log.LogInfo($"User logged in (region: {region})", SourceName);

// ✅ آمن للـ debugging مع hashing
_log.LogDebug($"User hash: {Hash(userEmail).Substring(0, 8)}", SourceName);
```

### 10.3 اختر القناة الصحيحة

```csharp
// مشكلة: "the JSON cell is malformed"

// ❌ خاطئ — لن يراها المستخدم
_log.LogError($"JSON parse failed for {entityKey}", null, SourceName);

// ❌ خاطئ — تختفي بعد session
session.LogError($"JSON parse failed", null);

// ✅ صحيح — تظل حتى الإصلاح
_pipeLog.RaiseAlert(entityKey, AlertCatalog.InvalidJson,
    $"EXPORT_CONFIG malformed at position {pos}");
```

### 10.4 رسائل واضحة للمستخدم

```csharp
// ❌ غامض — المستخدم لا يفهم
_pipeLog.RaiseAlert(entityKey, AlertCatalog.PkMissing,
    "PK column resolution failed");

// ✅ واضح — يخبر المستخدم بالضبط ماذا يفعل
_pipeLog.RaiseAlert(entityKey, AlertCatalog.PkMissing,
    $"Primary key '{pkColumn}' has no row in SYS_DATA_MAP. " +
    $"Add a mapping for '{pkColumn}' to enable sync.");
```

### 10.5 Performance — لا تعمل work إذا level disabled

```csharp
// ❌ يبني string دائماً حتى لو DEBUG غير مفعّل
_log.LogDebug($"State: {ExpensiveSerialize(state)}", SourceName);

// ✅ افحص أولاً
if (_log.IsDebugEnabled)
    _log.LogDebug($"State: {ExpensiveSerialize(state)}", SourceName);
```

(ملاحظة: `IsDebugEnabled` غير موجود حالياً في `ILoggerService` — لو احتجته كـ feature، أضفه.)

---

## 11. Decision Tree — أي قناة أستخدم؟

```
الرسالة هل لمستخدم نهائي أم لمطور؟
│
├── المستخدم النهائي
│   │
│   ├── يحتاج action فوري؟
│   │   ├── نعم  → DialogHelper.ShowConfirm
│   │   └── لا   → ↓
│   │
│   ├── يجب أن يبقى ظاهراً حتى الإصلاح؟
│   │   ├── نعم  → PipelineLogger.RaiseAlert (Persistent)
│   │   └── لا   → ↓
│   │
│   ├── progress / لحظي؟
│   │   ├── نعم  → IStatusBarService
│   │   └── لا   → ↓
│   │
│   └── معلومة عن sync run؟
│       └── PipelineSession.LogXxx
│
└── المطور
    │
    ├── تتبع flow / debugging؟
    │   └── ILoggerService.LogDebug/LogTrace
    │
    ├── خطأ في operation؟
    │   └── ILoggerService.LogError + ربما TelemetryService.TrackException
    │
    └── analytics لـ usage tracking؟
        └── ITelemetryService.TrackEvent
```

---

## 12. مثال متكامل — كل القنوات في scenario واحد

```csharp
public class ExampleService
{
    private const string SourceName = "ExampleService";
    private readonly ILoggerService _log;
    private readonly PipelineLogger _pipeLog;
    private readonly IStatusBarService _statusBar;
    private readonly ITelemetryService _telemetry;

    public async Task SyncEntityAsync(string entityKey)
    {
        // 1. Status Bar — feedback لحظي
        using (var scope = _statusBar.BeginScope("Sync"))
        {
            scope.Update($"Syncing {entityKey}...");

            // 2. Logger — diagnostic للمطور
            _log.LogInfo($"Sync started for {entityKey}", SourceName);

            // 3. PipelineSession — تفصيل للـ ETL Inspector
            using (var session = _pipeLog.BeginSession(entityKey))
            {
                session.LogSyncStart();

                try
                {
                    // ... work ...

                    if (jsonParseFailed)
                    {
                        // 4. Persistent Alert — يبقى للمستخدم
                        _pipeLog.RaiseAlert(
                            entityKey,
                            AlertCatalog.InvalidJson,
                            $"EXPORT_CONFIG malformed in cell");

                        session.LogError("JSON parse failed");
                        scope.Complete("Sync skipped (data error)");
                        return;
                    }

                    session.LogIngest(inserted: 100, dropped: 0,
                        totalSource: 100, durationMs: 1500);
                    session.LogSyncEnd(success: true, rowCount: 100);
                    scope.Complete($"Sync completed: 100 rows");
                }
                catch (HttpRequestException ex)
                {
                    // 5. Telemetry — تتبع crashes
                    _telemetry.TrackException(ex, "Sync", "ERROR");

                    // 6. Dialog — لو حرج جداً (نادراً في sync background)
                    // DialogHelper.ShowError($"Sync failed: {ex.Message}");

                    session.LogError($"Sync failed: {ex.Message}");
                    _log.LogError($"HTTP error during sync of {entityKey}",
                        ex, SourceName);
                    throw;
                }
            }
        }
    }
}
```

---

## 13. Troubleshooting — كيف تجد الرسائل

### 13.1 المستخدم يبلّغ عن مشكلة

| الخطوة | افتح | ابحث عن |
|--------|------|---------|
| 1 | ETL Inspector → Persistent Alerts | المشاكل النشطة |
| 2 | ETL Inspector → entity → Log tab | تفاصيل آخر sync |
| 3 | LogViewerPanel أو ملف `MBI_YYYYMMDD.log` | تفاصيل تقنية |
| 4 | DiagnosticsPanel | DB integrity |

### 13.2 SQL Queries مفيدة

```sql
-- كل الـ alerts النشطة
SELECT * FROM _SYS_PERSISTENT_ALERTS
WHERE IS_RESOLVED = 0
ORDER BY SEVERITY DESC, LAST_SEEN DESC;

-- آخر sync لـ entity معيّن
SELECT * FROM _SYS_PIPELINE_LOG
WHERE ENTITY_KEY = 'T_DIESEL'
  AND SESSION_ID = (
    SELECT SESSION_ID FROM _SYS_PIPELINE_LOG
    WHERE ENTITY_KEY = 'T_DIESEL' AND EVENT_TYPE = 'SYNC_START'
    ORDER BY CREATED_AT DESC LIMIT 1
  )
ORDER BY CREATED_AT;

-- top alert types (frequency)
SELECT ALERT_TYPE, COUNT(*) as cnt, SUM(OCCURRENCE) as total_occurrences
FROM _SYS_PERSISTENT_ALERTS
WHERE IS_RESOLVED = 0
GROUP BY ALERT_TYPE
ORDER BY total_occurrences DESC;

-- failed transforms
SELECT ENTITY_KEY, COLUMN_KEY, COUNT(*) as fail_count
FROM _SYS_PIPELINE_LOG
WHERE EVENT_TYPE = 'TRANSFORM_FAIL'
  AND CREATED_AT > datetime('now', '-7 days')
GROUP BY ENTITY_KEY, COLUMN_KEY
ORDER BY fail_count DESC;
```

---

## 14. Quick Reference Cheatsheet

### 14.1 Imports المطلوبة

```csharp
using mbiXaddin.Infrastructure.Logging;       // ILoggerService
using mbiXaddin.Infrastructure.Pipeline;      // PipelineLogger, AlertCatalog, SeverityMapper
using mbiXaddin.Infrastructure.UI;            // IStatusBarService
using mbiXaddin.Core.Validation;              // ValidationSeverity
```

### 14.2 الـ Singletons المتاحة عبر DI

```csharp
ILoggerService          _log;
PipelineLogger          _pipeLog;
IStatusBarService       _statusBar;
ITelemetryService       _telemetry;
ValidationOrchestrator  _validator;  // للـ entities validation
```

### 14.3 الأسطر الأكثر استخداماً

```csharp
// 1. Diagnostic log
_log.LogInfo("Operation started", SourceName);
_log.LogError("Operation failed", ex, SourceName);

// 2. Pipeline event (يحتاج session مفتوح)
using (var session = _pipeLog.BeginSession(entityKey))
{
    session.LogSyncStart();
    session.LogIngest(inserted, dropped, total, durationMs);
    session.LogSyncEnd(success: true);
}

// 3. Persistent alert
_pipeLog.RaiseAlert(entityKey, AlertCatalog.InvalidJson,
    "EXPORT_CONFIG malformed");

// 4. User dialog
DialogHelper.ShowError("License expired", "Activation Required");

// 5. Status bar
using (var scope = _statusBar.BeginScope("Export"))
{
    scope.Update("Generating Excel...");
    scope.ReportProgress(50, "Export", "Writing rows");
    scope.Complete("Export completed");
}

// 6. Telemetry
_telemetry.TrackEvent("ButtonClick", "Ribbon", "Export");
_telemetry.TrackException(ex, "Sync", "ERROR");
```

### 14.4 Error Handling Pattern (المُوصَى به)

```csharp
try
{
    using (var session = _pipeLog.BeginSession(entityKey))
    {
        session.LogSyncStart();
        // ... work ...
        session.LogSyncEnd(success: true, rowCount: count);
    }
}
catch (SpecificException ex)
{
    _log.LogError($"Specific failure for {entityKey}", ex, SourceName);
    _pipeLog.RaiseAlert(entityKey, AlertCatalog.RelevantAlertType,
        $"User-friendly description: {ex.Message}");
    // optionally: _telemetry.TrackException(ex, "Context", "ERROR");
    throw;
}
```

---

## 15. ملاحظات للمطورين الجدد

### 15.1 القواعد الذهبية

1. **لا تترك catch فارغ.** كل exception يجب يُسجَّل أو يُعاد رميه.
2. **اختر القناة الصحيحة.** المستخدم لا يقرأ log files. المطور لا يحتاج dialogs.
3. **استخدم `AlertCatalog` للـ alerts.** لا تخترع alert types جديدة inline.
4. **استخدم `SeverityMapper` لكل تحويل.** لا تكتب `severity == "ERROR"`.
5. **اكتب رسائل بالإنجليزية.** قاعدة #8.
6. **لا تكشف PII في log.** emails, passwords, API keys.

### 15.2 عند إضافة feature جديد

اسأل نفسك:
- هل المستخدم يحتاج يعرف عن هذا؟ → channel للمستخدم (alert/dialog/status)
- هل المطور يحتاج debug هذا لاحقاً؟ → ILoggerService
- هل هذا جزء من sync pipeline؟ → PipelineSession
- هل هذه مشكلة data في Sheet؟ → PipelineLogger.RaiseAlert

### 15.3 عند debugging مشكلة عند مستخدم

1. اطلب منه يفتح **ETL Inspector → Dashboard**
2. screenshot للـ Persistent Alerts
3. اطلب ملف `MBI_YYYYMMDD.log` من `%LocalAppData%\mbiXaddin\Logs\`
4. لو لازم: SQL query على `_SYS_PIPELINE_LOG` (راجع section 13.2)

---

**نهاية الدليل**

*للأسئلة الفنية حول قنوات معينة، راجع الـ source code للـ component المحدد:*
- *`LoggerService.cs` للـ ILoggerService*
- *`PipelineLogger.cs` للـ Pipeline events والـ Persistent Alerts*
- *`PipelineDomain.cs` لقائمة الـ alert types والـ event taxonomy*
- *`SeverityMapper.cs` للـ severity translations*
- *`DialogHelper.cs` للـ modal dialogs*
- *`StatusBarService.cs` للـ Excel status bar*
- *`TelemetryService.cs` للـ cloud telemetry*