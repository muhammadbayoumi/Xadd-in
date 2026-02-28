using mbiXaddin.Core;
using mbiXaddin.Core.Security;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Caching;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using static System.Windows.Forms.AxHost;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Core.Bootstrap
{
    public interface IAddinServices
    {
        bool IsInitialized { get; }
        T Get<T>();
        IServiceProvider Provider { get; }
        void Shutdown();
    }

    /// <summary>
    /// المحرك المركزي لإدارة الخدمات والاعتماديات (Dependency Injection) للإضافة.
    /// </summary>
    public static class AddinServices
    {
        private const string SourceName = "Services";
        private static readonly object _lock = new object();
        private static volatile bool _isInitialized;
        private static IServiceProvider _provider;

        public static bool IsInitialized => _isInitialized && _provider != null;
        public static IServiceProvider Provider => _provider;

        /// <summary>
        /// يقوم ببناء حاوية الخدمات وتهيئة المكونات الأساسية.
        /// </summary>
        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));
            if (_isInitialized) return;

            lock (_lock)
            {
                if (_isInitialized) return;

                var services = new ServiceCollection();
                services.AddSingleton(excelApp);
                // 1. إدارة الحالة والأمان
                services.AddSingleton<IAddinState, AddinStateService>();
                services.AddSingleton<ISecurityContext, SecurityContextService>();

                // 2. البنية التحتية الأساسية
                services.AddSingleton<ILoggerService, LoggerService>();
                services.AddSingleton<IStorageService, StorageService>();
                services.AddSingleton<ICacheService, CacheService>();
                services.AddSingleton<INetworkMonitor, NetworkMonitor>();

                services.AddSingleton<IHttpClientService, HttpClientService>();
                services.AddSingleton<IIconService, IconService>();

                services.AddSingleton<IDeviceFingerprintService, DeviceFingerprintService>();
                services.AddSingleton<ILicenseService, LicenseService>();
                services.AddSingleton<IUpdateService, UpdateService>();

                // إضافة خدمة تنظيف كائنات COM المسؤولة عن تحرير موارد إكسل
                services.AddSingleton<IComCleanupService, ComCleanupService>();

                services.AddSingleton<IIdentityIntelligence, IdentityIntelligence>();
                services.AddSingleton<ITelemetryService, TelemetryService>();

                // 3. خدمات واجهة المستخدم (StatusBar)
                services.AddSingleton<IStatusBarService>(sp =>
                    new StatusBarService(
                        excelApp,
                        sp.GetRequiredService<IAddinState>(),
                        sp.GetRequiredService<ILoggerService>()
                    ));

                // 4. التسجيل التلقائي للميزات (Convention over Configuration)
                RegisterByConvention(services, typeof(AddinServices).Assembly, new[]
                {
                    "mbiXaddin.Infrastructure",
                    "mbiXaddin.Features",
                    "mbiXaddin.UI"
                });

                _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = false });
                _isInitialized = true;

                // تمرير كائن excelApp للميثود لضمان تتبعه وتحريره لاحقاً
                PerformOrchestration(excelApp);
            }
        }

        /// <summary>
        /// تنظيم بدء تشغيل الخدمات وترتيب الاعتماديات.
        /// </summary>
        private static void PerformOrchestration(Excel.Application excelApp)
        {
            var logger = SafeGet<ILoggerService>();

            try
            {

                logger?.LogDebug("Starting Core Orchestration...", SourceName);

                // تهيئة نظام الملفات والمجلدات
                var storage = SafeGet<IStorageService>();
                storage?.Initialize();
                logger?.LogDebug("Storage initialized.", SourceName);


                // تسجيل كائن إكسل الرئيسي في نظام التنظيف لضمان إغلاق العملية عند الخروج
                var cleanup = SafeGet<IComCleanupService>();
                cleanup?.Track(excelApp);

                // بدء مراقبة حالة الاتصال بالشبكة
                var network = SafeGet<INetworkMonitor>();
                network?.Start();
                logger?.LogDebug("NetworkService local configuration loaded.", SourceName);

                // بدلاً من الانتظار القاتل، نطلق المهمة في خيط خلفي
                var state = SafeGet<IAddinState>();
                Task.Run(async () =>
                {
                    try
                    {
                        var iconService = SafeGet<IIconService>();
                        if (iconService != null)
                        {
                            // تحميل الإعدادات من القرص (عملية ثقيلة)
                            await iconService.InitializeAsync().ConfigureAwait(false);

                            logger?.LogDebug("IconService loaded. Triggering UI Refresh...", SourceName);

                            // 2. تحديث الحالة لإعلام الـ Ribbon بأن الأيقونات جاهزة
                            // هذا سيؤدي إلى استدعاء حدث Changed في AddinState
                            state?.SetIconSyncStatus(IconSyncStatus.Succeeded);
                        }
                    }
                    catch (Exception ex)
                    {
                        logger?.LogError("IconService Background Init Failed", ex, SourceName);
                    }
                });

                var telemetry = SafeGet<ITelemetryService>();
                if (telemetry != null)
                {
                    logger?.LogInfo("Testing Telemetry Connection...", SourceName);
                    // إرسال حدث تجريبي عند فتح الإكسل
                    telemetry.TrackEvent("Addin_Startup", "System", "Initialization Successful");
                }

                logger?.LogInfo("Core orchestration completed successfully.", SourceName);
                logger?.LogInfo("Addin services orchestration completed successfully.", SourceName);
            }
            catch (Exception ex)
            {
                logger?.LogCritical("Service orchestration failed!", ex, SourceName);
            }
        }


        public static T Get<T>()
        {
            // تحسين: التحقق خارج الـ lock أولاً للسرعة
            if (_isInitialized && _provider != null)
                return _provider.GetRequiredService<T>();

            lock (_lock)
            {
                if (!_isInitialized)
                {
                    Initialize(Globals.ThisAddIn.Application);
                }
                return _provider.GetRequiredService<T>();
            }
        }
        /// <summary>
        /// إغلاق كافة الخدمات وتحرير الموارد وجمع القمامة لضمان خروج نظيف من إكسل.
        /// </summary>
        public static void Shutdown()
        {
            lock (_lock)
            {
                if (_provider == null) return;

                var logger = SafeGet<ILoggerService>();
                logger?.LogInfo("Initiating system shutdown...", SourceName);

                try
                {
                    SafeGet<INetworkMonitor>()?.Stop();
                }
                catch { }

                // تدمير حاوية الخدمات يستدعي Dispose() لكافة الخدمات بما فيها ComCleanupService
                if (_provider is IDisposable d) d.Dispose();

                _provider = null;
                _isInitialized = false;

                // إجراء نهائي لضمان تحرير كافة كائنات COM وإغلاق عملية Excel.exe
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
        }

        private static void RegisterByConvention(IServiceCollection services, Assembly assembly, string[] namespaces)
        {
            try
            {
                var types = assembly.GetTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition)
                    .Where(t => namespaces.Any(ns => t.Namespace != null && t.Namespace.StartsWith(ns, StringComparison.Ordinal)));

                foreach (var impl in types)
                {
                    var iface = impl.GetInterfaces().FirstOrDefault(i => i.Name == "I" + impl.Name);
                    if (iface != null && !services.Any(s => s.ServiceType == iface))
                    {
                        services.AddSingleton(iface, impl);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Convention registration error: " + ex.Message);
            }
        }

        private static T SafeGet<T>() where T : class
        {
            try { return _provider?.GetService<T>(); } catch { return null; }
        }
    }

    public sealed class AddinServicesHost : IAddinServices
    {
        public bool IsInitialized => AddinServices.IsInitialized;
        public IServiceProvider Provider => AddinServices.Provider;
        public T Get<T>() => AddinServices.Get<T>();
        public void Shutdown() => AddinServices.Shutdown();
    }
}