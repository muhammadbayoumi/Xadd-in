using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using Newtonsoft.Json;
using System;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Telemetry
{
    /// <summary>
    /// Shared transport for all telemetry channels (DRY). Owns the online gate, the device id, the
    /// endpoint, JSON serialization, and fire-and-forget POST with swallow-and-log error handling.
    /// Each channel builds its own payload and calls <see cref="Post"/>.
    /// </summary>
    internal sealed class TelemetryClient
    {
        private const string Src = "Telemetry";

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        private readonly IAddinState _state;
        private readonly ILoggerService _logger;
        private readonly string _endpointUrl = Endpoints.LicenseApiUri.AbsoluteUri;
        private readonly TelemetryOutbox _outbox;

        public TelemetryClient(IHttpClientService http, IDeviceFingerprintService device,
            IAddinState state, ILoggerService logger, LocalDbManager db)
        {
            _http = http;
            _device = device;
            _state = state;
            _logger = logger;
            _outbox = new TelemetryOutbox(db, http, state, logger, _endpointUrl);
        }

        /// <summary>True only when the add-in has confirmed connectivity.</summary>
        public bool IsOnline => _state?.Snapshot?.IsOnline == true;

        /// <summary>Anonymous, stable device identifier (hardware fingerprint hash).</summary>
        public string DeviceId => _device?.GetDeviceID();

        /// <summary>Current license tier as a string, or "Unknown".</summary>
        public string Tier => _state?.Snapshot?.User?.Tier.ToString() ?? "Unknown";

        /// <summary>Recent log lines (breadcrumb trail) for attaching to an error report.</summary>
        public string Breadcrumbs => _logger?.GetBreadcrumbs() ?? string.Empty;

        /// <summary>
        /// Fire-and-forget POST of a payload object. No-ops when offline. Never propagates an
        /// exception to the caller. The send OUTCOME is logged so it is verifiable:
        ///   - success           → Debug ("... sent OK (HTTP n)")
        ///   - server rejection  → Warning (non-2xx; PostAsync returns Fail, it does NOT throw)
        ///   - transport failure → Warning (exception)
        /// </summary>
        public void Post(object payload, string label)
        {
            if (!IsOnline) return;
            Task.Run(async () =>
            {
                try
                {
                    var resp = await _http.PostAsync(_endpointUrl, JsonConvert.SerializeObject(payload))
                        .ConfigureAwait(false);

                    if (resp != null && resp.Success)
                        _logger?.LogDebug($"{label}: sent OK (HTTP {resp.StatusCode}).", Src);
                    else
                        _logger?.LogWarning(
                            $"{label}: server rejected the report (HTTP {resp?.StatusCode}): {resp?.ErrorMessage}",
                            Src);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"{label}: send failed: {ex.Message}", Src);
                }
            });
        }

        /// <summary>
        /// Durable send (step 2): persists the payload to the SQLite outbox first, then drains it in
        /// the background. Used by the error channel so a report survives offline/crash and is sent
        /// on a later run. The send outcome is logged per row by the outbox.
        /// </summary>
        public void PostDurable(object payload)
        {
            if (payload == null) return;
            _outbox.Enqueue(JsonConvert.SerializeObject(payload));
        }

        /// <summary>Kicks a background drain of the outbox (e.g. when connectivity returns).</summary>
        public void FlushOutbox() => _outbox.TriggerDrain();
    }
}
