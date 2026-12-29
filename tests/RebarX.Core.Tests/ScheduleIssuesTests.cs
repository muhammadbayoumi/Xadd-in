using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The Rev each line of a revised bar schedule prints (#1652). The four prints are case 01's on the page the owner answered
    /// (docs/rebarx/pages/2026-12-23-schedule-revisions-1652/runs): as first issued, the spiral's pitch from 150 to 100, the main
    /// bars from 12 to 14, and a stock length of 9000.
    /// </summary>
    public class ScheduleIssuesTests
    {
        private static readonly ScheduleLine[][] Prints =
        {
            new[] { Line("01 H25 4 12 48 10000 00 10000 - -", "1849.6"), Line("02 H12 4 17 68 12000 77 1000 150 3.86", "724.5"),
                    Line("03 H12 4 1 4 1575 77 1000 150 0.51", "5.6"), Line("04 H20 4 6 24 3850 75 925 960 -", "227.9") },
            new[] { Line("01 H25 4 12 48 10000 00 10000 - -", "1849.6"), Line("02 H12 4 25 100 12000 77 1000 100 3.86", "1065.4"),
                    Line("03 H12 4 1 4 3225 77 1000 100 1.04", "11.5"), Line("04 H20 4 6 24 3850 75 925 960 -", "227.9") },
            new[] { Line("01 H25 4 14 56 10000 00 10000 - -", "2157.9"), Line("02 H12 4 25 100 12000 77 1000 100 3.86", "1065.4"),
                    Line("03 H12 4 1 4 3225 77 1000 100 1.04", "11.5"), Line("04 H20 4 6 24 3850 75 925 960 -", "227.9") },
            new[] { Line("01 H25 4 14 56 9000 00 9000 - -", "1942.1"), Line("02 H25 4 14 56 2500 00 2500 - -", "539.5"),
                    Line("03 H12 4 34 136 9000 77 1000 100 2.90", "1086.7"), Line("04 H12 4 1 4 2400 77 1000 100 0.77", "8.5"),
                    Line("05 H20 4 6 24 3850 75 925 960 -", "227.9") },
        };

        // "01 H25 …" is P1's bar P1-01; a dash is a blank cell.
        private static ScheduleLine Line(string text, string mass = "1.0", string member = "P1")
        {
            string[] cells = text.Split(' ');
            return new ScheduleLine(member, member + "-" + cells[0], cells.Skip(1).Select(c => c == "-" ? "" : c), mass);
        }

        // The prints issued in turn, as Rev 0, 1, 2 and 3.
        private static ScheduleIssues Issued(int count) => Issued(Prints.Take(count).ToArray());

        private static ScheduleIssues Issued(params ScheduleLine[][] prints) =>
            prints.Select((lines, i) => new ScheduleIssue(i.ToString(), lines)).Aggregate(ScheduleIssues.None, (all, one) => all.With(one));

        private static string Marks(ScheduleIssues issues, ScheduleLine[] lines, string newest) =>
            string.Join(" ", issues.Marks(lines, newest).Select(rev => rev.Length == 0 ? "-" : rev));

        /// <summary>Before each issue, and after it, the schedule prints the same marks.</summary>
        [Theory]
        [InlineData(0, "- - - -")]
        [InlineData(1, "- 1 1 -")]
        [InlineData(2, "2 1 1 -")]
        [InlineData(3, "3 3 3 3 3")]
        public void Each_issue_marks_the_lines_it_changed(int print, string marks)
        {
            Assert.Equal(marks, Marks(Issued(print), Prints[print], print.ToString()));
            Assert.Equal(marks, Marks(Issued(print + 1), Prints[print], print.ToString()));
        }

        [Fact]
        public void A_line_that_changes_back_takes_each_issues_Rev()
        {
            Assert.Equal("- 2 2 -", Marks(Issued(Prints[0], Prints[1], Prints[0]), Prints[0], "2"));
            Assert.Equal("- 2 2 -", Marks(Issued(2), Prints[0], "2"));
        }

        [Fact]
        public void A_line_is_known_by_its_member_and_its_mark()
        {
            // Two types whose bars have one mark and are not alike.
            ScheduleLine a = new ScheduleLine("P1", "01", new[] { "H25" }, "1.0"), b = new ScheduleLine("P2", "01", new[] { "H32" }, "1.0");
            Assert.Equal("- -", Marks(Issued(new[] { a, b }), new[] { a, b }, "A"));
            Assert.Equal("- A", Marks(Issued(new[] { a, b }), new[] { a, new ScheduleLine("p2 ", "01", new[] { "H40" }, "1.0") }, "A"));
            // A type's own lines alone, as its form asks for them, and written in another case.
            Assert.Equal("-", Marks(Issued(new[] { a, b }), new[] { new ScheduleLine(" p2", "01", new[] { "H32" }, "1.0") }, "A"));
        }

        [Fact]
        public void A_new_types_lines_are_marked_and_a_line_that_is_gone_marks_none()
        {
            ScheduleLine[] more = Prints[0].Concat(new[] { Line("01 H16 1 8 8 9000 00 9000 - -", member: "P2"), Line("02 H10 1 9 9 9000 00 9000 - -", member: "P2") }).ToArray();
            Assert.Equal("- - - - 1 1", Marks(Issued(1), more, "1"));
            Assert.Equal("- - -", Marks(Issued(1), Prints[0].Take(3).ToArray(), "1"));
            // Gone in one issue and back in the next: it is new there.
            Assert.Equal("- - - 2", Marks(Issued(Prints[0], Prints[0].Take(3).ToArray()), Prints[0], "2"));
        }

        [Fact]
        public void The_mass_alone_marks_nothing()
        {
            ScheduleLine[] heavier = Prints[0].Select(l => new ScheduleLine(l.Member, l.BarMark, l.Cells, "9999.9")).ToArray();
            Assert.Equal("- - - -", Marks(Issued(1), heavier, "1"));
        }

        /// <summary>No Rev is left to give: a changed line keeps its old one, and a new line has none.</summary>
        [Theory]
        [InlineData("1")]
        [InlineData(" 0 ")]
        [InlineData("")]
        [InlineData(null)]
        public void A_change_after_the_newest_Revs_issue_is_given_no_Rev(string newest)
        {
            ScheduleLine[] now = Prints[1].Select((l, i) => i == 1 ? Line("02 H16 4 25 100 12000 77 1000 100 3.86") : l).Concat(new[] { Line("05 H8 1 1 1 900 00 900 - -") }).ToArray();
            Assert.Equal("- 1 1 - -", Marks(Issued(2), now, newest));
            Assert.Equal("- 2 1 - 2", Marks(Issued(2), now, "2"));
        }

        [Fact]
        public void With_nothing_issued_every_Rev_is_blank()
        {
            Assert.Equal("- - - -", Marks(ScheduleIssues.None, Prints[0], "5"));
            Assert.Empty(ScheduleIssues.None.Marks(new ScheduleLine[0], null));
        }

        [Fact]
        public void The_last_issue_again_replaces_it_and_an_earlier_one_is_refused()
        {
            ScheduleIssues again = Issued(2).With(new ScheduleIssue(" 1 ", Prints[2]));
            Assert.Equal(new[] { "0", "1" }, again.All.Select(i => i.Rev));
            // Against issue 0, not against the issue 1 it replaced.
            Assert.Equal("1 1 1 -", Marks(again, Prints[2], "1"));

            Assert.Throws<ArgumentException>("issues", () => Issued(3).With(new ScheduleIssue("1", Prints[0])));
            Assert.Throws<ArgumentException>("issues", () => new ScheduleIssues(new[] { new ScheduleIssue("a", Prints[0]), new ScheduleIssue("A", Prints[1]) }));
            Assert.True(Issued(2).Has(" 1"));
            Assert.False(Issued(2).Has("2"));
        }

        [Fact]
        public void An_issue_needs_a_Rev_and_a_line()
        {
            Assert.Throws<ArgumentException>("rev", () => new ScheduleIssue(" ", Prints[0]));
            Assert.Throws<ArgumentException>("lines", () => new ScheduleIssue("0", new ScheduleLine[0]));
        }
    }
}
