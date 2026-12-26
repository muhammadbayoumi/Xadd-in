/* ========================================================================================================
 * FILE: RsaSignatureVerifier.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Security
 * --------------------------------------------------------------------------------------------------------
 * Checks an RSA signature (SHA-256, PKCS#1 v1.5 padding) over a text, against a PEM public key. Lifted out
 * of LicenseService (U-2, #135), where the licence answer and the offline proof both go through it, so it is
 * tested and can be reused: a signed module catalogue would be checked the same way (StationX design §2.8).
 * Behaviour unchanged by the move. Since #2012 Windows' own RSA does the arithmetic, through .NET Framework, so the
 * add-in ships no cryptography library for it. Pure: no I/O and no logger. A failure the check could not have expected
 * comes back with its exception, and the caller logs it. Licensing.Tests file-links it; LicenseService cannot be
 * linked, as it reaches the network, the database and the disk.
 * ======================================================================================================== */

using System;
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

                bool isValid;
                // RSACng, not RSA.Create(): on .NET Framework that is RSACryptoServiceProvider, which also accepts a
                // signature over the bare hash, with no name of the hash in it. RSACng refuses one, as RFC 8017 says.
                using (var rsa = new RSACng())
                {
                    rsa.ImportParameters(ParsePemPublicKey(publicKeyPem));
                    isValid = rsa.VerifyData(dataBytes, signatureBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                }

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
