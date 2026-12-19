using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The AASHTO button (#705, #708): a large dynamic menu beside Eurocodes in the Repository tab's
    /// "Codes Library" group, filled by the shared handler from its <c>6.RibbonControls</c> row, its image from
    /// <c>Icons/icons_map.json</c>. Shown to every build since the owner checked its files in Excel (#705).
    /// </summary>
    public class CodesLibraryDesignerTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.True(dir != null, "Could not locate the repository root (mbiXaddin.slnx).");
            return dir.FullName;
        }

        private static string Read(params string[] parts)
            => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray())).Replace("\r", string.Empty);

        private static string Designer() => Read("mbiXaddin", "mbiXRibbon.Designer.cs");

        [Fact]
        public void Aashto_is_declared_as_a_RibbonMenu()
            => Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuAashto;", Designer(), StringComparison.Ordinal);

        [Fact]
        public void Aashto_follows_Eurocode_in_Codes_Library()
            => Assert.Contains(
                "this.grpCodesLibrary.Items.Add(this.mnuEurocode);\n            this.grpCodesLibrary.Items.Add(this.mnuAashto);",
                Designer(), StringComparison.Ordinal);

        [Fact]
        public void Aashto_is_a_large_dynamic_menu_on_the_shared_handler()
        {
            string designer = Designer();
            Assert.Contains("this.mnuAashto.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;", designer, StringComparison.Ordinal);
            Assert.Contains("this.mnuAashto.Dynamic = true;", designer, StringComparison.Ordinal);
            Assert.Contains("this.mnuAashto.ShowImage = true;", designer, StringComparison.Ordinal);
            Assert.Contains(
                "this.mnuAashto.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);",
                designer, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("mnuEurocode")]
        [InlineData("mnuAashto")]
        public void Codes_Library_menus_take_their_tooltip_from_their_row_at_load(string menu)
            => Assert.Contains("_ribbon.BindMenu(this." + menu + ");", Read("mbiXaddin", "mbiXRibbon.cs"), StringComparison.Ordinal);

        [Fact]
        public void A_region_change_or_refresh_reapplies_the_menu_tooltips()
        {
            // RebindAllButtons is what the region dropdown and the post-sync refresh call; it must reach the
            // menus before its early return for "no buttons bound".
            string service = Read("mbiXaddin", "UI", "Commands", "RibbonControlService.cs");
            int start = service.IndexOf("public void RebindAllButtons()", StringComparison.Ordinal);
            Assert.True(start >= 0, "RebindAllButtons is gone.");
            int menus = service.IndexOf("RebindAllMenus();", start, StringComparison.Ordinal);
            int firstReturn = service.IndexOf("return;", start, StringComparison.Ordinal);
            Assert.True(menus > start && menus < firstReturn,
                "RebindAllButtons must call RebindAllMenus() before its first return.");
        }

        [Fact]
        public void FillMenu_picks_the_row_it_renders_into_the_control_where_the_tooltip_does()
        {
            // MenuRootTips.RootRow decides which row stands for the whole control; the menu's contents
            // (FillMenu) and its hover tooltip (MenuRootTips.For) must both take it from there.
            string service = Read("mbiXaddin", "UI", "Commands", "RibbonControlService.cs");
            int start = service.IndexOf("public void FillMenu(RibbonMenu menu, string controlKey)", StringComparison.Ordinal);
            int end = service.IndexOf("FillLibraryInto(menu, root, registry);", StringComparison.Ordinal);
            Assert.True(start >= 0 && end > start, "FillMenu must render the root row MenuRootTips.RootRow picks.");
            Assert.Contains("var root = MenuRootTips.RootRow(topLevel);", service.Substring(start, end - start), StringComparison.Ordinal);
        }

        [Fact]
        public void Aashto_is_labelled_AASHTO()
            => Assert.Contains("this.mnuAashto.Label = \"AASHTO\";", Designer(), StringComparison.Ordinal);

        [Fact]
        public void Aashto_is_shown_to_every_build_like_Eurocode()
        {
            // Nothing sets its Visible: the designer's default (true) stands, as it does for mnuEurocode.
            Assert.DoesNotContain("mnuAashto.Visible", Designer(), StringComparison.Ordinal);
            Assert.DoesNotContain("mnuAashto.Visible", Read("mbiXaddin", "mbiXRibbon.cs"), StringComparison.Ordinal);
            Assert.DoesNotContain("mnuEurocode.Visible", Designer(), StringComparison.Ordinal);
        }

        [Fact]
        public void Aashto_has_no_designer_tag_or_image()
        {
            string designer = Designer();
            Assert.DoesNotContain("this.mnuAashto.Tag", designer, StringComparison.Ordinal);
            Assert.DoesNotContain("this.mnuAashto.Image", designer, StringComparison.Ordinal);
            Assert.DoesNotContain("this.mnuAashto.OfficeImageId", designer, StringComparison.Ordinal);
        }

        [Fact]
        public void Aashto_icon_is_mapped_and_present()
        {
            var map = JObject.Parse(Read("Icons", "icons_map.json"));
            var entries = map["Icons"].Children<JObject>()
                .Where(o => (string)o["ControlName"] == "mnuAashto")
                .ToList();
            Assert.Single(entries);
            Assert.Equal("mnuAashto/aashto-seal.png", (string)entries[0]["FileName"]);
            Assert.True(File.Exists(Path.Combine(Root(), "Icons", "mnuAashto", "aashto-seal.png")));
        }
    }
}
