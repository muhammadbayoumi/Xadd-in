/* ========================================================================================================
 * CLASS: DeviceFingerprintService (Infrastructure.Security)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. Stability: الاعتماد على MachineGuid لضمان عدم تغير الهوية عند تغيير القطع البسيطة.
 * 2. Privacy-First: لا يتم إرسال أو تخزين أي بيانات خام للجهاز، فقط SHA256 Hash.
 * 3. Thread-Safe Singleton: توليد الهوية مرة واحدة فقط وحفظها في الذاكرة لأداء أسرع.
 * 4. Silent Fail-Safe: في حال فشل الوصول للنظام، يتم توليد معرّف طوارئ بدلاً من انهيار الأداة.
 * ======================================================================================================== */

using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Security
{
    public interface IDeviceFingerprintService
    {
        string GetDeviceID();
    }

    public sealed class DeviceFingerprintService : IDeviceFingerprintService
    {
        private const string SourceName = "Security";
        private const int FingerprintLength = 20;

        private readonly ILoggerService _logger;
        private readonly object _syncGate = new object();
        private volatile string _cachedId; // محفظة الهوية في الذاكرة

        public DeviceFingerprintService(ILoggerService logger)
        {
            _logger = logger;
        }

        public string GetDeviceID()
        {
            // المسار السريع: إذا كانت الهوية جاهزة في الذاكرة
            if (_cachedId != null) return _cachedId;

            lock (_syncGate)
            {
                if (_cachedId != null) return _cachedId;

                try
                {
                    _logger?.LogDebug("Generating secure device fingerprint...", SourceName);

                    // تجميع المكونات الخام للبصمة
                    string rawData = BuildStableRawData();

                    // تحويلها لـ Hash غير قابل للكسر
                    string fullHash = ComputeSha256(rawData).ToUpperInvariant();

                    // تقليص الطول لسهولة القراءة في الدعم الفني (20 حرفاً)
                    _cachedId = fullHash.Length >= FingerprintLength
                                ? fullHash.Substring(0, FingerprintLength)
                                : fullHash;

                    _logger?.LogInfo($"Fingerprint ready: {MaskId(_cachedId)}", SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Critical error during fingerprint generation.", ex, SourceName);
                    _cachedId = "ERR_DEVICE_SYNC_FAIL"; // معرّف طوارئ لمنع توقف الأداة
                }

                return _cachedId;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // PRIVATE ENGINE
        // ------------------------------------------------------------------------------------------------

        private string BuildStableRawData()
        {
            // 1. المعرف الأساسي: MachineGuid (أكثر المعرفات استقراراً في ويندوز)
            string machineGuid = GetMachineGuid();

            // 2. معرّفات إضافية لضمان التفرد في حال تشابه الـ GUID (حالات نادرة في الـ Virtual Machines)
            string pcName = Environment.MachineName ?? "UnknownPC";

            // نستخدم فقط الإصدار الرئيسي للنظام (Major) لضمان عدم تغير البصمة مع التحديثات البسيطة
            string os = Environment.OSVersion.Platform.ToString();

            if (!string.IsNullOrEmpty(machineGuid))
                return $"{machineGuid}|{pcName}";

            // في حال فشل الوصول للـ Registry، نستخدم بدائل أخرى
            return $"{pcName}|{os}|{Environment.ProcessorCount}";
        }

        private string GetMachineGuid()
        {
            const string path = @"SOFTWARE\Microsoft\Cryptography";
            const string key = "MachineGuid";

            // نحاول القراءة من مسار 64-بت أولاً ثم 32-بت لضمان التوافق مع كافة نسخ ويندوز وإكسل
            return TryReadRegistry(RegistryView.Registry64, path, key)
                ?? TryReadRegistry(RegistryView.Registry32, path, key);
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

        private static string ComputeSha256(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string MaskId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length < 6) return "***";
            return $"{id.Substring(0, 4)}...{id.Substring(id.Length - 4)}";
        }
    }
}