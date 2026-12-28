using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.window;
using mbi.project.file;
using mbi.stationx.ui;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        private ResultsBody Report => Assert.IsType<ResultsBody>(_pages.Body("report"));

        private static ResultTable ReportTable(ResultsBody body, string suffix) =>
            body.Blocks.Single(block => block.Table?.Name == "StationX_Report" + suffix).Table;

        private static CellValue Cell(ResultTable table, int row, string heading) =>
            table.Rows[row][table.Columns.Select(c => c.Header).ToList().IndexOf(heading)];

        [Fact]
        public void The_report_uses_geometry_order_and_keeps_precision_in_numbers()
        {
            Start();
            Add(2, "Arc", 50, 300);
            Add(1, "Straight", 100);
            Add(3, "Clothoid", 60, 300);
            var report = Report;
            Assert.Contains("1+000.000 – 1+210.000", report.Blocks[0].Lines);
            Assert.Equal(210, Cell(ReportTable(report, "Summary"), 0, "Length (m)").Number);
            var elements = ReportTable(report, "Alignment");
            Assert.Equal(new[] { 1d, 2, 3 }, elements.Rows.Select(r => r[0].Number));
            Assert.Equal(300, Cell(elements, 1, "End radius (m)").Number);
            Assert.True(Cell(elements, 2, "End radius (m)").IsBlank);
            var coordinates = ReportTable(report, "Coordinates");
            var point = Work.Read.Alignment.At(1210).Value.Point;
            Assert.Equal(point.E, Cell(coordinates, 2, "End E (m)").Number);
            Assert.Equal(point.N, Cell(coordinates, 2, "End N (m)").Number);
            Assert.Equal("0.000000", coordinates.Columns.Single(c => c.Header == "End azimuth (°)").NumberFormat);
            var curves = ReportTable(report, "Curves");
            Assert.Equal(2, curves.Rows.Count);
            Assert.Equal(500300, Cell(curves, 0, "Centre E (m)").Number, 8);
            Assert.Equal(2500100, Cell(curves, 0, "Centre N (m)").Number, 8);
            Assert.True(Cell(curves, 0, "A (m)").IsBlank);
            Assert.True(Cell(curves, 1, "Centre E (m)").IsBlank);
            Assert.Equal(Math.Sqrt(60 * 300), Cell(curves, 1, "A (m)").Number, 8);
            Assert.Empty(ReportTable(report, "Issues").Rows);
        }

        [Fact]
        public async Task A_bad_row_suppresses_old_results_but_survives_a_save_and_reopen()
        {
            Start();
            Add(1, "Straight", 100);
            Assert.Null(Work.Calculate());
            var prior = _project.Results;
            Assert.NotNull(prior);
            Add(2, "Arc", 50);
            var bad = Report;
            Assert.Contains(bad.Blocks[0].Lines, line => line.Contains("H-02"));
            Assert.True(Cell(ReportTable(bad, "Summary"), 0, "End station (m)").IsBlank);
            Assert.DoesNotContain(bad.Blocks, b => b.Table?.Name == "StationX_ReportCoordinates");
            var issues = ReportTable(bad, "Issues");
            Assert.Equal("2", Cell(issues, 0, "Rows").Text);
            Assert.Equal("Start radius", Cell(issues, 0, "Column").Text);
            Assert.Equal("H-02", Cell(issues, 0, "Rule").Text);
            string path = Path.Combine(_folder, "Partial.xlsx");
            var saved = await _projects.SaveAsAsync(_project, path, false);
            Assert.Equal(FileProblem.None, saved.Problem);
            Assert.Null(saved.ResultsReason);
            Assert.NotSame(prior, _project.Results);
            Assert.Equal(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
            Assert.DoesNotContain(_project.Results.Sheets.Sheets.Single().Tables, t => t.Name == "StationX_ReportCoordinates");
            using (var again = new Projects(new[] { _product }, new ProjectFiles(), this, this, this, () => DateTimeOffset.UtcNow, TimeSpan.Zero))
            {
                var open = (await again.OpenAsync(path)).Project;
                Assert.Equal(2, open.Edits.Current.Tables[T2].Rows.Count);
                Assert.Equal("Arc", open.Edits.Current.Tables[T2].Rows[1]["Type"].Text);
                Assert.Contains(((StationProject)open.Work).Read.Issues, issue => issue.RuleId == "H-02");
            }
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(1100, Cell(ReportTable(Report, "Summary"), 0, "End station (m)").Number);
            Assert.Empty(ReportTable(Report, "Issues").Rows);
        }

        [Fact]
        public void A_warning_keeps_the_alignment_but_identifies_the_ignored_fields()
        {
            Start();
            Add(7, "Straight", 100, 500);
            var report = Report;
            Assert.Equal(1, Cell(ReportTable(report, "Summary"), 0, "Warnings").Number);
            Assert.Equal(1100, Cell(ReportTable(report, "Alignment"), 0, "End station (m)").Number);
            Assert.True(Cell(ReportTable(report, "Alignment"), 0, "Start radius (m)").IsBlank);
            Assert.Equal("Warning", Cell(ReportTable(report, "Issues"), 0, "Severity").Text);
        }

        [Fact]
        public void An_open_web_report_drops_blocked_tables_and_restores_them_on_undo()
        {
            Start();
            Add(1, "Arc", 50, 300);
            var sent = new List<string>();
            byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            using (var talk = new WindowTalk(sent.Add, _queue.Enqueue, this, 1280, 800, WindowSettings.Install,
                KeptParts.Install, _ => { }, _ => @"{""t"":""theme"",""v"":1,""id"":""Clay System""}", _ => { },
                "StationX", "1.0", CultureInfo.InvariantCulture.NumberFormat, font))
            {
                talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
                talk.Receive(PageMessage.Read(@"{""t"":""ready"",""v"":1,""protocol"":1}"));
                Drain();
                sent.Clear();
                talk.Receive(PageMessage.Read(@"{""t"":""open"",""v"":1,""project"":""" + _project.Key + @""",""page"":""report"",""tab"":""""}"));
                Drain();
                Assert.Contains(sent, s => s.Contains("StationX_ReportCurves") && s.Contains("500300.000"));
                sent.Clear();
                Add(2, "Arc", 50);
                Assert.Contains(sent, s => s.Contains("StationX_ReportIssues") && s.Contains("H-02"));
                Assert.DoesNotContain(sent, s => s.Contains("StationX_ReportCurves"));
                sent.Clear();
                Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
                Drain();
                Assert.Contains(sent, s => s.Contains("StationX_ReportCurves") && s.Contains("500300.000"));
            }
        }

        [Fact]
        public async Task A_saved_file_contains_a_stamped_numeric_report_on_its_own_sheet()
        {
            Start();
            Add(1, "Straight", 105.125);
            string path = Path.Combine(_folder, "North.xlsx");
            var saved = await _projects.SaveAsAsync(_project, path, false);
            Assert.Equal(FileProblem.None, saved.Problem);
            Assert.Null(saved.ResultsReason);
            Assert.Equal("StationX Report", _project.Results.Sheets.Sheets.Single().Name);
            using (var zip = new ZipArchive(File.OpenRead(path), ZipArchiveMode.Read))
            {
                XElement Read(string name)
                {
                    using (var input = zip.GetEntry(name).Open()) return XElement.Load(input);
                }
                var workbook = Read("xl/workbook.xml");
                XNamespace ns = workbook.Name.Namespace;
                var sheets = workbook.Descendants(ns + "sheet").ToList();
                int at = sheets.FindIndex(s => s.Attribute("name")?.Value == "StationX Report");
                Assert.True(at >= 0);
                var xml = Read("xl/worksheets/sheet" + (at + 1).ToString(CultureInfo.InvariantCulture) + ".xml");
                var words = xml.Descendants(ns + "t").Select(t => t.Value).ToArray();
                Assert.Contains("StationX results", words);
                Assert.Contains(_project.Edits.Current.Fingerprint, words);
                Assert.Equal(2, words.Count(w => w.Length == 64 && w.All(Uri.IsHexDigit)));
                Assert.Contains(xml.Descendants(ns + "v"), v => v.Value == "1105.125");
                Assert.Empty(xml.Descendants(ns + "f"));
            }
        }
    }
}
