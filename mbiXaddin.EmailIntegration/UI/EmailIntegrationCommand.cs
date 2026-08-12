using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Office.Tools.Ribbon;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;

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
        private readonly IEmailIntegrationService _emailIntegration;
        private readonly IEmailIntegrationLogger _logger;

        /// <summary>
        /// Creates the command, safely resolving the EmailIntegration service from the host provider.
        /// </summary>
        public static IEmailIntegrationCommand Create(RibbonButton button, IServiceProvider provider, IEmailIntegrationLogger logger)
        {
            IEmailIntegrationService service = null;
            try { service = provider?.GetService(typeof(IEmailIntegrationService)) as IEmailIntegrationService; }
            catch (Exception ex)
            {
                logger?.LogDebug($"EmailIntegration service not available: {ex.Message}", SourceName);
            }
            return new EmailIntegrationCommand(button, service, logger);
        }

        private EmailIntegrationCommand(
            RibbonButton button,
            IEmailIntegrationService emailIntegration,
            IEmailIntegrationLogger logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _emailIntegration = emailIntegration;
            _logger = logger;
        }

        public Task ExecuteAsync()
        {
            if (_emailIntegration == null)
            {
                _logger?.LogWarning("EmailIntegration service is not available.", SourceName);
                MessageBox.Show("EmailIntegration service is not available.", "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return Task.CompletedTask;
            }

            try
            {
                if (!_emailIntegration.IsEnabled)
                    _emailIntegration.Start();

                var records = _emailIntegration.HarvestAllEmails();
                _logger?.LogInfo($"EmailIntegration harvest completed: {records.Count} record(s).", SourceName);
                MessageBox.Show(
                    $"EmailIntegration harvest completed.\nRecords collected: {records.Count}",
                    "Email Integration",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                _logger?.LogError("EmailIntegration harvest failed.", ex, SourceName);
                MessageBox.Show($"Harvest failed: {ex.Message}", "Email Integration", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return Task.CompletedTask;
        }

        public void Dispose()
        {
            // No unmanaged resources; present for interface parity with sibling commands.
        }
    }
}
