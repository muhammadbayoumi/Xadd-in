using System;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central remote endpoints (URIs).
    /// </summary>
    public static class Endpoints
    {
        // 1. استخدام ثابت للفرع
        private const string GitBranch = "main";

        private const string GithubRawBase =
            "https://raw.githubusercontent.com/muhammadbayoumi/mbi-addin/" + GitBranch;

        private const string GoogleSheetBase =
            "https://docs.google.com/spreadsheets/d/e/2PACX-1vTg9_7sw453ZaaHA-56WxQKIXwmpOkryauPiz9dUK688dXhXIXskHzsadUoCy86kkikrFPdwybHYNf0/pub";

        private const string GoogleScriptExecUrl =
            "https://script.google.com/macros/s/AKfycbyF29sUoPkETTrZYqjTv-SscO_ez9riuA7Jw3X1DJXG6fUyZzVnbuJk3p1rwQ7gf6I/exec";

        // Core
        public static readonly Uri VersionCheckUri = new Uri(GithubRawBase + "/version.json");
        public static readonly Uri LicenseApiUri = new Uri(GoogleScriptExecUrl);

        // System metadata tables 
        public static readonly Uri SysDefinitionsUri = BuildSheetUri("1974308164");
        public static readonly Uri SysSchemaRulesUri = BuildSheetUri("1666369555");
        public static readonly Uri SysDataSourcesUri = BuildSheetUri("434807667");
        public static readonly Uri SysDataMapUri = BuildSheetUri("2085184385");
        public static readonly Uri SysDataModelUri = BuildSheetUri("728942486");

        public static readonly Uri SysPresetsUri = BuildSheetUri("ضع_هنا_رقم_GID_جدول_الـ_Presets");
        public static readonly Uri SysNavigationUri = BuildSheetUri("ضع_هنا_رقم_GID_جدول_الـ_Navigation");
        // Assets
        public static readonly Uri IconsMapUri = new Uri(GithubRawBase + "/Icons/icons_map.json");
        public static readonly string IconsBaseUrl = GithubRawBase + "/Icons/";
        public static readonly Uri SheetsMapUri = new Uri(GithubRawBase + "/Sheets/sheets_map.json");
        public static readonly string SheetsBaseUrl = GithubRawBase + "/Sheets/";

        private static Uri BuildSheetUri(string gid) =>
            new Uri(GoogleSheetBase + "?gid=" + gid + "&single=true&output=tsv");
    }
}