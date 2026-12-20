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
    /// The SBC button (#705, #707) follows AASHTO the same way, with the Saudi flag (owner, 2026-12-19).
    /// SHC, Saudi Civil Defense and RICS (#705, owner 2026-12-20) follow SBC, each with its body's logo,
    /// then Guides & Books (owner 2026-12-20, «اعمل زر أدلة وكتب لدليل الأسفلت»), a stack of documents.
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

        // The body of the method that opens with signature, up to its closing brace at the method's own
        // indent (8 spaces). Read() has removed every \r.
        private static string MethodBody(string source, string signature)
        {
            int start = source.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, signature + " is gone.");
            int end = source.IndexOf("\n        }\n", start, StringComparison.Ordinal);
            Assert.True(end > start, signature + " has no closing brace at its own indent.");
            return source.Substring(start, end - start + 1);
        }

        // A whole line of live code: its indent, the statement, the line break. A line that is commented
        // out ("// ...") or guarded on the same line ("if (false) ...") does not match.
        private static string Line(string indent, string statement) => "\n" + indent + statement + "\n";

        [Theory]
        [InlineData("mnuEurocode")]
        [InlineData("mnuAashto")]
        [InlineData("mnuSbc")]
        [InlineData("mnuShc")]
        [InlineData("mnuScd")]
        [InlineData("mnuRics")]
        [InlineData("mnuGuides")]
        public void Codes_Library_menus_take_their_tooltip_from_their_row_at_load(string menu)
        {
            string init = MethodBody(Read("mbiXaddin", "mbiXRibbon.cs"), "private void InitializeCommands()");
            Assert.Contains(Line("            ", "_ribbon.BindMenu(this." + menu + ");"), init, StringComparison.Ordinal);
        }

        [Fact]
        public void A_region_change_or_refresh_reapplies_the_menu_tooltips()
        {
            // RebindAllButtons is what the region dropdown and the post-sync refresh call; its first statement
            // reaches the menus, before any early return.
            string body = MethodBody(Read("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"),
                                     "public void RebindAllButtons()");
            Assert.StartsWith("public void RebindAllButtons()\n        {" +
                              Line("            ", "RebindAllMenus();"), body, StringComparison.Ordinal);
        }

        [Fact]
        public void A_bound_menu_shows_the_resolved_tips_clamped_split_and_falls_back_to_the_tips_it_was_built_with()
        {
            // MenuRootTips.Resolve decides the tips (tested in Core.Tests); these lines are the wiring no test
            // can run, because they write to a VSTO RibbonMenu.
            string service = Read("mbiXaddin", "UI", "Commands", "RibbonControlService.cs");

            string apply = MethodBody(service, "private void ApplyMenuTips(BoundMenu bound)");
            const string In = "            ";
            Assert.Contains(Line(In, "var tips = MenuRootTips.Resolve(_items, bound.Menu.Name, _currentRegion,") +
                            "                                            bound.BuiltScreenTip, bound.BuiltSuperTip);\n",
                            apply, StringComparison.Ordinal);
            Assert.Contains(Line(In, "bound.Menu.ScreenTip = RibbonText.Clamp(tips.ScreenTip);"), apply, StringComparison.Ordinal);
            Assert.Contains(Line(In, "bound.Menu.SuperTip = RibbonText.SheetTip(tips.SuperTip);"), apply, StringComparison.Ordinal);

            // The name (#707): the row's LABEL, else its view's, else the Designer's (MenuRootTips.ResolveLabel).
            Assert.Contains(Line(In, "string label = MenuRootTips.ResolveLabel(_items, bound.Menu.Name, _currentRegion,") +
                            "                                                     row => FindView(row, registry)?.LABEL, bound.BuiltLabel);\n",
                            apply, StringComparison.Ordinal);
            Assert.Contains(Line(In + "    ", "bound.Menu.Label = label;"), apply, StringComparison.Ordinal);

            // The built tips are the ones the menu had before its first bind; a second bind must not replace
            // them with tips a row already wrote.
            string bind = MethodBody(service, "public void BindMenu(RibbonMenu menu)");
            Assert.Contains(Line(In, "if (!_boundMenus.ContainsKey(menu.Name))"), bind, StringComparison.Ordinal);
            Assert.Contains(Line(In + "        ", "BuiltLabel = menu.Label,"), bind, StringComparison.Ordinal);
            Assert.Contains(Line(In + "        ", "BuiltScreenTip = menu.ScreenTip,"), bind, StringComparison.Ordinal);
            Assert.Contains(Line(In + "        ", "BuiltSuperTip = menu.SuperTip,"), bind, StringComparison.Ordinal);
        }

        [Fact]
        public void A_library_menu_draws_its_footer_from_its_row_and_its_newest_edition()
        {
            // LibraryMenuFooter decides the lines (tested in LibraryMenuFooterTests); these are the lines that
            // feed it, in files no test can run because they build VSTO menus (#707, #939 review).
            string service = Read("mbiXaddin", "UI", "Commands", "RibbonControlService.cs");
            string fillInto = MethodBody(service, "private void FillLibraryInto(");
            Assert.Contains(Line("                ", "footer: new LibraryFooterCells(item.SOURCE, item.LATEST_EDITION, item.LATEST_YEAR));"),
                            fillInto, StringComparison.Ordinal);

            string builder = Read("mbiXaddin", "UI", "Commands", "LibraryMenuBuilder.cs");

            // The newest year over every row read (`rows`), never the facet-filtered `facets.Rows`.
            string fill = MethodBody(builder, "public static void Fill(");
            // The whole statement: the row's cells reach Lines (not null), and its result reaches AddFooter.
            Assert.Contains(Line("                    ", "AddFooter(menu, factory, LibraryMenuFooter.Lines(tree, footer,") +
                            "                        LibraryMenuFooter.NewestYear(rows, roles.EditionYearCol)));\n",
                            fill, StringComparison.Ordinal);

            // Every line is drawn, not only the count (#939 review, round 2).
            string addFooter = MethodBody(builder,
                "private static void AddFooter(RibbonMenu menu, RibbonFactory factory, IReadOnlyList<string> lines)");
            Assert.Contains(Line("            ", "foreach (var line in lines)") + "                AddDisabled(menu, factory, line);\n",
                            addFooter, StringComparison.Ordinal);

            // The year column is resolved by its role and SELECTed with the rest.
            string roles = MethodBody(builder, "private static LibraryRoleMap ResolveRoles(TableMetadataContext ctx)");
            Assert.Contains(Line("                ", "EditionYearCol = ByRole(SemanticRole.MENU_EDITION_YEAR),"),
                            roles, StringComparison.Ordinal);
            string read = MethodBody(builder, "private static List<IReadOnlyDictionary<string, string>> ReadRows(");
            Assert.Contains("roles.OrderCol, roles.EditionYearCol,\n", read, StringComparison.Ordinal);
        }

        [Fact]
        public void A_book_sub_menu_ends_with_its_latest_edition()
        {
            // LibraryMenuFooter.BookLines decides each book's line (tested in LibraryMenuFooterTests); these are
            // the lines that resolve its columns, read them and draw it, in a file no test can run because it
            // builds VSTO menus (#707, owner 2026-12-19: «Foot of book's menu»).
            string builder = Read("mbiXaddin", "UI", "Commands", "LibraryMenuBuilder.cs");

            // The two columns are resolved by their roles ...
            string roles = MethodBody(builder, "private static LibraryRoleMap ResolveRoles(TableMetadataContext ctx)");
            Assert.Contains(Line("                ", "LatestEditionCol = ByRole(SemanticRole.MENU_LATEST_EDITION),"),
                            roles, StringComparison.Ordinal);
            Assert.Contains(Line("                ", "LatestYearCol = ByRole(SemanticRole.MENU_LATEST_YEAR),"),
                            roles, StringComparison.Ordinal);

            // ... and SELECTed with the rest.
            string read = MethodBody(builder, "private static List<IReadOnlyDictionary<string, string>> ReadRows(");
            Assert.Contains("roles.LatestEditionCol, roles.LatestYearCol\n", read, StringComparison.Ordinal);

            // Every row read (`rows`), never the facet-filtered `facets.Rows`, and the lines reach the top call
            // of Render alone.
            string fill = MethodBody(builder, "public static void Fill(");
            Assert.Contains("? LibraryMenuFooter.BookLines(rows, roles)", fill, StringComparison.Ordinal);
            Assert.Contains("bookLines: bookLines);", fill, StringComparison.Ordinal);

            // A top-level folder is a book: its sub-menu ends with its line, after its own items are drawn.
            // The line is the body of the if, so it sits one level deeper than it.
            string render = MethodBody(builder, "private static void Render(");
            Assert.Contains("if (bookLines != null && node.Label != null && bookLines.TryGetValue(node.Label, out var bookLine))" +
                            Line("                    " + "    ", "AddFooter(sub, factory, new[] { bookLine });"),
                            render, StringComparison.Ordinal);
            Assert.Contains(Line("                    ", "Render(sub, factory, node.Children, entityKey, action, icons, isLarge);"),
                            render, StringComparison.Ordinal);
        }

        [Fact]
        public void FillMenu_reads_its_rows_and_picks_its_root_row_where_the_tooltip_does()
        {
            // MenuRootTips holds the row filters and the rule for the row that stands for the whole control;
            // the menu's contents (FillMenu) and its hover tooltip (MenuRootTips.For) both take them from there.
            string body = MethodBody(Read("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"),
                                     "public void FillMenu(RibbonMenu menu, string controlKey)");
            const string In = "                ";
            Assert.Contains(Line(In, "var forThisControl = MenuRootTips.ForControl(_items, controlKey);"), body, StringComparison.Ordinal);
            Assert.Contains(Line(In, "var visible = MenuRootTips.VisibleIn(forThisControl, _currentRegion);"), body, StringComparison.Ordinal);
            Assert.Contains(Line(In, "var topLevel = MenuRootTips.TopLevel(visible);"), body, StringComparison.Ordinal);
            Assert.Contains(Line(In, "var root = MenuRootTips.RootRow(topLevel);"), body, StringComparison.Ordinal);
            Assert.Contains(Line(In + "    ", "FillLibraryInto(menu, root, registry);"), body, StringComparison.Ordinal);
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

        // ── SBC (#705, #707): the third Codes Library menu, after AASHTO ──

        [Fact]
        public void Sbc_is_declared_as_a_RibbonMenu()
            => Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuSbc;", Designer(), StringComparison.Ordinal);

        [Fact]
        public void Codes_Library_holds_Eurocode_AASHTO_SBC_SHC_Civil_Defense_RICS_Guides_and_nothing_else()
        {
            string designer = Designer();
            Assert.Contains(
                "this.grpCodesLibrary.Items.Add(this.mnuEurocode);\n" +
                "            this.grpCodesLibrary.Items.Add(this.mnuAashto);\n" +
                "            this.grpCodesLibrary.Items.Add(this.mnuSbc);\n" +
                "            this.grpCodesLibrary.Items.Add(this.mnuShc);\n" +
                "            this.grpCodesLibrary.Items.Add(this.mnuScd);\n" +
                "            this.grpCodesLibrary.Items.Add(this.mnuRics);\n" +
                "            this.grpCodesLibrary.Items.Add(this.mnuGuides);\n" +
                "            this.grpCodesLibrary.Label = \"Codes && Standards\";",
                designer, StringComparison.Ordinal);
            Assert.Equal(7, designer.Split(new[] { "this.grpCodesLibrary.Items.Add(" }, StringSplitOptions.None).Length - 1);
        }

        [Fact]
        public void Sbc_is_created_once_and_is_a_large_dynamic_menu_on_the_shared_handler()
        {
            string designer = Designer();
            Assert.Contains(Line("            ", "this.mnuSbc = this.Factory.CreateRibbonMenu();"), designer, StringComparison.Ordinal);
            Assert.Contains(Line("            ", "this.mnuSbc.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;"), designer, StringComparison.Ordinal);
            Assert.Contains(Line("            ", "this.mnuSbc.Dynamic = true;"), designer, StringComparison.Ordinal);
            Assert.Contains(Line("            ", "this.mnuSbc.Name = \"mnuSbc\";"), designer, StringComparison.Ordinal);
            Assert.Contains(Line("            ", "this.mnuSbc.ShowImage = true;"), designer, StringComparison.Ordinal);
            Assert.Contains(
                Line("            ", "this.mnuSbc.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);"),
                designer, StringComparison.Ordinal);
        }

        [Fact]
        public void Sbc_is_labelled_SBC_until_its_row_names_it()
            => Assert.Contains(Line("            ", "this.mnuSbc.Label = \"SBC\";"), Designer(), StringComparison.Ordinal);

        [Fact]
        public void Sbc_is_shown_to_every_build_like_the_other_codes()
        {
            // The owner turned the SBC rows on before this button (2026-12-19), so nothing hides it.
            Assert.DoesNotContain("mnuSbc.Visible", Designer(), StringComparison.Ordinal);
            Assert.DoesNotContain("mnuSbc.Visible", Read("mbiXaddin", "mbiXRibbon.cs"), StringComparison.Ordinal);
        }

        [Fact]
        public void Sbc_has_no_designer_tag_or_image()
        {
            string designer = Designer();
            Assert.DoesNotContain("this.mnuSbc.Tag", designer, StringComparison.Ordinal);
            Assert.DoesNotContain("this.mnuSbc.Image", designer, StringComparison.Ordinal);
            Assert.DoesNotContain("this.mnuSbc.OfficeImageId", designer, StringComparison.Ordinal);
        }

        [Fact]
        public void Sbc_icon_is_the_Saudi_flag_mapped_once_and_fetched()
        {
            var map = JObject.Parse(Read("Icons", "icons_map.json"));
            var entries = map["Icons"].Children<JObject>()
                .Where(o => (string)o["ControlName"] == "mnuSbc")
                .ToList();
            Assert.Single(entries);
            Assert.Equal("mnuSbc/saudi-flag.png", (string)entries[0]["FileName"]);
            // A new file under an unchanged manifest Version reaches clients only through ForceRefresh
            // (docs/RELEASE-AUTOMATION.md, "Change or add an icon").
            Assert.True((bool?)entries[0]["ForceRefresh"] == true);
            Assert.True(File.Exists(Path.Combine(Root(), "Icons", "mnuSbc", "saudi-flag.png")));
        }

        // ── SHC, Saudi Civil Defense, RICS (#705, owner 2026-12-20): three more menus after SBC ──
        // Names, icons: the owner's choices of 2026-12-20 («Saudi Civil Defense», each body's logo, option A).

        [Theory]
        [InlineData("mnuShc", "SHC")]
        [InlineData("mnuScd", "Saudi Civil Defense")]
        [InlineData("mnuRics", "RICS")]
        [InlineData("mnuGuides", "Guides && Books")]
        public void New_codes_menu_is_a_large_dynamic_menu_on_the_shared_handler(string menu, string label)
        {
            string designer = Designer();
            Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonMenu " + menu + ";", designer, StringComparison.Ordinal);
            Assert.Single(designer.Split(new[] { Line("            ", "this." + menu + " = this.Factory.CreateRibbonMenu();") }, StringSplitOptions.None).Skip(1));
            Assert.Contains(Line("            ", "this." + menu + ".ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;"), designer, StringComparison.Ordinal);
            Assert.Contains(Line("            ", "this." + menu + ".Dynamic = true;"), designer, StringComparison.Ordinal);
            Assert.Contains(Line("            ", "this." + menu + ".Label = \"" + label + "\";"), designer, StringComparison.Ordinal);
            Assert.Contains(Line("            ", "this." + menu + ".Name = \"" + menu + "\";"), designer, StringComparison.Ordinal);
            Assert.Contains(Line("            ", "this." + menu + ".ShowImage = true;"), designer, StringComparison.Ordinal);
            Assert.Contains(
                Line("            ", "this." + menu + ".ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);"),
                designer, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("mnuShc")]
        [InlineData("mnuScd")]
        [InlineData("mnuRics")]
        [InlineData("mnuGuides")]
        public void New_codes_menu_has_no_designer_tag_image_or_visibility(string menu)
        {
            string designer = Designer();
            Assert.DoesNotContain("this." + menu + ".Tag", designer, StringComparison.Ordinal);
            Assert.DoesNotContain("this." + menu + ".Image", designer, StringComparison.Ordinal);
            Assert.DoesNotContain("this." + menu + ".OfficeImageId", designer, StringComparison.Ordinal);
            Assert.DoesNotContain(menu + ".Visible", designer, StringComparison.Ordinal);
            Assert.DoesNotContain(menu + ".Visible", Read("mbiXaddin", "mbiXRibbon.cs"), StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("mnuShc", "rga-palm.png")]
        [InlineData("mnuScd", "civil-defense-emblem.png")]
        [InlineData("mnuRics", "rics-lion.png")]
        [InlineData("mnuGuides", "files.png")]
        public void New_codes_menu_icon_is_its_body_logo_mapped_once_and_fetched(string menu, string file)
        {
            var map = JObject.Parse(Read("Icons", "icons_map.json"));
            var entries = map["Icons"].Children<JObject>()
                .Where(o => (string)o["ControlName"] == menu)
                .ToList();
            Assert.Single(entries);
            Assert.Equal(menu + "/" + file, (string)entries[0]["FileName"]);
            // A new file under an unchanged manifest Version reaches clients only through ForceRefresh
            // (docs/RELEASE-AUTOMATION.md, "Change or add an icon").
            Assert.True((bool?)entries[0]["ForceRefresh"] == true);
            Assert.True(File.Exists(Path.Combine(Root(), "Icons", menu, file)));
        }
    }
}
