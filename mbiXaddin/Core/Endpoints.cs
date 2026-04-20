using System;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central remote endpoints (URIs).
    /// 
    /// ─── فصل البيئات ───
    /// DEBUG  → فرع dev  + رابط Script للاختبار (إن وُجد)
    /// RELEASE → فرع main + رابط Script الإنتاج
    /// 
    /// ─── ملاحظة أمنية ───
    /// الروابط الحالية هي Google Sheets (public) و Google Apps Script (exec URL).
    /// رابط الـ Script هو الأكثر حساسية لأنه يتحكم في التحقق من الرخص.
    /// TODO: عند توفر بنية تحتية أفضل، انقل GoogleScriptExecUrl لتشفير خفيف
    ///       باستخدام SecurityContext.Deobfuscate() لتقليل مخاطر الـ decompilation.
    /// </summary>
    public static class Endpoints
    {
        // ═══════════════════════════════════════════════════════════
        // فصل البيئات — DEBUG يضرب dev، RELEASE يضرب main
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

        // ─── Google Apps Script — نقطة الأكثر حساسية ───
        // TODO: استبدل بـ SecurityContext.Deobfuscate() عند جاهزية Obfuscation
#if DEBUG
        private const string GoogleScriptExecUrl =
            "https://script.google.com/macros/s/AKfycbwSHFaDzHCNYUVnDxTuNGbjCjx-_3wX1oXCsx9aRnuT76CiT7K2sB8f-Abx2-x1leo/exec";
#else
        private const string GoogleScriptExecUrl =
            "https://script.google.com/macros/s/AKfycbwSHFaDzHCNYUVnDxTuNGbjCjx-_3wX1oXCsx9aRnuT76CiT7K2sB8f-Abx2-x1leo/exec";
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
        public static readonly Uri SysConfigPresetUri = BuildSheetUri("1019188184");
        public static readonly Uri SysExportViewsUri = BuildSheetUri("756534895");
        public static readonly Uri SysRibbonControlsUri = BuildSheetUri("1089316777");

        // ═══════════════════════════════════════════════════════════
        // Assets
        // ═══════════════════════════════════════════════════════════
        public static readonly Uri IconsMapUri = new Uri(GithubRawBase + "/Icons/icons_map.json");
        public static readonly string IconsBaseUrl = GithubRawBase + "/Icons/";
        public static readonly Uri SheetsMapUri = new Uri(GithubRawBase + "/Sheets/sheets_map.json");
        public static readonly string SheetsBaseUrl = GithubRawBase + "/Sheets/";

        private static Uri BuildSheetUri(string gid) =>
            new Uri(GoogleSheetBase + "?gid=" + gid + "&single=true&output=tsv");
    }
}