using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace mbi.gallery
{
    /// <summary>
    /// The gallery's --budget command (#149, C4): SP-S7's measurement written to budget.json. Run it on a desktop of its
    /// own (no window on the user's screen), built as x86 for 32-bit Excel's view; the soak's windows are shown there.
    /// </summary>
    internal static class CanvasBudgetRun
    {
        /// <summary>The draws measured per scene and DPI; the median is reported.</summary>
        private const int Draws = 9;

        /// <summary>How often the soak takes a sample.</summary>
        private static readonly TimeSpan SampleEvery = TimeSpan.FromMinutes(1);

        /// <summary>
        /// Measures, writes budget.json into <paramref name="folder"/>, and returns 0 when every budget held, else 1. The
        /// costs are written before the soak starts, so a folder that cannot be written fails in minutes, and a soak that
        /// throws or is stopped keeps them; the whole report replaces them at the end.
        /// </summary>
        public static int Run(string folder, TimeSpan soak)
        {
            Directory.CreateDirectory(folder);
            var costs = new List<DrawCost>();
            foreach (var measured in CanvasBudget.Measured)
                foreach (int dpi in CanvasBudget.Dpis)
                    costs.Add(CanvasBudget.Cost(measured.Name, measured.Make, dpi, Draws));
            Write(folder, costs, soak, null, null);

            SoakReport report = CanvasBudget.Soak(0, soak, SampleEvery, new Point(0, 0));
            List<string> broken = Broken(costs, report);
            Write(folder, costs, soak, report, broken);
            return ExitCode(broken);
        }

        /// <summary>Every budget the costs and the soak broke, each a sentence.</summary>
        internal static List<string> Broken(IEnumerable<DrawCost> costs, SoakReport report) =>
            CanvasBudget.Broken(costs).Concat(CanvasBudget.Broken(report)).ToList();

        /// <summary>The command's exit code: 0 when no budget broke, else 1.</summary>
        internal static int ExitCode(IReadOnlyCollection<string> broken) => broken.Count == 0 ? 0 : 1;

        /// <summary>
        /// Writes budget.json into <paramref name="folder"/>. Before the soak, <paramref name="report"/> and
        /// <paramref name="broken"/> are null, and so are its soak and broken entries.
        /// </summary>
        internal static void Write(string folder, IReadOnlyList<DrawCost> costs, TimeSpan soak, SoakReport report, IReadOnlyList<string> broken)
        {
            var written = new
            {
                bits = IntPtr.Size * 8,
                budgets = new
                {
                    repaintMs = CanvasBudget.RepaintBudgetMs,
                    fullDrawMs = CanvasBudget.FullDrawBudgetMs,
                    handleSlack = CanvasBudget.HandleSlack,
                    growthBytes = CanvasBudget.GrowthBudgetBytes,
                },
                canvas4K = new { width = CanvasBudget.FourK.Width, height = CanvasBudget.FourK.Height },
                costs,
                soak = report == null ? null : new
                {
                    minutes = soak.TotalMinutes,
                    windows = report.Windows,
                    canvas = new { width = CanvasBudget.SoakCanvas.Width, height = CanvasBudget.SoakCanvas.Height },
                    cycles = report.Cycles,
                    samples = report.Samples,
                },
                broken,
            };
            File.WriteAllText(Path.Combine(folder, "budget.json"), JsonConvert.SerializeObject(written, Formatting.Indented), new UTF8Encoding(false));
        }
    }
}
