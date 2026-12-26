/* ========================================================================================================
 * FILE: RsaSignatureVerifier.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Security
 * --------------------------------------------------------------------------------------------------------
 * Checks an RSA signature (SHA-256, PKCS#1 v1.5 padding) over a text, against a PEM public key. Lifted out
 * of LicenseService (U-2, #135), where the licence answer and the offline proof both go through it, so it is
 * tested and can be reused: a signed module catalogue would be checked the same way (StationX design §2.8).
 * Behaviour unchanged by the move. Since #2012 the add-in ships no cryptography library for it: a signature check needs no
 * secret, so it is one power and one comparison, done here. Pure: no I/O and no logger. A failure the check could not have expected
 * comes back with its exception, and the caller logs it. Licensing.Tests file-links it; LicenseService cannot be
 * linked, as it reaches the network, the database and the disk.
 * ======================================================================================================== */

using System;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace mbiXaddin.Infrastructure.Security
{
    internal static class RsaSignatureVerifier
    {
        /// <summary>
        /// Checks that <paramref name="signatureBase64"/> is an RSA signature over the UTF-8 bytes of
        /// <paramref name="payload"/>, made with SHA-256 and PKCS#1 v1.5 padding by the private key that matches
        /// <paramref name="publicKeyPem"/>. Never throws: every failure comes back with its reason, and one the
        /// check could not have expected also carries its exception, for the caller to log.
        /// </summary>
        public static SignatureValidationResult Verify(string publicKeyPem, string payload, string signatureBase64)
        {
            try
            {
                byte[] signatureBytes = Convert.FromBase64String(signatureBase64);
                byte[] dataBytes = Encoding.UTF8.GetBytes(payload);

                bool isValid = IsSignatureOver(dataBytes, signatureBytes, ParsePemPublicKey(publicKeyPem));

                return isValid
                    ? SignatureValidationResult.Ok()
                    : SignatureValidationResult.Fail("RSA signature verification failed");
            }
            catch (FormatException)
            {
                return SignatureValidationResult.Fail("Signature is not valid Base64");
            }
            catch (CryptographicException ex)
            {
                return SignatureValidationResult.Fail($"Cryptographic error: {ex.Message}");
            }
            catch (Exception ex)
            {
                return SignatureValidationResult.Unexpected($"Verification error: {ex.Message}", ex);
            }
        }

        // What stands before a SHA-256 hash in a signature: the DER that names the hash, with the NULL that RFC 8017
        // (9.2, note 1) writes, and without it, which the same note says a check may meet.
        private static readonly byte[] Sha256WithNull =
            { 0x30, 0x31, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01, 0x05, 0x00, 0x04, 0x20 };
        private static readonly byte[] Sha256WithoutNull =
            { 0x30, 0x2F, 0x30, 0x0B, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01, 0x04, 0x20 };

        /// <summary>
        /// RSASSA-PKCS1-v1_5 verification as RFC 8017 (8.2.2) writes it: raise the signature to the public exponent, and
        /// compare the result with the one block the private key would have signed. Nothing in the signature is parsed, so
        /// there is nothing for a forged one to bend.
        ///
        /// .NET's own RSA classes are not used. Both go through a Windows key provider, and where that cannot work, every
        /// signature would read as forged and the caller would delete a sound offline proof (#2039's review).
        /// RSACryptoServiceProvider, which RSA.Create() gives here, also accepts a signature that does not name its hash.
        /// </summary>
        private static bool IsSignatureOver(byte[] data, byte[] signature, RSAParameters key)
        {
            int length = key.Modulus.Length;
            if (signature.Length != length) return false;

            BigInteger modulus = Number(key.Modulus);
            BigInteger value = Number(signature);
            if (value >= modulus) return false;

            byte[] hash;
            using (var sha = SHA256.Create())
                hash = sha.ComputeHash(data);

            BigInteger signed = BigInteger.ModPow(value, Number(key.Exponent), modulus);
            return signed == SignedBlock(Sha256WithNull, hash, length) || signed == SignedBlock(Sha256WithoutNull, hash, length);
        }

        /// <summary>The block that is signed (RFC 8017, 9.2): 00 01, at least eight FF, 00, the hash's name, the hash.</summary>
        private static BigInteger SignedBlock(byte[] hashName, byte[] hash, int length)
        {
            int padding = length - 3 - hashName.Length - hash.Length;
            if (padding < 8) throw new CryptographicException("The public key is too short for a SHA-256 signature.");

            return Number(new byte[] { 0, 1 }
                .Concat(Enumerable.Repeat((byte)0xFF, padding))
                .Concat(new byte[] { 0 })
                .Concat(hashName)
                .Concat(hash)
                .ToArray());
        }

        /// <summary>The positive number these big-endian bytes write. BigInteger takes them the other way, sign last.</summary>
        private static BigInteger Number(byte[] bigEndian) => new BigInteger(bigEndian.Reverse().Concat(new byte[] { 0 }).ToArray());

        // A whole PEM block: its label, then its Base64 body.
        private static readonly Regex PemBlock = new Regex(
            "-----BEGIN (?<label>[^-]+)-----(?<body>[^-]*)-----END \\k<label>-----", RegexOptions.CultureInvariant);

        // The DER of the object identifier 1.2.840.113549.1.1.1, rsaEncryption (RFC 8017, appendix A.1).
        private static readonly byte[] RsaEncryption = { 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01 };

        private const byte Integer = 0x02;
        private const byte BitString = 0x03;
        private const byte Null = 0x05;
        private const byte Sequence = 0x30;

        /// <summary>
        /// Reads an RSA public key from PEM text. .NET Framework has no reader of its own for one (ImportSubjectPublicKeyInfo
        /// needs .NET Core 3.0 or later).
        ///
        /// Supported formats:
        ///   -----BEGIN PUBLIC KEY-----      (SubjectPublicKeyInfo / X.509 — the most common)
        ///   -----BEGIN RSA PUBLIC KEY-----  (PKCS#1 — legacy)
        ///
        /// OpenSSL produces SubjectPublicKeyInfo by default, which is what we use. A key that is not exactly one of these
        /// throws a <see cref="CryptographicException"/>, so the signature is refused.
        /// </summary>
        internal static RSAParameters ParsePemPublicKey(string pem)
        {
            Match block = PemBlock.Match(pem);
            // The first block must be the whole one: a broken block before it is a damaged text, not other text.
            if (!block.Success || block.Index != pem.IndexOf("-----BEGIN ", StringComparison.Ordinal))
                throw new CryptographicException(
                    "Failed to parse PEM: content is empty or malformed. " +
                    "Expected format: -----BEGIN PUBLIC KEY----- ... -----END PUBLIC KEY-----");

            string label = block.Groups["label"].Value;
            if (label != "PUBLIC KEY" && label != "RSA PUBLIC KEY")
                throw new CryptographicException($"Unexpected PEM object type: {label}. Expected RSA public key.");

            byte[] der;
            try
            {
                der = Convert.FromBase64String(block.Groups["body"].Value);
            }
            catch (FormatException ex)
            {
                // Not left as a FormatException: the caller reads that one as a signature that is not Base64.
                throw new CryptographicException("Failed to parse PEM: its body is not valid Base64.", ex);
            }

            int at = 0;
            int end = der.Length;
            if (label == "PUBLIC KEY")
            {
                // SubjectPublicKeyInfo: SEQUENCE { SEQUENCE { algorithm, parameters }, BIT STRING { the PKCS#1 key } }
                end = Enter(der, ref at, end, Sequence);
                RefuseBytesAfter(end, der.Length);
                int algorithmEnd = Enter(der, ref at, end, Sequence);
                for (int i = 0; i < RsaEncryption.Length; i++)
                    if (at + i >= algorithmEnd || der[at + i] != RsaEncryption[i])
                        throw new CryptographicException("The public key is not an RSA key.");

                // An RSA key's algorithm has no parameters: NULL (RFC 3279, 2.3.1), or nothing, as some writers leave it.
                at += RsaEncryption.Length;
                if (at != algorithmEnd) RefuseBytesAfter(Enter(der, ref at, algorithmEnd, Null), algorithmEnd);
                RefuseBytesAfter(at, algorithmEnd);
                int keyEnd = Enter(der, ref at, end, BitString);
                RefuseBytesAfter(keyEnd, end);
                // The first byte counts the unused bits of the last one, and a key has none.
                if (at == keyEnd || der[at++] != 0) throw Malformed();
                end = keyEnd;
            }

            // PKCS#1: SEQUENCE { modulus INTEGER, publicExponent INTEGER }
            int numbersEnd = Enter(der, ref at, end, Sequence);
            RefuseBytesAfter(numbersEnd, end);
            byte[] modulus = ReadPositiveInteger(der, ref at, numbersEnd);
            byte[] exponent = ReadPositiveInteger(der, ref at, numbersEnd);
            RefuseBytesAfter(at, numbersEnd);
            return new RSAParameters { Modulus = modulus, Exponent = exponent };
        }

        /// <summary>
        /// Steps into the DER value at <paramref name="at"/>, which must have this <paramref name="tag"/> and lie whole
        /// before <paramref name="end"/>. Leaves <paramref name="at"/> on its first content byte and returns its end.
        /// </summary>
        private static int Enter(byte[] der, ref int at, int end, byte tag)
        {
            if (end - at < 2 || der[at] != tag) throw Malformed();

            int length = der[at + 1];
            at += 2;
            if (length >= 0x80)
            {
                // The long form: the low bits count the length's own bytes. Three of them already allow 16 MB.
                int count = length & 0x7F;
                if (count == 0 || count > 3 || end - at < count) throw Malformed();

                length = 0;
                for (int i = 0; i < count; i++)
                    length = (length << 8) | der[at++];
            }

            if (length > end - at) throw Malformed();
            return at + length;
        }

        /// <summary>Reads a positive INTEGER as RSAParameters takes it: big-endian, with no leading zero.</summary>
        private static byte[] ReadPositiveInteger(byte[] der, ref int at, int end)
        {
            int valueEnd = Enter(der, ref at, end, Integer);
            // Empty, or negative: a set top bit with no zero byte before it.
            if (at == valueEnd || der[at] >= 0x80) throw Malformed();

            // One zero stands before a number whose top bit is set, and nowhere else.
            if (der[at] == 0)
            {
                at++;
                if (at == valueEnd || der[at] < 0x80) throw Malformed();
            }

            var value = new byte[valueEnd - at];
            Buffer.BlockCopy(der, at, value, 0, value.Length);
            at = valueEnd;
            return value;
        }

        private static void RefuseBytesAfter(int valueEnd, int end)
        {
            if (valueEnd != end) throw Malformed();
        }

        private static CryptographicException Malformed()
            => new CryptographicException("The public key's structure is malformed.");
    }

    /// <summary>
    /// Signature validation result — returns the precise failure reason for diagnostics.
    /// </summary>
    internal sealed class SignatureValidationResult
    {
        public bool IsValid { get; }
        public string FailureReason { get; }

        /// <summary>The exception behind a failure the check could not have expected; null for every other result.</summary>
        public Exception UnexpectedError { get; }

        private SignatureValidationResult(bool isValid, string reason, Exception unexpectedError)
        {
            IsValid = isValid;
            FailureReason = reason;
            UnexpectedError = unexpectedError;
        }

        public static SignatureValidationResult Ok()
            => new SignatureValidationResult(true, null, null);

        public static SignatureValidationResult Fail(string reason)
            => new SignatureValidationResult(false, reason, null);

        public static SignatureValidationResult Unexpected(string reason, Exception error)
            => new SignatureValidationResult(false, reason, error);
    }
}
