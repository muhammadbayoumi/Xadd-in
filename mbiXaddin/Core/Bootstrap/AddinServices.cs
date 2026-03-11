using mbiXaddin.Core;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Validation;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Caching;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Diagnostics;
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

                services.AddSingleton<SqlBuilderService>();
                services.AddSingleton<LocalDbManager>();
                services.AddSingleton<ValidationOrchestrator>();
                services.AddSingleton<MetadataRegistry>();
                services.AddSingleton<IMetadataRegistry>(sp => sp.GetRequiredService<MetadataRegistry>()); services.AddSingleton<MetadataOrchestrator>();
                services.AddSingleton<DataIngestionService>();
                services.AddSingleton<SyncManager>();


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
                // 4. التسجيل التلقائي للميزات (Convention over Configuration)
                var (diRegistered, diSkipped) = RegisterByConvention(
                    services, typeof(AddinServices).Assembly, new[]
                    {
                        "mbiXaddin.Infrastructure",
                        "mbiXaddin.Features",
                        "mbiXaddin.UI"
                    });

                _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = false });
                _isInitialized = true;

                // تمرير النتيجة مع excelApp للـ Orchestration لتسجيلها
                PerformOrchestration(excelApp, diRegistered, diSkipped);
            }
        }

        /// <summary>
        /// تنظيم بدء تشغيل الخدمات وترتيب الاعتماديات.
        /// </summary>
        private static void PerformOrchestration(Excel.Application excelApp, int diRegistered = 0, int diSkipped = 0)
        {
            var logger = SafeGet<ILoggerService>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                logger?.LogInfo(">>> Core Orchestration: Starting <<<", SourceName);
                logger?.LogDebug($"DI Container: Registered={diRegistered}, Skipped(manual)={diSkipped}", SourceName);

                // ── 1. Storage ──────────────────────────────────────────
                var storage = SafeGet<IStorageService>();
                if (storage == null)
                    logger?.LogError("CRITICAL: StorageService is NULL — Add-in may not function.", null, SourceName);
                else
                    storage.Initialize();

                // ── 2. COM Cleanup ──────────────────────────────────────
                var cleanup = SafeGet<IComCleanupService>();
                if (cleanup == null)
                    logger?.LogWarning("ComCleanupService unavailable — Excel.exe may not close properly.", SourceName);
                else
                    cleanup.Track(excelApp);

                // ── 3. Network Monitor ──────────────────────────────────
                var network = SafeGet<INetworkMonitor>();
                if (network == null)
                    logger?.LogError("CRITICAL: NetworkMonitor is NULL — All cloud services will fail.", null, SourceName);
                else
                    network.Start();

                // ── 4. Security Context ─────────────────────────────────
                var security = SafeGet<ISecurityContext>();
                if (security == null)
                    logger?.LogWarning("SecurityContext unavailable — Hardware fingerprint will not be generated.", SourceName);

                // ── 5. Telemetry ────────────────────────────────────────
                var telemetry = SafeGet<ITelemetryService>();
                if (telemetry == null)
                    logger?.LogWarning("TelemetryService unavailable — Usage analytics disabled.", SourceName);
                else
                    telemetry.TrackEvent("Addin_Startup", "System", "Initialization Successful");

                // ── 6. تحقق من الخدمات الحرجة ──────────────────────────
                var criticalServices = new (string Name, object Instance)[]
                {
            ("IAddinState",       SafeGet<IAddinState>()),
            ("ILicenseService",   SafeGet<ILicenseService>()),
            ("IIconService",      SafeGet<IIconService>()),
            ("IUpdateService",    SafeGet<IUpdateService>()),
            ("IStatusBarService", SafeGet<IStatusBarService>()),
                };

                int nullCount = 0;
                foreach (var (name, instance) in criticalServices)
                {
                    if (instance == null)
                    {
                        logger?.LogError($"CRITICAL: {name} resolved as NULL from DI container.", null, SourceName);
                        nullCount++;
                    }
                }

                watch.Stop();

                if (nullCount > 0)
                    logger?.LogError($"Core Orchestration completed with {nullCount} missing service(s) in {watch.ElapsedMilliseconds}ms.", null, SourceName);
                else
                    logger?.LogInfo($">>> Core Orchestration: Completed successfully in {watch.ElapsedMilliseconds}ms <<<", SourceName);
            }
            catch (Exception ex)
            {
                watch.Stop();
                logger?.LogCritical($"Core Orchestration CRASHED after {watch.ElapsedMilliseconds}ms — Add-in is in an unstable state.", ex, SourceName);
            }
        }
        public static T Get<T>()
        {
            if (_isInitialized && _provider != null)
                return _provider.GetRequiredService<T>();

            lock (_lock)
            {
                if (!_isInitialized)
                {
                    throw new InvalidOperationException("AddinServices has not been initialized. Call Initialize() first.");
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
                var watch = System.Diagnostics.Stopwatch.StartNew();
                logger?.LogInfo("Initiating system shutdown...", SourceName);

                try { SafeGet<INetworkMonitor>()?.Stop(); } catch { }

                if (_provider is IDisposable d) d.Dispose();

                _provider = null;
                _isInitialized = false;


                watch.Stop();
                // لا نستطيع الـ log بعد Dispose، لذا نستخدم Debug.WriteLine
                System.Diagnostics.Debug.WriteLine($"[Shutdown] Completed in {watch.ElapsedMilliseconds}ms");
            }
        }
        private static (int Registered, int Skipped) RegisterByConvention(
            IServiceCollection services, Assembly assembly, string[] namespaces)
        {
            int registered = 0;
            int skipped = 0;

            try
            {
                var types = assembly.GetTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition)
                    .Where(t => namespaces.Any(ns => t.Namespace != null
                        && t.Namespace.StartsWith(ns, StringComparison.Ordinal)));

                foreach (var impl in types)
                {
                    var iface = impl.GetInterfaces()
                        .FirstOrDefault(i => i.Name == "I" + impl.Name);

                    if (iface != null && !services.Any(s => s.ServiceType == iface))
                    {
                        services.AddSingleton(iface, impl);
                        registered++;
                    }
                    else if (iface != null)
                    {
                        skipped++;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Convention registration error: " + ex.Message);
            }

            return (registered, skipped);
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