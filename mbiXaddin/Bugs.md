🔴 اكتشاف 1: تعديل Notify (الطبقة 1 - #4) يحتاج تصحيح
كما شرحت: كل 4 مشتركين يعملون _uiContext.Post() بأنفسهم. تعديلنا سيسبب double-posting.
🟡 اكتشاف 2: ComCleanupService يتتبع كائن واحد فقط!
cleanup.Track(excelApp) في AddinServices.cs:147 هو الاستدعاء الوحيد في المشروع. بينما IdentityIntelligence_Engines ينشئ ويحرر Outlook COM objects يدوياً. أي مكان آخر ينشئ COM objects (Worksheets, Ranges, etc.) لا يُسجّلها — وهذا مصدر Excel ghost processes.
🟡 اكتشاف 3: ~10 ملفات تتجاوز StorageService وتكتب/تقرأ ملفات مباشرة
IconService, SilentUpdateTracker, UpdateService, DownloadEngine, LogViewerPanel — كلها تستخدم File.ReadAllText, FileStream مباشرة بدون retry أو atomic swap.
🟡 اكتشاف 4: ~15 catch { } فارغ بدون logging
بعضها مبرر (Dispose, COM cleanup) لكن بعضها يبتلع أخطاء حقيقية مثل DataPanel.cs:152, DataExplorerPanel.cs:232.


لكل خدمة افحص (الملف + كل مستخدميه + الفجوات) ثم قدم المشاكل