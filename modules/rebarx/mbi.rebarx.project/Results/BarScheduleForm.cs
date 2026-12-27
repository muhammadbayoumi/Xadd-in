using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>One page of a pile type's detailed bar schedule, BS 8666:2020 Figure 1.</summary>
    internal sealed class BarScheduleForm
    {
        private const int RowsPerPage = 21;
        private const int Mass = 11; // Index in BbsSchedule.Columns, before the four extra dimensions.

        internal static IReadOnlyList<(string Header, int WidthMm)> Columns { get; } = Array.AsReadOnly(new[]
        {
            ("MEMBER", 25), ("BAR\nMARK", 9), ("TYPE\nAND\nSIZE", 9), ("NO\nOF\nMBRS", 9),
            ("NO\nIN\nEACH", 9), ("TOTAL\nNO", 9), ("LENGTH\nOF EACH\nBAR \u2020\nmm", 13), ("SHAPE\nCODE", 13),
            ("A*\nmm", 12), ("B*\nmm", 12), ("C*\nmm", 12), ("D*\nmm", 12), ("E*\nmm", 12),
            ("F*\nmm", 12), ("R*\nmm", 12), ("WEIGHT\n(kg)", 13), ("REV", 6)
        });

        internal string Project { get; }
        internal string Member { get; }
        internal string DrawnBy { get; }
        internal string CheckedBy { get; }
        internal string RevisionMark { get; }
        internal string RevisionDate { get; }
        internal string Page { get; }
        internal string Reference { get; }
        internal string Level => "";
        internal string PourNumber => "";
        internal string JobNumber => "";
        internal string DatePrepared => "";
        internal string Status => "";

        internal IReadOnlyList<IReadOnlyList<string>> Rows { get; }
        internal string Total { get; }
        internal string Conformity { get; }
        internal IReadOnlyList<string> Notes { get; }
        internal IReadOnlyList<string> StatusLegend { get; } = Array.AsReadOnly(new[] { "P PRELIMINARY", "T TENDER", "C CONSTRUCTION" });

        internal static IReadOnlyList<BarScheduleForm> Of(PileTypeSchedule type, PilePreferences preferences, TitleBlock title,
                                                         IReadOnlyList<Revision> revisions, int sheet)
        {
            int count = (type.Bars.Count + RowsPerPage - 1) / RowsPerPage;
            string drawing = title.DrawingNumber(type.Mark, sheet);
            Revision latest = revisions.LastOrDefault();
            var pages = new List<BarScheduleForm>(count);
            for (int page = 1; page <= count; page++)
                pages.Add(new BarScheduleForm(type, preferences.RoundAsCode == true, title, latest, drawing, page, count));
            return pages.AsReadOnly();
        }

        private BarScheduleForm(PileTypeSchedule type, bool round, TitleBlock title, Revision latest, string drawing,
                                int page, int count)
        {
            Project = title.Project;
            Member = "PILE TYPE " + type.Mark;
            DrawnBy = title.DrawnBy;
            CheckedBy = title.CheckedBy;
            RevisionMark = latest?.Rev ?? "";
            RevisionDate = latest?.Date ?? "";
            Page = FormattableString.Invariant($"{page} OF {count}");
            Reference = drawing + " " + page.ToString("00", CultureInfo.InvariantCulture)
                      + (RevisionMark.Length == 0 ? "" : " " + RevisionMark);

            bool known = type.PilesKnown();
            decimal total = 0;
            var rows = new List<IReadOnlyList<string>>();
            int start = (page - 1) * RowsPerPage;
            int end = Math.Min(start + RowsPerPage, type.Bars.Count);
            for (int i = start; i < end; i++)
            {
                ScheduleBar bar = type.Bars[i];
                double? weight = known ? BbsSchedule.Kg(bar.KgTotal) : (double?)null;
                total += (decimal)weight.GetValueOrDefault();
                rows.Add(Array.AsReadOnly(new[]
                {
                    i == start ? Member : "", bar.Mark, BbsSchedule.Size(bar.Bar, bar.ShapeReference),
                    known ? Number(3, bar.Piles) : "", Number(4, bar.PerPile), known ? Number(5, bar.Total) : "",
                    Number(6, bar.Length), bar.ShapeCode, Number(8, bar.A), Number(9, bar.B), Number(10, bar.C),
                    "", "", "", "", Number(Mass, weight), ""
                }));
            }
            Rows = rows.AsReadOnly();
            Total = known ? total.ToString(BbsSchedule.Columns[Mass].NumberFormat, CultureInfo.InvariantCulture) : "";
            Conformity = (round ? "THIS SCHEDULE COMPLIES WITH " : "SHAPE CODES AND STEEL NOTATION TO ")
                        + BarShapes.Name(type.ShapeReference) + ".";
            Notes = Array.AsReadOnly(round
                ? new[] { "* SPECIFIED IN MULTIPLES OF 5 mm", "\u2020 SPECIFIED IN MULTIPLES OF 25 mm" }
                : Array.Empty<string>());
        }

        private static string Number(int column, double? value) =>
            value?.ToString(BbsSchedule.Columns[column].NumberFormat, CultureInfo.InvariantCulture) ?? "";
    }
}
