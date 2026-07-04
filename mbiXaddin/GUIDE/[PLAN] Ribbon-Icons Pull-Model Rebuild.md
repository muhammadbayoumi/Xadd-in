# [PLAN] إعادة بناء نظام الأيقونات — الانتقال إلى نموذج السحب (Pull Model)

> وثيقة حيّة. الحالة: **مؤجَّلة (2026-07-04) بقرار المالك** — لم يبدأ أي طور. تُستأنف عند الطلب.
> قرارات مُثبتة وقت التأجيل: D2=ابدأ بـR1 · D3=حذف BindButton في R3 · D1/D4=توصية (ملف إعدادات محلي + GitHub Action) لم تُعتمد نهائيًا.
> كُتبت: 2026-07-04 · الفرع المرجعي: `v1.0.0.45-30JUNE2026` (بعد `e962633`).
> المرجع التقييمي: مراجعة نظام الأيقونات الشاملة (القرارات 1-A → 20 + 3-A v2) — انظر `GUIDE/` والذاكرة.

---

## 0. الملخّص التنفيذي

النظام الحالي **يدفع** الأيقونات إلى عناصر Ribbon مبنية بمصمّم VSTO: يُنزّل، يُحضّر، ثم *يُطبّق* عبر انعكاس + آلة حالات (`IconApplicationPolicy`) + حُرّاس تكرار. هذا يعمل — بعد تصليد طويل — لكنه **عكس اتجاه أوفيس الطبيعي**.

النموذج المثالي هو **السحب**: نُعرّف الـRibbon بـXML، وأوفيس **يسألنا** عن كل شيء عند الحاجة عبر callbacks (`getImage`, `getLabel`, `getEnabled`, `getContent`…)، و`Invalidate()` يعيد السؤال. النتائج:

| البُعد | اليوم (دفع) | بعد الهجرة (سحب) |
|---|---|---|
| تطبيق الأيقونات | `ApplyAndAuditIcons` بالانعكاس + سياسة تطبيق + حُرّاس | **يُحذف كليًّا** — أوفيس يستدعي `getImage` |
| توقيت/تزامن التطبيق | آلة حالات بثلاث hotfixes + بوابة `AreIconsReady` | `Invalidate()` فقط — الـcallbacks دائمًا على خيط الـUI |
| أيقونات الحالة | مفاتيح بنص الـLabel (هشّة) | مفاتيح بأسماء حالات صريحة (enum) |
| اكتشاف التغيير | نسخة واحدة للمجموعة + دفتر نواقص (3-A v2) | **بصمة SHA-256 لكل ملف** — الفشل الجزئي يزول كمفهوم |
| مسارات إطلاق المزامنة | 3 مسارات بحُرّاس منفصلة (إقلاع/إعادة اتصال/يدوي) | مُنسّق واحد بطابور واحد |

**تقدير الحذف الصافي:** ~40% من كود الأيقونات/الـRibbon الحالي يُحذف (سياسة التطبيق، التدقيق الدفعي، سجل الـaccessors للدفع، دفتر النواقص، حدث الـforce-refresh).

---

## 1. جرد الواقع (مقاس لا مُخمَّن)

- **مصمّم الـRibbon:** 52 عنصرًا — 2 tab، 11 group، 20 button، 11 menu، 2 splitButton، 1 toggleButton، 1 dropDown، 4 label — و24 حدثًا موصولًا (`mbiXRibbon.Designer.cs`، 579 سطرًا).
- **ما يبقى حيًّا كما هو (استثمار محفوظ):**
  - محرّك التنزيل في `IconService`: semaphore(4)، `IconPathGuard`، كتابة ذرّية عبر `StorageService`، فلاتر Excel-busy (`InteropConstants`).
  - خط الرسم: SVG + DPI-aware + `ApplyHighQualityRendering` + كاش الـmasters المُعارة (لا تُتلف أثناء الجلسة) + الـprewarm — **حاسم للسحب أيضًا**: `getImage` يجب أن يكون إصابة كاش خالصة.
  - `AddinState` (اللقطات غير القابلة للتعديل + التهجير لخيط الـUI) و`IActionRouter` وبُناة تلميحات `IconCommand`.
  - طبقة بيانات `RibbonControlService` (قراءة `_SYS_RIBBON_CONTROLS`، `ResolveDisplay` بوراثته الثلاثية، فلترة الـregion).
- **ما يموت:** `IconApplicationPolicy` (+hotfix 2/3)، `ApplyAndAuditIcons`، `RefreshIconForControl`، بوابة `AreIconsReady`، `RibbonControlAccessor`+`IconRef` (لا كائنات تُدفَع إليها)، `PendingRetryFiles` (تبتلعه بصمات الملفات)، `RefreshRequested`، `_isApplyingIcons`، اقتران Label↔StateIcons.

---

## 2. المبادئ الحاكمة

1. **جسر تراجع دائم:** المصمّم القديم والـXML الجديد يتعايشان خلف مفتاح تكوين — العودة للخلف بلا rebuild.
2. **commit صغير أخضر لكل قطعة** — MSBuild أخضر + كل الاختبارات (457+) خضراء على كل خطوة.
3. **قيمة مستقلة لكل طور:** R1 (بصمات الملفات) يفيد حتى لو لم تكتمل هجرة الـRibbon أبدًا.
4. **إعادة الاستخدام قبل الإضافة** — لا نعيد كتابة ما يصلح (محرّك التنزيل/الرسم/الحالة).
5. **ملفات موحّدة** — لا شظايا؛ كل منطق نقي جديد يذهب إلى `IconDomain.cs`.
6. الردود بالعربية، تعليقات الكود بالإنجليزية، الحوارات عبر `DialogHelper`، اختبارات net8 بالربط الملفّي.

---

## 3. البنية المستهدفة النهائية

| الملف | المحتوى | الحالة |
|---|---|---|
| `mbiXRibbon.xml` (مورد مضمّن) | تعريف الـRibbon كاملًا (52 عنصرًا) بمعرّفات ثابتة | جديد |
| `RibbonX.cs` | `IRibbonExtensibility` + كل الـcallbacks (getImage/getLabel/getEnabled/getScreentip/getSupertip/onAction/getContent) + احتفاظ بـ`IRibbonUI` + منطق الـInvalidate | جديد (يرث مسؤوليات mbiXRibbon.cs) |
| `Infrastructure/Icon/IconDomain.cs` | يبقى + يُضاف: نماذج manifest v2 (بصمات)، مخطّط مقارنة البصمات، محلّل حالة الزر (state→icon) | تعديل |
| `Infrastructure/Icon/IconService.cs` | محرّك تنزيل/كاش/رسم فقط (يفقد التطبيق/التدقيق) | تقليص |
| `Infrastructure/Icon/SyncOrchestrator` (داخل IconService.cs) | طابور مزامنة واحد لكل المسارات | جديد (مدموج) |
| `UI/Commands/RibbonContentBuilder.cs` | يتحول لمُولّد XML للقوائم الديناميكية (طبقة البيانات تبقى) | تعديل جوهري |
| **يُحذف نهائيًا** | `RibbonControlAccessor.cs`، قسم السياسة من `IconDomain`، `mbiXRibbon.Designer.cs` + `mbiXRibbon.cs` (بعد فترة التعايش) | حذف |

---

## 4. الأطوار — خطوة بخطوة

### R0 — الأساس والقرارات *(صغير)*
1. إصلاح الـmanifest الحالي على GitHub (الملفان 404 + مفتاح `"Icons map"` اليتيم) — **شرط مسبق، بيد المالك**.
2. مفتاح التكوين `RibbonModel = Designer | Xml` يُقرأ عند الإقلاع (ملف إعدادات محلي؛ الافتراضي `Designer`). يُضاف في `ThisAddIn.CreateRibbonExtensibilityObject` — **هذه رافعة التراجع للخطة كلها**.
3. سكربت توليد manifest v2 (PowerShell في مستودع الأيقونات أو GitHub Action): يمسح `Icons/**`، يحسب SHA-256 لكل ملف، يُخرج `icons_map.json` v2.
4. لقطة أساس ذهبية: توثيق سلوك اليوم (لقطة شاشة للـRibbon + عدّادات التدقيق) للمقارنة بعد كل طور.

**معيار الخروج:** المفتاح يعمل (القيمتان تعطيان الـribbon الحالي — الـXML لم يُبنَ بعد)، والسكربت يولّد v2 صالحًا.

### R1 — مزامنة v2: بصمة لكل ملف *(متوسط — قيمة فورية مستقلة)*
1. `IconDomain.cs`: نموذج `IconAsset { Path, Sha256 }` ضمن `IconConfig` (v2 يحمل `Files[]`؛ الحقول القديمة تبقى للعرض والتوافق) + دالة نقية `PlanByHash(manifest, diskHashes) → to-download` (تُختبر net8).
2. `IconService`: منطق `shouldDownload` يصبح: بصمة مفقودة/مختلفة → نزّل؛ وإلا تخطَّ. **يُحذف:** `PendingRetryFiles` كاملًا، ختم/عدم ختم النسخة، حالات "partial/retry" الخاصة — الملف الفاشل يفشل وحده ويُعاد تلقائيًا في كل مزامنة لأن بصمته ما زالت مفقودة. تنبيه `ICON MANIFEST DEFECT` يبقى (يُبنى من فرق الخطة/النتيجة).
3. توافق خلفي: manifest بلا `Files[]` → السلوك الحالي (نسخة المجموعة) كمسار fallback مؤقت.
4. `StateIcons` v2: مفاتيح **enum صريحة** (`Idle/Checking/Syncing/Succeeded/Error/UpToDate/Offline`) تُضاف **بجانب** مفاتيح الـLabel القديمة (إضافي غير كاسر — الدفع الحالي يستمر على القديمة حتى R4).

**معيار الخروج:** مزامنة كاملة ثم حذف ملف واحد من القرص → المزامنة التالية تجلب ذلك الملف وحده؛ ملف 404 في الـmanifest → يفشل وحده كل مرة مع التنبيه، بلا أي حالة خاصة. اختبارات `PlanByHash` + التوافق الخلفي خضراء.

### R2 — الـRibbon الساكن بـXML + السحب للأزرار الثابتة *(كبير — قلب الهجرة)*
1. تصدير المصمّم إلى XML (ميزة VSTO الرسمية: Export Ribbon to XML) كنقطة بداية للعناصر الـ52؛ تثبيت `id` لكل عنصر = اسم الحقل الحالي (يحفظ توافق `ControlName` في manifest الأيقونات و`_SYS_RIBBON_CONTROLS`).
2. `RibbonX.cs` يبني الـcallbacks الساكنة:
   - `getImage` → `IconService.GetIcon(file, size, cacheOnly:true)` (إرجاع `Bitmap` — عدّة VSTO تتكفل بالتحويل). **إصابة كاش خالصة دائمًا** — الـprewarm الحالي يبقى هو الضمانة.
   - `getLabel/getScreentip/getSupertip` لزر المزامنة → **نفس بُناة `IconCommand` الحالية** (تُستدعى بدل أن تُدفع).
   - `getEnabled` → `IconButtonPolicy.ComputeEnabled` + منطق `ApplyStateToControls` الحالي (يتحول من كتابة خصائص إلى إجابة أسئلة).
   - `onAction` → نفس الـcommands عبر `SafeExecuteAsync`.
   - `AddinState.Changed` → `_ribbonUi.Invalidate()` (مع خانق بسيط ضد عواصف الأحداث).
3. أيقونة حالة زر المزامنة: `getImage(btnSyncIcons)` يقرأ `snap.IconState` → مفتاح enum → ملف (يستهلك StateIcons v2 من R1 — **يموت اقتران الـLabel هنا**).
4. القوائم الديناميكية في هذا الطور: placeholder ثابت ("جارٍ التحميل…") — تكتمل في R3. لذلك المفتاح يبقى `Designer` افتراضيًا.

**معيار الخروج:** بالمفتاح على `Xml`: كل الأزرار الثابتة تظهر بأيقوناتها وتلميحاتها وتفعيلها الصحيح، والمزامنة اليدوية تعمل، وتبديل أيقونة الحالة يحدث بمجرد `Invalidate`. بالمفتاح على `Designer`: لا أي تغيير سلوكي.

### R3 — المحتوى الديناميكي: `getContent` *(كبير)*
1. `<dynamicMenu getContent="GetDynamicMenuContent">` لكل القوائم الـ11؛ المعرّف يحدد `controlKey` (نفس أسماء اليوم).
2. `RibbonContentBuilder` يتحول: طبقة البيانات (rows/ResolveDisplay/regions/emoji) **تبقى حرفيًا**؛ طبقة الإخراج تتحول من بناء كائنات `RibbonButton` إلى **بثّ XML** (`<menu><button id=... tag=... onAction="OnDynamicAction" getImage="GetDynamicImage"/></menu>`) — الجزء النقي (توليد الـXML من descriptors) يُستخرج لدالة قابلة للاختبار net8.
3. `OnDynamicAction` يوجّه عبر `Tag` إلى `IActionRouter` (موجود). `GetDynamicImage` يقرأ من كاش IconService — **يوحّد أخيرًا عقد `dot=file / Mso:` في نقطة واحدة حقيقية** (خليفة `IconRef` في عالم السحب).
4. `RebindAllButtons/_boundButtons` (ميتة اليوم — لا مستدعين): **تُحذف ولا تُهاجَر**؛ الأزرار المفردة المربوطة بالجدول تنضم لنمط الـcallbacks نفسه عند الحاجة.

**معيار الخروج:** بالمفتاح `Xml`: كل القوائم (Export/GARB/الثمانية الديناميكية/SheetLibrary) تملأ بمحتوى مطابق للحالي (مقارنة يدوية بالعناصر والترتيب والأيقونات)، وتغيير الـregion يعكس فورًا، وإعادة بناء الـregistry تستدعي `InvalidateControl` للقوائم فقط.

### R4 — التبديل والغروب *(متوسط)*
1. المفتاح الافتراضي → `Xml`. فترة تعايش (أسبوعا استخدام فعلي مثلًا — قرارك) والمصمّم باقٍ كخطة طوارئ.
2. بعد الاطمئنان: حذف مسار الدفع كاملًا — `IconApplicationPolicy` (+اختباراتها تتحول لاختبارات محلّل الحالة الجديد)، `ApplyAndAuditIcons`، `RefreshIconForControl`، `AreIconsReady`، `RibbonControlAccessor.cs`، `RefreshRequested`، حُرّاس mbiXRibbon — ثم حذف `mbiXRibbon.cs/.Designer.cs` نفسيهما.
3. "التدقيق" يعود بثوب أنظف: فحص تشخيصي نقي يقارن `ControlName`s في الـmanifest بمعرّفات الـXML (سلسلة نصية → قابل للاختبار بالكامل، ويمكن جعله اختبار CI يمنع الشحن بربط orphan).

**معيار الخروج:** لا مراجع متبقية للدفع (grep نظيف)، البناء أخضر، الاختبارات أعيد توجيهها لا حذفها.

### R5 — مُنسّق مزامنة واحد *(صغير-متوسط)*
1. `SyncOrchestrator` (داخل `IconService.cs` التزامًا بالدمج): طابور طلبات `Request(reason)` — الإقلاع وإعادة الاتصال والزر اليدوي يستدعونه فقط؛ التسلسل والحُرّاس (debounce، busy، cancellation المرتبط بالإغلاق) في مكان واحد بدل ثلاثة.
2. `IconCommand` يتقلص إلى: UI الزر (callbacks) + `orchestrator.Request(Manual)`.

**معيار الخروج:** مساران متزامنان (يدوي أثناء إقلاع) لا يتصادمان؛ اختبارات وحدة لقرارات الطابور النقية.

### R6 — التوحيد والتوثيق *(صغير)*
- ضم أي ملف جديد صغير لملفه المستهلك (المبدأ 5)، تحديث `GUIDE/Conventions`، تحديث هذه الوثيقة إلى "مكتمل"، وتحديث ذاكرة المشروع.

---

## 5. المخاطر والتخفيفات

| # | الخطر | التخفيف |
|---|---|---|
| K1 | فروق سلوك خفية بين المصمّم والـXML (أحجام العناصر، keytips، QAT) | التصدير الرسمي كنقطة بداية + فترة التعايش بالمفتاح + لقطة الأساس الذهبية من R0 |
| K2 | `getContent` يُستدعى عند كل فتح قائمة (أداء) | هذا سلوك اليوم أصلًا (`Dynamic=true` → ItemsLoading في كل فتح)؛ طبقة كاش الصفوف الحالية تبقى |
| K3 | عاصفة `Invalidate` من أحداث الحالة المتلاحقة | خانق (coalesce ≤ مرة كل X مللي ثانية) + `InvalidateControl` المستهدف حيث يكفي |
| K4 | `getImage` يرمي/يبطئ على خيط الـUI | العقد الحالي نفسه: `cacheOnly` + prewarm — miss يُرجع null (أيقونة افتراضية) ولا يرسم أبدًا |
| K5 | فشل توليد manifest v2 (نسيان تشغيل السكربت) | GitHub Action تلقائي عند أي push لمجلد Icons + fallback التوافق الخلفي من R1 |
| K6 | كسر `ControlName` بين manifest القديم والمعرّفات الجديدة | تثبيت `id` = أسماء الحقول الحالية حرفيًا (قرار صريح في R2-1) |
| K7 | فقدان راحة المصمّم (سحب-إفلات) مستقبلًا | مقبول ومُعلَن: التحرير يصبح في XML — يقابله حذف طبقة كاملة من التعقيد |

---

## 6. ما الذي يُختبر أين (الاختبارات غير قابلة للتفاوض)

- **net8 (ربط ملفّي عبر `IconDomain.cs` وأجزاء نقية):** `PlanByHash`، نماذج v2، محلّل حالة→أيقونة، مولّد XML للقوائم، مقارن manifest↔ids (تدقيق CI)، قرارات طابور المُنسّق.
- **يدوي موجّه لكل طور:** قائمة فحص قصيرة مرفقة بمعيار خروج كل طور (أعلاه).
- **الحارس الدائم:** كل اختبارات اليوم (457) تبقى خضراء حتى R4، ثم تُعاد تسمية/توجيه اختبارات السياسة بدل حذفها.

---

## 7. نقاط قرار مفتوحة (تُعتمد قبل البدء)

| # | القرار | التوصية |
|---|---|---|
| D1 | آلية مفتاح `RibbonModel` | ملف إعدادات محلي يُقرأ عند الإقلاع (تراجع ميداني بلا rebuild) — لا رمز ترجمة |
| D2 | ترتيب التنفيذ | R1 أولًا ومنفصلًا (قيمة فورية، صفر مخاطرة UI)، ثم R2→R6 |
| D3 | مصير `BindButton/_boundButtons` الميت | حذف في R3 بلا هجرة |
| D4 | مولّد manifest v2 | GitHub Action (أوتوماتيكي) بدل سكربت يدوي |
| D5 | مدة فترة التعايش قبل حذف المصمّم | قرارك — لا افتراض |

---

## 8. مرجع سريع

- تصدير المصمّم: VSTO "How to: Export a ribbon from the Ribbon Designer to Ribbon XML".
- `getImage` في VSTO يقبل إرجاع `System.Drawing.Bitmap` (التحويل لـ`IPictureDisp` على عاتق العدّة).
- الكود الحالي المعنيّ: `mbiXRibbon.cs` / `mbiXRibbon.Designer.cs` / `Infrastructure/Icon/*` / `UI/Commands/{IconCommand,RibbonContentBuilder,RibbonControlService}.cs` / `Core/Bootstrap/Bootstrapper.cs`.
