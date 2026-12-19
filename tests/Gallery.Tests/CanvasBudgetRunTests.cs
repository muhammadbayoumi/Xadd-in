using System;
using System.IO;
using System.Linq;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The gallery's --budget command (#149, C4): its verdict and exit code, and budget.json written with the costs before
    /// the soak, so a soak that throws or a folder that cannot be written loses nothing measured (#852 gate SHOULD-1s).
    /// No window: the soak itself is tested in <see cref="CanvasBudgetTests"/>.
    /// </summary>
    public class CanvasBudgetRunTests
    {
        private static readonly string Rebarx = CanvasBudget.Measured.First(m => m.Budgeted).Name;

        [Fact]
        public void The_command_exits_0_only_when_no_budget_broke()
        {
            Assert.Equal(0, CanvasBudgetRun.ExitCode(new string[0]));
            Assert.Equal(1, CanvasBudgetRun.ExitCode(new[] { "a broken budget" }));
        }

        [Fact]
        public void The_verdict_holds_the_broken_costs_and_the_broken_soak_together()
        {
            var slow = new DrawCost { Scene = Rebarx, Dpi = 96, FullMs = CanvasBudget.FullDrawBudgetMs + 0.1, RepaintMs = 1 };
            var grown = Soak(gdi: CanvasBudget.HandleSlack + 1);

            var broken = CanvasBudgetRun.Broken(new[] { slow }, grown);

            Assert.Equal(2, broken.Count);
            Assert.Contains(broken, b => b.Contains("draws in"));
            Assert.Contains(broken, b => b.Contains("GDI objects"));
        }

        [Fact]
        public void Budget_json_holds_the_costs_before_the_soak_and_the_whole_report_after_it()
        {
            string folder = Path.Combine(Path.GetTempPath(), "mbi-budget-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var costs = new[] { new DrawCost { Scene = Rebarx, Dpi = 144, FullMs = 12.5, RepaintMs = 3.25 } };
                string path = Path.Combine(folder, "budget.json");

                CanvasBudgetRun.Write(folder, costs, TimeSpan.FromMinutes(60), null, null);
                string before = File.ReadAllText(path);
                Assert.Contains(Rebarx, before);
                Assert.Contains("\"soak\": null", before);
                Assert.Contains("\"broken\": null", before);

                CanvasBudgetRun.Write(folder, costs, TimeSpan.FromMinutes(60), Soak(), new string[0]);
                string after = File.ReadAllText(path);
                Assert.Contains(Rebarx, after);
                Assert.Contains("\"cycles\": 2", after);
                Assert.Contains("\"broken\": []", after);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        // A soak's report whose end is above its first sample by the given amount.
        private static SoakReport Soak(int gdi = 0)
        {
            var report = new SoakReport { Windows = 3, Cycles = 2 };
            report.Samples.Add(new ResourceSample { Cycle = 1, GdiObjects = 100, UserObjects = 50, PrivateBytes = 1 << 28, Buffers = 3 });
            report.Samples.Add(new ResourceSample { Cycle = 2, GdiObjects = 100 + gdi, UserObjects = 50, PrivateBytes = 1 << 28, Buffers = 3 });
            return report;
        }
    }
}
