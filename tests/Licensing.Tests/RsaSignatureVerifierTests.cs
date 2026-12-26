using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Security;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities.IO.Pem;
using Org.BouncyCastle.X509;
using Xunit;

namespace Licensing.Tests
{
    // U-2 (#135): the RSA signature check that the licence answer and the offline proof both go through,
    // lifted out of LicenseService so it can be tested. No test covered it before. A check that accepts too
    // much lets a forged answer grant a paid tier; one that rejects too much leaves paying users on Free and
    // deletes their offline proof. The keys here are made for the test run: no private key is in the repo.
    //
    // BouncyCastle makes the keys and the signatures, and the check does its own arithmetic (#2012), so it is tested
    // against another author's RSA.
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

            /// <summary>The public key's SubjectPublicKeyInfo, as DER.</summary>
            public byte[] PublicDer => SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(Pair.Public).GetDerEncoded();

            /// <summary>A public key of another kind: an elliptic curve's.</summary>
            public string EllipticCurvePem
            {
                get
                {
                    var generator = new ECKeyPairGenerator();
                    generator.Init(new ECKeyGenerationParameters(SecObjectIdentifiers.SecP256r1, new SecureRandom()));
                    return Pem(w => w.WriteObject(generator.GenerateKeyPair().Public));
                }
            }

            public static AsymmetricCipherKeyPair Generate(int bits = 2048, int exponent = 65537)
            {
                var generator = new RsaKeyPairGenerator();
                generator.Init(new RsaKeyGenerationParameters(BigInteger.ValueOf(exponent), new SecureRandom(), bits, 100));
                return generator.GenerateKeyPair();
            }

            public static string Pem(Action<Org.BouncyCastle.OpenSsl.PemWriter> write)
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

        // A signature as RSA makes it from a block built here: 00 01 FF … FF 00, then the content (RFC 8017, 9.2).
        private string SignBlock(byte[] content)
        {
            const int length = 2048 / 8;
            var block = new byte[length];
            block[1] = 1;
            for (int i = 2; i < length - content.Length - 1; i++) block[i] = 0xFF;
            content.CopyTo(block, length - content.Length);

            var engine = new RsaEngine();
            engine.Init(true, _keys.Pair.Private);
            byte[] signature = engine.ProcessBlock(block, 0, length);
            return Convert.ToBase64String(new byte[length - signature.Length].Concat(signature).ToArray());
        }

        private static byte[] PayloadHash()
        {
            using (var sha = SHA256.Create()) return sha.ComputeHash(Encoding.UTF8.GetBytes(Payload));
        }

        // What names SHA-256 before the hash in a signature (RFC 8017, 9.2, note 1).
        private static readonly byte[] Sha256Prefix =
        {
            0x30, 0x31, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01, 0x05, 0x00, 0x04, 0x20,
        };

        [Fact]
        public void A_signature_must_name_its_hash()
        {
            // The first line proves that the block built here is a sound one, so the second fails for the missing name alone.
            // The class RSA.Create() gives on .NET Framework accepts that one (#2012).
            Assert.True(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, SignBlock(Sha256Prefix.Concat(PayloadHash()).ToArray())).IsValid);
            Assert.False(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, SignBlock(PayloadHash())).IsValid);
        }

        [Fact]
        public void Nothing_may_follow_the_hash_in_a_signature()
        {
            byte[] content = Sha256Prefix.Concat(PayloadHash()).Concat(new byte[] { 0 }).ToArray();

            Assert.False(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, SignBlock(content)).IsValid);
        }

        [Fact]
        public void The_hash_may_be_named_without_its_null_as_before()
        {
            // Some signers leave out the NULL after the hash's name. BouncyCastle accepted that, so the check still does.
            byte[] name = Sha256Prefix.Take(15).Concat(Sha256Prefix.Skip(17)).ToArray();
            name[1] -= 2;
            name[3] -= 2;

            Assert.True(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, SignBlock(name.Concat(PayloadHash()).ToArray())).IsValid);
        }

        [Fact]
        public void The_padding_must_fill_the_block()
        {
            // The hash moved left, with free bytes after it: what a check that only looks for the hash can be bent with.
            byte[] sound = Sha256Prefix.Concat(PayloadHash()).ToArray();
            foreach (int free in new[] { 1, 64, 190 })
                Assert.False(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, SignBlock(sound.Concat(new byte[free]).ToArray())).IsValid, free + " free bytes");
        }

        [Fact]
        public void A_signature_has_one_form_only()
        {
            // The same number written otherwise: with the modulus added, with a zero byte before it, or cut by one.
            var modulus = ((RsaKeyParameters)_keys.Pair.Public).Modulus;
            byte[] signature = Convert.FromBase64String(SignUtf8(Payload));
            byte[] plusModulus = new BigInteger(1, signature).Add(modulus).ToByteArrayUnsigned();

            foreach (byte[] other in new[] { plusModulus, new byte[] { 0 }.Concat(signature).ToArray(), signature.Take(255).ToArray(), modulus.ToByteArrayUnsigned(), new byte[256] })
                Assert.Equal("RSA signature verification failed", RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, Convert.ToBase64String(other)).FailureReason);
        }

        [Fact]
        public void A_key_too_short_for_the_block_is_refused_as_such()
        {
            byte[] der = Der(0x30, Der(0x02, new byte[] { 0x7F }, new byte[59]), Der(0x02, new byte[] { 3 }));

            Assert.Equal("Cryptographic error: The public key is too short for a SHA-256 signature.",
                RsaSignatureVerifier.Verify(PublicPemOf(Convert.ToBase64String(der), "RSA PUBLIC KEY"), Payload, Convert.ToBase64String(new byte[60])).FailureReason);
        }

        [Fact]
        public void A_signature_with_another_padding_is_refused()
        {
            string pss = Sign(_keys.Pair.Private, Encoding.UTF8.GetBytes(Payload), "SHA-256withRSAandMGF1");

            Assert.False(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, pss).IsValid);
        }

        [Fact]
        public void One_changed_bit_anywhere_in_a_signature_is_refused()
        {
            byte[] signature = Convert.FromBase64String(SignUtf8(Payload));
            for (int i = 0; i < signature.Length; i++)
            {
                byte[] changed = (byte[])signature.Clone();
                changed[i] ^= (byte)(1 << (i % 8));
                Assert.False(RsaSignatureVerifier.Verify(_keys.PublicPem, Payload, Convert.ToBase64String(changed)).IsValid, "byte " + i);
            }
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
            Assert.Equal("Cryptographic error: Unexpected PEM object type: RSA PRIVATE KEY. Expected RSA public key.",
                result.FailureReason);

            // PKCS#8 names it another way. It is refused by its name, before its body is read (#255, item 2).
            Assert.Equal("Cryptographic error: Unexpected PEM object type: PRIVATE KEY. Expected RSA public key.",
                RsaSignatureVerifier.Verify(PublicPemOf("AAAA", "PRIVATE KEY"), Payload, SignUtf8(Payload)).FailureReason);
        }

        [Fact]
        public void A_key_in_the_older_rsa_public_key_format_verifies_too()
            => Assert.True(RsaSignatureVerifier.Verify(_keys.Pkcs1PublicPem, Payload, SignUtf8(Payload)).IsValid);

        [Theory]
        [InlineData(1024, 65537)]
        [InlineData(3072, 3)]
        public void A_key_of_another_size_or_exponent_is_read_whole(int bits, int exponent)
        {
            // 1,024 and 3,072 bits write their lengths in other forms than 2,048 does.
            AsymmetricCipherKeyPair pair = Keys.Generate(bits, exponent);
            string pem = Keys.Pem(w => w.WriteObject(pair.Public));
            string signature = Sign(pair.Private, Encoding.UTF8.GetBytes(Payload));

            Assert.True(RsaSignatureVerifier.Verify(pem, Payload, signature).IsValid);
            Assert.False(RsaSignatureVerifier.Verify(pem, Payload + "x", signature).IsValid);
        }

        [Fact]
        public void The_first_block_is_the_key_and_it_must_be_whole()
        {
            string key = _keys.PublicPem, other = Keys.Pem(w => w.WriteObject(_keys.Other.Public)), signature = SignUtf8(Payload);
            string cut = key.Substring(0, key.IndexOf("-----END", StringComparison.Ordinal));

            Assert.True(RsaSignatureVerifier.Verify(key + other, Payload, signature).IsValid);
            Assert.False(RsaSignatureVerifier.Verify(other + key, Payload, signature).IsValid);
            foreach (string broken in new[] { cut, cut + key, key.Replace("END PUBLIC", "END RSA PUBLIC") })
                Assert.StartsWith("Cryptographic error: Failed to parse PEM", RsaSignatureVerifier.Verify(broken, Payload, signature).FailureReason);
        }

        [Fact]
        public void The_keys_lines_may_end_in_either_way_and_other_text_may_stand_around_it()
        {
            string unix = _keys.PublicPem.Replace("\r\n", "\n");
            foreach (string pem in new[] { unix, unix.Replace("\n", "\r\n"), "the licence key\r\n" + unix + "end of the key\n" })
                Assert.True(RsaSignatureVerifier.Verify(pem, Payload, SignUtf8(Payload)).IsValid, pem);
        }

        [Fact]
        public void A_key_that_is_not_an_rsa_key_is_refused()
            => Assert.Equal("Cryptographic error: The public key is not an RSA key.",
                RsaSignatureVerifier.Verify(_keys.EllipticCurvePem, Payload, SignUtf8(Payload)).FailureReason);

        [Fact]
        public void A_key_whose_body_is_not_base64_is_not_taken_for_a_bad_signature()
            => Assert.Equal("Cryptographic error: Failed to parse PEM: its body is not valid Base64.",
                RsaSignatureVerifier.Verify(PublicPemOf("!!!!"), Payload, SignUtf8(Payload)).FailureReason);

        private static string PublicPemOf(string body, string label = "PUBLIC KEY")
            => "-----BEGIN " + label + "-----\n" + body + "\n-----END " + label + "-----\n";

        private static void AssertMalformed(byte[] der, string what, string label = "PUBLIC KEY")
        {
            SignatureValidationResult result = RsaSignatureVerifier.Verify(PublicPemOf(Convert.ToBase64String(der), label), Payload, "AAAA");

            Assert.True(!result.IsValid && result.UnexpectedError == null && result.FailureReason.StartsWith("Cryptographic error: The public key", StringComparison.Ordinal),
                what + ": " + (result.FailureReason ?? "accepted"));
        }

        [Fact]
        public void A_key_cut_anywhere_is_refused_as_malformed()
        {
            // Every length but the whole, in both formats: none may read past the end, which would come back as an
            // unexpected failure.
            byte[] der = _keys.PublicDer;
            byte[] inner = Pkcs1Der();
            for (int length = 0; length < der.Length; length++) AssertMalformed(der.Take(length).ToArray(), "the first " + length + " bytes");
            for (int length = 0; length < inner.Length; length++) AssertMalformed(inner.Take(length).ToArray(), "PKCS#1, the first " + length + " bytes", "RSA PUBLIC KEY");
        }

        [Fact]
        public void Nothing_may_follow_a_key_or_its_two_numbers()
        {
            AssertMalformed(_keys.PublicDer.Concat(new byte[] { 0 }).ToArray(), "a byte after the key");
            AssertMalformed(Pkcs1Der().Concat(new byte[] { 0 }).ToArray(), "PKCS#1, a byte after the key", "RSA PUBLIC KEY");
            AssertMalformed(new byte[] { 0x30, 9, 2, 1, 5, 2, 1, 3, 2, 1, 1 }, "a third number", "RSA PUBLIC KEY");
        }

        // A DER value: its tag, its length, then its parts.
        private static byte[] Der(byte tag, params byte[][] parts)
        {
            byte[] content = parts.SelectMany(p => p).ToArray();
            byte[] length = content.Length < 0x80 ? new[] { (byte)content.Length }
                : content.Length < 0x100 ? new byte[] { 0x81, (byte)content.Length }
                : new byte[] { 0x82, (byte)(content.Length >> 8), (byte)content.Length };
            return new[] { tag }.Concat(length).Concat(content).ToArray();
        }

        [Fact]
        public void The_wrapping_around_a_key_is_read_exactly()
        {
            byte[] name = { 0x06, 9, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 1, 1, 1 };
            byte[] algorithm = Der(0x30, name, new byte[] { 0x05, 0 });
            byte[] none = { 0 }, one = { 1 }, pkcs1 = Pkcs1Der();

            // The shape built here is the real one, so each change below is the only fault in its key.
            Assert.Equal(_keys.PublicDer, Der(0x30, algorithm, Der(0x03, none, pkcs1)));
            AssertMalformed(Der(0x30, algorithm, Der(0x03, none, pkcs1), new byte[] { 0x05, 0 }), "something after the key's bits");
            AssertMalformed(Der(0x30, algorithm, Der(0x03, none, pkcs1, none)), "a byte after the key, inside its bits");
            AssertMalformed(Der(0x30, algorithm, Der(0x03, one, pkcs1)), "bits that are not whole bytes");
            AssertMalformed(Der(0x30, algorithm, Der(0x03)), "no bits at all");
            AssertMalformed(Der(0x30, algorithm, Der(0x04, none, pkcs1)), "bytes in place of the bits");

            // The algorithm: RSA by its whole name, with NULL after it or nothing.
            byte[] bits = Der(0x03, none, pkcs1), pss = (byte[])name.Clone();
            pss[10] = 0x0A;
            Assert.True(RsaSignatureVerifier.Verify(PublicPemOf(Convert.ToBase64String(Der(0x30, Der(0x30, name), bits))), Payload, SignUtf8(Payload)).IsValid);
            AssertMalformed(Der(0x30, Der(0x30, pss, new byte[] { 0x05, 0 }), bits), "a key for another padding only");
            AssertMalformed(Der(0x30, Der(0x30, name.Take(10).ToArray()), bits), "a name cut short");
            AssertMalformed(Der(0x30, Der(0x30, name.Take(10).ToArray())), "a key that ends inside its algorithm's name");
            AssertMalformed(Der(0x30, Der(0x31, name, new byte[] { 0x05, 0 }), bits), "a set in place of the algorithm's sequence");
            AssertMalformed(Der(0x30, Der(0x30, name, new byte[] { 0xFF, 0xFF, 0xFF }), bits), "parameters that are no value");
            AssertMalformed(Der(0x30, Der(0x30, name, new byte[] { 0x05, 1, 0 }), bits), "a NULL that holds a byte");
            AssertMalformed(Der(0x30, Der(0x30, name, new byte[] { 0x05, 0, 0x05, 0 }), bits), "two parameters");
        }

        [Theory]
        [InlineData("300602010502010300", "a byte after the numbers' sequence")]
        [InlineData("3080020105020103", "a length left open")]
        [InlineData("308400000006020105020103", "a length of four bytes")]
        [InlineData("3006020185020103", "a negative modulus")]
        [InlineData("3006020180020103", "a modulus negative by its top bit alone")]
        [InlineData("3006020100020103", "a modulus of zero")]
        [InlineData("300702020005020103", "a zero before a modulus that needs none")]
        [InlineData("30080203000080020103", "two zeros before a modulus that needs one")]
        [InlineData("30050200020103", "an empty modulus")]
        [InlineData("30050201050200", "an empty exponent at the very end")]
        [InlineData("3006020105020503", "an exponent longer than what is left")]
        [InlineData("3006030105020103", "a modulus that is no integer")]
        [InlineData("3106020105020103", "a set in place of the sequence")]
        public void A_key_built_wrong_is_refused_as_malformed(string hex, string what)
            => AssertMalformed(Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(2 * i, 2), 16)).ToArray(), what, "RSA PUBLIC KEY");

        private byte[] Pkcs1Der()
        {
            var rsa = (RsaKeyParameters)_keys.Pair.Public;
            return new RsaPublicKeyStructure(rsa.Modulus, rsa.Exponent).GetDerEncoded();
        }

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
            RSAParameters key = RsaSignatureVerifier.ParsePemPublicKey(LicenseSignature.PublicKeyPem);

            Assert.Null(key.D);
            Assert.Equal(2048, new BigInteger(1, key.Modulus).BitLength);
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
            RSAParameters key = RsaSignatureVerifier.ParsePemPublicKey(LicenseSignature.PublicKeyPem);
            byte[] der = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(
                new RsaKeyParameters(false, new BigInteger(1, key.Modulus), new BigInteger(1, key.Exponent))).GetDerEncoded();
            const string pinned = "f1a59f161bd9f9be7e1122c14d7ee2f5164e0fc29e891e0f248e9f75e3ce688e";

            string fingerprint = HashUtility.Sha256Hex(der);

            Assert.True(fingerprint == pinned,
                "The embedded licence key is not the pinned one. If it was rotated on purpose, pin its fingerprint: "
                + fingerprint);
        }
    }
}
