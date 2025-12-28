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
    public interface IAddinServices
    {
        bool IsInitialized { get; }
        T Get<T>();
        IServiceProvider Provider { get; }
        void Shutdown();
    }

    public static class AddinServices
    {
        private const string SourceName = "Services";
        private static readonly object _lock = new object();
        private static volatile bool _isInitialized;
        private static IServiceProvider _provider;

        public static bool IsInitialized => _isInitialized && _provider != null;
        public static IServiceProvider Provider => _provider;

        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));
            if (_isInitialized) return;

            lock (_lock)
            {
                if (_isInitialized) return;

                var services = new ServiceCollection();

                // 1. Core State & Security (إصلاح: استخدام النسخة غير الاستاتيكية)
                services.AddSingleton<IAddinState, AddinStateService>();
                services.AddSingleton<ISecurityContext, SecurityContextService>();

                // 2. Base Infrastructure
                services.AddSingleton<ILoggerService, LoggerService>();
                services.AddSingleton<IStorageService, StorageService>();
                services.AddSingleton<ICacheService, CacheService>();
                services.AddSingleton<INetworkMonitor, NetworkMonitor>();
                services.AddSingleton<IDeviceFingerprintService, DeviceFingerprintService>();
                services.AddSingleton<ILicenseService, LicenseService>();

                // 3. UI Services
                services.AddSingleton<IStatusBarService>(sp =>
                    new StatusBarService(
                        excelApp,
                        sp.GetRequiredService<IAddinState>(),
                        sp.GetRequiredService<ILoggerService>() // إضافة هذا المعامل
                    ));                // 4. Auto-Registration (التسجيل التلقائي للميزات)
                RegisterByConvention(services, typeof(AddinServices).Assembly, new[]
                {
                    "mbiXaddin.Infrastructure",
                    "mbiXaddin.Features"
                });

                _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = false });
                _isInitialized = true;

                PerformOrchestration();
            }
        }

        private static void PerformOrchestration()
        {
            var logger = SafeGet<ILoggerService>();

            try
            {
                // تهيئة التخزين أولاً
                var storage = SafeGet<IStorageService>();
                storage?.Initialize();

                // تم إزالة الأسطر الاستاتيكية القديمة (AddinState.Initialize) 
                // لأن المحرك الآن يعمل بالكامل عبر الـ DI والـ Singleton.

                // بدء مراقبة الشبكة
                var network = SafeGet<INetworkMonitor>();
                network?.Start();

                logger?.LogInfo("Core orchestration completed successfully.", SourceName);
            }
            catch (Exception ex)
            {
                logger?.LogCritical("Service orchestration failed!", ex, SourceName);
            }
        }

        public static T Get<T>() => _provider == null
            ? throw new InvalidOperationException("AddinServices not initialized.")
            : _provider.GetRequiredService<T>();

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

                // هذا السطر سيقوم باستدعاء Dispose() على كافة الخدمات المسجلة (Logger, Network, Storage...)
                if (_provider is IDisposable d) d.Dispose();

                _provider = null;
                _isInitialized = false;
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
                    // البحث عن واجهة تبدأ بحرف I وتنتهي بنفس اسم الكلاس
                    var iface = impl.GetInterfaces().FirstOrDefault(i => i.Name == "I" + impl.Name);
                    if (iface != null && !services.Any(s => s.ServiceType == iface))
                    {
                        services.AddSingleton(iface, impl);
                    }
                }
            }
            catch (Exception ex)
            {
                // بدلاً من الصمت، يمكننا الكتابة للـ Debug على الأقل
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