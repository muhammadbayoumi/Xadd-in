using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace mbi.gallery
{
    /// <summary>
    /// --capture: every scenario at every size, opened over a neutral backdrop, settled, copied from the screen
    /// and saved as a PNG with numbered markers; then markers.md, the marker sheet, and capture.json, how each
    /// picture was made (#142; harness-study 3.2-3.3, 11). The pictures are review material, never a baseline.
    /// </summary>
    public static class CaptureRun
    {
        /// <summary>Room around the surface for its shadow, and for markers that sit on its edge.</summary>
        private const int Margin = 40;

        /// <summary>Time for the desktop to compose the shadow and the focus after the surface settled.</summary>
        private static readonly TimeSpan Compose = TimeSpan.FromMilliseconds(300);

        /// <summary>The backdrop: a neutral grey the white surfaces and their shadows stand out on.</summary>
        public static readonly Color BackdropColour = Color.FromArgb(222, 222, 222);

        private static readonly Color MarkerColour = Color.FromArgb(194, 24, 91);

        /// <summary>Captures every scenario into <paramref name="folder"/>; 0 when every one was captured settled.</summary>
        public static int Run(IReadOnlyList<Scenario> scenarios, string folder)
        {
            List<string> clashes = scenarios.SelectMany(s => s.Sizes.Select(size => FileName(s, size)))
                .GroupBy(f => f, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (clashes.Count > 0)
                throw new InvalidOperationException("Two scenarios would save to the same file: " + string.Join(", ", clashes));

            Directory.CreateDirectory(folder);
            var records = new List<CaptureRecord>();

            using (var backdrop = new Backdrop())
            {
                // MOCK ONLY (#1132 step 3, as #1379's): MBIX_ONLY keeps the scenarios whose state holds it, or one of its
                // parts between "|".
                string only = Environment.GetEnvironmentVariable("MBIX_ONLY");
                foreach (Scenario scenario in scenarios.Where(x => string.IsNullOrEmpty(only)
                                                                    || only.Split('|').Any(part => x.State.Contains(part))))
                {
                    foreach (ScenarioSize size in scenario.Sizes)
                        records.Add(CaptureOne(scenario, size, backdrop, folder));
                }
            }

            File.WriteAllText(Path.Combine(folder, "markers.md"), MarkerSheet(records), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(folder, "capture.json"), Manifest(records), new UTF8Encoding(false));
            // MOCK ONLY (#1132 step 3): the page's words, from the code.
            if (Environment.GetEnvironmentVariable("MBIX_DUMP") != null) RebarXScenarios.Dump1132(Path.Combine(folder, "model-1132.json"));
            return records.All(r => r.Result == "captured") ? 0 : 1;
        }

        private static CaptureRecord CaptureOne(Scenario scenario, ScenarioSize size, Backdrop backdrop, string folder)
        {
            var record = new CaptureRecord(scenario, size, FileName(scenario, size));
            Form form = null;
            try
            {
                form = ScenarioHost.Build(scenario, size);

                Rectangle work = Screen.PrimaryScreen.WorkingArea;
                var area = new Rectangle(
                    work.X + Math.Max(0, (work.Width - form.Width) / 2 - Margin),
                    work.Y + Math.Max(0, (work.Height - form.Height) / 2 - Margin),
                    form.Width + Margin * 2,
                    form.Height + Margin * 2);
                backdrop.Cover(area);

                ScenarioHost.ShowAt(form, new Point(area.X + Margin, area.Y + Margin), backdrop);
                record.Settled = ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound);
                ScenarioHost.Pump(Compose);

                record.WindowAwareness = Native.WindowAwareness(form.Handle);
                record.WindowDpi = Native.WindowDpi(form.Handle);
                record.Bounds = Native.VisibleFrame(form.Handle, form.Bounds);

                List<Marker> markers = scenario.Markers(form).ToList();
                var placed = markers.Select(Place).ToList();
                record.Markers.AddRange(markers.Select(m => new MarkerRow(m.Element, m.Type)));

                string path;
                using (Bitmap picture = CopyArea(area, Native.CopyScreen, a => Native.ComposeWindows(a, BackdropColour), Native.OnInputDesktop(), out path))
                {
                    PaintMarkers(picture, area.Location, placed);

                    // The surface closes before its picture is saved: one that throws while it closes (FormClosing,
                    // FormClosed, Disposed) fails like one that throws while it is shown, and leaves no picture.
                    Form shown = form;
                    form = null;
                    ScenarioHost.Close(shown);

                    picture.Save(Path.Combine(folder, record.File), ImageFormat.Png);
                    // Named only once the picture is saved: a surface that threw while it closed has none ("none").
                    record.CapturePath = path;
                }
                record.Result = record.Settled ? "captured" : "captured before it settled";
            }
            catch (Exception ex)
            {
                // One scenario that fails is recorded, and the rest are still captured.
                record.Result = "failed: " + Describe(ex);
            }
            finally
            {
                // A surface that failed before it was closed is closed here. An exception from that close joins its
                // record: thrown out of this finally, it would stop the run with no capture.json.
                if (form != null)
                {
                    try
                    {
                        ScenarioHost.Close(form);
                    }
                    catch (Exception ex)
                    {
                        record.Result += "; then, while it closed: " + Describe(ex);
                    }
                }
            }
            return record;
        }

        // The screen when it can be read ("screen"); on a desktop of its own (no window on the user's screen), where only
        // the input desktop is composed and BitBlt is refused, the gallery's windows composed ("composed", no shadows; #648).
        internal static Bitmap CopyArea(Rectangle area, Func<Rectangle, Bitmap> copyScreen, Func<Rectangle, Bitmap> compose, bool onInputDesktop, out string path)
        {
            try
            {
                Bitmap screen = copyScreen(area);
                path = "screen";
                return screen;
            }
            catch (ScreenCopyException ex) when (ComposesInstead(ex, onInputDesktop))
            {
                path = "composed";
                return compose(area);
            }
        }

        /// <summary>
        /// Whether a refused screen copy gives way to the windows composed: the refusal a desktop of its own gives
        /// (ERROR_ACCESS_DENIED), and on a desktop that is not the user's any refusal, as the screen there is never read (a
        /// burst of ERROR_NOT_ENOUGH_MEMORY failed six states of a run, #1369). On the user's desktop any other failure stays
        /// a failure: a picture there never loses its shadows unseen.
        /// </summary>
        internal static bool ComposesInstead(ScreenCopyException ex, bool onInputDesktop) =>
            ex != null && (ex.Error == ErrorAccessDenied || !onInputDesktop);

        private const int ErrorAccessDenied = 5;

        private static string Describe(Exception ex) => ex.GetType().Name + ": " + ex.Message;

        /// <summary>Where a marker points on the screen: its part of the control, or the whole control.</summary>
        internal static Rectangle Place(Marker marker) =>
            marker.Area != null ? marker.Control.RectangleToScreen(marker.Area()) : ScreenBounds(marker.Control);

        private static Rectangle ScreenBounds(Control control)
        {
            var form = control as Form;
            if (form != null) return Native.VisibleFrame(form.Handle, form.Bounds);
            return control.RectangleToScreen(new Rectangle(Point.Empty, control.Size));
        }

        /// <summary>A dashed outline round each element and a numbered disc on its top-left corner.</summary>
        private static void PaintMarkers(Bitmap picture, Point origin, IReadOnlyList<Rectangle> elements)
        {
            const int Disc = 22;
            var discs = new List<Rectangle>();
            using (Graphics g = Graphics.FromImage(picture))
            using (var outline = new Pen(MarkerColour, 2f) { DashStyle = DashStyle.Dash })
            using (var fill = new SolidBrush(MarkerColour))
            using (var ring = new Pen(Color.White, 2f))
            using (var font = new Font("Segoe UI Semibold", 9f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int i = 0; i < elements.Count; i++)
                {
                    Rectangle element = elements[i];
                    element.Offset(-origin.X, -origin.Y);
                    g.DrawRectangle(outline, Rectangle.Inflate(element, 2, 2));

                    var disc = new Rectangle(element.X - Disc / 2, element.Y - Disc / 2, Disc, Disc);
                    while (discs.Any(d => d.IntersectsWith(disc))) disc.Offset(Disc + 2, 0);
                    discs.Add(disc);

                    g.FillEllipse(fill, disc);
                    g.DrawEllipse(ring, disc);
                    TextRenderer.DrawText(g, (i + 1).ToString(), font, disc, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
        }

        /// <summary>"ModernDialog / Confirm (Yes/No)" is saved as ModernDialog-Confirm-Yes-No.png.</summary>
        internal static string FileName(Scenario scenario, ScenarioSize size)
        {
            string name = scenario.Surface + " " + scenario.Label(size);
            var safe = new StringBuilder();
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c)) safe.Append(c);
                else if (safe.Length > 0 && safe[safe.Length - 1] != '-') safe.Append('-');
            }
            return safe.ToString().TrimEnd('-') + ".png";
        }

        private static string MarkerSheet(IReadOnlyList<CaptureRecord> records)
        {
            var sheet = new StringBuilder();
            sheet.AppendLine("# Marker sheet");
            sheet.AppendLine();
            sheet.AppendLine("Each picture in this folder carries numbered markers. Each row names what a marker points at.");
            foreach (CaptureRecord record in records)
            {
                sheet.AppendLine();
                sheet.AppendLine($"## {record.Title} ({record.File})");
                sheet.AppendLine();
                if (record.Markers.Count == 0)
                {
                    sheet.AppendLine(record.Result);
                    continue;
                }
                sheet.AppendLine("| Marker | Element | Type |");
                sheet.AppendLine("|---|---|---|");
                for (int i = 0; i < record.Markers.Count; i++)
                    sheet.AppendLine($"| {i + 1} | {record.Markers[i].Element.Replace("|", "\\|")} | {record.Markers[i].Type} |");
            }
            return sheet.ToString();
        }

        private static string Manifest(IReadOnlyList<CaptureRecord> records)
        {
            var manifest = new
            {
                tool = "mbi.gallery",
                version = typeof(CaptureRun).Assembly.GetName().Version.ToString(),
                capturedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                windows = WindowsBuild(),
                process = new
                {
                    bits = Environment.Is64BitProcess ? 64 : 32,
                    dpiAwareness = Native.ThreadAwareness(),
                    systemDpi = Native.SystemDpi()
                },
                monitors = Native.Monitors().Select(m => new
                {
                    device = m.Device,
                    primary = m.Primary,
                    bounds = new { x = m.Bounds.X, y = m.Bounds.Y, width = m.Bounds.Width, height = m.Bounds.Height },
                    dpi = m.Dpi,
                    scalePercent = m.ScalePercent
                }),
                backdrop = ColorTranslator.ToHtml(BackdropColour),
                scenarios = records.Select(r => new
                {
                    id = r.Id,
                    surface = r.Surface,
                    state = r.State,
                    size = r.Size,
                    file = r.File,
                    result = r.Result,
                    settled = r.Settled,
                    capturePath = r.CapturePath,
                    windowDpiAwareness = r.WindowAwareness,
                    windowDpi = r.WindowDpi,
                    bounds = new { x = r.Bounds.X, y = r.Bounds.Y, width = r.Bounds.Width, height = r.Bounds.Height },
                    markers = r.Markers.Count
                })
            };
            return JsonConvert.SerializeObject(manifest, Formatting.Indented);
        }

        private static string WindowsBuild()
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                object build = key?.GetValue("CurrentBuildNumber");
                object revision = key?.GetValue("UBR");
                object display = key?.GetValue("DisplayVersion");
                if (build == null) return Environment.OSVersion.VersionString;
                return $"{build}.{revision ?? 0}" + (display != null ? $" ({display})" : "");
            }
        }

        /// <summary>A borderless grey window behind the surface, so the picture holds nothing else of the desktop.</summary>
        private sealed class Backdrop : Form
        {
            public Backdrop()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = BackdropColour;
                TopMost = true;
            }

            protected override bool ShowWithoutActivation => true;

            public void Cover(Rectangle area)
            {
                Bounds = area;
                if (!Visible) Show();
                ScenarioHost.Pump(TimeSpan.FromMilliseconds(100));
            }
        }

        private sealed class MarkerRow
        {
            public MarkerRow(string element, string type)
            {
                Element = element;
                Type = type;
            }

            public string Element { get; }

            public string Type { get; }
        }

        private sealed class CaptureRecord
        {
            public CaptureRecord(Scenario scenario, ScenarioSize size, string file)
            {
                Id = scenario.Id;
                Title = scenario.Surface + " / " + scenario.Label(size);
                Surface = scenario.Surface;
                State = scenario.State;
                Size = size.Name;
                File = file;
            }

            public string Id { get; }

            /// <summary>The picture as the picker lists it: "ModernDialog / Info".</summary>
            public string Title { get; }

            public string Surface { get; }

            public string State { get; }

            public string Size { get; }

            public string File { get; }

            public string Result { get; set; } = "not captured";

            public bool Settled { get; set; }

            public string WindowAwareness { get; set; } = "Unknown";

            /// <summary>Which copy drew the picture: "screen", "composed", or "none" when there is no picture.</summary>
            public string CapturePath { get; set; } = "none";

            public int WindowDpi { get; set; }

            public Rectangle Bounds { get; set; }

            public List<MarkerRow> Markers { get; } = new List<MarkerRow>();
        }
    }
}
