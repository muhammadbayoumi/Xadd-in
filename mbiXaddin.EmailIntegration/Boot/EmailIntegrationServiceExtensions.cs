using System;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Infrastructure;
using mbiXaddin.EmailIntegration.Services;
using mbiXaddin.EmailIntegration.Storage;

namespace mbiXaddin.EmailIntegration.Boot
{
    /// <summary>
    /// Minimal host integration hooks for the EmailIntegration module. Keeps the add-in's
    /// composition root free of module-internal registration details.
    /// </summary>
    public static class EmailIntegrationServiceExtensions
    {
        public static IServiceCollection AddEmailIntegration(this IServiceCollection services)
        {
            services.AddSingleton<EmailIntegrationSettings>();
            services.AddSingleton<IPathResolver, EmailIntegrationPathResolver>();
            services.AddSingleton<IDeviceInfoService, EmailIntegrationDeviceInfoService>();
            services.AddSingleton<IEnvironmentInfo, EnvironmentInfo>();
            services.AddSingleton<IEmailStorageService, SqliteEmailStorage>();
            services.AddSingleton<IEmailIntegrationTelemetryService, EmailIntegrationTelemetryService>();
            services.AddSingleton<IEmailIntegrationLogger, EmailIntegrationLogger>();
            services.AddSingleton<IEmailIntegrationService, EmailIntegrationService>();
            return services;
        }

        public static void StartEmailIntegration(this IServiceProvider provider)
        {
            var emailIntegration = provider.GetService<IEmailIntegrationService>();
            if (emailIntegration == null)
            {
                provider.GetService<IEmailIntegrationLogger>()?
                    .LogWarning("EmailIntegration service unavailable.", "Services");
                return;
            }
            emailIntegration.Start();
        }

        public static void StopEmailIntegration(this IServiceProvider provider)
        {
            try { provider.GetService<IEmailIntegrationService>()?.Stop(); }
            catch (Exception ex)
            {
                // Stopping the email-integration module during shutdown is best-effort.
                // Use Trace because the logger may already be disposed.
                Trace.WriteLine($"[EmailIntegrationServiceExtensions] Failed to stop email integration: {ex}");
            }
        }
    }
}
