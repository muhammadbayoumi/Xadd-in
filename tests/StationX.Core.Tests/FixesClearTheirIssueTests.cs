using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.stationx.core;
using StationX.Core.Tests.Support;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// Every fix that the readers of T1 and T2 offer clears the issue it belongs to (#3109): the fix is written into
    /// the tables as the shell will write it into the workbook, and a second read has no issue that is the same. The
    /// project is a complete T1 and a good T2, broken by named changes, each alone and then 1 to 3 of them at random.
    /// Every header, setting, choice and table name comes from the layout. The test changes no core code: a fix that
    /// leaves its issue is the core's to answer for, and the failure says which case and what both reads gave.
    /// </summary>
    public class FixesClearTheirIssueTests
    {
        /// <summary>The seed of the random projects: the same 200 cases on every run.</summary>
        private const ulong Seed = 0x5A12_0001UL;

        /// <summary>The tolerance a complete T1 gives, which is not the layout's default.</summary>
        private const double Given = 0.05;

        /// <summary>T1's layout.</summary>
        private static readonly LayoutTable T1 = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(table => table.Name == StationXLayout.ProjectTable);

        /// <summary>T2's layout.</summary>
        private static readonly LayoutTable T2 = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(table => table.Name == StationXLayout.AlignmentTable);

        /// <summary>T1's headers in the layout's order.</summary>
        private static readonly string[] T1Headers = T1.Columns.Select(column => column.Header).ToArray();

        /// <summary>The header of T1's column whose cells take their type from their setting.</summary>
        private static readonly string T1Value =
            T1.Columns.Single(column => column.Type == LayoutColumnType.BySetting).Header;

        /// <summary>Where T1's layout puts its Setting, Value and Unit columns among its columns.</summary>
        private static readonly int T1SettingAt = Array.IndexOf(T1Headers, T1.Key[0]);
        private static readonly int T1ValueAt = Array.IndexOf(T1Headers, T1Value);
        private static readonly int T1UnitAt =
            Array.IndexOf(T1Headers, T1.Columns.Single(column => !column.ReadByStationX).Header);

        /// <summary>The settings whose numbers make the road axis's start, in the layout's order.</summary>
        private static readonly LayoutSetting[] StartSettings =
            T1.Settings.Where(setting => setting.Type == LayoutColumnType.Number && setting.Required).ToArray();

        /// <summary>The setting whose value is the start azimuth: the last of the start's numbers.</summary>
        private static readonly LayoutSetting Azimuth = StartSettings[StartSettings.Length - 1];

        /// <summary>The setting whose number is the matching tolerance: T1's number with a default.</summary>
        private static readonly LayoutSetting Tolerance =
            T1.Settings.Single(setting => setting.Type == LayoutColumnType.Number && setting.DefaultValue.HasValue);

        /// <summary>What a complete T1 gives the texts and the start's four numbers.</summary>
        private static readonly string[] Texts = { "Bridge 1", "UTM 38N", "Axis A" };
        private static readonly double[] StartValues = { 250.0, 332510.25, 4125876.5, 45.5 };

        /// <summary>T2's headers in the layout's order.</summary>
        private static readonly string[] T2Headers = T2.Columns.Select(column => column.Header).ToArray();

        /// <summary>
        /// Where T2's layout puts each column, in its order, which <see cref="AlignmentReaderTests"/> pins: No., Type,
        /// Length, Start radius, End radius and Turn.
        /// </summary>
        private const int Number = 0, Kind = 1, Length = 2, StartRadius = 3, EndRadius = 4, Turn = 5;

        /// <summary>The layout's choices, which the rows of a good T2 name.</summary>
        private static readonly string Straight = Choice(ElementKind.Straight);
        private static readonly string Arc = Choice(ElementKind.Arc);
        private static readonly string Clothoid = Choice(ElementKind.Clothoid);
        private static readonly string Left = Choice(Side.Left);
        private static readonly string Right = Choice(Side.Right);

        /// <summary>No column, for a break that names its table alone.</summary>
        private static readonly string[] None = new string[0];

        /// <summary>
        /// The breaks a to p, each a change to the good project. A break names its table and its columns as the reader
        /// finds them, so after a break that renamed or took one out, a break that names it does nothing.
        /// </summary>
        private static readonly Action<Draft>[] Breaks =
        {
            // a: T2 is renamed Sheet1Table.
            project => Change(project, T2.Name, None, table => table.Name = "Sheet1Table"),
            // b: T2 is taken out of the workbook.
            project => Change(project, T2.Name, None, table => project.Parts.Remove(table)),
            // c: The header Length of T2 becomes "Length (m)".
            project => Change(project, T2.Name, new[] { T2Headers[Length] },
                              table => table.Headers[Column(table, T2Headers[Length])] = T2Headers[Length] + " (m)"),
            // d: The column Start radius of T2 is taken out.
            project => Change(project, T2.Name, new[] { T2Headers[StartRadius] },
                              table => table.TakeOut(Column(table, T2Headers[StartRadius]))),
            // e: The header Value of T1 becomes "Value (m)".
            project => Change(project, T1.Name, new[] { T1Value },
                              table => table.Headers[Column(table, T1Value)] = T1Value + " (m)"),
            // f: The Length of row 1 is the text "80,5".
            project => Typed(project, T2.Name, T2Headers[Length], 0, "80,5"),
            // g: The azimuth of T1 is the text "45.5" with one U+0020 at each end.
            project => Typed(project, T1.Name, T1Value, RowOf(Azimuth), Pad("45.5")),
            // h: The Type of row 3 is its choice with the last letter written twice.
            project => Typed(project, T2.Name, T2Headers[Kind], 2, Arc + Arc[Arc.Length - 1]),
            // i: The Length of row 5 holds a formula; its value stays.
            project => Formula(project, T2.Name, T2Headers[Length], 4),
            // j: The value of the matching tolerance in T1 holds a formula; its value stays.
            project => Formula(project, T1.Name, T1Value, RowOf(Tolerance)),
            // k: The matching tolerance is blank.
            project => Typed(project, T1.Name, T1Value, RowOf(Tolerance), null),
            // l: The matching tolerance is -1.
            project => Typed(project, T1.Name, T1Value, RowOf(Tolerance), -1.0),
            // m: The End radius of row 3 is 200.
            project => Typed(project, T2.Name, T2Headers[EndRadius], 2, 200.0),
            // n: Both radii of row 4 are 300.
            project => Change(project, T2.Name, new[] { T2Headers[StartRadius], T2Headers[EndRadius] }, table =>
            {
                table.Write(3, Column(table, T2Headers[StartRadius]), 300.0);
                table.Write(3, Column(table, T2Headers[EndRadius]), 300.0);
            }),
            // o: The No. of row 2 is blank.
            project => Typed(project, T2.Name, T2Headers[Number], 1, null),
            // p: The No. of row 6 is 5.
            project => Typed(project, T2.Name, T2Headers[Number], 5, 5.0),
        };

        /// <summary>Each break alone, by its letter, and the one fix it meets, by its key.</summary>
        public static IEnumerable<object[]> Alone =>
            new[]
            {
                new object[] { 'a', "T-01 RenameTable" },
                new object[] { 'b', "T-01 RestoreTable" },
                new object[] { 'c', "T-02 RenameHeader" },
                new object[] { 'd', "T-02 AddColumn" },
                new object[] { 'e', "T-02 RenameHeader" },
                new object[] { 'f', "C-01 SetCells" },
                new object[] { 'g', "C-01 SetCells" },
                new object[] { 'h', "C-06 SetCells" },
                new object[] { 'i', "C-05 ConvertToValues" },
                new object[] { 'j', "C-05 ConvertToValues" },
                new object[] { 'k', "G-01 SetCells" },
                new object[] { 'l', "G-01 SetCells" },
                new object[] { 'm', "H-02 SetCells arc-radii-differ" },
                new object[] { 'n', "H-02 SetCells clothoid-radii-equal" },
                new object[] { 'o', "H-05 Renumber" },
                new object[] { 'p', "H-05 Renumber" },
            };

        /// <summary>
        /// The eleven keys: the fix each break meets, each once. After the random projects the keys checked are, as
        /// a set, exactly these: a rule whose fix was never met would be tested by nothing.
        /// </summary>
        private static readonly string[] Eleven =
        {
            "T-01 RenameTable",
            "T-01 RestoreTable",
            "T-02 RenameHeader",
            "T-02 AddColumn",
            "C-01 SetCells",
            "C-06 SetCells",
            "C-05 ConvertToValues",
            "G-01 SetCells",
            "H-02 SetCells arc-radii-differ",
            "H-02 SetCells clothoid-radii-equal",
            "H-05 Renumber",
        };

        [Fact]
        public void The_good_project_is_read_with_no_issue()
        {
            ReadOutcome outcome = Read(Broken());

            Assert.Empty(outcome.Issues);
            Assert.NotNull(outcome.Input.RoadStart);
        }

        [Theory]
        [MemberData(nameof(Alone))]
        public void Each_break_alone_is_cleared_by_its_own_fix_and_by_no_other(char letter, string key)
        {
            Assert.Equal(new[] { key }, Check(Broken(letter), "break " + letter));
        }

        [Fact]
        public void Two_T02_about_two_columns_of_one_table_are_not_the_same_issue()
        {
            // T2 without both its radius columns: two missing columns, each about the whole table.
            Draft project = Good();
            Part t2 = project.Table(T2.Name);
            t2.TakeOut(Column(t2, T2Headers[EndRadius]));
            t2.TakeOut(Column(t2, T2Headers[StartRadius]));
            IReadOnlyList<Issue> issues = Read(project.Tables()).Issues;

            Assert.Equal(new[] { "T-02", "T-02" }, issues.Take(2).Select(issue => issue.RuleId).ToArray());
            Assert.False(SameIssue(issues[0], issues[1]));
            // Each is the same as itself: a whole table in common is enough when the data is the same too.
            Assert.True(SameIssue(issues[0], issues[0]));
            Assert.True(SameIssue(issues[1], issues[1]));
        }

        [Fact]
        public void Two_C01_on_two_cells_are_not_the_same_issue()
        {
            // Breaks f and g: text for a number in the Length of T2's row 1, and in the azimuth of T1.
            IReadOnlyList<Issue> issues = Read(Broken('f', 'g')).Issues;

            Assert.Equal(new[] { "C-01", "C-01" }, issues.Select(issue => issue.RuleId).ToArray());
            Assert.False(SameIssue(issues[0], issues[1]));
        }

        [Fact]
        public void Two_H05_that_share_one_cell_are_the_same_issue()
        {
            // Break o is about the blank No. of row 2; another project leaves the No. of rows 1 and 2 blank.
            Issue blank = Assert.Single(Read(Broken('o')).Issues);
            Draft project = Good();
            Change(project, T2.Name, new[] { T2Headers[Number] }, table =>
            {
                table.Write(0, Number, null);
                table.Write(1, Number, null);
            });
            Issue both = Assert.Single(Read(project.Tables()).Issues);

            Assert.True(SameIssue(blank, both));
            // The same rule with no cell in common is another issue: break p is about rows 5 and 6.
            Issue shared = Assert.Single(Read(Broken('p')).Issues);
            Assert.False(SameIssue(blank, shared));
            Assert.False(SameIssue(both, shared));
        }

        [Fact]
        public void Random_projects_of_one_to_three_breaks_have_every_fix_clear_its_own_issue()
        {
            AssertEleven(RandomProjects());
        }

        [Fact]
        public void The_same_random_projects_under_a_thread_culture_with_a_decimal_comma()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");

                AssertEleven(RandomProjects());
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        /// <summary>
        /// The check of one project: it is read, and every fix of every issue, but GoToCell, is applied to the project
        /// as it was read; the project is read again, and the second read has no issue that is the same. The
        /// comparison must find each issue in the first read: one that is always false would pass everything.
        /// Returns the key of each fix checked, in order.
        /// </summary>
        private static List<string> Check(IReadOnlyList<InputTable> project, string what)
        {
            ReadOutcome first = Read(project);
            var keys = new List<string>();
            foreach (Issue issue in first.Issues)
            {
                Assert.True(first.Issues.FirstOrDefault(other => SameIssue(issue, other)) != null,
                            what + ": the comparison does not find " + Describe(issue) + " in the first read.");
                foreach (FixSuggestion fix in issue.Fixes)
                {
                    if (fix.Kind == SuggestionKind.GoToCell) continue;
                    ReadOutcome second = Read(FixApplier.Apply(project, fix));
                    Issue[] left = second.Issues.Where(other => SameIssue(issue, other)).ToArray();
                    // The message, with both reads, is built only when the fix failed.
                    string failure = "";
                    if (left.Length > 0)
                        failure = what + ": the fix " + Key(issue, fix) + " for " + Describe(issue)
                                  + " left " + Describe(left)
                                  + ". The first read gave " + Describe(first)
                                  + ". The second read, after the fix, gave " + Describe(second) + ".";
                    Assert.True(left.Length == 0, failure);
                    keys.Add(Key(issue, fix));
                }
            }
            return keys;
        }

        /// <summary>
        /// Whether two issues are the same issue: one rule, and at least one cell in common. A whole table in common
        /// is not enough, since two missing columns are two issues about one table: the data is the same too, pair by
        /// pair.
        /// </summary>
        private static bool SameIssue(Issue one, Issue other)
        {
            if (one.RuleId != other.RuleId) return false;
            bool wholeTable = false;
            foreach (SourceRef a in one.Cells)
            {
                foreach (SourceRef b in other.Cells)
                {
                    if (!a.Equals(b)) continue;
                    // A whole table has the row -1 and no column.
                    if (a.Row != -1 || a.Column != null) return true;
                    wholeTable = true;
                }
            }
            return wholeTable && one.Data.Count == other.Data.Count
                   && one.Data.All(pair => other.Data.TryGetValue(pair.Key, out string value) && value == pair.Value);
        }

        /// <summary>
        /// A fix's key: the rule, a space and the kind; an H-02 says its reason after one more space.
        /// </summary>
        private static string Key(Issue issue, FixSuggestion fix)
        {
            string key = issue.RuleId + " " + fix.Kind;
            return issue.RuleId == "H-02" ? key + " " + issue.Data["reason"] : key;
        }

        /// <summary>The 200 random projects, each checked; every key they checked.</summary>
        private static HashSet<string> RandomProjects()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            Property.ForAll("fixes clear their issue", Seed, random =>
            {
                char[] taken = Drawn(random);
                keys.UnionWith(Check(Broken(taken), "breaks " + new string(taken)));
            });
            return keys;
        }

        /// <summary>
        /// 1 to 3 different breaks, in the order of the letters: the first of the alphabet as the generator shuffled
        /// it.
        /// </summary>
        private static char[] Drawn(SplitMix64 random)
        {
            char[] letters = Enumerable.Range(0, Breaks.Length).Select(i => (char)('a' + i)).ToArray();
            int count = random.Int(1, 3);
            for (int i = 0; i < count; i++)
            {
                int other = random.Int(i, letters.Length - 1);
                char swap = letters[i];
                letters[i] = letters[other];
                letters[other] = swap;
            }
            return letters.Take(count).OrderBy(letter => letter).ToArray();
        }

        /// <summary>That the keys checked are, as a set, exactly the eleven.</summary>
        private static void AssertEleven(IEnumerable<string> keys)
        {
            Assert.Equal(Eleven.OrderBy(key => key, StringComparer.Ordinal).ToArray(),
                         keys.OrderBy(key => key, StringComparer.Ordinal).ToArray());
        }

        /// <summary>
        /// Every issue of a read, as a failure message shows them; "no issue" when there is none.
        /// </summary>
        private static string Describe(ReadOutcome outcome)
        {
            return outcome.Issues.Count == 0 ? "no issue" : Describe(outcome.Issues);
        }

        /// <summary>Some issues of one read, as a failure message shows them.</summary>
        private static string Describe(IEnumerable<Issue> issues)
        {
            return string.Join("; ", issues.Select(Describe).ToArray());
        }

        /// <summary>One issue: its rule, its cells and its data.</summary>
        private static string Describe(Issue issue)
        {
            string[] data = issue.Data.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                                .Select(pair => pair.Key + "=" + pair.Value).ToArray();
            return issue.RuleId + " about " + string.Join(", ", issue.Cells.Select(Place).ToArray())
                   + (data.Length == 0 ? "" : " {" + string.Join(", ", data) + "}");
        }

        /// <summary>A cell as a failure message shows it: its table, and its row or the whole table.</summary>
        private static string Place(SourceRef cell)
        {
            string where = cell.Row < 0 ? "the whole table" : cell.Row + ", " + (cell.Column ?? "the whole row");
            return cell.Table + "[" + where + "]";
        }

        /// <summary>
        /// Reads the project as the shell reads a workbook in manual calculation, so that a formula is C-05.
        /// </summary>
        private static ReadOutcome Read(IReadOnlyList<InputTable> project)
        {
            return ProjectReader.Read(project.ToDictionary(table => table.Name, table => table, StringComparer.Ordinal),
                                      TableFrame.Default, true);
        }

        /// <summary>
        /// The good project with these breaks on it, in the order of the letters; none makes it the good one.
        /// </summary>
        private static IReadOnlyList<InputTable> Broken(params char[] letters)
        {
            Draft project = Good();
            foreach (char letter in letters.OrderBy(letter => letter))
                Breaks[letter - 'a'](project);
            return project.Tables();
        }

        /// <summary>The good project: a complete T1 and the good T2, named as the layout names them.</summary>
        private static Draft Good()
        {
            var project = new Draft();
            project.Parts.Add(new Part(T1.Name, T1Headers, Project()));
            project.Parts.Add(new Part(T2.Name, T2Headers, Elements()));
            return project;
        }

        /// <summary>
        /// A complete T1: a row for each setting of the layout, in its order, each with a value of its own kind, so
        /// that a change to one is seen.
        /// </summary>
        private static object[][] Project()
        {
            List<LayoutSetting> settings = T1.Settings.ToList();
            var rows = new object[settings.Count][];
            int text = 0, number = 0;
            for (int r = 0; r < settings.Count; r++)
            {
                LayoutSetting setting = settings[r];
                object value;
                if (setting.Type == LayoutColumnType.Integer)
                    value = (double)StationXLayout.CurrentVersion;
                else if (setting.Type == LayoutColumnType.Text)
                    value = Texts[text++];
                else if (setting == Tolerance)
                    value = Given;
                else
                    value = StartValues[number++];
                var row = new object[T1Headers.Length];
                row[T1SettingAt] = setting.Name;
                row[T1ValueAt] = value;
                row[T1UnitAt] = setting.Unit;
                rows[r] = row;
            }
            return rows;
        }

        /// <summary>
        /// The six rows of a good T2, each as the layout orders its columns; a value left out is a blank cell.
        /// </summary>
        private static object[][] Elements()
        {
            return new[]
            {
                Row(1.0, Straight, 100.0),
                Row(2.0, Clothoid, 50.0, null, 300.0, Left),
                Row(3.0, Arc, 80.0, 300.0, null, Left),
                Row(4.0, Clothoid, 50.0, 300.0, null, Left),
                Row(5.0, Straight, 120.0),
                Row(6.0, Arc, 60.0, 400.0, null, Right),
            };
        }

        private static object[] Row(object number, object kind, object length, object start = null, object end = null,
                                    object turn = null)
        {
            return new[] { number, kind, length, start, end, turn };
        }

        /// <summary>The row a complete T1 gives the setting: its place among the layout's settings.</summary>
        private static int RowOf(LayoutSetting setting)
        {
            return T1.Settings.ToList().IndexOf(setting);
        }

        /// <summary>The text with one U+0020 at each end.</summary>
        private static string Pad(string text)
        {
            return new string(' ', 1) + text + new string(' ', 1);
        }

        /// <summary>The layout's choice of the Type column that names the kind of element.</summary>
        private static string Choice(ElementKind kind)
        {
            return T2.Columns[Kind].Choices.Single(
                choice => (ElementKind)Enum.Parse(typeof(ElementKind), choice) == kind);
        }

        /// <summary>The layout's choice of the Turn column that names the side.</summary>
        private static string Choice(Side side)
        {
            return T2.Columns[Turn].Choices.Single(choice => (Side)Enum.Parse(typeof(Side), choice) == side);
        }

        /// <summary>
        /// Changes the table as the break says, when the project still has it and every column the break names.
        /// </summary>
        private static void Change(Draft project, string table, string[] columns, Action<Part> change)
        {
            Part part = project.Table(table);
            if (part != null && columns.All(header => Column(part, header) >= 0))
                change(part);
        }

        /// <summary>
        /// Sets the cell of the column in the row to a typed value, which holds no formula. Nothing when the project
        /// no longer has the table or the column.
        /// </summary>
        private static void Typed(Draft project, string table, string header, int row, object value)
        {
            Change(project, table, new[] { header }, part => part.Write(row, Column(part, header), value));
        }

        /// <summary>The same, for a formula in the cell: its value stays.</summary>
        private static void Formula(Draft project, string table, string header, int row)
        {
            Change(project, table, new[] { header }, part => part.Formulas[row, Column(part, header)] = true);
        }

        /// <summary>
        /// Where the column is among the table's headers, as the locator finds it: -1 when the table has it not.
        /// </summary>
        private static int Column(Part table, string header)
        {
            return Array.FindIndex(table.Headers, one => string.Equals(one.Trim(), header.Trim(),
                                                                      StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The project as its breaks change it: its tables, which a break renames, changes or takes out.
        /// </summary>
        private sealed class Draft
        {
            internal readonly List<Part> Parts = new List<Part>();

            /// <summary>The table whose name is this, without case; null when the project no longer has it.</summary>
            internal Part Table(string name)
            {
                return Parts.FirstOrDefault(part => string.Equals(part.Name, name, StringComparison.OrdinalIgnoreCase));
            }

            /// <summary>The project as the reader takes it.</summary>
            internal List<InputTable> Tables()
            {
                return Parts.Select(part => part.Build()).ToList();
            }
        }

        /// <summary>
        /// One table of the project as its breaks change it: its name, its headers, its cells and which of them hold a
        /// formula. It becomes the table the reader takes.
        /// </summary>
        private sealed class Part
        {
            internal Part(string name, string[] headers, object[][] rows)
            {
                Name = name;
                // The layout's headers are copied: a break renames one of them, and the layout's own stay.
                Headers = (string[])headers.Clone();
                Cells = new object[rows.Length, headers.Length];
                Formulas = new bool[rows.Length, headers.Length];
                for (int r = 0; r < rows.Length; r++)
                {
                    for (int c = 0; c < headers.Length; c++)
                        Cells[r, c] = rows[r][c];
                }
            }

            internal string Name { get; set; }
            internal string[] Headers { get; private set; }
            internal object[,] Cells { get; private set; }
            internal bool[,] Formulas { get; private set; }

            /// <summary>The cell takes the value, and holds no formula.</summary>
            internal void Write(int row, int column, object value)
            {
                Cells[row, column] = value;
                Formulas[row, column] = false;
            }

            /// <summary>Takes the column out: its header and its cells.</summary>
            internal void TakeOut(int column)
            {
                var headers = new string[Headers.Length - 1];
                var cells = new object[Cells.GetLength(0), headers.Length];
                var formulas = new bool[cells.GetLength(0), headers.Length];
                int kept = 0;
                for (int c = 0; c < Headers.Length; c++)
                {
                    if (c == column) continue;
                    headers[kept] = Headers[c];
                    for (int r = 0; r < cells.GetLength(0); r++)
                    {
                        cells[r, kept] = Cells[r, c];
                        formulas[r, kept] = Formulas[r, c];
                    }
                    kept++;
                }
                Headers = headers;
                Cells = cells;
                Formulas = formulas;
            }

            /// <summary>The table as the reader takes it.</summary>
            internal InputTable Build()
            {
                return new InputTable(Name, Headers, Cells, Formulas);
            }
        }
    }
}
