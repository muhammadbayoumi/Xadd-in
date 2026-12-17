using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.drawing;

namespace mbi.gallery
{
    /// <summary>
    /// MOCK (#149 stage 4): the canvas drawn OFF-SCREEN. The canvas is never parented to a form and never gets a window
    /// handle; each picture is its own paint path (OnPaint) into a bitmap's Graphics, and the pointer and the keys reach it
    /// through its own protected handlers. Nothing is shown on the desktop (mbi-skills#179).
    /// </summary>
    internal sealed class OffscreenCanvas : DrawingCanvas
    {
        public bool FocusCue;
        public bool FailDraw;
        public readonly List<string> Failures = new List<string>();

        public OffscreenCanvas()
        {
            DrawFailed += (s, ex) => Failures.Add(ex.Message);
        }

        protected override bool ShowsFocusCue => FocusCue;

        protected override void PaintScene(Graphics graphics, Scene drawn, ViewTransform through)
        {
            if (FailDraw) throw new InvalidOperationException("The gallery made this draw fail (mock).");
            base.PaintScene(graphics, drawn, through);
        }

        public void SetDpi(int dpi) => ChangeDpi(dpi);

        public void Wheel(Point at, int notches) => OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, at.X, at.Y, 120 * notches));

        public void Hover(Point at) => OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, at.X, at.Y, 0));

        public void Click(Point at)
        {
            OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0));
            OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0));
        }

        public void Drag(Point from, Point to)
        {
            OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, from.X, from.Y, 0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, (from.X + to.X) / 2, (from.Y + to.Y) / 2, 0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, to.X, to.Y, 0));
            OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, to.X, to.Y, 0));
        }

        public void Key(Keys key) => OnKeyDown(new KeyEventArgs(key));

        public Bitmap Picture()
        {
            var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                OnPaint(new PaintEventArgs(g, new Rectangle(Point.Empty, ClientSize)));
            }

            return bitmap;
        }

        public Point Device(Point2 world)
        {
            PointF p = View.ToDevice(world);
            return new Point((int)Math.Round(p.X), (int)Math.Round(p.Y));
        }
    }

    /// <summary>One state of the canvas surface: its scene, what is done to it, and where its markers go.</summary>
    internal sealed class CanvasState
    {
        public string Id;
        public string Title;
        public Func<Scene> Scene;
        public Action<OffscreenCanvas, Scene> Act = (c, s) => { };
        public Func<OffscreenCanvas, Scene, IEnumerable<(int Row, Point At)>> Markers = (c, s) => Enumerable.Empty<(int, Point)>();
        public bool Fail;
        public bool Focus;
        public bool DpiChange;
        public bool Contrast;
        public bool FocusChoice;   // the focus question (#149 stage 5 item 3): rows = theme × A ring / B native
    }

    internal static class CanvasRender
    {
        // Pane sizes in DIP: widths 280 (WindowSizes.SidePaneNarrowest) and 320; the height the window's minimum 600 × 400
        // leaves (400 - top row 45 - D2 row ~45 = 310); and a typical 320 × 700.
        private static readonly Size[] Sizes = { new Size(280, 310), new Size(320, 310), new Size(320, 700) };
        private static readonly int[] Dpis = { 96, 144, 192 };

        // #149's reference map (issuecomment-7769047417): row → (element, reference, class).
        private static readonly Dictionary<int, (string Element, string Reference, string Class)> Map = new Dictionary<int, (string, string, string)>
        {
            [1] = ("The canvas surface", "React Flow pane (SchemaGraph.tsx:573-589); no Fluent canvas", "R"),
            [2] = ("Background", "theme background (SchemaGraph.tsx:593-598); plain, no dots (Q4)", "S"),
            [3] = ("Wheel, drag, fit on open", "React Flow zoom on scroll, pan on drag, fitView (:585); Q1", "S"),
            [5] = ("Role colours, light", "#457 test palette, concrete #969083 (owner, -7769594435)", "G"),
            [6] = ("Dark theme", "follows colorMode; lightened palette (Q2)", "S"),
            [7] = ("Selection", "stroke-brand / outline-brand (DefaultEdge.tsx:55, SchemaTableNode.tsx:75,92)", "S"),
            [8] = ("Hover", "row background on hover (SchemaTableNode.tsx:237); Fluent PointerOver", "G"),
            [9] = ("Keyboard focus", "focus-visible ring; Windows' focus cue (ControlPaint.DrawFocusRectangle)", "T"),
            [10] = ("Keyboard", "SceneEntities.Next, Enter, Escape; Home, +/-, Ctrl+arrows (Q3)", "R"),
            [11] = ("Labels", "Graphics.DrawString, recorded exception to D9 (8.4)", "R"),
            [12] = ("A failed draw", "copywriting.mdx@86c813ec; placeholder copy", "S"),
            [14] = ("Loading and empty", "W-S5 skeleton wraps the body; canvas draws only its background", "M"),
            [15] = ("Back buffer, DPI", "one buffer keyed by version/view/palette/DPI; widths from DeviceDpi", "R"),
        };

        public static int Run(string folder)
        {
            Directory.CreateDirectory(folder);
            var markers = new StringBuilder();
            markers.AppendLine("# #149 stage 4: DrawingCanvas mock-up, marker sheet");
            markers.AppendLine();
            markers.AppendLine("Drawn off-screen by `mbi.gallery.exe --render`, branch `claude/canvas-149-stage4-mock` (never merges). Each sheet: rows = theme; columns = pane size (DIP) × scale (96/144/192 dpi). A marker's number is its row in #149's reference map (-7769047417).");
            markers.AppendLine();
            int failures = 0;
            foreach (CanvasState state in States())
            {
                var notes = new List<string>();
                try
                {
                    using (Bitmap sheet = Sheet(state, notes, out ISet<int> rows))
                    {
                        sheet.Save(Path.Combine(folder, state.Id + ".png"), ImageFormat.Png);
                        markers.AppendLine("## " + state.Id + ".png: " + state.Title);
                        markers.AppendLine();
                        markers.AppendLine("| Marker | Element | Reference | Class |");
                        markers.AppendLine("|---|---|---|---|");
                        foreach (int row in rows.OrderBy(r => r))
                            markers.AppendLine("| " + row + " | " + Map[row].Element + " | " + Map[row].Reference + " | " + Map[row].Class + " |");
                        markers.AppendLine();
                        foreach (string note in notes.Distinct()) markers.AppendLine("- " + note);
                        markers.AppendLine();
                    }
                }
                catch (Exception ex)
                {
                    failures++;
                    markers.AppendLine("## " + state.Id + ": NOT DRAWN: " + ex.GetType().Name + ": " + ex.Message);
                    markers.AppendLine();
                }
            }

            markers.AppendLine("## Grid precision: 15 (local origin) against 16 (raw 2.7e6 m coordinates), pixel by pixel");
            markers.AppendLine();
            markers.AppendLine(GridDiff());
            markers.AppendLine();
            File.WriteAllText(Path.Combine(folder, "markers.md"), markers.ToString());
            File.WriteAllText(Path.Combine(folder, "contrast.md"), ContrastTable());
            return failures == 0 ? 0 : 1;
        }

        private static IEnumerable<CanvasState> States()
        {
            Func<Scene> elevation = CanvasScenes.Elevation;
            IEnumerable<(int, Point)> Basic(OffscreenCanvas c, Scene s)
            {
                yield return (1, new Point(4, 4));
                yield return (2, new Point(c.ClientSize.Width - 14, c.ClientSize.Height - 14));
            }

            yield return new CanvasState
            {
                Id = "01-normal-elevation", Title = "Normal, fitted: RebarX's elevation (18 m stock-lap type)", Scene = elevation,
                Markers = (c, s) => Basic(c, s).Concat(new[] { (3, c.Device(new Point2(0, s.Extents.MaxY))), (5, c.Device(CanvasScenes.OnABar(s))),
                                                               (11, c.Device(CanvasScenes.LongestLabel(s).Anchor)) }),
                Contrast = true,
            };
            yield return new CanvasState
            {
                Id = "02-normal-section", Title = "Normal, fitted: RebarX's section B (11.40 m, through the lap)", Scene = CanvasScenes.Section,
                Markers = (c, s) => Basic(c, s).Concat(new[] { (5, c.Device(s.Extents.Centre)) }),
            };
            yield return new CanvasState
            {
                Id = "03-normal-piles-on-grid", Title = "Normal, fitted: fake piles on grid coordinates (local origin taken off)",
                Scene = () => CanvasScenes.PilesOnGrid(false), Markers = Basic,
            };
            yield return new CanvasState
            {
                Id = "04-zoomed-at-toe", Title = "Zoomed 3 wheel notches (×1.2 each) about the pile toe", Scene = elevation,
                Act = (c, s) => c.Wheel(c.Device(CanvasScenes.Toe(s)), 3),
                Markers = (c, s) => new[] { (3, c.Device(CanvasScenes.Toe(s))) },
            };
            yield return new CanvasState
            {
                Id = "05-panned", Title = "Panned: a drag of (+60, -80) DIP from the centre", Scene = elevation,
                Act = (c, s) =>
                {
                    var from = new Point(c.ClientSize.Width / 2, c.ClientSize.Height / 2);
                    c.Drag(from, new Point(from.X + 60 * c.Dpi / 96, from.Y - 80 * c.Dpi / 96));
                },
                Markers = (c, s) => new[] { (3, new Point(c.ClientSize.Width / 2, c.ClientSize.Height / 2)) },
            };
            yield return new CanvasState
            {
                Id = "06-hover-bar", Title = "Hover on a bar (its shapes 1 DIP wider in their own colour)", Scene = elevation,
                Act = (c, s) => c.Hover(c.Device(CanvasScenes.OnABar(s))),
                Markers = (c, s) => new[] { (8, c.Device(CanvasScenes.OnABar(s))) },
            };
            yield return new CanvasState
            {
                Id = "07-selection", Title = "A selection: a click on a bar (selection colour, 2 DIP wider, over a 2 DIP halo in the background, #623)", Scene = elevation,
                Act = (c, s) => c.Click(c.Device(CanvasScenes.OnABar(s))),
                Markers = (c, s) => new[] { (7, c.DeviceBoundsOf(c.Selected).Location) },
            };
            yield return new CanvasState
            {
                Id = "08-focus-with-selection", Title = "Keyboard focus with a selection: Right arrow selects the first entity in SceneEntities.Order", Scene = elevation, Focus = true,
                Act = (c, s) => c.Key(Keys.Right),
                Markers = (c, s) => new[] { (9, c.DeviceBoundsOf(c.Selected).Location), (10, new Point(c.ClientSize.Width - 14, 14)) },
            };
            yield return new CanvasState
            {
                Id = "09-focus-no-selection", Title = "Keyboard focus, nothing selected: the cue runs round the canvas's edge", Scene = elevation, Focus = true,
                Markers = (c, s) => new[] { (9, new Point(14, c.ClientSize.Height / 2)) },
            };
            yield return new CanvasState
            {
                Id = "18-focus-choice-selection", Title = "The focus question, a selection (Right arrow): A, the window's ring (2 DIP ring over a 2 DIP halo); B, Windows' cue",
                Scene = elevation, Focus = true, FocusChoice = true, Act = (c, s) => c.Key(Keys.Right),
            };
            yield return new CanvasState
            {
                Id = "19-focus-choice-edge", Title = "The focus question, nothing selected: A, the window's ring at the canvas's edge; B, Windows' cue",
                Scene = elevation, Focus = true, FocusChoice = true,
            };
            yield return new CanvasState
            {
                Id = "10-no-scene", Title = "No scene: background only (the window's C states wrap the body)", Scene = () => null,
                Markers = (c, s) => new[] { (14, new Point(c.ClientSize.Width / 2, c.ClientSize.Height / 2)), (2, new Point(c.ClientSize.Width - 14, c.ClientSize.Height - 14)) },
            };
            yield return new CanvasState
            {
                Id = "11-empty-scene", Title = "An empty scene (no layers)", Scene = CanvasScenes.Empty,
                Markers = (c, s) => new[] { (14, new Point(c.ClientSize.Width / 2, c.ClientSize.Height / 2)) },
            };
            yield return new CanvasState
            {
                Id = "12-partly-blocked", Title = "Partly blocked (fake): the part below 6.00 m drawn dashed", Scene = CanvasScenes.PartlyBlocked,
                Markers = (c, s) => new[] { (5, c.Device(new Point2(0.5, -9))) },
            };
            yield return new CanvasState
            {
                Id = "13-draw-failure", Title = "Draw failure: the placeholder, foreground on background, centred", Scene = elevation, Fail = true,
                Markers = (c, s) => new[] { (12, new Point(c.ClientSize.Width / 2, c.ClientSize.Height / 2 - 34 * c.Dpi / 96)) },
            };
            yield return new CanvasState
            {
                Id = "14-longest-label", Title = "The longest real label, fitted: RebarX's exaggeration note", Scene = elevation,
                Markers = (c, s) => new[] { (11, c.Device(CanvasScenes.LongestLabel(s).Anchor)) },
            };
            yield return new CanvasState
            {
                Id = "15-grid-deep-local", Title = "Grid near 2.7e6 m (local origin off), 60 notches (×56,000) about pile P1's edge, re-aimed every 10",
                Scene = () => CanvasScenes.PilesOnGrid(false),
                Act = (c, s) => { for (int i = 0; i < 6; i++) c.Wheel(c.Device(CanvasScenes.FirstPileEdge(false)), 10); },   // re-aimed every 10 notches, as a hand would
                Markers = (c, s) => new[] { (3, c.Device(CanvasScenes.FirstPileEdge(false))) },
            };
            yield return new CanvasState
            {
                Id = "16-grid-deep-raw", Title = "Grid near 2.7e6 m kept in raw coordinates (no local origin), 60 notches (×56,000) about pile P1's edge, re-aimed every 10",
                Scene = () => CanvasScenes.PilesOnGrid(true),
                Act = (c, s) => { for (int i = 0; i < 6; i++) c.Wheel(c.Device(CanvasScenes.FirstPileEdge(true)), 10); },   // re-aimed every 10 notches, as a hand would
                Markers = (c, s) => new[] { (3, c.Device(CanvasScenes.FirstPileEdge(true))) },
            };
            yield return new CanvasState
            {
                Id = "17-dpi-change", Title = "DPI change: the same view (zoomed 3 notches at the toe, a bar selected) moved 96→144→192→96 dpi, re-rendered",
                Scene = elevation, DpiChange = true,
                Act = (c, s) =>
                {
                    c.Wheel(c.Device(CanvasScenes.Toe(s)), 3);
                    c.Click(c.Device(CanvasScenes.OnABar(s)));
                },
                Markers = (c, s) => new[] { (15, new Point(14, 14)), (7, c.DeviceBoundsOf(c.Selected).Location) },
            };
        }

        private static string GridDiff()
        {
            CanvasState[] states = States().Where(x => x.Id.StartsWith("15-") || x.Id.StartsWith("16-")).ToArray();
            var lines = new List<string>();
            foreach (Size dip in Sizes)
                foreach (int dpi in Dpis)
                {
                    using (OffscreenCanvas a = Canvas(states[0], dip, dpi, DrawingPalettes.Light(), out Scene _))
                    using (OffscreenCanvas b = Canvas(states[1], dip, dpi, DrawingPalettes.Light(), out Scene _))
                    using (Bitmap pa = a.Picture())
                    using (Bitmap pb = b.Picture())
                    {
                        int differ = 0, most = 0;
                        for (int y = 0; y < pa.Height; y++)
                            for (int x = 0; x < pa.Width; x++)
                            {
                                Color ca = pa.GetPixel(x, y), cb = pb.GetPixel(x, y);
                                int d = Math.Max(Math.Abs(ca.R - cb.R), Math.Max(Math.Abs(ca.G - cb.G), Math.Abs(ca.B - cb.B)));
                                if (d > 0) differ++;
                                most = Math.Max(most, d);
                            }

                        lines.Add("- " + dip.Width + "×" + dip.Height + " DIP at " + dpi * 100 / 96 + " %: " + differ + " of " + pa.Width * pa.Height
                                  + " pixels differ, largest channel difference " + most + "; scale " + a.View.Scale.ToString("0", CultureInfo.InvariantCulture) + " px/m");
                    }
                }

            return string.Join(Environment.NewLine, lines);
        }

        private static Bitmap Sheet(CanvasState state, List<string> notes, out ISet<int> rows)
        {
            var palettes = new List<(string, DrawingPalette)> { ("light", DrawingPalettes.Light()), ("dark", DrawingPalettes.Dark()) };
            if (state.FocusChoice) return ChoiceSheet(state, palettes, notes, out rows);
            if (state.Contrast) palettes.Add(("contrast (proposal)", DrawingPalettes.ContrastProposal()));
            var used = new HashSet<int>();
            var lines = new List<List<(string Caption, Bitmap Tile)>>();
            foreach ((string name, DrawingPalette palette) in palettes)
            {
                var line = new List<(string, Bitmap)>();
                foreach (Size dip in Sizes)
                {
                    if (state.DpiChange)
                    {
                        foreach ((string caption, Bitmap tile) in DpiSequence(state, dip, palette, notes, used)) line.Add((caption, tile));
                        continue;
                    }

                    foreach (int dpi in Dpis) line.Add((dip.Width + "×" + dip.Height + " DIP · " + dpi * 100 / 96 + " %", Tile(state, dip, dpi, palette, notes, used, name)));
                }

                lines.Add(line);
            }

            rows = used;
            return Compose(state.Title, palettes.Select(p => p.Item1).ToList(), lines);
        }

        private static Bitmap ChoiceSheet(CanvasState state, List<(string, DrawingPalette)> palettes, List<string> notes, out ISet<int> rows)
        {
            var used = new HashSet<int>();
            var names = new List<string>();
            var lines = new List<List<(string Caption, Bitmap Tile)>>();
            foreach ((string name, DrawingPalette palette) in palettes)
                foreach (bool ring in new[] { true, false })
                {
                    names.Add(name + (ring ? " · A ring" : " · B native"));
                    var line = new List<(string, Bitmap)>();
                    foreach (int dpi in Dpis)
                        using (OffscreenCanvas c = Canvas(state, Sizes[1], dpi, palette, out Scene _, ring))
                        {
                            line.Add((Sizes[1].Width + "×" + Sizes[1].Height + " DIP · " + dpi * 100 / 96 + " %", c.Picture()));
                            Note(c, notes);
                        }
                    lines.Add(line);
                }
            rows = used;
            return Compose(state.Title, names, lines);
        }

        private static OffscreenCanvas Canvas(CanvasState state, Size dip, int dpi, DrawingPalette palette, out Scene scene, bool ring = false)
        {
            var c = new OffscreenCanvas { FocusCue = state.Focus, FailDraw = state.Fail, RingFocus = ring };
            c.SetDpi(dpi);
            c.Size = new Size(dip.Width * dpi / 96, dip.Height * dpi / 96);
            c.Palette = palette;
            scene = state.Scene();
            c.Scene = scene;
            c.Picture().Dispose();             // the first paint fits the scene
            if (scene != null) state.Act(c, scene);
            return c;
        }

        private static Bitmap Tile(CanvasState state, Size dip, int dpi, DrawingPalette palette, List<string> notes, ISet<int> used, string theme)
        {
            using (OffscreenCanvas c = Canvas(state, dip, dpi, palette, out Scene scene))
            {
                Bitmap tile = c.Picture();
                Note(c, notes);
                Mark(tile, state.Markers(c, scene), dpi, used);
                return tile;
            }
        }

        private static IEnumerable<(string, Bitmap)> DpiSequence(CanvasState state, Size dip, DrawingPalette palette, List<string> notes, ISet<int> used)
        {
            using (OffscreenCanvas c = Canvas(state, dip, 96, palette, out Scene scene))
            {
                foreach (int dpi in new[] { 96, 144, 192, 96 })
                {
                    if (dpi != c.Dpi)
                    {
                        c.Size = new Size(dip.Width * dpi / 96, dip.Height * dpi / 96);
                        c.SetDpi(dpi);
                    }

                    Bitmap tile = c.Picture();
                    Note(c, notes);
                    notes.Add(dip.Width + "×" + dip.Height + " DIP at " + dpi + " dpi shows " + c.View.VisibleWorld(0));
                    Mark(tile, state.Markers(c, scene), dpi, used);
                    yield return (dip.Width + "×" + dip.Height + " DIP · now " + dpi * 100 / 96 + " %", tile);
                }
            }
        }

        private static void Note(OffscreenCanvas c, List<string> notes)
        {
            if (!c.Hovered.IsEmpty) notes.Add("Hovered: " + c.Hovered);
            if (!c.Selected.IsEmpty) notes.Add("Selected: " + c.Selected);
            foreach (string failure in c.Failures) notes.Add("DrawFailed raised (once per version): " + failure);
            c.Failures.Clear();
        }

        private static void Mark(Bitmap tile, IEnumerable<(int Row, Point At)> markers, int dpi, ISet<int> used)
        {
            float r = 9f * dpi / 96;
            using (Graphics g = Graphics.FromImage(tile))
            using (var fill = new SolidBrush(Color.FromArgb(230, 214, 0, 143)))
            using (var font = new Font("Segoe UI", 10f * dpi / 96, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                foreach ((int row, Point at) in markers)
                {
                    used.Add(row);
                    float x = Math.Max(r + 1, Math.Min(tile.Width - r - 1, at.X - r)), y = Math.Max(r + 1, Math.Min(tile.Height - r - 1, at.Y - r));
                    g.FillEllipse(fill, x - r, y - r, 2 * r, 2 * r);
                    g.DrawEllipse(Pens.White, x - r, y - r, 2 * r, 2 * r);
                    g.DrawString(row.ToString(CultureInfo.InvariantCulture), font, Brushes.White, new RectangleF(x - r, y - r, 2 * r, 2 * r), format);
                }
            }
        }

        private static Bitmap Compose(string title, IReadOnlyList<string> themes, List<List<(string Caption, Bitmap Tile)>> lines)
        {
            const int gap = 16, caption = 22, header = 150, top = 40;
            int width = header + lines.Max(line => line.Sum(t => t.Tile.Width + gap));
            int[] heights = lines.Select(line => line.Max(t => t.Tile.Height) + caption + gap).ToArray();
            var sheet = new Bitmap(width + gap, top + heights.Sum() + gap, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 13f, GraphicsUnit.Pixel))
            using (var big = new Font("Segoe UI Semibold", 16f, GraphicsUnit.Pixel))
            using (var frame = new Pen(Color.FromArgb(120, 120, 120)))
            {
                g.Clear(Color.FromArgb(222, 222, 222));
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.DrawString(title, big, Brushes.Black, gap, 10);
                int y = top;
                for (int i = 0; i < lines.Count; i++)
                {
                    g.DrawString(themes[i], big, Brushes.Black, gap, y + caption);
                    int x = header;
                    foreach ((string text, Bitmap tile) in lines[i])
                    {
                        g.DrawString(text + " (" + tile.Width + "×" + tile.Height + " px)", font, Brushes.Black, x, y + 2);
                        g.DrawImageUnscaled(tile, x, y + caption);
                        g.DrawRectangle(frame, x - 1, y + caption - 1, tile.Width + 1, tile.Height + 1);
                        x += tile.Width + gap;
                        tile.Dispose();
                    }

                    y += heights[i];
                }
            }

            return sheet;
        }

        private static string ContrastTable()
        {
            var text = new StringBuilder();
            text.AppendLine("# #149 stage 4: contrast (WCAG 2.2, tools/gallery/Contrast.cs)");
            text.AppendLine();
            text.AppendLine("Lines and shapes need " + Contrast.MinimumForGraphics + ":1; text (the annotation role, the placeholder) needs " + Contrast.MinimumForText + ":1.");
            text.AppendLine("The contrast palette is a proposal, measured with this machine's SystemColors (not a contrast theme).");
            text.AppendLine();
            foreach ((string name, DrawingPalette palette) in new[] { ("light", DrawingPalettes.Light()), ("dark", DrawingPalettes.Dark()), ("contrast (proposal)", DrawingPalettes.ContrastProposal()) })
            {
                text.AppendLine("## " + name + " on " + Hex(palette.Background));
                text.AppendLine();
                text.AppendLine("| What | Colour | Ratio | Needs | Result |");
                text.AppendLine("|---|---|---|---|---|");
                foreach (string role in DrawingPalettes.Roles)
                    Row(text, role, palette.Of(role), palette.Background, role == "drawing.annotation" ? Contrast.MinimumForText : role == "drawing.concrete.area" ? 1.0 : Contrast.MinimumForGraphics);   // an area's fill: its 3:1 outline carries 1.4.11
                Row(text, "selection", palette.Selection, palette.Background, Contrast.MinimumForGraphics);
                Row(text, "placeholder text (ink)", palette.Ink, palette.Background, Contrast.MinimumForText);
                Row(text, "placeholder link (selection)", palette.Selection, palette.Background, Contrast.MinimumForText);
                text.AppendLine();

                // stage 5 item 1: what really lies under the bars of a section and the pile names is the concrete's tint
                Color tint = Over(Color.FromArgb(89, palette.Of("drawing.concrete.area")), palette.Background);
                text.AppendLine("### " + name + ": roles on the concrete's tint " + Hex(tint) + " (35 % of drawing.concrete.area over the background)");
                text.AppendLine();
                text.AppendLine("| What | Colour | Ratio | Needs | Result |");
                text.AppendLine("|---|---|---|---|---|");
                foreach (string role in DrawingPalettes.Roles.Where(r => !r.StartsWith("drawing.concrete", StringComparison.Ordinal)))
                    Row(text, role + " on concrete", palette.Of(role), tint, role == "drawing.annotation" ? Contrast.MinimumForText : Contrast.MinimumForGraphics);
                Row(text, "selection on concrete", palette.Selection, tint, Contrast.MinimumForGraphics);
                Row(text, "concrete outline on its tint", palette.Of("drawing.concrete"), tint, 1.0);
                text.AppendLine();
            }

            return text.ToString();
        }

        private static void Row(StringBuilder text, string what, Color colour, Color on, double needs)
        {
            double ratio = Contrast.Ratio(colour, on);
            text.AppendLine("| " + what + " | " + Hex(colour) + " | " + ratio.ToString("0.00", CultureInfo.InvariantCulture) + " | " + needs.ToString("0.0", CultureInfo.InvariantCulture)
                            + " | " + (ratio >= needs ? "pass" : "**FAIL**") + " |");
        }

        private static Color Over(Color top, Color under)
        {
            double k = top.A / 255.0;
            return Color.FromArgb((int)Math.Round(k * top.R + (1 - k) * under.R), (int)Math.Round(k * top.G + (1 - k) * under.G), (int)Math.Round(k * top.B + (1 - k) * under.B));
        }

        private static string Hex(Color c) => "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
    }
}
