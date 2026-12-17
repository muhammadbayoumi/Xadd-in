# دليل الـ log والرسائل — mbiXaddin

**الإصدار:** 3.0 (2026-12-17، الجزء V من الخطة #706)
**النطاق:** أين يُسجَّل كل شيء يحدث في الـ add-in، وبأي اسم ومستوى، وأين يظهر.
**الجمهور:** كل من يكتب سطر log أو رسالة للمستخدم، وكل من يبحث عن سبب مشكلة.

> **ما تغيّر عن الإصدار 2.0.** حُذف الفصلان 3 و4 القديمان (`PipelineLogger.Session` و`PipelineLogger.Alerts` والجدولان `_SYS_PIPELINE_LOG` و`_SYS_PERSISTENT_ALERTS`): لم يكتب فيهما شيء منذ 2026-07-15 (1ff07e37)، وأزالهما PR #710 (الجزء L1). وحُذف كل ما كان يذكر أشياء لم تعد موجودة: `SeverityMapper`، `DiagnosticsPanel`، `SyncLogPanel`، ومفتش ETL بخمسة تبويبات. (#53، #703)

**كيف تقرأ هذا الدليل.** كل قاعدة تذكر مصدرها: الكود (`file:line`)، أو .NET، أو كلمة المالك مسجّلة على issue. ما هو **اختيار الجلسة** نفسها يُكتب كذلك صراحةً. وما يصفه الدليل كـ**هدف** ولم يُنفَّذ بعد يذكر الجزء الذي سينفّذه (L3، L4، L5 في #706)؛ حتى ذلك الحين يكتب الكود الحالي ما هو مذكور تحت «اليوم».

---

## 1. الصورة كاملة

للـ add-in **log واحد**، وأربع طرق أخرى للكلام مع المستخدم أو مع المالك. لا شيء غيرها.

| الطريق | لمن | أين ينتهي | يدوم |
|---|---|---|---|
| **الـ log** — `ILoggerService` | المطوّر والمالك | ملف يومي في `Paths.LogsDir`، يُقرأ في **Log Viewer** | 7 أيام |
| **Telemetry** — `ITelemetryService` | المالك، من أجهزة المستخدمين | خادم Google Apps Script | على الخادم |
| **Dialog** — `DialogHelper` | المستخدم | نافذة modal | لحظة الضغط |
| **شريط الحالة** — `IStatusBarService` | المستخدم | شريط حالة Excel | ثوانٍ |
| **إشعار** — `NotificationCenter` | المستخدم | إشعار داخل الـ add-in | حتى يُغلق |

الـ log نفسه يمرّ إلى telemetry: كل سطر Error أو Critical يُرسَل تلقائياً (§3). لا داعي لاستدعاء `TrackException` بجانب `LogError`.

```
_log.LogXxx(message, source)
        │
        ▼
LoggerService ── يُسقط ما دون Debug (LoggerService.cs:30)
        │        ويحفظ آخر 25 سطراً كـ breadcrumbs ترافق تقارير الأخطاء (:44)
        ├──► FileLogSink       → الملف. بوابة حسب نسخة البناء (§2.3)
        └──► TelemetryLogSink  → Warn فأعلى (LogSinks.cs:328)
                 └─► TelemetryService يرسل Error وCritical فقط (TelemetryService.cs:126)
```

---

## 2. الـ log — `ILoggerService`

### 2.1 اسمه

**«الـ log»** (the log)، ويُقرأ في **Log Viewer**. ليس «developer log» ولا «file log» ولا «diagnostic log» ولا «sync logs»: كلها أسماء وُجدت في التعليقات لنفس الشيء.
*المصدر:* المقترح في #706 §3، يعتمده المالك مع هذا الدليل.

### 2.2 الـ API

```csharp
public interface ILoggerService : IDisposable          // Core/Logging/ILoggerService.cs
{
    void LogTrace(string message, string source = null);   // never recorded today, see §2.3 (#55)
    void LogDebug(string message, string source = null);
    void LogInfo(string message, string source = null);
    void LogWarning(string message, string source = null); // becomes LogWarn in L3
    void LogError(string message, Exception ex = null, string source = null);
    void LogCritical(string message, Exception ex = null, string source = null);
    string GetBreadcrumbs();
    void AddSink(ILogSink sink);
    void RemoveSink(ILogSink sink);
}
```

**`LogWarning` يصبح `LogWarn`** ليطابق اسم المستوى `Warn`. الكود الجديد يكتب `LogWarn` من أول يوم يوجد فيه. *المصدر:* قرار المالك على #706، 2026-12-17: «اعتماده مع LogWarn».
*اليوم:* اسم الدالة `LogWarning`، في 322 استدعاءً. يعيد الجزء **L3** تسميتها، ولا يتغيّر السلوك.

### 2.3 المستويات: مقياس واحد

المقياس الوحيد هو الـ enum `Severity` في `Core/Logging/LogDomain.cs:29`:

| المستوى | الكلمة المكتوبة | متى | مثال |
|---|---|---|---|
| `Trace` | `TRACE` | تتبّع خطوة بخطوة. *اليوم لا يُسجَّل في أي نسخة:* الـ logger يُسقط ما دون Debug (`LoggerService.cs:30`)، فاستعمل `Debug` حتى يُحسم #55 | `"Entering ResolveAttribute()"` |
| `Debug` | `DEBUG` | قيم وسيطة للمطوّر | `"User region resolved: GCC"` |
| `Info` | `INFO` | حدث طبيعي في حياة العمل | `"Sync started for T_DIESEL"` |
| `Warn` | `WARN` | شيء غير متوقع، والعمل استمر | `"Duplicate ENTITY_KEY T_X; the first row wins (CFG_DUPLICATE_KEY)"` |
| `Error` | `ERROR` | عملية فشلت، والـ add-in يكمل | `"HTTP 404 fetching SYS_DEFINITIONS (NET_NOT_FOUND)"` |
| `Critical` | `CRITICAL` | فشل يوقف العملية كلها | `"Database file is corrupted; cannot start"` |

القواعد:
- **الكلمة المكتوبة هي اسم الـ enum بحروف كبيرة.** `CRITICAL` وليس `FATAL`، و`WARN` وليس `WARNING`.
  *المصدر:* `LogDomain.cs:29` (الـ enum نفسه يقول Critical)، و`SeverityConvert.ToText` (`LogDomain.cs:98`)، و.NET `Microsoft.Extensions.Logging.LogLevel.Critical`.
  *اليوم:* الملف يكتب `FATAL` (`LogSinks.cs:216`) والـ breadcrumbs تكتب `CRITICAL` لنفس السطر. يوحّدهما الجزء **L3**.
- **لا مقياس آخر للـ log.** `ValidationSeverity` و`SystemConstants.LogLevels` و`ValidationSeverityConvert` مقاييس موازية؛ الميت منها يُحذف في **L3**. الأماكن التي تخاطب المستخدم (إشعار، dialog) تستعمل Info وWarn وError فقط.
- **قراءة مستوى من نص تمرّ عبر `SeverityConvert.FromText`** (`LogDomain.cs:73`)، ولا تُقارَن الكلمات يدوياً (`== "ERROR"`).

### 2.4 من يرى أي مستوى — قرار المالك

| نسخة البناء | الملف يحفظ | Telemetry يرسل | Log Viewer ومفتش ETL |
|---|---|---|---|
| **Developer** (نسخة Debug على جهاز المالك، أو بناء التشخيص) | Debug فأعلى | Error وCritical | ظاهران |
| **User** (النسخة التي يستلمها الناس) | Error فأعلى | Error وCritical | مخفيان |

*المصدر في الكود:* `LogMode.FileMinSeverity` (`LogSinks.cs:66-67`)، `TelemetryService.cs:126`، `mbiXRibbon.cs:135`.
*المصدر في القرار:* إجابة المالك A على #706 (issuecomment-7804725887)، حرفياً:
> «نعم هذا مقصود لانى  لا اريد ارهاق المستخدمين الععادينن باشياء استطيع حلها وستصل اليهم اما errors فتصل يعنى انا فقط الى بشغل debug»

ومعناها: **ملاحظة في جدول config تُسجَّل على Warn، وهي للمالك وحده في نسخته Debug، عن قصد.** المالك يصلحها في الجدول، فتصل للمستخدمين مُصلحة. ما يكسر العمل فعلاً يُسجَّل Error أو Critical، فيصل لملف المستخدم وللـ telemetry.

فاختر المستوى بهذا السؤال:
- **هل يستطيع المالك إصلاحها في الجدول، والعمل يكمل؟** → `Warn`.
- **هل فشلت عملية يحتاجها المستخدم الآن؟** → `Error`.
- **هل توقف كل شيء؟** → `Critical`.

لا تكتب `Error` لكي «يراها» المالك: الـ telemetry يحمل كل Error من كل جهاز، فيصبح ضجيجاً. ولا تكتب `Debug` معتمداً أنه «يضيع»: الـ breadcrumbs تحفظ آخر 25 سطراً من Debug فأعلى في النسختين، وترافق كل تقرير خطأ (`LoggerService.cs:30, 44`). الذي يضيع فعلاً في Release هو `System.Diagnostics.Debug.WriteLine`.

### 2.5 المصدر (`source`): اسم الكلاس

**القاعدة:**
```csharp
private const string LogSource = nameof(MetadataOrchestrator);
...
_log.LogInfo("Tier-1 schema unchanged", LogSource);
```

- **ثابت واحد لكل كلاس، اسمه `LogSource`، قيمته `nameof(الكلاس)`.** الملفات الجزئية (partial) تشترك فيه.
- **كل استدعاء يمرّر مصدراً.** بدون مصدر يُكتب `App` (`LoggerService.cs:25`)، ولا يعرف أحد من أين جاء السطر.
- **الجزء الداخلي يُكتب في الرسالة، لا في المصدر.** `"Lane B: 12 rows"`، وليس مصدراً اسمه `LaneB`.
- **لا قوس في الرسالة يكرّر المصدر.** لا `"[ConfigResolver] …"` والمصدر هو `ConfigResolver` أصلاً.
- **الـ telemetry يقرأ المصدر:** السطور بالمصدر `Telemetry` أو `GlobalHandler` لا تُرسَل (`TelemetryService.cs:128-129`). من يغيّر هذين الاسمين يغيّر هذا السطر معهما.

*المصدر:* المقترح في #706 §3 (الدراسة وجدت خمسة أسماء للثابت، و27 استدعاءً بلا مصدر، و`IconService` تحت ثمانية مصادر). `nameof` يجعل إعادة تسمية الكلاس تعيد تسمية المصدر معه. اسم `LogSource` **اختيار الجلسة**: هو الاسم الذي لا يُخلط بـ `Source` في كيانات البيانات.
*اليوم:* معظم الكود يكتب `SourceName = "MetaOrch"` وما يشبهه. ينقله الجزء **L4** (a إلى d)، وآخر أجزائه يضيف test يرفض استدعاءً بلا مصدر.

### 2.6 الرموز (codes): `AREA_PROBLEM`

لكل مشكلة معروفة رمز واحد، يُكتب **مرة واحدة في آخر السطر بين قوسين**:

```
Duplicate ENTITY_KEY 'T_DIESEL' in SYS_DEFINITIONS rows 12 and 40; row 12 wins (CFG_DUPLICATE_KEY)
```

- **الشكل:** `AREA_PROBLEM` بحروف كبيرة وشرطة سفلية.
- **المنطقة من قائمة مغلقة:** `CFG` (جدول config)، `MAP` (الربط)، `ING` (الاستيراد)، `SYNC`، `NET`، `LIC`، `UPD`. منطقة جديدة تُضاف إلى هذه القائمة أولاً.
- **رمز واحد لكل مشكلة، معرّف مرة واحدة** في كلاس `FindingCodes`. لا رموز مكتوبة يدوياً في نص الرسالة.
- **المستوى يقول كم هي خطيرة، لا الرمز.** لا بادئة `ERR_`: ملاحظة على Warn لا تحمل `ERR_FORMAT`.
- **لا رمز في أول السطر** (`"[ORPHAN_COLS] …"`): مكانه الآخر، ليبقى أول السطر للكلام.

*المصدر:* المقترح في #706 §3 (الدراسة وجدت حتى أربعة رموز لمشكلة واحدة، و11 من 18 في `SystemConstants.ErrorCodes` غير مستعملة، و`Warn()` يضع `ERR_FORMAT` افتراضياً، `Validation.cs:83-86`). قائمة المناطق وموضع الرمز في الآخر **اختيار الجلسة**.
*اليوم:* `SystemConstants.ErrorCodes` (`SystemConstants.cs:353-379`) ورموز بين أقواس في أول الرسائل. ينشئ `FindingCodes` الجزء **L5**؛ وفحوص config الجديدة (C1 إلى C4) تكتب رموزها بهذا الشكل من البداية.

### 2.7 الملف

**المسار:** `Paths.LogsDir` = `%LocalAppData%\<Vendor>\mbiXaddin\Logs\` (`Core/Paths.cs:31, 39`)
**الاسم:** `mbiXaddin_yyyyMMdd.log` — ملف لكل يوم (`LogSinks.cs:258`، البادئة `Identity.StorageKey`).
**المدة:** 7 أيام؛ الأقدم يُحذف عند البدء (`LogSinks.cs:114, 270`).

**شكل السطر** (`LogSinks.cs:190-204`):
```
[14:23:17.123] [INFO ] [SyncManager] Sync started for T_DIESEL
[14:23:18.789] [ERROR] [HttpClientService] HTTP 404 fetching SYS_DEFINITIONS | EX: WebException: The remote server returned an error
	[Stack]: at ...
```
الرسالة ونص الـ exception يمرّان على `PiiScrubber.Scrub` قبل الكتابة. الـ stack يُكتب لـ Error فأعلى فقط.

### 2.8 مثال

```csharp
public sealed class MyService
{
    private const string LogSource = nameof(MyService);
    private readonly ILoggerService _log;

    public async Task DoWorkAsync()
    {
        _log.LogInfo("DoWork started", LogSource);
        try
        {
            var result = await SomeOperationAsync();
            _log.LogDebug($"Result: {result.Count} items", LogSource);
        }
        catch (HttpRequestException ex)
        {
            // never an empty catch (Conventions, Rule 6)
            _log.LogError($"Fetching the export list failed (NET_FETCH_FAILED)", ex, LogSource);
            throw;
        }
    }
}
```

---

## 3. Telemetry — `ITelemetryService`، حدّ لا يتغيّر من الداخل

```csharp
public interface ITelemetryService      // Infrastructure/Telemetry/TelemetryService.cs:20-30
{
    void TrackIdentity();
    void TrackEvent(string eventName, string category, string detail = null);
    void TrackException(Exception ex, string context, string severity = "WARNING");
}
```

- **الأخطاء تصل وحدها من الـ log.** `TelemetryService.OnSignificantRecord` يرسل كل سطر Error أو Critical (`:119-130`)، مع breadcrumbs، ويُسقط التكرار خلال 5 دقائق (`:66`). استدعِ `TrackException` بنفسك فقط حيث لا يمرّ الخطأ بالـ log، كما في معالج الأخطاء العام (`ThisAddIn.cs:346, 370`).
- **`TrackEvent`** لأحداث الاستعمال المجهولة الهوية (`Addin_Startup`، `*_Click`). لا بيانات شخصية: لا email، ولا مسار فيه اسم مستخدم.
- **كلمات الخادم حدّ.** الخادم يستلم `WARNING` و`ERROR` و`FATAL` (`TelemetryService.cs:207, 344`)، وقد تعتمد تقاريره عليها. هذه الكلمات **لا تتبع** §2.3. إذا تغيّرت، فبتحويل واحد في مكان واحد (`SeverityText`، `:207`) بعد فحص جانب الخادم، وليس بتغيير الكلمات في كل مكان.
  *المصدر:* #706 §3، «Telemetry is a boundary».

---

## 4. ما يراه المستخدم

### 4.1 Dialog — `DialogHelper`

```csharp
DialogHelper.ShowInfo(message, title);       // Infrastructure/UI/DialogHelper.cs:100
DialogHelper.ShowWarning(message, title);    // :106
DialogHelper.ShowError(message, title);      // :103
DialogHelper.ShowSuccess(message, title);    // :109
DialogHelper.ShowConfirm(...);               // :139
DialogHelper.ShowMessage(...);               // :150
```
- من خيط واجهة Excel فقط (Conventions، Rule 1 وRule 9).
- لقرار يحتاج المستخدم الآن، أو فشل في شيء طلبه بنفسه. ليس للمعلومات العادية.
- كلمات أوامر الـ ribbon الخمسة تأتي من `CommandDialogCopy` (`Core/UI/CommandDialogCopy.cs`).

### 4.2 شريط الحالة — `IStatusBarService`

```csharp
public interface IStatusBarService        // Infrastructure/UI/StatusBarService.cs:24
{
    void SetMessage(string service, string detail = null);
    void SetProgress(int percent, string service, string detail = null);
    void Clear();
    IStatusScope BeginScope(string buttonName);   // Update / ReportProgress / Complete
}
```
`StatusBarService` هو **الكاتب الوحيد** في `Application.StatusBar`؛ أي كاتب آخر خطأ (ملف المراجعة، §2). للتقدّم والحالة اللحظية فقط: الرسالة تختفي.

### 4.3 الإشعار — `NotificationCenter`

مستويات `NoticeLevel`: Info وWarning وError (`Core/Notifications/Notifications.cs:29`). لشيء انتهى أو تغيّر ويبقى ظاهراً حتى يُغلق.

---

## 5. أين تقرأ ما حدث

| المكان | ماذا يعرض | يظهر في |
|---|---|---|
| **Log Viewer** | ملفات الـ log في `Paths.LogsDir`، مع تصفية بالمستوى (`UI/TaskPane/Views/LogViewerPanel.cs`) | Developer فقط (`mbiXRibbon.cs:135`) |
| **مفتش ETL** | تبويبان: `console` (حالة كل جدول وملاحظاته، تُحسب حيّة) و`info` (التعريف والأعمدة والمصادر والربط) (`EtlInspectorView.cs:16-17, 49`) | Developer فقط |
| **Schema Guide** | شرح جداول النظام (`SchemaGuidePanel.cs`) | — |
| **الملف نفسه** | `Paths.LogsDir\mbiXaddin_yyyyMMdd.log` | النسختان (User: Error فأعلى) |

ملاحظات مفتش ETL تُحسب عند الفتح من `TableMetadataContext.ValidateCompleteness`؛ لا تُخزَّن في قاعدة البيانات.

---

## 6. قواعد الكتابة

1. **لا `catch` فارغ** (Conventions، Rule 6). سجّل ما حدث بسياق محدّد: ماذا كنت تفعل، وعلى ماذا.
2. **المسارات تمرّ على `Paths.SanitizePath()`** قبل الـ log (Conventions، Rule 4). لا email ولا كلمة سر ولا مفتاح ترخيص.
3. **رسالة تقول ماذا حدث وماذا يفعل القارئ:**
   - ❌ `"PK column resolution failed"`
   - ✅ `"Primary key 'ID' of T_DIESEL has no row in SYS_DATA_MAP; add one to enable its sync (MAP_MISSING_PK)"`
4. **سطر واحد لكل حدث.** لا تسجّل نفس الملاحظة مرتين على مستويين (#700 وجد ذلك في `ValidationLogBridge`؛ يصلحه الجزء L2).
5. **لا سطر يقول شيئاً لم يحدث.** «Row was rejected» لصفّ احتُفظ به كذب في الـ log (#700، L2).

---

## 7. أي طريق أستخدم؟

```
من يحتاج أن يعرف؟
│
├── المستخدم، الآن، وعليه أن يقرّر     → DialogHelper.ShowConfirm
├── المستخدم، فشل في شيء طلبه           → DialogHelper.ShowError  + _log.LogError
├── المستخدم، تقدّم أو حالة لحظية       → IStatusBarService
├── المستخدم، شيء يبقى حتى يُغلق        → NotificationCenter
│
└── المالك أو المطوّر                    → الـ log، بالمستوى من §2.4
      (Error وCritical تصل للـ telemetry وحدها)
```

---

## 8. عند مشكلة عند مستخدم

1. اطلب ملف اليوم من `%LocalAppData%\<Vendor>\mbiXaddin\Logs\`. في نسخة User يحوي Error فأعلى فقط.
2. افحص الـ telemetry: كل Error وCritical من ذلك الجهاز مع آخر 25 سطراً قبله.
3. إن لم يكفِ: شغّل نسخة Developer على جهاز تجربة، واقرأ في Log Viewer.
4. لمشكلة في جدول config: افتح مفتش ETL (Developer)، وابحث في الـ log عن الرمز `CFG_…`.

---

## 9. الأجزاء التي تجعل الكود يطابق هذا الدليل (#706)

| الجزء | ماذا | الحالة |
|---|---|---|
| L1 | حذف الـ log القديم في قاعدة البيانات (#703) | تمّ: PR #710، 16a8a09 |
| L2 | ملاحظات config مرة واحدة وعلى مستواها؛ حذف السطر الكاذب؛ تسجيل ما يُبتلع (#700) | لم يبدأ |
| L3 | مقياس واحد: `CRITICAL` في الملف، حذف المقاييس الميتة، و`LogWarning` → `LogWarn` (#704) | لم يبدأ |
| L4a–d | `LogSource = nameof(…)` في كل كلاس، وtest يرفض استدعاءً بلا مصدر (#704) | لم يبدأ |
| L5 | `FindingCodes` ورموز ملاحظات config (#704) | لم يبدأ |
