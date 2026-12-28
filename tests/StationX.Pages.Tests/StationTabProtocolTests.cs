using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.platform.editing;
using mbi.window.core;
using mbi.window.web;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        private static JsonText Request(string name) =>
            new JsonText().Add("t", name).Add("v", WebMessages.Protocol);

        private void Receive(WindowTalk talk, JsonText message)
        {
            talk.Receive(PageMessage.Read(message.ToString()));
            Drain();
        }

        private void OpenTab(WindowTalk talk, string tab) =>
            Receive(talk, Request("open").Add("project", _project.Key).Add("page", "").Add("tab", tab));

        private void WithStationWindow(Action<WindowTalk, List<string>> check)
        {
            var sent = new List<string>();
            byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            using (var talk = new WindowTalk(sent.Add, _queue.Enqueue, this, 1280, 800, WindowSettings.Install.WithSidePaneAtStart(true),
                KeptParts.Install, _ => { }, _ => @"{""t"":""theme"",""v"":1,""id"":""Clay System""}", _ => { },
                "StationX", "1.0", CultureInfo.InvariantCulture.NumberFormat, font))
            {
                talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
                Receive(talk, Request("ready").Add("protocol", WebMessages.Protocol));
                check(talk, sent);
            }
        }

        private static string ElementsMessage(List<string> sent) =>
            sent.Last(s => s.StartsWith("{\"t\":\"table\"", StringComparison.Ordinal) && s.Contains("\"id\":\"" + T2 + "\""));

        private static int FirstLine(string table)
        {
            var line = Regex.Match(table, @"""rows"":\[\{""id"":([0-9]+)");
            Assert.True(line.Success, table);
            return int.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        [Theory]
        [InlineData("Results", false)]
        [InlineData("Curves", false)]
        [InlineData("Results", true)]
        public void Web_issues_opens_the_faulty_input_only_on_request_and_refreshes_on_undo(string view, bool fromReport)
        {
            Start();
            Add(1, "Straight", 100);
            var row = _project.Edits.Current.Tables[T2].Rows.Single();
            var change = new EditBatch("Invalidate length").Set(T2, new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(0));
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(change).Status);
            _project.Check();
            Drain();
            var before = _project.Edits.Current;

            WithStationWindow((talk, sent) =>
            {
                Receive(talk, Request("choose").Add("project", _project.Key).Add("page", "alignment")
                    .Add("tab", "").Add("what", "choice").Add("value", view));
                if (fromReport)
                {
                    Receive(talk, Request("open").Add("project", _project.Key).Add("page", "report").Add("tab", ""));
                    Assert.Contains(sent, s => s.Contains("StationX_ReportIssues"));
                }
                OpenTab(talk, "issues");
                if (!fromReport) Assert.Equal(view, Alignment.Choice.Chosen);
                var issues = sent.Last(s => s.Contains("\"t\":\"findings\"") && s.Contains("\"tab\":\"issues\""));
                var error = Regex.Match(issues, @"""id"":([0-9]+),""kind"":""error""");
                Assert.True(error.Success, issues);
                Assert.Contains("\"go\":true", issues);

                sent.Clear();
                Receive(talk, Request("choose").Add("project", _project.Key).Add("tab", "issues")
                    .Add("what", "finding").Add("value", error.Groups[1].Value));
                var go = PageMessage.Read(sent.Last(s => s.StartsWith("{\"t\":\"go\"", StringComparison.Ordinal)));
                Assert.EndsWith("alignment", go.Text("page"));
                Assert.Equal(T2, go.Text("table"));
                Assert.Equal(FirstLine(ElementsMessage(sent)), go.Number("row"));
                Assert.Equal("Length", go.Text("column"));
                Assert.Equal("Inputs", Alignment.Choice.Chosen);
                Assert.Same(before, _project.Edits.Current);

                sent.Clear();
                Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
                _project.Check();
                Drain();
                Assert.Contains(sent, s => s.Contains("\"t\":\"findings\"") && s.Contains("\"tab\":\"issues\"") && s.Contains("\"rows\":[]"));
            });
        }

        [Fact]
        public void Web_details_and_help_follow_the_selected_sheet_row_and_column()
        {
            Start();
            Add(2, "Arc", 50, 300);
            Add(1, "Straight", 100);
            WithStationWindow((talk, sent) =>
            {
                string table = ElementsMessage(sent);
                var page = Regex.Match(table, @"""page"":""([^""]+)""");
                Assert.True(page.Success, table);
                void Select(string column) => Receive(talk, Request("select").Add("page", page.Groups[1].Value)
                    .Add("table", T2).Add("row", FirstLine(table)).Add("column", column).Add("here", true).Add("went", false));

                OpenTab(talk, "details");
                sent.Clear();
                Select("Start radius");
                var details = sent.Last(s => s.Contains("\"t\":\"facts\"") && s.Contains("\"tab\":\"details\""));
                Assert.Contains("\"title\":\"Element 2\"", details);
                Assert.Contains("\"name\":\"Start radius\",\"value\":\"300.000 m\",\"now\":true", details);
                Assert.Contains("\"name\":\"Centre E\",\"value\":\"500300.000 m\"", details);

                OpenTab(talk, "help");
                sent.Clear();
                Select("Length");
                var help = sent.Last(s => s.Contains("\"t\":\"facts\"") && s.Contains("\"tab\":\"help\""));
                Assert.Contains("\"words\":true", help);
                Assert.Matches(@"""name"":""Length"",""value"":""[^""]+"",""now"":true", help);
            });
        }
    }
}
