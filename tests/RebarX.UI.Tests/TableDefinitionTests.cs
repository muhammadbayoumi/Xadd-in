using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The six input tables as the owner chose them on the input tables' page, 2026-12-10, whose four answers the record
    /// quotes word for word (#310 issuecomment-7584260191): the names and keys, with the zone tables keyed by Type and
    /// From (answer 4); word headers, with the units in the description line (answer 2); the options as a list of words
    /// (answer 3); and creation writing the Settings row with its laps blank (answer 1). The header words and the
    /// description lines are the page's, which the design study settles before publishing (#310, answer 4).
    /// </summary>
    public class TableDefinitionTests
    {
        [Fact]
        public void The_six_tables_have_the_owners_names_sheets_and_keys()
        {
            string[] expected =
            {
                "Settings | RebarX_Settings | RebarX Settings | ",
                "PileTypes | RebarX_PileTypes | RebarX Pile types | Type",
                "LongitudinalZones | RebarX_LongitudinalZones | RebarX Longitudinal zones | Type, From",
                "SpiralZones | RebarX_SpiralZones | RebarX Spiral zones | Type, From",
                "RingZones | RebarX_RingZones | RebarX Ring zones | Type, From",
                "Piles | RebarX_Piles | RebarX Piles | Pile",
            };

            Assert.Equal(expected, RebarXTables.All.Select(t => t.TableId + " | " + t.DefaultName + " | " + t.Layout.SheetName + " | "
                                                                + string.Join(", ", t.KeyHeaders)));
        }

        [Fact]
        public void Each_sheet_name_keeps_the_designs_limit_and_is_its_title()
        {
            foreach (TableSchema table in RebarXTables.All)
            {
                // STATIONX-DESIGN.md 4.2.4 holds a module's sheet names to 26 characters, under Excel's 31.
                Assert.True(table.Layout.SheetName.Length <= 26, table.Layout.SheetName);
                Assert.Equal(table.Layout.SheetName, table.Layout.Title);
            }
        }

        [Fact]
        public void Each_column_has_the_owners_header_kind_unit_and_choices()
        {
            var expected = new Dictionary<string, string[]>
            {
                [PileTables.Settings] = new[]
                {
                    "Stock length | Number | required | mm",
                    "Longitudinal lap | Number | required | Ø",
                    "Spiral lap | Number | required | Ø",
                    "Ring lap | Number | required | Ø",
                    "Minimum clear spacing | Number | required | mm",
                    "Size change lap bar | Choice | optional |  | Larger; Smaller",
                    "Size change lap position | Choice | optional |  | Upper bars run down; Lower bars run up",
                    "Added bars start | Choice | optional |  | One lap above; At zone top",
                    "Lap clear spacing | Choice | optional |  | Pair as one bar; Each bar alone",
                    "Ring distribution | Choice | optional |  | From top with bottom ring; Even with both ends; From top",
                    "Spiral end turns | Choice | optional |  | One and a half; None",
                },
                [PileTables.Types] = new[]
                {
                    "Type | Text | required | ",
                    "Diameter | Number | required | mm",
                    "Cover | Number | required | mm",
                    "Cage length | Number | required | mm",
                    "Pile count | Number | required | ",
                },
                [PileTables.Longitudinal] = new[]
                {
                    "Type | Text | required | ", "From | Number | required | mm", "To | Number | required | mm",
                    "Count | Number | required | ", "Bar | Number | required | mm",
                },
                [PileTables.Spiral] = new[]
                {
                    "Type | Text | required | ", "From | Number | required | mm", "To | Number | required | mm",
                    "Bar | Number | required | mm", "Pitch | Number | required | mm",
                },
                [PileTables.Rings] = new[]
                {
                    "Type | Text | required | ", "From | Number | required | mm", "To | Number | required | mm",
                    "Bar | Number | required | mm", "Spacing | Number | required | mm",
                },
                [PileTables.Piles] = new[]
                {
                    "Pile | Text | required | ", "Type | Text | required | ", "Easting | Number | optional | m",
                    "Northing | Number | optional | m", "Cut-off | Number | optional | m", "Toe | Number | optional | m",
                },
            };

            foreach (TableSchema table in RebarXTables.All)
            {
                Assert.Equal(expected[table.TableId], table.Columns.Select(Describe));

                // The platform writes no unit into the sheet and the owner chose none in the headers, so the units
                // sentence carries them; and no number format is set before the design study.
                Assert.All(table.Columns, c => Assert.Null(c.NumberFormat));
                Assert.All(table.Columns, c => Assert.Null(c.Check));
            }
        }

        [Fact]
        public void Each_description_line_ends_with_its_tables_units()
        {
            string[] expected =
            {
                "The project's numbers: one row. Units: millimetres; laps in bar diameters (Ø).",
                "One row for each pile type. Its Type starts every bar mark, such as P1-04. Units: millimetres.",
                "Each zone of a type's longitudinal bars, from From to To, measured down from the top of the cage. Units: millimetres.",
                "Each zone of a type's spiral, from From to To, measured down from the top of the cage. Units: millimetres.",
                "Each zone of a type's rings, from From to To, measured down from the top of the cage. Units: millimetres.",
                "One row for each pile, for the shop drawing. The schedule counts each type's Pile count. Units: metres.",
            };

            Assert.Equal(expected, RebarXTables.All.Select(t => t.Layout.Description));
        }

        /// <summary>
        /// Done item 2 of #310: the tables' names and columns come from the core's, so a test fails if they drift. Every
        /// table is one of the core's, every column carries the core's name of it, and every name the core gives a
        /// column is in a table.
        /// </summary>
        [Fact]
        public void Every_table_and_column_is_named_from_the_cores_names()
        {
            string[] tables = { PileTables.Settings, PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles };
            Assert.Equal(tables, RebarXTables.All.Select(t => t.TableId));

            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (TableSchema table in RebarXTables.All)
            {
                IReadOnlyList<string> core = RebarXTables.CoreColumns(table.TableId);
                Assert.Equal(table.Columns.Select(c => c.Header), core.Select(column => RebarXTables.HeaderOf(table.TableId, column)));
                Assert.Equal(table.KeyHeaders.Count, table.KeyHeaders.Distinct().Count());
                used.UnionWith(core);
            }

            var coreColumns = typeof(PileTables).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .Select(f => (string)f.GetRawConstantValue())
                .Except(tables)
                .OrderBy(n => n, StringComparer.Ordinal);
            Assert.Equal(coreColumns, used.OrderBy(n => n, StringComparer.Ordinal));
        }

        [Fact]
        public void A_header_is_found_from_the_cores_names_and_nothing_else()
        {
            Assert.Equal("Cage length", RebarXTables.HeaderOf(PileTables.Types, PileTables.CageLength));
            Assert.Equal("Longitudinal lap", RebarXTables.HeaderOf(PileTables.Settings, PileTables.LapLongitudinal));
            Assert.Equal("Easting", RebarXTables.HeaderOf(PileTables.Piles, PileTables.X));

            // A column of another table, a header's words and a table of nobody's are the caller's mistake.
            Assert.Throws<KeyNotFoundException>(() => RebarXTables.HeaderOf(PileTables.Types, PileTables.Pitch));
            Assert.Throws<KeyNotFoundException>(() => RebarXTables.HeaderOf(PileTables.Types, "Cage length"));
            Assert.Throws<KeyNotFoundException>(() => RebarXTables.HeaderOf("Types", PileTables.Type));
            Assert.Throws<KeyNotFoundException>(() => RebarXTables.CoreColumns("Types"));
            Assert.Null(RebarXTables.Find("Types"));
            Assert.Same(RebarXTables.PileTypes, RebarXTables.Find(PileTables.Types));
        }

        /// <summary>
        /// Each option offers one choice for each of the core's numbers of it, 0 first, so the first choice is the default
        /// (#231 issuecomment-7517656844 and issuecomment-7550283817). Which word reads as which number is the reader's
        /// test (InputReadingTests).
        /// </summary>
        [Fact]
        public void Each_option_offers_one_choice_for_each_of_the_cores_numbers()
        {
            foreach (KeyValuePair<string, Type> option in Options.All)
            {
                ColumnSpec column = RebarXTables.Settings.FindColumn(RebarXTables.HeaderOf(PileTables.Settings, option.Key));
                IEnumerable<int> numbers = Enum.GetValues(option.Value).Cast<object>().Select(Convert.ToInt32);
                Assert.Equal(Enumerable.Range(0, column.Choices.Count), numbers);
            }
        }

        [Fact]
        public void Creation_writes_the_settings_row_with_its_laps_blank()
        {
            IReadOnlyDictionary<string, CellValue> row = RebarXTables.StartingSettingsRow();

            // Looked up by header in the table's column order: a dictionary promises no order of its own.
            Assert.Equal(RebarXTables.Settings.Columns.Count, row.Count);
            Assert.Equal(new[]
            {
                CellValue.FromNumber(PileSettings.DefaultStockLength), CellValue.Empty, CellValue.Empty, CellValue.Empty,
                CellValue.FromNumber(PileSettings.DefaultMinClearSpacing), CellValue.FromText("Larger"), CellValue.FromText("Upper bars run down"),
                CellValue.FromText("One lap above"), CellValue.FromText("Pair as one bar"), CellValue.FromText("From top with bottom ring"),
                CellValue.FromText("One and a half"),
            }, RebarXTables.Settings.Columns.Select(c => row[c.Header]));
            Assert.Equal(12000, PileSettings.DefaultStockLength);
            Assert.Equal(100, PileSettings.DefaultMinClearSpacing);
        }

        /// <summary>
        /// The owner's answer 1: the laps are required, so the read that ends the creation reports each blank lap until the
        /// engineer types it, and nothing else.
        /// </summary>
        [Fact]
        public void The_read_after_creation_reports_the_three_blank_laps_and_nothing_else()
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            TableSnapshot read = Sheet.Read(RebarXTables.Settings, RebarXTables.Settings.Columns.Select(c => Value2(start[c.Header])).ToArray());

            Assert.Equal(new[] { "value.missing Longitudinal lap 5", "value.missing Spiral lap 5", "value.missing Ring lap 5" },
                         read.Problems.Select(p => p.RuleId + " " + p.Header + " " + p.SheetRow));
        }

        private static string Describe(ColumnSpec column)
        {
            string line = column.Header + " | " + column.Type + " | " + (column.Required ? "required" : "optional") + " | " + column.Unit;
            return column.Choices.Count == 0 ? line : line + " | " + string.Join("; ", column.Choices);
        }

        /// <summary>A cell as Excel's Value2 gives it back after the value was written.</summary>
        private static object Value2(CellValue cell)
        {
            switch (cell.Kind)
            {
                case CellKind.Number: return cell.Number;
                case CellKind.Text: return cell.Text;
                case CellKind.Boolean: return cell.Boolean;
                default: return null;
            }
        }
    }
}
