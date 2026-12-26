using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// What one read of the tables gives RebarX's sheets (#1982), as <see cref="RebarXSheets"/> holds it: where Of gives none,
    /// what it keeps of the read, the type drawn first, and whether a type has a sections sheet. Each reads the example
    /// workbook with the tables its input puts in place of the example's own. No window is made.
    /// </summary>
    public class RebarXSheetsTests
    {
        // What the core makes of the example, with the tables given in place of its own, and one table refused, if any.
        private static RebarXRead Read(TableSchema refused, params TableSnapshot[] instead)
        {
            WorkbookSnapshot book = Example.Workbook(instead);
            return RebarXRead.Of(RebarXTables.All.ToDictionary(schema => schema, schema => schema == refused
                ? ReadResult.Fail(WriteOutcome.Busy, null) : ReadResult.Of(book.Tables[schema.TableId])), TextHasher.Instance);
        }

        private static RebarXSheets Of(params TableSnapshot[] instead) => RebarXSheets.Of(Read(null, instead));

        private static TableSnapshot Types(params object[][] rows) => Sheet.Read(RebarXTables.PileTypes, rows);

        private static readonly object[] P1 = Example.Rows()[PileTables.Types][0];

        // The example's tables with a second type, P5, after P1's rows in each: its cage has three spiral zones, so four cuts
        // and a sections sheet (#1521), where P1 has three cuts and none.
        private static TableSnapshot[] WithP5(int diameter)
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            return new[]
            {
                Types(P1, Sheet.Row("P5", diameter, 75, 18000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, rows[PileTables.Longitudinal].Concat(new[]
                {
                    Sheet.Row("P5", 1, 10000, 20, 25), Sheet.Row("P5", 2, 8000, 10, 25),
                }).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, rows[PileTables.Spiral].Concat(new[]
                {
                    Sheet.Row("P5", 1, 3000, 12, 100), Sheet.Row("P5", 2, 12000, 12, 150), Sheet.Row("P5", 3, 3000, 12, 100),
                }).ToArray()),
                Sheet.Read(RebarXTables.RingZones, rows[PileTables.Rings].Concat(new[] { Sheet.Row("P5", 1, 18000, 20, 2000) }).ToArray()),
            };
        }

        [Fact]
        public void Of_NoRead_GivesNone()
        {
            Assert.Null(RebarXSheets.Of(null));
        }

        [Fact]
        public void Of_AReadWithARefusedBlockTable_GivesNone()
        {
            // The sheet's blocks print the References table, which Calculate never reads (#1598): the schedule stands, and the
            // sheets are not made.
            RebarXRead read = Read(RebarXTables.References);

            Assert.NotNull(read);
            Assert.False(read.Complete);
            Assert.Null(RebarXSheets.Of(read));
        }

        [Fact]
        public void Of_GivesTheSchedulesDrawings_AndSettingsValues()
        {
            // The Settings row as the example types it, then the project's name, who drew, checked and approved, and its one note.
            object[] settings = Example.SettingsRow()
                .Concat(new object[] { "Tower A", "Dana Drafter", "Chris Checker", "Alex Approver", "Laps are staggered." }).ToArray();
            RebarXRead read = Read(null, Example.Settings(settings));

            RebarXSheets sheets = RebarXSheets.Of(read);

            Assert.Same(read, sheets.Read);
            Assert.Same(read.Schedule, sheets.Schedule);
            Assert.Equal(read.Snapshot.Fingerprint, sheets.Version);
            Assert.Equal(new[] { "P1" }, sheets.Drawings.Types.Select(t => t.Mark));
            Assert.Equal("Tower A", sheets.Name);
            Assert.Equal("Tower A", sheets.Title.Project);
            Assert.Equal(new[] { "Dana Drafter", "Chris Checker", "Alex Approver" },
                         new[] { sheets.Title.DrawnBy, sheets.Title.CheckedBy, sheets.Title.ApprovedBy });
            Assert.Equal(new[] { "Laps are staggered." }, sheets.Notes);
            Assert.Empty(sheets.ScaleWarnings);
        }

        [Fact]
        public void FirstDrawn_IsTheFirstTypeWithACage()
        {
            // P2 is typed first and has no zone in any table (#1886): its outline is drawn, and the type with a cage is first.
            RebarXSheets sheets = Of(Types(Sheet.Row("P2", 1200, 75, 18000, 4), P1));

            Assert.True(sheets.WaitsForItsCage("P2"));
            Assert.False(sheets.WaitsForItsCage("P1"));
            Assert.Equal("P1", sheets.FirstDrawn);
        }

        [Fact]
        public void FirstDrawn_WhereNoTypeHasACage_IsTheFirst()
        {
            RebarXSheets sheets = Of(Types(Sheet.Row("P2", 1200, 75, 18000, 4), Sheet.Row("P3", 1200, 75, 18000, 4)));

            Assert.Equal("P2", sheets.FirstDrawn);
        }

        [Fact]
        public void FirstDrawn_PassesATypeLeftOut_AndIsNullWhereNoneIsDrawn()
        {
            // P4 has no cage length, so the drawings leave it out: the first type drawn comes first.
            RebarXSheets withP1 = Of(Types(Sheet.Row("P4", 1200, 75, null, 4), P1));
            Assert.Equal(new[] { "P4" }, withP1.Drawings.LeftOut.Select(t => t.Mark));
            Assert.Equal("P1", withP1.FirstDrawn);

            // Alone, nothing is drawn and there is no first type.
            Assert.Null(Of(Types(Sheet.Row("P4", 1200, 75, null, 4))).FirstDrawn);
        }

        [Theory]
        [InlineData("P5", true)]
        [InlineData("p5", true)]
        [InlineData("P1", false)]
        [InlineData("P9", false)]
        [InlineData(null, false)]
        public void NeedsSectionsSheet_OfATypeWithMoreThanThreeCuts(string mark, bool expected)
        {
            // P5 has four cuts, so a sections sheet; P1 has three, so none. A mark the schedule does not have has none.
            Assert.Equal(expected, Of(WithP5(1200)).NeedsSectionsSheet(mark));
        }
    }
}
