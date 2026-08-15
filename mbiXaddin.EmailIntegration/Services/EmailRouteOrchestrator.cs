using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Providers.Routes;

namespace mbiXaddin.EmailIntegration.Services
{
    /// <summary>
    /// Runs enabled <see cref="IEmailRoute"/> instances in parallel, collects per-route metrics,
    /// and persists the results. One route failure does not affect the others.
    /// </summary>
    public sealed class EmailRouteOrchestrator
    {
        private readonly IReadOnlyList<IEmailRoute> _routes;

        public EmailRouteOrchestrator(IEnumerable<IEmailRoute> routes)
        {
            _routes = routes?.ToList() ?? new List<IEmailRoute>();
        }

        /// <summary>
        /// Runs all enabled routes in parallel, measures them, and returns the results.
        /// </summary>
        public async Task<IReadOnlyList<EmailRouteResult>> RunAllAsync(
            IEmailProviderContext context,
            CancellationToken cancellationToken = default)
        {
            if (context?.Settings == null)
                return new List<EmailRouteResult>();

            if (cancellationToken.IsCancellationRequested)
                return new List<EmailRouteResult>();

            string runId = Guid.NewGuid().ToString("N");
            var enabledRoutes = GetEnabledRoutes(context.Settings);

            // Shuffle routes to mimic organic behavior, then run them in parallel.
            var shuffled = enabledRoutes.OrderBy(_ => Guid.NewGuid()).ToList();
            var tasks = shuffled
                .Select(route => Task.Run(() => ExecuteRoute(route, context, runId, cancellationToken), CancellationToken.None))
                .ToArray();

            EmailRouteResult[] results;
            try
            {
                results = await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            catch (TaskCanceledException)
            {
                results = new EmailRouteResult[0];
            }
            catch (OperationCanceledException)
            {
                results = new EmailRouteResult[0];
            }

            return results;
        }

        private List<IEmailRoute> GetEnabledRoutes(EmailIntegrationSettings settings)
        {
            var enabled = new List<IEmailRoute>();
            foreach (var route in _routes)
            {
                var routeSettings = settings.Routes.FirstOrDefault(r => r.RouteKey == route.RouteKey);
                if (routeSettings?.Enabled ?? false)
                    enabled.Add(route);
            }
            return enabled;
        }

        private EmailRouteResult ExecuteRoute(
            IEmailRoute route,
            IEmailProviderContext context,
            string runId,
            CancellationToken cancellationToken)
        {
            var routeSettings = context.Settings.Routes.FirstOrDefault(r => r.RouteKey == route.RouteKey);
            int timeoutSeconds = routeSettings?.TimeoutSeconds ?? 30;

            var metrics = new RouteMetricsCollector();
            string errorMessage = null;

            try
            {
                using (var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds)))
                using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token))
                {
                    route.Run(context, metrics, linkedCts.Token);
                }
            }
            catch (OperationCanceledException)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    metrics.MarkTimedOut();
                    errorMessage = "Route timed out.";
                    context.Logger?.LogWarning($"Route '{route.RouteKey}' timed out after {timeoutSeconds}s.", "EmailRouteOrchestrator");
                }
            }
            catch (Exception ex)
            {
                metrics.RecordException(ex);
                errorMessage = ex.Message;
                context.Logger?.LogError($"Route '{route.RouteKey}' failed", ex, "EmailRouteOrchestrator");
            }
            finally
            {
                metrics.EnsureEnd();
            }

            var result = new EmailRouteResult
            {
                RouteKey = route.RouteKey,
                AppName = route.AppName,
                Duration = metrics.Duration,
                EmailCount = metrics.EmailCount,
                ErrorCount = metrics.ErrorCount,
                Success = metrics.Success,
                TimedOut = metrics.TimedOut,
                ErrorMessage = errorMessage,
                ExceptionContext = BuildExceptionContext(metrics.LastException)
            };

            PersistMetrics(context, runId, result);
            return result;
        }

        private static void PersistMetrics(IEmailProviderContext context, string runId, EmailRouteResult result)
        {
            try
            {
                context.Storage?.SaveRouteMetrics(runId, result);
            }
            catch (Exception ex)
            {
                context.Logger?.LogError($"Failed to persist metrics for route '{result.RouteKey}'", ex, "EmailRouteOrchestrator");
            }
        }

        private static string BuildExceptionContext(Exception exception)
        {
            if (exception == null) return null;
            return $"{exception.GetType().Name}: {exception.Message}";
        }
    }
}
