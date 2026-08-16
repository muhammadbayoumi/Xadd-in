using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Office.Tools.Ribbon;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Presentation;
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
        private readonly ReentryGuard _guard = new ReentryGuard();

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
            if (!_guard.TryEnter())
            {
                _logger?.LogWarning("EmailIntegration harvest is already running; ignoring repeated click.", SourceName);
                MessageBox.Show("A harvest run is already in progress.", "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetButtonEnabled(false);

            try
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
            finally
            {
                _guard.Exit();
                SetButtonEnabled(true);
            }
        }

        private void SetButtonEnabled(bool enabled)
        {
            try
            {
                if (_btn is Control control)
                {
                    if (control.InvokeRequired)
                        control.Invoke(new Action(() => control.Enabled = enabled));
                    else
                        control.Enabled = enabled;
                    return;
                }

                var context = SynchronizationContext.Current;
                if (context != null)
                {
                    context.Post(_ =>
                    {
                        try { _btn.Enabled = enabled; }
                        catch (Exception inner)
                        {
                            _logger?.LogDebug($"Failed to set button enabled={enabled}: {inner.Message}", SourceName);
                        }
                    }, null);
                }
                else
                {
                    _btn.Enabled = enabled;
                }
            }
            catch (Exception ex)
            {
                // Marshalling or the button reference may be unavailable during shutdown.
                // The atomic guard remains the authoritative re-entry protection.
                _logger?.LogDebug($"Failed to marshal button enabled={enabled}: {ex.Message}", SourceName);
            }
        }

        private void ShowResultDialog(WorkerResult result)
        {
            var presentation = HarvestResultPresenter.Present(result);

            switch (presentation.Level)
            {
                case HarvestPresentationLevel.Info:
                    _logger?.LogInfo($"EmailIntegration harvest completed: {result?.Records ?? 0} record(s).", SourceName);
                    MessageBox.Show(presentation.Message, "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    break;
                case HarvestPresentationLevel.Warning:
                    _logger?.LogWarning(presentation.Message, SourceName);
                    MessageBox.Show(presentation.Message, "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;
                default:
                    _logger?.LogError(presentation.Message, null, SourceName);
                    MessageBox.Show(presentation.Message, "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    break;
            }
        }

        public void Dispose()
        {
            _launcher?.Dispose();
        }
    }
}
