using System;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform.editing;
using mbi.platform;
using mbi.platform.projects;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>The detailed schedule's contents, independent of how the pages are printed.</summary>
    public class BarScheduleFormTests
    {
        internal static readonly TitleBlock Title = new TitleBlock("", "Project", "", "AB", "CD", "", "FOR APPROVAL", "", null);

        // The case's project, and a type built in code: BarSchedulePdfTests reads both back from their pages.
        internal static PileProject Case(string name)
        {
            var host = new NoHost();
            using var projects = new Projects(new[] { new RebarXProduct(() => DateTimeOffset.Now, SheetFontFile.Read) },
                new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../Project.File.Tests/Cases", name + ".xlsx");
            return PileInput.Read(projects.OpenAsync(Path.GetFullPath(file)).Result.Project.Edits.Current).Project;
        }

        /// <summary>The printed form's own format for a schedule column: no separator between the thousands, as before #1395.</summary>
        internal static string Printed(int column) =>
            new[] { null, null, null, "0", "0", "0", "0", null, "0", "0", "0.00", "0.0" }[column];

        /// <summary>Every type prints the schedule's weights and each page adds only its own rows.</summary>
        [Theory]
        [InlineData("01-simple-pile", "P1", "2800.0")]
        [InlineData("11-four-sections", "P1", null)]
        [InlineData("12-three-types", "P3", "1846.3")]
        [InlineData("16-bundled-bars", "TP1", "20569.9")]
        public void Printed_rows_and_totals(string name, string mark, string total)
        {
            var project = Case(name);
            var schedule = PileSchedule.Build(project);
            var bbs = BbsSchedule.Of(schedule).Table.Rows;
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                foreach (var type in schedule.Types)
                {
                    var page = Assert.Single(BarScheduleForm.Of(type, schedule.Preferences, Title, Array.Empty<Revision>(), 3));
                    Assert.Equal(type.Bars.Count, page.Rows.Count);
                    Assert.All(page.Rows, row => Assert.Equal(17, row.Count));
                    Assert.All(page.Rows.Skip(1), row => Assert.Empty(row[0]));
                    var expected = bbs.Where(row => row[0].Text == type.Mark).ToArray();
                    for (int i = 0; i < expected.Length; i++)
                    {
                        var cells = expected[i].Select((cell, column) => cell.Kind == CellKind.Number
                            ? cell.Number.ToString(Printed(column), CultureInfo.InvariantCulture)
                            : cell.Text ?? "");
                        Assert.Equal(cells.Skip(1), page.Rows[i].Skip(1).Take(10).Append(page.Rows[i][15]));
                    }
                    Assert.Equal(page.Rows.Sum(r => decimal.Parse(r[15], CultureInfo.InvariantCulture)),
                        decimal.Parse(page.Total, CultureInfo.InvariantCulture));
                    if (type.Mark != mark) continue;
                    if (total != null) Assert.Equal(total, page.Total);
                    if (name == "12-three-types") Assert.Equal("2", page.Rows[0][3]);
                    if (name == "16-bundled-bars") Assert.Equal(8, page.Rows.Count);
                    if (name != "01-simple-pile") continue;
                    Assert.Equal(4, page.Rows.Count);
                    Assert.Equal(("03 01", "1 OF 1", "", ""), (page.Reference, page.Page, page.RevisionMark, page.RevisionDate));
                    Assert.Equal(("Project", "PILE TYPE P1", "AB", "CD"), (page.Project, page.Member, page.DrawnBy, page.CheckedBy));
                    Assert.All(new[] { page.Level, page.PourNumber, page.JobNumber, page.DatePrepared, page.Status }, s => Assert.Empty(s));
                    string a = bbs[0][8].Number.ToString(Printed(8), CultureInfo.InvariantCulture);
                    Assert.Equal(new[] { "PILE TYPE P1", "P1-01", "H25", "4", "12", "48", "10000", "00", a, "", "", "", "", "", "", "1849.6", "" }, page.Rows[0]);
                    Assert.Equal(new[] { "1000", "150", "3.86", "681.8" }, new[] { 8, 9, 10, 15 }.Select(i => page.Rows[1][i]));
                }
                Assert.Contains(schedule.Types, t => t.Mark == mark);
            }
            finally { CultureInfo.CurrentCulture = before; }
        }

        internal static PileTypeSchedule Type(PilePreferences preferences, int zones = 1, double? piles = 1, string mark = "P1")
        {
            int length = zones * 400;
            return PileSchedule.Build(new PileProject(preferences, new[] { new PileTypeRow(0, mark, 1000, 75, length, piles) },
                new[] { new LongitudinalZoneRow(0, mark, 0, length, 12, 20) },
                Enumerable.Range(0, zones).Select(i => new SpiralZoneRow(i, mark, i * 400, (i + 1) * 400, 10, zones == 1 ? 0 : 250 + i * 5)),
                Array.Empty<RingZoneRow>(), Array.Empty<PileRow>())).Types.Single();
        }

        /// <summary>The form names the title block's legal owner at its top; empty where the project names none.</summary>
        [Theory]
        [InlineData("Dana Engineering Consultants", "Dana Engineering Consultants")]
        [InlineData("  ", "")]
        [InlineData(null, "")]
        public void Detailer_is_the_titles_legal_owner(string legalOwner, string detailer)
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var title = new TitleBlock(legalOwner, "Project", "", "AB", "CD", "", "FOR APPROVAL", "", null);
            Assert.Equal(detailer, BarScheduleForm.Of(Type(preferences), preferences, title, Array.Empty<Revision>(), 3).Single().Detailer);
        }

        /// <summary>Each page starts with the member and has a separate reference and total.</summary>
        [Theory]
        [InlineData(21)]
        [InlineData(22)]
        public void Break_after_21_bars(int count)
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var type = Type(preferences, count - 1);
            Assert.Equal(count, type.Bars.Count);
            Assert.Equal(count == 21 ? "03 01" : "03 01 TO 03 02",
                BarScheduleForm.References(type, Title, Array.Empty<Revision>(), 3));
            var pages = BarScheduleForm.Of(type, preferences, Title, Array.Empty<Revision>(), 3);
            Assert.Equal(count - 20, pages.Count);
            Assert.Equal(21, pages[0].Rows.Count);
            Assert.Equal(type.Bars.Select(b => b.Mark), pages.SelectMany(p => p.Rows).Select(r => r[1]));
            if (count == 21) return;
            var last = Assert.Single(pages[1].Rows);
            Assert.Equal(("PILE TYPE P1", "2 OF 2", "03 02", last[15]), (last[0], pages[1].Page, pages[1].Reference, pages[1].Total));
        }

        /// <summary>The drawing sheet and the last revision row supply the reference.</summary>
        [Fact]
        public void Sheet_and_revision()
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var type = Type(preferences);
            var a = new Revision(0, "A", "2026-02-01", "", "", "", "");
            var b = new Revision(1, "B", "2026-01-01", "", "", "", "");
            var title = new TitleBlock("", "", "", "", "", "", "", "ABC-ST", null);
            Assert.Equal("ABC-ST-02 01 A", BarScheduleForm.Of(type, preferences, title, new[] { a }, 2).Single().Reference);
            Assert.Equal("ABC-ST-P1 01 A", BarScheduleForm.Of(type, preferences, title, new[] { a }, null).Single().Reference);
            Assert.Equal("04 01", BarScheduleForm.Of(type, preferences, Title, Array.Empty<Revision>(), 4).Single().Reference);
            Assert.Equal("03 01 A", BarScheduleForm.Of(type, preferences, Title, new[] { a }, 3).Single().Reference);
            var page = BarScheduleForm.Of(type, preferences, Title, new[] { a, b }, 3).Single();
            Assert.Equal(("03 01 B", "B", b.Date), (page.Reference, page.RevisionMark, page.RevisionDate));
        }

        /// <summary>The selected edition and rounding control the footnotes.</summary>
        [Theory]
        [InlineData(BarShapeReference.Bs8666Of2005, true, "THIS SCHEDULE COMPLIES WITH BS 8666:2005.")]
        [InlineData(BarShapeReference.Bs8666Of2020, true, "THIS SCHEDULE COMPLIES WITH BS 8666:2020.")]
        [InlineData(BarShapeReference.Bs8666Of2005, false, "SHAPE CODES AND STEEL NOTATION TO BS 8666:2005.")]
        [InlineData(BarShapeReference.Bs8666Of2020, false, "SHAPE CODES AND STEEL NOTATION TO BS 8666:2020.")]
        public void Foot(BarShapeReference edition, bool round, string line)
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100, roundAsCode: round, barShapeReference: edition);
            var page = BarScheduleForm.Of(Type(preferences, 2), preferences, Title, Array.Empty<Revision>(), 3).Single();
            Assert.Equal(line, page.Conformity);
            Assert.Equal(round ? new[] { "* SPECIFIED IN MULTIPLES OF 5 mm", "\u2020 SPECIFIED IN MULTIPLES OF 25 mm" } : Array.Empty<string>(), page.Notes);
            Assert.Equal(new[] { "P PRELIMINARY", "T TENDER", "C CONSTRUCTION" }, page.StatusLegend);
        }

        /// <summary>A stopped spiral leaves the main bar, with quantities as in the BBS.</summary>
        [Theory]
        [InlineData(null, "", "", "")]
        [InlineData(0.0, "0", "0", "0.0")]
        public void Missing_spiral(double? piles, string members, string total, string weight)
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var page = BarScheduleForm.Of(Type(preferences, piles: piles), preferences, Title, Array.Empty<Revision>(), 3).Single();
            var row = Assert.Single(page.Rows);
            Assert.Equal(("00", members, "12", total, weight), (row[7], row[3], row[4], row[5], row[15]));
            Assert.Equal("NOT IN THIS SCHEDULE: SPIRAL. SEE THE WARNINGS.", page.Notes[0]);
            Assert.Equal(3, page.Notes.Count);
        }

        /// <summary>The pile of #2975: 4 H32 in a 265 mm pile leave no room for an H32 ring, and have room for an H12.</summary>
        internal static PileTypeSchedule RingZones(double pitch, params (double From, double To, double Bar)[] rings) =>
            PileSchedule.Build(new PileProject(new PilePreferences(12000, 40, 60, 40, 100), new[] { new PileTypeRow(0, "P1", 265, 75, 12000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 4, 32) }, new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, pitch) },
                rings.Select((z, i) => new RingZoneRow(i, "P1", z.From, z.To, z.Bar, 2000)), Array.Empty<PileRow>())).Types.Single();

        /// <summary>A ring zone with no room is named by its levels (#2975): zones that meet as one, and every zone as the rings.</summary>
        [Fact]
        public void Ring_zones_left_out()
        {
            string Line(double pitch, params (double, double, double)[] rings) => BarScheduleForm.LeftOut(RingZones(pitch, rings));
            Assert.Null(Line(150, (0, 6000, 12), (6000, 12000, 12)));
            Assert.Equal("NOT IN THIS SCHEDULE: THE RINGS FROM 6000 TO 12000. SEE THE WARNINGS.", Line(150, (0, 6000, 12), (6000, 12000, 32)));
            Assert.Equal("NOT IN THIS SCHEDULE: THE RINGS FROM 0 TO 3000.5 AND FROM 6000 TO 12000. SEE THE WARNINGS.",
                         Line(150, (0, 3000.5, 32), (3000.5, 6000, 12), (6000, 9000, 32), (9000.0000001, 12000, 32)));
            Assert.Equal("NOT IN THIS SCHEDULE: RINGS. SEE THE WARNINGS.", Line(150, (0, 6000, 32), (6000, 12000, 32)));
            Assert.Equal("NOT IN THIS SCHEDULE: SPIRAL, THE RINGS FROM 6000 TO 12000. SEE THE WARNINGS.", Line(0, (0, 6000, 12), (6000, 12000, 32)));
        }

        /// <summary>A type with every bar left out has no page, and one with every bar in it no word of any left out.</summary>
        [Fact]
        public void No_bar_and_all_bars()
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var none = PileSchedule.Build(new PileProject(preferences, new[] { new PileTypeRow(0, "P1", 1000, 75, 400, 1) },
                Array.Empty<LongitudinalZoneRow>(), Array.Empty<SpiralZoneRow>(), Array.Empty<RingZoneRow>(), Array.Empty<PileRow>())).Types.Single();
            Assert.Empty(none.Bars);
            Assert.Null(BarScheduleForm.References(none, Title, Array.Empty<Revision>(), 3));
            Assert.Empty(BarScheduleForm.Of(none, preferences, Title, Array.Empty<Revision>(), 3));
            Assert.Null(BarScheduleForm.LeftOut(Type(preferences, 2)));
        }

        /// <summary>A rounding that is neither TRUE nor FALSE is the schedule's default, and the form says so.</summary>
        [Fact]
        public void Rounding_not_readable()
        {
            var schedule = PileSchedule.Build(new PileProject(new PilePreferences(12000, 40, 60, 40, 100, roundAsCode: null),
                new[] { new PileTypeRow(0, "P1", 1000, 75, 400, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 400, 12, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 400, 10, 250) }, Array.Empty<RingZoneRow>(), Array.Empty<PileRow>()));
            var page = Assert.Single(BarScheduleForm.Of(schedule.Types.Single(), schedule.Preferences, Title, Array.Empty<Revision>(), 3));
            Assert.Equal("THIS SCHEDULE COMPLIES WITH BS 8666:2020.", page.Conformity);
        }

        /// <summary>Figure 1 has seventeen columns across 199 mm.</summary>
        [Fact]
        public void Columns()
        {
            Assert.Equal(new[] { 25, 9, 9, 9, 9, 9, 13, 13, 12, 12, 12, 12, 12, 12, 12, 13, 6 }, BarScheduleForm.Columns.Select(c => c.WidthMm));
            Assert.Equal(199, BarScheduleForm.Columns.Sum(c => c.WidthMm));
            Assert.Equal("MEMBER|BAR MARK|TYPE AND SIZE|NO OF MBRS|NO IN EACH|TOTAL NO|LENGTH OF EACH BAR \u2020 mm|SHAPE CODE|"
                         + "A* mm|B* mm|C* mm|D* mm|E* mm|F* mm|R* mm|WEIGHT (kg)|REV",
                         string.Join("|", BarScheduleForm.Columns.Select(c => c.Header.Replace('\n', ' '))));
        }
    }
}
