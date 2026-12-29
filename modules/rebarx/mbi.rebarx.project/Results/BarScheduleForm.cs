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
        /// <summary>The firm the form names at its top: the title block's legal owner. Empty until the project names one (#2592).</summary>
        internal string Detailer { get; }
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

        private static int PageCount(PileTypeSchedule type) => (type.Bars.Count + RowsPerPage - 1) / RowsPerPage;

        private static string PageReference(string drawing, int page, string revision) =>
            (drawing.Length == 0 ? "" : drawing + " ") + page.ToString("00", CultureInfo.InvariantCulture)
            + (string.IsNullOrEmpty(revision) ? "" : " " + revision);

        /// <summary>The first to last A4 page references for the A1 sheet, or null for no pages.</summary>
        internal static string References(PileTypeSchedule type, TitleBlock title, IReadOnlyList<Revision> revisions, int sheet)
        {
            int count = PageCount(type);
            if (count == 0) return null;
            string drawing = title.ScheduleNumber(type.Mark, sheet);
            string revision = revisions.LastOrDefault()?.Rev;
            string first = PageReference(drawing, 1, revision);
            return count == 1 ? first : first + " TO " + PageReference(drawing, count, revision);
        }

        /// <summary>
        /// The type's pages in order; none for a type with no bar, which <see cref="BbsSchedule.LeftOut"/> names with its reason.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="preferences">
        /// The settings the schedule was built with (<see cref="PileSchedule.Preferences"/>), never the ones typed: a rounding that is
        /// neither TRUE nor FALSE is the default there, and the form must say what the lengths were rounded to.
        /// </param>
        /// <param name="title">The project's title block.</param>
        /// <param name="revisions">The type's revisions, the newest last.</param>
        /// <param name="sheet">The number of the A1 sheet that has the type's bar schedule, or null for an undrawn type.</param>
        /// <param name="issues">The issues kept, which give each line its Rev (#1652); null for none, which leaves it blank.</param>
        internal static IReadOnlyList<BarScheduleForm> Of(PileTypeSchedule type, PilePreferences preferences, TitleBlock title,
                                                         IReadOnlyList<Revision> revisions, int? sheet, ScheduleIssues issues = null)
        {
            int count = PageCount(type);
            string drawing = title.ScheduleNumber(type.Mark, sheet);
            Revision latest = revisions.LastOrDefault();
            IReadOnlyList<ScheduleLine> lines = LinesOf(type);
            IReadOnlyList<string> revs = (issues ?? ScheduleIssues.None).Marks(lines, latest?.Rev);
            var pages = new List<BarScheduleForm>(count);
            for (int page = 1; page <= count; page++)
                pages.Add(new BarScheduleForm(type, preferences.RoundAsCode == true, title, latest, drawing, page, count, lines, revs));
            return pages.AsReadOnly();
        }

        private BarScheduleForm(PileTypeSchedule type, bool round, TitleBlock title, Revision latest, string drawing,
                                int page, int count, IReadOnlyList<ScheduleLine> lines, IReadOnlyList<string> revs)
        {
            Project = title.Project;
            Detailer = title.LegalOwner;
            Member = "PILE TYPE " + type.Mark;
            DrawnBy = title.DrawnBy;
            CheckedBy = title.CheckedBy;
            RevisionMark = latest?.Rev ?? "";
            RevisionDate = latest?.Date ?? "";
            Page = FormattableString.Invariant($"{page} OF {count}");
            Reference = PageReference(drawing, page, RevisionMark);

            bool known = type.PilesKnown();
            decimal total = 0;
            var rows = new List<IReadOnlyList<string>>();
            int start = (page - 1) * RowsPerPage;
            int end = Math.Min(start + RowsPerPage, type.Bars.Count);
            for (int i = start; i < end; i++)
            {
                ScheduleBar bar = type.Bars[i];
                if (known) total += (decimal)BbsSchedule.Kg(bar.KgTotal);
                // No shape RebarX bends has a D, E, F or R.
                rows.Add(Array.AsReadOnly(new[] { i == start ? Member : "", bar.Mark }.Concat(lines[i].Cells)
                                          .Concat(new[] { "", "", "", "", lines[i].Mass, revs[i] }).ToArray()));
            }
            Rows = rows.AsReadOnly();
            Total = known ? total.ToString(Format(Mass), CultureInfo.InvariantCulture) : "";
            Conformity = (round ? "THIS SCHEDULE COMPLIES WITH " : "SHAPE CODES AND STEEL NOTATION TO ")
                        + BarShapes.Name(type.ShapeReference) + ".";
            var notes = new List<string>();
            if (LeftOut(type) is string leftOut) notes.Add(leftOut);
            if (round) notes.AddRange(new[] { "* SPECIFIED IN MULTIPLES OF 5 mm", "\u2020 SPECIFIED IN MULTIPLES OF 25 mm" });
            Notes = notes.AsReadOnly();
        }

        /// <summary>The type's lines as the form prints them, in its order: what an issue keeps, and what the next one is compared with (#1652).</summary>
        internal static IReadOnlyList<ScheduleLine> LinesOf(PileTypeSchedule type)
        {
            bool known = type.PilesKnown();
            return type.Bars.Select(bar => new ScheduleLine(type.Mark, bar.Mark, new[]
            {
                BbsSchedule.Size(bar.Bar, bar.ShapeReference), known ? Number(3, bar.Piles) : "", Number(4, bar.PerPile),
                known ? Number(5, bar.Total) : "", Number(6, bar.Length), bar.ShapeCode, Number(8, bar.A), Number(9, bar.B), Number(10, bar.C),
            }, known ? Number(Mass, BbsSchedule.Kg(bar.KgTotal)) : "")).ToList().AsReadOnly();
        }

        /// <summary>
        /// The line that names what a finding left out of the schedule, so that nobody orders from it as if it were whole (#1839): the bar
        /// types (<see cref="PileTypeSchedule.Blocked"/>) and the ring zones (<see cref="PileTypeSchedule.RingZonesLeftOut"/>, #2975); null
        /// when it has them all.
        /// </summary>
        internal static string LeftOut(PileTypeSchedule type)
        {
            if (type.Blocked.Count == 0 && type.RingZonesLeftOut.Count == 0) return null;
            var names = type.Blocked.OrderBy(role => role)
                            .Select(role => role == BarRole.Longitudinal ? "LONGITUDINAL" : role == BarRole.Spiral ? "SPIRAL" : "RINGS").ToList();
            if (type.RingZonesLeftOut.Count > 0)
                names.Add(type.RingZonesLeftOut.Count == type.RingZones.Count ? "RINGS" : "THE RINGS " + Stretches(type.RingZonesLeftOut, "0.##").ToUpperInvariant());
            return "NOT IN THIS SCHEDULE: " + string.Join(", ", names) + ". SEE THE WARNINGS.";
        }

        // The printed schedule has no separator between the thousands, though the tables on the screen do (#1395).
        internal static string Format(int column) => BbsSchedule.Columns[column].NumberFormat.Replace("#,##0", "0");

        // The zones' levels, two that meet, as the line writes them, as one stretch: "from 0 to 3000 and from 6000 to 12000".
        internal static string Stretches(IEnumerable<RingZoneRow> zones, string format)
        {
            var stretches = new List<(double From, double To)>();
            foreach (RingZoneRow zone in zones)
            {
                int last = stretches.Count - 1;
                if (last >= 0 && zone.From <= stretches[last].To + 0.005) stretches[last] = (stretches[last].From, Math.Max(stretches[last].To, zone.To));
                else stretches.Add((zone.From, zone.To));
            }
            return string.Join(" and ", stretches.Select(s => "from " + s.From.ToString(format, CultureInfo.InvariantCulture)
                                                                 + " to " + s.To.ToString(format, CultureInfo.InvariantCulture)));
        }

        private static string Number(int column, double? value) =>
            value?.ToString(Format(column), CultureInfo.InvariantCulture) ?? "";
    }
}
