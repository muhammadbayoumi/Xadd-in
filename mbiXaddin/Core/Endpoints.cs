// Endpoints.cs - central remote endpoint URIs (public Google Sheet + Apps Script).
// The values are authored in Core/endpoints.json (EmbeddedResource) and resolved by EndpointCatalog.
// The Script URL gates license verification; it is extractable from the assembly, so real protection lives server-side.

using System;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central remote endpoints (URIs).
    ///
    /// --- Where the values come from ---
    /// Every member below is read from the embedded Core/endpoints.json via <see cref="EndpointCatalog"/>.
    /// Edit that file to change an endpoint; a rebuild is required, which is the deliberate trade for
    /// keeping the Google Sheet tab URLs out of any file on disk (the same stance SchemaGuard takes by
    /// excluding SOURCE_URI from _SYS_DATA_SOURCES, and SqlBuilderService by keeping it RAM-only).
    ///
    /// Any value that is missing or malformed falls back INDIVIDUALLY to the compiled literal in
    /// EndpointCatalog.Defaults() and is recorded in EndpointCatalog.Current.Diagnostics. A typo can
    /// degrade one endpoint; it can never leave the add-in silently offline. See the EndpointCatalog file
    /// header for why that guarantee is load-bearing.
    ///
    /// --- Security note (N2-A) ---
    /// These URLs are a public Google Sheet and a Google Apps Script (exec URL). The Script URL
    /// is the most sensitive because it gates license verification AND carries telemetry. It is embedded
    /// in plaintext and is trivially extractable by decompiling the assembly, so the REAL protection must
    /// live on the SERVER: the Apps Script must authenticate callers (shared secret / signed request)
    /// and rate-limit - it must NOT rely on URL secrecy.
    /// </summary>
    public static class Endpoints
    {
        private static EndpointCatalog Catalog => EndpointCatalog.Current;

        // ===========================================================
        // Core
        // ===========================================================
        public static readonly Uri VersionCheckUri = Catalog.VersionCheck;
        public static readonly Uri LicenseApiUri = Catalog.LicenseApi;

        // ===========================================================
        // System metadata tables
        // ===========================================================
        public static readonly Uri SysDefinitionsUri = Catalog.SysDefinitions;
        public static readonly Uri SysSchemaRulesUri = Catalog.SysSchemaRules;
        public static readonly Uri SysDataSourcesUri = Catalog.SysDataSources;
        public static readonly Uri SysDataMapUri = Catalog.SysDataMap;
        public static readonly Uri SysExportViewsUri = Catalog.SysExportViews;
        public static readonly Uri SysRibbonControlsUri = Catalog.SysRibbonControls;
        public static readonly Uri SysRegionsUri = Catalog.SysRegions;

        // ===========================================================
        // Assets
        // ===========================================================
        public static readonly Uri IconsMapUri = Catalog.IconsMap;
        public static readonly string IconsBaseUrl = Catalog.IconsBase;

        // Managed DATA assets — same delivery model as icons, own manifest and own version line.
        public static readonly Uri AssetsMapUri = Catalog.AssetsMap;
        public static readonly string AssetsBaseUrl = Catalog.AssetsBase;

        /// <summary>
        /// License plans catalog (names + prices) shown in the activation dialog. Owner-authored JSON on the
        /// repo root - same pattern as icons_map.json. Fetched in the background and cached locally.
        /// </summary>
        public static readonly Uri PlansUri = Catalog.Plans;

        // ===========================================================
        // Support / contact - surfaced in the license-activation dialog
        // (LicenseActivationDialog). These are NOT secrets; they are public
        // links the user is meant to open.
        // ===========================================================

        /// <summary>Product website - opened by the "Visit website" link in the activation dialog.</summary>
        public static readonly Uri WebsiteUri = Catalog.Website;

        /// <summary>
        /// Support WhatsApp number in FULL INTERNATIONAL format, DIGITS ONLY -
        /// no '+', no spaces, no leading zeros (this is what wa.me expects).
        /// Example for Egypt: "201001234567"  -  for Saudi Arabia: "9665XXXXXXXX".
        /// If left empty, the dialog's Send button falls back to copying the Device ID
        /// and opening the website instead.
        /// </summary>
        public static readonly string SupportWhatsAppNumber = Catalog.SupportWhatsApp;
    }
}
