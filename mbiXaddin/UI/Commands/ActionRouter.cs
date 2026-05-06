using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.UI;
using System;
using System.Threading.Tasks;

namespace mbiXaddin.UI.Commands
{
    /// <summary>
    /// Central router — maps action names to service calls.
    /// Add new engines here without touching Ribbon code.
    ///
    /// READINESS GATE:
    ///   Every Execute call is gated by IsSystemReady().
    ///   If the add-in's boot pipeline isn't complete, the call is silently
    ///   ignored. This is defense-in-depth — buttons are also visually disabled
    ///   in mbiXRibbon.ApplyStateToControls.
    /// </summary>
    public static class ActionRouter
    {
        private const string SourceName = "ActionRouter";

        public static void Execute(string actionName, string key)
        {
            // ── Readiness Gate (centralized for ALL callers) ──
            // كل caller (Ribbon clicks, Sheet-driven menus, future shortcuts)
            // محمي تلقائياً بدون تكرار الفحص في كل مكان.
            if (!IsSystemReady())
            {
                AddinServices.Get<ILoggerService>()?.LogDebug(
                    $"Action '{actionName}' ignored — system not ready.", SourceName);
                return;
            }

            switch ((actionName ?? "").ToUpperInvariant())
            {
                case "DOWNLOAD":
                case "DOWNLOADSERVICE":
                    _ = ExecuteDownloadAsync(key, DownloadMode.Cached);
                    break;

                case "STREAM":
                    _ = ExecuteDownloadAsync(key, DownloadMode.Stream);
                    break;

                case "EXPORTSERVICE":
                case "EXPORT":
                    _ = ExecuteExportAsync(key);
                    break;

                // ── أضف محركات جديدة هنا ──
                // case "COSTENGINE":
                //     ExecuteCostEngine(key);
                //     break;
                //
                // case "PRINTSERVICE":
                //     ExecutePrint(key);
                //     break;

                default:
                    DialogHelper.ShowWarning(
                        $"No action configured for '{actionName}'.\n\n" +
                        "Please set the 'onAction' column in the Google Sheet.\n\n" +
                        "Available actions: Download, Stream, Export",
                        "Unknown Action");
                    break;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Readiness Check
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// True when the add-in is fully booted and ready for data actions.
        /// Single source of truth for "are we ready?" — used by all Router callers.
        /// Returns false if AddinServices isn't initialized yet (very early startup).
        /// </summary>
        private static bool IsSystemReady()
        {
            try
            {
                if (!AddinServices.IsInitialized) return false;
                var state = AddinServices.Get<IAddinState>();
                return state?.Snapshot.SystemBootState == BootStatus.Ready;
            }
            catch
            {
                // إذا الـ DI container أو الـ state نفسه لم يكونا جاهزين بعد
                // → النظام بالتأكيد غير جاهز
                return false;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Download / Stream
        // ═══════════════════════════════════════════════════════════

        private static async Task ExecuteDownloadAsync(string key, DownloadMode mode)
        {
            try
            {
                var engine = AddinServices.Get<DownloadEngine>();
                var result = await engine.DownloadAndOpenAsync(key, mode);
                if (!result.Success)
                    DialogHelper.ShowError(
                        $"The file could not be downloaded.\n\n" +
                        $"Details: {result.ErrorMessage}",
                        "Download Failed");
            }
            catch (Exception ex)
            {
                AddinServices.Get<ILoggerService>()?.LogError($"Download failed: {key}", ex, SourceName);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Export
        // ═══════════════════════════════════════════════════════════

        private static async Task ExecuteExportAsync(string key)
        {
            try
            {
                var export = AddinServices.Get<ExportService>();
                if (export == null)
                {
                    DialogHelper.ShowError(
                        "Export service is not available. Please restart Excel.",
                        "Export Failed");
                    return;
                }

                // Parse "entityKey|viewKey" format from RibbonContentBuilder
                int sep = key?.IndexOf('|') ?? -1;
                if (sep > 0)
                {
                    string entityKey = key.Substring(0, sep);
                    string viewKey = key.Substring(sep + 1);
                    await export.SafeRenderToSheetAsync(
                        entityKey, viewKey: viewKey, includeLinked: true)
                        .ConfigureAwait(true);
                }
                else
                {
                    await export.SafeRenderToSheetAsync(key, includeLinked: true).ConfigureAwait(true);
                }
            }
            catch (Exception ex)
            {
                AddinServices.Get<ILoggerService>()?.LogWarning(
                    $"Export failed for '{key}': {ex.Message}", SourceName);
                DialogHelper.ShowError(
                    $"Failed to export '{key}' to Excel.\n\n" +
                    $"Details: {ex.Message}",
                    "Export Failed");
            }
        }
    }
}