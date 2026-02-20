using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Office.Interop.Excel;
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
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Core.Bootstrap
{
    /// <summary>
    /// واجهة حاوية الخدمات لضمان قابليتها للاختبار (Testability).
    /// </summary>
    public interface IAddinServices : IDisposable
    {
        bool IsInitialized { get; }
        T GetService<T>() where T : class;
        void Initialize(Excel.Application excelApp);
    }

    /// <summary>
    /// المسؤول عن إدارة حقن الاعتماديات (DI). 
    /// تم تجريده من أي منطق تنفيذي لمنع "التهنيج".
    /// </summary>
    public sealed class AddinServices : IAddinServices
    {
        private ServiceProvider _provider;
        private readonly object _lock = new object();
        private bool _isInitialized;

        public bool IsInitialized => _isInitialized;

        /// <summary>
        /// يقوم ببناء شجرة الاعتماديات فقط. لا يشغل أي مهمة ثقيلة.
        /// </summary>
        public void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));

            lock (_lock)
            {
                if (_isInitialized) return;

                var services = new ServiceCollection();

                // 1. تسجيل كائن إكسيل الرئيسي
                services.AddSingleton(excelApp);

                // 2. البنية التحتية (Infrastructure) - تسجيل صريح لسرعة الأداء
                services.AddSingleton<ILoggerService, LoggerService>();
                services.AddSingleton<IStorageService, StorageService>();
                services.AddSingleton<ICacheService, CacheService>();
                services.AddSingleton<IHttpClientService, HttpClientService>();
                services.AddSingleton<INetworkMonitor, NetworkMonitor>();

                // 3. الأمن والترخيص
                services.AddSingleton<IAddinState, AddinStateService>();
                services.AddSingleton<ISecurityContext, SecurityContextService>();
                services.AddSingleton<IDeviceFingerprintService, DeviceFingerprintService>();
                services.AddSingleton<ILicenseService, LicenseService>();
                services.AddSingleton<IIdentityIntelligence, IdentityIntelligence>();

                // 4. الخدمات والميزات
                services.AddSingleton<IIconService, IconService>();
                services.AddSingleton<IUpdateService, UpdateService>();
                services.AddSingleton<ITelemetryService, TelemetryService>();
                services.AddSingleton<IComCleanupService, ComCleanupService>();

                // 5. خدمات واجهة المستخدم (تعتمد على Factory لضمان تمرير excelApp)
                services.AddSingleton<IStatusBarService>(sp =>
                    new StatusBarService(
                        excelApp,
                        sp.GetRequiredService<IAddinState>(),
                        sp.GetRequiredService<ILoggerService>()));

                // بناء الحاوية
                _provider = services.BuildServiceProvider(new ServiceProviderOptions
                {
                    ValidateOnBuild = true,
                    ValidateScopes = true
                });

                _isInitialized = true;
            }
        }

        /// <summary>
        /// جلب خدمة من الحاوية.
        /// </summary>
        public T GetService<T>() where T : class
        {
            if (!_isInitialized)
                throw new InvalidOperationException("AddinServices has not been initialized. Call Initialize() first.");

            return _provider.GetService<T>();
        }

        public static T CreateInstance<T>(params object[] args)
        {
            return ActivatorUtilities.CreateInstance<T>(_instance._provider, args);
        }

        /// <summary>
        /// تنظيف كافة الخدمات وتحرير موارد COM.
        /// </summary>
        public void Dispose()
        {
            lock (_lock)
            {
                if (_provider != null)
                {
                    _provider.Dispose();
                    _provider = null;
                }
                _isInitialized = false;
            }
        }

        #region Static Accessor (Legacy Support)

        // ملاحظة: تم الإبقاء على الوصول الساكن مؤقتاً لتسهيل الانتقال، 
        // ولكن يُفضل استخدام الـ Instance عبر الـ Bootstrapper.

        private static readonly AddinServices _instance = new AddinServices();
        public static AddinServices Instance => _instance;

        public static T Get<T>() where T : class
        {
            if (!_instance._isInitialized || _instance._provider == null)
            {
                throw new InvalidOperationException("AddinServices: System not initialized. Check Bootstrapper logic.");
            }
            return _instance._provider.GetRequiredService<T>();
        }
        public static void Shutdown() => _instance.Dispose();

        #endregion
    }
}