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

        public string GetDeviceID()
        {
            if (_cachedId != null) return _cachedId;

            lock (_syncGate)
            {
                if (_cachedId != null) return _cachedId;

                try
                {
                    _statusBar?.SetMessage("Security", "Generating Permanent Hardware Identity...");

                    // تجميع البيانات الصلبة (Hard-Anchors)
                    string rawData = BuildImmutableRawData();

                    // التشفير باستخدام SHA256
                    string fullHash = ComputeHash(rawData).ToUpperInvariant();

                    // تقليص الطول
                    _cachedId = fullHash.Substring(0, Math.Min(fullHash.Length, FingerprintLength));

                    _logger?.LogInfo($"Fingerprint generated successfully.", SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Critical error in hardware identification.", ex, SourceName);
                    // Fallback يعتمد على اسم الجهاز فقط في حالة الكوارث
                    _cachedId = "FB-" + Environment.MachineName.GetHashCode().ToString("X");
                }

                return _cachedId;
            }
        }

        private string BuildImmutableRawData()
        {
            var components = new List<string>();

            // 1. معرف الويندوز (ثابت ما لم يتم إعادة تثبيت نسخة ويندوز جديدة)
            //components.Add(GetMachineGuid());

            // 2. الرقم التسلسلي للوحة الأم (ثابت جداً - Motherboard Serial)
            components.Add(GetMotherboardSerialNumber());

            // 3. معرف المعالج (Processor ID)
            components.Add(GetProcessorId());

            // 4. الرقم التسلسلي للقرص الصلب (OS Drive Serial)
            //components.Add(GetDiskSerialNumber());

            // 5. الماك أدرس الفيزيائي (بدون شرط الاتصال)
            //var macs = GetPhysicalMacAddresses();
            //if (macs.Any()) components.Add(string.Join("|", macs));

            // دمج كل البيانات بفاصل لضمان عدم التداخل
            return string.Join("::", components);
        }

        /// <summary>
        /// يجلب الماك أدرس الحقيقي للقطع الفيزيائية فقط، ويتجاهل الحالة (حتى لو كان Offline)
        /// </summary>
        private List<string> GetPhysicalMacAddresses()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(nic =>
                        // لا نفحص الحالة (Up/Down) لضمان الثبات في الأوفلاين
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
            // يجلب سيريال القرص الصلب الأول (الذي غالباً ما يحتوي على الويندوز)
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