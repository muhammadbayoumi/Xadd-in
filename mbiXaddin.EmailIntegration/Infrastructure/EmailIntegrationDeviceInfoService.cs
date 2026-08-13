using System;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Text;
using mbiXaddin.EmailIntegration.Contracts;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Self-contained device fingerprint for the EmailIntegration module.
    /// Produces the same hardware-derived value as the host's fingerprint service without
    /// depending on the host's DeviceFingerprintService.
    /// </summary>
    public sealed class EmailIntegrationDeviceInfoService : IDeviceInfoService
    {
        private const int FingerprintLength = 20;
        private readonly object _syncGate = new object();
        private volatile string _cachedId;

        public string GetDeviceId()
        {
            if (_cachedId != null) return _cachedId;

            lock (_syncGate)
            {
                if (_cachedId != null) return _cachedId;

                try
                {
                    string rawData = BuildImmutableRawData();
                    string fullHash = Sha256Hex(rawData).ToUpperInvariant();
                    _cachedId = fullHash.Substring(0, Math.Min(fullHash.Length, FingerprintLength));
                }
                catch (Exception ex)
                {
                    _cachedId = "FB-" + Environment.MachineName.GetHashCode().ToString("X");
                    Trace.WriteLine($"[EmailIntegrationDeviceInfoService] Failed to build hardware fingerprint: {ex}");
                }

                return _cachedId;
            }
        }

        private static string BuildImmutableRawData()
        {
            var components = new[]
            {
                GetWmiProperty("Win32_BaseBoard", "SerialNumber") ?? "NO_MB_SERIAL",
                GetWmiProperty("Win32_Processor", "ProcessorId") ?? "NO_CPU_ID"
            };
            return string.Join("::", components);
        }

        private static string GetWmiProperty(string table, string property)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher($"SELECT {property} FROM {table}"))
                {
                    foreach (var obj in searcher.Get())
                    {
                        var val = obj[property]?.ToString()?.Trim();
                        if (!string.IsNullOrEmpty(val)) return val;
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[EmailIntegrationDeviceInfoService] WMI query '{table}.{property}' failed: {ex}");
            }
            return null;
        }

        private static string Sha256Hex(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                return string.Concat(hash.Select(b => b.ToString("x2")));
            }
        }
    }
}
