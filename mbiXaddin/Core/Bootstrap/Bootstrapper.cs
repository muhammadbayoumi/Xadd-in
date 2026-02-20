using System;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Telemetry;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Core.Bootstrap
{
    /// <summary>
    /// الواجهة لضمان التعرف على النوع في المشاريع الأخرى
    /// </summary>
    public interface IBootstrapper
    {
        void Initialize(Excel.Application excelApp);
        void Shutdown();
    }

    public sealed class Bootstrapper : IBootstrapper
    {
        private const string SourceName = "Bootstrapper";
        private readonly IAddinServices _services;
        private CancellationTokenSource _cts;
        private int _isRunning = 0;

        // استخدام السياق المباشر بدلاً من TaskScheduler لحل مشكلة التعليق
        private SynchronizationContext _uiContext;

        public Bootstrapper(IAddinServices services)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
        }

        public void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            // التقاط سياق الواجهة بأمان في لحظة التشغيل
            _uiContext = SynchronizationContext.Current ?? new System.Windows.Forms.WindowsFormsSynchronizationContext();
            _cts = new CancellationTokenSource();

            try
            {
                // تهيئة الحاوية
                _services.Initialize(excelApp);

                var logger = _services.GetService<ILoggerService>();
                var state = _services.GetService<IAddinState>();
                var statusBar = _services.GetService<IStatusBarService>();

                logger?.LogInfo("Bootstrapper: Starting orchestration...", SourceName);

                state?.SetOrigin(AddinOrigin.Background);
                if (statusBar != null) statusBar.IsSilent = true;

                WireEvents();

                // تشغيل خط الأنابيب في الخلفية (غير معطل للواجهة)
                Task.Run(() => RunPipelineAsync(_cts.Token), _cts.Token)
                    .ContinueWith(t =>
                    {
                        // العودة لخيط الواجهة بأمان عبر الـ Post
                        _uiContext.Post(_ => FinalizeStartup(), null);
                    });

                logger?.LogDebug("Bootstrapper: Background pipeline dispatched.", SourceName);
            }
            catch (Exception ex)
            {
                var logger = _services.GetService<ILoggerService>();
                logger?.LogCritical("Critical failure during bootstrap", ex, SourceName);
            }
        }

        private async Task RunPipelineAsync(CancellationToken ct)
        {
            var logger = _services.GetService<ILoggerService>();
            try
            {
                // تشغيل المهام الثقيلة بالتوازي في الخلفية
                var tasks = new[]
                {
                    _services.GetService<INetworkMonitor>()?.RequestProbeAsync() ?? Task.CompletedTask,
                    _services.GetService<ILicenseService>()?.CheckLicenseAsync() ?? Task.CompletedTask,
                    _services.GetService<IUpdateService>()?.CheckForUpdatesAsync() ?? Task.CompletedTask,
                    _services.GetService<IIconService>()?.SyncIconsInBackgroundAsync() ?? Task.CompletedTask
                };

                await Task.WhenAll(tasks).ConfigureAwait(false);

                // إرسال تقرير الهوية في الخلفية (يمنع التهنيج)
                _services.GetService<ITelemetryService>()?.TrackIdentity();
            }
            catch (Exception ex)
            {
                logger?.LogError("Pipeline: Background tasks encountered an error", ex, SourceName);
            }
        }

        private void FinalizeStartup()
        {
            var statusBar = _services.GetService<IStatusBarService>();
            var state = _services.GetService<IAddinState>();

            if (statusBar != null)
            {
                statusBar.IsSilent = false;
                statusBar.Clear();
            }

            state?.SetBootStatus(BootStatus.Ready);
            _services.GetService<ILoggerService>()?.LogInfo("Add-in system is fully operational.");
        }

        private void WireEvents()
        {
            var network = _services.GetService<INetworkMonitor>();
            if (network != null) network.Reconnected += OnNetworkReconnected;
        }

        private void OnNetworkReconnected(NetworkSnapshot snap)
        {
            Task.Run(async () =>
            {
                try { await _services.GetService<ILicenseService>().CheckLicenseAsync(true); }
                catch { }
            });
        }

        public void Shutdown()
        {
            try
            {
                _cts?.Cancel();
                _services.Dispose();
            }
            catch { }
            finally { _isRunning = 0; }
        }
    }
}