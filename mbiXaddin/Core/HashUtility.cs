// HashUtility.cs — single source of truth for hashing (SHA-256 to lowercase hex) across the add-in.
// Replaces duplicated SHA256.Create() in DeviceFingerprintService, SqlBuilderService, and UpdateService.

using System;
using System.Security.Cryptography;
using System.Text;

namespace mbiXaddin.Core
{
    /// <summary>
    /// مصدر حقيقة واحد لعمليات الـ hashing في المشروع.
    /// يستبدل النسخ المكررة في: DeviceFingerprintService, SqlBuilderService, UpdateService.
    /// 
    /// القاعدة: لا تكتب SHA256.Create() في أي مكان آخر — استخدم هذا الكلاس.
    /// </summary>
    public static class HashUtility
    {
        /// <summary>
        /// SHA256 hash → lowercase hex string (64 حرف).
        /// </summary>
        /// <example>
        /// HashUtility.Sha256Hex("hello") → "2cf24dba5fb0a30e..."
        /// </example>
        public static string Sha256Hex(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>
        /// SHA256 hash لـ byte array → lowercase hex string.
        /// مستخدم في UpdateService للتحقق من سلامة الملفات المحمّلة.
        /// </summary>
        public static string Sha256Hex(byte[] data)
        {
            if (data == null || data.Length == 0) return string.Empty;

            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(data);
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>
        /// SHA256 hash لـ Stream → lowercase hex string.
        /// مستخدم في UpdateService للتحقق من ملفات كبيرة بدون تحميلها للذاكرة.
        /// </summary>
        public static string Sha256Hex(System.IO.Stream stream)
        {
            if (stream == null) return string.Empty;

            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(stream);
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}