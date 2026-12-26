// HashUtility.cs — single source of truth for hashing (SHA-256 to lowercase hex) across the add-in.
// Replaces duplicated SHA256.Create() in DeviceFingerprintService, SqlBuilderService, and UpdateService.

using System;
using System.Security.Cryptography;
using System.Text;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Single source of truth for hashing operations in the project.
    /// Replaces the duplicated copies in: DeviceFingerprintService, SqlBuilderService, UpdateService.
    ///
    /// Rule: do not write SHA256.Create() anywhere else — use this class.
    /// </summary>
    public static class HashUtility
    {
        /// <summary>
        /// SHA256 hash → lowercase hex string (64 chars).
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
        /// The SHA256 hash itself, 32 bytes, for a caller that compares or signs bytes and not text. Empty data is
        /// hashed like any other, where the hex methods answer an empty text.
        /// </summary>
        public static byte[] Sha256(byte[] data)
        {
            using (var sha = SHA256.Create())
                return sha.ComputeHash(data);
        }

        /// <summary>
        /// SHA256 hash of byte array → lowercase hex string.
        /// Used in UpdateService to verify the integrity of downloaded files.
        /// </summary>
        public static string Sha256Hex(byte[] data)
        {
            if (data == null || data.Length == 0) return string.Empty;

            return BitConverter.ToString(Sha256(data)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>
        /// SHA256 hash of Stream → lowercase hex string.
        /// Used in UpdateService to verify large files without loading them into memory.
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