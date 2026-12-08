using System;
using System.IO;
using System.Text;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Security;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities.IO.Pem;
using Xunit;

namespace Core.Tests
{
    // U-2 (#135): the RSA signature check that the licence answer and the offline proof both go through,
    // lifted out of LicenseService so it can be tested. No test covered it before. A check that accepts too
    // much lets a forged answer grant a paid tier; one that rejects too much leaves paying users on Free and
    // deletes their offline proof. The keys here are made for the test run: no private key is in the repo.
    public class RsaSignatureVerifierTests : IClassFixture<RsaSignatureVerifierTests.Keys>
    {
        public sealed class Keys
        {
            public AsymmetricCipherKeyPair Pair { get; } = Generate();
            public AsymmetricCipherKeyPair Other { get; } = Generate();

            // SubjectPublicKeyInfo, "BEGIN PUBLIC KEY": the format the embedded licence key uses.
            public string PublicPem => Pem(w => w.WriteObject(Pair.Public));

            // PKCS#1, "BEGIN RSA PUBLIC KEY": the older format the parser also reads.
            public string Pkcs1PublicPem
            {
                get
                {
                    var rsa = (RsaKeyParameters)Pair.Public;
                    byte[] der = new RsaPublicKeyStructure(rsa.Modulus, rsa.Exponent).GetDerEncoded();
                    return Pem(w => w.WriteObject(new PemObject("RSA PUBLIC KEY", der)));
                }
            }

            public string PrivatePem => Pem(w => w.WriteObject(Pair.Private));

            private static AsymmetricCipherKeyPair Generate()
            {
                var generator = new RsaKeyPairGenerator();
                generator.Init(new KeyGenerationParameters(new SecureRandom(), 2048));
                return generator.GenerateKeyPair();
            }

            private static string Pem(Action<Org.BouncyCastle.OpenSsl.PemWriter> write)
            {
                using (var text = new StringWriter())
                {
                    var writer = new Org.BouncyCastle.OpenSsl.PemWriter(text);
                    write(writer);
                    writer.Writer.Flush();
                    return text.ToString();
                }
            }
        }

        private readonly Keys _keys;

        public RsaSignatureVerifierTests(Keys keys) => _keys = keys;

        // A licence answer as the server signs it: hwid|status|plan|expiry|region|timestamp.
        private const string Payload = "4f3c2c1f0a6b7e94|active|pro|2027-01-31|EG|2026-12-08T10:00:00Z";

        private static string Sign(AsymmetricKeyParameter privateKey, byte[] data, string algorithm = "SHA-256withRSA")
        {
            ISigner signer = SignerUtilities.GetSigner(algorithm);
            signer.Init(true, privateKey);
            signer.BlockUpdate(data, 0, data.Length);
            return Convert.ToBase64String(signer.GenerateSignature());
        }

        private string SignUtf8(string payload) => Sign(_keys.Pair.Private, Encoding.UTF8.GetBytes(payload));

        // ── The check ──

        [Fact]
        public void A_payload_signed_with_the_matching_private_key_verifies()
        {
            SignatureValidationResult result = RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, SignUtf8(Payload));

            Assert.True(result.IsValid);
            Assert.Null(result.FailureReason);
            Assert.Null(result.UnexpectedError);
        }

        [Theory]
        // Each field moved by the smallest step that matters.
        [InlineData("4f3c2c1f0a6b7e95|active|pro|2027-01-31|EG|2026-12-08T10:00:00Z")]   // another machine
        [InlineData("4f3c2c1f0a6b7e94|expired|pro|2027-01-31|EG|2026-12-08T10:00:00Z")]  // another status
        [InlineData("4f3c2c1f0a6b7e94|active|enterprise|2027-01-31|EG|2026-12-08T10:00:00Z")] // a higher plan
        [InlineData("4f3c2c1f0a6b7e94|active|pro|2099-01-31|EG|2026-12-08T10:00:00Z")]   // a later expiry
        [InlineData("4f3c2c1f0a6b7e94|active|pro|2027-01-31|SA|2026-12-08T10:00:00Z")]   // another region
        [InlineData("4f3c2c1f0a6b7e94|active|pro|2027-01-31|EG|2026-12-08T10:00:01Z")]   // a replayed answer, re-stamped
        public void A_signature_covers_its_own_payload_and_no_other(string changed)
        {
            SignatureValidationResult result = RsaSignatureVerifier.Verify(_keys.PublicPem, changed, SignUtf8(Payload));

            Assert.False(result.IsValid);
            Assert.Equal("RSA signature verification failed", result.FailureReason);
        }

        [Fact]
        public void A_signature_made_with_another_key_fails()
        {
            string forged = Sign(_keys.Other.Private, Encoding.UTF8.GetBytes(Payload));

            SignatureValidationResult result = RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, forged);

            Assert.False(result.IsValid);
            Assert.Equal("RSA signature verification failed", result.FailureReason);
        }

        [Fact]
        public void The_signature_is_over_the_payloads_utf8_bytes()
        {
            const string arabic = "4f3c2c1f0a6b7e94|active|pro|2027-01-31|مصر|2026-12-08T10:00:00Z";

            Assert.True(RsaSignatureVerifier.Verify(_keys.PublicPem, arabic, SignUtf8(arabic)).IsValid);
            string overUtf16 = Sign(_keys.Pair.Private, Encoding.Unicode.GetBytes(arabic));
            Assert.False(RsaSignatureVerifier.Verify(_keys.PublicPem, arabic, overUtf16).IsValid);
        }

        [Theory]
        [InlineData("SHA-1withRSA")]
        [InlineData("SHA-512withRSA")]
        public void The_hash_is_sha256(string otherAlgorithm)
        {
            string signed = Sign(_keys.Pair.Private, Encoding.UTF8.GetBytes(Payload), otherAlgorithm);

            Assert.False(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, signed).IsValid);
        }

        [Theory]
        [InlineData("not base64!")]
        [InlineData("abc")]
        public void A_signature_that_is_not_base64_is_refused_as_such(string signature)
        {
            SignatureValidationResult result = RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, signature);

            Assert.False(result.IsValid);
            Assert.Equal("Signature is not valid Base64", result.FailureReason);
        }

        [Fact]
        public void A_signature_that_is_not_base64_is_reported_before_a_key_that_cannot_be_read()
        {
            // The signature is decoded before the key is read, as LicenseService did it before U-2, so when
            // both are bad the reason names the signature.
            Assert.Equal("Signature is not valid Base64",
                RsaSignatureVerifier.Verify("not a pem", Payload, "not base64!").FailureReason);
        }

        [Fact]
        public void A_signature_of_the_wrong_length_fails_verification()
        {
            string tooShort = Convert.ToBase64String(new byte[16]);

            SignatureValidationResult result = RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, tooShort);

            Assert.False(result.IsValid);
            Assert.Equal("RSA signature verification failed", result.FailureReason);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\r\n")]
        public void An_empty_signature_fails_verification(string signature)
        {
            // Each decodes to no bytes at all. LicenseService refuses only a null or "" signature, so a blank one
            // reaches the check.
            SignatureValidationResult result = RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, signature);

            Assert.False(result.IsValid);
            Assert.Equal("RSA signature verification failed", result.FailureReason);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not a pem")]
        public void A_missing_or_unreadable_key_is_a_cryptographic_error(string pem)
        {
            SignatureValidationResult result = RsaSignatureVerifier.Verify(pem, Payload, SignUtf8(Payload));

            Assert.False(result.IsValid);
            Assert.StartsWith("Cryptographic error: Failed to parse PEM: content is empty or malformed.", result.FailureReason);
        }

        [Fact]
        public void A_private_key_in_place_of_the_public_key_is_refused()
        {
            SignatureValidationResult result = RsaSignatureVerifier.Verify(_keys.PrivatePem, Payload, SignUtf8(Payload));

            Assert.False(result.IsValid);
            Assert.Equal("Cryptographic error: Unexpected PEM object type: AsymmetricCipherKeyPair. Expected RSA public key.",
                result.FailureReason);
        }

        [Fact]
        public void A_key_in_the_older_rsa_public_key_format_verifies_too()
            => Assert.True(RsaSignatureVerifier.Verify(_keys.Pkcs1PublicPem, Payload, SignUtf8(Payload)).IsValid);

        [Fact]
        public void An_unexpected_failure_carries_its_exception_for_the_log()
        {
            // Nothing passes a null signature today: both callers refuse one first. If one ever did, the
            // check fails closed and hands the exception to the caller, which logs it as an error.
            SignatureValidationResult result = RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, null);

            Assert.False(result.IsValid);
            Assert.StartsWith("Verification error: ", result.FailureReason);
            Assert.IsType<ArgumentNullException>(result.UnexpectedError);
        }

        [Fact]
        public void An_expected_failure_carries_no_exception()
        {
            Assert.Null(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, "not base64!").UnexpectedError);
            Assert.Null(RsaSignatureVerifier.Verify("not a pem", Payload, SignUtf8(Payload)).UnexpectedError);
            Assert.Null(RsaSignatureVerifier.Verify(_keys.PublicPem, "changed", SignUtf8(Payload)).UnexpectedError);
        }

        // ── The licence answer ──

        [Fact]
        public void The_licence_payload_joins_the_six_signed_fields_with_bars_in_the_servers_order()
            => Assert.Equal("4f3c2c1f0a6b7e94|active|pro|2027-01-31|EG|2026-12-08T10:00:00Z",
                LicenseSignature.BuildPayload("4f3c2c1f0a6b7e94", "active", "pro", "2027-01-31", "EG", "2026-12-08T10:00:00Z"));

        [Fact]
        public void A_missing_field_is_signed_as_empty()
        {
            Assert.Equal("|||||", LicenseSignature.BuildPayload(null, null, null, null, null, null));
            Assert.Equal("H||pro|||T", LicenseSignature.BuildPayload("H", null, "pro", null, "", "T"));
        }

        [Fact]
        public void An_answer_signed_for_one_machine_fails_on_another()
        {
            // The offline proof is re-verified over a payload rebuilt with this machine's HWID, so a proof
            // copied from another machine fails here with no separate HWID comparison.
            string signed = SignUtf8(LicenseSignature.BuildPayload("HWID-A", "active", "pro", "", "EG", "2026-12-08T10:00:00Z"));

            Assert.True(RsaSignatureVerifier.Verify(_keys.PublicPem,
                LicenseSignature.BuildPayload("HWID-A", "active", "pro", "", "EG", "2026-12-08T10:00:00Z"), signed).IsValid);
            Assert.False(RsaSignatureVerifier.Verify(_keys.PublicPem,
                LicenseSignature.BuildPayload("HWID-B", "active", "pro", "", "EG", "2026-12-08T10:00:00Z"), signed).IsValid);
        }

        [Fact]
        public void The_embedded_licence_key_is_a_2048_bit_rsa_public_key()
        {
            AsymmetricKeyParameter key = RsaSignatureVerifier.ParsePemPublicKey(LicenseSignature.PublicKeyPem);

            var rsa = Assert.IsAssignableFrom<RsaKeyParameters>(key);
            Assert.False(rsa.IsPrivate);
            Assert.Equal(2048, rsa.Modulus.BitLength);
        }

        [Fact]
        public void The_embedded_licence_key_is_the_one_whose_fingerprint_is_pinned()
        {
            // The check above passes any well-formed 2048-bit RSA public key, and a slip in one character can
            // leave the key well formed: "Pwj/rb" made "Pwjvrb" in its second line still passes it. Every real
            // answer would then fail, dropping paying users to Free and deleting their offline proofs. So the
            // key's SHA-256 fingerprint is pinned. When the key is rotated on purpose (the setup guide, part 3),
            // put the new key's fingerprint here; this test's failure prints it whole.
            //
            // The key is fingerprinted as the parser reads it, so both PEM forms the parser takes give one
            // fingerprint for one key: the SHA-256 of its SubjectPublicKeyInfo DER, in lower case, as
            // `openssl pkey -pubin -in public.pem -outform DER | openssl dgst -sha256` prints it.
            AsymmetricKeyParameter key = RsaSignatureVerifier.ParsePemPublicKey(LicenseSignature.PublicKeyPem);
            byte[] der = Org.BouncyCastle.X509.SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(key).GetDerEncoded();
            const string pinned = "f1a59f161bd9f9be7e1122c14d7ee2f5164e0fc29e891e0f248e9f75e3ce688e";

            string fingerprint = HashUtility.Sha256Hex(der);

            Assert.True(fingerprint == pinned,
                "The embedded licence key is not the pinned one. If it was rotated on purpose, pin its fingerprint: "
                + fingerprint);
        }
    }
}
