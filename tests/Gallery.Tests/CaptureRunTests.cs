using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The capture's own run, on made-up scenarios: the backdrop and each surface show for a moment. No assertion
    /// depends on a screen copy: CI does not promise a desktop, so each holds whether the copy succeeds or fails.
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
        /// FormClosing, FormClosed and Disposed run inside Close. A surface that throws there is recorded failed with
        /// no picture, and the run goes on: the scenario after it gets its own record, and capture.json and the
        /// marker sheet are written. One that fails while it is shown and throws again while it closes keeps both
        /// causes in its record.
        /// </summary>
        [Theory]
        [InlineData("FormClosing")]
        [InlineData("FormClosed")]
        [InlineData("Disposed")]
        [InlineData("Shown", "FormClosing")]
        public void A_scenario_that_throws_while_it_closes_is_recorded_failed_and_the_run_goes_on(params string[] handlers)
        {
            Scenario throwing = ThrowsIn(handlers);
            Scenario following = Plain("Follows");
            string folder = NewFolder();
            try
            {
                int code = -1;
                Sta.Run(() => code = CaptureRun.Run(new[] { throwing, following }, folder), CaptureBound);

                Assert.Equal(1, code);
                AssertRecordedFailedAndTheRunWentOn(folder, throwing, following, handlers);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        /// <summary>What a script reads from the same failure: exit 1, the reason in capture.json, nothing on standard error.</summary>
        [Fact]
        public void Through_the_command_line_a_surface_that_throws_while_it_closes_exits_1_with_its_record()
        {
            Scenario throwing = ThrowsIn("FormClosing");
            Scenario following = Plain("Follows");
            string folder = NewFolder();
            try
            {
                var error = new StringWriter();
                int code = -1;
                Sta.Run(() => code = Program.RunCommand(GalleryArguments.Parse(new[] { "--capture", folder }),
                    new[] { throwing, following }, error), CaptureBound);

                Assert.Equal(1, code);
                AssertRecordedFailedAndTheRunWentOn(folder, throwing, following, new[] { "FormClosing" });
                Assert.True(error.ToString().Length == 0, "The run started, so its reason belongs in capture.json, yet standard error reads: " + error);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private static readonly TimeSpan CaptureBound = TimeSpan.FromSeconds(20);

        private static string NewFolder() => Path.Combine(Path.GetTempPath(), "mbi-gallery-" + Guid.NewGuid().ToString("N"));

        private static void AssertRecordedFailedAndTheRunWentOn(string folder, Scenario throwing, Scenario following, string[] handlers)
        {
            JArray records = (JArray)JObject.Parse(File.ReadAllText(Path.Combine(folder, "capture.json")))["scenarios"];
            Assert.Equal(new[] { throwing.Id, following.Id }, records.Select(r => (string)r["id"]));

            string failed = (string)records[0]["result"];
            Assert.StartsWith("failed: InvalidOperationException: thrown in " + handlers[0], failed);
            foreach (string handler in handlers) Assert.Contains("thrown in " + handler, failed);
            Assert.DoesNotContain("thrown in", (string)records[1]["result"]);
            // Which copy drew each picture (#648): none where no picture was saved, even one copied before its surface
            // threw while it closed; the screen, or the composed windows on a desktop of its own, for a saved one.
            Assert.Equal("none", (string)records[0]["capturePath"]);
            Assert.Contains((string)records[1]["capturePath"], new[] { "screen", "composed" });

            Assert.False(File.Exists(Path.Combine(folder, CaptureRun.FileName(throwing, ScenarioSize.Content))),
                "A failed scenario left a picture.");
            Assert.True(File.Exists(Path.Combine(folder, "markers.md")), "The run wrote no marker sheet.");
        }

        private static Scenario Plain(string state)
        {
            return new Scenario("Made-up surface", state, new[] { ScenarioSize.Content }, ShowMode.Modal,
                () => new Form(), form => true, form => new Marker[0]);
        }

        /// <summary>A surface that throws in each handler named, each with "thrown in" and the handler's name.</summary>
        private static Scenario ThrowsIn(params string[] handlers)
        {
            return new Scenario("Made-up surface", "Throws in " + string.Join(" then ", handlers), new[] { ScenarioSize.Content },
                ShowMode.Modal, () => ThrowingForm(handlers), form => true, form => new Marker[0]);
        }

        private static Form ThrowingForm(string[] handlers)
        {
            var form = new Form();
            foreach (string handler in handlers)
            {
                string message = "thrown in " + handler;
                switch (handler)
                {
                    case "Shown":
                        form.Shown += (sender, e) => throw new InvalidOperationException(message);
                        break;
                    case "FormClosing":
                        form.FormClosing += (sender, e) => throw new InvalidOperationException(message);
                        break;
                    case "FormClosed":
                        form.FormClosed += (sender, e) => throw new InvalidOperationException(message);
                        break;
                    case "Disposed":
                        form.Disposed += (sender, e) => throw new InvalidOperationException(message);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(handlers), handler, "No such handler in this test.");
                }
            }
            return form;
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
