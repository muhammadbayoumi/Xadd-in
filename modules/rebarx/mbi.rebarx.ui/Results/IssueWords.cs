using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The core issues that have words: the cutting notices K-04, K-05 and K-06, in the words #1447's proposal gave them
    /// (the owner's «Build as proposed (Rec.)», issuecomment-7950120655), taken out of the paused messages plan (#296) as
    /// #706 took its parts. Each has a title and a line under it. Lengths read in mm with a thousands separator, and a bar
    /// with its bar-shapes reference's letter, H25 under BS 8666 (#1386). The suggestion that K-04's proposal adds waits for
    /// #1447's question 2. Every other issue keeps its rule id and data (<see cref="BbsSummary.Item"/>).
    /// </summary>
    internal static class IssueWords
    {
        /// <summary>
        /// The issue's title and line, when its rule has words. An issue whose data lacks a value the words need, or holds a
        /// number that does not read, has none, and keeps its rule id and data.
        /// </summary>
        internal static bool TryWord(Issue issue, BarShapeReference reference, out string title, out string detail)
        {
            title = null;
            detail = null;
            if (issue == null) return false;
            var data = new Reader(issue);
            switch (issue.RuleId)
            {
                case PileRules.LastBarHalfLap:
                    title = "Bar " + data.Text(CuttingKeys.Mark) + " adds only " + data.Mm(CuttingKeys.Excess) + " mm: "
                            + data.Mm(CuttingKeys.Lap) + " of its " + data.Mm(CuttingKeys.Length) + " mm is lap.";
                    detail = Run(data, reference);
                    break;
                case PileRules.LapOnLap:
                    title = "Bar " + data.Text(CuttingKeys.Mark) + " laps " + data.Text(CuttingKeys.Lapped) + " and "
                            + data.Text(CuttingKeys.Beside) + " at once, from " + data.Mm(CuttingKeys.From) + " to "
                            + data.Mm(CuttingKeys.To) + " mm.";
                    detail = "Its lap with " + data.Text(CuttingKeys.Lapped) + " overlaps its lap with "
                             + data.Text(CuttingKeys.Beside) + ".";
                    break;
                case PileRules.RunOverStock:
                    // Lap j joins stock bar j - 1 to bar j, and every bar but the last is a whole stock bar of the first mark
                    // (Issues.cs), so only the last lap joins the two marks. The words for three bars or more are the session's
                    // own: #1447's example has two.
                    int laps = data.Count(CuttingKeys.Laps);
                    if (laps < 1)
                    {
                        data.Fail();
                        break;
                    }
                    List<string> where = Enumerable.Range(1, laps).Select(
                        j => "from " + data.Mm(CuttingKeys.LapFrom(j)) + " to " + data.Mm(CuttingKeys.LapTo(j))).ToList();
                    string first = data.Text(CuttingKeys.First), last = data.Text(CuttingKeys.Last);
                    if (laps == 1) title = "Bars " + first + " and " + last + " lap " + where[0] + " mm.";
                    else title = "Bars " + first + " lap each other " + And(where.Take(laps - 1).ToList()) + " mm, and bars "
                                 + first + " and " + last + " " + where[laps - 1] + " mm.";
                    detail = Run(data, reference);
                    break;
                default:
                    return false;
            }
            if (data.Failed)
            {
                title = null;
                detail = null;
                return false;
            }
            return true;
        }

        /// <summary>The run and the stock it is cut from, K-04's and K-06's line.</summary>
        private static string Run(Reader data, BarShapeReference reference)
        {
            return "The " + data.Bar(CuttingKeys.Bar, reference) + " bars run " + data.Mm(CuttingKeys.Run) + " mm with "
                   + data.Mm(CuttingKeys.Stock) + " mm stock bars.";
        }

        /// <summary>Parts joined as a sentence lists them: "a", "a and b", "a, b and c".</summary>
        private static string And(IList<string> parts)
        {
            if (parts.Count < 2) return string.Concat(parts);
            return string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        /// <summary>An issue's data, read for words: a value it lacks, or a number that does not read, fails the words.</summary>
        private sealed class Reader
        {
            private readonly Issue _issue;

            internal Reader(Issue issue)
            {
                _issue = issue;
            }

            internal bool Failed { get; private set; }

            internal void Fail()
            {
                Failed = true;
            }

            internal string Text(string key)
            {
                string value;
                if (_issue.Data.TryGetValue(key, out value)) return value;
                Failed = true;
                return "";
            }

            /// <summary>A length in mm, with a thousands separator: 12,500; a tenth where there is one.</summary>
            internal string Mm(string key)
            {
                double value = Number(key);
                return Failed ? "" : value.ToString("#,0.#", CultureInfo.InvariantCulture);
            }

            internal string Bar(string key, BarShapeReference reference)
            {
                double value = Number(key);
                return Failed ? "" : BarLabels.Bar(value, reference);
            }

            internal int Count(string key)
            {
                double value = Number(key);
                if (Failed || value != Math.Floor(value) || value > int.MaxValue) Failed = true;
                return Failed ? 0 : (int)value;
            }

            private double Number(string key)
            {
                double value;
                if (double.TryParse(Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                    && !double.IsNaN(value) && !double.IsInfinity(value)) return value;
                Failed = true;
                return 0;
            }
        }
    }
}
