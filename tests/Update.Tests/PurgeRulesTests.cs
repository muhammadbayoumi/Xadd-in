using mbiXaddin.Core.Updates;
using Xunit;

namespace Update.Tests
{
    // U-1 (#134): the rules by which UpdateService.PurgeSystem deletes registry entries before every fresh
    // install. No test covered them before. A rule that matches too little leaves the old install's entries
    // behind; one that matches too much deletes another product's.
    public class PurgeRulesTests
    {
        // A key name that carries no identity, so only the display name can match.
        private const string PlainKey = "4f3c2c1f0a6b7e94";

        // ── Uninstall entries (HKCU and HKLM, both registry views) ──

        [Theory]
        // ProductName in mbiXaddin.csproj, the name the published install is listed under.
        [InlineData(PlainKey, "mbiXaddin")]
        // Identity.Product, the name the dialogs use.
        [InlineData(PlainKey, "mbiX add-in")]
        // A key named after the storage key, with no display name at all, and under a display name that
        // carries neither name: the key name alone decides.
        [InlineData("mbiXaddin", null)]
        [InlineData("mbiXaddin", "Another product")]
        // The identity inside longer names, and not only at their start.
        [InlineData(PlainKey, "mbiXaddin (MBI)")]
        [InlineData(PlainKey, "MBI mbiXaddin Tools")]
        [InlineData(PlainKey, "The mbiX add-in for Excel")]
        [InlineData("{mbiXaddin}.1", "")]
        public void An_entry_carrying_the_add_ins_identity_is_purged(string keyName, string displayName)
            => Assert.True(PurgeRules.IsOwnUninstallEntry(keyName, displayName));

        [Theory]
        [InlineData("MBIXADDIN", null)]
        [InlineData(PlainKey, "MBIXADDIN")]
        [InlineData(PlainKey, "mbixaddin")]
        [InlineData(PlainKey, "MBIX ADD-IN")]
        [InlineData(PlainKey, "Mbix Add-In")]
        public void The_uninstall_rule_ignores_case(string keyName, string displayName)
            => Assert.True(PurgeRules.IsOwnUninstallEntry(keyName, displayName));

        [Theory]
        // Other products, as Programs and Features lists them.
        [InlineData("{90160000-0011-0000-1000-0000000FF1CE}", "Microsoft Office Professional Plus 2016")]
        [InlineData("7-Zip", "7-Zip 23.01 (x64)")]
        [InlineData("Notepad++", "Notepad++ (64-bit x64)")]
        // Near misses: the identity broken by a space, a hyphen, a missing letter or another word.
        [InlineData(PlainKey, "mbiX")]
        [InlineData(PlainKey, "mbi Xaddin")]
        [InlineData(PlainKey, "mbiX-addin")]
        [InlineData(PlainKey, "mbiX addin")]
        [InlineData(PlainKey, "mbiX add-on")]
        [InlineData("mbiXadd", "MBI Tools")]
        // The product name counts in the display name only: a key named after it, listing another name.
        [InlineData("mbiX add-in", "Another product")]
        // Nothing to match on.
        [InlineData(PlainKey, null)]
        [InlineData(PlainKey, "")]
        [InlineData("", "")]
        [InlineData(null, null)]
        public void An_entry_without_the_identity_is_kept(string keyName, string displayName)
            => Assert.False(PurgeRules.IsOwnUninstallEntry(keyName, displayName));

        [Fact]
        public void The_display_name_is_read_from_the_value_windows_lists_it_by()
            => Assert.Equal("DisplayName", PurgeRules.DisplayNameValue);

        // ── VSTA solutions (HKCU) ──

        [Theory]
        // An update session folder, Paths.LocalRoot\Updates\<session>: LocalRoot ends in the storage key.
        [InlineData("file:///C:/Users/someone/AppData/Local/MBI/mbiXaddin/Updates/1a2b3c4d/mbiXaddin.vsto")]
        [InlineData(@"C:\Users\someone\AppData\Local\MBI\mbiXaddin\Updates\1a2b3c4d\mbiXaddin.vsto")]
        // The manifest's own name, in a folder that says nothing, and with the storage key at the very start.
        [InlineData("file:///D:/Deploy/mbiXaddin.vsto")]
        [InlineData("mbiXaddin.vsto")]
        public void A_solution_from_the_add_ins_manifest_or_folder_is_purged(string url)
            => Assert.True(PurgeRules.IsOwnVstaSolution(url));

        [Theory]
        // Unlike the Uninstall rule, this one respects case. Pinned as found (#134), not as chosen.
        [InlineData("file:///D:/Deploy/MBIXADDIN.VSTO")]
        [InlineData("file:///D:/Deploy/mbixaddin.vsto")]
        // Only the storage key counts here, never the product name.
        [InlineData("file:///C:/Program Files/mbiX add-in Viewer/Viewer.vsto")]
        // Another add-in, and nothing to match on.
        [InlineData("file:///C:/Program Files/Other/OtherAddin.vsto")]
        [InlineData("")]
        [InlineData(null)]
        public void Any_other_solution_is_kept(string url)
            => Assert.False(PurgeRules.IsOwnVstaSolution(url));

        [Fact]
        public void The_url_is_read_from_the_value_vsta_records_it_in()
            => Assert.Equal("Url", PurgeRules.UrlValue);

        // ── Why a second product may carry neither name (design X10) ──

        [Fact]
        public void A_second_product_named_after_the_add_in_would_be_purged_with_it()
        {
            // The rules match on names, so they cannot tell such a product from the add-in.
            Assert.True(PurgeRules.IsOwnUninstallEntry(PlainKey, "mbiXaddin Viewer"));
            Assert.True(PurgeRules.IsOwnUninstallEntry(PlainKey, "mbiX add-in Tools"));
            // Nor an install inside the add-in's own folder, whose address carries the storage key.
            Assert.True(PurgeRules.IsOwnVstaSolution("file:///C:/Users/someone/AppData/Local/MBI/mbiXaddin/Viewer/Viewer.vsto"));
        }
    }
}
