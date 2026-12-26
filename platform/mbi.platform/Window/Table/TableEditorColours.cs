using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using Oxygen.Tokens;

namespace mbi.platform.window
{
    /// <summary>
    /// The colours a <c>TableEditor</c> draws in (W-S7, #147): one Oxygen pack's roles (oxygen.json, v0.1.0, #626),
    /// each translucent role laid over what is under it, because GDI+ fills a cell opaque. Windows draws the rest of the
    /// grid natively (D16). A Windows contrast theme takes Windows' own colours instead (<see cref="Contrast"/>); the window decides which, and
    /// <see cref="For"/> follows it.
    /// Which role each part takes is on W-S7's reference sheet (docs/platform/pages/2026-12-16-ws7-stage6/SHEET.md).
    /// </summary>
    public sealed class TableEditorColours
    {
        private TableEditorColours(string name, bool dark, bool contrast, Color background, Color foreground, Color gridLine,
            Color? headerBack, Color? headerFore, Color? headerEdge,
            Color deleteFore, Color deleteHover, Color deletePressed, Color deleteOff, Color skeleton,
            Color derivedText, Color inheritedText,
            Color menuBack, Color menuFore, Color menuHover, Color menuBorder, Color menuOff,
            Color waitingBack, Color waitingFore, Color? added, Color? deleted, Color? error, Color? warning)
        {
            WaitingBack = waitingBack;
            WaitingFore = waitingFore;
            Added = added;
            Deleted = deleted;
            Error = error;
            Warning = warning;
            MenuBack = menuBack;
            MenuFore = menuFore;
            MenuHover = menuHover;
            MenuBorder = menuBorder;
            MenuOff = menuOff;
            Name = name;
            Dark = dark;
            IsContrast = contrast;
            Background = Page = background;
            Foreground = foreground;
            GridLine = gridLine;
            HeaderBack = headerBack;
            HeaderFore = headerFore;
            HeaderEdge = headerEdge;
            DeleteFore = deleteFore;
            DeleteHover = deleteHover;
            DeletePressed = deletePressed;
            DeleteOff = deleteOff;
            Skeleton = skeleton;
            DerivedText = derivedText;
            InheritedText = inheritedText;
        }

        /// <summary>
        /// Makes the editor's colours from one of Oxygen's packs. The headers are a shaded band in quieter words, as concept
        /// v26 draws them (#1698 -7980782972): <c>muted</c> over the rows' ground in a light pack, and the page's
        /// <c>background</c> in a dark one, where muted would be lighter than the rows; the words in
        /// <c>muted-foreground</c>, and the edge under them in <c>border</c>. The rows stand on <c>card</c>, and every
        /// translucent role is laid over what is under it.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="pack"/> is null.</exception>
        public static TableEditorColours From(Pack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var t = new WinFormsColors(pack.Colors);
            bool dark = PackColours.IsDark(pack);
            Color page = t.Background;
            Color card = Over(page, t.Card);
            Color band = dark ? page : Over(card, t.Muted);
            Color popover = Over(page, t.Popover);
            Color current = Over(card, t.Tertiary);
            return new TableEditorColours(
                pack.Id,
                dark,
                false,
                card,
                Over(card, t.Foreground),
                Over(card, t.Border),
                band,
                Over(band, t.MutedForeground),
                Over(band, t.Border),
                // The flat × (Oxygen rule app-window-table-delete-flat, decision 0036; the owner's «(b) Flat, in Clay
                // colours», #147 -7768873517): foreground-muted at rest, accent under the pointer («a hovered row»,
                // Oxygen's contract/roles.json), tertiary pressed, tertiary-foreground when a rule turns it off.
                Over(card, t.MutedForeground),
                Over(card, t.Accent),
                Over(card, t.Tertiary),
                Over(card, t.TertiaryForeground),
                // The skeleton is bg-muted (skeleton.tsx@86c813ec:4; W-S5, #181).
                Over(card, t.Muted),
                // A value the table does not hold (#1377 Q1 A, -7954919905): a derived or page-filled one in
                // muted-foreground, an inherited one in tertiary-foreground (text-foreground-muted and
                // text-foreground-lighter, both above 4.5:1 on the background in every pack, as the tests check).
                Over(card, t.MutedForeground),
                Over(card, t.TertiaryForeground),
                // The row menu is Windows' menu in the pack's popover colours (SHEET.md, "Row menu", class T): popover, its
                // text foreground (Oxygen has no popover-foreground), accent on the item under the pointer or the keyboard,
                // border for its edge, tertiary-foreground for an item a rule turns off.
                popover,
                Over(popover, t.Foreground),
                Over(popover, t.Accent),
                Over(popover, t.Border),
                Over(popover, t.TertiaryForeground),
                // A cell waiting for Excel: Supabase's grid marks it warning-300 at 0.75 with warning-600 text
                // (grid.css@86c813ec:47-51), the owner's fill on #147.
                Over(card, Color.FromArgb((int)Math.Round(t.Warning300.A * 0.75), t.Warning300)),
                Over(card, t.Warning600),
                // Row roles, the owner's «(B)» (#147 -7768873517): the row's text, and its leading edge, in the role's
                // darkest token; no tint. An added row takes info: Clay has no info-600, and had no success role when he chose.
                Over(card, t.Info),
                Over(card, t.Destructive600),
                Over(card, t.Destructive600),
                Over(card, t.Warning600))
            {
                Page = page,
                // The current row, as concept v26 draws it (v26.html:75; the roles in #1698 -7980782972). An inherited value
                // takes muted-foreground there: in Clay tertiary-foreground is under 4.5:1 on that ground.
                CurrentRow = current,
                CurrentRowBar = Over(current, t.BrandLink),
                CurrentRowInherited = Over(current, t.MutedForeground),
                // The selection (#1887): the window's ring, at 3.7:1 or more on every ground a cell takes, and a fill one step
                // over the current row's, so that a range shows on that row too.
                SelectionRing = Over(card, t.Ring),
                SelectionFill = Over(current, t.Tertiary)
            };
        }

        /// <summary>
        /// Windows' own colours, for a contrast theme (#147 N4): the editor then draws nothing of a pack's, and the × is
        /// Windows' push button.
        /// </summary>
        public static TableEditorColours Contrast()
        {
            return new TableEditorColours(
                "contrast", false, true,
                SystemColors.Window, SystemColors.WindowText, SystemColors.WindowText,
                SystemColors.Control, SystemColors.ControlText, null,
                SystemColors.ControlText, SystemColors.Highlight, SystemColors.Highlight, SystemColors.GrayText, SystemColors.GrayText,
                // A derived or page-filled value keeps Windows' text colour, so its italics are its cue; an inherited one
                // takes Windows' grey text, as the editor's other tertiary roles do here, with its «↓» (#1377 Q1 A).
                SystemColors.WindowText, SystemColors.GrayText,
                SystemColors.Menu, SystemColors.MenuText, SystemColors.Highlight, SystemColors.WindowFrame, SystemColors.GrayText,
                // No fill and no role colour: a contrast theme keeps Windows' own (#147 N4); its shapes are the access part's.
                SystemColors.Window, SystemColors.WindowText, null, null, null, null);
        }

        /// <summary>
        /// The editor's colours for the window's theme: Windows' own under a contrast theme, else the theme's pack. The
        /// window decides both (one signal source, design-shell 4.5; the owner's answer on #147, 2026-12-19).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        /// <exception cref="ArgumentException">The theme names no pinned pack.</exception>
        public static TableEditorColours For(WindowTheme theme)
        {
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            if (theme.IsContrast) return Contrast();
            Pack pack = PackRegistry.All.FirstOrDefault(p => p.Id == theme.Name)
                ?? throw new ArgumentException("No pinned pack is named '" + theme.Name + "'.", nameof(theme));
            return From(pack);
        }

        /// <summary>The pack's id ("clay.light"), or "contrast" for Windows' own colours.</summary>
        public string Name { get; }

        /// <summary>Whether the colours are a dark pack's: Windows' own parts of the grid are then asked for their dark look.</summary>
        public bool Dark { get; }

        /// <summary>Whether these are Windows' own colours, for a contrast theme (<see cref="Contrast"/>).</summary>
        public bool IsContrast { get; }

        /// <summary><c>card</c>: the ground the rows and their cells stand on (#1698).</summary>
        public Color Background { get; }

        /// <summary><c>background</c>: the page's ground, which the grid shows where it has no rows; a contrast theme's window colour.</summary>
        public Color Page { get; private set; }

        /// <summary><c>tertiary</c>: the ground of the row the cursor is on; <c>null</c> in a contrast theme, which keeps Windows' look.</summary>
        public Color? CurrentRow { get; private set; }

        /// <summary><c>brand-link</c>: the bar at the current row's left.</summary>
        public Color CurrentRowBar { get; private set; }

        /// <summary><c>muted-foreground</c>: an inherited value on the current row.</summary>
        public Color CurrentRowInherited { get; private set; }

        /// <summary><c>ring</c>: the line round the selected cells, the window's keyboard focus colour (#1887).</summary>
        public Color SelectionRing { get; private set; }

        /// <summary><c>tertiary</c> over the current row: the selected cells' fill; <c>null</c> in a contrast theme, which keeps Windows' highlight.</summary>
        public Color? SelectionFill { get; private set; }

        /// <summary><c>foreground</c>: the cells' text.</summary>
        public Color Foreground { get; }

        /// <summary><c>border</c>: the lines between cells.</summary>
        public Color GridLine { get; }

        /// <summary>The headers' fill, or <c>null</c> when Windows draws the headers.</summary>
        public Color? HeaderBack { get; }

        /// <summary>The headers' text, or <c>null</c> when Windows draws the headers.</summary>
        public Color? HeaderFore { get; }

        /// <summary>The line under the column headers when the pack draws them, or <c>null</c>.</summary>
        public Color? HeaderEdge { get; }

        /// <summary><c>foreground-muted</c>: the flat ×.</summary>
        public Color DeleteFore { get; }

        /// <summary><c>accent</c>: the flat ×'s block under the pointer.</summary>
        public Color DeleteHover { get; }

        /// <summary><c>tertiary</c>: the flat ×'s block while it is pressed.</summary>
        public Color DeletePressed { get; }

        /// <summary><c>tertiary-foreground</c>: the flat × when a rule turns it off.</summary>
        public Color DeleteOff { get; }

        /// <summary><c>muted</c>: the loading skeleton's blocks.</summary>
        public Color Skeleton { get; }

        /// <summary><c>muted-foreground</c>: a derived or page-filled value's text (#1377 Q1 A).</summary>
        public Color DerivedText { get; }

        /// <summary><c>tertiary-foreground</c>: an inherited value's text (#1377 Q1 A).</summary>
        public Color InheritedText { get; }

        /// <summary>
        /// A kind of value's text: <see cref="DerivedText"/>, <see cref="InheritedText"/>, or none (<see cref="Color.Empty"/>)
        /// for a typed one, which keeps the grid's. The table's cells and the record's values both ask here.
        /// </summary>
        internal Color TextOf(ValueKind kind) =>
            kind == ValueKind.Derived ? DerivedText : kind == ValueKind.Inherited ? InheritedText : Color.Empty;

        /// <summary>
        /// A kind of value's whole look (<see cref="ValueLook"/>): its italics, its text (<see cref="TextOf"/>) and its mark.
        /// The table's cells and the page's legend both read it (#1377 row 6).
        /// </summary>
        internal ValueLook LookOf(ValueKind kind) => new ValueLook(kind, TextOf(kind));

        /// <summary><c>popover</c>: the row menu's fill.</summary>
        public Color MenuBack { get; }

        /// <summary><c>foreground</c> on the popover: the row menu's text.</summary>
        public Color MenuFore { get; }

        /// <summary><c>accent</c> on the popover: the row menu's item under the pointer or the keyboard.</summary>
        public Color MenuHover { get; }

        /// <summary><c>border</c> on the popover: the row menu's edge; its shadow carries the edge too (SHEET.md: 1.29 / 1.70).</summary>
        public Color MenuBorder { get; }

        /// <summary><c>tertiary-foreground</c> on the popover: the text of a row menu item a rule turns off.</summary>
        public Color MenuOff { get; }

        /// <summary><c>warning-300</c> at 0.75: a cell waiting for Excel.</summary>
        public Color WaitingBack { get; }

        /// <summary><c>warning-600</c>: a waiting cell's text.</summary>
        public Color WaitingFore { get; }

        /// <summary><c>info</c>: a row added in the window and waiting for Excel; <c>null</c> under a contrast theme.</summary>
        public Color? Added { get; }

        /// <summary><c>destructive-600</c>: a row deleted in the window and waiting for Excel, struck through; <c>null</c> under a contrast theme.</summary>
        public Color? Deleted { get; }

        /// <summary><c>destructive-600</c>: a row with an error; <c>null</c> under a contrast theme.</summary>
        public Color? Error { get; }

        /// <summary><c>warning-600</c>: a row with a warning and no error; <c>null</c> under a contrast theme.</summary>
        public Color? Warning { get; }

        /// <summary>
        /// Colours a grid as the table's grid is coloured (#1022's review, S7: one helper, no copy): the cells in the pack's
        /// colours; selection in the pack's too, as the owner asked (#1887, which ends D16's Windows highlight here); the column headers a flat band in the pack's colours, and the row headers in
        /// the rows' own; one line between rows and none beside a cell, as concept v26 draws them (#1698). Under a contrast
        /// theme, Windows' own colours (#147 N4) and a line on every side. The header edge is drawn by
        /// <see cref="PaintHeaderEdge"/>.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="grid"/> is null.</exception>
        public void ApplyTo(DataGridView grid)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            grid.BackgroundColor = Page;
            grid.GridColor = GridLine;
            grid.DefaultCellStyle.BackColor = Background;
            grid.DefaultCellStyle.ForeColor = Foreground;
            grid.DefaultCellStyle.SelectionBackColor = SelectionFill ?? SystemColors.Highlight;
            grid.DefaultCellStyle.SelectionForeColor = IsContrast ? SystemColors.HighlightText : Foreground;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.RowsDefaultCellStyle.BackColor = Background;
            grid.EnableHeadersVisualStyles = !HeaderBack.HasValue;
            Flat(grid.ColumnHeadersDefaultCellStyle, HeaderBack ?? SystemColors.Control, HeaderFore ?? SystemColors.WindowText);
            if (IsContrast)
            {
                Flat(grid.RowHeadersDefaultCellStyle, HeaderBack ?? SystemColors.Control, HeaderFore ?? SystemColors.WindowText);
                grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
                grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                return;
            }
            Flat(grid.RowHeadersDefaultCellStyle, Background, Foreground);
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            // The rows' line runs under their headers too. Windows takes a side alone only through the advanced style.
            grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.AdvancedRowHeadersBorderStyle.Bottom = DataGridViewAdvancedCellBorderStyle.Single;
        }

        // A header's colours, the same when it is selected (#147 N3).
        private static void Flat(DataGridViewCellStyle style, Color back, Color fore)
        {
            style.BackColor = style.SelectionBackColor = back;
            style.ForeColor = style.SelectionForeColor = fore;
        }

        /// <summary>
        /// Draws a column header with the edge under it, parting it from the rows (#147 item 29); never under a contrast
        /// theme, where Windows draws a line on every side. Call it from the grid's CellPainting; true when it drew the cell.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="e"/> is null.</exception>
        public bool PaintHeaderEdge(DataGridViewCellPaintingEventArgs e)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            if (e.RowIndex >= 0 || !HeaderEdge.HasValue || IsContrast) return false;
            e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
            using (var line = new SolidBrush(HeaderEdge.Value))
                e.Graphics.FillRectangle(line, e.CellBounds.X, e.CellBounds.Bottom - 1, e.CellBounds.Width, 1);
            e.Handled = true;
            return true;
        }

        /// <summary>The ring's width at a DPI.</summary>
        internal static int RingWidth(int dpi) => Math.Max(1, DpiScale.ToPixels(2, dpi));

        /// <summary>
        /// Draws the selection's ring on the sides of <paramref name="cell"/> that ask for it, inside its bounds: 2 DIP wide,
        /// as the window's keyboard focus ring (WindowRenderer.DrawFocus). The tables and the record call it (#1887).
        /// </summary>
        internal void DrawRing(Graphics g, Rectangle cell, int dpi, AnchorStyles sides)
        {
            int w = RingWidth(dpi);
            using (var ring = new SolidBrush(SelectionRing))
            {
                if ((sides & AnchorStyles.Left) != 0) g.FillRectangle(ring, cell.X, cell.Y, w, cell.Height);
                if ((sides & AnchorStyles.Right) != 0) g.FillRectangle(ring, cell.Right - w, cell.Y, w, cell.Height);
                if ((sides & AnchorStyles.Top) != 0) g.FillRectangle(ring, cell.X, cell.Y, cell.Width, w);
                if ((sides & AnchorStyles.Bottom) != 0) g.FillRectangle(ring, cell.X, cell.Bottom - w, cell.Width, w);
            }
        }

        private static Color Over(Color under, Color over) => PackColours.Over(under, over);
    }

    /// <summary>
    /// How a kind of value looks (#1377 Q1 A; row 6, «the value looks are defined once»): italic or upright, its text's
    /// colour, and the mark after its words where they are drawn. <see cref="TableEditorColours.LookOf"/> gives it; the
    /// table's cells, the words they show (<see cref="TableCellWords.Shown"/>) and the page's legend read it, so none
    /// decides a look again.
    /// </summary>
    internal readonly struct ValueLook
    {
        internal ValueLook(ValueKind kind, Color text)
        {
            Italic = kind != ValueKind.Typed;
            Text = text;
            Mark = MarkOf(kind);
        }

        /// <summary>Whether the value is italic: any value the table does not hold.</summary>
        internal bool Italic { get; }

        /// <summary>The value's text colour, or <see cref="Color.Empty"/> for a typed one, which keeps the grid's.</summary>
        internal Color Text { get; }

        /// <summary>The mark after the value's words where they are drawn: «↓» for an inherited one, else none.</summary>
        internal string Mark { get; }

        /// <summary>The mark after a kind of value's words where they are drawn (<see cref="Mark"/>).</summary>
        internal static string MarkOf(ValueKind kind) => kind == ValueKind.Inherited ? TableEditor.InheritedMark : string.Empty;
    }
}
