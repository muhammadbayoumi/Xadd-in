# مراجعة بنود RebarX Settings

[العودة إلى دليل الدراسة](README.md) · [ملف القرارات](RebarX-Settings-ACI-318-25.xlsx)

هذه نسخة للقراءة من سجل المراجعة. توثّق أعمدة البداية والفراغ السلوك القائم في [النسخة 4022f9a8](https://github.com/muhammadbayoumi/Xadd-in/tree/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx). يصف عمود المرجع المقترح ما ينبغي مراجعته عند اختيار ACI 318-25 (SI). تحتاج الحدود النهائية إلى مراجعة النص المعتمد والتصويبات وظروف المشروع.

## القرارات السبعة

كل الاختيارات مفتوحة. سجّل «أ» أو «ب» أو «مؤجل» في ورقة «قراراتك». يظل فصل المراجع مطلوبًا في جميع الحالات.

| الرمز | الموضوع | ما الذي يحتاج اختيارك؟ | أ. التوصية | ب. البديل |
|---|---|---|---|---|
| D1 | نطاق تشغيل الخوازيق | هل نبدأ بالكانة الملفوفة المستمرة وحدها أم ندعم الحلزون الإنشائي أيضًا؟ | نبدأ بالكانة الملفوفة حسب قرار المشروع السابق. نطلب تصنيف الخازوق والحالة الزلزالية ونوقف التحقق خارج النطاق المدعوم. | ندعم النوعين باختيار صريح لكل نوع خازوق بعد بناء تحقق مستقل للوصل واللف والطرفين. |
| D2 | مواصفة صلب التسليح | كيف نتعامل مع B500B عند اختيار ACI؟ | تظل مواصفة الحديد مستقلة عن BS 8666. نقبل الدرجات التي لها أساس معتمد للمشروع ونوقف التحقق التلقائي للدرجات غير المعرّفة. | نقتصر في أول إصدار على قائمة مواد موثقة مع كود التصميم ونؤجل دعم المواصفات الأخرى. |
| D3 | وظيفة الحلقات | كيف نحدد وظيفة Ring قبل اختيار طول وصلتها؟ | نطلب تحديد وظيفتها لكل نوع. للحلقة المساعدة تفصيل تصنيع معتمد، وللحلقة الإنشائية تحقق مستقل. | نحصر الإصدار الأول في حلقات تثبيت القفص المساعدة، ونرفض اعتبارها تسليحًا عرضيًا إنشائيًا. |
| D4 | سعة الحزمة | هل نوسّع دعم البرنامج إلى حزمة من أربعة أسياخ؟ | ندعم حتى ثلاثة حاليًا كحد للبرنامج ونظهر «غير مدعوم» للأربعة بلا تحويل إلى أسياخ مفردة. | نضيف الأربعة بعد استكمال توزيع الأسياخ والتحقق من الوصلات والمسافات واختبارات الرسم والحصر. |
| D5 | قيم المشروع الجديد | هل تظل قيم البداية الحالية ظاهرة عند إنشاء مشروع؟ | نُبقي الغطاء والمسافة والبروز ودخول الرأس كمقترحات تحتاج تأكيدًا. لا يكتسب الرقم صفة الحد الكودي لأنه ظهر تلقائيًا. | نبدأ بخانات فارغة ونطلب بيانات المصمم. نعرض الحد المحسوب بعد توافر شروطه في خانة مستقلة. |
| D6 | الملفات السابقة | ماذا نفعل بقيمة مخزنة لا نعرف هل كتبها المستخدم أم جاءت تلقائيًا؟ | نحتفظ بها في الملف ونطلب تصنيفها عند أول ترحيل. نعرض فرق النتائج قبل اعتماد أي تغيير. | ننشئ نسخة مراجعة جديدة ونترك الأصل كما هو. تُراجع القيم مجهولة المصدر قبل نقلها. |
| D7 | نقص البيانات والتعارض | هل يُسمح بالحصر المبدئي إذا تعذر التحقق؟ | نسمح بمعاينة مميزة بوضوح ونمنع إخراج نتيجة توحي بالمطابقة. تظهر القيم المفترضة وسبب التعذر مع كل بند. | نوقف إنتاج الحصر والرسم المتأثرين حتى تكتمل البيانات. تظل الأجزاء المستقلة متاحة. |

## سجل الإعدادات

يظهر اختيار وحدة البروز ضمن بند البروز. كود التصميم ومواصفة الصلب حقلان مقترحان خارج عدد البنود الحالية. اضغط على اسم بند لعرض التفاصيل والدليل من الشفرة.

### Release · 31 بندًا

<details>
<summary><b>01. Steel density, ρ</b> · خاصية المادة </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | خاصية مادية ثابتة |
| مشروع جديد | 7850 kg/m³ |
| عند تركه فارغًا | للقراءة فقط |
| المرجع المقترح مع ACI 318-25 | خاصية المادة |
| المطلوب لمنع التداخل | تبقى قيمة حصر معلنة. لا يستبدلها اختيار كود التصميم أو إصدار جداول الثني. |
| القرار | — |
| دليل المشروع والسطر | [Results.cs 183](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Results.cs#L183) |

</details>

<details>
<summary><b>02. Bar mass, μ</b> · حساب الحصر </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | معادلة هندسية |
| مشروع جديد | ρ × π × (d/1000)² / 4 |
| عند تركه فارغًا | للقراءة فقط |
| المرجع المقترح مع ACI 318-25 | حساب الحصر |
| المطلوب لمنع التداخل | القطر بالملليمتر والنتيجة كجم/م. تتبع الكتلة الكثافة والقطر المحددين. |
| القرار | — |
| دليل المشروع والسطر | [RebarXSettings.cs 107–115](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs#L107-L115) |

</details>

<details>
<summary><b>03. Minimum lap</b> · ACI 318-25 §§25.5، 25.7، 13.4 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | ACI 318-19 في الواجهة |
| مشروع جديد | 300 mm |
| عند تركه فارغًا | ثابت حاليًا |
| المرجع المقترح مع ACI 318-25 | ACI 318-25<br>§§25.5، 25.7، 13.4 |
| المطلوب لمنع التداخل | استبدال الحد العام بحد حسب وظيفة السيخ ونوع الوصلة ونطاق التطبيق. يُرفع التلقائي حاليًا للطولي والملفوف، ويصدر تحذير لليدوي القصير. لا يشمل الحلقة. |
| القرار | D1، D7 |
| دليل المشروع والسطر | [Inputs.cs 940–950](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L940-L950)<br>[PileScheduleBuilder.cs 819–822](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L819-L822)، [PileScheduleBuilder.cs 1372–1381](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1372-L1381) |

</details>

<details>
<summary><b>04. Bar shape reference</b> · BS 8666، الإصدار المختار </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | BS 8666 |
| مشروع جديد | BS 8666:2020 |
| عند تركه فارغًا | BS 8666:2020 |
| المرجع المقترح مع ACI 318-25 | BS 8666، الإصدار المختار |
| المطلوب لمنع التداخل | مرجع الأشكال والقص فقط. يغيّر إصدار 2020 طول الشكل 75 قبل التقريب بمقدار 25 مم وملاحظة H بالمقارنة مع 2005. لا يحكم وصلة الشد. |
| القرار | — |
| دليل المشروع والسطر | [Results.cs 45–122](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Results.cs#L45-L122)<br>[SheetNotes.cs 167–174](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SheetNotes.cs#L167-L174) |

</details>

<details>
<summary><b>05. Round as the code says</b> · BS 8666 أو قرار تصنيع </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | يتبع مرجع الأشكال |
| مشروع جديد | مفعّل |
| عند تركه فارغًا | مفعّل |
| المرجع المقترح مع ACI 318-25 | BS 8666 أو قرار تصنيع |
| المطلوب لمنع التداخل | عند التفعيل يقرب البرنامج طول القطع لأعلى بخطوة 25 مم والأبعاد بخطوة 5 مم في الإصدارين. عند الإلغاء 1 مم للقطع والأبعاد كما حُسبت. لا تدّعِ مطابقة الجدول عند التجاوز. |
| القرار | — |
| دليل المشروع والسطر | [Results.cs 145–169](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Results.cs#L145-L169)<br>[Inputs.cs 892–916](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L892-L916) |

</details>

<details>
<summary><b>06. Bar sizes</b> · مواصفة المنتج المعتمدة ACI §20.2 للتحقق </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | قائمة مشروع مبنية على BS 4449 |
| مشروع جديد | 8، 10، 12، 16، 20، 25، 32، 40 مم |
| عند تركه فارغًا | قائمة البداية نفسها |
| المرجع المقترح مع ACI 318-25 | مواصفة المنتج المعتمدة<br>ACI §20.2 للتحقق |
| المطلوب لمنع التداخل | افصل الأقطار المتاحة عن إصدار الثني. لا يمنح وجود القطر في القائمة قبولًا إنشائيًا. راجع توافق المقاسات مع الدرجة والتسمية في اللوحة. |
| القرار | D2 |
| دليل المشروع والسطر | [RebarXTables.cs 92–98](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L92-L98)<br>[PileInput.cs 125–130](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/PileInput.cs#L125-L130) |

</details>

<details>
<summary><b>07. Longitudinal lap</b> · ACI 318-25 §§25.4، 25.5، 25.6 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | حساب مبرمج على ACI 318-25 |
| مشروع جديد | فارغ |
| عند تركه فارغًا | حسب القطر ودرجات المواد |
| المرجع المقترح مع ACI 318-25 | ACI 318-25<br>§§25.4، 25.5، 25.6 |
| المطلوب لمنع التداخل | يعتمد البرنامج شد فئة B لظروف محددة. وثّق حالة الإجهاد وعوامل التماسك والحزم. تحقّق من اليدوي أيضًا وافصل تقريب 60d الخاص بالمشروع عن قاعدة الكود. |
| القرار | D2، D7 |
| دليل المشروع والسطر | [LapGrades.cs 24–29](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L24-L29)، [LapGrades.cs 121–146](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L121-L146)<br>[Inputs.cs 655–660](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L655-L660)، [Inputs.cs 929–958](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L929-L958) |

</details>

<details>
<summary><b>08. Spiral lap</b> · ACI 318-25 §§13.4، 25.5، 25.7 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | خلط مسار الكانة مع حد الحلزون |
| مشروع جديد | فارغ |
| عند تركه فارغًا | الأكبر من الحساب الطولي و48d قبل الحد الأدنى |
| المرجع المقترح مع ACI 318-25 | ACI 318-25<br>§§13.4، 25.5، 25.7 |
| المطلوب لمنع التداخل | صنّف التسليح أولًا. لا تفرض 48d على كل كانة. للحلزون تحقّق من جواز التراكب مع درجة الصلب وشروط الأطراف والطلاء قبل حساب الطول. |
| القرار | D1، D2 |
| دليل المشروع والسطر | [LapGrades.cs 120–134](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L120-L134)<br>[RebarXSettings.cs 57–69](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs#L57-L69) |

</details>

<details>
<summary><b>09. Ring lap</b> · تفصيل تثبيت أو تسليح عرضي حسب الوظيفة </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | اتفاق مشروع مرتبط بوصلة السيخ الملفوف الصغير |
| مشروع جديد | فارغ |
| عند تركه فارغًا | معامل الملفوف تحت 20 مم لكل الأقطار، دون حد 300 مم |
| المرجع المقترح مع ACI 318-25 | تفصيل تثبيت أو تسليح عرضي حسب الوظيفة |
| المطلوب لمنع التداخل | ألغِ الوراثة غير المبررة من الملفوف. حدّد وظيفة الحلقة وطريقة إغلاقها. يؤثر BS 8666 في طول القص بعد تحديد الوصلة. لا تستنتج اللحام من وصف المصدر. |
| القرار | D3 |
| دليل المشروع والسطر | [Inputs.cs 936–950](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L936-L950)<br>[PileScheduleBuilder.cs 2644](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L2644)، [PileScheduleBuilder.cs 2667](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L2667) |

</details>

<details>
<summary><b>10. Cover</b> · ACI 318-25 §13.2.9، جدول 20.5.1.3.4 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | لوحات المشروع، والشرح يحيل إلى ACI 318-19 |
| مشروع جديد | 75 mm |
| عند تركه فارغًا | يلزم غطاء على النوع إن غاب عن المشروع |
| المرجع المقترح مع ACI 318-25 | ACI 318-25<br>§13.2.9، جدول 20.5.1.3.4 |
| المطلوب لمنع التداخل | الأولوية لغطاء النوع ثم المشروع. افحص القيمة المستخدمة وفق حالة الصب والتعرض والسطح. لا تورث 75 مم تلقائيًا عند غياب القيمتين. |
| القرار | D5، D7 |
| دليل المشروع والسطر | [Inputs.cs 619–623](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L619-L623)<br>[PileScheduleBuilder.cs 216–240](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L216-L240)، [PileScheduleBuilder.cs 309–321](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L309-L321) |

</details>

<details>
<summary><b>11. Bottom cover</b> · ACI 318-25 §13.2.9، جدول 20.5.1.3.4 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | مرجع سابق وقرار مشروع |
| مشروع جديد | 75 mm |
| عند تركه فارغًا | 75 مم إن لم يحدد النوع قيمة |
| المرجع المقترح مع ACI 318-25 | ACI 318-25<br>§13.2.9، جدول 20.5.1.3.4 |
| المطلوب لمنع التداخل | تحقق مستقل لطرف الخازوق وفق ظروفه. أظهر مصدر القيمة الموروثة. يرتبط الحقل الحالي بفحص أسفل القفص ولا يثبت وحده تحقق الغطاء. |
| القرار | D5 |
| دليل المشروع والسطر | [Inputs.cs 625–630](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L625-L630)<br>[PileScheduleBuilder.cs 241–254](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L241-L254) |

</details>

<details>
<summary><b>12. Minimum clear spacing</b> · مطلب مشروع وفحص ACI 318-25 §§13.4، 25.2، 25.6 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | تفصيلة MNL-66 |
| مشروع جديد | 100 mm |
| عند تركه فارغًا | 100 مم مع تحذير |
| المرجع المقترح مع ACI 318-25 | مطلب مشروع وفحص ACI 318-25<br>§§13.4، 25.2، 25.6 |
| المطلوب لمنع التداخل | افصل مسافة التنفيذ عن فحص الكود. اعرض الشرطين وتحقق منهما مع هندسة الحزمة والركام عند اللزوم. القيمة الحالية ليست حدًا عامًا للكود. |
| القرار | D5، D7 |
| دليل المشروع والسطر | [Inputs.cs 615–616](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L615-L616)<br>[PileScheduleBuilder.cs 1406](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1406)، [PileScheduleBuilder.cs 1524](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1524) |

</details>

<details>
<summary><b>13. Lap clear spacing</b> · فحص هندسي ACI §§25.2، 25.5، 25.6 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | طريقة حساب برنامج |
| مشروع جديد | Pair as one bar |
| عند تركه فارغًا | Pair as one bar |
| المرجع المقترح مع ACI 318-25 | فحص هندسي<br>ACI §§25.2، 25.5، 25.6 |
| المطلوب لمنع التداخل | افحص وضع الأسياخ الفعلي في قطاع الوصلة. اختيار أسلوب عدّ الزوج لا يعطل تحقق الخلوص أو شروط الحزمة. |
| القرار | — |
| دليل المشروع والسطر | [Inputs.cs 466–475](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L466-L475)<br>[UsablePreferences.cs 52](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/UsablePreferences.cs#L52) |

</details>

<details>
<summary><b>14. Spiral end turns</b> · ACI 318-25 §13.4.4.1.1(e) عند انطباقه و§25.7.3.4 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | مرجع ACI 318-19 في تعريف الاختيار |
| مشروع جديد | 1.5 لفة لكل طرف |
| عند تركه فارغًا | 1.5 لفة لكل طرف |
| المرجع المقترح مع ACI 318-25 | ACI 318-25<br>§13.4.4.1.1(e) عند انطباقه و§25.7.3.4 |
| المطلوب لمنع التداخل | يفرّق النص بين الكانة المستمرة والحلزون. الأول له لفة إضافية في الحالة المذكورة، والثاني لفة ونصف. غيّر الخيارات الحالية التي تتيح 1.5 أو صفر فقط. افصل أطراف القفص عن مفاصله. |
| القرار | D1 |
| دليل المشروع والسطر | [Inputs.cs 522–532](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L522-L532)، [Inputs.cs 1003–1014](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L1003-L1014)<br>[SheetNotes.cs 140–160](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SheetNotes.cs#L140-L160) |

</details>

<details>
<summary><b>15. Bar projection</b> · تفصيل المصمم ACI §§13.4، 16.3، 25.4 عند الانطباق </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | تفصيل رأس الخازوق |
| مشروع جديد | 40d والوحدة d |
| عند تركه فارغًا | صفر مم. الوحدة الفارغة تعني d |
| المرجع المقترح مع ACI 318-25 | تفصيل المصمم<br>ACI §§13.4، 16.3، 25.4 عند الانطباق |
| المطلوب لمنع التداخل | الطول فوق القطع مستقل عن دخول الخرسانة. اعرض الوحدة داخل الصف. تحقّق من التثبيت الفعلي في القبعة بحسب الاتصال. لا تعتمد 40d أو الصفر بلا تفصيل. |
| القرار | D5، D7 |
| دليل المشروع والسطر | [RebarXTables.cs 282–289](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L282-L289)، [RebarXTables.cs 331](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L331)<br>[Inputs.cs 688](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L688) |

</details>

<details>
<summary><b>16. Embedment</b> · تفصيل اتصال الخازوق بالقبعة واشتراطات المشروع المحلية </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | مرجع CRSI وإشارة إلى IBC 2018 |
| مشروع جديد | 100 mm |
| عند تركه فارغًا | صفر مم |
| المرجع المقترح مع ACI 318-25 | تفصيل اتصال الخازوق بالقبعة واشتراطات المشروع المحلية |
| المطلوب لمنع التداخل | دخول جسم الخازوق، وليس طول تثبيت السيخ. لا تُنسب قيمة 75 مم المذكورة في الواجهة إلى ACI. لا تُلغِ اشتراطًا محليًا واجبًا عند عزل كود التصميم. |
| القرار | D5، D7 |
| دليل المشروع والسطر | [RebarXSettings.cs 86–91](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs#L86-L91)<br>[Inputs.cs 690–696](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L690-L696) |

</details>

<details>
<summary><b>17. Bars past zone change</b> · رسم المصمم والتحقق من التثبيت ACI §§13.4، 25.4 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | نهاية المنطقة في الرسم مع تعليق يستند إلى ACI 318-19 |
| مشروع جديد | None |
| عند تركه فارغًا | None |
| المرجع المقترح مع ACI 318-25 | رسم المصمم والتحقق من التثبيت<br>ACI §§13.4، 25.4 |
| المطلوب لمنع التداخل | افصل نقطة انتهاء الحاجة عن موضع قطع السيخ في الرسم. لا تطبّق أحكام كمرة على خازوق تلقائيًا. تجنّب تكرار طول تثبيت موجود. |
| القرار | — |
| دليل المشروع والسطر | [Inputs.cs 426–443](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L426-L443)<br>[PileScheduleBuilder.cs 1661–1674](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1661-L1674) |

</details>

<details>
<summary><b>18. Length past zone change</b> · تفصيل مصمم، مرتبط بالبند السابق </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | طول يدوي تابع للخيار السابق |
| مشروع جديد | فارغ |
| عند تركه فارغًا | غير مستخدم، أو صفر مع تحذير عند اختيار Typed length |
| المرجع المقترح مع ACI 318-25 | تفصيل مصمم، مرتبط بالبند السابق |
| المطلوب لمنع التداخل | لا تُستخدم القيمة إلا مع Typed length. أظهر النقص عند الحاجة ولا تسمح للصفر الاحتياطي بإثبات كفاية التثبيت. |
| القرار | D7 |
| دليل المشروع والسطر | [UsablePreferences.cs 55–62](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/UsablePreferences.cs#L55-L62) |

</details>

<details>
<summary><b>19. Stagger of the laps in a bundle</b> · ACI 318-25 §§25.6.1.5، 25.6.1.7 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | EN 1992-1-1 مقابل ACI، والإصدار مختلف بين الواجهة والمحرك |
| مشروع جديد | 1.3 laps |
| عند تركه فارغًا | 1.3 laps |
| المرجع المقترح مع ACI 318-25 | ACI 318-25<br>§§25.6.1.5، 25.6.1.7 |
| المطلوب لمنع التداخل | أزل معامل EN من التلقائي. افحص عدم تداخل وصلات الأفراد وعدم وصل الحزمة كوحدة. خيار One lap وسيلة ترتيب للأطوال المتساوية. افحص الأطوال الفعلية بعد التقريب. |
| القرار | D4، D6 |
| دليل المشروع والسطر | [RebarXSettings.cs 94](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs#L94)<br>[Inputs.cs 450–459](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L450-L459)<br>[PileScheduleBuilder.cs 1262–1265](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1262-L1265) |

</details>

<details>
<summary><b>20. Concrete grade</b> · مشروع وACI 318-25 §§19.2، 19.3، 25.4 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | مواصفات الخرسانة وافتراضات البرنامج |
| مشروع جديد | فارغ |
| عند تركه فارغًا | يستخدم الحساب 30 MPa لمقاومة الأسطوانة |
| المرجع المقترح مع ACI 318-25 | مشروع وACI 318-25<br>§§19.2، 19.3، 25.4 |
| المطلوب لمنع التداخل | اطلب مقاومة الأسطوانة ووحدتها صراحة. البرنامج يقرأ أول رقم من C25/30 ويفترض المكعب للرقم المنفرد. لا تعامل التحويل أو قيمة 30 كمطلب للكود. |
| القرار | D7 |
| دليل المشروع والسطر | [LapGrades.cs 32–52](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L32-L52)، [LapGrades.cs 147–163](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L147-L163) |

</details>

<details>
<summary><b>21. Steel grade</b> · مواصفة المواد وACI 318-25 §20.2 وجدول 25.4.2.5 </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | مواصفة صلب مستقلة ومعالجة محلية |
| مشروع جديد | B500B |
| عند تركه فارغًا | يستخدم الحساب 420 MPa |
| المرجع المقترح مع ACI 318-25 | مواصفة المواد وACI 318-25<br>§20.2 وجدول 25.4.2.5 |
| المطلوب لمنع التداخل | يعامل البرنامج 500 بمعامل الدرجة الأعلى المذكورة في تعليقه. لا تعتمد هذا الإلحاق تلقائيًا. افصل fy عن fyt وطابق وصف H مع الدرجة والقطر. |
| القرار | D2، D7 |
| دليل المشروع والسطر | [LapGrades.cs 55–97](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L55-L97)<br>[SheetNotes.cs 163–174](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SheetNotes.cs#L163-L174) |

</details>

<details>
<summary><b>22. Stock length</b> · توريد وتصنيع </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | المورّد |
| مشروع جديد | 12000 mm |
| عند تركه فارغًا | 12000 مم مع تحذير |
| المرجع المقترح مع ACI 318-25 | توريد وتصنيع |
| المطلوب لمنع التداخل | احتفظ بطول التوريد مستقلاً. أظهر الطول القابل للقص بعد التقريب لأسفل. لا تُقصّر الوصلة المطلوبة لتناسب السيخ المتاح. |
| القرار | D7 |
| دليل المشروع والسطر | [UsablePreferences.cs 65–82](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/UsablePreferences.cs#L65-L82)<br>[Inputs.cs 961–976](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L961-L976) |

</details>

<details>
<summary><b>23. Bar past size change</b> · ACI 318-25 §25.5.2.2 لوصلة الشد </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | ACI 318-19 في وصف الحقل |
| مشروع جديد | Larger |
| عند تركه فارغًا | Larger |
| المرجع المقترح مع ACI 318-25 | ACI 318-25<br>§25.5.2.2 لوصلة الشد |
| المطلوب لمنع التداخل | افصل السيخ الممتد عن طول الوصلة. قارن تثبيت الأكبر بوصلة الأصغر للشد وخذ الحاكم. طريقة وصلة الأكبر الحالية ليست التعريف الحرفي لهذه المقارنة. |
| القرار | — |
| دليل المشروع والسطر | [RebarXSettings.cs 98](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs#L98)<br>[PileScheduleBuilder.cs 1819–1838](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1819-L1838) |

</details>

<details>
<summary><b>24. Added bars start</b> · تفصيل وترابط مع التثبيت ACI §§25.4، 25.5 عند اللزوم </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | موضع حسب رسم المصمم |
| مشروع جديد | At zone top |
| عند تركه فارغًا | At zone top |
| المرجع المقترح مع ACI 318-25 | تفصيل وترابط مع التثبيت<br>ACI §§25.4، 25.5 عند اللزوم |
| المطلوب لمنع التداخل | تحقّق من توفر التثبيت والسيخ المقابل قبل استعمال One lap above. بداية الإضافة قرار رسم وليست قاعدة طول من الكود. |
| القرار | — |
| دليل المشروع والسطر | [Inputs.cs 416–424](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L416-L424)<br>[PileScheduleBuilder.cs 1661–1674](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1661-L1674) |

</details>

<details>
<summary><b>25. Ring distribution</b> · تفصيل قفص، أو ACI §25.7 حسب الوظيفة </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | توزيع هندسي |
| مشروع جديد | From top with bottom ring |
| عند تركه فارغًا | الخيار نفسه |
| المرجع المقترح مع ACI 318-25 | تفصيل قفص، أو ACI §25.7 حسب الوظيفة |
| المطلوب لمنع التداخل | يبقى توزيع حلقات التثبيت اختيارًا تنفيذيًا. عند وظيفة إنشائية تُفحص المسافات الفعلية والنهايات وفق التصنيف. |
| القرار | D3 |
| دليل المشروع والسطر | [Inputs.cs 477–491](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L477-L491) |

</details>

<details>
<summary><b>26. Key plan piles</b> · الرسم </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | محتوى الرسم |
| مشروع جديد | Type |
| عند تركه فارغًا | Type |
| المرجع المقترح مع ACI 318-25 | الرسم |
| المطلوب لمنع التداخل | يعرض خوازيق النوع أو المشروع أو المحددة. لا يتغير مع مرجع التصميم. |
| القرار | — |
| دليل المشروع والسطر | [Inputs.cs 534–549](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L534-L549) |

</details>

<details>
<summary><b>27. Project</b> · لوحة العنوان </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | بيانات المشروع |
| مشروع جديد | فارغ |
| عند تركه فارغًا | يبقى فارغًا |
| المرجع المقترح مع ACI 318-25 | لوحة العنوان |
| المطلوب لمنع التداخل | اسم المشروع كما أدخله المستخدم. لا يُستبدل عند تغيير مرجع التصميم. |
| القرار | — |
| دليل المشروع والسطر | [TitleBlock.cs 59–66](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/TitleBlock.cs#L59-L66) |

</details>

<details>
<summary><b>28. Drawn by</b> · لوحة العنوان </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | بيانات إعداد اللوحة |
| مشروع جديد | فارغ |
| عند تركه فارغًا | يبقى فارغًا |
| المرجع المقترح مع ACI 318-25 | لوحة العنوان |
| المطلوب لمنع التداخل | هوية مُعدّ الرسم مستقلة عن كود التصميم. |
| القرار | — |
| دليل المشروع والسطر | [TitleBlock.cs 68–69](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/TitleBlock.cs#L68-L69) |

</details>

<details>
<summary><b>29. Checked by</b> · لوحة العنوان </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | بيانات المراجعة |
| مشروع جديد | فارغ |
| عند تركه فارغًا | يبقى فارغًا |
| المرجع المقترح مع ACI 318-25 | لوحة العنوان |
| المطلوب لمنع التداخل | اسم المراجع لا يمنح نتيجة البرنامج اعتمادًا هندسيًا تلقائيًا. |
| القرار | — |
| دليل المشروع والسطر | [TitleBlock.cs 71–72](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/TitleBlock.cs#L71-L72) |

</details>

<details>
<summary><b>30. Approved by</b> · لوحة العنوان </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | بيانات الاعتماد |
| مشروع جديد | فارغ |
| عند تركه فارغًا | يبقى فارغًا |
| المرجع المقترح مع ACI 318-25 | لوحة العنوان |
| المطلوب لمنع التداخل | يحفظ اسم المسؤول عن الاعتماد. لا يُملأ من اسم الكود أو حالة الفحوص. |
| القرار | — |
| دليل المشروع والسطر | [TitleBlock.cs 74–75](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/TitleBlock.cs#L74-L75) |

</details>

<details>
<summary><b>31. Project notes</b> · تعليمات المشروع </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | نص يدوي |
| مشروع جديد | فارغ |
| عند تركه فارغًا | لا ملاحظات إضافية |
| المرجع المقترح مع ACI 318-25 | تعليمات المشروع |
| المطلوب لمنع التداخل | افصل النص اليدوي عن الملاحظات المولّدة. نبّه عند ذكر مرجع تصميم مختلف واحتفظ بالنص للمراجعة. |
| القرار | D6 |
| دليل المشروع والسطر | [SheetNotes.cs 59–107](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SheetNotes.cs#L59-L107) |

</details>

### Debug · 13 بندًا

<details>
<summary><b>01. Slump</b> · المواصفات التنفيذية ACI §26.4 كإطار عام </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | مواصفات الخرسانة |
| مشروع جديد | فارغ |
| عند تركه فارغًا | بلا قيمة |
| المرجع المقترح مع ACI 318-25 | المواصفات التنفيذية<br>ACI §26.4 كإطار عام |
| المطلوب لمنع التداخل | يسجل متطلبات الخلطة والاختبار ووحدته. لا تستنتج الهبوط من رتبة الخرسانة أو من اختيار ACI. |
| القرار | — |
| دليل المشروع والسطر | [RebarXTables.cs 215](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L215)، [RebarXTables.cs 324](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L324) |

</details>

<details>
<summary><b>02. Piling method</b> · طريقة التنفيذ المعتمدة ACI §13.4 لتحديد النطاق </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | طريقة تنفيذ الخازوق |
| مشروع جديد | فارغ |
| عند تركه فارغًا | بلا قيمة |
| المرجع المقترح مع ACI 318-25 | طريقة التنفيذ المعتمدة<br>ACI §13.4 لتحديد النطاق |
| المطلوب لمنع التداخل | عند ربطه بالتصميم يلزم نوع منظم يحدد حالة الصب والغلاف. النص الحر وحده لا يثبت انطباق قاعدة الخوازيق. |
| القرار | D1 |
| دليل المشروع والسطر | [RebarXTables.cs 216](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L216)، [RebarXTables.cs 325](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L325) |

</details>

<details>
<summary><b>03. Over-casting</b> · مواصفات الخوازيق </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | قرار تنفيذ بالمشروع |
| مشروع جديد | 1000 mm |
| عند تركه فارغًا | 1000 mm |
| المرجع المقترح مع ACI 318-25 | مواصفات الخوازيق |
| المطلوب لمنع التداخل | زيادة الصب فوق منسوب القطع مستقلة عن بروز الحديد ودخول الخازوق في القبعة. |
| القرار | — |
| دليل المشروع والسطر | [PileLevels.cs 14–17](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileLevels.cs#L14-L17) |

</details>

<details>
<summary><b>04. Position tolerance</b> · عقد التنفيذ والمساحة </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | مواصفات الموقع |
| مشروع جديد | 75 mm |
| عند تركه فارغًا | 75 mm |
| المرجع المقترح مع ACI 318-25 | عقد التنفيذ والمساحة |
| المطلوب لمنع التداخل | حد الانحراف الأفقي. لا تنقله إلى الغطاء لأن الرقم متساوٍ. يتطلب مرجع تنفيذ منطبقًا على المشروع. |
| القرار | — |
| دليل المشروع والسطر | [Inputs.cs 633](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L633)<br>[RebarXTables.cs 321](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L321) |

</details>

<details>
<summary><b>05. Verticality tolerance</b> · عقد التنفيذ والمساحة </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | مواصفات التنفيذ |
| مشروع جديد | 1:75 |
| عند تركه فارغًا | 1:75 |
| المرجع المقترح مع ACI 318-25 | عقد التنفيذ والمساحة |
| المطلوب لمنع التداخل | تسجل الخانة المقام N للنسبة 1:N. لا يُقرأ كمسافة بالملليمتر. |
| القرار | — |
| دليل المشروع والسطر | [Inputs.cs 636](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L636)<br>[RebarXTables.cs 322](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L322) |

</details>

<details>
<summary><b>06. Pile tests</b> · خطة الاختبار الجيوتقنية </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | خطة اختبارات الخوازيق |
| مشروع جديد | فارغ |
| عند تركه فارغًا | يبقى فارغًا |
| المرجع المقترح مع ACI 318-25 | خطة الاختبار الجيوتقنية |
| المطلوب لمنع التداخل | يرتبط بنوع الاختبارات ومواصفات المشروع والجهة المختصة. لا يولّد اختيار ACI قائمة اختبارات تلقائية. |
| القرار | — |
| دليل المشروع والسطر | [RebarXTables.cs 217](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L217)، [RebarXTables.cs 326](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L326) |

</details>

<details>
<summary><b>07. CSL tube diameter</b> · خطة اختبار CSL </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | تفصيل أنابيب الاختبار |
| مشروع جديد | 50 mm |
| عند تركه فارغًا | 50 mm |
| المرجع المقترح مع ACI 318-25 | خطة اختبار CSL |
| المطلوب لمنع التداخل | قطر أنبوب الاختبار يخص خطة الفحص. تحقّق من تعارض الأنبوب مع القفص عند تفعيل الحقل. |
| القرار | — |
| دليل المشروع والسطر | [CslTubes.cs 25–26](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/CslTubes.cs#L25-L26) |

</details>

<details>
<summary><b>08. CSL tube projection</b> · خطة اختبار CSL </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | تفصيل أنابيب الاختبار |
| مشروع جديد | 1000 mm |
| عند تركه فارغًا | 1000 mm |
| المرجع المقترح مع ACI 318-25 | خطة اختبار CSL |
| المطلوب لمنع التداخل | يقاس فوق منسوب القطع. لا يتغير عند تغيير بروز السيخ أو ارتفاع الصب الزائد. |
| القرار | — |
| دليل المشروع والسطر | [CslTubes.cs 28–29](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/CslTubes.cs#L28-L29) |

</details>

<details>
<summary><b>09. Minimum spacers per level</b> · تنفيذ القفص </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | بند عقد اختاره المشروع |
| مشروع جديد | 4 |
| عند تركه فارغًا | 4 |
| المرجع المقترح مع ACI 318-25 | تنفيذ القفص |
| المطلوب لمنع التداخل | حد أدنى تنفيذي. العدد الفعلي يعتمد كذلك على القطر في دالة المباعدات. لا يُنسب إلى ACI 318. |
| القرار | — |
| دليل المشروع والسطر | [Spacers.cs 8–26](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Spacers.cs#L8-L26) |

</details>

<details>
<summary><b>10. Maximum spacer level spacing</b> · تنفيذ القفص </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | بند عقد اختاره المشروع |
| مشروع جديد | 2400 mm |
| عند تركه فارغًا | 2400 mm |
| المرجع المقترح مع ACI 318-25 | تنفيذ القفص |
| المطلوب لمنع التداخل | حد المسافة بين مستويات المباعدات، مستقل عن خطوة التسليح العرضي والمسافة الصافية. |
| القرار | — |
| دليل المشروع والسطر | [Spacers.cs 28–32](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Spacers.cs#L28-L32) |

</details>

<details>
<summary><b>11. Test pile title</b> · الرسم </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | اصطلاح تسمية |
| مشروع جديد | TEST PILE TYPE <type> |
| عند تركه فارغًا | نفس صيغة البداية |
| المرجع المقترح مع ACI 318-25 | الرسم |
| المطلوب لمنع التداخل | اختيار عنوان لوحة خازوق الاختبار. لا يحدد خطة الاختبار. |
| القرار | — |
| دليل المشروع والسطر | [Inputs.cs 555–562](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L555-L562) |

</details>

<details>
<summary><b>12. Setting-out piles</b> · الرسم والمساحة </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | نطاق جدول التوقيع |
| مشروع جديد | Key plan piles |
| عند تركه فارغًا | Key plan piles |
| المرجع المقترح مع ACI 318-25 | الرسم والمساحة |
| المطلوب لمنع التداخل | تحدد الخوازيق المدرجة في جدول الإحداثيات. لا تغير عناصر الحساب. |
| القرار | — |
| دليل المشروع والسطر | [SettingOut.cs 7–21](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SettingOut.cs#L7-L21) |

</details>

<details>
<summary><b>13. Coordinate grid</b> · المساحة </summary>

| البيان | التفاصيل |
|---|---|
| المصدر الحالي | نظام إحداثيات المشروع |
| مشروع جديد | WGS 84 / UTM zone 38N |
| عند تركه فارغًا | EPSG:32638 |
| المرجع المقترح مع ACI 318-25 | المساحة |
| المطلوب لمنع التداخل | تأكيد نظام المشروع مع المسّاح. تغيير عنوان الشبكة لا يحوّل إحداثيات فعلية. |
| القرار | — |
| دليل المشروع والسطر | [SettingOut.cs 23–59](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SettingOut.cs#L23-L59) |

</details>

## عزل الأكواد واختبارات القبول

### 1. فصل المراجع

لا يوجد حاليًا حقل Design code في جدول Settings. الحقل المتاح يختار مواصفة تشكيل الأسياخ.

**الفصل المقترح** · يحمل كل مشروع مرجع تصميم بإصداره ووحداته، ومواصفة منتج مستقلة، ومرجع قص وثني. ACI 315R-18 يصف تنظيم المسؤوليات فقط.

**اختبار القبول** · تبديل BS 8666 وحده لا يغيّر التثبيت أو غطاء الخازوق أو قاعدة التراكب التصميمية.

**الدليل** · [RebarXSettings.cs 23–34](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs#L23-L34)<br>[RebarXTables.cs 247–333](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L247-L333) · [ACI 318-25 SI](https://www.concrete.org/publications/internationalconcreteabstractsportal.aspx?id=51749013&m=details)

### 2. حدود المرجع

مراجعة إصدار 4022f9a8 تخص الإعدادات الحالية. افتراضات الحساب لا تغطي كل أنواع الأساسات العميقة.

**الفصل المقترح** · قبل إظهار المطابقة، ثبّت نسخة SI والتصويبات، نوع الخازوق، ظروف التنفيذ، الحالة الزلزالية، حالة الإجهاد ونوع التسليح. راجع §18.13 متى انطبق.

**اختبار القبول** · أي حالة غير مدعومة تُعرض صراحة. لا استبدال تلقائي بإصدار 2019 أو EN 1992.

**الدليل** · [توثيق المشروع 1522](https://github.com/muhammadbayoumi/Xadd-in/tree/4022f9a8b782de8108c0f03c3203e9983e95609a/docs/rebarx/pages/2026-12-23-detailing-rules-1522)<br>[LapGrades.cs 24–29](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L24-L29) · [ACI 318-25](https://www.concrete.org/store/productdetail.aspx?ItemID=318U25&Language=English&Units=US_Units)

### 3. تغيير الكود

بعض قيم البداية محفوظة كأرقام عادية. لا يكفي تساوي القيمة مع الافتراضي لمعرفة مصدرها.

**الفصل المقترح** · ميّز بين تلقائي ومدخل يدوي وموروث من النوع وثابت وقيمة قديمة مجهولة. احفظ المصدر والإصدار والقيمة المستخدمة منفصلة.

**اختبار القبول** · عند التغيير تتجدد القيم التلقائية فقط. اليدوي يُفحص، والمجهول يُعلّم للمراجعة. الصفر يختلف عن الفراغ.

**الدليل** · [RebarXTables.cs 498–509](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L498-L509)<br>[PileInput.cs 169–209](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/PileInput.cs#L169-L209)

### 4. وصلات الحزم

الافتراضي 1.3 وصلة من EN. الواجهة تنسب One lap إلى 2025 والتعليق الداخلي إلى 2019. يتوقف فحص الوصلة اليدوية القصيرة على اختيار One lap.

**الفصل المقترح** · افصل فحص طول الوصلة عن المسافة بين بداياتها. تحقّق من كل وصلة تحت §25.6 بعد ضبط الأطوال. لا تغيّر معامل فئة B لمجرد تشابه الرقم 1.3.

**اختبار القبول** · قارن فحص وصلة يدوية قصيرة لحزمة ثلاثية مع كل ترتيب. اختبر اختلاف الأطوال والتقريب وتزامن بدايات الوصلات.

**الدليل** · [Inputs.cs 450–459](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L450-L459)<br>[PileScheduleBuilder.cs 1264](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1264)، [PileScheduleBuilder.cs 1350](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1350)<br>[LapGrades.cs 50–54](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L50-L54) · [ACI 318-25](https://www.concrete.org/store/productdetail.aspx?ItemID=318U25&Language=English&Units=US_Units)

### 5. سعة الحزمة خارج التاب

حد الثلاثة في جدول مناطق التسليح يستند في التعليق إلى EN 1992. في §25.6.1.1 حد عام يصل إلى أربعة مع اشتراطات أخرى.

**الفصل المقترح** · لا تغيّر الثابت إلى أربعة بمفرده. افصل أقصى ما يدعمه محرك الرسم والحصر عن حدود التطبيق الإنشائي.

**اختبار القبول** · جرّب أربعة أسياخ وتأكد من ظهور عدم الدعم حتى يكتمل التنفيذ. راجع مسار تحويل التجميع غير المقبول إلى أسياخ مفردة.

**الدليل** · [Inputs.cs 44–47](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L44-L47)<br>[PileScheduleBuilder.cs 54](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L54)، [PileScheduleBuilder.cs 403–410](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L403-L410) · [ACI 318-25](https://www.concrete.org/store/productdetail.aspx?ItemID=318U25&Language=English&Units=US_Units)

### 6. وظيفة التسليح العرضي

تصف الدراسة 1522 السيخ ككانة مستمرة. تمزج الإعدادات اسم Spiral مع قاعدة تراكب ولفات للحلزون.

**الفصل المقترح** · افصل الكانة عن الحلزون في اللفات والوصلات والتباعد والرسم. راجع شروط §13.4.4.1.1(e) للفئتين الزلزاليتين A وB. تحقق من §25.7.3.5 قبل قبول تراكب الحلزون.

**اختبار القبول** · اختبر الحالتين مع درجات مختلفة للصلب العرضي ومنها B500B. لا تطبّق 1.5 لفة أو 48d على كل الحالات.

**الدليل** · [توثيق المشروع 1522](https://github.com/muhammadbayoumi/Xadd-in/tree/4022f9a8b782de8108c0f03c3203e9983e95609a/docs/rebarx/pages/2026-12-23-detailing-rules-1522)، التصحيح<br>[Inputs.cs 522–532](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L522-L532)<br>[LapGrades.cs 120–134](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L120-L134) · [فهرس ACI 318-25](https://www.concrete.org/Portals/0/Files/PDF/Previews/318-25_preview.pdf)

### 7. فصل كود الثني

مرجع BS 8666 يحكم الشكل، التسمية وخطوات التقريب. بعض الملاحظات تصف الجدول كله بالمطابقة بمجرد تفعيل التقريب.

**الفصل المقترح** · اربط التسمية وطول الحلقة والإخراج بالإصدار المختار. قصر عبارات المطابقة على ما تم التحقق منه بالفعل.

**اختبار القبول** · بدّل 2005 و2020. تتغير معادلة الشكل 75 وملاحظة H حسب الإصدار وتبقى خطوات التقريب الحالية نفسها.

**الدليل** · [Results.cs 43–170](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Results.cs#L43-L170)<br>[SheetNotes.cs 59–66](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SheetNotes.cs#L59-L66)، [SheetNotes.cs 167–174](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SheetNotes.cs#L167-L174) · [BS 8666:2020](https://knowledge.bsigroup.com/products/scheduling-dimensioning-bending-and-cutting-of-steel-reinforcement-for-concrete-specification-1)

### 8. الصلب وملاحظات اللوحة

قد يستخدم المحرك fy بقيمة 420 عند الفراغ وتستمر اللوحة في طباعة درجات B500 تحت H.

**الفصل المقترح** · طابق الدرجة المعتمدة ومقاومتها ودورها مع ملاحظة اللوحة. صياغة H ليست شهادة قبول للحديد ضمن كود التصميم.

**اختبار القبول** · امسح الدرجة ثم جرّب B500A مع أقطار فوق 12 مم. راجع التحذير وتوافق الحصر واللوحة في كل إصدار.

**الدليل** · [LapGrades.cs 55–97](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L55-L97)<br>[SheetNotes.cs 163–174](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SheetNotes.cs#L163-L174) · [BS 4449](https://knowledge.bsigroup.com/products/steel-for-the-reinforcement-of-concrete-weldable-reinforcing-steel-bar-coil-and-decoiled-product-specification)

### 9. تحقق الغطاء والتباعد

الحد الأدنى للمسافة 100 مم من دليل تفصيل. أول تسليح عرضي أسفل الرأس يبدأ على مسافة 75 مم وفق دليل آخر داخل البرنامج.

**الفصل المقترح** · افصل بداية التسليح العرضي عن الغطاء الجانبي والسفلي وتفاوت الموقع. لا تستبدل متطلبات الفصلين 13 و20 أو التباعد في الفصل 25 بقيمة نموذجية.

**اختبار القبول** · استخدم غطاء نوع مختلفًا عن غطاء المشروع. اختبر غياب الاثنين ثم اختبر غطاء القاع الفارغ.

**الدليل** · [Inputs.cs 615–653](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L615-L653)<br>[PileScheduleBuilder.cs 216–255](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L216-L255)، [PileScheduleBuilder.cs 1139](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1139) · [ACI 318-25](https://www.concrete.org/store/productdetail.aspx?ItemID=318U25&Language=English&Units=US_Units)

### 10. تغيّر القطر

يختار البرنامج وصلة السيخ الأكبر عند تغير القطر. اتجاه الامتداد خيار مستقل.

**الفصل المقترح** · راجِع معادلة الشد في §25.5.2.2 وتثبيت السيخ المتوقف. افصل حالات الضغط أو أشكال الوصل الأخرى.

**اختبار القبول** · تحقق من الحالتين Larger وSmaller. تغيير الاتجاه لا يغني عن تحقق طول الوصلة.

**الدليل** · [PileScheduleBuilder.cs 1819–1838](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L1819-L1838)<br>[Inputs.cs 401–414](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L401-L414) · [تغييرات الإصدار](https://www.concrete.org/newsandevents/news/newsdetail.aspx?f=51745596)

### 11. القيم المتعذرة

الوصلة اليدوية التي يتعذر قصها قد تستبدل بوصلة الفراغ. بعض حالات النقص تنتهي بتحذير وحصر مستمر.

**الفصل المقترح** · أظهر ما كتبه المستخدم وما استخدمه المحرك والسبب. لا تعتبر الحساب الاحتياطي ناجحًا في فحص المطابقة.

**اختبار القبول** · جرّب سيخ توريد أقصر من الوصلة، وصلة يدوية قصيرة، وقطرًا غير مدعوم. طابق التحذير والحصر ونص اللوحة.

**الدليل** · [Inputs.cs 961–976](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L961-L976)<br>[UsablePreferences.cs 65–103](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/UsablePreferences.cs#L65-L103)<br>[SheetNotes.cs 124–137](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/SheetNotes.cs#L124-L137)

### 12. اشتراطات التنفيذ

الحقول الإضافية في Debug محجوبة افتراضيًا في Release. بعضها يعكس عقد تنفيذ أو طريقة اختبار.

**الفصل المقترح** · يمكن تطبيق مواصفة تنفيذ مستقلة مثل ACI SPEC-336.1-24 فقط إذا أحال إليها العقد وانطبق نطاقها. لا تنسب لها القيم الافتراضية تلقائيًا.

**اختبار القبول** · تحقق من عدم تسرب خيارات التطوير إلى ملف الإصدار. أبقِ المواصفات المحلية الملزمة ظاهرة منفصلة عن كود التصميم.

**الدليل** · [RebarXTables.cs 104–142](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L104-L142)<br>[PileInput.cs 474–480](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/PileInput.cs#L474-L480) · [ACI SPEC-336.1-24](https://www.concrete.org/Portals/0/Files/PDF/Previews/336.1-24_preview.pdf)

### 13. تفسير درجات المواد

يقرأ البرنامج رقم الخرسانة المفرد على أنه مكعب ويستخدم تحويلًا محليًا يستأنس بتصنيفات EN 206. يعتمد طول الشد على ظروف مفترضة ويعامل 500 بمعامل 550.

**الفصل المقترح** · فرّق بين صيغة توصيف المادة وكود التصميم. اطلب مقاومة أسطوانة موثقة وقيم الخضوع، وتحقق من نوع الخرسانة والطلاء وتفاصيل التباعد والحصر وفئة الوصلة قبل إتاحة الحساب التلقائي.

**اختبار القبول** · جرّب قيمة مفردة وزوجًا مثل C30/37 ومادة مجهولة. راجع القيود على القيم المحسوبة يدويًا وتلقائيًا. افصل قيمة 60d المحلية عن نتيجة المعادلة.

**الدليل** · [LapGrades.cs 24–64](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L24-L64)، [LapGrades.cs 121–163](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/LapGrades.cs#L121-L163)<br>[Inputs.cs 655–667](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.core/Inputs.cs#L655-L667) · [ACI 318-25 SI](https://www.concrete.org/publications/internationalconcreteabstractsportal.aspx?id=51749013&m=details)

### 14. حدود المراجعة

الأرقام في عمودي البداية والفراغ تصف سلوك المشروع الحالي. الإحالات إلى المواد تحدد موضع التحقق المقترح.

**الفصل المقترح** · يتطلب اعتماد القيم والحدود النهائية مطابقة نص SI والتصويبات وشروط المشروع مع مهندس التصميم. روابط الناشر تثبت النطاق ولا تتيح كل الجداول مجانًا.

**اختبار القبول** · قبل اعتماد إصدار جديد تُراجع المواد ومنطق الحالات واختبارات الحدود، بما في ذلك نتائج ملفات قديمة، ثم تُطابق أسماء المصادر في كل المخرجات.

**الدليل** · [RebarXSettings.cs 133–197](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs#L133-L197)<br>[TableDefinitionTests.cs 60–105](https://github.com/muhammadbayoumi/Xadd-in/blob/4022f9a8b782de8108c0f03c3203e9983e95609a/tests/RebarX.UI.Tests/TableDefinitionTests.cs#L60-L105) · [ACI 318-25 SI](https://www.concrete.org/publications/internationalconcreteabstractsportal.aspx?id=51749013&m=details)
