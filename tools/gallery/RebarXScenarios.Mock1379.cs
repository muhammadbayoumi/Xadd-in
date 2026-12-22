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
using mbi.window.core;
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

        // The tables the state open read, for the states that change a cell after the open (stage 5, C-S3).
        private static InMemoryTableStore MockTables;

        private static readonly ScenarioSize[] O1ASizes = { ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(600, 400) };

        private static string LogPath => Path.Combine(Path.GetTempPath(), "mbix-1379-o1a.jsonl");

        private static IEnumerable<Scenario> O1AStates(string pack, WindowTheme theme, bool every)
        {
            yield return O1A(pack, "o1a-types-p1", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"), sweep: true);
            if (!every)
            {
                // The module's native Labels in each theme: O1 A's left-out words, and today's (#1315) beside them.
                yield return O1A(pack, "o1a-left-out", theme, LeftOutRows, RebarXContent.PileTypesPage, f => ChooseRow(f, "P3"));
                yield return O1A(pack, "today-left-out", theme, LeftOutRows, RebarXContent.PileTypesPage, f => ChooseRow(f, "P3"), o1a: false, density: null);
                yield break;
            }
            yield return O1A(pack, "o1a-types-p2", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"));
            // Stage 5, side by side for the owner: the band as chosen (-7948907845), tone at Polygon.FillOpacity (B-M2), and
            // the sections three to a row as O1 A drew them (A-S2, B-M3).
            yield return O1A(pack, "o1a-band-as-chosen", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"), density: "c");
            yield return O1A(pack, "o1a-cells-three", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"), cells: "three");
            // Stage 5 (C-O5, F19): the keyboard in the pane, on the first section.
            yield return O1A(pack, "o1a-keyboard", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"),
                             more: new Action<Form>[] { f => Descendants(f).OfType<Canvas>().FirstOrDefault(c => c.Visible && (c.AccessibleName ?? "").StartsWith("Section ", StringComparison.Ordinal))?.Focus() });
            // Stage 5 (C-M1, C-M2, D-M1): the build before #1415, with today's switch and Export, which writes the type shown.
            yield return O1A(pack, "o1a-interim-types-p2", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"), interim: true);
            // Stage 5 (C-M3): a table Excel refuses while a cell is edited; the pane says which, as Cage's row and the page do.
            yield return O1A(pack, "o1a-refused", theme, null, RebarXContent.PileTypesPage, null, refused: RebarXTables.SpiralZones);
            // Stage 5 (C-S1): P2's Section B fails to paint: the failure's words in a cell of today's width.
            yield return O1A(pack, "o1a-section-fails", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"), fails: "Section B",
                             more: new Action<Form>[] { f => ShowSection(f, "Section B") });
            // Stage 5 (C-M4, D-S2): P2 on Pile types, then B-02 (P3) on Piles, then Pile types again: the pane shows P2 again.
            yield return O1A(pack, "o1a-page-return", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"),
                             more: new Action<Form>[] { f => Pick(f, RebarXContent.PilesPage), f => ChooseRow(f, "B-02"), f => Pick(f, RebarXContent.PileTypesPage) });
            // Stage 5 (B-S2): a mark longer than D2 has room for at 600 × 400 ends in «…» before the ⌄.
            yield return O1A(pack, "o1a-long-mark", theme, LongMarkRows, RebarXContent.PileTypesPage, f => ChooseRow(f, LongMark));
            // Stage 5 (C-S3): P2's mark renamed to P4 in its own row, then cleared there, under each 4d rule.
            yield return O1A(pack, "o1a-rename", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"),
                             more: new Action<Form>[] { f => ChangeCurrentType(f, "P4") });
            yield return O1A(pack, "o1a-cleared-keep", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"),
                             more: new Action<Form>[] { f => ChangeCurrentType(f, "") });
            yield return O1A(pack, "o1a-cleared-blank", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"), noMark: "blank",
                             more: new Action<Form>[] { f => ChangeCurrentType(f, "") });
            // Stage 5 (C-S2): B-02 (P3) on Piles, then a pile whose Type is blank, under each 4d rule.
            yield return O1A(pack, "o1a-piles-notype-keep", theme, NoTypePileRows, RebarXContent.PilesPage, f => ChooseRow(f, "B-02"),
                             more: new Action<Form>[] { f => ChooseRow(f, NoTypePile) });
            yield return O1A(pack, "o1a-piles-notype-blank", theme, NoTypePileRows, RebarXContent.PilesPage, f => ChooseRow(f, "B-02"), noMark: "blank",
                             more: new Action<Form>[] { f => ChooseRow(f, NoTypePile) });
            // Stage 5 (round 2's words): B-02 (P3) on Piles, then P3 renamed P9 in the workbook's Pile types while Piles stays
            // in front: the pile names a type the read no longer has, under each 4d option.
            yield return O1A(pack, "o1a-piles-type-renamed-keep", theme, null, RebarXContent.PilesPage, f => ChooseRow(f, "B-02"),
                             more: new Action<Form>[] { f => ChangeCell(f, RebarXTables.PileTypes, "P3", RebarXTables.HeaderOf(PileTables.Types, PileTables.Type), CellValue.FromText("P9")) });
            yield return O1A(pack, "o1a-piles-type-renamed-blank", theme, null, RebarXContent.PilesPage, f => ChooseRow(f, "B-02"), noMark: "blank",
                             more: new Action<Form>[] { f => ChangeCell(f, RebarXTables.PileTypes, "P3", RebarXTables.HeaderOf(PileTables.Types, PileTables.Type), CellValue.FromText("P9")) });
            // Stage 5 (adversary 2, should 1): P2 on Pile types, B-02 (P3) on Piles, Pile types again, then B-02's Easting
            // changed in the workbook while Piles is hidden: its grid rebinds and sends B-02 again; the pane stays on P2.
            yield return O1A(pack, "o1a-hidden-rebind", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"),
                             more: new Action<Form>[] { f => Pick(f, RebarXContent.PilesPage), f => ChooseRow(f, "B-02"), f => Pick(f, RebarXContent.PileTypesPage),
                                                        f => ChangeCell(f, RebarXTables.Piles, "B-02", RebarXTables.Piles.Columns[2].Header, CellValue.FromNumber(512344.80)) });
            // Stage 5 (D-S2): P3 on Pile types, then Cage, whose open chose P1: the pane shows Cage's P1.
            yield return O1A(pack, "o1a-cage-switch", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P3"),
                             more: new Action<Form>[] { f => { Pick(f, RebarXContent.CagePage); SetLook(f, ChoiceRowLook.A); } });
            yield return O1A(pack, "o1a-types-star-keep", theme, null, RebarXContent.PileTypesPage, f => { ChooseRow(f, "P2"); ChooseNewRow(f); });
            yield return O1A(pack, "o1a-types-star-blank", theme, null, RebarXContent.PileTypesPage, f => { ChooseRow(f, "P2"); ChooseNewRow(f); }, noMark: "blank");
            yield return O1A(pack, "o1a-piles-b02", theme, null, RebarXContent.PilesPage, f => ChooseRow(f, "B-02"));
            yield return O1A(pack, "o1a-left-out", theme, LeftOutRows, RebarXContent.PileTypesPage, f => ChooseRow(f, "P3"));
            yield return O1A(pack, "o1a-five-cuts", theme, FiveCutRows, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"), sweep: true);
            yield return O1A(pack, "o1a-expand", theme, null, RebarXContent.PileTypesPage, f => { ChooseRow(f, "P1"); Expand(f); });
            yield return O1A(pack, "o1a-zoom", theme, null, RebarXContent.PileTypesPage, f => { ChooseRow(f, "P1"); ZoomIn(f); }, density: "a");
            // Stage 5 round 2 (M-E1): the pane's first open after the row was chosen, under both rules: it draws the row's type.
            yield return O1A(pack, "o1a-first-open-keep", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"),
                             openFirst: false, more: new Action<Form>[] { OpenDrawing });
            yield return O1A(pack, "o1a-first-open-blank", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"), noMark: "blank",
                             openFirst: false, more: new Action<Form>[] { OpenDrawing });
            // Round 2 (N1): a fresh window in the interim, the pane never opened: Export writes the row's type.
            yield return O1A(pack, "o1a-interim-fresh", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P2"), interim: true,
                             openFirst: false);
            // Round 2 (S1): the interim, from a drawn type to a left-out one: the split goes inactive, with its reason.
            yield return O1A(pack, "o1a-interim-left-out", theme, LeftOutRows, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"), interim: true,
                             more: new Action<Form>[] { f => ChooseRow(f, "P3") });
            // Round 2 (S5): a drawn type while another is left out: the list first, as main has it.
            yield return O1A(pack, "o1a-left-out-other", theme, LeftOutRows, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"));
            // Round 2 (M-E3): Tab to the last section, then Page Down.
            yield return O1A(pack, "o1a-keyboard-last", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"),
                             more: new Action<Form>[] { FocusLastSection });
            yield return O1A(pack, "o1a-keyboard-pagedown", theme, null, RebarXContent.PileTypesPage, f => ChooseRow(f, "P1"),
                             more: new Action<Form>[] { FocusLastSection, f => Press(f, Keys.PageDown) });
            yield return O1A(pack, "today", theme, null, RebarXContent.PileTypesPage, null, o1a: false, density: null);
            yield return O1ACage(pack, theme);
        }

        private static Scenario O1A(string pack, string name, WindowTheme theme, Func<TableSchema, IReadOnlyList<CellValue[]>> rows,
                                    string page, Action<Form> choose, bool sweep = false, string noMark = "keep", string density = "co",
                                    bool o1a = true, bool interim = false, TableSchema refused = null, Action<Form>[] more = null,
                                    string cells = "wide", string fails = null, bool openFirst = true)
        {
            string state = pack + "-" + name;
            int step = 0;
            string before = null;
            int made = 0;
            return new Scenario(Surface, state, O1ASizes, ShowMode.Modeless,
                () =>
                {
                    RebarXDrawingTab.MockO1A = o1a;
                    RebarXDrawingTab.MockInterim = interim;
                    RebarXDrawingTab.MockCells = cells;
                    RebarXDrawingTab.MockFailCaption = fails;
                    RebarXDrawingTab.MockNoMark = noMark;
                    ElevationScene.MockDensity = density;
                    MockRows = rows;
                    step = 0;
                    try
                    {
                        MockTables = Tables(false);
                        return OpenTakingData(theme, MockTables, refused);
                    }
                    finally
                    {
                        MockRows = null;
                    }
                },
                form =>
                {
                    if (!form.Visible) return false;
                    int k = step++;
                    if (k == 0)
                    {
                        // 4e: the page's current row before any choice, as the page opened.
                        before = CurrentKey(form) ?? "(none)";
                        made = RebarXDrawingTab.MockMade;
                        return false;
                    }
                    if (k == 1 || (more != null && k - 2 < more.Length))
                    {
                        // The choice, then each later step at a settle of its own, as clicks come one at a time.
                        if (k == 1) choose?.Invoke(form);
                        else more[k - 2](form);
                        // Today's D2 shows the tab's heading again only when the window redraws, which the gallery's context
                        // does not; O1 A's pane fits its title alone (SideTab.HeadingChanged, D-S1), so nothing is reopened.
                        if (!o1a) OpenDrawing(form);
                        return false;
                    }
                    if (k >= 2 + (more?.Length ?? 0) && k < 5 + (more?.Length ?? 0))
                    {
                        // The pane follows after the message that raised the change (coalesced, D-S1), and a grid's rebind
                        // raises its row after its own message: three more pumps.
                        if (!o1a) OpenDrawing(form);
                        return false;
                    }
                    return true;
                },
                form =>
                {
                    MockMadeSince = RebarXDrawingTab.MockMade - made;
                    Log(form, state, before, sweep);
                    return O1AMarkers(form);
                },
                form =>
                {
                    Pick(form, page);
                    // Round 2 (M-E1): a state may open the tab after its row is chosen, as a first open does.
                    if (openFirst) OpenDrawing(form);
                });
        }

        // Round 2 (M-E3): the keyboard's way to the last section, as Tab gives it the focus (no button is down).
        private static void FocusLastSection(Form form) =>
            Descendants(form).OfType<Canvas>().LastOrDefault(c => c.Visible && (c.AccessibleName ?? "").StartsWith("Section ", StringComparison.Ordinal))?.Focus();

        // A key pressed on the control with the focus, as the message loop hands it over (PreProcessMessage, then its parents).
        private static void Press(Form form, Keys key)
        {
            Control focused = Focused(form) ?? throw new InvalidOperationException("Nothing has the focus.");
            Message message = Message.Create(focused.Handle, 0x0100, (IntPtr)(int)key, IntPtr.Zero);   // WM_KEYDOWN
            focused.PreProcessMessage(ref message);
        }

        private static Control Focused(Form form)
        {
            Control at = form;
            while (at is ContainerControl container && container.ActiveControl != null) at = container.ActiveControl;
            return at == form ? null : at;
        }

        // Export's split on the page in front, as TopRow draws it: active or not, and its reason.
        private static string ExportSplit(Form form)
        {
            ToolStripItem split = Descendants(form).OfType<ToolStrip>().SelectMany(s => s.Items.Cast<ToolStripItem>())
                .FirstOrDefault(i => i.Name == WindowButtons.ShareId && i.Visible);
            if (split == null) return "none";
            object active = split.GetType().GetProperty("MainActive", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.GetValue(split);
            return "active=" + active + " tip=" + split.ToolTipText + " desc=" + split.AccessibleDescription;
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

        // Stage 5 (B-S2): P1 under the gallery's long mark (Cage's row's state, RebarXScenarios.cs:167) in every table that
        // names it; a mark is as long as a cell holds.
        private static IReadOnlyList<CellValue[]> LongMarkRows(TableSchema schema) =>
            SampleRows(schema).Select(row => row.Select(c => c.Text == "P1" ? CellValue.FromText(LongMark) : c).ToArray()).ToList();

        // Stage 5 (C-S2): one more pile, whose Type is blank, as one just added.
        private const string NoTypePile = "C-01";

        private static IReadOnlyList<CellValue[]> NoTypePileRows(TableSchema schema)
        {
            if (schema != RebarXTables.Piles) return null;
            List<CellValue[]> rows = SampleRows(schema).ToList();
            CellValue[] pile = rows[0].ToArray();
            pile[0] = CellValue.FromText(NoTypePile);
            pile[1] = CellValue.FromText("");
            rows.Add(pile);
            return rows;
        }

        // Stage 5 (D-S1): canvases made between the page's open and the picture, for the log.
        private static int MockMadeSince;

        // Stage 5 (C-S1): the pane's body scrolled to the section named, as its scroll bar does, with no focus moved.
        private static void ShowSection(Form form, string name)
        {
            Control canvas = Descendants(form).OfType<Canvas>().FirstOrDefault(c => (c.AccessibleName ?? "").StartsWith(name, StringComparison.Ordinal));
            for (Control up = canvas?.Parent; up != null; up = up.Parent)
            {
                if (up is ScrollableControl scrolls && scrolls.AutoScroll)
                {
                    scrolls.ScrollControlIntoView(canvas);
                    return;
                }
            }
        }

        // Stage 5 (adversary 2, should 1): a cell of the row whose key is given changed in the workbook, as ChangeCurrentType.
        private static void ChangeCell(Form form, TableSchema schema, string key, string header, CellValue value)
        {
            RowSnapshot row = MockTables?.Read(schema).Snapshot.Rows.FirstOrDefault(r => r.Key == key);
            if (row == null) return;
            MockTables.SetCell(schema.TableId, row.SheetRow, header, value);
            Told(form, schema);
        }

        private static void Told(Form form, TableSchema schema)
        {
            const BindingFlags inside = BindingFlags.NonPublic | BindingFlags.Instance;
            object content = typeof(WindowView).GetField("_content", inside).GetValue((WindowView)form.Tag);
            var edits = (EditService)content.GetType().GetField("_edits", inside).GetValue(content);
            edits.MarkChanged(ChangeOrigin.Manual, schema.TableId);
            edits.ReadChanged();
        }

        // Stage 5 (C-S3): the current row's Type changed in the workbook, as Excel's change event reaches RebarX: the cell set in
        // the tables, then the service told, as RebarXContent.TablesChanged does through the window's dispatcher, which the
        // gallery's context has none of.
        private static void ChangeCurrentType(Form form, string mark)
        {
            if (!(Grid(form)?.CurrentRow?.Tag is TableEditorRow row) || MockTables == null) return;
            MockTables.SetCell(RebarXTables.PileTypes.TableId, row.SheetRow, RebarXTables.HeaderOf(PileTables.Types, PileTables.Type),
                               CellValue.FromText(mark));
            const BindingFlags inside = BindingFlags.NonPublic | BindingFlags.Instance;
            object content = typeof(WindowView).GetField("_content", inside).GetValue((WindowView)form.Tag);
            var edits = (EditService)content.GetType().GetField("_edits", inside).GetValue(content);
            edits.MarkChanged(ChangeOrigin.Manual, RebarXTables.PileTypes.TableId);
            edits.ReadChanged();
        }

        // P3 typed twice in Pile types: the drawings leave it out for an Error (V-03), as 1299c's gallery does.
        private static IReadOnlyList<CellValue[]> LeftOutRows(TableSchema schema)
        {
            if (schema != RebarXTables.PileTypes) return null;
            List<CellValue[]> rows = TableEditorSamples.PileTypesRows().ToList();
            rows.Add(rows[2].ToArray());
            return rows;
        }

        // The Cage state (row 4a), drawn last by the ruling -7948993737: 1299c's row in look A (#1291 Q1 A; the owner has not
        // chosen among A, B and C), from claude/vibrant-bardeen-840594 at d698659d, merged into this mock only with its
        // session's agreement (local_d0968fd9, 2026-12-22). P2 is chosen in the row, as a press on it does; the pane follows.
        private static Scenario O1ACage(string pack, WindowTheme theme)
        {
            string state = pack + "-o1a-cage-look-a";
            int step = 0;
            return new Scenario(Surface, state, O1ASizes, ShowMode.Modeless,
                () =>
                {
                    RebarXDrawingTab.MockO1A = true;
                    RebarXDrawingTab.MockInterim = false;
                    RebarXDrawingTab.MockCells = "wide";
                    RebarXDrawingTab.MockFailCaption = null;
                    RebarXDrawingTab.MockNoMark = "keep";
                    ElevationScene.MockDensity = "co";
                    MockRows = null;
                    step = 0;
                    return OpenTakingData(theme, Tables(TableEditorSamples.PileTypesRows()));
                },
                form =>
                {
                    if (!form.Visible) return false;
                    switch (step++)
                    {
                        case 0:
                            Choose(form, "P2");
                            SetLook(form, ChoiceRowLook.A);
                            OpenDrawing(form);
                            return false;
                        case 1:
                            // The pane follows after the message that raised the change (coalesced, D-S1).
                            OpenDrawing(form);
                            return false;
                        default:
                            return true;
                    }
                },
                form =>
                {
                    Log(form, state, "(Cage: P1 at the open)", false);
                    var found = new List<Marker>(O1AMarkers(form, grid: false));
                    ChoiceRow row = TypeRowOf(form);
                    IReadOnlyList<RadioButton> choices = Choices(form);
                    for (int i = 0; i < choices.Count; i++)
                        if (choices[i].Checked) found.Add(new Marker("Cage's row, look A: «" + row.Items[i].Text + "» chosen", choices[i]));
                    return found;
                },
                form =>
                {
                    Pick(form, RebarXContent.CagePage);
                    SetLook(form, ChoiceRowLook.A);
                    OpenDrawing(form);
                });
        }

        private static IEnumerable<Marker> O1AMarkers(Form form, bool grid = true)
        {
            var found = new List<Marker>();
            foreach (ToolStrip strip in Descendants(form).OfType<ToolStrip>().Where(s => s.Visible))
            {
                foreach (ToolStripItem item in strip.Items)
                {
                    if (!item.Visible) continue;
                    if (item is ToolStripButton tab && tab.Checked && tab.Text == RebarXDrawingTab.TabTitle)
                        found.Add(new Marker("D1 tab «" + tab.Text + "»", strip, () => tab.Bounds));
                    else if (item is ToolStripLabel title && title.Name == WindowButtons.TabTitleName && !string.IsNullOrEmpty(title.Text))
                        found.Add(new Marker("D2 heading «" + title.Text + "»", strip, () => title.Bounds));
                }
            }
            TableEditor editor = grid ? Grid(form) : null;
            if (editor?.CurrentRow != null)
            {
                int index = editor.CurrentRow.Index;
                found.Add(new Marker("The page's current row: " + (CurrentKey(form) ?? "?"), editor, () => editor.GetRowDisplayRectangle(index, true)));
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
                .FirstOrDefault(l => l.Name == WindowButtons.TabTitleName);
            json.Append(",\"heading\":").Append(Q(heading?.Text));
            {
                const BindingFlags inside = BindingFlags.NonPublic | BindingFlags.Instance;
                object content = typeof(WindowView).GetField("_content", inside).GetValue((WindowView)form.Tag);
                var tab = content.GetType().GetField("_drawing", inside)?.GetValue(content) as RebarXDrawingTab;
                json.Append(",\"pane\":").Append(Q(tab?.MockState));
                json.Append(",\"export\":").Append(Q((tab?.MockExport ?? "") + " split " + ExportSplit(form)));
                json.Append(",\"canvasesMadeAfterOpen\":").Append(MockMadeSince);
            }
            Canvas elevation = Elevation(form);
            if (elevation != null)
            {
                Control body = elevation.Parent;
                json.Append(",\"dpi\":").Append(elevation.Dpi);
                json.Append(",\"body\":[").Append(body.ClientSize.Width).Append(',').Append(body.ClientSize.Height).Append(']');
                json.Append(",\"bodyScrolls\":").Append(body is ScrollableControl scroll && scroll.VerticalScroll.Visible ? "true" : "false");
                if (body is ScrollableControl scrolled)
                    json.Append(",\"scrollY\":[").Append(-scrolled.AutoScrollPosition.Y).Append(',').Append(scrolled.DisplayRectangle.Height)
                        .Append(',').Append(scrolled.ClientSize.Height).Append(']');
                json.Append(",\"focused\":").Append(Q(Focused(form)?.AccessibleName));
                json.Append(",\"elevationPx\":[").Append(elevation.Width).Append(',').Append(elevation.Height).Append(']');
                json.Append(",\"cageShown\":").Append(CageShown(elevation, body));
                List<Canvas> sections = Sections(form);
                json.Append(",\"sections\":[");
                for (int i = 0; i < sections.Count; i++)
                {
                    if (i > 0) json.Append(',');
                    json.Append(SectionJson(sections[i], form));
                }
                json.Append(']');
                if (sweep) json.Append(",\"sweep\":").Append(Sweep(elevation));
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

        // 9: the elevation's labels laid out as the renderer draws them, at each height from 100 to 700 DIP. Two labels
        // collide where their ink does: a label's box is its glyphs' outline, the path its halo strokes (SceneRenderer.Text),
        // not its line box, whose leading overlaps where no glyph does. For each pair that collides at some height, the
        // heights it collides at, as ranges; and the elevation's vertical scale in DIP a metre every 50 DIP, which stops
        // growing once the pane's width bounds the fit. The canvas is put back at its height after.
        private static string Sweep(Canvas canvas)
        {
            int saved = canvas.Height;
            var pairs = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
            var deepest = new Dictionary<string, double>(StringComparer.Ordinal);
            var unmeasured = new List<int>();
            var scale = new StringBuilder();
            // O1 A lays the elevation out again whenever the body resizes, which a height that shows or hides the body's
            // scroll bar makes it do; held off here, so each height is the one asked for.
            bool o1a = RebarXDrawingTab.MockO1A;
            RebarXDrawingTab.MockO1A = false;
            try
            {
                using (var renderer = new mbi.platform.drawing.SceneRenderer(canvas.Palette))
                {
                    for (int dip = 100; dip <= 700; dip += 2)
                    {
                        int asked = (int)Math.Round(dip * canvas.Dpi / 96.0);
                        canvas.Height = asked;
                        canvas.Refresh();
                        mbi.platform.drawing.ViewTransform view = canvas.View;
                        if (view == null || canvas.Scene == null || canvas.Height != asked || view.Device.Height != asked)
                        {
                            unmeasured.Add(dip);
                            continue;
                        }
                        if (dip % 50 == 0)
                            scale.Append(scale.Length > 0 ? "," : "").Append('[').Append(dip).Append(',').Append(F(view.ScaleUp * 96.0 / view.Dpi)).Append(']');
                        List<SceneLabel> labels = canvas.Scene.Layers.SelectMany(l => l.Primitives).OfType<SceneLabel>().Where(l => l.Angle == 0).ToList();
                        List<RectangleF> boxes = labels.Select(l => Ink(l, view, renderer)).ToList();
                        for (int i = 0; i < boxes.Count; i++)
                            for (int j = i + 1; j < boxes.Count; j++)
                            {
                                if (boxes[i].IsEmpty || boxes[j].IsEmpty) continue;
                                RectangleF both = RectangleF.Intersect(boxes[i], boxes[j]);
                                if (!(both.Width > 0.5f && both.Height > 0.5f)) continue;
                                string key = labels[i].Text + " | " + labels[j].Text;
                                if (!pairs.TryGetValue(key, out List<int> at)) pairs.Add(key, at = new List<int>());
                                at.Add(dip);
                                double depth = Math.Min(both.Width, both.Height) * 96.0 / view.Dpi;
                                if (!deepest.TryGetValue(key, out double was) || depth > was) deepest[key] = depth;
                            }
                    }
                }
            }
            finally
            {
                RebarXDrawingTab.MockO1A = o1a;
                canvas.Height = saved;
                canvas.Refresh();
            }
            var json = new StringBuilder("{\"dipPerMm\":[").Append(scale).Append("],\"unmeasured\":").Append(Q(Ranges(unmeasured))).Append(",\"pairs\":[");
            bool first = true;
            foreach (KeyValuePair<string, List<int>> pair in pairs)
            {
                if (!first) json.Append(',');
                first = false;
                json.Append("{\"pair\":").Append(Q(pair.Key)).Append(",\"heights\":").Append(Q(Ranges(pair.Value)))
                    .Append(",\"deepestDip\":").Append(F(deepest[pair.Key])).Append('}');
            }
            return json.Append("]}").ToString();
        }

        // The share of the cage's height, from its top level («0.00») to its lowest level label, that shows inside the body
        // as it opens, before any scroll: stage 3 measured 56 % for today's layout at 600 × 400 (#1379 -7948907845).
        private static string CageShown(Canvas canvas, Control body)
        {
            canvas.Refresh();
            mbi.platform.drawing.ViewTransform view = canvas.View;
            if (view == null || canvas.Scene == null) return "null";
            List<float> levels = canvas.Scene.Layers.SelectMany(l => l.Primitives).OfType<SceneLabel>()
                .Where(l => l.Angle == 0 && System.Text.RegularExpressions.Regex.IsMatch(l.Text, @"^\d+\.\d\d$"))
                .Select(l => view.ToDevice(l.Anchor).Y).ToList();
            if (levels.Count < 2) return "null";
            Point origin = body.PointToClient(canvas.PointToScreen(Point.Empty));
            float top = origin.Y + levels.Min(), bottom = origin.Y + levels.Max();
            double shown = (Math.Min(bottom, body.ClientSize.Height) - Math.Max(top, 0)) / (bottom - top);
            return F(Math.Max(0, Math.Min(1, shown)));
        }

        // Heights in steps of 2 as ranges: "100-238,300".
        private static string Ranges(List<int> heights)
        {
            var text = new StringBuilder();
            for (int i = 0; i < heights.Count; i++)
            {
                int from = heights[i];
                while (i + 1 < heights.Count && heights[i + 1] == heights[i] + 2) i++;
                if (text.Length > 0) text.Append(',');
                text.Append(from);
                if (heights[i] != from) text.Append('-').Append(heights[i]);
            }
            return text.ToString();
        }

        // A label's ink in device pixels: its glyphs' outline laid out as SceneRenderer.Text lays it (the same box offset,
        // format and font size), so the bounds are where its ink falls. Empty when the renderer would not draw it.
        private static RectangleF Ink(SceneLabel label, mbi.platform.drawing.ViewTransform view, mbi.platform.drawing.SceneRenderer renderer)
        {
            double em = view.DeviceLength(label.Size, label.Unit);
            SizeF box = renderer.Measure(label, em);
            if (box.IsEmpty) return RectangleF.Empty;
            (double across, double down) = SceneLabel.BoxOffset(label.Alignment);
            float dx = (float)(across * box.Width), dy = (float)(down * box.Height);
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            using (var family = new FontFamily(mbi.platform.drawing.SceneRenderer.LabelTypeface))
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

        // A JSON string: every character under U+0020 escaped (stage 5, adversary 1, optional 1: a raw one made two lines unreadable).
        private static string Q(string text)
        {
            if (text == null) return "null";
            var json = new StringBuilder("\"");
            foreach (char c in text)
            {
                if (c == '\\' || c == '"') json.Append('\\').Append(c);
                else if (c < ' ') json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else json.Append(c);
            }
            return json.Append('"').ToString();
        }

        private static string F(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
