using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Theory]
        [InlineData("typed", false, "P2")]
        [InlineData("typed", true, "P2")]
        [InlineData("saved", false, "P1")]
        [InlineData("saved", true, "P1")]
        [InlineData("draft after", false, "P2")]
        [InlineData("draft after", true, "P2")]
        [InlineData("draft before", false, "P1")]
        [InlineData("draft before", true, "P1")]
        [InlineData("rename before", false, "P7")]
        [InlineData("rename before", true, "P7")]
        [InlineData("rename after", false, "P7")]
        [InlineData("rename after", true, "P7")]
        public void A_zone_belongs_to_the_type_chosen_when_typing_began(string order, bool shown, string expected)
        {
            Open("12-three-types");
            var later = new Queue<Action>();
            var font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            using var talk = new WindowTalk(_ => { }, later.Enqueue, this, 1100, 700, WindowSettings.Install, KeptParts.Install, change => { },
                settings => "theme", change => { }, "RebarX", "1.2.3", NumberFormatInfo.InvariantInfo, font);
            talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
            void Run() { while (later.Count > 0) later.Dequeue()(); }
            void Say(JsonText fields) => talk.Receive(PageMessage.Read(fields.Add("v", 1).ToString()));
            JsonText Page(string name) => new JsonText().Add("t", name).Add("project", _project.Key).Add("page", "cage").Add("tab", "");
            int row = order == "saved" ? 1 : -1;
            JsonText Cell(string name) => new JsonText().Add("t", name).Add("page", _project.Key.Length + ":" + _project.Key + "cage")
                .Add("table", "SpiralZones").Add("row", row).Add("column", "Length");
            void Draft() => Say(Cell("draft").Add("text", "11").Add("open", true));
            Say(new JsonText().Add("t", "ready").Add("protocol", 1));
            Run();
            Say(Page("open"));
            Run();
            Assert.Equal("P1", Cage.Choice.Chosen);
            if (order == "draft before" || order == "rename after") Draft();
            if (order.StartsWith("rename")) Rename("P1", "P7");
            else Say(Page("choose").Add("what", "choice").Add("value", "P2"));
            if (shown) Run();
            if (order == "draft after" || order == "rename before")
            {
                Draft();
                Run();
            }
            Say(Cell("typed").Add("edit", 1).Add("text", "1150").Add("back", false));
            Run();
            var zone = Assert.Single(_project.Edits.Current.Tables["SpiralZones"].Rows, r => r["Length"].Number == 1150);
            Assert.Equal(expected, zone["Type"].Text);
            if (order == "saved") Assert.Equal(1, zone["No."].Number);
        }

        // From a type to its bars through the window's own messages, as the page sends them: the value, then the press.
        [Theory]
        [InlineData("a value", 2, "Diameter", "1300", "P2")]
        [InlineData("not a number", 2, "Diameter", "abc", null)]
        [InlineData("a name that is there", 2, "Type", "P1", null)]
        [InlineData("a new name", -1, "Type", "102", "102")]
        [InlineData("a name that is there, on the empty line", -1, "Type", "P1", null)]
        [InlineData("a value with no name", -1, "Diameter", "900", null)]
        public void Ctrl_Enter_in_an_open_cell_goes_by_what_was_typed(string what, int row, string column, string text, string opens)
        {
            Open("12-three-types");
            var sent = new List<string>();
            var later = new Queue<Action>();
            var font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            using var talk = new WindowTalk(sent.Add, later.Enqueue, this, 1100, 700, WindowSettings.Install, KeptParts.Install, change => { },
                settings => "theme", change => { }, "RebarX", "1.2.3", NumberFormatInfo.InvariantInfo, font);
            talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
            void Say(string fields) => talk.Receive(PageMessage.Read("{\"v\":1," + fields + "}"));
            string[] Run()
            {
                while (later.Count > 0) later.Dequeue()();
                var all = sent.ToArray();
                sent.Clear();
                return all;
            }
            Say("\"t\":\"ready\",\"protocol\":1");
            Run();
            string page = "\"page\":\"" + _project.Key.Length + ":" + _project.Key + "pile-types\",\"table\":\"PileTypes\"";
            Say("\"t\":\"select\"," + page + ",\"row\":" + row + ",\"column\":\"" + column + "\",\"here\":true");
            Run();
            Say("\"t\":\"ready\",\"protocol\":1");
            string frame = Run().Last(m => m.StartsWith("{\"t\":\"frame\""));
            string own = frame.Substring(0, frame.IndexOf(",\"label\":\"Open this type's cage\"", StringComparison.Ordinal));
            string button = own.Substring(own.LastIndexOf("\"press\":", StringComparison.Ordinal) + 8);
            Cage.Choice.Choose("P3");
            Say("\"t\":\"typed\"," + page + ",\"row\":" + row + ",\"column\":\"" + column + "\",\"edit\":1,\"text\":\"" + text + "\",\"back\":false");
            Say("\"t\":\"press\",\"button\":" + button + ",\"confirmed\":false,\"rowKey\":true,\"turn\":23");
            var messages = Run();
            var reply = Assert.Single(messages.Where(m => m.StartsWith("{\"t\":\"go\"") || m.StartsWith("{\"t\":\"pressed\"")));
            Assert.StartsWith(opens == null ? "{\"t\":\"pressed\"" : "{\"t\":\"go\"", reply);
            Assert.Contains("\"turn\":23", reply);
            if (opens != null) Assert.Contains(messages, m => m.Contains("\"rowTurn\":23"));
            var open = messages.LastOrDefault(m => m.StartsWith("{\"t\":\"frame\""));
            Assert.True(opens == null ? open?.Contains("\"page\":\"cage\",\"tab\"") != true : open.Contains("\"page\":\"cage\",\"tab\""), what + ": " + string.Join("\n", messages));
            Assert.Equal(opens ?? "P3", Cage.Choice.Chosen);
        }

        // The refused name still stands on the empty line, so the second press is still about that row.
        [Fact]
        public void A_second_Ctrl_Enter_does_not_pass_a_refused_name()
        {
            Open(null);
            WholeType("P1");
            var sent = new List<string>();
            var later = new Queue<Action>();
            var font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            using var talk = new WindowTalk(sent.Add, later.Enqueue, this, 1100, 700, WindowSettings.Install, KeptParts.Install, change => { },
                settings => "theme", change => { }, "RebarX", "1.2.3", NumberFormatInfo.InvariantInfo, font);
            talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
            void Say(string fields) => talk.Receive(PageMessage.Read("{\"v\":1," + fields + "}"));
            string[] Run()
            {
                while (later.Count > 0) later.Dequeue()();
                var all = sent.ToArray();
                sent.Clear();
                return all;
            }
            Say("\"t\":\"ready\",\"protocol\":1");
            Run();
            string page = "\"page\":\"" + _project.Key.Length + ":" + _project.Key + "pile-types\",\"table\":\"PileTypes\"";
            Say("\"t\":\"select\"," + page + ",\"row\":-1,\"column\":\"Type\",\"here\":true");
            Run();
            Say("\"t\":\"ready\",\"protocol\":1");
            string frame = Run().Last(m => m.StartsWith("{\"t\":\"frame\""));
            string own = frame.Substring(0, frame.IndexOf(",\"label\":\"Open this type's cage\"", StringComparison.Ordinal));
            string button = own.Substring(own.LastIndexOf("\"press\":", StringComparison.Ordinal) + 8);
            Say("\"t\":\"typed\"," + page + ",\"row\":-1,\"column\":\"Type\",\"edit\":1,\"text\":\"P1\",\"back\":false");
            for (int i = 0; i < 2; i++) Say("\"t\":\"press\",\"button\":" + button + ",\"confirmed\":false,\"rowKey\":true");
            Assert.DoesNotContain(Run(), m => m.StartsWith("{\"t\":\"frame\"") && m.Contains("\"page\":\"cage\",\"tab\""));
        }
    }
}
