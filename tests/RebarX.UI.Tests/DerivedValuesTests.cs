using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The read views' italic values (#986): each is the value RebarX's reading works out (<see cref="PileInput"/>), from
    /// the rows the window holds.
    /// </summary>
    public class DerivedValuesTests
    {
        // Two types, out of No. order, a zone with no No., a blank Length, and a type typed with spaces and in lower case.
        private static readonly object[][] Mixed =
        {
            Sheet.Row("P2", 2, 4000, 8, 20),
            Sheet.Row("P1", 2, 8000, 10, 25),
            Sheet.Row(" p1 ", 1, 10000, 20, 25),
            Sheet.Row("P2", 1, 6000, 8, 20),
            Sheet.Row("P2", null, 3000, 8, 20),
            Sheet.Row("P1", 3, null, 10, 25),
        };

        public static IEnumerable<object[]> ZoneTables() => new[]
        {
            new object[] { PileTables.Longitudinal },
            new object[] { PileTables.Spiral },
            new object[] { PileTables.Rings },
        };

        [Theory]
        [MemberData(nameof(ZoneTables))]
        public void A_zones_From_and_To_are_the_readings_own(string table)
        {
            TableSchema schema = RebarXTables.Find(table);
            TableSnapshot read = Sheet.Read(schema, Mixed);
            IReadOnlyList<PileZoneRow> zones = Zones(PileInput.Read(Example.Workbook(read)).Project, table);

            IReadOnlyList<DerivedColumn> derived = RebarXDerived.ZoneSpans(schema);
            Assert.Equal(new[] { PileTables.From, PileTables.To }, derived.Select(d => d.Header));
            Assert.All(derived, d => Assert.Equal(RebarXTables.HeaderOf(table, RebarXTables.Length), d.After));

            IReadOnlyList<TableEditorRow> rows = Rows(schema, read);
            IReadOnlyList<CellValue> from = derived[0].Values(rows), to = derived[1].Values(rows);
            for (int i = 0; i < Mixed.Length; i++)
            {
                PileZoneRow zone = zones.Single(z => z.Row == i);
                Assert.Equal(Shown(zone.From), from[i]);
                Assert.Equal(Shown(zone.To), to[i]);
            }
            // The chain the reading works out, so the pin is not two empty lists agreeing.
            if (table == PileTables.Longitudinal)
            {
                Assert.Equal(new[] { 6000.0, 10000, 0, 0, 10000, 18000 }, from.Select(v => v.Number));
                Assert.Equal(CellValue.Empty, to[5]);
            }
        }

        [Fact]
        public void Only_a_zone_table_has_a_From_and_a_To()
        {
            Assert.Throws<ArgumentException>(() => RebarXDerived.ZoneSpans(RebarXTables.Piles));
        }

        [Fact]
        public void A_blank_Cover_shows_Settings_cover_and_a_blank_Pile_count_the_types_piles()
        {
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1"), Sheet.Row("A2", " p1 "), Sheet.Row("A3", "P2"), Sheet.Row("A4", null));
            TableSchema types = RebarXTables.PileTypes;
            TableSnapshot read = Sheet.Read(types, Sheet.Row("P1", 1200), Sheet.Row("P2", 900), Sheet.Row("P9", 600), Sheet.Row(null, 600));
            IReadOnlyList<TableEditorRow> rows = Rows(types, read);

            IReadOnlyList<BlankFallback> fallbacks = RebarXDerived.TypeFallbacks(Example.Settings(), piles);
            BlankFallback cover = fallbacks.Single(f => f.Header == RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover));
            BlankFallback count = fallbacks.Single(f => f.Header == RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount));

            Assert.All(rows, row => Assert.Equal(CellValue.FromNumber(75), cover.Value(row)));
            // Marks match as the core matches them: trimmed, ignoring case; a type Piles does not name shows nothing.
            Assert.Equal(new[] { CellValue.FromNumber(2), CellValue.FromNumber(1), CellValue.Empty, CellValue.Empty },
                         rows.Select(count.Value));
            // The same counts the reading gives each type with a blank Pile count.
            PileProject project = PileInput.Read(Example.Workbook(read, piles)).Project;
            Assert.Equal(2, project.Piles.Count(p => PileMarks.Comparer.Equals(PileMarks.Normalize(p.Type), "P1")));
        }

        [Fact]
        public void Without_Settings_or_Piles_the_blanks_show_nothing()
        {
            IReadOnlyList<TableEditorRow> rows = Rows(RebarXTables.PileTypes, Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200)));
            IReadOnlyList<BlankFallback> none = RebarXDerived.TypeFallbacks(null, null);
            Assert.All(none, f => Assert.Equal(CellValue.Empty, f.Value(rows[0])));

            // A Settings row with a blank Cover gives no cover to show.
            object[] blankCover = Example.SettingsRow().ToArray();
            blankCover[RebarXTables.Settings.Columns.ToList().FindIndex(c => c.Header == RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover))] = null;
            BlankFallback cover = RebarXDerived.TypeFallbacks(Example.Settings(blankCover), null)
                                               .Single(f => f.Header == RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover));
            Assert.Equal(CellValue.Empty, cover.Value(rows[0]));
        }

        private static IReadOnlyList<PileZoneRow> Zones(PileProject project, string table)
        {
            if (table == PileTables.Longitudinal) return project.Longitudinal;
            if (table == PileTables.Spiral) return project.Spiral;
            return project.Rings;
        }

        private static CellValue Shown(double value) => double.IsNaN(value) ? CellValue.Empty : CellValue.FromNumber(value);

        // The rows as a window's grid holds them, bound to the read.
        private static IReadOnlyList<TableEditorRow> Rows(TableSchema schema, TableSnapshot read)
        {
            var editor = new TableEditor(schema, TableEditorColours.For(WindowTheme.Contrast()));
            editor.Bind(read);
            return editor.EditorRows;
        }
    }
}
