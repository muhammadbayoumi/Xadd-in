using mbiXaddin.Core;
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

        public TelemetryClient(IHttpClientService http, IDeviceFingerprintService device,
            IAddinState state, ILoggerService logger)
        {
            _http = http;
            _device = device;
            _state = state;
            _logger = logger;
        }

        /// <summary>True only when the add-in has confirmed connectivity.</summary>
        public bool IsOnline => _state?.Snapshot?.IsOnline == true;

        /// <summary>Anonymous, stable device identifier (hardware fingerprint hash).</summary>
        public string DeviceId => _device?.GetDeviceID();

        /// <summary>Current license tier as a string, or "Unknown".</summary>
        public string Tier => _state?.Snapshot?.User?.Tier.ToString() ?? "Unknown";

        /// <summary>
        /// Fire-and-forget POST of a payload object. No-ops when offline. Never propagates an
        /// exception to the caller — failures are logged.
        /// </summary>
        public void Post(object payload, string failContext)
        {
            if (!IsOnline) return;
            Task.Run(async () =>
            {
                try
                {
                    await _http.PostAsync(_endpointUrl, JsonConvert.SerializeObject(payload)).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"{failContext}: {ex.Message}", Src);
                }
            });
        }
    }
}
