using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds LicenseService's signature check to RsaSignatureVerifier and LicenseSignature (U-2, #135).
    ///
    /// LicenseService reaches the network, the database and the disk, so no test project can link it.
    /// RsaSignatureVerifier checks an RSA signature, and LicenseSignature carries the licence's public key and
    /// builds the text the server signs. Licensing.Tests tests both. These guards hold the service to them in four
    /// ways. The online answer and the offline proof are both trusted only through VerifyRsaSignature, each with
    /// this machine's HWID. VerifyRsaSignature hands the work to the verifier with the licence's key and payload
    /// and logs an unexpected failure. No second copy of the check, its payload or its key is left in the
    /// service. And VerifyRsaSignature and ValidateResponseSignature are each pinned whole, for an edit that
    /// leaves the checked text in place. Beside the service, the repository's copy of the server script is held
    /// to the signed text LicenseSignature rebuilds.
    ///
    /// Not held here: the deployed server script; string literals, which the scrubber blanks (the failure
    /// reasons, the log texts); and the rest of the offline restore. Its expiry, status and grace decisions are
    /// OfflineEntitlementPolicy's, tested in OfflineEntitlementPolicyTests; how the restore reads the proof file,
    /// and deletes it anywhere but on a refused signature, is held by nothing. The field checks and the
    /// ±5-minute check in ValidateResponseSignature are held as text, by its pin and by the limit's constant,
    /// and no test runs them.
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

        /// <summary>
        /// How many times dense code names hwid once <paramref name="held"/> is taken out: a read, or a write by any
        /// spelling (=, a compound operator, a deconstruction, ref, out), since each one names it.
        /// </summary>
        private static int HwidOutside(string dense, params string[] held)
        {
            foreach (string text in held)
                dense = dense.Replace(text, " ");
            return Count(dense, "hwid");
        }

        // The request sends the HWID as it was read, as a member of its initializer: hwid=hwid between { or , and
        // , or }. Anchored on both sides, so a write such as hwid=hwidFrom(x) is not taken for it.
        private static readonly Regex SentAsRead = new Regex(@"(?<=[{,])hwid=hwid(?=[,}])");

        private const string OnlineRead = "varhwid=_device.GetDeviceID();";
        private const string OfflineRead = "stringhwid=_device.GetDeviceID();boolsignatureValid=VerifyRsaSignature(dto,hwid).IsValid;";

        private const string CheckLicenseAsyncSignature = "publicasyncTask<UserProfile>CheckLicenseAsync(boolforceRefresh=false)";
        private const string TryRestoreFromProofSignature = "privateboolTryRestoreFromProof()";

        // From the decoded answer to the profile mapped from it, as one piece of text, so nothing can come between:
        // no refusal that falls through, no check skipped for some answers, no HWID taken from the answer itself.
        // The interpolated log and failure texts read as "$" once scrubbed.
        private const string OnlineSpan =
            "vardto=JsonConvert.DeserializeObject<LicenseResponseDto>(response.Data);" +
            "varvalidationResult=ValidateResponseSignature(dto,hwid);" +
            "if(!validationResult.IsValid){_logger?.LogError($,null,SourceName);HandleApiFailure($);return_currentUser;}" +
            "scope?.Update(,);varnewProfile=MapDto(dto,hwid);";

        // From the policy's verdict to the profile mapped from the proof, as one piece of text: a refusal returns
        // before the mapping, and a proof whose signature fails is deleted.
        private const string OfflineSpan =
            "varverdict=OfflineEntitlementPolicy.Evaluate(signatureValid,statusActive,hasExpiry,expiryUtc," +
            "signedAtUtc,DateTime.UtcNow,ReadProofWatermarkUtc());" +
            "if(verdict!=OfflineEntitlementVerdict.Grant){_logger?.LogWarning($,SourceName);" +
            "if(verdict==OfflineEntitlementVerdict.SignatureInvalid)DeleteProof();returnfalse;}" +
            "varprofile=MapDto(dto,hwid);";

        /// <summary>
        /// Why CheckLicenseAsync's body, dense and scrubbed, could apply an answer that has not passed the shared
        /// check with this machine's HWID; null when it cannot.
        /// </summary>
        private static string OnlineProblem(string pipeline)
        {
            if (Count(pipeline, OnlineRead) != 1)
                return "CheckLicenseAsync must read this machine's HWID once, the one it sends and then checks the answer against.";
            if (!Has(pipeline, OnlineSpan))
                return "CheckLicenseAsync must check the decoded answer with this machine's HWID, return keeping the " +
                       "profile it had when the check fails, and only then map the answer.";
            if (Count(pipeline, "MapDto(") != 1)
                return "CheckLicenseAsync must map the answer once, after the check.";
            if (HwidOutside(SentAsRead.Replace(pipeline, " "), OnlineRead, OnlineSpan) != 0)
                return "CheckLicenseAsync may name hwid only where it reads it, where the request sends it as read " +
                       "(hwid = hwid), and in the check and the mapping: anywhere else, it could change before the check.";
            return null;
        }

        /// <summary>
        /// Why TryRestoreFromProof's body, dense and scrubbed, could trust a proof that has not passed the shared
        /// check with this machine's HWID; null when it cannot.
        /// </summary>
        private static string OfflineProblem(string body)
        {
            // A proof copied from another machine fails because the payload is rebuilt with this machine's HWID.
            // Verified with the HWID stored in the proof, the copy would pass.
            if (!Has(body, OfflineRead))
                return "TryRestoreFromProof must verify the proof with this machine's HWID, read just before the check.";
            if (Count(body, "signatureValid") != 2)
                return "TryRestoreFromProof must set signatureValid once, from the check, and read it once, in the policy.";
            if (!Has(body, OfflineSpan))
                return "TryRestoreFromProof must hand the check's verdict to OfflineEntitlementPolicy, and return " +
                       "before mapping the proof unless the policy grants it.";
            if (Count(body, "MapDto(") != 1)
                return "TryRestoreFromProof must map the proof once, after the policy's grant.";
            if (HwidOutside(body, OfflineRead, OfflineSpan) != 0)
                return "TryRestoreFromProof may name hwid only where it reads it and checks the proof, and in the " +
                       "mapping: anywhere else, it could change the HWID the restored profile carries.";
            return null;
        }

        [Fact]
        public void The_online_answer_is_applied_only_after_the_shared_check_passes_with_this_machines_hwid()
        {
            string service = Service();
            string check = SourceTextGuard.Body(service,
                "privateSignatureValidationResultValidateResponseSignature(LicenseResponseDtodto,stringhwid)");

            Assert.True(Has(check, "returnVerifyRsaSignature(dto,hwid);"),
                "ValidateResponseSignature must end by returning VerifyRsaSignature's verdict for the caller's HWID.");
            Assert.True(Count(check, "SignatureValidationResult.Ok(") == 0,
                "ValidateResponseSignature must never pass an answer itself; only the shared check may.");

            string problem = OnlineProblem(SourceTextGuard.Body(service, CheckLicenseAsyncSignature));
            Assert.True(problem == null, problem);
        }

        [Fact]
        public void The_offline_proof_is_trusted_only_through_the_shared_check_with_this_machines_hwid()
        {
            string problem = OfflineProblem(SourceTextGuard.Body(Service(), TryRestoreFromProofSignature));
            Assert.True(problem == null, problem);
        }

        [Fact]
        public void The_online_and_offline_checks_see_an_answer_or_a_proof_trusted_around_the_check()
        {
            // Two bodies the checks accept, dense and scrubbed as they read them and built around the held spans,
            // then edited in the ways the merge gate on #247 found the first version of these checks let through.
            string online = "{varhwid=_device.GetDeviceID();varmac=_device.GetMacAddress();" +
                            "varrequest=new{token=ApiToken,hwid=hwid,mac=mac};" +
                            "if(!response.Success){HandleApiFailure(response.ErrorMessage,response.StatusCode);return_currentUser;}" +
                            OnlineSpan + "return_currentUser;}";
            Assert.Null(OnlineProblem(online));

            const string refusal = "if(!validationResult.IsValid){_logger?.LogError($,null,SourceName);HandleApiFailure($);return_currentUser;}";
            // The refusal falls through to the mapping...
            Assert.NotNull(OnlineProblem(Edited(online, refusal, "if(!validationResult.IsValid)_logger?.LogError($,null,SourceName);HandleApiFailure($);")));
            Assert.NotNull(OnlineProblem(Edited(online, "HandleApiFailure($);return_currentUser;}", "HandleApiFailure($);if(!forceRefresh)return_currentUser;}")));
            // ...the check is skipped for some answers...
            Assert.NotNull(OnlineProblem(Edited(online, "varvalidationResult=", "if(dto?.Signature!=null){varvalidationResult=")));
            // ...the HWID is changed after it is read, after the answer or before it, with an = or without one...
            Assert.NotNull(OnlineProblem(Edited(online, "(response.Data);", "(response.Data);hwid=dto?.Hwid??hwid;")));
            Assert.NotNull(OnlineProblem(Edited(online, "varmac=_device.GetMacAddress();", "varmac=_device.GetMacAddress();hwid??=Environment.MachineName;")));
            Assert.NotNull(OnlineProblem(Edited(online, "vardto=", "(hwid,mac)=(JsonConvert.DeserializeObject<LicenseResponseDto>(response.Data)?.Hwid??hwid,mac);vardto=")));
            Assert.NotNull(OnlineProblem(Edited(online, "vardto=", "Interlocked.Exchange(refhwid,JsonConvert.DeserializeObject<LicenseResponseDto>(response.Data)?.Hwid??hwid);vardto=")));
            Assert.NotNull(OnlineProblem(Edited(online, "vardto=", "hwids.TryGetValue(response.Data,outhwid);vardto=")));
            Assert.NotNull(OnlineProblem(Edited(online, "varmac=_device.GetMacAddress();", "varmac=_device.GetMacAddress();if(mac!=null){hwid=hwidFrom(mac);}")));
            // (Any other use is a change to this guard, even one that only reads the HWID: a comparison, or the HWID
            // sent a second time under another name. The request may send it from anywhere in its initializer.)
            Assert.NotNull(OnlineProblem(Edited(online, "varmac=", "if(hwid==null)return_currentUser;varmac=")));
            Assert.NotNull(OnlineProblem(Edited(online, "{token=ApiToken,hwid=hwid,mac=mac}", "{token=ApiToken,hwid=hwid,myhwid=hwid,mac=mac}")));
            Assert.Null(OnlineProblem(Edited(online, "{token=ApiToken,hwid=hwid,mac=mac}", "{hwid=hwid,token=ApiToken,mac=mac}")));
            // ...or an answer is mapped somewhere the check does not stand before.
            Assert.NotNull(OnlineProblem(Edited(online, "if(!response.Success){", "if(!response.Success){MapDto(null,hwid);")));

            string offline = "{stringhwid=_device.GetDeviceID();boolsignatureValid=VerifyRsaSignature(dto,hwid).IsValid;" +
                             "boolhasExpiry=!string.IsNullOrWhiteSpace(dto.ExpiryString);" + OfflineSpan + "returntrue;}";
            Assert.Null(OfflineProblem(offline));

            // The proof is checked with the HWID it carries, or that HWID is added as a second chance...
            Assert.NotNull(OfflineProblem(Edited(offline, "VerifyRsaSignature(dto,hwid).IsValid;", "VerifyRsaSignature(dto,dto.Hwid).IsValid;")));
            Assert.NotNull(OfflineProblem(Edited(offline, "VerifyRsaSignature(dto,hwid).IsValid;", "VerifyRsaSignature(dto,hwid).IsValid;signatureValid|=VerifyRsaSignature(dto,dto.Hwid).IsValid;")));
            // ...the HWID the restored profile carries is changed after the check, with an = or without one...
            Assert.NotNull(OfflineProblem(Edited(offline, "boolhasExpiry=", "hwid=dto.Hwid;boolhasExpiry=")));
            Assert.NotNull(OfflineProblem(Edited(offline, "boolhasExpiry=", "Interlocked.Exchange(refhwid,dto.Hwid);boolhasExpiry=")));
            Assert.NotNull(OfflineProblem(Edited(offline, "boolhasExpiry=", "(hwid,_)=(dto.Hwid,0);boolhasExpiry=")));
            // ...or the policy's refusal of a failed signature is not obeyed.
            Assert.NotNull(OfflineProblem(Edited(offline, "if(verdict!=OfflineEntitlementVerdict.Grant)", "if(verdict!=OfflineEntitlementVerdict.Grant&&verdict!=OfflineEntitlementVerdict.SignatureInvalid)")));
        }

        [Fact]
        public void An_online_answer_is_accepted_only_within_five_minutes_of_its_signing()
        {
            // ValidateResponseSignature's pin holds the check that reads the limit, not the limit itself.
            Assert.True(Has(Service(), "privateconstintMaxTimestampSkewMinutes=5;"),
                "LicenseService's replay window must stay at five minutes either way (MaxTimestampSkewMinutes = 5).");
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
        /// The pieces of the check as LicenseService had them before U-2, and as the check has them since #2012. Any of
        /// them in the service is a second copy of the check, its payload or its key, which can drift from the tested one.
        /// </summary>
        private static readonly string[] SecondCopyShapes =
        {
            "SignerUtilities.", "PemReader", ".VerifySignature(", "BuildSigningPayload", "ParsePemPublicKey",
            "usingOrg.BouncyCastle", "conststringPublicKeyPem", "classSignatureValidationResult",
            "BigInteger.ModPow(", "RSACng", "RSA.Create(", "RSACryptoServiceProvider", ".VerifyData(", ".VerifyHash(",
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

            // And the check as it stands since #2012, and .NET's other ways to one.
            Assert.Equal("BigInteger.ModPow(", SecondCopyIn("varsigned=BigInteger.ModPow(value,exponent,modulus);"));
            Assert.Equal("RSACng", SecondCopyIn("using(varrsa=newRSACng())"));
            Assert.Equal("RSA.Create(", SecondCopyIn("using(varrsa=RSA.Create())"));
            Assert.Equal("RSACryptoServiceProvider", SecondCopyIn("using(varrsa=newRSACryptoServiceProvider())"));
            Assert.Equal(".VerifyData(", SecondCopyIn("isValid=rsa.VerifyData(dataBytes,signatureBytes,"));
            Assert.Equal(".VerifyHash(", SecondCopyIn("isValid=rsa.VerifyHash(hash,signatureBytes,"));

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
