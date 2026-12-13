using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace Platform.Tests.Editing
{
    /// <summary>Result sheets shaped as RebarX's BBS page draws them (docs/rebarx/pages/2026-12-12-bbs-drawn).</summary>
    internal static class Bbs
    {
        public const string Title = "RebarX results";
        public const string Note = "Written by RebarX and rewritten whole at each press. Edits here are lost.";
        public static readonly string Input = "0123456789abcdef".PadRight(64, 'a');
        public static readonly string Output = "fedcba9876543210".PadRight(64, 'b');
        public static readonly DateTimeOffset Calculated = new DateTimeOffset(2026, 12, 13, 9, 30, 15, TimeSpan.FromHours(2));

        public static CellValue N(double value) => CellValue.FromNumber(value);

        public static CellValue T(string value) => CellValue.FromText(value);

        public static readonly CellValue E = CellValue.Empty;

        public static IReadOnlyList<CellValue> Row(params CellValue[] cells) => cells;

        /// <summary>The further version the BBS page's stamp carries after the module and calculation versions.</summary>
        public static readonly IReadOnlyList<string> Layout = new[] { "table layout 1" };

        public static ResultStamp Stamp(params KeyValuePair<string, string>[] moduleRows) =>
            new ResultStamp(Title, Calculated, Input, "0.1.0", 1, "Piles.xlsx", Note, Layout, moduleRows);

        /// <summary>A table of a text Member column and a number Mass column, with a total row when asked.</summary>
        public static ResultTable Table(string name, int rows, bool total = false)
        {
            var columns = new[] { new ResultColumn("Member", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number, "0.0") };
            List<IReadOnlyList<CellValue>> body = Enumerable.Range(1, rows).Select(i => Row(T("P" + i), N(i * 10.5))).ToList();
            return new ResultTable(name, columns, body, total ? Row(T("Total"), N(body.Count * 10.5)) : null);
        }

        /// <summary>The BBS sheet: a summary, the schedule, then the masses by bar size and by pile type, each with a total row.</summary>
        public static ResultSheet BbsSheet(int summaryLines = 2, int scheduleRows = 10, int bySize = 2, int byType = 3, ResultStamp stamp = null,
                                        string name = "RebarX BBS")
        {
            return new ResultSheet(name, stamp ?? Stamp(), new[]
            {
                new ResultBlock("Summary", Enumerable.Range(1, summaryLines).Select(i => "Line " + i).ToList()),
                new ResultBlock("Bar bending schedule", new[] { "Lengths and dimensions in mm; masses in kg." }, Table("RebarX_BBS", scheduleRows)),
                new ResultBlock("Mass by bar size", null, Table("RebarX_MassBySize", bySize, total: true)),
                new ResultBlock("Mass by pile type", null, Table("RebarX_MassByType", byType, total: true)),
            });
        }

        /// <summary>The Value2 of A1:C6 of a sheet that carries the stamp, as Excel gives it back: a 1-based object[,].</summary>
        public static object[,] StampValue2(ResultStamp stamp, string output = null)
        {
            string[,] cells = stamp.Cells(output ?? Output);
            return Sheet.Block(Enumerable.Range(0, ResultStampRead.Rows).Select(r => new object[] { cells[r, 0], cells[r, 1], cells[r, 2] }).ToArray());
        }

        /// <summary>The same Value2 with one cell changed, counted from A1 as row 1, column 1.</summary>
        public static object[,] With(object[,] value2, int row, int column, object value)
        {
            var copy = (object[,])value2.Clone();
            copy[row, column] = value;
            return copy;
        }
    }
}
