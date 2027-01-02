using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private GuideSketch[] Guides(TableSchema schema, int index = 0)
        {
            string page = _pages.PlaceOf(schema.TableId, null).PageOrTabId;
            _pages.Opened(page);
            var row = index < 0 ? null : _project.Edits.Current.Tables[schema.TableId].Rows[index];
            _pages.Content.Page(page).Selection.Select(new PageSelection(schema.TableId, row?.Key ?? "new", row?.SheetRow), SelectionSource.Page);
            var sections = Help.Sections;
            Assert.True(sections[0].Card);
            Assert.Empty(sections[0].Sketches);
            Assert.Equal("Every column", sections[1].Title);
            return sections[1].Sketches.ToArray();
        }

        private static string[] Texts(params GuideSketch[] guides) => guides.SelectMany(g => g.Scene.Layers)
            .SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();

        // Help keeps the pile's sketches, with a row and without. Properties, once Details, holds them no more (#2959).
        [Fact]
        public void HelpGuide_piles_keep_their_sketches_with_a_row_and_without()
        {
            Open("12-three-types");
            var guides = Guides(RebarXTables.Piles, 4);
            Assert.Equal(new[] { "Plan · P-05", "Section · P-05" }, guides.Select(g => g.Caption));
            Assert.Equal(new[] { "Plan", "Section" }, Guides(RebarXTables.Piles, -1).Select(g => g.Caption));
            Assert.Empty(Details.Sections.SelectMany(s => s.Sketches));
        }

        [Theory]
        [InlineData("PileTypes", 2)]
        [InlineData("Piles", 2)]
        [InlineData("PileCaps", 1)]
        [InlineData("LongitudinalZones", 2)]
        [InlineData("SpiralZones", 1)]
        [InlineData("RingZones", 1)]
        public void HelpGuide_names_without_a_row_or_on_new(string table, int count)
        {
            Open("12-three-types");
            var schema = RebarXTables.Find(table);
            var none = RebarXHelp.Of(new TablePart(schema), null).Sections.Last().Sketches;
            Assert.Equal(count, none.Count);
            Assert.All(none, s => Assert.DoesNotContain("·", s.Caption));
            Assert.Equal(none.Select(g => g.Says), Guides(schema, -1).Select(g => g.Says));
            foreach (var column in schema.Columns.Where(c => !new[] { "Test pile", "On key plan" }.Contains(c.Header)))
            {
                if (schema == RebarXTables.SpiralZones && column.Header == "No.") Assert.DoesNotContain(column.Header, Texts(none.ToArray()));
                else if (column.Header != "Type" || schema == RebarXTables.Piles) Assert.Contains(column.Header, Texts(none.ToArray()));
            }
        }

        [Fact]
        public void HelpGuide_cage_choice_with_no_zone_clears_the_old_values()
        {
            Open("12-three-types");
            var row = _project.Edits.Current.Tables["SpiralZones"].Rows.Last();
            Write(new EditBatch("Delete").DeleteRow("SpiralZones", Ref(row)));
            var before = Assert.Single(Guides(RebarXTables.SpiralZones));
            // Help explains without numbers. The real ones are in Properties.
            Assert.DoesNotMatch("[0-9]", string.Join("|", Texts(before)));
            _events.Clear();
            Cage.Choice.Choose("P3");
            Assert.Contains("rebarx.help", _events);
            var zone = Assert.Single(Help.Sections.Last().Sketches);
            Assert.Equal(before.Says, zone.Says);
            Assert.Contains("Pitch", Texts(zone));
        }

        [Fact]
        public void HelpGuide_eight_letter_marks_fit()
        {
            Open();
            foreach (string column in new[] { "Pile", "Type", "Cap" })
                Change("Piles", column, CellValue.FromText("BH-P-123"));
            var labels = Texts(Guides(RebarXTables.Piles));
            foreach (string column in new[] { "Pile", "Type", "Cap" })
                Assert.Contains(column + " BH-P-123", labels);
        }

        public static System.Collections.Generic.IEnumerable<object[]> Workbooks() =>
            typeof(RebarXProductPagesTests).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("Cases/"))
                .Select(n => new object[] { System.IO.Path.GetFileNameWithoutExtension(n) });

        [Theory]
        [MemberData(nameof(Workbooks))]
        public void HelpGuide_labels_fit_every_row(string name)
        {
            Open(name);
            var width = SheetFont.Width(SheetFont.Read(out _));
            foreach (var schema in RebarXTables.All.Where(s => s == RebarXTables.PileTypes || s == RebarXTables.Piles ||
                s == RebarXTables.PileCaps || CageZones.IsZoneTable(s)))
            for (int i = 0; i < _project.Edits.Current.Tables[schema.TableId].Rows.Count; i++)
            {
                var guides = Guides(schema, i);
                Assert.NotEmpty(guides);
                foreach (var guide in guides)
                {
                    var labels = guide.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
                    foreach (var a in labels)
                    {
                        Assert.DoesNotContain("…", a.Text);
                        double end = a.Anchor.X + 12 * width(a.Text);
                        Assert.InRange(end, a.Anchor.X, guide.Width);
                        Assert.InRange(a.Anchor.Y, 7, guide.Height - 7);
                        Assert.DoesNotContain(labels, b => a != b && Math.Abs(b.Anchor.Y - a.Anchor.Y) < 14 &&
                            b.Anchor.X >= a.Anchor.X && b.Anchor.X <= end);
                    }
                }
            }
        }

        // The column under the cursor is Help's to follow. Properties shows the same values wherever the cursor stands.
        [Fact]
        public void Properties_shows_the_same_values_whatever_the_column_and_help_follows_it()
        {
            Open();
            _pages.Opened("piles");
            var cursor = _pages.Content.Page("piles").Selection;
            var cell = PileCell("P-01");
            (string Title, string[] Facts) At(PageSelection selection)
            {
                _events.Clear();
                cursor.Select(selection, SelectionSource.Page);
                Assert.Contains("rebarx.details", _events);
                Assert.Contains("rebarx.help", _events);
                var body = Details;
                Assert.Equal(FactsLook.Values, body.Look);
                return (body.Title, body.Sections.SelectMany(s => s.Facts).Select(f => f.Name + "=" + f.Value).ToArray());
            }
            var easting = At(cell);
            var toe = At(new PageSelection(cell.TableId, cell.Key, cell.SheetRow, "Toe"));
            Assert.Equal(easting.Title, toe.Title);
            Assert.Equal(easting.Facts, toe.Facts);
            Assert.StartsWith("Toe", Help.Sections.Last().Facts.Single(f => f.Current).Name);
        }

        [Fact]
        public void Selected_spiral_updates_in_Properties_and_clears_on_a_ring()
        {
            Open("16-bundled-bars");
            _pages.Opened("cage");
            var cursor = _pages.Content.Page("cage").Selection;
            cursor.Select(ZoneCell("SpiralZones", 0), SelectionSource.Page);
            Assert.Equal("(03) H16", Details.Sections[1].Sketches[0].Caption);
            cursor.Select(ZoneCell("SpiralZones", 1), SelectionSource.Page);
            Assert.Equal("(06) H12", Details.Sections[1].Sketches[0].Caption);
            cursor.Select(ZoneCell("RingZones", 0), SelectionSource.Page);
            Assert.Empty(Assert.Single(Details.Sections).Sketches);
        }

        // Only Properties for a scheduled spiral adds a drawing below the values.
        [Fact]
        public void Only_Help_holds_the_input_guides_and_the_words()
        {
            Open("12-three-types");
            var work = (RebarXProject)_project.Work;
            var numbers = NumberFormatInfo.InvariantInfo;
            var parts = new RebarXParts(work.ReadOf, new RebarXResults(work.Core), new CageZones(work.ReadOf));
            // Every word Help can say of a column.
            var words = new HashSet<string>();
            foreach (var part in RebarXTables.All.Select(schema => parts.Of(schema, () => numbers)).Where(part => part != null))
                foreach (var header in part.Schema.Columns.Select(c => c.Header).Concat(part.Derived.Select(d => d.Header)))
                    foreach (var fact in RebarXHelp.Of(part, header).Sections.SelectMany(s => s.Facts)) words.Add(fact.Value);
            Assert.NotEmpty(words);
            foreach (var page in _pages.Content.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Pages))
            {
                _pages.Opened(page.Id);
                var tables = (_pages.Body(page.Id) as TablesBody)?.Tables.ToArray() ?? new TablePart[0];
                // With a row: the first one each table of the page shows. Then without one.
                var places = tables.Length == 0 ? new PageSelection[] { null }
                    : tables.Select(Shown).Concat(new PageSelection[] { null }).ToArray();
                foreach (var place in places)
                {
                    _pages.Content.Page(page.Id).Selection.Select(place, SelectionSource.Page);
                    foreach (var tab in RebarXTabs.All)
                    {
                        if (!(_pages.Body(tab.Id) is FactsBody body)) continue;
                        string where = tab.Title + " on " + page.Title + (place == null ? " with no row" : " with a row");
                        bool sketch = body.Sections.SelectMany(s => s.Sketches).Any();
                        bool word = body.Sections.SelectMany(s => s.Facts).Any(f => words.Contains(f.Value));
                        if (tab.Id == RebarXTabs.HelpId)
                        {
                            // Help holds them where the page has a table.
                            Assert.Equal(tables.Length > 0, word);
                            Assert.Equal(tables.Length > 0 && page.Id != "title-block", sketch);
                        }
                        else
                        {
                            Assert.Equal(tab.Id == RebarXTabs.DetailsId && place?.TableId == PileTables.Spiral, sketch);
                            Assert.False(word, where + " holds a word of Help.");
                            Assert.Equal(FactsLook.Values, body.Look);
                            // With a row chosen on a page of tables, Properties shows it; with none, it says so.
                            Assert.True((place == null) == (body.None != null), where);
                        }
                    }
                }
            }
        }

        // The first row a table of the page shows, as a window's own table shows it; null where it shows none.
        private PageSelection Shown(TablePart part)
        {
            using var session = new TableSession(_project.Edits, part, new EditNumbers(), NumberFormatInfo.InvariantInfo);
            int sheet = session.SheetRowOf(session.Rows.FirstOrDefault());
            var row = _project.Edits.Current.Tables[part.Schema.TableId].Rows.FirstOrDefault(r => r.SheetRow == sheet);
            return row == null ? null : new PageSelection(part.Schema.TableId, row.Key, row.SheetRow, part.Schema.Columns[0].Header);
        }

        // Another page, and back: the row's values of the page in front. A row that was just removed is no row.
        [Fact]
        public void Properties_shows_the_row_of_the_page_in_front()
        {
            Open("12-three-types");
            const string elsewhere = "Select a row in Pile types, Cage, Piles, Pile caps, or Title block to see its properties.";
            void Is(string title, string none) => Assert.Equal((title, none), (Details.Title, Details.None));
            string First() => Details.Sections.Single().Facts[0].Value;
            _pages.Opened("pile-types");
            Is("Properties", "Select a pile type to see its properties.");
            SelectType("P2");
            Is("Pile type P2", null);
            Assert.Equal("900 mm", First());
            _pages.Opened("pile-caps");
            Is("Properties", "Select a pile cap to see its properties.");
            var cap = Caps.Rows[0];
            _pages.Content.Page("pile-caps").Selection.Select(new PageSelection("PileCaps", cap.Key, cap.SheetRow, "Thickness"), SelectionSource.Page);
            Is("Pile cap PC1", null);
            Assert.Equal(("Thickness", "1,500 mm"), (Details.Sections.Single().Facts[0].Name, First()));
            _pages.Opened("cage");
            Is("Properties", "Select a zone to see its properties.");
            _pages.Content.Page("cage").Selection.Select(ZoneCell("SpiralZones", 0), SelectionSource.Page);
            Assert.StartsWith("Spiral zone 1", Details.Title);
            _pages.Opened("piles");
            Is("Properties", "Select a pile to see its properties.");
            _pages.Content.Page("piles").Selection.Select(PileCell("P-01"), SelectionSource.Page);
            Is("Pile P-01", null);
            _pages.Opened("schedule");
            Is("Properties", elsewhere);
            _pages.Opened("drawing");
            Is("Properties", elsewhere);
            // And back: each page's own row is still the one in front.
            _pages.Opened("pile-types");
            Is("Pile type P2", null);
            _pages.Opened("cage");
            Assert.StartsWith("Spiral zone 1", Details.Title);
            _pages.Opened("pile-caps");
            Is("Pile cap PC1", null);
            _pages.Opened("piles");
            Is("Pile P-01", null);
            // The row the user is on is removed.
            Write(new EditBatch("Delete").DeleteRow("Piles", Ref(Piles.Rows.Single(r => r.Key == "P-01"))));
            Is("Properties", "Select a pile to see its properties.");
        }

        // What a type's table shows of one of its rows: each cell's text, with its column's unit after it as
        // Properties writes a value.
        private static Dictionary<string, string> ShownCells(TableSession session, int row)
        {
            var part = session.Part;
            string Unit(string header) => part.Derived.FirstOrDefault(d => d.Header == header)?.Unit ?? part.Schema.FindColumn(header)?.Unit;
            return session.CellsOf(row).Where(c => c.Header != "Type" && c.Text.Length > 0).ToDictionary(c => c.Header, c =>
                c.Text == "–" || Unit(c.Header) == null ? c.Text : c.Text + " " + Unit(c.Header));
        }

        // A type with an error: every value Properties shows of every type is its cell's text, so its Mass per pile
        // is as the table shows it, and its Checks carries its count.
        [Fact]
        public void A_type_with_an_error_shows_its_results_as_its_table_does()
        {
            Open("12-three-types");
            _pages.Opened("pile-types");
            using var session = Session();
            var types = _project.Edits.Current.Tables["PileTypes"];
            // P2's bars run into each other.
            Write(new EditBatch("Type").Set("PileTypes", Ref(types.Rows.Single(r => r.Key == "P2")), "Cover", CellValue.FromNumber(450)));
            bool errored = false;
            foreach (int row in session.Rows)
            {
                var type = types.Rows.Single(r => r.SheetRow == session.SheetRowOf(row));
                SelectType(type.Key, SelectionSource.Opened);
                var facts = Details.Sections.Single().Facts.ToDictionary(f => f.Name, f => f.Value);
                Assert.Equal(ShownCells(session, row).OrderBy(p => p.Key), facts.OrderBy(p => p.Key));
                if (type.Key != "P2") continue;
                // Its Checks carries the count, and its masses are the cells' own: a dash where the sheet leaves it out.
                string checks = Cell(session, "Checks", row).Text;
                Assert.Matches(@"\d+ errors?", checks);
                Assert.Equal(checks, facts["Checks"]);
                string mass = Cell(session, "Mass per pile", row).Text;
                Assert.Equal(mass == "–" ? mass : mass + " kg", facts["Mass per pile"]);
                errored = true;
            }
            Assert.True(errored, "P2 is not a row of the table.");
        }

        [Fact]
        public void A_type_without_zones_says_what_its_checks_cell_says()
        {
            Open("12-three-types");
            _pages.Opened("pile-types");
            using var session = Session();
            var types = _project.Edits.Current.Tables["PileTypes"];
            Write(new EditBatch("Add").InsertRow("PileTypes", types.BodyRowCount, new Dictionary<string, CellValue>
            {
                ["Type"] = CellValue.FromText("P4"), ["Diameter"] = CellValue.FromNumber(800),
                ["Cover"] = CellValue.FromNumber(75), ["Cage length"] = CellValue.FromNumber(9000)
            }));
            Change("Piles", "Type", CellValue.FromText("P4"));
            SelectType("P4", SelectionSource.Opened);
            string Checks() => Details.Sections.Single().Facts.Single(f => f.Name == "Checks").Value;
            Assert.Equal("Cage not entered yet", Checks());
            Assert.Equal(Cell(session, "Checks", session.Rows.Last()).Text, Checks());
            // The end of the typing counts what was left blank: the tab is told, though no table changed.
            var told = new List<string>();
            _pages.BodyChanged += told.Add;
            _pages.Typing(null);
            Assert.Contains("rebarx.details", told);
        }

        private RebarXParts HelpParts()
        {
            Open("12-three-types");
            var work = (RebarXProject)_project.Work;
            return new RebarXParts(work.ReadOf, new RebarXResults(work.Core), new CageZones(work.ReadOf));
        }

        [Fact]
        public void RebarXHelpTests_every_column_has_words_in_the_order_shown()
        {
            var parts = HelpParts();
            var numbers = NumberFormatInfo.InvariantInfo;
            foreach (var schema in RebarXTables.All)
            {
                var part = parts.Of(schema, () => numbers);
                if (part == null) continue;
                using var session = new TableSession(_project.Edits, part, new EditNumbers(), numbers);
                var cells = new TableCells(part, numbers);
                var sections = RebarXHelp.Of(part, null).Sections;
                Assert.True(sections.Count == 2, $"Missing Help words for {schema.DefaultName} / {string.Join(", ", session.Headers)}");
                var all = sections[1];
                Assert.Equal("Every column", all.Title);
                foreach (string header in session.Headers)
                {
                    string name = cells.HeaderText(header);
                    var fact = all.Facts.SingleOrDefault(f => f.Name == name);
                    Assert.True(fact != null, $"Missing Help words for {schema.DefaultName} / {header}");
                    Assert.InRange(fact.Value.Length, 1, 120);
                    Assert.EndsWith(".", fact.Value);
                    Assert.DoesNotMatch(@"#\d|\b[A-Z]{1,2}(-[A-Z]{1,2})?-?\d{1,2}\b", fact.Value.Replace("P1-04", ""));
                    var derived = part.Derived.SingleOrDefault(d => d.Header == header);
                    if (derived != null) Assert.Equal(derived.Description, fact.Value);

                    var body = RebarXHelp.Of(part, header);
                    Assert.Equal(FactsLook.Words, body.Look);
                    Assert.Equal("About · " + header, body.Title);
                    Assert.Equal(2, body.Sections.Count);
                    Assert.True(body.Sections[0].Card);
                    var card = Assert.Single(body.Sections[0].Facts);
                    Assert.Equal((name, fact.Value), (card.Name, card.Value));
                    Assert.Equal(name, Assert.Single(body.Sections[1].Facts, f => f.Current).Name);
                }
                Assert.Equal(session.Headers.Select(cells.HeaderText), all.Facts.Select(f => f.Name));
            }
        }

        [Fact]
        public void RebarXHelpTests_first_column_or_directions_when_no_column_is_selected()
        {
            var piles = HelpParts().Of(RebarXTables.Piles, () => NumberFormatInfo.InvariantInfo);
            Assert.Equal("About · Pile", RebarXHelp.Of(piles, null).Title);
            Assert.Equal("About · Pile", RebarXHelp.Of(piles, "Pitch").Title);
            var none = RebarXHelp.Of(null, null);
            Assert.Equal(("Help", FactsLook.Words), (none.Title, none.Look));
            Assert.Empty(none.Sections);
            Assert.Equal("Open Pile types, Cage, Piles, Pile caps or Title block to read about its columns.", none.None);
        }

        [Fact]
        public void Pdf_help_gives_both_choices_and_the_blank()
        {
            var help = mbi.rebarx.pages.RebarXSettingsHelp.Of("PDF files", _ => CellValue.Empty, null);
            Assert.Contains("bar schedules", help.Sections[0].Facts[0].Value);
            Assert.Equal(new[] { "One file", "One file · One file for each sheet" }, help.Sections[1].Facts.Select(f => f.Value));
        }

        [Theory]
        [InlineData("CAD files", "one type", "Separate pile types", "Whole project")]
        [InlineData("CAD frame", "An xref is a separate DWG file", "Xref file", "Inside each drawing")]
        public void Cad_help_gives_both_choices_and_the_blank(string header, string says, string blank, string other)
        {
            var help = mbi.rebarx.pages.RebarXSettingsHelp.Of(header, _ => CellValue.Empty, null);
            Assert.Contains(says, help.Sections[0].Facts[0].Value);
            Assert.Equal(new[] { blank, blank + " · " + other }, help.Sections[1].Facts.Select(f => f.Value));
        }

        [Fact]
        public void RebarXHelpTests_words_for_each_input()
        {
            var parts = HelpParts();
            void Check(TableSchema schema, string header, string words)
            {
                var part = parts.Of(schema, () => NumberFormatInfo.InvariantInfo);
                var body = RebarXHelp.Of(part, header);
                Assert.Equal("About · " + header, body.Title);
                Assert.Equal(words, Assert.Single(body.Sections[0].Facts).Value);
            }

            Check(RebarXTables.PileTypes, "Type", "The type's mark. It starts every bar mark, such as P1-04.");
            Check(RebarXTables.PileTypes, "Diameter", "The pile's diameter.");
            Check(RebarXTables.PileTypes, "Cover", "The clear cover from the pile's face to the cage. Left blank, it is the Cover in Settings.");
            Check(RebarXTables.PileTypes, "Cage length", "The cage's length, from its top at the cut-off down.");
            Check(RebarXTables.PileTypes, "Pile count", "Counted from Piles when the type has rows there, else the number typed here. The schedule multiplies by it.");
            Check(RebarXTables.PileTypes, "Bottom cover", "The clear cover from the cage's bottom to the toe. Left blank, it is the Bottom cover in Settings.");
            Check(RebarXTables.PileTypes, "CSL tube count", "How many CSL tubes the cage has, 0 for none. Left blank, it follows the Diameter.");
            Check(RebarXTables.PileTypes, "Test pile", "Yes marks a type whose piles are test piles.");
            foreach (var zone in new[] { RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones })
            {
                Check(zone, "Type", "A mark from Pile types.");
                Check(zone, "No.", "The zone's number, counted from the top of the cage.");
                Check(zone, "Length", "The zone's length. It is the only depth typed: From–to follows from the lengths above it.");
            }
            Check(RebarXTables.LongitudinalZones, "Count", "How many longitudinal bars run in the zone, bundled or not.");
            Check(RebarXTables.LongitudinalZones, "Bar", "The bar diameter. A change between zones is lapped as Settings says.");
            Check(RebarXTables.LongitudinalZones, "Bars per bundle", "2 or 3 where bars stand side by side in bundles. Left blank, single bars.");
            Check(RebarXTables.LongitudinalZones, "Raise lap by", "Raises the lap at this zone's end, where the bar size changes. Enter up to the whole lap. Leave blank to use Settings.");
            Check(RebarXTables.SpiralZones, "Bar", "The spiral bar's diameter.");
            Check(RebarXTables.SpiralZones, "Pitch", "The height of one turn.");
            Check(RebarXTables.RingZones, "Bar", "The ring bar's diameter.");
            Check(RebarXTables.RingZones, "Spacing", "The distance between rings.");
            Check(RebarXTables.Piles, "Pile", "The pile's own mark, as on the setting-out plan. Each pile has one row, and no two rows share a mark.");
            Check(RebarXTables.Piles, "Type", "A mark from Pile types. It gives the pile its diameter, cage and bars; each row counts as one pile of that type.");
            Check(RebarXTables.Piles, "Easting", "The pile centre's easting on the project grid. The site plan uses it.");
            Check(RebarXTables.Piles, "Northing", "The pile centre's northing on the project grid. The site plan uses it.");
            Check(RebarXTables.Piles, "Cut-off", "The level where the pile is cut. The cage starts here.");
            Check(RebarXTables.Piles, "Toe", "The level of the pile's bottom. With Cut-off it checks the cage length.");
            Check(RebarXTables.Piles, "Platform", "The level of the working platform. Left blank, none.");
            Check(RebarXTables.Piles, "On key plan", "Yes for each pile that the key plan shows when Key plan piles in Settings is Chosen piles.");
            Check(RebarXTables.Piles, "Cap", "The pile cap it stands under, one of Pile caps. Left blank, none.");
            Check(RebarXTables.PileCaps, "Cap", "The cap's name, which Piles uses.");
            Check(RebarXTables.PileCaps, "Thickness", "The cap's thickness, typed once for every pile under it.");
            Check(RebarXTables.Parties, "Role", "Which party this is. Each has its own block on the sheet.");
            Check(RebarXTables.Parties, "Name", "The party's name, as its block prints it.");
            Check(RebarXTables.Parties, "Arabic name", "Optional. Printed under the name.");
            Check(RebarXTables.Parties, "Address", "Optional. Printed under the names.");
            Check(RebarXTables.Revisions, "Rev", "The revision's number or letter.");
            Check(RebarXTables.Revisions, "Date", "The revision's date, as a date or as text.");
            Check(RebarXTables.Revisions, "Description", "What this revision changed.");
            Check(RebarXTables.Revisions, "By", "Who drew it.");
            Check(RebarXTables.Revisions, "Checked", "Who checked it.");
            Check(RebarXTables.Revisions, "Approved", "Who approved it.");
            Check(RebarXTables.References, "Type", "What kind of document it is, such as GENERAL ARRANGEMENT.");
            Check(RebarXTables.References, "Document no.", "Its number, as the sheet prints it.");
            Check(RebarXTables.PileTypes, "Mass", RebarXColumnWords.Mass);
            Assert.Equal("Cover (mm)", RebarXHelp.Of(Types, "Cover").Sections[0].Facts[0].Name);
            Assert.Equal("Mass (kg)", RebarXHelp.Of(Types, "Mass").Sections[0].Facts[0].Name);
        }

        [Fact]
        public void RebarXHelpTests_names_match_pages_columns_and_choices()
        {
            Assert.Equal(new[] { "Pile types", "Cage", "Piles", "Pile caps", "Title block", "Settings" },
                new[] { RebarXPages.PileTypesPage, RebarXPages.CagePage, RebarXPages.PilesPage, RebarXPages.PileCapsPage, RebarXPages.TitleBlockPage, RebarXPages.SettingsPage }
                    .Select(id => RebarXPages.Of(id).Title));
            Assert.Equal("Key plan piles", RebarXTables.HeaderOf(PileTables.Settings, PileTables.KeyPlanPiles));
            Assert.Equal("Chosen piles", RebarXTables.ChoiceText(PileTables.Settings, PileTables.KeyPlanPiles, (int)KeyPlanPiles.ChosenPiles));
            Assert.Equal("From–to", RebarXDerived.SpanHeader);
        }
    }
}
