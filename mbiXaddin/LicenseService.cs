using System;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using Newtonsoft.Json;

namespace mbiXaddin.Infrastructure.Security
{
    public interface ILicenseService
    {
        UserProfile GetCurrentUser();
        Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false);
    }

    public sealed class LicenseService : ILicenseService
    {
        private const string SourceName = "License";

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        private readonly ILoggerService _logger;
        private readonly IStatusBarService _statusBar;
        private readonly IAddinState _state;
        private readonly ISecurityContext _security;

        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private bool _isInitialized;
        private UserProfile _currentUser = new UserProfile();

        public LicenseService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            ILoggerService logger,
            IAddinState state,
            ISecurityContext security,
            IStatusBarService statusBar)
        {
            _http = http;
            _device = device;
            _logger = logger;
            _state = state;
            _security = security;
            _statusBar = statusBar;
        }

        public UserProfile GetCurrentUser() => _currentUser;

        public async Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false)
        {
            if (!forceRefresh && _isInitialized) return _currentUser;

            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!forceRefresh && _isInitialized) return _currentUser;

                // Logical Check: If offline and user clicked 'Refresh', don't waste time
                if (forceRefresh && _state.Snapshot.Connectivity.Status == ConnectivityStatus.Offline)
                {
                    _logger?.LogWarning("Manual license refresh skipped: Network is offline.");
                    return _currentUser;
                }

                using (var scope = BeginScopeSafe("Verifying License"))
                {
                    try
                    {
                        scope?.Update("Generating device signature...");
                        var hwid = _device.GetDeviceID();

                        scope?.Update("Connecting to licensing server...");
                        var request = new
                        {
                            action = "verify_license",
                            hwid = hwid,
                            machine = Environment.MachineName,
                            user = Environment.UserName,
                            product = Identity.TechnicalName,
                            version = Identity.Version,
                            timestamp = DateTime.UtcNow
                        };

                        var response = await _http.PostAsync(Endpoints.LicenseApiUri.AbsoluteUri,
                            JsonConvert.SerializeObject(request), scope).ConfigureAwait(false);

                        if (!response.Success)
                        {
                            HandleApiFailure(response.ErrorMessage, response.StatusCode);
                            return _currentUser;
                        }

                        scope?.Update("Syncing profile details...");
                        var dto = JsonConvert.DeserializeObject<LicenseResponseDto>(response.Data);
                        var newProfile = MapDto(dto, hwid);

                        ApplyNewProfile(newProfile, response.StatusCode);
                        _isInitialized = true;

                        if (forceRefresh) scope?.Complete("Sync Successful");
                        return _currentUser;
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("License pipeline crashed", ex);
                        HandleApiFailure(ex.Message);
                        return _currentUser;
                    }
                }
            }
            finally { _gate.Release(); }
        }

        private void ApplyNewProfile(UserProfile profile, int code)
        {
            _currentUser = profile;

            // 1. Update Security Kernel (Permissions)
            _security.SetUserContext(profile);

            // 2. Update Central State
            _state.SetLicense(profile, LicenseCheckState.Ok(code));

            _logger?.LogInfo($"License Updated: {profile.Tier} | Status: {profile.Status}");
        }

        private void HandleApiFailure(string error, int code = 0)
        {
            // Note: We don't set global connectivity to Offline here 
            // because the Internet might be fine but the License Server is down.
            _state.SetLicense(_currentUser, LicenseCheckState.Fail(error, code));
            _logger?.LogWarning($"License verification failed: {error} (Code: {code})");
        }

        private UserProfile MapDto(LicenseResponseDto dto, string hwid)
        {
            var p = new UserProfile
            {
                HardwareID = hwid,
                RegisteredName = dto.User ?? "Guest",
                RegionCode = dto.Region ?? "GLOBAL",
                Tier = dto.Plan,
                ExpiryDate = dto.Expiry
            };

            string s = dto.Status?.ToLower();
            p.Status = (s == "active" || s == "success") ? LicenseStatus.Active :
                       (s == "expired") ? LicenseStatus.Expired :
                       (s == "suspended") ? LicenseStatus.Suspended : LicenseStatus.None;
            return p;
        }

        private IStatusScope BeginScopeSafe(string name)
        {
            // Show status bar only if user triggered the action OR system is ready for UI
            if (_state.Snapshot.Origin != AddinOrigin.UserAction) return null;
            return _statusBar?.BeginScope(name);
        }

        private sealed class LicenseResponseDto
        {
            [JsonProperty("user")] public string User { get; set; }
            [JsonProperty("plan")] public LicenseTier Plan { get; set; }
            [JsonProperty("status")] public string Status { get; set; }
            [JsonProperty("region")] public string Region { get; set; }
            [JsonProperty("expiry")] public DateTime? Expiry { get; set; }
        }
    }
}