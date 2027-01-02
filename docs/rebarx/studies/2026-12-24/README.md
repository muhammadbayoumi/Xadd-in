# دراسة RebarX حتى 24 ديسمبر 2026

ابدأ من [ترتيب الأولويات](priorities.md) أو نزّل [ملف Excel الأصلي](RebarX-Priorities.xlsx). الملف سجلّ وقت بدء الدراسة، ويشمل 403 بلاغات، و21 حالة اختبار، وطلبات الدمج والمراجع. تتوزع البلاغات على 11 في P0 و42 في P1 و131 في P2 و173 في P3 و46 للمتابعة. راجع أيضًا [دراسة الواجهة](ui.md) و[نتائج الحالات قبل الإصلاح](baseline/checks.json).

## أين وصل العمل

| الترتيب الأصلي | الموضوع | ما تم والتحقق التالي |
|---|---|---|
| 1 | [#1900](https://github.com/muhammadbayoumi/Xadd-in/issues/1900) | دُمج [#1938](https://github.com/muhammadbayoumi/Xadd-in/pull/1938) لاختيار d أو mm مع تحذير عند كتابة الوحدة داخل القيمة. يبدأ البروز فوق منسوب القطع، ويظل تداخل خرسانة الخازوق منفصلًا. راجع بقية خانات الوصلات على حدة. ملاحظة SHOULD-1 الخاصة بنموذج mm مذكورة في المراجعة، ويدعم النموذج الحالي الوحدة الصريحة. |
| 2 | [#1839](https://github.com/muhammadbayoumi/Xadd-in/issues/1839) | دُمج [#1940](https://github.com/muhammadbayoumi/Xadd-in/pull/1940). احتفظ بأطوال المناطق المدخلة وراجع تحذير تغيّر التجميع في [#1579](https://github.com/muhammadbayoumi/Xadd-in/issues/1579). قارن الحالات 19 و20 و21. |
| 3 | [#1618](https://github.com/muhammadbayoumi/Xadd-in/issues/1618) | دُمج [#1944](https://github.com/muhammadbayoumi/Xadd-in/pull/1944) بعد إغلاق #1941. راعى #1511 و#1716. تستمر الأسياخ العائدة من نفس القطر عبر المنطقة القصيرة. البروز الفارغ يستخدم Ld وبيانات المواد، والصفر الصريح يظل صفرًا. في [مثال H25](1618/) يبلغ البروز 1,128 مم فوق القطع والتداخل 75 مم. |
| 4 | [#1692](https://github.com/muhammadbayoumi/Xadd-in/issues/1692) | التعديلات على فرع [codex/rebarx-added-spacing-1692](https://github.com/muhammadbayoumi/Xadd-in/pulls?q=is%3Apr+head%3Acodex%2Frebarx-added-spacing-1692). راجع حالة الطلب وآخر تقرير للمراجعة قبل الدمج. تشمل [توزيع الأسياخ](../../pages/2026-12-23-added-bars-spacing-1692/README.md) و[قطاعات الوصلات](../../pages/2026-12-23-lap-section-1524/README.md). |
| 5 | [#1937](https://github.com/muhammadbayoumi/Xadd-in/issues/1937) | أُغلق بعد دمج [#1943](https://github.com/muhammadbayoumi/Xadd-in/pull/1943) لمنع تغيير القيمة عند التمرير فوق قائمة مغلقة. |
| 6 | [#1855](https://github.com/muhammadbayoumi/Xadd-in/issues/1855) | التالي المرشح وقت إعداد هذا الدليل. تحقق من حالة البلاغ وتعليقاته، ثم اكتب اختبارًا يعيد فقدان الملاحظة تحت جدول الحصر عند إعادة الحساب قبل الإصلاح. |

قد يظل البلاغ مفتوحًا بعد دمج جزء منه. راجع التغييرات الفعلية وأحدث التعليقات أولًا. من تغييرات الواجهة المدمجة أيضًا [#1942](https://github.com/muhammadbayoumi/Xadd-in/pull/1942) و[#1945](https://github.com/muhammadbayoumi/Xadd-in/pull/1945).

## مثال #1692

تابع [طلب الدمج #1946](https://github.com/muhammadbayoumi/Xadd-in/pull/1946) و[نتائج المراجعة الأولى](https://github.com/muhammadbayoumi/Xadd-in/pull/1946#issuecomment-8037241239). عند تغيّر عدد الأسياخ أكثر من مرة، افحص العدد الموجود فعليًا عند كل عمق. قد تبدأ الأسياخ الإضافية قبل المنطقة التي طُلبت فيها فيظهر تحذير مستقل لهذا الجزء. يظل قطاع الوصلة الإضافي مطلوبًا إذا كان القطاع العادي داخل الوصلة لكنه لا يمر بأضيق جزء منها.

الخازوق قطره 1,000 مم، وقطر الحلزون الداخلي 768 مم، والتسليح 10H32 ثم 14H32 من عمق 10 م. البروز هنا 40d والوصلة من 8.80 إلى 10.72 م. تبقى أماكن الأسياخ العشرة، وتتوزع الأربعة الجديدة في الفراغات. أصغر خلوص خارج الوصلة 83.1 مم مقابل 131.8 مم في الحساب القديم. تحذير S-01 باقٍ لأن الحد في المثال 100 مم.

| إعداد المشروع Added bars start | قطاعات الوصلات | طول كل خط مضاف في الحصر | قطاع الوصلة | اللوحة |
|---|---|---|---|---|
| At zone top، الافتراضي | مفعّلة | 8,000 مم | 10.36 م، 10 أزواج و4 مفردة، 67.3 مم صافي | [PDF](1692/zone-top/1692%20-%20RebarX%20-%20S-01%20reads%20a%20rising%20count%20of%20single%20bars%20as%20spread%20evenly%2C%20but%20the%20bars%20from%20above%20keep%20their%20places.pdf) |
| At lower cage start | مفعّلة | 9,200 مم مثل 02 | 9.76 م، 10 أزواج و4 مفردة، 67.3 مم صافي | [PDF](1692/matched/1692%20-%20RebarX%20-%20S-01%20reads%20a%20rising%20count%20of%20single%20bars%20as%20spread%20evenly%2C%20but%20the%20bars%20from%20above%20keep%20their%20places.pdf) |
| One lap above | مفعّلة | 2,650 و9,200 مم | 9.76 م، 14 زوجًا، 51.4 مم صافي | [PDF](1692/one-lap-above/1692%20-%20RebarX%20-%20S-01%20reads%20a%20rising%20count%20of%20single%20bars%20as%20spread%20evenly%2C%20but%20the%20bars%20from%20above%20keep%20their%20places.pdf) |
| At zone top | معطّلة | 8,000 مم | قطاعان عاديان فقط | [PDF](1692/disabled/1692%20-%20RebarX%20-%20S-01%20reads%20a%20rising%20count%20of%20single%20bars%20as%20spread%20evenly%2C%20but%20the%20bars%20from%20above%20keep%20their%20places.pdf) |

- يطبّق اختيار بداية القفص السفلي من Settings على المشروع كله. في المثال زاد الطول الكلي 4.80 م من H32 لكل خازوق، أي نحو 30.3 كجم. عند تعذّر المطابقة يبقى البدء عند أول المنطقة.
- يحافظ القطاع العادي على مسافة من الوصلة حيث أمكن. خيار Show lap sections مغلق افتراضيًا. عند تفعيله يضيف قطاعًا عند أضيق خلوص إذا أخفق فحص الوصلة أو تغيّر عدد مواضع الأسياخ داخلها. إذا استغرقت الوصلة المنطقة كلها يظل قطاعها العادي ظاهرًا بعلامة AT LAP.
- عند الحد الافتراضي 100 مم، يؤدي إدخال أكبر مقاس ركام موجب حتى 20 مم إلى استخدام 80 مم داخل الوصلات فقط وفق [قرار المشروع](https://github.com/muhammadbayoumi/Xadd-in/issues/1222#issuecomment-7992574843). اترك الخانة فارغة للاحتفاظ بالحد المعتاد.

## استكمال العمل من جهاز آخر

افتح طلب الدمج من رابط الفرع أعلاه واقرأ أحدث تقرير للمراجعة. من نسخة المستودع على الجهاز الآخر، إذا كان الفرع ما زال مفتوحًا، استخدم الأوامر التالية في PowerShell من جذر المشروع.

```powershell
git fetch origin
git switch codex/rebarx-added-spacing-1692
git status --short --branch
dotnet test tests/RebarX.Core.Tests -f net8.0
```

بعد الدمج استخدم أحدث main. توجد [حالات Excel المرجعية](../../cases/) و[برنامج تشغيل الأمثلة](../../cases/harness/) في المستودع. على Windows مع أدوات بناء .NET Framework 4.8، شغّل المثال المطابق للأسياخ كما يلي.

```powershell
$example = 'docs/rebarx/studies/2026-12-24/1692/matched/data.json'
$out = Join-Path $env:TEMP 'RebarX-1692'
New-Item -ItemType Directory -Force -Path $out
dotnet build docs/rebarx/cases/harness/Cases.csproj "-p:REPO=$PWD" --artifacts-path "$out/build"
& "$out/build/bin/Cases/debug/Cases.exe" run $example $out
```

بدّل ملف الإدخال لتجربة أي مجلد مجاور أو [مدخلات الدراسة الأصلية](baseline/). راجع facts.json واللوحة معًا. استخدمت الدراسة بيانات أمثلة المشروع وبرنامج التصدير المحلي. اختبارات التفاعل مع مصنف مفتوح في Excel تحتاج تحققًا منفصلًا. في مقارنة الحالات الـ21 بقيت فروق سابقة عن ملفات التوقعات في 09 و16 و21.

ابدأ كل إصلاح باختبار يكشف العيب ثم أصلحه وأعد الاختبار. احفظ أمثلة PDF باسم البلاغ. بعد نجاح CI على آخر تعديل، راجع المسارات المتأثرة بالـagents، وسجّل النتائج على الطلب. يظل قرار الدمج والإصدار منفصلًا.
