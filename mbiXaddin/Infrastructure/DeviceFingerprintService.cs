/* ========================================================================================================
 * CLASS: DeviceFingerprintService (Infrastructure.Security)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية المحدثة:
 * 1. Hybrid Identification: دمج الـ MachineGuid مع الـ MAC Address لأقصى درجات الدقة.
 * 2. Signature Support: توفير محرك SHA256 موحد لكافة أجزاء النظام (بما في ذلك التحقق من السيرفر).
 * 3. High Availability: في حال فشل الوصول للـ Registry، يتم الاعتماد على المكونات الصلبة (Hardware).
 * 4. Thread-Safe: حماية كاملة ضد تداخل العمليات أثناء التشغيل الأول.
 * ======================================================================================================== */

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Infrastructure.Security
{
    public interface IDeviceFingerprintService
    {
        string GetDeviceID();
        string GetMacAddress(); // متاح للسجلات (Logs)
        string ComputeHash(string input); // متاح للتحقق من التوقيع الرقمي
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

        /// <summary>
        /// الحصول على الهوية الفريدة للجهاز (مختصرة بـ 20 حرفاً).
        /// </summary>
        public string GetDeviceID()
        {
            if (_cachedId != null) return _cachedId;

            lock (_syncGate)
            {
                if (_cachedId != null) return _cachedId;

                try
                {
                    _statusBar?.SetMessage("Security", "Generating secure digital signature...");
                    _logger?.LogDebug("Generating secure device fingerprint...", SourceName);

                    // 1. تجميع البيانات الخام (Hybrid Strategy)
                    string rawData = BuildStableRawData();

                    // 2. التشفير (SHA256)
                    string fullHash = ComputeHash(rawData).ToUpperInvariant();

                    // 3. التقليص للاستخدام البشري (20 حرفاً)
                    _cachedId = fullHash.Length >= FingerprintLength
                                ? fullHash.Substring(0, FingerprintLength)
                                : fullHash;

                    _logger?.LogInfo("Fingerprint generated successfully.", SourceName);
                    _statusBar?.SetMessage("Security", "Identity verification complete.");
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Critical error during fingerprint generation.", ex, SourceName);
                    _cachedId = "ERR_" + Environment.MachineName.GetHashCode().ToString("X");
                    _statusBar?.SetMessage("Security", "Verification failed (Basic Mode)");
                }

                return _cachedId;
            }
        }

        /// <summary>
        /// جلب الـ MAC Address الفعلي للجهاز (أول كرت شبكة مفعل).
        /// </summary>
        public string GetMacAddress()
        {
            try
            {
                var nic = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up &&
                                         n.NetworkInterfaceType != NetworkInterfaceType.Loopback);

                return nic?.GetPhysicalAddress().ToString() ?? "NO_MAC";
            }
            catch
            {
                return "MAC_UNAVAILABLE";
            }
        }

        /// <summary>
        /// محرك التشفير الموحد SHA256.
        /// </summary>
        public string ComputeHash(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                StringBuilder sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes)
                {
                    sb.Append(b.ToString("x2"));
                }
                return sb.ToString();
            }
        }

        // ------------------------------------------------------------------------------------------------
        // PRIVATE ENGINE
        // ------------------------------------------------------------------------------------------------

        private string BuildStableRawData()
        {
            // أ) الهوية البرمجية: MachineGuid (ثابتة جداً حتى مع تغيير القطع)
            string machineGuid = GetMachineGuid();

            // ب) الهوية الفيزيائية: MAC Address
            string mac = GetMacAddress();

            // ج) معلومات النظام الأساسية
            string pcName = Environment.MachineName ?? "UnknownPC";
            string processorCount = Environment.ProcessorCount.ToString();

            // بناء السلسلة الخام
            // نستخدم الـ MachineGuid كأساس، وإذا لم يوجد نعتمد على MAC + PCName
            if (!string.IsNullOrEmpty(machineGuid) && machineGuid != "UNKNOWN")
            {
                return $"{machineGuid}|{mac}|{pcName}";
            }

            return $"{mac}|{pcName}|{processorCount}|{Environment.UserName}";
        }

        private string GetMachineGuid()
        {
            const string path = @"SOFTWARE\Microsoft\Cryptography";
            const string key = "MachineGuid";

            // محاولة القراءة من الـ Registry (64-bit أولاً ثم 32-bit)
            return TryReadRegistry(RegistryView.Registry64, path, key)
                ?? TryReadRegistry(RegistryView.Registry32, path, key)
                ?? "UNKNOWN";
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
            catch
            {
                return null;
            }
        }
    }
}