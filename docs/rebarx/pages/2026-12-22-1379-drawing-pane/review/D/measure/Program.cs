using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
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

namespace RebarX.UI.Tests
{
    /// <summary>
    /// Reviewer D (#1379 stage 5, axis 9): what one change of the current row costs the Drawing pane, in O1 A's mock and in
    /// today's picker, at the largest real list. No window: no handle is made; canvases are painted into bitmaps.
    /// Args: types piles steps cuts(3|5) order(rr|grouped)
    /// </summary>
    internal static class Program
    {
        private const int Dpi = 144;

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "sweep")
            {
                SweepRun.Run();
                return 0;
            }
            if (args.Length > 0 && args[0] == "shapes")
            {
                if (args.Length > 1) SweepRun.Dpis = args.Skip(1).Select(a => int.Parse(a, CultureInfo.InvariantCulture)).ToArray();
                SweepRun.Shapes();
                return 0;
            }
            if (args.Length > 0 && args[0] == "switch")
            {
                Switch();
                return 0;
            }
            int types = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 20;
            int piles = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 600;
            int steps = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 120;
            bool five = args.Length <= 3 || args[3] == "5";
            bool roundRobin = args.Length <= 4 || args[4] == "rr";
            // The pane's body in the 600 x 400 window at 144 DPI, as the gallery's log gives it (393 x 445 px).
            var bodySize = new Size(args.Length > 5 ? int.Parse(args[5], CultureInfo.InvariantCulture) : 393,
                                    args.Length > 6 ? int.Parse(args[6], CultureInfo.InvariantCulture) : 445);

            Console.WriteLine("case: types=" + types + " piles=" + piles + " steps=" + steps + " cuts=" + (five ? 5 : 3)
                              + " piles order=" + (roundRobin ? "round-robin" : "grouped") + " body=" + bodySize.Width + "x" + bodySize.Height + " px @" + Dpi);
            Dictionary<string, TableSnapshot> tables = Tables(types, piles, five, roundRobin);

            // Warm the JIT on a small case first, so the first step of the timed run is not the JIT's.
            Run("warm-up", Tables(2, 4, five, true), 4, bodySize, o1a: true, quiet: true);

            Run("O1 A (mock)", tables, steps, bodySize, o1a: true, quiet: false);
            Run("today (#1315 picker)", tables, steps, bodySize, o1a: false, quiet: false);
            return 0;
        }

        // Pages switched: the window keeps each page's body (WindowView.cs:53-54, OpenPage), so going back to a page raises
        // nothing; and a page's channel drops a repeat of its Current (PageSelection.cs:154). What the pane, D2 and Export say.
        private static void Switch()
        {
            RebarXDrawingTab.MockO1A = true;
            RebarXDrawingTab.MockNoMark = "keep";
            ElevationScene.MockDensity = "c";
            var ctx = new Ctx();
            var content = new RebarXContent(ctx, new Reader(Tables(3, 24, false, true)), hasher: TextHasher.Instance);
            var body = (Panel)content.CreateTabBody(RebarXDrawingTab.TabId);
            body.Size = new Size(393, 445);
            var tab = (RebarXDrawingTab)typeof(RebarXContent).GetField("_drawing", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(content);
            MethodInfo chosen = typeof(RebarXDrawingTab).GetMethod("ChosenMark", BindingFlags.Instance | BindingFlags.NonPublic);
            string cageType = (string)typeof(RebarXContent).GetField("_cageType", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(content);
            Action<string> say = what => Console.WriteLine(what.PadRight(62) + " D2 «" + content.Content.Tabs[0].Heading + "»; Export writes "
                                                            + chosen.Invoke(tab, null) + "; window redraws asked " + ctx.Redraws);
            say("open");
            Console.WriteLine("  Cage at the open: chosen " + cageType + "; Cage page's selection "
                              + (content.Content.Page(RebarXContent.CagePage).Selection.Current == null ? "none (not published)" : "set"));
            IReadOnlyDictionary<TableSchema, ReadResult> reads = content.Reads;
            RowSnapshot p1 = reads[RebarXTables.PileTypes].Snapshot.Rows[0];
            RowSnapshot p2 = reads[RebarXTables.PileTypes].Snapshot.Rows[1];
            RowSnapshot pileOfP3 = reads[RebarXTables.Piles].Snapshot.Rows[2];
            var types = content.Content.Page(RebarXContent.PileTypesPage).Selection;
            var piles = content.Content.Page(RebarXContent.PilesPage).Selection;
            bool sent = types.Select(new PageSelection(RebarXTables.PileTypes.TableId, p1.Key, p1.SheetRow), SelectionSource.Page);
            say("Pile types opens, its current row P1 (sent " + sent + ")");
            sent = types.Select(new PageSelection(RebarXTables.PileTypes.TableId, p2.Key, p2.SheetRow), SelectionSource.Page);
            say("Pile types: Down to P2 (sent " + sent + ")");
            sent = piles.Select(new PageSelection(RebarXTables.Piles.TableId, pileOfP3.Key, pileOfP3.SheetRow), SelectionSource.Page);
            say("Piles opens; its row " + pileOfP3.SheetRow + " is a P3 pile (sent " + sent + ")");
            say("back to Pile types, P2 still current: nothing is raised");
            sent = types.Select(new PageSelection(RebarXTables.PileTypes.TableId, p2.Key, p2.SheetRow), SelectionSource.Page);
            say("  even P2 sent again (sent " + sent + ": a repeat, dropped)");
            sent = types.Select(new PageSelection(RebarXTables.PileTypes.TableId, p2.Key, p2.SheetRow, "Diameter"), SelectionSource.Page);
            say("  P2 again with a column, as #1432's spec sends (sent " + sent + ")");
            content.Dispose();
        }

        private static void Run(string name, Dictionary<string, TableSnapshot> tables, int steps, Size bodySize, bool o1a, bool quiet)
        {
            RebarXDrawingTab.MockO1A = o1a;
            RebarXDrawingTab.MockNoMark = "keep";
            ElevationScene.MockDensity = o1a ? "c" : null;
            var ctx = new Ctx();
            var reader = new Reader(tables);

            var sw = Stopwatch.StartNew();
            var content = new RebarXContent(ctx, reader, hasher: TextHasher.Instance);
            double makeContent = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            var body = (Panel)content.CreateTabBody(RebarXDrawingTab.TabId);
            double makeBody = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            body.Size = bodySize;
            double sizeBody = sw.Elapsed.TotalMilliseconds;
            double firstPaint = PaintAll(body, out int firstCount, out double firstLongest);
            if (!quiet)
            {
                Console.WriteLine();
                Console.WriteLine("== " + name + " ==");
                Console.WriteLine("open: content " + F(makeContent) + " ms (reads in memory here), body " + F(makeBody)
                                  + " ms (one read: snapshot, schedule, every type's scenes), size " + F(sizeBody) + " ms, first paint "
                                  + F(firstPaint) + " ms over " + firstCount + " canvases (longest " + F(firstLongest) + ")");
                Console.WriteLine("canvases: " + string.Join(", ", Canvases(body).Select(c => c.AccessibleName + " " + c.Width + "x" + c.Height)));
                if (ctx.Warnings.Count > 0) Console.WriteLine("warnings: " + string.Join(" | ", ctx.Warnings.Take(5)));
            }

            IReadOnlyDictionary<TableSchema, ReadResult> reads = content.Reads;
            var typeRows = reads[RebarXTables.PileTypes].Snapshot.Rows;
            var pileRows = reads[RebarXTables.Piles].Snapshot.Rows;
            var tab = (RebarXDrawingTab)typeof(RebarXContent).GetField("_drawing", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(content);

            if (o1a)
            {
                Measure("Pile types: the current row moves one row, each a new type", steps, quiet, ctx, body, i =>
                {
                    RowSnapshot row = typeRows[(i + 1) % typeRows.Count];
                    content.Content.Page(RebarXContent.PileTypesPage).Selection.Select(
                        new PageSelection(RebarXTables.PileTypes.TableId, row.Key, row.SheetRow), SelectionSource.Page);
                });
                Measure("Piles: the current row moves one row down the table", steps, quiet, ctx, body, i =>
                {
                    RowSnapshot row = pileRows[(i + 1) % pileRows.Count];
                    content.Content.Page(RebarXContent.PilesPage).Selection.Select(
                        new PageSelection(RebarXTables.Piles.TableId, row.Key, row.SheetRow), SelectionSource.Page);
                });
                if (!quiet) Console.WriteLine("heading now: " + content.Content.Tabs[0].Heading);
            }
            else
            {
                ComboBox picker = body.Controls.OfType<ComboBox>().Single();
                Measure("the picker: one press of Down, each a new type", steps, quiet, ctx, body, i =>
                {
                    picker.SelectedIndex = (i + 1) % picker.Items.Count;
                });
            }

            // An edit while the pane is open: OnModelChanged gives the tab new reads (RebarXContent.cs:713-748).
            int edits = Math.Min(10, steps);
            var editTimes = new List<double>();
            for (int i = 0; i < edits; i++)
            {
                var copy = reads.ToDictionary(p => p.Key, p => p.Value);
                sw.Restart();
                tab.Refill(copy);
                editTimes.Add(sw.Elapsed.TotalMilliseconds);
            }
            if (!quiet) Console.WriteLine("an edit (Refill with new reads): median " + F(Median(editTimes)) + " ms, max " + F(editTimes.Max()) + " ms (no paint)");
            if (!quiet) Console.WriteLine("window handles made: " + (body.IsHandleCreated ? 1 : 0) + Descendants(body).Count(c => c.IsHandleCreated) + " (0 = none)");
            content.Dispose();
        }

        private static void Measure(string what, int steps, bool quiet, Ctx ctx, Panel body, Action<int> step)
        {
            var handler = new List<double>();
            var paint = new List<double>();
            var longest = new List<double>();
            var made = new List<int>();
            var redraws = new List<int>();
            var controls = new List<int>();
            long memoryBefore = GC.GetTotalMemory(true);
            for (int i = 0; i < steps; i++)
            {
                int captions = ctx.Captions.Count, redrawn = ctx.Redraws;
                var sw = Stopwatch.StartNew();
                step(i);
                handler.Add(sw.Elapsed.TotalMilliseconds);
                paint.Add(PaintAll(body, out int count, out double most));
                longest.Add(most);
                made.Add(ctx.Captions.Count - captions);
                redraws.Add(ctx.Redraws - redrawn);
                controls.Add(Descendants(body).Count());
            }
            long memoryAfter = GC.GetTotalMemory(true);
            if (quiet) return;
            var total = handler.Zip(paint, (a, b) => a + b).ToList();
            Console.WriteLine("-- " + what + ", " + steps + " steps");
            Console.WriteLine("   per step (handler+paint ms), first 25: " + string.Join(" ", total.Take(25).Select(F)));
            Console.WriteLine("   per step (handler+paint ms), last 25: " + string.Join(" ", total.Skip(Math.Max(0, total.Count - 25)).Select(F)));
            Console.WriteLine("   handler (synchronous, inside the grid's key): median " + F(Median(handler)) + " ms, p95 " + F(P95(handler)) + ", max " + F(handler.Max()));
            Console.WriteLine("   paint of every canvas after it: median " + F(Median(paint)) + " ms, p95 " + F(P95(paint)) + ", max " + F(paint.Max())
                              + "; longest single canvas median " + F(Median(longest)) + ", max " + F(longest.Max()));
            Console.WriteLine("   handler + paint: median " + F(Median(total)) + " ms, p95 " + F(P95(total)) + ", max " + F(total.Max()));
            Console.WriteLine("   canvases made per step: median " + Median(made.Select(m => (double)m).ToList()) + ", total " + made.Sum()
                              + "; window redraws asked: total " + redraws.Sum() + " over " + steps + " steps");
            Console.WriteLine("   steps that changed nothing (no canvas made, no redraw): " + made.Zip(redraws, (m, r) => m == 0 && r == 0).Count(x => x));
            Console.WriteLine("   controls in the body: first " + controls.First() + ", last " + controls.Last() + "; managed memory "
                              + (memoryBefore / 1024) + " KB -> " + (memoryAfter / 1024) + " KB");
        }

        // Each canvas painted once into a bitmap of its size through its own OnPaint, as the WM_PAINT after a change does:
        // a new canvas has no back buffer, so this is the fit and a full draw.
        private static double PaintAll(Control body, out int count, out double longest)
        {
            MethodInfo onPaint = typeof(Control).GetMethod("OnPaint", BindingFlags.Instance | BindingFlags.NonPublic);
            double total = 0;
            longest = 0;
            count = 0;
            foreach (DrawingCanvas canvas in Canvases(body))
            {
                if (canvas.IsDisposed || canvas.Width <= 0 || canvas.Height <= 0) continue;
                using (var bitmap = new Bitmap(canvas.Width, canvas.Height))
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    var sw = Stopwatch.StartNew();
                    onPaint.Invoke(canvas, new object[] { new PaintEventArgs(g, new Rectangle(0, 0, canvas.Width, canvas.Height)) });
                    double ms = sw.Elapsed.TotalMilliseconds;
                    total += ms;
                    longest = Math.Max(longest, ms);
                    count++;
                }
            }
            return total;
        }

        private static List<DrawingCanvas> Canvases(Control root) => Descendants(root).OfType<DrawingCanvas>().ToList();

        private static IEnumerable<Control> Descendants(Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child;
                foreach (Control below in Descendants(child)) yield return below;
            }
        }

        private static double Median(List<double> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
        }

        private static double P95(List<double> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            return sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(sorted.Count * 0.95) - 1)];
        }

        private static string F(double ms) => ms.ToString("0.0", CultureInfo.InvariantCulture);

        // The ten tables: n types like example-p1 (18 m, 1200 mm), with five cuts or three, and the piles spread over them.
        private static Dictionary<string, TableSnapshot> Tables(int types, int piles, bool five, bool roundRobin)
        {
            var rows = new Dictionary<string, List<object[]>>
            {
                [PileTables.Settings] = new List<object[]> { SettingsRow() },
                [PileTables.Types] = new List<object[]>(),
                [PileTables.Longitudinal] = new List<object[]>(),
                [PileTables.Spiral] = new List<object[]>(),
                [PileTables.Rings] = new List<object[]>(),
                [PileTables.Piles] = new List<object[]>(),
                [PileTables.Caps] = new List<object[]> { Sheet.Row("PC1", 1500) },
                [PileTables.Parties] = new List<object[]>(),
                [PileTables.Revisions] = new List<object[]>(),
                [PileTables.References] = new List<object[]>(),
            };
            var typeOf = new int[piles];
            for (int i = 0; i < piles; i++) typeOf[i] = roundRobin ? i % types : (int)((long)i * types / piles);
            for (int t = 0; t < types; t++)
            {
                string mark = "P" + (t + 1).ToString(CultureInfo.InvariantCulture);
                int count = typeOf.Count(x => x == t);
                rows[PileTables.Types].Add(Sheet.Row(mark, 1200, 75, 18000, count));
                rows[PileTables.Longitudinal].Add(Sheet.Row(mark, 1, 10000, 20, 25));
                rows[PileTables.Longitudinal].Add(Sheet.Row(mark, 2, 8000, 10, 25));
                if (five)
                {
                    rows[PileTables.Spiral].Add(Sheet.Row(mark, 1, 3000, 12, 100));
                    rows[PileTables.Spiral].Add(Sheet.Row(mark, 2, 4000, 12, 150));
                    rows[PileTables.Spiral].Add(Sheet.Row(mark, 3, 4000, 12, 200));
                    rows[PileTables.Spiral].Add(Sheet.Row(mark, 4, 7000, 12, 150));
                }
                else
                {
                    rows[PileTables.Spiral].Add(Sheet.Row(mark, 1, 3000, 12, 100));
                    rows[PileTables.Spiral].Add(Sheet.Row(mark, 2, 15000, 12, 150));
                }
                rows[PileTables.Rings].Add(Sheet.Row(mark, 1, 18000, 20, 2000));
            }
            for (int i = 0; i < piles; i++)
            {
                string mark = "A-" + (i + 1).ToString("000", CultureInfo.InvariantCulture);
                string type = "P" + (typeOf[i] + 1).ToString(CultureInfo.InvariantCulture);
                rows[PileTables.Piles].Add(Sheet.Row(mark, type, 1000 + 3.6 * (i % 25), 2000 + 3.6 * (i / 25), -2.5, -20.5, null, "PC1"));
            }
            return rows.ToDictionary(p => p.Key, p => Sheet.Read(RebarXTables.Find(p.Key), p.Value.ToArray()));
        }

        // Example.SettingsRow with Bottom cover 0, as tests/RebarX.UI.Tests/Fixtures.cs gives it.
        private static object[] SettingsRow()
        {
            object[] row = Sheet.Row(12000, 60, 60, 60, 100, 75, "Larger", "Upper bars run down", "One lap above",
                                     "Pair as one bar", "From top with bottom ring", "One and a half",
                                     "Twenty five mm", "BS 8666:2005", "Type", null, null);
            int at = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.BottomCover);
            return row.Length > at ? row : row.Concat(Enumerable.Repeat<object>(null, at - row.Length)).Concat(new object[] { 0 }).ToArray();
        }

        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables;

            public Reader(Dictionary<string, TableSnapshot> tables) => _tables = tables;

            public ReadResult Read(TableSchema schema) =>
                _tables.TryGetValue(schema.TableId, out TableSnapshot found) ? ReadResult.Of(found) : ReadResult.Fail(WriteOutcome.Missing, null);
        }

        // The window's side as DrawingTabTests' Context makes it, with the canvas given the window's DPI as
        // WindowView.CreateCanvas gives it; Redraw only counts.
        private sealed class Ctx : IShellContext, IModuleLog
        {
            public List<string> Warnings { get; } = new List<string>();
            public List<string> Captions { get; } = new List<string>();
            public int Redraws { get; private set; }

            public IWorkbookInfo Workbook => null;
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => null;
            public IModuleLog Log => this;
            public void Redraw() => Redraws++;
            public TableView CreateTable(TableSchema schema) => throw new InvalidOperationException("No window.");
            public ChoiceRow CreateChoiceRow(string label) => throw new InvalidOperationException("No window.");

            public DrawingCanvas CreateCanvas(string caption)
            {
                Captions.Add(caption);
                var canvas = new DrawingCanvas { AccessibleName = caption };
                canvas.ApplyDpi(Dpi);
                return canvas;
            }

            public void Info(string message) { }
            public void Warning(string message) => Warnings.Add(message);
            public void Error(string message, Exception exception) => Warnings.Add(message + " " + exception?.GetType().Name);
        }
    }
}
