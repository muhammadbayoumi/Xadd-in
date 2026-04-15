// ملف جديد: ActionRouter.cs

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
    /// </summary>
    public static class ActionRouter
    {
        public static void Execute(string actionName, string key)
        {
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
                    ExecuteExport(key);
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
                        "Available actions: Download, Stream, ExportService",
                        "Unknown Action");
                    break;
            }
        }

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
                AddinServices.Get<ILoggerService>()?.LogError($"Download failed: {key}", ex);
            }
        }

        private static void ExecuteExport(string key)
        {
            try
            {
                var export = AddinServices.Get<ExportService>();

                // Parse "entityKey|viewKey" format from RibbonMenuBuilder
                int sep = key.IndexOf('|');
                if (sep > 0)
                {
                    string entityKey = key.Substring(0, sep);
                    string viewKey = key.Substring(sep + 1);
                    export.RenderToSheet(entityKey, viewKey: viewKey, includeLinked: true);
                }
                else
                {
                    export.RenderToSheet(key);
                }
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError(
                    $"Failed to export '{key}' to Excel.\n\n" +
                    $"Details: {ex.Message}",
                    "Export Failed");
            }
        }
    }
}