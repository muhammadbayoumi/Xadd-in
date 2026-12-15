using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>Lists of choices as an in-cell list takes them (design 4.2.3).</summary>
    public static class ChoiceLists
    {
        /// <summary>
        /// The longest list Excel takes typed into a validation rule, in characters, as the export engine has it
        /// (<c>mbiXaddin/Infrastructure/Engines/ExportEngine.cs</c>, <c>ApplyListDropdown</c>).
        /// </summary>
        public const int MaxInlineLength = 255;

        /// <summary>
        /// The text of an in-cell list of these choices, as the export engine's inline lists are written (design 4.2.3):
        /// the choices in their order, as written, joined by a comma. <c>null</c> when there is none to set, because there
        /// are no choices, a choice holds a comma, the first choice starts with <c>=</c> (Excel would read the list as a
        /// formula), or the text is longer than <see cref="MaxInlineLength"/>. The list is a typing aid only: the column's
        /// check is the guard (design 4.2.3).
        /// </summary>
        /// <param name="choices">The column's choices.</param>
        /// <exception cref="ArgumentNullException"><paramref name="choices"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="choices"/> holds a missing choice.</exception>
        public static string Inline(IReadOnlyList<string> choices)
        {
            if (choices == null) throw new ArgumentNullException(nameof(choices));
            if (choices.Any(c => c == null)) throw new ArgumentException("A choice is missing.", nameof(choices));
            if (choices.Count == 0) return null;

            // A comma separates the items of an in-cell list, so a choice holding one cannot be typed into it; and a list
            // that starts with '=' is read by Excel as a formula, not as typed choices.
            if (choices.Any(c => c.IndexOf(',') >= 0)) return null;
            if (choices[0].StartsWith("=", StringComparison.Ordinal)) return null;

            string list = string.Join(",", choices);
            return list.Length > MaxInlineLength ? null : list;
        }
    }

    /// <summary>One column of a table as it is created (design 4.2.3, 4.2.7 step 2).</summary>
    public sealed class ColumnDraft
    {
        internal ColumnDraft(int column, string header, string numberFormat, double? width, string choiceList,
                             bool choiceListLeftOut)
        {
            Column = column;
            Header = header;
            NumberFormat = numberFormat;
            Width = width;
            ChoiceList = choiceList;
            ChoiceListLeftOut = choiceListLeftOut;
        }

        /// <summary>The sheet's column, 1 for column A.</summary>
        public int Column { get; }

        /// <summary>The header written in the header row.</summary>
        public string Header { get; }

        /// <summary>The number format set on the column's body, or <c>null</c> to keep Excel's General.</summary>
        public string NumberFormat { get; }

        /// <summary>The column's width in Excel's column-width units, from 1 to 255, or <c>null</c> to fit the column to its header.</summary>
        public double? Width { get; }

        /// <summary>The in-cell list set on the column's body, as <see cref="ChoiceLists.Inline"/> gives it, or <c>null</c> for none.</summary>
        public string ChoiceList { get; }

        /// <summary>
        /// Whether the column has choices but gets no in-cell list, because <see cref="ChoiceLists.Inline"/> cannot write
        /// them (a choice holds a comma, or the list is too long); the caller reports it rather than leave it unsaid.
        /// </summary>
        public bool ChoiceListLeftOut { get; }
    }

    /// <summary>
    /// The sheet a module's table is created on, every value decided (design 4.2.2, 4.2.7 step 2): its name, the title
    /// and description lines, the table's name and header row, each column, and where the panes are frozen.
    /// </summary>
    public sealed class TableSheetDraft
    {
        private TableSheetDraft(TableSchema schema)
        {
            SheetName = schema.Layout.SheetName;
            TableName = schema.DefaultName;
            Title = schema.Layout.Title;
            TitleRow = TableSheetLayout.TitleRow;
            Description = schema.Layout.Description;
            DescriptionRow = TableSheetLayout.DescriptionRow;
            HeaderRow = TableSheetLayout.HeaderRow;
            FirstBodyRow = TableSheetLayout.HeaderRow + 1;
            FreezeAnchor = "A" + FirstBodyRow.ToString(CultureInfo.InvariantCulture);
            Columns = schema.Columns.Select((spec, i) => Draft(spec, i + 1)).ToList().AsReadOnly();
        }

        /// <summary>The sheet's name.</summary>
        public string SheetName { get; }

        /// <summary>The Excel table's name.</summary>
        public string TableName { get; }

        /// <summary>The title line, or <c>null</c> when the layout has none.</summary>
        public string Title { get; }

        /// <summary>The row of the title line, in column A.</summary>
        public int TitleRow { get; }

        /// <summary>The description line, or <c>null</c> when the layout has none.</summary>
        public string Description { get; }

        /// <summary>The row of the description line, in column A.</summary>
        public int DescriptionRow { get; }

        /// <summary>The table's header row.</summary>
        public int HeaderRow { get; }

        /// <summary>The first row of the table's body, right under its header row.</summary>
        public int FirstBodyRow { get; }

        /// <summary>The cell the panes are frozen at: every row above it stays in view, and no column is frozen.</summary>
        public string FreezeAnchor { get; }

        /// <summary>The table's columns, in the schema's order, from column A.</summary>
        public IReadOnlyList<ColumnDraft> Columns { get; }

        /// <summary>
        /// Drafts the sheet a table is created on (design 4.2.2, 4.2.7 step 2), from its schema alone: the rows from
        /// <see cref="TableSheetLayout"/>, each column's format and width as the schema gives them, and an in-cell list
        /// for each column with choices that <see cref="ChoiceLists.Inline"/> can write. It reads nothing and writes nothing.
        /// </summary>
        /// <param name="schema">The table's schema.</param>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> is null.</exception>
        public static TableSheetDraft For(TableSchema schema)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            return new TableSheetDraft(schema);
        }

        private static ColumnDraft Draft(ColumnSpec spec, int column)
        {
            string list = ChoiceLists.Inline(spec.Choices);
            return new ColumnDraft(column, spec.Header, spec.NumberFormat, spec.Width, list,
                                   choiceListLeftOut: list == null && spec.Choices.Count > 0);
        }
    }
}
