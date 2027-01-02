using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using RebarX.Tests;
using RebarX.UI.Tests;
using Xunit;
using static RebarX.UI.Tests.Sheet;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private readonly Queue<Action> _later = new();
        private readonly List<string> _sent = new();

        private WindowTalk CageDrawing(string name = "05-two-spiral-pitches")
        {
            Open(name);
            var talk = new WindowTalk(_sent.Add, _later.Enqueue, this, 1100, 700, WindowSettings.Install,
                KeptParts.Install, _ => { }, _ => "{}", _ => { }, "RebarX", "1", NumberFormatInfo.InvariantInfo, SheetFontOfWindows.Read());
            talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
            Send(talk, "ready", @",""protocol"":1");
            Send(talk, "open", $",\"project\":\"{_project.Key}\",\"page\":\"\",\"tab\":\"rebarx.drawing\"");
            return talk;
        }

        private void Send(WindowTalk talk, string name, string fields)
        {
            _sent.Clear();
            talk.Receive(PageMessage.Read("{\"t\":\"" + name + "\",\"v\":1" + fields + "}"));
            while (_later.Count > 0) _later.Dequeue()();
        }

        private void Show(WindowTalk talk, string page) =>
            Send(talk, "open", $",\"project\":\"{_project.Key}\",\"page\":\"{page}\",\"tab\":\"\"");

        private void Cell(WindowTalk talk, string table, int row)
        {
            string page = table == "PileTypes" ? "pile-types" : "cage";
            string column = table == "PileTypes" ? "Type" : "Length";
            Send(talk, "select", $",\"page\":\"{_project.Key.Length}:{_project.Key}{page}\",\"table\":\"{table}\",\"here\":true,\"went\":false,\"row\":{row},\"column\":\"{column}\"");
        }

        [Theory]
        [InlineData("elevation", 1)]
        [InlineData("section", 2)]
        [InlineData("guide", 0)]
        public void Page_stroke_weights(string drawing, int index)
        {
            using var talk = CageDrawing();
            bool guide = drawing == "guide";
            if (guide)
            {
                Show(talk, "cage");
                Cell(talk, "LongitudinalZones", 1);
                Send(talk, "open", $",\"project\":\"{_project.Key}\",\"page\":\"\",\"tab\":\"rebarx.help\"");
            }
            string message = _sent.Last(m => m.Contains("<svg "));
            var svg = XElement.Parse(Regex.Matches(message, "<svg .*?</svg>")[index].Value.Replace("\\\"", "\""));
            void Width(string role, string width)
            {
                var paths = svg.Descendants().Where(e => (string)e.Attribute("stroke") == $"var(--drawing-{role},var(--drawing-ink))");
                Assert.Equal(new[] { width }, paths.Select(e => (string)e.Attribute("stroke-width")).Distinct());
            }
            Width(guide ? "structure" : "concrete", "0.25");
            // Longitudinal bars are filled dots in section. The ring bar has a stroke.
            Width(guide ? "bar" : drawing == "section" ? "ring" : "bar-1", drawing == "section" ? "2" : "0.5");
        }

        private void Pick(WindowTalk talk, string key) =>
            Send(talk, "picked", $",\"room\":\"side\",\"project\":\"{_project.Key}\",\"page\":\"\",\"tab\":\"rebarx.drawing\",\"entity\":\"{key}\"");

        [Fact]
        public void Moving_between_two_of_five_hundred_piles_sends_only_marks_for_the_drawings()
        {
            using var talk = CageDrawing("01-simple-pile");
            var add = new EditBatch("More piles");
            for (int i = Piles.Rows.Count; i < 500; i++)
                add.InsertRow("Piles", Piles.BodyRowCount, new Dictionary<string, CellValue>
                {
                    ["Pile"] = CellValue.FromText("Extra-" + i), ["Type"] = CellValue.FromText("P1"),
                    ["Easting"] = CellValue.FromNumber(i), ["Northing"] = CellValue.FromNumber(1)
                });
            Write(add);
            Assert.Equal(500, Piles.Rows.Count);
            while (_later.Count > 0) _later.Dequeue()();
            Show(talk, "piles");
            void Select(int row) => Send(talk, "select",
                $",\"page\":\"{_project.Key.Length}:{_project.Key}piles\",\"table\":\"Piles\",\"here\":true,\"went\":false,\"row\":{row},\"column\":\"Pile\"");
            Select(1);
            Select(2);
            Assert.Contains("row:Piles/" + Piles.Rows[1].Key, Marks());
            Assert.DoesNotContain(_sent, m => m.StartsWith("{\"t\":\"drawing\""));
            Show(talk, "cage");
            Cell(talk, "SpiralZones", 1);
            Assert.Contains(TableEntities.Row("Piles", Piles.Rows[1].Key), Drawing.Marked);
            Assert.Contains(Drawing.Marked, e => e.Kind == "bar");
            Assert.Equal("Elevation", Drawing.MainPart.GroupTitle);
            Assert.NotNull(Drawing.Range);
        }

        [Theory]
        [InlineData("LongitudinalZones", 1, 0, 9)]
        [InlineData("SpiralZones", 1, 0, 3)]
        [InlineData("SpiralZones", 2, 3, 9)]
        [InlineData("RingZones", 1, 0, 9)]
        public void CageDrawing_band_follows_the_zone(string table, int row, double from, double to)
        {
            using var talk = CageDrawing();
            Show(talk, "cage");
            Cell(talk, table, row);
            var range = Drawing.Range.Value;
            Assert.Equal(-0.6, range.MinX);
            Assert.Equal(0.6, range.MaxX);
            Assert.Equal(-from, range.MaxY);
            Assert.Equal(-to, range.MinY);
            if (row != 2) return;
            Assert.DoesNotContain("\"band\"", Marks());
            Send(talk, "setting", ""","id":"zone","value":"band" """);
            Assert.Contains("\"band\"", Marks());
            Send(talk, "setting", ""","id":"zone","value":"bars" """);
            Assert.DoesNotContain("\"band\"", Marks());
            Send(talk, "setting", ""","id":"zone","value":"band" """);
            Assert.Contains("\"band\"", Marks());
            Change("SpiralZones", "Length", CellValue.FromNumber(2500));
            while (_later.Count > 0) _later.Dequeue()();
            Assert.Equal(-2.5, Drawing.Range.Value.MaxY);
            Assert.Equal(-8.5, Drawing.Range.Value.MinY);
        }

        [Fact]
        public void CageDrawing_a_blank_press_brings_back_the_band()
        {
            using var talk = CageDrawing();
            Show(talk, "cage");
            Send(talk, "setting", ""","id":"zone","value":"band" """);
            // The last zone has no bar yet, so the band is all it shows.
            var zones = _project.Edits.Current.Tables["SpiralZones"];
            Write(new EditBatch("Zone").Set("SpiralZones", Ref(zones.Rows.Last()), "Length", CellValue.FromNumber(3000))
                .InsertRow("SpiralZones", zones.BodyRowCount, new Dictionary<string, CellValue>
                {
                    ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(3), ["Length"] = CellValue.FromNumber(3000)
                }));
            while (_later.Count > 0) _later.Dequeue()();
            Cell(talk, "SpiralZones", 3);
            Assert.Empty(Drawing.Marked);
            Pick(talk, "");
            Assert.Contains("\"band\"", Marks());
        }

        private string Marks() => Assert.Single(_sent, m => m.StartsWith("{\"t\":\"marked\""));

        [Fact]
        public void CageDrawing_leaving_for_the_saved_type_cell_clears_marks_and_disables_picks()
        {
            using var talk = CageDrawing();
            Show(talk, "pile-types");
            Show(talk, "cage");
            Cell(talk, "SpiralZones", 2);
            var bar = Drawing.Marked.First().ToString();
            Assert.Contains(bar, Marks());
            Show(talk, "pile-types");
            Assert.Contains("\"entities\":[]", Marks());
            Pick(talk, bar);
            Assert.DoesNotContain(_sent, m => m.Contains("\"page\":\"cage\"") || m.StartsWith("{\"t\":\"go\""));
            Assert.Null(Drawing.Picked(TableEntities.Row("PileTypes", "P1")));
        }

        [Fact]
        public void CageDrawing_entering_Cage_at_its_saved_zone_restores_marks_and_picks()
        {
            using var talk = CageDrawing();
            Show(talk, "cage");
            Cell(talk, "SpiralZones", 1);
            var first = Drawing.Marked.First().ToString();
            Cell(talk, "SpiralZones", 2);
            var second = Marks();
            Show(talk, "pile-types");
            Cell(talk, "PileTypes", 1);
            Assert.Empty(Drawing.Marked);
            Show(talk, "cage");
            Assert.Equal(second, Marks());
            Pick(talk, first);
            Assert.Contains(_sent, m => m.Contains("\"table\":\"SpiralZones\",\"row\":1"));
        }

        [Fact]
        public void CageDrawing_the_sketch_in_Help_follows_an_edit_and_the_type()
        {
            string Facts() => Assert.Single(_sent, m => m.StartsWith("{\"t\":\"facts\""));
            using var talk = CageDrawing("12-three-types");
            Show(talk, "cage");
            Cell(talk, "RingZones", 1);
            Send(talk, "open", $",\"project\":\"{_project.Key}\",\"page\":\"\",\"tab\":\"rebarx.help\"");
            Assert.Contains("Spacing 2,000 mm", Facts());
            _sent.Clear();
            Change("RingZones", "Spacing", CellValue.FromNumber(1500));
            while (_later.Count > 0) _later.Dequeue()();
            Assert.Contains("Spacing 1,500 mm", Facts());
            _sent.Clear();
            Cage.Choice.Choose("P3");
            while (_later.Count > 0) _later.Dequeue()();
            Assert.DoesNotContain("Spacing 1,500 mm", _sent.Last(m => m.StartsWith("{\"t\":\"facts\"")));
        }

        // Each page that opens sends the pane's Properties or Help once, and only the tab that is shown.
        [Theory]
        [InlineData("rebarx.details", "Ring zone 1", "Pile P-01")]
        [InlineData("rebarx.help", "About", "About")]
        public void CageDrawing_opening_a_page_sends_the_shown_facts_once(string tab, string ofCage, string ofPiles)
        {
            static bool IsFacts(string message) => message.StartsWith("{\"t\":\"facts\"");
            using var talk = CageDrawing("12-three-types");
            Show(talk, "piles");
            Assert.DoesNotContain(_sent, IsFacts);
            Show(talk, "cage");
            Cell(talk, "RingZones", 1);
            Send(talk, "open", $",\"project\":\"{_project.Key}\",\"page\":\"\",\"tab\":\"{tab}\"");
            Assert.Contains(ofCage, Assert.Single(_sent, IsFacts));
            Show(talk, "piles");
            Assert.Contains(ofPiles, Assert.Single(_sent, IsFacts));
            Show(talk, "cage");
            Assert.Contains(ofCage, Assert.Single(_sent, IsFacts));
            Show(talk, "cage");
            Assert.DoesNotContain(_sent, IsFacts);
        }

        // The tab was called Details. A window that chose it by its id still shows it, as Properties, once the pages are
        // made anew (#2959).
        [Fact]
        public void The_tab_chosen_as_details_is_shown_as_properties_after_the_pages_change()
        {
            const string named = "\"id\":\"rebarx.details\",\"title\":\"Properties\"";
            const string shown = "\"page\":\"piles\",\"tab\":\"rebarx.details\"";
            using var talk = CageDrawing("12-three-types");
            Show(talk, "piles");
            Send(talk, "select", $",\"page\":\"{_project.Key.Length}:{_project.Key}piles\",\"table\":\"Piles\",\"here\":true,\"went\":false,\"row\":1,\"column\":\"Pile\"");
            Send(talk, "open", $",\"project\":\"{_project.Key}\",\"page\":\"\",\"tab\":\"rebarx.details\"");
            string frame = Assert.Single(_sent, m => m.StartsWith("{\"t\":\"frame\""));
            Assert.True(frame.Contains(named), frame);
            Assert.True(frame.Contains(shown), frame);
            string pile = "\"tab\":\"rebarx.details\",\"title\":\"Pile " + Piles.Rows[0].Key + "\"";
            string facts = Assert.Single(_sent, m => m.StartsWith("{\"t\":\"facts\""));
            Assert.True(facts.Contains(pile), facts);
            // The pages are made anew, as the status line of a saved file makes them: the tab chosen is still the one
            // shown, by its old id.
            _ = Sheets;
            _sent.Clear();
            Assert.True(Pdf().Press());
            while (_later.Count > 0) _later.Dequeue()();
            frame = Assert.Single(_sent, m => m.StartsWith("{\"t\":\"frame\""));
            Assert.True(frame.Contains(named), frame);
            Assert.True(frame.Contains(shown), frame);
        }

        [Fact]
        public void CageDrawing_new_zone_allows_a_bar_to_lead_to_its_zone()
        {
            using var talk = CageDrawing();
            Show(talk, "cage");
            Cell(talk, "SpiralZones", 2);
            var bar = Drawing.Marked.First();
            Cell(talk, "SpiralZones", 0);
            Assert.Null(_pages.Content.Page("cage").Selection.Current);
            Assert.Empty(Drawing.Marked);
            Assert.NotNull(Drawing.Picked);
            Assert.Equal(TableEntities.Row("SpiralZones", ZoneCell("SpiralZones", 1).Key), Drawing.Picked(bar).Entity);
        }

        [Theory]
        [InlineData("")]
        [InlineData("type:P1")]
        public void CageDrawing_a_miss_restores_the_ring_marks_immediately(string key)
        {
            using var talk = CageDrawing("06-two-ring-zones");
            Show(talk, "cage");
            Cell(talk, "RingZones", 1);
            var marks = Marks();
            Assert.Contains("bar:P1-04", marks);
            Pick(talk, key);
            Assert.Equal(marks, Marks());
        }

        [Fact]
        public void CageDrawing_picking_a_bar_of_the_cursors_own_zone_gives_all_its_marks_back()
        {
            using var talk = CageDrawing("06-two-ring-zones");
            Show(talk, "cage");
            Cell(talk, "RingZones", 1);
            var marks = Marks();
            Pick(talk, "bar:P1-04");
            Assert.Equal(marks, Marks());
        }

        [Fact]
        public void CageDrawing_picking_a_ring_moves_the_band_even_when_the_marks_match()
        {
            using var talk = CageDrawing("06-two-ring-zones");
            Show(talk, "cage");
            Send(talk, "setting", ""","id":"zone","value":"band" """);
            Cell(talk, "RingZones", 2);
            var marks = Marks();
            var bars = Drawing.Marked.ToArray();
            Pick(talk, "bar:P1-04");
            Assert.Contains(_sent, m => m.Contains("\"table\":\"RingZones\",\"row\":1"));
            Cell(talk, "RingZones", 1);
            Assert.Equal(bars, Drawing.Marked);
            Assert.NotEqual(marks, Marks());
        }

        private static RebarXSheets SheetsOf(params TableSnapshot[] tables)
        {
            var book = Example.Workbook(tables);
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => ReadResult.Of(book.Tables[s.TableId])), TextHasher.Instance));
        }

        [Fact]
        public void CageDrawing_duplicate_numbers_mark_separately_and_do_not_navigate()
        {
            var s = SheetsOf(Read(RebarXTables.PileTypes, Row("P1", 1200, 75, 12000, 4)),
                Read(RebarXTables.SpiralZones, Row("P1", 1, 6000, 10, 100), Row("P1", 1, 6000, 12, 200)));
            var rows = s.Read.Snapshot.Tables[PileTables.Spiral].Rows;
            DrawingBody At(int i) => RebarXTabs.Drawing(s, "P1", _ => { },
                cage: new PageSelection(PileTables.Spiral, rows[i].Key, rows[i].SheetRow));
            Assert.NotEmpty(At(0).Marked);
            Assert.Empty(At(0).Marked.Intersect(At(1).Marked));
            Assert.Null(At(1).Picked(At(1).Marked.Last()));
        }

        [Fact]
        public void CageDrawing_clips_at_the_foot_and_omits_a_zone_below_it()
        {
            var s = SheetsOf(Read(RebarXTables.PileTypes, Row("P1", 1200, 75, 12000, 4)),
                Read(RebarXTables.SpiralZones, Row("P1", 1, 13000, 10, 100), Row("P1", 2, 1000, 12, 200)));
            var rows = s.Read.Snapshot.Tables[PileTables.Spiral].Rows;
            DrawingBody At(int i) => RebarXTabs.Drawing(s, "P1", _ => { },
                cage: new PageSelection(PileTables.Spiral, rows[i].Key, rows[i].SheetRow));
            Assert.Equal(-12, At(0).Range.Value.MinY);
            Assert.Null(At(1).Range);
        }

        [Fact]
        public void CageDrawing_a_zone_with_a_blank_bar_marks_nothing()
        {
            var s = SheetsOf(Read(RebarXTables.PileTypes, Row("P1", 1200, 75, 12000, 4)),
                Read(RebarXTables.SpiralZones, Row("P1", 1, 12000, null, 150)));
            Assert.True(s.Read.TryZone(PileTables.Spiral, 0, out _, out var zone));
            Assert.Null(zone.Marks);
            var row = s.Read.Snapshot.Tables[PileTables.Spiral].Rows[0];
            Assert.Empty(RebarXTabs.Drawing(s, "P1", _ => { },
                cage: new PageSelection(PileTables.Spiral, row.Key, row.SheetRow)).Marked);
        }
    }
}
