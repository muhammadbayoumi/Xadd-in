using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using System.Management; // تأكد من إضافة مرجع System.Management في المشروع
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.UI;
using System.Collections.Generic;

namespace mbiXaddin.Infrastructure.Security
{
    public interface IDeviceFingerprintService
    {
        string GetDeviceID();
        string GetMacAddress();
        string ComputeHash(string input);
    }

    public sealed class DeviceFingerprintService : IDeviceFingerprintService
    {
        private const string SourceName = "Security";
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

        public string GetDeviceID()
        {
            if (_cachedId != null) return _cachedId;

            lock (_syncGate)
            {
                if (_cachedId != null) return _cachedId;

                try
                {
                    _statusBar?.SetMessage("Security", "Verifying Hardware Identity...");

                    // 1. تجميع بيانات صلبة غير متغيرة (Hard-Anchors)
                    string rawData = BuildImmutableRawData();

                    // 2. التشفير باستخدام SHA256
                    string fullHash = ComputeHash(rawData).ToUpperInvariant();

                    // 3. تقليص الطول لسهولة التداول
                    _cachedId = fullHash.Substring(0, Math.Min(fullHash.Length, FingerprintLength));

                    _logger?.LogInfo($"Fingerprint generated: {_cachedId}", SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Critical error in hardware identification.", ex, SourceName);
                    _cachedId = "FALLBACK_" + Environment.MachineName.GetHashCode().ToString("X");
                }

                return _cachedId;
            }
        }

        private string BuildImmutableRawData()
        {
            var components = new List<string>();

            // أ) معرف الويندوز الثابت (MachineGuid)
            components.Add(GetMachineGuid());

            // ب) معرف اللوحة الأم (System UUID) - ثابت جداً
            components.Add(GetSystemUuid());

            // ج) قائمة الماك أدرس الفيزيائية "فقط"
            // نقوم بدمج كل الماك أدرس الحقيقية لضمان أنه حتى لو تعطل كرت، يبقى المعرف مرتبطاً بالبقية
            var macs = GetPhysicalMacAddresses();
            if (macs.Any()) components.Add(string.Join("|", macs));

            // دمج كل البيانات في سلسلة واحدة
            return string.Join("::", components);
        }

        /// <summary>
        /// يجلب فقط عناوين الـ MAC الحقيقية (Hardware) ويستبعد الـ VPN والوهمي.
        /// </summary>
        private List<string> GetPhysicalMacAddresses()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(nic =>
                        nic.OperationalStatus == OperationalStatus.Up &&
                        (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                         nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) &&
                        !nic.Description.ToLower().Contains("virtual") &&
                        !nic.Description.ToLower().Contains("vpn") &&
                        !nic.Description.ToLower().Contains("pseudo") &&
                        !nic.Description.ToLower().Contains("tap") &&
                        !nic.Description.ToLower().Contains("hyper-v"))
                    .Select(nic => nic.GetPhysicalAddress().ToString())
                    .Where(address => !string.IsNullOrEmpty(address))
                    .OrderBy(address => address) // ترتيب لضمان الثبات
                    .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        public string GetMacAddress() => GetPhysicalMacAddresses().FirstOrDefault() ?? "NO_PHYSICAL_MAC";

        private string GetSystemUuid()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT UUID FROM Win32_ComputerSystemProduct"))
                {
                    foreach (var obj in searcher.Get())
                    {
                        return obj["UUID"]?.ToString();
                    }
                }
            }
            catch { /* Ignore WMI errors */ }
            return "NO_UUID";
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

        public string ComputeHash(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                return BitConverter.ToString(bytes).Replace("-", "").ToLower();
            }
        }
    }
}