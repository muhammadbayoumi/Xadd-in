using System;
using System.IO;
using mbi.platform.editing;
using mbi.window.pages;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class ResultsViewTests
    {
        [Fact]
        public void The_page_gets_the_pressure_loss_and_its_summary()
        {
            using var window = new WindowTalkTests();
            string message = Assert.Single(window.Results());
            Assert.Contains("\"caption\":\"Pressure loss\",\"lines\":[\"Losses in Pa.\"]", message);
            Assert.Contains("\"above\":[{\"title\":\"Summary\",\"lines\":[\"Ducts with a loss: 1 of 2.\"]}]", message);
            Assert.Contains("\"keys\":[0],\"copied\":[\"Mark\",\"Loss\"]", message);
            Assert.Contains("\"texts\":[\"D-01\",\"14.0\"]", message);
            Assert.Contains("\"texts\":[\"Total\",\"14.0\"]", message);
            Assert.Contains("\"total\":true", message);
            foreach (string field in new[] { "add", "newRow", "empty", "deleteOff" })
                Assert.DoesNotContain("\"" + field + "\"", message);
            string file = Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/results.data.js");
            string sample = "export const results = " + message + ";\n";
            Assert.True(File.Exists(file) && File.ReadAllText(file).Replace("\r\n", "\n") == sample, sample);
        }

        [Fact]
        public void Only_the_next_table_gets_the_notes_and_only_rounded_numbers_need_their_full_text()
        {
            using var window = new WindowTalkTests();
            var columns = new[] { new ResultColumn("Member", ResultColumnKind.Text), new ResultColumn("Mark", ResultColumnKind.Text),
                new ResultColumn("Shape", ResultColumnKind.Text), new ResultColumn("Value", ResultColumnKind.Number, "0.00") };
            var blank = CellValue.Empty;
            var rows = new[] { new[] { CellValue.FromText("<img src=x onerror=...>"), blank, blank, CellValue.FromNumber(3.861605332121488) },
                new[] { blank, blank, blank, blank } };
            var messages = window.Results(new ResultsBody(new[] {
                new ResultBlock("Notes"), new ResultBlock("First", table: new ResultTable("Schedule", columns, rows)),
                new ResultBlock("Second", table: new ResultTable("Details", columns, rows))
            }));
            Assert.Equal(2, messages.Length);
            Assert.Contains("\"tables\":[\"Schedule\",\"Details\"],\"id\":\"Schedule\"", messages[0]);
            Assert.Contains("\"above\":[{\"title\":\"Notes\",\"lines\":[]}]", messages[0]);
            Assert.Contains("\"keys\":[0,1]", messages[0]);
            Assert.Contains("\"texts\":[\"<img src=x onerror=...>\",\"\",\"\",\"3.86\"],\"more\":[{\"at\":3,\"open\":\"3.86160533212149\"}]", messages[0]);
            Assert.Contains("{\"id\":2,\"texts\":[\"\",\"\",\"\",\"\"]}", messages[0]);
            Assert.Contains("\"id\":\"Details\"", messages[1]);
            Assert.DoesNotContain("\"above\"", messages[1]);
            Assert.DoesNotContain("\"lines\"", messages[1]);
        }
    }
}
