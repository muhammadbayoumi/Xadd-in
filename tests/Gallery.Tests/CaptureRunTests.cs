using System;
using System.IO;
using System.Windows.Forms;
using mbi.gallery;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The capture's own run, on a made-up scenario that fails before its picture is taken, so no screen copy is
    /// needed: the backdrop and the surface show for a moment, and nothing is copied from the screen.
    /// </summary>
    public class CaptureRunTests
    {
        [Fact]
        public void A_scenario_that_throws_in_a_window_message_after_it_settled_is_recorded_failed_and_the_run_exits_1()
        {
            const string message = "thrown on a timer tick";
            var scenario = new Scenario("Made-up surface", "Throws after it settled", new[] { ScenarioSize.Content },
                ShowMode.Modal, () => ThrowsOnATick(message), form => true, form => new Marker[0]);
            string folder = Path.Combine(Path.GetTempPath(), "mbi-gallery-" + Guid.NewGuid().ToString("N"));
            try
            {
                int code = -1;
                Sta.Run(() => code = CaptureRun.Run(new[] { scenario }, folder), TimeSpan.FromSeconds(20));

                Assert.Equal(1, code);
                JToken record = JObject.Parse(File.ReadAllText(Path.Combine(folder, "capture.json")))["scenarios"][0];
                Assert.StartsWith("failed: InvalidOperationException: " + message, (string)record["result"]);
                Assert.False(File.Exists(Path.Combine(folder, CaptureRun.FileName(scenario, ScenarioSize.Content))),
                    "A failed scenario left a picture.");

                // The marker sheet names the picture as the picker does: one size, so no size in its heading.
                string sheet = File.ReadAllText(Path.Combine(folder, "markers.md"));
                Assert.Contains("## Made-up surface / Throws after it settled (Made-up-surface-Throws-after-it-settled.png)", sheet);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        /// <summary>
        /// A surface that settles at once and throws from a timer a moment later: the exception arrives while the
        /// capture waits for the desktop to compose, after Settle has returned.
        /// </summary>
        private static Form ThrowsOnATick(string message)
        {
            var form = new Form();
            var timer = new Timer { Interval = 50 };
            timer.Tick += (sender, e) =>
            {
                timer.Stop();
                throw new InvalidOperationException(message);
            };
            form.Shown += (sender, e) => timer.Start();
            form.Disposed += (sender, e) => timer.Dispose();
            return form;
        }
    }
}
