/* ========================================================================================================
 * FILE: AddinServices.cs (Core.Bootstrap)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. Composition Root: المكان المركزي والوحيد لتجميع كافة أجزاء النظام.
 * 2. Dependency Injection: إدارة دورة حياة الكائنات (Singletons) لضمان كفاءة الذاكرة.
 * 3. Convention over Configuration: تسجيل تلقائي للخدمات لتسريع عملية التطوير.
 * 4. Orchestrated Startup: تشغيل الخدمات الأساسية بترتيب منطقي يمنع الانهيار (Crash-proof).
 * ======================================================================================================== */

using System;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Excel = Microsoft.Office.Interop.Excel;

using mbiXaddin.Core;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Caching;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Core.Bootstrap
{
    // =====================================================================================
    // SECTION 1: INTERFACE
    // =====================================================================================
    public interface IAddinServices
    {
        bool IsInitialized { get; }
        T Get<T>();
        object Get(Type serviceType);
        IServiceProvider Provider { get; }
        void Shutdown();
    }

    // =====================================================================================
    // SECTION 2: STATIC COMPOSITION ROOT
    // =====================================================================================
    public static class AddinServices
    {
        private const string SourceName = "AddinServices";
        private static readonly object _initLock = new object();
        private static volatile bool _isInitialized;
        private static IServiceProvider _provider;

        public static bool IsInitialized => _isInitialized && _provider != null;
        public static IServiceProvider Provider => _provider;

        /// <summary>
        /// المحرك الرئيسي لبناء الخدمات. يتم استدعاؤه مرة واحدة عند تشغيل إكسل.
        /// </summary>
        public static void Initialize(Excel.Application excelApp)
        {
            if (_isInitialized) return;

            lock (_initLock)
            {
                if (_isInitialized) return;

                var services = new ServiceCollection();

                // ----------------------------------------------------------------------
                // 1) تسجيل خدمات الحالة والأمن (The Brain)
                // ----------------------------------------------------------------------
                services.AddSingleton<IAddinState, AddinStateService>();
                services.AddSingleton<ISecurityContext, SecurityContextService>();

                // ----------------------------------------------------------------------
                // 2) تسجيل خدمات البنية التحتية (Infrastructure)
                // ----------------------------------------------------------------------
                services.AddSingleton<ILoggerService, LoggerService>();
                services.AddSingleton<IStorageService, StorageService>();
                services.AddSingleton<ICacheService, CacheService>();
                services.AddSingleton<IHttpClientService, HttpClientService>();
                services.AddSingleton<INetworkMonitor, NetworkMonitor>();
                services.AddSingleton<IDeviceFingerprintService, DeviceFingerprintService>();
                services.AddSingleton<ILicenseService, LicenseService>();

                // تسجيل الـ StatusBar مع حقن كائن إكسل تلقائياً
                // تسجيل الـ StatusBarService بشكل صريح لقطع الشك باليقين وحل خطأ Constructor
                services.AddSingleton<IStatusBarService>(sp =>
                {
                    // جلب حالة الأداة من الحاوية
                    var state = sp.GetRequiredService<IAddinState>();

                    // إنشاء الخدمة يدوياً بتمرير إكسل والحالة
                    return new StatusBarService(excelApp, state);
                });

                // ----------------------------------------------------------------------
                // 3) التسجيل التلقائي لبقية الخدمات حسب الاصطلاح (Auto-Registration)
                // ----------------------------------------------------------------------
                RegisterByConvention(services, typeof(AddinServices).Assembly, new[]
                {
                    "mbiXaddin.Infrastructure",
                    "mbiXaddin.Features",
                    "mbiXaddin.UI.Commands"
                });

                // بناء الحاوية (بدون التحقق من النطاق لسرعة البدء في VSTO)
                _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = false });
                _isInitialized = true;

                // ----------------------------------------------------------------------
                // 4) تسلسل التشغيل المنسق (Startup Orchestration)
                // ----------------------------------------------------------------------
                PerformPostBuildInit();
            }
        }

        private static void PerformPostBuildInit()
        {
            var logger = SafeGet<ILoggerService>();

            try
            {
                // أ. تهيئة التخزين (إنشاء المجلدات)
                var storage = SafeGet<IStorageService>();
                storage?.Initialize();

                // ب. ربط اللوجر بمحرك الحالة ونواة الأمن
                AddinState.Initialize(logger);
                SecurityContext.Initialize(logger);

                // ج. تشغيل مراقب الشبكة
                var network = SafeGet<INetworkMonitor>();
                network?.Start();

                logger?.LogInfo("All core services orchestrated successfully.", SourceName);
            }
            catch (Exception ex)
            {
                logger?.LogCritical("Post-build initialization failed!", ex, SourceName);
            }
        }

        // --- الوصول للخدمات ---
        public static T Get<T>() => _provider == null ? throw new InvalidOperationException("AddinServices not initialized.") : _provider.GetRequiredService<T>();
        public static object Get(Type type) => _provider == null ? throw new InvalidOperationException("AddinServices not initialized.") : _provider.GetRequiredService(type);

        public static void Shutdown()
        {
            lock (_initLock)
            {
                var logger = SafeGet<ILoggerService>();
                try { SafeGet<INetworkMonitor>()?.Stop(); } catch { }

                if (_provider is IDisposable disposable) disposable.Dispose();

                _provider = null;
                _isInitialized = false;
                logger?.LogInfo("System shutdown completed.", SourceName);
            }
        }

        // =====================================================================================
        // HELPERS (CONVENTION ENGINE)
        // =====================================================================================

        private static void RegisterByConvention(IServiceCollection services, Assembly assembly, string[] prefixes)
        {
            try
            {
                var types = assembly.GetTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition)
                    .Where(t => prefixes.Any(p => t.Namespace != null && t.Namespace.StartsWith(p, StringComparison.Ordinal)));

                foreach (var impl in types)
                {
                    var ifaceName = "I" + impl.Name;
                    var iface = impl.GetInterfaces().FirstOrDefault(i => string.Equals(i.Name, ifaceName, StringComparison.Ordinal));

                    if (iface != null && services.All(sd => sd.ServiceType != iface))
                    {
                        services.AddSingleton(iface, impl);
                    }
                }
            }
            catch { /* Ignore Reflection issues during startup */ }
        }

        private static T SafeGet<T>() where T : class
        {
            try { return _provider?.GetService<T>(); } catch { return null; }
        }
    }

    // غلاف الكائن لسهولة الحقن (Instance Wrapper)
    public sealed class AddinServicesHost : IAddinServices
    {
        public bool IsInitialized => AddinServices.IsInitialized;
        public IServiceProvider Provider => AddinServices.Provider;
        public T Get<T>() => AddinServices.Get<T>();
        public object Get(Type type) => AddinServices.Get(type);
        public void Shutdown() => AddinServices.Shutdown();
    }
}