// ملف جديد: ActionRouter.cs

using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Services;
using System;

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
                    ExecuteDownload(key, DownloadMode.Cached);
                    break;

                case "STREAM":
                    ExecuteDownload(key, DownloadMode.Stream);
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
                    System.Windows.Forms.MessageBox.Show(
                        $"No action configured for '{actionName}'.\n" +
                        $"Set the 'onAction' column in Google Sheet.\n\n" +
                        $"Available: Download, Stream, ExportService",
                        "Unknown Action",
                        System.Windows.Forms.MessageBoxButtons.OK,
                        System.Windows.Forms.MessageBoxIcon.Information);
                    break;
            }
        }

        private static async void ExecuteDownload(string key, DownloadMode mode)
        {
            try
            {
                var engine = AddinServices.Get<DownloadEngine>();
                var result = await engine.DownloadAndOpenAsync(key, mode);
                if (!result.Success)
                    System.Windows.Forms.MessageBox.Show(
                        $"Download failed:\n{result.ErrorMessage}",
                        "Download", System.Windows.Forms.MessageBoxButtons.OK,
                        System.Windows.Forms.MessageBoxIcon.Warning);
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
                System.Windows.Forms.MessageBox.Show(
                    $"Export failed:\n{ex.Message}",
                    "Export Error", System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Error);
            }
        }
    }
}