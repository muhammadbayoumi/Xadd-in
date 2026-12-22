using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Canvas = mbi.platform.drawing.DrawingCanvas;
using SceneLabel = mbi.platform.drawing.Label;
using SceneMarker = mbi.platform.drawing.Marker;

namespace mbi.gallery
{
    /// <summary>
    /// MOCK ONLY (#1379 stage 4; branch claude/1379-drawing-pane-mock, which never merges): the Drawing pane in O1 A's
    /// layout beside Pile types and Piles, at 1100×640 and at the window's least size, 600×400. Each state chooses its row
    /// as a click would, through the grid's current cell, once the window shows; the pane follows it (P2) and D2 names the
    /// type (P1). Each writes what it measured to %TEMP%\mbix-1379-o1a.jsonl: the layout's sizes, the current row the page
    /// had before the choice (4e), each section's least gap between bar dots and its caption's lines (10a), and in two
    /// states the elevation's labels at each height from 100 to 700 DIP (9).
    /// </summary>
    public static partial class RebarXScenarios
    {
        // A table's rows in place of the samples', for the data states that need other data; null keeps the samples.
        private static Func<TableSchema, IReadOnlyList<CellValue[]>> MockRows;

        private static readonly ScenarioSize[] O1ASizes = { ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(600, 400) };

        private static string LogPath => Path.Combine(Path.GetTempPath(), "mbix-1379-o1a.jsonl");

        private static IEnumerable<Scenario> O1AStates(string pack, WindowTheme theme, bool every)
        {
            yield return O1A(pack, "o1a-types-p1", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"), sweep: true);
            if (!every) yield break;
            yield return O1A(pack, "o1a-types-p2", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"));
            yield return O1A(pack, "o1a-types-star-keep", theme, null, RebarXContent.PileTypesPage, f => { ChooseRow(f, "P2"); ChooseNewRow(f); });
            yield return O1A(pack, "o1a-types-star-blank", theme, null, RebarXContent.PileTypesPage, f => { ChooseRow(f, "P2"); ChooseNewRow(f); }, noMark: "blank");
            yield return O1A(pack, "o1a-piles-b02", theme, null, RebarXContent.PilesPage, f => ChooseRow(f, "B-02"));
            yield return O1A(pack, "o1a-left-out", theme, LeftOutRows, RebarXContent.PileTypesPage, f => ChooseRow(f, "P3"));
            yield return O1A(pack, "o1a-five-cuts", theme, FiveCutRows, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"), sweep: true);
            yield return O1A(pack, "o1a-expand", theme, null, RebarXContent.PileTypesPage, f => { ChooseRow(f, "P1"); Expand(f); });
            yield return O1A(pack, "o1a-zoom", theme, null, RebarXContent.PileTypesPage, f => { ChooseRow(f, "P1"); ZoomIn(f); }, density: "a");
            yield return O1A(pack, "today", theme, null, RebarXContent.PileTypesPage, null, o1a: false, density: null);
        }

        private static Scenario O1A(string pack, string name, WindowTheme theme, Func<TableSchema, IReadOnlyList<CellValue[]>> rows,
                                    string page, Action<Form> choose, bool sweep = false, string noMark = "keep", string density = "c",
                                    bool o1a = true)
        {
            string state = pack + "-" + name;
            int step = 0;
            string before = null;
            return new Scenario(Surface, state, O1ASizes, ShowMode.Modeless,
                () =>
                {
                    RebarXDrawingTab.MockO1A = o1a;
                    RebarXDrawingTab.MockNoMark = noMark;
                    ElevationScene.MockDensity = density;
                    MockRows = rows;
                    step = 0;
                    try
                    {
                        return OpenTakingData(theme, newWorkbook: false);
                    }
                    finally
                    {
                        MockRows = null;
                    }
                },
                form =>
                {
                    if (!form.Visible) return false;
                    switch (step++)
                    {
                        case 0:
                            // 4e: the page's current row before any choice, as the page opened.
                            before = CurrentKey(form) ?? "(none)";
                            return false;
                        case 1:
                            choose?.Invoke(form);
                            // D2 shows the tab's heading again, as the window's redraw does in Excel (the gallery's context
                            // does not redraw).
                            OpenDrawing(form);
                            return false;
                        default:
                            return true;
                    }
                },
                form =>
                {
                    Log(form, state, before, sweep);
                    return O1AMarkers(form);
                },
                form =>
                {
                    Pick(form, page);
                    OpenDrawing(form);
                });
        }

        // The grid in front: the visible editor with rows.
        private static TableEditor Grid(Form form) =>
            Descendants(form).OfType<TableEditor>().FirstOrDefault(e => e.Visible && e.Rows.Count > 0);

        private static string CurrentKey(Form form)
        {
            DataGridViewRow row = Grid(form)?.CurrentRow;
            if (row == null) return null;
            return row.Tag is TableEditorRow held ? (held.IsNew ? "(new row)" : held.Key) : "(Windows' new row)";
        }

        // Makes the row whose key is the text current, as a click on its first cell does.
        private static void ChooseRow(Form form, string key)
        {
            TableEditor grid = Grid(form) ?? throw new InvalidOperationException("No grid shows rows.");
            DataGridViewRow row = grid.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(r => r.Tag is TableEditorRow held && string.Equals(held.Key, key, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException("The grid has no row '" + key + "'.");
            grid.CurrentCell = row.Cells[FirstColumn(grid)];
        }

        // Makes the «*» row current: the grid's last row, which holds no data.
        private static void ChooseNewRow(Form form)
        {
            TableEditor grid = Grid(form) ?? throw new InvalidOperationException("No grid shows rows.");
            DataGridViewRow row = grid.Rows[grid.Rows.Count - 1];
            if (row.Tag is TableEditorRow held && !held.IsNew) throw new InvalidOperationException("The grid's last row is not the «*» row.");
            grid.CurrentCell = row.Cells[FirstColumn(grid)];
        }

        private static int FirstColumn(TableEditor grid) =>
            grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).First().Index;

        // Expand (G6.2), as its button presses it.
        private static void Expand(Form form)
        {
            var view = (WindowView)form.Tag;
            typeof(WindowView).GetMethod("ToggleExpand", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
        }

        // Eight notches of the wheel about the cage's 3 m level, as the density page's c-zoom.
        private static void ZoomIn(Form form)
        {
            Canvas canvas = Elevation(form);
            canvas.Refresh();
            if (canvas.View == null) return;
            PointF at = canvas.View.ToDevice(new mbi.platform.drawing.Point2(0, -3.0));
            canvas.PlainWheelZooms = true;
            typeof(Control).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(canvas, new object[] { new MouseEventArgs(MouseButtons.None, 0, (int)at.X, (int)at.Y, 8 * SystemInformation.MouseWheelScrollDelta) });
            canvas.PlainWheelZooms = false;
        }

        // P1 has five cuts: its spiral changes at 3, 7 and 11 m and its main bars at 10 m.
        private static IReadOnlyList<CellValue[]> FiveCutRows(TableSchema schema)
        {
            if (schema != RebarXTables.SpiralZones) return null;
            return new[]
            {
                Row("P1", 1, 3000, 12, 100), Row("P1", 2, 4000, 12, 150), Row("P1", 3, 4000, 12, 200), Row("P1", 4, 7000, 12, 150),
                Row("P2", 1, 14000, 10, 150), Row("P3", 1, 10000, 10, 200),
            };
        }

        // P3 typed twice in Pile types: the drawings leave it out for an Error (V-03), as 1299c's gallery does.
        private static IReadOnlyList<CellValue[]> LeftOutRows(TableSchema schema)
        {
            if (schema != RebarXTables.PileTypes) return null;
            List<CellValue[]> rows = TableEditorSamples.PileTypesRows().ToList();
            rows.Add(rows[2].ToArray());
            return rows;
        }

        private static IEnumerable<Marker> O1AMarkers(Form form)
        {
            var found = new List<Marker>();
            foreach (ToolStrip strip in Descendants(form).OfType<ToolStrip>().Where(s => s.Visible))
            {
                foreach (ToolStripItem item in strip.Items)
                {
                    if (!item.Visible) continue;
                    if (item is ToolStripButton tab && tab.Checked && tab.Text == RebarXDrawingTab.TabTitle)
                        found.Add(new Marker("D1 tab «" + tab.Text + "»", strip, () => tab.Bounds));
                    else if (item is ToolStripLabel title && title.Text != null && title.Text.StartsWith(RebarXDrawingTab.HeadingWords, StringComparison.Ordinal))
                        found.Add(new Marker("D2 heading «" + title.Text + "»", strip, () => title.Bounds));
                }
            }
            TableEditor grid = Grid(form);
            if (grid?.CurrentRow != null)
            {
                int index = grid.CurrentRow.Index;
                found.Add(new Marker("The page's current row: " + (CurrentKey(form) ?? "?"), grid, () => grid.GetRowDisplayRectangle(index, true)));
            }
            ComboBox picker = Descendants(form).OfType<ComboBox>().FirstOrDefault(c => c.Visible && c.AccessibleName == RebarXDrawingTab.PickerName);
            if (picker != null) found.Add(new Marker("Picker «" + RebarXDrawingTab.PickerName + "» (today)", picker));
            Control views = Descendants(form).FirstOrDefault(c => c.Visible && c.AccessibleName == RebarXDrawingTab.ViewPickerName);
            if (views != null) found.Add(new Marker("View switch (today; #1415 removes it)", views));
            Canvas elevation = Elevation(form);
            if (elevation != null) found.Add(new Marker("Elevation canvas «" + elevation.AccessibleName + "»", elevation));
            List<Canvas> sections = Sections(form);
            if (sections.Count > 0) found.Add(new Marker("Section canvas «" + sections[0].AccessibleName + "» (" + sections.Count + " sections)", sections[0]));
            System.Windows.Forms.Label caption = Descendants(form).OfType<System.Windows.Forms.Label>()
                .FirstOrDefault(l => l.Visible && l.Text.StartsWith("Section ", StringComparison.Ordinal));
            if (caption != null) found.Add(new Marker("Section caption «" + caption.Text.Replace(Environment.NewLine, " / ") + "»", caption));
            foreach (System.Windows.Forms.Label words in Descendants(form).OfType<System.Windows.Forms.Label>()
                         .Where(l => l.Visible && (l.Text.StartsWith("Not drawn: ", StringComparison.Ordinal) || l.Text == Canvas.EmptyText)))
                found.Add(new Marker("Words «" + words.Text.Replace(Environment.NewLine, " / ") + "»", words));
            return found;
        }

        private static List<Canvas> Sections(Form form) =>
            Descendants(form).OfType<Canvas>().Where(c => c.Visible && (c.AccessibleName ?? "").StartsWith("Section ", StringComparison.Ordinal)).ToList();

        // One JSON line for the state and size: the layout, 4e, 10a, and with sweep the labels' overlaps by height (9).
        private static void Log(Form form, string state, string before, bool sweep)
        {
            var json = new StringBuilder();
            json.Append("{\"state\":").Append(Q(state));
            json.Append(",\"formClient\":[").Append(form.ClientSize.Width).Append(',').Append(form.ClientSize.Height).Append(']');
            json.Append(",\"currentBeforeChoice\":").Append(Q(before));
            json.Append(",\"currentAfter\":").Append(Q(CurrentKey(form)));
            ToolStripLabel heading = Descendants(form).OfType<ToolStrip>().SelectMany(s => s.Items.OfType<ToolStripLabel>())
                .FirstOrDefault(l => !(l is ToolStripButton) && l.Text != null && l.Text.StartsWith(RebarXDrawingTab.HeadingWords, StringComparison.Ordinal));
            json.Append(",\"heading\":").Append(Q(heading?.Text));
            Canvas elevation = Elevation(form);
            if (elevation != null)
            {
                Control body = elevation.Parent;
                json.Append(",\"dpi\":").Append(elevation.Dpi);
                json.Append(",\"body\":[").Append(body.ClientSize.Width).Append(',').Append(body.ClientSize.Height).Append(']');
                json.Append(",\"bodyScrolls\":").Append(body is ScrollableControl scroll && scroll.VerticalScroll.Visible ? "true" : "false");
                json.Append(",\"elevationPx\":[").Append(elevation.Width).Append(',').Append(elevation.Height).Append(']');
                List<Canvas> sections = Sections(form);
                json.Append(",\"sections\":[");
                for (int i = 0; i < sections.Count; i++)
                {
                    if (i > 0) json.Append(',');
                    json.Append(SectionJson(sections[i], form));
                }
                json.Append(']');
                if (sweep && form.ClientSize.Width > 800) json.Append(",\"sweep\":").Append(Sweep(elevation));
            }
            json.Append('}');
            File.AppendAllText(LogPath, json.ToString() + "\n");
        }

        // 10a: the section's cell, its least gap between two bar dots in DIP, and its caption's lines.
        private static string SectionJson(Canvas section, Form form)
        {
            section.Refresh();
            mbi.platform.drawing.ViewTransform view = section.View;
            var json = new StringBuilder("{\"name\":").Append(Q(section.AccessibleName));
            json.Append(",\"cellPx\":[").Append(section.Width).Append(',').Append(section.Height).Append(']');
            if (view != null && section.Scene != null)
            {
                List<SceneMarker> dots = section.Scene.Layers.SelectMany(l => l.Primitives).OfType<SceneMarker>()
                    .Where(m => m.Kind == mbi.platform.drawing.MarkerKind.Dot).ToList();
                double least = double.MaxValue, radius = 0;
                for (int i = 0; i < dots.Count; i++)
                {
                    PointF a = view.ToDevice(dots[i].Point);
                    double ra = view.DeviceLength(dots[i].Size, dots[i].Unit) / 2;
                    radius = Math.Max(radius, ra);
                    for (int j = i + 1; j < dots.Count; j++)
                    {
                        PointF b = view.ToDevice(dots[j].Point);
                        double rb = view.DeviceLength(dots[j].Size, dots[j].Unit) / 2;
                        double gap = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) - ra - rb;
                        least = Math.Min(least, gap);
                    }
                }
                double perDip = view.Dpi / 96.0;
                json.Append(",\"dots\":").Append(dots.Count);
                json.Append(",\"dotDiameterDip\":").Append(F(2 * radius / perDip));
                json.Append(",\"leastGapDip\":").Append(dots.Count < 2 ? "null" : F(least / perDip));
            }
            System.Windows.Forms.Label caption = section.Parent?.Controls.OfType<System.Windows.Forms.Label>()
                .FirstOrDefault(l => l.Bounds.Top >= section.Bounds.Bottom && l.Bounds.Left == section.Bounds.Left);
            if (caption != null)
            {
                int lines = (int)Math.Round((double)caption.Height / caption.Font.Height);
                json.Append(",\"caption\":").Append(Q(caption.Text.Replace(Environment.NewLine, " / ")));
                json.Append(",\"captionLines\":").Append(lines);
            }
            return json.Append('}').ToString();
        }

        // 9: the elevation's labels laid out as the renderer draws them, at each height from 100 to 700 DIP; for each height
        // with two labels overlapping, the first such pair. The canvas is put back at its height after.
        private static string Sweep(Canvas canvas)
        {
            int saved = canvas.Height;
            var json = new StringBuilder("{\"overlaps\":[");
            bool first = true;
            using (var renderer = new mbi.platform.drawing.SceneRenderer(canvas.Palette))
            {
                for (int dip = 100; dip <= 700; dip += 2)
                {
                    canvas.Height = (int)Math.Round(dip * canvas.Dpi / 96.0);
                    canvas.Refresh();
                    mbi.platform.drawing.ViewTransform view = canvas.View;
                    if (view == null || canvas.Scene == null) continue;
                    List<SceneLabel> labels = canvas.Scene.Layers.SelectMany(l => l.Primitives).OfType<SceneLabel>().Where(l => l.Angle == 0).ToList();
                    List<RectangleF> boxes = labels.Select(l => Box(l, view, renderer)).ToList();
                    string pair = null;
                    for (int i = 0; i < boxes.Count && pair == null; i++)
                        for (int j = i + 1; j < boxes.Count && pair == null; j++)
                        {
                            RectangleF both = RectangleF.Intersect(boxes[i], boxes[j]);
                            if (both.Width > 0.5f && both.Height > 0.5f) pair = labels[i].Text + " | " + labels[j].Text;
                        }
                    if (pair == null) continue;
                    if (!first) json.Append(',');
                    first = false;
                    json.Append("[").Append(dip).Append(',').Append(Q(pair)).Append(']');
                }
            }
            canvas.Height = saved;
            canvas.Refresh();
            return json.Append("]}").ToString();
        }

        private static RectangleF Box(SceneLabel label, mbi.platform.drawing.ViewTransform view, mbi.platform.drawing.SceneRenderer renderer)
        {
            PointF at = view.ToDevice(label.Anchor);
            double em = view.DeviceLength(label.Size, label.Unit);
            SizeF size = renderer.Measure(label, em);
            (double across, double down) = SceneLabel.BoxOffset(label.Alignment);
            return new RectangleF((float)(at.X + across * size.Width), (float)(at.Y + down * size.Height), size.Width, size.Height);
        }

        private static string Q(string text) => text == null ? "null"
            : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ") + "\"";

        private static string F(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
