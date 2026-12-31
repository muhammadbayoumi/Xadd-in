using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.pages;
using mbi.rebarx.core;
using mbi.platform.drawing;
using RebarX.UI.Tests;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;
using Xunit;
using static RebarX.UI.Tests.Sheet;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Fact]
        public void Table_sketch_skips_bad_lengths_and_shows_the_whole_longest_row()
        {
            var rows = Example.Rows();
            rows[PileTables.Types] = new[] { Row("P1", 1200, 75, 14000, 1) };
            rows[PileTables.Spiral] = new object[] { 8000, null, 0, -100, "bad", 5500 }
                .Select((length, i) => Row("P1", i + 1, length, 12, 100)).ToArray();
            rows[PileTables.Rings] = Enumerable.Range(1, 60).Select(i => Row("P1", i, 250, 20, 200)).ToArray();
            TableSketch ReadSketch()
            {
                var reads = RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(Read(t, rows[t.TableId])));
                var results = new RebarXResults(new RebarXReads(TextHasher.Instance, null, () => reads));
                var zones = new CageZones(t => reads[t]);
                var body = CageBody.Of(t => reads[t], results, zones, () => NumberFormatInfo.InvariantInfo);
                Assert.Null(body.Sketch?.Invoke());
                zones.KeepCageType();
                return CageBody.Of(t => reads[t], results, zones, () => NumberFormatInfo.InvariantInfo).Sketch?.Invoke();
            }
            var sketch = ReadSketch();
            Assert.True(sketch != null, "Valid neighbours disappeared with invalid lengths");
            var shapes = sketch.Scene.Layers.SelectMany(l => l.Primitives).ToList();
            Assert.Equal(64, shapes.OfType<Polygon>().Count(p => p.Pattern == FillPattern.Solid));
            Assert.Single(shapes.OfType<Polygon>(), p => p.Pattern == FillPattern.Hatch45);
            Assert.Contains("500 mm uncovered", sketch.Says);
            Assert.Contains("8,000–13,500", sketch.Says);
            Assert.Contains(shapes.OfType<Label>(), l => l.Text == "18.00");
            Assert.DoesNotContain(shapes.OfType<Label>(), l => l.Text.Contains("@200"));
            var settings = rows[PileTables.Settings][0];
            settings[System.Array.IndexOf(settings, "BS 8666:2005")] = "unknown";
            Assert.NotNull(ReadSketch());
            rows[PileTables.Types][0][3] = null;
            Assert.Null(ReadSketch());
            rows[PileTables.Types][0][3] = 14000;
            foreach (var id in new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings })
                rows[id] = new[] { Row("P1", 1, 0, 12, 100) };
            Assert.Null(ReadSketch());
        }

        [Theory]
        [InlineData("12-three-types")]
        [InlineData("19-zones-too-short")]
        public void Table_sketch_describes_the_selected_depths(string sample)
        {
            Open(sample);
            var work = (RebarXProject)_project.Work;
            var zones = new CageZones(work.ReadOf);
            foreach (var mark in zones.CageTypes())
            {
                zones.ChooseCageType(mark);
                var body = CageBody.Of(work.ReadOf, new RebarXResults(work.Core), zones, () => NumberFormatInfo.InvariantInfo);
                var sketch = body.Sketch?.Invoke();
                Assert.True(sketch != null, "No depth strip for " + mark);
                Assert.Equal(RebarXTabs.DrawingId, sketch.Tab);
                Assert.Contains(mark, sketch.Says);
                Assert.Contains("tables", sketch.Says);
                foreach (var part in body.Tables) Assert.Contains(part.Caption, sketch.Says);
                if (sample == "19-zones-too-short") Assert.Contains("uncovered", sketch.Says);
            }
        }

        [Fact]
        public void Table_sketch_has_a_distinct_XML_safe_target_for_each_row()
        {
            Open("19-zones-too-short");
            var sketch = Cage.Sketch();
            var areas = sketch.Scene.Layers.SelectMany(l => l.Primitives).OfType<Polygon>()
                .Where(p => p.Pattern == FillPattern.Solid).ToArray();
            Assert.NotEmpty(areas);
            Assert.Equal(areas.Length, areas.Select(p => p.Entity).Distinct().Count());
            foreach (var area in areas)
            {
                Assert.False(area.Entity.IsEmpty);
                var cell = sketch.Links[area.Entity];
                Assert.Equal("Length", cell.Column);
                Assert.Contains(_project.Edits.Current.Tables[cell.TableId].Rows, r => r.SheetRow == cell.SheetRow && r.Key == cell.Key);
                Assert.False(area.Entity.ToString().Any(char.IsControl), "XML replaces the row key separator");
            }
        }

        [Fact]
        public void Only_input_tables_with_rows_have_parts()
        {
            Open();
            var work = (RebarXProject)_project.Work;
            var parts = new RebarXParts(work.ReadOf, new RebarXResults(work.Core), new CageZones(work.ReadOf));
            var inputs = RebarXPages.All.Where(p => p.Section == RebarXPages.InputSection)
                .SelectMany(p => p.Tables).Select(t => t.Schema).ToArray();
            Assert.Equal(9, inputs.Length);
            foreach (var schema in RebarXTables.All.Concat(new[] { BbsTable.Schema }))
            {
                var part = parts.Of(schema, () => NumberFormatInfo.InvariantInfo);
                if (inputs.Contains(schema)) Assert.Same(schema, part.Schema);
                else Assert.Null(part);
            }
        }

        [Fact]
        public void Cage_shows_the_chosen_types_zones()
        {
            Open("12-three-types");
            var work = (RebarXProject)_project.Work;
            var cage = new CageZones(work.ReadOf);
            cage.ChooseCageType("P2");
            var results = new RebarXResults(work.Core);
            var parts = CageBody.Of(work.ReadOf, results, cage, () => NumberFormatInfo.InvariantInfo).Tables;
            Assert.Equal(new[] { "Longitudinal", "Spiral", "Rings" }, parts.Select(p => p.Caption));
            foreach (var part in parts)
            {
                var schema = part.Schema;
                Assert.Equal(new[] { "From–to" }.Concat(results.ZoneColumns(schema).Select(c => c.Header)),
                    part.Derived.Select(c => c.Header));
                Assert.Equal(("Add zone", "New zone", RebarXWords.ZonesEmpty(schema.TableId, "P2")),
                    (part.Words.Add, part.Words.NewRow, part.Words.Empty));
                Assert.Equal("Bar", Assert.Single(part.Lists).Header);
                Assert.Equal(new[] { "Type", "No." }, part.Filled);
                Assert.NotNull(part.NewRow);
                Assert.NotNull(part.AfterDelete);
                Assert.True(part.AddCopiesLast);
                Assert.True(part.FaultsInFindings);
                Assert.NotNull(part.RefusalWords);
                foreach (var row in work.ReadOf(schema).Snapshot.Rows)
                    Assert.Equal(row["Type"].ToString() == "P2", part.Shows(schema.Columns.ToDictionary(c => c.Header, c => row[c.Header])));
            }
        }

        [Theory]
        [InlineData("13-wrong-input")]
        [InlineData("16-bundled-bars")]
        [InlineData("19-zones-too-short")]
        [InlineData("21-pairs-change-size")]
        public void The_two_windows_give_the_same_zone_results(string name)
        {
            Open(name);
            var work = (RebarXProject)_project.Work;
            var zones = new CageZones(work.ReadOf);
            var parts = new RebarXParts(work.ReadOf, new RebarXResults(work.Core), zones);
            foreach (var type in zones.CageTypes())
            {
                zones.ChooseCageType(type);
                Cage.Choice.Choose(type);
                foreach (var part in Cage.Tables)
                {
                    var today = parts.Of(part.Schema, () => NumberFormatInfo.CurrentInfo);
                    using var expected = new TableSession(_project.Edits, today, new EditNumbers(), NumberFormatInfo.CurrentInfo);
                    using var actual = new TableSession(_project.Edits, part, new EditNumbers(), NumberFormatInfo.CurrentInfo);
                    Assert.Equal(expected.Rows, actual.Rows);
                    foreach (var id in expected.Rows)
                    foreach (var column in today.Derived)
                        Assert.Equal(Cell(expected, column.Header, id).Text, Cell(actual, column.Header, id).Text);
                }
            }
        }

        [Fact]
        public void Without_types_all_zones_show_and_missing_rings_say_why()
        {
            Open("12-three-types");
            var work = (RebarXProject)_project.Work;
            var missing = ReadResult.Fail(WriteOutcome.Missing, null);
            var rings = RebarXPages.Of(RebarXPages.CagePage).Tables.Last().Schema;
            ReadResult ReadOf(TableSchema schema) => schema == rings ? missing :
                schema == RebarXTables.PileTypes ? ReadResult.Of(Read(schema)) : work.ReadOf(schema);
            var cage = new CageZones(ReadOf);
            cage.KeepCageType();
            var parts = CageBody.Of(ReadOf, new RebarXResults(work.Core), cage, () => NumberFormatInfo.InvariantInfo).Tables;
            Assert.Equal(RebarXWords.Unread(rings, missing), parts.Last().WhyNoRows);
            foreach (var part in parts)
            {
                Assert.Equal(RebarXWords.Of(part.Schema.TableId).Empty, part.Words.Empty);
                Assert.False(part.WriteCopy);
                Assert.Empty(part.Filled);
                Assert.Null(part.NewRow);
                Assert.Null(part.AfterDelete);
                foreach (var row in work.ReadOf(part.Schema).Snapshot.Rows)
                    Assert.True(part.Shows(part.Schema.Columns.ToDictionary(c => c.Header, c => row[c.Header])));
            }
        }
    }
}
