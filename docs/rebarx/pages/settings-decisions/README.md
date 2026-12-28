# RebarX Settings · الدراسة وسجل القرارات

**آخر اعتماد هو D3.6.3.** أُغلق D1 وD2. يظل D3 مفتوحًا بعد اعتماد مواضع أول وآخر حلقة. المراجعة التالية المقترحة هي D3.7 لموضع الحلقة وقطر محورها. ما زالت D4 إلى D7 بانتظار النقاش.

[سجل القرارات](RebarX-decisions.md) · [تسليم الواجهة](RebarX-UI-handoff.md) · [حالة الاعتمادات JSON](status.json)

[تنزيل الدراسة والرسومات للعمل دون اتصال](https://github.com/muhammadbayoumi/Xadd-in/raw/refs/heads/docs/rebarx-settings-decisions/docs/rebarx/pages/settings-decisions/RebarX-Settings.zip) · [تنزيل الـConcept منفردًا](https://github.com/muhammadbayoumi/Xadd-in/raw/refs/heads/docs/rebarx-settings-decisions/docs/rebarx/pages/settings-decisions/rebarx-settings.html)

فك ضغط الحزمة وافتح `index.html` في المتصفح. يعرض الفهرس التصور الحالي والرسومات التفاعلية الثلاثة عشر والدراسة الأصلية. داخل الـConcept افتح **Ring distribution** لمراجعة النهايات والحدود المشتركة وطرق التوزيع.

![RebarX Settings · D3.6.3 · First and last rings](preview.png)

## متابعة جلسة الواجهة

- الفرع الثابت هو `docs/rebarx-settings-decisions`. تُقرأ الملفات من رأس الفرع في المجلد `docs/rebarx/pages/settings-decisions`.
- افحص `latestApproval` في [status.json](status.json) عند بدء المراجعة. استخدم ملفات نفس الـCommit عند مقارنة القرارات بالـConcept. يُبيّن سجل Git ما تغيّر بين اعتمادين.
- سجل القرارات هو مرجع ما اعتمد صراحة. يُبيّن ملف التسليم أثره على العرض. تظل المقترحات وأمثلة الحصر والحالات التحذيرية منفصلة عن الاعتماد. رسوم المناقشات الأقدم قد تعرض بدائل مستبعدة أو وحدات للمقارنة. وحدات الأداة Metric.
- [مصدر الـConcept](source/rebarx-settings.html) و[مصادر الرسومات](source/drawings/) متاحة للمقارنة والمراجعة. النسخ الجاهزة للفتح في المتصفح موجودة في الحزمة. يشمل الـConcept رسومات إضافية داخل الصفحات نفسها.
- عند كل اعتماد صريح، يُحدّث السجل وملف التسليم والحالة والمواد المتأثرة والحزمة على هذا الفرع. تُسجّل الفروق مع التطبيق بصورة مستقلة. لا تُغيّر هذه الوثائق `Approved.xml` أو التطبيق، ولا تمنح إذنًا بالدمج في `main`.

## الدراسة الأصلية

حُفظت ملفات [الدراسة الأصلية](../2026-12-24-settings-standards/) كما كانت في [5faff527](https://github.com/muhammadbayoumi/Xadd-in/commit/5faff527d97848156bfee5b10c23e261cd9c3c00). تخص مراجعة البنود الـ44 وقت إعدادها. ترجع صيغ الاختيارات والتوصيات فيها إلى تلك المرحلة.

[مراجعة البنود](../2026-12-24-settings-standards/review.md) · [المصنف](../2026-12-24-settings-standards/RebarX-Settings-ACI-318-25.xlsx) · [المعاينة الأولى](../2026-12-24-settings-standards/preview.png)

## فهرس مصادر الرسومات

1. [الملفوف حول القفص وتصنيفه](source/drawings/pile-helix.html)
2. [الفرق بين لفة ولفة ونصف](source/drawings/end-turns.html)
3. [اللفات المتلاصقة واللفات بالخطوة العادية](source/drawings/end-pitch.html)
4. [الحيز الذي تشغله لفات الأطراف](source/drawings/turn-deduction.html)
5. [مقارنة الوصلات في التسليح الملفوف](source/drawings/lap-comparison.html)
6. [تغيّر الخطوة عند حدود المناطق](source/drawings/pitch-change.html)
7. [تمثيل الخطوة المتغيرة في BBS](source/drawings/bbs-variable-pitch.html)
8. [تمثيل لفات الأطراف في BBS](source/drawings/bbs-end-turn.html)
9. [تفاصيل الاتصال بين الأقفاص](source/drawings/cage-joints.html)
10. [حلقة التثبيت والكانة الدائرية](source/drawings/ring-roles.html)
11. [اختيار Role وترقيم المناطق](source/drawings/ring-input.html)
12. [طرق إغلاق حلقة التثبيت](source/drawings/ring-closures.html)
13. [تثبيت الكانة الدائرية واشتباك الخطافات](source/drawings/circular-tie-anchorage.html)
