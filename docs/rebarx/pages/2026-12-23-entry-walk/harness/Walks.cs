using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;

namespace mbi.entrywalk
{
    internal static partial class Program
    {
        private static DataGridView Rec(Host h, string column, out int row)
        {
            foreach (DataGridView g in h.All().OfType<DataGridView>().Where(x => h.Shown(x) && x.Columns.Contains("Column")))
                foreach (DataGridViewRow r in g.Rows) if ((r.Cells["Column"].Value as string) == column) { row = r.Index; return g; }
            throw new InvalidOperationException("no setting " + column);
        }
        private static void ClickSetting(Host h, string column)
        {
            int row; DataGridView g = Rec(h, column, out row);
            // the page scrolls, not the grid: bring the row into view as the wheel does, and say so
            var page = (ScrollableControl)g.Parent;
            Rectangle r = g.GetCellDisplayRectangle(1, row, false);
            int top = g.Top + r.Top, bottom = top + g.Rows[row].Height;
            if (top < 0 || bottom > page.ClientSize.Height) { page.AutoScrollPosition = new Point(0, -page.AutoScrollPosition.Y + top - page.ClientSize.Height / 2); h.D.Pump(); h.D.Say("  (wheel: scrolled to «" + column + "»)"); }
            r = g.GetCellDisplayRectangle(1, row, false);
            h.D.ClickAt(g, new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
            Step(h, "  click setting «" + column + "»");
        }
        private static void Store(Host h, params string[] ids) { foreach (string id in ids) h.D.Say(h.Dump(id)); }
        private static void State(Host h) { h.D.Settle(900); h.D.Say("WORDS " + h.Words()); foreach (string m in h.Marks()) h.D.Say("  MARK " + m); h.D.Say("STATUS " + string.Join(" | ", h.Content.Content.StatusItems.Select(i => i.Id + "=" + i.Text))); }
        private static void Paste(Host h, string text)
        {
            var e = (TableEditor)h.All().OfType<DataGridView>().First(g => g.ContainsFocus);
            string why = null;
            EventHandler<PasteRefusedEventArgs> on = (s, a) => why = "refused at '" + a.Header + "' line " + a.Line + ": " + a.Message;
            e.PasteRefused += on;
            h.D.OtherKeys++;
            bool took = e.PasteText(text);
            e.PasteRefused -= on;
            h.D.Settle(500);
            Step(h, "  Ctrl+V «" + text.Replace("\t", "⇥").Replace("\r\n", "⏎") + "» -> " + (took ? "taken" : "not taken; " + (why ?? "no event, no message")));
        }

        // ------------------------------------------------------------------ the whole case, the shortest honest way by keyboard
        private static void Full(Host h)
        {
            Create(h);
            Go(h, RebarXContent.SettingsPage);
            // the least today: Enter goes to the value below, so neighbours need no click
            ClickSetting(h, "Cover"); T(h, "100"); K(h, Keys.Enter); T(h, "100"); K(h, Keys.Enter);
            ClickSetting(h, "Project"); foreach (string v in new[] { "RebarX cases: 01 simple pile", "AB", "CD", "EF" }) { T(h, v); K(h, Keys.Enter); }
            h.D.Settle();
            Sum(h, "Settings (6 values)");
            Go(h, RebarXContent.PileTypesPage);
            C(h, Add(h, PileTables.Types));
            T(h, "P1"); K(h, Keys.Tab); T(h, "1200"); K(h, Keys.Tab); K(h, Keys.Tab); T(h, "9000"); K(h, Keys.Enter);
            Sum(h, "Pile types (1 row, 3 values)");
            Marks(h);
            Go(h, RebarXContent.CagePage);
            State(h);
            foreach (var z in new[] { (PileTables.Longitudinal, "12", "25"), (PileTables.Spiral, "12", "150"), (PileTables.Rings, "20", "2000") })
            {
                C(h, Add(h, z.Item1));
                T(h, "9000"); K(h, Keys.Tab); T(h, z.Item2); K(h, Keys.Tab); T(h, z.Item3); K(h, Keys.Enter);
                h.D.Settle(300);
                Sum(h, "Cage " + z.Item1 + " (1 row, 3 values)");
                Store(h, z.Item1);
            }
            Marks(h);
            Go(h, RebarXContent.PileCapsPage);
            C(h, Add(h, PileTables.Caps));
            T(h, "PC1"); K(h, Keys.Tab); T(h, "1500"); K(h, Keys.Enter);
            Sum(h, "Pile caps (1 row, 2 values)");
            State(h);
            Go(h, RebarXContent.PilesPage);
            C(h, Add(h, PileTables.Piles));
            string[,] p = { { "P-01", "1000", "2000" }, { "P-02", "1003.6", "2000" }, { "P-03", "1000", "2003.6" }, { "P-04", "1003.6", "2003.6" } };
            for (int i = 0; i < 4; i++)
            {
                T(h, p[i, 0]); K(h, Keys.Tab); T(h, "P1"); K(h, Keys.Tab); T(h, p[i, 1]); K(h, Keys.Tab); T(h, p[i, 2]); K(h, Keys.Tab);
                T(h, "-2"); K(h, Keys.Tab); T(h, "-11.1"); K(h, Keys.Tab); K(h, Keys.Tab); T(h, "PC1"); K(h, Keys.Tab);
                Sum(h, "Piles row " + (i + 1) + " (7 values)");
            }
            Store(h, PileTables.Piles);
            State(h);
            ClickStatus(h, "Calculate");
            h.D.Say("messages: " + string.Join(" || ", h.Messages)); State(h);
            State(h); h.View.OpenTab(RebarXDrawingTab.TabId); State(h);
        }

        // ------------------------------------------------------------------ a list typed at a person's speed
        private static void Slow(Host h)
        {
            Create(h);
            Go(h, RebarXContent.PileTypesPage);
            C(h, Add(h, PileTables.Types));
            foreach (string t in new[] { "P1", "P2" }) { T(h, t); K(h, Keys.Tab); T(h, "1200"); K(h, Keys.Tab); K(h, Keys.Tab); T(h, "9000"); K(h, Keys.Tab); K(h, Keys.Tab); K(h, Keys.Tab); }
            Go(h, RebarXContent.CagePage);
            C(h, Add(h, PileTables.Longitudinal));
            foreach (int gap in new[] { 100, 200, 300, 500, 800, 1000, 1200, 1500 })
                foreach (string b in new[] { "25", "12" })
                {
                    h.D.Type("9000"); h.D.Press(Keys.Tab); h.D.Type("12"); h.D.Press(Keys.Tab);
                    h.D.Type(b.Substring(0, 1)); h.D.Settle(gap); h.D.Type(b.Substring(1)); string shown = h.D.Where(); h.D.Press(Keys.Tab); h.D.Settle(250);
                    h.D.Say("gap " + gap + " ms, typed " + b + ": " + shown.Substring(shown.IndexOf('E')));
                }
            Store(h, PileTables.Longitudinal);
            Go(h, RebarXContent.PilesPage);
            C(h, Add(h, PileTables.Piles));
            foreach (int gap in new[] { 300, 800, 1500 })
            {
                h.D.Type("A" + gap); h.D.Press(Keys.Tab); h.D.Type("P"); h.D.Settle(gap); h.D.Type("2"); h.D.Say("gap " + gap + " ms, typed P2: " + h.D.Where()); h.D.Press(Keys.Tab);
                var g = h.Grid(PileTables.Piles); for (int i = 0; i < 9 && g.CurrentCell.OwningColumn.Name != "Pile"; i++) h.D.Press(Keys.Tab);
            }
            Store(h, PileTables.Piles);
        }

        // ------------------------------------------------------------------ small checks left
        private static void Checks(Host h)
        {
            Create(h);
            Go(h, RebarXContent.CagePage);
            h.D.Say("-- the first zone on an empty Cage page, one Tab later");
            C(h, Add(h, PileTables.Types)); T(h, "P1"); K(h, Keys.Tab); h.D.Settle(); Step(h, "  settled");
            h.D.Say("-- a value left open in the grid, then Add");
            Go(h, RebarXContent.PileTypesPage);
            var g = h.Grid(PileTables.Types);
            h.D.ClickCell(g, 0, "Diameter"); T(h, "1200"); C(h, Add(h, PileTables.Types)); Store(h, PileTables.Types);
            h.D.Say("-- piles before caps: Cap typed in page order");
            Go(h, RebarXContent.PilesPage);
            C(h, Add(h, PileTables.Piles)); T(h, "P-01"); K(h, Keys.Tab); T(h, "P1"); K(h, Keys.Tab);
            for (int i = 0; i < 5; i++) h.D.Press(Keys.Tab);
            Step(h, "  at Cap"); T(h, "PC1"); K(h, Keys.Tab); Store(h, PileTables.Piles); State(h);
            h.D.Say("-- off-list bar 14 and 18, on the longitudinal table");
            Go(h, RebarXContent.CagePage);
            C(h, Add(h, PileTables.Longitudinal)); T(h, "9000"); K(h, Keys.Tab); T(h, "12"); K(h, Keys.Tab); T(h, "14"); K(h, Keys.Tab); Store(h, PileTables.Longitudinal); State(h);
            T(h, "9000"); K(h, Keys.Tab); T(h, "12"); K(h, Keys.Tab); T(h, "28"); K(h, Keys.Tab); Store(h, PileTables.Longitudinal); State(h);
        }

        // ------------------------------------------------------------------ what a person finds at each step with nothing typed
        private static void Missing(Host h)
        {
            Create(h);
            foreach (string page in new[] { RebarXContent.PileTypesPage, RebarXContent.CagePage, RebarXContent.PilesPage, RebarXContent.PileCapsPage, RebarXContent.SchedulePage, RebarXContent.SettingsPage })
            { Go(h, page); State(h); }
            Go(h, RebarXContent.CagePage);
            C(h, Add(h, PileTables.Types));
            T(h, "P1"); K(h, Keys.Tab);
            h.D.Settle();
            Step(h, "  after the type's first value on Cage's body");
            State(h);
            T(h, "1200");
            h.D.Settle();
            Store(h, PileTables.Types);
            Go(h, RebarXContent.PileTypesPage);
            h.Content.Dispose();
        }

        private static void Drawing(Host h)
        {
            Create(h);
            h.View.OpenTab(RebarXDrawingTab.TabId); State(h);
            Go(h, RebarXContent.PileTypesPage);
            C(h, Add(h, PileTables.Types)); T(h, "P1"); K(h, Keys.Tab); h.D.Say("only the mark"); State(h);
            T(h, "1200"); K(h, Keys.Tab); K(h, Keys.Tab); T(h, "9000"); K(h, Keys.Enter); h.D.Say("type done"); State(h);
            Go(h, RebarXContent.CagePage);
            C(h, Add(h, PileTables.Longitudinal)); T(h, "9000"); K(h, Keys.Tab); T(h, "12"); K(h, Keys.Tab); T(h, "25"); K(h, Keys.Enter); h.D.Say("longitudinal done"); State(h);
            C(h, Add(h, PileTables.Spiral)); T(h, "9000"); K(h, Keys.Tab); K(h, Keys.F4); K(h, Keys.Down); K(h, Keys.Enter); h.D.Say("spiral part done"); State(h);
            ClickStatus(h, "Calculate");
            h.D.Say("messages: " + string.Join(" || ", h.Messages)); State(h);
        }

        // ------------------------------------------------------------------ Settings by keyboard
        private static void Settings(Host h)
        {
            Create(h);
            Go(h, RebarXContent.SettingsPage);
            K(h, Keys.Tab); K(h, Keys.Tab); K(h, Keys.Tab); K(h, Keys.Tab); K(h, Keys.Tab);
            h.D.Say("-- Tab after a value");
            ClickSetting(h, "Cover"); T(h, "100"); K(h, Keys.Tab); h.D.Settle(); Step(h, "  settled");
            h.D.Say("-- Enter after a value");
            ClickSetting(h, "Cover"); T(h, "100"); K(h, Keys.Enter); h.D.Settle(); Step(h, "  settled"); T(h, "100"); K(h, Keys.Enter);
            Store(h, PileTables.Settings);
            h.D.Say("-- Escape");
            ClickSetting(h, "Cover"); T(h, "55"); K(h, Keys.Escape); Store(h, PileTables.Settings);
            h.D.Say("-- a choice: letters, F4, click");
            ClickSetting(h, "Bar shape reference"); K(h, Keys.F4); K(h, Keys.Down, alt: true); T(h, "2005"); K(h, Keys.Enter); State(h);
            K(h, Keys.Escape); State(h);
            ClickSetting(h, "Bar shape reference"); T(h, "BS 8666:2005"); K(h, Keys.Enter); Store(h, PileTables.Settings);
            h.D.Say("-- wrong number");
            ClickSetting(h, "Cover"); T(h, "abc"); K(h, Keys.Enter); State(h); K(h, Keys.Tab); Step(h, "  Tab on a refused value"); K(h, Keys.Escape);
            h.D.Say("-- notes: two lines");
            ClickSetting(h, "Project notes"); T(h, "one"); K(h, Keys.Enter, shift: true); K(h, Keys.Enter, ctrl: true); T(h, "two"); K(h, Keys.Enter); Store(h, PileTables.Settings);
            h.D.Say("-- Ctrl+Z"); K(h, Keys.Z, ctrl: true); Store(h, PileTables.Settings);
            h.D.Say("-- leaving the page with a value open");
            ClickSetting(h, "Drawn by"); T(h, "ZZ"); Go(h, RebarXContent.PilesPage); Store(h, PileTables.Settings);
        }

        // ------------------------------------------------------------------ lists
        private static void Lists(Host h)
        {
            Create(h);
            Go(h, RebarXContent.PileTypesPage);
            C(h, Add(h, PileTables.Types));
            foreach (string t in new[] { "P1", "P2", "P12", "B1" }) { T(h, t); K(h, Keys.Tab); T(h, "1200"); K(h, Keys.Tab); K(h, Keys.Tab); T(h, "9000"); K(h, Keys.Tab); K(h, Keys.Tab); K(h, Keys.Tab); }
            Store(h, PileTables.Types);
            Go(h, RebarXContent.CagePage);
            C(h, Add(h, PileTables.Spiral));
            foreach (string b in new[] { "8", "10", "12", "16", "20", "25", "32", "40", "14" })
            { T(h, "1000"); K(h, Keys.Tab); T(h, b); K(h, Keys.Tab); T(h, "150"); K(h, Keys.Tab); h.D.Settle(200); Step(h, "  settled"); }
            Store(h, PileTables.Spiral); State(h);
            h.D.Say("-- the list by F4, and Escape");
            var g = h.Grid(PileTables.Spiral);
            h.D.ClickCell(g, 0, "Bar"); Step(h, "  click Bar"); K(h, Keys.F4); K(h, Keys.Down); K(h, Keys.Escape); K(h, Keys.Escape); Store(h, PileTables.Spiral);
            K(h, Keys.Down, alt: true); K(h, Keys.Down); K(h, Keys.Enter); K(h, Keys.Escape); Store(h, PileTables.Spiral);
            h.D.ClickCell(g, 0, "Bar"); Step(h, "  click Bar"); T(h, "2"); K(h, Keys.Escape); Store(h, PileTables.Spiral);
            h.D.ClickCell(g, 1, "Bar"); Step(h, "  one click on another Bar"); h.D.ClickCell(g, 1, "Bar"); Step(h, "  second click on it"); K(h, Keys.Escape);
            h.D.Say("-- piles: Type and Cap");
            Go(h, RebarXContent.PilesPage);
            C(h, Add(h, PileTables.Piles));
            foreach (string t in new[] { "P1", "P2", "P12", "B1", "p1" }) { T(h, "x" + t); K(h, Keys.Tab); T(h, t); K(h, Keys.Tab); g = h.Grid(PileTables.Piles); while (g.CurrentCell.OwningColumn.Name != "Pile" && h.D.Tabs < 400) h.D.Press(Keys.Tab); Step(h, "  tabbed on"); }
            Store(h, PileTables.Piles); State(h);
            h.D.Say("-- Cap with an empty list");
            h.D.ClickCell(g, 0, "Cap"); Step(h, "  click Cap"); T(h, "PC1"); K(h, Keys.F4); K(h, Keys.Tab); Store(h, PileTables.Piles);
            h.D.Say("-- On key plan");
            h.D.ClickCell(g, 0, "On key plan"); Step(h, "  click"); T(h, "Yes"); K(h, Keys.Enter); Store(h, PileTables.Piles);
        }

        // ------------------------------------------------------------------ rows, Enter, Escape, undo
        private static void Rows(Host h)
        {
            Create(h);
            Go(h, RebarXContent.PileTypesPage);
            h.D.Say("-- from the tree into the table by keyboard");
            for (int i = 0; i < 12; i++) K(h, Keys.Tab);
            h.D.Say("-- Add, then nothing, then Add");
            C(h, Add(h, PileTables.Types)); C(h, Add(h, PileTables.Types)); Store(h, PileTables.Types); h.D.Say("rows shown " + h.Grid(PileTables.Types).RowCount);
            var g = h.Grid(PileTables.Types);
            h.D.Say("-- a row by Enter");
            h.D.ClickCell(g, 0, "Type"); T(h, "P1"); K(h, Keys.Enter); h.D.Settle(300); Step(h, "  settled"); K(h, Keys.Home); K(h, Keys.Enter);
            h.D.Say("rows shown " + g.RowCount); Store(h, PileTables.Types); State(h);
            h.D.Say("-- Escape in an edit, on a committed cell, and on a new row");
            h.D.ClickCell(g, 0, "Diameter"); T(h, "900"); K(h, Keys.Escape); Store(h, PileTables.Types); T(h, "900"); K(h, Keys.Enter); h.D.ClickCell(g, 0, "Diameter"); K(h, Keys.Escape); Store(h, PileTables.Types);
            h.D.Say("-- Ctrl+Z"); K(h, Keys.Z, ctrl: true); h.D.Settle(300); Store(h, PileTables.Types); State(h);
            h.D.Say("-- wrong values");
            h.D.ClickCell(g, 0, "Diameter"); T(h, "12x"); K(h, Keys.Enter); State(h); K(h, Keys.Escape);
            h.D.ClickCell(g, 0, "Diameter"); T(h, "1,200"); K(h, Keys.Enter); Store(h, PileTables.Types);
            h.D.ClickCell(g, 1, "Type"); T(h, "P1"); K(h, Keys.Tab); h.D.Settle(300); State(h); Store(h, PileTables.Types);
            h.D.Say("-- first value typed in another column of the new row");
            g = h.Grid(PileTables.Types); h.D.ClickCell(g, g.RowCount - 1, "Diameter"); T(h, "800"); K(h, Keys.Tab); h.D.Settle(300); State(h); Store(h, PileTables.Types);
            h.D.Say("-- leaving the page with a value open, and coming back");
            h.D.ClickCell(g, 0, "Cage length"); T(h, "9000"); Go(h, RebarXContent.PilesPage); Store(h, PileTables.Types); Go(h, RebarXContent.PileTypesPage);
            K(h, Keys.Tab);
        }

        // ------------------------------------------------------------------ two types
        private static void TwoTypes(Host h)
        {
            Create(h);
            Go(h, RebarXContent.PileTypesPage);
            C(h, Add(h, PileTables.Types));
            foreach (string t in new[] { "P1", "P2" }) { T(h, t); K(h, Keys.Tab); T(h, "1200"); K(h, Keys.Tab); K(h, Keys.Tab); T(h, "9000"); K(h, Keys.Tab); K(h, Keys.Tab); K(h, Keys.Tab); }
            Marks(h);
            h.D.ClickCell(h.Grid(PileTables.Types), 1, "Type"); Step(h, "  P2 chosen on Pile types");
            Go(h, RebarXContent.CagePage);
            h.D.Say("Cage shows type: " + h.Content.CageType);
            State(h);
            C(h, Add(h, PileTables.Longitudinal)); T(h, "9000"); K(h, Keys.Tab); T(h, "12"); K(h, Keys.Tab); T(h, "25"); K(h, Keys.Enter);
            Store(h, PileTables.Longitudinal);
            h.D.Say("every control of the page: " + string.Join(", ", h.All().Where(h.Shown).Where(c => c is ButtonBase || c is ComboBox || c is ListControl || c is TreeView).Select(c => c.GetType().Name + " '" + c.Text + "'")));
            h.D.Say("columns: " + string.Join(", ", h.Grid(PileTables.Longitudinal).Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).Select(c => c.Name + (c.ReadOnly ? " (ro)" : ""))));
            h.D.Say("-- the P2 zone pasted whole");
            h.D.ClickCell(h.Grid(PileTables.Longitudinal), 1, "Length"); Paste(h, "P2\t1\t9000\t12\t25\r\n"); Paste(h, "9000\t12\t25\r\n");
            var g = h.Grid(PileTables.Longitudinal); h.D.ClickCell(g, 1, "Type"); Step(h, "  click Type"); T(h, "P2"); Paste(h, "P2\t1\t9000\t12\t25\r\n");
            Store(h, PileTables.Longitudinal);
        }

        // ------------------------------------------------------------------ paste from Excel, whole tables
        private static void Pastes(Host h)
        {
            Create(h);
            Go(h, RebarXContent.PileTypesPage);
            C(h, Add(h, PileTables.Types)); h.D.Zero();
            Paste(h, "P1\t1200\t\t9000\t\t\r\n"); State(h);
            Paste(h, "Type\tDiameter\tCover\tCage length\tPile count\tBottom cover\r\nP1\t1200\t\t9000\t\t\r\n");
            Paste(h, "Type\tDiameter\tCover\tCage length\r\nP1\t1200\t\t9000\r\n");
            Paste(h, "P1\t1200\t\t9000\r\n"); Store(h, PileTables.Types); Sum(h, "Pile types pasted");
            State(h);
            Go(h, RebarXContent.CagePage);
            foreach (var z in new[] { (PileTables.Longitudinal, "12\t25"), (PileTables.Spiral, "12\t150"), (PileTables.Rings, "20\t2000") })
            {
                C(h, Add(h, z.Item1));
                Paste(h, "P1\t1\t9000\t" + z.Item2 + "\r\n"); Paste(h, "9000\t" + z.Item2 + "\r\n"); Paste(h, "9000\r\n");
                var g = h.Grid(z.Item1); K(h, Keys.Tab); Paste(h, z.Item2 + "\r\n"); Store(h, z.Item1); Sum(h, z.Item1 + " pasted");
            }
            Go(h, RebarXContent.PileCapsPage);
            C(h, Add(h, PileTables.Caps)); Paste(h, "PC1\t1500\r\n"); Store(h, PileTables.Caps); Sum(h, "caps pasted");
            Go(h, RebarXContent.PilesPage);
            C(h, Add(h, PileTables.Piles)); h.D.Say("rows " + h.Grid(PileTables.Piles).RowCount);
            string four = "P-01\tP1\t1000.000\t2000.000\t-2.00\t-11.10\t\tPC1\r\nP-02\tP1\t1003.600\t2000.000\t-2.00\t-11.10\t\tPC1\r\nP-03\tP1\t1000.000\t2003.600\t-2.00\t-11.10\t\tPC1\r\nP-04\tP1\t1003.600\t2003.600\t-2.00\t-11.10\t\tPC1\r\n";
            Paste(h, "Pile\tType\tEasting\tNorthing\tCut-off\tToe\tOn key plan\tCap\r\n" + four);
            Paste(h, four); Store(h, PileTables.Piles); Sum(h, "piles pasted"); h.D.Say("rows " + h.Grid(PileTables.Piles).RowCount); State(h);
            h.D.Say("-- one value over four selected cells");
            var p = h.Grid(PileTables.Piles);
            h.D.ClickCell(p, 0, "Toe"); for (int i = 0; i < 3; i++) K(h, Keys.Down, shift: true); h.D.Say("selected " + p.SelectedCells.Count + ", current row " + (p.CurrentCell.RowIndex + 1));
            Paste(h, "-12\r\n"); Store(h, PileTables.Piles);
            h.D.Say("-- Ctrl+D"); K(h, Keys.D, ctrl: true); Store(h, PileTables.Piles);
            h.D.Say("-- past the last column, a wrong value, an unknown type, a repeated key");
            h.D.ClickCell(p, 0, "Cap"); Paste(h, "PC1\tx\r\n");
            h.D.ClickCell(p, 0, "Easting"); Paste(h, "10o0\r\n");
            h.D.ClickCell(p, p.RowCount - 1, "Pile"); Paste(h, "P-05\tP9\t1\t1\t-2\t-11.1\t\tPC9\r\nP-01\tP1\t1\t1\t-2\t-11.1\t\tPC1\r\n"); Store(h, PileTables.Piles); State(h);
            h.D.Say("-- a row copied in the window (GetClipboardContent, the clipboard untouched) pasted on the «*» row");
            h.D.ClickCell(p, 0, "Pile"); for (int i = 0; i < 12; i++) h.D.Press(Keys.Right, shift: true); h.D.Say("selected " + p.SelectedCells.Count);
            string copied = p.GetClipboardContent().GetText(TextDataFormat.UnicodeText); h.D.Say("copied: «" + copied.Replace("\t", "⇥") + "»");
            h.D.ClickCell(p, p.RowCount - 1, "Pile"); Paste(h, copied);
            Go(h, RebarXContent.SettingsPage);
            ClickSetting(h, "Project");
        }
    }
}
