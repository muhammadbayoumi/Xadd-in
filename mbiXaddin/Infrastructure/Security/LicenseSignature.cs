/* ========================================================================================================
 * FILE: LicenseSignature.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Security
 * --------------------------------------------------------------------------------------------------------
 * What the licence server signs, and the key that checks it: the text of a licence answer its signature
 * covers, and the public key embedded in the add-in. Lifted out of LicenseService with the check itself
 * (U-2, #135), behaviour unchanged; RsaSignatureVerifier does the checking. Licensing.Tests file-links both.
 * ======================================================================================================== */

namespace mbiXaddin.Infrastructure.Security
{
    internal static class LicenseSignature
    {
        // ═══════════════════════════════════════════════════════════════════════════════
        // RSA PUBLIC KEY — the last security barrier
        // ───────────────────────────────────────────────────────────────────────────────
        // ⚠️ Developer warning:
        //    - This is the Public Key — embedding it in the DLL is safe (not secret)
        //    - The matching Private Key is stored only in Google Apps Script (Script Properties)
        //    - A signature cannot be forged with this Public Key alone
        //
        // 🔄 To rotate: follow mbiXaddin/GUIDE/[Guide] RSALicenseVerificationSetupGuide.md, the one place the
        //    steps are written: a new key pair (part 1), the private key in Script Properties (part 2), the
        //    public key here and its fingerprint in RsaSignatureVerifierTests (part 3), and the mandatory update
        //    to users (part 5).
        //
        // 📋 Expected format (PEM format):
        //    -----BEGIN PUBLIC KEY-----
        //    MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8A...
        //    ...
        //    -----END PUBLIC KEY-----
        // ═══════════════════════════════════════════════════════════════════════════════
        public const string PublicKeyPem = @"-----BEGIN PUBLIC KEY-----
MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAphFhInPMBdnGYO+S9pT6
hcvoOdzUNv0KryzML6HqhU3PSPJWVOaGhbCRoZrunXnmmI7zk6UF9CgfBZPwj/rb
xTkRAeV0ZVocu2ji5mEjVqfQ/MeRb1LDNLw/6JMtchGWL+hKVFsNJW5F9Z0DXeJ6
sN6kZq0bUYvF99WZ/4FcWsx6cjXczkkLmfA+/IkWmhefySl/ZWv/4z2U16vuB2Ur
tBkq2Xr79CxMDTg6irHGXFJjpykgBLrTzOl7TW6iEOUphgV5SS7S9QrJYJq6IwC/
KNmxgLBnbvHDzHxGKb651E6q0KEACHaSVIgxr/zerOT6gtM/5vG46CwxStzmLgqo
yQIDAQAB
-----END PUBLIC KEY-----";

        /// <summary>
        /// Build the signing text in a format that matches Apps Script ResponseFactory._buildSigningPayload() 1:1
        /// (the repository's copy of the script is mbiXaddin/Apps Script/ServerAppScript.txt).
        /// Any change here must be synchronized with the server or all verifications will fail.
        /// </summary>
        public static string BuildPayload(
            string hwid, string status, string plan,
            string expiry, string region, string timestamp)
        {
            return string.Join("|",
                hwid ?? "",
                status ?? "",
                plan ?? "",
                expiry ?? "",
                region ?? "",
                timestamp ?? "");
        }
    }
}
