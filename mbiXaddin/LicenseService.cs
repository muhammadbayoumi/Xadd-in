/* ========================================================================================================
 * FILE: LicenseService.cs (Infrastructure.Security)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY:
 *   - Central authority for license validation and user identity.
 *   - NO Marketing Telemetry.
 *   - Sends ONLY a simple server log payload:
 *       username, machine, hwid, last-known tier/status, addin version, origin (user/background)
 *   - Updates SecurityContext on successful handshake.
 *
 * NOTES:
 *   - StatusBar is optional. If passed, UI will appear only during UserAction (per AddinState/StatusBarService).
 *   - Uses IHttpClientService for POST + streaming progress (scope optional).
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Security;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Security
{
    // ====================================================================================================
    // SECTION 1: INTERFACE (per your rule)
    // ====================================================================================================
    public interface ILicenseService
    {
        UserProfile GetCurrentUser();
        Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false);
    }

    // ====================================================================================================
    // SECTION 2: IMPLEMENTATION
    // ====================================================================================================
    public sealed class LicenseService : ILicenseService
    {
        private const string SourceName = "License";

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        private readonly ILoggerService _logger;
        private readonly IStatusBarService _statusBar; // optional

        private readonly SemaphoreSlim _checkGate = new SemaphoreSlim(1, 1);

        private bool _hasCheckedOnce;
        private UserProfile _currentUser;

        public LicenseService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            ILoggerService logger,
            IStatusBarService statusBar = null)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _device = device ?? throw new ArgumentNullException(nameof(device));
            _logger = logger;
            _statusBar = statusBar;

            // Secure default (locked / guest)
            _currentUser = new UserProfile
            {
                RegisteredName = "Guest User",
                Tier = LicenseTier.Free,
                RegionCode = "GLOBAL",
                Status = LicenseStatus.None
            };
        }

        public UserProfile GetCurrentUser() => _currentUser;

        // ================================================================================================
        // MAIN API
        // ================================================================================================
        public async Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false)
        {
            // Fast path: cached profile
            if (!forceRefresh && _hasCheckedOnce)
            {
                _logger?.LogDebug("Using cached user profile.", SourceName);
                return _currentUser;
            }

            await _checkGate.WaitAsync().ConfigureAwait(false);
            try
            {
                // Re-check after acquiring gate (avoid duplicate calls)
                if (!forceRefresh && _hasCheckedOnce)
                {
                    _logger?.LogDebug("Using cached user profile (after gate).", SourceName);
                    return _currentUser;
                }

                using (var scope = BeginScopeSafe("Security"))
                {
                    try
                    {
                        scope.Update("Gathering device identity...");

                        var hwid = _device.GetDeviceID();
                        var request = BuildHandshakeRequest(hwid);

                        string payload = JsonConvert.SerializeObject(request);

                        scope.Update("Contacting license server...");
                        _logger?.LogDebug($"Handshake started (hwid={Mask(hwid)} origin={request.Origin}).", SourceName);

                        var response = await _http.PostAsync(
                                Endpoints.LicenseApiUri.AbsoluteUri,
                                payload,
                                scope)
                            .ConfigureAwait(false);

                        if (!response.Success)
                        {
                            _logger?.LogWarning($"License server unreachable: {response.ErrorMessage}", SourceName);
                            // keep last known state (guest or previous)
                            return _currentUser;
                        }

                        scope.Update("Finalizing account tier...");

                        var newProfile = ParseResponse(response.Data, hwid);

                        // Atomic state update
                        _currentUser = newProfile;
                        _hasCheckedOnce = true;

                        // Sync the gatekeeper (if you have it)
                        SecurityContext.SetUserContext(_currentUser);

                        _logger?.LogInfo(
                            $"License sync OK. Tier={_currentUser.Tier} Status={_currentUser.Status} User={_currentUser.RegisteredName}",
                            SourceName);

                        if (forceRefresh)
                            scope.Complete("Identity Verified Successfully.");

                        return _currentUser;
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("Critical failure during license handshake.", ex, SourceName);
                        return _currentUser;
                    }
                }
            }
            finally
            {
                _checkGate.Release();
            }
        }

        // ================================================================================================
        // REQUEST PAYLOAD (simple server log only)
        // ================================================================================================
        private static LicenseHandshakeRequest BuildHandshakeRequest(string hwid)
        {
            var tool = string.IsNullOrWhiteSpace(Identity.ToolName) ? "mbiXaddin" : Identity.ToolName;
            var ver = string.IsNullOrWhiteSpace(Identity.Version) ? "0.0.0" : Identity.Version;

            return new LicenseHandshakeRequest
            {
                HardwareID = hwid,
                MachineName = Environment.MachineName,
                UserName = Environment.UserName,
                AddinName = tool,
                AddinVersion = ver,
                Origin = AddinState.IsUserAction ? "user" : "background",
                ClientTimeUtc = DateTime.UtcNow
            };
        }

        private sealed class LicenseHandshakeRequest
        {
            // Keep keys explicit and stable for server logs
            [JsonProperty("hwid")]
            public string HardwareID { get; set; }

            [JsonProperty("machine")]
            public string MachineName { get; set; }

            [JsonProperty("username")]
            public string UserName { get; set; }

            [JsonProperty("addin_name")]
            public string AddinName { get; set; }

            [JsonProperty("addin_version")]
            public string AddinVersion { get; set; }

            // "user" or "background"
            [JsonProperty("origin")]
            public string Origin { get; set; }

            [JsonProperty("client_time_utc")]
            public DateTime ClientTimeUtc { get; set; }
        }

        // ================================================================================================
        // PARSING & MAPPING
        // ================================================================================================
        private UserProfile ParseResponse(string json, string hwid)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(json))
                    throw new InvalidOperationException("Empty server response.");

                var obj = JObject.Parse(json);

                var profile = new UserProfile
                {
                    HardwareID = hwid,
                    RegisteredName = obj["user"]?.ToString() ?? "Unknown User",
                    RegionCode = obj["region"]?.ToString() ?? "GLOBAL",
                    Email = obj["email"]?.ToString()
                };

                // Plan / Tier
                var planStr = obj["plan"]?.ToString();
                if (Enum.TryParse(planStr, true, out LicenseTier tier))
                    profile.Tier = tier;
                else
                    profile.Tier = LicenseTier.Free;

                // Status (server may send: success/active/expired/suspended)
                var statusStr = obj["status"]?.ToString()?.Trim().ToLowerInvariant();

                if (statusStr == "success" || statusStr == "active")
                    profile.Status = LicenseStatus.Active;
                else if (statusStr == "suspended")
                    profile.Status = LicenseStatus.Suspended;
                else if (statusStr == "expired")
                    profile.Status = LicenseStatus.Expired;
                else
                    profile.Status = LicenseStatus.None;

                // Expiry date (best-effort)
                if (DateTime.TryParse(obj["expiry"]?.ToString(), out var expiry))
                    profile.ExpiryDate = expiry;

                return profile;
            }
            catch (Exception ex)
            {
                _logger?.LogError("Server response parsing failed (malformed JSON?).", ex, SourceName);
                throw;
            }
        }

        // ================================================================================================
        // STATUSBAR SCOPE SAFE
        // ================================================================================================
        private IStatusScope BeginScopeSafe(string name)
        {
            try
            {
                if (_statusBar == null) return NoopScope.Instance;
                return _statusBar.BeginScope(name) ?? NoopScope.Instance;
            }
            catch
            {
                return NoopScope.Instance;
            }
        }

        private sealed class NoopScope : IStatusScope
        {
            public static readonly NoopScope Instance = new NoopScope();
            private NoopScope() { }
            public void Update(string message) { }
            public void ReportProgress(int percent, string message = null) { }
            public void Complete(string successMessage = null) { }
            public void Dispose() { }
        }

        private static string Mask(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "n/a";
            if (s.Length <= 6) return "***";
            return s.Substring(0, 3) + "***" + s.Substring(s.Length - 3);
        }
    }
}
