using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.gallery;
using mbi.window.webview;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class WebStartRunTests
    {
        [Fact]
        public void Rows_is_timed_only_when_the_browser_reports_a_row()
        {
            Sta.Run(() =>
            {
                using var window = new Form();
                long elapsed = 0;
                Task<string> Query()
                {
                    elapsed += 25;
                    return Task.FromResult(elapsed == 25 ? "false" : "true");
                }

                Assert.Equal(50, WebStartRun.WaitForRows(window, () => elapsed, Query));
                Assert.True(window.IsDisposed);
                Assert.Empty(Application.OpenForms);
            });
        }

        [Fact]
        public void An_unanswered_query_times_out_without_starting_another()
        {
            Sta.Run(() =>
            {
                using var window = new Form();
                var pending = new TaskCompletionSource<string>();
                int queries = 0;
                long elapsed = 59925;
                Task<string> Query()
                {
                    queries++;
                    return pending.Task;
                }

                var error = Assert.Throws<TimeoutException>(() =>
                    WebStartRun.WaitForRows(window, () => elapsed += 25, Query));
                Assert.Equal("The page showed no row within 60 seconds.", error.Message);
                Assert.Equal(1, queries);
                Assert.True(window.IsDisposed);
                Assert.Empty(Application.OpenForms);
            });
        }

        [Fact]
        public void The_median_excludes_the_first_opening()
        {
            Assert.Null(WebStartRun.LaterRowsMedian(new long[] { 900 }));
            Assert.Equal(400d, WebStartRun.LaterRowsMedian(new long[] { 900, 300, 500, 400 }));
            Assert.Equal(400d, WebStartRun.LaterRowsMedian(new long[] { 900, 300, 500 }));
            Assert.Equal(400.5, WebStartRun.LaterRowsMedian(new long[] { 900, 501, 300 }));
        }

        [Fact]
        public void An_impossible_folder_fails_before_opening_a_window()
        {
            string file = Path.GetTempFileName();
            try
            {
                var error = new StringWriter();
                var args = GalleryArguments.Parse(new[] { "--web-start", "1", Path.Combine(file, "out") });
                Sta.Run(() =>
                {
                    Assert.Equal(1, Program.RunCommand(args, ScenarioCatalog.All, error));
                    Assert.NotEmpty(error.ToString());
                    Assert.Empty(Application.OpenForms);
                });
            }
            finally { File.Delete(file); }
        }

        [RealBrowserFact]
        public void Each_opening_reads_the_copy_and_waits_for_rows()
        {
            var result = Measure("01-simple-pile.xlsx", 2);
            Assert.Equal(2, result["runs"].Count());
            foreach (var run in result["runs"])
            {
                Assert.True((long)run["read"] <= (long)run["window"]);
                Assert.True((long)run["window"] <= (long)run["rows"]);
            }
            Assert.Equal((long)result["runs"][1]["rows"], (double)result["laterRowsMedian"]);
        }

        [RealBrowserFact]
        public void One_sample_opening_has_no_read_or_later_median()
        {
            var result = Measure(null, 1);
            var run = Assert.Single(result["runs"]);
            Assert.Equal(JTokenType.Null, run["read"].Type);
            Assert.True((long)run["rows"] > 0);
            Assert.Equal(JTokenType.Null, result["laterRowsMedian"].Type);
        }

        private static JObject Measure(string name, int runs)
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                string folder = Path.Combine(root, "out");
                string[] args = { "--web-start", runs.ToString(), folder };
                if (name != null)
                {
                    string file = Path.Combine(root, name);
                    using (var source = typeof(WebStartRunTests).Assembly.GetManifestResourceStream("Cases/" + name))
                    using (var target = File.Create(file)) source.CopyTo(target);
                    args = new[] { args[0], args[1], folder, file };
                }
                Sta.Run(() =>
                {
                    var error = new StringWriter();
                    Assert.True(Program.RunCommand(GalleryArguments.Parse(args), ScenarioCatalog.All, error) == 0, error.ToString());
                    Assert.Empty(Application.OpenForms);
                }, TimeSpan.FromMinutes(3));
                string json = Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(folder, "webstart.json")));
                Assert.NotEqual('\uFEFF', json[0]);
                Assert.DoesNotContain(Path.GetFileName(root), json);
                var result = JObject.Parse(json);
                Assert.Equal(IntPtr.Size * 8, (int)result["bits"]);
                Assert.False(string.IsNullOrWhiteSpace((string)result["webview2"]));
                Assert.Equal(name, (string)result["file"]);
                return result;
            }
            finally
            {
                WebEngine.ReleaseAbandoned();
                Directory.Delete(root, true);
            }
        }
    }
}
