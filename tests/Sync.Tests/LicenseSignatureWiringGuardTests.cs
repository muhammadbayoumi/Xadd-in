using System;
using System.IO;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds LicenseService's signature check to RsaSignatureVerifier and LicenseSignature (U-2, #135).
    ///
    /// LicenseService reaches the network, the database and the disk, so no test project can link it.
    /// RsaSignatureVerifier checks an RSA signature, and LicenseSignature carries the licence's public key and
    /// builds the text the server signs. Core.Tests tests both. These guards hold the service to them in four
    /// ways. The online answer and the offline proof are both trusted only through VerifyRsaSignature, each with
    /// this machine's HWID. VerifyRsaSignature hands the work to the verifier with the licence's key and payload
    /// and logs an unexpected failure. No second copy of the check, its payload or its key is left in the
    /// service. And VerifyRsaSignature and ValidateResponseSignature are each pinned whole, for an edit that
    /// leaves the checked text in place. Beside the service, the repository's copy of the server script is held
    /// to the signed text LicenseSignature rebuilds.
    ///
    /// Not held here: the deployed server script; string literals, which the scrubber blanks (the failure
    /// reasons, the log texts); and the rest of the offline restore. Its expiry, status and grace decisions are OfflineEntitlementPolicy's,
    /// tested in OfflineEntitlementPolicyTests; how the restore reads and deletes the proof file is held by
    /// nothing. The field and ±5-minute checks in ValidateResponseSignature are held as text by its pin, and
    /// no test runs them.
    /// </summary>
    public class LicenseSignatureWiringGuardTests
    {
        private static readonly string[] ServicePath = { "mbiXaddin", "Infrastructure", "Security", "LicenseService.cs" };

        private static string Service() => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(ServicePath));

        private static int Count(string text, string token)
        {
            int count = 0;
            for (int at = text.IndexOf(token, StringComparison.Ordinal); at >= 0;
                 at = text.IndexOf(token, at + token.Length, StringComparison.Ordinal))
                count++;
            return count;
        }

        private static bool Has(string text, string token) => text.IndexOf(token, StringComparison.Ordinal) >= 0;

        [Fact]
        public void The_online_answer_is_applied_only_after_the_shared_check_passes_with_this_machines_hwid()
        {
            string service = Service();
            string check = SourceTextGuard.Body(service,
                "privateSignatureValidationResultValidateResponseSignature(LicenseResponseDtodto,stringhwid)");
            string pipeline = SourceTextGuard.Body(service, "publicasyncTask<UserProfile>CheckLicenseAsync(boolforceRefresh=false)");

            Assert.True(Has(check, "returnVerifyRsaSignature(dto,hwid);"),
                "ValidateResponseSignature must end by returning VerifyRsaSignature's verdict for the caller's HWID.");
            Assert.True(Count(check, "SignatureValidationResult.Ok(") == 0,
                "ValidateResponseSignature must never pass an answer itself; only the shared check may.");

            Assert.True(Count(pipeline, "varhwid=_device.GetDeviceID();") == 1,
                "CheckLicenseAsync must read this machine's HWID once, the one it sends and then checks the answer against.");

            const string gate = "varvalidationResult=ValidateResponseSignature(dto,hwid);if(!validationResult.IsValid)";
            string refused = SourceTextGuard.Body(pipeline, gate);
            Assert.True(refused.EndsWith("return_currentUser;}", StringComparison.Ordinal),
                "CheckLicenseAsync must return, keeping the profile it had, when the answer fails the check.");
            Assert.True(Count(pipeline, "MapDto(") == 1
                        && pipeline.IndexOf("MapDto(dto,hwid)", StringComparison.Ordinal) > pipeline.IndexOf(gate, StringComparison.Ordinal),
                "CheckLicenseAsync must map the answer once, and only after the check.");
        }

        [Fact]
        public void The_offline_proof_is_trusted_only_through_the_shared_check_with_this_machines_hwid()
        {
            string body = SourceTextGuard.Body(Service(), "privateboolTryRestoreFromProof()");

            // A proof copied from another machine fails because the payload is rebuilt with this machine's
            // HWID. Verified with the HWID stored in the proof, the copy would pass.
            Assert.True(Has(body, "stringhwid=_device.GetDeviceID();boolsignatureValid=VerifyRsaSignature(dto,hwid).IsValid;"),
                "TryRestoreFromProof must verify the proof with this machine's HWID, read just before the check.");
            Assert.True(Count(body, "signatureValid=") == 1,
                "TryRestoreFromProof must set signatureValid once, from the check, and never overwrite it.");
            Assert.True(Has(body, "OfflineEntitlementPolicy.Evaluate(signatureValid,"),
                "TryRestoreFromProof must hand the check's verdict to OfflineEntitlementPolicy.");
        }

        [Fact]
        public void The_shared_check_hands_the_work_to_the_verifier_and_logs_an_unexpected_failure()
        {
            string body = SourceTextGuard.Body(Service(),
                "privateSignatureValidationResultVerifyRsaSignature(LicenseResponseDtodto,stringhwid)");

            Assert.True(Has(body,
                    "varresult=RsaSignatureVerifier.Verify(LicenseSignature.PublicKeyPem," +
                    "LicenseSignature.BuildPayload(hwid,dto.Status,dto.Plan,dto.ExpiryString,dto.Region,dto.Timestamp)," +
                    "dto.Signature);"),
                "VerifyRsaSignature must verify the answer's signature with the licence key, over the payload built " +
                "from the caller's HWID and the answer's raw fields in the server's order.");
            Assert.True(Has(body, "if(result.UnexpectedError!=null)_logger?.LogError(,result.UnexpectedError,SourceName);"),
                "VerifyRsaSignature must log an unexpected failure as an error, with its exception.");
            Assert.True(Has(body, "returnresult;"), "VerifyRsaSignature must return the verifier's verdict.");
        }

        /// <summary>
        /// The pieces of the check as LicenseService had them before U-2. Any of them in the service again is a
        /// second copy of the check, its payload or its key, which can drift from the tested one.
        /// </summary>
        private static readonly string[] SecondCopyShapes =
        {
            "SignerUtilities.", "PemReader", ".VerifySignature(", "BuildSigningPayload", "ParsePemPublicKey",
            "usingOrg.BouncyCastle", "conststringPublicKeyPem", "classSignatureValidationResult",
        };

        private static string SecondCopyIn(string denseScrubbed)
        {
            foreach (string shape in SecondCopyShapes)
                if (Has(denseScrubbed, shape)) return shape;
            return null;
        }

        [Fact]
        public void No_second_copy_of_the_check_its_payload_or_its_key_is_left_in_the_service()
        {
            Assert.Null(SecondCopyIn(Service()));

            // The key is a literal, which the scrubber blanks, so its text is looked for in the file as written.
            string raw = File.ReadAllText(Path.Combine(SourceTextGuard.RepoRoot(), Path.Combine(ServicePath)));
            Assert.True(raw.IndexOf("PUBLIC KEY-----", StringComparison.Ordinal) < 0,
                "LicenseService.cs holds a PEM key again; the licence key lives in LicenseSignature only.");
        }

        [Fact]
        public void The_check_for_a_second_copy_sees_the_code_it_replaced()
        {
            // VerifyRsaSignature's core and the embedded key as LicenseService had them before U-2, scrubbed
            // and dense as Service() reads them: the shapes the check must still flag.
            Assert.Equal("BuildSigningPayload", SecondCopyIn("stringrawToVerify=BuildSigningPayload(hwid,dto.Status,"));
            Assert.Equal("SignerUtilities.", SecondCopyIn("varverifier=SignerUtilities.GetSigner();"));
            Assert.Equal(".VerifySignature(", SecondCopyIn("boolisValid=verifier.VerifySignature(signatureBytes);"));
            Assert.Equal("ParsePemPublicKey", SecondCopyIn("varpublicKeyParams=ParsePemPublicKey(PublicKeyPem);"));
            Assert.Equal("PemReader", SecondCopyIn("varpemReader=newPemReader(reader);"));
            Assert.Equal("usingOrg.BouncyCastle", SecondCopyIn("usingOrg.BouncyCastle.Security;"));
            Assert.Equal("conststringPublicKeyPem", SecondCopyIn("privateconststringPublicKeyPem=;"));
            Assert.Equal("classSignatureValidationResult", SecondCopyIn("privatesealedclassSignatureValidationResult{"));

            Assert.Null(SecondCopyIn("varresult=RsaSignatureVerifier.Verify(LicenseSignature.PublicKeyPem,"));
        }

        [Fact]
        public void The_server_scripts_copy_signs_the_fields_the_client_rebuilds_in_the_same_order()
        {
            // The server signs the text its _buildSigningPayload builds, and LicenseSignature.BuildPayload must
            // rebuild it exactly; the two are written in two languages, so each side is held here as text. The
            // repository keeps a copy of the deployed script, and this holds the copy and the client to the same
            // six fields, in the same order, joined by the same bar: an edit to one side alone fails. It cannot
            // see the deployed script itself. RsaSignatureVerifierTests holds what the client's text produces.
            string script = SourceTextGuard.Dense(File.ReadAllText(
                Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin", "Apps Script", "ServerAppScript.txt")));
            Assert.Equal(
                "{return[data.hwid||\"\",data.status||\"\",data.plan||\"\",data.expiry||\"\",data.region||\"\",data.timestamp||\"\"].join(\"|\");}",
                SourceTextGuard.Body(script, "_buildSigningPayload:function(data)"));

            string client = SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Security", "LicenseSignature.cs"));
            Assert.Equal(
                "{returnstring.Join(,hwid??,status??,plan??,expiry??,region??,timestamp??);}",
                SourceTextGuard.Body(client,
                    "publicstaticstringBuildPayload(stringhwid,stringstatus,stringplan,stringexpiry,stringregion,stringtimestamp)"));
        }

        // ── Each method pinned whole ──
        //
        // Today's code of the two methods, as LicenseService.cs has it. Both sides are scrubbed of comments and
        // literals and stripped of whitespace before they are compared, so a comment, a log text or a failure
        // reason may change without tripping the pin, and any change to the code trips it. If the change is
        // deliberate, check it against RsaSignatureVerifierTests and the checks above, then paste the new method
        // here.

        private const string ValidateResponseSignatureToday = """
            private SignatureValidationResult ValidateResponseSignature(LicenseResponseDto dto, string hwid)
            {
                // ── 1. Basic validation ──
                if (dto == null)
                    return SignatureValidationResult.Fail("DTO is null");

                if (string.IsNullOrEmpty(dto.Signature))
                    return SignatureValidationResult.Fail("Response missing signature");

                if (string.IsNullOrEmpty(dto.Timestamp))
                    return SignatureValidationResult.Fail("Response missing timestamp (replay protection)");

                // ── 2. Timestamp validation (prevents replay attacks) ──
                if (!LicenseServerTime.TryParseInstant(dto.Timestamp, out var responseTime))
                {
                    return SignatureValidationResult.Fail(
                        $"Invalid timestamp format: '{dto.Timestamp}'");
                }

                var skew = DateTime.UtcNow - responseTime.ToUniversalTime();
                if (Math.Abs(skew.TotalMinutes) > MaxTimestampSkewMinutes)
                {
                    return SignatureValidationResult.Fail(
                        $"Timestamp skew too large: {skew.TotalMinutes:F1} min " +
                        $"(limit: ±{MaxTimestampSkewMinutes} min). Check system clock.");
                }

                // ── 3+4. Actual signature verification (the core shared with the offline restore path) ──
                return VerifyRsaSignature(dto, hwid);
            }
            """;

        private const string VerifyRsaSignatureToday = """
            private SignatureValidationResult VerifyRsaSignature(LicenseResponseDto dto, string hwid)
            {
                var result = RsaSignatureVerifier.Verify(
                    LicenseSignature.PublicKeyPem,
                    LicenseSignature.BuildPayload(
                        hwid,
                        dto.Status,
                        dto.Plan,
                        dto.ExpiryString,   // must use the raw string, not the DateTime
                        dto.Region,
                        dto.Timestamp),
                    dto.Signature);

                if (result.UnexpectedError != null)
                    _logger?.LogError("Unexpected error during signature verification", result.UnexpectedError, SourceName);

                return result;
            }
            """;

        /// <summary>The body of the one method in <paramref name="source"/>, scrubbed and dense as Service() reads it.</summary>
        private static string Pinned(string source, out string signature)
        {
            string dense = SourceTextGuard.Dense(SourceTextGuard.Scrub(source));
            signature = dense.Substring(0, dense.IndexOf('{'));
            return SourceTextGuard.Body(dense, signature);
        }

        private static string Around(string text, int at)
        {
            int from = Math.Max(0, at - 30);
            return text.Substring(from, Math.Min(text.Length, at + 50) - from);
        }

        private static string Edited(string text, string from, string to)
        {
            Assert.Contains(from, text);
            return text.Replace(from, to);
        }

        [Theory]
        [InlineData("ValidateResponseSignature", ValidateResponseSignatureToday)]
        [InlineData("VerifyRsaSignature", VerifyRsaSignatureToday)]
        public void Each_check_method_is_the_code_these_guards_were_written_against(string method, string today)
        {
            string pinned = Pinned(today, out string signature);
            Assert.StartsWith("privateSignatureValidationResult" + method + "(", signature);
            string now = SourceTextGuard.Body(Service(), signature);

            int at = 0;
            while (at < pinned.Length && at < now.Length && pinned[at] == now[at]) at++;
            Assert.True(now == pinned,
                method + " has changed, and the checks above may not see how. If the change is deliberate, check it " +
                "against RsaSignatureVerifierTests, then paste the new method into " + method + "Today. First " +
                "difference, pinned: ..." + Around(pinned, at) + "... now: ..." + Around(now, at) + "...");
        }

        [Fact]
        public void The_pin_sees_a_change_to_the_code_and_not_to_a_comment_or_a_literal()
        {
            // A skew limit loosened, which none of the targeted checks reads, changes the pinned body...
            string loosened = Edited(ValidateResponseSignatureToday,
                "> MaxTimestampSkewMinutes", "> MaxTimestampSkewMinutes * 60");
            Assert.NotEqual(Pinned(ValidateResponseSignatureToday, out _), Pinned(loosened, out _));

            // ...and so does a verdict passed on without the verifier's word...
            string waved = Edited(VerifyRsaSignatureToday, "return result;", "return SignatureValidationResult.Ok();");
            Assert.NotEqual(Pinned(VerifyRsaSignatureToday, out _), Pinned(waved, out _));

            // ...while a failure reason, a log text and a comment leave it as it was.
            string reworded = Edited(ValidateResponseSignatureToday, "Response missing signature", "The answer carries no signature");
            reworded = Edited(reworded, "// ── 1. Basic validation ──", "// ── 1. Fields present ──");
            string relogged = Edited(VerifyRsaSignatureToday, "Unexpected error during signature verification", "Signature check crashed");
            Assert.Equal(Pinned(ValidateResponseSignatureToday, out _), Pinned(reworded, out _));
            Assert.Equal(Pinned(VerifyRsaSignatureToday, out _), Pinned(relogged, out _));
        }
    }
}
