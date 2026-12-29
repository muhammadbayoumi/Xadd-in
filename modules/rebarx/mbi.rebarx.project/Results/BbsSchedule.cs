using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>A pile type the BBS leaves out, as it has no bars, and the rule ids of what left them out (#1839).</summary>
    public sealed class BbsLeftOut
    {
        internal BbsLeftOut(string mark, IList<string> ruleIds)
        {
            Mark = mark;
            RuleIds = new ReadOnlyCollection<string>(ruleIds);
        }

        /// <summary>The type's mark, as the core gives it.</summary>
        public string Mark { get; }

        /// <summary>The rule ids of the issues that left its bars out, each once, in the order of the core's issues.</summary>
        public IReadOnlyList<string> RuleIds { get; }
    }

    /// <summary>
    /// The bar bending schedule of the BBS sheet (plan #310, part R3, task 2). Each pile type is written with the bars
    /// it has, those of a type whose bars run into each other too (the owner's rule on #1839, in place of #310
    /// issuecomment-7651189388, answer 1's whole or left out); a type with none is left out. The bar marks are the core's,
    /// one series per type (answer 2), and the columns are the owner's (answer 3).
    /// </summary>
    public sealed class BbsSchedule
    {
        /// <summary>The Excel table's name.</summary>
        public const string TableName = "RebarX_BBS";

        private BbsSchedule(PileInput input, PileSchedule schedule, IList<PileTypeSchedule> written, IList<BbsLeftOut> leftOut,
                            ResultTable table)
        {
            Input = input;
            Schedule = schedule;
            Written = new ReadOnlyCollection<PileTypeSchedule>(written);
            LeftOut = new ReadOnlyCollection<BbsLeftOut>(leftOut);
            Table = table;
        }

        /// <summary>The schedule this BBS was written from, so a table built from the BBS reads the same schedule.</summary>
        public PileSchedule Schedule { get; }

        /// <summary>The input the schedule was built from, with the platform's findings; null for a BBS of a schedule alone.</summary>
        public PileInput Input { get; }

        /// <summary>
        /// Whether the schedule is partial: the core left something typed out of it, by an Error or a Warning
        /// (<see cref="PileSchedule.IsComplete"/>; a value only replaced leaves nothing out, #1839), or one of the platform's
        /// findings in the input is an Error (<see cref="PileInput.IsWarning"/>). The summary's complete line and the mass
        /// tables' totals both read it (#310 issuecomment-7651189388, answer 1).
        /// </summary>
        public bool IsPartial => !Schedule.IsComplete || (Input != null && Input.HasError);

        /// <summary>The types written, in the schedule's order.</summary>
        public IReadOnlyList<PileTypeSchedule> Written { get; }

        /// <summary>
        /// The types left out, in the schedule's order: those with no bars, where a bar type was left out.
        /// </summary>
        public IReadOnlyList<BbsLeftOut> LeftOut { get; }

        /// <summary>The table: one row for each bar of the types written, type by type, each type's bars in mark order.</summary>
        public ResultTable Table { get; }

        /// <summary>
        /// The columns, in the owner's order: Member, Bar mark, Type and size, No. of members, No. in each, Total no., Length,
        /// Shape code, A, B, C and Mass. Lengths and dimensions are in mm, except C, which for shape 77 is the number of
        /// turns; the mass is in kg.
        /// </summary>
        public static IReadOnlyList<ResultColumn> Columns { get; } = Array.AsReadOnly(new[]
        {
            new ResultColumn("Member", ResultColumnKind.Text),
            new ResultColumn("Bar mark", ResultColumnKind.Text),
            new ResultColumn("Type and size", ResultColumnKind.Text),
            new ResultColumn("No. of members", ResultColumnKind.Number, "#,##0"),
            new ResultColumn("No. in each", ResultColumnKind.Number, "#,##0"),
            new ResultColumn("Total no.", ResultColumnKind.Number, "#,##0"),
            new ResultColumn("Length", ResultColumnKind.Number, "#,##0"),
            new ResultColumn("Shape code", ResultColumnKind.Text),
            new ResultColumn("A", ResultColumnKind.Number, "#,##0"),
            new ResultColumn("B", ResultColumnKind.Number, "#,##0"),
            new ResultColumn("C", ResultColumnKind.Number, "0.00"),
            new ResultColumn("Mass", ResultColumnKind.Number, "#,##0.0"),
        });

        /// <summary>
        /// Splits the schedule's types into those written and those left out, and builds the table of those written. A type
        /// is left out when a bar type of it is (<see cref="PileTypeSchedule.Blocked"/>) and it has no other bars. Its rule ids
        /// are <see cref="NotCalculated"/>'s.
        /// </summary>
        /// <remarks>
        /// A BBS of a schedule alone has no input, so its <see cref="IsPartial"/> reads the core's issues only and the summary
        /// refuses it. The sheet builds its BBS from the input (<see cref="Of(PileInput)"/>); this one serves the tests of the
        /// split, which build their schedules in code.
        /// </remarks>
        public static BbsSchedule Of(PileSchedule schedule)
        {
            if (schedule == null) throw new ArgumentNullException(nameof(schedule));
            return Of(null, schedule);
        }

        /// <summary>
        /// Builds the schedule of the input's project and splits it as <see cref="Of(PileSchedule)"/> does, keeping the input,
        /// so the summary reads the findings of the very input the schedule was built from.
        /// </summary>
        public static BbsSchedule Of(PileInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            return Of(input, PileSchedule.Build(input.Project));
        }

        // A type with nothing to write, as an Error or a Warning left all of its bars out.
        internal static bool LeavesOut(PileTypeSchedule type) => type.Blocked.Count > 0 && type.Bars.Count == 0;

        /// <summary>The type of the schedule with a mark, null for none, for the words of its findings: which of its bars are made (#1904).</summary>
        internal static Func<string, PileTypeSchedule> TypeOf(PileSchedule schedule)
        {
            Dictionary<string, PileTypeSchedule> types = schedule.Types.GroupBy(t => t.Mark, PileMarks.Comparer).ToDictionary(g => g.Key, g => g.First(), PileMarks.Comparer);
            return mark => types.TryGetValue(mark, out PileTypeSchedule type) ? type : null;
        }

        private static BbsSchedule Of(PileInput input, PileSchedule schedule)
        {

            var written = new List<PileTypeSchedule>();
            var leftOut = new List<BbsLeftOut>();
            foreach (PileTypeSchedule type in schedule.Types)
            {
                if (LeavesOut(type)) leftOut.Add(new BbsLeftOut(type.Mark, NotCalculated(schedule, type)));
                else written.Add(type);
            }

            var rows = new List<IReadOnlyList<CellValue>>();
            foreach (PileTypeSchedule type in written)
            {
                foreach (ScheduleBar bar in type.Bars)
                    rows.Add(Row(type, bar));
            }
            return new BbsSchedule(input, schedule, written, leftOut, new ResultTable(TableName, Columns, rows));
        }

        /// <summary>
        /// A bar size as the sheet writes it: the reference's steel letter and the diameter in mm, as the BBS page the owner
        /// answered drew it (#310 issuecomment-7651189388, answer 3). In BS 8666:2005 the letter is H (Table 1, grade B500A,
        /// B500B or B500C), so a 25 mm bar reads H25 (#669 issuecomment-7799899845).
        /// </summary>
        /// <param name="bar">The bar diameter, mm.</param>
        /// <param name="reference">The project's bar-shapes reference.</param>
        public static string Size(double bar, BarShapeReference reference) =>
            BarShapes.SteelLetter(reference) + bar.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// A mass as the sheet prints it, in kg to 0.1, half up as Excel shows it: the value goes through decimal, which keeps
        /// Excel's 15 significant digits, so a mass stored as 0.1499999… prints and sums as 0.2 there and here alike. Every
        /// Mass cell holds this value and every total sums such values, so a checker who adds a column gets the printed total
        /// (#659, the owner's answer #610 issuecomment-7799089586).
        /// </summary>
        public static double Kg(double kg) => (double)Math.Round((decimal)kg, 1, MidpointRounding.AwayFromZero);

        /// <summary>
        /// The rule ids of what a pile type's masses lack, each once, in the order of the core's issues: a bar type left out
        /// (<see cref="Issue.Blocks"/>), a ring zone with no room (F-01), and a pile count that cannot be used (V-01), which
        /// leaves its Mass empty. Empty for a type whose masses are whole.
        /// </summary>
        internal static IList<string> NotCalculated(PileSchedule schedule, PileTypeSchedule type)
        {
            return schedule.Issues
                         .Where(i => LeavesBarsOut(i, type.Mark)
                                     || Names(i, type.Mark)
                                        && (i.RuleId == PileRules.NoRoom
                                            || i.RuleId == PileRules.ValueImpossible && !type.PilesKnown()
                                               && i.Cells.Any(c => c.Table == PileTables.Types && c.Column == PileTables.PileCount)))
                         .Select(i => i.RuleId)
                         .Distinct(StringComparer.Ordinal)
                         .ToList();
        }

        /// <summary>
        /// Whether <paramref name="issue"/>, an Error or a Warning, leaves out an output of the pile type
        /// <paramref name="mark"/>: one of its blocks names the type, or every type (a null subject). The window counts it in the
        /// type's Checks (#1378 part 2).
        /// </summary>
        internal static bool Stops(Issue issue, string mark) =>
            issue.Blocks.Any(b => b.Subject == null || PileMarks.Comparer.Equals(b.Subject, mark));

        // Whether it leaves out bars of the type: the key plan is no bars.
        private static bool LeavesBarsOut(Issue issue, string mark) =>
            issue.Blocks.Any(b => b.Kind != OutputKind.KeyPlan && (b.Subject == null || PileMarks.Comparer.Equals(b.Subject, mark)));

        private static bool Names(Issue issue, string mark) =>
            issue.Data.TryGetValue("type", out string named) && PileMarks.Comparer.Equals(PileMarks.Normalize(named), mark);

        // The numbers for all the type's piles are empty where the number of piles is not known (#1839).
        private static IReadOnlyList<CellValue> Row(PileTypeSchedule type, ScheduleBar bar)
        {
            bool known = type.PilesKnown();
            return new[]
            {
                CellValue.FromText(type.Mark),
                CellValue.FromText(bar.Mark),
                CellValue.FromText(Size(bar.Bar, bar.ShapeReference)),
                known ? CellValue.FromNumber(bar.Piles) : CellValue.Empty,
                CellValue.FromNumber(bar.PerPile),
                known ? CellValue.FromNumber(bar.Total) : CellValue.Empty,
                CellValue.FromNumber(bar.Length),
                CellValue.FromText(bar.ShapeCode),
                Optional(bar.A),
                Optional(bar.B),
                Optional(bar.C),
                known ? CellValue.FromNumber(Kg(bar.KgTotal)) : CellValue.Empty,
            };
        }

        private static CellValue Optional(double? value) => value.HasValue ? CellValue.FromNumber(value.Value) : CellValue.Empty;
    }
}
