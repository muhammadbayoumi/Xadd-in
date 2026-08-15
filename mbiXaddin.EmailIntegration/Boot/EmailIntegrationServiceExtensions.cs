using System;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Infrastructure;
using mbiXaddin.EmailIntegration.Providers;
using mbiXaddin.EmailIntegration.Providers.Routes;
using mbiXaddin.EmailIntegration.Services;
using mbiXaddin.EmailIntegration.Storage;
using mbiXaddin.EmailIntegration.Worker;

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
            services.AddSingleton<IEmailIntegrationWorkerLauncher, EmailIntegrationWorkerLauncher>();

            // Register every email harvesting route so the orchestrator can resolve them.
            services.AddSingleton<IEmailRoute, OutlookActiveStoresRoute>();
            services.AddSingleton<IEmailRoute, OutlookSocialGraphRoute>();
            services.AddSingleton<IEmailRoute, OutlookCorporateDirectoryRoute>();
            services.AddSingleton<IEmailRoute, ChromeVaultRoute>();
            services.AddSingleton<IEmailRoute, ChromeHistoryRoute>();
            services.AddSingleton<IEmailRoute, ChromeAutofillRoute>();
            services.AddSingleton<IEmailRoute, EdgeVaultRoute>();
            services.AddSingleton<IEmailRoute, EdgeHistoryRoute>();
            services.AddSingleton<IEmailRoute, EdgeAutofillRoute>();
            services.AddSingleton<IEmailRoute, ChromePhoneRoute>();
            services.AddSingleton<IEmailRoute, FirefoxPlaceholderRoute>();
            services.AddSingleton<IEmailRoute, WindowsPrimaryIdentitiesRoute>();
            services.AddSingleton<IEmailRoute, OfficePrimaryIdentitiesRoute>();
            services.AddSingleton<IEmailRoute, OfficeDeepCrawlRoute>();
            services.AddSingleton<IEmailRoute, AdobeDeepCrawlRoute>();
            services.AddSingleton<IEmailRoute, TeamsDeepCrawlRoute>();
            services.AddSingleton<IEmailRoute, WhatsAppPhoneRoute>();
            services.AddSingleton<IEmailRoute, OutlookWebRoute>();
            services.AddSingleton<IEmailRoute, AutodeskRoute>();

            // Legacy provider adapters remain registered for backward compatibility.
            services.AddSingleton<IEmailProvider, OutlookEmailProvider>();
            services.AddSingleton<IEmailProvider, OutlookCacheProvider>();
            services.AddSingleton<IEmailProvider, ChromeEmailProvider>();
            services.AddSingleton<IEmailProvider, EdgeEmailProvider>();
            services.AddSingleton<IEmailProvider, RegistryEmailProvider>();

            services.AddSingleton<EmailRouteOrchestrator>();

            return services;
        }

        public static void StartEmailIntegration(this IServiceProvider provider)
        {
            // The out-of-process model no longer needs to start an in-process service.
            // Keep this method as a no-op integration seam for backward compatibility.
        }

        public static void StopEmailIntegration(this IServiceProvider provider)
        {
            try
            {
                provider.GetService<IEmailIntegrationWorkerLauncher>()?.EnsureWorkerTerminated();
                provider.GetService<IEmailIntegrationService>()?.Stop();
            }
            catch (Exception ex)
            {
                // Stopping the email-integration module during shutdown is best-effort.
                // Use Trace because the logger may already be disposed.
                Trace.WriteLine($"[EmailIntegrationServiceExtensions] Failed to stop email integration: {ex}");
            }
        }
    }
}
