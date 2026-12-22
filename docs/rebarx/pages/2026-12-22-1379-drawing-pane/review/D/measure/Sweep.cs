using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using DrawingCanvas = mbi.platform.drawing.DrawingCanvas;
using SceneLabel = mbi.platform.drawing.Label;
using SceneRenderer = mbi.platform.drawing.SceneRenderer;
using ViewTransform = mbi.platform.drawing.ViewTransform;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// Measurement 9 again, windowless, at 96, 144 and 192 DPI: the gallery's sweep (RebarXScenarios.Mock1379.cs:357-418,
    /// Ink at :454-474) on the O1 A elevation canvas of the gallery's own sample (TableEditorSamples, RebarXScenarios.SampleRows),
    /// the canvas painted through its own OnPaint into a bitmap in place of Refresh. 144 DPI should give the sheet's 364.
    /// </summary>
    internal static class SweepRun
    {
        public static void Run()
        {
            foreach (bool five in new[] { false, true })
                foreach (int bodyDipW in new[] { 262, 319 })   // the 600 window's body (393 px @144) and the 1100 window's (479 px @144)
                    foreach (int dpi in new[] { 96, 120, 144, 168, 192 })
                        One(five, bodyDipW, dpi);
        }

        private static void One(bool five, int bodyDipW, int dpi)
        {
            RebarXDrawingTab.MockO1A = true;
            RebarXDrawingTab.MockNoMark = "keep";
            ElevationScene.MockDensity = "c";
            var ctx = new Ctx(dpi);
            var content = new RebarXContent(ctx, new StoreReader(Samples(five)), hasher: TextHasher.Instance);
            var body = (Panel)content.CreateTabBody(RebarXDrawingTab.TabId);
            body.Size = new Size(Px(bodyDipW, dpi), Px(297, dpi));
            DrawingCanvas canvas = Descendants(body).OfType<DrawingCanvas>().First(c => (c.AccessibleName ?? "").StartsWith("Elevation", StringComparison.Ordinal));
            MethodInfo onPaint = typeof(Control).GetMethod("OnPaint", BindingFlags.Instance | BindingFlags.NonPublic);
            var overlaps = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var unmeasured = 0;
            int widthPx = canvas.Width;
            int laidOut = canvas.Height;
            // As the gallery's sweep does (Mock1379.cs:364-367): O1 A's layout held off while the heights are asked.
            RebarXDrawingTab.MockO1A = false;
            using (var renderer = new SceneRenderer(canvas.Palette))
            {
                for (int dip = 100; dip <= 700; dip += 2)
                {
                    int asked = (int)Math.Round(dip * dpi / 96.0);
                    canvas.Height = asked;
                    using (var bitmap = new Bitmap(Math.Max(1, canvas.Width), asked))
                    using (Graphics g = Graphics.FromImage(bitmap))
                        onPaint.Invoke(canvas, new object[] { new PaintEventArgs(g, new Rectangle(0, 0, canvas.Width, asked)) });
                    ViewTransform view = canvas.View;
                    if (view == null || canvas.Scene == null || canvas.Height != asked || view.Device.Height != asked)
                    {
                        unmeasured++;
                        continue;
                    }
                    List<SceneLabel> labels = canvas.Scene.Layers.SelectMany(l => l.Primitives).OfType<SceneLabel>().Where(l => l.Angle == 0).ToList();
                    List<RectangleF> boxes = labels.Select(l => Ink(l, view, renderer)).ToList();
                    for (int i = 0; i < boxes.Count; i++)
                        for (int j = i + 1; j < boxes.Count; j++)
                        {
                            if (boxes[i].IsEmpty || boxes[j].IsEmpty) continue;
                            RectangleF both = RectangleF.Intersect(boxes[i], boxes[j]);
                            if (!(both.Width > 0.5f && both.Height > 0.5f)) continue;
                            string key = labels[i].Text + " | " + labels[j].Text;
                            if (!overlaps.TryGetValue(key, out int top) || dip > top) overlaps[key] = dip;
                            if (dip == 364) Console.WriteLine("      at 364 DIP: " + key.Replace("\n", " / ") + "  overlap " + both.Width.ToString("0.0", CultureInfo.InvariantCulture) + " x " + both.Height.ToString("0.0", CultureInfo.InvariantCulture) + " px");
                        }
                }
            }
            RebarXDrawingTab.MockO1A = true;
            int last = overlaps.Count == 0 ? 0 : overlaps.Values.Max();
            Console.WriteLine((five ? "five-cut P1" : "sample P1  ") + "  body " + bodyDipW + " DIP wide (elevation " + widthPx + " px, laid out "
                              + laidOut + " px = " + (laidOut * 96.0 / dpi).ToString("0", CultureInfo.InvariantCulture) + " DIP)  @" + dpi
                              + " DPI: last overlap at " + last + " DIP -> floor " + (last + 2) + " DIP; unmeasured heights " + unmeasured);
            foreach (KeyValuePair<string, int> pair in overlaps.OrderByDescending(p => p.Value).Take(3))
                Console.WriteLine("      up to " + pair.Value + ": " + pair.Key.Replace("\n", " / "));
            content.Dispose();
        }

        // Other pile shapes than the sample's P1: each type chosen on Pile types (the pane follows it), its elevation swept at
        // 96, 144 and 192 DPI in the 600 window's pane, by the same rule as measurement 9.
        public static int[] Dpis = { 144, 96, 192 };

        public static void Shapes()
        {
            foreach (int dpi in Dpis)
            {
                RebarXDrawingTab.MockO1A = true;
                RebarXDrawingTab.MockNoMark = "keep";
                ElevationScene.MockDensity = "c";
                var ctx = new Ctx(dpi);
                InMemoryTableStore store = Samples(false, extra: true);
                var content = new RebarXContent(ctx, new StoreReader(store), hasher: TextHasher.Instance);
                var body = (Panel)content.CreateTabBody(RebarXDrawingTab.TabId);
                body.Size = new Size(Px(262, dpi), Px(297, dpi));
                string typeHeader = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
                foreach (RowSnapshot row in content.Reads[RebarXTables.PileTypes].Snapshot.Rows)
                {
                    string mark = PileInput.MarkOf(row[typeHeader]);
                    content.Content.Page(RebarXContent.PileTypesPage).Selection.Select(
                        new PageSelection(RebarXTables.PileTypes.TableId, row.Key, row.SheetRow), SelectionSource.Page);
                    DrawingCanvas canvas = Descendants(body).OfType<DrawingCanvas>().FirstOrDefault(c => c.AccessibleName == "Elevation, " + mark);
                    if (canvas == null)
                    {
                        Console.WriteLine(mark + " @" + dpi + ": no elevation (left out?) D2 «" + content.Content.Tabs[0].Heading + "»; words: "
                                          + string.Join(" / ", Descendants(body).OfType<Label>().Select(l => l.Text)));
                        continue;
                    }
                    int laidOut = canvas.Height;
                    SortedDictionary<string, int> overlaps = SweepCanvas(canvas, dpi, out int unmeasured);
                    int last = overlaps.Count == 0 ? 0 : overlaps.Values.Max();
                    Console.WriteLine(mark + " @" + dpi + " DPI: laid out " + (laidOut * 96.0 / dpi).ToString("0", CultureInfo.InvariantCulture)
                                      + " DIP; last overlap at " + last + " DIP -> floor " + (last + 2) + "; unmeasured " + unmeasured);
                    foreach (KeyValuePair<string, int> pair in overlaps.OrderByDescending(p => p.Value).Take(4))
                        Console.WriteLine("      up to " + pair.Value + ": " + pair.Key.Replace("\n", " / "));
                }
                content.Dispose();
            }
        }

        private static SortedDictionary<string, int> SweepCanvas(DrawingCanvas canvas, int dpi, out int unmeasured)
        {
            MethodInfo onPaint = typeof(Control).GetMethod("OnPaint", BindingFlags.Instance | BindingFlags.NonPublic);
            var overlaps = new SortedDictionary<string, int>(StringComparer.Ordinal);
            unmeasured = 0;
            int saved = canvas.Height;
            RebarXDrawingTab.MockO1A = false;
            try
            {
                using (var renderer = new SceneRenderer(canvas.Palette))
                {
                    for (int dip = 100; dip <= 900; dip += 2)
                    {
                        int asked = (int)Math.Round(dip * dpi / 96.0);
                        canvas.Height = asked;
                        using (var bitmap = new Bitmap(Math.Max(1, canvas.Width), asked))
                        using (Graphics g = Graphics.FromImage(bitmap))
                            onPaint.Invoke(canvas, new object[] { new PaintEventArgs(g, new Rectangle(0, 0, canvas.Width, asked)) });
                        ViewTransform view = canvas.View;
                        if (view == null || canvas.Scene == null || canvas.Height != asked || view.Device.Height != asked)
                        {
                            unmeasured++;
                            continue;
                        }
                        List<SceneLabel> labels = canvas.Scene.Layers.SelectMany(l => l.Primitives).OfType<SceneLabel>().Where(l => l.Angle == 0).ToList();
                        List<RectangleF> boxes = labels.Select(l => Ink(l, view, renderer)).ToList();
                        for (int i = 0; i < boxes.Count; i++)
                            for (int j = i + 1; j < boxes.Count; j++)
                            {
                                if (boxes[i].IsEmpty || boxes[j].IsEmpty) continue;
                                RectangleF both = RectangleF.Intersect(boxes[i], boxes[j]);
                                if (!(both.Width > 0.5f && both.Height > 0.5f)) continue;
                                string key = labels[i].Text + " | " + labels[j].Text;
                                if (!overlaps.TryGetValue(key, out int top) || dip > top) overlaps[key] = dip;
                                if (dip == 364) Console.WriteLine("      at the floor, 364 DIP: " + key.Replace("\n", " / ") + "  ink boxes overlap "
                                    + both.Width.ToString("0.0", CultureInfo.InvariantCulture) + " x " + both.Height.ToString("0.0", CultureInfo.InvariantCulture)
                                    + " px (" + (both.Height * 96.0 / dpi).ToString("0.0", CultureInfo.InvariantCulture) + " DIP deep)");
                            }
                    }
                }
            }
            finally
            {
                RebarXDrawingTab.MockO1A = true;
                canvas.Height = saved;
            }
            return overlaps;
        }

        // The gallery's Ink, RebarXScenarios.Mock1379.cs:454-474, as it stands at d1e40ee0.
        private static RectangleF Ink(SceneLabel label, ViewTransform view, SceneRenderer renderer)
        {
            double em = view.DeviceLength(label.Size, label.Unit);
            SizeF box = renderer.Measure(label, em);
            if (box.IsEmpty) return RectangleF.Empty;
            (double across, double down) = SceneLabel.BoxOffset(label.Alignment);
            float dx = (float)(across * box.Width), dy = (float)(down * box.Height);
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            using (var family = new FontFamily(SceneRenderer.LabelTypeface))
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                format.FormatFlags |= StringFormatFlags.NoClip | StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                format.Alignment = across == 0 ? StringAlignment.Near : across == -1 ? StringAlignment.Far : StringAlignment.Center;
                float x = format.Alignment == StringAlignment.Near ? dx : format.Alignment == StringAlignment.Far ? dx + box.Width : dx + box.Width / 2;
                path.AddString(label.Text, family, (int)FontStyle.Regular, (float)(Math.Round(em * 10) / 10), new PointF(x, dy), format);
                RectangleF ink = path.GetBounds();
                PointF at = view.ToDevice(label.Anchor);
                ink.Offset(at);
                return ink;
            }
        }

        private static int Px(int dip, int dpi) => (int)Math.Round(dip * dpi / 96.0);

        // The gallery's sample tables (TableEditorSamples and RebarXScenarios.SampleRows at d1e40ee0); with five, P1's spiral
        // zones are Mock1379's FiveCutRows.
        private static InMemoryTableStore Samples(bool five, bool extra = false)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            var laps = new HashSet<string> { "Longitudinal lap", "Spiral lap", "Ring lap" };
            Add(store, RebarXTables.Settings, new[] { RebarXTables.Settings.Columns.Select(c => laps.Contains(c.Header) ? N(60) : start[c.Header]).ToArray() });
            Add(store, RebarXTables.PileTypes, new[]
            {
                new[] { T("P1"), N(1200), CellValue.Empty, N(18000), CellValue.Empty, CellValue.Empty },
                new[] { T("P2"), N(900), CellValue.Empty, N(14000), CellValue.Empty, CellValue.Empty },
                new[] { T("P3"), N(600), N(100), N(10000), CellValue.Empty, CellValue.Empty },
            }.Concat(!extra ? new CellValue[0][] : new[]
            {
                new[] { T("P4"), N(600), CellValue.Empty, N(30000), CellValue.Empty, CellValue.Empty },
                new[] { T("P5"), N(1500), CellValue.Empty, N(12000), CellValue.Empty, CellValue.Empty },
                new[] { T("P6"), N(800), CellValue.Empty, N(24000), CellValue.Empty, CellValue.Empty },
                new[] { T("P7"), N(1000), CellValue.Empty, N(36000), CellValue.Empty, CellValue.Empty },
                new[] { T("P8"), N(600), CellValue.Empty, N(40000), CellValue.Empty, CellValue.Empty },
                new[] { T("P9"), N(1200), CellValue.Empty, N(18000), CellValue.Empty, CellValue.Empty },
            }));
            Add(store, RebarXTables.LongitudinalZones, new[]
            {
                R("P1", 1, 10000, 20, 25), R("P1", 2, 8000, 10, 25), R("P2", 1, 8000, 14, 20), R("P2", 2, 6000, 8, 20), R("P3", 1, 10000, 8, 16),
            }.Concat(!extra ? new CellValue[0][] : new[]
            {
                R("P4", 1, 12000, 8, 16), R("P4", 2, 12000, 8, 16), R("P4", 3, 6000, 8, 16),
                R("P5", 1, 12000, 24, 32),
                R("P6", 1, 12000, 12, 20), R("P6", 2, 12000, 10, 20),
                R("P7", 1, 12000, 16, 25), R("P7", 2, 12000, 16, 25), R("P7", 3, 12000, 10, 25),
                R("P8", 1, 12000, 8, 16), R("P8", 2, 12000, 8, 16), R("P8", 3, 12000, 8, 16), R("P8", 4, 4000, 8, 16),
                R("P9", 1, 10000, 20, 25), R("P9", 2, 8000, 10, 25),
            }));
            Add(store, RebarXTables.SpiralZones, five
                ? new[] { R("P1", 1, 3000, 12, 100), R("P1", 2, 4000, 12, 150), R("P1", 3, 4000, 12, 200), R("P1", 4, 7000, 12, 150), R("P2", 1, 14000, 10, 150), R("P3", 1, 10000, 10, 200) }
                : new[] { R("P1", 1, 3000, 12, 100), R("P1", 2, 15000, 12, 150), R("P2", 1, 14000, 10, 150), R("P3", 1, 10000, 10, 200) }
                  .Concat(!extra ? new CellValue[0][] : new[]
                  {
                      R("P4", 1, 1500, 10, 75), R("P4", 2, 4500, 10, 100), R("P4", 3, 24000, 10, 150),
                      R("P5", 1, 2000, 12, 100), R("P5", 2, 10000, 12, 150),
                      R("P6", 1, 2000, 10, 100), R("P6", 2, 3000, 10, 150), R("P6", 3, 3000, 10, 200), R("P6", 4, 16000, 10, 250),
                      R("P7", 1, 3000, 12, 100), R("P7", 2, 6000, 12, 150), R("P7", 3, 27000, 12, 200),
                      R("P8", 1, 1000, 10, 75), R("P8", 2, 2000, 10, 100), R("P8", 3, 37000, 10, 150),
                      R("P9", 1, 1000, 12, 75), R("P9", 2, 2000, 12, 100), R("P9", 3, 15000, 12, 150),
                  }).ToArray());
            Add(store, RebarXTables.RingZones, new[] { R("P1", 1, 18000, 20, 2000), R("P2", 1, 14000, 16, 2000) }
                .Concat(!extra ? new CellValue[0][] : new[] { R("P4", 1, 30000, 16, 2000), R("P5", 1, 12000, 20, 2000), R("P6", 1, 24000, 16, 2000), R("P7", 1, 36000, 16, 3000), R("P8", 1, 40000, 16, 2000), R("P9", 1, 18000, 20, 2000) }));
            Add(store, RebarXTables.Piles, new[]
            {
                Pile("A-01", "P1", 512340.20, 2731118.45, -2.50, -20.50), Pile("A-02", "P1", 512343.80, 2731118.45, -2.50, -20.50),
                Pile("A-03", "P2", 512347.40, 2731118.45, -2.50, -14.50), Pile("B-01", "P2", 512340.20, 2731122.05, -2.50, -15.50),
                Pile("B-02", "P3", 512343.80, 2731122.05, -3.00, -25.00),
            }.Concat(!extra ? new CellValue[0][] : new[]
            {
                Pile("C-01", "P4", 512340.20, 2731125.65, -2.50, -32.50), Pile("C-02", "P5", 512343.80, 2731125.65, -2.50, -14.50),
                Pile("C-03", "P6", 512347.40, 2731125.65, -2.50, -26.50), Pile("C-04", "P7", 512351.00, 2731125.65, -2.50, -38.50),
                Pile("C-05", "P8", 512354.60, 2731125.65, -2.50, -42.50), Pile("C-06", "P9", 512358.20, 2731125.65, -2.50, -20.50),
            }));
            Add(store, RebarXTables.PileCaps, new[] { new[] { T("PC1"), N(1500) }, new[] { T("PC2"), N(1200) } });
            return store;
        }

        private static void Add(InMemoryTableStore store, TableSchema schema, IEnumerable<CellValue[]> rows) =>
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);

        private static CellValue[] R(string type, params double[] values) => new[] { T(type) }.Concat(values.Select(N)).ToArray();

        private static CellValue[] Pile(string mark, string type, double easting, double northing, double cutOff, double toe)
        {
            var row = new List<CellValue> { T(mark), T(type), N(easting), N(northing), N(cutOff), N(toe) };
            while (row.Count < RebarXTables.Piles.Columns.Count) row.Add(CellValue.Empty);
            return row.ToArray();
        }

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue T(string value) => CellValue.FromText(value);

        private static IEnumerable<Control> Descendants(Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child;
                foreach (Control below in Descendants(child)) yield return below;
            }
        }

        private sealed class StoreReader : ITableReader
        {
            private readonly InMemoryTableStore _store;

            public StoreReader(InMemoryTableStore store) => _store = store;

            public ReadResult Read(TableSchema schema)
            {
                try
                {
                    return _store.Read(schema);
                }
                catch (Exception)
                {
                    return ReadResult.Fail(WriteOutcome.Missing, null);
                }
            }
        }

        private sealed class Ctx : IShellContext, IModuleLog
        {
            private readonly int _dpi;

            public Ctx(int dpi) => _dpi = dpi;

            public IWorkbookInfo Workbook => null;
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => null;
            public IModuleLog Log => this;
            public void Redraw() { }
            public TableView CreateTable(TableSchema schema) => throw new InvalidOperationException("No window.");
            public ChoiceRow CreateChoiceRow(string label) => throw new InvalidOperationException("No window.");

            public DrawingCanvas CreateCanvas(string caption)
            {
                var canvas = new DrawingCanvas { AccessibleName = caption };
                canvas.ApplyDpi(_dpi);
                return canvas;
            }

            public void Info(string message) { }
            public void Warning(string message) => Console.WriteLine("   warning: " + message);
            public void Error(string message, Exception exception) => Console.WriteLine("   error: " + message);
        }
    }
}
