using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using static mbi.platform.editing.PrintedAlignment;
using static mbi.platform.editing.PrintedBorder;

namespace mbi.rebarx.ui.results
{
    /// <summary>One workbook sheet for all the A4 pages of a pile type.</summary>
    internal static class BarScheduleSheet
    {
        internal static string NameOf(string mark, ISet<string> used)
        {
            var chars = mark.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (char.IsSurrogatePair(mark, i)) { i++; continue; }
                if (char.IsSurrogate(c) || char.IsControl(c) || @":\/?*[]".Contains(c) || (i == 0 && c == '\'')) chars[i] = '-';
            }
            for (int n = 1; ; n++)
            {
                string suffix = (n == 1 ? "" : " " + n.ToString(CultureInfo.InvariantCulture)) + " bar schedule";
                int length = Math.Min(chars.Length, 31 - suffix.Length);
                if (length > 0 && char.IsHighSurrogate(chars[length - 1])) length--;
                string name = new string(chars, 0, length) + suffix;
                if (used.Add(name)) return name;
            }
        }

        internal static PrintedSheet Of(string name, IReadOnlyList<BarScheduleForm> pages)
        {
            var cells = new List<PrintedCell>();
            var heights = new List<double>();
            foreach (var page in pages)
            {
                int offset = heights.Count;
                for (int r = 1; r <= 35; r++) heights.Add(r <= 7 ? 5 : r == 8 ? 15 : r <= 29 ? 10 : 4.5);
                // The full width is covered on each row. Both sides of a shared rule have the same weight.
                void Put(int row, int from, int to, string text = "", PrintedAlignment align = Left, string format = null, bool box = false)
                {
                    bool detailer = row == 1 && from == 1;
                    var range = new SheetRange(offset + row, offset + (detailer ? 2 : row), from, to);
                    var value = string.IsNullOrEmpty(text) ? CellValue.Empty : format == null ? CellValue.FromText(text)
                        : CellValue.FromNumber(double.Parse(text, CultureInfo.InvariantCulture));
                    PrintedBorder edge = box || (row >= 8 && row <= 29) ? Thin : None;
                    cells.Add(new PrintedCell(range, value, detailer ? 10 : 7.5, format, align, row == 8,
                        from == 1 ? Thick : edge, row == 1 || row == 8 || row == 9 || row == 30 ? Thick : edge,
                        to == 17 ? Thick : edge, row == 7 || row == 8 || row == 29 || row == 35 ? Thick : edge));
                }

                Put(1, 1, 12, page.Detailer);
                Put(1, 13, 17);
                Put(3, 1, 6, "PROJECT: " + page.Project);
                Put(4, 1, 6, "MEMBER: " + page.Member);
                Put(5, 1, 6, "LEVEL: " + page.Level);
                Put(6, 1, 6, "POUR NO: " + page.PourNumber);
                Put(3, 7, 12, "JOB NO: " + page.JobNumber);
                Put(4, 7, 12, "DATE PREPARED: " + page.DatePrepared);
                Put(5, 7, 12, "DATE REVISED: " + page.RevisionDate);
                Put(6, 7, 12, "PREPARED BY: " + page.DrawnBy);
                var labels = new[] { "DRAWING NO:", "SHEET NO:", "REVISION:", "CHECKED BY:", "STATUS:" };
                var values = new[] { page.Reference, page.Page, page.RevisionMark, page.CheckedBy, page.Status };
                for (int i = 0; i < labels.Length; i++)
                {
                    Put(i + 2, 13, 14, labels[i], Right);
                    Put(i + 2, 15, 17, values[i], Centre, box: true);
                }
                Put(7, 1, 17);

                string mass = BbsSchedule.Columns[11].NumberFormat;
                for (int col = 1; col <= 17; col++)
                {
                    Put(8, col, col, BarScheduleForm.Columns[col - 1].Header, Centre);
                    // D to R are spare dimensions. The form currently leaves all four blank.
                    string format = col == 16 ? mass : col >= 12 && col <= 15 ? BbsSchedule.Columns[8].NumberFormat
                        : col >= 4 && col <= 11 && col != 8 ? BbsSchedule.Columns[col - 1].NumberFormat : null;
                    for (int i = 0; i < 21; i++)
                        Put(i + 9, col, col, i < page.Rows.Count ? page.Rows[i][col - 1] : "", col == 1 ? Left : Centre, format);
                }
                Put(30, 1, 12);
                Put(30, 13, 15, "PAGE TOTAL", Right);
                Put(30, 16, 16, page.Total, Centre, mass);
                Put(30, 17, 17);
                Put(31, 1, 10, page.Conformity);
                Put(31, 11, 17, "STATUS:");
                for (int i = 0; i < 3; i++)
                {
                    Put(i + 32, 1, 10, page.Notes.ElementAtOrDefault(i));
                    Put(i + 32, 11, 17, page.StatusLegend[i]);
                }
                Put(35, 1, 17);
            }
            return new PrintedSheet(name, "Segoe UI", BarScheduleForm.Columns.Select(c => (double)c.WidthMm).ToArray(),
                heights, cells, Enumerable.Repeat(35, pages.Count).ToArray(), 5, 5);
        }
    }
}
