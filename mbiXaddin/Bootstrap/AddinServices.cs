// AddinServices.cs — DI composition root: registers every service in the container and exposes
// typed resolution (Get<T> / SafeGet<T>) used across the add-in.

using mbiXaddin.Core;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Network;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Bootstrap.EmailIntegration;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Services;
using mbiXaddin.EmailIntegration.Storage;
using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Notifications;
using mbiXaddin.Infrastructure.Assets;
using mbiXaddin.Infrastructure.Notifications;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.UI.Commands;
using mbiXaddin.UI.TaskPane;
using mbiXaddin.Infrastructure.Update;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Diagnostics;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Bootstrap
{
    /// <summary>
    /// The central Dependency-Injection composition root for the add-in. Lives OUTSIDE the Core
    /// namespace (mbiXaddin.Bootstrap, a sibling of Core/Infrastructure/UI) precisely because it
    /// wires UI + Infrastructure + Excel COM together — keeping the "Core is pure" invariant true.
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
        /// Builds the service container and initializes the core components.
        /// </summary>
        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));
            if (_isInitialized) return;

            // Capture the Office version + build once here (UI thread, Excel available) for error
            // telemetry. Build distinguishes 2016/2019/2021/365 (all report Version "16.0"), and the
            // extra dot keeps Sheets from parsing it as a number (so the ".0" is no longer dropped).
            try { RuntimeInfo.OfficeVersion = excelApp.Version + "." + excelApp.Build; }
            catch { /* intentional: Application.Version/Build can throw mid-teardown — keep "Unknown" */ }

            lock (_lock)
            {
                if (_isInitialized) return;

                var services = new ServiceCollection();
                services.AddSingleton(excelApp);

                // 1. State management and security
                services.AddSingleton<IAddinState, AddinStateService>();
                services.AddSingleton<ISecurityContext, SecurityContextService>();

                // 2. Core infrastructure
                services.AddSingleton<ILoggerService, LoggerService>();
                // The single gateway for user-facing notices. Registered next to the logger because it
                // is the same kind of dependency: anything may post to it, and it must exist before the
                // services that do.
                services.AddSingleton<INotificationCenter, NotificationCenter>();
                // Managed data assets — fetched and version-tracked like icons, own manifest and folder.
                services.AddSingleton<IAssetService, AssetService>();
                services.AddSingleton<IStorageService, StorageService>();
                // ODC: neutral connectivity source of truth shared by HttpClientService (writer)
                // and NetworkMonitor (observer) — registered first to avoid a resolution cycle.
                services.AddSingleton<ConnectivityLedger>();
                services.AddSingleton<IHttpClientService, HttpClientService>();
                // The same HttpClientService singleton, viewed through the narrow Core-owned fetch interface
                // so Core (LicensePlanCatalog) never depends on the Infrastructure HTTP stack.
                services.AddSingleton<IRemoteTextFetcher>(sp => (IRemoteTextFetcher)sp.GetRequiredService<IHttpClientService>());
                services.AddSingleton<INetworkMonitor, NetworkMonitor>();

                services.AddSingleton<IIconService, IconService>();

                services.AddSingleton<IDeviceFingerprintService, DeviceFingerprintService>();
                services.AddSingleton<ILicenseService, LicenseService>();
                services.AddSingleton<IUpdateService, UpdateService>();

                services.AddSingleton<SqlBuilderService>();
                services.AddSingleton<LocalDbManager>();
                services.AddSingleton<ValidationOrchestrator>();
                services.AddSingleton<IMetadataRegistry, MetadataRegistry>();
                services.AddSingleton<MetadataOrchestrator>();
                services.AddSingleton<DataIngestionService>();
                services.AddSingleton<SyncManager>();

                services.AddSingleton<ITaskPaneManager, TaskPaneManager>();
                services.AddSingleton<ExportEngine>();
                services.AddSingleton<DownloadEngine>();
                services.AddSingleton<IActionRouter, ActionRouter>();

                // EmailIntegration module (self-contained; only these host adapters cross the boundary).
                services.AddSingleton<EmailIntegrationSettings>();
                services.AddSingleton<IPathResolver, EmailIntegrationPathResolver>();
                services.AddSingleton<IDeviceInfoService, EmailIntegrationDeviceInfoAdapter>();
                services.AddSingleton<IEnvironmentInfo, EnvironmentInfo>();
                services.AddSingleton<IEmailStorageService, SqliteEmailStorage>();
                services.AddSingleton<IEmailIntegrationLogger>(sp =>
                    new EmailIntegrationTelemetryLogger(
                        new EmailIntegrationLoggerAdapter(sp.GetRequiredService<ILoggerService>()),
                        sp.GetRequiredService<ITelemetryService>(),
                        sp.GetRequiredService<EmailIntegrationSettings>()));
                services.AddSingleton<IEmailIntegrationService, EmailIntegrationService>();

                services.AddSingleton<ITelemetryService, TelemetryService>();

                // 3. User-interface services (StatusBar)
                services.AddSingleton<IStatusBarService>(sp =>
                    new StatusBarService(
                        excelApp,
                        sp.GetRequiredService<IAddinState>(),
                        sp.GetRequiredService<ILoggerService>()
                    ));

                _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = false });
                _isInitialized = true;
            }

            // ─── Orchestration completely outside the lock ───
            // excelApp is a local variable from the parameter — safe without needing an intermediate static field.
            // If any service hangs here, the lock is released and other threads can reach Get<T>()
            PerformOrchestration(excelApp);
        }

        /// <summary>
        /// Orchestrates service startup and dependency ordering.
        /// </summary>
        private static void PerformOrchestration(Excel.Application excelApp)
        {
            var logger = SafeGet<ILoggerService>();
            var watch = Stopwatch.StartNew();
            try
            {
                logger?.LogInfo(">>> Core Orchestration: Starting <<<", SourceName);

                // ── 1. Paths + Storage ────────────────────────────────────
                // Paths.Initialize() creates the folders and classifies failures (critical/optional).
                // StorageService receives the result and focuses solely on permission checks — no duplication.
                var pathsResult = Paths.Initialize();

                var storage = SafeGet<IStorageService>();
                if (storage == null)
                    logger?.LogError("CRITICAL: StorageService is NULL — Add-in may not function.", null, SourceName);
                else
                    storage.Initialize(pathsResult);

                // ── 2. Network Monitor ──────────────────────────────────
                var network = SafeGet<INetworkMonitor>();
                if (network == null)
                    logger?.LogError("CRITICAL: NetworkMonitor is NULL — All cloud services will fail.", null, SourceName);
                else
                    network.Start();

                // ── 3. Security Context ─────────────────────────────────
                var security = SafeGet<ISecurityContext>();
                if (security == null)
                    logger?.LogWarning("SecurityContext unavailable — Hardware fingerprint will not be generated.", SourceName);

                // ── 3b. Warm the hardware fingerprint OFF the UI thread (1-A) ──
                // DeviceFingerprintService.GetDeviceID() runs WMI queries (Win32_BaseBoard/Processor)
                // that can take seconds on some machines. Pre-compute it on a background thread so every
                // consumer — license check, telemetry, shutdown — hits the cache. Failures fall back
                // internally.
                //
                // THIS PREWARM IS NOT A GUARANTEE, and the comment here used to claim it was. It is a
                // head start in a race: for years the very next telemetry call built its payload — with
                // `hwid = DeviceId` in it — as an ARGUMENT, which C# evaluates on THIS thread before the
                // callee is even entered. So the UI thread either ran WMI itself or blocked on the
                // fingerprint's lock waiting for this task, on every launch on every machine.
                //
                // Two changes make the guarantee real, and both are enforced by TelemetryPayloadThreadTests:
                // TelemetryClient.Post now takes a payload FACTORY evaluated on the sending thread, and
                // the durable crash path reads DeviceIdIfKnown, which never runs WMI at all.
                var fingerprint = SafeGet<IDeviceFingerprintService>();
                if (fingerprint != null)
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        try { fingerprint.GetDeviceID(); }
                        catch (Exception ex) { logger?.LogDebug($"Fingerprint prewarm skipped: {ex.Message}", SourceName); }
                    });

                // ── 4. Telemetry ────────────────────────────────────────
                var telemetry = SafeGet<ITelemetryService>();
                if (telemetry == null)
                    logger?.LogWarning("TelemetryService unavailable — Usage analytics disabled.", SourceName);
                else
                    telemetry.TrackEvent("Addin_Startup", "System", "Initialization Successful");

                // ── 4b. EmailIntegration module ───────────────────────────
                var emailIntegration = SafeGet<IEmailIntegrationService>();
                if (emailIntegration == null)
                    logger?.LogWarning("EmailIntegration service unavailable.", SourceName);
                else
                    emailIntegration.Start();

                // ── 5. Critical-service verification ────────────────────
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
        /// Shuts down all services, releases resources, and collects garbage to ensure a clean exit from Excel.
        /// </summary>
        public static void Shutdown()
        {
            lock (_lock)
            {
                if (_provider == null) return;

                var logger = SafeGet<ILoggerService>();
                var watch = Stopwatch.StartNew();
                logger?.LogInfo("Initiating system shutdown...", SourceName);

                try { SafeGet<INetworkMonitor>()?.Stop(); }
                catch { /* intentional: stopping the network monitor during shutdown is best-effort */ }

                try { SafeGet<IEmailIntegrationService>()?.Stop(); }
                catch { /* intentional: stopping the email-integration module during shutdown is best-effort */ }

                if (_provider is IDisposable d) d.Dispose();

                _provider = null;
                _isInitialized = false;

                watch.Stop();
                // We cannot log after Dispose, so we use Debug.WriteLine
                Debug.WriteLine($"[Shutdown] Completed in {watch.ElapsedMilliseconds}ms");
            }
        }

        private static T SafeGet<T>() where T : class
        {
            try { return _provider?.GetService<T>(); } catch { return null; }
        }
    }

}