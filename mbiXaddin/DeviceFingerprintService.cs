/* ========================================================================================================
 * FILE: DeviceFingerprintService.cs (Infrastructure.Security)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY:
 *   - Generate a stable, privacy-safe device fingerprint for licensing.
 *   - Uses Windows MachineGuid (best stable identifier on Windows) + minimal fallback signals.
 *   - SHA256 hash + short user-friendly token (20 chars).
 *
 * DESIGN NOTES:
 *   - No sensitive raw values are logged (no MachineGuid / username / full device id).
 *   - Thread-safe caching (compute once per process).
 *   - Registry access tries 64-bit then 32-bit view (Excel may run 32-bit).
 * ======================================================================================================== */

using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Security
{
    // ==============================================================================
    // SECTION 1: INTERFACE (per your rule)
    // ==============================================================================
    public interface IDeviceFingerprintService
    {
        string GetDeviceID();
    }

    // ==============================================================================
    // SECTION 2: IMPLEMENTATION
    // ==============================================================================
    public sealed class DeviceFingerprintService : IDeviceFingerprintService
    {
        private const string SourceName = "Security";
        private const int FingerprintLength = 20;

        private readonly ILoggerService _logger;

        private readonly object _sync = new object();
        private string _cachedId; // computed once per process

        public DeviceFingerprintService(ILoggerService logger)
        {
            _logger = logger; // optional
        }

        public string GetDeviceID()
        {
            // Fast path
            if (!string.IsNullOrEmpty(_cachedId))
                return _cachedId;

            lock (_sync)
            {
                if (!string.IsNullOrEmpty(_cachedId))
                    return _cachedId;

                try
                {
                    _logger?.LogDebug("Generating device fingerprint...", SourceName);

                    string raw = BuildRawFingerprint();

                    // Hash for privacy + consistency
                    string hex = Sha256Hex(raw).ToUpperInvariant();

                    _cachedId = (hex.Length >= FingerprintLength)
                        ? hex.Substring(0, FingerprintLength)
                        : hex;

                    _logger?.LogInfo($"Device fingerprint generated: {Mask(_cachedId)}", SourceName);
                    return _cachedId;
                }
                catch (Exception ex)
                {
                    // Safe fallback (never crash startup)
                    _logger?.LogError("Device fingerprint generation failed.", ex, SourceName);
                    _cachedId = "ERR_ID_GEN_FAILED";
                    return _cachedId;
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // RAW SIGNALS (keep minimal + stable)
        // ------------------------------------------------------------------------------------------------
        private static string BuildRawFingerprint()
        {
            // Prefer MachineGuid (stable per Windows installation)
            string machineGuid = TryGetMachineGuid();

            // Keep fallbacks minimal; avoid Environment.UserName (changes often and is sensitive)
            string machineName = Safe(Environment.MachineName);
            string os = Safe(Environment.OSVersion?.VersionString);

            // If MachineGuid exists, it's enough + add machine name to reduce collisions on edge cases.
            // If not, fall back to machine name + OS string.
            if (!string.IsNullOrWhiteSpace(machineGuid))
                return $"{machineGuid}|{machineName}";

            return $"{machineName}|{os}";
        }

        private static string TryGetMachineGuid()
        {
            const string regPath = @"SOFTWARE\Microsoft\Cryptography";
            const string regKey = "MachineGuid";

            // Try 64-bit view first, then 32-bit view.
            string guid = TryReadRegistryString(RegistryView.Registry64, regPath, regKey);
            if (!string.IsNullOrWhiteSpace(guid)) return guid;

            guid = TryReadRegistryString(RegistryView.Registry32, regPath, regKey);
            if (!string.IsNullOrWhiteSpace(guid)) return guid;

            return null;
        }

        private static string TryReadRegistryString(RegistryView view, string subPath, string valueName)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (var subKey = baseKey.OpenSubKey(subPath, writable: false))
                {
                    var val = subKey?.GetValue(valueName);
                    return val?.ToString();
                }
            }
            catch
            {
                return null;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // CRYPTO / UTILS
        // ------------------------------------------------------------------------------------------------
        private static string Sha256Hex(string input)
        {
            if (input == null) input = string.Empty;

            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                    sb.Append(bytes[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static string Safe(string s) => string.IsNullOrWhiteSpace(s) ? "NA" : s.Trim();

        private static string Mask(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return "n/a";
            if (id.Length <= 6) return "***";
            return $"{id.Substring(0, 3)}***{id.Substring(id.Length - 3)}";
        }
    }
}
