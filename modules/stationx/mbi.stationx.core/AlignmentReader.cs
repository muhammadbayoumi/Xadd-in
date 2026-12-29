using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// Reads T2, the alignment's elements, into the model (design 4.2.6, 4.4.4; #126, piece 1b-2): the elements of
    /// the rows that are complete, in the core's math frame, with the issues found on the way.
    /// <see cref="TableLocator"/> finds the table and says what is wrong with it and with its headers, and its issues
    /// come first; when the table is missing or lacks a column every row must give, nothing more is read. Otherwise
    /// <see cref="FormulaRules"/> says, as C-05, which cells StationX reads hold a formula when values may be stale.
    /// Then every row whose cells are not all blank is an element row: its cells are checked in the layout's order through
    /// <see cref="ValueRules"/> (C-01 to C-03, C-06), with H-03 for a length of 0 or less and C-04 for a radius that
    /// is not possible, and H-02 says when its Type, its radii and its Turn do not fit together. After the last row,
    /// H-05 is for the No. cells that are blank or shared, and H-06 when there is no element row.
    /// </summary>
    internal static class AlignmentReader
    {
        /// <summary>What T2 feeds: an Error blocks the road axis.</summary>
        private static readonly OutputKey[] RoadAxis = { new OutputKey(OutputKind.RoadAxis, null) };

        /// <summary>
        /// Reads T2 and adds its issues to <paramref name="issues"/>, in this order: the locator's, then C-05, then
        /// those of the rows in the sheet's order, each row's cells in the layout's order of columns and then its
        /// H-02, then H-05 for the blank No. cells and for each shared number, then H-06.
        /// </summary>
        /// <param name="tables">Every table of the workbook that was read, StationX's and the user's, by name.</param>
        /// <param name="frame">
        /// The frame T2 is written in: it turns a radius and a turn into the core's curvature.
        /// </param>
        /// <param name="formulaValuesMayBeStale">Whether a formula in a cell StationX reads is C-05.</param>
        /// <param name="issues">The issues of the read, which T2's are added to.</param>
        /// <returns>
        /// The elements of the rows that have no Error of their own and a good No. that no other row shares, in
        /// ascending No.; empty when T2 gives none.
        /// </returns>
        internal static IReadOnlyList<HorizontalElement> Read(IReadOnlyDictionary<string, InputTable> tables,
                                                              TableFrame frame, bool formulaValuesMayBeStale,
                                                              List<Issue> issues)
        {
            LayoutTable layout = StationXLayout.Tables(StationXLayout.CurrentVersion)
                .Single(table => table.Name == StationXLayout.AlignmentTable);
            LocatedTable located = TableLocator.Locate(layout, tables, RoadAxis);
            issues.AddRange(located.Issues);

            // Nothing can be read without the table or without a column every row must give. The locator has said
            // why, and that is the whole of it.
            int[] sheetOf = layout.Columns.Select(column => located.ColumnIndex(column.Header)).ToArray();
            if (located.Table == null
                || layout.Columns.Where((column, c) => column.Required && sheetOf[c] < 0).Any())
            {
                return new HorizontalElement[0];
            }
            var sheet = new Sheet(layout, located.Table, sheetOf);

            // C-05: a formula in a cell StationX reads, when its value may be stale. It comes before the rows' issues,
            // and the rows are read as if there were none: a formula's value is the cell's value.
            Issue formulas = FormulaRules.Check(layout, located, formulaValuesMayBeStale);
            if (formulas != null)
                issues.Add(formulas);

            // The element rows, in the sheet's order. A row whose cells are all blank is skipped, whatever a column
            // of the user's holds.
            var rows = new List<Row>();
            for (int row = 0; row < sheet.RowCount; row++)
            {
                if (!sheet.IsBlank(row))
                    rows.Add(ReadRow(sheet, row, issues));
            }

            // H-05 for the No. cells, then H-06 when there is no element row.
            HashSet<double> shared = NumberIssues(sheet, rows, issues);
            if (rows.Count == 0)
            {
                issues.Add(new Issue(Rules.NoElements, IssueSeverity.Error, new[] { sheet.Whole }, RoadAxis, null,
                                     new[] { ValueRules.GoTo() }));
            }

            // The elements: the rows with no Error of their own and a good No. that no other row shares. A Warning
            // does not stop one. They come in ascending No., not in the sheet's order.
            return rows.Where(row => !row.HasError && row.Number.HasValue && !shared.Contains(row.Number.Value))
                       .OrderBy(row => row.Number.Value)
                       .Select(row => Element(sheet, row, frame))
                       .ToList();
        }

        /// <summary>
        /// Reads one element row and adds its issues: those of its cells, in the layout's order of columns and one at
        /// most for each, then its H-02, which comes only when the Type, the two radii and the Turn gave none.
        /// </summary>
        private static Row ReadRow(Sheet sheet, int index, List<Issue> issues)
        {
            var row = new Row(index);
            // The Type and the Turn are read first, though their cells are checked in the layout's order: a cell names
            // a member of its column's choices, or nothing when it is blank or is no choice. What a radius must be
            // depends on the kind.
            row.Kind = Choice<ElementKind>(sheet.Column(sheet.TypeColumn), sheet.Raw(index, sheet.TypeColumn));
            row.Turn = Choice<Side>(sheet.Column(sheet.TurnColumn), sheet.Raw(index, sheet.TurnColumn));
            for (int c = 0; c < sheet.ColumnCount; c++)
            {
                // A column the sheet has not reads as blank in every row, and is not checked.
                if (!sheet.Has(c)) continue;
                object raw = sheet.Raw(index, c);
                SourceRef cell = sheet.Cell(index, c);
                // A blank No. is not C-02: H-05 names every blank one together, after the last row.
                if (c == sheet.NumberColumn && ValueRules.Blank(raw))
                {
                    row.NumberBlank = true;
                    continue;
                }
                Issue issue = ValueRules.Check(sheet.Column(c), raw, cell, RoadAxis);
                if (issue == null)
                    issue = ValueIssue(sheet, c, raw, cell, row.Kind == ElementKind.Straight);
                if (issue != null)
                {
                    issues.Add(issue);
                    // Every issue of a cell is an Error. H-02 is not judged beside one of the Type, a radius or the
                    // Turn.
                    row.HasError = true;
                    row.FieldsBad |= c == sheet.TypeColumn || c == sheet.StartColumn || c == sheet.EndColumn
                                     || c == sheet.TurnColumn;
                    continue;
                }
                // A number that gave no issue: a text would be C-01, and so would a bool. The No. and the Length are
                // never blank here, and a radius may be, and then stays so.
                if (c == sheet.NumberColumn) row.Number = (double)raw;
                else if (c == sheet.LengthColumn) row.Length = (double)raw;
                else if (raw is double number)
                {
                    if (c == sheet.StartColumn) row.StartRadius = number;
                    else if (c == sheet.EndColumn) row.EndRadius = number;
                }
            }

            if (!row.FieldsBad)
            {
                foreach (Issue issue in FieldsIssues(sheet, row))
                {
                    issues.Add(issue);
                    row.HasError |= issue.Severity == IssueSeverity.Error;
                }
            }
            return row;
        }

        /// <summary>
        /// What is left to the reader after <see cref="ValueRules"/> found nothing wrong with a number: H-03 for a
        /// length that is not greater than 0, and C-04 for a radius that is not greater than 0 or so small that its
        /// curvature is infinite. A straight's radii are ignored, so they are not impossible.
        /// </summary>
        private static Issue ValueIssue(Sheet sheet, int column, object raw, SourceRef cell, bool straight)
        {
            if (!(raw is double number)) return null;
            if (column == sheet.LengthColumn && !(number > 0.0))
            {
                return new Issue(Rules.ElementLength, IssueSeverity.Error, new[] { cell }, RoadAxis,
                                 new[] { IssueText.Pair("length", number) }, new[] { ValueRules.GoTo() });
            }
            bool radius = column == sheet.StartColumn || column == sheet.EndColumn;
            if (radius && !straight && (!(number > 0.0) || double.IsInfinity(1.0 / number)))
            {
                return new Issue(Rules.ValueImpossible, IssueSeverity.Error, new[] { cell }, RoadAxis,
                                 new[] { IssueText.Pair("field", "radius"), IssueText.Pair("value", number) },
                                 new[] { ValueRules.GoTo() });
            }
            return null;
        }

        /// <summary>
        /// H-02 for a row whose Type, radii and Turn gave no issue of a cell: one issue for each way they do not fit
        /// together, in the order of the design's cases. Two radii are equal when their curvatures are, as
        /// <see cref="HorizontalAlignment.Build"/> compares them.
        /// </summary>
        private static IEnumerable<Issue> FieldsIssues(Sheet sheet, Row row)
        {
            bool start = row.StartRadius.HasValue;
            bool end = row.EndRadius.HasValue;
            bool turn = row.Turn.HasValue;
            SourceRef startCell = sheet.Cell(row.Index, sheet.StartColumn);
            SourceRef endCell = sheet.Cell(row.Index, sheet.EndColumn);
            SourceRef turnCell = sheet.Cell(row.Index, sheet.TurnColumn);
            switch (row.Kind.Value)
            {
                case ElementKind.Straight:
                    if (start || end)
                    {
                        // Every cell that is given names a field that is ignored.
                        var given = new List<SourceRef>();
                        if (start) given.Add(startCell);
                        if (end) given.Add(endCell);
                        if (turn) given.Add(turnCell);
                        yield return Misfit(Misfits.StraightWithRadius, IssueSeverity.Warning, given,
                                            ValueRules.GoTo());
                    }
                    else if (turn)
                    {
                        yield return Misfit(Misfits.StraightWithTurn, IssueSeverity.Warning, new[] { turnCell },
                                            ValueRules.GoTo());
                    }
                    break;
                case ElementKind.Arc:
                    if (!start)
                    {
                        yield return Misfit(Misfits.ArcWithoutRadius, IssueSeverity.Error, new[] { startCell },
                                            ValueRules.GoTo());
                    }
                    if (!turn)
                    {
                        yield return Misfit(Misfits.ArcWithoutTurn, IssueSeverity.Error, new[] { turnCell },
                                            ValueRules.GoTo());
                    }
                    if (start && end && 1.0 / row.StartRadius.Value != 1.0 / row.EndRadius.Value)
                    {
                        // An arc has one radius, its start's: the fix clears End radius.
                        yield return Misfit(Misfits.ArcRadiiDiffer, IssueSeverity.Error, new[] { endCell },
                                            new FixSuggestion(SuggestionKind.SetCells,
                                                              new[] { new CellChange(endCell, null) }, null),
                                            ValueRules.GoTo());
                    }
                    break;
                case ElementKind.Clothoid:
                    SourceRef[] radii = Both(startCell, endCell);
                    if (!start && !end)
                    {
                        yield return Misfit(Misfits.ClothoidWithoutRadius, IssueSeverity.Error, radii,
                                            ValueRules.GoTo());
                    }
                    if (start && end && 1.0 / row.StartRadius.Value == 1.0 / row.EndRadius.Value)
                    {
                        // A clothoid with equal radii is an arc: the fix writes the layout's Arc to Type.
                        yield return Misfit(Misfits.ClothoidRadiiEqual, IssueSeverity.Error, radii,
                                            new FixSuggestion(SuggestionKind.SetCells,
                                                              new[] { new CellChange(sheet.Cell(row.Index,
                                                                  sheet.TypeColumn), sheet.Arc) },
                                                              new[] { IssueText.Pair("value", sheet.Arc) }),
                                            ValueRules.GoTo());
                    }
                    if (!turn)
                    {
                        yield return Misfit(Misfits.ClothoidWithoutTurn, IssueSeverity.Error, new[] { turnCell },
                                            ValueRules.GoTo());
                    }
                    break;
            }
        }

        /// <summary>
        /// Adds H-05, an Error that blocks the road axis: one issue with every No. cell that is blank, then one for
        /// each number that two good No. cells or more share, in the order of the first row that has it, with those
        /// cells. Each offers the same fix, which numbers every element row again in the sheet's order.
        /// </summary>
        /// <returns>Every number that is shared, so that no row that has one gives an element.</returns>
        private static HashSet<double> NumberIssues(Sheet sheet, List<Row> rows, List<Issue> issues)
        {
            var blank = new List<SourceRef>();
            // The good No. cells by their number. The numbers are kept in the order of their first row.
            var cellsOf = new Dictionary<double, List<SourceRef>>();
            var numbers = new List<double>();
            foreach (Row row in rows)
            {
                SourceRef cell = sheet.Cell(row.Index, sheet.NumberColumn);
                if (row.NumberBlank)
                    blank.Add(cell);
                else if (row.Number.HasValue)
                {
                    List<SourceRef> cells;
                    if (!cellsOf.TryGetValue(row.Number.Value, out cells))
                    {
                        cells = new List<SourceRef>();
                        cellsOf.Add(row.Number.Value, cells);
                        numbers.Add(row.Number.Value);
                    }
                    cells.Add(cell);
                }
            }

            var shared = new HashSet<double>();
            foreach (double number in numbers)
            {
                if (cellsOf[number].Count > 1)
                    shared.Add(number);
            }
            if (blank.Count > 0 || shared.Count > 0)
            {
                FixSuggestion renumber = Renumber(sheet, rows);
                if (blank.Count > 0)
                {
                    issues.Add(new Issue(Rules.ElementNumberBlankOrShared, IssueSeverity.Error, blank, RoadAxis,
                                         new[] { IssueText.Pair("reason", "blank") }, new[] { renumber }));
                }
                foreach (double number in numbers)
                {
                    if (shared.Contains(number))
                    {
                        issues.Add(new Issue(Rules.ElementNumberBlankOrShared, IssueSeverity.Error, cellsOf[number],
                                             RoadAxis,
                                             new[] { IssueText.Pair("reason", "shared"),
                                                     IssueText.Pair("number", number) },
                                             new[] { renumber }));
                    }
                }
            }
            return shared;
        }

        /// <summary>
        /// The fix of H-05: it numbers every element row again in the sheet's order, 1, 2, 3 and so on, each in its
        /// own No. cell.
        /// </summary>
        private static FixSuggestion Renumber(Sheet sheet, List<Row> rows)
        {
            var changes = new List<CellChange>();
            for (int i = 0; i < rows.Count; i++)
                changes.Add(new CellChange(sheet.Cell(rows[i].Index, sheet.NumberColumn), (double)(i + 1)));
            return new FixSuggestion(SuggestionKind.Renumber, changes, null);
        }

        /// <summary>
        /// The row's element in the core's math frame (design 4.1): its length as the cell gives it; a straight with
        /// no curvature whatever its radii and its turn hold; an arc with the curvature of its start radius at both
        /// ends; a clothoid from that of its start radius to that of its end radius. A blank radius is an infinite
        /// one, and gives no curvature for either turn.
        /// </summary>
        private static HorizontalElement Element(Sheet sheet, Row row, TableFrame frame)
        {
            double start = 0.0;
            double end = 0.0;
            if (row.Kind != ElementKind.Straight)
            {
                // An arc or a clothoid with an Error gives no element, so the turn is given, and an arc's start
                // radius with it.
                start = frame.CurvatureFromRadius(row.StartRadius ?? double.PositiveInfinity, row.Turn.Value);
                end = row.Kind == ElementKind.Arc
                    ? start
                    : frame.CurvatureFromRadius(row.EndRadius ?? double.PositiveInfinity, row.Turn.Value);
            }
            return new HorizontalElement(row.Kind.Value, row.Length, start, end, sheet.WholeRow(row.Index));
        }

        /// <summary>H-02: about the cells that do not fit, its reason as the data, and its fixes in order.</summary>
        private static Issue Misfit(string reason, IssueSeverity severity, IEnumerable<SourceRef> cells,
                                    params FixSuggestion[] fixes)
        {
            return new Issue(Rules.ElementFieldsDoNotFit, severity, cells,
                             severity == IssueSeverity.Error ? RoadAxis : null,
                             new[] { IssueText.Pair("reason", reason) }, fixes);
        }

        /// <summary>
        /// The cells of the two radii, for an issue about both: the whole row once when the sheet has neither column,
        /// since each of the two is then the whole row.
        /// </summary>
        private static SourceRef[] Both(SourceRef start, SourceRef end)
        {
            return start.Equals(end) ? new[] { start } : new[] { start, end };
        }

        /// <summary>
        /// The member of the column's choices that a cell names, or null when the cell is blank or names none: the
        /// cell is matched to the layout's choices trimmed and without case, as <see cref="ValueRules"/> matches it,
        /// and the choice names the member.
        /// </summary>
        private static T? Choice<T>(LayoutColumn column, object raw) where T : struct
        {
            if (ValueRules.Blank(raw)) return null;
            string text = ValueRules.Text(raw);
            foreach (string choice in column.Choices)
            {
                if (string.Equals(text, choice, StringComparison.OrdinalIgnoreCase))
                    return (T)Enum.Parse(typeof(T), choice);
            }
            return null;
        }

        /// <summary>
        /// Whether the column is a choice column whose every choice is the name of a member of the enum: T2's Type
        /// names the kinds of element, and its Turn the sides.
        /// </summary>
        private static bool NamesOf<T>(LayoutColumn column) where T : struct
        {
            return column.Type == LayoutColumnType.Choice
                   && column.Choices.All(choice => Enum.IsDefined(typeof(T), choice));
        }

        /// <summary>
        /// The place, among the layout's columns, of the first that the test holds for. A layout of T2 without the
        /// column is a programming error.
        /// </summary>
        private static int Place(LayoutTable layout, string what, Func<LayoutColumn, bool> test)
        {
            for (int c = 0; c < layout.Columns.Count; c++)
            {
                if (test(layout.Columns[c]))
                    return c;
            }
            throw new ArgumentException("The layout has no " + what + " column.", nameof(layout));
        }

        /// <summary>
        /// The places, among the layout's columns, of every column that the test holds for, in the layout's order.
        /// </summary>
        private static List<int> Places(LayoutTable layout, Func<LayoutColumn, bool> test)
        {
            var places = new List<int>();
            for (int c = 0; c < layout.Columns.Count; c++)
            {
                if (test(layout.Columns[c]))
                    places.Add(c);
            }
            return places;
        }

        /// <summary>
        /// T2 as the workbook holds it, with what each of the layout's columns is and where the sheet has it. Every
        /// cell the reader points at is made here: it names the table as the sheet spells it and the column as the
        /// layout does, and a column the sheet has not is the whole row.
        /// </summary>
        private sealed class Sheet
        {
            private readonly LayoutTable _layout;
            private readonly int[] _sheetOf;

            /// <summary>
            /// Creates the sheet. <paramref name="sheetOf"/> gives, for each of the layout's columns in the layout's
            /// order, the place of its header among the table's headers, or -1 when the column is missing.
            /// </summary>
            internal Sheet(LayoutTable layout, InputTable table, int[] sheetOf)
            {
                _layout = layout;
                Table = table;
                _sheetOf = sheetOf;

                // The six columns by what they hold (design 4.2.6). No. is the layout's key. Type and Turn are the
                // choice columns, told apart by the members their choices name. Length is the number every row must
                // give that the key does not, and the radii are the numbers a row may leave blank, the start radius
                // first.
                LayoutColumn key = layout.Column(layout.Key[0]);
                List<int> radii = Places(layout, column => column.Type == LayoutColumnType.Number && !column.Required);
                if (radii.Count < 2)
                    throw new ArgumentException("The layout has no two radius columns.", nameof(layout));
                NumberColumn = Place(layout, "No.", column => column == key);
                TypeColumn = Place(layout, "Type", NamesOf<ElementKind>);
                TurnColumn = Place(layout, "Turn", NamesOf<Side>);
                LengthColumn = Place(layout, "Length", column => column.Type == LayoutColumnType.Number
                                                                  && column.Required && column != key);
                StartColumn = radii[0];
                EndColumn = radii[1];
                // The layout's choice that names an arc: what a clothoid with equal radii is.
                Arc = layout.Columns[TypeColumn].Choices.Single(
                    choice => (ElementKind)Enum.Parse(typeof(ElementKind), choice) == ElementKind.Arc);
            }

            /// <summary>The table as the workbook holds it.</summary>
            internal InputTable Table { get; }

            /// <summary>
            /// The layout's choice that names an arc: what the fix of a clothoid with equal radii writes to Type.
            /// </summary>
            internal string Arc { get; }

            /// <summary>
            /// The place of the No. column among the layout's columns: the number that orders the elements.
            /// </summary>
            internal int NumberColumn { get; }

            /// <summary>The place of the Type column among the layout's columns: the element's kind.</summary>
            internal int TypeColumn { get; }

            /// <summary>The place of the Length column among the layout's columns: the element's length.</summary>
            internal int LengthColumn { get; }

            /// <summary>The place of the Start radius column among the layout's columns.</summary>
            internal int StartColumn { get; }

            /// <summary>The place of the End radius column among the layout's columns.</summary>
            internal int EndColumn { get; }

            /// <summary>
            /// The place of the Turn column among the layout's columns: the side the element turns to.
            /// </summary>
            internal int TurnColumn { get; }

            /// <summary>The number of the layout's columns, which is also that of the places above.</summary>
            internal int ColumnCount => _layout.Columns.Count;

            /// <summary>The number of rows in the sheet.</summary>
            internal int RowCount => Table.RowCount;

            /// <summary>Whether the sheet has the layout's column.</summary>
            internal bool Has(int column) => _sheetOf[column] >= 0;

            /// <summary>One of the layout's columns.</summary>
            internal LayoutColumn Column(int column) => _layout.Columns[column];

            /// <summary>
            /// A cell as <c>Value2</c> gave it; null, as for an empty cell, when the sheet has not the column.
            /// </summary>
            internal object Raw(int row, int column)
            {
                return _sheetOf[column] < 0 ? null : Table.Cell(row, _sheetOf[column]);
            }

            /// <summary>
            /// A cell of one of the layout's columns: the sheet's cell when it has the column, and the whole row when
            /// it has not.
            /// </summary>
            internal SourceRef Cell(int row, int column)
            {
                return new SourceRef(Table.Name, row, Has(column) ? _layout.Columns[column].Header : null);
            }

            /// <summary>The whole row: the source of the element the row gives.</summary>
            internal SourceRef WholeRow(int row)
            {
                return new SourceRef(Table.Name, row, null);
            }

            /// <summary>The whole table, for an issue about the table itself.</summary>
            internal SourceRef Whole => new SourceRef(Table.Name, -1, null);

            /// <summary>
            /// Whether every cell of the row is blank, the columns the sheet has not counting as blank.
            /// </summary>
            internal bool IsBlank(int row)
            {
                for (int c = 0; c < _sheetOf.Length; c++)
                {
                    if (_sheetOf[c] >= 0 && !ValueRules.Blank(Table.Cell(row, _sheetOf[c])))
                        return false;
                }
                return true;
            }
        }

        /// <summary>One element row as it was read, and what was found of it.</summary>
        private sealed class Row
        {
            internal Row(int index)
            {
                Index = index;
            }

            /// <summary>The row's place in the sheet, which is also the row of each of its cells.</summary>
            internal readonly int Index;

            /// <summary>
            /// Whether an Error was raised for the row alone: it gives no element. A Warning does not count.
            /// </summary>
            internal bool HasError;

            /// <summary>
            /// Whether the Type, a radius or the Turn has an issue of a cell: H-02 is not judged beside one.
            /// </summary>
            internal bool FieldsBad;

            /// <summary>The No. cell's number; null when the cell is blank or gave an issue.</summary>
            internal double? Number;

            /// <summary>Whether the No. cell is blank, which H-05 reports after the last row.</summary>
            internal bool NumberBlank;

            /// <summary>The kind the Type cell names; null when the cell is blank or is no choice.</summary>
            internal ElementKind? Kind;

            /// <summary>The Length cell's number.</summary>
            internal double Length;

            /// <summary>The Start radius cell's number; null for a blank cell, an infinite radius.</summary>
            internal double? StartRadius;

            /// <summary>The End radius cell's number; null for a blank cell, an infinite radius.</summary>
            internal double? EndRadius;

            /// <summary>The side the Turn cell names; null when the cell is blank or is no choice.</summary>
            internal Side? Turn;
        }
    }
}
