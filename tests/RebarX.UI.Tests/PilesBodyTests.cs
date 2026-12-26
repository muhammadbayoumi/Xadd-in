using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>The Piles page as data (#2067), with no window.</summary>
    public class PilesBodyTests
    {
        private static readonly string TypeColumn = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type), CapColumn = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Cap);

        // The page over the example's tables, but for the reads given.
        private static TablePart Part(params (TableSchema Schema, ReadResult Read)[] reads) => Assert.Single(PilesBody.Of(schema =>
        {
            Assert.Contains(schema, new[] { RebarXTables.Piles, RebarXTables.PileTypes, RebarXTables.PileCaps });
            return reads.Where(r => r.Schema == schema).Select(r => r.Read).FirstOrDefault() ?? ReadResult.Of(Example.Table(schema.TableId));
        }).Tables);

        private static string[] Offered(TablePart part, string column) => part.Lists.Single(l => l.Header == column).Items.ToArray();

        [Fact]
        public void The_part_is_what_the_window_adds_to_Piles()
        {
            TablePart part = Part();

            Assert.Same(RebarXTables.Piles, part.Schema);
            Assert.Null(part.Caption);
            Assert.Null(part.WhyNoRows);
            Assert.Equal(("Add pile", "New pile", "No piles yet.", true), (part.Words.Add, part.Words.NewRow, part.Words.Empty, part.Words.RowMarks));
            Assert.Equal(new[] { TypeColumn, CapColumn }, part.Lists.Select(l => l.Header));
            Assert.Equal(new[] { "X9 is not a pile type in Pile types.", "X9 is not a pile cap in Pile caps." }, part.Lists.Select(l => l.OffList("X9")));
            Assert.Equal((Func<EditTicket, TableSnapshot, string>)KeyFaults.Refused, part.RefusalWords);
            Assert.True(part.FaultsInFindings);
            Assert.True(part.Derived.Count == 0 && part.Fallbacks.Count == 0 && part.Filled.Count == 0 && part.Shows == null && part.NewRow == null && part.AfterDelete == null);
        }

        [Fact]
        public void The_lists_hold_each_name_once()
        {
            object[][] names = new[] { " P1 ", "", "p1", "P2" }.Select(n => Sheet.Row(n, 1000)).ToArray();
            TablePart part = Part((RebarXTables.PileTypes, ReadResult.Of(Sheet.Read(RebarXTables.PileTypes, names))),
                                  (RebarXTables.PileCaps, ReadResult.Of(Sheet.Read(RebarXTables.PileCaps, names))));

            Assert.Equal(new[] { "P1", "P2" }, Offered(part, TypeColumn));
            Assert.Equal(new[] { "P1", "P2" }, Offered(part, CapColumn));
        }

        public static IEnumerable<object[]> Sources() =>
            from types in new[] { true, false } from outcome in new[] { WriteOutcome.Missing, WriteOutcome.Busy } select new object[] { types, outcome.ToString() };

        [Theory]
        [MemberData(nameof(Sources))]
        public void A_source_not_read_offers_nothing(bool types, string outcome)
        {
            TablePart part = Part((types ? RebarXTables.PileTypes : RebarXTables.PileCaps, ReadResult.Fail((WriteOutcome)Enum.Parse(typeof(WriteOutcome), outcome), null)));

            Assert.Empty(Offered(part, types ? TypeColumn : CapColumn));
            Assert.NotEmpty(Offered(part, types ? CapColumn : TypeColumn));
        }

        [Fact]
        public void Piles_not_read_says_why()
        {
            TablePart missing = Part((RebarXTables.Piles, ReadResult.Fail(WriteOutcome.Missing, null))), busy = Part((RebarXTables.Piles, ReadResult.Fail(WriteOutcome.Busy, "editing")));

            Assert.Equal("The table RebarX_Piles is not in this workbook.", missing.WhyNoRows);
            Assert.Equal("The table RebarX_Piles could not be read (Busy).", busy.WhyNoRows);
            Assert.Equal(("Add pile", "Add pile"), (missing.Words.Add, busy.Words.Add));
        }

        [Fact]
        public void The_page_names_no_window()
        {
            string code = RebarXPagesTests.CodeOf("Pages", "PilesBody.cs");
            Assert.Contains("class PilesBody", code);
            Assert.Contains("namespace mbi.rebarx.pages", code);
            Assert.Empty(RebarXPagesTests.Windows(code));
        }
    }
}
