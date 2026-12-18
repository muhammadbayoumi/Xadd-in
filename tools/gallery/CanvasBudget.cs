using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.drawing;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>One scene's drawing cost on a 4K canvas at one DPI, in milliseconds: the median of its draws.</summary>
    public sealed class DrawCost
    {
        public string Scene { get; set; }
        public int Dpi { get; set; }
        /// <summary>A full draw: the scene painted into the back buffer, then shown (a new scene, view, palette, DPI or size).</summary>
        public double FullMs { get; set; }
        /// <summary>A repaint over a kept buffer: the buffer shown, with the selection drawn over it (hover, selection, focus).</summary>
        public double RepaintMs { get; set; }
    }

    /// <summary>The process's resources at one moment of the soak.</summary>
    public sealed class ResourceSample
    {
        public int Cycle { get; set; }
        public double Seconds { get; set; }
        public int GdiObjects { get; set; }
        public int UserObjects { get; set; }
        /// <summary>Private bytes after a full collection: what the process holds, managed and native.</summary>
        public long PrivateBytes { get; set; }
        public long ManagedBytes { get; set; }
        /// <summary>How many of the windows' canvases hold a back buffer: one per shown canvas, none per hidden one (RK9).</summary>
        public int Buffers { get; set; }
    }

    /// <summary>
    /// What a soak saw: a sample once its cycle has visited every state (<see cref="CanvasBudget.WarmCycles"/>), then at
    /// each interval and at its end; and every broken rule.
    /// </summary>
    public sealed class SoakReport
    {
        public int Windows { get; set; }
        public int Cycles { get; set; }
        public int Bits { get; set; }
        /// <summary>How many times a window was hidden and shown again: every third cycle, each window.</summary>
        public int Hides { get; set; }
        public List<ResourceSample> Samples { get; } = new List<ResourceSample>();
        /// <summary>A hidden canvas that held a buffer, or a shown one that held none: each a sentence.</summary>
        public List<string> BufferFaults { get; } = new List<string>();
        public ResourceSample Warm => Samples.First();
        public ResourceSample End => Samples.Last();
    }

    /// <summary>
    /// SP-S7's measurement (#149, C4; design 3.7, RK9): the canvas's drawing cost at 4K, and its memory and handles while
    /// three windows draw, zoom, select, hide and show for a time. It runs in the gallery on a desktop of its own, or in
    /// Gallery.Tests, never in Excel: the hour with three windows in 32-bit Excel is a later check in the owner's Excel, once
    /// R4 shows the canvas (the coordinator's ruling, 2026-12-18). The gallery built as x86 is the 32-bit measurement.
    /// </summary>
    public static class CanvasBudget
    {
        /// <summary>A 4K screen's size in pixels: the canvas at its largest, a pane tab maximised on it.</summary>
        public static readonly Size FourK = new Size(3840, 2160);

        /// <summary>The DPIs a 4K screen is used at: 100 %, 150 % (Windows' default for a 4K laptop) and 200 %.</summary>
        public static readonly int[] Dpis = { 96, 144, 192 };

        /// <summary>
        /// A repaint over the kept buffer, in ms: what the pointer and the keys cost. D-M7's 50 ms (design 2.4.5), a
        /// warning logged when module work in a state notification takes longer, taken as this session's own for a repaint.
        /// </summary>
        public const double RepaintBudgetMs = 50;

        /// <summary>
        /// A full draw of RebarX's scenes, in ms: what a zoom notch, a pan step or an edit costs. The design's 100 ms
        /// budget for the user's wait on a recalculation (design 4.8, an estimate), taken as this session's own for a draw.
        /// </summary>
        public const double FullDrawBudgetMs = 100;

        /// <summary>How many GDI or USER objects the soak may end with above its first cycle: the session's own, for counters that settle.</summary>
        public const int HandleSlack = 8;

        /// <summary>How many bytes the process may hold at the soak's end above its first cycle: the session's own value.</summary>
        public const long GrowthBudgetBytes = 16L * 1024 * 1024;

        /// <summary>The soak's windows: three, as SP-S7 names, each with a canvas this size in pixels.</summary>
        public const int SoakWindows = 3;

        public static readonly Size SoakCanvas = new Size(1280, 720);

        /// <summary>
        /// The cycles after which the soak has visited every state its steps make (the scenes repeat every 3 cycles, the hide
        /// every 3, the palette every 4 and the DPI every 10): their least common multiple. Its first sample is taken here,
        /// so a cache that fills on a state's first visit is not counted as growth. Seen in the hour of 2026-12-18: GDI
        /// objects rose from 61 to 71 by the first minute, then stayed at 71 for 17,653 cycles.
        /// </summary>
        public const int WarmCycles = 60;

        /// <summary>The scenes measured: RebarX's two (budgeted) and the dense fake (reported only: no module draws one in phase 1).</summary>
        public static readonly (string Name, Func<string, Scene> Make, bool Budgeted)[] Measured =
        {
            ("rebarx-elevation", CanvasScenes.Elevation, true),
            ("rebarx-section", CanvasScenes.Section, true),
            ("dense-" + CanvasScenes.DenseShapes, CanvasScenes.Dense, false),
        };

        /// <summary>
        /// Draws a scene on a 4K canvas that has no window, as a paint message draws it: through WinForms' own double buffer
        /// (<see cref="BufferedGraphicsManager.Current"/>, which a control with OptimizedDoubleBuffer paints through) onto a
        /// 4K device context, as a window's is. Neither DrawToBitmap nor a GDI+ bitmap's context is used: each copies the
        /// whole 4K image on every draw, and costs more than the canvas itself (about 590 ms for a control that only clears,
        /// measured on the owner's machine, 2026-12-18). Each full draw alternates two versions of the scene, so
        /// the buffer is painted again; each repaint draws the same one with its first entity selected. Runs on an STA thread.
        /// </summary>
        public static DrawCost Cost(string name, Func<string, Scene> make, int dpi, int draws)
        {
            if (draws < 1) throw new ArgumentOutOfRangeException(nameof(draws), draws, "At least one draw.");
            Scene a = make("cost-a"), b = make("cost-b");
            using (var canvas = new PaintedCanvas { Size = FourK, Palette = DrawingPalettes.From(PackRegistry.ClayLight) })
            using (var target = new ScreenLike(FourK))
            {
                Graphics screen = target.Graphics;
                canvas.ApplyDpi(dpi);
                var full = new List<double>();
                for (int i = 0; i <= draws; i++)
                {
                    canvas.Scene = i % 2 == 0 ? a : b;
                    double ms = Time(() => canvas.PaintInto(screen));
                    if (i > 0) full.Add(ms);   // the first draw also warms the code and the fonts
                }

                // What was timed is what it is called: each full draw painted the scene, and no repaint did.
                if (canvas.ScenePaints != draws + 1) throw new InvalidOperationException(name + ": " + canvas.ScenePaints + " scene paints in " + (draws + 1) + " full draws.");
                canvas.Select(new SceneEntities(canvas.Scene).Order.FirstOrDefault());
                if (canvas.Selected.IsEmpty) throw new InvalidOperationException(name + ": the repaint has no entity selected.");
                canvas.PaintInto(screen);
                var repaint = new List<double>();
                for (int i = 0; i < draws; i++) repaint.Add(Time(() => canvas.PaintInto(screen)));
                if (canvas.ScenePaints != draws + 1) throw new InvalidOperationException(name + ": a repaint painted the scene again.");
                if (!canvas.HasBuffer) throw new InvalidOperationException(name + " drew nothing: the canvas holds no buffer.");
                return new DrawCost { Scene = name, Dpi = dpi, FullMs = Median(full), RepaintMs = Median(repaint) };
            }
        }

        /// <summary>
        /// Opens <see cref="SoakWindows"/> windows at <paramref name="location"/> and runs <paramref name="cycles"/> cycles
        /// (or until <paramref name="until"/> passes, when it is given): each window takes a new version of the next scene,
        /// selects and clears, is resized, and now and then changes palette and DPI, and is hidden and shown again. A sample
        /// is taken after <see cref="WarmCycles"/>, every <paramref name="sampleEvery"/>, and after the last. Runs on an STA thread.
        /// </summary>
        public static SoakReport Soak(int cycles, TimeSpan? until, TimeSpan sampleEvery, Point location)
        {
            var report = new SoakReport { Windows = SoakWindows, Bits = IntPtr.Size * 8 };
            var forms = new List<Form>();
            var watch = Stopwatch.StartNew();
            var screen = new ScreenLike(SoakCanvas);
            try
            {
                for (int w = 0; w < SoakWindows; w++)
                {
                    Form form = CanvasScenarios.Open(new PaintedCanvas(), CanvasScenes.Empty(), PackRegistry.ClayLight);
                    form.ClientSize = SoakCanvas;
                    forms.Add(form);
                    ScenarioHost.ShowAt(form, new Point(location.X + 40 * w, location.Y + 40 * w), null);
                }

                TimeSpan nextSample = TimeSpan.Zero;
                int cycle = 0;
                while (until.HasValue ? watch.Elapsed < until.Value : cycle < cycles)
                {
                    cycle++;
                    for (int w = 0; w < forms.Count; w++) Step(forms[w], screen.Graphics, cycle, w, report);
                    if (cycle == WarmCycles || (cycle > WarmCycles && watch.Elapsed >= nextSample))
                    {
                        report.Samples.Add(Sample(cycle, watch.Elapsed, forms));
                        nextSample = watch.Elapsed + sampleEvery;
                    }
                }

                report.Cycles = cycle;
                report.Samples.Add(Sample(cycle, watch.Elapsed, forms));
                return report;
            }
            finally
            {
                foreach (Form form in forms) ScenarioHost.Close(form);
                screen.Dispose();
            }
        }

        /// <summary>The rules the soak keeps (RK9): each broken one as a sentence; none when the budgets hold.</summary>
        public static IReadOnlyList<string> Broken(SoakReport soak)
        {
            var broken = new List<string>(soak.BufferFaults);
            ResourceSample warm = soak.Warm, end = soak.End;
            if (end.GdiObjects - warm.GdiObjects > HandleSlack)
                broken.Add(string.Format(CultureInfo.InvariantCulture, "GDI objects grew from {0} to {1} over {2} cycles.", warm.GdiObjects, end.GdiObjects, soak.Cycles));
            if (end.UserObjects - warm.UserObjects > HandleSlack)
                broken.Add(string.Format(CultureInfo.InvariantCulture, "USER objects grew from {0} to {1} over {2} cycles.", warm.UserObjects, end.UserObjects, soak.Cycles));
            if (end.PrivateBytes - warm.PrivateBytes > GrowthBudgetBytes)
                broken.Add(string.Format(CultureInfo.InvariantCulture, "Private bytes grew by {0:0.0} MB over {1} cycles.", (end.PrivateBytes - warm.PrivateBytes) / 1048576.0, soak.Cycles));
            return broken;
        }

        /// <summary>The costs over their budgets, each as a sentence: RebarX's scenes only, as <see cref="Measured"/> marks them.</summary>
        public static IReadOnlyList<string> Broken(IEnumerable<DrawCost> costs)
        {
            var budgeted = new HashSet<string>(Measured.Where(m => m.Budgeted).Select(m => m.Name));
            var broken = new List<string>();
            foreach (DrawCost cost in costs)
            {
                if (cost.RepaintMs > RepaintBudgetMs)
                    broken.Add(string.Format(CultureInfo.InvariantCulture, "{0} at {1} DPI repaints in {2:0.0} ms (budget {3} ms).", cost.Scene, cost.Dpi, cost.RepaintMs, RepaintBudgetMs));
                if (budgeted.Contains(cost.Scene) && cost.FullMs > FullDrawBudgetMs)
                    broken.Add(string.Format(CultureInfo.InvariantCulture, "{0} at {1} DPI draws in {2:0.0} ms (budget {3} ms).", cost.Scene, cost.Dpi, cost.FullMs, FullDrawBudgetMs));
            }

            return broken;
        }

        // One window's turn in one cycle. Each paint is the canvas's own, through WinForms' double buffer, called here: a
        // window off the screen of a desktop that is not composed gets no paint message (CanvasScenarios.IsSettled).
        private static void Step(Form form, Graphics screen, int cycle, int window, SoakReport report)
        {
            var canvas = (PaintedCanvas)CanvasScenarios.CanvasOf(form);
            var made = Measured[(cycle + window) % Measured.Length];
            canvas.Scene = made.Make("soak-" + cycle.ToString(CultureInfo.InvariantCulture));
            if (cycle % 2 == 0) canvas.Palette = DrawingPalettes.From(cycle % 4 == 0 ? PackRegistry.ClayLight : PackRegistry.ClayDark);
            if (cycle % 5 == 0) canvas.ApplyDpi(canvas.Dpi == 96 ? 144 : 96);
            form.ClientSize = new Size(SoakCanvas.Width - 40 * (cycle % 2), SoakCanvas.Height);
            canvas.PaintInto(screen);
            canvas.Select(new SceneEntities(canvas.Scene).Order.FirstOrDefault());
            canvas.PaintInto(screen);
            canvas.Select(default(EntityRef));
            canvas.FitToExtents();
            canvas.PaintInto(screen);
            if (!canvas.HasBuffer) report.BufferFaults.Add("Cycle " + cycle + ", window " + window + ": a shown canvas holds no buffer.");
            if (cycle % 3 == 0)
            {
                form.Hide();
                report.Hides++;
                if (canvas.HasBuffer) report.BufferFaults.Add("Cycle " + cycle + ", window " + window + ": a hidden canvas holds its buffer.");
                form.Show();
                canvas.PaintInto(screen);
            }

            Application.DoEvents();
        }

        private static ResourceSample Sample(int cycle, TimeSpan elapsed, IEnumerable<Form> forms)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            using (Process self = Process.GetCurrentProcess())
            {
                return new ResourceSample
                {
                    Cycle = cycle,
                    Seconds = Math.Round(elapsed.TotalSeconds, 1),
                    GdiObjects = (int)GetGuiResources(self.Handle, GdiObjectsFlag),
                    UserObjects = (int)GetGuiResources(self.Handle, UserObjectsFlag),
                    PrivateBytes = self.PrivateMemorySize64,
                    ManagedBytes = GC.GetTotalMemory(false),
                    Buffers = forms.Count(f => CanvasScenarios.CanvasOf(f).HasBuffer),
                };
            }
        }

        private static double Time(Action draw)
        {
            var watch = Stopwatch.StartNew();
            draw();
            return watch.Elapsed.TotalMilliseconds;
        }

        private static double Median(List<double> values)
        {
            values.Sort();
            int n = values.Count;
            return Math.Round(n % 2 == 1 ? values[n / 2] : (values[n / 2 - 1] + values[n / 2]) / 2, 1);
        }

        private const uint GdiObjectsFlag = 0, UserObjectsFlag = 1;

        /// <summary>The shipped canvas, painted as WinForms paints a double-buffered control, with no window.</summary>
        private sealed class PaintedCanvas : DrawingCanvas
        {
            /// <summary>How many times the scene itself was painted into the back buffer.</summary>
            public int ScenePaints { get; private set; }

            protected override void PaintScene(Graphics graphics, Scene drawn, ViewTransform through)
            {
                ScenePaints++;
                base.PaintScene(graphics, drawn, through);
            }

            public void PaintInto(Graphics screen)
            {
                var all = new Rectangle(Point.Empty, ClientSize);
                using (BufferedGraphics buffered = BufferedGraphicsManager.Current.Allocate(screen, all))
                {
                    OnPaint(new PaintEventArgs(buffered.Graphics, all));
                    buffered.Render(screen);
                }
            }
        }

        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr process, uint flags);

        /// <summary>A device context in memory holding a 32-bit DIB section: drawn on, and blitted to, as a window's is.</summary>
        private sealed class ScreenLike : IDisposable
        {
            private readonly IntPtr dc, bitmap, was;

            public ScreenLike(Size size)
            {
                dc = CreateCompatibleDC(IntPtr.Zero);
                var header = new BitmapInfoHeader
                {
                    Size = Marshal.SizeOf(typeof(BitmapInfoHeader)), Width = size.Width, Height = -size.Height, Planes = 1, BitCount = 32,
                };
                bitmap = CreateDIBSection(dc, ref header, 0, out IntPtr unused, IntPtr.Zero, 0);
                if (dc == IntPtr.Zero || bitmap == IntPtr.Zero)
                {
                    Dispose();
                    throw new InvalidOperationException("No 4K device context could be made.");
                }

                was = SelectObject(dc, bitmap);
                Graphics = Graphics.FromHdc(dc);
            }

            public Graphics Graphics { get; }

            public void Dispose()
            {
                Graphics?.Dispose();
                if (was != IntPtr.Zero) SelectObject(dc, was);
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                if (dc != IntPtr.Zero) DeleteDC(dc);
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct BitmapInfoHeader
            {
                public int Size, Width, Height;
                public short Planes, BitCount;
                public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
            }

            [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
            [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);
            [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr gdiObject);
            [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr gdiObject);
            [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        }
    }
}
