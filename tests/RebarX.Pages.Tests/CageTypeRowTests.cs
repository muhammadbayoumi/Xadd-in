using System;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.pages;
using RebarX.UI.Tests;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private RowChoice CageLine(NumberFormatInfo numbers = null)
        {
            var work = (RebarXProject)_project.Work;
            var zones = new CageZones(work.ReadOf);
            zones.KeepCageType();
            return new CageTypeRow(zones, work.ReadOf, work.Core, this)
                .Of(numbers ?? NumberFormatInfo.InvariantInfo, zones.ChooseCageType);
        }

        [Fact]
        public void Cage_shows_the_cells_in_order_with_their_sources_and_separators()
        {
            Open();
            var row = CageLine();
            Assert.Equal("Pile type", row.Label);
            Assert.Equal("P1", row.Chosen);
            Assert.Null(Assert.Single(row.Items).Error);
            Assert.Equal(new[] { "P1", "Ø1,200", "cover 100 mm", "cage 9,000 mm", "4 piles", "mass per pile 700.0 kg" },
                row.Line.Select(r => r.Words + r.Value));
            Assert.Equal(new FallbackKind?[] { null, null, FallbackKind.Inherited, null, FallbackKind.Derived, FallbackKind.Derived },
                row.Line.Select(r => r.Kind));
            Assert.Equal(new[] { null, null, RebarXColumnWords.Cover, null, RebarXColumnWords.PileCount, RebarXColumnWords.MassPerPile },
                row.Line.Select(r => r.Description));
            Assert.Equal("700,0 kg", CageLine(CultureInfo.GetCultureInfo("de-DE").NumberFormat).Line.Last().Value);
        }

        [Fact]
        public void Cage_distinguishes_no_piles_from_a_typed_zero()
        {
            Open();
            var remove = new EditBatch("Remove piles");
            foreach (var row in Piles.Rows) remove.DeleteRow("Piles", Ref(row));
            Write(remove);
            var line = CageLine().Line;
            Assert.Equal(5, line.Count);
            Assert.Equal("700.1 kg", line.Last().Value);
            Change("PileTypes", "Pile count", CellValue.FromNumber(0));
            line = CageLine().Line;
            Assert.Equal("0 piles", line[4].Value);
            Assert.Null(line[4].Kind);
            Assert.Equal("mass per pile –", line.Last().Words);
        }

        [Fact]
        public void Cage_has_no_row_without_types()
        {
            Open(null);
            Assert.Null(CageLine());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_hundred_choices_share_one_read_and_each_left_out_type_has_its_reason(bool blankDiameter)
        {
            Open(blankDiameter ? "01-simple-pile" : "13-wrong-input");
            var work = (RebarXProject)_project.Work;
            var reads = RebarXTables.All.ToDictionary(t => t, work.ReadOf);
            var core = new RebarXReads(TextHasher.Instance, this, () => reads);
            if (blankDiameter)
                reads[RebarXTables.PileTypes] = ReadResult.Of(Sheet.Read(RebarXTables.PileTypes,
                    Sheet.Row("P1", 1200, null, 9000), Sheet.Row("P2", null, 75, 9000, 1)));
            int calls = 0;
            var make = core.Make;
            core.Make = (tables, hasher) => { calls++; return make(tables, hasher); };
            var zones = new CageZones(t => reads[t]);
            zones.KeepCageType();
            var cage = new CageTypeRow(zones, t => reads[t], core, this);
            RowChoice Row() => cage.Of(NumberFormatInfo.InvariantInfo, zones.ChooseCageType);
            var row = Row();
            var omitted = RebarXSheets.Of(core.Current).Drawings.LeftOut;
            Assert.Equal(omitted.Count, row.Items.Count(i => i.Error != null));
            if (blankDiameter)
                Assert.Equal("Not drawn (needs a valid Diameter, Cover and Cage length)", row.Items[1].Error);
            foreach (var type in omitted)
                Assert.Equal("Not drawn (" + type.Why + ")", row.Items.Single(i => i.Text == type.Mark).Error);
            for (int i = 0; i < 100; i++)
            {
                var item = row.Items[i % row.Items.Count];
                row.Choose(item.Text);
                row = Row();
                Assert.Equal(item.Text, row.Chosen);
                if (blankDiameter && item.Text == "P2") Assert.DoesNotContain(row.Line, r => r.Words == "Ø");
                if (item.Error != null) Assert.Equal(item.Error, row.Line.Last().Words);
            }
            Assert.Equal(1, calls);
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, "Spiral zones could not be read while Excel was busy. Close the project, then open it again.")]
        [InlineData(WriteOutcome.Failed, "Spiral zones could not be read. Close the project, then open it again.")]
        public void The_row_and_page_explain_the_same_refusal(WriteOutcome outcome, string expected)
        {
            Open();
            var work = (RebarXProject)_project.Work;
            var reads = RebarXTables.All.ToDictionary(t => t, work.ReadOf);
            reads[RebarXTables.SpiralZones] = ReadResult.Fail(outcome, null);
            var core = new RebarXReads(TextHasher.Instance, this, () => reads);
            var zones = new CageZones(t => reads[t]);
            zones.KeepCageType();
            var cage = new CageTypeRow(zones, t => reads[t], core, this);
            Assert.Equal(expected, RebarXWords.Unread(RebarXTables.SpiralZones, reads[RebarXTables.SpiralZones]));
            Assert.Equal(expected, cage.Of(NumberFormatInfo.InvariantInfo, zones.ChooseCageType).Line.Last().Words);
        }
    }
}
