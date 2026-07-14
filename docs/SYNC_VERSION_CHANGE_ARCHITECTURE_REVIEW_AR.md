# تقرير معماري لفحص خلل مزامنة البيانات عند تغيير `VERSION_TAG`

## بيانات الوثيقة

| البند | القيمة |
|---|---|
| الغرض | تسليم تحليل قابل للمراجعة إلى قسم التعديل قبل البدء في التنفيذ |
| الحالة | ✅ **نُفِّذ بالكامل** (14 يوليو 2026) — كان مقترحًا، والآن كل القرارات معتمَدة ومطبَّقة ومُختبَرة. راجع **«ملحق أ: حالة التنفيذ»** في نهاية الوثيقة. |
| النطاق | مزامنة بيانات الجداول وبيانات التعريف وحالة SQLite وعرض نتيجة المزامنة |
| خارج النطاق | تغيير قاعدة المستخدم أو تعديل Google Sheets |
| تاريخ التحليل | 13 يوليو 2026 · تاريخ اكتمال التنفيذ | 14 يوليو 2026 |
| مستوى الخطورة | `Critical` لسلامة الكتابة و`ReplaceAll` متعدد المصادر، و`High` لدقة قرار المزامنة والواجهة |

> **تحديث (14 يوليو 2026):** هذا التقرير كان تحليلًا-قبل-التنفيذ. **جرى تنفيذه بالكامل** لاحقًا بمراجعة مصحّحة قِطعة-بقطعة (لم يُطبَّق «عَمْيًا»)، وبعض القرارات **تباعدت عن الاقتراح الأصلي** لأسباب هندسية. لا تعتمد على تفاصيل التصميم في المتن أدناه دون مراجعة **ملحق أ** الذي يوثّق ما نُفِّذ فعلًا، وما تباعد، وما أُلغي/أُجِّل.

---

## 1. الملخص التنفيذي

أبلغ المستخدم أن المزامنة تعود أحيانًا برسالة `No Changes` رغم تعديل نسخة المصدر في جدول DataSource.

بالنسبة إلى **الواقعة المرصودة في سجل 13 يوليو**، هناك مساران مدعومان بالدليل: التشغيلات اليدوية لم تر اختلافًا في مدخلات القرار المستلمة، ثم استخدم إقلاع 09:03 كاشًا لم يراجع المصدر البعيد. ولا يمكن الجزم أيهما يطابق تعديل المستخدم قبل معرفة وقته و`SOURCE_KEY`.

وكشفت مراجعة الكود، بصورة مستقلة عن إثبات سبب الواقعة بعينها، أربع مجموعات مترابطة من العيوب والمخاطر:

1. **مصدر بيانات التعريف غير ممثل بصدق:** التشغيل قد يبني الـRegistry من كاش SQLite مدته 24 ساعة ثم يعامله `SyncManager` كما لو كان جلبًا حيًا من الخادم. كما أن `Update Table` لا يعيد تحميل بيانات التعريف أصلًا.
2. **قرار المصدر ونتيجته غير دقيقين:** حالات تطابق البصمة، وعدم حلول الموعد، وغياب رابط التنزيل تُجمع كلها تحت `Unchanged`، ثم تعرض الواجهة `No Changes`. كذلك يفحص `SyncFreq` قبل تغير النسخة في المسار اليدوي.
3. **كتابة البيانات وحفظ حالة المزامنة غير ذريين:** قد تفشل أو تتراجع كتابة SQLite بينما تُحفظ النسخة والبصمة الجديدتان، فتقول الجولة التالية `No Changes` على بيانات لم تُكتب فعليًا. هذا خطر سلامة مستقل؛ لا يوجد دليل أنه وقع في التشغيلات المرصودة.
4. **دلالات الحذف و`ReplaceAll` متعدد المصادر غير متماسكة:** حذف مصدر قد يزيل حالته فقط ويترك صفوفه، و`ReplaceAll` قد يتناوب بين مصادر الجدول ويمحو أحدها في كل جولة. هذا أيضًا خطر مستقل يحتاج إصلاحًا، لا تفسيرًا مثبتًا للحادثة الحالية.

الاستنتاج الدقيق للحادثة المرصودة هو:

- في المزامنات اليدوية الكاملة بين 08:37 و08:49، تم تجاوز TTL بالفعل ونجح الجلب الحي والحفظ، ثم وصلت قيم أدت إلى نفس `DecisionHash` المحفوظ. هذا يتسق مع أن TSV لم يعرض نصًا جديدًا، لكنه لا يثبت أن القيم كانت “قديمة” بالنسبة إلى تعديل المستخدم دون توقيت التعديل وقراءة TSV الخام.
- عند إقلاع 09:03، استُخدم كاش SQLite صراحة لأن عمره أقل من 24 ساعة؛ لذلك أي تعديل حدث بعد آخر جلب حي عند 08:49 لم يكن قابلًا للرؤية في هذا الإقلاع.
- لا يمكن إعلان TTL سببًا وحيدًا لكل الحالات دون معرفة `SOURCE_KEY` ووقت التعديل ونوع الزر المستخدم.

الرأي المعماري النهائي هو تنفيذ الإصلاح على مسارين مرتبين:

- **مسار السلامة العاجل:** منع ختم نسخة جديدة قبل نجاح data/schema/state، وإصلاح تخطيط `ReplaceAll` متعدد المصادر أو منعه مؤقتًا، وإرجاع provenance صريحة، وتحديث metadata في `Update Table`، وفصل أسباب النتائج.
- **مسار التقوية التالي:** استخراج سياسة قرار قابلة للاختبار، واعتماد fingerprint من الإصدار الثاني، وإكمال دلالات source-set والحذف والهجرة.

---

## 2. صياغة المشكلة

### 2.1 السلوك المرصود

1. يتم تعديل نسخة مصدر في DataSource Table.
2. يبدأ المستخدم أو الإقلاع عملية SYNC.
3. تنتهي العملية سريعًا برسالة `No Changes`.
4. لا تتغير بيانات الجدول المحلي، أو لا يستطيع المستخدم إثبات أن التطبيق رأى النسخة الجديدة.

### 2.2 السلوك المتوقع

عندما تصل `VERSION_TAG` جديدة وموثوقة إلى التطبيق يجب أن يحدث الآتي:

1. يتعرف النظام صراحة على الانتقال من النسخة القديمة إلى الجديدة.
2. يتجاوز اختلاف النسخة أي حد زمني يمنع المزامنة الخلفية.
3. يحصل النظام على `SOURCE_URI` حي ويحمّل المحتوى.
4. يتحقق من المحتوى ويحوّله.
5. يكتب البيانات وحالة النسخة في transaction صحيحة.
6. لا يُعلن النجاح إلا بعد commit ناجح.
7. تعرض الواجهة `Data Updated`، أو تعرض سببًا صريحًا يمنع التحديث.

يجب ألا تظهر `No Changes` إلا إذا تحقق النظام من مصدر authoritative حديث، وفحص كل المصادر المؤهلة، وثبت أن النسخة والبصمة متطابقتان بالفعل.

### 2.3 أثر المشكلة

- بيانات قديمة تظهر للمستخدم باعتبارها حديثة.
- صعوبة التمييز بين كاش قديم، أو فشل شبكة، أو نسخة متطابقة، أو رابط مفقود.
- احتمال ختم حالة مزامنة جديدة على بيانات لم تُكتب.
- احتمال بقاء صفوف مصدر محذوف أو فقد صفوف في جدول متعدد المصادر.
- ارتفاع تكلفة الدعم لأن سجل `version match` لا يثبت أن النسخة قورنت في كل المسارات.

---

## 3. الأدلة المؤكدة وحدود الاستنتاج

### 3.1 أدلة من التشغيل الفعلي

سجل 13 يوليو يبين ما يلي:

مواد الفحص المحلية، بصيغة قابلة للنقل بين الأجهزة:

- السجل: `%LOCALAPPDATA%\MBI\mbiXaddin\Logs\mbiXaddin_20260713.log`.
- قاعدة الحالة والبيانات: `%APPDATA%\MBI\mbiXaddin\Data\mbiXaddin_Local.db`.

تم فحصهما للقراءة فقط. عند إرسال التقرير خارج جهاز المشكلة، يُرفق الجزء الزمني المعني من السجل بعد تنقيحه، ولا تُرسل قاعدة المستخدم كاملة ما لم تعتمد قناة آمنة لذلك.

| الوقت المحلي | نوع التشغيل | ما حدث | النتيجة |
|---|---|---|---|
| 08:37–08:49 | مزامنة يدوية كاملة | `Force=True`، ثم جلب وحفظ metadata حية، وإدخال 11/11 صفًا في `_SYS_DATA_SOURCES` | وصلت قيم أنتجت نفس البصمات المحفوظة، ثم `11 Unchanged` |
| 09:03 | إقلاع تلقائي | `Force=False` ثم `Metadata is fresh. Loading from SQLite` | لم يحدث remote metadata fetch، ثم `11 Unchanged` |

كما أن قراءة قاعدة SQLite المحلية أظهرت:

- `VERSION_TAG` الحالية تساوي `SOURCE_VERSION` المحفوظة لكل المصادر الأحد عشر.
- `CONTEXT_PROPS` فارغ لكل المصادر الحالية، وبالتالي `SyncFreq` ليس سبب التشغيلات المرصودة في هذا السجل؛ لا نعمم ذلك على واقعة مجهولة الوقت أو المصدر.
- أمثلة القيم المستلمة هي نصوص تواريخ معروضة، مثل `Wednesday 1 July 2026` و`Sunday 12 July 2026`.

### 3.2 ما يمكن إثباته

- الإقلاع 09:03 لم يراجع المصدر البعيد بسبب TTL.
- المزامنات اليدوية السابقة راجعت رابط metadata الحي، لكنها لم تستلم مدخل قرار ينتج بصمة مختلفة.
- `Update Table` يستخدم Registry الحالية ولا يجلب metadata.
- `VERSION_TAG` تدخل في قرار المصدر الحالي.
- رسالة `No Changes` تجمع أسبابًا متعددة وغير متكافئة.

### 3.3 ما لا يمكن إثباته دون معلومات إضافية

- هل تعديل المستخدم سبق 08:49 أم لحقه؟
- ما `SOURCE_KEY` الذي عُدّل؟
- هل استُخدم زر SYNC الكامل أم `Update Table` أم الاعتماد على الإقلاع؟
- هل التعديل تم في الـWorkbook والـTab المنشورين فعليًا أم في نسخة أخرى؟
- هل النص الخام المصدّر من TSV تغير، أم تغيرت فقط القيمة الداخلية/صيغة الخلية؟

### 3.4 شجرة الحسم التشخيصية

عند إعادة إنتاج المشكلة يجب تنفيذ الفحص التالي بالترتيب:

1. قراءة صف `SOURCE_KEY` من رابط TSV الخام مع cache-buster.
2. مقارنة القيمة الخام مع `_SYS_DATA_SOURCES.VERSION_TAG`.
3. مقارنة القيمة المحلية مع `_SYS_SYNC_STATE.SOURCE_VERSION`.
4. مراجعة نوع الطلب: Startup / Reconnect / ManualAll / ManualEntity.
5. مراجعة metadata provenance: Live / Cache / Fallback.
6. مقارنة البصمة القديمة والجديدة وسبب القرار.
7. إذا بدأت الكتابة، التحقق من commit وعدد الصفوف قبل مراجعة state.

تفسير النتائج:

| الحالة | التشخيص |
|---|---|
| TSV الخام ما زال قديمًا | مشكلة نشر/Workbook/Tab/GID/Header/تنسيق قيمة |
| TSV جديد وRegistry قديمة | مشكلة metadata cache أو مسار `Update Table` |
| `ObservedVersion` تختلف عن `StoredVersion` لكن البصمة متطابقة | collision أو خلل في حساب/حفظ البصمة |
| النسخة ثابتة لكن mapping/profile تغيّر ولم تتغير البصمة | حقول مؤثرة غير ممثلة في البصمة |
| البصمة مختلفة لكن البيانات لم تتغير | فشل تنزيل/تحويل/كتابة أو ختم state غير ذري |

---

## 4. مصدر الحقيقة الفعلي

الكود لا يقرأ أي جدول يحمل اسمًا عامًا مثل `VERSION`. العقد الحالي هو:

- المصدر البعيد: Google Sheet منشور.
- تبويب DataSource المحدد: `gid=434807667`.
- اسم العمود المطلوب: `VERSION_TAG`.
- المفتاح الحقيقي للسجل: `SOURCE_KEY`، وليس اسم الجدول فقط.

المراجع:

- `mbiXaddin/Core/Endpoints.cs:62-78`
- `mbiXaddin/Core/Entities/DataSourceEntity.cs:100-150`
- `mbiXaddin/Infrastructure/Services/MetadataOrchestrator.cs:1534-1564`

ملاحظات تشغيلية مهمة:

1. عنوان `VERSION` لا يُعد alias لـ`VERSION_TAG` وسيُتجاهل.
2. parser يعمل `Trim`؛ تغيير المسافات وحدها لا يصنع نسخة جديدة.
3. التطبيق يقارن النص الذي وصله من TSV بعد `Trim`. إذا كان TSV المصدّر يعرض النص نفسه بعد تعديل قيمة تاريخ أو رقم، فسيظل `VERSION_TAG` مطابقًا؛ يجب تأكيد ذلك بقراءة endpoint الخام بدل افتراض شكل التصدير.
4. يجب استخدام نسخة نصية صريحة وغير ملتبسة مثل `20260713-02` أو hash محتوى.
5. تعديل نسخة SQLite المحلية لا يغير مصدر الحقيقة؛ المزامنة اليدوية التالية تعيد ملء `_SYS_DATA_SOURCES` من المصدر المنشور.

---

## 5. كيف يعمل SYNC حاليًا

### 5.1 المداخل

| المحفز | الاستدعاء الحالي | تحديث metadata | نطاق البيانات |
|---|---|---|---|
| Startup | `RunAsync(forceMetaRefresh:false, isUserAction:false)` | كاش 24 ساعة أو live عند الحاجة | جميع الكيانات المرئية |
| Network Recovery | `RunAsync(forceMetaRefresh:false, isUserAction:false)` | كاش أو live | جميع الكيانات المرئية |
| Manual All | `RunAsync(forceMetaRefresh:true, isUserAction:true)` | live إجباري، أو fallback عند الفشل | جميع الكيانات المرئية |
| Manual Entity / Update Table | `SyncEntityAsync(entityKey)` | لا يوجد | كيان واحد من Registry الحالية |

المراجع:

- `mbiXaddin/Core/Bootstrap/Bootstrapper.cs:263-297`
- `mbiXaddin/Core/Bootstrap/Bootstrapper.cs:575-628`
- `mbiXaddin/UI/Commands/DataCommand.cs:117-184`
- `mbiXaddin/UI/Commands/ActionRouter.cs:254-273`
- `mbiXaddin/Infrastructure/Services/SyncManager.cs:369-397`

### 5.2 مسار الإقلاع

عند الإقلاع:

1. يتم فحص الشبكة.
2. إذا كانت الحالة Online يبدأ Lane الرخصة والبيانات.
3. تتم محاولة فحص الرخصة، أو يستمر النظام بالحالة المحفوظة عند timeout/failure.
4. يستدعى `SyncManager.RunAsync` مع `forceMetaRefresh:false`.
5. إذا كان marker `_METADATA_SYNC` أحدث من 24 ساعة، تُبنى Registry من SQLite.
6. إذا كانت metadata غير متاحة أو cache غير صالح، يتم الجلب الحي.
7. قد يجبر `FindPendingDownloadReason` الجلب الحي عند first sync أو tier/region heal.
8. يتم reconciliation ثم إدخال كل كيان مرئي.

المهم: الإقلاع **يشغل pipeline المزامنة**، لكنه قد يتجاوز الجلب الحي ثم يتجاوز تنزيل كل المصادر. لذلك عبارة “لم يعمل SYNC” قد تعني فعليًا “عمل SYNC واعتمد cache ثم قرر عدم التنزيل”.

مخطط القرار الحالي بصورة مختصرة:

```mermaid
flowchart TD
    A["Startup"] --> B{"Online؟"}
    B -- "لا" --> Z["لا تنزيل؛ استخدام المتاح محليًا"]
    B -- "نعم" --> C["RunAsync(false, false)"]
    C --> D{"عمر metadata أقل من 24 ساعة؟"}
    D -- "نعم" --> E["تحميل Registry من SQLite"]
    D -- "لا أو cache غير صالح" --> F["جلب metadata حي"]
    E --> G{"يوجد pending معروف يتطلب URI حيًا؟"}
    G -- "نعم" --> F
    G -- "لا" --> H["تقييم كل مصدر من Registry الحالية"]
    F --> H
    H --> I{"نشط ومسموح بالرخصة والمنطقة؟"}
    I -- "لا" --> J["Blocked أو Skipped"]
    I -- "نعم" --> K{"Tier أو state أو DecisionHash تغيرت؟"}
    K -- "لا" --> L["Unchanged ثم قد تظهر No Changes"]
    K -- "نعم" --> M{"SOURCE_URI متاح؟"}
    M -- "لا" --> N["مصنف حاليًا Unchanged بصورة مضللة"]
    M -- "نعم" --> O["تنزيل وتحويل وكتابة ثم حفظ state"]
```

النقطة الحاسمة في الحادثة: إذا تغيرت النسخة البعيدة بعد آخر جلب حي بينما يحمل الكاش النسخة القديمة، فلن يظهر `pending` من مقارنة الكاش بنفسه؛ لذلك يصل المسار إلى `Unchanged` قبل أن يعرف أن نسخة بعيدة أحدث موجودة.

### 5.3 قرار metadata الحالي

`MetadataOrchestrator.SyncMetadataAsync` يعيد `Task` بلا نتيجة typed:

- إذا كان الكاش داخل TTL، يحمل SQLite ويعود نجاحًا.
- إذا جلب الخادم، يبني Registry ويعود نجاحًا.

بعد ذلك يعتبر `SyncManager.SyncMetadataAsync` أي عودة بلا exception هي `MetadataOutcome.Fresh`.

هذه مشكلة ثقة: نجاح الدالة لا يبين هل Registry جاءت من الخادم أم الكاش.

الأثر الأخطر هو أن `ReconciliationGate` قد يسمح بتنظيف orphan tables اعتمادًا على cache داخل TTL، رغم أن التعليقات والسياسة يقرران أن الحذف يحتاج metadata authoritative حية.

المراجع:

- `mbiXaddin/Infrastructure/Services/MetadataOrchestrator.cs:147-175`
- `mbiXaddin/Infrastructure/Services/MetadataOrchestrator.cs:1108-1116`
- `mbiXaddin/Infrastructure/Services/SyncManager.cs:404-421`
- `mbiXaddin/Infrastructure/Services/SyncManager.cs:308-316`
- `mbiXaddin/Infrastructure/Services/SyncManager.cs:536-548`

### 5.4 قرار تنزيل المصدر الحالي

لكل مصدر ينفذ النظام تقريبًا:

1. بوابة الجدول: النشاط والرخصة.
2. بوابة المصدر: النشاط والرخصة والمنطقة.
3. فحص تغير tier.
4. فحص `SyncFreq` عندما `isUserAction=true`؛ في المداخل الحالية ينطبق ذلك على Manual All، بينما `Update Table` يمر بالقيمة الافتراضية `false`.
5. بناء `DecisionHash`.
6. إذا تطابق الهاش: skip.
7. إذا اختلف: تنزيل وتحليل وربط وكتابة.
8. حفظ state الجديدة.

البصمة الحالية هي 32-bit polynomial للنص:

```text
VERSION_TAG | IS_ACTIVE | SOURCE_REGION | MIN_LICENSE_REQ | SCHEMA_HASH
```

المراجع:

- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:441-548`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:1309-1324`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:1331-1358`

### 5.5 متى يضيف أو يحدّث أو يحذف؟

#### محفزات التنزيل

- لا توجد state سابقة للمصدر.
- تغيرت بصمة القرار.
- تغير tier ويحتاج heal.
- تغير schema وتم مسح الحالات.

تغير محتوى ملف المصدر وحده لا يُكتشف إذا لم تتغير `VERSION_TAG` أو أي مكون آخر في البصمة.

#### استراتيجيات الكتابة

| الاستراتيجية | إضافة | تحديث PK موجود | حذف صف اختفى من upstream |
|---|---|---|---|
| `ReplaceAll` | يضاف بعد truncate | يأتي من snapshot الجديد | يختفي عند refresh ناجح |
| `MergeUpsert` | يضاف | `INSERT OR REPLACE` | يبقى محليًا |
| `Append` | يضاف إذا كان جديدًا | يُتجاهل | يبقى محليًا |

المراجع:

- `mbiXaddin/Core/Entities/TableDefinitionEntity.cs:92-104`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:735-769`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:1198-1204`
- `mbiXaddin/Infrastructure/Database/LocalDbManager.cs:578-653`

#### الحذف الحالي

- حذف/تعطيل Table Definition قد يحذف الجدول كـorphan عند metadata مصنفة Fresh.
- حذف/تعطيل Source يحذف state الخاصة به، لكنه لا يضمن حذف صفوفه.
- إذا لم يبق أي مصدر نشط، يتم truncate للجدول.
- تغير schema يعمل drop/recreate ويمسح states.
- خفض الرخصة الموثق يحذف الجداول غير المسموحة.
- تغير المنطقة الموثق يفرغ الجداول المتأثرة.

---

## 6. القضايا المعمارية والخيارات

## القضية 1: غياب provenance صريحة وسياسة trigger موحدة

### المشكلة

- `Fresh` الحالية قد تعني live أو cache داخل TTL.
- Startup وReconnect يستخدمان `forceMetaRefresh:false`.
- Manual All يستخدم live، لكن Manual Entity لا يحمّل metadata.
- `DataCommand` و`ActionRouter` يديران مسارين مختلفين بدل coordinator واحد.
- `SOURCE_URI` لا يُخزن في SQLite، لذلك cache قد يثبت عدم التغير لكنه لا يستطيع تنفيذ download يحتاج URL.

### الخيار 1A — موصى به: عقود typed وسياسات واضحة

إضافة مفهوم طلب immutable:

```csharp
SyncRequest
  Trigger: Startup | NetworkRecovery | ManualAll | ManualEntity
  Scope: All | Entity
  MetadataPolicy: CacheOnly | RefreshLive | RequireLiveForVerdict
  DataPolicy: ChangedOnly | ForceRedownload
  SchedulePolicy: RespectSchedule | IgnoreSchedule
```

لا تُنشأ combinations عشوائية؛ تستخدم factories ثابتة تحفظ invariants.

ويعيد MetadataOrchestrator نتيجة صريحة:

```csharp
MetadataSyncResult
  Origin: Live | Cache | None
  LiveAttempted
  CacheWithinRetention
  IsUsableForRead
  IsAuthoritativeForDecision
  LoadedAtUtc
  SnapshotFetchedAtUtc
  LastRemoteValidatedAtUtc
  FailureCode
```

`Fallback` ليس Origin مستقلًا؛ هو الحالة `Origin=Cache + LiveAttempted=true + FailureCode!=None`. وفي الإصدار الأول لا يكون `IsAuthoritativeForDecision=true` إلا عند `Origin=Live`. لا نستخدم اسم `ValidatedCache` إلا لاحقًا إذا أضيف `SnapshotId/GenerationId` أو ETag يثبت عن بعد أن الكاش يمثل الجيل نفسه.

كذلك لا تعني `Origin=Live` نجاح طلب واحد فقط؛ يلزم اكتمال snapshot لكل أوراق metadata الحرجة، والتحقق منها، وبناء Registry متماسكة. أي فشل جزئي يعيد Cache/None مع FailureCode ولا يكتسب authority.

الفصل الزمني المطلوب:

- `CacheRetention`، مثل 24 ساعة حاليًا، يحدد مدة السماح بالقراءة المحلية أو العمل Offline فقط.
- `RemoteValidationMaxAge` يحدد هل يجوز إعادة استخدام تحقق حي سابق داخل الجلسة لمحفز background؛ يجب أن يكون صريحًا ومقاسًا، لا مساويًا تلقائيًا لـ24 ساعة.
- Manual All وManualEntity لهما `RemoteValidationMaxAge=0`: كل طلب يحتاج verdict حيًا.
- محاولة فاشلة الآن لا تحدث `LastRemoteValidatedAtUtc` ولا تجعل snapshot قديمة “حديثة”.

السياسة المقترحة:

| الطلب | metadata | schedule | reconciliation |
|---|---|---|---|
| Startup | cache prime للقراءة، ثم live revalidation قبل أي verdict/ingestion | يطبق schedule بعد فحص التغير | حذف orphan فقط إذا live authoritative |
| Reconnect | live revalidation بعد استقرار الشبكة مع coalescing/cooldown | يطبق schedule بعد فحص التغير | حسب provenance والرخصة الموثقة |
| Manual All | `RequireLiveForVerdict` | يتجاهل schedule | full scope |
| Manual Entity | `RequireLiveForVerdict` ثم إعادة قراءة context | يتجاهل schedule | لا global orphan cleanup |
| Offline | `CacheOnly` | لا تنزيل | لا حذف destructive |

في Manual، فشل الجلب الحي يبقي الكاش صالحًا للقراءة فقط ويعيد `CouldNotVerify/Deferred`؛ لا mutation جديدة، ولا orphan cleanup، ولا `No Changes`.

الفرق بين السياستين هو الانتظار وتجربة المستخدم، لا تخفيف السلامة: `RefreshLive` يستخدمها background ويجوز أن ينتهي `Deferred` بعد محاولة حية؛ `RequireLiveForVerdict` ينتظرها الطلب اليدوي ويعيد فشل تحقق واضحًا. في الحالتين لا يصدر verdict أو mutation جديدة من fallback cache.

يجب أن تسبق live revalidation قرارات المصادر في كل جولة Online تتطلب verdict. أما live hydration لـ`SOURCE_URI` بعد القرار فهي شبكة أمان لبيانات ناقصة، وليست وسيلة لاكتشاف نسخة بعيدة جديدة. وأي قرار يحتاج download يجب أن يضمن وجود URI حية حتى لو أثبت manifest أن generation لم تتغير.

- **الجهد:** متوسط.
- **المخاطرة:** منخفضة إلى متوسطة؛ تغيير signatures ومسارات التشغيل.
- **الأثر:** Bootstrapper، DataCommand، ActionRouter، SyncManager، MetadataOrchestrator، الاختبارات، والتقارير.
- **الصيانة:** منخفضة؛ يستبدل booleans مبهمة بعقود صريحة ومركزية.

### الخيار 1B: الخيار 1A مع Manifest خفيف لتحسين الأداء لاحقًا

بعد تنفيذ عقود 1A، يمكن إضافة manifest يحوي `GENERATION_ID` وhash تلقائي لكل ورقة metadata حرجة. يطلبه كل online sync، وإذا اختلف يجلب generation كاملة. هذا مكمل لـ1A وليس بديلًا عنها؛ فهو لا يحل وحده اختلاف ManualEntity أو تصنيف النتائج أو بوابات الحذف.

شروط سلامته:

- يجب أن يكون توليده آليًا؛ bump يدوي يعيد مشكلة `VERSION_TAG` نفسها.
- يجب التحقق من coherence: قراءة M1، ثم الأوراق، ثم M2، وقبول النتيجة فقط إذا `M1 == M2` والـhashes مطابقة.
- لا يكفي وحده للتنزيل لأن cache لا يحتوي `SOURCE_URI`.

- **الجهد:** مرتفع نسبيًا؛ يحتاج تغييرًا في مصدر النشر أيضًا.
- **المخاطرة:** متوسطة؛ manifest غير ذري أو يدوي يصبح مصدر خطأ جديدًا.
- **الأثر:** أفضل أداء شبكي على المدى الطويل.
- **الصيانة:** متوسطة؛ يتطلب إدارة generation وبروتوكول نشر.

### الخيار 1C: إبقاء TTL الحالي وإجراء تشغيلي فقط

الاكتفاء بتعليم المستخدم الضغط على Manual All، والتأكد من publish واسم العمود.

- **الجهد:** شبه معدوم.
- **المخاطرة:** عالية وظيفيًا؛ تظل نافذة stale 24 ساعة و`Update Table` غير موثوق.
- **الأثر:** لا تغيير في الكود.
- **الصيانة:** عالية دعمًا وتشغيلًا.

### التوصية

اعتماد 1A الآن. يمكن تقييم 1B لاحقًا إذا أصبح عبء طلبات metadata الفعلية مشكلة مثبتة. لا أوصي ببدء التنفيذ بـmanifest قبل تصحيح العقود والنتائج، لأن ذلك يضيف تعقيدًا قبل إصلاح معنى الثقة الأساسي.

---

## القضية 2: قرار التغيير وتصنيف النتائج غير صحيحين

### المشكلة

`SkipReason.Unchanged` مستخدمة حاليًا لثلاث حالات:

1. `NotDue` بسبب `SyncFreq`.
2. تطابق `DecisionHash` فعلًا.
3. غياب `SOURCE_URI`.

ثم يحول `SyncManager` أي `Unchanged` إلى `version match`، وتعرض الواجهة `No Changes` إذا كان `SourcesUnchanged > 0` ولا يوجد تنزيل.

إضافة إلى ذلك:

- `SyncFreq` يُفحص في Manual All فقط، قبل تغير النسخة، بينما لا يعمل في startup/reconnect ولا في ManualEntity؛ لذلك يختلف معنى الزرين بلا عقد منتج واضح.
- `forceSync` الحالي لا يوفر Force Data حقيقيًا عبر pipeline.
- `VERSION_TAG=null` تتحول إلى النص `"0"` داخل البصمة، فتتطابق مع النسخة الحرفية `"0"`.
- البصمة 32-bit قابلة للتصادم.
- البصمة لا تشمل `PROFILE_KEY` أو resolved mappings/transforms أو `SkipRows` أو Hash الرابط أو `STORAGE_STRATEGY`.
- تغيير mapping قد يغير الناتج النهائي دون أن يغير البصمة الحالية.

المراجع:

- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:507-576`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:1309-1324`
- `mbiXaddin/Infrastructure/Services/SyncManager.cs:914-932`
- `mbiXaddin/Infrastructure/Services/SyncManager.cs:986-1017`
- `mbiXaddin/Core/UI/RibbonButtonView.cs:340-361`

### الخيار 2A — موصى به: سياسة قرار pure + fingerprint v2

استخراج `SourceSyncDecisionPolicy` نقية وقابلة لاختبارات table-driven.

قبل القرار الخاص بكل مصدر، ينفذ `EntitySyncPlanner` تخطيطًا على مستوى الكيان: يلتقط metadata الحية وentitlement الموثقة كـsnapshot immutable، ويحسب `SourceSetSignature`، ويقرر هل يلزم rebuild شامل. لا يجوز أن يسبق فحص `Inactive/Region/License` الفردي هذا التخطيط بطريقة تخفي تقلص مجموعة المصادر عن الكيان.

بعد ذلك يكون ترتيب قرار المصدر المقترح بلا early return مبهم:

1. بوابات الأمان: metadata حية، entitlement موثقة عند الحذف، Active / License / Region.
2. `ForceRedownload` الصريح، بعد بوابات الأمان وقبل أي عودة equality.
3. لا state سابقة → Download.
4. Schema/Tier/SourceSet change → Download أو EntityRebuild.
5. مقارنة `SourceVersion` القديمة والحالية صراحة بـ`Ordinal` بعد `Trim` الذي ينفذه parser.
6. بناء ومقارنة fingerprint canonical.
7. إذا كان المصدر unversioned، تطبق سياسة الجدولة المعتمدة.
8. إذا لم يوجد تغير مثبت → `DecisionInputsUnchanged`؛ الاسم لا يدعي التحقق من bytes المحتوى.

قواعد أساسية:

- اختلاف النسخة أو fingerprint يتغلب دائمًا على `SyncFreq`.
- manual يتجاهل الجدولة.
- لا يُفرض ضمن إصلاح الحادثة معنى جديد يقول إن حلول الموعد مع نسخة موثقة ومتطابقة يعيد تنزيل المحتوى؛ هذه مسألة منتج مستقلة في القرار D7.
- `SyncFreq` ليس scheduler؛ بل gate يُفحص فقط عندما يوجد trigger فعلي.
- `VERSION_TAG=null/whitespace` تعني مصدرًا unversioned، والنص الحرفي `"0"` نسخة صحيحة ومختلفة عنها.
- المصدر unversioned يُنزّل في كل Manual ما لم توجد ETag/hash موثوقة؛ وفي background لا ينزل إذا `SyncFreq=Manual`، وينزل عند حلول الموعد لبقية القيم، محسوبًا من آخر content commit ناجح لا من آخر metadata check.
- المصدر unversioned لا ينتج `DecisionInputsUnchanged` اعتمادًا على null وحدها.

fingerprint v2 المقترحة:

```text
v2:SHA256(canonical resolved ingestion inputs)
```

وتشمل على الأقل:

- `VERSION_TAG` بتمثيل null صريح.
- هوية المصدر والهدف والـprofile.
- Hash للـ`SOURCE_URI` المهيأة كما جاءت من metadata الحية، قبل أي cache-buster/query مؤقت، دون تخزين الرابط الخام أو تسجيله.
- resolved `CONTEXT_PROPS` المؤثرة في ingestion.
- mappings وtransforms وfilters مرتبة ترتيبًا حتميًا.
- schema والـlogic المؤثرين في الناتج.
- النشاط و`SOURCE_REGION` و`MIN_LICENSE_REQ` واستراتيجية التخزين.

يجب استخدام canonical JSON أو length-prefixed UTF-8، وليس concatenation قابلة للالتباس. وتُدرج القيم semantic المحسومة التي يقرأها ingestion فعلًا، ومنها resolved `SkipRows`، وتُستبعد صياغة JSON الخام و`SyncFreq` وحقول UI وtier/region المستخدم الحالي. ويمكن إعادة استخدام `HashUtility.Sha256Hex` الموجودة بدل إعادة اختراع hash جديد.

لا تُحسب أو تُقارن v2 في وضع cache-only لأن URI غير مخزنة. في المسارات Online تسبق metadata الحية القرار وتوفر URI؛ وغيابها حينئذ ينتج `DeferredNoUrl/ConfigurationInvalid`، لا تحويلًا إلى empty string. user tier/region يبقيان في entitlement/heal state المنفصلة ولا يدخلان content fingerprint.

النتائج المقترحة:

```text
Updated
DecisionInputsUnchanged
NotDue
DeferredMetadataUnverified
DeferredNoUrl
ConfigurationInvalid
ContentGenerationMismatch
MigrationDeferred
TargetUnavailableUsingCache
Inactive
BlockedLicense
BlockedRegion
ValidationFailed
WriteFailed
DuplicateKeyAcrossSources
Busy
Cancelled
```

قاعدة UI:

```text
No Changes
= metadata حية authoritative لهذه الجولة
+ كل المصادر المؤهلة فُحصت
+ كل النتائج DecisionInputsUnchanged
+ لا Deferred ولا NotDue ولا Failed
```

`DecisionInputsUnchanged` تعني فقط أن المدخلات المعلنة للقرار لم تتغير؛ لا تعني أن bytes المصدر فُحصت. إذا تغير المحتوى ولم يرفع الناشر `VERSION_TAG` ولم يوفر hash/ETag فلن يستطيع العميل اكتشافه من دون إعادة تنزيل.

- **الجهد:** متوسط.
- **المخاطرة:** منخفضة إلى متوسطة؛ one-time resync عند انتقال hash من v1 إلى v2.
- **الأثر:** DataIngestionService، SyncManager، SyncReport، DataCommand، RibbonButtonView، السجلات والاختبارات.
- **الصيانة:** منخفضة؛ السياسة تصبح pure ومختبرة بدل ترتيب شروط متفرق.

### الخيار 2B: إصلاح موضعي

- نقل مقارنة النسخة قبل `SyncFreq`.
- إضافة `NotDue` و`MissingUrl` فقط.
- الإبقاء على hash 32-bit الحالية.

- **الجهد:** منخفض.
- **المخاطرة:** منخفضة فورًا، لكن تبقى التصادمات والحقول الناقصة ودلالات force غير واضحة.
- **الأثر:** ملفات أقل.
- **الصيانة:** متوسطة؛ يستمر تراكم الشروط داخل الخدمة.

### الخيار 2C: عدم التغيير

- **الجهد:** معدوم.
- **المخاطرة:** استمرار false `No Changes` وصعوبة التحقيق.
- **الأثر:** لا تغيير.
- **الصيانة:** دعم مرتفع.

### التوصية

اعتماد 2A، ولكن تنفيذها تدريجيًا: فصل النتائج والمقارنة الصريحة للنسخة أولًا، ثم fingerprint v2 بعد تثبيت اختبارات characterization.

---

## القضية 3: عدم ذرية كتابة البيانات وحالة المزامنة

### المشكلة

`LocalDbManager.BulkInsert` يمسك exception، يعمل rollback، ثم يرجع عددًا جزئيًا أو صفرًا. بعد ذلك:

- `WriteToDatabase` يتجاهل القيمة المعادة.
- `FinalizeSourceWrite` يستدعي `SaveSyncState` ويعلن نجاح المصدر.
- `SetSyncState` نفسه يعمل عبر طبقة تخفي الخطأ بالتسجيل.

السيناريو الخطير:

1. تصل النسخة 11 وتختلف البصمة.
2. ينزل المحتوى الجديد.
3. يحدث SQLite lock أو constraint أو disk failure.
4. تتراجع البيانات أو تُكتب جزئيًا.
5. تُحفظ state للنسخة 11.
6. الجولة التالية ترى hash النسخة 11 وتعرض `No Changes`.

المراجع:

- `mbiXaddin/Infrastructure/Database/LocalDbManager.cs:578-653`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:735-780`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:1198-1204`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:1331-1363`

### الخيار 3A — موصى به: mutation ذرية ذات مالك واحد

إضافة API مثل:

```text
ApplySourceMutation(...)
ApplyReplaceAllEntityMutation(...)
```

يمسك `_writeLock` طوال transaction، وينفذ داخله:

```text
BEGIN
  DDL المطلوبة: create/drop/rebuild schema عند الحاجة
  truncate/delete عند الحاجة
  bulk write لكل المصادر الداخلة في الخطة
  تحقق نتيجة التنفيذ
  SetSyncState + SchemaHash
  source-set/entity marker
  حذف حالات المصادر اليتيمة الداخلة في هذه الخطة فقط
COMMIT
```

عند أي خطأ:

```text
ROLLBACK
لا state جديدة
لا نجاح في التقرير
البيانات القديمة باقية
```

لا ينبغي بناء الإصلاح كسلسلة خارجية من `BeginTransaction` ثم عدة public methods ثم `Commit`، لأن `_activeTransaction` ambient ويفلت `_writeLock` بين الاستدعاءات، وقد يدخل logger/telemetry في نفس transaction. المطلوب callback واحد أو primitive داخلي يمسك lock طوال mutation.

يجب أن تكون نتيجة الكتابة structured:

```text
Committed
AttemptedRows
AffectedRows
DuplicatePkIgnoredRows
RejectedRows
FailureCode
```

الصفر ليس فشلًا دائمًا؛ في `Append` قد تكون كل الصفوف duplicates وتم commit بنجاح. لكن `INSERT OR IGNORE` العام قد يخفي أيضًا أخطاء `NOT NULL` و`CHECK`. يجب حصر التجاهل في تعارض المفتاح الأساسي بصيغة conflict clause مخصصة، واعتبار أي رفض آخر خطأً مفسرًا يعمل rollback. الحكم يكون على commit وعلى العلاقة `Attempted = Affected + DuplicatePkIgnored`، لا على `AffectedRows > 0` فقط.

سياسة الذرية:

- `ReplaceAll`: entity-level all-or-nothing لكل المصادر المطلوبة وفق metadata حية وentitlement immutable موثقة.
- `MergeUpsert` و`Append`: source write + source state transaction واحدة؛ يسمح باستقلال المصادر لأن الاستراتيجية لا تمحو بيانات الآخرين.
- source-set marker لا تتقدم في `MergeUpsert/Append` عند نجاح جزئي؛ تتقدم فقط بعد اكتمال مصالحة المجموعة كلها، بينما تبقى source states مستقلة.
- cancellation مسموحة قبل بدء mutation؛ بعد البداية يجب commit أو rollback كاملًا.
- dataset فارغ يحتاج سياسة صريحة: لا يُسمح بمحو جدول كان غير فارغ إلا إذا كان `AllowEmptySnapshot` معتمدًا أو ثبت أن المصدر الكامل فارغ فعلًا.

- **الجهد:** متوسط إلى مرتفع.
- **المخاطرة:** متوسطة؛ يمس الطبقة الحرجة للبيانات.
- **الأثر:** LocalDbManager وDataIngestionService واختبارات SQLite.
- **الصيانة:** منخفضة بعد التنفيذ؛ invariant واحد واضح: state لا تتقدم قبل data commit.

### الخيار 3B: فحص القيم المعادة فقط

منع `SaveSyncState` إذا رجع BulkInsert بفشل أو صفر غير متوقع.

- **الجهد:** منخفض.
- **المخاطرة:** يبقى truncate منفصلًا، والكتابة الجزئية وstate failure غير ذريين.
- **الأثر:** محدود.
- **الصيانة:** متوسطة؛ شروط استثنائية موزعة.

### الخيار 3C: عدم التغيير

- **الجهد:** معدوم.
- **المخاطرة:** `Critical`؛ قد يثبت النظام نسخة غير مكتوبة.
- **الأثر:** لا تغيير.
- **الصيانة:** تحقيقات صعبة وفقد ثقة.

### التوصية

اعتماد 3A كأعلى أولوية تنفيذية، حتى لو ظهر للمستخدم عيب metadata أولًا؛ لأن هذه القضية تمس سلامة البيانات لا الرسالة فقط.

---

## القضية 4: حذف المصادر و`ReplaceAll` متعدد المصادر

### المشكلة

#### مصدر محذوف أو معطل

`TableMetadataContext` يحتفظ بالمصادر النشطة فقط. عند اختفاء مصدر:

- reconciliation قد يحذف state الخاصة بالمصدر قبل أن يثبت snapshot بديلًا.
- لا يوجد provenance على الصفوف يحدد أي صف جاء من أي `SOURCE_KEY`.
- `MergeUpsert` و`Append` لا يحذفان الصفوف الغائبة.
- حتى `ReplaceAll` لن ينظف الصفوف إذا كانت المصادر الباقية كلها `Unchanged` ولم يحدث truncate.

#### `ReplaceAll` متعدد المصادر

إذا كان للجدول مصدران A وB وتغير B فقط:

1. A يُتخطى لأنه unchanged.
2. B ينجح فيعمل أول نجاح truncate للجدول كله.
3. تُكتب صفوف B فقط.
4. تمسح state لـA لأن صفوفه اختفت.
5. في الجولة التالية ينزل A فقط، يعمل truncate ويمحو B.
6. تتكرر الدورة.

المراجع:

- `mbiXaddin/Core/Models/TableMetadataContext.cs:128-132`
- `mbiXaddin/Infrastructure/Services/SyncManager.cs:638-680`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:315-341`
- `mbiXaddin/Infrastructure/Services/DataIngestionService.cs:744-750`

### الخيار 4A — موصى به: عقد semantics صريح + entity rebuild لـReplaceAll

تعريف الاستراتيجيات كعقد منتج، لا مجرد اختيار SQL:

| الاستراتيجية | نوع المصدر المتوقع | دلالة الغياب |
|---|---|---|
| `ReplaceAll` | Full Snapshot | الصف الغائب محذوف |
| `MergeUpsert` | Snapshot/Incremental بحسب العقد | الصف الغائب يبقى ما لم توجد tombstone/provenance |
| `Append` | Incremental history | الصف الغائب لا يعني حذفًا |

إضافة fingerprint لمجموعة المصادر النشطة على مستوى entity، يشمل keys/profiles والاستراتيجية.

بالنسبة إلى `ReplaceAll`:

- إذا تغير أي مصدر أو تغيرت source-set، يتم تحضير **كل** المصادر المطلوبة وفق لقطة metadata/entitlement الموثقة للجولة.
- إذا فشل أي مصدر required، لا يحدث truncate.
- إذا نجحت كلها: transaction واحدة تعمل DDL عند الحاجة، ثم truncate وجميع الكتابات وجميع states و`SchemaHash` وsource-set marker وحذف states اليتيمة.
- إذا فشلت الخطة، تبقى الحالات اليتيمة القديمة مؤقتًا لأنها جزء من الجيل القديم؛ لا تُحذف قبل commit الجيل البديل.
- إذا تكرر PK نفسه بين مصدرين، تفشل مرحلة prepare افتراضيًا بنتيجة `DuplicateKeyAcrossSources`. لا تعتمد النتيجة على ترتيب الأوراق أو `OR IGNORE`. يمكن دعم `SOURCE_PRIORITY` لاحقًا فقط كعقد metadata صريح ومختبر.
- إذا أصبحت مجموعة المصادر أصغر بسبب Active/Region/License، لا يحدث حذف تدميري إلا إذا كانت metadata حية وكانت entitlement المستخدمة موثقة ومثبتة في snapshot الجولة.

بالنسبة إلى `MergeUpsert` و`Append`:

- لا يُدعى أن SQLite perfect mirror للحذف upstream.
- retention الحالي يوثق بوضوح.
- الحذف المستهدف يحتاج tombstone أو provenance، ولا يُفترض تلقائيًا.

- **الجهد:** متوسط إلى مرتفع.
- **المخاطرة:** متوسطة؛ يتطلب تثبيت semantics لكل جدول.
- **الأثر:** DataIngestionService، state entity-level، التوثيق والاختبارات.
- **الصيانة:** منخفضة إذا عُرّفت semantics مرة واحدة.

### الخيار 4B: إضافة provenance مخفية

إضافة عمود داخلي مثل `_MBIX_SOURCE_KEY` وحذف صفوف المصدر عند إزالته.

- **الجهد:** مرتفع؛ schema migration وbackfill.
- **المخاطرة:** مرتفعة للبيانات القديمة؛ لا يمكن معرفة مصدر الصفوف legacy بأمان.
- **الأثر:** كل الجداول وSQL والتصدير والهجرة.
- **الصيانة:** متوسطة.

هذا الخيار يصبح مناسبًا فقط إذا كان الحذف per-source مطلبًا مؤكدًا لـMergeUpsert. لا أوصي بإدخاله ضمن الإصلاح الأول.

### الخيار 4C: إبقاء السلوك الحالي

- **الجهد:** معدوم.
- **المخاطرة:** صفوف stale أو تذبذب بيانات `ReplaceAll` متعدد المصادر.
- **الأثر:** لا تغيير.
- **الصيانة:** دعم وتحقيق مرتفعان.

### التوصية

اعتماد 4A. لا يتم truncate تلقائي لهجرة `MergeUpsert/Append` legacy، لأن المصدر قد يكون incremental ولا يستطيع إعادة التاريخ. أي reset لمثل هذه الجداول يحتاج موافقة صريحة وسياسة استرجاع.

يُعامل إصلاح/حظر `ReplaceAll` متعدد المصادر كجزء من مسار السلامة العاجل، لا كتقوية لاحقة. إذا تعذر إنجاز planner الذري في الإصدار الأول، فالـguardrail المقبول مؤقتًا هو رفض مزامنة `ReplaceAll` الذي يملك أكثر من مصدر مطلوب برسالة صريحة، بدل تثبيت snapshot ناقص.

---

## 7. التصميم المستهدف المقترح

### 7.1 الحدود والمسؤوليات

```text
UI / Bootstrapper
    │  ينشئ SyncRequest فقط
    ▼
SyncManager (Coordinator واحد)
    ├── Network/License preflight
    ├── MetadataOrchestrator → MetadataSyncResult
    ├── ReconciliationGate من provenance + entitlement
    ├── SourceSyncDecisionPolicy (pure)
    └── DataIngestionService
            ├── Prepare/download/parse/map خارج transaction
            └── LocalDbManager.ApplyMutation ذريًا
```

لا حاجة إلى event bus أو framework state machine أو hierarchy handlers. أربعة أنواع trigger لا تبرر abstraction ثقيلة. المطلوب عقود typed صغيرة وcoordinator واحد.

حد الملكية المقترح صريح: `Bootstrapper` و`DataCommand` و`ActionRouter` ينشئون `SyncRequest` ويعرضون النتيجة فقط. `SyncManager` هو المالك الوحيد لـnetwork/license preflight وsingle-flight وmetadata policy؛ لا يعيد كل مدخل فحوصًا مستقلة قد تتكرر أو تختلف.

المقصود بـManualEntity هو حصر **ingestion وreconciliation** في الكيان المطلوب. metadata refresh وبناء snapshot للـRegistry يظلان عالميين لأن الأوراق مترابطة، لكن يجب فصل أي side effects مثل `EnsureOperationalTable` عن مجرد بناء Registry إذا كانت ستغير كيانات خارج النطاق.

### 7.2 invariants غير القابلة للتفاوض

1. cache صالح للقراءة لا يعني أنه authoritative لإثبات عدم التغير أو الحذف.
2. `No Changes` تعني `DecisionInputsUnchanged` فقط بعد live validation في الجولة نفسها؛ لا تعني فحص bytes المحتوى.
3. اختلاف النسخة أو fingerprint يتغلب على أي gate زمني.
4. manual لا يُمنع بجدول زمني.
5. أي download يحتاج metadata حية تحتوي URI.
6. data state لا تتقدم قبل commit البيانات.
7. فشل `ReplaceAll` لا يترك جدولًا فارغًا أو جزئيًا.
8. global destructive reconciliation لا يعمل في ManualEntity.
9. Source URI وPII لا تظهر في logs أو state الخام.
10. shutdown/cancellation لا يتركان background write أو transaction معلقة.

### 7.3 ترتيب pipeline المستهدف

1. Validate `SyncRequest`.
2. أخذ single-flight gate يغطي preflight وmetadata وingestion معًا.
3. فحص network وفق trigger.
4. فحص/التقاط entitlement immutable.
5. الحصول على `MetadataSyncResult`.
6. إذا metadata غير usable: توقف بنتيجة صريحة.
7. اشتقاق ReconciliationGate من الحقيقة الفعلية.
8. تحديد scope: كل الكيانات أو ingestion/reconciliation لكيان واحد.
9. تخطيط Entity/source-set أولًا من snapshot metadata وentitlement الموثقة.
10. تقييم SourceSyncDecision لكل مصدر، بلا equality return قبل Force.
11. live-hydrate metadata إذا كان download مطلوبًا وURI غير موجود؛ هذا لا يستبدل revalidation السابقة.
12. prepare/download/parse/map مع cancellation، وفحص duplicate PK بين المصادر.
13. تطبيق mutation ذرية تشمل DDL/data/state/markers/cleanup.
14. بناء report typed.
15. UI تحول report إلى label فقط، دون إعادة تفسير الأسباب.

سياسة التزامن الأبسط، دون queue أو preemption:

- Startup/ reconnect background المتكرران يندمجان في الطلب الجاري أو يُسقط الزائد بعد تسجيل `Coalesced`.
- reconnect لا يعيد full fetch عند كل oscillation؛ ينتظر recovery مستقرًا ويطبق cooldown، ويتجاوزه فقط إذا بدأ الانقطاع بعد آخر live validation.
- Manual All وManualEntity أثناء جولة جارية لا يُتجاهلان بصمت؛ يرجعان `Busy` مرئية مع دعوة لإعادة المحاولة.
- لا تُلغى mutation بدأت بالفعل لمصلحة طلب أحدث.

إذا طلب ManualEntity كيانًا حُذف أو عُطل بعد live refresh، فالافتراضي الآمن هو `TargetUnavailableUsingCache`: لا mutation ولا حذف مباشر، وتبقى البيانات المحلية للقراءة حتى جولة full authoritative reconciliation. هذا قرار منتج مستقل D8 أدناه.

---

## 8. اتساق نشر VERSION مع محتوى المصدر

هناك race خارج العميل يجب ألا يُغفل:

1. قد تُنشر `VERSION_TAG` الجديدة أولًا.
2. يظل endpoint الخاص بمحتوى الجدول يعيد المحتوى القديم مؤقتًا.
3. ينزل العميل المحتوى القديم ويختم النسخة الجديدة.
4. عندما يصل المحتوى الجديد لاحقًا، تقول البصمة `No Changes`.

الحل التشغيلي الأدنى:

```text
انشر محتوى البيانات أولًا
→ تحقق من raw endpoint
→ غيّر VERSION_TAG أخيرًا
```

الحل التقني الأقوى، عند توافر دعم المصدر:

- إضافة `EXPECTED_CONTENT_HASH` أو ETag موثوق إلى metadata.
- التحقق من hash المحتوى بعد التنزيل وقبل commit/state.
- عند عدم التطابق: `ContentGenerationMismatch` مع retry، دون ختم النسخة.

لا أوصي بحساب hash عبر تنزيل المحتوى كاملًا لمجرد قرار skip، لأنه يلغي فائدة النسخة. الأفضل أن يوفره مصدر النشر أو manifest.

هذا ليس تحسين أداء فقط بل شرط correctness: إذا كان فريق النشر يستطيع ضمان وتوثيق واختبار `data-first → raw verification → version-last` فيمكن إطلاق المرحلة الأولى بهذا القيد. إذا تعذر ضمان الترتيب، يصبح `EXPECTED_CONTENT_HASH` أو manifest متماسك شرط قبول قبل السماح بختم النسخة، لا تحسينًا مؤجلًا.

---

## 9. المراقبة والسجلات

كل run يحتاج `CorrelationId`، وكل قرار مصدر يجب أن يسجل حقولًا منقحة:

```text
Trigger
Scope
MetadataOrigin
MetadataLiveAttempted
MetadataLoadedAtUtc
MetadataSnapshotFetchedAtUtc
MetadataLastRemoteValidatedAtUtc
EntityKey
SourceKey
StoredVersion
ObservedVersion
StoredFingerprintPrefix
ObservedFingerprintPrefix
Decision
ReasonCode
AttemptedRows
AffectedRows
Committed
DurationMs
```

ضوابط أمنية:

- لا يسجل `SOURCE_URI` الخام.
- لا تسجل user identity أو file paths غير منقحة.
- يسجل hash الرابط فقط إذا كان مطلوبًا للتشخيص.
- رسائل المستخدم لا تحتوي exception details أو URLs؛ التفاصيل التقنية تبقى في logs المنقحة.

ترتيب نتيجة الواجهة المقترح:

```text
Failed / Partial
Updated
Deferred: could not verify
NotDue
LimitedAccess
DecisionInputsUnchanged
Synchronized
```

---

## 10. الأداء ودورة Office

### 10.1 metadata revalidation

الجلب الكامل في كل Startup أبسط وأصح، لكنه يزيد 4–6 طلبات شبكة وقد يطيل cold start. التوازن المقترح:

- تحميل cache فورًا لتمكين القراءة وRibbon readiness.
- remote revalidation عند كل Startup Online جديد، ثم وفق `RemoteValidationMaxAge` صريحة لمحفزات background داخل الجلسة.
- manual وManualEntity ينتظران remote validation لأن المستخدم طلب نتيجة حاسمة.
- reconnect يستخدم recovery stability + coalescing + cooldown ويمنع التكرار المتزامن.
- تقييم manifest لاحقًا إذا أثبتت القياسات أن full revalidation bottleneck حقيقي.

`cache-first readiness` هنا لا تعني إنهاء جولة الإقلاع أو إعلان `No Changes` من الكاش. معناها فقط إتاحة البيانات المحلية والواجهة بسرعة، بلا ingestion ولا reconciliation من الكاش. تظل حالة المزامنة `Verifying` إلى أن تنتهي remote revalidation، ثم تنفذ ingestion **مرة واحدة** من snapshot الحية، أو تعود نتيجة `Deferred` صريحة.

### 10.2 SQLite

- تحضير البيانات يتم خارج write lock.
- transaction تمسك lock فقط خلال truncate/write/state.
- WAL يسمح باستمرار القراءات snapshot أثناء الكتابة.
- لا توجد عمليات COM داخل transaction.

### 10.3 UI thread وshutdown

- تستمر network/parse/database خارج UI thread.
- تحديث Ribbon يمر عبر AddinState/آلية UI الحالية فقط.
- CancellationToken يُفحص قبل mutation.
- بعد بدء mutation يجب commit أو rollback، لا إلغاء في المنتصف.
- single-flight gate يمنع full/entity sync المتزامنين.
- shutdown ينتظر العمليات المحدودة أو يلغي قبل الكتابة، ولا يترك background task ghost.

---

## 11. خطة الاختبارات غير القابلة للتفاوض

مشروع `tests\Sync.Tests\Sync.Tests.csproj` وحده نجح `36/36` في 13 يوليو 2026؛ هذا ليس ادعاءً بأن كل مشاريع solution اختُبرت. وهذه الحزمة تغطي سياسات tier/reconciliation النقية فقط، ولا تغطي مسار النسخة أو SQLite الفعلي.

أمر التحقق المستخدم قبل كتابة هذا التقرير:

```powershell
dotnet test tests\Sync.Tests\Sync.Tests.csproj --no-restore --nologo
```

### 11.1 اختبارات وحدة لسياسة القرار

1. نسخة `10 → 11` تسبب Download حتى لو المصدر `Daily` ولم يحن الموعد.
2. نسخة متطابقة وmetadata حية تنتج `DecisionInputsUnchanged`، مع إثبات أنها لا تعني content hash.
3. `null` تختلف عن `"0"`.
4. تغير mapping يغير fingerprint.
5. تغير resolved `SkipRows` يغير fingerprint.
6. اختلاف ترتيب JSON دون اختلاف المعنى لا يغير fingerprint.
7. تغير URI hash يغير fingerprint دون كشف URI.
8. Manual يتجاهل gate الجدولة.
9. مصدر unversioned مع Background قبل الموعد ينتج `NotDue`.
10. مصدر unversioned عند الموعد ينزل وفق D7، والموعد محسوب من آخر content commit ناجح.
11. ForceRedownload يتجاوز تطابق fingerprint.
12. `null/whitespace` تختلف عن النسخة الحرفية `"0"`.
13. unversioned + Manual ينزل، وunversioned + Background + `SyncFreq=Manual` لا ينزل.
14. fingerprint لا تُحسب من URI مفقودة أو URI بعد cache-buster.
15. تغير tier المستخدم الحالي لا يغير content fingerprint؛ تغير `MIN_LICENSE_REQ` يفعل.

### 11.2 اختبارات metadata provenance

1. TTL cache يعيد `Origin=Cache` و`IsAuthoritativeForDecision=false`، ولا يعيد Live.
2. live success وحده يعيد authoritative في الإصدار الأول.
3. live failure + cache يعيد Cache usable للقراءة مع FailureCode، لكنه غير authoritative للقرار.
4. fallback لا يسمح orphan cleanup.
5. manual fallback لا ينتج `No Changes`.
6. ManualEntity يحدث metadata قبل context lookup.
7. ManualEntity لا ينفذ global orphan cleanup.
8. أي download pending مع cache URL-less يجبر live hydration.
9. كل Startup Online جديد يعمل live revalidation؛ وداخل الجلسة تحترم background triggers `RemoteValidationMaxAge` الصريحة.
10. reconnect المتكرر يحترم recovery stability/coalescing/cooldown/single-flight.
11. cache prime لا ينفذ ingestion؛ live snapshot تنفذ ingestion مرة واحدة فقط.
12. timestamps تميز Loaded/Attempted/RemoteValidated/SnapshotFetched ولا تتقدم عند الفشل.
13. ManualEntity لكيان محذوف يرجع النتيجة المعتمدة في D8 دون global cleanup.

### 11.3 اختبارات SQLite integration مع fault injection

1. نجاح write وstate في transaction واحدة.
2. failure قبل insert يبقي البيانات وstate القديمة.
3. failure بعد بعض الصفوف يعمل rollback كاملًا.
4. failure في SetSyncState يعمل rollback للبيانات.
5. truncate failure لا يتقدم state.
6. simulated lock/busy ينتج WriteFailed ولا `Unchanged` لاحقًا.
7. disk/constraint exception لا تُبتلع كنجاح.
8. Append صفر affected بسبب duplicates يمكن أن يكون commit ناجحًا.
9. cancellation قبل transaction لا يغير شيئًا.
10. logger/telemetry concurrent write لا يدخل ambient transaction.
11. WAL reader يستمر بقراءة snapshot متماسكة.
12. failure في `COMMIT` يبقي الجيل القديم ويتيح retry.
13. crash/connection close أثناء transaction يعيد الجيل القديم عند فتح القاعدة.
14. failure بعد commit وقبل تحديث memory/report يثبت الجيل الجديد ويجعل retry idempotent.
15. shutdown أثناء mutation ينتهي إلى commit أو rollback، لا حالة وسطية.
16. failure بعد DROP/CREATE أو أثناء schema write يعيد schema/data/state القديمة.
17. `NOT NULL/CHECK` failure لا يُحسب duplicate ولا يختفي خلف `OR IGNORE`.

### 11.4 اختبارات الاستراتيجيات والمصادر المتعددة

1. ReplaceAll بمصدر واحد: add/update/delete.
2. ReplaceAll بمصدرين، تغير B فقط: النتيجة النهائية تحتوي A+B.
3. فشل B أثناء prepare: لا truncate ولا state جديدة.
4. حذف/تعطيل A: rebuild كامل يزيل A وفق Full Snapshot.
5. كل المصادر inactive: سياسة empty/truncate المعتمدة.
6. MergeUpsert يحتفظ بالصف الغائب وفق العقد.
7. Append يحتفظ بالتاريخ ويتجاهل duplicate.
8. source-set fingerprint يتغير عند add/remove/profile change.
9. legacy MergeUpsert/Append لا يُعمل له truncate تلقائي.
10. duplicate PK بين مصدرين يرفض snapshot بغض النظر عن ترتيب المصدرين.
11. تقلص source-set لا يحذف شيئًا مع metadata أو entitlement غير موثقتين.
12. حذف state يتراجع مع فشل ReplaceAll ولا يسبق commit الجيل الجديد.

### 11.5 اختبارات UI والتقرير

1. `DecisionInputsUnchanged` وحدها تعرض `No Changes`، وبعد live validation في الجولة نفسها فقط.
2. `NotDue` لا تزيد `SourcesUnchanged`.
3. `DeferredNoUrl` لا تسجل `version match`.
4. Fallback يعرض `Could not verify — using cached data`.
5. updated + failed يعرض Partial لا Updated فقط.
6. stored/observed versions تظهر في التشخيص دون PII/URL.

### 11.6 مصفوفة مزوّد SQLite وبيئة VSTO

- اختبارات policy/planner النقية تعمل على `net8` في كل commit.
- اختبارات SQL السريعة يمكن تشغيلها على مزود حديث، لكنها ليست دليلًا كافيًا على الإنتاج.
- حزمة integration إلزامية تعمل على `System.Data.SQLite` مع .NET Framework المطابق للإضافة.
- تشغل الحزمة على Windows x86 وx64، لأن VSTO والـnative provider قد يختلفان في القفل والـDDL.
- اختبارات crash و`SQLITE_FULL` البطيئة يمكن جعلها nightly، مع smoke release داخل Excel x86/x64.

### 11.7 اختبار E2E للحادثة الأصلية

```text
Given: cache يحتوي VERSION_TAG=10
And: remote metadata أصبحت VERSION_TAG=11
And: local source state هي 10
When: يبدأ Startup online أو ManualEntity حسب السيناريو
Then: تتم remote revalidation
And: القرار VersionChanged
And: يتم تنزيل المصدر
And: data + state commit معًا
And: تعرض الواجهة Data Updated
```

سيناريو الفشل:

```text
Given: remote VERSION_TAG=11
When: تفشل كتابة SQLite
Then: تبقى SOURCE_VERSION=10
And: تبقى البيانات القديمة
And: النتيجة WriteFailed
And: الجولة التالية تعيد محاولة 11 ولا تعرض No Changes
```

---

## 12. خطة الهجرة والتوافق الخلفي

### 12.1 fingerprint v2

يمكن تخزين fingerprint الجديدة في `DECISION_HASH` نفسها بصيغة:

```text
v2:<64-hex-sha256>
```

أي قيمة قديمة من 8 خانات أو marker مفقودة تعتبر v1. لا تبدأ الهجرة إلا إذا كانت metadata حية authoritative، والمصدر Active، والرخصة والمنطقة موثقتين ومسموحتين، وURI حية متاحة؛ وإلا تكون النتيجة `MigrationDeferred` بلا تغيير state.

لا تتقدم marker v2 إلا داخل transaction مع البيانات.

### 12.2 تجنب DDL غير الضروري

لا يستخدم `INSERT OR REPLACE` لتحديث marker الكيان لأنه قد يمحو `SchemaHash` أو حقولًا لم تُرسل. الخيار الأدنى هو field-preserving UPSERT بأسماء أعمدة صريحة واختبارات bidirectional تثبت أن تحديث source-set لا يمحو schema والعكس. إذا ظلت دلالة السجل `SOURCE_KEY='*'` ملتبسة، فالأفضل جدول entity-state إضافي صغير بدل تحميل صف المصدر معنيين مختلفين؛ migration تكون additive ولا تعيد بناء قاعدة المستخدم كلها.

بالنسبة إلى `MergeUpsert/Append`، لا تتقدم entity/source-set marker عند نجاح بعض المصادر وفشل بعضها. تبقى source states الناجحة مستقلة، ولا تسجل المجموعة كجيل reconciled إلا بعد اكتمال كل نتائجها وفق العقد.

### 12.3 البيانات legacy

- `ReplaceAll` Full Snapshot: rebuild كامل وذري لكل المصادر المطلوبة، وهو الذي ينقل الكيان إلى v2.
- `MergeUpsert`: replay/upsert مسموح إذا كان المصدر يعيد snapshot أو events قابلة لإعادة التشغيل؛ الغياب لا يعني حذفًا.
- `Append`: replay لا يصلح الصفوف التاريخية التي تغير mapping لها لأن PK الموجودة لا تُحدث. يعتمد v2 للصفوف المستقبلية فقط مع warning `HistoricalRowsNotReprocessed`، أو ينفذ reset إداري صريح إذا كان مصدر استرجاع كامل متاحًا.
- لا يمكن backfill provenance للصفوف القديمة بثقة.
- أي reset لجدول incremental يحتاج موافقة واعتماد recovery source.

قواعد البيانات التي ربما تأثرت بالسلوك القديم تحتاج characterization خاصًا:

- `ReplaceAll` متعدد المصادر مع state لمصدر واحد فقط يعاد بناؤه كاملًا، ولا تُوثق v2 من الحالات القديمة.
- صفوف يتيمة سبق حذف state لها لا تُحذف انتقائيًا بلا provenance؛ ينظفها full rebuild لـReplaceAll فقط.
- إذا فشل rebuild تبقى schema/data/state القديمة كما هي وتُعاد المحاولة.

لا يجوز الادعاء أن قارئ v1 متوافق تلقائيًا مع `v2:<sha256>`؛ قد يعتبرها اختلافًا دائمًا ويعيد الكتابة بصيغة v1، كما أن محركه القديم لا يحمي ReplaceAll متعدد المصادر. إذا كان rollback الثنائي إلى إصدار قديم مطلبًا، يلزم dual-state additive أو أداة downgrade واختبارات صريحة. وإلا يكون rollback تشغيليًا إلى forward hotfix/feature disable قبل أول v2 commit، مع نسخة احتياطية من DB.

### 12.4 وضع Offline

إذا كانت metadata أو الرخصة غير موثقتين:

- تبقى v1 والبيانات القديمة.
- النتيجة `MigrationDeferred`.
- لا حذف ولا rebuild.
- تعاد المحاولة في أول run موثوق.

---

## 13. خطة التنفيذ المرحلية المقترحة

### المرحلة 0 — Characterization قبل تعديل الإنتاج

- تثبيت اختبارات تعيد السلوك الحالي للحادثة.
- إضافة fakes للشبكة وmetadata وSQLite failure.
- توثيق semantics المطلوبة لـSyncFreq والاستراتيجيات.
- إضافة guardrail يرفض مؤقتًا `ReplaceAll` متعدد المصادر إذا لم يدخل planner الذري في الإصدار نفسه.

### المرحلة 1 — عقود النتائج وmetadata provenance

- إضافة `SyncRequest` factories.
- جعل MetadataOrchestrator يعيد `MetadataSyncResult`.
- جعل `Origin/LiveAttempted/IsAuthoritativeForDecision/timestamps` محاور مستقلة، وعدم منح cache authority بلا generation protocol.
- تحديث `Update Table` ليطلب metadata حية قبل context lookup.
- منع global orphan cleanup في ManualEntity.
- توحيد ملكية network/license/single-flight داخل SyncManager.

### المرحلة 2 — تصحيح التصنيف والواجهة

- فصل `DecisionInputsUnchanged/NotDue/DeferredNoUrl/...`.
- منع `version match` العام.
- تصحيح counters وRibbon mapping.
- إضافة stored/observed version في logs.

### المرحلة 3 — سلامة entity وذرية schema/data/state

- إضافة mutation API تمسك lock وtransaction كاملين.
- تغيير BulkInsert إلى نتيجة صريحة أو exception propagated.
- إدخال DDL و`SchemaHash` والبيانات وحالات المصادر وsource-set marker وcleanup في commit الصحيح.
- entity-level prepare/commit لـ`ReplaceAll` متعدد المصادر، مع رفض duplicate PK بين المصادر.
- عدم حذف stale state قبل commit الجيل البديل.
- اختبارات failure/rollback/concurrency على مزود الإنتاج x86/x64.

### المرحلة 4 — سياسة القرار وfingerprint v2

- استخراج pure policy.
- مقارنة النسخة مباشرة.
- canonical SHA-256.
- تعريف معنى null وForceRedownload وSyncFreq.
- one-time safe resync.

### المرحلة 5 — استكمال source-set والهجرة حسب الاستراتيجية

- source-set fingerprint.
- تثبيت retention semantics لـMergeUpsert/Append.
- تنفيذ عقد migration المنفصل لـReplaceAll/MergeUpsert/Append.
- حسم D7 وD8 وتغطية قواعد البيانات المتأثرة بالسلوك القديم.

### المرحلة 6 — E2E والتوثيق والإطلاق

- تشغيل matrix كاملة.
- تجربة upgrade على نسخة من قاعدة فعلية.
- مراقبة logs دون PII.
- rollout تدريجي وخطة rollback مختبرة؛ لا يفترض توافق v1 reader مع state v2 دون dual-state أو أداة downgrade.

---

## 14. سيناريوهات Before vs. After

### السيناريو 1: تعديل النسخة بعد آخر جلب حي

**قبل:**

```text
08:49 remote metadata fetch
08:55 VERSION_TAG تتغير إلى 11
09:03 Startup يرى cache أقل من 24 ساعة
Registry تحمل 10
DecisionHash تتطابق
No Changes
```

**بعد:**

```text
Startup يحمل cache للقراءة فورًا
ثم remote revalidation مرة للجلسة
يرى VERSION_TAG=11
VersionChanged يتغلب على gate الجدولة
ينزل المصدر ويعمل atomic commit
Data Updated
```

### السيناريو 2: Update Table

**قبل:**

```text
المستخدم يغير 10→11
يضغط Update Table
SyncEntityAsync يأخذ Registry القديمة 10
No Changes
```

**بعد:**

```text
ManualEntity يطلب RequireLiveForVerdict
يعيد قراءة context بعد metadata refresh
يرى 11
ينزل entity المطلوبة فقط
لا يعمل global cleanup
```

### السيناريو 3: SQLite lock

**قبل:**

```text
تنزيل النسخة 11
BulkInsert يفشل/يتراجع
النتيجة المعادة تُهمل
state تحفظ 11
الجولة التالية No Changes
```

**بعد:**

```text
تنزيل النسخة 11
ApplyMutation تبدأ transaction
الكتابة تفشل
rollback للبيانات وstate
تظل النسخة 10
الجولة التالية تعيد المحاولة
```

### السيناريو 4: ReplaceAll بمصدرين

**قبل:**

```text
A unchanged، B changed
B يعمل truncate ويكتب B فقط
الجولة التالية A يعمل truncate ويكتب A فقط
تذبذب مستمر
```

**بعد:**

```text
B changed → قرار EntityRefresh
تحضير A+B
إذا نجحا: truncate + A + B + states في transaction واحدة
إذا فشل أحدهما: لا تغيير محلي
```

---

## 15. معايير القبول النهائية

لا يُعد الإصلاح مكتملًا إلا إذا تحققت كل النقاط التالية:

- [ ] تغيير `VERSION_TAG` المنشورة يؤدي إلى تنزيل في أول run ذي metadata حية.
- [ ] Startup online لا يستخدم عمر cache وحده كدليل `No Changes`.
- [ ] `Update Table` يحدث metadata قبل قرار entity.
- [ ] تغير النسخة يتغلب على `SyncFreq`.
- [ ] Manual لا يُمنع بجدولة الخلفية.
- [ ] null/whitespace تعامل كمصدر unversioned، ولا تتساوى مع النسخة الحرفية `"0"`.
- [ ] سلوك المصدر unversioned والـperiodic refresh يطابق القرار D7.
- [ ] `No Changes` لا تظهر مع `Origin=Cache` أو live failure أو missing URL أو NotDue.
- [ ] metadata cache لا يسمح orphan cleanup؛ الحذف يحتاج live metadata وentitlement موثقة.
- [ ] فشل أي write لا يتقدم `SOURCE_VERSION` أو fingerprint.
- [ ] schema و`SchemaHash` والبيانات وstate والـmarkers والـcleanup المرتبطة تثبت أو تتراجع وفق transaction الصحيحة.
- [ ] ReplaceAll متعدد المصادر لا يفقد أي مصدر.
- [ ] duplicate PK بين مصادر ReplaceAll يفشل قبل mutation ولا يعتمد على ترتيب المصدر.
- [ ] حذف stale source state لا يسبق commit snapshot البديل.
- [ ] حذف المصدر يتبع semantics موثقة لكل strategy.
- [ ] لا truncate تلقائي لlegacy incremental tables.
- [ ] ManualEntity لكيان مختفٍ يطبق D8 ولا ينفذ global cleanup.
- [ ] بروتوكول النشر يحقق D6-A، أو يوجد content hash/manifest وفق D6-B.
- [ ] cancellation/shutdown لا يتركان transaction أو background writer.
- [ ] logs تكفي لتحديد السبب ولا تسرب URL أو PII.
- [ ] اختبارات `System.Data.SQLite` على .NET Framework x86/x64 ناجحة.
- [ ] اختبارات الوحدة والتكامل وE2E الجديدة ناجحة.
- [ ] كل الاختبارات الحالية تظل ناجحة.

---

## 16. القرارات المطلوبة من قسم التعديل قبل التنفيذ

يرجى الرد بصيغة رقم القرار والحرف، مثل: `D1-A, D2-A`.

### D1 — سياسة metadata في Startup

- **D1-A — موصى به:** cache-first للقراءة فقط، ثم live revalidation عند كل Startup Online؛ وداخل الجلسة تطبق `RemoteValidationMaxAge` صريحة وreconnect policy، دون verdict من TTL.
- **D1-B:** full remote fetch blocking قبل جاهزية data lane.
- **D1-C:** الإبقاء على TTL 24 ساعة.

### D2 — معنى زر SYNC اليدوي

- **D2-A — موصى به:** remote metadata + ChangedOnly، مع أمر منفصل `Force Data Refresh` عند الحاجة.
- **D2-B:** كل ضغطة تعيد تنزيل كل البيانات حتى لو لم تتغير.
- **D2-C:** احترام SyncFreq حتى في manual.

### D3 — `Update Table`

- **D3-A — موصى به:** remote metadata refresh عالمي لبناء snapshot متماسكة، ثم ingestion/reconciliation للـentity المطلوبة فقط، دون global cleanup أو side effects على كيانات أخرى.
- **D3-B:** استخدام Registry الحالية مع تحذير أنها قديمة.
- **D3-C:** إزالة الأمر والاكتفاء بالمزامنة الكاملة.

### D4 — البيانات الفارغة

- **D4-A — موصى به:** fail closed إذا انتقل Full Snapshot من صفوف إلى صفر، إلا مع `AllowEmptySnapshot` صريح.
- **D4-B:** السماح دائمًا بصفر صفوف.
- **D4-C:** منع الصفر دائمًا.

### D5 — حذف الصفوف الغائبة

- **D5-A — موصى به:** الحذف التلقائي لـReplaceAll فقط؛ MergeUpsert/Append retention موثق.
- **D5-B:** إضافة provenance/tombstones لكل الاستراتيجيات ضمن مشروع مستقل.
- **D5-C:** إبقاء السلوك الحالي دون ضمانات.

### D6 — تحسين التحقق من النشر

- **D6-A — مقبول فقط إذا أمكن ضمانه:** إجراء نشر enforceable: data أولًا، تحقق raw، ثم bump `VERSION_TAG` نصيًا أخيرًا.
- **D6-B — إلزامي إذا تعذر D6-A:** إضافة `EXPECTED_CONTENT_HASH` أو manifest متماسك والتحقق قبل commit.
- **D6-C:** الاعتماد على `VERSION_TAG` اليدوية وحدها بلا ترتيب أو تحقق — غير موصى به.

### D7 — معنى `SyncFreq` مع نسخة متطابقة

- **D7-A:** يجبر periodic full content refresh لكل المصادر، حتى versioned ذات النسخة المتطابقة؛ أدق ضد نسيان bump لكنه أعلى نقلًا.
- **D7-B — موصى به:** يستخدم لجدولة المصادر unversioned فقط؛ versioned تتحرك بالنسخة/fingerprint، وأي safety refresh دوري يصبح سياسة مستقلة `PeriodicForceRefresh`.
- **D7-C:** لا مزامنة background للمحتوى؛ التحديث بالنسخة أو Manual فقط.

### D8 — اختفاء هدف `Update Table` بعد الجلب الحي

- **D8-A — موصى به:** إبقاء الجدول المحلي cache للقراءة، وإرجاع `TargetUnavailableUsingCache`، وتأجيل الحذف إلى full authoritative reconciliation.
- **D8-B:** حذف الهدف وحالته فورًا إذا كانت metadata والرخصة authoritative، رغم أن الطلب scoped.
- **D8-C:** استخدام Registry القديمة ومتابعة القرار — غير موصى به.

---

## 17. التوصية المعمارية النهائية

التوصية هي اعتماد:

```text
D1-A + D2-A + D3-A + D4-A + D5-A + D7-B + D8-A
D6-A إذا كان بروتوكول النشر enforceable، وإلا D6-B
```

يبدأ مسار السلامة العاجل قبل أي manifest اختياري أو source-row provenance متقدم:

1. ذرية schema/data/state/markers والـcleanup.
2. metadata provenance الصريحة.
3. تحديث metadata في ManualEntity.
4. تصنيف النتائج الصادق.
5. Entity planner ذري لـReplaceAll متعدد المصادر، أو guardrail يمنعه مؤقتًا.
6. اختبارات failure paths على `System.Data.SQLite` x86/x64.

ثم يبدأ مسار التقوية:

1. policy pure وfingerprint v2.
2. source-set semantics والهجرة حسب الاستراتيجية.
3. content hash/manifest: إلزامي للسلامة إذا لم يمكن ضمان version-last، وإلا يقيم لاحقًا كتحسين أداء.

هذا الاتجاه “مهندَس بالقدر الكافي”: صريح وقابل للاختبار ويحمي البيانات، دون إدخال framework معقد أو طبقات لا يحتاجها النظام الآن.

---

## 18. بيانات مطلوبة لإغلاق التحقيق في الواقعة الأصلية

قبل ربط الحادثة بمسار واحد نهائيًا، يرجى تزويد فريق التعديل بـ:

1. `SOURCE_KEY` المتأثرة.
2. `TARGET_ENTITY_KEY`.
3. النسخة القديمة والجديدة كنص ظاهر.
4. وقت التعديل التقريبي.
5. نوع التشغيل: Startup / Reconnect / Manual All / Update Table.
6. هل تم تعديل الـWorkbook والـTab المنشورين ذوي `gid=434807667`؟
7. لقطة أو نص صف TSV الخام بعد التعديل، مع إزالة `SOURCE_URI` قبل المشاركة.

هذه المعلومات لا تغير صحة العيوب المعمارية المثبتة، لكنها تحدد أي فرع منها تسبب في الواقعة المحددة.

---

# ملحق أ: حالة التنفيذ (14 يوليو 2026)

> هذا الملحق هو **مصدر الحقيقة** لما نُفِّذ فعلًا. المتن أعلاه هو التحليل-قبل-التنفيذ؛ حين يتعارض معه هذا الملحق، **الملحق هو الصحيح**. تمّ التنفيذ بمراجعة رباعية-الأقسام (معماري → جودة → اختبارات → أداء) لكل عيب مع اعتماد المالك، وكل إيداع = بناء + اختبار + دفع. المجموعة الكاملة **774 اختبارًا أخضر**.

## أ.1 — ملخّص ما نُفِّذ

كل العيوب العشرة في التقرير — إضافة إلى **#9-full** و**#13** وبنود إغلاق إضافية — **مطبَّقة ومُختبَرة**.

| العيب | ما نُفِّذ | الإيداع | تباعُد عن الاقتراح |
|-------|----------|---------|---------------------|
| #6/#7 كتابة ذرّية | `LocalDbManager.ApplySourceWrite` (معاملة واحدة: truncate+write+state) + `WriteOutcome` | (سابق) | مطابق |
| #2 Update Table | يجلب metadata حيًّا قبل بحث الكيان | (سابق) | مطابق |
| #3/#4 أسباب/ترتيب | `SkipReason` NotDue/Unchanged/DeferredNoUrl؛ البصمة قبل بوابة SyncFreq | (سابق) | مطابق |
| **#1** الكاش-كحيّ | `enum MetadataOrigin{Live,Cache}` عبر `MetadataFreshnessPolicy` النقيّة؛ `MetadataOutcome.Cached` يُغلق بوابة الحذف | `cabfd50` | **اخترنا enum بسيطًا** بدل `MetadataSyncResult` الغنيّ المقترح (حقول بلا مستهلك = إفراط) |
| **#5** بصمة ضعيفة | `DecisionFingerprint` v2: SHA-256 قانوني length-prefixed على الجداول الأربعة المؤثّرة في الداتا + هجرة كسولة (`FingerprintMigrationPolicy` restamp) + **فرض جلب حيّ عند الإقلاق** | `53df008` | النطاق = 4 جداول داتا (Views/Ribbon تُطبَّق بالتحميل الحيّ لا بإعادة التنزيل) |
| **#10** لا منسّق | `SyncRequest` مطبوع + `SyncManager.ExecuteAsync` منسّق وحيد (single-flight + probe + فحص رخصة) | `9546b0a` | **حارس سباق النشر (version-echo) أُلغي نهائيًّا** بقرار المالك |
| **#8** حذف مصدر لا يحذف صفوفه | عمود `_SRC` مخفي (ALTER إضافي) + حذف مستهدَف محروس ببوابة #1؛ الصفوف NULL لا تُلمس؛ `_SRC` مُجرَّد من التصدير | `8049196` | مطابق (+ تنبيه تكرار `SOURCE_KEY` `e6ca188`) |
| **#13** OOM/streaming | جلسة كتابة متدفّقة (Begin→WriteBatch×N→Commit) + تعيين/كتابة على دفعات (`BatchAccumulator`) + رفع الحدّ 40M→100M على 32-bit | `638e59e`+`f2da89d` | تدفيق **map→write** (الجزء end-to-end أُكمل لاحقًا في #7) |
| **#9-full** ReplaceAll ذرّي | جلسة متعدّدة-الحالات + `RebuildEntityReplaceAll`: truncate مرة + كتابة كل المصادر + كل الحالات + commit واحد (all-or-nothing)؛ استبدل الحاجز المؤقت | `132e9fe`+`fc221f1` | اخترنا **entity-level truncate-all** لا provenance-scoped (تجنّب هشاشة انتقال legacy) |
| **#7 (+#6)** تدفيق end-to-end | staging لملف مؤقّت: Phase 1 يُنزّل عبر `DownloadToFileAsync` (ذروة ~مخزن HTTP) ويقرأ الترويسة فقط (`StreamingTsvReader`)؛ Phase 2 يقرأ الملف سطرًا-سطرًا ويُعيّن/يكتب على دفعات في نفس المعاملة الذرّية. `MaxSourceChars`→`MaxSourceBytes` (سقف قرص 1GiB). `#6` يُحلّ تبعًا (لا N×parsed — بل N ملفات على القرص). القفل لا يُمسَك أثناء الشبكة | `cfe752a`+`5d7e835`+`5ecf1b6` | **اخترنا staging لملف** (لا جدول SQLite مؤقّت): يعيد استخدام `DownloadToFileAsync` القائمة، بلا تغيير API؛ إصلاح BOM كامن في العمود الأول |

## أ.2 — أنواع/سياسات نقيّة جديدة (dependency-free، مختبَرة استنفاديًا)

`MetadataFreshnessPolicy` · `DecisionFingerprint` + `FingerprintMigrationPolicy` · `SyncRequest` · `BatchAccumulator<T>` · `StreamingTsvReader` (قارئ TSV كسول، defect #7) · `StagedSourceFile` (IDisposable يحذف الملف المؤقّت) · `Paths.SweepStagingDir` (كنس اليتامى، مختبَر) · `DataSourceEntity.ResolveProfileKey/ResolveProfileLabel` (توحيد DRY لـ5 مواضع) — كلها على منوال `ReconciliationGate`/`IngestionSkipPolicy`/`OfflineEntitlementPolicy` القائمة.

## أ.3 — أُلغي نهائيًّا

- **حارس سباق النشر (version-echo)**: عمود `VERSION_ECHO` بدور دلالي يتحقّق العميل من مطابقته لـ`VERSION_TAG` قبل ختم النسخة. قرّر المالك إلغاءه من الخطة كليًّا (يحتاج تأليف بيانات، والانضباط في النشر يغني عنه). ⚠️ ملاحظة: فرض الجلب الحيّ في #5 **وسّع نافذة هذا السباق** — يبقى خطرًا متبقّيًا مقبولًا.

## أ.4 — مؤجَّل (بموافقة المالك، التصاميم جاهزة)

- **تدقيق رصد ETL لايف** (ضمان وصول أحداث البصمة/الحذف/التكرار حيًّا)، **إعادة تشغيل NDepend**، **تفكيك god-class** (`DataIngestionService` ~2065 سطرًا وأخواته — استخراج تدريجي لوحدات نقيّة).

> ✅ أُنجزا: **تدفيق end-to-end (#7)** و**تقييد تزامن Phase 1 (#6)** — نُقِلا إلى «ما نُفِّذ» أعلاه (staging لملف مؤقّت، `cfe752a`+`5d7e835`+`5ecf1b6`).

## أ.5 — تحقّق نهائي على المالك (Excel حقيقي — VSTO لا يُشغَّل آليًّا)

زمن الإقلاق بعد فرض الميتاداتا الحيّة · التصدير **بلا** عمود `_SRC` · تعديل mapping/transform **دون** رفع `VERSION_TAG` يُطلق إعادة مزامنة · إزالة مصدر تحذف **صفوفه فقط** · ReplaceAll متعدّد المصادر بتغيير جزئي يُعيد البناء **ذرّيًّا** · **(#7)** مصدر كبير يُزامَن دون OOM/رفض على 32-bit، ومصدر بـBOM يُظهر العمود الأول صحيحًا، ولا ملفّات مؤقّتة متبقّية في مجلّد staging بعد المزامنة.
