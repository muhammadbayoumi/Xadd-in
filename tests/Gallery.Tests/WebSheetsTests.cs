using System;
using System.Collections.Generic;
using System.Linq;
using mbi.gallery;
using mbi.platform.designsystem;
using mbi.platform.modules;
using mbi.window.web;
using Oxygen.Tokens;
using Xunit;

namespace Gallery.Tests
{
    public class WebSheetsTests
    {
        [Fact]
        public void It_goes_through_the_types_and_the_looks_and_round_again()
        {
            var log = new WebLog();
            WebSheets sheets = RebarXScenarios.SampleSheets("supabase.light", "P2", log);
            var names = new List<string> { sheets.Name };
            for (int i = 0; i < 4; i++) { sheets.NextType(); names.Add(sheets.Name); }
            for (int i = 0; i < 6; i++) { sheets.NextLook(); names.Add(sheets.Name); }
            Assert.Equal(new[]
            {
                "P2, supabase.light", "P3, supabase.light", "P4, supabase.light", "P1, supabase.light", "P2, supabase.light",
                "P2, clay.dark", "P2, clay.light", "P2, mbi.dark", "P2, mbi.light", "P2, supabase.dark", "P2, supabase.light",
            }, names);

            // P1 is the first type, and has no cage.
            Assert.Equal("P2, clay.dark", RebarXScenarios.SampleSheets("clay.dark", null, log).Name);
        }

        [Fact]
        public void Every_type_has_its_own_sheet_or_the_reason_it_has_none()
        {
            var log = new WebLog();
            WebSheets sheets = RebarXScenarios.SampleSheets("clay.dark", null, log);
            foreach ((string mark, int number) in new[] { ("P2", 1), ("P3", 3), ("P4", 5) })
            {
                string sheet = sheets.Sheet();
                Assert.StartsWith("{\"t\":\"drawing\",\"v\":1,\"room\":\"side\",\"parts\":[{\"caption\":\"" + mark + ", Sheet " + number + "\",\"svg\":\"<svg ", sheet, StringComparison.Ordinal);
                Assert.Contains(">ELEVATION " + mark + " ", sheet, StringComparison.Ordinal);
                sheets.NextType();
            }
            Assert.Equal(WebMessages.WordsText("P1 has no elevation sheet: its cage isn't entered yet. Type its zones in Cage first."), sheets.Sheet());
            Assert.Empty(log.Lines);
        }

        [Theory]
        [InlineData("clay.light", false)]
        [InlineData("supabase.dark", true)]
        [InlineData("mbi.dark", true)]
        [InlineData("mbi.light", false)]
        public void A_look_is_its_packs_colours(string id, bool dark)
        {
            Pack pack = PackRegistry.All.Single(p => p.Id == id);
            Assert.Equal(WebMessages.ThemeText(id, dark, false, PackVariables.Of(pack)), RebarXScenarios.SampleSheets(id, null, new WebLog()).Look());
        }

        [Fact]
        public void A_type_or_a_look_that_is_not_there_is_refused()
        {
            var type = Assert.Throws<ArgumentException>(() => RebarXScenarios.SampleSheets("clay.dark", "P9", new WebLog()));
            Assert.Equal("There is no pile type P9. The project draws P1, P2, P3, P4.", type.Message);
            var look = Assert.Throws<ArgumentException>(() => RebarXScenarios.SampleSheets("pink", null, new WebLog()));
            Assert.Equal("There is no look pink.", look.Message);
        }
    }

    /// <summary>A module's log that keeps its lines.</summary>
    internal sealed class WebLog : IModuleLog
    {
        public readonly List<string> Lines = new List<string>();

        public void Info(string message) => Lines.Add(message);

        public void Warning(string message) => Lines.Add(message);

        public void Error(string message, Exception exception) => Lines.Add(message + " " + exception);
    }
}
