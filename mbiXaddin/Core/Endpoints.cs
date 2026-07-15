// Endpoints.cs — central remote endpoint URIs (public Google Sheet + Apps Script), resolved per build.
// The Script URL gates license verification; it is extractable from the assembly, so real protection lives server-side.

using System;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central remote endpoints (URIs).
    ///
    /// ─── Environment separation ───
    /// DEBUG  → dev branch  + test Script URL (if any)
    /// RELEASE → main branch + production Script URL
    /// (Currently both resolve to 'main' — see GitBranch below.)
    ///
    /// ─── Security note (N2-A) ───
    /// These URLs are a public Google Sheet and a Google Apps Script (exec URL). The Script URL
    /// is the most sensitive because it gates license verification. It is embedded in plaintext
    /// and is trivially extractable by decompiling the assembly, so the REAL protection must live
    /// on the SERVER: the Apps Script must authenticate callers (shared secret / signed request)
    /// and rate-limit — it must NOT rely on URL secrecy. Client-side obfuscation
    /// (SecurityContext.Deobfuscate) would only raise the bar slightly and is optional.
    /// </summary>
    public static class Endpoints
    {
        // ═══════════════════════════════════════════════════════════
        // Environment separation — DEBUG hits dev, RELEASE hits main
        // ═══════════════════════════════════════════════════════════

#if DEBUG
        private const string GitBranch = "main"; //change it to another branch
#else
        private const string GitBranch = "main";
#endif

        private const string GithubRawBase =
            "https://raw.githubusercontent.com/muhammadbayoumi/mbi-addin/" + GitBranch;

        private const string GoogleSheetBase =
            "https://docs.google.com/spreadsheets/d/e/2PACX-1vTg9_7sw453ZaaHA-56WxQKIXwmpOkryauPiz9dUK688dXhXIXskHzsadUoCy86kkikrFPdwybHYNf0/pub";

        // ─── Google Apps Script — most sensitive endpoint (gates licensing) ───
        // Real hardening is server-side (auth + rate-limit on the Script). Optional client-side
        // obfuscation via SecurityContext.Deobfuscate() can be added later as defense-in-depth.
#if DEBUG
        private const string GoogleScriptExecUrl =
            "https://script.google.com/macros/s/AKfycbw_21RKtbSCbWFK-5exIQYfFm9tKV0vTTFqg3JE_-Jrs2TmxKLwlA-CWqA8tR7ro7g/exec";
#else
        private const string GoogleScriptExecUrl =
            "https://script.google.com/macros/s/AKfycbw_21RKtbSCbWFK-5exIQYfFm9tKV0vTTFqg3JE_-Jrs2TmxKLwlA-CWqA8tR7ro7g/exec";
#endif

        // ═══════════════════════════════════════════════════════════
        // Core
        // ═══════════════════════════════════════════════════════════
        public static readonly Uri VersionCheckUri = new Uri(GithubRawBase + "/version.json");
        public static readonly Uri LicenseApiUri = new Uri(GoogleScriptExecUrl);

        // ═══════════════════════════════════════════════════════════
        // System metadata tables
        // ═══════════════════════════════════════════════════════════
        public static readonly Uri SysDefinitionsUri = BuildSheetUri("1974308164");
        public static readonly Uri SysSchemaRulesUri = BuildSheetUri("1666369555");
        public static readonly Uri SysDataSourcesUri = BuildSheetUri("434807667");
        public static readonly Uri SysDataMapUri = BuildSheetUri("2085184385");
        public static readonly Uri SysExportViewsUri = BuildSheetUri("756534895");
        public static readonly Uri SysRibbonControlsUri = BuildSheetUri("1089316777");

        // ═══════════════════════════════════════════════════════════
        // Assets
        // ═══════════════════════════════════════════════════════════
        public static readonly Uri IconsMapUri = new Uri(GithubRawBase + "/Icons/icons_map.json");
        public static readonly string IconsBaseUrl = GithubRawBase + "/Icons/";
        public static readonly Uri SheetsMapUri = new Uri(GithubRawBase + "/Sheets/sheets_map.json");
        public static readonly string SheetsBaseUrl = GithubRawBase + "/Sheets/";

        /// <summary>
        /// License plans catalog (names + prices) shown in the activation dialog. Owner-authored JSON on the
        /// repo root — same pattern as icons_map.json. Fetched in the background and cached locally; until the
        /// file is published it 404s and the dialog falls back to LicensePlanCatalog's embedded default.
        /// </summary>
        public static readonly Uri PlansUri = new Uri(GithubRawBase + "/plans.json");

        // ═══════════════════════════════════════════════════════════
        // Support / contact — surfaced in the license-activation dialog
        // (LicenseActivationDialog). These are NOT secrets; they are public
        // links the user is meant to open.
        // ═══════════════════════════════════════════════════════════

        /// <summary>Product website — opened by the "Visit website" link in the activation dialog.</summary>
        public static readonly Uri WebsiteUri = new Uri("https://muhammadbayoumi.github.io/mbiXsite/");

        /// <summary>
        /// Support WhatsApp number in FULL INTERNATIONAL format, DIGITS ONLY —
        /// no '+', no spaces, no leading zeros (this is what wa.me expects).
        /// Example for Egypt: "201001234567"  ·  for Saudi Arabia: "9665XXXXXXXX".
        /// TODO(owner): replace the placeholder below with the real support number.
        /// If left as the placeholder, the dialog's Send button falls back to
        /// copying the Device ID and opening the website instead.
        /// </summary>
        public const string SupportWhatsAppNumber = "00201146712982";

        private static Uri BuildSheetUri(string gid) =>
            new Uri(GoogleSheetBase + "?gid=" + gid + "&single=true&output=tsv");
    }
}