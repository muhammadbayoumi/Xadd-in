/* ========================================================================================================
 * FILE: RsaSignatureVerifier.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Security
 * --------------------------------------------------------------------------------------------------------
 * Checks an RSA signature (SHA-256, PKCS#1 v1.5 padding) over a text, against a PEM public key. Lifted out
 * of LicenseService (U-2, #135), where the licence answer and the offline proof both go through it, so it is
 * tested and can be reused: a signed module catalogue would be checked the same way (StationX design §2.8).
 * Behaviour unchanged by the move. Pure: no I/O and no logger. A failure the check could not have expected
 * comes back with its exception, and the caller logs it. Core.Tests file-links it; LicenseService cannot be
 * linked, as it reaches the network, the database and the disk.
 * ======================================================================================================== */

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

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

                // BouncyCastle works on all .NET Framework versions (unlike ImportSubjectPublicKeyInfo
                // which requires .NET Core 3.0+ or .NET 5+)
                var publicKeyParams = ParsePemPublicKey(publicKeyPem);

                var verifier = SignerUtilities.GetSigner("SHA-256withRSA");
                verifier.Init(forSigning: false, parameters: publicKeyParams);
                verifier.BlockUpdate(dataBytes, 0, dataBytes.Length);

                bool isValid = verifier.VerifySignature(signatureBytes);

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
            catch (InvalidCipherTextException ex)
            {
                return SignatureValidationResult.Fail($"Invalid signature format: {ex.Message}");
            }
            catch (Exception ex)
            {
                return SignatureValidationResult.Unexpected($"Verification error: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Parse a PEM-format Public Key using BouncyCastle.
        /// Works on all .NET Framework versions (unlike ImportSubjectPublicKeyInfo).
        ///
        /// Supported formats:
        ///   -----BEGIN PUBLIC KEY-----      (SubjectPublicKeyInfo / X.509 — the most common)
        ///   -----BEGIN RSA PUBLIC KEY-----  (PKCS#1 — legacy)
        ///
        /// OpenSSL produces SubjectPublicKeyInfo by default, which is what we use.
        /// </summary>
        internal static AsymmetricKeyParameter ParsePemPublicKey(string pem)
        {
            using (var reader = new StringReader(pem))
            {
                var pemReader = new PemReader(reader);
                var keyObject = pemReader.ReadObject();

                if (keyObject == null)
                    throw new CryptographicException(
                        "Failed to parse PEM: content is empty or malformed. " +
                        "Expected format: -----BEGIN PUBLIC KEY----- ... -----END PUBLIC KEY-----");

                // BouncyCastle may return the key in one of two shapes depending on the PEM format:
                if (keyObject is AsymmetricKeyParameter keyParam)
                    return keyParam;

                if (keyObject is RsaKeyParameters rsaParams)
                    return rsaParams;

                throw new CryptographicException(
                    $"Unexpected PEM object type: {keyObject.GetType().Name}. " +
                    "Expected RSA public key.");
            }
        }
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
