🔴 اكتشاف 1: تعديل Notify (الطبقة 1 - #4) يحتاج تصحيح
كما شرحت: كل 4 مشتركين يعملون _uiContext.Post() بأنفسهم. تعديلنا سيسبب double-posting.
🟡 اكتشاف 2: ComCleanupService يتتبع كائن واحد فقط!
cleanup.Track(excelApp) في AddinServices.cs:147 هو الاستدعاء الوحيد في المشروع. بينما IdentityIntelligence_Engines ينشئ ويحرر Outlook COM objects يدوياً. أي مكان آخر ينشئ COM objects (Worksheets, Ranges, etc.) لا يُسجّلها — وهذا مصدر Excel ghost processes.
🟡 اكتشاف 3: ~10 ملفات تتجاوز StorageService وتكتب/تقرأ ملفات مباشرة
IconService, SilentUpdateTracker, UpdateService, DownloadEngine, LogViewerPanel — كلها تستخدم File.ReadAllText, FileStream مباشرة بدون retry أو atomic swap.
🟡 اكتشاف 4: ~15 catch { } فارغ بدون logging
بعضها مبرر (Dispose, COM cleanup) لكن بعضها يبتلع أخطاء حقيقية مثل DataPanel.cs:152, DataExplorerPanel.cs:232.


لكل خدمة افحص (الملف + كل مستخدميه + الفجوات) ثم قدم المشاكل


Q: #1 UpdateService يتجاوز IHttpClientService
A: 1A (موصى): استخدام IHttpClientService.GetBytesAsync

Q: #2 ComputeHash مكرر في 4 ملفات
A: ما رائيك فى حذف CacheService.cs

Q: #3 Network monitor يتوقف عند Online
A: المراقب يستطيع استشكاف الشبكة وكان هذا السطر لتجنب الفحص المتكرر نتيجة ضعف الشبكة (راجع الجزء مرة اخرى )

Q: #4 Network يملك HttpClient خاص
A: 4A (موصى): NetworkMonitor يستخدم IHttpClientService