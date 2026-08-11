using System;
using System.Linq;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using System.Management; // Make sure to add the System.Management reference in the project
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.UI;
using System.Collections.Generic;

namespace mbiXaddin.Infrastructure.Security
{
    public interface IDeviceFingerprintService
    {
        string GetDeviceID();

        /// <summary>
        /// The fingerprint if already computed, otherwise null — never runs WMI and never blocks.
        /// On the interface because the callers that need it (the crash handler) hold the interface,
        /// and the whole point is that they cannot accidentally reach the blocking one.
        /// </summary>
        string CachedDeviceIdOrNull { get; }

        string GetMacAddress();
        string ComputeHash(string input);
    }

    public sealed class DeviceFingerprintService : IDeviceFingerprintService
    {
        private const string SourceName = "DeviceFingerprintService";
        private const int FingerprintLength = 20;

        private readonly ILoggerService _logger;
        private readonly IStatusBarService _statusBar;
        private readonly object _syncGate = new object();
        private volatile string _cachedId;

        public DeviceFingerprintService(ILoggerService logger, IStatusBarService statusBar)
        {
            _logger = logger;
            _statusBar = statusBar;
        }

        /// <summary>
        /// The fingerprint IF it has already been computed, otherwise null. Never runs WMI, never takes
        /// the lock, never blocks.
        ///
        /// <para>
        /// For callers that must not stall under any circumstances — above all the unhandled-exception
        /// handler, which runs on the UI thread while the add-in is already failing. Running two WMI
        /// queries there can turn a crash report into a hang, and a crash handler that hangs is worse
        /// than a crash report missing one field. In practice the startup prewarm has filled this long
        /// before any such call, so the field is populated in all but the first second of a session.
        /// </para>
        /// </summary>
        public string CachedDeviceIdOrNull => _cachedId;

        public string GetDeviceID()
        {
            if (_cachedId != null) return _cachedId;

            lock (_syncGate)
            {
                if (_cachedId != null) return _cachedId;

                try
                {
                    _statusBar?.SetMessage("Security", "Generating Permanent Hardware Identity...");

                    // Collect the hard data (Hard-Anchors)
                    string rawData = BuildImmutableRawData();

                    // Hashing using SHA256 — via the unified HashUtility
                    string fullHash = HashUtility.Sha256Hex(rawData).ToUpperInvariant();

                    // Truncate the length
                    _cachedId = fullHash.Substring(0, Math.Min(fullHash.Length, FingerprintLength));

                    _logger?.LogInfo($"Fingerprint generated successfully.", SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Critical error in hardware identification.", ex, SourceName);
                    // Fallback relies only on the machine name in catastrophic cases
                    _cachedId = "FB-" + Environment.MachineName.GetHashCode().ToString("X");
                }

                return _cachedId;
            }
        }

        private string BuildImmutableRawData()
        {
            var components = new List<string>();

            // 1. The Windows identifier (stable unless a new Windows copy is reinstalled)
            //components.Add(GetMachineGuid());

            // 2. The motherboard serial number (very stable - Motherboard Serial)
            components.Add(GetMotherboardSerialNumber());

            // 3. The processor identifier (Processor ID)
            components.Add(GetProcessorId());

            // 4. The hard disk serial number (OS Drive Serial)
            //components.Add(GetDiskSerialNumber());

            // 5. The physical MAC address (without requiring connectivity)
            //var macs = GetPhysicalMacAddresses();
            //if (macs.Any()) components.Add(string.Join("|", macs));

            // Merge all the data with a separator to guarantee no overlap
            return string.Join("::", components);
        }

        /// <summary>
        /// Retrieves the real MAC address of physical hardware only, and ignores the state (even if Offline)
        /// </summary>
        private List<string> GetPhysicalMacAddresses()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(nic =>
                        // We do not check the state (Up/Down) to ensure stability while offline
                        (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                         nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) &&
                        !nic.Description.ToLower().Contains("virtual") &&
                        !nic.Description.ToLower().Contains("vpn") &&
                        !nic.Description.ToLower().Contains("pseudo") &&
                        !nic.Description.ToLower().Contains("tap") &&
                        !nic.Description.ToLower().Contains("hyper-v"))
                    .Select(nic => nic.GetPhysicalAddress().ToString())
                    .Where(address => !string.IsNullOrEmpty(address) && address != "000000000000")
                    .OrderBy(address => address)
                    .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        private string GetMotherboardSerialNumber()
        {
            return GetWmiProperty("Win32_BaseBoard", "SerialNumber") ?? "NO_MB_SERIAL";
        }

        private string GetProcessorId()
        {
            return GetWmiProperty("Win32_Processor", "ProcessorId") ?? "NO_CPU_ID";
        }

        private string GetDiskSerialNumber()
        {
            // Retrieves the serial of the first hard disk (which usually contains Windows)
            return GetWmiProperty("Win32_DiskDrive", "SerialNumber") ?? "NO_DISK_SERIAL";
        }

        private string GetWmiProperty(string table, string property)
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
            catch { /* WMI Error */ }
            return null;
        }

        private string GetMachineGuid()
        {
            const string path = @"SOFTWARE\Microsoft\Cryptography";
            const string key = "MachineGuid";
            return TryReadRegistry(RegistryView.Registry64, path, key)
                ?? TryReadRegistry(RegistryView.Registry32, path, key)
                ?? "NO_GUID";
        }

        private string TryReadRegistry(RegistryView view, string path, string key)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (var subKey = baseKey.OpenSubKey(path, false))
                {
                    return subKey?.GetValue(key)?.ToString();
                }
            }
            catch { return null; }
        }

        public string GetMacAddress() => GetPhysicalMacAddresses().FirstOrDefault() ?? "NO_MAC";

        /// <summary>
        /// Delegates to HashUtility.Sha256Hex — a single source of truth.
        /// Present in the interface for backward compatibility only.
        /// </summary>
        public string ComputeHash(string input) => HashUtility.Sha256Hex(input);
    }
}