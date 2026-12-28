using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.pages;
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
        public void Only_input_tables_with_rows_have_parts()
        {
            Open();
            var work = (RebarXProject)_project.Work;
            var parts = new RebarXParts(work.ReadOf, new RebarXResults(work.Core), new CageZones(work.ReadOf));
            var inputs = RebarXPages.All.Where(p => p.Section == RebarXPages.InputSection)
                .SelectMany(p => p.Tables).Select(t => t.Schema).ToArray();
            Assert.Equal(6, inputs.Length);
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
