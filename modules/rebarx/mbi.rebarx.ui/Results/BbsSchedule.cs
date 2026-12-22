using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>A pile type the BBS leaves out, and the rule ids of the Errors that stop it (#310 issuecomment-7651189388, answer 1).</summary>
    public sealed class BbsLeftOut
    {
        internal BbsLeftOut(string mark, IList<string> ruleIds)
        {
            Mark = mark;
            RuleIds = new ReadOnlyCollection<string>(ruleIds);
        }

        /// <summary>The type's mark, as the core gives it.</summary>
        public string Mark { get; }

        /// <summary>The rule ids of the Errors that stop the type, each once, in the order of the core's issues.</summary>
        public IReadOnlyList<string> RuleIds { get; }
    }

    /// <summary>
    /// The bar bending schedule of the BBS sheet (plan #310, part R3, task 2). Each pile type is written whole or left out,
    /// as the owner chose (#310 issuecomment-7651189388, answer 1): a type an Error stops in any part is left out, and so is
    /// a mark typed twice, which the core builds no type under (V-03). The bar marks are the core's, one series per type
    /// (answer 2), and the columns are the owner's (answer 3).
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
        /// Whether an Error stands: one of the core's, or one of the platform's findings in the input
        /// (<see cref="PileInput.IsWarning"/>). The summary's complete line and the mass tables' totals both read it, as the
        /// page the owner answered reads one <c>hasError</c> for both (#310 issuecomment-7651189388, answer 1).
        /// </summary>
        public bool HasError => !Schedule.IsComplete || (Input != null && Input.HasError);

        /// <summary>The types written, in the schedule's order.</summary>
        public IReadOnlyList<PileTypeSchedule> Written { get; }

        /// <summary>
        /// The types left out: first each type an Error stops in any part, in the schedule's order; then each mark typed
        /// twice, in the order of its V-03 issue.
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
            new ResultColumn("No. of members", ResultColumnKind.Number, "0"),
            new ResultColumn("No. in each", ResultColumnKind.Number, "0"),
            new ResultColumn("Total no.", ResultColumnKind.Number, "0"),
            new ResultColumn("Length", ResultColumnKind.Number, "0"),
            new ResultColumn("Shape code", ResultColumnKind.Text),
            new ResultColumn("A", ResultColumnKind.Number, "0"),
            new ResultColumn("B", ResultColumnKind.Number, "0"),
            new ResultColumn("C", ResultColumnKind.Number, "0.00"),
            new ResultColumn("Mass", ResultColumnKind.Number, "0.0"),
        });

        /// <summary>
        /// Splits the schedule's types into those written and those left out, and builds the table of those written. A type
        /// is stopped when its <see cref="PileTypeSchedule.Blocked"/> is not empty. Its rule ids are those of the Errors that
        /// block an output of its mark, or of every type (no subject). An Error that blocks nothing leaves its type written.
        /// </summary>
        /// <remarks>
        /// A BBS of a schedule alone has no input, so its <see cref="HasError"/> reads the core's Errors only and the summary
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

        private static BbsSchedule Of(PileInput input, PileSchedule schedule)
        {

            var written = new List<PileTypeSchedule>();
            var leftOut = new List<BbsLeftOut>();
            foreach (PileTypeSchedule type in schedule.Types)
            {
                if (type.Blocked.Count > 0) leftOut.Add(new BbsLeftOut(type.Mark, RuleIds(schedule.Issues, type.Mark)));
                else written.Add(type);
            }

            foreach (string mark in RepeatedMarks.Of(schedule))
                leftOut.Add(new BbsLeftOut(mark, RuleIds(schedule.Issues, mark)));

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

        private static IList<string> RuleIds(IEnumerable<Issue> issues, string mark)
        {
            return issues.Where(i => Stops(i, mark))
                         .Select(i => i.RuleId)
                         .Distinct(StringComparer.Ordinal)
                         .ToList();
        }

        /// <summary>
        /// Whether <paramref name="issue"/> stops an output of the pile type <paramref name="mark"/>: one of its blocks names
        /// the type, or every type (a null subject). Only an Error blocks an output (<see cref="Issue.Blocks"/>). The sheet
        /// names such an issue's rule where it leaves the type out (<see cref="LeftOut"/>), and the window counts it in the
        /// type's Checks (#1378 part 2): one test for both.
        /// </summary>
        internal static bool Stops(Issue issue, string mark) =>
            issue.Blocks.Any(b => b.Subject == null || PileMarks.Comparer.Equals(b.Subject, mark));

        private static IReadOnlyList<CellValue> Row(PileTypeSchedule type, ScheduleBar bar)
        {
            return new[]
            {
                CellValue.FromText(type.Mark),
                CellValue.FromText(bar.Mark),
                CellValue.FromText(Size(bar.Bar, bar.ShapeReference)),
                CellValue.FromNumber(bar.Piles),
                CellValue.FromNumber(bar.PerPile),
                CellValue.FromNumber(bar.Total),
                CellValue.FromNumber(bar.Length),
                CellValue.FromText(bar.ShapeCode),
                Optional(bar.A),
                Optional(bar.B),
                Optional(bar.C),
                CellValue.FromNumber(Kg(bar.KgTotal)),
            };
        }

        private static CellValue Optional(double? value) => value.HasValue ? CellValue.FromNumber(value.Value) : CellValue.Empty;
    }
}
