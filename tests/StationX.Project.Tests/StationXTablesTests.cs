using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.stationx.core;
using mbi.stationx.project;
using Xunit;

namespace StationX.Project.Tests
{
    /// <summary>
    /// StationX's three project tables, and how they stay aligned with the core's layout until the layout leaves the
    /// core.
    /// </summary>
    public class StationXTablesTests
    {
        private static readonly LayoutTable CoreProject = StationXLayout.Tables(1)[0];
        private static readonly LayoutTable CoreAlignment = StationXLayout.Tables(1)[1];

        [Fact]
        public void All_holds_the_three_tables_in_order_and_is_read_only()
        {
            IReadOnlyList<TableSchema> all = StationXTables.All;

            Assert.Equal(new[] { StationXTables.Settings, StationXTables.Alignments, StationXTables.AlignmentElements }, all);
            Assert.Throws<NotSupportedException>(() => ((IList<TableSchema>)all).Add(StationXTables.Settings));
        }

        [Fact]
        public void Each_table_has_its_id_name_sheet_title_and_key()
        {
            AssertTable(StationXTables.Settings, "Settings", "StationX_Settings", "StationX Settings", "StationX Settings",
                "The project's settings, in one row, for all its alignments.", Array.Empty<string>());
            AssertTable(StationXTables.Alignments, "Alignments", "StationX_Alignments", "StationX Alignments", "StationX Alignments",
                "One row for each alignment, such as the main road or a ramp, and where it starts. Lengths in metres; the azimuth in decimal degrees, clockwise from north.",
                new[] { "Name" });
            AssertTable(StationXTables.AlignmentElements, "AlignmentElements", "StationX_AlignmentElements", "StationX Alignment elements", "StationX Alignment elements",
                "The horizontal elements of each alignment, in order of No. Lengths and radii in metres; a blank radius is infinite.",
                new[] { "Alignment", "No." });
        }

        [Fact]
        public void Settings_columns_match_the_first_three_settings_of_the_core_layout()
        {
            LayoutSetting[] expected = CoreProject.Settings.Take(3).ToArray();
            IReadOnlyList<ColumnSpec> actual = StationXTables.Settings.Columns;

            Assert.Equal(expected.Length, actual.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                LayoutSetting setting = expected[i];
                ColumnSpec column = actual[i];
                Assert.Equal(
                    (setting.Name, AsColumnType(setting.Type), setting.Unit, setting.Required, setting.Format),
                    (column.Header, column.Type, column.Unit, column.Required, column.NumberFormat));
            }
        }

        [Fact]
        public void Alignments_start_columns_match_the_core_layout_settings()
        {
            string[] names = { "Alignment start station", "Alignment start E", "Alignment start N", "Alignment start azimuth" };
            LayoutSetting[] expected = names.Select(name => CoreProject.Settings.Single(s => s.Name == name)).ToArray();
            ColumnSpec[] actual = StationXTables.Alignments.Columns.Skip(1).ToArray();

            Assert.Equal(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                LayoutSetting setting = expected[i];
                ColumnSpec column = actual[i];
                Assert.Equal(
                    (WithoutAlignmentPrefix(setting.Name), AsColumnType(setting.Type), setting.Unit, setting.Required, setting.Format),
                    (column.Header, column.Type, column.Unit, column.Required, column.NumberFormat));
            }
        }

        [Fact]
        public void AlignmentElements_columns_after_Alignment_match_the_core_alignment_table()
        {
            IReadOnlyList<LayoutColumn> expected = CoreAlignment.Columns;
            ColumnSpec[] actual = StationXTables.AlignmentElements.Columns.Skip(1).ToArray();

            Assert.Equal(expected.Count, actual.Length);
            for (int i = 0; i < expected.Count; i++)
            {
                LayoutColumn layout = expected[i];
                ColumnSpec column = actual[i];
                Assert.Equal(
                    (layout.Header, AsColumnType(layout.Type), layout.Unit, layout.Required, layout.Format),
                    (column.Header, column.Type, column.Unit, column.Required, column.NumberFormat));
                Assert.Equal(layout.Choices, column.Choices);
            }
        }

        [Fact]
        public void Name_and_Alignment_are_required_text_columns_without_unit_choices_or_number_format()
        {
            ColumnSpec[] columns =
            {
                StationXTables.Alignments.FindColumn("Name"),
                StationXTables.AlignmentElements.FindColumn("Alignment"),
            };

            Assert.All(columns, column =>
            {
                Assert.NotNull(column);
                Assert.Equal(ColumnType.Text, column.Type);
                Assert.True(column.Required);
                Assert.Null(column.Unit);
                Assert.Empty(column.Choices);
                Assert.Null(column.NumberFormat);
            });
        }

        [Fact]
        public void Every_text_column_keeps_what_is_typed_and_no_other_column_does()
        {
            ColumnSpec[] all = StationXTables.All.SelectMany(table => table.Columns).ToArray();

            Assert.Contains(all, column => column.Type == ColumnType.Text);
            Assert.Contains(all, column => column.Type != ColumnType.Text);
            Assert.All(all, column => Assert.Equal(column.Type == ColumnType.Text, column.KeepsTyped));
        }

        [Fact]
        public void StartingSettingsRow_holds_only_the_core_matching_tolerance_default()
        {
            LayoutSetting tolerance = CoreProject.Settings.Single(s => s.Name == "Matching tolerance");
            Assert.True(tolerance.DefaultValue.HasValue);

            IReadOnlyDictionary<string, CellValue> row = StationXTables.StartingSettingsRow();
            KeyValuePair<string, CellValue> only = Assert.Single(row);

            Assert.Equal("Matching tolerance", only.Key);
            Assert.Equal(CellKind.Number, only.Value.Kind);
            Assert.Equal(tolerance.DefaultValue.Value, only.Value.Number);
        }

        [Fact]
        public void ProjectFormat_accepts_the_tables()
        {
            var format = new ProjectFormat("StationX", 1, StationXTables.All);

            Assert.Equal("StationX", format.Product);
            Assert.Equal(1, format.Version);
            Assert.Equal(StationXTables.All, format.Tables);
        }

        private static void AssertTable(TableSchema table, string id, string name, string sheet, string title,
                                        string description, string[] key)
        {
            Assert.Equal(id, table.TableId);
            Assert.Equal(name, table.DefaultName);
            Assert.Equal(sheet, table.Layout.SheetName);
            Assert.Equal(title, table.Layout.Title);
            Assert.Equal(description, table.Layout.Description);
            Assert.Equal(key, table.KeyHeaders);
        }

        private static ColumnType AsColumnType(LayoutColumnType type)
        {
            switch (type)
            {
                case LayoutColumnType.Text: return ColumnType.Text;
                case LayoutColumnType.Number: return ColumnType.Number;
                case LayoutColumnType.Integer: return ColumnType.Integer;
                case LayoutColumnType.Choice: return ColumnType.Choice;
                default: throw new ArgumentOutOfRangeException(nameof(type), type, "Unexpected layout column type.");
            }
        }

        private static string WithoutAlignmentPrefix(string settingName)
        {
            const string prefix = "Alignment ";
            Assert.StartsWith(prefix, settingName, StringComparison.Ordinal);
            string rest = settingName.Substring(prefix.Length);
            return char.ToUpperInvariant(rest[0]) + rest.Substring(1);
        }
    }
}
