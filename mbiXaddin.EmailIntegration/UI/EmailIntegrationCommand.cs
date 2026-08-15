using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Office.Tools.Ribbon;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Worker;

namespace mbiXaddin.EmailIntegration.UI
{
    /// <summary>
    /// Developer-only command that runs the EmailIntegration harvest cycle on demand.
    /// Lives inside the EmailIntegration module folder so the host ribbon stays free of
    /// feature-specific harvest logic.
    /// </summary>
    public interface IEmailIntegrationCommand : IDisposable
    {
        Task ExecuteAsync();
    }

    public sealed class EmailIntegrationCommand : IEmailIntegrationCommand
    {
        private const string SourceName = "EmailIntegrationCommand";

        private readonly RibbonButton _btn;
        private readonly IEmailIntegrationWorkerLauncher _launcher;
        private readonly IEmailIntegrationLogger _logger;

        /// <summary>
        /// Creates the command, safely resolving the EmailIntegration worker launcher from the host provider.
        /// </summary>
        public static IEmailIntegrationCommand Create(RibbonButton button, IServiceProvider provider, IEmailIntegrationLogger logger)
        {
            IEmailIntegrationWorkerLauncher launcher = null;
            try { launcher = provider?.GetService(typeof(IEmailIntegrationWorkerLauncher)) as IEmailIntegrationWorkerLauncher; }
            catch (Exception ex)
            {
                logger?.LogDebug($"EmailIntegration worker launcher not available: {ex.Message}", SourceName);
            }
            return new EmailIntegrationCommand(button, launcher, logger);
        }

        private EmailIntegrationCommand(
            RibbonButton button,
            IEmailIntegrationWorkerLauncher launcher,
            IEmailIntegrationLogger logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _launcher = launcher;
            _logger = logger;
        }

        public async Task ExecuteAsync()
        {
            if (_launcher == null)
            {
                _logger?.LogWarning("EmailIntegration worker launcher is not available.", SourceName);
                MessageBox.Show("EmailIntegration worker launcher is not available.", "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                // Do not use ConfigureAwait(false) here: the continuation must run on the Excel/UI
                // thread so the result dialog is shown with correct COM/UI thread affinity.
                var result = await _launcher.LaunchAsync();
                ShowResultDialog(result);
            }
            catch (Exception ex)
            {
                _logger?.LogError("EmailIntegration launch failed.", ex, SourceName);
                MessageBox.Show($"Harvest failed: {ex.Message}", "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowResultDialog(WorkerResult result)
        {
            if (result == null)
            {
                MessageBox.Show("Harvest did not return a result.", "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            switch (result.Status)
            {
                case "Succeeded":
                    _logger?.LogInfo($"EmailIntegration harvest completed: {result.Records} record(s).", SourceName);
                    MessageBox.Show(
                        $"EmailIntegration harvest completed.\nRecords collected: {result.Records}",
                        "Email Integration",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    break;
                case "TimedOut":
                    _logger?.LogWarning("EmailIntegration harvest timed out.", SourceName);
                    MessageBox.Show(
                        "EmailIntegration harvest timed out.",
                        "Email Integration",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    break;
                default:
                    _logger?.LogError($"EmailIntegration harvest failed: {result.Error}", null, SourceName);
                    MessageBox.Show(
                        $"Harvest failed: {result.Error}",
                        "Email Integration",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    break;
            }
        }

        public void Dispose()
        {
            _launcher?.Dispose();
        }
    }
}
