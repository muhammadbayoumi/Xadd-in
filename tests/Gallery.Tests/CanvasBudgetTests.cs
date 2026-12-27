using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.gallery;
using mbi.testing;
using Newtonsoft.Json;
using Xunit;
using Xunit.Abstractions;

namespace Gallery.Tests
{
    /// <summary>
    /// SP-S7's budgets (#149, C4; design 3.7, RK9). The soak's handle, memory and buffer budgets are asserted here; the
    /// times are reported (CI-SUMMARY), and asserted only by the gallery's --budget run on the owner's machine, as design
    /// 4.8 has the budget test do: a shared CI runner's times are not the owner's.
    /// </summary>
    public class CanvasBudgetTests
    {
        private readonly ITestOutputHelper output;

        public CanvasBudgetTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        [Fact]
        public void Every_scene_is_drawn_on_a_4K_canvas_at_every_dpi_and_its_cost_reported()
        {
            foreach (var measured in CanvasBudget.Measured)
            {
                foreach (int dpi in CanvasBudget.Dpis)
                {
                    DrawCost cost = null;
                    Sta.Run(() => cost = CanvasBudget.Cost(measured.Name, measured.Make, dpi, 3), TimeSpan.FromMinutes(2));
                    Assert.True(cost.FullMs > 0 && cost.RepaintMs > 0, $"{measured.Name} at {dpi} DPI: no time was measured.");
                    output.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "CI-SUMMARY: canvas 4K {0} at {1} DPI: full draw {2:0.0} ms, repaint {3:0.0} ms ({4}-bit)",
                        cost.Scene, cost.Dpi, cost.FullMs, cost.RepaintMs, IntPtr.Size * 8));
                }
            }
        }

        [Fact]
        public void Three_windows_drawing_for_many_cycles_keep_handles_and_memory_flat_and_release_hidden_buffers()
        {
            SoakReport report = IsolatedSoak();
            ResourceSample warm = report.Warm, end = report.End;
            string summary = string.Format(CultureInfo.InvariantCulture,
                "CI-SUMMARY: canvas soak, {0} windows, cycles {1}->{2}, {3} hides, buffers {4}->{5}, " +
                "GDI {6}->{7}, USER {8}->{9} (limit +{10} each), private {11}->{12} bytes " +
                "(growth {13}, limit {14}), managed {15}->{16} bytes",
                report.Windows, warm.Cycle, end.Cycle, report.Hides, warm.Buffers, end.Buffers,
                warm.GdiObjects, end.GdiObjects, warm.UserObjects, end.UserObjects, CanvasBudget.HandleSlack,
                warm.PrivateBytes, end.PrivateBytes, end.PrivateBytes - warm.PrivateBytes, CanvasBudget.GrowthBudgetBytes,
                warm.ManagedBytes, end.ManagedBytes);
            output.WriteLine(summary);

            Assert.Equal(CanvasBudget.SoakWindows, report.Windows);
            Assert.Equal(2 * CanvasBudget.WarmCycles, report.Cycles);
            Assert.Equal(CanvasBudget.WarmCycles, report.Warm.Cycle);
            Assert.Equal(CanvasBudget.SoakWindows * 2 * CanvasBudget.WarmCycles / 3, report.Hides);
            Assert.Equal(CanvasBudget.SoakWindows, report.End.Buffers);
            var broken = CanvasBudget.Broken(report);
            Assert.True(broken.Count == 0, summary + Environment.NewLine + string.Join(Environment.NewLine, broken));
        }

        // Private bytes and GUI handles cover the entire process, including the test runner.
        // Windows PowerShell supplies a fresh net48 STA on the inherited desktop for just this soak.
        private static SoakReport IsolatedSoak()
        {
            var start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                Arguments = "-NoProfile -NonInteractive -STA -Command \"$ErrorActionPreference='Stop'; " +
                    "[void][Reflection.Assembly]::LoadFrom($env:CanvasTestAssembly); [Gallery.Tests.CanvasSoak]::Run()\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.EnvironmentVariables["CanvasTestAssembly"] = new Uri(typeof(CanvasBudgetTests).Assembly.CodeBase).LocalPath;
            using (var child = Process.Start(start))
            {
                var json = child.StandardOutput.ReadToEndAsync();
                var error = child.StandardError.ReadToEndAsync();
                if (!child.WaitForExit((int)TimeSpan.FromMinutes(5).TotalMilliseconds))
                {
                    child.Kill();
                    throw new TimeoutException("Canvas soak exceeded five minutes.");
                }

                Assert.True(child.ExitCode == 0, $"Canvas soak exited with code {child.ExitCode}. {error.Result}");
                return JsonConvert.DeserializeObject<SoakReport>(json.Result);
            }
        }

        [Fact]
        public void A_soak_breaks_its_budget_by_growth_past_the_slack_and_by_any_buffer_fault()
        {
            SoakReport flat = Soak(gdi: CanvasBudget.HandleSlack, user: CanvasBudget.HandleSlack, bytes: CanvasBudget.GrowthBudgetBytes);
            Assert.Empty(CanvasBudget.Broken(flat));

            Assert.Contains("GDI objects", Assert.Single(CanvasBudget.Broken(Soak(gdi: CanvasBudget.HandleSlack + 1))));
            Assert.Contains("USER objects", Assert.Single(CanvasBudget.Broken(Soak(user: CanvasBudget.HandleSlack + 1))));
            Assert.Contains("Private bytes", Assert.Single(CanvasBudget.Broken(Soak(bytes: CanvasBudget.GrowthBudgetBytes + 1))));

            SoakReport faulted = Soak();
            faulted.BufferFaults.Add("Cycle 3, window 1: a hidden canvas holds its buffer.");
            Assert.Equal(faulted.BufferFaults, CanvasBudget.Broken(faulted));
        }

        [Fact]
        public void A_cost_breaks_its_budget_past_the_line_and_the_dense_scene_only_by_its_repaint()
        {
            string rebarx = CanvasBudget.Measured.First(m => m.Budgeted).Name;
            string dense = CanvasBudget.Measured.Single(m => !m.Budgeted).Name;
            var within = new DrawCost { Scene = rebarx, Dpi = 144, FullMs = CanvasBudget.FullDrawBudgetMs, RepaintMs = CanvasBudget.RepaintBudgetMs };
            Assert.Empty(CanvasBudget.Broken(new[] { within }));

            Assert.Contains("draws in", Assert.Single(CanvasBudget.Broken(new[] { new DrawCost { Scene = rebarx, Dpi = 96, FullMs = CanvasBudget.FullDrawBudgetMs + 0.1, RepaintMs = 1 } })));
            Assert.Contains("repaints in", Assert.Single(CanvasBudget.Broken(new[] { new DrawCost { Scene = rebarx, Dpi = 96, FullMs = 1, RepaintMs = CanvasBudget.RepaintBudgetMs + 0.1 } })));
            Assert.Empty(CanvasBudget.Broken(new[] { new DrawCost { Scene = dense, Dpi = 96, FullMs = 10 * CanvasBudget.FullDrawBudgetMs, RepaintMs = 1 } }));
            Assert.Contains("repaints in", Assert.Single(CanvasBudget.Broken(new[] { new DrawCost { Scene = dense, Dpi = 96, FullMs = 1, RepaintMs = CanvasBudget.RepaintBudgetMs + 0.1 } })));
        }

        // A soak's report whose end is above its first sample by the given amounts.
        private static SoakReport Soak(int gdi = 0, int user = 0, long bytes = 0)
        {
            var report = new SoakReport { Windows = 3, Cycles = 2 };
            report.Samples.Add(new ResourceSample { Cycle = 1, GdiObjects = 100, UserObjects = 50, PrivateBytes = 1 << 28, Buffers = 3 });
            report.Samples.Add(new ResourceSample { Cycle = 2, GdiObjects = 100 + gdi, UserObjects = 50 + user, PrivateBytes = (1 << 28) + bytes, Buffers = 3 });
            return report;
        }
    }

    public static class CanvasSoak
    {
        public static string Run()
        {
            string refusal = HiddenDesktop.Refusal("Canvas soak");
            if (refusal != null) throw new InvalidOperationException(refusal);
            ScenarioHost.PrepareProcess();
            var report = CanvasBudget.Soak(2 * CanvasBudget.WarmCycles, null, TimeSpan.FromMinutes(1), new Point(-20000, -20000));
            return JsonConvert.SerializeObject(report);
        }
    }
}
