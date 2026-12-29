using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// Reads T1, the project's table, into the model (design 4.2.6, 4.4.4; #126, the second piece of 1b-1): the
    /// project's settings, the alignment's start and the table layout version, with the issues found on the way. It
    /// then reads T2, the alignment's elements, through <see cref="AlignmentReader"/>, whatever T1 gave. For T1,
    /// <see cref="TableLocator"/> finds the table and says what is wrong with it and with its headers, and its issues
    /// come first; <see cref="FormulaRules"/> then says, as C-05, which cells StationX reads hold a formula when
    /// formula values may be stale. Then each row is matched to a setting of the layout by its Setting cell, trimmed
    /// and without case, and each setting's Value cell is read: T-03 for a setting on two rows or more, T-04 for a
    /// setting the layout does not have, C-01 to C-03 through <see cref="ValueRules"/>, G-01 for the matching tolerance
    /// and H-01 for a start that is not complete.
    /// </summary>
    public static class ProjectReader
    {
        /// <summary>A matching tolerance must be greater than this, in metres.</summary>
        private const double LeastTolerance = 0.0;

        /// <summary>A matching tolerance must be at most this, in metres.</summary>
        private const double MostTolerance = 1.0;

        /// <summary>What T1 and a setting of the start feed: an Error blocks the road axis.</summary>
        private static readonly OutputKey[] RoadAxis = { new OutputKey(OutputKind.RoadAxis, null) };

        /// <summary>What the table layout version feeds: an Error blocks editing, then calculation.</summary>
        private static readonly OutputKey[] LayoutBlocks =
            { new OutputKey(OutputKind.Editing, null), new OutputKey(OutputKind.Calculation, null) };

        /// <summary>
        /// Reads T1, then T2. T1 is read as if it were alone. When its table is missing, or has no Setting column or no
        /// Value column, no row is read and the locator's issues are the only ones of T1: the texts are null, the
        /// matching tolerance is the layout's default, the start is null and the version is 0, and no formula is looked
        /// for. Otherwise a setting on two rows or more is T-03 and none of its values is read; a setting with one row
        /// is read through <see cref="ValueRules"/>, and one with no row gives no value: G-01 for the matching
        /// tolerance and H-01 for each setting of the start, and no issue for the others. A formula is read through its
        /// value, as any cell is, and it hides no other issue: <see cref="FormulaRules"/> gives C-05 for the cells
        /// StationX reads that hold one, when formula values may be stale. T2 is then read the same whatever T1 gave,
        /// as <see cref="AlignmentReader"/> reads it: its elements are the project's even when the start is missing.
        /// The issues come in this order: every issue of T1's, then every issue of T2's. T1's are the locator's, then
        /// C-05 if any, then the rows' in the sheet's order, then the settings' in the layout's order. T2's are the
        /// locator's, then C-05 if any, then the rows' in the sheet's order, then H-05 for the No. cells that are blank
        /// or shared, then H-06 when there is no element row.
        /// </summary>
        /// <param name="tables">Every table of the workbook that was read, StationX's and the user's, by name.</param>
        /// <param name="frame">The frame T1 and T2 are written in: it turns the start azimuth into the core's
        /// heading, and a radius with its turn into the core's curvature.</param>
        /// <param name="formulaValuesMayBeStale">
        /// Whether the value of a formula may be out of date, which the core cannot know: the caller says true only
        /// while Excel's calculation is manual ("Automatic except for data tables" is not). When true, the formulas in
        /// the cells StationX reads are C-05; when false they give no issue. The values read are the same either way.
        /// </param>
        /// <returns>The project as T1 and T2 give it, and every issue found on the way.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="tables"/> or <paramref name="frame"/>
        /// is null.</exception>
        /// <exception cref="ArgumentException">A table inside <paramref name="tables"/> is null.</exception>
        public static ReadOutcome Read(IReadOnlyDictionary<string, InputTable> tables, TableFrame frame,
                                       bool formulaValuesMayBeStale)
        {
            if (tables == null) throw new ArgumentNullException(nameof(tables));
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            var issues = new List<Issue>();

            // T1 first and T2 second, each adding its issues to the same list: so every issue of T1's comes before
            // every issue of T2's, and T2 is read whatever T1 gave.
            ProjectSettings project;
            AlignmentStart roadStart;
            int version;
            ReadProject(tables, frame, formulaValuesMayBeStale, issues, out project, out roadStart, out version);
            IReadOnlyList<HorizontalElement> elements = AlignmentReader.Read(tables, frame, formulaValuesMayBeStale,
                                                                              issues);
            return new ReadOutcome(new ProjectInput(project, roadStart, version, elements), issues);
        }

        /// <summary>
        /// Reads T1 and adds its issues to <paramref name="issues"/>. When the table is missing, or has no Setting
        /// column or no Value column, no row is read and the locator's issues are the only ones: the texts are null,
        /// the matching tolerance is the layout's default, the start is null and the version is 0, and no formula is
        /// looked for. Otherwise a setting on two rows or more is T-03 and none of its values is read; a setting with
        /// one row is read through <see cref="ValueRules"/>, and one with no row gives no value: G-01 for the matching
        /// tolerance and H-01 for each setting of the start, and no issue for the others. A formula is read through its
        /// value, as any cell is, and it hides no other issue: <see cref="FormulaRules"/> gives C-05 for the cells
        /// StationX reads that hold one, when formula values may be stale. The issues come in this order: the
        /// locator's, then C-05 for the formulas, then the rows' in the sheet's order, then the settings' in the
        /// layout's order.
        /// </summary>
        /// <param name="tables">Every table of the workbook that was read, StationX's and the user's, by name.</param>
        /// <param name="frame">The frame T1 is written in: it turns the start azimuth into the core's heading.</param>
        /// <param name="formulaValuesMayBeStale">Whether a formula in a cell StationX reads is C-05.</param>
        /// <param name="issues">The issues of the read, which T1's are added to.</param>
        /// <param name="project">The project's settings as T1 gives them.</param>
        /// <param name="roadStart">Where the road axis starts; null when T1 does not give it complete.</param>
        /// <param name="version">The workbook's table layout version as T1 gives it; 0 when it cannot be read.</param>
        private static void ReadProject(IReadOnlyDictionary<string, InputTable> tables, TableFrame frame,
                                        bool formulaValuesMayBeStale, List<Issue> issues,
                                        out ProjectSettings project,
                                        out AlignmentStart roadStart, out int version)
        {
            LayoutTable layout = StationXLayout.Tables(StationXLayout.CurrentVersion)
                .Single(table => table.Name == StationXLayout.ProjectTable);
            List<LayoutSetting> settings = layout.Settings.ToList();
            LayoutSetting tolerance = settings.Single(IsTolerance);

            LocatedTable located = TableLocator.Locate(layout, tables, RoadAxis);
            issues.AddRange(located.Issues);
            // The two columns a row is read through: the layout's key names the setting, and its BySetting column
            // holds the value.
            LayoutColumn settingColumn = layout.Column(layout.Key[0]);
            LayoutColumn valueColumn = layout.Columns.Single(column => column.Type == LayoutColumnType.BySetting);
            int settingAt = located.ColumnIndex(settingColumn.Header);
            int valueAt = located.ColumnIndex(valueColumn.Header);
            if (located.Table == null || settingAt < 0 || valueAt < 0)
            {
                // Nothing can be read. The locator has said why, and that is the only issue of T1.
                project = new ProjectSettings(null, null, tolerance.DefaultValue.Value, null);
                roadStart = null;
                version = 0;
                return;
            }
            var sheet = new Sheet(located.Table, settingAt, valueAt, settingColumn.Header, valueColumn.Header);

            // C-05: a formula in a cell StationX reads, when its value may be stale. It comes before the rows' issues,
            // and the rows are read as if there were none: a formula's value is the cell's value, and nothing the rows
            // would say is hidden.
            Issue formulas = FormulaRules.Check(layout, located, formulaValuesMayBeStale);
            if (formulas != null)
                issues.Add(formulas);

            // The rows, in the sheet's order. Each names at most one setting of the layout, which it finds by its
            // Setting cell; rowsOf holds, for each setting in the layout's order, the rows that name it.
            var rowsOf = settings.Select(s => new List<int>()).ToList();
            for (int row = 0; row < sheet.RowCount; row++)
            {
                object setting = sheet.Setting(row);
                object value = sheet.Value(row);
                // With neither a setting nor a value the row is left alone, whatever else it holds.
                if (ValueRules.Blank(setting) && ValueRules.Blank(value)) continue;
                Issue issue = ValueRules.Check(settingColumn, setting, sheet.SettingCell(row), null);
                if (issue != null)
                {
                    // A name that is an error value or is blank beside a value: the row is not read further.
                    issues.Add(issue);
                    continue;
                }
                string name = ValueRules.Text(setting);
                int found = settings.FindIndex(
                    candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
                if (found < 0)
                {
                    // T-04: a setting the layout does not have is kept and ignored, and its value is not read.
                    issues.Add(new Issue(Rules.NotUsed, IssueSeverity.Info, new[] { sheet.SettingCell(row) }, null,
                                         new[] { IssueText.Pair("table", layout.Name),
                                                 IssueText.Pair("setting", name) }));
                    continue;
                }
                rowsOf[found].Add(row);
            }

            // The settings, in the layout's order, once every row is matched. The layout gives each its part: its
            // integer is the table layout version, its texts are the project's name, its coordinate system and its
            // alignment's name, its numbers that must have a value are the start's, and its number with a default is
            // the matching tolerance. Each gives one issue at most, and none is given for a setting on two rows.
            List<LayoutSetting> start = settings.Where(IsStart).ToList();
            List<LayoutSetting> named = settings.Where(s => s.Type == LayoutColumnType.Text).ToList();
            int station = settings.IndexOf(start[0]);
            // Each value goes to its own setting's place, so a setting that gives none leaves its place empty.
            string[] texts = new string[named.Count];
            double?[] numbers = new double?[start.Count];
            double used = tolerance.DefaultValue.Value;
            version = 0;
            for (int i = 0; i < settings.Count; i++)
            {
                LayoutSetting setting = settings[i];
                List<int> rows = rowsOf[i];
                if (rows.Count > 1)
                {
                    // T-03: the setting is on two rows or more. None of its values is read.
                    issues.Add(new Issue(Rules.SettingRepeated, IssueSeverity.Error, rows.Select(sheet.SettingCell),
                                         BlocksOf(setting), new[] { IssueText.Pair("setting", setting.Name) },
                                         new[] { ValueRules.GoTo() }));
                }
                else if (setting.Type == LayoutColumnType.Integer)
                {
                    version = ReadVersion(sheet, rows);
                }
                else if (setting.Type == LayoutColumnType.Text)
                {
                    texts[named.IndexOf(setting)] = ReadText(sheet, setting, rows, issues);
                }
                else if (IsStart(setting))
                {
                    numbers[start.IndexOf(setting)] = ReadStart(sheet, setting, rows, issues);
                }
                else if (IsTolerance(setting))
                {
                    used = ReadTolerance(sheet, tolerance, rows, issues);
                }
            }

            // The start is read only when all four numbers are there. In the layout's order they are the station, E, N
            // and the azimuth; the start's source is the Value cell of the station's row.
            roadStart = null;
            if (numbers.All(one => one.HasValue))
            {
                SourceRef stationCell = sheet.ValueCell(rowsOf[station][0]);
                roadStart = new AlignmentStart(numbers[0].Value, new PlanPoint(numbers[1].Value, numbers[2].Value),
                                              frame.HeadingFromAzimuth(numbers[3].Value), stationCell);
            }
            // The texts in the layout's order.
            project = new ProjectSettings(texts[0], texts[1], used, texts[2]);
        }

        /// <summary>Whether the setting is one of the start's: a number that must have a value.</summary>
        private static bool IsStart(LayoutSetting setting)
        {
            return setting.Type == LayoutColumnType.Number && setting.Required;
        }

        /// <summary>
        /// Whether the setting is the matching tolerance: a number that need not have a value, so the layout gives a
        /// default for it.
        /// </summary>
        private static bool IsTolerance(LayoutSetting setting)
        {
            return setting.Type == LayoutColumnType.Number && setting.DefaultValue.HasValue;
        }

        /// <summary>
        /// What an Error about the setting blocks: the road axis for a setting of the start, editing then calculation
        /// for the table layout version, and nothing for any other.
        /// </summary>
        private static OutputKey[] BlocksOf(LayoutSetting setting)
        {
            if (IsStart(setting)) return RoadAxis;
            return setting.Type == LayoutColumnType.Integer ? LayoutBlocks : null;
        }

        /// <summary>
        /// The matching tolerance, and G-01 when no good one is given: a Warning that blocks nothing, with the layout's
        /// default used. With no row the issue is about the whole table and its fix only goes there. With a blank value
        /// the issue is about the cell, and its fix writes the default to it. A value that is not blank is checked by
        /// <see cref="ValueRules"/> first, and its issue, C-01 or C-03, is the only one. A number outside the limits
        /// gives G-01 with the fix that writes the default, and the issue also says the number.
        /// </summary>
        private static double ReadTolerance(Sheet sheet, LayoutSetting tolerance, List<int> rows, List<Issue> issues)
        {
            double used = tolerance.DefaultValue.Value;
            if (rows.Count == 0)
            {
                issues.Add(ToleranceIssue(sheet.Whole, new[] { IssueText.Pair("used", used) }, ValueRules.GoTo()));
                return used;
            }

            SourceRef cell = sheet.ValueCell(rows[0]);
            object raw = sheet.Value(rows[0]);
            if (ValueRules.Blank(raw))
            {
                issues.Add(ToleranceIssue(cell, new[] { IssueText.Pair("used", used) }, WriteDefault(cell, used)));
                return used;
            }
            Issue issue = ValueRules.Check(tolerance, raw, cell, null);
            if (issue != null)
            {
                issues.Add(issue);
                return used;
            }
            double number = (double)raw;
            if (number > LeastTolerance && number <= MostTolerance) return number;
            issues.Add(ToleranceIssue(cell, new[] { IssueText.Pair("value", number), IssueText.Pair("used", used) },
                                      WriteDefault(cell, used)));
            return used;
        }

        /// <summary>
        /// One of the start's numbers, or null. H-01, an Error that blocks the road axis, when the setting has no row
        /// or its value is blank: about the whole table with no row, and about the cell with a blank value, which is
        /// never C-02 too. A value that is not blank is checked by <see cref="ValueRules"/>, which blocks the same.
        /// </summary>
        private static double? ReadStart(Sheet sheet, LayoutSetting setting, List<int> rows, List<Issue> issues)
        {
            bool none = rows.Count == 0;
            SourceRef cell = none ? sheet.Whole : sheet.ValueCell(rows[0]);
            object raw = none ? null : sheet.Value(rows[0]);
            if (ValueRules.Blank(raw))
            {
                issues.Add(new Issue(Rules.StartIncomplete, IssueSeverity.Error, new[] { cell }, RoadAxis,
                                     new[] { IssueText.Pair("setting", setting.Name) },
                                     new[] { ValueRules.GoTo() }));
                return null;
            }
            Issue issue = ValueRules.Check(setting, raw, cell, RoadAxis);
            if (issue != null)
            {
                issues.Add(issue);
                return null;
            }
            return (double)raw;
        }

        /// <summary>
        /// A text setting's value: null, and no issue, when the setting has no row or its value is blank. A value that
        /// is not blank is checked by <see cref="ValueRules"/> first, where only C-03 can come.
        /// </summary>
        private static string ReadText(Sheet sheet, LayoutSetting setting, List<int> rows, List<Issue> issues)
        {
            if (rows.Count == 0) return null;
            object raw = sheet.Value(rows[0]);
            if (ValueRules.Blank(raw)) return null;
            Issue issue = ValueRules.Check(setting, raw, sheet.ValueCell(rows[0]), null);
            if (issue != null)
            {
                issues.Add(issue);
                return null;
            }
            return ValueRules.Text(raw);
        }

        /// <summary>
        /// The table layout version: the cell's number when it is a whole number from 1 to <c>int.MaxValue</c>, and 0
        /// for anything else. It raises no issue here: the layout gate (T-05 to T-07) says what is wrong with it.
        /// </summary>
        private static int ReadVersion(Sheet sheet, List<int> rows)
        {
            if (rows.Count == 0) return 0;
            object raw = sheet.Value(rows[0]);
            if (!(raw is double number) || number < 1.0 || number > int.MaxValue || number != Math.Floor(number))
                return 0;
            return (int)number;
        }

        /// <summary>G-01: a Warning that blocks nothing, says which tolerance is used, and offers one fix.</summary>
        private static Issue ToleranceIssue(SourceRef cell, IEnumerable<KeyValuePair<string, string>> data,
                                            FixSuggestion fix)
        {
            return new Issue(Rules.Tolerance, IssueSeverity.Warning, new[] { cell }, null, data, new[] { fix });
        }

        /// <summary>The fix that writes the default tolerance to the cell, and says what it writes.</summary>
        private static FixSuggestion WriteDefault(SourceRef cell, double used)
        {
            return new FixSuggestion(SuggestionKind.SetCells, new[] { new CellChange(cell, used) },
                                     new[] { IssueText.Pair("value", used) });
        }

        /// <summary>
        /// T1 as the workbook holds it, with the places of its two read columns. Every cell the reader points at is
        /// made here: it names the table as the sheet spells it, and the column as the layout does.
        /// </summary>
        private sealed class Sheet
        {
            private readonly InputTable _table;
            private readonly int _settingAt;
            private readonly int _valueAt;
            private readonly string _settingHeader;
            private readonly string _valueHeader;

            internal Sheet(InputTable table, int settingAt, int valueAt, string settingHeader, string valueHeader)
            {
                _table = table;
                _settingAt = settingAt;
                _valueAt = valueAt;
                _settingHeader = settingHeader;
                _valueHeader = valueHeader;
            }

            /// <summary>The whole table, for an issue about a setting that has no row.</summary>
            internal SourceRef Whole => new SourceRef(_table.Name, -1, null);

            /// <summary>The number of rows in the sheet.</summary>
            internal int RowCount => _table.RowCount;

            /// <summary>The Setting cell of a row, as <c>Value2</c> gave it.</summary>
            internal object Setting(int row) => _table.Cell(row, _settingAt);

            /// <summary>The Value cell of a row, as <c>Value2</c> gave it.</summary>
            internal object Value(int row) => _table.Cell(row, _valueAt);

            /// <summary>The Setting cell of a row.</summary>
            internal SourceRef SettingCell(int row) => new SourceRef(_table.Name, row, _settingHeader);

            /// <summary>The Value cell of a row.</summary>
            internal SourceRef ValueCell(int row) => new SourceRef(_table.Name, row, _valueHeader);
        }
    }
}
