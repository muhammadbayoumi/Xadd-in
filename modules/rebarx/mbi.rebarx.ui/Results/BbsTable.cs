using System.Linq;
using mbi.platform.editing;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The bar bending schedule's table as the window reads it back (R4 step 2d, #1097): the table Calculate writes on the
    /// sheet "RebarX BBS" (<see cref="RebarXBbs"/>), which the Bar schedule page shows. Its columns are the write's, from the
    /// one source, <see cref="BbsSchedule.Columns"/>: one for each, in their order, a text column read as text and a number
    /// column as a number with the format the sheet shows it in. No column is required, as the schedule leaves A, B and C
    /// blank where a shape has none. The key is Bar mark, which the schedule never repeats: a type's mark, a hyphen and the
    /// bar's number, and a mark typed twice is left out. It is none of RebarX's input tables (<see cref="RebarXTables.All"/>):
    /// the window reads it and never writes it.
    /// </summary>
    internal static class BbsTable
    {
        /// <summary>The schedule's table, <c>RebarX_BBS</c>, on the sheet "RebarX BBS".</summary>
        internal static TableSchema Schema { get; } = new TableSchema(
            BbsSchedule.TableName, BbsSchedule.TableName,
            new[] { BbsSchedule.Columns[1].Header },
            BbsSchedule.Columns.Select(Column).ToArray(),
            new TableSheetLayout(RebarXBbs.SheetName));

        // A column of the write as the read takes it: a text column has no number format, as its "@" is the write's alone.
        private static ColumnSpec Column(ResultColumn column) =>
            column.Kind == ResultColumnKind.Number
                ? new ColumnSpec(column.Header, ColumnType.Number, required: false, unit: UnitMock(column.Header), numberFormat: column.NumberFormat)
                : new ColumnSpec(column.Header, ColumnType.Text, required: false);

        // #1377's mock, round 2: the units the sheet's own line gives (RebarXBbs.Units: "Lengths and dimensions in mm; masses in
        // kg. For shape 77, A is the outside diameter, B the pitch and C the turns."), in the header as Q2 A draws them. C takes
        // none, as it holds turns for shape 77 and millimetres for the rest. The editor shows a unit only while the mock draws Q2 A.
        private static string UnitMock(string header)
        {
            switch (header)
            {
                case "Length":
                case "A":
                case "B":
                    return "mm";
                case "Mass":
                    return "kg";
                default:
                    return null;
            }
        }
    }
}
