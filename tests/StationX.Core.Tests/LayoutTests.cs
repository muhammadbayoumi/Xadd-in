using System;
using System.Collections.Generic;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// A table on its way into the core (design 4.4.4): what a <see cref="InputTable"/> keeps and refuses, and the copy
    /// it makes of what it was given.
    /// </summary>
    public class InputTableTests
    {
        private static readonly string[] Headers = { "No.", "Length" };

        /// <summary>Two rows as Value2 gives them: a number and a number, then text and an empty cell.</summary>
        private static object[,] TwoRows()
        {
            return new object[,] { { 1.0, 25.5 }, { "2", null } };
        }

        /// <summary>
        /// What the table is told about formulas, and whether it then says a cell holds one: nothing; that no cell of
        /// the 2 by 2 body holds one; and that the cell at [1, 0] does.
        /// </summary>
        public static IEnumerable<object[]> FormulaMarks =>
            new[]
            {
                new object[] { null, false },
                new object[] { new bool[2, 2], false },
                new object[] { Marked(1, 0), true },
            };

        [Theory]
        [MemberData(nameof(FormulaMarks))]
        public void An_input_table_keeps_what_it_was_given(bool[,] formulas, bool hasFormulas)
        {
            var table = new InputTable(StationXLayout.AlignmentTable, Headers, TwoRows(), formulas);

            Assert.Equal(StationXLayout.AlignmentTable, table.Name);
            Assert.Equal(Headers, table.Headers);
            Assert.Equal(2, table.RowCount);
            Assert.Equal(25.5, Assert.IsType<double>(table.Cell(0, 1)));
            Assert.Equal("2", Assert.IsType<string>(table.Cell(1, 0)));
            Assert.Null(table.Cell(1, 1));
            Assert.Equal(hasFormulas, table.HasFormulas);
            // Every cell is asked, and each answers as the table was told it; told of none, each says no.
            AssertFormulas(table, formulas ?? new bool[2, 2]);
        }

        [Fact]
        public void An_input_table_copies_its_body()
        {
            object[,] body = TwoRows();
            var table = new InputTable(StationXLayout.AlignmentTable, Headers, body, null);

            body[0, 1] = 99.0;
            body[1, 0] = "changed";

            Assert.Equal(25.5, table.Cell(0, 1));
            Assert.Equal("2", table.Cell(1, 0));
        }

        [Fact]
        public void An_input_table_copies_its_formulas()
        {
            bool[,] formulas = Marked(1, 0);
            var table = new InputTable(StationXLayout.AlignmentTable, Headers, TwoRows(), formulas);

            formulas[1, 0] = false;
            formulas[0, 1] = true;

            // The table keeps the one formula it was given, where it was given it.
            Assert.True(table.HasFormulas);
            AssertFormulas(table, Marked(1, 0));
        }

        [Fact]
        public void An_input_table_keeps_its_own_copy_of_the_headers()
        {
            var headers = new List<string> { "No.", "Length" };
            var table = new InputTable(StationXLayout.AlignmentTable, headers, new object[0, 2], null);

            headers[0] = "Station";

            Assert.Equal(new[] { "No.", "Length" }, table.Headers);
        }

        [Fact]
        public void An_input_table_with_no_rows()
        {
            var table = new InputTable(StationXLayout.AlignmentTable, Headers, new object[0, 2], null);

            Assert.Equal(0, table.RowCount);
            Assert.Throws<ArgumentOutOfRangeException>(() => table.Cell(0, 0));
        }

        [Theory]
        [InlineData(3)]                      // a body wider than the headers
        [InlineData(1)]                      // a body narrower than the headers
        public void An_input_table_refuses_a_mismatched_body(int columns)
        {
            Assert.Throws<ArgumentException>(
                () => new InputTable(StationXLayout.AlignmentTable, Headers, new object[1, columns], null));
        }

        [Theory]
        [InlineData(1, 1)]                   // as Value2 gives a range
        [InlineData(1, 0)]                   // only the rows are counted from 1
        [InlineData(0, 1)]                   // only the columns are counted from 1
        [InlineData(-1, -1)]                 // and from below 0
        public void An_input_table_refuses_a_body_not_counted_from_zero(int firstRow, int firstColumn)
        {
            var lengths = new[] { 2, 2 };
            var lowerBounds = new[] { firstRow, firstColumn };
            object[,] body = (object[,])Array.CreateInstance(typeof(object), lengths, lowerBounds);

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => new InputTable(StationXLayout.AlignmentTable, Headers, body, null));

            Assert.Equal("body", error.ParamName);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void An_input_table_refuses_a_number_that_is_not_finite(double number)
        {
            // Excel gives none (#3056). The last cell of the body holds it, so every cell is looked at.
            object[,] body = TwoRows();
            body[1, 1] = number;

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => new InputTable(StationXLayout.AlignmentTable, Headers, body, null));

            Assert.Equal("body", error.ParamName);
        }

        [Theory]
        [InlineData(3, 2, 0, 0)]            // another number of rows than the body
        [InlineData(2, 3, 0, 0)]            // another number of columns than the body
        [InlineData(2, 2, 1, 1)]            // counted from 1, as Value2 gives a range
        [InlineData(2, 2, 1, 0)]            // only the rows are counted from 1
        [InlineData(2, 2, 0, 1)]            // only the columns are counted from 1
        public void An_input_table_refuses_formulas_that_do_not_match_the_body(int rows, int columns, int firstRow,
                                                                              int firstColumn)
        {
            bool[,] formulas = (bool[,])Array.CreateInstance(typeof(bool), new[] { rows, columns },
                                                              new[] { firstRow, firstColumn });

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => new InputTable(StationXLayout.AlignmentTable, Headers, TwoRows(), formulas));

            Assert.Equal("formulas", error.ParamName);
        }

        [Fact]
        public void An_input_table_refuses_a_body_of_another_width_before_it_looks_at_the_formulas()
        {
            // Both are wrong: the body has three columns for two headers, and the formulas two for the body's three.
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => new InputTable(StationXLayout.AlignmentTable, Headers, new object[1, 3], new bool[1, 2]));

            Assert.Equal("body", error.ParamName);
        }

        [Theory]
        [InlineData(null, true, true)]       // a null name
        [InlineData("", true, true)]         // an empty name
        [InlineData("Table1", false, true)]  // null headers
        [InlineData("Table1", true, false)]  // a null body
        public void An_input_table_refuses_a_null_or_empty_name_and_null_headers_or_body(string name, bool withHeaders,
                                                                                         bool withBody)
        {
            string[] headers = withHeaders ? Headers : null;
            object[,] body = withBody ? TwoRows() : null;

            Assert.Throws<ArgumentException>(() => new InputTable(name, headers, body, null));
        }

        [Theory]
        [InlineData(2, 0)]
        [InlineData(0, 2)]
        [InlineData(-1, 0)]
        [InlineData(0, -1)]
        public void An_input_table_cell_outside_the_body_is_refused(int row, int column)
        {
            var table = new InputTable(StationXLayout.AlignmentTable, Headers, TwoRows(), null);

            Assert.Throws<ArgumentOutOfRangeException>(() => table.Cell(row, column));
        }

        [Theory]
        [InlineData(2, 0, false)]
        [InlineData(0, 2, false)]
        [InlineData(-1, 0, false)]
        [InlineData(0, -1, false)]
        [InlineData(2, 0, true)]
        [InlineData(0, 2, true)]
        [InlineData(-1, 0, true)]
        [InlineData(0, -1, true)]
        public void IsFormula_outside_the_body_is_refused_as_Cell_refuses_it(int row, int column, bool marked)
        {
            bool[,] formulas = marked ? Marked(1, 0) : null;
            var table = new InputTable(StationXLayout.AlignmentTable, Headers, TwoRows(), formulas);

            ArgumentOutOfRangeException ofCell = Assert.Throws<ArgumentOutOfRangeException>(
                () => table.Cell(row, column));
            ArgumentOutOfRangeException ofFormula = Assert.Throws<ArgumentOutOfRangeException>(
                () => table.IsFormula(row, column));

            // The same refusal: of the row, or of the column.
            Assert.Equal(ofCell.ParamName, ofFormula.ParamName);
        }

        [Fact]
        public void A_null_header_is_empty()
        {
            var table = new InputTable(StationXLayout.AlignmentTable, new[] { null, "Length" }, new object[0, 2], null);

            Assert.Equal(new[] { "", "Length" }, table.Headers);
        }

        /// <summary>What marks the cell of the 2 by 2 body at this place, and no other, as a formula.</summary>
        private static bool[,] Marked(int row, int column)
        {
            var formulas = new bool[2, 2];
            formulas[row, column] = true;
            return formulas;
        }

        /// <summary>
        /// That the table says of each cell of the 2 by 2 body whether it holds a formula, as given.
        /// </summary>
        private static void AssertFormulas(InputTable table, bool[,] formulas)
        {
            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 2; column++)
                {
                    Assert.True(formulas[row, column] == table.IsFormula(row, column),
                                "The cell at [" + row + ", " + column + "] was marked " + formulas[row, column] + ".");
                }
            }
        }
    }

    /// <summary>
    /// The layout in code, version 1 (design 4.2.2 and 4.2.6): T1, the project's settings with the alignment's start,
    /// and T2, the alignment's horizontal elements. By the owner's word on names (#126), the tables say "Alignment".
    /// </summary>
    public class LayoutTests
    {
        private static readonly LayoutTable T1 = StationXLayout.Tables(1)[0];
        private static readonly LayoutTable T2 = StationXLayout.Tables(1)[1];

        [Fact]
        public void Version_1_has_the_project_and_the_alignment()
        {
            IReadOnlyList<LayoutTable> tables = StationXLayout.Tables(1);

            Assert.Equal(1, StationXLayout.CurrentVersion);
            Assert.Equal(2, tables.Count);
            Assert.Equal(StationXLayout.ProjectTable, tables[0].Name);
            Assert.Equal(StationXLayout.AlignmentTable, tables[1].Name);
            Assert.Same(tables[0], StationXLayout.Tables(1)[0]);
            Assert.Same(tables[1], StationXLayout.Tables(1)[1]);
            // The list is read-only, so nothing reaches the layout through it.
            Assert.Throws<NotSupportedException>(() => ((IList<LayoutTable>)tables).Add(tables[0]));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        [InlineData(-1)]
        public void Only_version_1_exists(int version)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StationXLayout.Tables(version));
        }

        [Fact]
        public void The_project_table()
        {
            Assert.Equal(StationXLayout.ProjectTable, T1.Name);
            Assert.Equal("StationX Project", T1.Title);
            Assert.Equal("The project's settings and the alignment's start. Lengths in metres; the azimuth in decimal degrees, clockwise from north.", T1.Description);
            Assert.Equal(new[] { "Setting" }, T1.Key);

            Assert.Equal(3, T1.Columns.Count);
            AssertColumn(T1.Columns[0], "Setting", LayoutColumnType.Text, null, true, null, null, true);
            AssertColumn(T1.Columns[1], "Value", LayoutColumnType.BySetting, null, false, null, null, true);
            AssertColumn(T1.Columns[2], "Unit", LayoutColumnType.Text, null, false, null, null, false);

            Assert.Equal(9, T1.Settings.Count);
            AssertSetting(T1.Settings[0], "Project name", LayoutColumnType.Text, null, false, null, null, false);
            AssertSetting(T1.Settings[1], "Coordinate system", LayoutColumnType.Text, null, false, null, null, false);
            AssertSetting(T1.Settings[2], "Matching tolerance", LayoutColumnType.Number, "m", false, 0.030, "0.000", false);
            AssertSetting(T1.Settings[3], "Alignment name", LayoutColumnType.Text, null, false, null, null, false);
            AssertSetting(T1.Settings[4], "Alignment start station", LayoutColumnType.Number, "m", true, null, "0.000", false);
            AssertSetting(T1.Settings[5], "Alignment start E", LayoutColumnType.Number, "m", true, null, "0.000", false);
            AssertSetting(T1.Settings[6], "Alignment start N", LayoutColumnType.Number, "m", true, null, "0.000", false);
            AssertSetting(T1.Settings[7], "Alignment start azimuth", LayoutColumnType.Number, "°", true, null, "0.000000", false);
            AssertSetting(T1.Settings[8], "Table layout version", LayoutColumnType.Integer, null, true, null, "0", true);
        }

        [Fact]
        public void The_alignment_table()
        {
            Assert.Equal(StationXLayout.AlignmentTable, T2.Name);
            Assert.Equal("StationX Alignment", T2.Title);
            Assert.Equal("The alignment's horizontal elements, in order of No. Lengths and radii in metres; a blank radius is infinite.", T2.Description);
            Assert.Equal(new[] { "No." }, T2.Key);

            Assert.Equal(6, T2.Columns.Count);
            AssertColumn(T2.Columns[0], "No.", LayoutColumnType.Number, null, true, null, "0.###", true);
            AssertColumn(T2.Columns[1], "Type", LayoutColumnType.Choice, null, true, new[] { "Straight", "Arc", "Clothoid" }, null, true);
            AssertColumn(T2.Columns[2], "Length", LayoutColumnType.Number, "m", true, null, "0.000", true);
            AssertColumn(T2.Columns[3], "Start radius", LayoutColumnType.Number, "m", false, null, "0.000", true);
            AssertColumn(T2.Columns[4], "End radius", LayoutColumnType.Number, "m", false, null, "0.000", true);
            AssertColumn(T2.Columns[5], "Turn", LayoutColumnType.Choice, null, false, new[] { "Left", "Right" }, null, true);

            Assert.Empty(T2.Settings);
        }

        [Fact]
        public void Column_finds_by_header()
        {
            Assert.Same(T2.Columns[2], T2.Column("Length"));
            Assert.Null(T2.Column("length"));
            Assert.Null(T2.Column("Width"));
            Assert.Null(T2.Column(null));
        }

        [Fact]
        public void A_choice_column_needs_choices()
        {
            Assert.Throws<ArgumentException>(() => new LayoutColumn("Type", LayoutColumnType.Choice, null, true, null, null, true));
            Assert.Throws<ArgumentException>(() => new LayoutColumn("Type", LayoutColumnType.Choice, null, true, new string[0], null, true));
        }

        [Theory]
        [InlineData(LayoutColumnType.Text)]
        [InlineData(LayoutColumnType.Number)]
        [InlineData(LayoutColumnType.Integer)]
        [InlineData(LayoutColumnType.BySetting)]
        public void Only_a_choice_column_has_choices(LayoutColumnType type)
        {
            Assert.Throws<ArgumentException>(() => new LayoutColumn("Column1", type, null, true, new[] { "1" }, null, true));
        }

        [Fact]
        public void A_table_refuses_a_key_that_is_not_a_column()
        {
            Assert.Throws<ArgumentException>(() => LayoutOf(key: new[] { "Width" }));
            // Headers are compared ordinally, so a key is spelled as its column is.
            Assert.Throws<ArgumentException>(() => LayoutOf(key: new[] { "no." }));
        }

        [Fact]
        public void A_table_refuses_a_repeated_header()
        {
            Assert.Throws<ArgumentException>(() => LayoutOf(columns: new[] { NumberColumn("No."), NumberColumn("No.") }));
        }

        [Fact]
        public void A_table_refuses_a_null_setting()
        {
            LayoutSetting[] settings = { TextSetting("A"), null };
            ArgumentException error = Assert.Throws<ArgumentException>(() => SettingsLayoutOf(settings));

            Assert.Equal("settings", error.ParamName);
        }

        [Fact]
        public void A_table_refuses_settings_without_a_by_setting_column()
        {
            // LayoutOf has one column, No., of type Number.
            LayoutSetting[] settings = { TextSetting("A") };
            ArgumentException error = Assert.Throws<ArgumentException>(() => LayoutOf(settings: settings));

            Assert.Equal("settings", error.ParamName);
            // No settings at all is not a setting: an empty list is a table with none.
            Assert.Empty(LayoutOf(settings: new LayoutSetting[0]).Settings);
        }

        [Fact]
        public void A_table_refuses_two_settings_with_one_name()
        {
            LayoutSetting[] settings = { TextSetting("A"), TextSetting("A") };
            ArgumentException error = Assert.Throws<ArgumentException>(() => SettingsLayoutOf(settings));

            Assert.Equal("settings", error.ParamName);
            // Names are compared ordinally, as two headers are, so these are two settings.
            LayoutSetting[] spelledAnotherWay = { TextSetting("Alignment name"), TextSetting("alignment name") };
            Assert.Equal(2, SettingsLayoutOf(spelledAnotherWay).Settings.Count);
        }

        [Theory]
        [InlineData(LayoutColumnType.Choice)]
        [InlineData(LayoutColumnType.BySetting)]
        public void A_setting_is_text_or_a_number(LayoutColumnType type)
        {
            Assert.Throws<ArgumentException>(() => new LayoutSetting("A setting", type, null, false, null, null, false));
        }

        [Fact]
        public void Programming_errors_throw()
        {
            Assert.Throws<ArgumentException>(() => new LayoutColumn(null, LayoutColumnType.Text, null, true, null, null, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => new LayoutColumn("Column1", (LayoutColumnType)99, null, true, null, null, true));
            Assert.Throws<ArgumentException>(() => new LayoutSetting("", LayoutColumnType.Text, null, false, null, null, false));
            Assert.Throws<ArgumentException>(() => new LayoutTable(null, "Title", null, new[] { "No." }, new[] { NumberColumn("No.") }, null));
            Assert.Throws<ArgumentNullException>(() => new LayoutTable("Table1", "Title", null, null, new[] { NumberColumn("No.") }, null));
            Assert.Throws<ArgumentNullException>(() => new LayoutTable("Table1", "Title", null, new[] { "No." }, null, null));
            Assert.ThrowsAny<ArgumentException>(() => new LayoutTable("Table1", "Title", null, new[] { "No." }, new LayoutColumn[] { null }, null));
        }

        [Fact]
        public void A_column_and_a_table_keep_their_own_copy_of_the_lists_they_are_given()
        {
            var choices = new List<string> { "Left", "Right" };
            var columns = new List<LayoutColumn>
            {
                NumberColumn("No."),
                new LayoutColumn("Turn", LayoutColumnType.Choice, null, false, choices, null, true),
            };
            var key = new List<string> { "No." };
            var table = new LayoutTable("Table1", "Table 1", null, key, columns, null);

            choices.Add("Straight");
            columns.Add(NumberColumn("Length"));
            key.Add("Length");

            Assert.Equal(new[] { "Left", "Right" }, table.Columns[1].Choices);
            Assert.Equal(new[] { "No." }, table.Key);
            Assert.Equal(2, table.Columns.Count);
            // No settings given is a table with none, not an error.
            Assert.Empty(table.Settings);
        }

        /// <summary>A column's seven fields, as the layout's table lists them; a failure shows both whole rows.</summary>
        private static void AssertColumn(LayoutColumn column, string header, LayoutColumnType type, string unit, bool required,
                                         string[] choices, string format, bool readByStationX)
        {
            Assert.Equal((header, type, unit, required, format, readByStationX),
                         (column.Header, column.Type, column.Unit, column.Required, column.Format, column.ReadByStationX));
            Assert.Equal(choices ?? new string[0], column.Choices);
        }

        /// <summary>A setting's seven fields, as the layout's table lists them; a failure shows both whole rows.</summary>
        private static void AssertSetting(LayoutSetting setting, string name, LayoutColumnType type, string unit, bool required,
                                          double? defaultValue, string format, bool writtenByStationX)
        {
            Assert.Equal((name, type, unit, required, defaultValue, format, writtenByStationX),
                         (setting.Name, setting.Type, setting.Unit, setting.Required, setting.DefaultValue, setting.Format,
                          setting.WrittenByStationX));
        }

        private static LayoutColumn NumberColumn(string header)
        {
            return new LayoutColumn(header, LayoutColumnType.Number, null, true, null, null, true);
        }

        /// <summary>A table of one column, No., keyed by it, unless the test says otherwise.</summary>
        private static LayoutTable LayoutOf(string[] key = null, LayoutColumn[] columns = null,
                                            LayoutSetting[] settings = null)
        {
            return new LayoutTable("Table1", "Table 1", null, key ?? new[] { "No." },
                                   columns ?? new[] { NumberColumn("No.") }, settings);
        }

        /// <summary>
        /// A table that takes settings, as T1 does: the column Setting, which is its key, and a Value column of the
        /// type BySetting.
        /// </summary>
        private static LayoutTable SettingsLayoutOf(LayoutSetting[] settings)
        {
            return new LayoutTable("Table1", "Table 1", null, new[] { "Setting" }, new[]
            {
                new LayoutColumn("Setting", LayoutColumnType.Text, null, true, null, null, true),
                new LayoutColumn("Value", LayoutColumnType.BySetting, null, false, null, null, true),
            }, settings);
        }

        /// <summary>A setting that takes text and is not required.</summary>
        private static LayoutSetting TextSetting(string name)
        {
            return new LayoutSetting(name, LayoutColumnType.Text, null, false, null, null, false);
        }
    }
}
